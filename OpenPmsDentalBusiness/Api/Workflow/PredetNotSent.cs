// PREDET-4 (docs/specs/predetermination-decision.md, section 3): a predetermination the program could not make or send. The program reports the
// fact to the OpenPMS API (reportWorkflowPredeterminationNotSent, PredetClient.ReportNotSent), which raises its PredeterminationNotSent workflow alert
// and clears it by itself; the program raises no alert of its own any more (the owner, 2026-12-09: "API workflow alert"). A reason is one of the
// specification's closed list (WorkflowPredeterminationNotSentReason); a report carries numbers and that reason only, never the program's message
// text, which can hold names (Send Claims' missing information). Pure.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>The specification's reasons a predetermination was not made or not sent (WorkflowPredeterminationNotSentReason), and the one check the
	///program does not report.</summary>
	public static class PredetReasons {
		public const string NO_INSURANCE="NoInsurance";
		public const string NO_CLEARINGHOUSE="NoClearinghouse";
		public const string CLEARINGHOUSE_NOT_837="ClearinghouseNot837";
		public const string DO_NOT_BILL_TO_INSURANCE="DoNotBillToInsurance";
		public const string MIXED_CLINICS="MixedClinics";
		public const string MIXED_PLACES_OF_SERVICE="MixedPlacesOfService";
		public const string ZERO_FEE="ZeroFee";
		public const string CLAIM_TYPE_MISMATCH="ClaimTypeMismatch";
		public const string NO_ELECTRONIC_CLAIMS="NoElectronicClaims";
		public const string ICD9_CODES="Icd9Codes";
		public const string MISSING_INFORMATION="MissingInformation";
		public const string PREAUTHORIZATION_MISSING="PreauthorizationMissing";
		public const string SEND_FAILED="SendFailed";
		///<summary>It was handed over and nobody knows whether it arrived (specification 764aa6e): the alert says to ask before it is sent again. A server that does not know the
		///reason answers 400 (PredetClient.ReportNotSent).</summary>
		public const string MAY_HAVE_BEEN_SENT="MayHaveBeenSent";
		public const string OTHER="Other";
		///<summary>The procedures are no longer treatment planned: nothing to ask the payer, so nothing is reported (the API clears its alert by
		///itself). Not a reason of the specification.</summary>
		public const string NOT_TREATMENT_PLANNED="NotTreatmentPlanned";

		///<summary>The specification's list, in its order.</summary>
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { NO_INSURANCE,NO_CLEARINGHOUSE,CLEARINGHOUSE_NOT_837,DO_NOT_BILL_TO_INSURANCE,
			MIXED_CLINICS,MIXED_PLACES_OF_SERVICE,ZERO_FEE,CLAIM_TYPE_MISMATCH,NO_ELECTRONIC_CLAIMS,ICD9_CODES,MISSING_INFORMATION,PREAUTHORIZATION_MISSING,
			SEND_FAILED,MAY_HAVE_BEEN_SENT,OTHER });

		///<summary>True for a reason the API takes (one of All).</summary>
		public static bool IsReportable(string? reason) {
			return reason!=null && All.Contains(reason,StringComparer.Ordinal);
		}
	}

	///<summary>The outcome of one check that stops the program making or sending a predetermination: the specification's reason and the program's
	///own words (for the PreAuthorization button's message and Send Claims; never reported or logged by the automatic path). None when nothing stops it.</summary>
	public sealed class PredetCheck {
		public static PredetCheck None { get; }=new PredetCheck("","");

		public PredetCheck(string reason,string text,long clearinghouseNum=0) {
			Reason=reason;
			Text=text;
			ClearinghouseNum=clearinghouseNum;
		}

		///<summary>A PredetReasons value, or "" when nothing stops it.</summary>
		public string Reason { get; }
		public string Text { get; }
		///<summary>The clearinghouse the check was about, when there was one (0 otherwise): the only detail a report carries.</summary>
		public long ClearinghouseNum { get; }

		public bool IsProblem {
			get {
				return Reason!="";
			}
		}
	}

	///<summary>One predetermination the program could not make or send, as reported to the API: numbers and the reason only.</summary>
	public sealed class PredetNotSent {
		public const int DETAIL_MAX_LENGTH=200;
		public long PatNum { get; set; }
		///<summary>The primary plan's PlanNum; 0 when the patient has none (NoInsurance).</summary>
		public long PlanNum { get; set; }
		///<summary>The procedures decided yes that the preauthorization was for.</summary>
		public List<long> ProcNums { get; set; }=new List<long>();
		public string Reason { get; set; }=PredetReasons.OTHER;
		///<summary>The preauthorization made and not sent, or 0.</summary>
		public long ClaimNum { get; set; }
		///<summary>The clearinghouse the check was about, or 0: sent as the report's Detail, the only detail it carries.</summary>
		public long ClearinghouseNum { get; set; }

		///<summary>The request body (WorkflowPredeterminationNotSent): PlanNum only with a plan and never with NoInsurance, the procedures once each in
		///order, Detail only the clearinghouse's number.</summary>
		public WorkflowPredeterminationNotSent ToBody() {
			WorkflowPredeterminationNotSent workflowPredeterminationNotSent=new WorkflowPredeterminationNotSent {
				PatNum=PatNum,
				ProcNums=ProcNums.Where(x => x>0).Distinct().OrderBy(x => x).ToList(),
				Reason=PredetReasons.IsReportable(Reason) ? Reason : PredetReasons.OTHER,
			};
			if(PlanNum>0 && workflowPredeterminationNotSent.Reason!=PredetReasons.NO_INSURANCE) {
				workflowPredeterminationNotSent.PlanNum=PlanNum;
			}
			if(ClaimNum>0) {
				workflowPredeterminationNotSent.ClaimNum=ClaimNum;
			}
			if(ClearinghouseNum>0) {
				workflowPredeterminationNotSent.Detail="clearinghouse "+ClearinghouseNum.ToString(CultureInfo.InvariantCulture);
			}
			return workflowPredeterminationNotSent;
		}

		///<summary>For the log: the numbers and the reason.</summary>
		public string GetLogText() {
			string text="patient "+PatNum.ToString(CultureInfo.InvariantCulture)+", plan "+PlanNum.ToString(CultureInfo.InvariantCulture)+", procedure(s) "
				+string.Join(",",ProcNums.Distinct().OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)));
			if(ClaimNum>0) {
				text+=", preauthorization "+ClaimNum.ToString(CultureInfo.InvariantCulture);
			}
			return text+": "+Reason;
		}
	}

	///<summary>What became of one report.</summary>
	public enum PredetReportOutcome {
		///<summary>The API raised its alert, or counted the open one again.</summary>
		Reported,
		///<summary>The API does not serve the operation yet (its capabilities say so): logged; reported again on the next attempt.</summary>
		NotServed,
		///<summary>The API did not answer: logged; reported again on the next attempt.</summary>
		NotAnswering,
		///<summary>The API refused it (403, 404, 409 or 422: the permission, a procedure gone, no longer decided yes or already sent, not the
		///patient's): logged; reported again only if the check stops it again.</summary>
		Refused,
		///<summary>Any other failure: logged; reported again on the next attempt.</summary>
		Failed,
		///<summary>The API answered 409 declined_option: only treatment options the patient declined hold a procedure of the report (design section
		///8), so there is nothing to report. Expected: logged, never shown, and counts as done.</summary>
		DeclinedOption,
		///<summary>The API answered 409 predetermination_sent: another has sent it meanwhile (PREDET-SERVER). Logged, never shown, and counts as done.</summary>
		SentMeanwhile,
	}
}
