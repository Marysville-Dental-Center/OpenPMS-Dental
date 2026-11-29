// CRM-1: whether the CRM is there for the signed-in user, what the server serves of it, what the user may do, and the refresh setting and state
// (docs/specs/crm.md, sections 11.1, 11.5 and 11.6). No window and no static state: the main window owns one CrmSession per sign-in.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>The CRM's state for a sign-in (11.1).</summary>
	public enum CrmState {
		///<summary>No OpenPMS API address on this computer: nothing is sent.</summary>
		Off,
		///<summary>The user has no Communication Contacts: no session is opened.</summary>
		NoPermission,
		///<summary>The server does not serve CRM-1's core operations (or another major version of the specification): final until the next sign-in.
		///</summary>
		NotServed,
		///<summary>The API could not be asked (down, the session refused) before the module first appeared: asked again at every refresh.</summary>
		Unavailable,
		Available,
		///<summary>Once Available, the session ended (ApiSession.MessageEnded): the module stays with a banner, writes are disabled and polling stops,
		///because the program never opens another session for the same sign-in (review finding 5).</summary>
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
		public static CrmState Decide(bool hasAddress,bool hasPermission,SystemCapabilities? systemCapabilities) {
			if(!hasAddress) {
				return CrmState.Off;
			}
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
			&& Can(ApiOperations.CreateCommContactPatient,EnumPermType.PatientCreate);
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
		///<summary>Setup > CRM: the program's own setting (Setup).</summary>
		public bool CanEditSettings => _funcIsAuthorized(EnumPermType.Setup);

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

		private CrmSession(CommClient commClient,long userNum) {
			Client=commClient;
			UserNum=userNum;
			Permissions=new CrmPermissions(Array.Empty<string>(),x => false);
			TimeZone=TimeZoneInfo.Local;
		}

		///<summary>Decides 11.1: reads the capabilities through the user's session only when there is an address and the user has Communication Contacts
		///(so no session is opened otherwise). Never throws an ApiException: a failure is the Unavailable state with its reason. Synchronous: call it on a
		///background thread.</summary>
		public static CrmSession Check(bool hasAddress,long userNum,Func<EnumPermType,bool> funcIsAuthorized,Func<ApiSession> funcSession,ApiETags apiETags,
			Action<string>? actionLog=null,Func<long>? funcCurrentUserNum=null)
		{
			CrmSession crmSession=new CrmSession(new CommClient(funcSession,apiETags,userNum,funcCurrentUserNum),userNum);
			crmSession.Recheck(hasAddress,funcIsAuthorized,funcSession,actionLog);
			return crmSession;
		}

		///<summary>Whether the API answered the last refresh. While Available or Ended the module stays whatever this says (presence is fixed at
		///sign-in); false shows the not-answering banner and disables writes.</summary>
		public bool IsApiAnswering { get; private set; }=true;

		///<summary>Asks again: only an Unavailable CRM, at each refresh, before the module first appeared. Once Available or Ended nothing here changes
		///the state (presence is fixed at sign-in, review finding 5). Returns whether the state changed.</summary>
		public bool Recheck(bool hasAddress,Func<EnumPermType,bool> funcIsAuthorized,Func<ApiSession> funcSession,Action<string>? actionLog=null) {
			if(State==CrmState.Available || State==CrmState.Ended) {
				return false;
			}
			CrmState crmStateOld=State;
			bool hasPermission=hasAddress && funcIsAuthorized(EnumPermType.CommContacts);
			SystemCapabilities? systemCapabilities=null;
			string reason="";
			if(hasAddress && hasPermission) {
				try {
					systemCapabilities=funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value;
				}
				catch(ApiException ex) {
					reason=ex.Message;
				}
			}
			State=CrmAvailability.Decide(hasAddress,hasPermission,systemCapabilities);
			if(State==CrmState.Available && systemCapabilities!=null) {
				Permissions=new CrmPermissions(ApiRouting.GetOperationsListed(systemCapabilities),funcIsAuthorized);
				TimeZone=CommFormat.ResolveTimeZone(systemCapabilities.TimeZone,actionLog);
			}
			switch(State) {
				case CrmState.Off:
					reason="no OpenPMS API address on this computer";
					break;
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
		///Ended for the rest of the sign-in. Returns whether what the banner shows changed.</summary>
		public bool ApplyRefresh(bool isAnswering,ApiException? apiException) {
			if(State!=CrmState.Available) {
				return false;
			}
			if(apiException!=null && apiException.Message==ApiSession.MessageEnded) {
				State=CrmState.Ended;
				Reason=ApiSession.MessageEnded;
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

	///<summary>The refresh interval (11.5): a fork-owned preference row, ForkCrmRefreshSeconds, seconds between refreshes; DefaultSeconds when the row is
	///missing or not a number, kept within MinSeconds and MaxSeconds.</summary>
	public static class CrmRefreshSetting {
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

		public static int Get() {
			return Parse(PrefC.GetRawOrDefault(PrefName,null));
		}

		///<summary>The second setting (11.5, review finding 1): a poll is sent only when the user was active within this many minutes, so an idle
		///workstation does not keep its session alive past the practice's log-off-after-inactivity.</summary>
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
			return ParseActiveMinutes(PrefC.GetRawOrDefault(PrefNameActiveMinutes,null));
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

		///<summary>Saves both settings and signals the preferences once. Returns whether either changed. Throws ArgumentOutOfRangeException.</summary>
		public static bool SaveBoth(int seconds,int activeMinutes) {
			string problem=GetProblem(seconds);
			if(problem=="") {
				problem=GetActiveMinutesProblem(activeMinutes);
			}
			if(problem!="") {
				throw new ArgumentOutOfRangeException(nameof(seconds),problem);
			}
			bool isChanged=PrefC.UpsertRaw(PrefName,seconds.ToString(CultureInfo.InvariantCulture));
			isChanged|=PrefC.UpsertRaw(PrefNameActiveMinutes,activeMinutes.ToString(CultureInfo.InvariantCulture));
			if(isChanged) {
				Signalods.SetInvalid(InvalidType.Prefs);
			}
			return isChanged;
		}

		///<summary>Saves the interval and signals the preferences so other workstations reload them. Returns whether it changed. Throws
		///ArgumentOutOfRangeException outside the bounds.</summary>
		public static bool Save(int seconds) {
			string problem=GetProblem(seconds);
			if(problem!="") {
				throw new ArgumentOutOfRangeException(nameof(seconds),problem);
			}
			bool isChanged=PrefC.UpsertRaw(PrefName,seconds.ToString(CultureInfo.InvariantCulture));
			if(isChanged) {
				Signalods.SetInvalid(InvalidType.Prefs);
			}
			return isChanged;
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
