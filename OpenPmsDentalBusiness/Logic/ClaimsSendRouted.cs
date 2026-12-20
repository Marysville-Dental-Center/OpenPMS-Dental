// CLAIMS-MOVE-5 (docs/specs/claims-move-program.md, sections 4.4 and 6): the sending writers with the claims area served by the OpenPMS API.
// Each is routed where the program's own code writes (Eclaims.SendBatch, Etranss.SetClaimSentOrPrinted for a print, Etranss.Undo, Claims to
// Send's retry), so every window that sends, prints or undoes goes through it; the callers' lists are left as the program's code leaves them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static class ClaimsSendRouted {
		///<summary>Tests only: reads a claim's newest transaction instead of the database.</summary>
		public static Func<long,Etrans?>? FuncReadNewestEtransOverride { get; set; }

		private static Etrans? ReadNewestEtrans(long claimNum) {
			if(FuncReadNewestEtransOverride!=null) {
				return FuncReadNewestEtransOverride(claimNum);
			}
			return Etranss.GetAllForOneClaim(claimNum).OrderByDescending(x => x.DateTimeTrans).ThenByDescending(x => x.EtransNum).FirstOrDefault();
		}

		///<summary>Etranss.SetClaimSentOrPrinted for a printed claim: markClaimsPrinted records it (the transaction and the status as the program sets
		///them), receives it as no payment when needed and, unless askNextInsurance is false (a claim printed from that question), asks the next
		///insurance question as the program's callers ask it after their print (G15); the transaction is read back as the program's code returns it
		///(null when none is found, or a question was cancelled and nothing was marked).</summary>
		public static Etrans? MarkPrinted(long claimNum,bool askNextInsurance=true,Func<ApiQuestion,string?>? funcAsk=null) {
			bool isMarked=ClaimsNextInsurance.SendAsking(funcAskUsed => ApiClaims.MarkClaimsPrinted(new List<long> { claimNum },askNextInsurance,funcAskUsed)
				? new ApiEmpty() : null,funcAsk)!=null;
			if(!isMarked) {
				ApiLog.Write("CLAIMS-MOVE: markClaimsPrinted for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" not sent: its question was cancelled.");
				return null;
			}
			return ReadNewestEtrans(claimNum);
		}

		///<summary>CLAIMS-MOVE-12 (F11): Send Claims' Undo with the claims area served: every selected transaction in one undoClaimSends call (it takes a
		///list), as the program's loop undoes each. False with errorText in the API's words when refused (nothing undone), logged with the IDs.</summary>
		public static bool Undo(List<long> listEtransNums,out string errorText) {
			errorText="";
			try {
				ApiClaims.UndoClaimSends(listEtransNums);
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: undoClaimSends for etrans "+string.Join(",",listEtransNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))
					+" refused: "+ex.ToLogLine());
				errorText=ClaimsAreaRouted.GetUserText(ex);
				return false;
			}
		}

		///<summary>CLAIMS-MOVE-12 (F12): a print's Etranss.SetClaimSentOrPrinted (markClaimsPrinted with the claims area served), after the paper is out:
		///a failure is logged with the claim's number and shown through actionShow in the API's words, and the caller goes on (the next claim).
		///False when it failed.</summary>
		public static bool SetClaimPrintedShown(Action actionMark,long claimNum,Action<string> actionShow) {
			try {
				actionMark();
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: markClaimsPrinted for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				actionShow(ClaimsAreaRouted.GetUserText(ex));
				return false;
			}
		}

		///<summary>Eclaims.SendBatch: sendClaims sends the batch (the 837, its number, transactions and the claims marked sent), receives the sent claims
		///as no payment when needed and asks the next insurance question before anything is written (G15); the queue items are then marked sent in
		///memory as the program's code marks them. A refusal goes to actionShow in the API's words and nothing is sent. True when sent.</summary>
		public static bool SendBatch(List<ClaimSendQueueItem> listClaimSendQueueItems,Action<string> actionShow,Func<ApiQuestion,string?>? funcAsk=null) {
			try {
				ClaimSendResult? claimSendResult=ClaimsNextInsurance.SendAsking(funcAskUsed => ApiClaims.SendClaims(
					listClaimSendQueueItems.Select(x => x.ClaimNum).ToList(),funcAskUsed),funcAsk);
				if(claimSendResult==null) {
					ApiLog.Write("CLAIMS-MOVE: sendClaims for "+listClaimSendQueueItems.Count.ToString(CultureInfo.InvariantCulture)
						+" claims not sent: its question was cancelled.");
					return false;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: sendClaims for "+listClaimSendQueueItems.Count.ToString(CultureInfo.InvariantCulture)+" claims refused: "+ex.ToLogLine());
				actionShow(GetRefusalText(ex));
				return false;
			}
			for(int i=0;i<listClaimSendQueueItems.Count;i++) {
				listClaimSendQueueItems[i].ClaimStatus="S";
			}
			return true;
		}

		///<summary>Tests only: reads a claim and its rows instead of the database (Claims.GetClaim, ClaimProcs.RefreshForClaims).</summary>
		public static Func<long,(Claim? claim,List<ClaimProc> listClaimProcs)>? FuncReadClaimWithProcsOverride { get; set; }

		///<summary>Claims.ReceiveAsNoPaymentIfNeeded with the claims area served (G15): the API's send or print already received the claim as the
		///program would; true when the claim is received as that receive leaves it (received today, not a preauthorization, nothing paid, every row
		///but a capitation or overpayment row received), so the callers refresh what they show as after the program's receive. The question the
		///program asks afterwards was the API's (ClaimL.PromptForPrimaryOrSecondaryClaim writes nothing then).</summary>
		public static bool IsReceivedAsNoPayment(long claimNum,DateTime dateToday) {
			(Claim? claim,List<ClaimProc> listClaimProcs)=FuncReadClaimWithProcsOverride!=null ? FuncReadClaimWithProcsOverride(claimNum)
				: (Claims.GetClaim(claimNum),ClaimProcs.RefreshForClaims(new List<long> { claimNum }));
			if(claim==null || claim.ClaimType=="PreAuth" || claim.ClaimStatus!="R" || claim.DateReceived.Date!=dateToday.Date || claim.InsPayAmt!=0) {
				return false;
			}
			return listClaimProcs.All(x => x.InsPayAmt==0
				&& (x.Status==ClaimProcStatus.CapClaim || x.IsOverpay || (x.Status==ClaimProcStatus.Received && x.DateCP.Date==dateToday.Date)));
		}

		///<summary>A refusal of a send in staff's words: the API's message, and each claim's reason the problem's field errors give.</summary>
		public static string GetRefusalText(ApiException apiException) {
			string text=ClaimsAreaRouted.GetUserTextFieldErrorsApart(apiException);//FB-4h: each reason once, in the claim's own words below
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				if(!string.IsNullOrWhiteSpace(apiFieldError.Message)) {
					text+="\r\n"+apiFieldError.Message;
				}
			}
			return text;
		}

		///<summary>Send Claims' validation: validateClaims' findings put on the queue items as the program's own checks put theirs: the missing data and
		///warnings in the program's words, valid when the API can send the claim. A claim held only for its procedures' attachments says so.</summary>
		public static void ApplyValidations(List<ClaimSendQueueItem> listClaimSendQueueItems,List<ClaimValidation> listClaimValidations) {
			for(int i=0;i<listClaimSendQueueItems.Count;i++) {
				ClaimValidation? claimValidation=listClaimValidations.FirstOrDefault(x => x.ClaimNum==listClaimSendQueueItems[i].ClaimNum);
				if(claimValidation==null) {
					continue;
				}
				string missingData=string.Join(", ",claimValidation.MissingData.Where(x => !string.IsNullOrWhiteSpace(x)));
				int countAttachmentsIncomplete=claimValidation.AttachmentsIncompleteProcNums?.Count??0;
				if(!claimValidation.CanSend && missingData=="" && countAttachmentsIncomplete>0) {
					missingData=Lans.g("FormClaimsSend","Attachments not completed by the provider")+": "
						+countAttachmentsIncomplete.ToString(CultureInfo.CurrentCulture)+" "+Lans.g("FormClaimsSend","procedures");
				}
				if(!claimValidation.CanSend && missingData=="") {
					missingData=Lans.g("FormClaimsSend","The OpenPMS API cannot send this claim.");
				}
				listClaimSendQueueItems[i].MissingData=missingData;
				listClaimSendQueueItems[i].Warnings=string.Join(", ",claimValidation.Warnings.Where(x => !string.IsNullOrWhiteSpace(x)));
				listClaimSendQueueItems[i].IsValid=claimValidation.CanSend;
			}
		}

		///<summary>Claims to Send's retry: retryClaim sends the failed parts again and marks the claim sent as the send marks it, with its security log.
		///False with the API's words when it did not take it.</summary>
		public static bool Retry(long claimNum,string? channel,out string message,string? idempotencyKey=null,long deliveryNum=0) {
			message="";
			try {
				//CLAIMS-MOVE-13 (S15, F26): the delivery the window showed (DeliveryNum); the API logs the program's two texts by channel.
				ApiClaims.RetryClaim(claimNum,channel,idempotencyKey,deliveryNum);
				ApiLog.Write("CLAIMS-MOVE: claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" retried ("+(channel??"its channel")+").");
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: retryClaim for claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+ex.ToLogLine());
				message=ex.Message;
				return false;
			}
		}
	}
}
