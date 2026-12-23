// ANS-LEDGER (docs/port-notes/ANS-LEDGER.md; owner, 2026-12-23: "Remove the tokens only"): fork migration step 2026122310 takes the tokens of saved cards out of the audit trail entries that
// Edit Credit Card wrote ("XChargeToken changed from: <old> to <new>." becomes "XChargeToken changed."), deletes those entries' old hashes, leaves only the card's number in the notes of the
// X-Web answers that deleted a card, takes the token out of those answers (Alias; "Yes, remove") where the card is gone, and touches nothing else. The scratch database is named cardtoken_<run>_<purpose> and dropped afterwards. Synthetic rows and tokens only.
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

		///<summary>What CreditCards.InsertAuditTrailEntry wrote, the same words from Open Dental 24.3.1 to this program's 0.5.3 (StringBuilder.AppendLine), and what is left of it. The tokens
		///have "tok" in them, which nothing else in these texts has.</summary>
		private static readonly (string What,string Before,string After)[] _arrayCases={
			("X-Charge, between other fields",ZIP+"XChargeToken changed from: XAWtok1 to XAWtok2.\r\n"+MASK,ZIP+"XChargeToken changed.\r\n"+MASK),
			("a first token",ZIP+"XChargeToken changed from:  to XAWtok2.\r\n",ZIP+"XChargeToken changed.\r\n"),
			("a token taken away","PayConnectToken changed from: 98tok76 to .\r\n"+EXP,"PayConnectToken changed.\r\n"+EXP),
			("PaySimple, the last field",ZIP+"PaySimpleToken changed from: 73tok01 to 73tok02.\r\n",ZIP+"PaySimpleToken changed.\r\n"),
			("all three","XChargeToken changed from: XAWtok1 to .\r\n"+MASK+"PayConnectToken changed from:  to 98tok76.\r\n"+EXP+"PaySimpleToken changed from: 73tok01 to .\r\n",
				"XChargeToken changed.\r\n"+MASK+"PayConnectToken changed.\r\n"+EXP+"PaySimpleToken changed.\r\n"),
			("the whole text, without a line end","XChargeToken changed from: XAWtok1 to XAWtok2.","XChargeToken changed."),
			("a token with the line's own words and quotes","XChargeToken changed from: a to tok.b to 'tok\\c'.\r\n"+ZIP,"XChargeToken changed.\r\n"+ZIP),
			("a token over two lines","PaySimpleToken changed from: 73\r\ntok01 to 73tok02.\r\n"+ZIP,"PaySimpleToken changed.\r\n"+ZIP),
			("after a note over two lines","Note changed from: one\r\ntwo to three.\r\nPayConnectToken changed from: 98tok76 to 98tok77.\r\n",
				"Note changed from: one\r\ntwo to three.\r\nPayConnectToken changed.\r\n"),
			("line feeds only","XChargeToken changed from: XAWtok1 to XAWtok2.\n"+ZIP,"XChargeToken changed.\n"+ZIP),
		};

		///<summary>Entries the step leaves alone (permission, text).</summary>
		private static readonly (string What,EnumPermType PermType,string? Text)[] _arrayKept={
			("another permission",EnumPermType.PatientEdit,"XChargeToken changed from: XAWtok1 to XAWtok2.\r\n"),
			("only the expiration of a token",EnumPermType.CreditCardEdit,EXP),
			("not at the start of a line",EnumPermType.CreditCardEdit,"Note changed from:  to says XChargeToken changed from: x to y.\r\n"),
			("the words the program writes now",EnumPermType.CreditCardEdit,ZIP+"XChargeToken changed.\r\n"),
			("a patient's name stays",EnumPermType.PaymentCreate,"Payment created for Sampleton, Pat with payment type 'Check', amount '$12.00'"),
			("an empty text",EnumPermType.CreditCardEdit,""),
			("no text",EnumPermType.CreditCardEdit,null),
		};

		///<summary>The card as Open Dental put it into the note: the serialized row, with a note that tries to look like the card's own number.</summary>
		private static string GetNoteBefore(long creditCardNum) {
			return "Deleted CreditCard: "+JsonConvert.SerializeObject(new CreditCard { CreditCardNum=creditCardNum,PatNum=4,Address="1 Sample Way",Zip="00000",XChargeToken="XAWtok3",
				CCNumberMasked="XXXXXXXXXXXX1111",Note="see \"CreditCardNum\":99}\r\nand more",PayConnectToken="98tok76",PaySimpleToken="73tok01",Procedures="",ChargeFrequency="" });
		}

		#region The step's file (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_TheReadmeAndThePlanNameIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122310_card_tokens_removed.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			Assert.AreEqual(4,step.ListStatements.Count,"The hashes first, then the texts, then the notes, then the tokens.");
			StringAssert.StartsWith(step.ListStatements[0],"DELETE `securityloghash`");
			StringAssert.StartsWith(step.ListStatements[1],"UPDATE `securitylog` SET `LogText`=");
			StringAssert.StartsWith(step.ListStatements[2],"UPDATE `xwebresponse` SET `PayNote`=");
			StringAssert.StartsWith(step.ListStatements[3],"UPDATE `xwebresponse` SET `Alias`=''");
			StringAssert.Contains(step.ListStatements[3],"`TransactionStatus`="+(int)XWebTransactionStatus.DtgAliasDeleted+" ");
			Assert.AreEqual(213,(int)EnumPermType.CreditCardEdit);
			Assert.IsTrue(step.ListStatements.Take(2).All(x => x.Contains("`PermType`=213")));
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| 2026122310 | `db/migrations/"+step.FileName+"`");
			//migration-preview and adopt's row check work with the same patterns, character for character.
			string plan=File.ReadAllText(TestDb.FindRepoFile(@"tools\AdoptionValidation\CardTokenPlan.cs"));
			string get(string name) {
				string start="const string "+name+"=@\"";
				string text=plan.Substring(plan.IndexOf(start,StringComparison.Ordinal)+start.Length);
				return text.Substring(0,text.IndexOf("\";",StringComparison.Ordinal)).Replace("\"\"","\"");
			}
			Assert.AreEqual(3,step.ListStatements.Sum(x => x.Split(new[] { get("SQL_PATTERN") },StringSplitOptions.None).Length-1));
			StringAssert.Contains(step.ListStatements[1],"REGEXP_REPLACE(`LogText`,"+get("SQL_PATTERN")+","+get("SQL_REPLACEMENT")+")");
			StringAssert.Contains(step.ListStatements[2],"REGEXP_REPLACE(`PayNote`,"+get("SQL_PATTERN_NOTE_CARD")+","+get("SQL_REPLACEMENT_NOTE")+")");
			StringAssert.Contains(step.ListStatements[2],"WHERE `PayNote` REGEXP "+get("SQL_PATTERN_NOTE"));
		}
		#endregion The step's file (no database)

		#region The step on a scratch database
		[TestMethod]
		public void Step_RemovesTheTokens_AndLeavesTheRestOfTheEntry() {
			Run("texts",database => {
				InsertAll();
				const string COLUMNS="SecurityLogNum,PermType,UserNum,LogDateTime,PatNum,CompName,FKey,LogSource,DefNum,DefNumError,DateTPrevious";
				List<string> listBefore=GetRows(COLUMNS,"securitylog");
				Assert.IsTrue(Enumerable.Range(1,_arrayCases.Length).All(x => GetText(x)!.Contains("tok")),"Every text held one.");
				List<string> listLog=RunStep(database);
				for(int i=0;i<_arrayCases.Length;i++) {
					Assert.AreEqual(_arrayCases[i].After,GetText(i+1),_arrayCases[i].What);
					Assert.IsFalse(GetText(i+1)!.Contains("tok"),_arrayCases[i].What);
				}
				for(int i=0;i<_arrayKept.Length;i++) {
					Assert.AreEqual(_arrayKept[i].Text,GetText(101+i),_arrayKept[i].What);
				}
				CollectionAssert.AreEqual(listBefore,GetRows(COLUMNS,"securitylog"),"The date, the user, the patient and every other column stay.");
				//The log says how many, never a text.
				CollectionAssert.AreEqual(new[] { "Deleted the old hashes of the audit trail entries below ("+_arrayCases.Length+" rows)",
					"Removed the card tokens from the audit trail entries of credit cards ("+_arrayCases.Length+" rows)",
					"Removed the card from the notes of the X-Web answers that deleted one (5 rows)","Removed the card's token from the X-Web answers that deleted one (5 rows)" },listLog);
				Assert.AreEqual(0,RunStep(database).Count,"A second run finds nothing to change.");
			});
		}

		[TestMethod]
		public void Step_LeavesOnlyTheCardsNumberInTheXWebNotes() {
			Run("notes",database => {
				InsertAll();
				List<string> listBefore=GetRows("XWebResponseNum,PatNum,DateTUpdate,TransactionStatus,TransactionID,Amount,DebugError","xwebresponse");
				RunStep(database);
				CollectionAssert.AreEqual(new[] { "1|Deleted CreditCard: 31","2|Deleted CreditCard: 1234567890","3|Deleted CreditCard: ","4|Deleted CreditCard: 32","5|Deleting CreditCard: 33",
					"6|Synthetic payment {\"CreditCardNum\":5}","7|","8|Deleted CreditCard: 34","9|Deleted CreditCard: 35","10|Deleted CreditCard: 37","11|Deleted CreditCard: 38" },
					GetRows("XWebResponseNum,PayNote","xwebresponse"));
				CollectionAssert.AreEqual(listBefore,GetRows("XWebResponseNum,PatNum,DateTUpdate,TransactionStatus,TransactionID,Amount,DebugError","xwebresponse"));
			});
		}

		///<summary>The token of a deleted card goes from the answer that deleted it (8: its token too, though a saved card's is almost the same). It stays where the card's row is still there (9), where
		///a saved card still has it (10), and in every other answer: a deletion that is not recorded as done (5), a payment (6, 7), and one whose note only has the words (11).</summary>
		[TestMethod]
		public void Step_TakesTheTokenOfADeletedCard_AndNoOther() {
			Run("alias",database => {
				InsertAll();
				RunStep(database);
				CollectionAssert.AreEqual(new[] { "1|","2|","3|","4|","5|XAWtok5","6|XAWtok6","7|XAWtok7","8|","9|XAWtok9","10|XAWtok10","11|XAWtok11" },GetRows("XWebResponseNum,Alias","xwebresponse"));
				CollectionAssert.AreEqual(new[] { "35|XAWtok9new","36|XAWtok10","39|XAWtok88" },GetRows("CreditCardNum,XChargeToken","creditcard"),"Saved cards keep theirs.");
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

		///<summary>Cut off after the first statement, or part-way through any, the step is run again and ends the same.</summary>
		[TestMethod]
		public void Step_CutOffBetweenItsStatements_EndsTheSame() {
			Run("cut",database => {
				InsertAll();
				DataCore.NonQ("SET STATEMENT sql_mode='', time_zone='+00:00' FOR "+GetStep().ListStatements[0].TrimEnd(';'));
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM securityloghash WHERE SecurityLogNum<=100"),"The hashes go first.");
				Assert.AreEqual(_arrayCases[0].Before,GetText(1));
				DataCore.NonQ("UPDATE securitylog SET LogText='"+POut.String(_arrayCases[0].After)+"' WHERE SecurityLogNum=1");//the second statement, cut off after a row
				CollectionAssert.AreEqual(new[] { "Removed the card tokens from the audit trail entries of credit cards ("+(_arrayCases.Length-1)+" rows)",
					"Removed the card from the notes of the X-Web answers that deleted one (5 rows)","Removed the card's token from the X-Web answers that deleted one (5 rows)" },RunStep(database));
				for(int i=0;i<_arrayCases.Length;i++) {
					Assert.AreEqual(_arrayCases[i].After,GetText(i+1),_arrayCases[i].What);
				}
				Assert.AreEqual((_arrayKept.Length+1).ToString(),DataCore.GetScalar("SELECT COUNT(*) FROM securityloghash"));
			});
		}
		#endregion The step on a scratch database

		#region Helpers
		///<summary>The cases as entries 1 and up, the ones to keep as 101 and up, each with a hash row; a hash row whose entry is gone; and the X-Web answers.</summary>
		private static void InsertAll() {
			for(int i=0;i<_arrayCases.Length;i++) {
				Insert(i+1,EnumPermType.CreditCardEdit,_arrayCases[i].Before);
			}
			for(int i=0;i<_arrayKept.Length;i++) {
				Insert(101+i,_arrayKept[i].PermType,_arrayKept[i].Text);
			}
			DataCore.NonQ("INSERT INTO securityloghash (SecurityLogNum,LogHash) VALUES (999,'c3ludGhldGlj')");
			string[] arrayNotes={ GetNoteBefore(31),GetNoteBefore(1234567890),"Deleted CreditCard: {\"PatNum\":4,\"XChargeToken\":\"XAWtok4\"",
				"Deleted CreditCard: 32","Deleting CreditCard: 33","Synthetic payment {\"CreditCardNum\":5}","","Deleted CreditCard: 34",GetNoteBefore(35),GetNoteBefore(37),"Deleted CreditCard: 38" };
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
