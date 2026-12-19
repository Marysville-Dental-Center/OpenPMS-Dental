// The window checks of the FB-4 follow-up (staff report, 2026-12-19): the tooth chart's grip dragged (FB5T) and a group note's right-click menu
// (FB5G), in the real program on the synthetic dump (InProcChecks.FB5.cs). Opt-in like every group: OPMS_WINDOW_CHECKS=1 and a dump
// (OPMS_WINDOW_CHECKS_DUMP; UiRefreshTests' SampleDumpTool writes one on any machine); OPMS_WINDOW_CHECKS_GROUPS=FB5 for this group alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WindowChecksTests {
	[TestClass]
	public class FB5Tests {
		[TestMethod]
		public void FB5T_FB5G_ToothChartGripAndGroupNoteMenu() {
			WinChkFixture.Begin("FB5");
			CTests.RunInProcess(new[] {
				new[] { "FB5T","The tooth chart grows when its grip is dragged" },
				new[] { "FB5G","A group note's right-click menu: Insert Auto Note... and Open Group Note..." },
				new[] { "FB5C","The crash window shows its whole message" },
			});
		}
	}
}
