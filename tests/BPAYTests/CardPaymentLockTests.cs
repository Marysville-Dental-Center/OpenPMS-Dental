// A card is never charged first and refused afterwards (ANS-LEDGER; docs/specs/api-ledger.md, 4.2): what can refuse the payment for its date or its account (the accounting lock with an account
// linked, the global lock date, the date limit of Payment Create) is asked before the card is run, for every processor; and once a charge is approved or a void is made, none of them keeps it from
// being recorded. The fake processors of CardChargeWindowTests.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using VendorDirectTests;

namespace BPAYTests {
	public partial class CardChargeWindowTests {
		private const string LOCKED="Locked by Administrator.";

		///<summary>Runs the action with card payments (_payType) linked to an accounting account, and puts everything back.</summary>
		private void WithAccounting(Action action) {
			string itemValues=DataCore.GetScalar("SELECT GROUP_CONCAT(ItemValue) FROM definition WHERE Category="+POut.Int((int)DefCat.PaymentTypes));
			Assert.IsNotNull(itemValues);
			Account accountChecking=new Account { Description="Checking (synthetic)",AcctType=AccountType.Asset,BankNumber="" };
			Accounts.Insert(accountChecking);
			Account accountIncome=new Account { Description="Income (synthetic)",AcctType=AccountType.Income,BankNumber="" };
			Accounts.Insert(accountIncome);
			DataCore.NonQ("DELETE FROM transaction");
			DataCore.NonQ("DELETE FROM journalentry");
			AccountingAutoPays.SaveList(new List<AccountingAutoPay> { new AccountingAutoPay { PayType=_payType,PickList=accountChecking.AccountNum.ToString() } });
			Prefs.UpdateLong(PrefName.AccountingCashIncomeAccount,accountIncome.AccountNum);
			Cache.Refresh(InvalidType.AccountingAutoPays,InvalidType.Prefs);
			Accounts.RefreshCache();
			try {
				action();
			}
			finally {
				AccountingAutoPays.SaveList(new List<AccountingAutoPay>());
				Prefs.UpdateLong(PrefName.AccountingCashIncomeAccount,0);
				SetAccountingLock(DateTime.MinValue);
				DataCore.NonQ("DELETE FROM transaction");
				DataCore.NonQ("DELETE FROM journalentry");
				Cache.Refresh(InvalidType.AccountingAutoPays);
			}
		}

		private static void SetAccountingLock(DateTime date) {
			Prefs.UpdateString(PrefName.AccountingLockDate,date.Year<1880 ? "" : POut.Date(date,false));
			Cache.Refresh(InvalidType.Prefs);
		}

		private static string CountEntries() {
			return DataCore.GetScalar("SELECT COUNT(*) FROM journalentry");
		}

		private static bool PressSaveOnAny(Form form) {
			if(form is FormEdgeExpressTrans) {
				LedgerWindowRig.Get<RadioButton>(form,"radioTerminal").Checked=true;
				LedgerWindowRig.Call(form,"FillList");
			}
			bool isPressed=PressSaveOn<FormPayConnect2>(form) || PressSaveOn<FormPaySimple>(form) || PressSaveOn<FormXchargeTrans>(form) || PressSaveOn<FormEdgeExpressTrans>(form);
			if(isPressed && form.Visible && form.DialogResult==DialogResult.None) {
				form.Close();//refused: the window stays for the user
			}
			return isPressed;
		}

