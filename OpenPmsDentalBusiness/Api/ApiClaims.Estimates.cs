// CLAIMS-MOVE-2 (docs/specs/claims-move-program.md, sections 4.1 and 7): the estimates' writers through recomputeClaimEstimates. The program's
// saving estimate paths (Procedures.ComputeEstimates with saveToDb true, ComputeEstimatesForAll) call it after their own save, with the arguments
// they pass today; the API writes every changed estimate row as the program would and answers with them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		#region Estimates
		///<summary>The body of recomputeClaimEstimates for the patient's procedures (listProcNums; null or empty: every procedure of the patient, which
		///no caller of the program asks for), with the flags the program passes ComputeEstimates. False flags are left out (the API's defaults).</summary>
		public static RecomputeClaimEstimatesRequest MakeRecomputeRequest(long patNum,IEnumerable<long>? listProcNums,bool isInitialEntry,
			bool isClaimProcRemoveNeeded,bool useProcDateOnProc)
		{
			List<long> listProcNumsDistinct=(listProcNums??Enumerable.Empty<long>()).Where(x => x>0).Distinct().ToList();
			return new RecomputeClaimEstimatesRequest {
				PatNum=patNum,
				ProcNums=listProcNumsDistinct.Count==0 ? null : listProcNumsDistinct,
				IsInitialEntry=isInitialEntry ? (bool?)true : null,
				IsClaimProcRemoveNeeded=isClaimProcRemoveNeeded ? (bool?)true : null,
				UseProcDateOnProc=useProcDateOnProc ? (bool?)true : null,
			};
		}

		///<summary>previewClaimEstimates (CLAIMS-MOVE-8): the estimates the program's ComputeEstimates with saveToDb false would leave, for procedures
		///saved or not and the window's unsaved estimate rows; writes nothing. Throws ApiException.</summary>
		public static ClaimEstimatePreview PreviewEstimates(ClaimEstimatePreviewRequest claimEstimatePreviewRequest) {
			return Send<ClaimEstimatePreview>(new ApiCall(ApiOperations.PreviewClaimEstimates) { Body=claimEstimatePreviewRequest }).Value
				?? new ClaimEstimatePreview();
		}

		///<summary>recomputeClaimEstimates: the API recomputes and writes the estimates of the request's procedures; answers with the rows it changed
		///and the ClaimProcNums it deleted. Throws ApiException.</summary>
		public static RecomputeClaimEstimatesResponse RecomputeEstimates(RecomputeClaimEstimatesRequest recomputeClaimEstimatesRequest) {
			return Send<RecomputeClaimEstimatesResponse>(new ApiCall(ApiOperations.RecomputeClaimEstimates) { Body=recomputeClaimEstimatesRequest }).Value
				?? new RecomputeClaimEstimatesResponse();
		}

		///<summary>updateSecondaryClaimFees (G31): ClaimFeeForSecondary.UpdateForProcFeeChange alone, under ClaimUpdateFeeForSecondary, with no
		///recompute; answers with the secondary claims the API recalculated. Throws ApiException.</summary>
		public static UpdateSecondaryClaimFeesResponse UpdateSecondaryClaimFees(UpdateSecondaryClaimFeesRequest updateSecondaryClaimFeesRequest) {
			return Send<UpdateSecondaryClaimFeesResponse>(new ApiCall(ApiOperations.UpdateSecondaryClaimFees) { Body=updateSecondaryClaimFeesRequest }).Value
				?? new UpdateSecondaryClaimFeesResponse();
		}
		#endregion Estimates
	}
}
