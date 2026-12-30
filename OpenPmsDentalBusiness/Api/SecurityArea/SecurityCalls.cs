// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, sections 4 and 7.1): what the saves of users, user groups, permissions and own settings through the OpenPMS API share: whether
// the area is routed, the few writes that stay the program's own, by name, and who has told the other computers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api.PreferencesArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	///<summary>Why a save of users or permissions writes the database itself although the area is the API's (KeepDirect). Not here: what signing in writes, which has its own statements in
	///Userods (docs/specs/api-security-practice.md, 4.1).</summary>
	public enum SecurityDirect {
		///<summary>eClinicalWorks in its tight or full mode keeps the practice's passwords, and the API takes none then: whatever gives a user a password.</summary>
		EClinicalWorks,
		///<summary>An administrator chooses a password while no administrator has a way to log on. It is the way back in, so it depends on nothing else.</summary>
		AdminWithoutPassword,
		///<summary>Providers that a message of another program names (HL7, eClinicalWorks): made, or their name kept in step, by the service that reads the messages, until these go through the API
		///(docs/specs/api-hl7.md).</summary>
		Hl7Messages,
		///<summary>The Glidewell bridge's account of a provider (provider.GlidewellAcctNum), one column that no save of the API takes, with the bridge's own window.</summary>
		LabBridge,
		///<summary>A wiki page renamed or archived, which is some users' home page. The wiki is not moved to the API: it is removed (docs/specs/wiki-removal.md).</summary>
		Wiki,
	}

	public static class SecurityCalls {
		private static readonly AreaCalls _areaCalls=new AreaCalls(ApiArea.Security,"users, user groups, permissions, providers and clinics are");
		private static readonly AsyncLocal<int> _asyncLocalKeptDirect=new AsyncLocal<int>();
		///<summary>1 once the program wrote a row of the area itself, until the API's next save.</summary>
		private static int _isWrittenDirectly;

		///<summary>Tests of the windows only, which have a database and no API: gets each request and answers it, or throws the refusal.</summary>
		public static Func<ApiCall,object?>? FuncAnswerOverride { get; set; }

		#region Whether the area is routed
		///<summary>Whether the area is saved through the API in this build, answered without the API: for a window that opens, for signing in, and for what is not a save. False in the
		///Central Manager, which writes its own database and the practices', and on a Middle Tier client, whose server saves.</summary>
		public static bool IsOn() {
			return IsAreaOn() && _asyncLocalKeptDirect.Value==0;
		}

		///<summary>IsOn for what gives a user a password: false also while eClinicalWorks keeps the passwords (SecurityDirect.EClinicalWorks), and the caller writes as before,
		///inside KeepDirect. Once people sign in with Windows accounts only nobody keeps passwords, and it is as IsOn.</summary>
		public static bool IsOnForPasswords() {
			return IsOn() && (DomainLogin.IsWindowsAccountsOnly || !Programs.UsingEcwTightOrFullMode());
		}

		private static bool IsAreaOn() {
			return !PreferenceSave.IsOtherProgram && RemotingClient.MiddleTierRole!=MiddleTierRole.ClientMT && _areaCalls.IsOn();
		}

		///<summary>First in a writer that no routed save calls: were it called, it would write beside the API, so it stops and names itself, but inside KeepDirect.</summary>
		public static void CheckDirect(string method) {
			if(!IsAreaOn()) {
				return;
			}
			if(_asyncLocalKeptDirect.Value==0) {
				_areaCalls.CheckDirect(method);
			}
			NoteDirectWrite();
		}

		///<summary>Until the result is disposed, the area's tables are written directly, on this thread and in what it starts. Every use names its reason; there are no others.</summary>
		public static IDisposable KeepDirect(SecurityDirect securityDirect) {
			if(!Enum.IsDefined(securityDirect)) {
				throw new ArgumentOutOfRangeException(nameof(securityDirect));
			}
			_asyncLocalKeptDirect.Value++;
			return new KeptDirect();
		}

		///<summary>Beside a statement of its own that writes a table of the area whatever is routed: names the reason, as KeepDirect does.</summary>
		public static void WriteDirect(SecurityDirect securityDirect) {
			using(KeepDirect(securityDirect)) {
				CheckDirect(securityDirect.ToString());
			}
		}

		private sealed class KeptDirect:IDisposable {
			private bool _isDisposed;

			public void Dispose() {
				if(!_isDisposed) {
					_isDisposed=true;
					_asyncLocalKeptDirect.Value--;
				}
			}
		}
		#endregion Whether the area is routed

		#region Refresh signals
		///<summary>The program wrote a row of the area itself: it tells the other computers itself.</summary>
		public static void NoteDirectWrite() {
			Interlocked.Exchange(ref _isWrittenDirectly,1);
		}

		///<summary>Whether the API has already told the other computers of a change of users, user groups, permissions, users' clinics or own settings.</summary>
		public static bool IsSignalSentByApi() {
			return IsOn() && Volatile.Read(ref _isWrittenDirectly)==0;
		}
		#endregion Refresh signals

		#region Calls
		///<summary>AreaCalls.Save, one save with its Idempotency-Key kept while no answer came. Throws ApiException.</summary>
		public static ApiResponse<T> Save<T>(object saved,ApiOperation apiOperation,JsonObject? body,IReadOnlyDictionary<string,long>? pathValues=null,Func<string>? funcReadETag=null,
			bool isCreating=false,string what="item",TimeSpan? timeout=null) where T:class
		{
			ApiResponse<T> apiResponse;
			if(FuncAnswerOverride!=null) {
				apiResponse=Answer<T>(new ApiCall(apiOperation) { PathValues=pathValues,Body=body,IfMatch=funcReadETag?.Invoke() });
			}
			else {
				apiResponse=_areaCalls.Save<T>(saved,apiOperation,body,pathValues,funcReadETag,isCreating,what,timeout);
			}
			Interlocked.Exchange(ref _isWrittenDirectly,0);
			return apiResponse;
		}

		///<summary>AreaCalls.FinishKept: sends a save under saved that got no answer again, word for word; null when there is none.</summary>
		public static ApiResponse<T>? FinishKept<T>(object saved,ApiOperation apiOperation,JsonObject body) where T:class {
			return FuncAnswerOverride!=null ? null : _areaCalls.FinishKept<T>(saved,apiOperation,null,body,out _);
		}

		public static ApiResponse<T> Read<T>(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? pathValues=null,params (string name,string value)[] arrayQuery) where T:class {
			if(FuncAnswerOverride!=null) {
				return Answer<T>(new ApiCall(apiOperation) { PathValues=pathValues });
			}
			return _areaCalls.Read<T>(apiOperation,pathValues,arrayQuery);
		}

		///<summary>Sends a call in this session. For what is not kept to be sent again: a password's hash, and settings that wait in a list of their own.</summary>
		public static void Send(Func<ApiSession> funcGetSession,ApiCall apiCall) {
			SendApart(funcGetSession,apiCall);
			Interlocked.Exchange(ref _isWrittenDirectly,0);
		}

		///<summary>As Send, for own settings in the background: they say nothing about who tells the other computers of users and permissions.</summary>
		public static void SendApart(Func<ApiSession> funcGetSession,ApiCall apiCall) {
			if(FuncAnswerOverride!=null) {
				Answer<ApiEmpty>(apiCall);
			}
			else {
				funcGetSession().Send<ApiEmpty>(apiCall);
			}
		}

		private static ApiResponse<T> Answer<T>(ApiCall apiCall) where T:class {
			return new ApiResponse<T>(200,(T?)FuncAnswerOverride!(apiCall),"\"test\"",false,"",null,DateTimeOffset.UtcNow);
		}

		///<summary>Whether the API has refused a save and would refuse the same one again: it did nothing, and what was kept to send it again can go. False when no answer came or the server failed, so
		///that the save may have been done, and for a refusal that is over in a moment.</summary>
		public static bool IsRefusedForGood(ApiException apiException) {
			return apiException.Status>=400 && apiException.Status<500 && apiException.Status!=401 && apiException.Status!=408 && apiException.Status!=429
				&& !apiException.IsSaveInDoubt && !apiException.IsRecordBusy && apiException.Code!="idempotency_in_progress";
		}

		///<summary>Throws when the API cannot be used, or someone else ended the session: nothing is then written directly.</summary>
		public static void CheckUsable() {
			ApiRouting.IsRouted(ApiArea.Security);
		}
		#endregion Calls
	}
}
