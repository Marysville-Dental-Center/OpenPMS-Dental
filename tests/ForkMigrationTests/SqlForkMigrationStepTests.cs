// SQL-2 (docs/specs/cross-platform-database.md, section 2): SQL fork migration steps, split by the rules tools/sql_steps.py shares, and run by
// ForkMigrationRunner in one level order with C# steps, recorded the same way. The database tests use scratch databases named forkmig_<run>_sqlstep*
// (TestDb) and drop them. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class SqlForkMigrationStepTests {
		#region Splitting
		[TestMethod]
		public void Split_StatementsEndAtASemicolonAtTheEndOfALine() {
			List<string> list=SqlForkMigrationStep.SplitStatements(
				"-- What the step does.\r\n"
				+"CREATE TABLE IF NOT EXISTS `t` (\r\n"
				+"  `a` varchar(10) NOT NULL\r\n"
				+") ENGINE=MyISAM;\r\n"
				+"\r\n"
				+"# a hash comment\r\n"
				+"  -- an indented comment\r\n"
				+"--\r\n"
				+"INSERT INTO `t` (`a`) VALUES ('x;y'),(\"it\\\"s\"),('a''b'),('back\\\\'), ('c\\';')   ;  \r\n"
				+"UPDATE `t` SET `a`='multi\r\n"
				+"line' WHERE `a`=`a`;\n");
			Assert.AreEqual(3,list.Count,string.Join("\r\n---\r\n",list));
			Assert.AreEqual("CREATE TABLE IF NOT EXISTS `t` (\n  `a` varchar(10) NOT NULL\n) ENGINE=MyISAM",list[0],"Lines joined with \\n, no \\r, no \";\".");
			Assert.AreEqual("INSERT INTO `t` (`a`) VALUES ('x;y'),(\"it\\\"s\"),('a''b'),('back\\\\'), ('c\\';')",list[1],
				"A \";\" inside quotes, escapes and doubled quotes do not end the statement; white space after the final \";\" is allowed.");
			Assert.AreEqual("UPDATE `t` SET `a`='multi\nline' WHERE `a`=`a`",list[2],"A quote may span lines.");
		}

		[TestMethod]
		public void Split_OnlyDashDashSpace_DashDashAlone_AndHashAreComments() {
			Assert.AreEqual(0,SqlForkMigrationStep.SplitStatements("").Count,"An empty file has no statements.");
			Assert.AreEqual(0,SqlForkMigrationStep.SplitStatements("-- only a comment\n# and another\n--\n\n").Count);
			//"--x" is not a comment for MariaDB, so it stays with the statement it is in.
			CollectionAssert.AreEqual(new[] { "SELECT 1\n--x\n+ 1" },SqlForkMigrationStep.SplitStatements("SELECT 1\n--x\n+ 1;\n"));
			//A comment line inside a statement is dropped, even one that ends in ";".
			CollectionAssert.AreEqual(new[] { "SELECT 1\n+ 1" },SqlForkMigrationStep.SplitStatements("SELECT 1\n-- not the end;\n+ 1;\n"));
			//A line inside an open quote is never a comment.
			CollectionAssert.AreEqual(new[] { "SELECT 'a\n-- b\n# c'" },SqlForkMigrationStep.SplitStatements("SELECT 'a\n-- b\n# c';\n"));
			//A backtick quote has no backslash escape.
			CollectionAssert.AreEqual(new[] { "SELECT 1 AS `a\\`" },SqlForkMigrationStep.SplitStatements("SELECT 1 AS `a\\`;\n"));
		}

		///<summary>The inputs of tools/test_sql_tools.py, test_statements_split_as_the_programs_runner_splits_them, with its expected results, so the
		///program's runner and tools/sql_steps.py cannot drift apart. Change both together.</summary>
		[TestMethod]
		public void Split_TheSameCasesAs_SqlStepsPy() {
			CollectionAssert.AreEqual(new[] { "CREATE TABLE t (n INT)","INSERT INTO t VALUES (1),\n  (2)","INSERT INTO t VALUES ('a;b')" },
				SqlForkMigrationStep.SplitStatements("-- Why.\nCREATE TABLE t (n INT);\n# note\nINSERT INTO t VALUES (1),\n  (2);\nINSERT INTO t VALUES ('a;b');\n"));
			CollectionAssert.AreEqual(new[] { "UPDATE t\nSET n = 2","SELECT `a\\`" },
				SqlForkMigrationStep.SplitStatements("UPDATE t\r\n-- why\r\nSET n = 2;\r\nSELECT `a\\`;\n"));
			Assert.AreEqual(0,SqlForkMigrationStep.SplitStatements("").Count,"An empty step is allowed.");
			CollectionAssert.AreEqual(new[] { "SELECT 1" },SqlForkMigrationStep.SplitStatements(";\n-- x\n;\nSELECT 1;\n"),"An empty statement is skipped.");
			foreach(string bad in new[] { "SELECT 1; SELECT 2;\n","SELECT 1; -- after\n","INSERT INTO t VALUES ('a;\nb');\n","SELECT 1\n","DELIMITER //\n",
				"SELECT 'open;\n" })
			{
				AssertSplitRefused(bad,"");
			}
		}

		[TestMethod]
		public void Split_RefusesWhatTheTwoRunnersCouldSplitDifferently() {
			AssertSplitRefused("SELECT 1; SELECT 2;\n","must end its line");
			AssertSplitRefused("SELECT 1; -- a trailing comment\n","must end its line");
			AssertSplitRefused("INSERT INTO t VALUES ('a;\nb');\n","inside an open quote");
			AssertSplitRefused("SELECT 1;\nSELECT 2\n","after the last");
			AssertSplitRefused("SELECT 'open\n","quote is still open");
			AssertSplitRefused("DELIMITER //\nSELECT 1//\nDELIMITER ;\n","DELIMITER");
			AssertSplitRefused("delimiter $$\n","DELIMITER");
		}

		///<summary>A "-- log: " comment line gives the log line of the statement that ends next; for tools/sql_steps.py it is an ordinary comment, so
		///the statements are the same.</summary>
		[TestMethod]
		public void Split_LogComments_BelongToTheNextStatement() {
			const string text="-- What the step does.\n-- log: Added {rows} row(s)\nINSERT INTO t\nSELECT 1;\nUPDATE t SET a=1;\n"
				+"INSERT INTO t\n  -- log: Inside the statement\nSELECT 2;\n";
			List<SqlForkMigrationStep.SqlStatement> list=SqlForkMigrationStep.Split(text);
			CollectionAssert.AreEqual(new[] { "INSERT INTO t\nSELECT 1","UPDATE t SET a=1","INSERT INTO t\nSELECT 2" },list.Select(x => x.Text).ToList());
			CollectionAssert.AreEqual(new[] { "Added {rows} row(s)",null,"Inside the statement" },list.Select(x => x.LogFormat).ToList());
			CollectionAssert.AreEqual(list.Select(x => x.Text).ToList(),SqlForkMigrationStep.SplitStatements(text));
			//The cases of tools/test_sql_tools.py for statements_with_logs(); change both together.
			foreach(string bad in new[] { "-- log: a\n-- log: b\nSELECT 1;\n","-- log:\nSELECT 1;\n","SELECT 1;\n-- log: after\n" }) {
				AssertSplitRefused(bad,"\"-- log:\"");
			}
			List<SqlForkMigrationStep.SqlStatement> listPy=SqlForkMigrationStep.Split("-- log: Granted {rows} row(s)\nINSERT INTO t VALUES (1);\nSELECT 1;\n");
			CollectionAssert.AreEqual(new[] { "INSERT INTO t VALUES (1)|Granted {rows} row(s)","SELECT 1|" },
				listPy.Select(x => x.Text+"|"+x.LogFormat).ToList());
			AssertSplitRefused("-- log: One\n-- log: Two\nSELECT 1;\n","a second \"-- log:\" line");
			AssertSplitRefused("-- log: \nSELECT 1;\n","an empty \"-- log:\" line");
			AssertSplitRefused("SELECT 1;\n-- log: Nothing after it\n","no statement after it");
		}

		[TestMethod]
		public void Step_TakesItsLevelFromTheFileName_AndItsNameFromTheFirstComment() {
			SqlForkMigrationStep step=new SqlForkMigrationStep("2026120101_probe_step.sql","﻿-- Probe: what the step does\nSELECT 1;\n");
			Assert.AreEqual(2026120101,step.Level);
			Assert.AreEqual("Probe: what the step does",step.Name);
			Assert.AreEqual("2026120101 2026120101_probe_step.sql",step.ToString());
			CollectionAssert.AreEqual(new[] { "SELECT 1" },step.ListStatements.ToList());
			ForkMigrationRunner.ValidateStep(step);
			Assert.AreEqual("probe step",new SqlForkMigrationStep("2026120101_probe_step.sql","SELECT 1;\n").Name,"Without a comment, the file name.");
			foreach(string name in new[] { "probe.sql","2026120101-probe.sql","2026120101_Probe.sql","202612010_probe.sql","2026120101_probe.txt" }) {
				AssertThrows(() => new SqlForkMigrationStep(name,""),"<level>_<name>.sql");
			}
			AssertThrows(() => new SqlForkMigrationStep("2026120101_probe.sql","SELECT 1; SELECT 2;\n"),"2026120101_probe.sql: line 1");
			AssertThrows(() => ForkMigrationRunner.ValidateStep(new SqlForkMigrationStep("2025120101_probe.sql","")),"a real date from 2026 on");
		}

		[TestMethod]
		public void Levels_AreUniqueAcrossCSharpAndSqlSteps() {
			AssertThrows(() => ForkMigrationRunner.ValidateLevelsUnique(new List<ForkMigrationStep> {
				new CSharpProbeStep(),new SqlForkMigrationStep("2026120102_twin.sql","") }),"2026120102 is used by CSharpProbeStep, 2026120102_twin.sql");
		}

		///<summary>GetSteps finds the SQL steps the library embeds, validated and in one level order with the C# steps.</summary>
		[TestMethod]
		public void GetSteps_IncludesTheEmbeddedSqlSteps_InLevelOrder() {
			List<SqlForkMigrationStep> listEmbedded=SqlForkMigrationStep.FromAssembly(typeof(ForkMigrationRunner).Assembly);
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			CollectionAssert.AreEqual(listEmbedded.Select(x => x.Level).ToList(),listSteps.OfType<SqlForkMigrationStep>().Select(x => x.Level).ToList());
			CollectionAssert.AreEqual(listSteps.Select(x => x.Level).OrderBy(x => x).ToList(),listSteps.Select(x => x.Level).ToList());
			Assert.IsTrue(listEmbedded.All(x => x.FileName==System.IO.Path.GetFileName(x.FileName)));
		}
		#endregion Splitting

		#region Running
		///<summary>SQL, C# and SQL steps in one level order: each statement runs with time_zone +00:00 and an empty sql_mode, whatever the session has;
		///the runner records each level exactly as for C# steps; RunAll runs the C# step again and skips the applied SQL steps.</summary>
		[TestMethod]
		public void Run_SqlAndCSharpSteps_InLevelOrder_RecordedTheSameWay() {
			RequireServer();
			string database=TestDb.ScratchName("sqlstep_run");
			TestDb.Recreate(database);
			try {
				TestDb.Connect(database);
				CreatePreferenceTable();
				string zoneSession=DataCore.GetScalar("SELECT @@SESSION.time_zone");
				Assert.AreNotEqual("+00:00",zoneSession,"The server's own time zone, so the test shows the step's setting.");
				List<ForkMigrationStep> listSteps=new List<ForkMigrationStep> {
					new SqlForkMigrationStep("2026120101_probe_first.sql","-- Probe: first SQL step\n"
						+"CREATE TABLE IF NOT EXISTS `sqlstepprobe` (\n  `Seq` int NOT NULL AUTO_INCREMENT,\n  `Who` varchar(20) NOT NULL,\n"
						+"  `Mode` varchar(255) NOT NULL,\n  `Zone` varchar(64) NOT NULL,\n  PRIMARY KEY (`Seq`)\n) ENGINE=MyISAM;\n"
						+"INSERT INTO `sqlstepprobe` (`Who`,`Mode`,`Zone`) SELECT 'sql1;', @@SESSION.sql_mode, @@SESSION.time_zone;\n"),
					new CSharpProbeStep(),
					new SqlForkMigrationStep("2026120103_probe_second.sql",
						"INSERT INTO `sqlstepprobe` (`Who`,`Mode`,`Zone`)\nSELECT 'sql2', @@SESSION.sql_mode, @@SESSION.time_zone;\n"),
				};
				ForkMigrationResult result=ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=listSteps });
				CollectionAssert.AreEqual(listSteps,result.ListStepsRun);
				CollectionAssert.AreEqual(new[] { "sql1;|+00:00","csharp|"+zoneSession,"sql2|+00:00" },ProbeRows());
				Assert.AreEqual("",DataCore.GetScalar("SELECT GROUP_CONCAT(DISTINCT `Mode`) FROM sqlstepprobe WHERE Who LIKE 'sql%'"),"Empty sql_mode.");
				Assert.AreEqual("2026120101,2026120102,2026120103",Pref(ForkMigrationRunner.PrefNameApplied));
				Assert.AreEqual("2026120103",Pref(ForkMigrationRunner.PrefNameSchemaLevel));
				Assert.AreEqual("",Pref(ForkMigrationRunner.PrefNameInProgress));
				Assert.IsTrue(result.ListChanges.Any(x => x.StartsWith("2026120101: "+SqlForkMigrationStep.STATEMENT_PREFIX+"CREATE TABLE",StringComparison.Ordinal)),
					string.Join("\r\n",result.ListChanges));
				Assert.AreEqual(SqlForkMigrationStep.STATEMENT_PREFIX.Trim(),"SET STATEMENT sql_mode='', time_zone='+00:00' FOR",
					"tools/sql_steps.py sends the same prefix.");
				//A second run runs nothing; RunAll runs the C# step again and never an applied SQL step.
				Assert.AreEqual(0,ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=listSteps }).ListStepsRun.Count);
				ForkMigrationResult resultAll=ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=listSteps,RunAll=true });
				CollectionAssert.AreEqual(new[] { listSteps[1] },resultAll.ListStepsRun);
				CollectionAssert.AreEqual(new[] { listSteps[0],listSteps[2] },resultAll.ListStepsSkipped);
				Assert.AreEqual(4,ProbeRows().Count,"The C# probe inserts each time; the SQL steps did not run again.");
			}
			finally {
				TestDb.Drop(database);
			}
		}

		///<summary>A statement with a "-- log: " line logs it, with the rows it changed, only when it changed at least one; a statement without one
		///logs itself and its row count. A step whose logged statements change nothing has changed nothing.</summary>
		[TestMethod]
		public void Apply_LogsTheLogLine_OnlyWhenTheStatementChangedRows() {
			RequireServer();
			string database=TestDb.ScratchName("sqlstep_log");
			TestDb.Recreate(database);
			try {
				TestDb.Connect(database);
				CreatePreferenceTable();
				DataCore.NonQ("CREATE TABLE `sqlsteplog` (`a` int NOT NULL) ENGINE=MyISAM");
				SqlForkMigrationStep step=new SqlForkMigrationStep("2026120105_probe_log.sql","-- Probe: log lines\n"
					+"-- log: Added {rows} row(s)\nINSERT INTO `sqlsteplog` (`a`) SELECT 1 UNION ALL SELECT 2;\n"
					+"-- log: Never shown\nINSERT INTO `sqlsteplog` (`a`) SELECT 3 FROM DUAL WHERE 1=0;\n"
					+"UPDATE `sqlsteplog` SET `a`=`a` WHERE 1=0;\n");
				ForkMigrationContext context=new ForkMigrationContext(database);
				step.Apply(context);
				CollectionAssert.AreEqual(new[] { "Added 2 row(s)",SqlForkMigrationStep.STATEMENT_PREFIX+"UPDATE `sqlsteplog` SET `a`=`a` WHERE 1=0 -- 0 row(s)" },
					context.ListChanges.ToList());
				SqlForkMigrationStep stepQuiet=new SqlForkMigrationStep("2026120106_probe_quiet.sql",
					"-- log: Never shown\nINSERT INTO `sqlsteplog` (`a`) SELECT 3 FROM DUAL WHERE 1=0;\n");
				ForkMigrationResult result=ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=new List<ForkMigrationStep> { stepQuiet } });
				Assert.AreEqual(1,result.ListStepsRun.Count);
				Assert.AreEqual(0,result.ListStepsChanged.Count,"Found nothing to change.");
			}
			finally {
				TestDb.Drop(database);
			}
		}

		///<summary>The checks of all pending steps are asked before the first step runs, and everything that is in the way is named at once: a refusal half way would leave a database that neither this program nor the
		///one before opens. A step that is applied already is not asked.</summary>
		[TestMethod]
		public void Run_AsksEveryCheckFirst_AndNamesAllThatIsInTheWay() {
			RequireServer();
			string database=TestDb.ScratchName("sqlstep_checks");
			TestDb.Recreate(database);
			try {
				TestDb.Connect(database);
				CreatePreferenceTable();
				DataCore.NonQ("INSERT INTO preference (PrefName,ValueString) VALUES ('"+ForkMigrationRunner.PrefNameApplied+"','2026120100')");
				DataCore.NonQ("CREATE TABLE `sqlstepwait` (`Num` int NOT NULL,`Kind` int NOT NULL) ENGINE=MyISAM");
				DataCore.NonQ("INSERT INTO `sqlstepwait` VALUES (0,0),(5,1),(7,1),(9,2)");
				List<ForkMigrationStep> listSteps=new List<ForkMigrationStep> {
					new SqlForkMigrationStep("2026120100_probe_applied.sql","-- check: SELECT `Num` FROM `sqlstepwait` WHERE `Kind`=0\n"),
					new SqlForkMigrationStep("2026120101_probe_first.sql","CREATE TABLE IF NOT EXISTS `sqlstepdone` (`a` int NOT NULL) ENGINE=MyISAM;\n"),
					new SqlForkMigrationStep("2026120102_probe_one.sql","-- check: SELECT `Num` FROM `sqlstepwait` WHERE `Kind`=1 ORDER BY `Num`\nINSERT INTO `sqlstepdone` (`a`) VALUES (1);\n"),
					new SqlForkMigrationStep("2026120103_probe_two.sql","-- check: SELECT `Num` FROM `sqlstepwait` WHERE `Kind`=2\n"),
				};
				ForkMigrationCheckException ex=Assert.ThrowsExactly<ForkMigrationCheckException>(() => ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=listSteps }));
				Assert.AreEqual("SQL fork migration step 2026120102_probe_one.sql: its check found 2 row(s) that must be corrected first, so nothing was changed: 5, 7.\r\n"
					+"SQL fork migration step 2026120103_probe_two.sql: its check found 1 row(s) that must be corrected first, so nothing was changed: 9.",ex.Message);
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='sqlstepdone'"),"Not even the step before them ran.");
				Assert.AreEqual("2026120100",Pref(ForkMigrationRunner.PrefNameApplied));
				Assert.IsTrue(string.IsNullOrEmpty(Pref(ForkMigrationRunner.PrefNameInProgress)));
				DataCore.NonQ("DELETE FROM `sqlstepwait` WHERE `Kind`>0");
				Assert.AreEqual(3,ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=listSteps }).ListStepsRun.Count,"A step may be a check alone.");
				Assert.AreEqual("2026120100,2026120101,2026120102,2026120103",Pref(ForkMigrationRunner.PrefNameApplied));
			}
			finally {
				TestDb.Drop(database);
			}
		}

		///<summary>A SQL step whose statement fails stops the run with the server's error, stays in progress, and the next run refuses: the statements
		///before the failing one have run (MyISAM rolls nothing back), so the database needs its backup.</summary>
		[TestMethod]
		public void Run_AFailedSqlStep_StaysInProgress() {
			RequireServer();
			string database=TestDb.ScratchName("sqlstep_fail");
			TestDb.Recreate(database);
			try {
				TestDb.Connect(database);
				CreatePreferenceTable();
				SqlForkMigrationStep step=new SqlForkMigrationStep("2026120104_probe_fails.sql",
					"CREATE TABLE IF NOT EXISTS `sqlstepdone` (`a` int NOT NULL) ENGINE=MyISAM;\nINSERT INTO `nosuchtable` (`a`) VALUES (1);\n");
				List<ForkMigrationStep> listSteps=new List<ForkMigrationStep> { step };
				Exception? exception=null;
				try {
					ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=listSteps });
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception,"The failing statement stops the run.");
				StringAssert.Contains(exception!.Message,"nosuchtable");
				Assert.AreEqual("2026120104",Pref(ForkMigrationRunner.PrefNameInProgress));
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='sqlstepdone'"));
				Assert.IsTrue(string.IsNullOrEmpty(Pref(ForkMigrationRunner.PrefNameApplied)));
				AssertThrows(() => ForkMigrationRunner.Run(new ForkMigrationOptions { ListSteps=listSteps }),"was interrupted");
			}
			finally {
				TestDb.Drop(database);
			}
		}
		#endregion Running

		#region Helpers
		///<summary>A C# step between the two SQL probe steps. It records the session's own time zone, which no SET STATEMENT changes.</summary>
		[ForkMigration(2026120102,"Probe: C# step between two SQL steps")]
		private class CSharpProbeStep:ForkMigrationStep {
			public override void Apply(ForkMigrationContext context) {
				context.Execute("INSERT INTO `sqlstepprobe` (`Who`,`Mode`,`Zone`) SELECT 'csharp', @@SESSION.sql_mode, @@SESSION.time_zone","sqlstepprobe");
			}
		}

		private static void RequireServer() {
			string? skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
		}

		///<summary>A preference table with the columns the runner reads and writes.</summary>
		private static void CreatePreferenceTable() {
			DataCore.NonQ("CREATE TABLE `preference` (`PrefNum` bigint(20) NOT NULL AUTO_INCREMENT,`PrefName` varchar(255) NOT NULL DEFAULT '',"
				+"`ValueString` mediumtext NOT NULL,`Comments` text DEFAULT NULL,PRIMARY KEY (`PrefNum`)) ENGINE=MyISAM");
		}

		private static List<string> ProbeRows() {
			return DataCore.GetTable("SELECT Who,Zone FROM sqlstepprobe ORDER BY Seq").Select()
				.Select(x => x["Who"].ToString()+"|"+x["Zone"].ToString()).ToList();
		}

		private static string? Pref(string prefName) {
			System.Data.DataTable table=DataCore.GetTable("SELECT ValueString FROM preference WHERE PrefName='"+POut.String(prefName)+"'");
			return table.Rows.Count==0 ? null : table.Rows[0][0].ToString();
		}

		private static void AssertSplitRefused(string text,string expected) {
			try {
				SqlForkMigrationStep.SplitStatements(text);
			}
			catch(FormatException ex) {
				StringAssert.Contains(ex.Message,expected);
				return;
			}
			Assert.Fail("Not refused: "+text);
		}

		private static void AssertThrows(Action action,string expected) {
			try {
				action();
			}
			catch(ApplicationException ex) {
				StringAssert.Contains(ex.Message,expected);
				return;
			}
			Assert.Fail("Expected an exception with: "+expected);
		}
		#endregion Helpers
	}
}
