// A card charged the same amount twice in a day (owner, 2026-12-24: "Yes, always ask"; docs/specs/api-ledger.md, 4.2): every sale window asks before anything is sent, whichever card company had the
// first; No sends nothing, Yes charges. Not asked for another amount, another day, or a refund. The fake processors of CardChargeWindowTests.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using VendorDirectTests;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string ASK_SAME="already has a card payment of this amount today. Charge again?";

		///<summary>A completed payment of this patient by another card company.</summary>
		private void AddEarlier(Patient patient,double amount,DateTime date) {
			Payments.Insert(new Payment { PatNum=patient.PatNum,PayAmt=amount,PayDate=date,PayType=_payType,PaymentSource=CreditCardSource.CareCredit,IsCcCompleted=true,PayNote="",ExternalId="" });
		}

		///<summary>A sale of 50.00 from a new payment with this processor; the messages, and how many requests it got.</summary>
		private (List<string> listMessages,int countSent) SaleOf50(Patient patient,string processor,DialogResult answer) {
			Payment payment=UnitTestsCore.PaymentT.MakePaymentNoSplits(patient.PatNum,50,payType:_payType);
			Action<FormPayment> action=SetUpEveryProcessor(patient)[processor];
			int countSent=0;
			string json=processor!="PaySimple" ? PayConnectJson("R-3001") : "{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"OK\",\"HttpStatusCode\":200,\"PagingDetails\":null},\"Response\":{"
				+"\"Id\":29124047,\"CustomerId\":1,\"AccountId\":7300000001,\"ReferenceId\":0,\"Status\":\"Authorized\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\","
				+"\"ProviderAuthCode\":\"Approved\",\"Amount\":50.00,\"OrderId\":null,\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}";
			_fakeHttpHandler.SetDefault((request,ct) => {
				countSent++;
				return System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,json));
			});
			List<string> listMessages=WithRcm(() => {
				countSent++;
				return RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T94'");
			},() => LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => action(formPayment));
			},text => text.Contains(ASK_SAME) ? answer : (DialogResult?)null,PressSaveOnAny));
			string fileRan=System.IO.Path.Combine(_folder,"ran.txt");
			if(System.IO.File.Exists(fileRan)) {//X-Charge's stand-in was started
				countSent++;
				System.IO.File.Delete(fileRan);
			}
			return (listMessages,countSent);
		}

		[TestMethod]
		public void TheSameAmountToday_IsAskedBeforeAnySale() {
			foreach(string processor in new[] { "PayConnect","PaySimple","X-Charge","Global Payments V1" }) {
				Patient patient=BPayDb.CreatePatient("Same");
				AddEarlier(patient,50,DateTime.Today);
				(List<string> listMessages,int countSent)=SaleOf50(patient,processor,DialogResult.No);
				string messages=processor+"\n"+string.Join("\n",listMessages);
				Assert.AreEqual(1,listMessages.Count(x => x.Contains(ASK_SAME)),messages);
				Assert.AreEqual(0,countSent,"No sends nothing. "+messages);
				StringAssert.DoesNotMatch(TerminalLog(patient.PatNum),new System.Text.RegularExpressions.Regex("approved a card"),messages);
				(listMessages,countSent)=SaleOf50(patient,processor,DialogResult.Yes);
				messages=processor+"\n"+string.Join("\n",listMessages);
				Assert.AreEqual(1,listMessages.Count(x => x.Contains(ASK_SAME)),messages);
				Assert.IsTrue(countSent>0,"Yes charges. "+messages);
				StringAssert.Contains(TerminalLog(patient.PatNum),"approved a card sale of $50.00",messages);
			}
		}

		[TestMethod]
		public void AnotherAmountOrDay_IsNotAsked() {
			Patient patient=BPayDb.CreatePatient("NotSame");
			AddEarlier(patient,49.99,DateTime.Today);
			AddEarlier(patient,50,DateTime.Today.AddDays(-1));
			(List<string> listMessages,int countSent)=SaleOf50(patient,"Global Payments V1",DialogResult.No);
			Assert.IsFalse(listMessages.Any(x => x.Contains(ASK_SAME)),string.Join("\n",listMessages));
			Assert.IsTrue(countSent>0);
		}

		///<summary>A refund of 50.00 on the day 50.00 was charged is what staff mean.</summary>
		[TestMethod]
		public void ARefundOfTheSameAmount_IsNotAsked() {
			SetUpPayConnect();
			Patient patient=BPayDb.CreatePatient("SameRefund");
			AddEarlier(patient,50,DateTime.Today);
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			Payment payment=UnitTestsCore.PaymentT.MakePaymentNoSplits(patient.PatNum,50,payType:_payType);
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson("R-3002",type:"Refund"))));
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => formPayment.MakePayConnectTransaction());
			},funcDialog:form => {
				if(!(form is FormPayConnect2)) {
					return false;
				}
				LedgerWindowRig.Get<RadioButton>(form,"radioRefund").Checked=true;
				LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
				return PressSaveOn<FormPayConnect2>(form);
			});
			Assert.IsFalse(listMessages.Any(x => x.Contains(ASK_SAME)),string.Join("\n",listMessages));
			AssertRecorded(payment.PayNum,-50,CreditCardSource.PayConnect,"R-3002");
		}
	}
}
