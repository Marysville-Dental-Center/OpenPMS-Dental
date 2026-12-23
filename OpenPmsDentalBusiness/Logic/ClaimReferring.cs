// The referring provider of a claim (claim.ReferringProv) is a referral, not a provider of the practice: the two numbers have nothing to do with each other.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness {
	public static class ClaimReferring {
		///<summary>Whether the referral is somebody else than the treating provider, which an institutional claim's referring provider segment is for: not the same
		///NPI. Without both NPIs they count as two people.</summary>
		public static bool IsAnother(Referral? referral,Provider? providerTreat) {
			string npiReferral=(referral?.NationalProvID??"").Trim();
			string npiProvider=(providerTreat?.NationalProvID??"").Trim();
			return npiReferral=="" || npiProvider=="" || !string.Equals(npiReferral,npiProvider,StringComparison.Ordinal);
		}
	}
}
