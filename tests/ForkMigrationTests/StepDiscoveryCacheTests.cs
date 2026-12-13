// PERF-FIX (docs/specs/performance-fixes.md, 3.2): ForkMigrationRunner.GetSteps() finds the business assembly's steps once per process and still
// returns new step objects, in the same order, on each call, from any thread. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class StepDiscoveryCacheTests {
		private static string Describe(ForkMigrationStep step) {
			return step.Level+" "+step.Name+" "+step.GetType().FullName+(step is SqlForkMigrationStep stepSql ? " "+stepSql.FileName : "");
		}

		[TestMethod]
		public void GetSteps_TheSameStepsAsAFreshDiscovery_NewObjectsEachCall() {
			List<ForkMigrationStep> listFirst=ForkMigrationRunner.GetSteps();
			List<ForkMigrationStep> listSecond=ForkMigrationRunner.GetSteps();
			List<ForkMigrationStep> listFresh=ForkMigrationRunner.GetSteps(typeof(ForkMigrationRunner).Assembly);
			Assert.IsTrue(listFirst.Count>0);
			CollectionAssert.AreEqual(listFresh.Select(Describe).ToList(),listFirst.Select(Describe).ToList());
			CollectionAssert.AreEqual(listFirst.Select(Describe).ToList(),listSecond.Select(Describe).ToList());
			for(int i=0;i<listFirst.Count;i++) {
				Assert.AreNotSame(listFirst[i],listSecond[i],"A caller may keep or change its steps: each call makes its own.");
			}
			List<SqlForkMigrationStep> listSqlFirst=listFirst.OfType<SqlForkMigrationStep>().ToList();
			List<SqlForkMigrationStep> listSqlFresh=listFresh.OfType<SqlForkMigrationStep>().ToList();
			Assert.IsTrue(listSqlFirst.Count>0,"The SQL steps are kept too.");
			for(int i=0;i<listSqlFirst.Count;i++) {
				CollectionAssert.AreEqual(listSqlFresh[i].ListStatements.ToList(),listSqlFirst[i].ListStatements.ToList(),listSqlFirst[i].FileName);
			}
		}

		[TestMethod]
		public void GetSteps_FromManyThreadsAtOnce_TheSameList() {
			string expected=string.Join("|",ForkMigrationRunner.GetSteps(typeof(ForkMigrationRunner).Assembly).Select(Describe));
			string[] arrayResults=new string[8];
			Parallel.For(0,arrayResults.Length,i => arrayResults[i]=string.Join("|",ForkMigrationRunner.GetSteps().Select(Describe)));
			foreach(string result in arrayResults) {
				Assert.AreEqual(expected,result);
			}
		}
	}
}
