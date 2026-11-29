// API-PERMS (docs/specs/openpms-api-permissions.md): fork migration step 2026112801 gives the OpenPMS API's new permissions to the user groups
// that hold their stand-ins, on synthetic user groups and on the user groups of db/init/new-database.sql, each run twice. The scratch databases
// are named apiperms_<run>_<purpose> and dropped afterwards. Synthetic data only.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace ForkMigrationTests {
	[TestClass]
	public class ApiPermissionGrantStepTests {
		private const string PREFIX="apiperms_";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id;

		[TestMethod]
		public void Step_HasItsDatedLevel_InTheFeatureSteps() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			ForkMigrationStep step=listSteps.Single(x => x is ApiPermissionGrantStep);
			Assert.AreEqual(2026112801,step.Level);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.IsTrue(step.GetType().Namespace.EndsWith(".FeatureSteps"),"A feature data step, not an Open Dental schema step.");
			Assert.IsTrue(listSteps.Where(x => x.Level<2026112801).All(x => x.Level<=2026112459),"Above every earlier level.");
		}

		///<summary>Synthetic user groups: one with each stand-in, one with both commlog permissions, one that has the new permission already (with a
		///date limit, which stays), one with ChanSpy only, one with nothing of these. The step inserts exactly the planned rows (FKey 0, no date limit),
		///logs one line per permission, a second run inserts nothing, and a database whose ForkMigrationsApplied holds the level is skipped.</summary>
		[TestMethod]
		public void Step_GrantsTheStandInGroups_Once_AndLeavesEverythingElse() {
			RequireServer();
			string database=CreateScratch("synthetic");
			try {
				CreateTables();
				InsertRows((101,EnumPermType.CommlogCreate,0),(102,EnumPermType.CommlogEdit,30),(103,EnumPermType.CommlogCreate,0),(103,EnumPermType.CommlogEdit,0),
					(104,EnumPermType.CommlogEdit,0),(104,EnumPermType.CommContacts,7),(105,EnumPermType.EServicesSetup,0),(106,EnumPermType.UserQuery,0),
					(107,EnumPermType.ChanSpy,0),(108,EnumPermType.Setup,0),(108,EnumPermType.SecurityAdmin,0));
				string checksumBefore=Checksum();
				long countBefore=Count("grouppermission");
				List<string> listLog=RunStep(database);
				CollectionAssert.AreEqual(new[] {
						"Granted CommContacts to 3 user group(s) with CommlogCreate or CommlogEdit",
						"Granted WorkflowSetup to 1 user group(s) with EServicesSetup",
						"Granted AnalyticsDrillDown to 1 user group(s) with UserQuery" },
					listLog.ToArray(),string.Join("\r\n",listLog));
				Assert.AreEqual(countBefore+5,Count("grouppermission"));
				CollectionAssert.AreEqual(new long[] { 101,102,103,104 },Groups(EnumPermType.CommContacts));
				CollectionAssert.AreEqual(new long[] { 105 },Groups(EnumPermType.WorkflowSetup));
				CollectionAssert.AreEqual(new long[] { 106 },Groups(EnumPermType.AnalyticsDrillDown));
				Assert.AreEqual(0,Count("grouppermission WHERE PermType="+(int)EnumPermType.CallRecordingListen),"No upgrade grant for recordings.");
				Assert.AreEqual(1,Count("grouppermission WHERE UserGroupNum=104 AND PermType="+(int)EnumPermType.CommContacts),"Not duplicated.");
				Assert.AreEqual("7",DataCore.GetScalar("SELECT NewerDays FROM grouppermission WHERE UserGroupNum=104 AND PermType="+(int)EnumPermType.CommContacts),
					"An existing row is not touched.");
				//Every added row: FKey 0, no date limit, also where the stand-in had one (group 102's Commlog Edit, 30 days).
				Assert.AreEqual(5,Count("grouppermission WHERE PermType IN ("+string.Join(",",ApiPermissionGrants.ArrayPermTypes.Select(x => (int)x))+") "
					+"AND UserGroupNum<>104 AND FKey=0 AND NewerDays=0 AND NewerDate='0001-01-01'"));
				Assert.AreEqual(checksumBefore,Checksum("WHERE PermType NOT IN ("+string.Join(",",ApiPermissionGrants.ArrayPermTypes.Select(x => (int)x))+") "
					+"OR (UserGroupNum=104 AND PermType="+(int)EnumPermType.CommContacts+")"),"No other row changed.");
				//A second run inserts nothing.
				Assert.AreEqual(0,ApiPermissionGrants.Run().Count);
				Assert.AreEqual(countBefore+5,Count("grouppermission"));
				//Once per database: with its level in ForkMigrationsApplied the step skips, so a grant an administrator removed is not given back.
				DataCore.NonQ("DELETE FROM grouppermission WHERE UserGroupNum=101 AND PermType="+(int)EnumPermType.CommContacts);
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString,Comments) VALUES ('ForkMigrationsApplied','2026112451,2026112801',NULL)");
				Assert.AreEqual(0,RunStep(database).Count);
				Assert.AreEqual(0,Count("grouppermission WHERE UserGroupNum=101 AND PermType="+(int)EnumPermType.CommContacts));
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>The user groups of db/init/new-database.sql, as the file has them. After the grants every group with a stand-in holds its new
		///permission (the grants inserted them, or the file already has them once it is regenerated), no group holds CallRecordingListen, and a second
		///run inserts nothing.</summary>
		[TestMethod]
		public void Grants_OnTheNewDatabaseGroups_EveryStandInGroupEndsWithItsPermission() {
			RequireServer();
			string database=CreateScratch("new");
			try {
				string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false));
				DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `grouppermission` ("));
				DataCore.NonQ(ExtractStatement(sql,"INSERT INTO `grouppermission` ("));
				DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `preference` ("));
				ApiPermissionGrants.Run();
				List<(long UserGroupNum,int PermType)> listRows=ApiPermissionGrants.ReadRows();
				foreach(ApiPermissionGrants.Rule rule in ApiPermissionGrants.ArrayRules) {
					List<long> listSourceGroups=ApiPermissionGrants.GetSourceGroups(listRows,rule.PermType);
					CollectionAssert.IsSubsetOf(listSourceGroups,Groups(rule.PermType),rule.PermType+" for every group with "+string.Join(" or ",rule.ArraySourcePermTypes));
				}
				Assert.IsTrue(Groups(EnumPermType.CommContacts).Count>0,"The new database's groups that may write commlogs get the contacts.");
				Assert.AreEqual(0,Count("grouppermission WHERE PermType="+(int)EnumPermType.CallRecordingListen));
				Assert.AreEqual(0,ApiPermissionGrants.Run().Count,"A second run inserts nothing.");
			}
			finally {
				DropScratch(database);
			}
		}

		#region Helpers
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

		private static void DropScratch(string name) {
			if(!name.StartsWith(PREFIX,StringComparison.Ordinal)) {
				throw new ArgumentException("These tests only drop databases whose name starts with "+PREFIX);
			}
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+name+"`");
			}
		}

		///<summary>grouppermission and preference exactly as db/init/new-database.sql creates them, empty.</summary>
		private static void CreateTables() {
			string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false));
			DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `grouppermission` ("));
			DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `preference` ("));
		}

		private static void InsertRows(params (long UserGroupNum,EnumPermType PermType,int NewerDays)[] arrayRows) {
			foreach((long userGroupNum,EnumPermType permType,int newerDays) in arrayRows) {
				DataCore.NonQ("INSERT INTO grouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES('0001-01-01',"+POut.Int(newerDays)+","
					+POut.Long(userGroupNum)+","+POut.Int((int)permType)+",0)");
			}
		}

		private static List<string> RunStep(string database) {
			ForkMigrationContext context=new ForkMigrationContext(database);
			new ApiPermissionGrantStep().Apply(context);
			return context.ListChanges.ToList();
		}

		///<summary>The user groups that have a row of the permission, in UserGroupNum order.</summary>
		private static List<long> Groups(EnumPermType permType) {
			return ApiPermissionGrants.ReadRows().Where(x => x.PermType==(int)permType).Select(x => x.UserGroupNum).Distinct().OrderBy(x => x).ToList();
		}

		private static long Count(string tableAndWhere) {
			return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM "+tableAndWhere));
		}

		///<summary>The number of the selected grouppermission rows and a checksum of every column of them.</summary>
		private static string Checksum(string where="") {
			return DataCore.GetScalar("SELECT CONCAT(COUNT(*),'-',IFNULL(SUM(CRC32(CONCAT_WS('|',GroupPermNum,NewerDate,NewerDays,UserGroupNum,PermType,FKey))),0)) "
				+"FROM grouppermission "+where);
		}

		///<summary>The statement of the init file that starts with start, up to the semicolon that ends a line.</summary>
		private static string ExtractStatement(string sql,string start) {
			int index=sql.IndexOf(start,StringComparison.Ordinal);
			Assert.IsTrue(index>=0,"db/init/new-database.sql has no "+start);
			int indexEnd=index;
			while(true) {
				indexEnd=sql.IndexOf(';',indexEnd);
				Assert.IsTrue(indexEnd>=0,"No end of "+start);
				if(indexEnd+1>=sql.Length || sql[indexEnd+1]=='\n' || sql[indexEnd+1]=='\r') {
					break;
				}
				indexEnd++;
			}
			return sql.Substring(index,indexEnd+1-index);
		}
		#endregion Helpers
	}
}
