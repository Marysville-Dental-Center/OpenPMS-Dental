// CH-DELIVERY (docs/specs/consistency-fixes.md, section 1; docs/port-notes/CH-DELIVERY.md): Edit Claim's Delivery row for a claim sent through the
// OpenPMS API: its newest delivery's state (Held, Failed with the reason, To mail, Sending, Delivered, Cancelled), read off the UI thread after the
// window loads and again on the event stream's clearinghouse.delivery.* and clearinghouse.mailing.* while it is open; Claims to Send (opened on the
// view holding the claim) and Send Later (Send Again before CH-SENDNOW: a failed claim back to Waiting to Send, saved and logged as any status
// change) and Send Now (CH-SENDNOW, owner 2026-12-21: the same, then saved and sent at once as Send does). Before a claim that is held,
// waiting to be mailed or being sent is sent again (Claim Status from Sent to Waiting to Send, Resend, Send) the window asks first. The logic is in
// OpenPmsApiClaimDelivery.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		#region Fields - delivery
		///<summary>What the Delivery row shows; null until the first read, or when this computer has no OpenPMS API address.</summary>
		private ClaimDeliveryState? _claimDeliveryState;
		///<summary>Send Later's or Send Now's delivery, logged when the claim is saved as Waiting to Send; 0 when neither was pressed.</summary>
		private long _deliveryNumSendAgain;
		///<summary>The failed delivery the user was warned about, whose claim may be with the payer, and wants to send all the same: the send that follows does not ask again.</summary>
		private long _deliveryNumWarned;
		private ClearinghouseApiClient? _clearinghouseApiClientDelivery;
		private ApiEventRefresh<long,ClaimDeliveryState>? _apiEventRefreshDelivery;
		private readonly List<ApiEventSubscription> _listApiEventSubscriptionsDelivery=new List<ApiEventSubscription>();
		#endregion Fields - delivery

		///<summary>At the end of Load: reads the claim's delivery off the UI thread, and again on the delivery and mailing events while the window is
		///open. Nothing for a new claim or a computer without an OpenPMS API address.</summary>
		private void Delivery_Init() {
			if(IsNew || !OpenPmsApiClaimsToSend.IsShown()) {
				return;
			}
			if(IsReadThroughApi) {
				return;//READS-RD6: it comes with the claim (Reads_ShowRows)
			}
			ClearinghouseApiClient clearinghouseApiClient=Delivery_GetClient();
			bool hasPermission=Delivery_HasPermission();
			_apiEventRefreshDelivery=new ApiEventRefresh<long,ClaimDeliveryState>("Edit Claim's delivery",
				claimNum => OpenPmsApiClaimDelivery.ReadStateFromDb(clearinghouseApiClient,claimNum,hasPermission),(claimNum,state) => Delivery_Show(state),
				x => BeginInvoke(x));
			_apiEventRefreshDelivery.Request(_claim.ClaimNum);
			FormClosed+=(sender,e) => Delivery_End();
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			if(apiEventStream==null) {
				return;
			}
			_listApiEventSubscriptionsDelivery.Add(apiEventStream.Subscribe(OpenPmsApiClearinghouseEvents.PatternDeliveries,x => Delivery_RequestRead(),
				Delivery_RequestRead,x => BeginInvoke(x)));
			_listApiEventSubscriptionsDelivery.Add(apiEventStream.Subscribe(OpenPmsApiClearinghouseEvents.PatternMailings,x => Delivery_RequestRead(),
				Delivery_RequestRead,x => BeginInvoke(x)));
		}

		private ClearinghouseApiClient Delivery_GetClient() {
			_clearinghouseApiClientDelivery??=OpenPmsApiClaimsToSend.CreateClient();
			return _clearinghouseApiClientDelivery;
		}

		///<summary>The API lists deliveries to a user with Claim Send or Claim View (the specification's x-permission).</summary>
		private static bool Delivery_HasPermission() {
			return Security.IsAuthorized(EnumPermType.ClaimSend,true) || Security.IsAuthorized(EnumPermType.ClaimView,true);
		}

		private void Delivery_RequestRead() {
			if(IsDisposed) {
				return;
			}
			_apiEventRefreshDelivery?.Request(_claim.ClaimNum);
			Reads_AskAnew();
		}

		private void Delivery_End() {
			foreach(ApiEventSubscription apiEventSubscription in _listApiEventSubscriptionsDelivery) {
				apiEventSubscription.Dispose();
			}
			_listApiEventSubscriptionsDelivery.Clear();
			_apiEventRefreshDelivery?.Dispose();
			_apiEventRefreshDelivery=null;
		}

		///<summary>On the UI thread: the Delivery row for the state (hidden for a claim not sent through the API), with Claims to Send for a claim waiting
		///there and Send Again for a failed one (the gallery passes its fictional states here).</summary>
		private void Delivery_Show(ClaimDeliveryState claimDeliveryState) {
			if(IsDisposed) {
				return;
			}
			claimDeliveryState.Reason=OpenPmsApiClaimAttachments.NameAttachments(claimDeliveryState.Reason,_claim?.Attachments);//CLAIM-FILES: which file the API cannot print
			_claimDeliveryState=claimDeliveryState;
			bool isShown=claimDeliveryState.Kind!=ClaimDeliveryKind.NotSentThroughApi;
			labelDelivery.Visible=isShown;
			labelDeliveryState.Visible=isShown;
			labelDeliveryState.Text=OpenPmsApiClaimDelivery.GetText(claimDeliveryState,_claimOld?.ClaimStatus=="W",x => Lan.g(this,x));
			butClaimsToSend.Visible=isShown && claimDeliveryState.IsClaimsToSendShown;
			bool isSendAgainShown=isShown && claimDeliveryState.IsSendAgainShown;
			butSendAgain.Visible=isSendAgainShown;
			butSendAgain.Enabled=comboClaimStatus.Enabled;//a read-only window (not authorized, clinic hidden, someone else has the claim) changes no status
			butSendNow.Visible=isSendAgainShown;//CH-SENDNOW (Visible reads false while the window is not shown, so the value itself)
			butSendNow.Enabled=comboClaimStatus.Enabled;
			LegacySend_ShowRow();//LEGACY-SEND: a send of the program that is still open goes before
		}

		private void butClaimsToSend_Click(object? sender,EventArgs e) {
			Delivery_OpenClaimsToSend();
		}

		///<summary>Claims to Send on the view holding the claim; the row is read again when it closes.</summary>
		private void Delivery_OpenClaimsToSend() {
			using FormClaimsHeld formClaimsHeld=new FormClaimsHeld();
			formClaimsHeld.ViewStart=_claimDeliveryState?.View??ClaimsToSendView.Held;
			formClaimsHeld.ShowDialog(this);
			Delivery_RequestRead();
		}

		///<summary>Send Later (Send Again before CH-SENDNOW; a failed claim): asks first, quoting the reason; Yes sets Claim Status to Waiting to Send,
		///which Save writes as any status change, with its log line. Nothing is sent: staff send or print it from Insurance Claims.</summary>
		private void butSendAgain_Click(object? sender,EventArgs e) {
			if(_claimDeliveryState==null || !_claimDeliveryState.IsSendAgainShown) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			string question=OpenPmsApiClaimDelivery.GetSendAgainQuestion(_claimDeliveryState,x => Lan.g(this,x));
			if(Delivery_Ask(question,"Send Later",OpenPmsApiClaimDelivery.IsWarned(_claimDeliveryState))!=DialogResult.Yes) {
				return;
			}
			Delivery_SetWaitingToSend();
		}

		///<summary>CH-SENDNOW (owner, 2026-12-21: "add another buttons to trigger immediate send"): a failed claim set to Waiting to Send as Send Later
		///sets it, then saved with the window's changes and sent at once, as Send sends it (SendClaim: the claim as saved now, never the failed
		///batch; its log line after the save). A send that stops (a check fails) leaves the window open with Claim Status Waiting to Send.</summary>
		private void butSendNow_Click(object? sender,EventArgs e) {
			if(_claimDeliveryState==null || !_claimDeliveryState.IsSendAgainShown) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			long deliveryNumWarned=OpenPmsApiClaimDelivery.IsWarned(_claimDeliveryState) ? _claimDeliveryState.DeliveryNum : 0;
			string question=OpenPmsApiClaimDelivery.GetSendNowQuestion(_claimDeliveryState,x => Lan.g(this,x));
			if(Delivery_Ask(question,"Send Now",deliveryNumWarned>0)!=DialogResult.Yes) {
				return;
			}
			if(!Delivery_SetWaitingToSend()) {
				return;
			}
			_deliveryNumWarned=deliveryNumWarned;
			SendClaim();
		}

		///<summary>Yes or No; a warning (the claim may be with the payer) with its icon and No as the default.</summary>
		private DialogResult Delivery_Ask(string question,string title,bool isWarning) {
			return MessageBox.Show(this,question,Lan.g(this,title),MessageBoxButtons.YesNo,isWarning ? MessageBoxIcon.Warning : MessageBoxIcon.None,
				isWarning ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);
		}

		///<summary>Claim Status to Waiting to Send and the failed delivery kept for the log line; false, after saying so, when the claim cannot have that
		///status.</summary>
		private bool Delivery_SetWaitingToSend() {
			int index=_listClaimStatuses.IndexOf(ClaimStatus.WaitingToSend);
			if(index<0) {
				MsgBox.Show(this,"Waiting to Send is not a status this claim can have.");
				return false;
			}
			comboClaimStatus.SelectedIndex=index;
			_deliveryNumSendAgain=_claimDeliveryState?.DeliveryNum??0;
			return true;
		}

		///<summary>Before the claim is sent or set to send again: reads its newest delivery now and, when it is held, waiting to be mailed, being sent,
		///may be with the payer or could not be checked, asks first. True to go on; false when staff cancel, open Claims to Send instead, or the mailing could not be
		///cancelled. True at once for a new claim or a computer without an OpenPMS API address.</summary>
		private bool Delivery_CanResend() {
			if(IsNew || !OpenPmsApiClaimsToSend.IsShown()) {
				return true;
			}
			ClearinghouseApiClient clearinghouseApiClient=Delivery_GetClient();
			long claimNum=_claim.ClaimNum;
			bool hasPermission=Delivery_HasPermission();
			ClaimDeliveryState? claimDeliveryState=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Checking the claim's delivery at the OpenPMS API...");
			progressWin.ActionMain=() => claimDeliveryState=IsReadThroughApi ? OpenPmsApiClaimDelivery.ReadStateOfEdit(claimNum,hasPermission)
				: OpenPmsApiClaimDelivery.ReadStateFromDb(clearinghouseApiClient,claimNum,hasPermission);
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return false;
			}
			if(claimDeliveryState==null) {
				return true;
			}
			Delivery_Show(claimDeliveryState);
			ClaimResendQuestion? claimResendQuestion=OpenPmsApiClaimDelivery.GetResendQuestion(claimDeliveryState,x => Lan.g(this,x));
			if(claimResendQuestion==null) {
				return true;
			}
			string text=OpenPmsApiClaimDelivery.GetQuestionText(claimResendQuestion,x => Lan.g(this,x));
			if(claimResendQuestion.ListChoices.Contains(ClaimResendChoice.OpenClaimsToSend)) {
				DialogResult dialogResult=MessageBox.Show(this,text,Lan.g(this,"Delivery"),MessageBoxButtons.YesNoCancel);
				if(dialogResult==DialogResult.Yes) {
					Delivery_OpenClaimsToSend();
					return false;
				}
				return dialogResult==DialogResult.No;//No: change it anyway
			}
			if(Delivery_Ask(text,"Delivery",claimResendQuestion.IsWarning)!=DialogResult.Yes) {
				return false;
			}
			if(claimResendQuestion.IsWarning) {
				_deliveryNumWarned=claimDeliveryState.DeliveryNum;
			}
			if(!claimResendQuestion.ListChoices.Contains(ClaimResendChoice.CancelMailingAndContinue)) {
				return true;
			}
			long mailingNum=claimDeliveryState.MailingNum;
			bool isCancelled=false;
			string message="";
			ProgressWin progressWinCancel=new ProgressWin();
			progressWinCancel.StartingMessage=Lan.g(this,"Cancelling the mailing...");
			progressWinCancel.ActionMain=() => isCancelled=OpenPmsApiClaimDelivery.CancelMailingForResend(clearinghouseApiClient,mailingNum,out message);
			progressWinCancel.ShowDialog();
			Delivery_RequestRead();
			if(!isCancelled) {
				if(message!="") {
					MessageBox.Show(this,message);//the API's words
				}
				return false;
			}
			return true;
		}

		///<summary>Claim Status changed by hand from Sent to Waiting to Send: asks first (Delivery_CanResend); puts Sent back when staff do not go on.
		///</summary>
		private void Delivery_CheckStatusChange() {
			if(_claimOld.ClaimStatus!=ClaimStatus.Sent.GetDescription(true) || comboClaimStatus.SelectedIndex<0
				|| _listClaimStatuses[comboClaimStatus.SelectedIndex]!=ClaimStatus.WaitingToSend)
			{
				return;
			}
			if(!Delivery_CanResend()) {
				comboClaimStatus.SelectedIndex=_listClaimStatuses.IndexOf(ClaimStatus.Sent);
			}
		}

		///<summary>On save (and on Send Now's save before it sends): Send Later's line when the claim is saved as Waiting to Send. Written once.</summary>
		private void Delivery_LogOnSave(DateTime dateTimeClaimPrevious) {
			if(_deliveryNumSendAgain<=0 || _claim.ClaimStatus!=ClaimStatus.WaitingToSend.GetDescription(true)) {
				return;
			}
			OpenPmsApiClaimDelivery.LogSendAgain(PermissionClaimEdit,_claim,_deliveryNumSendAgain,dateTimeClaimPrevious);
			_deliveryNumSendAgain=0;
		}
	}
}
