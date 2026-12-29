// LEGACY-SEND, slice LS-6 (docs/specs/legacy-claims-sending.md, section 8.3): Insurance Claims while the OpenPMS API keeps the claims and the program sends them: a claim that is being sent, or that may have
// gone, says so in Missing Info, is left out of a send and a print, and has It Went Out and It Did Not Go Out in its right-click menu. Read off the UI thread with each reading of the list and on the API's
// events. At any other practice nothing is added or asked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public partial class FormClaimsSend {
		private Dictionary<long,LegacyOpenClaim> _dictLegacyOpen=new Dictionary<long,LegacyOpenClaim>();
		///<summary>Read while a send or a message was open: shown when the window is active again.</summary>
		private Dictionary<long,LegacyOpenClaim>? _dictLegacyOpenPending;
		private ApiEventRefresh<long,Dictionary<long,LegacyOpenClaim>>? _apiEventRefreshLegacySends;
		private List<ApiEventSubscription> _listApiEventSubscriptionsLegacySends=new List<ApiEventSubscription>();
		private ToolStripMenuItem? _menuItemWentOut;
		private ToolStripMenuItem? _menuItemDidNotGoOut;

		///<summary>Load, before the menu's Delete Claim: the two items.</summary>
		private void LegacySends_AddMenuItems() {
			if(!LegacyOpenSends.IsUsed()) {
				return;
			}
			_menuItemWentOut=new ToolStripMenuItem(Lan.g("Eclaims",LegacyOpenSends.TextWentOut),null,(sender,e) => LegacySends_Settle(isSent:true)) { Name="menuItemWentOut" };
			_menuItemDidNotGoOut=new ToolStripMenuItem(Lan.g("Eclaims",LegacyOpenSends.TextDidNotGoOut),null,(sender,e) => LegacySends_Settle(isSent:false)) { Name="menuItemDidNotGoOut" };
			contextMenuStatus.Items.Add(_menuItemWentOut);
			contextMenuStatus.Items.Add(_menuItemDidNotGoOut);
		}

		///<summary>The end of Load. Read through the API, the list says which are open.</summary>
		private void LegacySends_Init() {
			if(IsReadThroughApi || !LegacyOpenSends.IsUsed()) {
				return;
			}
			_apiEventRefreshLegacySends=new ApiEventRefresh<long,Dictionary<long,LegacyOpenClaim>>("Insurance Claims' open sends",x => LegacyOpenSends.ReadInBackground(),
				(x,dictOpen) => LegacySends_Show(dictOpen),x => BeginInvoke(x));
			_listApiEventSubscriptionsLegacySends=LegacySendL.Subscribe(LegacySends_RequestRead,x => BeginInvoke(x));
			Activated+=(sender,e) => {
				if(_dictLegacyOpenPending!=null) {
					LegacySends_Show(_dictLegacyOpenPending);
				}
			};
			FormClosed+=(sender,e) => {
				_listApiEventSubscriptionsLegacySends.ForEach(x => x.Dispose());
				_listApiEventSubscriptionsLegacySends.Clear();
				_apiEventRefreshLegacySends?.Dispose();
				_apiEventRefreshLegacySends=null;
			};
			LegacySends_RequestRead();
		}

		private void LegacySends_RequestRead() {
			_apiEventRefreshLegacySends?.Request(0);
		}

		///<summary>On the UI thread. The list is read again with it: a claim that is no longer open may be sent by now.</summary>
		private void LegacySends_Show(Dictionary<long,LegacyOpenClaim> dictOpen) {
			if(IsDisposed) {
				return;
			}
			_dictLegacyOpenPending=null;
			if(LegacyOpenSends.IsSame(_dictLegacyOpen,dictOpen)) {
				return;
			}
			if(!CanFocus) {//a message or another window is open over this one, perhaps of a send that is still going through the rows
				_dictLegacyOpenPending=dictOpen;
				return;
			}
			_dictLegacyOpen=dictOpen;
			FillGrid(true);
		}

		private bool LegacySends_IsOpen(long claimNum) {
			return _dictLegacyOpen.ContainsKey(claimNum);
		}

		///<summary>The Warnings and Missing Info cells of a row; those given for a claim that is not open.</summary>
		private (string warnings,string missingInfo) LegacySends_GetCells(long claimNum,string? warnings,string? missingInfo) {
			return _dictLegacyOpen.TryGetValue(claimNum,out LegacyOpenClaim? legacyOpenClaim)
				? (UnconfirmedSends.RemoveWarning(warnings),LegacyOpenSends.GetStateText(legacyOpenClaim,DateTime.Today)) : (warnings??"",missingInfo??"");
		}

		///<summary>Send E-Claims with rows selected by hand: false, after saying which, when one of them is open. The others stay selected.</summary>
		private bool LegacySends_CanSendSelected() {
			List<long> listClaimNums=gridMain.SelectedTags<ClaimSendQueueItem>().Select(x => x.ClaimNum).ToList();
			if(!LegacySendL.IsAnyStopped(_dictLegacyOpen,listClaimNums,out List<long> listClaimNumsStopped,isOthersStay:true)) {
				return true;
			}
			SelectClaims(listClaimNums.Except(listClaimNumsStopped).ToList());
			return false;
		}

		///<summary>The right-click menu: only when every selected claim is open, so that it is clear which ones the answer is about.</summary>
		private void LegacySends_MenuPopup() {
			if(_menuItemWentOut==null || _menuItemDidNotGoOut==null) {
				return;
			}
			List<ClaimSendQueueItem> listSelected=gridMain.SelectedTags<ClaimSendQueueItem>();
			bool isShown=listSelected.Count>0 && listSelected.TrueForAll(x => LegacySends_IsOpen(x.ClaimNum));
			_menuItemWentOut.Visible=isShown;
			_menuItemDidNotGoOut.Visible=isShown;
		}

		private void LegacySends_Settle(bool isSent) {
			if(!LegacySendL.Settle(gridMain.SelectedTags<ClaimSendQueueItem>().Select(x => x.ClaimNum).ToList(),isSent)) {
				return;
			}
			FillGrid(true);
			FillHistory();
		}
	}
}
