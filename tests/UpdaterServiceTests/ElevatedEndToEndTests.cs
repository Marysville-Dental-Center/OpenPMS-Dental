// The updater's end-to-end check on a real Windows (UPDATE-SVC, docs/specs/update-service.md section 10): only for the owner, through
// tools/updater/Test-UpdaterElevated.ps1, elevated, on a test computer. Every ordinary run skips it (Inconclusive). It lays out a test program
// folder under Program Files, a scratch database updsvc_e2e on 127.0.0.1, installs the service with install-quiet, makes the release key with
// the signer, publishes a signed release, runs the trust step (the owner answers its question) and has the service install the release.
// Everything it made is removed at the end: the service, the trusted key, the release key, the folder and the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	[TestClass]
	public class ElevatedEndToEndTests {
		///<summary>Set by Test-UpdaterElevated.ps1; without it the test is skipped.</summary>
		public const string ENV_RUN="OPMS_UPDATER_ELEVATED";
		///<summary>The built program folder the script names (OpenPmsDental\bin\Debug of the repository).</summary>
		public const string ENV_BUILD="OPMS_UPDATER_E2E_BUILD";
		public const string DATABASE_NAME="updsvc_e2e";
		public const string FOLDER_NAME="Open PMS - Dental E2E";
		private const string MARKER_FILE_NAME="UpdaterE2E-marker.txt";
		private const string CONNECTION_SERVER="Server=127.0.0.1;Port=3306;User ID=root;Password=;";

		[TestMethod]
		[TestCategory("Elevated")]
		public void Elevated_InstallTrustAndUpdate_OnATestComputer() {
			if(Environment.GetEnvironmentVariable(ENV_RUN)!="1") {
				Assert.Inconclusive("Only through tools/updater/Test-UpdaterElevated.ps1, run by the owner.");
			}
			using(WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent()) {
				if(!new WindowsPrincipal(windowsIdentity).IsInRole(WindowsBuiltInRole.Administrator)) {
					Assert.Inconclusive("Not elevated.");
				}
			}
			string folderBuild=Environment.GetEnvironmentVariable(ENV_BUILD)??"";
			Assert.IsTrue(File.Exists(Path.Combine(folderBuild,ProgramNames.UpdaterExeFileName)),"The build folder has no updater: "+folderBuild);
			string folderProgramFiles=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
			string folderProgram=Path.Combine(folderProgramFiles,FOLDER_NAME);
			//Never on a computer that runs the program: no updater service, trusted key or release key may exist, and no program folder.
			Assert.IsFalse(IsServiceInstalled(),"An updater service is installed here; run this on a test computer only.");
			Assert.IsNull(Registry.LocalMachine.OpenSubKey(RegistryTrustedKeyStore.KEY_PATH),"This computer trusts a release key; test computer only.");
			Assert.IsFalse(HasMachineKey(),"This computer has a release key; test computer only.");
			Assert.IsFalse(Directory.Exists(Path.Combine(folderProgramFiles,"Open PMS - Dental")),"The program is installed here; test computer only.");
			Assert.IsFalse(Directory.Exists(folderProgram),"The test folder is left from an earlier run: "+folderProgram);
			bool isKeyMade=false;
			try {
				//1. The test program folder and its database.
				Log("Copying the build into "+folderProgram);
				CopyFolder(folderBuild,folderProgram);
				File.WriteAllText(Path.Combine(folderProgram,"FreeDentalConfig.xml"),"<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<ConnectionSettings>\r\n"
					+"  <DatabaseConnection>\r\n    <ComputerName>127.0.0.1</ComputerName>\r\n    <Database>"+DATABASE_NAME+"</Database>\r\n"
					+"    <User>root</User>\r\n    <Password></Password>\r\n    <MySQLPassHash></MySQLPassHash>\r\n    <NoShowOnStartup>True</NoShowOnStartup>\r\n"
					+"  </DatabaseConnection>\r\n  <DatabaseType>MySql</DatabaseType>\r\n  <UseDynamicMode>False</UseDynamicMode>\r\n</ConnectionSettings>\r\n");
				File.WriteAllText(Path.Combine(folderProgram,MARKER_FILE_NAME),"Synthetic file of the updater's end-to-end check.\r\n");
				MakeDatabase();
				//2. install-quiet: the service, its folder and its access lists.
				Log("install-quiet");
				Assert.AreEqual(UpdaterSetup.EXIT_OK,RunUpdater(folderProgram,"install-quiet"),"install-quiet");
				Assert.IsTrue(IsServiceInstalled());
				using(ServiceController serviceController=new ServiceController(ProgramNames.UpdaterServiceName)) {
					serviceController.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(60));
				}
				using(RegistryKey registryKeyService=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+ProgramNames.UpdaterServiceName)!) {
					Assert.AreEqual("LocalSystem",registryKeyService.GetValue("ObjectName") as string);
					string imagePath=registryKeyService.GetValue("ImagePath") as string??"";
					StringAssert.Contains(imagePath,Path.Combine(folderProgram,ProgramNames.UpdaterFolderName,ProgramNames.UpdaterExeFileName));
				}
				StringAssert.StartsWith(RunSc("sdshow "+ProgramNames.UpdaterServiceName).Trim(),ScServiceRegistrar.SERVICE_SDDL);
				AssertOnlyAdministratorsWrite(Path.Combine(folderProgram,ProgramNames.UpdaterFolderName));
				UpdaterClient updaterClient=new UpdaterClient(30000);
				Assert.AreEqual("ok idle",updaterClient.Send("status")?.Format());
				//3. The release key, made by the signer in the TPM or the software provider: a machine key that cannot be exported.
				Log("Creating the release key (the signer asks for administrator rights; the prompt is skipped when already elevated)");
				ReleaseSignerClient releaseSignerClient=new ReleaseSignerClient(Path.Combine(folderProgram,ProgramNames.ReleaseSignerExeFileName),
					new ShellElevatedRunner(),TimeSpan.FromMinutes(5));
				ReleaseKeyCreateResult releaseKeyCreateResult=releaseSignerClient.CreateKey(isReplace:false);
				Assert.IsTrue(releaseKeyCreateResult.IsCreated,releaseKeyCreateResult.Reason);
				isKeyMade=true;
				Log("Release key in the "+releaseKeyCreateResult.Provider+" provider");
				AssertMachineKeyNotExportable();
				string fingerprint=ReleaseSigning.ComputeFingerprint(releaseKeyCreateResult.PublicKey);
				//4. A signed release of the folder, newer than the installed build, with the key row.
				ReleaseIdentity releaseIdentity=new ReleaseIdentity { ReleaseVersion="99.0",BuildId="e2e"+new string('0',61),
					BuildUtc=DateTime.UtcNow,Runtime=ReleaseRuntime.GetRunning() };
				ReleaseManifest releaseManifest=ForkReleases.BuildRelease(folderProgram,releaseIdentity,"E2E-SERVER",DateTime.UtcNow,out byte[] arrayArchive);
				Assert.IsTrue(releaseManifest.ListFiles.Any(x => x.RelativePath==MARKER_FILE_NAME),"The marker is in the release.");
				byte[] arrayManifest=Encoding.UTF8.GetBytes(releaseManifest.Serialize());
				ReleaseSignResult releaseSignResult=releaseSignerClient.Sign(arrayManifest,ReleaseSigning.ShortFingerprint(fingerprint));
				Assert.IsTrue(releaseSignResult.IsSigned,releaseSignResult.Reason);
				Assert.IsTrue(ReleaseSigning.VerifyManifest(releaseKeyCreateResult.PublicKey,arrayManifest,releaseSignResult.Signature));
				PublishRows(arrayManifest,arrayArchive,ReleaseSignatureRow.Create(arrayManifest,releaseSignResult.Signature,releaseSignResult.PublicKey).Serialize(),
					ReleaseKeyRow.Create(releaseKeyCreateResult.PublicKey,releaseKeyCreateResult.Provider,Environment.MachineName,DateTime.UtcNow).Serialize());
				//5. Without a trusted key the service refuses.
				Assert.AreEqual("refused "+UpdaterCodes.NO_TRUSTED_KEY,updaterClient.Send("update")?.Format());
				//6. The trust step: the owner reads the fingerprint and answers Yes.
				Log("The trust step asks whether to trust the key "+ReleaseSigning.FormatFingerprint(fingerprint)+": answer Yes.");
				Assert.AreEqual(UpdaterSetup.EXIT_OK,RunUpdater(folderProgram,"trust"),"trust");
				using(RegistryKey registryKeyTrusted=Registry.LocalMachine.OpenSubKey(RegistryTrustedKeyStore.KEY_PATH)!) {
					Assert.AreEqual(fingerprint,registryKeyTrusted.GetValue(UpdaterRegistry.VALUE_TRUSTED_FINGERPRINT) as string);
					RegistrySecurity registrySecurity=registryKeyTrusted.GetAccessControl();
					Assert.IsTrue(registrySecurity.AreAccessRulesProtected,"The trusted key's access list is protected.");
				}
				//7. The update: the marker removed now comes back with the release.
				File.Delete(Path.Combine(folderProgram,MARKER_FILE_NAME));
				Log("update (the program starts afterwards against the scratch database and reports it; close it)");
				Assert.AreEqual("ok installing",updaterClient.Send("update")?.Format());
				string status=WaitWhileInstalling(updaterClient);
				Assert.AreEqual("ok idle",status,"The install ended well.");
				Assert.IsTrue(File.Exists(Path.Combine(folderProgram,MARKER_FILE_NAME)),"The release was installed.");
				Assert.IsTrue(File.Exists(Path.Combine(folderProgram,ReleaseManifest.FILE_NAME)),"Its manifest was written.");
				//8. A manifest changed after signing is refused.
				byte[] arrayChanged=Encoding.UTF8.GetBytes(releaseManifest.Serialize().Replace("PublishedBy=E2E-SERVER","PublishedBy=E2E-OTHER"));
				Assert.AreNotEqual(Convert.ToBase64String(arrayManifest),Convert.ToBase64String(arrayChanged));
				ReplaceRow(ForkReleasePartTypeNumber.ProgramManifest,ForkReleaseParts.FILE_NAME_PROGRAM_MANIFEST,Convert.ToBase64String(arrayChanged));
				string answerChanged=updaterClient.Send("update")?.Format()??"";
				Assert.IsTrue(answerChanged=="refused "+UpdaterCodes.WRONG_SIGNATURE || answerChanged=="refused "+UpdaterCodes.NOT_SIGNED,answerChanged);
				Log("All steps passed.");
			}
			finally {
				CleanUp(folderProgram,isKeyMade);
			}
		}

		private static void Log(string text) {
			Console.WriteLine("[updater e2e] "+text);
		}

		private static bool IsServiceInstalled() {
			return ServiceController.GetServices().Any(x => string.Equals(x.ServiceName,ProgramNames.UpdaterServiceName,StringComparison.OrdinalIgnoreCase));
		}

		private static bool HasMachineKey() {
			foreach(CngProvider cngProvider in new[] { CngProvider.MicrosoftPlatformCryptoProvider,CngProvider.MicrosoftSoftwareKeyStorageProvider }) {
				try {
					if(CngKey.Exists(CngReleaseKeyName,cngProvider,CngKeyOpenOptions.MachineKey)) {
						return true;
					}
				}
				catch(CryptographicException) {
					//No such provider (no TPM).
				}
			}
			return false;
		}

		private static string CngReleaseKeyName {
			get { return OpenPmsDentalReleaseSigner.CngReleaseKeyStore.KEY_NAME; }
		}

		private static void AssertMachineKeyNotExportable() {
			foreach(CngProvider cngProvider in new[] { CngProvider.MicrosoftPlatformCryptoProvider,CngProvider.MicrosoftSoftwareKeyStorageProvider }) {
				bool exists;
				try {
					exists=CngKey.Exists(CngReleaseKeyName,cngProvider,CngKeyOpenOptions.MachineKey);
				}
				catch(CryptographicException) {
					continue;
				}
				if(!exists) {
					continue;
				}
				using CngKey cngKey=CngKey.Open(CngReleaseKeyName,cngProvider,CngKeyOpenOptions.MachineKey);
				Assert.AreEqual(CngExportPolicies.None,cngKey.ExportPolicy);
				Assert.AreEqual("",OpenPmsDentalReleaseSigner.CngReleaseKeyStore.CheckKept(cngKey,OpenPmsDentalReleaseSigner.CngReleaseKeyStore.KEY_SDDL));
				Assert.ThrowsExactly<CryptographicException>(() => cngKey.Export(CngKeyBlobFormat.EccPrivateBlob));
				return;
			}
			Assert.Fail("The release key is in neither provider.");
		}

		private static void CopyFolder(string folderSource,string folderDest) {
			foreach(string pathSource in Directory.GetFiles(folderSource,"*",SearchOption.AllDirectories)) {
				string relative=Path.GetRelativePath(folderSource,pathSource);
				if(relative.StartsWith(ProgramNames.UpdaterFolderName+"\\",StringComparison.OrdinalIgnoreCase)) {
					continue;
				}
				string pathDest=Path.Combine(folderDest,relative);
				Directory.CreateDirectory(Path.GetDirectoryName(pathDest)!);
				File.Copy(pathSource,pathDest);
			}
		}

		private static int RunUpdater(string folderProgram,string verb) {
			ProcessStartInfo processStartInfo=new ProcessStartInfo(Path.Combine(folderProgram,ProgramNames.UpdaterExeFileName),verb) { UseShellExecute=false };
			using Process process=Process.Start(processStartInfo)!;
			Assert.IsTrue(process.WaitForExit(TimeSpan.FromMinutes(5)),verb+" did not end");
			return process.ExitCode;
		}

		private static string RunSc(string arguments) {
			ProcessStartInfo processStartInfo=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe"),arguments) {
				UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true };
			using Process process=Process.Start(processStartInfo)!;
			string output=process.StandardOutput.ReadToEnd();
			process.WaitForExit();
			return output;
		}

		private static void AssertOnlyAdministratorsWrite(string folder) {
			DirectorySecurity directorySecurity=new DirectoryInfo(folder).GetAccessControl();
			string[] arrayAllowedWriters={ new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null).Value,
				new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null).Value,"S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464" };
			const FileSystemRights writeRights=FileSystemRights.WriteData|FileSystemRights.AppendData|FileSystemRights.Delete|FileSystemRights.ChangePermissions
				|FileSystemRights.TakeOwnership|FileSystemRights.WriteAttributes|FileSystemRights.WriteExtendedAttributes;
			foreach(FileSystemAccessRule rule in directorySecurity.GetAccessRules(true,true,typeof(SecurityIdentifier))) {
				if(rule.AccessControlType==AccessControlType.Allow && (rule.FileSystemRights&writeRights)!=0) {
					Assert.IsTrue(arrayAllowedWriters.Contains(rule.IdentityReference.Value),"Only SYSTEM, Administrators and TrustedInstaller write Updater\\: "
						+rule.IdentityReference.Value);
				}
			}
		}

		private static string WaitWhileInstalling(UpdaterClient updaterClient) {
			DateTime dateTimeEnd=DateTime.UtcNow.AddMinutes(10);
			while(DateTime.UtcNow<dateTimeEnd) {
				Thread.Sleep(2000);
				string? status=updaterClient.Send("status")?.Format();
				if(status!=null && status!="ok installing") {
					return status;
				}
			}
			return "still installing after 10 minutes";
		}

		private static void MakeDatabase() {
			using MySqlConnection mySqlConnection=new MySqlConnection(DevDbTls.Apply(CONNECTION_SERVER));
			mySqlConnection.Open();
			foreach(string sql in new[] {
				"DROP DATABASE IF EXISTS "+DATABASE_NAME,
				"CREATE DATABASE "+DATABASE_NAME+" CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci",
				"CREATE TABLE "+DATABASE_NAME+".preference (PrefNum bigint NOT NULL AUTO_INCREMENT,PrefName varchar(255) NOT NULL DEFAULT '',"
					+"ValueString mediumtext NOT NULL,Comments text,PRIMARY KEY (PrefNum))",
				"CREATE TABLE "+DATABASE_NAME+".forkreleasepart (ForkReleasePartNum bigint NOT NULL AUTO_INCREMENT,PartType tinyint NOT NULL,"
					+"FileName varchar(255) NOT NULL,DateCreated date NOT NULL DEFAULT '0001-01-01',RawBase64 longtext NOT NULL,"
					+"PRIMARY KEY (ForkReleasePartNum),UNIQUE KEY PartTypeFileName (PartType,FileName)) ENGINE=MyISAM",
				"INSERT INTO "+DATABASE_NAME+".preference (PrefName,ValueString) VALUES ('WebServiceServerName','E2E-SERVER'),"
					+"('UpdateInProgressOnComputerName','')",
			}) {
				using MySqlCommand mySqlCommand=new MySqlCommand(sql,mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
		}

		private static void PublishRows(byte[] arrayManifest,byte[] arrayArchive,string signatureRow,string keyRow) {
			ReplaceRow(ForkReleasePartTypeNumber.ProgramManifest,ForkReleaseParts.FILE_NAME_PROGRAM_MANIFEST,Convert.ToBase64String(arrayManifest));
			string archiveBase64=Convert.ToBase64String(arrayArchive);
			const int segmentChars=4*1024*1024;//A multiple of 4, so each segment is whole base64.
			for(int i=0;i*segmentChars<archiveBase64.Length;i++) {
				int start=i*segmentChars;
				ReplaceRow(ForkReleasePartTypeNumber.ProgramSegment,"ForkRelease.zip."+i.ToString("D5"),
					archiveBase64.Substring(start,Math.Min(segmentChars,archiveBase64.Length-start)));
			}
			ReplaceRow(ForkReleasePartTypeNumber.ProgramManifestSignature,ForkReleaseParts.FILE_NAME_PROGRAM_SIGNATURE,ReleaseSigning.EncodeRow(signatureRow));
			ReplaceRow(ForkReleasePartTypeNumber.ReleaseKey,ForkReleaseParts.FILE_NAME_RELEASE_KEY,ReleaseSigning.EncodeRow(keyRow));
		}

		private static void ReplaceRow(ForkReleasePartTypeNumber partType,string fileName,string rawBase64) {
			using MySqlConnection mySqlConnection=new MySqlConnection(DevDbTls.Apply(CONNECTION_SERVER+"Database="+DATABASE_NAME+";"));
			mySqlConnection.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("REPLACE INTO forkreleasepart (PartType,FileName,DateCreated,RawBase64) "
				+"VALUES (@PartType,@FileName,CURDATE(),@RawBase64)",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@PartType",(int)partType);
			mySqlCommand.Parameters.AddWithValue("@FileName",fileName);
			mySqlCommand.Parameters.AddWithValue("@RawBase64",rawBase64);
			mySqlCommand.ExecuteNonQuery();
		}

		private static void CleanUp(string folderProgram,bool isKeyMade) {
			List<string> listProblems=new List<string>();
			void Try(string what,Action action) {
				try {
					action();
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException
					|| ex is CryptographicException || ex is MySqlException || ex is System.ComponentModel.Win32Exception)
				{
					listProblems.Add(what+": "+ex.Message);
				}
			}
			if(File.Exists(Path.Combine(folderProgram,ProgramNames.UpdaterExeFileName))) {
				Try("uninstall",() => RunUpdater(folderProgram,"uninstall"));
			}
			//The program the service started after the update, from the test folder only.
			Try("the test program",() => {
				foreach(Process process in Process.GetProcessesByName(ProgramNames.ProcessName)) {
					using(process) {
						string path="";
						try {
							path=process.MainModule?.FileName??"";
						}
						catch(System.ComponentModel.Win32Exception) {
							continue;
						}
						if(path.StartsWith(folderProgram+"\\",StringComparison.OrdinalIgnoreCase)) {
							process.Kill();
							process.WaitForExit(10000);
						}
					}
				}
			});
			if(isKeyMade) {
				Try("the release key",() => new OpenPmsDentalReleaseSigner.CngReleaseKeyStore().Delete());
			}
			Try("the trusted key",() => Registry.LocalMachine.DeleteSubKeyTree(RegistryTrustedKeyStore.KEY_PATH,throwOnMissingSubKey:false));
			Try("the folder",() => {
				for(int i=0;i<10 && Directory.Exists(folderProgram);i++) {
					try {
						Directory.Delete(folderProgram,recursive:true);
					}
					catch(IOException) when(i<9) {
						Thread.Sleep(2000);//The service's files are freed as it stops.
					}
				}
			});
			Try("the database",() => {
				using MySqlConnection mySqlConnection=new MySqlConnection(DevDbTls.Apply(CONNECTION_SERVER));
				mySqlConnection.Open();
				using MySqlCommand mySqlCommand=new MySqlCommand("DROP DATABASE IF EXISTS "+DATABASE_NAME,mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			});
			foreach(string problem in listProblems) {
				Log("Clean-up: "+problem);
			}
		}
	}
}
