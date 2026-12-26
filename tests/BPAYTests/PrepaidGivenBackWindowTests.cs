// BUGS-LEDGER-2 (docs/specs/api-ledger.md, section 9, number 89), in Edit Payment itself, open but never seen: staff are told which work will be owed again before they delete, refund or lower a payment
// that was paid ahead, and Cancel changes nothing. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string OWED_AGAIN="will be owed again, $";

		///<summary>Work of 80.00, paid ahead 14 days ago and completed 5 days ago.</summary>
		private static (Procedure procedure,Payment payment) CompletePaidAhead(PrepaidWork prepaidWork) {
			Procedure procedure=prepaidWork.Plan(80);
			Payment payment=prepaidWork.PayAhead(14,procedure);
			prepaidWork.Complete(procedure,5);
			return (procedure,payment);
		}

		///<summary>The window on the payment, and every question answered the same way. Returns the texts.</summary>
		private static string RunAnswering(PrepaidWork prepaidWork,Payment payment,DialogResult dialogResult,Action<FormPayment> action,DateTime? datePayRefunded=null) {
			return string.Join("\n",LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(prepaidWork.PatientCur,Patients.GetFamily(prepaidWork.PatientCur.PatNum),Payments.GetPayment(payment.PayNum),false) {
					IsNew=datePayRefunded!=null,DatePayRefunded=datePayRefunded??DateTime.MinValue };
				LedgerWindowRig.WithOpen(formPayment,() => action(formPayment));
			},text => dialogResult));
		}

		private static void AssertAccount(PrepaidWork prepaidWork,double balance,string message) {
			Assert.AreEqual(balance,prepaidWork.GetBalance(),0.001,message);
			Assert.AreEqual(0,prepaidWork.GetHidden(),0.001,message);
		}

		[TestMethod]
		public void PaidAhead_Delete_SaysWhatWillBeOwed() {
			using PrepaidWork prepaidWork=new PrepaidWork();
			(Procedure procedure,Payment payment)=CompletePaidAhead(prepaidWork);
			string messages=RunAnswering(prepaidWork,payment,DialogResult.Cancel,x => LedgerWindowRig.Call(x,"butDeletePayment_Click"));
			StringAssert.Contains(messages,"This will delete the entire payment and all splits.");
			StringAssert.Contains(messages,ProcedureCodes.GetProcCode(procedure.CodeNum).ProcCode+" of "+procedure.ProcDate.ToShortDateString()+" "+OWED_AGAIN+"80.00.");
			Assert.IsNotNull(StoredPayment(payment.PayNum),"Cancel");
			AssertAccount(prepaidWork,0,"Cancel");
			RunAnswering(prepaidWork,payment,DialogResult.OK,x => LedgerWindowRig.Call(x,"butDeletePayment_Click"));
			Assert.IsNull(StoredPayment(payment.PayNum));
			AssertAccount(prepaidWork,80,"Deleted");
		}

		///<summary>As Add Refund opens it. The transfer has the day that staff gave the refund.</summary>
		[TestMethod]
		public void PaidAhead_Refund_IsAskedAtSave_AndHasItsDay() {
			using PrepaidWork prepaidWork=new PrepaidWork();
			(Procedure _,Payment payment)=CompletePaidAhead(prepaidWork);
			Payment paymentRefund=Payments.MakeNegativePaymentsRefund(payment);
			bool? isSaved=null;
			string messages=RunAnswering(prepaidWork,paymentRefund,DialogResult.Cancel,x => isSaved=(bool?)LedgerWindowRig.Call(x,"SavePaymentToDb"),payment.PayDate);
			StringAssert.Contains(messages,OWED_AGAIN+"80.00.");
			Assert.AreEqual(false,isSaved,messages);
			DateTime date=DateTime.Today.AddDays(-2);
			long payNumLast=PrepaidWork.GetPayNumLast();
			messages=RunAnswering(prepaidWork,paymentRefund,DialogResult.OK,x => {
				LedgerWindowRig.Get<Control>(x,"textDate").Text=date.ToShortDateString();
				isSaved=(bool?)LedgerWindowRig.Call(x,"SavePaymentToDb");
				Assert.AreEqual(true,LedgerWindowRig.Call(x,"SavePaymentToDb"),"Once more");
			},payment.PayDate);
			Assert.AreEqual(true,isSaved,messages);
			AssertAccount(prepaidWork,80,"Refunded");
			Payment paymentTransfer=Payments.Refresh(prepaidWork.PatientCur.PatNum).Single(x => x.PayNum>payNumLast);
			Assert.AreEqual((date,PrepaymentsGivenBack.NOTE_RETURN),(paymentTransfer.PayDate.Date,paymentTransfer.PayNote));
		}

		///<summary>A refund that is cancelled is deleted by the window: nothing was taken off, and nothing is put on.</summary>
		[TestMethod]
		public void PaidAhead_RefundCancelled_ChangesNothing() {
			using PrepaidWork prepaidWork=new PrepaidWork();
			(Procedure procedure,Payment payment)=CompletePaidAhead(prepaidWork);
			long payNumLast=PrepaidWork.GetPayNumLast();
			Payment paymentRefund=Payments.MakeNegativePaymentsRefund(payment);
			RunAnswering(prepaidWork,paymentRefund,DialogResult.Cancel,x => x.Close(),payment.PayDate);
			Assert.IsNull(StoredPayment(paymentRefund.PayNum));
			AssertAccount(prepaidWork,0,"Cancelled");
			Assert.AreEqual(80,prepaidWork.GetPaid(procedure),0.001);
			Assert.AreEqual(payNumLast,PIn.Long(DataCore.GetScalar("SELECT MAX(PayNum) FROM payment WHERE PatNum="+POut.Long(prepaidWork.PatientCur.PatNum))));
		}

		///<summary>The amount was typed wrong: 80.00 where 50.00 were paid. Then it was right after all.</summary>
		[TestMethod]
		public void PaidAhead_LoweredAndRaisedInEditPayment() {
			using PrepaidWork prepaidWork=new PrepaidWork();
			(Procedure procedure,Payment payment)=CompletePaidAhead(prepaidWork);
			string change(double amount,DialogResult dialogResult) => RunAnswering(prepaidWork,payment,dialogResult,x => {
				LedgerWindowRig.Get<List<PaySplit>>(x,"_listPaySplits").Single().SplitAmt=amount;
				LedgerWindowRig.Get<Control>(x,"textAmount").Text=amount.ToString("0.00");
				LedgerWindowRig.Get<Control>(x,"textSplitTotal").Text=amount.ToString("0.00");
				Assert.AreEqual(dialogResult==DialogResult.OK,LedgerWindowRig.Call(x,"SavePaymentToDb"));
			});
			StringAssert.Contains(change(50,DialogResult.Cancel),OWED_AGAIN+"30.00.");
			AssertAccount(prepaidWork,0,"Cancel");
			change(50,DialogResult.OK);
			AssertAccount(prepaidWork,30,"30.00 less");
			Assert.AreEqual(50,prepaidWork.GetPaid(procedure),0.001);
			Assert.AreEqual("",change(80,DialogResult.OK),"Nothing is owed again, so nothing is asked.");
			AssertAccount(prepaidWork,0,"80.00 again");
			Assert.AreEqual(80,prepaidWork.GetPaid(procedure),0.001);
		}

		///<summary>PayConnect's own window makes the void: the sentence comes afterwards.</summary>
		[TestMethod]
		public void PaidAhead_VoidedInTheCardWindow_IsSaidAfterwards() {
			SetUpPayConnect();
			using PrepaidWork prepaidWork=new PrepaidWork();
			(Procedure _,Payment payment)=CompletePaidAhead(prepaidWork);
			CreateCard(prepaidWork.PatientCur,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandlerAnswer()));
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(prepaidWork.PatientCur,Patients.GetFamily(prepaidWork.PatientCur.PatNum),payment,false) { IsNew=false };
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
			},funcDialog:form => {
				if(!(form is FormPayConnect2)) {
					return false;
				}
				LedgerWindowRig.Get<RadioButton>(form,"radioVoid").Checked=true;
				LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
				return PressSaveOn<FormPayConnect2>(form);
			});
			StringAssert.Contains(string.Join("\n",listMessages),"is owed again, $80.00.");
			AssertAccount(prepaidWork,80,"Voided");
		}

		private static System.Net.Http.HttpResponseMessage FakeHttpHandlerAnswer() {
			return VendorDirectTests.FakeHttpHandler.MakeResponse(System.Net.HttpStatusCode.OK,PayConnectJson(REF_NUM,"Voided").Replace("5000","8000"));
		}
	}
}
