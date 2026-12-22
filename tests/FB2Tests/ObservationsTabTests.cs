// SCRIBE-2b (docs/port-notes/SCRIBE-2b.md): the Chart module's Dictation tab, the real module on the scratch database (Fb2Db), with a microphone and a transcription
// computer of the test's (ObservationStage). What Add to Chart writes is compared with what the module's own buttons write; what waits is never written, never in a
// picture of the tooth chart that is printed or saved, and never another patient's. Synthetic patients, made-up procedure codes and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using UiRefreshTests;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class ObservationsTabTests {
		[TestInitialize]
		public void TestInitialize() {
			DictatedExamDbTests.SetUp();
		}

		private static void Run(long patNum,Action<ObservationStage> action) {
			StaRunner.Run(() => {
				Fb2Db.Begin();//the culture and the connection of this thread
				LogIn();
				DictatedExamDbTests.RunChart(patNum,controlChart => {
					using ObservationStage observationStage=new ObservationStage(controlChart);
					observationStage.Open();
					action(observationStage);
				});
			});
		}

		private static void LogIn() {
			Fb2Db.LogInWith(EnumPermType.Setup,EnumPermType.ProcComplCreate,EnumPermType.ProcCompleteEdit,EnumPermType.ProcedureNoteFull,EnumPermType.ProcExistingEdit,
				EnumPermType.ProcCompleteNote,EnumPermType.ProcCompleteStatusEdit);
		}

		private static string CountRows(long patNum) {
			return Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE PatNum="+patNum)+" "+Fb2Db.Scalar("SELECT COUNT(*) FROM toothinitial WHERE PatNum="+patNum);
		}

		private static List<string> GetRows(string table,long patNum,params string[] arrayColumnsOwn) {
			List<string> listRows=DictatedExamDbTests.GetRows(table,patNum,arrayColumnsOwn).ConvertAll(DictatedExamDbTests.Key);
			listRows.Sort(StringComparer.Ordinal);
			return listRows;
		}

		private static Procedure MakeGroupNote(long patNum,long provNum,string note) {
			Procedure procedure=new Procedure { PatNum=patNum,ProcStatus=ProcStat.EC,ProcDate=DateTime.Today,DateEntryC=DateTime.Now,ProvNum=provNum,
				CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode),Note=note };
			Procedures.Insert(procedure);
			return procedure;
		}

		///<summary>Nothing is in the database before Add to Chart, and after it what the Chart's own buttons write.</summary>
		[TestMethod]
		public void AddToChart_WritesWhatTheButtonsWrite_AndNothingBefore() {
			long provNum=ProviderT.CreateProvider("SCT1");
			long patNumButtons=DictatedExamDbTests.NewPatient(provNum);
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			StaRunner.Run(() => {
				Fb2Db.Begin();
				DictatedExamDbTests.RunChart(patNumButtons,controlChart => {
					DictatedExamDbTests.Select(controlChart,"1","16");
					DictatedExamDbTests.Call(controlChart,"butMissing_Click",controlChart,EventArgs.Empty);
					DictatedExamDbTests.Press(controlChart,DictatedExamDbTests.CODE_CROWN,ProcStat.EO,"","14");
					DictatedExamDbTests.Press(controlChart,DictatedExamDbTests.CODE_FILLING_TWO,ProcStat.EC,"MO","3");
				});
			});
			Run(patNum,stage => {
				stage.Start();
				stage.Say("missing one and sixteen","crown on fourteen","MO amalgam on three, done here","crown on thirty");
				stage.Quiet();
				Assert.AreEqual(5,stage.Lines.Count);
				Assert.AreEqual("0 0",CountRows(patNum),"Nothing before Add to Chart");
				stage.Tick("30");
				stage.Stop();
				Assert.AreEqual("0 0",CountRows(patNum));
				stage.Click("butAdd");
				Assert.AreEqual("",string.Join("/",stage.ListMessages));
				Assert.AreEqual("2 2",CountRows(patNum));
				Assert.AreEqual("30",stage.Lines.Single().PlaceText,"What is not ticked stays, and is not saved.");
				Assert.AreEqual(patNum,stage.Chart.Observations_PatNumPending);
			});
			string[] arrayColumnsOwn=DictatedExamDbTests._arrayColumnsOwn.Append("SecUserNumEntry").ToArray();//Fb2Db.Begin signs another user in for each thread
			Assert.AreEqual(string.Join("\n",GetRows("procedurelog",patNumButtons,arrayColumnsOwn)),string.Join("\n",GetRows("procedurelog",patNum,arrayColumnsOwn)));
			string[] arrayColumns={ "ToothInitialNum","PatNum","SecDateTEntry","SecDateTEdit" };
			CollectionAssert.AreEqual(GetRows("toothinitial",patNumButtons,arrayColumns),GetRows("toothinitial",patNum,arrayColumns));
			Assert.AreEqual("2",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE PatNum="+patNum+" AND ProvNum="+provNum));
		}

		[TestMethod]
		public void MarkMissingToo_OnlyWhenTicked() {
			long provNum=ProviderT.CreateProvider("SCT2");
			foreach(bool isAsked in new[] { false,true }) {
				long patNum=DictatedExamDbTests.NewPatient(provNum);
				Run(patNum,stage => {
					stage.Start();
					stage.Say("implant at nineteen");
					stage.Stop();
					Assert.IsFalse(stage.Lines.Single().IsTicked,"A doubt is not ticked.");
					stage.Select("19");
					Assert.IsFalse(stage.Tab.LineSelectedNow!.ListChoices.Single(x => x.IsCheck).IsChecked,"Never ticked by itself");
					if(isAsked) {
						stage.Choose("Also mark #19 missing");
					}
					if(!stage.Lines.Single().IsTicked) {
						stage.Tick("19");
					}
					stage.Click("butAdd");
					Assert.AreEqual("",string.Join("/",stage.ListMessages));
				});
				Assert.AreEqual(isAsked ? "1 1" : "1 0",CountRows(patNum));
			}
		}

		[TestMethod]
		public void AnotherPatient_SeesNoneOfIt_AndTheListComesBackWithItsOwn() {
			long provNum=ProviderT.CreateProvider("SCT3");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			long patNumOther=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				stage.Start();
				stage.Say("crown on fourteen");
				stage.Stop();
				//Something changed the patient without asking first: the lines wait with their own.
				stage.Chart.ModuleSelected(patNumOther);
				Assert.AreEqual(0,stage.Lines.Count);
				Assert.AreEqual(patNum,stage.Chart.Observations_PatNumPending);
				stage.Click("butAdd");
				stage.Click("butVoice");
				Assert.IsFalse(stage.Session.IsOn,"Nothing is dictated for another patient meanwhile.");
				Assert.AreEqual("0 0",CountRows(patNumOther));
				stage.Chart.ModuleSelected(patNum);
				Assert.AreEqual("14",stage.Lines.Single().PlaceText);
				stage.Click("butAdd");
			});
			Assert.AreEqual("0 0",CountRows(patNumOther));
			Assert.AreEqual("1 0",CountRows(patNum));
		}

		[TestMethod]
		public void LeavingAPatient_AsksAddThrowAwayOrStay() {
			long provNum=ProviderT.CreateProvider("SCT4");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			long patNumOther=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				Assert.IsTrue(stage.Chart.Observations_TryLeave(patNumOther,"Stay"),"Nothing waits: nothing is asked.");
				stage.Start();
				stage.Say("crown on fourteen","veneer on eight");
				stage.Stop();
				Assert.IsTrue(stage.Chart.Observations_TryLeave(patNum,"Stay"),"The same patient");
				Assert.AreEqual(0,stage.ListQuestions.Count);
				Assert.IsFalse(stage.Chart.Observations_TryLeave(patNumOther,"Stay"));
				Assert.AreEqual(2,stage.Lines.Count);
				Assert.AreEqual("0 0",CountRows(patNum));
				//Added, and asked again for the one that has no code.
				stage.QueueAnswers.Enqueue(ChartLeaveAnswer.Add);
				Assert.IsFalse(stage.Chart.Observations_TryLeave(patNumOther,"Stay"));
				Assert.AreEqual("1 0",CountRows(patNum));
				Assert.AreEqual("8",stage.Lines.Single().PlaceText);
				StringAssert.Contains(stage.ListQuestions.Last(),"none ticked");
				stage.QueueAnswers.Enqueue(ChartLeaveAnswer.ThrowAway);
				Assert.IsTrue(stage.Chart.Observations_TryLeave(patNumOther,"Stay"));
				Assert.AreEqual(0L,stage.Chart.Observations_PatNumPending);
				Assert.AreEqual("1 0",CountRows(patNum));
			});
		}

		[TestMethod]
		public void PatientSwitchedMidPhrase_TheLateAnswerIsNowhere() {
			long provNum=ProviderT.CreateProvider("SCT5");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			long patNumOther=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				stage.Start();
				stage.Say("crown on fourteen");
				stage.Stage.SpeakAndWait("crown on thirty",stage.Session,1);
				stage.QueueAnswers.Enqueue(ChartLeaveAnswer.ThrowAway);
				Assert.IsTrue(stage.Chart.Observations_TryLeave(patNumOther,"Stay"));
				StringAssert.Contains(stage.ListQuestions.Single(),"not read","The words that were not read are told.");
				stage.Chart.ModuleSelected(patNumOther);
				stage.Stage.Answer();
				System.Threading.Thread.Sleep(200);
				stage.Pump(() => true);
				Assert.AreEqual(0,stage.Lines.Count);
				Assert.IsFalse(stage.Session.IsOn);
			});
			Assert.AreEqual("0 0",CountRows(patNum));
			Assert.AreEqual("0 0",CountRows(patNumOther));
		}

		///<summary>The module's own refresh, and what another computer changed.</summary>
		[TestMethod]
		public void ARefresh_KeepsTheLines_AndLooksAtThemAgain() {
			long provNum=ProviderT.CreateProvider("SCT6");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				stage.Start();
				stage.Say("crown on fourteen","crown on fifteen");
				Procedures.Insert(new Procedure { PatNum=patNum,ProvNum=provNum,CodeNum=ProcedureCodes.GetCodeNum(DictatedExamDbTests.CODE_CROWN),ToothNum="14",ProcStatus=ProcStat.EO,
					DateTP=DateTime.Today });
				stage.Chart.ModuleSelected(patNum);
				Assert.IsTrue(stage.Session.IsOn,"A refresh does not close the microphone.");
				Assert.AreEqual(2,stage.Lines.Count);
				Assert.IsFalse(stage.Line("14").IsTicked,"It is on the chart by now.");
				Assert.IsTrue(stage.Line("14").ListMarks.Count>0);
				Assert.IsTrue(stage.Line("15").IsTicked);
				stage.Say("crown on twelve");
				Assert.AreEqual(3,stage.Lines.Count);
				stage.Chart.ModuleUnselected();
				stage.Pump(() => !stage.Session.IsOn);
				Assert.AreEqual(patNum,stage.Chart.Observations_PatNumPending,"Leaving the module closes the microphone and keeps the lines.");
			});
		}

		[TestMethod]
		public void WhoDictated_AChoiceInTheTabStays() {
			long provNum=ProviderT.CreateProvider("SCT7");
			long provNumPicked=ProviderT.CreateProvider("SCT8");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				System.Reflection.FieldInfo fieldInfo=typeof(ChartDictationControl).GetField("ProviderPicked",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
				((Action<long>)fieldInfo.GetValue(stage.Tab)!)(provNumPicked);
				stage.Start();
				stage.Say("crown on fourteen");
				stage.Stop();
				stage.Start();
				Assert.IsTrue(stage.Session.IsOn,"The appointment's provider is a guess, and refuses nothing.");
				stage.Say("crown on fifteen");
				stage.Stop();
				stage.Click("butAdd");
			});
			Assert.AreEqual("2",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE PatNum="+patNum+" AND ProvNum="+provNumPicked));
		}

		#region Only what was ticked when Add to Chart was pressed
		private static Procedure InsertCrown(long patNum,long provNum,string toothNum) {
			Procedure procedure=new Procedure { PatNum=patNum,ProvNum=provNum,CodeNum=ProcedureCodes.GetCodeNum(DictatedExamDbTests.CODE_CROWN),ToothNum=toothNum,ProcStatus=ProcStat.EO,
				DateTP=DateTime.Today };
			Procedures.Insert(procedure);
			return procedure;
		}

		///<summary>A line is unticked because the chart has it already; another computer deletes that, and the line ticks itself as Add to Chart reads the chart again.</summary>
		[TestMethod]
		public void ALineThatTicksItselfUnderTheButton_WaitsForTheNextPress() {
			long provNum=ProviderT.CreateProvider("SCTF");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Procedure procedure=InsertCrown(patNum,provNum,"14");
			Run(patNum,stage => {
				stage.Start();
				stage.Say("crown on fourteen","crown on fifteen");
				stage.Stop();
				Assert.IsFalse(stage.Line("14").IsTicked);
				Fb2Db.Execute("UPDATE procedurelog SET ProcStatus="+(int)ProcStat.D+" WHERE ProcNum="+procedure.ProcNum);
				stage.Click("butAdd");
				Assert.AreEqual("",string.Join("/",stage.ListMessages));
				Assert.AreEqual("15",Fb2Db.Scalar("SELECT GROUP_CONCAT(ToothNum) FROM procedurelog WHERE ProcStatus<>6 AND PatNum="+patNum));
				Assert.AreEqual("14",stage.Lines.Single().PlaceText);
				Assert.IsTrue(stage.Lines.Single().IsTicked,"It is seen ticked, and the next press is about it.");
				stage.Click("butAdd");
				Assert.AreEqual(0,stage.Lines.Count);
			});
			Assert.AreEqual("14,15",Fb2Db.Scalar("SELECT GROUP_CONCAT(ToothNum ORDER BY ToothNum) FROM procedurelog WHERE ProcStatus<>6 AND PatNum="+patNum));
		}

		///<summary>By a refresh of the module, a choice of the line, a correction by voice, or the mark that goes.</summary>
		[TestMethod]
		public void ALineUntickedByHand_IsNeverAdded_UntilAPersonTicksIt() {
			long provNum=ProviderT.CreateProvider("SCTG");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			InsertCrown(patNum,provNum,"5");
			Run(patNum,stage => {
				stage.Start();
				stage.Say("implant at nineteen","crown on five","crown on fourteen");
				stage.Tick("5");//seen, ticked, and unticked again
				stage.Tick("5");
				stage.Tick("14");
				stage.Tick("19");
				stage.Tick("19");
				stage.Say("no, fifteen");
				stage.Stop();
				stage.Select("19");
				stage.Choose("Also mark #19 missing");
				//A mark that comes and goes again: another computer charts the crown, and takes it out.
				InsertCrown(patNum,provNum,"15");
				stage.Chart.ModuleSelected(patNum);
				Assert.IsTrue(stage.Line("15").ListMarks.Count>0);
				Fb2Db.Execute("UPDATE procedurelog SET ProcStatus="+(int)ProcStat.D+" WHERE PatNum="+patNum);
				stage.Chart.ModuleSelected(patNum);
				Assert.IsTrue(stage.Lines.All(x => x.CanTick && x.ListMarks.Count==0 && !x.IsTicked),string.Join("/",stage.Lines.Select(x => x.PlaceText+x.IsTicked+string.Join(",",x.ListMarks))));
				stage.Click("butAdd");
				Assert.AreEqual(3,stage.Lines.Count);
				Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE ProcStatus<>6 AND PatNum="+patNum));
				stage.Tick("15");
				stage.Click("butAdd");
			});
			Assert.AreEqual("15",Fb2Db.Scalar("SELECT GROUP_CONCAT(ToothNum) FROM procedurelog WHERE ProcStatus<>6 AND PatNum="+patNum));
		}

		///<summary>Added while the dentist goes on speaking: a correction or "undo" then said is of what is on the chart. It is told at once, and never shown as done.</summary>
		[TestMethod]
		[DataRow("no, fifteen")]
		[DataRow("undo")]
		public void ACorrectionAfterAdding_IsToldAtOnce_AndTheChartIsAsItWas(string text) {
			long provNum=ProviderT.CreateProvider(text=="undo" ? "SCTH" : "SCTI");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				stage.Start();
				stage.Say("crown on fourteen");
				stage.Click("butAdd");
				Assert.AreEqual("1 0",CountRows(patNum));
				Assert.IsTrue(stage.Session.IsOn);
				stage.Say(text);
				Assert.IsFalse(stage.Session.IsLastUndone);
				ObservationView observationView=ObservationView.Create(stage.Session,false,"");
				Assert.AreEqual(ObservationTexts.OnChartAlready,observationView.Large);
				Assert.IsTrue(observationView.IsAlarm);
				stage.Say("crown on five");
				Assert.AreEqual("5 Crown",ObservationView.Create(stage.Session,false,"").Large);
				Assert.AreEqual(1,stage.Lines.Count);
			});
			Assert.AreEqual("14",Fb2Db.Scalar("SELECT GROUP_CONCAT(ToothNum) FROM procedurelog WHERE PatNum="+patNum));
		}

		///<summary>The database goes away as the button is pressed: a message, and the lines stay. It fails for one line: the others are saved, and that is told.</summary>
		[TestMethod]
		public void AddToChart_WhenTheDatabaseFails_KeepsWhatWasNotSaved() {
			long provNum=ProviderT.CreateProvider("SCTJ");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				stage.Start();
				stage.Say("crown on fourteen","crown on fifteen");
				stage.Stop();
				DataCore.NonQ("CREATE TRIGGER chart_refuse BEFORE INSERT ON procedurelog FOR EACH ROW IF NEW.ToothNum='14' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='refused'; END IF");
				try {
					stage.Click("butAdd");
				}
				finally {
					DataCore.NonQ("DROP TRIGGER chart_refuse");
				}
				Assert.AreEqual("15",Fb2Db.Scalar("SELECT GROUP_CONCAT(ToothNum) FROM procedurelog WHERE PatNum="+patNum));
				Assert.AreEqual("14",stage.Lines.Single().PlaceText);
				Assert.IsTrue(stage.Lines.Single().ListMarks.Any(x => x.Contains("could not be saved",StringComparison.Ordinal)));
				stage.Tick("14");
				DataCore.NonQ("RENAME TABLE toothinitial TO toothinitial_away");
				try {
					DictatedExamDbTests.Call(stage.Chart,"Observations_Save",patNum);
				}
				finally {
					DataCore.NonQ("RENAME TABLE toothinitial_away TO toothinitial");
				}
				Assert.AreEqual(ObservationTexts.NotSaved,stage.ListMessages.Single());
				Assert.IsTrue(stage.Lines.Single().IsTicked);
				stage.Click("butAdd");
			});
			Assert.AreEqual("2 0",CountRows(patNum));
		}

		///<summary>The findings are on the chart, and their note cannot be written: the lines are given to be copied, whatever fails.</summary>
		[TestMethod]
		public void TheNoteThatFails_GivesTheLinesToCopy() {
			long provNum=ProviderT.CreateProvider("SCTK");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			MakeGroupNote(patNum,provNum,"Patient seen.");
			LogIn();
			Assert.AreEqual(DictationVisitNoteWriter.TextNotSaved,
				new DictationVisitNoteWriter(new DictationRecords()).Append(patNum,new[] { "#19 O: watch" },x => throw new InvalidOperationException()));
		}
		#endregion Only what was ticked when Add to Chart was pressed

		#region Findings and the visit's note
		[TestMethod]
		public void Findings_GoToTheEndOfTodaysGroupNote() {
			long provNum=ProviderT.CreateProvider("SCT9");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Procedure procedureNote=MakeGroupNote(patNum,provNum,"Patient seen.");
			LogIn();
			Assert.AreEqual("",ProcNoteEditing.CanEdit(ProcNoteEditing.LoadProcedure(procedureNote.ProcNum),isAuditMode:false).Reason);
			Run(patNum,stage => {
				stage.Start();
				stage.Say("watch nineteen occlusal");
				stage.Stop();
				stage.Click("butAdd");
				Assert.AreEqual("",string.Join("/",stage.ListMessages));
				Assert.AreEqual(0,stage.Lines.Count);
			});
			Assert.AreEqual("Patient seen.\r\n#19 O: watch nineteen occlusal",
				Fb2Db.Scalar("SELECT Note FROM procnote WHERE ProcNum="+procedureNote.ProcNum+" ORDER BY EntryDateTime DESC,ProcNoteNum DESC LIMIT 1").Replace("\r\n","\n").Replace("\n","\r\n"),
				true);
		}

		[TestMethod]
		public void Findings_WithNoNote_OrASignedOne_AreShownToCopy() {
			long provNum=ProviderT.CreateProvider("SCTA");
			foreach(bool isSigned in new[] { false,true }) {
				long patNum=DictatedExamDbTests.NewPatient(provNum);
				if(isSigned) {
					Procedure procedureNote=MakeGroupNote(patNum,provNum,"Patient seen.");
					Fb2Db.Execute("UPDATE procnote SET Signature='not a real signature' WHERE ProcNum="+procedureNote.ProcNum);
				}
				string notesBefore=Fb2Db.Scalar("SELECT COUNT(*) FROM procnote WHERE PatNum="+patNum);
				Run(patNum,stage => {
					stage.Start();
					stage.Say("watch nineteen occlusal");
					stage.Stop();
					stage.Click("butAdd");
					StringAssert.Contains(stage.ListMessages.Single(),"#19 O: ");
					StringAssert.Contains(stage.ListMessages.Single(),"not added");
				});
				Assert.AreEqual(notesBefore,Fb2Db.Scalar("SELECT COUNT(*) FROM procnote WHERE PatNum="+patNum));
			}
		}
		#endregion Findings and the visit's note

		#region The tooth chart
		///<summary>What is printed, put on a sheet, or saved to Images is GetBitmap's picture.</summary>
		[TestMethod]
		public void WhatWaits_IsNotInAPictureThatIsPrintedOrSaved() {
			long provNum=ProviderT.CreateProvider("SCTB");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				dynamic toothChartWrapper=DictatedExamDbTests.GetField<System.Windows.Forms.Control>(stage.Chart,"toothChartWrapper");
				toothChartWrapper.DrawMode=DrawingMode.Simple2D;
				stage.Chart.ModuleSelected(patNum);
				string before=Describe((Bitmap)toothChartWrapper.GetBitmap());
				stage.Start();
				stage.Say("missing one and sixteen","crown on fourteen","MO amalgam on three","veneer on eight");
				Assert.IsNotNull(toothChartWrapper.TcDataPending,"It is drawn on the screen,");
				Assert.AreEqual(before,Describe((Bitmap)toothChartWrapper.GetBitmap()),"and in no picture.");
				stage.Stop();
				stage.Click("butAdd");
				Assert.AreNotEqual(before,Describe((Bitmap)toothChartWrapper.GetBitmap()));
				stage.QueueAnswers.Enqueue(ChartLeaveAnswer.ThrowAway);
				stage.Chart.Observations_TryLeave(0,"Stay");
				Assert.IsNull(toothChartWrapper.TcDataPending);
			});

			static string Describe(Bitmap bitmap) {
				using(bitmap) {
					using System.IO.MemoryStream memoryStream=new System.IO.MemoryStream();
					bitmap.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Bmp);
					return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memoryStream.ToArray()));
				}
			}
		}

		[TestMethod]
		public void ALineAndItsTooth_AreSelectedTogether() {
			long provNum=ProviderT.CreateProvider("SCTC");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				ToothChartRelay toothChartRelay=DictatedExamDbTests.GetField<ToothChartRelay>(stage.Chart,"_toothChartRelay");
				stage.Start();
				stage.Say("crown on fourteen","crown on fifteen");
				stage.Select("14");
				CollectionAssert.AreEqual(new[] { "14" },toothChartRelay.SelectedTeeth.ToArray());
				stage.Select("15");
				CollectionAssert.AreEqual(new[] { "15" },toothChartRelay.SelectedTeeth.ToArray());
				toothChartRelay.SetSelected("15",false);
				toothChartRelay.SetSelected("14",true);
				DictatedExamDbTests.Call(stage.Chart,"toothChart_ToothSelectionsChanged",stage.Chart);
				Assert.AreEqual("14",stage.Tab.LineSelectedNow!.PlaceText);
			});
		}
		#endregion The tooth chart

		[TestMethod]
		public void LogOff_ForgetsTheLines_AndSavesNothing() {
			long provNum=ProviderT.CreateProvider("SCTD");
			long patNum=DictatedExamDbTests.NewPatient(provNum);
			Run(patNum,stage => {
				stage.Start();
				stage.Say("crown on fourteen");
				stage.Host.Stop();
				Assert.IsFalse(stage.Session.IsOn);
				Assert.AreEqual(0L,stage.Chart.Observations_PatNumPending);
			});
			Assert.AreEqual("0 0",CountRows(patNum));
		}
	}
}
