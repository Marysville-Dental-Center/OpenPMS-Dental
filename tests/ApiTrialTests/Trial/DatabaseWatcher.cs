// Reads what an action changed in one database: CHECKSUM TABLE says which tables, and only those are read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MySqlConnector;

namespace ApiTrialTests {
	public sealed class DatabaseWatcher:IDisposable {
		///<summary>So many ask for the checksums, each of a part of the tables: 475 tables take one alone twice as long, and after every read or action somebody waits for them.</summary>
		private const int CONNECTIONS=4;
		private readonly List<MySqlConnection> _listMySqlConnections;
		private readonly MySqlConnection _mySqlConnection;
		private readonly Dictionary<string,string> _dictSelects=new Dictionary<string,string>(StringComparer.Ordinal);
		private Dictionary<string,string> _dictChecksums=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly Dictionary<string,TableRows> _dictRows=new Dictionary<string,TableRows>(StringComparer.Ordinal);
		public Dictionary<string,TableShape> Shapes { get; }=new Dictionary<string,TableShape>(StringComparer.Ordinal);
		///<summary>Columns the database itself sets to the time of every change.</summary>
		public List<(string Table,string Column)> ColumnsOnUpdate { get; }=new List<(string Table,string Column)>();

		///<summary>Reads the whole database once.</summary>
		public DatabaseWatcher(TrialDatabaseAddress trialDatabaseAddress) {
			_listMySqlConnections=Enumerable.Range(0,CONNECTIONS).Select(x => trialDatabaseAddress.Open()).ToList();
			_mySqlConnection=_listMySqlConnections[0];
			ReadShapes(trialDatabaseAddress.Name);
			_dictChecksums=ReadChecksums();
			foreach(string table in Shapes.Keys) {
				_dictRows[table]=ReadRows(table);
			}
		}

		public void Dispose() {
			_listMySqlConnections.ForEach(x => x.Dispose());
		}

		///<summary>The tables changed since this was last asked.</summary>
		public List<string> FindChanged() {
			Dictionary<string,string> dictChecksums=ReadChecksums();
			List<string> listChanged=dictChecksums.Where(x => _dictChecksums[x.Key]!=x.Value).Select(x => x.Key).ToList();
			if(RoutedConnection.IsReadsOn) {
				listChanged.Remove("signalod");//a program that reads its lists through the API writes no signals (EventSignals)
			}
			_dictChecksums=dictChecksums;
			return listChanged;
		}

		///<summary>The rows of the tables before and now. From here on, now is before.</summary>
		public void AddChanges(SideResult sideResult,IEnumerable<string> tables) {
			foreach(string table in tables) {
				TableRows tableRowsBefore=_dictRows[table];
				_dictRows[table]=ReadRows(table);
				sideResult.Add(tableRowsBefore,_dictRows[table]);
			}
		}

		///<summary>After a reset: these tables are other ones now.</summary>
		public void ReadAgain(IEnumerable<string> tables) {
			foreach(MySqlConnection mySqlConnection in _listMySqlConnections) {
				mySqlConnection.Close();//the kit's reset may have started the server again
				mySqlConnection.Open();
			}
			foreach(string table in tables) {
				_dictRows[table]=ReadRows(table);
			}
			_dictChecksums=ReadChecksums();
		}

		///<summary>The old kinds of rows of the table, by name (tools/ApiTrial/README.md).</summary>
		public List<(string Kind,long Key)> ReadKinds(string table) {
			List<(string Kind,long Key)> listKinds=new List<(string Kind,long Key)>();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT Kind,KeyNum FROM openpms_trial_row WHERE TableName=@table ORDER BY Kind,KeyNum",_mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@table",table);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			while(mySqlDataReader.Read()) {
				listKinds.Add((mySqlDataReader.GetString(0),mySqlDataReader.GetInt64(1)));
			}
			return listKinds;
		}

		///<summary>The rows as last read.</summary>
		public TableRows GetRows(string table) {
			return _dictRows[table];
		}

