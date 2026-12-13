// ReleaseInstaller, the copy both the copier and the updater service use (UPDATE-SVC, docs/specs/update-service.md sections 6.3 and 6.4): a
// file in use is refused for the copier and renamed and replaced for the service; the renamed leftovers are deleted at the next start; the
// program-folder rules (under Program Files, no reparse point, nothing under Updater\). Temporary folders only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace UpdaterServiceTests {
	[TestClass]
	public class ReleaseInstallerTests {
		///<summary>The downloaded release of TestRelease, prepared by the runner (so its files and manifest are checked) and installed by hand.
		///</summary>
		private static string PrepareDownload(TestRelease testRelease) {
			OpenPmsDentalUpdater.UpdateRunner updateRunner=testRelease.NewRunner();
			Assert.AreEqual("ok installing",updateRunner.Prepare(new OpenPmsDentalUpdater.UpdateCaller { ProcessId=1,SessionId=1 },
				out OpenPmsDentalUpdater.PreparedUpdate? preparedUpdate).Format());
			return preparedUpdate!.FolderDownload;
		}

		[TestMethod]
		public void AFileInUse_IsRefusedForTheCopier_AndRenamedAndReplacedForTheService() {
			using TestRelease testRelease=new TestRelease("inuse");
			string folderDownload=PrepareDownload(testRelease);
			string pathInUse=Path.Combine(testRelease.FolderProgram,"OpenPmsDental.dll");
			using(FileStream fileStream=new FileStream(pathInUse,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)) {
				ReleaseInstaller releaseInstallerCopier=new ReleaseInstaller(folderDownload,testRelease.FolderProgram,Path.Combine(testRelease.FolderTemp,"copier"));
				Assert.AreEqual(ReleaseInstallOutcome.FilesInUse,releaseInstallerCopier.Install().Outcome);
				ReleaseInstaller releaseInstallerService=new ReleaseInstaller(folderDownload,testRelease.FolderProgram,Path.Combine(testRelease.FolderTemp,"service"));
				releaseInstallerService.DoReplaceFilesInUse=true;
				ReleaseInstallResult releaseInstallResult=releaseInstallerService.Install();
				Assert.AreEqual(ReleaseInstallOutcome.Installed,releaseInstallResult.Outcome,releaseInstallResult.Error);
			}
			Assert.AreEqual("synthetic program new",File.ReadAllText(pathInUse));
			string[] arrayRenamed=Directory.GetFiles(testRelease.FolderProgram,"*"+ReleaseInstaller.RENAMED_SUFFIX);
			Assert.AreEqual(1,arrayRenamed.Length,"The file in use was renamed.");
			Assert.AreEqual(1,ReleaseInstaller.DeleteRenamedLeftovers(testRelease.FolderProgram),"Deleted at the next start.");
			Assert.AreEqual(0,Directory.GetFiles(testRelease.FolderProgram,"*"+ReleaseInstaller.RENAMED_SUFFIX).Length);
			Assert.IsTrue(File.Exists(Path.Combine(testRelease.FolderProgram,ReleaseManifest.FILE_NAME)),"The manifest is written last.");
		}

		[TestMethod]
		public void ProgramFolderRules_UnderProgramFiles_NoReparsePoint_NothingUnderUpdater() {
			string folderRoot=TestPaths.NewTempFolder("rules");
			try {
				string folderProgramFiles=Path.Combine(folderRoot,"Program Files");
				string folderProgram=Path.Combine(folderProgramFiles,"Open PMS - Dental");
				Directory.CreateDirectory(Path.Combine(folderProgram,"Updater"));
				Assert.IsTrue(ProgramFolderRules.IsUnderProgramFiles(folderProgram,folderProgramFiles));
				Assert.IsFalse(ProgramFolderRules.IsUnderProgramFiles(Path.Combine(folderProgram,"Missing"),folderProgramFiles),"Only a folder that exists.");
				Assert.IsTrue(ProgramFolderRules.IsUnderProgramFiles(Path.Combine(folderProgram,"Updater"),folderProgramFiles));
				Assert.IsFalse(ProgramFolderRules.IsUnderProgramFiles(folderProgramFiles,folderProgramFiles),"The Program Files folder itself is not a program folder.");
				Assert.IsFalse(ProgramFolderRules.IsUnderProgramFiles(Path.Combine(folderRoot,"Program Files (x86)","Open PMS - Dental"),folderProgramFiles));
				Assert.IsFalse(ProgramFolderRules.IsUnderProgramFiles(Path.Combine(folderProgram,"..","..","elsewhere"),folderProgramFiles));
				Assert.IsTrue(ProgramFolderRules.IsUnderUpdaterFolder(@"Updater\OpenPmsDentalUpdater.dll"));
				Assert.IsTrue(ProgramFolderRules.IsUnderUpdaterFolder(@"updater\x.dll"),"Case-insensitive, as Windows is.");
				Assert.IsTrue(ProgramFolderRules.IsUnderUpdaterFolder("Updater/x.dll"));
				Assert.IsFalse(ProgramFolderRules.IsUnderUpdaterFolder("OpenPmsDentalUpdater.dll"),"The updater's files at the top of the program folder are the release's.");
				Assert.IsFalse(ProgramFolderRules.IsUnderUpdaterFolder(@"Helper32\Updater.dll"));
				string folderLink=Path.Combine(folderProgramFiles,"Linked");
				try {
					Directory.CreateSymbolicLink(folderLink,Path.Combine(folderRoot,"elsewhere"));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					return;//Directory links need developer mode or the privilege here; the rest is checked.
				}
				Directory.CreateDirectory(Path.Combine(folderRoot,"elsewhere","Open PMS - Dental"));
				Assert.IsFalse(ProgramFolderRules.IsUnderProgramFiles(Path.Combine(folderLink,"Open PMS - Dental"),folderProgramFiles),"No reparse point on the way.");
			}
			finally {
				TestPaths.DeleteFolder(folderRoot);
			}
		}
	}
}
