// The accounting transaction of a voided card payment (ANS-LEDGER; docs/port-notes/ANS-LEDGER.md; owner, 2026-12-23: "Yes, make it"): the opposite of the payment's, the day of the void, for
// every processor and every way to void; and the token of a card that X-Web deleted, which its answer no longer keeps. The fake processors of CardChargeWindowTests.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using UnitTestsCore;
using VendorDirectTests;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		///<summary>A payment's accounting entries as "account debit credit", in the order they were made; "" for none.</summary>
		private static string EntriesOf(long payNum) {
			DataTable table=DataCore.GetTable("SELECT a.Description,j.DebitAmt,j.CreditAmt FROM journalentry j INNER JOIN transaction t ON t.TransactionNum=j.TransactionNum "
				+"INNER JOIN account a ON a.AccountNum=j.AccountNum WHERE t.PayNum="+POut.Long(payNum)+" ORDER BY j.JournalEntryNum");
			return string.Join("; ",table.Rows.Cast<DataRow>().Select(x => x["Description"].ToString()!.Split(' ')[0]+" "+PIn.Double(x["DebitAmt"].ToString()).ToString("F2")+" "
				+PIn.Double(x["CreditAmt"].ToString()).ToString("F2")));
		}

		private static long LastPayNum(long patNum) {
			return PIn.Long(DataCore.GetScalar("SELECT MAX(PayNum) FROM payment WHERE PatNum="+POut.Long(patNum)));
		}

		///<summary>A stored card payment of 50.00, paid 40 days ago, with one split and its accounting transaction of that day.</summary>
		private (Patient patient,Payment payment) NewLinkedPayment(CreditCardSource creditCardSource,double amount=50) {
			DateTime datePaid=DateTime.Today.AddDays(-40);
			(Patient patient,Payment payment)=NewPayment(amount);
			PaySplitT.CreateOne(patient.PatNum,amount,payment.PayNum,patient.PriProv);
			payment.IsCcCompleted=true;
			payment.PaymentSource=creditCardSource;
			payment.ExternalId="TRN_9";
			payment.PayDate=datePaid;
			Payments.Update(payment,true);
			Payments.AlterLinkedEntries(0,amount,true,payment.PayNum,AccountingAutoPays.GetPickListAccounts(AccountingAutoPays.GetForPayType(_payType)).First(),datePaid,"Pat Sample");
			return (patient,payment);
		}

		private const string ENTRIES_PAID="Checking 50.00 0.00; Income 0.00 50.00";
		private const string ENTRIES_VOIDED="Checking 0.00 50.00; Income 50.00 0.00";

		///<summary>Runs a void on the stored payment's window; returns the void's PayNum and the messages.</summary>
		private (long payNumVoid,List<string> listMessages) VoidStored(Patient patient,Payment payment,Action<FormPayment> action,Func<Form,bool>? funcDialog=null) {
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment.Clone(),false) { IsNew=false };
				LedgerWindowRig.WithOpen(formPayment,() => action(formPayment));
			},text => text.Contains("You are about to void a payment") ? DialogResult.OK : text.Contains("Void the XWeb transaction") ? DialogResult.Yes : (DialogResult?)null,funcDialog);
			long payNumVoid=LastPayNum(patient.PatNum);
			Assert.AreNotEqual(payment.PayNum,payNumVoid,string.Join("\n",listMessages));
			return (payNumVoid,listMessages);
		}

		private static void VoidByXCharge(FormPayment formPayment) {
			LedgerWindowRig.Call(formPayment,"HandleVoidPayment","voided",50d,"",CreditCardSource.XServer,false);
		}

		private void AssertVoidedInTheBooks(CreditCardSource creditCardSource,Action<FormPayment> action,Func<Form,bool>? funcDialog=null) {
			(Patient patient,Payment payment)=NewLinkedPayment(creditCardSource);
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1",paySimpleToken:"7300000001");
			(long payNumVoid,List<string> listMessages)=VoidStored(patient,payment,action,funcDialog);
			string messages=creditCardSource+" "+string.Join("\n",listMessages);
			CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum),messages);
			Assert.AreEqual(ENTRIES_PAID,EntriesOf(payment.PayNum),messages);
			Assert.AreEqual(ENTRIES_VOIDED,EntriesOf(payNumVoid),messages);
			Assert.IsFalse(listMessages.Any(x => x.Contains("by hand")),messages);
		}

		#region A stored payment
		[TestMethod]
		public void AVoidOfALinkedPayment_GetsTheOppositeTransaction_ForEveryProcessor() {
			WithAccounting(() => {
				WithTerminal(RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T77'"),() => AssertVoidedInTheBooks(CreditCardSource.EdgeExpressRCM,
					x => LedgerWindowRig.Call(x,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditVoid,50d,false,"","T77",0m,null)));
				AssertVoidedInTheBooks(CreditCardSource.XServer,VoidByXCharge);
				AssertVoidedInTheBooks(CreditCardSource.MeetInTheCloudTerminal,x => LedgerWindowRig.Call(x,"ApplyGlobalPaymentsV2Result",
					new GlobalPaymentsV2Result { TransType=GpV2TransType.Void,Outcome=GpV2Outcome.Approved,Amount=50m,TransactionId="TRN_9" },"",false,new GlobalPaymentsV2Config()));
				SetUpPaySimple();
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,
					"{\"Meta\":{\"Errors\":null,\"HttpStatus\":\"OK\",\"HttpStatusCode\":200,\"PagingDetails\":null},\"Response\":{\"Id\":29124045,\"CustomerId\":1,\"AccountId\":7300000001,"
					+"\"ReferenceId\":0,\"Status\":\"Voided\",\"PaymentType\":\"CC\",\"PaymentSubType\":\"Moto\",\"ProviderAuthCode\":\"Approved\",\"Amount\":50.00,\"OrderId\":null,"
					+"\"PaymentDate\":\"2026-10-01T06:00:00Z\"}}")));
				AssertVoidedInTheBooks(CreditCardSource.PaySimple,x => x.MakePaySimpleTransaction(),form => {
					if(!(form is FormPaySimple)) {
						return false;
					}
					LedgerWindowRig.Call(form,"radioVoid_Click");
					LedgerWindowRig.Get<Control>(form,"textRefNumber").Text="29124045";
					return PressSaveOn<FormPaySimple>(form);
				});
				SetUpPayConnect();
				_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,
					PayConnectJson(REF_NUM,request.Method==HttpMethod.Put ? "Voided" : "Processed"))));
				AssertVoidedInTheBooks(CreditCardSource.PayConnect,x => x.MakePayConnectTransaction(),form => {
					if(!(form is FormPayConnect2)) {
						return false;
					}
					LedgerWindowRig.Get<RadioButton>(form,"radioVoid").Checked=true;
					LedgerWindowRig.Get<Control>(form,"textRefNumber").Text=REF_NUM;
					return PressSaveOn<FormPayConnect2>(form);
				});
			});
		}

		///<summary>X-Web writes its void itself: from the payment's window and from the list of X-Web transactions.</summary>
		[TestMethod]
		public void AVoidOfALinkedXWebPayment_GetsTheOppositeTransaction_FromBothWindows() {
			SetUpXCharge("RESULT=SUCCESS");
			SetProp(ProgramName.Xcharge,"XWebID","800000001844");
			SetProp(ProgramName.Xcharge,"AuthKey","fakeAuthKeyForTests0000000000000");
			SetProp(ProgramName.Xcharge,"TerminalID","80000001");
			SetProp(ProgramName.Xcharge,"IsOnlinePaymentsEnabled","1");
			Cache.Refresh(InvalidType.Programs);
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => "<GatewayResponse><ResponseCode>000</ResponseCode><ResponseDescription>Approval</ResponseDescription>"
				+"<TransactionID>T2</TransactionID><Amount>50.00</Amount></GatewayResponse>" };
			try {
				WithAccounting(() => {
					foreach(bool isFromList in new[] { false,true }) {
						(Patient patient,Payment payment)=NewLinkedPayment(CreditCardSource.XWeb);
						XWebResponse xWebResponse=new XWebResponse { PatNum=patient.PatNum,PaymentNum=payment.PayNum,TransactionID="T1",TransactionType="CreditSaleTransaction",Amount=50,
							TransactionStatus=XWebTransactionStatus.DtgPaymentApproved,XWebResponseCode=XWebResponseCodes.Approval,DateTUpdate=DateTime.Now };
						XWebResponses.Insert(xWebResponse);
						if(isFromList) {
							List<string> listMessages=LedgerWindowRig.Run(() => {
								FormXWebTransactions formXWebTransactions=new FormXWebTransactions();
								LedgerWindowRig.WithOpen(formXWebTransactions,() => {
									DataTable table=LedgerWindowRig.Get<DataTable>(formXWebTransactions,"_tableTrans");
									int index=table.Rows.Cast<DataRow>().ToList().FindIndex(x => x["PaymentNum"].ToString()==payment.PayNum.ToString());
									Assert.IsTrue(index>=0,"The payment is in the list.");
									LedgerWindowRig.Get<GridOD>(formXWebTransactions,"gridMain").SetSelected(index);
									LedgerWindowRig.Call(formXWebTransactions,"voidPaymentToolStripMenuItem_Click");
								});
							},text => text.Contains("Void this payment?") ? DialogResult.Yes : (DialogResult?)null);
							Assert.AreNotEqual(payment.PayNum,LastPayNum(patient.PatNum),string.Join("\n",listMessages));
						}
						else {
							VoidStored(patient,payment,x => {
								LedgerWindowRig.Set(x,"_xWebResponse",xWebResponse);
								LedgerWindowRig.Call(x,"XWebVoid");
							});
						}
						CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum));
						Assert.AreEqual(ENTRIES_VOIDED,EntriesOf(LastPayNum(patient.PatNum)),"From the list: "+isFromList);
						Assert.AreEqual(ENTRIES_PAID,EntriesOf(payment.PayNum));
					}
				});
			}
			finally {
				XWebs.Mock=null;
			}
		}

		///<summary>The day of the void, the void payment's own transaction, on no reconcile. The payment's stays in its month. A reconcile offers the new entry; the two accounts are back to nothing.
		///The void deleted again takes its transaction with it, and only its own.</summary>
		[TestMethod]
		public void TheOppositeTransaction_HasTheDayOfTheVoid_AndGoesWithTheVoid() {
			WithAccounting(() => {
				(Patient patient,Payment payment)=NewLinkedPayment(CreditCardSource.XServer);
				(long payNumVoid,List<string> _)=VoidStored(patient,payment,VoidByXCharge);
				DataTable table=DataCore.GetTable("SELECT j.*,t.UserNum FROM journalentry j INNER JOIN transaction t ON t.TransactionNum=j.TransactionNum WHERE t.PayNum="+POut.Long(payNumVoid)
					+" ORDER BY j.JournalEntryNum");
				Assert.AreEqual(2,table.Rows.Count);
				foreach(DataRow row in table.Rows) {
					Assert.AreEqual(DateTime.Today,DateOf(row,"DateDisplayed"));
					Assert.AreEqual("0",row["ReconcileNum"].ToString());
					Assert.AreEqual("Void - Payment - Pat Sample",row["Memo"].ToString());
					Assert.AreEqual(Security.CurUser.UserNum.ToString(),row["UserNum"].ToString());
				}
				Assert.AreEqual("Income (synthetic)|Checking (synthetic)",table.Rows[0]["Splits"]+"|"+table.Rows[1]["Splits"]);
				long accountNum=PIn.Long(table.Rows[0]["AccountNum"].ToString());
				Assert.AreEqual(0,Accounts.GetBalance(accountNum,AccountType.Asset),0.001);
				Assert.IsTrue(JournalEntries.GetForReconcile(accountNum,true,0).Any(x => x.JournalEntryNum==PIn.Long(table.Rows[0]["JournalEntryNum"].ToString())));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM journalentry j INNER JOIN transaction t ON t.TransactionNum=j.TransactionNum WHERE t.PayNum="+POut.Long(payment.PayNum)
					+" AND j.DateDisplayed<>"+POut.Date(DateTime.Today.AddDays(-40))));
				Payment paymentVoid=Payments.GetPayment(payNumVoid);
				LedgerWindowRig.Run(() => {
					FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),paymentVoid,false) { IsNew=false };
					LedgerWindowRig.WithOpen(formPayment,() => LedgerWindowRig.Call(formPayment,"butDeletePayment_Click"));
				},text => text.Contains("delete the entire payment") ? DialogResult.OK : (DialogResult?)null);
				Assert.IsNull(StoredPayment(payNumVoid));
				Assert.AreEqual("2",CountEntries(),"The payment's own two stay.");
				Assert.AreEqual(ENTRIES_PAID,EntriesOf(payment.PayNum));
			});
		}

		///<summary>X-Charge gave back 30.00 of the 50.00; a voided refund of 50.00: the part, and the other way round.</summary>
		[TestMethod]
		public void AVoidOfPart_AndOfARefund_AreInTheBooksAsVoided() {
			WithAccounting(() => {
				(Patient patient,Payment payment)=NewLinkedPayment(CreditCardSource.XServer);
				VoidStored(patient,payment,x => {
					LedgerWindowRig.Get<Payment>(x,"_payment").PayAmt=50;
					LedgerWindowRig.Call(x,"HandleVoidPaymentForFormClosing","voided","",true,30d,CreditCardSource.XServer);
				});
				CollectionAssert.AreEqual(new List<double> { 50,-30 },Amounts(patient.PatNum));
				Assert.AreEqual("Checking 0.00 30.00; Income 30.00 0.00",EntriesOf(LastPayNum(patient.PatNum)));
				(patient,payment)=NewLinkedPayment(CreditCardSource.XServer,-50);
				Assert.AreEqual(ENTRIES_VOIDED,EntriesOf(payment.PayNum));
				VoidStored(patient,payment,VoidByXCharge);
				CollectionAssert.AreEqual(new List<double> { -50,50 },Amounts(patient.PatNum));
				Assert.AreEqual(ENTRIES_PAID,EntriesOf(LastPayNum(patient.PatNum)));
			});
		}

		///<summary>What keeps the transaction from being made never keeps the void from being recorded; staff are told, and the Audit Trail has a line.</summary>
		[TestMethod]
		public void AVoid_WhoseTransactionCannotBeMade_IsRecorded_AndStaffAreTold() {
			foreach((string what,string reason,Action<Payment> actionBefore) in new (string,string,Action<Payment>)[] {
				("today is locked",LOCKED,x => SetAccountingLock(DateTime.Today)),
				("three entries","no longer has two entries",x => DataCore.NonQ("INSERT INTO journalentry (TransactionNum,AccountNum,DateDisplayed,DebitAmt,CreditAmt,Memo,Splits,CheckNumber,ReconcileNum,"
					+"SecUserNumEntry,SecUserNumEdit,Payee,Notes,NeedsReview) SELECT TransactionNum,AccountNum,DateDisplayed,0,0,'','','',0,0,0,'','',0 FROM journalentry WHERE DebitAmt=50")),
				("another amount","no longer has two entries",x => DataCore.NonQ("UPDATE journalentry SET DebitAmt=IF(DebitAmt=0,0,48),CreditAmt=IF(CreditAmt=0,0,48)")),
				("an inactive account","inactive or no longer exists",x => DataCore.NonQ("UPDATE account SET Inactive=1 WHERE Description='Checking (synthetic)'")),
				("an account that is gone","inactive or no longer exists",x => DataCore.NonQ("UPDATE journalentry SET AccountNum=987654321 WHERE DebitAmt=50")),
			}) {
				WithAccounting(() => {
					(Patient patient,Payment payment)=NewLinkedPayment(CreditCardSource.XServer);
					actionBefore(payment);
					Accounts.RefreshCache();
					string countBefore=CountEntries();
					(long payNumVoid,List<string> listMessages)=VoidStored(patient,payment,VoidByXCharge);
					string messages=what+": "+string.Join("\n",listMessages);
					CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum),messages);
					Assert.AreEqual(1,listMessages.Count(x => x.Contains(reason) && x.Contains("by hand")),messages);
					Assert.AreEqual(countBefore,CountEntries(),messages);
					Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM transaction WHERE PayNum="+POut.Long(payNumVoid)),messages);
					StringAssert.Contains(TerminalLog(patient.PatNum),"a void, was saved without its accounting transaction",messages);
				});
			}
		}

		///<summary>A payment that was never linked, though its type is now and other transactions (a deposit's) are there: none, and nothing is said.</summary>
		[TestMethod]
		public void AVoidOfAPaymentThatWasNeverLinked_MakesNone() {
			WithAccounting(() => {
				Transactions.Insert(new Transaction { UserNum=Security.CurUser.UserNum });//not a payment's: PayNum 0
				(Patient patient,Payment payment)=NewPayment();
				PaySplitT.CreateOne(patient.PatNum,50,payment.PayNum,patient.PriProv);
				(long payNumVoid,List<string> listMessages)=VoidStored(patient,payment,VoidByXCharge);
				Assert.AreEqual("",EntriesOf(payNumVoid));
				Assert.AreEqual("0",CountEntries());
				Assert.IsFalse(listMessages.Any(x => x.Contains("by hand")),string.Join("\n",listMessages));
			});
		}
		#endregion A stored payment

		#region Charged and voided in one window
		///<summary>Void in the processor's window saves the payment first, with its transaction, so the void has one too. Cancel stores the payment without one, so the void has none either.</summary>
		[TestMethod]
		public void ChargedAndVoidedInOneWindow_BothAreInTheBooks_OrNeither() {
			SetUpPayConnect();
			SetProp(ProgramName.PayConnect,PayConnect.ProgramProperties.IntegrationType,"1");
			_fakeHttpHandler.SetDefault((request,ct) => System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,
				PayConnectJson(REF_NUM,request.Method==HttpMethod.Put ? "Voided" : "Processed"))));
			WithAccounting(() => {
				foreach(bool isCancel in new[] { false,true }) {
					(Patient patient,Payment payment)=NewPayment();
					CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
					List<string> listMessages=new List<string>();
					WithTerminal(RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T77'"),() => listMessages=LedgerWindowRig.Run(() => {
						FormPayment formPayment=Open(patient,payment);
						LedgerWindowRig.WithOpen(formPayment,() => {
							if(isCancel) {
								formPayment.MakePayConnectTransaction();
								formPayment.Close();
							}
							else {
								LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditSale,50d,false,"","",0m,null);
								LedgerWindowRig.Call(formPayment,"MakeEdgeExpressTransactionRCM",EdgeExpressTransType.CreditVoid,50d,false,"","T77",0m,null);
							}
						});
					},text => text.Contains("This will void the transaction") ? DialogResult.Yes : (DialogResult?)null,PressSaveOn<FormPayConnect2>));
					string messages=string.Join("\n",listMessages);
					CollectionAssert.AreEqual(new List<double> { 50,-50 },Amounts(patient.PatNum),messages);
					Assert.AreEqual(isCancel ? "" : ENTRIES_PAID,EntriesOf(payment.PayNum),messages);
					Assert.AreEqual(isCancel ? "" : ENTRIES_VOIDED,EntriesOf(LastPayNum(patient.PatNum)),messages);
				}
			});
		}
		#endregion Charged and voided in one window

		///<summary>X-Web's answer to a card's deletion keeps the card's number, and no token any more; fork step 2026122310 does the same to the older ones.</summary>
		[TestMethod]
		public void XWeb_DeletingACard_KeepsNoToken() {
			SetUpXCharge("RESULT=SUCCESS");
			SetProp(ProgramName.Xcharge,"XWebID","800000001844");
			SetProp(ProgramName.Xcharge,"AuthKey","fakeAuthKeyForTests0000000000000");
			SetProp(ProgramName.Xcharge,"TerminalID","80000001");
			Cache.Refresh(InvalidType.Programs);
			Patient patient=BPayDb.CreatePatient("Card");
			CreditCard creditCard=CreateCard(patient,CreditCardSource.XWeb,xChargeToken:"XAWtokenX");
			string request="";
			XWebs.Mock=new XWebs.MockXWebs { ResponseForRequest=(input,url) => {
				request=input;
				return "<GatewayResponse><ResponseCode>005</ResponseCode><ResponseDescription>Alias Success: Deleted</ResponseDescription><Alias>XAWtokenX</Alias></GatewayResponse>";
			} };
			try {
				XWebs.DeleteCreditCard(patient.PatNum,creditCard.CreditCardNum);
			}
			finally {
				XWebs.Mock=null;
			}
			StringAssert.Contains(request,"XAWtokenX","X-Web was asked to delete it.");
			Assert.IsNull(CreditCards.GetOne(creditCard.CreditCardNum));
			DataRow row=DataCore.GetTable("SELECT * FROM xwebresponse WHERE PatNum="+POut.Long(patient.PatNum)).Rows[0];
			Assert.AreEqual("Deleted CreditCard: "+creditCard.CreditCardNum,row["PayNote"].ToString());
			Assert.IsFalse(row.ItemArray.Any(x => (x.ToString()??"").Contains("XAWtokenX")));
		}
	}
}
