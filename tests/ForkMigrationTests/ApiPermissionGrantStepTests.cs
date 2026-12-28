// API-PERMS (docs/specs/openpms-api-permissions.md): fork migration step 2026112801 gives the OpenPMS API's new permissions to the user groups
// that hold their stand-ins, step 2026120520 gives Listen to Call Recordings to the user groups with Security Admin, and step 2026120701 (API-SET)
// gives Patient Services Setup to the user groups with Setup, on synthetic user groups and on the user groups of db/init/new-database.sql, each
// run twice. The scratch databases
// are named apiperms_<run>_<purpose> and dropped afterwards. Synthetic data only.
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
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace ForkMigrationTests {
	[TestClass]
	public class ApiPermissionGrantStepTests {
		private const string PREFIX="apiperms_";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id;

		///<summary>Since SQL-3 the step is the SQL file db/migrations/2026112801_api_permission_grants.sql, the first SQL step, with the C# step's
		///name, and each of its three statements logs the line ApiPermissionGrants.Describe gives.</summary>
		[TestMethod]
		public void Step_IsTheSqlFile_WithItsDatedLevelAndLogLines() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(2026112801,step.Level);
			Assert.AreEqual("2026112801_api_permission_grants.sql",step.FileName);
			Assert.AreEqual("OpenPMS API permissions: grant Communication Contacts, Workflow Setup and Analytics Drill Down to the groups with their stand-ins",
				step.Name,"The progress window shows the name the C# step had.");
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.AreEqual(1,listSteps.Count(x => x.Level==2026112801));
			Assert.IsTrue(listSteps.Where(x => x.Level<2026112801).All(x => x.Level<=2026112459),"Above every earlier level.");
			CollectionAssert.AreEqual(ApiPermissionGrants.ArrayPermTypes.Select(x => ApiPermissionGrants.Describe(x,7)).ToList(),
				step.ListLogFormats.Select(x => x.Replace(SqlForkMigrationStep.LOG_ROWS_PLACEHOLDER,"7")).ToList(),
				"One statement per rule, in the rules' order, each logging what Describe says.");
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
				long groupPermNumMax=PIn.Long(DataCore.GetScalar("SELECT MAX(GroupPermNum) FROM grouppermission"));
				List<ApiPermissionGrants.Grant> listPlan=ApiPermissionGrants.Plan(ApiPermissionGrants.ReadRows());
				List<string> listLog=RunStep(database);
				//The SQL inserts exactly Plan's rows, in Plan's order, which the adoption tools preview and check.
				CollectionAssert.AreEqual(listPlan.Select(x => x.UserGroupNum+":"+(int)x.PermType).ToList(),
					DataCore.GetTable("SELECT UserGroupNum,PermType FROM grouppermission WHERE GroupPermNum>"+POut.Long(groupPermNumMax)+" ORDER BY GroupPermNum")
						.Select().Select(x => x[0].ToString()+":"+x[1].ToString()).ToList());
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
				//A second run inserts nothing and logs nothing.
				Assert.AreEqual(0,RunStep(database).Count);
				Assert.AreEqual(countBefore+5,Count("grouppermission"));
				//Once per database: with its level in ForkMigrationsApplied the runner skips it, RunAll too, so a grant an administrator removed is not
				//given back.
				DataCore.NonQ("DELETE FROM grouppermission WHERE UserGroupNum=101 AND PermType="+(int)EnumPermType.CommContacts);
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString,Comments) VALUES ('ForkMigrationsApplied','2026112451,2026112801',NULL)");
				ForkMigrationResult result=ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=new List<ForkMigrationStep> { GetStep() },RunAll=true });
				Assert.AreEqual(0,result.ListStepsRun.Count);
				Assert.AreEqual(1,result.ListStepsSkipped.Count);
				Assert.AreEqual(0,Count("grouppermission WHERE UserGroupNum=101 AND PermType="+(int)EnumPermType.CommContacts));
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>The user groups of db/init/new-database.sql, as the file has them. After the grants every group with a stand-in holds its new
		///permission (the grants inserted them, or the file already has them once it is regenerated, in forkgrouppermission since FORK-ROWS), the step adds no CallRecordingListen row, and a
		///second run inserts nothing.</summary>
		[TestMethod]
		public void Grants_OnTheNewDatabaseGroups_EveryStandInGroupEndsWithItsPermission() {
			RequireServer();
			string database=CreateScratch("new");
			try {
				LoadNewDatabaseGrants();
				long countListenBefore=Count("grouppermission WHERE PermType="+(int)EnumPermType.CallRecordingListen);
				RunStep(database);
				List<(long UserGroupNum,int PermType)> listRows=ApiPermissionGrants.ReadRows();
				foreach(ApiPermissionGrants.Rule rule in ApiPermissionGrants.ArrayRules) {
					List<long> listSourceGroups=ApiPermissionGrants.GetSourceGroups(listRows,rule.PermType);
					CollectionAssert.IsSubsetOf(listSourceGroups,Groups(rule.PermType),rule.PermType+" for every group with "+string.Join(" or ",rule.ArraySourcePermTypes));
				}
				Assert.IsTrue(Groups(EnumPermType.CommContacts).Count>0,"The new database's groups that may write commlogs get the contacts.");
				Assert.AreEqual(countListenBefore,Count("grouppermission WHERE PermType="+(int)EnumPermType.CallRecordingListen),
					"Step 2026112801 grants no recordings (step 2026120520 does).");
				long countAfter=Count("grouppermission");
				Assert.AreEqual(0,RunStep(database).Count,"A second run logs nothing.");
				Assert.AreEqual(countAfter,Count("grouppermission"),"A second run inserts nothing.");
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>Owner, 2026-12-05: the Admin group gets Listen to Call Recordings by default. Synthetic user groups: two with Security Admin (one
		///with a date limit on it), one with Security Admin and the permission already (with a date limit, which stays), one with ChanSpy only, one
		///with Setup only. Step 2026120520 inserts exactly the planned rows (FKey 0, no date limit), logs one line, a second run inserts nothing, and
		///a database whose ForkMigrationsApplied holds the level is skipped.</summary>
		[TestMethod]
		public void ListenStep_GrantsTheSecurityAdminGroups_Once_AndLeavesEverythingElse() {
			RequireServer();
			string database=CreateScratch("listen");
			try {
				CreateTables();
				InsertRows((201,EnumPermType.SecurityAdmin,0),(202,EnumPermType.SecurityAdmin,30),(203,EnumPermType.SecurityAdmin,0),
					(203,EnumPermType.CallRecordingListen,7),(204,EnumPermType.ChanSpy,0),(205,EnumPermType.Setup,0));
				string checksumBefore=Checksum();
				long countBefore=Count("grouppermission");
				long groupPermNumMax=PIn.Long(DataCore.GetScalar("SELECT MAX(GroupPermNum) FROM grouppermission"));
				List<ApiPermissionGrants.Grant> listPlan=CallRecordingListenGrant.Plan(ApiPermissionGrants.ReadRows());
				List<string> listLog=RunStep(database,CallRecordingListenGrant.LEVEL);
				CollectionAssert.AreEqual(listPlan.Select(x => x.UserGroupNum+":"+(int)x.PermType).ToList(),
					DataCore.GetTable("SELECT UserGroupNum,PermType FROM grouppermission WHERE GroupPermNum>"+POut.Long(groupPermNumMax)+" ORDER BY GroupPermNum")
						.Select().Select(x => x[0].ToString()+":"+x[1].ToString()).ToList(),"The SQL inserts exactly Plan's rows, in Plan's order.");
				CollectionAssert.AreEqual(new[] { "Granted CallRecordingListen to 2 user group(s) with SecurityAdmin" },listLog.ToArray(),string.Join("\r\n",listLog));
				Assert.AreEqual(countBefore+2,Count("grouppermission"));
				CollectionAssert.AreEqual(new long[] { 201,202,203 },Groups(EnumPermType.CallRecordingListen));
				Assert.AreEqual(2,Count("grouppermission WHERE PermType="+(int)EnumPermType.CallRecordingListen+" AND UserGroupNum IN (201,202) "
					+"AND FKey=0 AND NewerDays=0 AND NewerDate='0001-01-01'"),"FKey 0 and no date limit, also where Security Admin had one (group 202).");
				Assert.AreEqual("7",DataCore.GetScalar("SELECT NewerDays FROM grouppermission WHERE UserGroupNum=203 AND PermType="+(int)EnumPermType.CallRecordingListen),
					"An existing row is not touched.");
				Assert.AreEqual(checksumBefore,Checksum("WHERE PermType<>"+(int)EnumPermType.CallRecordingListen+" OR UserGroupNum=203"),"No other row changed.");
				Assert.AreEqual(0,RunStep(database,CallRecordingListenGrant.LEVEL).Count,"A second run logs nothing.");
				Assert.AreEqual(countBefore+2,Count("grouppermission"),"A second run inserts nothing.");
				//Once per database: a grant an administrator removed is not given back.
				DataCore.NonQ("DELETE FROM grouppermission WHERE UserGroupNum=201 AND PermType="+(int)EnumPermType.CallRecordingListen);
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString,Comments) VALUES ('ForkMigrationsApplied','2026120510,2026120520',NULL)");
				ForkMigrationResult result=ForkMigrationRunner.Run(new ForkMigrationOptions {
					ListSteps=new List<ForkMigrationStep> { GetStep(CallRecordingListenGrant.LEVEL) },RunAll=true });
				Assert.AreEqual(0,result.ListStepsRun.Count);
				Assert.AreEqual(1,result.ListStepsSkipped.Count);
				Assert.AreEqual(0,Count("grouppermission WHERE UserGroupNum=201 AND PermType="+(int)EnumPermType.CallRecordingListen));
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>The user groups of db/init/new-database.sql: every group with Security Admin (the Admin group) holds Listen to Call Recordings
		///after the step, which the regenerated file has already, so the step then adds nothing.</summary>
		[TestMethod]
		public void ListenGrant_OnTheNewDatabaseGroups_TheAdminGroupHoldsIt() {
			RequireServer();
			string database=CreateScratch("listennew");
			try {
				LoadNewDatabaseGrants();
				List<long> listAdminGroups=CallRecordingListenGrant.GetSourceGroups(ApiPermissionGrants.ReadRows());
				Assert.IsTrue(listAdminGroups.Count>0,"The new database has an Admin group with Security Admin.");
				CollectionAssert.IsSubsetOf(listAdminGroups,Groups(EnumPermType.CallRecordingListen),"The regenerated file gives the Admin group recordings.");
				long countBefore=Count("grouppermission");
				Assert.AreEqual(0,RunStep(database,CallRecordingListenGrant.LEVEL).Count,"The file has the step's rows already.");
				Assert.AreEqual(countBefore,Count("grouppermission"));
				CollectionAssert.AreEqual(listAdminGroups,Groups(EnumPermType.CallRecordingListen),"Only the Security Admin groups hold it.");
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>Owner, 2026-12-07: Patient Services Setup goes to the groups that hold Setup. Synthetic user groups: two with Setup (one with a
		///date limit on it), one with Setup and the permission already (with a date limit, which stays), one with eServices Setup only, one with
		///Security Admin only. Step 2026120701 inserts exactly the planned rows (FKey 0, no date limit), logs one line, a second run inserts nothing,
		///and a database whose ForkMigrationsApplied holds the level is skipped.</summary>
		[TestMethod]
		public void PatientServicesStep_GrantsTheSetupGroups_Once_AndLeavesEverythingElse() {
			RequireServer();
			string database=CreateScratch("patsvc");
			try {
				CreateTables();
				InsertRows((301,EnumPermType.Setup,0),(302,EnumPermType.Setup,30),(303,EnumPermType.Setup,0),
					(303,EnumPermType.PatientServicesSetup,7),(304,EnumPermType.EServicesSetup,0),(305,EnumPermType.SecurityAdmin,0));
				string checksumBefore=Checksum();
				long countBefore=Count("grouppermission");
				long groupPermNumMax=PIn.Long(DataCore.GetScalar("SELECT MAX(GroupPermNum) FROM grouppermission"));
				List<ApiPermissionGrants.Grant> listPlan=PatientServicesSetupGrant.Plan(ApiPermissionGrants.ReadRows());
				List<string> listLog=RunStep(database,PatientServicesSetupGrant.LEVEL);
				CollectionAssert.AreEqual(listPlan.Select(x => x.UserGroupNum+":"+(int)x.PermType).ToList(),
					DataCore.GetTable("SELECT UserGroupNum,PermType FROM grouppermission WHERE GroupPermNum>"+POut.Long(groupPermNumMax)+" ORDER BY GroupPermNum")
						.Select().Select(x => x[0].ToString()+":"+x[1].ToString()).ToList(),"The SQL inserts exactly Plan's rows, in Plan's order.");
				CollectionAssert.AreEqual(new[] { "Granted PatientServicesSetup to 2 user group(s) with Setup" },listLog.ToArray(),string.Join("\r\n",listLog));
				Assert.AreEqual(countBefore+2,Count("grouppermission"));
				CollectionAssert.AreEqual(new long[] { 301,302,303 },Groups(EnumPermType.PatientServicesSetup));
				Assert.AreEqual(2,Count("grouppermission WHERE PermType="+(int)EnumPermType.PatientServicesSetup+" AND UserGroupNum IN (301,302) "
					+"AND FKey=0 AND NewerDays=0 AND NewerDate='0001-01-01'"),"FKey 0 and no date limit, also where Setup had one (group 302).");
				Assert.AreEqual("7",DataCore.GetScalar("SELECT NewerDays FROM grouppermission WHERE UserGroupNum=303 AND PermType="+(int)EnumPermType.PatientServicesSetup),
					"An existing row is not touched.");
				Assert.AreEqual(checksumBefore,Checksum("WHERE PermType<>"+(int)EnumPermType.PatientServicesSetup+" OR UserGroupNum=303"),"No other row changed.");
				Assert.AreEqual(0,RunStep(database,PatientServicesSetupGrant.LEVEL).Count,"A second run logs nothing.");
				Assert.AreEqual(countBefore+2,Count("grouppermission"),"A second run inserts nothing.");
				//Once per database: a grant an administrator removed is not given back.
				DataCore.NonQ("DELETE FROM grouppermission WHERE UserGroupNum=301 AND PermType="+(int)EnumPermType.PatientServicesSetup);
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString,Comments) VALUES ('ForkMigrationsApplied','2026120520,2026120701',NULL)");
				ForkMigrationResult result=ForkMigrationRunner.Run(new ForkMigrationOptions {
					ListSteps=new List<ForkMigrationStep> { GetStep(PatientServicesSetupGrant.LEVEL) },RunAll=true });
				Assert.AreEqual(0,result.ListStepsRun.Count);
				Assert.AreEqual(1,result.ListStepsSkipped.Count);
				Assert.AreEqual(0,Count("grouppermission WHERE UserGroupNum=301 AND PermType="+(int)EnumPermType.PatientServicesSetup));
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>The user groups of db/init/new-database.sql: every group with Setup holds Patient Services Setup after the step, which the
		///regenerated file has already, so the step then adds nothing.</summary>
		[TestMethod]
		public void PatientServicesGrant_OnTheNewDatabaseGroups_TheSetupGroupsHoldIt() {
			RequireServer();
			string database=CreateScratch("patsvcnew");
			try {
				LoadNewDatabaseGrants();
				List<long> listSetupGroups=PatientServicesSetupGrant.GetSourceGroups(ApiPermissionGrants.ReadRows());
				Assert.IsTrue(listSetupGroups.Count>0,"The new database has a group with Setup.");
				CollectionAssert.IsSubsetOf(listSetupGroups,Groups(EnumPermType.PatientServicesSetup),"The regenerated file gives the Setup groups patient services.");
				long countBefore=Count("grouppermission");
				Assert.AreEqual(0,RunStep(database,PatientServicesSetupGrant.LEVEL).Count,"The file has the step's rows already.");
				Assert.AreEqual(countBefore,Count("grouppermission"));
				CollectionAssert.AreEqual(listSetupGroups,Groups(EnumPermType.PatientServicesSetup),"Only the Setup groups hold it.");
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>Synthetic groups: one without any permission, one with several, one that has Email Delete already. Step 2026122701 inserts exactly the
		///planned rows into the program's own table, leaves Open Dental's alone, logs one line, a second run inserts nothing, and a database whose
		///ForkMigrationsApplied holds the level is skipped, so a grant that an administrator removed is not given back.</summary>
		[TestMethod]
		public void EmailDeleteStep_GrantsEveryGroup_Once_AndLeavesEverythingElse() {
			RequireServer();
			string database=CreateScratch("maildel");
			string table=ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION;
			try {
				CreateTables();
				string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false));
				DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `"+table+"` ("));
				DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `usergroup` ("));
				DataCore.NonQ("INSERT INTO usergroup (UserGroupNum,Description,UserGroupNumCEMT) VALUES(403,'C',0),(401,'A',0),(402,'B',0)");
				InsertRows((401,EnumPermType.Setup,0),(401,EnumPermType.EmailSend,0));
				DataCore.NonQ("INSERT INTO "+table+" (NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES('0001-01-01',0,401,10200,0),('0001-01-01',7,402,10207,0)");
				string checksumBefore=Checksum();
				List<ApiPermissionGrants.Grant> listPlan=EmailMessageDeleteGrant.Plan(new List<long> { 401,402,403 },new List<(long,int)> { (401,10200),(402,10207) });
				List<string> listLog=RunStep(database,EmailMessageDeleteGrant.LEVEL);
				CollectionAssert.AreEqual(new[] { "Granted EmailMessageDelete to 2 user group(s), all that did not have it" },listLog.ToArray(),string.Join("\r\n",listLog));
				CollectionAssert.AreEqual(listPlan.Select(x => x.UserGroupNum+":"+(int)x.PermType).ToList(),
					DataCore.GetTable("SELECT UserGroupNum,PermType FROM "+table+" WHERE ForkGroupPermNum>2 AND FKey=0 AND NewerDays=0 AND NewerDate='0001-01-01' "
						+"ORDER BY ForkGroupPermNum").Select().Select(x => x[0].ToString()+":"+x[1].ToString()).ToList(),"The SQL inserts exactly Plan's rows, in Plan's order.");
				Assert.AreEqual(4,Count(table));
				Assert.AreEqual("7",DataCore.GetScalar("SELECT NewerDays FROM "+table+" WHERE UserGroupNum=402"),"An existing row is not touched.");
				Assert.AreEqual(checksumBefore,Checksum(),"Open Dental's table is not touched.");
				Assert.AreEqual(0,RunStep(database,EmailMessageDeleteGrant.LEVEL).Count,"A second run logs nothing.");
				Assert.AreEqual(4,Count(table),"A second run inserts nothing.");
				DataCore.NonQ("DELETE FROM "+table+" WHERE UserGroupNum=401 AND PermType=10207");
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString,Comments) VALUES ('ForkMigrationsApplied','2026122520,2026122701',NULL)");
				ForkMigrationResult result=ForkMigrationRunner.Run(new ForkMigrationOptions {
					ListSteps=new List<ForkMigrationStep> { GetStep(EmailMessageDeleteGrant.LEVEL) },RunAll=true });
				Assert.AreEqual(0,result.ListStepsRun.Count);
				Assert.AreEqual(1,result.ListStepsSkipped.Count);
				Assert.AreEqual(0,Count(table+" WHERE UserGroupNum=401 AND PermType=10207"));
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>In db/init/new-database.sql every user group has Email Delete already, so the step adds nothing.</summary>
		[TestMethod]
		public void EmailDeleteGrant_OnTheNewDatabaseGroups_EveryGroupHoldsIt() {
			RequireServer();
			string database=CreateScratch("maildelnew");
			string table=ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION;
			try {
				string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false));
				DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `"+table+"` ("));
				DataCore.NonQ(ExtractStatement(sql,"INSERT INTO `"+table+"` ("));
				DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `usergroup` ("));
				DataCore.NonQ(ExtractStatement(sql,"INSERT INTO `usergroup` ("));
				long countGroups=Count("usergroup");
				Assert.IsTrue(countGroups>0);
				Assert.AreEqual(countGroups,Count("usergroup ug WHERE EXISTS (SELECT 1 FROM "+table+" f WHERE f.UserGroupNum=ug.UserGroupNum AND f.PermType=10207)"));
				Assert.AreEqual(0,RunStep(database,EmailMessageDeleteGrant.LEVEL).Count,"The file has the step's rows already.");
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

		///<summary>grouppermission and preference as db/init/new-database.sql creates them, with the file's grants as they were before step 2026121241
		///(FORK-ROWS) moved the grants of the program's own permissions into forkgrouppermission: the file's grouppermission rows, then its
		///forkgrouppermission rows put back, in their order. The grant steps run before that step, so this is the table they read and write.</summary>
		private static void LoadNewDatabaseGrants() {
			string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false));
			DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `grouppermission` ("));
			DataCore.NonQ(ExtractStatement(sql,"INSERT INTO `grouppermission` ("));
			DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `"+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION+"` ("));
			DataCore.NonQ(ExtractStatement(sql,"INSERT INTO `"+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION+"` ("));
			DataCore.NonQ("INSERT INTO grouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey) SELECT NewerDate,NewerDays,UserGroupNum,PermType,FKey "
				+"FROM "+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION+" ORDER BY ForkGroupPermNum");
			DataCore.NonQ("DROP TABLE "+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION);
			DataCore.NonQ(ExtractStatement(sql,"CREATE TABLE `preference` ("));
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

		///<summary>The step as the library embeds it: 2026112801 unless another level is given.</summary>
		private static SqlForkMigrationStep GetStep(long level=ApiPermissionGrants.LEVEL) {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==level);
		}

		///<summary>Applies the step directly (not through the runner, which would record it), and returns its log lines without the level prefix.
		///</summary>
		private static List<string> RunStep(string database,long level=ApiPermissionGrants.LEVEL) {
			ForkMigrationContext context=new ForkMigrationContext(database);
			GetStep(level).Apply(context);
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
