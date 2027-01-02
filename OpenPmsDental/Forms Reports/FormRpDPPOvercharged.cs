using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDentalBusiness.Api.Ledger;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormRpDPPOvercharged: FormODBase {
		///<summary>The pictures of the window's old list by index (UI-9b-4, docs/port-notes/UI-9b.md, section 5), as icons. Nothing showed this list; kept at its indexes (never cut).</summary>
		public static readonly EnumIcons[] ArrayIconsImageListCalendar=new EnumIcons[] { EnumIcons.ChevronDown,EnumIcons.ChevronUp };
		#region Private Variables
		///<summary>The selected patNum.  Can be 0 to include all.</summary>
		private long _patNum;
		private ReportComplex _reportCur;
		private DateTime _dateFrom;
		private DateTime _dateTo;
		#endregion

		///<summary></summary>
		public FormRpDPPOvercharged() {
			InitializeComponent();
			ReportPeriodRows.AddBelowRangePicker(this,dateRangePicker);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void FormRpDPPOvercharged_Load(object sender,System.EventArgs e) {
			gridMain.ContextMenuStrip=contextMenuGrid;
			gridMain.DoAddGridItemsToContextMenuStrip=true;
			dateRangePicker.SetDateTimeTo(DateTime.Today);
			dateRangePicker.SetDateTimeFrom(DateTime.Today.AddMonths(-1));
			_patNum=FormOpenDental.PatNumCur;
			if(_patNum>0) {
				textPatient.Text=NamesOfPatients.GetOne(_patNum).GetNameLF();
			}
			if(!PrefC.HasClinicsEnabled) {
				comboBoxMultiClinics.Visible=false;
			}
			else {
				comboBoxMultiClinics.IsAllSelected=true;
			}
			FillProvs();
		}

		///<summary>FillGrid() must be left in shown so the form doesn't pop behind when the progress bar is shown.</summary>
		private void FormRpDPPOvercharged_Shown(object sender,EventArgs e) {
			FillGrid();
		}

		private void FillGrid() {
			#region Column Sizes
			int colWidthStartDate=65;
			int colWidthNames=125;
			int colWidthPovAndClin=90;
			int colAmtsAndDescript=70;
			int colWidthWideAmts=80;
			int colWidthOverriden=64;
			#endregion
		
			RefreshReport();
			gridMain.BeginUpdate();
			if(gridMain.Columns.Count==0) {
				#region Set Column Header Values
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Start Date"),
					colWidthStartDate,HorizontalAlignment.Center,GridSortingStrategy.DateParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Patient"),colWidthNames,GridSortingStrategy.StringCompare));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Guarantor"),colWidthNames,GridSortingStrategy.StringCompare));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Provider"),
					colWidthPovAndClin,HorizontalAlignment.Center,GridSortingStrategy.StringCompare));
				if(PrefC.HasClinicsEnabled) {//Only show when clinics are on
					gridMain.Columns.Add(new GridColumn(Lan.g(this,"Clinic"),
						colWidthPovAndClin,HorizontalAlignment.Center,GridSortingStrategy.StringCompare));
				}
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Description"),
					colAmtsAndDescript,HorizontalAlignment.Center,GridSortingStrategy.StringCompare));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Overridden"),
					colWidthOverriden,HorizontalAlignment.Center,GridSortingStrategy.StringCompare));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Pat Portion"),
					colAmtsAndDescript,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Pat Paid Outside Plan"),
					colWidthWideAmts,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Pat Portion On Plan"),
					colAmtsAndDescript,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Plan Debits"),
					colAmtsAndDescript,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Overcharged"),
					colWidthWideAmts,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Pat Paid\r\nOn Plan"),
					colAmtsAndDescript,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				gridMain.Columns.Add(new GridColumn(Lan.g(this,"Pat Overpaid"),
					colWidthWideAmts,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
				#endregion
			}
			gridMain.ListGridRows.Clear();
			GridRow row;
			//Null coalescing in case _reportCur has not been loaded, meaning no dynamic payment plans to load.
			//If there are no dynamic payment plans to load, just show an empty grid.
			for(int i=0;i<_reportCur?.ReportObjects.Count;i++) {
				if(_reportCur.ReportObjects[i].ObjectType!=ReportObjectType.QueryObject) {
					continue;
				}
				QueryObject queryObj=(QueryObject)_reportCur.ReportObjects[i];
				for(int j=0;j<queryObj.ReportTable.Rows.Count;j++) {
					DataRow rowCur=queryObj.ReportTable.Rows[j];
					row=new GridRow();
					#region Set Row Values from Query Object
					row.Cells.Add(PIn.Date(rowCur["DatePayPlanStart"].ToString()).ToShortDateString());
					row.Cells.Add(PIn.String(rowCur["patientName"].ToString()));
					row.Cells.Add(PIn.String(rowCur["guarName"].ToString()));
					row.Cells.Add(PIn.String(rowCur["provAbbr"].ToString()));
					if(PrefC.HasClinicsEnabled) {//Only show if clinics are on
						row.Cells.Add(PIn.String(rowCur["clinicAbbr"].ToString()));
					}
					row.Cells.Add(PIn.String(rowCur["description"].ToString()));
					row.Cells.Add(PIn.String(rowCur["overridden"].ToString()));
					row.Cells.Add(PIn.Double(rowCur["patPortion"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["patPaidOutsidePlan"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["patPortionOnPlan"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["planDebits"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["amtOvercharged"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["patPaidOnPlan"].ToString()).ToStringNetFx("c"));
					row.Cells.Add(PIn.Double(rowCur["amtOverpaid"].ToString()).ToStringNetFx("c"));
					#endregion
					row.Tag=rowCur;
					gridMain.ListGridRows.Add(row);
				}
			}
			gridMain.EndUpdate();
		}

		private void FillProvs() {
			comboBoxMultiProv.IncludeAll=true;
			foreach(Provider provCur in Providers.GetListReports()) {
				comboBoxMultiProv.Items.Add(provCur.GetLongDesc(),provCur);
			}
			comboBoxMultiProv.IsAllSelected=true;
		}

		///<summary>RD-8: reads the overcharged items through the OpenPMS API, into a table with the columns of the query. Null when the user cancelled or was told why not.</summary>
		private DataTable ReadItems(out string asOfText) {
			asOfText="";
			ReportAnswer reportAnswer=ReportRunL.Run("DynamicPayPlanOvercharged",new ReportRunRequest {
				DateFrom=DateOnly.FromDateTime(_dateFrom),
				DateTo=DateOnly.FromDateTime(_dateTo),
				PatNums=_patNum>0 ? new List<long> { _patNum } : null,
				ProvNums=comboBoxMultiProv.IsAllSelected ? null : comboBoxMultiProv.GetSelectedProvNums(),
				ClinicNums=ReportAnswerL.GetClinicNums(comboBoxMultiClinics)
			});
			if(reportAnswer==null) {
				return null;
			}
			try {
				List<(string name,Func<ReportAnswerRow,object> funcGet)> listColumns=new List<(string name,Func<ReportAnswerRow,object> funcGet)>();
				listColumns.Add(("DatePayPlanStart",x => x.GetDate("Date")));
				listColumns.Add(("patientName",x => x.GetText("Patient")));
				listColumns.Add(("guarName",x => x.GetText("GuarantorName")));
				listColumns.Add(("provAbbr",x => ReportAnswerL.GetProviderAbbrOrUnassigned(x.GetNum("ProvNum"))));
				if(PrefC.HasClinicsEnabled) {
					listColumns.Add(("clinicAbbr",x => ReportAnswerL.GetClinicAbbr(x.GetNum("ClinicNum"),"(hidden)")));
				}
				listColumns.Add(("description",x => GetLinkType(x)==PayPlanLinkType.Adjustment ? "adjustment" : x.GetText("ProcCode")));
				listColumns.Add(("overridden",x => x.GetYesNo("IsOverridden") ? "X" : ""));
				listColumns.Add(("patPortion",x => x.GetValue("PatPortion")??DBNull.Value));
				listColumns.Add(("patPaidOutsidePlan",x => x.GetMoney("PatPaidOutsidePlan")));
				listColumns.Add(("patPortionOnPlan",x => x.GetValue("PatPortionOnPlan")??DBNull.Value));
				listColumns.Add(("planDebits",x => x.GetMoney("PlanDebits")));
				listColumns.Add(("amtOvercharged",x => x.GetValue("Overcharged")??DBNull.Value));
				listColumns.Add(("patPaidOnPlan",x => x.GetMoney("PatPaidOnPlan")));
				listColumns.Add(("amtOverpaid",x => x.GetValue("Overpaid")??DBNull.Value));
				listColumns.Add(("PatNum",x => x.GetNum("PatNum")));
				listColumns.Add(("PayPlanNum",x => x.GetNum("PayPlanNum")));
				listColumns.Add(("ProvNum",x => x.GetNum("ProvNum")));
				listColumns.Add(("ClinicNum",x => PrefC.HasClinicsEnabled ? x.GetNum("ClinicNum") : 0));
				listColumns.Add(("LinkType",x => (int)GetLinkType(x)));
				listColumns.Add(("FKey",x => x.GetMoney("FKey")));
				DataTable table=ReportAnswerL.ToDataTable(reportAnswer.GetTable("Items").Rows,listColumns.ToArray());
				asOfText=reportAnswer.GetAsOfText();
				return table;
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("DynamicPayPlanOvercharged",ex);
				return null;
			}
		}

		///<summary>Throws ApiException for another kind: Fix writes charges by it.</summary>
		private static PayPlanLinkType GetLinkType(ReportAnswerRow row) {
			switch(row.GetText("LinkType")) {
				case "Procedure":
					return PayPlanLinkType.Procedure;
				case "Adjustment":
					return PayPlanLinkType.Adjustment;
				default:
					throw ReportAnswer.MakeInvalid("Items.LinkType");
			}
		}

		///<summary>Used to fill the grid and populate the printed report.</summary>
		private void RefreshReport() {
			bool hasValidationPassed=ValidateDateFields();
			DataTable tableOverchargedDPP=new DataTable();
			string asOfText="";
			if(hasValidationPassed && ReportRuns.IsByApi("DynamicPayPlanOvercharged")) {
				tableOverchargedDPP=ReadItems(out asOfText);
				if(tableOverchargedDPP==null) {
					return;//cancelled, or the user was told; the list stays
				}
			}
			else if(!ReportRuns.IsByApi("DynamicPayPlanOvercharged") && hasValidationPassed) {
				ProgressWin progressOD=new ProgressWin();
				progressOD.ActionMain=() => { 
					tableOverchargedDPP=RpDPPOvercharged.GetDPPOvercharged(_dateFrom,_dateTo,ReportAnswerL.GetClinicNumsOfQuery(comboBoxMultiClinics),
						comboBoxMultiProv.IsAllSelected ? new List<long>() : comboBoxMultiProv.GetSelectedProvNums(),_patNum);
				};
				progressOD.ShowDialog();
				if(progressOD.IsCancelled){
					return;
				}
			}
			string subTitleProviders=Lan.g(this,"All Providers");
			if(!comboBoxMultiProv.IsAllSelected) {
				subTitleProviders=Lan.g(this,"For Providers:")+" "+string.Join(",",comboBoxMultiProv.GetSelectedProvNums().Select(x => Providers.GetFormalName(x)));
			}
			string subtitleClinics="";
			if(PrefC.HasClinicsEnabled){//Do not show if clinics are not on
				subtitleClinics=comboBoxMultiClinics.GetStringSelectedClinics();
			}
			#region Report Logic
			//This report will never show progress for printing.  This is because the report is being rebuilt whenever the grid is refreshed.
			_reportCur=new ReportComplex(true,true,false);
			_reportCur.AsOfText=asOfText;
			_reportCur.ReportName=Lan.g(this,"Overcharged Payment Plans");
			_reportCur.AddTitle("Title",Lan.g(this,"Overcharged Payment Plans"));
			_reportCur.AddSubTitle("Practice Name",PrefC.GetString(PrefName.PracticeTitle));
			if(_dateFrom==_dateTo) {
				_reportCur.AddSubTitle("Report Dates",_dateFrom.ToShortDateString());
			}
			else {
				_reportCur.AddSubTitle("Report Dates",_dateFrom.ToShortDateString()+" - "+_dateTo.ToShortDateString());
			}
			if(_patNum>0) {
				_reportCur.AddSubTitle("Patient",NamesOfPatients.GetOne(_patNum).GetNameFL());
			}
			_reportCur.AddSubTitle("Providers",subTitleProviders);
			if(PrefC.HasClinicsEnabled) {//Do not show if clinics are not on
				_reportCur.AddSubTitle("Clinics",subtitleClinics);
			}
			#region Col Sizes
			int colWidthStartDate=71;
			int colWidthNames=115;
			int colWidthProvClinDescript=70;
			int colWidthOverriden=41;
			int colWidthAmt=70;
			int colWidthWideAmt=78;
			Font fontBold=new Font("Tahoma",9,FontStyle.Bold);
			#endregion
			QueryObject query=_reportCur.AddQuery(tableOverchargedDPP,DateTime.Today.ToShortDateString());
			query.AddColumn("Start Date",colWidthStartDate,FieldValueType.Date);
			query.AddColumn("Patient",colWidthNames,FieldValueType.String);
			query.AddColumn("Guarantor",colWidthNames,FieldValueType.String);
			query.AddColumn("Provider",colWidthProvClinDescript,FieldValueType.String);
			if(PrefC.HasClinicsEnabled) {
				query.AddColumn("Clinic",colWidthProvClinDescript,FieldValueType.String);
			}
			query.AddColumn("Description",colWidthProvClinDescript,FieldValueType.String);
			query.AddColumn("Over-ridden",colWidthOverriden,FieldValueType.String);
			query.GetColumnDetail("Over-ridden").ContentAlignment=ContentAlignment.MiddleCenter;
			query.AddColumn("Pat\r\nPortion",colWidthAmt,FieldValueType.Number);
			query.AddColumn("Pat Paid Outside Plan",colWidthWideAmt,FieldValueType.Number);
			query.AddColumn("Pat Portion On Plan",colWidthAmt,FieldValueType.Number,fontBold);
			query.AddColumn("Plan\r\nDebits",colWidthAmt,FieldValueType.Number);
			query.AddColumn("Overcharged",colWidthWideAmt,FieldValueType.Number,fontBold);
			query.AddColumn("Pat Paid On Plan",colWidthAmt,FieldValueType.Number);
			query.AddColumn("Pat Overpaid",colWidthAmt,FieldValueType.Number,fontBold);
			_reportCur.AddPageNum();
			_reportCur.SubmitQueries();
			#endregion
		}

		///<summary>Ensures that _dateForm and _dateTo are not equal to DateTime.MinVal and that _dateFrom is greater than _dateTo.</summary>
		private bool ValidateDateFields() {
			_dateFrom=dateRangePicker.GetDateTimeFrom();
			_dateTo=dateRangePicker.GetDateTimeTo();
			if(_dateFrom==DateTime.MinValue || _dateTo==DateTime.MinValue || _dateFrom>_dateTo) {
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

		private void butFix_Click(object sender,EventArgs e) {
			List<GridRow> listSelectedGridRows=gridMain.SelectedGridRows;
			if(listSelectedGridRows.Count==0) {
				MsgBox.Show(this,"Please select the overcharged items first. Ctrl+A selects all.");
				return;
			}
			if(!MsgBox.Show(MsgBoxButtons.YesNo,"Selected Overcharged Productions will have offsetting debits created. Continue?")) {
				return;
			}
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: the API works each amount out again at the save
				List<(long,PayPlanLinkType,long)> listItems=listSelectedGridRows.Select(x => (DataRow)x.Tag)
					.Select(x => (PIn.Long(x["PayPlanNum"].ToString()),PIn.Enum<PayPlanLinkType>(x["LinkType"].ToString()),PIn.Long(x["FKey"].ToString()))).ToList();
				OverchargedOffset offset=new OverchargedOffset();
				LedgerL.TrySave(this,() => PayPlanSaves.OffsetOvercharged(gridMain,listItems,offset));
				FillGrid();
				string text=offset.GetText();
				if(text!="") {
					MessageBox.Show(this,text);
				}
				return;
			}
			List<PayPlanCharge> listChargesToInsert=new List<PayPlanCharge>();
			List<long> listPatNums=listSelectedGridRows.Select(x => (DataRow)x.Tag)
				.Select(x => PIn.Long(x["PatNum"].ToString()))
				.ToList();
			long[] longArrPayPlanNums=listSelectedGridRows.Select(x => (DataRow)x.Tag)
				.Select(y => PIn.Long(y["PayPlanNum"].ToString()))
				.ToArray();
			List<Family> listFamilies=Patients.GetFamilies(listPatNums);
			List<PayPlan> listPayPlans=PayPlans.GetMany(longArrPayPlanNums);
			for(int i = 0;i<listSelectedGridRows.Count;i++) {
				DataRow dataRow=(DataRow)listSelectedGridRows[i].Tag;
				PayPlan payPlan=listPayPlans.ToList().Find(x => x.PayPlanNum==PIn.Long(dataRow["PayPlanNum"].ToString()));
				Family family=listFamilies.Find(x => x.ListPats.Select(x => x.PatNum).Contains(PIn.Long(dataRow["PatNum"].ToString())));
				if(family==null || payPlan==null) {
					continue;
				}
				//Create Negative PayPlan Charge that counters the debit
				PayPlanCharge payPlanChargeOffset=PayPlanEdit.CreateDebitChargeDynamic(payPlan,
					family,
					PIn.Long(dataRow["ProvNum"].ToString()),
					PIn.Long(dataRow["ClinicNum"].ToString()),
					principalAmt:-PIn.Double(dataRow["amtOverCharged"].ToString()),
					interestAmt:0,
					dateCharge:DateTime.Now,
					note:"Offsetting overcharge.",
					PIn.Long(dataRow["FKey"].ToString()),
					PIn.Enum<PayPlanLinkType>(dataRow["LinkType"].ToString())
				);
				payPlanChargeOffset.IsOffset=true;
				listChargesToInsert.Add(payPlanChargeOffset);
			}
			PayPlanCharges.InsertMany(listChargesToInsert);
			for(int i=0;i<listChargesToInsert.Count;i++) {
				SecurityLogs.MakeLogEntry(EnumPermType.PayPlanChargeEdit,listChargesToInsert[i].PatNum,"Overcharge of "+(-listChargesToInsert[i].Principal).ToStringNetFx("c")+" offset on "
					+RecordReferenceText.Of(RecordKind.PayPlan,listChargesToInsert[i].PayPlanNum)+".",listChargesToInsert[i].PayPlanNum,DateTime.MinValue);
			}
			FillGrid();
		}

		private void butAll_Click(object sender,EventArgs e) {
			_patNum=0;
			textPatient.Text="";
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void butPrint_Click(object sender,EventArgs e) {
			using FormReportComplex FormR=new FormReportComplex(_reportCur);
			FormR.ShowDialog();
		}

		private void menuItemGridGoToAccount_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length!=1) {
				MsgBox.Show(this,"Please select exactly one patient.");
				return;
			}
			DataRow row=(DataRow)gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag;
			long patNum=PIn.Long(row["patNum"].ToString());
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:patNum);
			SendToBack();
		}

	}
}