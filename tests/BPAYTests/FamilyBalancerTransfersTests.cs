// The Family Balancer's Delete All Transfers, and money without a payment type: what counts as an income transfer. The fault: a payment of 100 without a type was deleted as a transfer, could not be saved in
// Edit Payment unless its amount was taken away, and was left out of the aging report without income transfers. The program's own rows on a scratch database; the run in the OpenPMS API: BillingChargesTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class FamilyBalancerTransfersTests {
		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			Security.CurUser=Security.CurUser??new Userod();
		}

		internal static Payment AddPayment(long patNum,double payAmt,long payType,params double[] arraySplitAmts) {
			Payment payment=PaymentT.MakePaymentNoSplits(patNum,payAmt,DateTime.Today.AddDays(-3),payType:payType);
			foreach(double splitAmt in arraySplitAmts) {
				PaySplitT.CreateOne(patNum,splitAmt,payment.PayNum,PrefC.GetLong(PrefName.PracticeDefaultProv),datePay:payment.PayDate);
			}
			return payment;
		}

		private static string GetPayNums(long patNum) {
			return string.Join(",",Payments.Refresh(patNum).Select(x => x.PayNum).OrderBy(x => x));
		}

		[TestMethod]
		public void OnlyWhatMovesMoneyAndBringsNone_IsDeleted_EachWithItsLine() {
			long payType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum;
			long patNum=BPayDb.CreatePatient("Transfers").PatNum;
			Payment transfer=AddPayment(patNum,0,0,0.1,0.2,-0.3);//as doubles they don't add up to 0
			Payment money=AddPayment(patNum,100,0,100);
			Payment moneySplitInItself=AddPayment(patNum,100,0,100,-100);
			Payment unbalanced=AddPayment(patNum,0,0,50);
			Payment typedTransfer=AddPayment(patNum,0,payType,20,-20);
			Payment typedMoney=AddPayment(patNum,100,payType,100,-100);
			Payment declined=AddPayment(patNum,0,payType,0);
			Payment card=AddPayment(patNum,0,payType,30,-30);
			DataCore.NonQ("UPDATE payment SET PaymentSource="+POut.Int((int)CreditCardSource.PayConnect)+" WHERE PayNum="+POut.Long(card.PayNum));
			CollectionAssert.AreEqual(new[] { transfer.PayNum },Payments.GetPayNumsForTransfers(false,patNum));
			CollectionAssert.AreEquivalent(new[] { transfer.PayNum,typedTransfer.PayNum },Payments.GetPayNumsForTransfers(true,patNum));
			PaymentEdit.DeleteTransfersForFamily(new List<long> { patNum });
			Assert.AreEqual(string.Join(",",new[] { money,moneySplitInItself,unbalanced,typedTransfer,typedMoney,declined,card }.Select(x => x.PayNum)),GetPayNums(patNum));
			PaymentEdit.DeleteTransfersForFamily(new List<long> { patNum },isPayTypeIgnored:true);
			Assert.AreEqual(string.Join(",",new[] { money,moneySplitInItself,unbalanced,typedMoney,declined,card }.Select(x => x.PayNum)),GetPayNums(patNum));
			DataTable table=DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+POut.Long(patNum)+" AND LogText LIKE 'Income transfer deleted by the Family Balancer tool%' ORDER BY SecurityLogNum");
			Assert.AreEqual(2,table.Rows.Count);
			StringAssert.Contains(table.Rows[0][0].ToString()!,transfer.PayNum.ToString());
			StringAssert.Contains(table.Rows[1][0].ToString()!,typedTransfer.PayNum.ToString());
		}

		[TestMethod]
		public void MoneyWithoutAType_IsNoTransfer() {
			Assert.IsTrue(Payments.IsIncomeTransfer(new Payment()));
			Assert.IsFalse(Payments.IsIncomeTransfer(new Payment { PayAmt=100 }));
			Assert.IsFalse(Payments.IsIncomeTransfer(new Payment { PayAmt=-100 }));
			Assert.IsFalse(Payments.IsIncomeTransfer(new Payment { PayType=5 }));
			Assert.AreEqual("Income Transfer",Payments.GetPaymentTypeDesc(new Payment()));
			Assert.AreEqual("None",Payments.GetPaymentTypeDesc(new Payment { PayAmt=100 }));
		}

		///<summary>The aging report without income transfers: the patient has paid, and was shown as owing all of it.</summary>
		[TestMethod]
		public void AgingWithoutTransfers_StillHasTheMoney() {
			Patient patient=BPayDb.CreatePatient("AgingTypeless");
			BPayDb.CreateProcedure(patient,ProcStat.C,100);
			AddPayment(patient.PatNum,60,0,60);
			AddPayment(patient.PatNum,0,0,40,-40);
			DataRow row=DataCore.GetTable(Ledgers.GetAgingQueryString(DateTime.Today,new List<long> { patient.PatNum },doExcludeIncomeTransfers:true)).Rows.Cast<DataRow>()
				.Single(x => PIn.Long(x["PatNum"].ToString())==patient.PatNum);
			Assert.AreEqual(40,PIn.Double(row["BalTotal"].ToString()),0.001);
		}
	}

	public partial class CardChargeWindowTests {
		///<summary>It opened as an income transfer, with the box grey: "Amount must be zero for a transfer." was all that Save said.</summary>
		[TestMethod]
		public void StoredPaymentWithoutAType_WithAnAmount_GetsItsType() {
			Patient patient=BPayDb.CreatePatient("Typeless");
			Payment payment=FamilyBalancerTransfersTests.AddPayment(patient.PatNum,100,0,100);
			Payment paymentTransfer=FamilyBalancerTransfersTests.AddPayment(patient.PatNum,0,0,40,-40);
			bool? isSaved=null;
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false);
				LedgerWindowRig.WithOpen(formPayment,() => {
					Assert.IsFalse(LedgerWindowRig.Get<OpenPmsDental.UI.CheckBox>(formPayment,"checkPayTypeNone").Checked);
					isSaved=(bool?)LedgerWindowRig.Call(formPayment,"SavePaymentToDb");
					Assert.AreEqual(false,isSaved,"Without a type it is not saved.");
					LedgerWindowRig.Get<OpenPmsDental.UI.ListBox>(formPayment,"listPayType").SelectedIndex=0;
					isSaved=(bool?)LedgerWindowRig.Call(formPayment,"SavePaymentToDb");
				});
				FormPayment formPaymentTransfer=new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(paymentTransfer.PayNum),false);
				LedgerWindowRig.WithOpen(formPaymentTransfer,() => Assert.IsTrue(LedgerWindowRig.Get<OpenPmsDental.UI.CheckBox>(formPaymentTransfer,"checkPayTypeNone").Checked));
			},text => DialogResult.OK);
			StringAssert.Contains(string.Join("\n",listMessages),"A payment type must be selected.");
			Assert.AreEqual(true,isSaved,string.Join("\n",listMessages));
			Payment paymentStored=Payments.GetPayment(payment.PayNum);
			Assert.AreEqual((Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum,100d),(paymentStored.PayType,paymentStored.PayAmt));
		}
	}
}
