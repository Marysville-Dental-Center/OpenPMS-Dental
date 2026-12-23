// The accounting transaction of a voided card payment (ANS-LEDGER; docs/port-notes/ANS-LEDGER.md; owner, 2026-12-23: "Yes, make it"), for every window that voids one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class CardVoidL {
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
