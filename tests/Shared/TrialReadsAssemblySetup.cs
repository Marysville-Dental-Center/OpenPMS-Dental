// The start of the three projects of the trial's reads (ApiTrialReadsTests, ApiTrialReportsTests, ApiTrialReportListsTests): as ApiTrialTests' own (AssemblySetup.cs there).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using ApiTrialTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsDentalTests {
	[TestClass]
	public static class TrialReadsAssemblySetup {
		[AssemblyInitialize]
		public static void Initialize(TestContext testContext) {
			TestCodePages.Register();//the code pages first, as the program registers them
			TrialCulture.Set();
		}
	}
}
