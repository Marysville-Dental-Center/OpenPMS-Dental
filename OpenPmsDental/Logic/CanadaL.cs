// Whether a message may go to Canada's claim networks, asked before its window opens (docs/specs/canada-claims-program.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public static class CanadaL {
		///<summary>Once, when a connection to Canada's claim networks is switched on: staff ask their network first. No claim asks.</summary>
		public static void TellWhenSwitchedOn(IWin32Window owner,Clearinghouse? clearinghouse,bool wasOn) {
			if(clearinghouse!=null && !wasOn && Canadian.IsConnection(clearinghouse.CommBridge)) {
				MessageBox.Show(owner,Lan.g("Canadian",CdaCertification.TextNotCertified));
			}
		}

		///<summary>False, having said why, when nothing may be sent: the OpenPMS API does not know Canada's claims, or the connection is not one that may send. clearinghouse: null for the one that the practice
		///uses for Canada.</summary>
		public static bool IsRequestAvailable(IWin32Window owner,Clearinghouse? clearinghouse=null) {
			string refusal=ClaimsLegacySetting.GetCanadaSendRefusal(clearinghouse??Canadian.GetCanadianClearinghouseHq(null));
			if(refusal=="") {
				return true;
			}
			MsgBox.Show(owner,refusal);
			return false;
		}
	}
}
