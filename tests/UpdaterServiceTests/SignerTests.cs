// The release signer helper (UPDATE-SVC, docs/specs/update-service.md sections 4.2, 4.3 and 5.3): its checks before it signs, its answers,
// its command line and pipe name, and the key store's creation parameters. A key in memory, and one user key of a test name that the test
// deletes; never a machine key.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalReleaseSigner;

namespace UpdaterServiceTests {
	[TestClass]
	public class SignerTests {
		private static (string folderRoot,string folderProgram,byte[] arrayManifest) NewRelease(string name,IEnumerable<string>? listExtraFiles=null) {
			string folderRoot=TestPaths.NewTempFolder(name);
			string folderProgram=Path.Combine(folderRoot,"Program Files","Open PMS - Dental");
			TestRelease.WriteProgram(folderProgram,"build");
			foreach(string relative in listExtraFiles??Enumerable.Empty<string>()) {
				string path=Path.Combine(folderProgram,relative);
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				File.WriteAllText(path,"synthetic "+relative);
			}
			ReleaseIdentity releaseIdentity=new ReleaseIdentity { ReleaseVersion="0.4",BuildId=ForkReleases.ComputeBuildId(folderProgram),
				BuildUtc=new DateTime(2026,12,12,14,2,0,DateTimeKind.Utc),Runtime=ReleaseRuntime.GetRunning() };
			ReleaseManifest releaseManifest=ForkReleases.BuildRelease(folderProgram,releaseIdentity,"SERVER1",new DateTime(2026,12,12,14,20,0,DateTimeKind.Utc),
				out byte[] _);
			return (folderRoot,folderProgram,Encoding.UTF8.GetBytes(releaseManifest.Serialize()));
		}

