// EMPTY-DATES (docs/port-notes/EMPTY-DATES.md, "A billing cycle day of 0"): a patient whose BillingCycleDay is 0 is billed on the 1st. A date with day 0 threw: in the run it stopped the charges of
// everybody after the patient, in the list of recurring charges it stopped the whole list. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2RECURTests {
	[TestClass]
	public class BillingCycleDayTests {
		///<summary>A synthetic code (not a CDT code).</summary>
		private const string PROC_CODE="M2RC3";
		private static readonly DateTime _dateRun=new DateTime(2026,3,20,9,30,0);

		[TestInitialize]
		public void TestInitialize() {
			RecurDb.Begin();
			Security.CurUser=Security.CurUser??new Userod();
			ProcedureCodeT.CreateProcCode(PROC_CODE,descript:"Synthetic membership fee");
			ProcedureCodes.RefreshCache();
			Prefs.UpdateBool(PrefName.RepeatingChargesAllowBackdating,true);
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,true);
			//The run takes every repeating charge in the database, the list every card; each test starts from none.
			foreach(RepeatCharge repeatCharge in RepeatCharges.Refresh(0)) {
				RepeatCharges.Delete(repeatCharge);
			}
			CreditCardT.ClearCreditCardTable();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(RecurDb.SkipReason!=null) {
				return;
			}
			Prefs.UpdateBool(PrefName.BillingUseBillingCycleDay,false);
			CreditCardT.ClearCreditCardTable();
		}

		private static Patient NewPatient(int billingCycleDay) {
			Patient patient=RecurDb.CreatePatient("CycleDay");
			DataCore.NonQ("UPDATE patient SET BillingCycleDay="+billingCycleDay+" WHERE PatNum="+patient.PatNum);
			return Patients.GetPat(patient.PatNum);
		}

		private static RepeatCharge MakeRepeatCharge(DateTime dateStart,DateTime dateStop=default,EnumRepeatChargeFrequency frequency=EnumRepeatChargeFrequency.Monthly) {
			return new RepeatCharge { ProcCode=PROC_CODE,ChargeAmt=40,ChargeAmtAlt=-1,DateStart=dateStart,DateStop=dateStop,IsEnabled=true,Frequency=frequency };
		}

		private static string Text(IEnumerable<DateTime> dates) {
			return string.Join(", ",dates.OrderBy(x => x).Select(x => x.ToString("yyyy-MM-dd")));
		}

		[TestMethod]
		public void GetBillingDay_IsNeverBelowOne() {
			Assert.AreEqual("1 1 1 2 31",string.Join(" ",new[] { -3,0,1,2,31 }.Select(x => Patients.GetBillingDay(x))));
		}

		[TestMethod]
		public void BillingDates_OfDayZero_AreThoseOfTheFirst() {
			foreach(EnumRepeatChargeFrequency frequency in new[] { EnumRepeatChargeFrequency.Monthly,EnumRepeatChargeFrequency.Quarterly,EnumRepeatChargeFrequency.Annually }) {
				RepeatCharge repeatCharge=MakeRepeatCharge(new DateTime(2025,2,10),frequency:frequency);
				List<DateTime> listDates=RepeatCharges.GetBillingDatesHelper(repeatCharge,_dateRun,0);
				Assert.AreEqual(Text(RepeatCharges.GetBillingDatesHelper(repeatCharge,_dateRun,1)),Text(listDates),frequency.ToString());
				Assert.IsTrue(listDates.Count>0 && listDates.All(x => x.Day==1),frequency.ToString());
			}
			//Started on the 1st, so there is no partial month after the stop date: the day is read as 1 there too, not only in the dates.
			Assert.AreEqual("2026-03-01",Text(RepeatCharges.GetBillingDatesHelper(MakeRepeatCharge(new DateTime(2026,1,1),new DateTime(2026,3,15)),new DateTime(2026,4,5),0)));
		}

		///<summary>One such patient among others: everybody gets their charges, and a second run finds them and makes none.</summary>
		[TestMethod]
		public void TheRun_ChargesEverybody_WithADayZeroAmongThem() {
			List<Patient> listPatients=new[] { 5,0,12 }.Select(x => NewPatient(x)).ToList();
			foreach(Patient patient in listPatients) {
				RepeatCharge repeatCharge=MakeRepeatCharge(new DateTime(2025,3,10));
				repeatCharge.PatNum=patient.PatNum;
				RepeatCharges.Insert(repeatCharge);
			}
			for(int i=0;i<2;i++) {
				RepeatChargeResult result=RepeatCharges.RunRepeatingCharges(_dateRun,doComputeAging:false);
				Assert.AreEqual("",result.ErrorMsg.ToString());
				Assert.AreEqual(i==0 ? 6 : 0,result.ProceduresAddedCount,"run "+(i+1));
				Assert.AreEqual("2026-02-05, 2026-03-05 | 2026-02-01, 2026-03-01 | 2026-02-12, 2026-03-12",string.Join(" | ",listPatients.Select(x => Text(Procedures.Refresh(x.PatNum).Select(y => y.ProcDate)))));
			}
		}

		[TestMethod]
		public void TotalRecurringCharges_OfDayZero_IsThatOfTheFirst() {
			Patient patient=NewPatient(0);
			ProcedureT.CreateProcedure(patient,PROC_CODE,ProcStat.C,"",40,procDate:DateTime.Today);
			ProcedureT.CreateProcedure(patient,PROC_CODE,ProcStat.C,"",15,procDate:DateTime.Today.AddMonths(-3));
			Assert.AreEqual(40,CreditCards.TotalRecurringCharges(patient.PatNum,PROC_CODE,1));
			Assert.AreEqual(40,CreditCards.TotalRecurringCharges(patient.PatNum,PROC_CODE,0));
			Assert.AreEqual(40,CreditCards.TotalRecurringCharges(patient.PatNum,PROC_CODE,40),"a day above 31 was no problem before either");
		}

		///<summary>The list of cards to charge: a patient with day 0 has their card in it, and so has everybody else.</summary>
		[TestMethod]
		public void FillCharges_HasEverybodysCard_WithADayZeroAmongThem() {
			List<long> listPatNums=new List<long>();
			foreach(int billingCycleDay in new[] { 1,0,1 }) {
				Patient patient=NewPatient(billingCycleDay);
				ProcedureT.CreateProcedure(patient,PROC_CODE,ProcStat.C,"",40,procDate:DateTime.Today);
				DataCore.NonQ("UPDATE patient SET BalTotal=40 WHERE PatNum="+patient.PatNum);
				CreditCardT.CreateCard(patient.PatNum,100,DateTime.Today.AddMonths(-3),0,authorizedProcs:PROC_CODE);
				listPatNums.Add(patient.PatNum);
			}
			List<RecurringChargeData> listRecurringChargeDatas=new RecurringChargerator(new TestLog(),true).FillCharges(new List<Clinic>());
			CollectionAssert.AreEquivalent(listPatNums,listRecurringChargeDatas.Select(x => x.RecurringCharge.PatNum).ToList());
			Assert.IsTrue(listRecurringChargeDatas.All(x => x.RecurringCharge.ChargeAmt==40));
		}

		///<summary>The windows show the day the charges use. (Edit Repeating Charge: tests/BPROCTests/BillingCycleDayWindowDbTests.cs.)</summary>
		[TestMethod]
		public void Source_TheAccountShowsTheDayThatIsUsed() {
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","ControlAccount.cs")));
			StringAssert.Contains(source,"\" - Billing Day \"+Patients.GetBillingDay(_patient.BillingCycleDay);");
		}
	}
}
