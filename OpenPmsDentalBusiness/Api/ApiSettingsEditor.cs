// API-SET-1 (docs/specs/api-practice-settings.md, section 3): a settings section drawn from the OpenPMS API's settings catalog when the window opens.
// One row per Setting entry of the part, in its groups' order; a Derived entry is shown read only with its value and where staff change it; a Constant
// is not shown. Each row is edited as its type says (a whole number within its limits, on or off, a time, a text, a list of texts, one of its choices,
// weekdays, one of the practice's records, or several), a type or record kind this build does not know is shown read only, and only the changed
// keys are sent. The rows' texts (value, default, hint) are made here so the tests check them. No window, no database.
// Replaces API-1's settings form built from the specification's compiled field tables (ApiSchemaFields), which the catalog made unnecessary.
// SEAT-DATE-3 (docs/specs/seat-date-claims.md, section 6): the type ProcedureCodeGroups, shown as a summary of its groups and edited in the code
// groups window (ProcedureCodeGroupsEditor).
// A Text whose TextFormat is Color is a colour (section 3.1, ApiSettingColor); a setting whose permission the user lacks is shown read only with the
// permission's name (section 3.2).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api {
	///<summary>How a settings row is edited, from the catalog entry's Type.</summary>
	public enum ApiSettingKind {
		///<summary>Duration: an HH:MM:SS string, shown and typed as h:mm:ss.</summary>
		Duration,
		///<summary>Integer: a whole number within the entry's Minimum and Maximum.</summary>
		Integer,
		///<summary>Boolean: a check box.</summary>
		Boolean,
		///<summary>Text: one line, at most MaxLength.</summary>
		Text,
		///<summary>Text with the TextFormat Color: a colour as #rrggbb, typed or picked (ApiSettingColor).</summary>
		Color,
		///<summary>TextList: a list of texts, typed one per line.</summary>
		TextList,
		///<summary>Choice: one of the entry's Choices.</summary>
		Choice,
		///<summary>Weekdays: some of the days of the week, by their names.</summary>
		Weekdays,
		///<summary>Reference: one of the practice's records of ReferenceKind, or none where the entry allows it.</summary>
		Reference,
		///<summary>ReferenceList: several of the practice's records of ReferenceKind.</summary>
		ReferenceList,
		///<summary>SEAT-DATE-3: ProcedureCodeGroups, groups of procedure codes (a name, the preparation codes, the seat codes), edited in a window of
		///their own (ProcedureCodeGroupsEditor).</summary>
		ProcedureCodeGroups,
		///<summary>Shown only: a Derived entry, or a type or record kind this build does not know.</summary>
		ReadOnly,
	}

	///<summary>One row of a settings section: a catalog entry, its value and what the user changed.</summary>
	///<summary>One option Edit Setting offers (ApiSettingsEditor.GetOptions).</summary>
	public sealed class ApiSettingOption {
		///<summary>As SetValue takes it: a choice's value, a weekday's name, a record's number; "" for none.</summary>
		public string Value { get; }
		public string Text { get; }
		public bool IsSelected { get; }

		public ApiSettingOption(string value,string text,bool isSelected) {
			Value=value;
			Text=text;
			IsSelected=isSelected;
		}

		public override string ToString() {
			return Text;
		}
	}

	public sealed class ApiSettingRow {
		public string Key { get; internal set; }="";
		public string Label { get; internal set; }="";
		public string Group { get; internal set; }="";
		public string Description { get; internal set; }="";
		public ApiSettingKind Kind { get; internal set; }
		///<summary>The catalog's Type ("Integer", "Reference", ...), also for a row shown read only.</summary>
		public string Type { get; internal set; }="";
		///<summary>What an Integer counts ("minutes"), or "".</summary>
		public string Unit { get; internal set; }="";
		public decimal? Minimum { get; internal set; }
		public decimal? Maximum { get; internal set; }
		public int? MaxLength { get; internal set; }
		public int? MaxItems { get; internal set; }
		public bool IsNullable { get; internal set; }
		///<summary>A Derived entry: read from the practice's setup in the program; DerivedFrom says where.</summary>
		public bool IsDerived { get; internal set; }
		public string DerivedFrom { get; internal set; }="";
		public string ReferenceKind { get; internal set; }="";
		public string DefinitionCategory { get; internal set; }="";
		///<summary>For Choice: each value and its label, in the order offered.</summary>
		public IReadOnlyList<KeyValuePair<string,string>> Choices { get; internal set; }=Array.Empty<KeyValuePair<string,string>>();
		///<summary>The EnumPermType name that changes it, or "".</summary>
		public string Permission { get; internal set; }="";
		///<summary>The EnumPermType name that reads its value, or "" when anyone signed in may. The API leaves the value out for a user without it.</summary>
		public string ReadPermission { get; internal set; }="";
		///<summary>Why a read-only row cannot be changed here.</summary>
		public string ReadOnlyReason { get; internal set; }="";
		///<summary>The row could be changed here, but not by this user (ReadOnlyReason names the permission). Kind stays what it is, so that the value can be
		///read in Edit Setting.</summary>
		public bool IsPermissionMissing { get; internal set; }
		internal JsonNode? Value { get; set; }
		internal JsonNode? DefaultValue { get; set; }
		internal string OriginalJson { get; set; }="null";

		public bool IsReadOnly {
			get {
				return Kind==ApiSettingKind.ReadOnly || IsPermissionMissing;
			}
		}

		///<summary>SCRIBE-8b: a text of more than a line (the practice's consent text and its announcement): typed in a box of several lines, with line breaks.
		///</summary>
		public bool IsLongText {
			get {
				return Kind==ApiSettingKind.Text && MaxLength>LongTextFrom;
			}
		}

		public const int LongTextFrom=200;

		public bool IsChanged {
			get {
				return !IsReadOnly && ToJson(Value)!=OriginalJson;
			}
		}

		internal static string ToJson(JsonNode? jsonNode) {
			return jsonNode?.ToJsonString()??"null";
		}

		public override string ToString() {
			return Key;
		}
	}

	///<summary>A settings section of one part: the rows drawn from the catalog, edits checked against each entry, the changed keys for the save, and the
	///texts the window shows.</summary>
	public sealed class ApiSettingsEditor {
		///<summary>The longest value a row shows.</summary>
		public const int MaxShownLength=200;
		///<summary>The days of the week as the catalog writes them, in the week's order.</summary>
		public static IReadOnlyList<string> WeekdayNames { get; }=Array.AsReadOnly(new[] { "Sunday","Monday","Tuesday","Wednesday","Thursday","Friday",
			"Saturday" });
		public const string ReasonUnknown="This version of Open PMS cannot change it.";
		private static readonly Regex _regexDuration=new Regex(@"^(\d{1,3}):([0-5]\d):([0-5]\d)$",RegexOptions.CultureInvariant);
		private readonly List<ApiSettingRow> _listRows=new List<ApiSettingRow>();
		private readonly List<string> _listGroups=new List<string>();
		private readonly ApiSettingReferences _apiSettingReferences;

		///<summary>The part's rows: Setting entries and Derived ones, grouped as the catalog lists the groups, each group in its entries' Order.</summary>
		public IReadOnlyList<ApiSettingRow> Rows {
			get {
				return _listRows;
			}
		}

		///<summary>The groups that have a row, in order.</summary>
		public IReadOnlyList<string> Groups {
			get {
				return _listGroups;
			}
		}

		public ApiSettingReferences References {
			get {
				return _apiSettingReferences;
			}
		}

		///<summary>listEntries: the part's catalog entries (getSettingsCatalog); jsonObjectValues: the Setting entries' values (getSettingValues; a key
		///left out has its Default); apiSettingReferences: the practice's records, to pick from and to show by name.</summary>
		public ApiSettingsEditor(IEnumerable<SystemSetting> listEntries,JsonObject jsonObjectValues,ApiSettingReferences apiSettingReferences) {
			_apiSettingReferences=apiSettingReferences;
			List<SystemSetting> listShown=listEntries.Where(x => x!=null && x.Kind!="Constant" && x.Key!="").ToList();
			foreach(string group in listShown.Select(x => x.Group??"").Distinct(StringComparer.Ordinal)) {
				_listGroups.Add(group);
			}
			HashSet<string> hashSetKeys=new HashSet<string>(StringComparer.Ordinal);
			foreach(string group in _listGroups) {
				foreach(SystemSetting systemSetting in listShown.Where(x => (x.Group??"")==group).OrderBy(x => x.Order)) {
					if(!hashSetKeys.Add(systemSetting.Key)) {
						continue;//a key listed twice is shown once
					}
					_listRows.Add(MakeRow(systemSetting,jsonObjectValues));
				}
			}
		}

		///<summary>funcIsAuthorized: whether the user holds a permission; a row that the user may not read is then left out (its value is not in the answer, and
		///its Default is not the practice's value), and one that they may not change is read only (section 3.2). Null leaves every row as the catalog has
		///it.</summary>
		public static ApiSettingsEditor FromSection(ApiSettingsSection apiSettingsSection,ApiSettingReferences apiSettingReferences,
			Func<EnumPermType,bool>? funcIsAuthorized=null)
		{
			ApiSettingsEditor apiSettingsEditor=new ApiSettingsEditor(apiSettingsSection.Entries,apiSettingsSection.Values,apiSettingReferences);
			if(funcIsAuthorized==null) {
				return apiSettingsEditor;
			}
			bool IsHeld(string name) => name=="" || (TryGetPermission(name,out EnumPermType enumPermType) && funcIsAuthorized(enumPermType));
			apiSettingsEditor._listRows.RemoveAll(x => !IsHeld(x.ReadPermission));
			apiSettingsEditor._listGroups.RemoveAll(x => !apiSettingsEditor._listRows.Any(y => y.Group==ApiTransport.CleanText(x,100)));
			foreach(ApiSettingRow apiSettingRow in apiSettingsEditor._listRows.Where(x => !x.IsReadOnly && !IsHeld(x.Permission))) {
				apiSettingRow.IsPermissionMissing=true;
				apiSettingRow.ReadOnlyReason=GetPermissionReason(apiSettingRow.Permission);
			}
			return apiSettingsEditor;
		}

		///<summary>A permission by the name the catalog gives; false for one this build does not have, which counts as missing.</summary>
		private static bool TryGetPermission(string name,out EnumPermType enumPermType) {
			enumPermType=EnumPermType.None;
			if(!Enum.GetNames(typeof(EnumPermType)).Contains(name,StringComparer.Ordinal)) {
				return false;
			}
			enumPermType=(EnumPermType)Enum.Parse(typeof(EnumPermType),name,ignoreCase:false);
			return true;
		}

		///<summary>"Changing it needs the permission Setup.": also the Workflow window's words (WorkflowSettingsCatalog).</summary>
		public static string GetPermissionReason(string name) {
			return "Changing it needs the permission "+(TryGetPermission(name,out EnumPermType enumPermType) ? GetPermissionName(enumPermType)
				: ApiTransport.CleanText(name,100))+".";
		}

		///<summary>A permission's name as Security lists it; Setup without the explanation that stands after it there.</summary>
		private static string GetPermissionName(EnumPermType enumPermType) {
			return enumPermType==EnumPermType.Setup ? "Setup" : GroupPermissions.GetDesc(enumPermType);
		}

		private ApiSettingRow MakeRow(SystemSetting systemSetting,JsonObject jsonObjectValues) {
			ApiSettingRow apiSettingRow=new ApiSettingRow {
				Key=ApiTransport.CleanText(systemSetting.Key,100),
				Label=ApiTransport.CleanText(systemSetting.Label,200),
				Group=ApiTransport.CleanText(systemSetting.Group,100),
				Description=ApiTransport.CleanText(systemSetting.Description,2000),
				Type=ApiTransport.CleanText(systemSetting.Type,50),
				Unit=ApiTransport.CleanText(systemSetting.Unit,50),
				Minimum=systemSetting.Minimum,
				Maximum=systemSetting.Maximum,
				MaxLength=systemSetting.MaxLength,
				MaxItems=systemSetting.MaxItems,
				IsNullable=systemSetting.IsNullable==true,
				IsDerived=systemSetting.Kind=="Derived",
				DerivedFrom=ApiTransport.CleanText(systemSetting.DerivedFrom,500),
				ReferenceKind=ApiTransport.CleanText(systemSetting.ReferenceKind,50),
				DefinitionCategory=ApiTransport.CleanText(systemSetting.DefinitionCategory,100),
				Choices=(systemSetting.Choices??new List<SystemSettingChoicesItem>()).Where(x => x!=null && x.Value!="")
					.Select(x => new KeyValuePair<string,string>(ApiTransport.CleanText(x.Value,100),ApiTransport.CleanText(x.Label,200))).ToList(),
				Permission=ApiTransport.CleanText(systemSetting.Permission,100),
				ReadPermission=ApiTransport.CleanText(systemSetting.ReadPermission,100),
			};
			apiSettingRow.Kind=GetKind(apiSettingRow.Type,apiSettingRow.ReferenceKind,apiSettingRow.DefinitionCategory,apiSettingRow.Choices.Count,
				_apiSettingReferences);
			if(apiSettingRow.Kind==ApiSettingKind.Text && systemSetting.TextFormat==ApiSettingColor.FormatName) {
				apiSettingRow.Kind=ApiSettingKind.Color;//any other format, or one this build does not know, is a plain text
			}
			apiSettingRow.DefaultValue=ToNode(systemSetting.Default);
			JsonNode? jsonNodeValue;
			if(systemSetting.Kind=="Setting") {
				jsonNodeValue=jsonObjectValues.TryGetPropertyValue(systemSetting.Key,out JsonNode? jsonNodeSent) ? jsonNodeSent?.DeepClone()
					: apiSettingRow.DefaultValue?.DeepClone();
			}
			else {
				jsonNodeValue=ToNode(systemSetting.Value);
			}
			if(systemSetting.Kind!="Setting") {
				//Derived, or a kind of entry this build does not know: shown, never sent.
				apiSettingRow.ReadOnlyReason=apiSettingRow.IsDerived ? "It is set in "+(apiSettingRow.DerivedFrom=="" ? "the program's setup" : apiSettingRow.DerivedFrom)+"."
					: ReasonUnknown;
				apiSettingRow.Kind=ApiSettingKind.ReadOnly;
			}
			else if(apiSettingRow.Kind==ApiSettingKind.ReadOnly) {
				apiSettingRow.ReadOnlyReason=ReasonUnknown;
			}
			else if(!IsOfKind(apiSettingRow,jsonNodeValue)) {
				apiSettingRow.Kind=ApiSettingKind.ReadOnly;
				apiSettingRow.ReadOnlyReason="Its value is not what the catalog describes; it is kept as it is.";
			}
			apiSettingRow.Value=jsonNodeValue;
			apiSettingRow.OriginalJson=ApiSettingRow.ToJson(jsonNodeValue);
			return apiSettingRow;
		}

		private static JsonNode? ToNode(JsonElement? jsonElement) {
			if(jsonElement==null || jsonElement.Value.ValueKind==JsonValueKind.Undefined || jsonElement.Value.ValueKind==JsonValueKind.Null) {
				return null;
			}
			return JsonNode.Parse(jsonElement.Value.GetRawText());
		}

		///<summary>How a type is edited; ReadOnly for a type, a record kind or a definition category this build does not know, and for a Choice
		///without choices.</summary>
		public static ApiSettingKind GetKind(string type,string referenceKind,string definitionCategory,int countChoices,
			ApiSettingReferences apiSettingReferences)
		{
			switch(type) {
				case "Integer": return ApiSettingKind.Integer;
				case "Boolean": return ApiSettingKind.Boolean;
				case "Duration": return ApiSettingKind.Duration;
				case "Text": return ApiSettingKind.Text;
				case "TextList": return ApiSettingKind.TextList;
				case "Choice": return countChoices>0 ? ApiSettingKind.Choice : ApiSettingKind.ReadOnly;
				case "Weekdays": return ApiSettingKind.Weekdays;
				case "Reference":
					return apiSettingReferences.IsKnown(referenceKind,definitionCategory) ? ApiSettingKind.Reference : ApiSettingKind.ReadOnly;
				case "ReferenceList":
					return apiSettingReferences.IsKnown(referenceKind,definitionCategory) ? ApiSettingKind.ReferenceList : ApiSettingKind.ReadOnly;
				case ProcedureCodeGroupsEditor.TypeName:
					return ApiSettingKind.ProcedureCodeGroups;
			}
			return ApiSettingKind.ReadOnly;
		}

		///<summary>Whether a value the API sent is of the row's type (null passes where the row allows none, or for a list or a text).</summary>
		private static bool IsOfKind(ApiSettingRow apiSettingRow,JsonNode? jsonNode) {
			if(jsonNode==null) {
				return true;
			}
			switch(apiSettingRow.Kind) {
				case ApiSettingKind.Integer:
				case ApiSettingKind.Reference:
					return jsonNode is JsonValue jsonValueLong && jsonValueLong.TryGetValue(out long _);
				case ApiSettingKind.Boolean:
					return jsonNode is JsonValue jsonValueBool && jsonValueBool.TryGetValue(out bool _);
				case ApiSettingKind.Duration:
				case ApiSettingKind.Text:
				case ApiSettingKind.Color:
				case ApiSettingKind.Choice:
					return jsonNode is JsonValue jsonValueString && jsonValueString.TryGetValue(out string? _);
				case ApiSettingKind.TextList:
				case ApiSettingKind.Weekdays:
					return jsonNode is JsonArray jsonArrayText && jsonArrayText.All(x => x is JsonValue jsonValueItem && jsonValueItem.TryGetValue(out string? _));
				case ApiSettingKind.ReferenceList:
					return jsonNode is JsonArray jsonArrayNums && jsonArrayNums.All(x => x is JsonValue jsonValueNum && jsonValueNum.TryGetValue(out long _));
				case ApiSettingKind.ProcedureCodeGroups:
					return ProcedureCodeGroupsEditor.IsValue(jsonNode);
			}
			return true;
		}

		public ApiSettingRow GetRow(string key) {
			return _listRows.First(x => x.Key==key);
		}

		public ApiSettingRow? FindRow(string key) {
			return _listRows.FirstOrDefault(x => x.Key==key);
		}

		public bool HasChanges {
			get {
				return _listRows.Any(x => x.IsChanged);
			}
		}

		#region Texts
		///<summary>The value as the grid shows it: On or Off, a time as h:mm:ss, a number with its unit, the choice's label, the days, a record by its
		///name ("None" for no record), a list comma-separated; a Derived row adds where it is set.</summary>
		public string GetValueText(ApiSettingRow apiSettingRow) {
			string text=FormatValue(apiSettingRow,apiSettingRow.Value);
			if(apiSettingRow.IsDerived && apiSettingRow.DerivedFrom!="") {
				return (text=="" ? "" : text+" ")+"(set in "+apiSettingRow.DerivedFrom+")";
			}
			return text;
		}

		///<summary>The entry's default as the grid shows it ("" for a Derived row or when the catalog gives none).</summary>
		public string GetDefaultText(ApiSettingRow apiSettingRow) {
			if(apiSettingRow.IsDerived) {
				return "";
			}
			if(apiSettingRow.DefaultValue==null) {
				return apiSettingRow.IsNullable && (apiSettingRow.Type=="Reference") ? "None" : "";
			}
			return FormatValue(apiSettingRow,apiSettingRow.DefaultValue);
		}

		private string FormatValue(ApiSettingRow apiSettingRow,JsonNode? jsonNode) {
			string type=apiSettingRow.Type;
			try {
				if(jsonNode==null) {
					return type=="Reference" ? "None" : "";
				}
				switch(type) {
					case "Boolean":
						return jsonNode.GetValue<bool>() ? "On" : "Off";
					case "Duration":
						return FormatDuration(jsonNode.GetValue<string>())+" (h:mm:ss)";
					case "Integer":
						string number=jsonNode.GetValue<long>().ToString(CultureInfo.CurrentCulture);
						return apiSettingRow.Unit=="" ? number : number+" "+apiSettingRow.Unit;
					case "Text":
						return ApiTransport.CleanText(jsonNode.GetValue<string>(),MaxShownLength);
					case "TextList":
						return ApiTransport.CleanText(string.Join(", ",GetStrings(jsonNode)),MaxShownLength);
					case "Choice":
						string value=jsonNode.GetValue<string>();
						KeyValuePair<string,string> keyValuePair=apiSettingRow.Choices.FirstOrDefault(x => x.Key==value);
						return ApiTransport.CleanText(keyValuePair.Key==null ? value : keyValuePair.Value,MaxShownLength);
					case "Weekdays":
						List<string> listDays=GetStrings(jsonNode);
						return listDays.Count==0 ? "None" : string.Join(", ",WeekdayNames.Where(x => listDays.Contains(x,StringComparer.Ordinal)));
					case "Reference":
						return _apiSettingReferences.GetName(apiSettingRow.ReferenceKind,apiSettingRow.DefinitionCategory,jsonNode.GetValue<long>());
					case "ReferenceList":
						List<long> listNums=GetNums(jsonNode);
						return listNums.Count==0 ? "None" : ApiTransport.CleanText(string.Join(", ",listNums.Select(x => _apiSettingReferences.GetName(
							apiSettingRow.ReferenceKind,apiSettingRow.DefinitionCategory,x))),MaxShownLength);
					case ProcedureCodeGroupsEditor.TypeName:
						//SEAT-DATE-3: "5 groups: Crowns, Bridges, ..."; a value of another shape as it came.
						if(ProcedureCodeGroupsEditor.IsValue(jsonNode)) {
							return ProcedureCodeGroupsEditor.GetSummary(ProcedureCodeGroupsEditor.GetNames(jsonNode));
						}
						break;
				}
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is FormatException) {
				//Not of the entry's type: shown as it came.
			}
			return ApiTransport.CleanText(jsonNode.ToJsonString(),MaxShownLength);
		}

		private static string FormatDuration(string text) {
			Match match=_regexDuration.Match(text);
			if(!match.Success) {
				return ApiTransport.CleanText(text,20);
			}
			return int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)+":"+match.Groups[2].Value+":"
				+match.Groups[3].Value;
		}

		///<summary>The line under the input in Edit Setting: the format, the limits and the default.</summary>
		public string GetHint(ApiSettingRow apiSettingRow) {
			List<string> listParts=new List<string>();
			switch(apiSettingRow.Kind) {
				case ApiSettingKind.Duration:
					listParts.Add("type as h:mm:ss");
					break;
				case ApiSettingKind.Color:
					listParts.Add("type as #rrggbb, or pick one");
					break;
				case ApiSettingKind.TextList:
					listParts.Add("one per line");
					break;
				case ApiSettingKind.Weekdays:
				case ApiSettingKind.ReferenceList:
					listParts.Add("check each one that applies");
					break;
			}
			string unit=apiSettingRow.Unit=="" ? "" : " "+apiSettingRow.Unit;
			if(apiSettingRow.Kind==ApiSettingKind.Integer) {
				if(apiSettingRow.Minimum!=null && apiSettingRow.Maximum!=null) {
					listParts.Add(FormatLimit(apiSettingRow.Minimum.Value)+" to "+FormatLimit(apiSettingRow.Maximum.Value)+unit);
				}
				else if(apiSettingRow.Minimum!=null) {
					listParts.Add("at least "+FormatLimit(apiSettingRow.Minimum.Value)+unit);
				}
				else if(apiSettingRow.Maximum!=null) {
					listParts.Add("at most "+FormatLimit(apiSettingRow.Maximum.Value)+unit);
				}
			}
			if(apiSettingRow.MaxItems!=null && (apiSettingRow.Kind==ApiSettingKind.TextList || apiSettingRow.Kind==ApiSettingKind.ReferenceList)) {
				listParts.Add("at most "+apiSettingRow.MaxItems.Value.ToString(CultureInfo.CurrentCulture));
			}
			string defaultText=GetDefaultText(apiSettingRow);
			if(defaultText!="") {
				listParts.Add("default "+defaultText);
			}
			string hint=string.Join("; ",listParts);
			return hint=="" ? "" : hint.Substring(0,1).ToUpperInvariant()+hint.Substring(1)+".";
		}

		private static string FormatLimit(decimal value) {
			return value.ToString("0.##",CultureInfo.CurrentCulture);
		}

		///<summary>What Edit says for a row that cannot be changed here: a Derived row's value and where it is set, else why.</summary>
		public string GetReadOnlyMessage(ApiSettingRow apiSettingRow) {
			if(apiSettingRow.IsDerived) {
				string value=FormatValue(apiSettingRow,apiSettingRow.Value);
				return apiSettingRow.Label+(value=="" ? "" : ": "+value)+". "+apiSettingRow.ReadOnlyReason+" Change it there.";
			}
			return apiSettingRow.Label+" is shown only. "+apiSettingRow.ReadOnlyReason;
		}

		///<summary>A refusal of the save in staff words: each field error by the row's label (the API names the keys), else the API's message.
		///SEAT-DATE-3: the errors of a code groups row follow on lines of their own, under its label, each group's after the group's name
		///(ProcedureCodeGroupsEditor.GetFieldErrors; a field "key[2].PrepCodes" names the third group of the value sent).</summary>
		public string GetSaveProblem(ApiException apiException) {
			if(apiException.FieldErrors.Count==0) {
				return apiException.Message;
			}
			List<string> listLines=new List<string>();
			List<ApiSettingRow> listRowsGroups=new List<ApiSettingRow>();
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				string key=apiFieldError.Field.StartsWith("Values.",StringComparison.Ordinal) ? apiFieldError.Field.Substring("Values.".Length) : apiFieldError.Field;
				ApiSettingRow? apiSettingRow=FindRow(key)??_listRows.FirstOrDefault(x => x.Kind==ApiSettingKind.ProcedureCodeGroups
					&& key.StartsWith(x.Key+"[",StringComparison.Ordinal));
				if(apiSettingRow!=null && apiSettingRow.Kind==ApiSettingKind.ProcedureCodeGroups) {
					if(!listRowsGroups.Contains(apiSettingRow)) {
						listRowsGroups.Add(apiSettingRow);
					}
					continue;
				}
				listLines.Add((apiSettingRow==null ? key : apiSettingRow.Label)+": "+apiFieldError.Message);
			}
			string text=string.Join(" ",listLines);
			foreach(ApiSettingRow apiSettingRow in listRowsGroups) {
				List<ProcedureCodeGroupProblem> listProblems=ProcedureCodeGroupsEditor.GetFieldErrors(apiSettingRow.Key,
					ProcedureCodeGroupsEditor.GetNames(apiSettingRow.Value),apiException.FieldErrors);
				text+=(text=="" ? "" : Environment.NewLine)+apiSettingRow.Label+":"+Environment.NewLine+ProcedureCodeGroupsEditor.GetProblemText(listProblems);
			}
			return text;
		}
		#endregion Texts

		#region Editing
		///<summary>Sets a row's value from what the user typed or picked; returns "" or the problem (the old value kept). A duration h:mm:ss; an integer
		///within the limits; "true" or "false"; a text; a list one item per line; a choice's value; weekday names or record numbers, comma-separated; a
		///record's number ("" for none where allowed).</summary>
		public string SetValue(string key,string text) {
			ApiSettingRow apiSettingRow=GetRow(key);
			if(apiSettingRow.IsReadOnly) {
				return GetReadOnlyMessage(apiSettingRow);
			}
			text=(text??"").Trim();
			string label=apiSettingRow.Label;
			JsonNode? jsonNode;
			switch(apiSettingRow.Kind) {
				case ApiSettingKind.Duration: {
					Match match=_regexDuration.Match(text);
					if(!match.Success) {
						return label+": type a time as h:mm:ss, for example 0:20:00.";
					}
					int hours=int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
					jsonNode=JsonValue.Create(hours.ToString("00",CultureInfo.InvariantCulture)+":"+match.Groups[2].Value+":"+match.Groups[3].Value);
					break;
				}
				case ApiSettingKind.Integer: {
					if(text=="") {
						if(!apiSettingRow.IsNullable) {
							return label+": a number is needed.";
						}
						jsonNode=null;
						break;
					}
					if(!long.TryParse(text,NumberStyles.AllowLeadingSign,CultureInfo.CurrentCulture,out long value)) {
						return label+": type a whole number.";
					}
					if(apiSettingRow.Minimum!=null && value<apiSettingRow.Minimum.Value) {
						return label+": at least "+FormatLimit(apiSettingRow.Minimum.Value)+".";
					}
					if(apiSettingRow.Maximum!=null && value>apiSettingRow.Maximum.Value) {
						return label+": at most "+FormatLimit(apiSettingRow.Maximum.Value)+".";
					}
					jsonNode=JsonValue.Create(value);
					break;
				}
				case ApiSettingKind.Boolean:
					if(text!="true" && text!="false") {
						return label+": on or off.";
					}
					jsonNode=JsonValue.Create(text=="true");
					break;
				case ApiSettingKind.Text:
					if(apiSettingRow.IsLongText) {
						text=text.Replace("\r\n","\n");
					}
					if(text.Any(x => char.IsControl(x) && !(x=='\n' && apiSettingRow.IsLongText))) {
						return label+": a character that is not allowed.";
					}
					if(apiSettingRow.MaxLength!=null && text.Length>apiSettingRow.MaxLength.Value) {
						return label+": at most "+apiSettingRow.MaxLength.Value.ToString(CultureInfo.CurrentCulture)+" characters.";
					}
					jsonNode=text=="" && apiSettingRow.IsNullable ? null : JsonValue.Create(text);
					break;
				case ApiSettingKind.Color: {
					if(text=="" && apiSettingRow.IsNullable) {
						jsonNode=null;
						break;
					}
					//What is stored stays as it is while nobody changes it, also where it is not a colour.
					string? textStored=apiSettingRow.OriginalJson=="null" ? null : JsonNode.Parse(apiSettingRow.OriginalJson)!.GetValue<string>();
					string? color=text==textStored?.Trim() ? textStored : ApiSettingColor.Normalize(text,textStored);
					if(color==null) {
						return label+": "+ApiSettingColor.Problem;
					}
					jsonNode=JsonValue.Create(color);
					break;
				}
				case ApiSettingKind.TextList: {
					//One item per line; empty lines dropped; each once (without regard to case); the API checks the lengths and the count again.
					List<string> listItems=text.Split('\n').Select(x => x.Trim()).Where(x => x!="").ToList();
					if(listItems.Any(x => x.Any(char.IsControl))) {
						return label+": a line has a character that is not allowed.";
					}
					string? duplicate=listItems.GroupBy(x => x,StringComparer.OrdinalIgnoreCase).Where(x => x.Count()>1).Select(x => x.Key).FirstOrDefault();
					if(duplicate!=null) {
						return label+": "+duplicate+" is listed twice.";
					}
					if(apiSettingRow.MaxLength!=null && listItems.Any(x => x.Length>apiSettingRow.MaxLength.Value)) {
						return label+": a line is longer than "+apiSettingRow.MaxLength.Value.ToString(CultureInfo.CurrentCulture)+" characters.";
					}
					if(apiSettingRow.MaxItems!=null && listItems.Count>apiSettingRow.MaxItems.Value) {
						return label+": at most "+apiSettingRow.MaxItems.Value.ToString(CultureInfo.CurrentCulture)+" lines.";
					}
					jsonNode=new JsonArray(listItems.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
					break;
				}
				case ApiSettingKind.Choice:
					if(text=="" && apiSettingRow.IsNullable) {
						jsonNode=null;
						break;
					}
					if(!apiSettingRow.Choices.Any(x => x.Key==text)) {
						return label+": choose one of the list.";
					}
					jsonNode=JsonValue.Create(text);
					break;
				case ApiSettingKind.Weekdays: {
					List<string> listDays=SplitList(text);
					string? notADay=listDays.FirstOrDefault(x => !WeekdayNames.Contains(x,StringComparer.Ordinal));
					if(notADay!=null) {
						return label+": "+ApiTransport.CleanText(notADay,20)+" is not a day of the week.";
					}
					if(apiSettingRow.MaxItems!=null && listDays.Distinct(StringComparer.Ordinal).Count()>apiSettingRow.MaxItems.Value) {
						return label+": at most "+apiSettingRow.MaxItems.Value.ToString(CultureInfo.CurrentCulture)+" days.";
					}
					jsonNode=new JsonArray(WeekdayNames.Where(x => listDays.Contains(x,StringComparer.Ordinal)).Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
					break;
				}
				case ApiSettingKind.Reference: {
					if(text=="") {
						if(!apiSettingRow.IsNullable) {
							return label+": choose one.";
						}
						jsonNode=null;
						break;
					}
					if(!long.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out long num) || num<=0) {
						return label+": choose one of the list.";
					}
					jsonNode=JsonValue.Create(num);
					break;
				}
				case ApiSettingKind.ReferenceList: {
					List<long> listNums=new List<long>();
					foreach(string item in SplitList(text)) {
						if(!long.TryParse(item,NumberStyles.None,CultureInfo.InvariantCulture,out long num) || num<=0) {
							return label+": choose from the list.";
						}
						if(!listNums.Contains(num)) {
							listNums.Add(num);
						}
					}
					if(apiSettingRow.MaxItems!=null && listNums.Count>apiSettingRow.MaxItems.Value) {
						return label+": at most "+apiSettingRow.MaxItems.Value.ToString(CultureInfo.CurrentCulture)+".";
					}
					jsonNode=new JsonArray(listNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
					break;
				}
				case ApiSettingKind.ProcedureCodeGroups: {
					//SEAT-DATE-3: the groups as the code groups window built them (JSON), checked again here.
					JsonNode? jsonNodeGroups;
					try {
						jsonNodeGroups=JsonNode.Parse(text=="" ? "[]" : text,documentOptions:new JsonDocumentOptions { MaxDepth=16 });
					}
					catch(JsonException) {
						return label+": not a list of code groups.";
					}
					if(!ProcedureCodeGroupsEditor.IsValue(jsonNodeGroups)) {
						return label+": not a list of code groups.";
					}
					List<ProcedureCodeGroupProblem> listProblems=ProcedureCodeGroupsEditor.FromValue(jsonNodeGroups).Check();
					if(listProblems.Count>0) {
						return label+":"+Environment.NewLine+ProcedureCodeGroupsEditor.GetProblemText(listProblems);
					}
					jsonNode=jsonNodeGroups;
					break;
				}
				default:
					return GetReadOnlyMessage(apiSettingRow);
			}
			apiSettingRow.Value=jsonNode;
			return "";
		}

		private static List<string> SplitList(string text) {
			return text.Split(new[] { ',','\n' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x!="").ToList();
		}

		///<summary>The row's value as the edit window starts from: h:mm:ss, digits (current culture), "true"/"false", the text, a choice's value, a record's
		///number ("" for none); for the lists use GetItems, GetSelectedDays or GetSelectedNums.</summary>
		public string GetEditText(ApiSettingRow apiSettingRow) {
			JsonNode? jsonNode=apiSettingRow.Value;
			if(jsonNode==null) {
				return "";
			}
			try {
				switch(apiSettingRow.Kind) {
					case ApiSettingKind.Duration:
						return FormatDuration(jsonNode.GetValue<string>());
					case ApiSettingKind.Integer:
						return jsonNode.GetValue<long>().ToString(CultureInfo.CurrentCulture);
					case ApiSettingKind.Reference:
						return jsonNode.GetValue<long>().ToString(CultureInfo.InvariantCulture);
					case ApiSettingKind.Boolean:
						return jsonNode.GetValue<bool>() ? "true" : "false";
					case ApiSettingKind.Text:
					case ApiSettingKind.Color:
					case ApiSettingKind.Choice:
						return jsonNode.GetValue<string>();
					case ApiSettingKind.ProcedureCodeGroups:
						return jsonNode.ToJsonString();
				}
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is FormatException) {
				//Not of the entry's type: the window starts empty.
			}
			return "";
		}

		///<summary>A text list row's items, for editing one per line.</summary>
		public List<string> GetItems(string key) {
			ApiSettingRow apiSettingRow=GetRow(key);
			return GetStrings(apiSettingRow.Value).Select(x => ApiTransport.CleanText(x,MaxShownLength)).ToList();
		}

		///<summary>A weekdays row's days, in the week's order.</summary>
		public List<string> GetSelectedDays(string key) {
			List<string> listDays=GetStrings(GetRow(key).Value);
			return WeekdayNames.Where(x => listDays.Contains(x,StringComparer.Ordinal)).ToList();
		}

		///<summary>A reference list row's record numbers, as they are listed.</summary>
		public List<long> GetSelectedNums(string key) {
			return GetNums(GetRow(key).Value);
		}

		///<summary>What Edit Setting offers for a choice, a record, the weekdays or a list of records: each option's value (as SetValue takes it; the
		///lists' values joined with commas), its text and whether the row has it now. A record offers the visible ones and any the row names (hidden,
		///or not in the program's list, by number); "None" first where no value is allowed. Empty for the other kinds.</summary>
		public List<ApiSettingOption> GetOptions(ApiSettingRow apiSettingRow) {
			List<ApiSettingOption> listOptions=new List<ApiSettingOption>();
			switch(apiSettingRow.Kind) {
				case ApiSettingKind.Choice: {
					string value=GetEditText(apiSettingRow);
					if(apiSettingRow.IsNullable) {
						listOptions.Add(new ApiSettingOption("","None",apiSettingRow.Value==null));
					}
					foreach(KeyValuePair<string,string> keyValuePair in apiSettingRow.Choices) {
						listOptions.Add(new ApiSettingOption(keyValuePair.Key,keyValuePair.Value,apiSettingRow.Value!=null && keyValuePair.Key==value));
					}
					break;
				}
				case ApiSettingKind.Weekdays: {
					List<string> listDays=GetSelectedDays(apiSettingRow.Key);
					foreach(string day in WeekdayNames) {
						listOptions.Add(new ApiSettingOption(day,day,listDays.Contains(day,StringComparer.Ordinal)));
					}
					break;
				}
				case ApiSettingKind.Reference: {
					List<long> listNums=new List<long>();
					if(long.TryParse(GetEditText(apiSettingRow),NumberStyles.None,CultureInfo.InvariantCulture,out long num)) {
						listNums.Add(num);
					}
					if(apiSettingRow.IsNullable) {
						listOptions.Add(new ApiSettingOption("","None",listNums.Count==0));
					}
					AddRecordOptions(apiSettingRow,listNums,listOptions);
					break;
				}
				case ApiSettingKind.ReferenceList:
					AddRecordOptions(apiSettingRow,GetSelectedNums(apiSettingRow.Key),listOptions);
					break;
			}
			return listOptions;
		}

		private void AddRecordOptions(ApiSettingRow apiSettingRow,List<long> listNumsSelected,List<ApiSettingOption> listOptions) {
			List<ApiSettingChoice> listChoices=_apiSettingReferences.GetChoices(apiSettingRow.ReferenceKind,apiSettingRow.DefinitionCategory);
			foreach(ApiSettingChoice apiSettingChoice in listChoices) {
				bool isSelected=listNumsSelected.Contains(apiSettingChoice.Num);
				if(apiSettingChoice.IsHidden && !isSelected) {
					continue;
				}
				listOptions.Add(new ApiSettingOption(apiSettingChoice.Num.ToString(CultureInfo.InvariantCulture),apiSettingChoice.ToString(),isSelected));
			}
			foreach(long num in listNumsSelected.Where(x => !listChoices.Any(y => y.Num==x))) {
				listOptions.Add(new ApiSettingOption(num.ToString(CultureInfo.InvariantCulture),
					_apiSettingReferences.GetName(apiSettingRow.ReferenceKind,apiSettingRow.DefinitionCategory,num),true));
			}
		}

		private static List<string> GetStrings(JsonNode? jsonNode) {
			List<string> listItems=new List<string>();
			if(!(jsonNode is JsonArray jsonArray)) {
				return listItems;
			}
			foreach(JsonNode? jsonNodeItem in jsonArray) {
				if(jsonNodeItem is JsonValue jsonValue && jsonValue.TryGetValue(out string? item) && item!=null) {
					listItems.Add(item);
				}
			}
			return listItems;
		}

		private static List<long> GetNums(JsonNode? jsonNode) {
			List<long> listNums=new List<long>();
			if(!(jsonNode is JsonArray jsonArray)) {
				return listNums;
			}
			foreach(JsonNode? jsonNodeItem in jsonArray) {
				if(jsonNodeItem is JsonValue jsonValue && jsonValue.TryGetValue(out long num)) {
					listNums.Add(num);
				}
			}
			return listNums;
		}

		///<summary>The changed keys only, with their new values (null for a value set back to none), for updateSettingValues.</summary>
		public JsonObject GetChanges() {
			JsonObject jsonObject=new JsonObject();
			foreach(ApiSettingRow apiSettingRow in _listRows.Where(x => x.IsChanged)) {
				jsonObject[apiSettingRow.Key]=apiSettingRow.Value?.DeepClone();
			}
			return jsonObject;
		}

		///<summary>The permissions (EnumPermType names) the changed rows need, each once, in the rows' order.</summary>
		public List<string> GetPermissionsNeeded() {
			return _listRows.Where(x => x.IsChanged && x.Permission!="").Select(x => x.Permission).Distinct(StringComparer.Ordinal).ToList();
		}

		///<summary>Before a save: "" when the user holds every permission the changes need, else which is missing, in staff words ("Saving these settings
		///needs the permission Patient Services Setup."). A name this build does not have counts as missing; the API checks again.</summary>
		public string GetMissingPermission(Func<EnumPermType,bool> funcIsAuthorized) {
			foreach(string name in GetPermissionsNeeded()) {
				if(!TryGetPermission(name,out EnumPermType enumPermType)) {
					return "Saving these settings needs the permission "+ApiTransport.CleanText(name,100)+", which this version of Open PMS does not have.";
				}
				if(!funcIsAuthorized(enumPermType)) {
					return "Saving these settings needs the permission "+GetPermissionName(enumPermType)+".";
				}
			}
			return "";
		}
		#endregion Editing
	}
}
