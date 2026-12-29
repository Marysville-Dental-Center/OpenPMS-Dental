// New rows of database B get numbers far from A's, another range for each table. With the same new number on both sides a wrong key would look right, and a key that Columns.tsv
// does not know would go unnoticed. A's new rows get ranges of their own in a few tables too: those that share a column of keys (Columns.tsv, a Reference with several tables), where the
// number of a new mount could otherwise be that of an old document.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using MySqlConnector;

namespace ApiTrialTests {
	public static class KeyNumbers {
		///<summary>The start's own keys end below 8,000,000 (tools/ApiTrial/README.md).</summary>
		private const long FIRST=10_000_000;
		///<summary>Room for the new rows of one table in one run.</summary>
		private const long STEP=100_000;
		///<summary>Of A's tables that share a column of keys: above every key of the start, and below B's.</summary>
		private const long FIRST_A=8_000_000;
		private const long STEP_A=20_000;
		///<summary>Each ALTER waits for the disk: one after another they took 12 seconds after every reset.</summary>
		private const int COUNT_CONNECTIONS=12;

		///<summary>The program empties them with TRUNCATE (Ledgers.ComputeAging, DashboardARs.Truncate), which puts the next number back to 1. Their numbers are used nowhere else: famaging is keyed by the patient, and no column names a row of dashboardar.</summary>
		private static readonly string[] _arrayTablesEmptied=new[] { "dashboardar","famaging" };

		///<summary>index: the table's place among all tables, by name.</summary>
		public static string GetAlter(string table,int index) {
			return "ALTER TABLE `"+table+"` "+GetOption(index);
		}

		///<summary>As the table's option, for a table that is made with its number.</summary>
		public static string GetOption(int index) {
			return "AUTO_INCREMENT="+(FIRST+index*STEP).ToString(CultureInfo.InvariantCulture);
		}

		///<summary>On the direct side; "" for a table that shares no column of keys: it goes on with its own next number.</summary>
		public static string GetAlterA(string table) {
			string option=GetOptionA(table);
			return option=="" ? "" : "ALTER TABLE `"+table+"` "+option;
		}

		///<summary>As GetAlterA, for a table that is made with its number.</summary>
		public static string GetOptionA(string table) {
			int index=_listTablesShared.Value.IndexOf(table);
			return index<0 ? "" : "AUTO_INCREMENT="+(FIRST_A+index*STEP_A).ToString(CultureInfo.InvariantCulture);
		}

		///<summary>By name. And emailtemplate: the start has none, and old attachments that name the number 1, which A's first new template would have.</summary>
		private static readonly Lazy<List<string>> _listTablesShared=new Lazy<List<string>>(() => {
			List<string> listTables=Tsv.Read(RepoFile.Find("tests","ApiTrialTests","Columns.tsv"),6).Where(x => x[2]==nameof(ColumnKind.Reference) && x[4].Contains(','))
				.SelectMany(x => x[4].Split(',')).Append("emailtemplate").Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
			if(FIRST_A+listTables.Count*STEP_A>FIRST) {
				throw new InvalidOperationException("Too many tables share a column of keys: "+listTables.Count.ToString(CultureInfo.InvariantCulture));
			}
			return listTables;
		});

		///<summary>For the two databases that came from their kit's reset. Nothing but the next numbers changes.</summary>
		public static void SetApart(TrialDatabaseAddress addressA,TrialDatabaseAddress addressB) {
			string[] arrayTables=ReadNext(addressB).Keys.OrderBy(x => x,StringComparer.Ordinal).ToArray();
			Execute(addressB,arrayTables.Select((x,i) => GetAlter(x,i)).ToArray());
			Execute(addressA,ReadNext(addressA).Keys.Select(GetAlterA).Where(x => x!="").ToArray());
		}

		private static void Execute(TrialDatabaseAddress address,string[] arrayAlters) {
			TrialGuard.CheckDatabase(address);
			Parallel.For(0,Math.Min(COUNT_CONNECTIONS,arrayAlters.Length),new ParallelOptions { MaxDegreeOfParallelism=COUNT_CONNECTIONS },part => {
				using MySqlConnection mySqlConnection=address.Open();
				using MySqlCommand mySqlCommand=new MySqlCommand(string.Join(";",arrayAlters.Where((x,i) => i%COUNT_CONNECTIONS==part)),mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			});
		}

		///<summary>Before the first action and after each reset.</summary>
		public static void CheckApart(TrialDatabaseAddress addressA,TrialDatabaseAddress addressB) {
			Dictionary<string,long> dictNextA=ReadNext(addressA);
			Dictionary<string,long> dictNextB=ReadNext(addressB);
			string[] arrayClose=dictNextB.Where(x => !_arrayTablesEmptied.Contains(x.Key)).Where(x => !dictNextA.TryGetValue(x.Key,out long nextA) || x.Value-nextA<STEP).Select(x => x.Key).OrderBy(x => x,StringComparer.Ordinal).ToArray();
			if(arrayClose.Length>0) {
				throw new TrialRefusedException("The next numbers of new rows are not apart on the two sides, so a wrong key would not be seen: "+string.Join(", ",arrayClose.Take(5))
					+(arrayClose.Length>5 ? " and "+(arrayClose.Length-5).ToString(CultureInfo.InvariantCulture)+" more tables" : "")+". Number "+addressB.Name+" apart after its reset (KeyNumbers.SetApart).");
			}
		}

		///<summary>The next number of each table that makes its keys. The database is named as a text: with DATABASE() the server opens the tables of all its databases.</summary>
		private static Dictionary<string,long> ReadNext(TrialDatabaseAddress trialDatabaseAddress) {
			Dictionary<string,long> dictNext=new Dictionary<string,long>(StringComparer.Ordinal);
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT TABLE_NAME,AUTO_INCREMENT FROM information_schema.TABLES WHERE TABLE_SCHEMA=@name AND AUTO_INCREMENT IS NOT NULL",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@name",trialDatabaseAddress.Name);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			while(mySqlDataReader.Read()) {
				dictNext[mySqlDataReader.GetString(0).ToLowerInvariant()]=Convert.ToInt64(mySqlDataReader.GetValue(1),CultureInfo.InvariantCulture);
			}
			return dictNext;
		}
	}
}
