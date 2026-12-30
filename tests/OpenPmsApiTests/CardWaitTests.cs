// The card windows (docs/specs/api-card-windows.md): what each state means, watching beside the window, and leaving, against the fake API. No card company is ever contacted. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CardWaitTests {
		private const string URL="https://pay.example.com/form/synthetic-page-1";
		private LedgerApiKit _kit=null!;
		private readonly ManualTimeProvider _timeProvider=new ManualTimeProvider();
		///<summary>What each look answers, one after the other; the last one again and again. A string is a refusal.</summary>
		private readonly Queue<object> _queueLooks=new Queue<object>();
		private object _lookLast=new JsonObject();
		private int _countLooks;
		private bool _isAlwaysWatching=true;
		private readonly List<string> _listMessages=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.ServeCards();
			_kit.RunBy=CardServerCalls.RunByServer;
			CardServerCalls.FuncIsOfferedOverride=() => true;
			CardWait.FuncIsOfferedOverride=() => true;
			CardRunL.FuncShowOverride=(text,messageBoxButtons) => {
				_listMessages.Add(text);
				return System.Windows.Forms.DialogResult.Yes;
			};
			CardRunL.FuncGetNameOverride=patNum => "Patient "+patNum;
			_kit.Api.Serve(ApiOperations.GetCardTransaction,call => {
				_countLooks++;
				_isAlwaysWatching&=call.Query.TryGetValue("Watching",out string? value) && value=="true";
				if(_queueLooks.Count>0) {
					_lookLast=_queueLooks.Dequeue();
				}
				return _lookLast is JsonObject jsonObject ? jsonObject.DeepClone() : throw new FakeSetupListsApi.Refusal(503,"unavailable",(string)_lookLast);
			});
		}

		[TestCleanup]
		public void TestCleanup() {
			CardServerCalls.FuncIsOfferedOverride=null;
			CardWait.FuncIsOfferedOverride=null;
			CardWaitL.ActionWaitOverride=null;
			CardRunL.FuncShowOverride=null;
			CardRunL.FuncGetNameOverride=null;
			CardRunL.ActionOpenOverride=null;
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains(URL)),"The page's address is in no log.");
			_kit.Dispose();
		}

		private static JsonObject Make(string? state,string accountState="Nothing",string? resultCode=null,DateTimeOffset? dateTimeWaitEnds=null) {
			JsonObject jsonObject=new JsonObject { ["CardTransactionNum"]=1,["UserNum"]=7,["Reference"]="OP1",["Kind"]="Sale",["Source"]="PayConnect",["ClinicNum"]=3,["ComputerName"]="FRONT1",["State"]=state??"",["AccountState"]=accountState,
				["DateTimeStarted"]="2026-12-01T09:00:00-08:00" };
			if(resultCode!=null) {
				jsonObject["ResultCode"]=resultCode;
			}
			if(dateTimeWaitEnds!=null) {
				jsonObject["DateTimeWaitEnds"]=dateTimeWaitEnds.Value.ToString("O");
			}
			return jsonObject;
		}

		private static CardTransaction MakeRow(string state,string accountState="Nothing",string? resultCode=null) {
			return new CardTransaction { State=state,AccountState=accountState,ResultCode=resultCode };
		}

		private CardWait StartWait(string kind=CardKinds.Sale) {
			CardRun cardRun=CardTransactionCalls.Start(new CardStart(kind,B.CreditCardSource.PayConnect,3,50) { PatNum=5,CanRun=true },_kit.Yes);
			_kit.TakeRequests();
			return new CardWait(cardRun,_timeProvider,(timeSpan,cancellationToken) => {
				_timeProvider.Advance(timeSpan);
				return Task.CompletedTask;
			});
		}

		#region What a state means
		[TestMethod]
		public void State_AloneDecides_WhateverTheCodeSays() {
			foreach((string state,CardStateKind expected) in new[] { ("Sent",CardStateKind.Waiting),("Prepared",CardStateKind.NotRun),("Declined",CardStateKind.NotDone),("NotSent",CardStateKind.NotDone),
				("NotCharged",CardStateKind.NotDone),("InDoubt",CardStateKind.InDoubt),("SomethingNew",CardStateKind.InDoubt),("",CardStateKind.InDoubt) })
			{
				foreach(string? code in new[] { null,"Declined","KeyRefused","NothingSent","NoAnswer","OriginalUnknown","VoidTooLate","Duplicate","Cancelled","TerminalRefused","NotFound","NeverHeardOf" }) {
					Assert.AreEqual(expected,CardStates.Get(MakeRow(state,resultCode:code)),state+" "+code);
					Assert.AreEqual(CardStateKind.Approved,CardStates.Get(MakeRow("Approved","Written",code)),"approved, with "+code);
				}
			}
			Assert.AreEqual(CardStateKind.InDoubt,CardStates.Get(null));
		}

		[TestMethod]
		public void Approved_IsNoReasonToChargeAgain_WhateverTheAccountHas() {
			Assert.AreEqual(CardStateKind.Waiting,CardStates.Get(MakeRow("Approved","Unfinished")));
			Assert.AreEqual(CardStateKind.Approved,CardStates.Get(MakeRow("Approved","NeedsPerson")));
			foreach(string accountState in new[] { "Written","Unfinished","NeedsPerson","Nothing","SomethingNew" }) {
				Assert.IsFalse(CardStates.CanTryAgain(MakeRow("Approved",accountState)),accountState);
			}
		}

		[TestMethod]
		public void Duplicate_IsNotTriedAgain_AnyOtherDeclineIs() {
			Assert.IsFalse(CardStates.CanTryAgain(MakeRow("Declined",resultCode:"Duplicate")));
			Assert.IsTrue(CardStates.CanTryAgain(MakeRow("Declined",resultCode:"Declined")));
			Assert.IsTrue(CardStates.CanTryAgain(MakeRow("Declined",resultCode:"NeverHeardOf")));
			Assert.IsTrue(CardStates.CanTryAgain(MakeRow("Prepared")));
			Assert.IsFalse(CardStates.CanTryAgain(MakeRow("InDoubt",resultCode:"Declined")));
			Assert.IsFalse(CardStates.CanTryAgain(MakeRow("Sent")));
		}
		#endregion What a state means

		#region Watching
		private int WatchToTheEnd(CardWait cardWait,Action<CardTransaction>? actionChanged=null) {
			int countEnds=0;
			Assert.IsTrue(cardWait.Watch(actionChanged,() => countEnds++).Wait(TimeSpan.FromSeconds(30)));
			return countEnds;
		}

		///<summary>Every look says that a window waits, keeps nobody signed in, and a look without an answer is repeated.</summary>
		[TestMethod]
		public void Watching_GoesOnUntilThePaymentIsWritten() {
			using CardWait cardWait=StartWait();
			_kit.EndOfRun="Sent";
			cardWait.Start(null);
			foreach(object look in new object[] { Make("Sent"),"away",Make("Approved","Unfinished"),Make("Approved","Written") }) {
				_queueLooks.Enqueue(look);
			}
			List<string> listStates=new List<string>();
			Assert.AreEqual(1,WatchToTheEnd(cardWait,x => listStates.Add(x.State+" "+x.AccountState)));
			CollectionAssert.AreEqual(new[] { "Sent Nothing","Approved Unfinished","Approved Written" },listStates);
			Assert.IsTrue(_isAlwaysWatching);
			Assert.AreEqual(CardStateKind.Approved,CardStates.Get(cardWait.Current));
			Assert.IsFalse(cardWait.IsLeft);
		}

		[TestMethod]
		public void Watching_EndsTwoMinutesAfterTheTerminalsTime_ElseFourAfterTheRun() {
			foreach((DateTimeOffset? dateTimeWaitEnds,TimeSpan expected) in new (DateTimeOffset?,TimeSpan)[] { (null,TimeSpan.FromMinutes(4)),(_timeProvider.GetUtcNow().AddMinutes(60),TimeSpan.FromMinutes(62)) }) {
				_queueLooks.Enqueue(Make("Sent",dateTimeWaitEnds:dateTimeWaitEnds));
				using CardWait cardWait=StartWait();
				_kit.EndOfRun="Sent";
				DateTimeOffset dateTimeStart=_timeProvider.GetUtcNow();
				cardWait.Start(null);
				Assert.AreEqual(1,WatchToTheEnd(cardWait));
				TimeSpan timeSpan=_timeProvider.GetUtcNow()-dateTimeStart;
				Assert.IsTrue(timeSpan<=expected+TimeSpan.FromSeconds(4),timeSpan.ToString());
				Assert.AreEqual(CardStateKind.Waiting,CardStates.Get(cardWait.Current),"not known, and no decline");
			}
		}
		#endregion Watching

		#region Leaving
		private void ServeLeave(JsonObject jsonObjectAnswer) {
			_kit.Api.Serve(ApiOperations.LeaveCardTransaction,call => jsonObjectAnswer.DeepClone());
		}

		[TestMethod]
		public void Leaving_GoesByTheAnswer() {
			foreach((JsonObject answer,bool isLeft,CardStateKind expected) in new[] { (Make("Sent"),true,CardStateKind.Waiting),(Make("Approved","Written"),false,CardStateKind.Approved),
				(Make("Approved","Unfinished"),false,CardStateKind.Waiting),(Make("NotSent",resultCode:"NotFound"),false,CardStateKind.NotDone),(Make("InDoubt"),false,CardStateKind.InDoubt) })
			{
				using CardWait cardWait=StartWait();
				_kit.EndOfRun="Sent";
				cardWait.Start(null);
				ServeLeave(answer);
				_kit.TakeRequests();
				Assert.IsTrue(cardWait.TryLeave(CardLeave.Closed,isVoid:false,out _));
				Assert.AreEqual(isLeft,cardWait.IsLeft,answer.ToJsonString());
				Assert.AreEqual(expected,CardStates.Get(cardWait.Current));
				Assert.AreEqual("{\"How\":\"Closed\"}",_kit.GetBody().ToJsonString());
			}
		}

		[TestMethod]
		public void Leaving_CanHaveALateApprovalVoided_ButNotOfAVoidOrASavedCard() {
			using CardWait cardWait=StartWait();
			_kit.EndOfRun="Sent";
			cardWait.Start(null);
			ServeLeave(Make("Sent"));
			_kit.TakeRequests();
			Assert.IsTrue(cardWait.CanChooseVoid);
			Assert.IsTrue(cardWait.TryLeave(CardLeave.StoppedWaiting,isVoid:true,out _));
			Assert.AreEqual("{\"How\":\"StoppedWaiting\",\"IfApproved\":\"Void\"}",_kit.GetBody().ToJsonString());
			using CardWait cardWaitVoid=StartWait(CardKinds.Void);
			using CardWait cardWaitSave=StartWait(CardKinds.SaveCard);
			Assert.IsFalse(cardWaitVoid.CanChooseVoid || cardWaitSave.CanChooseVoid);
		}

		///<summary>The window is told, still watches, and may try again; the server keeps an approval of one that nobody asks about.</summary>
		[TestMethod]
		public void Leaving_WithoutAnAnswer_IsNotLeft() {
			using CardWait cardWait=StartWait();
			_kit.EndOfRun="Sent";
			cardWait.Start(null);
			_kit.Api.Serve(ApiOperations.LeaveCardTransaction,call => throw new FakeSetupListsApi.Refusal(500,"internal","x"));
			Assert.IsFalse(cardWait.TryLeave(CardLeave.Closed,isVoid:false,out ApiException? exception));
			Assert.IsNotNull(exception);
			Assert.IsFalse(cardWait.IsLeft);
			_queueLooks.Enqueue(Make("Approved","Written"));
			Assert.AreEqual(1,WatchToTheEnd(cardWait));
			ServeLeave(Make("Sent"));
			Assert.IsTrue(cardWait.TryLeave(CardLeave.Closed,isVoid:false,out _));
			Assert.AreEqual(CardStateKind.Approved,CardStates.Get(cardWait.Current),"an end stays the end");
		}
		#endregion Leaving

		#region What the windows do with it
		private CardServerEnd RunInWindow(Action<CardWait> actionWait,string claimPaymentCarrier="",decimal amount=50) {
			CardWaitL.ActionWaitOverride=actionWait;
			CardRun cardRun=CardTransactionCalls.Start(new CardStart(CardKinds.Sale,B.CreditCardSource.PayConnect,3,amount) { PatNum=5,CanWait=true,TerminalID="T1",ClaimPaymentCarrier=claimPaymentCarrier },_kit.Yes);
			return CardRunL.RunByServer(null,cardRun);
		}

		[TestMethod]
		public void AfterItWasLeft_StaffReadThatTheServerGoesOn_AndTheWindowSavesNothing() {
			ServeLeave(Make("Sent"));
			_kit.EndOfRun="Sent";
			foreach((bool isVoid,string carrier,string words) in new[] { (false,"","Don't enter it yourself"),(true,"","the server voids it"),(false,"Sample Carrier","Enter the insurance payment then") }) {
				_listMessages.Clear();
				CardServerEnd cardServerEnd=RunInWindow(x => Assert.IsTrue(x.TryLeave(CardLeave.StoppedWaiting,isVoid,out _)),carrier);
				Assert.IsTrue(cardServerEnd.IsLeft);
				Assert.AreEqual(CardServerResult.Unknown,cardServerEnd.Result);
				StringAssert.Contains(_listMessages.Single(),words);
				StringAssert.Contains(_listMessages.Single(),"Tools, Card Transactions");
			}
			_kit.Api.Serve(ApiOperations.LeaveCardTransaction,call => throw new FakeSetupListsApi.Refusal(500,"internal","x"));
			_listMessages.Clear();
			Assert.IsTrue(RunInWindow(x => {
				Assert.IsFalse(x.TryLeave(CardLeave.StoppedWaiting,isVoid:true,out _));
				x.Abandon();
			}).IsLeft);
			StringAssert.StartsWith(_listMessages.Single(),"The server did not answer.");
			StringAssert.Contains(_listMessages.Single(),"Don't enter it yourself","the wish to void it did not arrive");
		}

		///<summary>A decline because of an earlier one of the same card and amount offers that one, and never says "try again".</summary>
		[TestMethod]
		public void Duplicate_OffersTheEarlierOne() {
			List<long> listOpened=new List<long>();
			CardRunL.ActionOpenOverride=listOpened.Add;
			_queueLooks.Enqueue(Make("Declined",resultCode:"Duplicate"));
			_kit.EndOfRun="Sent";
			Assert.AreEqual(CardServerResult.NotDone,RunInWindow(x => WatchToTheEnd(x)).Result);
			Assert.AreEqual(1,listOpened.Count);
			StringAssert.Contains(_listMessages.Single(),"may have gone through");
			Assert.IsFalse(_listMessages.Single().Contains("again at") || _listMessages.Single().Contains("start it again"));
		}

		[TestMethod]
		public void APartThatWasApproved_IsSaid_WithWhatIsStillOpen() {
			JsonObject jsonObject=Make("Approved","Written");
			jsonObject["Amount"]=50;
			jsonObject["AmountApproved"]=30;
			jsonObject["IsPartial"]=true;
			_queueLooks.Enqueue(jsonObject);
			_kit.EndOfRun="Sent";
			Assert.AreEqual(CardServerResult.Approved,RunInWindow(x => WatchToTheEnd(x)).Result);
			StringAssert.Contains(_listMessages.Single(),30m.ToString("c")+" of "+50m.ToString("c"));
			StringAssert.Contains(_listMessages.Single(),20m.ToString("c"));
		}

		///<summary>The terminal has another customer: nothing was sent, and what was prepared is ended, so that it holds nothing back.</summary>
		[TestMethod]
		public void ABusyTerminal_IsSaid_AndNothingWaits() {
			_kit.Api.Serve(ApiOperations.RunCardTransaction,call => throw ProceduresApiKit.Refused(409,CardWait.CodeTerminalBusy,"The terminal has been in use since 9:41, from FRONT2."));
			ServeLeave(Make("NotSent"));
			_kit.TakeRequests();
			CardServerEnd cardServerEnd=RunInWindow(x => Assert.Fail("Nothing is waited for."));
			Assert.AreEqual(CardServerResult.NotDone,cardServerEnd.Result);
			Assert.IsFalse(cardServerEnd.IsLeft);
			StringAssert.Contains(_listMessages.Single(),"FRONT2");
			Assert.IsTrue(_kit.TakeRequests().Last().EndsWith("/Leave"));
		}

		[TestMethod]
		public void CanWait_IsSaidOnlyToAnApiThatRunsThese() {
			foreach(bool isOffered in new[] { true,false }) {
				CardWait.FuncIsOfferedOverride=() => isOffered;
				_kit.TakeRequests();
				CardTransactionCalls.Start(new CardStart(CardKinds.Sale,B.CreditCardSource.PayConnect,3,50) { PatNum=5,CanWait=true,SaveCardChosen=true,TerminalID="T1" },_kit.Yes);
				JsonObject body=_kit.GetBodies().Single(x => x.ContainsKey("Kind"));
				foreach(string name in new[] { "CanRun","CanWait","SaveCardChosen" }) {
					Assert.AreEqual(isOffered,body.ContainsKey(name),name);
				}
			}
		}

		[TestMethod]
		public void ARefusalWithATime_SaysWhenItCanBeTriedAgain() {
			ApiException apiException=new ApiException("startCardTransaction",409,CardTransactionCalls.CodeOpen,"","x",75);
			DateTime dateTimeNow=_timeProvider.GetLocalNow().DateTime;
			string text=CardWaitL.GetAgainText(apiException,_timeProvider);
			StringAssert.Contains(text,dateTimeNow.AddSeconds(75+59).ToShortTimeString());
			Assert.AreEqual("",CardWaitL.GetAgainText(new ApiException("startCardTransaction",409,CardTransactionCalls.CodeOpen,"","x",null),_timeProvider),"only a person can end the other one");
			Assert.AreEqual("",CardWaitL.GetAgainText(new ApiException("startCardTransaction",409,"other","","x",75),_timeProvider));
		}
		#endregion What the windows do with it

		///<summary>The page's address is only in the answer of the run, and the return address goes with it.</summary>
		[TestMethod]
		public void Page_IsShownOnce_AndItsAddressIsInNoLog() {
			using CardWait cardWait=StartWait();
			_kit.Api.Serve(ApiOperations.RunCardTransaction,call => {
				JsonObject jsonObject=Make("Sent");
				jsonObject["Page"]=new JsonObject { ["Url"]=URL,["DateTimeEnds"]="2026-12-01T09:10:00-08:00",["IsTestGateway"]=true };
				return jsonObject;
			});
			_kit.TakeRequests();
			cardWait.Start(null,"http://127.0.0.1:50123/");
			Assert.AreEqual(URL,cardWait.Page!.Url);
			Assert.IsTrue(cardWait.Page.IsTestGateway);
			Assert.AreEqual("http://127.0.0.1:50123/",(string?)_kit.GetBody()["ReturnUrl"]);
		}

		///<summary>A No to the question whether the terminal's screen is clear sends nothing.</summary>
		[TestMethod]
		public void Question_IsAsked_AndANoSendsNothing() {
			List<string> listAnswers=new List<string>();
			_kit.Api.Serve(ApiOperations.RunCardTransaction,call => {
				string? answer=(string?)call.Body["Answers"]?[CardWait.CodeTerminalClear];
				listAnswers.Add(answer??"");
				return answer=="Yes" ? Make("Sent") : throw new FakeSetupListsApi.Refusal(409,"confirmation_required","x",x => x["question"]=new JsonObject { ["code"]=CardWait.CodeTerminalClear,["text"]="Is it clear?",
					["choices"]=new JsonArray(new JsonObject { ["value"]="Yes",["label"]="Yes" },new JsonObject { ["value"]="No",["label"]="No" }) });
			});
			using CardWait cardWait=StartWait();
			Assert.Throws<ApiConfirmDeclinedException>(() => cardWait.Start(x => null));
			Assert.IsNull(cardWait.Current);
			CollectionAssert.AreEqual(new[] { "" },listAnswers);
			cardWait.Start(x => LedgerCalls.Yes);
			CollectionAssert.AreEqual(new[] { "","","Yes" },listAnswers);
		}
	}
}
