/*=============================================================================================================
Open Dental GPL license Copyright (C) 2003  Jordan Sparks, DMD.  http://www.open-dent.com,  www.docsparks.com
See header in FormOpenDental.cs for complete text.  Redistributions must retain this text.
===============================================================================================================*/
using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using System.Linq;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormInsPlans:FormODBase {
		private bool trojan;
		///<summary>READS-INS: null when the list is read from the database.</summary>
		private ApiListWindow<DataTable> _apiList;
		///<summary>To select when the list is drawn next. Null for none.</summary>
		private List<long> _listPlanNumsToSelect;

		///<summary></summary>
		public FormInsPlans(){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormInsTemplates_Load(object sender, System.EventArgs e) {
			//USA uses "Group Num", Canada uses "Plan Number"
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				labelGroupNum.Text=Lan.g(this,"Plan Number");
			}
			else {
				labelGroupNum.Text=Lan.g(this,"Group Num");
			}
			Program program=Programs.GetCur(ProgramName.Trojan);
			if(program!=null && program.Enabled) {
				trojan=true;
			}
			else{
				labelTrojanID.Visible=false;
				textTrojanID.Visible=false;
			}
			//No plan has more in the field.
			textGroupName.MaxLength=50;
			textGroupNum.MaxLength=50;
			textPlanNum.MaxLength=20;
			textTrojanID.MaxLength=100;
			SetFilterControlsAndAction(() => FillGrid(),textCarrier,textEmployer,textGroupName,textGroupNum,textPlanNum,textTrojanID,checkShowHidden);
			FillGrid();
		}

		private void FillGrid(bool isGetAll=false){
			if(InsuranceLists.IsOn()) {
				_apiList??=new ApiListWindow<DataTable>(gridMain,LayoutManager,"Insurance Plans",(x,y) => InsuranceLists.ReadPlans(y),DrawGrid,() => DrawGrid(InsPlans.MakeBigListTable()),
					x => PIn.Long(GetDataRow(x)["PlanNum"].ToString()),SelectPlans,isFollowed:true);
				_apiList.Ask(InsuranceLists.AskPlans(radioOrderEmp.Checked,textEmployer.Text,textCarrier.Text,textGroupName.Text,textGroupNum.Text,textPlanNum.Text,textTrojanID.Text,checkShowHidden.Checked,
					isGetAll));
				return;
			}
			Cursor=Cursors.WaitCursor;
			DrawGrid(InsPlans.GetBigList(radioOrderEmp.Checked,textEmployer.Text,textCarrier.Text,
				textGroupName.Text,textGroupNum.Text,textPlanNum.Text,textTrojanID.Text,checkShowHidden.Checked,isGetAll));
			SelectPlans();
			Cursor=Cursors.Default;
		}

		///<summary>The list as it is now, also when the same was asked for before.</summary>
		private void RefreshGrid() {
			_apiList?.Forget();
			FillGrid();
		}

		///<summary>After a merge: the plan that is left.</summary>
		private void SelectPlans() {
			if(_listPlanNumsToSelect==null) {
				return;
			}
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				if(_listPlanNumsToSelect.Contains(PIn.Long(GetDataRow(i)["PlanNum"].ToString()))) {
					gridMain.SetSelected(i,true);
				}
			}
			_listPlanNumsToSelect=null;
		}

		private void DrawGrid(DataTable table) {
			int selectedRow;//preserves the selected row.
			string planNumSelected="";//The grid may have been sorted by a column, so the selected plan is found again by PlanNum.
			if(gridMain.SelectedIndices.Length==1){
				selectedRow=gridMain.SelectedIndices[0];
				if(gridMain.ListGridRows[selectedRow].Tag is DataRow dataRowSelected) {
					planNumSelected=dataRowSelected["PlanNum"].ToString();
				}
			}
			else{
				selectedRow=-1;
			}
			//USA uses Group Num, Canada uses Plan Num
			string groupNum="Group#";
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				groupNum="Plan#";
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lans.g("TableInsurancePlans","Employer"),140);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Carrier"),140);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Phone"),85){ IsPhoneNumber=true };//CRM-3c (docs/specs/click-to-call.md, section 7.3): Call <number> in the cell's menu when the softphone is on
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Address"),117);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","City"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","ST"),25);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")){//Canadian. en-CA or fr-CA
				col=new GridColumn(Lans.g("TableInsurancePlans","Prov"),40);
			}
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Zip"),50);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")){
				col=new GridColumn(Lans.g("TableInsurancePlans","Postal"),50);
			}
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans",groupNum),70);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Group Name"),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","noE"),35);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","ElectID"),45);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","Subs"),40);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lans.g("TableInsurancePlans","In Net"),45,HorizontalAlignment.Center);//25.3: PPO, flat copay and capitation plans
			gridMain.Columns.Add(col);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				col=new GridColumn(Lan.g("TableCarriers","CDAnet"),50);
				gridMain.Columns.Add(col);
			}
			if(trojan){
				col=new GridColumn(Lans.g("TableInsurancePlans","TrojanID"),60);
				gridMain.Columns.Add(col);
			}
			//PlanNote not shown
			gridMain.ListGridRows.Clear();
			GridRow row;
			//Carrier carrier;
			for(int i=0;i<table.Rows.Count;i++) {
				row=new GridRow();
				row.Cells.Add(table.Rows[i]["EmpName"].ToString());
				row.Cells.Add(table.Rows[i]["CarrierName"].ToString());
				row.Cells.Add(table.Rows[i]["Phone"].ToString());
				row.Cells.Add(table.Rows[i]["Address"].ToString());
				row.Cells.Add(table.Rows[i]["City"].ToString());
				row.Cells.Add(table.Rows[i]["State"].ToString());
				row.Cells.Add(table.Rows[i]["Zip"].ToString());
				row.Cells.Add(table.Rows[i]["GroupNum"].ToString());
				row.Cells.Add(table.Rows[i]["GroupName"].ToString());
				row.Cells.Add(table.Rows[i]["noSendElect"].ToString());
				row.Cells.Add(table.Rows[i]["ElectID"].ToString());
				row.Cells.Add(table.Rows[i]["subscribers"].ToString());
				row.Cells.Add(table.Rows[i]["InNet"].ToString());
				if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
					row.Cells.Add((table.Rows[i]["IsCDA"].ToString()=="0")?"":"X");
				}
				if(trojan){
					row.Cells.Add(table.Rows[i]["TrojanID"].ToString());
				}
				row.Tag=table.Rows[i];//The grid can be sorted by column, so rows are read through their tag, not by index into the table.
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			if(planNumSelected!="") {
				selectedRow=gridMain.ListGridRows.FindIndex(x => ((DataRow)x.Tag)["PlanNum"].ToString()==planNumSelected);
			}
			gridMain.SetSelected(selectedRow,true);
		}

		///<summary>The table's row that a grid row shows, also after the user sorted the grid by a column.</summary>
		private DataRow GetDataRow(int gridRowIndex) {
			return (DataRow)gridMain.ListGridRows[gridRowIndex].Tag;
		}

		private bool InsPlanExists(InsPlan insPlan) {
			if(insPlan==null || insPlan.PlanNum==0) {
				MsgBox.Show(this,"Insurance plan selected no longer exists.");
				RefreshGrid();
				return false;
			}
			return true;
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e){
			InsPlan insPlan;
			long planNum=PIn.Long(GetDataRow(e.Row)["PlanNum"].ToString());
			if(InsuranceLists.IsOn()) {
				insPlan=new InsPlan { PlanNum=planNum };//Edit Insurance Plan reads it, and says so when it is gone
			}
			else {
				insPlan=InsPlans.GetPlan(planNum,null);
				if(!InsPlanExists(insPlan)) {
					return;
				}
			}
			using IDisposable saves=_apiList?.Saves();
			using FormInsPlan formInsPlan=new FormInsPlan(insPlan,null,null);
			formInsPlan.ShowDialog();
			if(formInsPlan.DialogResult!=DialogResult.OK) {
				return;
			}
			FillGrid();
		}

		private void radioOrderEmp_Click(object sender, System.EventArgs e) {
			FillGrid();
		}

		private void radioOrderCarrier_Click(object sender, System.EventArgs e) {
			FillGrid();
		}
		
		private void butGetAll_Click(object sender,EventArgs e) {
			FillGrid(true);
		}

		private void butMerge_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPlanMerge)) {
				return;
			}
			//MA-ROUTE-INS: the API lets one merge run at a time, by a lock of its own
			string insPlanMergeComputerName=InsuranceCalls.IsOn() ? "" : PrefC.GetStringNoCache(PrefName.InsPlanMergeInProgress);
			if(insPlanMergeComputerName!="") {
				if(insPlanMergeComputerName==ODEnvironment.MachineName){
					if(!MsgBox.Show(MsgBoxButtons.YesNo,$"A merge is already in progress on this workstation. Please wait for the merge to complete before beginning a new merge." +
						$" Only begin a new merge if you have verified there is no instance of Open PMS - Dental on this machine with a merge in progess. Beginning a new merge while another" +
						$" merge is in progress could cause errors. Continue?")){
						return;
					}
				}
				else {
					MsgBox.Show($"Merging is already in progress from workstation {insPlanMergeComputerName}. Please wait for them to complete and try again.");
					return;
				}
			}
			if(gridMain.SelectedIndices.Length<2) {
				MessageBox.Show(Lan.g(this,"Please select at least two items first."));
				return;
			}
			List<DataRow> listDataRows=gridMain.SelectedIndices.Select(x => GetDataRow(x)).ToList();
			List<long> listPlanNums=listDataRows.Select(x => PIn.Long(x["PlanNum"].ToString())).ToList();
			InsPlan[] insPlanSelectedArray=null;
			if(!InsuranceReadsL.TryRead(this,() => insPlanSelectedArray=InsuranceLists.GetPlans(listPlanNums).ToArray())) {
				return;
			}
			if(insPlanSelectedArray.Length<listPlanNums.Count) {//combined or deleted on another computer since the list was filled
				MessageBox.Show(InsuranceCalls.GetGoneText("plans"));
				RefreshGrid();
				return;
			}
			for(int i=0;i<insPlanSelectedArray.Length;i++){
				insPlanSelectedArray[i].NumberSubscribers=PIn.Int(listDataRows[i]["subscribers"].ToString());
			}
			using FormInsPlansMerge formInsPlansMerge=new FormInsPlansMerge();
			formInsPlansMerge.InsPlanArrayAll=insPlanSelectedArray;
			formInsPlansMerge.ShowDialog();
			if(formInsPlansMerge.DialogResult!=DialogResult.OK){
				return;
			}
			//If bluebook is on and the select plan to merge into is not bluebook eligible, we might need to warn the user if there are bluebook eligible plans
			//selected to merge that will lose their data.
			bool isBluebookOn=PrefC.GetEnum<AllowedFeeSchedsAutomate>(PrefName.AllowedFeeSchedsAutomate)==AllowedFeeSchedsAutomate.BlueBook;
			int planCount=GetInsBlueBookCount(formInsPlansMerge.InsPlanToMergeTo,insPlanSelectedArray);
			if(isBluebookOn && planCount > 0) {//Make sure user wants to merge selected plans that are Category Percentage with no fee schedule attached, if applicable.
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,Lan.g(this,"Plans that have 'Use Blue Book' checked and a PlanType of Category Percentage that are merged into "
					+ "a plan that has a Fee Schedule or a different PlanType will no longer be eligible for Blue Book estimates and will have their Blue Book "
					+ $"data deleted. Blue Book data will be deleted for {planCount} of the selected plans. Would you like to continue?")))
				{
					return;
				}
			}
			//Do the merge.
			InsPlan insPlanToMergeTo=formInsPlansMerge.InsPlanToMergeTo.Copy();
			//List<Benefit> benList=Benefits.RefreshForPlan(planToMergeTo,0);
			Cursor=Cursors.WaitCursor;
			//We are changing plans here, but not carriers, so no log entry of a changed carrier is needed. Estimates are not computed, for speed.
			using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<InsPlan>(insPlanSelectedArray).Begin();
			InsPlanMergeResult insPlanMergeResult=InsPlans.Merge(new List<InsPlan>(insPlanSelectedArray),insPlanToMergeTo);
			if(insPlanMergeResult.ListErrors.Count>0) {
				MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste("Encountered the following error(s) when merging insurance plans:\n"
					+string.Join("\r\n",insPlanMergeResult.ListErrors)+"\r\n");
				msgBoxCopyPaste.Show();
			}
			if(insPlanMergeResult.ExceptionStopped!=null) {
				Cursor=Cursors.Default;
				string textStopped=Lan.g(this,"The merge stopped before all the plans were combined. Combine the plans still in the list again.");
				if(InsuranceCalls.IsOn()) {
					textStopped=Lan.g(this,"The plans were not all combined.")+"\r\n"+InsuranceCalls.GetUserText(insPlanMergeResult.ExceptionStopped);
				}
				FriendlyException.Show(textStopped,insPlanMergeResult.ExceptionStopped);
				Cursor=Cursors.WaitCursor;
			}
			_listPlanNumsToSelect=listPlanNums;//highlight the merged plan
			RefreshGrid();
			Cursor=Cursors.Default;
		}

		///<summary>Returns the number of plans for which insbluebook entries will be deleted.</summary>
		private int GetInsBlueBookCount(InsPlan insPlanToMergeTo,InsPlan[] insPlanSeletedArray) {
			int planCount=0;
			if(insPlanToMergeTo.IsBlueBookEnabled && insPlanToMergeTo.PlanType=="") {//Plan to merge to is blue book eligible, so no insbluebooks will be deleted.
				return planCount;
			}
			for(int i=0;i<insPlanSeletedArray.Length;i++) {
				if(insPlanSeletedArray[i].PlanType=="" && insPlanSeletedArray[i].IsBlueBookEnabled) {//This will exclude the planToMergeTo which is in the array.
					planCount+=1;
				}
			}
			return planCount;
		}

		private void butHide_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPlanEdit)) {
				return;
			}
			int unusedCount=0;
			if(!InsuranceReadsL.TryRead(this,() => unusedCount=InsPlans.UnusedGetCount())) {
				return;
			}
			if(unusedCount==0) {
				MsgBox.Show(this,"All plans are in use.");
				return;
			}
			string msgText=unusedCount.ToString()+" "+Lan.g(this,"plans found that are not in use by any subscribers.  Hide all of them?");
			if(MessageBox.Show(msgText,"",MessageBoxButtons.YesNo)!=DialogResult.Yes){
				return;
			}
			if(!InsuranceL.TrySave(InsPlans.UnusedHideAll)) {
				return;
			}
			RefreshGrid();
			MsgBox.Show(this,"Done.");
		}

	}
}