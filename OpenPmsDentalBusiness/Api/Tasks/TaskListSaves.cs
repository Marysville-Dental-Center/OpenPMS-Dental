// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 3.2.5, 3.6 and 4.3): task lists through the OpenPMS API: added, changed, moved with everything in them, archived, deleted;
// the user's subscriptions; the older repeating tasks brought to a period; old task history deleted by the backup tool.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class TaskListSaves {
		private const string WHAT="task list";
		private const string _pathName="TaskListNum";

		#region Lists
		///<summary>Adds a list, which gets its number, with its line in the security log.</summary>
		public static void Insert(TaskList taskList) {
			ApiOperation apiOperation=ApiOperations.CreateTaskList;
			JsonObject body=TaskCalls.ToCreate(taskList);
			if(taskList.DateTimeEntry.Year<1880) {
				body.Remove(nameof(TaskList.DateTimeEntry));//now
			}
			Take(taskList,TaskCalls.Save<JsonObject>(taskList,apiOperation,body,isCreating:true).Value!,apiOperation);
		}

		///<summary>Saves what differs from the list as it was loaded, unless someone else changed it since; taskListOld null: from the list as it is now. Its place and whether it
		///repeats are Move's.</summary>
		public static void Update(TaskList taskList,TaskList? taskListOld) {
			ApiOperation apiOperation=ApiOperations.UpdateTaskList;
			ApiResponse<JsonObject> apiResponse=Read(taskList.TaskListNum);
			TaskList taskListStored=TaskCalls.ToRow<TaskList>(apiResponse.Value!,ApiOperations.GetTaskList);
			List<ApiRowField> listChanged=TaskCalls.GetChanged(taskList,taskListOld??taskListStored);
			if(taskListOld!=null && !TaskCalls.IsSame(taskListStored,taskListOld)) {
				if(TaskCalls.IsSame(taskListStored,taskList)) {
					return;//saved already: its answer was lost
				}
				throw TaskCalls.MakeChangedElsewhere(apiOperation,WHAT);
			}
			ApiRowField? apiRowFieldNotTaken=listChanged.FirstOrDefault(x => !x.Column.Uses.HasFlag(ApiRowUse.Update));
			if(apiRowFieldNotTaken!=null) {
				throw new InvalidOperationException("A task list's "+apiRowFieldNotTaken.Column.Name+" is changed by TaskListSaves.Move.");
			}
			if(listChanged.Count==0) {
				return;
			}
			Take(taskList,TaskCalls.Save<JsonObject>(taskList,apiOperation,TaskCalls.ToBody(taskList,listChanged),TaskCalls.Path(_pathName,taskList.TaskListNum),
				() => apiResponse.ETag,what:WHAT).Value!,apiOperation);
		}

		///<summary>Moves the list with everything in it to where it says (its Parent, date, date type and whether it repeats), unless it is no longer where it was cut (parentOld).
		///isClearingDates: the lists below lose their dates. saved: the clipboard's list, so that the same move after an answer that never came is known again.</summary>
		public static void Move(object saved,TaskList taskList,long parentOld,bool isClearingDates) {
			ApiOperation apiOperation=ApiOperations.MoveTaskList;
			JsonObject body=new JsonObject { ["Parent"]=SetupListCalls.ToKey(taskList.Parent),["FromParent"]=SetupListCalls.ToKey(parentOld),
				["DateTL"]=taskList.DateTL.Year<1880 ? null : taskList.DateTL.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),["DateType"]=taskList.DateType.ToString(),
				["IsRepeating"]=taskList.IsRepeating };
			if(isClearingDates) {
				body["ClearDates"]=true;
			}
			try {
				Take(taskList,TaskCalls.Save<JsonObject>(saved,apiOperation,body,TaskCalls.Path(_pathName,taskList.TaskListNum)).Value!,apiOperation);
			}
			catch(ApiException ex) when(ex.Code=="into_itself") {
				throw TaskCalls.MakeRefused(apiOperation,ex.Status,ex.Code,
					Lans.g("UserControlTasks","Cannot cut and paste a task list into itself.  Please move it into a different task list."),ex);
			}
		}

		///<summary>Deletes an empty list with its subscriptions. Refused in the program's words while something is in it, or it is a user's inbox.</summary>
		public static void Delete(long taskListNum) {
			ApiOperation apiOperation=ApiOperations.DeleteTaskList;
			try {
				TaskCalls.Save<ApiEmpty>(new object(),apiOperation,null,TaskCalls.Path(_pathName,taskListNum),() => Read(taskListNum).ETag,what:WHAT);
			}
			catch(ApiInUseException ex) {
				throw TaskCalls.MakeRefused(apiOperation,ex.Status,ex.Code,ex.UsedBy.Any(x => x.Kind=="TaskList")
					? Lans.g("TaskLists","Not allowed to delete task list because it still has child lists attached.")
					: Lans.g("TaskLists","Not allowed to delete task list because it still has child tasks attached."),ex);
			}
			catch(ApiException ex) when(ex.Code=="is_inbox") {
				throw TaskCalls.MakeRefused(apiOperation,ex.Status,ex.Code,Lans.g("TaskLists","Not allowed to delete task list because it is attached to a user inbox."),ex);
			}
		}

		///<summary>With the lists below it: their reminders are turned off, their subscribers removed, and they are nobody's inbox any more.</summary>
		public static void Archive(TaskList taskList) {
			Take(taskList,TaskCalls.Save<JsonObject>(new object(),ApiOperations.ArchiveTaskList,new JsonObject(),TaskCalls.Path(_pathName,taskList.TaskListNum)).Value!,
				ApiOperations.ArchiveTaskList);
		}

		public static void Unarchive(TaskList taskList) {
			Take(taskList,TaskCalls.Save<JsonObject>(new object(),ApiOperations.UnarchiveTaskList,new JsonObject(),TaskCalls.Path(_pathName,taskList.TaskListNum)).Value!,
				ApiOperations.UnarchiveTaskList);
		}

		private static ApiResponse<JsonObject> Read(long taskListNum) {
			ApiResponse<JsonObject> apiResponse=TaskCalls.Read<JsonObject>(ApiOperations.GetTaskList,TaskCalls.Path(_pathName,taskListNum));
			return apiResponse.ETag!="" ? apiResponse : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetTaskList.OperationId,"its ETag");
		}

		///<summary>The caller's list gets every column as it was stored.</summary>
		private static void Take(TaskList taskList,JsonObject jsonObject,ApiOperation apiOperation) {
			TaskList taskListStored=TaskCalls.ToRow<TaskList>(jsonObject,apiOperation);
			foreach(ApiRowField apiRowField in TaskTables.TaskList.Fields) {
				apiRowField.FieldInfo.SetValue(taskList,apiRowField.FieldInfo.GetValue(taskListStored));
			}
			TaskCalls.TakeSignals(jsonObject);
		}
		#endregion Lists

		#region Subscriptions
		///<summary>Subscribes the signed-in user, with the marks of the list's reminders. False: subscribed already.</summary>
		public static bool Subscribe(long taskListNum) {
			JsonObject body=new JsonObject { ["TaskListNum"]=taskListNum };
			if(PrefC.HasClinicsEnabled && Clinics.ClinicNum!=0) {
				body["ClinicNum"]=Clinics.ClinicNum;
			}
			try {
				TaskCalls.Save<JsonObject>(new object(),ApiOperations.CreateTaskSubscription,body);
				return true;
			}
			catch(ApiException ex) when(ex.Code=="already_subscribed") {
				return false;
			}
		}

		///<summary>Ends the user's subscription, or several when there are (older data), with the marks of the later reminders they follow no more.</summary>
		public static void Unsubscribe(long taskListNum,long userNum) {
			TaskSubscriptionList taskSubscriptionList=TaskCalls.Read<TaskSubscriptionList>(ApiOperations.ListTaskSubscriptions,null,null,
				("UserNum",userNum.ToString(CultureInfo.InvariantCulture)),("TaskListNum",taskListNum.ToString(CultureInfo.InvariantCulture))).Value!;
			foreach(ApiTaskSubscription apiTaskSubscription in taskSubscriptionList.Items) {
				Dictionary<string,long> dictPath=TaskCalls.Path("TaskSubscriptionNum",apiTaskSubscription.TaskSubscriptionNum??0);
				try {
					TaskCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteTaskSubscription,null,dictPath,
						() => TaskCalls.Read<JsonObject>(ApiOperations.GetTaskSubscription,dictPath).ETag,what:"subscription");
				}
				catch(ApiException ex) when(ex.Status==404) {
					continue;//ended on another computer meanwhile
				}
			}
		}
		#endregion Subscriptions

		#region The older repeating tasks, history
		///<summary>What opening the tab of a day, a week or a month does: see 3.2.5. Returns whether a list or task was made or deleted.</summary>
		public static bool RefreshDated(DateTime date,TaskDateType taskDateType) {
			TasksRefreshed tasksRefreshed=TaskCalls.Save<TasksRefreshed>(new object(),ApiOperations.RefreshDatedTasks,new RefreshDatedTasksRequest {
				Date=DateOnly.FromDateTime(date),DateType=taskDateType.ToString() }).Value!;
			return tasksRefreshed.TaskListNums.Count+tasksRefreshed.TaskNums.Count+tasksRefreshed.DeletedTaskListNums.Count+tasksRefreshed.DeletedTaskNums.Count>0;
		}

		///<summary>Deletes the history up to this time. Returns how many entries.</summary>
		public static long DeleteHistory(DateTime dateTimeThrough) {
			return TaskCalls.Save<TaskHistoryDeleted>(new object(),ApiOperations.DeleteTaskHistory,new DeleteTaskHistoryRequest {
				Through=PracticeClock.ToApi(dateTimeThrough)!.Value },timeout:TimeSpan.FromMinutes(10)).Value!.DeletedCount;
		}
		#endregion The older repeating tasks, history
	}
}
