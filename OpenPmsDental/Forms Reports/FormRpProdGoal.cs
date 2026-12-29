using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.UI;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormRpProdGoal : FormODBase {
		private DateTime _dateFrom;
		private DateTime _dateTo;
		private List<Clinic> _listClinics;
		///<summary>Includes hidden and hidden on reports providers.
		///This is used instead of Providers.GetListReports() because we need the full list of providers when running All Providers
		///This is also so we can show provider specific information in the report.
		///Includes providers that share the same name as the provider currently logged if user has the ReportProdIncAllProviders permission.</summary>
		private List<Provider> _listProviders;
		///<summary>Includes hidden providers, excludes hidden on reports providers.</summary>
		///This list directly resembles all providers that are showing within the providers list box that is showing to the user.</summary>
		private List<Provider> _listFilteredProviders;

		///<summary></summary>
		public FormRpProdGoal(){
			InitializeComponent();
			ReportPeriodRows.ReplaceMonthButtons(butLeft,butThis,butRight,textDateFrom,textDateTo);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
 			Lan.F(this);
		}

		private void FormRpProdGoal_Load(object sender, System.EventArgs e) {
			_listProviders=Providers.GetListReports();
			_listFilteredProviders=new List<Provider>();
			textToday.Text=DateTime.Today.ToShortDateString();
			textDateFrom.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).ToShortDateString();
			textDateTo.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month
				,DateTime.DaysInMonth(DateTime.Today.Year,DateTime.Today.Month)).ToShortDateString();
			if(!Security.IsAuthorized(EnumPermType.ReportProdIncAllProviders,true)) {
				//They either have permission or have a provider at this point.  If they don't have permission they must have a provider.
				_listProviders=_listProviders.FindAll(x => x.ProvNum==Security.CurUser.ProvNum);
				Provider prov=_listProviders.FirstOrDefault();
				if(prov!=null) {
					_listProviders.AddRange(Providers.GetWhere(x => x.FName == prov.FName && x.LName == prov.LName && x.ProvNum != prov.ProvNum));
				}
				checkAllProv.Checked=false;
				checkAllProv.Enabled=false;
			}
			//Fill the short list of providers, ignoring those marked "hidden on reports"
			for(int i=0;i<_listProviders.Count;i++) {
				if(_listProviders[i].IsHiddenReport) {
					continue;
				}
				listProv.Items.Add(_listProviders[i].GetLongDesc());
				_listFilteredProviders.Add(_listProviders[i].Copy());
			}
			//If the user is not allowed to run the report for all providers, default the selection to the first in the list box.
			if(checkAllProv.Enabled==false && listProv.Items.Count>0) {
				listProv.SetSelected(0);
			}
			//If the user cannot run this report for any other provider, every single provider available in the list will be the provider logged in.
			if(!Security.IsAuthorized(EnumPermType.ReportProdIncAllProviders,true)) {
				listProv.SetAll(true);
			}
			if(!PrefC.HasClinicsEnabled) {
				listClin.Visible=false;
				labelClin.Visible=false;
				checkAllClin.Visible=false;
				checkClinicBreakdown.Visible=false;
			}
			else {
				checkClinicBreakdown.Checked=PrefC.GetBool(PrefName.ReportPandIhasClinicBreakdown);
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
						listClin.SelectedIndices.Clear();
						listClin.SetSelected(listClin.Items.Count-1);
					}
				}
			}
			switch(PrefC.GetInt(PrefName.ReportsPPOwriteoffDefaultToProcDate)) {
				case 0:	radioWriteoffPay.Checked=true; break;
				case 1:	radioWriteoffProc.Checked=true; break;
				case 2:	radioWriteoffClaim.Checked=true; break;
				default:
					radioWriteoffClaim.Checked=true; break;
			}
			Text+=PrefC.ReportingServer.DisplayStr=="" ? "" : " - "+Lan.g(this,"Reporting Server:") +" "+ PrefC.ReportingServer.DisplayStr;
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

		private void butThis_Click(object sender, System.EventArgs e) {
			textDateFrom.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1).ToShortDateString();
			textDateTo.Text=new DateTime(DateTime.Today.Year,DateTime.Today.Month
				,DateTime.DaysInMonth(DateTime.Today.Year,DateTime.Today.Month)).ToShortDateString();
		}

		private void butLeft_Click(object sender, System.EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			_dateFrom=PIn.Date(textDateFrom.Text);
			textDateFrom.Text=_dateFrom.AddMonths(-1).ToShortDateString();
			_dateTo=PIn.Date(textDateTo.Text);
			bool toLastDay=false;
			if(CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(_dateTo.Year,_dateTo.Month)==_dateTo.Day){
				toLastDay=true;
			}
			_dateTo=_dateTo.AddMonths(-1);
			if(toLastDay){
				_dateTo=new DateTime(_dateTo.Year,_dateTo.Month,
					CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(_dateTo.Year,_dateTo.Month));
			}
			textDateTo.Text=_dateTo.ToShortDateString();
		}

		private void butRight_Click(object sender, System.EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			_dateFrom=PIn.Date(textDateFrom.Text);
			textDateFrom.Text=_dateFrom.AddMonths(1).ToShortDateString();
			_dateTo=PIn.Date(textDateTo.Text);
			bool toLastDay=false;
			if(CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(_dateTo.Year,_dateTo.Month)==_dateTo.Day){
				toLastDay=true;
			}
			_dateTo=_dateTo.AddMonths(1);
			if(toLastDay) {
				_dateTo=new DateTime(_dateTo.Year,_dateTo.Month,
					CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(_dateTo.Year,_dateTo.Month));
			}
			textDateTo.Text=_dateTo.ToShortDateString();
		}

		private void RunProdGoal() {
			//If adding the unearned column, need more space. Set report to landscape.
			if(checkAllProv.Checked) {
				listProv.SetAll(true);
			}
			if(checkAllClin.Checked) {
				listClin.SetAll(true);
			}
			_dateFrom=PIn.Date(textDateFrom.Text);
			_dateTo=PIn.Date(textDateTo.Text);
			List<Provider> listProvs=new List<Provider>();
			if(checkAllProv.Checked){
				listProvs=_listProviders;
			}
			else if(listProv.SelectedIndices.Count>0){
				listProvs=listProv.SelectedIndices.Select(x => _listFilteredProviders[x]).ToList();
			}
			List<Clinic> listClinics=new List<Clinic>();
			List<long> listSelectedClinicNums=new List<long>();
			bool isByApi=ReportRuns.IsByApi("MonthlyProductionGoal");
			if(PrefC.HasClinicsEnabled) {
				if(listClin.SelectedIndices.Count>0) {
					int offset=Security.CurUser.ClinicIsRestricted?0:1;
					listClinics.AddRange(listClin.SelectedIndices.Select(x => offset==1 && x==0?new Clinic { ClinicNum=0,Abbr=Lan.g(this,"Unassigned") }:_listClinics[x-offset]));
				}
				if(checkAllClin.Checked) {
					//every clinic of the user, hidden ones too, and what has none
					listClinics=Clinics.GetClinicsOfAll(Security.CurUser,Lan.g(this,"Unassigned"));
				}
				//Check here for multi clinic schedule overlap and give notification.
				listSelectedClinicNums=listClinics.Select(x => x.ClinicNum).ToList();
				if(!isByApi) {
					var listConflicts=listProvs
						.Select(x => new { x.Abbr,listScheds=Schedules.GetClinicOverlapsForProv(_dateFrom,_dateTo,x.ProvNum,listSelectedClinicNums) })
						.Where(x => x.listScheds.Count>0).ToList();
					if(listConflicts.Count>0) {
						ShowConflicts(listConflicts.SelectMany(x => x.listScheds.Select(y => GetConflictText(x.Abbr,y.SchedDate,y.StartTime,y.StopTime))));
						return;
					}
				}
			}
			ReportComplex report=new ReportComplex(true,false);
			bool hasAllClinics=checkAllClin.Checked && !Security.CurUser.ClinicIsRestricted && listSelectedClinicNums.Contains(0)
				&& Clinics.GetDeepCopy().Select(x => x.ClinicNum).All(x => listSelectedClinicNums.Contains(x));
			ReportAnswer reportAnswer=null;//null: read from the database
			if(isByApi) {
				reportAnswer=ReportRunL.Run("MonthlyProductionGoal",new ReportRunRequest {
					DateFrom=DateOnly.FromDateTime(_dateFrom),
					DateTo=DateOnly.FromDateTime(_dateTo),
					ProvNums=checkAllProv.Checked ? null : listProvs.Select(x => x.ProvNum).ToList(),
					ClinicNums=!PrefC.HasClinicsEnabled || checkAllClin.Checked ? null : listSelectedClinicNums,
					Options=ReportRunL.ToOptions(("WriteOffsBy",GetWriteoffType().ToString()),("ByClinic",PrefC.HasClinicsEnabled ? checkClinicBreakdown.Checked : (bool?)null))
				});
				if(reportAnswer==null) {
					return;
				}
				report.AsOfText=reportAnswer.GetAsOfText();
				ReportAnswerTable reportAnswerTableConflicts=reportAnswer.FindTable("Conflicts");
				if(reportAnswerTableConflicts!=null && reportAnswerTableConflicts.Rows.Count>0) {
					TellConflicts(reportAnswerTableConflicts,listProvs);
					return;
				}
			}
			using(DataSet ds=isByApi ? new DataSet() : RpProdGoal.GetData(_dateFrom,_dateTo,listProvs,listClinics,checkAllProv.Checked,hasAllClinics,GetWriteoffType()))
			using(DataTable dt=isByApi ? new DataTable() : ds.Tables["Total"])
			using(DataTable dtClinic=PrefC.HasClinicsEnabled && !isByApi?ds.Tables["Clinic"]:new DataTable())
			using(Font font=new Font("Tahoma",8,FontStyle.Regular)) {
				report.ReportName="MonthlyP&IGoals";
				report.AddTitle("Title",Lan.g(this,"Monthly Production Goal"));
				report.AddSubTitle("PracName",PrefC.GetString(PrefName.PracticeTitle));
				report.AddSubTitle("Date",_dateFrom.ToShortDateString()+" - "+_dateTo.ToShortDateString());
				report.AddSubTitle("Providers",checkAllProv.Checked?Lan.g(this,"All Providers"):listProvs.Count==0?"":string.Join(", ",listProvs.Select(x => x.Abbr)));
				if(PrefC.HasClinicsEnabled) {
					report.AddSubTitle("Clinics",hasAllClinics?Lan.g(this,"All Clinics (includes hidden)"):listClinics.Count==0?"":string.Join(", ",listClinics.Select(x => x.Abbr)));
				}
				//setup query
				QueryObject query;
				try {
					ReportAnswerTable reportAnswerTable=null;
					if(PrefC.HasClinicsEnabled && checkClinicBreakdown.Checked) {
						reportAnswerTable=reportAnswer?.GetTable("DaysByClinic");
						Dictionary<long,string> dictClinicNames=ReportAnswerL.GetClinicNames(" "+Lans.g("FormRpProdInc","(hidden)"),reportAnswerTable,dtClinic);
						query=reportAnswer==null ? report.AddQuery(dtClinic,"","ClinicNum",SplitByKind.Definition,1,true,dictClinicNames,null)
							: report.AddQuery(reportAnswerTable,"",SplitByKind.Definition,1,true,dictClinicNames);
					}
					else {
						reportAnswerTable=reportAnswer?.GetTable("Days");
						query=reportAnswer==null ? report.AddQuery(dt,"","",SplitByKind.None,1,true) : report.AddQuery(reportAnswerTable,"",SplitByKind.None,1,true);
					}
					// add columns to report
					int dateWidth=70;
					int weekdayWidth=65;
					int prodWidth=90;
					int prodGoalWidth=90;
					int schedWidth=85;
					int adjWidth=85;
					int writeoffWidth=95;
					int writeoffestwidth=95;
					int writeoffadjwidth=70;
					int totProdWidth=90;
					int summaryOffSetY=30;
					int groups=1;
					if(PrefC.HasClinicsEnabled && listClin.SelectedIndices.Count>1 && checkClinicBreakdown.Checked) {
						groups=2;
					}
					for(int i=0;i<groups;i++) {//groups will be 1 or 2 if there are clinic breakdowns
						if(i>0) {//If more than one clinic selected, we want to add a table to the end of the report that totals all the clinics together
							reportAnswerTable=reportAnswer?.GetTable("Days");
							query=reportAnswer==null ? report.AddQuery(dt,"Totals","",SplitByKind.None,2,true) : report.AddQuery(reportAnswerTable,"Totals",SplitByKind.None,2,true);
						}
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Date",dateWidth,x => x.GetDate("Date").ToShortDateString(),font);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Weekday",weekdayWidth,x => x.GetDate("Date").DayOfWeek.ToString(),font);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Production",prodWidth,"Production",FieldValueType.Number,font);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Prod Goal",prodGoalWidth,"Goal",FieldValueType.Number,font);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Scheduled",schedWidth,"Scheduled",FieldValueType.Number,font);
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Adjusts",adjWidth,"Adjustment",FieldValueType.Number,font);
						if(GetWriteoffType()==PPOWriteoffDateCalc.ClaimPayDate) {
							ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off Est",writeoffestwidth,"WriteOffEstimate",FieldValueType.Number,font);
							ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off Adj",writeoffadjwidth,"WriteOffAdjustment",FieldValueType.Number,font);
						}
						else {
							ReportAnswerL.AddColumn(query,reportAnswerTable,"Write-off",writeoffWidth,"WriteOff",FieldValueType.Number,font);
						}
						ReportAnswerL.AddColumn(query,reportAnswerTable,"Tot Prod",totProdWidth,"TotalProduction",FieldValueType.Number,font);
					}
					string colNameAlign="Write-off"+(GetWriteoffType()==PPOWriteoffDateCalc.ClaimPayDate?" Est":"");//Column used to align the summary fields.
					string summaryText="Total Production (Production + Scheduled + Adjustments - Write-off"
						+(GetWriteoffType()==PPOWriteoffDateCalc.ClaimPayDate?" Ests - Write-off Adjs":"s")+"): ";
					ReportAnswerL.AddSum(query,reportAnswerTable,summaryText,colNameAlign,"Tot Prod","TotalProduction",groups,new Font("Tahoma",9,FontStyle.Bold),75,summaryOffSetY);
				}
				catch(ApiException ex) {//an answer without a column or a sum
					ReportRunL.Tell("MonthlyProductionGoal",ex);
					return;
				}
				report.AddPageNum();
				// execute query
				if(!report.SubmitQueries()) {
					return;
				}
				// display report
				using(FormReportComplex FormR=new FormReportComplex(report)) {
					FormR.ShowDialog();
				}
			}
		}

		///<summary>The clash of schedules, by provider in the order of the list, as from the database.</summary>
		private static void TellConflicts(ReportAnswerTable reportAnswerTable,List<Provider> listProvs) {
			List<string> listTexts=new List<string>();
			try {
				listTexts=reportAnswerTable.Rows
					.OrderBy(x => { int index=listProvs.FindIndex(y => y.ProvNum==x.GetNum("ProvNum")); return index<0 ? int.MaxValue : index; })
					.Select(x => GetConflictText(Providers.GetAbbr(x.GetNum("ProvNum")),x.GetDate("Date"),(TimeSpan)x.GetValue("StartTime"),(TimeSpan)x.GetValue("StopTime"))).ToList();
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("MonthlyProductionGoal",ex);
				return;
			}
			ShowConflicts(listTexts);
		}

		private static string GetConflictText(string abbr,DateTime date,TimeSpan timeSpanStart,TimeSpan timeSpanStop) {
			return abbr+" "+date.ToShortDateString()+" "+timeSpanStart.ToShortTimeString()+" - "+timeSpanStop.ToShortTimeString();
		}

		private static void ShowConflicts(IEnumerable<string> texts) {
			string errorMsg="This report is designed to show production goals by clinic and provider.  You have one or more providers during the "
				+"specified period that are scheduled in more than one clinic at the same time.  Due to this, production goals cannot be reported "
				+"accurately.\r\nTo run this report, please fix your scheduling so each provider is only scheduled at one clinic at a time, or select "
				+"different providers or clinics.\r\nIn the mean time, you can run regular production and income reports instead.\r\n\r\n"
				+"Conflicts:\r\n"
				+string.Join("\r\n",texts);
			using MsgBoxCopyPaste msgBox=new MsgBoxCopyPaste(errorMsg);
			msgBox.ShowDialog();
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(!textDateFrom.IsValid() || !textDateTo.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(!checkAllProv.Checked && listProv.SelectedIndices.Count==0){
				MsgBox.Show(this,"At least one provider must be selected.");
				return;
			}
			if(PrefC.HasClinicsEnabled) {
				if(listClin.SelectedIndices.Count==0 && !checkAllClin.Checked) {
					MsgBox.Show(this,"At least one clinic must be selected.");
					return;
				}
			}
			_dateFrom=PIn.Date(textDateFrom.Text);
			_dateTo=PIn.Date(textDateTo.Text);
			if(_dateTo<_dateFrom) {
				MsgBox.Show(this,"To date cannot be before From date.");
				return;
			}
			RunProdGoal();
			//DialogResult=DialogResult.OK;//Stay here so that a series of similar reports can be run
		}

	}
}