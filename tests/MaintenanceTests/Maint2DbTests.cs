// Routine maintenance round 2 (docs/specs/routine-maintenance-2.md) on the scratch database: the SQL step 2026120401 on a round-1 database,
// the new columns through the CRUD, corrective actions enforced when recording and correcting, and the work-day calendar read from schedules.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace MaintenanceTests {
	[TestClass]
	public class Maint2DbTests {
		private static readonly string[] _arrayTables={ "maintfield","maintitem","maintrecord","maintrecordvalue","maintstep" };
		private const int LEVEL=2026120401;
		private const string SQL_FILE_NAME="2026120401_maintenance_round_2.sql";

		[TestInitialize]
		public void TestInitialize() {
			TestDb.ResetOrSkip();
		}

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}

		///<summary>A declaration as round 1 created it: without the column's line.</summary>
		private static string WithoutColumn(string createTable,string column) {
			List<string> listLines=createTable.Replace("\r\n","\n").Split('\n').ToList();
			int countBefore=listLines.Count;
			listLines.RemoveAll(x => x.TrimStart().StartsWith("`"+column+"` "));
			Assert.AreEqual(countBefore-1,listLines.Count,column);
			return string.Join("\n",listLines);
		}

		#region The SQL step
		[TestMethod]
		public void Step_IsTheSqlFile_AboveEveryEarlierLevel_AndOnlyAltersMaintenanceTables() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual(SQL_FILE_NAME,step.FileName);
			StringAssert.StartsWith(step.Name,"Routine maintenance round 2: ");
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			Assert.AreEqual(1,ForkMigrationRunner.GetSteps().Count(x => x.Level>=2026120401 && x.Level<=2026120409),"One step of the package's range.");
			Assert.AreEqual(3,step.ListStatements.Count);
			foreach(string statement in step.ListStatements) {
				StringAssert.Matches(statement,new System.Text.RegularExpressions.Regex(
					@"^ALTER TABLE `(maintstep|maintfield|maintrecord)` ADD COLUMN IF NOT EXISTS `\w+` "));
			}
			string readme=TestDb.ReadRepoFile("OpenPmsDentalBusiness","Misc","ForkMigrations","README.md");
			StringAssert.Contains(readme,"| 2026120401 | `db/migrations/"+SQL_FILE_NAME+"`");
			string initSql=TestDb.ReadRepoFile("db","init","new-database.sql");
			StringAssert.Contains(initSql,"`ImageFileName` varchar(255) NOT NULL,","new-database.sql has the new columns.");
			StringAssert.Contains(initSql,"`FailingAnswer` tinyint(4) NOT NULL,");
			StringAssert.Contains(initSql,"`CorrectiveActions` text NOT NULL");
		}

		///<summary>On a database whose maintenance tables round 1 created: the step adds the three columns, the tables then match their declarations,
		///the rows keep their values with the new columns empty (failing answer No), and a second run changes nothing.</summary>
		[TestMethod]
		public void Step_AddsTheColumnsToRound1Tables_KeepsTheRows_ThenChangesNothing() {
			string dbName=TestDb.CreateExtra("maint2");
			try {
				new DataConnection().SetDb(TestDb.Server,dbName,TestDb.User,TestDb.Password,"","",DatabaseType.MySql,true,DevDbTls.GetSslCa(TestDb.Server));
				ForkMigrationContext context=new ForkMigrationContext(dbName);
				foreach(string statement in new MaintenanceTables().ArrayCreateTables) {
					string name=SchemaTable.Parse(statement).Name;
					string statementRound1=statement;
					if(name=="maintstep") {
						statementRound1=WithoutColumn(statement,"ImageFileName");
					}
					else if(name=="maintfield") {
						statementRound1=WithoutColumn(statement,"FailingAnswer");
					}
					else if(name=="maintrecord") {
						statementRound1=WithoutColumn(statement,"CorrectiveActions");
					}
					context.CreateTableIfMissing(statementRound1);
				}
				DataCore.NonQ("INSERT INTO maintstep (MaintItemNum,ItemOrder,Description) VALUES (3,0,'Compare the strip')");
				DataCore.NonQ("INSERT INTO maintfield (MaintItemNum,ItemOrder,FieldName,FieldType,Unit,HasMin,ValueMin,HasMax,ValueMax,IsRequired) "
					+"VALUES (3,0,'Spore test',0,'',0,0,0,0,1)");
				DataCore.NonQ("INSERT INTO maintrecord (MaintItemNum,DateDone,DateDue,UserNum,Note,IsFlagged,SecDateTEntry,UserNumCorrected,DateTCorrected) "
					+"VALUES (3,'2026-10-30','2026-11-01',2,'Done early',1,'2026-10-30 09:15:00',0,'0001-01-01 00:00:00')");
				Assert.AreEqual(3,ForkTables.VerifyDatabase(dbName).ListDifferences.Count(x => _arrayTables.Contains(x.Table)),"Round 1 lacks three columns.");
				GetStep().Apply(context);
				SchemaVerifyResult result=ForkTables.VerifyDatabase(dbName);
				Assert.AreEqual(0,result.ListDifferences.Count(x => _arrayTables.Contains(x.Table)),result.GetReport());
				Assert.AreEqual("",DataCore.GetScalar("SELECT ImageFileName FROM maintstep"));
				Assert.AreEqual("Compare the strip",DataCore.GetScalar("SELECT Description FROM maintstep"));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT FailingAnswer FROM maintfield"),"No, the default.");
				Assert.AreEqual("",DataCore.GetScalar("SELECT CorrectiveActions FROM maintrecord"));
				Assert.AreEqual("Done early",DataCore.GetScalar("SELECT Note FROM maintrecord"));
				List<string> listCreates=_arrayTables.Select(x => DataCore.GetTable("SHOW CREATE TABLE "+x).Rows[0][1].ToString()).ToList();
				GetStep().Apply(new ForkMigrationContext(dbName));
				CollectionAssert.AreEqual(listCreates,_arrayTables.Select(x => DataCore.GetTable("SHOW CREATE TABLE "+x).Rows[0][1].ToString()).ToList(),
					"A second run changes nothing.");
			}
			finally {
				TestDb.Drop(dbName);
				TestDb.Connect();
			}
		}

		[TestMethod]
		public void Step_OnTablesCreatedFromTheDeclarations_ChangesNothing() {
			List<string> listCreates=_arrayTables.Select(x => DataCore.GetTable("SHOW CREATE TABLE "+x).Rows[0][1].ToString()).ToList();
			GetStep().Apply(new ForkMigrationContext(TestDb.DbName));
			CollectionAssert.AreEqual(listCreates,_arrayTables.Select(x => DataCore.GetTable("SHOW CREATE TABLE "+x).Rows[0][1].ToString()).ToList());
		}
		#endregion The SQL step

		#region The new columns
		[TestMethod]
		public void NewColumns_RoundTripThroughTheCrud() {
			MaintItem maintItem=CrudDbTests.InsertItem("Ultrasonic foil test",new DateTime(2026,11,2));
			MaintSteps.Sync(maintItem.MaintItemNum,new List<MaintStep> {
				new MaintStep { Description="Compare the foil",ImageFileName="20261204-101500_foil.png" },
				new MaintStep { Description="Log it",ImageFileName="" },
			});
			MaintFields.Sync(maintItem.MaintItemNum,new List<MaintField> {
				new MaintField { FieldName="Even pattern",FieldType=EnumMaintFieldType.YesNo,FailingAnswer=EnumMaintFailingAnswer.No,Unit="" },
				new MaintField { FieldName="Pitting",FieldType=EnumMaintFieldType.YesNo,FailingAnswer=EnumMaintFailingAnswer.Yes,Unit="" },
			});
			List<MaintStep> listSteps=MaintSteps.GetForItem(maintItem.MaintItemNum);
			CollectionAssert.AreEqual(new[] { "20261204-101500_foil.png","" },listSteps.Select(x => x.ImageFileName).ToList());
			List<MaintField> listFields=MaintFields.GetForItem(maintItem.MaintItemNum);
			CollectionAssert.AreEqual(new[] { EnumMaintFailingAnswer.No,EnumMaintFailingAnswer.Yes },listFields.Select(x => x.FailingAnswer).ToList());
			//A changed picture is saved by the Sync's update.
			listSteps[1].ImageFileName="20261204-111500_log.jpg";
			MaintSteps.Sync(maintItem.MaintItemNum,listSteps);
			Assert.AreEqual("20261204-111500_log.jpg",MaintSteps.GetForItem(maintItem.MaintItemNum)[1].ImageFileName);
		}
		#endregion The new columns

		#region Corrective actions
		private static List<MaintRecordValue> FlaggedValues(out MaintItem maintItem) {
			maintItem=CrudDbTests.InsertItem("Ultrasonic foil test",new DateTime(2026,11,2));
			MaintFields.Sync(maintItem.MaintItemNum,new List<MaintField> {
				new MaintField { FieldName="Even pattern",FieldType=EnumMaintFieldType.YesNo,FailingAnswer=EnumMaintFailingAnswer.No,Unit="" },
			});
			MaintField maintField=MaintFields.GetForItem(maintItem.MaintItemNum).Single();
			return new List<MaintRecordValue> { MaintValues.CreateFieldValue(maintField,MaintValues.VALUE_FALSE) };
		}

		[TestMethod]
		public void Insert_AFailedCheckNeedsCorrectiveActions_OtherwiseTheyAreSavedEmpty() {
			List<MaintRecordValue> listValues=FlaggedValues(out MaintItem maintItem);
			MaintRecord maintRecordBlank=new MaintRecord { MaintItemNum=maintItem.MaintItemNum,DateDone=new DateTime(2026,11,2),Note="",CorrectiveActions=" " };
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => MaintRecords.Insert(maintRecordBlank,listValues));
			StringAssert.Contains(ex.Message,"corrective actions");
			Assert.AreEqual(0,TestDb.GetLong("SELECT COUNT(*) FROM maintrecord"),"Nothing was saved.");
			Assert.AreEqual(0,TestDb.GetLong("SELECT COUNT(*) FROM maintrecordvalue"));
			MaintRecord maintRecord=new MaintRecord { MaintItemNum=maintItem.MaintItemNum,DateDone=new DateTime(2026,11,2),Note="",
				CorrectiveActions="Replaced the foil and ran it again" };
			long maintRecordNum=MaintRecords.Insert(maintRecord,listValues);
			MaintRecord maintRecordDb=MaintRecords.GetOne(maintRecordNum);
			Assert.IsTrue(maintRecordDb.IsFlagged);
			Assert.AreEqual("Replaced the foil and ran it again",maintRecordDb.CorrectiveActions);
			MaintRecord maintRecordPass=new MaintRecord { MaintItemNum=maintItem.MaintItemNum,DateDone=new DateTime(2026,11,3),Note="",
				CorrectiveActions="Typed, then the answer changed" };
			long maintRecordNumPass=MaintRecords.Insert(maintRecordPass,new List<MaintRecordValue>());
			Assert.AreEqual("",MaintRecords.GetOne(maintRecordNumPass).CorrectiveActions,"Without a failed check none are kept.");
		}

		[TestMethod]
		public void Correct_SavesAndLogsTheCorrectiveActions_AndRefusesToEmptyThemWhileFlagged() {
			List<MaintRecordValue> listValues=FlaggedValues(out MaintItem maintItem);
			long maintRecordNum=MaintRecords.Insert(new MaintRecord { MaintItemNum=maintItem.MaintItemNum,DateDone=new DateTime(2026,11,2),Note="",
				CorrectiveActions="Replaced the foil" },listValues);
			List<MaintRecordValue> listStored=MaintRecordValues.GetForRecord(maintRecordNum);
			Assert.ThrowsExactly<ApplicationException>(() => MaintRecords.Correct(maintRecordNum,"",listStored,""));
			Assert.AreEqual("Replaced the foil",MaintRecords.GetOne(maintRecordNum).CorrectiveActions,"Nothing was saved.");
			string logText=MaintRecords.Correct(maintRecordNum,"",listStored,"Replaced the foil and ran it again");
			StringAssert.EndsWith(logText,"corrective actions: 'Replaced the foil' to 'Replaced the foil and ran it again'");
			Assert.AreEqual("Replaced the foil and ran it again",MaintRecords.GetOne(maintRecordNum).CorrectiveActions);
			Assert.AreEqual("",MaintRecords.Correct(maintRecordNum,"",listStored),"Null keeps them: nothing changes.");
		}
		#endregion Corrective actions

		#region Work days from the schedules
		private static void InsertSchedule(DateTime date,ScheduleType scheduleType,SchedStatus schedStatus,long clinicNum=0) {
			DataCore.NonQ("INSERT INTO schedule (SchedDate,StartTime,StopTime,SchedType,ProvNum,BlockoutType,Note,Status,EmployeeNum,ClinicNum) VALUES ('"
				+date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)+"','08:00:00','17:00:00',"+(int)scheduleType+","
				+(scheduleType==ScheduleType.Provider ? "1" : "0")+",0,'',"+(int)schedStatus+","+(scheduleType==ScheduleType.Employee ? "4" : "0")+","+clinicNum+")");
		}

		[TestMethod]
		public void Calendar_FromProviderAndEmployeeSchedules_AndPracticeHolidays() {
			InsertSchedule(new DateTime(2026,11,7),ScheduleType.Provider,SchedStatus.Open);//A Saturday someone works.
			InsertSchedule(new DateTime(2026,11,9),ScheduleType.Employee,SchedStatus.Open);
			InsertSchedule(new DateTime(2026,11,10),ScheduleType.Blockout,SchedStatus.Open);//A blockout is nobody's schedule.
			InsertSchedule(new DateTime(2026,11,11),ScheduleType.Provider,SchedStatus.Open);
			InsertSchedule(new DateTime(2026,11,11),ScheduleType.Practice,SchedStatus.Holiday);
			InsertSchedule(new DateTime(2026,11,12),ScheduleType.Provider,SchedStatus.Open);
			InsertSchedule(new DateTime(2026,11,12),ScheduleType.Practice,SchedStatus.Holiday,clinicNum:5);//One clinic's holiday.
			Assert.AreEqual(5,MaintWorkDays.GetScheduleDays(new DateTime(2026,11,1),new DateTime(2026,11,30)).Rows.Count,
				"Four scheduled days and one practice holiday: not the blockout, not the clinic's holiday.");
			MaintWorkCalendar calendar=MaintWorkDays.GetCalendar(new DateTime(2026,11,2));
			Assert.AreEqual(MaintWorkCalendar.WEEKDAYS_DEFAULT,calendar.Weekdays,"The setting was never changed.");
			Assert.IsTrue(calendar.IsWorkDay(new DateTime(2026,11,7)));
			Assert.IsTrue(calendar.IsWorkDay(new DateTime(2026,11,9)));
			Assert.IsFalse(calendar.IsWorkDay(new DateTime(2026,11,10)),"Inside the scheduled span, nobody scheduled.");
			Assert.IsFalse(calendar.IsWorkDay(new DateTime(2026,11,11)),"A practice holiday.");
			Assert.IsTrue(calendar.IsWorkDay(new DateTime(2026,11,12)),"A clinic's holiday does not move maintenance.");
			Assert.IsFalse(calendar.IsWorkDay(new DateTime(2026,11,14)),"After the last scheduled day, Saturday by the setting.");
			Assert.IsTrue(calendar.IsWorkDay(new DateTime(2026,11,16)),"After the last scheduled day, Monday by the setting.");
			//The alerts' path reads the same calendar: an item due on the holiday is due the day before, the 9th (the 10th has nobody).
			MaintItem maintItem=CrudDbTests.InsertItem("Waterline test",new DateTime(2026,11,11));
			Dictionary<long,DateTime> dictDue=MaintAlerts.GetDueDates(new List<MaintItem> { maintItem },new List<MaintRecord>(),calendar);
			Assert.AreEqual(new DateTime(2026,11,9),dictDue[maintItem.MaintItemNum]);
		}
		#endregion Work days from the schedules
	}
}
