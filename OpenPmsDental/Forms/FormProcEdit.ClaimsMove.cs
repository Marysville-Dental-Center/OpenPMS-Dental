// CLAIMS-MOVE-8 (docs/specs/claims-move-program.md, sections 4.1 and 7): Edit Procedure's estimates with the claims area served by the OpenPMS API.
// While the window is open its procedure is not saved, so the estimates it shows are the API's preview (previewClaimEstimates, saveToDb false),
// and the close's recompute (recomputeClaimEstimates) saves them after the procedure is saved, as the program's close does. The window's own
// writes of estimate rows go through saveClaimProc and deleteClaimProc.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormProcEdit {
		///<summary>Whether the claims area is served now. The API owning the area and not answering counts as served: nothing is written directly.
		///</summary>
		private static bool IsClaimsAreaServedNow() {
			try {
				return OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException) {
				return true;
			}
		}

		///<summary>saveToDb for the estimates computed while the window is open (the typed fee, the code change, Do Not Bill to Ins, the fee put
		///back at save): the program saves them at once; with the claims area served they are the API's preview, saved by the close's recompute.
		///</summary>
		private static bool IsEstimateSavedWhileOpen() {
			return !IsClaimsAreaServedNow();
		}

		///<summary>An estimate row the window changed, through saveClaimProc; a row the preview made (ClaimProcNum 0) is only in the window's list
		///until the close's recompute. A refusal is shown in the API's words.</summary>
		private void SaveClaimProcRouted(ClaimProc claimProc) {
			if(claimProc.ClaimProcNum==0) {
				return;
			}
			if(!ClaimsEditRouted.SaveClaimProc(claimProc,out string errorText)) {
				MessageBox.Show(this,errorText);
			}
		}

		///<summary>An estimate row deleted through deleteClaimProc (one the preview made is only taken from the list). A refusal is logged: the close
		///of a new procedure goes on, as the program's does.</summary>
		private static void DeleteClaimProcRouted(ClaimProc claimProc) {
			if(claimProc.ClaimProcNum==0) {
				return;
			}
			ClaimsEditRouted.DeleteClaimProc(claimProc,out _);
		}
	}
}
