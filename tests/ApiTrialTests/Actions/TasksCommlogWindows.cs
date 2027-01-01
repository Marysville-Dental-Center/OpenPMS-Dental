// Tasks and commlogs: the rows its actions stand on, and the clicks in its windows. Most of them are not modal, so that the harness's timer does not answer them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.TasksArea;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	internal static class TasksCommlogRows {
		///<summary>What the windows look at, set by every action, since the one before may have changed it.</summary>
		public static void Start(TrialContext trialContext) {
			PrefT.UpdateBool(PrefName.TasksNewTrackedByUser,false);
			PrefT.UpdateBool(PrefName.TasksUseRepeating,false);
			PrefT.UpdateBool(PrefName.TasksForApptAllowMultiple,true);
			PrefT.UpdateBool(PrefName.CommLogAutoSave,false);
			PrefT.UpdateLong(PrefName.TaskAttachmentCategory,Defs.GetDefsForCategory(DefCat.ImageCats,true).First().DefNum);
			trialContext.Keys["other user"]=GetOther().UserNum;
		}

		///<summary>Somebody else at the office: the administrator, or the front desk when the administrator does the action.</summary>
		private static Userod GetOther() {
			return Userods.GetUserByName(Security.CurUser.UserName==TrialUser.Administrator ? TrialUser.FrontDesk : TrialUser.Administrator,false);
		}

		///<summary>A list with a list below it, and one beside them. The other user reads both trees.</summary>
		public static void ArrangeLists(TrialContext trialContext) {
			Start(trialContext);
			trialContext.Keys["upper"]=AddList("Front office",0);
			trialContext.Keys["list"]=AddList("Calls to make",trialContext.Keys["upper"]);
			trialContext.Keys["second"]=AddList("Hygiene",0);
			Subscribe(trialContext.Keys["other user"],trialContext.Keys["upper"]);
			Subscribe(trialContext.Keys["other user"],trialContext.Keys["second"]);
		}

		///<summary>A task of the user, about a patient, in the lower list.</summary>
		public static void ArrangeTask(TrialContext trialContext) {
			ArrangeLists(trialContext);
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
			trialContext.Keys["task"]=AddTask(trialContext.Keys["list"],trialContext.Keys["patient"]);
		}

		public static void ArrangeDoneTask(TrialContext trialContext) {
			ArrangeTask(trialContext);
			Task task=Tasks.GetOne(trialContext.Keys["task"]);
			Task taskOld=task.Copy();
			task.TaskStatus=TaskStatusEnum.Done;
			task.DateTimeFinished=DateTime.Today.AddDays(-1).AddHours(15);
			Tasks.Update(task,taskOld);
		}

		public static void ArrangeNote(TrialContext trialContext) {
			ArrangeTask(trialContext);
			trialContext.Keys["note"]=AddNote(trialContext.Keys["task"],Security.CurUser.UserNum);
		}

		///<summary>A reminder that comes back every week.</summary>
		public static void ArrangeReminder(TrialContext trialContext) {
			ArrangeLists(trialContext);
			trialContext.Keys["task"]=TaskT.CreateTask(taskListNum:trialContext.Keys["list"],descript:"Order gloves",dateTimeEntry:DateTime.Today.AddDays(-1).AddHours(9),
				userNum:Security.CurUser.UserNum,priorityDefNum:GetPriorities().Last().DefNum,reminderGroupId:"TRIALREMINDER1",reminderType:TaskReminderType.Daily,reminderFrequency:7).TaskNum;
		}

		public static long AddList(string descript,long parent) {
			return TaskListT.CreateTaskList(descript,parent,globalTaskFilterType:EnumTaskFilterType.Default).TaskListNum;
		}

		public static long AddTask(long taskListNum,long patNum=0,string descript="Call about the crown",long userNum=0) {
			return TaskT.CreateTask(taskListNum:taskListNum,keyNum:patNum,descript:descript,objectType:patNum==0 ? TaskObjectType.None : TaskObjectType.Patient,
				dateTimeEntry:DateTime.Today.AddDays(-2).AddHours(9),userNum:userNum==0 ? Security.CurUser.UserNum : userNum,priorityDefNum:GetPriorities().First().DefNum).TaskNum;
		}

		///<summary>It was written two days ago (an insert takes the time of the database).</summary>
		public static long AddNote(long taskNum,long userNum,string note="No answer at noon") {
			TaskNote taskNote=new TaskNote { TaskNum=taskNum,UserNum=userNum,Note=note };
			TaskNotes.Insert(taskNote);
			taskNote.DateTimeNote=DateTime.Today.AddDays(-2).AddHours(12);
			TaskNotes.Update(taskNote);
			return taskNote.TaskNoteNum;
		}

		public static void Subscribe(long userNum,long taskListNum) {
			TaskSubscriptionT.CreateTaskSubscription(userNum:userNum,taskListNum:taskListNum);
		}

		public static List<Def> GetPriorities() {
			return Defs.GetDefsForCategory(DefCat.TaskPriorities,true);
		}

		public static void SetInbox(long userNum,long taskListNum) {
			DataCore.NonQ("UPDATE userod SET TaskListInBox="+POut.Long(taskListNum)+" WHERE UserNum="+POut.Long(userNum));
			Userods.RefreshCache();
			if(userNum==Security.CurUser.UserNum) {
				Security.CurUser=Userods.GetUser(userNum);
			}
		}

		public static Task GetTask(TrialContext trialContext) {
			return Tasks.GetOne(trialContext.Keys["task"]);
		}
	}

	internal static class TasksCommlogWindows {
		#region Windows that are not modal
		///<summary>Lets the windows do what they have waiting.</summary>
		public static void Settle() {
			for(int i=0;i<10;i++) {
				Application.DoEvents();
				FrmODBase.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>The window of this kind that was opened last, as x.Windows does for a modal one. It is closed after the action, if that did not.</summary>
		public static void InWindow<T>(TrialContext trialContext,Action<T> action) where T:Form {
			Settle();
			T? form=Application.OpenForms.OfType<T>().LastOrDefault(x => !x.IsDisposed);
			if(form==null) {
				trialContext.Say("Not opened",typeof(T).Name);
				return;
			}
			InWindow(trialContext,form,action);
		}

		public static void InWindow<T>(TrialContext trialContext,T form,Action<T> action) where T:Form {
			trialContext.Say("Window",typeof(T).Name);
			WindowParts.WaitForReads();//it opens with its fields off, before what it shows is there
			try {
				action(form);
			}
			catch(ControlIsOffException ex) {
				trialContext.Say("Not possible",ex.Message);
			}
			Settle();
			if(!form.IsDisposed) {
				form.Close();
				Settle();
			}
			trialContext.Say(typeof(T).Name+" closed with",form.DialogResult);
			if(!form.IsDisposed) {
				form.Dispose();//one that would not close is not left for the next action
			}
		}
		#endregion Windows that are not modal

		///<summary>The marks and lines that a task's window saves in the background belong to the action, too: the harness waits for BackgroundSaves.Shared.</summary>
		public static void CountBackgroundSaves() {
			TaskSaves.Background=BackgroundSaves.Shared;
		}

		#region Edit Task
		public static void EditTask(TrialContext trialContext,Task task,Action<FormTaskEdit> action) {
			CountBackgroundSaves();
			FormTaskEdit formTaskEdit=new FormTaskEdit(task);
			formTaskEdit.Show();
			InWindow(trialContext,formTaskEdit,action);
		}

		///<summary>A new task as the task lists and the appointment's window start it.</summary>
		public static void EditNewTask(TrialContext trialContext,Action<Task> actionStart,Action<FormTaskEdit> action) {
			CountBackgroundSaves();
			Task task=new Task { TaskListNum=-1 };
			Tasks.InsertForEdit(task);
			Task taskOld=task.Copy();
			task.UserNum=Security.CurUser.UserNum;
			actionStart(task);
			FormTaskEdit formTaskEdit=new FormTaskEdit(task,taskOld) { IsNew=true };
			formTaskEdit.Show();
			InWindow(trialContext,formTaskEdit,action);
		}

		public static void Save(object window) {
			Press(window,"butSave_Click");
		}

		public static void Check(FormTaskEdit formTaskEdit,string checkBox,bool isChecked) {
			OpenPmsDental.UI.CheckBox checkBoxFound=Get<OpenPmsDental.UI.CheckBox>(formTaskEdit,checkBox);
			if(!checkBoxFound.Enabled) {
				throw new ControlIsOffException(checkBox+" is off in FormTaskEdit");
			}
			checkBoxFound.Checked=isChecked;
			Press(formTaskEdit,checkBox+"_Click");
		}

		///<summary>Send To, with these lists; several only for a new task.</summary>
		public static void SendTo(TrialContext trialContext,FormTaskEdit formTaskEdit,params long[] arrayTaskListNums) {
			trialContext.Windows[nameof(FormTaskListSelect)]=form => {
				if(arrayTaskListNums.Length>1) {
					Get<OpenPmsDental.UI.CheckBox>(form,"checkMulti").Checked=true;
					Press(form,"checkMulti_CheckedChanged");
				}
				Get<OpenPmsDental.UI.CheckBox>(form,"checkIncludeAll").Checked=true;
				Press(form,"FillGrid");
				GridOD gridOD=Get<GridOD>(form,"gridMain");
				for(int i=0;i<gridOD.ListGridRows.Count;i++) {
					gridOD.SetSelected(i,arrayTaskListNums.Contains((gridOD.ListGridRows[i].Tag as TaskList)?.TaskListNum??0));
				}
				Press(form,"butOK_Click");
			};
			Press(formTaskEdit,"butSend_Click");
		}

		///<summary>Add Note, and what is typed there.</summary>
		public static void AddNote(TrialContext trialContext,FormTaskEdit formTaskEdit,string note) {
			Press(formTaskEdit,"butAddNote_Click");
			TypeNote(trialContext,note);
		}

		public static void TypeNote(TrialContext trialContext,string note) {
			InWindow<FormTaskNoteEdit>(trialContext,form => {
				Type(form,"textNote",note);
				Save(form);
			});
		}

		///<summary>A double-click on the note.</summary>
		public static void OpenNote(FormTaskEdit formTaskEdit,long taskNoteNum) {
			SelectRow(formTaskEdit,x => x is TaskNote taskNote && taskNote.TaskNoteNum==taskNoteNum,isDoubleClick:true);
		}
		#endregion Edit Task

		#region The task lists
		///<summary>The task lists in a window of their own, with this tab open and, if not 0, the list that was clicked there. A task's window that is still open is closed after.</summary>
		public static void InLists(TrialContext trialContext,UserControlTasksTab userControlTasksTab,long taskListNum,Action<UserControlTasks> action) {
			CountBackgroundSaves();
			using Form form=new Form { Width=900,Height=600,ShowInTaskbar=false };
			UserControlTasks userControlTasks=new UserControlTasks { Dock=DockStyle.Fill };
			form.Controls.Add(userControlTasks);
			form.Show();
			userControlTasks.InitializeOnStartup();
			GoTo(userControlTasks,userControlTasksTab,taskListNum);
			try {
				action(userControlTasks);
			}
			catch(ControlIsOffException ex) {
				trialContext.Say("Not possible",ex.Message);
			}
			Settle();
			foreach(Form formLeft in Application.OpenForms.Cast<Form>().Where(x => x is FormTaskEdit || x is FormTaskNoteEdit || x is FormTaskAttachments || x is FormTaskAttachmentEdit).Reverse().ToList()) {
				trialContext.Say("Left open",formLeft.GetType().Name);
				formLeft.Dispose();
			}
			form.Close();
		}

		///<summary>Clicks a tab, and then the way down to a list.</summary>
		public static void GoTo(UserControlTasks userControlTasks,UserControlTasksTab userControlTasksTab,long taskListNum) {
			userControlTasks.TaskTab=userControlTasksTab;
			List<TaskList> listTaskLists=new List<TaskList>();
			if(taskListNum!=0) {
				listTaskLists.Add(TaskLists.GetOne(taskListNum));
			}
			Set(userControlTasks,"_listTaskListTreeHistory",listTaskLists);
			Press(userControlTasks,"FillGrid",null,false,false);
			Settle();
		}

		///<summary>An item of the menu that a right-click opens, if it is on.</summary>
		public static void Click(UserControlTasks userControlTasks,string menuItem) {
			Press(userControlTasks,"menuEdit_Popup",userControlTasks,new CancelEventArgs());
			ToolStripItem toolStripItem=Get<ToolStripItem>(userControlTasks,menuItem);
			if(!toolStripItem.Enabled || !toolStripItem.Available) {
				throw new ControlIsOffException(menuItem+" is off in UserControlTasks");
			}
			Press(userControlTasks,menuItem+"_Click");
		}

		public static void SelectTask(UserControlTasks userControlTasks,long taskNum) {
			SelectRow(userControlTasks,x => x is Task task && task.TaskNum==taskNum);
		}

		public static void SelectList(UserControlTasks userControlTasks,long taskListNum) {
			SelectRow(userControlTasks,x => x is TaskList taskList && taskList.TaskListNum==taskListNum);
		}

		private static void SelectRow(object window,Func<object?,bool> funcIsRow,bool isDoubleClick=false) {
			GridOD gridOD=Get<GridOD>(window,"gridMain");
			int index=gridOD.ListGridRows.ToList().FindIndex(x => funcIsRow(x.Tag));
			if(index==-1) {
				throw new ControlIsOffException("The row is not in the grid of "+window.GetType().Name);
			}
			gridOD.SetAll(false);
			gridOD.SetSelected(index,true);
			if(isDoubleClick) {
				Press(window,"gridMain_CellDoubleClick",gridOD,new ODGridClickEventArgs(0,index,MouseButtons.Left));
			}
		}

		public static void SayRows(TrialContext trialContext,UserControlTasks userControlTasks) {
			trialContext.Say("Rows",string.Join("; ",Get<GridOD>(userControlTasks,"gridMain").ListGridRows.Select(x => (x.Tag as Task)?.Descript??(x.Tag as TaskList)?.Descript??"")));
		}
		#endregion The task lists
	}
}
