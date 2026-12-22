// SCRIBE-5b (docs/specs/scribe-structured-entry.md, sections 1 and 3; docs/port-notes/SCRIBE-5b.md): charting a perio exam by voice, live, without a window.
// The microphone's samples go to PhraseCutter, its phrases through PhraseQueue to the transcription computer, their texts to PerioReader, and what the reader
// answers is done on the chart (IPerioVoiceChart) and checked by reading the chart back. It lives as long as the window: a mode that is started again does not
// trust a position that a loss had made doubtful.
// The rule everything here follows: a wrong reading on a patient's chart is far worse than one not read. So
// - a phrase begun before the operator moved, or another exam was selected, is not entered; one that went on after it ends the trust in the position too,
//   because nobody can tell which of its words were for which place;
// - words that will never be answered (the end, a lost microphone, a window over the chart) end that trust as a lost phrase does;
// - when the chart does not show what was entered, nothing more is entered, and that is said;
// - a button is done in its order with what was said before it.
// The sound of a phrase is in memory only. What is said is patient data: it is in HeardLast and nowhere else, never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	using Task=System.Threading.Tasks.Task;//OpenPmsDentalBusiness has a Task of its own, the one staff do

	///<summary>One Perio Chart window's voice charting, for as long as the window is open. Every public member is used on the window's thread.</summary>
	public sealed class PerioVoiceSession:IDisposable {
		///<summary>What the microphone may not have given yet when the operator clicks: 100 ms.</summary>
		private const int SamplesLate=PhraseCutter.SAMPLE_RATE/10;
		///<summary>A louder floor than this, from the use before, could hide the first word (dB below full scale).</summary>
		private const double FloorAtStartMax=-40;
		///<summary>After Pause the recorder still gives what it held.</summary>
		private static readonly TimeSpan _timeSpanFlush=TimeSpan.FromMilliseconds(300);
		///<summary>After the program spoke, its last sound is let go by.</summary>
		private static readonly TimeSpan _timeSpanEcho=TimeSpan.FromMilliseconds(300);
		private static readonly TimeSpan _timeSpanNoSound=TimeSpan.FromSeconds(5);
		private readonly PerioVoiceOptions _options;
		private readonly IPerioVoiceChart _chart;
		private readonly PerioReader _perioReader;
		private readonly string _prompt;
		private readonly double _floorAtStart;
		private readonly List<PerioVoiceMark> _listMarks=new List<PerioVoiceMark>();
		private readonly List<PerioSite> _listSitesLast=new List<PerioSite>();
		private readonly List<Held> _listHeld=new List<Held>();
		private Recording? _recording;
		private long _examNum;
		///<summary>Nothing was ever said or clicked in this exam: the first empty cell, which the window selects, is where it starts.</summary>
		private bool _isFresh=true;
		///<summary>Phrases begun before this sample were said for another exam.</summary>
		private long _sampleExam;
		///<summary>The last time the operator moved: the samples taken then, and what the reader was told.</summary>
		private long _sampleTakenAtMove;
		private long _sampleMoved;
		private double? _floorLast;
		private DateTimeOffset _dateTimeEntered;
		///<summary>PerioVoiceOptions.FuncIdleTime, as it was at the start.</summary>
		private TimeSpan _timeSpanIdle;
		private DateTimeOffset? _dateTimeFlush;
		private DateTimeOffset? _dateTimeResume;
		private bool _isDisposed;
		private string _viewDrawn="";

		public PerioVoiceSession(PerioVoiceOptions perioVoiceOptions) {
			_options=perioVoiceOptions;
			_chart=perioVoiceOptions.Chart;
			_perioReader=new PerioReader(perioVoiceOptions.Numbering);
			_prompt=PerioPrompt.Get(perioVoiceOptions.Numbering);
			_floorAtStart=perioVoiceOptions.Cutter.FloorAtStart;
			_examNum=_chart.ExamNum;
		}

		///<summary>Something to show changed.</summary>
		public event Action? Changed;
		///<summary>It ended, or did not start: EndText says why, "" when it was asked for.</summary>
		public event Action? Ended;
		///<summary>The microphone is open, at the start and again after "repeat": the time for a tone.</summary>
		public event Action? MicrophoneOpened;

		#region What the window shows
		public PerioVoiceState State { get; private set; }
		///<summary>Paused by the words "stop listening": the microphone still listens for "start listening".</summary>
		public bool IsPausedByVoice { get; private set; }
		///<summary>Why it is off, "" when that was asked for.</summary>
		public string EndText { get; private set; }="";
		///<summary>The words of the last phrase, "" for one without.</summary>
		public string HeardLast { get; private set; }="";
		///<summary>Whether the last phrase was entered.</summary>
		public bool IsLastEntered { get; private set; }
		///<summary>Why the last phrase, or button, was not done; "" when it was.</summary>
		public string NoticeText { get; private set; }="";

		///<summary>The last site of the chart was read: there is nothing after it.</summary>
		public bool IsAtEnd { get; private set; }

		public bool IsOn {
			get {
				return State!=PerioVoiceState.Off;
			}
		}

		public ToothNumberingNomenclature Numbering {
			get {
				return _options.Numbering;
			}
		}

		public PerioTrust Trust {
			get {
				return _perioReader.Trust;
			}
		}

		///<summary>The question whether the skipped teeth are right is to be asked.</summary>
		public bool IsSkipQuestion {
			get {
				return _perioReader.IsSkipConfirmationWanted;
			}
		}

		public List<int> SkippedTeeth {
			get {
				return PerioReader.GetSkippedTeeth(_chart);
			}
		}

		public PerioSite? Position {
			get {
				return _chart.Current;
			}
		}

		///<summary>The cells the last phrase changed.</summary>
		public IReadOnlyList<PerioSite> SitesLast {
			get {
				return _listSitesLast;
			}
		}

		///<summary>What the operator is still to look at. A mark goes when one of its readings was changed.</summary>
		public IReadOnlyList<PerioVoiceMark> Marks {
			get {
				_listMarks.RemoveAll(x => x.Readings.Any(y => _chart.GetReading(y.Site)!=y.Value));
				return _listMarks;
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
				return _recording!=null && State==PerioVoiceState.Listening && _options.TimeProvider.GetUtcNow()-_recording.DateTimeSound>_timeSpanNoSound;
			}
		}
		#endregion What the window shows

		#region Start, pause, end
		///<summary>Opens the microphone (deviceId "" is Windows' default) once the transcription computer says it can work. State says how it went.</summary>
		public void Start(string deviceId) {
			if(_isDisposed || State!=PerioVoiceState.Off) {
				return;
			}
			NoticeText="";
			HeardLast="";
			_listSitesLast.Clear();
			string problem=_chart.ExamProblem;
			if(problem!="") {
				End(problem);
				return;
			}
			if(_chart.ExamNum!=_examNum) {
				ExamChanged(isNew:false);
			}
			_timeSpanIdle=_options.FuncIdleTime();
			Recording recording=new Recording();
			recording.Cutter=CreateCutter();
			recording.SamplesToDrop=int.MaxValue;//until State says that it listens
			recording.Queue=new PhraseQueue((x,y) => Task.Run(() => Transcribe(x,y),y),x => _options.ActionInvoke(() => Heard(recording,x)),
				x => _options.ActionInvoke(() => QueueEnded(recording,x)),_options.Queue,_options.TimeProvider);
			_recording=recording;
			State=PerioVoiceState.Starting;
			EndText="";
			_options.ActionBackground(() => {
				string problemStart=Open(recording,deviceId);
				_options.ActionInvoke(() => Started(recording,problemStart));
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
				IDictationRecorder dictationRecorder=_options.FuncRecorder();
				dictationRecorder.SamplesRecorded+=x => AddSamples(recording,x);
				dictationRecorder.LevelChanged+=x => AddLevel(recording,x);
				dictationRecorder.EndedEarly+=x => _options.ActionInvoke(() => MicrophoneLost(recording));
				lock(recording.Lock) {
					recording.Recorder=dictationRecorder;
				}
				return dictationRecorder.Start(deviceId,"");//"": no file, nothing said is ever on a disk
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_options.ActionLog("Voice charting did not start: "+ex.GetType().Name);
				return PerioVoiceTexts.MicrophoneFailed;
			}
		}

		private SpeechTranscriber? ReadTranscriber() {
			try {
				return _options.FuncReadTranscriber();
			}
			catch(ApiException ex) {
				_options.ActionLog("Voice charting: the transcription computer's state could not be read: "+ex.ToLogLine());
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
			PerioSite? perioSite=_chart.Current;
			_perioReader.RecordingStarted();
			_sampleExam=0;
			_sampleMoved=0;
			_sampleTakenAtMove=0;
			if(_isFresh && perioSite!=null && _chart.GetReading(perioSite.Value)==null) {
				_perioReader.PositionSet(0);//where an exam begins; on a cell that is filled, the operator says where
			}
			_isFresh=false;
			_dateTimeEntered=_options.TimeProvider.GetUtcNow();
			recording.DateTimeSound=_dateTimeEntered;
			State=PerioVoiceState.Listening;
			DropTone();
			RaiseChanged();
			MicrophoneOpened?.Invoke();
		}

		///<summary>What the microphone gives while the program's own tone plays is let go by: it would be a phrase without words, which ends the trust.</summary>
		private void DropTone() {
			lock(_recording!.Lock) {
				_recording.SamplesToDrop=(int)(_options.FuncToneTime().TotalSeconds*PhraseCutter.SAMPLE_RATE);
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
			EndPauseByVoice();
			NoticeText="";
			OpenMicrophone();
		}

		private void EndPauseByVoice() {
			if(IsPausedByVoice) {
				_perioReader.Read("start listening",_chart);
				IsPausedByVoice=false;
			}
		}

		private void CloseMicrophone() {
			_recording!.Recorder?.Pause();
			_dateTimeFlush=_options.TimeProvider.GetUtcNow()+_timeSpanFlush;
		}

		private void OpenMicrophone() {
			Flush();
			_dateTimeResume=null;
			_dateTimeEntered=_options.TimeProvider.GetUtcNow();
			_recording!.DateTimeSound=_dateTimeEntered;
			State=PerioVoiceState.Listening;
			_recording.Recorder?.Resume();
			RaiseChanged();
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
			_options.ActionBackground(() => {
				StopRecorder(recording);
				_options.ActionInvoke(() => {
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
				RunHeld(long.MaxValue);
				AddChecks(_perioReader.Read("stop",_chart).SitesToCheck);
				if(ReferenceEquals(recording,_recording)) {
					End(recording.EndText);
				}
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
					End(PerioVoiceTexts.Failed);
					break;
			}
		}

		///<summary>Off, for the reason in endText. Words that were spoken and will not be answered make the position doubtful for the next start.</summary>
		private void End(string endText) {
			Recording? recording=_recording;
			if(recording!=null && (recording.IsCutShort || HasUnanswered())) {
				_perioReader.DropPosition(isSkipPossible:true);
				endText=(endText+" "+PerioVoiceTexts.LastWordsLost).Trim();
			}
			_recording=null;
			_listHeld.Clear();
			_listSitesLast.Clear();
			_dateTimeFlush=null;
			_dateTimeResume=null;
			IsPausedByVoice=false;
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

		private void Release(Recording recording) {
			_options.ActionBackground(() => {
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
			_options.Cutter.FloorAtStart=_floorLast==null ? _floorAtStart
				: Math.Max(_floorAtStart,Math.Min(_floorLast.Value,FloorAtStartMax));//the room as it was a moment ago
			return new PhraseCutter(_options.Cutter);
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
				_options.ActionInvoke(() => {
					if(ReferenceEquals(recording,_recording)) {
						_options.ActionActivity();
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
				recording.DateTimeSound=_options.TimeProvider.GetUtcNow();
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
			PhraseAnswer phraseAnswer=_options.FuncTranscribe(spokenPhrase,_prompt,cancellationToken);
			if(phraseAnswer.Kind==PhraseAnswerKind.Text && PerioPrompt.IsEcho(phraseAnswer.Text??"",_prompt)) {
				return PhraseAnswer.FromText("");//the prompt come back, as noise makes it: there were no words
			}
			return phraseAnswer;
		}
		#endregion The sound, on the recorder's thread

		#region The operator
		///<summary>The operator clicked a cell, moved with the keys, typed, or changed how the chart advances: readings go on from there. What was said before is not
		///entered any more.</summary>
		public void PositionSet() {
			_isFresh=false;
			IsAtEnd=false;
			_listSitesLast.Clear();
			AddChecks(_perioReader.PositionSet(MarkMoment()));
			_dateTimeEntered=_options.TimeProvider.GetUtcNow();
			NoticeText="";
			DropHeld();
			RaiseChanged();
		}

		///<summary>Another exam is selected, or the one selected can be changed no more. isNew: it was made just now, so readings begin at its first cell.
		///</summary>
		public void ExamChanged(bool isNew) {
			_examNum=_chart.ExamNum;
			_perioReader.Reset();
			IsAtEnd=false;
			_listMarks.Clear();
			_listSitesLast.Clear();
			_sampleExam=MarkMoment();
			_isFresh=!isNew && _recording==null;
			if(isNew) {
				_perioReader.PositionSet(_sampleExam);
			}
			HeardLast="";
			NoticeText="";
			DropHeld();
			if(IsPausedByVoice) {
				IsPausedByVoice=false;//the reader begins anew too
				State=PerioVoiceState.Listening;
			}
			string problem=_recording==null ? "" : _chart.ExamProblem;
			if(problem!="") {
				End(GetProblemNow(problem));
				return;
			}
			RaiseChanged();
		}

		private static string GetProblemNow(string problem) {
			return problem==PerioVoiceTexts.NoExam ? PerioVoiceTexts.ExamGone : problem==PerioVoiceTexts.ReadOnlyExam ? PerioVoiceTexts.ExamNowReadOnly : problem;
		}

		///<summary>This moment, in samples: a phrase begun before it, or in what the microphone has not given yet, was said before it. 0 while off.</summary>
		private long MarkMoment() {
			Recording? recording=_recording;
			if(recording==null) {
				return 0;
			}
			lock(recording.Lock) {
				_sampleTakenAtMove=recording.SampleBase+recording.Cutter!.SamplesTaken;
				_sampleMoved=_sampleTakenAtMove+SamplesLate;
				recording.SampleSeparate=_sampleMoved;
				recording.Queue!.Separate();
			}
			return _sampleMoved;
		}

		///<summary>Undo, Back, Repeat or Next Tooth, of the panel (isOnScreen) or of the worn microphone. It waits for what was said before it, as the same word
		///would. On the screen, with nothing on its way, Next Tooth goes on from the cell that is seen there.</summary>
		public void Press(PerioVoiceButton button,bool isOnScreen) {
			if(State!=PerioVoiceState.Listening && (State!=PerioVoiceState.Paused || IsPausedByVoice)) {
				return;
			}
			_dateTimeEntered=_options.TimeProvider.GetUtcNow();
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
				_listHeld.Add(new Held(button,sample));
			}
			else if(button!=PerioVoiceButton.NextTooth || !isOnScreen || !TryNextTooth()) {
				Do(button);
			}
			RaiseChanged();
		}

		///<summary>From the cell on the screen to the first of the next side, as a click there would.</summary>
		private bool TryNextTooth() {
			PerioSite? perioSiteFrom=_chart.Current;
			PerioSite? perioSite=perioSiteFrom;
			for(int i=0;i<4 && perioSite!=null;i++) {
				PerioSite? perioSiteNext=_chart.GetNext(perioSite.Value);
				if(perioSiteNext==null || perioSiteNext.Value==perioSite.Value) {
					return false;
				}
				perioSite=perioSiteNext;
				if(!perioSite.Value.IsSameSide(perioSiteFrom!.Value)) {
					if(!_chart.Select(perioSite.Value)) {
						return false;
					}
					PositionSet();
					return true;
				}
			}
			return false;
		}

		private void Do(PerioVoiceButton button) {
			if(IsCovered()) {
				_perioReader.DropPosition(isSkipPossible:false);
				NotEntered(null,PerioVoiceTexts.Covered);
				return;
			}
			switch(button) {
				case PerioVoiceButton.Undo:
					Apply(_perioReader.Read("undo",_chart),null);
					break;
				case PerioVoiceButton.Back:
					Apply(_perioReader.Read("back",_chart),null);
					break;
				case PerioVoiceButton.NextTooth:
					Apply(_perioReader.Read("next tooth",_chart),null);
					break;
				case PerioVoiceButton.Repeat:
					Apply(_perioReader.Read("repeat",_chart),null);
					break;
			}
		}

		private void DropHeld() {
			if(_listHeld.Count>0) {
				_listHeld.Clear();
				NoticeText=PerioVoiceTexts.ButtonDropped;
			}
		}

		///<summary>Does the buttons that were pressed before a phrase began.</summary>
		private void RunHeld(long sampleBefore) {
			while(_listHeld.Count>0 && _listHeld[0].Sample<=sampleBefore && _recording!=null) {
				PerioVoiceButton button=_listHeld[0].Button;
				_listHeld.RemoveAt(0);
				Do(button);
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
				RunHeld(long.MaxValue);
				RaiseChanged();
			}
		}

		///<summary>The operator looked at every marked place, and it is right.</summary>
		public void MarksChecked() {
			_listMarks.Clear();
			RaiseChanged();
		}

		///<summary>The teeth marked skipped are right.</summary>
		public void SkippedTeethConfirmed() {
			_perioReader.SkippedTeethConfirmed();
			RaiseChanged();
		}
		#endregion The operator

		#region What was heard
		private void Heard(Recording recording,PhraseHeard phraseHeard) {
			if(!ReferenceEquals(recording,_recording)) {
				return;//it ended meanwhile
			}
			try {
				long end=TakeAnswered(recording,phraseHeard.Phrase);
				if(_chart.ExamNum!=_examNum) {
					ExamChanged(isNew:false);//the window had not said so
				}
				RunHeld(phraseHeard.Phrase.SpeechStart);
				if(!ReferenceEquals(recording,_recording)) {
					return;
				}
				ReadPhrase(phraseHeard,end);
				RunHeldIfFree();
				RaiseChanged();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				//The exam may hold a part of a phrase: nothing more may come, and the operator is told.
				_options.ActionLog("Voice charting failed: "+ex.GetType().Name);
				_perioReader.DropPosition(isSkipPossible:true);
				if(_recording!=null) {
					End(PerioVoiceTexts.Failed);
				}
			}
		}

		///<summary>Takes the phrases this answer is for off the list, and gives where the last of them ended: phrases that were joined left out the quiet between
		///them, so the joined one does not say.</summary>
		private static long TakeAnswered(Recording recording,SpokenPhrase spokenPhrase) {
			long end=spokenPhrase.End;
			int length=spokenPhrase.Samples.Length;
			lock(recording.Lock) {
				while(length>0 && recording.ListUnanswered.Count>0) {
					end=recording.ListUnanswered[0].End;
					length-=recording.ListUnanswered[0].Samples.Length;
					recording.ListUnanswered.RemoveAt(0);
				}
			}
			return end;
		}

		private void ReadPhrase(PhraseHeard phraseHeard,long end) {
			//A phrase begun before a click, or another exam, that was still going on after it: whose are its words? Its last 200 ms are quiet that was kept.
			bool isAcross=phraseHeard.Phrase.SpeechStart<_sampleMoved
				&& end-(long)(_options.Cutter.Kept.TotalSeconds*PhraseCutter.SAMPLE_RATE)>_sampleTakenAtMove;
			if(phraseHeard.Phrase.SpeechStart<_sampleExam) {
				if(isAcross) {
					_perioReader.DropPosition(isSkipPossible:true);
				}
				NotEntered(phraseHeard.Text??"",PerioVoiceTexts.OtherExam);
				return;
			}
			if(!_perioReader.IsPaused && IsCovered()) {
				_perioReader.DropPosition(isSkipPossible:true);
				NotEntered(phraseHeard.Text??"",PerioVoiceTexts.Covered);
				return;
			}
			string problem=_chart.ExamProblem;
			if(problem!="") {
				_perioReader.DropPosition(isSkipPossible:true);
				End(GetProblemNow(problem));
				return;
			}
			PerioReading perioReading=_perioReader.Read(phraseHeard,_chart);
			if(perioReading.Reason==PerioNotReadReason.SpokenBeforeMove && isAcross) {
				_perioReader.DropPosition(isSkipPossible:false);//the reader has asked for the skipped teeth if it must
			}
			Apply(perioReading,phraseHeard.Text??"");
		}

		///<summary>A window over the chart waits for the operator, and may be about to change what is under it. Not once it was stopped: the last words were said
		///before the window opened, which may be the note that is dictated next.</summary>
		private bool IsCovered() {
			return State!=PerioVoiceState.Finishing && _chart.IsCovered;
		}

		///<summary>words: null for a button.</summary>
		private void NotEntered(string? words,string notice) {
			HeardLast=words??HeardLast;
			IsLastEntered=false;
			NoticeText=notice;
			_listSitesLast.Clear();
		}

		///<summary>Does what the reader answered, all of it at the sites it names, and looks whether the chart shows it. words: null for a button.</summary>
		private void Apply(PerioReading perioReading,string? words) {
			if(!perioReading.IsRead) {
				AddChecks(perioReading.SitesToCheck);
				if(perioReading.Reason!=PerioNotReadReason.Paused) {
					NotEntered(words,PerioVoiceTexts.GetNotRead(perioReading));
				}
				return;
			}
			string problem=_chart.GetProblem(perioReading.Actions);
			if(problem!="") {
				_perioReader.DropPosition(isSkipPossible:false);
				NotEntered(words,problem);
				return;
			}
			_listSitesLast.Clear();
			HeardLast=words??HeardLast;
			IsLastEntered=true;
			IsAtEnd=perioReading.IsAtEnd;
			NoticeText="";
			_dateTimeEntered=_options.TimeProvider.GetUtcNow();
			bool isDone=true;
			foreach(PerioAction perioAction in perioReading.Actions) {
				switch(perioAction.Kind) {
					case PerioActionKind.Reading:
					case PerioActionKind.Clear:
					case PerioActionKind.Flag:
						isDone&=_chart.Do(perioAction);
						if(!_listSitesLast.Contains(perioAction.Site)) {
							_listSitesLast.Add(perioAction.Site);
						}
						break;
					case PerioActionKind.Skip:
						isDone&=_chart.Do(perioAction);
						break;
				}
			}
			if(perioReading.Position!=null) {
				isDone&=_chart.Select(perioReading.Position.Value);
			}
			if(!isDone || !IsOnChart(perioReading)) {
				AddChecks(_listSitesLast);
				_perioReader.DropPosition(isSkipPossible:false);
				IsLastEntered=false;
				End(PerioVoiceTexts.Disagree);
				return;
			}
			AddChecks(perioReading.SitesToCheck);
			AddMarks(perioReading);
			foreach(PerioAction perioAction in perioReading.Actions.Where(x => x.Kind==PerioActionKind.Command)) {
				DoCommand(perioAction.Command,perioReading);
			}
		}

		///<summary>Whether the chart holds what the phrase was to leave there.</summary>
		private bool IsOnChart(PerioReading perioReading) {
			Dictionary<PerioSite,int?> dictValues=new Dictionary<PerioSite,int?>();
			foreach(PerioAction perioAction in perioReading.Actions) {
				switch(perioAction.Kind) {
					case PerioActionKind.Reading:
						dictValues[perioAction.Site]=perioAction.Value;
						break;
					case PerioActionKind.Clear:
						dictValues[perioAction.Site]=null;
						break;
					case PerioActionKind.Flag:
						if(((_chart.GetFlags(perioAction.Site) & perioAction.Flag)!=0)!=perioAction.IsOn) {
							return false;
						}
						break;
					case PerioActionKind.Skip:
						if(_chart.IsSkipped(perioAction.Tooth)!=perioAction.IsOn) {
							return false;
						}
						break;
				}
			}
			return dictValues.All(x => _chart.GetReading(x.Key)==x.Value) && (perioReading.Position==null || _chart.Current==perioReading.Position);
		}

		private void AddMarks(PerioReading perioReading) {
			if(perioReading.Actions.Any(x => x.Command==PerioCommand.Undo)) {
				return;//what it brings back was marked when it was said
			}
			if(perioReading.MaybeTooth!=null) {
				_listMarks.Add(new PerioVoiceMark(PerioVoiceMarkKind.MaybeTooth,
					GetReadings(perioReading.Actions.Where(x => x.Kind==PerioActionKind.Reading).Select(x => x.Site)),perioReading.MaybeTooth.Value));
			}
			IReadOnlyList<PerioReadingAt> listHigh=GetReadings(perioReading.Actions.Where(x => x.IsHigh).Select(x => x.Site));
			if(listHigh.Count>0) {
				_listMarks.Add(new PerioVoiceMark(PerioVoiceMarkKind.High,listHigh));
			}
		}

		private void AddChecks(IReadOnlyList<PerioSite> listPerioSites) {
			IReadOnlyList<PerioReadingAt> listReadings=GetReadings(listPerioSites);
			if(listReadings.Count>0) {
				_listMarks.Add(new PerioVoiceMark(PerioVoiceMarkKind.Check,listReadings));
			}
		}

		private IReadOnlyList<PerioReadingAt> GetReadings(IEnumerable<PerioSite> listPerioSites) {
			return listPerioSites.Distinct().Where(x => _chart.GetReading(x)!=null).Select(x => new PerioReadingAt(x,_chart.GetReading(x)!.Value)).ToList();
		}

		private void DoCommand(PerioCommand perioCommand,PerioReading perioReading) {
			if(_recording==null) {
				return;
			}
			switch(perioCommand) {
				case PerioCommand.Stop:
					EndAsked();
					break;
				case PerioCommand.StopListening:
					if(State==PerioVoiceState.Listening) {
						IsPausedByVoice=true;
						State=PerioVoiceState.Paused;
					}
					break;
				case PerioCommand.StartListening:
					if(IsPausedByVoice) {
						IsPausedByVoice=false;
						State=PerioVoiceState.Listening;
					}
					break;
				case PerioCommand.Repeat:
					Speak(PerioVoiceTexts.GetSpoken(perioReading.Repeated));
					break;
				case PerioCommand.GiveFeedback:
				case PerioCommand.StopGivingFeedback:
					NoticeText=PerioVoiceTexts.NoFeedback;
					break;
				case PerioCommand.TripletsOn:
				case PerioCommand.TripletsOff:
					_chart.SetTriplets(perioCommand==PerioCommand.TripletsOn);
					break;
				case PerioCommand.CreateExam:
				case PerioCommand.CopyPreviousExam:
					_chart.CreateExam(perioCommand==PerioCommand.CopyPreviousExam);
					break;
			}
		}

		///<summary>"Stop": what is said after it is not for the chart, so nothing more is waited for.</summary>
		private void EndAsked() {
			Recording recording=_recording!;
			lock(recording.Lock) {
				recording.IsClosed=true;
				recording.ListUnanswered.Clear();
				AddBase(recording);
			}
			End("");
		}

		private void Speak(string text) {
			if(text=="") {
				NoticeText=PerioVoiceTexts.NothingToRepeat;
				return;
			}
			if(State!=PerioVoiceState.Listening) {
				_options.ActionSpeak(text,() => { });//the microphone is closed already
				return;
			}
			//The microphone would hear the numbers, and they would be readings.
			State=PerioVoiceState.Speaking;
			CloseMicrophone();
			Recording recording=_recording!;
			_options.ActionSpeak(text,() => {
				if(ReferenceEquals(recording,_recording) && State==PerioVoiceState.Speaking) {
					_dateTimeResume=_options.TimeProvider.GetUtcNow()+_timeSpanEcho;
				}
			});
		}
		#endregion What was heard

		///<summary>A few times a second while it is on: the ends of pauses, the delay, a microphone without sound.</summary>
		public void Tick() {
			if(_recording==null) {
				return;
			}
			DateTimeOffset dateTimeNow=_options.TimeProvider.GetUtcNow();
			if(_dateTimeFlush!=null && dateTimeNow>=_dateTimeFlush.Value) {
				Flush();
			}
			if(State==PerioVoiceState.Speaking && _dateTimeResume!=null && dateTimeNow>=_dateTimeResume.Value) {
				OpenMicrophone();
				DropTone();
				MicrophoneOpened?.Invoke();
			}
			RunHeldIfFree();
			if(_timeSpanIdle>TimeSpan.Zero && (State==PerioVoiceState.Listening || IsPausedByVoice) && dateTimeNow-_dateTimeEntered>=_timeSpanIdle) {
				EndPauseByVoice();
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

		private void RaiseChanged() {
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

		private sealed class Held {
			public PerioVoiceButton Button { get; }
			public long Sample { get; }

			public Held(PerioVoiceButton button,long sample) {
				Button=button;
				Sample=sample;
			}
		}
	}
}
