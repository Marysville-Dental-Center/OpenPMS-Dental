using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDental.UI;
using System.Drawing.Printing;
using System.Linq;
using CodeBase;

namespace OpenPmsDental{
	/// <summary</summary>
	public partial class FormLabCases : FormODBase {
		//public DateTime DateViewing;
		///<summary>If this is zero, then it's an ordinary close.</summary>
		public long GoToAptNum;
		///<summary>The patient and the time of GoToAptNum.</summary>
		public long GoToPatNum;
		public DateTime GoToDateTime;
		public bool IsHeadingPrinted;
		public int HeadingPrintH;
		public int PagesPrinted;
		//<summary>Set this to the selected date on the schedule, and date range will start out based on this date.</summary>
		private DataTable _table;
		///<summary>READS-APPT: null while the list is read from the database.</summary>
		private ApiListWindow<DataTable> _apiList;

		///<summary></summary>
		public FormLabCases(){
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormLabCases_Load(object sender,EventArgs e) {
			if(Clinics.ClinicNum==0) {
				comboClinic.IsAllSelected=true;
			}
			else {
				comboClinic.ClinicNumSelected=Clinics.ClinicNum;
			}
			gridMain.ContextMenuStrip=contextMenu1;
			gridMain.DoAddGridItemsToContextMenuStrip=true;
			textDateFrom.Text="";//DateViewing.ToShortDateString();
			textDateTo.Text="";//DateViewing.AddDays(5).ToShortDateString();
			//checkShowAll.Checked=false
			FillGrid();
		}

		private void FillGrid() {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				//MsgBox.Show(this,"Please fix errors first.");
				return;
			}
			if(ApiListWindow.IsReadThroughApi) {
				if(_apiList==null) {
					_apiList=new ApiListWindow<DataTable>(gridMain,LayoutManager,"The Lab Cases window",(x,y) => AppointmentLists.ReadLabCases(y),x => ShowTable(x,isOfClinics:true),
						() => ShowTable(LabCases.MakeListTable(),isOfClinics:true),x => PIn.Long(((DataRow)gridMain.ListGridRows[x].Tag)["LabCaseNum"].ToString()));
				}
				_apiList.Ask(AppointmentLists.AskLabCases(PIn.Date(textDateFrom.Text),PIn.Date(textDateTo.Text),checkShowAll.Checked,checkShowUnattached.Checked,
					!PrefC.HasClinicsEnabled || comboClinic.IsAllSelected ? null : comboClinic.ListClinicNumsToShow));
				return;
			}
			DateTime dateMax = new DateTime(2100,1,1);
			if(textDateTo.Text!="") {
				dateMax=PIn.Date(textDateTo.Text);
			}
			ShowTable(LabCases.Refresh(PIn.Date(textDateFrom.Text),dateMax,checkShowAll.Checked,checkShowUnattached.Checked),isOfClinics:false);
		}

