// The signed-in user's session with the OpenPMS API: open, refresh, sign out; and the ETags an adapter keeps. Package API-0
// (docs/specs/openpms-api-mode.md, sections 3.3, 3.5 and 3.11). API-RECONNECT (3.13): how a session ended, timed out or ended early.
// API-SESSION-END (3.14): the API's word on how it ended, the use the API counts, and Openpms-Background on a background call's refresh.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Api {
	///<summary>How the program signed the user in, for the API's audit log (createAuthSession's AuthMethod).</summary>
	public enum ApiAuthMethod {
		///<summary>The program's own sign-in (its password check).</summary>
		Password,
		///<summary>The Windows sign-in (DomainLoginEnabled).</summary>
		OperatingSystem,
		///<summary>A domain account's user name and password, typed in Change User of a signature box.</summary>
		Directory,
		///<summary>A badge alone, read in the log-on window.</summary>
		Badge,
	}

	///<summary>API-RECONNECT (3.13): how a session ended, as the program decided when it found the end.</summary>
	public enum ApiSessionEnd {
		///<summary>Open (or never decided).</summary>
		None,
		///<summary>Certainly past its ExpiresAt (the 12 hours): the program may open a new one for the same sign-in on the user's activity.</summary>
		Expired,
		///<summary>Certainly idle past its IdleTimeout: no request of any kind could have reached the API for that long. Reopened as Expired is.</summary>
		Idle,
		///<summary>Ended by the API before its time (revoked, signed out elsewhere, a reused refresh token, the client revoked, the user locked or
		///hidden), signed out by the program, or not certainly timed out: final for the sign-in.</summary>
		Early,
	}

	///<summary>One staff session for one user (3.5): POST /auth/sessions with Method Client and the user's UserNum, over mutual TLS, so no password is
	///ever sent (the request type has no field for one). The tokens are held in memory only, never logged; the access token is refreshed a minute before
	///it expires (the refresh token is rotated), and once more after a 401; SignOut ends the session. Thread-safe: one lock around the tokens, one
	///around the session's use (API-RECONNECT: its last use and the requests in flight, every request counted, 3.13).</summary>
	public sealed class ApiSession {
		///<summary>How long before the access token's expiry it is refreshed.</summary>
		public static readonly TimeSpan RefreshMargin=TimeSpan.FromMinutes(1);
		///<summary>The time limit of the sign-out at log off and exit, shorter than a call's: the program does not wait long for an API that is down.</summary>
		public static readonly TimeSpan SignOutTimeout=TimeSpan.FromSeconds(3);
		///<summary>The message when the session ended early and the program may not open another for the same sign-in (3.5, 3.13).</summary>
		public const string MessageEnded="The OpenPMS API session has ended. Log off and sign in again.";
		///<summary>API-RECONNECT (3.13): the message when the session timed out (its 12 hours, or idle); the program opens a new one for the same
		///sign-in at the user's next activity.</summary>
		public const string MessageTimedOut="The connection to the OpenPMS API timed out; it reconnects when you use the program.";
		///<summary>The code of the ApiException for a session that timed out (the program's own; the API's code is kept for an early end).</summary>
		public const string CodeTimedOut="session_timed_out";
		private static readonly Regex _regexDuration=new Regex(@"^(\d{1,5}):([0-5]\d):([0-5]\d)$",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
		private readonly ApiTransport _apiTransport;
		private readonly TimeProvider _timeProvider;
		private readonly object _lock=new object();
		private string _accessToken="";
		private string _refreshToken="";
		private DateTimeOffset _dateTimeAccessExpires;
		///<summary>3.13: the session's ExpiresAt on this computer's clock (the latest it can be), null before the first answer.</summary>
		private DateTimeOffset? _dateTimeSessionExpires;
		private TimeSpan? _timeSpanIdle;
		private ApiSessionEnd _apiSessionEnd=ApiSessionEnd.None;
		private DateTimeOffset _dateTimeEnded;
		///<summary>3.13: the lock of the session's use; taken inside _lock, never the other way round.</summary>
		private readonly object _lockUse=new object();
		///<summary>When the last request that may have reached the API finished (any kind; a 401 answer is not a use).</summary>
		private DateTimeOffset _dateTimeLastUse;
		///<summary>3.14: the last use the API counts as activity: a request without Openpms-Background when it finished (a 401 is none), the event
		///stream when its open was answered (not a background open), a refresh not marked background.</summary>
		private DateTimeOffset _dateTimeLastUseCounted;
		///<summary>The requests in flight (the event stream's open connections too), each with the time it was sent.</summary>
		private readonly Dictionary<object,DateTimeOffset> _dictInFlight=new Dictionary<object,DateTimeOffset>(ReferenceEqualityComparer.Instance);

		public long UserNum { get; }
		public long SessionNum { get; private set; }
		///<summary>API-ROWS: this session's row saves whose answer never came, with the keys that repeat them.</summary>
		public Rows.ApiKeptSaves KeptSaves { get; private set; }

		private ApiSession(ApiTransport apiTransport,TimeProvider timeProvider,long userNum) {
			_apiTransport=apiTransport;
			_timeProvider=timeProvider;
			KeptSaves=new Rows.ApiKeptSaves(timeProvider);
			UserNum=userNum;
		}

		///<summary>MA-ROUTE-SECURITY: this session takes the place of another one of the same sign-in: a save that got no answer there is still repeated with its key.</summary>
		internal void TakeKeptSaves(ApiSession apiSession) {
			KeptSaves=apiSession.KeptSaves;
		}

		public ApiTransport Transport {
			get {
				return _apiTransport;
			}
		}

		public bool IsOpen {
			get {
				lock(_lock) {
					return _accessToken!="";
				}
			}
		}

		///<summary>3.13: how the session ended (None while it is open).</summary>
		public ApiSessionEnd EndReason {
			get {
				lock(_lock) {
					return _apiSessionEnd;
				}
			}
		}

		///<summary>3.13: when the session ended on this computer's clock: its expiry, its last use plus the idle time-out, or when the end was found
		///(Early). Meaningless while it is open.</summary>
		public DateTimeOffset DateTimeEnded {
			get {
				lock(_lock) {
					return _dateTimeEnded;
				}
			}
		}

		///<summary>3.13: the session's idle time-out (IdleTimeout), null when the API set none.</summary>
		public TimeSpan? IdleTimeout {
			get {
				lock(_lock) {
					return _timeSpanIdle;
				}
			}
		}

		///<summary>3.13: whether the session ended by its own time (Expired or Idle), so the program may open another for the same sign-in.</summary>
		public bool IsTimedOut {
			get {
				ApiSessionEnd apiSessionEnd=EndReason;
				return apiSessionEnd==ApiSessionEnd.Expired || apiSessionEnd==ApiSessionEnd.Idle;
			}
		}

		///<summary>3.13: whether the exception says the session ended, early (MessageEnded) or timed out (MessageTimedOut).</summary>
		public static bool IsEndedException(ApiException? apiException) {
			return apiException!=null && (apiException.Message==MessageEnded || apiException.Message==MessageTimedOut);
		}

		///<summary>3.13: whether the exception says the session timed out and the program reconnects at the user's next activity.</summary>
		public static bool IsTimedOutException(ApiException? apiException) {
			return apiException!=null && apiException.Message==MessageTimedOut;
		}

		///<summary>3.13: the exception for this session's end (operationId: the call that found it).</summary>
		public ApiException MakeEndedException(string operationId) {
			return IsTimedOut
				? new ApiException(operationId,401,CodeTimedOut,"",MessageTimedOut)
				: new ApiException(operationId,401,"session_ended","",MessageEnded);
		}

		///<summary>Opens a session for the user the program signed in. sessionName is the computer's name as computerpref has it. logComputerName: as the program's Audit Trail
		///names the computer, two names on a remote desktop (Security.GetComplexComputerName); sessionName without it. What is done in the session is logged as the program
		///logs it itself (LogSource None), with the dates and amounts of this computer's culture (ApiLogFormats), en-US too: its short date is the program's own. An API
		///from before these ignores them. Throws ApiException.</summary>
		public static ApiSession Open(ApiTransport apiTransport,TimeProvider timeProvider,long userNum,ApiAuthMethod apiAuthMethod,string sessionName,
			long? clinicNum=null,string? logComputerName=null)
		{
			if(userNum<=0) {
				throw new ArgumentOutOfRangeException(nameof(userNum),"A session is for a signed-in user.");
			}
			ApiSession apiSession=new ApiSession(apiTransport,timeProvider,userNum);
			CreateAuthSessionRequest createAuthSessionRequest=new CreateAuthSessionRequest {
				Method="Client",
				UserNum=userNum,
				AuthMethod=apiAuthMethod.ToString(),
				ClinicNum=clinicNum,
				SessionName=TrimTo(sessionName,100),
				LogSource=LogSources.None.ToString(),
				LogComputerName=string.IsNullOrEmpty(logComputerName) ? null : TrimTo(logComputerName,255),
				LogCulture=ApiLogFormats.GetName(CultureInfo.CurrentCulture),
				LogFormat=ApiLogFormats.Make(CultureInfo.CurrentCulture),
			};
			ApiCall apiCall=new ApiCall(ApiOperations.CreateAuthSession) { Body=createAuthSessionRequest };
			ApiResponse<AuthSessionIssued> apiResponse=apiTransport.Send<AuthSessionIssued>(apiCall);
			apiSession.Keep(apiResponse);
			return apiSession;
		}

		///<summary>The access token, refreshed first when it expires within RefreshMargin. Throws ApiException when the session cannot be refreshed
		///(ended, expired, the API down), and InvalidOperationException after SignOut. isBackground (3.14): the call that needs it is the program's
		///own (Openpms-Background), and so is the refresh.</summary>
		public string GetAccessToken(bool isBackground=false) {
			lock(_lock) {
				if(_accessToken=="") {
					throw MakeEndedExceptionLocked(ApiOperations.RefreshAuthSession.OperationId);
				}
				DateTimeOffset dateTimeNow=_timeProvider.GetUtcNow();
				if(dateTimeNow>=_dateTimeAccessExpires-RefreshMargin) {
					if(_refreshToken=="" && dateTimeNow<_dateTimeAccessExpires) {
						return _accessToken;//3.13: no refresh token left (the API's last before ExpiresAt): the access token is used until it expires
					}
					RefreshLocked(isBackground);
				}
				return _accessToken;
			}
		}

		///<summary>Refreshes the tokens now. Throws ApiException. isBackground: as GetAccessToken's.</summary>
		public void Refresh(bool isBackground=false) {
			lock(_lock) {
				if(_accessToken=="") {
					throw MakeEndedExceptionLocked(ApiOperations.RefreshAuthSession.OperationId);
				}
				RefreshLocked(isBackground);
			}
		}

		private ApiException MakeEndedExceptionLocked(string operationId) {
			bool isTimedOut=_apiSessionEnd==ApiSessionEnd.Expired || _apiSessionEnd==ApiSessionEnd.Idle;
			return isTimedOut
				? new ApiException(operationId,401,CodeTimedOut,"",MessageTimedOut)
				: new ApiException(operationId,401,"session_ended","",MessageEnded);
		}

		private void RefreshLocked(bool isBackground) {
			string operationId=ApiOperations.RefreshAuthSession.OperationId;
			//3.13: certainly past the session's 12 hours: nothing to refresh, nothing sent.
			if(_dateTimeSessionExpires!=null && _timeProvider.GetUtcNow()>=_dateTimeSessionExpires.Value) {
				EndLocked();
				throw MakeEndedExceptionLocked(operationId);
			}
			if(_refreshToken=="") {
				EndLocked();
				throw MakeEndedExceptionLocked(operationId);
			}
			//The key is kept for the transport's retry: a refresh lost on the wire is replayed by the server, not counted as a reuse.
			//3.14: a refresh for the program's own call is marked so, and the API does not count it as activity.
			ApiCall apiCall=new ApiCall(ApiOperations.RefreshAuthSession) { Body=new RefreshAuthSessionRequest { RefreshToken=_refreshToken },
				IsBackground=isBackground };
			ApiResponse<AuthSessionIssued> apiResponse;
			try {
				apiResponse=Use(() => _apiTransport.Send<AuthSessionIssued>(apiCall),isCounted:!isBackground);
			}
			catch(ApiException ex) when(ex.Status==401) {
				//The session ended: its tokens are gone. How is decided now, once: as the API says it (3.14), else timed out only when certain (3.13).
				EndLocked(ex.Code,ex.EndedReason);
				bool isTimedOut=_apiSessionEnd==ApiSessionEnd.Expired || _apiSessionEnd==ApiSessionEnd.Idle;
				ApiException apiException=new ApiException(ex.OperationId,401,isTimedOut ? CodeTimedOut : ex.Code,ex.RequestId,
					isTimedOut ? MessageTimedOut : MessageEnded,null,ex);
				apiException.EndedReason=ex.EndedReason;
				throw apiException;
			}
			Keep(apiResponse,isCounted:!isBackground);
		}

		///<summary>Forgets the tokens and decides how the session ended: as the refused refresh's code and endedReason say (3.14, DecideEndTold), or
		///else (3.13) from the time now, its expiry, its idle time-out, its last use and the requests still in flight. Under _lock.</summary>
		private void EndLocked(string code="",string endedReason="") {
			_accessToken="";
			_refreshToken="";
			DateTimeOffset dateTimeLastUse;
			DateTimeOffset dateTimeLastUseCounted;
			DateTimeOffset? dateTimeInFlightFirst;
			lock(_lockUse) {
				dateTimeLastUse=_dateTimeLastUse;
				dateTimeLastUseCounted=_dateTimeLastUseCounted;
				dateTimeInFlightFirst=_dictInFlight.Count==0 ? (DateTimeOffset?)null : _dictInFlight.Values.Min();
			}
			DateTimeOffset dateTimeNow=_timeProvider.GetUtcNow();
			ApiSessionEnd? apiSessionEndTold=DecideEndTold(code,endedReason);
			if(apiSessionEndTold==null) {
				_apiSessionEnd=DecideEnd(dateTimeNow,_dateTimeSessionExpires,_timeSpanIdle,dateTimeLastUse,dateTimeInFlightFirst,out _dateTimeEnded);
				return;
			}
			_apiSessionEnd=apiSessionEndTold.Value;
			_dateTimeEnded=GetDateTimeEndedTold(apiSessionEndTold.Value,dateTimeNow,_dateTimeSessionExpires,_timeSpanIdle,dateTimeLastUseCounted);
		}

		///<summary>3.14, a pure function: how a session ended as a refused refresh says it, or null when the answer does not say (an API service
		///from before the refusal said why: the program decides by its own clock, DecideEnd). session_ended with Idle or Expired is that time-out;
		///with any other reason, known or not, Early; token_bound_to_another_client is Early; any other code, or session_ended without a reason,
		///null.</summary>
		public static ApiSessionEnd? DecideEndTold(string? code,string? endedReason) {
			if(code=="token_bound_to_another_client") {
				return ApiSessionEnd.Early;
			}
			if(code!="session_ended" || string.IsNullOrEmpty(endedReason)) {
				return null;
			}
			switch(endedReason) {
				case "Idle":
					return ApiSessionEnd.Idle;
				case "Expired":
					return ApiSessionEnd.Expired;
				default:
					return ApiSessionEnd.Early;
			}
		}

		///<summary>3.14, a pure function: when a session the API said ended ended, on this computer's clock, for MayReopen (the user's input must come
		///after it): Idle at the last counted use plus the idle time-out, Expired at the expiry as counted (3.13); never later than now, and now when
		///the time-out or the expiry is not known, or for Early. A later moment only waits for a later input.</summary>
		public static DateTimeOffset GetDateTimeEndedTold(ApiSessionEnd apiSessionEnd,DateTimeOffset dateTimeNow,DateTimeOffset? dateTimeExpires,
			TimeSpan? timeSpanIdle,DateTimeOffset dateTimeLastUseCounted)
		{
			DateTimeOffset? dateTimeEnded=null;
			if(apiSessionEnd==ApiSessionEnd.Idle && timeSpanIdle!=null && timeSpanIdle.Value>TimeSpan.Zero) {
				dateTimeEnded=dateTimeLastUseCounted+timeSpanIdle.Value;
			}
			else if(apiSessionEnd==ApiSessionEnd.Expired && dateTimeExpires!=null) {
				dateTimeEnded=dateTimeExpires.Value;
			}
			if(dateTimeEnded==null || dateTimeEnded.Value>dateTimeNow) {
				return dateTimeNow;
			}
			return dateTimeEnded.Value;
		}

		///<summary>3.13, a pure function: how a session found ended at dateTimeNow ended. Expired when now is at or after its expiry (counted as the
		///latest it can be); Idle when an idle time-out is set, now is at least that long after the last use, and no request still in flight was sent
		///before the last use plus the time-out (it may have kept the session alive); Early otherwise: a time-out only when certain.
		///dateTimeEnded: when it ended (the expiry, the last use plus the time-out, or now).</summary>
		public static ApiSessionEnd DecideEnd(DateTimeOffset dateTimeNow,DateTimeOffset? dateTimeExpires,TimeSpan? timeSpanIdle,DateTimeOffset dateTimeLastUse,
			DateTimeOffset? dateTimeInFlightFirst,out DateTimeOffset dateTimeEnded)
		{
			if(dateTimeExpires!=null && dateTimeNow>=dateTimeExpires.Value) {
				dateTimeEnded=dateTimeExpires.Value;
				return ApiSessionEnd.Expired;
			}
			if(timeSpanIdle!=null && timeSpanIdle.Value>TimeSpan.Zero && dateTimeNow-dateTimeLastUse>=timeSpanIdle.Value
				&& (dateTimeInFlightFirst==null || dateTimeInFlightFirst.Value>=dateTimeLastUse+timeSpanIdle.Value))
			{
				dateTimeEnded=dateTimeLastUse+timeSpanIdle.Value;
				return ApiSessionEnd.Idle;
			}
			dateTimeEnded=dateTimeNow;
			return ApiSessionEnd.Early;
		}

		///<summary>A duration as the specification writes it (duration-hms, "00:20:00", "100:00:00"); null when empty or not one.</summary>
		public static TimeSpan? ParseDuration(string? text) {
			if(string.IsNullOrWhiteSpace(text)) {
				return null;
			}
			Match match=_regexDuration.Match(text!.Trim());
			if(!match.Success) {
				return null;
			}
			return new TimeSpan(int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture),int.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture),
				int.Parse(match.Groups[3].Value,CultureInfo.InvariantCulture));
		}

		///<summary>Keeps the tokens. The access token's expiry is counted on this computer's clock: the lifetime the answer gives (its expiry minus its
		///Date, or minus the time it arrived when it has no Date) from when it arrived, so a clock that differs from the server's does not matter. The
		///session's ExpiresAt the same way (3.13), its IdleTimeout, and the answer as the session's last use (and as the counted use, isCounted: not a
		///background refresh, 3.14).</summary>
		private void Keep(ApiResponse<AuthSessionIssued> apiResponse,bool isCounted=true) {
			AuthSessionIssued authSessionIssued=apiResponse.Value!;
			DateTimeOffset dateTimeServer=apiResponse.Date??apiResponse.ReceivedAt;
			TimeSpan timeSpanLifetime=authSessionIssued.AccessTokenExpiresAt-dateTimeServer;
			if(timeSpanLifetime<TimeSpan.Zero) {
				timeSpanLifetime=TimeSpan.Zero;
			}
			TimeSpan timeSpanSession=authSessionIssued.ExpiresAt-dateTimeServer;
			if(timeSpanSession<TimeSpan.Zero) {
				timeSpanSession=TimeSpan.Zero;
			}
			lock(_lock) {
				_accessToken=authSessionIssued.AccessToken;
				//A refresh answer without a new refresh token keeps none: the old one stopped working when it was used.
				_refreshToken=authSessionIssued.RefreshToken??"";
				_dateTimeAccessExpires=apiResponse.ReceivedAt+timeSpanLifetime;
				//The Date header has whole seconds: the expiry is counted from when the answer arrived, the latest it can be on this computer's clock.
				_dateTimeSessionExpires=authSessionIssued.ExpiresAt==default ? (DateTimeOffset?)null : apiResponse.ReceivedAt+timeSpanSession;
				_timeSpanIdle=ParseDuration(authSessionIssued.IdleTimeout);
				SessionNum=authSessionIssued.SessionNum;
				_apiSessionEnd=ApiSessionEnd.None;
			}
			NoteUse(apiResponse.ReceivedAt,isCounted);
		}

		private void NoteUse(DateTimeOffset dateTimeUse,bool isCounted) {
			lock(_lockUse) {
				if(dateTimeUse>_dateTimeLastUse) {
					_dateTimeLastUse=dateTimeUse;
				}
				if(isCounted && dateTimeUse>_dateTimeLastUseCounted) {
					_dateTimeLastUseCounted=dateTimeUse;
				}
			}
		}

		///<summary>3.13: a request sent with this session: in flight until it finishes, then the session's last use, whatever its outcome but a 401
		///(which the API refused, so did not count). isCounted (3.14): the API counts it as activity (no Openpms-Background), so it is the counted use
		///too.</summary>
		private T Use<T>(Func<T> funcSend,bool isCounted) {
			object key=BeginUse();
			bool isUse=true;
			try {
				return funcSend();
			}
			catch(ApiException ex) when(ex.Status==401) {
				isUse=false;
				throw;
			}
			finally {
				EndUse(key,isUse,isUse && isCounted);
			}
		}

		private object BeginUse() {
			object key=new object();
			lock(_lockUse) {
				_dictInFlight[key]=_timeProvider.GetUtcNow();
			}
			return key;
		}

		private void EndUse(object key,bool isUse,bool isCounted) {
			DateTimeOffset dateTimeNow=_timeProvider.GetUtcNow();
			lock(_lockUse) {
				_dictInFlight.Remove(key);
				if(isUse && dateTimeNow>_dateTimeLastUse) {
					_dateTimeLastUse=dateTimeNow;
				}
				if(isCounted && dateTimeNow>_dateTimeLastUseCounted) {
					_dateTimeLastUseCounted=dateTimeNow;
				}
			}
		}

		///<summary>Sends a call with this session's token. A 401 refreshes the tokens once and sends the call again (with the same Idempotency-Key: the
		///refused call did nothing). Throws ApiException.</summary>
		public ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			apiCall.AccessToken=GetAccessToken(apiCall.IsBackground);
			if(apiCall.Operation.TakesIdempotencyKey && string.IsNullOrEmpty(apiCall.IdempotencyKey)) {
				apiCall.IdempotencyKey=Guid.NewGuid().ToString("N");
			}
			try {
				return Use(() => _apiTransport.Send<T>(apiCall),!apiCall.IsBackground);
			}
			catch(ApiException ex) when(ex.Status==401) {
				return SendAgain(apiCall,ex,() => _apiTransport.Send<T>(apiCall));
			}
		}

		///<summary>Once more after a 401, with a refreshed session. A failure of it keeps that a try before the 401 got no answer (LEGACY-SEND).</summary>
		private T SendAgain<T>(ApiCall apiCall,ApiException apiExceptionEnded,Func<T> funcSend) {
			try {
				Refresh(apiCall.IsBackground);
				apiCall.AccessToken=GetAccessToken(apiCall.IsBackground);
				return Use(funcSend,!apiCall.IsBackground);
			}
			catch(ApiException ex) when(apiExceptionEnded.IsEarlierTryLost) {
				ex.IsEarlierTryLost=true;
				throw;
			}
		}

		///<summary>CRM-2: as Send, with a file part (ApiTransport.SendMultipart); the same Idempotency-Key on the call sent again after a 401.</summary>
		public ApiResponse<T> SendMultipart<T>(ApiCall apiCall,IReadOnlyCollection<string> mediaTypesAllowed) where T:class {
			apiCall.AccessToken=GetAccessToken(apiCall.IsBackground);
			if(apiCall.Operation.TakesIdempotencyKey && string.IsNullOrEmpty(apiCall.IdempotencyKey)) {
				apiCall.IdempotencyKey=Guid.NewGuid().ToString("N");
			}
			try {
				return Use(() => _apiTransport.SendMultipart<T>(apiCall,mediaTypesAllowed),!apiCall.IsBackground);
			}
			catch(ApiException ex) when(ex.Status==401) {
				return SendAgain(apiCall,ex,() => _apiTransport.SendMultipart<T>(apiCall,mediaTypesAllowed));
			}
		}

		///<summary>CH-API: as Send, for a call that speaks X12 (ApiTransport.SendX12); the same Idempotency-Key on the call sent again after a 401.
		///</summary>
		public ApiX12Answer SendX12(ApiCall apiCall) {
			apiCall.AccessToken=GetAccessToken(apiCall.IsBackground);
			if(apiCall.Operation.TakesIdempotencyKey && string.IsNullOrEmpty(apiCall.IdempotencyKey)) {
				apiCall.IdempotencyKey=Guid.NewGuid().ToString("N");
			}
			try {
				return Use(() => _apiTransport.SendX12(apiCall),!apiCall.IsBackground);
			}
			catch(ApiException ex) when(ex.Status==401) {
				return SendAgain(apiCall,ex,() => _apiTransport.SendX12(apiCall));
			}
		}

		///<summary>CRM-1: as Send, for an operation that answers with media (ApiTransport.SendForMedia).</summary>
		public ApiMedia SendForMedia(ApiCall apiCall,IReadOnlyCollection<string> mediaTypesAllowed) {
			apiCall.AccessToken=GetAccessToken(apiCall.IsBackground);
			try {
				return Use(() => _apiTransport.SendForMedia(apiCall,mediaTypesAllowed),!apiCall.IsBackground);
			}
			catch(ApiException ex) when(ex.Status==401) {
				Refresh(apiCall.IsBackground);
				apiCall.AccessToken=GetAccessToken(apiCall.IsBackground);
				return Use(() => _apiTransport.SendForMedia(apiCall,mediaTypesAllowed),!apiCall.IsBackground);
			}
		}

		///<summary>API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): opens the event stream (ApiTransport.OpenEventStreamAsync) with this
		///session's token; a 401 refreshes once, as every call does. Throws ApiException (401 with MessageEnded or MessageTimedOut once the session has
		///ended). For ApiEventStream; on the stream's thread, never the UI thread (a refresh is network I/O). isBackground: the stream reopens without
		///the user's input (Openpms-Background: true). API-RECONNECT (3.13): the connection is the session's use from its open to its close.</summary>
		public async Task<ApiEventConnection> OpenEventStreamAsync(string types,string lastEventId,TimeSpan readTimeout,bool isBackground,
			CancellationToken cancellationToken)
		{
			ApiCall apiCall=MakeEventStreamCall(types,isBackground);
			try {
				return await OpenEventStreamUsingAsync(apiCall,lastEventId,readTimeout,cancellationToken).ConfigureAwait(false);
			}
			catch(ApiException ex) when(ex.Status==401) {
				Refresh(isBackground);
				return await OpenEventStreamUsingAsync(MakeEventStreamCall(types,isBackground),lastEventId,readTimeout,cancellationToken)
					.ConfigureAwait(false);
			}
		}

		///<summary>3.13: the stream's open as a use of the session that lasts until its connection is closed (disposed). 3.14: the API counts it once,
		///at its open, unless the open was marked background; the counted use is the open's answer, never its close.</summary>
		private async Task<ApiEventConnection> OpenEventStreamUsingAsync(ApiCall apiCall,string lastEventId,TimeSpan readTimeout,
			CancellationToken cancellationToken)
		{
			object key=BeginUse();
			ApiEventConnection apiEventConnection;
			try {
				apiEventConnection=await _apiTransport.OpenEventStreamAsync(apiCall,lastEventId,readTimeout,cancellationToken).ConfigureAwait(false);
			}
			catch(ApiException ex) when(ex.Status==401) {
				EndUse(key,isUse:false,isCounted:false);
				throw;
			}
			catch(Exception) {
				EndUse(key,isUse:true,isCounted:!apiCall.IsBackground);
				throw;
			}
			if(!apiCall.IsBackground) {
				NoteUse(_timeProvider.GetUtcNow(),isCounted:true);
			}
			apiEventConnection.ActionClosed=() => EndUse(key,isUse:true,isCounted:false);
			return apiEventConnection;
		}

		private ApiCall MakeEventStreamCall(string types,bool isBackground) {
			ApiCall apiCall=new ApiCall(ApiOperations.StreamEvents);
			apiCall.IsBackground=isBackground;
			if(types!="") {
				apiCall.Query=new[] { new KeyValuePair<string,string>("Types",types) };
			}
			apiCall.AccessToken=GetAccessToken(isBackground);
			return apiCall;
		}

		///<summary>Ends the session (POST /auth/sessions/SignOut). The tokens are forgotten whatever the answer; a failure (the API down) is logged by the
		///transport and returned as false, and the API ends the session by inactivity. Never throws an ApiException.</summary>
		public bool SignOut() {
			return End(isRevoke:false);
		}

		///<summary>Ends the session with DELETE /auth/sessions/{SessionNum} (revokeAuthSession), which writes no log-off entry in the security log: for
		///Setup's Test, whose session is not a sign-in (3.5). Otherwise as SignOut.</summary>
		public bool Revoke() {
			return End(isRevoke:true);
		}

		///<summary>SignOut needs a valid access token: an expired one is refreshed first (within the same short time limit). Never retried, at most
		///SignOutTimeout per request, so log off and exit do not wait long for an API that is down. A session the program ended is final (Early).
		///</summary>
		private bool End(bool isRevoke) {
			string accessToken;
			long sessionNum;
			lock(_lock) {
				if(_accessToken=="") {
					return true;
				}
				_dateTimeEnded=_timeProvider.GetUtcNow();
				if(_timeProvider.GetUtcNow()>=_dateTimeAccessExpires-RefreshMargin && _refreshToken!="") {
					try {
						ApiCall apiCallRefresh=new ApiCall(ApiOperations.RefreshAuthSession) {
							Body=new RefreshAuthSessionRequest { RefreshToken=_refreshToken },
							Timeout=SignOutTimeout,
							IsRetryAllowed=false,
						};
						Keep(_apiTransport.Send<AuthSessionIssued>(apiCallRefresh));
					}
					catch(ApiException) {
						//The session cannot be refreshed (ended, or the API down): nothing to sign out with; the API ends it by inactivity.
						_accessToken="";
						_refreshToken="";
						_apiSessionEnd=ApiSessionEnd.Early;
						return false;
					}
				}
				accessToken=_accessToken;
				sessionNum=SessionNum;
				_accessToken="";
				_refreshToken="";
				_apiSessionEnd=ApiSessionEnd.Early;
			}
			ApiCall apiCall;
			if(isRevoke) {
				apiCall=new ApiCall(ApiOperations.RevokeAuthSession) { PathValues=new Dictionary<string,long> { { "SessionNum",sessionNum } } };
			}
			else {
				apiCall=new ApiCall(ApiOperations.SignOutAuthSession);
			}
			apiCall.AccessToken=accessToken;
			apiCall.Timeout=SignOutTimeout;
			apiCall.IsRetryAllowed=false;
			try {
				_apiTransport.Send<ApiEmpty>(apiCall);
				return true;
			}
			catch(ApiException) {
				return false;
			}
		}

		private static string? TrimTo(string? text,int maxLength) {
			if(string.IsNullOrWhiteSpace(text)) {
				return null;
			}
			string textTrimmed=text!.Trim();
			return textTrimmed.Length<=maxLength ? textTrimmed : textTrimmed.Substring(0,maxLength);
		}
	}

	///<summary>The ETags an adapter read, by resource path ("/appointments/123"), for the If-Match of its next PUT or DELETE (3.3). Thread-safe.</summary>
	public sealed class ApiETags {
		///<summary>The most ETags kept; the oldest are forgotten first.</summary>
		public const int MaxCount=10000;
		private readonly Dictionary<string,string> _dictETags=new Dictionary<string,string>(StringComparer.Ordinal);
		///<summary>The resources in the order they were last remembered.</summary>
		private readonly LinkedList<string> _linkedListOrder=new LinkedList<string>();
		private readonly Dictionary<string,LinkedListNode<string>> _dictNodes=new Dictionary<string,LinkedListNode<string>>(StringComparer.Ordinal);
		private readonly object _lock=new object();

		public int Count {
			get {
				lock(_lock) {
					return _dictETags.Count;
				}
			}
		}

		public void Remember(string resource,string eTag) {
			if(string.IsNullOrEmpty(eTag)) {
				return;
			}
			lock(_lock) {
				if(_dictNodes.TryGetValue(resource,out LinkedListNode<string>? linkedListNode)) {
					_linkedListOrder.Remove(linkedListNode);
				}
				_dictETags[resource]=eTag;
				_dictNodes[resource]=_linkedListOrder.AddLast(resource);
				while(_dictETags.Count>MaxCount) {
					string resourceOldest=_linkedListOrder.First!.Value;
					_linkedListOrder.RemoveFirst();
					_dictNodes.Remove(resourceOldest);
					_dictETags.Remove(resourceOldest);
				}
			}
		}

		///<summary>Forgets every ETag (log off, user switch).</summary>
		public void Clear() {
			lock(_lock) {
				_dictETags.Clear();
				_dictNodes.Clear();
				_linkedListOrder.Clear();
			}
		}

		///<summary>The ETag last read for resource, or "" when it was never read: an update then cannot be sent (the transport refuses a PUT without
		///If-Match).</summary>
		public string Get(string resource) {
			lock(_lock) {
				return _dictETags.TryGetValue(resource,out string? eTag) ? eTag : "";
			}
		}

		public void Forget(string resource) {
			lock(_lock) {
				if(_dictNodes.TryGetValue(resource,out LinkedListNode<string>? linkedListNode)) {
					_linkedListOrder.Remove(linkedListNode);
					_dictNodes.Remove(resource);
				}
				_dictETags.Remove(resource);
			}
		}
	}
}
