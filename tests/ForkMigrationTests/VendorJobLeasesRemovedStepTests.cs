// CATCHUP-PROG (docs/specs/catch-up-program.md, section 5; owner, 2026-12-13: "Remove it (Recommended)"): fork migration step 2026121351 deletes
// the removed vendor job host's lease rows from programproperty (PropertyDesc "VendorJobLease.<job name>"), and only those; a second run
// changes nothing. The scratch database is named catchup_<run>_<purpose> and dropped afterwards. Synthetic rows only.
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
	public class VendorJobLeasesRemovedStepTests {
		private const long LEVEL=2026121351;
		private const string PREFIX="catchup_";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id;

		[TestMethod]
		public void Step_IsTheSqlFile_ADeleteOfTheLeaseRowsOnly_AboveEveryEarlierStep() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026121351_vendor_job_leases_removed.sql",step.FileName);
			Assert.AreEqual("The vendor job host is removed: its lease rows in programproperty are deleted",step.Name);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.AreEqual(1,step.ListStatements.Count);
			Assert.AreEqual("DELETE FROM `programproperty` WHERE `PropertyDesc` LIKE 'VendorJobLease.%'",step.ListStatements[0].TrimEnd(';'));
			StringAssert.StartsWith(step.ListLogFormats[0],"Deleted the removed vendor job host's lease rows");
		}

		[TestMethod]
		public void LeaseRows_Deleted_OtherRowsKept_SecondRunChangesNothing() {
			RequireServer();
			string database=CreateScratch("rows");
			try {
				CreateFromInitFile("programproperty");
				DataCore.NonQ("INSERT INTO programproperty (ProgramNum,PropertyDesc,PropertyValue,ComputerName,ClinicNum,IsMasked,IsHighSecurity) VALUES "
					+"(11,'VendorJobLease.PaySimpleAchStatus','WS-EXAMPLE/42/abc|2026-12-01T10:00:00.0000000Z','',0,0,0),"
					+"(12,'VendorJobLease.CareCreditPoll','','',0,0,0),"
					+"(12,'VendorJobLease.CareCreditBatch','WS-EXAMPLE/7/def|2026-12-01T10:00:00.0000000Z','',0,0,0),"
					+"(13,'VendorJobLease.EdgeExpressReconcile','','',0,0,0),"
					+"(11,'PaySimpleAchStatusCheck','1','',0,0,0),"//The program link's own setting stays.
					+"(11,'PaySimple API User Name','example','',0,0,0),"
					+"(14,'VendorJobLeaseNote','kept','',0,0,0)");//Not the prefix with its dot.
				List<string> listLog=RunStep(database);
				CollectionAssert.AreEqual(new[] { "Deleted the removed vendor job host's lease rows (4 rows)" },listLog);
				CollectionAssert.AreEqual(new[] { "PaySimple API User Name","PaySimpleAchStatusCheck","VendorJobLeaseNote" },
					DataCore.GetTable("SELECT PropertyDesc FROM programproperty ORDER BY PropertyDesc").Select().Select(x => x[0].ToString()).ToList());
				Assert.AreEqual(0,RunStep(database).Count,"A second run finds nothing to change.");
				Assert.AreEqual("3",DataCore.GetScalar("SELECT COUNT(*) FROM programproperty"));
			}
			finally {
				DropScratch(database);
			}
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
