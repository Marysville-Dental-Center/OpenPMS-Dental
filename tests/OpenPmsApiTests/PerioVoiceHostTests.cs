// SCRIBE-5b (docs/specs/scribe-structured-entry.md, sections 1 and 3; scribe-1-dictation.md, section 7): transcribeSpeechPhrase against the tests' fake API,
// and voice charting in the main window's host: one recorder at a time with dictation, the worn microphone's buttons, the tones, the ends. The Perio Chart is
// a stand-in of three teeth; what is read on the real one is tested in tests/SpeechReaderTests. No microphone, no keyboard, no window. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;
using Tone=OpenPmsDentalBusiness.Api.Speech.DictationTone;

namespace OpenPmsApi.Tests {
	///<summary>A microphone for live phrases, which gives what the test says.</summary>
	public sealed class FakePerioRecorder:IDictationRecorder {
		public event Action<float>? LevelChanged;
		public event Action<short[]>? SamplesRecorded;
		public event Action<DictationRecording>? EndedEarly {
			add { }
			remove { }
		}
		public TimeSpan Elapsed => TimeSpan.Zero;
		public bool IsRecording { get; private set; }
		public bool IsPaused { get; private set; }
		public string DeviceId { get; private set; }="";

		public string Start(string deviceId,string filePath) {
			Assert.AreEqual("",filePath,"No sound of a phrase is written to a file.");
			DeviceId=deviceId;
			IsRecording=true;
			return "";
		}

		///<summary>A phrase of a third of a second, and the quiet that ends it.</summary>
		public void Speak() {
			SamplesRecorded?.Invoke(Enumerable.Range(0,PhraseCutter.SAMPLE_RATE/3).Select(x => (short)(x%2==0 ? 9000 : -9000)).ToArray());
			SamplesRecorded?.Invoke(new short[PhraseCutter.SAMPLE_RATE]);
			LevelChanged?.Invoke(0.3f);
		}

		public void Pause() {
			IsPaused=true;
		}

		public void Resume() {
			IsPaused=false;
		}

		public DictationRecording Stop() {
			IsRecording=false;
			return new DictationRecording { End=DictationRecorderEnd.Stopped };
		}

		public void Cancel() {
			IsRecording=false;
		}

		public void Dispose() {
			IsRecording=false;
		}
	}

	///<summary>A Perio Chart with the facials of teeth 1 to 3.</summary>
	public sealed class FakePerioPlace:IPerioVoicePlace,IPerioVoiceChart {
		private static readonly List<PerioSite> _listPath=Enumerable.Range(1,3).SelectMany(x => new[] { PerioSurf.DB,PerioSurf.B,PerioSurf.MB }
			.Select(y => new PerioSite(x,y))).ToList();
		private PerioVoiceSession? _session;
		public Dictionary<PerioSite,int> Values { get; }=new Dictionary<PerioSite,int>();
		public string Question { get; set; }="";
		public string NoticeShown { get; private set; }="";

		public void Open(DictationHost dictationHost) {
			Current=_listPath[0];
			_session=dictationHost.CreatePerioSession(this,ToothNumberingNomenclature.Universal);
			dictationHost.AddPerio(this);
		}

		public string Chart => string.Join(" ",_listPath.Where(Values.ContainsKey).Select(x => x.Tooth+":"+Values[x]));

		#region IPerioVoicePlace
		public Form Window => throw new NotSupportedException();
		public long PatNum { get; set; }=DictationRig.PatNum;
		public PerioVoiceSession Session => _session!;
		public bool IsOpening => _session==null;
		public string GetQuestion(bool canAddExam) {
			IsExamToAdd=canAddExam && !HasExamToday;
			return IsExamToAdd ? "" : Question;
		}
		public bool IsExamToAdd { get; private set; }
		public bool HasExamToday { get; set; }=true;
		///<summary>What the database takes its time for.</summary>
		public Action? ActionWhileAdding { get; set; }
		///<summary>Why no exam could be added.</summary>
		public string ProblemAdding { get; set; }="";
		public int CountAdded { get; private set; }

		public string AddTodaysExam(out bool isAdded) {
			isAdded=ProblemAdding=="";
			if(isAdded) {
				CountAdded++;
				ActionWhileAdding?.Invoke();
				HasExamToday=true;
			}
			return ProblemAdding;
		}
		public void Notice(string text) => NoticeShown=text;
		#endregion IPerioVoicePlace

