// CLAIMS-MOVE (docs/specs/claims-move-program.md; the owner, 2026-12-16: the claims area moves to the API whole, with the program's own claims
// code kept behind the setting Legacy Open Dental claims): whether the claims area goes to the OpenPMS API on this computer (IsClaimsAreaServed),
// the setting's owner calls (getClaimsOwner, setClaimsOwner), and the claims area's operations, one method per writer of the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, section 8.1): who sends this practice's claims, and who writes what a send writes.</summary>
	public enum ClaimsSender {
		///<summary>The program, which owns the area too: it sends through its own connections and writes the rows itself.</summary>
		Program,
		///<summary>The OpenPMS API (sendClaims).</summary>
		Api,
		///<summary>The program through its own connections, asking the API first and telling it the result: the API owns the area.</summary>
		ProgramAskingApi,
	}

	///<summary>The claims area through the signed-in user's session (ApiConnection). The business methods call these once IsClaimsAreaServed is
	///true; with it false the program's own code runs unchanged (the legacy path, kept as the reference of the move's review). Throws ApiException.
	///</summary>
	public static partial class ApiClaims {
		public const string ResourcePath="/claims";
		///<summary>The feature that says the API is the claims area's one writer (specification 6631242, decision 2026-12-16).</summary>
		public const string FeatureClaimsArea="ClaimsArea";
		///<summary>LEGACY-SEND: the feature that says the API keeps the claims area also while the program sends (specification, decision 2026-12-23).</summary>
		public const string FeatureLegacySending="ClaimsLegacySending";
		///<summary>The problem codes of the area (the specification's words).</summary>
		public const string CodeClaimsInFlight="claims_in_flight";
		public const string CodeClaimsOwnedByProgram="claims_owned_by_program";
		public const string CodeQuestion="question";

		///<summary>The operations the area's adapters use; the server must list them all, and the feature ClaimsArea, for the area to be served.
		///</summary>
		public static string[] OperationIds { get; }=new[] {
			"recomputeClaimEstimates","createClaimsFromProcedures","validateClaims","sendClaims","resendClaim","retryClaim","markClaimsPrinted",
			"saveClaimEdit","deleteClaimWithProcedures","splitClaim","saveClaimProc","receiveClaimPayment","zeroOutClaims","updateClaimsCustomTracking",
			"assignClaimTrackings","attachClaimsToClaimPayment","detachClaimsFromClaimPayment","fixInsurancePayments","attachEraClaim","detachEraClaim",
			"receiveEraClaim","autoProcessEra","finalizeEraPayment","acknowledgeEras","getClaimsOwner","setClaimsOwner",
			//CLAIMS-MOVE-4 on: every further operation the routed writers call (lead, 2026-12-16: a partly built API never turns the switch on).
			"getClaim","cancelNewClaim","undoClaimSends","getEtrans","updateEtransNote","deleteEra","addMissingEraSummaries",
			//CLAIMS-MOVE-7: Edit Claim, the Claim Procedure window, the insurance payment windows and a tracking entry's edit.
			"getClaimProc","deleteClaimProc","getClaimPayment","createClaimPayment","updateClaimPayment","deleteClaimPayment","setClaimPaymentRowOrder",
			"getClaimTracking","updateClaimTracking",
			//CLAIMS-MOVE-6 follow-up: the date finalized after the ERA window's Batch (G17).
			"finalizeClaimPaymentDates",
			//CLAIMS-MOVE-6 follow-up: the ERA claim payment window (G18).
			"previewEraClaim","splitEraClaim",
			//CLAIMS-MOVE-7 follow-up: Finalize Payment and Create Check (G22).
			"createClaimPaymentBatch",
			//CLAIMS-MOVE-5 follow-up: Process Unsent Claims of the Next Insurance of the automatically processed ERAs (G25).
			"applyNextInsuranceClaims",
			//CLAIMS-MOVE-6 follow-up: a medical EOB file the program's picker chose, and Edit Claim's medical EOB prompt (G26).
			"createClaimAttach",
			//CLAIMS-MOVE-8: the estimate computations that save nothing.
			"previewClaimEstimates",
			//CLAIMS-MOVE-9: the writers outside the claim windows (G4, G6, G7, G8, G11, G12).
			"reassignClaimReferences","deleteProcedureClaimProcs","saveInsuranceHistoryClaimProcs","updateMultiVisitClaims","transferClaimsPayAsTotal",
			"transferInsuranceOverpayments","detachClaimProcsFromPayPlan","runClaimsMaintenanceCheck",
			//CLAIMS-MOVE-10: a preauthorization's rows set back to Preauth (E7), Overpaid/Underpaid and To Supplemental (E2).
			"updateClaimProc","setPendingSupplementalClaimProc",
			//CLAIMS-MOVE-11: Edit Procedure's Add Estimate (G27), Edit Insurance Adjustment's Add (G28), eligibility and its Delete (G29).
			"createClaimProcEstimate","createInsuranceAdjustment","requestEligibility","deleteEligibilityRequest",
			//CLAIMS-MOVE-11 follow-up: the secondary claims' fee update without a recompute (G31).
			"updateSecondaryClaimFees",
		};

		///<summary>Those whose refusals show their title alone, but for the codes that ApiTransport names: a send is about a batch of claims, whose reasons are told claim by claim.</summary>
		private static readonly string[] _arrayOperationIdsTitleOnly={ "sendClaims","resendClaim","retryClaim","validateClaims","requestEligibility" };

		///<summary>Whether a refusal of the operation says why in the problem's detail, in the program's words, which are then shown to the user: "The insurance payment cannot be deleted" alone does
		///not say that it is on a deposit.</summary>
		internal static bool IsDetailForUser(string operationId) {
			return OperationIds.Contains(operationId) && !_arrayOperationIdsTitleOnly.Contains(operationId);
		}

		///<summary>The operations of the setting's owner (getClaimsOwner, setClaimsOwner): Setup changes the setting through them once listed.</summary>
		public static string[] OperationIdsOwner { get; }=new[] { "getClaimsOwner","setClaimsOwner" };

		#region Session
		///<summary>Tests only: the session the calls go through (one to the fake API). Null in the program, which uses ApiConnection's.</summary>
		public static Func<ApiSession>? FuncGetSessionOverride { get; set; }

		private static ApiSession GetSession() {
			return FuncGetSessionOverride!=null ? FuncGetSessionOverride() : ApiConnection.GetSession();
		}

		private static ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return GetSession().Send<T>(apiCall);
		}

		///<summary>Something new that is no money (SaveMoney), of a click: the same again as the next save after no answer came is there once (KeptCreates.Send).</summary>
		private static ApiResponse<T> SendNew<T>(ApiCall apiCall,Func<T,bool>? funcIsThere=null) where T:class {
			return Rows.KeptCreates.Send<T>(GetSession(),new object(),apiCall,funcIsThere:funcIsThere);
		}
		#endregion Session

		#region The switch
		///<summary>Whether the claims area's writers call the API on this computer (docs/specs/claims-move-program.md, section 3): the setting Legacy
		///Open Dental claims is off and the API serves the area (the feature ClaimsArea and every operation of OperationIds). False runs the program's
		///own code, unchanged. Until the API lists ClaimsArea it is false, so nothing changes. Throws ApiAreaUnavailableException only when the API
		///served the area in this sign-in's session and does not answer now: the area is then never written directly.
		///LEGACY-SEND: with the setting on it is false too, unless the database has the second row (ClaimsLegacySetting.KEY_SENDING_ONLY): then the area is the API's all the same, and
		///never written directly: true, or ApiAreaUnavailableException. Who sends is another question: GetSender.
		///Tests decide it through ApiRouting.FuncIsRoutedOverride (ApiArea.Claims).</summary>
		public static bool IsClaimsAreaServed() {
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return ApiRouting.FuncIsRoutedOverride(ApiArea.Claims);
			}
			return IsClaimsAreaServed(ClaimsLegacySetting.GetOwner());
		}

		private static bool IsClaimsAreaServed(ClaimsAreaOwner claimsAreaOwner) {
			switch(claimsAreaOwner) {
				case ClaimsAreaOwner.Program:
					return false;//The program owns the area: the API is not asked.
				case ClaimsAreaOwner.ApiProgramSends:
					CheckServedForProgramSends(ApiConnection.GetAddress()!=null,ApiConnection.GetCapabilitiesOpening,ApiConnection.FailFast,ApiConnection.GetAddressText());
					return true;
				default:
					return IsClaimsAreaServed(ApiConnection.GetAddress()!=null,ApiConnection.GetCapabilitiesOpening,ApiConnection.GetCapabilities,
						ApiConnection.FailFast,ApiConnection.GetAddressText());
			}
		}

		///<summary>LEGACY-SEND: with the setting on and the second row there, every program of the database leaves the area to the API, so there is no way back to the program's own code:
		///returns when the API serves the area and the program's sends (FeatureLegacySending), else throws ApiAreaUnavailableException. An ApiException of the session (it ended) goes on, as
		///with the setting off. The parameters are IsClaimsAreaServed's.</summary>
		public static void CheckServedForProgramSends(bool hasAddress,Func<SystemCapabilities?> funcGetCapabilities,ApiFailFast apiFailFast,string addressText) {
			if(!hasAddress) {
				throw ApiAreaUnavailableException.MakeNoAddress(ApiArea.Claims);
			}
			if(apiFailFast.IsFailing()) {
				throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,addressText);
			}
			SystemCapabilities? systemCapabilities;
			try {
				systemCapabilities=funcGetCapabilities();
			}
			catch(ApiConfigurationException ex) {
				throw ApiAreaUnavailableException.MakeCannotAsk(ApiArea.Claims,ex);
			}
			catch(ApiException ex) when(ex.Status==0 && ex.Code!="signed_out") {//No answer came.
				apiFailFast.NoteFailure(ex);
				throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,addressText,ex);
			}
			if(systemCapabilities==null || !IsProgramSendsServed(systemCapabilities)) {
				throw ApiAreaUnavailableException.MakeClaimsNeedNewerApi();
			}
		}

		///<summary>The area with every operation of it, and the program's sends with theirs.</summary>
		private static bool IsProgramSendsServed(SystemCapabilities systemCapabilities) {
			return ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) && ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Claims)
				&& ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureLegacySending) && ApiRouting.IsServed(systemCapabilities,OperationIdsLegacySending);
		}

		///<summary>Tests only, with ApiRouting.FuncIsRoutedOverride: false: the area is the API's and the program sends. Null: the API sends what it owns.</summary>
		public static Func<bool>? FuncIsSendingTheApisOverride { get; set; }

		///<summary>LEGACY-SEND, slice LS-4 (section 8.1): who sends. Throws as IsClaimsAreaServed does: the area is the API's and it cannot be used now, so nothing is sent.</summary>
		public static ClaimsSender GetSender() {
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return !ApiRouting.FuncIsRoutedOverride(ApiArea.Claims) ? ClaimsSender.Program
					: FuncIsSendingTheApisOverride?.Invoke()??true ? ClaimsSender.Api : ClaimsSender.ProgramAskingApi;
			}
			ClaimsAreaOwner claimsAreaOwner=ClaimsLegacySetting.GetOwner();//read once, so both answers are of the same moment
			if(!IsClaimsAreaServed(claimsAreaOwner)) {
				return ClaimsSender.Program;
			}
			return claimsAreaOwner==ClaimsAreaOwner.Api ? ClaimsSender.Api : ClaimsSender.ProgramAskingApi;
		}

		///<summary>Whether the API sends the claims: it owns the area here, and the setting is off. Throws as IsClaimsAreaServed does.</summary>
		public static bool IsSendingTheApis() {
			return GetSender()==ClaimsSender.Api;
		}

		///<summary>IsSendingTheApis for a window's layout, from local facts and the capabilities read when the session opened (IsClaimsAreaServedKept). Never throws.</summary>
		public static bool IsSendingTheApisKept() {
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return ApiRouting.FuncIsRoutedOverride(ApiArea.Claims) && (FuncIsSendingTheApisOverride?.Invoke()??true);
			}
			return ClaimsLegacySetting.TryGetOwner()==ClaimsAreaOwner.Api && IsClaimsAreaServedKept();
		}

		///<summary>Whether the program sends claims that the API keeps, by the practice's settings alone: true also while the API cannot be asked. Never sends anything. Throws
		///ApiAreaUnavailableException when the settings could not be read.</summary>
		public static bool IsProgramSendingForApi() {
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return ApiRouting.FuncIsRoutedOverride(ApiArea.Claims) && !(FuncIsSendingTheApisOverride?.Invoke()??true);
			}
			return ClaimsLegacySetting.GetOwner()==ClaimsAreaOwner.ApiProgramSends;
		}

		///<summary>Whether some claims go out by the program while the API keeps them, so that a send of which nobody knows the end has to be shown and settled here: IsProgramSendingForApi, and a practice in Canada whatever
		///the setting says, for only the program reaches its networks. Without asking the API. Throws as IsProgramSendingForApi does.</summary>
		public static bool HasProgramSends() {
			return IsProgramSendingForApi() || ClaimsLegacySetting.IsPracticeInCanadaOfApi();
		}

		///<summary>IsClaimsAreaServed with its inputs, for the tests, once the setting is known to be off: hasAddress, whether this computer has an API
		///address; funcGetCapabilities opens the session when needed and returns what the server serves (null when they could not be read; throws
		///ApiException when the API cannot be reached); funcGetCapabilitiesKept returns the capabilities this sign-in's session read when it opened,
		///without sending anything (null when none).</summary>
		public static bool IsClaimsAreaServed(bool hasAddress,Func<SystemCapabilities?> funcGetCapabilities,Func<SystemCapabilities?> funcGetCapabilitiesKept,
			ApiFailFast apiFailFast,string addressText)
		{
			if(!hasAddress) {
				//No API on this computer: the program's own code. (A computer of a practice whose API owns the claims area has an address: every other
				//routed area needs it.)
				return false;
			}
			if(apiFailFast.IsFailing()) {
				return IsServedWhenNotAnswering(funcGetCapabilitiesKept,addressText,null);
			}
			SystemCapabilities? systemCapabilities;
			try {
				systemCapabilities=funcGetCapabilities();
			}
			catch(ApiConfigurationException) {
				//No user signed in or no certificate: the API cannot be used from here, and it never served the area to this sign-in.
				return false;
			}
			catch(ApiException ex) when(ex.Status==0 && ex.Code!="signed_out") {//No answer came.
				apiFailFast.NoteFailure(ex);
				return IsServedWhenNotAnswering(funcGetCapabilitiesKept,addressText,ex);
			}
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Claims);
		}

		///<summary>IsClaimsAreaServed for a window's layout (Clearinghouses), from local facts and the capabilities this sign-in's session read when it
		///opened, never sending anything (ui-organization.md U8): the area the API's by the setting, an API address, and those capabilities serving the area. Never
		///throws.</summary>
		public static bool IsClaimsAreaServedKept() {
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return ApiRouting.FuncIsRoutedOverride(ApiArea.Claims);
			}
			ClaimsAreaOwner? claimsAreaOwner=ClaimsLegacySetting.TryGetOwner();
			if(claimsAreaOwner==null || claimsAreaOwner==ClaimsAreaOwner.Program || ApiConnection.GetAddress()==null) {
				return false;
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			if(claimsAreaOwner==ClaimsAreaOwner.ApiProgramSends) {
				return systemCapabilities!=null && IsProgramSendsServed(systemCapabilities);
			}
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Claims);
		}

		///<summary>The API does not answer: when it served the area in this sign-in's session, the area is unavailable (never written directly);
		///otherwise it never took the area here, and the program's own code runs.</summary>
		private static bool IsServedWhenNotAnswering(Func<SystemCapabilities?> funcGetCapabilitiesKept,string addressText,Exception? inner) {
			SystemCapabilities? systemCapabilitiesKept=funcGetCapabilitiesKept();
			if(systemCapabilitiesKept!=null && ApiRouting.IsAreaServed(systemCapabilitiesKept,ApiArea.Claims)) {
				throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,addressText,inner);
			}
			return false;
		}
		#endregion The switch

		#region The setting's owner
		///<summary>Whether the capabilities list getClaimsOwner and setClaimsOwner (Setup then changes the setting through the API).</summary>
		public static bool IsOwnerServed(SystemCapabilities systemCapabilities) {
			return ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) && ApiRouting.IsServed(systemCapabilities,OperationIdsOwner);
		}

		///<summary>getClaimsOwner: who owns the area, what is in flight, and the ETag setClaimsOwner needs.</summary>
		public static ApiResponse<ClaimsOwner> GetOwner() {
			return Send<ClaimsOwner>(new ApiCall(ApiOperations.GetClaimsOwner));
		}

		///<summary>setClaimsOwner: sets the setting Legacy Open Dental claims (the API writes the forksetting row and the security log). Throws
		///ApiException 409 claims_in_flight while anything of the area is under way in the API, and ApiPreconditionFailedException when the owner
		///changed since eTag was read.</summary>
		public static ClaimsOwner SetOwner(bool isLegacyProgram,string eTag) {
			return Send<ClaimsOwner>(new ApiCall(ApiOperations.SetClaimsOwner) {
				Body=new SetClaimsOwnerRequest { LegacyProgram=isLegacyProgram },IfMatch=eTag }).Value!;
		}

		///<summary>What is under way in the API, in a sentence for staff ("" when nothing is).</summary>
		public static string GetInFlightText(ClaimsOwnerInFlight? claimsOwnerInFlight) {
			if(claimsOwnerInFlight==null) {
				return "";
			}
			List<string> listParts=new List<string>();
			if(claimsOwnerInFlight.ClaimsQueued>0) {
				listParts.Add(claimsOwnerInFlight.ClaimsQueued+(claimsOwnerInFlight.ClaimsQueued==1 ? " claim" : " claims")+" queued or held for sending");
			}
			int countSends=claimsOwnerInFlight.LegacySendsOpen??0;
			if(countSends>0) {//LEGACY-SEND (section 9): a claim may be on its way, or nobody knows whether it went
				listParts.Add(countSends+(countSends==1 ? " batch" : " batches")+" being sent by Open PMS, or not known to have gone out");
			}
			if(claimsOwnerInFlight.DeliveriesOpen>0) {
				listParts.Add(claimsOwnerInFlight.DeliveriesOpen+(claimsOwnerInFlight.DeliveriesOpen==1 ? " delivery" : " deliveries")+" not finished");
			}
			if(claimsOwnerInFlight.ImportsRunning) {
				listParts.Add("an ERA posting or report import running");
			}
			if(listParts.Count==0) {
				return "";
			}
			return "Under way in the OpenPMS API: "+string.Join(", ",listParts)+".";
		}
		#endregion The setting's owner
	}
}
