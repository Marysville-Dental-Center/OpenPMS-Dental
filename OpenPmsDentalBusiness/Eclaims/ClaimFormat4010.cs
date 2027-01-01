// The claim format 4010 (X12 837, version 4010) is no longer sent (docs/decisions/owner-questions.md, 2026-12-28): payers take 5010. A connection that is still set to it stays as it is until somebody
// chooses another format; until then its claims are refused, in words that name it. Reading what was sent as 4010 before stays, and so does the 270 of the program's own connections, which is 4010.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness.Eclaims {
	public static class ClaimFormat4010 {
		///<summary>Shown for the format of a connection that still has it; it is not offered.</summary>
		public const string TextShown="x837D_4010 (no longer supported)";
		public const string TextChooseAnother="The format x837D_4010 is no longer supported: payers take 5010. Choose x837D_5010_dental for dental claims, or x837_5010_med_inst for medical ones, and save again.";

		public static bool IsUsedBy(Clearinghouse? clearinghouse) {
			return clearinghouse!=null && clearinghouse.Eformat==ElectronicClaimFormat.x837D_4010;
		}

		///<summary>Why nothing goes, in the OpenPMS API's words.</summary>
		public static string GetText(Clearinghouse clearinghouse) {
			string name=(clearinghouse.Description??"").Trim();
			return Lans.g("Eclaims","The connection")+" "+name+" "+Lans.g("Eclaims","is set to the format 4010, in which claims are no longer sent: payers have taken 5010 since 2012. Open")+" "+name+" "
				+Lans.g("Eclaims","in Setup, Family / Insurance, Clearinghouses, set its Format to 5010, and send again.");
		}

		///<summary>What Insurance Claims shows as missing of a claim before anybody selects it: this, or what is given.</summary>
		public static string GetMissingInfo(Clearinghouse? clearinghouse,string missingInfo) {
			return IsUsedBy(clearinghouse) ? GetText(clearinghouse!) : missingInfo;
		}
	}
}
