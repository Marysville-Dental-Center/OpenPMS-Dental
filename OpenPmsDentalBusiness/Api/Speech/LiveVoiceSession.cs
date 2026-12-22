// SCRIBE-5b and SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 1; docs/port-notes/SCRIBE-5b.md, SCRIBE-2b.md): what charting by voice, live, is made of in
// every window that has it: the microphone's samples cut into phrases, sent one after another to the transcription computer, and their texts given back in the order they
// were spoken; start, pause, end, and buttons done in their order with what was said before them. What is read out of a phrase is the window's own session
// (PerioVoiceSession, ObservationSession). An answer of a recording that ended is dropped, and words that will never be answered are told to the session as lost.
// The sound of a phrase is in memory only. What is said is patient data: it is in HeardLast and in what the session makes of it, never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	using Task=System.Threading.Tasks.Task;//OpenPmsDentalBusiness has a Task of its own, the one staff do

	///<summary>What a session works with, whatever it charts.</summary>
	public class LiveVoiceOptions {
		///<summary>Makes a recorder that writes no file.</summary>
		public Func<IDictationRecorder> FuncRecorder { get; }
		///<summary>Transcribes one phrase with a prompt, waiting for it, on a background thread (SpeechClient.TranscribePhrase).</summary>
		public Func<SpokenPhrase,string,CancellationToken,PhraseAnswer> FuncTranscribe { get; }
		///<summary>The transcription computer's state, or null when the API does not tell; asked in the background before each start.</summary>
		public Func<SpeechTranscriber?> FuncReadTranscriber { get; set; }=() => null;
		public ToothNumberingNomenclature Numbering { get; set; }
		///<summary>How long the tone at MicrophoneOpened plays; zero without one.</summary>
		public Func<TimeSpan> FuncToneTime { get; set; }=() => TimeSpan.Zero;
		///<summary>Asked at each start: after so long with nothing entered and no button it pauses itself, so that a microphone forgotten in the room is
		///closed; zero for never.</summary>
		public Func<TimeSpan> FuncIdleTime { get; set; }=() => TimeSpan.FromMinutes(DictationComputerSettings.DefaultPerioPauseMinutes);
		///<summary>The user speaks: they use the program, as with a key or the mouse. On the window's thread.</summary>
		public Action ActionActivity { get; set; }=() => { };
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;
		public Action<Action> ActionBackground { get; set; }=x => Task.Run(x);
		///<summary>Runs a result on the window's thread, later and in order (Control.BeginInvoke).</summary>
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;
		public PhraseCutterOptions Cutter { get; set; }=new PhraseCutterOptions();
		public PhraseQueueOptions Queue { get; set; }=new PhraseQueueOptions();

		public LiveVoiceOptions(Func<IDictationRecorder> funcRecorder,Func<SpokenPhrase,string,CancellationToken,PhraseAnswer> funcTranscribe) {
			FuncRecorder=funcRecorder;
			FuncTranscribe=funcTranscribe;
		}
	}

	///<summary>One window's charting by voice, for as long as the window is open. Every public member is used on the window's thread.</summary>
	public abstract class LiveVoiceSession:IDisposable {
		///<summary>What the microphone may not have given yet when the operator clicks: 100 ms.</summary>
		private const int SamplesLate=PhraseCutter.SAMPLE_RATE/10;
		///<summary>A louder floor than this, from the use before, could hide the first word (dB below full scale).</summary>
		private const double FloorAtStartMax=-40;
		///<summary>After Pause the recorder still gives what it held.</summary>
		private static readonly TimeSpan _timeSpanFlush=TimeSpan.FromMilliseconds(300);
		///<summary>After the program spoke, its last sound is let go by.</summary>
		private static readonly TimeSpan _timeSpanEcho=TimeSpan.FromMilliseconds(300);
		private static readonly TimeSpan _timeSpanNoSound=TimeSpan.FromSeconds(5);
		private readonly LiveVoiceOptions _liveOptions;
		private readonly double _floorAtStart;
		private readonly List<Held> _listHeld=new List<Held>();
		private Recording? _recording;
		private double? _floorLast;
		private DateTimeOffset _dateTimeEntered;
		///<summary>LiveVoiceOptions.FuncIdleTime, as it was at the start.</summary>
		private TimeSpan _timeSpanIdle;
		private DateTimeOffset? _dateTimeFlush;
		private DateTimeOffset? _dateTimeResume;
		private bool _isDisposed;
		private string _viewDrawn="";

		private protected LiveVoiceSession(LiveVoiceOptions liveVoiceOptions) {
			_liveOptions=liveVoiceOptions;
			_floorAtStart=liveVoiceOptions.Cutter.FloorAtStart;
		}

		///<summary>Something to show changed.</summary>
		public event Action? Changed;
		///<summary>It ended, or did not start: EndText says why, "" when it was asked for.</summary>
		public event Action? Ended;
		///<summary>The microphone is open, at the start and again after the program spoke: the time for a tone.</summary>
		public event Action? MicrophoneOpened;

		#region What the window shows
		public PerioVoiceState State { get; private protected set; }
		///<summary>Why it is off, "" when that was asked for.</summary>
		public string EndText { get; private set; }="";
		///<summary>The words of the last phrase, "" for one without.</summary>
		public string HeardLast { get; private protected set; }="";
		///<summary>Whether the last phrase was entered.</summary>
		public bool IsLastEntered { get; private protected set; }
		///<summary>Why the last phrase, or button, was not done; "" when it was.</summary>
		public string NoticeText { get; private protected set; }="";

		public bool IsOn {
			get {
				return State!=PerioVoiceState.Off;
			}
		}

		public ToothNumberingNomenclature Numbering {
			get {
				return _liveOptions.Numbering;
			}
		}

		///<summary>A button waits for the words before it.</summary>
		public bool IsButtonWaiting {
			get {
				return _listHeld.Count>0;
			}
		}

		///<summary>How far the text is behind the speaker, when that is worth saying; zero otherwise.</summary>
		public TimeSpan Slow {
			get {
				PhraseQueue? phraseQueue=_recording?.Queue;
				return phraseQueue!=null && phraseQueue.IsSlow ? phraseQueue.Behind : TimeSpan.Zero;
			}
		}

		///<summary>The microphone's level, 0 to 1; 0 while it is closed.</summary>
		public float Level {
			get {
				return _recording!=null && State==PerioVoiceState.Listening ? _recording.Level : 0;
			}
		}

		public bool HasNoSound {
			get {
				return _recording!=null && State==PerioVoiceState.Listening && _liveOptions.TimeProvider.GetUtcNow()-_recording.DateTimeSound>_timeSpanNoSound;
			}
		}
		#endregion What the window shows

		#region The window's own session
		///<summary>The words phrases are transcribed with. Nothing of the patient's.</summary>
		private protected abstract string Prompt { get; }

		///<summary>What is said when the program could not go on.</summary>
		private protected abstract string TextFailed { get; }

		///<summary>Why it cannot start, "" when it can; called first in Start.</summary>
		private protected virtual string PrepareStart() {
			return "";
		}

		///<summary>The microphone is open; nothing was heard yet.</summary>
		private protected abstract void OnStarted();

		///<summary>Resume was asked for.</summary>
		private protected virtual void OnResuming() {
		}

		///<summary>Before an answer, and the buttons held until it, are done.</summary>
		private protected virtual void BeforeHeard() {
		}

		///<summary>A phrase's answer, in its order. end: where its last words ended, in the recording's samples.</summary>
		private protected abstract void ReadPhrase(PhraseHeard phraseHeard,long end);

		///<summary>Every phrase is answered and nothing more comes.</summary>
		private protected abstract void OnFinished();

		///<summary>Words that were spoken will never be answered.</summary>
		private protected abstract void OnWordsLost();

		///<summary>It is off.</summary>
		private protected virtual void OnEnded() {
		}

		///<summary>Whether time without anything entered counts now.</summary>
		private protected virtual bool IsIdleCounted {
			get {
				return State==PerioVoiceState.Listening;
			}
		}

		///<summary>It is about to pause itself.</summary>
		private protected virtual void OnIdle() {
		}

		///<summary>A few times a second while it is on. timeSpanQuiet: for so long nobody spoke and nothing waited for its text.</summary>
		private protected virtual void OnTick(TimeSpan timeSpanQuiet) {
		}

		private protected bool IsRecording {
			get {
				return _recording!=null;
			}
		}

		///<summary>The quiet that is kept around a phrase, in samples.</summary>
		private protected long SamplesKept {
			get {
				return (long)(_liveOptions.Cutter.Kept.TotalSeconds*PhraseCutter.SAMPLE_RATE);
			}
		}

		///<summary>Something was entered, or the operator did something: the time without anything begins again.</summary>
		private protected void NoteEntered() {
			_dateTimeEntered=_liveOptions.TimeProvider.GetUtcNow();
		}

		private protected void Log(string text) {
			_liveOptions.ActionLog(text);
		}
		#endregion The window's own session

		#region Start, pause, end
		///<summary>Opens the microphone (deviceId "" is Windows' default) once the transcription computer says it can work. State says how it went.</summary>
		public void Start(string deviceId) {
			if(_isDisposed || State!=PerioVoiceState.Off) {
				return;
			}
			NoticeText="";
			HeardLast="";
			string problem=PrepareStart();
			if(problem!="") {
				End(problem);
				return;
			}
			_timeSpanIdle=_liveOptions.FuncIdleTime();
			Recording recording=new Recording();
			recording.Cutter=CreateCutter();
			recording.SamplesToDrop=int.MaxValue;//until State says that it listens
			recording.Queue=new PhraseQueue((x,y) => Task.Run(() => Transcribe(x,y),y),x => _liveOptions.ActionInvoke(() => Heard(recording,x)),
				x => _liveOptions.ActionInvoke(() => QueueEnded(recording,x)),_liveOptions.Queue,_liveOptions.TimeProvider);
			_recording=recording;
			State=PerioVoiceState.Starting;
			EndText="";
			_liveOptions.ActionBackground(() => {
				string problemStart=Open(recording,deviceId);
				_liveOptions.ActionInvoke(() => Started(recording,problemStart));
			});
			RaiseChanged();
		}

		///<summary>In the background: "" when the microphone is open.</summary>
		private string Open(Recording recording,string deviceId) {
			try {
				string problem=PerioVoiceTexts.GetTranscriberProblem(ReadTranscriber());
				if(problem!="") {
					return problem;
				}
				IDictationRecorder dictationRecorder=_liveOptions.FuncRecorder();
				dictationRecorder.SamplesRecorded+=x => AddSamples(recording,x);
				dictationRecorder.LevelChanged+=x => AddLevel(recording,x);
				dictationRecorder.EndedEarly+=x => _liveOptions.ActionInvoke(() => MicrophoneLost(recording));
				lock(recording.Lock) {
					recording.Recorder=dictationRecorder;
				}
				return dictationRecorder.Start(deviceId,"");//"": no file, nothing said is ever on a disk
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log("Voice charting did not start: "+ex.GetType().Name);
				return PerioVoiceTexts.MicrophoneFailed;
			}
		}

		private SpeechTranscriber? ReadTranscriber() {
			try {
				return _liveOptions.FuncReadTranscriber();
			}
			catch(ApiException ex) {
				Log("Voice charting: the transcription computer's state could not be read: "+ex.ToLogLine());
				return null;//the first phrase tells
			}
		}

		private void Started(Recording recording,string problem) {
			if(!ReferenceEquals(recording,_recording)) {
				Release(recording);//ended, or the window closed, meanwhile
				return;
			}
			if(problem!="") {
				End(problem);
				return;
			}
			OnStarted();
			NoteEntered();
			recording.DateTimeSound=_dateTimeEntered;
			State=PerioVoiceState.Listening;
			DropTone();
			RaiseChanged();
			MicrophoneOpened?.Invoke();
		}

		///<summary>What the microphone gives while the program's own tone plays is let go by: it would be a phrase without words, which ends the trust.</summary>
		private void DropTone() {
			lock(_recording!.Lock) {
				_recording.SamplesToDrop=(int)(_liveOptions.FuncToneTime().TotalSeconds*PhraseCutter.SAMPLE_RATE);
			}
		}

		///<summary>Closes the microphone until Resume; what was said before is still entered.</summary>
		public void Pause() {
			if(State!=PerioVoiceState.Listening) {
				return;
			}
			State=PerioVoiceState.Paused;
			CloseMicrophone();
			RaiseChanged();
		}

		public void Resume() {
			if(State!=PerioVoiceState.Paused) {
				return;
			}
			OnResuming();
			NoticeText="";
			OpenMicrophone();
		}

		private void CloseMicrophone() {
			_recording!.Recorder?.Pause();
			_dateTimeFlush=_liveOptions.TimeProvider.GetUtcNow()+_timeSpanFlush;
		}

		private void OpenMicrophone() {
			Flush();
			_dateTimeResume=null;
			NoteEntered();
			_recording!.DateTimeSound=_dateTimeEntered;
			State=PerioVoiceState.Listening;
			_recording.Recorder?.Resume();
			RaiseChanged();
		}

		///<summary>The microphone is closed while the program speaks (actionSpeak, which calls the action it is given when it is done).</summary>
		private protected void CloseMicrophoneWhile(Action<Action> actionSpeak) {
			State=PerioVoiceState.Speaking;
			CloseMicrophone();
			Recording recording=_recording!;
			actionSpeak(() => {
				if(ReferenceEquals(recording,_recording) && State==PerioVoiceState.Speaking) {
					_dateTimeResume=_liveOptions.TimeProvider.GetUtcNow()+_timeSpanEcho;
				}
			});
		}

		///<summary>Ends it: the microphone closes, and what was said before is still entered (Finishing) before it is off.</summary>
		public void Stop() {
			Recording? recording=_recording;
			if(recording==null || State==PerioVoiceState.Finishing) {
				return;
			}
			if(State==PerioVoiceState.Starting) {
				End("");
				return;
			}
			State=PerioVoiceState.Finishing;
			_liveOptions.ActionBackground(() => {
				StopRecorder(recording);
				_liveOptions.ActionInvoke(() => {
					if(!ReferenceEquals(recording,_recording)) {
						return;
					}
					Flush();
					recording.Queue!.Finish();
				});
			});
			RaiseChanged();
		}

		///<summary>Ends it now: a log off, or the window that closes. No answer is applied after this. True when words that were spoken are not on the chart.
		///</summary>
		public bool StopNow() {
			bool isAnythingLost=HasUnanswered();
			if(_recording!=null) {
				End("");
			}
			return isAnythingLost;
		}

		///<summary>The operator has read why it ended.</summary>
		public void Dismiss() {
			if(IsOn) {
				return;
			}
			EndText="";
			NoticeText="";
			RaiseChanged();
		}

		///<summary>Whether something was said that is not answered yet.</summary>
		public bool HasUnanswered() {
			Recording? recording=_recording;
			if(recording==null) {
				return false;
			}
			lock(recording.Lock) {
				return recording.ListUnanswered.Count>0 || recording.Cutter!.IsInPhrase;
			}
		}

		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			StopNow();
			_isDisposed=true;
		}

		private void MicrophoneLost(Recording recording) {
			if(!ReferenceEquals(recording,_recording)) {
				return;
			}
			//A phrase the end cut in two is not read: "3 2" would be two whole readings. What was said before it still is.
			lock(recording.Lock) {
				recording.IsCutShort=recording.Cutter!.IsInPhrase;
				AddBase(recording);
			}
			recording.EndText=PerioVoiceTexts.Disconnected;
			State=PerioVoiceState.Finishing;
			recording.Queue!.Finish();
			RaiseChanged();
		}

		private void QueueEnded(Recording recording,PhraseQueueEnd phraseQueueEnd) {
			if(!ReferenceEquals(recording,_recording)) {
				return;
			}
			if(phraseQueueEnd==PhraseQueueEnd.Finished) {
				Guard(() => {
					RunHeld(long.MaxValue);
					OnFinished();
					if(ReferenceEquals(recording,_recording)) {
						End(recording.EndText);
					}
				});
				return;
			}
			recording.IsCutShort=true;//the phrase that ended it was not entered
			switch(phraseQueueEnd) {
				case PhraseQueueEnd.Offline:
					End(PerioVoiceTexts.Offline);
					break;
				case PhraseQueueEnd.Paused:
					End(PerioVoiceTexts.Busy);
					break;
				case PhraseQueueEnd.NotCaught:
					End(PerioVoiceTexts.NotCaught);
					break;
				default:
					End(TextFailed);
					break;
			}
		}

		///<summary>Off, for the reason in endText. Words that were spoken and will not be answered are lost, which counts for the next start too.</summary>
		private protected void End(string endText) {
			Recording? recording=_recording;
			if(recording!=null && (recording.IsCutShort || HasUnanswered())) {
				Finally(OnWordsLost);
				endText=(endText+" "+PerioVoiceTexts.LastWordsLost).Trim();
			}
			_recording=null;
			_listHeld.Clear();
			_dateTimeFlush=null;
			_dateTimeResume=null;
			Finally(OnEnded);
			State=PerioVoiceState.Off;
			EndText=endText;
			if(recording!=null) {
				lock(recording.Lock) {
					recording.IsClosed=true;
				}
				recording.Queue!.Dispose();
				Release(recording);
			}
			RaiseChanged();
			Ended?.Invoke();
		}

		///<summary>"Stop" was said: what is said after it is not for the chart, so nothing more is waited for.</summary>
		private protected void EndAsked() {
			Recording recording=_recording!;
			lock(recording.Lock) {
				recording.IsClosed=true;
				recording.ListUnanswered.Clear();
				AddBase(recording);
			}
			End("");
		}

		private void Release(Recording recording) {
			_liveOptions.ActionBackground(() => {
				StopRecorder(recording);
				lock(recording.Lock) {
					recording.Recorder?.Dispose();
				}
			});
		}

		private static void StopRecorder(Recording recording) {
			IDictationRecorder? dictationRecorder;
			lock(recording.Lock) {
				dictationRecorder=recording.Recorder;
			}
			dictationRecorder?.Stop();//not within the lock: it waits for the recorder's thread, which gives its last samples
		}
		#endregion Start, pause, end

		#region The sound, on the recorder's thread
		private PhraseCutter CreateCutter() {
			_liveOptions.Cutter.FloorAtStart=_floorLast==null ? _floorAtStart
				: Math.Max(_floorAtStart,Math.Min(_floorLast.Value,FloorAtStartMax));//the room as it was a moment ago
			return new PhraseCutter(_liveOptions.Cutter);
		}

		private void AddSamples(Recording recording,short[] samples) {
			bool isAnyPhrase=false;
			lock(recording.Lock) {
				if(recording.IsClosed) {
					return;
				}
				if(recording.SamplesToDrop>0) {
					int count=Math.Min(recording.SamplesToDrop,samples.Length);
					recording.SamplesToDrop-=count;
					samples=samples.AsSpan(count).ToArray();
				}
				foreach(SpokenPhrase spokenPhrase in recording.Cutter!.Add(samples)) {
					AddPhrase(recording,spokenPhrase);
					isAnyPhrase=true;
				}
				if(isAnyPhrase || !recording.Cutter.IsInPhrase) {
					recording.IsPhraseAtPress=false;
				}
			}
			if(isAnyPhrase) {
				_liveOptions.ActionInvoke(() => {
					if(ReferenceEquals(recording,_recording)) {
						_liveOptions.ActionActivity();
					}
				});
			}
		}

		///<summary>Within the lock. The recording's samples are counted through its pauses, each of which has a cutter of its own.</summary>
		private static void AddPhrase(Recording recording,SpokenPhrase spokenPhrase) {
			SpokenPhrase spokenPhraseInAll=recording.SampleBase==0 ? spokenPhrase
				: new SpokenPhrase(spokenPhrase.First+recording.SampleBase,spokenPhrase.SpeechStart+recording.SampleBase,spokenPhrase.Samples);
			if(!recording.Queue!.Add(spokenPhraseInAll)) {
				return;
			}
			recording.ListUnanswered.Add(spokenPhraseInAll);
			if(spokenPhraseInAll.SpeechStart<recording.SampleSeparate) {
				recording.Queue.Separate();//begun before a click or a button: what comes after must not be joined to it
			}
		}

		private void AddLevel(Recording recording,float level) {
			recording.Level=level;
			if(level>DictationJobFlow.LevelFloor) {
				recording.DateTimeSound=_liveOptions.TimeProvider.GetUtcNow();
			}
		}

		///<summary>What is being said when the microphone closes is a phrase as it is. The next begins with a cutter of its own.</summary>
		private void Flush() {
			Recording recording=_recording!;
			_dateTimeFlush=null;
			lock(recording.Lock) {
				SpokenPhrase? spokenPhrase=recording.Cutter!.Finish();
				if(spokenPhrase!=null) {
					AddPhrase(recording,spokenPhrase);
				}
				recording.IsPhraseAtPress=false;
				AddBase(recording);
			}
		}

		///<summary>Within the lock.</summary>
		private void AddBase(Recording recording) {
			_floorLast=recording.Cutter!.Floor;
			recording.SampleBase+=recording.Cutter.SamplesTaken;
			recording.Cutter=CreateCutter();
		}

		///<summary>On a thread of the queue.</summary>
		private PhraseAnswer Transcribe(SpokenPhrase spokenPhrase,CancellationToken cancellationToken) {
			PhraseAnswer phraseAnswer=_liveOptions.FuncTranscribe(spokenPhrase,Prompt,cancellationToken);
			if(phraseAnswer.Kind==PhraseAnswerKind.Text && LivePrompt.IsEcho(phraseAnswer.Text??"",Prompt)) {
				return PhraseAnswer.FromText("");//the prompt come back, as noise makes it: there were no words
			}
			return phraseAnswer;
		}
		#endregion The sound, on the recorder's thread

		#region The operator
		///<summary>This moment, in samples: a phrase begun before it, or in what the microphone has not given yet, was said before it. 0 while off.
		///sampleTaken: what was taken by then.</summary>
		private protected long MarkMoment(out long sampleTaken) {
			sampleTaken=0;
			Recording? recording=_recording;
			if(recording==null) {
				return 0;
			}
			lock(recording.Lock) {
				sampleTaken=recording.SampleBase+recording.Cutter!.SamplesTaken;
				recording.SampleSeparate=sampleTaken+SamplesLate;
				recording.Queue!.Separate();
			}
			return sampleTaken+SamplesLate;
		}

		///<summary>Does what a button asks once what was said before it is entered, as the same word would. funcNow: what is done instead when nothing is on its
		///way; false when it could not.</summary>
		private protected void DoInOrder(Action action,Func<bool>? funcNow=null) {
			NoteEntered();
			Recording recording=_recording!;
			long sample;
			bool isWaiting;
			lock(recording.Lock) {
				sample=recording.SampleBase+recording.Cutter!.SamplesTaken;
				recording.IsPhraseAtPress|=recording.Cutter.IsInPhrase;
				recording.SampleSeparate=Math.Max(recording.SampleSeparate,sample);
				recording.Queue!.Separate();
				isWaiting=recording.IsPhraseAtPress || recording.ListUnanswered.Count>0;
			}
			if(isWaiting || _listHeld.Count>0) {
				_listHeld.Add(new Held(action,sample));
			}
			else {
				Guard(() => {
					if(funcNow==null || !funcNow()) {
						action();
					}
				});
			}
			RaiseChanged();
		}

		///<summary>The buttons that wait are not done. True when there were any.</summary>
		private protected bool DropHeld() {
			bool isAny=_listHeld.Count>0;
			_listHeld.Clear();
			return isAny;
		}

		///<summary>Does the buttons that were pressed before a phrase began.</summary>
		private void RunHeld(long sampleBefore) {
			while(_listHeld.Count>0 && _listHeld[0].Sample<=sampleBefore && _recording!=null) {
				Action action=_listHeld[0].Action;
				_listHeld.RemoveAt(0);
				action();
			}
		}

		private void RunHeldIfFree() {
			Recording? recording=_recording;
			if(recording==null || _listHeld.Count==0) {
				return;
			}
			bool isWaiting;
			lock(recording.Lock) {
				isWaiting=recording.IsPhraseAtPress || recording.ListUnanswered.Count>0;
			}
			if(!isWaiting) {
				Guard(() => RunHeld(long.MaxValue));
				RaiseChanged();
			}
		}
		#endregion The operator

		#region What was heard
		private void Heard(Recording recording,PhraseHeard phraseHeard) {
			if(!ReferenceEquals(recording,_recording)) {
				return;//it ended meanwhile
			}
			Guard(() => {
				long end=TakeAnswered(recording,phraseHeard.Phrase);
				BeforeHeard();
				RunHeld(phraseHeard.Phrase.SpeechStart);
				if(!ReferenceEquals(recording,_recording)) {
					return;
				}
				ReadPhrase(phraseHeard,end);
				RunHeldIfFree();
				RaiseChanged();
			});
		}

		///<summary>Everything that enters goes through here, whether a phrase, a button, the timer or the end asked for it: a chart that fails (the database, for one, as a tooth
		///is skipped) ends the charting with its reason, and never throws out of a click or the window's timer.</summary>
		private void Guard(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				//A part of a phrase may have been entered: nothing more may come, and the operator is told.
				Log("Voice charting failed: "+ex.GetType().Name);
				Finally(OnWordsLost);
				if(_recording!=null) {
					End(TextFailed);
				}
			}
		}

		///<summary>What the session does as it ends must not keep it from ending: what made it fail can fail again.</summary>
		private void Finally(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log("Voice charting failed as it ended: "+ex.GetType().Name);
			}
		}

		///<summary>Takes the phrases this answer is for off the list, and gives where the last of them ended: phrases that were joined left out the quiet between
		///them, so the joined one does not say.</summary>
		private long TakeAnswered(Recording recording,SpokenPhrase spokenPhrase) {
			long end=spokenPhrase.End;
			int length=spokenPhrase.Samples.Length;
			lock(recording.Lock) {
				while(length>0 && recording.ListUnanswered.Count>0) {
					end=recording.ListUnanswered[0].End;
					length-=recording.ListUnanswered[0].Samples.Length;
					recording.ListUnanswered.RemoveAt(0);
				}
			}
			recording.DateTimeQuiet=_liveOptions.TimeProvider.GetUtcNow();
			return end;
		}
		#endregion What was heard

		///<summary>A few times a second while it is on: the ends of pauses, the delay, a microphone without sound.</summary>
		public void Tick() {
			Recording? recording=_recording;
			if(recording==null) {
				return;
			}
			DateTimeOffset dateTimeNow=_liveOptions.TimeProvider.GetUtcNow();
			if(_dateTimeFlush!=null && dateTimeNow>=_dateTimeFlush.Value) {
				Flush();
			}
			if(State==PerioVoiceState.Speaking && _dateTimeResume!=null && dateTimeNow>=_dateTimeResume.Value) {
				OpenMicrophone();
				DropTone();
				MicrophoneOpened?.Invoke();
			}
			RunHeldIfFree();
			if(_recording==null) {
				return;//a button that waited ended it
			}
			if(HasUnanswered()) {
				recording.DateTimeQuiet=dateTimeNow;
			}
			Guard(() => OnTick(dateTimeNow-recording.DateTimeQuiet));
			if(_recording==null) {
				return;
			}
			if(_timeSpanIdle>TimeSpan.Zero && IsIdleCounted && dateTimeNow-_dateTimeEntered>=_timeSpanIdle) {
				OnIdle();
				State=PerioVoiceState.Listening;
				Pause();
				NoticeText=PerioVoiceTexts.GetPausedIdle(_timeSpanIdle);
			}
			string view=(int)Slow.TotalSeconds+"|"+HasNoSound+"|"+State+"|"+NoticeText;
			if(view!=_viewDrawn) {
				_viewDrawn=view;
				RaiseChanged();
			}
		}

		private protected void RaiseChanged() {
			if(!_isDisposed) {
				Changed?.Invoke();
			}
		}

		///<summary>One opening of the microphone, to its end. What the recorder's thread shares with the window's is guarded by Lock.</summary>
		private sealed class Recording {
			private long _ticksSound;
			public readonly object Lock=new object();
			public IDictationRecorder? Recorder;
			public PhraseCutter? Cutter;
			public PhraseQueue? Queue;
			///<summary>The samples of the cutters before this one.</summary>
			public long SampleBase;
			///<summary>A phrase begun before this is not joined with one after it.</summary>
			public long SampleSeparate;
			///<summary>The phrases given to the queue and not answered, in their order.</summary>
			public readonly List<SpokenPhrase> ListUnanswered=new List<SpokenPhrase>();
			///<summary>Since then nobody spoke and nothing waited for its text; only on the window's thread. Until something was heard, never.</summary>
			public DateTimeOffset DateTimeQuiet=DateTimeOffset.MaxValue;
			///<summary>Someone was speaking when a button was pressed, and that phrase has not ended.</summary>
			public bool IsPhraseAtPress;
			public bool IsClosed;
			public int SamplesToDrop;
			///<summary>Words were spoken that are not entered: the microphone went away in the middle of them, or the phrase that ended it was lost.</summary>
			public bool IsCutShort;
			public volatile float Level;
			public string EndText="";

			///<summary>When something was last heard.</summary>
			public DateTimeOffset DateTimeSound {
				get {
					return new DateTimeOffset(Interlocked.Read(ref _ticksSound),TimeSpan.Zero);
				}
				set {
					Interlocked.Exchange(ref _ticksSound,value.UtcTicks);
				}
			}
		}

		///<summary>A button that waits for the words before it.</summary>
		private sealed class Held {
			public Action Action { get; }
			public long Sample { get; }

			public Held(Action action,long sample) {
				Action=action;
				Sample=sample;
			}
		}
	}

	///<summary>What the prompts of live phrases share.</summary>
	public static class LivePrompt {
		///<summary>So many words in the prompt's own order are the prompt's, not the operator's.</summary>
		private const int CountEcho=4;

		///<summary>The teeth, as the practice's numbering writes them.</summary>
		public static string GetTeeth(ToothNumberingNomenclature numbering) {
			switch(numbering) {
				case ToothNumberingNomenclature.FDI:
					return "Teeth 11 to 48.";
				case ToothNumberingNomenclature.Haderup:
					return "Teeth 8+ to +8, 8- to -8.";
				case ToothNumberingNomenclature.Palmer:
					return "Teeth UR8 to UL8, LR8 to LL8.";
				default:
					return "Teeth 1 to 32.";
			}
		}

		///<summary>Whether the whole text is a piece of the prompt, of four words or more.</summary>
		public static bool IsEcho(string text,string prompt) {
			List<string> listWords=GetWords(text);
			if(listWords.Count<CountEcho) {
				return false;
			}
			List<string> listPrompt=GetWords(prompt);
			for(int i=0;i+listWords.Count<=listPrompt.Count;i++) {
				if(listPrompt.Skip(i).Take(listWords.Count).SequenceEqual(listWords,StringComparer.Ordinal)) {
					return true;
				}
			}
			return false;
		}

		private static List<string> GetWords(string text) {
			string words=new string(text.ToLowerInvariant().Select(x => char.IsLetterOrDigit(x) ? x : ' ').ToArray());
			return words.Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries).ToList();
		}
	}
}
