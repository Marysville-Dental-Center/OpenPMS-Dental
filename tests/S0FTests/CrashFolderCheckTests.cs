// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 2): what is looked at before the practice's folder for crash reports is saved. No network is asked: what the drives stand for is made up here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace S0FTests {
	[TestClass]
	public class CrashFolderCheckTests {
		[TestCleanup]
		public void TestCleanup() {
			CrashFolder.TimeLimit=TimeSpan.FromSeconds(15);
			CrashFolder.FuncGetFolderProblemOverride=null;
		}

		///<summary>S: is a network drive, T: one of which Windows doesn't say what it stands for, C: this computer's, X: none.</summary>
		private static CrashFolderCheck Check(string text) {
			return CrashFolder.CheckText(text,x => x=='S' ? "\\\\server\\share" : x=='T' ? "" : null,x => x=='C');
		}

		[TestMethod]
		[DataRow("","")]
		[DataRow("  ","")]
		[DataRow("\\\\server\\share\\crashes","\\\\server\\share\\crashes")]
		[DataRow(" \"\\\\server\\share\\crashes\\\" ","\\\\server\\share\\crashes")]
		[DataRow("//server/share/crashes","\\\\server\\share\\crashes")]
		[DataRow("\\\\server\\share\\a\\..\\crashes","\\\\server\\share\\crashes")]
		[DataRow("\\\\server\\share\\","\\\\server\\share")]
		[DataRow("S:\\crashes\\","\\\\server\\share\\crashes")]
		[DataRow("S:\\","\\\\server\\share")]
		public void AFolder_IsSavedAsItsNetworkPath(string text,string folder) {
			CrashFolderCheck crashFolderCheck=Check(text);
			Assert.AreEqual("",crashFolderCheck.Problem);
			Assert.AreEqual(folder,crashFolderCheck.Folder);
			Assert.AreEqual(0,crashFolderCheck.Questions.Count);
		}

		[TestMethod]
		[DataRow("https://example.com/crashes","web address")]
		[DataRow("www.example.com","web address")]
		[DataRow("\\\\example.com@SSL\\crashes\\a","web address")]
		[DataRow("\\\\example.com\\DavWWWRoot\\a","web address")]
		[DataRow("\\\\?\\C:\\crashes","not the path")]
		[DataRow("\\\\.\\COM1\\a","not the path")]
		[DataRow("C:\\a:b","not the path")]
		[DataRow("C:\\a|b","not the path")]
		[DataRow("crashes","whole path")]
		[DataRow("C:crashes","whole path")]
		[DataRow("\\crashes","whole path")]
		[DataRow("\\\\server","whole path")]
		[DataRow("\\\\server\\","whole path")]
		[DataRow("\\\\server\\share\\run.exe","program")]
		[DataRow("\\\\server\\share\\run.CMD\\","program")]
		[DataRow("T:\\crashes","doesn't say")]
		[DataRow("X:\\crashes","no such drive")]
		public void WhatIsNoFolderForAll_IsRefusedWithTheReason(string text,string reason) {
			StringAssert.Contains(Check(text).Problem,reason);
		}

		[TestMethod]
		public void AFolderOfOneComputerOrOneUser_IsAskedAbout() {
			Assert.AreEqual(1,Check("C:\\Crashes").Questions.Count);
			Assert.AreEqual("C:\\",Check("C:\\").Folder);
			Assert.AreEqual(2,Check("C:\\Users\\someone\\Crashes").Questions.Count);
			Assert.AreEqual(1,Check("\\\\server\\Users\\someone").Questions.Count);
			Assert.AreEqual(0,Check("\\\\server\\Users\\Public\\Crashes").Questions.Count);
			Assert.AreEqual(0,Check("\\\\server\\Users").Questions.Count);
		}

		[TestMethod]
		public void TheFolder_HasToBeThere_AndIsLeftAsItWas() {
			string folder=Path.Combine(Path.GetTempPath(),"CrashFolderCheckTests-"+Guid.NewGuid().ToString("N"));
			StringAssert.Contains(CrashFolder.GetFolderProblem(folder),"doesn't exist");
			Assert.IsFalse(Directory.Exists(folder),"It isn't made.");
			Directory.CreateDirectory(folder);
			try {
				Assert.AreEqual("",CrashFolder.GetFolderProblem(folder));
				Assert.AreEqual(0,Directory.GetFileSystemEntries(folder).Length);
				string path=Path.Combine(folder,"a");
				File.WriteAllText(path,"");
				StringAssert.Contains(CrashFolder.GetFolderProblem(path),"Enter a folder.");
			}
			finally {
				Directory.Delete(folder,true);
			}
		}

		[TestMethod]
		public void AFolderThatDoesNotAnswer_IsRefusedAfterTheTimeLimit() {
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			CrashFolder.FuncGetFolderProblemOverride=x => {
				manualResetEventSlim.Wait(TimeSpan.FromSeconds(30));
				return "";
			};
			CrashFolder.TimeLimit=TimeSpan.FromMilliseconds(50);
			try {
				StringAssert.Contains(CrashFolder.CheckAsync("\\\\server\\share").GetAwaiter().GetResult().Problem,"does not answer");
			}
			finally {
				manualResetEventSlim.Set();
			}
		}

		[TestMethod]
		public void TheAuditTrail_NamesTheFolder_OldAndNew() {
			Assert.AreEqual("Folder for crash reports: (none: only on each computer) to \\\\server\\share",
				ForkSettings.GetChangeText(new ForkSettingChange(CrashFolder.KEY,null,"\\\\server\\share")));
			Assert.AreEqual("",ForkSettings.GetKeyProblem(CrashFolder.KEY));
			Assert.AreEqual("",ForkSettings.GetValueProblem(CrashFolder.KEY,""));
		}
	}
}
