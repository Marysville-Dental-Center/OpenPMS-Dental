// CLAIMS-MOVE (docs/specs/claims-move-program.md, section 2; owner, 2026-12-16): fork migration step 2026121651 writes the setting Legacy Open
// Dental claims (forksetting ClaimsLegacyProgram) as 0, off, on a database without the row, since the OpenPMS API reads a missing row as the
// program's; a row already there keeps its value, and a second run changes nothing. The scratch database is named claimsmove_<run>_<purpose>
// and dropped afterwards. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class ClaimsLegacyProgramStepTests {
		private const long LEVEL=2026121651;
		private const string PREFIX="claimsmove_";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id;

		[TestMethod]
		public void Step_IsTheSqlFile_OneInsertOfTheMissingRow_AboveEveryEarlierStep() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026121651_claims_legacy_program.sql",step.FileName);
			Assert.AreEqual(ClaimsLegacySetting.STEP_LEVEL,step.Level.ToString());
			Assert.AreEqual("The claims area's owner: the setting Legacy Open Dental claims, off, written explicitly",step.Name);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.AreEqual(1,step.ListStatements.Count);
			StringAssert.Contains(step.ListStatements[0],"'ClaimsLegacyProgram','0'");
			StringAssert.Contains(step.ListStatements[0],"WHERE NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='ClaimsLegacyProgram')");
			Assert.AreEqual(ClaimsLegacySetting.KEY_LEGACY,"ClaimsLegacyProgram");
		}

		[TestMethod]
		public void MissingRow_WrittenOff_SecondRunChangesNothing() {
			RequireServer();
			string database=CreateScratch("missing");
			try {
				CreateFromInitFile("forksetting");
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) VALUES ('CrmRefreshSeconds','30','0001-01-01 00:00:00')");
				List<string> listLog=RunStep(database);
				CollectionAssert.AreEqual(new[] { "Wrote the claims area's owner setting ClaimsLegacyProgram, off (1 row)" },listLog);
				Assert.AreEqual("0",DataCore.GetScalar("SELECT SettingValue FROM forksetting WHERE SettingKey='ClaimsLegacyProgram'"));
				Assert.AreEqual(0,RunStep(database).Count,"A second run finds nothing to change.");
				Assert.AreEqual("2",DataCore.GetScalar("SELECT COUNT(*) FROM forksetting"));
				Assert.AreEqual("30",DataCore.GetScalar("SELECT SettingValue FROM forksetting WHERE SettingKey='CrmRefreshSeconds'"));
			}
			finally {
				DropScratch(database);
			}
		}

		[TestMethod]
		public void RowThere_KeepsItsValue() {
			RequireServer();
			string database=CreateScratch("kept");
			try {
				CreateFromInitFile("forksetting");
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) VALUES ('ClaimsLegacyProgram','1','2026-12-16 10:00:00')");
				Assert.AreEqual(0,RunStep(database).Count);
				Assert.AreEqual("1",DataCore.GetScalar("SELECT SettingValue FROM forksetting WHERE SettingKey='ClaimsLegacyProgram'"));
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM forksetting"));
			}
			finally {
				DropScratch(database);
			}
		}

		[TestMethod]
		public void NewDatabase_HoldsTheRowOff() {
			string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false));
			StringAssert.Contains(sql,"'ClaimsLegacyProgram','0'");
		}

		#region Helpers
		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}

		///<summary>Applies the step directly (not through the runner, which would record it), and returns its log lines.</summary>
		private static List<string> RunStep(string database) {
			ForkMigrationContext context=new ForkMigrationContext(database);
			GetStep().Apply(context);
			return context.ListChanges.ToList();
		}

		private static void RequireServer() {
			string skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
		}

		private static string CreateScratch(string purpose) {
			string name=PREFIX+_runId+"_"+purpose;
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+name+"`");
				TestDb.Exec(connection,"CREATE DATABASE `"+name+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			}
			TestDb.Connect(name);
			return name;
		}

		///<summary>Drops a scratch database of these tests (only names with this class's prefix).</summary>
		private static void DropScratch(string name) {
			if(!name.StartsWith(PREFIX,StringComparison.Ordinal)) {
				throw new ArgumentException("Only databases whose name starts with "+PREFIX+" are dropped here.");
			}
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+name+"`");
			}
		}

		///<summary>The table as db/init/new-database.sql creates it, empty.</summary>
		private static void CreateFromInitFile(string table) {
			string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false));
			string start="CREATE TABLE `"+table+"` (";
			int index=sql.IndexOf(start,StringComparison.Ordinal);
			Assert.IsTrue(index>=0,"db/init/new-database.sql has no "+start);
			int indexEnd=sql.IndexOf(";\n",index,StringComparison.Ordinal);
			DataCore.NonQ(sql.Substring(index,indexEnd-index));
		}
		#endregion Helpers
	}
}
