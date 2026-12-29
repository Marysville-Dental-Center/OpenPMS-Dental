using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.ReportingComplex;
using System.Collections.Generic;
using OpenPmsDental.UI;
using System.Linq;
using CodeBase;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpClaimNotSent : FormODBase {
		DateTime _startDate=new DateTime();
		DateTime _endDate=new DateTime();
		private List<ClaimTracking> _listNewClaimTrackings=new List<ClaimTracking>();
		private List<ClaimTracking> _listOldClaimTrackings=new List<ClaimTracking>();
		private List<Userod> _listClaimSentEditUsers=new List<Userod>();
		private ContextMenuStrip rightClickMenu=new ContextMenuStrip();

		///<summary></summary>
		public FormRpClaimNotSent(){
			InitializeComponent();
			ReportPeriodRows.AddBelowRangePicker(this,odDateRangePicker);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			gridMain.ContextMenuStrip=rightClickMenu;
			gridMain.DoAddGridItemsToContextMenuStrip=true;
			Lan.F(this);
		}

		private void FormClaimNotSent_Load(object sender, System.EventArgs e) {
			SetFilterControlsAndAction(() => { FillGrid(); }
				,odDateRangePicker,comboClinicMulti,comboBoxInsFilter
			);
			odDateRangePicker.SetDateTimeTo(DateTime.Now.Date);
			odDateRangePicker.SetDateTimeFrom(odDateRangePicker.GetDateTimeTo().AddDays(-7)); //default to the previous week
			if(!ReportRuns.IsByApi("ClaimsNotSent")) {
				_listClaimSentEditUsers=Userods.GetUsersByPermission(EnumPermType.ClaimSentEdit,false);
				_listOldClaimTrackings=ClaimTrackings.RefreshForUsers(ClaimTrackingType.ClaimUser,_listClaimSentEditUsers.Select(x => x.UserNum).ToList());
				_listNewClaimTrackings=_listOldClaimTrackings.Select(x => x.Copy()).ToList();
			}
			//Fill the Ins Filter box
			//comboBoxInsFilter.Items.Add(Lan.g(this,"All"));//always adding an 'All' option first
			foreach(ClaimNotSentStatuses claimStat in Enum.GetValues(typeof(ClaimNotSentStatuses))) {
				comboBoxInsFilter.Items.Add(claimStat);
			}
			comboBoxInsFilter.SelectedIndex=0;//Pre-select 'All' for the user
			//Fill the right-click menu for the grid
			List<ToolStripMenuItem> listMenuItems=new List<ToolStripMenuItem>();
			//The first item in the list will always exists, but we toggle it's visibility to only show when 1 row is selected.
			listMenuItems.Add(new ToolStripMenuItem(Lan.g(this,"Go to Account"),null,new EventHandler(gridMain_RightClickHelper)));
			listMenuItems[0].Tag=0;//Tags are used to identify what to do in gridMain_RightClickHelper.
			rightClickMenu.Items.AddRange(listMenuItems.ToArray());
			rightClickMenu.Opening+=(o,ea) => {
				rightClickMenu.Items[0].Visible=(gridMain.SelectedIndices.Count()==1);//Only show 'Go to Account' when there is exactly 1 row selected.
			};
			FillGrid();
		}

		///<summary>Gets all unsent claims in the database between the user entered date range and with the appropriate user selected filters.</summary>
		private void FillGrid() {
			if(!ValidateFilters()) {
				return;
			}
			List<long> listClinicNums=ReportAnswerL.GetClinicNumsOfQuery(comboClinicMulti);
			DataTable table;
			if(ReportRuns.IsByApi("ClaimsNotSent")) {
				table=ReadClaims(false,out string _);
				if(table==null) {
					return;//cancelled, or the user was told; the list stays
				}
			}
			else {
				table=RpClaimNotSent.GetClaimsNotSent(_startDate,_endDate,listClinicNums,false
					,(ClaimNotSentStatuses)comboBoxInsFilter.SelectedItem);//this query can get slow with a large number of clinics (like NADG)
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g(gridMain.TranslationName,"Clinic"),90);
				gridMain.Columns.Add(col);
			}
			col=new GridColumn(Lan.g(gridMain.TranslationName,"Date of Service"),92,GridSortingStrategy.DateParse);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(gridMain.TranslationName,"Claim Type"),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(gridMain.TranslationName,"Claim Status"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(gridMain.TranslationName,"Patient Name"),148);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(gridMain.TranslationName,"Carrier Name"),150);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(gridMain.TranslationName,"Claim Fee"),90,GridSortingStrategy.AmountParse);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(gridMain.TranslationName,"Proc Codes"),100);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i = 0;i<table.Rows.Count;i++) {
				row=new GridRow();
				if(PrefC.HasClinicsEnabled) {
					row.Cells.Add(table.Rows[i]["Clinic"].ToString());
				}
				DateTime dateService=PIn.Date(table.Rows[i]["DateService"].ToString());
				row.Cells.Add(dateService.ToShortDateString());
				string type=table.Rows[i]["ClaimType"].ToString();
				switch(type) {
					case "P":
						type="Pri";
						break;
					case "S":
						type="Sec";
						break;
					case "PreAuth":
						type="Preauth";
						break;
					case "Other":
						type="Other";
						break;
					case "Cap":
						type="Cap";
						break;
					case "Med":
						type="Medical";//For possible future use.
						break;
					default:
						type="Error";//Not allowed to be blank.
						break;
				}
				row.Cells.Add(type);
				row.Cells.Add(table.Rows[i]["ClaimStatus"].ToString());
				row.Cells.Add(table.Rows[i]["Patient Name"].ToString());
				row.Cells.Add(table.Rows[i]["CarrierName"].ToString());
				row.Cells.Add(PIn.Double(table.Rows[i]["ClaimFee"].ToString()).ToStringNetFx("c"));
				row.Cells.Add(table.Rows[i]["ProcCodes"].ToString());
				UnsentInsClaim unsentClaim=new UnsentInsClaim();
				unsentClaim.ClaimNum=PIn.Long(table.Rows[i]["ClaimNum"].ToString());
				unsentClaim.PatNum=PIn.Long(table.Rows[i]["PatNum"].ToString());
				ClaimTracking claimTrackingCur=_listNewClaimTrackings.FirstOrDefault(x => x.ClaimNum==unsentClaim.ClaimNum);
				if(claimTrackingCur!=null) {
					unsentClaim.ClaimTrackingNum=claimTrackingCur.ClaimTrackingNum;
				}
				row.Tag=unsentClaim;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		///<summary>RD-8: reads the claims through the OpenPMS API, into a table with the columns of the query. Null when the user cancelled or was told why not. hasClaimTypeExpanded: "Primary" and
		///not P.</summary>
		private DataTable ReadClaims(bool hasClaimTypeExpanded,out string asOfText) {
			asOfText="";
			ReportAnswer reportAnswer=ReportRunL.Run("ClaimsNotSent",new ReportRunRequest {
				DateFrom=DateOnly.FromDateTime(_startDate),
				DateTo=DateOnly.FromDateTime(_endDate),
				ClinicNums=ReportAnswerL.GetClinicNums(comboClinicMulti),
				Options=ReportRunL.ToOptions(("Claims",((ClaimNotSentStatuses)comboBoxInsFilter.SelectedItem).ToString()))
			});
			if(reportAnswer==null) {
				return null;
			}
			try {
				List<(string name,Func<ReportAnswerRow,object> funcGet)> listColumns=new List<(string name,Func<ReportAnswerRow,object> funcGet)>();
				if(PrefC.HasClinicsEnabled) {
					listColumns.Add(("Clinic",x => Clinics.GetAbbr(x.GetNum("ClinicNum"))));
				}
				listColumns.Add(("DateService",x => x.GetDate("Date")));
				listColumns.Add(("ClaimType",x => hasClaimTypeExpanded ? GetClaimTypeText(x.GetText("ClaimType")) : x.GetText("ClaimType")));
				listColumns.Add(("ClaimStatus",x => GetClaimStatusText(x.GetText("ClaimStatus"))));
				listColumns.Add(("Patient Name",x => x.GetText("Patient")));
				listColumns.Add(("CarrierName",x => x.GetText("Carrier")));
				listColumns.Add(("ClaimFee",x => x.GetMoney("Amount")));
				listColumns.Add(("ProcCodes",x => ReportAnswerL.JoinTextsAsAnswered(x,"ProcCodes")));
				listColumns.Add(("ClaimNum",x => x.GetNum("ClaimNum")));
				listColumns.Add(("PatNum",x => x.GetNum("PatNum")));
				DataTable table=ReportAnswerL.ToDataTable(reportAnswer.GetTable("Claims").Rows,listColumns.ToArray());
				asOfText=reportAnswer.GetAsOfText();
				return table;
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("ClaimsNotSent",ex);
				return null;
			}
		}

		private static string GetClaimTypeText(string claimType) {
			switch(claimType) {
				case "P":
					return "Primary";
				case "S":
					return "Secondary";
				case "Cap":
					return "Capitation";
				default:
					return claimType;
			}
		}

		private static string GetClaimStatusText(string claimStatus) {
			switch(claimStatus) {
				case "U":
					return "Unsent";
				case "H":
					return "Hold";
				case "I":
					return "InProc";
				case "W":
					return "WaitQ";
				default:
					return claimStatus;
			}
		}

		///<summary>Checks the filters available on this form for correct format, order, and non-empty selections.
		///Will return false and show a message to the user if filters are not valid.  Otherwise, returns true.</summary>
		private bool ValidateFilters() {
			//ODDateRangePicker only does the bare minimum for date validation
			if(odDateRangePicker.GetDateTimeFrom()==DateTime.MinValue || odDateRangePicker.GetDateTimeTo()==DateTime.MinValue) {
				MsgBox.Show(this,"Please enter valid dates.");
				return false;
			}
			if(_endDate<_startDate) {
				MsgBox.Show(this,"End date cannot be before start date.");
				return false;
			}
			if(PrefC.HasClinicsEnabled && comboClinicMulti.ListClinicNumsSelected.Count==0) {
				MsgBox.Show(this,"At least one clinic must be selected.");
				return false;
			}
			_startDate=odDateRangePicker.GetDateTimeFrom();
			_endDate=odDateRangePicker.GetDateTimeTo();
			return true;
		}

		///<summary>Uses the report complex pattern to print the same report generated by FillGrid()</summary>
		private void butRunReport_Click(object sender,EventArgs e) {
			if(!ValidateFilters()) {
				return;
			}
			ReportComplex report=new ReportComplex(true,false);
			List<long> listClinicNums=ReportAnswerL.GetClinicNumsOfQuery(comboClinicMulti);
			DataTable table;
			if(ReportRuns.IsByApi("ClaimsNotSent")) {
				table=ReadClaims(true,out string asOfText);
				if(table==null) {
					return;
				}
				report.AsOfText=asOfText;
			}
			else {
				table=RpClaimNotSent.GetClaimsNotSent(_startDate,_endDate,listClinicNums,true,(ClaimNotSentStatuses)comboBoxInsFilter.SelectedItem);
			}
			string subtitleClinics="";
			subtitleClinics=comboClinicMulti.GetStringSelectedClinics();
			report.ReportName=Lan.g(this,"Claims Not Sent");
			report.AddTitle("Title",Lan.g(this,"Claims Not Sent"));
			if(PrefC.HasClinicsEnabled) {
				report.AddSubTitle("Clinics",subtitleClinics);
			}
			QueryObject query=report.AddQuery(table,"Date: " + DateTime.Today.ToShortDateString());
			if(PrefC.HasClinicsEnabled) {
				query.AddColumn("Clinic",60,FieldValueType.String);
			}
			query.AddColumn("Date",85,FieldValueType.Date);
			query.GetColumnDetail("Date").StringFormat="d";
			query.AddColumn("Type",90,FieldValueType.String);
			query.AddColumn("Claim Status",100,FieldValueType.String);
			query.AddColumn("Patient Name",150,FieldValueType.String);
			query.AddColumn("Insurance Carrier",150,FieldValueType.String);
			query.AddColumn("Amount",90,FieldValueType.Number);
			query.AddColumn("Proc Codes",90);
			report.AddPageNum();
			if(!report.SubmitQueries()) {
				return;
			}
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			FillGrid();
		}

		///<summary>Click method used by all gridMain right click options.
		///We identify what logic to run by the menuItem.Tag.</summary>
		private void gridMain_RightClickHelper(object sender,EventArgs e) {
			int index=gridMain.GetSelectedIndex();
			if(index==-1) {
				return;
			}
			int menuCode=(int)((ToolStripMenuItem)sender).Tag;
			switch(menuCode) {
				case 0://Go to Account
					GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:((UnsentInsClaim)gridMain.ListGridRows[index].Tag).PatNum);
					break;
			}
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			Claim claim=Claims.GetClaim(((UnsentInsClaim)gridMain.ListGridRows[e.Row].Tag).ClaimNum);
			if(claim==null) {
				MsgBox.Show(this,"The claim has been deleted.");
				FillGrid();
				return;
			}
			Patient pat=Patients.GetPat(claim.PatNum);
			if(pat==null) {
				MsgBox.Show(this,Claims.MESSAGE_PATIENT_GONE);
				return;
			}
			Family fam=Patients.GetFamily(pat.PatNum);
			using FormClaimEdit FormCE=new FormClaimEdit(claim,pat,fam);
			FormCE.IsNew=false;
			FormCE.ShowDialog();
			if(FormCE.DialogResult==DialogResult.OK) {
				FillGrid();//FillGrid() is necessary here as we are allowing the user to open up claim details and they could change the claim status or claim type.
				return;
			}
		}

		///<summary>Only used in this form to keep track of both the ClaimNum and PatNum within the grid. This is the grid's tag object.</summary>
		private class UnsentInsClaim {
			public long ClaimNum;
			public long PatNum;
			public long ClaimTrackingNum;
		}

	}
}