// SEAT-DATE-1 (docs/specs/seat-date-claims.md, sections 2, 3 and 9; OpenPMS-Dental-API 3a34a92): a claim dated on the seat. Whether the API serves
// the feature ClaimSeatDate on /claims (with the claims area), the claim read with its seat hold (getClaim's SeatHold), the holds waiting
// (listClaimSeatHolds), and the two answers a person gives: release it on the seat or on the preparation date (releaseClaimSeatHold) or keep it
// waiting (waitClaimSeatHold), each with the claim's ETag as every claims write sends it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		///<summary>The feature that says the API holds a prosthetic claim until its seat (decision 2026-12-19).</summary>
		public const string FeatureClaimSeatDate="ClaimSeatDate";
		///<summary>409: a claim waiting for its seat is not sent, printed or set to another status (section 5).</summary>
		public const string CodeClaimSeatHeld="claim_seat_held";
		///<summary>409 of releaseClaimSeatHold On Seat: no seat procedure completed, or the one chosen is dated before the preparation.</summary>
		public const string CodeSeatNotCompleted="seat_not_completed";
		///<summary>409: the claim has no procedure waiting for its seat (released meanwhile).</summary>
		public const string CodeClaimNotHeld="claim_not_held";
		///<summary>409 of releaseClaimSeatHold: another user has the claim open in Edit Claim (the caller's own window never is).</summary>
		public const string CodeClaimInEdit="claim_in_edit";
		public const string SeatHoldWaiting="Waiting";
		public const string SeatHoldReleased="Released";
		public const string ReleaseOnSeat="Seat";
		public const string ReleaseOnPrepDate="PrepDate";
		public const string ReleaseOnClaimGone="ClaimGone";
		public const string SeatAlertNotBooked="NotBooked";
		public const string SeatAlertSeatMissed="SeatMissed";

		///<summary>The operations the seat-date parts call; with the feature, the API lists them all.</summary>
		public static string[] OperationIdsSeatDate { get; }=new[] { "getClaim","saveClaimEdit","listClaimSeatHolds","releaseClaimSeatHold","waitClaimSeatHold" };

		///<summary>Tests only: decides IsSeatDateServedKept instead of the capabilities.</summary>
		public static Func<bool>? FuncIsSeatDateServedOverride { get; set; }

		///<summary>Whether the capabilities serve the seat-date parts: the feature ClaimSeatDate on /claims and its operations, at a supported version.
		///False for null (the capabilities could not be read).</summary>
		public static bool IsSeatDateServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureClaimSeatDate) && ApiRouting.IsServed(systemCapabilities,OperationIdsSeatDate);
		}

		///<summary>Section 7: the seat-date parts show only when the claims area is the API's here (IsClaimsAreaServedKept) and the capabilities this
		///sign-in's session read list ClaimSeatDate. Sends nothing, never throws: for a window's layout.</summary>
		public static bool IsSeatDateServedKept() {
			if(FuncIsSeatDateServedOverride!=null) {
				return FuncIsSeatDateServedOverride();
			}
			if(!IsClaimsAreaServedKept()) {
				return false;
			}
			return IsSeatDateServed(ApiConnection.GetCapabilities());
		}

		///<summary>getClaim: the claim as the API reads it, with its SeatHold (null for a claim whose procedures were never held, or an API without
		///the feature) and its ETag. Throws ApiException.</summary>
		public static ApiResponse<Claim> GetClaimRead(long claimNum) {
			return Send<Claim>(new ApiCall(ApiOperations.GetClaim) { PathValues=PathClaim(claimNum) });
		}

		///<summary>listClaimSeatHolds: the holds in state (Waiting by default), oldest preparation first, for the clinic (null: every clinic the user
		///sees) or the patient. Throws ApiException.</summary>
		public static List<ClaimSeatHoldListItem> ListClaimSeatHolds(string state=SeatHoldWaiting,long? clinicNum=null,long? patNum=null) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("State",state) };
			if(patNum!=null && patNum>0) {
				listQuery.Add(new KeyValuePair<string,string>("PatNum",patNum.Value.ToString(CultureInfo.InvariantCulture)));
			}
			if(clinicNum!=null) {
				listQuery.Add(new KeyValuePair<string,string>("ClinicNum",clinicNum.Value.ToString(CultureInfo.InvariantCulture)));
			}
			ClaimSeatHoldList? claimSeatHoldList=Send<ClaimSeatHoldList>(new ApiCall(ApiOperations.ListClaimSeatHolds) { Query=listQuery }).Value;
			return claimSeatHoldList?.Items??new List<ClaimSeatHoldListItem>();
		}

		///<summary>releaseClaimSeatHold with eTag (the claim's, as Edit Claim's save answered it or getClaim read it): On ReleaseOnSeat (seatProcNum the
		///seat procedure chosen, null for the one that matches) or ReleaseOnPrepDate; listProcNums null for every procedure of the hold. Returns the
		///claims written. Throws ApiException (409 seat_not_completed, claim_not_held, claim_in_edit; 412 when the claim changed since eTag).</summary>
		public static ClaimSeatHoldReleaseResult ReleaseClaimSeatHold(long claimNum,string eTag,string on,long? seatProcNum=null,List<long>? listProcNums=null) {
			ReleaseClaimSeatHoldRequest releaseClaimSeatHoldRequest=new ReleaseClaimSeatHoldRequest { On=on,
				SeatProcNum=on==ReleaseOnSeat && seatProcNum>0 ? seatProcNum : null,
				ProcNums=listProcNums==null || listProcNums.Count==0 ? null : Distinct(listProcNums) };
			return Send<ClaimSeatHoldReleaseResult>(new ApiCall(ApiOperations.ReleaseClaimSeatHold) { PathValues=PathClaim(claimNum),IfMatch=eTag,
				Body=releaseClaimSeatHoldRequest }).Value ?? new ClaimSeatHoldReleaseResult();
		}

		///<summary>waitClaimSeatHold with eTag: the hold's count toward the not-booked alert starts again today and its open alert is resolved. Returns the
		///claim as the API reads it then. Throws ApiException (409 claim_not_held; 412 when the claim changed since eTag).</summary>
		public static ApiResponse<Claim> WaitClaimSeatHold(long claimNum,string eTag) {
			return Send<Claim>(new ApiCall(ApiOperations.WaitClaimSeatHold) { PathValues=PathClaim(claimNum),IfMatch=eTag });
		}

		///<summary>The claim's ETag read now (getClaim), for a call made from a list rather than from Edit Claim's save.</summary>
		public static string ReadClaimETag(long claimNum) {
			return GetClaimETag(claimNum);
		}
	}
}
