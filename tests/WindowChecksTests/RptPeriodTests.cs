// The window checks of RPT-PERIOD (docs/specs/report-periods.md, part 2): a report opened from Reports > Standard starts with its period, in the
// real program on the synthetic dump (InProcChecks.RPT.cs). Opt-in like every group: OPMS_WINDOW_CHECKS=1 and a dump (OPMS_WINDOW_CHECKS_DUMP;
// UiRefreshTests' SampleDumpTool writes one on any machine); OPMS_WINDOW_CHECKS_GROUPS=RPTPERIOD for this group alone.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WindowChecksTests {
	[TestClass]
	public class RptPeriodTests {
		[TestMethod]
		public void RPTA_RPTB_ReportsStartWithThePeriodOfReportsStandard() {
			WinChkFixture.Begin("RPTPERIOD");
			CTests.RunInProcess(new[] {
				new[] { "RPTA","A modal report (Payments) opens with the period of Reports > Standard" },
				new[] { "RPTB","A non-modal report (Claims Not Sent) opens with it after the window closes" },
			});
		}
	}
}
