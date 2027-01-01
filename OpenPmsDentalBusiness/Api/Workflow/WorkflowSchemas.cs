// API-2: the schemas the program carries for the forms of a job, its trigger, the quiet hours and the sending switch (the workflow settings come
// from the API's settings catalog since API-SET-1: WorkflowSettingsCatalog)
// (docs/specs/openpms-api-mode.md, section 3.7.1). Their property names are the specification's (a test holds them to the generated types of
// the pin); their titles are the program's own words. A job type's settings schema comes from the server instead (WorkflowJobType).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>The embedded schemas, each a JSON Schema text of one object, and the job form's schema built for a job type.</summary>
	public static class WorkflowSchemas {
		public const string TimeOfDayPattern=WorkflowForm.PatternTimeOfDay;
		public static readonly string[] ArrayChannels={ "Text","Email","Fax","Voice","Task" };
		public static readonly string[] ArrayDays={ "Sunday","Monday","Tuesday","Wednesday","Thursday","Friday","Saturday" };

		///<summary>The quiet hours (WorkflowCalendar).</summary>
		public const string Calendar=@"{
	""type"": ""object"",
	""properties"": {
		""TimeZone"": { ""type"": ""string"", ""readOnly"": true, ""title"": ""Practice time zone"" },
		""ClinicNum"": { ""type"": [""integer"", ""null""], ""readOnly"": true, ""title"": ""Clinic"" },
		""UsePracticeCalendar"": { ""type"": ""boolean"", ""readOnly"": true, ""title"": ""Uses the practice's quiet hours"" },
		""QuietHours"": {
			""type"": ""array"",
			""title"": ""Quiet hours"",
			""description"": ""Nothing is sent on the channels below during these hours; an item due then waits for their end. End before start runs past midnight."",
			""items"": {
				""type"": ""object"",
				""required"": [""DayOfWeek"", ""Start"", ""End""],
				""properties"": {
					""DayOfWeek"": { ""type"": ""string"", ""title"": ""Day"", ""enum"": [""Sunday"", ""Monday"", ""Tuesday"", ""Wednesday"", ""Thursday"", ""Friday"", ""Saturday""] },
					""Start"": { ""type"": ""string"", ""pattern"": ""^([01][0-9]|2[0-3]):[0-5][0-9]$"", ""title"": ""From"" },
					""End"": { ""type"": ""string"", ""pattern"": ""^([01][0-9]|2[0-3]):[0-5][0-9]$"", ""title"": ""Until"" }
				}
			}
		},
		""Channels"": { ""type"": ""array"", ""title"": ""Channels they cover"", ""items"": { ""type"": ""string"", ""enum"": [""Text"", ""Email"", ""Fax"", ""Voice"", ""Task""] } },
		""QuietDates"": { ""type"": ""array"", ""title"": ""Extra quiet days"", ""description"": ""Whole days when nothing is sent, one per line, besides the office's closed dates."",
			""items"": { ""type"": ""string"", ""format"": ""date"" } },
		""DateTimeModified"": { ""type"": ""string"", ""format"": ""date-time"", ""readOnly"": true, ""title"": ""Last changed"" }
	}
}";

		///<summary>The sending switch (WorkflowSending).</summary>
		public const string Sending=@"{
	""type"": ""object"",
	""properties"": {
		""Enabled"": { ""type"": ""boolean"", ""title"": ""Send messages"", ""description"": ""The global send switch: off stops every outgoing workflow message at once; what is due meanwhile is skipped, not sent later."" },
		""Mode"": { ""type"": ""string"", ""title"": ""Mode"", ""enum"": [""Live"", ""TestOnly""], ""description"": ""TestOnly sends only to the test recipients."" },
		""StopsManualMessages"": { ""type"": ""boolean"", ""title"": ""The switch also stops messages staff send by hand"" },
		""TestRecipients"": { ""type"": ""array"", ""title"": ""Test recipients"", ""description"": ""Phone numbers (+1 and ten digits) and email addresses, one per line."",
			""items"": { ""type"": ""string"" } },
		""Reason"": { ""type"": [""string"", ""null""], ""maxLength"": 255, ""title"": ""Reason for the last change"" },
		""DateTimeChanged"": { ""type"": [""string"", ""null""], ""format"": ""date-time"", ""readOnly"": true, ""title"": ""Last changed"" },
		""ChangedByUserNum"": { ""type"": [""integer"", ""null""], ""readOnly"": true, ""title"": ""Changed by"" }
	}
}";

		///<summary>A note for running a job, acknowledging or resolving an alert (no patient data).</summary>
		public static string GetNote(int maxLength,string title) {
			JsonObject jsonObject=new JsonObject {
				["type"]="object",
				["properties"]=new JsonObject {
					["Note"]=new JsonObject { ["type"]="string",["maxLength"]=maxLength,["title"]=title,["x-opms-multiline"]=true,
						["description"]="No patient names or other patient data." },
				},
			};
			return jsonObject.ToJsonString();
		}

		///<summary>A template's form: Channel and the job it belongs to only for a new one.</summary>
		public static JsonObject GetTemplate(bool isNew) {
			JsonObject jsonObjectProperties=new JsonObject();
			jsonObjectProperties["Name"]=new JsonObject { ["type"]="string",["maxLength"]=100,["title"]="Name" };
			JsonObject jsonObjectChannel=new JsonObject { ["type"]="string",["title"]="Channel",["enum"]=ToArray(ArrayChannels) };
			if(!isNew) {
				jsonObjectChannel["readOnly"]=true;
			}
			jsonObjectProperties["Channel"]=jsonObjectChannel;
			if(isNew) {
				jsonObjectProperties["JobNum"]=new JsonObject { ["type"]=ToArray("integer","null"),["title"]="Job",["description"]="None: a shared template." };
				jsonObjectProperties["Step"]=new JsonObject { ["type"]=ToArray("string","null"),["maxLength"]=40,["title"]="Step" };
			}
			jsonObjectProperties["Language"]=new JsonObject { ["type"]="string",["title"]="Language",["description"]="A language tag such as en or es." };
			jsonObjectProperties["Subject"]=new JsonObject { ["type"]=ToArray("string","null"),["maxLength"]=255,["title"]="Subject (email)" };
			jsonObjectProperties["Body"]=new JsonObject { ["type"]="string",["title"]="Text",["x-opms-multiline"]=true,
				["description"]="Variables in braces, such as {PatientFirstName}."};
			jsonObjectProperties["BodyHtml"]=new JsonObject { ["type"]=ToArray("string","null"),["title"]="HTML text (email)",["x-opms-multiline"]=true };
			return new JsonObject { ["type"]="object",["required"]=ToArray("Channel","Body"),["properties"]=jsonObjectProperties };
		}

		///<summary>The form of a job of this type: name, description, clinic (when clinics are on), start, acting user, its trigger (the kinds and event
		///types the type allows) and its settings (the type's own schema, inline). isActingUserEditable false: the acting user is read-only (only a
		///Security Admin changes it), and so are the settings when the job acts as a user (isSettingsReadOnly).</summary>
		public static JsonObject GetJob(WorkflowJobType workflowJobType,bool hasClinics,bool isActingUserEditable,bool isSettingsReadOnly) {
			JsonObject jsonObjectProperties=new JsonObject();
			jsonObjectProperties["Name"]=new JsonObject { ["type"]="string",["maxLength"]=100,["minLength"]=1,["title"]="Name" };
			jsonObjectProperties["Description"]=new JsonObject { ["type"]="string",["maxLength"]=1000,["title"]="Description" };
			jsonObjectProperties["Settings"]=new JsonObject { ["type"]="object",["title"]="Settings" };//replaced below by the type's schema, in this place
			jsonObjectProperties["Trigger"]=GetTrigger(workflowJobType);
			if(hasClinics) {
				jsonObjectProperties["ClinicNum"]=new JsonObject { ["type"]=ToArray("integer","null"),["title"]="Clinic",["description"]="None: the whole practice." };
			}
			jsonObjectProperties["StartAt"]=new JsonObject { ["type"]="string",["format"]="date-time",["title"]="Acts on what is dated from",
				["description"]="The job never acts on anything dated before this moment, so turning it on never sends a backlog." };
			JsonObject jsonObjectActing=new JsonObject { ["type"]=ToArray("integer","null"),["title"]="Acting user",
				["description"]="The user the job's tasks are entered under. Only a Security Admin changes it." };
			if(!isActingUserEditable) {
				jsonObjectActing["readOnly"]=true;
			}
			jsonObjectProperties["ActsAsUserNum"]=jsonObjectActing;
			JsonObject jsonObjectRoot=new JsonObject { ["type"]="object",["required"]=ToArray("Name","Trigger") };
			JsonObject? jsonObjectSettings=WorkflowForm.ToJsonObject(workflowJobType.SettingsSchema);
			if(jsonObjectSettings!=null) {
				JsonObject jsonObjectSettingsCopy=(JsonObject)jsonObjectSettings.DeepClone();
				//The settings schema's own definitions go to the root, where its $refs ("#/$defs/...") are looked for.
				foreach(string key in new[] { "$defs","definitions" }) {
					if(jsonObjectSettingsCopy[key] is JsonObject jsonObjectDefs) {
						jsonObjectRoot[key]=jsonObjectDefs.DeepClone();
						jsonObjectSettingsCopy.Remove(key);
					}
				}
				jsonObjectSettingsCopy["title"]="Settings";
				if(isSettingsReadOnly) {
					jsonObjectSettingsCopy=MakeReadOnly(jsonObjectSettingsCopy);
				}
				jsonObjectProperties["Settings"]=jsonObjectSettingsCopy;
			}
			else {
				jsonObjectProperties.Remove("Settings");//no schema: the job's settings are kept as they are, shown read-only
			}
			jsonObjectRoot["properties"]=jsonObjectProperties;
			return jsonObjectRoot;
		}

		///<summary>INSCHECK-TIME: a job type whose settings schema names no setting (the insurance check takes the program's own settings) gets no
		///Settings box: the schema's Settings and an empty value are left out, so the form neither draws a read-only "{}" nor sends it. A value that
		///holds something is kept (and shown read only, as before).</summary>
		public static void RemoveEmptySettings(JsonObject jsonObjectSchema,JsonObject jsonObjectValue) {
			if(!(jsonObjectSchema["properties"] is JsonObject jsonObjectProperties) || !(jsonObjectProperties["Settings"] is JsonObject jsonObjectSettings)) {
				return;
			}
			foreach(string key in new[] { "$ref","allOf","oneOf","anyOf","items" }) {
				if(jsonObjectSettings.ContainsKey(key)) {
					return;
				}
			}
			if(jsonObjectSettings.TryGetPropertyValue("additionalProperties",out JsonNode? jsonNodeOthers) && !(jsonNodeOthers is JsonValue jsonValueOthers && jsonValueOthers.TryGetValue(out bool isAllowed) && !isAllowed)) {
				return;//others may be there; false says that there are none
			}
			if(jsonObjectSettings["properties"] is JsonObject jsonObjectSettingsProperties && jsonObjectSettingsProperties.Count>0) {
				return;
			}
			if(jsonObjectValue.TryGetPropertyValue("Settings",out JsonNode? jsonNodeValue) && !(jsonNodeValue==null || (jsonNodeValue is JsonObject jsonObjectValueSettings
				&& jsonObjectValueSettings.Count==0)))
			{
				return;
			}
			jsonObjectProperties.Remove("Settings");
			jsonObjectValue.Remove("Settings");
		}

		///<summary>The trigger's form: the kinds the type allows, a schedule (practice time), the event types the type lists.</summary>
		public static JsonObject GetTrigger(WorkflowJobType workflowJobType) {
			List<string> listKinds=(workflowJobType.Triggers??new List<string>()).Select(x => ApiTransport.CleanText(x,40)).Where(x => x!="").ToList();
			JsonObject jsonObjectSchedule=new JsonObject {
				["type"]=ToArray("object","null"),
				["title"]="Schedule (practice time)",
				["properties"]=new JsonObject {
					["Kind"]=new JsonObject { ["type"]="string",["title"]="Repeats",["enum"]=ToArray("Interval","Daily","Weekly","Monthly") },
					["Every"]=new JsonObject { ["type"]=ToArray("string","null"),["format"]="duration-hms",["title"]="Every (for Interval)" },
					["WindowStart"]=new JsonObject { ["type"]=ToArray("string","null"),["pattern"]=TimeOfDayPattern,["title"]="From (for Interval)" },
					["WindowEnd"]=new JsonObject { ["type"]=ToArray("string","null"),["pattern"]=TimeOfDayPattern,["title"]="Until (for Interval)" },
					["Times"]=new JsonObject { ["type"]="array",["title"]="At (one time per line)",
						["items"]=new JsonObject { ["type"]="string",["pattern"]=TimeOfDayPattern } },
					["DaysOfWeek"]=new JsonObject { ["type"]="array",["title"]="On days (Weekly, Interval)",
						["items"]=new JsonObject { ["type"]="string",["enum"]=ToArray(ArrayDays) } },
					["DaysOfMonth"]=new JsonObject { ["type"]="array",["title"]="On days of the month (Monthly, one per line)",
						["items"]=new JsonObject { ["type"]="integer",["minimum"]=1,["maximum"]=31 } },
					["SkipClosedDates"]=new JsonObject { ["type"]="boolean",["title"]="Not on the office's closed dates" },
				},
			};
			JsonObject jsonObjectProperties=new JsonObject {
				["Kind"]=new JsonObject { ["type"]="string",["title"]="Starts",["enum"]=ToArray(listKinds.ToArray()) },
				["Schedule"]=jsonObjectSchedule,
			};
			List<string> listEventTypes=(workflowJobType.EventTypes??new List<string>()).Select(x => ApiTransport.CleanText(x,100)).Where(x => x!="").ToList();
			if(listEventTypes.Count>0) {
				jsonObjectProperties["EventTypes"]=new JsonObject { ["type"]="array",["title"]="On events",
					["items"]=new JsonObject { ["type"]="string",["enum"]=ToArray(listEventTypes.ToArray()) } };
			}
			return new JsonObject { ["type"]="object",["title"]="Trigger",["required"]=ToArray("Kind"),["properties"]=jsonObjectProperties };
		}

		///<summary>A copy of a schema whose every property is read-only.</summary>
		public static JsonObject MakeReadOnly(JsonObject jsonObjectSchema) {
			JsonObject jsonObjectCopy=(JsonObject)jsonObjectSchema.DeepClone();
			MarkReadOnly(jsonObjectCopy,0);
			return jsonObjectCopy;
		}

		private static void MarkReadOnly(JsonObject jsonObject,int depth) {
			if(depth>20) {
				return;
			}
			if(jsonObject["properties"] is JsonObject jsonObjectProperties) {
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectProperties.ToList()) {
					if(keyValuePair.Value is JsonObject jsonObjectProperty) {
						jsonObjectProperty["readOnly"]=true;
						MarkReadOnly(jsonObjectProperty,depth+1);
					}
				}
			}
			if(jsonObject["items"] is JsonObject jsonObjectItems) {
				MarkReadOnly(jsonObjectItems,depth+1);
			}
		}

		private static JsonArray ToArray(params string[] arrayValues) {
			JsonArray jsonArray=new JsonArray();
			foreach(string value in arrayValues) {
				jsonArray.Add(value);
			}
			return jsonArray;
		}

		///<summary>The embedded schemas and the generated type each describes, for the test that holds their property names to the pin.</summary>
		public static IReadOnlyList<Tuple<string,Type>> GetEmbedded() {
			return new List<Tuple<string,Type>> {
				Tuple.Create(Calendar,typeof(WorkflowCalendar)),
				Tuple.Create(Sending,typeof(WorkflowSending)),
			};
		}
	}
}
