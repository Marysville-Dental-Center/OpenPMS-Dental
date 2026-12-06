// CRM-1: the CRM module's place in the main window (docs/specs/crm.md, 11.2): one ElementHost, docked to fill, around the WPF module CtrlCrm, as the
// Imaging module hosts its WPF parts. Laid out by code; it has no other control.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental {
	public class ControlCrm:UserControl {
		private readonly System.Windows.Forms.Integration.ElementHost _elementHost;

		public CtrlCrm CtrlCrm { get; }

		public ControlCrm() {
			BackColor=UiTheme.Surface;
			CtrlCrm=new CtrlCrm();
			_elementHost=new System.Windows.Forms.Integration.ElementHost();
			_elementHost.Dock=DockStyle.Fill;
			_elementHost.BackColor=UiTheme.Surface;
			_elementHost.Child=CtrlCrm;
			Controls.Add(_elementHost);
		}
	}
}
