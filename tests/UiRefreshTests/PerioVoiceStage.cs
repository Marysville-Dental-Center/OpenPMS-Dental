// SCRIBE-5b: what the Perio Chart's voice charting is shown and tested with, without a microphone, an API or a main window: a host whose microphone gives sound
// when the test asks, and whose transcription computer answers with the words the test gives. The window and everything between are the program's own. For the
// gallery (PerioVoiceGallery) and the window's tests (tests/FB2Tests/PerioVoiceWindowTests.cs, which compiles this file too).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace UiRefreshTests {
	///<summary>A host whose microphone gives sound when the picture asks, and whose transcription computer answers with the words the picture gives.</summary>
	internal sealed class PerioVoiceStage:IDictationDesk,IDictationMicrophones,IDictationButtonSource,IDisposable {
		private readonly ConcurrentQueue<Action> _queueWindow=new ConcurrentQueue<Action>();
		private readonly ConcurrentQueue<string> _queueTexts=new ConcurrentQueue<string>();
		private readonly ManualResetEventSlim _manualResetEventAnswers=new ManualResetEventSlim(true);
		private readonly StageClock _stageClock=new StageClock();
		private StageRecorder? _stageRecorder;
		public DictationHost Host { get; }
		///<summary>The outbox's, of this stage alone: a job noted there is not known on another computer.</summary>
		private readonly string _folder=Path.Combine(Path.GetTempPath(),"OpmsVoiceStage"+Guid.NewGuid().ToString("N"));
		public List<string> ListLog { get; }=new List<string>();
		public Action? ActionSpoken { get; private set; }

		public PerioVoiceStage() {
			SpeechSetup speechSetup=SpeechSetup.ForTests(DictationFolder.ForTests(@"\\files.example.com\dictation"),hasTranscriber:false,hasDevices:false);
			Func<ApiSession> funcSession=() => throw new InvalidOperationException("The gallery asks no API.");
			Host=new DictationHost(new DictationHostParts(() => funcSession,new DictationRecords(),this,this,
				() => throw new InvalidOperationException("The gallery records nothing."),(x,y) => speechSetup,
				() => new DictationOutbox(_folder,"api.example.com",1,TimeProvider.System,x => { }))
			{
				FuncUser=() => (1,0),ActionBackground=x => x(),ActionInvoke=_queueWindow.Enqueue,ActionLog=ListLog.Add,TimeProvider=_stageClock,
				FuncReadComputer=() => new DictationComputerSettings { AreTonesOn=false },
				FuncLiveRecorder=() => _stageRecorder=new StageRecorder(),
				ActionSay=(x,actionDone) => ActionSpoken=actionDone,
				FuncTranscribe=(spokenPhrase,prompt,cancellationToken) => {
					string text=_queueTexts.TryDequeue(out string? textNext) ? textNext : "";
					_manualResetEventAnswers.Wait(cancellationToken);
					return text=="(offline)" ? PhraseAnswer.FromErrorCode("transcriber_offline") : text=="(lost)" ? PhraseAnswer.FromErrorCode("phrase_timeout")
						: PhraseAnswer.FromText(text);
				},
			},this);
			Host.Start();
			Pump(() => Host.IsPerioShown);
		}

		public void Pump(Func<bool> funcIsDone) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(true) {
				while(_queueWindow.TryDequeue(out Action? action)) {
					action();
				}
				if(funcIsDone()) {
					return;
				}
				if(stopwatch.Elapsed>TimeSpan.FromSeconds(20)) {
					throw new TimeoutException("The state did not come. "+string.Join("; ",ListLog));
				}
				Thread.Sleep(1);
			}
		}

		public void Start(FormPerio formPerio) {
			Press(formPerio,"butVoice");
			Pump(() => GetSession(formPerio).State!=PerioVoiceState.Starting && (GetSession(formPerio).IsOn || !Host.IsPerioOn(formPerio)));
		}

		///<summary>As the host does for the worn Perio button, once the chart is open.</summary>
		public void PressWorn(FormPerio formPerio) {
			string problem=Host.StartPerio(formPerio,1,canAddExam:true);
			if(problem!="") {
				((IPerioVoicePlace)formPerio).Notice(problem);
			}
		}

		public void StartWorn(FormPerio formPerio) {
			PressWorn(formPerio);
			Pump(() => GetSession(formPerio).State!=PerioVoiceState.Starting && (GetSession(formPerio).IsOn || !Host.IsPerioOn(formPerio)));
		}

		public static PerioVoiceSession GetSession(FormPerio formPerio) {
			return ((IPerioVoicePlace)formPerio).Session;
		}

		public static void Press(FormPerio formPerio,string nameButton) {
			MethodInfo methodInfo=typeof(FormPerio).GetMethod(nameButton+"_Click",BindingFlags.Instance|BindingFlags.NonPublic)!;
			methodInfo.Invoke(formPerio,new object?[] { null,EventArgs.Empty });
		}

		public void Say(FormPerio formPerio,params string[] arrayTexts) {
			foreach(string text in arrayTexts) {
				_queueTexts.Enqueue(text);
				_stageRecorder!.Speak();
				Pump(() => !GetSession(formPerio).HasUnanswered());
			}
		}

		///<summary>Said, and its answer does not come for so long.</summary>
		public void SayAndWait(FormPerio formPerio,string text,double seconds) {
			_manualResetEventAnswers.Reset();
			_queueTexts.Enqueue(text);
			_stageRecorder!.Speak();
			Thread.Sleep(100);
			_stageClock.Add(seconds);
			GetSession(formPerio).Tick();
		}

		///<summary>Said, and its answer waits for Answer.</summary>
		public void SayAndHold(string text) {
			_manualResetEventAnswers.Reset();
			_queueTexts.Enqueue(text);
			_stageRecorder!.Speak();
		}

		///<summary>Said, with something done in the middle of it.</summary>
		public void SayAcross(FormPerio formPerio,string text,Action action) {
			_queueTexts.Enqueue(text);
			_stageRecorder!.SpeakAcross(action);
			Pump(() => !GetSession(formPerio).HasUnanswered());
		}

		public void Answer() {
			_manualResetEventAnswers.Set();
		}

		///<summary>For any window: a phrase is said, and answered with this text.</summary>
		public void Speak(string text) {
			_queueTexts.Enqueue(text);
			_stageRecorder!.Speak();
		}

		///<summary>For any window: said, and its answer does not come for so long.</summary>
		public void SpeakAndWait(string text,LiveVoiceSession liveVoiceSession,double seconds) {
			_manualResetEventAnswers.Reset();
			Speak(text);
			Thread.Sleep(100);
			_stageClock.Add(seconds);
			liveVoiceSession.Tick();
		}

		public void PassTime(double seconds) {
			_stageClock.Add(seconds);
		}

		public void PassTime(FormPerio formPerio,double seconds) {
			_stageClock.Add(seconds);
			GetSession(formPerio).Tick();
			Pump(() => true);
		}

		public void ShowLevel(FormPerio formPerio) {
			((PerioVoicePanel)typeof(FormPerio).GetField("_perioVoicePanel",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formPerio)!).ShowLevel(0.35f);
		}

		public void Dispose() {
			_manualResetEventAnswers.Set();
			Host.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,recursive:true);
			}
		}

		private sealed class StageClock:TimeProvider {
			private long _ticks;
			public void Add(double seconds) {
				Interlocked.Add(ref _ticks,(long)(seconds*TimeSpan.TicksPerSecond));
			}
			public override long TimestampFrequency => TimeSpan.TicksPerSecond;
			public override long GetTimestamp() => Interlocked.Read(ref _ticks);
			public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026,12,21,16,0,0,TimeSpan.Zero).AddTicks(GetTimestamp());
		}

		private sealed class StageRecorder:IDictationRecorder {
			public event Action<float>? LevelChanged;
			public event Action<short[]>? SamplesRecorded;
			public event Action<DictationRecording>? EndedEarly { add { } remove { } }
			public TimeSpan Elapsed => TimeSpan.Zero;
			public bool IsRecording => true;
			public bool IsPaused { get; private set; }
			public string Start(string deviceId,string filePath) => "";
			///<summary>A moment of quiet, a third of a second of speech, and the quiet that ends it.</summary>
			public void Speak() {
				LevelChanged?.Invoke(0.35f);
				SamplesRecorded?.Invoke(new short[PhraseCutter.SAMPLE_RATE/5]);
				SamplesRecorded?.Invoke(Enumerable.Range(0,PhraseCutter.SAMPLE_RATE/3).Select(x => (short)(x%2==0 ? 9000 : -9000)).ToArray());
				SamplesRecorded?.Invoke(new short[PhraseCutter.SAMPLE_RATE]);
			}
			public void SpeakAcross(Action action) {
				short[] samples=Enumerable.Range(0,PhraseCutter.SAMPLE_RATE/3).Select(x => (short)(x%2==0 ? 9000 : -9000)).ToArray();
				SamplesRecorded?.Invoke(new short[PhraseCutter.SAMPLE_RATE/5]);
				SamplesRecorded?.Invoke(samples);
				action();
				SamplesRecorded?.Invoke(samples);
				SamplesRecorded?.Invoke(new short[PhraseCutter.SAMPLE_RATE]);
			}
			public void Pause() => IsPaused=true;
			public void Resume() => IsPaused=false;
			public DictationRecording Stop() => new DictationRecording { End=DictationRecorderEnd.Stopped };
			public void Cancel() { }
			public void Dispose() { }
		}

		#region No main window
		public event Action<DictationButtonPress>? Pressed { add { } remove { } }
		public long PatNumSelected => 0;
		public Form? GetBlockingWindow(out string title) {
			title="";
			return null;
		}
		public Form? GetActiveWindow() => null;
		public IDictationWindow OpenWindow(DictationWindowOptions dictationWindowOptions) => throw new InvalidOperationException("The gallery opens no window.");
		public void SetToolbar(string text) { }
		public List<string> ListMessages { get; }=new List<string>();
		public void ShowMessage(string text) => ListMessages.Add(text);
		public void OpenPatientChart(long patNum) { }
		public string PrepareNote(DictationTarget dictationTarget) => "";
		public bool OpenNote(DictationTarget dictationTarget,DictationOpenAs dictationOpenAs,Action<IDictationNotePlace> actionShown,Form? formOwner=null) => false;
		public bool OpenNewNote(DictationProcedure dictationProcedure,Action<IDictationNotePlace> actionShown,Form? formOwner) => false;
		public AutoNote? PickTemplate(Form? formOwner) {
			return null;
		}

		public IPerioVoicePlace? OpenPerioChart(long patNum) => null;
		///<summary>SCRIBE-2b: the Chart, for its Dictation tab (ObservationStage).</summary>
		public IObservationPlace? ObservationPlace { get; set; }
		public IObservationPlace? OpenObservations(long patNum) => ObservationPlace;
		public void ShowMyDictations(MyDictationsUi myDictationsUi) { }
		public void RefreshMyDictations() { }
		public void CloseMyDictations() { }
		public List<DictationMicrophone> GetMicrophones() => new List<DictationMicrophone>();
		public void SetDevices(IReadOnlyCollection<string>? deviceKeys) { }
		#endregion No main window
	}
}
