// SCRIBE-2b (docs/specs/scribe-structured-entry.md, sections 1, 3 and 4): the exam by voice in the main window's host, against the tests' fake API: one recorder at a
// time with a note and with perio, the worn microphone's Observations, Undo, Back and Pause, Dictate the Exam as a job of its own kind whose text goes into the Chart's
// list and nowhere else, and a log off. The Chart is a stand-in with a list of its own; the real one is tested in tests/FB2Tests. No microphone. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using Tone=OpenPmsDentalBusiness.Api.Speech.DictationTone;

namespace OpenPmsApi.Tests {
	///<summary>The Chart's tab with its list, of a practice with one crown code.</summary>
	public sealed class FakeObservationPlace:IObservationPlace {
		private readonly DictationHostRig _rig;
		public DictatedExam Exam { get; private set; }
		public string Problem { get; set; }="";
		public string NoticeShown { get; private set; }="";
		public List<(long ProvNum,DictationSpeaker Speaker)> ListStarts { get; }=new List<(long,DictationSpeaker)>();
		public List<long> ListProvNumsRead { get; }=new List<long>();

		public FakeObservationPlace(DictationHostRig dictationHostRig) {
			_rig=dictationHostRig;
			Exam=MakeExam(PatNum);
			Session=dictationHostRig.Host.CreateObservationSession(ToothNumberingNomenclature.Universal);
			dictationHostRig.Host.SetObservationPlace(this);
			dictationHostRig.Desk.ObservationsOpened=this;
		}

		private static DictatedExam MakeExam(long patNum) {
			PracticeCodes practiceCodes=new PracticeCodes();
			practiceCodes.ListProcedureCodes.Add(new ProcedureCode { CodeNum=201,ProcCode="Z201",TreatArea=TreatmentArea.Tooth });
			ConditionCodes conditionCodes=new ConditionCodes(practiceCodes,new WorkCodeChoices(new[] { new WorkCodeChoice("Crown","Z201") }));
			return new DictatedExam(new ObservationItems(patNum,conditionCodes,new ChartFacts(null,null,x => false,40)),ToothNumberingNomenclature.Universal);
		}

		public string List => string.Join(" ",Exam.ListLines.Where(x => x.IsEntry).Select(x => x.PlaceText));

		#region IObservationPlace
		public long PatNum { get; set; }=DictationRig.PatNum;
		public ObservationSession Session { get; }
		public string GetStartProblem(long provNum) => Problem;

		public string PrepareStart(long patNum,long provNum,DictationSpeaker dictationSpeaker) {
			Assert.AreEqual(PatNum,patNum);
			ListStarts.Add((provNum,dictationSpeaker));
			Session.SetExam(Exam);
			return Problem;
		}

		public void ReadTranscript(string text,long jobNum,long provNum,DateTime dateDictated) {
			ListProvNumsRead.Add(provNum);
			DateDictated=dateDictated;
			Exam.ReadTranscript(text,jobNum,dateDictated,_rig.Host.IsOnChart(jobNum));
		}

		public DateTime? DateDictated { get; private set; }

		public string TakeNotAdded() {
			string text=Exam.ListLines.Count==0 ? "" : ObservationTexts.GetNotAdded("Jane Sample",Exam.ListLines);
			Exam=MakeExam(PatNum);
			return text;
		}

		public void Notice(string text) => NoticeShown=text;
		public bool IsShown { get; set; }=true;
		///<summary>SCRIBE-6: the lines of orders.</summary>
		public DictatedOrders Orders { get; }=new DictatedOrders(DictationRig.PatNum,ToothNumberingNomenclature.Universal,x => { });

		public string AddDraft(DictationListResult dictationListResult,long provNum) {
			ListProvNumsRead.Add(provNum);
			DateDictated=dictationListResult.DateDictated;
			bool isOnChart=_rig.Host.IsOnChart(dictationListResult.JobNum);
			bool isAdded=dictationListResult.Treatment!=null ? Exam.AddTreatment(dictationListResult,isAddedBefore:isOnChart)
				: Orders.AddDraft(dictationListResult,System.Globalization.CultureInfo.InvariantCulture,isOnChart);
			return isAdded ? "" : DictationListKinds.InListAlready;
		}
		#endregion IObservationPlace

		///<summary>Says it, and waits until it is answered.</summary>
		public void Say(string text) {
			_rig.Rig.Fake.PhraseText=text;
			_rig.LiveRecorder!.Speak();
			WaitFor(() => !Session.HasUnanswered());
		}

