// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;

//One test after the other: a class has one pair of databases, or files, for all of its tests. What can run at the same time are the projects: the reads are three of their own (ReadsTests.cs).
[assembly: DoNotParallelize]

namespace ApiTrialTests {
	[TestClass]
	public static class AssemblySetup {
		///<summary>So many databases and processes compare the reads side by side (ReadsTests).</summary>
		public const int WORKERS=5;

		[AssemblyInitialize]
		public static void Initialize(TestContext testContext) {
			OpenPmsDentalTests.TestCodePages.Register();//the code pages first, as the program registers them (tests\Shared\TestCodePages.cs)
			TrialCulture.Set();
		}
	}
}
