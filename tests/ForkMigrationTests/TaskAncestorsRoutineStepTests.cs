// BUGS-TASKS (docs/specs/api-tasks-commlog.md, section 9, bug 32): fork migration step 2026122210 sets the preference
// TaskAncestorsAllSetInVersion55 to 1 where Open Dental 5.5's one-time task routine is not marked done, and only that one; a second run changes
// nothing, and db/init/new-database.sql has it on. The scratch database is named taskanc_<run> and dropped afterwards. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class TaskAncestorsRoutineStepTests {
		private const long LEVEL=2026122210;

		[TestMethod]
		public void Step_IsTheSqlFile_AndTheReadmeNamesIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122210_task_ancestors_routine_done.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			Assert.AreEqual(1,step.ListStatements.Count);
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),
				"| 2026122210 | `db/migrations/"+step.FileName+"`");
		}

		[TestMethod]
		public void ANewDatabase_HasTheRoutineMarkedDone() {
			Assert.IsTrue(File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql"))).Contains("('TaskAncestorsAllSetInVersion55','1',"),
				"regenerate db/init/new-database.sql");
		}

		[TestMethod]
		public void Step_TurnsItOn_OtherPreferencesKept_SecondRunChangesNothing() {
			string? skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database="taskanc_"+DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+Environment.ProcessId;
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"CREATE DATABASE `"+database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			}
			try {
				TestDb.Connect(database);
				DataCore.NonQ("CREATE TABLE preference (PrefName varchar(255) NOT NULL,ValueString text NOT NULL,PrefNum bigint(20) NOT NULL AUTO_INCREMENT,"
					+"Comments text,PRIMARY KEY (PrefNum)) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3");
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES ('TaskAncestorsAllSetInVersion55','0'),('TasksUseRepeating','0')");
				ForkMigrationContext context=new ForkMigrationContext(database);
				GetStep().Apply(context);
				CollectionAssert.AreEqual(new[] { "Marked the one-time task routine of Open Dental 5.5 as done (1 rows)" },context.ListChanges.ToList());
				Assert.AreEqual("1",DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='TaskAncestorsAllSetInVersion55'"));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='TasksUseRepeating'"));
				context=new ForkMigrationContext(database);
				GetStep().Apply(context);
				Assert.AreEqual(0,context.ListChanges.Count,"A second run finds nothing to change.");
			}
			finally {
				using(MySqlConnection connection=TestDb.OpenServer()) {
					TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+database+"`");
				}
			}
		}

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}
	}
}
