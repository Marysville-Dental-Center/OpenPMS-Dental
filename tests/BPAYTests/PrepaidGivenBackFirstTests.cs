// BUGS-LEDGER-2 (docs/specs/api-ledger.md, section 9, number 89), the fault itself: money paid ahead for planned work, with a hidden unearned type, is given back after the work was completed. This
// file runs alone, and it uses nothing of the fix, so that it also builds without it. Every row is made by the program: the completion moves the prepayment to the work, and the payment is voided,
// refunded or deleted. What the fix adds (an income transfer after it) is taken away again, and what is left are the rows as they were before. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	///<summary>A patient whose planned work is paid ahead with a type that the balance leaves out, and then completed.</summary>
	internal class PrepaidWork:IDisposable {
		public readonly Patient PatientCur;
		public readonly long DefNumType;
		public readonly long PayType;
		private readonly long _tpUnearnedTypeOld;

		///<summary>isHidden false: the office's type for prepayments of planned work is one that the account shows.</summary>
		public PrepaidWork(bool isHidden=true) {
			_tpUnearnedTypeOld=PrefC.GetLong(PrefName.TpUnearnedType);
			DefNumType=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,isHidden ? "Paid ahead hidden" : "Paid ahead shown",isHidden ? "X" : "").DefNum;
			Prefs.UpdateLong(PrefName.TpUnearnedType,DefNumType);
			PayType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum;
			PatientCur=BPayDb.CreatePatient("Prepaid");
		}

		public void Dispose() {
			Prefs.UpdateLong(PrefName.TpUnearnedType,_tpUnearnedTypeOld);
			DataCore.NonQ("DELETE FROM definition WHERE DefNum="+POut.Long(DefNumType));
			Defs.RefreshCache();
		}

		public Procedure Plan(double fee) {
			return BPayDb.CreateProcedure(PatientCur,ProcStat.TP,fee);
		}

		///<summary>One payment for these procedures, each paid in full, some days ago.</summary>
		public Payment PayAhead(int daysAgo,params Procedure[] arrayProcedures) {
			DateTime date=DateTime.Today.AddDays(-daysAgo);
			Payment payment=PaymentT.MakePaymentNoSplits(PatientCur.PatNum,arrayProcedures.Sum(x => x.ProcFee),date,payType:PayType);
			foreach(Procedure procedure in arrayProcedures) {
				PaySplitT.CreateOne(PatientCur.PatNum,procedure.ProcFee,payment.PayNum,procedure.ProvNum,procNum:procedure.ProcNum,unearnedType:DefNumType,datePay:date);
			}
			return payment;
		}

		///<summary>By the program's own completion, which moves the prepayment. daysAgo: the transfer is dated back afterwards.</summary>
		public void Complete(Procedure procedure,int daysAgo=0) {
			long payNumLast=GetPayNumLast();
			Procedure procedureOld=procedure.Copy();
			procedure.ProcStatus=ProcStat.C;
			procedure.ProcDate=DateTime.Today.AddDays(-daysAgo);
			Procedures.Update(procedure,procedureOld);
			string date=POut.Date(procedure.ProcDate);
			DataCore.NonQ("UPDATE payment SET PayDate="+date+" WHERE PatNum="+POut.Long(PatientCur.PatNum)+" AND PayNum>"+POut.Long(payNumLast));
			DataCore.NonQ("UPDATE paysplit SET DatePay="+date+" WHERE PatNum="+POut.Long(PatientCur.PatNum)+" AND PayNum>"+POut.Long(payNumLast));
		}

		public static long GetPayNumLast() {
			return PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX(PayNum),0) FROM payment"));
		}

		public double GetBalance() {
			Ledgers.ComputeAging(PatientCur.PatNum,DateTime.Today);
			return PIn.Double(DataCore.GetScalar("SELECT BalTotal FROM patient WHERE PatNum="+POut.Long(PatientCur.PatNum)));
		}

		///<summary>The money paid ahead that the balance leaves out.</summary>
		public double GetHidden() {
			return PIn.Double(DataCore.GetScalar("SELECT COALESCE(SUM(SplitAmt),0) FROM paysplit WHERE PatNum="+POut.Long(PatientCur.PatNum)+" AND UnearnedType="+POut.Long(DefNumType)));
		}

		public double GetPaid(Procedure procedure) {
			return PIn.Double(DataCore.GetScalar("SELECT COALESCE(SUM(SplitAmt),0) FROM paysplit WHERE UnearnedType=0 AND ProcNum="+POut.Long(procedure.ProcNum)));
		}

		public static void Void(Payment payment) {
			Payments.InsertVoidPayment(payment,PaySplits.GetForPayment(payment.PayNum),"","synthetic void",CreditCardSource.PayConnect);
		}
	}

	[TestClass]
	public class PrepaidGivenBackFirstTests {
		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			Security.CurUser=Security.CurUser??new Userod();
		}

		///<summary>The rows without what the fix adds: BalTotal 0 and -80 in the hidden type. BalTotal 80 here would mean that there is no fault.</summary>
		[TestMethod]
		[DataRow("void")]
		[DataRow("refund")]
		[DataRow("delete")]
		public void GivenBackAfterTheWorkIsCompleted_WithoutATransfer_TheAccountSaysPaid(string way) {
			using PrepaidWork prepaidWork=new PrepaidWork();
			Procedure procedure=prepaidWork.Plan(80);
			Payment payment=prepaidWork.PayAhead(14,procedure);
			Assert.AreEqual(80,prepaidWork.GetHidden(),0.001,"Paid ahead");
			prepaidWork.Complete(procedure,5);
			Assert.AreEqual(0,prepaidWork.GetBalance(),0.001,"Completed and paid");
			Assert.AreEqual(0,prepaidWork.GetHidden(),0.001,"The money has left the hidden type");
			Assert.AreEqual(80,prepaidWork.GetPaid(procedure),0.001,"and is on the work");
			long payNumLast=PrepaidWork.GetPayNumLast();
			switch(way) {
				case "void":
					PrepaidWork.Void(payment);
					break;
				case "refund":
					Payments.MakeNegativePaymentsRefund(payment);
					break;
				default:
					Payments.Delete(payment.PayNum);
					break;
			}
			string where=" WHERE PayNum IN(SELECT PayNum FROM (SELECT PayNum FROM payment WHERE PatNum="+POut.Long(prepaidWork.PatientCur.PatNum)+" AND PayNum>"+POut.Long(payNumLast)
				+" AND PayType=0 AND PayAmt=0) Added)";
			DataCore.NonQ("DELETE FROM paysplit"+where);
			DataCore.NonQ("DELETE FROM payment"+where);
			double balance=prepaidWork.GetBalance();
			double hidden=prepaidWork.GetHidden();
			Console.WriteLine(way+": BalTotal "+balance.ToString("0.00")+", hidden "+hidden.ToString("0.00"));
			Assert.AreEqual(0,balance,0.001,"BalTotal. 80 means that there is no fault to fix.");
			Assert.AreEqual(-80,hidden,0.001,"The hidden type");
		}
	}
}
