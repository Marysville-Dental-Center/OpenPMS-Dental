// The signed-in user's session with the OpenPMS API: open, refresh, sign out; and the ETags an adapter keeps. Package API-0
// (docs/specs/openpms-api-mode.md, sections 3.3, 3.5 and 3.11).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Api {
	///<summary>How the program signed the user in, for the API's audit log (createAuthSession's AuthMethod).</summary>
	public enum ApiAuthMethod {
		///<summary>The program's own sign-in (its password check).</summary>
		Password,
		///<summary>The Windows sign-in (DomainLoginEnabled).</summary>
		OperatingSystem,
	}

	///<summary>One staff session for one user (3.5): POST /auth/sessions with Method Client and the user's UserNum, over mutual TLS, so no password is
	///ever sent (the request type has no field for one). The tokens are held in memory only, never logged; the access token is refreshed a minute before
	///it expires (the refresh token is rotated), and once more after a 401; SignOut ends the session. Thread-safe: one lock around the tokens.</summary>
	public sealed class ApiSession {
		///<summary>How long before the access token's expiry it is refreshed.</summary>
		public static readonly TimeSpan RefreshMargin=TimeSpan.FromMinutes(1);
		///<summary>The time limit of the sign-out at log off and exit, shorter than a call's: the program does not wait long for an API that is down.</summary>
		public static readonly TimeSpan SignOutTimeout=TimeSpan.FromSeconds(3);
		///<summary>The message when the session ended and the program may not open another for the same sign-in (3.5).</summary>
		public const string MessageEnded="The OpenPMS API session has ended. Log off and sign in again.";
		private readonly ApiTransport _apiTransport;
		private readonly TimeProvider _timeProvider;
		private readonly object _lock=new object();
		private string _accessToken="";
		private string _refreshToken="";
		private DateTimeOffset _dateTimeAccessExpires;

		public long UserNum { get; }
		public long SessionNum { get; private set; }

		private ApiSession(ApiTransport apiTransport,TimeProvider timeProvider,long userNum) {
			_apiTransport=apiTransport;
			_timeProvider=timeProvider;
			UserNum=userNum;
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

		///<summary>Opens a session for the user the program signed in. sessionName is the computer's name, for the API's log only. Throws ApiException.
		///</summary>
		public static ApiSession Open(ApiTransport apiTransport,TimeProvider timeProvider,long userNum,ApiAuthMethod apiAuthMethod,string sessionName,
			long? clinicNum=null)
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
			};
			ApiCall apiCall=new ApiCall(ApiOperations.CreateAuthSession) { Body=createAuthSessionRequest };
			ApiResponse<AuthSessionIssued> apiResponse=apiTransport.Send<AuthSessionIssued>(apiCall);
			apiSession.Keep(apiResponse);
			return apiSession;
		}

		///<summary>The access token, refreshed first when it expires within RefreshMargin. Throws ApiException when the session cannot be refreshed
		///(ended, expired, the API down), and InvalidOperationException after SignOut.</summary>
		public string GetAccessToken() {
			lock(_lock) {
				if(_accessToken=="") {
					throw new ApiException(ApiOperations.RefreshAuthSession.OperationId,401,"session_ended","",MessageEnded);
				}
				if(_timeProvider.GetUtcNow()>=_dateTimeAccessExpires-RefreshMargin) {
					RefreshLocked();
				}
				return _accessToken;
			}
		}

		///<summary>Refreshes the tokens now. Throws ApiException.</summary>
		public void Refresh() {
			lock(_lock) {
				if(_accessToken=="") {
					throw new ApiException(ApiOperations.RefreshAuthSession.OperationId,401,"session_ended","",MessageEnded);
				}
				RefreshLocked();
			}
		}

		private void RefreshLocked() {
			if(_refreshToken=="") {
				_accessToken="";
				throw new ApiException(ApiOperations.RefreshAuthSession.OperationId,401,"session_ended","",MessageEnded);
			}
			//The key is kept for the transport's retry: a refresh lost on the wire is replayed by the server, not counted as a reuse.
			ApiCall apiCall=new ApiCall(ApiOperations.RefreshAuthSession) { Body=new RefreshAuthSessionRequest { RefreshToken=_refreshToken } };
			ApiResponse<AuthSessionIssued> apiResponse;
			try {
				apiResponse=_apiTransport.Send<AuthSessionIssued>(apiCall);
			}
			catch(ApiException ex) when(ex.Status==401) {
				//The session ended (signed out elsewhere, revoked, idle, a reused refresh token): its tokens are gone.
				_accessToken="";
				_refreshToken="";
				throw new ApiException(ex.OperationId,401,ex.Code,ex.RequestId,MessageEnded,null,ex);
			}
			Keep(apiResponse);
		}

		///<summary>Keeps the tokens. The access token's expiry is counted on this computer's clock: the lifetime the answer gives (its expiry minus its
		///Date, or minus the time it arrived when it has no Date) from when it arrived, so a clock that differs from the server's does not matter.
		///</summary>
		private void Keep(ApiResponse<AuthSessionIssued> apiResponse) {
			AuthSessionIssued authSessionIssued=apiResponse.Value!;
			TimeSpan timeSpanLifetime=authSessionIssued.AccessTokenExpiresAt-(apiResponse.Date??apiResponse.ReceivedAt);
			if(timeSpanLifetime<TimeSpan.Zero) {
				timeSpanLifetime=TimeSpan.Zero;
			}
			lock(_lock) {
				_accessToken=authSessionIssued.AccessToken;
				//A refresh answer without a new refresh token keeps none: the old one stopped working when it was used.
				_refreshToken=authSessionIssued.RefreshToken??"";
				_dateTimeAccessExpires=apiResponse.ReceivedAt+timeSpanLifetime;
				SessionNum=authSessionIssued.SessionNum;
			}
		}

		///<summary>Sends a call with this session's token. A 401 refreshes the tokens once and sends the call again (with the same Idempotency-Key: the
		///refused call did nothing). Throws ApiException.</summary>
		public ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			apiCall.AccessToken=GetAccessToken();
			if(apiCall.Operation.Method=="POST" && apiCall.Operation.TakesIdempotencyKey && string.IsNullOrEmpty(apiCall.IdempotencyKey)) {
				apiCall.IdempotencyKey=Guid.NewGuid().ToString("N");
			}
			try {
				return _apiTransport.Send<T>(apiCall);
			}
			catch(ApiException ex) when(ex.Status==401) {
				Refresh();
				apiCall.AccessToken=GetAccessToken();
				return _apiTransport.Send<T>(apiCall);
			}
		}

		///<summary>CRM-2: as Send, with a file part (ApiTransport.SendMultipart); the same Idempotency-Key on the call sent again after a 401.</summary>
		public ApiResponse<T> SendMultipart<T>(ApiCall apiCall,IReadOnlyCollection<string> mediaTypesAllowed) where T:class {
			apiCall.AccessToken=GetAccessToken();
			if(apiCall.Operation.TakesIdempotencyKey && string.IsNullOrEmpty(apiCall.IdempotencyKey)) {
				apiCall.IdempotencyKey=Guid.NewGuid().ToString("N");
			}
			try {
				return _apiTransport.SendMultipart<T>(apiCall,mediaTypesAllowed);
			}
			catch(ApiException ex) when(ex.Status==401) {
				Refresh();
				apiCall.AccessToken=GetAccessToken();
				return _apiTransport.SendMultipart<T>(apiCall,mediaTypesAllowed);
			}
		}

		///<summary>CH-API: as Send, for a call that speaks X12 (ApiTransport.SendX12); the same Idempotency-Key on the call sent again after a 401.
		///</summary>
		public ApiX12Answer SendX12(ApiCall apiCall) {
			apiCall.AccessToken=GetAccessToken();
			if(apiCall.Operation.Method=="POST" && apiCall.Operation.TakesIdempotencyKey && string.IsNullOrEmpty(apiCall.IdempotencyKey)) {
				apiCall.IdempotencyKey=Guid.NewGuid().ToString("N");
			}
			try {
				return _apiTransport.SendX12(apiCall);
			}
			catch(ApiException ex) when(ex.Status==401) {
				Refresh();
				apiCall.AccessToken=GetAccessToken();
				return _apiTransport.SendX12(apiCall);
			}
		}

		///<summary>CRM-1: as Send, for an operation that answers with media (ApiTransport.SendForMedia).</summary>
		public ApiMedia SendForMedia(ApiCall apiCall,IReadOnlyCollection<string> mediaTypesAllowed) {
			apiCall.AccessToken=GetAccessToken();
			try {
				return _apiTransport.SendForMedia(apiCall,mediaTypesAllowed);
			}
			catch(ApiException ex) when(ex.Status==401) {
				Refresh();
				apiCall.AccessToken=GetAccessToken();
				return _apiTransport.SendForMedia(apiCall,mediaTypesAllowed);
			}
		}

		///<summary>API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): opens the event stream (ApiTransport.OpenEventStreamAsync) with this
		///session's token; a 401 refreshes once, as every call does. Throws ApiException (401 with MessageEnded once the session has ended). For
		///ApiEventStream; on the stream's thread, never the UI thread (a refresh is network I/O). isBackground: the stream reopens without the
		///user's input (Openpms-Background: true, not counted as the session's activity).</summary>
		public async Task<ApiEventConnection> OpenEventStreamAsync(string types,string lastEventId,TimeSpan readTimeout,bool isBackground,
			CancellationToken cancellationToken)
		{
			ApiCall apiCall=MakeEventStreamCall(types,isBackground);
			try {
				return await _apiTransport.OpenEventStreamAsync(apiCall,lastEventId,readTimeout,cancellationToken).ConfigureAwait(false);
			}
			catch(ApiException ex) when(ex.Status==401) {
				Refresh();
				return await _apiTransport.OpenEventStreamAsync(MakeEventStreamCall(types,isBackground),lastEventId,readTimeout,cancellationToken)
					.ConfigureAwait(false);
			}
		}

		private ApiCall MakeEventStreamCall(string types,bool isBackground) {
			ApiCall apiCall=new ApiCall(ApiOperations.StreamEvents);
			apiCall.IsBackground=isBackground;
			if(types!="") {
				apiCall.Query=new[] { new KeyValuePair<string,string>("Types",types) };
			}
			apiCall.AccessToken=GetAccessToken();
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
		///SignOutTimeout per request, so log off and exit do not wait long for an API that is down.</summary>
		private bool End(bool isRevoke) {
			string accessToken;
			long sessionNum;
			lock(_lock) {
				if(_accessToken=="") {
					return true;
				}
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
						return false;
					}
				}
				accessToken=_accessToken;
				sessionNum=SessionNum;
				_accessToken="";
				_refreshToken="";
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
