// A settings form built from a settings schema's field table (Generated/ApiModels.g.cs, ApiSchemaFields): one row per field with its label, value,
// unit, default and limits, the changes the user makes checked against the schema, and the changed fields only for the save. Fields the table does
// not have (a newer server) are rows too, read-only, never sent. Package API-1 (docs/specs/openpms-api-mode.md, 3.8); the Workflow window's and the
// practice settings' sections (3.7, 3.10) can use it as well. No window, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api {
	///<summary>How a settings row is edited.</summary>
	public enum ApiSettingKind {
		///<summary>A duration-hms string, shown and typed as h:mm:ss.</summary>
		Duration,
		///<summary>An integer, with the schema's minimum and maximum.</summary>
		Integer,
		///<summary>A check box.</summary>
		Boolean,
		///<summary>An integer whose name ends in UserNum: one of the practice's users (none when null is allowed).</summary>
		User,
		///<summary>A plain string.</summary>
		Text,
		///<summary>CRM-1b (API-SET's Communication section): a list of strings, typed one per line (the practice's lead sources, the users left out).
		///</summary>
		TextList,
		///<summary>Shown only: a field the table does not have, or one of a type the form does not edit (an array, an object).</summary>
		ReadOnly,
	}

	///<summary>One row of a settings form.</summary>
	public sealed class ApiSettingRow {
		public string Name { get; }
		public string Label { get; }
		public ApiSettingKind Kind { get; }
		///<summary>The unit or format shown after the value ("h:mm:ss"), or "".</summary>
		public string Unit { get; }
		///<summary>The schema's default as the row shows it ("0:20:00", "5", "On"), or "".</summary>
		public string DefaultText { get; }
		public decimal? Minimum { get; }
		public decimal? Maximum { get; }
		public bool IsNullable { get; }
		///<summary>Whether the field is one the table does not have (a newer server's).</summary>
		public bool IsUnknown { get; }
		///<summary>The value as the row shows it: h:mm:ss for a duration, digits for an integer and a user ("" for none), "true" or "false" for a
		///boolean, the text, or the JSON of a read-only row.</summary>
		public string ValueText { get; internal set; }
		internal string OriginalJson { get; }
		internal JsonNode? Value { get; set; }

		internal ApiSettingRow(string name,string label,ApiSettingKind kind,string unit,string defaultText,decimal? minimum,decimal? maximum,bool isNullable,
			bool isUnknown,JsonNode? value)
		{
			Name=name;
			Label=label;
			Kind=kind;
			Unit=unit;
			DefaultText=defaultText;
			Minimum=minimum;
			Maximum=maximum;
			IsNullable=isNullable;
			IsUnknown=isUnknown;
			Value=value;
			OriginalJson=value?.ToJsonString()??"null";
			ValueText="";
		}

		public bool IsReadOnly {
			get {
				return Kind==ApiSettingKind.ReadOnly;
			}
		}

		public bool IsChanged {
			get {
				return (Value?.ToJsonString()??"null")!=OriginalJson;
			}
		}
	}

	///<summary>The settings form of one settings answer: rows from the field table, edits checked against it, the changes for the save.</summary>
	public sealed class ApiSettingsEditor {
		///<summary>The longest value a read-only row shows.</summary>
		public const int MaxShownLength=200;
		private static readonly Regex _regexDuration=new Regex(@"^(\d{1,3}):([0-5]\d):([0-5]\d)$",RegexOptions.CultureInvariant);
		private readonly List<ApiSettingRow> _listRows=new List<ApiSettingRow>();

		public IReadOnlyList<ApiSettingRow> Rows {
			get {
				return _listRows;
			}
		}

		///<summary>listApiFields is the schema's field table; jsonObjectValues the settings as the API answered (fields it left out are no value).
		///</summary>
		public ApiSettingsEditor(IReadOnlyList<ApiField> listApiFields,JsonObject jsonObjectValues) {
			HashSet<string> hashSetKnown=new HashSet<string>(StringComparer.Ordinal);
			foreach(ApiField apiField in listApiFields) {
				hashSetKnown.Add(apiField.Name);
				jsonObjectValues.TryGetPropertyValue(apiField.Name,out JsonNode? jsonNode);
				ApiSettingKind kind=GetKind(apiField);
				ApiSettingRow apiSettingRow=new ApiSettingRow(apiField.Name,GetLabel(apiField.Name,kind),kind,kind==ApiSettingKind.Duration ? "h:mm:ss" : "",
					GetDefaultText(apiField,kind),apiField.Minimum,apiField.Maximum,apiField.IsNullable,false,jsonNode?.DeepClone());
				apiSettingRow.ValueText=GetText(kind,jsonNode);
				_listRows.Add(apiSettingRow);
			}
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectValues.OrderBy(x => x.Key,StringComparer.Ordinal)) {
				if(hashSetKnown.Contains(keyValuePair.Key)) {
					continue;
				}
				string name=ApiTransport.CleanText(keyValuePair.Key,100);
				ApiSettingRow apiSettingRow=new ApiSettingRow(name,name,ApiSettingKind.ReadOnly,"","",null,null,true,true,keyValuePair.Value?.DeepClone());
				apiSettingRow.ValueText=GetText(ApiSettingKind.ReadOnly,keyValuePair.Value);
				_listRows.Add(apiSettingRow);
			}
		}

		///<summary>CRM-1b: the communication settings' form (Setup > OpenPMS API > Practice settings, its Communication section; openpms-api-mode.md
		///3.10, crm.md 12.15 answer 5): CommSettings' field table and the answer. DateTimeModified is read-only.</summary>
		public static ApiSettingsEditor ForComm(CommSettings commSettings) {
			JsonObject jsonObject=(JsonObject)JsonSerializer.SerializeToNode(commSettings,ApiJson.Options)!;
			return new ApiSettingsEditor(ApiSchemaFields.CommSettings,jsonObject);
		}

		///<summary>The front desk settings' form: FrontdeskSettings' field table and the answer, its unknown fields included (ExtensionData).</summary>
		public static ApiSettingsEditor ForFrontDesk(FrontdeskSettings frontdeskSettings) {
			JsonObject jsonObject=(JsonObject)JsonSerializer.SerializeToNode(frontdeskSettings,ApiJson.Options)!;
			return new ApiSettingsEditor(ApiSchemaFields.FrontdeskSettings,jsonObject);
		}

		public ApiSettingRow GetRow(string name) {
			return _listRows.First(x => x.Name==name);
		}

		public bool HasChanges {
			get {
				return _listRows.Any(x => !x.IsReadOnly && x.IsChanged);
			}
		}

		public static ApiSettingKind GetKind(ApiField apiField) {
			switch(apiField.Type) {
				case "string":
					if(apiField.Format=="duration-hms") {
						return ApiSettingKind.Duration;
					}
					return apiField.Format=="" && apiField.Values.Count==0 ? ApiSettingKind.Text : ApiSettingKind.ReadOnly;
				case "array":
					return ApiSettingKind.TextList;
				case "integer":
					return apiField.Name.EndsWith("UserNum",StringComparison.Ordinal) ? ApiSettingKind.User : ApiSettingKind.Integer;
				case "boolean":
					return ApiSettingKind.Boolean;
				default:
					return ApiSettingKind.ReadOnly;
			}
		}

		///<summary>The label from the field's name: its words, the first capitalised ("PracticePinFailureAlert" is "Practice PIN failure alert"); a
		///user field without its "UserNum" ("DevicesActAsUserNum" is "Devices act as user").</summary>
		public static string GetLabel(string name,ApiSettingKind kind) {
			string nameShown=kind==ApiSettingKind.User && name.EndsWith("Num",StringComparison.Ordinal) ? name.Substring(0,name.Length-3) : name;
			List<string> listWords=new List<string>();
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<nameShown.Length;i++) {
				char c=nameShown[i];
				bool isWordStart=i>0 && char.IsUpper(c) && (!char.IsUpper(nameShown[i-1]) || (i+1<nameShown.Length && char.IsLower(nameShown[i+1])));
				if(isWordStart && stringBuilder.Length>0) {
					listWords.Add(stringBuilder.ToString());
					stringBuilder.Clear();
				}
				stringBuilder.Append(c);
			}
			if(stringBuilder.Length>0) {
				listWords.Add(stringBuilder.ToString());
			}
			for(int i=0;i<listWords.Count;i++) {
				string word=listWords[i];
				if(word=="Pin" || word=="Pins") {
					listWords[i]=word.ToUpperInvariant().Replace("PINS","PINs");
					continue;
				}
				if(i>0 && word.Length>1 && word.Skip(1).All(char.IsLower)) {
					listWords[i]=word.ToLowerInvariant();
				}
			}
			return string.Join(" ",listWords);
		}

		private static string GetDefaultText(ApiField apiField,ApiSettingKind kind) {
			if(apiField.DefaultJson=="") {
				return "";
			}
			JsonNode? jsonNode;
			try {
				jsonNode=JsonNode.Parse(apiField.DefaultJson);
			}
			catch(JsonException) {
				return "";
			}
			if(kind==ApiSettingKind.Boolean) {
				return GetText(kind,jsonNode)=="true" ? "On" : "Off";
			}
			return GetText(kind,jsonNode);
		}

		///<summary>A value as a row shows it.</summary>
		private static string GetText(ApiSettingKind kind,JsonNode? jsonNode) {
			if(jsonNode==null) {
				return "";
			}
			try {
				switch(kind) {
					case ApiSettingKind.Duration:
						string text=jsonNode.GetValue<string>();
						Match match=_regexDuration.Match(text);
						if(!match.Success) {
							return ApiTransport.CleanText(text,20);
						}
						return int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)+":"+match.Groups[2].Value
							+":"+match.Groups[3].Value;
					case ApiSettingKind.Integer:
					case ApiSettingKind.User:
						return jsonNode.GetValue<long>().ToString(CultureInfo.InvariantCulture);
					case ApiSettingKind.Boolean:
						return jsonNode.GetValue<bool>() ? "true" : "false";
					case ApiSettingKind.Text:
						return ApiTransport.CleanText(jsonNode.GetValue<string>(),MaxShownLength);
					case ApiSettingKind.TextList:
						return ApiTransport.CleanText(string.Join(", ",GetItems(jsonNode)),MaxShownLength);
				}
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is FormatException) {
				//Not of the schema's type: shown as it came.
			}
			return ApiTransport.CleanText(jsonNode.ToJsonString(),MaxShownLength);
		}

		///<summary>Sets a row's value from what the user typed or picked; returns "" or the problem (and keeps the old value). A duration is h:mm:ss
		///(stored as HH:MM:SS), an integer within the schema's limits, a user a UserNum ("" for none where null is allowed), a boolean "true" or
		///"false".</summary>
		public string SetValue(string name,string text) {
			ApiSettingRow apiSettingRow=GetRow(name);
			text=(text??"").Trim();
			JsonNode? jsonNode;
			switch(apiSettingRow.Kind) {
				case ApiSettingKind.Duration: {
					Match match=_regexDuration.Match(text);
					if(!match.Success) {
						return apiSettingRow.Label+": type a time as h:mm:ss, for example 0:20:00.";
					}
					int hours=int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
					string json=hours.ToString("00",CultureInfo.InvariantCulture)+":"+match.Groups[2].Value+":"+match.Groups[3].Value;
					jsonNode=JsonValue.Create(json);
					break;
				}
				case ApiSettingKind.Integer:
				case ApiSettingKind.User: {
					if(text=="") {
						if(!apiSettingRow.IsNullable) {
							return apiSettingRow.Label+": a number is needed.";
						}
						jsonNode=null;
						break;
					}
					if(!long.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out long value)) {
						return apiSettingRow.Label+": type a whole number.";
					}
					if(apiSettingRow.Minimum!=null && value<apiSettingRow.Minimum.Value) {
						return apiSettingRow.Label+": at least "+apiSettingRow.Minimum.Value.ToString("0",CultureInfo.CurrentCulture)+".";
					}
					if(apiSettingRow.Maximum!=null && value>apiSettingRow.Maximum.Value) {
						return apiSettingRow.Label+": at most "+apiSettingRow.Maximum.Value.ToString("0",CultureInfo.CurrentCulture)+".";
					}
					jsonNode=JsonValue.Create(value);
					break;
				}
				case ApiSettingKind.Boolean:
					if(text!="true" && text!="false") {
						return apiSettingRow.Label+": on or off.";
					}
					jsonNode=JsonValue.Create(text=="true");
					break;
				case ApiSettingKind.Text:
					jsonNode=text=="" && apiSettingRow.IsNullable ? null : JsonValue.Create(text);
					break;
				case ApiSettingKind.TextList: {
					//One item per line; empty lines dropped; each once (without regard to case); the API checks the lengths and the count again.
					List<string> listItems=text.Split('\n').Select(x => x.Trim()).Where(x => x!="").ToList();
					if(listItems.Any(x => x.Any(char.IsControl))) {
						return apiSettingRow.Label+": a line has a character that is not allowed.";
					}
					string? duplicate=listItems.GroupBy(x => x,StringComparer.OrdinalIgnoreCase).Where(x => x.Count()>1).Select(x => x.Key).FirstOrDefault();
					if(duplicate!=null) {
						return apiSettingRow.Label+": "+duplicate+" is listed twice.";
					}
					JsonArray jsonArray=new JsonArray();
					foreach(string item in listItems) {
						jsonArray.Add(JsonValue.Create(item));
					}
					jsonNode=jsonArray;
					break;
				}
				default:
					return apiSettingRow.Label+" is shown only: this version of Open PMS does not change it.";
			}
			apiSettingRow.Value=jsonNode;
			apiSettingRow.ValueText=GetText(apiSettingRow.Kind,jsonNode);
			return "";
		}

		///<summary>A list row's items, for editing one per line ("" for none); a row of another kind gives its value text.</summary>
		public List<string> GetItems(string name) {
			ApiSettingRow apiSettingRow=GetRow(name);
			if(apiSettingRow.Kind!=ApiSettingKind.TextList) {
				return new List<string> { apiSettingRow.ValueText };
			}
			return GetItems(apiSettingRow.Value);
		}

		private static List<string> GetItems(JsonNode? jsonNode) {
			List<string> listItems=new List<string>();
			if(!(jsonNode is JsonArray jsonArray)) {
				return listItems;
			}
			foreach(JsonNode? jsonNodeItem in jsonArray) {
				if(jsonNodeItem is JsonValue jsonValue && jsonValue.TryGetValue(out string? item)) {
					listItems.Add(ApiTransport.CleanText(item,ApiSettingsEditor.MaxShownLength));
				}
			}
			return listItems;
		}

		///<summary>The changed fields only, as JSON (a field set to no value is null in it), and their names.</summary>
		public JsonObject GetChanges(out List<string> listNullFields) {
			JsonObject jsonObject=new JsonObject();
			listNullFields=new List<string>();
			foreach(ApiSettingRow apiSettingRow in _listRows.Where(x => !x.IsReadOnly && x.IsChanged)) {
				if(apiSettingRow.Value==null) {
					listNullFields.Add(apiSettingRow.Name);
				}
				jsonObject[apiSettingRow.Name]=apiSettingRow.Value?.DeepClone();
			}
			return jsonObject;
		}

		///<summary>The changed fields as the request type T (null fields left out, named in listNullFields for ApiCall.NullFields).</summary>
		public T GetChangesAs<T>(out List<string> listNullFields) where T:class {
			JsonObject jsonObject=GetChanges(out listNullFields);
			foreach(string name in listNullFields) {
				jsonObject.Remove(name);
			}
			return JsonSerializer.Deserialize<T>(jsonObject.ToJsonString(),ApiJson.Options)!;
		}
	}
}
