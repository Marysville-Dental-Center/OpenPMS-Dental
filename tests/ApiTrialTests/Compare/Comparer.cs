// The heart of the trial (docs/specs/api-trial.md, section 4): what the program's own way did to database A against what the OpenPMS API did to database B.
//
// 1. New rows are paired: by their content first, with the keys already paired put in place of each other, so a procedure's note is paired after its procedure. What is
//    left is paired with the row most like it, so that a wrong value is reported as that value and not as two rows.
// 2. The columns of each pair are compared, then those of every row that either side changed. A time that only one side wrote is a difference whatever it says: the stamp the
//    other side left alone may be a second old and look like the time of this write.
// 3. What has no partner was done by one side only.
// 4. The files under the image folders are compared through the rows that name them (FileComparer).
// Signals are compared as a set, the patients put on the list of the export too, the Audit Trail's lines also by their order, and what staff see line by line.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ApiTrialTests {
	public sealed class Comparer {
		public const string TABLE_SIGNALS="signalod";
		public const string TABLE_AUDIT_TRAIL="securitylog";
		///<summary>The patients whose summary is exported next. The program may put one there twice in one save; the export takes each patient once (HieQueues.ProcessQueues).</summary>
		public const string TABLE_EXPORT_QUEUE="hiequeue";
		///<summary>How far a time of the write may lie outside its action: the program takes some times from the computer, some from the database.</summary>
		public static readonly TimeSpan TimeTolerance=TimeSpan.FromSeconds(5);
		///<summary>A smaller difference of two amounts is shown as a rounding. It is a difference all the same.</summary>
		private const double ROUNDING=0.000001;
		public const string HINT_ONE_SIDE_WROTE="(only one side wrote the time)";
		private const string HINT_ONE_SIDE_NAMED="(only one side gave the file another name)";
		///<summary>What is no difference, but somebody should know.</summary>
		public List<string> Notes { get; private set; }=new List<string>();
		private readonly ColumnRules _columnRules;
		private readonly KeyPairs _keyPairs;
		private SideResult _sideResultA=new SideResult();
		private SideResult _sideResultB=new SideResult();
		private List<Difference> _listDifferences=new List<Difference>();
		private bool _isActCompared;
		///<summary>Tables read for the signatures, by "A" or "B" and the table.</summary>
		private readonly Dictionary<string,TableRows?> _dictRowsRead=new Dictionary<string,TableRows?>(StringComparer.Ordinal);
		///<summary>Rows one side deleted and wrote again as they were: "A" or "B", a space, the table, a space, the key of the deleted one.</summary>
		private readonly HashSet<string> _hashSetWrittenAnew=new HashSet<string>(StringComparer.Ordinal);
		///<summary>Of those of the direct side: the new row, and the routed side's key of the row it is. What the routed side did to that row is compared too.</summary>
		private readonly List<(Row RowA,string KeyB)> _listWrittenAnewA=new List<(Row RowA,string KeyB)>();
		///<summary>Tables in which a new row that one side has alone is a note and no difference, each with its reason. Rows on both sides, and rows changed or deleted, are compared.
		///</summary>
		public static readonly IReadOnlyDictionary<string,string> DictAddedAloneLeftOut=new Dictionary<string,string>(StringComparer.Ordinal) {
			["language"]="in every language but American English the program stores each text the first time it is shown (Lans.ConvertString); a routed program sends it to the API afterwards, and which texts a window shows is not what the action saves",
		};

		public Comparer(ColumnRules columnRules,KeyPairs keyPairs) {
			_columnRules=columnRules;
			_keyPairs=keyPairs;
		}

		///<summary>Both results hold the same tables. isActCompared: an action's own changes, begun on each side more than a second after the last write before it, so that a time
		///written again is another one. Not so what is arranged, direct on both sides: there a second may lie between the two.</summary>
		public List<Difference> Compare(SideResult sideResultA,SideResult sideResultB,bool isActCompared=false) {
			_isActCompared=isActCompared;
			_sideResultA=sideResultA;
			_sideResultB=sideResultB;
			_listDifferences=new List<Difference>();
			_hashSetWrittenAnew.Clear();
			_listWrittenAnewA.Clear();
			_dictRowsRead.Clear();
			_listFileNames=null;
			Notes=new List<string>();
			string[] arrayTables=sideResultA.After.Keys.OrderBy(x => x,StringComparer.Ordinal).ToArray();
			CompareAdded(arrayTables.Where(x => x!=TABLE_SIGNALS).ToArray());
			foreach(string table in arrayTables.Where(x => x!=TABLE_SIGNALS)) {
				CompareChanged(table);
				CompareDeleted(table);
			}
			if(arrayTables.Contains(TABLE_SIGNALS)) {
				CompareSignals();
			}
			if(FileComparer.IsNeeded(sideResultA,sideResultB)) {
				FileComparer fileComparer=new FileComparer(_keyPairs,(x,y) => IsSameText(x,y,new[] { "patient" }),
					(x,y) => IsSameText(WithoutNow(x,_sideResultA),WithoutNow(y,_sideResultB),new string[0]));
				_listDifferences.AddRange(fileComparer.Compare(sideResultA,sideResultB));
				Notes.AddRange(fileComparer.Notes);
			}
			CompareSaid();
			return _listDifferences;
		}

		#region New rows
		private void CompareAdded(string[] arrayTables) {
			Dictionary<string,List<Row>> dictOpenA=arrayTables.ToDictionary(x => x,x => InOrder(_sideResultA.GetAdded(x)));
			Dictionary<string,List<Row>> dictOpenB=arrayTables.ToDictionary(x => x,x => InOrder(_sideResultB.GetAdded(x)));
			foreach(string table in arrayTables) {
				dictOpenA[table].ForEach(x => _keyPairs.AddUnpaired(true,table,x.Key));
				dictOpenB[table].ForEach(x => _keyPairs.AddUnpaired(false,table,x.Key));
			}
			List<(Row RowA,Row RowB)> listPairs=new List<(Row RowA,Row RowB)>();
			void Pair(Row rowA,Row rowB) {
				_keyPairs.Pair(rowA.Table,rowA.Key,rowB.Key);
				listPairs.Add((rowA,rowB));
				dictOpenA[rowA.Table].Remove(rowA);
				dictOpenB[rowB.Table].Remove(rowB);
			}
			while(true) {
				bool isPaired=false;
				foreach(string table in arrayTables) {
					isPaired|=PairEqual(table,dictOpenA[table],dictOpenB[table],Pair);
				}
				if(isPaired) {
					continue;//their keys may be what other rows waited for
				}
				(Row RowA,Row RowB)? sameKey=FindSameKey(arrayTables,dictOpenA,dictOpenB);
				if(sameKey!=null) {
					Pair(sameKey.Value.RowA,sameKey.Value.RowB);
					continue;
				}
				(Row RowA,Row RowB)? partners=FindPartnersBefore(arrayTables,dictOpenA,dictOpenB);
				if(partners!=null) {
					Pair(partners.Value.RowA,partners.Value.RowB);
					continue;
				}
				(Row RowA,Row RowB)? nearest=FindNearest(arrayTables,dictOpenA,dictOpenB);
				if(nearest==null) {
					break;
				}
				Pair(nearest.Value.RowA,nearest.Value.RowB);
			}
			if(arrayTables.Contains(TABLE_EXPORT_QUEUE)) {
				LeaveOutPatientsQueuedAgain(dictOpenA[TABLE_EXPORT_QUEUE],listPairs.Select(x => x.RowA),"direct");
				LeaveOutPatientsQueuedAgain(dictOpenB[TABLE_EXPORT_QUEUE],listPairs.Select(x => x.RowB),"routed");
			}
			foreach((Row rowA,Row rowB) in listPairs) {//first the keys that were made and removed, which texts of other rows name too
				TableShape tableShape=GetShape(rowA.Table);
				foreach(int position in Enumerable.Range(0,tableShape.Columns.Count).Where(x => !IsOwnKey(tableShape,x) && _columnRules.Get(tableShape,x,rowA).Kind==ColumnKind.Reference)) {
					IsSame(tableShape,position,rowA,rowB);
				}
			}
			foreach((Row rowA,Row rowB) in listPairs) {
				TableShape tableShape=_sideResultA.After[rowA.Table].Shape;
				CompareColumns(rowA,rowB,Enumerable.Range(0,tableShape.Columns.Count).Where(x => !IsOwnKey(tableShape,x)));
			}
			foreach(string table in arrayTables) {
				PairWrittenAnew(table,true,dictOpenA[table]);
				PairWrittenAnew(table,false,dictOpenB[table]);
				if(DictAddedAloneLeftOut.TryGetValue(table,out string? reason)) {
					int countAlone=dictOpenA[table].Count+dictOpenB[table].Count;
					if(countAlone>0) {
						Notes.Add("new rows of "+table+" that one side has alone, not compared: "+countAlone+" ("+reason+")");
					}
					continue;
				}
				foreach(Row row in dictOpenA[table]) {
					_listDifferences.Add(new Difference(DifferenceKind.Added,table,"",row.Key,"",Describe(row),""));
				}
				foreach(Row row in dictOpenB[table]) {
					_listDifferences.Add(new Difference(DifferenceKind.Added,table,"","",row.Key,"",Describe(row)));
				}
			}
			CompareOrder(listPairs.Where(x => x.RowA.Table==TABLE_AUDIT_TRAIL).ToList());
		}

		///<summary>Which patients an action puts on the list counts, not how often. One that only one side puts there stays a difference, also if an earlier action had put them there.</summary>
		private void LeaveOutPatientsQueuedAgain(List<Row> listOpen,IEnumerable<Row> rowsPaired,string side) {
			int position=GetShape(TABLE_EXPORT_QUEUE).GetPosition("PatNum");
			HashSet<string?> hashSetPatNums=rowsPaired.Where(x => x.Table==TABLE_EXPORT_QUEUE).Select(x => x.Values[position]).ToHashSet();
			int count=listOpen.RemoveAll(x => hashSetPatNums.Contains(x.Values[position]));
			if(count>0) {
				Notes.Add("the "+side+" side put a patient on the list of the export more than once: "+count.ToString(CultureInfo.InvariantCulture)+" ("+TABLE_EXPORT_QUEUE+", which counts each patient once)");
			}
		}

		///<summary>Pairs the rows that are the same but for their own key. A row that points to a new row without a partner has to wait. Of rows that say the same, those that were
		///partners in the comparison before this one come first, then those with one key: the two sides count from different numbers, so a key that both have was given to the row (a plan stored under the number that an orphaned row names).</summary>
		private bool PairEqual(string table,List<Row> listOpenA,List<Row> listOpenB,Action<Row,Row> actionPair) {
			bool isPaired=false;
			ILookup<string,Row> lookupB=listOpenB.Where(x => !IsWaiting(false,x)).ToLookup(x => GetSignature(false,x));
			foreach(IGrouping<string,Row> groupingA in listOpenA.Where(x => !IsWaiting(true,x)).GroupBy(x => GetSignature(true,x)).ToList()) {
				List<Row> listA=groupingA.ToList();
				List<Row> listB=lookupB[groupingA.Key].ToList();
				List<(Row RowA,Row RowB)> listPairs=listA.Join(listB,x => _keyPairs.FindPartnerBefore(table,x.Key)??"",x => x.Key,(x,y) => (x,y),StringComparer.Ordinal).ToList();
				listPairs.AddRange(listA.Except(listPairs.Select(x => x.RowA)).Join(listB.Except(listPairs.Select(x => x.RowB)),x => x.Key,x => x.Key,(x,y) => (x,y),StringComparer.Ordinal).ToList());
				listPairs.AddRange(listA.Except(listPairs.Select(x => x.RowA)).Zip(listB.Except(listPairs.Select(x => x.RowB)),(x,y) => (x,y)).ToList());
				foreach((Row rowA,Row rowB) in listPairs) {
					actionPair(rowA,rowB);
					isPaired=true;
				}
			}
			return isPaired;
		}

		///<summary>Two rows left whose key is made of references (patientnote.PatNum) to the same rows: they are the same row, however much they differ.</summary>
		private (Row RowA,Row RowB)? FindSameKey(string[] arrayTables,Dictionary<string,List<Row>> dictOpenA,Dictionary<string,List<Row>> dictOpenB) {
			foreach(string table in arrayTables.Where(x => !GetShape(x).IsKeyMadeByDatabase && dictOpenB[x].Count>0)) {
				foreach(Row rowA in dictOpenA[table]) {
					string? keyB=GetKeyBOfReferences(rowA);
					Row? rowB=keyB==null ? null : dictOpenB[table].FirstOrDefault(x => x.Key==keyB);
					if(rowB!=null) {
						return (rowA,rowB);
					}
				}
			}
			return null;
		}

		///<summary>Two rows left that the comparison before this one made partners: they are the same row, however much they differ.</summary>
		private (Row RowA,Row RowB)? FindPartnersBefore(string[] arrayTables,Dictionary<string,List<Row>> dictOpenA,Dictionary<string,List<Row>> dictOpenB) {
			foreach(string table in arrayTables.Where(x => dictOpenB[x].Count>0)) {
				foreach(Row rowA in dictOpenA[table]) {
					string? keyB=_keyPairs.FindPartnerBefore(table,rowA.Key);
					Row? rowB=keyB==null ? null : dictOpenB[table].FirstOrDefault(x => x.Key==keyB);
					if(rowB!=null) {
						return (rowA,rowB);
					}
				}
			}
			return null;
		}

		///<summary>Of all rows left, the two that differ in the fewest columns; null when no two are alike. A text is no difference when it says the same (IsSameText): a word of it
		///may be each side's own name of a file, or a number that only one side also gave to a new row (a tooth, a slot).</summary>
		private (Row RowA,Row RowB)? FindNearest(string[] arrayTables,Dictionary<string,List<Row>> dictOpenA,Dictionary<string,List<Row>> dictOpenB) {
			(Row RowA,Row RowB)? nearest=null;
			int countNearest=int.MaxValue;
			_listFileNames=null;//those of the partners so far
			foreach(string table in arrayTables) {
				foreach(Row rowA in dictOpenA[table]) {
					string[] arrayA=GetComparable(true,rowA);
					foreach(Row rowB in dictOpenB[table]) {
						string[] arrayB=GetComparable(false,rowB);
						int countDifferent=Enumerable.Range(0,arrayA.Length).Count(x => arrayA[x]!=arrayB[x] && !IsSameTextOf(x,rowA,rowB));
						int countFilled=Enumerable.Range(0,arrayA.Length).Count(x => !IsEmpty(arrayA[x]) || !IsEmpty(arrayB[x]));
						if(countDifferent*2>countFilled || countDifferent>=countNearest) {
							continue;
						}
						if(table==TABLE_AUDIT_TRAIL && rowA.Values[GetShape(table).GetPosition("PermType")]!=rowB.Values[GetShape(table).GetPosition("PermType")]) {
							continue;//two different lines
						}
						nearest=(rowA,rowB);
						countNearest=countDifferent;
					}
				}
			}
			_listFileNames=null;//more rows become partners
			return nearest;
		}

		///<summary>A column of plain text in which the two rows say the same.</summary>
		private bool IsSameTextOf(int position,Row rowA,Row rowB) {
			TableShape tableShape=GetShape(rowA.Table);
			if(IsOwnKey(tableShape,position)) {
				return false;
			}
			ColumnRule columnRule=_columnRules.Get(tableShape,position,rowA);
			return columnRule.Kind==ColumnKind.Text && IsSameText(rowA.Values[position],rowB.Values[position],columnRule.Tables);
		}

		///<summary>A list is often saved by deleting its rows and writing them again. A row that is then as it was, in every column but its own key, is the row that the other
		///side left alone, if no other row can hold its key. Of rows that say the same the first is the first. What the other side did to the row meanwhile is compared (CompareChanged).</summary>
		private void PairWrittenAnew(string table,bool isA,List<Row> listOpen) {
			if(listOpen.Count==0 || !GetShape(table).IsKeyMadeByDatabase || _columnRules.IsReferredTo(table)) {
				return;
			}
			SideResult sideResult=isA ? _sideResultA : _sideResultB;
			SideResult sideResultOther=isA ? _sideResultB : _sideResultA;
			Dictionary<string,string> dictBToA=isA ? new Dictionary<string,string>() : _sideResultA.Before[table].Rows.Values.Select(x => (KeyA: x.Key,KeyB: GetKeyB(x))).Where(x => x.KeyB!=null)
				.GroupBy(x => x.KeyB!).ToDictionary(x => x.Key,x => x.First().KeyA,StringComparer.Ordinal);
			List<Row> listDeleted=InOrder(sideResult.GetDeleted(table));
			int count=0;
			foreach(Row row in listOpen.ToList()) {
				string? keyOther=null;
				Row? rowDeleted=listDeleted.FirstOrDefault(x => IsSameButKey(x,row) && (keyOther=isA ? GetKeyB(x) : dictBToA.GetValueOrDefault(x.Key))!=null
					&& sideResultOther.Before[table].Rows.ContainsKey(keyOther) && sideResultOther.After[table].Rows.ContainsKey(keyOther));
				if(rowDeleted==null) {
					continue;
				}
				_keyPairs.Pair(table,isA ? row.Key : keyOther!,isA ? keyOther! : row.Key);
				_hashSetWrittenAnew.Add((isA ? "A " : "B ")+table+" "+rowDeleted.Key);
				if(isA) {
					_listWrittenAnewA.Add((row,keyOther!));
				}
				listDeleted.Remove(rowDeleted);
				listOpen.Remove(row);
				count++;
			}
			if(count>0) {
				Notes.Add((isA ? "the direct" : "the routed")+" side wrote rows again as they were, "+table+": "+count);
			}
		}

		///<summary>What the routed side alone wrote when its saves were sent again (a fault of its own, which the trial reports): a row that was deleted and written as it was, but for
		///its key and the times of the write, keeps its partner. Otherwise every comparison after it would call one row two. Returns the rows that came on top, "table&lt;tab&gt;key".
		///</summary>
		public static List<string> FollowWrittenAgain(SideResult sideResultB,ColumnRules columnRules,KeyPairs keyPairs) {
			List<string> listOnTop=new List<string>();
			foreach(TableRows tableRows in sideResultB.After.Values.Where(x => x.Shape.IsKeyMadeByDatabase)) {
				TableShape tableShape=tableRows.Shape;
				List<Row> listAdded=InOrder(sideResultB.GetAdded(tableShape.Name));
				foreach(Row rowDeleted in InOrder(sideResultB.GetDeleted(tableShape.Name))) {
					Row? rowAdded=listAdded.FirstOrDefault(x => Enumerable.Range(0,x.Values.Length).All(y => tableShape.KeyPositions.Contains(y) || x.Values[y]==rowDeleted.Values[y]
						|| columnRules.Get(tableShape,y,x).Kind==ColumnKind.Time));
					if(rowAdded!=null) {
						listAdded.Remove(rowAdded);
						keyPairs.FollowB(tableShape.Name,rowDeleted.Key,rowAdded.Key);
					}
				}
				listOnTop.AddRange(listAdded.Select(x => tableShape.Name+"\t"+x.Key));
			}
			return listOnTop;
		}

		private bool IsSameButKey(Row row1,Row row2) {
			TableShape tableShape=GetShape(row1.Table);
			return Enumerable.Range(0,row1.Values.Length).All(x => IsOwnKey(tableShape,x) || row1.Values[x]==row2.Values[x]);
		}

		private void CompareOrder(List<(Row RowA,Row RowB)> listPairs) {
			List<(Row RowA,Row RowB)> listByA=listPairs.OrderBy(x => x.RowA.Key,_comparerKeys).ToList();
			//Of two lines with the same text it cannot be said which is whose partner: their order is no difference.
			List<string> listKeysB=listByA.Select(x => x.RowB.Key).ToList();
			foreach(List<int> listPositions in Enumerable.Range(0,listByA.Count).GroupBy(x => string.Join("\u001f",GetComparable(true,listByA[x].RowA).Select(y => IsEmpty(y) ? "" : y))).Select(x => x.ToList())) {
				List<string> listKeysInOrder=listPositions.Select(x => listKeysB[x]).OrderBy(x => x,_comparerKeys).ToList();
				for(int i=0;i<listPositions.Count;i++) {
					listKeysB[listPositions[i]]=listKeysInOrder[i];
				}
			}
			for(int i=1;i<listByA.Count;i++) {
				if(_comparerKeys.Compare(listKeysB[i-1],listKeysB[i])>0) {
					_listDifferences.Add(new Difference(DifferenceKind.Order,listByA[i].RowA.Table,"",listByA[i].RowA.Key,listByA[i].RowB.Key,Describe(listByA[i-1].RowA),Describe(listByA[i].RowA)));
				}
			}
		}
		#endregion New rows

		#region Rows that were there
		private void CompareChanged(string table) {
			Dictionary<string,List<int>> dictChangedA=_sideResultA.GetChanged(table);
			Dictionary<string,List<int>> dictChangedB=_sideResultB.GetChanged(table);
			HashSet<string> hashSetSeenB=new HashSet<string>(StringComparer.Ordinal);
			foreach(Row rowA in InOrder(_sideResultA.After[table].Rows.Values.Where(x => _sideResultA.Before[table].Rows.ContainsKey(x.Key)))) {
				string? keyB=GetKeyB(rowA);
				if(keyB==null || !_sideResultB.After[table].Rows.TryGetValue(keyB,out Row? rowB)) {
					continue;//an earlier difference, or deleted by the routed side (CompareDeleted)
				}
				hashSetSeenB.Add(keyB);
				CompareChangedColumns(rowA,rowB,dictChangedA.GetValueOrDefault(rowA.Key),dictChangedB.GetValueOrDefault(keyB));
			}
			foreach((Row rowA,string keyB) in _listWrittenAnewA.Where(x => x.RowA.Table==table)) {//as it was before, so only the routed side can have changed it
				hashSetSeenB.Add(keyB);
				CompareChangedColumns(rowA,_sideResultB.After[table].Rows[keyB],null,dictChangedB.GetValueOrDefault(keyB));
			}
			foreach(string keyB in dictChangedB.Keys.Where(x => !hashSetSeenB.Contains(x))) {
				//The direct side has deleted this row (CompareDeleted says so), or never had it: an allowed difference from before, which the routed side now changes.
				if(!_sideResultA.Before[table].Rows.Values.Any(x => GetKeyB(x)==keyB)) {
					_listDifferences.Add(new Difference(DifferenceKind.Value,table,"","",keyB,"",Describe(_sideResultB.After[table].Rows[keyB])));
				}
			}
		}

		///<summary>The columns that either side changed; null for none.</summary>
		private void CompareChangedColumns(Row rowA,Row rowB,List<int>? listChangedA,List<int>? listChangedB) {
			TableShape tableShape=GetShape(rowA.Table);
			List<int> listPositions=(listChangedA??new List<int>()).Union(listChangedB??new List<int>()).OrderBy(x => x).ToList();
			List<int> listOneSided=!_isActCompared ? new List<int>() : listPositions.Where(x => (_columnRules.Get(tableShape,x,rowA).Kind==ColumnKind.Time
					|| _columnRules.Get(tableShape,x,rowA).Kind==ColumnKind.FileName)
				&& (listChangedA?.Contains(x)??false)!=(listChangedB?.Contains(x)??false)).ToList();
			foreach(int position in listOneSided) {
				_listDifferences.Add(new Difference(DifferenceKind.Value,rowA.Table,tableShape.Columns[position],rowA.Key,rowB.Key,rowA.Values[position],rowB.Values[position],
					_columnRules.Get(tableShape,position,rowA).Kind==ColumnKind.FileName ? HINT_ONE_SIDE_NAMED : HINT_ONE_SIDE_WROTE));
			}
			CompareColumns(rowA,rowB,listPositions.Except(listOneSided));
		}

		private void CompareDeleted(string table) {
			Dictionary<string,Row> dictDeletedB=_sideResultB.GetDeleted(table).ToDictionary(x => x.Key,StringComparer.Ordinal);
			foreach(Row rowA in InOrder(_sideResultA.GetDeleted(table).Where(x => !_hashSetWrittenAnew.Contains("A "+table+" "+x.Key)))) {
				string? keyB=GetKeyB(rowA);
				if(keyB==null || !dictDeletedB.Remove(keyB)) {
					_listDifferences.Add(new Difference(DifferenceKind.Deleted,table,"",rowA.Key,"",Describe(rowA),""));
				}
			}
			foreach(Row rowB in InOrder(dictDeletedB.Values.Where(x => !_hashSetWrittenAnew.Contains("B "+table+" "+x.Key)))) {
				_listDifferences.Add(new Difference(DifferenceKind.Deleted,table,"","",rowB.Key,"",Describe(rowB)));
			}
		}

		///<summary>The key of the same row on the routed side. A key that is made of references (patientnote.PatNum) follows them.</summary>
		private string? GetKeyB(Row rowA) {
			TableShape tableShape=GetShape(rowA.Table);
			if(tableShape.IsKeyMadeByDatabase || _keyPairs.IsUnpaired(true,rowA.Table,rowA.Key)) {
				return _keyPairs.ToB(rowA.Table,rowA.Key);
			}
			return GetKeyBOfReferences(rowA);
		}

		///<summary>Null when the key points to a new row without a partner.</summary>
		private string? GetKeyBOfReferences(Row rowA) {
			TableShape tableShape=GetShape(rowA.Table);
			string?[] arrayParts=tableShape.KeyPositions.Select(x => {
				ColumnRule columnRule=_columnRules.Get(tableShape,x,rowA);
				return columnRule.Kind==ColumnKind.Reference ? _keyPairs.ToB(GetTables(columnRule,rowA.Values[x]??"","").First(),rowA.Values[x]??"") : rowA.Values[x];
			}).ToArray();
			return arrayParts.Contains(null) ? null : string.Join("|",arrayParts);
		}
		#endregion Rows that were there

		#region Values
		private void CompareColumns(Row rowA,Row rowB,IEnumerable<int> positions) {
			TableShape tableShape=GetShape(rowA.Table);
			foreach(int position in positions) {
				if(IsSame(tableShape,position,rowA,rowB)) {
					continue;
				}
				if(_columnRules.Get(tableShape,position,rowA).Kind==ColumnKind.Signature) {
					(string signatureA,string signatureB)=DescribeSignatures(tableShape,position,rowA,rowB);
					_listDifferences.Add(new Difference(DifferenceKind.Value,rowA.Table,tableShape.Columns[position],rowA.Key,rowB.Key,signatureA,signatureB,"(what is in the signature)"));
					continue;
				}
				_listDifferences.Add(new Difference(DifferenceKind.Value,rowA.Table,tableShape.Columns[position],rowA.Key,rowB.Key,rowA.Values[position],rowB.Values[position],
					GetHint(rowA.Values[position],rowB.Values[position])));
			}
		}

		private bool IsSame(TableShape tableShape,int position,Row rowA,Row rowB) {
			string? valueA=rowA.Values[position];
			string? valueB=rowB.Values[position];
			ColumnRule columnRule=_columnRules.Get(tableShape,position,rowA);
			switch(columnRule.Kind) {
				case ColumnKind.Time:
					if(valueA==valueB || _keyPairs.IsSameTime(valueA,valueB)) {
						return true;
					}
					bool isMinuteOfNow=IsMinuteOfNow(valueA,_sideResultA) && IsMinuteOfNow(valueB,_sideResultB);
					if(!isMinuteOfNow && (!(GetDaysFromNow(valueA,_sideResultA) is int daysA) || GetDaysFromNow(valueB,_sideResultB)!=daysA)) {
						return false;
					}
					_keyPairs.AddTime(valueA!,valueB!);
					return true;
				case ColumnKind.TimeBefore:
					return valueA==valueB || (GetTimeBefore(valueA,_sideResultA) is TimeSpan timeSpanA && GetTimeBefore(valueB,_sideResultB) is TimeSpan timeSpanB
						&& (timeSpanA-timeSpanB).Duration()<=TimeTolerance);
				case ColumnKind.Random:
					return valueA==valueB || (!IsEmpty(valueA) && !IsEmpty(valueB) && _keyPairs.IsSameRandom(valueA!,valueB!));
				case ColumnKind.FileName:
					return valueA==valueB || (!IsEmpty(valueA) && !IsEmpty(valueB) && FileComparer.GetEnding(valueA!)==FileComparer.GetEnding(valueB!));
				case ColumnKind.Reference:
					if(valueA==rowA.Key && valueB==rowB.Key && columnRule.Tables.Contains(tableShape.Name)) {
						return true;//a row that points to itself
					}
					if(valueA==null || valueB==null) {
						return valueA==valueB;
					}
					if(GetTables(columnRule,valueA,valueB).Any(x => _keyPairs.ToB(x,valueA)==valueB && !_keyPairs.IsUnpaired(false,x,valueB))) {
						return true;
					}
					if(GetTables(columnRule,valueA,valueB).Any(x => _keyPairs.WasLeftAlone(true,x,valueA) && _keyPairs.WasLeftAlone(false,x,valueB))) {
						return true;//the two rows differ, which was judged at their action
					}
					//A row that was made and removed in this action may be of any of the tables. None of them may have or know either key: a row that is there in one of them is not gone because
					//another has no such row. All of them take the pair, for a text that names the row by its own table.
					return columnRule.Tables.All(x => IsMadeAndRemoved(true,x,valueA) && IsMadeAndRemoved(false,x,valueB))
						&& columnRule.Tables.Count(x => IsSameMadeAndRemoved(x,valueA,valueB))==columnRule.Tables.Count;
				case ColumnKind.Text:
					return IsSameText(valueA,valueB,columnRule.Tables);
				case ColumnKind.TextRemoved:
					return valueA!=null && valueB!=null ? IsSameTextButNames(valueA,valueB,Array.Empty<string>(),columnRule.Tables) : valueA==valueB;
				case ColumnKind.Hl7:
					return IsSameText(Hl7WithoutItsTime(valueA),Hl7WithoutItsTime(valueB),columnRule.Tables);
				case ColumnKind.X12:
					return IsSameText(X12WithoutItsTime(valueA),X12WithoutItsTime(valueB),columnRule.Tables);
				case ColumnKind.Signature:
					return IsSameSignature(tableShape,position,rowA,rowB);
				default:
					return valueA==valueB;
			}
		}

		private bool IsSameSignature(TableShape tableShape,int position,Row rowA,Row rowB) {
			if(IsEmpty(rowA.Values[position]) || IsEmpty(rowB.Values[position])) {
				return rowA.Values[position]==rowB.Values[position];
			}
			string? contentA=OpenSignature(true,tableShape,position,rowA);
			string? contentB=OpenSignature(false,tableShape,position,rowB);
			if(contentA==null && contentB==null && rowA.Values[position]==rowB.Values[position]) {
				Notes.Add("a signature that does not belong to its row, the same on both sides: "+tableShape.Name+"."+tableShape.Columns[position]+" "+rowA.Key);
				return true;
			}
			if(contentA==null || contentB==null) {
				return false;
			}
			(string whoA,string timeA)=Signatures.Split(contentA);
			(string whoB,string timeB)=Signatures.Split(contentB);
			return IsSameText(whoA,whoB,new[] { "userod" }) && (timeA==timeB || (IsNow(timeA,_sideResultA) && IsNow(timeB,_sideResultB)));
		}

		private string? OpenSignature(bool isA,TableShape tableShape,int position,Row row) {
			return Signatures.Open(tableShape,row,tableShape.Columns[position],table => {
				string key=(isA ? "A " : "B ")+table;
				if(!_dictRowsRead.TryGetValue(key,out TableRows? tableRows)) {
					SideResult sideResult=isA ? _sideResultA : _sideResultB;
					_dictRowsRead[key]=tableRows=sideResult.After.TryGetValue(table,out TableRows? tableRowsAfter) ? tableRowsAfter : sideResult.FuncGetRows?.Invoke(table);
				}
				return tableRows;
			},(isA ? _sideResultA : _sideResultB).FolderFiles);
		}

		///<summary>What the report says of two signatures: which of them the program calls invalid, or what is in them.</summary>
		private (string ValueA,string ValueB) DescribeSignatures(TableShape tableShape,int position,Row rowA,Row rowB) {
			string Describe(bool isA,Row row) {
				return IsEmpty(row.Values[position]) ? "" : OpenSignature(isA,tableShape,position,row)??"invalid";
			}
			return (Describe(true,rowA),Describe(false,rowB));
		}

		///<summary>The key of a row that was made and removed within the action (the draft of an appointment that was given up; its history stays): neither the database before nor
		///the one after has it, and no action before made it. Such a key is each side's own, but the same one wherever it is used.</summary>
		private bool IsMadeAndRemoved(bool isA,string table,string key) {
			SideResult sideResult=isA ? _sideResultA : _sideResultB;
			//A table that has all its rows as before is not among the changed ones: a row that came and went leaves it so.
			TableRows? tableRowsBefore=sideResult.Before.TryGetValue(table,out TableRows? tableRows) ? tableRows : sideResult.FuncGetRows?.Invoke(table);
			TableRows? tableRowsAfter=sideResult.After.TryGetValue(table,out tableRows) ? tableRows : tableRowsBefore;
			return !IsEmpty(key) && tableRowsBefore!=null && tableRowsAfter!=null
				&& !tableRowsBefore.Rows.ContainsKey(key) && !tableRowsAfter.Rows.ContainsKey(key) && !_keyPairs.IsKnown(isA,table,key);
		}

		///<summary>The pairs that a Reference named. A text may name them too; a number that only stands in a text is not taken for such a key, but for the
		///texts that Columns.tsv names (TextRemoved).</summary>
		private readonly HashSet<(string Table,string KeyA,string KeyB)> _hashSetMadeAndRemoved=new HashSet<(string Table,string KeyA,string KeyB)>();

		private bool IsSameMadeAndRemoved(string table,string keyA,string keyB) {
			if(!IsMadeAndRemoved(true,table,keyA) || !IsMadeAndRemoved(false,table,keyB) || !_keyPairs.IsSameRandom(table+" "+keyA,table+" "+keyB)) {
				return false;
			}
			_hashSetMadeAndRemoved.Add((table,keyA,keyB));
			string note="a row of "+table+" that is not there any more, and that no action is known to have made: "+keyA+" direct, "+keyB+" routed";
			if(!Notes.Contains(note)) {
				Notes.Add(note);
			}
			return true;
		}

		///<summary>Whether a number of a text can be the key of a row made and removed in this action: newer than every row that was there. A wrong number of the service is mostly an old one.</summary>
		private bool IsNewestAndRemoved(bool isA,string table,string number) {
			SideResult sideResult=isA ? _sideResultA : _sideResultB;
			TableRows? tableRowsBefore=sideResult.Before.TryGetValue(table,out TableRows? tableRows) ? tableRows : sideResult.FuncGetRows?.Invoke(table);
			return IsMadeAndRemoved(isA,table,number) && long.TryParse(number,NumberStyles.None,CultureInfo.InvariantCulture,out long key)
				&& tableRowsBefore!.Rows.Keys.All(x => long.TryParse(x,NumberStyles.None,CultureInfo.InvariantCulture,out long keyBefore) && keyBefore<key);
		}

		private static readonly Regex _regexNumber=new Regex(@"\d+",RegexOptions.Compiled);

		///<summary>The names of the files that a row and its partner name, where they differ; the longest first.</summary>
		private List<(string NameA,string NameB)>? _listFileNames;

		///<summary>Of every pair of rows that name a file, as they were before the action and as they are now.</summary>
		private List<(string NameA,string NameB)> GetFileNames() {
			HashSet<(string NameA,string NameB)> hashSetNames=new HashSet<(string NameA,string NameB)>();
			foreach((string table,string column) in FileComparer.Named) {
				foreach(bool isBefore in new[] { true,false }) {
					TableRows? GetRows(SideResult sideResult) {
						return (isBefore ? sideResult.Before : sideResult.After).TryGetValue(table,out TableRows? tableRows) ? tableRows : sideResult.FuncGetRows?.Invoke(table);
					}
					TableRows? tableRowsA=GetRows(_sideResultA);
					TableRows? tableRowsB=GetRows(_sideResultB);
					if(tableRowsA==null || tableRowsB==null) {
						continue;
					}
					int position=tableRowsA.Shape.GetPosition(column);
					foreach(Row rowA in tableRowsA.Rows.Values.Where(x => !IsEmpty(x.Values[position]))) {
						string? keyB=_keyPairs.ToB(table,rowA.Key);
						if(keyB!=null && tableRowsB.Rows.TryGetValue(keyB,out Row? rowB) && !IsEmpty(rowB.Values[position]) && rowA.Values[position]!=rowB.Values[position]) {
							hashSetNames.Add((rowA.Values[position]!,rowB.Values[position]!));
						}
					}
				}
			}
			return hashSetNames.OrderByDescending(x => x.NameA.Length).ThenBy(x => x.NameA,StringComparer.Ordinal).ToList();
		}

		///<summary>The same words, and each number the same or the partner of the other in one of the tables; no tables: in any. The name of a file is each side's own, and so the
		///same when a row and its partner name it.</summary>
		private bool IsSameText(string? textA,string? textB,IReadOnlyList<string> listTables) {
			if(textA==null || textB==null || textA==textB) {
				return textA==textB;
			}
			if(IsSameTextButNames(textA,textB,listTables)) {
				return true;
			}
			if(!textA.Contains('.') || !textB.Contains('.')) {
				return false;
			}
			bool isReplaced=false;
			foreach((string nameA,string nameB) in _listFileNames??=GetFileNames()) {
				if(textA.Contains(nameA,StringComparison.Ordinal) && textB.Contains(nameB,StringComparison.Ordinal)) {
					textA=textA.Replace(nameA,"(file)",StringComparison.Ordinal);
					textB=textB.Replace(nameB,"(file)",StringComparison.Ordinal);
					isReplaced=true;
				}
			}
			return isReplaced && IsSameTextButNames(textA,textB,listTables);
		}

		///<summary>listTablesRemoved: where a number may be the key of a row that only this text names (ColumnKind.TextRemoved).</summary>
		private bool IsSameTextButNames(string textA,string textB,IReadOnlyList<string> listTables,IReadOnlyList<string>? listTablesRemoved=null) {
			if(_regexNumber.Replace(textA,"#")!=_regexNumber.Replace(textB,"#")) {
				return false;
			}
			return _regexNumber.Matches(textA).Cast<Match>().Zip(_regexNumber.Matches(textB).Cast<Match>(),(x,y) => x.Value==y.Value
				|| _hashSetMadeAndRemoved.Any(z => z.KeyA==x.Value && z.KeyB==y.Value && (listTables.Count==0 || listTables.Contains(z.Table)))
				|| (listTables.Count==0 ? _keyPairs.FindTables(x.Value,y.Value).Count>0 : listTables.Any(table => _keyPairs.IsNew(true,table,x.Value) && _keyPairs.ToB(table,x.Value)==y.Value))
				|| (listTablesRemoved!=null && listTablesRemoved.Any(table => IsNewestAndRemoved(true,table,x.Value) && IsNewestAndRemoved(false,table,y.Value) && IsSameMadeAndRemoved(table,x.Value,y.Value))))
				.All(x => x);
		}

		///<summary>MSH-7 is when the message was made, MSH-10 its own number.</summary>
		private static string? Hl7WithoutItsTime(string? message) {
			if(message==null || !message.StartsWith("MSH",StringComparison.Ordinal) || message.Length<4) {
				return message;
			}
			int indexEnd=message.IndexOfAny(new[] { '\r','\n' });
			string segment=indexEnd<0 ? message : message.Substring(0,indexEnd);
			string[] arrayFields=segment.Split(message[3]);
			foreach(int i in new[] { 6,9 }.Where(x => x<arrayFields.Length)) {//MSH-1 is the separator itself, so MSH-7 is the seventh of the pieces
				arrayFields[i]="";
			}
			return string.Join(message[3].ToString(),arrayFields)+message.Substring(segment.Length);
		}

		///<summary>ISA10, GS05 and BHT05 are when the file was made. The header ISA has a fixed length and says what separates the elements (its fourth character) and the segments
		///(its last).</summary>
		private static string? X12WithoutItsTime(string? file) {
			const int LENGTH_ISA=106;
			if(file==null || !file.StartsWith("ISA",StringComparison.Ordinal) || file.Length<LENGTH_ISA) {
				return file;
			}
			char separator=file[3];
			char end=file[LENGTH_ISA-1];
			return string.Join(end.ToString(),file.Split(end).Select(segment => {
				string[] arrayElements=segment.Split(separator);
				int i=arrayElements[0].Trim()=="ISA" ? 10 : arrayElements[0].Trim()=="GS" || arrayElements[0].Trim()=="BHT" ? 5 : 0;
				if(i==0 || i>=arrayElements.Length) {
					return segment;
				}
				arrayElements[i]="";
				return string.Join(separator.ToString(),arrayElements);
			}));
		}

		///<summary>The tables a Reference is compared in: where one of the two is a new row's key. A key that is new in one table proves nothing by being old in another.</summary>
		private IEnumerable<string> GetTables(ColumnRule columnRule,string valueA,string valueB) {
			string[] arrayTables=columnRule.Tables.Count==1 ? new string[0] : columnRule.Tables.Where(x => _keyPairs.IsKnown(true,x,valueA) || _keyPairs.IsKnown(false,x,valueB)).ToArray();
			return arrayTables.Length>0 ? arrayTables : columnRule.Tables.Take(1);
		}

		///<summary>How long before the write, null for more than an hour and for no time.</summary>
		private static TimeSpan? GetTimeBefore(string? value,SideResult sideResult) {
			if(IsNow(value,sideResult)) {
				return TimeSpan.Zero;
			}
			return DateTime.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) && dateTime<=sideResult.Start && dateTime>=sideResult.Start.AddHours(-1)
				? sideResult.Start-dateTime : (TimeSpan?)null;
		}

		///<summary>0 for the time of the write; a number for the same time of day so many days from then, as a reminder has it; null for any other time.</summary>
		private static int? GetDaysFromNow(string? value,SideResult sideResult) {
			if(!DateTime.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) || Math.Abs((dateTime-sideResult.Start).TotalDays)>3660) {
				return null;
			}
			int days=(int)Math.Round((dateTime-sideResult.Start).TotalDays);
			return IsNow(dateTime.AddDays(-days).ToString("yyyy-MM-dd HH:mm:ss.ffffff",CultureInfo.InvariantCulture),sideResult) ? days : (int?)null;
		}

		private static bool IsNow(string? value,SideResult sideResult) {
			return DateTime.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) && dateTime>=sideResult.Start-TimeTolerance && dateTime<=sideResult.End+TimeTolerance;
		}

		///<summary>The time of the write without its seconds, as a window saves the time that it shows.</summary>
		private static bool IsMinuteOfNow(string? value,SideResult sideResult) {
			return DateTime.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) && dateTime.Ticks%TimeSpan.TicksPerMinute==0
				&& dateTime>sideResult.Start-TimeTolerance-TimeSpan.FromMinutes(1) && dateTime<=sideResult.End+TimeTolerance;
		}

		private static readonly Regex _regexDateTime=new Regex(@"\d{1,2}/\d{1,2}/\d{4}\s+\d{1,2}:\d{2}(?::\d{2})?(?:\s*[AP]M)?",RegexOptions.Compiled);

		///<summary>The time of the write, as a print has it. A date alone is the same on both sides.</summary>
		private static string WithoutNow(string text,SideResult sideResult) {
			//Printed without its seconds it is up to a minute earlier.
			return _regexDateTime.Replace(text,x => IsNow(x.Value,sideResult) || (DateTime.TryParse(x.Value,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime dateTime) && dateTime.Second==0
				&& IsNow(dateTime.AddSeconds(59).ToString("s",CultureInfo.InvariantCulture),new SideResult { Start=sideResult.Start,End=sideResult.End.AddSeconds(59) })) ? "(now)" : x.Value);
		}

		private static bool IsEmpty(string? value) {
			return string.IsNullOrEmpty(value) || value=="0" || value=="NULL" || value!.StartsWith("0001-01-01",StringComparison.Ordinal) || value.StartsWith("0000-00-00",StringComparison.Ordinal);
		}

		private string GetHint(string? valueA,string? valueB) {
			if(double.TryParse(valueA,NumberStyles.Float,CultureInfo.InvariantCulture,out double amountA) && double.TryParse(valueB,NumberStyles.Float,CultureInfo.InvariantCulture,out double amountB)
				&& Math.Abs(amountA-amountB)<ROUNDING)
			{
				return "(a rounding)";
			}
			List<string> listTables=_keyPairs.FindTables(valueA,valueB);
			if(listTables.Count>0) {
				return "(the same new row of "+string.Join(" or ",listTables)+": does Columns.tsv miss a Reference?)";
			}
			if(valueA!=null && valueB!=null && IsSameTextButNames(valueA,valueB,new string[0])) {
				return "(only keys of the same new rows differ: does Columns.tsv miss a Text?)";
			}
			return IsNow(valueA,_sideResultA) && IsNow(valueB,_sideResultB) ? "(both the time of the write: does Columns.tsv miss a Time?)" : "";
		}
		#endregion Values

		#region A row as text
		private bool IsOwnKey(TableShape tableShape,int position) {
			return tableShape.IsKeyMadeByDatabase && tableShape.KeyPositions.Contains(position);
		}

		///<summary>The row's values in the words of the routed side: "&lt;new table&gt;" for a new row without a partner yet, "&lt;now&gt;" for the time of the write.</summary>
		private string[] GetComparable(bool isA,Row row) {
			TableShape tableShape=GetShape(row.Table);
			string[] arrayComparable=new string[row.Values.Length];
			for(int i=0;i<arrayComparable.Length;i++) {
				string? value=row.Values[i];
				ColumnRule columnRule=IsOwnKey(tableShape,i) ? ColumnRule.Plain : _columnRules.Get(tableShape,i,row);
				if(IsOwnKey(tableShape,i)) {
					arrayComparable[i]="";
				}
				else if(value==null) {
					arrayComparable[i]="NULL";
				}
				else if(columnRule.Kind==ColumnKind.Time) {
					int? days=GetDaysFromNow(value,isA ? _sideResultA : _sideResultB);
					arrayComparable[i]=days==null ? IsMinuteOfNow(value,isA ? _sideResultA : _sideResultB) ? "<now, without seconds>" : value : days==0 ? "<now>" : "<now, on day "+days.Value.ToString(CultureInfo.InvariantCulture)+">";
				}
				else if(columnRule.Kind==ColumnKind.TimeBefore) {
					arrayComparable[i]=GetTimeBefore(value,isA ? _sideResultA : _sideResultB)==null ? value : "<a while ago>";
				}
				else if(columnRule.Kind==ColumnKind.Random) {
					arrayComparable[i]=IsEmpty(value) ? value : "<random>";
				}
				else if(columnRule.Kind==ColumnKind.FileName) {
					arrayComparable[i]=IsEmpty(value) ? value : "<file "+FileComparer.GetEnding(value)+">";
				}
				else if(columnRule.Kind==ColumnKind.Signature) {
					arrayComparable[i]=IsEmpty(value) ? value : "<signature>";
				}
				else if(columnRule.Kind==ColumnKind.Reference) {
					string table=GetTables(columnRule,isA ? value : "",isA ? "" : value).First();
					arrayComparable[i]=columnRule.Tables.Contains(row.Table) && value==row.Key ? "<itself>"
						: _keyPairs.IsUnpaired(isA,table,value) ? "<new "+string.Join(",",columnRule.Tables)+">"
						: IsMadeAndRemoved(isA,table,value) ? "<removed "+string.Join(",",columnRule.Tables)+">"
						: _keyPairs.WasLeftAlone(isA,table,value) ? "<left alone "+string.Join(",",columnRule.Tables)+">"
						: isA ? _keyPairs.ToB(table,value)! : value;
				}
				else if(columnRule.Kind==ColumnKind.TextRemoved) {
					arrayComparable[i]=_regexNumber.Replace(value,x => _keyPairs.IsNewInAnyTable(isA,x.Value) || columnRule.Tables.Any(table => IsNewestAndRemoved(isA,table,x.Value)) ? "<number>" : x.Value);
				}
				else if(columnRule.Kind==ColumnKind.Text || columnRule.Kind==ColumnKind.Hl7 || columnRule.Kind==ColumnKind.X12) {
					arrayComparable[i]=_regexNumber.Replace(columnRule.Kind==ColumnKind.Hl7 ? Hl7WithoutItsTime(value)! : columnRule.Kind==ColumnKind.X12 ? X12WithoutItsTime(value)! : value,
						x => (columnRule.Tables.Count==0 ? _keyPairs.IsNewInAnyTable(isA,x.Value) : columnRule.Tables.Any(table => _keyPairs.IsNew(isA,table,x.Value))) ? "<number>" : x.Value);
				}
				else {
					arrayComparable[i]=value;
				}
			}
			return arrayComparable;
		}

		private bool IsWaiting(bool isA,Row row) {
			return GetComparable(isA,row).Any(x => x.StartsWith("<new ",StringComparison.Ordinal));
		}

		private string GetSignature(bool isA,Row row) {
			return string.Join("\u001f",GetComparable(isA,row));
		}

		private string Describe(Row row) {
			TableShape tableShape=GetShape(row.Table);
			string text=string.Join(", ",Enumerable.Range(0,row.Values.Length).Where(x => !IsEmpty(row.Values[x]) && !IsOwnKey(tableShape,x)).Select(x => tableShape.Columns[x]+"="+row.Values[x]));
			return text.Length>400 ? text.Substring(0,400)+"..." : text;
		}

		private TableShape GetShape(string table) {
			return _sideResultA.After[table].Shape;
		}

		private static readonly IComparer<string> _comparerKeys=System.Collections.Generic.Comparer<string>.Create((x,y) => x.Length!=y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x,y));

		private static List<Row> InOrder(IEnumerable<Row> rows) {
			return rows.OrderBy(x => x.Key,_comparerKeys).ToList();
		}
		#endregion A row as text

		#region Signals and what staff see
		///<summary>What other computers would hear, as a set: order and repeats do not count.</summary>
		private void CompareSignals() {
			TableShape tableShape=GetShape(TABLE_SIGNALS);
			int[] arrayPositions=Enumerable.Range(0,tableShape.Columns.Count).Where(x => !IsOwnKey(tableShape,x) && tableShape.Columns[x]!="SigDateTime").ToArray();
			SortedSet<string> GetSignals(bool isA) {
				return new SortedSet<string>((isA ? _sideResultA : _sideResultB).GetAdded(TABLE_SIGNALS).Select(x => {
					string[] arrayComparable=GetComparable(isA,x);
					return string.Join(", ",arrayPositions.Where(y => !IsEmpty(arrayComparable[y])).Select(y => tableShape.Columns[y]+"="+arrayComparable[y]));
				}),StringComparer.Ordinal);
			}
			SortedSet<string> setA=GetSignals(true);
			SortedSet<string> setB=GetSignals(false);
			_listDifferences.AddRange(setA.Where(x => !setB.Contains(x)).Select(x => new Difference(DifferenceKind.Signal,TABLE_SIGNALS,"","","",x,"")));
			_listDifferences.AddRange(setB.Where(x => !setA.Contains(x)).Select(x => new Difference(DifferenceKind.Signal,TABLE_SIGNALS,"","","","",x)));
		}

		private static readonly Regex _regexKeyInWords=new Regex(@"\{(\w+):(\d+)\}",RegexOptions.Compiled);

		///<summary>TrialContext.Say writes a key as {table:number}, so that it can be paired here.</summary>
		private void CompareSaid() {
			List<string> listA=_sideResultA.Said.Select(x => _regexKeyInWords.Replace(x,y => "{"+y.Groups[1].Value+":"+(_keyPairs.ToB(y.Groups[1].Value,y.Groups[2].Value)??"new")+"}")).ToList();
			for(int i=0;i<Math.Max(listA.Count,_sideResultB.Said.Count);i++) {
				string saidA=i<listA.Count ? listA[i] : "";
				string saidB=i<_sideResultB.Said.Count ? _sideResultB.Said[i] : "";
				if(!IsSameText(saidA,saidB,Array.Empty<string>())) {//a message may name new rows by their numbers
					_listDifferences.Add(new Difference(DifferenceKind.Said,"said",(i+1).ToString(CultureInfo.InvariantCulture),"","",saidA,saidB));
				}
			}
		}
		#endregion Signals and what staff see
	}
}
