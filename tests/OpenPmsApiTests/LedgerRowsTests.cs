// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain readers of payments, splits, payment plans and adjustments through the OpenPMS API, against the fake API's rows, with the questions counted.
// That both ways give the same rows is the trial's (tests/ApiTrialTests/Reads/PlainReads.cs). No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Adjustment=OpenPmsDentalBusiness.Adjustment;
using Payment=OpenPmsDentalBusiness.Payment;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using PaySplit=OpenPmsDentalBusiness.PaySplit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerRowsTests {
		private const long PATIENT=21;
		private const long GUARANTOR=20;
		private PlainRowsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.Ledger);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		[TestMethod]
		public void Payments_AndTheirSplits() {
			long payNumFirst=_kit.Add<Payment>(new JsonObject { ["PatNum"]=PATIENT,["PayAmt"]=50 });
			long payNumSecond=_kit.Add<Payment>(new JsonObject { ["PatNum"]=PATIENT,["PayAmt"]=70 });
			long AddSplit(string column,long num,string datePay) => _kit.Add<PaySplit>(new JsonObject { ["PatNum"]=PATIENT,["PayNum"]=payNumFirst,[column]=num,["DatePay"]=datePay });
			long splitOfAdjustment=AddSplit("AdjNum",31,"2026-11-02");
			long splitOfProcedure=AddSplit("ProcNum",41,"2026-11-02");
			long splitLate=AddSplit("PayPlanNum",51,"2026-11-20");
			long splitEarly=AddSplit("PayPlanNum",51,"2026-11-03");
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { 50.0,70.0 },Payments.GetPayments(new List<long> { payNumSecond,payNumFirst,payNumFirst }).Select(x => x.PayAmt).ToList());
			CollectionAssert.AreEqual(new[] { splitOfAdjustment },PaySplits.GetForAdjustments(new List<long> { 31,0 }).Select(x => x.SplitNum).ToList());
			CollectionAssert.AreEqual(new[] { splitOfProcedure },PaySplits.GetForProcs(new List<long> { 41 }).Select(x => x.SplitNum).ToList());
			CollectionAssert.AreEqual(new[] { splitEarly,splitLate },PaySplits.GetForPayPlans(new List<long> { 51 }).Select(x => x.SplitNum).ToList(),"by their dates");
			Assert.AreEqual(4,_kit.TakeRequests().Count);
			//0 is the number of whoever has none: asked for, it would be every split without an adjustment.
			Assert.AreEqual(0,PaySplits.GetForAdjustments(new List<long> { 0 }).Count+PaySplits.GetForPayPlans(new List<long> { 0 }).Count+Payments.GetPayments(new List<long>()).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>Those of the patients, and those that their guarantor pays for somebody of another family; a plan that is both is there once.</summary>
		[TestMethod]
		public void PaymentPlans_OfPatients_AndOfTheirGuarantor() {
			long Add(long patNum,long guarantor) => _kit.Add<PayPlan>(new JsonObject { ["PatNum"]=patNum,["Guarantor"]=guarantor });
			long own=Add(PATIENT,GUARANTOR);
			long ofAnotherFamily=Add(77,GUARANTOR);
			long paidByAnother=Add(PATIENT,78);
			Add(77,78);
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { own,ofAnotherFamily,paidByAnother },PayPlans.GetForPats(new List<long> { PATIENT,GUARANTOR },GUARANTOR).Select(x => x.PayPlanNum).ToList());
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			CollectionAssert.AreEqual(new[] { own,ofAnotherFamily },PayPlans.GetForPats(null,GUARANTOR).Select(x => x.PayPlanNum).ToList());
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Assert.AreEqual(PATIENT,PayPlans.GetOne(own).PatNum);
			Assert.IsNull(PayPlans.GetOne(999999));
			CollectionAssert.AreEqual(new[] { own,paidByAnother },PayPlans.GetMany(paidByAnother,own).Select(x => x.PayPlanNum).ToList());
		}

		[TestMethod]
		public void Adjustments_ByTheirDates() {
			long Add(string adjDate,long procNum) => _kit.Add<Adjustment>(new JsonObject { ["PatNum"]=PATIENT,["AdjDate"]=adjDate,["ProcNum"]=procNum });
			long late=Add("2026-11-20",41);
			long early=Add("2026-11-02",41);
			long other=Add("2026-11-10",42);
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { early,late },Adjustments.GetForProcs(new List<long> { 41 }).Select(x => x.AdjNum).ToList());
			CollectionAssert.AreEqual(new[] { early,other,late },Adjustments.Refresh(PATIENT).Select(x => x.AdjNum).ToList());
			CollectionAssert.AreEqual(new[] { late,early },Adjustments.GetMany(new List<long> { early,late }).Select(x => x.AdjNum).ToList());
			Assert.AreEqual(3,_kit.TakeRequests().Count);
			Assert.AreEqual(0,Adjustments.GetForProcs(new List<long>()).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
	}
}
