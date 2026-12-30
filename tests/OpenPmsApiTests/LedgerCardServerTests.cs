// READS-PAYMENTS P7 (docs/port-notes/READS-PAYMENTS.md): card transactions that the OpenPMS API sends itself, against the fake one: who sends, what each end says, a call without an answer, when the
// program stops waiting, and a card that PaySimple removes. No card company is ever contacted, and the program sends nothing for one of the server's. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerCardServerTests {
		private LedgerApiKit _kit=null!;
		private string _folder=null!;
		private readonly List<string> _listMessages=new List<string>();
		private readonly ManualTimeProvider _timeProvider=new ManualTimeProvider();
		private DialogResult _dialogResult=DialogResult.Yes;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.ServeCards();
			_kit.RunBy=CardServerCalls.RunByServer;
			_folder=Path.Combine(Path.GetTempPath(),"cardserver_"+Guid.NewGuid().ToString("N"));
			CardResultsKept.FolderOverride=_folder;
			CardServerCalls.FuncIsOfferedOverride=() => true;
			CardRunL.FuncWaitOverride=RunWaiting;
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
			CardRunL.FuncWaitOverride=null;
			CardServerCalls.FuncIsOfferedOverride=null;
			CreditCardSaves.FuncIsAtProcessorOverride=null;
			CardResultsKept.FolderOverride=null;
			_kit.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,true);
			}
		}

		private static CardServerEnd RunWaiting(Func<Func<bool>,CardServerEnd> funcRun) {
			return funcRun(() => false);
		}

		///<summary>The void of a payment from before there were card transactions, at X-Web.</summary>
		private static CardStart MakeVoid(B.CreditCardSource creditCardSource=B.CreditCardSource.XWeb) {
			return new CardStart(CardKinds.Void,creditCardSource,3,50) { PatNum=5,OriginalPayNum=71,CanRun=true,NumberForServer="R-1001",PayNote="Wrong patient" };
		}

		private CardServerEnd Run(CardRun cardRun,Func<bool>? funcIsStopped=null) {
			return CardServerCalls.Run(cardRun,null,funcIsStopped??(() => false),x => _timeProvider.Advance(x),_timeProvider);
		}

		private static string PathOf(CardRun cardRun,string call="") {
			return "/cardtransactions/"+cardRun.CardTransactionNum+call;
		}

		#region Who sends
		[TestMethod]
		public void WhoSends_IsWhatTheStartAnswers() {
			foreach((string? runBy,bool isSentHere) in new[] { (null,true),(CardServerCalls.RunByWorkstation,true),(CardServerCalls.RunByServer,false),("Terminal",false) }) {
				_kit.RunBy=runBy;
				_kit.TakeRequests();
				_listMessages.Clear();
				CardRun? cardRun=CardRunL.Start(null,MakeVoid());
				List<string> listRequests=_kit.TakeRequests().FindAll(x => x.StartsWith("POST"));
				Assert.AreEqual(isSentHere,listRequests.Any(x => x.EndsWith("/Send")),runBy);
				Assert.AreEqual(runBy=="Terminal",cardRun==null,"A word that this version doesn't know: nobody sends. "+runBy);
				Assert.AreEqual(runBy=="Terminal" ? 1 : 0,_listMessages.Count(x => x.Contains("Update the program")),runBy);
				Assert.IsFalse(listRequests.Any(x => x.EndsWith("/Result")),"Nothing was sent, and nothing is reported. "+runBy);
				if(cardRun!=null) {
					Assert.AreEqual(!isSentHere,cardRun.IsByServer,runBy);
				}
			}
		}

		[TestMethod]
		public void CanRun_IsSaidOnlyByAWindowThatCan_AndOnlyToAnApiThatDoes() {
			CardTransactionCalls.Start(MakeVoid(),_kit.Yes);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("true R-1001 Wrong patient 71",body["CanRun"]!.ToJsonString()+" "+body["OriginalTransactionID"]+" "+body["PayNote"]+" "+body["OriginalPayNum"]);
			void assertNotSaid(CardStart cardStart) {
				_kit.TakeRequests();
				CardRun cardRun=CardTransactionCalls.Start(cardStart,_kit.Yes);
				JsonObject bodyStart=_kit.GetBodies().Single(x => x.ContainsKey("Kind"));
				foreach(string name in new[] { "CanRun","OriginalTransactionID","PayNote" }) {
					Assert.IsFalse(bodyStart.ContainsKey(name),name);
				}
				Assert.IsFalse(cardRun.IsByServer);
			}
			CardStart cardStartWithout=MakeVoid();
			cardStartWithout.CanRun=false;
			assertNotSaid(cardStartWithout);
			CardServerCalls.FuncIsOfferedOverride=() => false;
			assertNotSaid(MakeVoid());
		}

		///<summary>Staff agree to the account of another clinic first. On No nothing is run, and nothing has to be taken back.</summary>
		[TestMethod]
		public void AnotherClinicsAccount_AndATest_AreAskedAboutFirst() {
			_kit.ActionStarted=x => {
				x["AccountClinicNum"]=0;
				x["IsTest"]=true;
			};
			_dialogResult=DialogResult.No;
			Assert.IsNull(CardRunL.Start(null,MakeVoid()));
			StringAssert.Contains(_listMessages.Single(),"test system");
			StringAssert.Contains(_listMessages.Single(),"the practice.");
			Assert.IsFalse(_kit.TakeRequests().Any(x => x.EndsWith("/Send") || x.EndsWith("/Run") || x.EndsWith("/Result")));
			_dialogResult=DialogResult.Yes;
			Assert.IsNotNull(CardRunL.Start(null,MakeVoid()));
		}
		#endregion Who sends

		#region The run
		[TestMethod]
		public void AnApproval_IsWaitedFor_AndIsRecordedWithoutAReport() {
			CardRun cardRun=CardTransactionCalls.Start(MakeVoid(),_kit.Yes);
			_kit.TakeRequests();
			CardServerEnd cardServerEnd=CardRunL.RunByServer(null,cardRun);
			_kit.AssertRequests("POST "+PathOf(cardRun,"/Run"),"GET "+PathOf(cardRun));
			Assert.AreEqual(CardServerResult.Approved+"|",cardServerEnd.Result+"|"+cardServerEnd.Text);
			Assert.IsTrue(CardRunL.Record(null,cardRun,new CardOutcome(CardOutcome.Approved) { Amount=50 }));
			CardRunL.RecordUnknown(null,cardRun,isShown:true);
			Assert.AreEqual(0,_kit.TakeRequests().Count,"The server has its own answer from the card company.");
			Assert.AreEqual(0,_listMessages.Count,string.Join("\n",_listMessages));
			Assert.AreEqual(LedgerApiKit.NumberOfServer+" 50 "+LedgerApiKit.NoteOfServer+" "+LedgerApiKit.ReceiptOfServer,
				cardRun.Outcome!.TransactionID+" "+cardRun.Outcome.Amount+" "+cardRun.Outcome.PayNote+" "+cardRun.Outcome.Receipt);
			Assert.AreEqual((long)_kit.GetPayments().Single()["Payment"]!["PayNum"]!,cardRun.Recorded!.PayNum);
			Assert.IsFalse(Directory.Exists(_folder) && Directory.GetFiles(_folder).Length>0,"Nothing is kept on this computer.");
		}

		[TestMethod]
		public void EachEnd_SaysWhatStaffHaveToKnow() {
			foreach((string state,string code,CardServerResult cardServerResult,string words) in new[] {
				("Declined","Declined",CardServerResult.NotDone,"refused it"),
				("Declined","VoidTooLate",CardServerResult.NotDone,"with a refund"),
				("Declined","Duplicate",CardServerResult.NotDone,"same amount"),
				("Declined","OriginalUnknown",CardServerResult.NotDone,"does not know this number"),
				("Declined","SomethingNew",CardServerResult.NotDone,"SomethingNew"),
				("NotSent","KeyRefused",CardServerResult.NotDone,"key"),
				("NotSent","NothingSent",CardServerResult.NotDone,"Nothing was sent"),
				("NotSent","",CardServerResult.NotDone,"waited too long"),
				("InDoubt","NoAnswer",CardServerResult.Unknown,"Nobody knows") })
			{
				_kit.EndOfRun=state;
				_kit.ResultCode=code;
				_kit.ResultText="Words of the company";
				CardRun cardRun=CardTransactionCalls.Start(MakeVoid(),_kit.Yes);
				CardServerEnd cardServerEnd=Run(cardRun);
				string message=state+" "+code+": "+cardServerEnd.Text;
				Assert.AreEqual(cardServerResult,cardServerEnd.Result,message);
				StringAssert.Contains(cardServerEnd.Text,words,message);
				StringAssert.Contains(cardServerEnd.Text,"X-Web: Words of the company",message);
				Assert.IsNull(cardRun.Recorded,message);
			}
			Assert.AreEqual(0,_kit.GetPayments().Count);
		}

		///<summary>Asked again it answers what is on record: a call whose answer didn't come is made again, and sends nothing twice.</summary>
		[TestMethod]
		public void ACallWithoutAnAnswer_IsMadeAgain() {
			CardRun cardRun=CardTransactionCalls.Start(MakeVoid(),_kit.Yes);
			_kit.TakeRequests();
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(500,"internal_error","An error.");
			Assert.AreEqual(CardServerResult.Approved,Run(cardRun).Result);
			Assert.AreEqual(2,_kit.TakeRequests().Count(x => x.EndsWith("/Run")));
			Assert.AreEqual(1,_kit.GetPayments().Count);
		}

		[TestMethod]
		public void ARefusal_SaysThatNothingWasRun() {
			foreach((B.CreditCardSource creditCardSource,string words) in new[] { (B.CreditCardSource.PaySimple,"Ref Number"),(B.CreditCardSource.XWeb,"Void it at the card company") }) {
				CardRun cardRun=CardTransactionCalls.Start(MakeVoid(creditCardSource),_kit.Yes);
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,CardServerCalls.CodeOriginalUnclear,"The number is not known.");
				CardServerEnd cardServerEnd=Run(cardRun);
				Assert.AreEqual(CardServerResult.NotDone,cardServerEnd.Result);
				StringAssert.Contains(cardServerEnd.Text,words);
				StringAssert.Contains(cardServerEnd.Text,"The card was not run.");
			}
		}

		[TestMethod]
		public void AfterFourMinutes_OrWhenStaffStopWaiting_ItGoesOnWithoutTheWindow() {
			_kit.EndOfRun="Sent";
			CardRun cardRun=CardTransactionCalls.Start(MakeVoid(),_kit.Yes);
			DateTimeOffset dateTimeStart=_timeProvider.GetUtcNow();
			CardServerEnd cardServerEnd=Run(cardRun);
			Assert.AreEqual(CardServerResult.Unknown,cardServerEnd.Result);
			StringAssert.Contains(cardServerEnd.Text,"Tools, Card Transactions");
			StringAssert.Contains(cardServerEnd.Text,cardRun.Reference);
			Assert.AreEqual(4,(_timeProvider.GetUtcNow()-dateTimeStart).TotalMinutes,0.1);
			cardRun=CardTransactionCalls.Start(MakeVoid(),_kit.Yes);
			_kit.TakeRequests();
			Assert.AreEqual(CardServerResult.Unknown,Run(cardRun,() => true).Result);
			_kit.AssertRequests("POST "+PathOf(cardRun,"/Run"));
		}

		///<summary>A charge of the terminal, voided over the company's web service: whether the company takes that shows only when it is tried. Refused, the charge can still be voided at the terminal; in doubt,
		///it is as every other.</summary>
		[TestMethod]
		public void ARefusedVoid_OfAChargeOfTheTerminal_SaysThatTheTerminalCanStillVoidIt() {
			const string STANDS="The charge still stands. Void it at the terminal.";
			CardStart MakeVoidOfV1(bool isChargeOfTerminal) {
				CardStart cardStart=MakeVoid(B.CreditCardSource.EdgeExpressCNP);
				cardStart.IsChargeOfTerminal=isChargeOfTerminal;
				return cardStart;
			}
			string GetText(string state,string code,bool isChargeOfTerminal=true) => CardServerCalls.MakeEnd(new CardRun(MakeVoidOfV1(isChargeOfTerminal),77,"OP77",""),
				new CardTransaction { State=state,ResultCode=code,Source="EdgeExpressCNP",Kind=CardKinds.Void }).Text;
			foreach(string code in new[] { "Declined","OriginalUnknown","" }) {
				StringAssert.Contains(GetText(CardOutcome.Declined,code),STANDS,code);
				Assert.IsFalse(GetText(CardOutcome.Declined,code,isChargeOfTerminal:false).Contains(STANDS),code);
			}
			Assert.IsFalse(GetText(CardOutcome.Declined,"VoidTooLate").Contains(STANDS),"A refund gives it back then.");
			Assert.IsFalse(GetText("InDoubt","").Contains(STANDS),"Nobody knows whether it still stands.");
			StringAssert.Contains(GetText("InDoubt",""),"Check with the card company");
		}

		///<summary>Approved, and the payment is still being written: not at its end. Staff read that it was approved when the program stops waiting.</summary>
		[TestMethod]
		public void AnApprovalThatIsStillBeingWritten_IsNotAtItsEnd() {
			CardTransaction cardTransaction=new CardTransaction { State=CardOutcome.Approved,AccountState=CardTransactionCalls.AccountStateUnfinished,Source="XWeb",Kind=CardKinds.Void };
			Assert.IsFalse(CardServerCalls.IsAtEnd(cardTransaction));
			CardRun cardRun=CardTransactionCalls.Start(MakeVoid(),_kit.Yes);
			CardServerEnd cardServerEnd=CardServerCalls.MakeEnd(cardRun,cardTransaction);
			Assert.AreEqual(CardServerResult.Approved,cardServerEnd.Result);
			StringAssert.Contains(cardServerEnd.Text,"The charge was voided.");
			StringAssert.Contains(cardServerEnd.Text,"still being written");
			cardTransaction.AccountState="Written";
			Assert.IsTrue(CardServerCalls.IsAtEnd(cardTransaction));
		}
		#endregion The run

		///<summary>X-Web's void and return: the program's own call to X-Web is never made, and its row is the server's.</summary>
		[TestMethod]
		public void XWeb_RunByTheServer_IsNotAskedHere() {
			B.XWebResponse funcRun() => throw new AssertFailedException("X-Web must not be asked.");
			B.XWebResponse? xWebResponse=CardRunL.RunXWeb(null,MakeVoid(),funcRun);
			Assert.AreEqual(LedgerApiKit.NumberOfServer+" 50",xWebResponse!.TransactionID+" "+xWebResponse.Amount);
			Assert.AreEqual(1,_kit.GetPayments().Count);
			_kit.EndOfRun="Declined";
			_kit.ResultCode="VoidTooLate";
			Assert.IsNull(CardRunL.RunXWeb(null,MakeVoid(),funcRun));
			StringAssert.Contains(_listMessages.Single(),"with a refund");
			Assert.AreEqual(1,_kit.GetPayments().Count);
		}

		#region Removing a card
		[TestMethod]
		public void ACardAtPaySimple_IsRemovedByTheServer_AndStaysWhenPaySimpleSaysNo() {
			CreditCardSaves.FuncIsAtProcessorOverride=() => true;
			B.CreditCard creditCard=new B.CreditCard { CreditCardNum=41,PatNum=5,CCSource=B.CreditCardSource.PaySimple,PaySimpleToken="7300000001",CCNumberMasked="XXXXXXXXXXXX1111",Procedures="" };
			Assert.IsTrue(CreditCardSaves.CanDeleteAtProcessor(creditCard));
			foreach((B.CreditCardSource creditCardSource,string expected) in new[] { (B.CreditCardSource.XWeb,"True True"),(B.CreditCardSource.EdgeExpressRCM,"True True"),(B.CreditCardSource.PaySimpleACH,"True False"),
				(B.CreditCardSource.PayConnect,"False False"),(B.CreditCardSource.XServer,"False False"),(B.CreditCardSource.MeetInTheCloudTerminal,"False False") })
			{
				B.CreditCard creditCardOther=new B.CreditCard { CCSource=creditCardSource };
				Assert.AreEqual(expected,CreditCardSaves.CanDeleteAtProcessor(creditCardOther)+" "+CreditCardSaves.CanChangeAtProcessor(creditCardOther),creditCardSource+": removed, changed");
			}
			_kit.StoreCard(creditCard);
			foreach(string code in new[] { "processor_refused",CreditCardSaves.CodeProcessorUnclear,CreditCardSaves.CodeByWorkstation }) {
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,code,"PaySimple said no.");
				ApiException apiException=Assert.Throws<ApiException>(() => CreditCardSaves.DeleteAtProcessor(creditCard));
				Assert.AreEqual(code,apiException.Code);
				StringAssert.Contains(LedgerCalls.GetUserText(apiException),"PaySimple said no.");
				Assert.IsTrue(_kit.IsStored("creditcards",41));
			}
			_kit.TakeRequests();
			CreditCardSaves.DeleteAtProcessor(creditCard);
			Assert.AreEqual("DELETE /creditcards/41?AtProcessor=true",_kit.TakeRequests().Last());
			Assert.IsFalse(_kit.IsStored("creditcards",41));
		}
		#endregion Removing a card
	}
}
