using OpenPmsDental.UI;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormTaskSubscribers:FormODBase {
		public Task TaskForSubscribers;
		private ScreenLoader<TaskEditAnswer> _screenLoader;

		public FormTaskSubscribers() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormTaskSubscribers_Shown(object sender,EventArgs e) {
			if(TaskReads.IsOn()) {//READS-TASKS B4
				_screenLoader=new ScreenLoader<TaskEditAnswer>(SynchronizationContext.Current);
				FormClosed+=(x,y) => _screenLoader.Dispose();
				_screenLoader.Start(x => TaskEditScreen.ReadPartAsync(TaskForSubscribers.TaskNum,TaskEditParts.Readers,x),
					x => FillGrid(x.Readers.Select(y => (userName:Userods.GetName(y.UserNum),unread:y.IsUnread ? "Unread" : "Read")).OrderBy(y => y.unread,StringComparer.Ordinal).ToList()),
					x => MsgBox.Show(this,x is ApiException apiException && apiException.Status==404 ? "The task no longer exists." : "This could not be read. Please try again."));
				return;
			}
			FillGrid(GetFromDb(TaskForSubscribers.TaskNum));
		}

		private static List<(string userName,string unread)> GetFromDb(long taskNum) {
			return TaskUnreads.GetForTask(taskNum).Rows.Cast<DataRow>().Select(x => (x["User"].ToString(),x["Unread"].ToString())).ToList();
		}

		private void FillGrid(List<(string userName,string unread)> listReaders) {
			gridODSubscribers.BeginUpdate();
			gridODSubscribers.Columns.Clear();
			GridColumn gridColumn;
			GridRow gridRow;
			gridColumn=new GridColumn("User",-1);
			gridColumn.IsWidthDynamic=true;
			gridODSubscribers.Columns.Add(gridColumn);
			gridColumn=new GridColumn("Read",55,HorizontalAlignment.Center);
			gridODSubscribers.Columns.Add(gridColumn);
			gridODSubscribers.ListGridRows.Clear();
			for(int i=0;i<listReaders.Count;i++) {
				gridRow=new GridRow();
				gridRow.Cells.Add(listReaders[i].userName);
				gridRow.Cells.Add(listReaders[i].unread);
				gridODSubscribers.ListGridRows.Add(gridRow);
			}
			gridODSubscribers.EndUpdate();
		}

	}
}