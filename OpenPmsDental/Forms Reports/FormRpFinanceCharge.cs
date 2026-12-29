using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using CodeBase;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormRpFinanceCharge : FormODBase {
		private List<Provider> _listProviders=new List<Provider>();
		private List<Def> _listBillingTypeDefs=new List<Def>();

		///<summary></summary>
		public FormRpFinanceCharge(){
			InitializeComponent();
			ReportPeriodRows.AddBelowDates(this,textDateFrom,textDateTo);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRpFinanceCharge_Load(object sender, System.EventArgs e) {
			textDateFrom.Text=PrefC.GetDate(PrefName.FinanceChargeLastRun).ToShortDateString();
			textDateTo.Text=PrefC.GetDate(PrefName.FinanceChargeLastRun).ToShortDateString();
			_listProviders=Providers.GetListReports();
			_listBillingTypeDefs=Defs.GetDefsForCategory(DefCat.BillingTypes,true);
			listBillingType.Items.AddList(_listBillingTypeDefs,x => x.ItemName);
			if(listBillingType.Items.Count>0) {
				listBillingType.SelectedIndex=0;
			}
			listProv.Items.AddList(_listProviders,x => x.GetLongDesc(),x => x.Abbr);
			if(listProv.Items.Count>0) {
				listProv.SelectedIndex=0; 
			}
			checkAllProv.Checked=true;
			checkAllBilling.Checked=true;
			listProv.Visible=false;
			listBillingType.Visible=false;
		}

		private void checkAllProv_Click(object sender,EventArgs e) {
			listProv.Visible=!checkAllProv.Checked;
		}

		private void checkAllBilling_Click(object sender,EventArgs e) {
			listBillingType.Visible=!checkAllBilling.Checked;
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			DateTime dateFrom=PIn.Date(textDateFrom.Text);
			DateTime dateTo=PIn.Date(textDateTo.Text);
			if(dateTo<dateFrom) {
				MsgBox.Show(this,"To date cannot be before From date.");
				return;
			}
			ReportComplex report=new ReportComplex(true,false);
			List<long> listProvNums = new List<long>();
			if(!checkAllProv.Checked) {
				listProvNums.AddRange(listProv.SelectedIndices.Select(x => _listProviders[x].ProvNum).ToList());
			}
			List<long> listBillingDefNums= new List<long>();
			if(!checkAllBilling.Checked) {
				listBillingDefNums.AddRange(listBillingType.SelectedIndices.Select(x => _listBillingTypeDefs[x].DefNum).ToList());
			}
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("FinanceCharge")) {
				reportAnswer=ReportRunL.Run("FinanceCharge",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(dateFrom),
					DateTo=DateOnly.FromDateTime(dateTo),
					ProvNums=listProvNums.Count==0 ? null : listProvNums,
					Options=ReportRunL.ToOptions(("BillingTypes",listBillingDefNums.Count==0 ? null : listBillingDefNums))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpFinanceCharge.GetFinanceChargeTable(dateFrom,dateTo,PrefC.GetLong(PrefName.FinanceChargeAdjustmentType),listProvNums,listBillingDefNums
					,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			Font font=new Font("Tahoma",9);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.ReportName=Lan.g(this,"Finance Charge Report");
			report.AddTitle("Title",Lan.g(this,"Finance Charge Report"),fontTitle);
			report.AddSubTitle("PracticeTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Date SubTitle",dateFrom.ToString("d")+" - "+dateTo.ToString("d"),fontSubTitle);
			string subtitleProvs="";
			if(listProvNums.Count>0) {
				subtitleProvs+=listProv.GetStringSelectedItems(true);
			}
			else {
				subtitleProvs=Lan.g(this,"All Providers");
			}
			report.AddSubTitle("Provider Subtitle",subtitleProvs);
			string subtBillingTypes="";
			if(listBillingDefNums.Count>0) {
				subtBillingTypes+=listBillingType.GetStringSelectedItems();
			}
			else {
				subtBillingTypes=Lan.g(this,"All Billing Types");
			}
			report.AddSubTitle("Billing Subtitle",subtBillingTypes);
			try {
				string title=Lan.g(this,"Date")+": "+DateTime.Today.ToString("d");
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("FinanceCharges");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,title) : report.AddQuery(reportAnswerTable,title);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"PatNum",75,x => x.GetNum("PatNum").ToString());
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient Name",180,"Patient",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Preferred Name",130,"Preferred",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Amount",100,"Amount",FieldValueType.Number);
				query.GetColumnDetail("Amount").ContentAlignment=ContentAlignment.MiddleRight;
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("FinanceCharge",ex);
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