// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, section 9, numbers 76 and 77): fork migration step
// 2026122420 has no statement. The notes that are stored stay as they are; the program masks a note as it saves it (CardNumberMaskTests). The scratch
// database is named cardnotes_<run>_<purpose> and dropped afterwards. Synthetic rows and the card networks' published test numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using CardNumberTests;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class CardNotesStepTests {
		private const long LEVEL=2026122420;
		private const string PREFIX="cardnotes_";
		private const string EDITED="2026-05-04 09:30:00";
		private const string VISA=CardNumberCases.NumberOfVisa;
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+Environment.ProcessId;

		#region The step's file (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_WithoutAStatement_AndTheReadmeNamesIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122420_card_data_in_notes.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			Assert.AreEqual(0,step.ListStatements.Count,"Its level stays, and it changes nothing.");
			Assert.IsNull(step.CheckQuery);
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| 2026122420 | `db/migrations/"+step.FileName+"`");
		}
		#endregion The step's file (no database)

		#region The step on a scratch database
		///<summary>Every row stays as it is, the first time and when the step is run again, and the log has no line.</summary>
		[TestMethod]
		public void Step_LeavesEveryRowAsItWasWritten() {
			Run("rows",database => {
				InsertAll();
				string[] arrayTables={ "payment","claimpayment","creditcard","xwebresponse","payconnectresponseweb","securitylog","securityloghash" };
				List<string> listBefore=arrayTables.SelectMany(GetRows).ToList();
				Assert.IsTrue(listBefore.Exists(x => x.Contains(VISA)) && listBefore.Exists(x => x.Contains("XCACCOUNTID=XAWtok1")));
				for(int i=0;i<2;i++) {
					Assert.AreEqual(0,RunStep(database).Count);
					CollectionAssert.AreEqual(listBefore,arrayTables.SelectMany(GetRows).ToList());
				}
			});
		}
		#endregion The step on a scratch database

		#region Helpers
		///<summary>Notes with card numbers and tokens, and some that only look like it, in every table that has such notes; the audit trail entry that quotes one, with its hash; and others.</summary>
		private static void InsertAll() {
			List<string> listTexts=CardNumberCases.GetAll().Select(x => x.Typed).Concat(CardNumberCases.GetCompanyNotes().Select(x => x.Note)).Append("XCACCOUNTID=XAWtok1\r\nCard "+VISA+" 0530 123")
				.Append("PaySimple Account ID: 73tok01\nEntry: Manual").Append("").ToList();
			InsertNotes("payment",listTexts);
			InsertNotes("claimpayment",listTexts);
			InsertNotes("creditcard",listTexts.FindAll(x => x.Length<=LENGTH_NOTE_OF_CARD));
			string note="Paid "+VISA+", card 5555 5555 5555 4444 0530 123";
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO xwebresponse (XWebResponseNum,PatNum,TransactionID,PayNote,DateTUpdate) VALUES (1,7,'"+VISA+"','"+note+"','"+EDITED+"'),(2,7,'','Deleted CreditCard: 31','"+EDITED+"')");
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO payconnectresponseweb (PayConnectResponseWebNum,PatNum,RefNumber,PayNote) VALUES (1,9,'"+VISA+"','"+note+"'),(2,8,'','"+note+"')");
			InsertLog(1,EnumPermType.CreditCardEdit,"Zip changed from: 00000 to 00001.\r\nNote changed from: Card "+VISA+" 0530 123 to none.\r\n");
			InsertLog(2,EnumPermType.CreditCardEdit,"Zip changed from: 00000 to 00001.\r\n");
			InsertLog(3,EnumPermType.PatientEdit,"Card "+VISA);
		}

		///<summary>creditcard.Note is no longer than this.</summary>
		private const int LENGTH_NOTE_OF_CARD=255;

		///<summary>A row for each text, from number 1; a payment has it as its note and as its receipt, and a patient of its own.</summary>
		private static void InsertNotes(string table,List<string> listTexts) {
			for(int first=0;first<listTexts.Count;first+=500) {
				List<string> listValues=listTexts.Skip(first).Take(500).Select((x,i) => {
					string num=(first+i+1).ToString();
					string text="'"+POut.String(x)+"'";
					return table switch {
						"payment" => "("+num+","+num+","+text+","+text+",50,'','"+EDITED+"')",
						"claimpayment" => "("+num+","+text+",'"+EDITED+"')",
						_ => "("+num+","+num+","+text+")",
					};
				}).ToList();
				string columns=table switch {
					"payment" => "PayNum,PatNum,PayNote,Receipt,PayAmt,ExternalId,SecDateTEdit",
					"claimpayment" => "ClaimPaymentNum,Note,SecDateTEdit",
					_ => "CreditCardNum,PatNum,Note",
				};
				DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO "+table+" ("+columns+") VALUES "+string.Join(",",listValues));
			}
		}

		private static void InsertLog(int securityLogNum,EnumPermType permType,string text) {
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO securitylog (SecurityLogNum,PermType,UserNum,LogDateTime,LogText,PatNum,CompName) VALUES ("+securityLogNum+","+(int)permType+",3,'"+EDITED+"','"
				+POut.String(text)+"',7,'WS-EXAMPLE')");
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

		///<summary>Runs a test on a scratch database with the step's tables as db/init/new-database.sql creates them, and drops it.</summary>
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
				foreach(string table in new[] { "payment","claimpayment","creditcard","xwebresponse","payconnectresponseweb","securitylog","securityloghash" }) {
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
