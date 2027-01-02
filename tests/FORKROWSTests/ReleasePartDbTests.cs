// FORK-ROWS (docs/specs/fork-rows.md, section 4) on the scratch database: ForkReleaseParts replaces a part and reads it back, and a publish
// during FORK-ROWS-1 writes the release to forkreleasepart, which the program reads, and the same rows to documentmisc, where a release before
// FORK-ROWS (DocumentMiscs.GetForkReleaseManifest) finds the same release. Synthetic files in a temporary folder only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FORKROWSTests {
	[TestClass]
	public class ReleasePartDbTests {
		private readonly List<string> _listFolders=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			ForkRowsDb.Begin();
			ForkRowsDb.Execute("DELETE FROM forkreleasepart");
			ForkRowsDb.Execute("DELETE FROM documentmisc WHERE DocMiscType IN (100,101,102,103)");
			SignedReleasesOnly.FuncTrustedKeyOverride=() => null;//whatever key an administrator confirmed on the computer of the tests
		}

		[TestCleanup]
		public void TestCleanup() {
			SignedReleasesOnly.FuncTrustedKeyOverride=null;
			foreach(string folder in _listFolders) {
				try {
					Directory.Delete(folder,true);
				}
				catch(IOException) {
					//Left in the temp folder.
				}
			}
		}

		private static string Base64(string text) {
			return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
		}

		[TestMethod]
		public void Replace_WritesThePart_AndTheReadersReadIt() {
			Assert.IsNull(ForkReleaseParts.GetManifest(isRuntime:false),"Nothing published.");
			Assert.AreEqual(0,ForkReleaseParts.GetSegments(isRuntime:false).Count);
			ForkReleaseParts.Replace(isRuntime:true,Base64("runtime"),new List<string> { Base64("r1") });
			ForkReleaseParts.Replace(isRuntime:false,Base64("program"),new List<string> { Base64("p1"),Base64("p2"),Base64("p3") });
			ForkReleasePart forkReleasePartManifest=ForkReleaseParts.GetManifest(isRuntime:false);
			Assert.AreEqual(ForkReleaseParts.FILE_NAME_PROGRAM_MANIFEST,forkReleasePartManifest.FileName);
			Assert.AreEqual(Base64("program"),forkReleasePartManifest.RawBase64);
			CollectionAssert.AreEqual(new[] { "0001","0002","0003" },ForkReleaseParts.GetSegments(isRuntime:false).Select(x => x.FileName).ToArray());
			CollectionAssert.AreEqual(new[] { Base64("p1"),Base64("p2"),Base64("p3") },ForkReleaseParts.GetSegments(isRuntime:false).Select(x => x.RawBase64).ToArray());
			Assert.AreEqual(ForkReleaseParts.FILE_NAME_RUNTIME_MANIFEST,ForkReleaseParts.GetManifest(isRuntime:true).FileName);
			Assert.AreEqual(3,ForkReleaseParts.CountForType(ForkReleasePartType.ProgramSegment));
			Assert.AreEqual(1,ForkReleaseParts.CountForType(ForkReleasePartType.RuntimeSegment));
			//Replacing the program part leaves the runtime part and removes the old segments.
			ForkReleaseParts.Replace(isRuntime:false,Base64("program 2"),new List<string> { Base64("q1") });
			Assert.AreEqual(Base64("program 2"),ForkReleaseParts.GetManifest(isRuntime:false).RawBase64);
			Assert.AreEqual(1,ForkReleaseParts.CountForType(ForkReleasePartType.ProgramSegment));
			Assert.AreEqual(1,ForkReleaseParts.CountForType(ForkReleasePartType.ProgramManifest));
			Assert.AreEqual(Base64("runtime"),ForkReleaseParts.GetManifest(isRuntime:true).RawBase64);
			Assert.AreEqual("0",ForkRowsDb.Scalar("SELECT COUNT(*) FROM documentmisc WHERE DocMiscType IN (100,101,102,103)"),"Replace writes the new table only.");
		}

		///<summary>FORK-ROWS-1's window: the release is in both tables, the program reads forkreleasepart, and a release before FORK-ROWS reads the
		///same manifest and segments from documentmisc.</summary>
		[TestMethod]
		public void Publish_WritesBothTables_AndAnOlderReaderFindsTheSameRelease() {
			string folder=Path.Combine(Path.GetTempPath(),"forkrows_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			_listFolders.Add(folder);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDental.exe"),"synthetic program "+Guid.NewGuid());
			File.WriteAllText(Path.Combine(folder,"OpenPmsDentalBusiness.dll"),"synthetic business layer");
			File.WriteAllText(Path.Combine(folder,"UpdateFileCopier.exe"),"synthetic copier");
			ReleaseIdentity releaseIdentity=new ReleaseIdentity { ReleaseVersion="0.0",BuildId=ForkReleases.ComputeBuildId(folder) };
			ReleaseManifest releaseManifest=ForkReleases.Publish(folder,releaseIdentity,"SERVER1",new DateTime(2026,12,12,9,30,0,DateTimeKind.Utc));
			Assert.AreEqual("",releaseManifest.PublishWarning,"Both tables hold the release.");
			ForkReleasePart forkReleasePartManifest=ForkReleaseParts.GetManifest(isRuntime:false);
			DocumentMisc documentMiscManifest=DocumentMiscs.GetForkReleaseManifest();
			Assert.IsNotNull(forkReleasePartManifest);
			Assert.IsNotNull(documentMiscManifest);
			Assert.AreEqual(forkReleasePartManifest.RawBase64,documentMiscManifest.RawBase64,"The same manifest.");
			Assert.AreEqual(forkReleasePartManifest.FileName,documentMiscManifest.FileName);
			CollectionAssert.AreEqual(ForkReleaseParts.GetSegments(isRuntime:false).Select(x => x.FileName+"|"+x.RawBase64).ToList(),
				DocumentMiscs.GetForkReleaseSegments().Select(x => x.FileName+"|"+x.RawBase64).ToList(),"The same segments.");
			Assert.AreEqual(releaseIdentity.BuildId,ForkReleases.GetPublishedManifest(out string error).BuildId);
			Assert.AreEqual("",error);
			//The program reads only the new table: without its rows nothing is published, though documentmisc still holds the release.
			ForkRowsDb.Execute("DELETE FROM forkreleasepart");
			Assert.IsNull(ForkReleases.GetPublishedManifest(out error));
			Assert.AreEqual("",error);
			Assert.IsNotNull(DocumentMiscs.GetForkReleaseManifest());
		}

		///<summary>Step 2026121242 on a release published before FORK-ROWS (its rows in documentmisc only): it copies them, the program downloads and
		///verifies the release from the new table, documentmisc keeps its rows, and a second run copies nothing.</summary>
		[TestMethod]
		public void StepB_CopiesAPublishedRelease_ThatDownloadsFromTheNewTable() {
			string folder=Path.Combine(Path.GetTempPath(),"forkrows_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(Path.Combine(folder,"install"));
			_listFolders.Add(folder);
			File.WriteAllText(Path.Combine(folder,"install","OpenPmsDental.exe"),"synthetic program "+Guid.NewGuid());
			File.WriteAllText(Path.Combine(folder,"install","UpdateFileCopier.exe"),"synthetic copier");
			ReleaseIdentity releaseIdentity=new ReleaseIdentity { ReleaseVersion="0.0",BuildId=ForkReleases.ComputeBuildId(Path.Combine(folder,"install")) };
			ForkReleases.Publish(Path.Combine(folder,"install"),releaseIdentity,"SERVER1",new DateTime(2026,12,1,9,30,0,DateTimeKind.Utc));
			//A runtime part, as a release before FORK-ROWS left it in documentmisc.
			DocumentMiscs.ReplaceForkRuntime(Base64("runtime manifest"),new List<string> { Base64("runtime segment") });
			//As before FORK-ROWS: the release in documentmisc only.
			ForkRowsDb.Execute("DELETE FROM forkreleasepart");
			string documentMiscBefore=ForkRowsDb.Scalar("SELECT GROUP_CONCAT(DocMiscNum,':',DocMiscType,':',FileName,':',MD5(RawBase64) ORDER BY DocMiscNum) FROM documentmisc");
			OpenPmsDentalBusiness.ForkMigrations.SqlForkMigrationStep step=OpenPmsDentalBusiness.ForkMigrations.ForkMigrationRunner.GetSteps()
				.OfType<OpenPmsDentalBusiness.ForkMigrations.SqlForkMigrationStep>().Single(x => x.Level==2026121242);
			OpenPmsDentalBusiness.ForkMigrations.ForkMigrationContext context=new OpenPmsDentalBusiness.ForkMigrations.ForkMigrationContext(ForkRowsDb.DbName);
			step.Apply(context);
			Assert.IsTrue(context.ListChanges.Any(x => x.StartsWith("Copied ") && x.Contains("program part")),string.Join("\r\n",context.ListChanges));
			Assert.IsTrue(context.ListChanges.Any(x => x.StartsWith("Copied ") && x.Contains("runtime part")),string.Join("\r\n",context.ListChanges));
			Assert.AreEqual(ForkRowsDb.Count("documentmisc","DocMiscType IN (100,101,102,103)"),ForkRowsDb.Count("forkreleasepart","1=1"),"Every release row, once.");
			Assert.AreEqual(documentMiscBefore,ForkRowsDb.Scalar("SELECT GROUP_CONCAT(DocMiscNum,':',DocMiscType,':',FileName,':',MD5(RawBase64) ORDER BY DocMiscNum) "
				+"FROM documentmisc"),"documentmisc keeps its rows.");
			Assert.AreEqual(releaseIdentity.BuildId,ForkReleases.GetPublishedManifest(out string error).BuildId,error);
			ReleaseDownloadResult releaseDownloadResult=ForkReleases.DownloadAndVerify(Path.Combine(folder,"pull","ForkRelease"));
			Assert.IsTrue(releaseDownloadResult.IsOk,string.Join("; ",releaseDownloadResult.ListProblems));
			Assert.AreEqual("synthetic copier",File.ReadAllText(Path.Combine(folder,"pull","ForkRelease","UpdateFileCopier.exe")));
			Assert.AreEqual(Base64("runtime manifest"),ForkReleaseParts.GetManifest(isRuntime:true).RawBase64);
			string partsBefore=ForkRowsDb.Scalar("SELECT GROUP_CONCAT(ForkReleasePartNum,':',PartType,':',FileName,':',MD5(RawBase64) ORDER BY ForkReleasePartNum) "
				+"FROM forkreleasepart");
			OpenPmsDentalBusiness.ForkMigrations.ForkMigrationContext contextAgain=new OpenPmsDentalBusiness.ForkMigrations.ForkMigrationContext(ForkRowsDb.DbName);
			step.Apply(contextAgain);
			Assert.IsFalse(contextAgain.ListChanges.Any(x => x.StartsWith("Copied ")),string.Join("\r\n",contextAgain.ListChanges));
			Assert.AreEqual(partsBefore,ForkRowsDb.Scalar("SELECT GROUP_CONCAT(ForkReleasePartNum,':',PartType,':',FileName,':',MD5(RawBase64) ORDER BY "
				+"ForkReleasePartNum) FROM forkreleasepart"));
		}
	}
}
