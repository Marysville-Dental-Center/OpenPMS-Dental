// MA-ROUTE-LEDGER (docs/specs/card-transactions-window.md): what Card Transactions lists and says, and what Settle sends, without a window, against the fake API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Workflow;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.LedgerApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CardListTests {
		private LedgerApiKit _kit=null!;
		private string _folder=null!;
		private static readonly CardListNames _names=new CardListNames { FuncGetUser=x => "Front"+x,FuncGetClinic=x => "Clinic "+x,ComputerName="DESK-1" };

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayments();
			_kit.ServeCards();
			_folder=Path.Combine(Path.GetTempPath(),"cardlist_"+Guid.NewGuid().ToString("N"));
			CardResultsKept.FolderOverride=_folder;
			_names.DictPatients[5]="Example, Pat";
			_names.DictPayments[71]=(new DateTime(2026,12,24),50);
			_names.DictAdjustments[15]="12/24/2026, Refund, $-50.00";
		}

		[TestCleanup]
		public void TestCleanup() {
			CardResultsKept.FolderOverride=null;
			_kit.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,true);
			}
		}

		private static JsonObject MakeJson(long num,string state,string accountState="Nothing",string kind="Sale",params string[] arrayReasons) {
			return new JsonObject { ["CardTransactionNum"]=num,["Reference"]="OP"+num,["Kind"]=kind,["Source"]="PayConnect",["ClinicNum"]=3,["PatNum"]=5,["Amount"]=50,["State"]=state,["AccountState"]=accountState,
				["UserNum"]=1,["DateTimeStarted"]="2026-12-24T14:41:00-08:00",["ComputerName"]="DESK-2",["TerminalID"]="T-1",["CardLast4"]="1111",["CardBrand"]="Visa",
				["ActionReasons"]=new JsonArray(arrayReasons.Select(x => (JsonNode?)x).ToArray()) };
		}

		private static CardRow MakeRow(JsonObject jsonObject) {
			return new CardRow(System.Text.Json.JsonSerializer.Deserialize<CardTransaction>(jsonObject.ToJsonString())!);
		}

		private void ServeList(params JsonObject[] arrayTransactions) {
			_kit.Api.Documents["/cardtransactions"]=new JsonObject { ["Items"]=new JsonArray(arrayTransactions),["ActionCount"]=arrayTransactions.Count(x => x["ActionReasons"]!.AsArray().Count>0) };
		}

		#region The words
		///<summary>Each state as staff read it, whether it is yellow, and the first sentence of the box.</summary>
		[TestMethod]
		[DataRow("Prepared","Nothing","Sale","","Not sent yet",false,"The card company was not asked yet.")]
		[DataRow("Sent","Nothing","Sale","","Waiting for the answer",false,"The card company was asked, and its answer is not here yet.")]
		[DataRow("Approved","Written","Sale","","Approved",false,"The card was charged.")]
		[DataRow("Approved","Unfinished","Sale","","Approved, being recorded",false,"The card was charged.")]
		[DataRow("Approved","Unfinished","Sale","Unfinished","Approved, recorded in part",true,"It is on the account in part only, and the server can't go on, because somebody has changed the account since.")]
		[DataRow("Approved","NeedsPerson","Refund","NeedsPerson","Approved, not on account",true,"The money was given back to the card. That is not on the account.")]
		[DataRow("Approved","Nothing","Authorize","","On hold",false,"The amount is held on the card.")]
		[DataRow("Approved","PaymentDeleted","Sale","","Approved, payment deleted",false,"The card was charged.")]
		[DataRow("Approved","Written","Sale","SecondCharge","Approved, to check",true,"The card was charged twice for one payment.")]
		[DataRow("Approved","Written","Sale","AccountingEntry","Approved, to check",true,"Its accounting transaction could not be made.")]
		[DataRow("Approved","Written","Sale","SomethingNew","Approved, to check",true,"Somebody has to look at this card transaction and at the patient's account.")]
		[DataRow("Declined","Nothing","Sale","","Declined",false,"The card company declined this.")]
		[DataRow("NotSent","Nothing","Sale","","Not sent",false,"The card company was never asked.")]
		[DataRow("InDoubt","Nothing","Sale","InDoubt","Not known",true,"Nobody knows whether this card was charged.")]
		[DataRow("InDoubt","Nothing","Void","InDoubt","Not known",true,"Nobody knows whether the charge was voided.")]
		[DataRow("NotCharged","Nothing","Sale","","Not charged",false,"The card was not charged.")]
		public void EveryState_InWords(string state,string accountState,string kind,string reason,string status,bool isMarked,string first) {
			CardRow cardRow=MakeRow(MakeJson(12,state,accountState,kind,reason=="" ? Array.Empty<string>() : new[] { reason }));
			Assert.AreEqual(status,CardListText.GetStatus(cardRow));
			Assert.AreEqual(isMarked,cardRow.IsMarked);
			Assert.AreEqual(isMarked,cardRow.IsToSettle);
			CardRowText cardRowText=CardListText.GetBox(cardRow,_names);
			Assert.AreEqual(first,cardRowText.First);
			Assert.IsTrue(cardRowText.ListLines.All(x => x!=""),"No empty line.");
			Assert.AreEqual(isMarked ? (reason=="InDoubt" ? CardSettleKind.NotKnown : reason=="NeedsPerson" ? CardSettleKind.NotOnAccount : reason=="Unfinished" ? CardSettleKind.InPart : CardSettleKind.ToCheck)
				: CardSettleKind.None,new CardSettle(cardRow,_names).Kind);
		}

		[TestMethod]
		public void TheCells_NameRecordsAsStaffKnowThem() {
			JsonObject jsonObject=MakeJson(12,"Approved","Written","Refund");
			jsonObject["AmountApproved"]=45;
			jsonObject["PayNum"]=71;
			CardRow cardRow=MakeRow(jsonObject);
			Assert.AreEqual("Example, Pat|-45.00|Refund|PayConnect|Visa 1111|Front1|DESK-2|Clinic 3|"+new DateTime(2026,12,24).ToShortDateString()+", 50.00",string.Join("|",CardListText.GetPatient(cardRow,_names),
				CardListText.GetAmount(cardRow),CardListText.GetTypeName(cardRow),CardListText.GetCompanyName(cardRow),CardListText.GetCard(cardRow),CardListText.GetWho(cardRow,_names),
				CardListText.GetComputer(cardRow,_names),CardListText.GetClinic(cardRow,_names),CardListText.GetPayment(cardRow,_names)));
			jsonObject["PayNum"]=99;
			jsonObject["ComputerName"]="desk-1";
			jsonObject["PatNum"]=null;
			jsonObject["ClaimPaymentCarrier"]="Example Dental Plan";
			cardRow=MakeRow(jsonObject);
			Assert.AreEqual("Deleted",CardListText.GetPayment(cardRow,_names));
			Assert.AreEqual("desk-1 (this)",CardListText.GetComputer(cardRow,_names));
			Assert.AreEqual("Example Dental Plan (insurer)",CardListText.GetPatient(cardRow,_names));
		}

		///<summary>What to look for at the card company, by every number it may show; and which computer may have the answer.</summary>
		[TestMethod]
		public void OneThatNobodyKnows_SaysWhereToLook() {
			JsonObject jsonObject=MakeJson(12,"InDoubt","Nothing","Sale","InDoubt");
			jsonObject["ProcessorReference"]="INV-7";
			string text=CardListText.GetBox(MakeRow(jsonObject),_names).ToString();
			foreach(string part in new[] { "Look for it at PayConnect: "+50m.ToString("c"),"terminal T-1","card ending 1111","order number INV-7","DESK-2" }) {
				StringAssert.Contains(text,part);
			}
			jsonObject["ComputerName"]="DESK-1";
			Assert.IsFalse(CardListText.GetBox(MakeRow(jsonObject),_names).ToString().Contains("If this computer is on"),"It is this one.");
		}

		///<summary>A part that could not go where it was meant to is a note in the box, whether or not there is something to settle.</summary>
		[TestMethod]
		public void APartThatBecameAPrepayment_IsInTheBox() {
			foreach(string reason in new[] { "","AccountingEntry" }) {
				JsonObject jsonObject=MakeJson(12,"Approved","Written","Sale",reason=="" ? Array.Empty<string>() : new[] { reason });
				jsonObject["UnallocatedSplits"]=new JsonArray(new JsonObject { ["PatNum"]=5,["SplitAmt"]=40,["AdjNum"]=15 });
				CardRow cardRow=MakeRow(jsonObject);
				Assert.AreEqual(reason!="",cardRow.IsToSettle);
				Assert.AreEqual("The payment is recorded, but "+40m.ToString("c")+" could not go to its adjustment any more: it is a prepayment now.",CardListText.GetBox(cardRow,_names).ListLines.Last());
			}
		}

		///<summary>Several reasons at once are all named, the kept adjustments by their day, type and amount.</summary>
		[TestMethod]
		public void WhatHasToBeDone_NamesEveryReason() {
			JsonObject jsonObject=MakeJson(12,"Approved","Written","Void","RefundAdjustments","AccountingEntry");
			jsonObject["KeptAdjNums"]=new JsonArray(15,16);
			jsonObject["AccountingSkipReason"]="Locked";
			List<string> listToDo=CardListText.GetToDo(MakeRow(jsonObject),_names);
			CollectionAssert.AreEqual(new[] { "Its accounting transaction could not be made. The day is locked in Accounting.","Make it by hand in Accounting.",
				"The refund was voided, and these adjustments that were made with it are still on the account. Delete them if the work is not refunded:","12/24/2026, Refund, $-50.00" },listToDo);
		}
		#endregion The words

		#region The list
		[TestMethod]
		public void Read_SendsTheFilters() {
			ServeList();
			CardListReader.Read(new CardListFilter { IsToSettle=true,PatNum=5,Status=CardStatusFilter.Declined,DateFrom=new DateTime(2026,12,1),DateTo=new DateTime(2026,12,2) });
			CardListReader.Read(new CardListFilter { ListClinicNums=new List<long> { 0,3 },Company=CardCompany.GlobalPaymentsV1,Status=CardStatusFilter.NotOnAccount,DateFrom=new DateTime(2026,12,1),
				DateTo=new DateTime(2026,12,2) });
			Assert.AreEqual(0,CardListReader.ReadCountToSettle());
			CollectionAssert.AreEqual(new[] { "GET /cardtransactions?Limit=1000&NeedsAction=true&PatNum=5",
				"GET /cardtransactions?Limit=1000&AccountState=NeedsPerson&DateFrom=2026-12-01&DateTo=2026-12-02&ClinicNums=0,3&Sources=EdgeExpressRCM,EdgeExpressCNP",
				"GET /cardtransactions?Limit=0&NeedsAction=true" },_kit.TakeRequests().Select(x => Uri.UnescapeDataString(x)).ToArray());
		}

		///<summary>Recurring charges that nobody knows are of their own kind and stand among the others by their time; one is settled at its own place.</summary>
		[TestMethod]
		public void RecurringChargesInDoubt_AreListed_AndSettled() {
			ServeList(MakeJson(12,"InDoubt","Nothing","Sale","InDoubt"));
			_kit.Api.Documents["/cardtransactions"]["RecurringChargesInDoubt"]=new JsonArray(new JsonObject { ["RecurringChargeNum"]=901,["CreditCardNum"]=8,["PatNum"]=5,["ClinicNum"]=3,["Source"]="PaySimple",
				["Reference"]="RC901",["ChargeAmt"]=85,["DateTimeCharge"]="2026-12-24T21:00:00-08:00" });
			_kit.Api.Documents["/cardtransactions"]["ActionCount"]=2;
			CardListRead cardListRead=CardListReader.Read(new CardListFilter { IsToSettle=true });
			Assert.AreEqual(2,cardListRead.CountToSettle);
			CollectionAssert.AreEqual(new[] { (CardRowKind.Recurring,901L),(CardRowKind.Transaction,12L) },cardListRead.ListRows.Select(x => x.Key).ToArray());
			CardRow cardRow=cardListRead.ListRows[0];
			Assert.AreEqual("Not known|85.00|Recurring|PaySimple",CardListText.GetStatus(cardRow)+"|"+CardListText.GetAmount(cardRow)+"|"+CardListText.GetTypeName(cardRow)+"|"+CardListText.GetCompanyName(cardRow));
			StringAssert.Contains(CardListText.GetBox(cardRow,_names).ToString(),"order number RC901");
			_kit.TakeRequests();
			_kit.Api.Serve(ApiOperations.ResolveRecurringChargeInDoubt,call => new JsonObject { ["RecurringChargeNum"]=901,["CreditCardNum"]=8,["PatNum"]=5,["Reference"]="RC901",["ChargeStatus"]="ChargeFailed",
				["DateNextDue"]=(string?)call.Body["Outcome"]=="Charged" ? null : DateTime.Today.ToString("yyyy-MM-dd") });
			CardSettle cardSettle=new CardSettle(cardRow,_names);
			Assert.IsTrue(cardSettle.HasNumber);
			Assert.IsFalse(cardSettle.HasAmount,"It has one.");
			cardSettle.SendAnswer2();
			AssertJson("{'Outcome':'NotCharged'}",_kit.GetBody());
			Assert.AreEqual("The card is due today: the next run of the recurring charges charges it.",cardSettle.Said);
			cardSettle.SendAnswer1("TX-1",null,0,null);
			AssertJson("{'Outcome':'Charged','TransactionId':'TX-1'}",_kit.GetBody());
			Assert.AreEqual("",cardSettle.Said);
			_kit.AssertRequests("POST /workflow/billingcharges/recurringcharges/901/Resolve","POST /workflow/billingcharges/recurringcharges/901/Resolve");
			StringAssert.Contains(CardSettle.GetNextDue(null),"not due again");
		}

		///<summary>What the API kept of the charge can't be read: a clinic of 0 is one that nobody knows, so it isn't called none, and the amount and time are said to be right. Without the mark 0 is none.</summary>
		[TestMethod]
		public void ARecurringChargeWhoseDetailsCannotBeRead_SaysSo() {
			CardListNames cardListNames=new CardListNames { FuncGetClinic=x => x==0 ? "Unassigned" : "Clinic "+x };
			CardRow make(bool? isUnreadable,long clinicNum,string? source) => new CardRow(new RecurringChargeInDoubt { RecurringChargeNum=901,CreditCardNum=8,PatNum=5,ClinicNum=clinicNum,Source=source,ChargeAmt=85,
				DateTimeCharge=new DateTimeOffset(new DateTime(2026,12,24,21,0,0)),DetailsUnreadable=isUnreadable });
			CardRow cardRow=make(true,0,null);
			Assert.AreEqual("Not known|Not known|85.00",CardListText.GetClinic(cardRow,cardListNames)+"|"+CardListText.GetCompanyCell(cardRow)+"|"+CardListText.GetAmount(cardRow));
			string text=CardListText.GetBox(cardRow,cardListNames).ToString();
			StringAssert.Contains(text,"can't read the details that it kept of this charge any more. The amount and the time are right.");
			StringAssert.Contains(text,"Look for it at the card company: "+85m.ToString("c"));
			Assert.IsTrue(new CardSettle(cardRow,cardListNames).GetFacts().Exists(x => x.label=="Details"));
			Assert.AreEqual("Clinic 3|PaySimple",CardListText.GetClinic(make(true,3,"PaySimple"),cardListNames)+"|"+CardListText.GetCompanyCell(make(true,3,"PaySimple")),"What can be read is shown.");
			foreach(bool? isUnreadable in new bool?[] { null,false }) {
				cardRow=make(isUnreadable,0,"PaySimple");
				Assert.AreEqual("Unassigned",CardListText.GetClinic(cardRow,cardListNames));
				Assert.IsFalse(CardListText.GetBox(cardRow,cardListNames).ToString().Contains("details"));
				Assert.IsFalse(new CardSettle(cardRow,cardListNames).GetFacts().Exists(x => x.label=="Details"));
			}
		}

		///<summary>Moved to another clinic or deleted since the list was read: said in words, and the window closes, so that the list is read again. Only for this operation's 404.</summary>
		[TestMethod]
		public void ARecurringChargeThatIsGone_IsSaid() {
			CardRow cardRow=new CardRow(new RecurringChargeInDoubt { RecurringChargeNum=901,CreditCardNum=8,PatNum=5,ClinicNum=3,Source="PaySimple",ChargeAmt=85,DateTimeCharge=DateTimeOffset.Now });
			_kit.Api.Serve(ApiOperations.ResolveRecurringChargeInDoubt,call => throw new FakeSetupListsApi.Refusal(404,"not_found","Not found"));
			CardSettle cardSettle=new CardSettle(cardRow,_names);
			foreach(Action action in new Action[] { () => cardSettle.SendAnswer1("TX-1",null,0,null),() => cardSettle.SendAnswer2() }) {
				action();
				StringAssert.StartsWith(cardSettle.Said,"This charge isn't in your clinics any more");
			}
			_kit.Api.Serve(ApiOperations.ResolveRecurringChargeInDoubt,call => throw new FakeSetupListsApi.Refusal(409,"card_busy","A run holds the card."));
			Assert.Throws<ApiException>(() => cardSettle.SendAnswer2());
		}

		///<summary>The portal's payments are the program's own rows; one that the API has too, a web page at the desk, is listed once.</summary>
		[TestMethod]
		public void ThePortalsPayments_AreListedWithAll_Once() {
			JsonObject jsonObject=MakeJson(12,"Approved","Written");
			jsonObject["PayNum"]=71;
			ServeList(jsonObject);
			DataTable table=new DataTable();
			foreach(string column in new[] { "Patient","DateTUpdate","TransactionID","MaskedAcctNum","ExpDate","Amount","PaymentNum","TransactionStatus","doesPaymentExist","Clinic","PatNum","ResponseNum","Alias","isXWeb" }) {
				table.Columns.Add(column);
			}
			table.Rows.Add("Example, Pat","2026-12-24 08:00:00","X1","XXXXXXXXXXXX2222","12/30","20","71","1","1","North","5","1","","1");
			table.Rows.Add("Sample, Jordan","2026-12-24 09:00:00","P2","XXXXXXXXXXXX4444","12/30","30","72","SALE","1","North","6","2","","0");
			CardListFilter cardListFilter=new CardListFilter { DateFrom=new DateTime(2026,12,24),DateTo=new DateTime(2026,12,24) };
			CardRow cardRow=CardListReader.Read(cardListFilter,() => table).ListRows.Single(x => x.Kind==CardRowKind.Portal);
			Assert.AreEqual("Sample, Jordan|30.00|Portal|PayConnect|4444|North|Approved",string.Join("|",CardListText.GetPatient(cardRow,_names),CardListText.GetAmount(cardRow),CardListText.GetTypeName(cardRow),
				CardListText.GetCompanyName(cardRow),CardListText.GetCard(cardRow),CardListText.GetClinic(cardRow,_names),CardListText.GetStatus(cardRow)));
			Assert.AreEqual(72,cardRow.PayNum);
			cardListFilter.Company=CardCompany.PaySimple;
			Assert.AreEqual(0,CardListReader.Read(cardListFilter,() => table).ListRows.Count(x => x.Kind==CardRowKind.Portal));
			Assert.AreEqual(0,CardListReader.Read(new CardListFilter { IsToSettle=true },() => throw new InvalidOperationException()).ListRows.Count(x => x.Kind==CardRowKind.Portal));
		}
		#endregion The list

		#region Settle
		///<summary>What each answer sends.</summary>
		[TestMethod]
		public void Settle_SendsWhatWasAnswered() {
			void assertSent(string state,string accountState,string kind,string reason,Action<CardSettle> action,string expected) {
				JsonObject jsonObject=MakeJson(12,state,accountState,kind,reason);
				_kit.Api.Documents["/cardtransactions/12"]=jsonObject;
				_kit.TakeRequests();
				action(new CardSettle(MakeRow(jsonObject.DeepClone().AsObject()),_names));
				AssertJson(expected,_kit.GetBody());
				_kit.AssertRequests("POST /cardtransactions/12/Settle");
			}
			assertSent("InDoubt","Nothing","Sale","InDoubt",x => x.SendAnswer1("R-1",50,0,_kit.Yes),"{'Action':'Charged','TransactionID':'R-1','Amount':50}");
			assertSent("InDoubt","Nothing","Sale","InDoubt",x => x.SendAnswer1("R-1",50,71,_kit.Yes),"{'Action':'Charged','TransactionID':'R-1','Amount':50,'PayNum':71}");
			assertSent("InDoubt","Nothing","Refund","InDoubt",x => x.SendAnswer2(),"{'Action':'NotCharged'}");
			assertSent("InDoubt","Nothing","SaveCard","InDoubt",x => x.SendAnswer1("",null,0,null),"{'Action':'NotCharged'}");
			assertSent("Approved","NeedsPerson","Sale","NeedsPerson",x => x.SendAnswer1("",null,71,_kit.Yes),"{'Action':'Link','PayNum':71}");
			assertSent("Approved","NeedsPerson","Sale","NeedsPerson",x => x.SendAnswer2(),"{'Action':'Write'}");
			assertSent("Approved","Written","Sale","LateApproval",x => x.SendAnswer1("",null,0,null),"{'Action':'Close'}");
		}

		///<summary>An account that was written in part is put right by hand; then the ledger save that can't go on is closed, not the transaction.</summary>
		[TestMethod]
		public void Settle_AnAccountInPart_ClosesTheLedgerSave() {
			JsonObject jsonObject=MakeJson(12,"Approved","Unfinished","Sale","Unfinished");
			jsonObject["LedgerSaveNum"]=33;
			_kit.Api.Serve(ApiOperations.SettleLedgerSave,call => new JsonObject { ["LedgerSaveNum"]=33,["Operation"]="recordCardTransactionResult",["State"]="Closed",["UserNum"]=1,
				["DateTimeStarted"]="2026-12-24T14:41:00-08:00",["PatNums"]=new JsonArray(5),["StepsDone"]=new JsonArray(),["StepsMissing"]=new JsonArray(),["Resources"]=new JsonArray() });
			new CardSettle(MakeRow(jsonObject),_names).SendAnswer1("",null,0,null);
			AssertJson("{'Action':'Close'}",_kit.GetBody());
			_kit.AssertRequests("POST /ledgersaves/33/Settle");
		}

		///<summary>Of the patient's payments those of this amount, the API's own guess first, then the nearest in time; not one that has a card transaction.</summary>
		[TestMethod]
		public void Settle_OffersThePaymentsItMayBe() {
			B.Payment make(long num,int day,double amount) => new B.Payment { PayNum=num,PayDate=new DateTime(2026,12,day),PayAmt=amount };
			B.Payment[] arrayPayments={ make(1,1,50),make(2,23,50),make(3,24,50),make(4,24,-50),make(5,24,40),make(6,2,55) };
			JsonObject jsonObject=MakeJson(12,"Approved","NeedsPerson","Sale","NeedsPerson");
			CollectionAssert.AreEqual(new long[] { 2,1 },new CardSettle(MakeRow(jsonObject),_names).ChoosePayments(arrayPayments,new HashSet<long> { 3 }).Select(x => x.PayNum).ToArray());
			jsonObject["PossiblePayNum"]=6;
			CollectionAssert.AreEqual(new long[] { 6,3,2,1 },new CardSettle(MakeRow(jsonObject),_names).ChoosePayments(arrayPayments,new HashSet<long>()).Select(x => x.PayNum).ToArray());
			jsonObject["PossiblePayNum"]=null;
			jsonObject["Kind"]="Refund";
			CollectionAssert.AreEqual(new long[] { 4 },new CardSettle(MakeRow(jsonObject),_names).ChoosePayments(arrayPayments,new HashSet<long>()).Select(x => x.PayNum).ToArray());
		}

		///<summary>Every question has its words, and only "not charged" and the last record of an answer are asked once more.</summary>
		[TestMethod]
		public void Settle_EveryQuestionHasItsWords() {
			foreach(string kind in new[] { "Sale","DebitSale","Force","Authorize","Refund","Void","Adjust","SaveCard" }) {
				CardSettle cardSettle=new CardSettle(MakeRow(MakeJson(12,"InDoubt","Nothing",kind,"InDoubt")),_names);
				Assert.AreNotEqual("",cardSettle.GetQuestion(),kind);
				Assert.IsTrue(cardSettle.GetFacts().Any(x => x.text=="Example, Pat"),kind);
				Assert.AreEqual(kind=="SaveCard",cardSettle.GetAnswer2()==null,kind);
				Assert.AreEqual(kind=="SaveCard",cardSettle.GetAskAgain()=="",kind);
			}
			Assert.AreEqual("Was the money given back? Look it up first at PayConnect.",new CardSettle(MakeRow(MakeJson(12,"InDoubt","Nothing","Refund","InDoubt")),_names).GetQuestion());
			Assert.AreEqual("",new CardSettle(MakeRow(MakeJson(12,"Approved","NeedsPerson","Sale","NeedsPerson")),_names).GetAskAgain());
		}
		#endregion Settle

		#region This computer's answers
		private CardRun KeepOne(string result,string codeRefused="") {
			_kit.Api.Documents.Remove("/cardtransactions/12");
			CardStart cardStart=new CardStart(CardKinds.Sale,B.CreditCardSource.PayConnect,3,50) { PatNum=5 };
			CardRun cardRun=new CardRun(cardStart,12,"OP12","");
			CardResultsKept.Keep(cardRun,new CardOutcome(result) { TransactionID="R-1001",Amount=50 });
			if(codeRefused!="") {
				_kit.Api.RefusalNext=ProceduresApiKit.Refused(422,codeRefused,"There is no such card transaction.");
				CardResultsKept.SendAll();
			}
			_kit.TakeRequests();
			return cardRun;
		}

		///<summary>The answer is known here: the row says so in place of Not known, and nobody can say that the card was not charged.</summary>
		[TestMethod]
		public void AnAnswerKeptHere_IsNoQuestion() {
			KeepOne(CardOutcome.Approved);
			ServeList(MakeJson(12,"InDoubt","Nothing","Sale","InDoubt"));
			CardRow cardRow=CardListReader.Read(new CardListFilter { IsToSettle=true }).ListRows.Single();
			Assert.AreEqual("Approved, kept here",CardListText.GetStatus(cardRow));
			Assert.IsTrue(cardRow.IsMarked);
			Assert.AreEqual(CardSettleKind.None,new CardSettle(cardRow,_names).Kind);
			ServeList();
			CardListRead cardListRead=CardListReader.Read(new CardListFilter { IsToSettle=true });
			Assert.AreEqual((CardRowKind.Transaction,12L),cardListRead.ListRows.Single().Key,"Also when the API lists none.");
			Assert.AreEqual(1,cardListRead.CountToSettle,"The tab's number is that of its rows.");
			Assert.AreEqual(1,CardListReader.ReadKept().ListRows.Count,"And when it can't be reached.");
			ServeList(MakeJson(12,"Approved","Written"));
			Assert.AreEqual("Approved",CardListText.GetStatus(CardListReader.Read(new CardListFilter()).ListRows.Single()),"The API has an answer.");
		}

		///<summary>One that the API refused for good is the first to settle, with the reason: sent again, or taken off once somebody has entered it by hand.</summary>
		[TestMethod]
		public void AnAnswerThatTheServerRefused_IsSettledHere() {
			KeepOne(CardOutcome.Approved,"card_transaction_unknown");
			ServeList();
			CardListRead cardListRead=CardListReader.Read(new CardListFilter { IsToSettle=true });
			Assert.AreEqual(1,cardListRead.CountToSettle);
			CardRow cardRow=cardListRead.ListRows.Single();
			Assert.AreEqual("Approved, refused by the server",CardListText.GetStatus(cardRow));
			StringAssert.Contains(CardListText.GetBox(cardRow,_names).ToString(),"There is no such card transaction.");
			CardSettle cardSettle=new CardSettle(cardRow,_names);
			Assert.AreEqual(CardSettleKind.Refused,cardSettle.Kind);
			StringAssert.Contains(cardSettle.GetAskAgain(),"number R-1001");
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(422,"card_transaction_unknown","Still none.");
			cardSettle.SendAnswer1("",null,0,null);
			Assert.AreEqual("The server doesn't take it: Still none.",cardSettle.Said);
			Assert.IsTrue(CardResultsKept.GetKept().Single().IsRefused);
			_kit.Api.Documents["/cardtransactions/12"]=MakeJson(12,"InDoubt","Nothing","Sale","InDoubt");
			cardSettle.SendAnswer1("",null,0,null);
			Assert.AreEqual("The server has the answer now.",cardSettle.Said);
			Assert.AreEqual(0,CardResultsKept.GetCount());
		}

		///<summary>At sign-in and every few minutes: not one that the window which got it may be sending just now, and not a refused one.</summary>
		[TestMethod]
		public void SendWaiting_LeavesTheNewest_AndTheRefused() {
			KeepOne(CardOutcome.Approved);
			_kit.Api.Documents["/cardtransactions/12"]=MakeJson(12,"InDoubt","Nothing","Sale","InDoubt");
			Assert.AreEqual(0,CardResultsKept.SendWaiting(new List<KeptResultSent>(),new List<KeptResultRefused>(),DateTime.Now));
			_kit.AssertRequests();
			Assert.AreEqual(1,CardResultsKept.GetCount());
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(404,"not_found","There is no such card transaction.");
			List<KeptResultRefused> listRefused=new List<KeptResultRefused>();
			CardResultsKept.SendWaiting(new List<KeptResultSent>(),listRefused,DateTime.Now.AddMinutes(3));
			Assert.AreEqual(1,listRefused.Count,"Staff are told.");
			_kit.TakeRequests();
			CardResultsKept.SendWaiting(new List<KeptResultSent>(),listRefused,DateTime.Now.AddMinutes(10));
			_kit.AssertRequests();
			Assert.AreEqual(1,listRefused.Count,"Once.");
		}
		#endregion This computer's answers

		///<summary>While the server is away the window shows what only this computer knows of a card: without the patient's name, which can't be looked up then, and saying nothing of the payment.</summary>
		[TestMethod]
		public void WhileTheServerIsAway_TheRowsAreShownWithoutTheirNames() {
			List<CardRow> listRows=new List<CardRow> { new CardRow(new CardTransaction { CardTransactionNum=12,PatNum=5 }),
				new CardRow(new CardTransaction { CardTransactionNum=13,PatNum=5,PayNum=71 }) };
			Func<ApiArea,bool>? funcIsReadRouted=ApiRouting.FuncIsReadRoutedOverride;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients ? throw ApiAreaUnavailableException.MakeNotAnswering(x,"") : false;
			try {
				List<ApiException> listNotRead=new List<ApiException>();
				CardListNames cardListNames=CardListNames.ReadIfPossible(listRows,null,listNotRead.Add);
				Assert.AreEqual(1,listNotRead.Count);
				Assert.IsTrue(cardListNames.IsPartOnly);
				Assert.AreEqual("|",CardListText.GetPatient(listRows[0],cardListNames)+"|"+CardListText.GetPayment(listRows[1],cardListNames),"Not \"Deleted\".");
				Assert.Throws<ApiException>(() => CardListNames.Read(listRows));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=funcIsReadRouted;
			}
		}

		///<summary>An alert opens the window on its row; with the area off there is no such list, and Open goes where it went.</summary>
		[TestMethod]
		public void AnAlert_OpensTheRow() {
			WorkflowAlert make(string resource) => new WorkflowAlert { AlertNum=1,State="Open",Resource=resource,RunNum=55 };
			AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(make("/cardtransactions/12"));
			Assert.AreEqual(AlertOpenKind.CardTransaction,alertOpenTarget.Kind);
			Assert.AreEqual(12,alertOpenTarget.Num);
			Assert.AreEqual("Card Transactions",alertOpenTarget.WindowName);
			alertOpenTarget=AlertList.GetOpenTarget(make("/api/v1/recurringcharges/901"));
			Assert.AreEqual(AlertOpenKind.RecurringChargeInDoubt,alertOpenTarget.Kind);
			Assert.AreEqual(901,alertOpenTarget.Num);
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.AreEqual(AlertOpenKind.WorkflowRuns,AlertList.GetOpenTarget(make("/recurringcharges/901")).Kind);
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Ledger;
		}
	}
}
