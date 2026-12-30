// While a window fills many controls at once, its content is not drawn (WM_SETREDRAW), and after that once: each control draws itself again
// for each value and each time it is enabled (Edit Claim, docs/port-notes/READS-RD6.md, section 13).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>Until it is disposed, control and what is in it are not drawn. For one that is shown: Windows takes one that draws again as visible.</summary>
	internal sealed class DrawPause:IDisposable {
		private const int WM_SETREDRAW=0x000B;
		private const uint RDW_INVALIDATE=0x0001;
		private const uint RDW_ERASE=0x0004;
		private const uint RDW_ALLCHILDREN=0x0080;
		private const uint RDW_FRAME=0x0400;
		private readonly Control? _control;

		[DllImport("user32.dll",EntryPoint="SendMessageW")]
		private static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool RedrawWindow(IntPtr hWnd,IntPtr lprcUpdate,IntPtr hrgnUpdate,uint flags);

		public DrawPause(Control control) {
			if(!control.IsHandleCreated || !control.Visible) {
				return;
			}
			_control=control;
			SendMessage(control.Handle,WM_SETREDRAW,IntPtr.Zero,IntPtr.Zero);
		}

		public void Dispose() {
			if(_control==null || _control.IsDisposed || !_control.IsHandleCreated) {
				return;//closed meanwhile
			}
			SendMessage(_control.Handle,WM_SETREDRAW,new IntPtr(1),IntPtr.Zero);
			RedrawWindow(_control.Handle,IntPtr.Zero,IntPtr.Zero,RDW_ERASE|RDW_FRAME|RDW_INVALIDATE|RDW_ALLCHILDREN);//the frames of the inputs too
		}
	}
}
