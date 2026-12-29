// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

//Only ReadsTests runs its tests at the same time, each in a database and with a process of its own; it would take a quarter of an hour one after the other. Every other class says DoNotParallelize: it has one pair of
//databases, or files, for all of its tests (AssemblySetupTests).
[assembly: Parallelize(Workers = ApiTrialTests.AssemblySetup.WORKERS, Scope = ExecutionScope.MethodLevel)]

namespace ApiTrialTests {
	[TestClass]
	public static class AssemblySetup {
		public const int WORKERS=5;

		[AssemblyInitialize]
		public static void Initialize(TestContext testContext) {
			OpenPmsDentalTests.TestCodePages.Register();//the code pages first, as the program registers them (tests\Shared\TestCodePages.cs)
			TrialCulture.Set();
		}
	}

	[TestClass]
	[DoNotParallelize]
	public class AssemblySetupTests {
		[TestMethod]
		public void EveryClassButTheReads_RunsItsTestsOneAfterTheOther() {
			string names=string.Join(", ",typeof(AssemblySetup).Assembly.GetTypes().Where(x => x.IsDefined(typeof(TestClassAttribute),false) && !(x.IsAbstract && x.IsSealed) && x!=typeof(ReadsTests)
				&& !x.IsDefined(typeof(DoNotParallelizeAttribute),false)).Select(x => x.Name));
			Assert.AreEqual("",names,"[DoNotParallelize] on them, unless each of their tests has databases, files and processes of its own");
		}
	}
}
