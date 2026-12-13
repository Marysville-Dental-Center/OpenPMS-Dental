// The updater's install and trust steps (UPDATE-SVC, docs/specs/update-service.md section 6.2) through their seams: Updater\ built from the
// files the updater's .deps.json names, checked against the installed release manifest, the service registered by a recorder; the trusted key
// replaced only after the question's Yes; the registry store's rule that a fingerprint must be its key's. Temporary folders only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	[TestClass]
	public class UpdaterSetupTests {
		private class RecordingRegistrar:IServiceRegistrar {
			public bool IsRegisteredValue;
			public readonly List<string> ListCalls=new List<string>();

			public bool IsRegistered() {
				return IsRegisteredValue;
			}

			public void Stop() {
				ListCalls.Add("stop");
			}

			public void Register(string pathExe) {
				ListCalls.Add("register "+pathExe);
				IsRegisteredValue=true;
			}

			public void Start() {
				ListCalls.Add("start");
			}

			public void Delete() {
				ListCalls.Add("delete");
			}
		}

		private const string DEPS="{ \"runtimeTarget\": { \"name\": \".NETCoreApp,Version=v10.0/win-x64\" }, \"targets\": { \".NETCoreApp,Version=v10.0/win-x64\": {"
			+" \"OpenPmsDentalUpdater/1.0.0\": { \"runtime\": { \"OpenPmsDentalUpdater.dll\": {} } },"
			+" \"CodeBase/1.0.0\": { \"runtime\": { \"CodeBase.dll\": {} } },"
			+" \"MySqlConnector/2.6.2\": { \"runtime\": { \"lib/net10.0/MySqlConnector.dll\": {} } },"
			+" \"runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.15\": { \"runtime\": { \"System.Private.CoreLib.dll\": {} }, \"native\": { \"coreclr.dll\": {} } } } } }";

		private static string WriteProgramFolder(string folderRoot) {
			string folderProgram=Path.Combine(folderRoot,"Program Files","Open PMS - Dental");
			Directory.CreateDirectory(folderProgram);
			foreach(string fileName in new[] { "OpenPmsDentalUpdater.exe","OpenPmsDentalUpdater.dll","OpenPmsDentalUpdater.runtimeconfig.json","CodeBase.dll",
				"MySqlConnector.dll","System.Private.CoreLib.dll","coreclr.dll","OpenPmsDental.dll" })
			{
				File.WriteAllText(Path.Combine(folderProgram,fileName),"synthetic "+fileName);
			}
			File.WriteAllText(Path.Combine(folderProgram,"OpenPmsDentalUpdater.deps.json"),DEPS);
			return folderProgram;
		}

		[TestMethod]
		public void UpdaterFiles_AreItsOwnFour_AndTheAssetsItsDepsJsonNames() {
			string folderRoot=TestPaths.NewTempFolder("depsfiles");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				CollectionAssert.AreEquivalent(new[] { "OpenPmsDentalUpdater.exe","OpenPmsDentalUpdater.dll","OpenPmsDentalUpdater.runtimeconfig.json",
					"OpenPmsDentalUpdater.deps.json","CodeBase.dll","MySqlConnector.dll","System.Private.CoreLib.dll","coreclr.dll" },
					UpdaterSetup.GetUpdaterFiles(folderProgram));
				File.WriteAllText(Path.Combine(folderProgram,"OpenPmsDentalUpdater.deps.json"),"{ not json");
				Assert.ThrowsExactly<InvalidDataException>(() => UpdaterSetup.GetUpdaterFiles(folderProgram));
				File.WriteAllText(Path.Combine(folderProgram,"OpenPmsDentalUpdater.deps.json"),DEPS.Replace("coreclr.dll","..\\\\evil.dll"));
				Assert.ThrowsExactly<InvalidDataException>(() => UpdaterSetup.GetUpdaterFiles(folderProgram),"A name with a path is refused.");
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		[TestMethod]
		public void Install_BuildsTheUpdaterFolder_RegistersTheServiceThere_AndThenRunsTheTrustStep() {
			string folderRoot=TestPaths.NewTempFolder("install");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				RecordingRegistrar recordingRegistrar=new RecordingRegistrar();
				List<string> listLog=new List<string>();
				int countTrust=0;
				int exitCode=UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,listLog.Add,() => {
					countTrust++;
					return UpdaterSetup.EXIT_OK;
				});
				Assert.AreEqual(UpdaterSetup.EXIT_OK,exitCode,string.Join("\r\n",listLog));
				string folderUpdater=Path.Combine(folderProgram,"Updater");
				Assert.AreEqual("synthetic coreclr.dll",File.ReadAllText(Path.Combine(folderUpdater,"coreclr.dll")));
				Assert.IsFalse(File.Exists(Path.Combine(folderUpdater,"OpenPmsDental.dll")),"Only the updater's files.");
				CollectionAssert.AreEqual(new[] { "stop","register "+Path.Combine(folderUpdater,"OpenPmsDentalUpdater.exe"),"start" },recordingRegistrar.ListCalls);
				Assert.AreEqual(1,countTrust);
				//Run again with Updater\ current: nothing is copied or stopped, the service is pointed at it again.
				recordingRegistrar.ListCalls.Clear();
				File.WriteAllText(Path.Combine(folderUpdater,"extra.txt"),"left alone when current");
				Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,listLog.Add,
					() => UpdaterSetup.EXIT_OK));
				CollectionAssert.AreEqual(new[] { "register "+Path.Combine(folderUpdater,"OpenPmsDentalUpdater.exe"),"start" },recordingRegistrar.ListCalls);
				//A changed updater file: Updater\ is rebuilt, files that are not the updater's are removed.
				File.WriteAllText(Path.Combine(folderProgram,"OpenPmsDentalUpdater.dll"),"synthetic updater 2");
				Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,listLog.Add,
					() => UpdaterSetup.EXIT_OK));
				Assert.AreEqual("synthetic updater 2",File.ReadAllText(Path.Combine(folderUpdater,"OpenPmsDentalUpdater.dll")));
				Assert.IsFalse(File.Exists(Path.Combine(folderUpdater,"extra.txt")));
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		[TestMethod]
		public void Install_RefusesAFolderOutsideProgramFiles_AndFilesThatDifferFromTheInstalledRelease() {
			string folderRoot=TestPaths.NewTempFolder("installrefused");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				RecordingRegistrar recordingRegistrar=new RecordingRegistrar();
				Assert.AreEqual(UpdaterSetup.EXIT_NOT_UNDER_PROGRAM_FILES,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"elsewhere"),
					recordingRegistrar,x => { },() => UpdaterSetup.EXIT_OK));
				//The installed release manifest names the updater's dll with other bytes: a file changed since its check.
				ReleaseManifest releaseManifest=new ReleaseManifest { ReleaseVersion="0.4",BuildId=new string('a',64) };
				releaseManifest.ListFiles.Add(new ReleaseManifestFile { RelativePath="OpenPmsDentalUpdater.dll",Size=3,Sha256=new string('b',64) });
				File.WriteAllText(Path.Combine(folderProgram,ReleaseManifest.FILE_NAME),releaseManifest.Serialize());
				Assert.AreEqual(UpdaterSetup.EXIT_FILE_MISMATCH,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,
					x => { },() => UpdaterSetup.EXIT_OK));
				Assert.AreEqual(0,recordingRegistrar.ListCalls.Count,"Nothing registered after a refusal.");
				Assert.IsFalse(Directory.Exists(Path.Combine(folderProgram,"Updater")));
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		[TestMethod]
		public void Trust_ReadsTheKeyRowItself_AndTrustsItOnlyAfterYes() {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			byte[] arrayPublicKey=ecdsa.ExportSubjectPublicKeyInfo();
			ReleaseKeyRow releaseKeyRow=ReleaseKeyRow.Create(arrayPublicKey,ReleaseKeyProvider.Platform,"SERVER1",new DateTime(2026,12,13,18,4,11,DateTimeKind.Utc));
			MemoryUpdaterDatabase memoryUpdaterDatabase=new MemoryUpdaterDatabase();
			MemoryTrustedKeyStore memoryTrustedKeyStore=new MemoryTrustedKeyStore();
			List<string> listQuestions=new List<string>();
			//No key published.
			Assert.AreEqual(UpdaterSetup.EXIT_NO_KEY,UpdaterSetup.Trust(memoryUpdaterDatabase,memoryTrustedKeyStore,x => { listQuestions.Add(x); return true; },
				x => { },x => { }));
			Assert.AreEqual(0,listQuestions.Count);
			Assert.AreEqual(UpdaterSetup.EXIT_NO_DATABASE,UpdaterSetup.Trust(null,memoryTrustedKeyStore,x => true,x => { },x => { }));
			//A row whose fingerprint is not its key's is not read as a key.
			string rowText=releaseKeyRow.Serialize();
			memoryUpdaterDatabase.DictParts[ForkReleasePartTypeNumber.ReleaseKey]=ReleaseSigning.EncodeRow(rowText.Replace(releaseKeyRow.Fingerprint,new string('0',64)));
			Assert.AreEqual(UpdaterSetup.EXIT_NO_KEY,UpdaterSetup.Trust(memoryUpdaterDatabase,memoryTrustedKeyStore,x => true,x => { },x => { }));
			//No: nothing trusted.
			memoryUpdaterDatabase.DictParts[ForkReleasePartTypeNumber.ReleaseKey]=ReleaseSigning.EncodeRow(rowText);
			Assert.AreEqual(UpdaterSetup.EXIT_NOT_TRUSTED,UpdaterSetup.Trust(memoryUpdaterDatabase,memoryTrustedKeyStore,x => { listQuestions.Add(x); return false; },
				x => { },x => { }));
			Assert.IsNull(memoryTrustedKeyStore.GetTrustedKey());
			StringAssert.Contains(listQuestions[0],ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint),"The question shows the fingerprint.");
			StringAssert.Contains(listQuestions[0],"SERVER1");
			//Yes: exactly that key, replacing the one before.
			using ECDsa ecdsaOld=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			memoryTrustedKeyStore.SetTrustedKey(ecdsaOld.ExportSubjectPublicKeyInfo());
			Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Trust(memoryUpdaterDatabase,memoryTrustedKeyStore,x => true,x => { },x => { }));
			CollectionAssert.AreEqual(arrayPublicKey,memoryTrustedKeyStore.GetTrustedKey());
			//Already trusted: no question.
			listQuestions.Clear();
			Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Trust(memoryUpdaterDatabase,memoryTrustedKeyStore,x => { listQuestions.Add(x); return false; },
				x => { },x => { }));
			Assert.AreEqual(0,listQuestions.Count);
		}

		[TestMethod]
		public void PartTypeNumbers_AreTheBusinessLayersPartTypes() {
			foreach(ForkReleasePartTypeNumber number in Enum.GetValues(typeof(ForkReleasePartTypeNumber))) {
				Assert.AreEqual(number.ToString(),((ForkReleasePartType)(int)number).ToString());
			}
			Assert.AreEqual(Enum.GetValues(typeof(ForkReleasePartType)).Length,Enum.GetValues(typeof(ForkReleasePartTypeNumber)).Length);
		}

		[TestMethod]
		public void RegistryNames_AreTheProgramsAndTheServicesSame() {
			Assert.AreEqual(UpdaterRegistry.KEY_PATH,RegistryTrustedKeyStore.KEY_PATH);
			Assert.AreEqual(UpdaterRegistry.VALUE_TRUSTED_KEY,RegistryTrustedKeyStore.VALUE_TRUSTED_KEY);
			Assert.AreEqual(UpdaterRegistry.VALUE_TRUSTED_FINGERPRINT,RegistryTrustedKeyStore.VALUE_TRUSTED_FINGERPRINT);
			Assert.AreEqual(UpdaterRegistry.VALUE_TRUSTED_UTC,RegistryTrustedKeyStore.VALUE_TRUSTED_UTC);
		}

		[TestMethod]
		public void ServiceSecurityDescriptor_LetsUsersQueryTheStatusOnly() {
			StringAssert.EndsWith(ScServiceRegistrar.SERVICE_SDDL,"(A;;LC;;;BU)");
			Assert.IsFalse(ScServiceRegistrar.SERVICE_SDDL.Contains(";;;WD)"),"Nothing for Everyone.");
			Assert.IsFalse(ScServiceRegistrar.SERVICE_SDDL.Contains(";;;IU)"),"Nothing more for interactive users.");
		}
	}
}
