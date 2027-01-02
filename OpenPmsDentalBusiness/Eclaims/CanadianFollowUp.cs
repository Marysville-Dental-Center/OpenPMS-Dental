// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md): what follows a Canadian claim that went: its answer on paper, what was posted, and the claim to the second plan. The window prints, shows and
// sends (ICanadianFollowUpWindow); the order, and that a printer that fails ends nothing of it, is here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api;
using Claim=OpenPmsDentalBusiness.Claim;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>Edit Claim's part. The prints may throw.</summary>
	public interface ICanadianFollowUpWindow {
		///<summary>The claim form, which staff mail.</summary>
		void PrintClaim(Claim claim);
		void PrintAnswer(Etrans etrans,string text);
		void Show(string text);
		void ShowProviderTransfer(Claim claim);
		///<summary>The claim to the second plan, and its row among the waiting claims when it is to be sent now. False when it could not be read, which was said.</summary>
		bool TryReadSecond(long claimNum,bool isToSend,out Claim? claim,out ClaimSendQueueItem? claimSendQueueItem);
		///<summary>Null when nothing was begun, which was said. isUnconfirmed: nobody knows whether it went, which was said too.</summary>
		CanadianSendResult? TrySend(ClaimSendQueueItem claimSendQueueItem,out bool isUnconfirmed);
	}

	public static class CanadianFollowUp {
		public const string TextNotPrinted="This form could not be printed. Print it from Edit Claim, or from the claim's history.";
		public const string TextSecondNotSent="The claim to the first insurance was sent. The one to the second insurance was not: it is waiting to be sent. Send it from Edit Claim.";

		public static void Run(ICanadianFollowUpWindow canadianFollowUpWindow,Claim claim,CanadianSendResult canadianSendResult) {
			if(canadianSendResult.AckCode=="M") {//the carrier wants the claim on paper
				TryPrint(canadianFollowUpWindow,() => canadianFollowUpWindow.PrintClaim(claim));
			}
			if(canadianSendResult.IsMailboxWaiting) {
				canadianFollowUpWindow.Show(Lans.g("Canadian",Canadian.TextMailboxWaiting));
			}
			CanadianOutcomeSecondClaim? canadianOutcomeSecondClaim=canadianSendResult.Outcome?.SecondClaim;
			bool isSecondAnswered=canadianOutcomeSecondClaim?.Next=="Answered";
			if(canadianSendResult.Etrans_!=null) {
				//The second carrier's answer inside this one is that claim's, and has its own form below.
				string text=isSecondAnswered ? CanadianAnswerReader.WithoutEmbedded(canadianSendResult.ResponseText) : canadianSendResult.ResponseText;
				TryPrint(canadianFollowUpWindow,() => canadianFollowUpWindow.PrintAnswer(canadianSendResult.Etrans_,text));
			}
			if(canadianSendResult.Outcome==null) {
				return;//the API does not answer now: it is told later, which was said
			}
			ShowPosting(canadianFollowUpWindow,claim,canadianSendResult.Outcome);
			if(canadianOutcomeSecondClaim!=null) {
				FollowSecond(canadianFollowUpWindow,canadianOutcomeSecondClaim,canadianSendResult.ResponseText);
			}
		}

		///<summary>Whatever becomes of the paper, the claim is where it is.</summary>
		private static void TryPrint(ICanadianFollowUpWindow canadianFollowUpWindow,Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("LEGACY-SEND: the form of a Canadian claim or answer was not printed: "+ex.GetType().Name);
				canadianFollowUpWindow.Show(Lans.g("FormClaimEdit",TextNotPrinted)+"\r\n"+ex.Message);
			}
		}

		private static void ShowPosting(ICanadianFollowUpWindow canadianFollowUpWindow,Claim claim,CanadianOutcome canadianOutcome) {
			switch(canadianOutcome.Eob) {
				case "Posted":
					canadianFollowUpWindow.ShowProviderTransfer(claim);
					return;
				case "Pending":
					canadianFollowUpWindow.Show(Lans.g("FormClaimEdit","The claim was sent and answered. The OpenPMS API enters the payment within a few minutes."));
					return;
				case "NotPosted":
					canadianFollowUpWindow.Show(Lans.g("FormClaimEdit","The carrier's payment was not entered on the claim.")+"\r\n"+canadianOutcome.EobReason+"\r\n\r\n"
						+Lans.g("FormClaimEdit","Once that is put right, enter it from the form of the answer, in the claim's history, or by hand with By Procedure."));
					return;
			}
		}

		private static void FollowSecond(ICanadianFollowUpWindow canadianFollowUpWindow,CanadianOutcomeSecondClaim canadianOutcomeSecondClaim,string responseText) {
			if(!string.IsNullOrEmpty(canadianOutcomeSecondClaim.Problem)) {
				canadianFollowUpWindow.Show(canadianOutcomeSecondClaim.Problem);
			}
			if(canadianOutcomeSecondClaim.ClaimNum==null || canadianOutcomeSecondClaim.Next==null) {
				return;
			}
			if(!canadianFollowUpWindow.TryReadSecond(canadianOutcomeSecondClaim.ClaimNum.Value,canadianOutcomeSecondClaim.Next=="Send",out Claim? claimSecond,out ClaimSendQueueItem? claimSendQueueItem)
				|| claimSecond==null)
			{
				return;//the claim waits to be sent, as any other
			}
			switch(canadianOutcomeSecondClaim.Next) {
				case "Print":
					TryPrint(canadianFollowUpWindow,() => canadianFollowUpWindow.PrintClaim(claimSecond));
					return;
				case "Answered":
					string embedded=CanadianAnswerReader.Read(responseText).Embedded?.Text??"";
					if(embedded!="") {
						Etrans etrans=new Etrans { EtransNum=canadianOutcomeSecondClaim.EtransNum??0,AckEtransNum=canadianOutcomeSecondClaim.AckEtransNum??0,Etype=EtransType.ClaimCOB_CA,
							ClaimNum=claimSecond.ClaimNum,PatNum=claimSecond.PatNum,PlanNum=claimSecond.PlanNum,InsSubNum=claimSecond.InsSubNum };
						TryPrint(canadianFollowUpWindow,() => canadianFollowUpWindow.PrintAnswer(etrans,embedded));
					}
					return;
				case "Send":
					if(claimSendQueueItem==null) {
						return;
					}
					CanadianSendResult? canadianSendResult=canadianFollowUpWindow.TrySend(claimSendQueueItem,out bool isUnconfirmed);
					if(canadianSendResult!=null && canadianSendResult.IsSent) {
						Run(canadianFollowUpWindow,claimSecond,canadianSendResult);
						return;
					}
					if(!isUnconfirmed) {
						canadianFollowUpWindow.Show(Lans.g("FormClaimEdit",TextSecondNotSent));
					}
					return;
			}
		}
	}
}
