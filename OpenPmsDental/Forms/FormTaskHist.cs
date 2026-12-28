using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using OpenPmsDental.UI;

namespace OpenPmsDental {
	public partial class FormTaskHist:FormODBase {
		public long TaskNum;
		///<summary>Contains all TaskHists for the given TaskNumCur. Does not include the "current" revision of non-deleted tasks.</summary>
		private List<TaskHist> _listTaskHistsAudit;
		///<summary>As it is now, null when it was deleted.</summary>
		private Task _task;
		private ScreenLoader<TaskEditAnswer> _screenLoader;
		///<summary>Both null: read from the database.</summary>
		private StoredTextNamer _storedTextNamer;
		private Func<long,string> _funcGetListName;

		public FormTaskHist() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormTaskHist_Load(object sender,EventArgs e) {
			if(TaskReads.IsOn()) {//READS-TASKS B4
				_screenLoader=new ScreenLoader<TaskEditAnswer>(SynchronizationContext.Current);
				FormClosed+=(x,y) => _screenLoader.Dispose();
				_screenLoader.Start(x => TaskEditScreen.ReadPartAsync(TaskNum,TaskEditParts.History,x),Reads_Draw,
					x => MsgBox.Show(this,x is ApiException apiException && apiException.Status==404 ? "Task has been deleted, no history can be retrieved." : "This could not be read. Please try again."));
				return;
			}
			_listTaskHistsAudit=TaskHists.GetArchivesForTask(TaskNum);
			_task=_listTaskHistsAudit.Count==0 ? null : Tasks.GetOne(TaskNum);
			FillGrid();
		}

		private void Reads_Draw(TaskEditAnswer taskEditAnswer) {
			_listTaskHistsAudit=(taskEditAnswer.History??new List<TaskHist>()).ToList();
			_task=taskEditAnswer.Task;
			_storedTextNamer=taskEditAnswer.CreateNamer(StoredTextNamer.GetIsShowingPaymentNums());
			RecordNameBook recordNameBook=TaskReferenceNames.GetBook(taskEditAnswer.References);
			//The task's own list is in the answer; one it was in before by its name when the answer has it, else by its number.
			_funcGetListName=x => x==taskEditAnswer.TaskList?.TaskListNum ? taskEditAnswer.TaskList.Descript : recordNameBook.Get(RecordKind.TaskList,x)?.Full??RecordReferenceText.Of(RecordKind.TaskList,x);
			FillGrid();
		}

		private void FillGrid() {
			gridTaskHist.BeginUpdate();
			gridTaskHist.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableTaskAudit","Create Date"),140);
			gridTaskHist.Columns.Add(col);
			col=new GridColumn(Lan.g("TableTaskAudit","Edit Date"),140);
			gridTaskHist.Columns.Add(col);
			col=new GridColumn(Lan.g("TableTaskAudit","Editing User"),80);
			gridTaskHist.Columns.Add(col);
			col=new GridColumn(Lan.g("TableTaskAudit","Changes"),100);
			gridTaskHist.Columns.Add(col);
			gridTaskHist.ListGridRows.Clear();
			for(int i=1;i<_listTaskHistsAudit.Count;i++) {
				TaskHist taskHist=_listTaskHistsAudit[i-1];
				TaskHist taskHistNext=_listTaskHistsAudit[i];
				GridRow row=new GridRow();//Row describes difference between current row and the Next row. Last row will be the last TaskHist compared to the current Task.
				if(taskHist.DateTimeEntry==DateTime.MinValue) {
					row.Cells.Add(_listTaskHistsAudit[i].DateTimeEntry.ToString());
				}
				else {
					row.Cells.Add(taskHist.DateTimeEntry.ToString());
				}
				row.Cells.Add(taskHist.DateTStamp.ToString());
				long userNum=taskHist.UserNumHist;
				if(userNum==0) {
					userNum=taskHist.UserNum;
				}
				row.Cells.Add(TaskHists.GetUserName(userNum));
				row.Cells.Add(TaskHists.GetChangesDescription(taskHist,taskHistNext,_funcGetListName));
				gridTaskHist.ListGridRows.Add(row);
			}
			//Compare the current task with the last hist entry (Add the "current revision" of the task if necessary.)
			if(_listTaskHistsAudit.Count<=0) {
				NameChanges();
				gridTaskHist.EndUpdate();
				return;
			}
			TaskHist taskHistLast=_listTaskHistsAudit[_listTaskHistsAudit.Count-1];
			if(_task!=null) {
				TaskHist taskHistNext=new TaskHist(_task);
				GridRow row=new GridRow();
				if(taskHistLast.DateTimeEntry==DateTime.MinValue) {
					row.Cells.Add(taskHistNext.DateTimeEntry.ToString());
				}
				else {
					row.Cells.Add(taskHistLast.DateTimeEntry.ToString());
				}
				row.Cells.Add(taskHistLast.DateTStamp.ToString());
				long userNum=taskHistLast.UserNumHist;
				if(userNum==0) {
					userNum=taskHistLast.UserNum;
				}
				row.Cells.Add(TaskHists.GetUserName(userNum));
				row.Cells.Add(TaskHists.GetChangesDescription(taskHistLast,taskHistNext,_funcGetListName));
				gridTaskHist.ListGridRows.Add(row);
			}
			NameChanges();
			gridTaskHist.EndUpdate();
		}

		///<summary>NAMES-2 (record-names-2.md, section 5.1): the Changes column with the records it names named ("This task was copied from task 88",
		///a description's references), read at once; the history is never rewritten.</summary>
		private void NameChanges() {
			int indexChanges=3;
			List<string> listChanges=gridTaskHist.ListGridRows.Select(x => x.Cells[indexChanges].Text).ToList();
			StoredTextNamer storedTextNamer=_storedTextNamer??new StoredTextNamer { IsShowingPaymentNums=StoredTextNamer.GetIsShowingPaymentNums() };
			List<string> listShown=storedTextNamer.Name(listChanges,listChanges.Select(x => StoredTextSource.TaskHistory()).ToList(),isShort:false);
			for(int i=0;i<gridTaskHist.ListGridRows.Count;i++) {
				gridTaskHist.ListGridRows[i].Cells[indexChanges].Text=listShown[i];
			}
		}

	}
}