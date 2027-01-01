// API-SET-1 (docs/specs/api-practice-settings.md, section 3): the Workflow window's Settings tab, its "Alert task" section, drawn from the OpenPMS API's
// settings catalog (part Workflow) rather than a schema compiled into the program. The section keeps its approved look, the schema form of the other
// sections (WorkflowForm): this class turns the catalog's rows into a JSON Schema for it (each group a titled object, each entry a field named by its
// key's last word, the record it names in x-opms-reference), the values into the form's object, and what the user changed back into the keys to
// send. An entry the user may not change (its permission) or this build cannot draw is read only; Derived entries say where they are set.
// SEAT-DATE-3: a ProcedureCodeGroups entry is an array field marked x-opms-setting-type, drawn as its summary with the code groups window; a
// ReferenceList entry of a kind this build picks (Carrier, for the claims dated on the seat) is an array field marked the same way, its kind in
// x-opms-reference, drawn as the records' names and edited in Edit Setting (EditReferenceList); one of a kind this build does not know stays read only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>A catalog section as a WorkflowForm schema and value, and the form's edits as the catalog's changed keys.</summary>
	public sealed class WorkflowSettingsCatalog {
		///<summary>The schema keyword naming the catalog's ReferenceKind of an integer field ("TaskList", "User", "Clinic", "Definition:TaskPriorities").
		///</summary>
		public const string ReferenceKeyword="x-opms-reference";
		///<summary>SEAT-DATE-3: the schema keyword naming the catalog's Type of an array field the form draws as a kind of its own
		///("ProcedureCodeGroups").</summary>
		public const string SettingTypeKeyword="x-opms-setting-type";
		///<summary>The schema keyword naming the catalog's TextFormat of a text ("Color"; docs/specs/api-practice-settings.md, section 3.1).</summary>
		public const string TextFormatKeyword="x-opms-text-format";
		///<summary>SEAT-DATE-3: the value of SettingTypeKeyword for a ReferenceList entry.</summary>
		public const string SettingTypeReferenceList="ReferenceList";
		private readonly ApiSettingsEditor _apiSettingsEditor;
		private readonly Dictionary<string,string> _dictPathKeys=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>The section's rows, for the save's refusal in staff words (GetSaveProblem).</summary>
		public ApiSettingsEditor Editor {
			get {
				return _apiSettingsEditor;
			}
		}

		public JsonObject Schema { get; }
		public JsonObject Value { get; }
		///<summary>Whether any field can be changed by this user (else Save is off).</summary>
		public bool CanEdit { get; }

		///<summary>funcIsAllowed(permission name): whether the user holds the entry's permission ("" always allowed).</summary>
		public WorkflowSettingsCatalog(ApiSettingsEditor apiSettingsEditor,DateTimeOffset? dateTimeModified,Func<string,bool> funcIsAllowed) {
			_apiSettingsEditor=apiSettingsEditor;
			JsonObject jsonObjectProperties=new JsonObject();
			Value=new JsonObject();
			bool canEdit=false;
			int indexGroup=0;
			foreach(string group in apiSettingsEditor.Groups) {
				//What the user may not read is not in the answer: left out, and never sent (section 3.2).
				List<ApiSettingRow> listRows=apiSettingsEditor.Rows.Where(x => x.Group==group && (x.ReadPermission=="" || funcIsAllowed(x.ReadPermission))).ToList();
				if(listRows.Count==0) {
					continue;
				}
				JsonObject jsonObjectTarget=jsonObjectProperties;
				JsonObject jsonObjectValueTarget=Value;
				string prefix="";
				if(group!="") {
					string nameGroup="Group"+indexGroup;
					indexGroup++;
					JsonObject jsonObjectGroupProperties=new JsonObject();
					jsonObjectProperties[nameGroup]=new JsonObject { ["type"]="object",["title"]=group,["properties"]=jsonObjectGroupProperties };
					JsonObject jsonObjectGroupValue=new JsonObject();
					Value[nameGroup]=jsonObjectGroupValue;
					jsonObjectTarget=jsonObjectGroupProperties;
					jsonObjectValueTarget=jsonObjectGroupValue;
					prefix=nameGroup+".";
				}
				foreach(ApiSettingRow apiSettingRow in listRows) {
					string name=GetPropertyName(apiSettingRow.Key);
					if(jsonObjectTarget.ContainsKey(name) || name=="DateTimeModified") {
						name=apiSettingRow.Key.Replace('.','_');
					}
					bool isAllowed=apiSettingRow.Permission=="" || funcIsAllowed(apiSettingRow.Permission);
					JsonObject jsonObjectField=MakeField(apiSettingRow,isAllowed,apiSettingsEditor.References);
					if(!(jsonObjectField["readOnly"] is JsonValue jsonValueReadOnly && jsonValueReadOnly.TryGetValue(out bool isReadOnly) && isReadOnly)) {
						canEdit=true;
					}
					jsonObjectTarget[name]=jsonObjectField;
					jsonObjectValueTarget[name]=apiSettingRow.Value?.DeepClone();
					_dictPathKeys[prefix+name]=apiSettingRow.Key;
				}
			}
			jsonObjectProperties["DateTimeModified"]=new JsonObject { ["type"]=new JsonArray("string","null"),["format"]="date-time",["readOnly"]=true,
				["title"]="Last changed" };
			Value["DateTimeModified"]=dateTimeModified==null ? null : JsonValue.Create(dateTimeModified.Value.ToString("o",System.Globalization.CultureInfo.InvariantCulture));
			Schema=new JsonObject { ["type"]="object",["properties"]=jsonObjectProperties };
			CanEdit=canEdit;
		}

		///<summary>A key's last word ("Workflow.AlertTask.Delay" is "Delay"), which also names the record kind for the form's older schemas.</summary>
		public static string GetPropertyName(string key) {
			int index=key.LastIndexOf('.');
			return index<0 ? key : key.Substring(index+1);
		}

		///<summary>The catalog's ReferenceKind (and definition category) as the form's picker; None for what the form does not pick.</summary>
		public static WorkflowReferenceKind GetReferenceKind(string reference) {
			switch(reference) {
				case "User":
					return WorkflowReferenceKind.User;
				case "Clinic":
					return WorkflowReferenceKind.Clinic;
				case "TaskList":
					return WorkflowReferenceKind.TaskList;
				case "Definition:TaskPriorities":
					return WorkflowReferenceKind.TaskPriority;
			}
			return WorkflowReferenceKind.None;
		}

		private static JsonObject MakeField(ApiSettingRow apiSettingRow,bool isAllowed,ApiSettingReferences apiSettingReferences) {
			JsonObject jsonObjectField=new JsonObject { ["title"]=apiSettingRow.Label };
			string description=apiSettingRow.Description;
			bool isReadOnly=apiSettingRow.IsReadOnly || !isAllowed;
			switch(apiSettingRow.Type) {
				case "Integer":
					jsonObjectField["type"]=Nullable("integer",apiSettingRow.IsNullable);
					if(apiSettingRow.Minimum!=null) {
						jsonObjectField["minimum"]=apiSettingRow.Minimum.Value;
					}
					if(apiSettingRow.Maximum!=null) {
						jsonObjectField["maximum"]=apiSettingRow.Maximum.Value;
					}
					if(apiSettingRow.Unit!="") {
						jsonObjectField["title"]=apiSettingRow.Label+" ("+apiSettingRow.Unit+")";
					}
					break;
				case "Boolean":
					jsonObjectField["type"]="boolean";
					break;
				case "Duration":
					jsonObjectField["type"]="string";
					jsonObjectField["format"]="duration-hms";
					jsonObjectField["title"]=apiSettingRow.Label+" (hours:minutes:seconds)";
					break;
				case "Text":
					jsonObjectField["type"]=Nullable("string",apiSettingRow.IsNullable);
					if(apiSettingRow.MaxLength!=null) {
						jsonObjectField["maxLength"]=apiSettingRow.MaxLength.Value;
					}
					if(apiSettingRow.Kind==ApiSettingKind.Color) {
						jsonObjectField[TextFormatKeyword]=ApiSettingColor.FormatName;
					}
					break;
				case "TextList":
					jsonObjectField["type"]="array";
					jsonObjectField["items"]=new JsonObject { ["type"]="string" };
					break;
				case "Choice":
					jsonObjectField["type"]="string";
					jsonObjectField["enum"]=new JsonArray(apiSettingRow.Choices.Select(x => (JsonNode?)JsonValue.Create(x.Key)).ToArray());
					break;
				case "Weekdays":
					jsonObjectField["type"]="array";
					jsonObjectField["items"]=new JsonObject { ["type"]="string",
						["enum"]=new JsonArray(ApiSettingsEditor.WeekdayNames.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) };
					break;
				case "Reference":
					jsonObjectField["type"]=Nullable("integer",apiSettingRow.IsNullable);
					string reference=apiSettingRow.ReferenceKind=="Definition" ? "Definition:"+apiSettingRow.DefinitionCategory : apiSettingRow.ReferenceKind;
					jsonObjectField[ReferenceKeyword]=reference;
					if(GetReferenceKind(reference)==WorkflowReferenceKind.None) {
						isReadOnly=true;
					}
					break;
				case ProcedureCodeGroupsEditor.TypeName:
					//SEAT-DATE-3: a field of its own kind (WorkflowFieldKind.ProcedureCodeGroups), its summary and Edit... opening the code groups window.
					jsonObjectField["type"]="array";
					jsonObjectField[SettingTypeKeyword]=ProcedureCodeGroupsEditor.TypeName;
					break;
				case "ReferenceList":
					//SEAT-DATE-3: the records' numbers (WorkflowFieldKind.ReferenceList), edited in Edit Setting; a Derived one of a kind this build
					//knows is shown by its names, read only; a kind this build does not know (the row is then ReadOnly) is shown as it is.
					bool isKnownList=apiSettingRow.Kind==ApiSettingKind.ReferenceList
						|| (apiSettingRow.IsDerived && apiSettingReferences.IsKnown(apiSettingRow.ReferenceKind,apiSettingRow.DefinitionCategory));
					if(!isKnownList) {
						isReadOnly=true;
						break;
					}
					jsonObjectField["type"]="array";
					jsonObjectField["items"]=new JsonObject { ["type"]="integer" };
					jsonObjectField[SettingTypeKeyword]=SettingTypeReferenceList;
					jsonObjectField[ReferenceKeyword]=apiSettingRow.ReferenceKind=="Definition" ? "Definition:"+apiSettingRow.DefinitionCategory
						: apiSettingRow.ReferenceKind;
					break;
				default:
					//Types this build does not know: shown as they are, never changed here.
					isReadOnly=true;
					break;
			}
			if(apiSettingRow.IsDerived) {
				description=(description=="" ? "" : description+" ")+apiSettingRow.ReadOnlyReason;
			}
			else if(apiSettingRow.IsReadOnly) {
				description=(description=="" ? "" : description+" ")+ApiSettingsEditor.ReasonUnknown;
			}
			else if(!isAllowed) {
				description=(description=="" ? "" : description+" ")+ApiSettingsEditor.GetPermissionReason(apiSettingRow.Permission);
			}
			if(description!="") {
				jsonObjectField["description"]=description;
			}
			if(isReadOnly) {
				jsonObjectField["readOnly"]=true;
			}
			return jsonObjectField;
		}

		///<summary>The catalog row a field of the form shows (by its path), or null for a field the catalog did not make (DateTimeModified).</summary>
		public ApiSettingRow? GetRow(WorkflowField workflowField) {
			return _dictPathKeys.TryGetValue(workflowField.Path,out string? key) ? _apiSettingsEditor.FindRow(key) : null;
		}

		///<summary>The default of a field's entry as staff read it, "" for none.</summary>
		public string GetDefaultText(WorkflowField workflowField) {
			ApiSettingRow? apiSettingRow=GetRow(workflowField);
			return apiSettingRow==null ? "" : _apiSettingsEditor.GetDefaultText(apiSettingRow);
		}

		///<summary>SEAT-DATE-3: a ReferenceList field's records by their names, as listed ("Carrier 12" for one this computer does not have).</summary>
		public List<string> GetNames(WorkflowField workflowField) {
			ApiSettingRow? apiSettingRow=GetRow(workflowField);
			if(apiSettingRow==null) {
				return workflowField.ListNums.Select(x => ApiSettingReferences.GetKindText(null)+" "+x.ToString(System.Globalization.CultureInfo.CurrentCulture))
					.ToList();
			}
			return workflowField.ListNums.Select(x => _apiSettingsEditor.References.GetName(apiSettingRow.ReferenceKind,apiSettingRow.DefinitionCategory,x))
				.ToList();
		}

		///<summary>SEAT-DATE-3: edits a ReferenceList field in Edit Setting: the field's records are put in its row, funcShowEdit(editor, row) shows the
		///window (true on OK, the row then holds what was checked), and the field takes the row's records and is marked changed. False when nothing
		///changed: cancelled, or a field that is not an editable ReferenceList of the catalog.</summary>
		public bool EditReferenceList(WorkflowField workflowField,Func<ApiSettingsEditor,ApiSettingRow,bool> funcShowEdit) {
			ApiSettingRow? apiSettingRow=GetRow(workflowField);
			if(apiSettingRow==null || apiSettingRow.Kind!=ApiSettingKind.ReferenceList || workflowField.Kind!=WorkflowFieldKind.ReferenceList
				|| !workflowField.IsEditable)
			{
				return false;
			}
			//What the field holds now (an earlier edit in this window): a list over the limit stays as the row had it.
			_apiSettingsEditor.SetValue(apiSettingRow.Key,string.Join(",",workflowField.ListNums.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture))));
			if(!funcShowEdit(_apiSettingsEditor,apiSettingRow)) {
				return false;
			}
			workflowField.ListNums=_apiSettingsEditor.GetSelectedNums(apiSettingRow.Key);
			workflowField.IsChanged=true;
			return true;
		}

		private static JsonNode Nullable(string type,bool isNullable) {
			return isNullable ? (JsonNode)new JsonArray(type,"null") : JsonValue.Create(type)!;
		}

		///<summary>The keys whose value the form changed, with their new values, for updateSettingValues: the form's whole object (TryBuild) compared
		///field by field with the values read. False with the problems when a field does not pass the form's checks.</summary>
		public bool TryGetChanges(WorkflowForm workflowForm,out JsonObject jsonObjectChanges,out List<string> listProblems) {
			jsonObjectChanges=new JsonObject();
			if(!workflowForm.TryBuild(out JsonObject jsonObjectFull,out listProblems)) {
				return false;
			}
			foreach(KeyValuePair<string,string> keyValuePair in _dictPathKeys) {
				ApiSettingRow apiSettingRow=_apiSettingsEditor.GetRow(keyValuePair.Value);
				if(apiSettingRow.IsReadOnly) {
					continue;
				}
				JsonNode? jsonNodeNew=GetAtPath(jsonObjectFull,keyValuePair.Key);
				if(ApiSettingRow.ToJson(jsonNodeNew)!=apiSettingRow.OriginalJson) {
					jsonObjectChanges[keyValuePair.Value]=jsonNodeNew?.DeepClone();
				}
			}
			return true;
		}

		private static JsonNode? GetAtPath(JsonObject jsonObject,string path) {
			JsonNode? jsonNode=jsonObject;
			foreach(string segment in path.Split('.')) {
				if(!(jsonNode is JsonObject jsonObjectInner) || !jsonObjectInner.TryGetPropertyValue(segment,out jsonNode)) {
					return null;
				}
			}
			return jsonNode;
		}
	}
}