		private void ReadShapes(string name) {
			Dictionary<string,List<string[]>> dictColumns=new Dictionary<string,List<string[]>>(StringComparer.Ordinal);
			//One table of information_schema: joined with another, the server opens the tables of all its databases (10 seconds).
			using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT TABLE_NAME,COLUMN_NAME,COLUMN_KEY,EXTRA,DATA_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=@name "
				+"AND TABLE_NAME NOT LIKE 'openpms\\_trial\\_%' ORDER BY TABLE_NAME,ORDINAL_POSITION",_mySqlConnection))
			{
				mySqlCommand.Parameters.AddWithValue("@name",name);
				using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
				while(mySqlDataReader.Read()) {
					string table=mySqlDataReader.GetString(0).ToLowerInvariant();
					if(!dictColumns.TryGetValue(table,out List<string[]>? listColumns)) {
						dictColumns[table]=listColumns=new List<string[]>();
					}
					listColumns.Add(Enumerable.Range(1,4).Select(x => mySqlDataReader.GetString(x)).ToArray());
				}
			}
			foreach(KeyValuePair<string,List<string[]>> pair in dictColumns) {
				List<string> listKey=pair.Value.Where(x => x[1]=="PRI").Select(x => x[0]).ToList();
				if(listKey.Count==0) {
					throw new InvalidOperationException(pair.Key+" has no primary key: its rows cannot be compared.");
				}
				Shapes[pair.Key]=new TableShape(pair.Key,pair.Value.Select(x => x[0]),listKey,listKey.Count==1 && pair.Value.Any(x => x[2].Contains("auto_increment")));
				//As text, exactly as stored: a zero date, NULL and an empty text stay three values, and an amount keeps all its digits.
				_dictSelects[pair.Key]="SELECT "+string.Join(",",pair.Value.Select(x => (x[3].EndsWith("blob",StringComparison.Ordinal) ? "HEX(`"+x[0]+"`)" : "CAST(`"+x[0]+"` AS CHAR)")))+" FROM `"+pair.Key+"`"
					+(pair.Key=="preference" ? " WHERE PrefName<>'DocPath'" : "");//the kit gives each database an image folder of its own
				ColumnsOnUpdate.AddRange(pair.Value.Where(x => x[2].IndexOf("on update",StringComparison.OrdinalIgnoreCase)>=0).Select(x => (pair.Key,x[0])));
			}
		}

		private Dictionary<string,string> ReadChecksums() {
			Dictionary<string,string> dictChecksums=new Dictionary<string,string>(StringComparer.Ordinal);
			Task<Dictionary<string,string>>[] arrayTasks=_listMySqlConnections.Select((x,part) => Task.Run(() => ReadChecksums(x,Shapes.Keys.Where((y,index) => index%CONNECTIONS==part)))).ToArray();
			Task.WaitAll(arrayTasks);
			foreach(KeyValuePair<string,string> pair in arrayTasks.SelectMany(x => x.Result)) {
				dictChecksums.Add(pair.Key,pair.Value);
			}
			return dictChecksums;
		}

		private static Dictionary<string,string> ReadChecksums(MySqlConnection mySqlConnection,IEnumerable<string> tables) {
			Dictionary<string,string> dictChecksums=new Dictionary<string,string>(StringComparer.Ordinal);
			using MySqlCommand mySqlCommand=new MySqlCommand("CHECKSUM TABLE "+string.Join(",",tables.Select(x => "`"+x+"`")),mySqlConnection);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			while(mySqlDataReader.Read()) {
				string table=mySqlDataReader.GetString(0);//"database.table"
				dictChecksums[table.Substring(table.IndexOf('.')+1).ToLowerInvariant()]=mySqlDataReader.IsDBNull(1) ? "NULL" : mySqlDataReader.GetValue(1).ToString()!;
			}
			return dictChecksums;
		}

		private TableRows ReadRows(string table) {
			List<Row> listRows=new List<Row>();
			using MySqlCommand mySqlCommand=new MySqlCommand(_dictSelects[table],_mySqlConnection);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			while(mySqlDataReader.Read()) {
				string?[] arrayValues=new string?[mySqlDataReader.FieldCount];
				for(int i=0;i<arrayValues.Length;i++) {
					arrayValues[i]=mySqlDataReader.IsDBNull(i) ? null : mySqlDataReader.GetString(i);
				}
				listRows.Add(new Row(Shapes[table],arrayValues));
			}
			return new TableRows(Shapes[table],listRows);
		}
	}
}
