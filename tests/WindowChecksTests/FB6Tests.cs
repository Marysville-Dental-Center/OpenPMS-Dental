// The flicker check (owner, 2026-12-19: adding treatment, checkboxes and tabs make the Chart flicker): FB6F, in the real program on the
// synthetic dump (InProcChecks.FB6.cs). Opt-in like every group: OPMS_WINDOW_CHECKS=1 and a dump (OPMS_WINDOW_CHECKS_DUMP);
// OPMS_WINDOW_CHECKS_GROUPS=FB6 for this group alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WindowChecksTests {
	[TestClass]
	public class FB6Tests {
		[TestMethod]
		public void FB6F_ChartDoesNotFlicker() {
			WinChkFixture.Begin("FB6");
			CTests.RunInProcess(new[] {
				new[] { "FB6F","The Chart does not flicker: a procedure button, a checkbox, a tab" },
			});
		}
	}
}
