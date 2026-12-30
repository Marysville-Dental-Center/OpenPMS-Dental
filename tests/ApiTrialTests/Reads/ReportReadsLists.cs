// READS-G10: the standard reports of the group 3 (RD-8, docs/port-notes/READS-REPORTS.md): the monthly ones, the lists and those of accounting, read as ReportReads.cs reads the first three. Those whose window
// shows a list are compared by the list, the others by the page and the file.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;

namespace ApiTrialTests.Reads {
	public static partial class ReportReads {
		///<summary>One opening of a report's window: its name, what a user without the permission asks the service instead, and what is chosen before OK or Refresh.</summary>
		private sealed class Choice {
			public string Name { get; }
			public ReportRunRequest ReportRunRequest { get; }
			public Action<Form> Choose { get; }

			public Choice(string name,ReportRunRequest reportRunRequest,Action<Form> choose) {
				Name=name;
				ReportRunRequest=reportRunRequest;
				Choose=choose;
			}
		}

		private static IEnumerable<ReadTrial> GetLists() {
			yield return MakePage("Report, Capitation","ODCapitation","Capitation",nameof(FormRpCapitation),GetCapitation);
			yield return MakePage("Report, Finance Charges","ODFinanceCharge","FinanceCharge",nameof(FormRpFinanceCharge),GetFinanceCharges);
			yield return MakePage("Report, PPO Write-offs","ODPPOWriteoffs","PPOWriteoffs",nameof(FormRpPPOwriteoffs),GetPPOWriteOffs);
			yield return MakePage("Report, Insurance Overpaid","ODInsuranceOverpaid","InsuranceOverpaid",nameof(FormRpInsOverpaid),GetInsuranceOverpaid);
			yield return MakePage("Report, Payment Plans","ODPaymentPlans","PaymentPlans",nameof(FormRpPayPlans),GetPaymentPlans);
			yield return MakePage("Report, Receivables Breakdown","ODReceivablesBreakdown","ReceivablesBreakdown",nameof(FormRpReceivablesBreakdown),GetReceivables);
			yield return MakePage("Report, Unearned Income, accounts","ODUnearnedIncome","UnearnedIncome",nameof(FormRpUnearnedIncome),GetUnearnedAccounts,"butUnearnedAcctOk_Click");
			yield return MakePage("Report, Unearned Income, allocation","ODUnearnedIncome","UnearnedIncome",nameof(FormRpUnearnedIncome),GetUnearnedAllocation,"butUnearnedAllocationOK_Click");
			yield return MakePage("Report, Unearned Income, line items","ODUnearnedIncome","UnearnedIncome",nameof(FormRpUnearnedIncome),GetUnearnedLineItems,"butLineItemOK_Click");
			yield return MakePage("Report, Unearned Income, net","ODUnearnedIncome","UnearnedIncome",nameof(FormRpUnearnedIncome),GetUnearnedNet,"butNetUnearnedOK_Click");
			yield return MakePage("Report, Insurance Aging",DisplayReports.ReportNames.InsAging,"InsuranceAging",nameof(FormRpInsAging),GetInsuranceAging);
			yield return MakePage("Report, Presented Treatment Production","ODPresentedTreatmentProd","PresentedTreatmentProd",nameof(FormRpPresentedTreatmentProduction),x => GetPresented(x,"radioDetailed","radioTotals"));
			yield return MakePage("Report, Treatment Presentation Statistics","ODTreatmentPresentationStats","TreatmentPresentationStats",nameof(FormRpTreatPlanPresentationStatistics),
				x => GetPresented(x,"radioGross","radioNet"));
			yield return MakePage("Report, Active Patients","ODActivePatients","ActivePatients",nameof(FormRpActivePatients),GetActivePatients);
			yield return MakePage("Report, Appointments","ODAppointments","Appointments",nameof(FormRpAppointments),GetAppointments);
			yield return MakePage("Report, Birthdays","ODBirthdays","Birthdays",nameof(FormRpBirthday),GetBirthdays,"butReport_Click");
			yield return MakePage("Report, Broken Appointments","ODBrokenAppointments","BrokenAppointments",nameof(FormRpBrokenAppointments),GetBrokenAppointments);
			yield return MakePage("Report, Insurance Plans","ODInsurancePlans","InsurancePlans",nameof(FormRpInsCo),GetInsurancePlans);
			yield return MakePage("Report, New Patients","ODNewPatients","NewPatients",nameof(FormRpNewPatients),GetNewPatients);
			yield return MakePage("Report, Prescriptions","ODPrescriptions","Prescriptions",nameof(FormRpPrescriptions),GetPrescriptions);
			yield return MakePage("Report, Discount Plans","ODDiscountPlan","DiscountPlan",nameof(FormRpDiscountPlan),GetDiscountPlans);
			yield return MakePage("Report, Procedure Codes","ODProcedureCodes","ProcedureCodes",nameof(FormRpProcCodes),GetProcedureCodes);
			yield return MakePage("Report, Referral Analysis","ODReferralAnalysis","ReferralAnalysis",nameof(FormRpReferralAnalysis),GetReferralAnalysis);
			yield return MakeList("Report, Claims Not Sent",DisplayReports.ReportNames.ClaimsNotSent,"ClaimsNotSent",nameof(FormRpClaimNotSent),GetClaimsNotSent);
			yield return MakeList("Report, Procedures Not Billed",DisplayReports.ReportNames.ProcNotBilledIns,"ProcsNotBilled",nameof(FormRpProcNotBilledIns),GetProceduresNotBilled);
			yield return MakeList("Report, Payment Plans Overcharged",DisplayReports.ReportNames.DPPOvercharged,"DynamicPayPlanOvercharged",nameof(FormRpDPPOvercharged),GetPlansOvercharged);
			yield return MakeList("Report, Insurance Pending Supplementals",DisplayReports.ReportNames.InsPendingSupplementals,"InsPendingSupplementals",nameof(FormRpInsPendingSupplementals),GetPendingSupplementals);
			yield return MakeList("Report, Custom Aging",DisplayReports.ReportNames.CustomAging,"CustomAging",nameof(FormRpCustomAging),GetCustomAging,"gridMain","gridTotals");
			yield return MakeList("Report, Insurance Payment Plans Past Due","ODInsurancePayPlansPastDue","InsurancePayPlansPastDue",nameof(FormRpInsPayPlansPastDue),GetPlansPastDue);
			yield return MakeList("Report, Treatment Finder",DisplayReports.ReportNames.TreatmentFinder,"TreatmentFinder",nameof(FormRpTreatmentFinder),GetTreatmentFinder);
		}

