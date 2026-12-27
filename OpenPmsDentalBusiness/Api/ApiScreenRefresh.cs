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

		public ApiScreenQuestion(bool isVersionAllowed,ApiScreenWhy why) {
			IsVersionAllowed=isVersionAllowed;
			Why=why;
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

		public ApiScreenAnswer(ApiAsOf asOf,TBody? body,IReadOnlyCollection<long>? patNums=null,IReadOnlyCollection<long>? taskListNums=null,IReadOnlyCollection<long>? userNums=null) {
			AsOf=asOf;
			Body=body;
			PatNums=patNums;
			TaskListNums=taskListNums;
			UserNums=userNums;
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
	public sealed class ApiScreenRefresh<TBody>:IApiEventFollower,IDisposable where TBody:class {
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
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private readonly CancellationToken _cancellationToken;
		private readonly ITimer _timer;
		private ApiScreenScope _apiScreenScope;
		private ApiScreenWhy _apiScreenWhy=ApiScreenWhy.Opened;
		///<summary>The practice's day, and when, at the last question.</summary>
		private DateTime _dateAsked;
		private long _timestampAsked;
		///<summary>The stream's series that this screen was told of, so that two series that disagree for a moment cost one question and not one after the other.</summary>
		private string _seriesTold="";
		private bool _isDisposed;

		///<summary>funcRead asks the API, off the window's thread; null or an exception: no answer to use. actionDraw draws, through actionInvoke (Control.BeginInvoke).</summary>
		public ApiScreenRefresh(ApiScreenDescription apiScreenDescription,Func<ApiScreenQuestion,CancellationToken,System.Threading.Tasks.Task<ApiScreenAnswer<TBody>?>> funcRead,
			Action<TBody> actionDraw,Action<Action> actionInvoke,ApiEventStream apiEventStream,TimeProvider timeProvider,Action<string>? actionLog=null)
		{
			_apiScreenDescription=apiScreenDescription;
			_apiScreenScope=apiScreenDescription.Scope;
			_funcRead=funcRead;
			_actionDraw=actionDraw;
			_actionInvoke=actionInvoke;
			_apiEventStream=apiEventStream;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
			_cancellationToken=_cancellationTokenSource.Token;
			Freshness=new ApiFreshness(timeProvider);
			_dateAsked=GetToday();
			_timestampAsked=timeProvider.GetTimestamp();
			_timer=timeProvider.CreateTimer(x => Check(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
		}

		///<summary>For the saves of this screen. After each thing told there, call Check.</summary>
		public ApiFreshness Freshness { get; }

		public ApiAsOf? Shows => Freshness.Shows;

		public ApiAsOf? MustHave => Freshness.MustHave;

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
					Freshness.RequireAnew(ApiFreshnessReason.EventsLost);
					break;
				case ApiEventNewsKind.SeriesNew:
					lock(_lock) {
						_seriesTold=apiEventNews.Series;
					}
					Freshness.NoteSeries(apiEventNews.Series);
					break;
				case ApiEventNewsKind.Connected:
					Freshness.NoteReachable();
					break;
				case ApiEventNewsKind.UserBack:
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
					if(!apiEventNews.Preferences.Any(x => _apiScreenDescription.ChangedBy.Preferences.Contains(x))) {
						return;
					}
					Freshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
					break;
				default:
					break;//"up to N": the day may have changed
			}
			Check();
		}

		///<summary>Asks when something is missing and the time has come, else sets the timer. Sends nothing on the caller's thread.</summary>
		public void Check() {
			ApiFreshnessCall? call;
			ApiScreenQuestion apiScreenQuestion;
			lock(_lock) {
				if(_isDisposed) {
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
				apiScreenQuestion=new ApiScreenQuestion(call.IsVersionAllowed,_apiScreenWhy);
				_apiScreenWhy=ApiScreenWhy.ByItself;
			}
			Task.Run(() => ReadAsync(call,apiScreenQuestion));
		}

		private async Task ReadAsync(ApiFreshnessCall call,ApiScreenQuestion apiScreenQuestion) {
			ApiScreenAnswer<TBody>? apiScreenAnswer=null;
			try {
				apiScreenAnswer=await _funcRead(apiScreenQuestion,_cancellationToken).ConfigureAwait(false);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				if(!_cancellationToken.IsCancellationRequested) {
					_actionLog("Events: "+_apiScreenDescription.Name+" could not read again: "+ex.GetType().Name);
				}
			}
			if(apiScreenAnswer==null) {
				NoteFailed(call,apiScreenQuestion);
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
			Check();
		}

		///<summary>On the thread that draws.</summary>
		private void Take(ApiFreshnessCall call,ApiScreenAnswer<TBody> apiScreenAnswer) {
			try {
				if(apiScreenAnswer.Body==null) {
					Freshness.TakeUnchanged(call,apiScreenAnswer.AsOf);
				}
				else {
					Freshness.Take(call,apiScreenAnswer.AsOf,() => {
						_actionDraw(apiScreenAnswer.Body);
						lock(_lock) {
							_apiScreenScope=_apiScreenDescription.Scope.WithAnswer(apiScreenAnswer.PatNums,apiScreenAnswer.TaskListNums,apiScreenAnswer.UserNums);
						}
					});
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_actionLog("Events: "+_apiScreenDescription.Name+" could not show what it read: "+ex.GetType().Name);
			}
			//The answer may cover patients that the one before did not: every event above its number is judged once more, whenever it came.
			Judge();
			Check();
		}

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
				Freshness.NoteSeries(series);
				return;
			}
			ApiAsOf? asOfMust=_apiEventStream.History.GetMustHave(asOf.Value,IsConcerned);
			if(asOfMust!=null) {
				Freshness.NoteEvent(asOfMust.Value);
			}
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
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
			}
			_apiEventStream.Unfollow(this);
			_timer.Dispose();
			_cancellationTokenSource.Cancel();
			_cancellationTokenSource.Dispose();
			Freshness.Close();
		}
	}
}
