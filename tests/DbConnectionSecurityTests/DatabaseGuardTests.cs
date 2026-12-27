// READS-G7 (docs/specs/api-reads.md, section 10): the guard that refuses questions to the database in tests: which tables a command names, every way a command is sent, and what the
// driver sends beside DataConnection. The last test uses the local test server, a scratch database test_dbsec_*.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class DatabaseGuardTests {
		private const string SERVER="127.0.0.1:3306";
		///<summary>Nothing listens there: a command that gets as far as a connection ends in the driver's own exception.</summary>
		private const string SERVER_NONE="127.0.0.1:1";

		private static DataConnection NewConnection(string server) {
			return new DataConnection(server,"","root","",DatabaseType.MySql,server==SERVER ? DevDbTls.GetSslCa(SERVER) : "");
		}

		[TestMethod]
		public void Find_TheTablesOfACommand() {
			foreach((string command,string tables) in new[] {
				("SELECT * FROM patient WHERE PatNum=1","patient"),
				("select p.LName from patient p,appointment a, `claim` where p.PatNum=a.PatNum","patient appointment claim"),
				("SELECT 1 FROM patient AS p LEFT JOIN appointment ON p.PatNum=appointment.PatNum AND appointment.AptStatus IN (1,2), claim c INNER JOIN carrier USING (CarrierNum) WHERE 1",
					"patient appointment claim carrier"),
				("SELECT 1 FROM (patient, claim) JOIN (carrier JOIN insplan ON 1) ON 1","patient claim carrier insplan"),
				("SELECT 1 FROM (SELECT PatNum FROM claim UNION ALL SELECT PatNum FROM statement) x, patient","claim statement patient"),
				("(SELECT 1 FROM claim) UNION (SELECT 2 FROM statement) ORDER BY 1","claim statement"),
				("SELECT (SELECT COUNT(*) FROM claim WHERE claim.PatNum=patient.PatNum) n FROM patient","claim patient"),
				("SELECT 1 FROM patient FORCE INDEX (a,b), claim ORDER BY LName, FName","patient claim"),
				("SELECT 1 FROM patient STRAIGHT_JOIN claim","patient claim"),
				("SELECT 1 FROM patient NATURAL LEFT OUTER JOIN claim","patient claim"),
				("SELECT * FROM opendental.patient, `opendental`.`claim`, a.`fee`","patient claim fee"),
				("SELECT * FROM information_schema.tables WHERE table_name='patient'",""),
				//Names in quotes
				("SELECT 1 FROM `patient`","patient"),
				("SELECT 'FROM claim', \"it''s FROM claim\", 'O\\'Brien FROM claim', `FROM` FROM patient","patient"),
				("INSERT INTO commlog (Note) VALUES('DELETE FROM patient; UPDATE claim')","commlog"),
				//Comments
				("SELECT 1 /* FROM claim */ FROM patient -- FROM fee\r\n JOIN statement # FROM carrier","patient statement"),
				("SELECT 5--1 FROM patient","patient"),
				("SELECT 1 /*!50000 FROM claim */ /*M! JOIN fee */","claim fee"),
				//Columns and words that are named as a table, or follow FROM in a function
				("SELECT County,site.Description,p.Language FROM patient p WHERE County=site AND statement LIKE document","patient"),
				("SELECT EXTRACT(YEAR FROM Birthdate),TRIM(LEADING '0' FROM County),SUBSTRING(site FROM 2) FROM patient","patient"),
				("SELECT 1 FROM patient ORDER BY LName DESC,county","patient"),
				("SELECT 1 FROM patient WHERE 1 FOR UPDATE","patient"),
				//Writes
				("UPDATE patient SET LName='a', county='b' WHERE site=1","patient"),
				("UPDATE LOW_PRIORITY IGNORE patient p,claim SET p.LName=claim.ClaimNote","patient claim"),
				("INSERT IGNORE INTO patient (LName,County) SELECT LName,1 FROM claim ON DUPLICATE KEY UPDATE county=VALUES(county),site=2","patient claim"),
				("INSERT patient VALUES(1,2)","patient"),
				("REPLACE INTO patient SELECT * FROM claim","patient claim"),
				("SELECT REPLACE(LName,'a','b'),TRUNCATE(1.23,1) FROM patient","patient"),
				("DELETE FROM patient WHERE 1","patient"),
				("DELETE patient,p2 FROM patient JOIN claim p2 ON 1","patient claim"),
				("DELETE FROM patient USING patient, claim WHERE 1","patient claim"),
				("TRUNCATE TABLE patient","patient"),("TRUNCATE patient","patient"),
				("DELETE FROM patient;INSERT INTO claim (a) VALUES(1);\r\nSELECT 1","patient claim"),
				//Temporary tables, and tables of tables
				("DROP TABLE IF EXISTS tempa,claim","tempa claim"),
				("CREATE TEMPORARY TABLE tempa (KEY (PatNum)) SELECT PatNum FROM patient JOIN claim ON patient.county=claim.site","tempa patient claim"),
				("CREATE TABLE IF NOT EXISTS tempa LIKE patient","tempa patient"),
				("SELECT * FROM tempa","tempa"),
				("RENAME TABLE patient TO tempa, claim TO tempb","patient tempa claim tempb"),
				("ALTER TABLE patient ADD COLUMN county INT, ADD INDEX site (county)","patient"),
				("CREATE TABLE patient (County INT, site INT, KEY claim (site))","patient"),
				("CREATE UNIQUE INDEX county ON patient (site)","patient"),("DROP INDEX county ON patient","patient"),
				("LOCK TABLES patient READ, claim AS c WRITE","patient claim"),("OPTIMIZE TABLE patient, claim","patient claim"),
				("SHOW CREATE TABLE patient","patient"),("SHOW FULL COLUMNS FROM `patient` LIKE 'county'","patient"),("DESCRIBE patient","patient"),
				("EXPLAIN SELECT 1 FROM patient","patient"),("EXPLAIN UPDATE patient SET county=1","patient"),
				("WITH x AS (SELECT * FROM claim) SELECT * FROM x","claim x"),
				//Nothing of a table
				("SELECT 1",""),("SELECT NOW()",""),("SET SESSION sql_mode=''",""),("",""),(null,""),("SELECT 'not closed FROM patient",""),
			}) {
				Assert.AreEqual(tables,string.Join(" ",SqlTables.Find(command)),command);
			}
		}

		[TestMethod]
		public void EveryWayACommandIsSent_IsRefusedBeforeAConnectionIsOpened() {
			const string SQL="SELECT ValueString FROM preference";
			MySqlParameter[] arrayParameters=new[] { new MySqlParameter("@a",1) };
			string connectionString=DataConnection.BuildSimpleConnectionString(DatabaseType.MySql,SERVER_NONE,"","root","");
			foreach((string name,Action<DataConnection> action) in new (string,Action<DataConnection>)[] {
				("GetTable",x => x.GetTable(SQL)),
				("GetTable with parameters",x => x.GetTable(SQL+" WHERE a=@a",arrayParameters)),
				("GetList",x => x.GetList(SQL,y => 1)),
				("NonQ",x => x.NonQ("UPDATE preference SET ValueString=''")),
				("NonQ with parameters",x => x.NonQ("UPDATE preference SET ValueString=@a",false,arrayParameters)),
				("GetCount",x => x.GetCount(SQL)),
				("GetScalar",x => x.GetScalar(SQL)),
			}) {
				foreach(string[] arrayTables in new[] { new[] { "preference" },null }) {
					using(DatabaseGuard.Scope scope=DatabaseGuard.On(arrayTables))
					using(DataConnection dataConnection=NewConnection(SERVER_NONE)) {
						DatabaseGuardException ex=Assert.ThrowsExactly<DatabaseGuardException>(() => action(dataConnection),name);
						Assert.AreEqual(1,scope.Refusals.Length,name);
						Assert.AreEqual(ex.Message,scope.Refusals[0]);
						Assert.AreEqual(arrayTables!=null,ex.Message.Contains("about preference"),name);
						Assert.IsFalse(ex.Message.Contains("ValueString"),"Never the SQL text: "+ex.Message);
						StringAssert.Contains(ex.Message," by "+nameof(DatabaseGuardTests)+"."+nameof(EveryWayACommandIsSent_IsRefusedBeforeAConnectionIsOpened)+".",name);
					}
				}
			}
			//These open their connection themselves, so with no server it is the connection that fails; the guard stands before the command. That is a rule of the source, below.
			Assert.ThrowsExactly<MySqlException>(() => DataConnection.GetProgramVersion(connectionString));
		}

		///<summary>Every command of DataConnection goes through RunDbAction, where the guard stands: also one that is added later.</summary>
		[TestMethod]
		public void Source_EveryCommandOfDataConnectionPassesTheGuard() {
			string text=File.ReadAllText(Path.Combine(FindRoot(),"DataConnectionBase","DataConnection.cs"));
			List<string> listLines=text.Split('\n').Select(x => x.Trim()).Where(x => !x.StartsWith("//")).ToList();
			List<int> listIndexes=Enumerable.Range(0,listLines.Count).Where(x => Regex.IsMatch(Regex.Replace(listLines[x],"//.*$",""),@"\.Execute(Reader|Scalar|NonQuery)\w*\(|_da\.Fill\(")).ToList();
			Assert.IsTrue(listIndexes.Count>=9,"The commands were not found: "+listIndexes.Count);
			foreach(int index in listIndexes) {
				Assert.IsTrue(Regex.IsMatch(listLines[index-1]+listLines[index],@"Run(MySql|Db)Action\("),"Not through RunMySqlAction or RunDbAction: "+listLines[index]);
			}
			StringAssert.Matches(text,new Regex(@"void RunDbAction\([^{]*\{\s*try \{(\s*//[^\n]*|\s*ODCancellation[^\n]*)*\s*DatabaseGuard\.Check\(cmd\.CommandText\);"));
		}

		[TestMethod]
		public void OtherTables_AndAGuardThatIsOff_LetTheCommandThrough() {
			using(DatabaseGuard.Scope scope=DatabaseGuard.On(new[] { "patient","claim" })) {
				using(DataConnection dataConnection=NewConnection(SERVER_NONE)) {
					Assert.ThrowsExactly<MySqlException>(() => dataConnection.GetTable("SELECT * FROM carrier WHERE CarrierName='FROM patient'",false),"It got as far as the connection.");
				}
				Assert.AreEqual(0,scope.Refusals.Length);
				Assert.ThrowsExactly<InvalidOperationException>(() => DatabaseGuard.On(null),"Only one at a time.");
			}
			using(DataConnection dataConnection=NewConnection(SERVER_NONE)) {
				Assert.ThrowsExactly<MySqlException>(() => dataConnection.GetTable("SELECT * FROM patient",false),"Off again.");
			}
		}

		///<summary>The connection is lost: GetList told nothing of it (a NullReferenceException from its own clean-up came instead), so it neither waited for the server nor named the reason.
		///</summary>
		[TestMethod]
		public void GetList_WithoutAServer_SaysSo() {
			using(DataConnection dataConnection=NewConnection(SERVER_NONE)) {
				Assert.ThrowsExactly<MySqlException>(() => dataConnection.GetList("SELECT 1",x => 1,false));
			}
		}

		///<summary>ForkSettings, RecordLocks, DocumentPairs and others make their commands themselves. The guard cannot stop these, but they are in its list.</summary>
		[TestMethod]
		public void WhatTheDriverIsAskedBesideDataConnection_IsInTheList() {
			string dbName="test_dbsec_"+Guid.NewGuid().ToString("N").Substring(0,12);
			using MySqlConnection mySqlConnection=DbConnectionSecurity.NewMySqlConnection(
				DataConnection.BuildSimpleConnectionString(DatabaseType.MySql,SERVER,"","root","",DevDbTls.GetSslCa(SERVER)));
			mySqlConnection.Open();
			void Exec(string command) {
				using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
			Exec("CREATE DATABASE `"+dbName+"`");
			try {
				Exec("CREATE TABLE `"+dbName+"`.forksetting (SettingKey VARCHAR(50))");
				Exec("CREATE TABLE `"+dbName+"`.carrier (CarrierNum BIGINT)");
				using(DatabaseGuard.Scope scope=DatabaseGuard.On(new[] { "forksetting" })) {
					Exec("INSERT INTO `"+dbName+"`.carrier VALUES(1)");
					Assert.AreEqual(0,scope.Refusals.Length);
					Exec("INSERT INTO `"+dbName+"`.forksetting VALUES('a')");
					using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM `"+dbName+"`.forksetting",mySqlConnection))
					using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader()) {
						Assert.IsTrue(mySqlDataReader.Read());
					}
					Assert.AreEqual(2,scope.Refusals.Length,string.Join("\r\n",scope.Refusals));
					StringAssert.Contains(scope.Refusals[0],"about forksetting by ");
					StringAssert.Contains(scope.Refusals[0],nameof(DatabaseGuardTests));
				}
				Exec("INSERT INTO `"+dbName+"`.forksetting VALUES('b')");
			}
			finally {
				Exec("DROP DATABASE IF EXISTS `"+dbName+"`");
			}
		}

		private static string FindRoot() {
			DirectoryInfo directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"OpenDental.sln"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository root was not found.");
		}
	}
}
