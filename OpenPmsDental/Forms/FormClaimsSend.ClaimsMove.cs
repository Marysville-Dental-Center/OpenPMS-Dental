// CLAIMS-MOVE-5 (docs/specs/claims-move-program.md, sections 4.4 and 6): Send Claims with the claims area served by the OpenPMS API: the claims are
// checked by validateClaims (the program's own checks, for the 837 the API makes), and a claim with no procedures is deleted by
// deleteClaimWithProcedures (its ETag read with getClaim), which writes the security log. Sending, printing and Undo are routed where the
// program writes them (ClaimsSendRouted).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Claim=OpenPmsDentalBusiness.Claim;

namespace OpenPmsDental {
	public partial class FormClaimsSend {
		///<summary>With the claims sent by the API, validateClaims' findings on the queue items (ClaimsSendRouted.ApplyValidations); true then, and the
		///program's own checks are skipped. False when the program sends (LEGACY-SEND: also while the API keeps the claims, unless it makes the files that the program sends). A refusal is shown and
		///leaves the items unvalidated. isOnlineCheckLeft: the program sends, and the online check of its connection (XConnect) is still to be made.</summary>
		private bool ValidateClaimsRouted(List<ClaimSendQueueItem> listClaimSendQueueItems,out bool isOnlineCheckLeft) {
			isOnlineCheckLeft=false;
			try {
				bool isSentByProgram=false;
				if(!ApiClaims.IsSendingTheApis()) {
					isSentByProgram=true;
					if(!ApiClaims.IsMakingTheFiles()) {
						return false;
					}
				}
				ClaimsSendRouted.ApplyValidations(listClaimSendQueueItems,ApiClaims.ValidateClaims(listClaimSendQueueItems.Select(x => x.ClaimNum).ToList()));
				isOnlineCheckLeft=isSentByProgram;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: validateClaims refused: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
			}
			return true;
		}

		///<summary>The Delete Claim menu item for a claim with no procedures, after the window's checks and the preauthorization's EOBs: with the claims
		///area served, deleteClaimWithProcedures deletes it and writes the security log. False when not served (the program's own code runs).</summary>
		private bool DeleteClaimRouted(Claim claim) {
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
				ApiClaims.DeleteClaimWithProcedures(claim.ClaimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: deleteClaimWithProcedures for claim "+claim.ClaimNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
			}
			return true;
		}

		///<summary>CLAIMS-MOVE-12 (F11): Undo with the claims area served: every selected transaction in one undoClaimSends call (ClaimsSendRouted.Undo),
		///a refusal (or the API not answering) shown in the API's words. False when not served (the program's own Undo runs).</summary>
		private bool UndoRouted(List<long> listEtransNums) {
			try {
				if(!ApiClaims.IsClaimsAreaServed()) {
					return false;
				}
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return true;
			}
			if(!ClaimsSendRouted.Undo(listEtransNums,out string errorText)) {
				MessageBox.Show(this,errorText);
			}
			return true;
		}
	}
}
