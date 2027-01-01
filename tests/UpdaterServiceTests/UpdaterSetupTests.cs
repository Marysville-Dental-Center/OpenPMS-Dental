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
			public string PathExeValue="";
			///<summary>So many times the service doesn't stop in time.</summary>
			public int CountStopFails;
			public readonly List<string> ListCalls=new List<string>();

			public bool IsRegistered() {
				return IsRegisteredValue;
			}

			public void Stop() {
				ListCalls.Add("stop");
				if(CountStopFails>0) {
					CountStopFails--;
					throw new System.ServiceProcess.TimeoutException();
				}
			}

			public void SetStartManual() {
				ListCalls.Add("manual");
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

			public string GetPathExe() {
				return PathExeValue;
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

		///<summary>Windows calls a service stopped a moment before its process has ended: its files are still held then. The copy began at once and failed, the service stayed stopped, and the setup said
		///nothing.</summary>
		[TestMethod]
		public void Install_WaitsForTheFilesOfTheOldService_AndThenReplacesThem() {
			string folderRoot=TestPaths.NewTempFolder("installheld");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				string pathHeld=WriteOldUpdater(folderProgram);
				RecordingRegistrar recordingRegistrar=new RecordingRegistrar { IsRegisteredValue=true };
				List<string> listLog=new List<string>();
				FileStream? fileStream=new FileStream(pathHeld,FileMode.Open,FileAccess.Read,FileShare.Read);
				int countWaits=0;
				try {
					int exitCode=UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,listLog.Add,() => UpdaterSetup.EXIT_OK,ms => {
						if(++countWaits==3) {
							fileStream?.Dispose();
							fileStream=null;
						}
					});
					Assert.AreEqual(UpdaterSetup.EXIT_OK,exitCode,string.Join("\r\n",listLog));
				}
				finally {
					fileStream?.Dispose();
				}
				Assert.AreEqual(3,countWaits);
				string folderUpdater=Path.Combine(folderProgram,"Updater");
				foreach(string fileName in UpdaterSetup.GetUpdaterFiles(folderProgram)) {
					Assert.AreEqual(File.ReadAllText(Path.Combine(folderProgram,fileName)),File.ReadAllText(Path.Combine(folderUpdater,fileName)),fileName);
				}
				Assert.AreEqual(UpdaterSetup.GetUpdaterFiles(folderProgram).Count,Directory.GetFiles(folderUpdater).Length,"Nothing of the old one, nothing half done.");
				CollectionAssert.AreEqual(new[] { "stop","manual","register "+Path.Combine(folderUpdater,"OpenPmsDentalUpdater.exe"),"start" },recordingRegistrar.ListCalls,
					"Windows doesn't start it by itself until its files are whole.");
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		///<summary>A file that this release's updater no longer has, and that can't be deleted, is no part of it: the updater is whole, and its service runs.</summary>
		[TestMethod]
		public void Install_AnOldFileThatCannotBeDeleted_IsLeft_AndTheServiceRuns() {
			string folderRoot=TestPaths.NewTempFolder("installleftover");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				string pathLeft=Path.Combine(Path.GetDirectoryName(WriteOldUpdater(folderProgram))??"","OnlyInTheOldOne.dll");
				RecordingRegistrar recordingRegistrar=new RecordingRegistrar { IsRegisteredValue=true };
				List<string> listLog=new List<string>();
				using(FileStream fileStream=new FileStream(pathLeft,FileMode.Open,FileAccess.Read,FileShare.Read)) {
					Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,listLog.Add,() => UpdaterSetup.EXIT_OK,ms => { }),
						string.Join("\r\n",listLog));
				}
				Assert.AreEqual("start",recordingRegistrar.ListCalls.Last());
				StringAssert.Contains(string.Join("\r\n",listLog),"OnlyInTheOldOne.dll of an older updater is left");
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		///<summary>A change that breaks off after the first file: the files of two versions are never started, not now and not by Windows at its next start.</summary>
		[TestMethod]
		public void Install_AChangeThatBreaksOff_LeavesTheServiceStopped_AndItsStartManual() {
			string folderRoot=TestPaths.NewTempFolder("installbroken");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				string pathOld=WriteOldUpdater(folderProgram);
				RecordingRegistrar recordingRegistrar=new RecordingRegistrar { IsRegisteredValue=true,PathExeValue="old.exe" };
				//The last file's place is taken by a folder: it isn't held, and the new file can't be moved there.
				string pathLast=Path.Combine(Path.GetDirectoryName(pathOld)??"",UpdaterSetup.GetUpdaterFiles(folderProgram).Last());
				File.Delete(pathLast);
				Directory.CreateDirectory(pathLast);
				List<string> listLog=new List<string>();
				Assert.AreEqual(UpdaterSetup.EXIT_COPY_FAILED,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,listLog.Add,() => UpdaterSetup.EXIT_OK,ms => { }));
				CollectionAssert.AreEqual(new[] { "stop","manual" },recordingRegistrar.ListCalls);
				StringAssert.Contains(string.Join("\r\n",listLog),"files of two versions");
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		///<summary>A service that is slow to stop is waited for once more; one that doesn't stop at all keeps its files and is started again. It stopped a moment after the step had given up, and stayed
		///stopped.</summary>
		[TestMethod]
		public void Install_AServiceThatDoesNotStop_IsWaitedForTwice_AndThenStartedAgain() {
			string folderRoot=TestPaths.NewTempFolder("installslow");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				string pathOld=WriteOldUpdater(folderProgram);
				RecordingRegistrar recordingRegistrar=new RecordingRegistrar { IsRegisteredValue=true,CountStopFails=2 };
				Assert.AreEqual(UpdaterSetup.EXIT_SERVICE_FAILED,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,x => { },() => UpdaterSetup.EXIT_OK,ms => { }));
				CollectionAssert.AreEqual(new[] { "stop","stop","start" },recordingRegistrar.ListCalls);
				Assert.AreEqual("old coreclr.dll",File.ReadAllText(pathOld));
				recordingRegistrar.ListCalls.Clear();
				recordingRegistrar.CountStopFails=1;
				Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,x => { },() => UpdaterSetup.EXIT_OK,ms => { }));
				Assert.AreEqual("synthetic coreclr.dll",File.ReadAllText(pathOld));
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		///<summary>A junction in the place of Updater\ is refused with a code of its own. With that of a folder outside Program Files the setup and the copier said nothing.</summary>
		[TestMethod]
		public void Install_UpdaterIsAJunction_HasACodeOfItsOwn_AndTheOldServiceRunsOn() {
			string folderRoot=TestPaths.NewTempFolder("installjunction");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				string folderTarget=Path.Combine(folderRoot,"elsewhere");
				Directory.CreateDirectory(folderTarget);
				string folderUpdater=Path.Combine(folderProgram,"Updater");
				using(System.Diagnostics.Process process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe","/c mklink /J \""+folderUpdater+"\" \""+folderTarget+"\"") {
					UseShellExecute=false,CreateNoWindow=true })!) {
					process.WaitForExit();
				}
				Assert.IsTrue(new DirectoryInfo(folderUpdater).Attributes.HasFlag(FileAttributes.ReparsePoint));
				RecordingRegistrar recordingRegistrar=new RecordingRegistrar { IsRegisteredValue=true };
				Assert.AreEqual(UpdaterSetup.EXIT_UPDATER_IS_LINK,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,x => { },() => UpdaterSetup.EXIT_OK,ms => { }));
				Assert.AreNotEqual(UpdaterSetup.EXIT_NOT_UNDER_PROGRAM_FILES,UpdaterSetup.EXIT_UPDATER_IS_LINK);
				CollectionAssert.AreEqual(new[] { "stop","start" },recordingRegistrar.ListCalls);
				Assert.AreEqual(0,Directory.GetFileSystemEntries(folderTarget).Length,"Nothing is written through it.");
				Directory.Delete(folderUpdater);//the junction, not its target
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		///<summary>A file that is never let go: nothing is replaced, so the old service can run on, and it is started again.</summary>
		[TestMethod]
		public void Install_AFileThatStaysHeld_ChangesNothing_AndStartsTheOldServiceAgain() {
			string folderRoot=TestPaths.NewTempFolder("installheldon");
			try {
				string folderProgram=WriteProgramFolder(folderRoot);
				string pathHeld=WriteOldUpdater(folderProgram);
				string folderUpdater=Path.Combine(folderProgram,"Updater");
				RecordingRegistrar recordingRegistrar=new RecordingRegistrar { IsRegisteredValue=true };
				List<string> listLog=new List<string>();
				int msWaited=0;
				using(FileStream fileStream=new FileStream(pathHeld,FileMode.Open,FileAccess.Read,FileShare.Read)) {
					Assert.AreEqual(UpdaterSetup.EXIT_COPY_FAILED,UpdaterSetup.Install(folderProgram,Path.Combine(folderRoot,"Program Files"),recordingRegistrar,listLog.Add,() => {
						Assert.Fail("No trust step after a failed copy.");
						return UpdaterSetup.EXIT_OK;
					},ms => msWaited+=ms));
				}
				Assert.AreEqual(UpdaterSetup.WAIT_FILES_MS,msWaited,"It ends.");
				foreach(string path in Directory.GetFiles(folderUpdater)) {
					Assert.AreEqual("old "+Path.GetFileName(path),File.ReadAllText(path),"Nothing is replaced, nothing new is left.");
				}
				CollectionAssert.AreEqual(new[] { "stop","start" },recordingRegistrar.ListCalls);
				StringAssert.Contains(string.Join("\r\n",listLog),Path.GetFileName(pathHeld)+" in Updater is still in use");
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		///<summary>Updater\ as another release left it, with a file that this one doesn't have. Returns the runtime's file, which a running service holds.</summary>
		private static string WriteOldUpdater(string folderProgram) {
			string folderUpdater=Path.Combine(folderProgram,"Updater");
			Directory.CreateDirectory(folderUpdater);
			foreach(string fileName in UpdaterSetup.GetUpdaterFiles(folderProgram).Append("OnlyInTheOldOne.dll")) {
				File.WriteAllText(Path.Combine(folderUpdater,fileName),"old "+fileName);
			}
			return Path.Combine(folderUpdater,"coreclr.dll");
		}

		///<summary>A test installation, or a second one, took away the service and the trusted key of the installation that people work with.</summary>
		[TestMethod]
		public void Uninstall_TakesAwayItsOwnServiceAndKey_NeverThoseOfAnotherFolder() {
			const string FOLDER=@"C:\Program Files\Open PMS - Dental";
			byte[] arrayKey=new byte[] { 1,2,3 };
			MemoryTrustedKeyStore memoryTrustedKeyStore=new MemoryTrustedKeyStore();
			memoryTrustedKeyStore.SetTrustedKey(arrayKey);
			RecordingRegistrar recordingRegistrar=new RecordingRegistrar { IsRegisteredValue=true,PathExeValue=FOLDER+@"\Updater\OpenPmsDentalUpdater.exe" };
			Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Uninstall(@"C:\Temp\installtest\Open PMS - Dental",recordingRegistrar,memoryTrustedKeyStore,x => { }));
			Assert.AreEqual(0,recordingRegistrar.ListCalls.Count,"The other folder's service stays.");
			CollectionAssert.AreEqual(arrayKey,memoryTrustedKeyStore.GetTrustedKey(),"And the key it trusts.");
			Assert.AreEqual(UpdaterSetup.EXIT_OK,UpdaterSetup.Uninstall(FOLDER.ToUpperInvariant()+"\\",recordingRegistrar,memoryTrustedKeyStore,x => { }));
			CollectionAssert.AreEqual(new[] { "delete" },recordingRegistrar.ListCalls);
			Assert.IsNull(memoryTrustedKeyStore.GetTrustedKey());
			//No service any more: a key that was left goes too.
			memoryTrustedKeyStore.SetTrustedKey(arrayKey);
			recordingRegistrar.PathExeValue="";
			UpdaterSetup.Uninstall(FOLDER,recordingRegistrar,memoryTrustedKeyStore,x => { });
			Assert.IsNull(memoryTrustedKeyStore.GetTrustedKey());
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
			string told="";
			Assert.AreEqual(UpdaterSetup.EXIT_NO_DATABASE,UpdaterSetup.Trust(null,memoryTrustedKeyStore,x => true,x => { },x => told=x));
			StringAssert.Contains(told,"OpenPMS API","The API is asked first: when it doesn't answer, the message names it.");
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
