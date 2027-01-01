// API-READS, piece G4 (docs/specs/api-reads.md, sections 4.1, 4.3 and 4.4): keeps one open screen, or one list in memory, up to date. It hears the event stream, lets ApiFreshness decide whether and
// when to ask, and asks off the window's thread; only the drawing is done on it. An event that does not concern the screen costs a comparison and nothing else.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	using Task=System.Threading.Tasks.Task;

	///<summary>Why a screen is asked for; it decides whether the call is sent as background (Openpms-Background).</summary>
	public enum ApiScreenWhy {
		///<summary>It is being opened.</summary>
		Opened,
		///<summary>Somebody clicked Refresh, or came back to the computer.</summary>
		Person,
		///<summary>An event, midnight, lost events: nobody did anything here.</summary>
		ByItself
	}

	///<summary>What to ask.</summary>
	public sealed class ApiScreenQuestion {
		///<summary>Send the version of what is shown (If-None-Match), so that the API can answer "unchanged".</summary>
		public bool IsVersionAllowed { get; }
		public ApiScreenWhy Why { get; }
		///<summary>With IsVersionAllowed: the version of what is shown, for ApiCall.IfNoneMatch; "" when it has none. The one of the answer that was drawn last, also when a save brought it.</summary>
		public string ETag { get; }

		public ApiScreenQuestion(bool isVersionAllowed,ApiScreenWhy why,string eTag="") {
			IsVersionAllowed=isVersionAllowed;
			Why=why;
			ETag=isVersionAllowed ? eTag : "";
		}
	}

	public sealed class ApiScreenAnswer<TBody> where TBody:class {
		///<summary>Openpms-As-Of. Every answer of an operation with x-changed-by has it; one without it is broken and is no answer.</summary>
		public ApiAsOf AsOf { get; }
		///<summary>Null: "unchanged" (304).</summary>
		public TBody? Body { get; }
		///<summary>The patients of Covers; null where the operation has none.</summary>
		public IReadOnlyCollection<long>? PatNums { get; }
		///<summary>The task lists that the answer shows (TaskListNums, 0 for the main trunk); null where the operation or the answer names none: any list.</summary>
		public IReadOnlyCollection<long>? TaskListNums { get; }
		///<summary>The users whose marks the answer shows (UserNums); null where the operation or the answer names none: any user.</summary>
		public IReadOnlyCollection<long>? UserNums { get; }
		///<summary>The parts that the answer says it has; null where it names none.</summary>
		public IReadOnlyCollection<string>? Parts { get; }
		///<summary>The answer's version, "" when it has none.</summary>
		public string ETag { get; }

		public ApiScreenAnswer(ApiAsOf asOf,TBody? body,IReadOnlyCollection<long>? patNums=null,IReadOnlyCollection<long>? taskListNums=null,IReadOnlyCollection<long>? userNums=null,string eTag="",
			IReadOnlyCollection<string>? parts=null)
		{
			AsOf=asOf;
			Body=body;
			PatNums=patNums;
			TaskListNums=taskListNums;
			UserNums=userNums;
			ETag=eTag;
			Parts=parts;
		}
	}

	///<summary>How a save's answer brings a screen (Openpms-Screen).</summary>
	public sealed class ApiScreenInSaves<TBody> where TBody:class {
		///<summary>The question that the screen asks by itself, as a save by this operation names it: one that makes a record can ask for it too (ApiNamedScreen.KEY_SAVED). Null when no header can say it
		///(ApiNamedScreen.Of).</summary>
		public Func<ApiOperation,ApiNamedScreen?> FuncGetNamed { get; }
		///<summary>Reads what the save brought as the screen's own answer. Null or an exception: not to be used, and the screen is asked for.</summary>
		public Func<ApiNamedScreenAnswer,ApiScreenAnswer<TBody>?> FuncRead { get; }

		public ApiScreenInSaves(ApiNamedScreen? apiNamedScreen,Func<ApiNamedScreenAnswer,ApiScreenAnswer<TBody>?> funcRead):this(x => apiNamedScreen,funcRead) {
		}

		///<param name="funcGetNamed">Called on the thread that saves.</param>
		public ApiScreenInSaves(Func<ApiOperation,ApiNamedScreen?> funcGetNamed,Func<ApiNamedScreenAnswer,ApiScreenAnswer<TBody>?> funcRead) {
			FuncGetNamed=funcGetNamed;
			FuncRead=funcRead;
		}
	}

	///<summary>What a screen is, for ApiScreenRefresh.</summary>
	public sealed class ApiScreenDescription {
		///<summary>For the log: the window's name, never data.</summary>
		public string Name { get; }
		public ApiChangedBy ChangedBy { get; }
		///<summary>What was asked for. The patients come with each answer; where the operation is about one patient, that one.</summary>
		public ApiScreenScope Scope { get; }
		///<summary>The practice's time zone (ApiPracticeTime), whose midnight begins another day; never the computer's.</summary>
		public TimeZoneInfo TimeZone { get; }
		///<summary>How often a screen that changes with time by itself is asked for.</summary>
		public TimeSpan GapForClock { get; set; }=TimeSpan.FromMinutes(1);

		public ApiScreenDescription(string name,ApiChangedBy changedBy,ApiScreenScope scope,TimeZoneInfo timeZone) {
			Name=name;
			ChangedBy=changedBy;
			Scope=scope;
			TimeZone=timeZone;
		}
	}

	///<summary>One open screen that follows the stream. Another patient or day is another object; the old one is disposed. Every method may be called from any thread.</summary>
	public sealed class ApiScreenRefresh<TBody>:IApiEventFollower,IApiSavedScreen,IDisposable where TBody:class {
		///<summary>While nobody uses the computer no question is sent; this often it is looked whether somebody does, should the stream not say so.</summary>
		private static readonly TimeSpan _timeSpanInactiveCheck=TimeSpan.FromSeconds(5);
		private readonly object _lock=new object();
		private readonly ApiScreenDescription _apiScreenDescription;
		private readonly Func<ApiScreenQuestion,CancellationToken,System.Threading.Tasks.Task<ApiScreenAnswer<TBody>?>> _funcRead;
		private readonly Action<TBody> _actionDraw;
		private readonly Action<Action> _actionInvoke;
		private readonly ApiEventStream _apiEventStream;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly ApiScreenInSaves<TBody>? _apiScreenInSaves;
		private readonly Action<Exception?>? _actionFailed;
		private readonly Action<bool>? _actionChanged;
		private readonly Action? _actionAnswered;
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private readonly CancellationToken _cancellationToken;
		private readonly ITimer _timer;
		///<summary>Runs from a save of this computer that the screen does not have yet.</summary>
		private readonly ITimer _timerOwnSave;
		private ApiScreenScope _apiScreenScope;
		private ApiScreenWhy _apiScreenWhy=ApiScreenWhy.Opened;
		///<summary>The practice's day, and when, at the last question.</summary>
		private DateTime _dateAsked;
		private long _timestampAsked;
		///<summary>The stream's series that this screen was told of, so that two series that disagree for a moment cost one question and not one after the other.</summary>
		private string _seriesTold="";
		///<summary>Of the answer that is shown.</summary>
		private string _eTagShown="";
		private bool _isPaused;
		///<summary>The window was told that what it shows is no longer all.</summary>
		private bool _isChangedTold;
		///<summary>READS-ASOF: the stream was told that there has been no answer for a while.</summary>
		private bool _isUnansweredTold;
		///<summary>The same of a save of this computer that is not shown.</summary>
		private bool _isOwnSaveTold;
		///<summary>Somebody asked and was given one of the two, so the line can say it although it was not told from here: when the stream comes back, or another module is shown, the line is drawn anew too.</summary>
		private bool _isNoticeGiven;
		private bool _isDisposed;

		///<summary>funcRead asks the API, off the window's thread; null or an exception: no answer to use. actionDraw draws, through actionInvoke (Control.BeginInvoke). apiScreenInSaves: null when no
		///save's answer brings the screen. actionFailed: hears, through actionInvoke, of each answer that did not come, and why; the screen asks again by itself. It is for a window that has nothing to show
		///yet: what is shown stays. actionAnswered: after each answer that was drawn, or that said that nothing changed, on the thread that draws.
		///<para>actionChanged is for a list that staff work through: it never fills by itself under their hands. Once it is shown, an event only tells the window, through actionInvoke, that something changed (true,
		///once), and the next answer that it is no longer so (false). A save of the screen and Refresh bring it as ever.</para></summary>
		public ApiScreenRefresh(ApiScreenDescription apiScreenDescription,Func<ApiScreenQuestion,CancellationToken,System.Threading.Tasks.Task<ApiScreenAnswer<TBody>?>> funcRead,
			Action<TBody> actionDraw,Action<Action> actionInvoke,ApiEventStream apiEventStream,TimeProvider timeProvider,Action<string>? actionLog=null,
			ApiScreenInSaves<TBody>? apiScreenInSaves=null,Action<Exception?>? actionFailed=null,Action? actionAnswered=null,Action<bool>? actionChanged=null)
		{
			_apiScreenDescription=apiScreenDescription;
			_apiScreenScope=apiScreenDescription.Scope;
			_funcRead=funcRead;
			_actionDraw=actionDraw;
			_actionInvoke=actionInvoke;
			_apiEventStream=apiEventStream;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
			_apiScreenInSaves=apiScreenInSaves;
			_actionFailed=actionFailed;
			_actionChanged=actionChanged;
			_actionAnswered=actionAnswered;
			_cancellationToken=_cancellationTokenSource.Token;
			Freshness=new ApiFreshness(timeProvider);
			_dateAsked=GetToday();
			_timestampAsked=timeProvider.GetTimestamp();
			_timer=timeProvider.CreateTimer(x => Check(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
			_timerOwnSave=timeProvider.CreateTimer(x => TellAsOf(isAnswered:false),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
		}

		///<summary>The saves of this screen tell it by themselves (ApiSaveScope). Whoever tells it something else calls Check after it.</summary>
		public ApiFreshness Freshness { get; }

		public ApiAsOf? Shows => Freshness.Shows;

		public ApiAsOf? MustHave => Freshness.MustHave;

		///<summary>Until when what is shown is known to be right; null before the first answer.</summary>
		public ApiShownAsOf? ShownAsOf {
			get {
				lock(_lock) {//no answer is told between the two
					ApiShownAsOf? apiShownAsOf=Freshness.ShownAsOf;
					_isNoticeGiven|=apiShownAsOf?.IsUnanswered==true || apiShownAsOf?.IsOwnSaveMissing==true;
					return apiShownAsOf;
				}
			}
		}

		///<summary>Nobody sees the screen now (its module is hidden): it hears everything and asks nothing. Afterwards it asks at once if something was missed.</summary>
		public bool IsPaused {
			get {
				lock(_lock) {
					return _isPaused;
				}
			}
			set {
				lock(_lock) {
					if(_isPaused==value) {
						return;
					}
					_isPaused=value;
					if(!value) {
						_isOwnSaveTold=false;
					}
				}
				if(!value) {
					Freshness.NoteSeenAgain();
					WatchOwnSave();
				}
				Check();
			}
		}

		///<summary>Follows the stream and asks for the first answer.</summary>
		public void Start() {
			_apiEventStream.Follow(this);
			Check();
		}

		///<summary>Somebody clicked Refresh: at once, and the whole answer.</summary>
		public void Refresh() {
			lock(_lock) {
				_apiScreenWhy=_apiScreenWhy==ApiScreenWhy.Opened ? ApiScreenWhy.Opened : ApiScreenWhy.Person;
			}
			Freshness.RequireAnew(ApiFreshnessReason.Refresh);
			Check();
		}

		///<summary>On the stream's thread.</summary>
		public void Hear(ApiEventNews apiEventNews) {
			switch(apiEventNews.Kind) {
				case ApiEventNewsKind.Event:
					if(!IsConcerned(apiEventNews.Event!)) {
						return;
					}
					if(TryTellChanged(apiEventNews.Series=="" ? (ApiAsOf?)null : new ApiAsOf(apiEventNews.Series,apiEventNews.Event!.EventNum))) {
						return;
					}
					if(apiEventNews.Series=="") {
						Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);//no number to compare
					}
					else if(!Freshness.NoteEvent(new ApiAsOf(apiEventNews.Series,apiEventNews.Event!.EventNum))) {
						return;
					}
					break;
				case ApiEventNewsKind.Gap:
					Judge();
					break;
				case ApiEventNewsKind.Lost:
					if(TryTellChanged(null)) {
						return;
					}
					Freshness.RequireAnew(ApiFreshnessReason.EventsLost);
					break;
				case ApiEventNewsKind.SeriesNew:
					lock(_lock) {
						_seriesTold=apiEventNews.Series;
					}
					if(TryTellChanged(null)) {
						return;
					}
					Freshness.NoteSeries(apiEventNews.Series);
					break;
				case ApiEventNewsKind.Connected:
					Freshness.NoteReachable();
					break;
				case ApiEventNewsKind.UserBack:
					if(IsOnlyTold()) {
						return;
					}
					lock(_lock) {
						_apiScreenWhy=_apiScreenWhy==ApiScreenWhy.Opened ? ApiScreenWhy.Opened : ApiScreenWhy.Person;
					}
					Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
					break;
				case ApiEventNewsKind.Rights:
					if(!_apiScreenDescription.ChangedBy.IsByRights) {
						return;
					}
					Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
					break;
				case ApiEventNewsKind.Preferences:
					if(!apiEventNews.Preferences.Any(x => _apiScreenDescription.ChangedBy.Preferences.Contains(x)) || TryTellChanged(null)) {
						return;
					}
					Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
					break;
				default://"up to N": the day may have changed
					Freshness.NoteUpToNow();
					break;
			}
			Check();
		}

		///<summary>Whether an event only tells the window that something changed: it shows something, and does not fill by itself.</summary>
		private bool IsOnlyTold() {
			return _actionChanged!=null && Freshness.Shows!=null;
		}

		///<summary>False: the screen fills by itself, and is asked for. apiAsOf: of the change; null: not known.</summary>
		private bool TryTellChanged(ApiAsOf? apiAsOf) {
			if(!IsOnlyTold()) {
				return false;
			}
			ApiAsOf asOfShown=Freshness.Shows!.Value;
			if(apiAsOf==null || apiAsOf.Value.Series!=asOfShown.Series || apiAsOf.Value.Num>asOfShown.Num) {
				SetChanged(true);
			}
			return true;
		}

		private void SetChanged(bool isChanged) {
			lock(_lock) {
				if(_isDisposed || _isChangedTold==isChanged) {
					return;
				}
				_isChangedTold=isChanged;
			}
			try {
				_actionInvoke(() => {
					bool isSo;
					lock(_lock) {
						isSo=!_isDisposed && _isChangedTold==isChanged;
					}
					if(isSo) {
						_actionChanged!(isChanged);
					}
				});
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				_actionLog("Events: "+_apiScreenDescription.Name+" was closed before it heard that something changed.");
				Dispose();
			}
		}

		///<summary>Asks when something is missing and the time has come, else sets the timer. Sends nothing on the caller's thread.</summary>
		public void Check() {
			ApiFreshnessCall? call;
			ApiScreenQuestion apiScreenQuestion;
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				if(_isPaused) {
					SetTimer(null);
					return;
				}
				if(!_apiEventStream.IsUserActive) {
					SetTimer(_timeSpanInactiveCheck);
					return;
				}
				DateTime dateToday=GetToday();
				bool isByDate=_apiScreenDescription.ChangedBy.IsByDate;
				bool isByClock=_apiScreenDescription.ChangedBy.IsByClock;
				TimeSpan timeSpanAsked=_timeProvider.GetElapsedTime(_timestampAsked);
				if(isByDate && IsOnlyTold()) {
					_dateAsked=dateToday;//what was asked for has its days in it
				}
				if((isByDate && dateToday!=_dateAsked) || (isByClock && timeSpanAsked>=_apiScreenDescription.GapForClock)) {
					Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
					NoteAsked(dateToday);
					timeSpanAsked=TimeSpan.Zero;
				}
				call=Freshness.TryBeginRead();
				if(call==null) {
					TimeSpan? timeSpanWait=Freshness.GetWait();
					if(isByDate) {
						timeSpanWait=GetShorter(timeSpanWait,GetTimeUntilTomorrow());
					}
					if(isByClock) {
						timeSpanWait=GetShorter(timeSpanWait,_apiScreenDescription.GapForClock-timeSpanAsked);
					}
					SetTimer(timeSpanWait);
					return;
				}
				NoteAsked(dateToday);
				apiScreenQuestion=new ApiScreenQuestion(call.IsVersionAllowed,_apiScreenWhy,_eTagShown);
				_apiScreenWhy=ApiScreenWhy.ByItself;
			}
			Task.Run(() => ReadAsync(call,apiScreenQuestion));
		}

		private async Task ReadAsync(ApiFreshnessCall call,ApiScreenQuestion apiScreenQuestion) {
			ApiScreenAnswer<TBody>? apiScreenAnswer=null;
			Exception? exception=null;
			try {
				apiScreenAnswer=await _funcRead(apiScreenQuestion,_cancellationToken).ConfigureAwait(false);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				exception=ex;
				if(!_cancellationToken.IsCancellationRequested) {
					_actionLog("Events: "+_apiScreenDescription.Name+" could not read again: "+ex.GetType().Name);
				}
			}
			if(apiScreenAnswer==null) {
				NoteFailed(call,apiScreenQuestion);
				TellFailed(exception);
				return;
			}
			try {
				_actionInvoke(() => Take(call,apiScreenAnswer));
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				_actionLog("Events: "+_apiScreenDescription.Name+" was closed before it showed what it read.");
				Dispose();
			}
		}

		private void NoteFailed(ApiFreshnessCall call,ApiScreenQuestion apiScreenQuestion) {
			lock(_lock) {
				if(_apiScreenWhy==ApiScreenWhy.ByItself) {
					_apiScreenWhy=apiScreenQuestion.Why;//the next question is still this one
				}
			}
			Freshness.ReadFailed(call);
			TellAsOf(isAnswered:false);
			Check();
		}

		///<summary>READS-ASOF: the line across the main window says until when a screen is right. It is told only when that is another text: the first answer after a while without one, that there is none for a while,
		///and each answer while the stream is not open.</summary>
		private void TellAsOf(bool isAnswered) {
			ApiShownAsOf? apiShownAsOf=Freshness.ShownAsOf;
			bool isUnanswered=apiShownAsOf?.IsUnanswered==true;
			bool isOwnSaveMissing=apiShownAsOf?.IsOwnSaveMissing==true;
			bool isInLine=isAnswered && !_apiEventStream.IsConnected;
			lock(_lock) {
				bool isGone=_isNoticeGiven && !isUnanswered && !isOwnSaveMissing;
				if(_isDisposed || (isUnanswered==_isUnansweredTold && isOwnSaveMissing==_isOwnSaveTold && !isInLine && !isGone)) {
					return;
				}
				_isUnansweredTold=isUnanswered;
				_isOwnSaveTold=isOwnSaveMissing;
				_isNoticeGiven&=!isGone;
			}
			_apiEventStream.TellScreenAsOf();
		}

		private void TellFailed(Exception? exception) {
			if(_actionFailed==null || _cancellationToken.IsCancellationRequested) {
				return;
			}
			try {
				_actionInvoke(() => {
					if(!_cancellationToken.IsCancellationRequested) {
						_actionFailed(exception);
					}
				});
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				_actionLog("Events: "+_apiScreenDescription.Name+" was closed before it heard that there is no answer.");
				Dispose();
			}
		}

		///<summary>On the thread that draws.</summary>
		private void Take(ApiFreshnessCall call,ApiScreenAnswer<TBody> apiScreenAnswer) {
			try {
				if(apiScreenAnswer.Body==null) {
					Freshness.TakeUnchanged(call,apiScreenAnswer.AsOf);
					SetChanged(false);
				}
				else {
					Freshness.Take(call,apiScreenAnswer.AsOf,() => Draw(apiScreenAnswer));
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Events: "+_apiScreenDescription.Name+" could not show what it read: "+ex.GetType().Name);
			}
			//The answer may cover patients that the one before did not: every event above its number is judged once more, whenever it came.
			Judge();
			TellAsOf(isAnswered:true);
			Check();
			_actionAnswered?.Invoke();
		}

		private void Draw(ApiScreenAnswer<TBody> apiScreenAnswer) {
			lock(_lock) {
				_eTagShown="";//should the drawing fail, nobody knows what is shown
			}
			SetChanged(false);
			_actionDraw(apiScreenAnswer.Body!);
			lock(_lock) {
				_eTagShown=apiScreenAnswer.ETag;
				_apiScreenScope=_apiScreenDescription.Scope.WithAnswer(apiScreenAnswer.PatNums,apiScreenAnswer.TaskListNums,apiScreenAnswer.UserNums).WithParts(apiScreenAnswer.Parts);
			}
		}

		#region Its saves (ApiSaveScope)
		ApiNamedScreen? IApiSavedScreen.GetNamed(ApiOperation apiOperationSave) {
			return _apiScreenInSaves?.FuncGetNamed(apiOperationSave);
		}

		ApiFreshnessCall IApiSavedScreen.BeginSave(bool isScreenNamed) {
			return Freshness.BeginSave(isScreenNamed);
		}

		void IApiSavedScreen.SaveDone(ApiFreshnessCall call,ApiAsOf? asOf) {
			Freshness.SaveDone(call,asOf,isScreenHere:false);
			WatchOwnSave();
			Check();
		}

		void IApiSavedScreen.SaveFailed(ApiFreshnessCall call,bool isOutcomeUnknown) {
			Freshness.SaveFailed(call,isOutcomeUnknown);
			WatchOwnSave();//an earlier save of the same OK can be missing
			Check();
		}

		void IApiSavedScreen.SaveAnswered(ApiFreshnessCall call,ApiAsOf? asOf,ApiNamedScreenAnswer? apiNamedScreenAnswer) {
			ApiScreenAnswer<TBody>? apiScreenAnswer=ReadNamed(apiNamedScreenAnswer);
			if(apiScreenAnswer==null) {
				if(apiNamedScreenAnswer?.Outcome==ApiNamedScreenOutcome.NotAllowed) {
					Freshness.SaveFailed(call,isOutcomeUnknown:false);//The user may not see it with the save in it, so it is not asked for because of the save.
				}
				else {
					Freshness.SaveAnswered(call,asOf);
				}
				WatchOwnSave();
				Check();
				return;
			}
			//From here on nothing older is drawn, though the screen itself is drawn only when its thread comes to it.
			Freshness.SaveDone(call,asOf,isScreenHere:true);
			try {
				_actionInvoke(() => TakeFromSave(call,asOf,apiScreenAnswer));
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				_actionLog("Events: "+_apiScreenDescription.Name+" was closed before it showed what a save brought.");
				Dispose();
			}
		}

		///<summary>The save is not on the screen yet. When that lasts, the line across the main window says so.</summary>
		private void WatchOwnSave() {
			lock(_lock) {
				if(!_isDisposed) {
					_timerOwnSave.Change(ApiStreamWatch.TellOwnSaveAfter+TimeSpan.FromMilliseconds(50),Timeout.InfiniteTimeSpan);//a timer can come a little early, and nobody looks again
				}
			}
		}

		private ApiScreenAnswer<TBody>? ReadNamed(ApiNamedScreenAnswer? apiNamedScreenAnswer) {
			if(apiNamedScreenAnswer?.Outcome!=ApiNamedScreenOutcome.There) {
				return null;
			}
			try {
				ApiScreenAnswer<TBody>? apiScreenAnswer=_apiScreenInSaves!.FuncRead(apiNamedScreenAnswer);
				return apiScreenAnswer?.Body==null ? null : apiScreenAnswer;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Events: "+_apiScreenDescription.Name+" could not read what a save brought: "+ex.GetType().Name);
				return null;
			}
		}

		///<summary>On the thread that draws.</summary>
		private void TakeFromSave(ApiFreshnessCall call,ApiAsOf? asOf,ApiScreenAnswer<TBody> apiScreenAnswer) {
			try {
				Freshness.SaveBrought(call,asOf,apiScreenAnswer.AsOf,() => Draw(apiScreenAnswer));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Events: "+_apiScreenDescription.Name+" could not show what a save brought: "+ex.GetType().Name);
			}
			Judge();//as after any other answer
			TellAsOf(isAnswered:true);
			WatchOwnSave();//it can have been too old, or not drawn
			Check();
			_actionAnswered?.Invoke();
		}
		#endregion

		private void Judge() {
			ApiAsOf? asOf=Freshness.Shows;
			if(asOf==null) {
				return;
			}
			string series=_apiEventStream.History.Series;
			if(series!="" && series!=asOf.Value.Series) {
				lock(_lock) {
					if(_seriesTold==series) {
						return;
					}
					_seriesTold=series;
				}
				if(!TryTellChanged(null)) {
					Freshness.NoteSeries(series);
				}
				return;
			}
			ApiAsOf? asOfMust=_apiEventStream.History.GetMustHave(asOf.Value,IsConcerned);
			if(asOfMust!=null && !TryTellChanged(asOfMust)) {
				Freshness.NoteEvent(asOfMust.Value);
			}
		}

		///<summary>Whether an answer with this number, a further page of what is shown, is of the same state: no event between the two concerns the screen. Null: not known yet, as the events up to there have
		///not all been heard.</summary>
		public bool? IsSameState(ApiAsOf apiAsOf) {
			ApiAsOf? asOfShown=Freshness.Shows;
			if(asOfShown==null || asOfShown.Value.Series!=apiAsOf.Series) {
				return false;
			}
			if(asOfShown.Value.Num==apiAsOf.Num) {
				return true;
			}
			if(_apiEventStream.History.Series!=apiAsOf.Series || _apiEventStream.History.NumNewest<Math.Max(asOfShown.Value.Num,apiAsOf.Num)) {
				return null;
			}
			//One above both counts too: then the screen is asked for from the start in any case.
			return _apiEventStream.History.GetMustHave(asOfShown.Value.Num<apiAsOf.Num ? asOfShown.Value : apiAsOf,IsConcerned)==null;
		}

		///<summary>For a further page of what is shown, on the thread that draws: its patients.</summary>
		public void AddPatients(IReadOnlyCollection<long> patNums) {
			lock(_lock) {
				if(!_apiScreenScope.TryAddPatients(patNums,out ApiScreenScope apiScreenScope)) {
					return;
				}
				_apiScreenScope=apiScreenScope;
				_eTagShown="";//that of the first page
			}
			Judge();
			Check();
		}

		private bool IsConcerned(ApiEvent apiEvent) {
			return _apiScreenDescription.ChangedBy.IsConcerned(apiEvent,Volatile.Read(ref _apiScreenScope));
		}

		private DateTime GetToday() {
			return TimeZoneInfo.ConvertTime(_apiEventStream.GetNow(),_apiScreenDescription.TimeZone).Date;
		}

		///<summary>And a second, so that it is over. On the day the clocks change it is an hour off: then Check looks again, or the next "up to N" does.</summary>
		private TimeSpan GetTimeUntilTomorrow() {
			DateTime dateTimeNow=TimeZoneInfo.ConvertTime(_apiEventStream.GetNow(),_apiScreenDescription.TimeZone).DateTime;
			return dateTimeNow.Date.AddDays(1)-dateTimeNow+TimeSpan.FromSeconds(1);
		}

		private static TimeSpan GetShorter(TimeSpan? timeSpan,TimeSpan timeSpanOther) {
			return timeSpan==null || timeSpan>timeSpanOther ? timeSpanOther : timeSpan.Value;
		}

		///<summary>Under _lock.</summary>
		private void NoteAsked(DateTime dateToday) {
			_dateAsked=dateToday;
			_timestampAsked=_timeProvider.GetTimestamp();
		}

		///<summary>Under _lock.</summary>
		private void SetTimer(TimeSpan? timeSpan) {
			//Rounded up to a millisecond, which is what a timer can do; else it would come a little early, again and again.
			TimeSpan timeSpanDue=Timeout.InfiniteTimeSpan;
			if(timeSpan!=null) {
				long milliseconds=(timeSpan.Value.Ticks+TimeSpan.TicksPerMillisecond-1)/TimeSpan.TicksPerMillisecond;
				timeSpanDue=TimeSpan.FromTicks(Math.Max(1,milliseconds)*TimeSpan.TicksPerMillisecond);
			}
			_timer.Change(timeSpanDue,Timeout.InfiniteTimeSpan);
		}

		///<summary>The window was closed, or shows another patient or day: nothing more is asked or drawn.</summary>
		public void Dispose() {
			bool isInLine=!_apiEventStream.IsConnected;
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
				isInLine|=_isUnansweredTold || _isOwnSaveTold || _isNoticeGiven;
			}
			_apiEventStream.Unfollow(this);
			_timer.Dispose();
			_timerOwnSave.Dispose();
			_cancellationTokenSource.Cancel();
			_cancellationTokenSource.Dispose();
			Freshness.Close();
			if(isInLine) {
				_apiEventStream.TellScreenAsOf();
			}
		}
	}
}
