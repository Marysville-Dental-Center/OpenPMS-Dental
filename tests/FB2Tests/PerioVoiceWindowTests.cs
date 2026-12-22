// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3; docs/port-notes/SCRIBE-5b.md): voice charting in the Perio Chart window itself, on the scratch
// database: what is saved, the exams of other days, exams made by voice, and the window that closes with words on their way. The window is open but never seen;
// the microphone and the transcription computer are PerioVoiceStage's. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using UiRefreshTests;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class PerioVoiceWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;

		///<summary>One patient with an exam of last year, and one of today when asked.</summary>
		private sealed class Room:IDisposable {
			public readonly PerioVoiceStage Stage=new PerioVoiceStage();
			public readonly FormPerio FormPerio;
			public readonly long PatNum;
			public readonly long ExamNumBefore;
			public readonly long ExamNumToday;

			public Room(bool hasExamToday=true,bool hasExamBefore=true) {
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Perio");
				PatNum=patient.PatNum;
				if(hasExamBefore) {
					ExamNumBefore=PerioExams.Insert(new PerioExam { PatNum=PatNum,ExamDate=DateTime.Today.AddYears(-1),DateTMeasureEdit=DateTime.Today.AddYears(-1) });
					PerioMeasures.SetSkipped(ExamNumBefore,new List<int> { 1 });
				}
				if(hasExamToday) {
					ExamNumToday=PerioExams.Insert(new PerioExam { PatNum=PatNum,ExamDate=DateTime.Today,DateTMeasureEdit=DateTime.Today });
					PerioMeasures.SetSkipped(ExamNumToday,new List<int> { 1 });
				}
				FormOpenDental.PatNumCur=PatNum;
				FormPerio=new FormPerio(patient,new List<Procedure>()) { FuncDictationHost=() => Stage.Host,StartPosition=FormStartPosition.Manual,ShowInTaskbar=false,
					Opacity=0 };
				FormPerio.Show();
				Application.DoEvents();
			}

			public PerioVoiceSession Session => PerioVoiceStage.GetSession(FormPerio);

			public T Get<T>(string name) {
				return (T)typeof(FormPerio).GetField(name,FLAGS)!.GetValue(FormPerio)!;
			}

			public void SelectExam(int idx) {
				Get<OpenPmsDental.UI.GridOD>("gridODExam").SetSelected(idx,true);
				typeof(FormPerio).GetMethod("gridODExam_CellClick",FLAGS)!.Invoke(FormPerio,new object?[] { null,null });
			}

			///<summary>The exams of the patient dated today, from the database.</summary>
			public List<PerioExam> ExamsOfToday => PerioExams.Refresh(PatNum).FindAll(x => x.ExamDate.Date==DateTime.Today);

			///<summary>What the panel draws.</summary>
			public List<string> Texts => Get<PerioVoicePanel>("_perioVoicePanel").Texts.Select(x => x.Text).ToList();

			public bool IsPanelShown => Get<Control>("panelVoice").Visible;

			///<summary>Until the window has closed by itself.</summary>
			public bool WaitForClose() {
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(!FormPerio.IsDisposed && stopwatch.Elapsed<TimeSpan.FromSeconds(10)) {
					Stage.Pump(() => true);
					Application.DoEvents();
					Thread.Sleep(5);
				}
				return FormPerio.IsDisposed;
			}

			public void Dispose() {
				Stage.Answer();
				FormPerio.CloseByProgram();
				FormPerio.Dispose();
				Stage.Dispose();
				FormOpenDental.PatNumCur=0;
			}
		}

		private static void Run(Action action) {
			StaRunner.Run(() => {
				Fb2Db.Begin();
				Fb2Db.LogInWith(EnumPermType.PerioEdit,EnumPermType.PerioEditCopy);
				action();
			});
		}

		///<summary>What the database holds of an exam: "2 3-2-3" for the facial probing of tooth 2, distal to mesial.</summary>
		private static string Saved(long perioExamNum) {
			return string.Join("; ",PerioMeasures.GetAllForExam(perioExamNum).FindAll(x => x.SequenceType==PerioSequenceType.Probing).OrderBy(x => x.IntTooth)
				.Select(x => x.IntTooth+" "+x.DBvalue+"-"+x.Bvalue+"-"+x.MBvalue));
		}

		[TestMethod]
		public void WithoutDictation_TheWindowIsAsItWas() {
			Run(() => {
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Perio");
				FormOpenDental.PatNumCur=patient.PatNum;
				using FormPerio formPerio=new FormPerio(patient,new List<Procedure>()) { FuncDictationHost=() => null,ShowInTaskbar=false,Opacity=0 };
				formPerio.Show();
				Assert.IsTrue(((Control)typeof(FormPerio).GetField("butListen",FLAGS)!.GetValue(formPerio)!).Visible);
				foreach(string name in new[] { "butVoice","panelVoice" }) {
					Assert.IsFalse(((Control)typeof(FormPerio).GetField(name,FLAGS)!.GetValue(formPerio)!).Visible,name);
				}
				formPerio.Close();
				FormOpenDental.PatNumCur=0;
			});
		}

		[TestMethod]
		public void AnExamCharted_IsSavedAsTheWindowSaves() {
			Run(() => {
				using Room room=new Room();
				Assert.IsTrue(room.Get<Control>("butVoice").Visible);
				Assert.IsFalse(room.Get<Control>("butListen").Visible,"Start Voice Charting is in place of Listen.");
				Assert.IsFalse(room.Get<Control>("panelVoice").Visible);
				room.Stage.Start(room.FormPerio);
				Assert.IsTrue(room.Get<Control>("panelVoice").Visible);
				room.Stage.Say(room.FormPerio,"3 2 3","skip","4 3 4");
				typeof(FormPerio).GetMethod("NumberClicked",FLAGS)!.Invoke(room.FormPerio,new object[] { 5 });//the number pad, at tooth 5
				Assert.AreEqual("5 B Probing",room.Session.Position.ToString());
				room.Stage.Say(room.FormPerio,"2 2");
				room.FormPerio.Close();
				Assert.IsTrue(room.FormPerio.IsDisposed,"Nothing was on its way.");
				Assert.AreEqual("2 3-2-3; 4 4-3-4; 5 5-2-2",Saved(room.ExamNumToday));
				CollectionAssert.AreEquivalent(new[] { 1,3 },PerioMeasures.GetSkipped(room.ExamNumToday));
				Assert.AreEqual("",Saved(room.ExamNumBefore));
			});
		}

		[TestMethod]
		public void Closing_WithWordsOnTheirWay_WaitsForThem_ThenCloses() {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				room.Stage.SayAndWait(room.FormPerio,"3 2 3",0);
				room.FormPerio.Close();
				Assert.IsFalse(room.FormPerio.IsDisposed);
				room.Stage.Answer();
				Assert.IsTrue(room.WaitForClose());
				Assert.AreEqual("2 3-2-3",Saved(room.ExamNumToday));
				Assert.AreEqual(0,room.Stage.ListMessages.Count);
			});
		}

		[TestMethod]
		public void Closing_StaysOpen_WhenTheLastWordsWereNotEntered() {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				room.Stage.SayAndWait(room.FormPerio,"tooth 1 facial 3 2 3",0);//marked skipped
				room.FormPerio.Close();
				room.Stage.Answer();
				room.Stage.Pump(() => !room.Session.IsOn);
				Application.DoEvents();
				Assert.IsFalse(room.FormPerio.IsDisposed);
				Assert.IsTrue(room.Get<Control>("panelVoice").Visible);
				room.FormPerio.Close();
				Assert.IsTrue(room.FormPerio.IsDisposed,"Asked again it closes.");
			});
		}

		[TestMethod]
		public void ClosedByTheProgram_WithWordsOnTheirWay_ClosesAtOnce_AndSaysSo() {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3");
				room.Stage.SayAndWait(room.FormPerio,"4 3 4",0);
				room.FormPerio.CloseByProgram();//another patient was selected
				Assert.IsTrue(room.FormPerio.IsDisposed);
				room.Stage.Answer();
				room.Stage.Pump(() => room.Stage.ListMessages.Count>0);
				StringAssert.Contains(room.Stage.ListMessages.Single(),"were not entered");
				Assert.AreEqual("2 3-2-3",Saved(room.ExamNumToday));
			});
		}

		[TestMethod]
		public void AnExamOfAnotherDay_IsAskedAbout_AndNeverChartedInByMistake() {
			Run(() => {
				using Room room=new Room(hasExamToday:false);
				PerioVoiceStage.Press(room.FormPerio,"butVoice");
				Assert.IsFalse(room.Session.IsOn,"The window opened on last year's exam.");
				Assert.IsTrue(room.Get<Control>("panelVoice").Visible);
				PerioVoiceStage.Press(room.FormPerio,"butVoiceFirst");//Add Today's Exam
				room.Stage.Pump(() => room.Session.State==PerioVoiceState.Listening);
				room.Stage.Say(room.FormPerio,"3 2 3");
				Assert.AreEqual(2,PerioExams.Refresh(room.PatNum).Count);
				//Looking at last year's while the doctor goes on speaking.
				room.Stage.SayAndWait(room.FormPerio,"tooth 9 facial 5 5 5",0);
				room.SelectExam(0);
				room.Stage.Answer();
				room.Stage.Pump(() => true);
				Assert.IsFalse(room.Session.IsOn);
				Assert.IsTrue(room.Get<Control>("butVoiceSecond").Visible);
				PerioVoiceStage.Press(room.FormPerio,"butVoiceSecond");//Chart in This Exam
				room.Stage.Pump(() => room.Session.State==PerioVoiceState.Listening);
				room.Stage.Say(room.FormPerio,"4 4 4");
				room.FormPerio.Close();
				Assert.AreEqual("2 4-4-4",Saved(room.ExamNumBefore));
				Assert.AreEqual("2 3-2-3",Saved(PerioExams.Refresh(room.PatNum).Last().PerioExamNum));
			});
		}

		#region The worn Perio button with no exam of today (owner, 2026-12-21)
		[TestMethod]
		public void WornButton_WithNoExam_AddsTodays_AndListens() {
			Run(() => {
				using Room room=new Room(hasExamToday:false,hasExamBefore:false);
				room.Stage.StartWorn(room.FormPerio);
				Assert.AreEqual(PerioVoiceState.Listening,room.Session.State);
				PerioExam perioExam=room.ExamsOfToday.Single();
				Assert.AreEqual(1,PerioExams.Refresh(room.PatNum).Count);
				CollectionAssert.Contains(room.Texts,PerioVoiceTexts.ExamAdded);
				AssertFits(room,"added");
				room.Stage.Say(room.FormPerio,"3 2 3");
				CollectionAssert.DoesNotContain(room.Texts,PerioVoiceTexts.ExamAdded,"It has been read by then.");
				room.FormPerio.Close();
				Assert.AreEqual("1 3-2-3",Saved(perioExam.PerioExamNum));
			});
		}

		[TestMethod]
		public void WornButton_WithAnOlderExam_AddsTodays_AsAddDoes_AndLeavesTheOlder() {
			Run(() => {
				using Room room=new Room(hasExamToday:false);
				Patient patient=Patients.GetPat(room.PatNum);
				room.Stage.StartWorn(room.FormPerio);
				Assert.AreEqual(PerioVoiceState.Listening,room.Session.State);
				PerioExam perioExam=room.ExamsOfToday.Single();
				Assert.AreEqual(patient.PriProv,perioExam.ProvNum,"The user is no provider and the patient has no hygienist.");
				CollectionAssert.AreEquivalent(new[] { 1 },PerioMeasures.GetSkipped(perioExam.PerioExamNum),"The skipped teeth of the last exam.");
				Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+room.PatNum+" AND LogText='Perio exam created'"));
				room.Stage.Say(room.FormPerio,"3 2 3");
				room.FormPerio.Close();
				Assert.AreEqual("2 3-2-3",Saved(perioExam.PerioExamNum));
				Assert.AreEqual("",Saved(room.ExamNumBefore));
			});
		}

		[TestMethod]
		public void WornButton_WithAnExamOfToday_AddsNone() {
			Run(() => {
				using Room room=new Room();
				room.Stage.StartWorn(room.FormPerio);
				Assert.AreEqual(PerioVoiceState.Listening,room.Session.State);
				Assert.AreEqual(room.ExamNumToday,room.ExamsOfToday.Single().PerioExamNum);
				CollectionAssert.DoesNotContain(room.Texts,PerioVoiceTexts.ExamAdded);
				//Last year's selected to be looked at: which one is meant is asked, since today's is there.
				room.SelectExam(0);
				room.Stage.StartWorn(room.FormPerio);
				Assert.IsFalse(room.Session.IsOn);
				Assert.IsTrue(room.Get<Control>("butVoiceSecond").Visible);
				Assert.AreEqual(1,room.ExamsOfToday.Count);
			});
		}

		[TestMethod]
		public void WornButton_WithoutThePermission_AsksOrSaysWhy_AndAddsNone() {
			Run(() => {
				Fb2Db.LogInWith(EnumPermType.Setup);
				using(Room room=new Room(hasExamToday:false)) {
					room.Stage.StartWorn(room.FormPerio);
					Assert.IsFalse(room.Session.IsOn);
					Assert.IsTrue(room.IsPanelShown,"It says why.");
					CollectionAssert.Contains(room.Texts,PerioVoiceTexts.ReadOnlyExam);
					Assert.AreEqual(0,room.ExamsOfToday.Count);
				}
				using(Room room=new Room(hasExamToday:false,hasExamBefore:false)) {
					room.Stage.StartWorn(room.FormPerio);
					Assert.IsFalse(room.Session.IsOn);
					CollectionAssert.Contains(room.Texts,PerioVoiceTexts.NoExam);
					Assert.AreEqual(0,room.ExamsOfToday.Count);
				}
			});
		}

		[TestMethod]
		public void WornButton_TwiceQuickly_NeverAddsTwo() {
			Run(() => {
				using Room room=new Room(hasExamToday:false);
				room.Stage.PressWorn(room.FormPerio);
				room.Stage.PressWorn(room.FormPerio);//before the first has found its microphone
				room.Stage.Pump(() => room.Session.State==PerioVoiceState.Listening);
				Assert.AreEqual(1,room.ExamsOfToday.Count);
				room.Stage.PressWorn(room.FormPerio);
				room.Stage.Host.StopPerio(room.FormPerio);
				room.Stage.Pump(() => !room.Session.IsOn);
				room.Stage.StartWorn(room.FormPerio);
				Assert.AreEqual(1,room.ExamsOfToday.Count,"The next press goes on in it.");
			});
		}

		[TestMethod]
		public void WornButton_StoppedBeforeItStarted_AddsNone() {
			Run(() => {
				using Room room=new Room(hasExamToday:false);
				room.Stage.PressWorn(room.FormPerio);
				room.Stage.Host.StopPerio(room.FormPerio);//what a second press of the same button does
				room.Stage.Pump(() => true);
				Assert.IsFalse(room.Session.IsOn);
				Assert.AreEqual(0,room.ExamsOfToday.Count);
				Assert.IsFalse(room.IsPanelShown);
			});
		}

		[TestMethod]
		public void WornButton_WithTodaysExamMadeOnAnotherComputer_ShowsIt_AndAddsNone() {
			Run(() => {
				using Room room=new Room(hasExamToday:false);
				long perioExamNum=PerioExams.Insert(new PerioExam { PatNum=room.PatNum,ExamDate=DateTime.Today,DateTMeasureEdit=DateTime.Today });
				PerioMeasures.SetSkipped(perioExamNum,new List<int> { 1 });
				room.Stage.StartWorn(room.FormPerio);
				Assert.AreEqual(PerioVoiceState.Listening,room.Session.State);
				CollectionAssert.Contains(room.Texts,PerioVoiceTexts.ExamAlreadyThere);
				AssertFits(room,"already there");
				room.Stage.Say(room.FormPerio,"tooth 2 facial 3 2 3");
				room.FormPerio.Close();
				Assert.AreEqual(perioExamNum,room.ExamsOfToday.Single().PerioExamNum);
				Assert.AreEqual("2 3-2-3",Saved(perioExamNum));
			});
		}

		[TestMethod]
		public void WornButton_WhenTheDatabaseRefuses_AsksAsBefore_AndTheOlderExamStaysWhole() {
			Run(() => {
				using Room room=new Room(hasExamToday:false);
				room.Stage.PressWorn(room.FormPerio);
				DataCore.NonQ("RENAME TABLE perioexam TO perioexam_away");
				try {
					room.Stage.Pump(() => !room.Stage.Host.IsPerioOn(room.FormPerio));
				}
				finally {
					DataCore.NonQ("RENAME TABLE perioexam_away TO perioexam");
				}
				Assert.IsFalse(room.Session.IsOn);
				CollectionAssert.Contains(room.Texts,PerioVoiceTexts.ExamNotAdded);
				Assert.IsTrue(room.Get<Control>("butVoiceFirst").Visible,"Add Today's Exam");
				AssertFits(room,"not added");
				Assert.AreEqual(room.ExamNumBefore,room.Get<PerioExam>("_perioExam").PerioExamNum,"What is typed next is saved where it is seen.");
				Assert.AreEqual(0,room.ExamsOfToday.Count);
			});
		}

		[TestMethod]
		public void WornButton_InAnExamTheOperatorChose_GoesOnInIt() {
			Run(() => {
				using Room room=new Room(hasExamToday:false);
				PerioVoiceStage.Press(room.FormPerio,"butVoice");
				Assert.IsFalse(room.Session.IsOn,"On the screen it asks.");
				Assert.AreEqual(0,room.ExamsOfToday.Count);
				PerioVoiceStage.Press(room.FormPerio,"butVoiceSecond");//Chart in This Exam
				room.Stage.Pump(() => room.Session.State==PerioVoiceState.Listening);
				room.Stage.Host.StopPerio(room.FormPerio);
				room.Stage.Pump(() => !room.Session.IsOn);
				room.Stage.StartWorn(room.FormPerio);
				Assert.AreEqual(PerioVoiceState.Listening,room.Session.State);
				Assert.AreEqual(0,room.ExamsOfToday.Count);
			});
		}

		[TestMethod]
		public void AnExamAddedByTheWornButton_WithNothingEntered_Stays() {
			Run(() => {
				using Room room=new Room(hasExamToday:false);
				room.Stage.StartWorn(room.FormPerio);
				room.Stage.Say(room.FormPerio,"(offline)");
				room.Stage.Pump(() => !room.Session.IsOn);
				Assert.IsTrue(room.Texts.Any(x => x.StartsWith(PerioVoiceTexts.Offline,StringComparison.Ordinal)),string.Join("; ",room.Texts));
				CollectionAssert.Contains(room.Texts,PerioVoiceTexts.ExamAdded);
				AssertFits(room,"added, then off");
				room.FormPerio.Close();
				Assert.AreEqual(1,room.ExamsOfToday.Count,"Staff delete it, as any exam.");
			});
		}
		#endregion The worn Perio button with no exam of today (owner, 2026-12-21)

		[TestMethod]
		public void ANewExam_BySaying_TakesWhatIsSaidAfterIt() {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3","new perio exam","4 3 4");
				List<PerioExam> listPerioExams=PerioExams.Refresh(room.PatNum);
				Assert.AreEqual(3,listPerioExams.Count);
				room.FormPerio.Close();
				Assert.AreEqual("2 3-2-3",Saved(room.ExamNumToday));
				Assert.AreEqual("2 4-3-4",Saved(listPerioExams.Max(x => x.PerioExamNum)));
			});
		}

		[TestMethod]
		public void NothingInThePanel_IsCut_InTheSmallestWindow() {
			Run(() => {
				using Room room=new Room();
				room.FormPerio.WindowState=FormWindowState.Normal;
				room.FormPerio.Size=room.FormPerio.MinimumSize;
				Application.DoEvents();
				room.Stage.Start(room.FormPerio);
				AssertFits(room,"listening");
				foreach(string text in new[] { "tooth 14 facial 3 2","3 2 3","skipped teeth are right","tooth 14 facial 3 2","tooth 18 lingual 11 12 13",
					"tooth 5 facial","2 1 4","and then we will see how the gums on the other side look today please","(lost)","4 3 4" })
				{
					room.Stage.Say(room.FormPerio,text);
					AssertFits(room,text);
				}
				room.Stage.PassTime(room.FormPerio,6);
				AssertFits(room,"no sound");
				PerioVoiceStage.Press(room.FormPerio,"butVoicePause");
				AssertFits(room,"paused");
				PerioVoiceStage.Press(room.FormPerio,"butVoicePause");
				room.Stage.Say(room.FormPerio,"(offline)");
				room.Stage.Pump(() => !room.Session.IsOn);
				AssertFits(room,"off");
			});
		}

		private static void AssertFits(Room room,string state) {
			Control panelVoice=room.Get<Control>("panelVoice");
			foreach(PerioVoiceText perioVoiceText in room.Get<PerioVoicePanel>("_perioVoicePanel").Texts) {
				Assert.IsFalse(perioVoiceText.IsCut,state+": "+perioVoiceText.Text);
				Assert.IsTrue(perioVoiceText.Bounds.Bottom<=panelVoice.ClientSize.Height && perioVoiceText.Bounds.Right<=panelVoice.ClientSize.Width,
					state+": "+perioVoiceText.Text);
				Assert.IsTrue(perioVoiceText.SizeFont>=10,state+": too small to read: "+perioVoiceText.Text);
			}
			foreach(Control control in panelVoice.Controls.Cast<Control>().Where(x => x.Visible)) {
				Assert.IsTrue(panelVoice.ClientRectangle.Contains(control.Bounds),state+": "+control.Name+" "+control.Bounds);
			}
		}

		[TestMethod]
		public void AWindowOverTheChart_IsSeen() {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				using Form formOver=new Form { Opacity=0,ShowInTaskbar=false };
				formOver.Shown+=(sender,e) => {
					room.Stage.Say(room.FormPerio,"3 2 3");
					formOver.Close();
				};
				formOver.ShowDialog(room.FormPerio);
				Assert.AreEqual(PerioVoiceTexts.Covered,room.Session.NoticeText);
				room.FormPerio.Close();
				Assert.AreEqual("",Saved(room.ExamNumToday));
			});
		}
	}
}
