// CRM-1: whether the CRM is there for the signed-in user, what the server serves of it, what the user may do, and the refresh setting and state
// (docs/specs/crm.md, sections 11.1, 11.5 and 11.6). No window and no static state: the main window owns one CrmSession per sign-in.
// API-RECONNECT (openpms-api-mode.md 3.13): Ended after a time-out and NotServed are asked again at each refresh while the user is active.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>The CRM's state for a sign-in (11.1).</summary>
	public enum CrmState {
		///<summary>The user has no Communication Contacts: no session is opened.</summary>
		NoPermission,
		///<summary>The server does not serve CRM-1's core operations (or another major version of the specification): asked again at every refresh
		///(API-RECONNECT), so the CRM appears when the API serves it.</summary>
		NotServed,
		///<summary>The API could not be asked (down, the session refused) before the module first appeared: asked again at every refresh.</summary>
		Unavailable,
		Available,
		///<summary>Once Available, the session ended: the module stays with a banner and writes are disabled. Ended early (ApiSession.MessageEnded,
		///IsEndFinal) it stays so for the sign-in and polling stops; timed out (ApiSession.MessageTimedOut) it is asked again at each refresh while the
		///user is active, and Available once the program has opened a new session (API-RECONNECT, openpms-api-mode.md 3.13).</summary>
		Ended,
	}

	///<summary>The decision of 11.1, as a pure function.</summary>
	public static class CrmAvailability {
		///<summary>The core set: the server must list every one for the module to be there.</summary>
		public static IReadOnlyList<string> CoreOperationIds { get; }=Array.AsReadOnly(new[] {
			ApiOperations.ListCommContacts.OperationId,ApiOperations.GetCommContact.OperationId,ApiOperations.UpdateCommContact.OperationId,
			ApiOperations.ListCommContactTimeline.OperationId,ApiOperations.CreateCommNote.OperationId,ApiOperations.GetCommNote.OperationId,
			ApiOperations.UpdateCommNote.OperationId,ApiOperations.ListCommInbox.OperationId,ApiOperations.CountCommInbox.OperationId });

		///<summary>systemCapabilities: the server's answer, or null when it could not be read (then Unavailable).</summary>
		public static CrmState Decide(bool hasPermission,SystemCapabilities? systemCapabilities) {
			if(!hasPermission) {
				return CrmState.NoPermission;
			}
			if(systemCapabilities==null) {
				return CrmState.Unavailable;
			}
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) || !ApiRouting.IsServed(systemCapabilities,CoreOperationIds)) {
				return CrmState.NotServed;
			}
			return CrmState.Available;
		}
	}

	///<summary>What the signed-in user may do in the CRM: the server serves the operation and the user has its permission (11.6). The UI hides the rest;
	///the API checks again.</summary>
	public sealed class CrmPermissions {
		private readonly HashSet<string> _hashSetServed;
		private readonly Func<EnumPermType,bool> _funcIsAuthorized;

		///<summary>hashSetServed: the operationIds the capabilities list (ApiRouting.GetOperationsListed); funcIsAuthorized: the user's permission check
		///without a message (Security.IsAuthorized(perm,true) in the program).</summary>
		public CrmPermissions(IEnumerable<string> operationsServed,Func<EnumPermType,bool> funcIsAuthorized) {
			_hashSetServed=new HashSet<string>(operationsServed,StringComparer.Ordinal);
			_funcIsAuthorized=funcIsAuthorized;
		}

		public bool IsServed(ApiOperation apiOperation) {
			return _hashSetServed.Contains(apiOperation.OperationId);
		}

		private bool Can(ApiOperation apiOperation,EnumPermType? enumPermType=EnumPermType.CommContacts) {
			return IsServed(apiOperation) && (enumPermType==null || _funcIsAuthorized(enumPermType.Value));
		}

		public bool CanAddContact => Can(ApiOperations.CreateCommContact);
		public bool CanClassify => Can(ApiOperations.ClassifyCommContact);
		///<summary>Merge reads the other contact by search (listCommContacts, core).</summary>
		public bool CanMerge => Can(ApiOperations.MergeCommContacts);
		public bool CanLinkPatient => Can(ApiOperations.ListCommContactPatientMatches) && Can(ApiOperations.LinkCommContactPatient,EnumPermType.PatientEdit);
		public bool CanUnlinkPatient => Can(ApiOperations.UnlinkCommContactPatient,EnumPermType.PatientEdit);
		public bool CanCreatePatient => Can(ApiOperations.ListCommContactPatientMatches)
			&& Can(ApiOperations.CreateCommContactPatient,EnumPermType.PatientEdit);
		public bool CanSeeNoteHistory => Can(ApiOperations.ListCommNoteRevisions);
		public bool CanSeeCalls => Can(ApiOperations.ListCommCalls);
		///<summary>A call's recording plays for Listen to Call Recordings only.</summary>
		public bool CanPlayRecording => Can(ApiOperations.GetCommCallRecording,EnumPermType.CallRecordingListen) && Can(ApiOperations.GetCommCall);
		///<summary>Voicemail needs no permission of its own (owner, 2026-11-28); it is in the CRM module, which needs Communication Contacts.</summary>
		public bool CanSeeVoicemail => Can(ApiOperations.ListCommVoicemails,null);
		public bool CanPlayVoicemail => Can(ApiOperations.GetCommVoicemailAudio,null);
		public bool CanPutInInbox => Can(ApiOperations.PutCommContactInInbox);
		public bool CanHandle => Can(ApiOperations.HandleCommInboxContact);
		public bool CanNotAFit => Can(ApiOperations.MarkCommContactNotAFit);
		public bool CanReopen => Can(ApiOperations.ReopenCommInboxItem);
		public bool CanSeeStatus => Can(ApiOperations.GetCommStatus,null);
		///<summary>CRM-1b: On a call now and the contact window's call bar (listCommLiveCalls).</summary>
		public bool CanSeeLiveCalls => Can(ApiOperations.ListCommLiveCalls);
		///<summary>CRM-1b: Got their number? on a call of the contact for callers with no caller ID (assignCommCallNumber).</summary>
		public bool CanAssignCallNumber => Can(ApiOperations.AssignCommCallNumber);
		///<summary>CRM-1b: the practice's lead sources and the inbox's wait colours (API-SET-1: the settings catalog's values, part Comm).</summary>
		public bool CanReadSettings => Can(ApiOperations.GetSettingValues);
		///<summary>Setup > CRM: the program's own setting (Setup).</summary>
		public bool CanEditSettings => _funcIsAuthorized(EnumPermType.Setup);
		///<summary>CRM-2 (crm.md 14.10): the Send a text band (sendCommText, Text Message Send).</summary>
		public bool CanSendText => Can(ApiOperations.SendCommText,EnumPermType.TextMessageSend);
		///<summary>CRM-2: the conversations in History (listCommTexts, Text Message View).</summary>
		public bool CanSeeTexts => Can(ApiOperations.ListCommTexts,EnumPermType.TextMessageView);
		///<summary>CRM-2: the check before typing (checkCommTextable, Text Message View).</summary>
		public bool CanCheckText => Can(ApiOperations.CheckCommTextable,EnumPermType.TextMessageView);
		///<summary>CRM-2: a text's pictures (getCommTextMedia, Text Message View).</summary>
		public bool CanSeeTextPictures => Can(ApiOperations.GetCommTextMedia,EnumPermType.TextMessageView);
		///<summary>CRM-2: one text (getCommText: Recently closed's "texted them at", Text Message View).</summary>
		public bool CanReadText => Can(ApiOperations.GetCommText,EnumPermType.TextMessageView);
		///<summary>CRM-2: since when a number replied STOP (getCommOptOutStatus, Text Message View).</summary>
		public bool CanSeeOptOutStatus => Can(ApiOperations.GetCommOptOutStatus,EnumPermType.TextMessageView);
		///<summary>CRM-2: Asked not to be texted? (createCommOptOut, Text Message Send).</summary>
		public bool CanRecordOptOut => Can(ApiOperations.CreateCommOptOut,EnumPermType.TextMessageSend);
		///<summary>CRM-2: the From combo and the picture limit (listCommLines, no permission).</summary>
		public bool CanReadLines => Can(ApiOperations.ListCommLines,null);
		///<summary>CRM-2 (14.18, answer 2): the templates beside the box (listWorkflowTemplates and previewWorkflowTemplate, Text Message Send).</summary>
		public bool CanUseTemplates => Can(ApiOperations.ListWorkflowTemplates,EnumPermType.TextMessageSend) && IsServed(ApiOperations.PreviewWorkflowTemplate);
		///<summary>CRM-2: the quiet hours' times (getWorkflowCalendar, no permission).</summary>
		public bool CanReadQuietHours => Can(ApiOperations.GetWorkflowCalendar,null);

		///<summary>A note of the user's own, or any note with Commlog Edit (updateCommNote's rule).</summary>
		public bool CanEditNote(long authorUserNum,long userNumCur) {
			if(!Can(ApiOperations.UpdateCommNote)) {
				return false;
			}
			return authorUserNum==userNumCur || _funcIsAuthorized(EnumPermType.CommlogEdit);
		}
	}

	///<summary>The CRM for one sign-in (11.6): its state, the client, what the user may do, and the practice's time zone. Made by Check on a background
	///thread after sign-in; read on the UI thread afterwards (it does not change, but for State, which only the refresh sets).</summary>
	public sealed class CrmSession {
		public CrmState State { get; private set; }
		public CommClient Client { get; }
		public CrmPermissions Permissions { get; private set; }
		public TimeZoneInfo TimeZone { get; private set; }
		///<summary>The signed-in user.</summary>
		public long UserNum { get; }
		///<summary>Why the CRM is not there (for the log), "" when it is.</summary>
		public string Reason { get; private set; }="";
		///<summary>What the last check ended with, while Unavailable; else null.</summary>
		public Exception? ExceptionLast { get; private set; }

		private CrmSession(CommClient commClient,long userNum) {
			Client=commClient;
			UserNum=userNum;
			Permissions=new CrmPermissions(Array.Empty<string>(),x => false);
			TimeZone=TimeZoneInfo.Local;
		}

		///<summary>Decides 11.1: reads the capabilities through the user's session only when the user has Communication Contacts
		///(so no session is opened otherwise). Never throws an ApiException: a failure is the Unavailable state with its reason. Synchronous: call it on a
		///background thread.</summary>
		public static CrmSession Check(long userNum,Func<EnumPermType,bool> funcIsAuthorized,Func<ApiSession> funcSession,ApiETags apiETags,
			Action<string>? actionLog=null,Func<long>? funcCurrentUserNum=null)
		{
			CrmSession crmSession=new CrmSession(new CommClient(funcSession,apiETags,userNum,funcCurrentUserNum),userNum);
			crmSession.Recheck(funcIsAuthorized,funcSession,actionLog);
			return crmSession;
		}

		///<summary>Whether the API answered the last refresh. While Available or Ended the module stays whatever this says (presence is fixed at
		///sign-in); false shows the not-answering banner and disables writes.</summary>
		public bool IsApiAnswering { get; private set; }=true;

		///<summary>Why a session that timed out is not opened again yet, when the user is locked; "" otherwise.</summary>
		private string _messageLocked="";
		///<summary>Ended early: final for the sign-in (ApiSession.MessageEnded). False while the CRM is not Ended, and for a time-out.</summary>
		public bool IsEndFinal { get; private set; }

		///<summary>The banner's words while Ended: the time-out's (it reconnects) or the early end's (log off and sign in again).</summary>
		public string MessageEnded {
			get {
				return IsEndFinal ? ApiSession.MessageEnded : _messageLocked!="" ? _messageLocked : ApiSession.MessageTimedOut;
			}
		}

		///<summary>Whether the refresh asks again (Recheck) rather than polls: Unavailable, NotServed, and Ended after a time-out (API-RECONNECT).</summary>
		public bool IsRecheckDue {
			get {
				return State==CrmState.Unavailable || State==CrmState.NotServed || (State==CrmState.Ended && !IsEndFinal);
			}
		}

		///<summary>Asks again, at each refresh: an Unavailable or NotServed CRM, and since API-RECONNECT (3.13) an Ended one whose session timed out,
		///through funcSession (ApiConnection.GetSession opens a new session for the sign-in after the user's activity), then the full check: the
		///capabilities, the permissions and the time zone anew. Available, and Ended early, are never changed here (presence is fixed at sign-in,
		///review finding 5). Returns whether the state changed.</summary>
		public bool Recheck(Func<EnumPermType,bool> funcIsAuthorized,Func<ApiSession> funcSession,Action<string>? actionLog=null) {
			if(State==CrmState.Available || (State==CrmState.Ended && IsEndFinal)) {
				return false;
			}
			CrmState crmStateOld=State;
			bool hasPermission=funcIsAuthorized(EnumPermType.CommContacts);
			SystemCapabilities? systemCapabilities=null;
			string reason="";
			Exception? exception=null;
			if(hasPermission) {
				try {
					systemCapabilities=funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value;
				}
				catch(ApiException ex) {
					reason=ex.Message;
					exception=ex;
					if(crmStateOld==CrmState.Ended) {
						//Still ended: timed out with no activity since, or the API not answering the new session (asked again next time); or now
						//final (the API refused the new session, or it ended early). The module stays with its banner either way.
						string messageBefore=MessageEnded;
						IsEndFinal=ApiSession.IsEndedException(ex) && !ApiSession.IsTimedOutException(ex);
						_messageLocked=ex is ApiUserLockedException ? ex.Message : "";
						Reason=MessageEnded;
						return MessageEnded!=messageBefore;
					}
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {//as without an answer: the module says so, and it is asked again
					reason=ex.GetType().Name;
					exception=ex;
					if(crmStateOld==CrmState.Ended) {
						return false;
					}
				}
			}
			ExceptionLast=exception;//only now: until there is an answer the last reason stands
			State=CrmAvailability.Decide(hasPermission,systemCapabilities);
			IsEndFinal=false;
			if(State==CrmState.Available) {
				IsApiAnswering=true;
			}
			if(State==CrmState.Available && systemCapabilities!=null) {
				Permissions=new CrmPermissions(ApiRouting.GetOperationsListed(systemCapabilities),funcIsAuthorized);
				TimeZone=CommFormat.ResolveTimeZone(systemCapabilities.TimeZone,actionLog);
			}
			switch(State) {
				case CrmState.NoPermission:
					reason="the user has no Communication Contacts permission";
					break;
				case CrmState.NotServed:
					reason="the OpenPMS API does not serve the CRM's operations";
					break;
				case CrmState.Available:
					reason="";
					break;
			}
			Reason=reason;
			if(State!=crmStateOld && actionLog!=null && State!=CrmState.Available) {
				actionLog("CRM not shown: "+reason);
			}
			return State!=crmStateOld;
		}

		///<summary>A refresh of an Available CRM answered (true) or not (false). The module stays either way; a session that ended turns the CRM
		///Ended: for the rest of the sign-in when it ended early, until a refresh finds a new session when it timed out (API-RECONNECT). Returns
		///whether what the banner shows changed.</summary>
		public bool ApplyRefresh(bool isAnswering,ApiException? apiException) {
			if(State!=CrmState.Available) {
				return false;
			}
			if(ApiSession.IsEndedException(apiException)) {
				State=CrmState.Ended;
				IsEndFinal=!ApiSession.IsTimedOutException(apiException);
				_messageLocked="";
				Reason=MessageEnded;
				IsApiAnswering=false;
				return true;
			}
			bool isChanged=IsApiAnswering!=isAnswering;
			IsApiAnswering=isAnswering;
			Reason=isAnswering ? "" : (apiException?.Message??"");
			return isChanged;
		}

		///<summary>Whether writes (Save, Sort as, Merge, ...) are allowed now: the CRM available and the API answering.</summary>
		public bool CanWrite {
			get {
				return State==CrmState.Available && IsApiAnswering;
			}
		}

		///<summary>For the windows' galleries and tests: an available CRM with these permissions and time zone, its client on funcSession.</summary>
		public static CrmSession ForTests(CrmPermissions crmPermissions,TimeZoneInfo timeZoneInfo,long userNum,Func<ApiSession> funcSession) {
			CrmSession crmSession=new CrmSession(new CommClient(funcSession,new ApiETags()),userNum);
			crmSession.State=CrmState.Available;
			crmSession.Permissions=crmPermissions;
			crmSession.TimeZone=timeZoneInfo;
			return crmSession;
		}
	}

	///<summary>The CRM's refresh settings (11.5): the seconds between refreshes and the minutes of inactivity after which they stop, kept in the
	///program's settings table (forksetting, keys CrmRefreshSeconds and CrmPollActiveMinutes; package FORKSET, docs/specs/fork-settings-table.md). A
	///missing row or a value that is not a number reads as the default; a stored value is kept within the bounds. Saved by Setup > CRM (Setup).</summary>
	public static class CrmRefreshSetting {
		public const string KEY_REFRESH_SECONDS="CrmRefreshSeconds";
		public const string KEY_ACTIVE_MINUTES="CrmPollActiveMinutes";
		///<summary>The security-log text before the changed values ("CRM settings: CrmRefreshSeconds 60 to 90").</summary>
		public const string LOG_PREFIX="CRM settings";
		///<summary>The preference row the interval was kept in before FORKSET; step 2026112911 moves it to KEY_REFRESH_SECONDS. Nothing reads it.</summary>
		public const string PrefName="ForkCrmRefreshSeconds";
		public const int DefaultSeconds=60;
		public const int MinSeconds=15;
		public const int MaxSeconds=3600;

		///<summary>The interval of a stored value (null: no row).</summary>
		public static int Parse(string? value) {
			if(!int.TryParse((value??"").Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out int seconds)) {
				return DefaultSeconds;
			}
			return Math.Max(MinSeconds,Math.Min(MaxSeconds,seconds));
		}

		///<summary>The problem with seconds as typed, or "" when it can be saved.</summary>
		public static string GetProblem(int seconds) {
			if(seconds<MinSeconds || seconds>MaxSeconds) {
				return "The refresh interval is "+MinSeconds+" to "+MaxSeconds+" seconds.";
			}
			return "";
		}

		///<summary>Both settings from the database, in one query. Throws what the database throws (CrmHost keeps its last values then).</summary>
		public static CrmRefreshValues Read() {
			return FromValues(ForkSettings.GetValues(new[] { KEY_REFRESH_SECONDS,KEY_ACTIVE_MINUTES }));
		}

		///<summary>Both settings from the stored values by key (a key without a row reads as its default).</summary>
		public static CrmRefreshValues FromValues(IReadOnlyDictionary<string,string> dictValues) {
			dictValues.TryGetValue(KEY_REFRESH_SECONDS,out string? seconds);
			dictValues.TryGetValue(KEY_ACTIVE_MINUTES,out string? activeMinutes);
			return new CrmRefreshValues(Parse(seconds),ParseActiveMinutes(activeMinutes));
		}

		public static int Get() {
			return Read().Seconds;
		}

		///<summary>The second setting (11.5, review finding 1): a poll is sent only when the user was active within this many minutes, so an idle
		///workstation does not keep its session alive past the practice's log-off-after-inactivity. This constant is the preference row it was kept in
		///before FORKSET; step 2026112911 moves it to KEY_ACTIVE_MINUTES. Nothing reads it.</summary>
		public const string PrefNameActiveMinutes="ForkCrmPollActiveMinutes";
		public const int DefaultActiveMinutes=10;
		public const int MinActiveMinutes=1;
		public const int MaxActiveMinutes=120;

		public static int ParseActiveMinutes(string? value) {
			if(!int.TryParse((value??"").Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out int minutes)) {
				return DefaultActiveMinutes;
			}
			return Math.Max(MinActiveMinutes,Math.Min(MaxActiveMinutes,minutes));
		}

		public static int GetActiveMinutes() {
			return Read().ActiveMinutes;
		}

		///<summary>Whether a poll may be sent now: the user's last activity (Security.DateTimeLastActivity in the program) within activeMinutes.</summary>
		public static bool IsUserActive(DateTime dateTimeLastActivity,DateTime now,int activeMinutes) {
			return now-dateTimeLastActivity<=TimeSpan.FromMinutes(activeMinutes);
		}

		public static string GetActiveMinutesProblem(int minutes) {
			if(minutes<MinActiveMinutes || minutes>MaxActiveMinutes) {
				return "Polling while active is "+MinActiveMinutes+" to "+MaxActiveMinutes+" minutes.";
			}
			return "";
		}

		///<summary>Saves both settings through ForkSettings.Save: Setup permission, one security-log entry naming what changed, nothing to signal
		///(each workstation reads them at its next refresh). Returns whether either changed. Throws ArgumentOutOfRangeException outside the bounds and
		///ApplicationException without Setup.</summary>
		public static bool SaveBoth(int seconds,int activeMinutes) {
			string problem=GetProblem(seconds);
			if(problem=="") {
				problem=GetActiveMinutesProblem(activeMinutes);
			}
			if(problem!="") {
				throw new ArgumentOutOfRangeException(nameof(seconds),problem);
			}
			List<ForkSetting> listSettings=new List<ForkSetting> {
				new ForkSetting { SettingKey=KEY_REFRESH_SECONDS,SettingValue=seconds.ToString(CultureInfo.InvariantCulture) },
				new ForkSetting { SettingKey=KEY_ACTIVE_MINUTES,SettingValue=activeMinutes.ToString(CultureInfo.InvariantCulture) },
			};
			return ForkSettings.Save(listSettings,EnumPermType.Setup,LOG_PREFIX).Count>0;
		}

		///<summary>Saves the interval as SaveBoth does. Returns whether it changed. Throws ArgumentOutOfRangeException outside the bounds.</summary>
		public static bool Save(int seconds) {
			string problem=GetProblem(seconds);
			if(problem!="") {
				throw new ArgumentOutOfRangeException(nameof(seconds),problem);
			}
			List<ForkSetting> listSettings=new List<ForkSetting> {
				new ForkSetting { SettingKey=KEY_REFRESH_SECONDS,SettingValue=seconds.ToString(CultureInfo.InvariantCulture) },
			};
			return ForkSettings.Save(listSettings,EnumPermType.Setup,LOG_PREFIX).Count>0;
		}
	}

	///<summary>The CRM's two refresh settings as read (CrmRefreshSetting.Read), each within its bounds. Immutable.</summary>
	public sealed class CrmRefreshValues {
		///<summary>The defaults, used until the first read.</summary>
		public static readonly CrmRefreshValues Default=new CrmRefreshValues(CrmRefreshSetting.DefaultSeconds,CrmRefreshSetting.DefaultActiveMinutes);
		public int Seconds { get; }
		public int ActiveMinutes { get; }

		public CrmRefreshValues(int seconds,int activeMinutes) {
			Seconds=seconds;
			ActiveMinutes=activeMinutes;
		}
	}

	///<summary>What a refresh's answer changes (11.5): the badge, a reload of the inbox tab, and whether a failure is logged (once until a success).</summary>
	public sealed class CrmRefreshState {
		private bool _isFailing;

		///<summary>The last count read, or null before the first.</summary>
		public int? CountContacts { get; private set; }
		public long? NewestItemNum { get; private set; }
		///<summary>When the count was last read (the workstation's clock), for the badge's tool tip.</summary>
		public DateTimeOffset? DateTimeRead { get; private set; }

		///<summary>Keeps a count; returns whether it differs from the last one (the count of contacts or the newest item), so the badge is redrawn and an
		///Inbox tab on screen reads its first page again.</summary>
		public bool Apply(CountCommInboxResponse countCommInboxResponse,DateTimeOffset dateTimeRead) {
			bool isChanged=CountContacts!=countCommInboxResponse.Contacts || NewestItemNum!=countCommInboxResponse.NewestItemNum;
			CountContacts=countCommInboxResponse.Contacts;
			NewestItemNum=countCommInboxResponse.NewestItemNum;
			DateTimeRead=dateTimeRead;
			_isFailing=false;
			return isChanged;
		}

		///<summary>A refresh failed; returns true for the first failure after a success, which is logged (the rest are not).</summary>
		public bool Fail() {
			bool isFirst=!_isFailing;
			_isFailing=true;
			return isFirst;
		}

		///<summary>The badge: the number of contacts, nothing at 0 or before the first count.</summary>
		public string GetBadgeText() {
			if(CountContacts==null || CountContacts<=0) {
				return "";
			}
			return CountContacts>99 ? "99+" : CountContacts.Value.ToString(CultureInfo.CurrentCulture);
		}
	}
}
