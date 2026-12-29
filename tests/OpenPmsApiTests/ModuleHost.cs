// READS-IMAGES: a window of the program around one module, which gives the module its scale and lays it out as the main window does. In a plain Form the program's layout does not run, so a control that is
// added past LayoutManager is not noticed there.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	internal sealed class ModuleHost:FormODBase {
		public ModuleHost(UserControl module) {
			Text="Open PMS - Dental";
			ClientSize=new Size(1500,900);
			InitializeLayoutManager();
			LayoutManager.AddUnscaled(module,this);
		}
	}
}
