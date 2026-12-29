// YEARLY-MAX (docs/specs/yearly-maximum-mark.md): fork migration step 2026122901, the SQL step that creates the table of the limits that are separate
// from the yearly maximum, benefityearlymax. Its statement is held to the ForkTableSet declaration character for character; on a scratch database the
// table is created as declared, a benefit is decided once, and a second run changes nothing. The scratch databases are named benymax_<run>_<purpose>
// and dropped afterwards.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace ForkMigrationTests {
	[TestClass]
	public class BenefitYearlyMaxStepTests {
		private const string PREFIX="benymax_";
		private const string TABLE="benefityearlymax";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id;

		#region Declarations (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_WithItsDatedLevel_AboveEveryEarlierStep() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(BenefitYearlyMaxTables.LEVEL,step.Level);
			Assert.AreEqual(BenefitYearlyMaxTables.SQL_FILE_NAME,step.FileName);
			Assert.AreEqual("A limit that is separate from the yearly maximum: add the benefityearlymax table, which keeps what staff decided",step.Name);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.AreEqual(1,listSteps.Count(x => x.Level>=2026122901 && x.Level<=2026122909),"One step of the package's range.");
			Assert.IsTrue(listSteps.Where(x => x.Level!=step.Level).All(x => x.Level<step.Level || x.Level>2026122909),"Above every earlier level.");
		}

		[TestMethod]
		public void Statement_IsTheForkTableDeclaration_CharacterForCharacter() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(1,step.ListStatements.Count);
			Assert.IsNull(step.ListLogFormats[0],"No -- log: line: the runner logs the statement itself.");
			string declaration=BenefitYearlyMaxTables.CREATE_BENEFIT_YEARLY_MAX.Replace("\r\n","\n");
			StringAssert.StartsWith(declaration,"CREATE TABLE `"+TABLE+"` (");
			Assert.AreEqual("CREATE TABLE IF NOT EXISTS "+declaration.Substring("CREATE TABLE ".Length),step.ListStatements[0]);
		}

		[TestMethod]
		public void Table_IsAForkTable_DeclaredOnce_AndTheTableClassMapsIt() {
			CollectionAssert.Contains(ForkTables.GetTableNames(),TABLE);
			Assert.IsInstanceOfType(ForkTables.GetSet(TABLE),typeof(BenefitYearlyMaxTables));
			Assert.IsNull(SchemaVerifier.GetReference().GetTable(TABLE),"Not Open Dental schema.");
			Assert.IsTrue(ForkTables.GetSchemaExceptions().Any(x => x.Table==TABLE && x.Kind==SchemaDifferenceKind.ExtraTable));
			SchemaTable schemaTable=ForkTables.GetSnapshot().GetTable(TABLE);
			Assert.AreEqual("MyISAM",schemaTable.Engine);
			Assert.AreEqual("utf8mb3",schemaTable.Charset);
			Assert.AreEqual("UNIQUE KEY",schemaTable.GetIndex("BenefitNum").Kind,"A benefit is decided once.");
			List<string> listFields=typeof(BenefitYearlyMax).GetFields(BindingFlags.Public|BindingFlags.Instance).Select(x => x.Name).ToList();
			CollectionAssert.AreEqual(listFields,schemaTable.Columns.Select(x => x.Name).ToList(),"BenefitYearlyMax reads every column.");
		}

		[TestMethod]
		public void AdoptionRule_ReadmeAndSpec_NameTheStepAndTable() {
			string json=File.ReadAllText(TestDb.FindRepoFile(@"tools\SyntheticData\allowed-differences.adoption.json"));
			StringAssert.Contains(json,"\"Kind\": \"TableAdded\", \"Table\": \""+TABLE+"\"");
			string readme=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md"));
			StringAssert.Contains(readme,"| 2026122901 | `db/migrations/"+BenefitYearlyMaxTables.SQL_FILE_NAME+"`");
			string spec=File.ReadAllText(TestDb.FindRepoFile(@"docs\specs\yearly-maximum-mark.md"));
			StringAssert.Contains(spec,"2026122901");
			StringAssert.Contains(spec,"db/migrations/"+BenefitYearlyMaxTables.SQL_FILE_NAME);
			string initSql=File.ReadAllText(TestDb.FindRepoFile(@"db\init\new-database.sql"));
			StringAssert.Contains(initSql,BenefitYearlyMaxTables.CREATE_BENEFIT_YEARLY_MAX.Replace("\r\n","\n")+";","new-database.sql has the table.");
		}
		#endregion Declarations (no database)

		#region The step on a scratch database
		[TestMethod]
		public void Step_CreatesTheTableAsDeclared_AndASecondRunChangesNothing() {
			string skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database=PREFIX+_runId+"_empty";
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+database+"`");
				TestDb.Exec(connection,"CREATE DATABASE `"+database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			}
			try {
				TestDb.Connect(database);
				ForkMigrationContext context=new ForkMigrationContext(database);
				GetStep().Apply(context);
				Assert.AreEqual(1,context.ListChanges.Count,string.Join("\r\n",context.ListChanges));
				SchemaVerifyResult result=ForkTables.VerifyDatabase(database);
				Assert.AreEqual(0,result.ListDifferences.Count(x => x.Table==TABLE),result.GetReport());
				DataCore.NonQ("INSERT INTO benefityearlymax (BenefitNum,BenefitDateTEntry,IsSeparate) VALUES (11,'2026-12-01 08:30:00',1)");
				string createBefore=DataCore.GetTable("SHOW CREATE TABLE benefityearlymax").Rows[0][1].ToString();
				GetStep().Apply(new ForkMigrationContext(database));
				Assert.AreEqual(createBefore,DataCore.GetTable("SHOW CREATE TABLE benefityearlymax").Rows[0][1].ToString());
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM benefityearlymax"),"A second run keeps the rows.");
				string error=null;
				try {
					DataCore.NonQ("INSERT INTO benefityearlymax (BenefitNum,BenefitDateTEntry,IsSeparate) VALUES (11,'2026-12-01 08:30:00',1)");
				}
				catch(Exception ex) {
					error=ex.GetBaseException().Message;
				}
				Assert.IsNotNull(error,"A benefit is decided once.");
				StringAssert.Contains(error,"Duplicate");
			}
			finally {
				using(MySqlConnection connection=TestDb.OpenServer()) {
					TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+database+"`");
				}
			}
		}
		#endregion The step on a scratch database

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==BenefitYearlyMaxTables.LEVEL);
		}
	}
}
