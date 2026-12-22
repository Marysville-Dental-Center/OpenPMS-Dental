// What an independent review of SCRIBE-4b and SCRIBE-6 found (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md, "After the review"), in the real Chart module on the scratch database:
// whose treatment and of which day it is, a dictation that comes back after some of it was saved, a note that takes nothing, a fee changed meanwhile, and the windows of
// orders. Synthetic patients, made-up procedure codes and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using UiRefreshTests;
using UnitTestsCore;

namespace FB2Tests {
	public partial class DictatedListsTabTests {
		private const string SAID_FILLING="Completed the MO filling on three";
		private const string SAID_CROWN="Plan a crown on fourteen";

		private static DictationListResult Filling(long patNum,DateTime? dateDictated=null,long jobNum=0) {
			return DictatedDraftKit.Treatment(patNum,SAID_FILLING,new[] { DictatedDraftKit.Item(SAID_FILLING,"CompletedTreatment",SAID_FILLING,FILLING,"3","MO") },dateDictated:dateDictated,
				jobNum:jobNum);
		}

		private static DictationListResult Crown(long patNum) {
			return DictatedDraftKit.Treatment(patNum,SAID_CROWN,new[] { DictatedDraftKit.Item(SAID_CROWN,"PlannedTreatment",SAID_CROWN,CROWN,"14") });
		}

		private static string ProvNumOf(long patNum,string procCode) {
			return Fb2Db.Scalar("SELECT ProvNum FROM procedurelog WHERE PatNum="+patNum+" AND CodeNum="+ProcedureCodes.GetCodeNum(procCode));
		}

