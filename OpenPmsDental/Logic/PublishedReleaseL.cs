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
		public static bool TryLoad(Form owner) {
			if(!ReleaseFromApi.IsOn) {
				return true;
			}
			string error="";
			ProgressWin progressWin=new ProgressWin { ShowCancelButton=false };
			progressWin.ActionMain=() => {
				try {
					ReleaseFromApi.Load();
				}
				catch(IOException ex) {
					error=ex.Message;
				}
			};
			progressWin.ShowDialog();
			if(error=="") {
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
	}
}