		public void WaitFor(Func<bool> func) {
			Assert.IsTrue(SpinWait.SpinUntil(() => {
				_rig.Pump();
				return func();
			},TimeSpan.FromSeconds(10)));
		}
	}

	[TestClass]
	public class ObservationHostTests {
		private static FakeObservationPlace Start(DictationHostRig rig,bool isWorn=true) {
			if(isWorn) {
				rig.WearDevices();
			}
			rig.Host.Start();
			return new FakeObservationPlace(rig);
		}

		///<summary>The first words after a start are in the time of the tone, which is let go by.</summary>
		private static void PassTone(DictationHostRig rig) {
			rig.LiveRecorder!.Speak();
		}

		[TestMethod]
		public void TheWornButton_OpensTheChart_Charts_AndEnds() {
			using DictationHostRig rig=new DictationHostRig();
			FakeObservationPlace place=Start(rig);
			rig.Press(DictationHostRig.ButtonObservations);
			Assert.AreEqual("observations "+DictationRig.PatNum,rig.Desk.ListOpened.Single());
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			Assert.AreEqual("{worn}",rig.LiveRecorder!.DeviceId);
			Assert.AreEqual((3L,DictationSpeaker.Pressed),place.ListStarts.Single());
			CollectionAssert.AreEqual(new[] { Tone.Started },rig.ListTones);
			PassTone(rig);
			place.Say("crown on fourteen");
			place.Say("crown on fifteen");
			Assert.AreEqual("14 15",place.List);
			rig.Press(DictationHostRig.ButtonUndo);
			place.WaitFor(() => place.List=="14");
			rig.Press(DictationHostRig.ButtonPause);
			Assert.AreEqual(PerioVoiceState.Paused,place.Session.State);
			rig.Press(DictationHostRig.ButtonPause);
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			rig.Press(DictationHostRig.ButtonObservations);
			place.WaitFor(() => !place.Session.IsOn);
			CollectionAssert.AreEqual(new[] { Tone.Started,Tone.Ended },rig.ListTones);
			Assert.IsFalse(rig.Host.IsObserving);
			Assert.AreEqual("14",place.List,"The list stays to be checked.");
			Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length+rig.Rig.GetShareFiles().Length,"Nothing said is on a disk.");
			Assert.IsFalse(rig.Rig.ListLog.Any(x => x.Contains("fourteen")),"Nor in the log.");
		}

		[TestMethod]
		public void WhoSpeaks_IsKnownOrGuessed() {
			using DictationHostRig rig=new DictationHostRig();
			FakeObservationPlace place=Start(rig,isWorn:false);
			Assert.AreEqual("",rig.Host.StartObservations(0));
			Assert.AreEqual((4L,DictationSpeaker.Guessed),place.ListStarts.Single(),"A desk microphone: the appointment's provider.");
		}

		[TestMethod]
		public void ThatCannotStart_SaysWhyInTheTab_WithTheThirdTone() {
			using DictationHostRig rig=new DictationHostRig();
			FakeObservationPlace place=Start(rig);
			place.Problem=ObservationTexts.OtherProvider;
			rig.Press(DictationHostRig.ButtonObservations);
			Assert.AreEqual(ObservationTexts.OtherProvider,place.NoticeShown);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			Assert.IsFalse(rig.Host.IsObserving);
			place.Problem="";
			place.PatNum=99;
			rig.Press(DictationHostRig.ButtonObservations);
			Assert.IsFalse(place.Session.IsOn,"The Chart shows another patient: nothing is charted there.");
			Assert.AreEqual(DictationHost.TextObservationsNotOpened,rig.Desk.Window.Flow.StatusText);
		}

