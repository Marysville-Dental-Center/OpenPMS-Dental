// THE-SWITCH (docs/specs/api-reads.md, section 11; docs/specs/legacy-claims-sending.md, section 9): fork migration step 2026123001, of the release that saves every area through the OpenPMS API. Its level stops the programs
// of earlier versions, its row leaves the claims' data to the API, and it does not run while Open PMS is open on a computer. The scratch databases are named areasapi_<run> and dropped afterwards. Made-up rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class AreasThroughTheApiStepTests {
		private const long LEVEL=2026123001;
		private const string VALUE="SELECT SettingValue FROM forksetting WHERE SettingKey='"+ClaimsLegacySetting.KEY_SENDING_ONLY+"'";

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}

		private static string ReadInitSql() {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")));
		}

		///<summary>With these tables of a new database, empty.</summary>
		private static void WithDatabase(Action<MySqlConnection> action,params string[] arrayTables) {
			string? skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database="areasapi_"+Guid.NewGuid().ToString("N").Substring(0,12);
			using MySqlConnection connection=TestDb.OpenServer();
			TestDb.Exec(connection,"CREATE DATABASE `"+database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			try {
				TestDb.Exec(connection,"USE `"+database+"`");
				string initSql=ReadInitSql();
				foreach(string table in arrayTables) {
					int index=initSql.IndexOf("CREATE TABLE `"+table+"` (",StringComparison.Ordinal);
					TestDb.Exec(connection,initSql.Substring(index,initSql.IndexOf(";",index,StringComparison.Ordinal)-index));
				}
				TestDb.Connect(database);
				action(connection);
			}
			finally {
				TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+database+"`");
			}
		}

		[TestMethod]
		public void Step_IsTheSqlFile_OfEveryAreaThatGoesOnWithIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026123001_areas_through_the_api.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| "+LEVEL+" | `db/migrations/"+step.FileName+"`");
			ApiArea[] arrayBefore=new[] { ApiArea.Maintenance,ApiArea.Email,ApiArea.CommOptOut,ApiArea.Recalls,ApiArea.Statements,ApiArea.PatientMerge };
			foreach(ApiArea apiArea in ReleaseCombinations.AreasSaved.Except(arrayBefore)) {
				Assert.AreEqual(LEVEL.ToString(),ApiRouting.GetStepLevel(apiArea),apiArea.ToString());
			}
		}

		[TestMethod]
		public void ANewDatabase_HasTheRow() {
			string initSql=ReadInitSql();
			StringAssert.Contains(initSql,","+LEVEL,"regenerate db/init/new-database.sql");
			StringAssert.Contains(initSql,"'"+ClaimsLegacySetting.KEY_SENDING_ONLY+"','1'");
			Assert.AreEqual(ClaimsAreaOwner.ApiProgramSends,ClaimsLegacySetting.GetOwnerFromValues("1","1"));
		}

		///<summary>As the OpenPMS API and a plain client run it too: with a strict sql_mode and nothing before it.</summary>
		[TestMethod]
		[DataRow("")]
		[DataRow(SqlForkMigrationStep.STATEMENT_PREFIX)]
		public void Step_WritesTheRowOnce(string prefix) {
			WithDatabase(connection => {
				TestDb.Exec(connection,"SET sql_mode='STRICT_ALL_TABLES,NO_ZERO_DATE'");
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) VALUES ('"+ClaimsLegacySetting.KEY_LEGACY+"','1','2026-12-16 10:00:00')");
				for(int i=0;i<2;i++) {
					TestDb.Exec(connection,prefix+GetStep().ListStatements.Single());
					Assert.AreEqual("1",DataCore.GetScalar(VALUE));
					Assert.AreEqual("2",DataCore.GetScalar("SELECT COUNT(*) FROM forksetting"));
				}
				Assert.AreEqual("1",DataCore.GetScalar("SELECT SettingValue FROM forksetting WHERE SettingKey='"+ClaimsLegacySetting.KEY_LEGACY+"'"),"Who sends stays the practice's choice.");
			},"forksetting");
		}

		///<summary>A program of an earlier version that is open would go on writing beside the API: the step names the computers and changes nothing.</summary>
		[TestMethod]
		public void WhileOpenPmsIsOpenOnAComputer_TheStepDoesNotRun_AndNamesIt() {
			WithDatabase(connection => {
				GetStep().CheckBeforeRun();//no computer at all
				DataCore.NonQ("INSERT INTO computer (CompName,LastHeartBeat) VALUES ('CLOSED-1','0001-01-01 00:00:00'),('LAST-WEEK-1',NOW()-INTERVAL 7 DAY),('ENDED-1',NOW()-INTERVAL 8 MINUTE),"
					+"('WRONG-CLOCK-1',NOW()+INTERVAL 1 DAY)");
				GetStep().CheckBeforeRun();
				DataCore.NonQ("INSERT INTO computer (ComputerNum,CompName,LastHeartBeat) VALUES (22,'OPEN-2',NOW()-INTERVAL 3 MINUTE),(21,'OPEN-1',NOW())");
				ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => GetStep().CheckBeforeRun());
				StringAssert.EndsWith(ex.Message,"nothing was changed: 21, 22.");
			},"computer");
		}

		///<summary>All checks are asked before the first step of a release: so they read nothing that another pending step makes. Tables of Open Dental alone, and of those only what every version has.</summary>
		[TestMethod]
		public void Checks_ReadOnlyWhatIsThereBeforeTheFirstStep() {
			string schema=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\Reference\OdSchema-25.3.48.sql"));
			foreach(SqlForkMigrationStep step in ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Where(x => x.CheckQuery!=null)) {
				string[] arrayTables=System.Text.RegularExpressions.Regex.Matches(step.CheckQuery!,@"(?:FROM|JOIN) `(\w+)`").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value).ToArray();
				Assert.IsTrue(arrayTables.Length>0,step.FileName);
				foreach(string table in arrayTables) {
					StringAssert.Contains(schema,"CREATE TABLE `"+table+"` (",step.FileName);
				}
				StringAssert.Matches(step.CheckQuery!,new System.Text.RegularExpressions.Regex(@"^SELECT (?:\w+\.)?`\w+Num` "),step.FileName+": the first column is a number that a person can look up.");
			}
		}
	}
}
