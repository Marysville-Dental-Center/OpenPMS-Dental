using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Collections.Generic;
using System.Data;
using System.IO;
using OpenPmsDental.UI;
using CodeBase;
using System.Linq;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
	public partial class FormRpProcNote:FormODBase {
		private bool _headingPrinted;
		private int _pagesPrinted;
		private int _headingPrintH;
		//Used to track which window the calling form is currently displaying from, this way we know if we want to minimize this window or let it stay in view.
		private System.Windows.Forms.Screen _screenParent;
		///<summary>The same-day box's own state, restored when "all procedures with no notes" is turned off again.</summary>
		private bool _isNoNotesCheckedBeforeAll;

		///<summary></summary>
		public FormRpProcNote(Control controlParentForm) {
			InitializeComponent();
			ReportPeriodRows.AddBelowRangePicker(this,dateRangePicker);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
			_screenParent=System.Windows.Forms.Screen.FromHandle(controlParentForm.Handle);
		}

		private void FormRpProcNote_Load(object sender,System.EventArgs e) {
			checkNoNotes.Checked=PrefC.GetBool(PrefName.ReportsIncompleteProcsNoNotes);
			checkUnsignedNote.Checked=PrefC.GetBool(PrefName.ReportsIncompleteProcsUnsigned);
			checkAllNoNotes.Checked=RpProcNote.GetAllNoNotesDefault();
			SetNoNotesEnabled();
			List<Provider> listProviders=Providers.GetListProvidersForClinic(comboClinics.ClinicNumSelected);
			FillProvs(listProviders);
			dateRangePicker.SetDateTimeFrom(DateTime.Today);
			dateRangePicker.SetDateTimeTo(DateTime.Today);
			FillGrid();
		}

		private void FillProvs(List<Provider> listProviders) {
			comboProvs.Items.Clear();
			comboProvs.IncludeAll=true;
			comboProvs.Items.AddProvsFull(listProviders);
			comboProvs.IsAllSelected=true;
		}

		///<summary>The 24.4 "all procedures with no notes" filter implies the same-day filter, so that box is checked and locked while it is on.</summary>
		private void SetNoNotesEnabled() {
			if(checkAllNoNotes.Checked) {
				if(checkNoNotes.Enabled) {
					_isNoNotesCheckedBeforeAll=checkNoNotes.Checked;
				}
				checkNoNotes.Checked=true;
				checkNoNotes.Enabled=false;
				return;
			}
			if(!checkNoNotes.Enabled) {
				checkNoNotes.Checked=_isNoNotesCheckedBeforeAll;
				checkNoNotes.Enabled=true;
			}
		}

		private void checkAllNoNotes_CheckedChanged(object sender,EventArgs e) {
			SetNoNotesEnabled();
		}

		private void FillGrid() {
			DataTable table=ReportRuns.IsByApi("IncompleteProcNotes") ? ReadProcNotes() : GetIncompleteProcNotes();
			if(table==null) {
				return;//cancelled, or the user was told; the list stays
			}
			bool includeNoNotes=checkNoNotes.Checked || checkAllNoNotes.Checked;
			bool includeUnsignedNotes=checkUnsignedNote.Checked;
			gridMain.BeginUpdate();
			//Columns
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"Date"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Patient Name"),120);
			gridMain.Columns.Add(col);
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				col=new GridColumn(Lan.g(this,"Code"),150);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"Description"),214);
				gridMain.Columns.Add(col);
			}
			else {
				col=new GridColumn(Lan.g(this,"Code"),150);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"Description"),214);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"Tth"),30);
				gridMain.Columns.Add(col);
				col=new GridColumn(Lan.g(this,"Surf"),46);
				gridMain.Columns.Add(col);
			}
			if(includeUnsignedNotes || includeNoNotes) {
				col=new GridColumn(Lan.g(this,"Incomplete"),80);
				gridMain.Columns.Add(col);
			}
			if(includeNoNotes) {
				col=new GridColumn(Lan.g(this,"No Note"),60);
				gridMain.Columns.Add(col);
			}
			if(includeUnsignedNotes) {
				col=new GridColumn(Lan.g(this,"Unsigned"),70);
				gridMain.Columns.Add(col);
			}
			//Rows
			gridMain.ListGridRows.Clear();
			foreach(DataRow row in table.Rows) {
				GridRow newRow=new GridRow();
				newRow.Cells.Add(PIn.Date(row["ProcDate"].ToString()).ToString("d"));
				newRow.Cells.Add(row["PatName"].ToString());
				if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
					newRow.Cells.Add(row["ProcCode"].ToString());
					newRow.Cells.Add(row["Descript"].ToString());
				}
				else {
					newRow.Cells.Add(row["ProcCode"].ToString());
					newRow.Cells.Add(row["Descript"].ToString());
					newRow.Cells.Add(row["ToothNum"].ToString());
					newRow.Cells.Add(row["Surf"].ToString());
				}
				if(includeUnsignedNotes || includeNoNotes) {
					newRow.Cells.Add(row["Incomplete"].ToString());
				}
				if(includeNoNotes) {
					newRow.Cells.Add(row["HasNoNote"].ToString());
				}
				if(includeUnsignedNotes) {
					newRow.Cells.Add(row["HasUnsignedNote"].ToString());
				}
				newRow.Tag=row["PatNum"].ToString();
				gridMain.ListGridRows.Add(newRow);
			}
			gridMain.EndUpdate();
		}

		///<summary>RD-8: reads the rows through the OpenPMS API, into a table with the columns of the query. Null when the user cancelled or was told why not.</summary>
		private DataTable ReadProcNotes() {
			DateTime dateFrom=dateRangePicker.GetDateTimeFrom();
			DateTime dateTo=dateRangePicker.GetDateTimeTo();
			if(dateTo<dateFrom) {
				return new DataTable();//no day, no rows
			}
			ReportAnswer reportAnswer=ReportRunL.Run("IncompleteProcNotes",new ReportRunRequest {
				DateFrom=DateOnly.FromDateTime(dateFrom),
				DateTo=DateOnly.FromDateTime(dateTo),
				ProvNums=comboProvs.IsAllSelected ? null : GetListSelectedProvNums(),
				ClinicNums=ReportAnswerL.GetClinicNums(comboClinics),
				Options=ReportRunL.ToOptions(
					("RowFor",radioPatient.Checked ? "Patient" : radioProcDate.Checked ? "PatientAndDay" : "Procedure"),
					("IncludeDaysWithoutNotes",checkNoNotes.Checked),
					("IncludeWithoutNote",checkAllNoNotes.Checked),
					("IncludeUnsigned",checkUnsignedNote.Checked),
					("IncludeExcludedCodes",checkShowExcludedCodes.Checked))
			});
			if(reportAnswer==null) {
				return null;
			}
			ToothNumberingNomenclature toothNumberingNomenclature=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			List<(string,Func<ReportAnswerRow,object>)> listColumns=new List<(string,Func<ReportAnswerRow,object>)> {
				("ProcDate",x => x.GetDate("Date")),
				("PatName",x => x.GetText("Patient")),
				("PatNum",x => x.GetNum("PatNum")),
				("ProcCode",x => x.GetText("ProcCode")),
				("Descript",x => x.IsNull("ProcCode") ? Lans.g("FormRpProcNote","Multiple procedures") : x.GetText("Descript")),
				("ToothNum",x => Tooth.Display(x.GetText("ToothNum"),toothNumberingNomenclature)),
				("Surf",x => x.GetText("Surf")),
				("Incomplete",x => x.GetYesNo("IsIncomplete") ? "X" : "")
			};
			if(checkNoNotes.Checked || checkAllNoNotes.Checked) {
				listColumns.Add(("HasNoNote",x => x.GetYesNo("HasNoNote") ? "X" : ""));
			}
			if(checkUnsignedNote.Checked) {
				listColumns.Add(("HasUnsignedNote",x => x.GetYesNo("IsUnsigned") ? "X" : ""));
			}
			try {
				return ReportAnswerL.ToDataTable(reportAnswer.GetTable("Procedures").Rows,listColumns.ToArray());
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("IncompleteProcNotes",ex);
				return null;
			}
		}

		private DataTable GetIncompleteProcNotes() {
			RpProcNote.ProcNoteGroupBy groupBy;
			if(radioPatient.Checked) {
				groupBy=RpProcNote.ProcNoteGroupBy.Patient;
			}
			else if(radioProcDate.Checked) {
				groupBy=RpProcNote.ProcNoteGroupBy.DateAndPatient;
			}
			else {
				groupBy=RpProcNote.ProcNoteGroupBy.Procedure;
			}
			//With "All" everything, also what is of a clinic that is gone, but for a user who is limited to clinics.
			List<long> listClinicNums=comboClinics.IsAllSelected ? Clinics.GetClinicNumsOfAll(Security.CurUser) : comboClinics.ListClinicNumsToShow;
			return RpProcNote.GetData(comboProvs.IsAllSelected ? new List<long>() : GetListSelectedProvNums(),listClinicNums,dateRangePicker.GetDateTimeFrom(),
				dateRangePicker.GetDateTimeTo(),checkNoNotes.Checked,checkUnsignedNote.Checked,
				(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers),groupBy,showExcludedCodes:checkShowExcludedCodes.Checked,
				includeAllNoNotes:checkAllNoNotes.Checked);
		}

		///<summary></summary>
		private List<long> GetListSelectedProvNums (){
			return comboProvs.GetSelectedProvNums();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(gridMain.SelectedIndices.Length!=1) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ChartModule)) {
				return;
			}
			long goToPatNum=PIn.Long(gridMain.ListGridRows[e.Row].Tag.ToString());
			if(Patients.GetPat(goToPatNum)==null) {
				MsgBox.Show(this,"The patient no longer exists.");
				return;
			}
			System.Windows.Forms.Screen screenCurrent=System.Windows.Forms.Screen.FromHandle(this.Handle);
			if(screenCurrent.DeviceName==_screenParent.DeviceName) {//If on same screen as main OD
				this.WindowState=FormWindowState.Minimized;//Minimize
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Chart,patNum:goToPatNum);
		}

		private void goToChartToolStripMenuItem_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length!=1) {
				MsgBox.Show(this,"Please select a patient first.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ChartModule)) {
				return;
			}
			long patNum=PIn.Long(gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag.ToString());
			Patient pat=Patients.GetPat(patNum);
			if(pat==null) {
				MsgBox.Show(this,"The patient no longer exists.");
				return;
			}
			GlobalFormOpenDental.PatientSelected(pat,false);
			System.Windows.Forms.Screen screenCurrent=System.Windows.Forms.Screen.FromHandle(this.Handle);
			if(screenCurrent.DeviceName==_screenParent.DeviceName) {//If on same screen as main OD
				this.WindowState=FormWindowState.Minimized;//Minimize
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Chart,patNum:pat.PatNum);
		}

		private void radioProc_MouseCaptureChanged(object sender,EventArgs e) {
			FillGrid();
		}

		private void radioPatient_MouseCaptureChanged(object sender,EventArgs e) {
			FillGrid();
		}

		private void radioProcDate_MouseCaptureChanged(object sender,EventArgs e) {
			FillGrid();
		}

		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_headingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.IncompleteProcNotes),PrintoutOrientation.Landscape);
		}  
		
		private void pd_PrintPage(object sender,PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
			Graphics g=e.Graphics;
			string text;
			Font headingFont=new Font("Arial",13,FontStyle.Bold);
			Font subHeadingFont=new Font("Arial",10,FontStyle.Bold);
			int yPos=bounds.Top;
			int center=bounds.X+bounds.Width/2;
			#region printHeading
			if(!_headingPrinted) {
				text=Lan.g(this,"Incomplete Procedure Notes");
				g.DrawString(text,headingFont,Brushes.Black,center-g.MeasureString(text,headingFont).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,headingFont).Height;
				text=PrefC.GetString(PrefName.PracticeTitle);
				g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,headingFont).Height;
				if(comboProvs.IsAllSelected){
					text=Lan.g(this,"All Providers");
				}
				else {
					text=Lan.g(this,"For Providers:")+" "+string.Join(",",GetListSelectedProvNums().Select(provNum => Providers.GetAbbr(provNum)));
				}
				g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,headingFont).Height;
				if(comboClinics.ListClinicNumsSelected.Count==0 || comboClinics.IsAllSelected) {//No clinics selected or 'All' selected
					text=Lan.g(this,"All Clinics");
				}
				else {
					text="For Clinics: "+comboClinics.GetStringSelectedClinics();
				}
				g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=20;
				_headingPrinted=true;
				_headingPrintH=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,bounds,_headingPrintH);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
			g.Dispose();
		}

		private void comboClinics_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboClinics.IsAllSelected) {//return all providers if "All" is selected.
				FillProvs(Providers.GetListReports());
			}
			else { //return providers associated with the selected clinics.
				List<Provider> listProvs=comboClinics.ListClinicNumsSelected.SelectMany(x => Providers.GetListProvidersForClinic(x)).ToList();
				FillProvs(listProvs);
			}
		}

		private void butExport_Click(object sender,System.EventArgs e) {
			gridMain.ShowExportMenu(butExport,"Incomplete Procedure Notes");//25.3: Export .csv or Export .txt
		}

	}
}