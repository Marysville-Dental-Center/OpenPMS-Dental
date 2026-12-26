// BUGS-TIME (docs/specs/api-accounting-time-supplies.md, section 9): locked reconciles, payments linked to a transaction, and the A/R graph's
// running month, on a scratch database with the current reference schema. Synthetic data only. Skipped (inconclusive) when no server answers at
// 127.0.0.1:3306 as root with a blank password, or when ACCOUNTING_TEST_DB=skip.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace AccountingTests {
	[TestClass]
	public class AccountingBugsDbTests {
		private const string SERVER="127.0.0.1";
		private const string CONNECTION="Server="+SERVER+";Port=3306;User ID=root;Password=;Connection Timeout=15";
		private static readonly string _dbName="btimeb_"+DateTime.UtcNow.ToString("yyMMddHHmmss",CultureInfo.InvariantCulture)+"_"
			+Environment.ProcessId+"_"+new Random().Next(1000,10000);
		private static string? _skipReason;
		private static readonly DateTime _date=new DateTime(2026,3,2);
		private Account _accountChecking=null!;
		private Account _accountSavings=null!;
		private Account _accountIncome=null!;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(Environment.GetEnvironmentVariable("ACCOUNTING_TEST_DB")=="skip") {
				_skipReason="ACCOUNTING_TEST_DB=skip";
				return;
			}
			try {
				Exec("","CREATE DATABASE `"+_dbName+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			}
			catch(MySqlException ex) {
				_skipReason="No scratch MariaDB database: "+ex.GetBaseException().Message;
				return;
			}
			//The server answers, so from here on a failure is a real failure, not a reason to skip.
			Exec(";Database="+_dbName,SchemaVerifier.GetReference().Tables.Select(x => x.ToDdl()).ToArray());
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null) {
				return;
			}
			try {
				Exec("","DROP DATABASE IF EXISTS `"+_dbName+"`");
			}
			catch(MySqlException) {
				//The name is unique to this run: nothing else is touched by one left behind.
			}
		}

		private static void Exec(string database,params string[] arrayCommands) {
			using MySqlConnection connection=new MySqlConnection(DevDbTls.Apply(CONNECTION+database));
			connection.Open();
			foreach(string command in arrayCommands) {
				using MySqlCommand mySqlCommand=new MySqlCommand(command,connection);
				mySqlCommand.ExecuteNonQuery();
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			new DataConnection().SetDb(SERVER,_dbName,"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa(SERVER));
			Security.CurUser=new Userod { UserNum=7,UserName="synthetic" };
			foreach(string table in new[] { "account","accountingautopay","transaction","journalentry","reconcile","preference","patient","adjustment","dashboardar" }) {
				DataCore.NonQ("DELETE FROM "+table);
			}
			DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES('RandomPrimaryKeys','0'),('AgingProcLifo','0'),('PayPlansBillInAdvanceDays','0'),"
				+"('PayPlansVersion','1'),('PayPlanItemDateShowProc','0'),('EasyNoClinics','1'),('AccountingLockDate','')");
			_accountChecking=InsertAccount("Checking (synthetic)",AccountType.Asset);
			_accountSavings=InsertAccount("Savings (synthetic)",AccountType.Asset);
			_accountIncome=InsertAccount("Patient income (synthetic)",AccountType.Income);
			DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES('AccountingCashIncomeAccount','"+_accountIncome.AccountNum+"')");
			AccountingAutoPays.SaveList(new List<AccountingAutoPay> { new AccountingAutoPay { PayType=5,PickList=_accountChecking.AccountNum.ToString() } });
			Cache.Refresh(InvalidType.Prefs,InvalidType.AccountingAutoPays);
			Accounts.RefreshCache();
		}

		private static Account InsertAccount(string description,AccountType accountType) {
			Account account=new Account { Description=description,AcctType=accountType,BankNumber="" };
			Accounts.Insert(account);
			return account;
		}

		private static long InsertReconcile(Account account,bool isLocked) {
			return Reconciles.Insert(new Reconcile { AccountNum=account.AccountNum,DateReconcile=_date,IsLocked=isLocked });
		}

		private static void Attach(long transactionNum,Account account,long reconcileNum) {
			DataCore.NonQ("UPDATE journalentry SET ReconcileNum="+reconcileNum+" WHERE TransactionNum="+transactionNum+" AND AccountNum="+account.AccountNum);
		}

		///<summary>The transaction as the program links it to a new payment.</summary>
		private long LinkPayment(long payNum,double amount) {
			Payments.AlterLinkedEntries(0,amount,true,payNum,_accountChecking.AccountNum,_date,"Synthetic Patient");
			return Transactions.GetAttachedToPayment(payNum).TransactionNum;
		}

		///<summary>What Save in the payment window does to the linked transaction. The refusal's words, or blank.</summary>
		private static string Change(long payNum,double amountOld,double amountNew,long accountNumNew=-1) {
			try {
				if(Payments.ValidateLinkedEntries(amountOld,amountNew,false,payNum,accountNumNew)) {
					Payments.AlterLinkedEntries(amountOld,amountNew,false,payNum,accountNumNew,_date,"Synthetic Patient");
				}
				return "";
			}
			catch(ApplicationException ex) {
				return ex.Message;
			}
		}

		private static string Entries(long transactionNum) {
			return string.Join(", ",JournalEntries.GetForTrans(transactionNum).OrderBy(x => x.JournalEntryNum)
				.Select(x => Accounts.GetDescript(x.AccountNum).Split(' ')[0]+" debit "+x.DebitAmt.ToString("0.00",CultureInfo.InvariantCulture)
					+" credit "+x.CreditAmt.ToString("0.00",CultureInfo.InvariantCulture)));
		}

		#region 18: locked reconciles
		private const string LOCKED="Not allowed to delete transactions because it is attached to a reconcile that is locked.";

		///<summary>A transfer between two accounts, each with its own reconcile: the first still open, the second locked.</summary>
		[TestMethod]
		public void Bug18_AnyEntryOnALockedReconcile_KeepsTheTransaction() {
			Transaction transaction=InsertTransfer();
			Attach(transaction.TransactionNum,_accountChecking,InsertReconcile(_accountChecking,isLocked:false));
			Attach(transaction.TransactionNum,_accountSavings,InsertReconcile(_accountSavings,isLocked:true));
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => Transactions.Delete(transaction));
			Assert.AreEqual(LOCKED,ex.Message);
			Assert.IsTrue(Transactions.IsAttachedToLockedReconcile(transaction));
			Assert.AreEqual(2,JournalEntries.GetForTrans(transaction.TransactionNum).Count);
		}

		[TestMethod]
		public void OpenReconciles_OrNone_LetItGo_AndTheFirstEntrysLockHolds_AsBefore() {
			Transaction transaction=InsertTransfer();
			Transactions.Delete(transaction);
			Assert.AreEqual(0,JournalEntries.GetForTrans(transaction.TransactionNum).Count,"Not reconciled.");
			transaction=InsertTransfer();
			Attach(transaction.TransactionNum,_accountChecking,InsertReconcile(_accountChecking,isLocked:false));
			Transactions.Delete(transaction);
			Assert.AreEqual(0,JournalEntries.GetForTrans(transaction.TransactionNum).Count,"On an open reconcile.");
			transaction=InsertTransfer();
			Attach(transaction.TransactionNum,_accountChecking,InsertReconcile(_accountChecking,isLocked:true));
			Assert.ThrowsExactly<ApplicationException>(() => Transactions.Delete(transaction));
		}

		///<summary>api-ledger.md, bug 70: the income entry went on naming the account the payment had been in before.</summary>
		[TestMethod]
		public void Bug70_APaymentMovedToAnotherAccount_IsNamedSoInTheOtherEntry() {
			long transactionNum=LinkPayment(70,80);
			Assert.AreEqual("",Change(70,80,80,_accountSavings.AccountNum));
			AssertSplits(transactionNum);
			transactionNum=LinkPayment(71,-80);//a refund: its asset entry is the credit
			Assert.AreEqual("",Change(71,-80,-80,_accountSavings.AccountNum));
			AssertSplits(transactionNum);
		}

		private void AssertSplits(long transactionNum) {
			List<JournalEntry> listJournalEntries=JournalEntries.GetForTrans(transactionNum);
			Assert.AreEqual(_accountIncome.Description,listJournalEntries.Single(x => x.AccountNum==_accountSavings.AccountNum).Splits);
			Assert.AreEqual(_accountSavings.Description,listJournalEntries.Single(x => x.AccountNum==_accountIncome.AccountNum).Splits);
		}

		private Transaction InsertTransfer() {
			Transaction transaction=new Transaction { UserNum=7 };
			Transactions.Insert(transaction);
			foreach(JournalEntry journalEntry in new[] {
				new JournalEntry { AccountNum=_accountChecking.AccountNum,CreditAmt=75 },
				new JournalEntry { AccountNum=_accountSavings.AccountNum,DebitAmt=75 } })
			{
				journalEntry.TransactionNum=transaction.TransactionNum;
				journalEntry.DateDisplayed=_date;
				journalEntry.Memo=journalEntry.Splits=journalEntry.CheckNumber="";
				JournalEntries.Insert(journalEntry);
			}
			return transaction;
		}

		///<summary>A payment whose type is changed to one that goes into another account.</summary>
		[TestMethod]
		public void Bug18_APaymentsAccount_DoesNotChangeOnALockedReconcile() {
			long transactionNum=LinkPayment(31,50);
			Attach(transactionNum,_accountChecking,InsertReconcile(_accountChecking,isLocked:true));
			Assert.AreEqual("Not allowed to change a transaction that is attached to a locked accounting reconcile.",Change(31,50,50,_accountSavings.AccountNum));
			Assert.AreEqual("Checking debit 50.00 credit 0.00, Patient debit 0.00 credit 50.00",Entries(transactionNum));
			Assert.AreEqual("",Change(31,50,50),"Saved without a change of type.");
			Assert.AreEqual("",Change(31,50,50,_accountChecking.AccountNum),"Another type with the same account.");
		}

		[TestMethod]
		public void APaymentsAccount_ChangesOnAnOpenReconcile_OrNone_AsBefore() {
			long transactionNum=LinkPayment(32,50);
			Assert.AreEqual("",Change(32,50,50,_accountSavings.AccountNum));
			Assert.AreEqual("Savings debit 50.00 credit 0.00, Patient debit 0.00 credit 50.00",Entries(transactionNum));
			Attach(transactionNum,_accountSavings,InsertReconcile(_accountSavings,isLocked:false));
			Assert.AreEqual("",Change(32,50,50,_accountChecking.AccountNum));
			Assert.AreEqual("Checking debit 50.00 credit 0.00, Patient debit 0.00 credit 50.00",Entries(transactionNum));
			Assert.AreEqual("",Change(32,50,50,0),"A type without an account: the transaction goes.");
			Assert.IsNull(Transactions.GetAttachedToPayment(32));
		}
		#endregion

		#region 22: a linked payment of 0.00
		[TestMethod]
		public void Bug22_ALinkedPayment_SetToZero_AndBack_KeepsBothSides() {
			long transactionNum=LinkPayment(41,50);
			Assert.AreEqual("",Change(41,50,0));
			Assert.AreEqual("Checking debit 0.00 credit 0.00, Patient debit 0.00 credit 0.00",Entries(transactionNum));
			Assert.AreEqual("",Change(41,0,60));
			Assert.AreEqual("Checking debit 60.00 credit 0.00, Patient debit 0.00 credit 60.00",Entries(transactionNum));
			Assert.AreEqual("",Change(41,60,0));
			Assert.AreEqual("",Change(41,0,-20));
			Assert.AreEqual("Checking debit 0.00 credit 20.00, Patient debit 20.00 credit 0.00",Entries(transactionNum),"A refund.");
		}

		[TestMethod]
		public void ALinkedPayment_ChangedToAnotherAmount_OrARefund_AsBefore() {
			long transactionNum=LinkPayment(42,50);
			Assert.AreEqual("",Change(42,50,80));
			Assert.AreEqual("Checking debit 80.00 credit 0.00, Patient debit 0.00 credit 80.00",Entries(transactionNum));
			Assert.AreEqual("",Change(42,80,-80));
			Assert.AreEqual("Checking debit 0.00 credit 80.00, Patient debit 80.00 credit 0.00",Entries(transactionNum));
			Assert.AreEqual("",Change(42,-80,30));
			Assert.AreEqual("Checking debit 30.00 credit 0.00, Patient debit 0.00 credit 30.00",Entries(transactionNum));
		}

		///<summary>An entry that the bug left with both amounts is not changed again: staff detach the transaction and correct it.</summary>
		[TestMethod]
		public void Bug22_AnEntryWithBothAmounts_IsRefused() {
			long transactionNum=LinkPayment(43,50);
			DataCore.NonQ("UPDATE journalentry SET DebitAmt=0,CreditAmt=0 WHERE TransactionNum="+transactionNum);
			DataCore.NonQ("UPDATE journalentry SET DebitAmt=50,CreditAmt=50 WHERE TransactionNum="+transactionNum+" AND AccountNum="+_accountIncome.AccountNum);
			StringAssert.StartsWith(Change(43,50,60),"Not able to automatically make changes in the accounting section");
			Assert.AreEqual("Checking debit 0.00 credit 0.00, Patient debit 50.00 credit 50.00",Entries(transactionNum));
		}
		#endregion

		///<summary>Edit Transaction asked for the date of a reconcile that was deleted, and ended in an error.</summary>
		[TestMethod]
		public void TheDateOfAReconcileThatWasDeleted_IsBlank_AndAnotherEntrysIsFound() {
			long transactionNum=LinkPayment(44,50);
			long reconcileNum=InsertReconcile(_accountChecking,isLocked:false);
			Attach(transactionNum,_accountChecking,reconcileNum);
			Assert.AreEqual(_date,JournalEntries.GetReconcileDate(JournalEntries.GetForTrans(transactionNum)));
			DataCore.NonQ("DELETE FROM reconcile");
			List<JournalEntry> listJournalEntries=JournalEntries.GetForTrans(transactionNum);
			Assert.IsTrue(JournalEntries.AttachedToReconcile(listJournalEntries));
			Assert.AreEqual(DateTime.MinValue,JournalEntries.GetReconcileDate(listJournalEntries));
			listJournalEntries.Single(x => x.AccountNum==_accountIncome.AccountNum).ReconcileNum=InsertReconcile(_accountIncome,isLocked:false);
			Assert.AreEqual(_date,JournalEntries.GetReconcileDate(listJournalEntries));
		}

		#region 23: the running month of the A/R graph
		private static void InsertCharge(long patNum,DateTime date,double amount) {
			DataCore.NonQ("INSERT INTO adjustment (PatNum,AdjDate,ProcDate,AdjAmt,AdjNote,DateEntry) VALUES("+patNum+","+POut.Date(date)+","+POut.Date(date)+","
				+POut.Double(amount)+",'',"+POut.Date(date)+")");
		}

		private static string Graph(DateTime dateFrom,DateTime dateTo) {
			return string.Join(", ",DashboardQueries.GetAR(dateFrom,dateTo,DashboardARs.Refresh(dateFrom)).OrderBy(x => x.DateCalc)
				.Select(x => x.BalTotal.ToString("0.00",CultureInfo.InvariantCulture)));
		}

		[TestMethod]
		public void Bug23_TheRunningMonth_IsComputedAgain_AndMonthsThatEndedAreKept() {
			DateTime dateThisMonth=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
			DateTime dateLastMonth=dateThisMonth.AddMonths(-1);
			DataCore.NonQ("INSERT INTO patient (LName,FName,AddrNote) VALUES('Synthetic','Pat','')");
			long patNum=PIn.Long(DataCore.GetScalar("SELECT MAX(PatNum) FROM patient"));
			DataCore.NonQ("UPDATE patient SET Guarantor=PatNum");
			InsertCharge(patNum,dateLastMonth.AddDays(1),100);
			InsertCharge(patNum,dateThisMonth,30);
			Assert.AreEqual("100.00, 130.00",Graph(dateLastMonth,dateThisMonth));
			InsertCharge(patNum,dateThisMonth,45);
			Assert.AreEqual("100.00, 175.00",Graph(dateLastMonth,dateThisMonth),"The new charge of this month shows.");
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM dashboardar"),"Only the month that ended is kept.");
			//A figure an earlier version stored for the running month goes, so it does not stay for good when the month ends.
			DashboardARs.Insert(new DashboardAR { DateCalc=dateThisMonth.AddMonths(1).AddDays(-1),BalTotal=130 });
			Assert.AreEqual("100.00, 175.00",Graph(dateLastMonth,dateThisMonth));
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM dashboardar"));
			//An ended month comes from what was kept, not from today's rows.
			DataCore.NonQ("UPDATE dashboardar SET BalTotal=99");
			Assert.AreEqual("99.00, 175.00",Graph(dateLastMonth,dateThisMonth));
		}
		#endregion
	}
}
