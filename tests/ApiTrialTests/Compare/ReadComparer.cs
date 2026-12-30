// READS-G10 (docs/port-notes/READS-G10.md): the results of one reading method, the program's own way and through the OpenPMS API, compared field by field: tables, columns, types, rows, their order, and each
// value. What may differ is not decided here (Allowed/Reads). No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ApiTrialTests {
	///<summary>What a read says of its result.</summary>
	public sealed class ReadRules {
		///<summary>By the name of the table: the columns, separated by commas, that tell its rows apart. Without them a row of a table's class has its primary key, and any other its place.</summary>
		public Dictionary<string,string> Keys { get; set; }=new Dictionary<string,string>(StringComparer.Ordinal);
		///<summary>Texts that are numbers: "90.5" is "90.50", and one cent more is not.</summary>
		public IReadOnlyCollection<string> NumberColumns { get; set; }=Array.Empty<string>();
		///<summary>The columns that the specification says the answer is without. Any other that is not known is a difference.</summary>
		public IReadOnlyCollection<string> ColumnsLeftOut { get; set; }=Array.Empty<string>();
		///<summary>A column that the answer is without in the rows that say so by another one: PropertyValue by IsMasked or IsHighSecurity, separated by a comma. Left out without it is a difference, and so is a value given beside it.</summary>
		public Dictionary<string,string> ColumnsLeftOutBy { get; set; }=new Dictionary<string,string>(StringComparer.Ordinal);
		///<summary>The rows that the specification says the answer is without, by the value of ColumnOfRowsLeftOut. One that has a value all the same is a difference.</summary>
		public IReadOnlyCollection<string> RowsLeftOut { get; set; }=Array.Empty<string>();
		public string ColumnOfRowsLeftOut { get; set; }="";
		///<summary>The tables whose question to the database asks for no order, so that it gives any. The read says why it does not matter.</summary>
		public IReadOnlyCollection<string> TablesWithoutOrder { get; set; }=Array.Empty<string>();
		///<summary>By the name of the table: the columns, separated by commas, that its question to the database sorts by. Rows that are the same in all of them come in any order from the database, so they may from the
		///API. A column that the table has not, or that is not known, says nothing.</summary>
		public Dictionary<string,string> OrderColumns { get; set; }=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>For the program's own way on both sides, which leaves nothing out.</summary>
		public ReadRules WithoutLeftOut() {
			return new ReadRules { Keys=Keys,NumberColumns=NumberColumns,TablesWithoutOrder=TablesWithoutOrder,OrderColumns=OrderColumns };
		}
	}

	public sealed class ReadComparison {
		public List<Difference> Differences { get; }=new List<Difference>();
		///<summary>What the specification leaves out and the answer was without: "table.column", or "table (row)".</summary>
		public SortedSet<string> LeftOut { get; }=new SortedSet<string>(StringComparer.Ordinal);
		///<summary>"table.column" of amounts that an old row has with more than two decimals: the API answers money in cents (docs/port-notes/READS-G10.md, section D).</summary>
		public SortedSet<string> Rounded { get; }=new SortedSet<string>(StringComparer.Ordinal);
		///<summary>The tables with rows that are sorted alike and came in another order (ReadRules.OrderColumns): no difference, but on a screen that shows such rows together a line can jump between two readings.</summary>
		public SortedSet<string> SortedAlike { get; }=new SortedSet<string>(StringComparer.Ordinal);
	}

	public static class ReadComparer {
		private const string THERE="there";
		private const string NOT_THERE="not there";

		public static ReadComparison Compare(ReadResult readResultDirect,ReadResult readResultRouted,ReadRules readRules) {
			ReadComparison readComparison=new ReadComparison();
			foreach(string name in readResultDirect.Tables.Concat(readResultRouted.Tables).Select(x => x.Name).Distinct()) {
				ReadTable? readTableDirect=readResultDirect.Find(name);
				ReadTable? readTableRouted=readResultRouted.Find(name);
				if(readTableDirect!=null && readTableRouted!=null) {
					CompareTables(readTableDirect,readTableRouted,readRules,readComparison);
				}
				else if((readTableDirect??readTableRouted)!.Rows.Count>0 || !name.Contains('.')) {//the list of a row that only one way has, or that is empty there, is told by the row
					readComparison.Differences.Add(new Difference(DifferenceKind.Column,name,"","","",Describe(readTableDirect),Describe(readTableRouted)));
				}
			}
			return readComparison;
		}

		private static string Describe(ReadTable? readTable) {
			return readTable==null ? NOT_THERE : readTable.Rows.Count.ToString(CultureInfo.InvariantCulture)+" rows";
		}

		private static void CompareTables(ReadTable readTableDirect,ReadTable readTableRouted,ReadRules readRules,ReadComparison readComparison) {
			List<Difference> listDifferences=readComparison.Differences;
			string name=readTableDirect.Name;
			if(readTableDirect.IsNull!=readTableRouted.IsNull) {
				listDifferences.Add(new Difference(DifferenceKind.Value,name,"","","",readTableDirect.IsNull ? null : Describe(readTableDirect),readTableRouted.IsNull ? null : Describe(readTableRouted)));
				return;
			}
			if(readRules.ColumnOfRowsLeftOut!="" && readTableDirect.GetPosition(readRules.ColumnOfRowsLeftOut)>=0 && readTableRouted.GetPosition(readRules.ColumnOfRowsLeftOut)>=0) {
				LeaveRowsOut(readTableDirect,readTableRouted,readRules,readComparison);
			}
			List<(string name,int direct,int routed)> listColumns=new List<(string name,int direct,int routed)>();
			foreach(string column in readTableDirect.Columns.Concat(readTableRouted.Columns).Select(x => x.Name).Distinct()) {
				int positionDirect=readTableDirect.GetPosition(column);
				int positionRouted=readTableRouted.GetPosition(column);
				if(positionDirect<0 || positionRouted<0) {
					listDifferences.Add(new Difference(DifferenceKind.Column,name,column,"","",positionDirect<0 ? NOT_THERE : THERE,positionRouted<0 ? NOT_THERE : THERE));
					continue;
				}
				string typeDirect=readTableDirect.Columns[positionDirect].Type;
				string typeRouted=readTableRouted.Columns[positionRouted].Type;
				if(typeDirect!=typeRouted && typeDirect!="" && typeRouted!="") {
					listDifferences.Add(new Difference(DifferenceKind.Type,name,column,"","",typeDirect,typeRouted));
				}
				if(readRules.ColumnsLeftOutBy.TryGetValue(column,out string? columnSays)) {
					CheckLeftOutBy(readTableRouted,positionRouted,columnSays,readComparison);
				}
				else if(IsNotKnownIn(readTableRouted,positionRouted) && !IsNotKnownIn(readTableDirect,positionDirect)) {//a read that hides it from this user on its own side too is compared row by row
					if(readRules.ColumnsLeftOut.Contains(column)) {
						readComparison.LeftOut.Add(name+"."+column);
						listColumns.Add((column,positionDirect,-1));
						continue;
					}
					listDifferences.Add(new Difference(DifferenceKind.Column,name,column,"","",THERE,"not known"));
				}
				listColumns.Add((column,positionDirect,positionRouted));
			}
			string[] arrayKeys=GetKeys(readTableDirect,readRules);
			List<(int direct,int routed)> listPairs=arrayKeys.Length>0 ? PairByKey(readTableDirect,readTableRouted,arrayKeys,listDifferences) : PairByPlace(readTableDirect,readTableRouted,listDifferences);
			if(!readRules.TablesWithoutOrder.Contains(name)) {
				CheckOrder(readTableDirect,readTableRouted,arrayKeys,listPairs,readRules,readComparison);
			}
			foreach((int direct,int routed) in listPairs) {
				foreach((string column,int positionDirect,int positionRouted) in listColumns.Where(x => x.routed>=0)) {
					string? valueDirect=readTableDirect.Rows[direct][positionDirect];
					string? valueRouted=readTableRouted.Rows[routed][positionRouted];
					if(valueDirect==valueRouted || (valueRouted==ReadTable.NOT_KNOWN && !IsNotKnownIn(readTableDirect,positionDirect)) || IsNumberWithoutName(readTableDirect.Columns[positionDirect],valueDirect,valueRouted) || IsToldAsGiven(readTableRouted,routed,column,readRules) || (readRules.NumberColumns.Contains(column) && AreSameNumber(valueDirect,valueRouted))) {
						continue;
					}
					if(IsRoundedToCents(valueDirect,valueRouted)) {
						readComparison.Rounded.Add(name+"."+column);
						continue;
					}
					listDifferences.Add(new Difference(DifferenceKind.Value,name,column,GetKey(readTableDirect,direct,arrayKeys),GetKey(readTableRouted,routed,arrayKeys),valueDirect,valueRouted,
						GetHint(valueDirect,valueRouted)));
				}
			}
		}

		private static bool IsNotKnownIn(ReadTable readTable,int position) {
			return readTable.Rows.Any(x => x[position]==ReadTable.NOT_KNOWN);
		}

		private static void CheckLeftOutBy(ReadTable readTableRouted,int position,string columnSays,ReadComparison readComparison) {
			string column=readTableRouted.Columns[position].Name;
			for(int i=0;i<readTableRouted.Rows.Count;i++) {
				string?[] row=readTableRouted.Rows[i];
				bool isSaid=IsSaid(readTableRouted,row,columnSays);
				if(row[position]==ReadTable.NOT_KNOWN && isSaid) {
					readComparison.LeftOut.Add(readTableRouted.Name+"."+column+" ("+columnSays+")");
				}
				else if(row[position]==ReadTable.NOT_KNOWN || (isSaid && !string.IsNullOrEmpty(row[position]))) {
					string key=GetKey(readTableRouted,i,readTableRouted.KeyColumn=="" ? Array.Empty<string>() : new[] { readTableRouted.KeyColumn });
					//never the value
					readComparison.Differences.Add(new Difference(isSaid ? DifferenceKind.Refused : DifferenceKind.Column,readTableRouted.Name,column,key,key,isSaid ? "left out by the specification" : THERE,
						isSaid ? "given" : "not known, without "+columnSays));
				}
			}
		}

		private static void LeaveRowsOut(ReadTable readTableDirect,ReadTable readTableRouted,ReadRules readRules,ReadComparison readComparison) {
			HashSet<string> hashSetNames=new HashSet<string>(readRules.RowsLeftOut,StringComparer.OrdinalIgnoreCase);
			string column=readRules.ColumnOfRowsLeftOut;
			bool IsLeftOut(ReadTable readTable,string?[] row) => hashSetNames.Contains(readTable.Get(row,column)??"");
			foreach(string?[] row in readTableRouted.Rows.Where(x => IsLeftOut(readTableRouted,x) && !x.Contains(ReadTable.NOT_KNOWN))) {
				string key=readTableRouted.Get(row,column)??"";
				readComparison.Differences.Add(new Difference(DifferenceKind.Refused,readTableRouted.Name,"",key,key,"left out by the specification","given"));
			}
			foreach(string?[] row in readTableDirect.Rows.Where(x => IsLeftOut(readTableDirect,x))) {
				readComparison.LeftOut.Add(readTableDirect.Name+" ("+readTableDirect.Get(row,column)+")");
			}
			readTableDirect.RemoveWhere(x => IsLeftOut(readTableDirect,x));
			readTableRouted.RemoveWhere(x => IsLeftOut(readTableRouted,x));
		}

		///<summary>CheckLeftOutBy has told it already, without the value.</summary>
		private static bool IsToldAsGiven(ReadTable readTableRouted,int row,string column,ReadRules readRules) {
			return readRules.ColumnsLeftOutBy.TryGetValue(column,out string? columnSays) && IsSaid(readTableRouted,readTableRouted.Rows[row],columnSays);
		}

		private static bool IsSaid(ReadTable readTable,string?[] row,string columnsSay) {
			return columnsSay.Split(',').Any(x => readTable.Get(row,x)=="true");
		}

		///<summary>The contract has a name for every value of an enum: a stored number without one is answered as the member of number 0 (docs/specs/api-reads.md, 3.2).</summary>
		private static bool IsNumberWithoutName(ReadColumn readColumn,string? valueDirect,string? valueRouted) {
			return readColumn.NameOfZero!="" && valueRouted==readColumn.NameOfZero && long.TryParse(valueDirect,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out _);
		}

		private static bool AreSameNumber(string? value1,string? value2) {
			return decimal.TryParse(value1,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal number1) && decimal.TryParse(value2,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal number2)
				&& number1==number2;
		}

		///<summary>Only what has more than two decimals from the database and is the very cent that it is rounded to. Half a cent goes up or down: 1.005 is a little less as the database keeps it.</summary>
		private static bool IsRoundedToCents(string? valueDirect,string? valueRouted) {
			return decimal.TryParse(valueDirect,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal direct) && decimal.TryParse(valueRouted,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal routed)
				&& direct!=Math.Round(direct,2) && routed==Math.Round(routed,2) && Math.Abs(routed-direct)<=0.005m;
		}

		private static string GetHint(string? valueDirect,string? valueRouted) {
			if((valueDirect??"")=="" && (valueRouted??"")=="") {
				return "(an empty text is not null)";
			}
			if(decimal.TryParse(valueDirect,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal number1) && decimal.TryParse(valueRouted,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal number2)) {
				return "("+(number2-number1).ToString("+0.############;-0.############;the same number in another form",CultureInfo.InvariantCulture)+")";
			}
			return "";
		}

		#region Which row is which
		private static string[] GetKeys(ReadTable readTable,ReadRules readRules) {
			if(readRules.Keys.TryGetValue(readTable.Name,out string? keys)) {
				string[] arrayKeys=keys.Split(',');
				string? keyMissing=arrayKeys.FirstOrDefault(x => readTable.GetPosition(x)<0);
				if(keyMissing!=null && readTable.Columns.Count>0) {
					throw new ArgumentException("The read says that the key of "+readTable.Name+" is "+keyMissing+", which it has not. Its columns: "+string.Join(", ",readTable.Columns.Select(x => x.Name))+".");
				}
				return readTable.Columns.Count==0 ? Array.Empty<string>() : arrayKeys;
			}
			return readTable.KeyColumn=="" ? readTable.GetPosition(ReadTable.COLUMN_KEY)<0 ? Array.Empty<string>() : GetWithOf(readTable,ReadTable.COLUMN_KEY) : GetWithOf(readTable,readTable.KeyColumn);
		}

		private static string[] GetWithOf(ReadTable readTable,string key) {
			return readTable.GetPosition(ReadTable.COLUMN_OF)<0 ? new[] { key } : new[] { ReadTable.COLUMN_OF,key };
		}

		private static string GetKey(ReadTable readTable,int row,string[] arrayKeys) {
			return arrayKeys.Length==0 ? "no. "+(row+1).ToString(CultureInfo.InvariantCulture) : string.Join("|",arrayKeys.Select(x => readTable.Get(readTable.Rows[row],x)??"NULL"));
		}

		///<summary>Rows with the same key are paired in their order, so a doubled row is seen.</summary>
		private static List<(int direct,int routed)> PairByKey(ReadTable readTableDirect,ReadTable readTableRouted,string[] arrayKeys,List<Difference> listDifferences) {
			//A key that the answer is without is told by its column; nothing can be paired by it.
			if(arrayKeys.Any(x => readTableRouted.GetPosition(x)<0)) {
				return PairByPlace(readTableDirect,readTableRouted,listDifferences);
			}
			return Pair(readTableDirect,readTableRouted,(x,i) => GetKey(x,i,arrayKeys),(x,i) => GetKey(x,i,arrayKeys),listDifferences);
		}

		///<summary>As many rows on both sides: the first with the first. Else the rows that are the same in everything, and what is left over is missing or added.</summary>
		private static List<(int direct,int routed)> PairByPlace(ReadTable readTableDirect,ReadTable readTableRouted,List<Difference> listDifferences) {
			if(readTableDirect.Rows.Count==readTableRouted.Rows.Count && !IsSameInAnotherOrder(readTableDirect,readTableRouted)) {
				return Enumerable.Range(0,readTableDirect.Rows.Count).Select(x => (x,x)).ToList();
			}
			return Pair(readTableDirect,readTableRouted,GetWhole,(x,i) => GetKey(x,i,Array.Empty<string>()),listDifferences);
		}

		private static bool IsSameInAnotherOrder(ReadTable readTableDirect,ReadTable readTableRouted) {
			List<string> listDirect=Enumerable.Range(0,readTableDirect.Rows.Count).Select(x => GetWhole(readTableDirect,x)).ToList();
			List<string> listRouted=Enumerable.Range(0,readTableRouted.Rows.Count).Select(x => GetWhole(readTableRouted,x)).ToList();
			return !listDirect.SequenceEqual(listRouted) && listDirect.OrderBy(x => x,StringComparer.Ordinal).SequenceEqual(listRouted.OrderBy(x => x,StringComparer.Ordinal));
		}

		private static string GetWhole(ReadTable readTable,int row) {
			return string.Join("\u0002",readTable.Rows[row].Select(x => x??"\u0003"));
		}

		private static List<(int direct,int routed)> Pair(ReadTable readTableDirect,ReadTable readTableRouted,Func<ReadTable,int,string> funcGetKey,Func<ReadTable,int,string> funcGetName,
			List<Difference> listDifferences)
		{
			Dictionary<string,Queue<int>> dictRouted=new Dictionary<string,Queue<int>>(StringComparer.Ordinal);
			for(int i=0;i<readTableRouted.Rows.Count;i++) {
				string key=funcGetKey(readTableRouted,i);
				if(!dictRouted.TryGetValue(key,out Queue<int>? queue)) {
					dictRouted[key]=queue=new Queue<int>();
				}
				queue.Enqueue(i);
			}
			List<(int direct,int routed)> listPairs=new List<(int direct,int routed)>();
			for(int i=0;i<readTableDirect.Rows.Count;i++) {
				if(dictRouted.TryGetValue(funcGetKey(readTableDirect,i),out Queue<int>? queue) && queue.Count>0) {
					listPairs.Add((i,queue.Dequeue()));
					continue;
				}
				listDifferences.Add(new Difference(DifferenceKind.Missing,readTableDirect.Name,"",funcGetName(readTableDirect,i),"",DescribeRow(readTableDirect,i),""));
			}
			foreach(int row in dictRouted.Values.SelectMany(x => x).OrderBy(x => x)) {
				listDifferences.Add(new Difference(DifferenceKind.Added,readTableRouted.Name,"","",funcGetName(readTableRouted,row),"",DescribeRow(readTableRouted,row)));
			}
			return listPairs;
		}

		private static string DescribeRow(ReadTable readTable,int row) {
			return string.Join(", ",readTable.Columns.Select((x,i) => (x.Name,value:readTable.Rows[row][i])).Where(x => !string.IsNullOrEmpty(x.value) && x.value!="0").Take(8).Select(x => x.Name+"="+x.value));
		}

		///<summary>The same values in the same places, in the columns that decide the order. False also when there is none of them.</summary>
		private static bool AreSortedAlike(ReadTable readTableDirect,ReadTable readTableRouted,List<(int direct,int routed)> listPairs,string[] arrayColumns) {
			List<string> listColumns=arrayColumns.Where(x => readTableDirect.GetPosition(x)>=0 && readTableRouted.GetPosition(x)>=0 && !readTableRouted.Rows.Any(y => readTableRouted.Get(y,x)==ReadTable.NOT_KNOWN)).ToList();
			string GetValues(ReadTable readTable,int row) => string.Join("\u0002",listColumns.Select(x => readTable.Get(readTable.Rows[row],x)));
			return listColumns.Count>0 && listPairs.Select(x => x.direct).OrderBy(x => x).Select(x => GetValues(readTableDirect,x))
				.SequenceEqual(listPairs.Select(x => x.routed).OrderBy(x => x).Select(x => GetValues(readTableRouted,x)));
		}

		///<summary>One difference for a table, with the first row that stands elsewhere.</summary>
		private static void CheckOrder(ReadTable readTableDirect,ReadTable readTableRouted,string[] arrayKeys,List<(int direct,int routed)> listPairs,ReadRules readRules,
			ReadComparison readComparison)
		{
			List<Difference> listDifferences=readComparison.Differences;
			List<int> listRouted=listPairs.OrderBy(x => x.direct).Select(x => x.routed).ToList();
			List<int> listSorted=listRouted.OrderBy(x => x).ToList();
			int place=Enumerable.Range(0,listRouted.Count).FirstOrDefault(x => listRouted[x]!=listSorted[x],-1);
			if(place<0) {
				return;
			}
			if(readRules.OrderColumns.TryGetValue(readTableDirect.Name,out string? columnsOrder) && AreSortedAlike(readTableDirect,readTableRouted,listPairs,columnsOrder.Split(','))) {
				readComparison.SortedAlike.Add(readTableDirect.Name);
				return;
			}
			List<(int direct,int routed)> listByDirect=listPairs.OrderBy(x => x.direct).ToList();
			string keyDirect=GetKey(readTableDirect,listByDirect[place].direct,arrayKeys);
			string keyRouted=GetKey(readTableRouted,listSorted[place],arrayKeys);
			listDifferences.Add(new Difference(DifferenceKind.Order,readTableDirect.Name,"",keyDirect,keyRouted,DescribeRow(readTableDirect,listByDirect[place].direct),DescribeRow(readTableRouted,listSorted[place]),
				"(the first of "+Enumerable.Range(0,listRouted.Count).Count(x => listRouted[x]!=listSorted[x]).ToString(CultureInfo.InvariantCulture)+" rows in another place)"));
		}
		#endregion Which row is which
	}
}
