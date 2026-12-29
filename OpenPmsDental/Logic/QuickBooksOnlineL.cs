// READS-L1 (docs/specs/api-quickbooks-online.md): what the windows share when the OpenPMS API asks QuickBooks Online: a call behind a progress window, and the question whether a deposit is there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public static class QuickBooksOnlineL {
		///<summary>Runs the call beside the window's thread, behind a progress window. Returns the refusal, or null. It can't be cancelled: what is sent would go on.</summary>
		public static ApiException? Run(string message,Action action) {
			ApiException? apiException=null;
			ProgressWin progressWin=new ProgressWin { ShowCancelButton=false,StartingMessage=message,
				StopNotAllowedMessage=Lan.g("QuickBooksOnline","This can't be stopped: the server goes on with it. Please wait for its answer.") };
			progressWin.ActionMain=() => {
				try {
					action();
				}
				catch(ApiException ex) {//caught here: ProgressWin throws the inner exception in its place
					apiException=ex;
				}
			};
			progressWin.ShowDialog();
			return apiException;
		}

		public static void ShowRefusal(IWin32Window owner,ApiException apiException) {
			string text=QuickBooksOnlineCalls.GetText(apiException);
			if(text!="") {
				MessageBox.Show(owner,text,Lan.g("QuickBooksOnline","QuickBooks Online"));
			}
		}

		///<summary>Asks a person whether QuickBooks Online has the deposit. True or false: answered; null: nothing was said, or it is no longer in doubt.</summary>
		public static bool? Settle(IWin32Window owner,Deposit deposit) {
			QuickBooksOnlineQuestion? quickBooksOnlineQuestion=null;
			ApiException? apiException=Run(Lan.g("QuickBooksOnline","Looking in QuickBooks Online..."),() => quickBooksOnlineQuestion=QuickBooksOnlineQuestion.Read(deposit));
			if(apiException!=null) {
				ShowRefusal(owner,apiException);
				return null;
			}
			if(quickBooksOnlineQuestion==null) {
				MessageBox.Show(owner,Lan.g("QuickBooksOnline","This deposit is no longer in doubt. Close the window and open the deposit again."));
				return null;
			}
			using FormCardTransactionSettle formCardTransactionSettle=new FormCardTransactionSettle(quickBooksOnlineQuestion);
			formCardTransactionSettle.ShowDialog(owner);
			return quickBooksOnlineQuestion.IsThere;
		}
	}
}
