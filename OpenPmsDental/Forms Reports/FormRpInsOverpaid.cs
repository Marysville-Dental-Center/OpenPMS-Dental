using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using CodeBase;
using System.Linq;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpInsOverpaid:FormODBase {
		private List<Clinic> _listClinics;

		///<summary></summary>
		public FormRpInsOverpaid() {
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,dateStart,dateEnd);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRpInsOverpaid_Load(object sender, System.EventArgs e) {
			dateStart.SelectionStart=DateTime.Today.AddMonths(-1);
			dateStart.SelectionEnd=DateTime.Today.AddMonths(-1);
			dateEnd.SelectionStart=DateTime.Today;
			dateEnd.SelectionEnd=DateTime.Today;
			if(PrefC.HasClinicsEnabled) {
				_listClinics=Clinics.GetForUserod(Security.CurUser);
				if(!Security.CurUser.ClinicIsRestricted) {
					listClin.Items.Add(Lan.g(this,"Unassigned"));
					listClin.SetSelected(0);
				}
				for(int i=0;i<_listClinics.Count;i++) {
					listClin.Items.Add(_listClinics[i].Abbr);
					if(Clinics.ClinicNum==0) {
						listClin.SetSelected(listClin.Items.Count-1);
						checkAllClin.Checked=true;
					}
					if(_listClinics[i].ClinicNum==Clinics.ClinicNum) {
						listClin.ClearSelected();
						listClin.SetSelected(listClin.Items.Count-1);
					}
				}
			}
			else {
				listClin.Visible=false;
				labelClin.Visible=false;
				checkAllClin.Visible=false;
			}
		}

		private void checkAllClin_Click(object sender,EventArgs e) {
			if(checkAllClin.Checked) {
				listClin.SetAll(true);
			}
			else {
				listClin.ClearSelected();
			}
		}

		private void listClin_Click(object sender,EventArgs e) {
			if(listClin.SelectedIndices.Count>0) {
				checkAllClin.Checked=false;
			}
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(PrefC.HasClinicsEnabled) {
				if(listClin.SelectedIndices.Count==0 && !checkAllClin.Checked) {
					MsgBox.Show(this,"At least one clinic must be selected.");
					return;
				}
			}
			ReportComplex report=new ReportComplex(true,false);
			List<long> listClinicNums=new List<long>();
			if(PrefC.HasClinicsEnabled) {
				for(int i=0;i<listClin.SelectedIndices.Count;i++) {
					if(Security.CurUser.ClinicIsRestricted) {
						listClinicNums.Add(_listClinics[listClin.SelectedIndices[i]].ClinicNum);//we know that the list is a 1:1 to _listClinics
					}
					else {
						if(listClin.SelectedIndices[i]==0) {
							listClinicNums.Add(0);
						}
						else {
							listClinicNums.Add(_listClinics[listClin.SelectedIndices[i]-1].ClinicNum);//Minus 1 from the selected index
						}
					}
				}
				if(checkAllClin.Checked) {
					listClinicNums=Clinics.GetClinicNumsOfAll(Security.CurUser);//"All": every clinic, and what has none. Empty: no limit
				}
			}
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable tableOverpaid=new DataTable();
			if(ReportRuns.IsByApi("InsuranceOverpaid")) {
				reportAnswer=ReportRunL.Run("InsuranceOverpaid",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(dateStart.SelectionStart),
					DateTo=DateOnly.FromDateTime(dateEnd.SelectionStart),
					ClinicNums=!PrefC.HasClinicsEnabled || checkAllClin.Checked ? null : listClinicNums,
					Options=ReportRunL.ToOptions(("ByProcedure",radioGroupByProc.Checked))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				Cursor=Cursors.WaitCursor;
				tableOverpaid=RpInsOverpaid.GetInsuranceOverpaid(dateStart.SelectionStart,dateEnd.SelectionStart,listClinicNums,
					radioGroupByProc.Checked);
				Cursor=Cursors.Default;
			}
			string subtitleClinics="";
			if(PrefC.HasClinicsEnabled) {
				if(checkAllClin.Checked) {
					subtitleClinics=Lan.g(this,"All Clinics");
				}
				else {
					for(int i=0;i<listClin.SelectedIndices.Count;i++) {
						if(i>0) {
							subtitleClinics+=", ";
						}
						if(Security.CurUser.ClinicIsRestricted) {
							subtitleClinics+=_listClinics[listClin.SelectedIndices[i]].Abbr;
						}
						else {
							if(listClin.SelectedIndices[i]==0) {
								subtitleClinics+=Lan.g(this,"Unassigned");
							}
							else {
								subtitleClinics+=_listClinics[listClin.SelectedIndices[i]-1].Abbr;//Minus 1 from the selected index
							}
						}
					}
				}
			}
			report.ReportName=Lan.g(this,"Insurance Overpaid");
			report.AddTitle("Title",Lan.g(this,"Insurance Overpaid"));
			report.AddSubTitle("Practice Name",PrefC.GetString(PrefName.PracticeTitle));
			if(PrefC.HasClinicsEnabled) {
				report.AddSubTitle("Clinics",subtitleClinics);
			}
			try {
				string title=DateTime.Today.ToShortDateString();
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable(radioGroupByProc.Checked ? "Procedures" : "Days");
				QueryObject query=reportAnswer==null ? report.AddQuery(tableOverpaid,title) : report.AddQuery(reportAnswerTable,title);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Pat Name",200,"Patient",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",90,"Date",FieldValueType.Date);
				query.GetColumnDetail("Date").StringFormat="d";
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Fee",100,"Fee",FieldValueType.Number);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"InsPaid+W/O",120,"InsPaidAndWriteOff",FieldValueType.Number);
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("InsuranceOverpaid",ex);
				return;
			}
			report.AddPageNum();
			if(!report.SubmitQueries()) {
				return;
			}
			using FormReportComplex FormR=new FormReportComplex(report);
			FormR.ShowDialog();
			DialogResult=DialogResult.OK;
		}

	}
}