// MA-ROUTE-ACCT (docs/specs/api-accounting-time-supplies.md, 4.6 and 4.9): with accounting saved through the OpenPMS API its windows store nothing before Save, and a Save that is
// refused leaves the window open as it was. The windows themselves on the scratch database (Fb2Db), with an API that does not answer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountingArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace FB2Tests {
	[TestClass]
	public class AccountingRoutedWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly EnumPermType[] _arrayPermTypes={ EnumPermType.Accounting,EnumPermType.AccountingCreate,EnumPermType.AccountingEdit };
		private readonly List<string> _listRefusals=new List<string>();

		[TestCleanup]
		public void TestCleanup() {
			SetRouted(false);
		}

		private void SetRouted(bool isRouted,int status=0,string code="no_answer",string message="The OpenPMS API does not answer.") {
			ApiRouting.FuncIsRoutedOverride=isRouted ? x => x==ApiArea.Accounting : (Func<ApiArea,bool>?)null;
			ApiRows.FuncGetSessionOverride=isRouted ? () => throw new ApiException("saveTransaction",status,code,"",message) : (Func<ApiSession>?)null;
			SetupListsL.ActionShowOverride=isRouted ? _listRefusals.Add : (Action<string>?)null;
		}

		private static T Get<T>(Form form,string field) {
			return (T)form.GetType().GetField(field,FLAGS)!.GetValue(form)!;
		}

		private static void Call(Form form,string method) {
			MethodInfo methodInfo=form.GetType().GetMethod(method,FLAGS)!;
			methodInfo.Invoke(form,methodInfo.GetParameters().Length==0 ? null : new object?[] { null,EventArgs.Empty });
			TimeCardAndAccountingWindowBugsTests.Settle();
		}

		///<summary>Every table accounting writes, as numbers.</summary>
		private static string Snapshot() {
			return string.Join(" ",new[] { "SELECT COUNT(*) FROM transaction","SELECT COUNT(*) FROM transactioninvoice","SELECT COUNT(*) FROM reconcile",
				"SELECT COALESCE(GROUP_CONCAT(JournalEntryNum,':',ReconcileNum,':',DebitAmt,':',CreditAmt ORDER BY JournalEntryNum),'none') FROM journalentry",
				"SELECT COUNT(*) FROM securitylog" }.Select(x => TimeCardAndAccountingWindowBugsTests.Scalar(x)));
		}

		[TestMethod]
		[Timeout(180000)]
		public void ANewTransaction_IsNotStoredBeforeSave_NorByOneThatIsRefused() {
			TimeCardAndAccountingWindowBugsTests.Run(_arrayPermTypes,() => {
				Account accountChecking=TimeCardAndAccountingWindowBugsTests.NewAccount("Checking (synthetic)",AccountType.Asset);
				Account accountRent=TimeCardAndAccountingWindowBugsTests.NewAccount("Rent (synthetic)",AccountType.Expense);
				string before=Snapshot();
				SetRouted(true);
				FormJournal formJournal=new FormJournal(accountChecking);
				TimeCardAndAccountingWindowBugsTests.Show(formJournal);
				Call(formJournal,"Add_Click");//the window it opens is closed at once
				Assert.AreEqual(before,Snapshot());
				FormTransactionEdit formTransactionEdit=new FormTransactionEdit(new Transaction { UserNum=Security.CurUser.UserNum },accountChecking.AccountNum) { IsNew=true };
				TimeCardAndAccountingWindowBugsTests.Show(formTransactionEdit);
				TimeCardAndAccountingWindowBugsTests.Find(formTransactionEdit,"textAmount").Text="-60.00";
				formTransactionEdit.GetType().GetField("_accountPicked",FLAGS)!.SetValue(formTransactionEdit,accountRent);
				TimeCardAndAccountingWindowBugsTests.Press(formTransactionEdit,"butSave");
				TimeCardAndAccountingWindowBugsTests.Press(formTransactionEdit,"butSave");
				Assert.AreEqual(2,_listRefusals.Count,string.Join("|",_listRefusals));
				Assert.AreEqual("None 0",formTransactionEdit.DialogResult+" "+Get<List<JournalEntry>>(formTransactionEdit,"_listJournalEntries").Count,"the simple view makes its entries again");
				Assert.AreEqual(before,Snapshot());
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AReconcile_IsNotStoredBeforeSave_AlsoNotByItsLock() {
			TimeCardAndAccountingWindowBugsTests.Run(_arrayPermTypes,() => {
				Account account=TimeCardAndAccountingWindowBugsTests.NewAccount("Checking (synthetic)",AccountType.Asset);
				Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
				Transactions.Insert(transaction);
				foreach(double debit in new[] { 40d,60d }) {
					JournalEntries.Insert(new JournalEntry { TransactionNum=transaction.TransactionNum,AccountNum=account.AccountNum,DebitAmt=debit,DateDisplayed=DateTime.Today,Memo="",
						Splits="",CheckNumber="" });
				}
				string before=Snapshot();
				SetRouted(true);
				FormReconciles formReconciles=new FormReconciles(account.AccountNum);
				TimeCardAndAccountingWindowBugsTests.Show(formReconciles);
				TimeCardAndAccountingWindowBugsTests.Press(formReconciles,"butAdd");//the window it opens is closed at once
				Assert.AreEqual(before,Snapshot());
				Reconcile reconcile=new Reconcile { ReconcileNum=AccountingSaves.ReconcileNumNew,AccountNum=account.AccountNum,DateReconcile=DateTime.Today };
				FormReconcileEdit formReconcileEdit=new FormReconcileEdit(reconcile) { IsNew=true };
				TimeCardAndAccountingWindowBugsTests.Show(formReconcileEdit);
				List<JournalEntry> listJournalEntries=Get<List<JournalEntry>>(formReconcileEdit,"_listJournalEntries");
				Assert.AreEqual(2,listJournalEntries.Count,"both are free");
				listJournalEntries.Single(x => x.DebitAmt==40).ReconcileNum=reconcile.ReconcileNum;
				TimeCardAndAccountingWindowBugsTests.Find(formReconcileEdit,"textEnd").Text="40.00";
				Call(formReconcileEdit,"FillGrid");
				OpenPmsDental.UI.CheckBox checkLocked=(OpenPmsDental.UI.CheckBox)TimeCardAndAccountingWindowBugsTests.Find(formReconcileEdit,"checkLocked");
				checkLocked.Checked=true;
				Call(formReconcileEdit,"checkLocked_Click");
				Assert.AreEqual("True 1",checkLocked.Checked+" "+Get<List<JournalEntry>>(formReconcileEdit,"_listJournalEntries").Count,"locked, it shows what it clears");
				Assert.AreEqual(before,Snapshot());
				checkLocked.Checked=false;
				Call(formReconcileEdit,"checkLocked_Click");
				Assert.AreEqual("40",string.Join(",",Get<List<JournalEntry>>(formReconcileEdit,"_listJournalEntries").Where(x => x.ReconcileNum!=0).Select(x => x.DebitAmt)));
				Assert.AreEqual(2,Get<List<JournalEntry>>(formReconcileEdit,"_listJournalEntries").Count);
				TimeCardAndAccountingWindowBugsTests.Press(formReconcileEdit,"butSave");
				Assert.AreEqual("1 None",_listRefusals.Count+" "+formReconcileEdit.DialogResult);
				formReconcileEdit.Close();
				Assert.AreEqual(before,Snapshot());
			});
		}

		///<summary>An entry that was ticked was deleted on another computer: the entries are read again, so that Save can be pressed again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AReconcile_WhoseEntryIsGone_ReadsItsEntriesAgain() {
			TimeCardAndAccountingWindowBugsTests.Run(_arrayPermTypes,() => {
				Account account=TimeCardAndAccountingWindowBugsTests.NewAccount("Checking (synthetic)",AccountType.Asset);
				Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
				Transactions.Insert(transaction);
				foreach(double debit in new[] { 40d,60d }) {
					JournalEntries.Insert(new JournalEntry { TransactionNum=transaction.TransactionNum,AccountNum=account.AccountNum,DebitAmt=debit,DateDisplayed=DateTime.Today,Memo="",
						Splits="",CheckNumber="" });
				}
				SetRouted(true,422,"wrong_account","An entry is not one of this account's.");
				FormReconcileEdit formReconcileEdit=new FormReconcileEdit(new Reconcile { ReconcileNum=AccountingSaves.ReconcileNumNew,AccountNum=account.AccountNum,DateReconcile=DateTime.Today }) { IsNew=true };
				TimeCardAndAccountingWindowBugsTests.Show(formReconcileEdit);
				List<JournalEntry> listJournalEntries=Get<List<JournalEntry>>(formReconcileEdit,"_listJournalEntries");
				listJournalEntries.ForEach(x => x.ReconcileNum=AccountingSaves.ReconcileNumNew);
				Fb2Db.Execute("DELETE FROM journalentry WHERE JournalEntryNum="+listJournalEntries.Single(x => x.DebitAmt==40).JournalEntryNum);
				TimeCardAndAccountingWindowBugsTests.Press(formReconcileEdit,"butSave");
				Assert.AreEqual("1 None",_listRefusals.Count+" "+formReconcileEdit.DialogResult);
				Assert.AreEqual("60 "+AccountingSaves.ReconcileNumNew,string.Join(",",Get<List<JournalEntry>>(formReconcileEdit,"_listJournalEntries").Select(x => x.DebitAmt+" "+x.ReconcileNum)),
					"the other tick stays");
			});
		}
	}
}
