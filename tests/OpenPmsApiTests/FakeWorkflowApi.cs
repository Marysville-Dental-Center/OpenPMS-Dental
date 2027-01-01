// API-2: the workflow part of the fake OpenPMS API (docs/specs/openpms-api-mode.md, 3.7.1): job types with settings schemas, jobs (ETag,
// If-Match, 412, the 409 codes), preview and run, templates, the calendar per clinic and the sending switch (partial updates),
// runs and their items, a patient's history and the alerts, paged by Offset and Limit. Switches for 403, field errors and a repeated row.
// In memory, synthetic data only (fictional patients, 555-01xx numbers, example.com addresses).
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
	///<summary>The answer the fake gives: status, body, ETag, media type.</summary>
	public sealed class FakeAnswer {
		///<summary>The connection is cut after the request came: the claims area's fake only.</summary>
		public bool IsAbort;
		public int Status;
		public string Body="";
		public string ETag="";
		public string ContentType="application/json";
	}

	public sealed partial class FakeWorkflowApi {
		private readonly object _lock=new object();
		private readonly Dictionary<long,JsonObject> _dictJobs=new Dictionary<long,JsonObject>();
		private readonly Dictionary<long,int> _dictJobVersions=new Dictionary<long,int>();
		private readonly Dictionary<long,JsonObject> _dictTemplates=new Dictionary<long,JsonObject>();
		private readonly Dictionary<long,int> _dictTemplateVersions=new Dictionary<long,int>();
		private readonly Dictionary<string,JsonObject> _dictSingletons=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		private readonly Dictionary<string,int> _dictSingletonVersions=new Dictionary<string,int>(StringComparer.Ordinal);
		private long _jobNumLast;
		private long _templateNumLast;
		private long _runNumLast;

		public List<WorkflowJobType> ListJobTypes { get; }=new List<WorkflowJobType>();
		public List<WorkflowRun> ListRuns { get; }=new List<WorkflowRun>();
		public List<WorkflowRunItem> ListItems { get; }=new List<WorkflowRunItem>();
		public List<WorkflowAlert> ListAlerts { get; }=new List<WorkflowAlert>();
		public List<WorkflowPreviewItem> ListPreviewItems { get; }=new List<WorkflowPreviewItem>();
		///<summary>Operations answered 403 (the user lacks their permission).</summary>
		public HashSet<string> HashSetForbidden { get; }=new HashSet<string>(StringComparer.Ordinal);
		///<summary>The next create or update of a job is refused with a 400 and these field errors.</summary>
		public List<FieldError>? ListFieldErrorsNext { get; set; }
		///<summary>What a preview of a job is refused with; null: it is answered.</summary>
		public (int status,string code,string title)? RefusalOfPreview { get; set; }
		///<summary>The second page of a run's items repeats the last row of the first (offset paging over a list that changed).</summary>
		public bool IsItemsRepeated { get; set; }
		///<summary>Every body the program sent, by "METHOD path".</summary>
		public List<Tuple<string,string>> ListBodies { get; }=new List<Tuple<string,string>>();
		public int CountRuns { get; private set; }
		///<summary>OS-ALERTS: who the caller is, for listWorkflowAlerts' ForCaller=true (the alerts with no recipient, plus those this says are the
		///caller's). Null: ForCaller is ignored, as an older API would.</summary>
		public Func<WorkflowAlert,bool>? FuncForCaller { get; set; }

		public FakeWorkflowApi() {
			Seed();
		}

		#region Seed
		public const string SchemaReminder=@"{
			""type"": ""object"",
			""required"": [""Channels""],
			""properties"": {
				""Channels"": { ""type"": ""array"", ""title"": ""Send by"", ""items"": { ""type"": ""string"", ""enum"": [""Text"", ""Email""] } },
				""HoursBefore"": { ""type"": ""array"", ""title"": ""Hours before the visit"", ""items"": { ""type"": ""integer"", ""minimum"": 1, ""maximum"": 336 } },
				""AskToConfirm"": { ""type"": ""boolean"", ""title"": ""Ask the patient to confirm"" },
				""UnconfirmedTask"": { ""type"": ""object"", ""title"": ""Task when still unconfirmed"", ""properties"": {
					""TaskListNum"": { ""type"": [""integer"", ""null""], ""title"": ""Task list"" },
					""HoursBefore"": { ""type"": ""integer"", ""title"": ""Hours before"", ""minimum"": 1, ""maximum"": 72 } } },
				""Note"": { ""type"": ""string"", ""title"": ""Note for staff"", ""maxLength"": 500 }
			}
		}";

		public const string SchemaSequence=@"{
			""type"": ""object"",
			""$defs"": { ""Step"": { ""type"": ""object"", ""required"": [""Step"", ""Delay"", ""Channel""], ""properties"": {
				""Step"": { ""type"": ""string"", ""maxLength"": 40, ""title"": ""Step"" },
				""Delay"": { ""type"": ""string"", ""format"": ""duration-hms"", ""title"": ""Wait"" },
				""Channel"": { ""type"": ""string"", ""enum"": [""Text"", ""Email"", ""Task""], ""title"": ""By"" },
				""TemplateNum"": { ""type"": [""integer"", ""null""], ""title"": ""Template"" } } } },
			""required"": [""Audience"", ""Steps""],
			""properties"": {
				""Audience"": { ""type"": ""string"", ""title"": ""Who"", ""enum"": [""UnscheduledTreatment"", ""Recall"", ""MissedAppointment""] },
				""Steps"": { ""type"": ""array"", ""title"": ""Steps"", ""minItems"": 1, ""items"": { ""$ref"": ""#/$defs/Step"" } },
				""MinimumGap"": { ""type"": [""string"", ""null""], ""format"": ""duration-hms"", ""title"": ""At least this long between messages"" },
				""OpenDaysOnly"": { ""type"": ""boolean"", ""title"": ""Only on days the office is open"", ""default"": true }
			}
		}";

		private void Seed() {
			ListJobTypes.Add(new WorkflowJobType { JobType="AppointmentReminder",Title="Appointment reminders",Description="Reminds patients of their visits.",
				Category="Messaging",Availability="Available",AllowsMultiple=true,Triggers=new List<string> { "Schedule","Manual" },
				SettingsSchema=JsonDocument.Parse(SchemaReminder).RootElement.Clone(),
				DefaultSettings=JsonDocument.Parse(@"{""Channels"":[""Text""],""HoursBefore"":[72,24,2],""AskToConfirm"":true}").RootElement.Clone() });
			ListJobTypes.Add(new WorkflowJobType { JobType="FollowUpSequence",Title="Follow-up sequence",Description="Steps for one audience.",Category="Messaging",
				Availability="Available",AllowsMultiple=true,Triggers=new List<string> { "Schedule" },SettingsSchema=JsonDocument.Parse(SchemaSequence).RootElement.Clone() });
			ListJobTypes.Add(new WorkflowJobType { JobType="StaffList",Title="Staff list",Description="One staff task a day.",Category="Scheduling",
				Availability="Available",AllowsMultiple=false,Triggers=new List<string> { "Schedule" },SettingsSchema=JsonDocument.Parse(@"{""type"":""object""}").RootElement.Clone() });
			ListJobTypes.Add(new WorkflowJobType { JobType="Statements",Title="Statements",Description="Billing statements on a cycle.",Category="Billing",
				Availability="WaitingForBillingEngine",AllowsMultiple=false,Triggers=new List<string> { "Schedule" },
				SettingsSchema=JsonDocument.Parse(@"{""type"":""object""}").RootElement.Clone() });
			AddJob("AppointmentReminder","Reminders 72, 24 and 2 hours before",true,"Idle",
				@"{""Channels"":[""Text"",""Email""],""HoursBefore"":[72,24,2],""AskToConfirm"":true,""FutureOption"":{""Level"":3}}");
			AddJob("FollowUpSequence","Unscheduled treatment follow-up",false,"Paused",
				@"{""Audience"":""UnscheduledTreatment"",""Steps"":[{""Step"":""first-text"",""Delay"":""72:00:00"",""Channel"":""Text""},{""Step"":""call-task"",""Delay"":""168:00:00"",""Channel"":""Task""}]}");
			AddJob("StaffList","Morning staff list",true,"Failing",@"{}");
			AddTemplate(1,"first-text","Text","Hi {PatientFirstName}, your treatment plan is ready to schedule.");
			AddTemplate(null,null,"Email","Post-op instructions for {PatientFirstName}.");
			SetSingleton("calendar",@"{""ClinicNum"":null,""UsePracticeCalendar"":false,""TimeZone"":""America/Los_Angeles"",""QuietHours"":[" +
				string.Join(",",new[] { "Sunday","Monday","Tuesday","Wednesday","Thursday","Friday","Saturday" }.Select(x => @"{""DayOfWeek"":"""+x+@""",""Start"":""20:00"",""End"":""08:00""}"))
				+@"],""Channels"":[""Text""],""QuietDates"":[""2026-12-25""],""DateTimeModified"":""2026-11-01T08:00:00Z""}");
			SetSingleton("calendar?ClinicNum=2",@"{""ClinicNum"":2,""UsePracticeCalendar"":true,""TimeZone"":""America/Los_Angeles"",""QuietHours"":[],""Channels"":[""Text""]}");
			SetSingleton("sending",@"{""Enabled"":true,""Mode"":""Live"",""StopsManualMessages"":true,""TestRecipients"":[""+15555550142"",""test@example.com""],""Reason"":null}");
			DateTimeOffset dateTimeBase=new DateTimeOffset(2026,11,28,15,0,0,TimeSpan.Zero);
			for(int i=0;i<3;i++) {
				ListRuns.Add(new WorkflowRun { RunNum=++_runNumLast,JobNum=1,JobType="AppointmentReminder",State=i==0 ? "Running" : "Succeeded",Trigger="Schedule",
					DateTimeQueued=dateTimeBase.AddHours(-i),DateTimeStart=dateTimeBase.AddHours(-i).AddSeconds(5),
					DateTimeEnd=i==0 ? (DateTimeOffset?)null : dateTimeBase.AddHours(-i).AddMinutes(2),
					Counts=new WorkflowRunCounts { Considered=12,Sent=9,Skipped=3 } });
			}
			string[] arrayOutcomes={ "Sent","Skipped","Sent","Failed","Deferred" };
			string[] arrayReasons={ "None","NoTextConsent","None","ProviderRejected","QuietHours" };
			for(int i=0;i<150;i++) {
				ListItems.Add(new WorkflowRunItem { RunItemNum=i+1,RunNum=1,JobNum=1,JobType="AppointmentReminder",JobName="Reminders 72, 24 and 2 hours before",
					PatNum=100+(i%5),Step="Reminder",Channel="Text",Recipient="+1555555010"+(i%5).ToString(CultureInfo.InvariantCulture),Outcome=arrayOutcomes[i%5],
					Reason=arrayReasons[i%5],DateTimeOccurred=dateTimeBase.AddMinutes(-i),DedupKey="k"+i.ToString(CultureInfo.InvariantCulture) });
			}
			ListAlerts.Add(new WorkflowAlert { AlertNum=1,Kind="JobFailed",Severity="Error",State="Open",Title="The morning staff list failed",
				Detail="The task list it files into was deleted. Choose another task list in the job.",Code="task_list_missing",Source="workflow",JobNum=3,
				Occurrences=2,DateTimeRaised=dateTimeBase.AddHours(-5),DateTimeLastOccurred=dateTimeBase.AddHours(-1) });
			ListAlerts.Add(new WorkflowAlert { AlertNum=2,Kind="ProviderDown",Severity="Warning",State="Acknowledged",Title="The text message provider is not answering",
				Source="comm.texts",Occurrences=1,DateTimeRaised=dateTimeBase.AddHours(-3),DateTimeAcknowledged=dateTimeBase.AddHours(-2),AcknowledgedByUserNum=7,
				AcknowledgeNote="Called the provider." });
			for(int i=0;i<7;i++) {
				ListPreviewItems.Add(new WorkflowPreviewItem { PatNum=100+i,PatientName="Example, Patient "+(i+1).ToString(CultureInfo.InvariantCulture),Step="Reminder",
					Channel=i==3 ? null : "Text",Recipient=i==3 ? null : "+1555555010"+i.ToString(CultureInfo.InvariantCulture),TemplateNum=1,
					Outcome=i==3 ? "WouldSkip" : "WouldSend",Reason=i==3 ? "NoTextConsent" : null,Text=i==3 ? null : "Hi Patient, a reminder of your visit." });
			}
		}

		private void AddJob(string jobType,string name,bool isEnabled,string state,string settingsJson) {
			long jobNum=++_jobNumLast;
			JsonObject jsonObject=new JsonObject {
				["JobNum"]=jobNum,["JobType"]=jobType,["Name"]=name,["Enabled"]=isEnabled,["State"]=state,
				["Trigger"]=new JsonObject { ["Kind"]="Schedule",["Schedule"]=new JsonObject { ["Kind"]="Daily",["Times"]=new JsonArray("09:00") } },
				["Settings"]=JsonNode.Parse(settingsJson),["StartAt"]="2026-11-01T08:00:00Z",["Availability"]="Available",
				["LastRunAt"]="2026-11-28T17:00:00Z",["LastRunState"]=state=="Failing" ? "Failed" : "Succeeded",["NextRunAt"]=isEnabled ? "2026-11-29T17:00:00Z" : null,
			};
			_dictJobs[jobNum]=jsonObject;
			_dictJobVersions[jobNum]=1;
		}

		private void AddTemplate(long? jobNum,string? step,string channel,string body) {
			long templateNum=++_templateNumLast;
			_dictTemplates[templateNum]=new JsonObject { ["TemplateNum"]=templateNum,["JobNum"]=jobNum,["Step"]=step,["Name"]=step==null ? "Post-op instructions" : "",
				["Channel"]=channel,["Language"]="en",["Body"]=body,["DateTimeModified"]="2026-11-15T18:30:00Z",
				["Variables"]=new JsonArray(new JsonObject { ["Name"]="PatientFirstName",["Description"]="The patient's first name." }) };
			_dictTemplateVersions[templateNum]=1;
		}

		private void SetSingleton(string key,string json) {
			_dictSingletons[key]=(JsonObject)JsonNode.Parse(json)!;
			_dictSingletonVersions[key]=1;
		}
		#endregion Seed

		///<summary>PREDET-2: adds a job of a type (added to the job types when missing) with these settings; returns its JobNum.</summary>
		public long AddJobForTest(string jobType,string name,string settingsJson) {
			lock(_lock) {
				if(!ListJobTypes.Any(x => x.JobType==jobType)) {
					ListJobTypes.Add(new WorkflowJobType { JobType=jobType,Title=name,Description=name,Category="Scheduling",Availability="Available" });
				}
				AddJob(jobType,name,true,"Idle",settingsJson);
				return _jobNumLast;
			}
		}

		///<summary>INSCHECK-TIME: the insurance check as the service of specification 0f4313d serves it: TriggerFrom Practice, its schedule derived
		///from Scheduled Processes' Ins Verify Batch rows (these times; none: Schedule null, NextRunAt null). Returns its JobNum.</summary>
		public long AddInsuranceCheckForTest(bool isEnabled,params string[] arrayTimes) {
			lock(_lock) {
				if(!ListJobTypes.Any(x => x.JobType=="InsuranceCheck")) {
					ListJobTypes.Add(new WorkflowJobType { JobType="InsuranceCheck",Title="Insurance check",Description="Batch insurance verification.",
						Category="Insurance",Availability="Available",AllowsMultiple=false,Triggers=new List<string> { "Schedule" },
						SettingsSchema=JsonDocument.Parse(@"{""type"":""object""}").RootElement.Clone() });
				}
				AddJob("InsuranceCheck","Insurance check",isEnabled,isEnabled ? "Idle" : "Paused",@"{}");
				JsonObject jsonObjectJob=_dictJobs[_jobNumLast];
				jsonObjectJob["TriggerFrom"]="Practice";
				JsonArray jsonArrayTimes=new JsonArray();
				foreach(string time in arrayTimes) {
					jsonArrayTimes.Add(time);
				}
				jsonObjectJob["Trigger"]=new JsonObject { ["Kind"]="Schedule",
					["Schedule"]=arrayTimes.Length==0 ? null : new JsonObject { ["Kind"]="Daily",["Times"]=jsonArrayTimes } };
				if(arrayTimes.Length==0) {
					jsonObjectJob["NextRunAt"]=null;
				}
				return _jobNumLast;
			}
		}

		///<summary>INSCHECK-TIME: a Trigger sent for a job whose schedule is the practice's that the API refuses (422 trigger_from_practice): anything
		///but exactly {"Kind":"Schedule"}.</summary>
		private static bool IsTriggerRefusedForPractice(JsonObject jsonObjectBody) {
			if(!jsonObjectBody.TryGetPropertyValue("Trigger",out JsonNode? jsonNodeTrigger)) {
				return false;
			}
			return !(jsonNodeTrigger is JsonObject jsonObjectTrigger && jsonObjectTrigger.Count==1 && jsonObjectTrigger["Kind"]?.GetValue<string>()=="Schedule");
		}

		#region Changes behind the program's back
		public void ChangeJobElsewhere(long jobNum) {
			lock(_lock) {
				_dictJobVersions[jobNum]++;
			}
		}

		public void ChangeSingletonElsewhere(string key) {
			lock(_lock) {
				_dictSingletonVersions[key]++;
			}
		}

		///<summary>A job of another kind in the place of this one.</summary>
		public void SetJobType(long jobNum,string jobType) {
			lock(_lock) {
				_dictJobs[jobNum]["JobType"]=jobType;
				_dictJobVersions[jobNum]++;
			}
		}

		public JsonObject GetJobStored(long jobNum) {
			lock(_lock) {
				return (JsonObject)_dictJobs[jobNum].DeepClone();
			}
		}

		public JsonObject GetSingletonStored(string key) {
			lock(_lock) {
				return (JsonObject)_dictSingletons[key].DeepClone();
			}
		}
		#endregion

		///<summary>The capabilities' workflow part: every operation of API-2, except those named.</summary>
		public static SystemPart MakePart(params string[] arrayExcept) {
			SystemPart systemPart=new SystemPart { Name="workflow",Enabled=true };
			List<string> listOperations=ApiOperations.All.Select(x => x.OperationId).Where(x => x.Contains("Workflow")).Except(arrayExcept).ToList();
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/workflow",Since="1.0",Operations=listOperations });
			return systemPart;
		}

		///<summary>OS-ALERTS: the workflow part with the alerts' features listed on /workflow/alerts (AlertRecipients, PermissionRecipients).</summary>
		public static SystemPart MakePartWithAlertFeatures(params string[] arrayFeatures) {
			SystemPart systemPart=MakePart();
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/workflow/alerts",Since="1.0",Features=arrayFeatures.ToList() });
			return systemPart;
		}

		#region Answer
		public FakeAnswer Answer(string method,string path,string query,string body,string ifMatch) {
			Dictionary<string,string> dictQuery=ParseQuery(query);
			string[] arrayParts=path.Trim('/').Split('/');//workflow, jobs, 1, Preview
			string resource=arrayParts.Length>1 ? arrayParts[1] : "";
			long num=arrayParts.Length>2 && long.TryParse(arrayParts[2],NumberStyles.None,CultureInfo.InvariantCulture,out long value) ? value : 0;
			string action=arrayParts.Length>3 ? arrayParts[3] : "";
			string operationId=GetOperationId(method,resource,num,action);
			lock(_lock) {
				CurrentIfMatch=ifMatch;
				if(body!="") {
					ListBodies.Add(Tuple.Create(method+" "+path,body));
				}
				if(HashSetForbidden.Contains(operationId)) {
					return Problem(403,"forbidden","Not permitted.");
				}
				switch(resource) {
					case "jobtypes":
						return Page(ListJobTypes.Cast<object>().ToList(),dictQuery,typeof(WorkflowJobTypeList));
					case "jobs":
						return AnswerJobs(method,num,action,body,dictQuery);
					case "templates":
						return AnswerTemplates(method,num,action,body,dictQuery);
					case "calendar":
						return AnswerSingleton(method,dictQuery.TryGetValue("ClinicNum",out string? clinicNum) ? "calendar?ClinicNum="+clinicNum : "calendar",body);
					case "sending":
						return AnswerSingleton(method,"sending",body);
					case "runs":
						return AnswerRuns(method,num,action,dictQuery);
					case "history":
						long patNum=long.Parse(dictQuery["PatNum"],CultureInfo.InvariantCulture);
						return Page(ListItems.Where(x => x.PatNum==patNum).Cast<object>().ToList(),dictQuery,typeof(WorkflowRunItemList));
					case "alerts":
						return AnswerAlerts(method,num,action,body,dictQuery);
					case "hieexport":
						return AnswerHieExport(method,body);
				}
			}
			return Problem(404,"not_found","No such workflow path.");
		}

		private static string GetOperationId(string method,string resource,long num,string action) {
			switch(resource) {
				case "jobtypes": return "listWorkflowJobTypes";
				case "jobs":
					if(action=="Preview") return "previewWorkflowJob";
					if(action=="Run") return "runWorkflowJob";
					if(num==0) return method=="GET" ? "listWorkflowJobs" : "createWorkflowJob";
					return method=="GET" ? "getWorkflowJob" : method=="PUT" ? "updateWorkflowJob" : "deleteWorkflowJob";
				case "templates":
					if(action=="Preview") return "previewWorkflowTemplate";
					if(num==0) return method=="GET" ? "listWorkflowTemplates" : "createWorkflowTemplate";
					return method=="GET" ? "getWorkflowTemplate" : method=="PUT" ? "updateWorkflowTemplate" : "deleteWorkflowTemplate";
				case "calendar": return method=="GET" ? "getWorkflowCalendar" : "updateWorkflowCalendar";
				case "sending": return method=="GET" ? "getWorkflowSending" : "updateWorkflowSending";
				case "runs":
					if(action=="Cancel") return "cancelWorkflowRun";
					if(action=="items") return "listWorkflowRunItems";
					return num==0 ? "listWorkflowRuns" : "getWorkflowRun";
				case "history": return "listWorkflowHistory";
				case "alerts":
					if(action=="Acknowledge") return "acknowledgeWorkflowAlert";
					if(action=="Resolve") return "resolveWorkflowAlert";
					return num==0 ? "listWorkflowAlerts" : "getWorkflowAlert";
				case "hieexport": return "checkHieExportFolder";
			}
			return "";
		}

		private FakeAnswer AnswerJobs(string method,long jobNum,string action,string body,Dictionary<string,string> dictQuery) {
			if(jobNum==0 && method=="GET") {
				string? jobTypeQuery=dictQuery.TryGetValue("JobType",out string? jobTypeValue) ? jobTypeValue : null;
				return Page(_dictJobs.Values.Where(x => jobTypeQuery==null || x["JobType"]?.GetValue<string>()==jobTypeQuery).Select(x => (object)x.DeepClone()).ToList(),
					dictQuery,typeof(WorkflowJobList));
			}
			if(jobNum==0 && method=="POST") {
				FakeAnswer? answerErrors=TakeFieldErrors();
				if(answerErrors!=null) {
					return answerErrors;
				}
				JsonObject jsonObject=(JsonObject)JsonNode.Parse(body)!;
				string jobType=jsonObject["JobType"]!.GetValue<string>();
				WorkflowJobType? workflowJobType=ListJobTypes.FirstOrDefault(x => x.JobType==jobType);
				if(workflowJobType==null) {
					return Problem(400,"validation_failed","No such job type.");
				}
				if(workflowJobType.Availability!="Available" && jsonObject["Enabled"]?.GetValue<bool>()==true) {
					return Problem(409,"job_type_unavailable","This job type waits for the billing engine.");
				}
				if(jobType=="InsuranceCheck" && IsTriggerRefusedForPractice(jsonObject)) {
					return Problem(422,"trigger_from_practice","This job runs at the times set in the program's Scheduled Processes.");
				}
				FakeAnswer? answerDataJob=RefuseDataJobCreate(jobType,jsonObject);
				if(answerDataJob!=null) {
					return answerDataJob;
				}
				if(jobType=="InsuranceCheck" || jobType==JobTypeClaimSnapshot) {
					jsonObject["TriggerFrom"]="Practice";
				}
				long jobNumNew=++_jobNumLast;
				jsonObject["JobNum"]=jobNumNew;
				jsonObject["State"]=jsonObject["Enabled"]?.GetValue<bool>()==true ? "Idle" : "Paused";
				jsonObject["Enabled"]??=false;
				jsonObject["StartAt"]??="2026-11-29T20:00:00Z";
				jsonObject["Settings"]??=new JsonObject();
				jsonObject["Availability"]=workflowJobType.Availability;
				_dictJobs[jobNumNew]=jsonObject;
				_dictJobVersions[jobNumNew]=1;
				return Json(201,jsonObject,JobETag(jobNumNew));
			}
			if(!_dictJobs.TryGetValue(jobNum,out JsonObject? jsonObjectJob)) {
				return Problem(404,"not_found","No such job.");
			}
			if(action=="Preview" && RefusalOfPreview!=null) {
				return Problem(RefusalOfPreview.Value.status,RefusalOfPreview.Value.code,RefusalOfPreview.Value.title);
			}
			if(action=="Preview") {
				int offset=GetInt(dictQuery,"Offset",0);
				int limit=GetInt(dictQuery,"Limit",100);
				List<WorkflowPreviewItem> listPage=ListPreviewItems.Skip(offset).Take(limit).ToList();
				WorkflowPreview workflowPreview=new WorkflowPreview { JobNum=jobNum,AsOf=new DateTimeOffset(2026,11,29,18,0,0,TimeSpan.Zero),
					Counts=new WorkflowRunCounts { Considered=ListPreviewItems.Count,Sent=ListPreviewItems.Count(x => x.Outcome=="WouldSend"),Skipped=1 },
					Next=offset+limit<ListPreviewItems.Count ? "/api/v1/workflow/jobs/"+jobNum+"/Preview?Offset="+(offset+limit) : null };
				workflowPreview.Items.AddRange(listPage);
				JsonObject jsonObjectPreview=(JsonObject)JsonSerializer.SerializeToNode(workflowPreview,ApiJson.Options)!;
				jsonObjectPreview["Next"]=workflowPreview.Next;//required, null on the last page (the options leave nulls out)
				return Json(200,jsonObjectPreview,"");
			}
			if(action=="Run") {
				if(jsonObjectJob["Enabled"]?.GetValue<bool>()!=true) {
					return Problem(409,"job_disabled","The job is paused.");
				}
				CountRuns++;
				WorkflowRun workflowRun=new WorkflowRun { RunNum=++_runNumLast,JobNum=jobNum,JobType=jsonObjectJob["JobType"]!.GetValue<string>(),State="Queued",
					Trigger="Manual",DateTimeQueued=DateTimeOffset.UtcNow,Counts=new WorkflowRunCounts(),
					Note=JsonNode.Parse(body==""? "{}" : body)?["Note"]?.GetValue<string>() };
				ListRuns.Insert(0,workflowRun);
				return Json(202,workflowRun,"");
			}
			string eTag=JobETag(jobNum);
			if(method=="GET") {
				return Json(200,jsonObjectJob,eTag);
			}
			if(method=="PUT" || method=="DELETE") {
				if(CurrentIfMatch!=eTag) {
					return Problem(412,"precondition_failed","The job changed since it was read.");
				}
			}
			if(method=="DELETE") {
				if(jsonObjectJob["State"]?.GetValue<string>()=="Running") {
					return Problem(409,"run_in_progress","A run is in progress.");
				}
				if(IsDataJobRequired(jsonObjectJob)) {
					return Problem(409,"job_required","This job cannot be deleted: pause it instead.");
				}
				_dictJobs.Remove(jobNum);
				return new FakeAnswer { Status=204 };
			}
			if(method=="PUT") {
				FakeAnswer? answerErrors=TakeFieldErrors();
				if(answerErrors!=null) {
					return answerErrors;
				}
				JsonObject jsonObjectChanges=(JsonObject)JsonNode.Parse(body)!;
				if(jsonObjectChanges.Count==0) {
					return Problem(400,"validation_failed","Send at least one field.");
				}
				if(jsonObjectChanges["Enabled"]?.GetValue<bool>()==true && jsonObjectJob["Availability"]?.GetValue<string>()!="Available") {
					return Problem(409,"job_type_unavailable","This job type cannot be enabled.");
				}
				if(jsonObjectJob["TriggerFrom"]?.GetValue<string>()=="Practice" && IsTriggerRefusedForPractice(jsonObjectChanges)) {
					return Problem(422,"trigger_from_practice",GetTriggerFromPracticeTitle(jsonObjectJob["JobType"]?.GetValue<string>()??""));
				}
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectChanges) {
					jsonObjectJob[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				if(jsonObjectChanges.ContainsKey("Enabled")) {
					jsonObjectJob["State"]=jsonObjectChanges["Enabled"]!.GetValue<bool>() ? "Idle" : "Paused";
				}
				_dictJobVersions[jobNum]++;
				return Json(200,jsonObjectJob,JobETag(jobNum));
			}
			return Problem(405,"method_not_allowed","No.");
		}

		private string JobETag(long jobNum) {
			return "\"j"+jobNum.ToString(CultureInfo.InvariantCulture)+"-"+_dictJobVersions[jobNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private FakeAnswer AnswerTemplates(string method,long templateNum,string action,string body,Dictionary<string,string> dictQuery) {
			if(templateNum==0 && method=="GET") {
				return Page(_dictTemplates.Values.Select(x => (object)x.DeepClone()).ToList(),dictQuery,typeof(WorkflowTemplateList));
			}
			if(templateNum==0 && method=="POST") {
				JsonObject jsonObject=(JsonObject)JsonNode.Parse(body)!;
				if((jsonObject["Body"]?.GetValue<string>()??"").Contains("{Unknown}")) {
					return Problem(400,"unknown_variable","The text uses a variable that does not exist.",new List<FieldError> { new FieldError { Field="Body",Code="unknown_variable",
						Message="{Unknown} is not a variable of this template." } });
				}
				long templateNumNew=++_templateNumLast;
				jsonObject["TemplateNum"]=templateNumNew;
				_dictTemplates[templateNumNew]=jsonObject;
				_dictTemplateVersions[templateNumNew]=1;
				return Json(201,jsonObject,TemplateETag(templateNumNew));
			}
			if(!_dictTemplates.TryGetValue(templateNum,out JsonObject? jsonObjectTemplate)) {
				return Problem(404,"not_found","No such template.");
			}
			if(action=="Preview") {
				JsonObject? jsonObjectRequest=body=="" ? null : JsonNode.Parse(body) as JsonObject;
				string text=jsonObjectRequest?["Body"]?.GetValue<string>()??jsonObjectTemplate["Body"]!.GetValue<string>();
				string rendered=text.Replace("{PatientFirstName}","Alex");
				WorkflowTemplatePreview workflowTemplatePreview=new WorkflowTemplatePreview { Body=rendered,Length=rendered.Length,Segments=1,
					MissingVariables=new List<string>(),UnknownVariables=text.Contains("{Unknown}") ? new List<string> { "Unknown" } : new List<string>() };
				return Json(200,workflowTemplatePreview,"");
			}
			string eTag=TemplateETag(templateNum);
			if(method=="GET") {
				return Json(200,jsonObjectTemplate,eTag);
			}
			if(CurrentIfMatch!=eTag) {
				return Problem(412,"precondition_failed","The template changed since it was read.");
			}
			if(method=="DELETE") {
				_dictTemplates.Remove(templateNum);
				return new FakeAnswer { Status=204 };
			}
			JsonObject jsonObjectChanges=(JsonObject)JsonNode.Parse(body)!;
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectChanges) {
				jsonObjectTemplate[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
			_dictTemplateVersions[templateNum]++;
			return Json(200,jsonObjectTemplate,TemplateETag(templateNum));
		}

		private string TemplateETag(long templateNum) {
			return "\"t"+templateNum.ToString(CultureInfo.InvariantCulture)+"-"+_dictTemplateVersions[templateNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}

		///<summary>The settings, a calendar or the sending switch: GET with its ETag; PUT changes only the fields sent (as the specification says).</summary>
		private FakeAnswer AnswerSingleton(string method,string key,string body) {
			if(!_dictSingletons.TryGetValue(key,out JsonObject? jsonObject)) {
				if(method=="GET") {
					return Problem(404,"not_found","No such calendar.");
				}
				jsonObject=new JsonObject();
				_dictSingletons[key]=jsonObject;
				_dictSingletonVersions[key]=1;
			}
			string eTag="\"s-"+key+"-"+_dictSingletonVersions[key].ToString(CultureInfo.InvariantCulture)+"\"";
			if(method=="GET") {
				return Json(200,jsonObject,eTag);
			}
			if(CurrentIfMatch!=eTag) {
				return Problem(412,"precondition_failed","It changed since it was read.");
			}
			JsonObject jsonObjectChanges=(JsonObject)JsonNode.Parse(body)!;
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectChanges) {
				jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
			}
			_dictSingletonVersions[key]++;
			return Json(200,jsonObject,"\"s-"+key+"-"+_dictSingletonVersions[key].ToString(CultureInfo.InvariantCulture)+"\"");
		}

		private FakeAnswer AnswerRuns(string method,long runNum,string action,Dictionary<string,string> dictQuery) {
			if(runNum==0) {
				return Page(ListRuns.Cast<object>().ToList(),dictQuery,typeof(WorkflowRunList));
			}
			WorkflowRun? workflowRun=ListRuns.FirstOrDefault(x => x.RunNum==runNum);
			if(workflowRun==null) {
				return Problem(404,"not_found","No such run.");
			}
			if(action=="Cancel") {
				if(workflowRun.State!="Queued" && workflowRun.State!="Running") {
					return Problem(409,"run_ended","The run has ended.");
				}
				workflowRun.State="Cancelled";
				return Json(200,workflowRun,"");
			}
			if(action=="items") {
				List<object> listItems=ListItems.Where(x => x.RunNum==runNum).Cast<object>().ToList();
				int offset=GetInt(dictQuery,"Offset",0);
				if(IsItemsRepeated && offset>0) {
					dictQuery["Offset"]=(offset-1).ToString(CultureInfo.InvariantCulture);//the list moved by one: the first row of this page was the last of the one before
				}
				return Page(listItems,dictQuery,typeof(WorkflowRunItemList));
			}
			return Json(200,workflowRun,"\"r1\"");
		}

		private FakeAnswer AnswerAlerts(string method,long alertNum,string action,string body,Dictionary<string,string> dictQuery) {
			if(alertNum==0) {
				List<WorkflowAlert> listAlerts=ListAlerts.ToList();
				if(dictQuery.TryGetValue("State",out string? state)) {
					listAlerts=listAlerts.Where(x => x.State==state).ToList();
				}
				else {
					listAlerts=listAlerts.Where(x => x.State!="Resolved").ToList();
				}
				if(FuncForCaller!=null && dictQuery.TryGetValue("ForCaller",out string? forCaller) && forCaller=="true") {
					listAlerts=listAlerts.Where(x => (x.RecipientUserNum??0)<=0 && (x.RecipientUserGroupNum??0)<=0 && string.IsNullOrEmpty(x.RecipientPermission)
						|| FuncForCaller(x)).ToList();
				}
				if(dictQuery.TryGetValue("ProvNum",out string? provNum)) {//CH-AUTO-2: the provider's part of the work list (For.ProvNum)
					listAlerts=listAlerts.Where(x => (x.For?.ProvNum??0).ToString(System.Globalization.CultureInfo.InvariantCulture)==provNum).ToList();
				}
				return Page(listAlerts.OrderBy(x => x.State=="Open" ? 0 : 1).Cast<object>().ToList(),dictQuery,typeof(WorkflowAlertList));
			}
			WorkflowAlert? workflowAlert=ListAlerts.FirstOrDefault(x => x.AlertNum==alertNum);
			if(workflowAlert==null) {
				return Problem(404,"not_found","No such alert.");
			}
			string? note=body=="" ? null : JsonNode.Parse(body)?["Note"]?.GetValue<string>();
			if(action=="Acknowledge") {
				if(workflowAlert.State=="Resolved") {
					return Problem(409,"alert_resolved","The alert is resolved.");
				}
				workflowAlert.State="Acknowledged";
				workflowAlert.AcknowledgeNote=note;
				workflowAlert.DateTimeAcknowledged=DateTimeOffset.UtcNow;
				return Json(200,workflowAlert,"\"a\"");
			}
			if(action=="Resolve") {
				if(workflowAlert.Kind=="Reminder" || workflowAlert.Kind=="Stock") {
					return Problem(409,"resolves_itself","A reminder or stock alert resolves itself once the work is done.");
				}
				workflowAlert.State="Resolved";
				workflowAlert.ResolveNote=note;
				workflowAlert.ResolvedBy="Person";
				workflowAlert.DateTimeResolved=DateTimeOffset.UtcNow;
				return Json(200,workflowAlert,"\"a\"");
			}
			return Json(200,workflowAlert,"\"a\"");
		}
		#endregion Answer

		#region Helpers
		///<summary>The If-Match of the request being answered.</summary>
		public string CurrentIfMatch { get; set; }="";

		private FakeAnswer? TakeFieldErrors() {
			if(ListFieldErrorsNext==null) {
				return null;
			}
			List<FieldError> listFieldErrors=ListFieldErrorsNext;
			ListFieldErrorsNext=null;
			return Problem(400,"validation_failed","The settings do not match the job type.",listFieldErrors);
		}

		///<summary>A page of a list: Items from Offset, at most Limit, Next when there is more, ServerDateTime.</summary>
		private static FakeAnswer Page(List<object> listItems,Dictionary<string,string> dictQuery,Type typeList) {
			int offset=GetInt(dictQuery,"Offset",0);
			int limit=GetInt(dictQuery,"Limit",100);
			JsonArray jsonArray=new JsonArray();
			foreach(object item in listItems.Skip(offset).Take(limit)) {
				jsonArray.Add(item is JsonNode jsonNode ? jsonNode.DeepClone() : JsonSerializer.SerializeToNode(item,item.GetType(),ApiJson.Options));
			}
			JsonObject jsonObject=new JsonObject {
				["Items"]=jsonArray,
				["Next"]=offset+limit<listItems.Count ? "https://elsewhere.example.com/api/v1/next?Offset="+(offset+limit).ToString(CultureInfo.InvariantCulture) : null,
				["ServerDateTime"]="2026-11-29T18:00:00Z",
			};
			return new FakeAnswer { Status=200,Body=jsonObject.ToJsonString() };
		}

		private static int GetInt(Dictionary<string,string> dictQuery,string name,int defaultValue) {
			return dictQuery.TryGetValue(name,out string? text) && int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out int value) ? value : defaultValue;
		}

		private static Dictionary<string,string> ParseQuery(string query) {
			Dictionary<string,string> dictQuery=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(string pair in query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries)) {
				int indexEquals=pair.IndexOf('=');
				string name=Uri.UnescapeDataString(indexEquals<0 ? pair : pair.Substring(0,indexEquals));
				dictQuery[name]=indexEquals<0 ? "" : Uri.UnescapeDataString(pair.Substring(indexEquals+1));
			}
			return dictQuery;
		}

		private static FakeAnswer Json(int status,object value,string eTag) {
			string body=value is JsonNode jsonNode ? jsonNode.ToJsonString() : JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options);
			return new FakeAnswer { Status=status,Body=body,ETag=eTag };
		}

		private static FakeAnswer Problem(int status,string code,string title,List<FieldError>? listFieldErrors=null) {
			Problem problem=new Problem { Type="https://api.example.com/problems/"+code,Title=title,Status=status,Code=code,Instance="req-wf-"+status,
				Detail="Synthetic detail that must never reach the log.",Errors=listFieldErrors };
			return new FakeAnswer { Status=status,Body=JsonSerializer.Serialize(problem,ApiJson.Options),ContentType="application/problem+json" };
		}
		#endregion Helpers
	}
}
