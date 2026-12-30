// The card windows (docs/specs/api-card-windows.md): a card company's page for a transaction that the server runs, against the fake API: how it ends, how it is left, and what the window does with each. The
// page itself is never shown, and no card company is contacted. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CardPageTests {
		private const string URL="https://pay.example.com/form/synthetic-page-2";
		private LedgerApiKit _kit=null!;
		private readonly List<string> _listMessages=new List<string>();
		private DialogResult _dialogResult=DialogResult.Yes;
		private JsonObject _answerLeave=null!;
		private string _url=URL;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.ServeCards();
			_kit.RunBy=CardServerCalls.RunByServer;
			CardServerCalls.FuncIsOfferedOverride=() => true;
			CardWait.FuncIsOfferedOverride=() => true;
			CardRunL.FuncGetNameOverride=patNum => "Patient "+patNum;
			CardRunL.FuncShowOverride=(text,messageBoxButtons) => {
				_listMessages.Add(text);
				return messageBoxButtons==MessageBoxButtons.OK ? DialogResult.OK : _dialogResult;
			};
			_answerLeave=Make("NotSent","NotFound");
			_kit.Api.Serve(ApiOperations.RunCardTransaction,call => {
				JsonObject jsonObject=Make("Sent");
				jsonObject["Progress"]="PageOpen";
				jsonObject["Page"]=new JsonObject { ["Url"]=_url,["ReturnUrl"]="https://pay.example.com/return",["DateTimeEnds"]=DateTimeOffset.UtcNow.AddMinutes(10).ToString("O"),["IsTestGateway"]=false };
				return jsonObject;
			});
			_kit.Api.Serve(ApiOperations.GetCardTransaction,call => Make("Sent"));
			_kit.Api.Serve(ApiOperations.LeaveCardTransaction,call => _answerLeave.DeepClone());
		}

		[TestCleanup]
		public void TestCleanup() {
			CardServerCalls.FuncIsOfferedOverride=null;
			CardWait.FuncIsOfferedOverride=null;
			CardWaitL.ActionWaitOverride=null;
			CardPageL.FuncShowOverride=null;
			CardRunL.FuncShowOverride=null;
			CardRunL.FuncGetNameOverride=null;
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains(URL)),"The page's address is in no log.");
			_kit.Dispose();
		}

		private static JsonObject Make(string state,string? resultCode=null) {
			JsonObject jsonObject=new JsonObject { ["CardTransactionNum"]=1,["UserNum"]=7,["Reference"]="OP1",["Kind"]="Sale",["Source"]="EdgeExpressCNP",["ClinicNum"]=3,["ComputerName"]="FRONT1",["State"]=state,
				["AccountState"]=state=="Approved" ? "Written" : "Nothing",["DateTimeStarted"]="2026-12-01T09:00:00-08:00",["Amount"]=50 };
			if(state=="Approved") {
				jsonObject["AmountApproved"]=50;
				jsonObject["TransactionID"]="SRV-7";
				jsonObject["PayNum"]=71;
			}
			if(resultCode!=null) {
				jsonObject["ResultCode"]=resultCode;
			}
			return jsonObject;
		}

		private CardRun _cardRun=null!;

		private CardServerEnd Run(params EdgeExpressPayPageEnd[] arrayEnds) {
			Queue<EdgeExpressPayPageEnd> queueEnds=new Queue<EdgeExpressPayPageEnd>(arrayEnds);
			CardPageL.FuncShowOverride=x => {
				Assert.AreEqual(URL,x.Page!.Url);
				return queueEnds.Dequeue();
			};
			_cardRun=CardTransactionCalls.Start(new CardStart(CardKinds.Sale,B.CreditCardSource.EdgeExpressCNP,3,50) { PatNum=5,CanWait=true },_kit.Yes);
			_kit.TakeRequests();
			_listMessages.Clear();
			CardServerEnd cardServerEnd=CardPageL.Run(null,_cardRun,0);
			Assert.AreEqual(0,queueEnds.Count,"the page was shown as often as expected");
			return cardServerEnd;
		}

		private string GetHow() {
			return string.Join(" ",_kit.GetBodies().Where(x => x.ContainsKey("How")).Select(x => (string?)x["How"]+"/"+(string?)x["IfApproved"]));
		}

		[TestMethod]
		public void FinishedByTheCustomer_ItIsWaitedFor_AndTakenIn() {
			CardWaitL.ActionWaitOverride=cardWait => {
				_kit.Api.Serve(ApiOperations.LeaveCardTransaction,call => Make("Approved"));
				Assert.IsTrue(cardWait.TryLeave(CardLeave.Closed,isVoid:false,out _));//the approval was there before
			};
			CardServerEnd cardServerEnd=Run(EdgeExpressPayPageEnd.Returned);
			Assert.AreEqual(CardServerResult.Approved,cardServerEnd.Result);
			Assert.IsFalse(cardServerEnd.IsLeft);
			Assert.AreEqual("SRV-7 50",_cardRun.Outcome!.TransactionID+" "+_cardRun.Outcome.Amount);
			Assert.AreEqual(0,_listMessages.Count,string.Join("\n",_listMessages));
		}

		///<summary>Staff close the page: they choose what becomes of a payment that is still made, or keep it open.</summary>
		[TestMethod]
		public void ClosedByStaff_TheyChoose_AndNothingPaidIsNoCharge() {
			CardServerEnd cardServerEnd=Run(EdgeExpressPayPageEnd.Closed);
			Assert.AreEqual(CardServerResult.NotDone,cardServerEnd.Result);
			Assert.AreEqual("Closed/",GetHow());
			StringAssert.Contains(_listMessages.Last(),"nothing was paid on it");
			_dialogResult=DialogResult.No;
			_answerLeave=Make("Sent");
			cardServerEnd=Run(EdgeExpressPayPageEnd.Closed);
			Assert.IsTrue(cardServerEnd.IsLeft);
			Assert.AreEqual("Closed/Void",GetHow());
			StringAssert.Contains(_listMessages.Last(),"the server voids it");
		}

		[TestMethod]
		public void ClosedByStaff_AndCancelled_TheSamePageIsShownOnceMore() {
			int countAsked=0;
			CardRunL.FuncShowOverride=(text,messageBoxButtons) => {
				_listMessages.Add(text);
				return messageBoxButtons==MessageBoxButtons.YesNoCancel && countAsked++==0 ? DialogResult.Cancel : DialogResult.Yes;
			};
			Run(EdgeExpressPayPageEnd.Closed,EdgeExpressPayPageEnd.Closed);
			Assert.AreEqual("Closed/",GetHow());
			Assert.AreEqual(2,countAsked);
			Assert.AreEqual(1,_kit.TakeRequests().Count(x => x.EndsWith("/Run")),"one page, one transaction");
		}

		[TestMethod]
		public void APageThatCannotBeShown_IsLeftAsNotShown() {
			CardServerEnd cardServerEnd=Run(EdgeExpressPayPageEnd.Failed);
			Assert.AreEqual(CardServerResult.NotDone,cardServerEnd.Result);
			Assert.AreEqual("NotShown/",GetHow());
			_url="http://pay.example.com/form";//not secure: refused before it is shown
			CardPageL.FuncShowOverride=x => throw new AssertFailedException("It must not be shown.");
			_cardRun=CardTransactionCalls.Start(new CardStart(CardKinds.Sale,B.CreditCardSource.EdgeExpressCNP,3,50) { PatNum=5,CanWait=true },_kit.Yes);
			_kit.TakeRequests();
			CardPageL.Run(null,_cardRun,0);
			Assert.AreEqual("NotShown/",GetHow());
			Assert.IsTrue(_listMessages.Any(x => x.Contains("could not be opened")));
		}

		///<summary>Only PayConnect's page tells the card's token, and only to this window: the program reports that one itself.</summary>
		[TestMethod]
		public void ACardSavedOnPayConnectsPage_IsReportedHere_AnyOtherIsNot() {
			foreach((B.CreditCardSource creditCardSource,string kind,bool isReported) in new[] { (B.CreditCardSource.PayConnect,CardKinds.SaveCard,true),(B.CreditCardSource.EdgeExpressCNP,CardKinds.SaveCard,false),
				(B.CreditCardSource.PayConnect,CardKinds.Sale,false) })
			{
				CardRun cardRun=CardTransactionCalls.Start(new CardStart(kind,creditCardSource,3,kind==CardKinds.Sale ? 50 : (decimal?)null) { PatNum=5,CanWait=true },_kit.Yes);
				Assert.IsTrue(cardRun.IsByServer);
				Assert.AreEqual(isReported,cardRun.IsRecordedHere(new CardOutcome(CardOutcome.Approved)));
				Assert.IsFalse(cardRun.IsRecordedHere(new CardOutcome(CardOutcome.NotSent)),"the server ends it when it is left");
			}
		}
	}
}
