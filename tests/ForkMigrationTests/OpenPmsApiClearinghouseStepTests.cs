// CH-API follow-up (docs/specs/clearinghouse-openpms-api.md, section 6; owner, 2026-12-14: "just set it as defualt. no need to remind"): fork
// migration step 2026121401 adds the OpenPMS API clearinghouse when the database has none and makes the practice's row of that connection the
// default for dental claims and eligibility; the medical default and an existing row stay; a second run changes nothing. The scratch database
// is named chapi_<run>_<purpose> and dropped afterwards. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class OpenPmsApiClearinghouseStepTests {
		private const long LEVEL=2026121401;
		private const string PREFIX="chapi_";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id;

		///<summary>The step is the SQL file, above every earlier step, and its row has the values choosing the connection sets in Edit Clearinghouse
		///(OpenPmsApiClearinghouse.ApplySetup), so the two never differ.</summary>
		[TestMethod]
		public void Step_IsTheSqlFile_WithTheValuesTheWindowSets() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026121401_openpms_api_clearinghouse.sql",step.FileName);
			StringAssert.StartsWith(step.Name,"The OpenPMS API clearinghouse");
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.AreEqual(3,step.ListStatements.Count);
			Clearinghouse clearinghouse=new Clearinghouse { Eformat=ElectronicClaimFormat.None,ISA05="",SenderTIN="" };
			OpenPmsApiClearinghouse.ApplySetup(clearinghouse);
			string values="SELECT '"+OpenPmsApiClearinghouse.Description+"','','',"+(int)clearinghouse.Eformat+",'"+clearinghouse.ISA05+"','','"+clearinghouse.ISA07
				+"','"+clearinghouse.ISA08+"','"+clearinghouse.ISA15+"','','',"+(int)EclaimsCommBridge.OpenPmsApi+",'',0,0,'','','','"+clearinghouse.GS03+"',";
			StringAssert.Contains(step.ListStatements[0],values);
		}

		///<summary>A database without the API's clearinghouse: one is added as the practice's own row (HqClearinghouseNum itself), and it becomes the
		///dental and eligibility default; the medical default stays. A second run changes nothing.</summary>
		[TestMethod]
		public void NoApiClearinghouse_OneAdded_AndMadeTheDentalAndEligibilityDefault() {
			RequireServer();
			string database=CreateScratch("add");
			try {
				CreateTables();
				DataCore.NonQ("INSERT INTO clearinghouse (ClearinghouseNum,Description,CommBridge,ClinicNum,HqClearinghouseNum,ISA08) VALUES "
					+"(1,'Example House',0,0,1,'111111111'),(2,'Example Medical',0,0,2,'222222222'),(3,'Example House',0,4,1,'111111111')");
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES ('ClearinghouseDefaultDent','1'),('ClearinghouseDefaultMed','2'),"
					+"('ClearinghouseDefaultEligibility','1')");
				List<string> listLog=RunStep(database);
				Assert.AreEqual(3,listLog.Count,string.Join("\n",listLog));
				string clearinghouseNum=DataCore.GetScalar("SELECT ClearinghouseNum FROM clearinghouse WHERE CommBridge=111");
				Assert.AreEqual("4",clearinghouseNum);
				Assert.AreEqual("OpenPMS API|5|ZZ|ZZ|OPENPMSAPI|OPENPMSAPI|P|0|4|2|0|",DataCore.GetScalar("SELECT CONCAT_WS('|',Description,Eformat,ISA05,"
					+"ISA07,ISA08,GS03,ISA15,ClinicNum,HqClearinghouseNum,IsEraDownloadAllowed,IsClaimExportAllowed,SenderTIN) FROM clearinghouse WHERE CommBridge=111"));
				Assert.AreEqual("4|2|4",GetDefaults());
				Assert.AreEqual(0,RunStep(database).Count,"A second run finds nothing to change.");
				Assert.AreEqual("4",DataCore.GetScalar("SELECT COUNT(*) FROM clearinghouse"));
			}
			finally {
				DropScratch(database);
			}
		}

		///<summary>A database that has the API's clearinghouse (an office changed one of its rows to it): no second row, the row is left as it is
		///(its old receiver too), and the practice's row of it becomes the default, not a clinic's.</summary>
		[TestMethod]
		public void ApiClearinghouseThere_NotAddedAgain_LeftAsItIs_MadeTheDefault() {
			RequireServer();
			string database=CreateScratch("there");
			try {
				CreateTables();
				DataCore.NonQ("INSERT INTO clearinghouse (ClearinghouseNum,Description,CommBridge,ClinicNum,HqClearinghouseNum,ISA08) VALUES "
					+"(1,'Example House',0,0,1,'111111111'),(5,'Changed',111,0,5,'333333333'),(6,'Changed',111,2,5,'333333333')");
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES ('ClearinghouseDefaultDent','1'),('ClearinghouseDefaultMed','0'),"
					+"('ClearinghouseDefaultEligibility','0')");
				CollectionAssert.AreEqual(new[] { "Made the OpenPMS API clearinghouse the default for dental claims and eligibility (2 preferences)" },RunStep(database));
				Assert.AreEqual("3",DataCore.GetScalar("SELECT COUNT(*) FROM clearinghouse"));
				Assert.AreEqual("333333333",DataCore.GetScalar("SELECT ISA08 FROM clearinghouse WHERE ClearinghouseNum=5"));
				Assert.AreEqual("5|0|5",GetDefaults());
			}
			finally {
				DropScratch(database);
			}
		}

		#region Helpers
		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}

		///<summary>Dental, medical and eligibility defaults, joined with |.</summary>
		private static string GetDefaults() {
			return DataCore.GetScalar("SELECT CONCAT_WS('|',(SELECT ValueString FROM preference WHERE PrefName='ClearinghouseDefaultDent'),"
				+"(SELECT ValueString FROM preference WHERE PrefName='ClearinghouseDefaultMed'),"
				+"(SELECT ValueString FROM preference WHERE PrefName='ClearinghouseDefaultEligibility'))");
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

		///<summary>clearinghouse and preference as db/init/new-database.sql creates them, empty.</summary>
		private static void CreateTables() {
			string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false));
			foreach(string table in new[] { "clearinghouse","preference" }) {
				string start="CREATE TABLE `"+table+"` (";
				int index=sql.IndexOf(start,StringComparison.Ordinal);
				Assert.IsTrue(index>=0,"db/init/new-database.sql has no "+start);
				int indexEnd=sql.IndexOf(";\n",index,StringComparison.Ordinal);
				DataCore.NonQ(sql.Substring(index,indexEnd-index));
			}
		}
		#endregion Helpers
	}
}
