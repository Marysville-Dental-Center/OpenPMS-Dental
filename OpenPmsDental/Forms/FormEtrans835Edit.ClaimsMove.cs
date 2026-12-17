// CLAIMS-MOVE-6 (docs/specs/claims-move-program.md, section 4.6): the ERA window's close with the claims area served by the OpenPMS API: its note
// and what the close writes (the acknowledgement code, the ERA's summary, the security log) through updateEtransNote with EraWindowClosed.
// Matching, unmatching and deleting are routed where the program writes them (Etrans835Attaches, Claims.UpdateClaimIdentifier, EtransL.TryDeleteEra).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormEtrans835Edit {
		///<summary>False when the claims area is not served (the program's own close writes run). True when served: the close went through
		///updateEtransNote, or its refusal was shown in the API's words.</summary>
		private bool CloseRouted() {
			try {
				return ClaimsEraRouted.SaveNote(EtransCur,isEraWindowClosed:true);
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: updateEtransNote (ERA window closed) for etrans "+EtransCur.EtransNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(ClaimsAreaRouted.GetUserText(ex));
				return true;
			}
		}
	}
}
