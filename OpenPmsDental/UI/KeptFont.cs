// Remembers how a control shows its text while it is given another font for a moment (a printout, a saved picture), and puts that back. The font read from a control may belong to its parent or to Windows
// Forms: the one that Windows Forms scaled for a monitor is disposed as soon as the control gets another font. Set back later, it threw "Parameter is not valid", as in Edit Claim (ControlItalic).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Windows.Forms;

namespace OpenPmsDental.UI {
	///<summary>The font a control shows, to be put back with Restore. Make it before the control gets the other font.</summary>
	public sealed class KeptFont {
		private readonly Control _control;
		///<summary>A copy of the control's own font, which nobody else disposes; null when the control showed its parent's.</summary>
		private readonly Font? _fontOwn;

		public KeptFont(Control control) {
			_control=control;
			bool isAmbient=control.Parent!=null && ReferenceEquals(control.Font,control.Parent.Font);
			_fontOwn=isAmbient ? null : new Font(control.Font,control.Font.Style);
		}

		public void Restore() {
			if(_fontOwn==null) {
				_control.ResetFont();//its parent's, as it is by now
				return;
			}
			_control.Font=_fontOwn;//the control's from now on, so it is not disposed here
		}
	}
}
