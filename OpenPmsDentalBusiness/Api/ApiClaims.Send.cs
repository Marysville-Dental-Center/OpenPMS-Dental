// CLAIMS-MOVE-5 (docs/specs/claims-move-program.md, sections 4.4 and 6): sending claims through the OpenPMS API: Send Claims' validation
// (validateClaims), the send (sendClaims), a printed claim recorded (markClaimsPrinted), Undo of a send (undoClaimSends), Edit Claim's Resend
// (resendClaim, with the claim's ETag) and Claims to Send's Retry (retryClaim).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		///<summary>422: a claim of the batch fails validation (the problem's field errors name each claim).</summary>
		public const string CodeClaimsInvalid="claims_invalid";
		///<summary>409: a procedure on a claim needs attachments its provider has not completed.</summary>
		public const string CodeAttachmentsIncomplete="attachments_incomplete";
		///<summary>409, sent from Insurance Claims (Context SendClaims): a claim was received since the window read its list. Nothing of the batch went. One that was sent or printed is CodeAlreadySent.</summary>
		public const string CodeClaimReceived="claim_received";
		///<summary>409, sent from Insurance Claims: a claim was held or set to unsent since the window read its list. Nothing of the batch went.</summary>
		public const string CodeClaimNotWaiting="claim_not_waiting";

		#region Sending
		///<summary>validateClaims: what the program's Send Claims checks find for each claim, writing nothing.</summary>
		public static List<ClaimValidation> ValidateClaims(List<long> listClaimNums) {
			return Send<ClaimValidationList>(new ApiCall(ApiOperations.ValidateClaims) { Body=new ValidateClaimsRequest { ClaimNums=Distinct(listClaimNums) } })
				.Value?.Items ?? new List<ClaimValidation>();
		}

		///<summary>sendClaims: the claims' 837 batch, all or nothing (422 claims_invalid, 409 attachments_incomplete), each sent claim received as no
		///payment when the practice auto-receives claims without assignment, the next insurance's question asked through funcAsk before anything is
		///written (G15). Null when a question was cancelled: nothing was sent. context: the window that sends (SendClaims or EditClaim); null for the
		///API's default, SendClaims. Throws ApiException.</summary>
		public static ClaimSendResult? SendClaims(List<long> listClaimNums,Func<ApiQuestion,string?> funcAsk,string? context=null) {
			SendClaimsRequest sendClaimsRequest=new SendClaimsRequest { ClaimNums=Distinct(listClaimNums),Context=context };
			return SendAnswering(dictAnswers => {
				sendClaimsRequest.Answers=dictAnswers;
				return Send<ClaimSendResult>(new ApiCall(ApiOperations.SendClaims) { Body=sendClaimsRequest }).Value ?? new ClaimSendResult();
			},funcAsk);
		}

		///<summary>markClaimsPrinted: the claims' printed transactions and their status, as the program's print records them, then the receive as no
		///payment and, unless askNextInsurance is false (claims printed from that question), the next insurance's question through funcAsk (G15).
		///False when a question was cancelled: nothing was marked. Throws ApiException. funcGetKey: the idempotency key of the request with these answers (null without), for a caller that sends it again.</summary>
		public static bool MarkClaimsPrinted(List<long> listClaimNums,bool askNextInsurance,Func<ApiQuestion,string?> funcAsk,Func<IReadOnlyDictionary<string,string>?,string>? funcGetKey=null) {
			MarkClaimsPrintedRequest markClaimsPrintedRequest=new MarkClaimsPrintedRequest { ClaimNums=Distinct(listClaimNums),
				AskNextInsurance=askNextInsurance ? (bool?)null : false };
			return SendAnswering(dictAnswers => {
				markClaimsPrintedRequest.Answers=dictAnswers;
				return Send<ApiEmpty>(new ApiCall(ApiOperations.MarkClaimsPrinted) { Body=markClaimsPrintedRequest,IdempotencyKey=funcGetKey?.Invoke(dictAnswers) }).Value ?? new ApiEmpty();
			},funcAsk)!=null;
		}

		///<summary>undoClaimSends: Send Claims' Undo for the transactions; answers with the claims put back to waiting to send.</summary>
		public static List<long> UndoClaimSends(List<long> listEtransNums) {
			return Send<UndoClaimSendsResponse>(new ApiCall(ApiOperations.UndoClaimSends) { Body=new UndoClaimSendsRequest { EtransNums=Distinct(listEtransNums) } })
				.Value?.ClaimNums ?? new List<long>();
		}

		///<summary>resendClaim with the claim's ETag read now (getClaim): Edit Claim's Resend, as a replacement or as the original again.
		///CLAIMS-MOVE-13 (S14): the API then receives the claim as no payment when the practice does that, and asks the next insurance's question
		///(409 question, before anything is written) through funcAsk, sent again with the Answers. Null when staff cancelled a question. After a Resend that got no answer (until SettleResend), the next one is that one again, so that the
		///claim goes once: actionWasEarlier is called when it was answered. Not when the claim was changed since and the first never arrived: then it is a new one.</summary>
		public static Claim? ResendClaim(long claimNum,bool isReplacement,Func<ApiQuestion,string?>? funcAsk=null,Action? actionWasEarlier=null) {
			Dictionary<string,long> dictPath=PathClaim(claimNum);
			JsonObject jsonObjectBody=MakeResendBody(isReplacement);
			bool isEarlier=IsResendUnsettled(claimNum,isReplacement);
			ApiResponse<Claim>? SendOnce() => SaveMoney<Claim>(new object(),ApiOperations.ResendClaim,dictPath,jsonObjectBody,funcAsk,() => GetClaimETag(claimNum),isTellingEarlier:false);
			ApiResponse<Claim>? apiResponse;
			try {
				apiResponse=SendOnce();
			}
			catch(ApiPreconditionFailedException) when(isEarlier) {//the answer that was lost would have come now, so there is none
				isEarlier=false;
				apiResponse=SendOnce();
			}
			if(apiResponse!=null && isEarlier) {
				actionWasEarlier?.Invoke();
			}
			return apiResponse==null ? null : apiResponse.Value??new Claim();
		}

		private static JsonObject MakeResendBody(bool isReplacement) {
			return Procs.ProcedureCalls.ToBody(new ResendClaimRequest { AsReplacement=isReplacement ? (bool?)true : null });
		}

		///<summary>Whether a Resend of this claim got no answer, and nobody knows what became of it.</summary>
		internal static bool IsResendUnsettled(long claimNum,bool isReplacement) {
			return GetSession().KeptSaves.GetUnsettled(GetSignature(ApiOperations.ResendClaim,PathClaim(claimNum),MakeResendBody(isReplacement)))!=null;
		}

		///<summary>What became of a Resend without an answer is known by now: the next one is a new one.</summary>
		internal static void SettleResend(long claimNum,bool isReplacement) {
			ApiKeptSaves apiKeptSaves=GetSession().KeptSaves;
			ApiKeptSave? apiKeptSave=apiKeptSaves.GetUnsettled(GetSignature(ApiOperations.ResendClaim,PathClaim(claimNum),MakeResendBody(isReplacement)));
			if(apiKeptSave!=null) {
				apiKeptSaves.NoteMoney(apiKeptSave,isSettled:true);
			}
		}

		///<summary>deleteClaimWithProcedures with the claim's ETag read now (getClaim): the program's claim delete (its procedures back to estimates or
		///removed, its transactions detached, the security log). context (CLAIMS-MOVE-11): ContextEditClaim for Edit Claim's Delete (a
		///preauthorization's then needs ClaimView only); null for Send Claims' (ClaimDelete). Throws ApiException (409 with the program's words when
		///refused).</summary>
		public static void DeleteClaimWithProcedures(long claimNum,string? context=null) {
			Dictionary<string,long> dictPath=PathClaim(claimNum);
			ApiResponse<Claim> apiResponseRead=Send<Claim>(new ApiCall(ApiOperations.GetClaim) { PathValues=dictPath });
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteClaimWithProcedures) { PathValues=dictPath,IfMatch=apiResponseRead.ETag,
				Query=QueryContext(context) });
		}

		///<summary>retryClaim: the claim's failed delivery sent again (on channel when given) and the claim marked sent as a send marks it.
		///idempotencyKey (CLAIMS-MOVE-12, F26): the retry's own key (Claims to Send's ClaimRetry.Key), so a repeat of the same retry is not sent
		///twice; null for a new key. deliveryNum (CLAIMS-MOVE-13, S15): the delivery the window showed; 0 for the claim's latest.</summary>
		public static Claim? RetryClaim(long claimNum,string? channel,string? idempotencyKey=null,long deliveryNum=0) {
			return Send<Claim>(new ApiCall(ApiOperations.RetryClaim) { PathValues=PathClaim(claimNum),
				Body=new RetryClaimRequest { Channel=string.IsNullOrEmpty(channel) ? null : channel,DeliveryNum=deliveryNum>0 ? deliveryNum : (long?)null },
				IdempotencyKey=string.IsNullOrEmpty(idempotencyKey) ? null : idempotencyKey }).Value;
		}
		#endregion Sending
	}
}
