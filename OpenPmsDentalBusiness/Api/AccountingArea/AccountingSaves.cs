// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, 4.6 to 4.9): accounting through the OpenPMS API: a transaction with its entries and its document, a reconcile
// with the entries it clears, the accounting setup, QuickBooks' and the lock date, each one save. Nothing is stored before the window's Save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.AccountingArea {
	///<summary>The area's calls. Each throws ApiException.</summary>
	public static class AccountingCalls {
		public static AreaCalls Area { get; }=new AreaCalls(ApiArea.Accounting,"accounts, transactions and reconciles are");

		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return Area.IsRouted();
		}

		///<summary>Whether the area is saved through the API in this build, answered without the API.</summary>
		public static bool IsOn() {
			return Area.IsOn();
		}

		public static void CheckDirect(string method) {
			Area.CheckDirect(method);
		}
	}

	public static class AccountingOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/transactions";
		public const string FeatureAccountingArea="AccountingArea";

		public static IReadOnlyList<string> OperationIds { get; }=new[] { ApiOperations.GetTransactionWhole,ApiOperations.SaveTransaction,ApiOperations.DeleteTransaction,
			ApiOperations.GetReconcileWhole,ApiOperations.SaveReconcile,ApiOperations.DeleteReconcile,ApiOperations.GetAccountingSetup,ApiOperations.SaveAccountingSetup,
			ApiOperations.SaveQuickBooksSetup,ApiOperations.SetAccountingLockDate,ApiOperations.RunAccountingMaintenanceCheck }
			.Concat(ApiRowTables.Get<Account>().GetOperations()).Select(x => x.OperationId).Distinct().ToArray();
	}

	///<summary>What a save of a transaction does with its document.</summary>
	public enum InvoiceChange {
		None,
		///<summary>The one there is, if any, is detached and deleted.</summary>
		Detached,
		///<summary>A new one, in place of the one there is, if any.</summary>
		Attached,
	}

	public static class AccountingSaves {
		///<summary>What a new reconcile has for its number while its window is open, so that the entries ticked for it are not taken for free ones (0). Never stored.</summary>
		public const long ReconcileNumNew=-1;

		#region Transactions
		///<summary>Save of Edit Transaction: the transaction with its entries, all there are to be, and its document. transactionOld and listJournalEntriesOld: as the window loaded them,
		///null and empty for a new one; refused when someone else changed them since. accountNumOrigin: the account whose journal it was opened from, named in the log, which the API
		///writes. transactionInvoice: the new document of InvoiceChange.Attached. transaction then has its number and its document's.</summary>
		public static void SaveTransaction(Transaction transaction,Transaction? transactionOld,List<JournalEntry> listJournalEntries,List<JournalEntry> listJournalEntriesOld,
			long accountNumOrigin,DateTime dateDisplayed,bool needsReview,InvoiceChange invoiceChange,TransactionInvoice? transactionInvoice)
		{
			bool isNew=transactionOld==null;
			TypedNotes.OfEntries(listJournalEntries,listJournalEntriesOld);//api-ledger.md, section 9, number 80: no card number is sent
			JsonObject jsonObjectBody=new JsonObject { ["AccountNumOrigin"]=SetupListCalls.ToKey(accountNumOrigin),["DateDisplayed"]=ToText(dateDisplayed),["NeedsReview"]=needsReview };
			if(!isNew) {
				jsonObjectBody["TransactionNum"]=transaction.TransactionNum;
			}
			if(transaction.DepositNum!=(transactionOld?.DepositNum??0)) {
				jsonObjectBody["DepositNum"]=SetupListCalls.ToKey(transaction.DepositNum);//null detaches it
			}
			if(transaction.PayNum!=(transactionOld?.PayNum??0)) {
				jsonObjectBody["PayNum"]=null;//a payment is only ever detached here
			}
			if(invoiceChange==InvoiceChange.Detached && transactionOld?.TransactionInvoiceNum>0) {
				jsonObjectBody["Invoice"]=null;
			}
			else if(invoiceChange==InvoiceChange.Attached) {
				JsonObject jsonObjectInvoice=new JsonObject { ["FileName"]=transactionInvoice!.FileName };
				if(string.IsNullOrEmpty(transactionInvoice.FilePath)) {
					jsonObjectInvoice["InvoiceData"]=transactionInvoice.InvoiceData;
				}
				else {
					jsonObjectInvoice["FilePath"]=transactionInvoice.FilePath;
				}
				jsonObjectBody["Invoice"]=jsonObjectInvoice;
			}
			jsonObjectBody["Entries"]=new JsonArray(listJournalEntries.Select(x => (JsonNode?)ToBody(x)).ToArray());
			TransactionWhole transactionWhole;
			try {
				transactionWhole=AccountingCalls.Area.Save<TransactionWhole>(transaction,ApiOperations.SaveTransaction,jsonObjectBody,
					funcReadETag:isNew ? (Func<string>?)null : () => ReadTransactionETag(transactionOld!,listJournalEntriesOld),isCreating:isNew,what:"transaction").Value!;
			}
			catch(ApiException ex) when(GetRefusal(ex.Code)!="") {
				throw new ApiException(ex.OperationId,ex.Status,ex.Code,ex.RequestId,GetRefusal(ex.Code),inner:ex);
			}
			transaction.TransactionNum=transactionWhole.Transaction.TransactionNum??0;
			transaction.TransactionInvoiceNum=transactionWhole.Transaction.TransactionInvoiceNum??0;
			TakeStored(listJournalEntries,transactionWhole.Entries);
		}

		///<summary>The entries have what is stored then: their numbers, and the texts, which the API may have masked further. New ones are stored in the order they were sent.</summary>
		private static void TakeStored(List<JournalEntry> listJournalEntries,List<ApiJournalEntry> listStored) {
			List<JournalEntry> listNew=listJournalEntries.FindAll(x => x.JournalEntryNum==0);
			List<ApiJournalEntry> listStoredNew=listStored.Where(x => !listJournalEntries.Exists(y => y.JournalEntryNum==x.JournalEntryNum)).OrderBy(x => x.JournalEntryNum).ToList();
			if(listStoredNew.Count==listNew.Count) {
				for(int i=0;i<listNew.Count;i++) {
					listNew[i].JournalEntryNum=listStoredNew[i].JournalEntryNum??0;
				}
			}
			foreach(JournalEntry journalEntry in listJournalEntries.Where(x => x.JournalEntryNum!=0)) {
				ApiJournalEntry? apiJournalEntry=listStored.Find(x => x.JournalEntryNum==journalEntry.JournalEntryNum);
				if(apiJournalEntry!=null) {
					journalEntry.Memo=apiJournalEntry.Memo??"";
					journalEntry.Payee=apiJournalEntry.Payee??"";
					journalEntry.Notes=apiJournalEntry.Notes??"";
					journalEntry.CheckNumber=apiJournalEntry.CheckNumber??"";
				}
			}
		}

		///<summary>What the window says when the save is refused, "" for the API's own words.</summary>
		private static string GetRefusal(string code) {
			switch(code) {
				case "accounting_locked":
					return Lans.g("Security","Locked by Administrator.");
				case "too_few_entries":
					return Lans.g("FormTransactionEdit","A transaction needs at least two entries. To remove it, use Delete.");
				case "not_balanced":
					return Lans.g("FormTransactionEdit","Debits and Credits must be equal.");
				case "account_not_found":
					return Lans.g("FormTransactionEdit","An account of this transaction was deleted on another computer. Please select another account.");
				case "deposit_not_found":
					return Lans.g("FormTransactionEdit","The attached deposit was deleted on another computer. Detach it, or attach another one.");
				case "payment_not_given":
					return Lans.g("FormTransactionEdit","A payment cannot be attached here, only detached.");
				case "invoice_storage":
					return Lans.g("FormTransactionEdit","The way invoices are kept was changed on another computer. Detach the invoice, then attach it again.");
				case "invoice_too_large":
					return Lans.g("FormTransactionEdit","Invoice cannot be greater than about 12MB.");
				default:
					return "";
			}
		}

		private static JsonObject ToBody(JournalEntry journalEntry) {
			JsonObject jsonObject=new JsonObject { ["AccountNum"]=journalEntry.AccountNum,["DebitAmt"]=ToMoney(journalEntry.DebitAmt),["CreditAmt"]=ToMoney(journalEntry.CreditAmt),
				["Memo"]=journalEntry.Memo??"",["CheckNumber"]=journalEntry.CheckNumber??"",["Payee"]=journalEntry.Payee??"",["Notes"]=journalEntry.Notes??"" };
			if(journalEntry.JournalEntryNum!=0) {
				jsonObject["JournalEntryNum"]=journalEntry.JournalEntryNum;
			}
			return jsonObject;
		}

		///<summary>Delete in Edit Transaction, as the window loaded it, with the entries, the document and the line in the log.</summary>
		public static void DeleteTransaction(Transaction transactionOld,List<JournalEntry> listJournalEntriesOld) {
			AccountingCalls.Area.Save<ApiEmpty>(new object(),ApiOperations.DeleteTransaction,null,SetupListCalls.Path("TransactionNum",transactionOld.TransactionNum),
				() => ReadTransactionETag(transactionOld,listJournalEntriesOld),what:"transaction");
		}

		///<summary>Throws ApiPreconditionFailedException when what is stored is no longer what the window loaded.</summary>
		private static string ReadTransactionETag(Transaction transactionOld,List<JournalEntry> listJournalEntriesOld) {
			ApiResponse<TransactionWhole> apiResponse=AccountingCalls.Area.Read<TransactionWhole>(ApiOperations.GetTransactionWhole,
				SetupListCalls.Path("TransactionNum",transactionOld.TransactionNum));
			ApiTransaction apiTransaction=apiResponse.Value!.Transaction;
			bool isSame=(apiTransaction.DepositNum??0)==transactionOld.DepositNum && (apiTransaction.PayNum??0)==transactionOld.PayNum
				&& (apiTransaction.TransactionInvoiceNum??0)==transactionOld.TransactionInvoiceNum && apiResponse.Value.Entries.Count==listJournalEntriesOld.Count
				&& apiResponse.Value.Entries.All(x => listJournalEntriesOld.Any(y => IsSame(x,y)));
			return CheckETag(apiResponse,isSame,ApiOperations.GetTransactionWhole,ApiOperations.SaveTransaction,"transaction");
		}

		private static bool IsSame(ApiJournalEntry apiJournalEntry,JournalEntry journalEntry) {
			return apiJournalEntry.JournalEntryNum==journalEntry.JournalEntryNum && (apiJournalEntry.AccountNum??0)==journalEntry.AccountNum
				&& ToText(apiJournalEntry.DateDisplayed)==ToText(journalEntry.DateDisplayed) && (apiJournalEntry.DebitAmt??0)==ToMoney(journalEntry.DebitAmt)
				&& (apiJournalEntry.CreditAmt??0)==ToMoney(journalEntry.CreditAmt) && IsSameText(apiJournalEntry.Memo,journalEntry.Memo)
				&& IsSameText(apiJournalEntry.CheckNumber,journalEntry.CheckNumber) && IsSameText(apiJournalEntry.Payee,journalEntry.Payee)
				&& IsSameText(apiJournalEntry.Notes,journalEntry.Notes) && (apiJournalEntry.NeedsReview??false)==journalEntry.NeedsReview
				&& (apiJournalEntry.ReconcileNum??0)==journalEntry.ReconcileNum;
		}

		private static bool IsSameText(string? text1,string? text2) {
			return (text1??"").Replace("\r\n","\n")==(text2??"").Replace("\r\n","\n");
		}

		private static string CheckETag<T>(ApiResponse<T> apiResponse,bool isSame,ApiOperation apiOperationRead,ApiOperation apiOperationSave,string what) where T:class {
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(apiOperationRead.OperationId,"its ETag");
			}
			if(!isSame) {
				throw SetupListCalls.MakeChangedElsewhere(apiOperationSave,what);
			}
			return apiResponse.ETag;
		}

		private static decimal ToMoney(double amount) {
			return Math.Round((decimal)amount,2,MidpointRounding.AwayFromZero);
		}

		private static string? ToText(DateTime date) {
			return ToText(date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date));
		}

		private static string? ToText(DateOnly? date) {
			return date?.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
		}
		#endregion Transactions

		#region Reconciles
		///<summary>Save of Edit Reconcile: the reconcile and the entries it clears, all there are to be. reconcileOld and listJournalEntryNumsOld: as the window loaded them, null and
		///empty for a new one. isUnlocked: the user took the lock off in the window. One that stays locked takes its date alone. reconcile then has its number.</summary>
		public static void SaveReconcile(Reconcile reconcile,Reconcile? reconcileOld,List<long> listJournalEntryNums,List<long> listJournalEntryNumsOld,bool isUnlocked) {
			bool isNew=reconcileOld==null;
			JsonObject jsonObjectBody=new JsonObject { ["DateReconcile"]=ToText(reconcile.DateReconcile) };
			if(isNew) {
				jsonObjectBody["AccountNum"]=reconcile.AccountNum;
			}
			else {
				jsonObjectBody["ReconcileNum"]=reconcile.ReconcileNum;
			}
			if(isNew || !reconcileOld!.IsLocked || isUnlocked) {
				jsonObjectBody["StartingBal"]=ToMoney(reconcile.StartingBal);
				jsonObjectBody["EndingBal"]=ToMoney(reconcile.EndingBal);
				jsonObjectBody["IsLocked"]=reconcile.IsLocked;
				jsonObjectBody["JournalEntryNums"]=new JsonArray(listJournalEntryNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
				if(!isNew && reconcileOld!.IsLocked && reconcile.IsLocked) {
					jsonObjectBody["Unlock"]=true;//unlocked, and locked again
				}
			}
			ReconcileWhole reconcileWhole=AccountingCalls.Area.Save<ReconcileWhole>(reconcile,ApiOperations.SaveReconcile,jsonObjectBody,
				funcReadETag:isNew ? (Func<string>?)null : () => ReadReconcileETag(reconcileOld!,listJournalEntryNumsOld),isCreating:isNew,what:"reconcile").Value!;
			reconcile.ReconcileNum=reconcileWhole.Reconcile.ReconcileNum??0;
		}

		///<summary>Delete in Edit Reconcile. One that is stored as locked, whose lock the user took off in the window, is unlocked first; reconcileOld then says so.</summary>
		public static void DeleteReconcile(Reconcile reconcileOld,List<long> listJournalEntryNumsOld) {
			if(reconcileOld.IsLocked) {
				AccountingCalls.Area.Save<ReconcileWhole>(new object(),ApiOperations.SaveReconcile,new JsonObject { ["ReconcileNum"]=reconcileOld.ReconcileNum,["IsLocked"]=false },
					funcReadETag:() => ReadReconcileETag(reconcileOld,listJournalEntryNumsOld),what:"reconcile");
				reconcileOld.IsLocked=false;
			}
			AccountingCalls.Area.Save<ApiEmpty>(new object(),ApiOperations.DeleteReconcile,null,SetupListCalls.Path("ReconcileNum",reconcileOld.ReconcileNum),
				() => ReadReconcileETag(reconcileOld,listJournalEntryNumsOld),what:"reconcile");
		}

		private static string ReadReconcileETag(Reconcile reconcileOld,List<long> listJournalEntryNumsOld) {
			ApiResponse<ReconcileWhole> apiResponse=AccountingCalls.Area.Read<ReconcileWhole>(ApiOperations.GetReconcileWhole,SetupListCalls.Path("ReconcileNum",reconcileOld.ReconcileNum));
			ApiReconcile apiReconcile=apiResponse.Value!.Reconcile;
			bool isSame=ToText(apiReconcile.DateReconcile)==ToText(reconcileOld.DateReconcile) && (apiReconcile.StartingBal??0)==ToMoney(reconcileOld.StartingBal)
				&& (apiReconcile.EndingBal??0)==ToMoney(reconcileOld.EndingBal) && (apiReconcile.IsLocked??false)==reconcileOld.IsLocked
				&& apiResponse.Value.JournalEntryNums.OrderBy(x => x).SequenceEqual(listJournalEntryNumsOld.OrderBy(x => x));
			return CheckETag(apiResponse,isSame,ApiOperations.GetReconcileWhole,ApiOperations.SaveReconcile,"reconcile");
		}
		#endregion Reconciles

		#region Accounts
		///<summary>Throws ApplicationException, as Accounts.Delete does, with the program's words for an account that is used.</summary>
		public static void DeleteAccount(long accountNum) {
			try {
				AccountingCalls.Area.DeleteRow<Account>(accountNum);
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code=="account_has_entries") {
				throw new ApplicationException(Lans.g("FormAccountEdit","Not allowed to delete an account with existing journal entries."),ex);
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code=="account_in_setup") {
				throw new ApplicationException(Lans.g("FormAccountEdit","Account is in use in the setup section."),ex);
			}
		}
		#endregion Accounts

		#region Setup
		///<summary>The setup as the program keeps it: the accounts for deposits, the income accounts (0 for none), and a pick list for each payment type.</summary>
		public static AccountingSetup MakeSetup(List<long> listAccountNumsDeposit,long accountNumIncome,List<AccountingAutoPay> listAccountingAutoPays,long accountNumCashIncome) {
			return new AccountingSetup { DepositAccountNums=listAccountNumsDeposit.ToList(),IncomeAccountNum=SetupListCalls.ToKey(accountNumIncome),
				PayTypes=listAccountingAutoPays.ConvertAll(x => new AccountingSetupPayTypesItem { PayType=x.PayType,AccountNums=AccountingAutoPays.GetPickListAccounts(x).ToList() }),
				CashIncomeAccountNum=SetupListCalls.ToKey(accountNumCashIncome) };
		}

		///<summary>Accounting Setup's Save. saved: the window's list, with which a try without an answer is kept. accountingSetupOld: as the window loaded it.</summary>
		public static void SaveSetup(object saved,AccountingSetup accountingSetup,AccountingSetup accountingSetupOld) {
			AccountingCalls.Area.Save<AccountingSetup>(saved,ApiOperations.SaveAccountingSetup,ToBody(accountingSetup),funcReadETag:() => {
				ApiResponse<AccountingSetup> apiResponse=AccountingCalls.Area.Read<AccountingSetup>(ApiOperations.GetAccountingSetup);
				return CheckETag(apiResponse,ToComparable(apiResponse.Value!)==ToComparable(accountingSetupOld),ApiOperations.GetAccountingSetup,ApiOperations.SaveAccountingSetup,
					"accounting setup");
			},what:"accounting setup");
		}

		///<summary>With null for no account: what is left out is refused.</summary>
		private static JsonObject ToBody(AccountingSetup accountingSetup) {
			return new JsonObject { ["DepositAccountNums"]=ToArray(accountingSetup.DepositAccountNums),["IncomeAccountNum"]=accountingSetup.IncomeAccountNum,
				["PayTypes"]=new JsonArray(accountingSetup.PayTypes.Select(x => (JsonNode?)new JsonObject { ["PayType"]=x.PayType,["AccountNums"]=ToArray(x.AccountNums) }).ToArray()),
				["CashIncomeAccountNum"]=accountingSetup.CashIncomeAccountNum };
		}

		private static JsonArray ToArray(List<long> listNums) {
			return new JsonArray(listNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}

		///<summary>The payment types' order is none of its own.</summary>
		private static string ToComparable(AccountingSetup accountingSetup) {
			return ToBody(new AccountingSetup { DepositAccountNums=accountingSetup.DepositAccountNums,IncomeAccountNum=accountingSetup.IncomeAccountNum,
				PayTypes=accountingSetup.PayTypes.OrderBy(x => x.PayType).ThenBy(x => string.Join(",",x.AccountNums),StringComparer.Ordinal).ToList(),
				CashIncomeAccountNum=accountingSetup.CashIncomeAccountNum }).ToJsonString();
		}

		///<summary>The QuickBooks setup as it is saved. A window keeps this of what it showed.</summary>
		public static JsonObject ToBody(QuickBooksSetup quickBooksSetup) {
			JsonArray ToTexts(List<string> listTexts) => new JsonArray(listTexts.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			return new JsonObject { [nameof(QuickBooksSetup.CompanyFile)]=quickBooksSetup.CompanyFile,[nameof(QuickBooksSetup.DepositAccounts)]=ToTexts(quickBooksSetup.DepositAccounts),
				[nameof(QuickBooksSetup.IncomeAccounts)]=ToTexts(quickBooksSetup.IncomeAccounts),[nameof(QuickBooksSetup.ClassRefsEnabled)]=quickBooksSetup.ClassRefsEnabled,
				[nameof(QuickBooksSetup.ClassRefs)]=ToTexts(quickBooksSetup.ClassRefs) };
		}

		///<summary>As the preferences in memory have it.</summary>
		public static QuickBooksSetup GetQuickBooks() {
			List<string> GetTexts(PrefName prefName) => PrefC.GetString(prefName).Split(',').Where(x => x!="").ToList();
			return new QuickBooksSetup { CompanyFile=PrefC.GetString(PrefName.QuickBooksCompanyFile),DepositAccounts=GetTexts(PrefName.QuickBooksDepositAccounts),
				IncomeAccounts=GetTexts(PrefName.QuickBooksIncomeAccount),ClassRefsEnabled=PrefC.GetBool(PrefName.QuickBooksClassRefsEnabled),ClassRefs=GetTexts(PrefName.QuickBooksClassRefs) };
		}

		///<summary>What is stored now, read again.</summary>
		public static JsonObject ReadQuickBooks() {
			Prefs.RefreshCache();
			return ToBody(GetQuickBooks());
		}

		///<summary>bodyShown: the setup as the window opened it (ToBody); what somebody else changed beside it stays. funcReadStored: ReadQuickBooks.</summary>
		public static void SaveQuickBooks(object saved,QuickBooksSetup quickBooksSetup,JsonObject bodyShown,Func<JsonObject> funcReadStored) {
			ChangedWhole.Save(ApiOperations.SaveQuickBooksSetup,"QuickBooks setup",ToBody(quickBooksSetup),bodyShown,funcReadStored,
				x => AccountingCalls.Area.Save<QuickBooksSetup>(saved,ApiOperations.SaveQuickBooksSetup,x));
		}

		///<summary>Accounting, Lock, with its line in the log when the date is another. DateTime.MinValue takes the lock away.</summary>
		public static void SetLockDate(DateTime dateLock) {
			AccountingCalls.Area.Save<ApiEmpty>(new object(),ApiOperations.SetAccountingLockDate,new JsonObject { ["DateLock"]=ToText(dateLock) });
		}
		#endregion Setup
	}

	///<summary>The chart of accounts is a list that every computer keeps, and has no refresh signal: other computers hear of a change by the API's events.</summary>
	public static class AccountingEvents {
		private const string PATTERN_ACCOUNTS="account.*";

		///<summary>actionRefresh reads the accounts again: at a change, and when events were missed. Null while accounting is not saved through the API.</summary>
		public static ApiEventSubscription? SubscribeAccounts(ApiEventStream apiEventStream,Action actionRefresh) {
			if(!AccountingCalls.IsOn()) {
				return null;
			}
			return apiEventStream.Subscribe(PATTERN_ACCOUNTS,x => actionRefresh(),actionRefresh);
		}
	}

	///<summary>Database Maintenance's checks of accounting: their fixes through runAccountingMaintenanceCheck, each with the program's own log text.</summary>
	public static class AccountingMaintenance {
		///<summary>Whether a check goes to the API: its Fix. Check and Breakdown only read, and stay the program's.</summary>
		public static bool IsRouted(DbmMode dbmMode) {
			return dbmMode==DbmMode.Fix && AccountingCalls.IsOn();
		}

		///<summary>The program's log text as the API answers it, or, when the API cannot run the check, a line naming it and the API's words.</summary>
		public static string Run(string checkName,bool verbose,DbmMode dbmMode=DbmMode.Fix) {
			try {
				return AccountingCalls.Area.GetSession().Send<AccountingMaintenanceCheckResult>(new ApiCall(ApiOperations.RunAccountingMaintenanceCheck) { Timeout=TimeSpan.FromMinutes(5),
					Body=new RunAccountingMaintenanceCheckRequest { Check=checkName,Mode=dbmMode.ToString(),Verbose=verbose ? true : (bool?)null } }).Value!.Log;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-ACCT: runAccountingMaintenanceCheck "+checkName+" refused: "+ex.ToLogLine());
				return checkName+": "+Lans.g("FormDatabaseMaintenance",dbmMode==DbmMode.Fix ? "not fixed:" : "not checked:")+" "+ex.Message+"\r\n";
			}
		}
	}
}
