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
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpAccountingProfitLoss:FormODBase {
		//private FormQuery FormQuery2;

		///<summary></summary>
		public FormRpAccountingProfitLoss() {
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,monthCalendarStart,monthCalendarEnd);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void FormRpAccountingProfitLoss_Load(object sender, System.EventArgs e) {
			if(DateTime.Today.Month>6){//default to this year
				monthCalendarStart.SetDateSelected(new DateTime(DateTime.Today.Year,1,1));
				monthCalendarEnd.SetDateSelected(new DateTime(DateTime.Today.Year,12,31));
			}
			else{//default to last year
				monthCalendarStart.SetDateSelected(new DateTime(DateTime.Today.Year-1,1,1));
				monthCalendarEnd.SetDateSelected(new DateTime(DateTime.Today.Year-1,12,31));
			}
		}

		///<summary>This report has never worked for Oracle.</summary>
		private void butOK_Click(object sender, System.EventArgs e) {
			//create the report
			ReportComplex report=new ReportComplex(true,false);
			Font font=new Font("Tahoma",9);
			Font fontBold=new Font("Tahoma",9,FontStyle.Bold);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable tableIncome=new DataTable();
			DataTable tableExpenses=new DataTable();
			if(ReportRuns.IsByApi("ProfitLoss")) {
				reportAnswer=ReportRunL.Run("ProfitLoss",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(monthCalendarStart.GetDateSelected()),
					DateTo=DateOnly.FromDateTime(monthCalendarEnd.GetDateSelected())
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				tableIncome=Accounts.GetAccountTotalByType(monthCalendarStart.GetDateSelected(),monthCalendarEnd.GetDateSelected(), AccountType.Income);
				tableExpenses=Accounts.GetAccountTotalByType(monthCalendarStart.GetDateSelected(),monthCalendarEnd.GetDateSelected(), AccountType.Expense);
			}
			report.ReportName="Profit & Loss Statement";
			report.AddTitle("Title",Lan.g(this,"Profit & Loss Statement"),fontTitle);
			report.AddSubTitle("PracName",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Date",monthCalendarStart.GetDateSelected().ToShortDateString()+" - "+monthCalendarEnd.GetDateSelected().ToShortDateString(),fontSubTitle);
			try {
				//setup query
				QueryObject query;
				ReportAnswerTable reportAnswerTable;
				reportAnswerTable=reportAnswer?.GetTable("Income");
				query=reportAnswer==null ? report.AddQuery(tableIncome,"Income","",SplitByKind.None,0,true) : report.AddQuery(reportAnswerTable,"Income",SplitByKind.None,0,true);
				// add columns to report
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Description",300,"Description",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Amount",150,"Amount",FieldValueType.Number,font);
				query.AddSummaryLabel("Amount","Total Income",SummaryOrientation.West,false,fontBold);
				reportAnswerTable=reportAnswer?.GetTable("Expenses");
				query=reportAnswer==null ? report.AddQuery(tableExpenses,"Expense","",SplitByKind.None,0,true) : report.AddQuery(reportAnswerTable,"Expense",SplitByKind.None,0,true);
				query.IsNegativeSummary=true;
				// add columns to report
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Description",300,"Description",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Amount",150,"Amount",FieldValueType.Number,font);
				query.AddSummaryLabel("Amount","Total Expense",SummaryOrientation.West,false,fontBold);
				if(reportAnswer==null) {
					query.AddGroupSummaryField("Net Income:","Amount","SumTotal",SummaryOperation.Sum,color:Color.Black,font:fontSubTitle,offSetX:0,offSetY:25);
				}
				else {
					query.AddGroupSummaryField("Net Income:","Amount",reportAnswer.GetTotal("NetIncome"),Color.Black,fontSubTitle,0,25);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("ProfitLoss",ex);
				return;
			}
			report.AddPageNum(font);
			// execute query
			if(!report.SubmitQueries()) {
				return;
			}
			// display report
			using FormReportComplex FormR=new FormReportComplex(report);
			//FormR.MyReport=report;
			FormR.ShowDialog();
			font.Dispose();
			fontBold.Dispose();
			fontTitle.Dispose();
			fontSubTitle.Dispose();
			DialogResult=DialogResult.OK;
		}

	}
}