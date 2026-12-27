// An approved card transaction whose payment is not stored yet (SILENT-READS; docs/port-notes/SILENT-READS.md; docs/specs/api-ledger.md, 4.2), for every window that runs a card without the OpenPMS
// API: staff are told in the words of CardRunL, with the card company's number to copy, and it is stored again, never run again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDental {
	public static class CardApprovalL {
		private const string LAN="CardApprovalL";

		private static string GetKind(CardApproval cardApproval) {
			return cardApproval.Kind==CardApproval.KindVoid ? CardKinds.Void : cardApproval.Kind==CardApproval.KindRefund ? CardKinds.Refund : CardKinds.Sale;
		}

		///<summary>What happened, and which one it is.</summary>
		public static string GetText(CardApproval cardApproval) {
			return CardRunL.GetNotRecordedText(GetKind(cardApproval))+"\r\n\r\n"+cardApproval.GetUserText();
		}

		///<summary>Stores an approved transaction, and asks to try again while that fails. False when the user stopped: the number was shown, to copy. actionStore can be called again after it failed.
		///</summary>
		public static bool Store(IWin32Window? owner,CardApproval cardApproval,Action actionStore) {
			while(true) {
				cardApproval.Write();
				try {
					actionStore();
					return true;
				}
				catch(Exception ex) {//whatever it was: the money has moved
					CardApproval.WriteToLogFile("Not stored ("+(ex.InnerException??ex).GetType().Name+"), patient "+cardApproval.PatNum+": "+cardApproval.GetLogText());
				}
				if(MessageBox.Show(owner,GetText(cardApproval)+"\r\n\r\n"+Lan.g(LAN,"Try to record it again now?"),"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					ShowNumber(owner,cardApproval);
					return false;
				}
			}
		}

		///<summary>With a Copy button.</summary>
		public static void ShowNumber(IWin32Window? owner,CardApproval cardApproval) {
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(GetText(cardApproval)+"\r\n\r\n"
				+Lan.g(LAN,"Keep this number until the payment is saved. The program asks about it when a card of this patient is run within")+" "+CardApproval.DAYS_OFFERED+" "+Lan.g(LAN,"days."));
			msgBoxCopyPaste.ShowDialog(owner);
		}

		///<summary>Before a patient's card is run, voided or refunded: the approvals of the last 30 days (CardApproval.DAYS_OFFERED) that no payment has. False: nothing may be run now, because one was stored instead, the user stopped,
		///or the database can't say. funcStore stores one and returns whether it could.</summary>
		public static bool AskOpen(IWin32Window? owner,long patNum,Func<CardApproval,bool> funcStore) {
			List<CardApproval> listCardApprovals;
			try {
				listCardApprovals=CardApproval.GetOpen(patNum);
			}
			catch(Exception ex) {
				CardApproval.WriteToLogFile("Approvals not read ("+ex.GetType().Name+"), patient "+patNum);
				MessageBox.Show(owner,Lan.g(LAN,"The card was not run: the database could not be asked whether an approved card transaction of this patient still has no payment. Try again."));
				return false;
			}
			foreach(CardApproval cardApproval in listCardApprovals) {
				DialogResult dialogResult=MessageBox.Show(owner,GetText(cardApproval)+"\r\n\r\n"+Lan.g(LAN,"No payment of this patient has this number. Save it now?")+"\r\n\r\n"
					+Lan.g(LAN,"Yes saves it, and no card is run. No if it is taken care of in another way: the program doesn't ask about it again. Cancel runs no card."),"",MessageBoxButtons.YesNoCancel);
				if(dialogResult==DialogResult.Yes) {
					funcStore(cardApproval);
					return false;
				}
				if(dialogResult!=DialogResult.No) {
					return false;
				}
				CardApproval.TryWriteTerminalLine(patNum,cardApproval.GetSettledText(),cardApproval.PayNum);
			}
			return true;
		}

		///<summary>AskOpen for the windows that void or refund a stored payment, which can store only that.</summary>
		public static bool AskOpenGivenBack(Form owner,long patNum) {
			return AskOpen(owner,patNum,cardApproval => {
				Payment? payment=cardApproval.IsOfPayment ? Payments.GetPayment(cardApproval.PayNum) : null;
				if(payment==null) {
					MessageBox.Show(owner,Lan.g(LAN,"Open a new payment of this patient and press the card company's button: the program offers there to save it."));
					return false;
				}
				return Store(owner,cardApproval,() => StoreGivenBack(owner,cardApproval,payment));
			});
		}

		///<summary>The void or refund of a stored payment, as another payment. What an earlier try has stored of it is completed, not stored twice.</summary>
		public static void StoreGivenBack(IWin32Window owner,CardApproval cardApproval,Payment payment) {
			List<PaySplit> listPaySplits=PaySplits.GetForPayment(payment.PayNum);
			List<PrepaymentReturn> listReturns=new List<PrepaymentReturn>();
			long payNumStored=cardApproval.GetPayNumStored(payment);
			Payment paymentVoid=payNumStored!=0 ? Payments.FinishVoidPayment(payment,listPaySplits,payNumStored,listReturns)
				: Payments.InsertVoidPayment(payment,listPaySplits,cardApproval.Receipt,cardApproval.Answer,cardApproval.Source,payAmt:(double)cardApproval.Amount,listReturns:listReturns);
			LogStored(cardApproval,paymentVoid.PayNum);
			if(cardApproval.Kind==CardApproval.KindVoid) {
				CardVoidL.MakeAccountingTransaction(payment.PayNum,paymentVoid);
			}
			SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,paymentVoid.PatNum,RecordReferenceText.Of(RecordKind.Patient,paymentVoid.PatNum)+", "+paymentVoid.PayAmt.ToStringNetFx("c"));
			FormPayment.ShowReturned(owner,listReturns);
		}

		///<summary>What a card company's window does after the answer (the signature, the receipt, the saved card): whatever fails there, the approval still reaches the payment, and staff are told.
		///False when it failed.</summary>
		public static bool TryAfterApproval(string textFailed,Action action) {
			try {
				action();
				return true;
			}
			catch(Exception ex) {
				CardApproval.WriteToLogFile("Failed after an approval ("+ex.GetType().Name+", "+ex.TargetSite?.Name+")");
				FriendlyException.Show(textFailed,ex);
				return false;
			}
		}

		///<summary>The line that closes the approval.</summary>
		public static void LogStored(CardApproval cardApproval,long payNum) {
			CardApproval.TryWriteTerminalLine(cardApproval.PatNum,cardApproval.GetStoredText(payNum),cardApproval.PayNum);
		}
	}
}
