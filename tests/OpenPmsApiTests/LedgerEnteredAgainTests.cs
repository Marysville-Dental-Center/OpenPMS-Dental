// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md, "Entered again after no answer came"): what staff enter got no answer, and they close the window and enter it again, or press another button:
// they are asked whether it is the same one, and it is there once or twice as they say, never by the program's own guess. Against the fake API. Synthetic data only.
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
using OpenPmsDentalBusiness.Api.Workflow;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerEnteredAgainTests {
		private static readonly string[] _arrayNone=Array.Empty<string>();
		private LedgerApiKit _kit=null!;
		private readonly List<ApiQuestion> _listQuestions=new List<ApiQuestion>();
		///<summary>What Add Manual has charged.</summary>
		private int _countCharged;

		[TestInitialize]
		public void TestInitialize() {
			B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new System.Collections.Generic.List<B.Def>(),"Def"));//the types' names are read to say what is there; no database exists here
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.ServeDeposits();
			_kit.ServeCreate<B.Adjustment>(ApiOperations.CreateAdjustment,"adjustments");
			_kit.ServeCreate<B.RepeatCharge>(ApiOperations.SaveRepeatCharge,"repeatcharges",x => x["UnearnedTypes"]="");
			_kit.Api.Serve(ApiOperations.CreateAdjustments,call => new JsonObject { ["Items"]=new JsonArray(call.Body["Items"]!.AsArray().Select(x => (JsonNode?)_kit.Add<B.Adjustment>("adjustments",x!.AsObject())
				.DeepClone()).ToArray()),["LedgerSaveNum"]=1 });
			_kit.Api.Serve(ApiOperations.AddRepeatChargeNow,call => {
				_countCharged++;
				_kit.Api.Documents["/procedurelogs/41"]=new JsonObject { ["ProcNum"]=41,["ProcStatus"]="C" };
				return new JsonObject { ["ProcNum"]=41,["PayNum"]=null,["LedgerSaveNum"]=1 };
			});
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
			MoneySaves.ActionTellEarlier=null;
		}

		#region The rig
		private static B.Payment MakePayment(double amount=100,long patNum=5) {
			return new B.Payment { PatNum=patNum,PayDate=new DateTime(2026,12,1),PayType=61,PayAmt=amount,CheckNum="",BankBranch="",PayNote="" };
		}

		private static PaymentToSave ToSave(B.Payment payment) {
			return new PaymentToSave(payment,null,new List<B.PaySplit> { new B.PaySplit { PatNum=payment.PatNum,SplitAmt=payment.PayAmt,ProvNum=2,ProcNum=41 } },new List<B.PaySplit>());
		}

		private static B.Adjustment MakeAdjustment(double amount=-25.5) {
			return new B.Adjustment { AdjDate=new DateTime(2026,12,1),AdjAmt=amount,PatNum=5,AdjType=31,ProvNum=2,AdjNote="",ProcDate=new DateTime(2026,11,30),ProcNum=41,ClinicNum=3 };
		}

		private static B.RepeatCharge MakeRepeatCharge(long repeatChargeNum=0) {
			return new B.RepeatCharge { RepeatChargeNum=repeatChargeNum,PatNum=5,ProcCode="D9999",ChargeAmt=45,DateStart=new DateTime(2026,12,1),Note="",UnearnedTypes="" };
		}

		private Func<ApiQuestion,string?> Answer(string? value) {
			return x => {
				_listQuestions.Add(x);
				return value;
			};
		}

		private string? Never(ApiQuestion apiQuestion) {
			throw new AssertFailedException("Asked: "+apiQuestion.Text);
		}

		///<summary>The save is carried out, and its answer never comes.</summary>
		private void Lose(Action action) {
			_kit.Api.CountAnswersToLose=10;//the transport's own tries too
			Assert.ThrowsExactly<ApiUnavailableException>(action);
			_kit.Api.CountAnswersToLose=0;
		}

		///<summary>The server failed before it did anything, which nobody is told.</summary>
		private void LoseBefore(Action action) {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(500,"internal_error","Failed");
			Assert.AreEqual(500,Assert.ThrowsExactly<ApiException>(action).Status);
		}

		private int CountOf(string resource) {
			return _kit.Api.Documents.Keys.Count(x => x.StartsWith("/"+resource+"/",StringComparison.Ordinal));
		}

		///<summary>Each kind: entered in a new window with funcAsk, how many are there, and what the question calls it.</summary>
		private List<(string name,Action<Func<ApiQuestion,string?>?> actionEnter,Func<int> funcCount,string text)> GetKinds() {
			PaymentToSave paymentToSave=ToSave(MakePayment(300));
			PaymentSaves.Save(paymentToSave,null);
			long payNum=paymentToSave.PaymentCur.PayNum;
			return new List<(string,Action<Func<ApiQuestion,string?>?>,Func<int>,string)> {
				("payment",x => PaymentSaves.Save(ToSave(MakePayment()),x),() => CountOf("payments")-1,"A payment of 100.00 for this patient"),
				("refund",x => PaymentSaves.Refund(payNum,ToSave(MakePayment(-70)),new List<B.Adjustment>(),x),() => CountOf("payments")-1,"A refund of 70.00 for this patient"),
				("adjustment",x => AdjustmentSaves.Create(MakeAdjustment(),null,false,_arrayNone,x),() => CountOf("adjustments"),"An adjustment of -25.50 for this patient"),
				("several adjustments",x => AdjustmentSaves.CreateMany(new object[1],5,new List<B.Adjustment> { MakeAdjustment(-10),MakeAdjustment(-20) },true,_arrayNone,x),() => CountOf("adjustments")/2,
					"A save of 2 adjustments, together -30.00, for this patient"),
				("repeating charge",x => RepeatChargeSaves.Save(MakeRepeatCharge(),null,null,_arrayNone,x),() => CountOf("repeatcharges"),"A new repeating charge of 45.00 for this patient"),
				("Add Manual",x => RepeatChargeSaves.AddNow(new object[1],MakeRepeatCharge(61),x),() => _countCharged,"A charge of 45.00, added by Add Manual for this repeating charge,"),
			};
		}

		private void ForEachKind(Action<Action<Func<ApiQuestion,string?>?>,Func<int>,string> action) {
			foreach(string name in GetKinds().Select(x => x.name).ToList()) {
				TestCleanup();
				TestInitialize();
				_countCharged=0;
				_listQuestions.Clear();
				(string name,Action<Func<ApiQuestion,string?>?> actionEnter,Func<int> funcCount,string text) kind=GetKinds().Single(x => x.name==name);
				try {
					action(kind.actionEnter,kind.funcCount,kind.text);
				}
				catch(Exception ex) {
					throw new AssertFailedException(name+": "+ex.Message,ex);
				}
			}
		}
		#endregion The rig

		#region Closed and entered again
		[TestMethod]
		public void TheSameOne_IsThereOnce_AndIsNotAskedAboutAgain() {
			ForEachKind((actionEnter,funcCount,text) => {
				Lose(() => actionEnter(Never));
				Assert.AreEqual(1,funcCount());
				string keyLost=_kit.GetKeys().Last();
				_kit.TakeRequests();
				actionEnter(Answer(EnteredAgain.ChoiceSame));
				Assert.AreEqual(1,funcCount());
				Assert.AreEqual(1,_listQuestions.Count);
				ApiQuestion apiQuestion=_listQuestions[0];
				Assert.AreEqual(EnteredAgain.CodeEnteredAgain,apiQuestion.Code);
				StringAssert.StartsWith(apiQuestion.Text,text+" got no answer at ");
				StringAssert.Contains(apiQuestion.Text,"Is this the same one?");
				CollectionAssert.AreEqual(new[] { "Same One: Keep One","Another One: Save It Too" },apiQuestion.Choices.Select(x => x.label).ToArray());
				CollectionAssert.AreEqual(new[] { keyLost },_kit.GetKeys().ToList());
				actionEnter(Never);//the API has said that it is there: this is a new one
				Assert.AreEqual(2,funcCount());
			});
		}

		///<summary>The first one was stored, and somebody deleted it (here or on another computer) before the same is entered again: the API answers the old key with the number of the deleted one, and the window must
		///not believe it. Staff read it, and the next press is a new save.</summary>
		[TestMethod]
		public void TheSameOne_ThatWasDeletedSince_IsTold_AndSavedAtTheNextPress() {
			ForEachKind((actionEnter,funcCount,text) => {
				List<string> listPathsBefore=_kit.Api.Documents.Keys.ToList();
				Lose(() => actionEnter(Never));
				foreach(string path in _kit.Api.Documents.Keys.Except(listPathsBefore).ToList()) {
					_kit.Api.Documents.Remove(path);
				}
				int countBefore=funcCount();
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => actionEnter(Answer(EnteredAgain.ChoiceSame)));
				Assert.AreEqual(MoneySaves.CodeDeletedSince,apiException.Code);
				StringAssert.Contains(LedgerCalls.GetUserText(apiException),"it has been deleted since then. Nothing was saved now.");
				Assert.AreEqual(countBefore,funcCount());
				actionEnter(Never);
				Assert.AreEqual(countBefore+1,funcCount());
			});
		}

		///<summary>As the one before, with an API that looks for what the old key has made and answers that it is not found, or of several adjustments with those that are left: staff read the same words, not "Not found". A new one that is not found has nothing of an earlier
		///try: its patient or procedure is gone, and the API's words stay.</summary>
		[TestMethod]
		public void TheSameOne_ThatTheApiFindsNoMore_IsToldAsDeleted_AndSavedAtTheNextPress() {
			FakeSetupListsApi.Refusal MakeNotFound() => ProceduresApiKit.Refused(404,"not_found","Not found");
			ForEachKind((actionEnter,funcCount,text) => {
				List<string> listPathsBefore=_kit.Api.Documents.Keys.ToList();
				Lose(() => actionEnter(Never));
				foreach(string path in _kit.Api.Documents.Keys.Except(listPathsBefore).ToList()) {
					_kit.Api.Documents.Remove(path);
				}
				int countBefore=funcCount();
				if(text.StartsWith("A save of 2 adjustments",StringComparison.Ordinal)) {
					_kit.Api.AnswerNextKept=new JsonObject { ["Items"]=new JsonArray() };
				}
				else {
					_kit.Api.RefusalNextKept=MakeNotFound();
				}
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => actionEnter(Answer(EnteredAgain.ChoiceSame)));
				Assert.AreEqual(MoneySaves.CodeDeletedSince,apiException.Code);
				StringAssert.Contains(LedgerCalls.GetUserText(apiException),"it has been deleted since then. Nothing was saved now.");
				Assert.AreEqual(countBefore,funcCount());
				_kit.Api.RefusalNext=MakeNotFound();
				Assert.AreEqual("not_found",Assert.ThrowsExactly<ApiException>(() => actionEnter(Never)).Code);
				actionEnter(Never);
				Assert.AreEqual(countBefore+1,funcCount());
			});
		}

		///<summary>One of two adjustments was deleted since: the other one is there, so nothing is saved again, and staff read which one it is.</summary>
		[TestMethod]
		public void OneOfSeveralAdjustments_ThatWasDeletedSince_IsTold_AndTheOtherIsNotMadeTwice() {
			void Enter(Func<ApiQuestion,string?>? funcAsk) => AdjustmentSaves.CreateMany(new object[1],5,new List<B.Adjustment> { MakeAdjustment(-10),MakeAdjustment(-20) },true,_arrayNone,funcAsk);
			List<string> listPathsBefore=_kit.Api.Documents.Keys.ToList();
			Lose(() => Enter(Never));
			List<string> listPaths=_kit.Api.Documents.Keys.Except(listPathsBefore).ToList();
			Assert.AreEqual(2,listPaths.Count);
			_kit.Api.Documents.Remove(listPaths[0]);
			_kit.Api.AnswerNextKept=new JsonObject { ["Items"]=new JsonArray(_kit.Api.Documents[listPaths[1]].DeepClone()) };
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => Enter(Answer(EnteredAgain.ChoiceSame)));
			Assert.AreEqual(MoneySaves.CodeChangedSince,apiException.Code);
			StringAssert.Contains(LedgerCalls.GetUserText(apiException),"somebody has changed it since then. It is there. Nothing was saved now.");
			Assert.AreEqual(1,CountOf("adjustments"));
		}

		///<summary>The first one is there, and somebody has changed its amount since: that is said, with what it says now, at every press, and no second one is made. Closing the window asks nothing then.</summary>
		[TestMethod]
		public void TheSameOne_ThatWasChangedSince_IsTold_AndNeverMadeAgain() {
			void SetAmount(string part,string member) {
				JsonObject jsonObject=_kit.Api.Documents.Last(x => x.Key.StartsWith("/"+part+"/",StringComparison.Ordinal)).Value;
				(jsonObject["Payment"] as JsonObject??jsonObject)[member]=80.5m;
			}
			B.Payment payment=MakePayment();
			B.Adjustment adjustment=MakeAdjustment();
			B.RepeatCharge repeatCharge=MakeRepeatCharge();
			foreach((Action actionLost,Action actionAgain,Action actionChange,object saved,string resource) in new (Action,Action,Action,object,string)[] {
				(() => PaymentSaves.Save(ToSave(MakePayment()),Never),() => PaymentSaves.Save(ToSave(payment),Answer(EnteredAgain.ChoiceSame)),() => SetAmount("payments","PayAmt"),payment,"payments"),
				(() => AdjustmentSaves.Create(MakeAdjustment(),null,false,_arrayNone,Never),() => AdjustmentSaves.Create(adjustment,null,false,_arrayNone,Answer(EnteredAgain.ChoiceSame)),
					() => SetAmount("adjustments","AdjAmt"),adjustment,"adjustments"),
				(() => RepeatChargeSaves.Save(MakeRepeatCharge(),null,null,_arrayNone,Never),() => RepeatChargeSaves.Save(repeatCharge,null,null,_arrayNone,Answer(EnteredAgain.ChoiceSame)),
					() => SetAmount("repeatcharges","ChargeAmt"),repeatCharge,"repeatcharges") })
			{
				_listQuestions.Clear();
				Lose(actionLost);
				actionChange();
				for(int i=0;i<3;i++) {
					ApiException apiException=Assert.ThrowsExactly<ApiException>(actionAgain,resource);
					Assert.AreEqual(MoneySaves.CodeChangedSince,apiException.Code,resource);
					StringAssert.Contains(LedgerCalls.GetUserText(apiException),80.5m.ToString("c"),resource);
				}
				Assert.AreEqual(1,_listQuestions.Count,resource);
				Assert.AreEqual(1,CountOf(resource),resource);
				Assert.IsFalse(LedgerCalls.IsUnfinished(saved),resource);
			}
		}

		///<summary>One of several was deleted since: a new save would make the other one twice.</summary>
		[TestMethod]
		public void SeveralAdjustments_OfWhichOneWasDeletedSince_AreNotMadeAgain() {
			void EnterMany(Func<ApiQuestion,string?> funcAsk) => AdjustmentSaves.CreateMany(new object[1],5,new List<B.Adjustment> { MakeAdjustment(-10),MakeAdjustment(-20) },true,_arrayNone,funcAsk);
			Lose(() => EnterMany(Never));
			_kit.Api.Documents.Remove(_kit.Api.Documents.Keys.First(x => x.StartsWith("/adjustments/",StringComparison.Ordinal)));
			Assert.AreEqual(MoneySaves.CodeChangedSince,Assert.ThrowsExactly<ApiException>(() => EnterMany(Answer(EnteredAgain.ChoiceSame))).Code);
			Assert.AreEqual(1,CountOf("adjustments"));
		}

		///<summary>One of several is there, and somebody has changed it since: no press of this window makes a second one.</summary>
		[TestMethod]
		public void OneOfSeveralAdjustments_ThatWasChangedSince_IsNeverMadeAgain() {
			Lose(() => AdjustmentSaves.CreateMany(new object[1],5,new List<B.Adjustment> { MakeAdjustment(-10),MakeAdjustment(-20) },true,_arrayNone,Never));
			_kit.Api.Documents.Last(x => x.Key.StartsWith("/adjustments/",StringComparison.Ordinal)).Value["AdjAmt"]=-21m;
			B.Adjustment adjustment=MakeAdjustment(-20);
			Assert.AreEqual(MoneySaves.CodeChangedSince,Assert.ThrowsExactly<ApiException>(() => AdjustmentSaves.Create(adjustment,null,false,_arrayNone,Answer(EnteredAgain.ChoiceSame))).Code);
			for(int i=0;i<2;i++) {
				Assert.ThrowsExactly<ApiException>(() => AdjustmentSaves.Create(adjustment,null,false,_arrayNone,Never));
			}
			Assert.AreEqual(2,CountOf("adjustments"));
			Assert.IsFalse(LedgerCalls.IsUnfinished(adjustment));
		}

		///<summary>In the window that is still open too; and while the reading of it gets no answer the key stays, as after any save without one.</summary>
		[TestMethod]
		public void InTheOpenWindow_WhatWasDeletedSince_IsTold() {
			PaymentToSave paymentToSave=ToSave(MakePayment());
			Lose(() => PaymentSaves.Save(paymentToSave,Never));
			foreach(string path in _kit.Api.Documents.Keys.Where(x => x.StartsWith("/payments/",StringComparison.Ordinal)).ToList()) {
				_kit.Api.Documents.Remove(path);
			}
			_kit.Server.FuncRaw=x => x.Method=="GET" ? new FakeRawAnswer { Status=500,ContentType="application/problem+json" } : null;
			ApiException apiExceptionUnread=Assert.Throws<ApiException>(() => PaymentSaves.Save(paymentToSave,Never));
			_kit.Server.FuncRaw=null;
			StringAssert.Contains(LedgerCalls.GetUserText(apiExceptionUnread),"Press the same button once more: nothing is saved twice.");
			Assert.IsTrue(LedgerCalls.IsUnfinished(paymentToSave.PaymentCur));
			Assert.AreEqual(MoneySaves.CodeDeletedSince,Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(paymentToSave,Never)).Code);
			Assert.IsFalse(LedgerCalls.IsUnfinished(paymentToSave.PaymentCur));
			PaymentSaves.Save(paymentToSave,Never);
			Assert.AreEqual(1,CountOf("payments"));
			Assert.AreEqual(2,_kit.GetKeys().Distinct().Count());
		}

		///<summary>The ordinary way sends the save and nothing else.</summary>
		[TestMethod]
		public void InTheOrdinaryWay_NothingIsReadAgain() {
			_kit.TakeRequests();
			PaymentSaves.Save(ToSave(MakePayment()),Never);
			AdjustmentSaves.Create(MakeAdjustment(),null,false,_arrayNone,Never);
			RepeatChargeSaves.AddNow(new object[1],MakeRepeatCharge(61),Never);
			CollectionAssert.AreEqual(new[] { "POST /payments/Save","POST /adjustments","POST /repeatcharges/61/AddNow" },_kit.TakeRequests());
		}

		///<summary>What never arrived is stored now, with the key of the first try: should that one still arrive, there is one.</summary>
		[TestMethod]
		public void TheSameOne_ThatNeverArrived_IsStoredWithItsKey() {
			ForEachKind((actionEnter,funcCount,text) => {
				LoseBefore(() => actionEnter(Never));
				Assert.AreEqual(0,funcCount());
				actionEnter(Answer(EnteredAgain.ChoiceSame));
				Assert.AreEqual(1,funcCount());
				Assert.AreEqual(1,_listQuestions.Count);
				actionEnter(Never);
				Assert.AreEqual(2,funcCount());
			});
		}

		[TestMethod]
		public void AnotherOne_IsStoredToo_WithAKeyOfItsOwn() {
			ForEachKind((actionEnter,funcCount,text) => {
				Lose(() => actionEnter(Never));
				actionEnter(Answer(EnteredAgain.ChoiceOther));
				Assert.AreEqual(2,funcCount());
				Assert.AreEqual(1,_listQuestions.Count);
			});
		}

		[TestMethod]
		public void Cancel_SavesNothing_AndAsksAgain() {
			ForEachKind((actionEnter,funcCount,text) => {
				Lose(() => actionEnter(Never));
				for(int i=1;i<3;i++) {
					Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => actionEnter(Answer(null)));
					Assert.AreEqual(i,_listQuestions.Count);
				}
				Assert.AreEqual(1,funcCount());
			});
		}

		///<summary>The ordinary way: an answer came, or the save was refused, or nothing went out.</summary>
		[TestMethod]
		public void AfterAnAnswer_NothingIsAsked() {
			ForEachKind((actionEnter,funcCount,text) => {
				actionEnter(Never);
				actionEnter(Never);
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"refused","Refused");
				Assert.ThrowsExactly<ApiException>(() => actionEnter(Never));
				actionEnter(Never);
				Assert.AreEqual(3,funcCount());
			});
		}

		[TestMethod]
		public void AnotherAmountOrPatient_IsNotAskedAbout() {
			Lose(() => PaymentSaves.Save(ToSave(MakePayment()),Never));
			PaymentSaves.Save(ToSave(MakePayment(101)),Never);
			PaymentSaves.Save(ToSave(MakePayment(patNum:6)),Never);
			AdjustmentSaves.Create(MakeAdjustment(100),null,false,_arrayNone,Never);
			Assert.AreEqual(3,CountOf("payments"));
		}

		///<summary>Two of the same got no answer: each is asked about, and the answer about one is not taken for the other.</summary>
		[TestMethod]
		public void TwoWithoutAnAnswer_AreAskedAboutOneByOne() {
			Lose(() => PaymentSaves.Save(ToSave(MakePayment()),Never));
			Lose(() => PaymentSaves.Save(ToSave(MakePayment()),Answer(EnteredAgain.ChoiceOther)));
			_listQuestions.Clear();
			PaymentSaves.Save(ToSave(MakePayment()),x => {
				_listQuestions.Add(x);
				return _listQuestions.Count==1 ? EnteredAgain.ChoiceOther : EnteredAgain.ChoiceSame;
			});
			Assert.AreEqual(2,_listQuestions.Count);
			Assert.AreEqual(2,CountOf("payments"));
		}

		///<summary>In the window that is still open the same button sends the same save, as before; and another one, said to be so, is not asked about a second time.</summary>
		[TestMethod]
		public void InTheWindowThatIsOpen_NothingIsAsked() {
			PaymentToSave paymentToSave=ToSave(MakePayment());
			Lose(() => PaymentSaves.Save(paymentToSave,Never));
			PaymentSaves.Save(paymentToSave,Never);
			Assert.AreEqual(1,CountOf("payments"));
			Lose(() => PaymentSaves.Save(ToSave(MakePayment()),Never));
			PaymentToSave paymentToSaveOther=ToSave(MakePayment());
			Lose(() => PaymentSaves.Save(paymentToSaveOther,Answer(EnteredAgain.ChoiceOther)));
			PaymentSaves.Save(paymentToSaveOther,Never);
			Assert.AreEqual(3,CountOf("payments"));
		}

		///<summary>Another one was refused for something that staff correct in the window: the question is not asked at each press.</summary>
		[TestMethod]
		public void AnotherOne_ThatWasRefused_IsNotAskedAboutAgain() {
			Lose(() => PaymentSaves.Save(ToSave(MakePayment()),Never));
			PaymentToSave paymentToSave=ToSave(MakePayment());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"refused","Refused");
			Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(paymentToSave,Answer(EnteredAgain.ChoiceOther)));
			PaymentSaves.Save(paymentToSave,Never);
			Assert.AreEqual(2,CountOf("payments"));
		}

		///<summary>Said to be the same, and it has another note: when the first is there, nothing is saved, and staff read why; when it is not, this one is saved.</summary>
		[TestMethod]
		public void TheSameOne_WithAnotherNote_IsNeverASecondOne() {
			B.Payment MakeWithNote() {
				B.Payment payment=MakePayment();
				payment.PayNote="Typed again";
				return payment;
			}
			Lose(() => PaymentSaves.Save(ToSave(MakePayment()),Never));
			B.Payment paymentAgain=MakeWithNote();
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(ToSave(paymentAgain),Answer(EnteredAgain.ChoiceSame)));
			StringAssert.StartsWith(LedgerCalls.GetUserText(apiException),"The first one is there, as it was entered then.");
			Assert.IsFalse(LedgerCalls.IsUnfinished(paymentAgain),"What became of it is known: closing the window asks nothing.");
			Assert.IsTrue(LedgerCalls.IsMaybeThere(paymentAgain));
			Assert.AreEqual(1,CountOf("payments"));
			LoseBefore(() => PaymentSaves.Save(ToSave(MakePayment(20)),Never));
			B.Payment paymentOther=MakeWithNote();
			paymentOther.PayAmt=20;
			PaymentSaves.Save(ToSave(paymentOther),Answer(EnteredAgain.ChoiceSame));
			Assert.AreEqual(2,CountOf("payments"));
		}

		///<summary>100 is stored without an answer; changed to 120, and again no answer. From then on the API refuses 120 with that key at every press, and the key must never be lost over it: 120 would be stored beside
		///100. In the window, and from a new one.</summary>
		[TestMethod]
		public void ChangedAfterNoAnswer_AndAgainNoAnswer_IsNeverStoredBesideTheFirst() {
			PaymentToSave paymentToSave=ToSave(MakePayment());
			Lose(() => PaymentSaves.Save(paymentToSave,Never));
			paymentToSave.PaymentCur.PayAmt=120;
			paymentToSave.ListPaySplits[0].SplitAmt=120;
			void NoAnswer() {//not even that it was refused
				_kit.Server.FuncRaw=x => x.Method=="POST" ? new FakeRawAnswer { Status=503,ContentType="application/problem+json" } : null;
				Assert.Throws<ApiException>(() => PaymentSaves.Save(paymentToSave,Never));
				_kit.Server.FuncRaw=null;
			}
			NoAnswer();
			PaymentToSave paymentToSaveNew=ToSave(MakePayment(120));
			for(int i=0;i<3;i++) {
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(paymentToSaveNew,Answer(EnteredAgain.ChoiceSame)));
				Assert.AreEqual("idempotency_mismatch",apiException.Code);
			}
			Assert.AreEqual(1,_listQuestions.Count);
			for(int i=0;i<3;i++) {
				Assert.AreEqual("idempotency_mismatch",Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(paymentToSave,Never)).Code);
			}
			Assert.AreEqual(1,CountOf("payments"));
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
		}

		///<summary>One save, tried twice with another note: it is one question, not two.</summary>
		[TestMethod]
		public void TheSameAmount_TriedTwiceWithAnotherNote_IsAskedAboutOnce() {
			PaymentToSave paymentToSave=ToSave(MakePayment());
			LoseBefore(() => PaymentSaves.Save(paymentToSave,Never));
			paymentToSave.PaymentCur.PayNote="Another note";
			LoseBefore(() => PaymentSaves.Save(paymentToSave,Never));
			PaymentSaves.Save(ToSave(MakePayment()),Answer(EnteredAgain.ChoiceOther));
			Assert.AreEqual(1,_listQuestions.Count);
			Assert.AreEqual(1,CountOf("payments"));
		}

		///<summary>Changed in its window before the second try: either may be there, so both amounts are asked about.</summary>
		[TestMethod]
		public void ChangedBeforeItWasSentAgain_BothAmountsAreAskedAbout() {
			PaymentToSave paymentToSave=ToSave(MakePayment());
			LoseBefore(() => PaymentSaves.Save(paymentToSave,Never));
			paymentToSave.PaymentCur.PayAmt=120;
			paymentToSave.ListPaySplits[0].SplitAmt=120;
			LoseBefore(() => PaymentSaves.Save(paymentToSave,Never));
			foreach(double amount in new[] { 100d,120d }) {
				Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => PaymentSaves.Save(ToSave(MakePayment(amount)),Answer(null)));
			}
			Assert.AreEqual(2,_listQuestions.Count);
		}

		///<summary>A card was run for it: the money has moved, and the payment is one of its own.</summary>
		[TestMethod]
		public void APaymentOfACardRun_IsNotAskedAbout() {
			Lose(() => PaymentSaves.Save(ToSave(MakePayment()),Never));
			PaymentToSave paymentToSave=ToSave(MakePayment());
			paymentToSave.CardTransactionNum=9;
			PaymentSaves.Save(paymentToSave,Never);
			Assert.AreEqual(2,CountOf("payments"));
		}

		///<summary>Add Multiple Adjustments got no answer, and staff enter them one by one.</summary>
		[TestMethod]
		public void OneOfSeveralAdjustments_KeepsTheFirstOnes() {
			void EnterMany() => AdjustmentSaves.CreateMany(new object[1],5,new List<B.Adjustment> { MakeAdjustment(-10),MakeAdjustment(-20) },true,_arrayNone,Never);
			foreach(bool isThere in new[] { true,false }) {
				_listQuestions.Clear();
				int countBefore=CountOf("adjustments");
				if(isThere) {
					Lose(EnterMany);
				}
				else {
					LoseBefore(EnterMany);
				}
				ApiSameEnteredException apiSameEnteredException=Assert.ThrowsExactly<ApiSameEnteredException>(() => AdjustmentSaves.Create(MakeAdjustment(-20),null,false,_arrayNone,Answer(EnteredAgain.ChoiceSame)));
				Assert.AreEqual(countBefore+2,CountOf("adjustments"));
				Assert.AreEqual(-20,(double)_kit.GetStored("adjustments",apiSameEnteredException.Entered.Num)["AdjAmt"]!,"The one of this amount is shown.");
				StringAssert.Contains(_listQuestions.Single().Text,"Is this one of them?");
				Assert.AreEqual("One of Them: Don't Save Again",_listQuestions[0].Choices[0].label);
				AdjustmentSaves.Create(MakeAdjustment(-20),null,false,_arrayNone,Never);
				Assert.AreEqual(countBefore+3,CountOf("adjustments"));
			}
		}

		///<summary>Another save has to end first: this says nothing of the one without an answer.</summary>
		[TestMethod]
		public void WhenAnotherSaveIsUnfinished_TheQuestionStays() {
			LoseBefore(() => PaymentSaves.Save(ToSave(MakePayment()),Never));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"save_unfinished","Unfinished");
			Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(ToSave(MakePayment()),Answer(EnteredAgain.ChoiceSame)));
			PaymentSaves.Save(ToSave(MakePayment()),Answer(EnteredAgain.ChoiceSame));
			Assert.AreEqual(2,_listQuestions.Count);
			Assert.AreEqual(1,CountOf("payments"));
		}

		///<summary>The first try from the new window did nothing (the record was busy): it says nothing of the first one, whose key stays, also for another note.</summary>
		[TestMethod]
		public void TheSameOne_AfterATryThatDidNothing_StillHasTheFirstKey() {
			LoseBefore(() => PaymentSaves.Save(ToSave(MakePayment()),Never));
			PaymentToSave paymentToSave=ToSave(MakePayment());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"record_busy","Busy");
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => PaymentSaves.Save(paymentToSave,Answer(EnteredAgain.ChoiceSame)));
			Assert.IsTrue(apiException.IsEarlierTryLost);
			StringAssert.Contains(LedgerCalls.GetUserText(apiException),"Don't enter it again.");
			paymentToSave.PaymentCur.PayNote="Typed since";
			PaymentSaves.Save(paymentToSave,Never);
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
			Assert.AreEqual(1,CountOf("payments"));
		}
		#endregion Closed and entered again

		#region Sales tax
		[TestMethod]
		public void SalesTax_OtherProcedures_AreAnotherSave_AndTheSameOnesTheSame() {
			List<string> listTaxed=new List<string>();
			List<string> listTold=new List<string>();
			MoneySaves.ActionTellEarlier=x => listTold.Add(x);
			_kit.Api.Serve(ApiOperations.CreateSalesTaxAdjustments,call => {
				listTaxed.Add(string.Join(",",call.Body["ProcNums"]!.AsArray()));
				return new JsonObject { ["Items"]=new JsonArray(),["Skipped"]=new JsonArray() };
			});
			object account=new object[1];
			Lose(() => AdjustmentSaves.CreateSalesTax(account,new List<long> { 41,43 }));
			AdjustmentSaves.CreateSalesTax(account,new List<long> { 42 });
			Assert.AreEqual(0,listTold.Count);
			AdjustmentSaves.CreateSalesTax(new object[1],new List<long> { 43,41 });//the account was read again meanwhile
			CollectionAssert.AreEqual(new[] { "41,43","42" },listTaxed);
			Assert.AreEqual(1,listTold.Count,"It went as the earlier one, which staff read.");
			AdjustmentSaves.CreateSalesTax(new object[1],new List<long> { 41,43 });
			Assert.AreEqual(3,listTaxed.Count,"Meant anew: the API leaves out what is taxed already.");
		}
		#endregion Sales tax

		#region Deposit
		private static DepositToSave ToSave(B.Deposit deposit,B.Deposit? depositOld,bool isDraft) {
			return new DepositToSave(deposit,depositOld) { IsDraft=isDraft,ListPayments=new List<B.Payment> { new B.Payment { PayNum=71,PayAmt=5 } } };
		}

		///<summary>Print makes a draft, and its answer is lost; then Save.</summary>
		[TestMethod]
		public void Deposit_ADraftWithoutAnAnswer_IsSettledBeforeSave() {
			foreach(bool isThere in new[] { true,false }) {
				int countBefore=CountOf("deposits");
				B.Deposit deposit=new B.Deposit { DateDeposit=new DateTime(2026,12,2),BankAccountInfo="",Memo="",Batch="" };
				Assert.IsNull(DepositSaves.SettleDraft(deposit),"Nothing is sent in the ordinary way.");
				if(isThere) {
					Lose(() => DepositSaves.Save(ToSave(deposit,null,isDraft:true),Never));
				}
				else {
					LoseBefore(() => DepositSaves.Save(ToSave(deposit,null,isDraft:true),Never));
				}
				deposit.Memo="Typed since";
				B.Deposit? depositDraft=DepositSaves.SettleDraft(deposit);
				Assert.AreEqual("Typed since",deposit.Memo);
				deposit.DepositNum=depositDraft!.DepositNum;
				DepositSaves.Save(ToSave(deposit,depositDraft,isDraft:false),Never);
				Assert.AreEqual(countBefore+1,CountOf("deposits"));
				JsonObject jsonObject=_kit.GetWhole("deposits",deposit.DepositNum);
				Assert.IsFalse((bool)jsonObject["IsDraft"]!);
				Assert.AreEqual("Typed since",(string?)jsonObject["Deposit"]!["Memo"]);
				Assert.IsNull(DepositSaves.SettleDraft(deposit));
			}
		}

		[TestMethod]
		public void Deposit_ADraftThatWasRefused_IsNotThere_AndAFinishedOneIsNoDraft() {
			B.Deposit deposit=new B.Deposit { DateDeposit=new DateTime(2026,12,2),BankAccountInfo="",Memo="",Batch="" };
			LoseBefore(() => DepositSaves.Save(ToSave(deposit,null,isDraft:true),Never));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,DepositSaves.CodeAlreadyDeposited,"Refused");
			Assert.IsNull(DepositSaves.SettleDraft(deposit));
			Lose(() => DepositSaves.Save(ToSave(deposit,null,isDraft:false),Never));
			int count=_kit.GetKeys().Count;
			Assert.IsNull(DepositSaves.SettleDraft(deposit));
			Assert.AreEqual(count,_kit.GetKeys().Count);
		}
		#endregion Deposit

		#region The next charge of a dynamic plan
		private const long PLAN=91;

		private static B.PayPlanCharge MakeCharge(long payPlanChargeNum,DateTime chargeDate) {
			return new B.PayPlanCharge { PayPlanChargeNum=payPlanChargeNum,PayPlanNum=PLAN,PatNum=5,Guarantor=5,ChargeDate=chargeDate,Principal=50,Note="",ProvNum=2 };
		}

		[TestMethod]
		public void AddCharge_WithoutAnAnswer_SaysWhatIsThere_AndTheNextOneIsNotTakenForIt() {
			B.PayPlan payPlan=new B.PayPlan { PayPlanNum=PLAN,PatNum=5,Guarantor=5,IsDynamic=true,PayPlanDate=new DateTime(2026,12,1),Note="",Signature="" };
			List<B.PayPlanCharge> listCharges=new List<B.PayPlanCharge> { MakeCharge(931,new DateTime(2026,12,1)) };
			_kit.ServePayPlans();
			_kit.StorePayPlan(payPlan,listCharges,new List<B.PayPlanLink>());
			bool isStored=false;
			_kit.Api.Serve(ApiOperations.IssueNextPayPlanCharge,call => {
				if(isStored) {
					listCharges.Add(MakeCharge(930+listCharges.Count+1,DateTime.Parse((string)call.Body["ChargeDate"]!)));
					_kit.StorePayPlan(payPlan,listCharges,new List<B.PayPlanLink>());
				}
				return _kit.GetWhole("payplans",PLAN).DeepClone();
			},call => "/payplans/"+call.Values[0]+"/Whole");
			DateTime dateNext=new DateTime(2027,1,1);
			List<B.PayPlanCharge> listShown=listCharges.ToList();
			void Issue(B.PayPlanCharge payPlanCharge) => PayPlanSaves.IssueNext(payPlan,payPlanCharge,MakeCharge(0,payPlanCharge.ChargeDate),listShown);
			_kit.TakeRequests();
			Assert.IsNull(PayPlanSaves.FindUnanswered(PLAN));
			_kit.AssertRequests();
			//It never arrived.
			LoseBefore(() => Issue(MakeCharge(0,dateNext)));
			PayPlanChargeUnanswered payPlanChargeUnanswered=PayPlanSaves.FindUnanswered(PLAN)!;
			Assert.IsFalse(payPlanChargeUnanswered.IsThere);
			StringAssert.StartsWith(payPlanChargeUnanswered.GetText(null),"The charge of "+dateNext.ToShortDateString()+" got no answer. It is not there now. Enter it again?");
			string key=_kit.GetKeys().Last();
			B.PayPlanCharge payPlanChargeAgain=MakeCharge(0,dateNext);
			payPlanChargeUnanswered.Keep(payPlanChargeAgain);
			isStored=true;
			Lose(() => Issue(payPlanChargeAgain));
			Assert.AreEqual(key,_kit.GetKeys().Last(),"With the first one's key: should that one still arrive, there is only one.");
			//Now it is there.
			payPlanChargeUnanswered=PayPlanSaves.FindUnanswered(PLAN)!;
			Assert.AreEqual(932,payPlanChargeUnanswered.PayPlanChargeNum);
			StringAssert.EndsWith(payPlanChargeUnanswered.GetText(new DateTime(2027,2,1)),"It is there now. Add the next one too, the charge of "+new DateTime(2027,2,1).ToShortDateString()+"?");
			StringAssert.EndsWith(payPlanChargeUnanswered.GetText(null),"press Add Charge once more.");
			Assert.IsNull(PayPlanSaves.FindUnanswered(PLAN),"Said once.");
			Assert.IsNull(PayPlanSaves.FindUnanswered(PLAN+1));
			Assert.AreEqual(2,listCharges.Count);
		}
		#endregion The next charge of a dynamic plan

		#region Words
		///<summary>The user's own change got no answer, was done, and the payment was changed again in the same window: no other computer did anything.</summary>
		[TestMethod]
		public void AStoredPayment_ChangedAgainAfterNoAnswer_IsNotSaidToBeSomebodyElses() {
			PaymentToSave paymentToSave=ToSave(MakePayment());
			PaymentStored paymentStored=PaymentSaves.Save(paymentToSave,Never);
			PaymentToSave Open() => new PaymentToSave(paymentStored.PaymentCur.Clone(),paymentStored.PaymentCur.Clone(),paymentStored.ListPaySplits.Select(x => x.Copy()).ToList(),
				paymentStored.ListPaySplits.Select(x => x.Copy()).ToList());
			PaymentToSave paymentToSaveChanged=Open();
			paymentToSaveChanged.PaymentCur.PayNote="One";
			Lose(() => PaymentSaves.Save(paymentToSaveChanged,Never));
			paymentToSaveChanged.PaymentCur.PayNote="Two";
			for(int i=0;i<2;i++) {
				ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PaymentSaves.Save(paymentToSaveChanged,Never));
				StringAssert.Contains(LedgerCalls.GetUserText(apiPreconditionFailedException),"the save before this one got no answer, and it was probably done");
				Assert.IsFalse(LedgerCalls.IsUnfinished(paymentToSaveChanged.PaymentCur));
			}
			PaymentToSave paymentToSaveOther=Open();//in a window that lost nothing it is another computer's
			paymentToSaveOther.PaymentCur.PayNote="Three";
			StringAssert.Contains(LedgerCalls.GetUserText(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PaymentSaves.Save(paymentToSaveOther,Never))),"changed on another computer");
		}

		///<summary>The API can't be reached at all: nothing went out, so closing the window asks nothing.</summary>
		[TestMethod]
		public void WhenNothingWentOut_NothingIsUnfinished() {
			PaymentToSave paymentToSave=ToSave(MakePayment());
			_kit.Server.Dispose();
			ApiUnavailableException apiUnavailableException=Assert.ThrowsExactly<ApiUnavailableException>(() => PaymentSaves.Save(paymentToSave,Never));
			Assert.IsFalse(apiUnavailableException.MayHaveReachedApi);
			Assert.IsFalse(LedgerCalls.IsUnfinished(paymentToSave.PaymentCur));
		}

		[TestMethod]
		public void ARunWithoutAnAnswer_MayBeUnderWay() {
			string GetText(ApiOperation apiOperation,bool isSent) {
				ApiUnavailableException apiUnavailableException=new ApiUnavailableException(apiOperation.OperationId,"No answer");
				typeof(ApiUnavailableException).GetProperty(nameof(ApiUnavailableException.MayHaveReachedApi))!.SetValue(apiUnavailableException,isSent);
				return BillingChargesClient.GetFailureMessage(apiUnavailableException,BillingChargeTool.RecurringCharges,"https://api.example.com");
			}
			foreach((ApiOperation apiOperation,string text) in new[] { (ApiOperations.RunRepeatingCharges,"the repeating charges may be under way. Look at the account"),
				(ApiOperations.RunRecurringCharges,"the cards may be being charged now. Click Refresh, and look at History"),(ApiOperations.RunFamilyBalancer,"the Family Balancer may be under way. Look at the account"),
				(ApiOperations.IssueDynamicPayPlanCharges,"the plan's charges due may be issued by now."),(ApiOperations.ResolveRecurringChargeInDoubt,"the charge in doubt may be settled by now.") }) {
				StringAssert.Contains(GetText(apiOperation,isSent:true),text);
				StringAssert.Contains(GetText(apiOperation,isSent:false),"is not answering, so recurring charges could not be run or read");
			}
			StringAssert.Contains(GetText(ApiOperations.ListDueRecurringCharges,isSent:true),"could not be run or read");
		}

		///<summary>The account's menus have no window: the same charge is sent again, and it is there once.</summary>
		[TestMethod]
		public void ARepeatingChargeOfAMenu_IsTriedAgainWithItsKey() {
			B.RepeatCharge repeatCharge=MakeRepeatCharge();
			int countAsked=0;
			_kit.Api.CountAnswersToLose=10;
			MoneySaves.TryAgain(() => {
				repeatCharge.RepeatChargeNum=B.RepeatCharges.InsertAsking(repeatCharge,Never);
				return true;
			},x => {
				countAsked++;
				_kit.Api.CountAnswersToLose=0;
				return true;
			});
			Assert.AreEqual(1,countAsked);
			Assert.AreEqual(1,CountOf("repeatcharges"));
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
			Assert.AreNotEqual(0,repeatCharge.RepeatChargeNum);
		}

		///<summary>What was typed in a window that is closed by then is sent again with the same key when staff say so.</summary>
		[TestMethod]
		public void ATransferOrAChargeWhoseWindowIsClosed_IsTriedAgainWithItsKey() {
			_kit.Api.Serve(ApiOperations.CreateIncomeTransfer,call => new JsonObject { ["Payment"]=null,["Splits"]=new JsonArray(),["Warnings"]=new JsonArray(),["Errors"]=new JsonArray(),["Basis"]="" });
			object claim=new object[1];
			_kit.Api.CountAnswersToLose=2;
			List<string> listAsked=new List<string>();
			MoneySaves.TryAgain(() => {
				PaymentSaves.TransferForClaim(claim,5,8,3);
				return true;
			},x => {
				listAsked.Add(x);
				_kit.Api.CountAnswersToLose=0;
				return true;
			});
			StringAssert.Contains(listAsked.Single(),"Try it once more now?");
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
		}
		#endregion Words
	}
}
