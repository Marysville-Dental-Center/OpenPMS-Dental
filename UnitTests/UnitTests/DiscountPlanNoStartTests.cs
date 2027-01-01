// A discount plan without a start date: its years are the calendar years, whatever the year is today. Before, it began on January 1 of today's year, and work that was planned in the year before lost its
// discount. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace UnitTests.DiscountPlanTests {
	[TestClass]
	public class DiscountPlanNoStartTests:TestBase {
		private const long ADJ_TYPE=987654;
		private const string EXAM="NOSTART1";
		private const string CROWN="NOSTART2";
		private const string FILLING="NOSTART3";
		///<summary>A code without a fee, so without a discount: for work that is done.</summary>
		private const string DONE="NOSTART4";
		///<summary>As on January 2 of it: planned in December, and planned now.</summary>
		private static readonly int _yearNow=DateTime.Today.Year;
		private readonly DateTime _dateBefore=new DateTime(_yearNow-1,12,10);
		private readonly DateTime _dateNow=new DateTime(_yearNow,1,2);
		private Patient _patient=new Patient();
		private DiscountPlan _discountPlan=new DiscountPlan();
		private DiscountPlanSub _discountPlanSub=new DiscountPlanSub();

		[TestInitialize]
		public void SetupTest() {
			DiscountPlanT.ClearDiscountPlanPrefs();
		}

		[TestCleanup]
		public void TearDownTest() {
			DiscountPlanT.ClearDiscountPlanPrefs();
		}

		private void Arrange(double annualMax=100,DateTime dateEffective=default(DateTime),DateTime dateTerm=default(DateTime),int examFreqLimit=-1) {
			_patient=PatientT.CreatePatient();
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"NoStart");
			foreach((string code,double fee) in new[] { (EXAM,110.0),(CROWN,50.0),(FILLING,50.0) }) {
				FeeT.CreateFee(feeSchedNum,ProcedureCodeT.CreateProcCode(code).CodeNum,amount:fee);
			}
			_discountPlan=DiscountPlanT.CreateDiscountPlan("NoStart",defNum:ADJ_TYPE,feeSchedNum:feeSchedNum,annualMax:annualMax,examFreqLimit:examFreqLimit);
			_discountPlanSub=DiscountPlanSubT.CreateDiscountPlanSub(_patient.PatNum,_discountPlan.DiscountPlanNum,dateEffective,dateTerm);
		}

		private Procedure Plan(DateTime date,string code=EXAM,double fee=150) {
			return ProcedureT.CreateProcedure(_patient,code,ProcStat.TP,"",fee,procDate:date);
		}

		///<summary>Work that is done, with a discount given for it.</summary>
		private void Give(DateTime date,double amount) {
			Procedure procedure=ProcedureT.CreateProcedure(_patient,DONE,ProcStat.C,"",500,procDate:date);
			AdjustmentT.MakeAdjustment(_patient.PatNum,-amount,adjDate:date,procDate:date,procNum:procedure.ProcNum,adjType:ADJ_TYPE);
		}

		private double[] GetAmounts(params Procedure[] arrayProcedures) {
			return DiscountPlans.GetDiscountPlanProc(arrayProcedures.ToList(),_discountPlanSub,_discountPlan).Select(x => x.DiscountPlanAmt).ToArray();
		}

		///<summary>The same for the window of a coverage that is not stored yet: the other caller of the totals of the years.</summary>
		private double[] GetEstimates(params Procedure[] arrayProcedures) {
			return DiscountPlans.GetDiscountPlanProcEstimate(arrayProcedures.ToList(),_patient.PatNum,_discountPlanSub.DateEffective,_discountPlanSub.DateTerm,_discountPlan)
				.Select(x => x.DiscountPlanAmt).ToArray();
		}

		///<summary>Of the year before 20 are left; of the new one everything.</summary>
		[TestMethod]
		public void WithoutAStart_EachProcedureCountsInTheYearOfItsDate() {
			Arrange();
			Give(new DateTime(_yearNow-1,6,1),80);
			CollectionAssert.AreEqual(new[] { 20.0 },GetAmounts(Plan(_dateBefore)));
			CollectionAssert.AreEqual(new[] { 40.0 },GetAmounts(Plan(_dateNow)));
			CollectionAssert.AreEqual(new[] { 20.0,40.0 },GetAmounts(Plan(_dateBefore),Plan(_dateNow)));
			CollectionAssert.AreEqual(new[] { 20.0,40.0 },GetEstimates(Plan(_dateBefore),Plan(_dateNow)));
			Assert.AreEqual(20,Procedures.GetDiscountAmountForDiscountPlanAndValidate(Plan(_dateBefore)));
			Assert.AreEqual(80,BenefitsLeft.GetDiscountPlanUsed(_discountPlanSub,_discountPlan,_dateBefore));
			Assert.AreEqual(0,BenefitsLeft.GetDiscountPlanUsed(_discountPlanSub,_discountPlan,_dateNow));
		}

		///<summary>In one list each year has its own maximum, in whatever order they come.</summary>
		[TestMethod]
		public void WithoutAStart_TheYearsOfOneListDoNotMix() {
			Arrange(annualMax:200);
			Procedure procedureCrown=Plan(_dateBefore,CROWN,200);
			Procedure procedureFilling=Plan(_dateNow,FILLING,150);
			CollectionAssert.AreEqual(new[] { 150.0,100.0 },GetAmounts(procedureCrown,procedureFilling));
			CollectionAssert.AreEqual(new[] { 100.0,150.0 },GetAmounts(procedureFilling,procedureCrown));
			CollectionAssert.AreEqual(new[] { 150.0,100.0 },GetEstimates(procedureCrown,procedureFilling));
			//Two of one year share it.
			CollectionAssert.AreEqual(new[] { 150.0,50.0 },GetAmounts(procedureCrown,Plan(_dateBefore,FILLING,150)));
		}

		[TestMethod]
		public void WithoutAStart_EachOfThreeYearsHasItsOwnTotal() {
			Arrange();
			Give(new DateTime(_yearNow-2,3,1),30);
			Give(new DateTime(_yearNow-1,12,31),80);
			Give(new DateTime(_yearNow,1,1),90);
			Procedure[] arrayProcedures={ Plan(new DateTime(_yearNow-2,1,1)),Plan(_dateBefore),Plan(_dateNow) };
			CollectionAssert.AreEqual(new[] { 40.0,20.0,10.0 },GetAmounts(arrayProcedures));
			CollectionAssert.AreEqual(new[] { 40.0,20.0,10.0 },GetEstimates(arrayProcedures));
		}

		[TestMethod]
		public void WithoutAStart_TheFrequencyIsThatOfTheYear() {
			Arrange(annualMax:-1,examFreqLimit:1);
			PrefT.UpdateString(PrefName.DiscountPlanExamCodes,EXAM);
			ProcedureT.CreateProcedure(_patient,EXAM,ProcStat.C,"",150,procDate:new DateTime(_yearNow-1,1,1));
			CollectionAssert.AreEqual(new[] { 0.0 },GetAmounts(Plan(_dateBefore)));
			CollectionAssert.AreEqual(new[] { 40.0 },GetAmounts(Plan(_dateNow)));
		}

		///<summary>The last year ends on the end date.</summary>
		[TestMethod]
		public void WithOnlyAnEnd_NothingAfterIt() {
			Arrange(dateTerm:new DateTime(_yearNow-1,12,20));
			CollectionAssert.AreEqual(new[] { 40.0 },GetAmounts(Plan(_dateBefore)));
			CollectionAssert.AreEqual(new[] { 0.0 },GetAmounts(Plan(new DateTime(_yearNow-1,12,21))));
			CollectionAssert.AreEqual(new[] { 0.0 },GetAmounts(Plan(_dateNow)));
			Assert.IsNull(BenefitsLeft.GetDiscountPlanUsed(_discountPlanSub,_discountPlan,_dateNow));
		}

		[TestMethod]
		public void WithAStart_NothingIsMoved() {
			Arrange(dateEffective:new DateTime(_yearNow-1,3,1));
			Give(new DateTime(_yearNow-1,6,1),80);
			//Both lie in the year from March 1.
			CollectionAssert.AreEqual(new[] { 20.0 },GetAmounts(Plan(_dateBefore)));
			CollectionAssert.AreEqual(new[] { 20.0 },GetAmounts(Plan(_dateNow)));
			CollectionAssert.AreEqual(new[] { 0.0 },GetAmounts(Plan(new DateTime(_yearNow-1,2,28))));
		}

		///<summary>It has no year, so no plan, and does not take that of the others from them.</summary>
		[TestMethod]
		public void AProcedureWithoutADate_HasNoDiscount() {
			Arrange();
			Procedure procedure=Plan(_dateNow);
			procedure.ProcDate=DateTime.MinValue;
			CollectionAssert.AreEqual(new[] { 0.0 },GetAmounts(procedure));
			CollectionAssert.AreEqual(new[] { 0.0,40.0 },GetAmounts(procedure,Plan(_dateBefore)));
		}

		///<summary>What was stored as 0 in January comes back when the plans are looked at the next time.</summary>
		[TestMethod]
		public void AStoredZero_ComesBack_WhenThePlansArePutInStep() {
			Arrange();
			Procedure procedure=Plan(_dateBefore);
			DataCore.NonQ("UPDATE procedurelog SET DiscountPlanAmt=0 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			TreatPlans.AuditPlans(_patient.PatNum,TreatPlanType.Discount);
			Assert.AreEqual(40,Procedures.GetOneProc(procedure.ProcNum,false).DiscountPlanAmt);
			DataCore.NonQ("UPDATE procedurelog SET DiscountPlanAmt=0 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts(new List<DiscountPlanSub> { _discountPlanSub });
			Assert.AreEqual(40,Procedures.GetOneProc(procedure.ProcNum,false).DiscountPlanAmt);
		}
	}
}