		#region IPerioVoiceChart
		public PerioSite? Current { get; private set; }
		public bool IsThreeAtATime => false;
		public long ExamNum => 5;
		public string ExamProblem { get; set; }="";
		public bool IsCovered => false;
		public PerioSite? GetFirst(int tooth,bool isFacial,PerioSequenceType row) => isFacial && tooth<=3 ? new PerioSite(tooth,PerioSurf.DB,row) : (PerioSite?)null;
		public PerioSite? GetNext(PerioSite perioSite) => _listPath.IndexOf(perioSite)==8 ? (PerioSite?)null : _listPath[_listPath.IndexOf(perioSite)+1];
		public PerioSite? GetPrevious(PerioSite perioSite) => _listPath.IndexOf(perioSite)==0 ? (PerioSite?)null : _listPath[_listPath.IndexOf(perioSite)-1];
		public PerioSite? GetBeside(PerioSite perioSite,bool isRight) => isRight ? GetNext(perioSite) : GetPrevious(perioSite);
		public PerioSite? GetFirstEmpty() => _listPath.FirstOrDefault(x => !Values.ContainsKey(x));
		public bool IsSkipped(int tooth) => tooth>3;
		public int? GetReading(PerioSite perioSite) => Values.TryGetValue(perioSite,out int value) ? value : (int?)null;
		public BleedingFlags GetFlags(PerioSite perioSite) => BleedingFlags.None;
		public string GetProblem(IReadOnlyList<PerioAction> listPerioActions) => "";
		public void SetTriplets(bool isOn) { }
		public void CreateExam(bool isCopy) { }

		public bool Do(PerioAction perioAction) {
			if(perioAction.Kind==PerioActionKind.Clear) {
				Values.Remove(perioAction.Site);
				return true;
			}
			Values[perioAction.Site]=perioAction.Value;
			return perioAction.Kind==PerioActionKind.Reading;
		}

		public bool Select(PerioSite perioSite) {
			Current=perioSite;
			return true;
		}
		#endregion IPerioVoiceChart
	}

	[TestClass]
	public class PerioVoiceHostTests {
		private static void WaitFor(DictationHostRig rig,Func<bool> func,string message) {
			Assert.IsTrue(SpinWait.SpinUntil(() => {
				rig.Pump();
				return func();
			},TimeSpan.FromSeconds(10)),message);
		}

		private static FakePerioPlace OpenPerio(DictationHostRig rig) {
			FakePerioPlace place=new FakePerioPlace();
			place.Open(rig.Host);
			rig.Desk.PerioOpened=place;
			return place;
		}

		#region The API
		[TestMethod]
		public void Phrase_IsSentOnceAsAWavInMemory_WithItsPrompt() {
			using DictationRig rig=new DictationRig();
			short[] samples=Enumerable.Range(0,8000).Select(x => (short)x).ToArray();
			PhraseAnswer phraseAnswer=rig.Client.TranscribePhrase(new SpokenPhrase(0,0,samples),"Probing.",CancellationToken.None);
			Assert.AreEqual(PhraseAnswerKind.Text,phraseAnswer.Kind);
			Assert.AreEqual("Tooth 14 facial, 3 2 3.",phraseAnswer.Text);
			Assert.AreEqual("Probing.",rig.Fake.PhraseLast!.Prompt);
			using MemoryStream memoryStream=new MemoryStream(Convert.FromBase64String(rig.Fake.PhraseLast.Audio));
			CollectionAssert.AreEqual(samples,PcmWavFile.ReadSamples(memoryStream,out string problem),problem);
			//The longest phrase the cutter makes is one the API takes.
			byte[] bytes=new byte[PcmWavFile.HeaderBytes+PhraseCutter.MAX_SAMPLES*2];
			Assert.IsTrue(bytes.Length<=131072 && Convert.ToBase64String(bytes).Length<=174764);
		}

