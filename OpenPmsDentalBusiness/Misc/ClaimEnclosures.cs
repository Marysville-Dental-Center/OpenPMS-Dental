// CLAIM-ENCLOSURES (docs/specs/claim-enclosures.md): the claim form's Enclosures box (ADA box 39, Y or N) from whether the claim has anything
// attached: a count or box in Edit Claim's Attachments group, as Open Dental prints it, and also an image in its attached images list or an
// attachment ID. No data kept; the counts stay what staff type.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>The rule of the claim form's Enclosures box, kept out of the printout.</summary>
	public static class ClaimEnclosures {
		///<summary>True when the counts and boxes of Edit Claim's Attachments group say something is attached: Radiographs, Images or Models above
		///0, or the EoB, Narrative, Perio Chart or Misc Support Data box ticked. Open Dental's rule for the box, unchanged (By Mail and Electronically
		///alone are not attachments).</summary>
		public static bool HasCountOrBox(Claim claim) {
			if(claim.Radiographs>0 || claim.AttachedImages>0 || claim.AttachedModels>0) {
				return true;
			}
			string flags=claim.AttachedFlags??"";
			return flags.Contains("EoB") || flags.Contains("Note") || flags.Contains("Perio") || flags.Contains("Misc");
		}

		///<summary>True when the claim has anything attached, so the Enclosures box prints Y: a count or box (HasCountOrBox), an image in Edit
		///Claim's attached images list (listClaimAttaches; null or empty when it has none) or an attachment ID.</summary>
		public static bool IsAttached(Claim claim,IReadOnlyCollection<ClaimAttach>? listClaimAttaches) {
			if(HasCountOrBox(claim)) {
				return true;
			}
			if(listClaimAttaches!=null && listClaimAttaches.Count>0) {
				return true;
			}
			return !string.IsNullOrWhiteSpace(claim.AttachmentID);
		}
	}
}
