// CRM-1: what the CRM's windows share for one sign-in (docs/specs/crm.md, sections 11.2 and 11.6): the CrmSession, the names of users and patients,
// the program's patient actions (open a chart, choose a patient), the sound output, the call seam (null until CRM-3c), the open contact windows,
// and running an API call off the UI thread. The main window makes one per sign-in (CrmHost) and drops it at log off; nothing here is static.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDental {
	///<summary>A user the CRM can assign a contact to.</summary>
	public sealed class CrmUser {
		public long UserNum { get; }
		public string Name { get; }

		public CrmUser(long userNum,string name) {
			UserNum=userNum;
			Name=name;
		}
	}

	///<summary>The services of the CRM's windows for one sign-in. The program fills them from its own code (FormOpenDental's CrmHost); the gallery and
	///the layout audits fill them with fictional values and no-op actions.</summary>
	public sealed class CrmUi {
		private readonly Dictionary<long,FrmCrmContact> _dictContactWindows=new Dictionary<long,FrmCrmContact>();

		public CrmSession Session { get; }
		///<summary>The users a contact can be assigned to, by name.</summary>
		public List<CrmUser> ListUsers { get; set; }=new List<CrmUser>();
		///<summary>A user's name by UserNum ("" when unknown).</summary>
		public Func<long,string> FuncUserName { get; set; }=x => "";
		///<summary>A patient's name by PatNum, from the program's own database ("" when unknown).</summary>
		public Func<long,string> FuncPatientName { get; set; }=x => "";
		///<summary>Goes to the patient in the main window (its Family module).</summary>
		public Action<long> ActionOpenPatient { get; set; }=x => { };
		///<summary>The program's patient select window: the chosen PatNum, or 0.</summary>
		public Func<long> FuncSelectPatient { get; set; }=() => 0;
		///<summary>The call seam (11.2): dials a number through the softphone. Null until CRM-3c passes it: the Call buttons are then shown disabled.
		///</summary>
		public Func<string,bool>? FuncCall { get; set; }
		///<summary>CRM-3c (docs/specs/click-to-call.md): this workstation's click to call (the main window's dialer). Null, or absent while the
		///softphone is off: the contact window's Call button stays as CRM-1 left it (FuncCall's seam).</summary>
		public OpenPmsDentalBusiness.Softphone.IClickToCallDialer? ClickToCallDialer { get; set; }
		///<summary>Makes the output a recording or voicemail plays through (NAudio in the program).</summary>
		public Func<ICommSoundOutput> FuncCreateSoundOutput { get; set; }=() => new SilentSoundOutput();
		///<summary>Now, by the workstation's clock (the follow-up's bounds); the tests pass their own.</summary>
		public Func<DateTimeOffset> FuncNow { get; set; }=() => DateTimeOffset.Now;
		///<summary>Whether a refresh may be sent now: the user was active within the CRM's setting (11.5, so an idle computer lets its session end).
		///</summary>
		public Func<bool> FuncIsPollAllowed { get; set; }=() => true;
		///<summary>Seconds between refreshes (the CRM's setting, 11.5).</summary>
		public int RefreshSeconds { get; set; }=CrmRefreshSetting.DefaultSeconds;
		///<summary>Raised after a contact changed through a window (saved, sorted, merged, linked), so the module reads its lists again.</summary>
		public event EventHandler? ContactChanged;
		///<summary>The gallery and the layout audits: the windows show what they are given and read nothing, and no timer runs.</summary>
		public bool IsPreview { get; set; }
		///<summary>The clock of the inbox's wait (CrmInboxAge); the gallery passes a fixed one.</summary>
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;
		private readonly object _lockCache=new object();
		private CommVersioned<CommPracticeSettings>? _commVersionedSettings;
		private DateTimeOffset _dateTimeSettingsRead;
		private CommLiveCallList? _commLiveCallList;
		private DateTimeOffset _dateTimeLiveRead;

		///<summary>CRM-2 (crm.md 14.18, answer 4): saves a picture received in a text to a chart's images: (PatNum, image category, the bytes, the media
		///type) to "" when saved, else why not. Null where the program cannot (the gallery): the Picture window then offers no Save.</summary>
		public Func<long,long,byte[],string,string>? FuncSavePictureToChart { get; set; }
		///<summary>CRM-2: the chart's image categories offered by the Picture window's Save (DefNum, name).</summary>
		public List<KeyValuePair<long,string>> ListImageCategories { get; set; }=new List<KeyValuePair<long,string>>();
		private List<CommLine>? _listLines;
		private DateTimeOffset _dateTimeLinesRead;
		private List<WorkflowTemplate>? _listTemplates;
		private DateTimeOffset _dateTimeTemplatesRead;
		private readonly Dictionary<long,WorkflowCalendar> _dictCalendars=new Dictionary<long,WorkflowCalendar>();
		private DateTimeOffset _dateTimeCalendarsRead;

		public CrmUi(CrmSession crmSession) {
			Session=crmSession;
		}

		///<summary>CRM-2: the practice's lines (the texting lines, their picture limit), read again when older than the refresh interval; null when not
		///served or not readable. Synchronous: call it on a background thread.</summary>
		public List<CommLine>? GetLinesCached() {
			if(!Session.Permissions.CanReadLines) {
				return null;
			}
			lock(_lockCache) {
				if(_listLines!=null && TimeProvider.GetUtcNow()-_dateTimeLinesRead<TimeSpan.FromSeconds(RefreshSeconds)) {
					return _listLines;
				}
			}
			if(IsPreview) {
				return _listLines;
			}
			try {
				List<CommLine> listLines=Client.ListLines();
				lock(_lockCache) {
					_listLines=listLines;
					_dateTimeLinesRead=TimeProvider.GetUtcNow();
				}
				return listLines;
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM could not read the lines: "+ex.GetType().Name+" "+ex.Status);
				lock(_lockCache) {
					return _listLines;
				}
			}
		}

		///<summary>CRM-2: the shared text templates (14.18, answer 2), read again when older than the refresh interval; empty when not served or not
		///readable. Synchronous.</summary>
		public List<WorkflowTemplate> GetTemplatesCached() {
			if(!Session.Permissions.CanUseTemplates) {
				return new List<WorkflowTemplate>();
			}
			lock(_lockCache) {
				if(_listTemplates!=null && (IsPreview || TimeProvider.GetUtcNow()-_dateTimeTemplatesRead<TimeSpan.FromSeconds(RefreshSeconds))) {
					return _listTemplates;
				}
			}
			if(IsPreview) {
				return new List<WorkflowTemplate>();
			}
			try {
				List<WorkflowTemplate> listTemplates=CrmTextTemplates.ForTexts(Client.ListTextTemplates());
				lock(_lockCache) {
					_listTemplates=listTemplates;
					_dateTimeTemplatesRead=TimeProvider.GetUtcNow();
				}
				return listTemplates;
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM could not read the text templates: "+ex.GetType().Name+" "+ex.Status);
				lock(_lockCache) {
					return _listTemplates??new List<WorkflowTemplate>();
				}
			}
		}

		///<summary>CRM-2: the quiet hours of a clinic (0: the practice's), read again when older than the refresh interval; null when not served or not
		///readable. Synchronous.</summary>
		public WorkflowCalendar? GetCalendarCached(long clinicNum) {
			if(!Session.Permissions.CanReadQuietHours) {
				return null;
			}
			lock(_lockCache) {
				if(_dictCalendars.TryGetValue(clinicNum,out WorkflowCalendar? workflowCalendar)
					&& (IsPreview || TimeProvider.GetUtcNow()-_dateTimeCalendarsRead<TimeSpan.FromSeconds(RefreshSeconds)))
				{
					return workflowCalendar;
				}
			}
			if(IsPreview) {
				return null;
			}
			try {
				WorkflowCalendar workflowCalendar=Client.GetCalendar(clinicNum==0 ? (long?)null : clinicNum);
				lock(_lockCache) {
					_dictCalendars[clinicNum]=workflowCalendar;
					_dateTimeCalendarsRead=TimeProvider.GetUtcNow();
				}
				return workflowCalendar;
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM could not read the quiet hours: "+ex.GetType().Name+" "+ex.Status);
				return null;
			}
		}

		///<summary>For the gallery and the tests: lines, templates and the quiet hours as if read now.</summary>
		public void SetTextDataForPreview(List<CommLine>? listLines,List<WorkflowTemplate>? listTemplates,WorkflowCalendar? workflowCalendar) {
			lock(_lockCache) {
				_listLines=listLines;
				_dateTimeLinesRead=TimeProvider.GetUtcNow();
				_listTemplates=listTemplates;
				_dateTimeTemplatesRead=TimeProvider.GetUtcNow();
				_dictCalendars.Clear();
				if(workflowCalendar!=null) {
					_dictCalendars[0]=workflowCalendar;
				}
				_dateTimeCalendarsRead=TimeProvider.GetUtcNow();
			}
		}

		///<summary>CRM-2: the lines and templates as last read, without reading (the UI thread).</summary>
		public List<CommLine>? LinesLastRead {
			get {
				lock(_lockCache) {
					return _listLines;
				}
			}
		}

		///<summary>The communication part's practice settings (the inbox's wait colours, the practice's lead sources: the OpenPMS API keeps them, crm.md
		///12.15 answer 5), read again when older than the refresh interval; null when the server does not serve them or they could not be read (the
		///windows then show no colours and keep the free-text source). Synchronous: call it on a background thread.</summary>
		public CommPracticeSettings? GetSettingsCached() {
			if(!Session.Permissions.IsServed(ApiOperations.GetSettingValues)) {
				return null;
			}
			lock(_lockCache) {
				if(_commVersionedSettings!=null && TimeProvider.GetUtcNow()-_dateTimeSettingsRead<TimeSpan.FromSeconds(RefreshSeconds)) {
					return _commVersionedSettings.Value;
				}
			}
			try {
				CommVersioned<CommPracticeSettings> commVersioned=Client.GetSettings();
				lock(_lockCache) {
					_commVersionedSettings=commVersioned;
					_dateTimeSettingsRead=TimeProvider.GetUtcNow();
				}
				return commVersioned.Value;
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM could not read the communication settings: "+ex.GetType().Name+" "+ex.Status);
				lock(_lockCache) {
					return _commVersionedSettings?.Value;
				}
			}
		}

		///<summary>For the gallery and the tests: settings as if read now.</summary>
		public void SetSettingsForPreview(CommPracticeSettings commSettings) {
			lock(_lockCache) {
				_commVersionedSettings=new CommVersioned<CommPracticeSettings>(commSettings,"");
				_dateTimeSettingsRead=TimeProvider.GetUtcNow();
			}
		}

		///<summary>The settings as last read, without reading (the UI thread), or null.</summary>
		public CommPracticeSettings? SettingsLastRead {
			get {
				lock(_lockCache) {
					return _commVersionedSettings?.Value;
				}
			}
		}

		///<summary>The calls going on now, read at most every few seconds however many windows ask (the module's Inbox tab and each contact window on
		///screen, crm.md 12.15 answer 4); null when the server does not serve them. Synchronous: call it on a background thread. Throws ApiException.
		///</summary>
		public CommLiveCallList? GetLiveCallsCached() {
			if(!Session.Permissions.IsServed(ApiOperations.ListCommLiveCalls)) {
				return null;
			}
			lock(_lockCache) {
				if(_commLiveCallList!=null && TimeProvider.GetUtcNow()-_dateTimeLiveRead<TimeSpan.FromSeconds(CrmLiveCalls.PollSeconds-1)) {
					return _commLiveCallList;
				}
			}
			CommLiveCallList commLiveCallList=Client.ListLiveCalls();
			lock(_lockCache) {
				_commLiveCallList=commLiveCallList;
				_dateTimeLiveRead=TimeProvider.GetUtcNow();
			}
			return commLiveCallList;
		}

		///<summary>Whether On a call now may be read now: the CRM available and answering, and the user active (11.5's gate).</summary>
		public bool IsLivePollAllowed() {
			return !IsPreview && Session.State==CrmState.Available && FuncIsPollAllowed();
		}

		public CommClient Client {
			get {
				return Session.Client;
			}
		}

		public void RaiseContactChanged() {
			ContactChanged?.Invoke(this,EventArgs.Empty);
		}

		///<summary>Opens a contact from a list: with the list item's own ETag when the server gives one (crm.md 11.8), the window shows it as it is and
		///reads only the timeline; otherwise it reads the contact alone first.</summary>
		public void OpenContact(CommContact commContact,bool isForText=false) {
			string eTag=CommExtras.GetItemETag(commContact);
			OpenContact(commContact.ContactNum,eTag=="" ? null : new CommVersioned<CommContact>(commContact,eTag),isForText);
		}

		///<summary>Adds a number (createCommContact: the number's contact when it has one) on a background thread and opens it; the message of a refusal
		///otherwise.</summary>
		public async Task<string> AddAndOpenAsync(UIElement uIElement,string phone) {
			try {
				CommContact commContact=await RunAsync(uIElement,() => Client.CreateContact(phone,null,null));
				OpenContact(commContact.ContactNum);
				RaiseContactChanged();
				return "";
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				return GetMessage(ex);
			}
		}

		///<summary>Opens the contact's window, or brings it to the front when it is open (one window per contact). isForText: an inbox row there for a
		///text, the keyboard goes to the Send a text box (CRM-2, crm.md 14.7).</summary>
		public void OpenContact(long contactNum,CommVersioned<CommContact>? commVersionedFromList=null,bool isForText=false) {
			if(_dictContactWindows.TryGetValue(contactNum,out FrmCrmContact? frmCrmContactOpen)) {
				frmCrmContactOpen.Activate();
				if(isForText) {
					frmCrmContactOpen.FocusTextBox();
				}
				return;
			}
			FrmCrmContact frmCrmContact=new FrmCrmContact(this,contactNum,commVersionedFromList,null,isForText);
			_dictContactWindows[contactNum]=frmCrmContact;
			frmCrmContact.FormClosed+=(sender,e) => _dictContactWindows.Remove(contactNum);
			frmCrmContact.Show();
		}

		///<summary>Closes the open window of a contact that was merged into another one (review finding 12), with the reason.</summary>
		public void CloseMerged(long contactNum) {
			if(_dictContactWindows.TryGetValue(contactNum,out FrmCrmContact? frmCrmContact)) {
				frmCrmContact.CloseMerged();
			}
		}

		///<summary>Closes every open contact window (log off, user switch: the windows belong to the sign-in).</summary>
		public void CloseAll() {
			foreach(FrmCrmContact frmCrmContact in new List<FrmCrmContact>(_dictContactWindows.Values)) {
				frmCrmContact.Close();
			}
			_dictContactWindows.Clear();
		}

		///<summary>Runs a synchronous API call on a background thread with element disabled and the wait cursor, and returns its result on the UI
		///thread (review finding 14: with the API down a call can take its time limit). Exceptions come back to the awaiting handler.</summary>
		public static async Task<T> RunAsync<T>(UIElement uIElement,Func<T> func) {
			uIElement.IsEnabled=false;
			Cursor? cursorOld=Mouse.OverrideCursor;
			Mouse.OverrideCursor=Cursors.Wait;
			try {
				return await Task.Run(func);
			}
			finally {
				Mouse.OverrideCursor=cursorOld;
				uIElement.IsEnabled=true;
			}
		}

		///<summary>The message for a failed call: the API's (already worded for people), or a sentence for anything else.</summary>
		public static string GetMessage(Exception exception) {
			if(exception is ApiException || exception is ArgumentException) {
				return exception.Message;
			}
			return "The CRM could not do this: "+exception.Message;
		}
	}

	///<summary>An output that plays nothing (the gallery, the layout audits).</summary>
	public sealed class SilentSoundOutput:ICommSoundOutput {
		public string Play(byte[] bytes,CommAudioKind commAudioKind,Action actionEnded) {
			return "";
		}

		public void Stop() {
		}

		public void Pause() {
		}

		public void Resume() {
		}

		public TimeSpan Position { get; set; }
		public TimeSpan Length => TimeSpan.Zero;
	}
}
