// The accounting transaction of a voided card payment (ANS-LEDGER; docs/port-notes/ANS-LEDGER.md; owner, 2026-12-23: "Yes, make it"), for every window that voids one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public static class CardVoidL {
		///<summary>MA-ROUTE-LEDGER: gives the start of a void the card transaction that it undoes, none for a payment from before there were any. number: the company's number of the charge, where it is known.
		///False, and staff are told, when the payment has two different ones and nobody can say which, or the API can't be asked.</summary>
		public static bool TrySetOriginal(IWin32Window? owner,CardStart cardStart,long payNum,string? number) {
			if(payNum==0) {
				return true;
			}
			bool isClear=true;
			long cardTransactionNum=0;
			if(!LedgerL.TrySave(owner,() => isClear=CardTransactionCalls.TryGetNumToVoid(payNum,number,out cardTransactionNum))) {
				return false;
			}
			if(!isClear) {
				ShowUnclear(owner,cardStart.PatNum,payNum);
				return false;
			}
			cardStart.OriginalTransactionNum=cardTransactionNum;
			return true;
		}

		///<summary>The payment has two different card transactions (number 78): which one to void would be a guess.</summary>
		public static void ShowUnclear(IWin32Window? owner,long patNum,long payNum) {
			OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="CardVoidUnclear",PatNum=patNum,PayNum=payNum,Unclear="MoreThanOne" },
				() => SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,patNum,"No card transaction was voided: the payment has more than one, and it is not known which one is meant.",payNum,DateTime.MinValue));
			MessageBox.Show(owner,Lan.g("CardVoidL","No card transaction was voided. This payment has more than one, and it is not known which one is meant. Void it at the card company."));
		}

		///<summary>Makes the opposite of the accounting transaction of the payment that was voided, attached to the void payment. Where it can't be made the void stays recorded without it, with a line in
		///the Audit Trail, and staff are told to enter it by hand.</summary>
		public static void MakeAccountingTransaction(long payNumVoided,Payment? paymentVoid) {
			if(paymentVoid==null) {
				return;
			}
			string reason=Payments.InsertEntriesForVoid(payNumVoided,paymentVoid);
			if(reason=="") {
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.CreditCardTerminal,paymentVoid.PatNum,RecordReferenceText.Of(RecordKind.Payment,paymentVoid.PayNum)
				+", a void, was saved without its accounting transaction: its date is locked, or the transaction or an account of the voided payment does not allow it.");
			MessageBox.Show(reason+"\r\n\r\n"+Lan.g("CardVoidL","The void has gone through, so it is saved, but its accounting transaction could not be made. Do that by hand in Accounting."));
		}
	}
}
