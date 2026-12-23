// AUDIT-SSN (docs/port-notes/AUDIT-SSN.md; owner, 2026-12-22: "Remove the numbers"): fork migration step 2026122220 takes the Social Security
// numbers out of the audit trail entries the form import window wrote ("SSN changed from '<old>' to '<new>'" becomes "SSN changed") and deletes
// those entries' old hashes, and touches nothing else. The scratch database is named auditssn_<run>_<purpose> and dropped afterwards. Synthetic
// rows only; the numbers start with 000, which no real one does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class AuditSsnRemovedStepTests {
		private const long LEVEL=2026122220;
		private const string PREFIX="auditssn_";
		private const string HEAD="synthetic imported Pat Sampleton. The following fields were changed: \r\n";
		private const string LNAME="LName changed from 'Sample' to 'Sampleton'\r\n";
		private const string CITY="City changed from '' to 'Exampleville'\r\n";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+Environment.ProcessId;

		///<summary>What the form import window wrote, and what is left of it.</summary>
		private static readonly (string What,string Before,string After)[] _arrayCases={
			("between other fields",HEAD+LNAME+"SSN changed from '000123456' to '000654321'\r\n"+CITY,HEAD+LNAME+"SSN changed\r\n"+CITY),
			("the first field",HEAD+"SSN changed from '000123456' to '000654321'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("the last field",HEAD+LNAME+"SSN changed from '000123456' to '000654321'\r\n",HEAD+LNAME+"SSN changed\r\n"),
			("the last line, without a line end",HEAD+"SSN changed from '000123456' to '000654321'",HEAD+"SSN changed"),
			("the whole text","SSN changed from '000123456' to '000654321'","SSN changed"),
			("dashes, a quote and slashes",HEAD+"SSN changed from '000-12-3456' to '000/65'43\\21'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("a value that looks like the line's own words",HEAD+"SSN changed from '000' to '12' to '3456'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("letters",HEAD+"SSN changed from 'none' to '000 12 3456 (mother's)'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("an empty old value",HEAD+"SSN changed from '' to '000654321'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("an empty new value",HEAD+"SSN changed from '000123456' to ''\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("two in one text",HEAD+"SSN changed from '000123456' to '000654321'\r\nSSN changed from '000654321' to '000111222'\r\n"+CITY,
				HEAD+"SSN changed\r\nSSN changed\r\n"+CITY),
			("the old value over two lines",HEAD+LNAME+"SSN changed from '000\r\n123456' to '000654321'\r\n"+CITY,HEAD+LNAME+"SSN changed\r\n"+CITY),
			("the new value over two lines",HEAD+"SSN changed from '000123456' to '000\r\n654321'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("both values over three lines",HEAD+"SSN changed from '000\r\n12\r\n3456' to '000\r\n65\r\n4321'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("a blank line inside",HEAD+"SSN changed from '000123456' to '000\r\n\r\n654321'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("a break by a line feed alone",HEAD+"SSN changed from '000\n123456' to '000\n654321'\r\n"+CITY,HEAD+"SSN changed\r\n"+CITY),
			("the last field, with a break",HEAD+LNAME+"SSN changed from '' to '000\r\n654321'\r\n",HEAD+LNAME+"SSN changed\r\n"),
			("the last field, with a break and no line end",HEAD+"SSN changed from '' to '000\r\n654321'",HEAD+"SSN changed"),
			("two in one text, both with a break",HEAD+"SSN changed from '000\r\n123456' to ''\r\nSSN changed from '' to '000\r\n654321'\r\n"+CITY,
				HEAD+"SSN changed\r\nSSN changed\r\n"+CITY),
			("the next field's own value over two lines",HEAD+"SSN changed from '000\r\n123456' to '000654321'\r\nAddress changed from 'Sample Way\r\nrear' to 'Example\r\n\r\nRoad'\r\n"+CITY,
				HEAD+"SSN changed\r\nAddress changed from 'Sample Way\r\nrear' to 'Example\r\n\r\nRoad'\r\n"+CITY),
			("the field before it over two lines",HEAD+"Address changed from 'Sample Way\r\nrear' to 'Example'\r\nSSN changed from '000123456' to '000654321'\r\n"+CITY,
				HEAD+"Address changed from 'Sample Way\r\nrear' to 'Example'\r\nSSN changed\r\n"+CITY),
			("line feeds only",HEAD.Replace("\r\n","\n")+"SSN changed from '000123456' to '000654321'\n"+CITY,HEAD.Replace("\r\n","\n")+"SSN changed\n"+CITY),
		};

		///<summary>Entries the step leaves alone (permission, text).</summary>
		private static readonly (string What,EnumPermType PermType,string? Text)[] _arrayKept={
			("another permission",EnumPermType.PatientEdit,"SSN changed from '000777001' to '000777002'\r\n"),
			("not at the start of a line",EnumPermType.SheetEdit,HEAD+"Notes changed from '' to 'SSN changed from '000777003''\r\n"),
			("another field",EnumPermType.SheetEdit,HEAD+"SpouseSSN changed from '000777004' to ''\r\n"),
			("the words the program writes now",EnumPermType.SheetEdit,HEAD+"SSN changed\r\n"+CITY),
			("no number",EnumPermType.SheetEdit,HEAD+LNAME+CITY),
			("an empty text",EnumPermType.SheetEdit,""),
			("no text",EnumPermType.SheetEdit,null),
		};

		#region The step's file (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_TheReadmeAndThePlanNameIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122220_audit_ssn_removed.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			Assert.AreEqual(2,step.ListStatements.Count,"The hashes first, then the texts.");
			StringAssert.StartsWith(step.ListStatements[0],"DELETE `securityloghash`");
			StringAssert.StartsWith(step.ListStatements[1],"UPDATE `securitylog` SET `LogText`=");
			Assert.AreEqual(42,(int)EnumPermType.SheetEdit);
			Assert.IsTrue(step.ListStatements.All(x => x.Contains("`PermType`=42")));
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),
				"| 2026122220 | `db/migrations/"+step.FileName+"`");
			//migration-preview and adopt's row check work with the same pattern, character for character.
			string plan=File.ReadAllText(TestDb.FindRepoFile(@"tools\AdoptionValidation\AuditSsnPlan.cs"));
			string pattern=plan.Substring(plan.IndexOf("SQL_PATTERN=@\"",StringComparison.Ordinal)+"SQL_PATTERN=@\"".Length);
			pattern=pattern.Substring(0,pattern.IndexOf("\";",StringComparison.Ordinal));
			Assert.AreEqual(3,step.ListStatements.Sum(x => x.Split(new[] { pattern },StringSplitOptions.None).Length-1),pattern);
			StringAssert.Contains(step.ListStatements[1],"REGEXP_REPLACE(`LogText`,"+pattern+",'SSN changed')");
		}
		#endregion The step's file (no database)

		#region The step on a scratch database
		[TestMethod]
		public void Step_RemovesBothNumbers_AndLeavesTheRestOfTheEntry() {
			Run("texts",database => {
				InsertAll();
				List<string> listBefore=GetRows("SecurityLogNum,PermType,UserNum,LogDateTime,PatNum,CompName,FKey,LogSource,DefNum,DefNumError,DateTPrevious","securitylog");
				List<string> listLog=RunStep(database);
				for(int i=0;i<_arrayCases.Length;i++) {
					Assert.AreEqual(_arrayCases[i].After,GetText(i+1),_arrayCases[i].What);
				}
				for(int i=0;i<_arrayKept.Length;i++) {
					Assert.AreEqual(_arrayKept[i].Text,GetText(101+i),_arrayKept[i].What);
				}
				CollectionAssert.AreEqual(listBefore,GetRows("SecurityLogNum,PermType,UserNum,LogDateTime,PatNum,CompName,FKey,LogSource,DefNum,DefNumError,DateTPrevious",
					"securitylog"),"The date, the user, the patient and every other column stay.");
				//The log says how many, never a text.
				CollectionAssert.AreEqual(new[] { "Deleted the old hashes of the audit trail entries below ("+_arrayCases.Length+" rows)",
					"Removed the Social Security numbers from the audit trail entries of imported forms ("+_arrayCases.Length+" rows)" },listLog);
				Assert.AreEqual(0,RunStep(database).Count,"A second run finds nothing to change.");
			});
		}

		///<summary>No digit of either number is left, whatever stood between the quotes: every digit of the changed entries is gone, as the other fields of
		///these texts hold none.</summary>
		[TestMethod]
		public void Step_LeavesNoDigitOfANumber() {
			Run("digits",database => {
				InsertAll();
				Assert.IsTrue(Enumerable.Range(1,_arrayCases.Length).All(x => GetText(x)!.Any(char.IsDigit)),"Every text held one.");
				RunStep(database);
				for(int i=0;i<_arrayCases.Length;i++) {
					Assert.IsFalse(GetText(i+1)!.Any(char.IsDigit),_arrayCases[i].What);
				}
			});
		}

		[TestMethod]
		public void Step_DeletesOnlyTheHashesOfTheEntriesItChanges() {
			Run("hashes",database => {
				InsertAll();
				List<string> listKept=GetRows("*","securityloghash","WHERE SecurityLogNum>100");
				Assert.AreEqual(_arrayKept.Length+1,listKept.Count);
				RunStep(database);
				CollectionAssert.AreEqual(listKept,GetRows("*","securityloghash"),"The others, and one of an entry that is gone, stay as they are.");
			});
		}

		///<summary>Cut off after the first statement, or part-way through either, the step is run again and ends the same: no entry is left without its
		///number removed, and no changed entry keeps its hash.</summary>
		[TestMethod]
		public void Step_CutOffBetweenItsStatements_EndsTheSame() {
			Run("cut",database => {
				InsertAll();
				DataCore.NonQ("SET STATEMENT sql_mode='', time_zone='+00:00' FOR "+GetStep().ListStatements[0].TrimEnd(';'));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM securityloghash WHERE SecurityLogNum<=100"),"The hashes go first.");
				Assert.AreEqual(_arrayCases[0].Before,GetText(1));
				DataCore.NonQ("UPDATE securitylog SET LogText='"+POut.String(_arrayCases[0].After)+"' WHERE SecurityLogNum=1");//the second statement, cut off after a row
				CollectionAssert.AreEqual(new[] { "Removed the Social Security numbers from the audit trail entries of imported forms ("+(_arrayCases.Length-1)+" rows)" },
					RunStep(database));
				for(int i=0;i<_arrayCases.Length;i++) {
					Assert.AreEqual(_arrayCases[i].After,GetText(i+1),_arrayCases[i].What);
				}
				Assert.AreEqual((_arrayKept.Length+1).ToString(),DataCore.GetScalar("SELECT COUNT(*) FROM securityloghash"));
			});
		}
		#endregion The step on a scratch database

		#region Helpers
		///<summary>The cases as entries 1 and up, the ones to keep as 101 and up, each with a hash row; and a hash row whose entry is gone.</summary>
		private static void InsertAll() {
			for(int i=0;i<_arrayCases.Length;i++) {
				Insert(i+1,EnumPermType.SheetEdit,_arrayCases[i].Before);
			}
			for(int i=0;i<_arrayKept.Length;i++) {
				Insert(101+i,_arrayKept[i].PermType,_arrayKept[i].Text);
			}
			DataCore.NonQ("INSERT INTO securityloghash (SecurityLogNum,LogHash) VALUES (999,'c3ludGhldGlj')");
		}

		private static void Insert(int securityLogNum,EnumPermType permType,string? text) {
			DataCore.NonQ("INSERT INTO securitylog (SecurityLogNum,PermType,UserNum,LogDateTime,LogText,PatNum,CompName,FKey,LogSource,DefNum,DefNumError,DateTPrevious) VALUES ("
				+securityLogNum+","+(int)permType+",3,'2026-05-04 09:30:"+(securityLogNum%60).ToString("00")+"',"+(text==null ? "NULL" : "'"+POut.String(text)+"'")
				+",7,'WS-EXAMPLE',0,0,0,0,'2026-05-03 08:00:00')");
			DataCore.NonQ("INSERT INTO securityloghash (SecurityLogNum,LogHash) VALUES ("+securityLogNum+",'c3ludGhldGljIGhhc2g=')");
		}

		private static string? GetText(int securityLogNum) {
			object value=DataCore.GetTable("SELECT LogText FROM securitylog WHERE SecurityLogNum="+securityLogNum).Rows[0][0];
			return value is DBNull ? null : value.ToString();
		}

		private static List<string> GetRows(string columns,string table,string where="") {
			return DataCore.GetTable("SELECT "+columns+" FROM "+table+" "+where+" ORDER BY 1").Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)).ToList();
		}

		private static SqlForkMigrationStep GetStep() {
			return ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==LEVEL);
		}

		///<summary>Applies the step directly (not through the runner, which would record it), and returns its log lines.</summary>
		private static List<string> RunStep(string database) {
			ForkMigrationContext context=new ForkMigrationContext(database);
			GetStep().Apply(context);
			return context.ListChanges.ToList();
		}

		///<summary>Runs a test on a scratch database with the two tables as db/init/new-database.sql creates them, and drops it.</summary>
		private static void Run(string purpose,Action<string> action) {
			string? skipReason=TestDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string database=PREFIX+_runId+"_"+purpose;
			using(MySqlConnection connection=TestDb.OpenServer()) {
				TestDb.Exec(connection,"CREATE DATABASE `"+database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			}
			try {
				TestDb.Connect(database);
				string sql=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false)).Replace("\r\n","\n");
				foreach(string table in new[] { "securitylog","securityloghash" }) {
					int index=sql.IndexOf("CREATE TABLE `"+table+"` (",StringComparison.Ordinal);
					Assert.IsTrue(index>=0,table);
					DataCore.NonQ(sql.Substring(index,sql.IndexOf(";\n",index,StringComparison.Ordinal)-index));
				}
				action(database);
			}
			finally {
				using(MySqlConnection connection=TestDb.OpenServer()) {
					TestDb.Exec(connection,"DROP DATABASE IF EXISTS `"+database+"`");
				}
			}
		}
		#endregion Helpers
	}
}
