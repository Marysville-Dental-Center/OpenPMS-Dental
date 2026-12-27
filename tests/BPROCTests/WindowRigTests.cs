// The rig of the window tests itself: a progress window whose action takes longer than the rig's tick is left alone. Closing it is the user's
// Cancel, so what the window reads would be lost whenever the computer is busy.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace BPROCTests {
	[TestClass]
	public class WindowRigTests {
		[TestMethod]
		public void Run_ASlowProgressWindow_IsLeftAlone() {
			bool isSuccess=false;
			List<string> listMessages=WindowRig.Run(() => {
				ProgressWin progressWin=new ProgressWin();
				progressWin.ActionMain=() => Thread.Sleep(600);
				progressWin.ShowDialog();
				isSuccess=progressWin.IsSuccess;
			});
			Assert.IsTrue(isSuccess);
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}
	}
}
