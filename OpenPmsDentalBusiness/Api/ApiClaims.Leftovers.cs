// CLAIMS-MOVE-10 (docs/specs/claims-move-program.md, sections 4.1 and 4.3): the writers the close audit found: a claim procedure's fields changed
// (updateClaimProc: a preauthorization's rows set back to Preauth), a payer's over- or underpayment pending its correction and made a supplemental
// payment (setPendingSupplementalClaimProc). Each write on a row sends the row's ETag, read with its get operation just before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		#region Claim procedures, the close audit's writers
		///<summary>updateClaimProc with the row's ETag read now (getClaimProc): only the fields set in claimProcUpdate change. Throws ApiException (403
		///without the permission, 422 for a row the operation does not change).</summary>
		public static ClaimProc? UpdateClaimProc(long claimProcNum,ClaimProcUpdate claimProcUpdate) {
			Dictionary<string,long> dictPath=PathClaimProc(claimProcNum);
			string eTag=Send<ClaimProc>(new ApiCall(ApiOperations.GetClaimProc) { PathValues=dictPath }).ETag;
			return Send<ClaimProc>(new ApiCall(ApiOperations.UpdateClaimProc) { PathValues=dictPath,IfMatch=eTag,Body=claimProcUpdate }).Value;
		}

		///<summary>setPendingSupplementalClaimProc on claimProcNum: on the payment's own row it makes the pending row of an over- or underpayment, on a
		///pending row it changes the amount, or with ToSupplemental makes it a received supplemental payment. Throws ApiException.</summary>
		public static ClaimProc? SetPendingSupplementalClaimProc(long claimProcNum,SetPendingSupplementalClaimProcRequest setPendingSupplementalClaimProcRequest) {
			return Send<ClaimProc>(new ApiCall(ApiOperations.SetPendingSupplementalClaimProc) { PathValues=PathClaimProc(claimProcNum),
				Body=setPendingSupplementalClaimProcRequest }).Value;
		}
		#endregion Claim procedures, the close audit's writers
	}
}
