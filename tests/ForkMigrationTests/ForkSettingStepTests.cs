// FORKSET (docs/specs/fork-settings-table.md): fork migration step 2026112911, the SQL step that creates the program's settings table forksetting
// and moves the CRM's two settings out of Open Dental's preference table. Its first statement is held to the ForkTableSet declaration character
// for character; on scratch databases the rows move with their values, other preference rows stay, a database without them gets only the table,
// a row already in forksetting wins, and a second run changes nothing. The scratch databases start with forkmig_ (TestDb) and are dropped
// afterwards. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace ForkMigrationTests {
	[TestClass]
	public class ForkSettingStepTests {
		private const string TABLE="forksetting";

		#region Declarations (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_WithItsDatedLevel_AboveEveryEarlierStep() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(ForkSettingTables.LEVEL,step.Level);
			Assert.AreEqual(ForkSettingTables.SQL_FILE_NAME,step.FileName);
			Assert.AreEqual("Program settings: add the forksetting table and move the CRM's refresh settings into it, out of Open Dental's preference "
				+"table",step.Name);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.AreEqual(1,listSteps.Count(x => x.Level>=2026112911 && x.Level<=2026112919),"One step of the package's range.");
			//Above every earlier level; a later package's step comes after the range this package keeps (2026112912 to 2026112919).
			Assert.IsTrue(listSteps.Where(x => x.Level!=step.Level).All(x => x.Level<step.Level || x.Level>2026112919),"Above every earlier level.");
		}

		///<summary>The first statement is CREATE TABLE IF NOT EXISTS followed by the declaration after its CREATE TABLE, character for character, so
		///the SQL step and the ForkTableSet the schema verifier uses cannot drift apart. The four moves each have a log line.</summary>
		[TestMethod]
		public void Statements_TheDeclaration_ThenTheTwoMoves_EachWithItsLogLine() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(5,step.ListStatements.Count);
			Assert.IsNull(step.ListLogFormats[0],"No -- log: line for the table: the runner logs the statement itself.");
			string declaration=ForkSettingTables.CREATE_FORK_SETTING.Replace("\r\n","\n");
			StringAssert.StartsWith(declaration,"CREATE TABLE `"+TABLE+"` (");
			Assert.AreEqual("CREATE TABLE IF NOT EXISTS "+declaration.Substring("CREATE TABLE ".Length),step.ListStatements[0]);
			for(int i=1;i<5;i++) {
				Assert.IsNotNull(step.ListLogFormats[i],"Statement "+i+" logs only when it changed a row.");
			}
			string text=string.Join("\n",step.ListStatements);
			foreach(string name in new[] { CrmRefreshSetting.PrefName,CrmRefreshSetting.PrefNameActiveMinutes,CrmRefreshSetting.KEY_REFRESH_SECONDS,
				CrmRefreshSetting.KEY_ACTIVE_MINUTES })
			{
				StringAssert.Contains(text,"'"+name+"'");
			}
		}

		[TestMethod]
		public void Table_IsAForkTable_DeclaredOnce_AndTheTableClassMapsIt() {
			CollectionAssert.Contains(ForkTables.GetTableNames(),TABLE);
			Assert.IsInstanceOfType(ForkTables.GetSet(TABLE),typeof(ForkSettingTables));
			Assert.AreEqual("2026112911",new ForkSettingTables().Levels);
			Assert.IsNull(SchemaVerifier.GetReference().GetTable(TABLE),"Not Open Dental schema.");
			Assert.IsTrue(ForkTables.GetSchemaExceptions().Any(x => x.Table==TABLE && x.Kind==SchemaDifferenceKind.ExtraTable));
			SchemaTable schemaTable=ForkTables.GetSnapshot().GetTable(TABLE);
			Assert.AreEqual("MyISAM",schemaTable.Engine);
			Assert.AreEqual("utf8mb3",schemaTable.Charset);
			Assert.AreEqual("UNIQUE KEY",schemaTable.GetIndex("SettingKey").Kind,"One row per key.");
			Assert.AreEqual(TABLE,CrudTableAttribute.GetTableName(typeof(ForkSetting)).ToLowerInvariant());
			List<string> listFields=typeof(ForkSetting).GetFields(BindingFlags.Public|BindingFlags.Instance).Select(x => x.Name).ToList();
			CollectionAssert.AreEqual(listFields,schemaTable.Columns.Select(x => x.Name).ToList());
		}

		[TestMethod]
		public void AdoptionRule_ReadmeAndSpec_NameTheStepAndTable() {
			string json=File.ReadAllText(TestDb.FindRepoFile(@"tools\SyntheticData\allowed-differences.adoption.json"));
			StringAssert.Contains(json,"\"Kind\": \"TableAdded\", \"Table\": \""+TABLE+"\"");
			string readme=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md"));
			StringAssert.Contains(readme,"| 2026112911 | `db/migrations/"+ForkSettingTables.SQL_FILE_NAME+"`");
			StringAssert.Contains(readme,"The one exception to \"no rows of the program's own in Open Dental's tables\"");
			string spec=File.ReadAllText(TestDb.FindRepoFile(@"docs\specs\fork-settings-table.md"));
			StringAssert.Contains(spec,"2026112911");
			StringAssert.Contains(spec,ForkSettingTables.SQL_FILE_NAME);
			string initSql=File.ReadAllText(TestDb.FindRepoFile(@"db\init\new-database.sql"));
			StringAssert.Contains(initSql,ForkSettingTables.CREATE_FORK_SETTING.Replace("\r\n","\n")+";","new-database.sql has the table.");
			Assert.IsFalse(initSql.Contains("'"+CrmRefreshSetting.PrefName+"'"),"A new database has no CRM preference row.");
		}
		#endregion Declarations (no database)

		#region The step on scratch databases
		///<summary>A database with the CRM's two preference rows (one of them twice, as preference has no unique key) and two others: the values move
		///to forksetting with DateTEdit 0001-01-01, the CRM rows leave preference, the others stay; a second run changes nothing.</summary>
		[TestMethod]
		public void Step_MovesTheCrmRows_LeavesTheOthers_AndASecondRunChangesNothing() {
			RunOnScratch("move",new[] {
				"('ForkCrmRefreshSeconds','45')","('ForkCrmRefreshSeconds','90')","('ForkCrmPollActiveMinutes','20')",
				"('ForkInventoryTrackingEnabled','1')","('DataBaseVersion','24.3.63.0')" },(context,database) => {
				Assert.AreEqual(5,context.ListChanges.Count,string.Join("\r\n",context.ListChanges));
				StringAssert.Contains(context.ListChanges[1],"Moved the CRM setting ForkCrmRefreshSeconds from preference to forksetting CrmRefreshSeconds");
				StringAssert.Contains(context.ListChanges[3],"Deleted the preference row ForkCrmRefreshSeconds, now in forksetting (2 row(s))");
				Assert.AreEqual("CrmRefreshSeconds=90|0001-01-01 00:00:00;CrmPollActiveMinutes=20|0001-01-01 00:00:00",GetForkSettings(),
					"The value of the highest PrefNum.");
				Assert.AreEqual("DataBaseVersion,ForkInventoryTrackingEnabled",GetPrefNames());
				SchemaVerifyResult result=ForkTables.VerifyDatabase(database);
				Assert.AreEqual(0,result.ListDifferences.Count(x => x.Table==TABLE),result.GetReport());
				ForkMigrationContext contextAgain=new ForkMigrationContext(database);
				GetStep().Apply(contextAgain);
				Assert.AreEqual(1,contextAgain.ListChanges.Count,"Only the CREATE TABLE IF NOT EXISTS line: "+string.Join("\r\n",contextAgain.ListChanges));
				Assert.AreEqual("CrmRefreshSeconds=90|0001-01-01 00:00:00;CrmPollActiveMinutes=20|0001-01-01 00:00:00",GetForkSettings());
			});
		}

		///<summary>An Open Dental database has neither row: only the table is created (empty), and preference is left exactly as it was.</summary>
		[TestMethod]
		public void Step_OnAnOpenDentalDatabase_OnlyCreatesTheTable() {
			RunOnScratch("od",new[] { "('DataBaseVersion','25.3.48.0')","('ProgramVersion','25.3.48.0')" },(context,database) => {
				Assert.AreEqual(1,context.ListChanges.Count,string.Join("\r\n",context.ListChanges));
				Assert.AreEqual("",GetForkSettings());
				Assert.AreEqual("DataBaseVersion,ProgramVersion",GetPrefNames());
			},isChecksumKept:true);
		}

		///<summary>A row already in forksetting wins over the preference row, which is still deleted (its value is in forksetting).</summary>
		[TestMethod]
		public void Step_ARowAlreadyInForkSetting_Wins() {
			RunOnScratch("wins",new[] { "('ForkCrmRefreshSeconds','90')" },(context,database) => {
				Assert.AreEqual("CrmRefreshSeconds=30|2026-11-29 08:00:00",GetForkSettings());
				Assert.AreEqual("",GetPrefNames());
			},sqlBefore:"INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) VALUES ('CrmRefreshSeconds','30','2026-11-29 08:00:00')");
		}

		///<summary>Runs the step on a new scratch database holding preference (the 26.2 reference's definition) with the rows given, after sqlBefore
		///(run once the table exists), then assertions; drops the database.</summary>
		private static void RunOnScratch(string purpose,string[] arrayPrefRows,Action<ForkMigrationContext,string> actionAssert,string sqlBefore=null,
			bool isChecksumKept=false)
		{
			string skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database=TestDb.ScratchName("forkset_"+purpose);
			TestDb.Recreate(database);
			try {
				using(MySqlConnection connection=TestDb.OpenServer()) {
					TestDb.Exec(connection,"USE `"+database+"`");
					TestDb.Exec(connection,GetReferenceCreate("preference"));
					TestDb.Exec(connection,"INSERT INTO preference (PrefName,ValueString) VALUES "+string.Join(",",arrayPrefRows));
					if(sqlBefore!=null) {
						TestDb.Exec(connection,ForkSettingTables.CREATE_FORK_SETTING);
						TestDb.Exec(connection,sqlBefore);
					}
				}
				Dictionary<string,string> dictBefore=TestDb.ChecksumAllTables(database,TABLE);
				TestDb.Connect(database);
				ForkMigrationContext context=new ForkMigrationContext(database);
				GetStep().Apply(context);
				actionAssert(context,database);
				if(isChecksumKept) {
					CollectionAssert.AreEquivalent(dictBefore.ToList(),TestDb.ChecksumAllTables(database,TABLE).ToList(),"preference unchanged.");
				}
			}
			finally {
				TestDb.Drop(database);
			}
		}

		private static string GetReferenceCreate(string table) {
			Match match=Regex.Match(SchemaVerifier.ReadReferenceDdl(),@"CREATE TABLE `"+table+@"` \(.*?\) ENGINE=[^;]*;",RegexOptions.Singleline);
			Assert.IsTrue(match.Success,table);
			return match.Value;
		}

		///<summary>"Key=Value|DateTEdit" of every forksetting row, in row order, joined by ';'.</summary>
		private static string GetForkSettings() {
			return string.Join(";",DataCore.GetTable("SELECT SettingKey,SettingValue,DATE_FORMAT(DateTEdit,'%Y-%m-%d %H:%i:%s') FROM forksetting "
				+"ORDER BY ForkSettingNum").Rows.Cast<System.Data.DataRow>().Select(x => x[0]+"="+x[1]+"|"+x[2]));
		}

		private static string GetPrefNames() {
			return string.Join(",",DataCore.GetTable("SELECT PrefName FROM preference ORDER BY PrefName").Rows.Cast<System.Data.DataRow>()
				.Select(x => x[0].ToString()));
		}
		#endregion The step on scratch databases

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==ForkSettingTables.LEVEL);
		}
	}
}
