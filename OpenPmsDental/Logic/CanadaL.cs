// The requests to Canadian networks that the OpenPMS API has nothing for yet (docs/port-notes/PLAIN-READS.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class CanadaL {
		public const string TextNotAvailable="Outstanding transactions and reconciliations of Canadian networks aren't available through the OpenPMS API yet.";
		public const string TextAttachmentsNotAvailable="Attachments cannot be sent to Canadian networks through the OpenPMS API yet.";
		public const string TextEligibilityNotAvailable="Eligibility cannot be asked of Canadian carriers through the OpenPMS API yet.";

		///<summary>Whether these requests can be made. False, having said so, while the program reads the claims through the API: each request reads and writes the transactions in the database.</summary>
		public static bool IsRequestAvailable(IWin32Window owner,string text=TextNotAvailable) {
			if(!ApiRouting.IsReadInThisBuild(ApiArea.Claims)) {
				return true;
			}
			MsgBox.Show(owner,text);
			return false;
		}
	}
}
