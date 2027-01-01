// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, 4.6 to 4.9 and section 11): accounting through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountingArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AccountingSavesTests {
		private static readonly DateTime _date=new DateTime(2026,3,4);
		private AreaKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Accounting);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Transactions
		private static B.JournalEntry MakeEntry(long journalEntryNum,long accountNum,double debit,double credit) {
			return new B.JournalEntry { JournalEntryNum=journalEntryNum,TransactionNum=9,AccountNum=accountNum,DateDisplayed=_date,DebitAmt=debit,CreditAmt=credit,Memo="Rent",Splits="",
				CheckNumber="1002",Payee="Synthetic Realty",Notes="" };
		}

		private static JsonObject ToJson(B.JournalEntry journalEntry) {
			return new JsonObject { ["JournalEntryNum"]=journalEntry.JournalEntryNum,["TransactionNum"]=9,["AccountNum"]=journalEntry.AccountNum,["DateDisplayed"]="2026-03-04",
				["DebitAmt"]=(decimal)journalEntry.DebitAmt,["CreditAmt"]=(decimal)journalEntry.CreditAmt,["Memo"]=journalEntry.Memo,["Splits"]="as the server keeps it",
				["CheckNumber"]=journalEntry.CheckNumber,["Payee"]=journalEntry.Payee,["Notes"]=journalEntry.Notes,["NeedsReview"]=journalEntry.NeedsReview,["ReconcileNum"]=null };
		}

		///<summary>Transaction 9 of two entries is stored, with a deposit and a document.</summary>
		private (B.Transaction transaction,List<B.JournalEntry> listJournalEntries) Store() {
			List<B.JournalEntry> listJournalEntries=new List<B.JournalEntry> { MakeEntry(21,3,0,1200.5),MakeEntry(22,4,1200.5,0) };
			_kit.Api.Documents["/transactions/9/Whole"]=new JsonObject { ["Transaction"]=new JsonObject { ["TransactionNum"]=9,["DepositNum"]=6,["PayNum"]=null,["TransactionInvoiceNum"]=8 },
				["Entries"]=new JsonArray(listJournalEntries.Select(x => (JsonNode?)ToJson(x)).ToArray()),["InvoiceFileName"]="rent.pdf" };
			return (new B.Transaction { TransactionNum=9,DepositNum=6,TransactionInvoiceNum=8 },listJournalEntries);
		}

		private void ServeSave() {
			_kit.Api.Serve(ApiOperations.SaveTransaction,call => new JsonObject { ["Transaction"]=new JsonObject { ["TransactionNum"]=9,["TransactionInvoiceNum"]=11 },
				["Entries"]=new JsonArray(),["InvoiceFileName"]=null },call => call.Body["TransactionNum"]==null ? "" : "/transactions/9/Whole");
		}

		[TestMethod]
		public void ANewTransaction_WithItsEntriesAndDocument_IsOneSave() {
			ServeSave();
			B.Transaction transaction=new B.Transaction();
			B.TransactionInvoice transactionInvoice=new B.TransactionInvoice { FileName="rent.pdf",InvoiceData="AAAA" };
			AccountingSaves.SaveTransaction(transaction,null,new List<B.JournalEntry> { MakeEntry(0,3,0,1200.504),MakeEntry(0,4,1200.504,0) },new List<B.JournalEntry>(),
				3,_date,needsReview:true,InvoiceChange.Attached,transactionInvoice);
			Assert.AreEqual("9 11",transaction.TransactionNum+" "+transaction.TransactionInvoiceNum);
			ClinicalKit.AssertJson("{\"AccountNumOrigin\":3,\"DateDisplayed\":\"2026-03-04\",\"NeedsReview\":true,\"Invoice\":{\"FileName\":\"rent.pdf\",\"InvoiceData\":\"AAAA\"},\"Entries\":["
				+"{\"AccountNum\":3,\"DebitAmt\":0,\"CreditAmt\":1200.5,\"Memo\":\"Rent\",\"CheckNumber\":\"1002\",\"Payee\":\"Synthetic Realty\",\"Notes\":\"\"},"
				+"{\"AccountNum\":4,\"DebitAmt\":1200.5,\"CreditAmt\":0,\"Memo\":\"Rent\",\"CheckNumber\":\"1002\",\"Payee\":\"Synthetic Realty\",\"Notes\":\"\"}]}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /transactions/Save" },_kit.TakeRequests());
		}

		///<summary>No answer came: Save pressed again, also after a correction, makes no second transaction.</summary>
		[TestMethod]
		public void ANewTransaction_WhoseAnswerWasLost_IsNotMadeTwice() {
			int countMade=0;
			_kit.Api.Serve(ApiOperations.SaveTransaction,call => {
				countMade++;
				return new JsonObject { ["Transaction"]=new JsonObject { ["TransactionNum"]=9 },["Entries"]=new JsonArray(),["InvoiceFileName"]=null };
			},call => "");
			B.Transaction transaction=new B.Transaction();
			List<B.JournalEntry> listJournalEntries=new List<B.JournalEntry> { MakeEntry(0,3,0,5),MakeEntry(0,4,5,0) };
			void Save() {
				AccountingSaves.SaveTransaction(transaction,null,listJournalEntries,new List<B.JournalEntry>(),3,_date,false,InvoiceChange.None,null);
			}
			_kit.Api.CountAnswersToLose=10;//the transport's own tries too
			Assert.Throws<ApiException>(Save);
			Assert.AreEqual(0,transaction.TransactionNum);
			_kit.Api.CountAnswersToLose=0;
			Save();
			Assert.AreEqual("9 1",transaction.TransactionNum+" "+countMade);
		}

		[TestMethod]
		public void AStoredTransaction_SendsItsEntries_AndWhatIsDetached() {
			ServeSave();
			(B.Transaction transactionOld,List<B.JournalEntry> listJournalEntriesOld)=Store();
			B.Transaction transaction=transactionOld.Copy();
			transaction.DepositNum=0;
			transaction.TransactionInvoiceNum=0;
			List<B.JournalEntry> listJournalEntries=new List<B.JournalEntry> { listJournalEntriesOld[0].Copy(),MakeEntry(0,5,1200.5,0) };//the second was deleted, and one added
			AccountingSaves.SaveTransaction(transaction,transactionOld,listJournalEntries,listJournalEntriesOld,0,_date,false,InvoiceChange.Detached,null);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("9 True True True True False",body["TransactionNum"]+" "+(body.ContainsKey("DepositNum") && body["DepositNum"]==null)+" "+(body.ContainsKey("Invoice")
				&& body["Invoice"]==null)+" "+(body["AccountNumOrigin"]==null)+" "+((long?)body["Entries"]![0]!["JournalEntryNum"]==21)+" "+body.ContainsKey("PayNum"));
			Assert.IsFalse(body["Entries"]![1]!.AsObject().ContainsKey("JournalEntryNum"));
			CollectionAssert.AreEqual(new[] { "GET /transactions/9/Whole","POST /transactions/Save" },_kit.TakeRequests());
		}

		///<summary>A card number is masked before anything is sent, but not in a text that is as it was, nor a bank account or a customer number of the practice (api-ledger.md, section 9, number 80). What the API
		///stored is what the entries have then.</summary>
		[TestMethod]
		public void CardNumbersInTheEntries_AreMaskedBeforeTheyAreSent() {
			B.TypedNotes.FuncGetNumbersOfPracticeOverride=() => new List<string> { "4012888888881881" };
			try {
				(B.Transaction transactionOld,List<B.JournalEntry> listJournalEntriesOld)=Store();
				_kit.Api.Serve(ApiOperations.SaveTransaction,call => new JsonObject { ["Transaction"]=new JsonObject { ["TransactionNum"]=9 },["Entries"]=new JsonArray(
					new JsonObject { ["JournalEntryNum"]=21,["Memo"]="As it is stored",["Payee"]="P",["Notes"]="N",["CheckNumber"]="1002" },
					new JsonObject { ["JournalEntryNum"]=23,["Memo"]="New, as it is stored",["Payee"]="",["Notes"]="",["CheckNumber"]="" }),["InvoiceFileName"]=null },call => "/transactions/9/Whole");
				const string TYPED="Paid by 4111 1111 1111 1111 from 4012888888881881";
				const string MASKED="Paid by XXXX XXXX XXXX 1111 from 4012888888881881";
				listJournalEntriesOld[0].Notes=TYPED;//as an earlier version stored it
				_kit.Api.Documents["/transactions/9/Whole"]["Entries"]![0]!["Notes"]=TYPED;
				B.JournalEntry journalEntry=listJournalEntriesOld[0].Copy();
				journalEntry.Memo=TYPED;
				B.JournalEntry journalEntryNew=MakeEntry(0,5,1200.5,0);
				journalEntryNew.Payee=TYPED;
				journalEntryNew.CheckNumber=TYPED;
				AccountingSaves.SaveTransaction(transactionOld.Copy(),transactionOld,new List<B.JournalEntry> { journalEntry,journalEntryNew },listJournalEntriesOld,0,_date,false,InvoiceChange.None,null);
				JsonArray jsonArray=_kit.GetBody()["Entries"]!.AsArray();
				Assert.AreEqual(MASKED+"|"+TYPED,jsonArray[0]!["Memo"]+"|"+jsonArray[0]!["Notes"],"The one that was typed, and the one that nobody changed.");
				Assert.AreEqual(MASKED+"|"+MASKED,jsonArray[1]!["Payee"]+"|"+jsonArray[1]!["CheckNumber"]);
				Assert.AreEqual("As it is stored|23|New, as it is stored",journalEntry.Memo+"|"+journalEntryNew.JournalEntryNum+"|"+journalEntryNew.Memo);
			}
			finally {
				B.TypedNotes.FuncGetNumbersOfPracticeOverride=null;
			}
		}

		///<summary>The lists in memory came from the OpenPMS API, without the bank numbers of the accounts, the clinics and the practice: none is asked for. What nobody changed goes as it is stored, whatever else
		///of the entry was changed; a customer number at a supplier stays; and a number that somebody types is masked.</summary>
		[TestMethod]
		public void Entries_WithABankNumberTheProgramDoesNotHave_KeepWhatNobodyChanged() {
			const string BANK="4111111111111111";//passes as a card's
			using BankNumbersLeftOut bankNumbersLeftOut=new BankNumbersLeftOut();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Supplies;
			_kit.Api.Documents["/suppliers"]=new JsonObject { ["Count"]=1,["Offset"]=0,["Next"]=null,
				["Items"]=new JsonArray(ApiRowValues.ToJson(ApiRowTables.Get<B.Supplier>(),new B.Supplier { SupplierNum=3,Name="Synthetic Supply",Phone="",CustomerId="5555555555554444",Website="",Note="" })) };
			try {
				(B.Transaction transactionOld,List<B.JournalEntry> listJournalEntriesOld)=Store();
				ServeSave();
				JsonObject jsonObjectStored=_kit.Api.Documents["/transactions/9/Whole"]["Entries"]![0]!.AsObject();
				listJournalEntriesOld[0].Memo=listJournalEntriesOld[0].Payee=listJournalEntriesOld[0].Notes=listJournalEntriesOld[0].CheckNumber=BANK;
				foreach(string column in new[] { "Memo","Payee","Notes","CheckNumber" }) {
					jsonObjectStored[column]=BANK;
				}
				string send(Action<B.JournalEntry> actionChange) {
					List<B.JournalEntry> listJournalEntries=listJournalEntriesOld.Select(x => x.Copy()).ToList();
					actionChange(listJournalEntries[0]);
					AccountingSaves.SaveTransaction(transactionOld.Copy(),transactionOld,listJournalEntries,listJournalEntriesOld,0,_date,false,InvoiceChange.None,null);
					JsonNode jsonNode=_kit.GetBody()["Entries"]![0]!;
					return jsonNode["Memo"]+"|"+jsonNode["Payee"]+"|"+jsonNode["Notes"]+"|"+jsonNode["CheckNumber"];
				}
				Assert.AreEqual(string.Join("|",BANK,BANK,BANK,BANK),send(x => x.AccountNum=5));
				Assert.AreEqual(string.Join("|","Rent",BANK,BANK,BANK),send(x => x.Memo="Rent"));
				Assert.AreEqual(string.Join("|",BANK,"Synthetic Realty",BANK,BANK),send(x => x.Payee="Synthetic Realty"));
				Assert.AreEqual(string.Join("|",BANK,BANK,"To 5555555555554444, by XXXXXXXXXXX0005",BANK),send(x => x.Notes="To 5555555555554444, by 378282246310005"));
				Assert.AreEqual(string.Join("|",BANK,BANK,BANK,"1002"),send(x => x.CheckNumber="1002"));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>The OpenPMS API reads the practice's own numbers in the same way (api-ledger.md, section 9, number 80). Fictional numbers around published test numbers.</summary>
		[TestMethod]
		//All digits together and each run: the account alone is known only when it is a run.
		[DataRow("125000024 5555 5555 5555 4444","from 5555 5555 5555 4444","from XXXX XXXX XXXX 4444")]
		[DataRow("125000024 5555 5555 5555 4444","from 125000024 5555 5555 5555 4444","from 125000024 5555 5555 5555 4444")]
		[DataRow("125000024 5555555555554444","from 5555 5555 5555 4444","from 5555 5555 5555 4444")]
		//Typed whole it stays, also where a card's number would begin in it or run into it.
		[DataRow("12 4111 1111 1111 1111","to 12-4111-1111-1111-1111","to 12-4111-1111-1111-1111")]
		[DataRow("12 4111 1111 1111 1111","to 4111 1111 1111 1111","to XXXX XXXX XXXX 1111")]
		[DataRow("1111 1111 123456","to 4111 1111 1111 1111 123456","to 4111 1111 1111 1111 123456")]
		//A copy is a new text, and the practice's numbers stay in it too.
		[DataRow("5555555555554444","Void - from 5555555555554444, card 4111111111111111","Void - from 5555555555554444, card XXXXXXXXXXXX1111")]
		public void ThePracticesOwnNumbers_AreReadAsTheApiReadsThem(string numberOfPractice,string typed,string stored) {
			B.TypedNotes.FuncGetNumbersOfPracticeOverride=() => new List<string> { numberOfPractice };
			try {
				B.JournalEntry journalEntry=MakeEntry(0,3,0,5);
				journalEntry.Memo=typed;
				B.TypedNotes.OfEntry(journalEntry,null);
				Assert.AreEqual(stored,journalEntry.Memo);
			}
			finally {
				B.TypedNotes.FuncGetNumbersOfPracticeOverride=null;
			}
		}

		///<summary>Each payee by itself, then joined; whether the payee changed is seen on the texts as they are stored.</summary>
		[TestMethod]
		public void TheLinesPayees_AreMaskedOneByOne() {
			B.TypedNotes.FuncGetNumbersOfPracticeOverride=() => new List<string>();
			try {
				B.JournalEntry makeEntry(string payee) {
					B.JournalEntry journalEntry=MakeEntry(21,3,0,5);
					journalEntry.Payee=payee;
					return journalEntry;
				}
				List<B.JournalEntry> listOld=new List<B.JournalEntry> { makeEntry("4111 1111"),makeEntry("1111 1111"),makeEntry("Card 5555555555554444") };
				Assert.AreEqual("Payee: '4111 1111, 1111 1111, Card XXXXXXXXXXXX4444' -> 'Card XXXXXXXXXXXX4444'.",B.JournalEntries.GetAuditChangeText(listOld,listOld.GetRange(2,1)));
				Assert.AreEqual("Payee: 'Card XXXXXXXXXXXX4444' -> 'Card XXXXXXXXXXXX4444'.",B.JournalEntries.GetAuditChangeText(listOld.GetRange(2,1),
					new List<B.JournalEntry> { makeEntry("Card XXXXXXXXXXXX4444") }));
				Assert.AreEqual("",B.JournalEntries.GetAuditChangeText(listOld,listOld));
			}
			finally {
				B.TypedNotes.FuncGetNumbersOfPracticeOverride=null;
			}
		}

		[TestMethod]
		public void ARefusedTransaction_IsInTheProgramsWords() {
			foreach((int status,string code,string text) in new[] { (409,"accounting_locked","Locked by Administrator."),(422,"not_balanced","Debits and Credits must be equal."),
				(422,"too_few_entries","A transaction needs at least two entries. To remove it, use Delete."),
				(422,"account_not_found","An account of this transaction was deleted on another computer. Please select another account."),
				(422,"deposit_not_found","The attached deposit was deleted on another computer. Detach it, or attach another one."),
				(422,"payment_not_given","A payment cannot be attached here, only detached."),
				(422,"invoice_storage","The way invoices are kept was changed on another computer. Detach the invoice, then attach it again."),
				(422,"invoice_too_large","Invoice cannot be greater than about 12MB."),(409,"reconciled","The API's own words") })
			{
				_kit.Api.Serve(ApiOperations.SaveTransaction,call => throw new FakeSetupListsApi.Refusal(status,code,"The API's own words"),call => "");
				ApiException ex=Assert.Throws<ApiException>(() => AccountingSaves.SaveTransaction(new B.Transaction(),null,new List<B.JournalEntry> { MakeEntry(0,3,0,5),MakeEntry(0,4,5,0) },
					new List<B.JournalEntry>(),3,_date,false,InvoiceChange.None,null));
				Assert.AreEqual(text+" "+status+" "+code,ex.Message+" "+ex.Status+" "+ex.Code);
			}
		}

		[TestMethod]
		public void ATransaction_ChangedElsewhere_IsNeitherSavedNorDeleted() {
			ServeSave();
			_kit.Api.Serve(ApiOperations.DeleteTransaction,call => null,call => "/transactions/9/Whole");
			(B.Transaction transactionOld,List<B.JournalEntry> listJournalEntriesOld)=Store();
			_kit.Api.Documents["/transactions/9/Whole"]["Entries"]![1]!["AccountNum"]=5;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AccountingSaves.SaveTransaction(transactionOld.Copy(),transactionOld,listJournalEntriesOld,listJournalEntriesOld,3,
				_date,false,InvoiceChange.None,null));
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AccountingSaves.DeleteTransaction(transactionOld,listJournalEntriesOld));
			CollectionAssert.AreEqual(new[] { "GET /transactions/9/Whole","GET /transactions/9/Whole" },_kit.TakeRequests());
			_kit.Api.Documents["/transactions/9/Whole"]["Entries"]![1]!["AccountNum"]=4;
			AccountingSaves.DeleteTransaction(transactionOld,listJournalEntriesOld);
			CollectionAssert.AreEqual(new[] { "GET /transactions/9/Whole","DELETE /transactions/9" },_kit.TakeRequests());
		}
		#endregion Transactions

		#region Reconciles
		private B.Reconcile StoreReconcile(bool isLocked) {
			_kit.Api.Documents["/reconciles/7/Whole"]=new JsonObject { ["Reconcile"]=new JsonObject { ["ReconcileNum"]=7,["AccountNum"]=3,["DateReconcile"]="2026-03-04",
				["StartingBal"]=100,["EndingBal"]=150.25m,["IsLocked"]=isLocked },["JournalEntryNums"]=new JsonArray(22,21) };
			_kit.Api.Serve(ApiOperations.SaveReconcile,call => {
				if(call.Body["ReconcileNum"]!=null && call.Body["IsLocked"]!=null) {
					_kit.Api.Documents["/reconciles/7/Whole"]["Reconcile"]!["IsLocked"]=call.Body["IsLocked"]!.DeepClone();
				}
				return new JsonObject { ["Reconcile"]=new JsonObject { ["ReconcileNum"]=7 },["JournalEntryNums"]=new JsonArray() };
			},call => call.Body["ReconcileNum"]==null ? "" : "/reconciles/7/Whole");
			_kit.Api.Serve(ApiOperations.DeleteReconcile,call => null,call => "/reconciles/7/Whole");
			return new B.Reconcile { ReconcileNum=7,AccountNum=3,DateReconcile=_date,StartingBal=100,EndingBal=150.25,IsLocked=isLocked };
		}

		[TestMethod]
		public void ANewReconcile_IsOneSave_WithItsEntries() {
			B.Reconcile reconcile=StoreReconcile(false);
			reconcile.ReconcileNum=AccountingSaves.ReconcileNumNew;
			AccountingSaves.SaveReconcile(reconcile,null,new List<long> { 21,22 },new List<long>(),false);
			Assert.AreEqual(7,reconcile.ReconcileNum);
			ClinicalKit.AssertJson("{\"DateReconcile\":\"2026-03-04\",\"AccountNum\":3,\"StartingBal\":100,\"EndingBal\":150.25,\"IsLocked\":false,\"JournalEntryNums\":[21,22]}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /reconciles/Save" },_kit.TakeRequests());
		}

		[TestMethod]
		public void ALockedReconcile_TakesItsDateAlone_UnlessItWasUnlocked() {
			B.Reconcile reconcileOld=StoreReconcile(true);
			B.Reconcile reconcile=reconcileOld.Copy();
			reconcile.DateReconcile=_date.AddDays(1);
			AccountingSaves.SaveReconcile(reconcile,reconcileOld,new List<long> { 21,22 },new List<long> { 21,22 },false);
			ClinicalKit.AssertJson("{\"DateReconcile\":\"2026-03-05\",\"ReconcileNum\":7}",_kit.GetBody());
			AccountingSaves.SaveReconcile(reconcile,reconcileOld,new List<long> { 21 },new List<long> { 21,22 },true);//unlocked, an entry taken off, and locked again
			ClinicalKit.AssertJson("{\"DateReconcile\":\"2026-03-05\",\"ReconcileNum\":7,\"StartingBal\":100,\"EndingBal\":150.25,\"IsLocked\":true,\"JournalEntryNums\":[21],\"Unlock\":true}",
				_kit.GetBody());
			reconcile.IsLocked=false;
			AccountingSaves.SaveReconcile(reconcile,reconcileOld,new List<long> { 21 },new List<long> { 21,22 },true);
			Assert.IsFalse(_kit.GetBody().ContainsKey("Unlock"));
		}

		[TestMethod]
		public void AReconcile_WhoseEntriesChangedElsewhere_IsRefused_AndDeleteUnlocksFirst() {
			B.Reconcile reconcileOld=StoreReconcile(true);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AccountingSaves.SaveReconcile(reconcileOld.Copy(),reconcileOld,new List<long> { 21 },new List<long> { 21 },false));
			_kit.TakeRequests();
			AccountingSaves.DeleteReconcile(reconcileOld,new List<long> { 21,22 });
			CollectionAssert.AreEqual(new[] { "GET /reconciles/7/Whole","POST /reconciles/Save","GET /reconciles/7/Whole","DELETE /reconciles/7" },_kit.TakeRequests());
		}
		#endregion Reconciles

		#region Accounts and setup
		[TestMethod]
		public void AnAccount_InUse_IsRefusedInTheProgramsWords() {
			B.Account account=new B.Account { AccountNum=3,Description="Checking",AcctType=B.AccountType.Asset,BankNumber="",AccountColor=System.Drawing.Color.White };
			_kit.Store(account);
			_kit.Api.Serve(ApiRowTables.Get<B.Account>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"account_has_entries","It has entries"),call => "/accounts/3");
			Assert.AreEqual("Not allowed to delete an account with existing journal entries.",Assert.ThrowsExactly<ApplicationException>(() => B.Accounts.Delete(account)).Message);
			_kit.Api.Serve(ApiRowTables.Get<B.Account>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"account_in_setup","Used"),call => "/accounts/3");
			Assert.AreEqual("Account is in use in the setup section.",Assert.ThrowsExactly<ApplicationException>(() => B.Accounts.Delete(account)).Message);
			_kit.Api.Serve(ApiRowTables.Get<B.Account>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"retained_earnings","Not this one"),call => "/accounts/3");
			Assert.Throws<ApiException>(() => B.Accounts.Delete(account));
		}

		private static B.AccountingAutoPay MakeAutoPay(long payType,string pickList) {
			return new B.AccountingAutoPay { PayType=payType,PickList=pickList };
		}

		[TestMethod]
		public void TheSetup_IsOneSave_OfAllOfIt() {
			_kit.Api.Documents["/accountingautopays/Setup"]=JsonNode.Parse("{\"DepositAccountNums\":[3,4],\"IncomeAccountNum\":5,\"PayTypes\":[{\"PayType\":70,\"AccountNums\":[3]},"
				+"{\"PayType\":71,\"AccountNums\":[4,3]}],\"CashIncomeAccountNum\":null}")!.AsObject();
			_kit.Api.Serve(ApiOperations.SaveAccountingSetup,call => call.Body.DeepClone(),call => "/accountingautopays/Setup");
			AccountingSetup accountingSetupOld=AccountingSaves.MakeSetup(new List<long> { 3,4 },5,new List<B.AccountingAutoPay> { MakeAutoPay(71,"4,3"),MakeAutoPay(70,"3") },0);
			AccountingSaves.SaveSetup(new object(),AccountingSaves.MakeSetup(new List<long>(),0,new List<B.AccountingAutoPay> { MakeAutoPay(70,"3,") },6),accountingSetupOld);
			ClinicalKit.AssertJson("{\"DepositAccountNums\":[],\"IncomeAccountNum\":null,\"PayTypes\":[{\"PayType\":70,\"AccountNums\":[3]}],\"CashIncomeAccountNum\":6}",_kit.GetBody());
			accountingSetupOld.IncomeAccountNum=8;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => AccountingSaves.SaveSetup(new object(),accountingSetupOld,accountingSetupOld));
		}

		[TestMethod]
		public void TheLockDate_AndQuickBooks_AreOneSaveEach() {
			_kit.Api.Serve(ApiOperations.SetAccountingLockDate,call => null);
			AccountingSaves.SetLockDate(_date);
			ClinicalKit.AssertJson("{\"DateLock\":\"2026-03-04\"}",_kit.GetBody());
			AccountingSaves.SetLockDate(DateTime.MinValue);
			ClinicalKit.AssertJson("{\"DateLock\":null}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.SaveQuickBooksSetup,call => call.Body.DeepClone());
			JsonObject MakeQuickBooks(string companyFile,params string[] arrayDeposits) => AccountingSaves.ToBody(new QuickBooksSetup { CompanyFile=companyFile,DepositAccounts=arrayDeposits.ToList() });
			AccountingSaves.SaveQuickBooks(new object(),new QuickBooksSetup { CompanyFile="C:\\Books\\example.qbw",DepositAccounts=new List<string> { "Bank" } },MakeQuickBooks(""),() => MakeQuickBooks(""));
			ClinicalKit.AssertJson("{\"CompanyFile\":\"C:\\\\Books\\\\example.qbw\",\"DepositAccounts\":[\"Bank\"],\"IncomeAccounts\":[],\"ClassRefsEnabled\":false,\"ClassRefs\":[]}",_kit.GetBody());
			//an account that somebody else added stays; their company file is asked about when it was changed here too
			AccountingSaves.SaveQuickBooks(new object(),new QuickBooksSetup { CompanyFile="A",DepositAccounts=new List<string> { "Bank","Card" } },MakeQuickBooks("A","Bank"),() => MakeQuickBooks("B","Bank","Safe"));
			ClinicalKit.AssertJson("{\"CompanyFile\":\"B\",\"DepositAccounts\":[\"Bank\",\"Safe\",\"Card\"],\"IncomeAccounts\":[],\"ClassRefsEnabled\":false,\"ClassRefs\":[]}",_kit.GetBody());
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => AccountingSaves.SaveQuickBooks(new object(),new QuickBooksSetup { CompanyFile="C" },MakeQuickBooks("A"),() => MakeQuickBooks("B")));
			Assert.AreEqual("CompanyFile",ex.Stored.Single().Key);
		}

		[TestMethod]
		public void TheFixes_GoToTheApi_AndTheWritersBesideThem_Stop() {
			_kit.Api.Serve(ApiOperations.RunAccountingMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["Log"]="Fixed: 2\r\n",["NumberFound"]=2 });
			Assert.AreEqual("Fixed: 2\r\n",B.DatabaseMaintenances.JournalEntryInvalidAccountNum(true,B.DbmMode.Fix));
			ClinicalKit.AssertJson("{\"Check\":\"JournalEntryInvalidAccountNum\",\"Mode\":\"Fix\",\"Verbose\":true}",_kit.GetBody());
			Assert.AreEqual("Fixed: 2\r\n",B.DatabaseMaintenances.JournalEntryInvalidTransactionNum(false,B.DbmMode.Fix));
			B.DatabaseMaintenances.TransactionsNotBalanced(false,B.DbmMode.Check);
			ClinicalKit.AssertJson("{\"Check\":\"TransactionsNotBalanced\",\"Mode\":\"Check\"}",_kit.GetBody());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","No");
			StringAssert.StartsWith(B.DatabaseMaintenances.JournalEntryInvalidTransactionNum(false,B.DbmMode.Fix),"JournalEntryInvalidTransactionNum: not fixed:");
			foreach(Action action in new Action[] { () => B.Transactions.Update(new B.Transaction()),() => B.Transactions.UpdateInvoiceNum(1,1),
				() => B.JournalEntries.UpdateList(new List<B.JournalEntry>(),new List<B.JournalEntry>()),() => B.JournalEntries.SaveList(new List<B.JournalEntry>(),1),
				() => B.Reconciles.Insert(new B.Reconcile()),() => B.Reconciles.Update(new B.Reconcile()),() => B.Reconciles.Delete(new B.Reconcile()),
				() => B.TransactionInvoices.Insert(new B.TransactionInvoice()),() => B.TransactionInvoices.Delete(1),() => B.AccountingAutoPays.SaveList(new List<B.AccountingAutoPay>()),
				() => B.Accounts.Update(new B.Account()) })
			{
				Assert.ThrowsExactly<InvalidOperationException>(action);
			}
		}
		#endregion Accounts and setup
	}
}
