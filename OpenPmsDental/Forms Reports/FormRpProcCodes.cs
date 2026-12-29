using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Collections.Generic;
using OpenPmsDental.ReportingComplex;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpProcCodes : FormODBase {

		///<summary></summary>
		public FormRpProcCodes(){
			InitializeComponent();
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void FormRpProcCodes_Load(object sender, System.EventArgs e) {
			listBoxFeeSched.Items.AddList(FeeScheds.GetDeepCopy(true),x => x.Description);
			listBoxFeeSched.SelectedIndex=0;	
			listBoxClinics.Items.Add(Lan.g(this,"Default"));
			if(PrefC.HasClinicsEnabled) {
				listBoxClinics.Items.AddList(Clinics.GetForUserod(Security.CurUser),x =>x.Abbr);
			}
			listBoxClinics.SelectedIndex=0;
			listBoxProviders.Items.Add(Lan.g(this,"Default"));
			listBoxProviders.Items.AddList(Providers.GetListReports(),x => x.Abbr);
			listBoxProviders.SelectedIndex=0;
		}

		private void butOK_Click(object sender,System.EventArgs e) {
			if(listBoxFeeSched.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a fee schedule.");
				return;
			}
			if(PrefC.HasClinicsEnabled && listBoxClinics.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select a clinic.");
				return;
			}
			if(listBoxProviders.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select a provider.");
				return;
			}
			ReportComplex report=new ReportComplex(true,true);
			FeeSched feeSched=listBoxFeeSched.GetSelected<FeeSched>();
			long clinicNum=0;
			if(listBoxClinics.SelectedIndex>0){
				clinicNum=listBoxClinics.GetSelected<Clinic>().ClinicNum;
			}
			long provNum=0;
			if(listBoxProviders.SelectedIndex>0){
				provNum=listBoxProviders.GetSelected<Provider>().ProvNum;
			}
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable dataTable=new DataTable();
			if(ReportRuns.IsByApi("ProcedureCodes")) {
				reportAnswer=ReportRunL.Run("ProcedureCodes",new ReportRunRequest {
					Options=ReportRunL.ToOptions(("FeeSchedNum",feeSched.FeeSchedNum),("FeeClinicNum",clinicNum),("FeeProvNum",provNum),("ByCategory",radioCategories.Checked),
						("IncludeWithoutFee",checkShowBlankFees.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				dataTable=RpProcCodes.GetData(feeSched.FeeSchedNum,clinicNum,provNum,radioCategories.Checked,checkShowBlankFees.Checked);
			}
			report.ReportName="Procedure Codes - Fee Schedules";
			report.AddTitle("Title",Lan.g(this,"Procedure Codes - Fee Schedules"));
			report.AddSubTitle("Fee Schedule",feeSched.Description);
			report.AddSubTitle("Clinic",listBoxClinics.Items.GetTextShowingAt(listBoxClinics.SelectedIndex));
			report.AddSubTitle("Provider",listBoxProviders.Items.GetTextShowingAt(listBoxProviders.SelectedIndex));
			report.AddSubTitle("Date",DateTime.Now.ToShortDateString());
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable(radioCategories.Checked ? "CodesByCategory" : "Codes");
				QueryObject queryObject=reportAnswerTable==null ? report.AddQuery(dataTable,"","",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,"",SplitByKind.None,1,true);
				if(radioCategories.Checked) {
					ReportAnswerL.AddColumn(queryObject,reportAnswerTable,"Category",100,x => Defs.GetName(DefCat.ProcCodeCats,x.GetNum("CategoryDefNum")));
					queryObject.GetColumnDetail("Category").SuppressIfDuplicate=true;
				}
				ReportAnswerL.AddColumn(queryObject,reportAnswerTable,"Code",100,"ProcCode",FieldValueType.String);
				ReportAnswerL.AddColumn(queryObject,reportAnswerTable,"Desc",600,"Descript",FieldValueType.String);
				ReportAnswerL.AddColumn(queryObject,reportAnswerTable,"Abbr",100,"AbbrDesc",FieldValueType.String);
				ReportAnswerL.AddColumn(queryObject,reportAnswerTable,"Fee",100,x => x.IsNull("Fee") ? "" : x.GetMoney("Fee").ToString("n"));
				queryObject.GetColumnDetail("Fee").ContentAlignment=ContentAlignment.MiddleRight;
				queryObject.GetColumnDetail("Fee").StringFormat="C"; //This isn't working...
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("ProcedureCodes",ex);
				return;
			}
			report.AddPageNum();
			// execute query
			if(!report.SubmitQueries()) {
				return;
			}
			// display report
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}
	}

}