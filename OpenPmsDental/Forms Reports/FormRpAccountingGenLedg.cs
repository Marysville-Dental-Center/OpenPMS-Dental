using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Linq;
using System.Collections.Generic;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.ReportingComplex;
using CodeBase;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpAccountingGenLedg:FormODBase {
		private decimal _runningSum;
		private long _accountNumRunningSum;

		///<summary></summary>
		public FormRpAccountingGenLedg() {
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,monthCalendarStart,monthCalendarEnd);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void FormRpAccountingGenLedg_Load(object sender, System.EventArgs e) {
			if(DateTime.Today.Month>6){//default to this year
				monthCalendarStart.SetDateSelected(new DateTime(DateTime.Today.Year,1,1));
				monthCalendarEnd.SetDateSelected(new DateTime(DateTime.Today.Year,12,31));
			}
			else{//default to last year
				monthCalendarStart.SetDateSelected(new DateTime(DateTime.Today.Year-1,1,1));
				monthCalendarEnd.SetDateSelected(new DateTime(DateTime.Today.Year-1,12,31));
			}
		}

		///<summary></summary>
		private decimal CalcRunningSum(long accountNum,string debitAmt,string creditAmt,AccountType accountType) {
			if(debitAmt==null || creditAmt==null) {
				return 0;//.ToString("N");
			}
			decimal debit;
			decimal credit;
			//Cannot read debitAmt and creditAmt as decimals because it makes the general ledger detail report fail.  Simply cast as decimals when doing mathematical operations.
			try {
				debit=PIn.Decimal(debitAmt);
				credit=PIn.Decimal(creditAmt);
			}
			catch {
				return 0;
			}
			if(accountNum!=_accountNumRunningSum) {//if new or changed group
				_runningSum=0;
			}
			_accountNumRunningSum=accountNum;
			if(accountType.In(AccountType.Asset,AccountType.Expense)) {
				_runningSum+=debit-credit;
			}
			else{
				_runningSum+=credit-debit;
			}
			return _runningSum;
		}

		///<summary>The entries from the database with each account's balance.</summary>
		private DataTable GetData() {
			//calculate RE historical bal
			decimal balanceRE=Accounts.GetRE_PreviousYears(monthCalendarEnd.GetDateSelected());
			Account accountRE=Accounts.GetFirstOrDefault(x=>x.IsRetainedEarnings);
			//guaranteed to always be exactly 1, so we don't check for null
			long accountNumRE=accountRE.AccountNum;
			DataTable data=Accounts.GetGeneralLedger(monthCalendarStart.GetDateSelected(),monthCalendarEnd.GetDateSelected());
			for(int i=0;i<data.Rows.Count;i++) {
				long accountNum=PIn.Long(data.Rows[i]["AccountNum"].ToString());
				AccountType accountType=PIn.Enum<AccountType>(data.Rows[i]["AcctType"].ToString());
				decimal balance=CalcRunningSum(accountNum,
					data.Rows[i]["DebitAmt"].ToString(),
					data.Rows[i]["CreditAmt"].ToString(),
					accountType);
				if(accountNum==accountNumRE) {
					balance+=balanceRE;
				}
				data.Rows[i]["Balance"]=balance.ToString("N");
			}
			return data;
		}

		///<summary>RD-8: the title of each account's group. Accounts of the same name get a number, as in Accounts.GetGeneralLedger: "Checking", "Checking (2)".</summary>
		private static Dictionary<long,string> GetAccountNames(ReportAnswerTable reportAnswerTable) {
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			Dictionary<string,int> dictCounts=new Dictionary<string,int>();
			foreach(ReportAnswerRow row in reportAnswerTable.Rows.Where(x => !dictNames.ContainsKey(x.GetNum("AccountNum")))) {
				string description=row.GetText("Description");
				int count=dictCounts.GetValueOrDefault(description)+1;
				dictCounts[description]=count;
				dictNames[row.GetNum("AccountNum")]=count==1 ? description : description+" ("+count+")";
			}
			return dictNames;
		}

		///<summary>RD-8: an amount as the query's table has it: 1234.5, and nothing for an account without an entry.</summary>
		private static string GetAmountText(ReportAnswerRow row,string keyColumn) {
			return row.IsNull(keyColumn) ? "" : ((double)row.GetMoney(keyColumn)).ToStringNetFx();
		}

		///<summary></summary>
		private void butOK_Click(object sender, System.EventArgs e) {
			//create the report
			ReportComplex report=new ReportComplex(true,false);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable data=new DataTable();
			if(ReportRuns.IsByApi("GeneralLedger")) {
				reportAnswer=ReportRunL.Run("GeneralLedger",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(monthCalendarStart.GetDateSelected()),
					DateTo=DateOnly.FromDateTime(monthCalendarEnd.GetDateSelected())
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				data=GetData();
			}
			Font font=new Font("Tahoma",7);
			Font fontTitle=new Font("Tahoma",9);
			Font fontSubTitle=new Font("Tahoma",8);
			report.ReportName="General Ledger";
			report.AddTitle("Title","Detail of General Ledger",fontTitle);
			report.AddSubTitle("PracName",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Date",monthCalendarStart.GetDateSelected().ToShortDateString()+" - "
				+monthCalendarEnd.GetDateSelected().ToShortDateString(),fontSubTitle);
			report.Sections[AreaSectionType.ReportHeader].Height-=20;
			try {
				//setup query
				QueryObject query;
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Entries");
				query=reportAnswer==null ? report.AddQuery(data,"Accounts","Description",SplitByKind.Value,1,true)
					: report.AddQuery(reportAnswerTable,"Accounts",SplitByKind.Definition,1,true,GetAccountNames(reportAnswerTable));
				query.GetGroupTitle().Font=new Font("Tahoma",8);
				// add columns to report
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",75,"Date",FieldValueType.Date,font);
				//query.GetColumnDetail("Date").SuppressIfDuplicate = true;
				query.GetColumnDetail("Date").StringFormat="d";
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Memo",175,"Memo",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Splits",175,"Splits",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Check",45,"CheckNumber",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Debit",70,x => GetAmountText(x,"Debit"),font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Credit",70,x => GetAmountText(x,"Credit"),font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Balance",70,x => x.GetMoney("Balance").ToString("N"),font);
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("GeneralLedger",ex);
				return;
			}
			report.AddPageNum(font);
			report.AddGridLines();
			// execute query
			if(!report.SubmitQueries()) {
				return;
			}
			// display report
			using FormReportComplex FormR=new FormReportComplex(report);
			//FormR.MyReport=report;
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;		
		}

	}
}