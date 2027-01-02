// The questions of the OpenPMS API (409 question) whose default is No in every program: Yes does something a second time, or deletes what was entered. The web program has the same list.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	public static class QuestionDefaults {
		///<summary>era_supplemental: a payment that was typed by hand without its check number is known to neither of the other two ERA questions, so this one is the only warning before it is entered twice.</summary>
		public static IReadOnlyCollection<string> CodesNo { get; }=new HashSet<string>(StringComparer.Ordinal) { "era_claim_already_entered","era_same_payment_other_era","era_supplemental","sent_today","same_amount_today",
			"page_may_be_paid","sales_tax_exists","charged_recently","terminal_clear","adjustments_deleted","card_transaction","payment_exists","procedure_on_other_card","may_be_with_payer" };

		public static bool IsNo(string code) {
			return ((HashSet<string>)CodesNo).Contains(code);
		}
	}
}