		[TestMethod]
		public void Phrase_ItsRefusals_AreNeverTriedAgain_AndNeverLogTheText() {
			using DictationRig rig=new DictationRig();
			foreach((string code,PhraseAnswerKind kind) in new[] { ("transcriber_offline",PhraseAnswerKind.Offline),("transcriber_paused",PhraseAnswerKind.Paused),
				("phrase_timeout",PhraseAnswerKind.Lost),("transcriber_busy",PhraseAnswerKind.Lost),("phrase_unreadable",PhraseAnswerKind.Lost) })
			{
				rig.Fake.PhraseCode=code;
				rig.Fake.ListCalls.Clear();
				Assert.AreEqual(kind,rig.Client.TranscribePhrase(new SpokenPhrase(0,0,new short[4000]),"Probing.",CancellationToken.None).Kind,code);
				Assert.AreEqual(1,rig.Fake.ListCalls.Count,code);
			}
			rig.Fake.PhraseCode="";
			rig.Fake.PhraseText="tooth seventeen lingual nine";
			rig.Client.TranscribePhrase(new SpokenPhrase(0,0,new short[4000]),"Probing.",CancellationToken.None);
			Assert.IsFalse(rig.ListLog.Any(x => x.Contains("seventeen") || x.Contains("Probing.") || x.Contains("AAAA")),string.Join("\n",rig.ListLog));
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			cancellationTokenSource.Cancel();
			Assert.Throws<OperationCanceledException>(() => rig.Client.TranscribePhrase(new SpokenPhrase(0,0,new short[4000]),"",cancellationTokenSource.Token));
		}

