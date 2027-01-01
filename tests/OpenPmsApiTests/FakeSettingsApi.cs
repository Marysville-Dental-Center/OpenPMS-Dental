// API-SET-1: the fake API's settings catalog (docs/specs/api-practice-settings.md, section 3; the API's implementation design, docs/settings-catalog.md
// of OpenPMS-Dental-API-Service): getSettingsCatalog by part, getSettingValues with one ETag per part, updateSettingValues with If-Match (412), only
// Setting keys (422 unknown_setting, not_a_setting, invalid_setting_value, and the communication part's red_not_after_amber, each key in the
// problem's Errors; SEAT-DATE-3: a code groups value's preparation code in two groups, by the group's index), each key's permission (403), and the
// speech review assistants' list. Served by FakeApiServer for /settings/ and
// /speech/reviewassistants; listed in the capabilities while IsServed. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed class FakeSettingsApi {
		private readonly object _lock=new object();
		private readonly Dictionary<string,List<SystemSetting>> _dictCatalog=new Dictionary<string,List<SystemSetting>>(StringComparer.Ordinal);
		private readonly Dictionary<string,JsonObject> _dictValues=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		private readonly Dictionary<string,int> _dictVersions=new Dictionary<string,int>(StringComparer.Ordinal);
		private readonly Dictionary<string,PartBinding> _dictBindings=new Dictionary<string,PartBinding>(StringComparer.Ordinal);
		private readonly Dictionary<long,HashSet<string>> _dictUserPermissions=new Dictionary<long,HashSet<string>>();
		private List<SpeechReviewAssistant> _listAssistants=new List<SpeechReviewAssistant> {
			new SpeechReviewAssistant { UserNum=7,ProvNums=new List<long> { 1,2 } } };
		private int _assistantsVersion=1;

		///<summary>Whether the capabilities list the catalog's operations (the system part's /settings resources).</summary>
		public bool IsServed { get; set; }=true;
		public DateTimeOffset DateTimeModified { get; set; }=new DateTimeOffset(2026,12,1,9,30,0,TimeSpan.FromHours(-8));
		///<summary>The body of the last updateSettingValues, as sent, and its part.</summary>
		public string BodyLast { get; private set; }="";
		public string PartLast { get; private set; }="";
		public string BodyAssistantsLast { get; private set; }="";
		///<summary>The security log the API writes on a save: (part, the labels changed).</summary>
		public List<(string part,string text)> ListAudit { get; }=new List<(string,string)>();
		public int CountCatalogReads { get; private set; }

		///<summary>A part whose values another fake keeps (maintenance's work days): read and written through it, with its version.</summary>
		private sealed class PartBinding {
			public Func<JsonObject> FuncGet=() => new JsonObject();
			public Action<JsonObject> ActionSet=x => { };
			public Func<int> FuncVersion=() => 1;
		}

		public FakeSettingsApi() {
			Seed();
		}

		#region Seeding
		private static JsonElement? J(string json) {
			return JsonDocument.Parse(json).RootElement.Clone();
		}

		private void Add(string part,string group,string key,string label,string type,string kind,string? defaultJson,string permission,
			Action<SystemSetting>? actionMore=null)
		{
			List<SystemSetting> listEntries=GetOrAddCatalog(part);
			SystemSetting systemSetting=new SystemSetting { Part=part,Group=group,Key=key,Label=label,Type=type,Kind=kind,Order=listEntries.Count+1,
				Permission=kind=="Setting" ? permission : null,Default=kind=="Setting" && defaultJson!=null ? J(defaultJson) : null,
				Value=kind!="Setting" && defaultJson!=null ? J(defaultJson) : null };
			actionMore?.Invoke(systemSetting);
			listEntries.Add(systemSetting);
			if(kind=="Setting" && defaultJson!=null) {
				GetOrAddValues(part)[key]=JsonNode.Parse(defaultJson);
			}
			else if(kind=="Setting") {
				GetOrAddValues(part)[key]=null;
			}
		}

		private List<SystemSetting> GetOrAddCatalog(string part) {
			if(!_dictCatalog.TryGetValue(part,out List<SystemSetting>? listEntries)) {
				listEntries=new List<SystemSetting>();
				_dictCatalog[part]=listEntries;
				_dictVersions[part]=1;
			}
			return listEntries;
		}

		private JsonObject GetOrAddValues(string part) {
			if(!_dictValues.TryGetValue(part,out JsonObject? jsonObject)) {
				jsonObject=new JsonObject();
				_dictValues[part]=jsonObject;
			}
			return jsonObject;
		}

		///<summary>Each part's entries as the API's implementation design lists them (a selection of the constants), with fictional values.</summary>
		private void Seed() {
			//Communication: Setup changes it.
			Add("Comm","Follow-up inbox","Comm.Inbox.AmberMinutes","A contact waiting this long shows amber","Integer","Setting","15","Setup",
				x => { x.Minimum=1; x.Maximum=1440; x.Unit="minutes"; });
			Add("Comm","Follow-up inbox","Comm.Inbox.RedMinutes","... and red (overdue) after","Integer","Setting","60","Setup",
				x => { x.Minimum=2; x.Maximum=10080; x.Unit="minutes"; x.Description="More than the amber minutes."; });
			Add("Comm","People and sources","Comm.ExcludedUserNames","Users communication never names as staff","TextList","Setting","[]","Setup",
				x => { x.MaxLength=255; x.MaxItems=100; });
			Add("Comm","People and sources","Comm.LeadSources","Lead sources, in the order offered","TextList","Setting","[]","Setup",
				x => { x.MaxLength=100; x.MaxItems=100; });
			//OS-OPTOUT: the practice's unsubscribe page, which every bulk e-mail links to (none until the practice sets it), and how long a link works.
			Add("Comm","Email","Comm.Email.UnsubscribePageUrl","Unsubscribe page","Text","Setting","\"\"","Setup",
				x => { x.MaxLength=255; x.Description="The page of the practice's website that takes a patient's unsubscribe link. No bulk e-mail is sent until it is set."; });
			Add("Comm","Email","Comm.Email.UnsubscribeLinkDays","An unsubscribe link works for","Integer","Constant","730","",x => x.Unit="days");
			Add("Comm","Fixed values","Comm.Inbox.ClosedDays","Closed items listed for","Integer","Constant","4","",x => x.Unit="days");
			Add("Comm","Fixed values","Comm.TextPollSeconds","Texts are read every","Integer","Constant","60","",x => x.Unit="seconds");
			_dictValues["Comm"]["Comm.ExcludedUserNames"]=new JsonArray("webapp");
			_dictValues["Comm"]["Comm.LeadSources"]=new JsonArray("Website","A friend");
			//Front desk devices: Security Admin changes it.
			Add("Frontdesk","Sign out when idle","Frontdesk.Idle.Staff","Staff","Duration","Setting","\"00:20:00\"","SecurityAdmin");
			Add("Frontdesk","Sign out when idle","Frontdesk.Idle.PatientSelf","A patient checking in alone","Duration","Setting","\"00:05:00\"","SecurityAdmin");
			Add("Frontdesk","Sign out when idle","Frontdesk.Idle.PatientChairside","A patient at the chair","Duration","Setting","\"00:15:00\"","SecurityAdmin");
			Add("Frontdesk","Devices","Frontdesk.DeviceUnusedRevokeDays","Remove a device unused for","Integer","Setting","30","SecurityAdmin",
				x => { x.Minimum=1; x.Maximum=365; x.Unit="days"; });
			Add("Frontdesk","Devices","Frontdesk.HealthHistoryStaleDays","Ask for a new health history after","Integer","Setting","365","SecurityAdmin",
				x => { x.Minimum=1; x.Maximum=3650; x.Unit="days"; });
			Add("Frontdesk","Devices","Frontdesk.DevicesActAsUserNum","Devices record changes as","Reference","Setting",null,"SecurityAdmin",
				x => { x.ReferenceKind="User"; x.IsNullable=true; });
			Add("Frontdesk","Fixed values","Frontdesk.Max.Staff","Longest staff session","Duration","Constant","\"10:00:00\"","");
			Add("Frontdesk","Fixed values","Frontdesk.Lockout.Failures","Lockout after failures","Integer","Constant","5","");
			//Workflow: Workflow Setup changes it.
			Add("Workflow","","Workflow.AlertTask.Delay","An alert not acknowledged for this long files a task","Duration","Setting","\"01:00:00\"","WorkflowSetup");
			Add("Workflow","","Workflow.AlertTask.TaskListNum","In the task list","Reference","Setting","4","WorkflowSetup",
				x => { x.ReferenceKind="TaskList"; x.IsNullable=true; x.Default=null; });
			Add("Workflow","","Workflow.AlertTask.PriorityDefNum","With the priority","Reference","Setting",null,"WorkflowSetup",
				x => { x.ReferenceKind="Definition"; x.DefinitionCategory="TaskPriorities"; x.IsNullable=true; });
			//Its own permission, Security Admin (owner, 2026-12-07; OpenPMS-Dental-API-Service docs/settings-catalog.md f9e1d49).
			Add("Workflow","","Workflow.ActsAsUserNum","Alert tasks are filed as","Reference","Setting","7","SecurityAdmin",
				x => { x.ReferenceKind="User"; x.IsNullable=true; x.Default=null; });
			//Maintenance: Maintenance Setup changes it (the values are FakeMaintenanceApi's, Bind).
			Add("Maintenance","","Maintenance.WorkDays","Weekdays maintenance falls on past the schedule","Weekdays","Setting",
				"[\"Monday\",\"Tuesday\",\"Wednesday\",\"Thursday\",\"Friday\"]","MaintenanceSetup");
			//Forms: Patient Services Setup changes it.
			Add("Forms","Signing","Forms.MinorAge","Patients younger than this need a guardian's signature","Integer","Setting","18","PatientServicesSetup",
				x => { x.Minimum=1; x.Maximum=21; x.Unit="years"; });
			Add("Forms","Signing","Forms.MinorsSignRemotely","A guardian may sign for a minor from their own device","Boolean","Setting","false",
				"PatientServicesSetup");
			Add("Forms","Where documents are filed","Forms.ImageCategory.InsuranceCards","Insurance cards","Reference","Setting","61",
				"PatientServicesSetup",x => { x.ReferenceKind="Definition"; x.DefinitionCategory="ImageCats"; x.IsNullable=true; x.Default=null; });
			Add("Forms","Where documents are filed","Forms.ImageCategory.TreatmentPlans","Signed treatment plans","Reference","Derived","62","",
				x => { x.ReferenceKind="Definition"; x.DefinitionCategory="ImageCats";
					x.DerivedFrom="Setup > Definitions > Image Categories, the category flagged Treatment Plans"; });
			Add("Forms","Where documents are filed","Forms.Languages","Languages forms are offered in","TextList","Derived","[\"eng\",\"spa\"]","",
				x => x.DerivedFrom="Setup > Miscellaneous, Languages used by patients");
			Add("Forms","Fixed values","Forms.DraftHours","An unsigned form is kept for","Integer","Constant","24","",x => x.Unit="hours");
			//Patient App: Patient Services Setup changes it.
			Add("PatientMe","Visit feedback","PatientMe.Feedback.PositiveFrom","A rating at or above this is positive","Integer","Setting","4",
				"PatientServicesSetup",x => { x.Minimum=1; x.Maximum=5; x.Unit="stars"; });
			Add("PatientMe","Visit feedback","PatientMe.Feedback.TaskListNum","A low rating files a task in","Reference","Setting",null,"PatientServicesSetup",
				x => { x.ReferenceKind="TaskList"; x.IsNullable=true; });
			Add("PatientMe","Registration","PatientMe.Registration.DiscountPlanRequestDays","A request to join a discount plan stands for","Integer",
				"Setting","365","PatientServicesSetup",x => { x.Minimum=1; x.Maximum=3650; x.Unit="days"; });
			Add("PatientMe","Registration","PatientMe.Registration.PlaceholderCarrierNum","Carrier for an insurance company that matches none","Reference",
				"Derived","12","",x => { x.ReferenceKind="Carrier"; x.DerivedFrom="Lists > Insurance Carriers, the carrier made for payers that match none"; });
			Add("PatientMe","Health history","PatientMe.HealthHistory.DentalAnxietyChartedFrom","Chart dental anxiety from the answer","Choice","Setting",
				"\"Tense\"","PatientServicesSetup",x => x.Choices=new List<SystemSettingChoicesItem> {
					new SystemSettingChoicesItem { Value="Relaxed",Label="Relaxed" },new SystemSettingChoicesItem { Value="Uneasy",Label="Uneasy" },
					new SystemSettingChoicesItem { Value="Tense",Label="Tense" },new SystemSettingChoicesItem { Value="Anxious",Label="Anxious" },
					new SystemSettingChoicesItem { Value="VeryAnxious",Label="Very anxious" } });
			Add("PatientMe","Health history","PatientMe.HealthHistory.DentalConditions","Problems listed as dental conditions","ReferenceList","Setting",
				"[]","PatientServicesSetup",x => { x.ReferenceKind="DiseaseDef"; x.MaxItems=200; });
			_dictValues["PatientMe"]["PatientMe.HealthHistory.DentalConditions"]=new JsonArray(31L,33L);
			//The patient website's portal invitations (API 83419fb; until then the website's own settings).
			Add("PatientMe","Patient portal","PatientMe.Portal.InvitationDays","A portal invitation still goes out this long after registering","Integer","Setting","60",
				"PatientServicesSetup",x => { x.Minimum=1; x.Maximum=365; x.Unit="days"; });
			Add("PatientMe","Patient portal","PatientMe.Portal.InvitationCheckMinutes","The website looks for portal invitations to send every","Integer",
				"Setting","15","PatientServicesSetup",x => { x.Minimum=1; x.Maximum=1440; x.Unit="minutes"; });
			Add("PatientMe","Fixed values","PatientMe.Intake.LifetimeDays","A sign-up can be read back for","Integer","Constant","7","",x => x.Unit="days");
			//Scheduling: constants only.
			Add("Scheduling","","Scheduling.Links.LifetimeDays","A booking link in a message lasts","Integer","Constant","21","",x => x.Unit="days");
		}
		#endregion Seeding

		#region For the tests
		///<summary>Adds or replaces a part's entry (a newer server's kind of entry, a type this build does not know).</summary>
		public void AddEntry(SystemSetting systemSetting,JsonNode? value=null) {
			lock(_lock) {
				List<SystemSetting> listEntries=GetOrAddCatalog(systemSetting.Part);
				listEntries.RemoveAll(x => x.Key==systemSetting.Key);
				listEntries.Add(systemSetting);
				if(systemSetting.Kind=="Setting") {
					GetOrAddValues(systemSetting.Part)[systemSetting.Key]=value?.DeepClone();
				}
			}
		}

		///<summary>Colours of the practice's e-mails as entries of a part (section 3.1 of api-practice-settings.md), with fictional keys: a heading's and a
		///line's with defaults, a link's that may be empty. textFormat: null for entries as a server before the format has them.</summary>
		public void AddColors(string part,string group,string permission,string? textFormat=ApiSettingColor.FormatName) {
			int order=100;
			foreach((string name,string label,string? color,bool isNullable) in new (string,string,string?,bool)[] {
				("HeadColor","Color of the heading","#1f4e79",false),("HeadTextColor","Color of the heading's words","#ffffff",false),
				("LineColor","Color of the line under the heading","#3182ce",false),("LinkColor","Color of a link",null,true) })
			{
				AddEntry(new SystemSetting { Part=part,Group=group,Key=part+".Email."+name,Label=label,Type="Text",TextFormat=textFormat,Kind="Setting",
					Permission=permission,Order=order++,MaxLength=7,IsNullable=isNullable,Default=color==null ? null : J("\""+color+"\""),
					Description=name=="HeadColor" ? "The band at the top of every e-mail to a patient." : null },color==null ? null : JsonValue.Create(color));
			}
		}

		public void RemovePart(string part) {
			lock(_lock) {
				_dictCatalog.Remove(part);
				_dictValues.Remove(part);
			}
		}

		public List<SystemSetting> GetCatalog(string part) {
			lock(_lock) {
				return _dictCatalog.TryGetValue(part,out List<SystemSetting>? listEntries) ? listEntries.ToList() : new List<SystemSetting>();
			}
		}

		///<summary>A part's stored values, as getSettingValues answers them.</summary>
		public JsonObject GetValues(string part) {
			lock(_lock) {
				return (JsonObject)ReadValues(part).DeepClone();
			}
		}

		public JsonNode? GetValue(string part,string key) {
			return GetValues(part)[key]?.DeepClone();
		}

		public void SetValue(string part,string key,JsonNode? value) {
			lock(_lock) {
				if(_dictBindings.TryGetValue(part,out PartBinding? partBinding)) {
					partBinding.ActionSet(new JsonObject { [key]=value?.DeepClone() });
					return;
				}
				GetOrAddValues(part)[key]=value?.DeepClone();
				_dictVersions[part]=_dictVersions.TryGetValue(part,out int version) ? version+1 : 2;
			}
		}

		///<summary>The strings of a text list value (Comm.LeadSources); empty when it has none.</summary>
		public List<string> GetStrings(string part,string key) {
			JsonNode? jsonNode=GetValue(part,key);
			return jsonNode is JsonArray jsonArray ? jsonArray.Select(x => x?.GetValue<string>()??"").ToList() : new List<string>();
		}

		///<summary>A save on another computer: the part's ETag moves.</summary>
		public void ChangeElsewhere(string part) {
			lock(_lock) {
				if(_dictBindings.ContainsKey(part)) {
					throw new InvalidOperationException("Move the bound fake's version instead.");
				}
				_dictVersions[part]=_dictVersions.TryGetValue(part,out int version) ? version+1 : 2;
			}
		}

		///<summary>A part's section as a window reads it (the galleries' fictional sections).</summary>
		public ApiSettingsSection MakeSection(string part) {
			lock(_lock) {
				return new ApiSettingsSection { Part=part,Entries=GetCatalog(part),Values=JsonNode.Parse(ReadValues(part).ToJsonString())!.AsObject(),ETag=ETag(part),
					DateTimeModified=DateTimeModified };
			}
		}

		public string GetETag(string part) {
			lock(_lock) {
				return ETag(part);
			}
		}

		///<summary>Keeps a part's values in another fake (FakeApiServer binds maintenance's work days to FakeMaintenanceApi).</summary>
		public void Bind(string part,Func<JsonObject> funcGet,Action<JsonObject> actionSet,Func<int> funcVersion) {
			lock(_lock) {
				_dictBindings[part]=new PartBinding { FuncGet=funcGet,ActionSet=actionSet,FuncVersion=funcVersion };
			}
		}

		///<summary>The user's permissions (by name); a user never set has them all.</summary>
		public void SetPermissions(long userNum,params string[] arrayPermissions) {
			lock(_lock) {
				_dictUserPermissions[userNum]=new HashSet<string>(arrayPermissions,StringComparer.Ordinal);
			}
		}
		#endregion For the tests

		///<summary>The capabilities' system part gets the catalog's operations and the review assistants' while IsServed.</summary>
		public void AddToCapabilities(SystemCapabilities systemCapabilities) {
			if(!IsServed) {
				return;
			}
			SystemPart? systemPart=systemCapabilities.Parts.FirstOrDefault(x => x.Name=="system");
			if(systemPart==null) {
				systemPart=new SystemPart { Name="system",Enabled=true };
				systemCapabilities.Parts.Add(systemPart);
			}
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/settings",Since="1.0",
				Operations=new List<string> { "getSettingsCatalog","getSettingValues","updateSettingValues" } });
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/speech/reviewassistants",Since="1.0",
				Operations=new List<string> { "listSpeechReviewAssistants","setSpeechReviewAssistants" } });
		}

		public (int,string,string,string,bool,bool) Answer(RecordedRequest recordedRequest,string method,string path,long userNum) {
			Dictionary<string,string> dictQuery=ParseQuery(recordedRequest.PathAndQuery);
			lock(_lock) {
				if(!IsServed) {
					return Problem(404,"not_found","No such path.");
				}
				if(path=="/speech/reviewassistants") {
					return AnswerAssistants(recordedRequest,method,userNum);
				}
				dictQuery.TryGetValue("Part",out string? part);
				part??="";
				if(path=="/settings/catalog" && method=="GET") {
					CountCatalogReads++;
					List<SystemSetting> listEntries=part=="" ? _dictCatalog.Values.SelectMany(x => x).ToList()
						: (_dictCatalog.TryGetValue(part,out List<SystemSetting>? list) ? list.ToList() : new List<SystemSetting>());
					return Json(200,new SystemSettingList { Items=listEntries,ServerDateTime=DateTimeOffset.UtcNow },"");
				}
				if(path!="/settings/values") {
					return Problem(404,"not_found","No such path.");
				}
				if(!_dictCatalog.ContainsKey(part)) {
					return Problem(400,"validation_failed","No such part.");
				}
				if(method=="GET") {
					return Json(200,MakeValues(part),ETag(part));
				}
				if(method!="PUT") {
					return Problem(405,"method_not_allowed","Not allowed.");
				}
				if(recordedRequest.GetHeader("If-Match")!=ETag(part)) {
					return Problem(412,"precondition_failed","The settings changed since they were read.");
				}
				BodyLast=recordedRequest.Body;
				PartLast=part;
				return Update(part,recordedRequest.Body,userNum);
			}
		}

		private (int,string,string,string,bool,bool) Update(string part,string body,long userNum) {
			JsonObject jsonObjectBody=JsonNode.Parse(body)!.AsObject();
			if(!(jsonObjectBody["Values"] is JsonObject jsonObjectChanges) || jsonObjectChanges.Count==0) {
				return Problem(400,"validation_failed","No values.");
			}
			List<SystemSetting> listEntries=_dictCatalog[part];
			List<FieldError> listFieldErrors=new List<FieldError>();
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectChanges) {
				SystemSetting? systemSetting=listEntries.FirstOrDefault(x => x.Key==keyValuePair.Key);
				string field="Values."+keyValuePair.Key;
				if(systemSetting==null) {
					listFieldErrors.Add(new FieldError { Field=field,Code="unknown_setting",Message="No such setting." });
					continue;
				}
				if(systemSetting.Kind!="Setting") {
					listFieldErrors.Add(new FieldError { Field=field,Code="not_a_setting",Message="It is not changed here." });
					continue;
				}
				if(!Has(userNum,systemSetting.Permission??"")) {
					return Problem(403,"not_granted","Not permitted.");
				}
				string problem=Check(systemSetting,keyValuePair.Value);
				if(problem!="") {
					listFieldErrors.Add(new FieldError { Field=field,Code="invalid_setting_value",Message=problem });
				}
				else if(systemSetting.Type=="ProcedureCodeGroups") {
					listFieldErrors.AddRange(CheckCodeGroups(field,keyValuePair.Value!.AsArray()));
				}
			}
			if(listFieldErrors.Count>0) {
				return Problem(422,listFieldErrors[0].Code,"The settings were not saved.",listFieldErrors);
			}
			JsonObject jsonObjectValues=ReadValues(part);
			if(part=="Comm") {
				long amber=(jsonObjectChanges["Comm.Inbox.AmberMinutes"]??jsonObjectValues["Comm.Inbox.AmberMinutes"])?.GetValue<long>()??15;
				long red=(jsonObjectChanges["Comm.Inbox.RedMinutes"]??jsonObjectValues["Comm.Inbox.RedMinutes"])?.GetValue<long>()??60;
				if(red<=amber) {
					return Problem(422,"red_not_after_amber","The settings were not saved.",new List<FieldError> {
						new FieldError { Field="Values.Comm.Inbox.RedMinutes",Code="red_not_after_amber",Message="Must be more than the amber minutes." } });
				}
			}
			ListAudit.Add((part,"Practice settings changed: "+string.Join(", ",jsonObjectChanges.Select(x => listEntries.First(y => y.Key==x.Key).Label))));
			if(_dictBindings.TryGetValue(part,out PartBinding? partBinding)) {
				partBinding.ActionSet((JsonObject)jsonObjectChanges.DeepClone());
			}
			else {
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectChanges.ToList()) {
					_dictValues[part][keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				_dictVersions[part]++;
			}
			DateTimeModified=DateTimeModified.AddMinutes(1);
			return Json(200,MakeValues(part),ETag(part));
		}

		///<summary>The entry's type and limits, as the API checks them: "" or the problem.</summary>
		private static string Check(SystemSetting systemSetting,JsonNode? jsonNode) {
			if(jsonNode==null) {
				return systemSetting.IsNullable==true ? "" : "A value is needed.";
			}
			try {
				switch(systemSetting.Type) {
					case "Integer": {
						long value=jsonNode.GetValue<long>();
						if((systemSetting.Minimum!=null && value<systemSetting.Minimum) || (systemSetting.Maximum!=null && value>systemSetting.Maximum)) {
							return "Out of range.";
						}
						return "";
					}
					case "Boolean":
						jsonNode.GetValue<bool>();
						return "";
					case "Duration":
					case "Text":
					case "Choice": {
						string text=jsonNode.GetValue<string>();
						if(systemSetting.Type=="Choice" && !(systemSetting.Choices??new List<SystemSettingChoicesItem>()).Any(x => x.Value==text)) {
							return "Not one of the choices.";
						}
						if(systemSetting.TextFormat==ApiSettingColor.FormatName && !ApiSettingColor.TryParse(text,out _,out _,out _)) {
							return "Not a color.";
						}
						return "";
					}
					case "Reference":
						return jsonNode.GetValue<long>()>0 ? "" : "No such record.";
					case "ProcedureCodeGroups":
						return ProcedureCodeGroupsEditor.IsValue(jsonNode) ? "" : "Not a list of code groups.";
					case "TextList":
					case "Weekdays":
					case "ReferenceList": {
						JsonArray jsonArray=jsonNode.AsArray();
						if(systemSetting.MaxItems!=null && jsonArray.Count>systemSetting.MaxItems) {
							return "Too many.";
						}
						if(systemSetting.Type=="TextList" && jsonArray.Any(x => systemSetting.MaxLength!=null && x!.GetValue<string>().Length>systemSetting.MaxLength)) {
							return "Too long.";
						}
						return "";
					}
				}
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is FormatException) {
				return "Not of the setting's type.";
			}
			return "";
		}

		///<summary>SEAT-DATE-3: a preparation code written in two groups (the same text; the real API compares the ranges too), named by the later
		///group's index from 0, "<key>[i].PrepCodes", as the specification says (OpenPMS-Dental-API 24eb89d).</summary>
		private static List<FieldError> CheckCodeGroups(string field,JsonArray jsonArray) {
			List<FieldError> listFieldErrors=new List<FieldError>();
			Dictionary<string,string> dictCodeGroups=new Dictionary<string,string>(StringComparer.Ordinal);
			for(int i=0;i<jsonArray.Count;i++) {
				JsonObject jsonObject=jsonArray[i]!.AsObject();
				string name=jsonObject["Name"]!.GetValue<string>();
				foreach(string code in jsonObject["PrepCodes"]!.AsArray().Select(x => x!.GetValue<string>())) {
					if(dictCodeGroups.TryGetValue(code,out string? nameOther) && nameOther!=name) {
						listFieldErrors.Add(new FieldError { Field=field+"["+i.ToString(CultureInfo.InvariantCulture)+"].PrepCodes",Code="invalid_setting_value",
							Message=code+" is also a preparation code of "+nameOther+"." });
						continue;
					}
					dictCodeGroups[code]=name;
				}
			}
			return listFieldErrors;
		}

		private JsonObject ReadValues(string part) {
			if(_dictBindings.TryGetValue(part,out PartBinding? partBinding)) {
				return partBinding.FuncGet();
			}
			return GetOrAddValues(part);
		}

		private SystemSettingValues MakeValues(string part) {
			return new SystemSettingValues { Part=part,Values=JsonDocument.Parse(ReadValues(part).ToJsonString()).RootElement.Clone(),
				DateTimeModified=DateTimeModified };
		}

		private string ETag(string part) {
			int version=_dictBindings.TryGetValue(part,out PartBinding? partBinding) ? partBinding.FuncVersion()
				: (_dictVersions.TryGetValue(part,out int versionStored) ? versionStored : 1);
			return "\"set-"+part+"-v"+version.ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private bool Has(long userNum,string permission) {
			return permission=="" || !_dictUserPermissions.TryGetValue(userNum,out HashSet<string>? hashSet) || hashSet.Contains(permission);
		}

		private (int,string,string,string,bool,bool) AnswerAssistants(RecordedRequest recordedRequest,string method,long userNum) {
			string eTag="\"ra-v"+_assistantsVersion.ToString(CultureInfo.InvariantCulture)+"\"";
			if(method=="GET") {
				return Json(200,new SpeechReviewAssistantList { Items=_listAssistants.ToList(),ServerDateTime=DateTimeOffset.UtcNow },eTag);
			}
			if(!Has(userNum,"SecurityAdmin")) {
				return Problem(403,"not_granted","Not permitted.");
			}
			if(recordedRequest.GetHeader("If-Match")!=eTag) {
				return Problem(412,"precondition_failed","The list changed since it was read.");
			}
			BodyAssistantsLast=recordedRequest.Body;
			SpeechReviewAssistantsUpdate speechReviewAssistantsUpdate=JsonSerializer.Deserialize<SpeechReviewAssistantsUpdate>(recordedRequest.Body,ApiJson.Options)!;
			if(speechReviewAssistantsUpdate.Items.Any(x => x.UserNum<=0)) {
				return Problem(422,"invalid_user","The settings were not saved.",new List<FieldError> {
					new FieldError { Field="Items",Code="invalid_user",Message="No such user." } });
			}
			_listAssistants=speechReviewAssistantsUpdate.Items.ToList();
			_assistantsVersion++;
			return Json(200,new SpeechReviewAssistantList { Items=_listAssistants.ToList(),ServerDateTime=DateTimeOffset.UtcNow },
				"\"ra-v"+_assistantsVersion.ToString(CultureInfo.InvariantCulture)+"\"");
		}

		public void ChangeAssistantsElsewhere() {
			lock(_lock) {
				_assistantsVersion++;
			}
		}

		private static Dictionary<string,string> ParseQuery(string pathAndQuery) {
			Dictionary<string,string> dictQuery=new Dictionary<string,string>(StringComparer.Ordinal);
			int index=pathAndQuery.IndexOf('?');
			if(index<0) {
				return dictQuery;
			}
			foreach(string pair in pathAndQuery.Substring(index+1).Split('&',StringSplitOptions.RemoveEmptyEntries)) {
				string[] arrayParts=pair.Split('=',2);
				dictQuery[Uri.UnescapeDataString(arrayParts[0])]=arrayParts.Length>1 ? Uri.UnescapeDataString(arrayParts[1]) : "";
			}
			return dictQuery;
		}

		private static (int,string,string,string,bool,bool) Json(int status,object value,string eTag) {
			string json=JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options);
			//A list's Next is required and null on its only page: written as the API writes it (the shared options leave nulls out).
			if(value.GetType().GetProperty("Next")!=null) {
				JsonObject jsonObject=JsonNode.Parse(json)!.AsObject();
				if(!jsonObject.ContainsKey("Next")) {
					jsonObject["Next"]=null;
				}
				json=jsonObject.ToJsonString();
			}
			return (status,json,eTag,"application/json; charset=utf-8",false,false);
		}

		private static (int,string,string,string,bool,bool) Problem(int status,string code,string title,List<FieldError>? listFieldErrors=null) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-settings-"+status,
				Detail="Synthetic detail that must never reach the log.",Errors=listFieldErrors };
			return (status,JsonSerializer.Serialize(problem,ApiJson.Options),"","application/problem+json",false,false);
		}
	}
}
