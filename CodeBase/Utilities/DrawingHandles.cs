// DRAWING-HANDLES (docs/port-notes/DRAWING-HANDLES.md): Windows allows a process 10,000 drawing objects (fonts, brushes, bitmaps); the next one fails, and the program ends. A window that is closed leaves some of its
// own to the garbage collector, which counts memory and knows nothing of that limit. This looks at the number, and has the collector run in time.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CodeBase {
	///<summary>All methods are called on the window's thread.</summary>
	public sealed class DrawingHandles:IDisposable {
		///<summary>Half of what Windows allows: far above what the open windows need, and thousands below the end.</summary>
		public const int COUNT_MANY=5000;
		///<summary>So many more before it is tried again, when what is there is still in use.</summary>
		private const int COUNT_STEP=500;
		private readonly Timer _timer;
		private readonly int _countMany;
		private int _countNext;

		public DrawingHandles(int countMany=COUNT_MANY) {
			_countMany=countMany;
			_countNext=countMany;
			_timer=new Timer { Interval=5000 };
			_timer.Tick+=(sender,e) => FreeIfMany();
		}

		///<summary>Looks every 5 seconds from now on, also while a dialog is open.</summary>
		public void Watch() {
			_timer.Start();
		}

		///<summary>Has the collector run when there are many; true then. It runs beside the program, and the objects go shortly after.</summary>
		public bool FreeIfMany() {
			int count=Count();
			if(count<_countNext) {
				if(count<_countMany) {
					_countNext=_countMany;
				}
				return false;
			}
			_countNext=count+COUNT_STEP;
			GC.Collect(2,GCCollectionMode.Forced,blocking:false);
			return true;
		}

		public static int Count() {
			using Process process=Process.GetCurrentProcess();
			return GetGuiResources(process.Handle,0);
		}

		public void Dispose() {
			_timer.Dispose();
		}

		///<summary>uiFlags 0: drawing (GDI) objects.</summary>
		[DllImport("user32.dll")]
		private static extern int GetGuiResources(IntPtr hProcess,int uiFlags);
	}
}
