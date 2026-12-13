// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): one event stream per sign-in, for every area. Subscribers register a type pattern
// and callbacks; the stream asks for the union of their patterns, keeps the last EventNum in memory and resumes with Last-Event-ID after a drop
// (the API keeps 7 days; "reset" when older: every subscriber reads again what it shows), reconnects after 1, 2, 5, 10, 30, then every 60 seconds,
// and is closed while the user is inactive (the API mode's idle rule: nothing keeps an idle session alive), reopened at the next input. Events go
// to each subscriber in order and coalesced (a burst is one batch), through the subscriber's own invoker (the UI thread when it asks). The timers
// and every Refresh stay as the fallback. No static state: the program keeps the sign-in's stream with its session (ApiConnection).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Api {
	using Task=System.Threading.Tasks.Task;

	public enum ApiEventStreamState {
		///<summary>Not started, or stopped (log off, exit, the session ended).</summary>
		Off,
		Connected,
		///<summary>Started but not connected now (Why says why): connecting, the API down, the user inactive.</summary>
		NotConnected,
	}

	///<summary>The stream's timings. The defaults are the design's; tests make them short.</summary>
	public sealed class ApiEventStreamOptions {
		///<summary>Three keepalives (every 15 seconds) missed: the connection is dead.</summary>
		public TimeSpan ReadTimeout { get; set; }=TimeSpan.FromSeconds(45);
		///<summary>The waits before each reconnect; the last repeats.</summary>
		public IReadOnlyList<TimeSpan> ListBackoff { get; set; }=new[] { 1,2,5,10,30,60 }.Select(x => TimeSpan.FromSeconds(x)).ToList();
		///<summary>How often an inactive user is looked at again while the stream is closed.</summary>
		public TimeSpan IdleCheck { get; set; }=TimeSpan.FromSeconds(5);
	}

	///<summary>One subscriber: its pattern, its callbacks and its invoker. Dispose to unsubscribe.</summary>
	public sealed class ApiEventSubscription:IDisposable {
		private readonly object _lock=new object();
		private readonly ApiEventStream _apiEventStream;
		private readonly Action<IReadOnlyList<ApiEvent>> _actionEvents;
		private readonly Action? _actionReread;
		private readonly Action<Action> _actionInvoke;
		private readonly Action<string> _actionLog;
		private readonly List<ApiEvent> _listPending=new List<ApiEvent>();
		private bool _isRereadPending;
		private bool _isScheduled;
		private bool _isDisposed;

		public string Pattern { get; }

		internal ApiEventSubscription(ApiEventStream apiEventStream,string pattern,Action<IReadOnlyList<ApiEvent>> actionEvents,Action? actionReread,
			Action<Action> actionInvoke,Action<string> actionLog)
		{
			_apiEventStream=apiEventStream;
			Pattern=pattern;
			_actionEvents=actionEvents;
			_actionReread=actionReread;
			_actionInvoke=actionInvoke;
			_actionLog=actionLog;
		}

		internal void Add(ApiEvent apiEvent) {
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_listPending.Add(apiEvent);
			}
			Schedule();
		}

		///<summary>Read again what it shows (a reset, or a connect when the subscriber asked for one): the events pending are dropped with it.</summary>
		internal void Reread() {
			if(_actionReread==null) {
				return;
			}
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_listPending.Clear();
				_isRereadPending=true;
			}
			Schedule();
		}

		///<summary>One delivery at a time per subscriber, in order: what arrives meanwhile is coalesced into the next batch.</summary>
		private void Schedule() {
			lock(_lock) {
				if(_isScheduled) {
					return;
				}
				_isScheduled=true;
			}
			try {
				_actionInvoke(Deliver);
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				//The subscriber's window closed meanwhile.
				lock(_lock) {
					_isScheduled=false;
				}
				_actionLog("Events: a subscriber ("+Pattern+") could not be called: "+ex.GetType().Name);
			}
		}

		private void Deliver() {
			while(true) {
				List<ApiEvent> listBatch;
				bool isReread;
				lock(_lock) {
					if(_isDisposed || (_listPending.Count==0 && !_isRereadPending)) {
						_isScheduled=false;
						return;
					}
					listBatch=_listPending.ToList();
					_listPending.Clear();
					isReread=_isRereadPending;
					_isRereadPending=false;
				}
				try {
					if(isReread) {
						_actionReread?.Invoke();
					}
					else {
						_actionEvents(listBatch);
					}
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_actionLog("Events: a subscriber ("+Pattern+") failed: "+ex.GetType().Name);
				}
			}
		}

		public void Dispose() {
			lock(_lock) {
				_isDisposed=true;
				_listPending.Clear();
			}
			_apiEventStream.Remove(this);
		}
	}

	///<summary>The sign-in's event stream (GET /events). Start it once the API serves streamEvents; Dispose it at log off, user switch and exit.
	///</summary>
	public sealed class ApiEventStream:IDisposable {
		public const string OperationId="streamEvents";
		public const string WhyInactive="The user is inactive; the stream is reopened at the next input.";
		private readonly object _lock=new object();
		private readonly Func<string,string,TimeSpan,bool,CancellationToken,Task<ApiEventConnection>> _funcOpen;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly ApiEventStreamOptions _apiEventStreamOptions;
		private readonly List<ApiEventSubscription> _listSubscriptions=new List<ApiEventSubscription>();
		private CancellationTokenSource? _cancellationTokenSource;
		private Task? _taskLoop;
		private Func<bool> _funcIsActive=() => true;
		private long _eventNumLast;
		private ApiEventStreamState _apiEventStreamState=ApiEventStreamState.Off;
		private string _why="";
		private string _typesConnected="";
		private CancellationTokenSource? _cancellationTokenSourceConnection;
		private readonly List<ApiEventSubscription> _listRereadOnConnect=new List<ApiEventSubscription>();
		///<summary>Set once Dispose ran: the state stays Off.</summary>
		private bool _isStopped;
		///<summary>The current attempt got as far as an open stream (the next wait starts again from the first).</summary>
		private bool _isConnectedThisAttempt;
		///<summary>The next open follows the user's input (the first open, or the reopen after the user was inactive): it counts as the session's
		///activity. Every other open (after a drop, the API closing the stream, a subscriber's new pattern) is made without input and is sent as
		///background (Openpms-Background: true), so a reconnect never keeps an idle session open. Only the loop's task uses it.</summary>
		private bool _isNextOpenOnInput=true;

		///<summary>funcOpen(types,lastEventId,readTimeout,isBackground,cancellationToken) opens the stream (ApiSession.OpenEventStreamAsync: the
		///session's token, a 401 refreshed once; isBackground: not counted as the session's activity); it throws ApiException when the API refuses.
		///</summary>
		public ApiEventStream(Func<string,string,TimeSpan,bool,CancellationToken,Task<ApiEventConnection>> funcOpen,TimeProvider timeProvider,
			Action<string>? actionLog=null,ApiEventStreamOptions? apiEventStreamOptions=null)
		{
			_funcOpen=funcOpen;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
			_apiEventStreamOptions=apiEventStreamOptions??new ApiEventStreamOptions();
		}

		///<summary>Called (on the stream's thread) when the state changes: the state and why it is not connected ("" when it is).</summary>
		public event Action<ApiEventStreamState,string>? StateChanged;

		public ApiEventStreamState State {
			get {
				lock(_lock) {
					return _apiEventStreamState;
				}
			}
		}

		///<summary>Why the stream is not connected; "" while it is.</summary>
		public string Why {
			get {
				lock(_lock) {
					return _why;
				}
			}
		}

		public bool IsConnected {
			get {
				return State==ApiEventStreamState.Connected;
			}
		}

		///<summary>The last EventNum received (0: none yet), sent as Last-Event-ID when the stream reconnects.</summary>
		public long EventNumLast {
			get {
				lock(_lock) {
					return _eventNumLast;
				}
			}
		}

		///<summary>Registers a subscriber for pattern (a type, or a family ending in ".*"). actionEvents gets the events in order, coalesced;
		///actionReread (null: none) is called after a reset, and on every connect when isRereadOnConnect (a subscriber that catches up then).
		///actionInvoke runs a delivery: Control.BeginInvoke for the UI thread; null runs it on the thread pool. A pattern the open stream does not ask
		///for reconnects it (with Last-Event-ID) asking for it too.</summary>
		public ApiEventSubscription Subscribe(string pattern,Action<IReadOnlyList<ApiEvent>> actionEvents,Action? actionReread=null,
			Action<Action>? actionInvoke=null,bool isRereadOnConnect=false)
		{
			if(!ApiEventParser.IsPattern(pattern)) {
				throw new ArgumentException("Not an event type or family: "+pattern,nameof(pattern));
			}
			ApiEventSubscription apiEventSubscription=new ApiEventSubscription(this,pattern,actionEvents,actionReread,
				actionInvoke??(x => Task.Run(x)),_actionLog);
			CancellationTokenSource? cancellationTokenSourceConnection=null;
			lock(_lock) {
				_listSubscriptions.Add(apiEventSubscription);
				if(isRereadOnConnect) {
					_listRereadOnConnect.Add(apiEventSubscription);
				}
				if(_cancellationTokenSourceConnection!=null && GetTypesLocked()!=_typesConnected) {
					cancellationTokenSourceConnection=_cancellationTokenSourceConnection;
				}
			}
			cancellationTokenSourceConnection?.Cancel();//reconnects at once, asking for the new pattern too
			return apiEventSubscription;
		}

		internal void Remove(ApiEventSubscription apiEventSubscription) {
			lock(_lock) {
				_listSubscriptions.Remove(apiEventSubscription);
				_listRereadOnConnect.Remove(apiEventSubscription);
			}
		}

		///<summary>The Types asked for: every subscriber's pattern, sorted, comma separated ("" with none).</summary>
		public string GetTypes() {
			lock(_lock) {
				return GetTypesLocked();
			}
		}

		private string GetTypesLocked() {
			return string.Join(",",_listSubscriptions.Select(x => x.Pattern).Distinct(StringComparer.Ordinal).OrderBy(x => x,StringComparer.Ordinal));
		}

		///<summary>Starts the stream on a background task. funcIsActive: whether the user is active (the API mode's idle rule); the stream is closed
		///while it is false and reopened when it is true again. Nothing when already started or after Dispose.</summary>
		public void Start(Func<bool> funcIsActive) {
			lock(_lock) {
				if(_cancellationTokenSource!=null || _isStopped) {
					return;
				}
				_funcIsActive=funcIsActive;
				_cancellationTokenSource=new CancellationTokenSource();
				CancellationToken cancellationToken=_cancellationTokenSource.Token;
				_taskLoop=Task.Run(() => RunAsync(cancellationToken));
			}
		}

		///<summary>Stops the stream (log off, user switch, exit): its connection is closed and its task ends on its own (never waited for, so the UI
		///thread is not blocked); the subscribers get nothing more.</summary>
		public void Dispose() {
			CancellationTokenSource? cancellationTokenSource;
			lock(_lock) {
				cancellationTokenSource=_cancellationTokenSource;
				_cancellationTokenSource=null;
				_taskLoop=null;
				_isStopped=true;
				_apiEventStreamState=ApiEventStreamState.Off;
				_why="";
			}
			cancellationTokenSource?.Cancel();
			cancellationTokenSource?.Dispose();
		}

		private async Task RunAsync(CancellationToken cancellationToken) {
			int indexBackoff=0;
			while(!cancellationToken.IsCancellationRequested) {
				if(!IsActive()) {
					SetState(ApiEventStreamState.NotConnected,WhyInactive);
					_isNextOpenOnInput=true;//the next open is the one at the user's next input
					if(!await DelayAsync(_apiEventStreamOptions.IdleCheck,cancellationToken).ConfigureAwait(false)) {
						break;
					}
					continue;
				}
				string types=GetTypes();
				if(types=="") {
					SetState(ApiEventStreamState.NotConnected,"Nothing subscribes to the OpenPMS API's events.");
					if(!await DelayAsync(_apiEventStreamOptions.IdleCheck,cancellationToken).ConfigureAwait(false)) {
						break;
					}
					continue;
				}
				bool isReconnectAtOnce=false;
				_isConnectedThisAttempt=false;
				bool isBackground=!_isNextOpenOnInput;
				_isNextOpenOnInput=false;
				try {
					isReconnectAtOnce=await ReadStreamAsync(types,isBackground,cancellationToken).ConfigureAwait(false);
				}
				catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {
					break;
				}
				catch(ApiException ex) when(ex.Status==401 && ApiSession.IsTimedOutException(ex)) {
					//API-RECONNECT (openpms-api-mode.md 3.13): the session timed out; the next open goes through the sign-in's session, which is
					//opened again once the user has used the program since. Until then the stream waits, as after a drop.
					SetState(ApiEventStreamState.NotConnected,ex.Message);
					_isNextOpenOnInput=true;
				}
				catch(ApiException ex) when(ex.Status==401) {
					//The session ended early (revoked, signed out elsewhere): no stream for this sign-in any more.
					SetState(ApiEventStreamState.Off,ex.Message);
					_actionLog("Events: the stream stopped: "+ex.ToLogLine());
					return;
				}
				catch(ApiException ex) {
					SetState(ApiEventStreamState.NotConnected,ex.Message);
				}
				catch(ApiEventStreamException ex) {
					_actionLog("Events: "+ex.Message);
					SetState(ApiEventStreamState.NotConnected,ex.Message);
				}
				catch(Exception ex) when(ex is IOException || ex is HttpRequestException || ex is ObjectDisposedException || ex is OperationCanceledException) {
					_actionLog("Events: the connection dropped: "+ex.GetType().Name);
					SetState(ApiEventStreamState.NotConnected,"The connection to the OpenPMS API's event stream dropped.");
				}
				if(_isConnectedThisAttempt) {
					indexBackoff=0;//it was connected: a drop waits the first wait again
				}
				if(isReconnectAtOnce || cancellationToken.IsCancellationRequested) {
					continue;
				}
				TimeSpan timeSpanWait=GetBackoff(indexBackoff);
				indexBackoff++;
				if(!await DelayAsync(timeSpanWait,cancellationToken).ConfigureAwait(false)) {
					break;
				}
			}
		}

		///<summary>The wait before reconnect number index (0 first): the design's 1, 2, 5, 10, 30, then the last again.</summary>
		public TimeSpan GetBackoff(int index) {
			IReadOnlyList<TimeSpan> listBackoff=_apiEventStreamOptions.ListBackoff;
			return listBackoff[Math.Min(index,listBackoff.Count-1)];
		}

		///<summary>One connection: open, read events until it ends. True when the loop goes on at once (a subscriber's new pattern: reconnect now;
		///the user inactive: the loop waits for input), false when the API closed the stream (reconnect after the first wait).</summary>
		private async Task<bool> ReadStreamAsync(string types,bool isBackground,CancellationToken cancellationToken) {
			string lastEventId;
			lock(_lock) {
				lastEventId=_eventNumLast>0 ? _eventNumLast.ToString(CultureInfo.InvariantCulture) : "";
			}
			using CancellationTokenSource cancellationTokenSourceConnection=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			using ApiEventConnection apiEventConnection=await _funcOpen(types,lastEventId,_apiEventStreamOptions.ReadTimeout,isBackground,cancellationTokenSourceConnection.Token)
				.ConfigureAwait(false);
			List<ApiEventSubscription> listRereadOnConnect;
			lock(_lock) {
				if(GetTypesLocked()!=types) {
					return true;//a subscriber came or went while it opened: open again with its pattern
				}
				_typesConnected=types;
				_cancellationTokenSourceConnection=cancellationTokenSourceConnection;
				listRereadOnConnect=_listRereadOnConnect.ToList();
			}
			//The user going idle closes the stream within IdleCheck, also when nothing arrives.
			using ITimer timerIdle=_timeProvider.CreateTimer(x => CancelIfInactive(cancellationTokenSourceConnection),null,
				_apiEventStreamOptions.IdleCheck,_apiEventStreamOptions.IdleCheck);
			_isConnectedThisAttempt=true;
			SetState(ApiEventStreamState.Connected,"");
			foreach(ApiEventSubscription apiEventSubscription in listRereadOnConnect) {
				apiEventSubscription.Reread();//a catch-up on every connect, for the subscribers that asked for it
			}
			ApiEventParser apiEventParser=new ApiEventParser();
			try {
				while(true) {
					string? line;
					try {
						line=await apiEventConnection.ReadLineAsync(cancellationTokenSourceConnection.Token).ConfigureAwait(false);
					}
					catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested) {
						//Closed for the user's idleness (the loop waits for input), or for a pattern this connection does not have (open again now).
						if(!IsActive()) {
							SetState(ApiEventStreamState.NotConnected,WhyInactive);
						}
						return true;
					}
					if(line==null) {
						SetState(ApiEventStreamState.NotConnected,"The OpenPMS API closed the event stream.");
						return false;//the API closed it (its token expired, a fifth stream opened): reconnect after the first wait
					}
					ApiEvent? apiEvent=apiEventParser.ReadLine(line,out bool isReset);
					if(isReset) {
						_actionLog("Events: reset (the last event was older than the API keeps); every subscriber reads again.");
						foreach(ApiEventSubscription apiEventSubscription in GetSubscriptions()) {
							apiEventSubscription.Reread();
						}
					}
					if(apiEvent!=null) {
						Dispatch(apiEvent);
					}
					if(!IsActive()) {
						SetState(ApiEventStreamState.NotConnected,WhyInactive);
						return true;//closed while idle; the loop waits for the next input
					}
				}
			}
			finally {
				lock(_lock) {
					_cancellationTokenSourceConnection=null;
					_typesConnected="";
				}
			}
		}

		private void CancelIfInactive(CancellationTokenSource cancellationTokenSourceConnection) {
			if(IsActive()) {
				return;
			}
			try {
				cancellationTokenSourceConnection.Cancel();
			}
			catch(ObjectDisposedException) {
				//The connection ended meanwhile.
			}
		}

		///<summary>Whether the API serves the stream (its capabilities list streamEvents); the program starts it only then.</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsServed(systemCapabilities,new[] { OperationId });
		}

		private void Dispatch(ApiEvent apiEvent) {
			lock(_lock) {
				if(apiEvent.EventNum>_eventNumLast) {
					_eventNumLast=apiEvent.EventNum;
				}
			}
			foreach(ApiEventSubscription apiEventSubscription in GetSubscriptions()) {
				if(ApiEventParser.IsMatch(apiEventSubscription.Pattern,apiEvent.Type)) {
					apiEventSubscription.Add(apiEvent);
				}
			}
		}

		private List<ApiEventSubscription> GetSubscriptions() {
			lock(_lock) {
				return _listSubscriptions.ToList();
			}
		}

		private bool IsActive() {
			try {
				return _funcIsActive();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Events: the user's activity could not be read: "+ex.GetType().Name);
				return true;
			}
		}

		///<summary>Waits on the TimeProvider; false when the stream was stopped meanwhile.</summary>
		private async Task<bool> DelayAsync(TimeSpan timeSpan,CancellationToken cancellationToken) {
			try {
				await Task.Delay(timeSpan,_timeProvider,cancellationToken).ConfigureAwait(false);
				return true;
			}
			catch(OperationCanceledException) {
				return false;
			}
		}

		private void SetState(ApiEventStreamState apiEventStreamState,string why) {
			lock(_lock) {
				if(_isStopped || (_apiEventStreamState==apiEventStreamState && _why==why)) {
					return;
				}
				_apiEventStreamState=apiEventStreamState;
				_why=why;
			}
			try {
				StateChanged?.Invoke(apiEventStreamState,why);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Events: a state subscriber failed: "+ex.GetType().Name);
			}
		}
	}
}
