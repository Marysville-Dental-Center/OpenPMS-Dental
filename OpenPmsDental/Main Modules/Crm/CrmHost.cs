// CRM-1: the CRM in the main window for one sign-in at a time (docs/specs/crm.md, 11.1 and 11.5). At sign-in it decides, on a background thread,
// whether the CRM is there (Communication Contacts, the server serving it) and tells the main window. While it is there it refreshes the inbox count and the status banner at the CRM's
// interval, only while the user is active (an idle computer lets its session end), on a background thread, never overlapping. A sign-in generation
// keeps sign-ins apart: a result of an earlier sign-in is dropped. At log off it stops before the API session ends. One per main window; no static.
// CRM-1c (crm.md 12.16; owner, 2026-12-02): the count is also read again right after every action that changed a contact (the CRM's ContactChanged),
// coalesced, never overwritten by an older read (CrmCountRefresh).
// UI-ORG-1 (docs/specs/ui-organization.md #9, U8) and NO-API-QUESTION (docs/specs/no-api-question.md, section 2): the check does not decide whether the CRM's entries are shown (they are); it decides
// whether the module shows its tabs, that it is loading, or why it cannot be shown (GetLoadState), as the other modules do. Without an answer it is asked again by itself, and by the module's Refresh.
// API-RECONNECT (openpms-api-mode.md 3.13; owner, 2026-12-13): a session that timed out no longer needs a restart: while the user is active each
// refresh asks again, and once the program has opened a new session the CRM is Available again with its module and windows kept. NotServed is asked
// again at each refresh too. Only an early end (revoked) stays Ended for the sign-in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDental {
	///<summary>The one seam of the CRM's refresh (crm.md 11.5; the API's session, 2026-11-29: an event stream for staff clients is coming): what
	///tells CrmHost to refresh. Today a timer (PollingRefreshTrigger); when the program reads GET /api/v1/events, an event-stream trigger fires on
	///comm.inboxitem.*, comm.contact.updated and comm.note.* instead, with the timer kept as its fallback. Fired is raised on the UI thread.</summary>
	public interface ICrmRefreshTrigger:IDisposable {
		event EventHandler? Fired;
		void Start(TimeSpan timeSpanInterval);
		///<summary>A changed setting: takes effect from the next firing.</summary>
		void SetInterval(TimeSpan timeSpanInterval);
		void Stop();
	}

	///<summary>The refresh by polling, at the CRM's interval (the setting CrmRefreshSeconds): a WinForms timer, so Fired comes on the UI thread.
	///</summary>
	public sealed class PollingRefreshTrigger:ICrmRefreshTrigger {
		private readonly Timer _timer=new Timer();

		public event EventHandler? Fired;

		public PollingRefreshTrigger() {
			_timer.Tick+=(sender,e) => Fired?.Invoke(this,EventArgs.Empty);
		}

		public void Start(TimeSpan timeSpanInterval) {
			SetInterval(timeSpanInterval);
			_timer.Start();
		}

		public void SetInterval(TimeSpan timeSpanInterval) {
			_timer.Interval=(int)Math.Max(1000,Math.Min(int.MaxValue,timeSpanInterval.TotalMilliseconds));
		}

		public void Stop() {
			_timer.Stop();
		}

		public void Dispose() {
			_timer.Stop();
			_timer.Dispose();
		}
	}

	public sealed class CrmHost:IDisposable {
		public const string TipIdle="Not refreshed while this computer is idle.";
		private readonly Control _controlInvoke;
		private readonly ControlCrm _controlCrm;
		private readonly Action<bool> _actionSetAvailable;
		private readonly Action<string,string> _actionSetBadge;
		private readonly Action<long> _actionOpenPatient;
		private readonly Func<long> _funcSelectPatient;
		private readonly ICrmRefreshTrigger _crmRefreshTrigger;
		private int _generation;
		private bool _isPolling;
		private CrmRefreshState _crmRefreshState=new CrmRefreshState();
		///<summary>The refresh settings as last read (at the start and at each refresh), so the activity gate does not read the database each time.</summary>
		private CrmRefreshValues _crmRefreshValues=CrmRefreshValues.Default;
		///<summary>Whether the last read of the settings failed: a failure is logged once until a read succeeds.</summary>
		private bool _isSettingsReadFailing;
		///<summary>CRM-1c: the count read again after every action, for the sign-in's CRM (null while it is not there).</summary>
		private CrmCountRefresh? _crmCountRefresh;

		///<summary>The sign-in's CRM, or null while it is not there.</summary>
		public CrmSession? Session { get; private set; }
		///<summary>CRM-3b (crm.md 13.2, 13.10): told the sign-in's session once checked (Available, or Unavailable: the API not answering) and null at
		///log off; the main window gives the softphone its providers for the sign-in. On the UI thread.</summary>
		public Action<CrmSession?>? ActionSessionChanged { get; set; }
		///<summary>CRM-3b (13.5): after each refresh the API answered, the softphone sends the reports it kept. On the UI thread.</summary>
		public Action? ActionRefreshed { get; set; }
		///<summary>The windows' services for the sign-in, or null while the CRM is not there.</summary>
		public CrmUi? Ui { get; private set; }

		///<summary>actionSetAvailable is told that what the module shows has changed; actionSetBadge sets the toolbar Inbox's count and tool tip.</summary>
		public CrmHost(Control controlInvoke,ControlCrm controlCrm,Action<bool> actionSetAvailable,Action<string,string> actionSetBadge,
			Action<long> actionOpenPatient,Func<long> funcSelectPatient,ICrmRefreshTrigger? crmRefreshTrigger=null)
		{
			_controlInvoke=controlInvoke;
			_controlCrm=controlCrm;
			_actionSetAvailable=actionSetAvailable;
			_actionSetBadge=actionSetBadge;
			_actionOpenPatient=actionOpenPatient;
			_funcSelectPatient=funcSelectPatient;
			_crmRefreshTrigger=crmRefreshTrigger??new PollingRefreshTrigger();
			_crmRefreshTrigger.Fired+=Timer_Tick;
			_controlCrm.ActionFirstListFailed=AskAgainSoon;
		}

		public bool IsAvailable {
			get {
				return Session!=null && (Session.State==CrmState.Available || Session.State==CrmState.Ended) && Ui!=null;
			}
		}

		///<summary>UI-ORG-1: whether the sign-in's check is on its way (the module says so meanwhile).</summary>
		public bool IsChecking { get; private set; }

		private static bool HasPermission() {
			return Security.CurUser!=null && Security.IsAuthorized(EnumPermType.CommContacts,true);
		}

		///<summary>What the module shows now, and for Failed why (CrmEntry).</summary>
		public CodeBase.ScreenLoadState GetLoadState(out string textFailed) {
			bool hasPermission=HasPermission();
			textFailed=CrmEntry.GetFailedText(hasPermission,IsChecking,Session?.State,Session?.ExceptionLast);
			return CrmEntry.GetLoadState(hasPermission,IsChecking,Session?.State);
		}

		///<summary>For a click on Communication: why the CRM cannot be used now, "" when it can.</summary>
		public string GetMessage() {
			return CrmEntry.GetMessage(HasPermission(),IsChecking,Session?.State,Session?.ExceptionLast);
		}

		///<summary>Somebody opened the module: what had no answer before is asked for again now, not at the next refresh; and what was never asked, for a user who was given the right since.</summary>
		public void ModuleOpened() {
			if(Session==null || Session.State==CrmState.Unavailable) {
				Recheck();
				return;
			}
			AskAgainSoon();
		}

		///<summary>The time until the next refresh begins anew, as short as what the module shows now wants it.</summary>
		private void AskAgainSoon() {
			if(Session?.State==CrmState.Available && _controlCrm.IsNothingRead) {
				_crmRefreshTrigger.SetInterval(GetTimeSpanAgain());
			}
		}

		private TimeSpan GetTimeSpanAgain() {
			return TimeSpan.FromSeconds(CrmEntry.GetSecondsAgain(Session?.State,_controlCrm.IsNothingRead,_controlCrm.Visible,_crmRefreshValues.Seconds));
		}

		///<summary>UI-ORG-1: the module's Refresh while it says why the CRM is not there: asks again now (a new check), unless one is on its way.</summary>
		public void Recheck() {
			if(IsChecking || IsAvailable) {
				return;
			}
			Start();
		}

		///<summary>After a sign-in (start-up, log on again, user switch). Opens no session for a user without Communication Contacts; otherwise checks on a background thread and never makes sign-in wait.</summary>
		public void Start() {
			Stop();
			int generation=++_generation;
			Userod? userod=Security.CurUser;
			if(userod==null || !Security.IsAuthorized(EnumPermType.CommContacts,true)) {
				return;
			}
			IsChecking=true;
			_actionSetAvailable(false);//UI-ORG-1: the module says it is asking
			long userNum=userod.UserNum;
			System.Threading.Tasks.Task.Run(() => {
				CrmSession crmSession=CrmSession.Check(userNum,IsAuthorizedQuietly,ApiConnection.GetSession,ApiConnection.ETags,ApiLog.Write,
					CurrentUserNum);
				ApplyOnUiThread(generation,() => ApplyCheck(crmSession));
			});
		}

		private static bool IsAuthorizedQuietly(EnumPermType enumPermType) {
			return Security.IsAuthorized(enumPermType,true);
		}

		private static long CurrentUserNum() {
			return Security.CurUser?.UserNum??0;
		}

		///<summary>Runs action on the UI thread unless a log off or another sign-in came since generation (its result belongs to an earlier user).</summary>
		private void ApplyOnUiThread(int generation,Action action) {
			if(_controlInvoke.IsDisposed || !_controlInvoke.IsHandleCreated) {
				return;
			}
			try {
				_controlInvoke.BeginInvoke((Action)(() => {
					if(generation!=_generation) {
						return;
					}
					action();
				}));
			}
			catch(InvalidOperationException ex) {
				ApiLog.Write("The CRM's result could not be shown: "+ex.Message);//the window is closing
			}
		}

		private void ApplyCheck(CrmSession crmSession) {
			Session=crmSession;
			IsChecking=false;
			ReadRefreshValues();
			if(crmSession.State!=CrmState.Available) {
				_actionSetAvailable(false);//UI-ORG-1: the module says why (not served, not answering), from the state now
			}
			if(crmSession.State==CrmState.Available) {
				if(Ui!=null) {
					Ui.ContactChanged-=Ui_ContactChanged;
					Ui.CloseAll();//API-RECONNECT: a CRM that was not served and is again starts its windows anew
				}
				Ui=CreateUi(crmSession);
				Ui.ContactChanged+=Ui_ContactChanged;
				_controlCrm.Initialize(Ui);
				_actionSetAvailable(true);
				_crmRefreshState=new CrmRefreshState();
				_crmCountRefresh=CreateCountRefresh(crmSession,_generation);
			}
			//API-RECONNECT: NotServed is asked again at each refresh too, like Unavailable.
			if(crmSession.State==CrmState.Available || crmSession.State==CrmState.Unavailable || crmSession.State==CrmState.NotServed) {
				_crmRefreshTrigger.Start(GetTimeSpanAgain());
				ActionSessionChanged?.Invoke(crmSession);
			}
			if(crmSession.State==CrmState.Available) {
				Timer_Tick(this,EventArgs.Empty);//the first count now
			}
		}

		private CrmUi CreateUi(CrmSession crmSession) {
			CrmUi crmUi=new CrmUi(crmSession);
			crmUi.ListUsers=Userods.GetDeepCopy(true).Where(x => !x.IsHidden).OrderBy(x => x.UserName)
				.Select(x => new CrmUser(x.UserNum,x.UserName)).ToList();
			crmUi.FuncUserName=userNum => {
				string name="";
				CodeBase.ODException.SwallowAnyException(() => name=Userods.GetName(userNum)??"");
				return name;
			};
			crmUi.FuncPatientName=patNum => {
				string name="";
				CodeBase.ODException.SwallowAnyException(() => name=Patients.GetNameFL(patNum)??"");
				return name;
			};
			crmUi.ActionOpenPatient=_actionOpenPatient;
			crmUi.FuncSelectPatient=_funcSelectPatient;
			crmUi.FuncCall=null;//CRM-1's seam, left for a host without click to call
			crmUi.ClickToCallDialer=OpenPmsDental.UI.ClickToCall.FindDialer();//CRM-3c: this workstation's softphone (absent while it is off)
			crmUi.FuncCreateSoundOutput=() => new NAudioSoundOutput();
			crmUi.FuncIsPollAllowed=IsUserActive;
			crmUi.RefreshSeconds=_crmRefreshValues.Seconds;
			//CRM-2 (crm.md 14.18, answer 4): a picture received in a text saved to the chart's images, with Image Create.
			if(Security.IsAuthorized(EnumPermType.ImageCreate,suppressMessage:true)) {
				crmUi.FuncSavePictureToChart=CrmTextPictureSave.Save;
				CodeBase.ODException.SwallowAnyException(() => crmUi.ListImageCategories=Defs.GetDefsForCategory(DefCat.ImageCats,true)
					.Select(x => new KeyValuePair<long,string>(x.DefNum,x.ItemName)).ToList());
			}
			return crmUi;
		}

		///<summary>CRM-1c (crm.md 12.16): reads the count on a background thread and shows it on the UI thread, dropped after a log off or another sign-in.
		///</summary>
		private CrmCountRefresh CreateCountRefresh(CrmSession crmSession,int generation) {
			return new CrmCountRefresh(() => crmSession.Client.CountInbox(),
				action => System.Threading.Tasks.Task.Run(action),
				action => ApplyOnUiThread(generation,action),
				ShowCount,
				apiException => {
					if(_crmRefreshState.Fail()) {
						ApiLog.Write("The CRM's count after an action could not be read: "+apiException.GetType().Name+" "+apiException.Status);
					}
				});
		}

		///<summary>CRM-1c: a contact changed through the CRM's windows (an action succeeded): the count is read again now, coalesced (crm.md 12.16).
		///</summary>
		private void Ui_ContactChanged(object? sender,EventArgs e) {
			if(_controlInvoke.InvokeRequired) {
				ApplyOnUiThread(_generation,() => Ui_ContactChanged(sender,e));
				return;
			}
			if(Session==null || Session.State!=CrmState.Available || _crmCountRefresh==null) {
				return;
			}
			_crmCountRefresh.RequestAfterAction();
		}

		///<summary>Shows a count read (the poll's or an action's): the toolbar's badge with when it was read, and the Inbox tab.</summary>
		private void ShowCount(CountCommInboxResponse countCommInboxResponse) {
			_crmRefreshState.Apply(countCommInboxResponse,DateTimeOffset.Now);
			ShowBadge();
		}

		private void ShowBadge() {
			string tip=_crmRefreshState.DateTimeRead==null ? "The follow-up inbox."
				: "The follow-up inbox; read at "+_crmRefreshState.DateTimeRead.Value.LocalDateTime.ToShortTimeString()+".";
			_actionSetBadge(_crmRefreshState.GetBadgeText(),tip);
			_controlCrm.SetInboxCount(_crmRefreshState.GetBadgeText());
		}

		private bool IsUserActive() {
			return CrmRefreshSetting.IsUserActive(Security.DateTimeLastActivity,DateTime.Now,_crmRefreshValues.ActiveMinutes);
		}

		///<summary>Reads the refresh settings (one query, or the list in memory). When the database does not answer, logs it once and keeps the values read last.</summary>
		private void ReadRefreshValues() {
			try {
				_crmRefreshValues=CrmRefreshSetting.Read();
				_isSettingsReadFailing=false;
			}
			catch(Exception ex) when(ex is MySqlConnector.MySqlException || ex is ApiException || ex is InvalidOperationException || ex is ApplicationException) {
				if(!_isSettingsReadFailing) {
					ApiLog.Write("The CRM's refresh settings could not be read; the last ones stay in use: "+ex.GetType().Name);
				}
				_isSettingsReadFailing=true;
			}
		}

		private void Timer_Tick(object? sender,EventArgs e) {
			CrmSession? crmSession=Session;
			if(crmSession==null || _isPolling || (crmSession.State==CrmState.Ended && crmSession.IsEndFinal)) {
				return;
			}
			ReadRefreshValues();
			_crmRefreshTrigger.SetInterval(GetTimeSpanAgain());//a changed setting takes effect at the next refresh
			if(!IsUserActive()) {
				_actionSetBadge(_crmRefreshState.GetBadgeText(),TipIdle);
				return;
			}
			_isPolling=true;
			int generation=_generation;
			//API-RECONNECT: Unavailable, NotServed and Ended after a time-out ask again (the session reopened after the user's activity).
			bool isRecheck=crmSession.IsRecheckDue;
			bool canSeeStatus=crmSession.Permissions.CanSeeStatus;
			//CRM-1c: the poll's count takes a ticket too, so an answer older than an action's read is not shown over it (crm.md 12.16).
			long ticket=isRecheck ? 0 : _crmCountRefresh?.BeginRead()??0;
			System.Threading.Tasks.Task.Run(() => {
				if(isRecheck) {
					bool isChanged=crmSession.Recheck(IsAuthorizedQuietly,ApiConnection.GetSession,ApiLog.Write);
					ApplyOnUiThread(generation,() => {
						_isPolling=false;
						if(isChanged) {
							ApplyRechecked(crmSession);
						}
						else if(crmSession.State==CrmState.Unavailable) {
							_actionSetAvailable(false);//the reason can be another one now
						}
					});
					return;
				}
				CountCommInboxResponse? countCommInboxResponse=null;
				string banner="";
				ApiException? apiException=null;
				try {
					countCommInboxResponse=crmSession.Client.CountInbox();
					if(canSeeStatus) {
						banner=CommFormat.StatusBannerText(crmSession.Client.GetStatus(),crmSession.TimeZone);
					}
				}
				catch(ApiException ex) {
					apiException=ex;
				}
				ApplyOnUiThread(generation,() => ApplyRefresh(crmSession,countCommInboxResponse,banner,apiException,ticket));
			});
		}

		///<summary>A recheck changed the state (on the UI thread): Ended after a time-out that is Available again keeps its module and windows and
		///reads the count now; Ended that turned final shows the early end's banner and stops; one of a locked user says until when, and is asked again; anything else is the sign-in's check (ApplyCheck).
		///</summary>
		private void ApplyRechecked(CrmSession crmSession) {
			if(crmSession.State==CrmState.Available && Ui!=null && Ui.Session==crmSession) {
				ApiLog.Write("The CRM is available again: the OpenPMS API session was opened again for this sign-in.");
				_crmRefreshState=new CrmRefreshState();
				_controlCrm.ShowBanner("",false);
				_controlCrm.SetWriteEnabled();
				ActionSessionChanged?.Invoke(crmSession);
				Timer_Tick(this,EventArgs.Empty);//the count now
				return;
			}
			if(crmSession.State==CrmState.Ended) {
				if(crmSession.IsEndFinal) {
					_crmRefreshTrigger.Stop();//ended early now: final for the sign-in
				}
				_controlCrm.ShowBanner(crmSession.MessageEnded,false);
				_controlCrm.SetWriteEnabled();
				return;
			}
			ApplyCheck(crmSession);//Available: the module's tabs; NotServed: it says so (UI-ORG-1)
		}

		private void ApplyRefresh(CrmSession crmSession,CountCommInboxResponse? countCommInboxResponse,string banner,ApiException? apiException,long ticket) {
			_isPolling=false;
			bool isAnswering=countCommInboxResponse!=null;
			crmSession.ApplyRefresh(isAnswering,apiException);
			if(apiException!=null && _crmRefreshState.Fail()) {
				ApiLog.Write("The CRM's refresh failed: "+apiException.GetType().Name+" "+apiException.Status);
			}
			//CRM-1c: an action's read that started after this poll and was shown already keeps its newer count (crm.md 12.16).
			if(countCommInboxResponse!=null && (_crmCountRefresh==null || _crmCountRefresh.IsNewest(ticket))) {
				_crmRefreshState.Apply(countCommInboxResponse,DateTimeOffset.Now);
			}
			//CRM-1b: a source behind or down says so with Sync status, which opens the Sync tab (crm.md 12.4.2).
			bool isSyncProblem=banner!="";
			if(crmSession.State==CrmState.Ended) {
				if(crmSession.IsEndFinal) {
					_crmRefreshTrigger.Stop();//ended early: final for the sign-in
				}
				banner=crmSession.MessageEnded;//API-RECONNECT: a time-out says it reconnects; an early end says to sign in again
				isSyncProblem=false;
			}
			else if(!isAnswering) {
				banner="The OpenPMS API is not answering; the CRM's lists may be out of date and changes cannot be saved until it is back.";
				banner=apiException?.GetNoAnswerText(banner)??banner;
				isSyncProblem=false;
			}
			ShowBadge();
			_controlCrm.ShowBanner(banner,isSyncProblem);
			_controlCrm.SetWriteEnabled();
			if(Ui!=null) {
				Ui.RefreshSeconds=_crmRefreshValues.Seconds;
			}
			//11.5: the Inbox tab on screen reads its first page again at every interval (the count alone misses some items); it waits while a box is
			//open, at most two minutes (12.3).
			if(isAnswering && _controlCrm.Visible) {
				_controlCrm.RefreshFromTimer();
			}
			if(isAnswering) {
				ActionRefreshed?.Invoke();
			}
		}

		///<summary>Log off, user switch, exit: before the API session ends. Stops the refresh, closes the CRM's windows; a result
		///still on its way is dropped (the generation moves on).</summary>
		public void Stop() {
			_generation++;
			_crmRefreshTrigger.Stop();
			_isPolling=false;
			Ui?.CloseAll();
			_controlCrm.Clear();
			bool wasAvailable=IsAvailable;
			if(Ui!=null) {
				Ui.ContactChanged-=Ui_ContactChanged;
			}
			_crmCountRefresh=null;
			Ui=null;
			Session=null;
			IsChecking=false;
			if(wasAvailable) {
				_actionSetAvailable(false);
			}
			_actionSetBadge("","");
			ActionSessionChanged?.Invoke(null);
		}

		public void Dispose() {
			_crmRefreshTrigger.Stop();
			_crmRefreshTrigger.Dispose();
		}
	}
}
