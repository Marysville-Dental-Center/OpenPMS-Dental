using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Data;
using CodeBase;
using System.Collections.Generic;
using OpenPmsDental.UI;

//using System.IO;
//using System.Text;
//using System.Xml.Serialization;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormRpPPOwriteoffs : FormODBase {

		///<summary></summary>
		public FormRpPPOwriteoffs()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,date1,date2);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.C("All", new System.Windows.Forms.Control[] {
				butOK,
			});
		}

		private void FormRpPPOwriteoffs_Load(object sender, System.EventArgs e) {
			date1.SelectionStart=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddMonths(-1);
			date2.SelectionStart=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddDays(-1);
			switch(PrefC.GetInt(PrefName.ReportsPPOwriteoffDefaultToProcDate)) {
				case 0:	radioWriteoffInsPayDate.Checked=true; break;
				case 1:	radioWriteoffProcDate.Checked=true; break;
				case 2:	radioWriteoffClaimDate.Checked=true; break;
				default: radioWriteoffClaimDate.Checked=true; break;
			}
		}

		private void butOK_Click(object sender,System.EventArgs e) {
			if(date2.SelectionStart<date1.SelectionStart) {
				MsgBox.Show(this,"End date cannot be before start date.");
				return;
			}
			if(radioIndividual.Checked){
				ExecuteIndividual();
			}
			else{
				ExecuteGroup();
			}
		}

		private void ExecuteIndividual(){
			Font font=new Font("Tahoma",9);
			Font fontBold=new Font("Tahoma",9,FontStyle.Bold);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			ReportComplex report=new ReportComplex(true,false);
			report.AddTitle("Title",Lan.g(this,"PPO Write-offs"),fontTitle);
			report.AddSubTitle("PracTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Date SubTitle",date1.SelectionStart.ToShortDateString()+" - "+date2.SelectionStart.ToShortDateString(),fontSubTitle);
			report.AddSubTitle("Claims",Lan.g(this,"Individual Claims"),fontSubTitle);
			if(textCarrier.Text!="") {
				report.AddSubTitle("Carrier",Lan.g(this,"Carrier like: ")+textCarrier.Text,fontSubTitle);
			}
			PPOWriteoffDateCalc writeoffType=GetWriteoffType();
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("PPOWriteoffs")) {
				reportAnswer=ReportRunL.Run("PPOWriteoffs",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(date1.SelectionStart),
					DateTo=DateOnly.FromDateTime(date2.SelectionStart),
					Text=textCarrier.Text=="" ? null : textCarrier.Text,
					Options=ReportRunL.ToOptions(("ByCarrier",!radioIndividual.Checked),("WriteOffsBy",writeoffType.ToString()))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpPPOwriteoff.GetWriteoffTable(date1.SelectionStart,date2.SelectionStart,radioIndividual.Checked,textCarrier.Text,writeoffType
					,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Claims");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,"","",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,"",SplitByKind.None,1,true);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",80,"Date",FieldValueType.Date,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient",120,"Patient",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Carrier",150,"Carrier",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Provider",60,x => ReportAnswerL.JoinProviderAbbrs(x,"ProvNums"),font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Stand Fee",80,"Fee",FieldValueType.Number,font);
				if(writeoffType==PPOWriteoffDateCalc.ClaimPayDate) {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off Estimate",80,"WriteOffEstimate",FieldValueType.Number,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off Adjustment",80,"WriteOffAdjustment",FieldValueType.Number,font);
				}
				else {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off",80,"WriteOff",FieldValueType.Number,font);
				}
				ReportAnswerL.AddColumn(query,reportAnswerTable,"PPO Fee",80,"PPOFee",FieldValueType.Number,font);
				query.AddSummaryLabel("Stand Fee","Totals:",SummaryOrientation.West,false,fontBold);
				if(writeoffType==PPOWriteoffDateCalc.ClaimPayDate) {
					ReportAnswerL.AddSum(query,reportAnswerTable,"PPO Fee (Stand Fee + Write-off Estimate + Write-off Adjustment)","Stand Fee","PPO Fee","PPOFee",1,new Font("Tahoma",9,FontStyle.Bold),0,50);
				}
				else {
					ReportAnswerL.AddSum(query,reportAnswerTable,"PPO Fee (Stand Fee + Write-off)","Stand Fee","PPO Fee","PPOFee",1,new Font("Tahoma",9,FontStyle.Bold),0,50);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("PPOWriteoffs",ex);
				return;
			}
			if(!report.SubmitQueries()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}

		private void ExecuteGroup() {
			Font font=new Font("Tahoma",9);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			ReportComplex report=new ReportComplex(true,false);
			report.AddTitle("Title",Lan.g(this,"PPO Write-offs"),fontTitle);
			report.AddSubTitle("PracTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Date SubTitle",date1.SelectionStart.ToShortDateString()+" - "+date2.SelectionStart.ToShortDateString(),fontSubTitle);
			report.AddSubTitle("Claims",Lan.g(this,"Group by Carrier"),fontSubTitle);
			if(textCarrier.Text!="") {
				report.AddSubTitle("Carrier",Lan.g(this,"Carrier like: ")+textCarrier.Text,fontSubTitle);
			}
			PPOWriteoffDateCalc writeoffType=GetWriteoffType();
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("PPOWriteoffs")) {
				reportAnswer=ReportRunL.Run("PPOWriteoffs",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(date1.SelectionStart),
					DateTo=DateOnly.FromDateTime(date2.SelectionStart),
					Text=textCarrier.Text=="" ? null : textCarrier.Text,
					Options=ReportRunL.ToOptions(("ByCarrier",!radioIndividual.Checked),("WriteOffsBy",writeoffType.ToString()))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpPPOwriteoff.GetWriteoffTable(date1.SelectionStart,date2.SelectionStart,radioIndividual.Checked,textCarrier.Text,writeoffType
					,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			try {
				string title=Lan.g(this,"Date")+": "+DateTime.Today.ToString("d");
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Carriers");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,title,"",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,title,SplitByKind.None,1,true);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Carrier",180,"Carrier",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Stand Fee",80,"Fee",FieldValueType.Number,font);
				if(writeoffType==PPOWriteoffDateCalc.ClaimPayDate) {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off Estimate",80,"WriteOffEstimate",FieldValueType.Number,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off Adjustment",80,"WriteOffAdjustment",FieldValueType.Number,font);
				}
				else {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off",80,"WriteOff",FieldValueType.Number,font);
				}
				ReportAnswerL.AddColumn(query,reportAnswerTable,"PPO Fee",80,"PPOFee",FieldValueType.Number,font);

				if(writeoffType==PPOWriteoffDateCalc.ClaimPayDate) {
					ReportAnswerL.AddSum(query,reportAnswerTable,"PPO Fee (Stand Fee + Write-off Estimate + Write-off Adjustment)","PPO Fee","PPO Fee","PPOFee",1,new Font("Tahoma",9,FontStyle.Bold),0,50);
				}
				else {
					ReportAnswerL.AddSum(query,reportAnswerTable,"PPO Fee (Stand Fee + Write-off)","PPO Fee","PPO Fee","PPOFee",1,new Font("Tahoma",9,FontStyle.Bold),0,50);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("PPOWriteoffs",ex);
				return;
			}
			report.AddPageNum(font);
			if(!report.SubmitQueries()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}

		private PPOWriteoffDateCalc GetWriteoffType() {
			if(radioWriteoffInsPayDate.Checked) {
				return PPOWriteoffDateCalc.InsPayDate;
			}
			else if(radioWriteoffProcDate.Checked){
				return PPOWriteoffDateCalc.ProcDate;
			}
			else {//radioWriteoffClaim.Checked is checked
				return PPOWriteoffDateCalc.ClaimPayDate;
			}
		}

	}
}