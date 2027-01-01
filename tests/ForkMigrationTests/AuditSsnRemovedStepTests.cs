// AUDIT-SSN (docs/port-notes/AUDIT-SSN.md): fork migration step 2026122220 has no statement. Every
// entry of the audit trail stays as it is, and so does its old hash. The scratch database is named auditssn_<run>_<purpose>
// and dropped afterwards. Synthetic rows only; the numbers start with 000, which no real one does.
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

		///<summary>Entries with several lines, line breaks and quotes.</summary>
		private static readonly (string What,string Text)[] _arrayCases={
			("between other fields",HEAD+LNAME+"SSN changed from '000123456' to '000654321'\r\n"+CITY),
			("the first field",HEAD+"SSN changed from '000123456' to '000654321'\r\n"+CITY),
			("the last field",HEAD+LNAME+"SSN changed from '000123456' to '000654321'\r\n"),
			("the last line, without a line end",HEAD+"SSN changed from '000123456' to '000654321'"),
			("the whole text","SSN changed from '000123456' to '000654321'"),
			("dashes, a quote and slashes",HEAD+"SSN changed from '000-12-3456' to '000/65'43\\21'\r\n"+CITY),
			("a value that looks like the line's own words",HEAD+"SSN changed from '000' to '12' to '3456'\r\n"+CITY),
			("letters",HEAD+"SSN changed from 'none' to '000 12 3456 (mother's)'\r\n"+CITY),
			("an empty old value",HEAD+"SSN changed from '' to '000654321'\r\n"+CITY),
			("an empty new value",HEAD+"SSN changed from '000123456' to ''\r\n"+CITY),
			("two in one text",HEAD+"SSN changed from '000123456' to '000654321'\r\nSSN changed from '000654321' to '000111222'\r\n"+CITY),
			("the old value over two lines",HEAD+LNAME+"SSN changed from '000\r\n123456' to '000654321'\r\n"+CITY),
			("the new value over two lines",HEAD+"SSN changed from '000123456' to '000\r\n654321'\r\n"+CITY),
			("both values over three lines",HEAD+"SSN changed from '000\r\n12\r\n3456' to '000\r\n65\r\n4321'\r\n"+CITY),
			("a blank line inside",HEAD+"SSN changed from '000123456' to '000\r\n\r\n654321'\r\n"+CITY),
			("a break by a line feed alone",HEAD+"SSN changed from '000\n123456' to '000\n654321'\r\n"+CITY),
			("the last field, with a break",HEAD+LNAME+"SSN changed from '' to '000\r\n654321'\r\n"),
			("the last field, with a break and no line end",HEAD+"SSN changed from '' to '000\r\n654321'"),
			("two in one text, both with a break",HEAD+"SSN changed from '000\r\n123456' to ''\r\nSSN changed from '' to '000\r\n654321'\r\n"+CITY),
			("the next field's own value over two lines",HEAD+"SSN changed from '000\r\n123456' to '000654321'\r\nAddress changed from 'Sample Way\r\nrear' to 'Example\r\n\r\nRoad'\r\n"+CITY),
			("the field before it over two lines",HEAD+"Address changed from 'Sample Way\r\nrear' to 'Example'\r\nSSN changed from '000123456' to '000654321'\r\n"+CITY),
			("line feeds only",HEAD.Replace("\r\n","\n")+"SSN changed from '000123456' to '000654321'\n"+CITY),
		};

		///<summary>Other entries (permission, text).</summary>
		private static readonly (string What,EnumPermType PermType,string? Text)[] _arrayOthers={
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
		public void Step_IsTheSqlFile_WithoutAStatement_AndTheReadmeNamesIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122220_audit_ssn_removed.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			Assert.AreEqual(0,step.ListStatements.Count,"Its level stays, and it changes nothing.");
			Assert.IsNull(step.CheckQuery);
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| 2026122220 | `db/migrations/"+step.FileName+"`");
		}
		#endregion The step's file (no database)

		#region The step on a scratch database
		///<summary>Every row stays as it is, the first time and when the step is run again, and the log has no line.</summary>
		[TestMethod]
		public void Step_LeavesEveryRowAsItWasWritten() {
			Run("rows",database => {
				InsertAll();
				string[] arrayTables={ "securitylog","securityloghash" };
				List<string> listBefore=arrayTables.SelectMany(GetRows).ToList();
				Assert.AreEqual(2*(_arrayCases.Length+_arrayOthers.Length)+1,listBefore.Count,"Each entry with its hash, and a hash whose entry is gone.");
				for(int i=0;i<2;i++) {
					Assert.AreEqual(0,RunStep(database).Count);
					CollectionAssert.AreEqual(listBefore,arrayTables.SelectMany(GetRows).ToList());
				}
			});
		}
		#endregion The step on a scratch database

		#region Helpers
		///<summary>The cases as entries 1 and up, the others as 101 and up, each with a hash row; and a hash row whose entry is gone.</summary>
		private static void InsertAll() {
			for(int i=0;i<_arrayCases.Length;i++) {
				Insert(i+1,EnumPermType.SheetEdit,_arrayCases[i].Text);
			}
			for(int i=0;i<_arrayOthers.Length;i++) {
				Insert(101+i,_arrayOthers[i].PermType,_arrayOthers[i].Text);
			}
			DataCore.NonQ("INSERT INTO securityloghash (SecurityLogNum,LogHash) VALUES (999,'c3ludGhldGlj')");
		}

		private static void Insert(int securityLogNum,EnumPermType permType,string? text) {
			DataCore.NonQ("INSERT INTO securitylog (SecurityLogNum,PermType,UserNum,LogDateTime,LogText,PatNum,CompName,FKey,LogSource,DefNum,DefNumError,DateTPrevious) VALUES ("
				+securityLogNum+","+(int)permType+",3,'2026-05-04 09:30:"+(securityLogNum%60).ToString("00")+"',"+(text==null ? "NULL" : "'"+POut.String(text)+"'")
				+",7,'WS-EXAMPLE',0,0,0,0,'2026-05-03 08:00:00')");
			DataCore.NonQ("INSERT INTO securityloghash (SecurityLogNum,LogHash) VALUES ("+securityLogNum+",'c3ludGhldGljIGhhc2g=')");
		}

		///<summary>Every row of the table with every column; the text of a NULL is another than that of an empty one.</summary>
		private static List<string> GetRows(string table) {
			return DataCore.GetTable("SELECT * FROM "+table+" ORDER BY 1").Rows.Cast<DataRow>().Select(x => table+"|"+string.Join("|",x.ItemArray.Select(y => y is DBNull ? "NULL" : "'"+y+"'"))).ToList();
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