		private static void PickProvider(ObservationStage stage,long provNum) {
			((Action<long>)typeof(ChartDictationControl).GetField("ProviderPicked",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(stage.Tab)!)(provNum);
		}

		private static long ProvNumShown(ObservationStage stage) {
			return ((OpenPmsDental.UI.ComboBox)typeof(ChartDictationControl).GetField("comboProvider",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(stage.Tab)!).GetSelected<Provider>()?.ProvNum??0;
		}

		///<summary>The jobs the host has closed since the program started.</summary>
		private static long[] JobsClosed(ObservationStage stage) {
			return ((HashSet<long>)typeof(DictationHost).GetField("_hashSetAccepted",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(stage.Host)!).ToArray();
		}

		#region Whose it is
		///<summary>The hygienist's line was added, then the dentist's treatment came: it was completed, and charged, as the hygienist's.</summary>
		[TestMethod]
		public void TwoSpeakers_EachGetsTheirOwn() {
			long provNumDentist=0;
			long provNumHygienist=0;
			long patNum=Run((stage,patNumRun) => {
				stage.Add(Crown(patNumRun),provNumHygienist);
				stage.Click("butAdd");
				Assert.AreEqual(0,stage.Lines.Count);
				stage.Add(Filling(patNumRun),provNumDentist);
				Assert.AreEqual(provNumDentist,ProvNumShown(stage));
				Assert.IsTrue(stage.Lines.Single().IsTicked);
				stage.Click("butAdd");
			},patNumRun => {
				Plan(patNumRun,(FILLING,"3","MO"));
				provNumDentist=DictatedTreatmentDbTests.NewProvider();
				provNumHygienist=DictatedTreatmentDbTests.NewProvider();
				Providers.RefreshCache();
			});
			Assert.AreEqual(provNumHygienist.ToString(),ProvNumOf(patNum,CROWN));
			Assert.AreEqual(provNumDentist.ToString(),ProvNumOf(patNum,FILLING));
		}

		///<summary>While the first speaker's lines wait, the second's do not go beside them, however they come.</summary>
		[TestMethod]
		public void ASecondSpeaker_WaitsForTheFirstOnesLines() {
			long provNumOther=0;
			Run((stage,patNumRun) => {
				stage.Add(Crown(patNumRun),_provNum);
				IObservationPlace observationPlace=stage.Chart;
				Assert.AreEqual(ObservationTexts.OtherProvider,observationPlace.AddDraft(Filling(patNumRun),provNumOther));
				Assert.AreEqual(1,stage.Lines.Count);
				Assert.AreEqual(_provNum,ProvNumShown(stage),"Refused: whose the lines are is as it was.");
				stage.Click("butAdd");
				Assert.AreEqual("",observationPlace.AddDraft(Filling(patNumRun),provNumOther));
				Assert.AreEqual(provNumOther,ProvNumShown(stage));
			},patNumRun => {
				Plan(patNumRun,(FILLING,"3","MO"));
				provNumOther=DictatedTreatmentDbTests.NewProvider();
				Providers.RefreshCache();
			});
		}

		///<summary>A recording that does not say who spoke: a person says it, and neither the one before nor the one after becomes its provider.</summary>
		[TestMethod]
		public void WhoseItIs_WhenTheRecordingDoesNotSay_APersonSays() {
			long patNum=Run((stage,patNumRun) => {
				IObservationPlace observationPlace=stage.Chart;
				stage.Add(Crown(patNumRun),_provNum);
				Assert.AreEqual(ObservationTexts.SpeakerNotKnown,observationPlace.AddDraft(Filling(patNumRun),0));
				stage.Click("butAdd");
				Assert.AreEqual("",observationPlace.AddDraft(Filling(patNumRun),0));
				Assert.AreEqual(0L,ProvNumShown(stage));
				stage.Click("butAdd");
				Assert.AreEqual(ObservationTexts.NoProvider,stage.ListMessages.Last());
				Assert.AreEqual(ObservationTexts.ChooseSpeakerFirst,observationPlace.GetStartProblem(_provNum));
				PickProvider(stage,_provNum);
				Assert.AreEqual("",observationPlace.GetStartProblem(_provNum));
				stage.Click("butAdd");
			},patNumRun => Plan(patNumRun,(FILLING,"3","MO")));
			Assert.AreEqual(FILLING+" C; "+CROWN+" TP",Statuses(patNum));
		}

		///<summary>Chosen in the tab for a patient who then had no line: the next patient's exam was that provider's.</summary>
		[TestMethod]
		public void AChoiceOfTheProvider_EndsWithItsPatient() {
			long provNumPicked=0;
			long patNumOther=0;
			Run((stage,patNumRun) => {
				PickProvider(stage,provNumPicked);
				Assert.AreEqual(provNumPicked,ProvNumShown(stage));
				stage.Chart.ModuleSelected(patNumRun);
				Assert.AreEqual(provNumPicked,ProvNumShown(stage),"A refresh changes nothing.");
				stage.Chart.ModuleSelected(patNumOther);
				Assert.AreEqual(0L,ProvNumShown(stage));
				stage.Start();
				stage.Say("crown on fourteen");
				stage.Stop();
				Assert.AreEqual(_provNum,ProvNumShown(stage));
			},patNumRun => {
				provNumPicked=DictatedTreatmentDbTests.NewProvider();
				Providers.RefreshCache();
				patNumOther=DictatedTreatmentDbTests.NewPatient(_provNum);
			});
		}
		#endregion Whose it is

		#region Of which day
		///<summary>Dictated two days ago: completed, planned and in the notes with that day, once a person ticked it.</summary>
		[TestMethod]
		public void OfAnotherDay_ItIsEnteredWithThatDay() {
			const string said="Completed the MO filling on three, two carpules. Plan a crown on fourteen. She tolerated it well.";
			DateTime date=DateTime.Today.AddDays(-2);
			long patNum=Run((stage,patNumRun) => {
				stage.Add(DictatedDraftKit.Treatment(patNumRun,said,new[] { DictatedDraftKit.Item(said,"CompletedTreatment","Completed the MO filling on three, two carpules",FILLING,"3","MO",
					note:"two carpules"),DictatedDraftKit.Item(said,"PlannedTreatment","Plan a crown on fourteen",CROWN,"14") },null,
					new[] { DictatedDraftKit.Sentence(said,"Tolerated well.","She tolerated it well") },dateDictated:date),_provNum);
				Assert.IsFalse(stage.Lines.Any(x => x.IsTicked),"Nobody looked at the day yet.");
				stage.Click("butAdd");
				Assert.AreEqual(FILLING+" TP",Statuses(patNumRun));
				stage.Tick("3");
				StringAssert.Contains(Text(stage,"labelSummary"),date.ToShortDateString());
				stage.Tick("14");
				stage.Tick("");
				stage.Click("butAdd");
				Assert.AreEqual("",string.Join("/",stage.ListMessages));
				Assert.AreEqual(0,stage.Lines.Count);
			},patNumRun => {
				Plan(patNumRun,(FILLING,"3","MO"));
				MakeGroupNote(patNumRun,DateTime.Today,"Today.");
				MakeGroupNote(patNumRun,date,"That day.");
			});
			Assert.AreEqual(POut.Date(date,false),Fb2Db.Scalar("SELECT DATE_FORMAT(ProcDate,'%Y-%m-%d') FROM procedurelog WHERE PatNum="+patNum+" AND ProcStatus=2"));
			Assert.AreEqual(POut.Date(date,false),Fb2Db.Scalar("SELECT DATE_FORMAT(DateTP,'%Y-%m-%d') FROM procedurelog WHERE PatNum="+patNum+" AND ProcStatus=1"));
			Assert.AreEqual("Today.",Note(patNum,DateTime.Today));
			StringAssert.StartsWith(Note(patNum,date),"That day.");
			StringAssert.Contains(Note(patNum,date),"completed: two carpules");
			StringAssert.Contains(Note(patNum,date),"Tolerated well.");
		}

		///<summary>The day it was dictated is locked by now, or the planned procedure is on a later appointment: refused as by hand for that day. A person can choose today.</summary>
		[TestMethod]
		public void OfAnotherDay_TheChecksAreOfThatDay_AndTodayCanBeChosen() {
			long patNum=Run((stage,patNumRun) => {
				stage.Add(Filling(patNumRun,DateTime.Today.AddDays(-2)),_provNum);
				stage.Tick("3");
				PrefT.UpdateString(PrefName.SecurityLockDate,POut.Date(DateTime.Today.AddDays(-1),false));
				try {
					stage.Click("butAdd");
				}
				finally {
					PrefT.UpdateString(PrefName.SecurityLockDate,"");
				}
				StringAssert.Contains(string.Join("/",stage.Lines.Single().ListMarks),"Locked by Administrator before");
				Assert.AreEqual(FILLING+" TP",Statuses(patNumRun));
				Appointment appointment=AppointmentT.CreateAppointment(patNumRun,DateTime.Today.AddHours(9),1,_provNum);
				Fb2Db.Execute("UPDATE procedurelog SET AptNum="+appointment.AptNum+" WHERE PatNum="+patNumRun);
				stage.Chart.ModuleSelected(patNumRun);
				stage.Tick("3");
				stage.Click("butAdd");
				Assert.AreEqual(FILLING+" TP",Statuses(patNumRun));
				StringAssert.Contains(string.Join("/",stage.Lines.Single().ListMarks),"after the day");
				stage.Lines.Single().ListChanges.Single(x => x.Text=="Date").ListOptions.Single(x => x.Text.StartsWith("Today",StringComparison.Ordinal)).Action();
				stage.Chart.ModuleSelected(patNumRun);
				if(!stage.Lines.Single().IsTicked) {
					stage.Tick("3");
				}
				stage.Click("butAdd");
			},patNumRun => Plan(patNumRun,(FILLING,"3","MO")));
			Assert.AreEqual(FILLING+" C",Statuses(patNum));
			Assert.AreEqual(POut.Date(DateTime.Today,false),Fb2Db.Scalar("SELECT DATE_FORMAT(ProcDate,'%Y-%m-%d') FROM procedurelog WHERE PatNum="+patNum+" AND ProcStatus=2"));
		}
		#endregion Of which day

		#region The same dictation again
		private const string SAID_AGAIN="Completed the MO filling on three, two carpules. Plan a crown on fourteen. Tooth thirty, MB 21.5 millimeters. She tolerated it well.";

		private static DictationListResult Again(long patNum) {
			return DictatedDraftKit.Treatment(patNum,SAID_AGAIN,new[] { DictatedDraftKit.Item(SAID_AGAIN,"CompletedTreatment","Completed the MO filling on three, two carpules",FILLING,"3","MO",note:"two carpules"),
				DictatedDraftKit.Item(SAID_AGAIN,"PlannedTreatment","Plan a crown on fourteen",CROWN,"14") },null,
				new[] { DictatedDraftKit.Sentence(SAID_AGAIN,"Tolerated well.","She tolerated it well") },jobNum:91);
		}

		///<summary>All of it was added, and the program ended before the recording was closed. On another computer the chart and the note themselves show it.</summary>
		[TestMethod]
		public void AddedBefore_OnAnotherComputer_NothingTicksItself() {
			long patNum=Run((stage,patNumRun) => {
				stage.Add(Again(patNumRun),_provNum);
				Assert.IsTrue(stage.Lines.All(x => x.IsTicked));
				stage.Click("butAdd");
				Assert.AreEqual("",string.Join("/",stage.ListMessages));
				Assert.AreEqual(0,stage.Lines.Count);
			},patNumRun => {
				Plan(patNumRun,(FILLING,"3","MO"));
				MakeGroupNote(patNumRun,DateTime.Today,"Today.");
			});
			string statuses=Statuses(patNum);
			string note=Note(patNum,DateTime.Today);
			StaRunner.Run(() => {
				Fb2Db.Begin();
				LogIn();
				DictatedExamDbTests.RunChart(patNum,controlChart => {
					using ObservationStage stage=new ObservationStage(controlChart);
					stage.Open();
					stage.Add(Again(patNum),_provNum);
					Assert.AreEqual(4,stage.Lines.Count);
					Assert.IsFalse(stage.Lines.Any(x => x.IsTicked),string.Join("; ",stage.Lines.Where(x => x.IsTicked).Select(x => x.KindText+" "+x.DescriptionText)));
					stage.Click("butAdd");
				});
			});
			Assert.AreEqual(statuses,Statuses(patNum));
			Assert.AreEqual(note,Note(patNum,DateTime.Today));
		}

		///<summary>Some of it was added and the rest thrown away as the patient was left; it is opened again from Dictations.</summary>
		[TestMethod]
		public void AddedInPart_AndThePatientLeft_NothingTicksItself() {
			const string said="Plan a crown on fourteen. Plan a crown on fifteen.";
			Run((stage,patNumRun) => {
				DictationListResult Said() {
					return DictatedDraftKit.Treatment(patNumRun,said,new[] { DictatedDraftKit.Item(said,"PlannedTreatment","Plan a crown on fourteen",CROWN,"14"),
						DictatedDraftKit.Item(said,"PlannedTreatment","Plan a crown on fifteen",CROWN,"15") },jobNum:92);
				}
				long patNumOther=DictatedTreatmentDbTests.NewPatient(_provNum);
				stage.Add(Said(),_provNum);
				stage.Tick("15");
				stage.Click("butAdd");
				Assert.AreEqual("15",stage.Lines.Single().PlaceText);
				stage.QueueAnswers.Enqueue(ChartLeaveAnswer.ThrowAway);
				Assert.IsTrue(stage.Chart.Observations_TryLeave(patNumOther,"Stay"));
				stage.Chart.ModuleSelected(patNumOther);
				stage.Chart.ModuleSelected(patNumRun);
				Fb2Db.Execute("UPDATE procedurelog SET ToothNum='13' WHERE PatNum="+patNumRun);//corrected in the Chart since: the chart alone does not show it any more
				stage.Chart.ModuleSelected(patNumRun);
				stage.Add(Said(),_provNum);
				Assert.AreEqual(2,stage.Lines.Count);
				Assert.IsFalse(stage.Lines.Any(x => x.IsTicked));
				Assert.IsTrue(stage.Lines.All(x => x.ListMarks.Count==1));
			});
		}
		#endregion The same dictation again

		#region The visit's note, and the recording
		///<summary>There is no group note of the visit: the line was gone and the recording was closed, and with it the sound.</summary>
		[TestMethod]
		public void WhatTheNoteDoesNotTake_StaysInTheList_AndKeepsTheRecording() {
			const string said="Plan a crown on fourteen. She tolerated it well.";
			long patNum=Run((stage,patNumRun) => {
				stage.Add(DictatedDraftKit.Treatment(patNumRun,said,new[] { DictatedDraftKit.Item(said,"PlannedTreatment","Plan a crown on fourteen",CROWN,"14") },null,
					new[] { DictatedDraftKit.Sentence(said,"Tolerated well.","She tolerated it well") },jobNum:93),_provNum);
				stage.Click("butAdd");
				StringAssert.Contains(string.Join("/",stage.ListMessages),"Tolerated well.");
				CollectionAssert.DoesNotContain(JobsClosed(stage),93L);
				IChartLine chartLine=stage.Lines.Single();
				Assert.AreEqual("Tolerated well.",chartLine.DescriptionText);
				Assert.IsFalse(chartLine.IsTicked);
				Assert.IsTrue(chartLine.ListMarks.Count>0);
				MakeGroupNote(patNumRun,DateTime.Today,"Today.");
				stage.Chart.ModuleSelected(patNumRun);
				stage.Tab.SelectLine(chartLine.Key);
				stage.Tick("");
				stage.Click("butAdd");
				Assert.AreEqual(0,stage.Lines.Count);
				CollectionAssert.Contains(JobsClosed(stage),93L);
			});
			Assert.AreEqual("Today.|Tolerated well.",Note(patNum,DateTime.Today));
		}
		#endregion The visit's note, and the recording

		///<summary>Another computer changed the planned fee while the button showed the old one.</summary>
		[TestMethod]
		public void AFeeChangedMeanwhile_IsNotCharged_UntilItWasSeen() {
			long patNum=Run((stage,patNumRun) => {
				stage.Add(Filling(patNumRun),_provNum);
				Assert.IsTrue(stage.Lines.Single().IsTicked);
				Fb2Db.Execute("UPDATE procedurelog SET ProcFee=987 WHERE PatNum="+patNumRun);
				stage.Click("butAdd");
				Assert.AreEqual(FILLING+" TP",Statuses(patNumRun));
				Assert.IsFalse(stage.Lines.Single().IsTicked);
				StringAssert.Contains(string.Join("/",stage.Lines.Single().ListMarks),987d.ToString("c"));
				stage.Tick("3");
				stage.Click("butAdd");
			},patNumRun => Plan(patNumRun,(FILLING,"3","MO")));
			Assert.AreEqual(FILLING+" C",Statuses(patNum));
		}

		#region The windows of orders
		///<summary>Edit Lab Case is beside the program, so Open can be pressed again: that made a second lab case.</summary>
		[TestMethod]
		public void OpenPressedAgain_BringsItsWindowForward() {
			const string said="Zirconia crown on fourteen, shade A2, due in ten days";
			Run((stage,patNumRun) => {
				PatientWindows patientWindows=new PatientWindows();
				stage.Chart.PatientWindowsOpen=patientWindows;
				stage.Add(DictatedDraftKit.Lab(patNumRun,said,"Crown","14","Zirconia","A2","in ten days",""),0);
				try {
					Open(stage,"Lab case");
					stage.Click("butOpen");
					Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM labcase WHERE PatNum="+patNumRun));
					Assert.AreEqual(1,patientWindows.GetOpen().Count);
				}
				finally {
					patientWindows.CloseAllWithoutSaving();
				}
				Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM labcase WHERE PatNum="+patNumRun));
				Open(stage,"Lab case");
				Assert.AreEqual(1,patientWindows.GetOpen().Count,"Closed, and opened anew.");
				patientWindows.CloseAllWithoutSaving();
			});
		}

		///<summary>Dictated in Edit Lab Case, whose due date is typed already: the dictated one was dropped without a word.</summary>
		[TestMethod]
		public void ADueDateTheFieldHasNoPlaceFor_IsWrittenInTheInstructions() {
			const string said="Zirconia crown on fourteen, shade A2, due in ten days";
			StaRunner.Run(() => {
				Fb2Db.Begin();
				LogIn();
				_provNum=DictatedTreatmentDbTests.NewProvider();
				long patNum=DictatedTreatmentDbTests.NewPatient(_provNum);
				LabCase labCase=new LabCase { PatNum=patNum,ProvNum=_provNum,DateTimeCreated=DateTime.Now,DateTimeDue=DateTime.Today.AddDays(20) };
				LabCases.Insert(labCase);
				string instructions="";
				string marks="";
				string due="";
				using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit { LabCaseCur=labCase,FuncDictationHost=() => null };
				Show(formLabCaseEdit,() => {
					typeof(FormLabCaseEdit).GetMethod("TakeDictated",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formLabCaseEdit,
						new object[] { DictatedDraftKit.Lab(patNum,said,"Crown","14","Zirconia","A2","in ten days","") });
					instructions=Find(formLabCaseEdit,"textInstructions").Text;
					due=Find(formLabCaseEdit,"textDateDue").Text;
					marks=Find(formLabCaseEdit,"labelDictated").Text;
					typeof(FormLabCaseEdit).GetField("_isDictated",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formLabCaseEdit,false);
				});
				StringAssert.StartsWith(due,DateTime.Today.AddDays(20).ToShortDateString());
				StringAssert.Contains(instructions,DateTime.Today.AddDays(10).ToShortDateString());
				StringAssert.Contains(marks,"due date");
			});
		}

		///<summary>Dictated in Medical, about two of its lists: the second one was said by nothing, and Save closed the dictation.</summary>
		[TestMethod]
		public void MedicalFlags_AreCountedOnTheirTabs_AndSaveAsksAboutATabNotLookedAt() {
			const string said="Allergic to penicillin. Has a pacemaker.";
			StaRunner.Run(() => {
				Fb2Db.Begin();
				LogIn();
				_provNum=DictatedTreatmentDbTests.NewProvider();
				long patNum=DictatedTreatmentDbTests.NewPatient(_provNum);
				List<string> listAsked=new List<string>();
				bool isAnswerYes=false;
				string tabs="";
				string tabAfterNo="";
				using FormMedical formMedical=new FormMedical(PatientNotes.Refresh(patNum,patNum),Patients.GetPat(patNum),"tabMedical") { FuncDictationHost=() => null };
				typeof(FormMedical).GetProperty("FuncAskDictated")?.SetValue(formMedical,new Func<string,bool>(x => {
					listAsked.Add(x);
					return isAnswerYes;
				}));
				DialogResult dialogResult=Show(formMedical,() => {
					typeof(FormMedical).GetMethod("TakeDictated",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formMedical,new object[] { DictatedDraftKit.Flags(patNum,said,
						DictatedDraftKit.Flag(said,"Allergy","Penicillin","Allergic to penicillin"),DictatedDraftKit.Flag(said,"Condition","Pacemaker","Has a pacemaker")) });
					OpenPmsDental.UI.TabControl tabControl=(OpenPmsDental.UI.TabControl)Find(formMedical,"tabControlFormMedical");
					tabs=string.Join(";",tabControl.TabPages.Cast<OpenPmsDental.UI.TabPage>().Where(x => x.Text.Contains('(')).Select(x => x.Text));
					((RadioButton)Find(formMedical,"radioMedsDocumentedYes")).Checked=false;
					Assert.AreEqual("tabAllergies",tabControl.SelectedTab.Name);
					Press(formMedical,"butSave");
					tabAfterNo=tabControl.SelectedTab.Name;
					Assert.IsTrue(formMedical.Visible,"It waits for the other tab.");
					Press(formMedical,"butSave");
				});
				Assert.AreEqual(DialogResult.OK,dialogResult);
				Assert.AreEqual("Problems (1);Allergies (1)",tabs);
				Assert.AreEqual("tabProblems",tabAfterNo,"No opens it.");
				StringAssert.Contains(listAsked.Single(),"Problems");
			});
		}
		#endregion The windows of orders
	}
}