		#region What a report is made of
		///<summary>A report whose window has the choices, and whose page is compared.</summary>
		private static ReadTrial MakePage(string title,string internalName,string report,string window,Func<ReadData,IEnumerable<Choice>> funcChoices,string button="butOK_Click") {
			return Make(title,readData => funcChoices(readData).Select(x => MakeCase(x.Name,internalName,report,x.ReportRunRequest,window,(form,dataSet) => {
				x.Choose(form);
				WindowParts.Press(form,button);
			})));
		}

		///<summary>A report whose window shows the list itself. Refresh, where there is one, is pressed by the choice.</summary>
		private static ReadTrial MakeList(string title,string internalName,string report,string window,Func<ReadData,IEnumerable<Choice>> funcChoices,params string[] arrayGrids) {
			return Make(title,readData => funcChoices(readData).Select(x => MakeCase(x.Name,internalName,report,x.ReportRunRequest,window,(form,dataSet) => {
				x.Choose(form);
				foreach(string grid in arrayGrids.Length==0 ? new[] { "gridMain" } : arrayGrids) {
					DataTable table=MakeGridTable(form,grid);
					table.TableName=grid;
					dataSet.Tables.Add(table);
				}
			})));
		}

		///<summary>Ticks each of the "All" boxes that this user can tick. In a practice without clinics the window has none for them.</summary>
		private static void CheckAll(Form form,params string[] arrayBoxes) {
			foreach(string box in arrayBoxes) {
				OpenPmsDental.UI.CheckBox checkBox=WindowParts.Get<OpenPmsDental.UI.CheckBox>(form,box);
				if(checkBox.Enabled && (PrefC.HasClinicsEnabled || !box.Contains("Clin",StringComparison.Ordinal))) {
					checkBox.Checked=true;
				}
			}
		}

		private static void ChooseRadio(Form form,params string[] arrayRadios) {
			foreach(string radio in arrayRadios) {
				WindowParts.Get<RadioButton>(form,radio).Checked=true;
			}
		}

