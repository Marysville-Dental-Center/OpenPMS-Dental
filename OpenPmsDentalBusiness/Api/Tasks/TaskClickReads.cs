// READS-TASKS, the rest (docs/port-notes/READS-TASKS.md, 6.4): what a click in the Tasks area, in Edit Task or in the filter asks for once, on the window's thread: a task with its notes and attachments, whom
// a task is about, and what is in a list before it is deleted or moved. From the database, or from the OpenPMS API once the area is read there. Each throws ApiException when it gets no answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	///<summary>Everything directly in a list, whatever a filter hides.</summary>
	public sealed class TaskListContents {
		///<summary>Done ones and reminders due later too.</summary>
		public List<Task> ListTasks { get; }
		///<summary>Archived ones too.</summary>
		public List<TaskList> ListTaskLists { get; }

		internal TaskListContents(List<Task> listTasks,List<TaskList> listTaskLists) {
			ListTasks=listTasks;
			ListTaskLists=listTaskLists;
		}
	}

	public static class TaskClickReads {
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(30);

		///<summary>Null when there is no such patient any more, and for 0.</summary>
		public static DbPatient? GetPatient(long patNum) {
			if(patNum==0) {
				return null;
			}
			return TaskReads.IsOn() ? ApiRows.Get<DbPatient>(patNum) : Patients.GetPat(patNum);
		}

		///<summary>Null when there is no such appointment any more, and for 0.</summary>
		public static DbAppointment? GetAppointment(long aptNum) {
			if(aptNum==0) {
				return null;
			}
			return TaskReads.IsOn() ? ApiRows.Get<DbAppointment>(aptNum) : Appointments.GetOneApt(aptNum);
		}

		///<summary>Through the OpenPMS API only: the task with its list, notes and attachments. Null when it was deleted.</summary>
		public static TaskEditAnswer? AskTask(long taskNum) {
			try {
				return TaskEditAnswer.Read(TaskCalls.Read<JsonObject>(ApiOperations.GetTaskEdit,TaskCalls.Path("TaskNum",taskNum),_timeout).Value!);
			}
			catch(ApiException ex) when(ex.Status==404 && ex.Code=="not_found") {
				return null;
			}
		}

		///<summary>Through the OpenPMS API only: every list.</summary>
		public static TaskListTreeAnswer AskTree() {
			return TaskListTreeAnswer.Read(TaskCalls.Read<JsonObject>(ApiOperations.GetTaskListTree,null,_timeout).Value!);
		}

		///<summary>READS-SETUP: every list, archived ones too, for a window's choices. Without what no choice shows (TaskTables.TaskListOfTree).</summary>
		public static List<TaskList> GetAllLists() {
			return TaskReads.IsOn() ? AskTree().Rows.Select(x => x.TaskList).ToList() : TaskLists.GetAll();
		}

		public static TaskListContents GetContents(long taskListNum) {
			if(!TaskReads.IsOn()) {
				return new TaskListContents(Tasks.RefreshChildren(taskListNum,true,DateTime.MinValue,Security.CurUser.UserNum,0,TaskType.All),
					TaskLists.RefreshChildren(taskListNum,Security.CurUser.UserNum,0,TaskType.All));
			}
			//Reminders that are due later come on their own tab alone.
			List<TaskViewAnswer> listAnswers=new[] { TaskViewTab.Main,TaskViewTab.Reminders }.SelectMany(x => AskPages(x,taskListNum)).ToList();
			return new TaskListContents(listAnswers.SelectMany(x => x.Tasks).Select(x => x.Task).DistinctBy(x => x.TaskNum).ToList(),
				listAnswers.SelectMany(x => x.Lists).Select(x => x.TaskList).DistinctBy(x => x.TaskListNum).ToList());
		}

		private static List<TaskViewAnswer> AskPages(TaskViewTab taskViewTab,long taskListNum) {
			TaskViewQuestion taskViewQuestion=new TaskViewQuestion { Tab=taskViewTab,TaskListNum=taskListNum,FinishedSince=new DateTime(1900,1,1),IncludeArchived=true,Filter=EnumTaskFilterType.None,
				Limit=TaskViewQuestion.LimitMax };
			List<TaskViewAnswer> listAnswers=new List<TaskViewAnswer>();
			int countTasks=0;
			while(true) {
				TaskViewAnswer taskViewAnswer=TaskViewAnswer.Read(TaskCalls.Read<JsonObject>(ApiOperations.GetTaskView,null,_timeout,
					taskViewQuestion.After(countTasks).ToQuery().Select(x => (x.Key,x.Value)).ToArray()).Value!);
				listAnswers.Add(taskViewAnswer);
				countTasks+=taskViewAnswer.Tasks.Count;
				if(!taskViewAnswer.HasMore || taskViewAnswer.Tasks.Count==0) {
					return listAnswers;
				}
			}
		}
	}
}
