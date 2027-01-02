// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3; docs/port-notes/SCRIBE-5b.md): voice charting on the program's own grid, and above all the ways
// it could put a reading where it does not belong: an answer that comes after a click, a resize, a stop, another exam or another advance order; a phrase that
// goes on across a click; a chart that does not do what it was asked. None may enter a reading at another place than it was said for, and each must be told.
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
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	[TestClass]
	public class PerioVoiceTests {
		private static DrivenGrid? _drivenGrid;

		[ClassInitialize]
		public static void Initialize(TestContext testContext) {
			_drivenGrid=GridPath.CreateGrid();
		}

		[ClassCleanup]
		public static void Cleanup() {
			_drivenGrid?.Dispose();
		}

		private static PerioVoiceRig Rig(params int[] skipped) {
			return new PerioVoiceRig(_drivenGrid!,skipped:skipped);
		}

		private static void AreSame(string expected,PerioVoiceRig rig) {
			Assert.AreEqual(expected,rig.Describe(),"Notice: "+rig.Session.NoticeText+" "+rig.Session.EndText);
		}

		#region Start
		[TestMethod]
		public void Start_InANewExam_ReadsFromItsFirstTooth() {
			using PerioVoiceRig rig=Rig(1);
			Assert.IsFalse(rig.Session.IsOn);
			rig.Start();
			Assert.AreEqual(PerioVoiceState.Listening,rig.Session.State);
			Assert.AreEqual(1,rig.CountOpened);
			rig.Do("three two three","4 3 4");
			AreSame("2F 3-2-3; 3F 4-3-4",rig);
			Assert.AreEqual("4 DB Probing",rig.Position);
			Assert.AreEqual("4 3 4",rig.Session.HeardLast);
			Assert.AreEqual(2,rig.CountActivity,"Speaking is using the program");
			Assert.IsTrue(rig.ListPrompts.All(x => x==PerioPrompt.Get(ToothNumberingNomenclature.Universal)));
		}

		[TestMethod]
		public void Start_OnACellThatIsFilled_AsksWhere_UnlessTheOperatorChoseIt() {
			using(PerioVoiceRig rig=Rig()) {
				rig.Chart.Do(Reading(1,PerioSurf.DB,4));
				rig.Chart.Select(new PerioSite(1,PerioSurf.DB));
				rig.Start();
				Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
				rig.Say("323");
				AreSame("1F 4-x-x",rig);
				rig.Do("tooth 2 facial 323");
				AreSame("1F 4-x-x; 2F 3-2-3",rig);
			}
			using(PerioVoiceRig rig=Rig()) {
				rig.Chart.Do(Reading(1,PerioSurf.DB,4));
				rig.Click(1,PerioSurf.DB);
				rig.Start();
				rig.Do("323");
				AreSame("1F 3-2-3",rig);
			}
		}

		[TestMethod]
		public void Start_IsRefused_WithTheReason() {
			using(PerioVoiceRig rig=Rig()) {
				GridPath.SelectExam(rig.Grid,0,canEdit:false);
				rig.Start();
				Assert.AreEqual(PerioVoiceTexts.ReadOnlyExam,rig.Session.EndText);
				GridPath.SelectExam(rig.Grid,-1);
				rig.Start();
				Assert.AreEqual(PerioVoiceTexts.NoExam,rig.Session.EndText);
			}
			foreach((string state,string text) in new[] { ("Offline",PerioVoiceTexts.Offline),("PausedForOtherProgram",PerioVoiceTexts.Busy),("Loading",PerioVoiceTexts.Loading) }) {
				using PerioVoiceRig rig=Rig();
				rig.Transcriber!.State=state;
				rig.Start();
				Assert.IsFalse(rig.Session.IsOn);
				Assert.AreEqual(text,rig.Session.EndText);
				Assert.IsTrue(PerioVoiceTexts.IsTranscriberProblem(text));
				Assert.IsFalse(rig.Recorder.IsRecording,"The microphone was not opened.");
			}
			using(PerioVoiceRig rig=Rig()) {
				rig.ProblemMicrophone="The microphone is not connected.";
				rig.Start();
				Assert.AreEqual("The microphone is not connected.",rig.Session.EndText);
				Assert.AreEqual(1,rig.CountEnded);
				Assert.AreEqual(0,rig.CountOpened);
				rig.ProblemMicrophone="";
				rig.Start().Do("323");//and works once it is
				AreSame("1F 3-2-3",rig);
			}
		}

		[TestMethod]
		public void Start_StoppedWhileTheMicrophoneOpens_NeverListens() {
			using PerioVoiceRig rig=Rig();
			rig.Session.Start("");
			rig.Session.Stop();
			Assert.IsFalse(rig.Session.IsOn);
			rig.Pump(() => rig.Recorder.IsDisposed);
			Assert.IsFalse(rig.Session.IsOn);
			Assert.AreEqual(0,rig.CountOpened);
		}
		#endregion Start

		#region Answers that come late
		[TestMethod]
		public void AnAnswerAfterAClick_IsNotEntered_AndTheClickStands() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Hold();
			rig.Speak("5 5 5");
			rig.BeQuiet();
			rig.Click(14,PerioSurf.MB);
			rig.Answer();
			rig.Settle();
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual("Not entered: said before the position was changed.",rig.Session.NoticeText);
			Assert.AreEqual("14 MB Probing",rig.Position);
			rig.Do("4 3 4");
			AreSame("1F 3-2-3; 14F 4-3-4",rig);
		}

		[TestMethod]
		public void APhraseGoingOnAcrossAClick_IsNotEntered_AndThePositionIsAskedFor() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Speak("okay");
			rig.Click(14,PerioSurf.MB);
			rig.Speak("3 2 3");//in the same breath
			rig.BeQuiet();
			rig.Settle();
			AreSame("",rig);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust,"Without that the next readings would be on tooth 14, one side too early.");
			rig.Say("4 3 4");
			AreSame("",rig);
			rig.Do("tooth 14 facial 3 2 3","tooth 15 facial 4 3 4");//"okay" may have been "skip": the next tooth is named, or the skipped teeth confirmed
			AreSame("14F 3-2-3; 15F 4-3-4",rig);
		}

		[TestMethod]
		public void AWordInTheMomentOfAClick_CouldBeForEitherPlace() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Grid.Click(new PerioSite(14,PerioSurf.MB));
			rig.Speak("3 2 3");//the microphone gives its sound a little late: this may have begun before the click
			rig.BeQuiet();
			rig.Settle();
			AreSame("",rig);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
		}

		[TestMethod]
		public void WordsBeforeAndAfterAClick_AreNeverJoined() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Hold();
			rig.Speak("2 2 2");//in flight
			rig.BeQuiet();
			rig.Speak("3 3 3");//waits
			rig.BeQuiet(200);//not ended when the operator clicks
			rig.Click(14,PerioSurf.MB);
			rig.BeQuiet(400);
			rig.Speak("4 3 4");
			rig.BeQuiet();
			rig.Answer();
			rig.Settle();
			AreSame("14F 4-3-4",rig);
			Assert.AreEqual(3,rig.CountAsked);
		}

		[TestMethod]
		public void AnAnswerAfterTheChartWasResized_IsOnItsSite() {
			using PerioVoiceRig rig=Rig();
			rig.Grid.FitToSize=true;
			Size size=rig.Grid.Size;
			try {
				rig.Start();
				rig.Click(30,PerioSurf.DL);
				rig.Hold();
				rig.Speak("tooth 19 lingual 5 4 6 bleeding");
				rig.BeQuiet();
				rig.Grid.Size=new Size(1500,1000);
				rig.Answer();
				rig.Settle();
				AreSame("19L 5-4-6b",rig);
				rig.Click(19,PerioSurf.ML);
				Assert.AreEqual("19 ML Probing",rig.Position,"The mouse finds the same site at the new size.");
			}
			finally {
				rig.Grid.Size=size;
				rig.Grid.FitToSize=false;
			}
		}

		[TestMethod]
		public void Stop_EntersWhatWasSaidBefore_ThenIsOff() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Hold();
			rig.Speak("3 2 3");
			rig.BeQuiet();
			rig.Speak("4 3 4");//the operator presses Stop before the pause that ends it
			rig.Session.Stop();
			Assert.AreEqual(PerioVoiceState.Finishing,rig.Session.State);
			AreSame("",rig);
			rig.Answer();
			rig.Pump(() => !rig.Session.IsOn);
			AreSame("1F 3-2-3; 2F 4-3-4",rig);
			Assert.AreEqual("",rig.Session.EndText);
			rig.Pump(() => rig.Recorder.IsDisposed);
		}

		[TestMethod]
		public void StopNow_DropsWhatIsOnItsWay_SaysSo_AndTheNextStartAsksWhere() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Hold();
			rig.Speak("4 3 4");
			rig.BeQuiet();
			Assert.IsTrue(rig.Session.StopNow());
			rig.Answer();
			rig.Wait(1);
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual(PerioVoiceTexts.LastWordsLost,rig.Session.EndText);
			rig.Start().Say("5 5 5");
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
		}

		[TestMethod]
		public void StartedAgain_AfterAnOrdinaryStop_GoesOnWhereItWas() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323").Session.Stop();
			rig.Pump(() => !rig.Session.IsOn);
			rig.Start().Do("434");
			AreSame("1F 3-2-3; 2F 4-3-4",rig);
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void AnAnswerForTheExamBefore_IsNotEnteredInTheOther(bool isAnnounced) {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Hold();
			rig.Speak("tooth 3 facial 3 2 3");//names everything, and still belongs to the first exam
			rig.BeQuiet();
			rig.Speak("4 3 4");
			rig.BeQuiet();
			GridPath.SelectExam(rig.Grid,1);
			if(isAnnounced) {
				rig.Session.ExamChanged(isNew:false);
			}
			rig.Answer();
			rig.Settle();
			AreSame("",rig);
			Assert.AreEqual(PerioVoiceTexts.OtherExam,rig.Session.NoticeText);
			rig.Say("5 5 5");
			AreSame("",rig);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
			rig.Do("tooth 3 facial 5 4 5");
			AreSame("3F 5-4-5",rig);
		}

		[TestMethod]
		public void AnExamMadeNow_BeginsAtItsFirstTooth() {
			using PerioVoiceRig rig=Rig(1);
			rig.Start().Do("323");
			rig.Hold();
			rig.Speak("4 4 4");
			rig.BeQuiet();
			GridPath.SelectExam(rig.Grid,1);
			rig.Session.ExamChanged(isNew:true);
			rig.BeQuiet();
			rig.Answer();
			rig.Settle();
			rig.Do("5 4 5");
			AreSame("2F 5-4-5",rig);
		}

		[TestMethod]
		public void AnExamThatCannotBeChangedAnyMore_EndsIt() {
			foreach(bool isAnnounced in new[] { true,false }) {
				using PerioVoiceRig rig=Rig();
				rig.Start().Do("323");
				rig.Hold();
				rig.Speak("4 3 4");
				rig.BeQuiet();
				GridPath.SelectExam(rig.Grid,1,canEdit:false);
				if(isAnnounced) {
					rig.Session.ExamChanged(isNew:false);
				}
				rig.Answer();
				rig.Pump(() => !rig.Session.IsOn);
				StringAssert.StartsWith(rig.Session.EndText,PerioVoiceTexts.ExamNowReadOnly);
				AreSame("",rig);
			}
			using(PerioVoiceRig rig=Rig()) {
				rig.Start();
				GridPath.SelectExam(rig.Grid,-1);
				rig.Session.ExamChanged(isNew:false);
				Assert.AreEqual(PerioVoiceTexts.ExamGone,rig.Session.EndText,"The only exam was deleted.");
			}
		}

		[TestMethod]
		public void AnotherAdvanceOrder_WhileAnAnswerIsOnItsWay() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Click(16,PerioSurf.MB);
			rig.Hold();
			rig.Speak("3 2 3");
			rig.BeQuiet();
			rig.Grid.EnumAdvanceSequence_=EnumAdvanceSequence.FacialsFirst;
			rig.Session.OptionChanged();//as the window does for the button (PerioVoiceWindowTests presses it)
			rig.BeQuiet(200);
			rig.Answer();
			rig.Settle();
			AreSame("",rig);
			rig.Say("3 2 3");
			AreSame("",rig);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust,"Another order is no position.");
			rig.Do("tooth 16 facial 3 2 3","4 3 4");
			AreSame("16F 3-2-3; 17F 4-3-4",rig);//after 16 facial it is 17 facial now, not 16 lingual
			Assert.IsTrue(rig.Position.StartsWith("18 ",StringComparison.Ordinal),rig.Position);
		}
		#endregion Answers that come late

		#region Teeth
		[TestMethod]
		public void InternationalNumbers_AreThePractices() {
			using PerioVoiceRig rig=new PerioVoiceRig(_drivenGrid!,numbering:ToothNumberingNomenclature.FDI);
			rig.Start().Do("tooth one four facial 3 2 3","tooth 36 lingual 4 3 4");
			AreSame("5F 3-2-3; 19L 4-3-4",rig);//14 and 36 are the fifth and the nineteenth tooth of the chart
			Assert.AreEqual("35 Lingual",PerioVoiceView.Create(rig.Session,"Ging Marg",false,"","").Large);
		}

		[TestMethod]
		public void AMissingToothIsPassedOver_AnImplantIsNot() {
			//Teeth 2 and 3 are missing; the practice treats the implant at 3 as a tooth, so the chart does not skip it.
			using PerioVoiceRig rig=Rig(2);
			rig.Start().Do("323","434","skip","545");
			AreSame("1F 3-2-3; 3F 4-3-4; 5F 5-4-5",rig);
			Assert.IsTrue(rig.Chart.IsSkipped(4));
			rig.Say("tooth 2 facial 3 2 3");
			AreSame("1F 3-2-3; 3F 4-3-4; 5F 5-4-5",rig);
			Assert.AreEqual("Not entered: that tooth is marked skipped.",rig.Session.NoticeText);
		}

		[TestMethod]
		public void Undo_TakesOutThePhraseAsAWhole_AndTheSkip() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323","434 bleeding","undo");
			AreSame("1F 3-2-3",rig);
			rig.Do("skip","undo","545");
			AreSame("1F 3-2-3; 2F 5-4-5",rig);
			Assert.IsFalse(rig.Chart.IsSkipped(2));
		}
		#endregion Teeth

		#region The chart and the reader
		[TestMethod]
		public void AChartThatDoesNotShowWhatWasHeard_EndsIt() {
			ChartOver? chartOver=null;
			foreach(string what in new[] { "elsewhere","nothing","refused","selection" }) {
				using PerioVoiceRig rig=new PerioVoiceRig(_drivenGrid!,funcChart:x => chartOver=new ChartOver(x));
				rig.Start().Do("323");
				if(what=="selection") {
					chartOver!.FuncSelect=x => rig.Chart.Select(new PerioSite(20,PerioSurf.B));
				}
				else {
					chartOver!.FuncDo=x => what=="elsewhere" ? rig.Chart.Do(Reading(x.Site.Tooth+1,PerioSurf.B,x.Value)) : what!="refused";
				}
				rig.Say("tooth 5 facial 434");
				Assert.IsFalse(rig.Session.IsOn,what);
				Assert.AreEqual(PerioVoiceTexts.Disagree,rig.Session.EndText);
				Assert.IsFalse(rig.Session.IsLastEntered);
				Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
			}
		}

		[TestMethod]
		public void AChartThatFails_EndsIt_AndNothingSaidIsLogged() {
			ChartOver? chartOver=null;
			using PerioVoiceRig rig=new PerioVoiceRig(_drivenGrid!,funcChart:x => chartOver=new ChartOver(x));
			rig.Start();
			chartOver!.FuncDo=x => throw new InvalidOperationException("tooth fifteen facial");
			rig.Say("tooth 15 facial 7 7 7");
			Assert.AreEqual(PerioVoiceTexts.Failed,rig.Session.EndText);
			Assert.AreEqual("Voice charting failed: InvalidOperationException",string.Join("|",rig.ListLog));
		}

		///<summary>The database refuses, for one: behind a button pressed now, one that waited for the words before it, and one that the end of the charting does.</summary>
		[TestMethod]
		[DataRow("now")]
		[DataRow("waited")]
		[DataRow("timer")]
		[DataRow("end")]
		public void AChartThatFailsBehindAButton_EndsIt_AndNothingIsThrown(string when) {
			ChartOver? chartOver=null;
			using PerioVoiceRig rig=new PerioVoiceRig(_drivenGrid!,funcChart:x => chartOver=new ChartOver(x));
			rig.Start().Do("323","skip");
			Func<PerioAction,bool> funcDo=x => x.Kind==PerioActionKind.Skip ? throw new InvalidOperationException("tooth two") : rig.Chart.Do(x);
			switch(when) {
				case "now":
					chartOver!.FuncDo=funcDo;
					rig.Session.Press(PerioVoiceButton.Undo,isOnScreen:true);
					break;
				case "waited":
					rig.Hold();
					rig.Speak("repeat");
					rig.BeQuiet();
					rig.Session.Press(PerioVoiceButton.Undo,isOnScreen:false);
					chartOver!.FuncDo=funcDo;
					rig.Answer();
					rig.Pump(() => !rig.Session.IsOn);
					break;
				case "timer":
					rig.Speak("okay",40);//too short for a phrase: the button waits for it, and the timer finds that nothing came
					rig.Session.Press(PerioVoiceButton.Undo,isOnScreen:false);
					Assert.IsTrue(rig.Session.IsButtonWaiting);
					chartOver!.FuncDo=funcDo;
					rig.BeQuiet();
					rig.Wait(0.1);
					break;
				case "end":
					rig.Speak("okay",40);
					rig.Session.Press(PerioVoiceButton.Undo,isOnScreen:false);
					Assert.IsTrue(rig.Session.IsButtonWaiting);
					chartOver!.FuncDo=funcDo;
					rig.Session.Stop();
					rig.Pump(() => !rig.Session.IsOn);
					break;
			}
			Assert.IsFalse(rig.Session.IsOn);
			StringAssert.StartsWith(rig.Session.EndText,PerioVoiceTexts.Failed);
			Assert.AreEqual(1,rig.CountEnded);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
			Assert.AreEqual("Voice charting failed: InvalidOperationException",string.Join("|",rig.ListLog));
		}

		///<summary>What the chart shows of the skipped teeth is what was saved.</summary>
		[TestMethod]
		public void ASkipThatIsNotSaved_IsNotShown() {
			using PerioVoiceRig rig=Rig(1);
			rig.Start().Do("323");
			rig.Chart.FuncSaveSkipped=(x,y,z) => throw new InvalidOperationException();
			rig.Say("skip");
			Assert.AreEqual(PerioVoiceTexts.Failed,rig.Session.EndText);
			Assert.IsTrue(rig.Chart.IsSkipped(1));
			Assert.IsFalse(rig.Chart.IsSkipped(3));
		}

		[TestMethod]
		public void ASelectionThatMovedUnannounced_TakesNoReadings() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Chart.Select(new PerioSite(10,PerioSurf.B));//by code that told nobody
			rig.Say("434");
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual("Not entered: the chart moved meanwhile.",rig.Session.NoticeText);
		}

		[TestMethod]
		public void AWindowOverTheChart_TakesTheTrustAway() {
			using PerioVoiceRig rig=Rig();
			bool isCovered=false;
			rig.Chart.FuncIsCovered=() => isCovered;
			rig.Start().Do("323");
			isCovered=true;
			rig.Say("434");
			Assert.AreEqual(PerioVoiceTexts.Covered,rig.Session.NoticeText);
			isCovered=false;
			rig.Say("545");
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
		}

		[TestMethod]
		public void GingMargPlus_AndAReversedDirection_AreNotGuessedAt() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Grid.GingMargPlus=true;
			rig.Say("recession 2 2 1");
			Assert.AreEqual(ContrPerio.VoiceChart.TextGingMargPlus,rig.Session.NoticeText);
			AreSame("1F 3-2-3",rig);
			rig.Do("tooth 1 facial recession plus 2 plus 2 plus 1");
			AreSame("1F 3-2-3; GingMargin 1F 102-102-101",rig);
			rig.Grid.GingMargPlus=false;
			rig.Click(5,PerioSurf.DB);
			rig.Grid.SetDirectionManual(EnumCurrentDirection.Right);
			rig.BeQuiet(200);
			rig.Say("4 3 4");
			Assert.AreEqual("Not entered: the tooth is not known.",rig.Session.NoticeText,"The direction is no position.");
			rig.Grid.KeyPressed(new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.Right));
			rig.Grid.KeyPressed(new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.Left));
			Assert.AreEqual("5 DB Probing",rig.Position);
			rig.BeQuiet(200);
			rig.Say("4 3 4");
			Assert.AreEqual(ContrPerio.VoiceChart.TextReversed,rig.Session.NoticeText);
			rig.Do("tooth 5 facial 4 3 4");
			AreSame("1F 3-2-3; 5F 4-3-4; GingMargin 1F 102-102-101",rig);
			Assert.AreEqual(EnumCurrentDirection.Left,rig.Grid.EnumCurrentDirection_);
		}

		///<summary>Once something was read, an option is a moment and drops the position; before that readings begin where the window begins.</summary>
		[TestMethod]
		public void AnOptionChanged_DropsThePosition_ButNotWhereAnExamBegins() {
			using(PerioVoiceRig rig=Rig(1)) {
				rig.Session.OptionChanged();
				rig.Start();
				rig.Do("323");
				rig.Session.OptionChanged();
				rig.BeQuiet(200);
				foreach(string text in new[] { "recession 2 2 1","bleeding","lingual","4 3 4","undo","next tooth" }) {
					rig.Say(text);
					Assert.IsFalse(rig.Session.IsLastEntered,text);
				}
				AreSame("2F 3-2-3",rig);
				rig.Do("tooth 2 facial recession 2 2 1","tooth 3 facial 434");
				AreSame("2F 3-2-3; 3F 4-3-4; GingMargin 2F 2-2-1",rig);
				rig.Session.Stop();
				rig.Pump(() => !rig.Session.IsOn);
				rig.Session.OptionChanged();//while it is off
				rig.Start().Say("recession 1 1 1","555");
				AreSame("2F 3-2-3; 3F 4-3-4; GingMargin 2F 2-2-1",rig);
			}
			using(PerioVoiceRig rig=Rig()) {//said before, across and after the moment
				rig.Start().Do("323");
				rig.Hold();
				rig.Speak("4 3 4");
				rig.BeQuiet();
				rig.Session.OptionChanged();
				rig.BeQuiet(200);
				rig.Speak("tooth 9 facial 5 4 5");
				rig.BeQuiet();
				rig.Answer();
				rig.Settle();
				AreSame("1F 3-2-3; 9F 5-4-5",rig);
				rig.Speak("6 5");
				rig.Session.OptionChanged();
				rig.Speak("6");
				rig.BeQuiet();
				rig.Settle();
				rig.Say("4 4 4");
				AreSame("1F 3-2-3; 9F 5-4-5",rig);
				Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
			}
		}

		///<summary>After a lost phrase only what says where the readings go ends the request for it.</summary>
		[TestMethod]
		public void WhatIsNoPosition_LeavesTheRequestForOne() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323").Say(PerioVoiceRig.Lost);
			void Press(System.Windows.Forms.Keys keys) {
				rig.Grid.KeyPressed(new System.Windows.Forms.KeyEventArgs(keys));
				rig.BeQuiet(200);
			}
			foreach(System.Windows.Forms.Keys keys in new[] { System.Windows.Forms.Keys.Control|System.Windows.Forms.Keys.ControlKey,System.Windows.Forms.Keys.ShiftKey,
				System.Windows.Forms.Keys.Menu,System.Windows.Forms.Keys.F5,System.Windows.Forms.Keys.B })//B marks the last reading, and the cell stays
			{
				Press(keys);
				Assert.AreEqual(PerioTrust.None,rig.Session.Trust,keys.ToString());
			}
			rig.Grid.SetDirectionManual(EnumCurrentDirection.Left);
			rig.Grid.ButtonPressedLetter("p");
			rig.Session.Press(PerioVoiceButton.NextTooth,isOnScreen:true);
			Assert.AreEqual("2 DB Probing",rig.Position);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
			rig.Say("434");
			AreSame("1F 3-2-3bp",rig);
			Press(System.Windows.Forms.Keys.Right);
			Assert.AreEqual(PerioTrust.Known,rig.Session.Trust);
			rig.Say(PerioVoiceRig.Lost);
			rig.Grid.ButtonPressedNumber(6);
			Assert.AreEqual(PerioTrust.Known,rig.Session.Trust);
			rig.Say("what was that");
			rig.Click(9,PerioSurf.MB);
			Assert.AreEqual(PerioTrust.Known,rig.Session.Trust);
			//A flag at the chart's first cell stays there, for there is none before it, and is no position either
			rig.Click(1,PerioSurf.DB);
			Press(System.Windows.Forms.Keys.Delete);
			rig.Say("what was that");
			rig.Grid.ButtonPressedLetter("s");
			Assert.AreEqual("1 DB Probing",rig.Position);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
			//With Triplets a flag makes the chart go on
			rig.Click(5,PerioSurf.DB);
			rig.Grid.ThreeAtATime=true;
			rig.Grid.ButtonPressedLetter("s");
			Assert.AreEqual("6 DB Probing",rig.Position);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
		}

		///<summary>The mark stays at the first place, so what is said next is read from there, and not from the place after it.</summary>
		[TestMethod]
		public void AfterAMarkAtTheFirstPlace_AReadingGoesThere() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Grid.ButtonPressedLetter("s");
			rig.BeQuiet(200);
			Assert.AreEqual("1 DB Probing",rig.Position);
			rig.Do("3 2 4");
			AreSame("1F 3s-2-4",rig);
			Assert.AreEqual("2 DB Probing",rig.Position);
		}

		///<summary>A side typed with the keys, and the chart goes on to the next by itself: "recession" said then is of the tooth just typed, and the cell is on another.</summary>
		[TestMethod]
		public void AfterTypedValues_WhatIsNotAReading_NeedsItsTooth() {
			foreach(string text in new[] { "recession 2 2 1","bleeding","lingual","mobility one","next tooth" }) {
				using PerioVoiceRig rig=Rig();
				rig.Start();
				foreach(int value in new[] { 3,2,3 }) {
					rig.Grid.ButtonPressedNumber(value);
				}
				rig.BeQuiet(200);
				rig.Say(text);
				Assert.IsFalse(rig.Session.IsLastEntered,text);
				AreSame("1F 3-2-3",rig);
				Assert.AreEqual("2 DB Probing",rig.Position,text);
			}
			using(PerioVoiceRig rig=Rig()) {
				rig.Start();
				rig.Grid.KeyPressed(new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.D3));//the keys go through the same buttons
				rig.Grid.ButtonPressedNumber(2);
				rig.BeQuiet(200);
				rig.Do("3","4 3 4");//the side goes on
				AreSame("1F 3-2-3; 2F 4-3-4",rig);
				rig.Grid.ButtonPressedNumber(6);
				rig.BeQuiet(200);
				rig.Say("undo");
				AreSame("1F 3-2-3; 2F 4-3-4; 3F 6-x-x",rig);//what was typed is meant, and not the phrase before it
				rig.Click(3,PerioSurf.DB);
				foreach(int value in new[] { 5,4,5 }) {
					rig.Grid.ButtonPressedNumber(value);
				}
				Assert.AreEqual(PerioTrust.ToothDoubted,rig.Session.Trust,"The undo may have been of a skip: the chart went to the next tooth, and not the operator.");
				rig.Session.SkippedTeethConfirmed();
				rig.Click(3,PerioSurf.DB);
				foreach(int value in new[] { 5,4,5 }) {
					rig.Grid.ButtonPressedNumber(value);
				}
				rig.BeQuiet(200);
				rig.Do("6 5 6");
				AreSame("1F 3-2-3; 2F 4-3-4; 3F 5-4-5; 4F 6-5-6",rig);
			}
		}

		[TestMethod]
		public void AskingTheChart_ChangesNothingAndTellsNobody() {
			using PerioVoiceRig rig=Rig(1,16,17,32);
			int countEvents=0;
			EventHandler eventHandler=(sender,e) => countEvents++;
			Action<bool> actionTyped=x => countEvents++;
			rig.Grid.DirectionChangedLeft+=eventHandler;
			rig.Grid.DirectionChangedRight+=eventHandler;
			rig.Grid.OperatorMoved+=eventHandler;
			rig.Grid.OperatorTyped+=actionTyped;
			rig.Grid.OptionChosen+=eventHandler;
			try {
				EnumCurrentDirection enumCurrentDirection=rig.Grid.EnumCurrentDirection_;
				string position=rig.Position;
				foreach(int tooth in Enumerable.Range(1,32)) {
					foreach(PerioSurf perioSurf in new[] { PerioSurf.MB,PerioSurf.B,PerioSurf.DB,PerioSurf.ML,PerioSurf.L,PerioSurf.DL }) {
						rig.Chart.GetNext(new PerioSite(tooth,perioSurf));
						rig.Chart.GetPrevious(new PerioSite(tooth,perioSurf));
					}
				}
				Assert.AreEqual(position,rig.Position);
				Assert.AreEqual(enumCurrentDirection,rig.Grid.EnumCurrentDirection_);
				Assert.AreEqual(0,countEvents);
			}
			finally {
				rig.Grid.DirectionChangedLeft-=eventHandler;
				rig.Grid.DirectionChangedRight-=eventHandler;
				rig.Grid.OperatorMoved-=eventHandler;
				rig.Grid.OperatorTyped-=actionTyped;
				rig.Grid.OptionChosen-=eventHandler;
			}
		}
		#endregion The chart and the reader

		#region Losses and ends
		[TestMethod]
		public void ALostPhrase_IsTold_AndNothingIsEnteredUntilAToothAndSide() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323").Say(PerioVoiceRig.Lost);
			Assert.AreEqual("Did not catch that.",rig.Session.NoticeText);
			PerioVoiceView view=PerioVoiceView.Create(rig.Session,"Ging Marg",false,"","");
			Assert.IsTrue(view.IsAlarm);
			Assert.AreEqual(PerioVoiceTexts.SayToothAndSide,view.Large);
			rig.Say("434");
			AreSame("1F 3-2-3",rig);
			Assert.IsTrue(rig.Session.IsSkipQuestion);
			rig.Session.SkippedTeethConfirmed();
			Assert.IsFalse(rig.Session.IsSkipQuestion);
			rig.Do("tooth 3 facial 434","545");
			AreSame("1F 3-2-3; 3F 4-3-4; 4F 5-4-5",rig);
		}

		[TestMethod]
		public void ThePromptComeBack_IsNoText() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323").Say("Calculus, bleeding, plaque, suppuration.");
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual("Did not catch that.",rig.Session.NoticeText);
			string prompt=PerioPrompt.Get(ToothNumberingNomenclature.Universal);
			Assert.IsTrue(prompt.Length<=SpeechClient.MaxPhrasePrompt);
			Assert.IsTrue(PerioPrompt.IsEcho("Teeth 1 to 32.",prompt));
			Assert.IsFalse(PerioPrompt.IsEcho("next tooth",prompt),"Short words are the operator's.");
			Assert.IsFalse(PerioPrompt.IsEcho("tooth 14 facial 3 2 3",prompt));
		}

		[TestMethod]
		public void ThreeLost_Offline_AndBusy_EndIt() {
			using(PerioVoiceRig rig=Rig()) {
				rig.Start().Say(PerioVoiceRig.Lost,PerioVoiceRig.Lost,PerioVoiceRig.Lost);
				StringAssert.StartsWith(rig.Session.EndText,PerioVoiceTexts.NotCaught);
			}
			foreach((string said,string text) in new[] { (PerioVoiceRig.Offline,PerioVoiceTexts.Offline),(PerioVoiceRig.Busy,PerioVoiceTexts.Busy) }) {
				using PerioVoiceRig rig=Rig();
				rig.Start().Do("323").Say(said);
				rig.Pump(() => !rig.Session.IsOn);
				Assert.AreEqual(text+" "+PerioVoiceTexts.LastWordsLost,rig.Session.EndText);
				Assert.IsTrue(PerioVoiceTexts.IsTranscriberProblem(rig.Session.EndText));
				rig.Start().Say("434");
				AreSame("1F 3-2-3",rig);
			}
		}

		[TestMethod]
		public void AMicrophoneThatGoesAway_LosesOnlyTheWordsItCut() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Hold();
			rig.Speak("3 2 3");
			rig.BeQuiet();
			rig.Speak("4 3");
			rig.Recorder.Lose();
			rig.Answer();
			rig.Pump(() => rig.CountEnded>0);
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual(PerioVoiceTexts.Disconnected+" "+PerioVoiceTexts.LastWordsLost,rig.Session.EndText);
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust);
		}

		[TestMethod]
		public void Slow_IsSaidWhileAnAnswerIsLate() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Hold();
			rig.Speak("3 2 3");
			rig.BeQuiet();
			Assert.AreEqual(TimeSpan.Zero,rig.Session.Slow);
			rig.Pump(() => rig.CountAsked==1);
			rig.Wait(4);
			Assert.AreEqual("Slow: 4 s behind",PerioVoiceView.Create(rig.Session,"Ging Marg",false,"","").Slow);
			rig.Answer();
			rig.Settle();
			Assert.AreEqual(TimeSpan.Zero,rig.Session.Slow);
			AreSame("1F 3-2-3",rig);
		}

		[TestMethod]
		public void AMicrophoneWithoutSound_IsSaid() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Wait(4);
			Assert.IsFalse(rig.Session.HasNoSound);
			rig.Wait(2);
			Assert.IsTrue(rig.Session.HasNoSound);
			Assert.AreEqual(PerioVoiceTexts.NoSound,PerioVoiceView.Create(rig.Session,"Ging Marg",false,"","").Notice);
		}

		[TestMethod]
		public void AMicrophoneForgotten_ClosesAfterAWhile() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Say("how was your weekend");
			rig.Wait(299);
			Assert.AreEqual(PerioVoiceState.Listening,rig.Session.State);
			rig.Wait(1);
			Assert.AreEqual(PerioVoiceState.Paused,rig.Session.State);
			Assert.IsTrue(rig.Recorder.IsPaused);
			Assert.AreEqual("Paused: nothing was charted for 5 minutes.",rig.Session.NoticeText);
		}

		[TestMethod]
		public void AMicrophoneForgotten_AfterTheMinutesChosen_OrNever() {
			using PerioVoiceRig rig=Rig();
			rig.IdleTime=TimeSpan.FromMinutes(1);
			rig.Start().Do("323");
			rig.IdleTime=TimeSpan.Zero;//read at the start
			rig.Wait(50);
			rig.Do("434");//a reading: the minute begins again
			rig.Wait(50);
			Assert.AreEqual(PerioVoiceState.Listening,rig.Session.State);
			rig.Wait(10);
			Assert.AreEqual(PerioVoiceState.Paused,rig.Session.State);
			Assert.AreEqual("Paused: nothing was charted for 1 minute.",rig.Session.NoticeText);
			rig.Session.Stop();
			rig.Pump(() => !rig.Session.IsOn);
			rig.Start();
			rig.Wait(10*3600);
			Assert.AreEqual(PerioVoiceState.Listening,rig.Session.State);
		}
		#endregion Losses and ends

		#region Buttons and commands
		[TestMethod]
		public void AButton_IsDoneAfterWhatWasSaidBeforeIt() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Hold();
			rig.Speak("5 5 5");
			rig.BeQuiet();
			rig.Session.Press(PerioVoiceButton.Undo,isOnScreen:false);//the wearer means the phrase just said
			Assert.IsTrue(rig.Session.IsButtonWaiting);
			rig.Speak("4 3 4");//and says it again
			rig.BeQuiet();
			rig.Answer();
			rig.Settle();
			AreSame("1F 3-2-3; 2F 4-3-4",rig);
			Assert.IsFalse(rig.Session.IsButtonWaiting);
		}

		[TestMethod]
		public void AButtonWhileSpeaking_WaitsForThatPhrase() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Speak("5 5 5");
			rig.Session.Press(PerioVoiceButton.Undo,isOnScreen:true);
			AreSame("1F 3-2-3",rig);
			rig.BeQuiet();
			rig.Settle();
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual(2,rig.CountAsked);
			rig.Do("4 3 4");
			AreSame("1F 3-2-3; 2F 4-3-4",rig);
		}

		[TestMethod]
		public void AButtonThatWaited_IsDroppedByAClick() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323");
			rig.Hold();
			rig.Speak("5 5 5");
			rig.BeQuiet();
			rig.Session.Press(PerioVoiceButton.Undo,isOnScreen:false);
			rig.Click(9,PerioSurf.MB);
			Assert.IsFalse(rig.Session.IsButtonWaiting);
			Assert.AreEqual(PerioVoiceTexts.ButtonDropped,rig.Session.NoticeText);
			rig.Answer();
			rig.Settle();
			AreSame("1F 3-2-3",rig);
			rig.Do("4 3 4");
			AreSame("1F 3-2-3; 9F 4-3-4",rig);
		}

		[TestMethod]
		public void NextTooth_OnTheScreen_GoesOnFromWhatIsSeen_OnTheMicrophoneAsTheWord() {
			using PerioVoiceRig rig=Rig(3);
			rig.Start().Do("323");
			rig.Session.Press(PerioVoiceButton.NextTooth,isOnScreen:true);
			rig.BeQuiet(200);
			Assert.AreEqual("4 DB Probing",rig.Position,"From tooth 2, past the missing 3");
			rig.Do("434");
			rig.Session.Press(PerioVoiceButton.NextTooth,isOnScreen:false);
			Assert.AreEqual("Not entered: which tooth?",rig.Session.NoticeText,"The wearer may not know that the chart has gone on already.");
			rig.Do("tooth 4 facial");
			rig.Session.Press(PerioVoiceButton.Back,isOnScreen:true);
			Assert.AreEqual("2 DB Probing",rig.Position);
			AreSame("1F 3-2-3; 4F 4-3-4",rig);
		}

		[TestMethod]
		public void Repeat_ClosesTheMicrophoneWhileItSpeaks() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("3 2 11");
			rig.IsSpeakingHeld=true;
			rig.Say("repeat");
			Assert.AreEqual("three, two, eleven",rig.ListSpoken.Single());
			Assert.AreEqual(PerioVoiceState.Speaking,rig.Session.State);
			Assert.IsTrue(rig.Recorder.IsPaused);
			rig.Speak("3 2 11");//the program's own voice
			rig.ActionSpoken!();
			rig.Wait(0.1);
			Assert.IsTrue(rig.Recorder.IsPaused,"The echo of the last word");
			rig.Wait(0.5);
			Assert.AreEqual(PerioVoiceState.Listening,rig.Session.State);
			Assert.AreEqual(2,rig.CountOpened,"A tone says that it listens again.");
			rig.Do("434");
			AreSame("1F 3-2-11; 2F 4-3-4",rig);
			Assert.AreEqual("plus two",PerioVoiceTexts.GetSpoken(new[] { new PerioReadingAt(new PerioSite(1,PerioSurf.B,PerioSequenceType.GingMargin),102) }));
		}

		[TestMethod]
		public void TheProgramsOwnTone_IsNotAPhrase() {
			using PerioVoiceRig rig=Rig();
			rig.ToneTime=TimeSpan.FromMilliseconds(500);
			rig.Start();
			rig.Speak(PerioVoiceRig.Lost,400);//what the microphone hears of the tone
			rig.BeQuiet(100);
			rig.Do("323");
			AreSame("1F 3-2-3",rig);
			Assert.AreEqual(1,rig.CountAsked);
		}

		[TestMethod]
		public void Pause_EntersWhatWasSaid_AndHearsNothingUntilResume() {
			using PerioVoiceRig rig=Rig();
			rig.Start();
			rig.Speak("3 2 3");
			rig.Session.Pause();
			rig.Wait(0.4);
			rig.Settle();
			AreSame("1F 3-2-3",rig);
			rig.Speak("9 9 9");
			rig.BeQuiet();
			rig.Session.Press(PerioVoiceButton.Undo,isOnScreen:true);//the buttons work meanwhile
			AreSame("",rig);
			rig.Session.Resume();
			rig.Do("4 3 4","5 4 5");
			AreSame("1F 4-3-4; 2F 5-4-5",rig);
		}

		[TestMethod]
		public void StopListening_StartListening_AndStop_BySaying() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("323").Say("stop listening");
			Assert.AreEqual(PerioVoiceState.Paused,rig.Session.State);
			Assert.IsFalse(rig.Recorder.IsPaused,"It listens for \"start listening\"");
			rig.Say("555","start listening").Do("434");
			AreSame("1F 3-2-3; 2F 4-3-4",rig);
			rig.Say("stop listening");
			rig.Session.Resume();
			rig.Do("545").Say("stop");
			Assert.IsFalse(rig.Session.IsOn);
			Assert.AreEqual("",rig.Session.EndText);
			AreSame("1F 3-2-3; 2F 4-3-4; 3F 5-4-5",rig);
		}

		[TestMethod]
		public void Triplets_AndExams_AreAskedOfTheWindow() {
			using PerioVoiceRig rig=Rig();
			List<string> listAsked=new List<string>();
			rig.Chart.ActionSetTriplets=x => listAsked.Add("triplets "+x);
			rig.Chart.ActionCreateExam=x => listAsked.Add("exam "+x);
			rig.Start().Do("triplets","3");
			AreSame("1F 3-3-3",rig);
			rig.Do("uncheck triplets");
			rig.Say("new perio exam","copy previous exam");
			Assert.AreEqual("triplets True|triplets False|exam False|exam True",string.Join("|",listAsked));
			Assert.AreEqual(PerioTrust.None,rig.Session.Trust,"No exam was made, and the reader had let go of the one before.");
		}
		#endregion Buttons and commands

		#region Marks
		[TestMethod]
		public void WhatIsToBeLookedAt_StaysMarkedUntilItIsChangedOrChecked() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("3 2 12");
			Assert.AreEqual("12 at 1 facial: is that right?",PerioVoiceView.Create(rig.Session,"Ging Marg",false,"","").Line!.Text);
			rig.Do("undo");
			Assert.AreEqual(0,rig.Session.Marks.Count,"The readings are gone.");
			rig.Do("tooth 5 facial","2 1 4");
			PerioVoiceMark perioVoiceMark=rig.Session.Marks.Single();
			Assert.AreEqual(PerioVoiceMarkKind.MaybeTooth,perioVoiceMark.Kind);
			Assert.AreEqual("Tooth 14? Heard as 2 1 4 at 5 facial.",PerioVoiceView.Create(rig.Session,"Ging Marg",false,"","").Line!.Text);
			rig.Session.MarksChecked();
			Assert.AreEqual(0,rig.Session.Marks.Count);
			rig.Do("tooth 7 facial 3 3").Say("tooth 9 facial 3 2 3");
			Assert.AreEqual("Check 7 facial: a number may have been missed.",PerioVoiceView.Create(rig.Session,"Ging Marg",false,"","").Line!.Text);
			rig.Click(7,PerioSurf.DB);
			rig.Grid.ButtonPressedNumber(4);
			Assert.AreEqual(0,rig.Session.Marks.Count,"The operator corrected it.");
		}

		[TestMethod]
		public void PastTheEndOfASide_IsNotEntered_AndSaysHowMany() {
			using PerioVoiceRig rig=Rig();
			rig.Start().Do("3 2").Say("3 2 3");
			AreSame("1F 3-2-x",rig);
			Assert.AreEqual("Heard 3 2 3: only one place is left on this side.",rig.Session.NoticeText);
			Assert.AreEqual(1,rig.Session.Marks.Count);
			rig.Say("tooth 2 facial 3 24 3");
			AreSame("1F 3-2-x",rig);
		}
		#endregion Marks

		private static PerioAction Reading(int tooth,PerioSurf perioSurf,int value) {
			PerioReader perioReader=new PerioReader(ToothNumberingNomenclature.Universal);
			Mouth mouth=new Mouth { Current=new PerioSite(tooth,perioSurf) };
			perioReader.PositionSet(0);
			return perioReader.Read(value.ToString(),mouth).Actions.First(x => x.Kind==PerioActionKind.Reading);
		}
	}
}
