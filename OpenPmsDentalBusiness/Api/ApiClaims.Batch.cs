// CLAIMS-MOVE-3 (docs/specs/claims-move-program.md, sections 4.5 to 4.7): the claims area's batch writers: Outstanding Insurance's zero out,
// assignment and custom tracking, Ins Pay Fix and the automatically processed ERAs' Acknowledge, each one operation for the whole selection.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		#region Batch writers
		///<summary>zeroOutClaims: RpOutstandingIns.ZeroClaims (each claim's procedures received with nothing paid, the claim received, the next
		///insurance's claims recalculated as the preference says). Pre-authorizations are refused (422 preauth).</summary>
		public static void ZeroOutClaims(List<long> listClaimNums) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.ZeroOutClaims) { Body=new ZeroOutClaimsRequest { ClaimNums=Distinct(listClaimNums) } });
		}

		///<summary>assignClaimTrackings: ClaimTrackings.Assign (each claim's ClaimUser entry set to the user, or removed for 0). Answers with the
		///entries.</summary>
		public static List<ClaimTracking> AssignClaimTrackings(List<long> listClaimNums,long userNum) {
			return Send<ClaimTrackingList>(new ApiCall(ApiOperations.AssignClaimTrackings) {
				Body=new AssignClaimTrackingsRequest { ClaimNums=Distinct(listClaimNums),UserNum=userNum } }).Value?.Items ?? new List<ClaimTracking>();
		}

		///<summary>updateClaimsCustomTracking: the custom tracking window for new entries (each claim's StatusHistory entry and its CustomTracking).
		///</summary>
		public static void UpdateClaimsCustomTracking(List<long> listClaimNums,string note,long trackingDefNum,long trackingErrorDefNum) {
			SendNew<ApiEmpty>(new ApiCall(ApiOperations.UpdateClaimsCustomTracking) { Body=new UpdateClaimsCustomTrackingRequest {
				ClaimNums=Distinct(listClaimNums),Note=note,TrackingDefNum=trackingDefNum,TrackingErrorDefNum=trackingErrorDefNum } });
		}

		///<summary>fixInsurancePayments: Ins Pay Fix; answers with how many insurance payments were made.</summary>
		public static int FixInsurancePayments() {
			return Send<FixInsurancePaymentsResponse>(new ApiCall(ApiOperations.FixInsurancePayments)).Value?.PaymentsCreated ?? 0;
		}

		///<summary>READS-INSPAY: the same, with the claims that got no payment because they were received on a future day: "patient, day of service" of each.</summary>
		public static int FixInsurancePayments(out List<string> listFutureDated) {
			FixInsurancePaymentsResponse? fixInsurancePaymentsResponse=Send<FixInsurancePaymentsResponse>(new ApiCall(ApiOperations.FixInsurancePayments)).Value;
			if(fixInsurancePaymentsResponse?.FutureDated==null) {
				throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.FixInsurancePayments.OperationId,"FutureDated");
			}
			listFutureDated=fixInsurancePaymentsResponse.FutureDated.Select(x => x.PatName+", "+(x.DateService?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue).ToShortDateString()).ToList();
			return fixInsurancePaymentsResponse.PaymentsCreated;
		}

		///<summary>acknowledgeEras: each ERA's summary approved (the automatically processed ERAs' Acknowledge).</summary>
		public static void AcknowledgeEras(List<long> listEtransNums) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.AcknowledgeEras) { Body=new AcknowledgeErasRequest { EtransNums=Distinct(listEtransNums) } });
		}

		private static List<long> Distinct(IEnumerable<long> listNums) {
			return listNums.Where(x => x>0).Distinct().ToList();
		}
		#endregion Batch writers
	}
}
