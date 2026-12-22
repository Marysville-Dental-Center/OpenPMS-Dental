// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): what dictation's host does for recorded visits, without a
// window: whether Record Visit is there, one visit at a time, its bars and what their buttons do, the patient the program shows, the microphone's other
// uses, a window without its bar and a locked computer, log off, exit and what they leave, the review into the visit's group note, and Medical's answer.
// Fakes for the windows, the bars, the note and the hardware; the rig's API, disk and clock. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	public sealed class FakeVisitBars:IVisitBars {
		public event Action<VisitBarButton>? Pressed;
		public event Action? Opened;
		public VisitIndicator Indicator { get; private set; }=VisitIndicator.None;
		public List<VisitBarButton> ListButtons { get; private set; }=new List<VisitBarButton>();
		public string Problem { get; set; }="";
		public int CountShown { get; private set; }

		public void Show(VisitIndicator visitIndicator,IReadOnlyList<VisitBarButton> listButtons) {
			CountShown+=visitIndicator.IsShown ? 1 : 0;
			Indicator=visitIndicator;
			ListButtons=listButtons.ToList();
		}

		public string Look() {
			return Problem;
		}

		public void Press(VisitBarButton visitBarButton) {
			Assert.IsTrue(ListButtons.Contains(visitBarButton),visitBarButton+" is not on the bar: "+string.Join(", ",ListButtons));
			Pressed?.Invoke(visitBarButton);
		}

		public void Click() {
			Opened?.Invoke();
		}

		public void Dispose() {
		}
	}

	public sealed class FakeVisitWindow:IVisitWindow {
		public VisitWindowOptions Options { get; }
		public event Action? Ended;
		public bool IsClosed { get; private set; }
		public int CountForward { get; private set; }

		public FakeVisitWindow(VisitWindowOptions visitWindowOptions) {
			Options=visitWindowOptions;
			Options.Flow.Changed+=() => {//as the window: with nothing to tell it goes
				if(Options.Flow.State==VisitFlowState.Closed && (Options.Flow.End==VisitFlowEnd.NotStarted || Options.Flow.End==VisitFlowEnd.ThrownAway)) {
					CloseNow();
				}
			};
		}

		public void BringForward() {
			CountForward++;
		}

		public void CloseNow() {
			if(!IsClosed) {
				IsClosed=true;
				Ended?.Invoke();
			}
		}
	}

	public sealed class FakeVisitReview:IVisitReviewWindow {
		public VisitReviewWindowOptions Options { get; }
		public event Action? Ended;
		public VisitNoteReview? Review { get; private set; }
		public bool IsClosed { get; private set; }
		public int CountForward { get; private set; }

		public FakeVisitReview(VisitReviewWindowOptions visitReviewWindowOptions) {
			Options=visitReviewWindowOptions;
			Options.Flow.Changed+=() => {
				if(Options.Flow.State==DictationFlowState.Ready && Review==null) {
					Review=Options.FuncMakeReview(Options.Flow.Job!);
					Review.Ask();
				}
				if(Options.Flow.State==DictationFlowState.Closed) {
					CloseNow();
				}
			};
		}

		public void BringForward() {
			CountForward++;
		}

		public void CloseNow() {
			if(!IsClosed) {
				IsClosed=true;
				Ended?.Invoke();
			}
		}
	}

	public sealed class FakeVisitDesk:IVisitDesk {
		public FakeVisitBars FakeBars { get; }=new FakeVisitBars();
		public List<FakeVisitWindow> ListWindows { get; }=new List<FakeVisitWindow>();
		public List<FakeVisitReview> ListReviews { get; }=new List<FakeVisitReview>();
		public bool IsTicking { get; private set; }

		public IVisitBars Bars {
			get {
				return FakeBars;
			}
		}

		public FakeVisitWindow Window {
			get {
				return ListWindows.Last();
			}
		}

		public IVisitWindow OpenVisit(VisitWindowOptions visitWindowOptions) {
			Assert.IsTrue(ListWindows.All(x => x.IsClosed),"One Record Visit window at a time.");
			ListWindows.Add(new FakeVisitWindow(visitWindowOptions));
			return Window;
		}

		public IVisitReviewWindow OpenReview(VisitReviewWindowOptions visitReviewWindowOptions) {
			Assert.IsTrue(ListReviews.All(x => x.IsClosed),"One review at a time.");
			ListReviews.Add(new FakeVisitReview(visitReviewWindowOptions));
			return ListReviews.Last();
		}

		public void SetTicking(bool isOn) {
			IsTicking=isOn;
		}
	}

	///<summary>DictationHost with recorded visits, over the dictation host's rig.</summary>
	public sealed class VisitHostRig:IDisposable {
		public const long PatNum=DictationRig.PatNum;
		public const long PatNumOther=13;
		public const long AptNum=VisitRig.AptNum;
		public DictationHostRig HostRig { get; }=new DictationHostRig();
		public FakeVisitDesk Visits { get; }=new FakeVisitDesk();
		public Dictionary<long,VisitAppointment> DictAppointments { get; }=new Dictionary<long,VisitAppointment>();
		public VisitSettings Settings { get; set; }=VisitRig.MakeSettings();
		public VisitNotePlace NotePlace { get; set; }=new VisitNotePlace(DictationNoteChoice.Of(DictationHostRig.GroupNote()));
		///<summary>The program's own over a database, instead of NotePlace.</summary>
		public Func<long,long,DateTime,VisitNotePlace>? FuncGetNote { get; set; }
		///<summary>The object two copies of the program on a computer share: this rig's own.</summary>
		public string NameComputer { get; }=@"Local\OpmsTest"+Guid.NewGuid().ToString("N");
		///<summary>The day the host asked a note for, last.</summary>
		public DateTime DateNoteAsked { get; private set; }
		public Action? ActionConsentRecorded { get; private set; }
		private readonly string _folder;

		public VisitHostRig(bool isAgreed=true,bool isOn=true) {
			_folder=Path.Combine(Rig.FolderTemp,"visits");
			foreach((long aptNum,long patNum) in new[] { (AptNum,PatNum),(AptNum+1,PatNumOther) }) {
				DictAppointments[aptNum]=new VisitAppointment(aptNum,patNum,VisitRig.TypeNum,Rig.Clock.GetLocalNow().Date.AddHours(9),ApptStatus.Scheduled);
				Rig.Fake.DictAppointments[aptNum]=(VisitRig.TypeNum,patNum);
			}
			Rig.Fake.ConsentVersion=VisitRig.ConsentVersion;
			Rig.Fake.HashSetAmbientTypes.Add(VisitRig.TypeNum);
			if(isAgreed) {
				Rig.Fake.AddConsent(PatNum,true,VisitRig.ConsentVersion);
				Rig.Fake.AddConsent(PatNumOther,true,VisitRig.ConsentVersion);
			}
			HostRig.Setup=SpeechSetup.ForTests(Rig.MakeFolder(),areDraftsOn:true,visitSettings:isOn ? Settings : VisitSettings.Off);
			Host.AddVisits(Visits,new VisitParts(() => MakeOutbox(HostRig.UserNum),Rig.MakeRecorder,x => {
				Assert.IsTrue(Rig.IsInBackground,"The settings are read off the UI thread.");
				return Settings;
			},x => {
				Assert.IsTrue(Rig.IsInBackground,"The appointment is read off the UI thread.");
				return DictAppointments.GetValueOrDefault(x);
			})
			{
				FuncGetWhere=x => "Consultation, 12/21/2026 9:00 AM",FuncGetNote=(x,y,z) => {
					DateNoteAsked=z;
					return FuncGetNote==null ? NotePlace : FuncGetNote(x,y,z);
				},FuncUserName=x => x==DictationRig.UserNum ? "Jane" : "Alex",
				FuncBytesFree=() => 100L<<30,Computer=new VisitComputer(NameComputer),
				FuncSubscribeConsents=x => {
					ActionConsentRecorded=x;
					return null;
				},
			});
		}

		public DictationRig Rig {
			get {
				return HostRig.Rig;
			}
		}

		public DictationHost Host {
			get {
				return HostRig.Host;
			}
		}

		public FakeVisitBars Bars {
			get {
				return Visits.FakeBars;
			}
		}

		public VisitRecordingFlow Flow {
			get {
				return Visits.Window.Options.Flow;
			}
		}

		public VisitOutbox MakeOutbox(long userNum=DictationRig.UserNum) {
			return new VisitOutbox(_folder,"api.example.com",userNum,Rig.Clock,Rig.ListLog.Add);
		}

		public string[] GetFiles() {
			return !Directory.Exists(_folder) ? Array.Empty<string>() : Directory.GetFiles(_folder).Where(x => Path.GetExtension(x)!=".lock").ToArray();
		}

		///<summary>Signed in; it records, and everyone agreed.</summary>
		public VisitRecordingFlow Record(bool isAnswered=true) {
			Host.Start();
			Host.RecordVisit(PatNum,AptNum,null);
			Assert.AreEqual(VisitFlowState.Announcing,Flow.State,Flow.StatusText);
			if(isAnswered) {
				Flow.AnswerEveryoneAgreed(true);
			}
			return Flow;
		}

		public void Pass(int seconds) {
			for(int i=0;i<seconds;i++) {
				Rig.Clock.Advance(TimeSpan.FromSeconds(1));
				FakeDictationRecorder? fakeDictationRecorder=Rig.ListRecorders.LastOrDefault();
				if(fakeDictationRecorder!=null && fakeDictationRecorder.IsRecording && !fakeDictationRecorder.IsPaused) {
					fakeDictationRecorder.Elapsed+=TimeSpan.FromSeconds(1);
					fakeDictationRecorder.RaiseLevel(0.1f);
				}
				Host.TickVisit();
			}
		}

		///<summary>A visit's job, written out, waiting in Dictations.</summary>
		public SpeechJob AddReadyJob() {
			Rig.Fake.FuncDraft=(x,y) => VisitNoteKit.Example();
			return Rig.Fake.Add(DictationRig.UserNum,"Ready",x => {
				x.Kind=SpeechClient.KindAmbient;
				x.PatNum=PatNum;
				x.AptNum=AptNum;
				x.Transcript=VisitNoteKit.Said;
			});
		}

		public MyDictationRow GetRow(long jobNum) {
			Host.ShowMyDictations();
			return HostRig.Desk.MyDictations!.FuncRows(0).Single(x => x.JobNum==jobNum);
		}

		public FakeVisitReview OpenReview(long jobNum) {
			MyDictationRow myDictationRow=GetRow(jobNum);
			HostRig.Desk.MyDictations!.ActionOpen(myDictationRow);
			return Visits.ListReviews.Last();
		}

		///<summary>Recorded yesterday and not sent; today the same user signs in, sends it from the window that offers it, and it is written out. Its job.
		///</summary>
		public SpeechJob RecordYesterday_SendToday() {
			Rig.Fake.FuncDraft=(x,y) => VisitNoteKit.Example();
			Rig.Clock.Advance(TimeSpan.FromDays(-1));
			DictAppointments[AptNum]=new VisitAppointment(AptNum,PatNum,VisitRig.TypeNum,Rig.Clock.GetLocalNow().Date.AddHours(9),ApptStatus.Scheduled);
			VisitRecordingFlow flow=Record();
			Pass(3);
			HostRig.EndSignIn(DictationRig.UserNum);
			Assert.AreEqual(VisitFlowEnd.KeptHere,flow.End);
			Rig.Clock.Advance(TimeSpan.FromDays(1));
			Host.Start();
			Assert.AreEqual(VisitFlowState.NotSent,Flow.State);
			Flow.Retry();
			Assert.AreEqual(VisitFlowEnd.Sent,Flow.End,Flow.StatusText);
			Rig.Fake.Transcribe(Flow.JobNum,VisitNoteKit.Said);
			return Rig.Fake.Get(Flow.JobNum);
		}

		public void Dispose() {
			HostRig.Dispose();
		}
	}

	[TestClass]
	public class VisitHostTests {
		private static VisitAppointment Appointment(VisitHostRig rig) {
			return rig.DictAppointments[VisitHostRig.AptNum];
		}

		#region Whether it is there
		[TestMethod]
		public void FeatureOff_NothingIsOffered_ReadOrShown() {
			using VisitHostRig rig=new VisitHostRig(isOn:false);
			rig.Host.Start();
			Assert.IsTrue(rig.Host.IsShown,"Dictation is there.");
			Assert.IsFalse(rig.Host.AreVisitsOn);
			Assert.IsFalse(rig.Host.IsVisitOffered(Appointment(rig),VisitHostRig.PatNum));
			rig.Host.ReadVisitConsent(VisitHostRig.PatNum,(x,y) => Assert.Fail("Medical asks for nothing."));
			rig.Host.TickVisit();
			Assert.AreEqual(0,rig.Bars.CountShown);
			Assert.IsFalse(rig.Visits.IsTicking);
			Assert.AreEqual(0,rig.GetFiles().Length);
			using DictationHostRig rigWithout=new DictationHostRig();//a host without visits at all, as in the tests of one window
			rigWithout.Host.Start();
			Assert.IsFalse(rigWithout.Host.AreVisitsOn);
			rigWithout.Host.RecordVisit(1,2,null);
			rigWithout.Host.TickVisit();
			rigWithout.Host.Stop();
		}

		[TestMethod]
		public void Offered_ForTodaysScheduledAppointmentOfATypeChosen() {
			using VisitHostRig rig=new VisitHostRig();
			VisitAppointment visitAppointment=Appointment(rig);
			Assert.IsFalse(rig.Host.IsVisitOffered(visitAppointment,VisitHostRig.PatNum),"Not before the sign-in's answer.");
			rig.Host.Start();
			Assert.IsTrue(rig.Host.IsVisitOffered(visitAppointment,VisitHostRig.PatNum));
			Assert.IsFalse(rig.Host.IsVisitOffered(visitAppointment,VisitHostRig.PatNumOther));
			Assert.IsFalse(rig.Host.IsVisitOffered(null,VisitHostRig.PatNum));
			Assert.IsFalse(rig.Host.IsVisitOffered(new VisitAppointment(77,VisitHostRig.PatNum,9,visitAppointment.AptDateTime,ApptStatus.Scheduled),VisitHostRig.PatNum),"Another type.");
			Assert.IsFalse(rig.Host.IsVisitOffered(new VisitAppointment(77,VisitHostRig.PatNum,VisitRig.TypeNum,visitAppointment.AptDateTime,ApptStatus.Complete),VisitHostRig.PatNum));
			rig.Host.Stop();
			Assert.IsFalse(rig.Host.IsVisitOffered(visitAppointment,VisitHostRig.PatNum));
		}
		#endregion Whether it is there

		#region Recording
		[TestMethod]
		public void Record_BarsWithEachState_UntilItIsSent() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record(isAnswered:false);
			Assert.IsTrue(rig.Visits.IsTicking);
			Assert.AreEqual("Jane Sample",rig.Visits.Window.Options.PatientName);
			Assert.IsTrue(rig.Bars.Indicator.IsShown,"From the first moment, before anyone answered.");
			CollectionAssert.AreEqual(new[] { VisitBarButton.Stop,VisitBarButton.Answer },rig.Bars.ListButtons);
			flow.AnswerEveryoneAgreed(true);
			CollectionAssert.AreEqual(new[] { VisitBarButton.Stop,VisitBarButton.Pause },rig.Bars.ListButtons);
			rig.Pass(3);
			Assert.AreEqual("Recording this visit: Jane Sample, 0:05",rig.Bars.Indicator.Text);
			rig.Bars.Press(VisitBarButton.Pause);
			Assert.IsTrue(rig.Rig.Recorder.IsPaused);
			CollectionAssert.AreEqual(new[] { VisitBarButton.Stop,VisitBarButton.Resume },rig.Bars.ListButtons);
			Assert.IsTrue(rig.Bars.Indicator.IsShown,"Paused, it stays.");
			rig.Bars.Press(VisitBarButton.Resume);
			Assert.IsFalse(rig.Rig.Recorder.IsPaused);
			rig.Bars.Press(VisitBarButton.Stop);
			Assert.IsFalse(rig.Bars.Indicator.IsShown);
			Assert.IsFalse(rig.Visits.IsTicking);
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End,flow.StatusText);
			Assert.AreEqual(1,rig.Rig.Fake.ListJobs.Count(x => x.Kind==SpeechClient.KindAmbient));
			Assert.IsFalse(rig.Visits.Window.IsClosed,"It says what comes next.");
		}

		[TestMethod]
		public void StopOnTheBar_BeforeAnyoneAnswered_DeletesIt() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record(isAnswered:false);
			rig.Bars.Press(VisitBarButton.Stop);
			Assert.AreEqual(VisitFlowEnd.NotAgreed,flow.End);
			Assert.AreEqual(0,rig.GetFiles().Length);
			Assert.AreEqual(0,rig.Rig.GetShareFiles().Length);
			Assert.AreEqual(0,rig.Rig.Fake.ListJobs.Count);
			Assert.IsFalse(rig.Bars.Indicator.IsShown);
		}

		[TestMethod]
		public void WindowClosed_WhileItRecords_TheBarStays_AndOpensItAgain() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Visits.Window.CloseNow();
			rig.Pass(2);
			Assert.AreEqual(VisitFlowState.Recording,flow.State);
			Assert.IsTrue(rig.Bars.Indicator.IsShown);
			rig.Bars.Click();
			Assert.AreEqual(2,rig.Visits.ListWindows.Count);
			Assert.AreSame(flow,rig.Flow);
			rig.Bars.Click();
			Assert.AreEqual(1,rig.Visits.Window.CountForward,"Open already: it comes forward.");
		}

		[TestMethod]
		public void WindowClosedByForce_WhileTheQuestionIsOpen_ComesBack() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record(isAnswered:false);
			rig.Visits.Window.CloseNow();//Edit Appointment, which owned it, was closed
			Assert.AreEqual(2,rig.Visits.ListWindows.Count);
			Assert.AreSame(flow,rig.Flow);
			Assert.AreEqual(VisitFlowState.Announcing,flow.State);
		}

		[TestMethod]
		public void WindowClosed_BeforeItRecords_IsNotNow() {
			using VisitHostRig rig=new VisitHostRig(isAgreed:false);
			rig.Host.Start();
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			VisitRecordingFlow flow=rig.Flow;
			Assert.AreEqual(VisitFlowState.Consent,flow.State);
			Assert.IsFalse(rig.Bars.Indicator.IsShown,"Nothing is recorded while they read.");
			rig.Visits.Window.CloseNow();
			Assert.AreEqual(VisitFlowEnd.NotStarted,flow.End);
			Assert.AreEqual(0,rig.Rig.ListRecorders.Count);
			Assert.AreEqual(0,rig.Rig.Fake.ListConsents.Count,"No answer was given, none is kept.");
		}

		[TestMethod]
		public void SecondRecordVisit_IsRefused_AndTheFirstComesForward() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			Assert.AreEqual(0,rig.HostRig.Desk.ListMessages.Count,"Its own button brings it back.");
			rig.Host.RecordVisit(VisitHostRig.PatNumOther,VisitHostRig.AptNum+1,null);
			CollectionAssert.AreEqual(new[] { VisitTexts.UnderWay },rig.HostRig.Desk.ListMessages);
			Assert.AreEqual(1,rig.Visits.ListWindows.Count);
			Assert.AreEqual(2,rig.Visits.Window.CountForward);
			Assert.AreEqual(VisitFlowState.Recording,flow.State);
			Assert.AreEqual(1,rig.Rig.ListRecorders.Count);
		}

		[TestMethod]
		public void OtherPatient_IsAskedOnTheBar_PausedAfterThePracticesTime() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Settings=VisitSettings.ForTests(VisitRig.ConsentText,VisitRig.ConsentVersion,VisitRig.Announcement,new[] { VisitRig.TypeNum },otherPatientSeconds:20);
			VisitRecordingFlow flow=rig.Record();
			rig.HostRig.Desk.PatNumSelected=VisitHostRig.PatNumOther;
			rig.Pass(1);
			Assert.IsTrue(flow.IsOtherPatientAsked);
			Assert.AreEqual(VisitTexts.AskOtherPatient,rig.Bars.Indicator.Notice);
			CollectionAssert.AreEqual(new[] { VisitBarButton.Stop,VisitBarButton.KeepRecording },rig.Bars.ListButtons);
			Assert.AreEqual("Jane Sample",rig.Bars.Indicator.PatientName,"The recording's own patient, whoever is selected.");
			rig.Pass(18);
			Assert.IsFalse(flow.IsPaused);
			rig.Pass(3);
			Assert.IsTrue(flow.IsPaused,"The practice's 20 seconds, not the minute of the default.");
			rig.Bars.Press(VisitBarButton.KeepRecording);
			Assert.IsFalse(flow.IsPaused);
			Assert.IsFalse(rig.Rig.Recorder.IsPaused);
		}

		[TestMethod]
		public void AnswerWaits_ThePracticesTime_ThenItIsDeleted() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Settings=VisitSettings.ForTests(VisitRig.ConsentText,VisitRig.ConsentVersion,"Read this.",new[] { VisitRig.TypeNum },agreeSeconds:30);
			VisitRecordingFlow flow=rig.Record(isAnswered:false);
			Assert.AreEqual(30,(int)flow.AnswerLeft.TotalSeconds);
			rig.Pass(29);
			Assert.AreEqual(VisitFlowState.Announcing,flow.State);
			rig.Pass(2);
			Assert.AreEqual(VisitFlowEnd.NoAnswer,flow.End);
			Assert.AreEqual(0,rig.GetFiles().Length);
		}

		[TestMethod]
		public void AppointmentSetComplete_OnAnotherComputer_EndsIt_AndStaffAreTold() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Visits.Window.CloseNow();
			VisitAppointment visitAppointment=Appointment(rig);
			rig.DictAppointments[VisitHostRig.AptNum]=new VisitAppointment(visitAppointment.AptNum,visitAppointment.PatNum,visitAppointment.AppointmentTypeNum,visitAppointment.AptDateTime,
				ApptStatus.Complete);
			rig.Host.AppointmentChanged();//the signal
			Assert.AreEqual(VisitFlowEnd.Sent,flow.End);
			Assert.AreEqual(VisitStopReason.AppointmentCompleted,flow.StopReason);
			Assert.IsFalse(rig.Bars.Indicator.IsShown);
			Assert.AreEqual(2,rig.Visits.ListWindows.Count,"Its window was closed: it says why the recording stopped.");
		}

		[TestMethod]
		public void Declined_AtTheFrontDesk_DeletesItAtOnce() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Rig.Fake.AddConsent(VisitHostRig.PatNum,false,VisitRig.ConsentVersion);
			rig.ActionConsentRecorded!();//speech.consent.recorded
			Assert.AreEqual(VisitFlowEnd.PatientDeclined,flow.End);
			Assert.AreEqual(0,rig.GetFiles().Length);
			Assert.IsFalse(rig.Bars.Indicator.IsShown);
		}
		#endregion Recording

		#region Whether everyone sees it
		[TestMethod]
		public void WindowWithoutItsBar_PausesIt_AndSaysWhy_UntilItHasOne() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Bars.Problem=VisitTexts.GetNotShown("Example Window");
			rig.Pass(1);
			Assert.IsTrue(rig.Rig.Recorder.IsPaused);
			Assert.AreEqual(rig.Bars.Problem,flow.StatusText);
			CollectionAssert.AreEqual(new[] { VisitBarButton.Stop },rig.Bars.ListButtons,"Resume cannot get past it.");
			flow.Resume();
			Assert.IsTrue(flow.IsPaused);
			rig.Bars.Problem="";
			rig.Pass(1);
			Assert.IsFalse(rig.Rig.Recorder.IsPaused);
			Assert.AreEqual(VisitRig.ResumeLine,flow.LineToSay,"It goes on with the practice's line.");
		}

		[TestMethod]
		public void ComputerLocked_PausesIt_AndOnlyResumeGoesOn() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Host.ComputerLocked(true);
			Assert.IsTrue(rig.Rig.Recorder.IsPaused);
			Assert.AreEqual(VisitTexts.Locked,flow.StatusText);
			rig.Pass(2);
			Assert.IsTrue(flow.IsPaused);
			rig.Host.ComputerLocked(false);
			rig.Pass(2);
			Assert.IsTrue(flow.IsPaused,"Who unlocked it may be with somebody else.");
			rig.Bars.Press(VisitBarButton.Resume);
			Assert.IsFalse(rig.Rig.Recorder.IsPaused);
		}

		///<summary>Only the announcement was recorded, and it is to be whole on the recording: it is not paused but deleted, and read aloud again.</summary>
		[TestMethod]
		public void NotSeen_BeforeTheYes_IsDeleted() {
			foreach(bool isLocked in new[] { false,true }) {
				using VisitHostRig rig=new VisitHostRig();
				VisitRecordingFlow flow=rig.Record(isAnswered:false);
				if(isLocked) {
					rig.Host.ComputerLocked(true);
				}
				else {
					rig.Bars.Problem=VisitTexts.GetNotShown("");
					rig.Pass(1);
				}
				Assert.AreEqual(VisitFlowEnd.NoAnswer,flow.End);
				StringAssert.Contains(flow.StatusText,isLocked ? "locked" : "red bar");
				StringAssert.EndsWith(flow.StatusText,"so the recording was deleted.");
				Assert.AreEqual(0,rig.GetFiles().Length);
				Assert.IsFalse(rig.Rig.Recorder.IsRecording);
				rig.Host.ComputerLocked(false);
				rig.Bars.Problem="";
				rig.Visits.Window.CloseNow();
				rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
				Assert.AreEqual(VisitFlowState.Announcing,rig.Flow.State,"It can start again.");
			}
		}

		[TestMethod]
		public void ComputerAsleep_IsAsLocked() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Host.ComputerAsleep(true);
			Assert.IsTrue(rig.Rig.Recorder.IsPaused);
			Assert.AreEqual(VisitTexts.Asleep,flow.StatusText);
			rig.Host.ComputerLocked(true);//Windows locks it as it wakes up
			rig.Host.ComputerAsleep(false);
			Assert.AreEqual(VisitTexts.Locked,flow.StatusText);
			rig.Pass(2);
			rig.Host.ComputerLocked(false);
			rig.Pass(2);
			Assert.IsTrue(flow.IsPaused,"Only Resume goes on.");
			rig.Bars.Press(VisitBarButton.Resume);
			Assert.IsFalse(rig.Rig.Recorder.IsPaused);
			flow.ThrowAway();
			rig.Visits.Window.CloseNow();
			flow=rig.Record(isAnswered:false);
			rig.Host.ComputerAsleep(true);
			Assert.AreEqual(VisitFlowEnd.NoAnswer,flow.End);
			StringAssert.Contains(flow.StatusText,"went to sleep");
			Assert.AreEqual(0,rig.GetFiles().Length);
			Assert.AreEqual(0,rig.Rig.Fake.ListJobs.Count);
		}

		[TestMethod]
		public void LockedWhileItStarts_TheMicrophoneIsNotTheVisits() {
			using VisitHostRig rig=new VisitHostRig(isAgreed:false);
			rig.Host.Start();
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			rig.Host.ComputerLocked(true);
			rig.Flow.AnswerConsent(VisitConsentAnswer.Agreed);//the answer was on its way
			Assert.AreEqual(VisitFlowState.Refused,rig.Flow.State);
			StringAssert.Contains(rig.Flow.StatusText,"locked");
			Assert.AreEqual(0,rig.Rig.ListRecorders.Count,"No microphone was opened.");
			rig.Host.ComputerLocked(false);
			rig.Flow.Retry();
			Assert.AreEqual(VisitFlowState.Announcing,rig.Flow.State);
			//While the microphone is being opened: what it took is dropped, also when the computer is unlocked by the time it is open.
			rig.Flow.AnswerEveryoneAgreed(false);
			rig.Visits.Window.CloseNow();
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			rig.Flow.AnswerEveryoneAgreed(false);
			rig.Visits.Window.CloseNow();
			VisitRecordingFlow? flowOpening=null;
			rig.Rig.ActionRecorderMade=x => {
				flowOpening=rig.Flow;
				rig.Rig.OnUi(() => {
					rig.Host.ComputerLocked(true);
					rig.Host.ComputerLocked(false);
				});
			};
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			Assert.AreEqual(VisitFlowState.Refused,flowOpening!.State,flowOpening.StatusText);
			Assert.IsFalse(rig.Rig.Recorder.IsRecording);
			Assert.AreEqual(0,rig.GetFiles().Length);
		}
		#endregion Whether everyone sees it

		#region The microphone's other uses
		[TestMethod]
		public void Dictation_PausesTheVisit_BeforeItsMicrophoneOpens_AndGivesItBack() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			FakeDictationRecorder recorderVisit=rig.Rig.Recorder;
			bool isPausedAtStart=false;
			rig.Rig.ActionRecorderMade=x => isPausedAtStart=recorderVisit.IsPaused;
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.AddPlace(place);
			rig.Host.Dictate(place);
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
			Assert.IsTrue(isPausedAtStart,"Paused before the dictation's microphone was opened.");
			Assert.AreEqual(VisitTexts.PausedOther,flow.StatusText);
			CollectionAssert.AreEqual(new[] { VisitBarButton.Stop },rig.Bars.ListButtons);
			rig.Host.Dictate(place);//stops and sends
			Assert.IsFalse(recorderVisit.IsPaused);
			Assert.AreEqual(VisitRig.ResumeLine,flow.LineToSay);
		}

		[TestMethod]
		public void Dictation_WhileEveryoneIsAsked_IsRefused() {
			using VisitHostRig rig=new VisitHostRig();
			rig.HostRig.WearDevices();
			rig.Record(isAnswered:false);
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.AddPlace(place);
			rig.Host.Dictate(place);
			CollectionAssert.AreEqual(new[] { VisitTexts.AnswerFirst },rig.HostRig.Desk.ListMessages);
			Assert.AreEqual(1,rig.Rig.ListRecorders.Count);
			rig.HostRig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(VisitTexts.AnswerFirst,rig.HostRig.Desk.Window.Flow.StatusText,"The worn button says so in the Dictation window.");
			Assert.AreEqual(1,rig.Rig.ListRecorders.Count);
		}

		///<summary>SCRIBE-4b and SCRIBE-6: each records in the Dictation window as a note does, whether the Chart, a window or the worn button started it.</summary>
		[TestMethod]
		public void TreatmentAndOrders_PauseTheVisit_AndAreRefusedWhileEveryoneIsAsked() {
			using VisitHostRig rig=new VisitHostRig();
			rig.HostRig.WearDevices();
			FakeObservationPlace place=new FakeObservationPlace(rig.HostRig);
			FakeDraftPlace placeDraft=new FakeDraftPlace(DictationPlaceKind.LabCase);
			VisitRecordingFlow flow=rig.Record(isAnswered:false);
			FakeDictationRecorder recorderVisit=rig.Rig.Recorder;
			rig.Host.DictateList(DictationPlaceKind.Treatment,VisitHostRig.PatNum,0,null);
			rig.Host.DictateInto(placeDraft);
			rig.HostRig.Press(DictationHostRig.ButtonTreatment);
			CollectionAssert.AreEqual(new[] { VisitTexts.AnswerFirst,VisitTexts.AnswerFirst },rig.HostRig.Desk.ListMessages);
			Assert.AreEqual(1,rig.Rig.ListRecorders.Count,"No second microphone, whichever way it was asked for.");
			flow.AnswerEveryoneAgreed(true);
			foreach(Action action in new Action[] { () => rig.Host.DictateList(DictationPlaceKind.Treatment,VisitHostRig.PatNum,0,null),() => rig.Host.DictateInto(placeDraft),
				() => rig.HostRig.Press(DictationHostRig.ButtonTreatment) })
			{
				bool isPausedAtStart=false;
				rig.Rig.ActionRecorderMade=x => isPausedAtStart=recorderVisit.IsPaused;
				action();
				Assert.IsTrue(isPausedAtStart,"Paused before the other microphone was opened.");
				Assert.AreEqual(VisitTexts.PausedOther,flow.StatusText);
				rig.Host.StopRecorded();
				Assert.IsFalse(recorderVisit.IsPaused);
			}
		}

		[TestMethod]
		public void ExamByVoice_PausesTheVisit_AndIsRefusedWhileEveryoneIsAsked() {
			using VisitHostRig rig=new VisitHostRig();
			FakeObservationPlace place=new FakeObservationPlace(rig.HostRig);
			VisitRecordingFlow flow=rig.Record(isAnswered:false);
			FakeDictationRecorder recorderVisit=rig.Rig.Recorder;
			Assert.AreEqual(VisitTexts.AnswerFirst,rig.Host.StartObservations(0));
			rig.Host.DictateExam(VisitHostRig.PatNum,null);
			CollectionAssert.AreEqual(new[] { VisitTexts.AnswerFirst },rig.HostRig.Desk.ListMessages);
			flow.AnswerEveryoneAgreed(true);
			Assert.AreEqual("",rig.Host.StartObservations(0));
			Assert.IsTrue(rig.Host.IsObserving);
			Assert.IsTrue(recorderVisit.IsPaused);
			Assert.AreEqual(VisitTexts.PausedOther,flow.StatusText);
			rig.Host.StopObservationsNow();
			Assert.IsFalse(recorderVisit.IsPaused);
			Assert.AreEqual(0,place.Exam.ListLines.Count);
			rig.Host.Stop();
			Assert.AreEqual(VisitFlowEnd.KeptHere,flow.End);
		}

		[TestMethod]
		public void RecordVisit_WhileANoteIsDictated_SaysSo() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Host.Start();
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.AddPlace(place);
			rig.Host.Dictate(place);
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			Assert.AreEqual(VisitFlowState.Refused,rig.Flow.State);
			Assert.AreEqual(DictationTexts.FinishFirst,rig.Flow.StatusText);
			Assert.IsTrue(rig.Host.IsRecordingFor(place));
		}
		#endregion The microphone's other uses

		#region Log off, exit and what is left
		[TestMethod]
		public void LogOff_KeepsWhatWasAgreedTo_AndOffersItToTheSameUser() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Pass(3);
			rig.HostRig.EndSignIn(8);
			Assert.AreEqual(VisitFlowEnd.KeptHere,flow.End);
			Assert.IsFalse(rig.Bars.Indicator.IsShown);
			Assert.IsFalse(rig.Visits.IsTicking);
			Assert.IsTrue(rig.Visits.Window.IsClosed);
			Assert.AreEqual(1,rig.Visits.ListWindows.Count,"Nobody is told on the way out.");
			Assert.AreEqual(0,rig.Rig.Fake.ListJobs.Count);
			rig.Host.Start();
			Assert.AreEqual(1,rig.Visits.ListWindows.Count,"Not to another user.");
			rig.HostRig.EndSignIn(DictationRig.UserNum);
			rig.Host.Start();
			Assert.AreEqual(2,rig.Visits.ListWindows.Count);
			Assert.AreEqual(VisitFlowState.NotSent,rig.Flow.State);
			rig.Flow.Retry();
			Assert.AreEqual(VisitFlowEnd.Sent,rig.Flow.End,rig.Flow.StatusText);
			Assert.AreEqual(0,rig.GetFiles().Length);
		}

		[TestMethod]
		public void Exit_BeforeTheYes_LeavesNothing() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record(isAnswered:false);
			rig.Host.Dispose();
			Assert.AreEqual(VisitFlowEnd.NoAnswer,flow.End);
			Assert.AreEqual(0,rig.GetFiles().Length);
			Assert.AreEqual(0,rig.Rig.GetShareFiles().Length);
		}

		[TestMethod]
		public void CrashBeforeTheYes_IsDeleted_WhoeverSignsInNext_WithOrWithoutDictation() {
			using VisitHostRig rig=new VisitHostRig();
			using(DictationClaim dictationClaim=rig.MakeOutbox().Begin(VisitHostRig.PatNum,VisitHostRig.AptNum,0)) {//as the program left it
				File.WriteAllBytes(dictationClaim.PathWav,FakeDictationRecorder.MakeWav(2));
			}
			Assert.AreEqual(2,rig.GetFiles().Length);
			rig.HostRig.UserNum=8;
			rig.HostRig.Setup=SpeechSetup.FromValues(new SystemCapabilities(),new System.Text.Json.Nodes.JsonObject());
			rig.Host.Start();
			Assert.IsFalse(rig.Host.IsShown,"This user has no dictation.");
			Assert.AreEqual(0,rig.GetFiles().Length);
			Assert.AreEqual(0,rig.Visits.ListWindows.Count);
		}

		[TestMethod]
		public void NextVisit_WhileTheLastOneCannotBeSent_IsRecorded_AndTheLastIsOfferedAfterIt() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flowFirst=rig.Record();
			Directory.Delete(rig.Rig.FolderShare,recursive:true);
			rig.Bars.Press(VisitBarButton.Stop);
			Assert.AreEqual(VisitFlowState.NotSent,flowFirst.State);
			rig.HostRig.Desk.PatNumSelected=VisitHostRig.PatNumOther;
			rig.Host.RecordVisit(VisitHostRig.PatNumOther,VisitHostRig.AptNum+1,null);
			Assert.AreEqual(VisitFlowEnd.KeptHere,flowFirst.End);
			VisitRecordingFlow flowSecond=rig.Flow;
			Assert.AreEqual(VisitHostRig.PatNumOther,flowSecond.PatNum);
			Assert.AreEqual(VisitFlowState.Announcing,flowSecond.State,flowSecond.StatusText);
			flowSecond.AnswerEveryoneAgreed(true);
			Directory.CreateDirectory(rig.Rig.FolderShare);
			flowSecond.Stop();
			Assert.AreEqual(VisitFlowEnd.Sent,flowSecond.End);
			rig.Visits.Window.CloseNow();
			Assert.AreEqual(VisitFlowState.NotSent,rig.Flow.State,"The first one is there again.");
			Assert.AreEqual(VisitHostRig.PatNum,rig.Flow.PatNum);
		}
		#endregion Log off, exit and what is left

		#region The review
		///<summary>A recorded visit staff threw away while the API was away is noted here and thrown away later: it is not offered in the list meanwhile.</summary>
		[TestMethod]
		public void ThrownAway_WhileTheApiWasAway_IsNotInDictations_AndIsThrownAwayLater() {
			using VisitHostRig rig=new VisitHostRig();
			SpeechJob speechJob=rig.AddReadyJob();
			SpeechJob speechJobKept=rig.AddReadyJob();
			rig.Rig.Fake.HashSetDown.Add("discard");
			Assert.IsFalse(rig.MakeOutbox(rig.HostRig.UserNum).DiscardJob(speechJob.JobNum,rig.Rig.Client));
			rig.Host.Start();
			rig.Host.Tick();
			Assert.AreEqual(speechJobKept.JobNum,rig.GetRow(speechJobKept.JobNum).JobNum);
			Assert.IsFalse(rig.HostRig.Desk.MyDictations!.FuncRows(0).Any(x => x.JobNum==speechJob.JobNum),"Staff threw it away.");
			rig.Rig.Fake.HashSetDown.Remove("discard");
			Assert.IsTrue(rig.MakeOutbox(rig.HostRig.UserNum).Tidy(null,rig.Rig.Client)==0);
			Assert.AreEqual("Discarded",rig.Rig.Fake.ListJobs.Single(x => x.JobNum==speechJob.JobNum).State);
		}

		[TestMethod]
		public void Dictations_OpenAVisitInItsReview_InWordsStaffKnow() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Host.Start();
			SpeechJob speechJob=rig.AddReadyJob();
			rig.Host.Tick();
			MyDictationRow myDictationRow=rig.GetRow(speechJob.JobNum);
			StringAssert.StartsWith(myDictationRow.Where,"Recorded visit, ");
			Assert.IsFalse(myDictationRow.CanCopyText,"What was said leaves only as a reviewed note.");
			FakeVisitReview fakeVisitReview=rig.OpenReview(speechJob.JobNum);
			Assert.AreEqual(0,rig.HostRig.Desk.ListWindows.Count,"Not the Dictation window.");
			Assert.AreEqual(DictationDraftState.Made,fakeVisitReview.Review!.State);
			rig.OpenReview(speechJob.JobNum);
			Assert.AreEqual(1,fakeVisitReview.CountForward);
		}

		///<summary>A recording not sent on its day is sent on another: the note is of the day it was recorded, wherever the review is opened from.</summary>
		[TestMethod]
		public void SentOnALaterDay_ItIsOfTheDayItWasRecorded() {
			foreach(bool isFromDictations in new[] { false,true }) {
				using VisitHostRig rig=new VisitHostRig();
				SpeechJob speechJob=rig.RecordYesterday_SendToday();
				DateTime dateYesterday=rig.Rig.Clock.GetLocalNow().Date.AddDays(-1);
				if(isFromDictations) {
					rig.Host.Tick();
					MyDictationRow myDictationRow=rig.GetRow(speechJob.JobNum);
					Assert.AreEqual(VisitTexts.GetWhere(dateYesterday,System.Globalization.CultureInfo.CurrentCulture,isShort:true),myDictationRow.Where);
					StringAssert.StartsWith(myDictationRow.Recorded,dateYesterday.ToString("d",System.Globalization.CultureInfo.CurrentCulture));
					rig.OpenReview(speechJob.JobNum);
				}
				else {
					rig.Visits.Window.Options.ActionReviewNote(speechJob.JobNum);
				}
				FakeVisitReview fakeVisitReview=rig.Visits.ListReviews.Last();
				Assert.AreEqual(VisitTexts.GetWhere(dateYesterday,System.Globalization.CultureInfo.CurrentCulture,isShort:false),fakeVisitReview.Options.Where);
				fakeVisitReview.Review!.ConfirmUnmarked();
				fakeVisitReview.Review.LeaveOut(VisitSectionKind.PlanDiscussed);
				Assert.AreEqual("",fakeVisitReview.Options.FuncAddToNote(fakeVisitReview.Review));
				Assert.AreEqual(dateYesterday,rig.DateNoteAsked,"The note is looked for on its day.");
			}
		}

		///<summary>The Record Visit window answers behind a blocking window: Review Note says which to finish, before anything changes.</summary>
		[TestMethod]
		public void ReviewNote_BehindABlockingWindow_SaysWhichToFinish() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			flow.Stop();
			rig.HostRig.Desk.TitleBlocking="\"Edit Claim\"";
			Assert.AreEqual("Finish \"Edit Claim\" first.",rig.Visits.Window.Options.FuncReviewProblem());
			rig.Visits.Window.Options.ActionReviewNote(flow.JobNum);//opened in the moment between
			Assert.AreEqual(0,rig.HostRig.Desk.ListOpened.Count,"The program's patient is as it was.");
			Assert.AreEqual(0,rig.Visits.ListReviews.Count);
			rig.HostRig.Desk.TitleBlocking="";
			Assert.AreEqual("",rig.Visits.Window.Options.FuncReviewProblem());
			rig.Visits.Window.Options.ActionReviewNote(flow.JobNum);
			Assert.AreEqual(1,rig.Visits.ListReviews.Count);
		}

		[TestMethod]
		public void Recorded_WhenAJobSaysSo_AndNotWhatCannotBe() {
			DateTimeOffset dateTimeSent=new DateTimeOffset(2026,12,22,15,30,0,TimeSpan.Zero);
			SpeechJob Job(string keys) {
				return new SpeechJob { DateTimeCreated=dateTimeSent,Place=new SpeechPlace { Window=VisitSender.PlaceWindow,
					Keys=keys=="" ? (System.Text.Json.JsonElement?)null : System.Text.Json.JsonDocument.Parse(keys).RootElement } };
			}
			Assert.AreEqual(new DateTime(2026,12,21,9,5,0),VisitRecorded.Get(Job("{\"AptNum\":77,\"DateTimeRecorded\":202612210905}"),TimeZoneInfo.Utc));
			foreach(string keys in new[] { "","{}","[]","{\"DateTimeRecorded\":\"202612210905\"}","{\"DateTimeRecorded\":-5}","{\"DateTimeRecorded\":202613210905}",
				"{\"DateTimeRecorded\":202612250905}","{\"DateTimeRecorded\":190001010905}","{\"DateTimeRecorded\":99999999999999999999999}" })
			{
				Assert.AreEqual(dateTimeSent.UtcDateTime,VisitRecorded.Get(Job(keys),TimeZoneInfo.Utc),keys);
			}
		}

		[TestMethod]
		public void ReviewFromDictations_BehindABlockingWindow_SaysSo_AndChangesNoPatient() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Host.Start();
			SpeechJob speechJob=rig.AddReadyJob();
			MyDictationRow myDictationRow=rig.GetRow(speechJob.JobNum);
			rig.HostRig.Desk.TitleBlocking="\"Edit Claim\"";
			rig.HostRig.Desk.MyDictations!.ActionOpen(myDictationRow);
			CollectionAssert.AreEqual(new[] { "Finish \"Edit Claim\" first." },rig.HostRig.Desk.ListMessages);
			Assert.AreEqual(0,rig.HostRig.Desk.ListOpened.Count);
			Assert.AreEqual(0,rig.Visits.ListReviews.Count);
			rig.HostRig.Desk.TitleBlocking="";
			rig.HostRig.Desk.MyDictations!.ActionOpen(myDictationRow);
			Assert.AreEqual(1,rig.Visits.ListReviews.Count);
		}

		[TestMethod]
		public void Review_GoesIntoTheVisitsGroupNote_AndIsAcceptedWhenThatIsSaved() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Host.Start();
			SpeechJob speechJob=rig.AddReadyJob();
			FakeVisitReview fakeVisitReview=rig.OpenReview(speechJob.JobNum);
			VisitNoteReview visitNoteReview=fakeVisitReview.Review!;
			StringAssert.Contains(fakeVisitReview.Options.FuncAddToNote(visitNoteReview),"not ticked yet");
			visitNoteReview.ConfirmUnmarked();
			visitNoteReview.LeaveOut(VisitSectionKind.PlanDiscussed);
			rig.HostRig.Desk.ProblemNote="A row of Progress Notes has a draft.";
			Assert.AreEqual(rig.HostRig.Desk.ProblemNote,fakeVisitReview.Options.FuncAddToNote(visitNoteReview),"The row's draft is saved first, or nothing happens.");
			Assert.IsTrue(visitNoteReview.CanAdd,"The review is as it was.");
			rig.HostRig.Desk.ProblemNote="";
			rig.HostRig.Desk.TitleBlocking="\"Edit Procedure\"";
			Assert.AreEqual("Finish \"Edit Procedure\" first.",fakeVisitReview.Options.FuncAddToNote(visitNoteReview));
			rig.HostRig.Desk.TitleBlocking="";
			FakeNotePlace place=new FakeNotePlace(null);
			rig.HostRig.Desk.PlaceOpened=place;
			Assert.AreEqual("",fakeVisitReview.Options.FuncAddToNote(visitNoteReview));
			Assert.IsTrue(fakeVisitReview.IsClosed);
			CollectionAssert.AreEqual(new[] { speechJob.JobNum },place.ListInserted);
			StringAssert.EndsWith(place.Note,"Written from a recorded conversation, reviewed by Jane");
			Assert.IsFalse(place.Note.Contains("The patient chose the crown"));
			Assert.AreEqual("Ready",rig.Rig.Fake.ListJobs.Single().State,"Not before the note is saved.");
			rig.Host.NoteSaved(place.ListInserted);
			Assert.AreEqual("Accepted",rig.Rig.Fake.ListJobs.Single().State);
		}

		[TestMethod]
		public void Review_WithNoNoteYet_MakesOne_AndWithNothingCharted_SaysSo() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Host.Start();
			SpeechJob speechJob=rig.AddReadyJob();
			FakeVisitReview fakeVisitReview=rig.OpenReview(speechJob.JobNum);
			VisitNoteReview visitNoteReview=fakeVisitReview.Review!;
			visitNoteReview.ConfirmUnmarked();
			visitNoteReview.Confirm(VisitSectionKind.PlanDiscussed,areMarksChecked:true);
			rig.NotePlace=new VisitNotePlace(DictationNoteChoice.Refused(VisitTexts.NoVisitNote+VisitTexts.NoVisitNoteTodo));
			StringAssert.StartsWith(fakeVisitReview.Options.FuncAddToNote(visitNoteReview),VisitTexts.NoVisitNote);
			StringAssert.Contains(fakeVisitReview.Options.FuncGetText(visitNoteReview),"Plan discussed:");
			rig.NotePlace=new VisitNotePlace(DictationNoteChoice.Make(),new DictationProcedure(VisitHostRig.PatNum,501,false));
			rig.HostRig.Desk.PlaceOpened=new FakeNotePlace(null);
			Assert.AreEqual("",fakeVisitReview.Options.FuncAddToNote(visitNoteReview));
			CollectionAssert.Contains(rig.HostRig.Desk.ListOpened,"new note for 501");
			Assert.AreEqual(1,rig.HostRig.Desk.PlaceOpened.ListInserted.Count);
		}

		[TestMethod]
		public void Corrections_AreKept_WhenTheReviewClosesWithoutItsNote() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Host.Start();
			SpeechJob speechJob=rig.AddReadyJob();
			FakeVisitReview fakeVisitReview=rig.OpenReview(speechJob.JobNum);
			fakeVisitReview.Review!.SetText(VisitSectionKind.Complaint,"Pain at number 14.");
			rig.Host.Stop();
			Assert.IsTrue(fakeVisitReview.IsClosed);
			rig.Host.Start();
			Assert.AreEqual("Pain at number 14.",rig.OpenReview(speechJob.JobNum).Review!.Sections[0].Text);
			Assert.AreEqual(VisitSectionState.Open,rig.Visits.ListReviews.Last().Review!.Sections[0].State,"Each section is looked at again.");
		}
		#endregion The review

		#region Medical
		[TestMethod]
		public void Medical_ReadsTheAnswer_AndANewOneEndsARecording() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			string line="";
			VisitConsentWindowOptions? options=null;
			rig.Host.ReadVisitConsent(VisitHostRig.PatNum,(x,y) => (line,options)=(x,y));
			StringAssert.StartsWith(line,"Recording visits: agreed, ");
			StringAssert.EndsWith(line,", asked by Alex");
			Assert.AreEqual(VisitRig.ConsentText,options!.ConsentText);
			string problem="none";
			options.ActionRecord(false,options.ConsentVersion,(x,y,z) => problem=x);
			Assert.AreEqual("",problem);
			Assert.AreEqual(VisitFlowEnd.PatientDeclined,flow.End);
			rig.Host.ReadVisitConsent(VisitHostRig.PatNum,(x,y) => line=x);
			StringAssert.StartsWith(line,"Recording visits: declined, ");
		}

		[TestMethod]
		public void Medical_AChangedText_IsShownInsteadOfTakingTheAnswer() {
			using VisitHostRig rig=new VisitHostRig();
			rig.Host.Start();
			VisitConsentWindowOptions? options=null;
			rig.Host.ReadVisitConsent(VisitHostRig.PatNum,(x,y) => options=y);
			rig.Rig.Fake.ConsentVersion=4;
			rig.Settings=VisitRig.MakeSettings("A new text.",4);
			(string problem,string text,int version) answer=("","",0);
			options!.ActionRecord(true,options.ConsentVersion,(x,y,z) => answer=(x,y,z));
			Assert.AreEqual((VisitTexts.ConsentTextChanged,"A new text.",4),answer);
			rig.Rig.Fake.HasConsents=false;
			rig.Host.ReadVisitConsent(VisitHostRig.PatNum,(x,y) => options=y);
			Assert.IsNull(options,"With no answer from the API nothing is asked.");
		}
		#endregion Medical

		[TestMethod]
		public void Log_HoldsNoNameNoTextAndNoTitle() {
			using VisitHostRig rig=new VisitHostRig();
			VisitRecordingFlow flow=rig.Record();
			rig.Bars.Problem=VisitTexts.GetNotShown("Edit Appointment - Jane Sample");
			rig.Pass(40);
			rig.Bars.Problem="";
			rig.Pass(1);
			flow.Stop();
			SpeechJob speechJob=rig.AddReadyJob();
			FakeVisitReview fakeVisitReview=rig.OpenReview(speechJob.JobNum);
			fakeVisitReview.Review!.ConfirmUnmarked();
			rig.Host.Stop();
			string log=string.Join("\n",rig.Rig.ListLog);
			foreach(string text in new[] { "Sample","crown","tooth",VisitRig.ConsentText,VisitRig.Announcement,"Edit Appointment" }) {
				Assert.IsFalse(log.Contains(text,StringComparison.OrdinalIgnoreCase),text+" is in the log.");
			}
		}
	}
}
