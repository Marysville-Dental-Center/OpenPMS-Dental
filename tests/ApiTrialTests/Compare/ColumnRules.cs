// What the harness knows about a column: that it holds the time of the write, a random value, or the key of another table (docs/specs/api-trial.md, 4.2 and 4.3).
// From three places: the database's own "on update" columns; the table classes, which mark a column that gets the time of the insert and say "FK to table.Column"; and Columns.tsv
// for everything else.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness;

namespace ApiTrialTests {
	public enum ColumnKind {
		///<summary>Equal on both sides.</summary>
		Plain,
		///<summary>The time of the write, on that day or on the same other day on both sides (the next day of a reminder); or a time that both wrote in an action before.</summary>
		Time,
		///<summary>The time of the write less a while of at most an hour, which is the same on both sides ("a minute ago").</summary>
		TimeBefore,
		///<summary>A random value: set on both sides, and the same one wherever it is used.</summary>
		Random,
		///<summary>The key of a row of one of Tables: mostly one; several where the program itself writes keys of more than one.</summary>
		Reference,
		///<summary>A text in which numbers are keys of rows of Tables, or of any table when none is named.</summary>
		Text,
		///<summary>A Text whose record may have been made and removed within the action, with nothing else that names it: a number may also be the key of such a row of one of Tables,
		///newer than all that were there before.</summary>
		TextRemoved,
		///<summary>An HL7 message: its own time and control ID are left out, and numbers in it are keys of Tables.</summary>
		Hl7,
		///<summary>An X12 file: when it was made (ISA10, GS05, BHT05) is left out, and numbers in it are keys of Tables. Anything else in the column is compared as a Text.</summary>
		X12,
		///<summary>The name of a file that the side made up itself: set on both sides, with the same ending. FileComparer compares the file.</summary>
		FileName,
		///<summary>An encrypted signature: it belongs to its row on both sides, and what is in it is the same (Signatures).</summary>
		Signature,
	}

	public sealed class ColumnRule {
		public static readonly ColumnRule Plain=new ColumnRule(ColumnKind.Plain);
		public ColumnKind Kind { get; }
		public IReadOnlyList<string> Tables { get; }
		///<summary>"" or the column that decides whether this rule holds, and its value.</summary>
		public string ConditionColumn { get; }
		public string ConditionValue { get; }

		public ColumnRule(ColumnKind kind,IEnumerable<string>? tables=null,string conditionColumn="",string conditionValue="") {
			Kind=kind;
			Tables=(tables??Array.Empty<string>()).ToArray();
			ConditionColumn=conditionColumn;
			ConditionValue=conditionValue;
		}
	}

	public sealed class ColumnRules {
		private readonly Dictionary<string,List<ColumnRule>> _dictRules=new Dictionary<string,List<ColumnRule>>(StringComparer.OrdinalIgnoreCase);

		///<summary>The first rule added for a column whose condition holds is the one used, so Columns.tsv goes before the classes' comments.</summary>
		public void Add(string table,string column,ColumnRule columnRule) {
			string name=table+"."+column;
			if(!_dictRules.TryGetValue(name,out List<ColumnRule>? listRules)) {
				_dictRules[name]=listRules=new List<ColumnRule>();
			}
			listRules.Add(columnRule);
		}

		public IEnumerable<string> GetNames() {
			return _dictRules.Keys;
		}

		///<summary>Whether another row may hold the key of one of this table.</summary>
		public bool IsReferredTo(string table) {
			return _dictRules.Values.Any(x => x.Any(y => y.Kind==ColumnKind.Reference && y.Tables.Contains(table,StringComparer.OrdinalIgnoreCase)));
		}

		public ColumnRule Get(TableShape tableShape,int position,Row row) {
			if(!_dictRules.TryGetValue(tableShape.Name+"."+tableShape.Columns[position],out List<ColumnRule>? listRules)) {
				return ColumnRule.Plain;
			}
			return listRules.FirstOrDefault(x => x.ConditionColumn=="" || row.Values[tableShape.GetPosition(x.ConditionColumn)]==x.ConditionValue)??ColumnRule.Plain;
		}

