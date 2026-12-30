using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormRpAging : FormODBase {
		private List<Provider> _listProviders;
		private List<Def> _listBillingTypeDefs;

		///<summary></summary>
		public FormRpAging(){
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRpAging_Load(object sender, System.EventArgs e) {
			_listProviders=Providers.GetListReports();
			DateTime lastAgingDate=PrefC.GetDate(PrefName.DateLastAging);
			if(lastAgingDate.Year<1880) {
				textDate.Text="";
			}
			else{
				textDate.Text=DateTime.Today.ToShortDateString();
			}
			_listBillingTypeDefs=Defs.GetDefsForCategory(DefCat.BillingTypes,true);
			for(int i=0;i<_listBillingTypeDefs.Count;i++){
				listBillType.Items.Add(_listBillingTypeDefs[i].ItemName);
			}
			if(listBillType.Items.Count>0){
				listBillType.SelectedIndex=0;
			}
			listBillType.Visible=false;
			checkBillTypesAll.Checked=true;
			for(int i=0;i<_listProviders.Count;i++){
				listProv.Items.Add(_listProviders[i].GetLongDesc());
			}
			if(listProv.Items.Count>0) {
				listProv.SelectedIndex=0;
			}
			checkProvAll.Checked=true;
			listProv.Visible=false;
			if(!PrefC.HasClinicsEnabled) {
				listClin.Visible=false;
				labelClin.Visible=false;
				checkAllClin.Visible=false;
			}
			else {
				List<Clinic> listClinics = Clinics.GetForUserod(Security.CurUser,true,"Unassigned").ToList();
				if(Clinics.GetClinic(Clinics.ClinicNum)!=null && !listClinics.Exists(x => x.ClinicNum==Clinics.ClinicNum)) {//Could have a hidden clinic selected. Null for a user who is limited to clinics and has none.
					listClinics.Add(Clinics.GetClinic(Clinics.ClinicNum));
				}
				listClin.Items.AddList<Clinic>(listClinics,x => x.Abbr+(x.IsHidden?(" "+Lan.g(this,"(hidden)")):""));
				listClin.SelectedIndex=listClinics.FindIndex(x => x.ClinicNum==Clinics.ClinicNum);//FindIndex could return -1, which is fine
				if(Clinics.ClinicNum==0) {
					checkAllClin.Checked=true;
					listClin.Visible=false;
				}
			}
			if(PrefC.GetBool(PrefName.AgingReportShowAgePatPayplanPayments)) {
				//Visibility set to false in designer, only set to visible here.  No UI for pref, only set true via query for specific customer.
				checkAgePatPayPlanPayments.Visible=true;
			}
			if(PrefC.GetBool(PrefName.FutureTransDatesAllowed) || PrefC.GetBool(PrefName.AccountAllowFutureDebits) 
				|| PrefC.GetBool(PrefName.AllowFutureInsPayments)) 
			{
				labelFutureTrans.Visible=true;//Set to false in designer
			}
			if(IsByApi()) {
				butQuery.Visible=false;//there is no query of this computer then
			}
		}

		private void checkBillTypesAll_Click(object sender,EventArgs e) {
			if(checkBillTypesAll.Checked){
				listBillType.Visible=false;
			}
			else{
				listBillType.Visible=true;
			}
		}

		private void checkProvAll_Click(object sender,EventArgs e) {
			if(checkProvAll.Checked) {
				listProv.Visible=false;
			}
			else {
				listProv.Visible=true;
			}
		}

		private void checkIncludeNeg_Click(object sender, System.EventArgs e) {
			if(!checkIncludeNeg.Checked){
				checkOnlyNeg.Checked=false;
			}
		}

		private void checkOnlyNeg_Click(object sender, System.EventArgs e) {
			if(checkOnlyNeg.Checked){
				checkIncludeNeg.Checked=true;
			}
		}

		private void checkIncludeInsNoBal_Click(object sender,EventArgs e) {
			if(!checkIncludeInsNoBal.Checked) {
				checkOnlyInsNoBal.Checked=false;
			}
		}

		private void checkOnlyInsNoBal_Click(object sender,EventArgs e) {
			if(checkOnlyInsNoBal.Checked) {
				checkIncludeInsNoBal.Checked=true;
			}
		}

		private void checkAllClin_Click(object sender,EventArgs e) {
			if(checkAllClin.Checked) {
				listClin.Visible=false;
			}
			else {
				listClin.Visible=true;
			}
		}

		private void listClin_Click(object sender,EventArgs e) {
			checkAllClin.Checked=false;//will not clear all selected indices
		}

		///<summary>RD-8 (docs/port-notes/READS-REPORTS.md): the balances are read through the OpenPMS API.</summary>
		private static bool IsByApi() {
			return ReportRuns.IsByApi("AgingAR");
		}

		private bool Validation() {
			if(!checkBillTypesAll.Checked && listBillType.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one billing type must be selected.");
				return false;
			}
			if(!checkProvAll.Checked && listProv.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one provider must be selected.");
				return false;
			}
			if(PrefC.HasClinicsEnabled && !checkAllClin.Checked && listClin.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one clinic must be selected.");
				return false;
			}
			if(!textDate.IsValid()) {
				MsgBox.Show(this,"Invalid date.");
				return false;
			}
			return true;
		}

		///<summary>Sets parameters/fills lists based on form controls.</summary>
		private RpAgingParamObject GetParamsFromForm() {
			RpAgingParamObject rpo=new RpAgingParamObject();
			rpo.AsOfDate=PIn.Date(textDate.Text);
			if(rpo.AsOfDate.Year<1880) {
				rpo.AsOfDate=DateTime.Today;
			}
			rpo.IsHistoric=(rpo.AsOfDate.Date!=DateTime.Today);
			rpo.IsWoAged=checkAgeWriteoffs.Checked;
			rpo.HasDateLastPay=checkHasDateLastPay.Checked;
			rpo.IsGroupByFam=radioGroupByFam.Checked;
			rpo.IsOnlyNeg=checkOnlyNeg.Checked;
			rpo.IsIncludeNeg=checkIncludeNeg.Checked;
			rpo.IsExcludeInactive=checkExcludeInactive.Checked;
			rpo.IsExcludeBadAddress=checkBadAddress.Checked;
			rpo.IsExcludeArchive=checkExcludeArchive.Checked;
			rpo.IsIncludeInsNoBal=checkIncludeInsNoBal.Checked;
			rpo.IsOnlyInsNoBal=checkOnlyInsNoBal.Checked;
			rpo.DoAgePatPayPlanPayments=checkAgePatPayPlanPayments.Checked;
			rpo.IsInsPayWoCombined=false;
			rpo.doExcludeIncomeTransfers=checkBoxExcludeIncomeTransfers.Checked;
			if(!checkBillTypesAll.Checked) {
				rpo.ListBillTypes=listBillType.SelectedIndices.OfType<int>().Select(x => _listBillingTypeDefs[x].DefNum).ToList();
			}
			if(!checkProvAll.Checked) {
				rpo.ListProvNums=listProv.SelectedIndices.OfType<int>().Select(x => _listProviders[x].ProvNum).ToList();
			}
			if(PrefC.HasClinicsEnabled) {
				if(checkAllClin.Checked) {
					rpo.ListClinicNums=Clinics.GetClinicNumsOfAll(Security.CurUser);
				}
				else {
					rpo.ListClinicNums=listClin.GetListSelected<Clinic>().Select(x => x.ClinicNum).ToList();
				}
			}
			rpo.AccountAge=AgeOfAccount.Any;
			if(radio30.Checked) {
				rpo.AccountAge=AgeOfAccount.Over30;
			}
			else if(radio60.Checked) {
				rpo.AccountAge=AgeOfAccount.Over60;
			}
			else if(radio90.Checked) {
				rpo.AccountAge=AgeOfAccount.Over90;
			}
			return rpo;
		}

		private ReportRunRequest MakeRequest() {
			RpAgingParamObject rpo=GetParamsFromForm();
			string GetChoice(bool isOnly,bool isIncluded) => isOnly ? "Only" : isIncluded ? "Include" : "Exclude";
			return new ReportRunRequest {
				AsOf=DateOnly.FromDateTime(rpo.AsOfDate),
				ProvNums=checkProvAll.Checked ? null : rpo.ListProvNums,
				ClinicNums=!PrefC.HasClinicsEnabled || checkAllClin.Checked ? null : rpo.ListClinicNums,
				Options=ReportRunL.ToOptions(
					("ByFamily",rpo.IsGroupByFam),
					("Age",rpo.AccountAge.ToString()),
					("Credits",GetChoice(rpo.IsOnlyNeg,rpo.IsIncludeNeg)),
					("InsuranceWithoutBalance",GetChoice(rpo.IsOnlyInsNoBal,rpo.IsIncludeInsNoBal)),
					("ExcludeInactive",rpo.IsExcludeInactive),
					("ExcludeArchived",rpo.IsExcludeArchive),
					("ExcludeBadAddress",rpo.IsExcludeBadAddress),
					("BillingTypes",checkBillTypesAll.Checked ? null : rpo.ListBillTypes),
					("AgeWriteOffs",rpo.IsWoAged),
					("AgePayPlanPayments",rpo.DoAgePatPayPlanPayments),
					("ExcludeIncomeTransfers",rpo.doExcludeIncomeTransfers),
					("LastPaymentDate",rpo.HasDateLastPay))
			};
		}

		private void butGenerateQuery_Click(object sender,EventArgs e) {
			if(IsByApi() || !Validation()) {//hidden then: there is no query of this computer
				return;
			}
			string queryStr=RpAging.GetQueryString(GetParamsFromForm());
			MsgBoxCopyPaste msgBox=new MsgBoxCopyPaste(queryStr);
			msgBox.Show(this);
		}

		private void checkBoxExcludeIncomeTransfers_CheckedChanged(object sender,EventArgs e) {
			if(checkBoxExcludeIncomeTransfers.Checked && !IsByApi()) {//by the API: its server takes this choice
				try {
					Version versionMySQL = new Version(MiscData.GetMySqlVersion());
					if(versionMySQL <= new Version("5.5.62")) { // highest version possible of MySQL 5.5
						MsgBox.Show(this,"This option has been disabled for MySQL 5.5. Call support for assistance in enabling this feature.");
						checkBoxExcludeIncomeTransfers.Enabled = false;
						checkBoxExcludeIncomeTransfers.Checked = false;
					}
				}
				catch(Exception ex) {
					//failed to get version, just proceed as if the version is OK
					ex.DoNothing();
				}
			}
			labelAgingExcludeTransfers.Visible=checkBoxExcludeIncomeTransfers.Checked;
		}

		private void radioGroupByFam_CheckedChanged(object sender,EventArgs e) {
			checkBoxExcludeIncomeTransfers.Visible=radioGroupByFam.Checked;
			if(!radioGroupByFam.Checked) {
				checkBoxExcludeIncomeTransfers.Checked=false;
			}
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(!Validation()) {
				return;
			}
			ReportComplex report=new ReportComplex(true,false); 
			DataTable tableAging=new DataTable();
			ReportAnswerTable reportAnswerTable=null;//null: read from the database
			if(IsByApi()) {
				ReportAnswer reportAnswer=ReportRunL.Run("AgingAR",MakeRequest());
				reportAnswerTable=reportAnswer?.FindTable("Balances");
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				ProgressWin progressOD = new ProgressWin {
					ActionMain=() => {
						tableAging=RpAging.GetAgingTable(GetParamsFromForm());
					}
				};
				progressOD.ShowDialog();
				if(progressOD.IsCancelled){
					return;
				}
			}
			report.IsLandscape=checkHasDateLastPay.Checked;
			report.ReportName=Lan.g(this,"AGING OF ACCOUNTS RECEIVABLE REPORT");
			report.AddTitle("Aging Report",Lan.g(this,"AGING OF ACCOUNTS RECEIVABLE"));
			report.AddSubTitle("PracTitle",PrefC.GetString(PrefName.PracticeTitle));
			report.AddSubTitle("AsOf",Lan.g(this,"As of ")+textDate.Text);
			if(radioAny.Checked){
				report.AddSubTitle("Balance",Lan.g(this,"Any Balance"));
			}
			if(radio30.Checked){
				report.AddSubTitle("Over30",Lan.g(this,"Over 30 Days"));
			}
			if(radio60.Checked){
				report.AddSubTitle("Over60",Lan.g(this,"Over 60 Days"));
			}
			if(radio90.Checked){
				report.AddSubTitle("Over90",Lan.g(this,"Over 90 Days"));
			}
			if(checkBillTypesAll.Checked){
				report.AddSubTitle("AllBillingTypes",Lan.g(this,"All Billing Types"));
			}
			else{
				report.AddSubTitle("",string.Join(", ",listBillType.SelectedIndices.OfType<int>().Select(x => _listBillingTypeDefs[x].ItemName)));
			}
			if(checkProvAll.Checked) {
				report.AddSubTitle("Providers",Lan.g(this,"All Providers"));
			}
			else {
				report.AddSubTitle("Providers",string.Join(", ",listProv.SelectedIndices.OfType<int>().Select(x => _listProviders[x].Abbr)));
			}
			if(checkAllClin.Checked) {
				report.AddSubTitle("Clinics",Lan.g(this,"All Clinics (includes hidden)"));
			}
			else {
				report.AddSubTitle("Clinics",string.Join(", ",listClin.GetListSelected<Clinic>().Select(x => x.Abbr)));
			}
			//Patient Account Aging Query-----------------------------------------------
			string titleQuery="Date "+DateTime.Today.ToShortDateString();
			string headingName=radioGroupByFam.Checked ? "Guarantor" : "Patient";
			int widthName=checkAgeWriteoffs.Checked ? 135 : 140;
			string headingWriteOff="-W/O "+(checkAgeWriteoffs.Checked ? "Change" : "Est");
			int widthWriteOff=checkAgeWriteoffs.Checked ? 85 : 80;
			if(IsByApi()) {
				try {
					AddBalances(report,reportAnswerTable,titleQuery,headingName,widthName,headingWriteOff,widthWriteOff);
				}
				catch(ApiException ex) {//an answer without a column or a sum
					ReportRunL.Tell("AgingAR",ex);
					return;
				}
			}
			else {
				bool isWoEstIncluded=true;
				if(checkAgeWriteoffs.Checked && tableAging.Select().All(x => Math.Abs(PIn.Double(x["InsWoEst"].ToString()))<=0.005)) {
					tableAging.Columns.Remove("InsWoEst");
					isWoEstIncluded=false;
				}
				QueryObject query=report.AddQuery(tableAging,titleQuery);
				query.AddColumn(headingName,widthName,FieldValueType.String);
				query.AddColumn("0-30 Days",80,FieldValueType.Number);
				query.AddColumn("31-60 Days",80,FieldValueType.Number);
				query.AddColumn("61-90 Days",80,FieldValueType.Number);
				query.AddColumn("> 90 Days",80,FieldValueType.Number);
				query.AddColumn("Total",80,FieldValueType.Number);
				if(isWoEstIncluded) {
					query.AddColumn(headingWriteOff,widthWriteOff,FieldValueType.Number);
				}
				query.AddColumn("-Ins Est",80,FieldValueType.Number);
				query.AddColumn("=Patient",80,FieldValueType.Number);
				if(checkHasDateLastPay.Checked) {
					query.AddColumn("",10);//add some space between the right alligned amounts and the left alligned date
					query.AddColumn("Last Pay Date",90,FieldValueType.Date);
				}
			}
			report.AddPageNum();
			report.AddGridLines();
			if(!report.SubmitQueries()) {
				return;
			}
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}

		///<summary>The same columns, from the answer. It has the write-offs when the report shows them.</summary>
		private void AddBalances(ReportComplex report,ReportAnswerTable reportAnswerTable,string title,string headingName,int widthName,string headingWriteOff,int widthWriteOff) {
			if(reportAnswerTable==null) {
				throw ReportAnswer.MakeInvalid("the table Balances");
			}
			bool isPatNumShown=PrefC.GetBool(PrefName.ReportsShowPatNum);
			QueryObject query=report.AddQuery(reportAnswerTable,title);
			query.AddColumn(headingName,widthName,x => (isPatNumShown ? x.GetNum("PatNum")+" - " : "")+x.GetText("Patient"));
			query.AddColumn("0-30 Days",80,"Bal0To30",FieldValueType.Number);
			query.AddColumn("31-60 Days",80,"Bal31To60",FieldValueType.Number);
			query.AddColumn("61-90 Days",80,"Bal61To90",FieldValueType.Number);
			query.AddColumn("> 90 Days",80,"BalOver90",FieldValueType.Number);
			query.AddColumn("Total",80,"BalTotal",FieldValueType.Number);
			if(reportAnswerTable.HasColumn("InsWriteOffEst")) {
				query.AddColumn(headingWriteOff,widthWriteOff,"InsWriteOffEst",FieldValueType.Number);
			}
			query.AddColumn("-Ins Est",80,"InsPayEst",FieldValueType.Number);
			query.AddColumn("=Patient",80,"PatientPortion",FieldValueType.Number);
			if(checkHasDateLastPay.Checked) {
				query.AddColumn("",10,x => "");//add some space between the right alligned amounts and the left alligned date
				query.AddColumn("Last Pay Date",90,"DateLastPay",FieldValueType.Date);
			}
		}

	}
}