// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md, section 10): the raw reports, whose columns and conditions staff choose. The conditions as the service asks for them, and its answer as the table that the
// query gives: the same columns with the same values, so that the windows that show it (human-readable or raw), print it and export it stay as they are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ReportsArea {
	///<summary>One condition (ReportCondition of the specification). Several values: one of them, or with NotEquals none of them.</summary>
	public sealed class RawReportCondition {
		public string Field { get; set; }="";
		public string Compare { get; set; }="";
		public List<object> Values { get; set; }=new List<object>();
	}

	public enum RawFieldKind {
		Text,
		Number,
		Date,
		///<summary>One of a list: a status, a provider, yes or no.</summary>
		Choice,
	}

	///<summary>The conditions behind the rows that a window lists: a row for each value, as RawReportConditions.GetRows makes them.</summary>
	public sealed class RawReportWhere {
		private readonly List<(RawReportCondition rawReportCondition,object value)> _listRows=new List<(RawReportCondition,object)>();

		///<summary>comparison: as the window lists it. False when the field cannot be compared so; nothing is added then.</summary>
		public bool TryAdd(string field,RawFieldKind rawFieldKind,string comparison,IEnumerable<object> values) {
			string compare=GetCompare(rawFieldKind,comparison);
			if(compare=="") {
				return false;
			}
			RawReportCondition rawReportCondition=new RawReportCondition { Field=field,Compare=compare };
			foreach(object value in values) {
				rawReportCondition.Values.Add(value);
				_listRows.Add((rawReportCondition,value));
			}
			return true;
		}

		private static string GetCompare(RawFieldKind rawFieldKind,string comparison) {
			switch(comparison) {
				case "LIKE":
					return rawFieldKind==RawFieldKind.Text ? "Contains" : rawFieldKind==RawFieldKind.Number ? "" : "Equals";
				case "=":
					return "Equals";
				case "<>":
					return "NotEquals";
			}
			if(rawFieldKind==RawFieldKind.Choice) {
				return "";
			}
			return comparison switch { ">" => "After","<" => "Before",">=" => "From","<=" => "To",_ => "" };
		}

		public void Remove(IEnumerable<int> places) {
			foreach(int place in places.Distinct().OrderByDescending(x => x)) {
				(RawReportCondition rawReportCondition,object value)=_listRows[place];
				rawReportCondition.Values.Remove(value);
				_listRows.RemoveAt(place);
			}
		}

		///<summary>Null without any: the option is left out then.</summary>
		public List<RawReportCondition>? GetConditions() {
			List<RawReportCondition> listConditions=_listRows.Select(x => x.rawReportCondition).Distinct().ToList();
			return listConditions.Count==0 ? null : listConditions;
		}
	}

	public static class RawReports {
		///<summary>As many rows of a list as one run takes (RecallNums, AptNums).</summary>
		public const int NUMS_MAX=1000;

		///<summary>By the column's key: the names of the specification as the numbers of the database.</summary>
		private static readonly Dictionary<string,Func<string,string,long>> _dictEnumerations=new Dictionary<string,Func<string,string,long>>(StringComparer.Ordinal) {
			["PatStatus"]=ToNumber<PatientStatus>,
			["Gender"]=ToNumber<PatientGender>,
			["Position"]=ToNumber<PatientPosition>,
			["GradeLevel"]=ToNumber<PatientGrade>,
			["Urgency"]=ToNumber<TreatmentUrgency>,
			["PriRelationship"]=ToNumber<Relat>,
			["SecRelationship"]=ToNumber<Relat>,
			["PlaceService"]=ToNumber<PlaceOfService>,
			["RaceOld"]=ToNumber<PatientRaceOld>,
			["HasCaries"]=ToNumber<YN>,
			["EarlyChildCaries"]=ToNumber<YN>,
			["CariesExperience"]=ToNumber<YN>,
			["ExistingSealants"]=ToNumber<YN>,
			["NeedsSealants"]=ToNumber<YN>,
			["MissingAllTeeth"]=ToNumber<YN>,
		};
		///<summary>Worked out by the query, which has NULL for none. A date of the database without a value is 0001-01-01.</summary>
		private static readonly HashSet<string> _hashSetNullDates=new HashSet<string>(StringComparer.Ordinal) { "FirstCompleteProc","LastCompleteProc" };

		private static long ToNumber<T>(string name,string field) where T:struct,Enum {
			return Convert.ToInt64(SetupListCalls.ToEnum<T>(name,ApiOperations.RunReport.OperationId,field),CultureInfo.InvariantCulture);
		}

		///<summary>columns: the name of each column of the query, and where its value is in the answer.</summary>
		public static DataTable MakeTable(ReportAnswerTable reportAnswerTable,IEnumerable<(string name,string key)> columns) {
			List<(string name,string key)> listColumns=columns.ToList();
			DataTable table=new DataTable();
			foreach((string name,string key) in listColumns) {
				table.Columns.Add(name,GetDataType(reportAnswerTable.GetColumn(key)));
			}
			foreach(ReportAnswerRow reportAnswerRow in reportAnswerTable.Rows) {
				table.Rows.Add(listColumns.Select(x => GetValue(reportAnswerRow,reportAnswerTable.GetColumn(x.key))).ToArray());
			}
			return table;
		}

		private static Type GetDataType(ReportColumn reportColumn) {
			if(reportColumn.IsMasked) {
				return typeof(string);
			}
			switch(reportColumn.Kind) {
				case "Text":
					return _dictEnumerations.ContainsKey(reportColumn.Key) ? typeof(long) : typeof(string);
				case "Date":
				case "DateTime":
					return typeof(DateTime);
				case "Money":
					return typeof(double);
				default:
					return typeof(long);
			}
		}

		private static object GetValue(ReportAnswerRow reportAnswerRow,ReportColumn reportColumn) {
			if(reportColumn.IsMasked) {
				return ReportAnswerRow.GetMask(reportColumn);
			}
			string key=reportColumn.Key;
			switch(reportColumn.Kind) {
				case "Text":
					if(!_dictEnumerations.TryGetValue(key,out Func<string,string,long>? funcToNumber)) {
						return reportAnswerRow.GetText(key);
					}
					return reportAnswerRow.IsNull(key) ? DBNull.Value : (object)funcToNumber(reportAnswerRow.GetText(key),key);
				case "Date":
				case "DateTime":
					return reportAnswerRow.IsNull(key) && _hashSetNullDates.Contains(key) ? DBNull.Value : (object)reportAnswerRow.GetDate(key);
				case "Money":
					return (double)reportAnswerRow.GetMoney(key);
				case "Number":
					return (long)reportAnswerRow.GetMoney(key);
				case "YesNo":
					return reportAnswerRow.GetYesNo(key) ? 1L : 0L;
				default:
					return reportAnswerRow.GetNum(key);
			}
		}

		///<summary>The columns of patients that the query windows show as names, and where the answer has these.</summary>
		public static IReadOnlyList<(string numKey,string nameKey)> PatientNameKeys { get; }=new[] { ("PatNum","PatientFullName"),("Guarantor","GuarantorFullName") };

		///<summary>The names of the patients of the rows, as the query window writes them, so that it need not read them.</summary>
		public static Dictionary<long,string> GetPatientNames(ReportAnswerTable reportAnswerTable) {
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			foreach((string numKey,string nameKey) in PatientNameKeys) {
				if(!reportAnswerTable.HasColumn(numKey) || !reportAnswerTable.HasColumn(nameKey)) {
					continue;
				}
				foreach(ReportAnswerRow reportAnswerRow in reportAnswerTable.Rows) {
					if(!reportAnswerRow.IsNull(numKey) && !reportAnswerRow.IsNull(nameKey)) {
						dictNames[reportAnswerRow.GetNum(numKey)]=reportAnswerRow.GetText(nameKey);
					}
				}
			}
			return dictNames;
		}
	}
}
