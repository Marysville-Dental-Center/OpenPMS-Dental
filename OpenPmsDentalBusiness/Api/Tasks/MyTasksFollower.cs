// READS-TASKS, piece B2 (docs/port-notes/READS-TASKS.md, 1.6 and part 6): the tasks the user follows, kept in memory by the events: everything once, then only the tasks that an event names, several
// together. From them come the figure beside Tasks, the reminders beside the schedule and the pop-ups. It knows no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>What is asked: all of the user's tasks (TaskNums null), or those of them among these. IsBackground: nobody did anything here for it.</summary>
	public sealed class MyTasksQuestion {
		public long ClinicNum { get; }
		public IReadOnlyCollection<long>? TaskNums { get; }
		public bool IsBackground { get; }

		public MyTasksQuestion(long clinicNum,IReadOnlyCollection<long>? taskNums,bool isBackground) {
			ClinicNum=clinicNum;
			TaskNums=taskNums;
			IsBackground=isBackground;
		}
	}

	///<summary>What the user's tasks are now. Popups: those among them that an event asks to pop up. IsFirst: the first answer for this user and clinic.</summary>
	public sealed class MyTasksNews {
		public IReadOnlyList<Task> Tasks { get; }
		public IReadOnlyList<Task> Popups { get; }
		public bool IsFirst { get; }

		public MyTasksNews(IReadOnlyList<Task> tasks,IReadOnlyList<Task> popups,bool isFirst) {
			Tasks=tasks;
			Popups=popups;
			IsFirst=isFirst;
		}
	}

	///<summary>One for each sign-in's event stream. Every method may be called from any thread; the news come through the invoker, on the window's.</summary>
	public sealed class MyTasksFollower:IApiEventFollower,IDisposable {
		///<summary>From the beginning of one call to the beginning of the next.</summary>
		public static readonly TimeSpan Gap=ApiFreshness.GapForEvents;
		///<summary>After calls that failed, or whose answer lacked what an event had told.</summary>
		private static readonly TimeSpan[] _arrayWaits=new[] { 1,2,5,10,30,60 }.Select(x => TimeSpan.FromSeconds(x)).ToArray();
		private static readonly TimeSpan _timeSpanInactiveCheck=TimeSpan.FromSeconds(5);
		private readonly object _lock=new object();
		private readonly Func<MyTasksQuestion,CancellationToken,System.Threading.Tasks.Task<MyTasksAnswer>> _funcRead;
		private readonly Action<MyTasksNews> _actionShow;
		private readonly Action<Action> _actionInvoke;
		private readonly ApiEventStream _apiEventStream;
		private readonly TimeProvider _timeProvider;
		private readonly Action<string> _actionLog;
		private readonly ApiScreenScope _apiScreenScopeAsked;
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private readonly CancellationToken _cancellationToken;
		private readonly ITimer _timer;

		///<summary>Something to ask for. AsOf null: whatever call begins later has it.</summary>
		private sealed class Need {
			public ApiAsOf? AsOf { get; }
			public long Order { get; }
			public bool IsPopup { get; }

			public Need(ApiAsOf? asOf,long order,bool isPopup) {
				AsOf=asOf;
				Order=order;
				IsPopup=isPopup;
			}
		}

		//Under _lock, all below.
		private long _clinicNum;
		private readonly Dictionary<long,Task> _dictTasks=new Dictionary<long,Task>();
		private ApiScreenScope _apiScreenScope;
		///<summary>Of the last answer with everything; null: none yet for this clinic.</summary>
		private ApiAsOf? _asOfAll;
		private Need? _needAll;
		private readonly Dictionary<long,Need> _dictNeeds=new Dictionary<long,Need>();
		///<summary>Events were lost, and among them perhaps some that pop a task up.</summary>
		private bool _isPopupLost;
		private long _order;
		private long? _timestampBegun;
		private int _countWaits;
		private bool _isReading;
		private bool _isFailing;
		private bool _isDisposed;

		///<summary>funcRead asks the API and throws when there is no answer to use. userNum: the signed-in user.</summary>
		public MyTasksFollower(long clinicNum,long userNum,Func<MyTasksQuestion,CancellationToken,System.Threading.Tasks.Task<MyTasksAnswer>> funcRead,Action<MyTasksNews> actionShow,
			Action<Action> actionInvoke,ApiEventStream apiEventStream,TimeProvider timeProvider,Action<string>? actionLog=null)
		{
			_clinicNum=clinicNum;
			_funcRead=funcRead;
			_actionShow=actionShow;
			_actionInvoke=actionInvoke;
			_apiEventStream=apiEventStream;
			_timeProvider=timeProvider;
			_actionLog=actionLog??ApiLog.Write;
			_apiScreenScopeAsked=new ApiScreenScope().WithRequest(userNumCaller:userNum);
			_apiScreenScope=_apiScreenScopeAsked;
			_cancellationToken=_cancellationTokenSource.Token;
			_timer=timeProvider.CreateTimer(x => Check(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
		}

		private static ApiChangedBy ChangedBy => ApiOperations.GetMyTasks.ChangedBy!;

		///<summary>None: every event is noted when it comes, so the stream need not keep it for this.</summary>
		public ApiAsOf? Shows => null;

		public ApiAsOf? MustHave => null;

		///<summary>Whether a reminder that came due a while ago may pop up now: what is held is as new as can be had. Not before the first answer, nor while a newer one is on its way.</summary>
		public bool IsSettled {
			get {
				lock(_lock) {
					return _asOfAll!=null && (_isFailing || (!_isReading && _needAll==null && _dictNeeds.Count==0));
				}
			}
		}

		///<summary>Follows the stream and asks for everything.</summary>
		public void Start() {
			_apiEventStream.Follow(this);
			RequireAll();
			Check();
		}

		///<summary>The window is on another clinic now: other tasks. False, and nothing, for the same one.</summary>
		public bool SetClinic(long clinicNum) {
			lock(_lock) {
				if(clinicNum==_clinicNum) {
					return false;
				}
				_clinicNum=clinicNum;
				_asOfAll=null;
				_dictTasks.Clear();
				_apiScreenScope=_apiScreenScopeAsked;
				_countWaits=0;
				_timestampBegun=null;//a person chose it: at once
				RequireAll();
			}
			Check();
			return true;
		}

		///<summary>On the stream's thread.</summary>
		public void Hear(ApiEventNews apiEventNews) {
			switch(apiEventNews.Kind) {
				case ApiEventNewsKind.Event:
					NoteEvent(apiEventNews.Event!,apiEventNews.Series);
					break;
				case ApiEventNewsKind.Gap:
					Judge();
					break;
				case ApiEventNewsKind.Lost:
				case ApiEventNewsKind.SeriesNew:
					RequireAll(isPopupLost:true);
					break;
				case ApiEventNewsKind.Rights:
					if(ChangedBy.IsByRights) {
						RequireAll();
					}
					break;
				case ApiEventNewsKind.Preferences:
					if(apiEventNews.Preferences.Any(x => ChangedBy.Preferences.Contains(x))) {
						RequireAll();
					}
					break;
				case ApiEventNewsKind.Connected:
					lock(_lock) {
						_countWaits=0;
					}
					break;
				case ApiEventNewsKind.UserBack:
					break;//nothing was asked meanwhile
				default:
					return;
			}
			Check();
		}

		private void NoteEvent(ApiEvent apiEvent,string series) {
			lock(_lock) {
				if(!ChangedBy.IsConcerned(apiEvent,_apiScreenScope)) {
					return;
				}
				ApiAsOf? asOf=series=="" ? (ApiAsOf?)null : new ApiAsOf(series,apiEvent.EventNum);
				if(!ChangedBy.IsKeyEnough(apiEvent,_apiScreenScope,out string parameter) || parameter!="TaskNums" || apiEvent.Key<=0) {
					RequireAll(asOf);
					return;
				}
				_dictNeeds.TryGetValue(apiEvent.Key!.Value,out Need? needBefore);
				_dictNeeds[apiEvent.Key.Value]=new Need(asOf,++_order,apiEvent.Type==TaskEvents.TypePopup || needBefore?.IsPopup==true);
			}
		}

		private void RequireAll(ApiAsOf? asOf=null,bool isPopupLost=false) {
			lock(_lock) {
				_needAll=new Need(asOf,++_order,isPopup:false);
				_isPopupLost|=isPopupLost && _asOfAll!=null;
			}
		}

		///<summary>The stream follows the events from some number on: what is held may miss one before it.</summary>
		private void Judge() {
			lock(_lock) {
				ApiAsOf? asOfMust=_asOfAll==null ? null : _apiEventStream.History.GetMustHave(_asOfAll.Value,x => ChangedBy.IsConcerned(x,_apiScreenScope));
				if(asOfMust!=null) {
					RequireAll(asOfMust,isPopupLost:true);
				}
			}
		}

		///<summary>Asks when something is missing and the time has come, else sets the timer. Sends nothing on the caller's thread.</summary>
		private void Check() {
			MyTasksQuestion myTasksQuestion;
			long order;
			lock(_lock) {
				if(_isDisposed || _isReading || (_needAll==null && _dictNeeds.Count==0)) {
					return;
				}
				if(!_apiEventStream.IsUserActive) {//while nobody uses the computer no question is sent
					SetTimer(_timeSpanInactiveCheck);
					return;
				}
				TimeSpan timeSpanWait=_countWaits==0 ? Gap : _arrayWaits[Math.Min(_countWaits,_arrayWaits.Length)-1];
				if(_timestampBegun!=null && _timeProvider.GetElapsedTime(_timestampBegun.Value)<timeSpanWait) {
					SetTimer(timeSpanWait-_timeProvider.GetElapsedTime(_timestampBegun.Value));
					return;
				}
				_timestampBegun=_timeProvider.GetTimestamp();
				_isReading=true;
				order=_order;
				bool isAll=_needAll!=null || _asOfAll==null || _dictNeeds.Count>ApiTransport.ValuesPerCall;
				myTasksQuestion=new MyTasksQuestion(_clinicNum,isAll ? null : _dictNeeds.Keys.OrderBy(x => x).ToList(),isBackground:_asOfAll!=null);
			}
			System.Threading.Tasks.Task.Run(() => ReadAsync(myTasksQuestion,order));
		}

		private async System.Threading.Tasks.Task ReadAsync(MyTasksQuestion myTasksQuestion,long order) {
			MyTasksAnswer? myTasksAnswer=null;
			try {
				myTasksAnswer=await _funcRead(myTasksQuestion,_cancellationToken).ConfigureAwait(false);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				if(!_cancellationToken.IsCancellationRequested) {
					_actionLog("READS-TASKS: the user's tasks could not be read: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
				}
			}
			if(myTasksAnswer==null) {
				lock(_lock) {
					_isReading=false;
					_isFailing=true;
					_countWaits++;
				}
				Check();
				return;
			}
			try {
				_actionInvoke(() => Take(myTasksQuestion,order,myTasksAnswer));
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				_actionLog("READS-TASKS: the main window closed before the user's tasks were shown.");
				Dispose();
			}
		}

		///<summary>On the window's thread.</summary>
		private void Take(MyTasksQuestion myTasksQuestion,long order,MyTasksAnswer myTasksAnswer) {
			MyTasksNews? myTasksNews=null;
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_isReading=false;
				_isFailing=false;
				if(myTasksQuestion.ClinicNum!=_clinicNum) {
					//Another clinic was chosen meanwhile.
				}
				else if(IsBehind(myTasksQuestion,order,myTasksAnswer.AsOf)) {
					_countWaits++;
				}
				else {
					_countWaits=0;
					myTasksNews=Merge(myTasksQuestion,order,myTasksAnswer);
				}
			}
			if(myTasksNews!=null) {
				try {
					_actionShow(myTasksNews);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_actionLog("READS-TASKS: the user's tasks could not be shown: "+ex.GetType().Name);
				}
			}
			Check();
		}

		///<summary>Whether the answer lacks an event that it was asked for because of. Under _lock.</summary>
		private bool IsBehind(MyTasksQuestion myTasksQuestion,long order,ApiAsOf asOf) {
			IEnumerable<Need> enumerableNeeds=myTasksQuestion.TaskNums==null ? _dictNeeds.Values : _dictNeeds.Where(x => myTasksQuestion.TaskNums.Contains(x.Key)).Select(x => x.Value);
			return (myTasksQuestion.TaskNums==null && _needAll!=null && IsMissing(_needAll,order,asOf)) || enumerableNeeds.Any(x => IsMissing(x,order,asOf));
		}

		///<summary>Of another series: the number says nothing, and the answer was asked for after it.</summary>
		private static bool IsMissing(Need need,long order,ApiAsOf asOf) {
			return need.Order<=order && need.AsOf!=null && need.AsOf.Value.Series==asOf.Series && need.AsOf.Value.Num>asOf.Num;
		}

		private static bool IsMet(Need need,long order,ApiAsOf asOf) {
			return need.Order<=order || (need.AsOf!=null && need.AsOf.Value.Series==asOf.Series && need.AsOf.Value.Num<=asOf.Num);
		}

		///<summary>Under _lock.</summary>
		private MyTasksNews Merge(MyTasksQuestion myTasksQuestion,long order,MyTasksAnswer myTasksAnswer) {
			bool isFirst=_asOfAll==null;
			bool isAll=myTasksQuestion.TaskNums==null;
			HashSet<long> hashSetPopups=new HashSet<long>();
			foreach(long taskNum in _dictNeeds.Where(x => (isAll || myTasksQuestion.TaskNums!.Contains(x.Key)) && IsMet(x.Value,order,myTasksAnswer.AsOf)).Select(x => x.Key).ToList()) {
				if(_dictNeeds[taskNum].IsPopup) {
					hashSetPopups.Add(taskNum);
				}
				_dictNeeds.Remove(taskNum);
			}
			if(isAll) {
				if(_needAll!=null && IsMet(_needAll,order,myTasksAnswer.AsOf)) {
					_needAll=null;
				}
				if(_isPopupLost) {
					hashSetPopups.UnionWith(myTasksAnswer.Tasks.Where(x => !_dictTasks.ContainsKey(x.TaskNum) && TaskReads.GetInfo(x)?.IsNew==true).Select(x => x.TaskNum));
					_isPopupLost=_needAll!=null;
				}
				_dictTasks.Clear();
				_asOfAll=myTasksAnswer.AsOf;
				_apiScreenScope=_apiScreenScopeAsked.WithAnswer(null,myTasksAnswer.TaskListNums,null);
			}
			else {
				foreach(long taskNum in myTasksQuestion.TaskNums!) {
					_dictTasks.Remove(taskNum);//not in the answer: done, deleted, or not the user's any more
				}
			}
			foreach(Task task in myTasksAnswer.Tasks) {
				_dictTasks[task.TaskNum]=task;
			}
			return new MyTasksNews(_dictTasks.Values.OrderBy(x => x.TaskNum).ToList(),myTasksAnswer.Tasks.Where(x => hashSetPopups.Contains(x.TaskNum)).ToList(),isFirst);
		}

		///<summary>Under _lock.</summary>
		private void SetTimer(TimeSpan timeSpan) {
			long milliseconds=(timeSpan.Ticks+TimeSpan.TicksPerMillisecond-1)/TimeSpan.TicksPerMillisecond;//a timer counts whole ones: rounded up, not to go off too early
			_timer.Change(TimeSpan.FromTicks(Math.Max(1,milliseconds)*TimeSpan.TicksPerMillisecond),Timeout.InfiniteTimeSpan);
		}

		///<summary>The sign-in ends: nothing more is asked or shown.</summary>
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
		}
	}

	///<summary>What the main window shows of the user's tasks: the numbers of the new ones that are no reminders, and the reminders. Tasks of an archived list count nowhere.</summary>
	public sealed class MyTasksShown {
		public List<long> TaskNumsNew { get; }
		public List<Task> Reminders { get; }

		public MyTasksShown(List<long> taskNumsNew,List<Task> reminders) {
			TaskNumsNew=taskNumsNew;
			Reminders=reminders;
		}

		///<summary>isTrackedByUser: TasksNewTrackedByUser. isRepeating: TasksUseRepeating; a reminder that is due then counts as any other task.</summary>
		public static MyTasksShown Make(IEnumerable<Task> enumerableTasks,bool isTrackedByUser,bool isRepeating,DateTime dateTimeNow) {
			List<Task> listTasks=enumerableTasks.Where(x => TaskReads.GetInfo(x)?.IsListArchived!=true).ToList();
			bool IsReminder(Task task) => !string.IsNullOrEmpty(task.ReminderGroupId);
			return new MyTasksShown(
				listTasks.Where(x => (!IsReminder(x) || (isRepeating && x.DateTimeEntry<=dateTimeNow)) && TaskReminderCatchUp.IsNewForUser(x,isTrackedByUser)).Select(x => x.TaskNum).ToList(),
				isRepeating ? new List<Task>() : listTasks.Where(IsReminder).ToList());
		}
	}
}
