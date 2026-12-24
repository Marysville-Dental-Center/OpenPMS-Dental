// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, section 7): what the ledger's windows share when their saves go through the OpenPMS API: a refusal shown, with the window left open, and a question
// the API asks that the window did not.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class LedgerL {
		///<summary>Runs a save or a delete through the API. A refusal is shown and false is returned: the window stays open, and the same button sends the same save again.</summary>
		public static bool TrySave(IWin32Window? owner,Action actionSave) {
			try {
				Cursor.Current=Cursors.WaitCursor;
				actionSave();
				return true;
			}
			catch(ApiException ex) {
				ShowRefusal(owner,ex);
				return false;
			}
			finally {
				Cursor.Current=Cursors.Default;
			}
		}

		///<summary>Shows a refusal; nothing for a save the user stopped.</summary>
		public static void ShowRefusal(IWin32Window? owner,ApiException apiException) {
			if(apiException is ApiConfirmDeclinedException) {
				return;
			}
			string text=LedgerCalls.GetUserText(apiException);
			if(text!="") {
				MessageBox.Show(owner,text);
			}
		}

		///<summary>A question of the API that the window has not asked, for example because someone else changed the account while it was open: in the program's words, OK or Cancel; Yes and No, or a
		///list, where the API offers them. Null to stop.</summary>
		public static string? Ask(ApiQuestion apiQuestion) {
			string title=apiQuestion.Code==AdjustmentSaves.CodeOverpaidProcedure || apiQuestion.Code==AdjustmentSaves.CodeOverpaidProcedures
				? Lan.g("FormAdjust","Overpaid Procedure Warning") : "";
			if(apiQuestion.Choices.Count==2 && apiQuestion.Choices[0].value==LedgerCalls.Yes) {//a No goes back, as Cancel
				return MessageBox.Show(apiQuestion.Text,title,MessageBoxButtons.OKCancel)==DialogResult.OK ? LedgerCalls.Yes : null;
			}
			return ClaimsApiQuestionL.Ask(apiQuestion);
		}

		///<summary>What Edit Payment Plan Charge left: the charge changed or deleted. False when it was refused, which is shown.</summary>
		public static bool TrySavePayPlanCharge(IWin32Window? owner,PayPlanCharge payPlanCharge,PayPlanCharge payPlanChargeOld,bool isDeleted) {
			int countNotDeleted=0;
			if(!TrySave(owner,() => {
				if(isDeleted) {
					countNotDeleted=PayPlanSaves.DeleteCharges(new List<PayPlanCharge> { payPlanCharge }).Count;
				}
				else {
					PayPlanSaves.UpdateCharge(payPlanCharge,payPlanChargeOld);
				}
			})) {
				return false;
			}
			if(countNotDeleted>0) {//paid since the window opened
				MessageBox.Show(owner,Lan.g("FormPayPlanChargeEdit","Cannot delete charges with payments attached."));
			}
			return countNotDeleted==0;
		}

		///<summary>When a window closes without saving: a save that got no answer may have been done. True when staff close it all the same, or there is none.</summary>
		public static bool IsCloseConfirmed(IWin32Window? owner,object saved) {
			return !LedgerCalls.IsUnfinished(saved) || MessageBox.Show(owner,Lan.g("Ledger","The last save got no answer from the OpenPMS API, so it may have been done, or done in part. Press Save again to "
				+"find out: nothing is saved twice. Close the window all the same?"),"",MessageBoxButtons.YesNo)==DialogResult.Yes;
		}
	}
}
