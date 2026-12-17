// THEMED-MSGBOX (docs/specs/themed-message-box.md, section 4): hides Windows Forms' MessageBox in the OpenPmsDentalBusiness namespace, so its calls reach
// ODMessageBox and the program's themed message box (UiMessageBox). Internal: no other project sees it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>Every MessageBox.Show in the namespace shows the program's themed box (THEMED-MSGBOX).</summary>
	internal class MessageBox : ODMessageBox {
	}
}
