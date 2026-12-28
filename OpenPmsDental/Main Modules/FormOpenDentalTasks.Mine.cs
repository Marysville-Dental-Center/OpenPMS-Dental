// READS-TASKS, piece B2 (docs/port-notes/READS-TASKS.md, part 6): the user's tasks in the main window when they are read through the OpenPMS API (MyTasksFollower): the figure beside Tasks, the
// reminders beside the schedule, and the pop-ups. Off in this build, where PreprocessForTasks and the refresh signals do it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>From the sign-in's stream until it ends; null when the tasks are not read through the API.</summary>
		private MyTasksFollower? _myTasksFollower;
		///<summary>What it said last. Null: nothing yet for this user and clinic.</summary>
		private IReadOnlyList<Task>? _listMyTasks;

		///<summary>On the UI thread, before the sign-in's stream starts.</summary>
		private void StartMyTasks(ApiEventStream apiEventStream,long userNum) {
			_myTasksFollower=new MyTasksFollower(Clinics.ClinicNum,userNum,TaskReads.ReadMyTasksAsync,ShowMyTasks,x => BeginInvoke(x),apiEventStream,TimeProvider.System);
			_myTasksFollower.Start();
		}

		///<summary>With the sign-in's subscriptions.</summary>
		private void EndMyTasks() {
			_myTasksFollower?.Dispose();
			_myTasksFollower=null;
			_listMyTasks=null;
		}

		private void ShowMyTasks(MyTasksNews myTasksNews) {
			if(_myTasksFollower==null || Security.CurUser==null) {
				return;//logged off meanwhile
			}
			_listMyTasks=myTasksNews.Tasks;
			FillMyTasks();
			ShowMyReminders();
			if(myTasksNews.IsFirst) {
				DateTime dateTimeNow=DateTime.Now;
				bool isTrackedByUser=PrefC.GetBool(PrefName.TasksNewTrackedByUser);
				_listTasksRemindersOverLimit=new List<Task>();
				List<Task> listDue=_listTasksReminders.FindAll(x => x.DateTimeEntry<=dateTimeNow && TaskReminderCatchUp.IsNewForUser(x,isTrackedByUser));
				_taskReminderCatchUp.Start(dateTimeNow,listDue);
				listDue.ForEach(PopupMyTask);
			}
			foreach(Task task in myTasksNews.Popups.Where(x => TaskReads.GetInfo(x)?.IsListArchived!=true)) {
				PopupMyTask(task);
			}
		}

		///<summary>With each pass of the signals' timer: another clinic, a reminder that came due, the next day. Asks nothing on this thread.</summary>
		private void CheckMyTasks() {
			if(_myTasksFollower?.SetClinic(Clinics.ClinicNum)==true) {//what is held is the other clinic's
				_listMyTasks=null;
				_listTasksReminders=null;
				_listTaskNumsNormal=null;
			}
			if(_myTasksFollower==null || _listMyTasks==null) {
				RefreshTasksNotification();
				return;
			}
			FillMyTasks();
			List<Task> listDue=new List<Task>();
			if(_myTasksFollower.IsSettled) {
				listDue=_taskReminderCatchUp.GetDue(_listTasksReminders,DateTime.Now,PrefC.GetInt(PrefName.ProcessSigsIntervalInSecs),PrefC.GetBool(PrefName.TasksNewTrackedByUser));
			}
			if(listDue.Count>0) {
				UserControlTasks.RefreshTasksForAllInstances(listDue.Select(x => new Signalod { IType=InvalidType.TaskList,FKey=x.TaskListNum,FKeyType=KeyType.Undefined }).ToList());
				listDue.ForEach(PopupMyTask);
			}
			else {
				_listTasksRemindersOverLimit.RemoveAll(x => !_listTasksReminders.Exists(y => y.TaskNum==x.TaskNum));//done or moved meanwhile
				_listTasksRemindersOverLimit.ToList().ForEach(PopupMyTask);
			}
			if(_dateReminderRefresh.Date<DateTime.Today) {
				ShowMyReminders();
			}
		}

		private void FillMyTasks() {
			MyTasksShown myTasksShown=MyTasksShown.Make(_listMyTasks!,PrefC.GetBool(PrefName.TasksNewTrackedByUser),PrefC.GetBool(PrefName.TasksUseRepeating),DateTime.Now);
			_listTaskNumsNormal=myTasksShown.TaskNumsNew;
			_listTasksReminders=myTasksShown.Reminders;
			RefreshTasksNotification();
		}

		private void ShowMyReminders() {
			controlAppt.RefreshReminders(_listTasksReminders);
			_dateReminderRefresh=DateTime.Today;
		}

		private void PopupMyTask(Task task) {
			if(Application.OpenForms.OfType<FormTaskEdit>().Any(x => x.TaskCur?.TaskNum==task.TaskNum)) {
				return;
			}
			TaskPopupHelper(task,null);
		}
	}
}