		///<param name="isOfClinics">Only those of the clinics chosen are in it.</param>
		private void ShowTable(DataTable table,bool isOfClinics) {
			_table=table;
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g("TableLabCases","Appt Date Time"),125);
			col.SortingStrategy=GridSortingStrategy.DateParse;
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCases","Appt Status"),75);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCases","Procedures"),200);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCases","Patient"),120);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCases","Status"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCases","Lab"),75);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCases","Lab Phone"),100){ IsPhoneNumber=true };//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the cell's menu when the softphone is on
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableLabCases","Instructions"),95);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			List<long> operatoryNums = new List<long>();
			List<long> listClinicNumsToShow=comboClinic.ListClinicNumsToShow;
			if(comboClinic.IsAllSelected && !Security.CurUser.ClinicIsRestricted) {//"All"
				operatoryNums=null;
			}
			else {//"All" that the user has access to or it could be just a single clinic the user has selected
				for(int i=0;i<listClinicNumsToShow.Count;i++) {
					operatoryNums.AddRange(Operatories.GetOpsForClinic(listClinicNumsToShow[i]).Select(x => x.OperatoryNum));
				}
			}
			for(int i=0;i<_table.Rows.Count;i++){
				if(!Enum.TryParse(_table.Rows[i]["aptStatus"].ToString(),out ApptStatus aptStatus)) {
					aptStatus=ApptStatus.None;
				}
				long clinicNum=PIn.Long(_table.Rows[i]["ClinicNum"].ToString());
				if(!isOfClinics
					&& PrefC.HasClinicsEnabled //no filtering for non clinics.
					&& operatoryNums!=null //we don't have "All" selected for an unrestricted user.
					&& _table.Rows[i]["AptNum"].ToString()!="0" //show unattached for any clinic 
					&& !operatoryNums.Contains(PIn.Long(_table.Rows[i]["OpNum"].ToString())) //Attached appointment is scheduled in an Op for another clinic
					&& (aptStatus!=ApptStatus.Planned || !listClinicNumsToShow.Contains(clinicNum))) //Attached planned appointment is not under selected clinic
				{
					continue;//appointment scheduled in an operatory for another clinic.
				}
				row=new GridRow();
				row.Cells.Add(_table.Rows[i]["aptDateTime"].ToString());
				row.Cells.Add(_table.Rows[i]["aptStatus"].ToString());
				row.Cells.Add(_table.Rows[i]["ProcDescript"].ToString());
				row.Cells.Add(_table.Rows[i]["patient"].ToString());
				row.Cells.Add(_table.Rows[i]["status"].ToString());
				row.Cells.Add(_table.Rows[i]["lab"].ToString());
				row.Cells.Add(_table.Rows[i]["phone"].ToString());
				row.Cells.Add(_table.Rows[i]["Instructions"].ToString());
				row.Tag=_table.Rows[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.AllowSortingByColumn=true;
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			DataRow row=(DataRow)gridMain.ListGridRows[e.Row].Tag;
			long selectedLabCase=PIn.Long(row["LabCaseNum"].ToString());
			using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit();
			formLabCaseEdit.LabCaseNumToRead=selectedLabCase;
			using IDisposable saves=_apiList?.Saves();
			formLabCaseEdit.ShowDialog();
			switch(formLabCaseEdit.DialogResult) {
				default:
				case DialogResult.Cancel://==Jordan don't refresh unless we have to.  It messes up the user's ordering.
					return;
				case DialogResult.Abort://User was forced out of window due to a null object, refresh grid to remove missing row.
					_apiList?.Forget();
					FillGrid();
					return;
				case DialogResult.OK:
					//Intentionally blank
					break;
			}
			FillGrid();
			for(int i=0;i<gridMain.ListGridRows.Count;i++){//not the table's rows: the grid can have fewer, in another order
				if(((DataRow)gridMain.ListGridRows[i].Tag)["LabCaseNum"].ToString()==selectedLabCase.ToString()){
					gridMain.SetSelected(i,true);
					break;
				}
			}
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MsgBox.Show(this,"Please fix errors first.");
				return;
			}
			_apiList?.Forget();
			FillGrid();
		}

		private void menuItemGoTo_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1){
				MsgBox.Show(this,"Please select a lab case first.");
				return;
			}
			DataRow row=gridMain.SelectedTag<DataRow>();
			if(row["AptNum"].ToString()=="0") {
				MsgBox.Show(this,"There are no appointments for unattached lab cases.");
				return;
			}
			Appointment appointment;
			if(ApiListWindow.IsReadThroughApi) {//READS-APPT: the row has it, and the list says when it was changed since
				appointment=new Appointment { AptNum=PIn.Long(row["AptNum"].ToString()),PatNum=PIn.Long(row["PatNum"].ToString()),AptDateTime=(DateTime)row["AptDateTime"],
					AptStatus=Enum.Parse<ApptStatus>(row["aptStatus"].ToString()) };
			}
			else {
				appointment=Appointments.GetOneApt(PIn.Long(row["AptNum"].ToString()));
			}
			if(appointment==null) {//deleted since the list was read
				MsgBox.Show(this,"Appointment no longer exists.");
				_apiList?.Forget();
				FillGrid();
				return;
			}
			if(appointment.AptStatus==ApptStatus.UnschedList){
				MsgBox.Show(this,"Cannot go to an unscheduled appointment");
				return;
			}
			GoToAptNum=appointment.AptNum;
			GoToPatNum=appointment.PatNum;
			GoToDateTime=appointment.AptDateTime;
			Close();
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangleBounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangleBounds.Top;
			int center=rectangleBounds.X+rectangleBounds.Width/2;
			#region printHeading
			if(!IsHeadingPrinted) {
				text=Lan.g(this,"Lab Cases");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				IsHeadingPrinted=true;
				HeadingPrintH=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,PagesPrinted,rectangleBounds,HeadingPrintH);
			PagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
				return;
			}
			e.HasMorePages=false;
		}

		private void butPrint_Click(object sender,EventArgs e) {
			if(_apiList?.SayIfLoading()==true) {
				return;
			}
			if(gridMain.ListGridRows.Count<1) {
				MsgBox.Show(this,"Nothing to print.");
				return;
			}
			PagesPrinted=0;
			IsHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.LabCases),PrintoutOrientation.Landscape);
		}

	}
}