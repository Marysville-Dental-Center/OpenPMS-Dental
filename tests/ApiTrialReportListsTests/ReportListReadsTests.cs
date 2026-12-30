// READS-G10: the reports of the groups 3 to 5 (ReadGroup.ReportLists; tests/ApiTrialTests/ReadsTests.cs has what the three projects of the reads share). The answers that a stand-in would give are tried by BPROCTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using ApiTrialTests;
using ApiTrialTests.Reads;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

namespace ApiTrialReportListsTests {
	[TestClass]
	public class ReportListReadsTests:ReadsTests {
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			MakeDatabases();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			DropDatabases();
		}

		[TestMethod]
		public void DirectAgainstDirect_EveryReadAndUser_NoDifference() {
			CompareDirect(ReadGroup.ReportLists);
		}

		[TestMethod]
		public void DirectAgainstDirect_EveryReport_WithoutClinics() {
			CompareDirectWithoutClinics(ReadGroup.ReportLists);
		}
	}
}
