// The turn of a benefit year (part of the treatment plans area): what insurance has paid counts toward the yearly maximum, the deductible and the frequencies of its own year alone; an orthodontic
// maximum is for life. Without another clock: a plan whose year began on the first of this month, and planned work on an appointment of the next year, which is estimated as of that day.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class BenefitYearActions {
		private const string FILLING="D2392";
		private const string CROWN="D2740";
		private const string BRACES="D8080";
		private const string EXAM="D0120";

		public static readonly TrialAction[] Actions=GetPlanned().Concat(GetTwoPlans()).Concat(GetFamilies()).Concat(GetClaims()).ToArray();

		private static DateTime First => new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);

		private static DateTime InYear => DateTime.Today.DayOfYear>25 ? DateTime.Today.AddDays(-20) : new DateTime(DateTime.Today.Year,1,1);

		private static DateTime NewYear => new DateTime(DateTime.Today.Year+1,1,5);

		private static IEnumerable<TrialAction> GetPlanned() {
			int month=DateTime.Today.Month;
			foreach(bool isFrequency in new[] { false,true }) {
				yield return Plan("paid earlier in this calendar year",isFrequency,0,InYear,null);
				yield return Plan("paid earlier in this calendar year, the crown on a visit after New Year",isFrequency,0,InYear,NewYear);
				yield return Plan("paid in the last calendar year",isFrequency,0,new DateTime(DateTime.Today.Year-1,12,20),null);
				yield return Plan("paid before the plan's own year began this month",isFrequency,month,First.AddDays(-10),null);
				yield return Plan("paid on the last day before the plan's own year",isFrequency,month,First.AddDays(-1),null);
				yield return Plan("paid on the first day of the plan's own year",isFrequency,month,First,null);
				yield return Plan("paid in the plan's own year, the crown on a visit after New Year",isFrequency,month,First,NewYear);
				yield return Plan("a plan that begins in February, the crown on a visit in January",isFrequency,2,InYear,NewYear);
				yield return Plan("a plan that begins in February, the crown on a visit in that month",isFrequency,2,InYear,new DateTime(DateTime.Today.Year+(month<2 ? 0 : 1),2,8));
				yield return Plan("braces, whose maximum is for life, paid two years ago",isFrequency,0,InYear,null,isBraces:true);
				yield return Plan("braces, whose maximum is for life, on a visit after New Year",isFrequency,0,InYear,NewYear,isBraces:true);
			}
		}

		///<summary>The first plan begins anew on the first of this month, or in the next year; the second one began eleven months ago.</summary>
		private static IEnumerable<TrialAction> GetTwoPlans() {
			int monthSecond=DateTime.Today.AddMonths(1).Month;//its year began eleven months ago
			yield return PlanWith("a second plan whose year goes on, paid before the first one began anew",DateTime.Today.Month,First.AddDays(-10),null,x => ArrangeSecond(x,monthSecond,First.AddDays(-10)));
			yield return PlanWith("a second plan whose year goes on, both paid in their years",DateTime.Today.Month,First,null,x => ArrangeSecond(x,monthSecond,First));
			yield return PlanWith("two plans by the calendar, the crown on a visit after New Year",0,InYear,NewYear,x => ArrangeSecond(x,0,InYear));
			yield return PlanWith("a second plan whose year goes on, the crown on a visit after New Year",0,InYear,NewYear,x => ArrangeSecond(x,2,InYear));
		}

		///<summary>Another one of the family is on the same plan, with a maximum and a deductible for the family.</summary>
		private static IEnumerable<TrialAction> GetFamilies() {
			yield return PlanWith("the family's maximum, used by another one in this year",0,InYear,null,x => ArrangeFamily(x,InYear));
			yield return PlanWith("the family's maximum, used by another one in this year, the crown on a visit after New Year",0,InYear,NewYear,x => ArrangeFamily(x,InYear));
			yield return PlanWith("the family's maximum, used by another one in the last year",0,InYear,null,x => ArrangeFamily(x,new DateTime(DateTime.Today.Year-1,12,20)));
			yield return PlanWith("the family's maximum, used by another one before the plan's own year",DateTime.Today.Month,First,null,x => ArrangeFamily(x,First.AddDays(-1)));
		}

		private static IEnumerable<TrialAction> GetClaims() {
			yield return Claim("a claim for work of the old year","old");
			yield return Claim("a claim for work of the new year","new");
			yield return Claim("one claim for work of both years","old","new");
		}

		///<param name="monthRenew">0: the plan goes by the calendar year.</param>
		private static TrialAction PlanWith(string name,int monthRenew,DateTime datePaid,DateTime? dateVisit,Action<TrialContext> actionBesides) {
			return Plan(name,true,monthRenew,datePaid,dateVisit,actionBesides:actionBesides);
		}

		private static TrialAction Plan(string name,bool isFrequency,int monthRenew,DateTime datePaid,DateTime? dateVisit,bool isBraces=false,Action<TrialContext>? actionBesides=null) {
			return new TrialAction("The benefit year turns"+(isFrequency ? ", frequencies checked" : "")+": "+name,x => {
				Arrange(x,isFrequency,monthRenew,datePaid);
				actionBesides?.Invoke(x);
				if(isBraces) {
					ArrangeBraces(x);
				}
				if(dateVisit!=null) {
					Patient patient=Patients.GetPat(x.Keys["patient"]);
					x.Keys["appointment"]=AppointmentT.CreateAppointment(patient.PatNum,dateVisit.Value.AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC).AptNum;
					Procedures.UpdateAptNums(new List<long> { x.Keys[isBraces ? "braces" : "procedurelog"],x.Keys["exam"] },x.Keys["appointment"],false);
				}
			},x => {
				TreatmentPlansActions.InModule(x,"treatplan",controlTreat => {
					SayBoxes(x,Get<Control>(controlTreat,"userControlIndIns"));
					SayBoxes(x,Get<Control>(controlTreat,"userControlFamIns"));
					Press(controlTreat,"ToolBarMainCreate_Click");
				});
				SayEstimates(x);
			}) { Permission=EnumPermType.TPModule };
		}

		///<summary>The plan's own year began on the first of this month; of the old year 900 are paid. arrayKeys: the work that is claimed now.</summary>
		private static TrialAction Claim(string name,params string[] arrayKeys) {
			return new TrialAction("The benefit year turns: "+name,x => {
				Arrange(x,false,DateTime.Today.Month,First.AddDays(-10));
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				x.Keys["old"]=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.C,"18",1300,procDate:First.AddDays(-5),clinicNum:Rows.CLINIC).ProcNum;
				x.Keys["new"]=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.C,"19",1100,procDate:First,clinicNum:Rows.CLINIC).ProcNum;
				ClaimsWindows.Estimate(patient.PatNum);
			},x => {
				ClaimsActions.EditNew(x);
				ClaimsWindows.InAccount(x,controlAccount => {
					LedgerWindows.SelectLines(controlAccount,"ProcNum",arrayKeys.Select(y => x.Keys[y]).ToArray());
					ClaimsActions.PressNewClaim(controlAccount);
				});
				SayEstimates(x);
			}) { Permission=EnumPermType.ClaimView };
		}

		///<summary>What the boxes of the individual or the family insurance show: the maximum, used, pending and remaining, the deductible.</summary>
		private static void SayBoxes(TrialContext trialContext,Control controlBoxes) {
			trialContext.Say(controlBoxes.Name,string.Join("; ",controlBoxes.GetType().GetMethods().Where(x => x.ReturnType==typeof(string) && x.GetParameters().Length==0 && x.Name.StartsWith("Get",StringComparison.Ordinal))
				.OrderBy(x => x.Name,StringComparer.Ordinal).Select(x => x.Name.Substring(3)+" "+x.Invoke(controlBoxes,null))));
		}

		private static void SayEstimates(TrialContext trialContext) {
			foreach(DataRow row in DataCore.GetTable("SELECT p.ProcFee,c.Status,c.InsPayEst,c.DedApplied,c.DedEst,c.InsEstTotal,c.EstimateNote FROM claimproc c JOIN procedurelog p ON p.ProcNum=c.ProcNum WHERE c.PatNum="
				+POut.Long(trialContext.Keys["patient"])+" ORDER BY p.ProcFee DESC,c.Status,c.PlanNum").Rows)
			{
				trialContext.Say("Estimate",string.Join("; ",row.ItemArray));
			}
		}

		///<summary>A crown and a filling are planned. Another crown is done: insurance paid 900 of its 1000 for it, and the deductible is met.</summary>
		private static void Arrange(TrialContext trialContext,bool isFrequency,int monthRenew,DateTime datePaid) {
			TreatmentPlansActions.ArrangeActive(trialContext);
			PrefT.UpdateBool(PrefName.InsChecksFrequency,isFrequency);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Carrier",monthRenew:monthRenew);
			long planNum=insuranceInfo.PriInsPlan.PlanNum;
			trialContext.Keys["plan"]=planNum;
			trialContext.Keys["inssub"]=insuranceInfo.PriInsSub.InsSubNum;
			BenefitT.CreateAnnualMax(planNum,BenefitCoverageLevel.Individual,1000);
			BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Individual,50);
			BenefitT.CreatePercentForProc(planNum,ProcedureCodes.GetCodeNum(CROWN),50);//by code: the categories of the start have no codes
			BenefitT.CreatePercentForProc(planNum,ProcedureCodes.GetCodeNum(FILLING),80);
			BenefitT.CreateFrequencyProc(planNum,EXAM,BenefitQuantity.NumberOfServices,1,BenefitTimePeriod.CalendarYear);
			if(monthRenew!=0) {
				DataCore.NonQ("UPDATE benefit SET TimePeriod="+POut.Enum(BenefitTimePeriod.ServiceYear)+" WHERE PlanNum="+POut.Long(planNum));
			}
			Pay(trialContext,patient,CROWN,"30",1900,900,50,datePaid);
			//One examination a year is paid for: one was, the next one is planned.
			BenefitT.CreatePercentForProc(planNum,ProcedureCodes.GetCodeNum(EXAM),100);
			trialContext.Keys["exam"]=ProcedureT.CreateProcedure(patient,EXAM,ProcStat.TP,"",60,clinicNum:Rows.CLINIC).ProcNum;
			Pay(trialContext,patient,EXAM,"",70,5,0,datePaid);
			TreatPlans.AuditPlans(patient.PatNum,TreatPlanType.Insurance);
		}

		///<summary>A second plan with a maximum of 800 and a deductible of 25. It paid 500 for the crown that is done, and the deductible is met.</summary>
		private static void ArrangeSecond(TrialContext trialContext,int monthRenew,DateTime datePaid) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Carrier East",ordinal:2,monthRenew:monthRenew);
			long planNum=insuranceInfo.ListInsPlans[0].PlanNum;
			BenefitT.CreateAnnualMax(planNum,BenefitCoverageLevel.Individual,800);
			BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Individual,25);
			BenefitT.CreatePercentForProc(planNum,ProcedureCodes.GetCodeNum(CROWN),60);
			BenefitT.CreatePercentForProc(planNum,ProcedureCodes.GetCodeNum(FILLING),60);
			if(monthRenew!=0) {
				DataCore.NonQ("UPDATE benefit SET TimePeriod="+POut.Enum(BenefitTimePeriod.ServiceYear)+" WHERE PlanNum="+POut.Long(planNum));
			}
			long procNum=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.C,"31",1800,procDate:datePaid,clinicNum:Rows.CLINIC).ProcNum;
			ClaimProcT.AddInsPaid(patient.PatNum,planNum,procNum,500,insuranceInfo.ListInsSubs[0].InsSubNum,25,0,datePaid);
			DataCore.NonQ("UPDATE claimproc SET DateCP="+POut.Date(datePaid)+",ClinicNum="+POut.Long(Rows.CLINIC)+" WHERE ProcNum="+POut.Long(procNum));
		}

		///<summary>The family's maximum is 1500 and its deductible 100. For another one of the family 1300 are paid, with a deductible of 50.</summary>
		private static void ArrangeFamily(TrialContext trialContext,DateTime datePaid) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			long planNum=trialContext.Keys["plan"];
			BenefitT.CreateAnnualMaxFamily(planNum,1500);
			BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Family,100);
			DataCore.NonQ("UPDATE benefit SET TimePeriod=(SELECT CASE WHEN MonthRenew=0 THEN "+POut.Enum(BenefitTimePeriod.CalendarYear)+" ELSE "+POut.Enum(BenefitTimePeriod.ServiceYear)+" END FROM insplan WHERE PlanNum="
				+POut.Long(planNum)+") WHERE PlanNum="+POut.Long(planNum)+" AND CoverageLevel="+POut.Enum(BenefitCoverageLevel.Family));
			Patient patientOther=Rows.NewPatient(fName:"Jamie",guarantor:patient.PatNum);
			trialContext.Keys["other"]=patientOther.PatNum;
			PatPlanT.CreatePatPlan(1,patientOther.PatNum,trialContext.Keys["inssub"]);
			Pay(trialContext,patientOther,CROWN,"14",2600,1300,50,datePaid);
		}

		///<summary>The orthodontic maximum of 1500 is for life; 1400 of it were paid two years ago.</summary>
		private static void ArrangeBraces(TrialContext trialContext) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			CovSpans.Insert(new CovSpan { CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Orthodontics).CovCatNum,FromCode="D8000",ToCode="D8999" });
			CovSpans.RefreshCache();
			BenefitT.CreateOrthoMax(trialContext.Keys["plan"],1500);
			trialContext.Keys["braces"]=ProcedureT.CreateProcedure(patient,BRACES,ProcStat.TP,"",4000,clinicNum:Rows.CLINIC).ProcNum;
			BenefitT.CreatePercentForProc(trialContext.Keys["plan"],ProcedureCodes.GetCodeNum(BRACES),50);
			Pay(trialContext,patient,BRACES,"",3900,1400,0,DateTime.Today.AddYears(-2));
			TreatPlans.AuditPlans(patient.PatNum,TreatPlanType.Insurance);
		}

		private static void Pay(TrialContext trialContext,Patient patient,string code,string tooth,double fee,double amountPaid,double deductible,DateTime date) {
			long procNum=ProcedureT.CreateProcedure(patient,code,ProcStat.C,tooth,fee,procDate:date,clinicNum:Rows.CLINIC).ProcNum;
			ClaimProcT.AddInsPaid(patient.PatNum,trialContext.Keys["plan"],procNum,amountPaid,trialContext.Keys["inssub"],deductible,0,date);
			DataCore.NonQ("UPDATE claimproc SET DateCP="+POut.Date(date)+",ClinicNum="+POut.Long(Rows.CLINIC)+" WHERE ProcNum="+POut.Long(procNum));
		}
	}
}
