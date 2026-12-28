// What the Email Inbox and Edit Email share when a message is saved through the OpenPMS API: a refusal, or no answer, is told, and the window goes on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class EmailSaveL {
		///<summary>Tests only: takes the text instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }

		///<summary>False when the API refused it or did not answer; its message was shown then.</summary>
		public static bool TrySave(Form form,Action actionSave) {
			try {
				actionSave();
				return true;
			}
			catch(ApiException ex) {
				form.Cursor=Cursors.Default;
				if(ActionShowOverride!=null) {
					ActionShowOverride(ex.Message);
				}
				else {
					MessageBox.Show(form,ex.Message);
				}
				return false;
			}
		}
	}
}
