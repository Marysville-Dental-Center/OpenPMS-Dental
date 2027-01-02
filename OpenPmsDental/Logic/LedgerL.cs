// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, section 7): what the ledger's windows share when their saves go through the OpenPMS API: a refusal shown, with the window left open, and a question
// the API asks that the window did not.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class LedgerL {
		///<summary>Runs a save or a delete through the API. A refusal is shown and false is returned: the window stays open, and the same button sends the same save again. funcGetText: the window's own words for a
		///refusal, "" for those of the API.</summary>
		public static bool TrySave(IWin32Window? owner,Action actionSave,Action<EnteredSince>? actionSame=null,Func<ApiException,string>? funcGetText=null) {
			try {
				Cursor.Current=Cursors.WaitCursor;
				actionSave();
				return true;
			}
			catch(ApiSameEnteredException ex) {
				if(actionSame!=null) {
					actionSame(ex.Entered);
				}
				else if(ex.Code==EnteredAgain.CodeEnteredAgain) {//one of several in this window
					MessageBox.Show(owner,Lan.g("Ledger","The first one stays. Nothing of this window was saved: take that one out of it before you save the others."));
				}
				else {
					MessageBox.Show(owner,Lan.g("Ledger","The one that was entered since stays. What is in this window was not saved: close it without saving."));
				}
				return false;
			}
			catch(ApiException ex) {
				string text=ex is ApiConfirmDeclinedException ? "" : funcGetText?.Invoke(ex)??"";
				if(text=="") {
					ShowRefusal(owner,ex);
				}
				else {
					MessageBox.Show(owner,text);
				}
				return false;
			}
			finally {
				Cursor.Current=Cursors.Default;
			}
		}

		///<summary>As TrySave, for what was typed in a window that is closed by now: after no answer it asks whether to send the same save again (MoneySaves.TryAgain). textAfterNo: what staff read when they don't.</summary>
		public static bool TrySaveClosed(IWin32Window? owner,Func<bool> funcSend,string textAfterNo) {
			return TrySave(owner,() => MoneySaves.TryAgain(funcSend,x => ClaimL.AskSaveAgain(owner,x)),funcGetText:x => MoneySaves.IsMaybeUnfinished(x) ? textAfterNo : "");
		}

		///<summary>Whether a box has something in it that is no number, of which PIn.Double makes 0. An empty one is no mistake.</summary>
		public static bool IsNoNumber(string text) {
			return !string.IsNullOrWhiteSpace(text) && !double.TryParse(text,out double _);
		}

		///<summary>The windows of payments, payment plans, adjustments and cards are read through the OpenPMS API (READS-PAYMENTS), as they are since version 1.0.</summary>
		public static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Ledger);

		///<summary>Reads through the API off the window's thread. Null when it could not be read, with the reason in words for the user.</summary>
		public static async System.Threading.Tasks.Task<(T? value,string textFailed)> TryReadAsync<T>(Func<T> funcRead) where T:class {
			try {
				return (await System.Threading.Tasks.Task.Run(funcRead),"");
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-PAYMENTS: "+ex.ToLogLine());
				return (null,LedgerCalls.GetUserText(ex));
			}
		}

		///<summary>Shows a refusal; nothing for a save the user stopped.</summary>
		public static void ShowRefusal(IWin32Window? owner,ApiException apiException) {
			if(apiException is ApiConfirmDeclinedException) {
				return;
			}
			string text=LedgerCalls.GetUserText(apiException);
			if(text!="") {
				MessageBox.Show(owner,text);
			}
		}

		///<summary>A question of the API that the window has not asked, for example because someone else changed the account while it was open: in the program's words, OK or Cancel; Yes and No, or a
		///list, where the API offers them. Null to stop.</summary>
		public static string? Ask(ApiQuestion apiQuestion) {
			if(apiQuestion.EnteredSince!=null) {
				EnteredSinceQuestion enteredSinceQuestion=EnteredSinceQuestion.Make(apiQuestion.EnteredSince,apiQuestion.Saved);
				using FormCardTransactionSettle formCardTransactionSettle=new FormCardTransactionSettle(enteredSinceQuestion);
				return formCardTransactionSettle.ShowDialog()==DialogResult.OK ? enteredSinceQuestion.Answer : null;
			}
			string title=apiQuestion.Code==AdjustmentSaves.CodeOverpaidProcedure || apiQuestion.Code==AdjustmentSaves.CodeOverpaidProcedures
				? Lan.g("FormAdjust","Overpaid Procedure Warning") : "";
			if(apiQuestion.Choices.Count==2 && apiQuestion.Choices[0].value==LedgerCalls.Yes) {//a No goes back, as Cancel
				return MessageBox.Show(ClaimsAreaRouted.GetQuestionText(apiQuestion),title,MessageBoxButtons.OKCancel,MessageBoxIcon.None,
					QuestionDefaults.IsNo(apiQuestion.Code) ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1)==DialogResult.OK ? LedgerCalls.Yes : null;
			}
			return ClaimsApiQuestionL.Ask(apiQuestion);
		}

		///<summary>Opens the payment, adjustment or saved card that was entered since.</summary>
		public static void OpenEntered(Form owner,EnteredSince enteredSince) {
			switch(enteredSince.Kind) {
				case EnteredKind.Payment:
					PortalPaymentL.OpenPayment(owner,enteredSince.Num);
					return;
				case EnteredKind.Adjustment:
					using(FormAdjust? formAdjust=FormAdjust.CreateFor(enteredSince.Num)) {
						if(formAdjust==null) {
							MsgBox.Show(owner,"This adjustment no longer exists.");
							return;
						}
						formAdjust.ShowDialog();
					}
					return;
				default:
					CreditCard? creditCard=null;
					if(!TrySave(owner,() => creditCard=IsReadThroughApi ? SavedCards.ReadOne(enteredSince.Num) : CreditCards.GetOne(enteredSince.Num))) {
						return;
					}
					if(creditCard==null) {
						MsgBox.Show(owner,"This card no longer exists.");
						return;
					}
					using(FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(Patients.GetPat(creditCard.PatNum)) { CreditCardCur=creditCard }) {
						formCreditCardEdit.ShowDialog();
					}
					return;
			}
		}

		///<summary>For the windows of a payment plan. patientChosen: who was chosen in the window as the guarantor and is not in its answer; read when it is somebody else. Null when that failed, which is said.</summary>
		public static Patient? FindPatient(IWin32Window? owner,PayPlanEditData payPlanEditData,long patNum,ref Patient? patientChosen) {
			return FindPatient(owner,payPlanEditData,patNum,ref patientChosen,out bool _);
		}

		///<summary>hasNoChart: the answer is that there is no such chart (any more). False when it could not be read.</summary>
		private static Patient? FindPatient(IWin32Window? owner,PayPlanEditData payPlanEditData,long patNum,ref Patient? patientChosen,out bool hasNoChart) {
			hasNoChart=false;
			if(patNum==0) {
				return new Patient();//as Patients.GetLim; the guarantor of an insurance plan can be nobody
			}
			Patient? patient=payPlanEditData.GetPatient(patNum)??(patientChosen?.PatNum==patNum ? patientChosen : null);
			if(patient==null && TrySave(owner,() => patient=ApiRows.Get<Patient>(patNum))) {
				patientChosen=patient;
				hasNoChart=patient==null;
			}
			return patient;
		}

		///<summary>For the box that shows a plan's signature: the key as PayPlans.GetKeyDataForSignature and the API make it, for the plan as the window has it now. A guarantor without a chart counts with an
		///empty name, as there: a plan that was signed since then is valid with that key. "" when the guarantor could not be read, which is said.</summary>
		public static string GetPayPlanSignatureKey(IWin32Window? owner,PayPlanEditData payPlanEditData,OpenPmsDentalBusiness.PayPlan payPlan,Patient? patient,ref Patient? patientChosen) {
			Patient? patientGuarantor=FindPatient(owner,payPlanEditData,payPlan.Guarantor,ref patientChosen,out bool hasNoChart);
			if(patientGuarantor==null && !hasNoChart) {
				return "";
			}
			return PayPlans.GetHashStringForSignature(PayPlans.GetKeyDataStringForSignature(payPlan,patient??new Patient(),patientGuarantor??new Patient()));
		}

		///<summary>READS-BILLING: opens the window of a payment that a list names. False when the payment was deleted, or cannot be read now, which is shown.</summary>
		public static bool OpenPayment(IWin32Window owner,long payNum) {
			Payment? payment=null;
			Patient? patient=null;
			Family family=new Family();
			void read() {
				payment=IsReadThroughApi ? ApiRows.Get<Payment>(payNum) : Payments.GetPayment(payNum);
				patient=payment==null ? null : Patients.GetPat(payment.PatNum);
				family=patient==null ? family : Patients.GetFamily(patient.PatNum);//also for who may not see the birth dates
			}
			if(!IsReadThroughApi) {
				read();
			}
			else if(!TrySave(owner,read)) {
				return false;
			}
			if(payment==null || patient==null) {//The payment has been deleted
				MsgBox.Show(owner,"This payment no longer exists.");
				return false;
			}
			using FormPayment formPayment=new FormPayment(patient,family,payment,false);
			formPayment.ShowDialog();
			return true;
		}

		///<summary>What Edit Payment Plan Charge left: the charge changed or deleted. False when it was refused, which is shown.</summary>
		public static bool TrySavePayPlanCharge(IWin32Window? owner,PayPlanCharge payPlanCharge,PayPlanCharge payPlanChargeOld,bool isDeleted) {
			int countNotDeleted=0;
			List<PayPlanCharge> listPayPlanChargesDeleted=new List<PayPlanCharge> { payPlanCharge };
			bool Send() {
				if(isDeleted) {
					countNotDeleted=PayPlanSaves.DeleteCharges(listPayPlanChargesDeleted,Ask).Count;
				}
				else {
					PayPlanSaves.UpdateCharge(payPlanCharge,payPlanChargeOld,Ask);
				}
				return true;
			}
			//The charge's window is closed by now: there is no button to press again.
			if(!TrySaveClosed(owner,Send,Lan.g("FormPayPlanChargeEdit","It isn't known whether this charge was changed or deleted. Look at the plan again in a minute, before you change it once more."))) {
				return false;
			}
			if(countNotDeleted>0) {//paid since the window opened
				MessageBox.Show(owner,Lan.g("FormPayPlanChargeEdit",PayPlanReckoning.IsServed() ? PayPlanStandingWords.TextPaidInFull : "Cannot delete charges with payments attached."));
			}
			return countNotDeleted==0;
		}

		///<summary>Whether the last save of this object got no answer. From memory: nothing is asked.</summary>
		public static bool IsUnfinished(object saved) {
			return LedgerCalls.IsUnfinished(saved);
		}

		///<summary>When a window closes without saving: a save that got no answer may have been done. True when staff close it all the same, or there is none. patientName: for the message after a forced log-off, when the
		///window's title does not have it.</summary>
		public static bool IsCloseConfirmed(Form owner,object saved,string patientName="") {
			return IsCloseConfirmed(owner,LedgerCalls.IsUnfinished(saved),patientName);
		}

		///<summary>isUnfinished: the window's last save got no answer. isNoFirst: Enter stays in the window, as where a card was charged.</summary>
		public static bool IsCloseConfirmed(Form owner,bool isUnfinished,string patientName="",bool isNoFirst=false) {
			return !isUnfinished || AskClose(owner,Lan.g("Ledger","The last save got no answer from the OpenPMS API, so it may have been done, or done in part. Press Save again to "
				+"find out: nothing is saved twice. If you close the window and it was saved only in part, it is in Card Transactions, under To settle, after a minute. Close the window all the same?"),
				patientName,Lan.g("Ledger","The last save got no answer from the OpenPMS API, so it may have been done, or done in part. Look whether it is there before you enter it again. What was saved only in part is in Card "
				+"Transactions, under To settle."),isNoFirst);
		}

		///<summary>For a window with a button beside Save that saves by itself: nameButton, as staff read it.</summary>
		public static bool IsCloseConfirmedOfButton(Form owner,object saved,string nameButton) {
			return !LedgerCalls.IsUnfinished(saved) || AskClose(owner,string.Format(Lan.g("Ledger","The last {0} got no answer from the OpenPMS API, so it may have been done. Press it again to find out: nothing "
				+"is saved twice. Close the window all the same?"),nameButton),
				"",string.Format(Lan.g("Ledger","The last {0} got no answer from the OpenPMS API, so it may have been done. Look at the account before you press it again."),nameButton));
		}

		///<summary>When the program logs off by itself, nobody may be there to answer: the question would keep the user signed in (Windows was locked), or be closed without an answer. The window closes, and textLater waits
		///for the user's next sign-in here.</summary>
		internal static bool AskClose(Form owner,string question,string patientName,string textLater,bool isNoFirst=false) {
			TypedTextOwner typedTextOwner=new TypedTextOwner();
			string textLaterWhole=owner.Text+(patientName=="" ? "" : ", "+patientName)+"\r\n"+textLater;
			if(PatientNoteL.IsLogOffForced) {
				typedTextOwner.Tell(textLaterWhole);
				return true;
			}
			if(MessageBox.Show(owner,question,"",MessageBoxButtons.YesNo,MessageBoxIcon.None,isNoFirst ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1)==DialogResult.Yes) {
				return true;
			}
			if(typedTextOwner.IsGone) {//the log-off closed the question, and closes the window next
				typedTextOwner.Tell(textLaterWhole);
			}
			return false;
		}
	}
}
