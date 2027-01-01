// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): one event stream per sign-in, for every area. Subscribers register a type pattern
// and callbacks; the stream asks for the union of their patterns, keeps the last EventNum in memory and resumes with Last-Event-ID after a drop
// (the API keeps 7 days; "reset" when older: every subscriber reads again what it shows), reconnects after 1, 2, 5, 10, 30, then every 60 seconds,
// and is closed while the user is inactive (the API mode's idle rule: nothing keeps an idle session alive), reopened at the next input. Events go
// to each subscriber in order and coalesced (a burst is one batch), through the subscriber's own invoker (the UI thread when it asks). The timers
// and every Refresh stay as the fallback. No static state: the program keeps the sign-in's stream with its session (ApiConnection).
// API-READS, piece G4 (docs/specs/api-reads.md, sections 4.3 and 4.4): where the API has the feature Position, the stream is followed by number. It asks for every type, hears "up to N"
// every 5 seconds, goes on from the last such number, notices a cut after 15 seconds, and tells the open screens (IApiEventFollower) what they must have.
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
		///<summary>With Position: three lines "up to N" (every 5 seconds) missed, or a number that somebody has to have not reached for so long: the
		///connection counts as cut.</summary>
		public TimeSpan SignsTimeout { get; set; }=TimeSpan.FromSeconds(15);
	}

	///<summary>What the stream asks for when it opens.</summary>
	public sealed class ApiEventStreamRequest {
		///<summary>The types, comma separated; "" for all.</summary>
		public string Types { get; set; }="";
		///<summary>The number to go on from; "" for none.</summary>
		public string LastEventId { get; set; }="";
		///<summary>The series of LastEventId; "" when it is not known.</summary>
		public string Series { get; set; }="";
		///<summary>Ask for "up to N". Only where the API has the feature.</summary>
		public bool IsPosition { get; set; }
		public TimeSpan ReadTimeout { get; set; }
		///<summary>Nobody's input opens it: it does not keep an idle session open.</summary>
		public bool IsBackground { get; set; }
	}

	public enum ApiEventNewsKind {
		///<summary>An event (Event), in the series Series.</summary>
		Event,
		///<summary>"Up to N": nothing is missing. Comes every 5 seconds.</summary>
		Position,
		///<summary>The events are followed from another number on; a screen that shows less may miss something (ApiEventStream.History).</summary>
		Gap,
		///<summary>Events were lost.</summary>
		Lost,
		///<summary>The API's numbers begin again: Series is the new one.</summary>
		SeriesNew,
		///<summary>The stream is open again.</summary>
		Connected,
		///<summary>Somebody uses the computer again.</summary>
		UserBack,
		///<summary>The user's permissions or clinics changed.</summary>
		Rights,
		///<summary>Preferences changed (their names).</summary>
		Preferences
	}

	public sealed class ApiEventNews {
		public ApiEventNewsKind Kind { get; }
		public ApiEvent? Event { get; }
		public string Series { get; }
		public IReadOnlyCollection<string> Preferences { get; }

		public ApiEventNews(ApiEventNewsKind kind,ApiEvent? apiEvent=null,string series="",IReadOnlyCollection<string>? preferences=null) {
			Kind=kind;
			Event=apiEvent;
			Series=series;
			Preferences=preferences??Array.Empty<string>();
		}
	}

	///<summary>An open screen, or a list in memory, that follows the stream by number.</summary>
	public interface IApiEventFollower {
		///<summary>What it certainly shows; null before its first answer.</summary>
		ApiAsOf? Shows { get; }
		///<summary>What it has to show.</summary>
		ApiAsOf? MustHave { get; }
		///<summary>Called on the stream's thread, for each event and for each follower: it only looks and notes. Reading and drawing are done elsewhere.</summary>
		void Hear(ApiEventNews apiEventNews);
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
		private readonly Func<ApiEventStreamRequest,CancellationToken,Task<ApiEventConnection>> _funcOpen;
		///<summary>The API has the feature Position: the stream is followed by number.</summary>
		private readonly bool _isPosition;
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
		///<summary>What is disposed with the stream.</summary>
		private readonly List<IDisposable> _listEndTogether=new List<IDisposable>();
		///<summary>The current attempt got as far as an open stream (the next wait starts again from the first).</summary>
		private bool _isConnectedThisAttempt;
		///<summary>The next open follows the user's input (the first open, or the reopen after the user was inactive): it counts as the session's
		///activity. Every other open (after a drop, the API closing the stream, a subscriber's new pattern) is made without input and is sent as
		///background (Openpms-Background: true), so a reconnect never keeps an idle session open. Only the loop's task uses it.</summary>
		private bool _isNextOpenOnInput=true;
		///<summary>The API refused to open a session for the user (not a refusal of the stream): asking again each second would only be a loop of refused sign-ins. Only the loop's task uses it.
		///</summary>
		private bool _isSessionRefused;
		private readonly List<IApiEventFollower> _listFollowers=new List<IApiEventFollower>();
		///<summary>"Up to N" of the last such line: what the stream goes on from. Not the highest event: a lower one may still have been on its way.</summary>
		private long _eventNumPosition;
		///<summary>Told of the API's time by each "up to N"; the program's own is told by every answer as well.</summary>
		private readonly ApiServerClock _apiServerClock;
		private bool _isOpenedBefore;
		///<summary>The attempt that is opening or reading, and the wait before the next one: ComputerWoke ends either.</summary>
		private CancellationTokenSource? _cancellationTokenSourceAttempt;
		private CancellationTokenSource? _cancellationTokenSourceDelay;
		private bool _isWakeAsked;
		private volatile bool _isWaitingForInput;
		///<summary>Only the loop's task uses these: since when there is no connection that has shown to be good; a number that "up to N" has not reached, and since when.</summary>
		private long? _timestampLost;
		private long _eventNumAwaited;
		private long _timestampAwaited;

		///<summary>funcOpen(types,lastEventId,readTimeout,isBackground,cancellationToken) opens the stream (ApiSession.OpenEventStreamAsync: the
		///session's token, a 401 refreshed once; isBackground: not counted as the session's activity); it throws ApiException when the API refuses.
		///</summary>
		public ApiEventStream(Func<string,string,TimeSpan,bool,CancellationToken,Task<ApiEventConnection>> funcOpen,TimeProvider timeProvider,
			Action<string>? actionLog=null,ApiEventStreamOptions? apiEventStreamOptions=null)
			:this((x,cancellationToken) => funcOpen(x.Types,x.LastEventId,x.ReadTimeout,x.IsBackground,cancellationToken),timeProvider,isPosition:false,actionLog,
				apiEventStreamOptions)
		{
		}

		///<summary>funcOpen: ApiSession.OpenEventsAsync. isPosition: IsPositionServed.</summary>
		public ApiEventStream(Func<ApiEventStreamRequest,CancellationToken,Task<ApiEventConnection>> funcOpen,TimeProvider timeProvider,bool isPosition,
			Action<string>? actionLog=null,ApiEventStreamOptions? apiEventStreamOptions=null,ApiServerClock? apiServerClock=null)
		{
			_funcOpen=funcOpen;
			_isPosition=isPosition;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
			_apiEventStreamOptions=apiEventStreamOptions??new ApiEventStreamOptions();
			_apiServerClock=apiServerClock??new ApiServerClock(timeProvider);
		}

		///<summary>Called (on the stream's thread) when the state changes: the state and why it is not connected ("" when it is).</summary>
		public event Action<ApiEventStreamState,string>? StateChanged;

		///<summary>READS-ASOF: until when one of the screens is known to be right is worth a word, or no longer (ApiScreenRefresh.ShownAsOf). On any thread.</summary>
		public event Action? ScreenAsOfChanged;

		internal void TellScreenAsOf() {
			try {
				ScreenAsOfChanged?.Invoke();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Events: a subscriber of the screens failed: "+ex.GetType().Name);
			}
		}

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

		///<summary>The events that an open screen may still need. Empty where the API has no "up to N".</summary>
		public ApiEventHistory History { get; }=new ApiEventHistory();

		///<summary>Now by the API's clock, as "up to N" says it every 5 seconds; by this computer's before the first.</summary>
		public DateTimeOffset GetNow() {
			return _apiServerClock.GetNow()??_timeProvider.GetUtcNow();
		}

		///<summary>Whether somebody uses the computer. While nobody does, the stream is closed and no screen asks by itself.</summary>
		public bool IsUserActive {
			get {
				return IsActive();
			}
		}

		///<summary>The last EventNum received (0: none yet), sent as Last-Event-ID when the stream reconnects; with "up to N", that number is sent.</summary>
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
				if(!_isPosition && _cancellationTokenSourceConnection!=null && GetTypesLocked()!=_typesConnected) {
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

		///<summary>From now on follower hears what the stream says, until Unfollow. A screen follows first and then asks for its answer, so nothing falls between the two.</summary>
		public void Follow(IApiEventFollower follower) {
			lock(_lock) {
				_listFollowers.Add(follower);
			}
		}

		public int CountFollowers => GetFollowers().Count;

		public void Unfollow(IApiEventFollower follower) {
			lock(_lock) {
				_listFollowers.Remove(follower);
			}
		}

		///<summary>The computer slept. The connection is most likely dead: a new one is opened at once, with the last number.</summary>
		public void ComputerWoke() {
			CancellationTokenSource?[] arraySources;
			lock(_lock) {
				_isWakeAsked=true;
				arraySources=new[] { _cancellationTokenSourceAttempt,_cancellationTokenSourceDelay };
			}
			foreach(CancellationTokenSource? cancellationTokenSource in arraySources) {
				Cancel(cancellationTokenSource);
			}
		}

		///<summary>An input of the user. Costs nothing while the stream is open; after a pause in which it was closed, the screens ask and it opens at once instead of within IdleCheck.</summary>
		public void NoteInput() {
			if(!_isWaitingForInput) {
				return;
			}
			CancellationTokenSource? cancellationTokenSource;
			lock(_lock) {
				_isWakeAsked=true;
				cancellationTokenSource=_cancellationTokenSourceDelay;
			}
			Cancel(cancellationTokenSource);
		}

		///<summary>The user's permissions or clinics changed: whoever keeps the lists in memory that depend on the user knows it by their events.</summary>
		public void NoteRightsChanged() {
			Tell(new ApiEventNews(ApiEventNewsKind.Rights));
		}

		///<summary>These preferences have another value than before (an event names a preference by its key only).</summary>
		public void NotePreferencesChanged(IReadOnlyCollection<string> names) {
			Tell(new ApiEventNews(ApiEventNewsKind.Preferences,preferences:names));
		}

		private static void Cancel(CancellationTokenSource? cancellationTokenSource) {
			try {
				cancellationTokenSource?.Cancel();
			}
			catch(ObjectDisposedException) {
				//It ended meanwhile.
			}
		}

		private void Tell(ApiEventNews apiEventNews) {
			foreach(IApiEventFollower follower in GetFollowers()) {
				try {
					follower.Hear(apiEventNews);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_actionLog("Events: a screen could not take "+apiEventNews.Kind+": "+ex.GetType().Name);
				}
			}
		}

		private List<IApiEventFollower> GetFollowers() {
			lock(_lock) {
				return _listFollowers.ToList();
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

		///<summary>Disposes disposable when the stream ends; now, when it has ended.</summary>
		public void EndTogether(IDisposable disposable) {
			lock(_lock) {
				if(!_isStopped) {
					_listEndTogether.Add(disposable);
					return;
				}
			}
			disposable.Dispose();
		}

		///<summary>Stops the stream (log off, user switch, exit): its connection is closed and its task ends on its own (never waited for, so the UI
		///thread is not blocked); the subscribers get nothing more.</summary>
		public void Dispose() {
			CancellationTokenSource? cancellationTokenSource;
			List<IDisposable> listEndTogether;
			lock(_lock) {
				listEndTogether=_listEndTogether.ToList();
				_listEndTogether.Clear();
				cancellationTokenSource=_cancellationTokenSource;
				_cancellationTokenSource=null;
				_taskLoop=null;
				_isStopped=true;
				_apiEventStreamState=ApiEventStreamState.Off;
				_why="";
			}
			cancellationTokenSource?.Cancel();
			cancellationTokenSource?.Dispose();
			listEndTogether.ForEach(x => x.Dispose());
		}

		private async Task RunAsync(CancellationToken cancellationToken) {
			int indexBackoff=0;
			while(!cancellationToken.IsCancellationRequested) {
				if(!IsActive()) {
					SetState(ApiEventStreamState.NotConnected,WhyInactive);
					_isNextOpenOnInput=true;//the next open is the one at the user's next input
					_timestampLost=null;
					_isWaitingForInput=true;
					if(!await DelayAsync(_apiEventStreamOptions.IdleCheck,cancellationToken).ConfigureAwait(false)) {
						break;
					}
					continue;
				}
				if(_isWaitingForInput) {
					_isWaitingForInput=false;
					Tell(new ApiEventNews(ApiEventNewsKind.UserBack));//the open screens ask first; the stream follows
				}
				string types=GetTypes();
				if(!_isPosition && types=="" && GetFollowers().Count==0) {//followed by number it is open before the first screen asks
					SetState(ApiEventStreamState.NotConnected,"Nothing subscribes to the OpenPMS API's events.");
					if(!await DelayAsync(_apiEventStreamOptions.IdleCheck,cancellationToken).ConfigureAwait(false)) {
						break;
					}
					continue;
				}
				bool isReconnectAtOnce=false;
				using CancellationTokenSource cancellationTokenSourceAttempt=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
				lock(_lock) {
					_isWakeAsked=false;
					_cancellationTokenSourceAttempt=cancellationTokenSourceAttempt;
				}
				_isConnectedThisAttempt=false;
				_isSessionRefused=false;
				bool isBackground=!_isNextOpenOnInput;
				_isNextOpenOnInput=false;
				try {
					isReconnectAtOnce=await ReadStreamAsync(_isPosition ? "" : types,isBackground,cancellationTokenSourceAttempt,cancellationToken).ConfigureAwait(false);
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
				catch(ApiException ex) when(ex.Status==0 && ex.Code=="signed_out") {
					SetState(ApiEventStreamState.Off,"");//READS-L5: opened before the session (ApiSignInSession.GetEventsBeforeSession), and its user left meanwhile
					return;
				}
				catch(ApiException ex) {
					_isSessionRefused=ex.OperationId==ApiOperations.CreateAuthSession.OperationId && ((ex.Status>=400 && ex.Status<500) || ex is ApiConfigurationException);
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
				TimeSpan timeSpanWait;
				if(_isPosition) {
					timeSpanWait=_timestampLost==null ? TimeSpan.Zero : GetWaitAfterCut(_timeProvider.GetElapsedTime(_timestampLost.Value));
					_timestampLost??=_timeProvider.GetTimestamp();
				}
				else {
					timeSpanWait=GetBackoff(indexBackoff);
				}
				if(_isSessionRefused && timeSpanWait<ApiSignInSession.RefusedRetryInterval) {
					timeSpanWait=ApiSignInSession.RefusedRetryInterval;
				}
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

		///<summary>With "up to N": the first attempt after a cut is made at once; then by how long the connection has been away. For two minutes each second, so that the screens are right within 2 seconds
		///after a short cut; an API that is away for hours is not asked, and its absence not logged, every second.</summary>
		public static TimeSpan GetWaitAfterCut(TimeSpan timeSpanLost) {
			return TimeSpan.FromSeconds(timeSpanLost<TimeSpan.FromMinutes(2) ? 1 : timeSpanLost<TimeSpan.FromMinutes(10) ? 5 : 30);
		}

		///<summary>One connection: open, read events until it ends. True when the loop goes on at once (a subscriber's new pattern: reconnect now;
		///the user inactive: the loop waits for input), false when the API closed the stream (reconnect after the first wait).</summary>
		private async Task<bool> ReadStreamAsync(string types,bool isBackground,CancellationTokenSource cancellationTokenSourceConnection,CancellationToken cancellationToken) {
			ApiEventStreamRequest apiEventStreamRequest=new ApiEventStreamRequest { Types=types,IsBackground=isBackground,IsPosition=_isPosition,
				ReadTimeout=_isPosition ? _apiEventStreamOptions.SignsTimeout : _apiEventStreamOptions.ReadTimeout };
			lock(_lock) {
				long eventNum=_isPosition ? _eventNumPosition : _eventNumLast;
				if(eventNum>0) {
					apiEventStreamRequest.LastEventId=eventNum.ToString(CultureInfo.InvariantCulture);
					apiEventStreamRequest.Series=_isPosition ? History.Series : "";
				}
			}
			using ApiEventConnection apiEventConnection=await _funcOpen(apiEventStreamRequest,cancellationTokenSourceConnection.Token).ConfigureAwait(false);
			List<ApiEventSubscription> listRereadOnConnect;
			lock(_lock) {
				if(!_isPosition && GetTypesLocked()!=types) {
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
			if(apiEventStreamRequest.LastEventId=="") {
				//Without a number to go on from, what happened since the last connection is not sent.
				History.Clear();
				if(_isOpenedBefore) {
					Lose();
					listRereadOnConnect.Clear();//told already
				}
			}
			_isOpenedBefore=true;
			foreach(ApiEventSubscription apiEventSubscription in listRereadOnConnect) {
				apiEventSubscription.Reread();//a catch-up on every connect, for the subscribers that asked for it
			}
			Tell(new ApiEventNews(ApiEventNewsKind.Connected));
			_eventNumAwaited=0;
			int countPositions=0;
			using CancellationTokenSource cancellationTokenSourceSigns=new CancellationTokenSource(_isPosition ? _apiEventStreamOptions.SignsTimeout : Timeout.InfiniteTimeSpan,_timeProvider);
			using CancellationTokenSource cancellationTokenSourceRead=CancellationTokenSource.CreateLinkedTokenSource(cancellationTokenSourceConnection.Token,cancellationTokenSourceSigns.Token);
			ApiEventParser apiEventParser=new ApiEventParser();
			try {
				while(true) {
					string? line;
					try {
						line=await apiEventConnection.ReadLineAsync(cancellationTokenSourceRead.Token).ConfigureAwait(false);
					}
					catch(OperationCanceledException) when(cancellationTokenSourceSigns.IsCancellationRequested && !cancellationTokenSourceConnection.IsCancellationRequested) {
						throw new ApiEventStreamException("The OpenPMS API's event stream gave no sign of life for "+(int)_apiEventStreamOptions.SignsTimeout.TotalSeconds+" seconds.");
					}
					catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested) {
						//Closed for the user's idleness (the loop waits for input), or for a pattern this connection does not have (open again now).
						if(!IsActive()) {
							SetState(ApiEventStreamState.NotConnected,WhyInactive);
						}
						else if(IsWakeAsked()) {
							SetState(ApiEventStreamState.NotConnected,"The computer slept; the stream is opened again.");
						}
						return true;
					}
					if(line==null) {
						SetState(ApiEventStreamState.NotConnected,"The OpenPMS API closed the event stream.");
						return false;//the API closed it (its token expired, a fifth stream opened): reconnect after the first wait
					}
					ApiEvent? apiEvent=apiEventParser.ReadLine(line,out bool isReset,out ApiEventPosition? apiEventPosition);
					if(isReset) {
						_actionLog("Events: reset (events were lost); every subscriber reads again.");
						Rows.ApiClickMemory.NoteEvent();
						lock(_lock) {
							//The numbers may begin again below the last one.
							_eventNumLast=0;
							_eventNumPosition=0;
						}
						History.Clear();
						Lose();
					}
					if(apiEventPosition!=null && _isPosition) {
						cancellationTokenSourceSigns.CancelAfter(_apiEventStreamOptions.SignsTimeout);
						countPositions++;
						if(countPositions==2) {
							_timestampLost=null;//it lives: after the next cut the first attempt is made at once again
						}
						TakePosition(apiEventPosition);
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

		private bool IsWakeAsked() {
			lock(_lock) {
				return _isWakeAsked;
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

		///<summary>Whether the API says "up to N" on the stream.</summary>
		public static bool IsPositionServed(SystemCapabilities? systemCapabilities) {
			return IsServed(systemCapabilities) && ApiRouting.IsFeatureServed(systemCapabilities!,"/events","Position");
		}

		///<summary>Events were lost: every subscriber and every screen reads again.</summary>
		private void Lose() {
			foreach(ApiEventSubscription apiEventSubscription in GetSubscriptions()) {
				apiEventSubscription.Reread();
			}
			Tell(new ApiEventNews(ApiEventNewsKind.Lost));
		}

		private void TakePosition(ApiEventPosition apiEventPosition) {
			bool isAnew=History.NotePosition(apiEventPosition,out bool isSeriesNew);
			lock(_lock) {
				_eventNumPosition=apiEventPosition.EventNum;
			}
			_apiServerClock.Note(apiEventPosition.ServerDateTime);
			if(isSeriesNew) {
				_actionLog("Events: the API's numbers begin again; every subscriber reads again.");
				Rows.ApiClickMemory.NoteEvent();
				foreach(ApiEventSubscription apiEventSubscription in GetSubscriptions()) {
					apiEventSubscription.Reread();
				}
				Tell(new ApiEventNews(ApiEventNewsKind.SeriesNew,series:apiEventPosition.Series));
			}
			Tell(new ApiEventNews(isAnew ? ApiEventNewsKind.Gap : ApiEventNewsKind.Position,series:apiEventPosition.Series));
			List<IApiEventFollower> listFollowers=GetFollowers();
			List<ApiAsOf> listShows=listFollowers.Select(x => x.Shows).Where(x => x!=null && x.Value.Series==apiEventPosition.Series).Select(x => x!.Value).ToList();
			//A screen without an answer yet does not count: its answer will be new.
			History.Trim(listShows.Count==0 ? apiEventPosition.EventNum : listShows.Min(x => x.Num));
			long eventNumNeeded=listFollowers.Select(x => x.MustHave).Where(x => x!=null && x.Value.Series==apiEventPosition.Series).Select(x => x!.Value.Num)
				.Append(History.NumNewest).Max();
			if(_eventNumAwaited<=apiEventPosition.EventNum || eventNumNeeded<_eventNumAwaited) {//reached, or the screen that needed it is closed
				_eventNumAwaited=eventNumNeeded>apiEventPosition.EventNum ? eventNumNeeded : 0;
				_timestampAwaited=_timeProvider.GetTimestamp();
			}
			else if(_timeProvider.GetElapsedTime(_timestampAwaited)>=_apiEventStreamOptions.SignsTimeout) {
				throw new ApiEventStreamException("The OpenPMS API's event stream stays behind: up to "+apiEventPosition.EventNum.ToString(CultureInfo.InvariantCulture)+", and "
					+_eventNumAwaited.ToString(CultureInfo.InvariantCulture)+" is known.");
			}
		}

		private void Dispatch(ApiEvent apiEvent) {
			if(_isPosition) {
				if(!History.Add(apiEvent,out bool isGapNew)) {
					return;//sent once more, after a cut
				}
				Rows.ApiClickMemory.NoteEvent();//before anybody hears of it and reads
				Tell(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,History.Series));
				if(isGapNew) {
					Tell(new ApiEventNews(ApiEventNewsKind.Gap,series:History.Series));
				}
			}
			else {
				Rows.ApiClickMemory.NoteEvent();
				Tell(new ApiEventNews(ApiEventNewsKind.Event,apiEvent));
			}
			lock(_lock) {
				if(apiEvent.EventNum>_eventNumLast) {
					_eventNumLast=apiEvent.EventNum;
				}
			}
			foreach(ApiEventSubscription apiEventSubscription in GetSubscriptions()) {
				if(ApiEventParser.IsMatch(apiEventSubscription.Pattern,apiEvent.Type)) {
					apiEventSubscription.Add(apiEvent);
				}
				else if(apiEvent.Type==ApiChangedBy.TypeChangesUnknown
					&& (apiEvent.Types==null || apiEvent.Types.Any(x => ApiChangedBy.IsOverlapping(apiEventSubscription.Pattern,x))))
				{
					apiEventSubscription.Reread();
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

		///<summary>Waits on the TimeProvider, less long when ComputerWoke or NoteInput says so; false when the stream was stopped meanwhile.</summary>
		private async Task<bool> DelayAsync(TimeSpan timeSpan,CancellationToken cancellationToken) {
			using CancellationTokenSource cancellationTokenSourceDelay=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			lock(_lock) {
				if(_isWakeAsked) {
					_isWakeAsked=false;
					return !cancellationToken.IsCancellationRequested;
				}
				_cancellationTokenSourceDelay=cancellationTokenSourceDelay;
			}
			try {
				await Task.Delay(timeSpan,_timeProvider,cancellationTokenSourceDelay.Token).ConfigureAwait(false);
				return true;
			}
			catch(OperationCanceledException) {
				return !cancellationToken.IsCancellationRequested;
			}
			finally {
				lock(_lock) {
					_cancellationTokenSourceDelay=null;
				}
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
