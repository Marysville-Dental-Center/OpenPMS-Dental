// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

//No database and no shared files.
[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]

namespace SpeechReaderTests {
	[TestClass]
	public static class AssemblySetup {
		///<summary>Unit-test mode, so no Logger folder is written beside the test assembly.</summary>
		[AssemblyInitialize]
		public static void Initialize(TestContext testContext) {
			OpenPmsDentalTests.TestCodePages.Register();//the code pages first, as the program registers them (tests\Shared\TestCodePages.cs)
			ODBuild.IsUnitTest=true;
		}
	}
}
