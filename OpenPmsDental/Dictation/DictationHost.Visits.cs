// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md, "What the host does"): recorded visits in the main window's
// host. It holds the one VisitRecordingFlow, not a window: the Record Visit window can close while it records, and the red bars stay. Its duties: Tick about
// ten times a second, the patient the program shows, the appointment's and the consent's changes, other uses of the microphone, a recording nobody could
// see (a window without its bar, a computer locked or asleep), what another copy of the program records, what a crash left, recordings not sent, and the end
// before the API's session ends. The review of a visit's note and Medical's consent line are in DictationHost.VisitNotes.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed partial class DictationHost {
		private readonly Queue<string> _queueVisitsOffered=new Queue<string>();
		private IVisitDesk? _visitDesk;
		private VisitParts? _visitParts;
		private VisitOutbox? _visitOutbox;
		///<summary>The visit under way, from Record Visit until it is sent, kept or deleted; null for none.</summary>
		private VisitRecordingFlow? _visitFlow;
		private VisitFlowOptions? _visitFlowOptions;
		private IVisitWindow? _visitWindow;
		private IDisposable? _disposableConsents;
		private VisitFlowState _visitStateSeen;
		private bool _isTellingVisit;
		///<summary>What ends now ends without a word to staff.</summary>
		private bool _isEndingVisits;
		private bool _isComputerLocked;
		private bool _isComputerAsleep;
		///<summary>Another copy of the program on this computer records a visit, as last looked (LookForOtherCopy).</summary>
		private bool _isVisitElsewhere;
		private bool _areVisitsRead;
		///<summary>A recording not sent made room for the next visit: it is offered again after that one.</summary>
		private bool _isVisitPutAside;

		#region For the program
		///<summary>Recorded visits come with the main window; without this the host has none.</summary>
		public void AddVisits(IVisitDesk visitDesk,VisitParts visitParts) {
			_visitDesk=visitDesk;
			_visitParts=visitParts;
			_visitDesk.Bars.Pressed+=PressVisitBar;
			_visitDesk.Bars.Opened+=ShowVisit;
			Changed+=TellVisitOfOthers;
		}

		///<summary>The practice records visits and this user may dictate: Record Visit is offered for the appointments chosen, and Medical has its consent line.
		///</summary>
		public bool AreVisitsOn {
			get {
				return _visitParts!=null && _isShown && _speechSetup!=null && _speechSetup.Visits.IsServed && _speechSetup.Visits.IsOn;
			}
		}

		///<summary>Whether Record Visit is there for this appointment of patNum, as it was read for the window that asks.</summary>
		public bool IsVisitOffered(VisitAppointment? visitAppointment,long patNum) {
			return AreVisitsOn && VisitRules.IsOffered(_speechSetup!.Visits,visitAppointment,patNum,_parts.TimeProvider.GetLocalNow().Date);
		}

		///<summary>Record Visit: opens its window over formOwner and starts; for the visit under way, brings its window back.</summary>
		public void RecordVisit(long patNum,long aptNum,Form? formOwner) {
			if(_visitParts==null || _visitOutbox==null) {
				return;
			}
			if(_visitFlow!=null && _visitFlow.State==VisitFlowState.NotSent) {
				PutVisitAside();
			}
			if(_visitFlow!=null) {
				if(_visitFlow.PatNum!=patNum || _visitFlow.AptNum!=aptNum) {
					_desk.ShowMessage(_visitFlow.State==VisitFlowState.Sending ? VisitTexts.SendingFirst : VisitTexts.UnderWay);
				}
				ShowVisit();
				return;
			}
			if(UnavailableText!="") {
				_desk.ShowMessage(UnavailableText);
				return;
			}
			CloseVisitWindow();//what it still said of the last visit
			VisitRecordingFlow visitRecordingFlow=MakeVisitFlow(patNum,aptNum);
			OpenVisitWindow(formOwner);
			StartVisit(visitRecordingFlow);
		}

		///<summary>About ten times a second while there is a visit (IVisitDesk.SetTicking).</summary>
		public void TickVisit() {
			VisitRecordingFlow? visitRecordingFlow=_visitFlow;
			if(visitRecordingFlow==null) {
				return;
			}
			visitRecordingFlow.SelectPatient(_desk.PatNumSelected);
			visitRecordingFlow.Tick();
			if(!ReferenceEquals(_visitFlow,visitRecordingFlow)) {
				return;
			}
			ShowVisitBars();
			string problem=_visitDesk!.Bars.Look();
			if(NotSeenText=="") {
				visitRecordingFlow.SetNotShown(problem);
			}
		}

		///<summary>Windows was locked, or unlocked: nobody sees that a locked computer records, so it is paused, and goes on only with Resume; before everyone
		///is known to have agreed it is deleted.</summary>
		public void ComputerLocked(bool isLocked) {
			_isComputerLocked=isLocked;
			_visitFlow?.SetNotShown(NotSeenText,isGoingOn:false);
		}

		///<summary>The computer goes to sleep, or woke up: as locked and unlocked.</summary>
		public void ComputerAsleep(bool isAsleep) {
			_isComputerAsleep=isAsleep;
			_visitFlow?.SetNotShown(NotSeenText,isGoingOn:false);
		}

		///<summary>Why nobody at this computer sees anything now, "" when they can.</summary>
		private string NotSeenText {
			get {
				return _isComputerAsleep ? VisitTexts.Asleep : _isComputerLocked ? VisitTexts.Locked : "";
			}
		}

		///<summary>Another copy of the program on this computer records a visit, now.</summary>
		private bool IsVisitElsewhere() {
			return !(_visitFlow?.HasMicrophone??false) && (_visitParts?.Computer?.IsTaken()??false);
		}

		///<summary>About once a second while the program runs, signed in or not: while another copy of it on this computer records a visit, this one's windows
		///have the red bar too. Its buttons are in the copy that records.</summary>
		public void LookForOtherCopy() {
			bool isElsewhere=IsVisitElsewhere();
			if(isElsewhere || _isVisitElsewhere) {
				_isVisitElsewhere=isElsewhere;
				ShowVisitBars();
			}
		}

		///<summary>An appointment changed, here or on another computer: the visit's is read again now and not only every half minute.</summary>
		public void AppointmentChanged() {
			_visitFlow?.ReadAppointment();
		}
		#endregion For the program

		#region The recording
		private VisitRecordingFlow MakeVisitFlow(long patNum,long aptNum) {
			VisitParts visitParts=_visitParts!;
			Func<ApiSession> funcSession=_funcSession!;
			VisitFlowOptions visitFlowOptions=new VisitFlowOptions(patNum,aptNum,_speechSetup!,_speechClient!,_visitOutbox!,visitParts.FuncRecorder,
				() => visitParts.FuncReadSettings(funcSession),visitParts.FuncReadAppointment)
			{
				PatientName=_parts.Records.GetPatientName(patNum),PatNumSelected=_desk.PatNumSelected,FuncOtherRecording=GetOtherRecording,
				FuncUserName=visitParts.FuncUserName,TimeProvider=_parts.TimeProvider,ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,
				ActionLog=_parts.ActionLog,ActionActivity=NoteActivity,FuncTakeComputer=visitParts.Computer==null ? (Func<IDisposable?>?)null : visitParts.Computer.TryTake,
			};
			visitFlowOptions.FuncPrompt=() => GetPrompt(visitFlowOptions.ProvNum);
			if(visitParts.FuncBytesFree!=null) {
				visitFlowOptions.FuncBytesFree=visitParts.FuncBytesFree;
			}
			VisitRecordingFlow visitRecordingFlow=new VisitRecordingFlow(visitFlowOptions);
			_visitFlow=visitRecordingFlow;
			_visitFlowOptions=visitFlowOptions;
			_visitStateSeen=VisitFlowState.New;
			visitRecordingFlow.Changed+=() => HearVisit(visitRecordingFlow);
			visitRecordingFlow.SetNotShown(NotSeenText,isGoingOn:false);
			_visitDesk!.SetTicking(true);
			return visitRecordingFlow;
		}

		///<summary>The microphone and the visit's provider are found off the UI thread, then it checks and starts.</summary>
		private void StartVisit(VisitRecordingFlow visitRecordingFlow) {
			List<SpeechDevice> listDevices=_listDevices;
			DictationComputerSettings dictationComputerSettings=_dictationComputerSettings;
			long provNumUser=_provNumUser;
			VisitFlowOptions visitFlowOptions=_visitFlowOptions!;
			DictationTarget dictationTarget=new DictationTarget(DictationPlaceKind.Unknown,visitFlowOptions.PatNum,0,visitFlowOptions.AptNum);
			InBackground(() => {
				List<DictationMicrophone> listMicrophones=_parts.Microphones.GetMicrophones();
				string deviceId=DictationDevices.ChooseMicrophone(listDevices,listMicrophones,0,dictationComputerSettings.GetDeviceId(listMicrophones),provNumUser).DeviceId;
				return Tuple.Create(deviceId,_parts.Records.GetProvNum(dictationTarget));
			},tuple => {
				if(!ReferenceEquals(_visitFlow,visitRecordingFlow)) {
					return;//closed meanwhile
				}
				visitFlowOptions.ProvNum=tuple?.Item2??0;
				visitRecordingFlow.Start(tuple?.Item1??"");
			});
		}

		private void OpenVisitWindow(Form? formOwner) {
			VisitRecordingFlow visitRecordingFlow=_visitFlow!;
			//One kept from an earlier start says when it was recorded: its appointment can have been moved since.
			string where=visitRecordingFlow.State==VisitFlowState.NotSent
				? VisitTexts.GetWhere(visitRecordingFlow.DateTimeRecorded,System.Globalization.CultureInfo.CurrentCulture,isShort:false)
				: _visitParts!.FuncGetWhere(visitRecordingFlow.AptNum);
			IVisitWindow visitWindow=_visitDesk!.OpenVisit(new VisitWindowOptions(visitRecordingFlow) {
				PatientName=_visitFlowOptions!.PatientName,
				Where=where,
				FuncConsentLine=GetConsentLine,
				FuncReviewProblem=GetBlockingText,
				ActionReviewNote=jobNum => OpenVisitReview(jobNum,visitRecordingFlow.PatNum,visitRecordingFlow.AptNum,visitRecordingFlow.DateTimeRecorded),
				FormOwner=formOwner,
			});
			_visitWindow=visitWindow;
			visitWindow.Ended+=() => VisitWindowEnded(visitWindow,visitRecordingFlow);
		}

		///<summary>The window is gone. Its user closed it, and the recording goes on or was never started; or the window it stood over was closed by force: with
		///"Did everyone agree?" open it comes back over the program.</summary>
		private void VisitWindowEnded(IVisitWindow visitWindow,VisitRecordingFlow visitRecordingFlow) {
			if(!ReferenceEquals(_visitWindow,visitWindow)) {
				return;
			}
			_visitWindow=null;
			if(_isEndingVisits || !ReferenceEquals(_visitFlow,visitRecordingFlow)) {
				OfferNextVisit();
				return;
			}
			if(visitRecordingFlow.State==VisitFlowState.Announcing) {
				int generation=_generation;
				_parts.ActionInvoke(() => {
					if(generation==_generation && ReferenceEquals(_visitFlow,visitRecordingFlow) && _visitWindow==null) {
						OpenVisitWindow(null);
					}
				});
				return;
			}
			visitRecordingFlow.Close();//nothing happens while it records or sends
		}

		///<summary>The visit's window, opened again when it was closed.</summary>
		private void ShowVisit() {
			if(_visitWindow!=null) {
				_visitWindow.BringForward();
			}
			else if(_visitFlow!=null) {
				OpenVisitWindow(null);
			}
		}

		private void CloseVisitWindow() {
			IVisitWindow? visitWindow=_visitWindow;
			_visitWindow=null;
			visitWindow?.CloseNow();
		}

		private void HearVisit(VisitRecordingFlow visitRecordingFlow) {
			if(!ReferenceEquals(_visitFlow,visitRecordingFlow)) {
				return;
			}
			ShowVisitBars();
			VisitFlowState state=visitRecordingFlow.State;
			if(state==_visitStateSeen) {
				return;
			}
			_visitStateSeen=state;
			bool isToTell=state==VisitFlowState.NotSent || (state==VisitFlowState.Closed && visitRecordingFlow.StatusText!="");
			if(isToTell && _visitWindow==null && !_isEndingVisits) {
				OpenVisitWindow(null);//it ended by itself, or could not be sent, with its window closed: staff are told
			}
			if(state!=VisitFlowState.Closed) {
				return;
			}
			_visitFlow=null;
			_visitFlowOptions=null;
			_visitDesk!.SetTicking(false);
			if(_isEndingVisits) {
				return;
			}
			ReadJobs();
			if(_isVisitPutAside) {
				_isVisitPutAside=false;
				ReadUnsentVisits();
			}
			OfferNextVisit();
		}

		///<summary>The last visit's recording could not be sent yet: it stays on this computer while the next one is recorded.</summary>
		private void PutVisitAside() {
			_isEndingVisits=true;
			try {
				_visitFlow!.Close();
				CloseVisitWindow();
			}
			finally {
				_isEndingVisits=false;
			}
			_isVisitPutAside=true;
		}

		private void ShowVisitBars() {
			if(_visitFlow==null || !_visitFlow.Indicator.IsShown) {
				_visitDesk?.Bars.Show(_isVisitElsewhere ? VisitIndicator.Elsewhere : VisitIndicator.None,Array.Empty<VisitBarButton>());
				return;
			}
			_visitDesk!.Bars.Show(_visitFlow.Indicator,GetVisitButtons(_visitFlow));
		}

		///<summary>The bar's buttons, Stop outermost: there as long as the microphone is the visit's.</summary>
		private static List<VisitBarButton> GetVisitButtons(VisitRecordingFlow visitRecordingFlow) {
			List<VisitBarButton> listButtons=new List<VisitBarButton> { VisitBarButton.Stop };
			VisitActions actions=visitRecordingFlow.Actions;
			if((actions & VisitActions.AnswerEveryone)!=0) {
				listButtons.Add(VisitBarButton.Answer);
			}
			else if((actions & VisitActions.AnswerOtherPatient)!=0) {
				listButtons.Add(VisitBarButton.KeepRecording);
			}
			else if((actions & VisitActions.Resume)!=0) {
				listButtons.Add(VisitBarButton.Resume);
			}
			else if((actions & VisitActions.Pause)!=0) {
				listButtons.Add(VisitBarButton.Pause);
			}
			return listButtons;
		}

		private void PressVisitBar(VisitBarButton visitBarButton) {
			if(_visitFlow==null) {
				return;
			}
			switch(visitBarButton) {
				case VisitBarButton.Pause:
					_visitFlow.Pause();
					break;
				case VisitBarButton.Resume:
					_visitFlow.Resume();
					break;
				case VisitBarButton.KeepRecording:
					_visitFlow.AnswerOtherPatient(false);
					break;
				case VisitBarButton.Answer:
					ShowVisit();
					break;
				case VisitBarButton.Stop:
					if(_visitFlow.State==VisitFlowState.Announcing) {
						_visitFlow.AnswerEveryoneAgreed(false);//nobody is known to have agreed: stopped, it is deleted
					}
					else {
						_visitFlow.Stop();
					}
					break;
			}
		}

		///<summary>The user logs off, or the program closes: before the API's session ends. What everyone agreed to is kept on this computer.</summary>
		private void EndVisits() {
			_isEndingVisits=true;
			try {
				_queueVisitsOffered.Clear();
				_visitFlow?.Dispose(_isDisposed ? VisitStopReason.ProgramClosing : VisitStopReason.LogOff);
				_visitFlow=null;
				_visitFlowOptions=null;
				_isVisitPutAside=false;
				CloseVisitWindow();
				_visitReview?.CloseNow();
				_visitDesk?.SetTicking(false);
				ShowVisitBars();
			}
			finally {
				_isEndingVisits=false;
			}
		}
		#endregion The recording

		#region The microphone's other uses
		///<summary>Why the microphone is not free for a visit, "" when it is.</summary>
		private string GetOtherRecording() {
			string mode=GetMode();
			return mode=="" ? (IsVisitElsewhere() ? VisitTexts.OtherCopy : "") : mode==SpeechButtonActions.Perio ? TextPerioUnderWay : mode==SpeechButtonActions.Observations ? TextObservationsUnderWay
				: DictationTexts.FinishFirst;
		}

		///<summary>Why a dictation, voice perio or observations cannot start now: another copy of the program records a visit, which it cannot pause; or a
		///visit's recording is being started here, or its question is open. "" when they
		///may; a visit that records is then paused by itself (TellVisitOfOthers). Asked before their microphone is looked for.</summary>
		private string GetVisitInTheWay() {
			switch(_visitFlow?.State) {
				case VisitFlowState.Announcing:
					return VisitTexts.AnswerFirst;
				case VisitFlowState.New:
				case VisitFlowState.Checking:
				case VisitFlowState.Consent:
				case VisitFlowState.Opening:
					return VisitTexts.StartingFirst;
			}
			return IsVisitElsewhere() ? VisitTexts.OtherCopy : "";
		}

		///<summary>Why Setup > Chart > Dictation does not test the microphone now: what is said in a visit is in the visit's recording alone. "" when it can.</summary>
		public string GetTestProblem() {
			return _visitFlow?.HasMicrophone??false ? VisitTexts.UnderWay : IsVisitElsewhere() ? VisitTexts.OtherCopy : "";
		}

		///<summary>What else uses the microphone may have changed: the visit's recording is paused for as long, and goes on after it.</summary>
		private void TellVisitOfOthers() {
			if(_visitFlow==null || _isTellingVisit) {
				return;
			}
			_isTellingVisit=true;
			try {
				string mode=GetMode();
				foreach((string action,VisitOtherMode visitOtherMode) in new[] { (SpeechButtonActions.Note,VisitOtherMode.Dictation),
					(SpeechButtonActions.Perio,VisitOtherMode.Perio),(SpeechButtonActions.Observations,VisitOtherMode.Observations) })
				{
					if(mode==action) {
						_visitFlow?.BeginOther(visitOtherMode);
					}
					else {
						_visitFlow?.EndOther(visitOtherMode);
					}
				}
			}
			finally {
				_isTellingVisit=false;
			}
		}
		#endregion The microphone's other uses

		#region What was left behind
		///<summary>At each sign-in, whoever signs in and whatever they may do: a recording nobody is known to have agreed to is deleted.</summary>
		private void SignInVisits() {
			_areVisitsRead=false;
			_visitOutbox=_visitParts?.FuncOutbox();
			TidyVisits();
		}

		///<summary>Also each minute: what could not be deleted at once.</summary>
		private void TidyVisits() {
			VisitOutbox? visitOutbox=_visitOutbox;
			if(visitOutbox==null) {
				return;
			}
			DictationFolder? dictationFolder=_speechSetup?.Folder;
			SpeechClient? speechClient=_speechSetup==null ? null : _speechClient;
			InBackground(() => (object)visitOutbox.Tidy(dictationFolder,speechClient),x => { });
		}

		///<summary>The setup was read and dictation is there: the recordings not sent are offered, once in a sign-in, and the consents are listened to.</summary>
		private void ReadVisitsLeft() {
			VisitOutbox? visitOutbox=_visitOutbox;
			if(visitOutbox==null || _areVisitsRead || !_isShown) {
				return;
			}
			_areVisitsRead=true;
			_disposableConsents=_visitParts!.FuncSubscribeConsents(() => _visitFlow?.ReadConsent());
			int retentionDays=_speechSetup?.RetentionDays??SpeechSetup.DefaultRetentionDays;
			TidyVisits();
			InBackground(() => (object)visitOutbox.Purge(retentionDays),x => ReadUnsentVisits());
		}

		private void ReadUnsentVisits() {
			VisitOutbox? visitOutbox=_visitOutbox;
			if(visitOutbox==null) {
				return;
			}
			InBackground(visitOutbox.GetUnsent,listUnsent => {
				foreach(DictationUnsent dictationUnsent in listUnsent??new List<DictationUnsent>()) {
					if(!_queueVisitsOffered.Contains(dictationUnsent.Id)) {
						_queueVisitsOffered.Enqueue(dictationUnsent.Id);
					}
				}
				OfferNextVisit();
			});
		}

		///<summary>One window after another; nothing while a visit is under way or its window still says something.</summary>
		private void OfferNextVisit() {
			VisitOutbox? visitOutbox=_visitOutbox;
			if(visitOutbox==null || _visitFlow!=null || _visitWindow!=null || _isEndingVisits || _queueVisitsOffered.Count==0 || UnavailableText!="") {
				return;
			}
			string id=_queueVisitsOffered.Dequeue();
			InBackground(visitOutbox.GetUnsent,listUnsent => {
				if(_visitFlow!=null || _visitWindow!=null) {
					_queueVisitsOffered.Enqueue(id);//Record Visit was pressed meanwhile
					return;
				}
				DictationUnsent? dictationUnsent=listUnsent?.FirstOrDefault(x => x.Id==id);
				if(dictationUnsent==null) {
					OfferNextVisit();//sent or deleted meanwhile
					return;
				}
				MakeVisitFlow(dictationUnsent.PatNum,dictationUnsent.AptNum).OpenUnsent(id);
				ShowVisit();
			});
		}

		private void StopVisits() {
			_disposableConsents?.Dispose();
			_disposableConsents=null;
			_visitOutbox=null;
			_areVisitsRead=false;
		}
		#endregion What was left behind
	}
}
