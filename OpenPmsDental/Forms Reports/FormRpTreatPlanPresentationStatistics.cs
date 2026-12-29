using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	public partial class FormRpTreatPlanPresentationStatistics:FormODBase {
		private List<Clinic> _listClinics;
		public FormRpTreatPlanPresentationStatistics() {
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,date1,date2);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRpTreatPlanPresenter_Load(object sender,EventArgs e) {
			date1.SelectionStart=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddMonths(-1);
			date2.SelectionStart=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).AddDays(-1);
			listUser.Items.AddList(Userods.GetDeepCopy(true),x => x.UserName);
			checkAllUsers.Checked=true;
			if(PrefC.HasClinicsEnabled) {
				if(!Security.CurUser.ClinicIsRestricted) {
					listClin.Items.Add(Lan.g(this,"Unassigned"));
				}
				_listClinics=Clinics.GetForUserod(Security.CurUser);
				for(int i=0;i<_listClinics.Count;i++) {
					listClin.Items.Add(_listClinics[i].Abbr);
				}
				checkAllClinics.Checked=true;
			}
			else {
				listClin.Visible=false;
				checkAllClinics.Visible=false;
				labelClin.Visible=false;
			}
		}

		///<summary>RD-8: "None" for a plan without a user, as the query writes it.</summary>
		private static string GetUserName(ReportAnswerRow row) {
			string userName=row.GetText("UserName");
			return userName=="" ? "None" : userName;
		}

		private void RunReport() {
			ReportComplex report = new ReportComplex(true,false);
			report.AddTitle("Title",Lan.g(this,"Presented Procedure Totals"));
			report.AddSubTitle("PracTitle",PrefC.GetString(PrefName.PracticeTitle));
			report.AddSubTitle("Date",date1.SelectionStart.ToShortDateString()+" - "+date2.SelectionStart.ToShortDateString());
			List<Userod> listSelectedUsers = new List<Userod>();
			if(checkAllUsers.Checked) {
				report.AddSubTitle("Users",Lan.g(this,"All Users"));
				listSelectedUsers.AddRange(listUser.Items.GetAll<Userod>()); //add all users
			}
			else {
				for(int i=0;i<listUser.SelectedIndices.Count;i++) {
					listSelectedUsers.Add((Userod)listUser.Items.GetObjectAt(listUser.SelectedIndices[i])); //add selected users
				}
				report.AddSubTitle("Users",string.Join(",",listSelectedUsers.Select(x => x.UserName)));
			}
			List<Clinic> listSelectedClinics = new List<Clinic>();
			if(PrefC.HasClinicsEnabled) {
				if(checkAllClinics.Checked) {
					report.AddSubTitle("Clinics",Lan.g(this,"All Clinics"));
					listSelectedClinics.Add(new Clinic() {
						ClinicNum = 0,
						Description = "Unassigned"
					});
					listSelectedClinics.AddRange(_listClinics); //add all clinics and the unassigned clinic.
					// Add hidden unrestricted clinics to the list
					listSelectedClinics.AddRange(Clinics.GetAllForUserod(Security.CurUser)
						.Where(x => !listSelectedClinics.Select(y => y.ClinicNum).Contains(x.ClinicNum)));
				}
				else {
					for(int i=0;i<listClin.SelectedIndices.Count;i++) {
						if(Security.CurUser.ClinicIsRestricted) {
							listSelectedClinics.Add(_listClinics[listClin.SelectedIndices[i]]);
						}
						else {
							if(listClin.SelectedIndices[i]==0) {
								listSelectedClinics.Add(new Clinic() {
									ClinicNum = 0,
									Description = "Unassigned"
								});
							}
							else {
								listSelectedClinics.Add(_listClinics[listClin.SelectedIndices[i]-1]);//Minus 1 from the selected index
							}
						}
					}
					report.AddSubTitle("Clinics",string.Join(",",listSelectedClinics.Select(x => x.Description)));
				}
			}
			List<long> clinicNums = listSelectedClinics.Select(y => y.ClinicNum).ToList();
			List<long> userNums = listSelectedUsers.Select(y => y.UserNum).ToList();
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("TreatmentPresentationStats")) {
				reportAnswer=ReportRunL.Run("TreatmentPresentationStats",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(date1.SelectionStart),
					DateTo=DateOnly.FromDateTime(date2.SelectionStart),
					ClinicNums=!PrefC.HasClinicsEnabled || checkAllClinics.Checked ? null : clinicNums,
					Options=ReportRunL.ToOptions(("Users",checkAllUsers.Checked ? null : userNums),("UserIs",radioPresenter.Checked ? "Presenter" : "EnteredBy"),
						("TreatPlan",radioFirstPresented.Checked ? "First" : "Last"),("Net",!radioGross.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpTreatPlanPresentationStatistics.GetTreatPlanPresentationStatistics(date1.SelectionStart,date2.SelectionStart,radioFirstPresented.Checked
					,checkAllClinics.Checked,PrefC.HasClinicsEnabled,radioPresenter.Checked,radioGross.Checked,checkAllUsers.Checked,userNums,clinicNums);
			}
			try {
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Users");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,"","",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,"",SplitByKind.None,1,true);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"Presenter"),100,x => GetUserName(x));
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"# of Plans"),85,"PlanCount",FieldValueType.Integer);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"# of Procs"),85,"ProcCount",FieldValueType.Integer);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"# of ProcsSched"),100,"ProcsScheduled",FieldValueType.Integer);
				ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"# of ProcsComp"),100,"ProcsCompleted",FieldValueType.Integer);
				if(radioGross.Checked) {
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"GrossTPAmt"),95,"Amount",FieldValueType.Number);
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"GrossSchedAmt"),95,"AmountScheduled",FieldValueType.Number);
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"GrossCompAmt"),95,"AmountCompleted",FieldValueType.Number);
				}
				else {
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"NetTPAmt"),95,"Amount",FieldValueType.Number);
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"NetSchedAmt"),95,"AmountScheduled",FieldValueType.Number);
					ReportAnswerL.AddColumn(query,reportAnswerTable,Lan.g(this,"NetCompAmt"),95,"AmountCompleted",FieldValueType.Number);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("TreatmentPresentationStats",ex);
				return;
			}
			if(!report.SubmitQueries()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			//DialogResult=DialogResult.OK;
		}	

		private void checkAllUsers_Click(object sender,EventArgs e) {
			if(checkAllUsers.Checked) {
				listUser.ClearSelected();
			}
		}

		private void listUser_Click(object sender,EventArgs e) {
			if(listUser.SelectedIndices.Count>0) {
				checkAllUsers.Checked=false;
			}
		}

		private void checkAllClinics_Click(object sender,EventArgs e) {
			if(checkAllClinics.Checked) {
				listClin.ClearSelected();
			}
		}

		private void listClin_Click(object sender,EventArgs e) {
			if(listClin.SelectedIndices.Count>0) {
				checkAllClinics.Checked=false;
			}
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(date2.SelectionStart<date1.SelectionStart) {
				MsgBox.Show(this,"End date cannot be before start date.");
				return;
			}
			if(!checkAllUsers.Checked && listUser.SelectedIndices.Count==0) {
				MsgBox.Show(this,"Please select at least one user.");
				return;
			}
			if(PrefC.HasClinicsEnabled && !checkAllClinics.Checked && listClin.SelectedIndices.Count==0) {
				MsgBox.Show(this,"Please select at least one clinic.");
				return;
			}
			RunReport();
		}

	}
}