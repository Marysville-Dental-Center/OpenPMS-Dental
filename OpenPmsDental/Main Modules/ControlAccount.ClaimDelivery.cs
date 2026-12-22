// ACCT-DELIVERY (docs/specs/account-claim-delivery.md): the Account's list shows "Delivered (...)" and "Failed" for the claims sent through the
// OpenPMS API. The list fills as before; the deliveries are read off the UI thread, again on the event stream's clearinghouse.delivery.* while the
// module is shown, and the rows that differ are changed in place. The rule is AccountClaimDelivery's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public partial class ControlAccount {
		///<summary>The claims asked for, and the patient the module showed then.</summary>
		private sealed class ClaimDeliveryAsk {
			public long PatNum;
			public List<long> ListClaimNums=new List<long>();
		}

		///<summary>What was read for the patient shown, by ClaimNum: kept so that a refresh of the module does not show Sent first.</summary>
		private readonly Dictionary<long,ClaimDeliveryState> _dictClaimDeliveryStates=new Dictionary<long,ClaimDeliveryState>();
		private long _patNumClaimDelivery;
		private ApiEventRefresh<ClaimDeliveryAsk,Dictionary<long,ClaimDeliveryState>>? _apiEventRefreshClaimDelivery;
		private ApiEventSubscription? _apiEventSubscriptionClaimDelivery;
		///<summary>The stream subscribed to: a sign-in has its own.</summary>
		private ApiEventStream? _apiEventStreamClaimDelivery;

		///<summary>FillMain, before the rows: what was read for another patient is dropped.</summary>
		private void ClaimDelivery_StartFill() {
			long patNum=_patient?.PatNum??0;
			if(patNum!=_patNumClaimDelivery) {
				_dictClaimDeliveryStates.Clear();
				_patNumClaimDelivery=patNum;
			}
		}

		///<summary>The Description cell of a row of the account table. The table keeps its own text: statements are made from such a table.</summary>
		private string ClaimDelivery_GetDescription(DataRow dataRow) {
			string description=dataRow["description"].ToString()??"";
			long claimNum=AccountClaimDelivery.GetClaimNum(dataRow);
			if(claimNum==0 || !_dictClaimDeliveryStates.TryGetValue(claimNum,out ClaimDeliveryState? claimDeliveryState)) {
				return description;
			}
			return AccountClaimDelivery.GetDescription(description,claimDeliveryState,x => Lans.g("ContrAccount",x),x => Lans.g("FormClaimEdit",x));
		}

		///<summary>FillMain, after the rows, and on an event: the deliveries of the claims shown are read. Nothing without an OpenPMS API address, or
		///for a user with neither Claim Send nor Claim View.</summary>
		private void ClaimDelivery_Request() {
			if(IsDisposed || !IsHandleCreated || _patient==null || _dataSetMain==null || !OpenPmsApiClaimsToSend.IsShown() || Security.CurUser==null) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend,true) && !Security.IsAuthorized(EnumPermType.ClaimView,true)) {
				_dictClaimDeliveryStates.Clear();//another user may have signed in
				return;
			}
			ClaimDelivery_Subscribe();
			List<long> listClaimNums=AccountClaimDelivery.GetClaimNums(_dataSetMain.Tables["account"]!,x => Lans.g("ContrAccount",x));
			if(listClaimNums.Count==0) {
				return;
			}
			_apiEventRefreshClaimDelivery??=new ApiEventRefresh<ClaimDeliveryAsk,Dictionary<long,ClaimDeliveryState>>("Account module's claim deliveries",
				x => AccountClaimDelivery.ReadStates(OpenPmsApiClaimsToSend.CreateClient(),x.ListClaimNums,true,OpenPmsApiClaimDelivery.GetHistoryForClaims,
					OpenPmsApiClaimDelivery.GetCommBridgeFromCache),
				ClaimDelivery_Apply,x => BeginInvoke(x));
			_apiEventRefreshClaimDelivery.Request(new ClaimDeliveryAsk { PatNum=_patient.PatNum,ListClaimNums=listClaimNums });
		}

		///<summary>Once for each sign-in's event stream.</summary>
		private void ClaimDelivery_Subscribe() {
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			if(apiEventStream==null || ReferenceEquals(apiEventStream,_apiEventStreamClaimDelivery)) {
				return;
			}
			if(_apiEventStreamClaimDelivery==null) {
				Disposed+=(sender,e) => ClaimDelivery_End();
			}
			_apiEventSubscriptionClaimDelivery?.Dispose();
			_apiEventStreamClaimDelivery=apiEventStream;
			_apiEventSubscriptionClaimDelivery=apiEventStream.Subscribe(OpenPmsApiClearinghouseEvents.PatternDeliveries,x => ClaimDelivery_RequestAgain(),
				ClaimDelivery_RequestAgain,x => BeginInvoke(x));
		}

		///<summary>An event (or a reset of the stream): read again while the module is on the screen; it reads when it is shown again otherwise.</summary>
		private void ClaimDelivery_RequestAgain() {
			if(!IsDisposed && Visible) {
				ClaimDelivery_Request();
			}
		}

		///<summary>On the UI thread: what was read is kept and the rows that now say something else are changed, with the selection and the scroll
		///position as they were. An answer for another patient is dropped.</summary>
		private void ClaimDelivery_Apply(ClaimDeliveryAsk claimDeliveryAsk,Dictionary<long,ClaimDeliveryState> dictStates) {
			if(IsDisposed || _patient==null || _patient.PatNum!=claimDeliveryAsk.PatNum || _patNumClaimDelivery!=claimDeliveryAsk.PatNum) {
				return;
			}
			foreach(KeyValuePair<long,ClaimDeliveryState> keyValuePair in dictStates) {
				_dictClaimDeliveryStates[keyValuePair.Key]=keyValuePair.Value;
			}
			int indexColumn=_listDisplayFieldsForMainGrid?.FindIndex(x => x.InternalName=="Description")??-1;
			DataTable? tableAccount=_dataSetMain?.Tables["account"];
			if(indexColumn<0 || tableAccount==null || tableAccount.Rows.Count!=gridAccount.ListGridRows.Count) {
				return;
			}
			List<(int index,string text)> listChanged=new List<(int index,string text)>();
			for(int i=0;i<tableAccount.Rows.Count;i++) {
				string text=ClaimDelivery_GetDescription(tableAccount.Rows[i]);
				if(gridAccount.ListGridRows[i].Cells[indexColumn].Text!=text) {
					listChanged.Add((i,text));
				}
			}
			if(listChanged.Count==0) {
				return;
			}
			int[] arraySelected=gridAccount.SelectedIndices;
			int scrollValue=gridAccount.ScrollValue;
			gridAccount.ScrollToEnd();
			bool isAtEnd=gridAccount.ScrollValue==scrollValue;//as the module opens: a longer row must not push the last one out of sight
			gridAccount.BeginUpdate();
			foreach((int index,string text) in listChanged) {
				gridAccount.ListGridRows[index].Cells[indexColumn].Text=text;
			}
			gridAccount.EndUpdate();
			gridAccount.SetSelected(arraySelected,true);
			if(isAtEnd) {
				gridAccount.ScrollToEnd();
			}
			else {
				gridAccount.ScrollValue=scrollValue;
			}
		}

		private void ClaimDelivery_End() {
			_apiEventSubscriptionClaimDelivery?.Dispose();
			_apiEventSubscriptionClaimDelivery=null;
			_apiEventRefreshClaimDelivery?.Dispose();
			_apiEventRefreshClaimDelivery=null;
		}
	}
}
