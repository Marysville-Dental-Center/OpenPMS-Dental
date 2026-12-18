// The window checks of FB-4d (docs/specs/fb4-revisions.md, section 5): Account after every way a module moves (FB4A) and each module on the
// right side (FB4R), in the real program on the synthetic dump (InProcChecks.FB4.cs). Opt-in like every group: OPMS_WINDOW_CHECKS=1 and a dump
// (OPMS_WINDOW_CHECKS_DUMP; UiRefreshTests' SampleDumpTool writes one on any machine); OPMS_WINDOW_CHECKS_GROUPS=FB4 for this group alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WindowChecksTests {
	[TestClass]
	public class FB4Tests {
		[TestMethod]
		public void FB4A_FB4R_ModulesShowAfterEveryMove() {
			WinChkFixture.Begin("FB4");
			CTests.RunInProcess(new[] {
				new[] { "FB4A","Account after every way a module moves" },
				new[] { "FB4R","Each module on the right side" },
				new[] { "FB4K","The Delete key in a group note and in Tx Plan" },
			});
		}
	}
}
