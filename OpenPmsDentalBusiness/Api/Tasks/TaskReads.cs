// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 4.1): the tasks the user follows, with what decides whether one pops up, in one call to the OpenPMS API; and its events
// for a task that must pop up, read together and shown once although a refresh signal says the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>What getMyTasks says of a task beside its row. Immutable.</summary>
	public sealed class MyTaskInfo {
		///<summary>The author of the last note, 0 without notes.</summary>
		public long LastNoteUserNum { get; }
		///<summary>The user blocks the pop-ups of its list.</summary>
		public bool IsListBlocked { get; }
		///<summary>The user still wants to hear a pop-up that is blocked.</summary>
		public bool IsBlockedMakingSound { get; }
		///<summary>Its list, or one above it, is archived.</summary>
		public bool IsListArchived { get; }

		///<summary>Shown as new.</summary>
		public bool IsNew { get; }
		///<summary>What it is about, as old as the answer; null for nothing.</summary>
		public TaskAboutInfo? About { get; }

		public MyTaskInfo(long lastNoteUserNum,bool isListBlocked,bool isBlockedMakingSound,bool isListArchived,bool isNew,TaskAboutInfo? taskAboutInfo) {
			LastNoteUserNum=lastNoteUserNum;
			IsListBlocked=isListBlocked;
			IsBlockedMakingSound=isBlockedMakingSound;
			IsListArchived=isListArchived;
			IsNew=isNew;
			About=taskAboutInfo;
		}
	}

	///<summary>An answer of getMyTasks. TaskListNums: the lists that the user follows, with those below them.</summary>
	public sealed class MyTasksAnswer {
		public ApiAsOf AsOf { get; }
		public IReadOnlyList<Task> Tasks { get; }
		public IReadOnlyCollection<long>? TaskListNums { get; }

		public MyTasksAnswer(ApiAsOf asOf,IReadOnlyList<Task> tasks,IReadOnlyCollection<long>? taskListNums) {
			AsOf=asOf;
			Tasks=tasks;
			TaskListNums=taskListNums;
		}
	}

	public static class TaskReads {
		///<summary>The program's start waits for it.</summary>
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(10);
		private static readonly ConditionalWeakTable<Task,MyTaskInfo> _conditionalWeakTable=new ConditionalWeakTable<Task,MyTaskInfo>();

		///<summary>What the API said of this task, null for one read from the database.</summary>
		public static MyTaskInfo? GetInfo(Task task) {
			return _conditionalWeakTable.TryGetValue(task,out MyTaskInfo? myTaskInfo) ? myTaskInfo : null;
		}

		///<summary>The user's tasks that are not done, each once, or those of listTaskNums among them (null: all). clinicNum 0: of every clinic. Throws ApiException.</summary>
		public static List<Task> GetMyTasks(long clinicNum,List<long>? listTaskNums=null) {
			if(listTaskNums==null) {
				return Read(clinicNum,"");
			}
			List<Task> listTasks=new List<Task>();
			foreach(long[] arrayTaskNums in listTaskNums.Where(x => x>0).Distinct().Chunk(ApiTransport.ValuesPerCall)) {
				listTasks.AddRange(Read(clinicNum,string.Join(",",arrayTaskNums.Select(ToText))));
			}
			return listTasks;
		}

		///<summary>Whether this build reads the area through the API, answered without the API: for what fills itself, without a person who could be told that the API is away.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsReadRoutedOverride!=null ? ApiRouting.FuncIsReadRoutedOverride(ApiArea.TasksCommlog) : ApiRouting.AreasReadInThisBuild.Contains(ApiArea.TasksCommlog);
		}

		///<summary>For MyTasksFollower. Throws ApiException.</summary>
		public static async System.Threading.Tasks.Task<MyTasksAnswer> ReadMyTasksAsync(MyTasksQuestion myTasksQuestion,CancellationToken cancellationToken) {
			ApiOperation apiOperation=ApiOperations.GetMyTasks;
			ApiCall apiCall=new ApiCall(apiOperation) {
				Query=ToQuery(myTasksQuestion.ClinicNum,string.Join(",",(myTasksQuestion.TaskNums??Array.Empty<long>()).Select(ToText))),Timeout=_timeout,
				IsBackground=myTasksQuestion.IsBackground,CancellationToken=cancellationToken,
			};
			ApiResponse<JsonObject> apiResponse=await TaskCalls.GetSession().SendAsync<JsonObject>(apiCall).ConfigureAwait(false);
			return ReadAnswer(apiResponse.AsOf!.Value,apiResponse.Value!);
		}

		///<summary>Throws ApiException (invalid_answer) for an answer that cannot be used.</summary>
		public static MyTasksAnswer ReadAnswer(ApiAsOf asOf,JsonObject jsonObject) {
			return new MyTasksAnswer(asOf,ReadItems(jsonObject),ApiCovers.ReadList(ApiOperations.GetMyTasks,jsonObject,"TaskListNums"));
		}

		private static List<KeyValuePair<string,string>> ToQuery(long clinicNum,string taskNums) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(taskNums!="") {
				listQuery.Add(KeyValuePair.Create("TaskNums",taskNums));
			}
			if(clinicNum!=0 && PrefC.HasClinicsEnabled) {
				listQuery.Add(KeyValuePair.Create("ClinicNum",ToText(clinicNum)));
			}
			return listQuery;
		}

		private static List<Task> Read(long clinicNum,string taskNums) {
			return ReadItems(TaskCalls.Read<JsonObject>(ApiOperations.GetMyTasks,null,_timeout,ToQuery(clinicNum,taskNums).Select(x => (x.Key,x.Value)).ToArray()).Value!);
		}

		private static List<Task> ReadItems(JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.GetMyTasks;
			if(!(jsonObject["Items"] is JsonArray jsonArray)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");
			}
			bool isBlockedMakingSound=IsTrue(jsonObject,"BlockedMakesSound");
			List<Task> listTasks=new List<Task>();
			foreach(JsonNode? jsonNode in jsonArray) {
				if(!(jsonNode is JsonObject jsonObjectItem) || !(jsonObjectItem["Task"] is JsonObject jsonObjectTask)) {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Task");
				}
				Task task=TaskCalls.ToRow<Task>(jsonObjectTask,apiOperation);
				task.IsUnread=IsTrue(jsonObjectItem,"IsUnread");
				long lastNoteUserNum=jsonObjectItem["LastNoteUserNum"] is JsonValue jsonValue && jsonValue.TryGetValue(out long userNum) ? userNum : 0;
				_conditionalWeakTable.Add(task,new MyTaskInfo(lastNoteUserNum,IsTrue(jsonObjectItem,"IsListBlocked"),isBlockedMakingSound,IsTrue(jsonObjectItem,"IsListArchived"),
					IsTrue(jsonObjectItem,"IsNew"),TaskAboutInfo.From(new TaskAnswerObject(apiOperation,jsonObjectItem).GetPart<TaskAbout>("About",isRequired:false))));
				listTasks.Add(task);
			}
			return listTasks;
		}

		private static bool IsTrue(JsonObject jsonObject,string name) {
			return jsonObject[name] is JsonValue jsonValue && jsonValue.TryGetValue(out bool value) && value;
		}

		private static string ToText(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}
	}

	///<summary>The API's events of tasks, which come to every computer: those that arrive while a read runs are read together afterwards. Thread-safe.</summary>
	public sealed class TaskEvents {
		public const string TypePopup="task.popup";
		public const string TypeUnread="task.unread.updated";
		private readonly object _lock=new object();
		private readonly Func<List<long>,List<Task>> _funcRead;
		private readonly Action<List<long>,List<long>,List<Task>> _actionApply;
		private readonly Action<Action> _actionStartWorker;
		private readonly HashSet<long> _hashSetPopup=new HashSet<long>();
		private readonly HashSet<long> _hashSetChanged=new HashSet<long>();
		private bool _isRunning;

		///<summary>funcRead: the user's tasks among these. actionApply: the tasks to pop up, those only marked, and the user's among them. actionStartWorker is for the tests
		///(default: a thread-pool thread).</summary>
		public TaskEvents(Func<List<long>,List<Task>> funcRead,Action<List<long>,List<long>,List<Task>> actionApply,Action<Action>? actionStartWorker=null) {
			_funcRead=funcRead;
			_actionApply=actionApply;
			_actionStartWorker=actionStartWorker??(x => System.Threading.Tasks.Task.Run(x));
		}

		///<summary>The tasks an event pops up, as the refresh signals the program acts on.</summary>
		public static List<Signalod> MakeSignals(IEnumerable<long> enumerableTaskNums) {
			return enumerableTaskNums.Select(x => new Signalod { IType=InvalidType.TaskPopup,FKeyType=KeyType.Task,FKey=x }).ToList();
		}

		///<summary>Whether MakeSignals made them all. The lists on the screen are not read again for these: they follow the refresh signals. A dated tab would call
		///refreshDatedTasks then, whose own events would come back here.</summary>
		public static bool AreAllMade(List<Signalod> listSignalods) {
			return listSignalods.All(x => x.SignalNum==0);
		}

		///<summary>Only these two types.</summary>
		public void Note(IEnumerable<ApiEvent> enumerableApiEvents) {
			lock(_lock) {
				foreach(ApiEvent apiEvent in enumerableApiEvents.Where(x => x.Key!=null)) {
					if(apiEvent.Type==TypePopup) {
						_hashSetPopup.Add(apiEvent.Key!.Value);
					}
					else if(apiEvent.Type==TypeUnread) {
						_hashSetChanged.Add(apiEvent.Key!.Value);
					}
				}
				if(_isRunning || (_hashSetPopup.Count==0 && _hashSetChanged.Count==0)) {
					return;
				}
				_isRunning=true;
			}
			_actionStartWorker(Work);
		}

		private void Work() {
			while(true) {
				List<long> listPopup;
				List<long> listChanged;
				lock(_lock) {
					if(_hashSetPopup.Count==0 && _hashSetChanged.Count==0) {
						_isRunning=false;
						return;
					}
					listPopup=_hashSetPopup.ToList();
					listChanged=_hashSetChanged.Where(x => !_hashSetPopup.Contains(x)).ToList();
					_hashSetPopup.Clear();
					_hashSetChanged.Clear();
				}
				try {
					_actionApply(listPopup,listChanged,_funcRead(listPopup.Concat(listChanged).ToList()));
				}
				catch(ApiException ex) {//the refresh signal still comes
					ApiLog.Write("MA-ROUTE-TASKS: the tasks of an event could not be read: "+ex.ToLogLine());
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("MA-ROUTE-TASKS: the tasks of an event could not be shown: "+ex.GetType().Name);
				}
			}
		}
	}

	///<summary>A task that must pop up is told twice, by an event at once and by a refresh signal later: it pops up for the first of the two. One of them that has no partner,
	///because the stream was closed, counts for itself after a while. Thread-safe.</summary>
	public sealed class TaskPopupOnce {
		private static readonly TimeSpan _timeSpanKept=TimeSpan.FromMinutes(10);
		private readonly object _lock=new object();
		private readonly TimeProvider _timeProvider;
		private readonly List<(long taskNum,bool isEvent,DateTimeOffset dateTime)> _listFirst=new List<(long,bool,DateTimeOffset)>();

		public TaskPopupOnce(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		///<summary>Whether this is the first of the two.</summary>
		public bool IsFirst(long taskNum,bool isEvent) {
			lock(_lock) {
				DateTimeOffset dateTimeNow=_timeProvider.GetUtcNow();
				_listFirst.RemoveAll(x => dateTimeNow-x.dateTime>_timeSpanKept);
				int index=_listFirst.FindIndex(x => x.taskNum==taskNum && x.isEvent!=isEvent);
				if(index>=0) {
					_listFirst.RemoveAt(index);
					return false;
				}
				_listFirst.Add((taskNum,isEvent,dateTimeNow));
				return true;
			}
		}
	}
}
