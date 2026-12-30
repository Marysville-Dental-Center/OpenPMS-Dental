// READS-G10: the made-up rows of ReadsTests, looked through before they are written: two areas that chose the same number for a row are named, with both rows, where MariaDB says only "Duplicate entry".
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace ApiTrialTests.Reads {
	public static class MadeUpRows {
		private const int LENGTH_SHOWN=60;

		///<summary>One line for each row whose primary key an earlier row of the same table has. Only keys written as a number or a text are compared, not what the database works out.</summary>
		///<param name="listParts">The statements, each with the name of the constant that holds them, in the order in which they run.</param>
		///<param name="dictPrimaryKeys">The column of the primary key by table; a table that is not in it is passed over.</param>
		public static List<string> FindTwice(IEnumerable<(string Name,string Sql)> listParts,IReadOnlyDictionary<string,string> dictPrimaryKeys) {
			List<string> listTwice=new List<string>();
			Dictionary<(string Table,string Key),string> dictFirst=new Dictionary<(string Table,string Key),string>();
			foreach((string name,string sql) in listParts) {
				foreach(Match match in Regex.Matches(sql,@"INSERT INTO (\w+) \(([^)]*)\)\s*VALUES",RegexOptions.IgnoreCase)) {
					string table=match.Groups[1].Value.ToLowerInvariant();
					if(!dictPrimaryKeys.TryGetValue(table,out string? column)) {
						continue;
					}
					int index=Array.FindIndex(match.Groups[2].Value.Split(','),x => x.Trim().Equals(column,StringComparison.OrdinalIgnoreCase));
					if(index<0) {
						continue;//the database numbers the row
					}
					foreach((List<string> listValues,string text) in ReadRows(sql,match.Index+match.Length)) {
						string key=index<listValues.Count ? listValues[index] : "";
						if(!Regex.IsMatch(key,@"^(\d+|'.*')$",RegexOptions.Singleline)) {
							continue;
						}
						string place=name+", "+(text.Length>LENGTH_SHOWN ? text.Substring(0,LENGTH_SHOWN)+"..." : text);
						if(!dictFirst.TryAdd((table,key),place)) {
							listTwice.Add(table+"."+column+" "+key+" is given twice: in "+dictFirst[(table,key)]+" and in "+place);
						}
					}
				}
			}
			return listTwice;
		}

		///<summary>The tables of this database with a primary key of one column, by their names in small letters.</summary>
		public static Dictionary<string,string> ReadPrimaryKeys(MySqlConnection mySqlConnection) {
			Dictionary<string,string> dictPrimaryKeys=new Dictionary<string,string>();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT TABLE_NAME,MIN(COLUMN_NAME) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND COLUMN_KEY='PRI' "
				+"GROUP BY TABLE_NAME HAVING COUNT(*)=1",mySqlConnection);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			while(mySqlDataReader.Read()) {
				dictPrimaryKeys[mySqlDataReader.GetString(0).ToLowerInvariant()]=mySqlDataReader.GetString(1);
			}
			return dictPrimaryKeys;
		}

		///<summary>The rows after VALUES until the statement's end: the values of each as they are written, and the row's text.</summary>
		private static IEnumerable<(List<string> ListValues,string Text)> ReadRows(string sql,int start) {
			List<string> listValues=new List<string>();
			StringBuilder stringBuilder=new StringBuilder();
			int depth=0;
			int startRow=start;
			bool isInText=false;//a doubled quote ends the text and begins it again, which comes to the same here
			for(int i=start;i<sql.Length;i++) {
				char c=sql[i];
				if(c=='\'') {
					isInText=!isInText;
				}
				else if(!isInText && c==';') {
					yield break;
				}
				else if(!isInText && c=='(') {
					depth++;
					if(depth==1) {
						startRow=i;
						listValues=new List<string>();
						stringBuilder.Clear();
						continue;
					}
				}
				else if(!isInText && c==')') {
					depth--;
					if(depth==0) {
						listValues.Add(stringBuilder.ToString().Trim());
						yield return (listValues,sql.Substring(startRow,i+1-startRow));
						continue;
					}
				}
				else if(!isInText && depth==1 && c==',') {
					listValues.Add(stringBuilder.ToString().Trim());
					stringBuilder.Clear();
					continue;
				}
				if(depth>0) {
					stringBuilder.Append(c);
				}
			}
		}
	}
}
