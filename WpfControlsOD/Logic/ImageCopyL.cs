// MA-ROUTE-FORMS (docs/port-notes/MA-ROUTE-FORMS.md, "What follows a save"): the copy in the Imaging module that is made after a form, a sheet or a payment plan was saved. When it fails, staff read that the
// record itself is saved, and can have the copy made again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class ImageCopyL {
		///<summary>Runs actionCopy, and again as often as the user says Yes. textSaved (translated): what is saved and what is not. actionCopy goes on with the same file, so that a copy whose answer was
		///lost is found and not doubled. funcAsk is for the tests. False: there is no copy, and the user knows.</summary>
		public static bool TrySave(string textSaved,Action actionCopy,Func<string,bool>? funcAsk=null) {
			while(true) {
				string reason;
				try {
					actionCopy();
					return true;
				}
				catch(ApiException ex) {
					ApiLog.Write("MA-ROUTE-FORMS: a copy for the Imaging module was not made: "+ex.ToLogLine());
					reason=SetupListsL.GetText(ex);
				}
				catch(Exception ex) {//whatever it is: the record is saved, so the window goes on
					ApiLog.Write("MA-ROUTE-FORMS: a copy for the Imaging module was not made: "+ex.GetType().Name);
					reason=ex.Message;
				}
				string text=textSaved+"\r\n\r\n"+reason+"\r\n\r\n"+Lans.g("ImageCopyL","Make the copy again now?");
				if(!(funcAsk!=null ? funcAsk(text) : MsgBox.Show(MsgBoxButtons.YesNo,text))) {
					return false;
				}
			}
		}
	}
}
