// The accounting area (docs/specs/api-accounting.md; port note MA-ROUTE-ACCT): accounts, transactions, reconciles, the setup, the lock date, and the entries that a payment or a deposit makes.
// Accounts of the start: 1 Checking Account, 2 Cash Box, 9 Patient Fee Income, 10 to 12 expenses.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AccountingArea;
using static ApiTrialTests.Actions.LedgerWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class AccountingActions {
		private const long CHECKING=1;
		private const long CASH_BOX=2;
		private const long INCOME=9;
		private const long EXPENSE=10;
		///<summary>A key that no table has.</summary>
		private const string GONE="6999999";

		public static readonly TrialAction[] Actions=new[] {
			#region Accounts
			new TrialAction("An account is added",ArrangeNoLock,x => EditAccount(x,new Account { AcctType=AccountType.Asset,AccountColor=System.Drawing.Color.White },true,frm => {
				Type(frm,"textDescription","Example Savings");
				Type(frm,"textBankNumber","0002");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("An account in use gets another name",ArrangeTransaction,x => EditAccount(x,GetAccountToEdit(x),false,frm => Type(frm,"textDescription","Example Rent and Water"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("An account is made inactive",ArrangeAccount,x => EditAccount(x,GetAccountToEdit(x),false,
				frm => Get<WpfControls.UI.CheckBox>(frm,"checkInactive").Checked=true)) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("An account without entries is deleted",ArrangeAccount,x => EditAccount(x,GetAccountToEdit(x),false,frm => { },"butDelete_Click")) {
				User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("An account with entries cannot be deleted",ArrangeTransaction,x => EditAccount(x,GetAccountToEdit(x),false,frm => { },"butDelete_Click")) {
				User=TrialUser.Administrator,Permission=EnumPermType.Accounting,ChangesNothing="the window refuses" },
			new TrialAction("An account is saved that somebody changed meanwhile",ArrangeAccount,x => EditAccount(x,GetAccountToEdit(x),false,frm => {
				DataCore.NonQ("UPDATE account SET BankNumber='7777' WHERE AccountNum="+POut.Long(x.Keys["account"]));
				Type(frm,"textDescription","Example Rent and Water");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("The bank number of an old account is changed",ArrangeNoLock,x => EditAccount(x,GetAccountToEdit(x),false,frm => Type(frm,"textBankNumber","0003"))) {
				KindsOf="account",User=TrialUser.Administrator },
			#endregion Accounts

			#region Transactions
			new TrialAction("A check is entered",ArrangeAccount,x => AddTransaction(x,CHECKING,form => {
				Type(form,"textAmount","75.25");
				Type(form,"textMemo","Example note");
				Type(form,"textCheckNumber","1001");
				Type(form,"textPayee","Example Water Company");
				PickAccount(x,x.Keys["account"]);
				Press(form,"butChange_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.AccountingCreate },
			new TrialAction("A transaction with three entries is entered",ArrangeAccount,x => AddTransaction(x,CHECKING,form => {
				Uncheck(form,"checkSimple");
				Press(form,"checkSimple_Click");
				RemoveEntries(form);
				AddEntry(x,form,CHECKING,0,90);
				AddEntry(x,form,x.Keys["account"],60,0);
				AddEntry(x,form,EXPENSE,30,0);
				Get<OpenPmsDental.UI.CheckBox>(form,"checkNeedsReview").Checked=true;
			})) { User=TrialUser.Administrator,Permission=EnumPermType.AccountingCreate },
			new TrialAction("A new transaction is given up",ArrangeNoLock,x => AddTransaction(x,CHECKING,form => Type(form,"textAmount","75.25"),"")) {
				User=TrialUser.Administrator,Permission=EnumPermType.AccountingCreate,ChangesNothing="the window is closed without Save" },
			new TrialAction("The amount and the date of a transaction are changed",ArrangeTransaction,x => EditTransaction(x,CHECKING,form => {
				Type(form,"textAmount","52.5");
				Type(form,"textDate",DateTime.Today.AddDays(-4).ToShortDateString());
			})) { User=TrialUser.Administrator,Permission=EnumPermType.AccountingEdit,DaysAgo=5 },
			new TrialAction("A transaction gets a third entry",ArrangeTransaction,x => EditTransaction(x,CHECKING,form => {
				Uncheck(form,"checkSimple");
				Press(form,"checkSimple_Click");
				AddEntry(x,form,EXPENSE,10,0);
				AddEntry(x,form,CASH_BOX,0,10);
			})) { User=TrialUser.Administrator,Permission=EnumPermType.AccountingEdit,DaysAgo=5 },
			new TrialAction("A transaction is taken off its deposit",x => {
				ArrangeTransaction(x);
				x.Keys["deposit"]=Deposits.Insert(new Deposit { DateDeposit=DateTime.Today.AddDays(-5),Amount=40,BankAccountInfo="Example Bank 0001" });
				DataCore.NonQ("UPDATE transaction SET DepositNum="+POut.Long(x.Keys["deposit"])+" WHERE TransactionNum="+POut.Long(x.Keys["transaction"]));
			},x => EditTransaction(x,CHECKING,form => Press(form,"butAttachDep_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.AccountingEdit,DaysAgo=5 },
			new TrialAction("A transaction's document is taken off",ArrangeDocument,x => EditTransaction(x,CHECKING,form => Press(form,"butAttachInvoice_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.AccountingEdit,DaysAgo=5 },
			new TrialAction("A transaction's document is taken off, then Cancel",ArrangeDocument,x => EditTransaction(x,CHECKING,form => Press(form,"butAttachInvoice_Click"),"")) {
				User=TrialUser.Administrator,Permission=EnumPermType.AccountingEdit,DaysAgo=5 },
			new TrialAction("A transaction is deleted",ArrangeTransaction,x => EditTransaction(x,CHECKING,form => { },"butDelete_Click")) {
				User=TrialUser.Administrator,Permission=EnumPermType.AccountingEdit,DaysAgo=5 },
			new TrialAction("A reconciled transaction cannot be deleted",ArrangeReconcile,x => EditTransaction(x,CHECKING,form => { },"butDelete_Click")) {
				User=TrialUser.Administrator,Permission=EnumPermType.AccountingEdit,DaysAgo=5,ChangesNothing="the window refuses" },
			new TrialAction("A transaction is saved that somebody changed meanwhile",ArrangeTransaction,x => EditTransaction(x,CHECKING,form => {
				DataCore.NonQ("UPDATE journalentry SET Memo='From the other desk' WHERE TransactionNum="+POut.Long(x.Keys["transaction"]));
				Type(form,"textAmount","52.5");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.AccountingEdit,DaysAgo=5 },
			Without(new TrialAction("An old transaction is saved",ArrangeNoLock,x => {
				EditTransaction(x,JournalEntries.GetForTrans(x.Keys["transaction"])[0].AccountNum,form => { });
			}) { KindsOf="transaction",User=TrialUser.Administrator },(7002802,"it has no entries, so no journal lists it")),
			#endregion Transactions

			#region Reconciles
			new TrialAction("A reconcile is made and locked",ArrangeTransaction,x => AddReconcile(x,form => {
				Type(form,"textStart","0");
				Type(form,"textEnd","-40");
				Clear(x,form,x.Keys["transaction"]);
				Get<OpenPmsDental.UI.CheckBox>(form,"checkLocked").Checked=true;
				Press(form,"checkLocked_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("A new reconcile is given up",ArrangeTransaction,x => AddReconcile(x,form => Clear(x,form,x.Keys["transaction"]),"")) {
				User=TrialUser.Administrator,Permission=EnumPermType.Accounting,ChangesNothing="the window is closed without Save" },
			new TrialAction("A reconcile gets another entry",x => {
				ArrangeReconcile(x);
				x.Keys["other"]=NewTransaction(CHECKING,EXPENSE,15,4);
			},x => EditReconcile(x,form => {
				Type(form,"textEnd","-55");
				Clear(x,form,x.Keys["other"]);
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("An entry is taken off a reconcile",ArrangeReconcile,x => EditReconcile(x,form => Clear(x,form,x.Keys["transaction"]))) {
				User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("A locked reconcile is opened, changed and locked again",x => {
				ArrangeReconcile(x);
				DataCore.NonQ("UPDATE reconcile SET IsLocked=1 WHERE ReconcileNum="+POut.Long(x.Keys["reconcile"]));
			},x => EditReconcile(x,form => {
				OpenPmsDental.UI.CheckBox checkLocked=Get<OpenPmsDental.UI.CheckBox>(form,"checkLocked");
				checkLocked.Checked=false;
				Press(form,"checkLocked_Click");
				Type(form,"textStart","10");
				Type(form,"textEnd","-30");
				checkLocked.Checked=true;
				Press(form,"checkLocked_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("A reconcile is locked, then Cancel",ArrangeReconcile,x => EditReconcile(x,form => {
				Clear(x,form,x.Keys["transaction"]);
				Type(form,"textEnd","0");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkLocked").Checked=true;
				Press(form,"checkLocked_Click");
			},"")) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("A reconcile is deleted",ArrangeReconcile,x => EditReconcile(x,form => { },"butDelete_Click")) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("An entry is cleared that another reconcile cleared meanwhile",x => {
				ArrangeReconcile(x);
				x.Keys["other"]=NewTransaction(CHECKING,EXPENSE,15,4);
			},x => EditReconcile(x,form => {
				long reconcileNum=OpenPmsDentalBusiness.Crud.ReconcileCrud.Insert(new Reconcile { AccountNum=CHECKING,DateReconcile=DateTime.Today.AddDays(-1),EndingBal=-15 });
				DataCore.NonQ("UPDATE journalentry SET ReconcileNum="+POut.Long(reconcileNum)+" WHERE AccountNum="+POut.Long(CHECKING)+" AND TransactionNum="+POut.Long(x.Keys["other"]));
				Clear(x,form,x.Keys["other"]);
				Type(form,"textEnd","-55");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			#endregion Reconciles

			#region Setup
			new TrialAction("The accounts of deposits and payments are set",x => {
				ArrangeNoLock(x);
				ArrangeSetup("",0,0);
			},x => {
				using FormAccountingSetup formAccountingSetup=new FormAccountingSetup();
				Show(x,formAccountingSetup,form => {
					PickAccount(x,CHECKING);
					Press(form,"butAdd_Click");
					PickAccount(x,INCOME);
					Press(form,"butChange_Click");
					PickAccount(x,INCOME);
					Press(form,"butChangeCash_Click");
					x.Windows[nameof(FormAccountingAutoPayEdit)]=autoPay => {
						Get<OpenPmsDental.UI.ComboBox>(autoPay,"comboPayType").SetSelectedDefNum(CASH);
						PickAccount(x,CASH_BOX);
						Press(autoPay,"butAdd_Click");
						Press(autoPay,"butOK_Click");
					};
					Press(form,"butAddPay_Click");
				});
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("An account of the deposits is taken off the setup",x => {
				ArrangeNoLock(x);
				ArrangeSetup("1,2",INCOME,INCOME);
			},x => {
				using FormAccountingSetup formAccountingSetup=new FormAccountingSetup();
				Show(x,formAccountingSetup,form => {
					Pick(form,"listAccountsDep",1);
					Press(form,"butRemove_Click");
				});
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("The QuickBooks setup is saved",x => {
				ArrangeNoLock(x);
				SetPrefs((PrefName.QuickBooksDepositAccounts,"Example Checking,Example Cash"),(PrefName.QuickBooksIncomeAccount,"Example Income"));
			},x => {
				using FormQuickBooksSetup formQuickBooksSetup=new FormQuickBooksSetup();
				Show(x,formQuickBooksSetup,form => {
					Type(form,"textCompanyFileQB","C:\\Example\\example.qbw");
					Get<OpenPmsDental.UI.CheckBox>(form,"checkQuickBooksClassRefsEnabled").Checked=true;
					Pick(form,"listBoxDepositAccountsQB",1);
					Press(form,"butRemoveDepositQB_Click");
				});
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialAction("The lock date of accounting is set",ArrangeNoLock,x => LockAccounting(x,frm => Type(frm,"textVDate",DateTime.Today.AddYears(-1).ToShortDateString()))) {
				User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin },
			new TrialAction("The lock date of accounting is saved without a change",x => SetPrefs((PrefName.AccountingLockDate,POut.Date(DateTime.Today.AddYears(-1),false))),x => LockAccounting(x,frm => { })) {
				User=TrialUser.Administrator,Permission=EnumPermType.SecurityAdmin },
			new TrialAction("A transaction before the lock date is not saved",x => {
				ArrangeAccount(x);
				SetPrefs((PrefName.AccountingLockDate,POut.Date(DateTime.Today.AddDays(-2),false)));
			},x => AddTransaction(x,CHECKING,form => {
				Type(form,"textDate",DateTime.Today.AddDays(-5).ToShortDateString());
				Type(form,"textAmount","75.25");
				PickAccount(x,x.Keys["account"]);
				Press(form,"butChange_Click");
			})) { User=TrialUser.Administrator,ChangesNothing="the window refuses" },
			#endregion Setup

			#region What payments and deposits enter
			new TrialAction("A cash payment makes its entries",ArrangeLinked,x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","25");
				Pick(form,"listPayType","Cash");
				Press(form,"listPayType_Click");
				AddSplit(x,form,25);
			})) { User=TrialUser.Administrator,Permission=EnumPermType.PaymentCreate },
			new TrialAction("A deposit makes its entries",x => {
				ArrangeLinked(x);
				x.Keys["payment"]=NewPayment(x.Keys["patient"],100,x.Keys["procedure"],daysAgo:2);
			},x => {
				Deposit deposit=new Deposit { DateDeposit=DateTime.Today,BankAccountInfo="Example Bank 0001" };
				using FormDepositEdit formDepositEdit=new FormDepositEdit(deposit) { IsNew=true };
				Show(x,formDepositEdit,form => {
					Type(form,"textDateStart",DateTime.Today.AddDays(-2).ToShortDateString());
					Press(form,"butRefresh_Click");
				});
				x.Say("Entries",DataCore.GetScalar("SELECT COUNT(*) FROM journalentry j INNER JOIN transaction t ON t.TransactionNum=j.TransactionNum WHERE t.DepositNum="+POut.Long(deposit.DepositNum)
					+" AND t.DepositNum>0"));
			}) { User=TrialUser.Administrator,Permission=EnumPermType.DepositSlips },
			#endregion What payments and deposits enter

			#region Database Maintenance; last, because they put right what the others need wrong
			MakeCheck(nameof(DatabaseMaintenances.JournalEntryInvalidAccountNum),"UPDATE journalentry SET AccountNum="+GONE+" WHERE TransactionNum={transaction} AND DebitAmt>0"),
			MakeCheck(nameof(DatabaseMaintenances.JournalEntryInvalidTransactionNum),"DELETE FROM transaction WHERE TransactionNum={transaction}"),
			#endregion Database Maintenance
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two reconciles clear one entry",x => {
				ArrangeTransaction(x);
				x.Keys["first"]=Reconciles.Insert(new Reconcile { AccountNum=CHECKING,DateReconcile=DateTime.Today,EndingBal=-40 });
				x.Keys["second"]=Reconciles.Insert(new Reconcile { AccountNum=CHECKING,DateReconcile=DateTime.Today,EndingBal=-40 });
			},x => InRace(x,() => ClearFor(x,"first")),x => InRace(x,() => ClearFor(x,"second")),x => x.Say("Entries of the account that a reconcile cleared",DataCore.GetScalar("SELECT COUNT(*) FROM journalentry WHERE TransactionNum="
				+POut.Long(x.Keys["transaction"])+" AND ReconcileNum>0"))) { User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
			new TrialRace("A transaction is deleted beside a reconcile that clears it",x => {
				ArrangeTransaction(x);
				x.Keys["first"]=Reconciles.Insert(new Reconcile { AccountNum=CHECKING,DateReconcile=DateTime.Today,EndingBal=-40 });
			},x => InRace(x,() => ClearFor(x,"first")),x => InRace(x,() => EditTransaction(x,CHECKING,form => { },"butDelete_Click"),isRefusalSaid:true),x => x.Say("Entries that a reconcile cleared of no transaction",
				DataCore.GetScalar("SELECT COUNT(*) FROM journalentry WHERE ReconcileNum="+POut.Long(x.Keys["first"])+" AND TransactionNum NOT IN (SELECT TransactionNum FROM transaction)"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.Accounting },
		};

		#region Rows
		private static void ArrangeNoLock(TrialContext trialContext) {
			SetPrefs((PrefName.AccountingLockDate,""));
			Accounts.RefreshCache();
		}

		private static void ArrangeAccount(TrialContext trialContext) {
			ArrangeNoLock(trialContext);
			//Accounts are found by name in the pick list, so each action has one of its own.
			trialContext.Keys["account"]=OpenPmsDentalBusiness.Crud.AccountCrud.Insert(new Account { Description="Example Rent",AcctType=AccountType.Expense,BankNumber="",
				AccountColor=System.Drawing.Color.White });
			Accounts.RefreshCache();
		}

		///<summary>A check of 40.00 for the action's account, five days ago.</summary>
		private static void ArrangeTransaction(TrialContext trialContext) {
			ArrangeAccount(trialContext);
			trialContext.Keys["transaction"]=NewTransaction(CHECKING,trialContext.Keys["account"],40,5);
		}

		private static long NewTransaction(long accountNumFrom,long accountNumTo,double amount,int daysAgo) {
			long transactionNum=Transactions.Insert(new Transaction { UserNum=Security.CurUser.UserNum });
			JournalEntries.Insert(new JournalEntry { TransactionNum=transactionNum,DateDisplayed=DateTime.Today.AddDays(-daysAgo),AccountNum=accountNumFrom,CreditAmt=amount,Memo="Example note",
				Splits=Accounts.GetDescript(accountNumTo),CheckNumber="",Payee="",Notes="" });
			JournalEntries.Insert(new JournalEntry { TransactionNum=transactionNum,DateDisplayed=DateTime.Today.AddDays(-daysAgo),AccountNum=accountNumTo,DebitAmt=amount,Memo="Example note",
				Splits=Accounts.GetDescript(accountNumFrom),CheckNumber="",Payee="",Notes="" });
			return transactionNum;
		}

		private static void ArrangeReconcile(TrialContext trialContext) {
			ArrangeTransaction(trialContext);
			trialContext.Keys["reconcile"]=Reconciles.Insert(new Reconcile { AccountNum=CHECKING,DateReconcile=DateTime.Today.AddDays(-2),StartingBal=0,EndingBal=-40 });
			DataCore.NonQ("UPDATE journalentry SET ReconcileNum="+POut.Long(trialContext.Keys["reconcile"])+" WHERE AccountNum="+POut.Long(CHECKING)+" AND TransactionNum="
				+POut.Long(trialContext.Keys["transaction"]));
		}

		private static void ArrangeDocument(TrialContext trialContext) {
			ArrangeTransaction(trialContext);
			trialContext.Keys["transactioninvoice"]=TransactionInvoices.Insert(new TransactionInvoice { FileName="example.txt",InvoiceData=Convert.ToBase64String(new byte[] { 1,2,3 }),FilePath="" });
			Transactions.UpdateInvoiceNum(trialContext.Keys["transaction"],trialContext.Keys["transactioninvoice"]);
		}

		private static void ArrangeSetup(string deposits,long accountNumIncome,long accountNumCashIncome) {
			SetPrefs((PrefName.AccountingDepositAccounts,deposits),(PrefName.AccountingIncomeAccount,accountNumIncome==0 ? "" : POut.Long(accountNumIncome)),
				(PrefName.AccountingCashIncomeAccount,accountNumCashIncome==0 ? "" : POut.Long(accountNumCashIncome)));
			AccountingAutoPays.SaveList(accountNumCashIncome==0 ? new List<AccountingAutoPay>() : new List<AccountingAutoPay> { new AccountingAutoPay { PayType=CASH,PickList=POut.Long(CASH_BOX) } });
			AccountingAutoPays.RefreshCache();
		}

		///<summary>A family at a practice where cash and deposits make entries.</summary>
		private static void ArrangeLinked(TrialContext trialContext) {
			ArrangeNoLock(trialContext);
			ArrangeSetup("1",INCOME,INCOME);
			ArrangeFamily(trialContext);
		}
		#endregion Rows

		#region Clicks
		///<summary>As the Chart of Accounts hands it to the window; the list in memory has no bank number when it comes from the API.</summary>
		private static Account GetAccountToEdit(TrialContext trialContext) {
			return OpenPmsDentalBusiness.Api.AccountingArea.AccountingReads.GetChart(DateTime.Today,true).GetAccount(trialContext.Keys["account"])!;
		}

		private static void EditAccount(TrialContext trialContext,Account account,bool isNew,Action<object> action,string close="butSave_Click") {
			FrmAccountEdit frmAccountEdit=new FrmAccountEdit(account) { IsNew=isNew };
			trialContext.Windows[nameof(FrmAccountEdit)]=form => {
				object frm=GetWindow(form);
				action(frm);
				Press(frm,close);
			};
			frmAccountEdit.ShowDialog();
			trialContext.Say("Saved",frmAccountEdit.IsDialogOK);
		}

		///<summary>What the list of accounts gives back the next time it opens.</summary>
		private static void PickAccount(TrialContext trialContext,long accountNum) {
			trialContext.Windows[nameof(FormAccountPick)]=form => {
				GridOD gridOD=Get<GridOD>(form,"gridMain");
				int index=gridOD.ListGridRows.ToList().FindIndex(x => ((Account)x.Tag).AccountNum==accountNum);
				if(index<0) {
					throw new InvalidOperationException("The list of accounts does not have the account.");
				}
				gridOD.SetSelected(index,true);
				Press(form,"butOK_Click");
			};
		}

		///<summary>Add of an account's journal (FormJournal.Add_Click).</summary>
		private static void AddTransaction(TrialContext trialContext,long accountNum,Action<Form> action,string close="butSave_Click") {
			Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
			if(!AccountingCalls.IsOn()) {
				Transactions.Insert(transaction);
			}
			using FormTransactionEdit formTransactionEdit=new FormTransactionEdit(transaction,accountNum) { IsNew=true };
			if(Show(trialContext,formTransactionEdit,action,close)==DialogResult.Cancel && !AccountingCalls.IsOn()) {
				Transactions.Delete(transaction);
			}
			SayBalances(trialContext);
		}

		private static void EditTransaction(TrialContext trialContext,long accountNum,Action<Form> action,string close="butSave_Click") {
			using FormTransactionEdit formTransactionEdit=new FormTransactionEdit(Transactions.GetTrans(trialContext.Keys["transaction"]),accountNum);
			Show(trialContext,formTransactionEdit,action,close);
			SayBalances(trialContext);
		}

		private static void AddEntry(TrialContext trialContext,Form formTransaction,long accountNum,double debit,double credit) {
			trialContext.Windows[nameof(FormJournalEntryEdit)]=form => {
				PickAccount(trialContext,accountNum);
				Press(form,"butChange_Click");
				if(debit>0) {
					Type(form,"textDebit",debit.ToStringNetFx("F2"));
				}
				if(credit>0) {
					Type(form,"textCredit",credit.ToStringNetFx("F2"));
				}
				Press(form,"butSave_Click");
			};
			Press(formTransaction,"butAdd_Click");
		}

		///<summary>The window makes two empty entries when Simple View is taken off; staff delete them, one by one, by a double click.</summary>
		private static void RemoveEntries(Form formTransaction) {
			Get<List<JournalEntry>>(formTransaction,"_listJournalEntries").Clear();
			Press(formTransaction,"FillCompound");
		}

		private static void Uncheck(Form form,string check) {
			Get<OpenPmsDental.UI.CheckBox>(form,check).Checked=false;
		}

		///<summary>Add of the account's list of reconciles (FormReconciles.butAdd_Click).</summary>
		private static void AddReconcile(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			Reconcile reconcile=new Reconcile { DateReconcile=DateTime.Today,AccountNum=CHECKING };
			if(AccountingCalls.IsOn()) {
				reconcile.ReconcileNum=AccountingSaves.ReconcileNumNew;
			}
			else {
				Reconciles.Insert(reconcile);
			}
			using FormReconcileEdit formReconcileEdit=new FormReconcileEdit(reconcile) { IsNew=true };
			Show(trialContext,formReconcileEdit,action,close);
		}

		private static void EditReconcile(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			using FormReconcileEdit formReconcileEdit=new FormReconcileEdit(Reconciles.GetOne(trialContext.Keys["reconcile"]));
			Show(trialContext,formReconcileEdit,action,close);
		}

		///<summary>A click on the X of the line of this transaction.</summary>
		private static void Clear(TrialContext trialContext,Form form,long transactionNum) {
			int index=Get<List<JournalEntry>>(form,"_listJournalEntries").FindIndex(x => x.TransactionNum==transactionNum);
			if(index<0) {
				throw new InvalidOperationException("The reconcile does not list the transaction.");
			}
			Press(form,"gridMain_CellClick",Get<GridOD>(form,"gridMain"),new ODGridClickEventArgs(4,index,MouseButtons.Left));
		}

		private static void ClearFor(TrialContext trialContext,string reconcile) {
			trialContext.Keys["reconcile"]=trialContext.Keys[reconcile];
			EditReconcile(trialContext,form => {
				//Staff clear what the window lists: nothing when the other one was first.
				if(Get<List<JournalEntry>>(form,"_listJournalEntries").Any(x => x.TransactionNum==trialContext.Keys["transaction"])) {
					Clear(trialContext,form,trialContext.Keys["transaction"]);
				}
			});
		}

		///<summary>Of the two at once only the rows and what is said afterwards are compared: who is second in a row does not see the entry, who is at the same time sees it and is refused.
		///isRefusalSaid: that somebody else changed it meanwhile is kept, for a race whose rows alone do not show it.</summary>
		private static void InRace(TrialContext trialContext,Action action,bool isRefusalSaid=false) {
			Accounts.RefreshCache();//as the signal of the new account tells the other computer
			action();
			trialContext.Said.RemoveAll(x => !x.Contains(SideHost.FAILED) && !(isRefusalSaid && x.Contains("changed on another computer")));
		}

		///<summary>Lock of the accounting window (FormAccounting.menuItemLock_Click).</summary>
		private static void LockAccounting(TrialContext trialContext,Action<object> action) {
			FrmAccountingLock frmAccountingLock=new FrmAccountingLock();
			trialContext.Windows[nameof(FrmAccountingLock)]=form => {
				object frm=GetWindow(form);
				action(frm);
				Press(frm,"butSave_Click");
			};
			frmAccountingLock.ShowDialog();
			if(frmAccountingLock.IsDialogOK && !AccountingCalls.IsOn()) {
				SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"Accounting Lock Changed");
			}
			trialContext.Say("Locked until",PrefC.GetDate(PrefName.AccountingLockDate).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
		}

		///<summary>What each account has, and that every transaction balances by itself.</summary>
		private static void SayBalances(TrialContext trialContext) {
			trialContext.Say("Checking Account",Accounts.GetBalance(CHECKING,AccountType.Asset).ToStringNetFx("F2"));
			if(trialContext.Keys.TryGetValue("transaction",out long transactionNum)) {
				List<JournalEntry> listJournalEntries=JournalEntries.GetForTrans(transactionNum);
				trialContext.Say("Debits and credits of the transaction",listJournalEntries.Sum(x => x.DebitAmt).ToStringNetFx("F2")+" and "+listJournalEntries.Sum(x => x.CreditAmt).ToStringNetFx("F2"));
			}
		}

		private static TrialAction MakeCheck(string check,string command) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				ArrangeTransaction(x);
				DataCore.NonQ(command.Replace("{transaction}",POut.Long(x.Keys["transaction"])));
			},x => {
				try {
					x.Say("The window's text",typeof(DatabaseMaintenances).GetMethod(check)!.Invoke(null,new object[] { true,DbmMode.Fix }));
				}
				catch(TargetInvocationException ex) when(ex.InnerException!=null) {
					ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}
		#endregion Clicks
	}
}
