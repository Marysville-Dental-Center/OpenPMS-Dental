// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Globalization;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>What fork migration step 2026122310 (db/migrations/2026122310_card_tokens_removed.sql, ANS-LEDGER; owner, 2026-12-23: "Remove the tokens only")
	///changes, worked out before adoption and read-only. Open Dental wrote a saved card's token (which charges the card) into the audit trail (securitylog,
	///Credit Card Edit: "XChargeToken changed from: ... to ....") and, with the whole card, into the note of the X-Web answer that deleted it (xwebresponse).
	///The lines become "XChargeToken changed.", the note keeps the card's number, and the entries' old unkeyed hashes (securityloghash) are deleted. That
	///answer's Alias, the same token, becomes empty where the card's row is gone and no saved card has the token.
	///migration-preview prints the counts, and adopt's row check (AdoptionRowCheck) holds the adopted copy to exactly this. Counts only: no text is read out.
	///</summary>
	public static class CardTokenPlan {
		public const long STEP_LEVEL=2026122310;
		///<summary>EnumPermType.CreditCardEdit.</summary>
		public const int PERM_CREDIT_CARD_EDIT=213;
		public const string TABLE_XWEBRESPONSE="xwebresponse";
		public const string COLUMN_PAYNOTE="PayNote";
		public const string COLUMN_ALIAS="Alias";
		public const string TABLE_CREDITCARD="creditcard";
		///<summary>XWebTransactionStatus.DtgAliasDeleted: the answer to a card's deletion.</summary>
		public const int STATUS_CARD_DELETED=9;
		///<summary>The lines, as the SQL literal the step's file has, character for character (a test holds the file to it).</summary>
		public const string SQL_PATTERN=@"'(?-i)(?<![^\\r\\n])(XChargeToken|PayConnectToken|PaySimpleToken) changed from: [^\\r\\n]*(?:[\\r\\n]+(?![^\\r\\n]* changed from: )[^\\r\\n]+)*'";
		public const string SQL_REPLACEMENT=@"'\\1 changed.'";
		///<summary>The note with a whole card, the same way.</summary>
		public const string SQL_PATTERN_NOTE=@"'(?s-i)^Deleted CreditCard: [{]'";
		public const string SQL_PATTERN_NOTE_CARD=@"'(?s-i)^Deleted CreditCard: [{](?:.*?""CreditCardNum"":([0-9]+))?.*$'";
		public const string SQL_REPLACEMENT_NOTE=@"'Deleted CreditCard: \\1'";

		public class Plan {
			///<summary>The audit trail entries whose text changes.</summary>
			public long CountEntries;
			///<summary>The hash rows of those entries, which are deleted.</summary>
			public long CountHashes;
			///<summary>The X-Web answers whose note changes.</summary>
			public long CountNotes;
			///<summary>The X-Web answers whose Alias, the token of the card they deleted, becomes empty.</summary>
			public long CountAliases;

			///<summary>What migration-preview prints for the step.</summary>
			public List<string> Lines() {
				string step="Step "+STEP_LEVEL.ToString(CultureInfo.InvariantCulture)+" (card tokens in stored texts)";
				if(CountEntries==0 && CountNotes==0 && CountAliases==0) {
					return new List<string> { step+" changes nothing: no audit trail entry of a credit card and no X-Web answer that deleted a card holds one." };
				}
				return new List<string> { step+" removes them from "+CountEntries+" audit trail entr"+(CountEntries==1 ? "y" : "ies")+" of credit cards: the line says only "
					+"\"XChargeToken changed.\" (or PayConnectToken, PaySimpleToken); the date, the user, the patient and the rest of the text stay. It deletes the "+CountHashes
					+" old hash row(s) of those entries, and leaves only the card's number in the note of "+CountNotes+" X-Web answer(s) that deleted a card, and no token (Alias) in "
					+CountAliases+" of those answer(s), whose card is gone here too. Adopt's row check "
					+"(step 4) requires exactly this. The original keeps them." };
			}
		}

		///<summary>The condition for an entry the step changes, for a securitylog table named by its alias.</summary>
		public static string GetSqlIsChanged(string alias) {
			return "("+alias+".PermType="+PERM_CREDIT_CARD_EDIT.ToString(CultureInfo.InvariantCulture)+" AND IFNULL("+alias+".LogText REGEXP "+SQL_PATTERN+",0))";
		}

		///<summary>The text the step leaves in an entry of the original; sqlElse for an entry it does not change.</summary>
		public static string GetSqlTextAfter(string alias,string sqlElse) {
			return "IF("+GetSqlIsChanged(alias)+",REGEXP_REPLACE("+alias+".LogText,"+SQL_PATTERN+","+SQL_REPLACEMENT+"),"+sqlElse+")";
		}

		///<summary>The note the step leaves in an X-Web answer of the original.</summary>
		public static string GetSqlNoteAfter(string alias) {
			return "IF("+alias+".PayNote REGEXP "+SQL_PATTERN_NOTE+",REGEXP_REPLACE("+alias+".PayNote,"+SQL_PATTERN_NOTE_CARD+","+SQL_REPLACEMENT_NOTE+"),"+alias+".PayNote)";
		}

		///<summary>The Alias the step leaves in an X-Web answer of the original database: none in the answer that deleted a card, unless its row is still there or a saved card has the token.</summary>
		public static string GetSqlAliasAfter(string alias,string database) {
			return "IF("+GetSqlIsAliasRemoved(alias,database)+",'',"+alias+".Alias)";
		}

		private static string GetSqlIsAliasRemoved(string alias,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			return "("+alias+".Alias<>'' AND "+alias+".TransactionStatus="+STATUS_CARD_DELETED.ToString(CultureInfo.InvariantCulture)+" AND "+alias+".PayNote REGEXP '(?s-i)^Deleted CreditCard: ' "
				+"AND NOT EXISTS (SELECT 1 FROM `"+database+"`."+TABLE_CREDITCARD+" c WHERE c.XChargeToken="+alias+".Alias OR "+GetSqlNoteAfter(alias)+"=CONCAT('Deleted CreditCard: ',c.CreditCardNum)))";
		}

		///<summary>The plan for a database on this server.</summary>
		public static Plan Make(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			Plan plan=new Plan();
			if(Migration26_1Plan.HasTable(db,database,"securitylog")) {
				plan.CountEntries=db.ScalarLong("SELECT COUNT(*) FROM `"+database+"`.securitylog a WHERE "+GetSqlIsChanged("a"));
			}
			if(plan.CountEntries>0 && Migration26_1Plan.HasTable(db,database,"securityloghash")) {
				plan.CountHashes=db.ScalarLong("SELECT COUNT(*) FROM `"+database+"`.securityloghash h INNER JOIN `"+database+"`.securitylog a "
					+"ON a.SecurityLogNum=h.SecurityLogNum WHERE "+GetSqlIsChanged("a"));
			}
			if(Migration26_1Plan.HasTable(db,database,TABLE_XWEBRESPONSE)) {
				plan.CountNotes=db.ScalarLong("SELECT COUNT(*) FROM `"+database+"`."+TABLE_XWEBRESPONSE+" a WHERE a.PayNote REGEXP "+SQL_PATTERN_NOTE);
				if(Migration26_1Plan.HasTable(db,database,TABLE_CREDITCARD)) {
					plan.CountAliases=db.ScalarLong("SELECT COUNT(*) FROM `"+database+"`."+TABLE_XWEBRESPONSE+" a WHERE "+GetSqlIsAliasRemoved("a",database));
				}
			}
			return plan;
		}
	}
}
