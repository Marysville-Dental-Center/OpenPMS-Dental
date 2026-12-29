using System;
using System.Drawing;
using System.Data;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.ReportingComplex;
using CodeBase;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpPrescriptions : FormODBase {

		///<summary></summary>
		public FormRpPrescriptions(){
			InitializeComponent();
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			ReportComplex report=new ReportComplex(true,false);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("Prescriptions")) {
				reportAnswer=ReportRunL.Run("Prescriptions",new ReportRunRequest {
					Text=textBoxInput.Text=="" ? null : textBoxInput.Text,
					Options=ReportRunL.ToOptions(("By",radioPatient.Checked ? "Patient" : "Drug"))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpPrescriptions.GetPrescriptionTable(radioPatient.Checked,textBoxInput.Text,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			Font font=new Font("Tahoma",9);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.ReportName=Lan.g(this,"Prescriptions");
			report.AddTitle("Title",Lan.g(this,"Prescriptions"),fontTitle);
			report.AddSubTitle("PracticeTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			if(radioPatient.Checked){
				report.AddSubTitle("By Patient","By Patient");
			}
			else{
				report.AddSubTitle("By Drug","By Drug");
			}
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable(radioPatient.Checked ? "ByPatient" : "ByDrug");
				QueryObject query=reportAnswerTable==null ? report.AddQuery(table,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d")) : report.AddQuery(reportAnswerTable,Lan.g(this,"Date")+": "+DateTime.Today.ToString("d"));
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient Name",120,"Patient",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",95,"Date",FieldValueType.Date);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Drug Name",100,"Drug",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Directions",300,"Sig",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Dispense",100,"Disp",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Prov Name",100,x => Providers.GetAbbr(x.GetNum("ProvNum")));
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("Prescriptions",ex);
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