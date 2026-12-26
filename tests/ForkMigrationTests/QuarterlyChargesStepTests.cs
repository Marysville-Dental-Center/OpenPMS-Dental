// Fork migration step 2026122520 (docs/specs/api-ledger.md, section 9, number 88; owner, 2026-12-25: "Yes, every three"): the row that tells the OpenPMS API that quarterly repeating charges are
// billed every three months. The scratch databases are named quarterly_<run> and dropped afterwards. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class QuarterlyChargesStepTests {
		private const long LEVEL=2026122520;
		private const string VALUE="SELECT SettingValue FROM forksetting WHERE SettingKey='"+ForkSettingKeys.REPEAT_CHARGE_QUARTERLY_THREE_MONTHS+"'";

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}

		private static string ReadInitSql() {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")));
		}

		[TestMethod]
		public void Step_IsTheSqlFile_AndTheReadmeNamesIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122520_quarterly_charges_every_three_months.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			StringAssert.Contains(step.ListStatements.Single(),"'"+ForkSettingKeys.REPEAT_CHARGE_QUARTERLY_THREE_MONTHS+"'");
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| 2026122520 | `db/migrations/"+step.FileName+"`");
		}

		///<summary>With a fixed time, so that the file is the same each time it is made.</summary>
		[TestMethod]
		public void ANewDatabase_HasTheRow() {
			string initSql=ReadInitSql();
			StringAssert.Contains(initSql,"2026122510,2026122520","regenerate db/init/new-database.sql");
			StringAssert.Contains(initSql,"'"+ForkSettingKeys.REPEAT_CHARGE_QUARTERLY_THREE_MONTHS+"','2026-01-01 00:00:00'");
		}

		///<summary>As the OpenPMS API and a plain client run it too: with a strict sql_mode and nothing before it.</summary>
		[TestMethod]
		[DataRow("")]
		[DataRow(SqlForkMigrationStep.STATEMENT_PREFIX)]
		public void Step_WritesTheRowOnce(string prefix) {
			string? skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database="quarterly_"+Guid.NewGuid().ToString("N").Substring(0,12);
			using MySqlConnection connection=TestDb.OpenServer();
			TestDb.Exec(connection,"CREATE DATABASE `"+database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			try {
				TestDb.Exec(connection,"USE `"+database+"`");
				TestDb.Exec(connection,"SET sql_mode='STRICT_ALL_TABLES,NO_ZERO_DATE'");
				string initSql=ReadInitSql();
				int index=initSql.IndexOf("CREATE TABLE `forksetting` (",StringComparison.Ordinal);
				TestDb.Exec(connection,initSql.Substring(index,initSql.IndexOf(";",index,StringComparison.Ordinal)-index));
				TestDb.Connect(database);
				TestDb.Exec(connection,prefix+GetStep().ListStatements[0]);
				string value=DataCore.GetScalar(VALUE);
				Assert.AreEqual("1",DataCore.GetScalar("SELECT ABS(TIMESTAMPDIFF(SECOND,'"+POut.String(value)+"',UTC_TIMESTAMP()))<60"),value);
				DataCore.NonQ("UPDATE forksetting SET SettingValue='2026-12-31 08:00:00'");
				TestDb.Exec(connection,prefix+GetStep().ListStatements[0]);
				Assert.AreEqual("2026-12-31 08:00:00",DataCore.GetScalar(VALUE),"The first time stays.");
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM forksetting"));
			}
			finally {
				TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+database+"`");
			}
		}
	}
}
