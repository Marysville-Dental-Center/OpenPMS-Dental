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
using OpenPmsDentalBusiness.Speech.Readers;
using UiRefreshTests;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class PerioVoiceWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;

		///<summary>One patient with an exam of last year, and one of today when asked.</summary>
		internal sealed class Room:IDisposable {
			public readonly PerioVoiceStage Stage=new PerioVoiceStage();
			public readonly FormPerio FormPerio;
			public readonly long PatNum;
			public readonly long ExamNumBefore;
			public readonly long ExamNumToday;

			public Room(bool hasExamToday=true,bool hasExamBefore=true,bool hasTwoToday=false) {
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
				if(hasTwoToday) {
					PerioMeasures.SetSkipped(PerioExams.Insert(new PerioExam { PatNum=PatNum,ExamDate=DateTime.Today,DateTMeasureEdit=DateTime.Today }),new List<int> { 1 });
				}
				FormOpenDental.PatNumCur=PatNum;
				FormPerio=new FormPerio(patient) { FuncDictationHost=() => Stage.Host,StartPosition=FormStartPosition.Manual,ShowInTaskbar=false,
					Opacity=0 };
				FormPerio.Show();
				Application.DoEvents();
			}

			public PerioVoiceSession Session => PerioVoiceStage.GetSession(FormPerio);

			public T Get<T>(string name) {
				return (T)typeof(FormPerio).GetField(name,FLAGS)!.GetValue(FormPerio)!;
			}

			public ContrPerio Grid => Get<ContrPerio>("contrPerio");

			public ContrPerio.VoiceChart Chart => Get<ContrPerio.VoiceChart>("_voiceChart");

			#region The mouse and the keys, through the controls themselves
			private static void Raise(Control control,string nameMethod,EventArgs e) {
				for(Type? type=control.GetType();type!=null;type=type.BaseType) {
					MethodInfo? methodInfo=type.GetMethod(nameMethod,FLAGS|BindingFlags.DeclaredOnly);
					if(methodInfo!=null) {
						methodInfo.Invoke(control,new object[] { e });
						return;
					}
				}
				throw new MissingMethodException(nameMethod);
			}

			///<summary>A click on a check box or a radio button of the window: the control changes and raises its events, as for a user.</summary>
			public void ClickOn(string name) {
				Control control=Get<Control>(name);
				if(control is RadioButton radioButton) {
					radioButton.PerformClick();
					return;
				}
				Raise(control,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,3,3,0));//the program's check box clicks as the mouse goes down
				Raise(control,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,3,3,0));
			}

			///<summary>A key in the window, whose hidden text box has the focus.</summary>
			public void PressKey(Keys keys) {
				Raise(Get<Control>("textInputBox"),"OnKeyDown",new KeyEventArgs(keys));
			}

			public void Type(string text) {
				Get<TextBox>("textInputBox").Text=text;
			}

			public void ClickCell(PerioSite perioSite) {
				WpfControls.UI.ColRow colRow=(WpfControls.UI.ColRow)typeof(ContrPerio).GetMethod("GetColRowOfSite",FLAGS)!.Invoke(Grid,new object[] { perioSite })!;
				System.Drawing.RectangleF rectangleF=(System.Drawing.RectangleF)typeof(ContrPerio).GetMethod("GetBounds",FLAGS)!.Invoke(Grid,new object[] { colRow.Col,colRow.Row })!;
				ClickGrid((int)(rectangleF.X+rectangleF.Width/2),(int)(rectangleF.Y+rectangleF.Height/2));
			}

			public void ClickGrid(int x,int y) {
				MouseEventArgs mouseEventArgs=new MouseEventArgs(MouseButtons.Left,1,x,y,0);
				Raise(Grid,"OnMouseDown",mouseEventArgs);
				Raise(Grid,"OnMouseUp",mouseEventArgs);
			}

			///<summary>A double-click on the exam selected, whose window is closed again without a change.</summary>
			public void DoubleClickExam() {
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=20 };
				timer.Tick+=(sender,e) => Application.OpenForms.OfType<FormPerioEdit>().FirstOrDefault()?.Close();
				timer.Start();
				typeof(FormPerio).GetMethod("gridODExam_CellDoubleClick",FLAGS)!.Invoke(FormPerio,new object?[] { null,null });
			}
			#endregion The mouse and the keys, through the controls themselves

			///<summary>Every value on the chart: "2F 3-2-3; GingMargin 2F 2-2-1", in the order of the path.</summary>
			public string Values {
				get {
					List<string> listSides=new List<string>();
					foreach(PerioSequenceType row in new[] { PerioSequenceType.Probing,PerioSequenceType.GingMargin,PerioSequenceType.MGJ,PerioSequenceType.Furcation }) {
						foreach(int tooth in Enumerable.Range(1,32)) {
							foreach(bool isFacial in new[] { true,false }) {
								List<string> listValues=(isFacial ? new[] { PerioSurf.DB,PerioSurf.B,PerioSurf.MB } : new[] { PerioSurf.DL,PerioSurf.L,PerioSurf.ML })
									.Select(x => Chart.GetReading(new PerioSite(tooth,x,row))?.ToString()??"x").ToList();
								if(listValues.Any(x => x!="x")) {
									listSides.Add((row==PerioSequenceType.Probing ? "" : row+" ")+tooth+(isFacial ? "F " : "L ")+string.Join("-",listValues));
								}
							}
						}
					}
					return string.Join("; ",listSides);
				}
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

		internal static void Run(Action action) {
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
				using FormPerio formPerio=new FormPerio(patient) { FuncDictationHost=() => null,ShowInTaskbar=false,Opacity=0 };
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

		#region Options, keys and the exam loaded again
		///<summary>What the review found: "recession" is refused while Ging Marg + is ticked, the panel says to untick it, and what is said again after that must not go on the
		///next tooth, where the chart has gone on to.</summary>
		[TestMethod]
		public void GingMargPlusUnticked_AsThePanelSays_AsksForTheTooth() {
			Run(() => {
				using Room room=new Room();
				room.ClickOn("checkGingMarg");
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3","recession 2 2 1");
				Assert.AreEqual(ContrPerio.VoiceChart.TextGingMargPlus,room.Session.NoticeText);
				AssertFits(room,"Ging Marg +");
				room.ClickOn("checkGingMarg");
				Assert.IsFalse(room.Grid.GingMargPlus);
				room.Stage.Say(room.FormPerio,"recession 2 2 1");
				Assert.AreEqual("2F 3-2-3",room.Values);
				CollectionAssert.Contains(room.Texts,PerioVoiceTexts.SayToothAndSide);
				room.Stage.Say(room.FormPerio,"tooth 2 facial recession 2 2 1","tooth 3 facial 4 3 4");
				Assert.AreEqual("2F 3-2-3; 3F 4-3-4; GingMargin 2F 2-2-1",room.Values);
			});
		}

		///<summary>Each option of the chart: nothing said before it is entered after it, and nothing after it without its tooth and side.</summary>
		[TestMethod]
		[DataRow("checkGingMarg")]
		[DataRow("checkThree")]
		[DataRow("radioFacialsFirst")]
		[DataRow("radioMaxFirst")]
		[DataRow("radioLeft")]
		[DataRow("radioRight")]
		public void AnOption_IsNoPosition(string name) {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3");
				room.ClickOn(name);
				CollectionAssert.Contains(room.Texts,PerioVoiceTexts.SayToothAndSide);
				string readings=room.Grid.ThreeAtATime ? "4" : "4 3 4";
				room.Stage.Say(room.FormPerio,room.Grid.ThreeAtATime ? "recession 2" : "recession 2 2 1","bleeding","lingual "+readings,readings);
				Assert.AreEqual("2F 3-2-3",room.Values);
				room.Stage.Say(room.FormPerio,"tooth 3 facial "+readings);
				Assert.AreEqual(room.Grid.ThreeAtATime ? "2F 3-2-3; 3F 4-4-4" : "2F 3-2-3; 3F 4-3-4",room.Values);
				//On its way, and in the middle of it
				room.Stage.SayAndHold(readings);
				room.ClickOn(name);
				room.Stage.Answer();
				room.Stage.Pump(() => !room.Session.HasUnanswered());
				room.Stage.SayAcross(room.FormPerio,"tooth 5 facial 5 5 5",() => room.ClickOn(name));
				room.Stage.Say(room.FormPerio,room.Grid.ThreeAtATime ? "6" : "6 6 6");
				StringAssert.EndsWith(room.Values,room.Values.Contains("4-4-4",StringComparison.Ordinal) ? "; 3F 4-4-4" : "; 3F 4-3-4");
			});
		}

		///<summary>A click beside the cells, or on a tooth's number to mark it skipped, chooses no cell either.</summary>
		[TestMethod]
		public void AClickBesideTheCells_IsNoPosition() {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3");
				room.ClickGrid(5,room.Grid.Height/4);//the dates and names of the rows
				room.Stage.Say(room.FormPerio,"recession 2 2 1","4 3 4");
				Assert.AreEqual("2F 3-2-3",room.Values);
				CollectionAssert.Contains(room.Texts,PerioVoiceTexts.SayToothAndSide);
				room.ClickCell(new PerioSite(9,PerioSurf.MB));
				room.Stage.Say(room.FormPerio,"4 3 5");
				Assert.AreEqual("2F 3-2-3; 9F 5-3-4",room.Values,"A cell does.");
			});
		}

		[TestMethod]
		public void AfterALoss_OnlyAPositionEndsTheRequest() {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3");
				Action[] arrayNoPositions={ () => room.PressKey(Keys.Control|Keys.ControlKey),() => room.PressKey(Keys.Control|Keys.Q),() => room.PressKey(Keys.ShiftKey),
					() => room.Type("b"),() => PerioVoiceStage.Press(room.FormPerio,"butPlaque"),() => room.ClickOn("checkGingMarg"),() => room.ClickOn("checkGingMarg"),
					() => room.ClickOn("radioLeft"),() => room.ClickOn("checkShowPreviousExams"),() => {
						room.Get<Control>("textExamNotes").Focus();
						room.Get<Control>("textInputBox").Focus();
					} };
				for(int i=0;i<arrayNoPositions.Length;i++) {
					room.Stage.Say(room.FormPerio,i%2==0 ? "(lost)" : "what was that");
					arrayNoPositions[i]();
					CollectionAssert.Contains(room.Texts,PerioVoiceTexts.SayToothAndSide,"After "+i);
					room.Stage.Say(room.FormPerio,"4 3 4");
					Assert.AreEqual("2F 3-2-3",room.Values,"After "+i);
				}
				foreach(Action action in new Action[] { () => room.PressKey(Keys.Right),() => room.PressKey(Keys.Left),() => room.Type("6"),() => room.PressKey(Keys.Back),
					() => room.ClickCell(new PerioSite(3,PerioSurf.DB)) })
				{
					room.Stage.Say(room.FormPerio,"what was that");
					CollectionAssert.Contains(room.Texts,PerioVoiceTexts.SayToothAndSide);
					action();
					CollectionAssert.DoesNotContain(room.Texts,PerioVoiceTexts.SayToothAndSide);
				}
				room.Stage.Say(room.FormPerio,"4 3 4");
				Assert.AreEqual("2F 3-2-3; 3F 4-3-4",room.Values);
			});
		}

		///<summary>The same exam loaded again goes to its first tooth: the next readings must not go over it. The cell stays where it was.</summary>
		[TestMethod]
		[DataRow("checkShowPreviousExams")]
		[DataRow("checkShowPreviousProbing")]
		[DataRow("exam")]
		[DataRow("picture")]
		public void TheSameExamLoadedAgain_KeepsTheCell_AndAsksForTheTooth(string how) {
			Run(() => {
				using Room room=new Room();
				void Reload() {
					switch(how) {
						case "exam":
							room.DoubleClickExam();
							break;
						case "picture"://what Graphical and Save to Images do before they draw
							room.Grid.SaveCurExam(room.Get<PerioExam>("_perioExam"));
							room.Grid.ListPerioExams=PerioExams.Refresh(room.PatNum);
							room.Grid.ListPerioMeasures=PerioMeasures.GetForPatient(room.PatNum);
							typeof(FormPerio).GetMethod("FillGrid",FLAGS)!.Invoke(room.FormPerio,new object[] { true });
							break;
						default:
							room.ClickOn(how);
							break;
					}
				}
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3","4 3 4");
				Reload();
				Assert.IsTrue(room.Session.IsOn);
				Assert.AreEqual("4 DB Probing",room.Session.Position.ToString());
				CollectionAssert.Contains(room.Texts,PerioVoiceTexts.SayToothAndSide);
				room.Stage.Say(room.FormPerio,"5 5 5","recession 2 2 1");
				Assert.AreEqual("2F 3-2-3; 3F 4-3-4",room.Values);
				room.Stage.Say(room.FormPerio,"tooth 17 lingual 5 4 6");
				Reload();
				Assert.AreEqual("18 DL Probing",room.Session.Position.ToString());
				room.Stage.Say(room.FormPerio,"tooth 18 lingual 6 5 6");
				Assert.AreEqual("2F 3-2-3; 3F 4-3-4; 17L 5-4-6; 18L 6-5-6",room.Values);
				//While it is off, the cell goes to the first tooth as it always did, and nothing is read there.
				room.Stage.Host.StopPerio(room.FormPerio);
				room.Stage.Pump(() => !room.Session.IsOn);
				room.ClickCell(new PerioSite(5,PerioSurf.DB));
				Reload();
				Assert.AreEqual("2 DB Probing",room.Session.Position.ToString());
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"1 1 1");
				Assert.AreEqual("2F 3-2-3; 3F 4-3-4; 17L 5-4-6; 18L 6-5-6",room.Values);
			});
		}

		///<summary>Before anything was read, a setting or the exam loaded again takes nothing away: it starts at the first tooth.</summary>
		[TestMethod]
		public void OptionsBeforeTheStart_ItStartsAtTheFirstTooth() {
			Run(() => {
				using Room room=new Room();
				room.ClickOn("checkShowPreviousExams");
				room.ClickOn("radioFacialsFirst");
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"3 2 3");
				Assert.AreEqual("2F 3-2-3",room.Values);
			});
		}
		#endregion Options, keys and the exam loaded again

		#region The database refuses
		///<summary>Undo of a skipped tooth writes to the database, behind a click.</summary>
		[TestMethod]
		public void ADatabaseErrorBehindAButton_EndsTheCharting_AndTheSkippedTeethStay() {
			Run(() => {
				using Room room=new Room();
				room.Stage.Start(room.FormPerio);
				room.Stage.Say(room.FormPerio,"skip","3 2 3","undo");
				DataCore.NonQ("RENAME TABLE periomeasure TO periomeasure_away");
				try {
					PerioVoiceStage.Press(room.FormPerio,"butVoiceUndo");
				}
				finally {
					DataCore.NonQ("RENAME TABLE periomeasure_away TO periomeasure");
				}
				Assert.IsFalse(room.Session.IsOn);
				Assert.IsTrue(room.Texts.Any(x => x.StartsWith(PerioVoiceTexts.Failed,StringComparison.Ordinal)),string.Join("; ",room.Texts));
				CollectionAssert.AreEquivalent(new[] { 1,2 },PerioMeasures.GetSkipped(room.ExamNumToday));
				Assert.IsTrue(room.Chart.IsSkipped(2),"As the database has it.");
			});
		}

		///<summary>The table has no transactions: a failure in the middle must not take every skipped tooth of the exam with it.</summary>
		[TestMethod]
		public void SetSkipped_WhenAWriteFails_LosesNoTooth() {
			Fb2Db.Begin();
			long perioExamNum=PerioExams.Insert(new PerioExam { PatNum=1,ExamDate=DateTime.Today,DateTMeasureEdit=DateTime.Today });
			PerioMeasures.SetSkipped(perioExamNum,new List<int> { 1,16,17,32 });
			string keysBefore=Fb2Db.Scalar("SELECT GROUP_CONCAT(PerioMeasureNum ORDER BY PerioMeasureNum) FROM periomeasure WHERE IntTooth<>16 AND PerioExamNum="+perioExamNum);
			foreach(string what in new[] { "INSERT","DELETE" }) {
				DataCore.NonQ("CREATE TRIGGER perio_refuse BEFORE "+what+" ON periomeasure FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='refused'");
				try {
					Assert.Throws<Exception>(() => PerioMeasures.SetSkipped(perioExamNum,new List<int> { 1,17,32,5 }));
				}
				finally {
					DataCore.NonQ("DROP TRIGGER perio_refuse");
				}
				CollectionAssert.IsSubsetOf(new[] { 1,16,17,32 },PerioMeasures.GetSkipped(perioExamNum),what);
			}
			PerioMeasures.SetSkipped(perioExamNum,new List<int> { 17,1,32,5,5 });
			CollectionAssert.AreEquivalent(new[] { 1,5,17,32 },PerioMeasures.GetSkipped(perioExamNum));
			Assert.AreEqual("4",Fb2Db.Scalar("SELECT COUNT(*) FROM periomeasure WHERE PerioExamNum="+perioExamNum));
			StringAssert.StartsWith(Fb2Db.Scalar("SELECT GROUP_CONCAT(PerioMeasureNum ORDER BY PerioMeasureNum) FROM periomeasure WHERE PerioExamNum="+perioExamNum),keysBefore,
				"The rows that are right are not written again.");
			//Rows as an old fault left them: a tooth twice, and one that is not skipped
			DataCore.NonQ("INSERT INTO periomeasure (PerioExamNum,SequenceType,IntTooth,ToothValue,MBvalue,Bvalue,DBvalue,MLvalue,Lvalue,DLvalue) SELECT PerioExamNum,SequenceType,"
				+"IntTooth,ToothValue,-1,-1,-1,-1,-1,-1 FROM periomeasure WHERE IntTooth=1 AND PerioExamNum="+perioExamNum);
			DataCore.NonQ("UPDATE periomeasure SET ToothValue=0 WHERE IntTooth=5 AND PerioExamNum="+perioExamNum);
			PerioMeasures.SetSkipped(perioExamNum,new List<int> { 1,5 });
			Assert.AreEqual("1:1,5:1",Fb2Db.Scalar("SELECT GROUP_CONCAT(CONCAT(IntTooth,':',ToothValue) ORDER BY IntTooth) FROM periomeasure WHERE PerioExamNum="+perioExamNum));
			PerioMeasures.SetSkipped(perioExamNum,new List<int>());
			Assert.AreEqual(0,PerioMeasures.GetSkipped(perioExamNum).Count);
			//What somebody else marked since stays
			PerioMeasures.SetSkipped(perioExamNum,new List<int> { 1,9 });
			CollectionAssert.AreEqual(new[] { 5,9 },PerioMeasures.ChangeSkipped(perioExamNum,new List<int> { 5 },new List<int> { 1 }));
			CollectionAssert.AreEquivalent(new[] { 5,9 },PerioMeasures.GetSkipped(perioExamNum));
		}
		#endregion The database refuses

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
