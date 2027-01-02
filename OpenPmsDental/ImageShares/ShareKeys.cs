// Enter in the windows that share something with a patient: it presses a button that has the focus, and nothing else. Who types a title or words for the patient and ends with Enter has shared nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;

namespace OpenPmsDental.ImageShares {
	internal static class ShareKeys {
		///<summary>For ProcessDialogKey: true when the key goes no further. The Share button is the window's AcceptButton for its look.</summary>
		public static bool IsEnterBesideAButton(ContainerControl containerControl,Keys keyData) {
			if((keyData & Keys.KeyCode)!=Keys.Enter) {
				return false;
			}
			Control? control=containerControl.ActiveControl;
			while(control is ContainerControl containerControlChild && containerControlChild.ActiveControl!=null) {
				control=containerControlChild.ActiveControl;
			}
			return !(control is IButtonControl);
		}
	}
}
