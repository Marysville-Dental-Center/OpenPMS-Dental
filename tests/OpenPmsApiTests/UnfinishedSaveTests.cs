// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md): the saves of the ledger that stopped, as rows of Card Transactions: their words, which of them are listed and counted, and what Settle asks and
// sends, against the fake API. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Workflow;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class UnfinishedSaveTests {
		private const string SETTLE="POST /ledgersaves/33/Settle";
		private LedgerApiKit _kit=null!;
		private string _folder=null!;
		private readonly CardListNames _names=new CardListNames { FuncGetUser=x => "Front"+x,FuncGetClinic=x => "Clinic "+x,FuncGetDef=(x,y) => x==B.DefCat.PaymentTypes && y==61 ? "Check" : "",
			FuncGetEntered=x => "$75.00, Check, "+x.Kind+" "+x.Num,ComputerName="DESK-1" };

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_folder=Path.Combine(Path.GetTempPath(),"unfinished_"+Guid.NewGuid().ToString("N"));
			CardResultsKept.FolderOverride=_folder;
			_names.DictPatients[5]="Rivera, Alex";
			_names.DictPatients[6]="Rivera, Sam";
			ServeSettle();
		}

		[TestCleanup]
		public void TestCleanup() {
			CardResultsKept.FolderOverride=null;
			_kit.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,true);
			}
		}

		private static JsonArray ToArray(string steps) {
			return new JsonArray(steps.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(x => (JsonNode?)x).ToArray());
		}

		private static JsonObject MakeJson(string operation="savePayment",string done="Payment",string missing="Splits,Accounting,Entries",string? enteredSince=null,long num=33,string state="Stopped") {
			return new JsonObject { ["LedgerSaveNum"]=num,["Operation"]=operation,["State"]=state,["UserNum"]=2,["DateTimeStarted"]="2026-12-24T15:12:00-08:00",["PatNums"]=new JsonArray(5),["PatNum"]=5,
				["ClinicNum"]=3,["Amount"]=120.5,["TypeDefNum"]=61,["RecordDate"]="2026-12-24",["StepsDone"]=ToArray(done),["StepsMissing"]=ToArray(missing),["Resources"]=new JsonArray(),
				["EnteredSince"]=enteredSince };
		}

		private static CardRow MakeRow(JsonObject jsonObject) {
			return new CardRow(JsonSerializer.Deserialize<LedgerSave>(jsonObject.ToJsonString())!);
		}

		private static FakeSetupListsApi.Refusal Asked(string resource) {
			return new FakeSetupListsApi.Refusal(409,"entered_since","Another one was entered since.",x => { x["Resource"]=resource; x["LedgerSaveNum"]=33; });
		}

		///<summary>Each refusal is one answer, in their order; after them the save is settled.</summary>
		private void ServeSettle(params FakeSetupListsApi.Refusal[] arrayRefusals) {
			Queue<FakeSetupListsApi.Refusal> queueRefusals=new Queue<FakeSetupListsApi.Refusal>(arrayRefusals);
			_kit.Api.Serve(ApiOperations.SettleLedgerSave,call => queueRefusals.Count>0 ? throw queueRefusals.Dequeue()
				: MakeJson(state:(string?)call.Body["Action"]=="Close" ? "Closed" : "Finished"));
		}

		private string[] GetActions() {
			return _kit.GetBodies().Where(x => x.ContainsKey("Action")).Select(x => (string)x["Action"]!).ToArray();
		}

		#region The words
		[TestMethod]
		[DataRow("savePayment","Payment","This payment was saved only in part.")]
		[DataRow("updatePayment","Payment","This payment was saved only in part.")]
		[DataRow("deletePayment","Payment","This payment was deleted only in part.")]
		[DataRow("refundPayment","Refund","This refund was saved only in part.")]
		[DataRow("createIncomeTransfer","Income transfer","This income transfer was saved only in part.")]
		[DataRow("createAdjustment","Adjustment","This adjustment was saved only in part.")]
		[DataRow("createAdjustments","Adjustment","These adjustments were saved only in part.")]
		[DataRow("createSalesTaxAdjustments","Adjustment","These sales tax adjustments were saved only in part.")]
		[DataRow("updateInstallmentPlan","Installment plan","This installment plan was saved only in part.")]
		[DataRow("saveDynamicPayPlan","Payment plan","This payment plan was saved only in part.")]
		[DataRow("deletePayPlan","Payment plan","This payment plan was deleted only in part.")]
		[DataRow("updatePayPlanCharge","Payment plan","This payment plan charge was saved only in part.")]
		[DataRow("saveDeposit","Deposit","This deposit was saved only in part.")]
		[DataRow("createClaimPayment","Insurance payment","This insurance payment was saved only in part.")]
		[DataRow("receiveClaimPayment","Insurance payment","This insurance payment was saved only in part.")]
		[DataRow("postEraClaim","Insurance payment","This insurance payment was saved only in part.")]
		[DataRow("splitClaim","Claim","This split of a claim was saved only in part.")]
		[DataRow("createCreditCard","Saved card","This saved card was saved only in part.")]
		[DataRow("saveRepeatCharge","Repeating charge","This repeating charge was saved only in part.")]
		[DataRow("saveTransaction","Accounting","This accounting transaction was saved only in part.")]
		[DataRow("deleteTransaction","Accounting","This accounting transaction was deleted only in part.")]
		[DataRow("somethingNew","Account","This entry in the account was saved only in part.")]
		public void EveryOperation_InWords(string operation,string type,string first) {
			CardRow cardRow=MakeRow(MakeJson(operation));
			Assert.AreEqual(type,CardListText.GetTypeName(cardRow));
			CardRowText cardRowText=CardListText.GetBox(cardRow,_names);
			Assert.AreEqual(first,cardRowText.First);
			Assert.IsTrue(cardRowText.ListLines.All(x => x!=""),"No empty line.");
			Assert.AreEqual(operation=="saveDynamicPayPlan",cardRowText.ToString().Contains("is charged nothing"));
			StringAssert.StartsWith(new UnfinishedSaveSettle(cardRow,_names).GetQuestion(),first+" Finish it?");
		}

		///<summary>Every step that the specification has is named; one that this build doesn't know has a general word.</summary>
		[TestMethod]
		public void EveryStep_HasItsWords() {
			LedgerSave ledgerSave=MakeRow(MakeJson()).Save!;
			foreach(string step in new[] { "Adjustments","InstallmentPlan","Payment","Splits","RecurringCharge","Document","Accounting","Entries","PlanOverpayment","SavedCard","WebAnswer","Collections","LateCharges",
				"CardTransaction","Deposit","DepositPayments","InsurancePayment","PayPlan","PayPlanCharges","PayPlanLinks","Transfer","BillingDay","RepeatCharge","Procedure","Commlogs","ClaimProcs","Claim","Fees","Estimates","PrepaidReturn","Delete","Logs","Aging" })
			{
				Assert.AreNotEqual("something else",UnfinishedSaveText.GetSteps(ledgerSave,new[] { step }),step);
			}
			Assert.AreEqual("something else",UnfinishedSaveText.GetSteps(ledgerSave,new[] { "SomethingNew" }));
			//Of a transaction of Accounting itself its parts have their own names.
			LedgerSave ledgerSaveTransaction=MakeRow(MakeJson("saveTransaction")).Save!;
			Assert.AreEqual("its invoice, the accounting transaction, its entries",UnfinishedSaveText.GetSteps(ledgerSaveTransaction,new[] { "Document","Accounting","Entries" }));
		}

		[TestMethod]
		public void TheCells_AndTheBox_NameRecordsAsStaffKnowThem() {
			JsonObject jsonObject=MakeJson();
			jsonObject["PatNums"]=new JsonArray(5,6);
			jsonObject["Resources"]=new JsonArray("/payments/71");
			_names.DictPayments[71]=(new DateTime(2026,12,24),120.5);
			CardRow cardRow=MakeRow(jsonObject);
			string date=new DateTime(2026,12,24).ToShortDateString();
			Assert.AreEqual("Saved in part|Rivera, Alex|120.50|Payment|||Front2||Clinic 3|"+date+", 120.50",string.Join("|",CardListText.GetStatus(cardRow),CardListText.GetPatient(cardRow,_names),
				CardListText.GetAmount(cardRow),CardListText.GetTypeName(cardRow),CardListText.GetCompanyName(cardRow),CardListText.GetCard(cardRow),CardListText.GetWho(cardRow,_names),
				CardListText.GetComputer(cardRow,_names),CardListText.GetClinic(cardRow,_names),CardListText.GetPayment(cardRow,_names)));
			Assert.IsTrue(cardRow.IsToSettle);
			Assert.IsTrue(cardRow.IsMarked);
			CollectionAssert.AreEqual(new[] { 120.5m.ToString("c")+", Check, "+date+". Front2 saved it on "+CardListText.GetWhen(cardRow)+", and the connection or the server stopped.",
				"On the account: the payment. Missing: its splits, its accounting transaction.","It is also about Rivera, Sam.",
				"Settle finishes it, or leaves the account as it is after somebody has put it right by hand." },CardListText.GetBox(cardRow,_names).ListLines);
			//A save that was begun before the API kept what it is about.
			foreach(string name in new[] { "Amount","TypeDefNum","RecordDate","PatNum","ClinicNum","UserNum" }) {
				jsonObject[name]=null;
			}
			cardRow=MakeRow(jsonObject);
			Assert.AreEqual("Rivera, Alex||",CardListText.GetPatient(cardRow,_names)+"|"+CardListText.GetAmount(cardRow)+"|"+CardListText.GetClinic(cardRow,_names));
			StringAssert.StartsWith(CardListText.GetBox(cardRow,_names).ListLines[0],"payment. Saved on ");
		}

		///<summary>Nothing done yet, also where a change or a delete names its record from the start; and what was entered since, which Payment shows.</summary>
		[TestMethod]
		public void NothingDone_AndEnteredSince() {
			JsonObject jsonObject=MakeJson("deleteAdjustment","","Logs,Delete");
			jsonObject["Resources"]=new JsonArray("/adjustments/15");
			CardRow cardRow=MakeRow(jsonObject);
			Assert.AreEqual("Not finished",CardListText.GetStatus(cardRow));
			Assert.AreEqual("This adjustment was not deleted.",CardListText.GetBox(cardRow,_names).First);
			cardRow=MakeRow(MakeJson(done:"",missing:"Payment,Splits",enteredSince:"/payments/72"));
			Assert.AreEqual("Not finished, entered since",CardListText.GetStatus(cardRow));
			Assert.AreEqual(72,cardRow.PayNum);
			CardRowText cardRowText=CardListText.GetBox(cardRow,_names);
			Assert.AreEqual("This payment was not saved, and another one was entered since.",cardRowText.First);
			CollectionAssert.Contains(cardRowText.ListLines,"Entered since: $75.00, Check, Payment 72.");
		}

		///<summary>A stopped save can take a minute until it is listed: no message says before that what became of it.</summary>
		[TestMethod]
		public void WhatIsNotListedYet_IsNotSaidToBeDone() {
			StringAssert.Contains(UnfinishedSaveText.GetNotListed(true),"It can take a minute until it is listed.");
			foreach(string word in new[] { "finished","settled","nothing" }) {
				Assert.IsFalse(UnfinishedSaveText.GetNotListed(true).Contains(word,StringComparison.OrdinalIgnoreCase),word);
			}
			StringAssert.Contains(LedgerCalls.GetUserText(new ApiException("savePayment",500,"save_stopped","","")),"It can take a minute until it is listed there.");
		}

		///<summary>What the API withholds from the user, for example of another clinic, is neither named nor opened.</summary>
		[TestMethod]
		public void WhatIsWithheld_IsNotNamed() {
			JsonObject jsonObject=MakeJson(done:"",missing:"Payment",enteredSince:"/payments/72");
			jsonObject["References"]=new JsonArray(new JsonObject { ["Kind"]="Patient",["Num"]=5,["Text"]="patient 5",["Withheld"]=true },
				new JsonObject { ["Kind"]="Payment",["Num"]=72,["Text"]="payment 72",["Withheld"]=true });
			CardRow cardRow=MakeRow(jsonObject);
			Assert.AreEqual(0,cardRow.PatNum);
			Assert.AreEqual(0,cardRow.PayNum);
			string text=CardListText.GetBox(cardRow,_names).ToString();
			StringAssert.Contains(text,"Entered since: a payment.");
			Assert.IsFalse(text.Contains("Rivera"),text);
			Assert.IsNull(new UnfinishedSaveSettle(cardRow,_names).EnteredShown,"Open is not there.");
		}
		#endregion The words

		#region The list
		private void ServeLists(int? count,params JsonObject[] arraySaves) {
			_kit.Api.Documents["/cardtransactions"]=new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["CardTransactionNum"]=12,["Reference"]="OP12",["Kind"]="Sale",["Source"]="PayConnect",["PatNum"]=5,
				["Amount"]=50,["State"]="Approved",["AccountState"]="Unfinished",["DateTimeStarted"]="2026-12-24T14:41:00-08:00",["ClinicNum"]=3,["UserNum"]=1,["ComputerName"]="DESK-2",["LedgerSaveNum"]=31,["ActionReasons"]=new JsonArray("Unfinished") }),
				["ActionCount"]=1,["UnfinishedSaveCount"]=count };
			_kit.Api.Documents["/ledgersaves"]=new JsonObject { ["Items"]=new JsonArray(arraySaves) };
		}

		private static string GetKeys(CardListRead cardListRead) {
			return string.Join(",",cardListRead.ListRows.Select(x => x.Key.kind+" "+x.Key.num));
		}

		///<summary>They stand under To settle by their time, and are counted on both tabs. A card payment's save is its transaction's row; one that is still written is no row.</summary>
		[TestMethod]
		public void Read_ListsThem_ACardPaymentOnce() {
			ServeLists(5,MakeJson(num:33),MakeJson(num:31),MakeJson("recordCardTransactionResult",num:32),MakeJson(num:34,state:"Running"),MakeJson("createAdjustment",num:35));
			CardListRead cardListRead=CardListReader.Read(new CardListFilter { IsToSettle=true });
			Assert.AreEqual("LedgerSave 33,LedgerSave 35,Transaction 12",GetKeys(cardListRead));
			Assert.AreEqual(3,cardListRead.CountToSettle);
			cardListRead=CardListReader.Read(new CardListFilter { DateFrom=new DateTime(2026,12,24),DateTo=new DateTime(2026,12,24) });
			Assert.AreEqual("Transaction 12",GetKeys(cardListRead),"All is about cards.");
			Assert.AreEqual(3,cardListRead.CountToSettle);
		}

		[TestMethod]
		public void Read_AsksForThemOnlyWhenThereAreAny() {
			foreach(int? count in new int?[] { null,0 }) {
				ServeLists(count,MakeJson());
				Assert.AreEqual("Transaction 12",GetKeys(CardListReader.Read(new CardListFilter { IsToSettle=true })));
				Assert.AreEqual(1,CardListReader.ReadCountToSettle());
				_kit.AssertRequests("GET /cardtransactions?Limit=1000&NeedsAction=true","GET /cardtransactions?Limit=0&NeedsAction=true");
			}
			ServeLists(1,MakeJson());
			Assert.AreEqual(2,CardListReader.ReadCountToSettle());
			_kit.AssertRequests("GET /cardtransactions?Limit=0&NeedsAction=true","GET /ledgersaves");
		}

		[TestMethod]
		public void Read_Filters() {
			JsonObject jsonObjectNoClinic=MakeJson(num:36);
			jsonObjectNoClinic["ClinicNum"]=null;
			jsonObjectNoClinic["PatNum"]=null;
			jsonObjectNoClinic["PatNums"]=new JsonArray(6);
			ServeLists(2,MakeJson(),jsonObjectNoClinic);
			string read(CardListFilter cardListFilter) {
				cardListFilter.IsToSettle=true;
				return string.Join(",",CardListReader.Read(cardListFilter).ListRows.Where(x => x.Save!=null).Select(x => x.Save!.LedgerSaveNum));
			}
			Assert.AreEqual("33",read(new CardListFilter { PatNum=5 }));
			Assert.AreEqual("36",read(new CardListFilter { PatNum=6 }));
			Assert.AreEqual("36",read(new CardListFilter { ListClinicNums=new List<long> { 4 } }),"One whose clinic nobody knows is everyone's.");
			Assert.AreEqual("",read(new CardListFilter { Company=CardCompany.PayConnect }),"A save has no card company.");
		}

		[TestMethod]
		public void AnAlert_OpensTheRow() {
			AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(new WorkflowAlert { AlertNum=1,State="Open",Resource="/ledgersaves/33",RunNum=55 });
			Assert.AreEqual(AlertOpenKind.LedgerSave,alertOpenTarget.Kind);
			Assert.AreEqual(33,alertOpenTarget.Num);
			Assert.AreEqual("Card Transactions",alertOpenTarget.WindowName);
		}
		#endregion The list

		#region Settle
		[TestMethod]
		public void SavedInPart_IsFinished_OrLeft() {
			UnfinishedSaveSettle unfinishedSaveSettle=new UnfinishedSaveSettle(MakeRow(MakeJson()),_names);
			CollectionAssert.AreEqual(new[] { "Patient","Payment","When","On the account","Missing" },unfinishedSaveSettle.GetFacts().Select(x => x.label).ToArray());
			StringAssert.Contains(unfinishedSaveSettle.GetAnswer1().Text,"in the name of Front2.");
			unfinishedSaveSettle.SendAnswer1("",null,0,null);
			unfinishedSaveSettle.SendAnswer2();
			CollectionAssert.AreEqual(new[] { "Finish","Close" },GetActions());
			Assert.IsNull(unfinishedSaveSettle.Next);
			Assert.AreEqual("",unfinishedSaveSettle.Said);
			_kit.AssertRequests(SETTLE,SETTLE);
		}

		///<summary>The same one: closed. Two: finished; the API may not have asked yet, and is then told once more.</summary>
		[TestMethod]
		public void EnteredSince_TheSame_OrTwo() {
			CardRow cardRow=MakeRow(MakeJson(done:"",missing:"Payment,Splits",enteredSince:"/payments/72"));
			UnfinishedSaveSettle unfinishedSaveSettle=new UnfinishedSaveSettle(cardRow,_names);
			Assert.AreEqual("Is it the same payment, or are there two?",unfinishedSaveSettle.GetQuestion());
			CollectionAssert.AreEqual(new[] { "Patient","Not saved","When","Entered since" },unfinishedSaveSettle.GetFacts().Select(x => x.label).ToArray());
			Assert.AreEqual(72,unfinishedSaveSettle.EnteredShown!.Num);
			unfinishedSaveSettle.SendAnswer1("",null,0,null);
			CollectionAssert.AreEqual(new[] { "Close" },GetActions());
			_kit.TakeRequests();
			ServeSettle(Asked("/payments/72"));
			unfinishedSaveSettle.SendAnswer2();
			CollectionAssert.AreEqual(new[] { "Finish","Finish" },GetActions());
			Assert.IsNull(unfinishedSaveSettle.Next);
		}

		///<summary>Finish is asked back, because somebody has entered one meanwhile: that question comes next, about that one.</summary>
		[TestMethod]
		public void AFinishThatIsAskedBack_AsksNext() {
			ServeSettle(Asked("/payments/73"));
			UnfinishedSaveSettle unfinishedSaveSettle=new UnfinishedSaveSettle(MakeRow(MakeJson(done:"",missing:"Payment,Splits")),_names);
			StringAssert.StartsWith(unfinishedSaveSettle.GetQuestion(),"This payment was not saved. Finish it?");
			unfinishedSaveSettle.SendAnswer1("",null,0,null);
			LedgerQuestion ledgerQuestion=unfinishedSaveSettle.Next!;
			Assert.AreEqual("Is it the same payment, or are there two?",ledgerQuestion.GetQuestion());
			Assert.AreEqual(73,ledgerQuestion.EnteredShown!.Num);
			ledgerQuestion.SendAnswer1("",null,0,null);
			Assert.IsNull(ledgerQuestion.Next);
			CollectionAssert.AreEqual(new[] { "Finish","Close" },GetActions());
		}

		///<summary>Only the window has the note, or somebody has changed what was written: the words say what to do. "Both are meant" is answered then, and what is left to say comes next.</summary>
		[TestMethod]
		public void WhatCannotBeFinished_SaysWhatToDo() {
			foreach((string code,string words) in new[] { ("needs_request","press Save there"),("record_changed","somebody has changed the account since") }) {
				ServeSettle(new FakeSetupListsApi.Refusal(409,code,"No."));
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => new UnfinishedSaveSettle(MakeRow(MakeJson()),_names).SendAnswer1("",null,0,null));
				StringAssert.Contains(LedgerCalls.GetUserText(apiException),words);
				StringAssert.Contains(LedgerCalls.GetUserText(apiException),"Leave the account as it is.");
				ServeSettle(new FakeSetupListsApi.Refusal(409,code,"No."));
				UnfinishedSaveSettle unfinishedSaveSettle=new UnfinishedSaveSettle(MakeRow(MakeJson(done:"",enteredSince:"/payments/72")),_names);
				unfinishedSaveSettle.SendAnswer2();
				StringAssert.Contains(unfinishedSaveSettle.Said,words);
				Assert.AreEqual("Leave the account as it is.",unfinishedSaveSettle.Next!.GetAnswer2()!.First);
			}
		}

		///<summary>The save of a deposit needs the deposit's permission: staff read that one, by the name they know, not one of the many that the operation lists, nor the API's own words with an internal
		///name. The program's words in the detail are still shown, and so is a reason that no permission would change.</summary>
		[TestMethod]
		public void ARefusal_NamesThePermissionThatTheSaveNeeds() {
			string permission=B.GroupPermissions.GetDesc(B.EnumPermType.DepositSlips);
			string refused(string code,string detail,bool hasPermissions) {
				ServeSettle(new FakeSetupListsApi.Refusal(403,code,"You do not have permission for this",x => {
					x["detail"]=detail;
					if(hasPermissions) {
						x["Permissions"]=new JsonArray("DepositSlips");
					}
				}));
				return LedgerCalls.GetUserText(Assert.Throws<ApiException>(() => new UnfinishedSaveSettle(MakeRow(MakeJson("saveDeposit")),_names).SendAnswer1("",null,0,null)));
			}
			Assert.AreEqual("Not authorized for "+permission+".",refused("not_granted","Needs one of: DepositSlips.",true));
			Assert.AreEqual("Not authorized for "+permission+". Date limitation.",refused("date_limit","DepositSlips reaches back to 2026-12-01.",true));
			Assert.AreEqual("You may not change this deposit.\r\nNot authorized for "+permission+".",refused("fee_not_granted","You may not change this deposit.",true),"The words say more, and the permission is added.");
			Assert.AreEqual("The deposit is closed.\r\nNot authorized for: "+permission,refused("permission_denied","The deposit is closed.\r\nNot authorized for: "+permission,true),"The words have it already.");
			Assert.AreEqual("This is another clinic's.",refused("clinic_restricted","This is another clinic's.",false));
		}

		///<summary>Somebody else was faster, and said the opposite.</summary>
		[TestMethod]
		public void SettledMeanwhile_IsSaid() {
			_kit.Api.Serve(ApiOperations.SettleLedgerSave,call => MakeJson(state:(string?)call.Body["Action"]=="Close" ? "Finished" : "Closed"));
			UnfinishedSaveSettle unfinishedSaveSettle=new UnfinishedSaveSettle(MakeRow(MakeJson()),_names);
			unfinishedSaveSettle.SendAnswer1("",null,0,null);
			StringAssert.Contains(unfinishedSaveSettle.Said,"Somebody else has settled it meanwhile");
			unfinishedSaveSettle.SendAnswer2();
			StringAssert.Contains(unfinishedSaveSettle.Said,"It was finished meanwhile");
		}
		#endregion Settle
	}
}
