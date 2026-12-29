// READS-G10: the other standard reports of the groups 1 and 2 (RD-8, docs/port-notes/READS-REPORTS.md), read as ReportReads.cs reads the first three. Those whose window shows a list are compared by the list, the
// others by the page and the file.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsTestsShared;

namespace ApiTrialTests.Reads {
	public static partial class ReportReads {
		private static IEnumerable<ReadTrial> GetMore() {
			yield return Make("Report, Payments",GetPaymentsCases);
			yield return Make("Report, Aging of A/R",GetAgingCases);
			yield return Make("Report, Outstanding Insurance Claims",GetOutstandingCases);
			yield return Make("Report, Provider Payroll",GetPayrollCases);
			yield return Make("Report, Net Production Detail",GetNetProductionCases);
			yield return Make("Report, Monthly Production Goal",GetGoalCases);
			yield return Make("Report, Write-offs",GetWriteOffsCases);
			yield return Make("Report, Production by Procedure",GetByProcedureCases);
			yield return Make("Report, Procedures",GetProceduresCases);
			yield return Make("Report, Hidden PaySplits",GetHiddenPaySplitsCases);
			yield return Make("Report, Procedures Overpaid",GetOverpaidCases);
			yield return Make("Report, Incomplete Procedure Notes",GetIncompleteNotesCases);
			yield return Make("Report, Patient Portion Uncollected",GetUncollectedCases);
			yield return Make("Report, Routing Slips",GetRoutingCases);
		}

		#region The cases, a page each
		private static IEnumerable<ReadCase> GetPaymentsCases(ReadData readData) {
			ReadCase MakePayments((DateTime from,DateTime to) period,string choice,string radio,params string[] arrayBoxes) {
				return MakeCase(ToText(period)+", "+choice,"ODPayments","Payments",ToRequest(period),nameof(FormRpPaySheet),(form,dataSet) => {
					ChooseCalendars(form,period);
					ChooseAll(form);
					WindowParts.Get<RadioButton>(form,radio).Checked=true;
					foreach(string box in new[] { "checkPatientTypes","checkInsuranceTypes","checkAllClaimPayGroups","checkShowProvSeparate","checkUnearned","checkShowMerchantFees","checkShowOnlinePatientPaymentsSeparately" }) {
						Check(form,box,arrayBoxes.Contains(box));
					}
					WindowParts.Press(form,"butOK_Click");
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"paysplit","DatePay")) {
				yield return MakePayments(period,"all, each provider","radioCheck","checkPatientTypes","checkInsuranceTypes","checkAllClaimPayGroups","checkShowProvSeparate","checkUnearned","checkShowMerchantFees",
					"checkShowOnlinePatientPaymentsSeparately");
				yield return MakePayments(period,"patients only, by patient","radioPatient","checkPatientTypes");
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"claimpayment","CheckDate").Take(1)) {
				yield return MakePayments(period,"insurance only","radioCheck","checkInsuranceTypes","checkAllClaimPayGroups");
			}
			yield return MakePayments(ToMonth(_dateBefore),"all","radioCheck","checkPatientTypes","checkInsuranceTypes","checkAllClaimPayGroups");
		}

