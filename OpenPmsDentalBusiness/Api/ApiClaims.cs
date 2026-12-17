// CLAIMS-MOVE (docs/specs/claims-move-program.md; the owner, 2026-12-16: the claims area moves to the API whole, with the program's own claims
// code kept behind the setting Legacy Open Dental claims): whether the claims area goes to the OpenPMS API on this computer (IsClaimsAreaServed),
// the setting's owner calls (getClaimsOwner, setClaimsOwner), and the claims area's operations, one method per writer of the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>The claims area through the signed-in user's session (ApiConnection). The business methods call these once IsClaimsAreaServed is
	///true; with it false the program's own code runs unchanged (the legacy path, kept as the reference of the move's review). Throws ApiException.
	///</summary>
	public static partial class ApiClaims {
		public const string ResourcePath="/claims";
		///<summary>The feature that says the API is the claims area's one writer (specification 6631242, decision 2026-12-16).</summary>
		public const string FeatureClaimsArea="ClaimsArea";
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
		#endregion Session

		#region The switch
		///<summary>Whether the claims area's writers call the API on this computer (docs/specs/claims-move-program.md, section 3): the setting Legacy
		///Open Dental claims is off and the API serves the area (the feature ClaimsArea and every operation of OperationIds). False runs the program's
		///own code, unchanged. Until the API lists ClaimsArea it is false, so nothing changes. Throws ApiAreaUnavailableException only when the API
		///served the area in this sign-in's session and does not answer now: the area is then never written directly.
		///Tests decide it through ApiRouting.FuncIsRoutedOverride (ApiArea.Claims).</summary>
		public static bool IsClaimsAreaServed() {
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return ApiRouting.FuncIsRoutedOverride(ApiArea.Claims);
			}
			if(ClaimsLegacySetting.IsLegacyOn()) {
				return false;//The program owns the area: the API is not asked.
			}
			return IsClaimsAreaServed(ApiConnection.GetAddress()!=null,ApiConnection.GetCapabilitiesOpening,ApiConnection.GetCapabilities,
				ApiConnection.FailFast,ApiConnection.GetAddressText());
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
				apiFailFast.NoteFailure();
				return IsServedWhenNotAnswering(funcGetCapabilitiesKept,addressText,ex);
			}
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& ApiRouting.IsAreaServed(systemCapabilities,ApiArea.Claims);
		}

		///<summary>IsClaimsAreaServed for a window's layout (Clearinghouses), from local facts and the capabilities this sign-in's session read when it
		///opened, never sending anything (ui-organization.md U8): the setting off, an API address, and those capabilities serving the area. Never
		///throws.</summary>
		public static bool IsClaimsAreaServedKept() {
			if(ApiRouting.FuncIsRoutedOverride!=null) {
				return ApiRouting.FuncIsRoutedOverride(ApiArea.Claims);
			}
			if(ClaimsLegacySetting.IsLegacyOn() || ApiConnection.GetAddress()==null) {
				return false;
			}
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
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
