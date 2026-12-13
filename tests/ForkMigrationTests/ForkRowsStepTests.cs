// FORK-ROWS (docs/specs/fork-rows.md): fork migration steps 2026121241 (forkgrouppermission: the grants of the program's own permissions move
// out of grouppermission) and 2026121242 (forkreleasepart: the published release is copied out of documentmisc, which keeps it). Each statement
// that creates a table is held to its ForkTableSet declaration character for character; on scratch databases the grants move with their dates
// and FKeys, a run cut off after the copy ends the same when run again, a copied release downloads from the new table, and a second run changes
// nothing. The scratch databases are named forkrows_<run>_<purpose> and dropped afterwards. Synthetic rows and files only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace ForkMigrationTests {
	[TestClass]
	public class ForkRowsStepTests {
		private const string PREFIX="forkrows_";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id;

		#region Declarations (no database)
		[TestMethod]
		public void Steps_AreTheSqlFiles_WithTheirDatedLevels_AboveEveryEarlierStep() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep stepGrants=GetStep(ForkPermissionTables.LEVEL);
			SqlForkMigrationStep stepRelease=GetStep(ForkReleaseTables.LEVEL);
			Assert.AreEqual(2026121241,stepGrants.Level);
			Assert.AreEqual(2026121242,stepRelease.Level);
			Assert.AreEqual("2026121241_fork_group_permissions.sql",stepGrants.FileName);
			Assert.AreEqual(ForkPermissionTables.SQL_FILE_NAME,stepGrants.FileName);
			Assert.AreEqual("2026121242_fork_release_parts.sql",stepRelease.FileName);
			Assert.AreEqual(ForkReleaseTables.SQL_FILE_NAME,stepRelease.FileName);
			Assert.AreEqual("Permissions: add the forkgrouppermission table and move the program's own permission grants (PermType 10000 and up) into it, "
				+"out of Open Dental's grouppermission table",stepGrants.Name);
			Assert.AreEqual("Release channel: add the forkreleasepart table and copy the published release into it",stepRelease.Name);
			ForkMigrationRunner.ValidateStep(stepGrants);
			ForkMigrationRunner.ValidateStep(stepRelease);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.IsTrue(listSteps.Where(x => x.Level<2026121241).All(x => x.Level<=2026121240),"Above every earlier level.");
			//Every grant step runs before the move, so its rows move too.
			foreach(long levelGrant in new long[] { 2026110206,2026112303,ApiPermissionGrants.LEVEL,CallRecordingListenGrant.LEVEL,PatientServicesSetupGrant.LEVEL }) {
				Assert.IsTrue(levelGrant<ForkPermissionTables.LEVEL,levelGrant.ToString());
			}
		}

		[TestMethod]
		public void FirstStatements_AreTheForkTableDeclarations_CharacterForCharacter() {
			AssertDeclaration(GetStep(ForkPermissionTables.LEVEL),ForkPermissionTables.CREATE_FORK_GROUP_PERMISSION,ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION);
			AssertDeclaration(GetStep(ForkReleaseTables.LEVEL),ForkReleaseTables.CREATE_FORK_RELEASE_PART,ForkReleaseTables.TABLE_FORK_RELEASE_PART);
			SqlForkMigrationStep stepGrants=GetStep(ForkPermissionTables.LEVEL);
			Assert.AreEqual(3,stepGrants.ListStatements.Count,"Create, copy, delete.");
			StringAssert.StartsWith(stepGrants.ListLogFormats[1],"Moved ");
			StringAssert.StartsWith(stepGrants.ListLogFormats[2],"Deleted ");
			SqlForkMigrationStep stepRelease=GetStep(ForkReleaseTables.LEVEL);
			Assert.AreEqual(5,stepRelease.ListStatements.Count,"Create, then one copy per part type.");
			Assert.IsFalse(stepRelease.ListStatements.Any(x => x.StartsWith("DELETE",StringComparison.OrdinalIgnoreCase)),"Step B deletes nothing.");
		}

		[TestMethod]
		public void Tables_AreForkTables_DeclaredOnce_AndTheTableClassesMapThem() {
			AssertForkTable(ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION,typeof(ForkPermissionTables),typeof(ForkGroupPermission));
			AssertForkTable(ForkReleaseTables.TABLE_FORK_RELEASE_PART,typeof(ForkReleaseTables),typeof(ForkReleasePart));
			SchemaTable schemaTablePart=ForkTables.GetSnapshot().GetTable(ForkReleaseTables.TABLE_FORK_RELEASE_PART);
			Assert.AreEqual("UNIQUE KEY",schemaTablePart.GetIndex("PartTypeFileName").Kind,"One row of a name per part type: a second run copies nothing.");
			SchemaTable schemaTablePerm=ForkTables.GetSnapshot().GetTable(ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION);
			CollectionAssert.AreEqual(SchemaVerifier.GetReference().GetTable("grouppermission").Columns.Skip(1).Select(x => x.Name+" "+x.Definition).ToList(),
				schemaTablePerm.Columns.Skip(1).Select(x => x.Name+" "+x.Definition).ToList(),"grouppermission's columns, so a grant reads the same from either table.");
		}

		[TestMethod]
		public void AdoptionRules_Readme_Spec_AndInitFile_NameTheStepsAndTables() {
			string json=File.ReadAllText(TestDb.FindRepoFile(@"tools\SyntheticData\allowed-differences.adoption.json"));
			string readme=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md"));
			string spec=File.ReadAllText(TestDb.FindRepoFile(@"docs\specs\fork-rows.md"));
			string initSql=File.ReadAllText(TestDb.FindRepoFile(@"db\init\new-database.sql"));
			foreach((long level,string fileName,string table,string declaration) in new[] {
				(ForkPermissionTables.LEVEL,ForkPermissionTables.SQL_FILE_NAME,ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION,ForkPermissionTables.CREATE_FORK_GROUP_PERMISSION),
				(ForkReleaseTables.LEVEL,ForkReleaseTables.SQL_FILE_NAME,ForkReleaseTables.TABLE_FORK_RELEASE_PART,ForkReleaseTables.CREATE_FORK_RELEASE_PART) })
			{
				StringAssert.Contains(json,"\"Kind\": \"TableAdded\", \"Table\": \""+table+"\"");
				StringAssert.Contains(readme,"| "+level+" | `db/migrations/"+fileName+"`");
				StringAssert.Contains(spec,table);
				StringAssert.Contains(initSql,declaration.Replace("\r\n","\n")+";","new-database.sql has the table.");
			}
			Assert.IsFalse(initSql.Contains("INSERT INTO `grouppermission`") && GetInsertRows(initSql,"grouppermission").Any(x => x.permType>=ForkEnums.FIRST_VALUE),
				"No grant of the program's own permissions in grouppermission.");
			Assert.IsTrue(GetInsertRows(initSql,ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION).All(x => x.permType>=ForkEnums.FIRST_VALUE));
			Assert.IsTrue(GetInsertRows(initSql,ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION).Count>0,"The new database's grants of the program's permissions.");
		}
		#endregion Declarations (no database)

		#region Step 2026121241 on scratch databases
		///<summary>Grants of the program's permissions move with their dates and FKeys, two equal rows stay two, Open Dental's rows are untouched,
		///and a second run changes nothing.</summary>
		[TestMethod]
		public void Grants_MoveWithTheirColumns_EqualRowsStayTwo_OthersUntouched_SecondRunNoChange() {
			RequireServer();
			string database=CreateScratch("grants");
			try {
				CreateFromInitFile("grouppermission");
				InsertGrants((1,24,0,"0001-01-01",0),(1,10000,0,"0001-01-01",0),(2,10200,7,"0001-01-01",0),(2,10200,7,"0001-01-01",0),(3,10150,0,"2026-01-02",0),
					(3,13,0,"0001-01-01",30),(4,10206,0,"0001-01-01",5));
				string checksumOd=Checksum("grouppermission","WHERE PermType<10000");
				List<string> listLog=RunStep(database,ForkPermissionTables.LEVEL);
				CollectionAssert.Contains(listLog,"Moved 5 grant(s) of the program's own permissions from grouppermission to forkgrouppermission");
				CollectionAssert.Contains(listLog,"Deleted 5 grant(s) of the program's own permissions from grouppermission, now in forkgrouppermission");
				Assert.AreEqual(checksumOd,Checksum("grouppermission",""),"Only Open Dental's rows are left, each unchanged.");
				CollectionAssert.AreEqual(new[] { "1|10000|0|0001-01-01|0","2|10200|7|0001-01-01|0","2|10200|7|0001-01-01|0","3|10150|0|2026-01-02|0","4|10206|0|0001-01-01|5" },
					ReadForkGrants(),"In their old order, with their FKeys and dates.");
				string checksumFork=Checksum("forkgrouppermission","");
				List<string> listLogAgain=RunStep(database,ForkPermissionTables.LEVEL);
				Assert.IsFalse(listLogAgain.Any(x => x.StartsWith("Moved ") || x.StartsWith("Deleted ")),string.Join("\r\n",listLogAgain));
				Assert.AreEqual(checksumFork,Checksum("forkgrouppermission",""));
				Assert.AreEqual(checksumOd,Checksum("grouppermission",""));
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>A run cut off after the copy (the rows are in both tables) copies nothing the second time and deletes the old rows: the same end.
		///</summary>
		[TestMethod]
		public void Grants_ARunCutOffAfterTheCopy_EndsTheSameWhenRunAgain() {
			RequireServer();
			string database=CreateScratch("cutoff");
			try {
				CreateFromInitFile("grouppermission");
				InsertGrants((1,24,0,"0001-01-01",0),(1,10000,0,"0001-01-01",0),(2,10200,7,"0001-01-01",0),(2,10200,7,"0001-01-01",0));
				//The first two statements of the step: the table and the copy, then the run stops.
				SqlForkMigrationStep step=GetStep(ForkPermissionTables.LEVEL);
				DataCore.NonQ(step.ListStatements[0]);
				DataCore.NonQ(step.ListStatements[1]);
				Assert.AreEqual("3",DataCore.GetScalar("SELECT COUNT(*) FROM grouppermission WHERE PermType>=10000"),"Not yet deleted.");
				List<string> listLog=RunStep(database,ForkPermissionTables.LEVEL);
				Assert.IsFalse(listLog.Any(x => x.StartsWith("Moved ")),"Nothing copied twice.");
				CollectionAssert.Contains(listLog,"Deleted 3 grant(s) of the program's own permissions from grouppermission, now in forkgrouppermission");
				CollectionAssert.AreEqual(new[] { "1|10000|0|0001-01-01|0","2|10200|7|0001-01-01|0","2|10200|7|0001-01-01|0" },ReadForkGrants());
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM grouppermission"));
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>An Open Dental database has no grant of the program's numbers: step 2026121241 only creates its table, and step 2026121242 only
		///its own (no release row to copy); the shared check then finds nothing.</summary>
		[TestMethod]
		public void OnAnOpenDentalDatabase_EachStepOnlyCreatesItsTable() {
			RequireServer();
			string database=CreateScratch("od");
			try {
				CreateFromInitFile("grouppermission");
				CreateFromInitFile("documentmisc");
				InsertGrants((1,24,0,"0001-01-01",0),(2,13,0,"0001-01-01",0));
				DataCore.NonQ("INSERT INTO documentmisc (DateCreated,FileName,DocMiscType,RawBase64) VALUES ('2026-01-01','UpdateFiles.zip',0,'AAAA')");
				string checksumOd=Checksum("grouppermission","");
				List<string> listLog=RunStep(database,ForkPermissionTables.LEVEL).Concat(RunStep(database,ForkReleaseTables.LEVEL)).ToList();
				Assert.IsFalse(listLog.Any(x => x.StartsWith("Moved ") || x.StartsWith("Deleted ") || x.StartsWith("Copied ")),string.Join("\r\n",listLog));
				Assert.AreEqual(checksumOd,Checksum("grouppermission",""));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM forkgrouppermission"));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM forkreleasepart"));
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM documentmisc"));
				CollectionAssert.AreEqual(new List<string>(),ForkRowsCheck.GetProblems());
				SchemaVerifyResult result=ForkTables.VerifyDatabase(database);
				Assert.AreEqual(0,result.ListDifferences.Count(x => x.Table==ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION
					|| x.Table==ForkReleaseTables.TABLE_FORK_RELEASE_PART),result.GetReport());
			}
			finally {
				DropScratch(database);
			}
		}
		#endregion Step 2026121241 on scratch databases

		#region Step 2026121242 on a scratch database
		///<summary>The release rows of documentmisc (types 100 to 103) are copied to their part types, the newest row of a name kept, Open Dental's
		///own rows left out; documentmisc keeps every row, and a second run copies nothing. (A real publish copied and downloaded from the new
		///table: FORKROWSTests.ReleasePartDbTests.)</summary>
		[TestMethod]
		public void Release_RowsCopiedToTheirPartTypes_DocumentmiscKept_SecondRunCopiesNothing() {
			RequireServer();
			string database=CreateScratch("release");
			try {
				CreateFromInitFile("documentmisc");
				DataCore.NonQ("INSERT INTO documentmisc (DateCreated,FileName,DocMiscType,RawBase64) VALUES "
					+"('2026-01-01','UpdateFiles.zip',0,'AAAA'),"//Open Dental's, never copied.
					+"('2026-12-01','0001',101,'cDE='),('2026-12-01','0002',101,'cDI='),('2026-12-01','ForkRelease.manifest',100,'bTE='),"
					+"('2026-12-01','0001',103,'cjE='),('2026-12-01','ForkRuntime.manifest',102,'cm0='),"
					+"('2026-12-02','0001',101,'cDFi')");//A later row of the same name: the readers took the newest.
				string documentMiscBefore=DataCore.GetScalar("SELECT GROUP_CONCAT(DocMiscNum,':',DocMiscType,':',FileName,':',RawBase64 ORDER BY DocMiscNum) FROM documentmisc");
				List<string> listLog=RunStep(database,ForkReleaseTables.LEVEL);
				CollectionAssert.AreEqual(new[] {
					"Copied 1 segment(s) of the published runtime part from documentmisc to forkreleasepart",
					"Copied 1 manifest(s) of the published runtime part from documentmisc to forkreleasepart",
					"Copied 2 segment(s) of the published program part from documentmisc to forkreleasepart",
					"Copied 1 manifest(s) of the published program part from documentmisc to forkreleasepart" },
					listLog.Where(x => x.StartsWith("Copied ")).ToList());
				CollectionAssert.AreEqual(new[] { "3|0001|cjE=","2|ForkRuntime.manifest|cm0=","1|0001|cDFi","1|0002|cDI=","0|ForkRelease.manifest|bTE=" },
					DataCore.GetTable("SELECT PartType,FileName,RawBase64 FROM forkreleasepart ORDER BY ForkReleasePartNum").Select()
					.Select(x => x[0]+"|"+x[1]+"|"+x[2]).ToList(),"The order the program publishes in; the newest row of a name.");
				Assert.AreEqual(documentMiscBefore,DataCore.GetScalar("SELECT GROUP_CONCAT(DocMiscNum,':',DocMiscType,':',FileName,':',RawBase64 ORDER BY DocMiscNum) "
					+"FROM documentmisc"),"documentmisc keeps its rows.");
				string partsBefore=DataCore.GetScalar("SELECT GROUP_CONCAT(ForkReleasePartNum,':',PartType,':',FileName,':',RawBase64 ORDER BY ForkReleasePartNum) "
					+"FROM forkreleasepart");
				List<string> listLogAgain=RunStep(database,ForkReleaseTables.LEVEL);
				Assert.IsFalse(listLogAgain.Any(x => x.StartsWith("Copied ")),string.Join("\r\n",listLogAgain));
				Assert.AreEqual(partsBefore,DataCore.GetScalar("SELECT GROUP_CONCAT(ForkReleasePartNum,':',PartType,':',FileName,':',RawBase64 ORDER BY "
					+"ForkReleasePartNum) FROM forkreleasepart"));
			}
			finally {
				DropScratch(database);
			}
		}
		#endregion Step 2026121242 on a scratch database

		#region Helpers
		private static void AssertDeclaration(SqlForkMigrationStep step,string declarationRaw,string table) {
			string declaration=declarationRaw.Replace("\r\n","\n");
			StringAssert.StartsWith(declaration,"CREATE TABLE `"+table+"` (");
			Assert.AreEqual("CREATE TABLE IF NOT EXISTS "+declaration.Substring("CREATE TABLE ".Length),step.ListStatements[0]);
			Assert.IsNull(step.ListLogFormats[0],"No -- log: line: the runner logs the statement itself.");
		}

		private static void AssertForkTable(string table,Type typeSet,Type typeRow) {
			CollectionAssert.Contains(ForkTables.GetTableNames(),table);
			Assert.IsInstanceOfType(ForkTables.GetSet(table),typeSet);
			Assert.IsNull(SchemaVerifier.GetReference().GetTable(table),"Not Open Dental schema.");
			Assert.IsTrue(ForkTables.GetSchemaExceptions().Any(x => x.Table==table && x.Kind==SchemaDifferenceKind.ExtraTable));
			SchemaTable schemaTable=ForkTables.GetSnapshot().GetTable(table);
			Assert.AreEqual("MyISAM",schemaTable.Engine);
			Assert.AreEqual("utf8mb3",schemaTable.Charset);
			List<string> listFields=typeRow.GetFields(BindingFlags.Public|BindingFlags.Instance).Select(x => x.Name).ToList();
			CollectionAssert.AreEqual(listFields,schemaTable.Columns.Select(x => x.Name).ToList(),typeRow.Name+" reads every column.");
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

		///<summary>Drops a scratch database of these tests (TestDb.Drop keeps to its own prefix).</summary>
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

		private static void InsertGrants(params (long userGroupNum,int permType,long fKey,string newerDate,int newerDays)[] arrayGrants) {
			foreach((long userGroupNum,int permType,long fKey,string newerDate,int newerDays) in arrayGrants) {
				DataCore.NonQ("INSERT INTO grouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES ('"+newerDate+"',"+newerDays+","+userGroupNum+","
					+permType+","+fKey+")");
			}
		}

		///<summary>Every forkgrouppermission row as "UserGroupNum|PermType|FKey|NewerDate|NewerDays", in key order.</summary>
		private static List<string> ReadForkGrants() {
			return DataCore.GetTable("SELECT UserGroupNum,PermType,FKey,DATE_FORMAT(NewerDate,'%Y-%m-%d'),NewerDays FROM forkgrouppermission ORDER BY ForkGroupPermNum")
				.Select().Select(x => x[0]+"|"+x[1]+"|"+x[2]+"|"+x[3]+"|"+x[4]).ToList();
		}

		private static string Checksum(string table,string where) {
			return DataCore.GetScalar("SELECT CONCAT(COUNT(*),'-',IFNULL(SUM(CRC32(CONCAT_WS('|',NewerDate,NewerDays,UserGroupNum,PermType,FKey))),0)) FROM "+table+" "+where);
		}

		///<summary>The step as the library embeds it.</summary>
		private static SqlForkMigrationStep GetStep(long level) {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==level);
		}

		///<summary>Applies the step directly (not through the runner, which would record it), and returns its log lines.</summary>
		private static List<string> RunStep(string database,long level) {
			ForkMigrationContext context=new ForkMigrationContext(database);
			GetStep(level).Apply(context);
			return context.ListChanges.ToList();
		}

		///<summary>The (UserGroupNum, PermType) of each row of the table's INSERT in the init file; empty when it has none.</summary>
		private static List<(long userGroupNum,int permType)> GetInsertRows(string initSql,string table) {
			string start="INSERT INTO `"+table+"` (`";
			int index=initSql.IndexOf(start,StringComparison.Ordinal);
			if(index<0) {
				return new List<(long,int)>();
			}
			int indexValues=initSql.IndexOf(" VALUES",index,StringComparison.Ordinal);
			List<string> listColumns=initSql.Substring(index+start.Length-2,indexValues-index-start.Length+2).Trim().Trim('(',')').Split(',')
				.Select(x => x.Trim('`')).ToList();
			int indexEnd=initSql.IndexOf(";\n",indexValues,StringComparison.Ordinal);
			string values=initSql.Substring(indexValues+" VALUES".Length,indexEnd-indexValues-" VALUES".Length);
			int columnGroup=listColumns.IndexOf("UserGroupNum");
			int columnPerm=listColumns.IndexOf("PermType");
			return System.Text.RegularExpressions.Regex.Matches(values,@"\(([^()]*)\)").Cast<System.Text.RegularExpressions.Match>()
				.Select(x => x.Groups[1].Value.Split(','))
				.Select(x => (long.Parse(x[columnGroup].Trim()),int.Parse(x[columnPerm].Trim()))).ToList();
		}
		#endregion Helpers
	}
}