		private static void ChooseDays(Form form,string calendarFrom,string calendarTo,(DateTime from,DateTime to) period) {
			WindowParts.Get<MonthCalendarOD>(form,calendarFrom).SelectionStart=period.from;
			WindowParts.Get<MonthCalendarOD>(form,calendarTo).SelectionStart=period.to;
		}

		private static void SetText(Form form,string control,string text) {
			WindowParts.Get<Control>(form,control).Text=text;
		}

		///<summary>The months with the most rows, and one in which there was nothing.</summary>
		private static IEnumerable<(DateTime from,DateTime to)> GetMonthsAndNone(ReadData readData,string table,string column,string where="TRUE") {
			return GetMonths(readData,table,column,where).Append(ToMonth(_dateBefore));
		}

		private static Choice MakeChoice((DateTime from,DateTime to) period,string choice,Action<Form> actionChoose) {
			return new Choice(ToText(period)+(choice=="" ? "" : ", "+choice),ToRequest(period),actionChoose);
		}

		///<summary>What most rows have there, or a blank text when there is none.</summary>
		private static string GetUsual(string command) {
			using DataTable table=new DataConnection().GetTable(command);
			return table.Rows.Count==0 ? "" : Convert.ToString(table.Rows[0][0],CultureInfo.InvariantCulture)??"";
		}
		#endregion What a report is made of