		[TestMethod]
		public void Sign_SignsAManifestOfTheInstalledFiles_WithTheKeyOfTheFingerprint() {
			(string folderRoot,string folderProgram,byte[] arrayManifest)=NewRelease("sign");
			try {
				MemoryReleaseKeyStore memoryReleaseKeyStore=new MemoryReleaseKeyStore();
				List<string> listLog=new List<string>();
				SignerRunner signerRunner=new SignerRunner(memoryReleaseKeyStore,folderProgram,Path.Combine(folderRoot,"Program Files"),listLog.Add);
				Assert.AreEqual("refused no-key",signerRunner.Handle(SignerProtocol.VERB_SIGN,new string('a',32),arrayManifest));
				string answerCreate=signerRunner.Handle(SignerProtocol.VERB_CREATE,"",new byte[0]);
				StringAssert.StartsWith(answerCreate,"ok Software ");
				byte[] arrayPublicKey=Convert.FromBase64String(answerCreate.Split(' ')[2]);
				string shortFingerprint=ReleaseSigning.ShortFingerprint(ReleaseSigning.ComputeFingerprint(arrayPublicKey));
				Assert.AreEqual(answerCreate,signerRunner.Handle(SignerProtocol.VERB_CREATE,"",new byte[0]),"Create keeps a key that exists.");
				Assert.AreEqual("refused other-key",signerRunner.Handle(SignerProtocol.VERB_SIGN,new string('a',32),arrayManifest));
				string answerSign=signerRunner.Handle(SignerProtocol.VERB_SIGN,shortFingerprint,arrayManifest);
				string[] arrayParts=answerSign.Split(' ');
				Assert.AreEqual("ok",arrayParts[0],answerSign);
				Assert.IsTrue(ReleaseSigning.VerifyManifest(arrayPublicKey,arrayManifest,Convert.FromBase64String(arrayParts[1])));
				CollectionAssert.AreEqual(arrayPublicKey,Convert.FromBase64String(arrayParts[2]));
				//Replace makes another key.
				string answerReplace=signerRunner.Handle(SignerProtocol.VERB_REPLACE,"",new byte[0]);
				Assert.AreNotEqual(answerCreate,answerReplace);
				Assert.AreEqual("refused other-key",signerRunner.Handle(SignerProtocol.VERB_SIGN,shortFingerprint,arrayManifest),"The old key is gone.");
				Assert.IsTrue(listLog.All(x => !x.Contains("PRIVATE",StringComparison.OrdinalIgnoreCase)));
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}

		[TestMethod]
		public void Sign_RefusesAManifestThatIsNotTheFolders_AnUpdaterPath_AndAFolderOutsideProgramFiles() {
			(string folderRoot,string folderProgram,byte[] arrayManifest)=NewRelease("signrefused");
			try {
				MemoryReleaseKeyStore memoryReleaseKeyStore=new MemoryReleaseKeyStore();
				ReleaseKeyInfo releaseKeyInfo=memoryReleaseKeyStore.Create();
				string shortFingerprint=ReleaseSigning.ShortFingerprint(ReleaseSigning.ComputeFingerprint(releaseKeyInfo.PublicKey));
				SignerRunner signerRunner=new SignerRunner(memoryReleaseKeyStore,folderProgram,Path.Combine(folderRoot,"Program Files"),x => { });
				//A file changed after the manifest was built (another size or hash).
				File.WriteAllText(Path.Combine(folderProgram,"OpenPmsDental.dll"),"synthetic program build, changed");
				Assert.AreEqual("refused file-mismatch",signerRunner.Handle(SignerProtocol.VERB_SIGN,shortFingerprint,arrayManifest));
				TestRelease.WriteProgram(folderProgram,"build");
				Assert.IsTrue(signerRunner.Handle(SignerProtocol.VERB_SIGN,shortFingerprint,arrayManifest).StartsWith("ok "));
				//A file the manifest lists that is not in the folder.
				File.Delete(Path.Combine(folderProgram,"UpdateFileCopier.exe"));
				Assert.AreEqual("refused file-mismatch",signerRunner.Handle(SignerProtocol.VERB_SIGN,shortFingerprint,arrayManifest));
				//Not a manifest; not UTF-8.
				Assert.AreEqual("refused not-a-manifest",signerRunner.Handle(SignerProtocol.VERB_SIGN,shortFingerprint,Encoding.UTF8.GetBytes("hello")));
				Assert.AreEqual("refused not-a-manifest",signerRunner.Handle(SignerProtocol.VERB_SIGN,shortFingerprint,new byte[] { 0xff,0xfe,0x00 }));
				//The folder outside Program Files.
				SignerRunner signerRunnerOutside=new SignerRunner(memoryReleaseKeyStore,folderProgram,Path.Combine(folderRoot,"elsewhere"),x => { });
				Assert.AreEqual("refused not-under-program-files",signerRunnerOutside.Handle(SignerProtocol.VERB_SIGN,shortFingerprint,arrayManifest));
				Assert.AreEqual("refused not-under-program-files",signerRunnerOutside.Handle(SignerProtocol.VERB_CREATE,"",new byte[0]));
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
			//A path under Updater\ (a release never lists one; one written by hand into the manifest) is refused before any file is read.
			(string folderRoot2,string folderProgram2,byte[] arrayManifest2)=NewRelease("signupdater");
			try {
				ReleaseManifest releaseManifest=ReleaseManifest.Parse(Encoding.UTF8.GetString(arrayManifest2));
				releaseManifest.ListFiles.Add(new ReleaseManifestFile { RelativePath=@"Updater\OpenPmsDentalUpdater.dll",Size=1,Sha256=new string('a',64) });
				Assert.AreEqual(SignerProtocol.REFUSED_UPDATER_PATH,SignerChecks.CheckManifest(Encoding.UTF8.GetBytes(releaseManifest.Serialize()),folderProgram2));
			}
			finally {
				TestPaths.DeleteFolder(folderRoot2);
			}
		}

		[TestMethod]
		public void CommandLine_AndPipeName_AreCheckedStrictly() {
			string pipeName=SignerProtocol.NewPipeName();
			Assert.IsTrue(SignerProtocol.IsPipeName(pipeName));
			Assert.IsNull(SignerProtocol.CheckArguments(new[] { "sign",pipeName,new string('a',32) }));
			Assert.IsNull(SignerProtocol.CheckArguments(new[] { "create",pipeName }));
			Assert.IsNull(SignerProtocol.CheckArguments(new[] { "replace",pipeName }));
			foreach(string[] arrayArgs in new[] {
				new string[0],
				new[] { "sign",pipeName },
				new[] { "sign",pipeName,"xyz" },
				new[] { "sign",pipeName,new string('A',32) },
				new[] { "sign","OpenPmsDentalUpdater",new string('a',32) },
				new[] { "sign",@"\\.\pipe\"+pipeName,new string('a',32) },
				new[] { "create",pipeName,"extra" },
				new[] { "delete",pipeName },
			}) {
				Assert.IsNotNull(SignerProtocol.CheckArguments(arrayArgs),string.Join(" ",arrayArgs));
			}
		}

		[TestMethod]
		public void KeyStore_MakesAMachineKey_ThatCannotBeExported_ReadableBySystemAndAdministratorsOnly() {
			CngReleaseKeyStore cngReleaseKeyStore=new CngReleaseKeyStore();
			CngKeyCreationParameters cngKeyCreationParameters=cngReleaseKeyStore.GetCreationParameters(CngProvider.MicrosoftPlatformCryptoProvider);
			Assert.AreEqual(CngKeyCreationOptions.MachineKey,cngKeyCreationParameters.KeyCreationOptions&CngKeyCreationOptions.MachineKey);
			Assert.AreEqual(CngExportPolicies.None,cngKeyCreationParameters.ExportPolicy);
			Assert.AreEqual(CngKeyUsages.Signing,cngKeyCreationParameters.KeyUsage);
			Assert.AreEqual(CngProvider.MicrosoftPlatformCryptoProvider,cngKeyCreationParameters.Provider);
			CngProperty cngProperty=cngKeyCreationParameters.Parameters.Single(x => x.Name=="Security Descr");
			RawSecurityDescriptor rawSecurityDescriptor=new RawSecurityDescriptor(cngProperty.GetValue()!,0);
			Assert.AreEqual("D:P(A;;GA;;;SY)(A;;GA;;;BA)",rawSecurityDescriptor.GetSddlForm(AccessControlSections.Access));
			Assert.AreEqual("OpenPmsDental-ReleaseKey",CngReleaseKeyStore.KEY_NAME);
		}

		[TestMethod]
		public void KeyStore_AUserKeyOfATestName_SignsAndIsNotExportable() {
			string keyName="OpenPmsDental-TestKey-"+Guid.NewGuid().ToString("N");
			//The office key's access list plus this test's user, who is not an administrator here and must open the key to sign and delete it.
			string sddl=CngReleaseKeyStore.KEY_SDDL+"(A;;GA;;;"+System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value+")";
			CngReleaseKeyStore cngReleaseKeyStore=new CngReleaseKeyStore(keyName,isMachineKey:false,
				new[] { (CngProvider.MicrosoftSoftwareKeyStorageProvider,ReleaseKeyProvider.Software) },sddl);
			try {
				ReleaseKeyInfo releaseKeyInfo;
				try {
					releaseKeyInfo=cngReleaseKeyStore.Create();
				}
				catch(CryptographicException ex) {
					Assert.Inconclusive("The software key storage provider refused a user key here: "+ex.Message);
					return;
				}
				Assert.AreEqual(ReleaseKeyProvider.Software,releaseKeyInfo.Provider);
				byte[] arrayManifest=Encoding.UTF8.GetBytes("ReleaseVersion=0.4\n");
				byte[] arraySignature=cngReleaseKeyStore.SignManifest(arrayManifest);
				Assert.IsTrue(ReleaseSigning.VerifyManifest(releaseKeyInfo.PublicKey,arrayManifest,arraySignature));
				using CngKey cngKey=CngKey.Open(keyName,CngProvider.MicrosoftSoftwareKeyStorageProvider);
				Assert.AreEqual(CngExportPolicies.None,cngKey.ExportPolicy);
				Assert.AreEqual("",CngReleaseKeyStore.CheckKept(cngKey,sddl),"The access list was kept as given.");
				Assert.ThrowsExactly<CryptographicException>(() => cngKey.Export(CngKeyBlobFormat.EccPrivateBlob),"The private key never leaves the store.");
			}
			finally {
				cngReleaseKeyStore.Delete();
			}
			Assert.IsFalse(CngKey.Exists(keyName,CngProvider.MicrosoftSoftwareKeyStorageProvider),"The test key is deleted.");
		}
	}
}
