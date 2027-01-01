// FB-2c (docs/specs/fb2-modules-side-by-side.md, 5.2, 5.3, 5.7 and 5.9): a module in its own ordinary window: sizable, minimise, maximise and
// close, in the taskbar and not owned by the main window. The main window moves its one instance of the module in and out
// (FormOpenDentalModuleWindows.cs); this window only holds it, says when the user closes it, minimises or restores it, or leaves it, and lays the
// module out after a resize.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public class FormModuleWindow:FormODBase {
		///<summary>It holds a module, which goes back into the main window.</summary>
		protected override bool IsKeptWithoutAnswer => true;

		///<summary>The module this window holds.</summary>
		public EnumModuleType ModuleType { get; }
		///<summary>The user closed the window (its X, Alt+F4): the main window puts the module back and then closes the window itself.</summary>
		public event EventHandler? EventPutBackRequested;
		///<summary>The window was minimised (true) or restored from minimised (false).</summary>
		public event EventHandler<bool>? EventMinimizedChanged;
		///<summary>The window lost the focus: the module's notes are saved (5.7).</summary>
		public event EventHandler? EventLeft;
		///<summary>The window's size or scale changed: the module lays itself out.</summary>
		public event EventHandler? EventLayoutNeeded;
		///<summary>Set by the main window just before it closes the window itself, so the close is not turned into a put back.</summary>
		public bool IsClosingByProgram;
		private bool _isMinimized;
		private readonly Size _sizeMinimum96;

		///<summary>sizeMinimum96: the module's minimum at 96 dpi, scaled to the window's monitor.</summary>
		public FormModuleWindow(EnumModuleType moduleType,string title,Size sizeMinimum96) {
			ModuleType=moduleType;
			_sizeMinimum96=sizeMinimum96;
			SuspendLayout();
			Name="FormModuleWindow";
			Text=title;
			ClientSize=new Size(sizeMinimum96.Width,sizeMinimum96.Height);
			FormBorderStyle=FormBorderStyle.Sizable;
			MinimizeBox=true;
			MaximizeBox=true;
			ShowInTaskbar=true;
			StartPosition=FormStartPosition.Manual;
			KeyPreview=true;
			ResumeLayout(false);
			InitializeLayoutManager();
			FormClosing+=FormModuleWindow_FormClosing;
			Deactivate+=(sender,e) => EventLeft?.Invoke(this,EventArgs.Empty);
		}

		protected override void OnLoad(EventArgs e) {
			base.OnLoad(e);
			ApplyMinimumSize();
		}

		///<summary>The window cannot be made smaller than the module's minimum at the window's scale, so nothing is cut.</summary>
		public void ApplyMinimumSize() {
			if(LayoutManager==null) {
				return;
			}
			int widthFrame=Width-ClientSize.Width;
			int heightFrame=Height-ClientSize.Height;
			MinimumSize=new Size(LayoutManager.Scale(_sizeMinimum96.Width)+widthFrame,LayoutManager.Scale(_sizeMinimum96.Height)+heightFrame);
		}

		protected override void OnResize(EventArgs e) {
			base.OnResize(e);
			bool isMinimized=WindowState==FormWindowState.Minimized;
			if(isMinimized!=_isMinimized) {
				_isMinimized=isMinimized;
				EventMinimizedChanged?.Invoke(this,isMinimized);
			}
			if(!isMinimized && WindowState==FormWindowState.Maximized) {
				EventLayoutNeeded?.Invoke(this,EventArgs.Empty);//maximise and restore do not raise ResizeEnd
			}
		}

		protected override void OnResizeEnd(EventArgs e) {
			base.OnResizeEnd(e);
			ApplyMinimumSize();//after a move to a monitor of another scale
			EventLayoutNeeded?.Invoke(this,EventArgs.Empty);
		}

		private void FormModuleWindow_FormClosing(object? sender,FormClosingEventArgs e) {
			if(IsClosingByProgram) {
				return;
			}
			if(e.CloseReason==CloseReason.UserClosing) {
				e.Cancel=true;//the module goes back to the main window first; the main window then closes this window
				BeginInvoke((Action)(() => EventPutBackRequested?.Invoke(this,EventArgs.Empty)));
			}
		}
	}
}
