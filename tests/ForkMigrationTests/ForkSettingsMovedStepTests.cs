// FORKSET-2 (docs/specs/fork-settings-table.md, "FORKSET-2: the other settings"): fork migration step 2026113001, the SQL step that moves the
// program's other fifteen settings out of Open Dental's preference table into forksetting. Its statements are held to ForkSettingKeys (each key
// with the preference row it came from); on scratch databases every row moves with its value and leaves preference, the bookkeeping and Open
// Dental's rows stay, a database without the rows is left as it was, a row already in forksetting wins, the newest of a duplicated row moves,
// and a second run changes nothing. The scratch databases start with forkmig_ (TestDb) and are dropped afterwards. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace ForkMigrationTests {
	[TestClass]
	public class ForkSettingsMovedStepTests {
		private const int COUNT_KEYS=15;

		#region Declarations (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_WithItsDatedLevel_AboveEveryEarlierStep() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(ForkSettingKeys.STEP_FILE_NAME,step.FileName);
			Assert.AreEqual("Program settings: move the program's other settings out of Open Dental's preference table into forksetting",step.Name);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(listSteps);
			Assert.AreEqual(1,listSteps.Count(x => x.Level>=2026113001 && x.Level<=2026113009),"One step of the package's range.");
			//Above every earlier level; a later package's step comes after the range this package keeps (2026113002 to 2026113009).
			Assert.IsTrue(listSteps.Where(x => x.Level!=step.Level).All(x => x.Level<step.Level || x.Level>2026113009),"Above every earlier level.");
			Assert.IsTrue(step.Level>ForkSettingTables.LEVEL,"After the step that creates forksetting.");
		}

		///<summary>For each key of ForkSettingKeys, in its order, a move and then (after every move) a delete, each with its log line; no table is
		///created here.</summary>
		[TestMethod]
		public void Statements_FifteenMovesThenFifteenDeletes_EachWithItsLogLine() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(COUNT_KEYS,ForkSettingKeys.ListKeys.Count);
			Assert.AreEqual(COUNT_KEYS*2,step.ListStatements.Count);
			for(int i=0;i<COUNT_KEYS;i++) {
				ForkSettingKey forkSettingKey=ForkSettingKeys.ListKeys[i];
				string insert=step.ListStatements[i];
				string delete=step.ListStatements[COUNT_KEYS+i];
				StringAssert.StartsWith(insert,"INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)");
				StringAssert.Contains(insert,"SELECT '"+forkSettingKey.Key+"',ValueString,'0001-01-01 00:00:00' FROM preference");
				StringAssert.Contains(insert,"WHERE PrefName='"+forkSettingKey.PrefNameBefore+"' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='"
					+forkSettingKey.Key+"')");
				StringAssert.Contains(insert,"ORDER BY PrefNum DESC LIMIT 1");
				StringAssert.StartsWith(delete,"DELETE FROM preference");
				StringAssert.Contains(delete,"WHERE PrefName='"+forkSettingKey.PrefNameBefore+"' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='"
					+forkSettingKey.Key+"')");
				Assert.AreEqual("Moved the setting "+forkSettingKey.PrefNameBefore+" from preference to forksetting "+forkSettingKey.Key,
					step.ListLogFormats[i]);
				Assert.AreEqual("Deleted the preference row "+forkSettingKey.PrefNameBefore+", now in forksetting ({rows} row(s))",
					step.ListLogFormats[COUNT_KEYS+i]);
			}
			Assert.IsFalse(step.ListStatements.Any(x => x.Contains("CREATE TABLE")),"Step 2026112911 created the table.");
		}

		///<summary>The keys are valid, distinct and none is a preference name the migration bookkeeping keeps; the old names are distinct and the
		///fourteen Fork* rows lose only their prefix.</summary>
		[TestMethod]
		public void Keys_AreValid_Distinct_AndTheOldNamesAreTheProgramsRows() {
			Assert.AreEqual(COUNT_KEYS,ForkSettingKeys.ListKeys.Select(x => x.Key.ToLowerInvariant()).Distinct().Count());
			Assert.AreEqual(COUNT_KEYS,ForkSettingKeys.ListKeys.Select(x => x.PrefNameBefore).Distinct().Count());
			string[] arrayBookkeeping={ "ForkSchemaLevel","ForkMigrationsApplied","ForkMigrationInProgress","ForkProgramVersion","ForkAdoptedFrom",
				"OdSchemaCompat" };
			foreach(ForkSettingKey forkSettingKey in ForkSettingKeys.ListKeys) {
				Assert.AreEqual("",ForkSettings.GetKeyProblem(forkSettingKey.Key),forkSettingKey.Key);
				CollectionAssert.DoesNotContain(arrayBookkeeping,forkSettingKey.PrefNameBefore);
				Assert.IsFalse(Enum.IsDefined(typeof(PrefName),forkSettingKey.PrefNameBefore),forkSettingKey.PrefNameBefore+" is not Open Dental's.");
				if(forkSettingKey.PrefNameBefore.StartsWith("Fork",StringComparison.Ordinal)) {
					Assert.AreEqual(forkSettingKey.PrefNameBefore.Substring("Fork".Length),forkSettingKey.Key);
				}
				else {
					Assert.AreEqual("BillingStatementInserterBarcode",forkSettingKey.Key,"The one row of the program's own without the prefix keeps its name.");
					Assert.AreEqual(forkSettingKey.PrefNameBefore,forkSettingKey.Key);
				}
			}
		}

		[TestMethod]
		public void ReadmeSpecAndInitSql_NameTheStep() {
			string readme=File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md"));
			StringAssert.Contains(readme,"| 2026113001 | `db/migrations/"+ForkSettingKeys.STEP_FILE_NAME+"`");
			string spec=File.ReadAllText(TestDb.FindRepoFile(@"docs\specs\fork-settings-table.md"));
			StringAssert.Contains(spec,ForkSettingKeys.STEP_FILE_NAME);
			string initSql=File.ReadAllText(TestDb.FindRepoFile(@"db\init\new-database.sql"));
			foreach(ForkSettingKey forkSettingKey in ForkSettingKeys.ListKeys) {
				Assert.IsFalse(initSql.Contains("'"+forkSettingKey.PrefNameBefore+"'"),"A new database has no row "+forkSettingKey.PrefNameBefore+".");
			}
			StringAssert.Contains(initSql,"2026113001");
		}
		#endregion Declarations (no database)

		#region The step on scratch databases
		///<summary>A database with every row (one of them twice, as preference has no unique key), the EHR record above 4,000 characters, a folder,
		///and rows that stay: each value moves as it is with DateTEdit 0001-01-01 and leaves preference; the bookkeeping and Open Dental's rows stay;
		///a second run changes nothing.</summary>
		[TestMethod]
		public void Step_MovesEveryRow_AsItIs_LeavesTheOthers_AndASecondRunChangesNothing() {
			Dictionary<string,string> dictValues=GetSyntheticValues();
			List<string> listRows=dictValues.Select(x => "('"+x.Key+"','"+x.Value.Replace("\\","\\\\").Replace("'","''")+"')").ToList();
			listRows.Insert(0,"('ForkTimeSyncMode','0')");//An older duplicate: the highest PrefNum wins.
			listRows.Add("('ForkSchemaLevel','2026112911')");
			listRows.Add("('ForkCrmRefreshSeconds','90')");//Not this step's: step 2026112911 moves it.
			listRows.Add("('DataBaseVersion','26.2.0.0')");
			listRows.Add("('ReplicationWriteReadDelayMS','1200')");
			RunOnScratch("move",listRows.ToArray(),(context,database) => {
				Assert.AreEqual(COUNT_KEYS*2,context.ListChanges.Count,string.Join("\r\n",context.ListChanges));
				StringAssert.Contains(string.Join("\n",context.ListChanges),"Deleted the preference row ForkTimeSyncMode, now in forksetting (2 row(s))");
				Dictionary<string,(string value,string dateTEdit)> dictForkSettings=GetForkSettings();
				Assert.AreEqual(COUNT_KEYS,dictForkSettings.Count);
				foreach(ForkSettingKey forkSettingKey in ForkSettingKeys.ListKeys) {
					Assert.AreEqual(dictValues[forkSettingKey.PrefNameBefore],dictForkSettings[forkSettingKey.Key].value,forkSettingKey.Key);
					Assert.AreEqual("0001-01-01 00:00:00",dictForkSettings[forkSettingKey.Key].dateTEdit);
				}
				Assert.AreEqual("DataBaseVersion,ForkCrmRefreshSeconds,ForkSchemaLevel,ReplicationWriteReadDelayMS",GetPrefNames());
				ForkMigrationContext contextAgain=new ForkMigrationContext(database);
				GetStep().Apply(contextAgain);
				Assert.AreEqual(0,contextAgain.ListChanges.Count,"Nothing left to move: "+string.Join("\r\n",contextAgain.ListChanges));
				Assert.AreEqual(COUNT_KEYS,GetForkSettings().Count);
			});
		}

		///<summary>An Open Dental database has none of the rows: nothing changes, nothing is logged, and preference is left exactly as it was.</summary>
		[TestMethod]
		public void Step_OnAnOpenDentalDatabase_ChangesNothing() {
			RunOnScratch("od",new[] { "('DataBaseVersion','26.2.0.0')","('ProgramVersion','26.2.0.0')","('ReplicationWriteReadDelayMS','1200')" },
				(context,database) => {
					Assert.AreEqual(0,context.ListChanges.Count,string.Join("\r\n",context.ListChanges));
					Assert.AreEqual(0,GetForkSettings().Count);
					Assert.AreEqual("DataBaseVersion,ProgramVersion,ReplicationWriteReadDelayMS",GetPrefNames());
				},isChecksumKept:true);
		}

		///<summary>A row already in forksetting wins over the preference row, which is still deleted (its value is in forksetting).</summary>
		[TestMethod]
		public void Step_ARowAlreadyInForkSetting_Wins() {
			RunOnScratch("wins",new[] { "('ForkToothChartShowCompletedExtractions','0')","('ForkRecallSwitchProphyPerio','1')" },(context,database) => {
				Dictionary<string,(string value,string dateTEdit)> dictForkSettings=GetForkSettings();
				Assert.AreEqual("1",dictForkSettings["ToothChartShowCompletedExtractions"].value,"The row already there wins.");
				Assert.AreEqual("2026-11-30 08:00:00",dictForkSettings["ToothChartShowCompletedExtractions"].dateTEdit);
				Assert.AreEqual("1",dictForkSettings["RecallSwitchProphyPerio"].value);
				Assert.AreEqual("",GetPrefNames());
			},sqlBefore:"INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit) VALUES ('ToothChartShowCompletedExtractions','1','2026-11-30 08:00:00')");
		}

		///<summary>One synthetic stored value per old row name: the kinds the owners store (0/1, numbers, text, a folder, a JSON record longer than
		///4,000 characters).</summary>
		private static Dictionary<string,string> GetSyntheticValues() {
			StringBuilder stringBuilder=new StringBuilder("{\"Label\":\"Synthetic release\",\"ListCodeSystemVersions\":[");
			for(int i=0;i<60;i++) {
				stringBuilder.Append((i==0 ? "" : ",")+"{\"CodeSystem\":\"SYNTHETIC"+i+"\",\"CodeSystemOID\":\"2.16.840.1.113883.0."+i+"\",\"Version\":\"2026-"+i+"\"}");
			}
			stringBuilder.Append("]}");
			Assert.IsTrue(stringBuilder.Length>4000);
			return new Dictionary<string,string> {
				{ "ForkAuditTrailPatientSelected","1" },
				{ "ForkDxcPartnerClient","Synthetic Partner" },
				{ "ForkDxcPartnerServiceID","SYNTHETIC-0001" },
				{ "ForkEhrValueSetRelease",stringBuilder.ToString() },
				{ "ForkInventoryTrackingEnabled","1" },
				{ "ForkInventoryExpiryAlertDays","45" },
				{ "ForkRecallSwitchProphyPerio","1" },
				{ "ForkReplicationSignalLookbackMs","3000" },
				{ "ForkReportsIncompleteProcsAllNoNotes","1" },
				{ "ForkStatementSendSetupSaved","1" },
				{ "ForkTimeSyncMode","1" },
				{ "ForkToothChartShowCompletedExtractions","0" },
				{ "ForkWikiReadOnlyExportPath",@"C:\Synthetic\WikiReadOnly" },
				{ "ForkWikiReadOnlyAutoExport","0" },
				{ "BillingStatementInserterBarcode","1" },
			};
		}

		///<summary>Runs the step on a new scratch database holding preference (the 26.2 reference's definition) with the rows given and an empty
		///forksetting (as step 2026112911 leaves it), after sqlBefore, then assertions; drops the database.</summary>
		private static void RunOnScratch(string purpose,string[] arrayPrefRows,Action<ForkMigrationContext,string> actionAssert,string sqlBefore=null,
			bool isChecksumKept=false)
		{
			string skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database=TestDb.ScratchName("forkset2_"+purpose);
			TestDb.Recreate(database);
			try {
				using(MySqlConnection connection=TestDb.OpenServer()) {
					TestDb.Exec(connection,"USE `"+database+"`");
					TestDb.Exec(connection,GetReferenceCreate("preference"));
					TestDb.Exec(connection,"INSERT INTO preference (PrefName,ValueString) VALUES "+string.Join(",",arrayPrefRows));
					TestDb.Exec(connection,ForkSettingTables.CREATE_FORK_SETTING);
					if(sqlBefore!=null) {
						TestDb.Exec(connection,sqlBefore);
					}
				}
				Dictionary<string,string> dictBefore=TestDb.ChecksumAllTables(database);
				TestDb.Connect(database);
				ForkMigrationContext context=new ForkMigrationContext(database);
				GetStep().Apply(context);
				actionAssert(context,database);
				if(isChecksumKept) {
					CollectionAssert.AreEquivalent(dictBefore.ToList(),TestDb.ChecksumAllTables(database).ToList(),"Nothing changed.");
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

		///<summary>Every forksetting row: its value and DateTEdit by key.</summary>
		private static Dictionary<string,(string value,string dateTEdit)> GetForkSettings() {
			return DataCore.GetTable("SELECT SettingKey,SettingValue,DATE_FORMAT(DateTEdit,'%Y-%m-%d %H:%i:%s') FROM forksetting ORDER BY ForkSettingNum")
				.Rows.Cast<System.Data.DataRow>().ToDictionary(x => x[0].ToString(),x => (x[1].ToString(),x[2].ToString()));
		}

		private static string GetPrefNames() {
			return string.Join(",",DataCore.GetTable("SELECT PrefName FROM preference ORDER BY PrefName").Rows.Cast<System.Data.DataRow>()
				.Select(x => x[0].ToString()));
		}
		#endregion The step on scratch databases

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==ForkSettingKeys.STEP_LEVEL);
		}
	}
}
