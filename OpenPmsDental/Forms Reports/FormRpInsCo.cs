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

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpInsCo : FormODBase {
		private FormQuery FormQuery2;
		private string carrier;

		///<summary></summary>
		public FormRpInsCo(){
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			carrier= PIn.String(textBoxCarrier.Text);
			ReportComplex report=new ReportComplex(true,false);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("InsurancePlans")) {
				reportAnswer=ReportRunL.Run("InsurancePlans",new ReportRunRequest {
					Text=carrier=="" ? null : carrier
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpInsCo.GetInsCoTable(carrier,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			Font fontMain=new Font("Tahoma",8);
			Font fontTitle=new Font("Tahoma",15,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.ReportName=Lan.g(this,"Insurance Plan List");
			report.AddTitle("Title",Lan.g(this,"Insurance Plan List"),fontTitle);
			report.AddSubTitle("PracticeTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Subscribers");
				QueryObject query=reportAnswerTable==null ? report.AddQuery(table,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d")) : report.AddQuery(reportAnswerTable,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d"));
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Carrier Name",230,"Carrier",FieldValueType.String,fontMain);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Subscriber Name",175,"Patient",FieldValueType.String,fontMain);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Carrier Phone#",175,"CarrierPhone",FieldValueType.String,fontMain);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Group Name",165,"GroupName",FieldValueType.String,fontMain);
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("InsurancePlans",ex);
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