// CLAIMS-MOVE-6 follow-up (docs/specs/claims-move-program.md, section 8, G26): a claim's attachment row through createClaimAttach, for a medical
// EOB file the program's file picker chose (ClaimsMedicalEob). The file itself is copied into the claim attachment folder by the program first.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		///<summary>createClaimAttach: the claim's attachment row for a file already in the claim attachment folder (actualFileName), shown as
		///displayedFileName. With isMedicalEob (CLAIMS-MOVE-11, G26: a medical EOB the user picked) the API attaches it as
		///ClaimAttaches.AttachFileToClaim does: EoB first in the claim's AttachedFlags, the claim saved, the ClaimEdit log. Throws ApiException.</summary>
		public static ClaimAttach CreateClaimAttach(long claimNum,string actualFileName,string displayedFileName,bool isMedicalEob=false) {
			return SendNew<ClaimAttach>(new ApiCall(ApiOperations.CreateClaimAttach) {
				Body=new ClaimAttachCreateRequest { ClaimNum=claimNum,ActualFileName=actualFileName,DisplayedFileName=displayedFileName,
					MedicalEob=isMedicalEob ? true : (bool?)null } }).Value
				?? new ClaimAttach();
		}
	}
}
