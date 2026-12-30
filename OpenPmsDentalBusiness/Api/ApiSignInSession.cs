// API-RECONNECT (docs/specs/openpms-api-mode.md, section 3.13): the signed-in user's API session for one sign-in after another, kept by
// ApiConnection: opened on first use, one open at a time, the capabilities read with it, the sign-in's event stream beside it; and, once the
// session timed out (its 12 hours, or idle), a new one for the same sign-in at the user's next activity. An early end stays final. No static
// state: ApiConnection holds the process's one instance; the tests make their own with a fake API and a clock they move.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The sign-in's session (3.5, 3.13). funcOpen opens a session for the user signed in now (ApiSession.Open; it throws
	///ApiConfigurationException without an address or a user, ApiException when the API refuses or is down). Thread-safe: one lock; the open (network
	///I/O) runs outside it, one at a time, while log off may take the lock on the UI thread.</summary>
	public sealed class ApiSignInSession {
		///<summary>A reopen that got no answer is not tried again sooner than this (a technical bound: no loop against an API that is down). Short: a computer that has just woken has no network for a
		///few seconds, and until the next try everything that its user clicks is told that the connection timed out.</summary>
		public static readonly TimeSpan ReopenRetryInterval=TimeSpan.FromSeconds(5);
		///<summary>The same after an answer that refused the session (a locked user, the first session of a sign-in).</summary>
		public static readonly TimeSpan RefusedRetryInterval=TimeSpan.FromSeconds(30);
		///<summary>How long a call waits for another thread's open (the open and the capabilities' read, each within a call's time limit and its retry)
		///before it gives up.</summary>
		public static readonly TimeSpan OpenWaitLimit=TimeSpan.FromTicks(ApiTransport.DefaultTimeout.Ticks*3);
		///<summary>The longest that the program believes a user is locked, whatever Retry-After says.</summary>
		public static readonly TimeSpan LockedWaitMax=TimeSpan.FromMinutes(5);
		public const string MessageSignedOut="The user signed out while the OpenPMS API session was being opened.";
		public const string MessageOpening="The OpenPMS API session is still being opened. Try again in a moment.";
		private readonly object _lock=new object();
		///<summary>READS-L5: every session that was opened here, those that ended included: the API tells a workstation which of its sessions are to close, and several programs can run on it.</summary>
		private readonly System.Collections.Generic.HashSet<long> _hashSetSessionNumsOpened=new System.Collections.Generic.HashSet<long>();
		private readonly Func<ApiSession> _funcOpen;
		private readonly TimeProvider _timeProvider;
		private readonly Func<DateTimeOffset> _funcLastActivity;
		private readonly Action<string> _actionLog;
		private readonly Func<long>? _funcGetUserNum;
		private readonly Action<ApiSession,ApiEventStream?>? _actionUserChanged;
		///<summary>Whose sign-in this is, as far as funcGetUserNum said so when something was asked of it; 0 for not known yet.</summary>
		private long _userNumSignIn;
		private ApiSession? _apiSession;
		///<summary>What the server serves, read when the session opened (GET /capabilities); null when it could not be read.</summary>
		private SystemCapabilities? _systemCapabilities;
		///<summary>The practice's time as the capabilities named it, null when it is not known. Kept when the session times out: the next save is made ready before a new session is open.</summary>
		private ApiPracticeTime? _apiPracticeTime;
		///<summary>API-EVENTS: the sign-in's event stream (GetEvents), kept through a reopen, ended with the sign-in.</summary>
		private ApiEventStream? _apiEventStream;
		///<summary>Counts the sign-ins' ends (EndSignIn), so a session opened outside the lock for a user who has since logged off is not kept.</summary>
		private long _generationSignIn;
		///<summary>A thread is opening the session now (the first open or a reopen); the others wait for it.</summary>
		private bool _isOpening;
		///<summary>The thread that opens the session. What it reads for that may not ask the API: it would wait for itself.</summary>
		private int _threadIdOpening;
		///<summary>The API refused a reopen in this sign-in: final, as an early end.</summary>
		private bool _isEndFinal;
		///<summary>When the last reopen got no answer, or null.</summary>
		private DateTimeOffset? _dateTimeReopenFailed;
		///<summary>Until when the API opens no session for this user, who is locked (423 locked_out); null when it did not say so. Nothing is asked before: neither work in the background nor a
		///user who clicks on makes a loop of refused sign-ins.</summary>
		private DateTimeOffset? _dateTimeLockedUntil;
		///<summary>GetSessionAsync's open under way or the last one, of the sign-in _generationAsync.</summary>
		private System.Threading.Tasks.Task<ApiSession>? _taskSessionAsync;
		private long _generationAsync;

		///<summary>Whether this program opened the session, in this sign-in or an earlier one.</summary>
		public bool HasOpened(long sessionNum) {
			lock(_lock) {
				return _hashSetSessionNumsOpened.Contains(sessionNum);
			}
		}

		///<summary>funcLastActivity: the user's last input in the program (Security.DateTimeLastActivity), on timeProvider's clock. funcGetUserNum: who is signed in now, 0 for nobody: a session is
		///never handed out to anybody but its own user, however the user changed. actionUserChanged: gets the session and the stream of the former user, to end them without waiting; called under
		///the lock.</summary>
		public ApiSignInSession(Func<ApiSession> funcOpen,TimeProvider timeProvider,Func<DateTimeOffset> funcLastActivity,Action<string> actionLog,Func<long>? funcGetUserNum=null,
			Action<ApiSession,ApiEventStream?>? actionUserChanged=null)
		{
			_funcOpen=funcOpen;
			_timeProvider=timeProvider;
			_funcLastActivity=funcLastActivity;
			_actionLog=actionLog;
			_funcGetUserNum=funcGetUserNum;
			_actionUserChanged=actionUserChanged;
		}

		///<summary>Under the lock: when somebody else is signed in than the user of this sign-in, it is over, whether or not the program said so (EndSignIn).</summary>
		private void EndIfOfAnotherUser() {
			if(_funcGetUserNum==null) {
				return;
			}
			long userNum=_funcGetUserNum();
			if(_userNumSignIn==0 && _apiSession==null) {
				_userNumSignIn=userNum;
				return;
			}
			if(_userNumSignIn==userNum && (_apiSession==null || _apiSession.UserNum==userNum)) {
				return;
			}
			ApiSession? apiSession=EndSignInLocked(out ApiEventStream? apiEventStream);
			_userNumSignIn=userNum;
			if(apiSession!=null) {
				_actionLog("The OpenPMS API session "+apiSession.SessionNum+" is of user "+apiSession.UserNum+", who is not signed in any more; it is ended.");
				_actionUserChanged?.Invoke(apiSession,apiEventStream);
			}
			else if(apiEventStream!=null) {//made before a session was open
				System.Threading.Tasks.Task.Run(() => apiEventStream.Dispose());
			}
		}

		private bool IsOfUserSignedIn(ApiSession apiSession) {
			return _funcGetUserNum==null || apiSession.UserNum==_funcGetUserNum();
		}

		///<summary>Which sign-in this is: changes at each EndSignIn.</summary>
		public long GetGenerationSignIn() {
			lock(_lock) {
				EndIfOfAnotherUser();
				return _generationSignIn;
			}
		}

		///<summary>3.13, a pure function: whether a session that ended (apiSessionEnd at dateTimeEnded) may be replaced now by a new one for the same
		///sign-in: only after a time-out, only when the user's last input came after the end, and, with an idle time-out, within it of now.</summary>
		public static bool MayReopen(ApiSessionEnd apiSessionEnd,DateTimeOffset dateTimeEnded,TimeSpan? timeSpanIdle,DateTimeOffset dateTimeLastActivity,
			DateTimeOffset dateTimeNow)
		{
			if(apiSessionEnd!=ApiSessionEnd.Expired && apiSessionEnd!=ApiSessionEnd.Idle) {
				return false;
			}
			if(dateTimeLastActivity<=dateTimeEnded) {
				return false;
			}
			if(timeSpanIdle!=null && timeSpanIdle.Value>TimeSpan.Zero && dateTimeNow-dateTimeLastActivity>timeSpanIdle.Value) {
				return false;
			}
			return true;
		}

		///<summary>The sign-in's session, opened on first use; after a time-out, a new one at the user's next activity (3.13). generationSignIn (not
		///null): work asked in that sign-in; once it has ended this throws ApiException signed_out and never opens a session for whoever is signed in
		///now. Throws ApiConfigurationException, ApiException (the API refused or is down), and ApiException 401 with ApiSession.MessageEnded (ended
		///early: final for the sign-in) or ApiSession.MessageTimedOut (timed out, no input since); ApiUserLockedException while the user is locked, without asking again before the time is over.</summary>
		public ApiSession GetSession(long? generationSignIn) {
			long generation;
			ApiSession? apiSessionEnded;
			lock(_lock) {
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(true) {
					EndIfOfAnotherUser();
					if(generationSignIn!=null && generationSignIn.Value!=_generationSignIn) {
						throw new ApiException(ApiOperations.CreateAuthSession.OperationId,0,"signed_out","",MessageSignedOut);
					}
					if(_apiSession!=null && _apiSession.IsOpen) {
						return _apiSession;
					}
					if(!_isOpening) {
						break;
					}
					if(_threadIdOpening==Environment.CurrentManagedThreadId) {
						throw new ApiUnavailableException(ApiOperations.CreateAuthSession.OperationId,MessageOpening);
					}
					TimeSpan timeSpanWait=OpenWaitLimit-stopwatch.Elapsed;
					if(timeSpanWait<=TimeSpan.Zero) {
						throw new ApiUnavailableException(ApiOperations.CreateAuthSession.OperationId,MessageOpening);
					}
					Monitor.Wait(_lock,timeSpanWait);
				}
				apiSessionEnded=_apiSession;
				if(apiSessionEnded!=null) {
					CheckReopenLocked(apiSessionEnded);//throws when it stays ended for now
				}
				if(_dateTimeLockedUntil!=null && _timeProvider.GetUtcNow()<_dateTimeLockedUntil.Value) {
					throw MakeLocked(_dateTimeLockedUntil.Value,null);
				}
				_isOpening=true;
				_threadIdOpening=Environment.CurrentManagedThreadId;
				generation=_generationSignIn;
			}
			return OpenOutsideLock(generation,apiSessionEnded);
		}

		///<summary>READS-L5: GetSession for whoever awaits, on a window's thread too: an open session at once, else it is opened in the background, once for all who ask meanwhile; when the API is
		///down, all of them learn it from the one attempt. generationSignIn null: this sign-in, never the next one. Every exception of GetSession comes with the task; giving up ends the
		///caller's wait at once, not the opening.</summary>
		public System.Threading.Tasks.Task<ApiSession> GetSessionAsync(long? generationSignIn,CancellationToken cancellationToken) {
			System.Threading.Tasks.Task<ApiSession> task;
			lock(_lock) {//never held while anything is asked
				EndIfOfAnotherUser();
				if(generationSignIn!=null && generationSignIn.Value!=_generationSignIn) {
					return System.Threading.Tasks.Task.FromException<ApiSession>(
						new ApiException(ApiOperations.CreateAuthSession.OperationId,0,"signed_out","",MessageSignedOut));
				}
				if(_apiSession!=null && _apiSession.IsOpen) {
					return System.Threading.Tasks.Task.FromResult(_apiSession);
				}
				if(_taskSessionAsync==null || _taskSessionAsync.IsCompleted || _generationAsync!=_generationSignIn) {
					long generation=_generationSignIn;
					_generationAsync=generation;
					_taskSessionAsync=System.Threading.Tasks.Task.Run(() => GetSession(generation));
					//Everybody may have given up before it fails.
					_taskSessionAsync.ContinueWith(x => _=x.Exception,CancellationToken.None,System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted
						|System.Threading.Tasks.TaskContinuationOptions.ExecuteSynchronously,System.Threading.Tasks.TaskScheduler.Default);
				}
				task=_taskSessionAsync;
			}
			return task.WaitAsync(cancellationToken);
		}

		///<summary>The refusal of a locked user, in the program's words. generation: the sign-in it was opened for, which waits from now on.</summary>
		private ApiUserLockedException NoteLocked(ApiException apiException,long generation) {
			TimeSpan timeSpan=TimeSpan.FromSeconds(apiException.RetryAfterSeconds??0);
			timeSpan=timeSpan<RefusedRetryInterval ? RefusedRetryInterval : timeSpan>LockedWaitMax ? LockedWaitMax : timeSpan;
			DateTimeOffset dateTimeUntil=_timeProvider.GetUtcNow()+timeSpan;
			lock(_lock) {
				if(generation==_generationSignIn) {
					_dateTimeLockedUntil=dateTimeUntil;
				}
			}
			_actionLog("The OpenPMS API opens no session, for the user is locked; not asked again for "+(int)timeSpan.TotalSeconds+" seconds: "+apiException.ToLogLine());
			return MakeLocked(dateTimeUntil,apiException);
		}

		private ApiUserLockedException MakeLocked(DateTimeOffset dateTimeUntil,Exception? inner) {
			return new ApiUserLockedException(TimeZoneInfo.ConvertTime(dateTimeUntil,_timeProvider.LocalTimeZone),inner);
		}

		///<summary>Throws unless the ended session may be replaced now.</summary>
		private void CheckReopenLocked(ApiSession apiSessionEnded) {
			string operationId=ApiOperations.CreateAuthSession.OperationId;
			if(_isEndFinal || !apiSessionEnded.IsTimedOut) {
				throw new ApiException(operationId,401,"session_ended","",ApiSession.MessageEnded);
			}
			DateTimeOffset dateTimeNow=_timeProvider.GetUtcNow();
			if(!MayReopen(apiSessionEnded.EndReason,apiSessionEnded.DateTimeEnded,apiSessionEnded.IdleTimeout,_funcLastActivity(),dateTimeNow)) {
				throw apiSessionEnded.MakeEndedException(operationId);
			}
			if(_dateTimeReopenFailed!=null && dateTimeNow-_dateTimeReopenFailed.Value<ReopenRetryInterval) {
				throw apiSessionEnded.MakeEndedException(operationId);
			}
		}

		///<summary>MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.2): puts a new session, which funcOpen opens, in the place of this sign-in's open one, for what the API takes only
		///soon after a sign-in. The former one is returned: what still runs in it finishes or, once it is ended, goes on in the new one at its next call. Throws ApiException with the former
		///session still in its place.</summary>
		public ApiSession OpenAgain(Func<ApiSession> funcOpen,out ApiSession? apiSessionFormer) {
			long generation;
			lock(_lock) {
				EndIfOfAnotherUser();
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(_isOpening) {
					TimeSpan timeSpanWait=OpenWaitLimit-stopwatch.Elapsed;
					if(timeSpanWait<=TimeSpan.Zero) {
						throw new ApiUnavailableException(ApiOperations.CreateAuthSession.OperationId,MessageOpening);
					}
					Monitor.Wait(_lock,timeSpanWait);
				}
				if(_isEndFinal || (_apiSession!=null && !_apiSession.IsOpen && !_apiSession.IsTimedOut)) {
					throw new ApiException(ApiOperations.CreateAuthSession.OperationId,401,"session_ended","",ApiSession.MessageEnded);//ended early: final for the sign-in, here too
				}
				_isOpening=true;
				_threadIdOpening=Environment.CurrentManagedThreadId;
				generation=_generationSignIn;
			}
			ApiSession? apiSessionOpened=null;
			SystemCapabilities? systemCapabilities=null;
			ApiPracticeTime? apiPracticeTime=null;
			try {
				apiSessionOpened=funcOpen();
				systemCapabilities=GetCapabilitiesKept()??ReadCapabilities(apiSessionOpened);
				apiPracticeTime=GetPracticeTime()??ReadPracticeTime(systemCapabilities);//this can be the sign-in's first session: a password that must be changed
			}
			catch(ApiException ex) when(ex.Code==ApiUserLockedException.CODE_LOCKED_OUT) {
				throw NoteLocked(ex,generation);
			}
			finally {
				lock(_lock) {
					_isOpening=false;
					_threadIdOpening=0;
					Monitor.PulseAll(_lock);
				}
			}
			lock(_lock) {
				if(generation==_generationSignIn && IsOfUserSignedIn(apiSessionOpened)) {
					apiSessionFormer=_apiSession;
					TakeOfUser(apiSessionOpened);
					_apiSession=apiSessionOpened;
					_hashSetSessionNumsOpened.Add(apiSessionOpened.SessionNum);
					_systemCapabilities=systemCapabilities;
					_apiPracticeTime=apiPracticeTime??_apiPracticeTime;
					_dateTimeReopenFailed=null;
					_dateTimeLockedUntil=null;
					return apiSessionOpened;
				}
			}
			try {
				apiSessionOpened.Revoke();
			}
			catch(ApiException ex) {
				_actionLog("An extra OpenPMS API session could not be revoked; the API ends it by inactivity: "+ex.ToLogLine());
			}
			throw new ApiException(ApiOperations.CreateAuthSession.OperationId,0,"signed_out","",MessageSignedOut);
		}

		private SystemCapabilities? GetCapabilitiesKept() {
			lock(_lock) {
				return _systemCapabilities;
			}
		}

		private ApiSession OpenOutsideLock(long generation,ApiSession? apiSessionEnded) {
			ApiSession? apiSessionOpened=null;
			SystemCapabilities? systemCapabilities=null;
			ApiPracticeTime? apiPracticeTime=null;
			bool isDone=false;
			try {
				//API-2 (3.7.1): opened outside the lock, because opening is network I/O (up to the time-out against a server that is down) and log off
				//takes the lock on the UI thread. The sign-in generation says whether the user is still the one this session was opened for.
				apiSessionOpened=_funcOpen();
				//3.9: what the server serves, read once when the session opens, also outside the lock; null (logged) when it cannot be read.
				systemCapabilities=ReadCapabilities(apiSessionOpened);
				apiPracticeTime=ReadPracticeTime(systemCapabilities);
				isDone=true;
			}
			catch(ApiException ex) when(ex.Code==ApiUserLockedException.CODE_LOCKED_OUT) {
				throw NoteLocked(ex,generation);//for minutes, not final: whoever is at work stays signed in
			}
			catch(ApiException ex) when(apiSessionEnded!=null) {
				lock(_lock) {
					if(generation==_generationSignIn) {
						if(ex.Status>=400 && ex.Status<500) {
							//3.13: the API refused the new session (the user hidden, the certificate): final for the sign-in.
							_isEndFinal=true;
							_actionLog("The OpenPMS API refused a new session for the same sign-in after session "+apiSessionEnded.SessionNum
								+" timed out; it stays ended: "+ex.ToLogLine());
							throw new ApiException(ex.OperationId,401,"session_ended",ex.RequestId,ApiSession.MessageEnded,null,ex);
						}
						_dateTimeReopenFailed=_timeProvider.GetUtcNow();//no answer: tried again at a later call, not sooner than the interval
					}
				}
				throw;
			}
			finally {
				if(!isDone) {
					lock(_lock) {
						_isOpening=false;
						_threadIdOpening=0;
						Monitor.PulseAll(_lock);
					}
				}
			}
			ApiSession? apiSessionKept=null;
			lock(_lock) {
				_isOpening=false;
				_threadIdOpening=0;
				Monitor.PulseAll(_lock);
				if(generation==_generationSignIn && IsOfUserSignedIn(apiSessionOpened)) {
					if(_apiSession==null || !_apiSession.IsOpen) {
						TakeOfUser(apiSessionOpened);
						_apiSession=apiSessionOpened;
						_hashSetSessionNumsOpened.Add(apiSessionOpened.SessionNum);
						_systemCapabilities=systemCapabilities;
						_apiPracticeTime=apiPracticeTime??_apiPracticeTime;
						_dateTimeReopenFailed=null;
						_dateTimeLockedUntil=null;
						if(apiSessionEnded!=null) {
							_actionLog("The OpenPMS API session "+apiSessionEnded.SessionNum+" timed out ("+apiSessionEnded.EndReason+"); session "
								+apiSessionOpened.SessionNum+" opened for the same sign-in.");
						}
						return apiSessionOpened;
					}
					apiSessionKept=_apiSession;//another thread opened one meanwhile: that one is kept
				}
			}
			try {
				apiSessionOpened.Revoke();
			}
			catch(ApiException ex) {
				_actionLog("An extra OpenPMS API session could not be revoked; the API ends it by inactivity: "+ex.ToLogLine());
			}
			if(apiSessionKept==null) {
				throw new ApiException(ApiOperations.CreateAuthSession.OperationId,0,"signed_out","",MessageSignedOut);
			}
			return apiSessionKept;
		}

		///<summary>3.9: what the server serves, read once when the session opens; null (logged) when it cannot be read: the session still works. READS-L5: as it came with the session, if it did.
		///</summary>
		private SystemCapabilities? ReadCapabilities(ApiSession apiSession) {
			if(apiSession.CapabilitiesIssued!=null) {
				return apiSession.CapabilitiesIssued;
			}
			try {
				return apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value;
			}
			catch(ApiException ex) {
				_actionLog("The OpenPMS API's capabilities could not be read: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>Null (logged) when the server does not name the practice's zone, or Windows does not know the one it names.</summary>
		private ApiPracticeTime? ReadPracticeTime(SystemCapabilities? systemCapabilities) {
			ApiPracticeTime apiPracticeTime=ApiPracticeTime.FromName(systemCapabilities?.TimeZone);
			if(!apiPracticeTime.IsPracticeZone) {
				_actionLog("The OpenPMS API did not say in which time zone the practice is, or this computer does not know it; e-mail and claims go with this computer's.");
				return null;
			}
			return apiPracticeTime;
		}

		///<summary>The practice's time as this sign-in's session read it, also after the session timed out; null when no session was open yet or it is not known. Never sends anything.</summary>
		public ApiPracticeTime? GetPracticeTime() {
			lock(_lock) {
				return _apiPracticeTime;
			}
		}

		///<summary>The saves of this sign-in that got no answer, also after its session timed out or while the API is not there; null when it has opened none. Never sends anything.</summary>
		public Rows.ApiKeptSaves? GetKeptSaves() {
			lock(_lock) {
				return _apiSession==null || !IsOfUserSignedIn(_apiSession) ? null : _apiSession.KeptSaves;
			}
		}

		///<summary>By UserNum, in memory only and until the program closes: the saves that got no answer. The API keeps a key by its user for 24 hours, whatever the session.</summary>
		private readonly Dictionary<long,Rows.ApiKeptSaves> _dictKeptSaves=new Dictionary<long,Rows.ApiKeptSaves>();

		///<summary>Under the lock, for a session that takes its place: it goes on with what its own user's sessions before it have kept, also after a time-out and after the user logged off and on again, so that nothing is
		///saved twice. Another user's are never given to it.</summary>
		private void TakeOfUser(ApiSession apiSession) {
			if(_dictKeptSaves.TryGetValue(apiSession.UserNum,out Rows.ApiKeptSaves? apiKeptSaves)) {
				apiSession.TakeKeptSaves(apiKeptSaves);
			}
			else {
				_dictKeptSaves[apiSession.UserNum]=apiSession.KeptSaves;
			}
		}

		///<summary>The capabilities read when the sign-in's session opened, while it is open; null otherwise. Never sends anything.</summary>
		public SystemCapabilities? GetCapabilities() {
			lock(_lock) {
				if(_apiSession==null || !_apiSession.IsOpen || !IsOfUserSignedIn(_apiSession)) {
					return null;
				}
				return _systemCapabilities;
			}
		}

		///<summary>The sign-in's event stream, made (not started) by funcCreate(generation) once the session is open and its capabilities list
		///streamEvents; null otherwise. Kept through a reopen (it opens through the sign-in's current session), ended with the sign-in. Never sends
		///anything.</summary>
		public ApiEventStream? GetEvents(Func<long,ApiEventStream> funcCreate) {
			lock(_lock) {
				if(_apiSession==null || !_apiSession.IsOpen || !IsOfUserSignedIn(_apiSession) || !ApiEventStream.IsServed(_systemCapabilities)) {
					return null;
				}
				if(_apiEventStream==null) {
					_apiEventStream=funcCreate(_generationSignIn);
				}
				return _apiEventStream;
			}
		}

		///<summary>READS-L5: the sign-in's event stream, made (not started) by funcCreate(generation) as soon as somebody is signed in, before the session is open: it opens through the sign-in's
		///session and tries again until that is there, so an API that is down at the start leaves no sign-in without a stream. For a program that reads through the API, which needs the stream anyway;
		///null when nobody is signed in. Kept and ended as GetEvents'. Never sends anything.</summary>
		public ApiEventStream? GetEventsBeforeSession(Func<long,ApiEventStream> funcCreate) {
			lock(_lock) {
				EndIfOfAnotherUser();
				if(_funcGetUserNum!=null && _userNumSignIn==0) {
					return null;
				}
				return _apiEventStream??=funcCreate(_generationSignIn);
			}
		}

		///<summary>Ends the sign-in (log off, user switch, exit): forgets its session, capabilities and stream and moves the generation on, so nothing
		///opened for it is kept. Returns the session and the stream for the caller to sign out and stop. Never sends anything.</summary>
		public ApiSession? EndSignIn(out ApiEventStream? apiEventStream) {
			lock(_lock) {
				return EndSignInLocked(out apiEventStream);
			}
		}

		private ApiSession? EndSignInLocked(out ApiEventStream? apiEventStream) {
			ApiSession? apiSession=_apiSession;
			apiEventStream=_apiEventStream;
			_apiSession=null;
			_systemCapabilities=null;
			_apiPracticeTime=null;
			_apiEventStream=null;
			_isEndFinal=false;
			_dateTimeReopenFailed=null;
			_dateTimeLockedUntil=null;
			_userNumSignIn=0;
			_generationSignIn++;
			Monitor.PulseAll(_lock);
			return apiSession;
		}
	}
}
