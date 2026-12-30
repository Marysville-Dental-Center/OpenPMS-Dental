// API-READS, RD-7 (docs/port-notes/READS-ACCT.md): what the windows of accounting show, each with one question to the OpenPMS API, or the same from the database.
// The lists that a window had before are read where they were: Accounts, JournalEntries, Reconciles and TransactionInvoices.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.AccountingArea {
	///<summary>What the Chart of Accounts lists.</summary>
	public sealed class ChartToShow {
		///<summary>Accounts.GetFullList.</summary>
		public DataTable Table { get; }
		private readonly List<Account>? _listAccounts;

		internal ChartToShow(DataTable table,List<Account>? listAccounts) {
			Table=table;
			_listAccounts=listAccounts;
		}

		///<summary>A listed account, to edit it or to open its journal. Null when it is gone.</summary>
		public Account? GetAccount(long accountNum) {
			return _listAccounts==null ? Accounts.GetAccount(accountNum) : _listAccounts.Find(x => x.AccountNum==accountNum)?.Clone();
		}
	}

	///<summary>An account to pick, with its balance when it is an asset.</summary>
	public sealed class AccountToPick {
		public Account Account { get; }
		///<summary>Of all its entries, also later ones. Null for the other types.</summary>
		public double? Balance { get; }

		internal AccountToPick(Account account,double? balance) {
			Account=account;
			Balance=balance;
		}
	}

	///<summary>What Edit Transaction shows of a transaction.</summary>
	public sealed class TransactionToEdit {
		public Transaction Transaction { get; internal set; }=new Transaction();
		///<summary>In the order they were made.</summary>
		public List<JournalEntry> ListJournalEntries { get; internal set; }=new List<JournalEntry>();
		///<summary>Of the first of its reconciles that is still there. 0001-01-01 when none is.</summary>
		public DateTime DateReconcile { get; internal set; }
		///<summary>Null without one, and when it is gone.</summary>
		public Deposit? Deposit { get; internal set; }
		///<summary>Null without one, and when it is gone.</summary>
		public Payment? Payment { get; internal set; }
		///<summary>Of the payment's patient, first name first. Empty when the patient is gone.</summary>
		public string PatientName { get; internal set; }="";
		public string InvoiceFileName { get; internal set; }="";
	}

	///<summary>Each throws ApiException when the API gives no answer.</summary>
	public static class AccountingReads {
		///<summary>Whether this build reads the area through the API, answered without the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Accounting);
		}

		#region Accounts
		public static ChartToShow GetChart(DateTime dateAsOf,bool isInactiveIncluded) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.Accounting)) {
				Accounts.RefreshCache();
				return new ChartToShow(Accounts.GetFullList(dateAsOf,isInactiveIncluded),null);
			}
			DataTable table=Accounts.MakeTableFullList();
			List<Account> listAccounts=new List<Account>();
			foreach(ApiAnswer apiAnswer in AskChoices(isInactiveIncluded,ApiAnswer.ToTextOfDay(dateAsOf))) {
				Account account=apiAnswer.Row<Account>();
				listAccounts.Add(account);
				table.Rows.Add(Lans.g("enumAccountType",account.AcctType.ToString()),account.Description,((decimal)apiAnswer.Amount("Balance")).ToString("N"),account.BankNumber,account.Inactive ? "X" : "",
					account.AccountColor.ToArgb().ToString(),account.AccountNum.ToString());
			}
			return new ChartToShow(table,listAccounts);
		}

		///<summary>By type, then description.</summary>
		public static List<AccountToPick> GetAccountsToPick(bool isInactiveIncluded) {
			Meth.NoCheckMiddleTierRole();
			if(ApiRouting.IsReadRouted(ApiArea.Accounting)) {
				return AskChoices(isInactiveIncluded,null).Select(x => new AccountToPick(x.Row<Account>(),x.IsNull("Balance") ? (double?)null : x.Amount("Balance"))).ToList();
			}
			return Accounts.GetDeepCopy(false).Where(x => isInactiveIncluded || !x.Inactive)
				.Select(x => new AccountToPick(x,x.AcctType==AccountType.Asset ? Accounts.GetBalance(x.AccountNum,x.AcctType) : (double?)null)).ToList();
		}

		private static List<ApiAnswer> AskChoices(bool isInactiveIncluded,string? dateAsOf) {
			return ApiAnswer.Send(ApiOperations.ListAccountChoices,null,("DateAsOf",dateAsOf),("IncludeInactive",isInactiveIncluded ? "true" : null)).Parts("Items");
		}
		#endregion Accounts

		#region Journal
		///<summary>JournalEntries.GetForAccount: the first is always the starting balance, also one of 0, which the API leaves out.</summary>
		internal static List<JournalEntry> GetJournal(long accountNum,DateTime dateFrom,DateTime dateTo) {
			bool isStartingAlone=dateTo<dateFrom;//no day is between them, and the API takes no such days
			ApiAnswerPages apiAnswerPages=ApiAnswerPages.Read(ApiOperations.GetAccountRegister,x => (x.PartOrNull("Entry")?.Number("JournalEntryNum")??0,x.IsNull("Entry") ? x.Date("DateDisplayed").Ticks : 0),
				SetupListCalls.Path("AccountNum",accountNum),("DateFrom",ApiAnswer.ToText(dateFrom)),("DateTo",isStartingAlone ? ApiAnswer.ToText(dateFrom) : dateTo.Date==DateTime.MaxValue.Date ? null : ApiAnswer.ToText(dateTo)));
			List<JournalEntry> listJournalEntries=new List<JournalEntry>();
			foreach(ApiAnswer apiAnswer in apiAnswerPages.Items) {
				string kind=apiAnswer.Text("Kind");
				if(kind=="Entry") {
					listJournalEntries.Add(ToEntry(apiAnswer.Part("Entry")));
				}
				else if(kind=="Starting" || kind=="Auto") {
					listJournalEntries.Add(new JournalEntry { CheckNumber="",Splits="",DateDisplayed=apiAnswer.Date("DateDisplayed"),DebitAmt=apiAnswer.Amount("DebitAmt"),CreditAmt=apiAnswer.Amount("CreditAmt"),
						Memo=Lans.g("FormJournal",kind=="Auto" ? "(auto)" : "(starting balance)") });
				}
				else {
					throw apiAnswer.MakeInvalid("Kind");
				}
			}
			if(apiAnswerPages.Items.Count==0 || apiAnswerPages.Items[0].Text("Kind")!="Starting") {
				listJournalEntries.Insert(0,new JournalEntry { CheckNumber="",Splits="",DateDisplayed=dateFrom.Year>1880 ? dateFrom.AddDays(-1) : DateTime.MinValue,Memo=Lans.g("FormJournal","(starting balance)") });
			}
			return isStartingAlone ? listJournalEntries.GetRange(0,1) : listJournalEntries;
		}

		///<summary>JournalEntries.IsInUse: the first row of the journal is enough. The account of the retained earnings has one also from the income and expenses of a year alone.</summary>
		internal static bool HasEntries(long accountNum) {
			return accountNum!=0 && ApiAnswer.Send(ApiOperations.GetAccountRegister,SetupListCalls.Path("AccountNum",accountNum),("Limit","1")).Parts("Items").Count>0;
		}

		///<summary>JournalEntries.GetNextCheckNumber.</summary>
		internal static string GetNextCheckNumber(long accountNum,long transactionNumExclude) {
			return ApiAnswer.Send(ApiOperations.GetNextCheckNumber,null,("AccountNum",ApiAnswer.ToText(accountNum)),("TransactionNumExclude",ApiAnswer.ToText(transactionNumExclude))).Text("CheckNumber");
		}

		private static JournalEntry ToEntry(ApiAnswer x) {
			return new JournalEntry { JournalEntryNum=x.Number("JournalEntryNum"),TransactionNum=x.Number("TransactionNum"),AccountNum=x.Number("AccountNum"),DateDisplayed=x.Date("DateDisplayed"),
				DebitAmt=x.Amount("DebitAmt"),CreditAmt=x.Amount("CreditAmt"),Memo=x.Text("Memo"),Splits=x.Text("Splits"),CheckNumber=x.Text("CheckNumber"),ReconcileNum=x.Number("ReconcileNum"),
				SecUserNumEntry=x.Number("SecUserNumEntry"),SecDateTEntry=x.Moment("SecDateTEntry"),SecUserNumEdit=x.Number("SecUserNumEdit"),SecDateTEdit=x.Moment("SecDateTEdit"),Payee=x.Text("Payee"),
				Notes=x.Text("Notes"),NeedsReview=x.YesNo("NeedsReview") };
		}
		#endregion Journal

		#region Transactions
		///<summary>Null when it is gone.</summary>
		public static TransactionToEdit? GetTransaction(long transactionNum) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.Accounting)) {
				return GetTransactionDirect(transactionNum);
			}
			ApiAnswer? apiAnswer=ApiAnswer.SendOrNull(ApiOperations.GetTransactionEdit,SetupListCalls.Path("TransactionNum",transactionNum));
			if(apiAnswer==null) {
				return null;
			}
			ApiAnswer transaction=apiAnswer.Part("Transaction");
			ApiAnswer? deposit=apiAnswer.PartOrNull("Deposit");
			ApiAnswer? payment=apiAnswer.PartOrNull("Payment");
			return new TransactionToEdit {
				Transaction=new Transaction { TransactionNum=transaction.Number("TransactionNum"),DateTimeEntry=transaction.Moment("DateTimeEntry"),UserNum=transaction.Number("UserNum"),
					DepositNum=transaction.Number("DepositNum"),PayNum=transaction.Number("PayNum"),SecUserNumEdit=transaction.Number("SecUserNumEdit"),SecDateTEdit=transaction.Moment("SecDateTEdit"),
					TransactionInvoiceNum=transaction.Number("TransactionInvoiceNum"),NeedsReview=transaction.YesNo("NeedsReview") },
				ListJournalEntries=apiAnswer.Parts("Entries").Select(ToEntry).ToList(),
				DateReconcile=apiAnswer.Date("DateReconcile"),
				Deposit=deposit==null ? null : new Deposit { DepositNum=deposit.Number("DepositNum"),DateDeposit=deposit.Date("DateDeposit"),Amount=deposit.Amount("Amount") },
				Payment=payment==null ? null : new Payment { PayNum=payment.Number("PayNum"),PatNum=payment.Number("PatNum"),PayDate=payment.Date("PayDate"),PayAmt=payment.Amount("PayAmt") },
				PatientName=payment==null ? "" : GetName(new Patient { LName=payment.Text("LName"),FName=payment.Text("FName"),Preferred=payment.Text("Preferred"),MiddleI=payment.Text("MiddleI") }),
				InvoiceFileName=apiAnswer.Text("InvoiceFileName") };
		}

		private static TransactionToEdit? GetTransactionDirect(long transactionNum) {
			Transaction? transaction=Transactions.GetTrans(transactionNum);
			if(transaction==null) {
				return null;
			}
			List<JournalEntry> listJournalEntries=JournalEntries.GetForTrans(transactionNum);
			Payment? payment=transaction.PayNum==0 ? null : Payments.GetPayment(transaction.PayNum);
			return new TransactionToEdit { Transaction=transaction,ListJournalEntries=listJournalEntries,DateReconcile=JournalEntries.GetReconcileDate(listJournalEntries),
				Deposit=transaction.DepositNum==0 ? null : Deposits.GetOne(transaction.DepositNum),Payment=payment,PatientName=payment==null ? "" : GetName(Patients.GetPat(payment.PatNum)),
				InvoiceFileName=transaction.TransactionInvoiceNum==0 ? "" : TransactionInvoices.GetName(transaction.TransactionInvoiceNum)??"" };
		}

		private static string GetName(Patient? patient) {
			return patient==null || (patient.LName=="" && patient.FName=="") ? "" : patient.GetNameFL();
		}

		///<summary>What is stored of a transaction that a check is printed of. None when it is gone.</summary>
		public static List<JournalEntry> GetEntries(long transactionNum) {
			Meth.NoCheckMiddleTierRole();
			if(ApiRouting.IsReadRouted(ApiArea.Accounting)) {
				return GetTransaction(transactionNum)?.ListJournalEntries??new List<JournalEntry>();
			}
			return JournalEntries.GetForTrans(transactionNum);
		}

		///<summary>TransactionInvoices.GetOne.</summary>
		internal static TransactionInvoice? GetInvoice(long transactionInvoiceNum) {
			ApiAnswer? x=ApiAnswer.SendOrNull(ApiOperations.GetTransactionInvoice,SetupListCalls.Path("TransactionInvoiceNum",transactionInvoiceNum));
			return x==null ? null : new TransactionInvoice { TransactionInvoiceNum=x.Number("TransactionInvoiceNum"),FileName=x.Text("FileName"),InvoiceData=x.Text("InvoiceData"),FilePath=x.Text("FilePath") };
		}
		#endregion Transactions

		#region Reconciles
		///<summary>Reconciles.GetList.</summary>
		internal static List<Reconcile> GetReconciles(long accountNum) {
			return ApiAnswerPages.Read(ApiOperations.ListReconcilesShown,x => (x.Number("ReconcileNum"),0),null,("AccountNum",ApiAnswer.ToText(accountNum))).Items.Select(ToReconcile).ToList();
		}

		///<summary>Reconciles.GetOne.</summary>
		internal static Reconcile? GetReconcile(long reconcileNum) {
			try {
				return ToReconcile(ApiAnswer.Send(ApiOperations.GetReconcileEdit,null,("ReconcileNum",ApiAnswer.ToText(reconcileNum)),("Limit","0")).Part("Reconcile"));
			}
			catch(ApiException ex) when(ex.Status==404 && ex.Code=="not_found") {
				return null;
			}
		}

		///<summary>JournalEntries.GetForReconcile. reconcileNum: 0 or less for one that is not stored.</summary>
		internal static List<JournalEntry> GetEntriesToReconcile(long accountNum,bool isFreeIncluded,long reconcileNum) {
			bool isNew=reconcileNum<=0;
			if(isNew && !isFreeIncluded) {
				return new List<JournalEntry>();//it has none yet
			}
			List<JournalEntry> listJournalEntries=ApiAnswerPages.Read(ApiOperations.GetReconcileEdit,x => (x.Number("JournalEntryNum"),0),null,("ReconcileNum",isNew ? null : ApiAnswer.ToText(reconcileNum)),
				("AccountNum",isNew ? ApiAnswer.ToText(accountNum) : null),("Unlocked",isFreeIncluded && !isNew ? "true" : null)).Items.Select(ToEntry).ToList();
			return isFreeIncluded ? listJournalEntries : listJournalEntries.FindAll(x => x.ReconcileNum!=0);
		}

		private static Reconcile ToReconcile(ApiAnswer x) {
			return new Reconcile { ReconcileNum=x.Number("ReconcileNum"),AccountNum=x.Number("AccountNum"),StartingBal=x.Amount("StartingBal"),EndingBal=x.Amount("EndingBal"),DateReconcile=x.Date("DateReconcile"),
				IsLocked=x.YesNo("IsLocked") };
		}
		#endregion Reconciles
	}
}
