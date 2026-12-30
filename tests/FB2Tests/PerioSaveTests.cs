// The saves of the Perio Chart (BUGS-CHART; docs/specs/api-chart-clinical.md, 3.6 and section 9, bugs 8 to 11): an exam another user changed or deleted, the save while
// charting (PerioAutoSave), the note of an exam that is read only, a tooth skipped by voice on an older exam, a hidden provider. The window is open but never seen. Synthetic
// rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class PerioSaveTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;

		private sealed class Clock:TimeProvider {
			private long _ticks=1;
			public override long TimestampFrequency => TimeSpan.TicksPerSecond;
			public override long GetTimestamp() => _ticks;
			public void Add(int seconds) {
				_ticks+=TimeSpan.TicksPerSecond*seconds;
			}
		}

		///<summary>One patient, and the window on the exams given.</summary>
		private sealed class Chart:IDisposable {
			public readonly long PatNum;
			public readonly Clock Clock=new Clock();
			public FormPerio Window=null!;

			public Chart() {
				PatNum=PatientT.CreatePatient(lName:"Sampleton",fName:"Perio").PatNum;
			}

			public long AddExam(int daysAgo,params int[] arrayTeethSkipped) {
				long perioExamNum=PerioExams.Insert(new PerioExam { PatNum=PatNum,ExamDate=DateTime.Today.AddDays(-daysAgo),Note="Ours" });
				PerioMeasures.SetSkipped(perioExamNum,arrayTeethSkipped.ToList());
				return perioExamNum;
			}

			public void Open() {
				FormOpenDental.PatNumCur=PatNum;
				Window=new FormPerio(Patients.GetPat(PatNum)) { FuncDictationHost=() => null,TimeProviderAutoSave=Clock,ShowInTaskbar=false,Opacity=0 };
				Window.Show();
				Application.DoEvents();
			}

			public ContrPerio Grid => WindowRig.Get<ContrPerio>(Window,"contrPerio");
			public GridOD Exams => WindowRig.Get<GridOD>(Window,"gridODExam");

			public void Type(params int[] arrayNumbers) {
				foreach(int number in arrayNumbers) {
					Grid.ButtonPressedNumber(number);
				}
			}

			public void Tick() {
				WindowRig.Call(Window,"AutoSaveTick");
			}

			public void ClickExam(int idx) {
				Exams.SetSelected(idx,true);
				typeof(FormPerio).GetMethod("gridODExam_CellClick",FLAGS)!.Invoke(Window,new object?[] { null,null });
			}

			public List<PerioExam> Stored => PerioExams.Refresh(PatNum);

			public void Dispose() {
				Window?.Dispose();
			}
		}

		private static List<string> Run(Action<Chart> action,params EnumPermType[] arrayPermTypes) {
			return Run(action,form => false,arrayPermTypes);
		}

		private static List<string> Run(Action<Chart> action,Func<Form,bool> funcActOn,params EnumPermType[] arrayPermTypes) {
			bool isUnitTestWas=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=false;//other tests of this project leave it on, and message boxes then throw; these are shown and closed
			try {
				return WindowRig.Run(() => {
					Fb2Db.Begin();
					Fb2Db.LogInWith(arrayPermTypes.Length==0 ? new[] { EnumPermType.PerioEdit,EnumPermType.PerioEditCopy } : arrayPermTypes);
					using Chart chart=new Chart();
					action(chart);
				},funcActOn);
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestWas;
			}
		}

		private static void Insert(long perioExamNum,PerioSequenceType perioSequenceType,int intTooth,int value,int toothValue=-1) {
			PerioMeasures.Insert(new PerioMeasure { PerioExamNum=perioExamNum,SequenceType=perioSequenceType,IntTooth=intTooth,ToothValue=toothValue,MBvalue=value,Bvalue=value,
				DBvalue=value,MLvalue=value,Lvalue=value,DLvalue=value });
		}

		///<summary>All rows of an exam as "Probing 2: 3-2-3 0-0-0 (0)", facial and lingual from the distal, and the tooth's value.</summary>
		private static string Saved(long perioExamNum) {
			return string.Join("; ",PerioMeasures.GetAllForExam(perioExamNum).Where(x => x.SequenceType!=PerioSequenceType.BleedSupPlaqCalc || x.Bvalue+x.DBvalue+x.MBvalue>0)
				.OrderBy(x => x.SequenceType.ToString()).ThenBy(x => x.IntTooth)
				.Select(x => x.SequenceType+" "+x.IntTooth+": "+(x.ToothValue!=-1 ? x.ToothValue.ToString() : x.DBvalue+"-"+x.Bvalue+"-"+x.MBvalue)));
		}

		private static void ChangedByAnother(long perioExamNum) {
			DataCore.NonQ("UPDATE periomeasure SET Bvalue=9 WHERE Bvalue=4 AND PerioExamNum="+perioExamNum);
			DataCore.NonQ("UPDATE perioexam SET DateTMeasureEdit=DateTMeasureEdit + INTERVAL 1 MINUTE,Note='Theirs' WHERE PerioExamNum="+perioExamNum);
		}

		private static long CountCreatedLines(long patNum) {
			return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE LogText='Perio exam created' AND PermType="+(int)EnumPermType.PerioEdit+" AND PatNum="+patNum));
		}

		private const string SAVED_ALL="BleedSupPlaqCalc 3: 1-1-1; GingMargin 3: 104-104-104; Mobility 5: 2; Probing 2: 3-2-3; Probing 3: 4-4-4; SkipTooth 1: 1; SkipTooth 16: 1";

		private static long AddFullExam(Chart chart,int daysAgo) {
			long perioExamNum=chart.AddExam(daysAgo,1,16);
			Insert(perioExamNum,PerioSequenceType.Probing,3,4);
			Insert(perioExamNum,PerioSequenceType.BleedSupPlaqCalc,3,1);
			Insert(perioExamNum,PerioSequenceType.GingMargin,3,104);
			Insert(perioExamNum,PerioSequenceType.Mobility,5,-1,toothValue:2);
			return perioExamNum;
		}

		#region An exam another user changed (bug 11)
		[TestMethod]
		public void AnotherUserChangedTheExam_TheNewExamHasEverythingShown() {
			List<string> listMessages=Run(chart => {
				long perioExamNum=AddFullExam(chart,0);
				chart.Open();
				chart.Type(3,2,3);
				ChangedByAnother(perioExamNum);
				chart.Window.Close();
				List<PerioExam> listPerioExams=chart.Stored;
				Assert.AreEqual(2,listPerioExams.Count);
				Assert.AreEqual("Theirs",listPerioExams[0].Note);
				Assert.AreEqual(SAVED_ALL.Replace("Probing 2: 3-2-3; ","").Replace("4-4-4; Skip","4-9-4; Skip"),Saved(perioExamNum));
				Assert.AreEqual("Ours",listPerioExams[1].Note);
				Assert.AreEqual(SAVED_ALL,Saved(listPerioExams[1].PerioExamNum));
				Assert.AreEqual(1,CountCreatedLines(chart.PatNum));
			});
			Assert.AreEqual(1,listMessages.Count);
			StringAssert.Contains(listMessages[0],"altered by another user");
		}

		[TestMethod]
		public void AnotherUserDeletedTheExam_TheNewExamHasEverythingShown() {
			Run(chart => {
				long perioExamNum=AddFullExam(chart,0);
				chart.Open();
				chart.Type(3,2,3);
				PerioExams.Delete(PerioExams.GetOnePerioExam(perioExamNum));
				chart.Window.Close();
				Assert.AreEqual(SAVED_ALL,Saved(chart.Stored.Single().PerioExamNum));
			});
		}

		///<summary>The list then has one exam more: the exam clicked is the one that opens, and the new exam is in the list.</summary>
		[TestMethod]
		public void AnotherUserChangedTheExam_TheExamClickedOpens() {
			Run(chart => {
				long perioExamNumOld=AddFullExam(chart,30);
				long perioExamNumToday=chart.AddExam(0,1);
				Insert(perioExamNumToday,PerioSequenceType.Probing,2,7);
				chart.Open();
				chart.ClickExam(0);
				chart.Type(3,2,3);
				ChangedByAnother(perioExamNumOld);
				chart.ClickExam(1);
				Assert.AreEqual(3,chart.Exams.ListGridRows.Count);
				Assert.AreEqual(perioExamNumToday,WindowRig.Get<PerioExam>(chart.Window,"_perioExam").PerioExamNum);
				Assert.AreEqual(perioExamNumToday,chart.Grid.ListPerioExams[chart.Exams.GetSelectedIndex()].PerioExamNum);
				Assert.AreEqual(perioExamNumToday,chart.Grid.ListPerioExams[chart.Grid.IdxExamSelected].PerioExamNum);
				chart.Type(5,5,5);
				chart.Window.Close();
				Assert.AreEqual("Probing 2: 5-5-5; SkipTooth 1: 1",Saved(perioExamNumToday));
				Assert.AreEqual(SAVED_ALL,Saved(chart.Stored[1].PerioExamNum));
			});
		}

		///<summary>A save writes the readings and their time, not the rest of the exam.</summary>
		[TestMethod]
		public void AnotherUsersNote_IsNotWrittenOver() {
			Run(chart => {
				long perioExamNum=chart.AddExam(0,1);
				chart.Open();
				chart.Type(3,2,3);
				DataCore.NonQ("UPDATE perioexam SET Note='Theirs' WHERE PerioExamNum="+perioExamNum);
				chart.Window.Close();
				Assert.AreEqual("Theirs",chart.Stored.Single().Note);
				Assert.AreEqual("Probing 2: 3-2-3; SkipTooth 1: 1",Saved(perioExamNum));
			});
		}
		#endregion An exam another user changed (bug 11)

		#region Saved while charting
		[TestMethod]
		public void WhileCharting_ReadingsAreSavedEveryMinute_AndNothingOnTheScreenMoves() {
			Run(chart => {
				long perioExamNum=chart.AddExam(0,1);
				chart.Open();
				DateTime dateTMeasureEdit=chart.Stored.Single().DateTMeasureEdit;
				chart.Tick();
				chart.Clock.Add(600);
				chart.Tick();//nothing was charted
				Assert.AreEqual(dateTMeasureEdit,chart.Stored.Single().DateTMeasureEdit);
				chart.Type(3,2,3,4);
				chart.Tick();
				chart.Clock.Add(59);
				chart.Tick();
				Assert.AreEqual("SkipTooth 1: 1",Saved(perioExamNum));
				(int col,int row)=(chart.Grid.ListColRowsSelected[0].Col,chart.Grid.ListColRowsSelected[0].Row);
				chart.Clock.Add(1);
				chart.Tick();
				Assert.AreEqual("Probing 2: 3-2-3; Probing 3: 4--1--1; SkipTooth 1: 1",Saved(perioExamNum));
				Assert.IsFalse(chart.Grid.HasUnsavedReadings);
				Assert.AreEqual((col,row),(chart.Grid.ListColRowsSelected[0].Col,chart.Grid.ListColRowsSelected[0].Row));
				chart.Type(5,6);
				for(int i=0;i<3;i++) {//the same teeth again: their rows are updated, never added twice
					chart.Tick();
					chart.Clock.Add(60);
					chart.Tick();
					Assert.AreEqual("Probing 2: 3-2-3; Probing 3: 4-5-6; SkipTooth 1: 1",Saved(perioExamNum),"Save "+i);
					chart.Grid.ListPerioMeasureItemsChanged.Add(new ContrPerio.PerioMeasureItem(PerioSequenceType.Probing,3));
				}
				chart.Type(7);
				chart.Window.Close();
				Assert.AreEqual("Probing 2: 3-2-3; Probing 3: 4-5-6; Probing 4: 7--1--1; SkipTooth 1: 1",Saved(perioExamNum),"The window's own save took them for its own.");
				Assert.AreEqual(1,chart.Stored.Count);
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+chart.PatNum));
			});
		}

		///<summary>What the user has on the chart and in their hands: the cells, the cell selected, the direction, a "10+" that waits for its number, the box with the focus.</summary>
		private static string GetState(Chart chart) {
			ContrPerio contrPerio=chart.Grid;
			List<string> listTexts=(List<string>)typeof(ContrPerio).GetMethod("GetCellTexts",FLAGS)!.Invoke(contrPerio,null)!;
			return string.Join(",",listTexts)+"|"+string.Join(",",contrPerio.ListColRowsSelected.Select(x => x.Col+"."+x.Row))+"|"+contrPerio.EnumCurrentDirection_
				+"|"+WindowRig.Get<bool>(chart.Window,"_isTenDown")+"|"+chart.Window.ActiveControl?.Name+"|"+string.Join(",",contrPerio.GetSkippedTeeth());
		}

		private static bool IsNoteShown(Chart chart) {
			return WindowRig.Get<Label>(chart.Window,"labelSavedAsNew").Visible;
		}

		private static void Wait(Chart chart) {
			chart.Tick();
			chart.Clock.Add(60);
			chart.Tick();
		}

		///<summary>An exam of a month ago and one of today, shown with the rows of the older one; another user changes today's while the user charts; then a minute passes.</summary>
		private static long ClashWhileCharting(Chart chart) {
			chart.AddExam(30,1);
			long perioExamNum=AddFullExam(chart,0);
			chart.Open();
			chart.Type(3,2,3);
			ChangedByAnother(perioExamNum);
			Wait(chart);
			return perioExamNum;
		}

		///<summary>The owner, 2026-12-22: "Save as a new exam". Everything goes on as it was, with the new exam.</summary>
		[TestMethod]
		public void WhileCharting_AnotherUserChangedTheExam_TheReadingsBecomeANewExam_Quietly() {
			List<string> listMessages=Run(chart => {
				chart.AddExam(30,1);
				long perioExamNumTheirs=AddFullExam(chart,0);
				chart.Open();
				Assert.IsFalse(IsNoteShown(chart));
				chart.Type(3,2,3);
				WindowRig.Call(chart.Window,"but10_Click");
				ChangedByAnother(perioExamNumTheirs);
				string theirs=Saved(perioExamNumTheirs);
				string state=GetState(chart);
				StringAssert.Contains(state,"|True|");
				Wait(chart);
				Assert.AreEqual(state,GetState(chart));
				Assert.IsTrue(IsNoteShown(chart));
				List<PerioExam> listPerioExams=chart.Stored;
				Assert.AreEqual(3,listPerioExams.Count);
				long perioExamNumOurs=listPerioExams[2].PerioExamNum;
				Assert.AreEqual(SAVED_ALL,Saved(perioExamNumOurs));
				Assert.AreEqual("Ours",listPerioExams[2].Note);
				Assert.AreEqual(3,chart.Exams.ListGridRows.Count);
				Assert.AreEqual(perioExamNumOurs,chart.Grid.ListPerioExams[chart.Exams.GetSelectedIndex()].PerioExamNum);
				Assert.AreEqual(chart.Grid.IdxExamSelected,chart.Exams.GetSelectedIndex());
				WindowRig.Call(chart.Window,"but3_Click");//10+3
				for(int i=0;i<3;i++) {
					Wait(chart);
					chart.Type(5);
				}
				chart.Window.Close();
				Assert.AreEqual(3,chart.Stored.Count,"One new exam only.");
				Assert.AreEqual(SAVED_ALL.Replace("Probing 3: 4-4-4","Probing 3: 13-5-5; Probing 4: 5--1--1"),Saved(perioExamNumOurs));
				Assert.AreEqual(theirs,Saved(perioExamNumTheirs));
				Assert.AreEqual("Theirs",PerioExams.GetOnePerioExam(perioExamNumTheirs).Note);
				Assert.AreEqual(1,CountCreatedLines(chart.PatNum));
			});
			Assert.AreEqual(0,listMessages.Count);
		}

		///<summary>The other user's exam is in the list too; the note goes when an exam is selected.</summary>
		[TestMethod]
		public void AfterTheNewExam_EachExamOpensFromTheList_AndTheNoteGoes() {
			Run(chart => {
				long perioExamNumTheirs=ClashWhileCharting(chart);
				long perioExamNumOurs=chart.Stored[2].PerioExamNum;
				Assert.IsTrue(IsNoteShown(chart));
				foreach(long perioExamNum in new[] { perioExamNumTheirs,perioExamNumOurs,chart.Stored[0].PerioExamNum }) {
					chart.ClickExam(chart.Grid.ListPerioExams.FindIndex(x => x.PerioExamNum==perioExamNum));
					Assert.IsFalse(IsNoteShown(chart));
					Assert.AreEqual(perioExamNum,WindowRig.Get<PerioExam>(chart.Window,"_perioExam").PerioExamNum);
					Assert.AreEqual(perioExamNum,chart.Grid.ListPerioExams[chart.Exams.GetSelectedIndex()].PerioExamNum);
					Assert.AreEqual(perioExamNum,chart.Grid.ListPerioExams[chart.Grid.IdxExamSelected].PerioExamNum);
				}
				CollectionAssert.AreEqual(chart.Stored.Select(x => x.PerioExamNum).ToList(),chart.Grid.ListPerioExams.Select(x => x.PerioExamNum).ToList());
				Assert.AreEqual(SAVED_ALL,Saved(perioExamNumOurs));
			});
		}

		///<summary>The list stays where the user scrolled it to.</summary>
		[TestMethod]
		public void AfterTheNewExam_TheExamListIsWhereItWas() {
			Run(chart => {
				for(int i=0;i<20;i++) {
					chart.AddExam(400-i,1);
				}
				long perioExamNum=chart.AddExam(0,1);
				chart.Open();
				chart.Exams.ScrollValue=35;
				Assert.AreEqual(35,chart.Exams.ScrollValue,"The list is long enough to scroll.");
				chart.Type(3,2,3);
				ChangedByAnother(perioExamNum);
				Wait(chart);
				Assert.IsTrue(IsNoteShown(chart));
				Assert.AreEqual(22,chart.Exams.ListGridRows.Count);
				Assert.AreEqual(35,chart.Exams.ScrollValue);
			});
		}

		///<summary>What the user does next with the new exam, before its chart is loaded again: its note, and an option that loads it.</summary>
		[TestMethod]
		public void AfterTheNewExam_ItsNoteAndItsOptions_AreItsOwn() {
			Run(chart => {
				long perioExamNumTheirs=ClashWhileCharting(chart);
				long perioExamNumOurs=chart.Stored[2].PerioExamNum;
				string state=GetState(chart);
				WindowRig.Get<TextBoxBase>(chart.Window,"textExamNotes").Text="Changed";
				WindowRig.Call(chart.Window,"textExamNotes_Leave");
				Assert.AreEqual(state,GetState(chart));
				Assert.AreEqual(perioExamNumOurs,chart.Grid.ListPerioExams[chart.Exams.GetSelectedIndex()].PerioExamNum);
				Assert.AreEqual("Changed",PerioExams.GetOnePerioExam(perioExamNumOurs).Note);
				Assert.AreEqual("Theirs",PerioExams.GetOnePerioExam(perioExamNumTheirs).Note);
				chart.Type(5);
				WindowRig.Call(chart.Window,"checkShowPreviousProbing_Click");
				Assert.IsTrue(IsNoteShown(chart),"The same exam.");
				Assert.AreEqual(perioExamNumOurs,chart.Grid.ListPerioExams[chart.Exams.GetSelectedIndex()].PerioExamNum);
				chart.Window.Close();
				Assert.AreEqual(SAVED_ALL.Replace("Probing 3: 4-4-4","Probing 3: 5-4-4"),Saved(perioExamNumOurs));
				Assert.AreEqual(3,chart.Stored.Count);
			});
		}

		[TestMethod]
		public void WhileCharting_AnotherUserDeletedTheExam_TheReadingsBecomeANewExam() {
			List<string> listMessages=Run(chart => {
				long perioExamNum=AddFullExam(chart,0);
				chart.Open();
				chart.Type(3,2,3);
				PerioExams.Delete(PerioExams.GetOnePerioExam(perioExamNum));
				Wait(chart);
				Assert.AreEqual(SAVED_ALL,Saved(chart.Stored.Single().PerioExamNum));
				Assert.AreEqual(1,chart.Exams.ListGridRows.Count);
				Assert.IsTrue(IsNoteShown(chart));
			});
			Assert.AreEqual(0,listMessages.Count);
		}

		///<summary>A drag, or a message open over the chart: the new exam is made in the first second after it.</summary>
		[TestMethod]
		public void WhileCharting_TheNewExamWaits_WhileTheUserIsBusy() {
			Run(chart => {
				bool isBusy=true;
				AddFullExam(chart,0);
				chart.Open();
				chart.Window.FuncIsUserBusy=() => isBusy;
				chart.Type(3,2,3);
				ChangedByAnother(chart.Stored[0].PerioExamNum);
				Wait(chart);
				chart.Tick();
				Assert.AreEqual(1,chart.Stored.Count);
				Assert.IsFalse(IsNoteShown(chart));
				isBusy=false;
				chart.Tick();
				Assert.AreEqual(SAVED_ALL,Saved(chart.Stored[1].PerioExamNum));
				Assert.IsTrue(IsNoteShown(chart));
			});
		}

		///<summary>The database refuses in the middle of the new exam: the next try begins it anew, and none is left behind.</summary>
		[TestMethod]
		public void WhileCharting_ANewExamThatFailed_IsMadeOnce() {
			Run(chart => {
				long perioExamNum=AddFullExam(chart,0);
				chart.Open();
				chart.Type(3,2,3);
				ChangedByAnother(perioExamNum);
				DataCore.NonQ("CREATE TRIGGER perio_refuse BEFORE INSERT ON periomeasure FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='refused'");
				try {
					Wait(chart);
				}
				finally {
					DataCore.NonQ("DROP TRIGGER perio_refuse");
				}
				Assert.IsTrue(chart.Grid.HasUnsavedReadings);
				Assert.IsFalse(IsNoteShown(chart));
				chart.Clock.Add(60);
				chart.Tick();
				Assert.AreEqual(2,chart.Stored.Count);
				Assert.AreEqual(SAVED_ALL,Saved(chart.Stored[1].PerioExamNum));
				Assert.AreEqual(1,CountCreatedLines(chart.PatNum));
			});
		}

		///<summary>Voice charting goes on with the next words, in the new exam; also in an exam of another day the operator said to chart in.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void WhileCharting_AnotherUserChangedTheExam_VoiceChartingGoesOn(bool isExamOfToday) {
			PerioVoiceWindowTests.Run(() => {
				using PerioVoiceWindowTests.Room room=new PerioVoiceWindowTests.Room(hasExamToday:isExamOfToday);
				Clock clock=new Clock();
				WindowRig.Set(room.FormPerio,"_perioAutoSave",new PerioAutoSave(clock));
				long perioExamNumTheirs=isExamOfToday ? room.ExamNumToday : room.ExamNumBefore;
				WindowRig.Set(room.FormPerio,"_perioExamNumAccepted",perioExamNumTheirs);
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3");
				string position=room.Session.Position.ToString()!;
				ChangedByAnother(perioExamNumTheirs);
				WindowRig.Call(room.FormPerio,"AutoSaveTick");
				clock.Add(60);
				WindowRig.Call(room.FormPerio,"AutoSaveTick");
				Assert.IsTrue(room.Session.IsOn);
				Assert.AreEqual(position,room.Session.Position.ToString());
				room.Stage.Say(room.FormPerio,"4 3 4");
				Assert.AreEqual("2F 3-2-3; 3F 4-3-4",room.Values);
				Assert.IsTrue(room.Session.IsOn);
				room.Stage.Host.StopPerio(room.FormPerio);
				room.Stage.Pump(() => !room.Session.IsOn);
				room.FormPerio.Close();
				PerioExam perioExamOurs=PerioExams.Refresh(room.PatNum).Single(x => x.PerioExamNum!=room.ExamNumBefore && x.PerioExamNum!=room.ExamNumToday);
				Assert.AreEqual("Probing 2: 3-2-3; Probing 3: 4-3-4; SkipTooth 1: 1",Saved(perioExamOurs.PerioExamNum));
				Assert.AreEqual("SkipTooth 1: 1",Saved(perioExamNumTheirs));
			});
		}

		///<summary>The window's own timer does it, and stops with the window.</summary>
		[TestMethod]
		public void WhileCharting_TheWindowsTimerSaves_AndEndsWithTheWindow() {
			Run(chart => {
				long perioExamNum=chart.AddExam(0,1);
				chart.Open();
				chart.Type(3,2,3);
				chart.Tick();
				chart.Clock.Add(60);
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(chart.Grid.HasUnsavedReadings && stopwatch.Elapsed<TimeSpan.FromSeconds(30)) {
					Application.DoEvents();
				}
				Assert.AreEqual("Probing 2: 3-2-3; SkipTooth 1: 1",Saved(perioExamNum));
				chart.Window.Close();
				Assert.IsNull(typeof(FormPerio).GetField("_timerAutoSave",FLAGS)!.GetValue(chart.Window));
			});
		}

		[TestMethod]
		public void WhileCharting_OffWithZero_AndTheSettingIsInPerioSetup() {
			List<string> listMessages=Run(chart => {
				using(FormPerioSetup formPerioSetup=new FormPerioSetup()) {
					TextBox textBox=WindowRig.Get<TextBox>(formPerioSetup,"textAutoSaveSeconds");
					Assert.AreEqual("60",textBox.Text);
					textBox.Text="5";
					WindowRig.Call(formPerioSetup,"butSave_Click");
					Assert.AreEqual(DialogResult.None,formPerioSetup.DialogResult);
					Assert.AreEqual(60,PerioAutoSave.GetSeconds());
					textBox.Text="0";
					WindowRig.Call(formPerioSetup,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formPerioSetup.DialogResult);
				}
				try {
					Assert.AreEqual("0",ForkSettings.GetValue(PerioAutoSave.KEY_SECONDS));
					long perioExamNum=chart.AddExam(0,1);
					chart.Open();
					chart.Type(3,2,3);
					chart.Tick();
					chart.Clock.Add(6000);
					chart.Tick();
					Assert.AreEqual("SkipTooth 1: 1",Saved(perioExamNum));
				}
				finally {
					DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+PerioAutoSave.KEY_SECONDS+"'");
					ForkSettings.GetTableFromCache(true);
				}
			},EnumPermType.PerioEdit,EnumPermType.Setup);
			Assert.AreEqual(1,listMessages.Count);
			StringAssert.Contains(listMessages[0],PerioAutoSave.TextInvalid);
		}

		[TestMethod]
		public void TheSetting_IsZeroOrFromTenToAnHour() {
			foreach((string? value,int seconds) in new[] { ((string?)null,60),("",60),("x",60),("-1",60),("9",60),("3601",60),("0",0),("10",10),(" 90 ",90),("3600",3600) }) {
				Assert.AreEqual(seconds,PerioAutoSave.ParseSeconds(value),value);
			}
			Assert.IsFalse(PerioAutoSave.TryParseTyped("5",out _));
			Assert.IsTrue(PerioAutoSave.TryParseTyped("0",out _));
		}

		///<summary>Other signals of the patient's exams: loading them again would drop what is not saved.</summary>
		[TestMethod]
		public void ASignalForThePatientsExams_KeepsReadingsNotSaved() {
			Run(chart => {
				long perioExamNum=chart.AddExam(0,1);
				chart.Open();
				chart.Type(3,2,3);
				chart.Window.ProcessSignalODs(new List<Signalod> { new Signalod { IType=InvalidType.PerioExams,FKeyType=KeyType.PatNum,FKey=chart.PatNum } });
				chart.Window.Close();
				Assert.AreEqual("Probing 2: 3-2-3; SkipTooth 1: 1",Saved(perioExamNum));
			});
		}
		#endregion Saved while charting

		#region Read only, skipped teeth, provider (bugs 8, 9, 10)
		///<summary>Without PerioEdit the note and the skipped teeth are read only too.</summary>
		[TestMethod]
		public void WithoutPerioEdit_TheNoteAndTheSkippedTeethStay() {
			List<string> listMessages=Run(chart => {
				long perioExamNum=chart.AddExam(0,1);
				chart.Open();
				TextBoxBase textExamNotes=WindowRig.Get<TextBoxBase>(chart.Window,"textExamNotes");
				Assert.IsTrue(textExamNotes.ReadOnly);
				textExamNotes.Text="Changed";
				WindowRig.Call(chart.Window,"textExamNotes_Leave");
				WindowRig.Set(chart.Grid,"selectedTeeth",new System.Collections.ArrayList { 5 });
				WindowRig.Call(chart.Window,"butSkip_Click");
				Assert.IsFalse((bool)typeof(FormPerio).GetMethod("SkipTooth",FLAGS)!.Invoke(chart.Window,new object[] { 6,false })!);
				chart.Window.Close();
				Assert.AreEqual("Ours",chart.Stored.Single().Note);
				Assert.AreEqual("SkipTooth 1: 1",Saved(perioExamNum));
			},EnumPermType.PerioEditCopy);
			Assert.AreEqual(2,listMessages.Count,"The two refusals.");
		}

		[TestMethod]
		public void WithPerioEdit_TheNoteIsSaved() {
			Run(chart => {
				chart.AddExam(0,1);
				chart.Open();
				WindowRig.Get<TextBoxBase>(chart.Window,"textExamNotes").Text="Changed";
				WindowRig.Call(chart.Window,"textExamNotes_Leave");
				Assert.AreEqual("Changed",chart.Stored.Single().Note);
			});
		}

		///<summary>Bug 92: the exam is gone, and with it its note. The window kept the exam and saved the emptied note as it closed.</summary>
		[TestMethod]
		public void AfterTheLastExamIsDeleted_NoNoteIsSaved() {
			List<string> listMessages=Run(chart => {
				chart.AddExam(30,1);
				chart.AddExam(0,1);
				chart.Open();
				bool SaveNote() {//whether the exam has another note now
					object?[] arrayArgs=new object?[] { false };
					Assert.IsTrue((bool)typeof(FormPerio).GetMethod("TrySaveNote",FLAGS)!.Invoke(chart.Window,arrayArgs)!);
					return (bool)arrayArgs[0]!;
				}
				TextBoxBase textExamNotes=WindowRig.Get<TextBoxBase>(chart.Window,"textExamNotes");
				WindowRig.Call(chart.Window,"butDelete_Click");
				Assert.AreEqual("Ours",textExamNotes.Text);
				textExamNotes.Text="Changed";
				Assert.IsTrue(SaveNote(),"Of the exam that is left.");
				Assert.AreEqual("Changed",chart.Stored.Single().Note);
				WindowRig.Call(chart.Window,"butDelete_Click");
				Assert.AreEqual(0,chart.Stored.Count);
				Assert.AreEqual("",textExamNotes.Text);
				Assert.IsFalse(SaveNote());
				textExamNotes.Text="Typed without an exam";
				Assert.IsFalse(SaveNote());
				chart.Window.Close();
				Assert.AreEqual(0,chart.Stored.Count);
			},form => {//Delete Exam?
				form.BeginInvoke(new Action(() => form.Controls.OfType<System.Windows.Forms.Button>().First().PerformClick()));
				return true;
			},EnumPermType.PerioEdit,EnumPermType.PerioEditCopy);
			Assert.AreEqual(2,listMessages.Count,"The two questions.");
		}

		[TestMethod]
		public void ToothSkippedByVoice_OnAnOlderExam_KeepsThatExamsSkippedTeeth() {
			Run(chart => {
				long perioExamNumOld=chart.AddExam(30,1);
				long perioExamNumToday=chart.AddExam(0,1,32);
				chart.Open();
				chart.ClickExam(0);
				typeof(FormPerio).GetMethod("SkipTooth",FLAGS)!.Invoke(chart.Window,new object[] { 5,false });
				Assert.AreEqual("SkipTooth 1: 1; SkipTooth 5: 1",Saved(perioExamNumOld));
				Assert.AreEqual("SkipTooth 1: 1; SkipTooth 32: 1",Saved(perioExamNumToday));
			});
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EditExam_KeepsAHiddenProvider_AndNoProvider(bool hasProvider) {
			WindowRig.Run(() => {
				Fb2Db.Begin();
				long provNum=hasProvider ? ProviderT.CreateProvider("PerioHid",isHidden:true) : 0;
				Cache.Refresh(InvalidType.Providers);
				PerioExam perioExam=new PerioExam { PatNum=1,ExamDate=DateTime.Today,ProvNum=provNum,Note="",DateTMeasureEdit=DateTime.Today };
				PerioExams.Insert(perioExam);
				using FormPerioEdit formPerioEdit=new FormPerioEdit { PerioExamCur=perioExam };
				Assert.AreNotEqual(IntPtr.Zero,formPerioEdit.Handle);
				WindowRig.Call(formPerioEdit,"FormPerioEdit_Load");
				WindowRig.Get<TextBoxBase>(formPerioEdit,"textBoxNotes").Text="Changed";
				WindowRig.Call(formPerioEdit,"butSave_Click");
				PerioExam perioExamDb=PerioExams.GetOnePerioExam(perioExam.PerioExamNum);
				Assert.AreEqual("Changed",perioExamDb.Note);
				Assert.AreEqual(provNum,perioExamDb.ProvNum);
			});
		}
		#endregion Read only, skipped teeth, provider (bugs 8, 9, 10)
	}
}
