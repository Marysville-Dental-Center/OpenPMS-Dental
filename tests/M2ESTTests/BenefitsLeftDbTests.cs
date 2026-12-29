// The insurance boxes and the discount plan's box of the Treatment Plan, all of it as of the plan's date (docs/port-notes/READS-TP.md, 1.6): the maximum and the deductible of next year, both coverages, and the last
// day of a discount plan. On a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2ESTTests {
	[TestClass]
	public class BenefitsLeftDbTests {
		private const string CODE="Z7302";
		private static int _counter;

		[TestInitialize]
		public void TestInitialize() {
			EstDb.Begin();
		}

		///<summary>Both coverages: a maximum of 1000 and a deductible of 50 in the calendar year; this year the first paid 300 and the second 120, each with its deductible.</summary>
		[TestMethod]
		public void Coverages_AreAsOfTheDay_BothAlike() {
			Patient patient=NewPatient();
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"M2-EST box first");
			insuranceInfo.AddInsurance(patient,"M2-EST box second",ordinal:2);
			ProcedureCodeT.CreateProcCode(CODE);
			Procedure procedure=ProcedureT.CreateProcedure(patient,CODE,ProcStat.C,"",600,procDate:DateTime.Today);
			foreach((long planNum,long insSubNum,double paid) in new[] { (insuranceInfo.PriInsPlan.PlanNum,insuranceInfo.PriInsSub.InsSubNum,300d),(insuranceInfo.SecInsPlan.PlanNum,insuranceInfo.SecInsSub.InsSubNum,120d) }) {
				BenefitT.CreateAnnualMax(planNum,1000);
				BenefitT.CreateAnnualMaxFamily(planNum,2500);
				BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Individual,50);
				BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Family,150);
				ClaimProcT.AddInsPaid(patient.PatNum,planNum,procedure.ProcNum,paid,insSubNum,50,0);
			}
			CollectionAssert.AreEqual(new[] { "2500 150 1000 50 0 700 0 300","2500 150 1000 50 0 880 0 120" },GetBoxes(patient,DateTime.Today),"today");
			CollectionAssert.AreEqual(new[] { "2500 150 1000 50 50 1000 0 0","2500 150 1000 50 50 1000 0 0" },GetBoxes(patient,DateTime.Today.AddYears(1)),"a plan shown as of next year");
		}

		[TestMethod]
		public void Coverages_NoneOfAPlan_StayEmpty() {
			Patient patient=NewPatient();
			InsuranceT.AddInsurance(patient,"M2-EST box bare");
			CollectionAssert.AreEqual(new[] { "- - - - - - 0 0" },GetBoxes(patient,DateTime.Today));
			Assert.AreEqual(0,BenefitsLeft.GetCoverages(null,new List<PatPlan>(),new List<InsSub>(),new List<InsPlan>(),new List<Benefit>(),null,DateTime.Today).Count);
		}

		///<summary>A subscription that ends today: today counts, tomorrow not. The time of day has no part in it.</summary>
		[TestMethod]
		public void DiscountPlan_LastDayCounts() {
			Patient patient=NewPatient();
			long defNum=DefT.CreateDefinition(DefCat.AdjTypes,"M2-EST discount","dp").DefNum;
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan("M2-EST box",defNum:defNum,annualMax:500);
			DiscountPlanSub discountPlanSub=DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum,DateTime.Today.AddYears(-1).AddDays(1),DateTime.Today);
			ProcedureCodeT.CreateProcCode(CODE);
			Procedure procedure=ProcedureT.CreateProcedure(patient,CODE,ProcStat.C,"",100,procDate:DateTime.Today);
			AdjustmentT.MakeAdjustment(patient.PatNum,-40,DateTime.Today,DateTime.Today,procedure.ProcNum,adjType:defNum);
			Assert.AreEqual(40d,BenefitsLeft.GetDiscountPlanUsed(discountPlanSub,discountPlan,DateTime.Today.AddHours(15)));
			Assert.IsNull(BenefitsLeft.GetDiscountPlanUsed(discountPlanSub,discountPlan,DateTime.Today.AddDays(1)),"the day after");
			Assert.IsNull(BenefitsLeft.GetDiscountPlanUsed(discountPlanSub,discountPlan,DateTime.Today.AddYears(-1)),"the day before it began");
			Assert.IsNull(BenefitsLeft.GetDiscountPlanUsed(null,null,DateTime.Today));
		}

		private static Patient NewPatient() {
			return PatientT.CreatePatient("Box"+(++_counter),lName:"M2est",fName:"Synthetic",birthDate:DateTime.Today.AddYears(-40));
		}

		private static string[] GetBoxes(Patient patient,DateTime dateAsOf) {
			List<PatPlan> listPatPlans=PatPlans.Refresh(patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patient.PatNum));
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<Benefit> listBenefits=Benefits.Refresh(listPatPlans,listInsSubs);
			List<ClaimProcHist> listClaimProcHists=ClaimProcs.GetHistList(patient.PatNum,listBenefits,listPatPlans,listInsPlans,DateTime.Today,listInsSubs);
			static string Text(double? amount) => amount?.ToString("0.##")??"-";
			return BenefitsLeft.GetCoverages(patient,listPatPlans,listInsSubs,listInsPlans,listBenefits,listClaimProcHists,dateAsOf).Select(x => string.Join(" ",new double?[] {
				x.FamilyAnnualMax,x.FamilyDeductible,x.AnnualMax,x.Deductible,x.DeductibleRemaining,x.Remaining,x.Pending,x.Used }.Select(Text))).ToArray();
		}
	}
}
