// CLAIMS-MOVE-9 (docs/specs/claims-move-program.md, sections 4.1, 4.2, 4.5, 4.8 and 8, G4 to G8, G11, G12): the claims area's writers outside the
// claim windows through the OpenPMS API: the merges' and moves' references (reassignClaimReferences), a deleted procedure's rows
// (deleteProcedureClaimProcs), insurance history rows (saveInsuranceHistoryClaimProcs), multi-visit groups' claims (updateMultiVisitClaims),
// income transfers and the family balancer (transferClaimsPayAsTotal, transferInsuranceOverpayments), a payment plan's delete
// (detachClaimProcsFromPayPlan) and Database Maintenance's claim checks (runClaimsMaintenanceCheck). Each is called after the program's own part.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api {
	public static partial class ApiClaims {
		#region The kinds of the specification
		///<summary>ClaimReferenceKind: the program's writer whose claim references move.</summary>
		public const string ReferenceKindPlan="Plan";
		public const string ReferenceKindSubscriberPlan="SubscriberPlan";
		public const string ReferenceKindInsHistPlan="InsHistPlan";
		public const string ReferenceKindSubscriberDeleted="SubscriberDeleted";
		public const string ReferenceKindCarrier="Carrier";
		public const string ReferenceKindProvider="Provider";
		public const string ReferenceKindReferral="Referral";
		///<summary>updateMultiVisitClaims' Kind: CreateGroup, UpdateGroupForProc, the Ungroup button.</summary>
		public const string MultiVisitGrouped="Grouped";
		public const string MultiVisitChanged="Changed";
		public const string MultiVisitUngrouped="Ungrouped";
		///<summary>saveInsuranceHistoryClaimProcs' Action.</summary>
		public const string InsHistInserted="Inserted";
		public const string InsHistDateChanged="DateChanged";
		///<summary>createClaimsFromProcedures' Source for the two claims made without New Claim's steps (G5).</summary>
		public const string SourceOrthoAuto="OrthoAuto";
		public const string SourceRepeatCharge="RepeatCharge";
		#endregion The kinds of the specification

		#region Merges and moves (G8)
		///<summary>reassignClaimReferences, after the program's own part of the merge or move: the rows changed in each table of the area (claim,
		///claimproc, etrans). intoNum is null for SubscriberDeleted; patNum is InsHistPlan's patient. Throws ApiException (409 with the program's
		///words when a subscriber cannot be deleted).</summary>
		///context (CLAIMS-MOVE-13, S26): ContextPlanRepair for SubscriberDeleted from the plan repair (no permission); null otherwise.
		public static Dictionary<string,int> ReassignClaimReferences(string kind,long fromNum,long? intoNum,long? patNum=null,string? context=null) {
			ReassignClaimReferencesResponse? response=Send<ReassignClaimReferencesResponse>(new ApiCall(ApiOperations.ReassignClaimReferences) {
				Body=new ReassignClaimReferencesRequest { Kind=kind,FromNum=fromNum,IntoNum=intoNum,PatNum=patNum,Context=context } }).Value;
			Dictionary<string,int> dictRows=new Dictionary<string,int>(StringComparer.Ordinal);
			if(response==null || response.RowsChanged.ValueKind!=JsonValueKind.Object) {
				return dictRows;
			}
			foreach(JsonProperty jsonProperty in response.RowsChanged.EnumerateObject()) {
				if(jsonProperty.Value.ValueKind==JsonValueKind.Number && jsonProperty.Value.TryGetInt32(out int count)) {
					dictRows[jsonProperty.Name]=count;
				}
			}
			return dictRows;
		}
		#endregion Merges and moves (G8)

		#region Procedures (G4, G6, G7)
		///<summary>deleteProcedureClaimProcs: Procedures.Delete's claim checks (none when isForce) and every claimproc row of the procedure deleted.
		///Answers with the rows deleted. Throws ApiException (409 in the program's words).</summary>
		public static List<long> DeleteProcedureClaimProcs(long procNum,bool isForce) {
			return Send<DeleteProcedureClaimProcsResponse>(new ApiCall(ApiOperations.DeleteProcedureClaimProcs) {
				Body=new DeleteProcedureClaimProcsRequest { ProcNum=procNum,Force=isForce ? true : (bool?)null } }).Value?.Deleted ?? new List<long>();
		}

		///<summary>saveInsuranceHistoryClaimProcs: an existing-other procedure's insurance history rows on the subscriber, after the program wrote the
		///procedure (action Inserted or DateChanged). Answers with the procedure's rows after the change.</summary>
		public static List<ClaimProc> SaveInsuranceHistoryClaimProcs(long procNum,long insSubNum,string action) {
			return Send<ClaimProcList>(new ApiCall(ApiOperations.SaveInsuranceHistoryClaimProcs) {
				Body=new SaveInsuranceHistoryClaimProcsRequest { ProcNum=procNum,InsSubNum=insSubNum,Action=action } }).Value?.Items ?? new List<ClaimProc>();
		}

		///<summary>updateMultiVisitClaims, after the program wrote its procmultivisit rows: the group's claims between in process and waiting to send.
		///Answers with the claims written.</summary>
		public static List<long> UpdateMultiVisitClaims(string kind,List<long> listProcNums) {
			return Send<UpdateMultiVisitClaimsResponse>(new ApiCall(ApiOperations.UpdateMultiVisitClaims) {
				Body=new UpdateMultiVisitClaimsRequest { Kind=kind,ProcNums=listProcNums.Distinct().ToList() } }).Value?.ClaimNums ?? new List<long>();
		}
		#endregion Procedures (G4, G6, G7)

		#region Account and payment plans (G11)
		///<summary>transferClaimsPayAsTotal: the family's claim payments by total moved onto their procedures (ZZZFIX first), with the security log
		///under logText when rows were made. clinicNum (CLAIMS-MOVE-13, S24): the clinic the caller works in, for the unearned split of a by-total
		///payment whose claim has no procedure row (the program's current clinic).</summary>
		public static TransferClaimsPayAsTotalResponse TransferClaimsPayAsTotal(long patNum,string logText,long clinicNum=0) {
			return Send<TransferClaimsPayAsTotalResponse>(new ApiCall(ApiOperations.TransferClaimsPayAsTotal) {
				Body=new TransferClaimsPayAsTotalRequest { PatNum=patNum,LogText=Bound(logText),ClinicNum=clinicNum } }).Value
				?? new TransferClaimsPayAsTotalResponse();
		}

		///<summary>transferInsuranceOverpayments: the family's insurance overpayments into supplemental rows, their insurance payments and unearned
		///patient payments, as the Family Balancer's tool inserts them. payDate and payType null: the program's defaults.</summary>
		public static TransferInsuranceOverpaymentsResponse TransferInsuranceOverpayments(long patNum,DateTime? payDate,long? payType,string logText) {
			return Send<TransferInsuranceOverpaymentsResponse>(new ApiCall(ApiOperations.TransferInsuranceOverpayments) {
				Body=new TransferInsuranceOverpaymentsRequest { PatNum=patNum,PayDate=payDate==null ? (DateOnly?)null : DateOnly.FromDateTime(payDate.Value),
					PayType=payType,LogText=Bound(logText) } }).Value ?? new TransferInsuranceOverpaymentsResponse();
		}

		///<summary>detachClaimProcsFromPayPlan: an insurance payment plan's claimproc rows get PayPlanNum 0 before the program deletes the plan. Throws
		///ApiException (409 in the program's words while a received or supplemental row is on the plan).</summary>
		public static List<long> DetachClaimProcsFromPayPlan(long payPlanNum) {
			return Send<DetachClaimProcsFromPayPlanResponse>(new ApiCall(ApiOperations.DetachClaimProcsFromPayPlan) {
				Body=new DetachClaimProcsFromPayPlanRequest { PayPlanNum=payPlanNum } }).Value?.Detached ?? new List<long>();
		}

		///<summary>A security log text the specification takes (at most 255 characters); null for blank, so the API's default is written.</summary>
		private static string? Bound(string text) {
			if(string.IsNullOrWhiteSpace(text)) {
				return null;
			}
			return text.Length<=255 ? text : text.Substring(0,255);
		}
		#endregion Account and payment plans (G11)

		#region Database maintenance (G12)
		///<summary>runClaimsMaintenanceCheck: one of the program's claim checks by its method name, in Check or Fix (the fix and its dbmlog rows the
		///API's). patNum for a patient-specific check (0: every patient).</summary>
		public static ClaimsMaintenanceCheckResult RunClaimsMaintenanceCheck(string checkName,bool isFix,bool verbose,long patNum) {
			return Send<ClaimsMaintenanceCheckResult>(new ApiCall(ApiOperations.RunClaimsMaintenanceCheck) {
				Body=new RunClaimsMaintenanceCheckRequest { Check=checkName,Mode=isFix ? "Fix" : "Check",PatNum=patNum>0 ? patNum : (long?)null,
					Verbose=verbose ? true : (bool?)null } }).Value ?? new ClaimsMaintenanceCheckResult { Check=checkName };
		}
		#endregion Database maintenance (G12)
	}
}
