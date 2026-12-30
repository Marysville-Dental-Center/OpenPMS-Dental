// READS-HELD (docs/port-notes/READS-S3.md, "While a patient is on the way"): while the next patient's answer is on its way a module has nobody to work on, though what was drawn stays for a moment. What lies over
// the module takes each new click. This holds the rest: a click or a key that began before, an open menu, and a command that the program itself raises.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenPmsDental.UI {
	///<summary>A module: its grids and toolbars raise nothing while it holds its commands.</summary>
	public interface IHoldsCommands {
		///<summary>Somebody was chosen, and the answer is on its way: there is nobody yet to work on, and what is drawn is of the one before.</summary>
		bool IsHoldingCommands { get; }
	}

	public static class HeldCommands {
		///<summary>Whether the control stands in a module that holds its commands.</summary>
		public static bool IsHeld(Control? control) {
			for(;control!=null;control=control.Parent) {
				if(control is IHoldsCommands holdsCommands && holdsCommands.IsHoldingCommands) {
					return true;
				}
			}
			return false;
		}

		///<summary>The same for a window of WPF inside a module.</summary>
		public static bool IsHeld(IntPtr hWnd) {
			return hWnd!=IntPtr.Zero && IsHeld(Control.FromChildHandle(hWnd));
		}

		///<summary>The keyboard, the mouse and the menus leave the module, so that nothing that began before ends on it. controlCover: what lies over it, and gets the keyboard.</summary>
		public static void LetGo(ContainerControl module,Control controlCover) {
			if(IsInside(module,GetFocus())) {//else it is somewhere else in the program, and stays there
				module.ActiveControl=controlCover;
			}
			CloseMenus(module);
			if(IsInside(module,GetCapture())) {//last: a box that loses the keyboard gives the mouse up by itself
				ReleaseCapture();
			}
		}

		private static bool IsInside(Control module,IntPtr hWnd) {
			return hWnd!=IntPtr.Zero && module.IsHandleCreated && (hWnd==module.Handle || IsChild(module.Handle,hWnd));
		}

		private static void CloseMenus(Control module) {
			EnumThreadWindows(GetCurrentThreadId(),(hWnd,lParam) => {
				if(Control.FromHandle(hWnd) is ContextMenuStrip contextMenuStrip && contextMenuStrip.Visible && contextMenuStrip.SourceControl!=null
					&& (contextMenuStrip.SourceControl==module || module.Contains(contextMenuStrip.SourceControl)))
				{
					contextMenuStrip.Close(ToolStripDropDownCloseReason.CloseCalled);
				}
				return true;
			},IntPtr.Zero);
		}

		private delegate bool EnumThreadWindowsProc(IntPtr hWnd,IntPtr lParam);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool EnumThreadWindows(uint dwThreadId,EnumThreadWindowsProc lpfn,IntPtr lParam);

		[DllImport("kernel32.dll")]
		private static extern uint GetCurrentThreadId();

		[DllImport("user32.dll")]
		private static extern IntPtr GetCapture();

		[DllImport("user32.dll")]
		private static extern IntPtr GetFocus();

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool IsChild(IntPtr hWndParent,IntPtr hWnd);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool ReleaseCapture();
	}
}
