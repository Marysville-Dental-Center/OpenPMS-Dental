// UPDATE-API (docs/specs/update-through-api.md, section 4): a computer that goes off while the program folder is changed. The service puts the release before back when it starts, before it empties
// its folder, and only from a folder that nobody else can write to.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	[TestClass]
	public class InterruptedInstallTests {
		private readonly List<string> _listLog=new List<string>();
		private string _folderRoot="";
		private string _folderProgram="";
		private string _folderWork="";

		[TestInitialize]
		public void TestInitialize() {
			_folderRoot=TestPaths.NewTempFolder("interrupted");
			_folderProgram=Path.Combine(_folderRoot,"Program");
			_folderWork=Path.Combine(_folderRoot,"work");
			TestRelease.WriteProgram(_folderProgram,"before");
			Directory.CreateDirectory(Path.Combine(_folderProgram,"Helper32"));
			File.WriteAllText(Path.Combine(_folderProgram,"Helper32","OpenPmsDentalHelper32.exe"),"synthetic helper before");
			File.WriteAllText(Path.Combine(_folderProgram,ReleaseManifest.FILE_NAME),"synthetic manifest before");
			//As ReleaseInstaller leaves it when the computer goes off after some files: everything kept, the marker written, two files changed and one added.
			string folderKept=WorkFolder.GetFolderKept(_folderWork);
			List<string> listOld=GetFiles();
			foreach(string relative in listOld) {
				Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folderKept,relative))!);
				File.Copy(Path.Combine(_folderProgram,relative),Path.Combine(folderKept,relative));
			}
			InterruptedInstall.Write(WorkFolder.GetPathMarker(_folderWork),_folderProgram,folderKept,listOld,listOld.Concat(new[] { "Added.dll" }));
			File.WriteAllText(Path.Combine(_folderProgram,"OpenPmsDental.dll"),"half");
			File.WriteAllText(Path.Combine(_folderProgram,"Helper32","OpenPmsDentalHelper32.exe"),"synthetic helper after");
			File.WriteAllText(Path.Combine(_folderProgram,"Added.dll"),"added");
		}

		[TestCleanup]
		public void TestCleanup() {
			TestPaths.DeleteFolder(_folderRoot);
		}

		private List<string> GetFiles() {
			return Directory.GetFiles(_folderProgram,"*",SearchOption.AllDirectories).Select(x => Path.GetRelativePath(_folderProgram,x)).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		private bool Begin(string problem="") {
			return WorkFolder.Begin(_folderProgram,_folderWork,x => Directory.CreateDirectory(x),x => problem,_listLog.Add);
		}

		private void AssertAsBefore() {
			Assert.AreEqual("synthetic program before",File.ReadAllText(Path.Combine(_folderProgram,"OpenPmsDental.dll")));
			Assert.AreEqual("synthetic helper before",File.ReadAllText(Path.Combine(_folderProgram,"Helper32","OpenPmsDentalHelper32.exe")));
			Assert.IsFalse(File.Exists(Path.Combine(_folderProgram,"Added.dll")),"A file that only the new release has is gone.");
		}

		[TestMethod]
		public void AtTheStart_TheReleaseBeforeIsBack_AndTheFolderEmptyAfterwards() {
			Assert.IsTrue(Begin(),string.Join("\r\n",_listLog));
			AssertAsBefore();
			Assert.AreEqual(0,Directory.GetFileSystemEntries(_folderWork).Length);
			Assert.IsTrue(_listLog.Single().Contains("2 files"),_listLog.Single());
			Assert.IsTrue(Begin(),"The next start has nothing to do.");
			Assert.AreEqual(1,_listLog.Count);
		}

		[TestMethod]
		public void CutOffAgain_ItBeginsAgain() {
			using(new FileStream(Path.Combine(_folderProgram,"Added.dll"),FileMode.Open,FileAccess.Read,FileShare.None)) {
				Assert.IsFalse(Begin(),"One file can't be taken away yet.");
				Assert.IsTrue(File.Exists(WorkFolder.GetPathMarker(_folderWork)),"The marker and the kept files stay.");
			}
			Assert.IsTrue(Begin(),string.Join("\r\n",_listLog));
			AssertAsBefore();
		}

		[TestMethod]
		public void AFolderThatOthersMayWriteTo_IsNotTouched() {
			Assert.IsFalse(Begin("others may write"));
			Assert.AreEqual("half",File.ReadAllText(Path.Combine(_folderProgram,"OpenPmsDental.dll")));
			Assert.IsTrue(File.Exists(WorkFolder.GetPathMarker(_folderWork)));
		}

		[TestMethod]
		public void AChangedKeptFile_OrAMarkerOfSomethingElse_ChangesNothing() {
			string pathMarker=WorkFolder.GetPathMarker(_folderWork);
			string marker=File.ReadAllText(pathMarker);
			string pathKept=Path.Combine(WorkFolder.GetFolderKept(_folderWork),"OpenPmsDental.exe");
			byte[] arrayKept=File.ReadAllBytes(pathKept);
			File.WriteAllText(pathKept,"somebody else's");
			Assert.IsFalse(Begin(),"A kept file that isn't what it was, though it is not even needed.");
			File.WriteAllBytes(pathKept,arrayKept);
			foreach(string changed in new[] { marker.Replace("Old\tOpenPmsDental.exe","Old\t..\\outside.exe"),marker.Replace("New\tAdded.dll","New\tUpdater\\OpenPmsDentalUpdater.exe"),
				marker.Replace("\\install\\local","\\elsewhere"),marker.Replace("Folder\t"+_folderProgram,"Folder\tC:\\Windows"),marker.Substring(0,marker.Length-3),"" })
			{
				Assert.AreNotEqual(marker,changed);
				File.WriteAllText(pathMarker,changed);
				Assert.IsFalse(Begin());
				Assert.AreEqual("half",File.ReadAllText(Path.Combine(_folderProgram,"OpenPmsDental.dll")));
			}
			File.WriteAllText(pathMarker,marker);
			Assert.IsTrue(Begin());
			AssertAsBefore();
		}

		///<summary>Until it is put back, no update begins, as it would overwrite the kept files; the next request tries it first.</summary>
		[TestMethod]
		public void NoUpdateBegins_BeforeItIsPutBack() {
			using TestRelease testRelease=new TestRelease("interrupted-next");
			string folderKept=WorkFolder.GetFolderKept(testRelease.FolderTemp);
			Directory.CreateDirectory(folderKept);
			File.WriteAllText(Path.Combine(folderKept,"OpenPmsDental.dll"),"synthetic program installed");
			InterruptedInstall.Write(WorkFolder.GetPathMarker(testRelease.FolderTemp),testRelease.FolderProgram,folderKept,new[] { "OpenPmsDental.dll" },new[] { "OpenPmsDental.dll" });
			string pathProgram=Path.Combine(testRelease.FolderProgram,"OpenPmsDental.dll");
			File.WriteAllText(pathProgram,"half");
			File.WriteAllText(Path.Combine(folderKept,"OpenPmsDental.dll"),"changed");
			UpdateCaller updateCaller=new UpdateCaller { ProcessId=1,SessionId=2 };
			Assert.AreEqual("refused copy-failed",testRelease.NewRunner().Prepare(updateCaller,out _).Format());
			File.WriteAllText(Path.Combine(folderKept,"OpenPmsDental.dll"),"synthetic program installed");
			UpdateRunner updateRunner=testRelease.NewRunner();
			Assert.AreEqual("ok installing",updateRunner.Prepare(updateCaller,out PreparedUpdate? preparedUpdate).Format(),string.Join("\r\n",testRelease.ListLog));
			Assert.AreEqual("synthetic program installed",File.ReadAllText(pathProgram));
			Assert.AreEqual(ReleaseInstallOutcome.Installed,updateRunner.Install(preparedUpdate!,updateCaller));
			Assert.IsFalse(File.Exists(WorkFolder.GetPathMarker(testRelease.FolderTemp)),"An update that ended leaves no marker.");
			UpdateRunner updateRunnerNotReady=testRelease.NewRunner();
			updateRunnerNotReady.IsFolderReady=false;
			Assert.AreEqual("refused copy-failed",updateRunnerNotReady.Prepare(updateCaller,out _).Format());
		}

		[TestMethod]
		public void TheRights_OnlyTheSystemAndTheAdministratorsWrite() {
			SecurityIdentifier Sid(WellKnownSidType wellKnownSidType) => new SecurityIdentifier(wellKnownSidType,null);
			DirectorySecurity Make(WellKnownSidType owner,params (WellKnownSidType who,FileSystemRights rights)[] arrayRules) {
				DirectorySecurity directorySecurity=new DirectorySecurity();
				directorySecurity.SetOwner(Sid(owner));
				foreach((WellKnownSidType who,FileSystemRights rights) in arrayRules) {
					directorySecurity.AddAccessRule(new FileSystemAccessRule(Sid(who),rights,AccessControlType.Allow));
				}
				return directorySecurity;
			}
			Assert.AreEqual("",PrivateFolder.GetProblem(Make(WellKnownSidType.LocalSystemSid,(WellKnownSidType.LocalSystemSid,FileSystemRights.FullControl),(WellKnownSidType.BuiltinAdministratorsSid,FileSystemRights.FullControl))));
			Assert.AreEqual("",PrivateFolder.GetProblem(Make(WellKnownSidType.BuiltinAdministratorsSid,(WellKnownSidType.BuiltinUsersSid,FileSystemRights.ReadAndExecute))),"Reading does no harm.");
			Assert.AreEqual("another owner",PrivateFolder.GetProblem(Make(WellKnownSidType.BuiltinUsersSid,(WellKnownSidType.LocalSystemSid,FileSystemRights.FullControl))));
			foreach(FileSystemRights fileSystemRights in new[] { FileSystemRights.CreateFiles,FileSystemRights.CreateDirectories,FileSystemRights.Modify,FileSystemRights.ChangePermissions,FileSystemRights.FullControl }) {
				Assert.AreEqual("others may write",PrivateFolder.GetProblem(Make(WellKnownSidType.LocalSystemSid,(WellKnownSidType.BuiltinUsersSid,fileSystemRights))),fileSystemRights.ToString());
			}
			Assert.AreNotEqual("",PrivateFolder.GetProblem(_folderWork),"This test's folder belongs to a user.");
			Assert.AreEqual("missing",PrivateFolder.GetProblem(Path.Combine(_folderRoot,"nothing")));
		}

		[TestMethod]
		public void AJunctionInThePath_IsAProblem() {
			string junction=Path.Combine(_folderRoot,"junction");
			using(System.Diagnostics.Process process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe","/c mklink /J \""+junction+"\" \""+_folderWork+"\"") {
				CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true })!)
			{
				process.WaitForExit();
			}
			Assert.IsTrue(Directory.Exists(Path.Combine(junction,"install")),"The junction was made.");
			Assert.AreEqual("a link in its path",PrivateFolder.GetProblem(Path.Combine(junction,"install")));
			Directory.Delete(junction);
		}
	}
}
