// A card charged the same amount twice in a day (owner, 2026-12-24: "Yes, always ask"; docs/specs/api-ledger.md, 4.2): one question before a sale by any card company, never a refusal.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class CardSameAmountL {
		///<summary>False when the patient has a completed card payment of this amount today, from any card company, and the user doesn't want to charge again. Asked before anything is sent. Never
		///throws: when the check itself fails the user decides. payNum: the payment the sale is started from, which doesn't count.</summary>
		public static bool Confirm(IWin32Window window,long patNum,decimal amount,long payNum) {
			bool hasSamePayment;
			try {
				hasSamePayment=Payments.HasSameCardPaymentOnDate(patNum,(double)amount,DateTime.Today,payNum);
			}
			catch(Exception ex) {
				return MessageBox.Show(window,Lan.g("CardSameAmountL","Could not check for an earlier card payment of this amount today:")+" "+ex.Message+"\r\n"+Lan.g("CardSameAmountL","Charge anyway?"),"",
					MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
			}
			return !hasSamePayment || MessageBox.Show(window,GetText(),"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>The question, which the OpenPMS API asks (same_amount_today) once the ledger is saved through it.</summary>
		public static string GetText() {
			return Lan.g("CardSameAmountL","This patient already has a card payment of this amount today. Charge again?");
		}
	}
}
