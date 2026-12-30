// CLAIMS-MOVE-6 (docs/specs/claims-move-program.md, section 4.6): Edit Transaction's note with the claims area served by the OpenPMS API: the
// transaction's note, and its acknowledgement's (its own transaction), through updateEtransNote.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDental {
	public partial class FormEtransEdit {
		///<summary>False when the claims area is not served (the program's own writes run). True when served: isSaved says whether the notes were saved;
		///a refusal is shown in the API's words and the window stays open.</summary>
		private bool SaveNoteRouted(Etrans etrans,Etrans? etransAck,out bool isSaved) {
			isSaved=false;
			try {
				if(_noteStored!=null && ApiClaims.IsClaimsAreaServed()) {//READS-RD6
					Reads_SaveNote(etrans,_noteStored);
					if(etransAck!=null) {
						Reads_SaveNote(etransAck,_noteStoredAck!);
					}
					isSaved=true;
					return true;
				}
				if(!ClaimsEraRouted.SaveNote(etrans,isEraWindowClosed:false)) {
					return false;
				}
				if(etransAck!=null) {
					ClaimsEraRouted.SaveNote(etransAck,isEraWindowClosed:false);
				}
				isSaved=true;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIMS-MOVE: updateEtransNote for etrans "+etrans.EtransNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
			}
			return true;
		}
	}
}