		#region Monthly
		private static IEnumerable<Choice> GetCapitation(ReadData readData) {
			string carrier=GetUsual("SELECT carrier.CarrierName FROM claimproc INNER JOIN insplan ON insplan.PlanNum=claimproc.PlanNum INNER JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum "
				+"WHERE insplan.PlanType='c' GROUP BY carrier.CarrierName ORDER BY COUNT(*) DESC,carrier.CarrierName LIMIT 1");
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"claimproc","ProcDate","Status IN("+(int)ClaimProcStatus.CapComplete+","+(int)ClaimProcStatus.CapClaim+")")) {
				yield return MakeChoice(period,"one carrier",form => {
					SetText(form,"textDateStart",period.from.ToShortDateString());
					SetText(form,"textDateEnd",period.to.ToShortDateString());
					SetText(form,"textCarrier",carrier);
				});
			}
		}

		private static IEnumerable<Choice> GetFinanceCharges(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"adjustment","AdjDate","AdjType="+PrefC.GetLong(PrefName.FinanceChargeAdjustmentType))) {
				yield return MakeChoice(period,"",form => {
					ChooseDateTexts(form,period);
					CheckAll(form,"checkAllProv","checkAllBilling");
				});
			}
		}

		private static IEnumerable<Choice> GetPPOWriteOffs(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"claimproc","ProcDate","WriteOff>0")) {
				foreach((string radioDay,string radioKind) in new[] { ("radioWriteoffInsPayDate","radioIndividual"),("radioWriteoffProcDate","radioGroup"),("radioWriteoffClaimDate","radioIndividual") }) {
					yield return MakeChoice(period,radioDay+", "+radioKind,form => {
						ChooseDays(form,"date1","date2",period);
						ChooseRadio(form,radioDay,radioKind);
					});
				}
			}
		}

		private static IEnumerable<Choice> GetInsuranceOverpaid(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				foreach(string radio in new[] { "radioGroupByProc","radioGroupByPat" }) {
					yield return MakeChoice(period,radio,form => {
						ChooseDays(form,"dateStart","dateEnd",period);
						CheckAll(form,"checkAllClin");
						ChooseRadio(form,radio);
					});
				}
			}
		}

		private static IEnumerable<Choice> GetPaymentPlans(ReadData readData) {
			Choice MakePlans((DateTime from,DateTime to)? period,string radio,bool hasFamilyBalance) {
				return new Choice((period==null ? "every date" : ToText(period.Value))+", "+radio+(hasFamilyBalance ? ", with the family's balance" : ""),period==null ? new ReportRunRequest() : ToRequest(period.Value),form => {
					Check(form,"checkHasDateRange",period!=null);
					if(period!=null) {
						WindowParts.Get<DateTimePicker>(form,"dateStart").Value=period.Value.from;
						WindowParts.Get<DateTimePicker>(form,"dateEnd").Value=period.Value.to;
					}
					CheckAll(form,"checkAllProv","checkAllClin");
					Check(form,"checkShowFamilyBalance",hasFamilyBalance);
					ChooseRadio(form,radio);
				});
			}
			yield return MakePlans(null,"radioBoth",true);
			yield return MakePlans(null,"radioPatient",false);
			yield return MakePlans(null,"radioInsurance",false);
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"payplan","PayPlanDate")) {
				yield return MakePlans(period,"radioBoth",false);
			}
		}

		private static IEnumerable<Choice> GetReceivables(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				foreach(string radio in new[] { "radioWriteoffPay","radioWriteoffProc" }) {
					yield return new Choice("as of "+ToText(period.to)+", "+radio,new ReportRunRequest { AsOf=DateOnly.FromDateTime(period.to) },form => {
						WindowParts.Get<MonthCalendarOD>(form,"date1").SelectionStart=period.to;
						ChooseRadio(form,radio);
					});
				}
			}
		}

		private static IEnumerable<Choice> GetUnearnedAccounts(ReadData readData) {
			yield return new Choice("every clinic",new ReportRunRequest(),form => CheckAll(form,"checkUnearnedAcctAllClins"));
		}

		private static IEnumerable<Choice> GetUnearnedAllocation(ReadData readData) {
			foreach(bool hasProvider in new[] { false,true }) {
				yield return new Choice("everything"+(hasProvider ? ", with the provider" : ""),new ReportRunRequest(),form => {
					CheckAll(form,"checkUnearnedAllocationAllTypes","checkUnearnedAllocationAllProvs","checkUnearnedAllocationAllClins");
					Check(form,"checkUnearnedAllocationShowProv",hasProvider);
				});
			}
		}

		private static IEnumerable<Choice> GetUnearnedLineItems(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"paysplit","DatePay","UnearnedType<>0")) {
				foreach(bool hasProvider in new[] { false,true }) {
					yield return MakeChoice(period,hasProvider ? "with the provider" : "",form => {
						ChooseDays(form,"dateLineItemFrom","dateLineItemTo",period);
						CheckAll(form,"checkLineItemAllClins");
						Check(form,"checkLineItemShowProv",hasProvider);
					});
				}
			}
		}

		private static IEnumerable<Choice> GetUnearnedNet(ReadData readData) {
			yield return new Choice("everything",new ReportRunRequest(),form => CheckAll(form,"checkNetUnearnedAllTypes","checkNetUnearnedAllProvs","checkNetUnearnedAllClins"));
		}

		private static IEnumerable<Choice> GetInsuranceAging(ReadData readData) {
			string carrier=GetUsual("SELECT carrier.CarrierName FROM claimproc INNER JOIN insplan ON insplan.PlanNum=claimproc.PlanNum INNER JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum "
				+"WHERE claimproc.Status="+(int)ClaimProcStatus.NotReceived+" GROUP BY carrier.CarrierName ORDER BY COUNT(*) DESC,carrier.CarrierName LIMIT 1");
			Choice MakeAging(DateTime date,string radioGroup,string radioAge,string carrierName) {
				return new Choice("as of "+ToText(date)+", "+radioGroup+", "+radioAge+(carrierName=="" ? "" : ", claims of one carrier"),new ReportRunRequest { AsOf=DateOnly.FromDateTime(date) },form => {
					SetText(form,"textDate",date.ToShortDateString());
					CheckAll(form,"checkProvAll","checkBillTypesAll","checkAllClin");
					ChooseRadio(form,radioAge,radioGroup);
					Check(form,"checkOnlyShowPatsOutstandingClaims",carrierName!="");
					SetText(form,"textCarrier",carrierName);
				});
			}
			DateTime dateToday=readData.Now.Date;
			yield return MakeAging(dateToday,"radioGroupByFam","radioAny","");
			yield return MakeAging(dateToday,"radioGroupByPat","radio90","");
			yield return MakeAging(dateToday,"radioGroupByFam","radioAny",carrier);
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeAging(period.to,"radioGroupByPat","radioAny","");
			}
		}

		private static IEnumerable<Choice> GetPresented(ReadData readData,string radioOne,string radioOther) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog INNER JOIN proctp ON proctp.ProcNumOrig=procedurelog.ProcNum INNER JOIN treatplan ON treatplan.TreatPlanNum=proctp.TreatPlanNum",
				"procedurelog.ProcDate","treatplan.TPStatus="+(int)TreatPlanStatus.Saved+" AND procedurelog.ProcStatus="+(int)ProcStat.C)) {
				foreach((string radioUser,string radioWhich,string radio) in new[] { ("radioPresenter","radioFirstPresented",radioOne),("radioEntryUser","radioLastPresented",radioOther) }) {
					yield return MakeChoice(period,radioUser+", "+radioWhich+", "+radio,form => {
						ChooseDays(form,"date1","date2",period);
						CheckAll(form,"checkAllUsers","checkAllClinics");
						ChooseRadio(form,radioUser,radioWhich,radio);
					});
				}
			}
		}
		#endregion Monthly

		#region Lists on a page
		private static IEnumerable<Choice> GetActivePatients(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeChoice(period,"",form => {
					ChooseDays(form,"dateStart","dateEnd",period);
					CheckAll(form,"checkAllProv","checkAllBilling","checkAllClin");
				});
				yield return MakeChoice(period,"the first status only",form => {
					ChooseDays(form,"dateStart","dateEnd",period);
					CheckAll(form,"checkAllProv","checkAllBilling","checkAllClin");
					Check(form,"checkAllPatStatus",false);
					OpenPmsDental.UI.ListBox listPatientStatuses=WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listPatientStatuses");
					listPatientStatuses.ClearSelected();
					listPatientStatuses.SetSelected(0);
				});
			}
		}

		private static IEnumerable<Choice> GetAppointments(ReadData readData) {
			foreach((string radio,string column) in new[] { ("radioAptDate","AptDateTime"),("radioDateAptCreated","SecDateTEntry") }) {
				foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"appointment",column)) {
					yield return MakeChoice(period,radio,form => {
						ChooseDateTexts(form,period);
						CheckAll(form,"checkAllProvs","checkAllClinics");
						ChooseRadio(form,radio);
					});
				}
			}
		}

		///<summary>The two months with the most birthdays, of this year, and the turn of the year.</summary>
		private static IEnumerable<Choice> GetBirthdays(ReadData readData) {
			Choice MakeBirthdays((DateTime from,DateTime to) period) {
				return MakeChoice(period,"",form => {
					SetText(form,"validDateFrom",period.from.ToShortDateString());
					SetText(form,"validDateTo",period.to.ToShortDateString());
				});
			}
			int year=readData.Now.Year;
			foreach(long month in readData.GetNums("SELECT MONTH(Birthdate) FROM patient WHERE Birthdate>'1880-01-01' AND PatStatus=0 GROUP BY 1 ORDER BY COUNT(*) DESC,1 LIMIT 2")) {
				yield return MakeBirthdays(ToMonth(new DateTime(year,(int)month,1)));
			}
			yield return MakeBirthdays((new DateTime(year,12,15),new DateTime(year+1,1,15)));
		}

		private static IEnumerable<Choice> GetBrokenAppointments(ReadData readData) {
			foreach((string radio,string table,string column,string where) in new[] { ("radioProcs","procedurelog","ProcDate","CodeNum IN(SELECT CodeNum FROM procedurecode WHERE ProcCode IN('D9986','D9987'))"),
				("radioAdj","adjustment","AdjDate","TRUE"),("radioAptStatus","appointment","AptDateTime","AptStatus="+(int)ApptStatus.Broken) })
			{
				foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,table,column,where)) {
					yield return MakeChoice(period,radio,form => {
						ChooseDays(form,"dateStart","dateEnd",period);
						CheckAll(form,"checkAllProvs","checkAllClinics");
						ChooseRadio(form,radio);
						if(radio=="radioAdj") {
							WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listOptions").SetAll(true);
						}
					});
				}
			}
		}

		private static IEnumerable<Choice> GetInsurancePlans(ReadData readData) {
			string carrier=GetUsual("SELECT carrier.CarrierName FROM inssub INNER JOIN insplan ON insplan.PlanNum=inssub.PlanNum INNER JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum "
				+"GROUP BY carrier.CarrierName ORDER BY COUNT(*) DESC,carrier.CarrierName LIMIT 1");
			foreach((string name,string text) in new[] { ("every carrier",""),("one carrier",carrier),("carriers with \"zz\"","zz") }) {
				yield return new Choice(name,new ReportRunRequest(),form => SetText(form,"textBoxCarrier",text));
			}
		}

		private static IEnumerable<Choice> GetNewPatients(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"(SELECT MIN(ProcDate) AS DateFirst FROM procedurelog WHERE ProcStatus="+(int)ProcStat.C+" GROUP BY PatNum) firstproc","DateFirst")) {
				foreach(bool isWithAddress in new[] { false,true }) {
					yield return MakeChoice(period,isWithAddress ? "with the address, only with production" : "",form => {
						ChooseDateTexts(form,period);
						Check(form,"checkAddress",isWithAddress);
						Check(form,"checkProd",isWithAddress);
					});
				}
			}
		}

		private static IEnumerable<Choice> GetPrescriptions(ReadData readData) {
			string lName=GetUsual("SELECT patient.LName FROM rxpat INNER JOIN patient ON patient.PatNum=rxpat.PatNum GROUP BY patient.LName ORDER BY COUNT(*) DESC,patient.LName LIMIT 1");
			string drug=GetUsual("SELECT Drug FROM rxpat GROUP BY Drug ORDER BY COUNT(*) DESC,Drug LIMIT 1");
			foreach((string name,string radio,string text) in new[] { ("one last name","radioPatient",lName),("one drug","radioDrug",drug),("drugs with \"zz\"","radioDrug","zz") }) {
				yield return new Choice(name,new ReportRunRequest(),form => {
					ChooseRadio(form,radio);
					SetText(form,"textBoxInput",text);
				});
			}
		}

		private static IEnumerable<Choice> GetDiscountPlans(ReadData readData) {
			foreach((string name,string text) in new[] { ("every plan",""),("plans with \"zz\"","zz") }) {
				yield return new Choice(name,new ReportRunRequest(),form => SetText(form,"textDescription",text));
			}
		}

		private static IEnumerable<Choice> GetProcedureCodes(ReadData readData) {
			foreach(long feeSchedNum in readData.GetNums("SELECT FeeSched FROM fee WHERE ClinicNum=0 AND ProvNum=0 GROUP BY FeeSched ORDER BY COUNT(*) DESC,FeeSched").Where(x => !FeeScheds.GetIsHidden(x)).Take(1)) {
				foreach((bool isByCategory,bool isWithBlank) in new[] { (false,false),(true,true) }) {
					yield return new Choice((isByCategory ? "by category" : "by code")+(isWithBlank ? ", also without a fee" : ""),new ReportRunRequest(),form => {
						OpenPmsDental.UI.ListBox listBoxFeeSched=WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listBoxFeeSched");
						listBoxFeeSched.SelectedIndex=Enumerable.Range(0,listBoxFeeSched.Items.Count).First(x => ((FeeSched)listBoxFeeSched.Items.GetObjectAt(x)).FeeSchedNum==feeSchedNum);
						ChooseRadio(form,isByCategory ? "radioCategories" : "radioCode");
						Check(form,"checkShowBlankFees",isWithBlank);
					});
				}
			}
		}

		private static IEnumerable<Choice> GetReferralAnalysis(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"refattach INNER JOIN procedurelog ON procedurelog.PatNum=refattach.PatNum","procedurelog.ProcDate","refattach.RefType="+(int)ReferralType.RefFrom
				+" AND procedurelog.ProcStatus="+(int)ProcStat.C)) {
				foreach(bool isWithAddress in new[] { false,true }) {
					yield return MakeChoice(period,isWithAddress ? "with the address, new patients only" : "",form => {
						ChooseDateTexts(form,period);
						Check(form,"checkAddress",isWithAddress);
						Check(form,"checkLandscape",isWithAddress);
						Check(form,"checkNewPat",isWithAddress);
					});
				}
			}
		}
		#endregion Lists on a page

		#region Lists in the window
		private static IEnumerable<Choice> GetClaimsNotSent(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"claim","DateService","ClaimStatus IN('U','H','W','I')")) {
				yield return MakeChoice(period,"every clinic",form => {
					ChooseRange(form,"odDateRangePicker",period);
					ChooseAllClinics(form,"comboClinicMulti");
					WindowParts.Press(form,"butRefresh_Click");
				});
			}
		}

		private static IEnumerable<Choice> GetProceduresNotBilled(ReadData readData) {
			string code=GetUsual("SELECT procedurecode.ProcCode FROM procedurelog INNER JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum WHERE procedurelog.ProcStatus="+(int)ProcStat.C
				+" GROUP BY procedurecode.ProcCode ORDER BY COUNT(*) DESC,procedurecode.ProcCode LIMIT 1");
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog INNER JOIN claimproc ON claimproc.ProcNum=procedurelog.ProcNum","procedurelog.ProcDate","procedurelog.ProcStatus="+(int)ProcStat.C
				+" AND claimproc.Status="+(int)ClaimProcStatus.Estimate)) {
				foreach((int before,string box) in new[] { (0,""),(1,"checkOnlyProcCodes"),(1,"checkExcludeProcCodes") }) {
					yield return MakeChoice(period,before==0 ? "" : "also before the insurance, "+box,form => {
						ChooseRange(form,"dateRangePicker",period);
						ChooseAllClinics(form,"comboClinics");
						WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listBoxShowProcsBeforeIns").SetSelected(before);
						if(box!="") {
							SetText(form,"textProcedureCodes",code);
							Check(form,box,true);
						}
						WindowParts.Press(form,"butRefresh_Click");
					});
				}
			}
		}

		private static IEnumerable<Choice> GetPlansOvercharged(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"payplancharge INNER JOIN payplan ON payplan.PayPlanNum=payplancharge.PayPlanNum","payplancharge.ChargeDate","payplan.IsDynamic=1")) {
				yield return MakeChoice(period,"every clinic",form => {
					ChooseRange(form,"dateRangePicker",period);
					ChooseAllClinics(form,"comboBoxMultiClinics");
					WindowParts.Press(form,"butRefresh_Click");
				});
			}
		}

		private static IEnumerable<Choice> GetPendingSupplementals(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"claimproc INNER JOIN claim ON claim.ClaimNum=claimproc.ClaimNum","claimproc.ProcDate","claimproc.IsOverpay=1")) {
				yield return MakeChoice(period,"every clinic",form => {
					ChooseRange(form,"dateRangePicker",period);
					ChooseAllClinics(form,"comboClinics");
					WindowParts.Press(form,"butRefresh_Click");
				});
			}
		}

		private static IEnumerable<Choice> GetCustomAging(ReadData readData) {
			foreach((string radioFamily,string radioCredits,bool isAgeCredits) in new[] { ("radioGroupByFam","radioIncludeNeg",false),("radioGroupByPat","radioExcludeNeg",true) }) {
				foreach(DateTime date in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C).Select(x => x.to).Take(1).Append(readData.Now.Date).Distinct()) {//today can be the last day of the month
					yield return new Choice("as of "+ToText(date)+", "+radioFamily+", "+radioCredits,new ReportRunRequest { AsOf=DateOnly.FromDateTime(date) },form => {
						SetText(form,"textDate",date.ToShortDateString());
						CheckAll(form,"checkAllProv","checkAllClin","checkAllBillType");
						ChooseRadio(form,radioFamily,radioCredits);
						Check(form,"checkAgeCredits",isAgeCredits);
						WindowParts.Press(form,"butRefresh_Click");
					});
				}
			}
		}

		private static IEnumerable<Choice> GetPlansPastDue(ReadData readData) {
			foreach(string days in new[] { "0","30","20000" }) {
				yield return new Choice(days+" days past due, every clinic",new ReportRunRequest(),form => {
					SetText(form,"textDaysPastDue",days);
					ChooseAllClinics(form,"comboClinics");
					WindowParts.Press(form,"ComboClinics_SelectionChangeCommitted");
				});
			}
		}

		private static IEnumerable<Choice> GetTreatmentFinder(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.TP)) {
				foreach(bool isWithAll in new[] { false,true }) {
					yield return MakeChoice(period,isWithAll ? "also without insurance and with appointments" : "",form => {
						WindowParts.Get<ODDatePicker>(form,"datePickerStart").SetDateTime(period.from);
						WindowParts.Get<ODDatePicker>(form,"datePickerEnd").SetDateTime(period.to);
						Check(form,"checkIncludeNoIns",isWithAll);
						Check(form,"checkIncludePatsWithApts",isWithAll);
						ChooseAllClinics(form,"comboClinics");
						WindowParts.Press(form,"butRefresh_Click");
					});
				}
			}
		}
		#endregion Lists in the window
	}
}
