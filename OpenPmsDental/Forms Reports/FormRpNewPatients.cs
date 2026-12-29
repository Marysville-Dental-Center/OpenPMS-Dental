using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.ReportingComplex;
using CodeBase;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpNewPatients:FormODBase {
		private List<Provider> _listProviders;

		///<summary></summary>
		public FormRpNewPatients() {
			InitializeComponent();
			ReportPeriodRows.ReplaceMonthButtons(butLeft,butThis,butRight,textDateFrom,textDateTo);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormNewPatients_Load(object sender, System.EventArgs e) {
			_listProviders=Providers.GetListReports();
			textToday.Text=DateTime.Today.ToShortDateString();
			//always defaults to the current month
			textDateFrom.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).ToShortDateString();
			textDateTo.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month
				,DateTime.DaysInMonth(DateTime.Today.Year,DateTime.Today.Month)).ToShortDateString();
			listProv.Items.Add(Lan.g(this,"all"));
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

		private void butLeft_Click(object sender,EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			DateTime dateFrom=PIn.Date(textDateFrom.Text);
			if(dateFrom.Year < 1880) {
				MsgBox.Show(this,"Please fix the From date first.");
				return;
			}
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
			if(!textDateFrom.IsValid()|| !textDateTo.IsValid()) {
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

		private void butOK_Click(object sender, System.EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			if(listProv.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one provider must be selected.");
				return;
			}
			if(listProv.SelectedIndices[0]==0 && listProv.SelectedIndices.Count>1){
				MsgBox.Show(this,"You cannot select 'all' providers as well as specific providers.");
				return;
			}
			DateTime dateFrom=PIn.Date(textDateFrom.Text);
			DateTime dateTo=PIn.Date(textDateTo.Text);
			if(dateTo<dateFrom) {
				MsgBox.Show(this,"To date cannot be before From date.");
				return;
			}
			ReportComplex report;
			if(checkAddress.Checked) {
				report=new ReportComplex(true,true);
			}
			else {
				report=new ReportComplex(true,false);
			}
			List<long> listProvNums=new List<long>();
			List<Provider> listProvs=Providers.GetListReports();
			string subtitleProvs="";
			if(listProv.SelectedIndices[0]==0) {//'All' is selected
				for(int i=0;i<listProvs.Count;i++) {
					listProvNums.Add(listProvs[i].ProvNum);
					subtitleProvs=Lan.g(this,"All Providers");
				}
			}
			else {
				for(int i=0;i<listProv.SelectedIndices.Count;i++) {
					listProvNums.Add(listProvs[listProv.SelectedIndices[i]-1].ProvNum);//Minus 1 from the selected index to account for 'All' option
					if(i>0) {
						subtitleProvs+=", ";
					}
					subtitleProvs+=listProvs[listProv.SelectedIndices[i]-1].Abbr;//Minus 1 from the selected index to account for 'All' option
				}
			}
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("NewPatients")) {
				reportAnswer=ReportRunL.Run("NewPatients",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(dateFrom),
					DateTo=DateOnly.FromDateTime(dateTo),
					ProvNums=listProv.SelectedIndices[0]==0 ? null : listProvNums,
					Options=ReportRunL.ToOptions(("OnlyWithProduction",checkProd.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpNewPatients.GetNewPatients(dateFrom,dateTo,listProvNums,checkAddress.Checked,checkProd.Checked,listProv.SelectedIndices[0]==0
					,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			Font font=new Font("Tahoma",9);
			Font fontBold=new Font("Tahoma",9,FontStyle.Bold);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.ReportName=Lan.g(this,"New Patients");
			report.AddTitle("Title",Lan.g(this,"New Patients"),fontTitle);
			report.AddSubTitle("Practice Title",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Providers",subtitleProvs,fontSubTitle);
			report.AddSubTitle("Dates of Report",dateFrom.ToString("d")+" - "+dateTo.ToString("d"),fontSubTitle);
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Patients");
				int count=0;
				QueryObject query=reportAnswerTable==null ? report.AddQuery(table,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d")) : report.AddQuery(reportAnswerTable,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d"));
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"#"),40,x => (++count).ToString(),font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Date"),90,"Date",FieldValueType.Date,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Last Name"),120,"LName",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"First Name"),120,"FName",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Referral"),140,"Referral",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Production Fee"),90,"Production",FieldValueType.Number,font);
				if(checkAddress.Checked){
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Pref'd"),90,"Preferred",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Address"),100,"Address",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Add2"),80,"Address2",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"City"),100,"City",FieldValueType.String,font); 
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"ST"),30,"State",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Zip"),55,"Zip",FieldValueType.String,font);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("NewPatients",ex);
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