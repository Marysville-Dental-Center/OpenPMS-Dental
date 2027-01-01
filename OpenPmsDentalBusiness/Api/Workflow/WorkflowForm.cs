// API-2: a form generated from a JSON Schema (2020-12): a job type's settings, a job, its trigger, the workflow settings, the quiet hours, the
// sending switch (docs/specs/openpms-api-mode.md, section 3.7.1, "Settings generated from a schema"). Logic only: the window draws the fields
// this builds. The schema of a job type comes from the server, so it is untrusted: bounded in depth and size, patterns run with a time limit,
// and what this build cannot draw is shown read-only and sent back unchanged.
// SEAT-DATE-3: a settings catalog entry of the type ReferenceList (x-opms-setting-type, its kind in x-opms-reference) is a field of its own: the record
// numbers, edited in Edit Setting's list of the practice's records.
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

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>How a field is edited.</summary>
	public enum WorkflowFieldKind {
		///<summary>One line of text.</summary>
		Text,
		///<summary>A colour as #rrggbb: a settings catalog's text with the format Color (x-opms-text-format), typed or picked.</summary>
		Color,
		///<summary>Several lines of text (maxLength over 255).</summary>
		TextMultiline,
		///<summary>A whole number.</summary>
		Integer,
		///<summary>A number with decimals.</summary>
		Number,
		///<summary>A check box.</summary>
		Boolean,
		///<summary>One of a list (enum).</summary>
		Choice,
		///<summary>Several of a list (an array of an enum).</summary>
		Choices,
		///<summary>A list of texts, one per line (an array of strings or whole numbers).</summary>
		TextList,
		///<summary>A duration H:MM:SS (format duration-hms); hours may pass 24.</summary>
		Duration,
		///<summary>A time of day HH:MM, practice time.</summary>
		TimeOfDay,
		///<summary>A date (format date).</summary>
		Date,
		///<summary>A date and time (format date-time), shown and typed in the practice's time zone.</summary>
		DateTime,
		///<summary>The title of an object whose fields follow (inline).</summary>
		Group,
		///<summary>An array of objects, edited in a window of its own; each row is a form of the item schema.</summary>
		Rows,
		///<summary>SEAT-DATE-3: a settings catalog entry of the type ProcedureCodeGroups (x-opms-setting-type): its groups (ListRows), shown as a
		///summary and edited in the code groups window.</summary>
		ProcedureCodeGroups,
		///<summary>SEAT-DATE-3: a settings catalog entry of the type ReferenceList: several of the practice's records (ListNums) of the kind Reference
		///names, shown by their names and edited in Edit Setting.</summary>
		ReferenceList,
		///<summary>A number that names a record of the program (a clinic, a task list, a user...), picked from a list.</summary>
		Reference,
		///<summary>Shown as its JSON text and never changed: what this build cannot draw, or a value the schema does not name.</summary>
		ReadOnlyJson,
	}

	///<summary>What a Reference field names.</summary>
	public enum WorkflowReferenceKind {
		None,
		Clinic,
		TaskList,
		TaskPriority,
		User,
		Template,
		Job,
	}

	///<summary>One field of a form: where its value is (Segments, property names from the form's object), how it is edited, its limits, and what
	///the user typed or picked. Text holds the typed text of the text kinds and the number of a Reference ("" for none); IsChecked a Boolean;
	///ListSelected the Choices; ListRows the Rows. IsChanged says the user changed it.</summary>
	public sealed class WorkflowField {
		public string Name { get; internal set; }="";
		public IReadOnlyList<string> Segments { get; internal set; }=Array.Empty<string>();
		public string Title { get; internal set; }="";
		public string Description { get; internal set; }="";
		public WorkflowFieldKind Kind { get; internal set; }
		public WorkflowReferenceKind ReferenceKind { get; internal set; }
		public bool IsRequired { get; internal set; }
		///<summary>The value may be empty (null or absent).</summary>
		public bool IsNullable { get; internal set; }
		public bool IsReadOnly { get; internal set; }
		///<summary>0 for a field of the form's object, 1 inside a group, and so on.</summary>
		public int Depth { get; internal set; }
		public List<string> ListChoices { get; }=new List<string>();
		public decimal? Minimum { get; internal set; }
		public decimal? Maximum { get; internal set; }
		public int? MinLength { get; internal set; }
		public int? MaxLength { get; internal set; }
		public string Pattern { get; internal set; }="";
		///<summary>For TextList: the kind of each line (Text, Integer, Date, TimeOfDay).</summary>
		public WorkflowFieldKind ItemKind { get; internal set; }=WorkflowFieldKind.Text;
		///<summary>For Rows: the schema of one row.</summary>
		public JsonObject? ItemSchema { get; internal set; }
		///<summary>For a read-only field: why it cannot be edited ("" for one the schema marks read-only).</summary>
		public string ReadOnlyReason { get; internal set; }="";
		///<summary>For ReferenceList: the catalog's record kind ("Carrier", "Definition:TaskPriorities").</summary>
		public string Reference { get; internal set; }="";

		public string Text { get; set; }="";
		public bool IsChecked { get; set; }
		public List<string> ListSelected { get; set; }=new List<string>();
		public List<JsonObject> ListRows { get; set; }=new List<JsonObject>();
		///<summary>For ReferenceList: the records' numbers, as listed.</summary>
		public List<long> ListNums { get; set; }=new List<long>();
		public bool IsChanged { get; set; }

		///<summary>Whether the user can change it.</summary>
		public bool IsEditable {
			get {
				return !IsReadOnly && Kind!=WorkflowFieldKind.Group && Kind!=WorkflowFieldKind.ReadOnlyJson;
			}
		}

		///<summary>The dotted path ("Trigger.Schedule.Kind").</summary>
		public string Path {
			get {
				return string.Join(".",Segments);
			}
		}
	}

	///<summary>Builds the fields of a JSON Schema for a value, and the value back from what the user typed (TryBuild), keeping every member the
	///schema does not name. Bounded: at most MaxFields fields, groups inline to MaxDepth levels, $ref followed at most MaxRefHops times and only
	///inside the schema; a pattern longer than MaxPatternLength or slower than PatternTimeout is not checked here (the API checks it).</summary>
	public sealed class WorkflowForm {
		public const int MaxDepth=3;
		public const int MaxFields=500;
		public const int MaxRefHops=20;
		public const int MaxPatternLength=500;
		public const int MaxJsonShown=2000;
		public static readonly TimeSpan PatternTimeout=TimeSpan.FromMilliseconds(100);
		///<summary>The pattern of a time of day the specification uses (WorkflowSchedule.Times, WorkflowQuietHours).</summary>
		public const string PatternTimeOfDay="^([01][0-9]|2[0-3]):[0-5][0-9]$";
		private static readonly Regex _regexDuration=new Regex(@"^(\d{1,5}):([0-5]\d)(?::([0-5]\d))?$",RegexOptions.CultureInvariant,PatternTimeout);
		private static readonly Regex _regexTime=new Regex(@"^(\d{1,2}):([0-5]\d)$",RegexOptions.CultureInvariant,PatternTimeout);
		private readonly JsonObject _jsonObjectSchemaRoot;
		private readonly JsonObject _jsonObjectValue;
		private readonly WorkflowTime _workflowTime;
		private bool _isTruncated;

		public List<WorkflowField> ListFields { get; }=new List<WorkflowField>();

		///<summary>True when the schema had more fields than MaxFields: the rest are read-only (kept unchanged).</summary>
		public bool IsTruncated {
			get {
				return _isTruncated;
			}
		}

		///<summary>schema is a JSON Schema of an object; value is the object as it is (null: a new one, filled from the schema's defaults when
		///shown). Neither is changed; the form works on copies.</summary>
		///<param name="depthStart">How deep this form already is: 0 for a window's own form, the rows field's depth + 1 for a row's form, so groups
		///and rows windows together go at most MaxDepth deep.</param>
		public WorkflowForm(JsonObject schema,JsonObject? value,WorkflowTime workflowTime,int depthStart=0) {
			_jsonObjectSchemaRoot=schema;
			_jsonObjectValue=value==null ? new JsonObject() : (JsonObject)value.DeepClone();
			_workflowTime=workflowTime;
			AddFields(schema,_jsonObjectValue,new List<string>(),depthStart);
		}

		///<summary>The field at a dotted path, or null.</summary>
		public WorkflowField? GetField(string path) {
			return ListFields.FirstOrDefault(x => x.Path==path);
		}

		///<summary>Parses a schema text (an embedded schema of the program). Throws JsonException when it is not a JSON object.</summary>
		public static JsonObject ParseSchema(string json) {
			JsonNode? jsonNode=JsonNode.Parse(json,documentOptions:new JsonDocumentOptions { MaxDepth=64 });
			if(jsonNode is JsonObject jsonObject) {
				return jsonObject;
			}
			throw new JsonException("The schema is not an object.");
		}

		///<summary>A JsonElement (a generated type's free-form object: a job's Settings, a job type's SettingsSchema) as a JsonObject; null when it is not
		///an object.</summary>
		public static JsonObject? ToJsonObject(JsonElement? jsonElement) {
			if(jsonElement==null || jsonElement.Value.ValueKind!=JsonValueKind.Object) {
				return null;
			}
			return JsonNode.Parse(jsonElement.Value.GetRawText(),documentOptions:new JsonDocumentOptions { MaxDepth=64 }) as JsonObject;
		}

		#region Schema
		///<summary>The schema with local $refs followed and allOf merged; null when a $ref leaves the schema, loops or goes too deep.</summary>
		private JsonObject? Resolve(JsonNode? jsonNode) {
			JsonObject? jsonObject=jsonNode as JsonObject;
			for(int hops=0;jsonObject!=null && jsonObject.TryGetPropertyValue("$ref",out JsonNode? jsonNodeRef);hops++) {
				if(hops>=MaxRefHops) {
					return null;
				}
				string reference=GetString(jsonNodeRef);
				JsonObject? jsonObjectTarget=FindRef(reference);
				if(jsonObjectTarget==null) {
					return null;
				}
				if(jsonObject.Count==1) {
					jsonObject=jsonObjectTarget;
					continue;
				}
				//Siblings of $ref (title, description, default) apply over the target, as in 2020-12.
				JsonObject jsonObjectMerged=(JsonObject)jsonObjectTarget.DeepClone();
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObject) {
					if(keyValuePair.Key!="$ref") {
						jsonObjectMerged[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
				}
				jsonObject=jsonObjectMerged;
			}
			if(jsonObject==null) {
				return null;
			}
			if(jsonObject["allOf"] is JsonArray jsonArrayAllOf) {
				JsonObject jsonObjectMerged=new JsonObject();
				JsonObject jsonObjectProperties=new JsonObject();
				JsonArray jsonArrayRequired=new JsonArray();
				foreach(JsonNode? jsonNodePart in jsonArrayAllOf.Append(WithoutAllOf(jsonObject))) {
					JsonObject? jsonObjectPart=Resolve(jsonNodePart);
					if(jsonObjectPart==null) {
						return null;
					}
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectPart) {
						if(keyValuePair.Key=="properties" && keyValuePair.Value is JsonObject jsonObjectPartProperties) {
							foreach(KeyValuePair<string,JsonNode?> keyValuePairProperty in jsonObjectPartProperties) {
								jsonObjectProperties[keyValuePairProperty.Key]=keyValuePairProperty.Value?.DeepClone();
							}
						}
						else if(keyValuePair.Key=="required" && keyValuePair.Value is JsonArray jsonArrayPartRequired) {
							foreach(JsonNode? jsonNodeRequired in jsonArrayPartRequired) {
								jsonArrayRequired.Add(jsonNodeRequired?.DeepClone());
							}
						}
						else {
							jsonObjectMerged[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
						}
					}
				}
				if(jsonObjectProperties.Count>0) {
					jsonObjectMerged["properties"]=jsonObjectProperties;
				}
				if(jsonArrayRequired.Count>0) {
					jsonObjectMerged["required"]=jsonArrayRequired;
				}
				return jsonObjectMerged;
			}
			return jsonObject;
		}

		private static JsonObject WithoutAllOf(JsonObject jsonObject) {
			JsonObject jsonObjectCopy=new JsonObject();
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObject) {
				if(keyValuePair.Key!="allOf") {
					jsonObjectCopy[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
			}
			return jsonObjectCopy;
		}

		///<summary>A $ref inside the schema: "#", "#/$defs/Name", "#/definitions/Name" and deeper JSON pointers of the root. Anything else: null.</summary>
		private JsonObject? FindRef(string reference) {
			if(reference=="#") {
				return _jsonObjectSchemaRoot;
			}
			if(!reference.StartsWith("#/",StringComparison.Ordinal) || reference.Length>500) {
				return null;
			}
			JsonNode? jsonNode=_jsonObjectSchemaRoot;
			foreach(string part in reference.Substring(2).Split('/')) {
				string name=part.Replace("~1","/").Replace("~0","~");
				if(!(jsonNode is JsonObject jsonObject) || !jsonObject.TryGetPropertyValue(name,out jsonNode)) {
					return null;
				}
			}
			return jsonNode as JsonObject;
		}

		///<summary>The types a schema allows (without "null"), and whether null is allowed (type [X,"null"], an enum with null, or a oneOf/anyOf of one
		///schema and null, whose schema then replaces it).</summary>
		private JsonObject? GetEffective(JsonObject jsonObjectSchema,out List<string> listTypes,out bool isNullable) {
			isNullable=false;
			JsonObject? jsonObject=jsonObjectSchema;
			foreach(string key in new[] { "oneOf","anyOf" }) {
				if(jsonObject[key] is JsonArray jsonArrayBranches && jsonArrayBranches.Count==2) {
					List<JsonNode?> listOthers=jsonArrayBranches.Where(x => !IsNullSchema(x)).ToList();
					if(listOthers.Count==1) {
						JsonObject? jsonObjectInner=Resolve(listOthers[0]);
						if(jsonObjectInner==null) {
							listTypes=new List<string>();
							return null;
						}
						JsonObject jsonObjectCombined=(JsonObject)jsonObjectInner.DeepClone();
						foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObject) {
							if(keyValuePair.Key!=key) {
								jsonObjectCombined[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
							}
						}
						jsonObject=jsonObjectCombined;
						isNullable=true;
						break;
					}
				}
			}
			listTypes=new List<string>();
			JsonNode? jsonNodeType=jsonObject["type"];
			if(jsonNodeType is JsonArray jsonArrayTypes) {
				foreach(JsonNode? jsonNode in jsonArrayTypes) {
					listTypes.Add(GetString(jsonNode));
				}
			}
			else if(jsonNodeType!=null) {
				listTypes.Add(GetString(jsonNodeType));
			}
			if(listTypes.Remove("null")) {
				isNullable=true;
			}
			if(jsonObject["enum"] is JsonArray jsonArrayEnum && jsonArrayEnum.Any(x => x==null)) {
				isNullable=true;
			}
			if(listTypes.Count==0 && jsonObject["properties"] is JsonObject) {
				listTypes.Add("object");
			}
			if(listTypes.Count==0 && jsonObject["enum"] is JsonArray jsonArrayEnumOnly && jsonArrayEnumOnly.Count>0
				&& jsonArrayEnumOnly.All(x => x==null || (x is JsonValue jsonValue && jsonValue.TryGetValue(out string? _))))
			{
				listTypes.Add("string");
			}
			return jsonObject;
		}

		private static bool IsNullSchema(JsonNode? jsonNode) {
			return jsonNode is JsonObject jsonObject && jsonObject.Count==1 && GetString(jsonObject["type"])=="null";
		}
		#endregion Schema

		#region Fields
		private void AddFields(JsonObject jsonObjectSchema,JsonObject jsonObjectValue,List<string> listSegments,int depth) {
			JsonObject? jsonObjectResolved=Resolve(jsonObjectSchema);
			JsonObject jsonObjectProperties=jsonObjectResolved?["properties"] as JsonObject??new JsonObject();
			HashSet<string> hashSetRequired=new HashSet<string>(StringComparer.Ordinal);
			if(jsonObjectResolved?["required"] is JsonArray jsonArrayRequired) {
				foreach(JsonNode? jsonNode in jsonArrayRequired) {
					hashSetRequired.Add(GetString(jsonNode));
				}
			}
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectProperties) {
				List<string> listSegmentsField=new List<string>(listSegments) { keyValuePair.Key };
				JsonNode? jsonNodeValue=jsonObjectValue.TryGetPropertyValue(keyValuePair.Key,out JsonNode? jsonNodeFound) ? jsonNodeFound : null;
				AddField(keyValuePair.Key,keyValuePair.Value,jsonNodeValue,jsonObjectValue.ContainsKey(keyValuePair.Key),listSegmentsField,depth,
					hashSetRequired.Contains(keyValuePair.Key));
			}
			//What the value holds and the schema does not name: shown read-only, kept as it is.
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectValue) {
				if(jsonObjectProperties.ContainsKey(keyValuePair.Key)) {
					continue;
				}
				WorkflowField workflowField=NewField(keyValuePair.Key,new List<string>(listSegments) { keyValuePair.Key },depth);
				if(workflowField==null) {
					return;
				}
				workflowField.Title=keyValuePair.Key;
				workflowField.Kind=WorkflowFieldKind.ReadOnlyJson;
				workflowField.IsReadOnly=true;
				workflowField.ReadOnlyReason="This version of Open PMS does not know this setting; it is kept as it is.";
				workflowField.Text=ToJsonText(keyValuePair.Value);
			}
		}

		private WorkflowField? NewField(string name,List<string> listSegments,int depth) {
			if(ListFields.Count>=MaxFields) {
				_isTruncated=true;
				return null;
			}
			WorkflowField workflowField=new WorkflowField { Name=name,Segments=listSegments,Depth=depth };
			ListFields.Add(workflowField);
			return workflowField;
		}

		private void AddField(string name,JsonNode? jsonNodeSchema,JsonNode? jsonNodeValue,bool hasValue,List<string> listSegments,int depth,bool isRequired) {
			WorkflowField? workflowField=NewField(name,listSegments,depth);
			if(workflowField==null) {
				return;
			}
			workflowField.IsRequired=isRequired;
			workflowField.Title=name;
			JsonObject? jsonObjectResolved=Resolve(jsonNodeSchema);
			List<string> listTypes=new List<string>();
			bool isNullable=false;
			JsonObject? jsonObjectSchema=null;
			if(jsonObjectResolved!=null) {
				jsonObjectSchema=GetEffective(jsonObjectResolved,out listTypes,out isNullable);
			}
			if(jsonObjectSchema==null) {
				SetReadOnlyJson(workflowField,jsonNodeValue,"Open PMS cannot draw this setting; it is kept as it is.");
				return;
			}
			workflowField.IsNullable=isNullable;
			string title=GetString(jsonObjectSchema["title"]);
			workflowField.Title=title!="" ? ApiTransport.CleanText(title,120) : name;
			workflowField.Description=ApiTransport.CleanText(GetString(jsonObjectSchema["description"]),1000);
			workflowField.IsReadOnly=GetBool(jsonObjectSchema["readOnly"]);
			workflowField.Minimum=GetDecimal(jsonObjectSchema["minimum"]);
			workflowField.Maximum=GetDecimal(jsonObjectSchema["maximum"]);
			workflowField.MinLength=GetInt(jsonObjectSchema["minLength"]);
			workflowField.MaxLength=GetInt(jsonObjectSchema["maxLength"]);
			string pattern=GetString(jsonObjectSchema["pattern"]);
			workflowField.Pattern=pattern.Length<=MaxPatternLength ? pattern : "";
			JsonNode? jsonNodeShown=hasValue ? jsonNodeValue : jsonObjectSchema["default"];
			if(listTypes.Count!=1) {
				SetReadOnlyJson(workflowField,jsonNodeValue,"Open PMS cannot draw this setting; it is kept as it is.");
				return;
			}
			string type=listTypes[0];
			if(type=="array" && GetString(jsonObjectSchema[WorkflowSettingsCatalog.SettingTypeKeyword])==WorkflowSettingsCatalog.SettingTypeReferenceList) {
				//SEAT-DATE-3: the records' numbers, for Edit Setting; a value that is not a list of whole numbers is kept as it is.
				JsonNode jsonNodeNums=jsonNodeShown??new JsonArray();
				if(!(jsonNodeNums is JsonArray jsonArrayNums) || jsonArrayNums.Any(x => !(x is JsonValue jsonValueNum && jsonValueNum.TryGetValue(out long _)))) {
					SetReadOnlyJson(workflowField,jsonNodeValue,"This setting is not what its description says; it is kept as it is.");
					return;
				}
				workflowField.Kind=WorkflowFieldKind.ReferenceList;
				workflowField.Reference=ApiTransport.CleanText(GetString(jsonObjectSchema[WorkflowSettingsCatalog.ReferenceKeyword]),100);
				workflowField.ListNums=jsonArrayNums.Select(x => x!.GetValue<long>()).ToList();
				return;
			}
			if(type=="array" && GetString(jsonObjectSchema[WorkflowSettingsCatalog.SettingTypeKeyword])==ProcedureCodeGroupsEditor.TypeName) {
				//SEAT-DATE-3: the groups as they are, for the code groups window; a value of another shape is kept as it is.
				if(!ProcedureCodeGroupsEditor.IsValue(jsonNodeShown??new JsonArray())) {
					SetReadOnlyJson(workflowField,jsonNodeValue,"This setting is not what its description says; it is kept as it is.");
					return;
				}
				workflowField.Kind=WorkflowFieldKind.ProcedureCodeGroups;
				workflowField.ListRows=(jsonNodeShown as JsonArray??new JsonArray()).Select(x => (JsonObject)x!.DeepClone()).ToList();
				return;
			}
			if(jsonObjectSchema["enum"] is JsonArray jsonArrayEnum && type=="string") {
				workflowField.Kind=WorkflowFieldKind.Choice;
				workflowField.ListChoices.AddRange(GetEnumStrings(jsonArrayEnum));
				workflowField.Text=GetString(jsonNodeShown);
				return;
			}
			switch(type) {
				case "string":
					SetStringKind(workflowField,jsonObjectSchema,name);
					workflowField.Text=FormatScalar(workflowField.Kind,jsonNodeShown);
					SetReadOnlyWithoutZone(workflowField);
					return;
				case "integer":
					workflowField.Kind=WorkflowFieldKind.Integer;
					//API-SET-1: a schema drawn from the settings catalog names the record kind (x-opms-reference); others go by the property's name.
					string reference=GetString(jsonObjectSchema[WorkflowSettingsCatalog.ReferenceKeyword]);
					workflowField.ReferenceKind=reference!="" ? WorkflowSettingsCatalog.GetReferenceKind(reference) : GetReferenceKind(name);
					if(workflowField.ReferenceKind!=WorkflowReferenceKind.None) {
						workflowField.Kind=WorkflowFieldKind.Reference;
					}
					workflowField.Text=FormatScalar(WorkflowFieldKind.Integer,jsonNodeShown);
					return;
				case "number":
					workflowField.Kind=WorkflowFieldKind.Number;
					workflowField.Text=FormatScalar(WorkflowFieldKind.Number,jsonNodeShown);
					return;
				case "boolean":
					workflowField.Kind=WorkflowFieldKind.Boolean;
					workflowField.IsChecked=GetBool(jsonNodeShown);
					return;
				case "array":
					SetArrayKind(workflowField,jsonObjectSchema,jsonNodeShown,jsonNodeValue);
					if(workflowField.Kind==WorkflowFieldKind.Rows && depth>=MaxDepth) {
						SetReadOnlyJson(workflowField,jsonNodeValue,"Open PMS cannot draw this setting; it is kept as it is.");
					}
					SetReadOnlyWithoutZone(workflowField);
					return;
				case "object":
					JsonObject? jsonObjectProperties=jsonObjectSchema["properties"] as JsonObject;
					if(jsonObjectProperties==null || jsonObjectProperties.Count==0 || depth>=MaxDepth) {
						SetReadOnlyJson(workflowField,jsonNodeValue,"Open PMS cannot draw this setting; it is kept as it is.");
						return;
					}
					if(jsonNodeValue!=null && !(jsonNodeValue is JsonObject)) {
						SetReadOnlyJson(workflowField,jsonNodeValue,"This setting is not what its description says; it is kept as it is.");
						return;
					}
					workflowField.Kind=WorkflowFieldKind.Group;
					AddFields(jsonObjectSchema,jsonNodeValue as JsonObject??new JsonObject(),listSegments,depth+1);
					return;
			}
			SetReadOnlyJson(workflowField,jsonNodeValue,"Open PMS cannot draw this setting; it is kept as it is.");
		}

		///<summary>A time of day is practice time; when this computer does not know the practice's zone it cannot be placed, so it is read-only.</summary>
		private void SetReadOnlyWithoutZone(WorkflowField workflowField) {
			if(_workflowTime.IsZoneKnown) {
				return;
			}
			if(workflowField.Kind==WorkflowFieldKind.TimeOfDay || (workflowField.Kind==WorkflowFieldKind.TextList && workflowField.ItemKind==WorkflowFieldKind.TimeOfDay)) {
				workflowField.IsReadOnly=true;
				workflowField.ReadOnlyReason=WorkflowTime.MessageZoneUnknown;
			}
		}

		private static void SetReadOnlyJson(WorkflowField workflowField,JsonNode? jsonNodeValue,string reason) {
			workflowField.Kind=WorkflowFieldKind.ReadOnlyJson;
			workflowField.IsReadOnly=true;
			workflowField.ReadOnlyReason=reason;
			workflowField.Text=ToJsonText(jsonNodeValue);
		}

		private static void SetStringKind(WorkflowField workflowField,JsonObject jsonObjectSchema,string name) {
			string format=GetString(jsonObjectSchema["format"]);
			if(GetString(jsonObjectSchema[WorkflowSettingsCatalog.TextFormatKeyword])==ApiSettingColor.FormatName) {
				workflowField.Kind=WorkflowFieldKind.Color;
			}
			else if(format=="date-time") {
				workflowField.Kind=WorkflowFieldKind.DateTime;
			}
			else if(format=="date") {
				workflowField.Kind=WorkflowFieldKind.Date;
			}
			else if(format=="duration-hms") {
				workflowField.Kind=WorkflowFieldKind.Duration;
			}
			else if(workflowField.Pattern==PatternTimeOfDay) {
				workflowField.Kind=WorkflowFieldKind.TimeOfDay;
			}
			else if((workflowField.MaxLength??0)>255 || GetBool(jsonObjectSchema["x-opms-multiline"])) {
				workflowField.Kind=WorkflowFieldKind.TextMultiline;
			}
			else {
				workflowField.Kind=WorkflowFieldKind.Text;
			}
		}

		private void SetArrayKind(WorkflowField workflowField,JsonObject jsonObjectSchema,JsonNode? jsonNodeShown,JsonNode? jsonNodeValue) {
			JsonObject? jsonObjectItems=Resolve(jsonObjectSchema["items"]);
			if(jsonObjectItems==null || (jsonNodeValue!=null && !(jsonNodeValue is JsonArray))) {
				SetReadOnlyJson(workflowField,jsonNodeValue,"Open PMS cannot draw this setting; it is kept as it is.");
				return;
			}
			JsonObject? jsonObjectItem=GetEffective(jsonObjectItems,out List<string> listItemTypes,out bool isItemNullable);
			JsonArray jsonArrayShown=jsonNodeShown as JsonArray??new JsonArray();
			if(jsonObjectItem==null || listItemTypes.Count!=1 || isItemNullable) {
				SetReadOnlyJson(workflowField,jsonNodeValue,"Open PMS cannot draw this setting; it is kept as it is.");
				return;
			}
			string itemType=listItemTypes[0];
			if(itemType=="string" && jsonObjectItem["enum"] is JsonArray jsonArrayEnum) {
				workflowField.Kind=WorkflowFieldKind.Choices;
				workflowField.ListChoices.AddRange(GetEnumStrings(jsonArrayEnum));
				workflowField.ListSelected=jsonArrayShown.Select(x => GetString(x)).Where(x => x!="").ToList();
				return;
			}
			if(itemType=="string" || itemType=="integer") {
				workflowField.Kind=WorkflowFieldKind.TextList;
				string format=GetString(jsonObjectItem["format"]);
				string pattern=GetString(jsonObjectItem["pattern"]);
				workflowField.ItemKind=itemType=="integer" ? WorkflowFieldKind.Integer
					: format=="date" ? WorkflowFieldKind.Date
					: pattern==PatternTimeOfDay ? WorkflowFieldKind.TimeOfDay
					: WorkflowFieldKind.Text;
				if(workflowField.ItemKind==WorkflowFieldKind.Text && pattern.Length<=MaxPatternLength) {
					workflowField.Pattern=pattern;
				}
				if(itemType=="integer") {
					workflowField.Minimum=GetDecimal(jsonObjectItem["minimum"]);
					workflowField.Maximum=GetDecimal(jsonObjectItem["maximum"]);
				}
				workflowField.Text=string.Join(Environment.NewLine,jsonArrayShown.Select(x => FormatScalar(workflowField.ItemKind,x)));
				return;
			}
			if(itemType=="object" && jsonObjectItem["properties"] is JsonObject) {
				if(jsonArrayShown.Any(x => !(x is JsonObject))) {
					SetReadOnlyJson(workflowField,jsonNodeValue,"This setting is not what its description says; it is kept as it is.");
					return;
				}
				workflowField.Kind=WorkflowFieldKind.Rows;
				workflowField.ItemSchema=MakeStandalone(jsonObjectItem);
				workflowField.ListRows=jsonArrayShown.Select(x => (JsonObject)x!.DeepClone()).ToList();
				return;
			}
			SetReadOnlyJson(workflowField,jsonNodeValue,"Open PMS cannot draw this setting; it is kept as it is.");
		}

		///<summary>A sub-schema that can stand alone for a row's form: the root's $defs and definitions come with it, so its $refs still resolve.</summary>
		private JsonObject MakeStandalone(JsonObject jsonObjectSchema) {
			JsonObject jsonObjectCopy=(JsonObject)jsonObjectSchema.DeepClone();
			foreach(string key in new[] { "$defs","definitions" }) {
				if(_jsonObjectSchemaRoot[key] is JsonObject jsonObjectDefs && !jsonObjectCopy.ContainsKey(key)) {
					jsonObjectCopy[key]=jsonObjectDefs.DeepClone();
				}
			}
			return jsonObjectCopy;
		}

		///<summary>The program's records a number names, by the property's name (the specification's own names).</summary>
		public static WorkflowReferenceKind GetReferenceKind(string name) {
			switch(name) {
				case "ClinicNum":
					return WorkflowReferenceKind.Clinic;
				case "TaskListNum":
					return WorkflowReferenceKind.TaskList;
				case "PriorityDefNum":
					return WorkflowReferenceKind.TaskPriority;
				case "TemplateNum":
					return WorkflowReferenceKind.Template;
				case "JobNum":
					return WorkflowReferenceKind.Job;
			}
			if(name.EndsWith("UserNum",StringComparison.Ordinal)) {
				return WorkflowReferenceKind.User;
			}
			return WorkflowReferenceKind.None;
		}

		private static List<string> GetEnumStrings(JsonArray jsonArrayEnum) {
			return jsonArrayEnum.Where(x => x!=null).Select(x => ApiTransport.CleanText(GetString(x),100)).Where(x => x!="").Distinct().Take(200).ToList();
		}
		#endregion Fields

		#region Text
		///<summary>A value as the user reads it in a field of the kind.</summary>
		private string FormatScalar(WorkflowFieldKind workflowFieldKind,JsonNode? jsonNode) {
			if(jsonNode==null) {
				return "";
			}
			switch(workflowFieldKind) {
				case WorkflowFieldKind.Integer:
					return jsonNode is JsonValue jsonValueLong && jsonValueLong.TryGetValue(out long valueLong) ? valueLong.ToString(CultureInfo.CurrentCulture) : "";
				case WorkflowFieldKind.Number:
					return jsonNode is JsonValue jsonValueDecimal && jsonValueDecimal.TryGetValue(out decimal valueDecimal)
						? valueDecimal.ToString(CultureInfo.CurrentCulture) : "";
				case WorkflowFieldKind.Date:
					string textDate=GetString(jsonNode);
					return DateTime.TryParseExact(textDate,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime date)
						? date.ToString("d",CultureInfo.CurrentCulture) : textDate;
				case WorkflowFieldKind.DateTime:
					string textDateTime=GetString(jsonNode);
					return DateTimeOffset.TryParse(textDateTime,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out DateTimeOffset dateTimeOffset)
						? _workflowTime.FormatForEntry(dateTimeOffset) : textDateTime;
			}
			return GetString(jsonNode);
		}

		///<summary>The JSON text of a value, at most MaxJsonShown characters, for a read-only field.</summary>
		public static string ToJsonText(JsonNode? jsonNode) {
			string text=jsonNode==null ? "" : jsonNode.ToJsonString();
			if(text.Length>MaxJsonShown) {
				text=text.Substring(0,MaxJsonShown)+"...";
			}
			return text;
		}

		///<summary>A one-line summary of a row for the rows window: its first three simple values, "; " between.</summary>
		public static string GetRowSummary(JsonObject jsonObjectRow) {
			List<string> listParts=new List<string>();
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectRow) {
				if(keyValuePair.Value is JsonValue jsonValue) {
					string text=jsonValue.ToString();
					if(text!="") {
						listParts.Add(keyValuePair.Key+" "+ApiTransport.CleanText(text,60));
					}
				}
				if(listParts.Count==3) {
					break;
				}
			}
			return string.Join("; ",listParts);
		}
		#endregion Text

		#region Build
		///<summary>The value with what the user typed: every editable field set (an empty one removed, or null where the schema allows null and the
		///value had it), groups made where a field in them has a value, every other member kept. False with the problems (each "Title: what is
		///wrong") when a field does not pass the schema's checks.</summary>
		public bool TryBuild(out JsonObject jsonObjectResult,out List<string> listProblems) {
			listProblems=new List<string>();
			jsonObjectResult=(JsonObject)_jsonObjectValue.DeepClone();
			List<WorkflowField> listRequiredEmpty=new List<WorkflowField>();
			foreach(WorkflowField workflowField in ListFields) {
				if(!workflowField.IsEditable) {
					continue;
				}
				if((workflowField.Kind==WorkflowFieldKind.ProcedureCodeGroups || workflowField.Kind==WorkflowFieldKind.ReferenceList) && !workflowField.IsChanged) {
					continue;//SEAT-DATE-3: the code groups or records not edited: kept exactly as they came
				}
				if(workflowField.Kind==WorkflowFieldKind.Color && !workflowField.IsChanged) {
					continue;//kept as it came, also where it is not a colour
				}
				string problem=TryGetNode(workflowField,out JsonNode? jsonNode,out bool isEmpty);
				if(problem!="") {
					listProblems.Add(workflowField.Title+": "+problem);
					continue;
				}
				if(isEmpty) {
					if(workflowField.IsRequired) {
						listRequiredEmpty.Add(workflowField);
						continue;
					}
					if(!workflowField.IsChanged) {
						continue;//not typed and not changed: as it was (absent, or the default the server applies)
					}
					if(workflowField.IsNullable) {
						SetAt(jsonObjectResult,workflowField.Segments,null,isRemove:false);
					}
					else {
						SetAt(jsonObjectResult,workflowField.Segments,null,isRemove:true);
					}
					continue;
				}
				if(!workflowField.IsChanged && !HasAt(_jsonObjectValue,workflowField.Segments)) {
					continue;//a default shown, not changed: left for the server to apply
				}
				SetAt(jsonObjectResult,workflowField.Segments,jsonNode,isRemove:false);
			}
			//A required field is required only where its object is there: a group left empty (an optional object not given) asks for nothing.
			foreach(WorkflowField workflowField in listRequiredEmpty) {
				List<string> listParent=workflowField.Segments.Take(workflowField.Segments.Count-1).ToList();
				if(listParent.Count==0 || HasAt(jsonObjectResult,listParent)) {
					listProblems.Add(workflowField.Title+": is required.");
				}
			}
			return listProblems.Count==0;
		}

		///<summary>For a partial update ("only the fields sent change"): the members of the form's object whose fields were changed, each whole as
		///TryBuild made it (a group with every member, known or not). Empty when nothing changed.</summary>
		public bool TryBuildChanges(out JsonObject jsonObjectChanges,out List<string> listProblems) {
			jsonObjectChanges=new JsonObject();
			if(!TryBuild(out JsonObject jsonObjectFull,out listProblems)) {
				return false;
			}
			HashSet<string> hashSetTop=new HashSet<string>(ListFields.Where(x => x.IsEditable && x.IsChanged).Select(x => x.Segments[0]),StringComparer.Ordinal);
			foreach(string name in hashSetTop) {
				//A field that may not be null and was emptied cannot be unset by a partial update: it is not sent (the API keeps its value).
				if(jsonObjectFull.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
					jsonObjectChanges[name]=jsonNode?.DeepClone();
				}
			}
			return true;
		}

		///<summary>The JSON value of a field from what was typed; "" or what is wrong. isEmpty: nothing typed (or picked).</summary>
		private string TryGetNode(WorkflowField workflowField,out JsonNode? jsonNode,out bool isEmpty) {
			jsonNode=null;
			isEmpty=false;
			string text=(workflowField.Text??"").Trim();
			switch(workflowField.Kind) {
				case WorkflowFieldKind.Boolean:
					jsonNode=JsonValue.Create(workflowField.IsChecked);
					return "";
				case WorkflowFieldKind.Choices:
					List<string> listUnknown=workflowField.ListSelected.Where(x => !workflowField.ListChoices.Contains(x)).ToList();
					if(listUnknown.Count>0) {
						return "not one of the choices: "+string.Join(", ",listUnknown)+".";
					}
					JsonArray jsonArrayChoices=new JsonArray();
					foreach(string choice in workflowField.ListChoices.Where(x => workflowField.ListSelected.Contains(x))) {
						jsonArrayChoices.Add(choice);
					}
					jsonNode=jsonArrayChoices;
					return "";
				case WorkflowFieldKind.Rows:
				case WorkflowFieldKind.ProcedureCodeGroups:
					JsonArray jsonArrayRows=new JsonArray();
					foreach(JsonObject jsonObjectRow in workflowField.ListRows) {
						jsonArrayRows.Add(jsonObjectRow.DeepClone());
					}
					jsonNode=jsonArrayRows;
					return "";
				case WorkflowFieldKind.ReferenceList:
					jsonNode=new JsonArray(workflowField.ListNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
					return "";
				case WorkflowFieldKind.TextList:
					return TryGetList(workflowField,out jsonNode);
			}
			if(text=="") {
				if(workflowField.Kind==WorkflowFieldKind.Color && !workflowField.IsNullable) {
					return ApiSettingColor.Problem;
				}
				isEmpty=true;
				return "";
			}
			return TryGetScalar(workflowField,workflowField.Kind,text,out jsonNode);
		}

		private string TryGetList(WorkflowField workflowField,out JsonNode? jsonNode) {
			JsonArray jsonArray=new JsonArray();
			jsonNode=jsonArray;
			string[] arrayLines=(workflowField.Text??"").Split(new[] { "\r\n","\n" },StringSplitOptions.None);
			foreach(string line in arrayLines.Select(x => x.Trim()).Where(x => x!="")) {
				string problem=TryGetScalar(workflowField,workflowField.ItemKind,line,out JsonNode? jsonNodeItem);
				if(problem!="") {
					return "\""+line+"\": "+problem;
				}
				jsonArray.Add(jsonNodeItem);
			}
			return "";
		}

		private string TryGetScalar(WorkflowField workflowField,WorkflowFieldKind workflowFieldKind,string text,out JsonNode? jsonNode) {
			jsonNode=null;
			switch(workflowFieldKind) {
				case WorkflowFieldKind.Integer:
				case WorkflowFieldKind.Reference:
					if(!long.TryParse(text,NumberStyles.Integer,workflowFieldKind==WorkflowFieldKind.Reference ? CultureInfo.InvariantCulture : CultureInfo.CurrentCulture,
						out long valueLong))
					{
						return "a whole number is needed.";
					}
					string problemLong=CheckRange(workflowField,valueLong);
					if(problemLong!="") {
						return problemLong;
					}
					jsonNode=JsonValue.Create(valueLong);
					return "";
				case WorkflowFieldKind.Number:
					if(!decimal.TryParse(text,NumberStyles.Number,CultureInfo.CurrentCulture,out decimal valueDecimal)) {
						return "a number is needed.";
					}
					string problemDecimal=CheckRange(workflowField,valueDecimal);
					if(problemDecimal!="") {
						return problemDecimal;
					}
					jsonNode=JsonValue.Create(valueDecimal);
					return "";
				case WorkflowFieldKind.Choice:
					if(!workflowField.ListChoices.Contains(text)) {
						return "not one of the choices.";
					}
					jsonNode=JsonValue.Create(text);
					return "";
				case WorkflowFieldKind.Color:
					string? color=ApiSettingColor.Normalize(text,GetString(GetAt(_jsonObjectValue,workflowField.Segments)));
					if(color==null) {
						return ApiSettingColor.Problem;
					}
					jsonNode=JsonValue.Create(color);
					return "";
				case WorkflowFieldKind.Duration:
					string? duration=NormalizeDuration(text);
					if(duration==null) {
						return "a duration such as 72:00:00 (hours:minutes:seconds) is needed.";
					}
					jsonNode=JsonValue.Create(duration);
					return "";
				case WorkflowFieldKind.TimeOfDay:
					string? time=NormalizeTimeOfDay(text);
					if(time==null) {
						return "a time of day such as 08:00 is needed.";
					}
					jsonNode=JsonValue.Create(time);
					return "";
				case WorkflowFieldKind.Date:
					if(!DateTime.TryParse(text,CultureInfo.CurrentCulture,DateTimeStyles.None,out DateTime date)) {
						return "a date is needed.";
					}
					jsonNode=JsonValue.Create(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
					return "";
				case WorkflowFieldKind.DateTime:
					DateTimeOffset? dateTimeOffset=_workflowTime.ParseEntry(text);
					if(dateTimeOffset==null) {
						return "a date and time is needed.";
					}
					jsonNode=JsonValue.Create(dateTimeOffset.Value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture));
					return "";
			}
			//Text
			if(workflowField.MinLength!=null && text.Length<workflowField.MinLength) {
				return "at least "+workflowField.MinLength+" characters are needed.";
			}
			if(workflowField.MaxLength!=null && text.Length>workflowField.MaxLength) {
				return "at most "+workflowField.MaxLength+" characters.";
			}
			if(workflowField.Pattern!="" && !IsPatternMatch(workflowField.Pattern,text)) {
				return "not in the form the API expects.";
			}
			jsonNode=JsonValue.Create(text);
			return "";
		}

		private static string CheckRange(WorkflowField workflowField,decimal value) {
			if(workflowField.Minimum!=null && value<workflowField.Minimum) {
				return "at least "+workflowField.Minimum.Value.ToString(CultureInfo.CurrentCulture)+".";
			}
			if(workflowField.Maximum!=null && value>workflowField.Maximum) {
				return "at most "+workflowField.Maximum.Value.ToString(CultureInfo.CurrentCulture)+".";
			}
			return "";
		}

		///<summary>Whether text matches the schema's pattern; true when the pattern cannot be used here (invalid in .NET, or too slow): the API checks it.</summary>
		public static bool IsPatternMatch(string pattern,string text) {
			try {
				return Regex.IsMatch(text,pattern,RegexOptions.ECMAScript,PatternTimeout);
			}
			catch(ArgumentException) {
				return true;
			}
			catch(RegexMatchTimeoutException) {
				return true;
			}
		}

		///<summary>"72:00:00" from "72:00:00", "72:00" or "1:30"; null when it is not a duration.</summary>
		public static string? NormalizeDuration(string text) {
			Match match=_regexDuration.Match(text.Trim());
			if(!match.Success) {
				return null;
			}
			int hours=int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
			string seconds=match.Groups[3].Success ? match.Groups[3].Value : "00";
			return hours.ToString("00",CultureInfo.InvariantCulture)+":"+match.Groups[2].Value+":"+seconds;
		}

		///<summary>"08:00" from "8:00" or "08:00"; null when it is not a time of day.</summary>
		public static string? NormalizeTimeOfDay(string text) {
			Match match=_regexTime.Match(text.Trim());
			if(!match.Success) {
				return null;
			}
			int hours=int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
			if(hours>23) {
				return null;
			}
			return hours.ToString("00",CultureInfo.InvariantCulture)+":"+match.Groups[2].Value;
		}
		#endregion Build

		#region Json
		private static bool HasAt(JsonObject jsonObject,IReadOnlyList<string> listSegments) {
			JsonObject? jsonObjectCur=jsonObject;
			for(int i=0;i<listSegments.Count;i++) {
				if(jsonObjectCur==null || !jsonObjectCur.TryGetPropertyValue(listSegments[i],out JsonNode? jsonNode)) {
					return false;
				}
				if(i==listSegments.Count-1) {
					return true;
				}
				jsonObjectCur=jsonNode as JsonObject;
			}
			return false;
		}

		private static JsonNode? GetAt(JsonObject jsonObject,IReadOnlyList<string> listSegments) {
			JsonNode? jsonNode=jsonObject;
			foreach(string segment in listSegments) {
				if(!(jsonNode is JsonObject jsonObjectCur) || !jsonObjectCur.TryGetPropertyValue(segment,out jsonNode)) {
					return null;
				}
			}
			return jsonNode;
		}

		private static void SetAt(JsonObject jsonObject,IReadOnlyList<string> listSegments,JsonNode? jsonNode,bool isRemove) {
			JsonObject jsonObjectCur=jsonObject;
			for(int i=0;i<listSegments.Count-1;i++) {
				if(!(jsonObjectCur[listSegments[i]] is JsonObject jsonObjectNext)) {
					if(isRemove) {
						return;
					}
					jsonObjectNext=new JsonObject();
					jsonObjectCur[listSegments[i]]=jsonObjectNext;
				}
				jsonObjectCur=jsonObjectNext;
			}
			string name=listSegments[listSegments.Count-1];
			if(isRemove) {
				jsonObjectCur.Remove(name);
				return;
			}
			jsonObjectCur[name]=jsonNode;
		}

		internal static string GetString(JsonNode? jsonNode) {
			if(jsonNode is JsonValue jsonValue) {
				if(jsonValue.TryGetValue(out string? text)) {
					return text??"";
				}
				return jsonValue.ToJsonString();
			}
			return "";
		}

		private static bool GetBool(JsonNode? jsonNode) {
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out bool value) && value;
		}

		private static decimal? GetDecimal(JsonNode? jsonNode) {
			if(jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out decimal value)) {
				return value;
			}
			return null;
		}

		private static int? GetInt(JsonNode? jsonNode) {
			if(jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out int value)) {
				return value;
			}
			return null;
		}
		#endregion Json
	}
}
