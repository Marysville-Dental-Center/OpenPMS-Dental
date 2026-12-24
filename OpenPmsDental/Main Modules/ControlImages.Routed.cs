// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.7): the images module, when a drawing could not be saved behind the screen: it says so, asks whether to try again, and
// shows the drawings that are stored when the user gives it up.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class ControlImages {
		private void WatchDrawings() {
			DrawingSaves.SetAsker(AskDrawing);
			DrawingSaves.Failed+=DrawingSaves_Failed;
			Disposed+=(sender,e) => {
				DrawingSaves.Failed-=DrawingSaves_Failed;
				DrawingSaves.SetAsker(null);
			};
		}

		///<summary>Comes from the thread that saves.</summary>
		private void DrawingSaves_Failed(object? sender,EventArgs e) {
			if(IsHandleCreated && !IsDisposed) {
				BeginInvoke(SettleDrawings);
			}
		}

		private void SettleDrawings() {
			if(!ImagesCalls.IsOn() || !DrawingSaves.Settle()) {
				return;
			}
			controlImageDock.ControlImageDisplay_?.ReloadDrawings();
			foreach(FormImageFloat formImageFloat in _listFormImageFloats) {
				formImageFloat.ControlImageDisplay_?.ReloadDrawings();
			}
		}

		///<summary>True to try again.</summary>
		private bool AskDrawing(ApiException apiException,bool canTryAgain) {
			string text=Lan.g(this,"The drawing could not be saved")+": "+SetupListsL.GetText(apiException);
			if(!canTryAgain) {
				MessageBox.Show(this,text);
				return false;
			}
			return MessageBox.Show(this,text+"\r\n\r\n"+Lan.g(this,"Retry saves it again. Cancel gives up what was drawn and not saved yet."),"",
				MessageBoxButtons.RetryCancel)==DialogResult.Retry;
		}
	}
}
