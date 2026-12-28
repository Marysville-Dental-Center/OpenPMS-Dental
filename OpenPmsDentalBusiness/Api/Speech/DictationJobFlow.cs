// SCRIBE-1 (docs/specs/scribe-1-dictation.md, sections 2, 3 and 6): one dictation from the press of Dictate to the text in the note, without a window:
// the states of the Dictation window, what each says and which buttons it has. The recorder, the API's client, the outbox, the clock, the event stream
// and the threads are passed in, so every way through it is tested without a microphone, a share or a window. The window calls Tick about ten times a
// second and draws what the properties say on every Changed. No transcription state ends or fails a job: the recording waits as long as it takes.
// Every public member is called on the UI thread, and Changed comes on it; the API, the dictation folder and the disk are only reached in
// ActionBackground. Nothing here logs a transcript, a prompt or a patient.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum DictationFlowState {
		New,
		///<summary>The microphone is being opened (a second or more for a Bluetooth one); or a job or recording is read.</summary>
		Opening,
		Recording,
		///<summary>The microphone was disconnected, or the disk is full: send what was recorded, or throw it away.</summary>
		Interrupted,
		Sending,
		Waiting,
		Ready,
		Failed,
		Closed,
	}

	///<summary>How a dictation's window came to close.</summary>
	public enum DictationFlowEnd {
		None,
		///<summary>Cancelled while recording, or thrown away: nothing is left of it.</summary>
		ThrownAway,
		AddedToNote,
		///<summary>Closed while it was sent or transcribed, or without reviewing it: it is in My dictations.</summary>
		InMyDictations,
		///<summary>Closed with the recording not sent: it is kept on this computer and offered at the next start.</summary>
		KeptHere,
		///<summary>There was nothing: closed or deleted elsewhere, or it never started.</summary>
		Nothing,
	}

	///<summary>The buttons of a state (section 2).</summary>
	[Flags]
	public enum DictationActions {
		None=0,
		Pause=1,
		Resume=2,
		StopAndSend=4,
		Cancel=8,
		Close=16,
		AddToNote=32,
		Play=64,
		DictateAgain=128,
		ThrowAway=256,
		Retry=512,
		///<summary>Send what was recorded before the microphone was disconnected or the disk was full.</summary>
		Send=1024,
	}

	///<summary>Where a flow hears of a job's and the transcription computer's changes.</summary>
	public interface IDictationEvents {
		///<summary>Whether the stream is connected now; while it is not, the flow asks more often.</summary>
		bool IsConnected { get; }
		///<summary>actionEvents gets the speech events (speech.job.*, speech.transcriber.changed), actionReread is called after a gap in them, both on the
		///UI thread. Dispose what it returns to stop.</summary>
		IDisposable Subscribe(Action<IReadOnlyList<ApiEvent>> actionEvents,Action actionReread);
	}

	///<summary>IDictationEvents over the sign-in's event stream (ApiConnection.GetEvents); with no stream nothing comes, and the flow asks.</summary>
	public sealed class DictationEvents:IDictationEvents {
		private readonly Func<ApiEventStream?> _funcEvents;
		private readonly Action<Action> _actionInvoke;

		public DictationEvents(Func<ApiEventStream?> funcEvents,Action<Action> actionInvoke) {
			_funcEvents=funcEvents;
			_actionInvoke=actionInvoke;
		}

		public bool IsConnected {
			get {
				return _funcEvents()?.IsConnected??false;
			}
		}

		public IDisposable Subscribe(Action<IReadOnlyList<ApiEvent>> actionEvents,Action actionReread) {
			ApiEventStream? apiEventStream=_funcEvents();
			if(apiEventStream==null) {
				return new Subscriptions();
			}
			return new Subscriptions(apiEventStream.Subscribe(SpeechClient.EventsJobs,actionEvents,actionReread,_actionInvoke,isRereadOnConnect:true),
				apiEventStream.Subscribe(SpeechClient.EventTranscriber,actionEvents,null,_actionInvoke));
		}

		private sealed class Subscriptions:IDisposable {
			private readonly IDisposable[] _arrayDisposables;

			public Subscriptions(params IDisposable[] arrayDisposables) {
				_arrayDisposables=arrayDisposables;
			}

			public void Dispose() {
				foreach(IDisposable disposable in _arrayDisposables) {
					disposable.Dispose();
				}
			}
		}
	}

	///<summary>What a flow works with.</summary>
	public sealed class DictationFlowOptions {
		public DictationTarget Target { get; }
		public SpeechSetup Setup { get; }
		public SpeechClient Client { get; }
		public DictationOutbox Outbox { get; }
		///<summary>A recorder for each recording; the flow makes, starts, stops and disposes it in ActionBackground.</summary>
		public Func<IDictationRecorder> FuncRecorder { get; }
		///<summary>The signed-in user.</summary>
		public long UserNum { get; }
		///<summary>SpeechPrompt's, called in the background when a recording is sent.</summary>
		public Func<string> FuncPrompt { get; set; }=() => "";
		public IDictationEvents? Events { get; set; }
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;
		///<summary>Runs work off the UI thread; the thread pool by default.</summary>
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		///<summary>Runs a result on the UI thread: the window must give it (Dispatcher.BeginInvoke); the default runs it where it is, for tests.
		///</summary>
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;
		///<summary>The user is speaking: called on the UI thread, at most every DictationJobFlow.ActivityEvery while sound is heard and not while paused.
		///Speaking is using the program, as a key or the mouse is, so an automatic log off does not end a dictation in the middle.</summary>
		public Action ActionActivity { get; set; }=() => { };

		public DictationFlowOptions(DictationTarget dictationTarget,SpeechSetup speechSetup,SpeechClient speechClient,DictationOutbox dictationOutbox,
			Func<IDictationRecorder> funcRecorder,long userNum)
		{
			Target=dictationTarget;
			Setup=speechSetup;
			Client=speechClient;
			Outbox=dictationOutbox;
			FuncRecorder=funcRecorder;
			UserNum=userNum;
		}
	}

	///<summary>One dictation. Make one per Dictation window: Start it, open a job (OpenJob), or open a recording never sent (OpenUnsent).</summary>
	public sealed class DictationJobFlow:IDisposable {
		///<summary>The words said from here on that the time is nearly up.</summary>
		public static readonly TimeSpan LimitWarning=TimeSpan.FromMinutes(25);
		///<summary>A recording is stopped and sent here: 2 seconds before the API's 30 minutes, which refuses a longer one.</summary>
		public static readonly TimeSpan LimitStop=new TimeSpan(0,29,58);
		public static readonly TimeSpan SilenceWarning=TimeSpan.FromSeconds(5);
		public static readonly TimeSpan ActivityEvery=TimeSpan.FromSeconds(3);
		///<summary>A file that holds this much less than was said is sent only when staff say so.</summary>
		public static readonly TimeSpan LengthMissingAsked=TimeSpan.FromSeconds(1);
		///<summary>A level (0 to 1) at or below this is no sound: a microphone that is muted or off gives none at all, a quiet room more than this.
		///</summary>
		public const float LevelFloor=0.002f;
		///<summary>How often a waiting job is read while the event stream is down, and as a safety net while it is up.</summary>
		public static readonly TimeSpan PollStreamDown=TimeSpan.FromSeconds(3);
		public static readonly TimeSpan PollStreamUp=TimeSpan.FromSeconds(30);
		private readonly DictationFlowOptions _options;
		private readonly object _lockLevel=new object();
		private IDictationRecorder? _dictationRecorder;
		private DictationClaim? _dictationClaim;
		private IDisposable? _disposableEvents;
		private float _level;
		private DateTimeOffset _dateTimeLastSound;
		///<summary>Sound came since the user's activity was last told.</summary>
		private bool _isSoundHeard;
		private DateTimeOffset _dateTimeActivityTold;
		private DateTimeOffset _dateTimeWaiting;
		private DateTimeOffset _dateTimeLastRead;
		private bool _isReadingJob;
		private bool _isReadQueued;
		private bool _isReadingTranscriber;
		private long _jobNumWaiting;
		private DictationFailure? _dictationFailure;
		private string _statusDrawn="";
		private bool _isDisposed;
		private bool _isStarting;
		///<summary>Interrupted by a full disk, not by the microphone.</summary>
		private bool _isCutShort;
		///<summary>Which piece of background work the state waits for: an answer to an earlier one is not applied.</summary>
		private int _ticket;

		public DictationJobFlow(DictationFlowOptions dictationFlowOptions) {
			_options=dictationFlowOptions;
			Target=dictationFlowOptions.Target;
		}

		///<summary>The state, a text or the buttons changed: draw again.</summary>
		public event Action? Changed;
		///<summary>A recording whose window was closed could not be sent: why, in staff words. It is kept on this computer and offered again.</summary>
		public event Action<string>? FailedAfterClose;

		#region What the window shows
		public DictationFlowState State { get; private set; }=DictationFlowState.New;
		public DictationFlowEnd End { get; private set; }
		public DictationTarget Target { get; private set; }
		///<summary>The provider who speaks, 0 for the signed-in user's own. It can be changed until the recording is sent.</summary>
		public long ProvNum { get; set; }
		public SpeechJob? Job { get; private set; }
		///<summary>When the recording in this window was begun; null for a job opened from Dictations.</summary>
		private DateTimeOffset? _dateTimeRecorded;

		///<summary>The day it was dictated, in the practice's time: when the recording was begun, also when it was sent only later. A job opened from Dictations says it (VisitRecorded);
		///one that does not is of when it was sent, less the recording's length.</summary>
		public DateTime DateDictated {
			get {
				TimeZoneInfo timeZoneInfo=_options.TimeProvider.LocalTimeZone;
				if(_dateTimeRecorded!=null || Job==null || Job.DateTimeCreated.Year<1880) {
					return TimeZoneInfo.ConvertTime(_dateTimeRecorded??_options.TimeProvider.GetUtcNow(),timeZoneInfo).Date;
				}
				DateTime dateTimeSaid=VisitRecorded.Get(Job,timeZoneInfo);
				DateTime dateTimeSent=TimeZoneInfo.ConvertTime(Job.DateTimeCreated,timeZoneInfo).DateTime;
				return (dateTimeSaid==dateTimeSent ? dateTimeSent-ODTimeSpan.FromSeconds((double)(Job.AudioSeconds??0)) : dateTimeSaid).Date;
			}
		}
		///<summary>The transcription computer as last read; null when not known or not served.</summary>
		public SpeechTranscriber? Transcriber { get; private set; }
		///<summary>Something a button did failed, in staff words; the state stays. "" otherwise.</summary>
		public string Problem { get; private set; }="";
		///<summary>A button's work is on its way: every button but Close is off.</summary>
		public bool IsBusy { get; private set; }
		///<summary>The recording was stopped by the 30-minute limit, not by the user.</summary>
		public bool IsStoppedAtLimit { get; private set; }

		public bool IsPaused {
			get {
				return State==DictationFlowState.Recording && (_dictationRecorder?.IsPaused??false);
			}
		}

		///<summary>The recording's length so far, or the job's.</summary>
		public TimeSpan Length { get; private set; }

		///<summary>The level now, 0 to 1, for the meter; 0 when nothing is recorded.</summary>
		public float Level {
			get {
				lock(_lockLevel) {
					return State==DictationFlowState.Recording && !IsPaused ? _level : 0;
				}
			}
		}

		///<summary>The transcript to check, cleaned of control characters; "" until Ready.</summary>
		public string Text { get; private set; }="";

		///<summary>The state's line. While recording: "" or a warning (no sound, the time nearly up, the transcription computer busy or off).</summary>
		public string StatusText {
			get {
				switch(State) {
					case DictationFlowState.Opening:
						return _isStarting ? DictationTexts.Starting : DictationTexts.Opening;
					case DictationFlowState.Recording:
						return GetRecordingText();
					case DictationFlowState.Interrupted:
						return _isCutShort ? DictationTexts.CutShort : DictationTexts.Disconnected;
					case DictationFlowState.Sending:
						return DictationTexts.Saving;
					case DictationFlowState.Waiting:
						return DictationTexts.GetWaiting(Transcriber,Job?.State??"",_options.TimeProvider.GetUtcNow()-_dateTimeWaiting);
					case DictationFlowState.Failed:
						return _dictationFailure?.Text??"";
				}
				return "";
			}
		}

		private string GetRecordingText() {
			if(!IsPaused) {
				bool isSilent;
				lock(_lockLevel) {
					isSilent=_options.TimeProvider.GetUtcNow()-_dateTimeLastSound>=SilenceWarning;
				}
				if(isSilent) {
					return DictationTexts.NoSound;
				}
			}
			if(Length>=LimitWarning) {
				return DictationTexts.LimitNear;
			}
			return DictationTexts.GetTranscriber(Transcriber);
		}

		///<summary>The buttons the state has (section 2).</summary>
		public DictationActions Actions {
			get {
				if(IsBusy) {
					return State==DictationFlowState.Closed ? DictationActions.None : DictationActions.Close;
				}
				switch(State) {
					case DictationFlowState.Recording:
						return (IsPaused ? DictationActions.Resume : DictationActions.Pause) | DictationActions.StopAndSend | DictationActions.Cancel;
					case DictationFlowState.Interrupted:
						return DictationActions.Send | DictationActions.ThrowAway | (_isCutShort ? DictationActions.DictateAgain : DictationActions.None);
					case DictationFlowState.Opening:
					case DictationFlowState.Waiting:
						return DictationActions.Close;
					case DictationFlowState.Ready:
						return DictationActions.AddToNote | DictationActions.DictateAgain | DictationActions.ThrowAway
							| (PlayRefusal=="" ? DictationActions.Play : DictationActions.None);
					case DictationFlowState.Failed:
						if(Job==null && _dictationClaim==null) {
							return DictationActions.Close | (_dictationFailure!.CanDictateAgain ? DictationActions.DictateAgain : DictationActions.None);
						}
						return DictationActions.ThrowAway | (_dictationFailure!.CanRetry ? DictationActions.Retry : DictationActions.None)
							| (_dictationFailure.CanDictateAgain ? DictationActions.DictateAgain : DictationActions.None);
				}
				return DictationActions.None;
			}
		}

		///<summary>Why the recording cannot be played by this user (Play is greyed and says it), "" when it can.</summary>
		public string PlayRefusal {
			get {
				return Job==null ? DictationFolder.TextGone : DictationFolder.GetPlayRefusal(Job,_options.UserNum);
			}
		}

		///<summary>Closing the window now asks (DictationTexts.AskOnClose): Send (SendAndClose), Throw Away (Cancel), or keep recording.</summary>
		public bool MustAskOnClose {
			get {
				return State==DictationFlowState.Recording || State==DictationFlowState.Interrupted;
			}
		}
		#endregion What the window shows

		#region Recording
		///<summary>Starts recording from deviceId ("" is Windows' default). A microphone that does not start fails with the reason.</summary>
		public void Start(string deviceId) {
			if(State!=DictationFlowState.New) {
				return;
			}
			StartRecording(deviceId,null,null);
		}

		///<summary>A button of the worn microphone could not start a dictation: the window says why, with Close alone.</summary>
		public void Refuse(string problem) {
			if(State!=DictationFlowState.New) {
				return;
			}
			_dictationFailure=new DictationFailure(problem,false,false);
			SetState(DictationFlowState.Failed);
		}

		///<summary>Dictate Again: records anew; once the microphone runs, the result shown before is thrown away. When it does not start, nothing is
		///lost and the window says why.</summary>
		public void DictateAgain(string deviceId) {
			if((Actions & DictationActions.DictateAgain)==0) {
				return;
			}
			StartRecording(deviceId,Job,_dictationClaim);
		}

		private void StartRecording(string deviceId,SpeechJob? speechJobReplaced,DictationClaim? dictationClaimReplaced) {
			string unavailable=SpeechEntry.GetUnavailableText(_options.Setup);
			DictationFlowState stateBefore=State;
			if(unavailable!="") {
				FailToStart(stateBefore,unavailable);
				return;
			}
			Problem="";
			_isStarting=true;
			SetState(DictationFlowState.Opening);
			RunInBackground(() => OpenMicrophone(deviceId),openedMicrophone => {
				if(openedMicrophone.Problem!="") {
					FailToStart(stateBefore,openedMicrophone.Problem);
					return;
				}
				_dictationRecorder=openedMicrophone.Recorder;
				_dictationClaim=openedMicrophone.Claim;
				_dateTimeRecorded=_dictationClaim?.Unsent.DateTimeCreated;
				Job=null;
				_jobNumWaiting=0;
				Text="";
				Length=TimeSpan.Zero;
				IsStoppedAtLimit=false;
				_isCutShort=false;
				_dictationFailure=null;
				lock(_lockLevel) {
					_dateTimeLastSound=_options.TimeProvider.GetUtcNow();
					_isSoundHeard=false;
				}
				SetState(DictationFlowState.Recording);
				ReadTranscriber();
				if(openedMicrophone.EndedEarly!=null) {
					//It was gone before the window heard that it ran: nothing replaced the dictation before, which stays in My dictations.
					dictationClaimReplaced?.Dispose();
					EndEarly(openedMicrophone.Recorder!,openedMicrophone.EndedEarly);
					return;
				}
				if(speechJobReplaced!=null) {
					Forget(() => _options.Client.DiscardJob(speechJobReplaced.JobNum));//when it fails, it stays in My dictations
				}
				if(dictationClaimReplaced!=null) {
					Forget(() => MakeSender()?.ThrowAway(dictationClaimReplaced));
				}
			},ex => FailToStart(stateBefore,DictationTexts.WriteFailed),Drop);
		}

		///<summary>A microphone opened for a recording, or why it was not.</summary>
		private sealed class OpenedMicrophone {
			public IDictationRecorder? Recorder;
			public DictationClaim? Claim;
			public string Problem="";
			///<summary>Set on the UI thread, when the recording ended before its start was applied there.</summary>
			public DictationRecording? EndedEarly;
		}

		///<summary>In the background: opening a microphone, a Bluetooth one above all, can take seconds.</summary>
		private OpenedMicrophone OpenMicrophone(string deviceId) {
			OpenedMicrophone openedMicrophone=new OpenedMicrophone();
			openedMicrophone.Claim=_options.Outbox.Begin(Target,ProvNum);
			try {
				IDictationRecorder dictationRecorder=_options.FuncRecorder();
				openedMicrophone.Recorder=dictationRecorder;
				lock(_lockLevel) {
					_level=0;
				}
				dictationRecorder.LevelChanged+=Recorder_LevelChanged;
				dictationRecorder.EndedEarly+=dictationRecording => _options.ActionInvoke(() => {
					openedMicrophone.EndedEarly=dictationRecording;
					EndEarly(dictationRecorder,dictationRecording);
				});
				openedMicrophone.Problem=dictationRecorder.Start(deviceId,openedMicrophone.Claim.PathWav);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Drop(openedMicrophone);
				throw;
			}
			if(openedMicrophone.Problem!="") {
				Drop(openedMicrophone);
			}
			return openedMicrophone;
		}

		///<summary>Ends a recording nobody wants and deletes its files. In the background.</summary>
		private void Drop(OpenedMicrophone openedMicrophone) {
			if(openedMicrophone.Recorder!=null) {
				openedMicrophone.Recorder.LevelChanged-=Recorder_LevelChanged;
				openedMicrophone.Recorder.Cancel();
				openedMicrophone.Recorder.Dispose();
			}
			if(openedMicrophone.Claim!=null) {
				_options.Outbox.Delete(openedMicrophone.Claim);
			}
		}

		private void FailToStart(DictationFlowState stateBefore,string problem) {
			if(stateBefore==DictationFlowState.New) {
				_dictationFailure=new DictationFailure(problem,false,true);
				SetState(DictationFlowState.Failed);
				return;
			}
			Problem=problem;
			SetState(stateBefore);
		}

		private void Recorder_LevelChanged(float level) {
			DateTimeOffset dateTimeNow=_options.TimeProvider.GetUtcNow();
			lock(_lockLevel) {
				_level=level;
				if(level>LevelFloor) {
					_dateTimeLastSound=dateTimeNow;
					_isSoundHeard=true;
				}
			}
		}

		public void Pause() {
			if((Actions & DictationActions.Pause)!=0) {
				_dictationRecorder!.Pause();
				RaiseChanged();
			}
		}

		public void Resume() {
			if((Actions & DictationActions.Resume)!=0) {
				lock(_lockLevel) {
					_dateTimeLastSound=_options.TimeProvider.GetUtcNow();
				}
				_dictationRecorder!.Resume();
				RaiseChanged();
			}
		}

		///<summary>Stop and Send; Send, of what a disconnected microphone recorded.</summary>
		public void StopAndSend() {
			if(State==DictationFlowState.Interrupted) {
				Send();
				return;
			}
			if(State!=DictationFlowState.Recording) {
				return;
			}
			IDictationRecorder dictationRecorder=TakeRecorder()!;
			Length=dictationRecorder.Elapsed;
			Send(dictationRecorder);
		}

		///<summary>Cancel while recording, or Throw Away of an interrupted recording: nothing is sent or kept.</summary>
		public void Cancel() {
			if(!MustAskOnClose) {
				return;
			}
			OpenedMicrophone openedMicrophone=new OpenedMicrophone { Recorder=TakeRecorder(),Claim=_dictationClaim };
			_dictationClaim=null;
			Forget(() => Drop(openedMicrophone));
			Finish(DictationFlowEnd.ThrownAway);
		}

		private void EndEarly(IDictationRecorder dictationRecorder,DictationRecording dictationRecording) {
			if(State!=DictationFlowState.Recording || !ReferenceEquals(dictationRecorder,_dictationRecorder)) {
				return;
			}
			TakeRecorder();
			Forget(dictationRecorder.Dispose);
			DictationClaim dictationClaim=_dictationClaim!;
			if(dictationRecording.End==DictationRecorderEnd.WriteFailed && dictationRecording.Length<=TimeSpan.Zero) {
				//Nobody knows yet what the file holds: it is asked, and nothing is deleted before.
				TimeSpan timeSpanSaid=dictationRecorder.Elapsed;
				Length=timeSpanSaid;
				SetState(DictationFlowState.Sending);
				RunInBackground(() => LookAtFile(dictationClaim,timeSpanSaid)??DictationSendResult.CutShort(),ApplySent,
					ex => ApplySent(DictationSendResult.Failed(DictationTexts.NotFinished,true)),x => LetGo(dictationClaim,x));
				return;
			}
			Length=dictationRecording.Length;
			dictationClaim.Unsent.Seconds=dictationRecording.Length.TotalSeconds;
			if(dictationRecording.End==DictationRecorderEnd.WriteFailed) {
				_isCutShort=true;//the recorder closed the file whole, with what did reach the disk
			}
			SetState(DictationFlowState.Interrupted);//a crash before the answer finds the file as one while recording does
		}

		///<summary>The recorder, no longer the flow's: whoever takes it stops and disposes it in the background, since that can take seconds.</summary>
		private IDictationRecorder? TakeRecorder() {
			IDictationRecorder? dictationRecorder=_dictationRecorder;
			_dictationRecorder=null;
			if(dictationRecorder!=null) {
				dictationRecorder.LevelChanged-=Recorder_LevelChanged;
			}
			return dictationRecorder;
		}
		#endregion Recording

		#region Sending
		private DictationSender? MakeSender() {
			return _options.Setup.Folder==null ? null
				: new DictationSender(_options.Outbox,_options.Setup.Folder,_options.Client,_options.Setup.HasSpeakingProvider,_options.ActionLog) {
					TimeZoneRecorded=_options.TimeProvider.LocalTimeZone,
					JobKind=DictationListKinds.IsForList(Target.Kind) ? DictationListKinds.GetJobKind(Target.Kind,Target.ProcNum)
						: _options.Setup.AreDraftsOn && !_options.Setup.HasTemplateAnswers ? SpeechClient.KindTemplate : SpeechClient.KindNote };
		}

		///<summary>Sends the recording held; dictationRecorder: stopped first, null when the recording ended before.</summary>
		private void Send(IDictationRecorder? dictationRecorder=null) {
			DictationClaim dictationClaim=_dictationClaim!;
			dictationClaim.Unsent.ProvNum=ProvNum;
			TimeSpan timeSpanSaid=Length;
			Problem="";
			SetState(DictationFlowState.Sending);
			RunInBackground(() => {
				try {
					return StopAndSend(dictationClaim,dictationRecorder,timeSpanSaid);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					LogUnexpected("a recording could not be sent",ex);
					return DictationSendResult.Failed(DictationTexts.NotSent+" "+DictationTexts.KeptHere,true);
				}
			},ApplySent,ex => ApplySent(DictationSendResult.Failed(DictationTexts.NotSent+" "+DictationTexts.KeptHere,true)),x => LetGo(dictationClaim,x));
		}

		///<summary>What came of a recording whose window was closed meanwhile: one not sent is kept, and offered at the next start.</summary>
		private void LetGo(DictationClaim dictationClaim,DictationSendResult dictationSendResult) {
			if(dictationSendResult.Job!=null) {
				return;
			}
			if(dictationSendResult.CanRetry) {
				dictationClaim.Dispose();
			}
			else {
				_options.Outbox.DeleteIfNothing(dictationClaim);
			}
			_options.ActionInvoke(() => FailedAfterClose?.Invoke(dictationSendResult.Problem));
		}

		///<summary>In the background: stopping waits for the microphone's last piece. timeSpanSaid: how long was recorded, as the window showed it.</summary>
		private DictationSendResult StopAndSend(DictationClaim dictationClaim,IDictationRecorder? dictationRecorder,TimeSpan timeSpanSaid) {
			if(dictationRecorder!=null) {
				DictationRecording dictationRecording=dictationRecorder.Stop();
				dictationRecorder.Dispose();
				if(dictationRecording.Length>TimeSpan.Zero) {
					timeSpanSaid=dictationRecording.Length;
					dictationClaim.Unsent.Seconds=timeSpanSaid.TotalSeconds;
				}
				if(dictationRecording.End==DictationRecorderEnd.WriteFailed && dictationRecording.Length>TimeSpan.Zero) {
					return DictationSendResult.CutShort();
				}
			}
			if(dictationClaim.Unsent.GetStep()==DictationStep.Recording) {
				DictationSendResult? dictationSendResult=LookAtFile(dictationClaim,timeSpanSaid);
				if(dictationSendResult!=null) {
					return dictationSendResult;
				}
				_options.Outbox.SaveStep(dictationClaim.Unsent,DictationStep.Recorded);
			}
			DictationSender? dictationSender=MakeSender();
			if(dictationSender==null) {
				return DictationSendResult.Failed(SpeechEntry.GetUnavailableText(_options.Setup)+" "+DictationTexts.KeptHere,true);
			}
			string prompt="";
			try {
				prompt=_options.FuncPrompt();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				LogUnexpected("the prompt could not be made; the recording is sent without it",ex);
			}
			return dictationSender.Send(dictationClaim,prompt);
		}

		///<summary>A recording just ended: what its file holds, whatever the recorder said. Null: what was said, whole, so it can be sent. A file that is
		///still being written, or held by another program, is there to be sent with Retry; one that holds less than was said is only sent once staff say
		///so. Only a file seen to be empty, or gone, is a recording lost.</summary>
		private DictationSendResult? LookAtFile(DictationClaim dictationClaim,TimeSpan timeSpanSaid) {
			TimeSpan? timeSpanSound;
			try {
				timeSpanSound=DictationOutbox.GetSound(dictationClaim.PathWav);
			}
			catch(System.IO.FileNotFoundException) {
				return DictationSendResult.Failed(DictationTexts.LocalGone,false);
			}
			catch(Exception ex) when(ex is System.IO.IOException || ex is UnauthorizedAccessException) {
				LogUnexpected("a recording's file cannot be read yet",ex);
				return DictationSendResult.Failed(DictationTexts.NotFinished,true);
			}
			if(timeSpanSound==null) {
				return null;//not a file this program can judge: the transcription service does
			}
			if(timeSpanSound==TimeSpan.Zero) {
				return DictationSendResult.Failed(timeSpanSaid>TimeSpan.Zero ? DictationTexts.WriteFailed : DictationTexts.NothingRecorded,false);
			}
			dictationClaim.Unsent.Seconds=timeSpanSound.Value.TotalSeconds;
			return timeSpanSound.Value+LengthMissingAsked<timeSpanSaid ? DictationSendResult.CutShort() : null;
		}

		private void ApplySent(DictationSendResult dictationSendResult) {
			if(dictationSendResult.IsCutShort) {
				_isCutShort=true;
				Length=ODTimeSpan.FromSeconds(_dictationClaim!.Unsent.Seconds);
				SetState(DictationFlowState.Interrupted);
				return;
			}
			if(dictationSendResult.Job==null) {
				_dictationFailure=new DictationFailure(dictationSendResult.Problem,dictationSendResult.CanRetry,!dictationSendResult.CanRetry);
				SetState(DictationFlowState.Failed);
				return;
			}
			_dictationClaim=null;
			StartWaiting(dictationSendResult.Job);
		}

		///<summary>Retry: sends a recording not sent yet, or has a failed job transcribed again.</summary>
		public void Retry() {
			if((Actions & DictationActions.Retry)==0) {
				return;
			}
			if(_dictationClaim!=null) {
				Send();
				return;
			}
			long jobNum=Job!.JobNum;
			Act(() => {
				try {
					return _options.Client.RetryJob(jobNum);
				}
				catch(ApiException ex) when(ex.Status==409 && !ex.IsRecordBusy) {
					return _options.Client.GetJob(jobNum);//no longer Failed: another computer retried it
				}
			},StartWaiting,"The dictation could not be sent again");
		}
		#endregion Sending

		#region Waiting and the result
		private void StartWaiting(SpeechJob speechJob) {
			_dateTimeWaiting=_options.TimeProvider.GetUtcNow();
			_jobNumWaiting=speechJob.JobNum;
			if(_disposableEvents==null) {
				_disposableEvents=_options.Events?.Subscribe(ApplyEvents,() => {
					ReadJob();
					ReadTranscriber();
				});
			}
			ReadTranscriber();
			ApplyJob(speechJob);
		}

		private void ApplyEvents(IReadOnlyList<ApiEvent> listEvents) {
			foreach(ApiEvent apiEvent in listEvents) {
				if(apiEvent.Type==SpeechClient.EventTranscriber) {
					ReadTranscriber();
				}
				else if(apiEvent.Key==null || apiEvent.Key==_jobNumWaiting) {
					ReadJob();
				}
			}
		}

		private void ApplyJob(SpeechJob speechJob) {
			Job=speechJob;
			_dateTimeLastRead=_options.TimeProvider.GetUtcNow();
			if(speechJob.AudioSeconds!=null) {
				Length=ODTimeSpan.FromSeconds((double)speechJob.AudioSeconds.Value);
			}
			if(SpeechJobStates.IsClosed(speechJob.State)) {
				FailGone(DictationTexts.GetClosed(speechJob.State));
			}
			else if(speechJob.State==SpeechJobStates.Ready) {
				if(speechJob.Transcript==null) {
					//An answer without the text (createSpeechJob's, or a list's): the job is read whole.
					SetState(DictationFlowState.Waiting);
					ReadJob();
					return;
				}
				Text=DictationInsertion.Clean(speechJob.Transcript).Trim();
				SetState(DictationFlowState.Ready);
			}
			else if(speechJob.State==SpeechJobStates.Failed) {
				_dictationFailure=DictationTexts.GetFailure(speechJob.Failure?.Reason);
				SetState(DictationFlowState.Failed);
			}
			else {
				SetState(DictationFlowState.Waiting);
			}
		}

		private void FailGone(string text) {
			Job=null;
			Text="";
			_dictationFailure=new DictationFailure(text,false,false);
			SetState(DictationFlowState.Failed);
		}

		///<summary>Reads the job while it is waited for; an event during a read queues one more. A read that fails changes nothing: it is asked again.
		///</summary>
		private void ReadJob() {
			if(State!=DictationFlowState.Waiting && State!=DictationFlowState.Ready) {
				return;
			}
			if(IsBusy) {
				return;
			}
			if(_isReadingJob) {
				_isReadQueued=true;
				return;
			}
			_isReadingJob=true;
			_dateTimeLastRead=_options.TimeProvider.GetUtcNow();
			long jobNum=_jobNumWaiting;
			_options.ActionBackground(() => {
				SpeechJob? speechJob=null;
				bool isGone=false;
				try {
					speechJob=_options.Client.GetJob(jobNum,isBackground:true);
				}
				catch(ApiException ex) {
					isGone=ex.Status==404;
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					LogUnexpected("a job could not be read",ex);
				}
				_options.ActionInvoke(() => {
					_isReadingJob=false;
					bool isAgain=_isReadQueued;
					_isReadQueued=false;
					if(_isDisposed || IsBusy || jobNum!=_jobNumWaiting) {
						return;
					}
					if(State==DictationFlowState.Waiting) {
						if(isGone) {
							FailGone(DictationTexts.Gone);
						}
						else if(speechJob!=null && !(speechJob.State==SpeechJobStates.Ready && speechJob.Transcript==null)) {
							ApplyJob(speechJob);
						}
					}
					else if(State==DictationFlowState.Ready && speechJob!=null && SpeechJobStates.IsClosed(speechJob.State)) {
						ApplyJob(speechJob);//reviewed on another computer; the user's corrections are not overwritten by any other change
					}
					if(isAgain) {
						ReadJob();
					}
				});
			});
		}

		private void ReadTranscriber() {
			if(!_options.Setup.HasTranscriber || _isReadingTranscriber || _isDisposed) {
				return;
			}
			_isReadingTranscriber=true;
			_options.ActionBackground(() => {
				SpeechTranscriber? speechTranscriber=null;
				try {
					speechTranscriber=_options.Client.GetTranscriber(isBackground:true);
				}
				catch(ApiException ex) {
					_options.ActionLog("Dictation: the transcription computer's state could not be read: "+ex.ToLogLine());
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					LogUnexpected("the transcription computer's state could not be read",ex);
				}
				_options.ActionInvoke(() => {
					_isReadingTranscriber=false;
					if(!_isDisposed) {
						Transcriber=speechTranscriber;
						RaiseChanged();
					}
				});
			});
		}

		///<summary>About ten times a second while the window is open: the time, the limits, and reading a waiting job when no event came.</summary>
		public void Tick() {
			if(State==DictationFlowState.Recording) {
				Length=_dictationRecorder!.Elapsed;
				if(Length>=LimitStop) {
					IsStoppedAtLimit=true;
					StopAndSend();
					return;
				}
				TellActivity();
			}
			else if(State==DictationFlowState.Waiting) {
				TimeSpan timeSpan=_options.TimeProvider.GetUtcNow()-_dateTimeLastRead;
				if(timeSpan>=(_options.Events?.IsConnected==true ? PollStreamUp : PollStreamDown)) {
					ReadJob();
					if(_options.Events?.IsConnected!=true) {
						ReadTranscriber();
					}
				}
			}
			if(StatusText!=_statusDrawn) {
				RaiseChanged();
			}
		}

		private void TellActivity() {
			DateTimeOffset dateTimeNow=_options.TimeProvider.GetUtcNow();
			lock(_lockLevel) {
				if(IsPaused) {
					_isSoundHeard=false;//what came last before the pause
				}
				if(!_isSoundHeard || dateTimeNow-_dateTimeActivityTold<ActivityEvery) {
					return;
				}
				_isSoundHeard=false;
			}
			_dateTimeActivityTold=dateTimeNow;
			_options.ActionActivity();
		}
		#endregion Waiting and the result

		#region The review
		///<summary>Add to Note: textCorrected as it is in the window. The flow closes; the job is accepted when the note is saved (DictationNoteInserts,
		///DictationOutbox.QueueAccept). Returns the job's number, 0 when there is no text to add now.</summary>
		public long AddToNote(string textCorrected) {
			if((Actions & DictationActions.AddToNote)==0 || DictationInsertion.Clean(textCorrected).Trim()=="") {
				return 0;
			}
			long jobNum=Job!.JobNum;
			Finish(DictationFlowEnd.AddedToNote);
			return jobNum;
		}

		///<summary>Reads the recording for Play and gives it to actionPlay on the UI thread, unless the window went on meanwhile. Its file is closed by
		///then, so nothing holds it when the job is accepted or thrown away. start: where to play from; what is given says where it does start, which is the
		///beginning when the recording has no such place.</summary>
		public void Play(Action<DictationAudio> actionPlay,TimeSpan start=default) {
			if((Actions & DictationActions.Play)==0) {
				return;
			}
			SpeechJob speechJob=Job!;
			DictationFolder dictationFolder=_options.Setup.Folder!;
			_options.ActionBackground(() => {
				DictationAudio dictationAudio;
				try {
					dictationAudio=dictationFolder.ReadForPlayback(speechJob,_options.UserNum).From(start);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					LogUnexpected("a recording could not be read",ex);
					dictationAudio=DictationAudio.Refused(DictationFolder.TextNotReached);
				}
				_options.ActionInvoke(() => {
					if(State==DictationFlowState.Ready && ReferenceEquals(speechJob,Job)) {
						actionPlay(dictationAudio);
					}
				});
			});
		}

		///<summary>Throw Away, once staff said yes to DictationTexts.AskThrowAway. When the API does not answer nothing is thrown away.</summary>
		public void ThrowAway() {
			if(State==DictationFlowState.Interrupted) {
				Cancel();
				return;
			}
			if((Actions & DictationActions.ThrowAway)==0) {
				return;
			}
			SpeechJob? speechJob=Job;
			DictationClaim? dictationClaim=_dictationClaim;
			Act(() => {
				if(dictationClaim==null) {
					_options.Client.DiscardJob(speechJob!.JobNum);
				}
				else if(MakeSender() is DictationSender dictationSender) {
					dictationSender.ThrowAway(dictationClaim);
				}
				else {
					_options.Outbox.Delete(dictationClaim);
				}
				return "";
			},x => {
				_dictationClaim=null;
				Finish(DictationFlowEnd.ThrownAway);
			},"The dictation could not be thrown away");
		}
		#endregion The review

		#region Opening again
		///<summary>Opens a job of My dictations in the state it is in.</summary>
		public void OpenJob(long jobNum) {
			if(State!=DictationFlowState.New) {
				return;
			}
			SetState(DictationFlowState.Opening);
			RunInBackground(() => _options.Client.GetJob(jobNum),StartWaiting,ex => {
				bool isGone=(ex as ApiException)?.Status==404;
				string reason=ex is ApiException ? ex.Message : "";
				FailGone(isGone ? DictationTexts.Gone : ("The dictation could not be opened. "+reason).Trim());
			});
		}

		///<summary>Opens a recording never sent (DictationOutbox.GetUnsent): Retry sends it, Throw Away deletes it.</summary>
		public void OpenUnsent(string id) {
			if(State!=DictationFlowState.New) {
				return;
			}
			SetState(DictationFlowState.Opening);
			RunInBackground(() => new[] { _options.Outbox.TryClaim(id) },arrayClaims => {
				DictationClaim? dictationClaim=arrayClaims[0];
				if(dictationClaim==null) {
					FailGone(DictationTexts.InUse);
					return;
				}
				_dictationClaim=dictationClaim;
				_dateTimeRecorded=dictationClaim.Unsent.DateTimeCreated;
				ProvNum=dictationClaim.Unsent.ProvNum;
				Length=ODTimeSpan.FromSeconds(dictationClaim.Unsent.Seconds);
				_dictationFailure=new DictationFailure(DictationTexts.NotSent,true,false);
				SetState(DictationFlowState.Failed);
			},ex => FailGone(DictationTexts.InUse),arrayClaims => arrayClaims[0]?.Dispose());
		}
		#endregion Opening again

		#region Closing
		///<summary>Closes the window, with Close, Esc or its X. While recording nothing happens: ask first (MustAskOnClose). A recording being sent is
		///sent all the same; a result not reviewed stays in My dictations; a recording not sent stays on this computer.</summary>
		public void Close() {
			if(MustAskOnClose || State==DictationFlowState.Closed) {
				return;
			}
			if(State==DictationFlowState.Sending) {
				_dictationClaim=null;//the sending goes on and lets go of it
				Finish(DictationFlowEnd.InMyDictations);
				return;
			}
			if(_dictationClaim!=null) {
				bool isLost=_dictationFailure!=null && !_dictationFailure.CanRetry;
				DictationClaim dictationClaim=_dictationClaim;
				_dictationClaim=null;
				if(isLost) {
					Forget(() => _options.Outbox.DeleteIfNothing(dictationClaim));
				}
				else {
					dictationClaim.Dispose();
				}
				Finish(isLost ? DictationFlowEnd.Nothing : DictationFlowEnd.KeptHere);
				return;
			}
			Finish(Job==null ? DictationFlowEnd.Nothing : DictationFlowEnd.InMyDictations);
		}

		///<summary>Send, answered to the question of closing while recording: the window closes and the recording is sent.</summary>
		public void SendAndClose() {
			StopAndSend();
			Close();
		}

		private void Finish(DictationFlowEnd dictationFlowEnd) {
			End=dictationFlowEnd;
			_disposableEvents?.Dispose();
			_disposableEvents=null;
			IsBusy=false;
			_ticket++;
			SetState(DictationFlowState.Closed);
		}

		///<summary>The program is closing or the user logs off: a recording under way is stopped and kept on this computer, offered at the next start.
		///</summary>
		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			if(MustAskOnClose) {
				DictationClaim dictationClaim=_dictationClaim!;
				_dictationClaim=null;
				IDictationRecorder? dictationRecorder=TakeRecorder();
				//In the background, as every stop: when the program ends before it is done, the next start finds the file as a crash leaves it.
				Forget(() => {
					try {
						if(dictationRecorder!=null) {
							dictationClaim.Unsent.Seconds=dictationRecorder.Stop().Length.TotalSeconds;
							dictationRecorder.Dispose();
						}
						_options.Outbox.SaveStep(dictationClaim.Unsent,DictationStep.Recorded);
					}
					finally {
						dictationClaim.Dispose();
					}
				});
				Finish(DictationFlowEnd.KeptHere);
				return;
			}
			Close();
		}
		#endregion Closing

		#region Threads
		///<summary>Runs funcWork in the background, then on the UI thread actionApply with its result or actionFailed with its exception, unless the flow
		///went on meanwhile (another state's work, or closed): actionLate then gets the result, on the background's thread.</summary>
		private void RunInBackground<T>(Func<T> funcWork,Action<T> actionApply,Action<Exception> actionFailed,Action<T>? actionLate=null) where T:class {
			int ticket=++_ticket;
			_options.ActionBackground(() => {
				T? result=null;
				Exception? exception=null;
				try {
					result=funcWork();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					exception=ex;
					LogUnexpected("its work failed",ex);
				}
				_options.ActionInvoke(() => {
					if(ticket!=_ticket) {
						if(result!=null && actionLate!=null) {
							Forget(() => actionLate(result));
						}
						return;
					}
					if(result!=null) {
						actionApply(result);
					}
					else {
						actionFailed(exception!);
					}
				});
			});
		}

		///<summary>A button's work, with the state shown meanwhile and kept when it fails (Problem says why).</summary>
		private void Act<T>(Func<T> funcWork,Action<T> actionApply,string failed) where T:class {
			Problem="";
			IsBusy=true;
			RaiseChanged();
			RunInBackground(funcWork,x => {
				IsBusy=false;
				actionApply(x);
			},ex => {
				IsBusy=false;
				Problem=failed+(ex is ApiException ? ": "+ex.Message : ".");
				RaiseChanged();
			});
		}

		///<summary>Work nothing waits for; a failure is logged.</summary>
		private void Forget(Action action) {
			_options.ActionBackground(() => {
				try {
					action();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					LogUnexpected("work in the background failed",ex);
				}
			});
		}

		///<summary>The type alone: an exception's message can hold a path.</summary>
		private void LogUnexpected(string what,Exception ex) {
			string reason=ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name;
			_options.ActionLog("Dictation"+(_jobNumWaiting==0 ? "" : " (speech job "+_jobNumWaiting.ToString(CultureInfo.InvariantCulture)+")")+": "+what+": "+reason);
		}

		private void SetState(DictationFlowState dictationFlowState) {
			State=dictationFlowState;
			RaiseChanged();
		}

		private void RaiseChanged() {
			_statusDrawn=StatusText;
			Changed?.Invoke();
		}
		#endregion Threads
	}
}
