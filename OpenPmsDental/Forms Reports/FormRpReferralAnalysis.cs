using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Collections.Generic;
using OpenPmsDental.ReportingComplex;
using CodeBase;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpReferralAnalysis:FormODBase {
		private List<Provider> _listProviders;

		///<summary></summary>
		public FormRpReferralAnalysis() {
			InitializeComponent();
			ReportPeriodRows.ReplaceMonthButtons(butLeft,butThis,butRight,textDateFrom,textDateTo);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormReferralAnalysis_Load(object sender, System.EventArgs e) {
			checkLandscape.Visible=false;
			_listProviders=Providers.GetListReports();
			textToday.Text=DateTime.Today.ToShortDateString();
			//always defaults to the current month
			textDateFrom.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).ToShortDateString();
			textDateTo.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month
				,DateTime.DaysInMonth(DateTime.Today.Year,DateTime.Today.Month)).ToShortDateString();
			listProv.Items.Add(Lan.g(this,"All"));
			for(int i=0;i<_listProviders.Count;i++){
				listProv.Items.Add(_listProviders[i].GetLongDesc());
			}
			listProv.SetSelected(0);
		}

		private void butThis_Click(object sender,EventArgs e) {
			textDateFrom.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).ToShortDateString();
			textDateTo.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month
				,DateTime.DaysInMonth(DateTime.Today.Year,DateTime.Today.Month)).ToShortDateString();
		}

		private void checkAddress_CheckedChanged(object sender,EventArgs e) {
			if(checkAddress.Checked) {
				checkLandscape.Visible=true;
			}
			else {
				checkLandscape.Visible=false;
			}
		}

		private void butLeft_Click(object sender,EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			DateTime dateFrom=PIn.Date(textDateFrom.Text);
			DateTime dateTo=PIn.Date(textDateTo.Text);
			bool toLastDay=false;
			if(CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(dateTo.Year,dateTo.Month)==dateTo.Day){
				toLastDay=true;
			}
			textDateFrom.Text=dateFrom.AddMonths(-1).ToShortDateString();
			textDateTo.Text=dateTo.AddMonths(-1).ToShortDateString();
			dateTo=PIn.Date(textDateTo.Text);
			if(toLastDay){
				textDateTo.Text=new DateTime(dateTo.Year,dateTo.Month,
					CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(dateTo.Year,dateTo.Month))
					.ToShortDateString();
			}
		}

		private void butRight_Click(object sender,EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			DateTime dateFrom=PIn.Date(textDateFrom.Text);
			DateTime dateTo=PIn.Date(textDateTo.Text);
			bool toLastDay=false;
			if(CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(dateTo.Year,dateTo.Month)==dateTo.Day){
				toLastDay=true;
			}
			textDateFrom.Text=dateFrom.AddMonths(1).ToShortDateString();
			textDateTo.Text=dateTo.AddMonths(1).ToShortDateString();
			dateTo=PIn.Date(textDateTo.Text);
			if(toLastDay){
				textDateTo.Text=new DateTime(dateTo.Year,dateTo.Month,
					CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(dateTo.Year,dateTo.Month))
					.ToShortDateString();
			}
		}

		///<summary>The providers of the report: every one of the list with "All". Leaves the selection as it is.</summary>
		private List<Provider> GetProvidersSelected() {
			if(listProv.SelectedIndices.Contains(0)) {
				return new List<Provider>(_listProviders);
			}
			List<Provider> listProviders=new List<Provider>();
			for(int i=0;i<listProv.SelectedIndices.Count;i++) {
				listProviders.Add(_listProviders[listProv.SelectedIndices[i]-1]);//Minus 1 due to the 'All' option.
			}
			return listProviders;
		}

		///<summary>The line of the heading that says whose referrals these are.</summary>
		public string GetProviderSubTitle() {
			if(listProv.SelectedIndices.Contains(0)) {
				return Lan.g(this,"All Providers");
			}
			List<Provider> listProviders=GetProvidersSelected();
			if(listProviders.Count==1) {
				return Lan.g(this,"Prov:")+" "+listProviders[0].GetLongDesc();
			}
			return string.Join(", ",listProviders.ConvertAll(x => x.Abbr));
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			if(listProv.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one provider must be selected.");
				return;
			}
			if(listProv.SelectedIndices[0]==0 && listProv.SelectedIndices.Count>1) {
				MsgBox.Show(this,"You cannot select 'All' providers as well as specific providers.");
				return;
			}
			DateTime dateFrom=PIn.Date(textDateFrom.Text);
			DateTime dateTo=PIn.Date(textDateTo.Text);
			if(dateTo<dateFrom) {
				MsgBox.Show(this,"To date cannot be before From date.");
				return;
			}
			List<long> listProvNums=new List<long>();
			//"All" is no limit: also a provider who is not in the list, and no provider
			List<Provider> listProvidersSelected=listProv.SelectedIndices.Contains(0) ? new List<Provider>() : GetProvidersSelected();
			for(int i=0;i<listProvidersSelected.Count;i++) {
				listProvNums.Add(listProvidersSelected[i].ProvNum);
			}
			ReportComplex report;
			if(checkLandscape.Checked) {
				report=new ReportComplex(true,true);
			}
			else {
				report=new ReportComplex(true,false);
			}
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("ReferralAnalysis")) {
				reportAnswer=ReportRunL.Run("ReferralAnalysis",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(dateFrom),
					DateTo=DateOnly.FromDateTime(dateTo),
					ProvNums=listProvNums.Count==0 ? null : listProvNums,
					Options=ReportRunL.ToOptions(("OnlyNewPatients",checkNewPat.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpReferralAnalysis.GetReferralTable(dateFrom,dateTo,listProvNums,checkAddress.Checked,checkNewPat.Checked,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			Font font=new Font("Tahoma",9);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.ReportName=Lan.g(this,"Referral Analysis");
			report.AddTitle("Title",Lan.g(this,"Referral Analysis"),fontTitle);
			report.AddSubTitle("PracticeTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Date SubTitle",dateFrom.ToString("d")+" - "+dateTo.ToString("d"),fontSubTitle);
			report.AddSubTitle("Provider SubTitle",GetProviderSubTitle());
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Referrals");
				QueryObject query=reportAnswerTable==null ? report.AddQuery(table,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d")) : report.AddQuery(reportAnswerTable,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d"));
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Last Name",100,"LName",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"First Name",100,"FName",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Count",40,"PatientCount",FieldValueType.Integer);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Production",75,"Production",FieldValueType.Number);
				query.GetColumnDetail("Production").ContentAlignment=ContentAlignment.MiddleRight;
				if(checkAddress.Checked){
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Title",40,"Title",FieldValueType.String);
					if(checkLandscape.Checked) {
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Address",160,"Address",FieldValueType.String);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Add2",140,"Address2",FieldValueType.String);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"City",90,"City",FieldValueType.String);
					}
					else {
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Address",140,"Address",FieldValueType.String);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Add2",80,"Address2",FieldValueType.String);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"City",70,"City",FieldValueType.String);
					}
					ReportAnswerL.AddColumn(query,reportAnswerTable,"State",40,"State",FieldValueType.String);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Zip",70,"Zip",FieldValueType.String);
					if(checkLandscape.Checked) {
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Specialty",90,x => Defs.GetName(DefCat.ProviderSpecialties,x.GetNum("Specialty")));
					}
					else {
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Specialty",60,x => Defs.GetName(DefCat.ProviderSpecialties,x.GetNum("Specialty")));
					}
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("ReferralAnalysis",ex);
				return;
			}
			report.AddPageNum(font);
			if(!report.SubmitQueries()) {
				return;
			}
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}

	}
}