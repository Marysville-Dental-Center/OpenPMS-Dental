// ANS-TIME (docs/port-notes/ANS-TIME.md; owner, 2026-12-23: "Yes, refuse it"): the accounting lock date also holds for the transactions the program makes for
// deposits and payments. With the windows themselves, open but never seen. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class AccountingLockDbTests {
		private const string LOCKED="Locked by Administrator.";
		private static readonly DateTime _dateLock=DateTime.Today.AddDays(-30);
		private static readonly DateTime _dateLocked=DateTime.Today.AddDays(-30);//the lock date itself is locked
		private static readonly DateTime _dateOpen=DateTime.Today.AddDays(-29);
		private long _payType;
		private long _payTypeNoAccount;
		private Account _accountChecking=null!;
		private Account _accountIncome=null!;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.PaymentCreate,EnumPermType.PaymentEdit,EnumPermType.AccountModule,EnumPermType.DepositSlips);//no accounting permission
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.PaymentTypes,true);
			_payType=listDefs[0].DefNum;
			_payTypeNoAccount=listDefs[1].DefNum;
			DataCore.NonQ("UPDATE definition SET ItemValue='' WHERE Category="+POut.Int((int)DefCat.PaymentTypes));
			DataCore.NonQ("DELETE FROM transaction");
			DataCore.NonQ("DELETE FROM journalentry");
			_accountChecking=NewAccount("Checking (synthetic)",AccountType.Asset);
			_accountIncome=NewAccount("Income (synthetic)",AccountType.Income);
			AccountingAutoPays.SaveList(new List<AccountingAutoPay> { new AccountingAutoPay { PayType=_payType,PickList=_accountChecking.AccountNum.ToString() } });
			Prefs.UpdateString(PrefName.DateDepositsStarted,POut.Date(DateTime.Today.AddDays(-60),false));
			Prefs.UpdateString(PrefName.AccountingDepositAccounts,_accountChecking.AccountNum.ToString());
			Prefs.UpdateLong(PrefName.AccountingIncomeAccount,_accountIncome.AccountNum);
			Prefs.UpdateLong(PrefName.AccountingCashIncomeAccount,_accountIncome.AccountNum);
			SetLock(_dateLock);
			Cache.Refresh(InvalidType.AccountingAutoPays,InvalidType.Defs);
			Accounts.RefreshCache();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(BPayDb.SkipReason!=null) {
				return;
			}
			AccountingAutoPays.SaveList(new List<AccountingAutoPay>());
			Prefs.UpdateString(PrefName.AccountingDepositAccounts,"");
			Prefs.UpdateLong(PrefName.AccountingIncomeAccount,0);
			Prefs.UpdateLong(PrefName.AccountingCashIncomeAccount,0);
			SetLock(DateTime.MinValue);
			Cache.Refresh(InvalidType.AccountingAutoPays);
		}

		private static Account NewAccount(string description,AccountType accountType) {
			Account account=new Account { Description=description,AcctType=accountType,BankNumber="" };
			Accounts.Insert(account);
			return account;
		}

		private static void SetLock(DateTime date) {
			Prefs.UpdateString(PrefName.AccountingLockDate,date.Year<1880 ? "" : POut.Date(date,false));
			Cache.Refresh(InvalidType.Prefs);
		}

		///<summary>The accounting entries: "date debit credit", in the order they were made.</summary>
		private static string Entries() {
			return string.Join(", ",DataCore.GetTable("SELECT DateDisplayed,DebitAmt,CreditAmt FROM journalentry ORDER BY JournalEntryNum").Rows.Cast<DataRow>()
				.Select(x => (PIn.Date(x["DateDisplayed"].ToString())-DateTime.Today).Days+" "+x["DebitAmt"]+" "+x["CreditAmt"]));
		}

		private static bool HasLocked(List<string> listMessages) {
			return listMessages.Any(x => x.Contains(LOCKED));
		}

		#region Deposits
		private static List<string> SaveDeposit(Payment payment,DateTime date,bool isPrintedFirst=false) {
			return LedgerWindowRig.Run(() => {
				FormDepositEdit formDepositEdit=new FormDepositEdit(new Deposit { DateDeposit=DateTime.Today,BankAccountInfo="",Memo="",Batch="" }) { IsNew=true };
				LedgerWindowRig.WithOpen(formDepositEdit,() => {
					GridOD gridPat=LedgerWindowRig.Get<GridOD>(formDepositEdit,"gridPat");
					gridPat.SetAll(false);
					LedgerWindowRig.Get<GridOD>(formDepositEdit,"gridIns").SetAll(false);
					gridPat.SetSelected(LedgerWindowRig.Get<List<Payment>>(formDepositEdit,"_listPaymentsPat").FindIndex(x => x.PayNum==payment.PayNum),true);
					LedgerWindowRig.Call(formDepositEdit,"ComputeAmt");
					LedgerWindowRig.Get<Control>(formDepositEdit,"textDate").Text=date.ToShortDateString();
					if(isPrintedFirst) {
						Assert.AreEqual(false,LedgerWindowRig.Call(formDepositEdit,"SaveToDB"),"What Print does first.");
					}
					LedgerWindowRig.Call(formDepositEdit,"butSave_Click");
				});
			});
		}

		private static long DepositNumOf(Payment payment) {
			return Payments.GetPayment(payment.PayNum).DepositNum;
		}

		[TestMethod]
		public void ANewDeposit_InTheLockedTime_IsRefused_BeforeAnythingIsWritten() {
			Payment payment=PaymentT.MakePayment(BPayDb.CreatePatient("LockDep").PatNum,80,payType:_payType);
			string countBefore=DataCore.GetScalar("SELECT COUNT(*) FROM deposit");
			Assert.IsTrue(HasLocked(SaveDeposit(payment,_dateLocked,isPrintedFirst:true)));
			Assert.AreEqual(countBefore,DataCore.GetScalar("SELECT COUNT(*) FROM deposit"));
			Assert.AreEqual(0,DepositNumOf(payment));
			Assert.AreEqual("",Entries());
			Assert.IsFalse(HasLocked(SaveDeposit(payment,_dateOpen)));
			Assert.AreNotEqual(0,DepositNumOf(payment));
			Assert.AreEqual("-29 80 0, -29 0 80",Entries());
		}

		///<summary>Without deposit accounts, or with QuickBooks, the deposit makes no transaction in the program's own accounting.</summary>
		[TestMethod]
		public void ANewDeposit_ThatMakesNoTransaction_IsNotTouchedByTheLock() {
			Prefs.UpdateString(PrefName.AccountingDepositAccounts,"");
			Cache.Refresh(InvalidType.Prefs);
			Payment payment=PaymentT.MakePayment(BPayDb.CreatePatient("LockNoAcct").PatNum,80,payType:_payType);
			List<string> listMessages=SaveDeposit(payment,_dateLocked);
			Assert.IsFalse(HasLocked(listMessages));
			Assert.AreNotEqual(0,DepositNumOf(payment),string.Join("\n",listMessages));
			Assert.AreEqual("",Entries());
		}

		[TestMethod]
		public void ADeposit_WhoseTransactionIsLocked_IsNotDeleted() {
			Payment payment=PaymentT.MakePayment(BPayDb.CreatePatient("LockDepDel").PatNum,80,payType:_payType);
			SaveDeposit(payment,_dateOpen);
			long depositNum=DepositNumOf(payment);
			List<string> Delete() {
				return LedgerWindowRig.Run(() => {
					FormDepositEdit formDepositEdit=new FormDepositEdit(Deposits.GetOne(depositNum));
					LedgerWindowRig.WithOpen(formDepositEdit,() => LedgerWindowRig.Call(formDepositEdit,"butDelete_Click"));
				},funcAnswer:x => DialogResult.OK);
			}
			SetLock(_dateOpen);
			Assert.IsTrue(HasLocked(Delete()));
			Assert.AreEqual(depositNum,DepositNumOf(payment));
			Assert.AreEqual("-29 80 0, -29 0 80",Entries());
			SetLock(_dateLock);
			Assert.IsFalse(HasLocked(Delete()));
			Assert.AreEqual(0,DepositNumOf(payment));
			Assert.AreEqual("",Entries());
		}

		///<summary>Send QB went on with a date that is none, as 01/01/0001.</summary>
		[TestMethod]
		public void ADeposit_WithoutAValidDate_IsNotSentToQuickBooks() {
			Payment payment=PaymentT.MakePayment(BPayDb.CreatePatient("SendNoDate").PatNum,80,payType:_payType);
			SaveDeposit(payment,_dateOpen);
			long depositNum=DepositNumOf(payment);
			foreach(string date in new[] { "13/45/2026","" }) {
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormDepositEdit formDepositEdit=new FormDepositEdit(Deposits.GetOne(depositNum));
					LedgerWindowRig.WithOpen(formDepositEdit,() => {
						LedgerWindowRig.Get<Control>(formDepositEdit,"textDate").Text=date;
						LedgerWindowRig.Call(formDepositEdit,"butSendQB_Click");
						Assert.AreEqual(_dateOpen.Date,LedgerWindowRig.Get<Deposit>(formDepositEdit,"_depositCur").DateDeposit.Date);
					});
				});
				Assert.IsTrue(listMessages.Any(x => x.Contains("Please enter a valid date.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
			}
		}
		#endregion Deposits

		#region Payments
		///<summary>Works the payment window on a payment that has one split. The messages.</summary>
		private static List<string> InPayment(Patient patient,Payment payment,bool isNew,Action<FormPayment> action) {
			return LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),Payments.GetPayment(payment.PayNum),false) { IsNew=isNew };
				LedgerWindowRig.WithOpen(formPayment,() => action(formPayment));
			},funcAnswer:x => DialogResult.OK);
		}

		private static void Type(FormPayment formPayment,string control,string text) {
			LedgerWindowRig.Get<Control>(formPayment,control).Text=text;
		}

		private static string StoredNote(Payment payment) {
			return DataCore.GetScalar("SELECT PayNote FROM payment WHERE PayNum="+POut.Long(payment.PayNum));
		}

		private static List<string> SaveNew(Patient patient,Payment payment,DateTime date) {
			return InPayment(patient,payment,isNew:true,formPayment => {
				Type(formPayment,"textNote","Synthetic");
				Type(formPayment,"textDate",date.ToShortDateString());
				LedgerWindowRig.Call(formPayment,"butSave_Click");
			});
		}

		[TestMethod]
		public void ANewPayment_ThatWouldMakeATransactionInTheLockedTime_IsRefused() {
			Patient patient=BPayDb.CreatePatient("LockPay");
			Payment payment=PaymentT.MakePayment(patient.PatNum,80,payType:_payType);
			Assert.IsTrue(HasLocked(SaveNew(patient,payment,_dateLocked)));
			Assert.AreEqual("",Entries());
			Assert.AreEqual(DateTime.Today,Payments.GetPayment(payment.PayNum).PayDate.Date,"Nothing was written.");
			List<string> listMessages=SaveNew(patient,payment,_dateOpen);
			Assert.IsFalse(HasLocked(listMessages));
			Assert.AreEqual("-29 80 0, -29 0 80",Entries(),string.Join("\n",listMessages));
		}

		[TestMethod]
		public void APayment_ThatMakesNoTransaction_IsNotTouchedByTheLock() {
			Patient patient=BPayDb.CreatePatient("LockPayNo");
			Payment payment=PaymentT.MakePayment(patient.PatNum,80,payType:_payTypeNoAccount);
			List<string> listMessages=SaveNew(patient,payment,_dateLocked);
			Assert.IsFalse(HasLocked(listMessages));
			Assert.AreEqual(_dateLocked,Payments.GetPayment(payment.PayNum).PayDate.Date,string.Join("\n",listMessages));
			Assert.AreEqual("",Entries());
		}

		[TestMethod]
		public void APayment_WhoseTransactionIsLocked_KeepsItsAmount_AndIsNotDeleted() {
			Patient patient=BPayDb.CreatePatient("LockPayEdit");
			Payment payment=PaymentT.MakePayment(patient.PatNum,80,payType:_payType);
			Payments.AlterLinkedEntries(0,80,true,payment.PayNum,_accountChecking.AccountNum,_dateLocked,"Synthetic Patient");
			const string ENTRIES="-30 80 0, -30 0 80";
			Assert.AreEqual(ENTRIES,Entries());
			Assert.IsTrue(HasLocked(InPayment(patient,payment,isNew:false,formPayment => {
				Type(formPayment,"textAmount","90.00");
				LedgerWindowRig.Call(formPayment,"butSave_Click");
			})),"The amount.");
			Assert.IsTrue(HasLocked(InPayment(patient,payment,isNew:false,formPayment => LedgerWindowRig.Call(formPayment,"butDeletePayment_Click"))),"Delete.");
			Assert.AreEqual(80,Payments.GetPayment(payment.PayNum).PayAmt);
			Assert.AreEqual(ENTRIES,Entries());
			//What leaves the transaction alone is saved.
			List<string> listMessages=InPayment(patient,payment,isNew:false,formPayment => {
				Type(formPayment,"textNote","Only the note");
				LedgerWindowRig.Call(formPayment,"butSave_Click");
			});
			Assert.IsFalse(HasLocked(listMessages));
			Assert.AreEqual("Only the note",StoredNote(payment),string.Join("\n",listMessages));
			//Unlocked, it goes with its transaction.
			SetLock(DateTime.MinValue);
			InPayment(patient,payment,isNew:false,formPayment => LedgerWindowRig.Call(formPayment,"butDeletePayment_Click"));
			Assert.IsNull(Payments.GetPayment(payment.PayNum));
			Assert.AreEqual("",Entries());
		}
		#endregion Payments
	}
}
