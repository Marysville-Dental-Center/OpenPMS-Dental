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

		///<summary>attachEraClaim: the ERA's claim at clpSegmentIndex matched to claimNum, replacing an earlier match of it; the claim procedures
		///entered from it keep their ERA link and an empty OrigRefNum takes the ERA claim's payer claim number (G16). claimIdentifier (a claim the
		///user picked by hand, the ERA claim's tracking number) becomes the claim's ClaimIdentifier; null or empty leaves it.</summary>
		public static void AttachEraClaim(long etransNum,int clpSegmentIndex,long claimNum,string? claimIdentifier=null) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.AttachEraClaim) { PathValues=PathEtrans(etransNum),
				Body=new AttachEraClaimRequest { ClpSegmentIndex=clpSegmentIndex,ClaimNum=claimNum,
					ClaimIdentifier=string.IsNullOrEmpty(claimIdentifier) ? null : claimIdentifier } });
		}

		///<summary>autoProcessEra: the ERA window's Auto Process (G19): the program's semi-automatic posting, the security log, the next insurance's
		///claims, the payment finalized when every claim posts, the ERA's note and summary. Throws ApiException (409 with the program's words).</summary>
		public static AutoProcessEraResponse AutoProcessEra(long etransNum) {
			return SaveMoney<AutoProcessEraResponse>(new object(),ApiOperations.AutoProcessEra,PathEtrans(etransNum),null)!.Value ?? new AutoProcessEraResponse();
		}

		///<summary>finalizeEraPayment with Partial: the ERA window's Batch before its windows (G17): the preauthorizations neither matched nor detached
		///detached after the program's question (detach_era_preauths), the program's refusals in its words, then the partial insurance payment with
		///the claim rows attached. Null when the question was answered No or cancelled: nothing was made. Throws ApiException.</summary>
		public static FinalizeEraPaymentResponse? FinalizeEraPaymentPartial(long etransNum,Func<ApiQuestion,string?> funcAsk) {
			FinalizeEraPaymentRequest finalizeEraPaymentRequest=new FinalizeEraPaymentRequest { Partial=true };
			ApiResponse<FinalizeEraPaymentResponse>? apiResponse=SaveMoney<FinalizeEraPaymentResponse>(new object(),ApiOperations.FinalizeEraPayment,PathEtrans(etransNum),finalizeEraPaymentRequest,funcAsk,
				funcIsThere:(x,_) => IsClaimPaymentThere(x?.ClaimPaymentNum));
			return apiResponse==null ? null : apiResponse.Value??new FinalizeEraPaymentResponse();
		}

		///<summary>finalizeClaimPaymentDates: the date finalized of the payment's claim procedures, as ClaimProcs.DateInsFinalizedHelper sets it after
		///the payment windows' OK; onlyClaimNum (0: all) for Edit Claim's insurance check (G17).</summary>
		public static void FinalizeClaimPaymentDates(long claimPaymentNum,long onlyClaimNum) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.FinalizeClaimPaymentDates) {
				PathValues=new Dictionary<string,long> { { "ClaimPaymentNum",claimPaymentNum } },
				Body=new FinalizeClaimPaymentDatesRequest { OnlyClaimNum=onlyClaimNum>0 ? onlyClaimNum : (long?)null } });
		}

		///<summary>previewEraClaim: the ERA claim payment window's rows for the ERA's claim at clpSegmentIndex matched to claimNum (G18), after the
		///program's questions asked through funcAsk; nothing is written. Null when a question was cancelled. Throws ApiException (409 cancelled when a
		///question was answered No).</summary>
		public static EraClaimPreview? PreviewEraClaim(long etransNum,int clpSegmentIndex,long claimNum,Func<ApiQuestion,string?> funcAsk) {
			PreviewEraClaimRequest previewEraClaimRequest=new PreviewEraClaimRequest { ClpSegmentIndex=clpSegmentIndex,ClaimNum=claimNum,TakesSamePayment=ClaimsArea.TypedPayments.GetTakesSamePayment() };
			return SendAnswering(dictAnswers => {
				previewEraClaimRequest.Answers=dictAnswers;
				return Send<EraClaimPreview>(new ApiCall(ApiOperations.PreviewEraClaim) { PathValues=PathEtrans(etransNum),Body=previewEraClaimRequest })
					.Value ?? new EraClaimPreview();
			},funcAsk);
		}

		///<summary>applyNextInsuranceClaims (G25): the next insurance's question by itself for the claim of an ERA's claim, as the automatically
		///processed ERAs report's Process Secondary Claims asks it; asked through funcAsk (always next_insurance_claims) and applied as sendClaims
		///does. Null when the question was cancelled: nothing was written. Throws ApiException (422 in the program's words and order).</summary>
		public static ApplyNextInsuranceClaimsResponse? ApplyNextInsuranceClaims(long etransNum,int clpSegmentIndex,long claimNum,Func<ApiQuestion,string?> funcAsk) {
			ApplyNextInsuranceClaimsRequest applyNextInsuranceClaimsRequest=new ApplyNextInsuranceClaimsRequest { ClpSegmentIndex=clpSegmentIndex,ClaimNum=claimNum };
			return SendAnswering(dictAnswers => {
				applyNextInsuranceClaimsRequest.Answers=dictAnswers;
				return Send<ApplyNextInsuranceClaimsResponse>(new ApiCall(ApiOperations.ApplyNextInsuranceClaims) { PathValues=PathEtrans(etransNum),
					Body=applyNextInsuranceClaimsRequest }).Value ?? new ApplyNextInsuranceClaimsResponse();
			},funcAsk);
		}

		///<summary>receiveEraClaim: the ERA claim payment window's save (G18) with the window's rows (rows previewEraClaim made named by RowKey), its
		///questions asked through funcAsk. False when a question was cancelled: nothing was written. Throws ApiException. saved: SaveMoney.</summary>
		public static bool ReceiveEraClaim(long etransNum,ReceiveEraClaimRequest receiveEraClaimRequest,Func<ApiQuestion,string?> funcAsk,object? saved=null,Func<IReadOnlyCollection<long>?,bool>? funcIsThere=null,
			Func<IReadOnlyCollection<long>?>? funcNumsBefore=null)
		{
			return SaveMoney<ApiEmpty>(saved??new object(),ApiOperations.ReceiveEraClaim,PathEtrans(etransNum),receiveEraClaimRequest,funcAsk,isNew:true,answersIn:nameof(ReceiveEraClaimRequest.Payment),
				funcIsThere:(_,x) => funcIsThere==null || funcIsThere(x),funcNumsBefore:funcNumsBefore)!=null;
		}

		///<summary>splitEraClaim: the ERA claim payment window's Split Procs (G18), the overpaid check's question asked through funcAsk. Null when a
		///question was cancelled. Throws ApiException (422 with the program's words, 409 claimprocs_changed for a preauthorization).</summary>
		public static ClaimSplitResult? SplitEraClaim(long etransNum,SplitEraClaimRequest splitEraClaimRequest,Func<ApiQuestion,string?> funcAsk) {
			ApiResponse<ClaimSplitResult>? apiResponse=SaveMoney<ClaimSplitResult>(new object(),ApiOperations.SplitEraClaim,PathEtrans(etransNum),splitEraClaimRequest,funcAsk);
			return apiResponse==null ? null : apiResponse.Value??new ClaimSplitResult();
		}

		///<summary>detachEraClaim: the ERA's claim at clpSegmentIndex no longer matched to a claim of the practice.</summary>
		public static void DetachEraClaim(long etransNum,int clpSegmentIndex) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DetachEraClaim) { PathValues=PathEtrans(etransNum),
				Body=new DetachEraClaimRequest { ClpSegmentIndex=clpSegmentIndex } });
		}

		///<summary>updateEtransNote with the transaction's ETag: its whole note; with isEraWindowClosed, also what the ERA window's close writes (the
		///acknowledgement code, the ERA's summary, the security log). eTag: what the note was read with; null: it is asked for now. Returns the new one.</summary>
		public static string UpdateEtransNote(long etransNum,string note,bool isEraWindowClosed,string? eTag=null) {
			return Send<Etrans>(new ApiCall(ApiOperations.UpdateEtransNote) { PathValues=PathEtrans(etransNum),IfMatch=eTag??GetEtransETag(etransNum),
				Body=new UpdateEtransNoteRequest { Note=note??"",EraWindowClosed=isEraWindowClosed ? (bool?)true : null } }).ETag;
		}

		///<summary>updateEtransNote with EraFinished alone: nothing more of this ERA is to be entered, though money of it is on no claim; false takes that back. Throws ApiException (422 era_not_finished with the reason). Only where the ERA
		///was answered with MayBeFinished or Finished: an API without the feature TypedPayments refuses it.</summary>
		public static void SetEraFinished(long etransNum,bool isFinished) {
			Send<Etrans>(new ApiCall(ApiOperations.UpdateEtransNote) { PathValues=PathEtrans(etransNum),IsCreatingWithoutIfMatch=true,Body=new UpdateEtransNoteRequest { EraFinished=isFinished } });
		}

		///<summary>updateEtransNote with ClaimsSettled alone: this claim of the ERA is right with so much less than its ERAs pay; null takes that back. missing: as the person saw it. Only with EnteredShort.IsServed: an earlier API refuses
		///it. Throws ApiException.</summary>
		public static void SettleEraClaim(long etransNum,long claimNum,decimal? missing) {
			Send<Etrans>(new ApiCall(ApiOperations.UpdateEtransNote) { PathValues=PathEtrans(etransNum),IsCreatingWithoutIfMatch=true,Body=new UpdateEtransNoteRequest {
				ClaimsSettled=new List<UpdateEtransNoteRequestClaimsSettledItem> { new UpdateEtransNoteRequestClaimsSettledItem { ClaimNum=claimNum,Missing=missing } } } });
		}

		///<summary>getEtrans835Attach: the ERA (EtransNum) of a match, as claimproc.Etrans835AttachNum names it. 0: the match is gone, as with a deleted ERA. Throws ApiException.</summary>
		public static long GetEtransNumOfAttach(long etrans835AttachNum) {
			try {
				return Send<Etrans835Attach>(new ApiCall(ApiOperations.GetEtrans835Attach) { PathValues=new Dictionary<string,long> { { "Etrans835AttachNum",etrans835AttachNum } } }).Value?.EtransNum??0;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return 0;
			}
		}

		///<summary>The transaction's note as it is stored now, and its ETag.</summary>
		public static (string note,string eTag) GetEtransNote(long etransNum) {
			ApiResponse<Etrans> apiResponse=Send<Etrans>(new ApiCall(ApiOperations.GetEtrans) { PathValues=PathEtrans(etransNum) });
			return (apiResponse.Value?.Note??"",apiResponse.ETag);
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
