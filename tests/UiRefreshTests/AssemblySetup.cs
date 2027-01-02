// What every test of this project finds, whichever runs first.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalTests;

namespace UiRefreshTests {
	[TestClass]
	public class AssemblySetup {
		[AssemblyInitialize]
		public static void AssemblyInitialize(TestContext testContext) {
			TestCodePages.Register();
			VisualStylesScope.RegisterWindowClasses();
		}
	}
}
