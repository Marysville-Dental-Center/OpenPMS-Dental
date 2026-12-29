// LEGACY-SEND, slice LS-6 (docs/specs/legacy-claims-sending.md, section 8.3): Edit Claim's Delivery row for a claim that the program is sending, or of which nobody knows whether it went, while the OpenPMS
// API keeps the claims: "Being sent since ...", "May have been sent ...", with It Went Out and It Did Not Go Out in place of the delivery's buttons. The two buttons are made only then, so the window is the
// same as before everywhere else. Send, Resend, Print, Save and Delete say the reason themselves.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		///<summary>Null: this claim is not being sent, and what became of its sends is known.</summary>
		private LegacyOpenClaim? _legacyOpenClaim;
		private OpenPmsDental.UI.Button? _butWentOut;
		private OpenPmsDental.UI.Button? _butDidNotGoOut;
		private ApiEventRefresh<long,Dictionary<long,LegacyOpenClaim>>? _apiEventRefreshLegacySend;
		private List<ApiEventSubscription> _listApiEventSubscriptionsLegacySend=new List<ApiEventSubscription>();

		///<summary>At the end of Load. Nothing for a new claim, or while the claims are the program's or the API sends them.</summary>
		private void LegacySend_Init() {
			if(IsNew || !LegacyOpenSends.IsUsed() || IsReadThroughApi) {//READS-RD6: it comes with the claim (Reads_ShowRows)
				return;
			}
			_apiEventRefreshLegacySend=new ApiEventRefresh<long,Dictionary<long,LegacyOpenClaim>>("Edit Claim's open send",x => LegacyOpenSends.ReadInBackground(x),
				(claimNum,dictOpen) => LegacySend_Show(dictOpen.TryGetValue(claimNum,out LegacyOpenClaim? legacyOpenClaim) ? legacyOpenClaim : null),x => BeginInvoke(x));
			_listApiEventSubscriptionsLegacySend=LegacySendL.Subscribe(LegacySend_RequestRead,x => BeginInvoke(x));
			FormClosed+=(sender,e) => {
				_listApiEventSubscriptionsLegacySend.ForEach(x => x.Dispose());
				_listApiEventSubscriptionsLegacySend.Clear();
				_apiEventRefreshLegacySend?.Dispose();
				_apiEventRefreshLegacySend=null;
			};
			LegacySend_RequestRead();
		}

		private void LegacySend_RequestRead() {
			if(!IsDisposed && _claim!=null) {
				_apiEventRefreshLegacySend?.Request(_claim.ClaimNum);
				Reads_AskAnew();
			}
		}

		///<summary>On the UI thread: the row for the open send; null: the row as the claim's delivery has it.</summary>
		private void LegacySend_Show(LegacyOpenClaim? legacyOpenClaim) {
			if(IsDisposed || (legacyOpenClaim==null && _legacyOpenClaim==null)) {
				return;
			}
			_legacyOpenClaim=legacyOpenClaim;
			if(legacyOpenClaim==null) {
				LegacySend_SetButtons(isShown:false);
				Delivery_Show(_claimDeliveryState??new ClaimDeliveryState { Kind=ClaimDeliveryKind.NotSentThroughApi });
				return;
			}
			LegacySend_ShowRow();
		}

		///<summary>Also after the delivery was read again: until it is known what became of this send, it is what counts.</summary>
		private void LegacySend_ShowRow() {
			if(_legacyOpenClaim==null) {
				return;
			}
			labelDelivery.Visible=true;
			labelDeliveryState.Visible=true;
			labelDeliveryState.Text=LegacyOpenSends.GetStateText(_legacyOpenClaim,DateTime.Today);
			butClaimsToSend.Visible=false;
			butSendAgain.Visible=false;
			butSendNow.Visible=false;
			LegacySend_SetButtons(isShown:true);
		}

		private void LegacySend_SetButtons(bool isShown) {
			if(isShown && (_butWentOut==null || _butDidNotGoOut==null)) {
				int gap=butSendAgain.Left-butClaimsToSend.Right;
				_butWentOut=new OpenPmsDental.UI.Button { Name="butWentOut",Text=Lan.g("Eclaims",LegacyOpenSends.TextWentOut),TabIndex=butClaimsToSend.TabIndex,
					Bounds=butClaimsToSend.Bounds };
				_butWentOut.Click+=(sender,e) => LegacySend_Settle(isSent:true);
				_butDidNotGoOut=new OpenPmsDental.UI.Button { Name="butDidNotGoOut",Text=Lan.g("Eclaims",LegacyOpenSends.TextDidNotGoOut),TabIndex=butSendAgain.TabIndex,
					Bounds=new System.Drawing.Rectangle(butClaimsToSend.Right+gap,butClaimsToSend.Top,LayoutManager.Scale(128),butClaimsToSend.Height) };
				_butDidNotGoOut.Click+=(sender,e) => LegacySend_Settle(isSent:false);
				LayoutManager.Add(_butWentOut,this);
				LayoutManager.Add(_butDidNotGoOut,this);
			}
			if(_butWentOut!=null && _butDidNotGoOut!=null) {
				_butWentOut.Visible=isShown;
				_butDidNotGoOut.Visible=isShown;
				_butWentOut.Enabled=comboClaimStatus.Enabled;//as Send Later: a window that changes nothing
				_butDidNotGoOut.Enabled=comboClaimStatus.Enabled;
			}
		}

		///<summary>What was typed in the window stays when the claim itself was not changed by the answer (it did not go out: it waits as before).</summary>
		private void LegacySend_Settle(bool isSent) {
			using(Reads_BeginSaves()) {
				if(!LegacySendL.Settle(new List<long> { _claim.ClaimNum },isSent)) {
					LegacySend_RequestRead();
					return;
				}
			}
			Claim? claim=Claims.GetClaim(_claim.ClaimNum);
			if(claim==null || claim.ClaimStatus!=_claim.ClaimStatus || claim.SecDateTEdit!=_claim.SecDateTEdit) {
				ReadClaimAgain();
			}
			LegacySend_RequestRead();
		}
	}
}
