// PLAN-RECKON (docs/specs/payment-plans-reckoning.md, section 5): what an older payment plan with interest and adjustments asks for, where the program works it out itself. Made-up amounts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace PayPlanTests {
	[TestClass]
	public class PayPlanAskedTests {
		private PayPlan _payPlan;
		private DateTime _dateFirst;

		[TestInitialize]
		public void TestInitialize() {
			PayPlanDb.Begin();
			Security.CurUser=Security.CurUser??new Userod();
			_dateFirst=DateTime.Today.AddMonths(-11);
			Patient patient=PayPlanDb.CreatePatient("Asked");
			_payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,0,_dateFirst);
		}

		private PayPlanCharge Add(PayPlanChargeType payPlanChargeType,int month,double principal,double interest=0,long provNum=0) {
			PayPlanCharge payPlanCharge=new PayPlanCharge { PayPlanNum=_payPlan.PayPlanNum,PatNum=_payPlan.PatNum,Guarantor=_payPlan.PatNum,ChargeDate=_dateFirst.AddMonths(month),Principal=principal,Interest=interest,ProvNum=provNum,
				Note=principal<0 && interest==0 ? "Adjustment" : "",ChargeType=payPlanChargeType };
			PayPlanCharges.Insert(payPlanCharge);
			return payPlanCharge;
		}

		private List<AccountEntry> GetAsked() {
			return PaymentEdit.ConstructAndLinkChargeCredits(_payPlan.PatNum).ListAccountEntries.FindAll(x => x.PayPlanNum==_payPlan.PayPlanNum);
		}

		private static decimal GetAsked(List<AccountEntry> listAccountEntries,PayPlanCharge payPlanCharge) {
			return listAccountEntries.Where(x => x.PayPlanChargeNum==payPlanCharge.PayPlanChargeNum).Sum(x => x.AmountEnd);
		}

		///<summary>Three charges of 100.00 and 10.00 interest, 50.00 taken off the third. The work of one provider is 200.00 less the 50.00, of the other 100.00. It asked for 310.00, 180.00 of them for the first provider.</summary>
		[TestMethod]
		public void AdjustmentOnADay_TakesItsPrincipal_AndNoInterestCountsAsPrincipal() {
			long provNumA=ProviderT.CreateProvider("AskA");
			long provNumB=ProviderT.CreateProvider("AskB");
			Add(PayPlanChargeType.Credit,0,200,provNum:provNumA);
			Add(PayPlanChargeType.Credit,0,-50,provNum:provNumA);
			Add(PayPlanChargeType.Credit,0,100,provNum:provNumB);
			List<PayPlanCharge> listPayPlanCharges=Enumerable.Range(0,3).Select(x => Add(PayPlanChargeType.Debit,x,100,10,provNumA)).ToList();
			Add(PayPlanChargeType.Debit,2,-50,provNum:provNumA);
			List<AccountEntry> listAccountEntries=GetAsked();
			CollectionAssert.AreEqual(new[] { 110m,110m,60m },listPayPlanCharges.Select(x => GetAsked(listAccountEntries,x)).ToArray());
			List<AccountEntry> listPrincipal=listAccountEntries.FindAll(x => ((FauxAccountEntry)x).Interest==0);
			Assert.AreEqual(150m,listPrincipal.Where(x => x.ProvNum==provNumA).Sum(x => x.AmountEnd));
			Assert.AreEqual(100m,listPrincipal.Where(x => x.ProvNum==provNumB).Sum(x => x.AmountEnd));
			Assert.AreEqual(30m,listAccountEntries.Except(listPrincipal).Sum(x => x.AmountEnd));
		}

		///<summary>1,200.00 in 12 payments with 5 percent interest, as the program makes the schedule, and 50.00 taken off the third payment: each payment asks for its own principal and interest, and only the third for 50.00 less.</summary>
		[TestMethod]
		public void TwelvePayments_EachAsksForItsOwn() {
			List<PayPlanCharge> listPayPlanCharges=new List<PayPlanCharge>();
			PayPlanEdit.CreateScheduleCharges(new PayPlanTerms { APR=5,DateAgreement=_dateFirst,DateFirstPayment=_dateFirst,DateInterestStart=_dateFirst,Frequency=PayPlanFrequency.Monthly,PaySchedule=PaymentSchedule.Monthly,
				PayCount=12,PrincipalAmount=1200,RoundDec=2,PeriodPayment=PayPlanEdit.CalculatePeriodPayment(5,PayPlanFrequency.Monthly,0,12,2,1200,0) },_payPlan,Patients.GetFamily(_payPlan.PatNum),0,0,listPayPlanCharges);
			Assert.AreEqual(12,listPayPlanCharges.Count);
			Assert.IsTrue(listPayPlanCharges.Sum(x => x.Interest)>0);
			listPayPlanCharges.ForEach(x => PayPlanCharges.Insert(x));
			Add(PayPlanChargeType.Credit,0,1200);
			Add(PayPlanChargeType.Credit,2,-50);
			PayPlanCharge payPlanChargeAdjustment=Add(PayPlanChargeType.Debit,2,-50);
			payPlanChargeAdjustment.ChargeDate=listPayPlanCharges[2].ChargeDate;
			PayPlanCharges.Update(payPlanChargeAdjustment);
			List<AccountEntry> listAccountEntries=GetAsked();
			for(int i=0;i<12;i++) {
				decimal own=(decimal)listPayPlanCharges[i].Principal+(decimal)listPayPlanCharges[i].Interest;
				Assert.AreEqual(listPayPlanCharges[i].ChargeDate>DateTime.Today ? 0 : own-(i==2 ? 50 : 0),GetAsked(listAccountEntries,listPayPlanCharges[i]),"payment "+(i+1));
			}
		}

		///<summary>Recalculate with Prepay can leave a charge with a small principal below 0 beside its interest. 8.43 are due for it, and the next payment is not asked for more.</summary>
		[TestMethod]
		public void PrincipalBelow0BesideInterest_ComesOffItsOwnInterest() {
			Add(PayPlanChargeType.Credit,0,300);
			PayPlanCharge[] arrayPayPlanCharges={ Add(PayPlanChargeType.Debit,0,100,10),Add(PayPlanChargeType.Debit,1,-8.01,16.44),Add(PayPlanChargeType.Debit,2,100,5),Add(PayPlanChargeType.Debit,3,108.01,2) };
			List<AccountEntry> listAccountEntries=GetAsked();
			CollectionAssert.AreEqual(new[] { 110m,8.43m,105m,110.01m },arrayPayPlanCharges.Select(x => GetAsked(listAccountEntries,x)).ToArray());
		}

		///<summary>What is more than its day is still taken off the plan, of its principal.</summary>
		[TestMethod]
		public void AdjustmentLargerThanItsDay_TheRestComesOffThePlan() {
			Add(PayPlanChargeType.Credit,0,300);
			Add(PayPlanChargeType.Credit,0,-150);
			PayPlanCharge[] arrayPayPlanCharges={ Add(PayPlanChargeType.Debit,0,100,10),Add(PayPlanChargeType.Debit,1,100,10),Add(PayPlanChargeType.Debit,2,100,10) };
			Add(PayPlanChargeType.Debit,0,-150);
			List<AccountEntry> listAccountEntries=GetAsked();
			Assert.AreEqual(0,GetAsked(listAccountEntries,arrayPayPlanCharges[0]));
			Assert.AreEqual(180m,listAccountEntries.Sum(x => x.AmountEnd));
		}
	}
}
