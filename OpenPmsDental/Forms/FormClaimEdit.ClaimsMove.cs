// CLAIMS-MOVE (docs/specs/claims-move-program.md, sections 4.2 and 4.3): Edit Claim's writes with the claims area served by the OpenPMS API.
// CLAIMS-MOVE-4: Cancel of a claim the window made calls cancelNewClaim (its ETag read with getClaim), which writes the security log, deletes the
// claim as the program's Delete does, and removes its blue book rows and its snapshots as the program's close does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		///<summary>CLAIMS-MOVE-5: set while Resend's send runs: true for a replacement, false for the original again; null for a plain Send.</summary>
		private bool? _isResendReplacement;

		///<summary>CLAIMS-MOVE-5: Resend's send with the claims area served: resendClaim (its ETag read with getClaim) sets the correction type or the
		///dates resent and sends the claim as sendClaims does. False for a plain Send or the area not served (Eclaims.SendBatch runs, routed itself).
		///A refusal is shown in the API's words.</summary>
		private bool ResendClaimRouted() {
			if(_isResendReplacement==null) {
				return false;
			}
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
				ApiClaims.ResendClaim(_claim.ClaimNum,_isResendReplacement.Value);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: resendClaim for claim "+_claim.ClaimNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsSendRouted.GetRefusalText(ex));
			}
			return true;
		}

		///<summary>Cancel of a new claim, after the program's checks of the close: with the claims area served, cancelNewClaim takes the claim back.
		///Returns false when the area is not served (the program's own code runs). A refusal is shown in the API's words; one for a payment entered
		///keeps the window open, as the program's check does, and any other closes it with the claim left as it is.</summary>
		private bool CancelNewClaimRouted(CancelEventArgs e) {
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
				ApiClaims.CancelNewClaim(_claim.ClaimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: cancelNewClaim for claim "+_claim.ClaimNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
				if(ex.Code=="payment_entered") {
					e.Cancel=true;
				}
			}
			return true;
		}
	}
}