		[TestMethod]
		public void NotePerioAndObservations_EachEndsTheOther() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			FakeObservationPlace place=Start(rig);
			FakePerioPlace perioPlace=new FakePerioPlace();
			perioPlace.Open(rig.Host);
			rig.Desk.PerioOpened=perioPlace;
			rig.Press(DictationHostRig.ButtonNote);
			rig.Press(DictationHostRig.ButtonObservations);
			Assert.AreNotEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State,"The note is sent.");
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			PassTone(rig);
			place.Say("crown on fourteen");
			rig.Press(DictationHostRig.ButtonPerio);
			place.WaitFor(() => !place.Session.IsOn && perioPlace.Session.State==PerioVoiceState.Listening);
			rig.Press(DictationHostRig.ButtonObservations);
			place.WaitFor(() => !perioPlace.Session.IsOn && place.Session.State==PerioVoiceState.Listening);
			rig.Press(DictationHostRig.ButtonNote);
			place.WaitFor(() => !place.Session.IsOn);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			Assert.AreEqual("14",place.List);
			int countRecorders=rig.Rig.ListRecorders.Count;
			Assert.AreEqual(DictationTexts.FinishFirst,rig.Host.StartObservations(0),"One recorder at a time, on the screen too.");
			rig.Host.DictateExam(DictationRig.PatNum,null);
			Assert.AreEqual(countRecorders,rig.Rig.ListRecorders.Count);
		}

		[TestMethod]
		public void DictateTheExam_IsAJobOfItsOwnKind_AndItsTextGoesIntoTheListOnly() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Records.OpenAs=DictationOpenAs.ExamList;
			FakeObservationPlace place=Start(rig,isWorn:false);
			rig.Host.DictateExam(DictationRig.PatNum,null);
			FakeDictationWindow window=rig.Desk.Window;
			Assert.IsTrue(window.Options.IsForExam);
			Assert.AreEqual(DictationFlowState.Recording,window.Flow.State);
			Assert.AreEqual(DictationTexts.FinishFirst,rig.Host.StartObservations(0));
			window.Flow.StopAndSend();
			SpeechJob speechJob=rig.Rig.Fake.ListJobs.Single();
			Assert.AreEqual("Conditions",speechJob.Kind);
			long jobNum=rig.Transcribe("Crown on fourteen. Crown on fifteen.");
			place.Problem=ObservationTexts.OtherPatient;
			Assert.AreEqual(ObservationTexts.OtherPatient,window.Options.FuncAddToNote("Crown on fourteen. Crown on fifteen."),"It stays in its window.");
			Assert.AreEqual("",place.List);
			place.Problem="";
			place.PatNum=99;
			Assert.AreEqual(DictationHost.TextObservationsNotOpened,window.Options.FuncAddToNote("Crown on fourteen. Crown on fifteen."));
			Assert.AreEqual("",place.List,"Never into another patient's list.");
			place.PatNum=DictationRig.PatNum;
			Assert.AreEqual("",window.Options.FuncAddToNote("Crown on fourteen. Crown on fifteen."));
			Assert.AreEqual("14 15",place.List);
			Assert.AreEqual(4L,place.ListProvNumsRead.Single());
			Assert.AreEqual("Ready",rig.Rig.Fake.Get(jobNum).State,"It stays until its lines are dealt with: they are in memory only.");
			Assert.AreEqual(0,rig.Desk.ListOpened.Count(x => x.StartsWith("note ",StringComparison.Ordinal)));
			rig.Host.ExamsDone(place.Exam.ListJobNums);
			Assert.AreEqual("Accepted",rig.Rig.Fake.Get(jobNum).State);
		}

		[TestMethod]
		public void LogOff_KeepsNothingOnDisk_AndTellsTheSameUserOnly() {
			using DictationHostRig rig=new DictationHostRig();
			FakeObservationPlace place=Start(rig);
			long userNum=rig.UserNum;
			rig.Press(DictationHostRig.ButtonObservations);
			PassTone(rig);
			place.Say("crown on fourteen");
			rig.EndSignIn(8);
			Assert.IsFalse(place.Session.IsOn);
			Assert.AreEqual("",place.List);
			Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length+rig.Rig.GetShareFiles().Length);
			rig.Host.Start();
			Assert.AreEqual(0,rig.Desk.ListMessages.Count,"Another user is not told of it.");
			rig.EndSignIn(userNum);
			rig.Host.Start();
			StringAssert.Contains(rig.Desk.ListMessages.Single(),"14");
			StringAssert.Contains(rig.Desk.ListMessages.Single(),"Nothing of it was saved");
			rig.EndSignIn(userNum);
			rig.Host.Start();
			Assert.AreEqual(1,rig.Desk.ListMessages.Count,"Once.");
		}

		[TestMethod]
		public void AnOlderApi_SaysSo() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder(),hasPhrases:false);
			FakeObservationPlace place=Start(rig);
			Assert.IsFalse(rig.Host.HasLivePhrases);
			Assert.AreEqual(DictationHost.TextPerioNotServed,rig.Host.StartObservations(0));
			rig.Host.DictateExam(DictationRig.PatNum,null);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State,"A recording it can take.");
		}
	}
}
