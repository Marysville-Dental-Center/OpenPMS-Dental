// SPEED step 1 (docs/specs/speed.md, section 2): which commands go over connections that are not reset, and every place of the program's source
// whose SQL changes the session of its connection.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class SessionSqlTests {
		[TestMethod]
		public void IsPlain_WhatLeavesNothing() {
			foreach(string command in new[] {
				"SELECT 1","  \r\n\tselect * FROM patient WHERE LName='O\\'Brien; SET @x=1'","(SELECT 1) UNION (SELECT 2)","SHOW GLOBAL VARIABLES WHERE Variable_name='sql_mode'",
				"WITH x AS (SELECT 1) SELECT * FROM x","UPDATE preference SET ValueString='SET SESSION sql_mode'","DELETE FROM a WHERE b=1;INSERT INTO a (b) VALUES(2);",
				"REPLACE INTO a VALUES(1)","SELECT @@version","-- SET SESSION a=1\nSELECT 1 # GET_LOCK\n","/* SET @x=1; */ SELECT 1","SELECT 'it''s @x', \"a@b.example.com\", `odd;@name` FROM a",
				"SELECT 5--1","SELECT 1;;",
			}) {
				Assert.IsTrue(SessionSql.IsPlain(command),command);
			}
			Assert.IsTrue(SessionSql.IsPlain("INSERT INTO a (Note,B) VALUES(@paramNote,@B)",new[] { "@paramNote","b" }),"The command's own parameters.");
		}

		[TestMethod]
		public void IsPlain_WhatMayLeaveSomething_IsNot() {
			foreach(string command in new[] {
				null,"","   ",";","-- only a comment","SET SESSION sql_mode=''","SET SESSION sql_log_bin=0;DELETE FROM a;SET SESSION sql_log_bin=1;","SET group_concat_max_len=4294967295;SELECT 1",
				"SELECT 1; SET @pos=0","SET @pos=0;SELECT @pos:=@pos+1 FROM a","SELECT @pos","SELECT MAX(x) INTO @m FROM a","SELECT @`odd`","CREATE TEMPORARY TABLE a (b INT)",
				"DROP TABLE IF EXISTS a","ALTER TABLE a ADD b INT","SELECT GET_LOCK('a',5)","SELECT RELEASE_LOCK('a')","LOCK TABLES a WRITE","UNLOCK TABLES","START TRANSACTION","BEGIN","COMMIT",
				"SELECT LAST_INSERT_ID()","SELECT @@identity","SELECT SQL_CALC_FOUND_ROWS * FROM a LIMIT 1","SELECT FOUND_ROWS()","SELECT ROW_COUNT()","SHOW WARNINGS","SHOW ERRORS LIMIT 1",
				"SET NAMES utf8mb4","USE other","PREPARE a FROM 'SELECT 1'","HANDLER a OPEN","CALL a()","SET GLOBAL sql_mode=''","KILL 5",
				"/*!40101 SET SQL_MODE='' */; SELECT 1","SELECT 1 /*!40101 , @x:=1 */","SELECT 1 /*M!100100 , 2 */","SELECT 'not closed","SELECT 1 /* not closed","'a' SELECT 1",
				"SELECT 1; EXPLAIN SELECT 2","{ SELECT 1",
			}) {
				Assert.IsFalse(SessionSql.IsPlain(command),command);
			}
			Assert.IsFalse(SessionSql.IsPlain("INSERT INTO a VALUES(@paramNote,@other)",new[] { "@paramNote" }),"Not a parameter of the command.");
		}

		[TestMethod]
		public void ChangesServer_OnlySetGlobal() {
			Assert.IsTrue(SessionSql.ChangesServer("SET GLOBAL sql_mode=''"));
			Assert.IsTrue(SessionSql.ChangesServer("set @@global.sql_mode=''"));
			Assert.IsFalse(SessionSql.ChangesServer("SHOW GLOBAL VARIABLES"));
			Assert.IsFalse(SessionSql.ChangesServer("SET SESSION sql_log_bin=0;SELECT 1"));
			Assert.IsFalse(SessionSql.ChangesServer(null));
		}

		private const string SAME_TEXT="set and used in one text";
		private const string OWN_CONNECTION="a connection of its own, with the reset";
		///<summary>Every place whose SQL changes the session, looked at: file, what, how often, and why nothing of it reaches another command. None is plain, so each goes over the
		///pool with the reset. A new place: make sure it does not go over a plain connection and does not rely on a later command getting the same connection, then add it.</summary>
		private static readonly (string File,string What,int Count,string Reason)[] _arrayKnown=new[] {
			("ODR/DataConnection.cs","LAST_INSERT_ID(",1,OWN_CONNECTION),
			("OpenPmsDental/Forms/FormXChargeReconcile.cs","SET @",1,SAME_TEXT),
			("OpenPmsDental/Forms/FormXChargeReconcile.cs","@POS:=",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Data Interface/DatabaseMaintenances.cs","SET GROUP_CONCAT_MAX_LEN=",2,SAME_TEXT),
			("OpenPmsDentalBusiness/Data Interface/Documents.cs","BEGINTRANSACTION(",1,OWN_CONNECTION),
			("OpenPmsDentalBusiness/Data Interface/EhrLabs.cs","GET_LOCK",1,OWN_CONNECTION),
			("OpenPmsDentalBusiness/Data Interface/EhrLabs.cs","RELEASE_LOCK",1,OWN_CONNECTION),
			("OpenPmsDentalBusiness/Data Interface/FeeScheds.cs","@NEWORDER:=",4,SAME_TEXT),
			("OpenPmsDentalBusiness/Data Interface/ImagingDeviceSettings.cs","GET_LOCK",1,OWN_CONNECTION),
			("OpenPmsDentalBusiness/Data Interface/ImagingDeviceSettings.cs","RELEASE_LOCK",1,OWN_CONNECTION),
			("OpenPmsDentalBusiness/Data Interface/Procedures.cs","SET @",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Data Interface/Procedures.cs","@MAXPROCNUM:=",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Data Interface/Procedures.cs","@ROW:=",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Data Interface/Schedules.cs","SET SESSION",1,"undone by the reset before its query, as before; goes away with step 2"),
			("OpenPmsDentalBusiness/Db Multi Table/MiscData.cs","SET GLOBAL",2,"the server's setting: DataConnection empties the pools"),
			("OpenPmsDentalBusiness/Db Multi Table/MiscData.cs","SET SESSION",2,"off and on again in one text; after an error the reset puts it back"),
			("OpenPmsDentalBusiness/Db/LargeTableHelper.cs","SET @",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Db/LargeTableHelper.cs","@MAXPRIKEY:=",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Db/LargeTableHelper.cs","@ROW:=",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Misc/ForkMigrations/SqlForkMigrationStep.cs","SET STATEMENT",1,"for the one statement only"),
			("OpenPmsDentalBusiness/Misc/LetterMergesQueries.cs","SET @",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Reports/RpDentalSealantMeasure.cs","SET @",2,SAME_TEXT),
			("OpenPmsDentalBusiness/Reports/RpNewPatients.cs","SET @",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Reports/RpNewPatients.cs","@POS:=",1,SAME_TEXT),
			("OpenPmsDentalBusiness/Reports/RpPPOwriteoff.cs","SET @",4,SAME_TEXT),
			("OpenPmsDentalBusiness/Reports/RpWriteoffSheet.cs","SET @",1,SAME_TEXT),
		};
		///<summary>Not the program's: the tests, other projects' code, the developers' tools with connections of their own, and what a build leaves.</summary>
		private static readonly string[] _arrayFoldersLeftOut=new[] { "tests","UnitTests","third-party","tools","bin","obj","node_modules",".git",".claude",".vs" };
		private const string SETTINGS=@"autocommit|sql_\w+|group_concat_max_len|time_zone|foreign_key_checks|unique_checks|tx_\w+|transaction_\w+|max_\w+|wait_timeout|interactive_timeout|net_\w+|"
			+@"lock_wait_timeout|innodb_\w+|character_set_\w+|collation_\w+|timestamp|insert_id|last_insert_id|optimizer_\w+|tmp_table_size|old_\w+|low_priority_updates|lc_\w+|div_\w+|profiling";
		private static readonly Regex _regexSession=new Regex(@"\bSET\s+(?:(?:SESSION|LOCAL|GLOBAL|PERSIST)\s+(?:TRANSACTION\b|\w*\s*(?:=|""))|(?:STATEMENT|NAMES|CHARACTER\s+SET|CHARSET|TRANSACTION|ROLE)\b|@|(?:"+SETTINGS+@")\s*=)"
			+@"|@\w+\s*:=|\b(?:CREATE\s+(?:OR\s+REPLACE\s+)?|DROP\s+)TEMPORARY\b|\b(?:GET_LOCK|RELEASE_LOCK|RELEASE_ALL_LOCKS)\b|\b(?:UN)?LOCK\s+TABLES?\b|\bWITH\s+READ\s+LOCK\b"
			+@"|\b(?:LAST_INSERT_ID|FOUND_ROWS|ROW_COUNT|LASTVAL)\s*\(|\bSELECT\s+SQL_CALC_FOUND_ROWS\b|\bSTART\s+TRANSACTION\b|\bPREPARE\s+\w+\s+FROM\b|\bHANDLER\s+\w+\s+(?:OPEN|READ|CLOSE)\b"
			+@"|\bSHOW\s+(?:WARNINGS|ERRORS)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		///<summary>Comments, then the kinds of string literals, then characters.</summary>
		private static readonly Regex _regexToken=new Regex(@"//[^\n]*|/\*.*?\*/|\$*""""""[\s\S]*?""""""|(?:\$@|@\$|@)""(?:""""|[^""])*""|\$?""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])*'",
			RegexOptions.Singleline|RegexOptions.CultureInvariant);

		[TestMethod]
		public void Source_EverySqlThatChangesTheSession_IsKnown() {
			string root=GetRoot();
			List<string> listFound=new List<string>();
			int countFiles=0;
			foreach(string path in GetSourceFiles(root)) {
				countFiles++;
				string file=Path.GetRelativePath(root,path).Replace('\\','/');
				if(file=="DataConnectionBase/SessionSql.cs") {
					continue;//the words themselves
				}
				listFound.AddRange(FindSessionChanges(File.ReadAllText(path)).GroupBy(x => x).Select(x => file+" | "+x.Key+" | "+x.Count()));
			}
			Assert.IsTrue(countFiles>3000,"The scan read only "+countFiles+" files.");
			List<string> listKnown=_arrayKnown.Select(x => x.File+" | "+x.What+" | "+x.Count).ToList();
			string text="New SQL that changes its session (see the summary of _arrayKnown):\r\n"+string.Join("\r\n",listFound.Except(listKnown))
				+"\r\nNo longer there:\r\n"+string.Join("\r\n",listKnown.Except(listFound));
			CollectionAssert.AreEquivalent(listKnown,listFound,text);
		}

		[TestMethod]
		public void Scan_FindsEachKind_AndNoCommentsOrColumns() {
			CollectionAssert.AreEqual(new[] { "SET SESSION","SET @","@X:=","CREATE TEMPORARY","GET_LOCK","LOCK TABLES","LAST_INSERT_ID(","SET NAMES","SET TIME_ZONE=","START TRANSACTION","BEGINTRANSACTION(" },
				FindSessionChanges("a(\"set  session x=1\"); b=@\"SET @x=0; SELECT @x:=1\"; c($\"CREATE TEMPORARY TABLE {t}\"); d(\"SELECT GET_LOCK('a',1)\"+\"LOCK TABLES a READ\"+\"SELECT LAST_INSERT_ID()\");"
					+"e(\"SET NAMES utf8;SET time_zone='+00:00'\"); con.BeginTransaction(); f(\"START TRANSACTION\");"));
			Assert.AreEqual(0,FindSessionChanges("//\"SET SESSION x=1\"\r\n/* \"SET @x=1\" */ a(\"UPDATE statement SET StatementNum=1, SessionNum=2\"); b(\"UPDATE a SET \"+c);").Count);
		}

		///<summary>ConnectionReset is off in one place, and only DataConnection takes such a connection.</summary>
		[TestMethod]
		public void Source_OnlyDataConnection_UsesPlainConnections() {
			string root=GetRoot();
			List<string> listReset=new List<string>();
			List<string> listUse=new List<string>();
			foreach(string path in GetSourceFiles(root)) {
				string text=Regex.Replace(File.ReadAllText(path),@"//[^\n]*","");
				if(Regex.IsMatch(text,@"ConnectionReset\s*=|Connection\s*Reset\s*=",RegexOptions.IgnoreCase)) {
					listReset.Add(Path.GetFileName(path));
				}
				if(text.Contains("NewPlainMySqlConnection(")) {
					listUse.Add(Path.GetFileName(path));
				}
			}
			CollectionAssert.AreEquivalent(new[] { "PlainConnections.cs" },listReset,string.Join(", ",listReset));
			CollectionAssert.AreEquivalent(new[] { "DataConnection.cs","DbConnectionSecurity.cs" },listUse,string.Join(", ",listUse));
		}

		private static List<string> FindSessionChanges(string source) {
			List<string> listFound=new List<string>();
			string code=_regexToken.Replace(source,match => {
				if(match.Value[0]!='/' && match.Value[0]!='\'') {
					listFound.AddRange(_regexSession.Matches(match.Value).Select(x => GetKind(x.Value)));
				}
				return match.Value.StartsWith("//",StringComparison.Ordinal) || match.Value.StartsWith("/*",StringComparison.Ordinal) ? "" : "\"\"";
			});
			int index=0;
			while((index=code.IndexOf(".BeginTransaction",index,StringComparison.Ordinal))>=0) {
				listFound.Add("BEGINTRANSACTION(");
				index++;
			}
			//In the order of the text but for the calls, which are looked for afterwards.
			return listFound;
		}

		private static string GetKind(string found) {
			found=Regex.Replace(Regex.Replace(found,@"\s+"," "),@"\s*(:?=|\()$","$1").ToUpperInvariant();
			return Regex.Replace(found,@"^(SET (?:SESSION|LOCAL|GLOBAL|PERSIST)) .*$","$1");
		}

		private static IEnumerable<string> GetSourceFiles(string folder) {
			foreach(string path in Directory.GetFiles(folder,"*.cs")) {
				yield return path;
			}
			foreach(string folderChild in Directory.GetDirectories(folder)) {
				if(_arrayFoldersLeftOut.Contains(Path.GetFileName(folderChild),StringComparer.OrdinalIgnoreCase)) {
					continue;
				}
				foreach(string path in GetSourceFiles(folderChild)) {
					yield return path;
				}
			}
		}

		private static string GetRoot() {
			DirectoryInfo directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
			while(!File.Exists(Path.Combine(directoryInfo.FullName,"LICENSE")) || !File.Exists(Path.Combine(directoryInfo.FullName,"NOTICE"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo.FullName;
		}
	}
}
