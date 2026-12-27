// LEGACY-SEND, slice LS-6 (docs/specs/legacy-claims-sending.md, sections 6.5 and 8.3): the messages and the waiting around the claims that the program is sending or that may have gone, the same in Insurance
// Claims, Edit Claim and wherever a claim is printed. What is said and what follows is decided in LegacyOpenSends and LegacySettler. Nothing of it runs at a practice whose claims the program or the API
// sends alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public static class LegacySendL {
		///<summary>The open claims as they are now, read beside the progress window. Null when the user stopped, or, after textNotAnswering or the API's words, when they could not be read.</summary>
		private static Dictionary<long,LegacyOpenClaim>? ReadNow(string textNotAnswering) {
			Dictionary<long,LegacyOpenClaim>? dictOpen=null;
			try {
				if(!ClaimL.RunWaiting(Lan.g("Eclaims",LegacyOpenSends.TextWaitReading),true,null,() => dictOpen=LegacyOpenSends.Read(isBackground:false))) {
					return null;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: the open sends were not read: "+ex.ToLogLine());
				MessageBox.Show(ex is ApiUnavailableException ? ex.GetNoAnswerText(Lan.g("Eclaims",textNotAnswering)) : ClaimsAreaRouted.GetUserText(ex));
				return null;
			}
			LegacySendRecovery.ShowLeft(x => MessageBox.Show(x));
			return dictOpen;
		}

		///<summary>Before claims are sent or printed: false, after saying which and why, when one of them is being sent or may have gone. A print puts the paper out before the OpenPMS API can refuse it.
		///listClaimNumsStopped: those claims. isOthersStay: the window keeps the others selected.</summary>
		public static bool CanSendOrPrint(List<long> listClaimNums,out List<long> listClaimNumsStopped,bool isOthersStay=false) {
			listClaimNumsStopped=new List<long>();
			if(listClaimNums.Count==0) {
				return true;
			}
			try {
				if(!ApiClaims.IsProgramSendingForApi()) {
					return true;
				}
			}
			catch(ApiAreaUnavailableException ex) {//the setting could not be read: nothing is sent or printed the old way (LS-4)
				MessageBox.Show(ex.Message);
				return false;
			}
			Dictionary<long,LegacyOpenClaim>? dictOpen=ReadNow(LegacyOpenSends.TextNotAnswering);
			if(dictOpen==null) {
				return false;
			}
			return !IsAnyStopped(dictOpen,listClaimNums,out listClaimNumsStopped,isOthersStay);
		}

		///<summary>CanSendOrPrint with what the window shows already.</summary>
		public static bool IsAnyStopped(IReadOnlyDictionary<long,LegacyOpenClaim> dictOpen,List<long> listClaimNums,out List<long> listClaimNumsStopped,bool isOthersStay) {
			List<LegacyOpenClaim> listStopped=dictOpen.Values.Where(x => listClaimNums.Contains(x.ClaimNum)).ToList();
			listClaimNumsStopped=listStopped.Select(x => x.ClaimNum).ToList();
			if(listStopped.Count==0) {
				return false;
			}
			MessageBox.Show(LegacyOpenSends.GetStoppedText(listStopped,DateTime.Today,isOthersStay && listStopped.Count<listClaimNums.Count),"",MessageBoxButtons.OK,MessageBoxIcon.Warning);
			return true;
		}

		///<summary>It Went Out, and It Did Not Go Out. True when the claims have to be shown anew.</summary>
		public static bool Settle(List<long> listClaimNums,bool isSent) {
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return false;
			}
			Dictionary<long,LegacyOpenClaim>? dictOpen=ReadNow(LegacyOpenSends.TextNotAnsweringSettle);
			if(dictOpen==null) {
				return false;
			}
			string title=Lan.g("Eclaims",isSent ? LegacyOpenSends.TextWentOut : LegacyOpenSends.TextDidNotGoOut);
			LegacySettler legacySettler=LegacySettler.ForThisComputer(x => MessageBox.Show(x,title),
				x => MessageBox.Show(x,title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes,
				x => {
					DialogResult dialogResult=MessageBox.Show(x,title,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3);
					return dialogResult==DialogResult.Yes ? true : dialogResult==DialogResult.No ? false : (bool?)null;
				},
				(text,action) => ClaimL.RunWaiting(text,false,null,action));
			return legacySettler.Settle(dictOpen,listClaimNums,isSent,DateTime.Today);
		}

		///<summary>For a window that shows the open claims: read again on the API's events while the window is open, and whenever the connection to them is made
		///anew, since an event can be lost when the API restarts. Empty without the API's events (each read then follows the window's own).</summary>
		public static List<ApiEventSubscription> Subscribe(Action actionRequestRead,Action<Action> actionInvoke) {
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			return apiEventStream==null ? new List<ApiEventSubscription>()
				: LegacyOpenSends.ListEventTypes.Select(x => apiEventStream.Subscribe(x,y => actionRequestRead(),actionRequestRead,actionInvoke,isRereadOnConnect:true)).ToList();
		}
	}
}
