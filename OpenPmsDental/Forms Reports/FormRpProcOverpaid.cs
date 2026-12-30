using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.ReportsArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormRpProcOverpaid: FormODBase {
		///<summary>The pictures of the window's old list by index (UI-9b-4, docs/port-notes/UI-9b.md, section 5), as icons. Nothing showed this list; kept at its indexes (never cut).</summary>
		public static readonly EnumIcons[] ArrayIconsImageListCalendar=new EnumIcons[] { EnumIcons.ChevronDown,EnumIcons.ChevronUp };

		#region Private Variables
		///<summary>The selected patNum.  Can be 0 to include all.</summary>
		private long _patNum;
		private ReportComplex _myReport;
		private DateTime _myReportDateFrom;
		private DateTime _myReportDateTo;
		private const int _colWidthPatName=125;
		private const int _colWidthProcDate=80;
		private const int _colWidthProcCode=50;
		private const int _colWidthProcTth=25;
		private const int _colWidthProv=85;
		private const int _colWidthFee=75;
		private const int _colWidthInsPay=75;
		private const int _colWidthWO=75;
		private const int _colWidthPtPaid=75;
		private const int _colWidthAdj=70;
		private const int _colWidthOverpay=85;
		#endregion

		///<summary></summary>
		public FormRpProcOverpaid() {
			InitializeComponent();
			ReportPeriodRows.AddBelowRangePicker(this,dateRangePicker);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void FormProcOverpaid_Load(object sender,System.EventArgs e) {
			gridMain.ContextMenuStrip=contextMenuGrid;
			gridMain.DoAddGridItemsToContextMenuStrip=true;
			dateRangePicker.SetDateTimeTo(DateTime.Today);
			dateRangePicker.SetDateTimeFrom(DateTime.Today.AddMonths(-1));
			_patNum=FormOpenDental.PatNumCur;
			if(_patNum>0) {
				textPatient.Text=NamesOfPatients.GetOne(_patNum).GetNameLF();
			}
			FillProvs();
			FillGrid();
		}

		private void FillGrid() {
			if(!TryRefreshReport()) {
				return;//cancelled, or the user was told; the list stays
			}
			gridMain.BeginUpdate();
			if(gridMain.Columns.Count==0) {
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Patient"),_colWidthPatName,GridSortingStrategy.StringCompare));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Date"),_colWidthProcDate,HorizontalAlignment.Center,GridSortingStrategy.DateParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Code"),_colWidthProcCode,GridSortingStrategy.StringCompare));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Tth"),_colWidthProcTth,GridSortingStrategy.StringCompare));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Prov"),_colWidthProv,GridSortingStrategy.StringCompare));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Fee"),_colWidthFee,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Ins Paid"),_colWidthInsPay,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Write-off"),_colWidthWO,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Pt Paid"),_colWidthPtPaid,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Adjust"),_colWidthAdj,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Overpayment"),_colWidthOverpay,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			}
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i = 0;i<_myReport.ReportObjects.Count;i++) {
				if(_myReport.ReportObjects[i].ObjectType!=ReportObjectType.QueryObject) {
					continue;
				}
				QueryObject queryObj=(QueryObject)_myReport.ReportObjects[i];
				for(int j = 0;j<queryObj.ReportTable.Rows.Count;j++) {
					DataRow rowCur=queryObj.ReportTable.Rows[j];
					row=new GridRow();
					row.Cells.Add(rowCur["patientName"].ToString());
					row.Cells.Add(PIn.Date(rowCur["ProcDate"].ToString()).ToShortDateString());
					row.Cells.Add(PIn.String(rowCur["ProcCode"].ToString()));
					row.Cells.Add(PIn.String(rowCur["ToothNum"].ToString()));
					row.Cells.Add(PIn.String(rowCur["Abbr"].ToString()));
					row.Cells.Add(PIn.Double(rowCur["fee"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["insPaid"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["wo"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["ptPaid"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["adjAmt"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["overpay"].ToString()).ToStringNetFx("c"));
					row.Tag=rowCur;
					gridMain.ListGridRows.Add(row);
				}
			}
			gridMain.EndUpdate();
		}

		private void FillProvs() {
			comboBoxMultiProv.Items.Clear();
			comboBoxMultiProv.IncludeAll=true;
			comboBoxMultiProv.Items.AddProvsFull(Providers.GetListReports());
			comboBoxMultiProv.IsAllSelected=true;
		}

		///<summary>RD-8: reads the procedures through the OpenPMS API, into a table with the columns of the query. Null when the user cancelled or was told why not.</summary>
		private DataTable ReadProcedures(out string asOfText) {
			asOfText="";
			ReportAnswer reportAnswer=ReportRunL.Run("ProcOverpaid",new ReportRunRequest {
				DateFrom=DateOnly.FromDateTime(_myReportDateFrom),
				DateTo=DateOnly.FromDateTime(_myReportDateTo),
				PatNums=_patNum>0 ? new List<long> { _patNum } : null,
				ProvNums=comboBoxMultiProv.IsAllSelected ? null : comboBoxMultiProv.GetSelectedProvNums(),
				ClinicNums=ReportAnswerL.GetClinicNums(comboBoxMultiClinics),
				Options=ReportRunL.ToOptions(("ExcludeWithoutInsurance",checkExcludeOverpaidWithIns.Checked))
			});
			if(reportAnswer==null) {
				return null;
			}
			try {
				IEnumerable<ReportAnswerRow> rows=reportAnswer.GetTable("Procedures").Rows;
				bool isPatNumShown=PrefC.GetBool(PrefName.ReportsShowPatNum);
				string GetPatientText(ReportAnswerRow row) => (isPatNumShown ? row.GetNum("PatNum")+"-" : "")+row.GetText("Patient");
				if(isPatNumShown) {//within a day in the order of what is shown, which begins with the number then
					rows=rows.OrderBy(x => x.GetDate("Date")).ThenBy(GetPatientText,StringComparer.CurrentCultureIgnoreCase);
				}
				DataTable table=ReportAnswerL.ToDataTable(rows,
					("patientName",GetPatientText),
					("ProcDate",x => x.GetDate("Date")),
					("ProcCode",x => x.GetText("ProcCode")),
					("ToothNum",x => x.GetText("ToothNum")),
					("Abbr",x => ReportAnswerL.GetProviderAbbrOrUnassigned(x.GetNum("ProvNum"))),
					("fee",x => x.GetMoney("Fee")),
					("insPaid",x => x.GetMoney("InsPaid")),
					("wo",x => x.GetMoney("WriteOff")),
					("ptPaid",x => x.GetMoney("PatPaid")),
					("adjAmt",x => x.GetMoney("Adjustment")),
					("overPay",x => x.GetMoney("Overpaid")),
					("PatNum",x => x.GetNum("PatNum")));
				asOfText=reportAnswer.GetAsOfText();
				return table;
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("ProcOverpaid",ex);
				return null;
			}
		}

		private bool TryRefreshReport() {
			bool hasValidationPassed=ValidateFields();
			DataTable tableOverpaidProcs=new DataTable();
			List<long> listSelectedProvNums=comboBoxMultiProv.IsAllSelected ? new List<long>() : comboBoxMultiProv.GetSelectedProvNums();
			string asOfText="";
			if(hasValidationPassed && ReportRuns.IsByApi("ProcOverpaid")) {
				tableOverpaidProcs=ReadProcedures(out asOfText);
				if(tableOverpaidProcs==null) {
					if(_myReport!=null) {
						return false;
					}
					tableOverpaidProcs=new DataTable();//when the window opens: an empty list
				}
			}
			else if(!ReportRuns.IsByApi("ProcOverpaid") && hasValidationPassed) {
				tableOverpaidProcs=RpProcOverpaid.GetOverPaidProcs(_patNum,listSelectedProvNums,ReportAnswerL.GetClinicNumsOfQuery(comboBoxMultiClinics),_myReportDateFrom,_myReportDateTo,
					checkExcludeOverpaidWithIns.Checked);
			}
			string subTitleProviders=Lan.g(this,"All Providers");
			if(!comboBoxMultiProv.IsAllSelected) {
				subTitleProviders=Lan.g(this,"For Providers:")+" "+string.Join(",",listSelectedProvNums.Select(x => Providers.GetFormalName(x)));
			}
			string subtitleClinics=comboBoxMultiClinics.GetStringSelectedClinics();
			_myReport=new ReportComplex(true,false);
			_myReport.AsOfText=asOfText;
			_myReport.ReportName=Lan.g(this,"Overpaid Procedures");
			_myReport.AddTitle("Title",Lan.g(this,"Overpaid Procedures"));
			_myReport.AddSubTitle("Practice Name",PrefC.GetString(PrefName.PracticeTitle));
			if(_myReportDateFrom==_myReportDateTo) {
				_myReport.AddSubTitle("Report Dates",_myReportDateFrom.ToShortDateString());
			}
			else {
				_myReport.AddSubTitle("Report Dates",_myReportDateFrom.ToShortDateString()+" - "+_myReportDateTo.ToShortDateString());
			}
			if(_patNum>0) {
				_myReport.AddSubTitle("Patient",NamesOfPatients.GetOne(_patNum).GetNameFL());
			}
			_myReport.AddSubTitle("Providers",subTitleProviders);
			if(PrefC.HasClinicsEnabled) {
				_myReport.AddSubTitle("Clinics",subtitleClinics);
			}
			QueryObject query=_myReport.AddQuery(tableOverpaidProcs,DateTime.Today.ToShortDateString());
			query.AddColumn("Patient Name",_colWidthPatName,FieldValueType.String);
			query.AddColumn("Date",_colWidthProcDate,FieldValueType.Date);
			query.GetColumnDetail("Date").StringFormat="d";
			query.AddColumn("Code",_colWidthProcCode,FieldValueType.String);
			query.AddColumn("Tth",_colWidthProcTth,FieldValueType.String);
			query.AddColumn("Prov",_colWidthProv,FieldValueType.String);
			query.AddColumn("Fee",_colWidthFee,FieldValueType.Number);
			query.AddColumn("Ins Paid",_colWidthInsPay,FieldValueType.Number);
			query.AddColumn("Write-off",_colWidthWO,FieldValueType.Number);
			query.AddColumn("Pt Paid",_colWidthPtPaid,FieldValueType.Number);
			query.AddColumn("Adjust",_colWidthAdj,FieldValueType.Number);
			query.AddColumn("Overpayment",_colWidthOverpay,FieldValueType.Number);
			_myReport.AddPageNum();
			_myReport.SubmitQueries();
			return true;
		}

		private bool ValidateFields() {
			_myReportDateFrom=dateRangePicker.GetDateTimeFrom();
			_myReportDateTo=dateRangePicker.GetDateTimeTo();
			if(_myReportDateFrom==DateTime.MinValue || _myReportDateTo==DateTime.MinValue || _myReportDateFrom>_myReportDateTo) {
				return false;
			}
			return true;
		}

		private void comboBoxMultiProv_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboBoxMultiProv.SelectedIndices.Count==0) {
				comboBoxMultiProv.IsAllSelected=true;
			}
		}

		private void butCurrent_Click(object sender,EventArgs e) {
			_patNum=FormOpenDental.PatNumCur;
			if(_patNum==0) {
				textPatient.Text="";
			}
			else {
				textPatient.Text=NamesOfPatients.GetOne(_patNum).GetNameLF();
			}
		}

		private void butFind_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			_patNum=frmPatientSelect.PatNumSelected;
			textPatient.Text=NamesOfPatients.GetOne(_patNum).GetNameLF();
		}

		private void butAll_Click(object sender,EventArgs e) {
			_patNum=0;
			textPatient.Text="";
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void butPrint_Click(object sender,EventArgs e) {
			using FormReportComplex FormR=new FormReportComplex(_myReport);
			FormR.ShowDialog();
		}

		private void menuItemGridGoToAccount_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length!=1) {
				MsgBox.Show(this,"Please select exactly one patient.");
				return;
			}
			DataRow row=(DataRow)gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag;
			long patNum=PIn.Long(row["PatNum"].ToString());
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:patNum);
			SendToBack();
		}

	}
}