		///<summary>Runs a sale of 50.00 with a processor from a new payment of this date; the messages, and how many requests the processor got.</summary>
		private (List<string> listMessages,int countSent) Charge(Patient patient,Payment payment,DateTime date,Action<FormPayment> actionCharge,Action<FormPayment>? actionAfter=null) {
			int countSent=0;
			_fakeHttpHandler.SetDefault((request,ct) => {
				countSent++;
				return System.Threading.Tasks.Task.FromResult(FakeHttpHandler.MakeResponse(HttpStatusCode.OK,PayConnectJson(REF_NUM)));
			});
			EdgeExpress.RCM.FuncDownloadForTests=x => {
				countSent++;
				return RcmJson("'RESULT':'0','RESULTMSG':'Success','APPROVEDAMOUNT':'50.00','TRANSACTIONID':'T90'");
			};
			List<string> listMessages;
			try {
				listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						LedgerWindowRig.Get<Control>(formPayment,"textDate").Text=date.ToShortDateString();
						actionCharge(formPayment);
						actionAfter?.Invoke(formPayment);
					});
				},funcDialog:PressSaveOnAny);
			}
			finally {
				EdgeExpress.RCM.FuncDownloadForTests=null;
			}
			if(System.IO.File.Exists(System.IO.Path.Combine(_folder,"ran.txt"))) {
				countSent++;//X-Charge's stand-in was started
				System.IO.File.Delete(System.IO.Path.Combine(_folder,"ran.txt"));
			}
			return (listMessages,countSent);
		}

		///<summary>Every processor set up, with a saved card of each.</summary>
		private Dictionary<string,Action<FormPayment>> SetUpEveryProcessor(Patient patient) {
			SetUpPayConnect();
			SetUpPaySimple();
			SetUpGlobalPaymentsV1();
			SetUpXCharge("RESULT=SUCCESS","TYPE=Purchase","XCTRANSACTIONID=15042617","ACCOUNT=XXXXXXXXXXXX1111","EXPIRATION=1230","APPROVEDAMOUNT=50.00");
			string pathStandIn=System.IO.Path.Combine(_folder,"XChargeStandIn.cmd");
			System.IO.File.WriteAllText(pathStandIn,System.IO.File.ReadAllText(pathStandIn).Replace("@echo off\r\n","@echo off\r\necho ran>\""+System.IO.Path.Combine(_folder,"ran.txt")+"\"\r\n"));
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1",paySimpleToken:"7300000001");
			return new Dictionary<string,Action<FormPayment>> {
				["PayConnect"]=x => x.MakePayConnectTransaction(),
				["PaySimple"]=x => x.MakePaySimpleTransaction(),
				["X-Charge"]=x => x.MakeXChargeTransaction(),
				["Global Payments V1"]=x => x.MakeEdgeExpressTransaction(),
				["Global Payments V2"]=x => {
					//its button runs exactly this before the transaction's window opens
					object isAllowed=LedgerWindowRig.Call(x,"IsTransactionAllowed",false,CreditCardSource.MeetInTheCloudTerminal)!;
					Assert.AreEqual(false,isAllowed);
				},
			};
		}

		private void AssertRefusedBeforeTheCardIsRun(string message,DateTime date,Action? actionLock=null) {
			(Patient patient,Payment payment)=NewPayment(0);
			Dictionary<string,Action<FormPayment>> dictionaryProcessors=SetUpEveryProcessor(patient);
			actionLock?.Invoke();
			foreach(KeyValuePair<string,Action<FormPayment>> pair in dictionaryProcessors) {
				(List<string> listMessages,int countSent)=Charge(patient,payment,date,x => {
					LedgerWindowRig.Get<Control>(x,"textAmount").Text="50.00";
					LedgerWindowRig.Get<List<PaySplit>>(x,"_listPaySplits").Clear();
					pair.Value(x);
				});
				string messages=pair.Key+"\n"+string.Join("\n",listMessages);
				Assert.IsTrue(listMessages.Any(x => x.Contains(message)),messages);
				Assert.AreEqual(0,countSent,"Nothing was sent. "+messages);
				StringAssert.DoesNotMatch(TerminalLog(patient.PatNum),new System.Text.RegularExpressions.Regex("approved a card"),messages);
			}
		}

		#region Asked before the card is run
		[TestMethod]
		public void AccountingLock_WithAnAccountLinked_IsAskedBeforeTheCardIsRun() {
			WithAccounting(() => AssertRefusedBeforeTheCardIsRun(LOCKED,DateTime.Today.AddDays(-5),() => SetAccountingLock(DateTime.Today.AddDays(-3))));
		}

		///<summary>Without an account the lock is not about this payment: the card is run.</summary>
		[TestMethod]
		public void AccountingLock_WithoutAnAccount_DoesNotStopTheCard() {
			(Patient patient,Payment payment)=NewPayment();
			SetUpPayConnect();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			SetAccountingLock(DateTime.Today.AddDays(-3));
			try {
				(List<string> listMessages,int countSent)=Charge(patient,payment,DateTime.Today.AddDays(-5),x => x.MakePayConnectTransaction());
				Assert.IsTrue(countSent>0,string.Join("\n",listMessages));
				AssertRecorded(payment.PayNum,50,CreditCardSource.PayConnect,REF_NUM);
			}
			finally {
				SetAccountingLock(DateTime.MinValue);
			}
		}

		[TestMethod]
		public void GlobalLockDate_IsAskedBeforeTheCardIsRun() {
			string lockDateOld=PrefC.GetString(PrefName.SecurityLockDate);
			try {
				AssertRefusedBeforeTheCardIsRun("Locked by Administrator",DateTime.Today.AddDays(-5),() => {
					Prefs.UpdateString(PrefName.SecurityLockDate,POut.Date(DateTime.Today.AddDays(-3),false));
					Cache.Refresh(InvalidType.Prefs);
				});
			}
			finally {
				Prefs.UpdateString(PrefName.SecurityLockDate,lockDateOld);
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		[TestMethod]
		public void PaymentCreatesDateLimit_IsAskedBeforeTheCardIsRun() {
			AssertRefusedBeforeTheCardIsRun("Not authorized",DateTime.Today.AddDays(-5),() => {
				DataCore.NonQ("UPDATE grouppermission SET NewerDays=2 WHERE PermType="+POut.Int((int)EnumPermType.PaymentCreate)+" AND UserGroupNum IN(SELECT UserGroupNum FROM usergroupattach "
					+"WHERE UserNum="+POut.Long(Security.CurUser.UserNum)+")");
				GroupPermissions.RefreshCache();
			});
		}
		#endregion Asked before the card is run

		#region Recorded whatever is locked afterwards
		///<summary>The books are locked while the card is run: the payment is saved all the same, without an accounting transaction, and staff are told.</summary>
		[TestMethod]
		public void Approved_ThenLocked_IsSavedWithoutItsAccountingTransaction() {
			WithAccounting(() => {
				(Patient patient,Payment payment)=NewPayment();
				SetUpPayConnect();
				CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
				(List<string> listMessages,int _)=Charge(patient,payment,DateTime.Today,x => x.MakePayConnectTransaction(),x => {
					SetAccountingLock(DateTime.Today);
					LedgerWindowRig.Call(x,"butSave_Click");
				});
				string messages=string.Join("\n",listMessages);
				Assert.IsTrue(listMessages.Any(x => x.Contains(LOCKED) && x.Contains("by hand")),messages);
				CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum),messages);
				Assert.AreEqual("0",CountEntries());
				StringAssert.Contains(TerminalLog(patient.PatNum),"without its accounting transaction");
				Assert.IsTrue(Logs(EnumPermType.PaymentCreate,patient.PatNum)!="","Save went through to its end.");
			});
		}

		///<summary>The global lock date too: the day the charge was recorded with is not refused any more; another day typed afterwards is.</summary>
		[TestMethod]
		public void Approved_ThenTheGlobalLock_IsSavedWithItsDay_NotWithAnother() {
			string lockDateOld=PrefC.GetString(PrefName.SecurityLockDate);
			(Patient patient,Payment payment)=NewPayment();
			SetUpPayConnect();
			CreateCard(patient,CreditCardSource.PayConnect,payConnectToken:"tok-1");
			DateTime datePaid=DateTime.Today.AddDays(-5);
			bool isSavedWithAnother=true;
			try {
				(List<string> listMessages,int _)=Charge(patient,payment,datePaid,x => x.MakePayConnectTransaction(),x => {
					Prefs.UpdateString(PrefName.SecurityLockDate,POut.Date(DateTime.Today.AddDays(-3),false));
					Cache.Refresh(InvalidType.Prefs);
					LedgerWindowRig.Get<Control>(x,"textDate").Text=datePaid.AddDays(-1).ToShortDateString();
					isSavedWithAnother=(bool)LedgerWindowRig.Call(x,"SavePaymentToDb")!;
					LedgerWindowRig.Get<Control>(x,"textDate").Text=datePaid.ToShortDateString();
					Assert.AreEqual(true,LedgerWindowRig.Call(x,"SavePaymentToDb"));
				});
			}
			finally {
				Prefs.UpdateString(PrefName.SecurityLockDate,lockDateOld);
				Cache.Refresh(InvalidType.Prefs);
			}
			Assert.IsFalse(isSavedWithAnother);
			CollectionAssert.AreEqual(new List<double> { 50 },Amounts(patient.PatNum));
			Assert.AreEqual(datePaid,DateOf(StoredPayment(payment.PayNum)!,"PayDate"));
		}

		///<summary>Today itself is locked: the processor has made the void, so it is recorded, without an accounting transaction.</summary>
		[TestMethod]
		public void AVoid_WhenTodayIsLocked_IsRecordedAllTheSame() {
			WithAccounting(() => {
				(Patient patient,Payment payment)=NewPayment(0);
				SetAccountingLock(DateTime.Today);
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayment formPayment=Open(patient,payment);
					LedgerWindowRig.WithOpen(formPayment,() => {
						Assert.AreEqual(true,LedgerWindowRig.Call(formPayment,"IsTransactionAllowed",true,CreditCardSource.XServer));
						LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits").Clear();
						LedgerWindowRig.Call(formPayment,"HandleVoidPayment","voided",50d,"",CreditCardSource.XServer,false);
					});
				});
				CollectionAssert.AreEqual(new List<double> { -50 },Amounts(patient.PatNum));
				Assert.AreEqual("0",CountEntries());
				Assert.IsTrue(listMessages.Any(x => x.Contains("by hand")),string.Join("\n",listMessages));
			});
		}

		///<summary>What Save may still ask after the void (here: splits that don't add up) doesn't lose it when the window is closed instead.</summary>
		[TestMethod]
		public void AVoid_WhoseSaveIsNotFinished_StaysWhenTheWindowIsClosed() {
			(Patient patient,Payment payment)=NewPayment(0);
			LedgerWindowRig.Run(() => {
				FormPayment formPayment=Open(patient,payment);
				LedgerWindowRig.WithOpen(formPayment,() => {
					List<PaySplit> listPaySplits=LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits");
					listPaySplits.Clear();
					listPaySplits.Add(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,SplitAmt=20,DatePay=DateTime.Today });
					LedgerWindowRig.Get<Control>(formPayment,"textSplitTotal").Text="20.00";
					LedgerWindowRig.Call(formPayment,"HandleVoidPayment","voided",50d,"",CreditCardSource.XServer,false);
					formPayment.Close();
				});
			});
			CollectionAssert.AreEqual(new List<double> { -50 },Amounts(patient.PatNum));
			Assert.AreEqual(-50,Splits(payment.PayNum).Sum(),0.001);
		}
		#endregion Recorded whatever is locked afterwards
	}
}