		///<summary>The rows of Columns.tsv: table, column, kind, condition ("" or Column=Value), tables, why. Each must be of this database, unless it has only
		///some of the program's tables (isPart).</summary>
		public void AddFile(string path,IReadOnlyDictionary<string,TableShape> dictShapes,bool isPart=false) {
			foreach(string[] arrayFields in Tsv.Read(path,6)) {
				string[] arrayCondition=arrayFields[3]=="" ? new[] { "","" } : arrayFields[3].Split(new[] { '=' },2);
				string[] arrayTables=arrayFields[4].Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries);
				if(isPart && arrayTables.Prepend(arrayFields[0]).Any(x => !dictShapes.ContainsKey(x))) {
					continue;
				}
				ColumnKind columnKind=(ColumnKind)Enum.Parse(typeof(ColumnKind),arrayFields[2]);
				if(!dictShapes.TryGetValue(arrayFields[0],out TableShape? tableShape) || arrayTables.Any(x => !dictShapes.ContainsKey(x)) || ((columnKind==ColumnKind.Reference || columnKind==ColumnKind.TextRemoved) && arrayTables.Length==0)) {
					throw new FormatException(Path.GetFileName(path)+": "+string.Join(" ",arrayFields)+": no such table, or no table for a Reference or a TextRemoved.");
				}
				if(columnKind==ColumnKind.Signature && !Signatures.Tables.Contains(tableShape.Name)) {
					throw new FormatException(Path.GetFileName(path)+": "+string.Join(" ",arrayFields)+": Signatures.cs does not know how a signature of this table is opened.");
				}
				tableShape.GetPosition(arrayFields[1]);//throws for a column that is not there
				if(arrayCondition[0]!="") {
					tableShape.GetPosition(arrayCondition[0]);
				}
				Add(arrayFields[0],arrayFields[1],new ColumnRule(columnKind,arrayTables,arrayCondition[0],ToStored(arrayCondition[0],arrayCondition[1])));
			}
		}

		///<summary>A permission is written by its name in the file and is a number in the database.</summary>
		private static string ToStored(string column,string value) {
			return column=="PermType" ? ((int)(EnumPermType)Enum.Parse(typeof(EnumPermType),value)).ToString(System.Globalization.CultureInfo.InvariantCulture) : value;
		}

		private static readonly Regex _regexTableName=new Regex("TableName=\"(\\w+)\"",RegexOptions.Compiled);
		private static readonly Regex _regexClass=new Regex(@"^\s*public (?:sealed |partial )*class (\w+)\s*:\s*TableBase\b",RegexOptions.Compiled);
		///<summary>A column is a field, or a property with its field behind it (a column that the lists in memory may not know, ColumnField).</summary>
		private static readonly Regex _regexField=new Regex(@"^\s*public\s+(?!class\b|enum\b|struct\b|interface\b)[\w<>\.\?]+\s+(\w+)\s*(?:(?:=[^;]*)?;|\{)",RegexOptions.Compiled);
		private static readonly Regex _regexForeignKey=new Regex(@"\bFK(?:ey)?\s+to\s+(?:the\s+)?(\w+)(?:\.(\w+))?",RegexOptions.Compiled|RegexOptions.IgnoreCase);

		///<summary>A history's columns say "Copied from Appointment.": what the other class says of that field holds here too.</summary>
		private static readonly Regex _regexCopiedFrom=new Regex(@"\bCopied from (\w+)",RegexOptions.Compiled);
		///<summary>CrudSpecialColType: the generated writer inserts NOW(), or does so when no time is given.</summary>
		private static readonly Regex _regexTimeOfInsert=new Regex(@"SpecialType\s*=\s*CrudSpecialColType\.(?:DateTEntry|DateTEntryEditable)\b",RegexOptions.Compiled);

