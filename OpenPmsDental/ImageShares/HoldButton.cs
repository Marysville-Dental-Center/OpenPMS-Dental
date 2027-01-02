// A button that goes on while it is held: for turning and zooming in small steps.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;

namespace OpenPmsDental.ImageShares {
	internal static class HoldButton {
		private const int WaitFirst=350;
		private const int WaitNext=45;

		///<summary>actionStep: one step; once for a click or a key, again and again while the mouse holds it. actionEnd: it was let go.</summary>
		public static void Attach(Button button,Action actionStep,Action actionEnd) {
			Timer timer=new Timer();
			bool isByMouse=false;
			timer.Tick+=(sender,e) => {
				timer.Interval=WaitNext;
				actionStep();
			};
			void Stop() {
				if(timer.Enabled) {
					timer.Stop();
					actionEnd();
				}
			}
			button.MouseDown+=(sender,e) => {
				if(e.Button!=MouseButtons.Left) {
					return;
				}
				isByMouse=true;
				actionStep();
				timer.Interval=WaitFirst;
				timer.Start();
			};
			button.MouseUp+=(sender,e) => Stop();
			button.MouseCaptureChanged+=(sender,e) => Stop();
			button.Click+=(sender,e) => {//after MouseDown this click was done already; from the keyboard it was not
				if(!isByMouse) {
					actionStep();
					actionEnd();
				}
				isByMouse=false;
			};
			button.Disposed+=(sender,e) => timer.Dispose();
		}
	}
}
