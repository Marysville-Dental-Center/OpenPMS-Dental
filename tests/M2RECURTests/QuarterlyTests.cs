// BUGS-LEDGER-2 (docs/specs/api-ledger.md, section 9, number 88): a quarterly repeating charge is billed every three months, counted from the patient's last charge. Until 2026-12-25 it
// was billed every four months, counted from the start date. Synthetic data only.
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
	public class QuarterlyTests {
		///<summary>A synthetic code (not a CDT code).</summary>
		private const string PROC_CODE="M2RC3";

		[TestInitialize]
		public void TestInitialize() {
			RecurDb.Begin();
			Security.CurUser=Security.CurUser??new Userod();
			ProcedureCodeT.CreateProcCode(PROC_CODE,descript:"Synthetic quarterly fee");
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
			Prefs.UpdateBool(PrefName.RepeatingChargesAllowBackdating,true);
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,false);
		}

		private static DateTime Day(string date) {
			return DateTime.ParseExact(date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
		}

		///<summary>A quarterly charge for a new patient, with a completed procedure of its own on each of these days.</summary>
		private static RepeatCharge Create(string dateStart,int billingCycleDay,params string[] arrayDatesCharged) {
			Patient patient=RecurDb.CreatePatient("Quarterly");
			Patient patientOld=patient.Copy();
			patient.BillingCycleDay=billingCycleDay;
			Patients.Update(patient,patientOld);
			RepeatCharge repeatCharge=new RepeatCharge { PatNum=patient.PatNum,ProcCode=PROC_CODE,ChargeAmt=40,ChargeAmtAlt=-1,DateStart=Day(dateStart),IsEnabled=true,
				Frequency=EnumRepeatChargeFrequency.Quarterly };
			repeatCharge.RepeatChargeNum=RepeatCharges.Insert(repeatCharge);
			OrthoCaseProcedureLinker orthoCaseProcedureLinker=OrthoCaseProcedureLinker.CreateOneForPatient(patient.PatNum);
			foreach(string date in arrayDatesCharged) {
				RepeatCharges.AddProcForRepeatCharge(repeatCharge,Day(date),Day(date),orthoCaseProcedureLinker);
			}
			return repeatCharge;
		}

		///<summary>The dates that this run adds, at half past nine of that day.</summary>
		private static string Run(RepeatCharge repeatCharge,string dateRun) {
			List<long> listProcNums=Procedures.Refresh(repeatCharge.PatNum).Select(x => x.ProcNum).ToList();
			RepeatChargeResult result=RepeatCharges.RunRepeatingCharges(Day(dateRun).AddHours(9.5),doComputeAging:false);
			Assert.AreEqual("",result.ErrorMsg.ToString());
			return string.Join(", ",Procedures.Refresh(repeatCharge.PatNum).Where(x => !listProcNums.Contains(x.ProcNum)).Select(x => x.ProcDate).OrderBy(x => x)
				.Select(x => x.ToString("yyyy-MM-dd")));
		}

		///<summary>With the four months of before, the second one would be 2026-05-10.</summary>
		[TestMethod]
		public void ANewCharge_EveryThreeMonths_FromItsStartDate() {
			RepeatCharge repeatCharge=Create("2026-01-10",1);
			List<string> listAdded=new List<string>();
			for(DateTime date=Day("2026-01-01");date<=Day("2027-01-31");date=date.AddDays(5)) {
				string added=Run(repeatCharge,date.ToString("yyyy-MM-dd"));
				if(added!="") {
					listAdded.Add(added);
				}
			}
			Assert.AreEqual("2026-01-10; 2026-04-10; 2026-07-10; 2026-10-10; 2027-01-10",string.Join("; ",listAdded));
		}

		///<summary>Charged every four months until now, the last time on 2026-09-01. The first run posts at most the one date that the run's own limit (one month and 20 days back) still
		///reaches, and never one of a month before the last charge.</summary>
		[TestMethod]
		[DataRow("2026-10-05","","2026-12-01")]//2026-10-01, counted by three from the start date, is not a date: it is a month after the last charge
		[DataRow("2026-11-30","","2026-12-01")]
		[DataRow("2026-12-01","2026-12-01","2027-03-01")]
		[DataRow("2026-12-28","2026-12-01","2027-03-01")]
		[DataRow("2027-01-04","2026-12-01","2027-03-01")]
		[DataRow("2027-01-20","2026-12-01","2027-03-01")]
		[DataRow("2027-01-21","","2027-03-01")]//2026-12-01 is out of reach: not posted any more
		[DataRow("2027-02-15","","2027-03-01")]
		public void TheFirstRunAfterTheChange(string dateRun,string expected,string dateNext) {
			RepeatCharge repeatCharge=Create("2026-01-01",1,"2026-01-01","2026-05-01","2026-09-01");
			Assert.AreEqual(expected,Run(repeatCharge,dateRun),"The first run");
			Assert.AreEqual("",Run(repeatCharge,dateRun),"A second run of the same day");
			Assert.AreEqual("",Run(repeatCharge,Day(dateNext).AddDays(-1).ToString("yyyy-MM-dd")),"The day before the next date");
			Assert.AreEqual(dateNext,Run(repeatCharge,dateNext),"The next date");
		}

		///<summary>The run was made daily, still with four months, until after 2027-01-01: that is the last charge, and 2026-12-01 is not looked at any more.</summary>
		[TestMethod]
		public void TheFirstRunAfterTheChange_WhenJanuaryWasCharged() {
			RepeatCharge repeatCharge=Create("2026-01-01",1,"2026-01-01","2026-05-01","2026-09-01","2027-01-01");
			Assert.AreEqual("",Run(repeatCharge,"2027-01-04"));
			Assert.AreEqual("",Run(repeatCharge,"2027-03-31"));
			Assert.AreEqual("2027-04-01",Run(repeatCharge,"2027-04-01"));
		}

		[TestMethod]
		public void BackdatingOff_OnlyTheDayItself() {
			Prefs.UpdateBool(PrefName.RepeatingChargesAllowBackdating,false);
			RepeatCharge repeatCharge=Create("2026-01-01",1,"2026-05-01","2026-09-01");
			Assert.AreEqual("",Run(repeatCharge,"2027-01-04"));
			Assert.AreEqual("2027-03-01",Run(repeatCharge,"2027-03-01"));
		}

		[TestMethod]
		public void BillingCycleDay() {
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,true);
			RepeatCharge repeatCharge=Create("2026-01-20",5,"2026-05-05","2026-09-05");
			Assert.AreEqual("",Run(repeatCharge,"2026-12-04"));
			Assert.AreEqual("2026-12-05",Run(repeatCharge,"2026-12-05"));
			Assert.AreEqual("",Run(repeatCharge,"2027-01-06"));
			Assert.AreEqual("2027-03-05",Run(repeatCharge,"2027-03-05"));
		}

		[TestMethod]
		public void TheEndOfTheMonth() {
			RepeatCharge repeatCharge=Create("2026-05-31",1,"2026-05-31","2026-08-31");
			Assert.AreEqual("2026-11-30",Run(repeatCharge,"2026-11-30"));
			Assert.AreEqual("2027-02-28",Run(repeatCharge,"2027-03-01"));
			Assert.AreEqual("2027-05-31",Run(repeatCharge,"2027-05-31"));
		}

		///<summary>A manual charge is a charge too: the months go on from its month, the day stays the start date's.</summary>
		[TestMethod]
		public void AManualCharge_IsTheLastCharge() {
			RepeatCharge repeatCharge=Create("2026-01-01",1,"2026-09-01","2026-12-14");
			Assert.AreEqual("",Run(repeatCharge,"2026-12-28"),"2026-12-01 is not charged beside it.");
			Assert.AreEqual("",Run(repeatCharge,"2027-02-28"));
			Assert.AreEqual("2027-03-01",Run(repeatCharge,"2027-03-01"));
		}

		///<summary>Staff who move the start date past the last charge begin again from there; a stop date holds for the new dates too.</summary>
		[TestMethod]
		public void ANewStartDate_AndAStopDate() {
			RepeatCharge repeatCharge=Create("2026-01-01",1,"2026-09-01");
			repeatCharge.DateStart=Day("2026-10-15");
			RepeatCharges.Update(repeatCharge);
			Assert.AreEqual("2026-10-15",Run(repeatCharge,"2026-10-15"));
			repeatCharge.DateStop=Day("2027-01-14");
			RepeatCharges.Update(repeatCharge);
			Assert.AreEqual("",Run(repeatCharge,"2027-01-20"),"2027-01-15 is after the stop date.");
			repeatCharge.DateStop=Day("2027-01-15");
			RepeatCharges.Update(repeatCharge);
			Assert.AreEqual("2027-01-15",Run(repeatCharge,"2027-01-20"),"The stop date itself is charged.");
		}

		///<summary>Two charges of one patient with the same code and amount: each counts from its own last charge.</summary>
		[TestMethod]
		public void TwoCharges_EachFromItsOwn() {
			RepeatCharge repeatCharge=Create("2026-01-01",1,"2026-09-01");
			RepeatCharge repeatCharge2=repeatCharge.Copy();
			repeatCharge2.RepeatChargeNum=RepeatCharges.Insert(repeatCharge2);
			RepeatCharges.AddProcForRepeatCharge(repeatCharge2,Day("2026-10-01"),Day("2026-10-01"),OrthoCaseProcedureLinker.CreateOneForPatient(repeatCharge.PatNum));
			Assert.AreEqual("2026-12-01",Run(repeatCharge,"2026-12-20"));
			Assert.AreEqual("2027-01-01",Run(repeatCharge,"2027-01-01"));
		}

		///<summary>As before: monthly and yearly charges are counted from the start date, whatever the last charge.</summary>
		[TestMethod]
		public void MonthlyAndYearly_AsBefore() {
			RepeatCharge repeatCharge=new RepeatCharge { ProcCode=PROC_CODE,ChargeAmt=40,ChargeAmtAlt=-1,DateStart=Day("2025-03-10"),IsEnabled=true };
			foreach(DateTime dateLastCharge in new[] { DateTime.MinValue,Day("2026-01-10") }) {
				repeatCharge.Frequency=EnumRepeatChargeFrequency.Monthly;
				CollectionAssert.AreEqual(new List<DateTime> { Day("2026-02-10"),Day("2026-03-10") },
					RepeatCharges.GetBillingDatesHelper(repeatCharge,Day("2026-03-20"),dateLastCharge:dateLastCharge));
				repeatCharge.Frequency=EnumRepeatChargeFrequency.Annually;
				CollectionAssert.AreEqual(new List<DateTime> { Day("2026-03-10") },RepeatCharges.GetBillingDatesHelper(repeatCharge,Day("2026-03-20"),dateLastCharge:dateLastCharge));
			}
		}
	}
}
