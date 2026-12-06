// Runs test code on its own STA thread, as Windows Forms controls need. The test host's own thread is not to be relied on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace FB2Tests {
	///<summary>Runs an action on a new STA thread and waits for it (the pattern of tests/EFormPrintTests/StaRunner.cs). What the action throws is
	///thrown again on the test thread with its own type and stack trace.</summary>
	public static class StaRunner {
		public static void Run(Action action) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			Thread thread=new Thread(() => {
				try {
					action();
				}
				catch(Exception ex) {
					exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Start();
			thread.Join();
			exceptionDispatchInfo?.Throw();
		}
	}
}