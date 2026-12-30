// READS-TP (docs/port-notes/READS-TP.md, "Letters"): what a letter merge says of a patient, in one answer of the OpenPMS API (getLetterMergeData), for the chart letters and the Letter Merge window. The answer has facts; they are
// put into the same table as LetterMergesQueries.GetLetterMergeInfo makes from the database, value by value as the database has them, so whoever writes the letter does the same with either.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbLetterMerge=OpenPmsDentalBusiness.LetterMerge;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbReferral=OpenPmsDentalBusiness.Referral;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class LetterMergeReads {
		private const string REFERRAL="referral.";
		private static readonly string _operationId=ApiOperations.GetLetterMergeData.OperationId;
		private static readonly string[] _arrayTexts=new[] { "TPResponsPartyNameFL","TPResponsPartyAddress","TPResponsPartyCityStZip","SiteDescription","GradeSchool","CarrierName","CarrierAddress","CarrierAddress2","CarrierCityStZip",
			"SubscriberNameFL","SubscriberID","Guarantor","Race" };

		///<summary>Waits. One row, a column for each field of the letter, in its order. Throws ApiException.</summary>
		public static DataTable Get(long patNum,DbLetterMerge letterMerge) {
			return ToTable(SetupListCalls.GetSession().Send<JsonObject>(new ApiCall(ApiOperations.GetLetterMergeData) { PathValues=SetupListCalls.Path(nameof(DbLetterMerge.LetterMergeNum),letterMerge.LetterMergeNum),
				Query=new List<KeyValuePair<string,string>> { KeyValuePair.Create(nameof(DbPatient.PatNum),patNum.ToString(CultureInfo.InvariantCulture)) } }).Value!,letterMerge.Fields);
		}

		private static DataTable ToTable(JsonObject jsonObject,List<string> listFields) {
			Dictionary<string,JsonNode?> dictValues=new Dictionary<string,JsonNode?>(StringComparer.OrdinalIgnoreCase);
			foreach(JsonNode? jsonNode in jsonObject[nameof(LetterMergeData.Values)] as JsonArray??throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(LetterMergeData.Values))) {
				string? name=(jsonNode as JsonObject)?[nameof(LetterMergeValue.FieldName)]?.ToString();
				if(name==null || !jsonNode!.AsObject().ContainsKey(nameof(LetterMergeValue.Value))) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(LetterMergeData.Values));//missing is not empty
				}
				dictValues[name]=jsonNode[nameof(LetterMergeValue.Value)];
			}
			DataTable table=new DataTable();
			List<object> listRow=new List<object>();
			foreach(string field in listFields) {
				if(!dictValues.TryGetValue(field,out JsonNode? jsonNode)) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,field);//somebody changed the letter's fields a moment ago
				}
				object value;
				try {
					value=ToStored(field,jsonNode);
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is FormatException || ex is JsonException || ex is OverflowException) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,field);//the reason could quote the value
				}
				table.Columns.Add(GetFreeName(table,GetColumnName(field)),value is DBNull ? typeof(string) : value.GetType());
				listRow.Add(value);
			}
			table.Rows.Add(listRow.ToArray());
			return table;
		}

		///<summary>By which FormQuery.MakeReadable knows how to write it.</summary>
		private static string GetColumnName(string field) {
			return field=="Age" ? "BirthdateForAge" : field.StartsWith(REFERRAL,StringComparison.Ordinal) ? field.Substring(REFERRAL.Length) : field;
		}

		///<summary>The patient's and the referral's last name are both LName: the second is LName1, as the database's answer has it.</summary>
		private static string GetFreeName(DataTable table,string name) {
			string nameFree=name;
			for(int i=1;table.Columns.Contains(nameFree);i++) {
				nameFree=name+i.ToString(CultureInfo.InvariantCulture);
			}
			return nameFree;
		}

		///<summary>DBNull where there is no such record.</summary>
		private static object ToStored(string field,JsonNode? jsonNode) {
			if(_arrayTexts.Contains(field)) {
				return jsonNode==null ? (object)DBNull.Value : jsonNode.GetValue<string>();
			}
			switch(field) {
				case "NextAptNum":
					return jsonNode==null ? (object)DBNull.Value : jsonNode.GetValue<long>();
				case "Age":
					return ToDate(jsonNode)??DateTime.MinValue;
				case "DateOfLastSavedTP":
				case "DateRecallDue":
					return (object?)ToDate(jsonNode)??DBNull.Value;
				case "NextSchedAppt":
					return jsonNode==null ? (object)DBNull.Value : PracticeClock.FromApi(jsonNode.Deserialize<DateTimeOffset>());
			}
			bool isReferral=field.StartsWith(REFERRAL,StringComparison.Ordinal);
			string column=GetColumnName(field);
			ApiRowField apiRowField=(isReferral ? ApiRowTables.Get<DbReferral>() : ApiRowTables.Get<DbPatient>()).Fields.FirstOrDefault(x => string.Equals(x.Column.Name,column,StringComparison.OrdinalIgnoreCase))
				??throw new FormatException("column");
			ApiRowKind apiRowKind=apiRowField.Column.Kind;
			if(jsonNode==null) {
				if(isReferral) {
					return DBNull.Value;
				}
				return apiRowKind==ApiRowKind.Key ? (object)0L : apiRowKind==ApiRowKind.Date || apiRowKind==ApiRowKind.DateTime ? DateTime.MinValue : (object)DBNull.Value;
			}
			if(apiRowKind==ApiRowKind.Text) {
				return jsonNode.GetValue<string>();//as it is stored, not as a save would clean it
			}
			object? value=ApiRowValues.FromAnswer(apiRowField,new JsonObject { [apiRowField.Column.Name]=jsonNode.DeepClone() },_operationId);
			switch(value) {
				case null:
					return 0L;
				case bool isYes:
					return isYes ? 1L : 0L;
				case string name when apiRowKind==ApiRowKind.Enum:
					return apiRowField.Column.ApiRowEnum!.GetValue(name)??0L;
				default:
					return value;
			}
		}

		private static DateTime? ToDate(JsonNode? jsonNode) {
			return jsonNode==null ? (DateTime?)null : DateTime.ParseExact(jsonNode.GetValue<string>(),"yyyy-MM-dd",CultureInfo.InvariantCulture);
		}
	}
}
