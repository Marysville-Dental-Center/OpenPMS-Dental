// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 4): the report of a program that does not answer. The looks are made here one by one, so nothing is waited for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace S0FTests {
	[TestClass]
	public class CrashFreezeTests {
		private string _root="";
		private string _local="";
		private string _shared="";
		///<summary>The questions that the thread of the windows has not come to.</summary>
		private readonly List<Action> _listAsked=new List<Action>();

		[TestInitialize]
		public void TestInitialize() {
			_root=Path.Combine(Path.GetTempPath(),"CrashFreezeTests-"+Guid.NewGuid().ToString("N"));
			_local=Path.Combine(_root,"local");
			_shared=Path.Combine(_root,"shared");
			Directory.CreateDirectory(_shared);
			CrashReport.FolderOverride=_local;
			CrashReport.FuncAppState=() => throw new AssertFailedException("The program's state belongs to the thread that stands still.");
			CrashReportCopies.Learn(_shared);
		}

		[TestCleanup]
		public void TestCleanup() {
			CrashReportCopies.WaitUntilDone(TimeSpan.FromSeconds(30));
			CrashReport.FolderOverride=null;
			CrashReport.FuncAppState=null;
			Directory.Delete(_root,true);
		}

		private void Answer() {
			_listAsked.ForEach(x => x());
			_listAsked.Clear();
		}

		private static void Step(CrashFreezeWatch crashFreezeWatch,int count) {
			for(int i=0;i<count;i++) {
				crashFreezeWatch.Step();
			}
		}

		private string[] GetNoted() {
			return Directory.GetFiles(_local,"standing-still-*");
		}

		[TestMethod]
		public void AProgramThatAnswers_LeavesNothing() {
			CrashFreezeWatch crashFreezeWatch=new CrashFreezeWatch(_listAsked.Add);
			for(int i=0;i<30;i++) {
				crashFreezeWatch.Step();
				crashFreezeWatch.Step();//5 seconds
				Answer();
			}
			Assert.AreEqual(0,GetNoted().Length);
			Assert.AreEqual(0,Directory.GetFiles(_local,"crash-*").Length);
		}

		[TestMethod]
		public void After10Seconds_ItIsNoted_AndAnAnswerTakesItAway() {
			CrashFreezeWatch crashFreezeWatch=new CrashFreezeWatch(_listAsked.Add);
			Step(crashFreezeWatch,3);
			Assert.AreEqual(2,GetNoted().Length,"With its copy.");
			Answer();
			crashFreezeWatch.Step();
			Assert.AreEqual(0,GetNoted().Length);
			StringAssert.EndsWith(CrashReport.GetBreadcrumbs().Last(),"The windows answer again, after about 10 seconds");
			Step(crashFreezeWatch,2);
			Assert.AreEqual(2,GetNoted().Length,"The next time.");
			crashFreezeWatch.End();
			Assert.AreEqual(0,GetNoted().Length,"The program ends by itself.");
			Step(crashFreezeWatch,20);
			Assert.AreEqual(0,GetNoted().Length);
		}

		[TestMethod]
		public void AfterAMinute_ItIsAReport_AndNoMoreThan3InARun() {
			CrashReport.Note("Window opened: FormClaimEdit");
			CrashFreezeWatch crashFreezeWatch=new CrashFreezeWatch(_listAsked.Add);
			Step(crashFreezeWatch,13);
			Assert.IsTrue(CrashReportCopies.WaitUntilDone(TimeSpan.FromSeconds(30)));
			string text=File.ReadAllText(Directory.GetFiles(_local,"crash-*").Single());
			StringAssert.Contains(text,"The windows have not answered for 60 seconds.");
			StringAssert.Contains(text,"The thread of the windows: ");
			StringAssert.Contains(text,"Of the last 50 seconds it computed for ");
			StringAssert.Contains(text,"Window opened: FormClaimEdit");
			StringAssert.Contains(File.ReadAllText(Directory.GetFiles(_shared).Single()),"The program does not answer (copy)");
			Assert.AreEqual(0,GetNoted().Length);
			Step(crashFreezeWatch,30);
			Assert.AreEqual(1,Directory.GetFiles(_local,"crash-*").Length,"One for each time.");
			for(int i=0;i<4;i++) {
				Answer();
				Step(crashFreezeWatch,13);
			}
			Assert.AreEqual(CrashFreezeWatch.ReportsPerRun,Directory.GetFiles(_local,"crash-*").Length);
		}

		///<summary>Windows ended it: the next start makes the report of what was noted. Another program that still runs keeps its own.</summary>
		[TestMethod]
		public void EndedWhileItStoodStill_IsReportedByTheNextStart() {
			Step(new CrashFreezeWatch(_listAsked.Add),3);
			CrashFreezeWatch.TakeLeft();
			Assert.AreEqual(2,GetNoted().Length,"This process still runs.");
			foreach(string path in GetNoted()) {
				File.Move(path,path.Replace("-"+Environment.ProcessId+".","-2147483646."));//of a process that is gone
			}
			CrashFreezeWatch.TakeLeft();
			CrashReportCopies.Start();
			Assert.IsTrue(CrashReportCopies.WaitUntilDone(TimeSpan.FromSeconds(30)));
			Assert.AreEqual(0,GetNoted().Length);
			string pathReport=Directory.GetFiles(_local,"crash-*").Single();
			StringAssert.EndsWith(pathReport,"-2147483646.txt");
			StringAssert.Contains(File.ReadAllText(Directory.GetFiles(_shared).Single()),"on that computer: crash-","The name that the report got.");
			foreach(string path in new[] { pathReport,Directory.GetFiles(_shared).Single() }) {
				string text=File.ReadAllText(path);
				StringAssert.StartsWith(text,"Ended while it did not answer.");
				StringAssert.Contains(text,"The windows have not answered for 10 seconds.");
			}
		}
	}
}
