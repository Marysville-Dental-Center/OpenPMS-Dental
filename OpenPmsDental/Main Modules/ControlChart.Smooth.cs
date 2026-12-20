// FB-4g (docs/specs/fb4-revisions.md, section 10; owner, 2026-12-19: the Chart flickers when treatment is added, a checkbox is clicked or a
// page changes): while the module is refreshed, laid out or Progress Notes filled, its window does not draw (WM_SETREDRAW), and it draws once
// when the outermost of those is done, with every part at its final place and size. Measured in WindowChecksTests FB6F: one procedure button
// laid the module out 57 times and showed the tooth chart at four sizes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Runtime.InteropServices;

namespace OpenPmsDental {
	public partial class ControlChart {
		private const int WM_SETREDRAW=0x000B;
		private const int SW_HIDE=0;
		private const uint RDW_INVALIDATE=0x0001;
		private const uint RDW_ERASE=0x0004;
		private const uint RDW_ALLCHILDREN=0x0080;
		private const uint RDW_FRAME=0x0400;

		[DllImport("user32.dll")]
		private static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool ShowWindow(IntPtr hWnd,int nCmdShow);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool RedrawWindow(IntPtr hWnd,IntPtr lprcUpdate,IntPtr hrgnUpdate,uint flags);

		///<summary>How many pauses are open (a refresh that lays out nests two); the module draws again when the last ends.</summary>
		private int _countDrawingPauses;
		///<summary>True when the outermost pause told the window to stop drawing (it was shown then); only then is it told to draw again.</summary>
		private bool _isDrawingStopped;

		///<summary>Stops the module drawing until the matching Drawing_Resume. Call in a try with Drawing_Resume in its finally.</summary>
		private void Drawing_Pause() {
			_countDrawingPauses++;
			if(_countDrawingPauses>1 || !IsHandleCreated || !Visible) {
				return;
			}
			SendMessage(Handle,WM_SETREDRAW,IntPtr.Zero,IntPtr.Zero);
			_isDrawingStopped=true;
		}

		///<summary>Ends a pause; the last one lets the module draw again and draws it once, with its children.</summary>
		private void Drawing_Resume() {
			if(_countDrawingPauses==0) {
				return;
			}
			_countDrawingPauses--;
			if(_countDrawingPauses>0 || !_isDrawingStopped) {
				return;
			}
			_isDrawingStopped=false;
			if(!IsHandleCreated) {
				return;
			}
			//WM_SETREDRAW TRUE also shows the window again; a module hidden during the pause (another module chosen) is hidden again. Its control
			//already counts as hidden, so the window is hidden directly.
			SendMessage(Handle,WM_SETREDRAW,new IntPtr(1),IntPtr.Zero);
			if(!Visible) {
				ShowWindow(Handle,SW_HIDE);
				return;
			}
			RedrawWindow(Handle,IntPtr.Zero,IntPtr.Zero,RDW_ERASE|RDW_FRAME|RDW_INVALIDATE|RDW_ALLCHILDREN);
		}
	}
}
