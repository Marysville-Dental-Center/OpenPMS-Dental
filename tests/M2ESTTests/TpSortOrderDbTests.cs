// The estimates of a treatment plan use up the annual maximum in the order of the practice's preference TreatPlanSortByTooth; the Sort tab, and a
// printed plan's own order, only move the rows (owner, 2026-12-27; docs/port-notes/READS-TP.md, 1.6). Scratch database, synthetic data only.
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
	public class TpSortOrderDbTests {
		private bool _isSortByToothBefore;

		[TestInitialize]
		public void TestInitialize() {
			EstDb.Begin();
			_isSortByToothBefore=PrefC.GetBool(PrefName.TreatPlanSortByTooth);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(EstDb.SkipReason==null) {
				Prefs.UpdateBool(PrefName.InsChecksFrequency,true);
				Prefs.UpdateBool(PrefName.TreatPlanSortByTooth,_isSortByToothBefore);
			}
		}

		///<summary>Two procedures of $800.00 of the same priority, tooth 14 entered before tooth 3, and $1,000.00 a year.</summary>
		private static (Patient patient,Procedure procedure14,Procedure procedure3) NewPlan(string procCode,bool isDiscountPlan) {
			Patient patient=PatientT.CreatePatient("Sort"+procCode,lName:"M2est",fName:"Synthetic",birthDate:DateTime.Today.AddYears(-40));
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode(procCode);
			if(isDiscountPlan) {
				long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"Sort, synthetic "+procCode,false);
				FeeT.CreateFee(feeSchedNum,procedureCode.CodeNum,60);
				Def def=DefT.CreateDefinition(DefCat.AdjTypes,"Sort, synthetic","-");
				DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan("Synthetic plan "+procCode,defNum:def.DefNum,feeSchedNum:feeSchedNum,annualMax:1000);
				DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
			}
			else {
				InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"M2-EST carrier");
				BenefitT.CreatePercentForProc(insuranceInfo.PriInsPlan.PlanNum,procedureCode.CodeNum,100);
				BenefitT.CreateAnnualMax(insuranceInfo.PriInsPlan.PlanNum,1000);
			}
			double fee=isDiscountPlan ? 860 : 800;//with the discount plan the fee is 60, a discount of 800
			Procedure procedure14=ProcedureT.CreateProcedure(patient,procCode,ProcStat.TP,"14",fee,procDate:DateTime.Today,priority:0);
			Procedure procedure3=ProcedureT.CreateProcedure(patient,procCode,ProcStat.TP,"3",fee,procDate:DateTime.Today,priority:0);
			return (patient,procedure14,procedure3);
		}

		private static double Stored(Procedure procedure) {
			return ClaimProcs.GetInsEstTotal(ClaimProcs.RefreshForProc(procedure.ProcNum).Single(x => x.Status==ClaimProcStatus.Estimate));
		}

		[DataTestMethod]
		[DataRow(true,true,"Z7081")]
		[DataRow(true,false,"Z7082")]
		[DataRow(false,true,"Z7083")]
		[DataRow(false,false,"Z7084")]
		public void TheEstimatesFollowThePreferenceAndTheRowsTheSortTab(bool isPreferenceByTooth,bool isFrequency,string procCode) {
			(Patient patient,Procedure procedure14,Procedure procedure3)=NewPlan(procCode,false);
			Prefs.UpdateBool(PrefName.TreatPlanSortByTooth,isPreferenceByTooth);
			foreach(bool isTabByTooth in new[] { true,false,true }) {
				TpEstimateAsOfDbTests.TpResult tpResult=TpEstimateAsOfDbTests.LoadActiveTp(patient,DateTime.Today,isFrequency,isTabByTooth);
				List<TpRow> listTpRows=tpResult.ListTpRows.FindAll(x => x.RowType==TpRowType.TpRow);
				CollectionAssert.AreEqual(isTabByTooth ? new[] { "3","14" } : new[] { "14","3" },listTpRows.Select(x => x.Tth).ToArray(),"The rows follow the Sort tab.");
				Assert.AreEqual(isPreferenceByTooth ? 800 : 200,(double)listTpRows.Single(x => x.Tth=="3").PriIns,"Tooth 3 shown, Sort tab by tooth: "+isTabByTooth);
				Assert.AreEqual(isPreferenceByTooth ? 200 : 800,(double)listTpRows.Single(x => x.Tth=="14").PriIns,"Tooth 14 shown, Sort tab by tooth: "+isTabByTooth);
				Assert.AreEqual(isPreferenceByTooth ? 800 : 200,Stored(procedure3),"Tooth 3 stored, Sort tab by tooth: "+isTabByTooth);
				Assert.AreEqual(isPreferenceByTooth ? 200 : 800,Stored(procedure14),"Tooth 14 stored, Sort tab by tooth: "+isTabByTooth);
			}
		}

		///<summary>A printed plan lists the procedures as entered. It stored the estimates in that order, too.</summary>
		[TestMethod]
		public void APrintedPlanLeavesTheStoredEstimatesInThePreferencesOrder() {
			(Patient patient,Procedure procedure14,Procedure procedure3)=NewPlan("Z7085",false);
			Prefs.UpdateBool(PrefName.TreatPlanSortByTooth,true);
			Prefs.UpdateBool(PrefName.InsChecksFrequency,true);
			TreatPlan treatPlan=TreatmentPlanModules.GetModuleData(patient.PatNum,false).ListTreatPlans.First(x => x.TPStatus==TreatPlanStatus.Active);
			treatPlan.DateTP=DateTime.Today;
			List<ProcTP> listProcTPs=TreatPlans.GetTreatPlanListProcTP(treatPlan).ListProcTPs;
			CollectionAssert.AreEqual(new[] { "14","3" },listProcTPs.Select(x => x.ToothNumTP).ToArray());
			Assert.AreEqual(200,listProcTPs[0].PriInsAmt);
			Assert.AreEqual(800,listProcTPs[1].PriInsAmt);
			Assert.AreEqual(800,Stored(procedure3));
			Assert.AreEqual(200,Stored(procedure14));
		}

		[TestMethod]
		public void TheDiscountPlansAmountsFollowThePreference() {
			(Patient patient,Procedure procedure14,Procedure procedure3)=NewPlan("Z7086",true);
			Prefs.UpdateBool(PrefName.TreatPlanSortByTooth,true);
			foreach(bool isTabByTooth in new[] { true,false }) {
				List<TpRow> listTpRows=TpEstimateAsOfDbTests.LoadActiveTp(patient,DateTime.Today,true,isTabByTooth).ListTpRows.FindAll(x => x.RowType==TpRowType.TpRow);
				//the discount plan's amounts are in the column of the first insurance
				Assert.AreEqual(800,(double)listTpRows.Single(x => x.Tth=="3").PriIns,"Tooth 3, Sort tab by tooth: "+isTabByTooth);
				Assert.AreEqual(200,(double)listTpRows.Single(x => x.Tth=="14").PriIns,"Tooth 14, Sort tab by tooth: "+isTabByTooth);
			}
		}
	}
}
