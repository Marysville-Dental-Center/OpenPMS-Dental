// CH-AUTO-5 (docs/specs/clearinghouse-automation-program.md, part G): Claims to Send's Reason, and Retry's "Why it failed", say in the program's
// words what kind of failure an electronic part had (its FailureClass, decided by the OpenPMS API from what it saw) and what it waits for before it
// goes again by itself (its WaitingFor), before the API's own reason. Only the values this build knows are shown; an unknown one is left out.
// Kept out of the window so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	public static partial class OpenPmsApiClaimsToSend {
		public const string FailureClassSiteDown="SiteDown";
		public const string FailureClassWorkflowFault="WorkflowFault";
		public const string FailureClassWorkerFault="WorkerFault";
		public const string FailureClassUndecided="Undecided";
		public const string FailureClassNeedsPerson="NeedsPerson";
		public const string FailureClassPayerRefused="PayerRefused";
		public const string FailureClassMayBeWithPayer="MayBeWithPayer";
		public const string WaitingForSite="Site";
		public const string WaitingForWorkflowFix="WorkflowFix";
		public const string WaitingForWorkerRestart="WorkerRestart";
		public const string WaitingForRecentClaimsCheck="RecentClaimsCheck";
		public const string WaitingForAttachments="Attachments";
		public const string MessageClassSiteDown="The payer's site was down.";
		public const string MessageClassWorkflowFault="The OpenPMS API could not work the site.";
		public const string MessageClassWorkerFault="The OpenPMS API's sender failed.";
		public const string MessageClassUndecided="The OpenPMS API is checking the site.";
		public const string MessageClassNeedsPerson="The site needs a person (a sign-in, a code or its terms).";
		public const string MessageClassPayerRefused="The payer refused it: correct it and send it again.";
		public const string MessageClassMayBeWithPayer="It may be with the payer.";
		public const string MessageWaitingSite="Goes again by itself when the site is back.";
		public const string MessageWaitingWorkflowFix="Goes again by itself once that is fixed.";
		public const string MessageWaitingWorkerRestart="Goes again by itself after a restart.";
		public const string MessageWaitingRecentClaimsCheck="Being looked for in the site's recent claims.";
		public const string MessageWaitingAttachments="Goes by itself once its attachments are completed.";

		///<summary>The program's words for a failure class; "" for null or a class this build does not know.</summary>
		public static string GetFailureClassMessage(string? failureClass) {
			return failureClass switch {
				FailureClassSiteDown => MessageClassSiteDown,
				FailureClassWorkflowFault => MessageClassWorkflowFault,
				FailureClassWorkerFault => MessageClassWorkerFault,
				FailureClassUndecided => MessageClassUndecided,
				FailureClassNeedsPerson => MessageClassNeedsPerson,
				FailureClassPayerRefused => MessageClassPayerRefused,
				FailureClassMayBeWithPayer => MessageClassMayBeWithPayer,
				_ => "",
			};
		}

		///<summary>The program's words for what a part waits for before it goes by itself; "" for null, Person (a held claim says so itself) or a
		///value this build does not know.</summary>
		public static string GetWaitingForMessage(string? waitingFor) {
			return waitingFor switch {
				WaitingForSite => MessageWaitingSite,
				WaitingForWorkflowFix => MessageWaitingWorkflowFix,
				WaitingForWorkerRestart => MessageWaitingWorkerRestart,
				WaitingForRecentClaimsCheck => MessageWaitingRecentClaimsCheck,
				WaitingForAttachments => MessageWaitingAttachments,
				_ => "",
			};
		}

		///<summary>The part a row's Reason speaks of: the first failed part, else the first held part waiting for its attachments; null for none.
		///</summary>
		public static ClearinghouseDeliveryPart? GetReasonPart(ClearinghouseDelivery clearinghouseDelivery) {
			return clearinghouseDelivery.Parts.FirstOrDefault(x => x.State==ClearinghouseApiClient.StateFailed)
				?? clearinghouseDelivery.Parts.FirstOrDefault(x => x.State==ClearinghouseApiClient.StateHeld && x.WaitingFor==WaitingForAttachments);
		}

		///<summary>The Reason shown: the class's words, then what the part waits for, each translated (funcTranslate), then the API's reason as it
		///wrote it (not translated). "" when there is none of them.</summary>
		public static string GetReasonText(string? failureClass,string? waitingFor,string reason,Func<string,string> funcTranslate) {
			List<string> listSentences=new List<string>();
			string classMessage=GetFailureClassMessage(failureClass);
			if(classMessage!="") {
				listSentences.Add(funcTranslate(classMessage));
			}
			string waitingMessage=GetWaitingForMessage(waitingFor);
			if(waitingMessage!="") {
				listSentences.Add(funcTranslate(waitingMessage));
			}
			if(reason!="") {
				listSentences.Add(reason);
			}
			return string.Join(" ",listSentences);
		}
	}
}
