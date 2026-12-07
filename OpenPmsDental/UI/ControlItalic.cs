// Shows a control's text in italic and back without keeping a font the control did not get from here. A font read from a control may belong to
// its parent, the layout manager or Windows Forms, which can replace and dispose it while the control still shows the italic; setting that font
// back later threw "Parameter is not valid" (Edit Claim's status box, closed after a typed payment was discarded). Each change is derived from
// the font the control shows at that moment, a control that showed its parent's font goes back to it, and a font made here is disposed once
// the control no longer shows it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenPmsDental.UI {
	///<summary>Italic on and off for one control. Owned by the window that uses it; dispose it with the window.</summary>
	public sealed class ControlItalic:IDisposable {
		private readonly Control _control;
		///<summary>The font made here that the control was last given, null when none (or the control went back to its parent's font).</summary>
		private Font? _fontOwned;
		///<summary>The control showed its parent's font before the italic: going back resets it to the parent's current font.</summary>
		private bool _isAmbient;

		public ControlItalic(Control control) {
			_control=control;
		}

		///<summary>Shows the control's text in italic or not. Nothing changes when the control already shows that.</summary>
		public void Set(bool isItalic) {
			Font fontShown=_control.Font;
			if(fontShown.Italic==isItalic) {
				return;
			}
			Font? fontOwnedOld=_fontOwned;
			if(isItalic) {
				_isAmbient=_control.Parent!=null && ReferenceEquals(fontShown,_control.Parent.Font);
				_fontOwned=new Font(fontShown,fontShown.Style|FontStyle.Italic);
				_control.Font=_fontOwned;
			}
			else if(_isAmbient) {
				_fontOwned=null;
				_control.ResetFont();
			}
			else {
				_fontOwned=new Font(fontShown,fontShown.Style&~FontStyle.Italic);
				_control.Font=_fontOwned;
			}
			if(fontOwnedOld!=null && !ReferenceEquals(fontOwnedOld,_control.Font)) {
				fontOwnedOld.Dispose();
			}
		}

		public void Dispose() {
			_fontOwned?.Dispose();
			_fontOwned=null;
		}
	}
}
