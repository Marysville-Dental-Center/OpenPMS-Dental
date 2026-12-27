using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using OpenPmsDentalBusiness.Api.AccountingArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Transactions {
		///<summary>Since transactions are always viewed individually, this function returns one transaction</summary>
		public static Transaction GetTrans(long transactionNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Transaction>(MethodBase.GetCurrentMethod(),transactionNum);
			}
			return Crud.TransactionCrud.SelectOne(transactionNum);
		}

		public static List<Transaction> GetManyTrans(List<long> listTransactionNums) {
			if(listTransactionNums==null || listTransactionNums.Count<=0) {
				return new List<Transaction>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Transaction>>(MethodBase.GetCurrentMethod(),listTransactionNums);
			}
			string command="SELECT * FROM transaction WHERE transaction.TransactionNum IN("+string.Join(",",listTransactionNums)+")";
			return Crud.TransactionCrud.SelectMany(command);
		}

		///<summary>Gets one transaction directly from the database which has this deposit attached to it.  If none exist, then returns null.</summary>
		public static Transaction GetAttachedToDeposit(long depositNum) {
			if(depositNum<=0) {//not stored yet (MA-ROUTE-LEDGER); 0 is every transaction without a deposit
				return null;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Transaction>(MethodBase.GetCurrentMethod(),depositNum);
			}
			string command=
				"SELECT * FROM transaction "
				+"WHERE DepositNum="+POut.Long(depositNum);
			return Crud.TransactionCrud.SelectOne(command);
		}

		///<summary>Gets one transaction directly from the database which has this payment attached to it.  If none exist, then returns null.  There should never be more than one, so that's why it doesn't return more than one.</summary>
		public static Transaction GetAttachedToPayment(long payNum) {
			if(payNum<=0) {//not stored yet (MA-ROUTE-LEDGER); 0 is every transaction without a payment
				return null;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Transaction>(MethodBase.GetCurrentMethod(),payNum);
			}
			string command=
				"SELECT * FROM transaction "
				+"WHERE PayNum="+POut.Long(payNum);
			return Crud.TransactionCrud.SelectOne(command);
		}

		///<summary>transaction.NeedsReview is always written as 0: Open Dental 25.3 keeps the column only for compatibility and flags review on
		///journalentry.NeedsReview instead.</summary>
		public static long Insert(Transaction transaction) {
			transaction.SecUserNumEdit=Security.CurUser.UserNum;//Before middle tier check to catch user at workstation
			transaction.NeedsReview=false;//Deprecated column. The review flag lives on the journal entries.
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				transaction.TransactionNum=Meth.GetLong(MethodBase.GetCurrentMethod(),transaction);
				return transaction.TransactionNum;
			}
			//MA-ROUTE-ACCT: Accounting itself saves with AccountingSaves. Still direct for the transactions of deposits and payments, until their area is routed.
			return Crud.TransactionCrud.Insert(transaction);
		}

		///<summary>Always writes transaction.NeedsReview as 0 (see Insert).</summary>
		public static void Update(Transaction transaction) {
			transaction.SecUserNumEdit=Security.CurUser.UserNum;//Before middle tier check to catch user at workstation
			transaction.NeedsReview=false;//Deprecated column. The review flag lives on the journal entries.
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),transaction);
				return;
			}
			AccountingCalls.CheckDirect("Transactions.Update");//routed, AccountingSaves.SaveTransaction
			Crud.TransactionCrud.Update(transaction);
		}

		///<summary></summary>
		public static void UpdateInvoiceNum(long transactionNum,long transactionInvoiceNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),transactionNum,transactionInvoiceNum);
				return;
			}
			AccountingCalls.CheckDirect("Transactions.UpdateInvoiceNum");//routed, the document is saved with the transaction
			string command="UPDATE transaction SET TransactionInvoiceNum="+POut.Long(transactionInvoiceNum)
				+" WHERE TransactionNum="+POut.Long(transactionNum);
			Db.NonQ(command);
		}

		///<summary>Also deletes all journal entries for the transaction.  Will later throw an error if journal entries attached to any reconciles.  Be sure to surround with try-catch.</summary>
		public static void Delete(Transaction transaction) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),transaction);
				return;
			}
			//MA-ROUTE-ACCT: Accounting itself saves with AccountingSaves. Still direct for the transactions of deposits and payments, until their area is routed.
			ValidateAccountingLock(transaction.TransactionNum);
			if(IsTransactionLocked(transaction.TransactionNum)) {
				throw new ApplicationException(Lans.g("Transactions","Not allowed to delete transactions because it is attached to a reconcile that is locked."));
			}
			string command="DELETE FROM journalentry WHERE TransactionNum="+POut.Long(transaction.TransactionNum);
			Db.NonQ(command);
			if(transaction.TransactionInvoiceNum!=0) {
				command="DELETE FROM transactioninvoice WHERE TransactionInvoiceNum="+POut.Long(transaction.TransactionInvoiceNum);
				Db.NonQ(command);
			}
			command= "DELETE FROM transaction WHERE TransactionNum="+POut.Long(transaction.TransactionNum);
			Db.NonQ(command);
		}

		private static bool IsTransactionLocked(long transactionNum) {
			Meth.NoCheckMiddleTierRole();//Private method.
			//Any of its entries: each can be on a reconcile of its own account.
			string command="SELECT COUNT(*) FROM journalentry j, reconcile r WHERE j.TransactionNum="+POut.Long(transactionNum)
				+" AND j.ReconcileNum = r.ReconcileNum AND r.IsLocked=1";
			if(PIn.Long(Db.GetCount(command))>0) {
				return true;
			}
			return false;
		}

		///<summary>True for a date on or before the accounting lock date (Accounting, Lock): no accounting transaction may be made, changed or deleted there.</summary>
		public static bool IsDateLocked(DateTime date) {
			Meth.NoCheckMiddleTierRole();
			DateTime dateLock=PrefC.GetDate(PrefName.AccountingLockDate);
			return dateLock.Year>1880 && date.Date<=dateLock.Date;
		}

		///<summary>Throws "Locked by Administrator." for a date in the locked time (IsDateLocked), as Security.IsAuthorized does for Accounting Create and Edit.
		///For the transactions the program makes itself, of deposits and payments: they need no accounting permission, but the lock holds for them too.</summary>
		public static void ValidateAccountingLock(DateTime date) {
			Meth.NoCheckMiddleTierRole();
			if(IsDateLocked(date)) {
				throw new ApplicationException(Lans.g("Security","Locked by Administrator."));
			}
		}

		///<summary>The same for a transaction that exists: by the dates its entries show.</summary>
		public static void ValidateAccountingLock(long transactionNum) {
			Meth.NoCheckMiddleTierRole();
			foreach(JournalEntry journalEntry in JournalEntries.GetForTrans(transactionNum)) {
				ValidateAccountingLock(journalEntry.DateDisplayed);
			}
		}

		public static bool IsAttachedToLockedReconcile(Transaction transaction) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),transaction);
			}
			return IsTransactionLocked(transaction.TransactionNum);
		}

		///<summary></summary>
		public static bool IsReconciled(Transaction transaction){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),transaction);
			}
			string command="SELECT COUNT(*) FROM journalentry WHERE ReconcileNum !=0"
				+" AND TransactionNum="+POut.Long(transaction.TransactionNum);
			if(Db.GetCount(command)=="0") {
				return false;
			}
			return true;
		}
	}

	
}




