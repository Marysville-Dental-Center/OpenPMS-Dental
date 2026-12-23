// ANS-TIME (docs/specs/api-accounting-time-supplies.md, 3.1; owner, 2026-12-23): reconciles, the chart of accounts and the accounting setup need
// Accounting Edit.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness {
	///<summary>The right to change what accounting is made of, beside its transactions.</summary>
	public static class AccountingAccess {
		///<summary>True when the signed in user has Accounting Edit; else says so, unless suppressed. The permission's date limit and the accounting lock date are for
		///transactions: a reconcile, an account and the setup have no date they could be compared with (a locked month is still reconciled).</summary>
		public static bool IsEditAllowed(bool suppressMessage=false) {
			Meth.NoCheckMiddleTierRole();
			return Security.IsAuthorized(EnumPermType.AccountingEdit,DateTime.MaxValue,suppressMessage);
		}
	}
}
