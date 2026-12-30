// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 4.3 and section 7): what the task lists save through the OpenPMS API: a task pasted or deleted, a list moved, the tabs
// of a day, a week or a month. The questions and refusals before a save are the ones of UserControlTasks.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class UserControlTasks {
		private DateTime _dateTimeDatedFailed;

		///<summary>taskNew: the task of the clipboard as it is to be here. False: nothing was pasted, and the clipboard stays.</summary>
		private bool Routed_PasteTask(Task taskNew) {
			TaskAnswer? taskAnswer=null;
			if(_wasCut) {
				if(_taskClip.TaskListNum==taskNew.TaskListNum) {
					return false;//Nothing to do.
				}
				if(!SetupListsL.TrySave(() => taskAnswer=TaskSaves.Update(_taskClip,taskNew,_taskClip,new TaskChangeOptions { Reason=TaskChangeReason.Cut },
					Lan.g("Tasks","Not allowed to move because the task has been altered by someone else."))))
				{
					FillGrid();
					return false;
				}
			}
			else if(!SetupListsL.TrySave(() => taskAnswer=TaskSaves.Copy(_taskClip,taskNew))) {
				return false;
			}
			RefillLocalTaskGrids(taskAnswer!.Task,TaskReads.IsOn() ? new List<TaskNote>() : TaskNotes.GetForTask(taskAnswer.Task.TaskNum),taskAnswer.ListSignalNums);//read through the API the open tab brings them
			return true;
		}

		private void Routed_DeleteTask(Task task) {
			int countDocuments=TaskReads.IsOn() ? _listTaskAttachments.Count(x => x.TaskNum==task.TaskNum && x.DocNum>0) : TaskAttachments.GetCountDocumentForTaskNum(task.TaskNum);
			if(!SetupListsL.TrySave(() => TaskSaves.Delete(task.TaskNum))) {
				return;
			}
			if(countDocuments>0) {
				MsgBox.Show(this,"This task has linked document(s). The task attachments have been deleted and the documents can be deleted via the imaging module, if desired.");
			}
			RefillLocalTaskGrids(task,_listTaskNotes.FindAll(x => x.TaskNum==task.TaskNum),new List<long>(),false);
		}

		///<summary>taskListNew: the list of the clipboard as it is to be here. isInMainOrUser: the lists below keep their dates.</summary>
		private bool Routed_MoveList(TaskList taskListNew,bool isInMainOrUser) {
			long parentOld=_taskListClip.Parent;
			if(!SetupListsL.TrySave(() => TaskListSaves.Move(_taskListClip,taskListNew,parentOld,isClearingDates:!isInMainOrUser))) {
				FillGrid();
				return false;
			}
			return true;
		}

		///<summary>The tab of a day, a week or a month at its trunk: its repeating lists and tasks are brought to the period first. Returns whether anything changed. This runs with
		///every refresh, so while the API is away the tab shows what there is, without a message, and it is not asked again for a minute.</summary>
		private bool Routed_RefreshDated(DateTime date) {
			if(!PrefC.GetBool(PrefName.TasksUseRepeating) || (DateTime.Now-_dateTimeDatedFailed).Duration()<TimeSpan.FromMinutes(1)) {
				return false;
			}
			TaskDateType taskDateType=tabControl.SelectedTab==tabDate ? TaskDateType.Day : tabControl.SelectedTab==tabWeek ? TaskDateType.Week : TaskDateType.Month;
			try {
				return TaskListSaves.RefreshDated(date,taskDateType);
			}
			catch(ApiException ex) {
				_dateTimeDatedFailed=DateTime.Now;
				ApiLog.Write("MA-ROUTE-TASKS: the repeating tasks were not brought to the period: "+ex.ToLogLine());
				return false;
			}
		}
	}
}
