// READS-TASKS, piece B4 (docs/port-notes/READS-TASKS.md, section 2 and part 6): Edit Task read through the OpenPMS API: one question for a task, whoever opens it, which then follows the events. What
// somebody types is never filled in again: the window says that the task has changed and offers Refresh, as before. Off in this build, where the database is read. The fields are filled by the same code
// either way (LoadTask).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FormTaskEdit {
		///<summary>Null: read from the database, or a new task.</summary>
		private TaskEditScreen? _taskEditScreen;
		///<summary>CLICKS: the version of _taskOld; "" when it was read from the database.</summary>
		private string _eTagShown="";
		///<summary>The list that a new task was begun in. Null: in none, or read from the database.</summary>
		private TaskListTreeRow? _taskListTreeRowOfNew;
		private readonly List<Control> _listControlsWaiting=new List<Control>();
		private Action? _actionWhenShown;
		private string _textTaskChanged="";

		///<summary>The window is open and its task has not come yet.</summary>
		private bool IsReadsWaiting => _taskEditScreen!=null && _taskEditScreen.Answer==null;

		///<summary>For a task by its number; null when it no longer exists. Read through the OpenPMS API, the window finds that out itself and says it.</summary>
		public static FormTaskEdit? CreateFor(long taskNum) {
			if(TaskReads.IsOn()) {
				return new FormTaskEdit(new Task { TaskNum=taskNum });
			}
			Task? task=Tasks.GetOne(taskNum);
			return task==null ? null : new FormTaskEdit(task);
		}

		#region What is asked
		private bool IsReadHere => !IsNew && TaskReads.IsOn();

		private bool _isShownBefore;

		///<summary>Before the controls have handles: later each one, and each one in it, tells Windows by itself that it is disabled, and draws itself again (as Edit Claim). The window itself may have its
		///handle already: Show with an owner makes it first.</summary>
		protected override void SetVisibleCore(bool value) {
			if(value && !_isShownBefore) {
				_isShownBefore=true;
				if(IsReadHere) {
					Reads_Disable(this);
				}
			}
			base.SetVisibleCore(value);
		}

		///<summary>Those that are enabled, until the task is there; not what says that it could not be read, and Refresh. Until Load the controls are the window's own, then they are in PanelClient.</summary>
		private void Reads_Disable(Control controlParent) {
			foreach(Control control in controlParent.Controls.Cast<Control>().ToList()) {
				if(control==PanelClient) {
					Reads_Disable(control);
				}
				else if(control.Enabled && control!=labelTaskChanged && control!=butRefresh && control!=PanelBorders) {
					control.Enabled=false;
					_listControlsWaiting.Add(control);
				}
			}
		}

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!IsReadHere) {
				return false;
			}
			_textTaskChanged=labelTaskChanged.Text;
			textTaskNum.Text=TaskCur.TaskNum.ToString();
			Reads_Disable(PanelClient);//what is not disabled yet
			_taskEditScreen=new TaskEditScreen(TaskCur.TaskNum,Security.CurUser.UserNum,Reads_Draw,Reads_TellNoAnswer,x => BeginInvoke(x),TimeProvider.System);
			_taskEditScreen.Start();
			return true;
		}

		private void Reads_Close() {
			_taskEditScreen?.Dispose();
		}
		#endregion What is asked

		#region What came
		private void Reads_Draw(TaskEditAnswer taskEditAnswer) {
			if(IsDisposed) {
				return;
			}
			if(_listControlsWaiting.Count>0) {
				using(new DrawPause(PanelClient)) {
					_listControlsWaiting.ForEach(x => x.Enabled=true);
					_listControlsWaiting.Clear();
					labelTaskChanged.Text=_textTaskChanged;
					Reads_Fill();
					gridMain.ScrollToEnd();
				}
				if(IsDisposed || DialogResult!=DialogResult.None) {
					return;//it said why, and closes
				}
				_actionWhenShown?.Invoke();
				_actionWhenShown=null;
				return;
			}
			if(!TaskCalls.IsSame(taskEditAnswer.Task,_taskOld)) {
				butRefresh.Visible=true;
				labelTaskChanged.Visible=true;
			}
			_taskOld=taskEditAnswer.Task.Copy();
			_eTagShown=taskEditAnswer.ETag;
			_storedTextNamer=taskEditAnswer.CreateNamer(StoredTextNamer.GetIsShowingPaymentNums());
			FillGrid();
			FillObject();
			FillTextAttachments();
			TaskAttachmentWindows.Refill(TaskCur.TaskNum);
		}

		///<summary>The fields from the newest answer: at the start, and when somebody clicks Refresh.</summary>
		private void Reads_Fill() {
			TaskCur=_taskEditScreen!.Answer!.Task.Copy();
			_taskOld=TaskCur.Copy();
			_eTagShown=_taskEditScreen.Answer.ETag;
			_taskList=GetTaskList();
			_storedTextNamer=_taskEditScreen.Answer.CreateNamer(StoredTextNamer.GetIsShowingPaymentNums());
			LoadTask();
			butRefresh.Visible=false;
			labelTaskChanged.Visible=false;
		}

		private void Reads_TellNoAnswer(bool isGone) {
			if(IsDisposed || _isTaskDeleted) {
				return;
			}
			if(isGone && !IsReadsWaiting) {
				SetFormToDeletedMode();
				return;
			}
			if(isGone) {
				_isAbort=true;
				MsgBox.Show(this,"The task no longer exists.");
				DialogResult=DialogResult.Cancel;
				Close();
				return;
			}
			if(IsReadsWaiting) {//else what is shown stays, and it is asked for again by itself
				labelTaskChanged.Text=Lan.g(this,"The task could not be read");
				labelTaskChanged.Visible=true;
				butRefresh.Visible=true;
			}
		}
		#endregion What came

		#region Where the fields come from
		private TaskList? GetTaskList() {
			if(_taskEditScreen==null && TaskReads.IsOn()) {//a new task: whose inbox the list is comes with it
				if(TaskCur.TaskListNum>0) {
					TaskSideWindows.TryRead(this,() => _taskListTreeRowOfNew=TaskClickReads.AskTree().Get(TaskCur.TaskListNum));
				}
				return _taskListTreeRowOfNew?.TaskList;
			}
			return _taskEditScreen==null ? TaskLists.GetOne(TaskCur.TaskListNum) : _taskEditScreen.Answer!.TaskList;
		}

		///<summary>The user whose inbox the task's list is, 0 for none.</summary>
		private long GetInboxUserNum() {
			if(_taskEditScreen==null && TaskReads.IsOn()) {
				return _taskListTreeRowOfNew?.InboxUserNums.FirstOrDefault()??0;
			}
			return _taskEditScreen==null ? TaskLists.GetMailboxUserNum(TaskCur.TaskListNum) : _taskEditScreen.Answer!.InboxUserNum;
		}

		private bool GetIsUnread(long userNum) {
			if(_taskEditScreen==null && TaskReads.IsOn()) {
				return false;//a new task: nobody has a mark yet
			}
			return _taskEditScreen==null ? TaskUnreads.IsUnread(userNum,TaskCur) : _taskEditScreen.Answer!.Task.IsUnread;
		}

		///<summary>What the task is about, in words, while it is about what the answer says. Null: somebody chose another patient or appointment here, or it is read from the database.</summary>
		private string? Reads_GetObjectText() {
			TaskEditAnswer? taskEditAnswer=_taskEditScreen?.Answer;
			if(taskEditAnswer==null || TaskCur.KeyNum<=0 || taskEditAnswer.Task.ObjectType!=TaskCur.ObjectType || taskEditAnswer.Task.KeyNum!=TaskCur.KeyNum) {
				return null;
			}
			if(TaskCur.ObjectType==TaskObjectType.Appointment) {
				return string.IsNullOrEmpty(taskEditAnswer.About?.AppointmentText) ? Lan.g(this,"(appointment deleted)") : taskEditAnswer.About.AppointmentText;
			}
			TaskCur.PatientName=string.IsNullOrEmpty(taskEditAnswer.About?.PatientName) ? Lan.g(this,"(patient deleted)") : taskEditAnswer.About.PatientName;
			return TaskCur.PatientName+" - "+TaskCur.KeyNum;
		}
		#endregion Where the fields come from
	}
}
