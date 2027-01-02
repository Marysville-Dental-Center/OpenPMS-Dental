// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md): Edit Claim's messages to Canada's claim networks at a practice whose claims the OpenPMS API keeps. The API writes what comes of them; the
// window prints the answer, shows what staff have to do, and sends or prints the claim to the second plan that the API made after the first one's EOB.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;
using Etrans=OpenPmsDentalBusiness.Etrans;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		///<summary>The claim's attachments that went while this window is open: one that failed is sent again without them.</summary>
		private readonly HashSet<string> _hashSetCanadianAttachmentsSent=new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		///<summary>The OpenPMS API clears the claim's reference number when the carrier took the reversal; the claim can be sent again then.</summary>
		private void ReverseCanadianRouted(Clearinghouse clearinghouseClin,InsPlan insPlan,InsSub insSub) {
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {//as the API asks; the program asked for none (bug 17)
				return;
			}
			try {
				CanadianOutput.SendClaimReversal(clearinghouseClin,_claim,insPlan,insSub,false,FormCCDPrint.PrintCCD,ClaimL.RunWaiting);
			}
			catch(CanadianReversedException ex) {
				MessageBox.Show(this,ex.Message);
				ReadClaimAgain();
				butReverse.Enabled=false;
				return;
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: a reversal could not be read: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ODException) {
				ShowCopyable(ex.Message);//it says itself what the carrier did
			}
			ReadClaimAgain();
		}

		///<summary>One claim, and after it the one to the second plan. Nothing of an error is thrown: staff were told.</summary>
		private ClaimSendOutcome SendClaimCanadianRouted(Clearinghouse clearinghouseClin,ClaimSendQueueItem claimSendQueueItem,List<long> listClaimNumsConfirmed) {
			if(!IsCanadianWarningAccepted(claimSendQueueItem)) {
				return ClaimSendOutcome.NotSent;
			}
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { ListClaimNumsConfirmed=listClaimNumsConfirmed,FuncAskWarning=ClaimL.AskWarning,FuncRunWaiting=ClaimL.RunWaiting,
				Context=LegacySendContext.EditClaim,IsResendReplacement=_isResendReplacement };
			CanadianSendResult? canadianSendResult=TrySendCanadian(clearinghouseClin,claimSendQueueItem,claimLaunchReport);
			ClaimSendOutcome claimSendOutcome=ClaimSendDecision.GetOutcome(canadianSendResult?.IsSent??false,claimLaunchReport.IsUnconfirmed);
			if(canadianSendResult!=null && canadianSendResult.IsSent) {
				CanadianFollowUp.Run(new CanadianFollowUpWindow(this,clearinghouseClin),_claim,canadianSendResult);
			}
			return claimSendOutcome;
		}

		private CanadianSendResult? TrySendCanadian(Clearinghouse clearinghouseClin,ClaimSendQueueItem claimSendQueueItem,ClaimLaunchReport claimLaunchReport) {
			try {
				return CanadianSender.Send(clearinghouseClin,claimSendQueueItem,claimLaunchReport,ShowCopyable);
			}
			catch(ApiException ex) {//while the claim was read, before anything was begun
				ApiLog.Write("LEGACY-SEND: a Canadian claim could not be read: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ODException) {//the checks' own words
				ShowCopyable(ex.Message);
			}
			return null;
		}

		///<summary>So that the service's words can be copied for support.</summary>
		private static void ShowCopyable(string text) {
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(text);
			msgBoxCopyPaste.ShowDialog();
		}

		///<summary>The claim to the second plan, behind the progress window. False when there was no answer, which was said.</summary>
		private bool TryReadCanadianSecond(long claimNum,bool isToSend,out Claim? claim,out ClaimSendQueueItem? claimSendQueueItem) {
			_canadianSecondaryClaimNum=claimNum;
			Claim? claimSecond=null;
			ClaimSendQueueItem? claimSendQueueItemSecond=null;
			bool isRead=InsuranceL.TryRead(() => ClaimL.RunWaiting(Lan.g(this,"Reading..."),false,null,() => {
				claimSecond=Claims.GetClaim(claimNum);
				claimSendQueueItemSecond=isToSend ? Claims.GetQueueList(claimNum,0,0).FirstOrDefault() : null;
			}));
			claim=claimSecond;
			claimSendQueueItem=claimSendQueueItemSecond;
			return isRead;
		}

		///<summary>What follows a claim that went (CanadianFollowUp), in this window.</summary>
		private sealed class CanadianFollowUpWindow:ICanadianFollowUpWindow {
			private readonly FormClaimEdit _formClaimEdit;
			private readonly Clearinghouse _clearinghouseClin;

			public CanadianFollowUpWindow(FormClaimEdit formClaimEdit,Clearinghouse clearinghouseClin) {
				_formClaimEdit=formClaimEdit;
				_clearinghouseClin=clearinghouseClin;
			}

			public void PrintClaim(Claim claim) {
				FormClaimPrint.PrintCdaClaimForm(claim);
			}

			public void PrintAnswer(Etrans etrans,string text) {
				FormCCDPrint.PrintCCD(etrans,text,true);
			}

			public void Show(string text) {
				MessageBox.Show(_formClaimEdit,text);
			}

			public void ShowProviderTransfer(Claim claim) {
				ShowProviderTransferWindow(claim,_formClaimEdit._patient,_formClaimEdit._family);
			}

			public bool TryReadSecond(long claimNum,bool isToSend,out Claim? claim,out ClaimSendQueueItem? claimSendQueueItem) {
				return _formClaimEdit.TryReadCanadianSecond(claimNum,isToSend,out claim,out claimSendQueueItem);
			}

			public CanadianSendResult? TrySend(ClaimSendQueueItem claimSendQueueItem,out bool isUnconfirmed) {
				ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { FuncAskWarning=ClaimL.AskWarning,FuncRunWaiting=ClaimL.RunWaiting,Context=LegacySendContext.EditClaim };
				CanadianSendResult? canadianSendResult=_formClaimEdit.TrySendCanadian(_clearinghouseClin,claimSendQueueItem,claimLaunchReport);
				isUnconfirmed=claimLaunchReport.IsUnconfirmed;
				return canadianSendResult;
			}
		}
	}
}
