// A payment or a payment plan that is not stored yet (docs/port-notes/MA-ROUTE-LEDGER.md): with the ledger through the OpenPMS API its number is 0 until Save, and what has no payment or no plan has
// 0 as well. Nothing of that is taken for the new one's: a transaction typed by hand in accounting, a card, a split. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.SheetFramework;
using UnitTestsCore;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string ENTRIES_BY_HAND="SELECT GROUP_CONCAT(CONCAT(DebitAmt,' ',CreditAmt) ORDER BY JournalEntryNum) FROM journalentry";

		///<summary>Payments of _payType are entered in accounting, and accounting has one transaction of 40.00 that somebody typed: entered five days ago, dated 60 days ago. Gives the bank
		///account to the action.</summary>
		private void WithAccounting(Action<Account> action) {
			DataCore.NonQ("DELETE FROM transaction");
			DataCore.NonQ("DELETE FROM journalentry");
			Account accountChecking=new Account { Description="Checking (synthetic)",AcctType=AccountType.Asset,BankNumber="" };
			Accounts.Insert(accountChecking);
			Account accountIncome=new Account { Description="Income (synthetic)",AcctType=AccountType.Income,BankNumber="" };
			Accounts.Insert(accountIncome);
			AccountingAutoPays.SaveList(new List<AccountingAutoPay> { new AccountingAutoPay { PayType=_payType,PickList=accountChecking.AccountNum.ToString() } });
			Prefs.UpdateLong(PrefName.AccountingCashIncomeAccount,accountIncome.AccountNum);
			Cache.Refresh(InvalidType.AccountingAutoPays,InvalidType.Prefs);
			Accounts.RefreshCache();
			long transactionNum=Transactions.Insert(new Transaction { UserNum=Security.CurUser.UserNum });
			DataCore.NonQ("UPDATE transaction SET DateTimeEntry="+POut.DateT(DateTime.Now.AddDays(-5))+" WHERE TransactionNum="+POut.Long(transactionNum));
			JournalEntries.Insert(new JournalEntry { TransactionNum=transactionNum,AccountNum=accountChecking.AccountNum,DateDisplayed=DateTime.Today.AddDays(-60),DebitAmt=40,Memo="",Splits="",
				CheckNumber="" });
			JournalEntries.Insert(new JournalEntry { TransactionNum=transactionNum,AccountNum=accountIncome.AccountNum,DateDisplayed=DateTime.Today.AddDays(-60),CreditAmt=40,Memo="",Splits="",
				CheckNumber="" });
			try {
				action(accountChecking);
			}
			finally {
				AccountingAutoPays.SaveList(new List<AccountingAutoPay>());
				Prefs.UpdateLong(PrefName.AccountingCashIncomeAccount,0);
				Prefs.UpdateString(PrefName.AccountingLockDate,"");
				Cache.Refresh(InvalidType.AccountingAutoPays,InvalidType.Prefs);
				DataCore.NonQ("DELETE FROM transaction");
				DataCore.NonQ("DELETE FROM journalentry");
			}
		}

		[TestMethod]
		public void ANewPayment_HasNoTransactionOfAccounting_BeforeItIsStored() {
			WithAccounting(account => {
				Assert.IsTrue(Payments.ValidateLinkedEntries(0,25,true,0,account.AccountNum),"One will be made.");
				Assert.IsFalse(Payments.ValidateLinkedEntries(0,25,true,0,0),"A payment type without an account.");
				Assert.IsNull(Transactions.GetAttachedToPayment(0));
				Assert.IsNull(Transactions.GetAttachedToDeposit(0));
			});
		}

		///<summary>The entry typed by hand is in the locked time; the new payment is of today.</summary>
		[TestMethod]
		public void ANewPayment_IsNotRefused_ForALockedEntryThatIsNotItsOwn() {
			WithAccounting(account => {
				Prefs.UpdateString(PrefName.AccountingLockDate,POut.Date(DateTime.Today.AddDays(-30),false));
				Cache.Refresh(InvalidType.Prefs);
				Payments.ValidateAccountingLock(0,25,0,account.AccountNum,DateTime.Today);
				ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => Payments.ValidateAccountingLock(0,25,0,account.AccountNum,DateTime.Today.AddDays(-40)));
				StringAssert.Contains(ex.Message,"Locked by Administrator.");
			});
		}

		[TestMethod]
		public void Routed_ANewPayment_IsSaved_WhenAccountingHasEntriesTypedByHand() {
			WithAccounting(account => WithApi(kit => {
				Patient patient=BPayDb.CreatePatient("NotStored");
				BPayDb.CreateProcedure(patient,ProcStat.C,200);
				Payment payment=MakeUnstored(patient);
				payment.PayAmt=25;
				DialogResult dialogResult=DialogResult.None;
				List<string> listMessages=LedgerWindowRig.Run(() => {
					OpenPmsDental.FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Call(formPayment,"butSave_Click");
						dialogResult=formPayment.DialogResult;
					});
				});
				string messages=string.Join("\n",listMessages);
				Assert.IsFalse(messages.Contains("accounting"),messages);
				Assert.AreEqual(DialogResult.OK,dialogResult,messages);
				CollectionAssert.AreEqual(new List<decimal> { 25m },GetAmounts(kit),messages);
				Assert.AreEqual("40 0,0 40",DataCore.GetScalar(ENTRIES_BY_HAND));
			}));
		}

		///<summary>Delete is off in the window of a new payment; what it does looks at the payment's own transaction only, all the same.</summary>
		[TestMethod]
		public void Routed_TheDeleteOfANewPayment_IsNotRefused_ForAnEntryThatIsNotItsOwn() {
			WithAccounting(account => WithApi(kit => {
				Patient patient=BPayDb.CreatePatient("NotStoredDel");
				List<string> listMessages=LedgerWindowRig.Run(() => {
					OpenPmsDental.FormPayment formPayment=Open(patient,MakeUnstored(patient));
					LedgerWindowRig.WithOpen(formPayment,() => {
						Assert.IsFalse(LedgerWindowRig.Get<Control>(formPayment,"butDeletePayment").Enabled);
						LedgerWindowRig.Call(formPayment,"butDeletePayment_Click");
					});
				},x => x.Contains("This will delete the entire payment") ? DialogResult.OK : (DialogResult?)null);
				Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
				StringAssert.Contains(listMessages[0],"This will delete the entire payment");
				Assert.AreEqual("40 0,0 40",DataCore.GetScalar(ENTRIES_BY_HAND));
			}));
		}

		///<summary>A new dynamic plan can be printed before it is saved.</summary>
		private Sheet MakeSheetOfNewPlan() {
			Patient patientOther=BPayDb.CreatePatient("OtherCard");
			CreditCardT.CreateCard(patientOther.PatNum,0,DateTime.Today,0);
			(Patient patientPaid,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patientPaid.PatNum,50,payment.PayNum,patientPaid.PriProv);
			Patient patient=BPayDb.CreatePatient("NewPlan");
			PayPlan payPlan=new PayPlan { IsNew=true,IsDynamic=true,PatNum=patient.PatNum,Guarantor=patient.PatNum,PayPlanDate=DateTime.Today,ChargeFrequency=PayPlanFrequency.Monthly,
				PayAmt=50,Note="",DatePayPlanStart=DateTime.Today.AddMonths(1) };
			Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.PaymentPlan),patient.PatNum);
			sheet.Parameters.Add(new SheetParameter(true,"payplan") { ParamValue=payPlan });
			sheet.Parameters.Add(new SheetParameter(true,"Principal") { ParamValue="0.00" });
			sheet.Parameters.Add(new SheetParameter(true,"totalFinanceCharge") { ParamValue=0d });
			sheet.Parameters.Add(new SheetParameter(true,"totalCostOfLoan") { ParamValue="0.00" });
			sheet.Parameters.Add(new SheetParameter(false,SheetDataTableUtil.ParamPayPlanChargesToCome) { ParamValue=new List<PayPlanCharge>() });
			return sheet;
		}

		///<summary>Another patient's card has no plan either.</summary>
		[TestMethod]
		public void TheSheetOfANewPlan_HasNoCardOfSomebodyElse() {
			Sheet sheet=MakeSheetOfNewPlan();
			SheetField sheetField=new SheetField { FieldName="ccNumberMaskedWithExp",FieldType=SheetFieldType.OutputText,FieldValue="" };
			sheet.SheetFields.Add(sheetField);
			SheetFiller.FillFields(sheet);
			Assert.AreEqual("",sheetField.FieldValue);
		}

		///<summary>Another patient's split has no plan either: the schedule is the row of the sums.</summary>
		[TestMethod]
		public void TheScheduleOfANewPlan_HasNoPaymentOfSomebodyElse() {
			DataTable table=SheetDataTableUtil.GetDataTableForGridType(MakeSheetOfNewPlan(),null,"PayPlanMain",null,null);
			Assert.AreEqual("0.00",string.Join(", ",table.Rows.Cast<DataRow>().Select(x => x["Payment"])));
		}

		///<summary>What reads by a plan's number finds nothing for 0.</summary>
		[TestMethod]
		public void ANewPlan_HasNoCardNoSplitAndNoCharge_BeforeItIsStored() {
			Patient patientOther=BPayDb.CreatePatient("OtherPlan");
			CreditCardT.CreateCard(patientOther.PatNum,0,DateTime.Today,0);
			(Patient patientPaid,Payment payment)=NewPayment();
			PaySplitT.CreateOne(patientPaid.PatNum,50,payment.PayNum,patientPaid.PriProv);
			long payPlanChargeNum=PayPlanCharges.Insert(new PayPlanCharge { PatNum=patientPaid.PatNum,Guarantor=patientPaid.PatNum,ChargeDate=DateTime.Today,Principal=12,Note="" });
			try {
				Assert.AreEqual(0,CreditCards.GetForPayPlan(0).Count);
				Assert.AreEqual(0,PaySplits.GetForPayPlans(new List<long> { 0 }).Count);
				Assert.AreEqual(0,PayPlanCharges.GetForPayPlan(0).Count);
			}
			finally {
				DataCore.NonQ("DELETE FROM payplancharge WHERE PayPlanChargeNum="+POut.Long(payPlanChargeNum));
			}
		}
	}
}
