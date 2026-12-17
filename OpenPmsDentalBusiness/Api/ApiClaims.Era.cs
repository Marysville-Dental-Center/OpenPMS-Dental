// CLAIMS-MOVE-6 (docs/specs/claims-move-program.md, section 4.6): the ERA window's writers through the OpenPMS API: a claim of the ERA matched
// (attachEraClaim) or unmatched (detachEraClaim), the transaction's note and the window's close (updateEtransNote, with the transaction's ETag),
// an ERA deleted (deleteEra, with its ETag) and the ERAs' missing summaries (addMissingEraSummaries).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		///<summary>409 of deleteEra: the ERA has received claims attached (the program's words in the problem).</summary>
		public const string CodeEraHasReceivedClaims="era_has_received_claims";

		#region ERAs
		private static Dictionary<string,long> PathEtrans(long etransNum) {
			return new Dictionary<string,long> { { "EtransNum",etransNum } };
		}

		///<summary>The transaction's ETag, read now (getEtrans), for the calls that need If-Match.</summary>
		private static string GetEtransETag(long etransNum) {
			return Send<Etrans>(new ApiCall(ApiOperations.GetEtrans) { PathValues=PathEtrans(etransNum) }).ETag;
		}

		///<summary>attachEraClaim: the ERA's claim at clpSegmentIndex matched to claimNum, replacing an earlier match of it.</summary>
		public static void AttachEraClaim(long etransNum,int clpSegmentIndex,long claimNum) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.AttachEraClaim) { PathValues=PathEtrans(etransNum),
				Body=new AttachEraClaimRequest { ClpSegmentIndex=clpSegmentIndex,ClaimNum=claimNum } });
		}

		///<summary>detachEraClaim: the ERA's claim at clpSegmentIndex no longer matched to a claim of the practice.</summary>
		public static void DetachEraClaim(long etransNum,int clpSegmentIndex) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DetachEraClaim) { PathValues=PathEtrans(etransNum),
				Body=new DetachEraClaimRequest { ClpSegmentIndex=clpSegmentIndex } });
		}

		///<summary>updateEtransNote with the transaction's ETag: its whole note; with isEraWindowClosed, also what the ERA window's close writes (the
		///acknowledgement code, the ERA's summary, the security log).</summary>
		public static void UpdateEtransNote(long etransNum,string note,bool isEraWindowClosed) {
			Send<Etrans>(new ApiCall(ApiOperations.UpdateEtransNote) { PathValues=PathEtrans(etransNum),IfMatch=GetEtransETag(etransNum),
				Body=new UpdateEtransNoteRequest { Note=note??"",EraWindowClosed=isEraWindowClosed ? (bool?)true : null } });
		}

		///<summary>deleteEra with the transaction's ETag: the ERA, its message text unless shared, and its matches. Throws ApiException (409
		///era_has_received_claims with the program's words).</summary>
		public static void DeleteEra(long etransNum) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEra) { PathValues=PathEtrans(etransNum),IfMatch=GetEtransETag(etransNum) });
		}

		///<summary>addMissingEraSummaries: the summaries the ERAs dated in the range lack, made as the program makes them; how many were made.</summary>
		public static int AddMissingEraSummaries(DateTime dateFrom,DateTime dateTo) {
			return Send<AddMissingEraSummariesResponse>(new ApiCall(ApiOperations.AddMissingEraSummaries) {
				Body=new AddMissingEraSummariesRequest { DateFrom=DateOnly.FromDateTime(dateFrom),DateTo=DateOnly.FromDateTime(dateTo) } })
				.Value?.SummariesMade ?? 0;
		}
		#endregion ERAs
	}
}
