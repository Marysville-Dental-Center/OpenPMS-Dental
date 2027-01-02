// API-2: the workflow part of the OpenPMS API, one method per operation (docs/specs/openpms-api-mode.md, section 3.7.1, "The adapter").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>One page of a list: its rows, whether the API has more (Next was not null), and the Offset of the next page (computed here; the
	///server's Next link is never followed).</summary>
	public sealed class WorkflowPage<T> {
		public List<T> Items { get; }=new List<T>();
		public bool IsMore { get; set; }
		public int OffsetNext { get; set; }
	}

	///<summary>The workflow operations through the signed-in user's session (3.5). No state of its own: the ETags are the connection's (ApiETags, by
	///resource path; the calendar by path and ClinicNum). Every method is synchronous and throws ApiException; the windows call it on a background
	///thread (3.3). An update or delete needs the object's ETag, read by its Get first.</summary>
	public sealed class ApiWorkflow {
		///<summary>At most this many pages of a list without patients are read at once.</summary>
		public const int MaxPages=10;
		public const int PageSizeDefault=100;
		///<summary>OS-ALERTS: the resource the alerts' features are listed on.</summary>
		public const string ResourcePathAlerts="/workflow/alerts";
		///<summary>OS-ALERTS: alerts carry RecipientUserNum and RecipientUserGroupNum, and listWorkflowAlerts takes ForCaller.</summary>
		public const string FeatureAlertRecipients="AlertRecipients";
		///<summary>OS-ALERTS: alerts carry RecipientPermission (the holders of a permission), and ForCaller includes them.</summary>
		public const string FeaturePermissionRecipients="PermissionRecipients";
		private readonly ApiSession _apiSession;
		private readonly ApiETags _apiETags;

		///<summary>The page size: the smaller of 100 and the server's Limits.MaxPageSize.</summary>
		public int PageSize { get; }
		///<summary>OS-ALERTS: the server lists AlertRecipients, so the alerts are read with ForCaller=true (those for this user only).</summary>
		public bool IsForCaller { get; }

		public ApiWorkflow(ApiSession apiSession,ApiETags apiETags,SystemCapabilities? systemCapabilities=null) {
			_apiSession=apiSession;
			_apiETags=apiETags;
			int maxPageSize=systemCapabilities?.Limits?.MaxPageSize??PageSizeDefault;
			PageSize=Math.Max(1,Math.Min(PageSizeDefault,maxPageSize));
			IsForCaller=systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePathAlerts,FeatureAlertRecipients);
		}

		private ApiResponse<T> Send<T>(ApiCall apiCall) where T:class {
			return _apiSession.Send<T>(apiCall);
		}

		///<summary>Something new, or a run: the same again as the next save after no answer came is there once (KeptCreates.Send).</summary>
		private ApiResponse<T> SendNew<T>(ApiCall apiCall) where T:class {
			return Rows.KeptCreates.Send<T>(_apiSession,new object(),apiCall);
		}

		#region Helpers
		private static Dictionary<string,long> Path(string name,long value) {
			return new Dictionary<string,long> { { name,value } };
		}

		private static string Number(long value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The resource path an ETag is kept under (relative, as the operation's path).</summary>
		public static string GetResource(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? dictPathValues,long? clinicNum=null) {
			string resource=apiOperation.GetRelativePath(dictPathValues);
			if(clinicNum!=null) {
				resource+="?ClinicNum="+Number(clinicNum.Value);
			}
			return resource;
		}

		private string GetETagOrThrow(string resource,ApiOperation apiOperation) {
			string eTag=_apiETags.Get(resource);
			if(eTag=="") {
				throw new InvalidOperationException(apiOperation.OperationId+" needs the object read first (its ETag).");
			}
			return eTag;
		}

		///<summary>Reads pages of a list: one page from offset (isAll false), or up to MaxPages (isAll true); a row whose key it already has (this call's,
		///or hashSetKeysSeen: the rows of earlier pages the window shows) is dropped, and its key added there.</summary>
		private WorkflowPage<TItem> ReadPages<TList,TItem>(ApiOperation apiOperation,IReadOnlyDictionary<string,long>? dictPathValues,
			List<KeyValuePair<string,string>> listQuery,Func<TList,List<TItem>> funcItems,Func<TList,string?> funcNext,Func<TItem,string> funcKey,
			int offset,bool isAll,HashSet<string>? hashSetKeysSeen=null) where TList:class
		{
			WorkflowPage<TItem> workflowPage=new WorkflowPage<TItem>();
			HashSet<string> hashSetKeys=hashSetKeysSeen??new HashSet<string>(StringComparer.Ordinal);
			int offsetCur=offset;
			for(int page=0;page<(isAll ? MaxPages : 1);page++) {
				List<KeyValuePair<string,string>> listQueryPage=new List<KeyValuePair<string,string>>(listQuery);
				if(apiOperation!=ApiOperations.ListWorkflowJobTypes) {//the whole list in one answer: it takes no Limit
					listQueryPage.Add(new KeyValuePair<string,string>("Limit",Number(PageSize)));
				}
				if(offsetCur>0) {
					listQueryPage.Add(new KeyValuePair<string,string>("Offset",Number(offsetCur)));
				}
				ApiCall apiCall=new ApiCall(apiOperation) { PathValues=dictPathValues,Query=listQueryPage };
				TList list=Send<TList>(apiCall).Value!;
				List<TItem> listItems=funcItems(list)??new List<TItem>();
				offsetCur+=listItems.Count;
				foreach(TItem item in listItems) {
					string key=funcKey(item);
					if(key!="" && !hashSetKeys.Add(key)) {
						continue;
					}
					workflowPage.Items.Add(item);
				}
				workflowPage.IsMore=funcNext(list)!=null && listItems.Count>0;
				workflowPage.OffsetNext=offsetCur;
				if(!workflowPage.IsMore) {
					break;
				}
			}
			return workflowPage;
		}

		private static List<KeyValuePair<string,string>> Query(params (string name,string? value)[] arrayPairs) {
			return arrayPairs.Where(x => x.value!=null).Select(x => new KeyValuePair<string,string>(x.name,x.value!)).ToList();
		}
		#endregion Helpers

		#region Jobs
		public WorkflowPage<WorkflowJobType> ListJobTypes() {
			return ReadPages<WorkflowJobTypeList,WorkflowJobType>(ApiOperations.ListWorkflowJobTypes,null,Query(),x => x.Items,x => x.Next,x => x.JobType,0,true);
		}

		public WorkflowPage<WorkflowJob> ListJobs() {
			return ReadPages<WorkflowJobList,WorkflowJob>(ApiOperations.ListWorkflowJobs,null,Query(),x => x.Items,x => x.Next,x => Number(x.JobNum),0,true);
		}

		///<summary>INSCHECK-TIME: the jobs of one type (listWorkflowJobs?JobType=).</summary>
		public WorkflowPage<WorkflowJob> ListJobs(string jobType) {
			return ReadPages<WorkflowJobList,WorkflowJob>(ApiOperations.ListWorkflowJobs,null,Query(("JobType",jobType)),x => x.Items,x => x.Next,
				x => Number(x.JobNum),0,true);
		}

		///<summary>One job, its ETag kept for the next change.</summary>
		public WorkflowJob GetJob(long jobNum) {
			Dictionary<string,long> dictPath=Path("JobNum",jobNum);
			ApiResponse<WorkflowJob> apiResponse=Send<WorkflowJob>(new ApiCall(ApiOperations.GetWorkflowJob) { PathValues=dictPath });
			_apiETags.Remember(GetResource(ApiOperations.GetWorkflowJob,dictPath),apiResponse.ETag);
			return apiResponse.Value!;
		}

		///<summary>Creates a job from the job form's object (JobType, Name, Trigger, Settings...). Saved off unless the object says otherwise.</summary>
		public WorkflowJob CreateJob(JsonObject jsonObjectJob) {
			ApiResponse<WorkflowJob> apiResponse=SendNew<WorkflowJob>(new ApiCall(ApiOperations.CreateWorkflowJob) { Body=jsonObjectJob });
			WorkflowJob workflowJob=apiResponse.Value!;
			_apiETags.Remember(GetResource(ApiOperations.GetWorkflowJob,Path("JobNum",workflowJob.JobNum)),apiResponse.ETag);
			return workflowJob;
		}

		///<summary>Sends the changed fields of a job (read by GetJob first) with its ETag.</summary>
		public WorkflowJob UpdateJob(long jobNum,JsonObject jsonObjectChanges) {
			Dictionary<string,long> dictPath=Path("JobNum",jobNum);
			string resource=GetResource(ApiOperations.GetWorkflowJob,dictPath);
			ApiResponse<WorkflowJob> apiResponse=Send<WorkflowJob>(new ApiCall(ApiOperations.UpdateWorkflowJob) { PathValues=dictPath,Body=jsonObjectChanges,
				IfMatch=GetETagOrThrow(resource,ApiOperations.UpdateWorkflowJob) });
			_apiETags.Remember(resource,apiResponse.ETag);
			return apiResponse.Value!;
		}

		///<summary>Turns a job on or off: reads it alone (its ETag), then sends Enabled only.</summary>
		public WorkflowJob SetJobEnabled(long jobNum,bool isEnabled) {
			GetJob(jobNum);
			return UpdateJob(jobNum,new JsonObject { ["Enabled"]=isEnabled });
		}

		///<summary>Deletes a job: reads it alone (its ETag), then deletes it.</summary>
		public void DeleteJob(long jobNum) {
			Dictionary<string,long> dictPath=Path("JobNum",jobNum);
			GetJob(jobNum);
			string resource=GetResource(ApiOperations.GetWorkflowJob,dictPath);
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteWorkflowJob) { PathValues=dictPath,IfMatch=GetETagOrThrow(resource,ApiOperations.DeleteWorkflowJob) });
			_apiETags.Forget(resource);
		}

		///<summary>One page of what a run would do now (patients: one page at a time, 3.7.1). settings: unsaved settings to preview instead, or null.
		///</summary>
		public WorkflowPreview PreviewJob(long jobNum,JsonObject? jsonObjectSettings,bool isIncludeText,int offset) {
			JsonObject jsonObjectBody=new JsonObject { ["IncludeText"]=isIncludeText };
			if(jsonObjectSettings!=null) {
				jsonObjectBody["Settings"]=jsonObjectSettings.DeepClone();
			}
			List<KeyValuePair<string,string>> listQuery=Query(("Limit",Number(PageSize)),("Offset",offset>0 ? Number(offset) : null));
			return Send<WorkflowPreview>(new ApiCall(ApiOperations.PreviewWorkflowJob) { PathValues=Path("JobNum",jobNum),Body=jsonObjectBody,Query=listQuery }).Value!;
		}

		///<summary>Starts a run now (202: the run, queued).</summary>
		public WorkflowRun RunJob(long jobNum,string note) {
			RunWorkflowJobRequest runWorkflowJobRequest=new RunWorkflowJobRequest { Note=string.IsNullOrWhiteSpace(note) ? null : note.Trim() };
			return SendNew<WorkflowRun>(new ApiCall(ApiOperations.RunWorkflowJob) { PathValues=Path("JobNum",jobNum),Body=runWorkflowJobRequest }).Value!;
		}

		///<summary>OS-DATA: whether the API's HIE export can write into the folder HIE Setup names (checkHieExportFolder; 200 whatever the answer).</summary>
		public WorkflowHieExportFolder CheckHieExportFolder(string pathExportCCD) {
			WorkflowHieExportFolderCheck workflowHieExportFolderCheck=new WorkflowHieExportFolderCheck { PathExportCCD=pathExportCCD };
			return Send<WorkflowHieExportFolder>(new ApiCall(ApiOperations.CheckHieExportFolder) { Body=workflowHieExportFolderCheck }).Value!;
		}
		#endregion Jobs

		#region Templates
		public WorkflowPage<WorkflowTemplate> ListTemplates() {
			return ReadPages<WorkflowTemplateList,WorkflowTemplate>(ApiOperations.ListWorkflowTemplates,null,Query(),x => x.Items,x => x.Next,
				x => Number(x.TemplateNum),0,true);
		}

		public WorkflowTemplate GetTemplate(long templateNum) {
			Dictionary<string,long> dictPath=Path("TemplateNum",templateNum);
			ApiResponse<WorkflowTemplate> apiResponse=Send<WorkflowTemplate>(new ApiCall(ApiOperations.GetWorkflowTemplate) { PathValues=dictPath });
			_apiETags.Remember(GetResource(ApiOperations.GetWorkflowTemplate,dictPath),apiResponse.ETag);
			return apiResponse.Value!;
		}

		public WorkflowTemplate CreateTemplate(JsonObject jsonObjectTemplate) {
			ApiResponse<WorkflowTemplate> apiResponse=SendNew<WorkflowTemplate>(new ApiCall(ApiOperations.CreateWorkflowTemplate) { Body=jsonObjectTemplate });
			_apiETags.Remember(GetResource(ApiOperations.GetWorkflowTemplate,Path("TemplateNum",apiResponse.Value!.TemplateNum)),apiResponse.ETag);
			return apiResponse.Value!;
		}

		public WorkflowTemplate UpdateTemplate(long templateNum,JsonObject jsonObjectChanges) {
			Dictionary<string,long> dictPath=Path("TemplateNum",templateNum);
			string resource=GetResource(ApiOperations.GetWorkflowTemplate,dictPath);
			ApiResponse<WorkflowTemplate> apiResponse=Send<WorkflowTemplate>(new ApiCall(ApiOperations.UpdateWorkflowTemplate) { PathValues=dictPath,
				Body=jsonObjectChanges,IfMatch=GetETagOrThrow(resource,ApiOperations.UpdateWorkflowTemplate) });
			_apiETags.Remember(resource,apiResponse.ETag);
			return apiResponse.Value!;
		}

		public void DeleteTemplate(long templateNum) {
			Dictionary<string,long> dictPath=Path("TemplateNum",templateNum);
			GetTemplate(templateNum);
			string resource=GetResource(ApiOperations.GetWorkflowTemplate,dictPath);
			Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteWorkflowTemplate) { PathValues=dictPath,
				IfMatch=GetETagOrThrow(resource,ApiOperations.DeleteWorkflowTemplate) });
			_apiETags.Forget(resource);
		}

		///<summary>Renders the template with the API's sample values: its stored text, or the unsaved subject and text given.</summary>
		public WorkflowTemplatePreview PreviewTemplate(long templateNum,string? subject,string? body,string? bodyHtml) {
			WorkflowTemplatePreviewRequest workflowTemplatePreviewRequest=new WorkflowTemplatePreviewRequest { Subject=subject,Body=body,BodyHtml=bodyHtml };
			return Send<WorkflowTemplatePreview>(new ApiCall(ApiOperations.PreviewWorkflowTemplate) { PathValues=Path("TemplateNum",templateNum),
				Body=workflowTemplatePreviewRequest }).Value!;
		}
		#endregion Templates

		#region Settings, calendar, sending
		///<summary>API-SET-1: the workflow settings from the settings catalog (part Workflow): its entries and values, the values' ETag kept.</summary>
		public ApiSettingsSection GetSettings() {
			return new ApiSettingsClient(() => _apiSession,_apiETags).ReadSection(ApiSettingsParts.Workflow);
		}

		///<summary>API-SET-1: sends the changed keys (updateSettingValues) with the ETag the settings were read with; a 412 says to reload them.</summary>
		public ApiSettingsSection UpdateSettings(JsonObject jsonObjectChanges,List<SystemSetting> listEntries) {
			string eTag=_apiETags.Get(ApiSettingsClient.GetValuesResource(ApiSettingsParts.Workflow));
			return new ApiSettingsClient(() => _apiSession,_apiETags).SaveValues(ApiSettingsParts.Workflow,jsonObjectChanges,eTag,listEntries);
		}

		///<summary>The quiet hours of a clinic, or the practice's (clinicNum null); the ETag kept by path and ClinicNum.</summary>
		public JsonObject GetCalendar(long? clinicNum) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetWorkflowCalendar) { Query=Query(("ClinicNum",clinicNum==null ? null : Number(clinicNum.Value))) };
			ApiResponse<JsonObject> apiResponse=Send<JsonObject>(apiCall);
			_apiETags.Remember(GetResource(ApiOperations.GetWorkflowCalendar,null,clinicNum),apiResponse.ETag);
			return apiResponse.Value!;
		}

		public JsonObject UpdateCalendar(long? clinicNum,JsonObject jsonObjectChanges) {
			string resource=GetResource(ApiOperations.GetWorkflowCalendar,null,clinicNum);
			ApiCall apiCall=new ApiCall(ApiOperations.UpdateWorkflowCalendar) { Query=Query(("ClinicNum",clinicNum==null ? null : Number(clinicNum.Value))),
				Body=jsonObjectChanges,IfMatch=GetETagOrThrow(resource,ApiOperations.UpdateWorkflowCalendar) };
			ApiResponse<JsonObject> apiResponse=Send<JsonObject>(apiCall);
			_apiETags.Remember(resource,apiResponse.ETag);
			return apiResponse.Value!;
		}

		public JsonObject GetSending() {
			ApiResponse<JsonObject> apiResponse=Send<JsonObject>(new ApiCall(ApiOperations.GetWorkflowSending));
			_apiETags.Remember(GetResource(ApiOperations.GetWorkflowSending,null),apiResponse.ETag);
			return apiResponse.Value!;
		}

		public JsonObject UpdateSending(JsonObject jsonObjectChanges) {
			string resource=GetResource(ApiOperations.GetWorkflowSending,null);
			ApiResponse<JsonObject> apiResponse=Send<JsonObject>(new ApiCall(ApiOperations.UpdateWorkflowSending) { Body=jsonObjectChanges,
				IfMatch=GetETagOrThrow(resource,ApiOperations.UpdateWorkflowSending) });
			_apiETags.Remember(resource,apiResponse.ETag);
			return apiResponse.Value!;
		}
		#endregion Settings, calendar, sending

		#region Runs and history
		public WorkflowPage<WorkflowRun> ListRuns(long? jobNum) {
			return ReadPages<WorkflowRunList,WorkflowRun>(ApiOperations.ListWorkflowRuns,null,Query(("JobNum",jobNum==null ? null : Number(jobNum.Value))),
				x => x.Items,x => x.Next,x => Number(x.RunNum),0,true);
		}

		public WorkflowRun GetRun(long runNum) {
			return Send<WorkflowRun>(new ApiCall(ApiOperations.GetWorkflowRun) { PathValues=Path("RunNum",runNum) }).Value!;
		}

		public WorkflowRun CancelRun(long runNum) {
			return Send<WorkflowRun>(new ApiCall(ApiOperations.CancelWorkflowRun) { PathValues=Path("RunNum",runNum) }).Value!;
		}

		///<summary>One page of a run's items (they name patients).</summary>
		public WorkflowPage<WorkflowRunItem> ListRunItems(long runNum,int offset,HashSet<string>? hashSetKeysSeen=null) {
			return ReadPages<WorkflowRunItemList,WorkflowRunItem>(ApiOperations.ListWorkflowRunItems,Path("RunNum",runNum),Query(),x => x.Items,x => x.Next,
				x => Number(x.RunItemNum),offset,false,hashSetKeysSeen);
		}

		///<summary>One page of everything workflow did for a patient, newest first.</summary>
		public WorkflowPage<WorkflowRunItem> ListHistory(long patNum,int offset,HashSet<string>? hashSetKeysSeen=null) {
			return ReadPages<WorkflowRunItemList,WorkflowRunItem>(ApiOperations.ListWorkflowHistory,null,Query(("PatNum",Number(patNum))),x => x.Items,
				x => x.Next,x => Number(x.RunItemNum),offset,false,hashSetKeysSeen);
		}
		#endregion Runs and history

		#region Alerts
		///<summary>The open and acknowledged alerts (no State: the API's default), open ones first; only those for this user (ForCaller) when the API
		///lists AlertRecipients (OS-ALERTS).</summary>
		public WorkflowPage<WorkflowAlert> ListAlerts() {
			return ReadPages<WorkflowAlertList,WorkflowAlert>(ApiOperations.ListWorkflowAlerts,null,Query(("ForCaller",ForCallerValue())),x => x.Items,
				x => x.Next,x => Number(x.AlertNum),0,true);
		}

		///<summary>CH-AUTO-2: the open and acknowledged alerts for a provider (ProvNum: For.ProvNum, the provider's own part of the work list), with
		///ForCaller as ListAlerts sends it.</summary>
		public WorkflowPage<WorkflowAlert> ListAlerts(long provNum) {
			return ReadPages<WorkflowAlertList,WorkflowAlert>(ApiOperations.ListWorkflowAlerts,null,Query(("ForCaller",ForCallerValue()),("ProvNum",Number(provNum))),
				x => x.Items,x => x.Next,x => Number(x.AlertNum),0,true);
		}

		///<summary>ForCaller's value: "true" when the API lists AlertRecipients, else null (not sent, so an older server is asked as before).</summary>
		private string? ForCallerValue() {
			return IsForCaller ? "true" : null;
		}

		///<summary>The open alerts' count from one request (Limit = PageSize); isMore when a full page came back with more to come. Only those for this
		///user (ForCaller) when the API lists AlertRecipients (OS-ALERTS).</summary>
		public int CountOpenAlerts(out bool isMore) {
			WorkflowAlertList workflowAlertList=Send<WorkflowAlertList>(new ApiCall(ApiOperations.ListWorkflowAlerts) {
				Query=Query(("State","Open"),("ForCaller",ForCallerValue()),("Limit",Number(PageSize))) }).Value!;
			int count=(workflowAlertList.Items??new List<WorkflowAlert>()).Count;
			isMore=workflowAlertList.Next!=null || count>=PageSize;
			return count;
		}

		public WorkflowAlert GetAlert(long alertNum) {
			return Send<WorkflowAlert>(new ApiCall(ApiOperations.GetWorkflowAlert) { PathValues=Path("AlertNum",alertNum) }).Value!;
		}

		public WorkflowAlert AcknowledgeAlert(long alertNum,string note) {
			AcknowledgeWorkflowAlertRequest acknowledgeWorkflowAlertRequest=new AcknowledgeWorkflowAlertRequest { Note=string.IsNullOrWhiteSpace(note) ? null : note.Trim() };
			return Send<WorkflowAlert>(new ApiCall(ApiOperations.AcknowledgeWorkflowAlert) { PathValues=Path("AlertNum",alertNum),
				Body=acknowledgeWorkflowAlertRequest }).Value!;
		}

		public WorkflowAlert ResolveAlert(long alertNum,string note) {
			ResolveWorkflowAlertRequest resolveWorkflowAlertRequest=new ResolveWorkflowAlertRequest { Note=string.IsNullOrWhiteSpace(note) ? null : note.Trim() };
			return Send<WorkflowAlert>(new ApiCall(ApiOperations.ResolveWorkflowAlert) { PathValues=Path("AlertNum",alertNum),
				Body=resolveWorkflowAlertRequest }).Value!;
		}
		#endregion Alerts

		///<summary>A generated object as a JsonObject (the job form's value: every member, the Settings as the API sent them).</summary>
		public static JsonObject ToJsonObject(object value) {
			return JsonSerializer.SerializeToNode(value,value.GetType(),ApiJson.Options) as JsonObject??new JsonObject();
		}
	}
}
