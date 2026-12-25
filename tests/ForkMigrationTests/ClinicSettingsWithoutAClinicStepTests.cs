// Fork migration step 2026122510 (docs/port-notes/BUGS-ACCESS.md; owner, 2026-12-25: "Yes remove"): three settings of a clinic that Edit Clinic stored without a clinic go, each with an entry in
// the Audit Trail, and nothing else does. The scratch databases are named clinset_<run> and dropped afterwards. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Data;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class ClinicSettingsWithoutAClinicStepTests {
		private const long LEVEL=2026122510;
		private const string MISTAKE=", which was stored without a clinic by mistake. ";
		///<summary>What stays: the clinics' own, and another setting without a clinic.</summary>
		private const string STAYS="4|0|PracticeTitle|Example\n5|3|PracticeDefaultBillType|41\n6|3|InsDefaultAssignBen|0\n7|3|InsAutoReceiveNoAssign|1";
		private static readonly string[] _arrayEntries={
			"1|Update: removed the setting PracticeDefaultBillType=40"+MISTAKE+"New patients without a clinic get the practice's default billing type.",
			"2|Update: removed the setting InsDefaultAssignBen=0"+MISTAKE+"Claims without a clinic follow the assignment of benefits of their insurance plan.",
			"3|Update: removed the setting InsAutoReceiveNoAssign=1"+MISTAKE+"Claims without a clinic follow the practice's setting in Preferences.",
			"8|Update: removed the setting InsAutoReceiveNoAssign=0"+MISTAKE+"Claims without a clinic follow the practice's setting in Preferences.",
		};

		[TestMethod]
		public void Step_IsTheSqlFile_AndTheReadmeNamesIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122510_clinic_settings_without_a_clinic.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			CollectionAssert.AreEqual(new[] { "INSERT INTO `securitylog`","DELETE FROM `clinicpref`" },step.ListStatements.Select(x => string.Join(" ",x.Split(' ').Take(3))).ToArray());
			Assert.IsTrue(step.ListLogFormats.All(x => x!=null && x.Contains("{rows} rows")));
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| 2026122510 | `db/migrations/"+step.FileName+"`");
			Assert.AreEqual(8,(int)EnumPermType.Setup,"The step's number.");
			foreach(PrefName prefName in new[] { PrefName.PracticeDefaultBillType,PrefName.InsDefaultAssignBen,PrefName.InsAutoReceiveNoAssign }) {
				Assert.IsTrue(step.ListStatements.All(x => x.Contains("'"+prefName+"'")),prefName.ToString());
			}
		}

		[TestMethod]
		public void ANewDatabase_HasTheLevel_AndNoSettingOfAClinic() {
			string initSql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")));
			StringAssert.Contains(initSql,"2026122420,2026122510","regenerate db/init/new-database.sql");
			Assert.IsFalse(initSql.Contains("INSERT INTO `clinicpref`"));
		}

		[TestMethod]
		public void Step_RemovesTheThree_SaysSoInTheAuditTrail_AndRunAgainChangesNothing() {
			WithDatabase(database => {
				ForkMigrationContext context=Apply();
				Assert.AreEqual(STAYS,GetSettings());
				CollectionAssert.AreEqual(_arrayEntries,GetEntries());
				Assert.AreEqual(2,context.ListChanges.Count);
				Assert.IsTrue(context.ListChanges.All(x => x.Contains("(4 rows)")),string.Join("\n",context.ListChanges));
				Assert.AreEqual("8|0|0||0",DataCore.GetScalar("SELECT GROUP_CONCAT(DISTINCT PermType,'|',UserNum,'|',PatNum,'|',CompName,'|',LogSource) FROM securitylog WHERE SecurityLogNum>1"));
				Assert.AreEqual("1",DataCore.GetScalar("SELECT MIN(ABS(TIMESTAMPDIFF(SECOND,LogDateTime,NOW()))<60) FROM securitylog WHERE SecurityLogNum>1"),"The time of the practice.");
				Assert.AreEqual(0,Apply().ListChanges.Count,"Run again.");
				Assert.AreEqual(STAYS,GetSettings());
				CollectionAssert.AreEqual(_arrayEntries,GetEntries());
			});
		}

		///<summary>As the OpenPMS API runs it at its deploy and as a plain client does: each statement by itself, with nothing before it, on a connection of its own and with a strict sql_mode. Cut off
		///behind the first statement, once or twice, and run again, no entry is written twice and none is missing.</summary>
		[TestMethod]
		public void Step_OnAPlainClient_CutOffBetweenItsStatements_AndRunAgain() {
			foreach(string prefix in new[] { "",SqlForkMigrationStep.STATEMENT_PREFIX }) {
				WithDatabase(database => {
					void Run(int statement) {
						using MySqlConnection connection=TestDb.OpenServer();
						TestDb.Exec(connection,"USE `"+database+"`");
						TestDb.Exec(connection,"SET sql_mode='STRICT_ALL_TABLES,NO_ZERO_DATE'");
						TestDb.Exec(connection,prefix+GetStep().ListStatements[statement]);
					}
					Run(0);
					CollectionAssert.AreEqual(_arrayEntries,GetEntries());
					Assert.AreEqual("8",DataCore.GetScalar("SELECT COUNT(*) FROM clinicpref"),"Nothing is lost.");
					Run(0);
					CollectionAssert.AreEqual(_arrayEntries,GetEntries(),"Cut off again.");
					for(int i=0;i<2;i++) {//the whole step, twice
						Run(0);
						Run(1);
						CollectionAssert.AreEqual(_arrayEntries,GetEntries());
						Assert.AreEqual(STAYS,GetSettings());
					}
				});
			}
		}

		[TestMethod]
		public void Step_WhereNothingWasStoredByMistake_ChangesNothing() {
			WithDatabase(database => {
				DataCore.NonQ("DELETE FROM clinicpref WHERE ClinicPrefNum IN (1,2,3,8)");
				Assert.AreEqual(0,Apply().ListChanges.Count);
				Assert.AreEqual(STAYS,GetSettings());
				Assert.AreEqual(0,GetEntries().Length);
			});
		}

		private static void WithDatabase(Action<string> action) {
			string? skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database="clinset_"+DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+Environment.ProcessId+"_"+Guid.NewGuid().ToString("N").Substring(0,6);
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"CREATE DATABASE `"+database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			}
			try {
				TestDb.Connect(database);
				//The two tables as new-database.sql has them.
				string initSql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql"))).Replace("\r\n","\n");
				foreach(string table in new[] { "clinicpref","securitylog" }) {
					int first=initSql.IndexOf("CREATE TABLE `"+table+"` (",StringComparison.Ordinal);
					DataCore.NonQ("SET STATEMENT sql_mode='' FOR "+initSql.Substring(first,initSql.IndexOf(";\n",first,StringComparison.Ordinal)-first));
				}
				DataCore.NonQ("INSERT INTO clinicpref (ClinicPrefNum,ClinicNum,PrefName,ValueString) VALUES (1,0,'PracticeDefaultBillType','40'),(2,0,'InsDefaultAssignBen','0'),"
					+"(3,0,'InsAutoReceiveNoAssign','1'),(4,0,'PracticeTitle','Example'),(5,3,'PracticeDefaultBillType','41'),(6,3,'InsDefaultAssignBen','0'),(7,3,'InsAutoReceiveNoAssign','1'),"
					+"(8,0,'InsAutoReceiveNoAssign','0')");//a second clinic that was added
				DataCore.NonQ("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum,CompName,FKey,LogSource,DefNum,DefNumError) VALUES (8,1,NOW(),'Preferences',0,'',1,0,0,0)");
				action(database);
			}
			finally {
				using(MySqlConnection connection=TestDb.OpenServer()) {
					TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+database+"`");
				}
			}
		}

		private static string GetSettings() {
			return string.Join("\n",DataCore.GetTable("SELECT * FROM clinicpref ORDER BY ClinicPrefNum").Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)));
		}

		private static string[] GetEntries() {
			Assert.AreEqual("Preferences",DataCore.GetScalar("SELECT LogText FROM securitylog WHERE SecurityLogNum=1"));
			return DataCore.GetTable("SELECT FKey,LogText FROM securitylog WHERE SecurityLogNum>1 ORDER BY FKey,SecurityLogNum").Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)).ToArray();
		}

		private static ForkMigrationContext Apply() {
			ForkMigrationContext context=new ForkMigrationContext(DataCore.GetScalar("SELECT DATABASE()"));
			GetStep().Apply(context);
			return context;
		}

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}
	}
}