		[TestMethod]
		public void AnOlderApi_HasNoVoiceCharting() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder(),hasPhrases:false);
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			Assert.IsTrue(rig.Host.IsShown);
			Assert.IsFalse(rig.Host.IsPerioShown);
			Assert.AreEqual(DictationHost.TextPerioNotServed,rig.Host.StartPerio(place,0));
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual(DictationHost.TextPerioNotServed,rig.Desk.Window.Flow.StatusText);
			Assert.IsFalse(rig.Desk.ListOpened.Contains("perio "+DictationRig.PatNum));
		}
		#endregion The API

		#region On the screen
		[TestMethod]
		public void OnTheScreen_StartsReadsAndStops() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			Assert.IsTrue(rig.Host.IsPerioShown);
			FakePerioPlace place=OpenPerio(rig);
			rig.Rig.Fake.PhraseText="3 2 3";
			Assert.AreEqual("",rig.Host.StartPerio(place,0));
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			Assert.AreEqual("{worn}",rig.LiveRecorder!.DeviceId,"The provider's own microphone, as for dictation");
			CollectionAssert.AreEqual(new[] { Tone.Started },rig.ListTones);
			rig.LiveRecorder.Speak();//what it hears in the time of the tone is let go by
			Assert.AreEqual(0,rig.Rig.Fake.ListCalls.Count(x => x.EndsWith("/phrases",StringComparison.Ordinal)));
			int countActivity=rig.CountActivity;
			rig.LiveRecorder.Speak();
			WaitFor(rig,() => place.Chart!="","A phrase was read.");
			WaitFor(rig,() => !place.Session.HasUnanswered(),"And answered.");
			Assert.AreEqual("1:3 1:2 1:3",place.Chart);
			Assert.IsTrue(rig.CountActivity>countActivity,"The automatic log off waits.");
			rig.Host.StopPerio(place);
			WaitFor(rig,() => !place.Session.IsOn && !rig.Host.IsPerioOn(place),"It stopped.");
			CollectionAssert.AreEqual(new[] { Tone.Started,Tone.Ended },rig.ListTones);
			Assert.AreEqual(0,rig.Rig.GetOutboxFiles().Length+rig.Rig.GetShareFiles().Length,"Nothing said is on a disk.");
		}

		[TestMethod]
		public void OneRecorderAtATime() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			FakeNotePlace notePlace=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.AddPlace(notePlace);
			rig.Host.Dictate(notePlace);
			Assert.AreEqual(DictationTexts.FinishFirst,rig.Host.StartPerio(place,0));
			Assert.IsFalse(place.Session.IsOn);
			rig.Host.Dictate(notePlace);//stops and sends
			Assert.AreEqual("",rig.Host.StartPerio(place,0));
			FakePerioPlace placeOther=OpenPerio(rig);
			Assert.AreEqual(DictationHost.TextPerioUnderWay,rig.Host.StartPerio(placeOther,0));
			int countRecorders=rig.Rig.ListRecorders.Count;
			rig.Host.Dictate(notePlace);
			Assert.AreEqual(countRecorders,rig.Rig.ListRecorders.Count,"No note is recorded meanwhile.");
			Assert.AreEqual(DictationTexts.FinishFirst,rig.Desk.ListMessages.Last());
		}

		[TestMethod]
		public void NotStarted_SaysWhy_WithTheThirdTone() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			rig.Rig.Fake.Transcriber.State="PausedForOtherProgram";
			Assert.AreEqual("",rig.Host.StartPerio(place,0));
			Assert.AreEqual(PerioVoiceTexts.Busy,place.Session.EndText);
			Assert.IsFalse(rig.Host.IsPerioOn(place));
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			Assert.IsNull(rig.LiveRecorder);
			rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder(),isAnswering:false);
			rig.Host.ReadSetupAgain();
			Assert.AreEqual(SpeechEntry.TextNotAnswering,rig.Host.StartPerio(place,0));
			Assert.IsTrue(rig.Host.IsPerioShown,"It stays, and says why.");
		}

		[TestMethod]
		public void LogOff_EndsIt_AndALateAnswerIsNotEntered() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			rig.Host.StartPerio(place,0);
			rig.LiveRecorder!.Speak();
			rig.LiveRecorder.Speak();
			rig.EndSignIn(8);
			Assert.IsFalse(place.Session.IsOn);
			string chart=place.Chart;
			Thread.Sleep(300);
			rig.Pump();
			Assert.AreEqual(chart,place.Chart);
			Assert.AreEqual(Tone.Ended,rig.ListTones.Last());
			rig.Host.PerioClosed(place,"The last words were not entered.");
			Assert.AreEqual(0,rig.Desk.ListMessages.Count,"Not over the log on window.");
		}

		[TestMethod]
		public void AWindowThatClosedOverTheLastWords_SaysSo() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			rig.Host.PerioClosed(place,"The last words were not entered.");
			Assert.AreEqual("The last words were not entered.",rig.Desk.ListMessages.Single());
		}
		#endregion On the screen

		#region The worn microphone
		///<summary>READS-CHART: the worn Perio button opened a window whose exams are still coming.</summary>
		private static FakePerioPlace PressForAnOpeningWindow(DictationHostRig rig) {
			rig.WearDevices();
			rig.Host.Start();
			FakePerioPlace place=new FakePerioPlace();
			rig.Desk.PerioOpened=place;
			rig.Press(DictationHostRig.ButtonPerio);//comes back at once: nothing waits on this thread
			Assert.AreEqual(1,rig.Desk.ListOpened.Count);
			Assert.AreEqual(0,rig.ListTones.Count,"Neither started nor refused yet.");
			return place;
		}

		[TestMethod]
		public void PerioOpening_StartsOnceTheExamsAreThere() {
			using DictationHostRig rig=new DictationHostRig();
			FakePerioPlace place=PressForAnOpeningWindow(rig);
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(19));
			place.Open(rig.Host);
			rig.Pump();
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			CollectionAssert.AreEqual(new[] { Tone.Started },rig.ListTones);
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(60));
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State,"The time of the wait is over with the wait.");
		}

		///<summary>No microphone opens long after the press; it is said, once, when the time is up and not when the exams come.</summary>
		[TestMethod]
		public void PerioOpening_ThatTakesTooLong_IsRefusedWithItsReason() {
			using DictationHostRig rig=new DictationHostRig();
			FakePerioPlace place=PressForAnOpeningWindow(rig);
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(20));
			rig.Pump();
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			Assert.AreEqual(DictationHost.TextPerioTooLong,rig.Desk.Window.Flow.StatusText);
			place.Open(rig.Host);
			rig.Pump();
			Assert.IsFalse(place.Session.IsOn);
			Assert.AreEqual(1,rig.ListTones.Count);
		}

		///<summary>The window closes, by the user or because another patient was selected.</summary>
		[TestMethod]
		public void PerioOpening_EndsAtOnce_WhenTheWindowCloses() {
			using DictationHostRig rig=new DictationHostRig();
			FakePerioPlace place=PressForAnOpeningWindow(rig);
			rig.Host.PerioOpeningClosed(new FakePerioPlace());
			Assert.AreEqual(0,rig.ListTones.Count,"Another window.");
			rig.Host.PerioOpeningClosed(place);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.Pump();
			Assert.AreEqual(1,rig.ListTones.Count,"Said once.");
		}

		[TestMethod]
		public void PerioOpening_NeverStartsForAnotherPatient() {
			using DictationHostRig rig=new DictationHostRig();
			FakePerioPlace place=PressForAnOpeningWindow(rig);
			rig.Desk.PatNumSelected=DictationRig.PatNum+1;
			place.Open(rig.Host);
			rig.Pump();
			Assert.IsFalse(place.Session.IsOn);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			Assert.AreEqual(DictationTexts.PressAgain,rig.Desk.Window.Flow.StatusText);
		}

		[TestMethod]
		public void PerioOpening_ButtonsPressedMeanwhile_AreHeard() {
			using DictationHostRig rig=new DictationHostRig();
			FakePerioPlace place=PressForAnOpeningWindow(rig);
			rig.Press(DictationHostRig.ButtonUndo);
			rig.Press(DictationHostRig.ButtonPause);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted,Tone.NotStarted },rig.ListTones,"Nothing to act on yet.");
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual(Tone.Ended,rig.ListTones.Last(),"The same button ends the start.");
			place.Open(rig.Host);
			rig.Pump();
			Assert.IsFalse(place.Session.IsOn);
			Assert.AreEqual(3,rig.ListTones.Count);
		}

		[TestMethod]
		public void PerioOpening_AnotherProvidersButton_IsRefused_AndTheStartGoesOn() {
			using DictationHostRig rig=new DictationHostRig();
			SpeechDevice speechDevice=new SpeechDevice { DeviceKey="usb:other",Name="Other buttons",Kind=DictationDevices.KindButtons,ProvNum=5 };
			speechDevice.Buttons.Add(new SpeechDeviceButton { Button=DictationHostRig.ButtonPerio,Action=SpeechButtonActions.Perio });
			rig.Rig.Fake.ListDevices.Add(speechDevice);
			FakePerioPlace place=PressForAnOpeningWindow(rig);
			rig.Buttons.Press("usb:other",DictationHostRig.ButtonPerio);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			Assert.AreEqual(DictationButtons.TextOtherProvider,rig.Desk.Window.Flow.StatusText);
			place.Open(rig.Host);
			rig.Pump();
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
		}

		///<summary>The last mode asked for is the one that starts.</summary>
		[TestMethod]
		public void PerioOpening_AnotherModesButton_StartsThatOne() {
			using DictationHostRig rig=new DictationHostRig();
			FakePerioPlace place=PressForAnOpeningWindow(rig);
			rig.Records.VisitNote=DictationHostRig.GroupNote(777);
			rig.Desk.PlaceOpened=new FakeNotePlace(DictationHostRig.GroupNote(777));
			rig.Press(DictationHostRig.ButtonNote);
			place.Open(rig.Host);
			rig.Pump();
			Assert.IsFalse(place.Session.IsOn);
			Assert.IsTrue(rig.Desk.Window.Flow.MustAskOnClose,"The note is recorded.");
		}

		[TestMethod]
		public void PerioOpening_EndsWithTheSignIn() {
			using DictationHostRig rig=new DictationHostRig();
			FakePerioPlace place=PressForAnOpeningWindow(rig);
			rig.Host.Stop();
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(60));
			rig.Pump();
			Assert.AreEqual(0,rig.ListTones.Count);
			Assert.IsFalse(rig.Host.IsPerioOn(place));
		}

		///<summary>Pressed from another module, or right after the patient was chosen: the Chart is on the screen, and its patient is still being loaded.</summary>
		private static FakePerioPlace PressWhileTheChartLoads(DictationHostRig rig) {
			rig.WearDevices();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			rig.Desk.PerioOpened=null;
			rig.Desk.ChartState=DictationChartState.OnTheWay;
			rig.Press(DictationHostRig.ButtonPerio);
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(5));
			rig.Pump();
			Assert.AreEqual(1,rig.Desk.ListOpened.Count,"The Chart is asked for once.");
			Assert.AreEqual(0,rig.ListTones.Count,"Neither started nor refused yet.");
			Assert.AreEqual(0,rig.Desk.ListWindows.Count);
			return place;
		}

		[TestMethod]
		public void ChartOnTheWay_PerioStartsOnceItIsShown_AndAfterItsPopup() {
			using DictationHostRig rig=new DictationHostRig();
			FakePerioPlace place=PressWhileTheChartLoads(rig);
			rig.Press(DictationHostRig.ButtonUndo);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones,"There is nothing to undo yet.");
			rig.ListTones.Clear();
			rig.Desk.ChartState=DictationChartState.Shown;
			rig.Desk.PerioOpened=place;
			rig.Desk.TitleBlocking="\"Pop-up\"";
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.Pump();
			Assert.IsFalse(place.Session.IsOn);
			rig.Desk.TitleBlocking="";
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(1));
			WaitFor(rig,() => place.Session.State==PerioVoiceState.Listening,"The press goes on by itself.");
			Assert.AreEqual(2,rig.Desk.ListOpened.Count);
			CollectionAssert.AreEqual(new[] { Tone.Started },rig.ListTones);
		}

		[TestMethod]
		public void ChartOnTheWay_AnotherPatientOrTooLongOrTheSameButton_StartsNothing() {
			using(DictationHostRig rig=new DictationHostRig()) {
				FakePerioPlace place=PressWhileTheChartLoads(rig);
				rig.Desk.PatNumSelected=99;
				rig.Desk.ChartState=DictationChartState.Shown;//of the other one
				rig.Desk.PerioOpened=place;
				rig.Rig.Clock.Advance(TimeSpan.FromSeconds(30));
				rig.Pump();
				Assert.AreEqual(DictationHost.TextChartLeft,rig.Desk.Window.Flow.StatusText);
				CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
				Assert.AreEqual(1,rig.Desk.ListOpened.Count);
				Assert.IsFalse(place.Session.IsOn);
			}
			using(DictationHostRig rig=new DictationHostRig()) {
				PressWhileTheChartLoads(rig);
				rig.Rig.Clock.Advance(TimeSpan.FromSeconds(20));
				rig.Pump();
				Assert.AreEqual(DictationHost.TextChartTooLong,rig.Desk.Window.Flow.StatusText);
				CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			}
			using(DictationHostRig rig=new DictationHostRig()) {
				FakePerioPlace place=PressWhileTheChartLoads(rig);
				rig.Press(DictationHostRig.ButtonPerio);
				CollectionAssert.AreEqual(new[] { Tone.Ended },rig.ListTones);
				rig.Desk.ChartState=DictationChartState.Shown;
				rig.Desk.PerioOpened=place;
				rig.Rig.Clock.Advance(TimeSpan.FromSeconds(30));
				rig.Pump();
				Assert.AreEqual(1,rig.Desk.ListOpened.Count);
				Assert.IsFalse(place.Session.IsOn);
			}
			using(DictationHostRig rig=new DictationHostRig()) {
				PressWhileTheChartLoads(rig);
				rig.Host.Stop();
				rig.Rig.Clock.Advance(TimeSpan.FromSeconds(30));
				rig.Pump();
				Assert.AreEqual(0,rig.ListTones.Count,"After a log off nothing is said.");
				Assert.AreEqual(1,rig.Desk.ListOpened.Count);
			}
		}

		[TestMethod]
		public void ChartOnTheWay_TreatmentAndObservationsWaitToo() {
			foreach(string button in new[] { DictationHostRig.ButtonTreatment,DictationHostRig.ButtonObservations }) {
				using DictationHostRig rig=new DictationHostRig();
				rig.WearDevices();
				rig.Host.Start();
				rig.Desk.ChartState=DictationChartState.OnTheWay;
				rig.Press(button);
				rig.Rig.Clock.Advance(TimeSpan.FromSeconds(1));
				rig.Pump();
				Assert.AreEqual(0,rig.ListTones.Count,button);
				Assert.AreEqual(1,rig.Desk.ListOpened.Count,button);
				rig.Desk.ChartState=DictationChartState.Shown;
				rig.Rig.Clock.Advance(TimeSpan.FromSeconds(1));
				rig.Pump();
				Assert.AreEqual(2,rig.Desk.ListOpened.Count,button+": it goes on.");
				Assert.AreEqual(DictationHost.TextObservationsNotOpened,rig.Desk.Window.Flow.StatusText,"What the Chart then says is said as before.");
			}
		}

		[TestMethod]
		public void Perio_OpensTheSelectedPatientsChart_AndEndsWithTheSameButton() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual("perio "+DictationRig.PatNum,rig.Desk.ListOpened.Single());
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			rig.Press(DictationHostRig.ButtonPause);
			Assert.AreEqual(PerioVoiceState.Paused,place.Session.State);
			Assert.IsTrue(rig.LiveRecorder!.IsPaused);
			rig.Press(DictationHostRig.ButtonPause);
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			rig.Press(DictationHostRig.ButtonUndo);
			Assert.AreEqual("Nothing to undo.",place.Session.NoticeText);
			rig.Press(DictationHostRig.ButtonPerio);
			WaitFor(rig,() => !place.Session.IsOn,"The same button ends it.");
			Assert.AreEqual(Tone.Ended,rig.ListTones.Last());
			rig.ListTones.Clear();
			rig.Press(DictationHostRig.ButtonUndo);
			Assert.AreEqual(0,rig.ListTones.Count,"With nothing under way it does nothing.");
		}

		[TestMethod]
		public void Perio_ThatCannotStart_SaysWhyWhereTheOperatorLooks() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual(DictationHost.TextPerioNotOpened,rig.Desk.Window.Flow.StatusText);
			FakePerioPlace place=OpenPerio(rig);
			place.PatNum=99;
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.IsFalse(place.Session.IsOn,"Another patient's chart is not charted in.");
			place.PatNum=DictationRig.PatNum;
			place.Question="The exam selected is of 1/5/2026, not today's.";
			rig.ListTones.Clear();
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.IsFalse(place.Session.IsOn);
			Assert.AreEqual(place.Question,place.NoticeShown);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			place.Question="";
			Assert.AreEqual("",rig.Host.StartPerioAgain(place));
			Assert.AreEqual("{worn}",rig.LiveRecorder!.DeviceId,"With the microphone of the one who pressed");
			using Form form=new Form();
			rig.Host.StopPerio(place);
			WaitFor(rig,() => !place.Session.IsOn,"Stopped.");
			rig.Desk.FormBlocking=form;
			rig.Desk.TitleBlocking="\"Edit Payment\"";
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual("Finish \"Edit Payment\" first.",rig.Desk.Window.Flow.StatusText);
		}

		[TestMethod]
		public void Perio_WithNoExamOfToday_AddsOne_WithAToneOfItsOwn() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			place.HasExamToday=false;
			place.Question="The exam selected is of 1/5/2026, not today's.";
			//On the screen it asks.
			Assert.AreEqual(place.Question,rig.Host.StartPerio(place,0));
			Assert.AreEqual(0,place.CountAdded);
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual(1,place.CountAdded);
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			CollectionAssert.AreEqual(new[] { Tone.StartedInNewExam },rig.ListTones);
			place.Question="";
			rig.Press(DictationHostRig.ButtonPerio);
			WaitFor(rig,() => !place.Session.IsOn,"The same button ends it.");
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual(1,place.CountAdded,"There is one of today now.");
			CollectionAssert.AreEqual(new[] { Tone.StartedInNewExam,Tone.Ended,Tone.Started },rig.ListTones);
		}

		[TestMethod]
		public void Perio_PressedTwice_NeverAddsTwo() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			place.HasExamToday=false;
			//While the microphones are looked for: the second is the same finger's, or ends the start before anything was added.
			rig.Rig.IsHeld=true;
			rig.Press(DictationHostRig.ButtonPerio);
			rig.Press(DictationHostRig.ButtonPerio);
			rig.Rig.QueueHeld.Dequeue()();
			Assert.IsTrue(rig.Host.IsPerioOn(place),"Its microphone is being found.");
			rig.Press(DictationHostRig.ButtonPerio);
			rig.Rig.IsHeld=false;
			while(rig.Rig.QueueHeld.Count>0) {
				rig.Rig.QueueHeld.Dequeue()();
			}
			Assert.AreEqual(0,place.CountAdded);
			Assert.IsFalse(place.Session.IsOn);
			//While a slow database adds the exam: it is added once, and the second press has ended the start.
			place.ActionWhileAdding=() => rig.Press(DictationHostRig.ButtonPerio);
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual(1,place.CountAdded);
			Assert.IsFalse(place.Session.IsOn || rig.Host.IsPerioOn(place));
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual(1,place.CountAdded);
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
		}

		[TestMethod]
		public void Perio_ThatCannotStartOrAdd_LeavesNoExam_AndSaysWhy() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			place.HasExamToday=false;
			place.ProblemAdding="The exam selected is of 1/5/2026, not today's.";
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.IsFalse(place.Session.IsOn || rig.Host.IsPerioOn(place));
			Assert.AreEqual(place.ProblemAdding,place.NoticeShown);
			CollectionAssert.AreEqual(new[] { Tone.NotStarted },rig.ListTones);
			place.ProblemAdding="";
			rig.Setup=SpeechSetup.ForTests(rig.Rig.MakeFolder(),isAnswering:false);
			rig.Host.ReadSetupAgain();
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreEqual(0,place.CountAdded,"Nothing could listen, so nothing was added.");
		}

		///<summary>Owner, 2026-12-21: "No beep". What is not entered is on the screen only.</summary>
		[TestMethod]
		public void APhraseNotEntered_MakesNoSound() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			rig.Host.StartPerio(place,0);
			rig.LiveRecorder!.Speak();//in the time of the tone
			foreach((string code,string text) in new[] { ("","how was your weekend"),("","tooth 40 facial 3 2 3"),("phrase_timeout",""),("transcriber_busy","") }) {
				rig.Rig.Fake.PhraseCode=code;
				rig.Rig.Fake.PhraseText=text;
				rig.LiveRecorder.Speak();
				WaitFor(rig,() => !place.Session.HasUnanswered(),code+text);
				Assert.IsFalse(place.Session.IsLastEntered,code+text);
				Assert.AreEqual(PerioVoiceState.Listening,place.Session.State,code+text);
			}
			Assert.AreEqual("",place.Chart);
			CollectionAssert.AreEqual(new[] { Tone.Started },rig.ListTones);
		}

		[TestMethod]
		public void PausesItself_AfterThisComputersMinutes_ReadAtTheStart() {
			using DictationHostRig rig=new DictationHostRig();
			rig.Computer.PerioPauseMinutes=2;
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			rig.Host.StartPerio(place,0);
			rig.Computer.PerioPauseMinutes=0;//saved while it listens: for the next start
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(119));
			place.Session.Tick();
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			rig.Rig.Clock.Advance(TimeSpan.FromSeconds(1));
			place.Session.Tick();
			Assert.AreEqual(PerioVoiceState.Paused,place.Session.State);
			Assert.AreEqual("Paused: nothing was charted for 2 minutes.",place.Session.NoticeText);
			rig.Host.StopPerio(place);
			WaitFor(rig,() => !place.Session.IsOn,"Stopped.");
			rig.Host.StartPerio(place,0);
			rig.Rig.Clock.Advance(TimeSpan.FromHours(3));
			place.Session.Tick();
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State,"0 is never.");
		}

		[TestMethod]
		public void NoteAndPerio_EachEndsTheOther() {
			using DictationHostRig rig=new DictationHostRig();
			rig.WearDevices();
			rig.Records.VisitNote=DictationHostRig.GroupNote();
			rig.Desk.PlaceOpened=new FakeNotePlace(null);
			rig.Host.Start();
			FakePerioPlace place=OpenPerio(rig);
			rig.Press(DictationHostRig.ButtonNote);
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State);
			rig.Press(DictationHostRig.ButtonPerio);
			Assert.AreNotEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State,"The note is sent.");
			Assert.AreEqual(1,rig.Rig.Fake.ListJobs.Count);
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
			rig.Press(DictationHostRig.ButtonNote);
			WaitFor(rig,() => !place.Session.IsOn,"Perio ends.");
			Assert.AreEqual(DictationFlowState.Recording,rig.Desk.Window.Flow.State,"And the note is recorded.");
			//A press refused while charting is told in the Perio Chart, which goes on.
			rig.Press(DictationHostRig.ButtonPerio);
			WaitFor(rig,() => place.Session.State==PerioVoiceState.Listening,"Perio again.");
			rig.Desk.TitleBlocking="\"Edit Payment\"";
			rig.Press(DictationHostRig.ButtonTreatment);
			Assert.AreEqual("Finish \"Edit Payment\" first.",place.NoticeShown);
			Assert.AreEqual(PerioVoiceState.Listening,place.Session.State);
		}
		#endregion The worn microphone
	}
}
