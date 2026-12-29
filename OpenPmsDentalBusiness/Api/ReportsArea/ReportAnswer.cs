// API-READS, piece RD-8 (docs/specs/api-reads.md, section 3.4; docs/port-notes/READS-REPORTS.md): a report as runReport answers it, with all its rows: tables of typed values, and the sums, which are the
// service's. Nothing here adds up.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ReportsArea {
	///<summary>A report that has run. Immutable.</summary>
	public sealed class ReportAnswer {
		private readonly Dictionary<string,decimal> _dictTotals;
		private readonly HashSet<string> _hashSetNotes;

		///<summary>Throws ApiException for an answer that cannot be used: a value that is not of its column's kind, rows that are missing, groups that are not those of the rows.</summary>
		public ReportAnswer(ReportRun reportRun) {
			Report=reportRun.Report;
			Used=reportRun.Used;
			DateTimeAsOf=PracticeClock.FromApi(reportRun.DateTimeAsOf);
			Tables=reportRun.Tables.Select(x => new ReportAnswerTable(x)).ToList();
			_dictTotals=reportRun.Totals.GroupBy(x => x.Key).ToDictionary(x => x.Key,x => x.First().Value,StringComparer.Ordinal);
			_hashSetNotes=new HashSet<string>(reportRun.Notes,StringComparer.Ordinal);
		}

		public string Report { get; }
		///<summary>What was asked, as the service took it: for the titles.</summary>
		public ReportUsed Used { get; }
		///<summary>When the rows were read, on the practice's clock. MinValue when the answer does not say.</summary>
		public DateTime DateTimeAsOf { get; }
		public IReadOnlyList<ReportAnswerTable> Tables { get; }

		///<summary>Null when the answer has none of this name: some come only with a choice.</summary>
		public ReportAnswerTable? FindTable(string key) {
			return Tables.FirstOrDefault(x => x.Key==key);
		}

		///<summary>Throws ApiException when the answer has none.</summary>
		public ReportAnswerTable GetTable(string key) {
			return FindTable(key)??throw MakeInvalid("the table "+key);
		}

		///<summary>A sum over several tables. Throws ApiException when the answer has none of this name.</summary>
		public decimal GetTotal(string key) {
			return _dictTotals.TryGetValue(key,out decimal total) ? total : throw MakeInvalid("the total "+key);
		}

		public bool HasNote(string code) {
			return _hashSetNotes.Contains(code);
		}

		///<summary>"12/28/2026 9:12 AM", and that it is from a copy when it is. "" when the answer does not say.</summary>
		public string GetAsOfText() {
			if(DateTimeAsOf.Year<1880) {
				return "";
			}
			string text=DateTimeAsOf.ToShortDateString()+" "+DateTimeAsOf.ToShortTimeString();
			return Used.IsCopy ? text+" "+Lans.g("ReportAnswer","(from a copy of the database, which can be some seconds behind)") : text;
		}

		///<summary>For a window that finds something missing that it needs.</summary>
		public static ApiException MakeInvalid(string what) {
			return ApiRowValues.MakeInvalidAnswer(ApiOperations.RunReport.OperationId,what);
		}
	}

	///<summary>One table with all its rows. Immutable.</summary>
	public sealed class ReportAnswerTable {
		private readonly Dictionary<string,int> _dictIndexes=new Dictionary<string,int>(StringComparer.Ordinal);
		private readonly Dictionary<string,decimal> _dictSums;
		private readonly Dictionary<string,Dictionary<string,decimal>> _dictSumsOfGroups=new Dictionary<string,Dictionary<string,decimal>>(StringComparer.Ordinal);

		internal ReportAnswerTable(ReportTable reportTable) {
			Key=reportTable.Key;
			Columns=reportTable.Columns;
			GroupBy=reportTable.GroupBy??"";
			_dictSums=reportTable.Sums??throw ReportAnswer.MakeInvalid("the sums of "+Key);
			for(int i=0;i<Columns.Count;i++) {
				if(!_dictIndexes.TryAdd(Columns[i].Key,i)) {
					throw ReportAnswer.MakeInvalid(Key+"."+Columns[i].Key);
				}
			}
			if(reportTable.Rows.Count!=reportTable.Count) {
				throw ReportAnswer.MakeInvalid("the number of rows of "+Key);
			}
			Rows=reportTable.Rows.Select(x => new ReportAnswerRow(this,x)).ToList();
			if(GroupBy!="") {
				ReadGroups(reportTable.Groups);
			}
		}

		public string Key { get; }
		public IReadOnlyList<ReportColumn> Columns { get; }
		public IReadOnlyList<ReportAnswerRow> Rows { get; }
		///<summary>The column by whose value the rows are cut into groups; "" for none. The rows of a group stand together.</summary>
		public string GroupBy { get; }

		public bool HasColumn(string keyColumn) {
			return _dictIndexes.ContainsKey(keyColumn);
		}

		///<summary>Throws ApiException when the table has none.</summary>
		public ReportColumn GetColumn(string keyColumn) {
			return Columns[GetIndex(keyColumn)];
		}

		internal int GetIndex(string keyColumn) {
			return _dictIndexes.TryGetValue(keyColumn,out int index) ? index : throw ReportAnswer.MakeInvalid("the column "+Key+"."+keyColumn);
		}

		///<summary>Of all rows. Throws ApiException when the column has no sum.</summary>
		public decimal GetSum(string keyColumn) {
			return _dictSums.TryGetValue(keyColumn,out decimal sum) ? sum : throw ReportAnswer.MakeInvalid("the sum of "+Key+"."+keyColumn);
		}

		///<summary>Of one group, by ReportAnswerRow.GetGroupText of its rows.</summary>
		public decimal GetSumOfGroup(string textGroup,string keyColumn) {
			return _dictSumsOfGroups.TryGetValue(textGroup,out Dictionary<string,decimal>? dictSums) && dictSums.TryGetValue(keyColumn,out decimal sum) ? sum
				: throw ReportAnswer.MakeInvalid("the sum of a group of "+Key+"."+keyColumn);
		}

		///<summary>Checked here, once: each group is one run of rows, as many as it says. What prints them then finds every sum.</summary>
		private void ReadGroups(List<ReportGroup> listReportGroups) {
			ReportColumn reportColumn=GetColumn(GroupBy);
			int row=0;
			foreach(ReportGroup reportGroup in listReportGroups) {
				string text=ReportAnswerRow.ToGroupText(ReportAnswerRow.Read(Key,reportColumn,reportGroup.Value),reportColumn);
				if(reportGroup.Sums==null || !_dictSumsOfGroups.TryAdd(text,reportGroup.Sums) || _dictSums.Keys.Any(x => !reportGroup.Sums.ContainsKey(x))) {
					throw ReportAnswer.MakeInvalid("the groups of "+Key);
				}
				for(int i=0;i<reportGroup.Count;i++,row++) {
					if(row>=Rows.Count || Rows[row].GetGroupText()!=text) {
						throw ReportAnswer.MakeInvalid("the groups of "+Key);
					}
				}
			}
			if(row!=Rows.Count) {
				throw ReportAnswer.MakeInvalid("the groups of "+Key);
			}
		}
	}

	///<summary>One row. Its values are facts: the program writes the words for a provider, a clinic or a definition. Null is "", 0, MinValue or false, as in a record of the program; IsNull tells them apart.
	///Asking for a column that is not there throws ApiException.</summary>
	public sealed class ReportAnswerRow {
		private readonly ReportAnswerTable _reportAnswerTable;
		private readonly object?[] _arrayValues;

		internal ReportAnswerRow(ReportAnswerTable reportAnswerTable,List<JsonElement> listValues) {
			_reportAnswerTable=reportAnswerTable;
			if(listValues.Count!=reportAnswerTable.Columns.Count) {
				throw ReportAnswer.MakeInvalid("a row of "+reportAnswerTable.Key);
			}
			_arrayValues=new object?[listValues.Count];
			for(int i=0;i<listValues.Count;i++) {
				ReportColumn reportColumn=reportAnswerTable.Columns[i];
				_arrayValues[i]=reportColumn.IsList ? ReadList(reportAnswerTable.Key,reportColumn,listValues[i]) : Read(reportAnswerTable.Key,reportColumn,listValues[i]);
			}
		}

		///<summary>string, DateTime, TimeSpan, decimal (Money, Number, Percent), long (Count, Age and every number of a record), bool, a list of these, or null.</summary>
		public object? GetValue(string keyColumn) {
			return _arrayValues[_reportAnswerTable.GetIndex(keyColumn)];
		}

		public bool IsNull(string keyColumn) {
			return GetValue(keyColumn)==null;
		}

		public string GetText(string keyColumn) {
			return GetValue(keyColumn) is object value ? Get<string>(keyColumn,value) : "";
		}

		public long GetNum(string keyColumn) {
			return GetValue(keyColumn) is object value ? Get<long>(keyColumn,value) : 0;
		}

		public decimal GetMoney(string keyColumn) {
			return GetValue(keyColumn) is object value ? Get<decimal>(keyColumn,value) : 0;
		}

		public DateTime GetDate(string keyColumn) {
			return GetValue(keyColumn) is object value ? Get<DateTime>(keyColumn,value) : DateTime.MinValue;
		}

		public bool GetYesNo(string keyColumn) {
			return GetValue(keyColumn) is object value && Get<bool>(keyColumn,value);
		}

		///<summary>Of a column that has a list in each row: the numbers of its records.</summary>
		public List<long> GetNums(string keyColumn) {
			return GetValue(keyColumn) is object value ? Get<List<object>>(keyColumn,value).Select(x => Get<long>(keyColumn,x)).ToList() : new List<long>();
		}

		///<summary>Of a column that has a list in each row: its texts.</summary>
		public List<string> GetTexts(string keyColumn) {
			return GetValue(keyColumn) is object value ? Get<List<object>>(keyColumn,value).Select(x => Get<string>(keyColumn,x)).ToList() : new List<string>();
		}

		private T Get<T>(string keyColumn,object value) {
			return value is T valueT ? valueT : throw ReportAnswer.MakeInvalid(_reportAnswerTable.Key+"."+keyColumn);
		}

		///<summary>The value of the column that the table is grouped by, as text; the number 0 for no record.</summary>
		public string GetGroupText() {
			return ToGroupText(GetValue(_reportAnswerTable.GroupBy),_reportAnswerTable.GetColumn(_reportAnswerTable.GroupBy));
		}

		internal static string ToGroupText(object? value,ReportColumn reportColumn) {
			switch(value) {
				case null:
					return IsRecord(reportColumn.Kind) ? "0" : "";
				case DateTime dateTime:
					return dateTime.ToShortDateString();//as PIn.Date reads it again
				default:
					return Convert.ToString(value,CultureInfo.InvariantCulture)??"";
			}
		}

		///<summary>What stands for a value that is hidden from the user.</summary>
		public static string GetMask(ReportColumn reportColumn) {
			return reportColumn.Kind=="Date" ? Patients.GetBirthdateMask() : "xxxxx";
		}

		///<summary>Not one of the plain kinds that the specification names (ReportColumnKind).</summary>
		private static bool IsRecord(string kind) {
			return !new[] { "Text","Date","DateTime","Time","Money","Number","Percent","Count","Age","YesNo" }.Contains(kind);
		}

		private static List<object> ReadList(string keyTable,ReportColumn reportColumn,JsonElement jsonElement) {
			if(jsonElement.ValueKind!=JsonValueKind.Array) {
				throw ReportAnswer.MakeInvalid(keyTable+"."+reportColumn.Key);
			}
			return jsonElement.EnumerateArray().Select(x => Read(keyTable,reportColumn,x)??throw ReportAnswer.MakeInvalid(keyTable+"."+reportColumn.Key)).ToList();
		}

		internal static object? Read(string keyTable,ReportColumn reportColumn,JsonElement jsonElement) {
			if(jsonElement.ValueKind==JsonValueKind.Null) {
				return null;
			}
			try {
				switch(reportColumn.Kind) {
					case "Text":
						return ReadText(jsonElement);
					case "Date":
						return DateTime.ParseExact(ReadText(jsonElement),"yyyy-MM-dd",CultureInfo.InvariantCulture);
					case "DateTime":
						return PracticeClock.FromApi(jsonElement.GetDateTimeOffset());
					case "Time":
						return TimeSpan.ParseExact(ReadText(jsonElement),@"hh\:mm\:ss",CultureInfo.InvariantCulture);
					case "Money":
					case "Number":
					case "Percent":
						return jsonElement.GetDecimal();
					case "Count":
					case "Age":
						return jsonElement.GetInt64();
					case "YesNo":
						return jsonElement.GetBoolean();
					default:
						//The number of a record. A kind that this program does not know can have anything, and is a text then.
						return jsonElement.ValueKind==JsonValueKind.Number && jsonElement.TryGetInt64(out long number) ? (object)number
							: jsonElement.ValueKind==JsonValueKind.String ? ReadText(jsonElement) : jsonElement.GetRawText();
				}
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is FormatException || ex is OverflowException) {
				throw ReportAnswer.MakeInvalid(keyTable+"."+reportColumn.Key);//without the reason, which could quote the value
			}
		}

		private static string ReadText(JsonElement jsonElement) {
			return jsonElement.GetString()??"";
		}
	}
}
