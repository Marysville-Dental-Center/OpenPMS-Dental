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
using CodeBase;
using System.Linq;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpWriteoffSheet : FormODBase {
		private List<Clinic> _listClinics;
		private List<Provider> _listProviders;
		private bool _hasClinicsEnabled;

		///<summary></summary>
		public FormRpWriteoffSheet(){
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,date1,date2);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormDailyWriteoff_Load(object sender, System.EventArgs e) {
			_listProviders=Providers.GetListReports();
			date1.SelectionStart=DateTime.Today;
			date2.SelectionStart=DateTime.Today;
			if(!Security.IsAuthorized(EnumPermType.ReportDailyAllProviders,true)) {
				//They either have permission or have a provider at this point.  If they don't have permission they must have a provider.
				_listProviders=_listProviders.FindAll(x => x.ProvNum==Security.CurUser.ProvNum);
				checkAllProv.Checked=false;
				checkAllProv.Enabled=false;
			}
			listProv.Items.AddList(_listProviders,x => x.GetLongDesc());
			if(checkAllProv.Enabled==false && _listProviders.Count>0) {
				listProv.SetSelected(0);
			}
			if(!PrefC.HasClinicsEnabled) {
				listClin.Visible=false;
				labelClin.Visible=false;
				checkAllClin.Visible=false;
				_hasClinicsEnabled=false;
			}
			else {
				_listClinics=Clinics.GetForUserod(Security.CurUser);
				_hasClinicsEnabled=true;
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
						listClin.SelectedIndices.Clear();
						listClin.SetSelected(listClin.Items.Count-1);
					}
				}
			}
			switch(PrefC.GetInt(PrefName.ReportsPPOwriteoffDefaultToProcDate)){
				case 0: radioWriteoffPay.Checked=true; break;
				case 1: radioWriteoffProc.Checked=true; break;
				case 2: radioWriteoffClaim.Checked=true; break;
				default:
					radioWriteoffClaim.Checked=true; break;
			}
		}

		private void checkAllProv_Click(object sender,EventArgs e) {
			if(checkAllProv.Checked) {
				listProv.ClearSelected();
			}
		}

		private void listProv_Click(object sender,EventArgs e) {
			if(listProv.SelectedIndices.Count>0) {
				checkAllProv.Checked=false;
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

		private PPOWriteoffDateCalc GetWriteoffType() {
			if(radioWriteoffPay.Checked) {
				return PPOWriteoffDateCalc.InsPayDate;
			}
			else if(radioWriteoffClaim.Checked) {
				return PPOWriteoffDateCalc.ClaimPayDate;
			}
			else {
				return PPOWriteoffDateCalc.ProcDate;
			}
		}

		private void butOK_Click(object sender,System.EventArgs e) {
			if(date2.SelectionStart<date1.SelectionStart) {
				MsgBox.Show(this,"End date cannot be before start date.");
				return;
			}
			if(!checkAllProv.Checked && listProv.SelectedIndices.Count==0) {
				MsgBox.Show(this,"At least one provider must be selected.");
				return;
			}
			if(_hasClinicsEnabled) {
				if(listClin.SelectedIndices.Count==0 && !checkAllClin.Checked) {
					MsgBox.Show(this,"At least one clinic must be selected.");
					return;
				}
			}
			List<long> listClinicNums=new List<long>();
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
			List<string> listProvNames=new List<string>();
			List<long> listProvNums=new List<long>();
			if(!checkAllProv.Checked) {//"All" is no limit: also a provider who is not in the list, and no provider
				for(int i=0;i<listProv.SelectedIndices.Count;i++) {
					listProvNums.Add(_listProviders[listProv.SelectedIndices[i]].ProvNum);
					listProvNames.Add(_listProviders[listProv.SelectedIndices[i]].Abbr);
				}
			}
			ReportComplex report=new ReportComplex(true,false);
			PPOWriteoffDateCalc writeoffType=GetWriteoffType();
			ReportAnswer reportAnswer=null;//null: read from the database
			DataTable table=new DataTable();
			if(ReportRuns.IsByApi("Writeoffs")) {
				reportAnswer=ReportRunL.Run("Writeoffs",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(date1.SelectionStart),
					DateTo=DateOnly.FromDateTime(date2.SelectionStart),
					ProvNums=checkAllProv.Checked ? null : listProvNums,
					ClinicNums=!_hasClinicsEnabled || checkAllClin.Checked ? null : listClinicNums,
					Options=ReportRunL.ToOptions(("WriteOffsBy",writeoffType.ToString()))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
			}
			else {
				table=RpWriteoffSheet.GetWriteoffTable(date1.SelectionStart,date2.SelectionStart,listProvNums,listClinicNums
					,checkAllClin.Checked,_hasClinicsEnabled,writeoffType);
			}
			Font font=new Font("Tahoma",9);
			Font fontTitle=new Font("Tahoma",17,FontStyle.Bold);
			Font fontSubTitle=new Font("Tahoma",10,FontStyle.Bold);
			report.ReportName=Lan.g(this,"Daily Write-offs");
			report.AddTitle("Title",Lan.g(this,"Daily Write-offs"),fontTitle);
			report.AddSubTitle("PracticeTitle",PrefC.GetString(PrefName.PracticeTitle),fontSubTitle);
			report.AddSubTitle("Date SubTitle",date1.SelectionStart.ToString("d")+" - "+date2.SelectionStart.ToString("d"),fontSubTitle);
			if(checkAllProv.Checked) {
				report.AddSubTitle("Providers",Lan.g(this,"All Providers")); 
			}
			else {
				report.AddSubTitle("Providers",string.Join(", ",listProvNames));
			}
			if(_hasClinicsEnabled) {
				if(checkAllClin.Checked) {
					report.AddSubTitle("Clinics",Lan.g(this,"All Clinics (Includes hidden)"));
				}
				else {
					string clinNames="";
					for(int i=0;i<listClin.SelectedIndices.Count;i++) {
						if(i>0) {
							clinNames+=", ";
						}
						if(Security.CurUser.ClinicIsRestricted) {
							clinNames+=_listClinics[listClin.SelectedIndices[i]].Abbr;
						}
						else {
							if(listClin.SelectedIndices[i]==0) {
								clinNames+=Lan.g(this,"Unassigned");
							}
							else {
								clinNames+=_listClinics[listClin.SelectedIndices[i]-1].Abbr;//Minus 1 from the selected index
							}
						}
					}
					report.AddSubTitle("Clinics",clinNames);
				}
			}
			try {
				string title=Lan.g(this,"Date")+": "+DateTime.Today.ToString("d");
				ReportAnswerTable reportAnswerTable=reportAnswer?.GetTable("Writeoffs");
				QueryObject query=reportAnswer==null ? report.AddQuery(table,title) : report.AddQuery(reportAnswerTable,title);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",90,"Date",FieldValueType.Date);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Patient Name",150,"Patient",FieldValueType.String);
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Carrier",150,x => ReportAnswerL.JoinTexts(x,"Carriers"));
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Provider",60,x => ReportAnswerL.GetProviderAbbrOrUnassigned(x.GetNum("ProvNum")));
				if(_hasClinicsEnabled) {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Clinic",80,x => ReportAnswerL.GetClinicAbbr(x.GetNum("ClinicNum"),"("+Lans.g("FormRpWriteoffSheet","hidden")+")"));
				}
				if(writeoffType==PPOWriteoffDateCalc.ClaimPayDate) {
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off Estimate",70,"WriteOffEstimate",FieldValueType.Number,font);
					ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off Adjustment",80,"WriteOffAdjustment",FieldValueType.Number,font);
				}
				ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off",70,"WriteOff",FieldValueType.Number);
				query.GetColumnDetail("Write-off").ContentAlignment=ContentAlignment.MiddleRight;
				if(writeoffType==PPOWriteoffDateCalc.ClaimPayDate) {
					ReportAnswerL.AddSum(query,reportAnswerTable,"Write-off (Write-off Estimate + Write-off Adjustment)","Provider","$writeoff","WriteOff",0,new Font("Tahoma",9,FontStyle.Bold),0,50);
				}
			}
			catch(ApiException ex) {//an answer without a column or a sum
				ReportRunL.Tell("Writeoffs",ex);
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