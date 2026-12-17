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
		///them); the transaction is read back as the program's code returns it (null when none is found).</summary>
		public static Etrans? MarkPrinted(long claimNum) {
			ApiClaims.MarkClaimsPrinted(new List<long> { claimNum });
			return ReadNewestEtrans(claimNum);
		}

		///<summary>Eclaims.SendBatch: sendClaims sends the batch (the 837, its number, transactions and the claims marked sent); the queue items are then
		///marked sent in memory as the program's code marks them. A refusal goes to actionShow in the API's words and nothing is sent. True when sent.
		///</summary>
		public static bool SendBatch(List<ClaimSendQueueItem> listClaimSendQueueItems,Action<string> actionShow) {
			try {
				ApiClaims.SendClaims(listClaimSendQueueItems.Select(x => x.ClaimNum).ToList());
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

		///<summary>A refusal of a send in staff's words: the API's message, and each claim's reason the problem's field errors give.</summary>
		public static string GetRefusalText(ApiException apiException) {
			string text=ClaimsAreaRouted.GetUserText(apiException);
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
		public static bool Retry(long claimNum,string? channel,out string message) {
			message="";
			try {
				ApiClaims.RetryClaim(claimNum,channel);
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
