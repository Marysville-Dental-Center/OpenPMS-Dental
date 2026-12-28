// SILENT-READS and MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2): before a patient's card is run, voided or refunded with the ledger saved through the OpenPMS API, the approvals that are on no
// payment are asked about, from the API and in the words that the program asks in without it. A stand-in for the API; no database and no card company. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CardApprovalRoutedTests {
		private const string PATH_OPEN="/cardtransactions/OpenApprovals";
		private const long PAT=5;
		private LedgerApiKit _kit=null!;
		private string _folder=null!;
		private readonly List<string> _listMessages=new List<string>();
		///<summary>The answers to the questions, in their order.</summary>
		private readonly Queue<DialogResult> _queueAnswers=new Queue<DialogResult>();
		private readonly List<string> _listOpened=new List<string>();
		private readonly List<long> _listSaved=new List<long>();
		private readonly List<string> _listSettled=new List<string>();
		private Func<string,JsonNode>? _funcSettle;
		private readonly CardListNames _cardListNames=new CardListNames();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.ServeCards();
			_kit.Api.Serve(ApiOperations.SettleCardTransaction,call => {
				string action=(string)call.Body["Action"]!;
				_listSettled.Add(action+" "+call.Values[0]);
				if(_funcSettle!=null) {
					return _funcSettle(action);
				}
				JsonObject jsonObject=Make(long.Parse(call.Values[0]));
				jsonObject["AccountState"]=action=="Write" ? "Written" : "Nothing";
				jsonObject["PayNum"]=action=="Write" ? 901 : (JsonNode?)null;
				return jsonObject;
			});
			_folder=Path.Combine(Path.GetTempPath(),"cardapprovals_"+Guid.NewGuid().ToString("N"));
			CardResultsKept.FolderOverride=_folder;
			CardRunL.FuncGetNameOverride=patNum => "Patient "+patNum;
			CardRunL.FuncShowOverride=(text,messageBoxButtons) => {
				_listMessages.Add(text);
				return messageBoxButtons==MessageBoxButtons.OK ? DialogResult.OK : _queueAnswers.Dequeue();
			};
			CardApprovalL.FuncShowCardTransactions=(owner,num) => _listOpened.Add("list "+num);
			CardApprovalL.FuncGetPossible=cardTransaction => CardListText.GetPossiblePayment(cardTransaction,_cardListNames);
			CardApprovalL.FuncSettle=(owner,cardTransaction) => _listOpened.Add("settle "+cardTransaction.CardTransactionNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			CardApprovalL.FuncShowCardTransactions=CardApprovalL.ShowCardTransactions;
			CardApprovalL.FuncSettle=CardApprovalL.ShowSettle;
			CardApprovalL.FuncGetPossible=CardApprovalL.GetPossible;
			CardRunL.FuncShowOverride=null;
			CardRunL.FuncGetNameOverride=null;
			CardResultsKept.FolderOverride=null;
			_kit.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,true);
			}
		}

		private static JsonObject Make(long cardTransactionNum,string kind="Sale",string source="PayConnect",string accountState="NeedsPerson",int day=20) {
			return new JsonObject { ["CardTransactionNum"]=cardTransactionNum,["Reference"]="OP"+cardTransactionNum,["Kind"]=kind,["Source"]=source,["State"]="Approved",["AccountState"]=accountState,
				["PatNum"]=PAT,["ClinicNum"]=3,["Amount"]=60,["AmountApproved"]=50.5,["TransactionID"]="R-"+cardTransactionNum,["ComputerName"]="WORKSTATION-1",["UserNum"]=7,
				["DateTimeStarted"]="2026-12-"+day+"T12:00:00Z",["DateTimeResult"]="2026-12-"+day+"T12:01:00Z",["PayNum"]=null };
		}

		private void SetOpen(params JsonObject[] arrayTransactions) {
			_kit.Api.Documents[PATH_OPEN]=new JsonObject { ["Items"]=new JsonArray(arrayTransactions) };
		}

		private bool Ask(params DialogResult[] arrayAnswers) {
			foreach(DialogResult dialogResult in arrayAnswers) {
				_queueAnswers.Enqueue(dialogResult);
			}
			bool isAllowed=CardApprovalL.AskOpenRouted(null,PAT,_listSaved.Add);
			Assert.AreEqual(0,_queueAnswers.Count,"Every question was asked.");
			return isAllowed;
		}

		[TestMethod]
		public void NoneOpen_TheCardIsRun_WithoutAQuestion() {
			SetOpen();
			Assert.IsTrue(Ask());
			Assert.AreEqual(0,_listMessages.Count);
			_kit.AssertRequests("GET "+PATH_OPEN+"?PatNum="+PAT);
		}

		///<summary>The API's approval and the same one of the Audit Trail are asked about in the same words, for every company and kind.</summary>
		[TestMethod]
		public void TheQuestion_IsTheSame_WithTheApiAndWithout() {
			int count=0;
			foreach((string kind,string kindApproval) in new[] { ("Sale",CardApproval.KindSale),("Force",CardApproval.KindSale),("DebitSale",CardApproval.KindSale),("Refund",CardApproval.KindRefund),
				("Void",CardApproval.KindVoid) })
			{
				foreach(B.CreditCardSource source in new[] { B.CreditCardSource.PayConnect,B.CreditCardSource.PaySimple,B.CreditCardSource.PaySimpleACH,B.CreditCardSource.XServer,B.CreditCardSource.XWeb,
					B.CreditCardSource.EdgeExpressRCM,B.CreditCardSource.EdgeExpressCNP,B.CreditCardSource.MeetInTheCloudTerminal })
				{
					_listMessages.Clear();
					SetOpen(Make(41,kind,source.ToString()));
					Assert.IsFalse(Ask(DialogResult.Cancel));
					DateTime dateTime=PracticeClock.FromApi(new DateTimeOffset(2026,12,20,12,1,0,TimeSpan.Zero));
					CardApproval cardApprovalOfTrail=CardApproval.FindOpen(PAT,new[] { (dateTime,new CardApproval(source,kindApproval,50.5m,"R-41",PAT,22).GetLogText(),22L) },new List<B.Payment>()).Single();
					_queueAnswers.Enqueue(DialogResult.Cancel);
					Assert.IsFalse(CardApprovalL.Ask(null,PAT,new List<CardApproval> { cardApprovalOfTrail },x => throw new InvalidOperationException()));
					Assert.AreEqual(2,_listMessages.Count);
					Assert.AreEqual(_listMessages[1],_listMessages[0],kind+" "+source);
					StringAssert.Contains(_listMessages[0],"R-41");
					count++;
				}
			}
			Assert.AreEqual(40,count);
			Assert.AreEqual(0,_listSettled.Count,"Cancel settles nothing.");
		}

		[TestMethod]
		public void Yes_HasThePaymentWritten_AndRunsNoCard() {
			SetOpen(Make(42),Make(41,day:18));
			Assert.IsFalse(Ask(DialogResult.Yes));
			CollectionAssert.AreEqual(new[] { "Write 41" },_listSettled,"The oldest first, and one at a time.");
			CollectionAssert.AreEqual(new[] { 901L },_listSaved);
			Assert.AreEqual("It is on the account now, as a payment of its own. No card was run.",_listMessages.Last());
		}

		[TestMethod]
		public void No_IsTakenCareOf_AndTheCardIsRunWhenNoneIsLeft() {
			SetOpen(Make(42),Make(41,day:18));
			Assert.IsTrue(Ask(DialogResult.No,DialogResult.No));
			CollectionAssert.AreEqual(new[] { "NoPayment 41","NoPayment 42" },_listSettled);
			Assert.AreEqual(2,_listMessages.Count);
			_listSettled.Clear();
			Assert.IsFalse(Ask(DialogResult.No,DialogResult.Cancel));
			CollectionAssert.AreEqual(new[] { "NoPayment 41" },_listSettled);
		}

		///<summary>It can't be settled so, for example because what the payment was for is no longer kept: the list is read and asked about once more, then no card is run, and staff are led to Card
		///Transactions.</summary>
		[TestMethod]
		[DataRow(DialogResult.Yes,"Write 41")]
		[DataRow(DialogResult.No,"NoPayment 41")]
		public void ARefusedAnswer_RunsNoCard_AndLeadsToTheList(DialogResult dialogResult,string settled) {
			SetOpen(Make(41));
			_funcSettle=action => throw new FakeSetupListsApi.Refusal(409,"card_transaction_state","The card transaction can't be settled so.");
			Assert.IsFalse(Ask(dialogResult,dialogResult,DialogResult.Yes));
			CollectionAssert.AreEqual(new[] { settled,settled },_listSettled);
			StringAssert.EndsWith(_listMessages[1],"What is still open is read again now.");
			StringAssert.EndsWith(_listMessages.Last(),"No card was run. Open Card Transactions to look at it?");
			CollectionAssert.AreEqual(new[] { "list 41" },_listOpened);
			Assert.AreEqual(0,_listSaved.Count);
		}

		///<summary>Somebody else gave another answer meanwhile: that is said, and only what is still open is asked about.</summary>
		[TestMethod]
		public void AnsweredByAnotherComputer_TheListIsReadAgain() {
			SetOpen(Make(42),Make(41,day:18));
			_funcSettle=action => {
				_funcSettle=null;
				SetOpen(Make(42));
				throw new FakeSetupListsApi.Refusal(409,"card_transaction_state","The card transaction can't be settled so.");
			};
			Assert.IsTrue(Ask(DialogResult.Yes,DialogResult.No));
			CollectionAssert.AreEqual(new[] { "Write 41","NoPayment 42" },_listSettled);
			Assert.AreEqual(3,_listMessages.Count);
			Assert.AreEqual(0,_listOpened.Count+_listSaved.Count);
		}

		///<summary>The account may have the payment already: never a second one without that question. The company's number in a payment typed by hand counts whatever its amount, so both amounts are
		///named when they differ; that of a refund is negative on the account.</summary>
		[TestMethod]
		[DataRow("Sale",50.5,"")]
		[DataRow("Refund",-50.5,"")]
		[DataRow("Sale",60.0,"The amounts differ. Approved: $50.50. On the account: $60.00.")]
		public void APaymentThatMayBeIt_IsAskedAboutInTheSettleWindow(string kind,double amount,string textDiffers) {
			_cardListNames.DictPayments[77]=(new DateTime(2026,12,21),amount);
			JsonObject jsonObject=Make(41,kind);
			jsonObject["PossiblePayNum"]=77;
			SetOpen(jsonObject);
			Assert.IsFalse(Ask(DialogResult.Yes));
			CollectionAssert.AreEqual(new[] { "settle 41" },_listOpened);
			Assert.AreEqual(0,_listSettled.Count);
			StringAssert.Contains(_listMessages.Single(),"A payment on the account may be this one already: ");
			Assert.IsFalse(_listMessages.Single().Contains("No payment of this patient has this number"));
			if(textDiffers=="") {
				Assert.IsFalse(_listMessages.Single().Contains("differ"));
			}
			else {
				StringAssert.Contains(_listMessages.Single(),textDiffers);
			}
			Assert.IsTrue(Ask(DialogResult.No));
			CollectionAssert.AreEqual(new[] { "NoPayment 41" },_listSettled);
		}

		[TestMethod]
		public void OneThatIsBeingWritten_IsWaitedFor() {
			SetOpen(Make(41,accountState:"Unfinished"));
			Assert.IsFalse(Ask(DialogResult.No));
			StringAssert.Contains(_listMessages.Single(),"The server is putting it on the account. No card is run now: try again in a minute.");
			Assert.AreEqual(0,_listSettled.Count+_listOpened.Count);
		}

		///<summary>As the Audit Trail's list has it: a charge that was voided since is asked about no more.</summary>
		[TestMethod]
		public void AChargeThatWasVoided_IsNotAskedAbout() {
			JsonObject jsonObject=Make(41);
			jsonObject["VoidedByTransactionNum"]=43;
			SetOpen(jsonObject);
			Assert.IsTrue(Ask());
			Assert.AreEqual(0,_listMessages.Count);
		}

		///<summary>No answer is never taken for none.</summary>
		[TestMethod]
		public void TheApiCantSay_NoCardIsRun() {
			_kit.Api.Documents.Remove(PATH_OPEN);
			Assert.IsFalse(Ask());
			StringAssert.StartsWith(_listMessages.Single(),"The card was not run: the OpenPMS API could not be asked whether an approved card transaction of this patient still has no payment. Try again.");
		}

		///<summary>Every way to run, void or refund a patient's card from a window asks, with the ledger's saves on or off.</summary>
		[TestMethod]
		public void EveryWayToRunACard_Asks() {
			string root=ApiAreaTests.FindRepoRoot();
			string read(string path) => File.ReadAllText(Path.Combine(root,"OpenPmsDental",path)).Replace("\r","");
			StringAssert.Contains(read("Forms/FormPayment.Approval.cs"),"if(LedgerCalls.IsOn()) {//an approval of this window that the API does not have yet: StartCard\n\t\t\t\treturn CardApprovalL.AskOpenRouted(");
			StringAssert.Contains(read("Forms/FormPayment.cs"),"if(!CardApprovalL.AskOpenGivenBack(this,_payment.PatNum)) {");
			string portal=read("Logic/PortalPaymentL.cs");
			StringAssert.Contains(portal,"if(CardApprovalL.AskOpenGivenBack(owner,patNum) && VoidXWebRouted(");
			StringAssert.Contains(portal,"if(CardApprovalL.AskOpenGivenBack(owner,patNum) && formXWeb.ShowDialog()==DialogResult.OK) {");
			StringAssert.Contains(read("Logic/CardApprovalL.cs"),"public static bool AskOpenGivenBack(Form owner,long patNum) {\n\t\t\tif(LedgerCalls.IsOn()) {\n\t\t\t\treturn AskOpenRouted(owner,patNum);");
		}
	}
}