		private static IEnumerable<ReadCase> GetAgingCases(ReadData readData) {
			ReadCase MakeAging(DateTime dateAsOf,string choice,string radioGroup,string radioAge,params string[] arrayBoxes) {
				return MakeCase("as of "+ToText(dateAsOf)+", "+choice,"ODAgingAR","AgingAR",new ReportRunRequest { AsOf=DateOnly.FromDateTime(dateAsOf) },nameof(FormRpAging),(form,dataSet) => {
					WindowParts.Get<Control>(form,"textDate").Text=dateAsOf.ToShortDateString();
					Check(form,"checkProvAll",true);
					Check(form,"checkBillTypesAll",true);
					if(PrefC.HasClinicsEnabled) {
						Check(form,"checkAllClin",true);
					}
					WindowParts.Get<RadioButton>(form,radioGroup).Checked=true;
					WindowParts.Get<RadioButton>(form,radioAge).Checked=true;
					foreach(string box in arrayBoxes) {
						Check(form,box,true);
					}
					WindowParts.Press(form,"butOK_Click");
				});
			}
			DateTime dateToday=readData.Now.Date;
			yield return MakeAging(dateToday,"families, with credits and the last payment","radioGroupByFam","radioAny","checkIncludeNeg","checkHasDateLastPay");
			foreach(long defNum in readData.GetNums("SELECT BillingType FROM patient GROUP BY BillingType ORDER BY COUNT(*) DESC,BillingType")) {
				int index=Defs.GetDefsForCategory(DefCat.BillingTypes,true).FindIndex(x => x.DefNum==defNum);//as the window lists them
				if(index<0) {
					continue;
				}
				yield return MakeCase("as of "+ToText(dateToday)+", one billing type","ODAgingAR","AgingAR",new ReportRunRequest { AsOf=DateOnly.FromDateTime(dateToday) },nameof(FormRpAging),(form,dataSet) => {
					Check(form,"checkProvAll",true);
					Check(form,"checkBillTypesAll",false);
					OpenPmsDental.UI.ListBox listBillType=WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listBillType");
					listBillType.ClearSelected();
					listBillType.SetSelected(index);
					if(PrefC.HasClinicsEnabled) {
						Check(form,"checkAllClin",true);
					}
					Check(form,"checkIncludeNeg",true);
					WindowParts.Press(form,"butOK_Click");
				});
				break;
			}
			yield return MakeAging(dateToday,"patients over 90 days, also with insurance without a balance","radioGroupByPat","radio90","checkIncludeInsNoBal");
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C).Take(1)) {
				yield return MakeAging(period.to,"families, with credits, write-offs aged","radioGroupByFam","radioAny","checkIncludeNeg","checkAgeWriteoffs");
				yield return MakeAging(period.to,"patients","radioGroupByPat","radioAny");
			}
			yield return MakeAging(_dateBefore,"families","radioGroupByFam","radioAny","checkIncludeNeg");
		}

		private static IEnumerable<ReadCase> GetPayrollCases(ReadData readData) {
			ReadCase MakePayroll((DateTime from,DateTime to) period,bool isDetailed) {
				return MakeCase((isDetailed ? "detailed " : "summary ")+ToText(period),isDetailed ? "ODProviderPayrollDetailed" : "ODProviderPayrollSummary","ProviderPayroll",ToRequest(period),nameof(FormRpProviderPayroll),
					(form,dataSet) => {
						ChoosePickers(form,period);
						ChooseAll(form);
						WindowParts.Press(form,"butOK_Click");
					});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakePayroll(period,false);
				yield return MakePayroll((period.from.AddDays(14),period.to.AddDays(14)),true);//over the end of a month
			}
			yield return MakePayroll(ToMonth(_dateBefore),true);
		}

		private static IEnumerable<ReadCase> GetNetProductionCases(ReadData readData) {
			ReadCase MakeNetProduction((DateTime from,DateTime to) period) {
				return MakeCase(ToText(period),"ODNetProdDetailDaily","NetProductionDetail",ToRequest(period),nameof(FormRpNetProdDetail),(form,dataSet) => {
					WindowParts.Get<RadioButton>(form,"radioTransactionalHistorical").Checked=true;
					ChoosePickers(form,period);
					ChooseAll(form);
					WindowParts.Press(form,"butOK_Click");
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeNetProduction(period);
			}
			yield return MakeNetProduction(ToMonth(_dateBefore));
			//With today in it: refused, or by the claim snapshots, as the preference NetProdDetailUseSnapshotToday says
			yield return MakeNetProduction((readData.Now.Date.AddDays(-30),readData.Now.Date));
			(DateTime from,DateTime to) today=(readData.Now.Date,readData.Now.Date);
			yield return MakeCase("today","ODNetProdDetailDaily","NetProductionDetail",ToRequest(today),nameof(FormRpNetProdDetail),(form,dataSet) => {//as it opens
				ChooseAll(form);
				WindowParts.Press(form,"butOK_Click");
			});
		}

		private static IEnumerable<ReadCase> GetGoalCases(ReadData readData) {
			ReadCase MakeGoal((DateTime from,DateTime to) period,string writeOffs) {
				return MakeCase(ToText(period)+", "+writeOffs,DisplayReports.ReportNames.MonthlyProductionGoal,"MonthlyProductionGoal",ToRequest(period),nameof(FormRpProdGoal),(form,dataSet) => {
					WindowParts.Get<RadioButton>(form,"radioWriteoff"+writeOffs).Checked=true;
					ChooseAll(form);
					if(PrefC.HasClinicsEnabled) {
						Check(form,"checkClinicBreakdown",writeOffs=="Claim");
					}
					ChooseDateTexts(form,period);
					WindowParts.Press(form,"butOK_Click");
				});
			}
			//The goal comes from the schedule, so a month with both
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"schedule","SchedDate","ProvNum!=0").Concat(GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C).Take(1)).Distinct()) {
				yield return MakeGoal(period,"Claim");
				yield return MakeGoal(period,"Proc");
			}
			yield return MakeGoal(ToMonth(_dateBefore),"Pay");
		}

		private static IEnumerable<ReadCase> GetWriteOffsCases(ReadData readData) {
			ReadCase MakeWriteOffs((DateTime from,DateTime to) period,string writeOffs) {
				return MakeCase(ToText(period)+", "+writeOffs,"ODWriteoffs","Writeoffs",ToRequest(period),nameof(FormRpWriteoffSheet),(form,dataSet) => {
					ChooseCalendars(form,period);
					ChooseAll(form);
					WindowParts.Get<RadioButton>(form,"radioWriteoff"+writeOffs).Checked=true;
					WindowParts.Press(form,"butOK_Click");
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"claimproc","DateCP","WriteOff>0")) {
				yield return MakeWriteOffs(period,"Pay");
				yield return MakeWriteOffs(period,"Proc");
				yield return MakeWriteOffs(period,"Claim");
			}
			yield return MakeWriteOffs(ToMonth(_dateBefore),"Pay");
		}

		private static IEnumerable<ReadCase> GetByProcedureCases(ReadData readData) {
			ReadCase MakeByProcedure((DateTime from,DateTime to) period,string code) {
				return MakeCase(ToText(period)+", code \""+code+"\"",DisplayReports.ReportNames.ProductionByProcedure,"ProductionByProcedure",ToRequest(period),nameof(FormRpProcSheet),(form,dataSet) => {
					ChooseCalendars(form,period);
					ChooseAll(form);
					WindowParts.Type(form,"textCode",code);
					WindowParts.Press(form,"butOK_Click");
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeByProcedure(period,"");
				yield return MakeByProcedure(period,"D2");
			}
			yield return MakeByProcedure(ToMonth(_dateBefore),"");
		}

		private static IEnumerable<ReadCase> GetHiddenPaySplitsCases(ReadData readData) {
			ReadCase MakeHidden((DateTime from,DateTime to) period) {
				return MakeCase(ToText(period),"ODHiddenPaySplits","HiddenPaySplits",ToRequest(period),nameof(FormRpHiddenPaySplits),(form,dataSet) => {//everybody and every type as it opens
					ChooseRange(form,"odDateRangePicker",period);
					WindowParts.Press(form,"ButOK_Click");
				});
			}
			yield return MakeHidden((new DateTime(2000,1,1),readData.Now.Date));
			yield return MakeHidden(ToMonth(_dateBefore));
		}
		#endregion The cases, a page each

		#region The cases, a list each
		private static IEnumerable<ReadCase> GetOutstandingCases(ReadData readData) {
			ReadCase MakeOutstanding(string name,string carrier,Action<Form>? actionChoose) {
				return MakeCase(name,DisplayReports.ReportNames.OutstandingInsClaims,"OutstandingInsClaims",new ReportRunRequest { DateTo=DateOnly.FromDateTime(readData.Now.Date) },nameof(FormRpOutstandingIns),(form,dataSet) => {
					if(actionChoose!=null) {
						actionChoose(form);
						WindowParts.Type(form,"textCarrier",carrier);
						WindowParts.Press(form,"butRefresh_Click");
					}
					dataSet.Tables.Add(MakeGridTable(form));
					dataSet.Tables.Add(MakeTexts(form,"textBox1","labelClaimCount"));
				});
			}
			void ChooseUntilToday(Form form) {
				ChooseAllClinics(form,"comboClinics");//as it opens it is the one that the user works in
				WindowParts.Get<OpenPmsDental.UI.TabControl>(form,"tabControlDate").SelectedTab=WindowParts.Get<OpenPmsDental.UI.TabPage>(form,"tabDateRange");
				WindowParts.Get<ODDateRangePicker>(form,"dateRangePicker").SetDateTimeTo(readData.Now.Date);
			}
			yield return MakeOutstanding("as it opens","",null);
			yield return MakeOutstanding("until today, also what a tracking status hides","",form => {
				ChooseUntilToday(form);
				Check(form,"checkIgnoreCustom",true);
			});
			yield return MakeOutstanding("until today, carriers with \"a\"","a",form => {
				ChooseUntilToday(form);
				Check(form,"checkIgnoreCustom",false);
			});
		}

		private static IEnumerable<ReadCase> GetProceduresCases(ReadData readData) {
			ReadCase MakeProcedures((DateTime from,DateTime to) period,string code) {
				return MakeCase(ToText(period)+", code \""+code+"\"",DisplayReports.ReportNames.ProceduresIndividual,"Procedures",ToRequest(period),nameof(FormRpProcedures),(form,dataSet) => {
					ChooseRange(form,"dateRangePicker",period);
					ChooseAllClinics(form,"comboClinics");
					WindowParts.Type(form,"textCode",code);
					WindowParts.Press(form,"butRefresh_Click");
					dataSet.Tables.Add(MakeGridTable(form));
					dataSet.Tables.Add(MakeTexts(form,"labelTotal"));
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeProcedures(period,"");
				yield return MakeProcedures(period,"D2");
			}
			yield return MakeProcedures(ToMonth(_dateBefore),"");
		}

		private static IEnumerable<ReadCase> GetOverpaidCases(ReadData readData) {
			ReadCase MakeOverpaid((DateTime from,DateTime to) period,bool isWithoutInsuranceLeftOut,long patNum=0) {
				return MakeCase(ToText(period)+(isWithoutInsuranceLeftOut ? ", what has no insurance left out" : "")+(patNum>0 ? ", PatNum "+patNum.ToString(CultureInfo.InvariantCulture) : ""),DisplayReports.ReportNames.ODProcOverpaid,"ProcOverpaid",ToRequest(period),nameof(FormRpProcOverpaid),(form,dataSet) => {
					ChooseRange(form,"dateRangePicker",period);
					ChooseAllClinics(form,"comboBoxMultiClinics");
					Check(form,"checkExcludeOverpaidWithIns",isWithoutInsuranceLeftOut);
					if(patNum>0) {
						long patNumBefore=FormOpenDental.PatNumCur;
						FormOpenDental.PatNumCur=patNum;//the patient who is open in the program
						try {
							WindowParts.Press(form,"butCurrent_Click");
						}
						finally {
							FormOpenDental.PatNumCur=patNumBefore;
						}
					}
					WindowParts.Press(form,"butRefresh_Click");
					dataSet.Tables.Add(MakeGridTable(form));
				});
			}
			(DateTime from,DateTime to) all=(new DateTime(2000,1,1),readData.Now.Date);
			yield return MakeOverpaid(all,false);
			yield return MakeOverpaid(all,true);
			foreach(long patNum in readData.GetNums("SELECT DISTINCT procedurelog.PatNum FROM procedurelog INNER JOIN patient ON patient.PatNum=procedurelog.PatNum INNER JOIN claimproc ON claimproc.ProcNum=procedurelog.ProcNum "
				+"WHERE ProcStatus="+(int)ProcStat.C+" AND claimproc.Status="+(int)ClaimProcStatus.Received+" AND InsPayAmt+WriteOff>ProcFee ORDER BY procedurelog.PatNum LIMIT 2"))
			{
				yield return MakeOverpaid(all,false,patNum);
			}
			yield return MakeOverpaid(ToMonth(_dateBefore),false);
		}

		private static IEnumerable<ReadCase> GetIncompleteNotesCases(ReadData readData) {
			ReadCase MakeIncompleteNotes((DateTime from,DateTime to) period,string radio,bool isAllWithoutNotes) {
				return MakeCase(ToText(period)+", "+radio+(isAllWithoutNotes ? ", all without a note" : ""),DisplayReports.ReportNames.IncompleteProcNotes,"IncompleteProcNotes",ToRequest(period),nameof(FormRpProcNote),(form,dataSet) => {
					ChooseRange(form,"dateRangePicker",period);
					ChooseAllClinics(form,"comboClinics");
					WindowParts.Get<RadioButton>(form,radio).Checked=true;
					Check(form,"checkAllNoNotes",isAllWithoutNotes);
					Check(form,"checkNoNotes",true);
					Check(form,"checkUnsignedNote",true);
					WindowParts.Press(form,"butRefresh_Click");
					dataSet.Tables.Add(MakeGridTable(form,"gridMain",x => x.Tag?.ToString()??"","IncompleteProcNotes"));
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C).Take(1)) {
				yield return MakeIncompleteNotes(period,"radioProc",false);
				yield return MakeIncompleteNotes(period,"radioPatient",false);
				yield return MakeIncompleteNotes(period,"radioProcDate",true);
			}
			yield return MakeIncompleteNotes(ToMonth(_dateBefore),"radioProc",true);
		}

		private static IEnumerable<ReadCase> GetUncollectedCases(ReadData readData) {
			ReadCase MakeUncollected((DateTime from,DateTime to) period,bool isWithPrior) {
				return MakeCase(ToText(period)+(isWithPrior ? ", with prior ones" : ""),DisplayReports.ReportNames.PatPortionUncollected,"PatPortionUncollected",ToRequest(period),nameof(FormRpPatPortionUncollected),(form,dataSet) => {
					ChooseRange(form,"odDateRangePicker",period);
					ChooseAllClinics(form,"comboBoxClinicPicker");
					Check(form,"checkShowPrior",isWithPrior);
					WindowParts.Press(form,"butRefresh_Click");
					dataSet.Tables.Add(MakeGridTable(form,"gridOD",x => ((DataRow)x.Tag)["PatNum"].ToString()!,"PatPortionUncollected"));
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeUncollected(period,false);
				yield return MakeUncollected((period.to,period.to),true);
			}
			yield return MakeUncollected(ToMonth(_dateBefore),false);
		}

		///<summary>OK in the window would print the slips. What the report answers is which appointments of the day have one, in their order; the slip itself is made from the appointment, not from the answer.</summary>
		private static IEnumerable<ReadCase> GetRoutingCases(ReadData readData) {
			ReadCase MakeRouting(DateTime date,params long[] arrayProvNums) {
				return MakeCase(ToText(date)+(arrayProvNums.Length==0 ? "" : ", one provider"),"ODRoutingSlips","RoutingSlips",new ReportRunRequest { AsOf=DateOnly.FromDateTime(date) },nameof(FormRpRouting),(form,dataSet) => {
					MethodInfo methodInfo=typeof(FormRpRouting).GetMethod("GetAptNums",BindingFlags.Static|BindingFlags.NonPublic)??throw new MissingMethodException(nameof(FormRpRouting),"GetAptNums");
					List<long> listClinicNums=PrefC.HasClinicsEnabled ? Clinics.GetClinicNumsOfAll(Security.CurUser) : new List<long>();//as OK does with All
					List<long>? listAptNums=(List<long>?)methodInfo.Invoke(null,new object?[] { date,arrayProvNums.ToList(),listClinicNums,null });
					DataTable table=new DataTable("Appointments");
					table.Columns.Add("AptNum",typeof(long));
					listAptNums?.ForEach(x => table.Rows.Add(x));
					dataSet.Tables.Add(table);
				});
			}
			foreach(DateTime date in readData.GetDates("SELECT DATE(AptDateTime) FROM appointment WHERE AptDateTime>'1900-01-01' AND AptStatus IN ("+(int)ApptStatus.Scheduled+","+(int)ApptStatus.Complete+") GROUP BY 1 ORDER BY COUNT(*) DESC,1 DESC LIMIT 3")) {
				yield return MakeRouting(date);
			}
			foreach((DateTime date,long provNum) in readData.GetNums("SELECT ProvNum FROM appointment WHERE AptDateTime>'1900-01-01' AND AptStatus IN ("+(int)ApptStatus.Scheduled+","+(int)ApptStatus.Complete+") GROUP BY ProvNum ORDER BY COUNT(*) DESC,ProvNum LIMIT 1")
				.SelectMany(provNum => readData.GetDates("SELECT DATE(AptDateTime) FROM appointment WHERE ProvNum="+POut.Long(provNum)+" AND AptDateTime>'1900-01-01' AND AptStatus IN ("+(int)ApptStatus.Scheduled+","+(int)ApptStatus.Complete
					+") GROUP BY 1 ORDER BY COUNT(*) DESC,1 DESC LIMIT 1").Select(date => (date,provNum))))
			{
				yield return MakeRouting(date,provNum);
			}
			yield return MakeRouting(_dateBefore);
		}
		#endregion The cases, a list each

		#region The windows' controls
		private static string ToText(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static void ChooseCalendars(Form form,(DateTime from,DateTime to) period) {
			WindowParts.Get<MonthCalendarOD>(form,"date1").SelectionStart=period.from;
			WindowParts.Get<MonthCalendarOD>(form,"date2").SelectionStart=period.to;
		}

		private static void ChooseDateTexts(Form form,(DateTime from,DateTime to) period) {
			WindowParts.Get<Control>(form,"textDateFrom").Text=period.from.ToShortDateString();
			WindowParts.Get<Control>(form,"textDateTo").Text=period.to.ToShortDateString();
		}

		private static void ChoosePickers(Form form,(DateTime from,DateTime to) period) {
			WindowParts.Get<DateTimePicker>(form,"dtPickerFrom").Value=period.from;
			WindowParts.Get<DateTimePicker>(form,"dtPickerTo").Value=period.to;
		}

		private static void ChooseRange(Form form,string picker,(DateTime from,DateTime to) period) {
			ODDateRangePicker odDateRangePicker=WindowParts.Get<ODDateRangePicker>(form,picker);
			odDateRangePicker.SetDateTimeFrom(period.from);
			odDateRangePicker.SetDateTimeTo(period.to);
		}

		private static void ChooseAllClinics(Form form,string combo) {
			if(PrefC.HasClinicsEnabled) {
				WindowParts.Get<ComboBoxClinicPicker>(form,combo).IsAllSelected=true;
			}
		}

		private static DataTable MakeTexts(Form form,params string[] arrayControls) {
			DataTable table=MakeBeside("Texts","Text");
			foreach(string control in arrayControls) {
				table.Rows.Add(control+": "+WindowParts.Get<Control>(form,control).Text);
			}
			return table;
		}
		#endregion The windows' controls
	}
}
