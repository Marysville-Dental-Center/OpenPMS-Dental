// BUGS-LEDGER-2 (docs/specs/api-ledger.md, section 9, number 87): a repeating charge's stop date holds for quarterly and yearly charges as for monthly ones; the partial month after the
// stop date is a rule of the monthly ones alone. Every billing date here is a year after the start date, so it is one however many months a quarterly charge counts. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2RECURTests {
	[TestClass]
	public class StopDateTests {
		///<summary>A synthetic code (not a CDT code).</summary>
		private const string PROC_CODE="M2RC2";
		private static readonly DateTime _dateStart=new DateTime(2025,3,10);
		///<summary>The first anniversary of the start date, and the billing cycle day of the same month.</summary>
		private static readonly DateTime _dateBilled=new DateTime(2026,3,10);
		private const int BILLING_CYCLE_DAY=5;
		private static readonly DateTime _dateBilledCycle=new DateTime(2026,3,BILLING_CYCLE_DAY);
		private static readonly DateTime _dateRun=new DateTime(2026,3,20,9,30,0);

		[TestInitialize]
		public void TestInitialize() {
			RecurDb.Begin();
			Security.CurUser=Security.CurUser??new Userod();
			ProcedureCodeT.CreateProcCode(PROC_CODE,descript:"Synthetic membership fee");
			ProcedureCodes.RefreshCache();
			Prefs.UpdateBool(PrefName.RepeatingChargesAllowBackdating,true);
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,false);
			//The run takes every repeating charge in the database; each test starts from none.
			foreach(RepeatCharge repeatCharge in RepeatCharges.Refresh(0)) {
				RepeatCharges.Delete(repeatCharge);
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			if(RecurDb.SkipReason!=null) {
				return;
			}
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,false);
		}

		private static RepeatCharge MakeRepeatCharge(EnumRepeatChargeFrequency frequency,DateTime dateStop) {
			return new RepeatCharge { ProcCode=PROC_CODE,ChargeAmt=40,ChargeAmtAlt=-1,DateStart=_dateStart,DateStop=dateStop,IsEnabled=true,Frequency=frequency };
		}

		private static void AssertDates(string message,List<DateTime> listDates,params DateTime[] arrayExpected) {
			Assert.AreEqual(string.Join(", ",arrayExpected.Select(x => x.ToString("yyyy-MM-dd"))),string.Join(", ",listDates.Select(x => x.ToString("yyyy-MM-dd"))),message);
		}

		///<summary>The dates of the procedures that a run of 2026-03-20 posts for a new patient with this repeating charge alone.</summary>
		private static List<DateTime> Run(EnumRepeatChargeFrequency frequency,DateTime dateStop,int billingCycleDay=1) {
			Patient patient=RecurDb.CreatePatient("StopDate");
			Patient patientOld=patient.Copy();
			patient.BillingCycleDay=billingCycleDay;
			Patients.Update(patient,patientOld);
			RepeatCharge repeatCharge=MakeRepeatCharge(frequency,dateStop);
			repeatCharge.PatNum=patient.PatNum;
			repeatCharge.RepeatChargeNum=RepeatCharges.Insert(repeatCharge);
			RepeatChargeResult result=RepeatCharges.RunRepeatingCharges(_dateRun,doComputeAging:false);
			Assert.AreEqual("",result.ErrorMsg.ToString());
			List<DateTime> listDates=Procedures.Refresh(patient.PatNum).Select(x => x.ProcDate).OrderBy(x => x).ToList();
			RepeatCharges.Delete(repeatCharge);
			return listDates;
		}

		[TestMethod]
		[DataRow(EnumRepeatChargeFrequency.Quarterly)]
		[DataRow(EnumRepeatChargeFrequency.Annually)]
		public void QuarterlyAndYearly_EndWithTheStopDate(EnumRepeatChargeFrequency frequency) {
			AssertDates("No stop date",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,DateTime.MinValue),_dateRun),_dateBilled);
			AssertDates("Stops the day after",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,_dateBilled.AddDays(1)),_dateRun),_dateBilled);
			AssertDates("Stops on the billing date: the last one",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,_dateBilled),_dateRun),_dateBilled);
			AssertDates("Stopped the day before",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,_dateBilled.AddDays(-1)),_dateRun));
			AssertDates("Stopped two months before",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,_dateBilled.AddMonths(-2)),_dateRun));
		}

		[TestMethod]
		[DataRow(EnumRepeatChargeFrequency.Quarterly)]
		[DataRow(EnumRepeatChargeFrequency.Annually)]
		public void QuarterlyAndYearly_WithTheBillingCycleDay_EndWithTheStopDate(EnumRepeatChargeFrequency frequency) {
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,true);
			AssertDates("No stop date",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,DateTime.MinValue),_dateRun,BILLING_CYCLE_DAY),_dateBilledCycle);
			AssertDates("Stops the day after",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,_dateBilledCycle.AddDays(1)),_dateRun,BILLING_CYCLE_DAY),_dateBilledCycle);
			AssertDates("Stops on the billing date: the last one",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,_dateBilledCycle),_dateRun,BILLING_CYCLE_DAY),_dateBilledCycle);
			AssertDates("Stopped the day before",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,_dateBilledCycle.AddDays(-1)),_dateRun,BILLING_CYCLE_DAY));
			//The start day comes before the billing cycle day and is the stop day: a monthly charge would have one more.
			AssertDates("Stopped on the start day",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(frequency,new DateTime(2026,3,10)),_dateRun,15));
		}

		///<summary>As before: the partial month after the stop date is billed for a monthly charge with the billing cycle day on, and never with it off.</summary>
		[TestMethod]
		public void Monthly_KeepsItsPartialMonth_AsBefore() {
			RepeatCharge repeatCharge=MakeRepeatCharge(EnumRepeatChargeFrequency.Monthly,_dateBilledCycle.AddDays(-1));//started on the 10th, billed on the 5th, stopped on the 4th
			AssertDates("Billing cycle day off",RepeatCharges.GetBillingDatesHelper(repeatCharge,_dateRun,BILLING_CYCLE_DAY),new DateTime(2026,2,10));
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,true);
			AssertDates("Billing cycle day on",RepeatCharges.GetBillingDatesHelper(repeatCharge,_dateRun,BILLING_CYCLE_DAY),new DateTime(2026,2,5),_dateBilledCycle);
			AssertDates("Never a second one",RepeatCharges.GetBillingDatesHelper(repeatCharge,_dateRun.AddMonths(1),BILLING_CYCLE_DAY),_dateBilledCycle);
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,false);
			AssertDates("On the stop date",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(EnumRepeatChargeFrequency.Monthly,_dateBilled),_dateRun),new DateTime(2026,2,10),_dateBilled);
			AssertDates("The day after it",RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(EnumRepeatChargeFrequency.Monthly,_dateBilled.AddDays(-1)),_dateRun),new DateTime(2026,2,10));
		}

		[TestMethod]
		[DataRow(EnumRepeatChargeFrequency.Quarterly)]
		[DataRow(EnumRepeatChargeFrequency.Annually)]
		public void TheRun_PostsNothingAfterTheStopDate(EnumRepeatChargeFrequency frequency) {
			AssertDates("No stop date",Run(frequency,DateTime.MinValue),_dateBilled);
			AssertDates("Stops the day after",Run(frequency,_dateBilled.AddDays(1)),_dateBilled);
			AssertDates("Stops on the billing date",Run(frequency,_dateBilled),_dateBilled);
			AssertDates("Stopped the day before",Run(frequency,_dateBilled.AddDays(-1)));
			AssertDates("Stopped two months before",Run(frequency,_dateBilled.AddMonths(-2)));
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,true);
			AssertDates("Cycle day: stops on the billing date",Run(frequency,_dateBilledCycle,BILLING_CYCLE_DAY),_dateBilledCycle);
			AssertDates("Cycle day: stopped the day before",Run(frequency,_dateBilledCycle.AddDays(-1),BILLING_CYCLE_DAY));
		}
	}
}
