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
