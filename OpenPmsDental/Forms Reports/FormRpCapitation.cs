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
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormRpCapitation : FormODBase {

		///<summary></summary>
		public FormRpCapitation()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			ReportPeriodRows.AddBelowDates(this,textDateStart,textDateEnd);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.C("All", new System.Windows.Forms.Control[] {
				butOK,
			});
		}

		private void FormRpCapitation_Load(object sender, System.EventArgs e) {
			DateTime today = DateTime.Today;
			DateTime endOfMonth = new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));
			textDateStart.Text=new DateTime(today.Year,today.Month,1).ToShortDateString();
			textDateEnd.Text=endOfMonth.ToShortDateString();
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			ExecuteReport();
		}

		private void ExecuteReport(){
			DateTime dateStart;
			DateTime dateEnd;
			bool isMedOrClinic;
			if(!DateTime.TryParse(textDateStart.Text,out dateStart)) {
				MsgBox.Show(this,"Please input a valid date.");
				return;
			}
			if(!DateTime.TryParse(textDateEnd.Text,out dateEnd)) {
				MsgBox.Show(this,"Please input a valid date.");
				return;
			}
			if(String.IsNullOrWhiteSpace(textCarrier.Text)) {
				MsgBox.Show(this,"Carrier can not be blank. Please input a value for carrier.");
				return;
			}
			ReportComplex report=new ReportComplex(true,true);
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				isMedOrClinic=true;
			}
			else {
				isMedOrClinic=false;
			}
			Font font=new Font("Tahoma",9);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.AddTitle("Title",Lan.g(this,"Capitation Utilization"),fontTitle);
			report.AddSubTitle("PracTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Date",textDateStart.Text+" - "+textDateEnd.Text,fontSubTitle);
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("Capitation")) {
				reportAnswer=ReportRunL.Run("Capitation",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(dateStart),
					DateTo=DateOnly.FromDateTime(dateEnd),
					Text=textCarrier.Text
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpCapitation.GetCapitationTable(dateStart,dateEnd,textCarrier.Text,isMedOrClinic,Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Procedures");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,"","",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,"",SplitByKind.None,1,true);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Carrier",150,"Carrier",FieldValueType.String,font);
				query.GetColumnDetail("Carrier").SuppressIfDuplicate=true;
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Subscriber",120,"Subscriber",FieldValueType.String,font);
				query.GetColumnDetail("Subscriber").SuppressIfDuplicate=true;
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Subsc SSN",70,x => x.GetText("SubscriberSSN"),font);
				query.GetColumnDetail("Subsc SSN").SuppressIfDuplicate=true;
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient",120,"Patient",FieldValueType.String,font);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Pat DOB",80,"PatientBirthdate",FieldValueType.Date,font);
				if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Code",140,"ProcCode",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Proc Description",120,"Descript",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",80,"Date",FieldValueType.Date,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Standard Fee",60,"Fee",FieldValueType.Number,font);
					query.ExportTable.Columns[query.ExportTable.Columns.Count-1].ColumnName="UCR Fee";//25.4 renamed the shown header only. The export keeps its column name.
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Co-Pay",60,"CoPay",FieldValueType.Number,font);
				}
				else {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Code",50,"ProcCode",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Proc Description",120,"Descript",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Tth",30,"ToothNum",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Surf",40,"Surf",FieldValueType.String,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",80,"Date",FieldValueType.Date,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Standard Fee",70,"Fee",FieldValueType.Number,font);
					query.ExportTable.Columns[query.ExportTable.Columns.Count-1].ColumnName="UCR Fee";//25.4 renamed the shown header only. The export keeps its column name.
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Co-Pay",70,"CoPay",FieldValueType.Number,font);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("Capitation",ex);
				return;
			}
			if(!report.SubmitQueries()) {
				//DialogResult=DialogResult.Cancel;
				return;
			}
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}

	}
}