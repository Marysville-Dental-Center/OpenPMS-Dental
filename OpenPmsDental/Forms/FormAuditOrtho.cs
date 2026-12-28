using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using System.Linq;

namespace OpenPmsDental {
	public partial class FormAuditOrtho:FormODBase {
		///<summary>Should be passed in from calling function.</summary>
		public SortedDictionary<DateTime,List<AuditLine>> DictDateOrthoLogs;
		///<summary>The changes of the patient's fields, which belong to no date of service.</summary>
		public List<AuditLine> ListAuditLines;

		public FormAuditOrtho() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			DictDateOrthoLogs=new SortedDictionary<DateTime,List<AuditLine>>();
			ListAuditLines=new List<AuditLine>();
		}

		private void FormAuditOrtho_Load(object sender,EventArgs e) {
			FillGridDates();
			FillGridMain();
		}

		private void FillGridDates() {
			gridHist.BeginUpdate();
			gridHist.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g("TableOrthoAudit","Date"),70);
			gridHist.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoAudit","Entries"),50,HorizontalAlignment.Center);
			gridHist.Columns.Add(col);
			gridHist.ListGridRows.Clear();
			GridRow row;
			foreach(DateTime dt in DictDateOrthoLogs.Keys) {//must use foreach to enumerate through keys in the dictionary
				row=new GridRow();
				row.Cells.Add(dt.ToShortDateString());
				row.Cells.Add(DictDateOrthoLogs[dt].Count.ToString());
				row.Tag=dt;
				gridHist.ListGridRows.Add(row);
			}
			gridHist.EndUpdate();
			gridHist.ScrollToEnd();
			gridHist.SetAll(true);
		}

		private void FillGridMain() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g("TableOrthoAudit","Date Time"),125,GridSortingStrategy.DateParse);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoAudit","User"),70);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoAudit","Permission"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableOrthoAudit","Log Text"),564);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			//First Selected Ortho Chart Logs
			List<AuditLine> listAuditLines=new List<AuditLine>();
			foreach(int iDate in gridHist.SelectedIndices) {
				DateTime dateRow=(DateTime)gridHist.ListGridRows[iDate].Tag;
				if(!DictDateOrthoLogs.TryGetValue(dateRow,out List<AuditLine> listAuditLinesForDate)) {
					continue;
				}
				listAuditLines.AddRange(listAuditLinesForDate);
			}
			listAuditLines=listAuditLines.OrderBy(x => x.LogDateTime).ToList();
			//Always add any patient field logs to the end of the list which needs to be odered by LogDateTime themselves.
			listAuditLines.AddRange(ListAuditLines.OrderBy(x => x.LogDateTime));
			for(int i=0;i<listAuditLines.Count;i++) {
				row=new GridRow();
				row.Cells.Add(listAuditLines[i].LogDateTime.ToShortDateString()+" "+listAuditLines[i].LogDateTime.ToShortTimeString());
				//Will be null for audit trails made by outside entities that do not require users to be logged in.  E.g. Web Sched.
				row.Cells.Add(listAuditLines[i].UserName??"unknown");
				row.Cells.Add(listAuditLines[i].PermName);
				row.Cells.Add(listAuditLines[i].LogText);
				row.Tag=listAuditLines[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			gridMain.ScrollToEnd();
		}

		private void gridHist_CellClick(object sender,ODGridClickEventArgs e) {
			FillGridMain();
		}

	}
}