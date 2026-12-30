using System;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI {
	///<summary>The base PrintPreviewControl with mouse wheel support: the wheel scrolls by page, and Ctrl+wheel zooms.</summary>
	public class ODPrintPreviewControl: PrintPreviewControl {
		private const int WM_VSCROLL=277;//0x115
		private const int SB_PAGEUP=2;
		private const int SB_PAGEDOWN=3;
		private bool _isWaiting;

		///<summary>The document is not there yet: the area around the pages alone is drawn, where Windows would say that the document has no pages.</summary>
		[System.ComponentModel.Browsable(false)]
		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		public bool IsWaiting {
			get {
				return _isWaiting;
			}
			set {
				_isWaiting=value;
				Invalidate();
			}
		}

		protected override void OnPaint(PaintEventArgs e) {
			if(_isWaiting) {
				e.Graphics.Clear(BackColor);
				return;
			}
			base.OnPaint(e);
		}

		///<summary>UI-4c-2 (section 2.1 of the UI refresh plan: the area around the pages is chrome, the pages are documents): the area around the
		///pages is SubtlePressed (it was the Windows AppWorkspace grey). The pages, their border and their shadow are drawn by Windows as before.</summary>
		public ODPrintPreviewControl() {
			BackColor=UiTheme.SubtlePressed;
		}

		protected override void OnMouseWheel(MouseEventArgs e) {
			base.OnMouseWheel(e);
			if(ModifierKeys.HasFlag(Keys.Control)) {
				Zoom=Math.Min(4.0,Math.Max(0.25,Zoom+(e.Delta<0?-0.25:0.25)));//max zoom 4x, min zoom 0.25x
			}
			else {
				MiscUtils.SendMessage(Handle,WM_VSCROLL,e.Delta<0?SB_PAGEDOWN:SB_PAGEUP,0);
			}
		}
	}
}
