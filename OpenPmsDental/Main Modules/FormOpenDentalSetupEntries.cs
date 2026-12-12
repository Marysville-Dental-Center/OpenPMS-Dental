// UI-ORG-1 (docs/specs/ui-organization.md, 4.5 and 4.7, rule U2; owner, 2026-12-02): setup reached only from daily work also gets its place in the
// Setup menu, the daily window's entry staying as its shortcut. Setup > Manage > Inventory opens inventory tracking's setup (with the default
// materials of procedure codes, #20 and #21); Setup > Imaging > Camera opens this computer's camera settings (#31) over a live picture: a camera
// session for the settings alone, in an ordinary standalone window, which saves nothing to a patient.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>The camera setup window, while it is open (one at a time: one program at a time can use the camera).</summary>
		private Form _formCameraSetup;

		///<summary>Setup > Manage > Inventory: tracking on or off, the expiring alert's days, and the default materials of procedure codes. Setup.</summary>
		private void menuItemInventorySetup_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormInventorySetup formInventorySetup=new FormInventorySetup();
			formInventorySetup.ShowDialog();
		}

		///<summary>Setup > Imaging > Camera: the camera settings of this computer, as the camera session's Camera settings opens them, with the camera
		///started for the live picture. Setup, as the camera settings need. The Imaging module's camera session ends first.</summary>
		private void menuItemImagingCamera_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			if(_formCameraSetup!=null && !_formCameraSetup.IsDisposed) {
				_formCameraSetup.Activate();
				return;
			}
			controlImages?.EndCameraSession();
			Form form=new Form();
			form.FormBorderStyle=FormBorderStyle.Sizable;
			form.StartPosition=FormStartPosition.Manual;
			Rectangle rectangleWorking=System.Windows.Forms.Screen.FromControl(this).WorkingArea;
			form.Bounds=new Rectangle(rectangleWorking.X+rectangleWorking.Width/8,rectangleWorking.Y+rectangleWorking.Height/8,
				rectangleWorking.Width*3/4,rectangleWorking.Height*3/4);
			form.ShowInTaskbar=true;
			form.Text=Lan.g(this,"Camera Setup");
			ControlCameraSession controlCameraSession=new ControlCameraSession(new ImagingCapture.Photo.OdPhotoStore(),x => LayoutManager.Scale(x));
			controlCameraSession.Dock=DockStyle.Fill;
			controlCameraSession.StartSetup();
			controlCameraSession.EventEnded+=(senderSession,eEnded) => {
				if(!form.IsDisposed) {
					form.BeginInvoke((Action)form.Close);//Esc or End: the window closes with the session
				}
			};
			form.FormClosed+=(senderForm,eClosed) => {
				controlCameraSession.End();//releases the camera; nothing to save
				controlCameraSession.Dispose();
				if(_formCameraSetup==form) {
					_formCameraSetup=null;
				}
			};
			form.Shown+=(senderForm,eShown) => {
				controlCameraSession.OpenCamera();
				form.BeginInvoke((Action)controlCameraSession.OpenSettingsForSetup);
			};
			form.Controls.Add(controlCameraSession);
			CodeBase.UiPlainWindow.Attach(form);//DASH-THEME: the look and title bar of the program's windows (docs/specs/dash-theme.md)
			_formCameraSetup=form;
			form.Show(this);
		}

		///<summary>At log off: the camera setup window closes and lets the camera go.</summary>
		private void CloseCameraSetup() {
			Form form=_formCameraSetup;
			_formCameraSetup=null;
			if(form!=null && !form.IsDisposed) {
				form.Close();
			}
		}
	}
}
