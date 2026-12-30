// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.1, 4.3 to 4.6 and 4.25): payments with their splits, refunds, income transfers and deposits through the OpenPMS API against the fake one: the
// request, what the window's rows hold afterwards, the questions, a refusal, someone else's change and an answer lost, which never makes a second payment. No database exists in this suite.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.LedgerApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerPaymentTests {
		private const long PAY=71;
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.ServeDeposits();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static B.Payment MakePayment(Action<B.Payment>? action=null) {
			B.Payment payment=new B.Payment { PatNum=5,PayDate=new DateTime(2026,12,1),PayType=61,PayAmt=120.5,CheckNum="1041",BankBranch="19-7076",PayNote="Front desk",ClinicNum=3 };
			action?.Invoke(payment);
			return payment;
		}

		private static B.PaySplit MakeSplit(double amt,Action<B.PaySplit>? action=null) {
			B.PaySplit paySplit=new B.PaySplit { PatNum=5,SplitAmt=amt,ProvNum=2,ClinicNum=3,ProcNum=41 };
			action?.Invoke(paySplit);
			return paySplit;
		}

		///<summary>The payment stored with two splits, and the window's rows.</summary>
		private PaymentToSave Open(Action<B.Payment>? action=null) {
			B.Payment paymentOld=MakePayment(x => { x.PayNum=PAY; x.DateEntry=new DateTime(2026,12,1); });
			action?.Invoke(paymentOld);
			B.PaySplit[] arrayPaySplits={ MakeSplit(100,x => { x.SplitNum=811; x.PayNum=PAY; }),MakeSplit(20.5,x => { x.SplitNum=812; x.PayNum=PAY; x.ProcNum=0; x.UnearnedType=77; }) };
			_kit.StorePayment(paymentOld,arrayPaySplits);
			return new PaymentToSave(paymentOld.Clone(),paymentOld,arrayPaySplits.Select(x => x.Copy()).ToList(),arrayPaySplits.ToList());
		}

		private static PaymentToSave MakeNew(Action<B.Payment>? action=null) {
			return new PaymentToSave(MakePayment(action),null,new List<B.PaySplit> { MakeSplit(120.5) },new List<B.PaySplit>());
		}

		private static JsonObject Pick(JsonObject body,params string[] arrayMembers) {
			return new JsonObject(arrayMembers.Select(x => new KeyValuePair<string,JsonNode?>(x,body[x]?.DeepClone())));
		}

		#region Edit Payment
		[TestMethod]
		public void Save_ANewPayment_IsOneRequest_AndTheWindowGetsWhatIsStored() {
			PaymentToSave paymentToSave=new PaymentToSave(MakePayment(),null,new List<B.PaySplit> { MakeSplit(100),MakeSplit(20.5,x => { x.ProcNum=0; x.ProvNum=0; x.UnearnedType=77; }) },
				new List<B.PaySplit>()) { AccountNumDeposit=9 };
			paymentToSave.ListAnswered.Add(PaymentSaves.CodeNegativeUnearned);
			PaymentStored paymentStored=PaymentSaves.Save(paymentToSave,_kit.Yes);
			AssertJson("{'PatNum':5,'PayDate':'2026-12-01','PayType':61,'ClinicNum':3,'PayAmt':120.5,'CheckNum':'1041','BankBranch':'19-7076','PayNote':'Front desk','MerchantFee':0,'Splits':["
				+"{'PatNum':5,'SplitAmt':100,'ProvNum':2,'ClinicNum':3,'ProcNum':41,'AdjNum':null,'PayPlanNum':null,'PayPlanChargeNum':null,'PayPlanDebitType':'Unknown','UnearnedType':null},"
				+"{'PatNum':5,'SplitAmt':20.5,'ProvNum':null,'ClinicNum':3,'ProcNum':null,'AdjNum':null,'PayPlanNum':null,'PayPlanChargeNum':null,'PayPlanDebitType':'Unknown','UnearnedType':77}],"
				+"'DepositAccountNum':9,'Answers':{'negative_unearned':'Yes'}}",_kit.GetBody());
			_kit.AssertRequests("POST /payments/Save");
			Assert.AreNotEqual(0,paymentToSave.PaymentCur.PayNum);
			Assert.AreEqual(paymentStored.PaymentCur.PayNum,paymentToSave.PaymentCur.PayNum);
			CollectionAssert.AreEqual(new[] { 100,20.5 },paymentStored.ListPaySplits.Select(x => x.SplitAmt).ToArray());
			Assert.IsTrue(paymentStored.ListPaySplits.All(x => x.SplitNum!=0 && x.PayNum==paymentToSave.PaymentCur.PayNum));
		}

		[TestMethod]
		public void Save_AStoredPayment_SendsEverySplit_AndTheETag() {
			PaymentToSave paymentToSave=Open();
			paymentToSave.PaymentCur.PayAmt=110;
			paymentToSave.ListPaySplits[0].SplitAmt=80;
			paymentToSave.ListPaySplits.RemoveAt(1);
			paymentToSave.ListPaySplits.Add(MakeSplit(30,x => x.ProcNum=42));
			paymentToSave.FuncIsEditAnyway=x => x.ProcNum==42;
			PaymentStored paymentStored=PaymentSaves.Save(paymentToSave,_kit.Yes);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(PAY,(long)body["PayNum"]!);
			Assert.IsFalse(body.ContainsKey("DepositAccountNum"),"Left out, the account stays.");
			Assert.IsFalse(body.ContainsKey("MerchantFee"));
			Assert.AreEqual("[811,null]",new JsonArray(body["Splits"]!.AsArray().Select(x => x!["SplitNum"]?.DeepClone()).ToArray()).ToJsonString());
			Assert.IsNull(body["Splits"]![0]!["IsEditAnyway"]);
			Assert.IsTrue((bool)body["Splits"]![1]!["IsEditAnyway"]!);
			_kit.AssertRequests("GET /payments/71/Whole","POST /payments/Save");
			CollectionAssert.AreEqual(new[] { 80d,30d },paymentStored.ListPaySplits.Select(x => x.SplitAmt).ToArray());
			Assert.AreEqual(110,paymentToSave.PaymentCur.PayAmt);
		}

		[TestMethod]
		public void Save_OfWhatSomeoneElseChanged_IsRefused_AndNothingIsSent() {
			foreach(Action<JsonObject> action in new Action<JsonObject>[] { x => x["Payment"]!["PayNote"]="Another note",x => x["Splits"]![0]!["ProvNum"]=4,x => x["Splits"]!.AsArray().RemoveAt(1) }) {
				PaymentToSave paymentToSave=Open();
				paymentToSave.PaymentCur.CheckNum="1042";
				action(_kit.GetWhole("payments",PAY));
				ApiPreconditionFailedException exception=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PaymentSaves.Save(paymentToSave,_kit.Yes));
				StringAssert.Contains(LedgerCalls.GetUserText(exception),"payment");
				_kit.AssertRequests("GET /payments/71/Whole");
			}
			//changed between the read and the save: the API's own 412
			PaymentToSave paymentToSave2=Open();
			_kit.Api.ActionBeforeWrite=() => _kit.GetWhole("payments",PAY)["Payment"]!["PayNote"]="Another note";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PaymentSaves.Save(paymentToSave2,_kit.Yes));
		}

		///<summary>A row of an earlier version can have a clinic below 0, which the API answers as none: that is no change by somebody else, and it is never sent.</summary>
		[TestMethod]
		public void Save_OfAnOldPayment_WithAClinicBelowZero_IsNoConflict() {
			PaymentToSave paymentToSave=Open(x => x.ClinicNum=0);//as the API answers it
			paymentToSave.PaymentCur.ClinicNum=paymentToSave.PaymentOld!.ClinicNum=-1;
			paymentToSave.ListPaySplits[0].ClinicNum=paymentToSave.ListPaySplitsOld[0].ClinicNum=-1;
			_kit.GetWhole("payments",PAY)["Splits"]![0]!["ClinicNum"]=null;
			paymentToSave.PaymentCur.PayNote="Called";
			PaymentSaves.Save(paymentToSave,_kit.Yes);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(0,(long)body["ClinicNum"]!);
			Assert.IsNull(body["Splits"]![0]!["ClinicNum"]);
			Assert.AreEqual(3,(long)body["Splits"]![1]!["ClinicNum"]!);
			_kit.AssertRequests("GET /payments/71/Whole","POST /payments/Save");
			//one row by itself: only a clinic that somebody has chosen is a change
			B.Adjustment adjustment=new B.Adjustment { ClinicNum=-1 };
			Assert.AreEqual(0,LedgerCalls.GetChanged(new B.Adjustment(),adjustment).Count);
			Assert.AreEqual("ClinicNum",LedgerCalls.GetChanged(new B.Adjustment { ClinicNum=3 },adjustment).Single().Column.Name);
		}

		///<summary>No whole card number reaches the API (number 77; owner, 2026-12-12). A processor's number that looks like one arrives when it stood in the stored note behind its label, when a card run
		///has just written it, and when it is the payment's own.</summary>
		[TestMethod]
		public void Save_SendsNoCardNumberThatWasTyped_AndKeepsTheProcessorsNumber() {
			const string TYPED="\r\nCard 5555 5555 5555 4444 0530 123, Ref Number: 6011111111111117";
			const string MASKED="\r\nCard XXXX XXXX XXXX 4444 0530 ***, Ref Number: XXXXXXXXXXXX1117";
			PaymentSaves.Save(MakeNew(x => x.PayNote="Ref Number: 4111111111111111"+TYPED),_kit.Yes);
			Assert.AreEqual("Ref Number: XXXXXXXXXXXX1111"+MASKED,(string?)_kit.GetBody()["PayNote"],"Typed.");
			PaymentSaves.Save(MakeNew(x => { x.PayNote="Ref Number: 4111111111111111"+TYPED; x.ProcessorNote="Ref Number: 4111111111111111\n"; }),_kit.Yes);
			Assert.AreEqual("Ref Number: 4111111111111111"+MASKED,(string?)_kit.GetBody()["PayNote"],"A card run's.");
			PaymentSaves.Save(MakeNew(x => { x.PayNote="Paid 4111111111111111"+TYPED; x.ExternalId="4111111111111111"; }),_kit.Yes);
			Assert.AreEqual("Paid 4111111111111111"+MASKED,(string?)_kit.GetBody()["PayNote"],"The payment's own.");
			PaymentToSave paymentToSave=Open(x => x.PayNote="Ref Number: 4111111111111111");
			paymentToSave.PaymentCur.PayNote+=TYPED;
			PaymentSaves.Save(paymentToSave,_kit.Yes);
			Assert.AreEqual("Ref Number: 4111111111111111"+MASKED,(string?)_kit.GetBody()["PayNote"],"The stored note's.");
		}

		///<summary>An old payment by X-Charge, PayConnect or Global Payments V1's terminal has the processor's number in its note only. Staff edit the note: the request has the number still, though it looks
		///like a card's, and a void finds it there; the card they typed is masked.</summary>
		[TestMethod]
		public void Save_OfAnEditedNote_KeepsEveryCompanysNumber_AndAVoidFindsIt() {
			foreach((string company,string note,string number) in CardNumberTests.CardNumberCases.GetCompanyNotes()) {
				PaymentToSave paymentToSave=Open(x => x.PayNote=note.TrimEnd());
				paymentToSave.PaymentCur.PayNote+="\r\nCard 6011 1111 1111 1117";
				PaymentSaves.Save(paymentToSave,_kit.Yes);
				string sent=(string?)_kit.GetBody()["PayNote"]??"";
				Assert.AreEqual(note.TrimEnd()+"\r\nCard XXXX XXXX XXXX 1117",sent,company);
				Assert.AreEqual(number,CardNumberTests.CardNumberCases.GetNumberToVoid(sent),company);
			}
		}

		///<summary>What only some payments send: an income transfer without a type and an account, no account, a recurring charge, one from the collection agency, a plan's overpayment, one from online.
		///</summary>
		[TestMethod]
		public void Save_SendsWhatTheWindowKnowsBesides() {
			JsonObject Send(Action<PaymentToSave> action,Action<B.Payment>? actionPayment=null) {
				PaymentToSave paymentToSave=MakeNew(actionPayment);
				action(paymentToSave);
				PaymentSaves.Save(paymentToSave,_kit.Yes);
				return _kit.GetBody();
			}
			JsonObject body=Send(x => { },x => { x.PayType=0; x.PayAmt=0; });
			Assert.IsTrue(body.ContainsKey("PayType"));
			Assert.IsNull(body["PayType"]);
			Assert.IsFalse(body.ContainsKey("DepositAccountNum"));
			body=Send(x => x.AccountNumDeposit=0);
			Assert.IsTrue(body.ContainsKey("DepositAccountNum"));
			Assert.IsNull(body["DepositAccountNum"]);
			body=Send(x => x.CreditCardNum=15,x => { x.IsRecurringCC=true; x.RecurringChargeDate=new DateTime(2026,11,15); });
			AssertJson("{'IsRecurringCharge':true,'RecurringChargeDate':'2026-11-15','CreditCardNum':15}",Pick(body,"IsRecurringCharge","RecurringChargeDate","CreditCardNum"));
			//Marked on a stored payment, which must be joined to the card too, and marked again for another card.
			PaymentToSave paymentToSaveMarked=Open(x => { });
			paymentToSaveMarked.PaymentCur.IsRecurringCC=true;
			paymentToSaveMarked.PaymentCur.RecurringChargeDate=new DateTime(2026,11,15);
			paymentToSaveMarked.CreditCardNum=15;
			PaymentSaves.Save(paymentToSaveMarked,_kit.Yes);
			AssertJson("{'IsRecurringCharge':true,'RecurringChargeDate':'2026-11-15','CreditCardNum':15}",Pick(_kit.GetBody(),"IsRecurringCharge","RecurringChargeDate","CreditCardNum"));
			paymentToSaveMarked=Open(x => { x.IsRecurringCC=true; x.RecurringChargeDate=new DateTime(2026,11,15); });
			paymentToSaveMarked.CreditCardNum=16;
			PaymentSaves.Save(paymentToSaveMarked,_kit.Yes);
			AssertJson("{'IsRecurringCharge':true,'RecurringChargeDate':null,'CreditCardNum':16}",Pick(_kit.GetBody(),"IsRecurringCharge","RecurringChargeDate","CreditCardNum"));
			//The mark taken off: no card.
			paymentToSaveMarked=Open(x => { x.IsRecurringCC=true; x.RecurringChargeDate=new DateTime(2026,11,15); });
			paymentToSaveMarked.PaymentCur.IsRecurringCC=false;
			PaymentSaves.Save(paymentToSaveMarked,_kit.Yes);
			AssertJson("{'IsRecurringCharge':false,'CreditCardNum':null}",Pick(_kit.GetBody(),"IsRecurringCharge","CreditCardNum"));
			//Another month alone, without the card.
			PaymentToSave paymentToSaveMonth=Open(x => { x.IsRecurringCC=true; x.RecurringChargeDate=new DateTime(2026,11,15); });
			paymentToSaveMonth.PaymentCur.RecurringChargeDate=new DateTime(2026,12,15);
			PaymentSaves.Save(paymentToSaveMonth,_kit.Yes);
			AssertJson("{'IsRecurringCharge':null,'RecurringChargeDate':'2026-12-15'}",Pick(_kit.GetBody(),"IsRecurringCharge","RecurringChargeDate"));
			paymentToSaveMonth=Open(x => { x.IsRecurringCC=true; x.RecurringChargeDate=new DateTime(2026,11,15); });
			paymentToSaveMonth.PaymentCur.CheckNum="1042";
			PaymentSaves.Save(paymentToSaveMonth,_kit.Yes);
			Assert.IsFalse(_kit.GetBody().ContainsKey("RecurringChargeDate"),"The same month.");
			body=Send(x => { x.IsFromCollections=true; x.IsOverpaymentOnPrincipal=false; x.IsProcessed=true; x.CardTransactionNum=33; });
			AssertJson("{'IsFromCollections':true,'PlanOverpayment':'Prepayment','IsProcessed':true,'CardTransactionNum':33}",
				Pick(body,"IsFromCollections","PlanOverpayment","IsProcessed","CardTransactionNum"));
			Assert.AreEqual("Principal",(string?)Send(x => x.IsOverpaymentOnPrincipal=true)["PlanOverpayment"]);
		}

		///<summary>The answer to a plan's overpayment has a member of its own.</summary>
		[TestMethod]
		public void Save_AQuestionTheWindowDidNotAsk_IsAsked_AndTheAnswerIsSent() {
			_kit.Api.RefusalNext=ProceduresApiKit.Question(PaymentSaves.CodePlanOverpaid,"Overpaid.");
			PaymentSaves.Save(MakeNew(),x => {
				_kit.ListAsked.Add(x.Code);
				return "Principal";
			});
			CollectionAssert.AreEqual(new[] { "plan_overpaid" },_kit.ListAsked);
			Assert.AreEqual("Principal",(string?)_kit.GetBody()["PlanOverpayment"]);
			Assert.IsNull(_kit.GetBody()["Answers"]);
			Assert.AreEqual(1,_kit.GetPayments().Count);
			//Cancel saves nothing
			_kit.Api.RefusalNext=ProceduresApiKit.Question("overpaid_procedure","Overpaid.");
			PaymentToSave paymentToSave=MakeNew();
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => PaymentSaves.Save(paymentToSave,_kit.Cancel));
			Assert.AreEqual(1,_kit.GetPayments().Count);
			Assert.AreEqual(0,paymentToSave.PaymentCur.PayNum);
		}

		///<summary>The question names the procedure as staff know it, not by its number. One without a reference stays as it is.</summary>
		[TestMethod]
		public void Save_AQuestionAboutAProcedure_NamesIt() {
			_kit.Api.RefusalNext=ProceduresApiKit.Question("overpaid_procedure","Remaining amount is negative on procedure 48213. Continue?",
				("references",new JsonArray(new JsonObject { ["kind"]="Procedure",["num"]=48213,["text"]="procedure 48213",["name"]="Sampleton, Fay, 12/01/2026, D0120" })));
			List<string> listTexts=new List<string>();
			string? Ask(ApiQuestion apiQuestion) {
				listTexts.Add(B.ClaimsAreaRouted.GetQuestionText(apiQuestion));
				Assert.IsFalse(apiQuestion.Text.Contains("Sampleton"),"What a log can have is without a name.");
				return null;
			}
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => PaymentSaves.Save(MakeNew(),Ask));
			_kit.Api.RefusalNext=ProceduresApiKit.Question("overpaid_procedure","Overpaid.");
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => PaymentSaves.Save(MakeNew(),Ask));
			Assert.AreEqual("Remaining amount is negative on Sampleton, Fay, 12/01/2026, D0120. Continue?|Overpaid.",string.Join("|",listTexts));
		}

		///<summary>The patient's payment, with the texts of MoneySaves: a server that isn't there says not to enter it again, and another save that is not finished says that nothing was saved.</summary>
		[TestMethod]
		public void Save_WhileTheServerFinishes_SaysWhatToDo() {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"unavailable","Not now");
			PaymentToSave paymentToSave=MakeNew();
			string text=LedgerCalls.GetUserText(Assert.Throws<ApiException>(() => PaymentSaves.Save(paymentToSave,_kit.Yes)));
			StringAssert.Contains(text,"Don't enter it again.");
			StringAssert.Contains(text,"Press the same button once more: nothing is saved twice.");
			Assert.IsTrue(LedgerCalls.IsUnfinished(paymentToSave.PaymentCur));
			PaymentSaves.Save(paymentToSave,_kit.Yes);
			Assert.AreEqual(1,_kit.GetPayments().Count);
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"save_unfinished","A save of the family's account is not finished");
			paymentToSave=MakeNew();
			text=LedgerCalls.GetUserText(Assert.Throws<ApiException>(() => PaymentSaves.Save(paymentToSave,_kit.Yes)));
			StringAssert.StartsWith(text,"An earlier save is not finished yet, so nothing was saved now.");
			Assert.IsFalse(LedgerCalls.IsUnfinished(paymentToSave.PaymentCur));
		}

		///<summary>Save pressed again after an answer that never came makes no second payment: the same request is the same save, and a changed one is refused as often as it is pressed.</summary>
		[TestMethod]
		public void Save_AfterALostAnswer_NeverMakesASecondPayment() {
			_kit.Api.CountAnswersToLose=10;//the transport tries some times itself
			PaymentToSave paymentToSave=MakeNew();
			ApiException apiException=Assert.Throws<ApiException>(() => PaymentSaves.Save(paymentToSave,_kit.Yes));
			StringAssert.Contains(LedgerCalls.GetUserText(apiException),"nothing is saved twice");
			_kit.Api.CountAnswersToLose=0;
			paymentToSave.PaymentCur.PayNote="Changed since";
			for(int i=0;i<3;i++) {
				StringAssert.Contains(Assert.Throws<ApiException>(() => PaymentSaves.Save(paymentToSave,_kit.Yes)).Message,"This was saved before");
				Assert.IsFalse(LedgerCalls.IsUnfinished(paymentToSave.PaymentCur),"Staff have read that it is there, and to close the window: closing it asks nothing.");
				Assert.IsTrue(LedgerCalls.IsMaybeThere(paymentToSave.PaymentCur));
			}
			Assert.AreEqual(1,_kit.GetPayments().Count);
			paymentToSave.PaymentCur.PayNote="Front desk";
			PaymentSaves.Save(paymentToSave,_kit.Yes);
			Assert.AreEqual(1,_kit.GetPayments().Count);
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
			Assert.IsFalse(LedgerCalls.IsUnfinished(paymentToSave.PaymentCur));
		}

		[TestMethod]
		public void Save_Refused_ShowsTheWords_AndTheWindowsRowStays() {
			PaymentToSave paymentToSave=Open();
			paymentToSave.PaymentCur.PayAmt=130;
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"accounting_locked","Not allowed to change amount that is more than 48 hours old.");
			ApiException apiException=Assert.Throws<ApiException>(() => PaymentSaves.Save(paymentToSave,_kit.Yes));
			Assert.AreEqual("Not allowed to change amount that is more than 48 hours old.",LedgerCalls.GetUserText(apiException));
			Assert.AreEqual(130,paymentToSave.PaymentCur.PayAmt);
			Assert.AreEqual(120.5,(double)_kit.GetWhole("payments",PAY)["Payment"]!["PayAmt"]!);
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("48 hours")));
			Assert.IsFalse(LedgerCalls.IsUnfinished(paymentToSave.PaymentCur));
		}

		///<summary>The money of a card has moved: the payment is stored, and staff are told that its accounting transaction is missing.</summary>
		[TestMethod]
		public void Save_WithoutItsAccountingTransaction_SaysSo() {
			_kit.ServePayments(x => x["AccountingTransactionSkipped"]=true);
			Assert.IsTrue(PaymentSaves.Save(Open(),_kit.Yes).IsAccountingSkipped);
		}

		[TestMethod]
		public void Delete_IsOneRequest_WithTheETag() {
			PaymentToSave paymentToSave=Open();
			PaymentSaves.Delete(paymentToSave.PaymentCur,paymentToSave.PaymentOld!,paymentToSave.ListPaySplitsOld,_kit.Yes);
			_kit.AssertRequests("GET /payments/71/Whole","DELETE /payments/71");
			Assert.AreEqual(0,_kit.GetPayments().Count);
		}

		///<summary>An approved card charge that was not voided is kept only when staff say so.</summary>
		[TestMethod]
		public void Delete_ACardPayment_AsksFirst() {
			PaymentToSave paymentToSave=Open();
			_kit.Api.RefusalNext=ProceduresApiKit.Question(PaymentSaves.CodeCardTransaction,"The card was charged.");
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => PaymentSaves.Delete(paymentToSave.PaymentCur,paymentToSave.PaymentOld!,paymentToSave.ListPaySplitsOld,_kit.Cancel));
			Assert.AreEqual(1,_kit.GetPayments().Count);
			_kit.TakeRequests();
			_kit.Api.RefusalNext=ProceduresApiKit.Question(PaymentSaves.CodeCardTransaction,"The card was charged.");
			PaymentSaves.Delete(paymentToSave.PaymentCur,paymentToSave.PaymentOld!,paymentToSave.ListPaySplitsOld,_kit.Yes);
			_kit.AssertRequests("GET /payments/71/Whole","DELETE /payments/71","GET /payments/71/Whole","DELETE /payments/71?ConfirmedCardKept=true");
			Assert.AreEqual(0,_kit.GetPayments().Count);
		}
		#endregion Edit Payment

		#region Refund and income transfer
		[TestMethod]
		public void Refund_SavesTheAdjustmentsWithIt() {
			Open();
			B.Payment paymentRefund=MakePayment(x => { x.PayAmt=-100; x.PayDate=DateTime.Today; x.CheckNum=""; x.BankBranch=""; });
			PaymentToSave paymentToSave=new PaymentToSave(paymentRefund,null,new List<B.PaySplit> { MakeSplit(-100) },new List<B.PaySplit>()) { AccountNumDeposit=9 };
			paymentToSave.ListAnswered.Add(AdjustmentSaves.CodeOverpaidProcedures);
			List<B.Adjustment> listAdjustments=new List<B.Adjustment> { new B.Adjustment { AdjDate=DateTime.Today,AdjAmt=-100,PatNum=5,AdjType=31,ProvNum=2,ProcNum=41,
				ProcDate=new DateTime(2026,11,30) } };
			PaymentStored paymentStored=PaymentSaves.Refund(PAY,paymentToSave,listAdjustments,_kit.Yes);
			JsonObject body=_kit.GetBodies().Single();
			Assert.AreEqual(100m,(decimal)body["PayAmt"]!);
			Assert.AreEqual(-100m,(decimal)body["Splits"]![0]!["SplitAmt"]!);
			Assert.AreEqual(-100m,(decimal)body["Adjustments"]![0]!["AdjAmt"]!);
			AssertJson("{'overpaid_procedures':'Yes'}",body["Answers"]);
			_kit.AssertRequests("GET /payments/71/Whole","POST /payments/71/Refund","GET /payments/"+paymentRefund.PayNum+"/Whole");
			Assert.AreEqual(-100,paymentStored.PaymentCur.PayAmt);
			Assert.AreEqual(1,paymentStored.ListPaySplits.Count);
		}

		///<summary>Another day, a check's number and bank and a surcharge go with the refund, in the one save.</summary>
		[TestMethod]
		public void Refund_HasEverythingThatStaffTyped() {
			Open();
			B.Payment paymentRefund=MakePayment(x => { x.PayAmt=-100; x.PayDate=new DateTime(2026,12,3); x.CheckNum="1042"; x.BankBranch="19-7076"; x.MerchantFee=1.5; });
			PaymentSaves.Refund(PAY,new PaymentToSave(paymentRefund,null,new List<B.PaySplit> { MakeSplit(-100) },new List<B.PaySplit>()),new List<B.Adjustment>(),_kit.Yes);
			AssertJson("{'PayDate':'2026-12-03','CheckNum':'1042','BankBranch':'19-7076','MerchantFee':1.5}",Pick(_kit.GetBodies().Single(),"PayDate","CheckNum","BankBranch","MerchantFee"));
		}

		///<summary>After a claim was received: the API moves what the claim leaves over. Without the right to make a payment nothing happens and nothing is said; anything else is a refusal.</summary>
		[TestMethod]
		public void TransferForClaim_IsTheApis_AndA403IsNothingToDo() {
			_kit.Api.Serve(ApiOperations.CreateIncomeTransfer,call => new JsonObject { ["Payment"]=null,["Splits"]=new JsonArray(),["Warnings"]=new JsonArray(),["Errors"]=new JsonArray("Plan 12"),["Basis"]="" });
			PaymentSaves.TransferForClaim(new object(),5,8,3);
			AssertJson("{'PatNum':5,'ClinicNum':3,'Logic':'ClaimReceived','ClaimNum':8}",_kit.GetBody());
			_kit.AssertRequests("POST /payments/IncomeTransfer");
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(403,"forbidden","Not allowed.");
			PaymentSaves.TransferForClaim(new object(),5,8,3);
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(422,"claim_not_received","The claim is not received.");
			Assert.Throws<ApiException>(() => PaymentSaves.TransferForClaim(new object(),5,8,3));
		}

		[TestMethod]
		public void Transfer_IsOneSave_AndReturnsWhatCouldNotBeMoved() {
			_kit.Api.Serve(ApiOperations.CreateIncomeTransfer,call => new JsonObject { ["Payment"]=null,["Splits"]=new JsonArray(),["Warnings"]=new JsonArray("Not moved."),["Errors"]=new JsonArray(),
				["Basis"]="" });
			CollectionAssert.AreEqual(new List<string> { "Not moved." },PaymentSaves.Transfer(new object(),5,new DateTime(2026,12,1),true,3));
			AssertJson("{'PatNum':5,'DateAsOf':'2026-12-01','ClinicNum':3,'Logic':'Rigorous'}",_kit.GetBody());
			PaymentSaves.Transfer(new object(),5,new DateTime(2026,12,1),false,3);
			Assert.AreEqual("Fifo",(string?)_kit.GetBody()["Logic"]);
			_kit.AssertRequests("POST /payments/IncomeTransfer","POST /payments/IncomeTransfer");
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"transfer_refused","Payment plan 12 does not add up.");
			Assert.AreEqual("Payment plan 12 does not add up.",
				LedgerCalls.GetUserText(Assert.Throws<ApiException>(() => PaymentSaves.Transfer(new object(),5,new DateTime(2026,12,1),true,3))));
		}
		#endregion Refund and income transfer

		#region Deposits
		private static B.Deposit MakeDeposit(Action<B.Deposit>? action=null) {
			B.Deposit deposit=new B.Deposit { DateDeposit=new DateTime(2026,12,2),BankAccountInfo="Example Bank 555",Memo="Tuesday",Batch="B7",DepositAccountNum=88 };
			action?.Invoke(deposit);
			return deposit;
		}

		private static DepositToSave MakeDepositToSave(B.Deposit deposit,B.Deposit? depositOld) {
			return new DepositToSave(deposit,depositOld) { ListPayments=new List<B.Payment> { MakePayment(x => x.PayNum=PAY) },
				ListClaimPayments=new List<B.ClaimPayment> { new B.ClaimPayment { ClaimPaymentNum=51,CheckAmt=200 } },AccountNum=9 };
		}

		///<summary>A card number that somebody typed doesn't reach the API; the practice's and a clinic's own bank numbers do, though they look like a card's, and so do a check's number and a bank's branch,
		///which are fields of their own.</summary>
		[TestMethod]
		public void Deposit_KeepsThePracticesBankNumber_AndMasksACard() {
			const string PRACTICE="4111111111111111";
			const string CLINIC="5555555555554444";
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic> { new B.Clinic { ClinicNum=3,Abbr="North",BankNumber="Acct "+CLINIC } }));
			B.Prefs.UpdateValueForKey(new B.Pref { PrefName="PracticeBankNumber",ValueString=PRACTICE });
			try {
				JsonObject send(string bankAccountInfo) {
					DepositSaves.Save(MakeDepositToSave(MakeDeposit(x => { x.BankAccountInfo=bankAccountInfo; x.Batch="Card "+PRACTICE; x.Memo="Card "+PRACTICE; }),null),_kit.Yes);
					return _kit.GetBody();
				}
				JsonObject body=send(PRACTICE);
				Assert.AreEqual(PRACTICE,(string?)body["BankAccountInfo"]);
				Assert.AreEqual("Card XXXXXXXXXXXX1111",(string?)body["Batch"]);
				Assert.AreEqual("Card XXXXXXXXXXXX1111",(string?)body["Memo"]);
				Assert.AreEqual("Acct "+CLINIC,(string?)send("Acct "+CLINIC)["BankAccountInfo"]);
				Assert.AreEqual(PRACTICE+", XXXXXXXXXXX0005",(string?)send(PRACTICE+", 378282246310005")["BankAccountInfo"]);
				PaymentSaves.Save(MakeNew(x => { x.CheckNum=PRACTICE; x.BankBranch=CLINIC; }),_kit.Yes);
				Assert.AreEqual(PRACTICE,(string?)_kit.GetBody()["CheckNum"]);
				Assert.AreEqual(CLINIC,(string?)_kit.GetBody()["BankBranch"]);
			}
			finally {
				B.Prefs.UpdateValueForKey(new B.Pref { PrefName="PracticeBankNumber",ValueString="0" });
				B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic>()));
			}
		}

		///<summary>The practice changed its bank: an older slip that is saved again keeps the account it was made for. A card number beside it, or in its place, is masked.</summary>
		[TestMethod]
		public void Deposit_KeepsTheStoredBankNumber_ThatTheSetupNoLongerHas() {
			const string FORMER="4111111111111111";
			_kit.StoreDeposit(MakeDeposit(x => { x.DepositNum=21; x.BankAccountInfo=FORMER; }));
			string send(string bankAccountInfo) {
				B.Deposit depositOld=MakeDeposit(x => { x.DepositNum=21; x.BankAccountInfo=FORMER; });
				_kit.StoreDeposit(depositOld);
				B.Deposit deposit=depositOld.Copy();
				deposit.Memo="Wednesday";
				deposit.BankAccountInfo=bankAccountInfo;
				DepositSaves.Save(new DepositToSave(deposit,depositOld),_kit.Yes);
				return (string)_kit.GetBody()["BankAccountInfo"]!;
			}
			Assert.AreEqual(FORMER,send(FORMER));
			Assert.AreEqual(FORMER+", XXXXXXXXXXX0005",send(FORMER+", 378282246310005"));
			Assert.AreEqual("XXXXXXXXXXXX4444",send("5555555555554444"));
		}

		///<summary>The lists in memory came from the OpenPMS API, without the practice's and the clinics' bank numbers: none is asked for. An old slip keeps its texts, whatever else of it is changed; a new one
		///keeps what the window filled it with; and a card number that somebody types is masked all the same.</summary>
		[TestMethod]
		public void Deposit_WhoseBankNumberTheProgramDoesNotHave_IsNeitherStoppedNorMasked() {
			const string BANK="4111111111111111";//passes as a card's
			using BankNumbersLeftOut bankNumbersLeftOut=new BankNumbersLeftOut();
			JsonObject send(Action<B.Deposit> actionChange,string bankAccountInfo=BANK) {
				B.Deposit depositOld=MakeDeposit(x => { x.DepositNum=21; x.BankAccountInfo=bankAccountInfo; x.Memo="From "+BANK; x.Batch=BANK; });
				_kit.StoreDeposit(depositOld);
				B.Deposit deposit=depositOld.Copy();
				actionChange(deposit);
				DepositSaves.Save(new DepositToSave(deposit,depositOld),_kit.Yes);
				return _kit.GetBody();
			}
			string getTexts(JsonObject body) {
				return body["BankAccountInfo"]+"|"+body["Memo"]+"|"+body["Batch"];
			}
			Assert.AreEqual(BANK+"|Wednesday|"+BANK,getTexts(send(x => x.Memo="Wednesday")));
			Assert.AreEqual(BANK+"|From "+BANK+"|"+BANK,getTexts(send(x => x.DateDeposit=x.DateDeposit.AddDays(1))));
			Assert.AreEqual(BANK+"|From "+BANK+"|B8",getTexts(send(x => x.Batch="B8")));
			Assert.AreEqual("Example Bank\n"+BANK,(string?)send(x => { x.BankAccountInfo="Example Bank\r\n"+BANK; x.Memo="Wednesday"; },"Example Bank\n"+BANK)["BankAccountInfo"],"The box gives back other line ends.");
			Assert.AreEqual(BANK+", XXXXXXXXXXX0005|Card XXXXXXXXXXXX4444|"+BANK,getTexts(send(x => { x.BankAccountInfo+=", 378282246310005"; x.Memo="Card 5555555555554444"; })));
			string sendNew(string bankAccountInfo,string bankAccountInfoGiven) {
				DepositToSave depositToSave=MakeDepositToSave(MakeDeposit(x => x.BankAccountInfo=bankAccountInfo),null);
				depositToSave.BankAccountInfoGiven=bankAccountInfoGiven;
				DepositSaves.Save(depositToSave,_kit.Yes);
				return (string)_kit.GetBody()["BankAccountInfo"]!;
			}
			Assert.AreEqual(BANK,sendNew(BANK,BANK));
			Assert.AreEqual(BANK+", XXXXXXXXXXX0005",sendNew(BANK+", 378282246310005",BANK));
			Assert.AreEqual("XXXXXXXXXXXX1111",sendNew(BANK,""),"Typed by hand, and nobody here knows that it is the practice's.");
		}

		///<summary>Print makes a draft; Save finishes it under the same number; QuickBooks comes after.</summary>
		[TestMethod]
		public void Deposit_ADraft_IsFinishedByTheSave() {
			B.Deposit deposit=MakeDeposit();
			DepositToSave depositToSave=MakeDepositToSave(deposit,null);
			depositToSave.IsDraft=true;
			depositToSave.ListAnswered.Add(DepositSaves.CodeSlipFull);
			DepositSaves.Save(depositToSave,_kit.Yes);
			AssertJson("{'DateDeposit':'2026-12-02','BankAccountInfo':'Example Bank 555','Memo':'Tuesday','Batch':'B7','DepositAccountNum':88,'Payments':[{'PayNum':71,'PayAmt':120.5}],"
				+"'ClaimPayments':[{'ClaimPaymentNum':51,'CheckAmt':200}],'AccountNum':9,'IsDraft':true,'Answers':{'slip_full':'Yes'}}",_kit.GetBody());
			long depositNum=deposit.DepositNum;
			Assert.AreEqual(320.5,deposit.Amount);
			B.Deposit depositOld=deposit.Copy();
			DepositToSave depositToSave2=MakeDepositToSave(deposit,depositOld);
			depositToSave2.ListClaimPayments!.Clear();
			DepositSaves.Save(depositToSave2,_kit.Yes);
			Assert.AreEqual(depositNum,deposit.DepositNum);
			Assert.AreEqual(120.5,deposit.Amount);
			Assert.IsFalse((bool)_kit.GetWhole("deposits",depositNum)["IsDraft"]!);
			depositOld=deposit.Copy();
			DepositSaves.Save(new DepositToSave(deposit,depositOld) { SentToQuickBooks=DepositSaves.QuickBooksOnline },null);
			Assert.IsTrue(deposit.IsSentToQuickBooksOnline);
			Assert.IsFalse(_kit.GetBody().ContainsKey("Payments"),"The payments of a finished deposit are never sent.");
			string path="GET /deposits/"+depositNum+"/Whole";
			_kit.AssertRequests("POST /deposits/Save",path,"POST /deposits/Save",path,"POST /deposits/Save");
		}

		[TestMethod]
		public void Deposit_ChangedElsewhere_IsRefused_AndDeleteIsOneRequest() {
			B.Deposit depositOld=MakeDeposit(x => x.DepositNum=21);
			_kit.StoreDeposit(depositOld);
			B.Deposit deposit=depositOld.Copy();
			deposit.Memo="Wednesday";
			_kit.GetWhole("deposits",21)["Deposit"]!["Batch"]="B8";
			StringAssert.Contains(LedgerCalls.GetUserText(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => DepositSaves.Save(new DepositToSave(deposit,depositOld),_kit.Yes))),"deposit");
			_kit.AssertRequests("GET /deposits/21/Whole");
			_kit.StoreDeposit(depositOld);
			B.Deposits.Delete(depositOld);
			_kit.AssertRequests("GET /deposits/21/Whole","DELETE /deposits/21");
			Assert.IsFalse(_kit.IsDepositStored(21));
			B.Deposits.Delete(new B.Deposit());//never stored
			_kit.AssertRequests();
		}

		///<summary>An insurance payment and its automatic deposit are one request.</summary>
		[TestMethod]
		public void InsurancePayment_TakesItsAutomaticDepositWithIt() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger || x==ApiArea.Claims;
			ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
			_kit.Api.Serve(ApiOperations.CreateClaimPayment,call => new JsonObject { ["ClaimPaymentNum"]=52,["DepositNum"]=22,["IsPartial"]=true });
			B.ClaimPayment claimPayment=new B.ClaimPayment { CheckDate=new DateTime(2026,12,2),CheckAmt=200,CarrierName="Example Dental",PayType=62 };
			Assert.IsTrue(B.ClaimPaymentsRouted.IsAutoDepositServed());
			B.ClaimPaymentsRouted.Insert(claimPayment,DepositSaves.ToAutomatic(MakeDeposit()));
			AssertJson("{'Batch':'B7','DateDeposit':'2026-12-02','DepositAccountNum':88}",_kit.GetBody()["AutoDeposit"]);
			Assert.IsFalse(_kit.GetBody().ContainsKey("DepositNum"));
			Assert.AreEqual(1,_kit.GetKeys().Count);
			_kit.AssertRequests("POST /claimpayments");
			Assert.AreEqual(52,claimPayment.ClaimPaymentNum);
			Assert.AreEqual(22,claimPayment.DepositNum);
		}
		#endregion Deposits

		#region No direct write
		[TestMethod]
		public void Writers_ThatWouldWriteBesideTheApi_Stop() {
			B.Payment payment=MakePayment(x => x.PayNum=PAY);
			List<B.PaySplit> listPaySplits=new List<B.PaySplit> { MakeSplit(5) };
			AssertStops("Payments.Insert",() => B.Payments.Insert(payment));
			AssertStops("Payments.Insert",() => B.Payments.Insert(payment,true));
			AssertStops("Payments.Insert",() => B.Payments.Insert(payment,listPaySplits));
			AssertStops("Payments.InsertMany",() => B.Payments.InsertMany(new List<B.Payment> { payment }));
			AssertStops("Payments.Update",() => B.Payments.Update(payment,true));
			AssertStops("Payments.Update",() => B.Payments.Update(payment,payment));
			AssertStops("Payments.Delete",() => B.Payments.Delete(payment));
			AssertStops("Payments.AttachToDeposit",() => B.Payments.AttachToDeposit(new List<long> { PAY },21));
			AssertStops("PaySplits.Insert",() => B.PaySplits.Insert(listPaySplits[0]));
			AssertStops("PaySplits.InsertMany",() => B.PaySplits.InsertMany(listPaySplits));
			AssertStops("PaySplits.Update",() => B.PaySplits.Update(listPaySplits[0]));
			AssertStops("PaySplits.Sync",() => B.PaySplits.Sync(listPaySplits,PAY));
			AssertStops("PaySplits.Delete",() => B.PaySplits.Delete(listPaySplits[0]));
			AssertStops("PaySplits.DeleteMany",() => B.PaySplits.DeleteMany(1,2));
			AssertStops("PaySplits.DeleteForPayment",() => B.PaySplits.DeleteForPayment(PAY));
			AssertStops("Deposits.Insert",() => B.Deposits.Insert(MakeDeposit()));
			AssertStops("Deposits.Update",() => B.Deposits.Update(MakeDeposit()));
			AssertStops("Deposits.DeleteIfEmpty",() => B.Deposits.DeleteIfEmpty(21));
			AssertStops("Deposits.DetachFromDeposit",() => B.Deposits.DetachFromDeposit(21,new List<long> { PAY },new List<long>()));
			B.Payments.InsertForWindow(payment);//a new payment is not stored before its window opens
			Assert.AreEqual(PAY,payment.PayNum);
			_kit.AssertRequests();
		}

		[TestMethod]
		public void WithTheAreaOff_TheProgramWritesItself_AndNeverAsksTheApi() {
			ApiRouting.FuncIsRoutedOverride=null;
			foreach(Action action in new Action[] { () => B.Payments.InsertForWindow(MakePayment()),() => B.Payments.Update(MakePayment(),true),() => B.Payments.Delete(PAY),
				() => B.PaySplits.Insert(MakeSplit(5)),() => B.Deposits.Insert(MakeDeposit()),() => B.Deposits.Delete(MakeDeposit(x => x.DepositNum=21)) })
			{
				Exception? exception=null;
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception,"The direct code writes to a database, and this suite has none.");
				Assert.IsNotInstanceOfType<ApiException>(exception);
				Assert.IsFalse(exception.Message.Contains("writes the database"),"The guard is for the area on.");
			}
			_kit.AssertRequests();
		}
		#endregion No direct write
	}
}
