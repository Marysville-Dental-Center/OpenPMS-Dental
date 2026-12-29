// The payment that a void or a refund at PaySimple undoes, as the patient's account has it (docs/port-notes/BUGS-LEDGER-2.md): PaySimple always gives back the whole payment, so staff read how much that is
// before it is sent. Found by PaySimple's number, in the payment's note or, for a bank account, on the payment itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.VendorDirect {
	public static class PaySimpleOriginal {
		///<summary>Null when none of the patient's payments has that number, or when two of them give different amounts. listPayments null: they are not read, or it is an insurer's card, which is on no patient's
		///account.</summary>
		public static decimal? GetAmount(IEnumerable<Payment>? listPayments,string? number) {
			if(listPayments==null || string.IsNullOrWhiteSpace(number)) {
				return null;
			}
			List<decimal> listAmounts=listPayments.Select(x => GetAmountOf(x,number.Trim())).Where(x => x!=null).Select(x => x!.Value).Distinct().ToList();
			return listAmounts.Count==1 ? listAmounts[0] : (decimal?)null;
		}

		///<summary>What PaySimple's own answer in the note says, since staff can change the payment's amount later; else the payment's amount. Always positive.</summary>
		private static decimal? GetAmountOf(Payment payment,string number) {
			CardTransactionToVoid cardTransaction=CardTransactionToVoid.ParseNote(payment.PayNote);
			if(cardTransaction.PaySimplePaymentId==number) {
				return Math.Abs(decimal.TryParse(cardTransaction.Amount,NumberStyles.Number,CultureInfo.CurrentCulture,out decimal amount) && amount!=0 ? amount : (decimal)payment.PayAmt);
			}
			bool isPaySimple=payment.PaymentSource.ToString().StartsWith(nameof(CreditCardSource.PaySimple),StringComparison.Ordinal);
			return isPaySimple && !cardTransaction.IsUnclear && cardTransaction.Number=="" && (payment.ExternalId??"").Trim()==number ? Math.Abs((decimal)payment.PayAmt) : (decimal?)null;
		}
	}
}
