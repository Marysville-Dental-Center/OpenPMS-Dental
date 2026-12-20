// The gallery of IMG-CAMBUTTON (docs/specs/imaging-camera-button.md): Setup > Preferences > Imaging - General with "Camera button opens" and
// "Photo mount layout" filled as the page fills them (FitGallery runs no Load and has no database): state "cambutton-quick" the default (the
// layout list disabled), state "cambutton-mount" a particular photo mount layout picked. Made-up layout names. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Windows.Forms;

namespace UiRefreshTests {
	public static class CameraButtonGallery {
		public const string WINDOW="OpenPmsDental.UserControlImagingGeneral";
		public const string STATE_QUICK="cambutton-quick";
		public const string STATE_MOUNT="cambutton-mount";

		public static void Prepare(Control root,string window,string state) {
			if(window!=WINDOW || (state!=STATE_QUICK && state!=STATE_MOUNT)) {
				return;
			}
			OpenPmsDental.UI.ComboBox? comboOpens=FinalSweep.Walk(root).OfType<OpenPmsDental.UI.ComboBox>().FirstOrDefault(x => x.Name=="comboCameraButtonOpens");
			OpenPmsDental.UI.ComboBox? comboMountDef=FinalSweep.Walk(root).OfType<OpenPmsDental.UI.ComboBox>()
				.FirstOrDefault(x => x.Name=="comboCameraButtonMountDef");
			if(comboOpens==null || comboMountDef==null) {
				return;
			}
			comboOpens.Items.Clear();
			comboOpens.Items.Add("Quick photos");
			comboOpens.Items.Add("The last session used");
			comboOpens.Items.Add("A particular photo mount");
			comboMountDef.Items.Clear();
			foreach(string name in new[] { "Intraoral 5","Ortho 8 records","Before and after" }) {
				comboMountDef.Items.Add(name);
			}
			bool isMount=state==STATE_MOUNT;
			comboOpens.SelectedIndex=isMount ? 2 : 0;
			comboMountDef.SelectedIndex=isMount ? 1 : -1;
			comboMountDef.Enabled=isMount;
		}
	}
}
