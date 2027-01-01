// ANS-LEDGER (docs/port-notes/ANS-LEDGER.md): fork migration step 2026122310 has no statement. The
// entries of the audit trail stay as they are, and so do their old hashes and the X-Web answers. The scratch
// database is named cardtoken_<run>_<purpose> and dropped afterwards. Synthetic rows only.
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
using Newtonsoft.Json;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace ForkMigrationTests {
	[TestClass]
	public class CardTokensRemovedStepTests {
		private const long LEVEL=2026122310;
		private const string PREFIX="cardtoken_";
		private const string ZIP="Zip changed from: 00000 to 00001.\r\n";
		private const string MASK="CCNumberMasked changed from: XXXXXXXXXXXX1111 to XXXXXXXXXXXX2222.\r\n";
		private const string EXP="PayConnectTokenExp changed from: 1/1/2027 12:00:00 AM to 1/1/2028 12:00:00 AM\r\n";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+Environment.ProcessId;

		///<summary>Entries with several lines, as StringBuilder.AppendLine makes them.</summary>
		private static readonly (string What,string Text)[] _arrayCases={
			("X-Charge, between other fields",ZIP+"XChargeToken changed from: XAWtok1 to XAWtok2.\r\n"+MASK),
			("a first token",ZIP+"XChargeToken changed from:  to XAWtok2.\r\n"),
			("a token taken away","PayConnectToken changed from: 98tok76 to .\r\n"+EXP),
			("PaySimple, the last field",ZIP+"PaySimpleToken changed from: 73tok01 to 73tok02.\r\n"),
			("all three","XChargeToken changed from: XAWtok1 to .\r\n"+MASK+"PayConnectToken changed from:  to 98tok76.\r\n"+EXP+"PaySimpleToken changed from: 73tok01 to .\r\n"),
			("the whole text, without a line end","XChargeToken changed from: XAWtok1 to XAWtok2."),
			("a token with the line's own words and quotes","XChargeToken changed from: a to tok.b to 'tok\\c'.\r\n"+ZIP),
			("a token over two lines","PaySimpleToken changed from: 73\r\ntok01 to 73tok02.\r\n"+ZIP),
			("after a note over two lines","Note changed from: one\r\ntwo to three.\r\nPayConnectToken changed from: 98tok76 to 98tok77.\r\n"),
			("line feeds only","XChargeToken changed from: XAWtok1 to XAWtok2.\n"+ZIP),
		};

		///<summary>Other entries (permission, text).</summary>
		private static readonly (string What,EnumPermType PermType,string? Text)[] _arrayOthers={
			("another permission",EnumPermType.PatientEdit,"XChargeToken changed from: XAWtok1 to XAWtok2.\r\n"),
			("only the expiration of a token",EnumPermType.CreditCardEdit,EXP),
			("not at the start of a line",EnumPermType.CreditCardEdit,"Note changed from:  to says XChargeToken changed from: x to y.\r\n"),
			("the words the program writes now",EnumPermType.CreditCardEdit,ZIP+"XChargeToken changed.\r\n"),
			("a patient's name stays",EnumPermType.PaymentCreate,"Payment created for Sampleton, Pat with payment type 'Check', amount '$12.00'"),
			("an empty text",EnumPermType.CreditCardEdit,""),
			("no text",EnumPermType.CreditCardEdit,null),
		};

		///<summary>The card as Open Dental put it into the note: the serialized row, with a note that tries to look like the card's own number.</summary>
		private static string GetNote(long creditCardNum) {
			return "Deleted CreditCard: "+JsonConvert.SerializeObject(new CreditCard { CreditCardNum=creditCardNum,PatNum=4,Address="1 Sample Way",Zip="00000",XChargeToken="XAWtok3",
				CCNumberMasked="XXXXXXXXXXXX1111",Note="see \"CreditCardNum\":99}\r\nand more",PayConnectToken="98tok76",PaySimpleToken="73tok01",Procedures="",ChargeFrequency="" });
		}

		#region The step's file (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_WithoutAStatement_AndTheReadmeNamesIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122310_card_tokens_removed.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			Assert.AreEqual(0,step.ListStatements.Count,"Its level stays, and it changes nothing.");
			Assert.IsNull(step.CheckQuery);
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| 2026122310 | `db/migrations/"+step.FileName+"`");
		}
		#endregion The step's file (no database)

		#region The step on a scratch database
		///<summary>Every row stays as it is, the first time and when the step is run again, and the log has no line.</summary>
		[TestMethod]
		public void Step_LeavesEveryRowAsItWasWritten() {
			Run("rows",database => {
				InsertAll();
				string[] arrayTables={ "securitylog","securityloghash","xwebresponse","creditcard" };
				List<string> listBefore=arrayTables.SelectMany(GetRows).ToList();
				for(int i=0;i<2;i++) {
					Assert.AreEqual(0,RunStep(database).Count);
					CollectionAssert.AreEqual(listBefore,arrayTables.SelectMany(GetRows).ToList());
				}
			});
		}
		#endregion The step on a scratch database

		#region Helpers
		///<summary>The cases as entries 1 and up, the others as 101 and up, each with a hash row; a hash row whose entry is gone; and the X-Web answers.</summary>
		private static void InsertAll() {
			for(int i=0;i<_arrayCases.Length;i++) {
				Insert(i+1,EnumPermType.CreditCardEdit,_arrayCases[i].Text);
			}
			for(int i=0;i<_arrayOthers.Length;i++) {
				Insert(101+i,_arrayOthers[i].PermType,_arrayOthers[i].Text);
			}
			DataCore.NonQ("INSERT INTO securityloghash (SecurityLogNum,LogHash) VALUES (999,'c3ludGhldGlj')");
			string[] arrayNotes={ GetNote(31),GetNote(1234567890),"Deleted CreditCard: {\"PatNum\":4,\"XChargeToken\":\"XAWtok4\"",
				"Deleted CreditCard: 32","Deleting CreditCard: 33","Synthetic payment {\"CreditCardNum\":5}","","Deleted CreditCard: 34",GetNote(35),GetNote(37),"Deleted CreditCard: 38" };
			//35: the card's row is still there, with another token. 36: another saved card with the token of the deleted 37. 39: a token that only starts like 8's.
			foreach(string card in new[] { "35,'XAWtok9new'","36,'XAWtok10'","39,'XAWtok88'" }) {
				DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO creditcard (CreditCardNum,XChargeToken,PatNum,Address,Zip,CCNumberMasked,Note,PayConnectToken,Procedures,PaySimpleToken,ChargeFrequency) VALUES ("+card
					+",7,'','00000','XXXXXXXXXXXX1111','','','','','')");
			}
			for(int i=0;i<arrayNotes.Length;i++) {
				DataCore.NonQ("INSERT INTO xwebresponse (XWebResponseNum,PatNum,ProvNum,ClinicNum,PaymentNum,DateTUpdate,TransactionStatus,ResponseCode,XWebResponseCode,ResponseDescription,OTK,HpfUrl,"
					+"TransactionID,TransactionType,Alias,CardType,CardBrand,CardBrandShort,MaskedAcctNum,Amount,ApprovalCode,CardCodeResponse,ReceiptID,ExpDate,EntryMethod,ProcessorResponse,"
					+"BatchNum,BatchAmount,DebugError,PayNote,CCSource,OrderId,EmailResponse) VALUES ("+(i+1)+",7,0,0,0,'2026-05-04 09:30:00',"+(i==5 || i==6 || i==10 ? 6 : i==4 ? 1 : 9)
					+",0,'','','','','T"+i+"','','XAWtok"+(i+1)+"','','','','',12.5,'','',0,"
					+"'','','',0,0,'','"+POut.String(arrayNotes[i])+"',0,'','')");
			}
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

		///<summary>Runs a test on a scratch database with the four tables as db/init/new-database.sql creates them, and drops it.</summary>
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
				foreach(string table in new[] { "securitylog","securityloghash","xwebresponse","creditcard" }) {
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
