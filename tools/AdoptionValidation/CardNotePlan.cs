// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.ForkMigrations;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>What fork migration step 2026122420 (db/migrations/2026122420_card_data_in_notes.sql, MA-ROUTE-LEDGER; owner, 2026-12-24: "Yes, remove it", "yes") changes, worked out before
	///adoption and read-only: the notes and receipts of payments, the copies of such notes in the answers of X-Web and PayConnect, the notes of insurance payments and of saved cards, and the audit trail entries of saved cards lose card tokens and whole card
	///numbers. The texts are worked out with the step's own statements, read from the program's library, so there is no second copy of its patterns. migration-preview prints the counts, and
	///adopt's row check (AdoptionRowCheck) holds the adopted copy to exactly this. Counts only: no text is read out.</summary>
	public static class CardNotePlan {
		public const long STEP_LEVEL=2026122420;
		///<summary>The columns, in the step's order: table, key, column, and what the preview calls them.</summary>
		public static readonly (string Table,string Key,string Column,string Name)[] ArrayColumns={
			("payment","PayNum","PayNote","note(s) of payments"),
			("payment","PayNum","Receipt","receipt(s) of payments"),
			("claimpayment","ClaimPaymentNum","Note","note(s) of insurance payments"),
			("xwebresponse","XWebResponseNum","PayNote","copies of such notes in answers of X-Web and Global Payments V1"),
			("payconnectresponseweb","PayConnectResponseWebNum","PayNote","in answers of PayConnect"),
			("creditcard","CreditCardNum","Note","note(s) of saved cards"),
			("securitylog","SecurityLogNum","LogText","audit trail entry(ies) of saved cards"),
		};

		public class Plan {
			///<summary>How many texts change, for each of ArrayColumns.</summary>
			public List<long> ListCounts=ArrayColumns.Select(x => 0L).ToList();
			///<summary>The hash rows of the audit trail entries, which are deleted; without those that CardTokenPlan counts already.</summary>
			public long CountHashes;

			public long Get(string table,string column) {
				return ListCounts[Array.FindIndex(ArrayColumns,x => x.Table==table && x.Column==column)];
			}

			///<summary>What migration-preview prints for the step.</summary>
			public List<string> Lines() {
				string step="Step "+STEP_LEVEL.ToString(CultureInfo.InvariantCulture)+" (card data in stored notes)";
				if(ListCounts.All(x => x==0)) {
					return new List<string> { step+" changes nothing: no note of a payment holds a card's token or a whole card number." };
				}
				return new List<string> { step+" removes card tokens and masks card numbers (the last four digits stay) in "
					+string.Join(", ",ArrayColumns.Select((x,i) => ListCounts[i]+" "+x.Name))+"; the rest of each text, and the processors' transaction numbers, stay. It deletes the "+CountHashes
					+" old hash row(s) of those entries. Adopt's row check (step 4) requires exactly this. The original keeps them." };
			}
		}

		///<summary>The rows of a column that the step changes in a database, and what it makes of each: a SELECT of `Id` and `TextAfter`. "" when the database has no such column.</summary>
		public static string GetSqlChanges(Db db,string database,string table,string column) {
			LocalOnly.EnsureSafeIdentifier(database);
			if(!Migration26_1Plan.HasTable(db,database,table)) {
				return "";
			}
			string name="`"+table+"`.`"+column+"`";
			string statement=ForkMigrationRunner.GetSteps().OfType<SqlForkMigrationStep>().Single(x => x.Level==STEP_LEVEL).ListStatements.Select(x => x.Replace("\r\n","\n"))
				.Single(x => x.StartsWith("UPDATE `"+table+"` ",StringComparison.Ordinal) && x.Contains(name+"=",StringComparison.Ordinal));
			Match match=Regex.Match(statement,@"^UPDATE `[a-z]+` INNER JOIN \(\n(?<select>.*)\) `Made` ON [^\n]*\nSET [^\n]*\nWHERE (?<where>[^\n]*)$",
				RegexOptions.Singleline|RegexOptions.CultureInvariant);
			if(!match.Success) {
				throw new ApplicationException("Step "+STEP_LEVEL+"'s statement for "+table+"."+column+" is not written as CardNotePlan reads it.");
			}
			//A table that the original does not have yet has no numbers to keep: its line of the UNION goes.
			string select=string.Join("\n",match.Groups["select"].Value.Split('\n').Where(x => !x.StartsWith("UNION SELECT ",StringComparison.Ordinal)
				|| GetTables(x).All(y => Migration26_1Plan.HasTable(db,database,y))));
			if(select.Contains(") `Own` ON",StringComparison.Ordinal) && !select.Contains(") `Number`\n",StringComparison.Ordinal)) {//the last line of the UNION went
				select=select.Replace("\nWHERE `Number`.",") `Number`\nWHERE `Number`.",StringComparison.Ordinal);
			}
			string sqlText=GetSqlText(table,column,"`"+table+"`");
			if(sqlText!="`"+table+"`.`"+column+"`") {
				select=select.Replace(name,"("+sqlText+")",StringComparison.Ordinal);
			}
			return "SELECT `Made`.`Id`,`Made`.`New` AS `TextAfter` FROM ("+Qualify(select,database)+") `Made` WHERE "+match.Groups["where"].Value;
		}

		///<summary>True for the audit trail entry with which the step names a note that it could not read.</summary>
		public static bool IsEntryOfANoteLeft(string logText) {
			return Regex.IsMatch(logText??"",@"^(?:payment #|insurance payment #|patient #[0-9]{1,19}, [A-Za-z -]{4,20} )[0-9]{1,19}: its text could not be read when card numbers were taken out of the older notes\.",RegexOptions.CultureInvariant);
		}

		private static List<string> GetTables(string sql) {
			return Regex.Matches(sql,@"\b(?:FROM|JOIN) `([a-z0-9]+)`").Select(x => x.Groups[1].Value).ToList();
		}

		private static string Qualify(string sql,string database) {
			return Regex.Replace(sql,@"\b(FROM|JOIN) (`[a-z0-9]+`)","$1 `"+database+"`.$2");
		}

		///<summary>What stands in the column of an original's row when the step runs: an audit trail entry and an X-Web answer's note without what the earlier steps take out of them.</summary>
		public static string GetSqlText(string table,string column,string alias) {
			return table switch {
				"securitylog" => CardTokenPlan.GetSqlTextAfter(alias,AuditSsnPlan.GetSqlTextAfter(alias)),
				CardTokenPlan.TABLE_XWEBRESPONSE => CardTokenPlan.GetSqlNoteAfter(alias),
				_ => alias+".`"+column+"`",
			};
		}

		///<summary>The plan for a database on this server.</summary>
		public static Plan Make(Db db,string database) {
			Plan plan=new Plan();
			for(int i=0;i<ArrayColumns.Length;i++) {
				string sql=GetSqlChanges(db,database,ArrayColumns[i].Table,ArrayColumns[i].Column);
				if(sql=="") {
					continue;
				}
				plan.ListCounts[i]=db.ScalarLong("SELECT COUNT(*) FROM ("+sql+") `Changed`");
				if(ArrayColumns[i].Table=="securitylog" && plan.ListCounts[i]>0 && Migration26_1Plan.HasTable(db,database,"securityloghash")) {
					plan.CountHashes=db.ScalarLong("SELECT COUNT(*) FROM ("+sql+") `Changed` INNER JOIN `"+database+"`.securitylog a ON a.SecurityLogNum=`Changed`.`Id` INNER JOIN `"+database
						+"`.securityloghash h ON h.SecurityLogNum=a.SecurityLogNum WHERE NOT "+CardTokenPlan.GetSqlIsChanged("a"));
				}
			}
			return plan;
		}

		///<summary>How many rows of the adopted copy hold another text than the step makes of the original's. sqlElse is what a text becomes that the step does not change (a. is the original's row);
		///null for what the earlier steps leave.</summary>
		public static long CountOther(Db db,string original,string adopted,string table,string column,string sqlElse=null) {
			sqlElse??=GetSqlText(table,column,"a");
			string sql=GetSqlChanges(db,original,table,column);
			string key=ArrayColumns.First(x => x.Table==table).Key;
			return db.ScalarLong("SELECT COUNT(*) FROM `"+original+"`.`"+table+"` a INNER JOIN `"+adopted+"`.`"+table+"` b ON a.`"+key+"`=b.`"+key+"` LEFT JOIN ("+sql+") `Changed` ON `Changed`.`Id`=a.`"+key
				+"` WHERE NOT (BINARY b.`"+column+"` <=> BINARY IF(`Changed`.`Id` IS NULL,"+sqlElse+",`Changed`.`TextAfter`))");
		}
	}
}
