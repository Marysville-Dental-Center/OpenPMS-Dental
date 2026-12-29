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
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpAccountingBalanceSheet:FormODBase {
		//private FormQuery FormQuery2;

		///<summary></summary>
		public FormRpAccountingBalanceSheet() {
			InitializeComponent();
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void FormRpAccountingBalanceSheet_Load(object sender, System.EventArgs e) {
			if(DateTime.Today.Month>6){//default to this year
				monthCalendar.SetDateSelected(new DateTime(DateTime.Today.Year,12,31));
			}
			else{//default to last year
				monthCalendar.SetDateSelected(new DateTime(DateTime.Today.Year-1,12,31));
			}
		}

		///<summary>This report has never worked for Oracle.</summary>
		private void butOK_Click(object sender, System.EventArgs e) {
			//create the report
			ReportComplex reportComplex=new ReportComplex(true,false);
			Font font=new Font("Tahoma",9);
			Font fontBold=new Font("Tahoma",9,FontStyle.Bold);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable tableAssets=new DataTable();
			DataTable tableLiabilities=new DataTable();
			DataTable tableEquity=new DataTable();
			if(ReportRuns.IsByApi("BalanceSheet")) {
				reportAnswer=ReportRunL.Run("BalanceSheet",new ReportRunRequest {
					AsOf=DateOnly.FromDateTime(monthCalendar.GetDateSelected())
				});
				if(reportAnswer==null) {
					return;
				}
				reportComplex.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				tableAssets=Accounts.GetAccountTotalByType(monthCalendar.GetDateSelected(),AccountType.Asset);
				tableLiabilities=Accounts.GetAccountTotalByType(monthCalendar.GetDateSelected(),AccountType.Liability);
				tableEquity=Accounts.GetAccountTotalByType(monthCalendar.GetDateSelected(),AccountType.Equity);
				//Add two new rows to the equity data table to show Retained Earnings (Auto) and NetIncomeThisYear
				//tableEquity.LoadDataRow(new object[] { "Retained Earnings (Auto)",Accounts.GetRetainedEarningsAuto(monthCalendar.GetDateSelected()) }, LoadOption.OverwriteChanges);
				tableEquity.LoadDataRow(new object[] { "NetIncomeThisYear",Accounts.NetIncomeThisYear(monthCalendar.GetDateSelected()) }, LoadOption.OverwriteChanges);
			}
			reportComplex.ReportName="Balance Sheet";
			reportComplex.AddTitle("Title",Lan.g(this,"Balance Sheet"),fontTitle);
			reportComplex.AddSubTitle("PracName",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			reportComplex.AddSubTitle("Date",monthCalendar.GetDateSelected().ToShortDateString(),fontSubTitle);
			try {
				//setup query
				QueryObject queryObject;
				queryObject=reportAnswer==null ? reportComplex.AddQuery(tableAssets,"Assets","",SplitByKind.None,1,true)
					: reportComplex.AddQuery(reportAnswer.GetTable("Assets"),"Assets",SplitByKind.None,1,true);
				// add columns to report
				AddColumns(queryObject,reportAnswer?.GetTable("Assets"),font);
				queryObject.AddSummaryLabel("Amount","Total Assets",SummaryOrientation.West,false,fontBold);
				queryObject=reportAnswer==null ? reportComplex.AddQuery(tableLiabilities,"Liabilities","",SplitByKind.None,0,true)
					: reportComplex.AddQuery(reportAnswer.GetTable("Liabilities"),"Liabilities",SplitByKind.None,0,true);
				queryObject.AddLine("LiabilitiesLine",AreaSectionType.GroupHeader,LineOrientation.Horizontal,LinePosition.North,Color.Black,2,90,0,-30);
				// add columns to report
				AddColumns(queryObject,reportAnswer?.GetTable("Liabilities"),font);
				queryObject.AddSummaryLabel("Amount","Total Liabilities",SummaryOrientation.West,false,fontBold);
				queryObject=reportAnswer==null ? reportComplex.AddQuery(tableEquity,"Equity","",SplitByKind.None,0,true)
					: reportComplex.AddQuery(reportAnswer.GetTable("Equity"),"Equity",SplitByKind.None,0,true);
				// add columns to report
				AddColumns(queryObject,reportAnswer?.GetTable("Equity"),font);
				queryObject.AddSummaryLabel("Amount","Total Equity",SummaryOrientation.West,false,fontBold);
				if(reportAnswer==null) {
					queryObject.AddGroupSummaryField("Total (Equity+Liabilities):","Amount","SumTotal",SummaryOperation.Sum,color:Color.Black,
						font:fontSubTitle,offSetX:0,offSetY:25,formatString:"c0");
				}
				else {
					queryObject.AddGroupSummaryField("Total (Equity+Liabilities):","Amount",reportAnswer.GetTotal("LiabilitiesAndEquity"),Color.Black,fontSubTitle,0,25,"c0");
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("BalanceSheet",ex);
				return;
			}
			reportComplex.AddPageNum(font);
			// execute query
			if(!reportComplex.SubmitQueries()) {
				return;
			}
			// display report
			using FormReportComplex formReportComplex=new FormReportComplex(reportComplex);
			//FormR.MyReport=report;
			formReportComplex.ShowDialog();
			font.Dispose();
			fontBold.Dispose();
			fontTitle.Dispose();
			fontSubTitle.Dispose();
			DialogResult=DialogResult.OK;
		}

		///<summary>reportAnswerTable: null when the query's table is from the database.</summary>
		private static void AddColumns(QueryObject queryObject,ReportAnswerTable reportAnswerTable,Font font) {
			if(reportAnswerTable==null) {
				queryObject.AddColumn("Description",300,FieldValueType.String,font);
				queryObject.AddColumn("Amount",150,FieldValueType.Number,font,"n0");
				return;
			}
			queryObject.AddColumn("Description",300,x => reportAnswerTable.HasColumn("IsNetIncome") && x.GetYesNo("IsNetIncome") ? "NetIncomeThisYear" : x.GetText("Description"),font);
			queryObject.AddColumn("Amount",150,"Amount",FieldValueType.Number,font,"n0");
		}
	}
}
