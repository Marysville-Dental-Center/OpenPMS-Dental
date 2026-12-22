// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3; scribing.md, section 9; docs/port-notes/SCRIBE-8.md): one recorded visit, from Record
// Visit to its job, without a window. The rules it keeps, whatever happens:
//   - Nobody is recorded who has not agreed: the patient's answer is read from the API before each recording, and no answer means no recording.
//   - Whoever says no is not recorded and nothing of them is kept: until "Did everyone agree?" was answered Yes, every end deletes the recording, and a crash
//     leaves one that VisitOutbox.Tidy deletes. Nothing of it was sent anywhere by then.
//   - It never runs on unnoticed or into another patient's visit: the bar (Indicator), the time limit, the appointment read again while it records, the
//     question when another patient is opened, and the end at log off. Where it could not be seen (a locked computer, a window without its bar) it is paused,
//     and before the Yes it is deleted; and no microphone opens on a computer that is locked or asleep.
// Its patient is the one it was started for, whoever is selected. The recording goes to this computer's disk; only when it is over is it copied and sent. The
// program calls Tick about ten times a second and draws what the properties say on every Changed. Every public member is called on the UI thread, and Changed
// comes on it; the API, the database, the folder and the disk are only reached in ActionBackground. Nothing here logs a patient or a text.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>One recorded visit: Start it, or open one that was not sent (OpenUnsent).</summary>
	public sealed class VisitRecordingFlow:IDisposable {
		///<summary>A quiet room gives some sound; a microphone that is off or muted gives none at all.</summary>
		public static readonly TimeSpan SilenceWarning=TimeSpan.FromSeconds(15);
		///<summary>How often the appointment is read again while it records.</summary>
		public static readonly TimeSpan AppointmentEvery=TimeSpan.FromSeconds(30);
		///<summary>How often the patient's answer is read again: they may decline at the front desk.</summary>
		public static readonly TimeSpan ConsentEvery=TimeSpan.FromMinutes(1);
		public static readonly TimeSpan RetryEvery=TimeSpan.FromMinutes(1);
		///<summary>How long the line to say stays after the recording goes on.</summary>
		public static readonly TimeSpan LineShown=TimeSpan.FromSeconds(30);
		private static readonly TimeSpan _noteAgain=TimeSpan.FromSeconds(10);
		///<summary>Someone reading aloud says about 15 characters in a second.</summary>
		private const int _charactersPerSecond=15;

		///<summary>Why it is paused; it records while there is none.</summary>
		[Flags]
		private enum Pauses {
			None=0,
			User=1,
			OtherMode=2,
			OtherPatient=4,
			///<summary>Someone at this computer would not see that it records (SetNotShown).</summary>
			NotShown=8,
		}

		private readonly VisitFlowOptions _options;
		private readonly VisitConsents _visitConsents;
		private readonly object _lockLevel=new object();
		private readonly HashSet<VisitOtherMode> _hashSetModes=new HashSet<VisitOtherMode>();
		private VisitSettings _visitSettings=VisitSettings.Off;
		private IDictationRecorder? _dictationRecorder;
		private DictationClaim? _dictationClaim;
		///<summary>This computer's one recording of a visit, for the other copies of the program; held while HasMicrophone.</summary>
		private IDisposable? _disposableComputer;
		private CancellationTokenSource? _cancellationTokenSource;
		private string _deviceId="";
		private Pauses _pauses;
		///<summary>Why not everyone at this computer sees that it records, "" when they do.</summary>
		private string _notShown="";
		private long _patNumSelected;
		///<summary>The other patient the user went on recording beside, until any other patient, or none, is selected.</summary>
		private long _patNumKept;
		private DateTimeOffset _dateTimeKept;
		private DateTimeOffset _dateTimeOtherPatientAsked;
		private DateTimeOffset _dateTimeAnswerBy;
		private DateTimeOffset _dateTimeLineUntil;
		private DateTimeOffset _dateTimeAppointmentRead;
		private DateTimeOffset _dateTimeConsentRead;
		private DateTimeOffset _dateTimeRetry;
		private DateTimeOffset _dateTimeNoteAgreed;
		private bool _isReadingAppointment;
		private bool _isReadingConsent;
		///<summary>That everyone agreed could not be written beside the recording yet.</summary>
		private bool _isAgreedToNote;
		private bool _isRetriedAlone;
		private bool _isThrowAwayAsked;
		private bool _isCutShort;
		private bool _isDisposed;
		private float _level;
		private DateTimeOffset _dateTimeLastSound;
		private bool _isSoundHeard;
		private DateTimeOffset _dateTimeActivityTold;
		private VisitCopyProgress? _visitCopyProgress;
		private string _statusDrawn="";
		///<summary>Which piece of background work the state waits for: an answer to an earlier one is not applied.</summary>
		private int _ticket;

		public VisitRecordingFlow(VisitFlowOptions visitFlowOptions) {
			_options=visitFlowOptions;
			_visitConsents=new VisitConsents(visitFlowOptions.Client,visitFlowOptions.ActionLog);
			_patNumSelected=visitFlowOptions.PatNumSelected;
			PatNum=visitFlowOptions.PatNum;
			AptNum=visitFlowOptions.AptNum;
		}

		///<summary>The state, a text, the bar or the buttons changed: draw again.</summary>
		public event Action? Changed;

		#region What is shown
		public VisitFlowState State { get; private set; }=VisitFlowState.New;
		public VisitFlowEnd End { get; private set; }
		public VisitStopReason StopReason { get; private set; }
		///<summary>The recording's patient and appointment, whoever is selected.</summary>
		public long PatNum { get; private set; }
		public long AptNum { get; private set; }
		///<summary>The recording's job, once Sent.</summary>
		public long JobNum { get; private set; }
		///<summary>Why it is Refused or NotSent, or why an answer was not saved, in staff words; "" otherwise.</summary>
		public string Problem { get; private set; }="";
		///<summary>An answer is being saved: every button but Close is off.</summary>
		public bool IsBusy { get; private set; }
		///<summary>What was recorded so far, without the pauses.</summary>
		public TimeSpan Length { get; private set; }
		///<summary>When the recording began, in the practice's time, also of one opened again days later (OpenUnsent); the least value before.</summary>
		public DateTime DateTimeRecorded { get; private set; }
		///<summary>The patient's answer, as read for this recording; null before.</summary>
		public VisitConsent? Consent { get; private set; }
		///<summary>How long "Did everyone agree?" is still waited for; zero when it is not asked.</summary>
		public TimeSpan AnswerLeft {
			get {
				return State==VisitFlowState.Announcing ? GetLeft(_dateTimeAnswerBy) : TimeSpan.Zero;
			}
		}

		///<summary>How long until the recording is paused, while another patient is open and nobody has answered; zero otherwise.</summary>
		public TimeSpan OtherPatientLeft {
			get {
				return State==VisitFlowState.Recording && IsOtherPatientAsked && !IsPaused
					? GetLeft(_dateTimeOtherPatientAsked+_visitSettings.OtherPatientWithin) : TimeSpan.Zero;
			}
		}

		private TimeSpan GetLeft(DateTimeOffset dateTimeUntil) {
			TimeSpan timeSpan=dateTimeUntil-_options.TimeProvider.GetUtcNow();
			return timeSpan>TimeSpan.Zero ? timeSpan : TimeSpan.Zero;
		}

		///<summary>What to say now that the recording goes on, the practice's line; "" otherwise.</summary>
		public string LineToSay { get; private set; }="";
		///<summary>Another patient was opened: Stop, or Keep Recording (AnswerOtherPatient).</summary>
		public bool IsOtherPatientAsked { get; private set; }

		public bool IsPaused {
			get {
				return State==VisitFlowState.Recording && _pauses!=Pauses.None;
			}
		}

		///<summary>The microphone is the visit's: anything else that wants it asks first (BeginOther).</summary>
		public bool HasMicrophone {
			get {
				return State==VisitFlowState.Opening || State==VisitFlowState.Announcing || State==VisitFlowState.Recording;
			}
		}

		///<summary>The practice's consent text, shown while Consent; "" otherwise.</summary>
		public string ConsentText {
			get {
				return State==VisitFlowState.Consent ? _visitSettings.ConsentText : "";
			}
		}

		///<summary>What is read aloud while Announcing; "" otherwise.</summary>
		public string Announcement {
			get {
				return State==VisitFlowState.Announcing ? _visitSettings.Announcement : "";
			}
		}

		///<summary>The level now, 0 to 1, for the meter; 0 when nothing is recorded.</summary>
		public float Level {
			get {
				lock(_lockLevel) {
					return (State==VisitFlowState.Announcing || State==VisitFlowState.Recording) && !IsPaused ? _level : 0;
				}
			}
		}

		///<summary>The state's line; once Closed, what staff do not know yet of how it ended.</summary>
		public string StatusText {
			get {
				switch(State) {
					case VisitFlowState.Checking:
						return VisitTexts.Checking;
					case VisitFlowState.Refused:
						return Problem;
					case VisitFlowState.Consent:
						return Problem!="" ? Problem : Consent?.State==VisitConsentState.TextChanged ? VisitTexts.AskConsentAgain : VisitTexts.AskConsent;
					case VisitFlowState.Opening:
						return DictationTexts.Starting;
					case VisitFlowState.Announcing:
					case VisitFlowState.Recording:
						return GetNotice();
					case VisitFlowState.Sending:
						return _isThrowAwayAsked ? VisitTexts.Deleting : VisitTexts.GetSending(_visitCopyProgress);
					case VisitFlowState.NotSent:
						return _isRetriedAlone ? Problem+" "+VisitTexts.TriedAgain : Problem;
					case VisitFlowState.Closed:
						return VisitTexts.GetEnd(End,StopReason,Length,_visitSettings.MaxMinutes,_isCutShort);
				}
				return "";
			}
		}

		///<summary>What stands beside the time while it records, the most pressing first; "" for nothing.</summary>
		private string GetNotice() {
			if((_pauses & Pauses.NotShown)!=0) {
				return _notShown;
			}
			if(IsOtherPatientAsked) {
				return IsPaused ? VisitTexts.PausedOtherPatient : VisitTexts.AskOtherPatient;
			}
			if(IsPaused) {
				return _pauses==Pauses.OtherMode ? VisitTexts.PausedOther : VisitTexts.Paused;
			}
			bool isSilent;
			lock(_lockLevel) {
				isSilent=_options.TimeProvider.GetUtcNow()-_dateTimeLastSound>=SilenceWarning;
			}
			if(isSilent) {
				return VisitTexts.NoSound;
			}
			if(Length>=VisitRules.GetLimitWarning(_visitSettings.MaxMinutes)) {
				return VisitTexts.GetLimitNear(_visitSettings.MaxMinutes,VisitRules.GetLimit(_visitSettings.MaxMinutes)-Length);
			}
			return LineToSay=="" ? "" : VisitTexts.SayLine+LineToSay;
		}

		///<summary>For the bar across every window.</summary>
		public VisitIndicator Indicator {
			get {
				if(State!=VisitFlowState.Announcing && State!=VisitFlowState.Recording) {
					return VisitIndicator.None;
				}
				string notice=GetNotice();
				return new VisitIndicator(true,PatNum,_options.PatientName,Length,IsPaused,
					notice=="" && State==VisitFlowState.Announcing ? VisitTexts.AskEveryone : notice);
			}
		}

		///<summary>The buttons the state has.</summary>
		public VisitActions Actions {
			get {
				if(IsBusy) {
					return VisitActions.Close;
				}
				switch(State) {
					case VisitFlowState.New:
					case VisitFlowState.Checking:
					case VisitFlowState.Opening:
						return VisitActions.Close;
					case VisitFlowState.Refused:
						return VisitActions.Retry | VisitActions.Close;
					case VisitFlowState.Consent:
						return VisitActions.AnswerConsent | VisitActions.Close;
					case VisitFlowState.Announcing:
						return VisitActions.AnswerEveryone | (IsOtherPatientAsked ? VisitActions.AnswerOtherPatient : VisitActions.None);
					case VisitFlowState.Recording:
						VisitActions visitActions=VisitActions.Stop | VisitActions.ThrowAway;
						if(IsOtherPatientAsked) {
							return visitActions | VisitActions.AnswerOtherPatient;//Keep Recording also ends the pause
						}
						if((_pauses & (Pauses.User | Pauses.OtherPatient))!=0) {
							return visitActions | VisitActions.Resume;
						}
						return _pauses==Pauses.None ? visitActions | VisitActions.Pause : visitActions;
					case VisitFlowState.Sending:
						return _isThrowAwayAsked ? VisitActions.None : VisitActions.ThrowAway;
					case VisitFlowState.NotSent:
						return VisitActions.Retry | VisitActions.ThrowAway | VisitActions.Close;
				}
				return VisitActions.None;
			}
		}
		#endregion What is shown

		#region Before it records
		///<summary>Record Visit: checks, asks the patient where they have not agreed to the practice's text of now, and records from deviceId ("" is Windows'
		///default). Again after a refusal.</summary>
		public void Start(string deviceId) {
			if(State!=VisitFlowState.New && State!=VisitFlowState.Refused) {
				return;
			}
			_deviceId=deviceId;
			Check();
		}

		///<summary>What one check read.</summary>
		private sealed class Checked {
			public string Problem="";
			public VisitSettings Settings=VisitSettings.Off;
			public VisitConsent? Consent;
			///<summary>Who recorded a decline.</summary>
			public string UserName="";
		}

		private void Check() {
			Problem="";
			string problem=SpeechEntry.GetUnavailableText(_options.Setup);
			problem=problem=="" ? _options.FuncOtherRecording() : problem;
			if(problem!="") {
				Refuse(problem);
				return;
			}
			SetState(VisitFlowState.Checking);
			RunInBackground(CheckInBackground,ApplyChecked,ex => Refuse(VisitTexts.CheckFailed));
		}

		private Checked CheckInBackground() {
			Checked checkedNow=new Checked();
			VisitAppointment? visitAppointment=_options.FuncReadAppointment(AptNum);
			checkedNow.Problem=VisitRules.GetAppointmentProblem(visitAppointment,PatNum,GetToday());
			if(checkedNow.Problem!="") {
				return checkedNow;
			}
			long bytesFree=_options.FuncBytesFree();
			if(bytesFree>=0 && bytesFree<VisitRules.MinBytesFree) {
				checkedNow.Problem=VisitTexts.DiskFull;
				return checkedNow;
			}
			VisitSettings? visitSettings=ReadSettings();
			if(visitSettings==null) {
				checkedNow.Problem=VisitTexts.SettingsNotRead;
				return checkedNow;
			}
			checkedNow.Settings=visitSettings;
			checkedNow.Problem=VisitRules.GetSettingsProblem(visitSettings,visitAppointment!.AppointmentTypeNum);
			if(checkedNow.Problem!="") {
				return checkedNow;
			}
			checkedNow.Consent=_visitConsents.Read(PatNum,visitSettings.ConsentVersion);
			if(checkedNow.Consent.State==VisitConsentState.Declined) {
				checkedNow.UserName=_options.FuncUserName(checkedNow.Consent.Answer!.UserNum);
			}
			return checkedNow;
		}

		///<summary>Null when the API does not give them.</summary>
		private VisitSettings? ReadSettings() {
			try {
				try {
					return _options.FuncReadSettings();
				}
				catch(ApiException ex) when(ApiSession.IsTimedOutException(ex)) {
					return _options.FuncReadSettings();//the session was idle past its time-out, which only a call finds out; whoever pressed uses the program
				}
			}
			catch(ApiException ex) {
				LogUnexpected("the settings could not be read",ex);
				return null;
			}
		}

		private void ApplyChecked(Checked checkedNow) {
			_visitSettings=checkedNow.Settings;
			Consent=checkedNow.Consent;
			string problem=checkedNow.Problem;
			if(problem=="" && Consent!.State==VisitConsentState.Unreachable) {
				problem=Consent.Problem;
			}
			if(problem=="" && Consent!.State==VisitConsentState.Declined) {
				problem=VisitTexts.GetDeclined(Consent.Answer,checkedNow.UserName,CultureInfo.CurrentCulture,_options.TimeProvider.LocalTimeZone);
			}
			if(problem=="" && IsOtherPatientSelected()) {
				problem=VisitTexts.OtherPatientOpen;
			}
			if(problem=="" && _notShown!="") {
				problem=VisitTexts.LockedMeanwhile;
			}
			if(problem=="" && Consent!.State!=VisitConsentState.Agreed) {
				SetState(VisitFlowState.Consent);
				return;
			}
			if(problem=="") {
				problem=_options.FuncOtherRecording();//a dictation may have started since
			}
			if(problem=="" && _options.FuncTakeComputer!=null) {
				_disposableComputer=_options.FuncTakeComputer();
				problem=_disposableComputer==null ? VisitTexts.OtherCopy : "";
			}
			if(problem!="") {
				Refuse(problem);
				return;
			}
			SetState(VisitFlowState.Opening);
			RunInBackground(OpenMicrophone,ApplyOpened,ex => Refuse(VisitTexts.FileFailed),x => Drop(x.Recorder,x.Claim));
		}

		///<summary>What the patient answered to ConsentText. Agreed is recorded and then everything is checked again, the answer itself too, before anything is
		///recorded. Declined is recorded and ends it. When the API does not take the answer, nothing is recorded and Problem says why.</summary>
		public void AnswerConsent(VisitConsentAnswer visitConsentAnswer) {
			if((Actions & VisitActions.AnswerConsent)==0) {
				return;
			}
			if(visitConsentAnswer==VisitConsentAnswer.NotNow) {
				Finish(VisitFlowEnd.NotStarted);
				return;
			}
			bool isAgreed=visitConsentAnswer==VisitConsentAnswer.Agreed;
			int consentVersion=_visitSettings.ConsentVersion;
			Problem="";
			IsBusy=true;
			RaiseChanged();
			RunInBackground(() => {
				Checked checkedNow=new Checked { Consent=_visitConsents.Record(PatNum,isAgreed,consentVersion,out bool isTextChanged) };
				if(isTextChanged) {
					checkedNow.Settings=ReadSettings()??VisitSettings.Off;
				}
				return checkedNow;
			},checkedNow => {
				IsBusy=false;
				if(checkedNow.Consent!.State==VisitConsentState.Unreachable) {
					Problem=checkedNow.Consent.Problem;
					if(checkedNow.Settings.ConsentText!="" && checkedNow.Settings.ConsentVersion>0) {
						_visitSettings=checkedNow.Settings;//the new text is shown
					}
					RaiseChanged();
					return;
				}
				if(isAgreed) {
					Check();
				}
				else {
					Consent=checkedNow.Consent;
					Finish(VisitFlowEnd.PatientDeclined);
				}
			},ex => {
				IsBusy=false;
				Problem=VisitTexts.ConsentUnusable;
				RaiseChanged();
			});
		}

		private void Refuse(string problem) {
			Problem=problem;
			SetState(VisitFlowState.Refused);
		}

		///<summary>A microphone opened for the recording, or why it was not.</summary>
		private sealed class OpenedMicrophone {
			public IDictationRecorder? Recorder;
			public DictationClaim? Claim;
			public string Problem="";
			///<summary>Set on the UI thread, when the recording ended before its start was applied there.</summary>
			public DictationRecording? EndedEarly;
		}

		///<summary>In the background: opening a microphone, a Bluetooth one above all, can take seconds.</summary>
		private OpenedMicrophone OpenMicrophone() {
			OpenedMicrophone openedMicrophone=new OpenedMicrophone { Claim=_options.Outbox.Begin(PatNum,AptNum,_options.ProvNum) };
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
				openedMicrophone.Problem=dictationRecorder.Start(_deviceId,openedMicrophone.Claim.PathWav);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Drop(openedMicrophone.Recorder,openedMicrophone.Claim);
				throw;
			}
			if(openedMicrophone.Problem!="") {
				Drop(openedMicrophone.Recorder,openedMicrophone.Claim);
			}
			return openedMicrophone;
		}

		private void ApplyOpened(OpenedMicrophone openedMicrophone) {
			if(openedMicrophone.Problem!="") {
				Refuse(openedMicrophone.Problem);
				return;
			}
			if(IsOtherPatientSelected()) {
				InBackground(() => Drop(openedMicrophone.Recorder,openedMicrophone.Claim));
				Refuse(VisitTexts.OtherPatientOpen);
				return;
			}
			_dictationRecorder=openedMicrophone.Recorder;
			_dictationClaim=openedMicrophone.Claim;
			NoteWhenRecorded(_dictationClaim!);
			_patNumKept=0;
			Length=TimeSpan.Zero;
			DateTimeOffset dateTimeNow=_options.TimeProvider.GetUtcNow();
			_dateTimeAnswerBy=dateTimeNow+_visitSettings.AgreeWithin+new TimeSpan(0,0,_visitSettings.Announcement.Length/_charactersPerSecond);
			_dateTimeAppointmentRead=dateTimeNow;
			_dateTimeConsentRead=dateTimeNow;
			lock(_lockLevel) {
				_dateTimeLastSound=dateTimeNow;
				_isSoundHeard=false;
			}
			SetState(VisitFlowState.Announcing);
			if(openedMicrophone.EndedEarly!=null) {
				EndEarly(openedMicrophone.Recorder!,openedMicrophone.EndedEarly);
			}
		}
		#endregion Before it records

		#region While it records
		///<summary>"Did everyone agree?" Yes: it goes on. No: it is deleted at once; nothing of it was sent.</summary>
		public void AnswerEveryoneAgreed(bool isAgreed) {
			if((Actions & VisitActions.AnswerEveryone)==0) {
				return;
			}
			if(!isAgreed) {
				DeleteNow(VisitFlowEnd.NotAgreed,VisitStopReason.User);
				return;
			}
			_dictationClaim!.Unsent.IsAgreed=true;
			NoteAgreed();
			SetState(VisitFlowState.Recording);
		}

		private void NoteWhenRecorded(DictationClaim dictationClaim) {
			DateTimeRecorded=TimeZoneInfo.ConvertTime(dictationClaim.Unsent.DateTimeCreated,_options.TimeProvider.LocalTimeZone).DateTime;
		}

		///<summary>Writes the Yes beside the recording. Until that is done a crash loses the recording, and never keeps one without it; so it is tried again
		///while it fails.</summary>
		private void NoteAgreed() {
			DictationClaim dictationClaim=_dictationClaim!;
			_dateTimeNoteAgreed=_options.TimeProvider.GetUtcNow();
			_isAgreedToNote=false;
			InBackground(() => {
				try {
					_options.Outbox.Save(dictationClaim.Unsent);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					LogUnexpected("that everyone agreed could not be noted yet",ex);
					_options.ActionInvoke(() => _isAgreedToNote=true);
				}
			});
		}

		public void Pause() {
			if((Actions & VisitActions.Pause)!=0) {
				SetPauses(_pauses | Pauses.User);
			}
		}

		///<summary>The recording goes on, and LineToSay is said.</summary>
		public void Resume() {
			if((Actions & VisitActions.Resume)!=0) {
				SetPauses(_pauses & (Pauses.OtherMode | Pauses.NotShown));
			}
		}

		///<summary>Not everyone at this computer can see that it records: a window without its bar, or, with isGoingOn false, a computer that is locked or asleep.
		///problem: which, in staff words; it is paused until it is seen again (""). Then it goes on by itself, with LineToSay, or, with isGoingOn false, waits
		///for Resume. Until everyone is known to have agreed it is deleted instead: only the announcement was read, and that has to be whole on the recording.
		///A microphone that is just being opened is let go of; before that none is opened while there is a problem.</summary>
		public void SetNotShown(string problem,bool isGoingOn=true) {
			if(problem==_notShown) {
				return;
			}
			_notShown=problem;
			if(problem!="" && State==VisitFlowState.Opening) {
				_ticket++;//what comes of the opening is dropped
				Refuse(VisitTexts.LockedMeanwhile);
				return;
			}
			if(problem!="" && State==VisitFlowState.Announcing) {
				StopFor(isGoingOn ? VisitStopReason.BarNotShown : VisitStopReason.ComputerLocked);
				return;
			}
			if(State!=VisitFlowState.Recording) {
				return;
			}
			if(problem!="") {
				SetPauses(_pauses | Pauses.NotShown);
				return;
			}
			Pauses pauses=_pauses & ~Pauses.NotShown;
			SetPauses(isGoingOn ? pauses : pauses | Pauses.User);
		}

		private void SetPauses(Pauses pauses) {
			bool wasPaused=_pauses!=Pauses.None;
			_pauses=pauses;
			bool isPaused=_pauses!=Pauses.None;
			if(isPaused && !wasPaused) {
				LineToSay="";
				_dictationRecorder!.Pause();
			}
			if(!isPaused && wasPaused) {
				DateTimeOffset dateTimeNow=_options.TimeProvider.GetUtcNow();
				lock(_lockLevel) {
					_dateTimeLastSound=dateTimeNow;
				}
				LineToSay=_visitSettings.ResumeLine;//said once the recording runs again, so it is in it
				_dateTimeLineUntil=dateTimeNow+LineShown;
				_dictationRecorder!.Resume();
			}
			RaiseChanged();
		}

		///<summary>A dictation, voice perio or observations want the microphone. "" when they may start: a visit's recording is paused until EndOther. Else why
		///not, in staff words. Ask also when no visit is recorded: the answer is "".</summary>
		public string BeginOther(VisitOtherMode visitOtherMode) {
			switch(State) {
				case VisitFlowState.Announcing:
					return VisitTexts.AnswerFirst;
				case VisitFlowState.Checking:
				case VisitFlowState.Consent:
				case VisitFlowState.Opening:
					return VisitTexts.StartingFirst;
				case VisitFlowState.Recording:
					_hashSetModes.Add(visitOtherMode);
					SetPauses(_pauses | Pauses.OtherMode);
					break;
			}
			return "";
		}

		///<summary>The microphone is free again: the visit's recording goes on by itself, with LineToSay, unless the user had paused it or another patient is
		///open.</summary>
		public void EndOther(VisitOtherMode visitOtherMode) {
			if(!_hashSetModes.Remove(visitOtherMode) || _hashSetModes.Count>0 || State!=VisitFlowState.Recording) {
				return;
			}
			SetPauses(_pauses & ~Pauses.OtherMode);
		}

		///<summary>The program shows another patient now, 0 for none. The recording stays its own patient's; the user is asked whether to stop it, and it is
		///paused when nobody answers. Back at its own patient the question is gone; what was paused goes on with Resume.</summary>
		public void SelectPatient(long patNum) {
			if(patNum==_patNumSelected) {
				return;
			}
			_patNumSelected=patNum;
			if(patNum!=_patNumKept) {
				_patNumKept=0;//that chart was looked at and left; opened again, it may be that patient's own visit
			}
			if(State!=VisitFlowState.Announcing && State!=VisitFlowState.Recording) {
				return;
			}
			AskOtherPatient();
			RaiseChanged();
		}

		private void AskOtherPatient() {
			DateTimeOffset dateTimeNow=_options.TimeProvider.GetUtcNow();
			bool isAsked=IsOtherPatientSelected() && (_patNumSelected!=_patNumKept || dateTimeNow-_dateTimeKept>=_options.OtherPatientKept);
			if(isAsked && !IsOtherPatientAsked) {
				_dateTimeOtherPatientAsked=dateTimeNow;
			}
			IsOtherPatientAsked=isAsked;
		}

		private bool IsOtherPatientSelected() {
			return _patNumSelected!=0 && _patNumSelected!=PatNum;
		}

		///<summary>"Another patient is open now. Stop this recording?" isStop false: Keep Recording, for this patient as long as they
		///stay selected (their own visit can come later), and VisitFlowOptions.OtherPatientKept at most.</summary>
		public void AnswerOtherPatient(bool isStop) {
			if((Actions & VisitActions.AnswerOtherPatient)==0) {
				return;
			}
			if(isStop) {
				StopFor(VisitStopReason.OtherPatient);
				return;
			}
			_patNumKept=_patNumSelected;
			_dateTimeKept=_options.TimeProvider.GetUtcNow();
			IsOtherPatientAsked=false;
			SetPauses(_pauses & ~Pauses.OtherPatient);
		}

		///<summary>About ten times a second while there is a flow: the time, the limits, the questions nobody answered, and what is read again.</summary>
		public void Tick() {
			DateTimeOffset dateTimeNow=_options.TimeProvider.GetUtcNow();
			if(State==VisitFlowState.Announcing || State==VisitFlowState.Recording) {
				Length=_dictationRecorder!.Elapsed;
				if(State==VisitFlowState.Announcing && dateTimeNow>=_dateTimeAnswerBy) {
					DeleteNow(VisitFlowEnd.NoAnswer,VisitStopReason.None);
					return;
				}
				if(Length>=VisitRules.GetLimit(_visitSettings.MaxMinutes)) {
					StopFor(VisitStopReason.TimeLimit);
					return;
				}
				TickRecording(dateTimeNow);
			}
			else if(State==VisitFlowState.NotSent && _isRetriedAlone && dateTimeNow>=_dateTimeRetry) {
				Send(null);
				return;
			}
			if(StatusText!=_statusDrawn) {
				RaiseChanged();
			}
		}

		private void TickRecording(DateTimeOffset dateTimeNow) {
			TellActivity(dateTimeNow);
			if(!IsOtherPatientAsked && IsOtherPatientSelected()) {
				AskOtherPatient();
				if(IsOtherPatientAsked) {
					RaiseChanged();
				}
			}
			if(State==VisitFlowState.Recording && IsOtherPatientAsked && (_pauses & Pauses.OtherPatient)==0
				&& dateTimeNow-_dateTimeOtherPatientAsked>=_visitSettings.OtherPatientWithin)
			{
				SetPauses(_pauses | Pauses.OtherPatient);
			}
			if(LineToSay!="" && dateTimeNow>=_dateTimeLineUntil) {
				LineToSay="";
			}
			if(_isAgreedToNote && dateTimeNow-_dateTimeNoteAgreed>=_noteAgain) {
				NoteAgreed();
			}
			if(dateTimeNow-_dateTimeAppointmentRead>=AppointmentEvery) {
				ReadAppointment();
			}
			if(dateTimeNow-_dateTimeConsentRead>=ConsentEvery) {
				ReadConsent();
			}
		}

		///<summary>The appointment changed, here or on another computer (a signal): read again now, and by itself every AppointmentEvery. Set complete, or
		///moved: the recording stops. A read that fails changes nothing.</summary>
		public void ReadAppointment() {
			if((State!=VisitFlowState.Announcing && State!=VisitFlowState.Recording) || _isReadingAppointment) {
				return;
			}
			_isReadingAppointment=true;
			_dateTimeAppointmentRead=_options.TimeProvider.GetUtcNow();
			IDictationRecorder dictationRecorder=_dictationRecorder!;
			InBackground(() => {
				VisitStopReason visitStopReason=VisitStopReason.None;
				try {
					visitStopReason=VisitRules.GetStop(_options.FuncReadAppointment(AptNum),PatNum,GetToday());
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					LogUnexpected("the appointment could not be read again",ex);
				}
				_options.ActionInvoke(() => {
					_isReadingAppointment=false;
					if(visitStopReason!=VisitStopReason.None && ReferenceEquals(dictationRecorder,_dictationRecorder)) {
						StopFor(visitStopReason);
					}
				});
			});
		}

		///<summary>An answer was recorded somewhere (SpeechClient.EventConsent): read again now, and by itself every ConsentEvery. A decline deletes the
		///recording. While the API does not answer, the agreement read at the start stands.</summary>
		public void ReadConsent() {
			if((State!=VisitFlowState.Announcing && State!=VisitFlowState.Recording) || _isReadingConsent) {
				return;
			}
			_isReadingConsent=true;
			_dateTimeConsentRead=_options.TimeProvider.GetUtcNow();
			IDictationRecorder dictationRecorder=_dictationRecorder!;
			InBackground(() => {
				VisitConsentState visitConsentState=VisitConsentState.Unreachable;
				try {
					visitConsentState=_visitConsents.Read(PatNum,_visitSettings.ConsentVersion,isBackground:true).State;
				}
				finally {
					_options.ActionInvoke(() => {
						_isReadingConsent=false;
						if(visitConsentState==VisitConsentState.Declined && ReferenceEquals(dictationRecorder,_dictationRecorder)) {
							DeleteNow(VisitFlowEnd.PatientDeclined,VisitStopReason.None);
						}
					});
				}
			});
		}

		private void Recorder_LevelChanged(float level) {
			DateTimeOffset dateTimeNow=_options.TimeProvider.GetUtcNow();
			lock(_lockLevel) {
				_level=level;
				if(level>DictationJobFlow.LevelFloor) {
					_dateTimeLastSound=dateTimeNow;
					_isSoundHeard=true;
				}
			}
		}

		private void TellActivity(DateTimeOffset dateTimeNow) {
			lock(_lockLevel) {
				if(IsPaused) {
					_isSoundHeard=false;//what came last before the pause
				}
				if(!_isSoundHeard || dateTimeNow-_dateTimeActivityTold<DictationJobFlow.ActivityEvery) {
					return;
				}
				_isSoundHeard=false;
			}
			_dateTimeActivityTold=dateTimeNow;
			_options.ActionActivity();
		}
		#endregion While it records

		#region Every way it ends
		///<summary>Stop: the recording is over and is sent.</summary>
		public void Stop() {
			if((Actions & VisitActions.Stop)!=0) {
				StopFor(VisitStopReason.User);
			}
		}

		///<summary>It ends for this reason: sent, or, while nobody is known to have agreed, deleted.</summary>
		private void StopFor(VisitStopReason visitStopReason) {
			if(State==VisitFlowState.Announcing) {
				DeleteNow(VisitFlowEnd.NoAnswer,visitStopReason);
				return;
			}
			if(State!=VisitFlowState.Recording) {
				return;
			}
			StopReason=visitStopReason;
			IDictationRecorder dictationRecorder=TakeRecorder()!;
			Length=dictationRecorder.Elapsed;
			Send(dictationRecorder);
		}

		///<summary>The microphone is gone, or the disk is full. Nobody can say an hour's conversation again, so what there is of it is sent without asking, and
		///staff are told that the rest is missing.</summary>
		private void EndEarly(IDictationRecorder dictationRecorder,DictationRecording dictationRecording) {
			if(!ReferenceEquals(dictationRecorder,_dictationRecorder)) {
				return;
			}
			Length=dictationRecording.Length>TimeSpan.Zero ? dictationRecording.Length : dictationRecorder.Elapsed;
			VisitStopReason visitStopReason=dictationRecording.End==DictationRecorderEnd.WriteFailed ? VisitStopReason.DiskFull : VisitStopReason.MicrophoneLost;
			if(State==VisitFlowState.Announcing) {
				DeleteNow(VisitFlowEnd.NoAnswer,visitStopReason);
			}
			else if(State==VisitFlowState.Recording) {
				StopReason=visitStopReason;
				Send(TakeRecorder());
			}
		}

		///<summary>Stop and delete, once staff said yes to VisitTexts.AskStopAndDelete: nothing is kept. A job that was made meanwhile is thrown away.</summary>
		public void ThrowAway() {
			if((Actions & VisitActions.ThrowAway)==0) {
				return;
			}
			if(State==VisitFlowState.Sending) {
				_isThrowAwayAsked=true;
				_cancellationTokenSource?.Cancel();
				DictationUnsent dictationUnsent=_dictationClaim!.Unsent;
				InBackground(() => _options.Outbox.NoteToDelete(dictationUnsent));//a crash before the sending ends must not offer it again
				RaiseChanged();
				return;
			}
			DeleteNow(VisitFlowEnd.ThrownAway,VisitStopReason.User);
		}

		///<summary>The recorder, no longer the flow's: whoever takes it stops and disposes it in the background, since that can take seconds.</summary>
		private IDictationRecorder? TakeRecorder() {
			IDictationRecorder? dictationRecorder=_dictationRecorder;
			_dictationRecorder=null;
			if(dictationRecorder!=null) {
				dictationRecorder.LevelChanged-=Recorder_LevelChanged;
			}
			IsOtherPatientAsked=false;
			LineToSay="";
			_pauses=Pauses.None;
			_hashSetModes.Clear();
			_isAgreedToNote=false;
			return dictationRecorder;
		}

		private void DeleteNow(VisitFlowEnd visitFlowEnd,VisitStopReason visitStopReason) {
			StopReason=visitStopReason;
			IDictationRecorder? dictationRecorder=TakeRecorder();
			DictationClaim? dictationClaim=_dictationClaim;
			_dictationClaim=null;
			InBackground(() => Drop(dictationRecorder,dictationClaim));
			Finish(visitFlowEnd);
		}

		///<summary>Ends a recording nobody wants and deletes its files. In the background. It is noted as one to delete before the microphone is waited for, so a
		///crash meanwhile, or a file that cannot be deleted now, leaves it to VisitOutbox.Tidy.</summary>
		private void Drop(IDictationRecorder? dictationRecorder,DictationClaim? dictationClaim) {
			if(dictationClaim!=null) {
				_options.Outbox.NoteToDelete(dictationClaim.Unsent);
			}
			try {
				if(dictationRecorder!=null) {
					dictationRecorder.LevelChanged-=Recorder_LevelChanged;
					dictationRecorder.Cancel();
					dictationRecorder.Dispose();
				}
			}
			finally {
				if(dictationClaim!=null) {
					_options.Outbox.Erase(dictationClaim,_options.Setup.Folder,_options.Client);
				}
			}
		}
		#endregion Every way it ends

		#region Sending
		///<summary>What came of stopping and sending; IsCutShort: the file holds less than was recorded.</summary>
		private sealed class Outcome {
			public VisitSendResult Result=VisitSendResult.Failed(DictationTexts.NotSent+" "+DictationTexts.KeptHere);
			public bool IsCutShort;
		}

		///<summary>dictationRecorder: stopped first; null when the recording ended before.</summary>
		private void Send(IDictationRecorder? dictationRecorder) {
			DictationClaim dictationClaim=_dictationClaim!;
			TimeSpan timeSpanSaid=Length;
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();//not disposed: the copy may still look at it, and it holds nothing
			_cancellationTokenSource=cancellationTokenSource;
			_visitCopyProgress=null;
			Problem="";
			SetState(VisitFlowState.Sending);
			int percentTold=-1;
			Action<VisitCopyProgress> actionProgress=visitCopyProgress => {//in the background
				if(visitCopyProgress.Percent==percentTold) {
					return;
				}
				percentTold=visitCopyProgress.Percent;
				_options.ActionInvoke(() => {
					if(State==VisitFlowState.Sending && ReferenceEquals(cancellationTokenSource,_cancellationTokenSource)) {
						_visitCopyProgress=visitCopyProgress;
						RaiseChanged();
					}
				});
			};
			RunInBackground(() => StopAndSend(dictationClaim,dictationRecorder,timeSpanSaid,cancellationTokenSource.Token,actionProgress),ApplySent,
				ex => ApplySent(new Outcome()),x => LetGo(dictationClaim,x));
		}

		private Outcome StopAndSend(DictationClaim dictationClaim,IDictationRecorder? dictationRecorder,TimeSpan timeSpanSaid,CancellationToken cancellationToken,
			Action<VisitCopyProgress> actionProgress)
		{
			Outcome outcome=new Outcome();
			try {
				if(dictationRecorder!=null) {
					DictationRecording dictationRecording=dictationRecorder.Stop();
					dictationRecorder.Dispose();
					timeSpanSaid=dictationRecording.Length>TimeSpan.Zero ? dictationRecording.Length : timeSpanSaid;
				}
				if(dictationClaim.Unsent.GetStep()==DictationStep.Recording) {
					dictationClaim.Unsent.Seconds=timeSpanSaid.TotalSeconds;
					VisitSendResult? visitSendResult=LookAtFile(dictationClaim,timeSpanSaid,out outcome.IsCutShort);
					if(visitSendResult!=null) {
						outcome.Result=visitSendResult;
						return outcome;
					}
					_options.Outbox.Files.SaveStep(dictationClaim.Unsent,DictationStep.Recorded);
				}
				if(cancellationToken.IsCancellationRequested) {
					return outcome;
				}
				DictationFolder? dictationFolder=_options.Setup.Folder;
				if(dictationFolder==null) {
					outcome.Result=VisitSendResult.Failed(SpeechEntry.GetUnavailableText(_options.Setup)+" "+DictationTexts.KeptHere);
					return outcome;
				}
				string prompt="";
				try {
					prompt=_options.FuncPrompt();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					LogUnexpected("the prompt could not be made; the recording is sent without it",ex);
				}
				VisitSender visitSender=new VisitSender(_options.Outbox,dictationFolder,_options.Client,_options.Setup.HasSpeakingProvider,_options.ActionLog,
					cancellationToken) { ActionProgress=actionProgress,TimeZone=_options.TimeProvider.LocalTimeZone };
				outcome.Result=visitSender.SendVisit(dictationClaim,prompt);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				LogUnexpected("a recording could not be sent",ex);
			}
			return outcome;
		}

		///<summary>What the file of a recording just ended holds. Null: something to send. A file that cannot be read yet is there to be sent later; only one
		///seen to be empty, or gone, is a recording lost.</summary>
		private VisitSendResult? LookAtFile(DictationClaim dictationClaim,TimeSpan timeSpanSaid,out bool isCutShort) {
			isCutShort=false;
			TimeSpan? timeSpanSound;
			try {
				timeSpanSound=DictationOutbox.GetSound(dictationClaim.PathWav);
			}
			catch(FileNotFoundException) {
				return VisitSendResult.Failed(VisitTexts.LocalGone,canRetry:false);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				LogUnexpected("a recording's file cannot be read yet",ex);
				return VisitSendResult.Failed(DictationTexts.NotFinished);
			}
			if(timeSpanSound==TimeSpan.Zero) {
				return VisitSendResult.Failed(VisitTexts.NothingRecorded,canRetry:false);
			}
			if(timeSpanSound!=null) {
				dictationClaim.Unsent.Seconds=timeSpanSound.Value.TotalSeconds;
				isCutShort=timeSpanSound.Value+DictationJobFlow.LengthMissingAsked<timeSpanSaid;
			}
			return null;
		}

		private void ApplySent(Outcome outcome) {
			_cancellationTokenSource=null;
			_isCutShort|=outcome.IsCutShort;
			VisitSendResult visitSendResult=outcome.Result;
			if(_isThrowAwayAsked || visitSendResult.Job!=null || visitSendResult.IsDeleted || !visitSendResult.CanRetry) {
				DictationClaim dictationClaim=_dictationClaim!;
				_dictationClaim=null;
				if(_isThrowAwayAsked) {
					InBackground(() => Undo(dictationClaim,visitSendResult));
					Finish(VisitFlowEnd.ThrownAway);
				}
				else if(visitSendResult.Job!=null) {
					JobNum=visitSendResult.Job.JobNum;
					Finish(VisitFlowEnd.Sent);
				}
				else if(visitSendResult.IsDeleted) {
					StopReason=VisitStopReason.None;
					Finish(visitSendResult.IsDeclined ? VisitFlowEnd.PatientDeclined : VisitFlowEnd.NoAnswer);
				}
				else {
					InBackground(() => _options.Outbox.Files.DeleteIfNothing(dictationClaim));
					Finish(VisitFlowEnd.Nothing);
				}
				return;
			}
			Problem=visitSendResult.Problem;
			_isRetriedAlone=true;
			_dateTimeRetry=_options.TimeProvider.GetUtcNow()+RetryEvery;
			SetState(VisitFlowState.NotSent);
		}

		///<summary>Throws away what sending made of a recording nobody wants any more.</summary>
		private void Undo(DictationClaim dictationClaim,VisitSendResult visitSendResult) {
			if(visitSendResult.Job!=null) {
				_options.Outbox.DiscardJob(visitSendResult.Job.JobNum,_options.Client);
			}
			else if(!visitSendResult.IsDeleted) {
				_options.Outbox.Erase(dictationClaim,_options.Setup.Folder,_options.Client);
			}
		}

		///<summary>What came of a recording whose flow ended meanwhile (log off, the program closing): one not sent is offered at the next start.</summary>
		private void LetGo(DictationClaim dictationClaim,Outcome outcome) {
			if(_isThrowAwayAsked) {
				Undo(dictationClaim,outcome.Result);
			}
			else if(outcome.Result.Job==null && !outcome.Result.IsDeleted) {
				if(outcome.Result.CanRetry) {
					dictationClaim.Dispose();
				}
				else {
					_options.Outbox.Files.DeleteIfNothing(dictationClaim);
				}
			}
		}

		///<summary>Retry: sends what was not sent; after a refusal, checks again and starts.</summary>
		public void Retry() {
			if((Actions & VisitActions.Retry)==0) {
				return;
			}
			if(State==VisitFlowState.Refused) {
				Check();
				return;
			}
			Send(null);
		}

		///<summary>Opens a recording everyone agreed to that was never sent (VisitOutbox.GetUnsent): Retry sends it, Throw Away deletes it. Nothing is sent
		///before.</summary>
		public void OpenUnsent(string id) {
			if(State!=VisitFlowState.New) {
				return;
			}
			SetState(VisitFlowState.Checking);
			RunInBackground(() => new[] { _options.Outbox.TryClaim(id) },arrayClaims => {
				DictationClaim? dictationClaim=arrayClaims[0];
				if(dictationClaim==null) {
					Refuse(DictationTexts.InUse);
					return;
				}
				_dictationClaim=dictationClaim;
				PatNum=dictationClaim.Unsent.PatNum;
				AptNum=dictationClaim.Unsent.AptNum;
				Length=ODTimeSpan.FromSeconds(dictationClaim.Unsent.Seconds);
				NoteWhenRecorded(dictationClaim);
				Problem=DictationTexts.NotSent;
				SetState(VisitFlowState.NotSent);
			},ex => Refuse(DictationTexts.InUse),arrayClaims => arrayClaims[0]?.Dispose());
		}
		#endregion Sending

		#region Closing
		///<summary>Closes the window that shows it. False while it records, sends or waits for the room's answer: that goes on, and the bar stays. Before it
		///records this is Not Now; a recording not sent stays on this computer.</summary>
		public bool Close() {
			if((Actions & VisitActions.Close)==0) {
				return State==VisitFlowState.Closed;
			}
			if(State==VisitFlowState.NotSent) {
				_dictationClaim!.Dispose();
				_dictationClaim=null;
				Finish(VisitFlowEnd.KeptHere);
				return true;
			}
			Finish(VisitFlowEnd.NotStarted);//a microphone that is still being opened is dropped when it comes
			return true;
		}

		///<summary>The user logs off: call it before the API's session ends.</summary>
		public void Dispose() {
			Dispose(VisitStopReason.LogOff);
		}

		///<summary>LogOff or ProgramClosing. A recording everyone agreed to is stopped and kept on this computer, offered at the next start; one nobody is known
		///to have agreed to is deleted.</summary>
		public void Dispose(VisitStopReason visitStopReason) {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			switch(State) {
				case VisitFlowState.Announcing:
					StopFor(visitStopReason);
					return;
				case VisitFlowState.Sending:
					_cancellationTokenSource?.Cancel();
					_dictationClaim=null;//the sending lets go of it (LetGo)
					Finish(_isThrowAwayAsked ? VisitFlowEnd.ThrownAway : VisitFlowEnd.KeptHere);
					return;
				case VisitFlowState.Recording:
					StopAndKeep(visitStopReason);
					return;
			}
			Close();
		}

		private void StopAndKeep(VisitStopReason visitStopReason) {
			StopReason=visitStopReason;
			IDictationRecorder dictationRecorder=TakeRecorder()!;
			Length=dictationRecorder.Elapsed;
			DictationClaim dictationClaim=_dictationClaim!;
			_dictationClaim=null;
			//In the background, as every stop: when the program ends before it is done, the next start finds the file as a crash leaves it.
			InBackground(() => {
				try {
					dictationClaim.Unsent.Seconds=dictationRecorder.Stop().Length.TotalSeconds;
					dictationRecorder.Dispose();
					_options.Outbox.Files.SaveStep(dictationClaim.Unsent,DictationStep.Recorded);
				}
				finally {
					dictationClaim.Dispose();
				}
			});
			Finish(VisitFlowEnd.KeptHere);
		}

		private void Finish(VisitFlowEnd visitFlowEnd) {
			End=visitFlowEnd;
			IsBusy=false;
			Problem="";
			_ticket++;
			SetState(VisitFlowState.Closed);
		}
		#endregion Closing

		#region Threads
		private DateTime GetToday() {
			return _options.TimeProvider.GetLocalNow().Date;
		}

		///<summary>Runs funcWork in the background, then on the UI thread actionApply with its result or actionFailed with its exception, unless the flow went
		///on meanwhile: actionLate then gets the result, in the background.</summary>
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
							InBackground(() => actionLate(result));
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

		///<summary>Work nothing waits for; a failure is logged.</summary>
		private void InBackground(Action action) {
			_options.ActionBackground(() => {
				try {
					action();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					LogUnexpected("work in the background failed",ex);
				}
			});
		}

		///<summary>The type alone: an exception's message can hold a path or a value.</summary>
		private void LogUnexpected(string what,Exception ex) {
			_options.ActionLog("Recorded visit: "+what+": "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
		}

		private void SetState(VisitFlowState visitFlowState) {
			State=visitFlowState;
			if(!HasMicrophone) {
				_disposableComputer?.Dispose();
				_disposableComputer=null;
			}
			RaiseChanged();
		}

		private void RaiseChanged() {
			_statusDrawn=StatusText;
			Changed?.Invoke();
		}
		#endregion Threads
	}
}
