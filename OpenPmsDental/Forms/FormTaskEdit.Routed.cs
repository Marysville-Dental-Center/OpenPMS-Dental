// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 4.2 and section 7): Edit Task saved through the OpenPMS API: each button is one call. A new task has no row while its
// window is open: what was added to it stays here until it is saved, and Cancel writes nothing.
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
	public partial class FormTaskEdit {
		///<summary>More lists a new task is filed in, chosen before its window opened. Used through the OpenPMS API; otherwise the caller copies the task afterwards (SaveCopy).</summary>
		public List<long> ListTaskListNumsCopyTo { get; set; }=new List<long>();
		///<summary>The notes and attachments of a task that is not stored yet, with the number its attachment windows are found by.</summary>
		private readonly TaskPending _taskPending=new TaskPending();
		///<summary>What Send To and Reply save beside the fields, until the save is done or refused.</summary>
		private List<long> _listTaskListNumsSentTo=new List<long>();
		private bool _isSending;
		private List<long> _listSignalNumsSaved=new List<long>();
		private bool _isMarkTaken;

		///<summary>A new task without a row.</summary>
		private bool IsPending => IsNew && TaskCalls.IsOn();

		private List<TaskNote> GetTaskNotes() {
			return IsPending ? _taskPending.ListTaskNotes : _taskEditScreen?.Answer?.Notes.ToList()??TaskNotes.GetForTask(TaskCur.TaskNum);
		}

		///<summary>An attachment goes on the task as it is stored: while another patient or kind was picked and not saved, it could not be added. A new task keeps its attachments until Save.</summary>
		private bool Routed_CanOpenAttachments() {
			if(IsPending || checkIsReadOnly.Checked || (TaskCur.ObjectType==_taskOld.ObjectType && TaskCur.KeyNum==_taskOld.KeyNum)) {
				return true;
			}
			MsgBox.Show(this,"You changed whom this task is about. Save the task first, then open it again to add attachments.");
			return false;
		}

		///<summary>A document of an attachment is one patient's, so a new task stays about that patient while it has one.</summary>
		private bool Routed_CanChangePatient() {
			if(!IsPending || !GetTaskAttachments().Exists(x => x.DocNum>0)) {
				return true;
			}
			MsgBox.Show(this,"This task has a document of its patient attached. Delete that attachment first, then change whom the task is about.");
			return false;
		}

		private List<TaskAttachment> GetTaskAttachments() {
			return IsPending ? _taskPending.ListTaskAttachments
				: _taskEditScreen?.Answer?.Attachments.Select(x => x.TaskAttachment).ToList()??TaskAttachments.GetManyByTaskNum(TaskCur.TaskNum);
		}

		private void PrepareNoteWindow() {
			_formTaskNoteEdit.ListTaskNotesPending=IsPending ? _taskPending.ListTaskNotes : null;
			_formTaskNoteEdit.TaskEditScreenCur=_taskEditScreen;
		}

		#region Save
		///<summary>Saves the task as the fields have it. False, with the refusal shown and nothing written, when it was refused.</summary>
		private bool Routed_SaveTask() {
			bool isTrackedByUser=PrefC.GetBool(PrefName.TasksNewTrackedByUser);
			bool isDone=TaskCur.TaskStatus==TaskStatusEnum.Done;
			List<long> listTaskListNumsCopyTo=_listTaskListNumsSentTo.Concat(IsNew ? ListTaskListNumsCopyTo : new List<long>()).ToList();
			TaskAnswer? taskAnswer=null;
			Cursor=Cursors.WaitCursor;
			using ApiSaveScope? apiSaveScope=UserControlTasks.BeginSaveOfOpen();//READS-TASKS B4: this window closes, the list behind it stays
			try {
				if(IsNew) {
					taskAnswer=TaskSaves.Create(this,TaskCur,_taskPending.ListTaskNotes,_taskPending.ListTaskAttachments,listTaskListNumsCopyTo,
						isMarkUnread:isTrackedByUser && checkNew.Checked && !isDone);
				}
				else {
					TaskChangeOptions taskChangeOptions=new TaskChangeOptions { ETagShown=_eTagShown,ListTaskListNumsCopyTo=listTaskListNumsCopyTo,
						IsDateTimeFinishedTyped=textDateTimeFinished.Text!="" && PIn.DateT(textDateTimeFinished.Text)!=_taskOld.DateTimeFinished };
					//Of a task that is not done each note told its readers as it was saved; of one that was done it told nobody (KeepDone), so opening it again does.
					taskChangeOptions.IsNotify=(_isSending && (DidNotesChange || !TaskCur.Equals(_taskOld) || _hasStatusChanged)) || (DidNotesChange && !isDone && _taskOld.TaskStatus==TaskStatusEnum.Done);
					taskChangeOptions.IsNotesChanged=DidNotesChange;
					//By the New box; the API keeps a reminder due later unread, so that it pops up. Where new is shared by all, the user's own mark goes whatever the box says.
					taskChangeOptions.IsMarkUnread=!isDone && isTrackedByUser && checkNew.Checked && !_startedInOthersInbox;
					taskChangeOptions.IsMarkRead=!isDone && !taskChangeOptions.IsMarkUnread;
					taskAnswer=TaskSaves.Update(this,TaskCur,_taskOld,taskChangeOptions);
				}
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				SetupListsL.ShowRefusal(ex);
				return false;
			}
			Cursor=Cursors.Default;
			_isMarkTaken=true;
			_listSignalNumsSaved=taskAnswer?.ListSignalNums??new List<long>();
			if(IsNew) {
				_listTaskNotes.ForEach(x => x.TaskNum=TaskCur.TaskNum);
			}
			OpenOwnCopy(taskAnswer?.OwnInboxTaskNum??0);
			return true;
		}

		///<summary>A task sent to more lists, one of them the user's own inbox: that copy opens at once, as it pops up for nobody.</summary>
		private void OpenOwnCopy(long taskNum) {
			FormTaskEdit? formTaskEdit=taskNum==0 ? null : CreateFor(taskNum);
			if(formTaskEdit==null) {
				return;
			}
			formTaskEdit.Show();//Non-modal.
			UserControlTasks.RefillLocalTaskGrids(formTaskEdit.TaskCur,_listTaskNotes,null);
		}

		///<summary>This program's own lists show what was saved; the API tells the other computers.</summary>
		private void Routed_RefillLocal(bool canKeepTask=true) {
			UserControlTasks.RefillLocalTaskGrids(TaskCur,_listTaskNotes,_listSignalNumsSaved,canKeepTask);
			_listSignalNumsSaved=new List<long>();
		}
		#endregion Save

		#region Notes, delete, closing
		///<summary>A note was added, changed or deleted: it is stored, or waits here with its new task.</summary>
		private void Routed_NoteSaved(TaskAnswer? taskAnswer) {
			if(IsPending || taskAnswer==null) {
				return;
			}
			if(!TaskCalls.IsSame(taskAnswer.Task,_taskOld)) {//someone else changed the task
				butRefresh.Visible=true;
				labelTaskChanged.Visible=true;
			}
			_listSignalNumsSaved=taskAnswer.ListSignalNums;
			Routed_RefillLocal();
		}

		///<summary>Returns false when the task was not deleted.</summary>
		private bool Routed_Delete(out int countDocuments) {
			countDocuments=GetTaskAttachments().Count(x => x.DocNum>0);
			using ApiSaveScope? apiSaveScope=UserControlTasks.BeginSaveOfOpen();//READS-TASKS B4
			return IsPending || SetupListsL.TrySave(() => TaskSaves.Delete(TaskCur.TaskNum,isNotesChanged:DidNotesChange));
		}

		///<summary>The window closes. Where new is shared by all, the user's own mark goes, whatever the button. Without Save after its notes were changed: the history gets its
		///entry; a task that was done is opened again, and its readers are told.</summary>
		private void Routed_Closing() {
			if(!PrefC.GetBool(PrefName.TasksNewTrackedByUser) && !_isMarkTaken && !IsDeletedHere && Security.CurUser!=null) {
				TaskSaves.TakeOwnMark(TaskCur,isBackground:true);
			}
			if(DialogResult==DialogResult.OK || IsNew || !DidNotesChange || IsDeletedHere) {
				return;
			}
			bool isDone=_taskOld.TaskStatus==TaskStatusEnum.Done;
			if(!isDone || butRefresh.Visible || checkDone.Checked) {
				TaskSaves.CloseNotes(TaskCur.TaskNum);
				return;
			}
			Task taskReopened=_taskOld.Copy();
			taskReopened.TaskStatus=TaskStatusEnum.Viewed;
			try {
				_listSignalNumsSaved=TaskSaves.Update(this,taskReopened,_taskOld,new TaskChangeOptions { IsNotify=true,IsNotesChanged=true })?.ListSignalNums??new List<long>();
			}
			catch(ApiException ex) {//as before: the user leaves a task that someone else changed
				ApiLog.Write("MA-ROUTE-TASKS: a done task with a new note was not opened again: "+ex.ToLogLine());
				TaskSaves.CloseNotes(TaskCur.TaskNum);
				return;
			}
			taskReopened.ParentDesc=TaskCur.ParentDesc;
			taskReopened.PatientName=TaskCur.PatientName;
			TaskCur=taskReopened;
			Routed_RefillLocal();
		}
		#endregion Notes, delete, closing
	}

	///<summary>What was added to a new task before it is stored.</summary>
	public sealed class TaskPending {
		private static long _numLast;
		///<summary>Below 0, and another one for each window: a task's attachment windows are found by its number, which this one does not have yet.</summary>
		public long NumOfWindows { get; }=System.Threading.Interlocked.Decrement(ref _numLast);
		public List<TaskNote> ListTaskNotes { get; }=new List<TaskNote>();
		public List<TaskAttachment> ListTaskAttachments { get; }=new List<TaskAttachment>();
	}
}