		///<summary>The references the table classes name in their comments, and their columns with the time of the insert. A comment that names several tables decides nothing
		///(Columns.tsv does), nor one that points to something else than a table's key (a procedure code's text).</summary>
		public void AddFromClasses(string folder,IReadOnlyDictionary<string,TableShape> dictShapes) {
			Dictionary<string,TableClass> dictClasses=new Dictionary<string,TableClass>(StringComparer.Ordinal);
			foreach(string path in Directory.GetFiles(folder,"*.cs",SearchOption.AllDirectories)) {
				ReadClasses(File.ReadAllLines(path),dictShapes,dictClasses);
			}
			foreach(TableClass tableClass in dictClasses.Values.Where(x => dictShapes.ContainsKey(x.Table))) {
				foreach((string column,ColumnRule? columnRule,string copiedFrom) in tableClass.Fields.Where(x => dictShapes[tableClass.Table].Columns.Contains(x.Column,StringComparer.OrdinalIgnoreCase))) {
					ColumnRule? columnRuleUsed=columnRule;
					if(columnRuleUsed==null && dictClasses.TryGetValue(copiedFrom,out TableClass? tableClassCopied)) {
						columnRuleUsed=dictShapes.TryGetValue(tableClassCopied.Table,out TableShape? tableShapeCopied) && tableShapeCopied.KeyPositions.Count==1
							&& string.Equals(tableShapeCopied.Columns[tableShapeCopied.KeyPositions[0]],column,StringComparison.OrdinalIgnoreCase)
								? new ColumnRule(ColumnKind.Reference,new[] { tableClassCopied.Table }) : tableClassCopied.Fields.FirstOrDefault(x => x.Column==column).Rule;
					}
					if(columnRuleUsed!=null) {
						Add(tableClass.Table,column,columnRuleUsed);
					}
				}
			}
		}

		private sealed class TableClass {
			public string Table="";
			///<summary>CopiedFrom: the class whose field of the same name this one is a copy of (an appointment's history), "" for none.</summary>
			public readonly List<(string Column,ColumnRule? Rule,string CopiedFrom)> Fields=new List<(string Column,ColumnRule? Rule,string CopiedFrom)>();
		}

		private static void ReadClasses(string[] arrayLines,IReadOnlyDictionary<string,TableShape> dictShapes,Dictionary<string,TableClass> dictClasses) {
			TableClass tableClass=new TableClass();
			string tableNamed="";
			string comment="";
			bool isTime=false;
			foreach(string line in arrayLines) {
				Match match=_regexTableName.Match(line);
				if(match.Success) {
					tableNamed=match.Groups[1].Value.ToLowerInvariant();
					continue;
				}
				match=_regexClass.Match(line);
				if(match.Success) {
					tableClass=new TableClass { Table=tableNamed=="" ? match.Groups[1].Value.ToLowerInvariant() : tableNamed };
					dictClasses[match.Groups[1].Value]=tableClass;
					tableNamed="";
					comment="";
					continue;
				}
				string text=line.Trim();
				if(text.StartsWith("//",StringComparison.Ordinal)) {
					text=text.TrimStart('/',' ');
					comment=_regexField.IsMatch(text) ? "" : comment+" "+text;//a column that was taken out: what was said of it is not said of the next one
					continue;
				}
				isTime|=_regexTimeOfInsert.IsMatch(line);
				match=_regexField.Match(line);
				if(!match.Success) {
					continue;//an attribute between the comment and the field
				}
				string[] arrayTables=GetTables(comment,dictShapes);
				tableClass.Fields.Add((match.Groups[1].Value,isTime ? new ColumnRule(ColumnKind.Time) : arrayTables.Length==1 ? new ColumnRule(ColumnKind.Reference,arrayTables) : null,
					_regexCopiedFrom.Match(comment).Groups[1].Value));
				comment="";
				isTime=false;
			}
		}

		private static string[] GetTables(string comment,IReadOnlyDictionary<string,TableShape> dictShapes) {
			return _regexForeignKey.Matches(comment).Cast<Match>().Where(x => dictShapes.TryGetValue(x.Groups[1].Value.ToLowerInvariant(),out TableShape? tableShape)
					&& tableShape.KeyPositions.Count==1
					&& (!x.Groups[2].Success || string.Equals(tableShape.Columns[tableShape.KeyPositions[0]],x.Groups[2].Value,StringComparison.OrdinalIgnoreCase)))
				.Select(x => x.Groups[1].Value.ToLowerInvariant()).Distinct().ToArray();
		}
	}
}
