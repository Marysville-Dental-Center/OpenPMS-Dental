// An insurance payment and its deposit (docs/specs/api-ledger.md, section 9, bugs 59 to 61): which deposit is an automatic one, what changes its amount, when it is stored, and which change of a check on a
// deposit slip is refused. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class InsPaymentDepositTests {
		private Patient _patient=null!;
		private long _payTypeIns;
		private string _showAutoDepositOld="0";

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.InsPayCreate,EnumPermType.InsPayEdit,EnumPermType.DepositSlips);
			_showAutoDepositOld=PrefC.GetString(PrefName.ShowAutoDeposit);
			Prefs.UpdateString(PrefName.ShowAutoDeposit,"1");
			Cache.Refresh(InvalidType.Prefs);
			_payTypeIns=DefT.CreateDefinition(DefCat.InsurancePaymentType,"Check "+Guid.NewGuid().ToString("N").Substring(0,6)).DefNum;
			Cache.Refresh(InvalidType.Defs);
			_patient=BPayDb.CreatePatient("Deposit");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(BPayDb.SkipReason==null) {
				Prefs.UpdateString(PrefName.ShowAutoDeposit,_showAutoDepositOld);
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		#region Setup
		private static long NewDeposit(double amount) {
			return Deposits.Insert(new Deposit { DateDeposit=DateTime.Today,Amount=amount,BankAccountInfo="",Memo="",Batch="" });
		}

		///<summary>The slip of a bank account that the setup no longer has: saving it again leaves its number whole.</summary>
		[TestMethod]
		public void AStoredDeposit_KeepsItsBankAccount() {
			const string FORMER="4111111111111111";
			Deposit deposit=Deposits.GetOne(Deposits.Insert(new Deposit { DateDeposit=DateTime.Today,Amount=50,BankAccountInfo=FORMER,Memo="",Batch="" }));
			Deposit depositOld=deposit.Copy();
			deposit.Memo="Wednesday";
			Deposits.Update(deposit,depositOld);
			deposit=Deposits.GetOne(deposit.DepositNum);
			Assert.AreEqual(FORMER,deposit.BankAccountInfo);
			Assert.AreEqual("Wednesday",deposit.Memo);
		}

		private ClaimPayment NewCheck(double amount,long depositNum=0) {
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=amount,CarrierName="Example Insurance",CheckNum="1001",BankBranch="",Note="",PayType=_payTypeIns,DepositNum=depositNum };
			ClaimPayments.Insert(claimPayment);
			return claimPayment;
		}

		private void AddPatientPayment(double amount,long depositNum) {
			Payment payment=PaymentT.MakePaymentNoSplits(_patient.PatNum,amount,DateTime.Today,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum);
			DataCore.NonQ("UPDATE payment SET DepositNum="+POut.Long(depositNum)+" WHERE PayNum="+POut.Long(payment.PayNum));
		}

		private static double AmountOf(long depositNum) {
			return Deposits.GetOne(depositNum).Amount;
		}

		private static long LastLogNum() {
			return PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX(SecurityLogNum),0) FROM securitylog"));
		}

		private static List<string> DepositLines(long logNumBefore) {
			return DataCore.GetTable("SELECT LogText FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.DepositSlips)+" AND SecurityLogNum>"+POut.Long(logNumBefore)+" ORDER BY SecurityLogNum")
				.Select().Select(x => x["LogText"].ToString()!).ToList();
		}

		private static int CountDeposits() {
			return PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM deposit"));
		}

		///<summary>Edit Insurance Payment with this payment, and the action with it open.</summary>
		private static List<string> Edit(ClaimPayment claimPayment,bool isNew,Action<FormClaimPayEdit> action,Func<string,DialogResult?>? funcAnswer=null) {
			return LedgerWindowRig.Run(() => {
				FormClaimPayEdit formClaimPayEdit=new FormClaimPayEdit(claimPayment) { IsNew=isNew };
				LedgerWindowRig.WithOpen(formClaimPayEdit,() => action(formClaimPayEdit));
			},funcAnswer);
		}

		///<summary>The amount typed (or left as it is), the field left, then Save.</summary>
		private static void LeaveAmountAndSave(FormClaimPayEdit formClaimPayEdit,string? amount=null) {
			if(amount!=null) {
				LedgerWindowRig.Get<Control>(formClaimPayEdit,"textAmount").Text=amount;
			}
			LedgerWindowRig.Call(formClaimPayEdit,"TextAmount_Leave");
			LedgerWindowRig.Call(formClaimPayEdit,"butSave_Click");
		}

		///<summary>No claim is attached to these checks: their amount differs from the claims', and staff go on.</summary>
		private static DialogResult? GoOn(string text) {
			return text.Contains("does not match Total Payments attached") ? DialogResult.OK : (DialogResult?)null;
		}
		#endregion Setup

		#region Which deposit is an automatic one (59)
		[TestMethod]
		public void HasAutoDeposit_OnlyWhenTheCheckIsAllThereIsOnIt() {
			ClaimPayment claimPaymentAlone=NewCheck(100,NewDeposit(100));
			Assert.IsTrue(ClaimPayments.HasAutoDeposit(claimPaymentAlone));
			ClaimPayment claimPaymentOnSlip=NewCheck(100,NewDeposit(130));
			AddPatientPayment(30,claimPaymentOnSlip.DepositNum);
			Assert.IsFalse(ClaimPayments.HasAutoDeposit(claimPaymentOnSlip),"With a patient payment.");
			ClaimPayment claimPaymentInBooks=NewCheck(100,NewDeposit(100));
			Transactions.Insert(new Transaction { DepositNum=claimPaymentInBooks.DepositNum,UserNum=Security.CurUser.UserNum });
			Assert.IsFalse(ClaimPayments.HasAutoDeposit(claimPaymentInBooks),"With an accounting transaction.");
		}

		///<summary>A mistyped amount went into the deposit's box too, where staff can't type: corrected, it stayed there, and Save refused the payment for good.</summary>
		[TestMethod]
		public void AMistypedAmount_IsRefused_AndCorrected_IsSaved() {
			long depositNum=NewDeposit(130);
			AddPatientPayment(30,depositNum);
			ClaimPayment claimPayment=NewCheck(100,depositNum);
			List<string> listMessages=Edit(claimPayment,false,x => {
				LedgerWindowRig.Get<Control>(x,"textNote").Text="Corrected";
				LeaveAmountAndSave(x,"1O0.00");
				Assert.AreEqual("",ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).Note,"Not saved.");
				Assert.IsFalse((bool)LedgerWindowRig.Call(x,"IsCardAllowed")!,"No card is run with it.");
				LeaveAmountAndSave(x,"100.00");
			},GoOn);
			string messages=string.Join("\n",listMessages);
			Assert.AreEqual("Corrected",ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).Note,messages);
			Assert.AreEqual(130,AmountOf(depositNum),0.001,messages);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Please fix data entry errors first.")),messages);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Please enter a valid amount.")),messages);
		}

		///<summary>A check of 100.00 with patient payments of 20.00 and 30.00 on one slip. Leaving the amount as it was and Save changes nothing about the slip.</summary>
		[TestMethod]
		public void CheckOnASlipWithPatientPayments_TheSlipKeepsItsAmount() {
			long depositNum=NewDeposit(150);
			AddPatientPayment(20,depositNum);
			AddPatientPayment(30,depositNum);
			ClaimPayment claimPayment=NewCheck(100,depositNum);
			List<string> listMessages=Edit(claimPayment,false,x => {
				LedgerWindowRig.Get<Control>(x,"textNote").Text="Checked";
				LeaveAmountAndSave(x);
			},GoOn);
			string messages=string.Join("\n",listMessages);
			Assert.AreEqual(150,AmountOf(depositNum),0.001,messages);
			Assert.AreEqual("Checked",ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).Note,messages);
			//a changed amount is refused, as the message always said
			listMessages=Edit(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum),false,x => LeaveAmountAndSave(x,"90.00"),GoOn);
			messages=string.Join("\n",listMessages);
			Assert.IsTrue(listMessages.Any(x => x.Contains("Not allowed to change the amount on checks attached to deposits.")),messages);
			Assert.AreEqual(150,AmountOf(depositNum),0.001,messages);
			Assert.AreEqual(100,ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).CheckAmt,0.001,messages);
		}

		[TestMethod]
		public void DeletingACheckOnASlipWithPatientPayments_IsRefused_AndTheSlipStays() {
			long depositNum=NewDeposit(130);
			AddPatientPayment(30,depositNum);
			ClaimPayment claimPayment=NewCheck(100,depositNum);
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => ClaimPayments.Delete(claimPayment));
			Assert.AreEqual("Not allowed to delete a payment attached to a deposit.",applicationException.Message);
			Assert.IsNotNull(Deposits.GetOne(depositNum));
			Assert.IsNotNull(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum));
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM payment WHERE DepositNum="+POut.Long(depositNum)));
			//an automatic deposit still goes with its check
			ClaimPayment claimPaymentAlone=NewCheck(100,NewDeposit(100));
			ClaimPayments.Delete(claimPaymentAlone);
			Assert.IsNull(Deposits.GetOne(claimPaymentAlone.DepositNum));
			Assert.IsNull(ClaimPayments.GetOne(claimPaymentAlone.ClaimPaymentNum));
		}

		[TestMethod]
		public void AutomaticDeposit_FollowsAChangedAmount_WithALogLine() {
			ClaimPayment claimPayment=NewCheck(100,NewDeposit(100));
			long logNumBefore=LastLogNum();
			List<string> listMessages=Edit(claimPayment,false,x => LeaveAmountAndSave(x,"90.00"),GoOn);
			string messages=string.Join("\n",listMessages);
			Assert.AreEqual(90,AmountOf(claimPayment.DepositNum),0.001,messages);
			Assert.AreEqual(90,ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).CheckAmt,0.001,messages);
			List<string> listLines=DepositLines(logNumBefore);
			Assert.AreEqual(1,listLines.Count,string.Join("\n",listLines));
			StringAssert.Contains(listLines[0],"$100.00");
			StringAssert.Contains(listLines[0],"$90.00");
		}

		///<summary>Save is the window's default button: Enter and ALT+S, with the amount still being typed, take it over as leaving the box does. The deposit kept the old amount.</summary>
		[TestMethod]
		public void AutomaticDeposit_FollowsTheAmountTypedLast_WithEnterAndWithAltS() {
			foreach(char key in new[] { '\r','s' }) {
				ClaimPayment claimPayment=NewCheck(100,NewDeposit(100));
				List<string> listMessages=Edit(claimPayment,false,x => {
					Control control=LedgerWindowRig.Get<Control>(x,"textAmount");
					control.Focus();
					control.Text="90.00";
					LedgerWindowRig.Press(control,key);
				},GoOn);
				string messages="Key "+(int)key+". "+string.Join("\n",listMessages);
				Assert.AreEqual(90,ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).CheckAmt,0.001,messages);
				Assert.AreEqual(90,AmountOf(claimPayment.DepositNum),0.001,messages);
			}
		}

		///<summary>The save is refused: the cursor is in the box again, and letters are typed there. On the button an S would save.</summary>
		[TestMethod]
		public void AfterARefusedSave_LettersGoIntoTheBox() {
			foreach(char key in new[] { '\r','s' }) {
				ClaimPayment claimPayment=NewCheck(100,NewDeposit(100));
				List<string> listMessages=Edit(claimPayment,false,x => {
					TextBox textBox=LedgerWindowRig.Get<TextBox>(x,"textAmount");
					textBox.Focus();
					textBox.Text="90.x";
					textBox.Select(4,0);
					LedgerWindowRig.Press(textBox,key);
					LedgerWindowRig.Press(textBox,'d',isAlt:false);
					LedgerWindowRig.Press(textBox,'s',isAlt:false);
					Assert.AreEqual("90.xds",textBox.Text);
					Assert.IsTrue(x.Visible);
					Assert.AreEqual(DialogResult.None,x.DialogResult);
				});
				Assert.AreEqual(1,listMessages.Count(x => x.Contains("Please fix data entry errors first.")),"Key "+(int)key+". "+string.Join("\n",listMessages));
				Assert.AreEqual(100,ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).CheckAmt,0.001);
			}
		}
		#endregion Which deposit is an automatic one (59)

		#region When the automatic deposit is stored (60)
		///<summary>Cancel to the question about the partial payment, then Save again: one deposit, with the payment on it.</summary>
		[TestMethod]
		public void SaveStoppedByAQuestion_StoresNoDeposit_AndTheNextSaveOne() {
			ClaimPayment claimPayment=NewCheck(100);
			int countBefore=CountDeposits();
			int countAfterFirst=-1;
			bool isStopped=true;
			List<string> listMessages=Edit(claimPayment,false,x => {
				LeaveAmountAndSave(x);
				countAfterFirst=CountDeposits();
				isStopped=false;
				LedgerWindowRig.Call(x,"butSave_Click");
			},text => !text.Contains("does not match Total Payments attached") ? (DialogResult?)null : isStopped ? DialogResult.Cancel : DialogResult.OK);
			string messages=string.Join("\n",listMessages);
			Assert.AreEqual(countBefore,countAfterFirst,messages);
			Assert.AreEqual(countBefore+1,CountDeposits(),messages);
			long depositNum=ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).DepositNum;
			Assert.AreNotEqual(0L,depositNum,messages);
			Assert.AreEqual(100,AmountOf(depositNum),0.001,messages);
		}

		[TestMethod]
		public void WithoutThePermissionForThePayment_NoDepositIsStored() {
			BPayDb.LogInWith(EnumPermType.DepositSlips);
			int countBefore=CountDeposits();
			ClaimPayment claimPayment=new ClaimPayment { CheckDate=DateTime.Today,CarrierName="Example Insurance",CheckNum="",BankBranch="",Note="",PayType=_payTypeIns };
			List<string> listMessages=Edit(claimPayment,true,x => LeaveAmountAndSave(x,"100.00"));
			string messages=string.Join("\n",listMessages);
			Assert.IsTrue(listMessages.Any(x => x.Contains("Not authorized")),messages);
			Assert.AreEqual(countBefore,CountDeposits(),messages);
		}

		///<summary>A deposit amount typed differently from the check's: refused in the same words as before, with no deposit stored.</summary>
		[TestMethod]
		public void AnotherDepositAmount_IsRefusedBeforeTheDepositIsStored() {
			ClaimPayment claimPayment=NewCheck(100);
			int countBefore=CountDeposits();
			List<string> listMessages=Edit(claimPayment,false,x => {
				LedgerWindowRig.Get<Control>(x,"validDoubleDepositAmt").Text="80.00";
				LedgerWindowRig.Call(x,"butSave_Click");
			},GoOn);
			string messages=string.Join("\n",listMessages);
			Assert.IsTrue(listMessages.Any(x => x.Contains("Not allowed to change the amount on checks attached to deposits.")),messages);
			Assert.AreEqual(countBefore,CountDeposits(),messages);
		}

		///<summary>The deposit was stored, and the payment then could not be: Cancel removes the deposit, unless something is on it.</summary>
		[TestMethod]
		public void Cancel_RemovesADepositWithoutItsPayment() {
			long depositNumEmpty=NewDeposit(100);
			long depositNumUsed=NewCheck(100,NewDeposit(100)).DepositNum;
			long logNumBefore=LastLogNum();
			foreach(long depositNum in new[] { depositNumEmpty,depositNumUsed }) {
				Edit(NewCheck(100),false,x => {
					LedgerWindowRig.Set(x,"_depositOld",Deposits.GetOne(depositNum));
					LedgerWindowRig.Set(x,"_depositNumInserted",depositNum);
					x.DialogResult=DialogResult.Cancel;
					x.Close();
				});
			}
			Assert.IsNull(Deposits.GetOne(depositNumEmpty));
			Assert.IsNotNull(Deposits.GetOne(depositNumUsed));
			List<string> listLines=DepositLines(logNumBefore);
			Assert.AreEqual(1,listLines.Count,string.Join("\n",listLines));
			StringAssert.Contains(listLines[0],"$100.00");
		}
		#endregion When the automatic deposit is stored (60)

		#region Saved with required fields missing
		///<summary>The Audit Trail's line belongs to the payment: its number stood in the place of a patient's, so the line was in the Audit Trail of whoever has that number. And it is only for a save that went
		///through.</summary>
		[TestMethod]
		public void SavedWithRequiredFieldsMissing_TheLineIsThePaymentsAndNoPatients() {
			void SaveWithFieldsMissing(FormClaimPayEdit formClaimPayEdit) {
				//the practice wants the check number, and there is none
				LedgerWindowRig.Set(formClaimPayEdit,"_listRequiredFields",new List<RequiredField> { new RequiredField { FieldType=RequiredFieldType.InsPayEdit,FieldName=RequiredFieldName.CheckNumber,
					ListRequiredFieldConditions=new List<RequiredFieldCondition>() } });
				LedgerWindowRig.Get<Control>(formClaimPayEdit,"textCheckNum").Text="";
				LedgerWindowRig.Call(formClaimPayEdit,"butSave_Click");
			}
			Func<string,DialogResult?> Answer(DialogResult dialogResultMismatch) => text => text.Contains("Required fields are missing") ? DialogResult.OK
				: text.Contains("does not match Total Payments attached") ? dialogResultMismatch : (DialogResult?)null;
			string GetLines(long logNumBefore) => string.Join("|",DataCore.GetTable("SELECT PatNum,FKey,LogText FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.RequiredFields)
				+" AND SecurityLogNum>"+POut.Long(logNumBefore)).Select().Select(x => x["PatNum"]+","+x["FKey"]+","+x["LogText"]));
			ClaimPayment claimPayment=NewCheck(100);
			long logNumBefore=LastLogNum();
			string messages=string.Join("\n",Edit(claimPayment,false,SaveWithFieldsMissing,Answer(DialogResult.Cancel)));
			StringAssert.Contains(messages,"Required fields are missing");
			Assert.AreEqual("",GetLines(logNumBefore),"Nothing was saved. "+messages);
			messages=string.Join("\n",Edit(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum),false,SaveWithFieldsMissing,Answer(DialogResult.OK)));
			Assert.AreEqual("0,"+claimPayment.ClaimPaymentNum+",Saved claim payment with required fields missing.",GetLines(logNumBefore),messages);
			//a new one has its number only once it is saved
			ClaimPayment claimPaymentNew=new ClaimPayment { CheckDate=DateTime.Today,CheckAmt=40,CarrierName="Example Insurance",CheckNum="1002",BankBranch="",Note="",PayType=_payTypeIns };
			logNumBefore=LastLogNum();
			messages=string.Join("\n",Edit(claimPaymentNew,true,SaveWithFieldsMissing,Answer(DialogResult.OK)));
			Assert.AreNotEqual(0,claimPaymentNew.ClaimPaymentNum,messages);
			Assert.AreEqual("0,"+claimPaymentNew.ClaimPaymentNum+",Saved claim payment with required fields missing.",GetLines(logNumBefore),messages);
		}
		#endregion Saved with required fields missing

		#region A check on a slip with several payments of both kinds (61)
		[TestMethod]
		public void Update_AddsUpEachKindOfPaymentOnce() {
			long depositNum=NewDeposit(92.30);
			AddPatientPayment(10.10,depositNum);
			AddPatientPayment(20.20,depositNum);
			NewCheck(5,depositNum);
			NewCheck(7,depositNum);
			ClaimPayment claimPayment=NewCheck(50,depositNum);
			claimPayment.Note="Nothing about the money";
			ClaimPayments.Update(claimPayment);
			Assert.AreEqual("Nothing about the money",ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).Note);
			//the slip's amount was corrected first, and the check's follows
			DataCore.NonQ("UPDATE deposit SET Amount=102.30 WHERE DepositNum="+POut.Long(depositNum));
			claimPayment.CheckAmt=60;
			ClaimPayments.Update(claimPayment);
			Assert.AreEqual(60,ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).CheckAmt,0.001);
			claimPayment.CheckAmt=70;
			ApplicationException applicationException=Assert.ThrowsExactly<ApplicationException>(() => ClaimPayments.Update(claimPayment));
			Assert.AreEqual("Not allowed to change the amount on checks attached to deposits.",applicationException.Message);
			Assert.AreEqual(60,ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).CheckAmt,0.001);
		}
		#endregion A check on a slip with several payments of both kinds (61)
	}
}
