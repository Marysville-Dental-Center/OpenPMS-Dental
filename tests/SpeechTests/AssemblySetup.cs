// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

//No database and no shared files: classes run in parallel; the classes that load the native library (which keeps its choice per process) say
//[DoNotParallelize].
[assembly: Parallelize(Scope = ExecutionScope.ClassLevel)]

namespace SpeechTests {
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
