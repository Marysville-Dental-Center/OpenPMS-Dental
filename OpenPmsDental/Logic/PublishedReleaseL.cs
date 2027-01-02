// RD-9 (docs/port-notes/READS-RD9.md, section 8): the published release for Help > Update and Update Setup in a program without a database: asked for under the progress window before the window shows it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class PublishedReleaseL {
		///<summary>Tests only: takes the text instead of the message box.</summary>
		public static Action<string>? ActionShowOverride;

		///<summary>True when the published release, its signature and the office's key can be shown: at once with a database. False, having said why, when the OpenPMS API doesn't say what is published.</summary>
		public static bool TryLoad(Form? owner) {
			if(TryLoad(out string error)) {
				return true;
			}
			if(ActionShowOverride!=null) {
				ActionShowOverride(error);
			}
			else {
				MessageBox.Show(owner,error);
			}
			return false;
		}

		///<summary>For a caller that says itself why not.</summary>
		public static bool TryLoad(out string error) {
			error="";
			if(!ReleaseFromApi.IsOn) {
				return true;
			}
			string errorOfLoad="";
			ProgressWin progressWin=new ProgressWin { ShowCancelButton=false };
			progressWin.ActionMain=() => {
				try {
					ReleaseFromApi.Load();
				}
				catch(IOException ex) {
					errorOfLoad=ex.Message;
				}
			};
			progressWin.ShowDialog();
			error=errorOfLoad;
			return error=="";
		}
	}
}
