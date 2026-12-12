// DASH-THEME (docs/specs/dash-theme.md): the look of the program's windows for this library's own small windows, given by the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace ImagingDeviceManager.UI {
	///<summary>The capture notice and the acquisition status window (CaptureNoticeWindow, AcquireStatusWindow) take the look of the program's
	///windows (the background token, the program's buttons, its title bar) from the program: this library references none of the program's
	///projects (the 32-bit helper compiles it from its source), so the program sets ActionAttach once at start-up
	///(LayoutManagerForms.SetLooksScale: CodeBase.UiPlainWindow.Attach), as it does for the report viewer's dialogs
	///(RdlViewer.ActionAttachLook). Unset (the helper, the library's own tests), the windows keep Windows' look.</summary>
	public static class CaptureWindowLook {
		///<summary>Gives a window the program's look. Set once by the program; null elsewhere.</summary>
		public static Action<Form> ActionAttach { get; set; }

		///<summary>Called at the end of each window's constructor. A look that fails leaves the window as it is: the window still works.</summary>
		internal static void Attach(Form form) {
			Action<Form> actionAttach=ActionAttach;
			if(actionAttach==null) {
				return;
			}
			try {
				actionAttach(form);
			}
			catch(InvalidOperationException ex) {
				Trace.WriteLine("ImagingDeviceManager: the program's look was not attached to a capture window: "+ex.Message);
			}
		}
	}
}
