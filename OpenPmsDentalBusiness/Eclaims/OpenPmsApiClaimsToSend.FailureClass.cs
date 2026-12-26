// CH-AUTO-5 (docs/specs/clearinghouse-automation-program.md, part G): Claims to Send's Reason, and Retry's "Why it failed", say in the program's
// words what kind of failure an electronic part had (its FailureClass, decided by the OpenPMS API from what it saw) and what it waits for before it
// goes again by itself (its WaitingFor), before the API's own reason. Only the values this build knows are shown; an unknown one is left out.
// Kept out of the window so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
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
		///<summary>The words about a claim that may be with the payer (GetMayBeWithPayerMessage). Not in the payer's list proves nothing (OpenPMS-Dental-API 51261e6): a site can
		///take a day or more to list a claim it took, so no text says that the payer does not have it because it was not found, and none sends staff to look there (owner, 2026-12-24).</summary>
		public const string MessageMayBeWithPayer="This claim may already be with the payer.";
		public const string MessageDontSendAgain="Don't send it again.";
		public const string MessageLookedFor="It is being looked for on the payer's site.";
		public const string MessageNextLook="The next look is";
		public const string MessageNotFound="Not found on the payer's site";
		public const string MessageNotFoundIn="in";
		public const string MessageNotFoundDays="days";
		public const string MessageAskThePayer="Ask the payer before you send it again.";
		///<summary>The same in one line, for Edit Claim's Delivery row (GetMayBeWithPayerLine).</summary>
		public const string LineDontSendAgain="May be with the payer: don't send it again.";
		public const string LineNextLook="Next look on its site:";
		public const string LineAskThePayer="ask the payer before you send it again.";
		public const string LineNotFound="Not found on its site";
		public const string LineMayHave="It may already have this claim.";
		public const string RecentClaimsWaiting="Waiting";
		public const string RecentClaimsFound="Found";
		public const string RecentClaimsNotFound="NotFound";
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
			return waitingFor switch {//RecentClaimsCheck: the part does not go again (GetMayBeWithPayerMessage)
				WaitingForSite => MessageWaitingSite,
				WaitingForWorkflowFix => MessageWaitingWorkflowFix,
				WaitingForWorkerRestart => MessageWaitingWorkerRestart,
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

		///<summary>The payer's site is being looked at for the claim, now and again over some days: a part waits for that. It is not sent again meanwhile, by nobody.</summary>
		public static bool IsLookedFor(ClearinghouseDeliveryPart clearinghouseDeliveryPart) {
			return clearinghouseDeliveryPart.State==ClearinghouseApiClient.StateFailed && (clearinghouseDeliveryPart.WaitingFor==WaitingForRecentClaimsCheck
				|| clearinghouseDeliveryPart.RecentClaimsCheck?.State==RecentClaimsWaiting);
		}

		///<summary>Whether the payer may hold a failed part's claim: the API says so or does not say, or it was looked for on the payer's site and not found. An earlier API gave
		///false for a claim that was not found; it is not taken for that.</summary>
		public static bool IsPartMayBeWithPayer(ClearinghouseDeliveryPart clearinghouseDeliveryPart) {
			return clearinghouseDeliveryPart.State==ClearinghouseApiClient.StateFailed && (clearinghouseDeliveryPart.MayBeWithPayer!=false || IsLookedFor(clearinghouseDeliveryPart)
				|| (clearinghouseDeliveryPart.RecentClaimsCheck!=null && clearinghouseDeliveryPart.RecentClaimsCheck.State!=RecentClaimsFound));
		}

		///<summary>What staff read of a delivery whose claim may be with the payer: while it is looked for, once it was not found, or with nobody looking. "" when no failed part's may.
		///Every sentence translated (funcTranslate).</summary>
		public static string GetMayBeWithPayerMessage(IEnumerable<ClearinghouseDeliveryPart> enumerableParts,Func<string,string> funcTranslate) {
			List<ClearinghouseDeliveryPart> listParts=enumerableParts.Where(x => IsPartMayBeWithPayer(x)).ToList();
			if(listParts.Count==0) {
				return "";
			}
			ClearinghouseDeliveryPart? partLookedFor=listParts.FirstOrDefault(x => IsLookedFor(x));
			if(partLookedFor!=null) {
				DateTimeOffset? dateTimeNext=partLookedFor.RecentClaimsCheck?.DateTimeDue;
				return funcTranslate(MessageMayBeWithPayer)+" "+funcTranslate(MessageDontSendAgain)+" "+funcTranslate(MessageLookedFor)
					+(dateTimeNext==null ? "" : " "+funcTranslate(MessageNextLook)+" "+Api.PracticeClock.FromApi(dateTimeNext).ToString("g",CultureInfo.CurrentCulture)+".");
			}
			ClearinghouseDeliveryPart? partNotFound=listParts.FirstOrDefault(x => x.RecentClaimsCheck?.State==RecentClaimsNotFound);
			if(partNotFound==null) {
				return funcTranslate(MessageMayBeWithPayer)+" "+funcTranslate(MessageAskThePayer);
			}
			return funcTranslate(MessageMayBeWithPayer)+" "+funcTranslate(MessageNotFound)+GetInDays(partNotFound,funcTranslate)+". "+funcTranslate(MessageAskThePayer);
		}

		///<summary>GetMayBeWithPayerMessage for a row with room for one line: what to do first, whole; "Failed: " stands before all but the first.</summary>
		public static string GetMayBeWithPayerLine(IEnumerable<ClearinghouseDeliveryPart> enumerableParts,Func<string,string> funcTranslate) {
			List<ClearinghouseDeliveryPart> listParts=enumerableParts.Where(x => IsPartMayBeWithPayer(x)).ToList();
			ClearinghouseDeliveryPart? partLookedFor=listParts.FirstOrDefault(x => IsLookedFor(x));
			if(partLookedFor!=null) {
				DateTimeOffset? dateTimeNext=partLookedFor.RecentClaimsCheck?.DateTimeDue;
				return funcTranslate(LineDontSendAgain)+(dateTimeNext==null ? "" : " "+funcTranslate(LineNextLook)+" "+Api.PracticeClock.FromApi(dateTimeNext).ToString("g",CultureInfo.CurrentCulture)+".");
			}
			ClearinghouseDeliveryPart? partNotFound=listParts.FirstOrDefault(x => x.RecentClaimsCheck?.State==RecentClaimsNotFound);
			return funcTranslate(LineAskThePayer)+" "+(partNotFound==null ? funcTranslate(LineMayHave) : funcTranslate(LineNotFound)+GetInDays(partNotFound,funcTranslate)+".");
		}

		///<summary>" in 3 days", or "" when the answer does not say.</summary>
		private static string GetInDays(ClearinghouseDeliveryPart clearinghouseDeliveryPart,Func<string,string> funcTranslate) {
			int countDays=GetDaysLooked(clearinghouseDeliveryPart);
			return countDays<2 ? "" : " "+funcTranslate(MessageNotFoundIn)+" "+countDays.ToString(CultureInfo.CurrentCulture)+" "+funcTranslate(MessageNotFoundDays);
		}

		///<summary>The days from the send to the last look, 0 when the answer does not give both.</summary>
		private static int GetDaysLooked(ClearinghouseDeliveryPart clearinghouseDeliveryPart) {
			DateTimeOffset? dateTimeLast=clearinghouseDeliveryPart.RecentClaimsCheck?.DateTimeChecked??clearinghouseDeliveryPart.RecentClaimsCheck?.DateTimeDue;
			if(dateTimeLast==null || clearinghouseDeliveryPart.DateTimeSent==null) {
				return 0;
			}
			return Math.Max(0,(int)Math.Round((dateTimeLast.Value-clearinghouseDeliveryPart.DateTimeSent.Value).TotalDays));
		}

		///<summary>The Reason shown: what staff must know of a claim that may be with the payer (messageMayBeWithPayer, already translated), else the class's words, then what the part
		///waits for, each translated (funcTranslate), then the API's reason as it wrote it (not translated). "" when there is none of them.</summary>
		public static string GetReasonText(string? failureClass,string? waitingFor,string reason,Func<string,string> funcTranslate,string messageMayBeWithPayer="") {
			List<string> listSentences=new List<string>();
			if(messageMayBeWithPayer!="") {
				listSentences.Add(messageMayBeWithPayer);
			}
			string classMessage=failureClass==FailureClassMayBeWithPayer && messageMayBeWithPayer!="" ? "" : GetFailureClassMessage(failureClass);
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
