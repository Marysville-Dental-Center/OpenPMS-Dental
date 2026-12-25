// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md): 409 entered_since against the fake API: the question, "the same one" (Close), "both are meant" (Finish) with and without needs_request, no
// answer, and what never asks. No database exists in this suite. Synthetic data only.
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

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EnteredSinceTests {
		private const string SAVE="POST /payments/Save";
		private const string SETTLE="POST /ledgersaves/33/Settle";
		private LedgerApiKit _kit=null!;
		private PaymentToSave _paymentToSave=null!;
		private readonly List<EnteredSince?> _listAsked=new List<EnteredSince?>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_paymentToSave=new PaymentToSave(new B.Payment { PatNum=5,PayDate=new DateTime(2026,12,1),PayType=61,PayAmt=75,PayNote="" },null,
				new List<B.PaySplit> { new B.PaySplit { PatNum=5,SplitAmt=75 } },new List<B.PaySplit>());
			ServeSettle();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static FakeSetupListsApi.Refusal Asked(string resource="/payments/72",long ledgerSaveNum=33) {
			return new FakeSetupListsApi.Refusal(409,"entered_since","Another one was entered since.",x => { x["Resource"]=resource; x["LedgerSaveNum"]=ledgerSaveNum; });
		}

		///<summary>Each refusal is one answer, in their order; after them the save is settled.</summary>
		private void ServeSettle(params FakeSetupListsApi.Refusal[] arrayRefusals) {
			Queue<FakeSetupListsApi.Refusal> queueRefusals=new Queue<FakeSetupListsApi.Refusal>(arrayRefusals);
			_kit.Api.Serve(ApiOperations.SettleLedgerSave,call => queueRefusals.Count>0 ? throw queueRefusals.Dequeue() : new JsonObject { ["LedgerSaveNum"]=33,["Operation"]="savePayment",["UserNum"]=7,
				["State"]=(string?)call.Body["Action"]=="Close" ? "Closed" : "Finished",["DateTimeStarted"]="2026-12-01T09:00:00-08:00",["PatNums"]=new JsonArray(5),["StepsDone"]=new JsonArray(),
				["StepsMissing"]=new JsonArray(),["Resources"]=new JsonArray() });
		}

		private Func<ApiQuestion,string?> Answer(string? answer) {
			return apiQuestion => {
				Assert.AreEqual(LedgerCalls.CodeEnteredSince,apiQuestion.Code);
				Assert.AreSame(_paymentToSave.PaymentCur,apiQuestion.Saved);
				_listAsked.Add(apiQuestion.EnteredSince);
				return answer;
			};
		}

		private string? GetAction() {
			return (string?)_kit.GetBodies().Single(x => x.ContainsKey("Action"))["Action"];
		}

		///<summary>The keys of the two tries of the payment.</summary>
		private void AssertSameKey(bool isSame) {
			List<string> listKeys=_kit.Server.GetRequests().Where(x => x.PathAndQuery.EndsWith("/payments/Save",StringComparison.Ordinal)).Select(x => x.GetHeader("Idempotency-Key")).ToList();
			Assert.AreEqual(2,listKeys.Count);
			Assert.AreEqual(isSame,listKeys[0]==listKeys[1]);
		}

		[TestMethod]
		public void TheSameOne_ClosesTheSave_AndNothingMoreIsSaved() {
			_kit.Api.RefusalNext=Asked();
			ApiSameEnteredException exception=Assert.ThrowsExactly<ApiSameEnteredException>(() => PaymentSaves.Save(_paymentToSave,Answer(LedgerCalls.SettleClose)));
			Assert.AreEqual(EnteredKind.Payment,exception.Entered.Kind);
			Assert.AreEqual(72,exception.Entered.Num);
			Assert.AreEqual(1,_listAsked.Count);
			Assert.AreEqual("Close",GetAction());
			_kit.AssertRequests(SAVE,SETTLE);
			Assert.IsFalse(LedgerCalls.IsUnfinished(_paymentToSave.PaymentCur),"The window closes without a question.");
			Assert.AreEqual(0,_kit.GetPayments().Count);
		}

		[TestMethod]
		public void BothAreMeant_TheSameRequestIsSentAgain() {
			foreach(string code in new[] { "","needs_request" }) {
				ServeSettle(code=="" ? new FakeSetupListsApi.Refusal[0] : new[] { new FakeSetupListsApi.Refusal(409,code,"The request has the note.") });
				_kit.Api.RefusalNext=Asked();
				_paymentToSave.PaymentCur.PayNum=0;
				PaymentStored paymentStored=PaymentSaves.Save(_paymentToSave,Answer(LedgerCalls.SettleFinish));
				Assert.AreNotEqual(0,paymentStored.PaymentCur.PayNum);
				Assert.AreEqual("Finish",GetAction());
				AssertSameKey(true);
				_kit.AssertRequests(SAVE,SETTLE,SAVE);
			}
		}

		///<summary>The first Finish of a save that nobody was asked about is refused with the same question: it was answered here, so it is sent once more. Another one entered meanwhile is asked about.</summary>
		[TestMethod]
		public void AFinishThatIsAskedBack_IsAnsweredOnce_AndAnotherOneIsAskedAbout() {
			ServeSettle(Asked());
			_kit.Api.RefusalNext=Asked();
			PaymentSaves.Save(_paymentToSave,Answer(LedgerCalls.SettleFinish));
			Assert.AreEqual(1,_listAsked.Count);
			_kit.AssertRequests(SAVE,SETTLE,SETTLE,SAVE);
			_paymentToSave.PaymentCur.PayNum=0;
			ServeSettle(Asked("/payments/73"));
			_kit.Api.RefusalNext=Asked();
			_kit.Api.Serve(ApiOperations.SavePayment,call => throw Asked("/payments/73"),call => "");
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => PaymentSaves.Save(_paymentToSave,x => Answer(x.EnteredSince!.Num==72 ? LedgerCalls.SettleFinish : null)(x)));
			CollectionAssert.AreEqual(new long[] { 72,72,73 },_listAsked.Select(x => x!.Num).ToArray());
			_kit.AssertRequests(SAVE,SETTLE,SAVE);
		}

		///<summary>Closed without an answer: nothing is settled, and the next Save is the same request.</summary>
		[TestMethod]
		public void NoAnswer_LeavesItOpen_AndTheNextSaveIsTheSameRequest() {
			_kit.Api.RefusalNext=Asked();
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => PaymentSaves.Save(_paymentToSave,Answer(null)));//of which the window says nothing
			Assert.IsTrue(LedgerCalls.IsUnfinished(_paymentToSave.PaymentCur));
			PaymentSaves.Save(_paymentToSave,_kit.Yes);
			AssertSameKey(true);
			_kit.AssertRequests(SAVE,SAVE);
		}

		///<summary>Somebody settled it meanwhile as two: the server wrote it, so "the same one" is too late, and the window gets what is stored.</summary>
		[TestMethod]
		public void SettledMeanwhile_AsTwo_GivesWhatIsStored() {
			_kit.Api.Serve(ApiOperations.SettleLedgerSave,call => new JsonObject { ["LedgerSaveNum"]=33,["Operation"]="savePayment",["UserNum"]=7,["State"]="Finished",["DateTimeStarted"]="2026-12-01T09:00:00-08:00",
				["PatNums"]=new JsonArray(5),["StepsDone"]=new JsonArray(),["StepsMissing"]=new JsonArray(),["Resources"]=new JsonArray() });
			_kit.Api.RefusalNext=Asked();
			Assert.AreNotEqual(0,PaymentSaves.Save(_paymentToSave,Answer(LedgerCalls.SettleClose)).PaymentCur.PayNum);
			_kit.AssertRequests(SAVE,SETTLE,SAVE);
		}

		///<summary>Somebody closed it meanwhile as the same one: "both are meant" is refused, nobody is told that the other one was kept on their word, and the key stays.</summary>
		[TestMethod]
		public void ClosedMeanwhile_AsTheSameOne_RefusesTheSecond() {
			_kit.Api.Serve(ApiOperations.SettleLedgerSave,call => {
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"save_closed","This save was closed.");
				return new JsonObject { ["LedgerSaveNum"]=33,["Operation"]="savePayment",["UserNum"]=7,["State"]="Closed",["DateTimeStarted"]="2026-12-01T09:00:00-08:00",["PatNums"]=new JsonArray(5),
					["StepsDone"]=new JsonArray(),["StepsMissing"]=new JsonArray(),["Resources"]=new JsonArray() };
			});
			_kit.Api.RefusalNext=Asked();
			Assert.AreEqual("save_closed",Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(_paymentToSave,Answer(LedgerCalls.SettleFinish))).Code);
			_kit.AssertRequests(SAVE,SETTLE,SAVE);
			Assert.IsTrue(LedgerCalls.IsUnfinished(_paymentToSave.PaymentCur));
		}

		///<summary>What the API names is checked: nobody is asked about something that can't be named, and the refusal is said in words.</summary>
		[TestMethod]
		public void AnUnknownPath_IsNoQuestion() {
			foreach((string path,long num) in new[] { ("/claims/5",33L),("/payments/0",33L),("/payments/72/x",33L),("/payments/72\n",33L),("https://example.com/payments/72",33L),("/payments/1234567890123456789012",33L),("",33L),("/payments/72",0L) }) {
				_kit.Api.RefusalNext=Asked(path,num);
				ApiException exception=Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(_paymentToSave,x => throw new AssertFailedException("Asked: "+path)));
				StringAssert.Contains(LedgerCalls.GetUserText(exception),"may be the same one");
				Assert.IsTrue(LedgerCalls.IsUnfinished(_paymentToSave.PaymentCur),"The next Save is the same request.");
			}
			_kit.AssertRequests(Enumerable.Repeat(SAVE,8).ToArray());
		}

		[TestMethod]
		public void EachKind_HasItsWords() {
			foreach((string path,EnteredKind kind,string words) in new[] { ("/payments/72",EnteredKind.Payment,"payment"),("/adjustments/15",EnteredKind.Adjustment,"adjustment"),("/creditcards/8",EnteredKind.CreditCard,"card") }) {
				EnteredSince? enteredSince=EnteredSince.Parse(path,33);
				Assert.AreEqual(kind,enteredSince!.Kind);
				EnteredSinceQuestion enteredSinceQuestion=new EnteredSinceQuestion(enteredSince,"Rivera, Alex","","");
				StringAssert.Contains(enteredSinceQuestion.GetQuestion(),"the same "+words);
				StringAssert.Contains(enteredSinceQuestion.GetAnswer1().First,"the same "+words+": keep one.");
				StringAssert.Contains(enteredSinceQuestion.GetAnswer2()!.First,"two "+words+"s");
				CollectionAssert.AreEqual(new[] { "Patient","Entered since","Why" },enteredSinceQuestion.GetFacts().Select(x => x.label).ToArray());
				Assert.IsNull(enteredSinceQuestion.Answer);
				enteredSinceQuestion.SendAnswer1("",null,0,null);
				Assert.AreEqual("Close",enteredSinceQuestion.Answer);
				enteredSinceQuestion.SendAnswer2();
				Assert.AreEqual("Finish",enteredSinceQuestion.Answer);
			}
			_kit.AssertRequests();
		}

		///<summary>An adjustment and a saved card are asked about by the same code.</summary>
		[TestMethod]
		public void AnAdjustmentAndASavedCard_AreAskedAboutToo() {
			_kit.ServeCards();
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,"adjustments");
			List<EnteredKind> listKinds=new List<EnteredKind>();
			string? answer(ApiQuestion apiQuestion) {
				listKinds.Add(apiQuestion.EnteredSince!.Kind);
				return LedgerCalls.SettleClose;
			}
			_kit.Api.RefusalNext=Asked("/adjustments/15");
			Assert.ThrowsExactly<ApiSameEnteredException>(() => AdjustmentSaves.Create(new B.Adjustment { PatNum=5,AdjAmt=-40,AdjDate=new DateTime(2026,12,1),AdjType=9 },null,false,new string[0],answer));
			_kit.Api.RefusalNext=Asked("/creditcards/8");
			Assert.ThrowsExactly<ApiSameEnteredException>(() => CreditCardSaves.Create(new B.CreditCard { PatNum=5,CCNumberMasked="XXXXXXXXXXXX1111" },null,new string[0],answer));
			CollectionAssert.AreEqual(new[] { EnteredKind.Adjustment,EnteredKind.CreditCard },listKinds);
		}
	}
}
