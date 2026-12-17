// CLAIMS-MOVE-6 follow-up (docs/specs/claims-move-program.md, G18): the ERA claim payment window with the claims area served by the OpenPMS API.
// The window opens on the rows previewEraClaim answered (EtransL.ImportEraClaimData); its Save is receiveEraClaim and its Split Procs
// splitEraClaim, each with the window's rows as edited (a row the preview made named by its key). The window's own checks of the grid stay here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormEtrans835ClaimPay {
		///<summary>Save through receiveEraClaim (its questions asked as the program asks them). False when refused (shown in the API's words) or a
		///question was cancelled: nothing was written and the window stays open.</summary>
		private bool SaveRouted() {
			Cursor=Cursors.WaitCursor;
			bool isReceived=ClaimsPaymentRouted.ReceiveEraClaim(EraClaimPayRouted!,ListClaimProcs,checkIncludeWOPercCoPay.Checked,ClaimsApiQuestionL.Ask,
				out string errorText);
			Cursor=Cursors.Default;
			if(!isReceived && errorText!="") {
				MessageBox.Show(this,errorText);
			}
			return isReceived;
		}

		///<summary>Split Procs through splitEraClaim. False when refused or cancelled (the refusal shown; for a preauthorization whose rows the API set
		///back to Preauth, the rows set so here too and the grid filled again, as ClaimL.ClaimIsValid leaves them). True when split: the claim's totals
		///read back as Claims.InsertSplitClaim leaves them in memory.</summary>
		private bool SplitProcsRouted(List<ClaimProc> listClaimProcsSelected) {
			long claimNumNew=ClaimsPaymentRouted.SplitEraClaim(EraClaimPayRouted!,ListClaimProcs,listClaimProcsSelected,ClaimsApiQuestionL.Ask,
				out string errorText,out bool isClaimProcsChanged);
			if(claimNumNew==0) {
				if(isClaimProcsChanged) {
					listClaimProcsSelected.ForEach(x => x.Status=ClaimProcStatus.Preauth);
					FillGridProcedures();
				}
				if(errorText!="") {
					MessageBox.Show(this,errorText);
				}
				return false;
			}
			ClaimsPaymentRouted.ReadSplitTotals(_claim);
			return true;
		}
	}
}
