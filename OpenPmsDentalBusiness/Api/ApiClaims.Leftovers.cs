// CLAIMS-MOVE-10 (docs/specs/claims-move-program.md, sections 4.1 and 4.3): the writers the close audit found: a claim procedure's fields changed
// (updateClaimProc: a preauthorization's rows set back to Preauth), a payer's over- or underpayment pending its correction and made a supplemental
// payment (setPendingSupplementalClaimProc). Each write on a row sends the row's ETag, read with its get operation just before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		#region Claim procedures, the close audit's writers
		///<summary>updateClaimProc with the row's ETag read now (getClaimProc): only the fields set in claimProcUpdate change. context (CLAIMS-MOVE-11):
		///the caller's case when the program checks other permissions in it (ContextPreauthClaimCheck); null for the update as published. Throws
		///ApiException (403 without the permission, 422 for a row the operation does not change). isInsEditLog (MA-ROUTE-INS): the API writes the coverage's edit log too,
		///for an insurance adjustment without a context alone. With ContextMarkAllReceived a row that is not waiting any more, for example because its payment arrived, is left as it is. actionRead: SaveClaimProc.</summary>
		public static ClaimProc? UpdateClaimProc(long claimProcNum,ClaimProcUpdate claimProcUpdate,string? context=null,bool isInsEditLog=false,Action<ClaimProc>? actionRead=null) {
			Dictionary<string,long> dictPath=PathClaimProc(claimProcNum);
			ApiResponse<ClaimProc> apiResponseRead=Send<ClaimProc>(new ApiCall(ApiOperations.GetClaimProc) { PathValues=dictPath });
			actionRead?.Invoke(apiResponseRead.Value??new ClaimProc());
			if(context==ContextMarkAllReceived && !string.IsNullOrEmpty(apiResponseRead.Value?.Status) && apiResponseRead.Value!.Status!=nameof(ClaimProcStatus.NotReceived)) {
				return apiResponseRead.Value;
			}
			return Send<ClaimProc>(new ApiCall(ApiOperations.UpdateClaimProc) { PathValues=dictPath,IfMatch=apiResponseRead.ETag,Body=claimProcUpdate,
				Query=QueryContext(context,isInsEditLog:isInsEditLog) }).Value;
		}

		///<summary>setPendingSupplementalClaimProc on claimProcNum: on the payment's own row it makes the pending row of an over- or underpayment, on a
		///pending row it changes the amount, or with ToSupplemental makes it a received supplemental payment. Throws ApiException.</summary>
		public static ClaimProc? SetPendingSupplementalClaimProc(long claimProcNum,SetPendingSupplementalClaimProcRequest setPendingSupplementalClaimProcRequest) {
			return Send<ClaimProc>(new ApiCall(ApiOperations.SetPendingSupplementalClaimProc) { PathValues=PathClaimProc(claimProcNum),
				Body=setPendingSupplementalClaimProcRequest }).Value;
		}
		#endregion Claim procedures, the close audit's writers

		#region The callers' cases (CLAIMS-MOVE-11)
		///<summary>updateClaimProc: Edit Claim's repair inside the claim's check on a preauthorization (ClaimL.ClaimIsValid); ClaimView only.</summary>
		public const string ContextPreauthClaimCheck="PreauthClaimCheck";
		///<summary>deleteClaimProc and setPendingSupplementalClaimProc: Edit Claim's Overpaid/Underpaid (FormClaimOverpay); ClaimView only.</summary>
		public const string ContextOverpaidUnderpaid="OverpaidUnderpaid";
		///<summary>deleteClaimProc: a new claim's procedures that are not complete, taken off at Edit Claim's first showing; ClaimView only.</summary>
		public const string ContextNewClaimIncompleteProcedures="NewClaimIncompleteProcedures";
		///<summary>deleteClaimProc: Edit Insurance Adjustment's Delete (FormInsAdj); no permission, as the Insurance Plan window checks none.</summary>
		public const string ContextInsuranceAdjustment="InsuranceAdjustment";
		///<summary>deleteClaimProc: the Claim Procedure window's Cancel after Edit Procedure's Add Estimate; InsWriteOffEdit at DateEntryC.</summary>
		public const string ContextAddEstimateCancel="AddEstimateCancel";
		///<summary>deleteClaimProc (CLAIMS-MOVE-12, G32): the Claim Procedure window's Delete (FormClaimProc); InsWriteOffEdit at the procedure's
		///DateEntryC, and ClaimSentEdit for a row on a sent or received claim; DeleteAfterValidating's refusals in the program's words.</summary>
		public const string ContextClaimProcWindow="ClaimProcWindow";
		///<summary>deleteClaimProc (CLAIMS-MOVE-12, G32): Edit Procedure's Cancel of a new procedure, each estimate row the window made (on no
		///claim, of a procedure the user entered today); no permission, as the window checks none there.</summary>
		public const string ContextNewProcedureCancel="NewProcedureCancel";
		///<summary>deleteClaimWithProcedures: Edit Claim's Delete (a preauthorization's needs ClaimView only, as the window enables it).</summary>
		public const string ContextEditClaim="EditClaim";
		///<summary>createClaimPaymentBatch: Unfinalized Insurance Payments' Create Check, for its own nothing to attach words.</summary>
		public const string SourceUnfinalizedInsPay="UnfinalizedInsPay";
		///<summary>updateClaimProc (CLAIMS-MOVE-13, S6): Yes to Edit Claim's "mark them all as received?" after By Procedure or Pay in Place, each
		///NotReceived row (or its lab's) set Received with today's DateCP and DateEntry now; ClaimView, no log.</summary>
		public const string ContextMarkAllReceived="MarkAllReceived";
		///<summary>updateClaimProc (CLAIMS-MOVE-13, S11): By Procedure on Edit Claim's ortho auto rows (Status Received, InsPayAmt 0, DateEntry now,
		///the claim's supplemental transfers removed); InsPayCreate, no log.</summary>
		public const string ContextOrthoAutoZero="OrthoAutoZero";
		///<summary>updateClaimProc (CLAIMS-MOVE-13, S11): Edit Procedure's Do Not Bill to Ins (NoBillIns alone); InsWriteOffEdit at DateEntryC, no
		///log.</summary>
		public const string ContextProcEditNoBillIns="ProcEditNoBillIns";
		///<summary>updateClaimProc (CLAIMS-MOVE-13, S11): Edit Procedure's save and Edit All Procedures carrying the procedure's date, provider and
		///clinic to its rows (ProcDate, ProvNum, ClinicNum alone); no permission, no log.</summary>
		public const string ContextProcFieldsToRows="ProcFieldsToRows";
		///<summary>saveClaimEdit (CLAIMS-MOVE-13, S12): Edit Claim's OK recalculating the next insurance's claims (Recalculate alone); ClaimView, no
		///ClaimSentEdit check, no log.</summary>
		public const string ContextNextInsuranceRecalc="NextInsuranceRecalc";
		///<summary>updateClaimPayment (CLAIMS-MOVE-13, S8): Edit Deposit's save, delete and detach (DepositNum alone); DepositSlips only.</summary>
		public const string ContextDepositEdit="DepositEdit";
		///<summary>saveClaimProc's Context and deleteClaimProc's Opener (CLAIMS-MOVE-13, e404dcf): the Claim Procedure window opened from Edit
		///Procedure's insurance grid (its NoPermissionProc rule: 403 for a locked procedure or one the caller may not edit).</summary>
		public const string ContextProcEdit="ProcEdit";
		///<summary>deleteClaimProc's Opener, with ContextClaimProcWindow: says that the window was opened from an ERA's payment.</summary>
		public const string OpenerEraClaimPay="EraClaimPay";
		///<summary>reassignClaimReferences SubscriberDeleted (CLAIMS-MOVE-13, S26): the program's repair of a subscriber whose plan is missing
		///(InsSubs.ValidatePlanNum); no permission.</summary>
		public const string ContextPlanRepair="PlanRepair";

		///<summary>The query of an operation's optional Context (and deleteClaimProc's Opener, and InsEditLog when it is asked for); null when there is none.</summary>
		private static IReadOnlyList<KeyValuePair<string,string>>? QueryContext(string? context,string? opener=null,bool isInsEditLog=false) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			if(!string.IsNullOrEmpty(context)) {
				listQuery.Add(new KeyValuePair<string,string>("Context",context!));
			}
			if(!string.IsNullOrEmpty(opener)) {
				listQuery.Add(new KeyValuePair<string,string>("Opener",opener!));
			}
			if(isInsEditLog) {
				listQuery.Add(new KeyValuePair<string,string>("InsEditLog","true"));
			}
			return listQuery.Count==0 ? null : listQuery;
		}
		#endregion The callers' cases (CLAIMS-MOVE-11)

		#region The last gaps (CLAIMS-MOVE-11: G27, G28, G29)
		///<summary>createClaimProcEstimate (G27): Edit Procedure's Add Estimate for the plan and subscriber picked, the row CreateEst makes with what
		///ComputeBaseEst computes from the window's procedure, saved; Created false answers the plan's row the procedure had, unchanged. Throws
		///ApiException (422 for a lab, 403 without InsWriteOffEdit).</summary>
		public static CreateClaimProcEstimateResponse CreateClaimProcEstimate(CreateClaimProcEstimateRequest createClaimProcEstimateRequest) {
			return Send<CreateClaimProcEstimateResponse>(new ApiCall(ApiOperations.CreateClaimProcEstimate) { Body=createClaimProcEstimateRequest }).Value
				?? new CreateClaimProcEstimateResponse();
		}

		///<summary>createInsuranceAdjustment (G28): Edit Insurance Adjustment's Add, the row CreateInsPlanAdjustment makes with the window's values.
		///Throws ApiException (422 when the subscriber is not of the plan). saved: SaveMoney: nothing else keeps a second one from being made after an answer that was lost.</summary>
		public static ClaimProc CreateInsuranceAdjustment(CreateInsuranceAdjustmentRequest createInsuranceAdjustmentRequest,object? saved=null) {
			return SaveMoney<ClaimProc>(saved??new object(),ApiOperations.CreateInsuranceAdjustment,null,createInsuranceAdjustmentRequest,isNew:true,
				funcIsThere:(x,_) => (x?.ClaimProcNum??0)==0 || IsThere(ApiOperations.GetClaimProc,PathClaimProc(x!.ClaimProcNum!.Value)))!.Value ?? new ClaimProc();
		}

		///<summary>requestEligibility (G29): x270Controller.RequestBenefits in the API: the batch number, the 270 built, sent and recorded, its answer
		///recorded and the 270's note. Throws ApiException (422 with the program's words for missing information or no default clearinghouse; 503 and
		///502 for a connection failure and an answer that is not X12, the 270 deleted then).</summary>
		public static RequestEligibilityResponse RequestEligibility(RequestEligibilityRequest requestEligibilityRequest,
			System.Threading.CancellationToken cancellationToken=default)
		{
			return SendNew<RequestEligibilityResponse>(new ApiCall(ApiOperations.RequestEligibility) { Body=requestEligibilityRequest,
				CancellationToken=cancellationToken }).Value ?? new RequestEligibilityResponse();
		}

		///<summary>deleteEligibilityRequest (G29) with the 270's ETag read now (getEtrans): the 270 window's Delete, the 271 and the 270 with their
		///message texts. Throws ApiException (422 when the transaction is not a 270).</summary>
		public static void DeleteEligibilityRequest(long etransNum) {
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteEligibilityRequest) { PathValues=PathEtrans(etransNum),IfMatch=GetEtransETag(etransNum) });
		}
		#endregion The last gaps (CLAIMS-MOVE-11: G27, G28, G29)
	}
}
