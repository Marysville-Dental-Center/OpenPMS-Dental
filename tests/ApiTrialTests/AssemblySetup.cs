// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;

//Scratch databases on the shared MariaDB, and processes of their own.
[assembly: DoNotParallelize]

namespace ApiTrialTests {
	[TestClass]
	public static class AssemblySetup {
		[AssemblyInitialize]
		public static void Initialize(TestContext testContext) {
			OpenPmsDentalTests.TestCodePages.Register();//the code pages first, as the program registers them (tests\Shared\TestCodePages.cs)
			TrialCulture.Set();
		}
	}
}
