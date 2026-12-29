using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormInsPlansOverrides:FormODBase {
		private long _codeNum;
		private bool _isTrojanEnabled;
		///<summary>READS-INS: null when the list is read from the database.</summary>
		private ApiListWindow<DataTable> _apiList;

		///<summary></summary>
		public FormInsPlansOverrides(long codeNum){
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_codeNum=codeNum;
		}

		private void FormInsTemplates_Load(object sender, System.EventArgs e) {
			string planOrGroupNum="Group Num";
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canada
				planOrGroupNum="Plan Number";
			}
			labelGroupNum.Text=Lan.g(this,planOrGroupNum);
			//No plan has more in the field.
			textGroupName.MaxLength=50;
			textGroupNum.MaxLength=50;
			textPlanNum.MaxLength=20;
			textTrojanID.MaxLength=100;
			SetFilterControlsAndAction(() => FillGrid(),textCarrier,textEmployer,textGroupName,textGroupNum,textPlanNum,textTrojanID,checkShowHidden);
			Program program=Programs.GetCur(ProgramName.Trojan);
			if(program!=null && program.Enabled) { //If trojan bridge exists and is enabled, allow user to filter upon TrojanID.
				_isTrojanEnabled=true;
				FillGrid();
				return;
			}
			labelTrojanID.Visible=false;
			textTrojanID.Visible=false;
			FillGrid();
		}

		private void FillGrid(bool isGetAll=false){
			if(InsuranceLists.IsOn()) {
				_apiList??=new ApiListWindow<DataTable>(gridMain,LayoutManager,"Plans with overrides",(x,y) => InsuranceLists.ReadPlans(y),DrawGrid,() => DrawGrid(InsPlans.MakeBigListTable()),
					x => (long)gridMain.ListGridRows[x].Tag,isFollowed:true);
				_apiList.Ask(InsuranceLists.AskPlans(radioOrderEmp.Checked,textEmployer.Text,textCarrier.Text,textGroupName.Text,textGroupNum.Text,textPlanNum.Text,textTrojanID.Text,checkShowHidden.Checked,
					isGetAll,_codeNum));
				return;
			}
			Cursor=Cursors.WaitCursor;
			DataTable table=InsPlans.GetBigList(radioOrderEmp.Checked,textEmployer.Text,textCarrier.Text,
				textGroupName.Text,textGroupNum.Text,textPlanNum.Text,textTrojanID.Text,checkShowHidden.Checked,isGetAll,_codeNum);
			DrawGrid(table);
			Cursor=Cursors.Default;
		}

		///<summary>Says so and answers true while the plans asked for are not there yet.</summary>
		private bool SayIfLoading() {
			return _apiList!=null && _apiList.SayIfLoading();
		}

		private void DrawGrid(DataTable table) {
			string groupNum="Group#";
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canada
				groupNum="Plan#";
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lans.g("TableInsurancePlans","Employer"),115);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Carrier"),114);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans",groupNum),70);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Group Name"),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Subs"),40);
			gridMain.Columns.Add(col);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				col=new GridColumn(Lan.g("TableCarriers","CDAnet"),50);
				gridMain.Columns.Add(col);
			}
			if(_isTrojanEnabled){ // If trojan bridge exists and is enabled, show TrojanID column in grid
				col=new GridColumn(Lans.g("TableInsurancePlans","TrojanID"),60);
				gridMain.Columns.Add(col);
			}
			col=new GridColumn(Lans.g("TableInsurancePlans","NoBillIns Override"),111);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<table.Rows.Count;i++) {
				row=new GridRow();
				row.Cells.Add(table.Rows[i]["EmpName"].ToString());
				row.Cells.Add(table.Rows[i]["CarrierName"].ToString());
				row.Cells.Add(table.Rows[i]["GroupNum"].ToString());
				row.Cells.Add(table.Rows[i]["GroupName"].ToString());
				row.Cells.Add(table.Rows[i]["subscribers"].ToString());
				if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
					row.Cells.Add((table.Rows[i]["IsCDA"].ToString()=="0")?"":"X");
				}
				if(_isTrojanEnabled) { // If trojan bridge exists and is enabled, show TrojanID column in grid
					row.Cells.Add(table.Rows[i]["TrojanID"].ToString());
				}
				string noBillInsOverride=table.Rows[i][InsuranceLists.COLUMN_NO_BILL_INS].ToString();//blank when the insurance plan does not have an override
				if(noBillInsOverride!="") {
					noBillInsOverride=PIn.Enum<NoBillInsOverride>(noBillInsOverride).GetDescription();
				}
				row.Cells.Add(noBillInsOverride);
				row.Tag=PIn.Long(table.Rows[i]["PlanNum"].ToString());//Tag the row with the PlanNum to easily get list of selected PlanNums later on
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void radioOrderEmp_Click(object sender, System.EventArgs e) {
			FillGrid();
		}

		private void radioOrderCarrier_Click(object sender, System.EventArgs e) {
			FillGrid();
		}

		private void butBillIns_Click(object sender,EventArgs e) {
			UpsertNoBillInsOverrides(NoBillInsOverride.BillToIns); 
		}

		private void ButDontBill_Click(object sender,EventArgs e) {
			UpsertNoBillInsOverrides(NoBillInsOverride.DoNotUsuallyBillToIns);
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(SayIfLoading()) {
				return;
			}
			List<long> listPlanNums=gridMain.SelectedTags<long>();//Get list of all the selected insurance PlanNums
			int numSelectedPlans=listPlanNums.Count;
			if(numSelectedPlans==0) { 
				MsgBox.Show(this,"Please select insurance plan(s) first.");
				return;
			}
			string message=$"{Lan.g(this,"You are about to delete the 'Do not usually bill to Ins' override for")} {numSelectedPlans} {Lan.g(this,"insurance plan(s). Are you sure?")}";
			if(!MsgBox.Show(MsgBoxButtons.YesNo,message)) {
				return;
			}
			using IDisposable saves=_apiList?.Saves();
			//Delete all NoBillIns overrides for the selected PlanNums from the db
			bool isDeleted=SetupSaveL.TrySave(() => InsPlanPreferences.DeleteMany(_codeNum,InsPlanPrefFKeyType.ProcCodeNoBillIns,listPlanNums));
			FillGrid();
			if(!isDeleted) {
				return;
			}
			MsgBox.Show(this,"Done");
		}

		private void UpsertNoBillInsOverrides(NoBillInsOverride noBillInsOverride) {
			if(SayIfLoading()) {
				return;
			}
			List<long> listPlanNums=gridMain.SelectedTags<long>();//Get list of all the selected insurance PlanNums
			int numSelectedPlans=listPlanNums.Count;
			if(numSelectedPlans==0) {
				MsgBox.Show(this,"Please select insurance plan(s) first.");
				return;
			}
			string message=Lan.g(this,$"You are about to set the 'Do not usually bill to Ins' override to '{noBillInsOverride.GetDescription()}' for")+
				$" {numSelectedPlans} {Lan.g(this,"insurance plan(s). Are you sure?")}";
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,message)) {
				return;
			}
			using IDisposable saves=_apiList?.Saves();
			//Inserts or updates the NoBillIns override for the selected PlanNums. Does not delete. User must click butDelete to delete any overrides. 
			bool isSaved=SetupSaveL.TrySave(() => InsPlanPreferences.UpsertMany(_codeNum,InsPlanPrefFKeyType.ProcCodeNoBillIns,listPlanNums,
				POut.Enum<NoBillInsOverride>(noBillInsOverride)));
			FillGrid();
			if(!isSaved) {
				return;
			}
			MsgBox.Show(this,"Done");
		}

		private void butSelectAll_Click(object sender,EventArgs e) {
			if(SayIfLoading()) {
				return;
			}
			gridMain.SetAll(true);//Selects all the rows in the grid
		}

		private void butGetAll_Click(object sender,EventArgs e) {
			FillGrid(true);//By default, FillGrid limits number of DataTable rows retrieved to 200, this will retrieve every single DataTable row and display in grid.
		}

	}
}