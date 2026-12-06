// IMG-DISP-2 (docs/specs/xray-display-rendering.md 4.7): fork migration step 2026120201, the SQL step that creates the document pair table
// documentpair. Its statement is held to the ForkTableSet declaration character for character; on a scratch database the table is created as
// declared and a second run changes nothing. The scratch databases are named imgdisp_<run>_<purpose> and dropped afterwards.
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
	public class DocumentPairStepTests {
		private const string PREFIX="imgdisp_";
		private const string TABLE="documentpair";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id;

		#region Declarations (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_WithItsDatedLevel_AboveEveryEarlierStep() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(DocumentPairTables.LEVEL,step.Level);
			Assert.AreEqual(DocumentPairTables.SQL_FILE_NAME,step.FileName);
			Assert.AreEqual("Document pairs: add the documentpair table, which links an X-ray's 16-bit original to the sensor software's display image of it",
				step.Name);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.AreEqual(1,listSteps.Count(x => x.Level>=2026120201 && x.Level<=2026120209),"One step of the package's range.");
			Assert.IsTrue(listSteps.Where(x => x.Level!=step.Level).All(x => x.Level<step.Level || x.Level>2026120209),"Above every earlier level.");
		}

		[TestMethod]
		public void Statement_IsTheForkTableDeclaration_CharacterForCharacter() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(1,step.ListStatements.Count);
			Assert.IsNull(step.ListLogFormats[0],"No -- log: line: the runner logs the statement itself.");
			string declaration=DocumentPairTables.CREATE_DOCUMENT_PAIR.Replace("\r\n","\n");
			StringAssert.StartsWith(declaration,"CREATE TABLE `"+TABLE+"` (");
			Assert.AreEqual("CREATE TABLE IF NOT EXISTS "+declaration.Substring("CREATE TABLE ".Length),step.ListStatements[0]);
		}

		[TestMethod]
		public void Table_IsAForkTable_DeclaredOnce_AndTheTableClassMapsIt() {
			CollectionAssert.Contains(ForkTables.GetTableNames(),TABLE);
			Assert.IsInstanceOfType(ForkTables.GetSet(TABLE),typeof(DocumentPairTables));
			Assert.IsNull(SchemaVerifier.GetReference().GetTable(TABLE),"Not Open Dental schema.");
			Assert.IsTrue(ForkTables.GetSchemaExceptions().Any(x => x.Table==TABLE && x.Kind==SchemaDifferenceKind.ExtraTable));
			SchemaTable schemaTable=ForkTables.GetSnapshot().GetTable(TABLE);
			Assert.AreEqual("MyISAM",schemaTable.Engine);
			Assert.AreEqual("utf8mb3",schemaTable.Charset);
			Assert.AreEqual("UNIQUE KEY",schemaTable.GetIndex("DocNumOriginal").Kind,"A document is in one pair at most.");
			Assert.AreEqual("UNIQUE KEY",schemaTable.GetIndex("DocNumDisplay").Kind);
			Assert.AreEqual(TABLE,CrudTableAttribute.GetTableName(typeof(DocumentPair)).ToLowerInvariant());
			List<string> listFields=typeof(DocumentPair).GetFields(BindingFlags.Public|BindingFlags.Instance).Select(x => x.Name).ToList();
			CollectionAssert.AreEqual(listFields,schemaTable.Columns.Select(x => x.Name).ToList());
		}

		[TestMethod]
		public void AdoptionRule_ReadmeAndSpec_NameTheStepAndTable() {
			string json=File.ReadAllText(TestDb.FindRepoFile(@"tools\SyntheticData\allowed-differences.adoption.json"));
			StringAssert.Contains(json,"\"Kind\": \"TableAdded\", \"Table\": \""+TABLE+"\"");
			string readme=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md"));
			StringAssert.Contains(readme,"| 2026120201 | `db/migrations/"+DocumentPairTables.SQL_FILE_NAME+"`");
			string spec=File.ReadAllText(TestDb.FindRepoFile(@"docs\specs\xray-display-rendering.md"));
			StringAssert.Contains(spec,"2026120201");
			StringAssert.Contains(spec,DocumentPairTables.SQL_FILE_NAME);
			string initSql=File.ReadAllText(TestDb.FindRepoFile(@"db\init\new-database.sql"));
			StringAssert.Contains(initSql,DocumentPairTables.CREATE_DOCUMENT_PAIR.Replace("\r\n","\n")+";","new-database.sql has the table.");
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
				DataCore.NonQ("INSERT INTO documentpair (DocNumOriginal,DocNumDisplay,DateTCreated) VALUES (11,12,NOW())");
				string createBefore=DataCore.GetTable("SHOW CREATE TABLE documentpair").Rows[0][1].ToString();
				GetStep().Apply(new ForkMigrationContext(database));
				Assert.AreEqual(createBefore,DataCore.GetTable("SHOW CREATE TABLE documentpair").Rows[0][1].ToString());
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM documentpair"),"A second run keeps the rows.");
				string error=null;
				try {
					DataCore.NonQ("INSERT INTO documentpair (DocNumOriginal,DocNumDisplay,DateTCreated) VALUES (13,12,NOW())");
				}
				catch(Exception ex) {
					error=ex.GetBaseException().Message;
				}
				Assert.IsNotNull(error,"The working image is in one pair at most.");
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
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==DocumentPairTables.LEVEL);
		}
	}
}
