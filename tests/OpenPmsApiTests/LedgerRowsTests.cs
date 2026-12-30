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
using OpenPmsDentalBusiness.Api.Ledger;
using Adjustment=OpenPmsDentalBusiness.Adjustment;
using Payment=OpenPmsDentalBusiness.Payment;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
using PayPlanLink=OpenPmsDentalBusiness.PayPlanLink;
using PaySplit=OpenPmsDentalBusiness.PaySplit;
using RepeatCharge=OpenPmsDentalBusiness.RepeatCharge;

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

		[TestMethod]
		public void Payments_OfAPatient_AndTheSplitsOfOne() {
			long payNum=_kit.Add<Payment>(new JsonObject { ["PatNum"]=PATIENT,["PayType"]=9 });
			long payNumTransfer=_kit.Add<Payment>(new JsonObject { ["PatNum"]=PATIENT,["PayType"]=0 });
			_kit.Add<Payment>(new JsonObject { ["PatNum"]=77,["PayType"]=0 });
			long splitNum=_kit.Add<PaySplit>(new JsonObject { ["PatNum"]=PATIENT,["PayNum"]=payNum,["PayPlanChargeNum"]=61 });
			long splitNumTransfer=_kit.Add<PaySplit>(new JsonObject { ["PatNum"]=GUARANTOR,["PayNum"]=payNumTransfer });
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { payNum,payNumTransfer },Payments.Refresh(PATIENT).Select(x => x.PayNum).ToList());
			CollectionAssert.AreEqual(new[] { payNumTransfer },Payments.GetTransfers(new List<long> { PATIENT,GUARANTOR }).Select(x => x.PayNum).ToList());
			CollectionAssert.AreEqual(new[] { splitNum },PaySplits.GetForPayment(payNum).Select(x => x.SplitNum).ToList());
			CollectionAssert.AreEqual(new[] { splitNum,splitNumTransfer },PaySplits.GetForPats(new List<long> { PATIENT,GUARANTOR }).Select(x => x.SplitNum).ToList());
			CollectionAssert.AreEqual(new[] { splitNum },PaySplits.GetForPayPlanCharges(new List<long> { 61 }).Select(x => x.SplitNum).ToList());
			CollectionAssert.AreEqual(new[] { splitNum,splitNumTransfer },PaySplits.GetForPayments(new List<long> { payNumTransfer,payNum }).Select(x => x.SplitNum).ToList());
			Assert.AreEqual(6,_kit.TakeRequests().Count);
			Assert.AreEqual(0,PaySplits.GetForPayment(0).Count+PaySplits.GetForPayPlanCharges(new List<long> { 0 }).Count+Payments.Refresh(0).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count,"0 is nobody's.");
		}

		///<summary>What a payment without splits is divided by: the patient first, then the family by number; insurance counts only while its claim is out.</summary>
		[TestMethod]
		public void WhatAFamilyOwes_LessWhatInsuranceIsExpectedToPay() {
			long patNum=_kit.Add<Patient>(new JsonObject { ["LName"]="Sampleton",["FName"]="Anna",["EstBalance"]=100 });
			long patNumChild=_kit.Add<Patient>(new JsonObject { ["LName"]="Sampleton",["FName"]="Ben",["Guarantor"]=patNum,["EstBalance"]=40 });
			_kit.Add<Patient>(new JsonObject { ["LName"]="Fictional",["FName"]="Carl",["Guarantor"]=77,["EstBalance"]=9 });
			long patNumThird=_kit.Add<Patient>(new JsonObject { ["LName"]="Sampleton",["FName"]="Dora",["Guarantor"]=patNum,["EstBalance"]=12 });
			foreach((string status,double insPayEst) in new[] { ("NotReceived",25.5),("NotReceived",4.5),("Received",60.0),("Estimate",7.0) }) {
				_kit.Add<OpenPmsDentalBusiness.ClaimProc>(new JsonObject { ["PatNum"]=patNumChild,["Status"]=status,["InsPayEst"]=insPayEst,["WriteOff"]=1 });
			}
			string Read(bool isFamily,bool isInsuranceSubtracted) => string.Join(" ",LedgerRows.GetEstBalances(patNumChild,isFamily,isInsuranceSubtracted).Select(x => x.PatNum+":"+x.EstBalance));
			_kit.TakeRequests();
			Assert.AreEqual(patNumChild+":8",Read(false,true));
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			Assert.AreEqual(patNumThird+":12 "+patNumChild+":40",string.Join(" ",LedgerRows.GetEstBalances(patNumThird,true,false).Select(x => x.PatNum+":"+x.EstBalance)),"The one who pays comes first.");
			Assert.AreEqual(patNumChild+":40",Read(false,false));
			Assert.AreEqual(0,LedgerRows.GetEstBalances(0,true,true).Count+LedgerRows.GetEstBalances(999999,true,true).Count);
		}

		[TestMethod]
		public void APaymentPlan_ItsChargesItsProductionAndWhatWasPaid() {
			long planNum=_kit.Add<PayPlan>(new JsonObject { ["PatNum"]=PATIENT,["Guarantor"]=GUARANTOR });
			long planNumOther=_kit.Add<PayPlan>(new JsonObject { ["PatNum"]=77,["Guarantor"]=78 });
			long AddCharge(long payPlanNum,string date) => _kit.Add<PayPlanCharge>(new JsonObject { ["PayPlanNum"]=payPlanNum,["ChargeDate"]=date,["ChargeType"]="Debit",["Principal"]=10 });
			long late=AddCharge(planNum,"2026-11-20");
			long early=AddCharge(planNum,"2026-10-20");
			long other=AddCharge(planNumOther,"2026-11-01");
			long linkOfProcedure=_kit.Add<PayPlanLink>(new JsonObject { ["PayPlanNum"]=planNum,["LinkType"]="Procedure",["FKey"]=41 });
			long linkOfAdjustment=_kit.Add<PayPlanLink>(new JsonObject { ["PayPlanNum"]=planNumOther,["LinkType"]="Adjustment",["FKey"]=41 });
			_kit.Add<PaySplit>(new JsonObject { ["PayPlanNum"]=planNum,["SplitAmt"]=12.5 });
			_kit.Add<PaySplit>(new JsonObject { ["PayPlanNum"]=planNum,["SplitAmt"]=-2.25 });
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { early,late },PayPlanCharges.GetForPayPlan(planNum).Select(x => x.PayPlanChargeNum).ToList());
			CollectionAssert.AreEqual(new[] { early,other,late },PayPlanCharges.GetForPayPlans(new List<long> { planNum,planNumOther }).Select(x => x.PayPlanChargeNum).ToList());
			CollectionAssert.AreEqual(new[] { early,late },PayPlanCharges.GetForPayPlans(new List<long> { planNum,planNumOther },new List<long> { GUARANTOR }).Select(x => x.PayPlanChargeNum).ToList(),"of the guarantor's plans");
			CollectionAssert.AreEqual(new[] { late,early },PayPlanCharges.GetMany(new List<long> { early,late }).Select(x => x.PayPlanChargeNum).ToList());
			Assert.AreEqual(planNum,PayPlanCharges.GetOne(late).PayPlanNum);
			CollectionAssert.AreEqual(new[] { linkOfProcedure },PayPlanLinks.GetListForPayplan(planNum).Select(x => x.PayPlanLinkNum).ToList());
			CollectionAssert.AreEqual(new[] { linkOfProcedure,linkOfAdjustment },PayPlanLinks.GetForPayPlans(new List<long> { planNum,planNumOther }).Select(x => x.PayPlanLinkNum).ToList());
			CollectionAssert.AreEqual(new[] { linkOfAdjustment },PayPlanLinks.GetForFKeysAndLinkType(new List<long> { 41 },PayPlanLinkType.Adjustment).Select(x => x.PayPlanLinkNum).ToList(),"A procedure can have the same number.");
			Assert.AreEqual(9,_kit.TakeRequests().Count,"one each, and the plans for the guarantor's");
			Assert.AreEqual(10.25,PayPlans.GetAmtPaid(PayPlans.GetOne(planNum)));
			Assert.AreEqual(20-10.25,PayPlans.GetBalance(planNum));
			_kit.TakeRequests();
			Assert.AreEqual(0,PayPlanCharges.GetForPayPlan(0).Count+PayPlanLinks.GetListForPayplan(0).Count+(int)PayPlans.GetAmtPaid(new PayPlan()));
			Assert.IsNull(PayPlanCharges.GetOne(0));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>What is on a plan already: adjustments by the links, procedures of an older plan by its credits. And what was paid on an adjustment.</summary>
		[TestMethod]
		public void WhatIsOnAPlan_AndWhatWasPaidOnAnAdjustment() {
			_kit.Add<PayPlanLink>(new JsonObject { ["PayPlanNum"]=5,["LinkType"]="Adjustment",["FKey"]=41 });
			_kit.Add<PayPlanLink>(new JsonObject { ["PayPlanNum"]=5,["LinkType"]="Procedure",["FKey"]=42 });
			long credit=_kit.Add<PayPlanCharge>(new JsonObject { ["PayPlanNum"]=6,["ProcNum"]=42,["ChargeType"]="Credit",["Principal"]=10 });
			_kit.Add<PayPlanCharge>(new JsonObject { ["PayPlanNum"]=6,["ProcNum"]=42,["ChargeType"]="Debit",["Principal"]=10 });
			_kit.Add<PaySplit>(new JsonObject { ["PayNum"]=71,["AdjNum"]=41,["SplitAmt"]=12.5 });
			_kit.Add<PaySplit>(new JsonObject { ["PayNum"]=72,["AdjNum"]=41,["SplitAmt"]=2.5 });
			_kit.TakeRequests();
			CollectionAssert.AreEqual(new[] { 41L },PayPlanLinks.GetListForLinkTypeAndFKeys(PayPlanLinkType.Adjustment,new List<long> { 41,42 }));
			CollectionAssert.AreEqual(new[] { credit },PayPlanCharges.GetPatientPayPlanCreditsForProcs(new List<long> { 42 }).Select(x => x.PayPlanChargeNum).ToList());
			Assert.AreEqual(15.0,Adjustments.GetAmtAllocated(41,0));
			Assert.AreEqual(2.5,Adjustments.GetAmtAllocated(41,71),"The payment on the screen aside.");
			Assert.AreEqual(4,_kit.TakeRequests().Count);
			Assert.AreEqual(0,PayPlanLinks.GetListForLinkTypeAndFKeys(PayPlanLinkType.Adjustment,new List<long>()).Count+PayPlanCharges.GetPatientPayPlanCreditsForProcs(new List<long>()).Count
				+PayPlanPeriodsSkipped.GetDates(0).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>A charge that starts tomorrow, or that ended yesterday, is not active.</summary>
		[TestMethod]
		public void InstallmentPlans_AndRepeatingCharges() {
			long installmentPlanNum=_kit.Add<InstallmentPlan>(new JsonObject { ["PatNum"]=GUARANTOR,["MonthlyPayment"]=25 });
			_kit.Add<InstallmentPlan>(new JsonObject { ["PatNum"]=GUARANTOR,["MonthlyPayment"]=30 });
			Assert.AreEqual(25,InstallmentPlans.GetOneForFam(GUARANTOR).MonthlyPayment,"The first of two.");
			Assert.IsNull(InstallmentPlans.GetOneForFam(PATIENT));
			Assert.AreEqual(GUARANTOR,InstallmentPlans.GetOne(installmentPlanNum).PatNum);
			string ToText(int days) => System.DateTime.Today.AddDays(days).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
			long AddCharge(long patNum,string procCode,int daysStart,int? daysStop) => _kit.Add<RepeatCharge>(new JsonObject { ["PatNum"]=patNum,["ProcCode"]=procCode,["DateStart"]=ToText(daysStart),
				["DateStop"]=daysStop==null ? null : ToText(daysStop.Value) });
			AddCharge(1,"D1110",1,null);
			AddCharge(1,"D1110",-9,-1);
			AddCharge(2,"D1110",-9,null);
			AddCharge(3,"D1110",0,0);
			long ofPrescriptions=AddCharge(4,"Z100",-9,null);
			AddCharge(4,"Z10",-9,null);
			CollectionAssert.AreEqual(new[] { false,true,true,false },new long[] { 1,2,3,0 }.Select(RepeatCharges.ActiveRepeatChargeExists).ToList());
			CollectionAssert.AreEqual(new[] { ofPrescriptions },RepeatCharges.GetForErx().Select(x => x.RepeatChargeNum).ToList());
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
			Assert.AreEqual(PATIENT,Adjustments.GetOne(other).PatNum);
			CollectionAssert.AreEqual(new[] { late,early,other },Adjustments.GetAdjustForPats(new List<long> { PATIENT }).Select(x => x.AdjNum).ToList(),"by number");
			_kit.TakeRequests();
			Assert.IsNull(Adjustments.GetOne(0));
			Assert.AreEqual(0,Adjustments.GetForProcs(new List<long>()).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
	}
}
