// The end of the program while an answer is still on its way (docs/port-notes/FB-1.md). While the process ends, Windows Forms takes the handles away from the windows of a thread. An await that began on
// that thread then has nobody to go on with: posting its rest throws on a pool thread, where nobody can catch it, and the program ended as a crash with a crash report.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace CodeBase {
	///<summary>What cannot be shown any more, because the program is ending, does not count as a crash. Everything else does, also while it ends.</summary>
	public static class ExitGuard {
		private static int _isInstalled;
		private static volatile bool _isExiting;

		///<summary>Before Windows Forms is used at all: its own part of the exit then comes after this one.</summary>
		public static void Install() {
			if(Interlocked.Exchange(ref _isInstalled,1)==1) {
				return;
			}
			AppDomain.CurrentDomain.ProcessExit+=(sender,e) => _isExiting=true;
			ExceptionHandling.SetUnhandledExceptionHandler(ex => IsForNobody(ex,_isExiting));
		}

		///<summary>Windows Forms' answer to a post for a window without a handle, while the program ends (ObjectDisposedException too).</summary>
		public static bool IsForNobody(Exception exception,bool isExiting) {
			return isExiting && exception is InvalidOperationException && exception.StackTrace?.Contains("System.Windows.Forms.Control.MarshaledInvoke",StringComparison.Ordinal)==true;
		}
	}
}
