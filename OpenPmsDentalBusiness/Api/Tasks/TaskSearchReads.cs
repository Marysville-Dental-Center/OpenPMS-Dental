// READS-TASKS, piece B1 (docs/port-notes/READS-TASKS.md, section 3 and part 6): the windows beside the Tasks area: what a search finds (searchTasks), and every task list with what the user has on it
// (getTaskListTree), for choosing a list, giving users their inboxes and blocking pop-ups. Neither is followed: each is asked when its window needs it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>A task that was found. TaskListPath: "Office/Front desk", "" without a list. Notes: all of them, the oldest first, when notes were searched too. Immutable.</summary>
	public sealed class TaskSearchHit {
		public long TaskNum { get; }
		public long TaskListNum { get; }
		public string TaskListPath { get; }
		public string Descript { get; }
		public bool IsDone { get; }
		public DateTime DateTask { get; }
		public DateTime DateTimeOriginal { get; }
		public DateTime DateTimeEntry { get; }
		public DateTime DateTimeFinished { get; }
		public long UserNum { get; }
		public TaskObjectType ObjectType { get; }
		public long KeyNum { get; }
		public long PriorityDefNum { get; }
		public IReadOnlyList<TaskNote> Notes { get; }

		public TaskSearchHit(long taskNum,long taskListNum,string taskListPath,string descript,bool isDone,DateTime dateTask,DateTime dateTimeOriginal,DateTime dateTimeEntry,DateTime dateTimeFinished,
			long userNum,TaskObjectType objectType,long keyNum,long priorityDefNum,IReadOnlyList<TaskNote> notes)
		{
			TaskNum=taskNum;
			TaskListNum=taskListNum;
			TaskListPath=taskListPath;
			Descript=descript;
			IsDone=isDone;
			DateTask=dateTask;
			DateTimeOriginal=dateTimeOriginal;
			DateTimeEntry=dateTimeEntry;
			DateTimeFinished=dateTimeFinished;
			UserNum=userNum;
			ObjectType=objectType;
			KeyNum=keyNum;
			PriorityDefNum=priorityDefNum;
			Notes=notes;
		}

		///<summary>With what the windows show of it. Never saved.</summary>
		public Task ToTask() => new Task { TaskNum=TaskNum,TaskListNum=TaskListNum,Descript=Descript,TaskStatus=IsDone ? TaskStatusEnum.Done : TaskStatusEnum.New,DateTask=DateTask,DateTimeOriginal=DateTimeOriginal,
			DateTimeEntry=DateTimeEntry,DateTimeFinished=DateTimeFinished,UserNum=UserNum,ObjectType=ObjectType,KeyNum=KeyNum,PriorityDefNum=PriorityDefNum };
	}

	public static class TaskSearchReads {
		///<summary>The words stand in the body, so that no address holds them.</summary>
		public static ApiCall ToCall(TaskSearch taskSearch) {
			return new ApiCall(ApiOperations.SearchTasks) { Body=taskSearch };
		}

		///<summary>One page. hasMore: the same with Offset moved on by these. Throws ApiException (invalid_answer).</summary>
		public static List<TaskSearchHit> Read(JsonObject jsonObject,out bool hasMore) {
			TaskAnswerObject taskAnswerObject=new TaskAnswerObject(ApiOperations.SearchTasks,jsonObject);
			hasMore=taskAnswerObject.Get<bool>("HasMore");
			return taskAnswerObject.GetObjects("Items").Select(ReadHit).ToList();
		}

		private static TaskSearchHit ReadHit(TaskAnswerObject taskAnswerObject) {
			//A kind that this program does not know: about nothing it could open.
			TaskObjectType taskObjectType=Enum.TryParse(taskAnswerObject.GetPart<string>("ObjectType"),out TaskObjectType objectType) && Enum.IsDefined(objectType) ? objectType : TaskObjectType.None;
			return new TaskSearchHit(taskAnswerObject.Get<long>("TaskNum"),taskAnswerObject.GetKey("TaskListNum"),taskAnswerObject.Get<string>("TaskListPath"),taskAnswerObject.Get<string>("Descript"),
				taskAnswerObject.GetPart<string>("TaskStatus")==nameof(TaskStatusEnum.Done),taskAnswerObject.GetDate("DateTask"),taskAnswerObject.GetDateTime("DateTimeOriginal"),
				taskAnswerObject.GetDateTime("DateTimeEntry"),taskAnswerObject.GetDateTime("DateTimeFinished"),taskAnswerObject.GetKey("UserNum"),taskObjectType,taskAnswerObject.GetKey("KeyNum"),
				taskAnswerObject.GetKey("PriorityDefNum"),taskAnswerObject.GetRows<TaskNote>("Notes"));
		}
	}

	///<summary>A list with what the user has on it. InboxUserNums: whose inbox it is, hidden users too. IsArchived: it, or one above it.</summary>
	public sealed class TaskListTreeRow {
		public TaskList TaskList { get; }
		public IReadOnlyList<long> InboxUserNums { get; }
		public bool IsArchived { get; }
		public bool IsSubscribed { get; }
		public bool IsBlocked { get; }

		public TaskListTreeRow(TaskList taskList,IReadOnlyList<long> inboxUserNums,bool isArchived,bool isSubscribed,bool isBlocked) {
			TaskList=taskList;
			InboxUserNums=inboxUserNums;
			IsArchived=isArchived;
			IsSubscribed=isSubscribed;
			IsBlocked=isBlocked;
		}
	}

	///<summary>One answer of getTaskListTree: every list, in the order it is shown in. Immutable.</summary>
	public sealed class TaskListTreeAnswer {
		private readonly Dictionary<long,TaskListTreeRow> _dictRows;
		public IReadOnlyList<TaskListTreeRow> Rows { get; }

		private TaskListTreeAnswer(List<TaskListTreeRow> listRows) {
			Rows=listRows;
			_dictRows=new Dictionary<long,TaskListTreeRow>();
			foreach(TaskListTreeRow taskListTreeRow in listRows) {
				_dictRows.TryAdd(taskListTreeRow.TaskList.TaskListNum,taskListTreeRow);
			}
		}

		public static ApiCall ToCall() => new ApiCall(ApiOperations.GetTaskListTree);

		///<summary>Throws ApiException (invalid_answer).</summary>
		public static TaskListTreeAnswer Read(JsonObject jsonObject) {
			return new TaskListTreeAnswer(new TaskAnswerObject(ApiOperations.GetTaskListTree,jsonObject).GetObjects("Items").Select(ReadRow).ToList());
		}

		public TaskListTreeRow? Get(long taskListNum) => _dictRows.GetValueOrDefault(taskListNum);

		///<summary>Those that are not archived, nor in a list that is.</summary>
		public List<TaskList> GetActive(Func<TaskList,bool> func) => Rows.Where(x => !x.IsArchived && func(x.TaskList)).Select(x => x.TaskList).ToList();

		///<summary>The list with those above it, the uppermost first. Empty for one that is not there. Of lists that are each other's parent each comes once.</summary>
		public List<TaskList> GetPath(long taskListNum) {
			List<TaskList> listPath=new List<TaskList>();
			HashSet<long> hashSetSeen=new HashSet<long>();
			for(TaskListTreeRow? taskListTreeRow=Get(taskListNum);taskListTreeRow!=null && hashSetSeen.Add(taskListTreeRow.TaskList.TaskListNum);taskListTreeRow=Get(taskListTreeRow.TaskList.Parent)) {
				listPath.Insert(0,taskListTreeRow.TaskList);
			}
			return listPath;
		}

		///<summary>Whether taskListNum is above taskListNumChild. As TaskLists.IsAncestor: a list is not above itself.</summary>
		public bool IsAncestor(long taskListNum,long taskListNumChild) => taskListNum!=taskListNumChild && GetPath(taskListNumChild).Exists(x => x.TaskListNum==taskListNum);

		///<summary>"Office/Front desk/".</summary>
		public string GetPathText(long taskListNum) => string.Concat(GetPath(taskListNum).Select(x => x.Descript+"/"));

		private static TaskListTreeRow ReadRow(TaskAnswerObject taskAnswerObject) {
			TaskList taskList=(TaskList)ApiRowValues.FromJson(TaskTables.TaskListOfTree,taskAnswerObject.Json,ApiOperations.GetTaskListTree.OperationId);
			return new TaskListTreeRow(taskList,taskAnswerObject.GetPart<List<long>>("InboxUserNums")??throw taskAnswerObject.MakeInvalid("InboxUserNums"),taskAnswerObject.Get<bool>("IsArchived"),
				taskAnswerObject.Get<bool>("IsSubscribed"),taskAnswerObject.Get<bool>("IsBlocked"));
		}
	}
}
