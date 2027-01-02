// API-READS, RD-7 (docs/port-notes/READS-ACCT.md): the chart of accounts, the journal of an account, a transaction with what belongs to it, and the reconciles.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountingArea;

namespace ApiTrialTests.Reads {
	public static class AccountingAreaReads {
		private const string PREFIX=ReadResult.NAME+".";
		private const int COUNT=10;

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Chart of Accounts") { Covers=new[] { "AccountingReads.GetChart" },Operations=new[] { ApiOperations.ListAccountChoices },Rights=new[] { EnumPermType.Accounting,EnumPermType.AccountingEdit },
				Cases=x => new[] { x.Now.Date,new DateTime(x.Now.Year-1,12,31),new DateTime(x.Now.Year,1,1) }.Distinct().SelectMany(date => new[] { false,true }.Select(isInactiveIncluded => new ReadCase(
					date.ToString("yyyy-MM-dd")+(isInactiveIncluded ? " with the inactive ones" : ""),() => AccountingReads.GetChart(date,isInactiveIncluded).Table) {
						Rules=new ReadRules { Keys={ [ReadResult.NAME]="AccountNum" },OrderColumns={ [ReadResult.NAME]="type,Description" } } })) };
			yield return new ReadTrial("Accounts to pick") { Covers=new[] { "AccountingReads.GetAccountsToPick" },Operations=new[] { ApiOperations.ListAccountChoices },Rights=new[] { EnumPermType.Accounting,EnumPermType.AccountingEdit },
				Cases=x => new[] { false,true }.Select(isInactiveIncluded => new ReadCase(isInactiveIncluded ? "all" : "the active ones",() => AccountingReads.GetAccountsToPick(isInactiveIncluded).Select(y => new {
					y.Account.AccountNum,y.Account.AcctType,y.Account.Description,y.Account.BankNumber,y.Account.Inactive,y.Account.IsRetainedEarnings,Color=y.Account.AccountColor.ToArgb(),
					Balance=y.Balance==null ? "" : Math.Round(y.Balance.Value,2).ToString("0.00") }).ToList()) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="AccountNum" },
						OrderColumns={ [ReadResult.NAME]="AcctType,Description" } } }) };
			yield return new ReadTrial("JournalEntries.GetForAccount") { Covers=new[] { "JournalEntries.GetForAccount" },Operations=new[] { ApiOperations.GetAccountRegister },Rights=new[] { EnumPermType.Accounting },Cases=GetJournals };
			yield return new ReadTrial("JournalEntries.GetNextCheckNumber") { Covers=new[] { "JournalEntries.GetNextCheckNumber" },Operations=new[] { ApiOperations.GetNextCheckNumber },Rights=new[] { EnumPermType.Accounting },
				Cases=x => GetAccounts(x).SelectMany(accountNum => new[] { new ReadCase("AccountNum "+accountNum,() => JournalEntries.GetNextCheckNumber(accountNum)) }.Concat(
					x.GetNums("SELECT TransactionNum FROM journalentry WHERE AccountNum="+accountNum+" AND CheckNumber<>'' ORDER BY JournalEntryNum DESC LIMIT 1").Select(transactionNum =>
						new ReadCase("AccountNum "+accountNum+" without TransactionNum "+transactionNum,() => JournalEntries.GetNextCheckNumber(accountNum,transactionNum))))) };
			yield return new ReadTrial("Edit Transaction") { Covers=new[] { "AccountingReads.GetTransaction","AccountingReads.GetEntries" },Operations=new[] { ApiOperations.GetTransactionEdit },Rights=new[] { EnumPermType.Accounting },
				Cases=x => GetTransactions(x).SelectMany(transactionNum => new[] { new ReadCase("TransactionNum "+transactionNum,() => ShowTransaction(AccountingReads.GetTransaction(transactionNum))),
					new ReadCase("TransactionNum "+transactionNum+", what a check is printed of",() => AccountingReads.GetEntries(transactionNum)) }) };
			yield return new ReadTrial("TransactionInvoices.GetOne") { Covers=new[] { "TransactionInvoices.GetOne" },Operations=new[] { ApiOperations.GetTransactionInvoice },Rights=new[] { EnumPermType.Accounting },
				Cases=x => x.GetNums("SELECT TransactionInvoiceNum FROM transactioninvoice ORDER BY TransactionInvoiceNum LIMIT 3").Append(long.MaxValue).Select(transactionInvoiceNum =>
					new ReadCase("TransactionInvoiceNum "+transactionInvoiceNum,() => TransactionInvoices.GetOne(transactionInvoiceNum))) };
			yield return new ReadTrial("Reconciles.GetList") { Covers=new[] { "Reconciles.GetList" },Operations=new[] { ApiOperations.ListReconcilesShown },Rights=new[] { EnumPermType.Accounting },
				Cases=x => GetAccounts(x).Select(accountNum => new ReadCase("AccountNum "+accountNum,() => Reconciles.GetList(accountNum))) };
			yield return new ReadTrial("Edit Reconcile") { Covers=new[] { "JournalEntries.GetForReconcile","Reconciles.GetOne" },Operations=new[] { ApiOperations.GetReconcileEdit },Rights=new[] { EnumPermType.Accounting },Cases=GetReconciles };
		}

		private static List<long> GetAccounts(ReadData readData) {
			return readData.GetNums("SELECT AccountNum FROM account ORDER BY IsRetainedEarnings DESC,(SELECT COUNT(*) FROM journalentry WHERE journalentry.AccountNum=account.AccountNum) DESC,AccountNum LIMIT "+COUNT);
		}

		///<summary>Those with something that belongs to them first, and one that is gone.</summary>
		private static List<long> GetTransactions(ReadData readData) {
			return new[] { "DepositNum<>0","PayNum<>0","TransactionInvoiceNum<>0","TransactionNum IN (SELECT TransactionNum FROM journalentry WHERE ReconcileNum<>0)","TRUE" }
				.SelectMany(x => readData.GetNums("SELECT TransactionNum FROM transaction WHERE "+x+" ORDER BY TransactionNum DESC LIMIT 3")).Append(long.MaxValue).Distinct().ToList();
		}

		///<summary>The days that the window opens with, a year's end within, a part of a year, all days, and the last before the first.</summary>
		private static IEnumerable<ReadCase> GetJournals(ReadData readData) {
			DateTime dateToday=readData.Now.Date;
			foreach(Account account in GetAccounts(readData).Select(Accounts.GetAccount).Where(x => x!=null)) {
				foreach((string name,DateTime from,DateTime to) in new[] { ("since last year",new DateTime(dateToday.Year-1,1,1),dateToday),("three years",dateToday.AddYears(-3),dateToday),
					("a month",dateToday.AddMonths(-1),dateToday),("all days",DateTime.MinValue,DateTime.MaxValue),("the wrong way round",dateToday,dateToday.AddMonths(-1)) })
				{
					yield return new ReadCase("AccountNum "+account.AccountNum+", "+name,() => JournalEntries.GetForAccount(account,from,to)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="JournalEntryNum,DateDisplayed" } } };
				}
			}
		}

		private static IEnumerable<ReadCase> GetReconciles(ReadData readData) {
			foreach(long reconcileNum in readData.GetNums("SELECT ReconcileNum FROM reconcile ORDER BY IsLocked,ReconcileNum DESC LIMIT 4").Concat(readData.GetNums("SELECT ReconcileNum FROM reconcile WHERE IsLocked=1 ORDER BY ReconcileNum DESC LIMIT 2"))
				.Distinct())
			{
				long accountNum=readData.GetNums("SELECT AccountNum FROM reconcile WHERE ReconcileNum="+reconcileNum).Single();
				yield return new ReadCase("ReconcileNum "+reconcileNum,() => Reconciles.GetOne(reconcileNum));
				yield return new ReadCase("ReconcileNum "+reconcileNum+", its entries",() => JournalEntries.GetForReconcile(accountNum,includeUncleared:false,reconcileNum));
				yield return new ReadCase("ReconcileNum "+reconcileNum+", with the free ones",() => JournalEntries.GetForReconcile(accountNum,includeUncleared:true,reconcileNum));
			}
			foreach(long accountNum in GetAccounts(readData)) {
				yield return new ReadCase("a new one of AccountNum "+accountNum,() => JournalEntries.GetForReconcile(accountNum,includeUncleared:true,AccountingSaves.ReconcileNumNew));
			}
			yield return new ReadCase("one that is gone",() => Reconciles.GetOne(long.MaxValue));
		}

		private static object? ShowTransaction(TransactionToEdit? transactionToEdit) {
			return transactionToEdit==null ? null : new { transactionToEdit.Transaction,transactionToEdit.ListJournalEntries,transactionToEdit.DateReconcile,transactionToEdit.PatientName,transactionToEdit.InvoiceFileName,
				HasDeposit=transactionToEdit.Deposit!=null,transactionToEdit.Deposit?.DateDeposit,transactionToEdit.Deposit?.Amount,HasPayment=transactionToEdit.Payment!=null,transactionToEdit.Payment?.PayDate,
				transactionToEdit.Payment?.PayAmt };
		}
	}
}
