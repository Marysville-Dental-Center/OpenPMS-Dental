// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 2, 4, 5 and 7; port note SCRIBE-1c): dictation in the main window for one sign-in at a time, as
// CrmHost is for the CRM. At sign-in it reads, off the UI thread, whether dictation is there (SpeechSetup), the providers' devices and this computer's
// settings; the places that take dictation ask it whether Dictate is shown. It holds the one Dictation window, the one RawInputButtons of the program,
// the outbox (recordings never sent, offered at the start; accepts not made, sent each minute) and My dictations' jobs. This file: the places, the
// sign-in and the reading; DictationHost.Window.cs: the Dictation window and My dictations; DictationHost.Buttons.cs: the worn microphone's buttons.
// What it needs of the program, the database, the hardware and Windows comes in as parts (DictationHostParts.cs), so its rules are tested without
// them. A generation keeps sign-ins apart: an answer to an earlier one is dropped. At log off it ends before the API's session does; a recording under
// way is kept on this computer. Every public member is called on the UI thread. Nothing here logs a patient, a transcript or a prompt.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed partial class DictationHost:IDisposable {
		///<summary>With dictation there and the API answering, the setup is read again this often; its events ask sooner.</summary>
		private static readonly TimeSpan _readSetupEvery=TimeSpan.FromMinutes(10);
		private readonly DictationHostParts _parts;
		private readonly IDictationDesk _desk;
		private readonly List<IDictationNotePlace> _listPlaces=new List<IDictationNotePlace>();
		private readonly Dictionary<long,string> _dictPrompts=new Dictionary<long,string>();
		///<summary>The practice's own terms, asked for once in a sign-in; null before. Locked with _dictPrompts.</summary>
		private List<string>? _listTerms;
		private readonly object _lockTerms=new object();
		///<summary>The jobs whose note was saved: gone from the counts at once, whatever the API still says of them.</summary>
		private readonly HashSet<long> _hashSetAccepted=new HashSet<long>();
		private readonly Queue<DictationUnsent> _queueOffered=new Queue<DictationUnsent>();
		private int _generation;
		private long _userNum;
		private long _provNumUser;
		private DictationOutbox? _outbox;
		///<summary>The sign-in's own session and client: work of a sign-in that ended fails, and never runs as the next user.</summary>
		private Func<ApiSession>? _funcSession;
		private SpeechClient? _speechClient;
		private SpeechSetup? _speechSetup;
		private DictationComputerSettings _dictationComputerSettings=new DictationComputerSettings();
		private List<SpeechDevice> _listDevices=new List<SpeechDevice>();
		private List<string> _listKeysListened=new List<string>();
		private List<SpeechReviewAssistant> _listAssistants=new List<SpeechReviewAssistant>();
		private List<SpeechJob> _listJobs=new List<SpeechJob>();
		private List<DictationUnsent> _listUnsent=new List<DictationUnsent>();
		private IDisposable? _disposableEvents;
		private IDisposable? _disposableSettings;
		private DateTimeOffset? _dateTimeSetupRead;
		private DateTimeOffset? _dateTimeJobsRead;
		private DateTimeOffset _dateTimePurged;
		private bool _isShown;
		private bool _isReadingSetup;
		private bool _isReadSetupQueued;
		private bool _isReadingJobs;
		private bool _isReadJobsQueued;
		private bool _isJobsReadFailing;
		private bool _isSendingAccepts;
		private bool _isDisposed;
		///<summary>A dictation was spoken, or a worn button taken, since the last minute's work.</summary>
		private bool _isUsedSinceTick;
		///<summary>Setup > Chart > Dictation is open: its Press the Button and its test are heard by every listener of the source, and start nothing.</summary>
		private bool _isSetupOpen;

		public DictationHost(DictationHostParts dictationHostParts,IDictationDesk dictationDesk) {
			_parts=dictationHostParts;
			_desk=dictationDesk;
			_parts.ButtonSource.Pressed+=ButtonSource_Pressed;
		}

		///<summary>What the places show may have changed: whether Dictate is there and works, its text and its tool tip.</summary>
		public event Action? Changed;

		///<summary>The main window's host, found among the open windows; null before the main window has loaded, and in the tests of one window.</summary>
		public static DictationHost? Find() {
			return Application.OpenForms.OfType<IDictationHostWindow>().Select(x => x.DictationHost).FirstOrDefault(x => x!=null);
		}

		#region For the places
		///<summary>Whether Dictate and Dictations are there: dictation is on for the practice and the user may dictate, as read since the sign-in. Once
		///there they stay for the sign-in (U8), greyed with the reason when it cannot be used.</summary>
		public bool IsShown {
			get {
				return _isShown;
			}
		}

		///<summary>Why nothing can be dictated now, "" when it can.</summary>
		public string UnavailableText {
			get {
				return SpeechEntry.GetUnavailableText(_speechSetup);
			}
		}

		///<summary>The key, with its Ctrl and Shift, that does what Dictate does, None for none.</summary>
		public Keys KeyDictate { get; private set; }

		///<summary>The user holds Dictate, or its key, while they speak, instead of pressing it to start and again to stop.</summary>
		public bool IsHoldToTalk { get; private set; }

		///<summary>The program's one listener for worn buttons, for Setup > Chart > Dictation (RunSetup).</summary>
		public IDictationButtonSource ButtonSource {
			get {
				return _parts.ButtonSource;
			}
		}

		public void AddPlace(IDictationNotePlace dictationNotePlace) {
			_listPlaces.Add(dictationNotePlace);
		}

		///<summary>Whether this place's dictation is being recorded now: Dictate then stops and sends it.</summary>
		public bool IsRecordingFor(IDictationNotePlace dictationNotePlace) {
			return _current!=null && ReferenceEquals(_current.Place,dictationNotePlace) && _current.Flow.State==DictationFlowState.Recording
				&& dictationNotePlace.GetTarget()?.ProcNum==_current.Flow.Target.ProcNum;//a row of Progress Notes can hold another note by now
		}

		///<summary>Dictate, on the screen or with its key: starts a dictation into the place; pressed again while it records, stops and sends it.</summary>
		public void Dictate(IDictationNotePlace dictationNotePlace) {
			if(IsRecordingFor(dictationNotePlace)) {
				_current!.Flow.StopAndSend();
				return;
			}
			if(UnavailableText!="" || GetVisitInTheWay()!="") {
				_desk.ShowMessage(UnavailableText!="" ? UnavailableText : GetVisitInTheWay());
				return;
			}
			DictationTarget? dictationTarget=dictationNotePlace.GetTarget();
			DictationProcedure? dictationProcedure=dictationNotePlace.GetProcedure();
			if((dictationTarget==null && dictationProcedure==null) || !TryFree()) {
				return;
			}
			if(dictationTarget!=null) {
				StartInto(dictationNotePlace,dictationTarget,0);
				return;
			}
			string problem=StartIntoVisitNote(dictationNotePlace,dictationProcedure!,0);
			if(problem!="") {
				_desk.ShowMessage(problem);
			}
		}

		///<summary>Whether Dictate is held for this place. Not where it opens another window first: that breaks a hold, so there, and for the dictation it
		///starts, Dictate is pressed to start and pressed again to stop.</summary>
		public bool IsHeldFor(IDictationNotePlace dictationNotePlace) {
			return IsHoldToTalk && dictationNotePlace.GetProcedure()==null;
		}

		///<summary>Hold to talk: Dictate or its key was let go. Stops and sends; a press so short that the microphone was not open yet records nothing.
		///</summary>
		public void Release(IDictationNotePlace dictationNotePlace) {
			if(_current==null || !ReferenceEquals(_current.Place,dictationNotePlace)) {
				return;
			}
			if(_current.Flow.State==DictationFlowState.Recording) {
				_current.Flow.StopAndSend();
			}
			else if(GetMode()!="" && !_current.Flow.MustAskOnClose) {
				CloseCurrent();
			}
		}

		///<summary>The note window is about to save (isSaving) or close: false while its dictation is recorded, and the Dictation window then asks what to
		///do with it; false too when saving would leave a text behind that is there to check, or closing one that was corrected. Nothing else holds a
		///note window up: a dictation being sent or transcribed stays in My dictations.</summary>
		public bool CanClose(IDictationNotePlace dictationNotePlace,bool isSaving) {
			if(_current==null || _current.Window==null || !ReferenceEquals(_current.Place,dictationNotePlace)) {
				return true;
			}
			if(_current.Flow.MustAskOnClose) {
				_current.Window.BringForward();
				_current.Window.AskOnClose();
				return false;
			}
			if((isSaving && _current.Flow.State==DictationFlowState.Ready) || _current.Window.HasCorrectedText) {
				_current.Window.BringForward();
				_current.Window.Notice(_current.Flow.State==DictationFlowState.Ready ? DictationTexts.NotInNote : DictationTexts.ChangesHere);
				return false;
			}
			return true;
		}

		///<summary>The note window closed: its Dictation window goes with it. A recording still under way (the window was closed by force) is kept on this
		///computer.</summary>
		public void PlaceClosed(IDictationNotePlace dictationNotePlace) {
			_listPlaces.Remove(dictationNotePlace);
			if(_current!=null && ReferenceEquals(_current.Place,dictationNotePlace)) {
				CloseCurrent();
				ReadJobs();
			}
		}

		///<summary>A note was saved with the text of these jobs in it: they are accepted, now or as soon as the API answers.</summary>
		public void NoteSaved(IReadOnlyCollection<long> listJobNums) {
			if(listJobNums.Count==0 || _outbox==null) {
				return;
			}
			_hashSetAccepted.UnionWith(listJobNums);
			Dictionary<long,string> dictDraftKinds=listJobNums.Distinct().ToDictionary(x => x,x => _dictDraftKinds.GetValueOrDefault(x,""));
			foreach(long jobNum in listJobNums) {
				ForgetCorrections(_userNum,jobNum);
				_dictDraftKinds.Remove(jobNum);
			}
			ShowCount();
			DictationOutbox dictationOutbox=_outbox;
			SpeechClient speechClient=_speechClient!;
			InBackground(() => {
				foreach(long jobNum in listJobNums) {
					try {
						dictationOutbox.QueueAccept(jobNum,dictDraftKinds[jobNum]);
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						_parts.ActionLog("Speech job "+jobNum.ToString(CultureInfo.InvariantCulture)+": its accept could not be noted here: "+ex.GetType().Name);
						AcceptNow(speechClient,jobNum,dictDraftKinds[jobNum]);
					}
				}
				return dictationOutbox;
			},x => SendAccepts());
		}

		///<summary>With a full disk the accept is asked for without a note of it; were that to fail too, the job stays Ready, which loses nothing.</summary>
		private void AcceptNow(SpeechClient speechClient,long jobNum,string draftKind) {
			try {
				speechClient.AcceptJob(jobNum,draftKind);
			}
			catch(ApiException ex) {
				_parts.ActionLog("Speech job "+jobNum.ToString(CultureInfo.InvariantCulture)+" could not be accepted: "+ex.ToLogLine());
			}
		}
		#endregion For the places

		#region Sign-in, the minute, log off
		///<summary>After a sign-in (start-up, log on again, user switch). Never makes the sign-in wait.</summary>
		public void Start() {
			Stop();
			(_userNum,_provNumUser)=_parts.FuncUser();
			if(_userNum==0) {
				return;
			}
			TellNotAdded();
			_outbox=_parts.FuncOutbox();
			_funcSession=_parts.FuncSignInSession();
			_speechClient=new SpeechClient(_funcSession);
			SignInVisits();
			ReadSetup();
		}

		///<summary>The program is about to close its windows without asking (an automatic log off): a recording under way is kept on this computer, and
		///its end is heard; a text corrected and not in its note yet is kept in memory for the same user (CloseCurrent).</summary>
		public void KeepRecording() {
			_queueOffered.Clear();
			CloseCurrent();
			StopPerioNow();
			CloseDocuments();
			StopObservationsNow();
			EndVisits();//SCRIBE-8b: after what else used the microphone
		}

		///<summary>Log off, user switch, exit: before the API's session ends. A recording under way is kept on this computer.</summary>
		public void Stop() {
			KeepNotAdded();
			_generation++;
			_disposableEvents?.Dispose();
			_disposableEvents=null;
			_disposableSettings?.Dispose();
			_disposableSettings=null;
			KeepRecording();
			_desk.CloseMyDictations();
			StopVisits();
			_speechSetup=null;
			_outbox=null;
			_funcSession=null;
			_speechClient=null;
			_userNum=0;
			_provNumUser=0;
			lock(_dictPrompts) {
				_dictPrompts.Clear();
				_listTerms=null;
			}
			_dictNames.Clear();
			_dictWheres.Clear();
			_hashSetAccepted.Clear();
			_hashSetOnChart.Clear();
			_dictDraftKinds.Clear();
			_dictationDraftChoice=new DictationDraftChoice();
			_listDevices=new List<SpeechDevice>();
			_listAssistants=new List<SpeechReviewAssistant>();
			_listJobs=new List<SpeechJob>();
			_listUnsent=new List<DictationUnsent>();
			_dateTimeSetupRead=null;
			_dateTimeJobsRead=null;
			_isReadingSetup=false;
			_isReadSetupQueued=false;
			_isReadingJobs=false;
			_isReadJobsQueued=false;
			_isJobsReadFailing=false;
			_isSendingAccepts=false;
			_isUsedSinceTick=false;
			_isPressRead=false;
			KeyDictate=Keys.None;
			IsHoldToTalk=false;
			bool wasShown=_isShown;
			_isShown=false;
			_isPerioShown=false;
			AreDocumentsShown=false;
			VisitSummaryProblem="";
			Listen(isForced:true);
			if(wasShown) {
				_desk.SetToolbar("");
				Changed?.Invoke();
			}
		}

		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			Stop();
			_parts.ButtonSource.Pressed-=ButtonSource_Pressed;
			_parts.ButtonSource.Dispose();
		}

		///<summary>Setup > Chart > Dictation saved something: the setup, the devices and this computer's settings are read again.</summary>
		public void ReadSetupAgain() {
			if(_userNum!=0) {
				ReadSetup();
			}
		}

		///<summary>Runs Setup > Chart > Dictation, a blocking window. While it is open no press of a worn button starts, ends or pauses anything, and which devices
		///are listened to is Setup's; after it the practice's list is listened to again and everything is read again.</summary>
		public void RunSetup(Action actionShowSetup) {
			_isSetupOpen=true;
			try {
				actionShowSetup();
			}
			finally {
				_isSetupOpen=false;
				if(!_isDisposed) {
					Listen(isForced:true);
					ReadSetupAgain();
				}
			}
		}

		///<summary>Each minute while the program runs.</summary>
		public void Tick() {
			if(_userNum==0 || !_parts.FuncIsUserActive()) {
				return;
			}
			TidyVisits();
			DateTimeOffset dateTimeNow=_parts.TimeProvider.GetUtcNow();
			if(IsSetupDue(dateTimeNow)) {
				ReadSetup();
			}
			if(!_isShown) {
				return;
			}
			SendAccepts();
			if(_isUsedSinceTick) {
				//Asked as the user's own call, so the API's session does not end by idleness while they speak: nothing else is asked then.
				_isUsedSinceTick=false;
				ReadJobs(isUsersOwn:true);
			}
			else if(MyDictationsLogic.IsReadDue(_dateTimeJobsRead,dateTimeNow,_parts.Events?.IsConnected??false)) {
				ReadJobs();
			}
			if(dateTimeNow-_dateTimePurged>=TimeSpan.FromDays(1)) {
				Purge();
			}
		}

		///<summary>The user speaks, or a worn button's press was taken: they use the program (DictationHostParts.ActionActivity).</summary>
		private void NoteActivity() {
			_isUsedSinceTick=true;
			_parts.ActionActivity();
		}

		private bool IsSetupDue(DateTimeOffset dateTimeNow) {
			if(_speechSetup==null || _dateTimeSetupRead==null) {
				return true;
			}
			if(!_speechSetup.IsRecheckDue) {
				return false;
			}
			bool isWell=_speechSetup.State==SpeechState.Available && _speechSetup.IsAnswering;
			return !isWell || dateTimeNow-_dateTimeSetupRead.Value>=_readSetupEvery;
		}
		#endregion Sign-in, the minute, log off

		#region Reading
		///<summary>What one read of the setup found; Devices and Assistants are null when they could not be read, or were not asked for.</summary>
		private sealed class SetupRead {
			public SpeechSetup? Setup;
			public DictationComputerSettings Computer=new DictationComputerSettings();
			public bool IsHoldToTalk;
			///<summary>Null while the practice has drafts off.</summary>
			public DictationDraftChoice? DraftChoice;
			public List<SpeechDevice>? Devices;
			public List<SpeechReviewAssistant>? Assistants;
		}

		private void ReadSetup() {
			if(_isReadingSetup) {
				_isReadSetupQueued=true;
				return;
			}
			_isReadingSetup=true;
			SpeechSetup? speechSetupKnown=_speechSetup;
			long userNum=_userNum;
			Func<ApiSession> funcSession=_funcSession!;
			SpeechClient speechClient=_speechClient!;
			InBackground(() => {
				SetupRead setupRead=new SetupRead { Computer=_parts.FuncReadComputer(),Setup=_parts.FuncReadSetup(funcSession,speechSetupKnown) };
				if(SpeechEntry.IsShown(setupRead.Setup)) {
					setupRead.IsHoldToTalk=_parts.FuncReadHoldToTalk(userNum);
					setupRead.DraftChoice=setupRead.Setup.AreDraftsOn ? _parts.FuncReadDraftChoice(userNum) : null;
				}
				if(SpeechEntry.IsShown(setupRead.Setup) && setupRead.Setup.IsAnswering) {
					setupRead.Assistants=TryRead("the reviewers",() => _parts.FuncReadAssistants(funcSession));
					setupRead.Devices=!setupRead.Setup.HasDevices ? new List<SpeechDevice>()
						: TryRead("the providers' devices",() => speechClient.ListDevices(out _,isBackground:true));
				}
				return setupRead;
			},setupRead => {
				_isReadingSetup=false;
				if(setupRead!=null) {
					ApplySetup(setupRead);
				}
				if(_isReadSetupQueued) {
					_isReadSetupQueued=false;
					ReadSetup();
				}
			});
		}

		private List<T>? TryRead<T>(string what,Func<List<T>> funcRead) {
			try {
				return funcRead();
			}
			catch(ApiException ex) {
				_parts.ActionLog("Dictation: "+what+" could not be read: "+ex.ToLogLine());
				return null;
			}
		}

		private void ApplySetup(SetupRead setupRead) {
			bool wasShown=_isShown;
			_dateTimeSetupRead=_parts.TimeProvider.GetUtcNow();
			_speechSetup=setupRead.Setup;
			_dictationComputerSettings=setupRead.Computer;
			KeyDictate=DictationShortcut.Parse(setupRead.Computer.ShortcutKey);
			IsHoldToTalk=setupRead.IsHoldToTalk;
			_dictationDraftChoice=setupRead.DraftChoice??_dictationDraftChoice;
			_listAssistants=setupRead.Assistants??_listAssistants;
			_listDevices=setupRead.Devices??_listDevices;
			_isShown=_isShown || SpeechEntry.IsShown(_speechSetup);
			_isPerioShown=_isPerioShown || (_speechSetup?.HasPhrases??false);
			AreDocumentsShown=AreDocumentsShown || (_isShown && (_speechSetup?.AreDraftsOn??false));
			VisitSummaryProblem=!AreDocumentsShown || (_speechSetup?.HasAftercare??false) ? "" : DocumentDraftTexts.SummaryNeedsNewerApi;
			Listen(isForced:false);
			if(_isShown && !wasShown) {
				_disposableEvents=_parts.Events?.Subscribe(listEvents => {
					if(listEvents.Any(x => x.Type!=SpeechClient.EventTranscriber)) {
						ReadJobs();
					}
				},ReadJobs);
				_disposableSettings=_parts.FuncSubscribeSettings(ReadSetup);
				Purge();
				_isUnsentOffered=true;
				ReadJobs();
				SendAccepts();
			}
			ReadVisitsLeft();
			ShowCount();
			Changed?.Invoke();
		}

		///<summary>Listens to the practice's devices, and to nothing where dictation is not there. Not while Setup > Chart > Dictation is open; after it isForced,
		///since Setup listened to others meanwhile.</summary>
		private void Listen(bool isForced) {
			List<string> listKeys=_isShown ? DictationDevices.GetKeysListened(_listDevices) : new List<string>();
			if(_isSetupOpen || (!isForced && listKeys.SequenceEqual(_listKeysListened))) {
				return;
			}
			_listKeysListened=listKeys;
			_parts.ButtonSource.SetDevices(listKeys);
		}

		private void Purge() {
			_dateTimePurged=_parts.TimeProvider.GetUtcNow();
			DictationOutbox dictationOutbox=_outbox!;
			int retentionDays=_speechSetup?.RetentionDays??SpeechSetup.DefaultRetentionDays;
			InBackground(() => (object)dictationOutbox.Purge(retentionDays),x => { });
		}

		private sealed class JobsRead {
			public List<SpeechJob>? Jobs;
			public List<DictationUnsent> Unsent=new List<DictationUnsent>();
			public HashSet<long> Accepts=new HashSet<long>();
			public HashSet<long> OnChart=new HashSet<long>();
		}

		///<summary>The recordings never sent are offered once their first list is there.</summary>
		private bool _isUnsentOffered;

		///<summary>The user's jobs, the recordings never sent and the accepts not made, read again; one read at a time, one more when asked meanwhile.
		///</summary>
		private void ReadJobs() {
			ReadJobs(isUsersOwn:false);
		}

		///<summary>isUsersOwn: counted by the API as the user's activity.</summary>
		private void ReadJobs(bool isUsersOwn) {
			if(!_isShown || _outbox==null) {
				return;
			}
			if(_isReadingJobs) {
				_isReadJobsQueued=true;
				return;
			}
			_isReadingJobs=true;
			DictationOutbox dictationOutbox=_outbox;
			VisitOutbox? visitOutbox=_visitOutbox;
			SpeechClient speechClient=_speechClient!;
			_dateTimeJobsRead=_parts.TimeProvider.GetUtcNow();
			InBackground(() => new JobsRead { Jobs=TryRead("the dictations",() => speechClient.ListJobs(isBackground:!isUsersOwn)),Unsent=dictationOutbox.GetUnsent(),
				Accepts=GetJobsLeftOut(dictationOutbox,visitOutbox),OnChart=dictationOutbox.GetOnChart() },jobsRead =>
			{
				_isReadingJobs=false;
				if(jobsRead!=null) {
					ApplyJobs(jobsRead);
				}
				if(_isReadJobsQueued) {
					_isReadJobsQueued=false;
					ReadJobs();
				}
			});
		}

		///<summary>The jobs that are done with here though the API still has them: an accept, or a recorded visit thrown away, that it did not take yet.</summary>
		private static HashSet<long> GetJobsLeftOut(DictationOutbox dictationOutbox,VisitOutbox? visitOutbox) {
			HashSet<long> hashSetJobNums=dictationOutbox.GetAccepts();
			if(visitOutbox!=null) {
				hashSetJobNums.UnionWith(visitOutbox.GetDiscards());
			}
			return hashSetJobNums;
		}

		private void ApplyJobs(JobsRead jobsRead) {
			_isJobsReadFailing=jobsRead.Jobs==null;
			_listJobs=jobsRead.Jobs?.Where(x => x.Kind!=SpeechClient.KindDocument).ToList()??_listJobs;//SCRIBE-7: a document is reviewed in its own window alone
			_listUnsent=jobsRead.Unsent;
			_hashSetAccepted.UnionWith(jobsRead.Accepts);
			_hashSetOnChart.UnionWith(jobsRead.OnChart);
			ShowCount();
			_desk.RefreshMyDictations();
			if(!_isUnsentOffered) {
				return;
			}
			_isUnsentOffered=false;
			foreach(DictationUnsent dictationUnsent in _listUnsent) {
				_queueOffered.Enqueue(dictationUnsent);
			}
			OfferNext();
		}

		///<summary>Dictations (n), without the one in the Dictation window now: it is being looked at.</summary>
		private void ShowCount() {
			if(!_isShown) {
				return;
			}
			HashSet<long> hashSetLeftOut=new HashSet<long>(_hashSetAccepted);
			if(_current?.Flow.Job!=null) {
				hashSetLeftOut.Add(_current.Flow.Job.JobNum);
			}
			int count=MyDictationsLogic.GetCount(_listJobs,_userNum,_provNumUser,hashSetLeftOut)+_listUnsent.Count;
			_desk.SetToolbar(MyDictationsLogic.GetToolbarText(count));
		}

		///<summary>The accepts of saved notes, tried again until the API takes them.</summary>
		private void SendAccepts() {
			if(_isSendingAccepts || _outbox==null) {
				return;
			}
			_isSendingAccepts=true;
			DictationOutbox dictationOutbox=_outbox;
			SpeechClient speechClient=_speechClient!;
			InBackground(() => {
				if(dictationOutbox.HasToSend) {
					dictationOutbox.SendAccepts(speechClient);
				}
				return dictationOutbox;
			},x => _isSendingAccepts=false);
		}

		///<summary>Work off the UI thread for this sign-in; actionApply then gets its result on the UI thread, null when it failed, unless the sign-in
		///ended meanwhile.</summary>
		private void InBackground<T>(Func<T> funcWork,Action<T?> actionApply) where T:class {
			int generation=_generation;
			_parts.ActionBackground(() => {
				T? result=null;
				try {
					result=funcWork();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					string reason=ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name;//a message can hold a path or a value
					_parts.ActionLog("Dictation: work in the background failed: "+reason);
				}
				_parts.ActionInvoke(() => {
					if(generation==_generation) {
						actionApply(result);
					}
				});
			});
		}
		#endregion Reading
	}
}
