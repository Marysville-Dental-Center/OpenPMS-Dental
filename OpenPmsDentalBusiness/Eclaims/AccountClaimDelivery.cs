// ACCT-DELIVERY (docs/specs/account-claim-delivery.md): the Account's list says where a claim sent through the OpenPMS API is, in Edit Claim's words:
// "Delivered (...)" or "Failed" in place of Sent, and that the last try failed on a claim Waiting to Send (the API puts a claim that needs a person
// back to Waiting to Send, where it would look like a new one). For the screen only: the words go into the grid's cell, never into AccountModules' data, which statements are made from. Kept out of
// the module so it is testable without one. The log gets claim numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class AccountClaimDelivery {
		///<summary>The words AccountModules writes for the two statuses, on the second line of a claim's description (translated as "ContrAccount").
		///</summary>
		public const string TextStatusSent="Sent";
		public const string TextStatusWaiting="Waiting to Send";
		///<summary>A failure the API tries again by itself: nobody has to act.</summary>
		public const string TextFailedRetried="Failed: tried again automatically";
		///<summary>The payer may already hold the claim: sent again unchecked, it could be there twice.</summary>
		public const string TextFailedCheckPayer="Failed: check with the payer before resending";
		///<summary>The claim may be with the payer, and is being looked for on its site.</summary>
		public const string TextLookedFor="May be with the payer: don't send it again";
		public const string TextWaitingLookedFor="Waiting to Send (may be with the payer: don't send it)";
		public const string TextWaitingCheckPayer="Waiting to Send (check with the payer first)";
		///<summary>A claim set back to Waiting to Send after its delivery failed: true whether it still waits for a person or was corrected since.</summary>
		public const string TextWaitingAfterFailure="Waiting to Send (last try failed)";
		private const string LINE_END="\r\n";

		///<summary>The claims of the account table whose delivery can change what their row says (Sent or Waiting to Send), the last rows first.
		///funcTranslateAccount: the translation AccountModules used.</summary>
		public static List<long> GetClaimNums(DataTable tableAccount,Func<string,string> funcTranslateAccount) {
			List<long> listClaimNums=new List<long>();
			for(int i=tableAccount.Rows.Count-1;i>=0;i--) {
				long claimNum=GetClaimNum(tableAccount.Rows[i]);
				if(claimNum==0 || listClaimNums.Contains(claimNum)) {
					continue;
				}
				string status=GetStatusLine(tableAccount.Rows[i]["description"].ToString()??"");
				if(status==funcTranslateAccount(TextStatusSent) || status==funcTranslateAccount(TextStatusWaiting)) {
					listClaimNums.Add(claimNum);
				}
			}
			return listClaimNums;
		}

		///<summary>The claim a row of the account table is; 0 for every other row (a claim payment has the claim's number too).</summary>
		public static long GetClaimNum(DataRow dataRow) {
			return dataRow["ClaimPaymentNum"].ToString()=="0" ? PIn.Long(dataRow["ClaimNum"].ToString()) : 0;
		}

		private static string GetStatusLine(string description) {
			string[] arrayLines=description.Split(LINE_END);
			return arrayLines.Length<2 ? "" : arrayLines[1];
		}

		///<summary>What the claim's row says: description as AccountModules wrote it, its status line changed when the claim is Sent and was delivered
		///(Edit Claim's words) or failed, or is Waiting to Send after a failure; as it is otherwise (state null: not read). A failure without its
		///reason, which Edit Claim shows with the buttons for it.</summary>
		public static string GetDescription(string description,ClaimDeliveryState? claimDeliveryState,Func<string,string> funcTranslateAccount,
			Func<string,string> funcTranslateDelivery)
		{
			if(claimDeliveryState==null) {
				return description;
			}
			string[] arrayLines=description.Split(LINE_END);
			if(arrayLines.Length<2) {
				return description;
			}
			bool isSent=arrayLines[1]==funcTranslateAccount(TextStatusSent);
			bool isWaiting=arrayLines[1]==funcTranslateAccount(TextStatusWaiting);
			if(isSent && claimDeliveryState.Kind==ClaimDeliveryKind.Delivered) {
				arrayLines[1]=OpenPmsApiClaimDelivery.GetText(claimDeliveryState,funcTranslateDelivery);
			}
			else if(isSent && claimDeliveryState.Kind==ClaimDeliveryKind.Failed) {
				arrayLines[1]=funcTranslateDelivery(claimDeliveryState.IsLookedFor ? TextLookedFor : claimDeliveryState.IsRetriedByApi ? TextFailedRetried
					: claimDeliveryState.IsMayBeWithPayer ? TextFailedCheckPayer : OpenPmsApiClaimDelivery.TextFailed);
			}
			else if(isWaiting && claimDeliveryState.Kind==ClaimDeliveryKind.Failed && !claimDeliveryState.IsRetriedByApi) {
				arrayLines[1]=funcTranslateDelivery(claimDeliveryState.IsLookedFor ? TextWaitingLookedFor : claimDeliveryState.IsMayBeWithPayer ? TextWaitingCheckPayer
					: TextWaitingAfterFailure);
			}
			else {
				return description;
			}
			return string.Join(LINE_END,arrayLines);
		}

		///<summary>Off the UI thread: the claims' newest deliveries, by ClaimNum. A claim not sent through the API is NotSentThroughApi and nothing is
		///asked for it. Read claim by claim, at most MaxClaimReads; the first one the API does not answer ends the read, and the claims not read are
		///left out, so the module keeps what it shows for them. funcGetHistory: OpenPmsApiClaimDelivery.GetHistoryForClaims but in tests.</summary>
		public static Dictionary<long,ClaimDeliveryState> ReadStates(ClearinghouseApiClient clearinghouseApiClient,List<long> listClaimNums,
			bool hasPermission,Func<List<long>,List<Etrans>> funcGetHistory,Func<long,EclaimsCommBridge?> funcCommBridge)
		{
			Dictionary<long,ClaimDeliveryState> dictStates=new Dictionary<long,ClaimDeliveryState>();
			if(!hasPermission || listClaimNums.Count==0) {
				return dictStates;
			}
			HashSet<long> hashSetClaimNumsApi=OpenPmsApiClaimDelivery.GetClaimNumsSentThroughApi(funcGetHistory(listClaimNums),funcCommBridge);
			foreach(long claimNum in listClaimNums.Where(x => !hashSetClaimNumsApi.Contains(x))) {
				dictStates[claimNum]=new ClaimDeliveryState { Kind=ClaimDeliveryKind.NotSentThroughApi };
			}
			foreach(long claimNum in listClaimNums.Where(x => hashSetClaimNumsApi.Contains(x)).Take(OpenPmsApiClaimDelivery.MaxClaimReads)) {
				ClaimDeliveryState claimDeliveryState=OpenPmsApiClaimDelivery.ReadState(clearinghouseApiClient,claimNum,hasPermission);
				if(claimDeliveryState.Kind==ClaimDeliveryKind.Unknown || claimDeliveryState.Kind==ClaimDeliveryKind.NoPermission) {
					break;
				}
				dictStates[claimNum]=claimDeliveryState;
			}
			return dictStates;
		}
	}
}
