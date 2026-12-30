using System;
using System.Diagnostics;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.ReportingComplex;
using System.Data;
using CodeBase;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	public partial class FormRpDiscountPlan:FormODBase {

		public FormRpDiscountPlan() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void butOK_Click(object sender,EventArgs e) {
			ReportComplex report=new ReportComplex(true,false);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("DiscountPlan")) {
				reportAnswer=ReportRunL.Run("DiscountPlan",new ReportRunRequest {
					Text=textDescription.Text=="" ? null : textDescription.Text
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpDiscountPlan.GetTable(textDescription.Text,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			Font fontMain=new Font("Tahoma",8);
			Font fontTitle=new Font("Tahoma",15,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.ReportName=Lan.g(this,"Discount Plan List");
			report.AddTitle("Title",Lan.g(this,"Discount Plan List"),fontTitle);
			report.AddSubTitle("Practice Title",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Subscriptions");
				QueryObject query=reportAnswerTable==null ? report.AddQuery(table,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d")) : report.AddQuery(reportAnswerTable,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d"));
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Description",190,"Description",FieldValueType.String,fontMain);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"FeeSched",145,x => FeeScheds.GetFirstOrDefault(y => y.FeeSchedNum==x.GetNum("FeeSchedNum"))?.Description??"",fontMain);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"AdjType",145,x => Defs.GetName(DefCat.AdjTypes,x.GetNum("AdjType")),fontMain);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"DateEffective",75,"DateEffective",FieldValueType.Date,fontMain);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"DateTerm",75,"DateTerm",FieldValueType.Date,fontMain);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient",165,"Patient",FieldValueType.String,fontMain);
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("DiscountPlan",ex);
				return;
			}
			report.AddPageNum(fontMain);
			if(!report.SubmitQueries()) {
				return;
			}
			report.AddFooterText("Total","Total: "+report.TotalRows.ToString(),fontMain,10,ContentAlignment.MiddleRight);
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}

	}
}