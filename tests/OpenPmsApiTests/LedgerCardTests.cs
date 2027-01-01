// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2, 4.23, 4.26 and 4.27): card transactions, saved cards, terminals and X-Charge's report through the OpenPMS API against the fake one: the three calls of
// a card, the question about the same amount, an answer that does not reach the API and is kept without card data until it does, a void, and what is refused. No card company is ever contacted. No
// database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.LedgerApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerCardTests {
		private const long CARD=41;
		private const string TOKEN="tok-synthetic-1";
		private LedgerApiKit _kit=null!;
		private string _folder=null!;
		private readonly List<string> _listMessages=new List<string>();
		private DialogResult _dialogResult=DialogResult.No;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.ServeCards();
			_folder=Path.Combine(Path.GetTempPath(),"cardresults_"+Guid.NewGuid().ToString("N"));
			CardResultsKept.FolderOverride=_folder;
			CardRunL.FuncGetNameOverride=patNum => "Patient "+patNum;
			CardRunL.FuncShowOverride=(text,messageBoxButtons) => {
				_listMessages.Add(text);
				return messageBoxButtons==MessageBoxButtons.OK ? DialogResult.OK : _dialogResult;
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			CardRunL.FuncShowOverride=null;
			CardRunL.FuncGetNameOverride=null;
			CardResultsKept.FolderOverride=null;
			CardResultsKept.FuncProtectOverride=null;
			CardResultsKept.PracticeOverride=null;
			_kit.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,true);
			}
		}

		private static CardStart MakeStart(string kind=CardKinds.Sale,decimal amount=50) {
			B.Payment payment=new B.Payment { PatNum=5,PayDate=new DateTime(2026,12,1),PayType=61,PayAmt=(double)amount,ClinicNum=3 };
			B.PaySplit paySplit=new B.PaySplit { PatNum=5,SplitAmt=(double)amount,ProvNum=2,ClinicNum=3,ProcNum=41 };
			return new CardStart(kind,B.CreditCardSource.PayConnect,3,amount) { PatNum=5,TerminalID="T-1",CreditCardNum=CARD,
				Payment=new PaymentToSave(payment,null,new List<B.PaySplit> { paySplit },new List<B.PaySplit>()) { AccountNumDeposit=9 } };
		}

		private static CardOutcome MakeApproved() {
			return new CardOutcome(CardOutcome.Approved) { TransactionID="R-1001",Amount=50,PayNote="Front desk\r\nRef Number: R-1001",Receipt="RECEIPT",MerchantFee=1.5m };
		}

		#region The three calls
		[TestMethod]
		public void ASale_IsStarted_Sent_AndRecorded() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			AssertJson("{'Kind':'Sale','Source':'PayConnect','ClinicNum':3,'PatNum':5,'ComputerName':'"+ODEnvironment.MachineName+"','Amount':50,'TerminalID':'T-1','CreditCardNum':41,"
				+"'Payment':{'PatNum':5,'PayDate':'2026-12-01','PayType':61,'ClinicNum':3,'Splits':[{'PatNum':5,'SplitAmt':50,'ProvNum':2,'ClinicNum':3,'ProcNum':41,'AdjNum':null,'PayPlanNum':null,"
				+"'PayPlanChargeNum':null,'PayPlanDebitType':'Unknown','UnearnedType':null}],'DepositAccountNum':9}}",_kit.GetBodies()[0]);
			_kit.AssertRequests("POST /cardtransactions/Start","POST /cardtransactions/"+cardRun.CardTransactionNum+"/Send");
			Assert.AreEqual(0,_kit.GetPayments().Count,"No payment before an approval.");
			B.CreditCard creditCard=new B.CreditCard { PayConnectToken=TOKEN,PayConnectTokenExp=new DateTime(2029,5,31),CCNumberMasked="4111111111111111",CCExpiration=new DateTime(2029,5,31),Zip="00000",
				CardHolderName="Pat Example" };
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.CardToSave=creditCard;
			Assert.IsTrue(CardTransactionCalls.TryRecord(cardRun,cardOutcome,out ApiException? exception));
			Assert.IsNull(exception);
			AssertJson("{'Reference':'"+cardRun.Reference+"','Result':'Approved','TransactionID':'R-1001','Amount':50,'MerchantFee':1.5,'PayNote':'Front desk\\r\\nRef Number: R-1001','Receipt':'RECEIPT',"
				+"'SavedCard':{'Token':'"+TOKEN+"','TokenExpiration':'2029-05-31','MaskedNumber':'XXXXXXXXXXXX1111','Expiration':'2029-05-31','Zip':'00000','CardHolderName':'Pat Example'}}",_kit.GetBody());
			_kit.AssertRequests("POST /cardtransactions/"+cardRun.CardTransactionNum+"/Result");
			Assert.AreEqual(1,_kit.GetPayments().Count);
			Assert.AreNotEqual(0,cardRun.Recorded!.PayNum);
			Assert.AreEqual(0,CardResultsKept.GetCount());
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains(TOKEN)));
		}

		///<summary>What staff typed goes with the start, masked: it stands when the server writes the payment by itself. A stored payment has its note already, and an empty one is not sent.</summary>
		[TestMethod]
		public void ANewPaymentsNote_GoesWithTheStart() {
			string? send(string payNote,bool isStored) {
				CardStart cardStart=MakeStart();
				B.Payment payment=cardStart.Payment!.PaymentCur;
				payment.PayNote=payNote;
				if(isStored) {
					payment.PayNum=71;
					_kit.StorePayment(payment);
					cardStart.Payment=new PaymentToSave(payment,payment.Clone(),cardStart.Payment.ListPaySplits,new List<B.PaySplit>());
				}
				CardTransactionCalls.Start(cardStart,_kit.Yes);
				JsonObject body=_kit.GetBodies().Last(x => x.ContainsKey("Kind"));
				return (string?)body["Payment"]!["PayNote"];
			}
			Assert.AreEqual("Mother pays. Card XXXXXXXXXXXX1111",send("Mother pays. Card 4111111111111111",false));
			Assert.IsNull(send("",false));
			Assert.IsNull(send("Mother pays.",true));
		}

		///<summary>"Apply to Recurring Charge" goes with the start and with CareCredit's page: the approval writes the payment, and without the card's row the nightly run would charge the card again.
		///On a stored payment too, but not what is stored so already.</summary>
		[TestMethod]
		public void TheMarkOfARecurringCharge_GoesWithTheDraft() {
			_kit.Api.Serve(ApiOperations.OpenCareCreditPage,call => new JsonObject { ["CareCreditWebResponseNum"]=5,["CardTransactionNum"]=6,["PageUrl"]="https://carecredit.example.com/page" });
			PaymentToSave makeMarked(bool isStored,bool isMarkedBefore=false) {
				PaymentToSave paymentToSave=MakeStart().Payment!;
				B.Payment payment=paymentToSave.PaymentCur;
				if(isStored) {
					payment.PayNum=71;
					payment.IsRecurringCC=isMarkedBefore;
					payment.RecurringChargeDate=isMarkedBefore ? new DateTime(2026,11,15) : DateTime.MinValue;
					_kit.StorePayment(payment);
					paymentToSave=new PaymentToSave(payment,payment.Clone(),paymentToSave.ListPaySplits,new List<B.PaySplit>());
				}
				payment.IsRecurringCC=true;
				payment.RecurringChargeDate=new DateTime(2026,11,15);
				paymentToSave.CreditCardNum=isMarkedBefore ? 0 : 15;
				return paymentToSave;
			}
			string getFields(JsonObject body) {
				JsonObject payment=body["Payment"]!.AsObject();
				return string.Join(" ",new[] { "IsRecurringCharge","RecurringChargeDate","CreditCardNum" }.Where(payment.ContainsKey).Select(x => x+"="+payment[x]));
			}
			const string MARKED="IsRecurringCharge=true RecurringChargeDate=2026-11-15 CreditCardNum=15";
			foreach(bool isStored in new[] { false,true }) {
				CardStart cardStart=MakeStart();
				cardStart.Payment=makeMarked(isStored);
				CardTransactionCalls.Start(cardStart,_kit.Yes);
				Assert.AreEqual(MARKED,getFields(_kit.GetBodies().Last(x => x.ContainsKey("Kind"))));
			}
			CardStart cardStartBefore=MakeStart();
			cardStartBefore.Payment=makeMarked(true,isMarkedBefore:true);
			CardTransactionCalls.Start(cardStartBefore,_kit.Yes);
			Assert.AreEqual("",getFields(_kit.GetBodies().Last(x => x.ContainsKey("Kind"))));
			CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			Assert.AreEqual("",getFields(_kit.GetBodies().Last(x => x.ContainsKey("Kind"))));
			CardTransactionCalls.OpenCareCreditPage(makeMarked(false),new SystemCareCreditPageRequest { LandingPage="PR",ServiceType="C",PatNum=5,ClinicNum=3,PurchaseAmount=50 },_kit.Yes);
			Assert.AreEqual(MARKED,getFields(_kit.GetBody()));
		}

		///<summary>A plan's overpayment is asked about before the card is run: the answer is a member of the draft. The stand-in refuses a field that the operation doesn't have, as the service does.
		///</summary>
		[TestMethod]
		public void WhatBecomesOfAPlansOverpayment_IsAnsweredInTheDraft() {
			_kit.Api.Serve(ApiOperations.OpenCareCreditPage,call => new JsonObject { ["CareCreditWebResponseNum"]=5,["CardTransactionNum"]=6,["PageUrl"]="https://carecredit.example.com/page" });
			string? answer(ApiQuestion apiQuestion) {
				_kit.ListAsked.Add(apiQuestion.Code);
				return "Prepayment";
			}
			_kit.Api.RefusalNext=ProceduresApiKit.Question(PaymentSaves.CodePlanOverpaid,"Overpaid.");
			CardTransactionCalls.Start(MakeStart(),answer);
			JsonObject body=_kit.GetBodies().Last(x => x.ContainsKey("Kind"));
			Assert.AreEqual("Prepayment",(string?)body["Payment"]!["PlanOverpayment"]);
			Assert.IsFalse(body.ContainsKey("PlanOverpayment"));
			_kit.Api.RefusalNext=ProceduresApiKit.Question(PaymentSaves.CodePlanOverpaid,"Overpaid.");
			CardTransactionCalls.OpenCareCreditPage(MakeStart().Payment!,new SystemCareCreditPageRequest { LandingPage="PR",ServiceType="C",PatNum=5,ClinicNum=3,PurchaseAmount=50 },answer);
			Assert.AreEqual("Prepayment",(string?)_kit.GetBody()["Payment"]!["PlanOverpayment"]);
			CollectionAssert.AreEqual(new[] { PaymentSaves.CodePlanOverpaid,PaymentSaves.CodePlanOverpaid },_kit.ListAsked);
		}

		///<summary>Every operation that has the answer to a plan's overpayment gets it where the specification has it.</summary>
		[TestMethod]
		public void WhatBecomesOfAPlansOverpayment_IsWhereEachOperationHasIt() {
			List<string> listOperations=new List<string>();
			foreach(ApiOperation apiOperation in ApiOperations.All.Where(x => x.TypeRequest!=null)) {
				bool isInPayment=apiOperation.TypeRequest!.GetProperty("Payment")?.PropertyType.GetProperty("PlanOverpayment")!=null;
				if(!isInPayment && apiOperation.TypeRequest.GetProperty("PlanOverpayment")==null) {
					continue;
				}
				listOperations.Add(apiOperation.OperationId);
				JsonObject body=new JsonObject();
				if(isInPayment) {
					body["Payment"]=new JsonObject();
				}
				LedgerCalls.SetAnswer(body,PaymentSaves.CodePlanOverpaid,"Principal");
				Assert.AreEqual("Principal",(string?)(isInPayment ? body["Payment"]! : body)["PlanOverpayment"],apiOperation.OperationId);
				Assert.AreEqual(1,body.Count,apiOperation.OperationId);
			}
			CollectionAssert.IsSubsetOf(new[] { "savePayment","startCardTransaction","openCareCreditPage" },listOperations);
		}

		///<summary>What a part of the payment was for is gone when the approval is put on the account: staff are told at once, also of an answer that is recorded later.</summary>
		[TestMethod]
		public void APartThatBecameAPrepayment_IsSaid() {
			CardRunL.FuncGetNameOverride=x => "Patient "+x;
			void serve(params JsonObject[] arraySplits) {
				_kit.ServeCards(x => x["UnallocatedSplits"]=new JsonArray(arraySplits.Select(y => (JsonNode?)y.DeepClone()).ToArray()));
			}
			JsonObject jsonObjectProcedure=new JsonObject { ["PatNum"]=5,["SplitAmt"]=40,["ProcNum"]=41 };
			JsonObject jsonObjectPlan=new JsonObject { ["PatNum"]=6,["SplitAmt"]=10,["PayPlanNum"]=12,["PayPlanChargeNum"]=13 };
			serve(jsonObjectProcedure);
			Assert.IsTrue(CardRunL.Record(null,CardTransactionCalls.Start(MakeStart(),_kit.Yes),MakeApproved()));
			Assert.AreEqual("The payment is recorded, but "+40m.ToString("c")+" could not go to its procedure any more: it is a prepayment now.",_listMessages.Single());
			_listMessages.Clear();
			serve(jsonObjectProcedure,jsonObjectPlan);
			CardRunL.Record(null,CardTransactionCalls.Start(MakeStart(),_kit.Yes),MakeApproved());
			StringAssert.EndsWith(_listMessages.Single(),"They are prepayments now:\r\n"+40m.ToString("c")+", its procedure\r\n"+10m.ToString("c")+" of Patient 6, its payment plan");
			_listMessages.Clear();
			serve();
			CardRunL.Record(null,CardTransactionCalls.Start(MakeStart(),_kit.Yes),MakeApproved());
			Assert.AreEqual(0,_listMessages.Count);
			//kept, and sent later
			serve(jsonObjectProcedure);
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardResultsKept.Keep(cardRun,MakeApproved());
			CardRunL.SendKept(null);
			StringAssert.Contains(_listMessages.Single(),"It is recorded now.");
			StringAssert.Contains(_listMessages.Single(),"could not go to its procedure any more");
			Assert.IsFalse(_listMessages.Single().Contains("Credit Card Manage"),"No card was to be saved.");
		}

		///<summary>What is told of a kept answer is told once: also when the server went away in between and the patient's name can't be read.</summary>
		[TestMethod]
		public void AKeptAnswer_IsTold_WithoutTheName_WhenItCannotBeRead() {
			CardRunL.FuncGetNameOverride=x => throw new ApiUnavailableException("getPatient","The OpenPMS API is not answering.");
			//with a part that became a prepayment: an answer without anything to tell is recorded in silence
			_kit.ServeCards(x => x["UnallocatedSplits"]=new JsonArray(new JsonObject { ["PatNum"]=5,["SplitAmt"]=40,["ProcNum"]=41 }));
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardResultsKept.Keep(cardRun,MakeApproved());
			CardRunL.SendKept(null);
			StringAssert.Contains(_listMessages.Single(),"for patient number 5 was approved earlier");
		}

		///<summary>The API asks about the same amount twice in a day, in the program's words; a No runs no card.</summary>
		[TestMethod]
		public void TheSameAmountToday_IsAskedByTheApi_AndANoRunsNoCard() {
			_kit.Api.RefusalNext=ProceduresApiKit.Question(CardTransactionCalls.CodeSameAmountToday,"The API's words.");
			Assert.IsNull(CardRunL.Start(null,MakeStart()));
			CollectionAssert.AreEqual(new[] { "This patient already has a card payment of this amount today. Charge again?" },_listMessages);
			_kit.AssertRequests("POST /cardtransactions/Start");
			_dialogResult=DialogResult.Yes;
			_kit.Api.RefusalNext=ProceduresApiKit.Question(CardTransactionCalls.CodeSameAmountToday,"The API's words.");
			CardRun cardRun=CardRunL.Start(null,MakeStart())!;
			AssertJson("{'same_amount_today':'Yes'}",_kit.GetBodies().Last(x => x.ContainsKey("Kind"))["Answers"]);
			_kit.AssertRequests("POST /cardtransactions/Start","POST /cardtransactions/Start","POST /cardtransactions/"+cardRun.CardTransactionNum+"/Send");
		}

		[TestMethod]
		public void Refused_OrNotReached_RunsNoCard_AndSaysSo() {
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"accounting_locked","The accounting is locked for this date.");
			Assert.IsNull(CardRunL.Start(null,MakeStart()));
			StringAssert.Contains(_listMessages.Single(),"The accounting is locked for this date.");
			StringAssert.Contains(_listMessages.Single(),"The card was not run.");
			_kit.AssertRequests("POST /cardtransactions/Start");
		}

		///<summary>Started, and whether it was marked as sent is not known: the card company is not asked, and the API is told so.</summary>
		[TestMethod]
		public void WhenSendIsNotAnswered_TheCardIsNotRun_AndTheApiIsTold() {
			_kit.ServeCards(actionSend:() => _kit.Api.CountAnswersToLose=10);
			Assert.Throws<ApiException>(() => CardTransactionCalls.Start(MakeStart(),_kit.Yes));
			_kit.Api.CountAnswersToLose=0;
			CardResultsKept.SendAll();
			Assert.AreEqual(CardOutcome.NotSent,(string?)_kit.GetBody()["Result"]);
			Assert.AreEqual(0,CardResultsKept.GetCount());
			Assert.AreEqual(0,_kit.GetPayments().Count);
		}

		///<summary>Another transaction of the same amount was sent between this one's start and its send: the card is not run, staff read why, and the prepared one ends as not sent.</summary>
		[TestMethod]
		public void AnotherOneSentMeanwhile_TheCardIsNotRun() {
			_kit.Api.ActionBeforeWrite=() => _kit.Api.ActionBeforeWrite=() => _kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"card_transaction_open","A transaction of this amount is still open.");
			Assert.IsNull(CardRunL.Start(null,MakeStart()));
			StringAssert.Contains(_listMessages.Single(),"A transaction of this amount is still open.");
			StringAssert.Contains(_listMessages.Single(),"The card was not run.");
			Assert.AreEqual(CardOutcome.NotSent,(string?)_kit.GetBody()["Result"]);
			Assert.AreEqual(0,CardResultsKept.GetCount());
		}

		///<summary>A void of a charge that is not here: the payment goes with it as its draft, and the number as staff typed it; an insurer's has the number alone.</summary>
		[TestMethod]
		public void AVoidWithoutItsCharge_HasADraft_AndTheNumberThatWasTyped() {
			CardStart cardStart=MakeStart(CardKinds.Void);
			cardStart.OriginalTransactionID="77001";
			cardStart.Payment!.ListPaySplits[0].SplitAmt=-50;
			CardRun cardRun=CardTransactionCalls.Start(cardStart,_kit.Yes);
			JsonObject body=_kit.GetBodies()[0];
			Assert.AreEqual("77001",(string?)body["OriginalTransactionID"]);
			Assert.AreEqual(-50m,(decimal)body["Payment"]!["Splits"]![0]!["SplitAmt"]!);
			Assert.IsFalse(body.ContainsKey("OriginalPayNum") || body.ContainsKey("OriginalTransactionNum"));
			Assert.IsTrue(CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _));
			Assert.AreEqual(-50m,(decimal)_kit.GetWhole("payments",cardRun.Recorded!.PayNum!.Value)["Payment"]!["PayAmt"]!);
			_kit.Api.Documents["/cardtransactions/12"]=new JsonObject { ["CardTransactionNum"]=12,["TransactionID"]="R-900" };
			cardStart.OriginalTransactionNum=12;
			_kit.TakeRequests();
			CardTransactionCalls.Start(cardStart,_kit.Yes);
			Assert.IsFalse(_kit.GetBodies()[0].ContainsKey("OriginalTransactionID"),"With an original the typed number says nothing.");
		}

		///<summary>The number that the company gives the order (PayConnect's payment form) goes with the send. One that could be a card's number is not sent: the company is asked for another.</summary>
		[TestMethod]
		public void TheCompanysOrderNumber_GoesWithTheSend_UnlessItCouldBeACards() {
			Queue<string> queueNumbers=new Queue<string>(new[] { "ORD4111111111111111X","00 4111-1111 1111-1111","ORDER-12" });
			CardStart cardStart=MakeStart();
			cardStart.FuncGetProcessorReference=() => queueNumbers.Dequeue();
			CardTransactionCalls.Start(cardStart,_kit.Yes);
			AssertJson("{'ProcessorReference':'ORDER-12'}",_kit.GetBodies()[1]);
			Assert.AreEqual(0,queueNumbers.Count);
			int count=0;
			cardStart=MakeStart();
			cardStart.FuncGetProcessorReference=() => { count++; return "4111111111111111"; };
			_kit.TakeRequests();
			CardTransactionCalls.Start(cardStart,_kit.Yes);
			Assert.AreEqual(5,count);
			Assert.IsFalse(_kit.GetBodies().Any(x => x.ContainsKey("ProcessorReference")),"The list doesn't have it, and the card is run.");
			//The company can't be asked for a form: nothing was sent.
			cardStart.FuncGetProcessorReference=() => throw new ODException("No form.");
			Assert.ThrowsExactly<ODException>(() => CardTransactionCalls.Start(cardStart,_kit.Yes));
			Assert.AreEqual(CardOutcome.NotSent,(string?)_kit.GetBody()["Result"]);
		}

		[TestMethod]
		public void AnAmountEnteredAtTheTerminal_IsLeftOut_AndComesWithTheResult() {
			B.PaySplit paySplit=new B.PaySplit { PatNum=5,SplitAmt=0,ProvNum=2 };
			CardStart cardStart=new CardStart(CardKinds.Sale,B.CreditCardSource.XServer,3,null) { PatNum=5,Payment=new PaymentToSave(new B.Payment { PatNum=5,PayDate=new DateTime(2026,12,1) },null,
				new List<B.PaySplit> { paySplit },new List<B.PaySplit>()) };
			CardRun cardRun=CardTransactionCalls.Start(cardStart,_kit.Yes);
			Assert.IsFalse(_kit.GetBodies()[0].ContainsKey("Amount"));
			Assert.IsTrue(CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _));
			Assert.AreEqual(50m,(decimal)_kit.GetBody()["Amount"]!);
		}

		///<summary>A refund of work not performed: its adjustments go with the start, their notes come again with the result, without a card number both times.</summary>
		[TestMethod]
		public void ARefundsAdjustments_GoWithTheStart_AndTheirNotesWithTheResult() {
			CardStart cardStart=MakeStart(CardKinds.Refund);
			cardStart.OriginalPayNum=71;
			cardStart.ListAdjustments.Add(new B.Adjustment { PatNum=5,AdjDate=new DateTime(2026,12,1),AdjAmt=-50,AdjType=31,AdjNote="Not done, card 4111111111111111" });
			cardStart.ListAnsweredAdjustments.Add(AdjustmentSaves.CodeOverpaidProcedures);
			CardRun cardRun=CardTransactionCalls.Start(cardStart,_kit.Yes);
			JsonObject body=_kit.GetBodies()[0];
			Assert.AreEqual(-50m,(decimal)body["Adjustments"]![0]!["AdjAmt"]!);
			Assert.AreEqual("Not done, card XXXXXXXXXXXX1111",(string?)body["Adjustments"]![0]!["AdjNote"]);
			AssertJson("{'overpaid_procedures':'Yes'}",body["Answers"]);
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.AdjustmentNotes.Add("Not done, card 4111111111111111");
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
			CardTransactionCalls.TryRecord(cardRun,cardOutcome,out _);
			CardRunL.SendKept(null);
			AssertJson("['Not done, card XXXXXXXXXXXX1111']",_kit.GetBody()["AdjustmentNotes"]);
		}

		///<summary>Global Payments V1's terminal gives a card's token with a decline too: the card is saved. When the program ended before the API had it, staff are told to add the card again.</summary>
		[TestMethod]
		public void ADeclineWithAToken_SavesTheCard() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardOutcome cardOutcome=new CardOutcome(CardOutcome.Declined) { CardToSave=new B.CreditCard { XChargeToken=TOKEN,CCNumberMasked="XXXXXXXXXXXX1111",CCExpiration=new DateTime(2029,5,1) } };
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
			Assert.IsFalse(CardTransactionCalls.TryRecord(cardRun,cardOutcome,out _));
			Assert.AreEqual(TOKEN,(string?)_kit.GetBody()["SavedCard"]!["Token"]);
			CardRunL.SendKept(null);
			Assert.IsFalse(_kit.GetBody().ContainsKey("SavedCard"),"A token is never kept.");
			StringAssert.Contains(_listMessages.Single(),"dd it again");
		}
		#endregion The three calls

		#region An answer the API does not have
		///<summary>The money rule: an approval is never lost. The window keeps it and sends the same request again, this computer keeps it without card data, and there is one payment.</summary>
		[TestMethod]
		public void AnApproval_ThatDoesNotReachTheApi_IsKept_AndSentAgain_AsTheSameRequest() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			_kit.TakeRequests();
			_kit.Api.CountAnswersToLose=100;
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.CardToSave=new B.CreditCard { PayConnectToken=TOKEN,CCNumberMasked="XXXXXXXXXXXX1111" };
			Assert.IsFalse(CardRunL.Record(null,cardRun,cardOutcome));
			StringAssert.StartsWith(_listMessages.Single(),"The card was charged. The payment is not recorded yet. Do not run the card again.");
			string text=Encoding.Latin1.GetString(File.ReadAllBytes(Directory.GetFiles(_folder).Single()));
			foreach(string part in new[] { TOKEN,"1111","Front desk","RECEIPT","PatNum","R-1001",cardRun.Reference }) {
				Assert.IsFalse(text.Contains(part),part+" is kept on this computer.");
			}
			_kit.Api.CountAnswersToLose=0;
			Assert.IsTrue(CardRunL.RecordAgain(null,cardRun));
			Assert.AreEqual(1,_kit.GetPayments().Count);
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
			Assert.AreEqual(TOKEN,(string?)_kit.GetBody()["SavedCard"]!["Token"]);
			Assert.AreEqual(0,CardResultsKept.GetCount());
			_kit.TakeRequests();
			Assert.IsTrue(CardRunL.RecordAgain(null,cardRun),"Recorded once.");
			_kit.AssertRequests();
		}

		///<summary>The window or the program was closed since: the next card, or the next payment window, sends it.</summary>
		[TestMethod]
		public void AnApproval_OfAClosedWindow_IsSentByTheNextCard() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
			CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _);
			Assert.AreEqual(1,CardResultsKept.GetCount());
			_kit.TakeRequests();
			CardRun cardRun2=CardRunL.Start(null,MakeStart(amount:20))!;
			_kit.AssertRequests("POST /cardtransactions/"+cardRun.CardTransactionNum+"/Result","POST /cardtransactions/Start","POST /cardtransactions/"+cardRun2.CardTransactionNum+"/Send");
			Assert.AreEqual(1,_kit.GetPayments().Count);
			Assert.AreEqual(0,CardResultsKept.GetCount());
		}

		///<summary>The program was closed between the approval and its result: the repeat has the values of the first try, with the note and the receipt, and no card.</summary>
		[TestMethod]
		public void AfterARestart_TheNoteAndTheReceiptArrive_AndStaffAreToldOnceAboutTheCard() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.CardToSave=new B.CreditCard { PayConnectToken=TOKEN,CCNumberMasked="XXXXXXXXXXXX1111" };
			_kit.TakeRequests();
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
			Assert.IsFalse(CardTransactionCalls.TryRecord(cardRun,cardOutcome,out _));
			JsonObject bodyFirst=_kit.GetBody();
			_kit.TakeRequests();
			CardRunL.SendKept(null);
			JsonObject bodyAgain=_kit.GetBody();
			Assert.AreEqual("Front desk\r\nRef Number: R-1001",(string?)bodyAgain["PayNote"]);
			Assert.AreEqual("RECEIPT",(string?)bodyAgain["Receipt"]);
			Assert.IsTrue(bodyFirst.Remove("SavedCard"));
			Assert.IsTrue(JsonNode.DeepEquals(bodyFirst,bodyAgain),bodyFirst+"\n"+bodyAgain);
			Assert.AreEqual(0,Directory.GetFiles(_folder).Length,"Gone as soon as the API has it.");
			JsonObject payment=_kit.GetPayments().Single()["Payment"]!.AsObject();
			Assert.AreEqual("RECEIPT",(string?)payment["Receipt"]);
			string message=_listMessages.Single();
			StringAssert.StartsWith(message,"A card transaction of "+50m.ToString("c")+" for Patient 5 was approved earlier and could not be recorded then. It is recorded now.");
			StringAssert.Contains(message,"The card was not saved with the patient. Add it again in Credit Card Manage.");
			Assert.IsFalse(message.Contains("receipt"),message);
			CardRunL.SendKept(null);
			Assert.AreEqual(1,_listMessages.Count,"Once.");
		}

		///<summary>No card was to be saved, or the first try did reach the API with it: nobody is told anything.</summary>
		[TestMethod]
		public void AfterARestart_WithNoCardToAddAgain_NothingIsSaid() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
			CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _);
			CardRunL.SendKept(null);
			cardRun=CardTransactionCalls.Start(MakeStart(amount:20),_kit.Yes);
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.Amount=20;
			cardOutcome.CardToSave=new B.CreditCard { PayConnectToken=TOKEN,CCNumberMasked="XXXXXXXXXXXX1111" };
			_kit.Api.CountAnswersToLose=100;
			CardTransactionCalls.TryRecord(cardRun,cardOutcome,out _);
			_kit.Api.CountAnswersToLose=0;
			CardRunL.SendKept(null);
			Assert.AreEqual(0,CardResultsKept.GetCount());
			Assert.AreEqual(2,_kit.GetPayments().Count);
			Assert.AreEqual(0,_listMessages.Count,string.Join("\n",_listMessages));
		}

		///<summary>Windows can't protect the file: the numbers and the amount are kept, and never the texts.</summary>
		[TestMethod]
		public void WhenTheFileCannotBeProtected_TheTextsAreNotKept_AndStaffAreTold() {
			CardResultsKept.FuncProtectOverride=x => throw new CryptographicException("Synthetic.");
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.CardToSave=new B.CreditCard { PayConnectToken=TOKEN,CCNumberMasked="XXXXXXXXXXXX1111" };
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
			CardTransactionCalls.TryRecord(cardRun,cardOutcome,out _);
			string text=File.ReadAllText(Directory.GetFiles(_folder).Single());
			StringAssert.Contains(text,"R-1001");
			foreach(string part in new[] { TOKEN,"1111","Front desk","RECEIPT" }) {
				Assert.IsFalse(text.Contains(part),part+" is kept in plain.");
			}
			_kit.TakeRequests();
			CardRunL.SendKept(null);
			AssertJson("{'Reference':'"+cardRun.Reference+"','Result':'Approved','TransactionID':'R-1001','Amount':50,'MerchantFee':1.5}",_kit.GetBody());
			StringAssert.Contains(_listMessages.Single(),"The card company's note and the receipt are not on it.");
			Assert.AreEqual(0,CardResultsKept.GetCount());
		}

		[TestMethod]
		public void AFileOfTheFirstBuilds_IsStillSent() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			Directory.CreateDirectory(_folder);
			File.WriteAllText(Path.Combine(_folder,cardRun.CardTransactionNum+".json"),"{\"CardTransactionNum\":"+cardRun.CardTransactionNum+",\"Reference\":\""+cardRun.Reference
				+"\",\"Result\":\"Approved\",\"TransactionID\":\"R-1001\",\"Amount\":50,\"MerchantFee\":0,\"XWebResponseNum\":0,\"PaymentStatus\":\"None\"}");
			Assert.AreEqual(1,CardResultsKept.GetCount());
			_kit.TakeRequests();
			CardRunL.SendKept(null);
			AssertJson("{'Reference':'"+cardRun.Reference+"','Result':'Approved','TransactionID':'R-1001','Amount':50}",_kit.GetBody());
			Assert.AreEqual(0,CardResultsKept.GetCount());
			Assert.AreEqual(1,_kit.GetPayments().Count);
			Assert.AreEqual(0,_listMessages.Count);
		}

		///<summary>A file that nobody can read, for example one copied from another Windows user, stops nothing.</summary>
		[TestMethod]
		public void AFileThatCannotBeRead_IsLeftAlone() {
			Directory.CreateDirectory(_folder);
			File.WriteAllBytes(Path.Combine(_folder,"77.json"),new byte[] { 1,2,3,4 });
			Assert.AreEqual(0,CardResultsKept.SendAll());
			Assert.AreEqual(1,Directory.GetFiles(_folder).Length);
		}

		///<summary>The API will never take it: it is not sent by itself any more, and staff get what they need to enter it by hand, once.</summary>
		[TestMethod]
		public void AnApproval_RefusedForGood_IsNotSentAgain_AndStaffAreToldAtOnce() {
			int count=0;
			foreach(int status in new[] { 400,404,422 }) {
				CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
				CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _);
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(status,"refused","There is no such card transaction.");
				CardRunL.SendKept(null);
				count++;
				string message=_listMessages.Single();
				foreach(string part in new[] { "The card was charged, and the payment is not on the account.","There is no such card transaction.","Patient 5",50m.ToString("c"),"PayConnect","number R-1001",
					DateTime.Today.ToShortDateString(),"Do not run the card again.","without running the card" })
				{
					StringAssert.Contains(message,part,status.ToString());
				}
				_listMessages.Clear();
				_kit.TakeRequests();
				CardRunL.SendKept(null);
				_kit.AssertRequests();
				Assert.AreEqual(0,_listMessages.Count,"Told once.");
				Assert.AreEqual(count,CardResultsKept.GetCount(),"It stays, for whoever looks for it.");
			}
		}

		///<summary>In the payment's own window: no "Try again?" for what can't be taken. A result that moved no money is thrown away, and one that may be taken later stays.</summary>
		[TestMethod]
		public void RefusedForGood_InTheWindow_AndWithoutMoney_AndNotForGood() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(CardKinds.Refund),_kit.Yes);
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(404,"not_found","There is no such card transaction.");
			Assert.IsFalse(CardRunL.Record(null,cardRun,MakeApproved()));
			StringAssert.StartsWith(_listMessages.Single(),"The money was given back to the card, and the refund is not on the account.");
			Assert.AreEqual(1,CardResultsKept.GetCount());
			_listMessages.Clear();
			Assert.IsTrue(CardRunL.RecordAgain(null,cardRun),"Save may still try.");
			Assert.AreEqual(0,CardResultsKept.GetCount());
			cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(404,"not_found","There is no such card transaction.");
			Assert.IsFalse(CardRunL.Record(null,cardRun,new CardOutcome(CardOutcome.Declined)));
			Assert.AreEqual(0,CardResultsKept.GetCount());
			Assert.AreEqual(0,_listMessages.Count);
			foreach((int status,string code) in new[] { (403,"forbidden"),(409,"record_busy"),(503,"unavailable") }) {
				cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(status,code,"Not now.");
				CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _);
				CardRunL.SendKept(null);
				Assert.AreEqual(0,CardResultsKept.GetCount(),code+": sent again, and taken.");
			}
			Assert.AreEqual(0,_listMessages.Count,string.Join("\n",_listMessages));
		}

		///<summary>The API no longer recognizes the request of an earlier try (422 idempotency_mismatch): the result itself is all right and is sent again at once with a new key, from the window and
		///from the kept file. Nobody is told anything, and only another refusal counts.</summary>
		[TestMethod]
		public void AResult_WhoseRequestTheApiNoLongerRecognizes_IsSentAgainWithANewKey() {
			foreach(bool isKept in new[] { false,true }) {
				CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
				if(isKept) {
					_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
					Assert.IsFalse(CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _));
				}
				_kit.TakeRequests();
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(422,"idempotency_mismatch","The key was used for another request.");
				if(isKept) {
					CardRunL.SendKept(null);
				}
				else {
					Assert.IsTrue(CardRunL.Record(null,cardRun,MakeApproved()));
				}
				string path="/cardtransactions/"+cardRun.CardTransactionNum+"/Result";
				List<string> listKeys=_kit.Server.GetRequests().Where(x => x.PathAndQuery.EndsWith(path,StringComparison.Ordinal)).Select(x => x.GetHeader("Idempotency-Key")).ToList();
				Assert.AreEqual(2,listKeys.Count,"Sent twice.");
				Assert.AreNotEqual(listKeys[0],listKeys[1],"With a new key.");
				Assert.AreEqual("R-1001",(string?)_kit.GetBody()["TransactionID"]);
				Assert.AreEqual(0,CardResultsKept.GetCount());
				Assert.AreEqual(0,_listMessages.Count,string.Join("\n",_listMessages));
			}
			foreach(string code in new[] { "idempotency_mismatch","card_number" }) {
				CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(422,"idempotency_mismatch","The key was used for another request.");
				_kit.Api.ActionBeforeWrite=() => _kit.Api.ActionBeforeWrite=() => _kit.Api.RefusalNext=ProceduresApiKit.Refused(422,code,"This result can't be taken.");
				Assert.IsFalse(CardRunL.Record(null,cardRun,MakeApproved()));
				StringAssert.Contains(_listMessages.Single(),"This result can't be taken.",code);
				Assert.IsFalse(_listMessages[0].Contains("changed since"),_listMessages[0]);
				Assert.IsNotNull(cardRun.Refused,code);
				_listMessages.Clear();
			}
		}

		///<summary>A computer that also works with a test database: each result goes to its own API, also with the same number.</summary>
		[TestMethod]
		public void AResultOfAnotherDatabase_IsNotSentHere() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardResultsKept.PracticeOverride="test-server/practice_test";
			CardResultsKept.Keep(cardRun,new CardOutcome(CardOutcome.Approved) { TransactionID="R-1",Amount=7 });
			CardResultsKept.PracticeOverride="server/practice";
			Assert.AreEqual(0,CardResultsKept.GetCount());
			CardResultsKept.Keep(cardRun,MakeApproved());
			Assert.AreEqual(2,Directory.GetFiles(_folder).Length);
			_kit.TakeRequests();
			Assert.AreEqual(0,CardResultsKept.SendAll());
			Assert.AreEqual("R-1001",(string?)_kit.GetBody()["TransactionID"]);
			CardResultsKept.PracticeOverride="TEST-SERVER/practice_test";
			Assert.AreEqual(1,CardResultsKept.GetCount(),"The other's stays for its own database.");
		}

		///<summary>What the card company or staff put into the note: neither the first try nor the kept file has a whole number or a token.</summary>
		[TestMethod]
		public void TheNoteAndTheReceipt_LoseCardData_BeforeTheFirstTry() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.PayNote="ACCOUNT=4111111111111111\r\nXCACCOUNTID="+TOKEN+"\r\nPaySimple Account ID: 7300000001\r\nCall 555-0100";
			cardOutcome.Receipt="Account.......4111111111111111\r\nTotal Amt.....50.00";
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
			CardTransactionCalls.TryRecord(cardRun,cardOutcome,out _);
			foreach(int i in new[] { 1,2 }) {
				JsonObject body=_kit.GetBody();
				Assert.AreEqual("ACCOUNT=XXXXXXXXXXXX1111\r\nXCACCOUNTID=(not kept)\r\nPaySimple Account ID: (not kept)\r\nCall 555-0100",(string?)body["PayNote"],"Try "+i);
				Assert.AreEqual("Account.......XXXXXXXXXXXX1111\r\nTotal Amt.....50.00",(string?)body["Receipt"],"Try "+i);
				CardRunL.SendKept(null);
			}
		}

		///<summary>A card number that staff typed (number 77) goes neither to the API nor into the kept file; the numbers of the transaction, of what it undoes and ours stay, whatever they look like.</summary>
		[TestMethod]
		public void TheNoteAndTheReceipt_LoseATypedCardNumber_AndKeepTheTransactionsNumbers() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.TransactionID="4111111111111111";
			cardOutcome.PayNote="Card 5555 5555 5555 4444 0530 123\r\nPaid 4111111111111111 "+cardRun.Reference;
			cardOutcome.Receipt="Phone 425-555-0123 425-555-0145, 378282246310005\r\nPaid 4111111111111111";
			cardOutcome.AdjustmentNotes=new List<string> { "Visa 4000000000000002" };
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
			CardTransactionCalls.TryRecord(cardRun,cardOutcome,out _);
			Assert.AreEqual("Visa XXXXXXXXXXXX0002",cardOutcome.AdjustmentNotes[0]);
			foreach(int i in new[] { 1,2 }) {
				JsonObject body=_kit.GetBody();
				Assert.AreEqual("4111111111111111",(string?)body["TransactionID"],"Try "+i);
				Assert.AreEqual("Card XXXX XXXX XXXX 4444 0530 ***\r\nPaid 4111111111111111 "+cardRun.Reference,(string?)body["PayNote"],"Try "+i);
				Assert.AreEqual("Phone 425-555-0123 425-555-0145, XXXXXXXXXXX0005\r\nPaid 4111111111111111",(string?)body["Receipt"],"Try "+i);
				CardRunL.SendKept(null);
			}
		}

		///<summary>An end that the API has already is no reason to keep one here.</summary>
		[TestMethod]
		public void AResult_ThatTheApiHasInAnotherWay_IsForgotten() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardResultsKept.Keep(cardRun,new CardOutcome(CardOutcome.Unknown));
			Assert.AreEqual(1,CardResultsKept.GetCount());
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"card_transaction_state","It has another end.");
			Assert.AreEqual(0,CardResultsKept.SendAll());
			Assert.AreEqual(0,CardResultsKept.GetCount());
		}

		///<summary>A decline that does not reach the API bothers nobody: it goes with the next card.</summary>
		[TestMethod]
		public void ADecline_MakesNoPayment_AndNoMessage() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			Assert.IsTrue(CardRunL.Record(null,cardRun,new CardOutcome(CardOutcome.Declined)));
			AssertJson("{'Reference':'"+cardRun.Reference+"','Result':'Declined'}",_kit.GetBody());
			Assert.AreEqual(0,_kit.GetPayments().Count);
			Assert.AreEqual(0,_listMessages.Count);
		}
		#endregion An answer the API does not have

		#region What the API says of an approval
		[TestMethod]
		public void WhatAPersonHasToDo_IsSaid() {
			_kit.ServeCards(x => { x["AccountState"]="NeedsPerson"; x["PayNum"]=null; });
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			Assert.IsTrue(CardRunL.Record(null,cardRun,MakeApproved()));
			StringAssert.Contains(_listMessages.Single(),"someone has to check it first");
			StringAssert.Contains(_listMessages.Single(),cardRun.Reference);
			_listMessages.Clear();
			_kit.ServeCards(x => { x["AccountingTransactionSkipped"]=true; x["IsCardSaved"]=false; });
			cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardOutcome cardOutcome=MakeApproved();
			cardOutcome.CardToSave=new B.CreditCard { XChargeToken=TOKEN,CCNumberMasked="XXXXXXXXXXXX1111" };
			Assert.IsTrue(CardRunL.Record(null,cardRun,cardOutcome));
			Assert.AreEqual(2,_listMessages.Count);
			StringAssert.Contains(_listMessages[0],"The card could not be saved with the patient.");
			StringAssert.Contains(_listMessages[1],"by hand");
		}
		#endregion What the API says of an approval

		#region Void
		[TestMethod]
		public void AVoid_NamesTheTransactionOfThePayment_OrThePaymentAlone() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _);
			long payNum=cardRun.Recorded!.PayNum!.Value;
			Assert.IsTrue(CardTransactionCalls.TryGetNumToVoid(payNum,null,out long numOriginal));
			Assert.AreEqual(cardRun.CardTransactionNum,numOriginal);
			_kit.TakeRequests();
			CardRun cardRunVoid=CardTransactionCalls.Start(new CardStart(CardKinds.Void,B.CreditCardSource.PayConnect,3,50) { PatNum=5,OriginalTransactionNum=cardRun.CardTransactionNum,
				OriginalPayNum=payNum },_kit.Yes);
			JsonObject body=_kit.GetBodies()[0];
			Assert.AreEqual(cardRun.CardTransactionNum,(long)body["OriginalTransactionNum"]!);
			Assert.IsFalse(body.ContainsKey("OriginalPayNum"));
			Assert.IsFalse(body.ContainsKey("Payment"));
			Assert.AreEqual("R-1001",cardRunVoid.OriginalTransactionID);
			//a payment of before there were card transactions
			_kit.StorePayment(new B.Payment { PayNum=71,PatNum=5,PayAmt=50,PayDate=new DateTime(2026,12,1) });
			Assert.IsTrue(CardTransactionCalls.TryGetNumToVoid(71,"R-1001",out numOriginal));
			Assert.AreEqual(0,numOriginal);
			_kit.TakeRequests();
			CardTransactionCalls.Start(new CardStart(CardKinds.Void,B.CreditCardSource.PayConnect,3,50) { PatNum=5,OriginalPayNum=71 },_kit.Yes);
			Assert.AreEqual(71,(long)_kit.GetBodies()[0]["OriginalPayNum"]!);
		}

		///<summary>Old data: a payment with two approved charges. Neither is taken unless the charge's number is known; one that was voided, a try that was declined, and the same number twice don't count.</summary>
		[TestMethod]
		public void AVoid_OfAPaymentWithTwoCharges_TakesNone() {
			void store(params (long Num,string Kind,string State,string TransactionID,long VoidedBy)[] arrayCards) {
				_kit.StorePayment(new B.Payment { PayNum=71,PatNum=5,PayAmt=50,PayDate=new DateTime(2026,12,1) });
				_kit.GetWhole("payments",71)["CardTransactionNums"]=new JsonArray(arrayCards.Select(x => (JsonNode?)JsonValue.Create(x.Num)).ToArray());
				foreach((long num,string kind,string state,string transactionID,long voidedBy) in arrayCards) {
					_kit.Api.Documents["/cardtransactions/"+num]=new JsonObject { ["CardTransactionNum"]=num,["Reference"]="OP"+num,["Kind"]=kind,["Source"]="PayConnect",["ClinicNum"]=0,["PatNum"]=5,
						["Amount"]=50,["State"]=state,["AccountState"]="Written",["UserNum"]=7,["DateTimeStarted"]="2026-12-01T09:00:00-08:00",["PayNum"]=71,["TransactionID"]=transactionID,
						["ComputerName"]="WORKSTATION-1",["VoidedByTransactionNum"]=voidedBy==0 ? null : (JsonNode?)JsonValue.Create(voidedBy) };
				}
			}
			void assertVoids(bool isClear,long num,string number,string? numberKnown=null) {
				Assert.AreEqual(isClear,CardTransactionCalls.TryGetNumToVoid(71,numberKnown,out long numOriginal));
				Assert.AreEqual(num,numOriginal);
				Assert.AreEqual(isClear,CardTransactionCalls.TryGetNumberToVoid(71,out string numberOriginal));
				Assert.AreEqual(number,numberOriginal);
			}
			store((12,"Sale","Approved","77001",0),(13,"Sale","Approved","77002",0));
			assertVoids(false,0,"");
			assertVoids(false,0,"","77003");
			Assert.IsTrue(CardTransactionCalls.TryGetNumToVoid(71,"77002",out long numKnown));
			Assert.AreEqual(13,numKnown);
			store((12,"Sale","Approved","77001",14),(13,"Sale","Approved","77002",0),(14,"Void","Approved","77003",0),(15,"Sale","Declined","77004",0));
			assertVoids(true,13,"77002");
			store((12,"Sale","Approved","77001",0),(13,"Sale","Approved","77001",0));
			assertVoids(true,12,"77001");
			store((12,"Sale","Approved","OP12",0),(13,"Sale","Approved","OP13",0));
			assertVoids(false,0,"");
			store((12,"Sale","Approved","OP12",0));
			assertVoids(true,12,"");
		}

		///<summary>A void or refund that the card company answers with the number of the charge itself has none of its own: ours is sent, also from the kept file.</summary>
		[TestMethod]
		public void AVoid_AnsweredWithTheOriginalsNumber_SendsOurReference() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardTransactionCalls.TryRecord(cardRun,MakeApproved(),out _);
			foreach((string kind,long numOriginal,string numberAsked,string answered,bool isOwn) in new[] {
				(CardKinds.Void,cardRun.CardTransactionNum,"","R-1001",false),//as the API knows it
				(CardKinds.Void,0L,"R-900","R-900",false),//as the window asked for it
				(CardKinds.Refund,0L,"R-900","R-900",false),
				(CardKinds.Refund,0L,"R-900","0",false),//PaySimple's
				(CardKinds.Void,cardRun.CardTransactionNum,"R-900","R-1002",true) })
			{
				CardStart cardStart=new CardStart(kind,B.CreditCardSource.PayConnect,3,50) { PatNum=5,OriginalTransactionNum=numOriginal };
				cardStart.ListNumbersOriginal.Add(numberAsked);
				CardRun cardRunVoid=CardTransactionCalls.Start(cardStart,_kit.Yes);
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"record_busy","Someone else is saving this account.");
				CardTransactionCalls.TryRecord(cardRunVoid,new CardOutcome(CardOutcome.Approved) { TransactionID=answered,Amount=50 },out _);
				string expected=isOwn ? answered : cardRunVoid.Reference;
				Assert.AreEqual(expected,(string?)_kit.GetBody()["TransactionID"],kind+" "+answered);
				_kit.TakeRequests();
				CardResultsKept.SendAll();
				Assert.AreEqual(expected,(string?)_kit.GetBody()["TransactionID"],kind+" "+answered+", kept");
			}
		}

		///<summary>An insurer's card has no patient and no payment.</summary>
		[TestMethod]
		public void AnInsurersCard_NamesTheCarrier() {
			CardRun cardRun=CardTransactionCalls.Start(new CardStart(CardKinds.Sale,B.CreditCardSource.XServer,0,73.25m) { ClaimPaymentCarrier="Example Dental Plan",PayDate=new DateTime(2026,12,1) },_kit.Yes);
			AssertJson("{'Kind':'Sale','Source':'XServer','ClinicNum':0,'PatNum':null,'ComputerName':'"+ODEnvironment.MachineName+"','Amount':73.25,'ClaimPaymentCarrier':'Example Dental Plan',"
				+"'PayDate':'2026-12-01'}",_kit.GetBodies()[0]);
			CardTransactionCalls.TryRecord(cardRun,new CardOutcome(CardOutcome.Approved) { Amount=73.25m },out _);
			Assert.AreEqual(cardRun.Reference,(string?)_kit.GetBody()["TransactionID"],"The card company gave no number of its own.");
			Assert.AreEqual(0,_kit.GetPayments().Count);
		}
		#endregion Void

		#region X-Web
		[TestMethod]
		public void AnXWebVoid_IsStartedFirst_AndRecordedWithItsRow() {
			CardStart cardStart=new CardStart(CardKinds.Void,B.CreditCardSource.XWeb,3,50) { PatNum=5,OriginalPayNum=71 };
			B.XWebResponse? xWebResponse=CardRunL.RunXWeb(null,cardStart,() => {
				Assert.AreEqual(2,_kit.TakeRequests().Count,"The API knows of it before X-Web is asked.");
				return new B.XWebResponse { XWebResponseNum=8,TransactionID="000000001234",Amount=50,PayNote="Void",MaskedAcctNum="************1111",ResponseDescription="Approval" };
			});
			Assert.IsNotNull(xWebResponse);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(8,(long)body["XWebResponseNum"]!);
			Assert.AreEqual("000000001234",(string?)body["TransactionID"]);
			Assert.AreEqual(0,_listMessages.Count);
		}

		[TestMethod]
		public void AnXWebFailure_IsADecline_NotSent_OrNotKnown() {
			foreach((Exception exception,string result) in new (Exception,string)[] { (new ODException("Refused.",ODException.ErrorCodes.XWebDTGFailed),CardOutcome.Declined),
				(new ODException("Not set up.",ODException.ErrorCodes.XWebProgramProperties),CardOutcome.NotSent),(new System.Net.WebException("Lost."),CardOutcome.Unknown),
				(new ODException("No answer."),CardOutcome.Unknown) })
			{
				_listMessages.Clear();
				Assert.IsNull(CardRunL.RunXWeb(null,new CardStart(CardKinds.Refund,B.CreditCardSource.XWeb,3,50) { PatNum=5,OriginalPayNum=71 },() => throw exception));
				Assert.AreEqual(result,(string?)_kit.GetBody()["Result"]);
				Assert.AreEqual(result==CardOutcome.Unknown ? 2 : 1,_listMessages.Count);
			}
			Assert.AreEqual(0,_kit.GetPayments().Count);
		}
		#endregion X-Web

		#region Saved cards
		private static B.CreditCard MakeCard(Action<B.CreditCard>? action=null) {
			B.CreditCard creditCard=new B.CreditCard { CreditCardNum=CARD,PatNum=5,ClinicNum=3,CCNumberMasked="XXXXXXXXXXXX1111",CCExpiration=new DateTime(2029,5,1),Address="1 Example St",Zip="00000",
				Note="",ChargeAmt=25,DateStart=new DateTime(2026,12,1),PayPlanNum=0,ChargeFrequency="0|1,15",Procedures="D0120,D1110",CardHolderName="",IsRecurringActive=true,PayConnectToken=TOKEN };
			action?.Invoke(creditCard);
			return creditCard;
		}

		[TestMethod]
		public void ANewCard_AndACopy_AreOneRequest_WithoutAToken() {
			B.CreditCard creditCard=MakeCard(x => { x.CreditCardNum=0; x.CCNumberMasked="4111111111111111"; x.ChargeFrequency="1|2|1"; });
			CreditCardSaves.Create(creditCard,null,new[] { CreditCardSaves.CodeStopBeforeStart },_kit.Yes);
			AssertJson("{'CCNumberMasked':'XXXXXXXXXXXX1111','CCExpiration':'2029-05-01','CardHolderName':'','Address':'1 Example St','Zip':'00000','Note':'','PaymentType':null,'ChargeAmt':25,"
				+"'DateStart':'2026-12-01','DateStop':null,'PayPlanNum':null,'ChargeFrequency':{'WeekDay':{'Frequency':'First','Day':'Monday'}},'Procedures':['D0120','D1110'],'ExcludeProcSync':false,"
				+"'CanChargeWhenNoBal':false,'IsRecurringActive':true,'PatNum':5,'ClinicNum':3,'Answers':{'stop_before_start':'Yes'}}",_kit.GetBody());
			Assert.AreNotEqual(0,creditCard.CreditCardNum);
			_kit.AssertRequests("POST /creditcards");
			CreditCardSaves.Create(MakeCard(),MakeCard(),Array.Empty<string>(),_kit.Yes);
			Assert.AreEqual(CARD,(long)_kit.GetBody()["CopyOfCreditCardNum"]!);
			Assert.IsFalse(_kit.GetBody().ToJsonString().Contains(TOKEN));
		}

		[TestMethod]
		public void AChangedCard_SendsWhatChanged_WithTheETag() {
			_kit.StoreCard(MakeCard());
			CreditCardSaves.Update(MakeCard(x => { x.ChargeAmt=30; x.ChargeFrequency="0|1"; x.PayConnectToken=""; }),MakeCard(),Array.Empty<string>(),_kit.Yes);
			AssertJson("{'ChargeAmt':30,'ChargeFrequency':{'DaysOfMonth':[1]}}",_kit.GetBody());
			_kit.AssertRequests("GET /creditcards/41","PUT /creditcards/41");
			CreditCardSaves.Update(MakeCard(),MakeCard(),Array.Empty<string>(),_kit.Yes);
			_kit.AssertRequests();
			//someone else changed what this window changes too
			ApiException exception=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => CreditCardSaves.Update(MakeCard(x => x.ChargeAmt=40),MakeCard(),Array.Empty<string>(),_kit.Yes));
			StringAssert.Contains(LedgerCalls.GetUserText(exception),"credit card");
			_kit.AssertRequests("GET /creditcards/41");
			//and something that this one leaves alone
			CreditCardSaves.Update(MakeCard(x => x.Zip="00001"),MakeCard(),Array.Empty<string>(),_kit.Yes);
			AssertJson("{'Zip':'00001'}",_kit.GetBody());
		}

		[TestMethod]
		public void Delete_Move_Order_AndTheDefaultProcedures() {
			_kit.StoreCard(MakeCard());
			CreditCardSaves.SetOrder(this,5,new List<B.CreditCard> { MakeCard(x => x.CreditCardNum=42),MakeCard() });
			AssertJson("{'PatNum':5,'CreditCardNums':[42,41]}",_kit.GetBody());
			CreditCardSaves.Move(MakeCard(),6);
			AssertJson("{'PatNum':6}",_kit.GetBody());
			B.CreditCards.SyncDefaultProcs(new List<string> { "D0120" });
			AssertJson("{'ProcCodes':['D0120']}",_kit.GetBody());
			CreditCardSaves.Delete(MakeCard(),xWebResponseNum:8);
			_kit.AssertRequests("POST /creditcards/Order","GET /creditcards/41","POST /creditcards/41/Move","POST /creditcards/DefaultProcedures","GET /creditcards/41",
				"DELETE /creditcards/41?XWebResponseNum=8");
			Assert.IsFalse(_kit.IsStored("creditcards",CARD));
		}

		///<summary>What the direct code did beside a card's save stops instead of writing.</summary>
		[TestMethod]
		public void DirectWriters_Stop() {
			AssertStops("CreditCards.Insert",() => B.CreditCards.Insert(MakeCard()));
			AssertStops("CreditCards.Update",() => B.CreditCards.Update(MakeCard()));
			AssertStops("CreditCards.Delete",() => B.CreditCards.Delete(CARD));
			AssertStops("CreditCards.RemoveRecurringCharges",() => B.CreditCards.RemoveRecurringCharges(12));
			AssertStops("XChargeTransactions.Insert",() => B.XChargeTransactions.Insert(new B.XChargeTransaction()));
			AssertStops("XChargeTransactions.Delete",() => B.XChargeTransactions.Delete(1));
			_kit.AssertRequests();
		}
		#endregion Saved cards

		#region Terminals and X-Charge's report
		[TestMethod]
		public void Terminals_AreRowsOfTheApi() {
			B.PayTerminal payTerminal=new B.PayTerminal { Name="Front desk",ClinicNum=3,TerminalID="T-1" };
			B.PayTerminals.Insert(payTerminal);
			Assert.AreEqual("T-1",(string?)_kit.GetStored("payterminals",payTerminal.PayTerminalNum)["TerminalID"]);
			B.PayTerminal payTerminalOld=OpenPmsDental.SetupListsL.Copy(payTerminal);
			payTerminal.Name="Back office";
			B.PayTerminals.Update(payTerminal,payTerminalOld);
			Assert.AreEqual("Back office",(string?)_kit.GetStored("payterminals",payTerminal.PayTerminalNum)["Name"]);
			B.PayTerminals.Delete(payTerminal.PayTerminalNum);
			Assert.IsFalse(_kit.IsStored("payterminals",payTerminal.PayTerminalNum));
		}

		[TestMethod]
		public void TheReportOfXCharge_IsOneRequest_WithMaskedNumbers() {
			CreditCardSaves.ImportXChargeTransactions(new List<B.XChargeTransaction> {
				new B.XChargeTransaction { TransType="CCPurchase",Amount=50,PatNum=5,Result="AP",ResultCode="000",CreditCardNum="4111111111111111",BatchNum="12",ItemNum="3",
					TransactionDateTime=new DateTime(2026,12,1,9,30,15) },new B.XChargeTransaction { TransType="CCReturn",Amount=-5,Result="AP",BatchNum="12",ItemNum="4",TransactionDateTime=new DateTime(2026,12,1,9,31,0) } });
			JsonArray jsonArray=_kit.GetBody()["Rows"]!.AsArray();
			Assert.AreEqual(2,jsonArray.Count);
			Assert.AreEqual("XXXXXXXXXXXX1111",(string?)jsonArray[0]!["CreditCardNum"]);
			StringAssert.StartsWith((string?)jsonArray[0]!["TransactionDateTime"],"2026-12-01T09:30:15");
			_kit.AssertRequests("POST /xchargetransactions/Import");
		}
		#endregion Terminals and X-Charge's report

		#region The list, and CareCredit
		[TestMethod]
		public void ASettledTransaction_IsRecorded() {
			CardRun cardRun=CardTransactionCalls.Start(MakeStart(),_kit.Yes);
			CardTransactionCalls.TryRecord(cardRun,new CardOutcome(CardOutcome.Unknown),out _);
			_kit.TakeRequests();
			CardTransactionCalls.Settle(new object(),cardRun.CardTransactionNum,CardTransactionCalls.SettleCharged,"R-1001",50,0,_kit.Yes);
			AssertJson("{'Action':'Charged','TransactionID':'R-1001','Amount':50}",_kit.GetBody());
			_kit.AssertRequests("POST /cardtransactions/"+cardRun.CardTransactionNum+"/Settle");
			Assert.AreEqual(1,_kit.GetPayments().Count);
		}

		[TestMethod]
		public void CareCreditsPage_TakesThePaymentAsADraft() {
			_kit.Api.Serve(ApiOperations.OpenCareCreditPage,call => new JsonObject { ["CareCreditWebResponseNum"]=5,["CardTransactionNum"]=6,["PageUrl"]="https://carecredit.example.com/page" });
			PaymentToSave paymentToSave=MakeStart().Payment!;
			paymentToSave.PaymentCur.PayNote="Six months. Card 4111111111111111";
			SystemCareCreditPage systemCareCreditPage=CardTransactionCalls.OpenCareCreditPage(paymentToSave,new SystemCareCreditPageRequest { LandingPage="PR",ServiceType="C",PatNum=5,ClinicNum=3,
				PurchaseAmount=50 },_kit.Yes);
			Assert.AreEqual(5,systemCareCreditPage.CareCreditWebResponseNum);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(50m,(decimal)body["Payment"]!["Splits"]![0]!["SplitAmt"]!);
			Assert.AreEqual("Six months. Card XXXXXXXXXXXX1111",(string?)body["Payment"]!["PayNote"],"Nobody brings its result with a note: staff's would be lost.");
			Assert.IsNull(body["PayNum"]);
			Assert.AreEqual(0,_kit.GetPayments().Count,"Nothing is on the account before the purchase is made.");
		}
		#endregion The list, and CareCredit
	}
}
