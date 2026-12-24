// Every approved charge has a payment of its own (BUGS-LEDGER-2; docs/specs/api-ledger.md, section 9, bugs 46 to 48): a second sale or refund run on a payment that has an approved charge, with every
// processor of the payment window; the void of a charge whose Save refuses; the delete of a payment that was put on a deposit meanwhile. The fake processors of CardChargeWindowTests.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using UnitTestsCore;
using VendorDirectTests;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string NOTE_FIRST="The first charge";

		///<summary>A stored payment of 50.00 with an approved PayConnect charge, paid three days ago, with one split.</summary>
		private (Patient patient,Payment payment) NewApprovedPayment(string note=NOTE_FIRST) {
			(Patient patient,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
			payment.IsCcCompleted=true;
			payment.PaymentSource=CreditCardSource.PayConnect;
			payment.PayNote=note;
			payment.Receipt="receipt of the first";
			payment.PayDate=DateTime.Today.AddDays(-3);
			Payments.Update(payment,true);
			DataCore.NonQ("UPDATE paysplit SET DatePay="+POut.Date(payment.PayDate)+" WHERE PayNum="+POut.Long(payment.PayNum));
			return (patient,payment);
		}

		///<summary>With the card buttons left on for completed payments (by default they are disabled).</summary>
		private static void WithMerchantButtons(Action action) {
			string disableOld=PrefC.GetString(PrefName.PaymentsCompletedDisableMerchantButtons);
			Prefs.UpdateString(PrefName.PaymentsCompletedDisableMerchantButtons,"0");
			Cache.Refresh(InvalidType.Prefs);
			try {
				action();
			}
			finally {
				Prefs.UpdateString(PrefName.PaymentsCompletedDisableMerchantButtons,disableOld);
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		private static DialogResult? YesChargeAgain(string text) {
			return text.Contains("Charge again?") || text.Contains("Continue?") ? DialogResult.Yes : (DialogResult?)null;
		}

		private List<string> RunOnStored(Patient patient,Payment payment,Action<FormPayment> action,Func<Form,bool>? funcDialog=null) {
			return LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=false };
				LedgerWindowRig.WithOpen(formPayment,() => action(formPayment));
			},YesChargeAgain,funcDialog??PressSaveOnAny);
		}

		private static void AssertFirstAsItWas(Payment payment,string messages) {
			DataRow row=StoredPayment(payment.PayNum)!;
			Assert.AreEqual(50,PIn.Double(row["PayAmt"].ToString()),0.001,messages);
			Assert.AreEqual(DateTime.Today.AddDays(-3),DateOf(row,"PayDate"),messages);
			Assert.AreEqual(NOTE_FIRST,row["PayNote"].ToString(),messages);
			Assert.AreEqual("receipt of the first",row["Receipt"].ToString(),messages);
			Assert.AreEqual(((int)CreditCardSource.PayConnect).ToString(),row["PaymentSource"].ToString(),messages);
			CollectionAssert.AreEqual(new List<double> { 50 },Splits(payment.PayNum),messages);
		}

		private static List<string> WithRcm(Func<string> funcJson,Func<List<string>> func) {
			EdgeExpress.RCM.FuncDownloadForTests=x => funcJson();
			try {
				return func();
			}
			finally {
				EdgeExpress.RCM.FuncDownloadForTests=null;
			}
		}

		#region Another charge on a payment that has one
		[TestMethod]
		public void AnotherSale_OnAPaymentWithAnApprovedCharge_IsAPaymentOfItsOwn_ForEveryProcessor() {
			Dictionary<string,CreditCardSource> dictionarySources=new Dictionary<string,CreditCardSource> { ["PayConnect"]=CreditCardSource.PayConnect,["X-Charge"]=CreditCardSource.XServer,
				["Global Payments V1"]=CreditCardSource.EdgeExpressRCM,["Global Payments V2"]=CreditCardSource.MeetInTheCloudTerminal,["PaySimple"]=CreditCardSource.PaySimple };
			WithMerchantButtons(() => {
				foreach(string processor in dictionarySources.Keys) {
					(Patient patient,Payment payment)=NewApprovedPayment();
					Dictionary<string,Action<FormPayment>> dictionaryProcessors=SetUpEveryProcessor(patient);
					dictionaryProcessors["Global Payments V2"]=x => LedgerWindowRig.Call(x,"ApplyGlobalPaymentsV2Result",
						new GlobalPaymentsV2Result { TransType=GpV2TransType.Sale,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId="TRN_2" },"",false,new GlobalPaymentsV2Config());
					string json=processor!="PaySimple" ? PayConnectJson("R-2002") : "{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"OK\",\"HttpStatusCode\":200,\"PagingDetails\":null},\"Response\":{"
						+"\"Id\":29124046,\"CustomerId\":1,\"AccountId\":7300000001,\"ReferenceId\":0,\"Status\":\"Authorized\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\","
						+"\"ProviderAuthCode\":\"Approved\",\"Amount\":50.00,\"OrderId\":null,\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}";
					_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,json)));
					string shown="";
					object? isSaved=null;
					List<string> listMessages=WithRcm(() => RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T92'"),() => RunOnStored(patient,payment,x => {
						dictionaryProcessors[processor](x);
						shown=LedgerWindowRig.Get<Control>(x,"textAmount").Text+" "+LedgerWindowRig.Get<Control>(x,"textNote").Text;
						isSaved=LedgerWindowRig.Call(x,"SavePaymentToDb");
					}));
					string messages=processor+"\n"+string.Join("\n",listMessages);
					CollectionAssert.AreEqual(new List<double> { 50,50 },Amounts(patient.PatNum),messages);
					AssertFirstAsItWas(payment,messages);
					long payNumOwn=LastPayNum(patient.PatNum);
					DataRow row=StoredPayment(payNumOwn)!;
					Assert.AreEqual(DateTime.Today,DateOf(row,"PayDate"),messages);
					Assert.AreEqual(((int)dictionarySources[processor]).ToString(),row["PaymentSource"].ToString(),messages);
					Assert.AreEqual("1",row["IsCcCompleted"].ToString(),messages);
					Assert.AreNotEqual("0",row["PayType"].ToString(),messages);
					Assert.IsFalse(row["PayNote"].ToString()!.Contains(NOTE_FIRST),messages);
					CollectionAssert.AreEqual(new List<double> { 50 },Splits(payNumOwn),messages);
					Assert.IsTrue(PaySplits.GetForPayment(payNumOwn).All(x => x.ProvNum==patient.PriProv && x.DatePay.Date==DateTime.Today),messages);
					Assert.AreEqual("50.00 "+NOTE_FIRST,shown,messages);
					Assert.AreEqual(true,isSaved,messages);
					Assert.AreEqual(1,listMessages.Count(x => x.Contains("saved as a payment of its own:")),messages);
				}
			});
		}

		[TestMethod]
		public void ARefund_OnAPaymentWithAnApprovedCharge_IsAPaymentOfItsOwn() {
			WithMerchantButtons(() => {
				SetUpPayConnect();
				(Patient patient,Payment payment)=NewApprovedPayment();
				CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson("R-2003",type:"Refund"))));
				List<string> listMessages=RunOnStored(patient,payment,x => x.MakePayConnectTransaction(),form => {
					if(!(form is FormPayConnect2)) {
						return false;
					}
					LedgerWindowRig.Get<RadioButton>(form,"radioRefund").Checked=true;
					LedgerWindowRig.Get<Control>(form,"textRefNumber").Text="R-1";
					return PressSaveOn<FormPayConnect2>(form);
				});
				string messages=string.Join("\n",listMessages);
				CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum),messages);
				AssertFirstAsItWas(payment,messages);
				CollectionAssert.AreEqual(new List<double> { -50 },Splits(LastPayNum(patient.PatNum)),messages);
			});
		}

		///<summary>Types 30.00 as the amount, with one split of it.</summary>
		private static void Type30(FormPayment formPayment,Patient patient,long payNum) {
			LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="30.00";
			List<PaySplit> listPaySplits=LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits");
			listPaySplits.Clear();
			listPaySplits.Add(new PaySplit { PatNum=patient.PatNum,PayNum=payNum,ProvNum=patient.PriProv,SplitAmt=30,DatePay=DateTime.Today });
			LedgerWindowRig.Get<Control>(formPayment,"textSplitTotal").Text="30.00";
		}

		///<summary>Two cards from one new window: 50.00, then 30.00 with the amount and the splits changed for it. Both are on the account; Save stores the first as it was charged.</summary>
		[TestMethod]
		public void TwoCharges_InOneNewWindow_AreTwoPayments() {
			WithMerchantButtons(() => {
				(Patient patient,Payment payment)=NewPayment();
				string amount="50.00";
				string amountShown="";
				SetUpGlobalPaymentsV1();
				List<string> listMessages=WithRcm(() => RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'"+amount+"','TRANSACTIONID':'T"+amount.Substring(0,2)+"'"),() => LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						formPayment.MakeEdgeExpressTransaction();
						amount="30.00";
						Type30(formPayment,patient,payment.PayNum);
						formPayment.MakeEdgeExpressTransaction();
						amountShown=LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text;
						LedgerWindowRig.Call(formPayment,"butSave_Click");
					});
				},YesChargeAgain,PressSaveOnAny));
				string messages=string.Join("\n",listMessages);
				CollectionAssert.AreEqual(new List<double> { 50,30 },Amounts(patient.PatNum),messages);
				Assert.AreEqual("50.00",amountShown);
				CollectionAssert.AreEqual(new List<double> { 50 },Splits(payment.PayNum),messages);
				CollectionAssert.AreEqual(new List<double> { 30 },Splits(LastPayNum(patient.PatNum)),messages);
				StringAssert.Contains(TerminalLog(patient.PatNum),"$30.00, transaction T30");
				string note=StoredPayment(payment.PayNum)!["PayNote"].ToString()!;
				Assert.IsTrue(note.Contains("T50") && !note.Contains("T30"),note);
			});
		}

		///<summary>The second card is declined: the payment stays as it was charged, also what Save then writes, though 30.00 was typed for the second.</summary>
		[TestMethod]
		public void AnotherSale_Declined_LeavesTheApprovedPayment() {
			WithMerchantButtons(() => {
				(Patient patient,Payment payment)=NewApprovedPayment();
				SetUpGlobalPaymentsV1();
				List<string> listMessages=WithRcm(() => RcmJson("'RESPONSE':'1','RESULTMSG':'Declined'"),() => RunOnStored(patient,payment,x => {
					Type30(x,patient,payment.PayNum);
					x.MakeEdgeExpressTransaction();
					LedgerWindowRig.Call(x,"SavePaymentToDb");
				}));
				CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
				AssertFirstAsItWas(payment,string.Join("\n",listMessages));
				StringAssert.Contains(TerminalLog(patient.PatNum),"did not approve");
			});
		}

		///<summary>The new payment's type is linked to an account: it has its own accounting transaction, as a payment entered by hand would.</summary>
		[TestMethod]
		public void AnotherSale_IsInTheBooks() {
			WithMerchantButtons(() => WithAccounting(() => {
				(Patient patient,Payment payment)=NewApprovedPayment();
				SetUpGlobalPaymentsV1();
				WithRcm(() => RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T93'"),() => RunOnStored(patient,payment,x => x.MakeEdgeExpressTransaction()));
				CollectionAssert.AreEqual(new List<double> { 50,50 },Amounts(patient.PatNum));
				Assert.AreEqual(ENTRIES_PAID,EntriesOf(LastPayNum(patient.PatNum)));
				Assert.AreEqual("",EntriesOf(payment.PayNum));
			}));
		}

		///<summary>An authorization has moved no money: the sale that follows completes the same payment, as before.</summary>
		[TestMethod]
		public void ASale_AfterAnAuthorizationOnly_IsTheSamePayment() {
			WithMerchantButtons(() => {
				SetUpPayConnect();
				(Patient patient,Payment payment)=NewApprovedPayment("Transaction Type: AUTH\r\nStatus: Processed\r\nAmount: $50.00");
				CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson("R-2004"))));
				RunOnStored(patient,payment,x => x.MakePayConnectTransaction());
				CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
				StringAssert.Contains(StoredPayment(payment.PayNum)!["PayNote"].ToString(),"R-2004");
			});
		}

		///<summary>An authorization on Global Payments V1's terminal is no charge: nothing is on the account before Save.</summary>
		[TestMethod]
		public void GlobalPaymentsV1Terminal_AnAuthorization_IsNotRecordedAsACharge() {
			(Patient patient,Payment payment)=NewPayment(0);
			WithTerminal(RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T78'"),() => LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditAuth,50d,false,"","",0m,null);
				});
			}));
			CollectionAssert.AreEqual(new List<double> { 0 },Amounts(patient.PatNum));
			Assert.AreEqual(0,Splits(payment.PayNum).Count);
			StringAssert.DoesNotMatch(TerminalLog(patient.PatNum),new System.Text.RegularExpressions.Regex("approved a card"));
		}

		///<summary>CareCredit's page is opened for the payment in the window, so there the program says to enter a new payment.</summary>
		[TestMethod]
		public void CareCredit_OnAPaymentWithAnApprovedCharge_AsksForANewPayment() {
			(Patient patient,Payment payment)=NewApprovedPayment();
			List<string> listMessages=RunOnStored(patient,payment,x => LedgerWindowRig.Call(x,"butCareCredit_Click"));
			Assert.IsTrue(listMessages.Any(x => x.Contains("Enter the CareCredit purchase as a new payment")),string.Join("\n",listMessages));
			AssertFirstAsItWas(payment,"");
		}
		#endregion Another charge on a payment that has one

		///<summary>Charged and then voided in one window, while the splits don't add up: Save refuses, but the processor has made the void, so both are on the account.</summary>
		[TestMethod]
		public void ChargedThenVoided_WhenSaveRefuses_TheVoidIsRecorded() {
			(Patient patient,Payment payment)=NewPayment();
			List<string> listMessages=new List<string>();
			WithTerminal(RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T77'"),() => listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null);
					Type30(formPayment,patient,payment.PayNum);
					LedgerWindowRig.Get<Control>(formPayment,"textAmount").Text="50.00";
					LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditVoid,50d,false,"","T77",0m,null);
				});
			}));
			string messages=string.Join("\n",listMessages);
			CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum),messages);
			CollectionAssert.AreEqual(new List<double> { 50 },Splits(payment.PayNum),messages);
			CollectionAssert.AreEqual(new List<double> { -50 },Splits(LastPayNum(patient.PatNum)),messages);
		}

		///<summary>The payment is put on a deposit while its window is open: Delete refuses it, and its accounting transaction is still there.</summary>
		[TestMethod]
		public void Delete_OfAPaymentDepositedMeanwhile_KeepsItsAccountingTransaction() {
			WithAccounting(() => {
				(Patient patient,Payment payment)=NewLinkedPayment(CreditCardSource.None);
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=false };
					LedgerWindowRig.WithOpen(formPayment,() => {
						DataCore.NonQ("UPDATE payment SET DepositNum=987 WHERE PayNum="+POut.Long(payment.PayNum));
						LedgerWindowRig.Call(formPayment,"butDeletePayment_Click");
					});
				},text => text.Contains("delete the entire payment") ? DialogResult.OK : (DialogResult?)null);
				Assert.IsTrue(listMessages.Any(x => x.Contains("attached to a deposit")),string.Join("\n",listMessages));
				CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
				Assert.AreEqual(ENTRIES_PAID,EntriesOf(payment.PayNum));
			});
		}
	}
}
