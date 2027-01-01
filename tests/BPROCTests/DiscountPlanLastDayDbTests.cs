// A discount plan is good to the end of its last day, and its year to the end of the year's last day. Its dates are days, and a visit or a procedure that is just entered has a time: at 9 AM of the last day
// the frequency limit was not told, and the procedure got no discount. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class DiscountPlanLastDayDbTests {
		private const string CODE="ZDP01";
		private static int _count;
		private static readonly DateTime _dateLast=new DateTime(2026,3,31);
		private Patient _patient;
		private DiscountPlan _discountPlan;
		private DiscountPlanSub _discountPlanSub;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			DiscountPlanT.ClearDiscountPlanPrefs();
			_patient=PatientT.CreatePatient("LastDay"+(++_count));
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"Last day "+_count);
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode(CODE);
			FeeT.CreateFee(feeSchedNum,procedureCode.CodeNum,amount:95);
			_discountPlan=DiscountPlanT.CreateDiscountPlan("Last day "+_count,feeSchedNum:feeSchedNum,examFreqLimit:1);
			_discountPlanSub=DiscountPlanSubT.CreateDiscountPlanSub(_patient.PatNum,_discountPlan.DiscountPlanNum,dateEffective:new DateTime(2024,4,1),dateTerm:_dateLast);
			PrefT.UpdateString(PrefName.DiscountPlanExamCodes,CODE);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ProcDb.SkipReason==null) {
				DiscountPlanT.ClearDiscountPlanPrefs();
			}
		}

		private Procedure MakeProcedure(DateTime dateTime,ProcStat procStat=ProcStat.TP) {
			Procedure procedure=ProcedureT.CreateProcedure(_patient,CODE,procStat,"",100,procDate:dateTime.Date);
			procedure.ProcDate=dateTime;//as in a window, before it is stored
			return procedure;
		}

		private string Check(DateTime dateTimeAppt) {
			return DiscountPlans.CheckDiscountFrequencyAndValidateDiscountPlanSub(new List<Procedure> { MakeProcedure(dateTimeAppt.Date) },_patient.PatNum,dateTimeAppt,_discountPlanSub);
		}

		[TestMethod]
		public void AVisitOnTheLastDay_IsToldTheFrequencyLimit() {
			MakeProcedure(new DateTime(2026,1,5),ProcStat.C);
			Assert.AreEqual(CODE+"\r\n",Check(_dateLast.AddDays(-1).AddHours(9)));
			Assert.AreEqual(CODE+"\r\n",Check(_dateLast.AddHours(9)));
			Assert.AreEqual("",Check(_dateLast.AddDays(1).AddHours(9)),"The plan has ended.");
		}

		///<summary>Two of one visit, on the last day of the plan's second year: the second one is counted with the first.</summary>
		[TestMethod]
		public void OnTheLastDayOfAPlanYear_ProceduresWithATimeAreCounted() {
			DateTime dateTime=new DateTime(2025,3,31,15,30,0);
			List<Procedure> listProcedures=new List<Procedure> { MakeProcedure(dateTime),MakeProcedure(dateTime) };
			Assert.AreEqual(CODE+"\r\n",DiscountPlans.CheckDiscountFrequencyAndValidateDiscountPlanSub(listProcedures,_patient.PatNum,dateTime,_discountPlanSub));
		}

		[TestMethod]
		public void AProcedureEnteredOnTheLastDay_HasItsDiscount() {
			Procedure procedure=MakeProcedure(_dateLast.AddHours(15));
			Assert.AreEqual(5,Procedures.GetDiscountAmountForDiscountPlanAndValidate(procedure,_discountPlanSub,_discountPlan));
			Assert.AreEqual(5,Procedures.GetDiscountAmountForDiscountPlanEstimate(procedure,_patient.PatNum,_discountPlanSub.DateEffective,_discountPlanSub.DateTerm,_discountPlan));
			Assert.AreEqual(5,DiscountPlans.GetDiscountPlanProc(new List<Procedure> { procedure },_discountPlanSub,_discountPlan).Single().DiscountPlanAmt);
			procedure.ProcDate=_dateLast.AddDays(1).AddHours(15);
			Assert.AreEqual(0,Procedures.GetDiscountAmountForDiscountPlanAndValidate(procedure,_discountPlanSub,_discountPlan),"The plan has ended.");
		}

		[TestMethod]
		public void TheLastDay_IsInThePlan_ToItsEnd() {
			Assert.IsTrue(_discountPlanSub.IsValidForDate(_dateLast.AddHours(23)));
			Assert.IsFalse(_discountPlanSub.IsValidForDate(_dateLast.AddDays(1)));
			Assert.IsTrue(_discountPlanSub.IsValidForDate(_discountPlanSub.DateEffective));
			Assert.IsFalse(_discountPlanSub.IsValidForDate(_discountPlanSub.DateEffective.AddMinutes(-1)));
		}
	}
}
