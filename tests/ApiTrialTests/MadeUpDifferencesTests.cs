// Made-up differences, each of which the harness must find, and as nothing else (docs/specs/api-trial.md, section 9): two small databases with a few of the program's tables, the same
// rows added to both under other numbers, and then one of them changed as a fault of the API would leave it. No process, no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class MadeUpDifferencesTests {
		private static readonly string[] _arrayTables=new[] { "patient","procedurelog","procnote","securitylog","signalod","stateabbr" };
		private static readonly TrialDatabaseAddress _addressA=new TrialDatabaseAddress { Name=ScratchPair.MakePrefix()+"a" };
		private static readonly TrialDatabaseAddress _addressB=_addressA.WithName(_addressA.Name.Substring(0,_addressA.Name.Length-1)+"b");
		///<summary>The stamp is not written again: it stays the one from two seconds before.</summary>
		private const string FAULT_STAMP="UPDATE procedurelog SET DateTStamp=@stamp WHERE ProcNum=1";
		private static string? _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchPair.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			string schema=File.ReadAllText(RepoFile.Find("db","init","new-database.sql"));
			string tables=string.Concat(_arrayTables.Select(x => Regex.Match(schema,"CREATE TABLE `"+x+"` \\(.*?;\\r?\\n",RegexOptions.Singleline).Value));
			foreach(TrialDatabaseAddress address in new[] { _addressA,_addressB }) {
				using MySqlConnection mySqlConnection=address.Open(isDatabaseNamed:false);
				Execute(mySqlConnection,"CREATE DATABASE `"+address.Name+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci;USE `"+address.Name+"`;"+tables);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null) {
				return;
			}
			using MySqlConnection mySqlConnection=_addressA.Open(isDatabaseNamed:false);
			Execute(mySqlConnection,"DROP DATABASE IF EXISTS `"+_addressA.Name+"`;DROP DATABASE IF EXISTS `"+_addressB.Name+"`");
		}

		private static void Execute(MySqlConnection mySqlConnection,string command) {
			using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
			mySqlCommand.ExecuteNonQuery();
		}

		///<summary>The start: the same on both sides, but for the numbers new rows will get. The old procedure was stamped two seconds ago, as a row is that the action has just arranged.</summary>
		private static void Fill(MySqlConnection mySqlConnection,int first) {
			Execute(mySqlConnection,string.Concat(_arrayTables.Select(x => "TRUNCATE "+x+";"))
				+"INSERT INTO patient (PatNum,LName,FName) VALUES (1,'Example','Robin');INSERT INTO stateabbr (StateAbbrNum,Description,Abbr) VALUES (1,'Oregon','OR'),(2,'Washington','WA');"
				+"INSERT INTO procedurelog (ProcNum,PatNum,ProcFee,ProcDate,DateTStamp) VALUES (1,1,50,'2026-01-02',NOW()-INTERVAL 2 SECOND);"
				+string.Concat(new[] { "procedurelog","procnote","securitylog","signalod" }.Select(x => "ALTER TABLE "+x+" AUTO_INCREMENT="+first+";")));
		}

		///<summary>A procedure with a note, its line in the Audit Trail and a signal; and the fee of the old one is changed.</summary>
		private static void Act(MySqlConnection mySqlConnection) {
			Execute(mySqlConnection,"INSERT INTO procedurelog (PatNum,ProcFee,ProcDate,SecDateEntry) VALUES (1,80,'2026-03-04',NOW());SET @p=LAST_INSERT_ID();"
				+"INSERT INTO procnote (PatNum,ProcNum,Note,EntryDateTime) VALUES (1,@p,'A made-up note.',NOW());"
				+"INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum,FKey) VALUES (82,1,NOW(),CONCAT('Procedure ',@p,' added.'),1,0);"
				+"INSERT INTO signalod (IType,FKeyType,FKey,MsgValue,SigDateTime) VALUES (30,'PatNum',1,'',NOW());UPDATE procedurelog SET ProcFee=55 WHERE ProcNum=1");
		}

		///<summary>A trial does not begin while both sides would give new rows the same numbers, or nearly.</summary>
		[TestMethod]
		public void NextNumbers_MustBeApart() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			using(MySqlConnection mySqlConnectionA=_addressA.Open()) {
				Fill(mySqlConnectionA,10);
			}
			using(MySqlConnection mySqlConnectionB=_addressB.Open()) {
				Fill(mySqlConnectionB,1000);
			}
			string message=Assert.ThrowsExactly<TrialRefusedException>(() => KeyNumbers.CheckApart(_addressA,_addressB)).Message;
			StringAssert.Contains(message,"patient, procedurelog, procnote, securitylog, signalod and 1 more tables");
			KeyNumbers.SetApart(_addressA,_addressB);
			KeyNumbers.CheckApart(_addressA,_addressB);
		}

		[TestMethod]
		public void EachFault_IsFound_AsWhatItIs() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			(string Fault,string Expected)[] arrayFaults=new[] {
				("SELECT 1",""),//the control: nothing is found when nothing is wrong
				("UPDATE procedurelog SET ProcFee=81 WHERE ProcNum=@p","Value procedurelog.ProcFee"),
				("UPDATE procedurelog SET ProcFee=80.0000001 WHERE ProcNum=@p","Value procedurelog.ProcFee"),
				("UPDATE procedurelog SET ProcDate='0000-00-00' WHERE ProcNum=@p","Value procedurelog.ProcDate"),
				("UPDATE procedurelog SET SecDateEntry=SecDateEntry+INTERVAL 8 HOUR WHERE ProcNum=@p","Value procedurelog.SecDateEntry"),
				("UPDATE procedurelog SET ProcFee=50 WHERE ProcNum=1","Value procedurelog.ProcFee"),
				(FAULT_STAMP,"Value procedurelog.DateTStamp"),
				("DELETE FROM procedurelog WHERE ProcNum=1","Deleted procedurelog."),
				("UPDATE procnote SET Note=CONCAT(Note,' ')","Value procnote.Note"),
				("UPDATE procnote SET Note=NULL","Value procnote.Note"),
				("UPDATE procnote SET ProcNum=1","Value procnote.ProcNum"),
				("DELETE FROM procnote","Added procnote."),
				("INSERT INTO procnote (PatNum,ProcNum,Note) VALUES (1,1,'Another')","Added procnote."),
				("UPDATE stateabbr SET Description='Elsewhere' WHERE StateAbbrNum=1","Value stateabbr.Description"),
				("DELETE FROM stateabbr WHERE StateAbbrNum=1","Deleted stateabbr."),
				("DELETE FROM securitylog","Added securitylog."),
				("UPDATE securitylog SET LogText=REPLACE(LogText,'added','Added')","Value securitylog.LogText"),
				("UPDATE securitylog SET LogText='Procedure 1 added.'","Value securitylog.LogText"),
				("DELETE FROM signalod","Signal signalod."),
				("INSERT INTO signalod (IType,FKeyType,FKey,MsgValue) VALUES (4,'Undefined',0,'')","Signal signalod."),
			};
			using MySqlConnection mySqlConnectionA=_addressA.Open();
			using MySqlConnection mySqlConnectionB=_addressB.Open();
			string problems="";
			foreach((string fault,string expected) in arrayFaults) {
				Fill(mySqlConnectionA,10);
				Fill(mySqlConnectionB,1000);
				using DatabaseWatcher databaseWatcherA=new DatabaseWatcher(_addressA);
				using DatabaseWatcher databaseWatcherB=new DatabaseWatcher(_addressB);
				SideResult sideResultA=new SideResult { Start=DateTime.Now };
				SideResult sideResultB=new SideResult { Start=DateTime.Now };
				Execute(mySqlConnectionB,"SET @stamp=(SELECT DateTStamp FROM procedurelog WHERE ProcNum=1)");
				Act(mySqlConnectionA);
				Act(mySqlConnectionB);
				Execute(mySqlConnectionB,fault);
				sideResultA.End=sideResultB.End=DateTime.Now;
				string[] arrayChanged=databaseWatcherA.FindChanged().Union(databaseWatcherB.FindChanged()).ToArray();
				databaseWatcherA.AddChanges(sideResultA,arrayChanged);
				databaseWatcherB.AddChanges(sideResultB,arrayChanged);
				Difference[] arrayDifferences=new Comparer(TrialRun.ReadColumnRules(databaseWatcherA,isPart:true),new KeyPairs()).Compare(sideResultA,sideResultB,isActCompared:true).ToArray();
				if(fault==FAULT_STAMP) {
					Assert.AreEqual(0,new Comparer(TrialRun.ReadColumnRules(databaseWatcherA,isPart:true),new KeyPairs()).Compare(sideResultA,sideResultB).Count,
						"Without the rule of times that one side wrote it is missed.");
				}
				string found=string.Join(" + ",arrayDifferences.Select(x => x.Kind+" "+x.Table+"."+x.Column));
				if(found!=expected) {
					problems+=fault+"\r\n  must be found as ["+expected+"], was ["+found+"]: "+string.Join("; ",arrayDifferences.Select(x => x.ToString()))+"\r\n";
				}
			}
			Assert.AreEqual("",problems);
		}
	}
}
