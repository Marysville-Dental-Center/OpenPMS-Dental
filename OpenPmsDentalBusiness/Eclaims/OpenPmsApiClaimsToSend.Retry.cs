// CH-RETRY (docs/specs/clearinghouse-followups.md, section 10): Retry, Retry by Mail and Retry by Fax in Claims to Send's Failed. The delivery is
// read first (getClearinghouseDelivery), so the question shows every part and the current reason; when the payer may already hold the claim
// (MayBeWithPayer true, or not given on a failed part) the question warns first and its default answer is No. The retry
// (retryClearinghouseDelivery) has the key opms-dlv{DeliveryNum}-retry-{Channel}-{Attempts}, the failed part's attempts, so a dropped connection
// replays the first answer and a later failure can be retried again; 409 and 422 are shown in the API's words. Kept out of the window so it is
// testable without one. The API sends numbers only; the log gets claim and delivery numbers only. A retry the API took marks the claim Sent, as
// the send path does (MarkRetriedClaimSent; not by mail, whose print records it).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>A retry of a failed delivery as read from the API, before staff answer its question.</summary>
	public sealed class ClaimRetry {
		public long DeliveryNum;
		///<summary>The channel staff chose: null for Retry (the failed part's own), ChannelMail or ChannelFax.</summary>
		public string? Channel;
		///<summary>The channel the request names: null (the body {}) when it is the failed part's own.</summary>
		public string? ChannelSent;
		///<summary>The first failed part's channel.</summary>
		public string ChannelFailed="";
		///<summary>The first failed part's attempts (0 when the API gave none).</summary>
		public int Attempts;
		///<summary>The first failed part's reason as the API wrote it, cleaned and bounded; "" when it gave none.</summary>
		public string Reason="";
		///<summary>CH-AUTO-5: the first failed part's FailureClass and WaitingFor as the API wrote them; null when it gave none.</summary>
		public string? FailureClass;
		public string? WaitingFor;
		///<summary>True when the payer may already hold the claim: the delivery's or a failed part's MayBeWithPayer is true, or a failed part does
		///not say. The question then warns first, its default answer No.</summary>
		public bool IsWarning;
		///<summary>Every part of the delivery, by number, as read: the question shows each one.</summary>
		public List<ClearinghouseDeliveryPart> ListParts=new List<ClearinghouseDeliveryPart>();
		///<summary>The retry's Idempotency-Key.</summary>
		public string Key="";
	}

	public static partial class OpenPmsApiClaimsToSend {
		public const string MessageRetryWarning="The payer may already have this claim. Sending it again could reach the payer twice. Ask the payer first.";
		public const string MessageRetryNotWithPayer="The OpenPMS API says the payer does not have this claim: it never went, or the payer refused it.";
		public const string MessageRetryWhy="Why it failed:";
		public const string MessageRetryNoReason="The OpenPMS API gave no reason.";
		public const string MessageRetryParts="The parts of this claim's delivery:";
		public const string MessageRetryPart="Part";
		public const string MessageRetryAttempts="attempts:";
		public const string MessageRetrySame="Retry sends the failed part again the way it went.";
		public const string MessageRetryMail="Retry by Mail prints it with the day's mailings instead.";
		public const string MessageRetryFax="Retry by Fax faxes it to the payer instead.";
		public const string MessageRetryAsk="Retry it?";
		public const string MessageRetryAskAnyway="Retry it anyway?";
		public const string MessageRetryNothingFailed="This claim has no failed part any more: it was sent again or delivered meanwhile.";
		public const string MessageRetrySentAgain="This claim was sent again since, so its failed delivery is not retried.";
		public const string MessageRetryNotFailed="Only a failed claim is retried.";
		public const string MessageRetried="The claim will be sent again.";

		///<summary>The key of a retry: the delivery, the channel it goes on (the failed part's own for Retry) and the failed part's attempts.</summary>
		public static string MakeRetryKey(long deliveryNum,string channel,int attempts) {
			return "opms-dlv"+deliveryNum.ToString(CultureInfo.InvariantCulture)+"-retry-"+channel+"-"+attempts.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>What a click on Retry, Retry by Mail or Retry by Fax tells staff instead of reading the delivery; "" when the row may be retried.
		///</summary>
		public static string GetRetryRefusal(HeldClaimRow heldClaimRow) {
			if(heldClaimRow.State==OpenPmsApiClaimDelivery.StateSentAgain) {
				return MessageRetrySentAgain;
			}
			return heldClaimRow.State==ClearinghouseApiClient.StateFailed ? "" : MessageRetryNotFailed;
		}

		///<summary>Retry by Fax is shown for a failed claim whose payer's fax channel is Ok and carries claims (Claims837), HELD-FAX's test.</summary>
		public static bool IsRetryFaxShown(HeldClaimRow? heldClaimRow) {
			return heldClaimRow!=null && GetRetryRefusal(heldClaimRow)=="" && heldClaimRow.IsFaxOk;
		}

		///<summary>True when the payer may already hold the claim: the delivery says so, or a failed part says so or does not say (treated as true),
		///or the claim was looked for on the payer's site and not found.</summary>
		public static bool IsMayBeWithPayer(ClearinghouseDelivery clearinghouseDelivery) {
			if(clearinghouseDelivery.MayBeWithPayer==true) {
				return true;
			}
			return clearinghouseDelivery.Parts.Any(x => IsPartMayBeWithPayer(x));
		}

		///<summary>The retry of the delivery as read, on channel (null: the failed part's own); null when no part failed any more.</summary>
		public static ClaimRetry? GetRetry(ClearinghouseDelivery clearinghouseDelivery,string? channel) {
			ClearinghouseDeliveryPart? partFailed=clearinghouseDelivery.Parts.FirstOrDefault(x => x.State==ClearinghouseApiClient.StateFailed);
			if(partFailed==null) {
				return null;
			}
			ClaimRetry claimRetry=new ClaimRetry();
			claimRetry.DeliveryNum=clearinghouseDelivery.DeliveryNum;
			claimRetry.Channel=channel;
			claimRetry.ChannelFailed=partFailed.Channel;
			//A channel that is the failed part's own is the same retry as Retry: the same body {} and the same key.
			claimRetry.ChannelSent=channel==null || channel==partFailed.Channel ? null : channel;
			claimRetry.Attempts=Math.Max(0,partFailed.Attempts??0);
			claimRetry.Reason=OpenPmsApiClaimDelivery.CleanText(partFailed.FailReason,OpenPmsApiClaimDelivery.MaxReasonLength);
			claimRetry.FailureClass=partFailed.FailureClass;
			claimRetry.WaitingFor=partFailed.WaitingFor;
			claimRetry.IsWarning=IsMayBeWithPayer(clearinghouseDelivery);
			claimRetry.ListParts=clearinghouseDelivery.Parts.OrderBy(x => x.PartNum).ToList();
			claimRetry.Key=MakeRetryKey(claimRetry.DeliveryNum,claimRetry.ChannelSent??partFailed.Channel,claimRetry.Attempts);
			return claimRetry;
		}

		///<summary>A part's line: "Part 1 (Claim): Electronic, Failed, attempts: 2"; the window's words translated (funcTranslate), the API's (contents,
		///channel, state) cleaned and bounded, not translated.</summary>
		public static string MakePartLine(ClearinghouseDeliveryPart clearinghouseDeliveryPart,Func<string,string> funcTranslate) {
			string contents=OpenPmsApiClaimDelivery.CleanText(string.Join(", ",clearinghouseDeliveryPart.Contents),100);
			string line=funcTranslate(MessageRetryPart)+" "+clearinghouseDeliveryPart.PartNum.ToString(CultureInfo.InvariantCulture)
				+(contents=="" ? "" : " ("+contents+")")+": "+OpenPmsApiClaimDelivery.CleanText(clearinghouseDeliveryPart.Channel,30)+", "
				+OpenPmsApiClaimDelivery.CleanText(clearinghouseDeliveryPart.State,30);
			if(clearinghouseDeliveryPart.Attempts>0) {
				line+=", "+funcTranslate(MessageRetryAttempts)+" "+clearinghouseDeliveryPart.Attempts.Value.ToString(CultureInfo.InvariantCulture);
			}
			return line;
		}

		///<summary>The question asked before the retry. funcTranslate: the window's translation of the constant parts (Lan.g); the API's words (the
		///reason, the parts' channels and states) are not. With the warning first when the payer may already hold the claim.</summary>
		public static string GetRetryQuestion(ClaimRetry claimRetry,Func<string,string> funcTranslate) {
			List<string> listParagraphs=new List<string>();
			if(claimRetry.IsWarning) {
				listParagraphs.Add(funcTranslate(MessageRetryWarning));
			}
			//The warning above says already that the payer may have it; here what the looks on its site found, when it was looked at.
			bool isLooked=claimRetry.ListParts.Any(x => IsLookedFor(x) || (IsPartMayBeWithPayer(x) && x.RecentClaimsCheck?.State==RecentClaimsNotFound));
			string why=GetReasonText(claimRetry.FailureClass,claimRetry.WaitingFor,claimRetry.Reason,funcTranslate,isLooked ? GetMayBeWithPayerMessage(claimRetry.ListParts,funcTranslate) : "");
			listParagraphs.Add(funcTranslate(MessageRetryWhy)+" "+(why=="" ? funcTranslate(MessageRetryNoReason) : why));
			listParagraphs.Add(funcTranslate(MessageRetryParts)+"\r\n"+string.Join("\r\n",claimRetry.ListParts.Select(x => MakePartLine(x,funcTranslate))));
			if(!claimRetry.IsWarning) {
				listParagraphs.Add(funcTranslate(MessageRetryNotWithPayer));
			}
			string how=claimRetry.Channel==ClearinghouseApiClient.ChannelMail ? MessageRetryMail
				: claimRetry.Channel==ClearinghouseApiClient.ChannelFax ? MessageRetryFax : MessageRetrySame;
			listParagraphs.Add(funcTranslate(how)+" "+funcTranslate(claimRetry.IsWarning ? MessageRetryAskAnyway : MessageRetryAsk));
			return string.Join("\r\n\r\n",listParagraphs);
		}

		///<summary>Reads the delivery for its retry on channel (off the UI thread). True with the retry; false with what to tell staff: nothing failed
		///any more, or the API's words (not offered, not found, not answering).</summary>
		public static bool ReadRetry(ClearinghouseApiClient clearinghouseApiClient,long deliveryNum,string? channel,out ClaimRetry? claimRetry,
			out string message)
		{
			claimRetry=null;
			message="";
			try {
				claimRetry=GetRetry(clearinghouseApiClient.GetDelivery(deliveryNum),channel);
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-RETRY: delivery "+deliveryNum.ToString(CultureInfo.InvariantCulture)+" not read: "+ex.GetType().Name);
				message=ex.Message;
				return false;
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
				return false;
			}
			if(claimRetry==null) {
				message=MessageRetryNothingFailed;
				return false;
			}
			return true;
		}

		///<summary>Retries the delivery as read (off the UI thread). True when the API took it; otherwise false with the API's words (409: nothing
		///failed any more; 422: the channel not offered; the rest).</summary>
		public static bool Retry(ClearinghouseApiClient clearinghouseApiClient,ClaimRetry claimRetry,out string message) {
			message="";
			string deliveryNum=claimRetry.DeliveryNum.ToString(CultureInfo.InvariantCulture);
			try {
				clearinghouseApiClient.RetryDelivery(claimRetry.DeliveryNum,claimRetry.ChannelSent,claimRetry.Key);
				ApiLog.Write("CH-RETRY: delivery "+deliveryNum+" retried ("+(claimRetry.ChannelSent??claimRetry.ChannelFailed)+").");
				return true;
			}
			catch(ApiException ex) {
				message=GetRefusalText(ex);//409 and 422 in the API's words
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=Lans.g("FormClaimsHeld",ex.Message);
			}
			ApiLog.Write("CH-RETRY: delivery "+deliveryNum+" not retried.");
			return false;
		}

		///<summary>CH-RETRY: Claims to Send's retry (off the UI thread): Retry, then, when the API took it, MarkRetriedClaimSent for the delivery's
		///claim under userNum. False with the API's words when it did not take it; the claim is then left as it is.</summary>
		public static bool RetryAndMarkSent(ClearinghouseApiClient clearinghouseApiClient,ClaimRetry claimRetry,long claimNum,long userNum,
			out string message)
		{
			if(ApiClaims.IsClaimsAreaServed()) {
				//CLAIMS-MOVE-5: retryClaim sends the failed parts again and marks the claim sent, with its security log.
				//CLAIMS-MOVE-12 (F26): under the retry's own key, as the program's Retry sends it.
				//CLAIMS-MOVE-13 (S15): the delivery the window showed.
				return ClaimsSendRouted.Retry(claimNum,claimRetry.ChannelSent,out message,claimRetry.Key,claimRetry.DeliveryNum);
			}
			if(!Retry(clearinghouseApiClient,claimRetry,out message)) {
				return false;
			}
			MarkRetriedClaimSent(claimNum,claimRetry,userNum);
			return true;
		}

		///<summary>The security log's words for a claim a Retry marked Sent.</summary>
		public const string LogRetried="Claim sent again from Claims to Send (Retry).";
		///<summary>The security log's words for a claim a Retry by Fax marked Sent.</summary>
		public const string LogRetriedByFax="Claim sent again from Claims to Send (Retry by Fax).";

		///<summary>CH-RETRY: once the API took a retry (Retry returned true), the delivery's claim is marked Sent, as the send path marks a sent claim
		///(Etranss.SetClaimSentOrPrinted): unless it is Received or HoldForInProcess, Claims.SetClaimSent sets S, DateSent the server's date and
		///DateSentOrig when it was not set. A claim already Sent is dated again, as a resend from Send Claims is: the retry day is the day it went out.
		///No etrans is made: the retry sends the same batch again, and its ClaimSent etrans stays the one 999s and 277s match. One ClaimSend security
		///log for the claim changed, under userNum, as the send window writes per sent claim. A retry that goes by mail (Retry by Mail, or Retry of a
		///failed mail part) changes nothing here: its mailing's print records it (RecordClaimPrintedInDb). True when the claim was marked.</summary>
		public static bool MarkRetriedClaimSent(long claimNum,ClaimRetry claimRetry,long userNum) {
			string deliveryNum=claimRetry.DeliveryNum.ToString(CultureInfo.InvariantCulture);
			string channelSent=claimRetry.ChannelSent??claimRetry.ChannelFailed;
			if(claimNum<=0 || channelSent==ClearinghouseApiClient.ChannelMail) {
				return false;
			}
			Claim? claim=Claims.GetClaim(claimNum);
			if(claim==null) {
				ApiLog.Write("CH-RETRY: claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" of delivery "+deliveryNum+" not found; not marked Sent.");
				return false;
			}
			string claimStatusReceived=ClaimStatus.Received.GetDescription(useShortVersionIfAvailable:true);
			string claimStatusInProcess=ClaimStatus.HoldForInProcess.GetDescription(useShortVersionIfAvailable:true);
			if(claim.ClaimStatus==claimStatusReceived || claim.ClaimStatus==claimStatusInProcess) {
				return false;
			}
			Claims.SetClaimSent(claimNum);
			SecurityLogs.MakeLogEntry(EnumPermType.ClaimSend,claim.PatNum,claimRetry.Channel==ClearinghouseApiClient.ChannelFax ? LogRetriedByFax : LogRetried,
				claimNum,LogSources.None,claim.SecDateTEdit,userNum);
			ApiLog.Write("CH-RETRY: claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" of delivery "+deliveryNum+" marked Sent.");
			return true;
		}

		///<summary>What Claims to Send says once the API took the retry.</summary>
		public static string GetRetriedMessage(ClaimRetry claimRetry) {
			if(claimRetry.Channel==ClearinghouseApiClient.ChannelMail) {
				return MessageSentByMail;
			}
			if(claimRetry.Channel==ClearinghouseApiClient.ChannelFax) {
				return MessageSentByFax;
			}
			return MessageRetried;
		}
	}
}
