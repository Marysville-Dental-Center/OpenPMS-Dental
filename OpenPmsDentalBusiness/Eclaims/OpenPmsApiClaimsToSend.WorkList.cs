// CH-AUTO-2 (docs/specs/clearinghouse-automation-program.md, part C; owner, 2026-12-16, "Grow Alerts (Recommended)"): the work list's Open on a
// delivery or a mailing opens Claims to Send on its row. The alert names the delivery or the mailing, not the view it is in: a delivery is looked
// for in Held, then in Failed; a mailing in To mail. Claims to Send stays the place for the work itself (the work list leads to it). Kept out of the
// window so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Eclaims {
	public static partial class OpenPmsApiClaimsToSend {
		public const string MessageDeliveryNotWaiting="This claim no longer waits in Claims to Send: it was sent, confirmed or cancelled.";
		public const string MessageMailingNotWaiting="This mailing no longer waits in Claims to Send: it was mailed or cancelled.";

		///<summary>CH-AUTO-2: where to look next for a delivery the work list names, after the view shown: Held, then Failed; null when both were
		///looked in (To mail holds mailings, not deliveries: Held is looked in first from there).</summary>
		public static ClaimsToSendView? GetNextDeliveryView(ClaimsToSendView claimsToSendViewShown,bool isHeldSeen,bool isFailedSeen) {
			if(claimsToSendViewShown==ClaimsToSendView.Held) {
				isHeldSeen=true;
			}
			if(claimsToSendViewShown==ClaimsToSendView.Failed) {
				isFailedSeen=true;
			}
			if(!isHeldSeen) {
				return ClaimsToSendView.Held;
			}
			if(!isFailedSeen) {
				return ClaimsToSendView.Failed;
			}
			return null;
		}

		///<summary>CH-AUTO-2: the index of the row with the number (its delivery or mailing), -1 when it is not shown.</summary>
		public static int FindRow<T>(IReadOnlyList<T> listRows,long num,Func<T,long> funcNum) {
			if(num<=0) {
				return -1;
			}
			for(int i=0;i<listRows.Count;i++) {
				if(funcNum(listRows[i])==num) {
					return i;
				}
			}
			return -1;
		}
	}
}
