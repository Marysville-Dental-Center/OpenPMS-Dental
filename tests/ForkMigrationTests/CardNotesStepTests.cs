// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, section 9, numbers 76 and 77; owner, 2026-12-24: "Yes, remove it", "yes"): fork migration step 2026122420 takes the tokens of saved cards out of the
// stored notes of payments and masks the card numbers that people typed into them, as the program does it with a note it saves now, and touches nothing else: above all not the processors' own
// numbers, which a void reads back. The scratch database is named cardnotes_<run>_<purpose> and dropped afterwards. Synthetic rows and the card networks' published test numbers only.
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
using OpenPmsDentalBusiness.VendorDirect;

namespace ForkMigrationTests {
	[TestClass]
	public class CardNotesStepTests {
		private const long LEVEL=2026122420;
		private const string PREFIX="cardnotes_";
		private const string EDITED="2026-05-04 09:30:00";
		private const string VISA=CardNumberCases.NumberOfVisa;
		private const string VISA_MASKED="XXXXXXXXXXXX1111";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+Environment.ProcessId;

		#region The step's file (no database)
		[TestMethod]
		public void Step_IsTheSqlFile_AndTheReadmeNamesIt() {
			SqlForkMigrationStep step=GetStep();
			Assert.AreEqual("2026122420_card_data_in_notes.sql",step.FileName);
			ForkMigrationRunner.ValidateStep(step);
			ForkMigrationRunner.ValidateLevelsUnique(ForkMigrationRunner.GetSteps());
			CollectionAssert.AreEqual(new[] { "UPDATE `payment`","UPDATE `payment`","UPDATE `claimpayment`","UPDATE `xwebresponse`","UPDATE `payconnectresponseweb`","UPDATE `creditcard`","DELETE `securityloghash`","UPDATE `securitylog`",
				"INSERT INTO","INSERT INTO" },
				step.ListStatements.Select(x => string.Join(" ",x.Split(' ').Take(2))).ToArray());
			Assert.IsTrue(step.ListLogFormats.All(x => x!=null && x.Contains("{rows} rows")),"Every line of the log gives a count.");
			Assert.IsTrue(step.ListStatements.Take(8).Where(x => x.StartsWith("UPDATE",StringComparison.Ordinal)).All(x => x.Contains("CHAR_LENGTH(`Made`.`New`)=CHAR_LENGTH(`Made`.`Text`)")),"Only a whole text is stored.");
			foreach(string statement in step.ListStatements.Take(3)) {
				StringAssert.Contains(statement,"`SecDateTEdit`=","The row keeps its time of the last change.");
			}
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(@"OpenPmsDentalBusiness\Misc\ForkMigrations\README.md")),"| "+LEVEL+" | `db/migrations/"+step.FileName+"`");
		}
		#endregion The step's file (no database)

		#region Card numbers
		///<summary>Every text of the program's own cases, and notes with random numbers in every order, become exactly what the program makes of them. In an insurance payment's note they do, or they stay
		///as they were; with a word for a card before them they do.</summary>
		[TestMethod]
		public void Step_MakesOfANoteWhatTheProgramMakesOfIt() {
			Run("cases",database => {
				int countCases=CardNumberCases.GetAll().Count;
				List<string> listTexts=CardNumberCases.GetAll().Select(x => x.Typed).Concat(CardNumberCases.GetRandomMixed(3000)).Concat(CardNumberCases.GetRandomKept(3000)).ToList();
				List<string> listStored=listTexts.ConvertAll(x => CardNumberMask.MaskText(x));
				InsertNotes("payment",listTexts);
				InsertNotes("claimpayment",listTexts);
				InsertNotes("creditcard",listTexts);
				DataCore.NonQ("INSERT INTO claimpayment (ClaimPaymentNum,Note,ClinicNum,DepositNum,IsPartial,PayType,SecUserNumEntry,SecDateTEdit,PayGroup) SELECT ClaimPaymentNum+100000,CONCAT('Visa ',Note),0,0,0,0,0,"
					+"SecDateTEdit,0 FROM claimpayment WHERE Note NOT LIKE '%\n%'");
				RunStep(database);
				AssertNotes("payment","PayNote",listTexts,listStored);
				AssertNotes("payment","Receipt",listTexts,listStored);
				AssertNotes("creditcard","Note",listTexts,listStored);
				Dictionary<int,string> dictionaryClaimNotes=GetNotes("claimpayment","Note");
				int countLeft=0;
				for(int i=0;i<listTexts.Count;i++) {
					string note=dictionaryClaimNotes[i+1];
					if(i<countCases) {
						Assert.IsTrue(note==listStored[i] || note==listTexts[i],listTexts[i]+" => "+note);
					}
					else {//Of several numbers in a note, those may stay that nothing says are a card's: nothing is masked that the program doesn't mask, and nothing in another way.
						Assert.AreEqual(listTexts[i].Length,note.Length);
						Assert.IsTrue(Enumerable.Range(0,note.Length).All(x => note[x]==listTexts[i][x] || note[x]==listStored[i][x]),listTexts[i]+" => "+note);
					}
					countLeft+=note==listStored[i] ? 0 : 1;
					if(dictionaryClaimNotes.TryGetValue(i+100001,out string? noteOfACard)) {
						Assert.AreEqual(CardNumberMask.MaskText("Visa "+listTexts[i]),noteOfACard);
					}
				}
				Assert.IsTrue(countLeft>0,"Some have a number alone.");
				Assert.AreEqual(0,CountEdited("payment")+CountEdited("claimpayment"),"The time of the last change stays.");
				Assert.AreEqual(0,RunStep(database).Count,"A second run finds nothing to change.");
			});
		}

		[TestMethod]
		public void Step_InAnInsurancePayment_MasksANumberInOneGroup_OnlyWhereSomethingSaysCard() {
			(string Before,string After)[] arrayNotes={
				("Claim "+VISA,"Claim "+VISA),
				("EFT 5555555555554444, trace 378282246310005","EFT 5555555555554444, trace 378282246310005"),
				("Card on file\nClaim "+VISA,"Card on file\nClaim "+VISA),
				("Paid with card "+VISA,"Paid with card "+VISA_MASKED),
				(VISA+" virtual Visa",VISA_MASKED+" virtual Visa"),
				("ACCOUNT="+VISA,"ACCOUNT="+VISA_MASKED),
				("Account number of the plan "+VISA,"Account number of the plan "+VISA),
				(VISA+" 0530",VISA_MASKED+" 0530"),
				(VISA+" 05/30",VISA_MASKED+" 05/30"),
				(VISA+" 123",VISA_MASKED+" ***"),
				(VISA+"0530123",VISA_MASKED+"0530***"),
				("Claim 4111 1111 1111 1111","Claim XXXX XXXX XXXX 1111"),
				("VISA: "+VISA,"VISA: "+VISA_MASKED),
				("CC: 4111 1111 1111 1111 0530 123","CC: XXXX XXXX XXXX 1111 0530 ***"),
				("Virtual card, trace 378282246310005, card "+VISA,"Virtual card, trace 378282246310005, card "+VISA_MASKED),
			};
			Run("claims",database => {
				InsertNotes("claimpayment",arrayNotes.Select(x => x.Before).ToList());
				//The last one came with an electronic remittance advice that has the trace number.
				DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO etrans835 (EtransNum,TransRefNum) VALUES (9,'378282246310005')");
				DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO etrans835attach (EtransNum,ClaimNum) VALUES (9,8)");
				DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO claimproc (ClaimNum,ClaimPaymentNum) VALUES (8,"+arrayNotes.Length+")");
				DataCore.NonQ("UPDATE claimpayment SET CheckNum='"+VISA+"',SecDateTEdit=SecDateTEdit WHERE ClaimPaymentNum=4");
				RunStep(database);
				Dictionary<int,string> dictionaryNotes=GetNotes("claimpayment","Note");
				for(int i=0;i<arrayNotes.Length;i++) {
					Assert.AreEqual(i==3 ? arrayNotes[i].Before : arrayNotes[i].After,dictionaryNotes[i+1],"The check's own number stays (4).");
				}
			});
		}

		///<summary>A number that a processor gave stays, wherever it says so: in its line of the note, whichever company's, under a translated label, or in the rows of the patient's transactions. A void
		///still finds it. A card that staff typed beside it is masked.</summary>
		[TestMethod]
		public void Step_LeavesTheProcessorsNumbers_AndAVoidStillFindsThem() {
			List<(string Company,string Note,string Number)> listCompanies=CardNumberCases.GetCompanyNotes();
			string typed="\r\nPaid with 6011 1111 1111 1117 0530 123";
			string masked="\r\nPaid with XXXX XXXX XXXX 1117 0530 ***";
			(string Before,string After)[] arrayOthers={
				("RESULT=APPROVED\r\nTRANS TYPE=SALE\r\nAUTH CODE=000064\r\nTRANSACTION NUMBER="+VISA+"\r\nACCOUNT="+VISA,"RESULT=APPROVED\r\nTRANS TYPE=SALE\r\nAUTH CODE=000064\r\nTRANSACTION NUMBER="+VISA+"\r\nACCOUNT="+VISA_MASKED),
				("CareCredit Sale - Ref ID: "+VISA+" - Amount: $1.00","CareCredit Sale - Ref ID: "+VISA+" - Amount: $1.00"),
				("Numero: "+VISA+"\r\nTarjeta: "+VISA,"Numero: "+VISA+"\r\nTarjeta: "+VISA_MASKED),
				("ExternalId "+VISA+", 5555555555554444","ExternalId "+VISA+", XXXXXXXXXXXX4444"),
				("X-Web "+VISA+", 5555555555554444","X-Web "+VISA+", XXXXXXXXXXXX4444"),
				("PayConnect "+VISA+", 5555555555554444","PayConnect "+VISA+", XXXXXXXXXXXX4444"),
				("CareCredit "+VISA+", 5555555555554444","CareCredit "+VISA+", XXXXXXXXXXXX4444"),
				("In groups 4111 1111-1111 1111, 5555 5555 5555 4444","In groups 4111 1111-1111 1111, XXXX XXXX XXXX 4444"),
				("X-Web, by the payment "+VISA,"X-Web, by the payment "+VISA),
				("PayConnect, by the payment "+VISA,"PayConnect, by the payment "+VISA),
				("Another patient's is no reason "+VISA,"Another patient's is no reason "+VISA_MASKED),
			};
			Run("own",database => {
				InsertNotes("payment",listCompanies.Select(x => x.Note.TrimEnd()+typed).Concat(arrayOthers.Select(x => x.Before)).ToList());
				int first=listCompanies.Count+1;
				DataCore.NonQ("INSERT INTO languageforeign (ClassType,English,Culture,Translation) VALUES ('FormPayment','\\r\\nRef Number: ','es-MX','\\r\\nNumero: '),('FormPayment','Ref Number','es-MX','')");
				DataCore.NonQ("UPDATE payment SET ExternalId='"+VISA+"',SecDateTEdit=SecDateTEdit WHERE PayNum IN("+(first+3)+","+(first+7)+")");
				InsertTransaction("xwebresponse","PatNum,PaymentNum,TransactionID",first+4,0);
				InsertTransaction("payconnectresponseweb","PatNum,PayNum,RefNumber",first+5,0);
				InsertTransaction("carecreditwebresponse","PatNum,PayNum,RefNumber",first+6,0);
				InsertTransaction("xwebresponse","PatNum,PaymentNum,TransactionID",0,first+8);
				InsertTransaction("payconnectresponseweb","PatNum,PayNum,RefNumber",0,first+9);
				RunStep(database);
				Dictionary<int,string> dictionaryNotes=GetNotes("payment","PayNote");
				for(int i=0;i<listCompanies.Count;i++) {
					Assert.AreEqual(listCompanies[i].Note.TrimEnd()+masked,dictionaryNotes[i+1],listCompanies[i].Company);
					Assert.AreEqual(listCompanies[i].Number,CardNumberCases.GetNumberToVoid(dictionaryNotes[i+1]),listCompanies[i].Company);
				}
				for(int i=0;i<arrayOthers.Length;i++) {
					Assert.AreEqual(arrayOthers[i].After,dictionaryNotes[first+i]);
				}
				CollectionAssert.AreEqual(dictionaryNotes.Values.ToList(),GetNotes("payment","Receipt").Values.ToList());
			});
		}
		#endregion Card numbers

		///<summary>What only looks like a processor's line: staff type in capitals too, and a line that begins with "Note:" is what a person typed on a processor's web page.</summary>
		[TestMethod]
		public void Step_MasksACardThatWasTyped_WhereALineLooksLikeAProcessors() {
			(string Before,string After)[] arrayNotes={
				("VISA: "+VISA,"VISA: "+VISA_MASKED),
				("CC: 4111 1111 1111 1111 0530 123","CC: XXXX XXXX XXXX 1111 0530 ***"),
				("CARD NUMBER: 4111-1111-1111-1111","CARD NUMBER: XXXX-XXXX-XXXX-1111"),
				("CARD: "+VISA+", CVV: 123","CARD: "+VISA_MASKED+", CVV: ***"),
				("Status: paid with "+VISA,"Status: paid with "+VISA_MASKED),
				("Response: "+VISA,"Response: "+VISA_MASKED),
				("CARDCODERESPONSE: "+VISA,"CARDCODERESPONSE: "+VISA_MASKED),
				("XC2_ID="+VISA+"\r\nRESULTMSG: "+VISA,"XC2_ID="+VISA+"\r\nRESULTMSG: "+VISA),
				("Transaction ID: "+VISA+"\r\nNote: Ref Number: "+VISA+", order ID "+VISA,"Transaction ID: "+VISA+"\r\nNote: Ref Number: "+VISA_MASKED+", order ID "+VISA_MASKED),
			};
			Run("typed",database => {
				InsertNotes("payment",arrayNotes.Select(x => x.Before).ToList());
				RunStep(database);
				CollectionAssert.AreEqual(arrayNotes.Select(x => x.After).ToList(),GetNotes("payment","PayNote").Values.ToList());
				Assert.AreEqual(0,RunStep(database).Count);
			});
		}

		///<summary>The answers of X-Web and PayConnect keep a copy of the payment's note: the answer's own number stays in it, and the note of a deleted card's answer stays as it is.</summary>
		[TestMethod]
		public void Step_MasksTheCopiesInTheProcessorsAnswers() {
			Run("copies",database => {
				string note="Paid "+VISA+", card 5555 5555 5555 4444 0530 123";
				DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO xwebresponse (XWebResponseNum,PatNum,TransactionID,PayNote,DateTUpdate) VALUES (1,7,'"+VISA+"','"+note+"','"+EDITED+"'),(2,7,'','Deleted CreditCard: 31','"+EDITED
					+"'),(3,8,'','"+note+"','"+EDITED+"')");
				DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO payconnectresponseweb (PayConnectResponseWebNum,PatNum,RefNumber,PayNote) VALUES (1,9,'"+VISA+"','"+note+"'),(2,8,'','"+note+"')");
				CollectionAssert.AreEqual(new[] { "Masked the card numbers in the notes of the answers of X-Web and Global Payments V1 (2 rows)","Masked the card numbers in the notes of the answers of PayConnect (2 rows)" },RunStep(database));
				string own="Paid "+VISA+", card XXXX XXXX XXXX 4444 0530 ***";
				string other="Paid "+VISA_MASKED+", card XXXX XXXX XXXX 4444 0530 ***";
				CollectionAssert.AreEqual(new[] { own,"Deleted CreditCard: 31",other },GetRows("SELECT PayNote FROM xwebresponse ORDER BY XWebResponseNum"));
				CollectionAssert.AreEqual(new[] { own,other },GetRows("SELECT PayNote FROM payconnectresponseweb ORDER BY PayConnectResponseWebNum"));
				Assert.AreEqual(0,RunStep(database).Count);
			});
		}

		#region Long texts, and the limits of the database's patterns
		///<summary>creditcard.Note is no longer than this.</summary>
		private const int LENGTH_NOTE_OF_CARD=255;

		private static string GetLeft(string what,int num) {
			return what+num+": its text could not be read when card numbers were taken out of the older notes. Look at it, and take out any card number.";
		}

		///<summary>A long text is read to its end. One that would take minutes, or that has the step's own marks in it, stays as it is, and the audit trail names it once.</summary>
		[TestMethod]
		public void Step_ReadsLongTextsToTheirEnd_AndNamesWhatItCouldNotRead() {
			List<(string Name,string Text,bool CanStepRead)> listLong=CardNumberCases.GetLong();
			string token="XCACCOUNTID="+new string('a',50000)+"\r\n";
			listLong.Add(("a token of 50 KB",token+"4111 1111 1111 1111",true));
			Run("long",database => {
				InsertNotes("payment",listLong.Select(x => x.Text).ToList());
				InsertNotes("claimpayment",listLong.Select(x => x.Text).ToList());
				InsertNotes("creditcard",listLong.Select(x => x.Text.Length>LENGTH_NOTE_OF_CARD ? "" : x.Text).ToList());
				List<string> listLog=RunStep(database);
				Assert.IsTrue(listLog.Any(x => x=="Texts of notes that could not be read and may still hold a card number: look at the Audit Trail (3 rows)"),string.Join("\n",listLog));
				Assert.IsTrue(listLog.Any(x => x=="Texts of notes of insurance payments that could not be read and may still hold a card number: look at the Audit Trail (2 rows)"),string.Join("\n",listLog));
				List<string> listLeft=new List<string>();
				foreach((string table,string column) in new[] { ("payment","PayNote"),("payment","Receipt"),("claimpayment","Note"),("creditcard","Note") }) {
					Dictionary<int,string> dictionaryNotes=GetNotes(table,column);
					for(int i=0;i<listLong.Count;i++) {
						if(table=="creditcard" && listLong[i].Text.Length>LENGTH_NOTE_OF_CARD) {
							continue;
						}
						string expected=!listLong[i].CanStepRead ? listLong[i].Text : listLong[i].Text.Replace("4111 1111 1111 1111","XXXX XXXX XXXX 1111").Replace(token,"XCACCOUNTID=(not kept)\r\n");
						Assert.IsTrue(expected==dictionaryNotes[i+1],table+"."+column+": "+listLong[i].Name);
						if(!listLong[i].CanStepRead && column!="Receipt") {
							listLeft.Add(GetLeft(table=="payment" ? "payment #" : table=="claimpayment" ? "insurance payment #" : "patient #"+(i+1)+", saved card ",i+1));
						}
					}
				}
				CollectionAssert.AreEquivalent(listLeft,GetRows("SELECT LogText FROM securitylog"));
				Assert.AreEqual(0,CountEdited("payment")+CountEdited("claimpayment"));
				Assert.AreEqual(0,RunStep(database).Count,"Named once.");
			});
		}

		///<summary>The OpenPMS API's runner sends each statement by itself, behind this prefix and maybe on another connection. None needs anything that an earlier one left on its connection.</summary>
		[TestMethod]
		public void Step_RunsStatementByStatement_EachOnAConnectionOfItsOwn() {
			List<string> listTexts=CardNumberCases.GetAll().Select(x => x.Typed).Append("XCACCOUNTID=XAWtok1\r\nCard "+VISA).Append("a\u0002 "+VISA).ToList();
			List<string> run(string purpose,Action<string> actionRun) {
				List<string> listRows=new List<string>();
				Run(purpose,database => {
					InsertNotes("payment",listTexts);
					InsertNotes("claimpayment",listTexts);
					InsertNotes("creditcard",listTexts);
					InsertLog(1,EnumPermType.CreditCardEdit,"Note changed from: Card "+VISA+" to none.");
					actionRun(database);
					listRows=GetRows("SELECT PayNum,PayNote,Receipt,SecDateTEdit FROM payment ORDER BY 1").Concat(GetRows("SELECT ClaimPaymentNum,Note,SecDateTEdit FROM claimpayment ORDER BY 1"))
						.Concat(GetRows("SELECT CreditCardNum,Note FROM creditcard ORDER BY 1")).Concat(GetRows("SELECT LogText FROM securitylog ORDER BY LogText")).Concat(GetRows("SELECT SecurityLogNum FROM securityloghash"))
						.ToList();
				});
				return listRows;
			}
			foreach(string statement in GetStep().ListStatements) {
				StringAssert.Matches(statement,new System.Text.RegularExpressions.Regex("^(?:UPDATE|DELETE|INSERT INTO) `"));
				Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(statement.Replace("@@GLOBAL.time_zone",""),"(?i)@|TEMPORARY|LAST_INSERT_ID|ROW_COUNT\\("),"Nothing of the session.");
			}
			List<string> listExpected=run("one",database => RunStep(database));
			List<string> listRowsEach=run("each",database => {
				foreach(string statement in GetStep().ListStatements) {
					using MySqlConnection connection=TestDb.OpenServer();
					TestDb.Exec(connection,"USE `"+database+"`");
					TestDb.Exec(connection,"SET sql_mode='STRICT_ALL_TABLES,NO_ZERO_DATE',time_zone='+05:00'");
					TestDb.Exec(connection,SqlForkMigrationStep.STATEMENT_PREFIX+statement);
				}
			});
			CollectionAssert.AreEqual(listExpected,listRowsEach);
			Assert.IsTrue(listExpected.Any(x => x==GetLeft("payment #",listTexts.Count)));
		}

		///<summary>At a limit MariaDB's REGEXP says "no match" and REGEXP_REPLACE leaves the rest of the text as it is, each with a warning only. With a limit that low in the step's pattern, no text comes out
		///empty or cut, and every one that still has a card is named.</summary>
		[TestMethod]
		public void Step_AtALimitOfThePatterns_StoresOnlyWholeTexts_AndNamesTheRest() {
			List<string> listTexts=CardNumberCases.GetAll().Select(x => x.Typed).Concat(CardNumberCases.GetRandomMixed(300)).ToList();
			int countLimited=0;
			foreach(int limit in new[] { 25,400 }) {
				Run("limit"+limit,database => {
					InsertNotes("payment",listTexts);
					InsertNotes("claimpayment",listTexts);
					foreach(string statement in GetStep().ListStatements) {
						string limited=statement.Replace("CONCAT(\n'(?-i)'","CONCAT(\n'(*LIMIT_MATCH="+limit+")(?-i)'");
						countLimited+=limited==statement ? 0 : 1;
						DataCore.NonQ(SqlForkMigrationStep.STATEMENT_PREFIX+limited);
					}
					HashSet<string> hashSetLeft=GetRows("SELECT LogText FROM securitylog").ToHashSet();
					Dictionary<int,string> dictionaryNotes=GetNotes("payment","PayNote");
					Dictionary<int,string> dictionaryClaimNotes=GetNotes("claimpayment","Note");
					for(int i=0;i<listTexts.Count;i++) {
						string stored=CardNumberMask.MaskText(listTexts[i]);
						foreach(string note in new[] { dictionaryNotes[i+1],dictionaryClaimNotes[i+1] }) {
							Assert.AreEqual(listTexts[i].Length,note.Length,listTexts[i]);
							Assert.IsTrue(Enumerable.Range(0,note.Length).All(x => note[x]==listTexts[i][x] || note[x]==stored[x]),listTexts[i]+" => "+note);
						}
						Assert.IsTrue(dictionaryNotes[i+1]==stored || hashSetLeft.Contains(GetLeft("payment #",i+1)),"Not named: "+listTexts[i]+" => "+dictionaryNotes[i+1]);
					}
					Assert.IsTrue(hashSetLeft.Count>50,hashSetLeft.Count+" named.");
				});
			}
			Assert.AreEqual(20,countLimited,"The limit is in every statement.");
		}
		#endregion Long texts, and the limits of the database's patterns

		#region Tokens, the audit trail, cut off
		[TestMethod]
		public void Step_RemovesTheTokens_AndKeepsTheRestOfTheNote() {
			(string Before,string After)[] arrayNotes={
				("RESULT=SUCCESS\r\nXCACCOUNTID=XAWtok1\r\nXCTRANSACTIONID=15042616\r\nACCOUNT=XXXXXXXXXXXX1111","RESULT=SUCCESS\r\nXCACCOUNTID=(not kept)\r\nXCTRANSACTIONID=15042616\r\nACCOUNT=XXXXXXXXXXXX1111"),
				("Front desk\nPaySimple Transaction Number: 1200\nPaySimple Account ID: 73tok01\nEntry: Manual","Front desk\nPaySimple Transaction Number: 1200\nPaySimple Account ID: (not kept)\nEntry: Manual"),
				("XCACCOUNTID=XAWtok1\r\nCard "+VISA+" 123","XCACCOUNTID=(not kept)\r\nCard "+VISA_MASKED+" ***"),
				("XCACCOUNTID=(not kept)\r\nXCACCOUNTIDUPDATED=T","XCACCOUNTID=(not kept)\r\nXCACCOUNTIDUPDATED=T"),
				("XCACCOUNTID=","XCACCOUNTID="),
				("Asked for XCACCOUNTID=x","Asked for XCACCOUNTID=x"),
				("",""),
			};
			Run("tokens",database => {
				InsertNotes("payment",arrayNotes.Select(x => x.Before).ToList());
				InsertNotes("claimpayment",arrayNotes.Select(x => x.Before).ToList());
				List<string> listBefore=GetRows("SELECT PayNum,PatNum,PayAmt,ExternalId,SecDateTEdit FROM payment");
				CollectionAssert.AreEqual(new[] { "Removed the card tokens and masked the card numbers in the notes of payments (3 rows)",
					"Removed the card tokens and masked the card numbers in the receipts of payments (3 rows)",
					"Removed the card tokens and masked the card numbers in the notes of insurance payments (3 rows)" },RunStep(database),"The log gives counts only.");
				foreach(Dictionary<int,string> dictionaryNotes in new[] { GetNotes("payment","PayNote"),GetNotes("payment","Receipt"),GetNotes("claimpayment","Note") }) {
					CollectionAssert.AreEqual(arrayNotes.Select(x => x.After).ToList(),dictionaryNotes.Values.ToList());
				}
				CollectionAssert.AreEqual(listBefore,GetRows("SELECT PayNum,PatNum,PayAmt,ExternalId,SecDateTEdit FROM payment"));
				Assert.AreEqual(0,RunStep(database).Count);
			});
		}

		///<summary>The entries of saved cards quote a changed note; their old hashes go. Every other entry stays. Cut off after any statement and run again, the step ends the same.</summary>
		[TestMethod]
		public void Step_MasksTheAuditTrailOfSavedCards_AndCutOffEndsTheSame() {
			string before="Zip changed from: 00000 to 00001.\r\nNote changed from: Card "+VISA+" 0530 123 to none.\r\n";
			string after="Zip changed from: 00000 to 00001.\r\nNote changed from: Card "+VISA_MASKED+" 0530 *** to none.\r\n";
			for(int countRun=0;countRun<=GetStep().ListStatements.Count;countRun++) {
				Run("cut"+countRun,database => {
					InsertNotes("payment",new List<string> { "Card "+VISA });
					InsertNotes("claimpayment",new List<string> { "Card "+VISA });
					InsertNotes("creditcard",new List<string> { "Card "+VISA });
					InsertLog(1,EnumPermType.CreditCardEdit,before);
					InsertLog(2,EnumPermType.CreditCardEdit,"Zip changed from: 00000 to 00001.\r\n");
					InsertLog(3,EnumPermType.PatientEdit,before);
					List<string> listBefore=GetRows("SELECT SecurityLogNum,PermType,UserNum,LogDateTime,PatNum,CompName FROM securitylog");
					foreach(string statement in GetStep().ListStatements.Take(countRun)) {
						DataCore.NonQ(SqlForkMigrationStep.STATEMENT_PREFIX+statement);
					}
					RunStep(database);
					foreach((string table,string column) in new[] { ("payment","PayNote"),("payment","Receipt"),("claimpayment","Note"),("creditcard","Note") }) {
						Assert.AreEqual("Card "+VISA_MASKED,GetNotes(table,column)[1],table+"."+column);
					}
					CollectionAssert.AreEqual(new[] { after,"Zip changed from: 00000 to 00001.\r\n",before },GetRows("SELECT LogText FROM securitylog ORDER BY SecurityLogNum"));
					CollectionAssert.AreEqual(new[] { "2","3" },GetRows("SELECT SecurityLogNum FROM securityloghash ORDER BY 1"));
					CollectionAssert.AreEqual(listBefore,GetRows("SELECT SecurityLogNum,PermType,UserNum,LogDateTime,PatNum,CompName FROM securitylog"));
				});
			}
		}
		#endregion Tokens, the audit trail, cut off

		#region Helpers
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

		private static void InsertTransaction(string table,string columns,int patNum,int payNum) {
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO "+table+" ("+columns+") VALUES ("+patNum+","+payNum+",'"+VISA+"')");
		}

		private static void InsertLog(int securityLogNum,EnumPermType permType,string text) {
			DataCore.NonQ("SET STATEMENT sql_mode='' FOR INSERT INTO securitylog (SecurityLogNum,PermType,UserNum,LogDateTime,LogText,PatNum,CompName) VALUES ("+securityLogNum+","+(int)permType+",3,'"+EDITED+"','"
				+POut.String(text)+"',7,'WS-EXAMPLE')");
			DataCore.NonQ("INSERT INTO securityloghash (SecurityLogNum,LogHash) VALUES ("+securityLogNum+",'c3ludGhldGljIGhhc2g=')");
		}

		private static void AssertNotes(string table,string column,List<string> listTexts,List<string> listStored) {
			Dictionary<int,string> dictionaryNotes=GetNotes(table,column);
			for(int i=0;i<listTexts.Count;i++) {
				Assert.AreEqual(listStored[i],dictionaryNotes[i+1],table+"."+column+": "+listTexts[i]);
			}
		}

		private static Dictionary<int,string> GetNotes(string table,string column) {
			string key=table=="payment" ? "PayNum" : table=="claimpayment" ? "ClaimPaymentNum" : "CreditCardNum";
			return DataCore.GetTable("SELECT "+key+","+column+" FROM "+table+" ORDER BY 1").Rows.Cast<DataRow>().ToDictionary(x => Convert.ToInt32(x[0]),x => x[1].ToString()!);
		}

		private static int CountEdited(string table) {
			return Convert.ToInt32(DataCore.GetScalar("SELECT COUNT(*) FROM "+table+" WHERE SecDateTEdit<>'"+EDITED+"'"));
		}

		private static List<string> GetRows(string query) {
			return DataCore.GetTable(query).Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)).ToList();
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
				foreach(string table in new[] { "payment","claimpayment","creditcard","xwebresponse","payconnectresponseweb","carecreditwebresponse","paysuitepayment","etrans835","etrans835attach","claimproc","languageforeign","securitylog","securityloghash" }) {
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
