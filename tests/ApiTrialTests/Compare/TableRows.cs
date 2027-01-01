// The rows of one table as text, and what an action changed in them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ApiTrialTests {
	///<summary>A table's columns and which of them are its key.</summary>
	public sealed class TableShape {
		public string Name { get; }
		public IReadOnlyList<string> Columns { get; }
		///<summary>The positions of the primary key's columns.</summary>
		public IReadOnlyList<int> KeyPositions { get; }
		///<summary>The numbers are made by the database, so the two sides may give a new row different ones.</summary>
		public bool IsKeyMadeByDatabase { get; }

		public TableShape(string name,IEnumerable<string> columns,IEnumerable<string> keyColumns,bool isKeyMadeByDatabase) {
			Name=name;
			Columns=columns.ToArray();
			KeyPositions=keyColumns.Select(x => GetPosition(x)).ToArray();
			IsKeyMadeByDatabase=isKeyMadeByDatabase;
		}

		public int GetPosition(string column) {
			for(int i=0;i<Columns.Count;i++) {
				if(string.Equals(Columns[i],column,StringComparison.OrdinalIgnoreCase)) {
					return i;
				}
			}
			throw new ArgumentException(Name+" has no column "+column+".");
		}
	}

	///<summary>One row. Each value is the text the database gives for it; null is NULL.</summary>
	public sealed class Row {
		public string Table { get; }
		public string Key { get; }
		public string?[] Values { get; }

		public Row(TableShape tableShape,string?[] values) {
			Table=tableShape.Name;
			Values=values;
			Key=string.Join("|",tableShape.KeyPositions.Select(x => values[x]));
		}
	}

	///<summary>All rows of one table at one moment, by key.</summary>
	public sealed class TableRows {
		public TableShape Shape { get; }
		public IReadOnlyDictionary<string,Row> Rows { get; }

		public TableRows(TableShape tableShape,IEnumerable<Row> rows) {
			Shape=tableShape;
			Rows=rows.ToDictionary(x => x.Key,StringComparer.Ordinal);
		}
	}

	///<summary>What one side did: its tables before and after (those that changed on either side), when, and what it said.</summary>
	public sealed class SideResult {
		public Dictionary<string,TableRows> Before { get; }=new Dictionary<string,TableRows>(StringComparer.Ordinal);
		public Dictionary<string,TableRows> After { get; }=new Dictionary<string,TableRows>(StringComparer.Ordinal);
		public DateTime Start { get; set; }
		public DateTime End { get; set; }
		///<summary>The answer, messages and questions, in order (TrialContext.Say).</summary>
		public List<string> Said { get; set; }=new List<string>();
		///<summary>The files under the side's image folder, by their path from there (FileWatcher); null when nobody looked.</summary>
		public IReadOnlyDictionary<string,string>? FilesBefore { get; set; }
		public IReadOnlyDictionary<string,string>? FilesAfter { get; set; }
		public string FolderFiles { get; set; }="";
		///<summary>Files that no row names any more, each of which an allowed difference told of when its row went: they are not told again.</summary>
		public IReadOnlyCollection<string> FilesLeftAllowed { get; set; }=Array.Empty<string>();
		///<summary>The rows of any table now, also of one that did not change: a file is found through the row that names it.</summary>
		public Func<string,TableRows?>? FuncGetRows { get; set; }

		public bool AreFilesChanged => FilesBefore!=null && FilesAfter!=null && (FilesBefore.Count!=FilesAfter.Count
			|| FilesAfter.Any(x => !FilesBefore.TryGetValue(x.Key,out string? content) || content!=x.Value));

		///<summary>A row or a file. Where the computer's own row (the place of a window) or a text shown for the first time is all that changed, the action itself did nothing.</summary>
		public bool HasChanged() {
			return AreFilesChanged || After.Keys.Any(x => x!="computerpref"
				&& ((GetAdded(x).Count>0 && !Comparer.DictAddedAloneLeftOut.ContainsKey(x)) || GetDeleted(x).Count>0 || GetChanged(x).Count>0));
		}

		///<summary>The rows added, deleted and changed, by table; tables without any are left out.</summary>
		public SortedDictionary<string,int> CountRowsChanged() {
			return new SortedDictionary<string,int>(After.Keys.ToDictionary(x => x,x => GetAdded(x).Count+GetDeleted(x).Count+GetChanged(x).Count).Where(x => x.Value>0).ToDictionary(x => x.Key,x => x.Value),StringComparer.Ordinal);
		}

		public void Add(TableRows before,TableRows after) {
			Before[before.Shape.Name]=before;
			After[after.Shape.Name]=after;
		}

		///<summary>A table that this side did not change, for the other side's sake: both results hold the same tables.</summary>
		public void AddUnchanged(TableRows tableRows) {
			Add(tableRows,tableRows);
		}

		public List<Row> GetAdded(string table) {
			return After[table].Rows.Values.Where(x => !Before[table].Rows.ContainsKey(x.Key)).ToList();
		}

		public List<Row> GetDeleted(string table) {
			return Before[table].Rows.Values.Where(x => !After[table].Rows.ContainsKey(x.Key)).ToList();
		}

		///<summary>The positions of the columns that changed, by the key of each changed row.</summary>
		public Dictionary<string,List<int>> GetChanged(string table) {
			Dictionary<string,List<int>> dictChanged=new Dictionary<string,List<int>>(StringComparer.Ordinal);
			foreach(Row rowBefore in Before[table].Rows.Values) {
				if(!After[table].Rows.TryGetValue(rowBefore.Key,out Row? rowAfter)) {
					continue;
				}
				List<int> listPositions=Enumerable.Range(0,rowBefore.Values.Length).Where(x => rowBefore.Values[x]!=rowAfter.Values[x]).ToList();
				if(listPositions.Count>0) {
					dictChanged[rowBefore.Key]=listPositions;
				}
			}
			return dictChanged;
		}
	}
}
