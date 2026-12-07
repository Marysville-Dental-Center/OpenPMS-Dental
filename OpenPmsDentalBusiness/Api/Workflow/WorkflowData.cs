// API-2: what each tab of the Workflow window loads, read in one call on a background thread and shown by the window on its own (3.7.1). The
// tests and the gallery load the same way, synchronously, and hand the result to the window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Workflow {
	public sealed class WorkflowJobsData {
		public List<WorkflowJob> ListJobs { get; } =new List<WorkflowJob>();
		public List<WorkflowJobType> ListJobTypes { get; }=new List<WorkflowJobType>();
		public bool IsMore { get; set; }

		public Dictionary<string,WorkflowJobType> GetJobTypes() {
			Dictionary<string,WorkflowJobType> dictJobTypes=new Dictionary<string,WorkflowJobType>(StringComparer.Ordinal);
			foreach(WorkflowJobType workflowJobType in ListJobTypes) {
				dictJobTypes[workflowJobType.JobType]=workflowJobType;
			}
			return dictJobTypes;
		}

		public Dictionary<long,string> GetJobNames() {
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			foreach(WorkflowJob workflowJob in ListJobs) {
				dictNames[workflowJob.JobNum]=ApiTransport.CleanText(workflowJob.Name,100);
			}
			return dictNames;
		}
	}

	///<summary>The three parts of the Settings tab: each its object (every field the API sent) or, when the server does not serve it, null with a line
	///that says so; or the failure of reading it. API-SET-1: the alert task's settings come from the settings catalog (part Workflow).</summary>
	public sealed class WorkflowSettingsData {
		public const string LineNotOffered="Not offered by this OpenPMS API server yet.";
		public ApiSettingsSection? Settings { get; set; }
		public JsonObject? Calendar { get; set; }
		public JsonObject? Sending { get; set; }
		public string ProblemSettings { get; set; }="";
		public string ProblemCalendar { get; set; }="";
		public string ProblemSending { get; set; }="";
		///<summary>The clinic whose quiet hours are shown; null for the practice's.</summary>
		public long? ClinicNum { get; set; }
	}

	public sealed class WorkflowListData<T> {
		public List<T> ListItems { get; }=new List<T>();
		///<summary>The keys of the rows shown so far (a list read a page at a time drops a row it already shows).</summary>
		public HashSet<string> HashSetKeys { get; set; }=new HashSet<string>(StringComparer.Ordinal);
		public bool IsMore { get; set; }
		public int OffsetNext { get; set; }
	}

	///<summary>Loads each tab through an ApiWorkflow. Throws ApiException, except where a part of the Settings tab fails alone (its problem line).</summary>
	public sealed class WorkflowLoader {
		private readonly ApiWorkflow _apiWorkflow;
		private readonly WorkflowAccess _workflowAccess;

		public WorkflowLoader(ApiWorkflow apiWorkflow,WorkflowAccess workflowAccess) {
			_apiWorkflow=apiWorkflow;
			_workflowAccess=workflowAccess;
		}

		public ApiWorkflow Api {
			get {
				return _apiWorkflow;
			}
		}

		public WorkflowJobsData LoadJobs() {
			WorkflowJobsData workflowJobsData=new WorkflowJobsData();
			WorkflowPage<WorkflowJobType> workflowPageTypes=_apiWorkflow.ListJobTypes();
			workflowJobsData.ListJobTypes.AddRange(workflowPageTypes.Items);
			WorkflowPage<WorkflowJob> workflowPageJobs=_apiWorkflow.ListJobs();
			workflowJobsData.ListJobs.AddRange(workflowPageJobs.Items);
			workflowJobsData.IsMore=workflowPageJobs.IsMore || workflowPageTypes.IsMore;
			return workflowJobsData;
		}

		///<summary>The jobs only when the user may see them (the Templates and Runs tabs name their jobs); empty otherwise.</summary>
		public WorkflowJobsData LoadJobsIfAllowed() {
			if(!_workflowAccess.IsJobsShown) {
				return new WorkflowJobsData();
			}
			return LoadJobs();
		}

		public WorkflowListData<WorkflowTemplate> LoadTemplates() {
			return ToList(_apiWorkflow.ListTemplates());
		}

		public WorkflowSettingsData LoadSettings(long? clinicNum) {
			WorkflowSettingsData workflowSettingsData=new WorkflowSettingsData { ClinicNum=clinicNum };
			workflowSettingsData.ProblemSettings=Read(_workflowAccess.IsSettingsServed,() => workflowSettingsData.Settings=_apiWorkflow.GetSettings());
			if(workflowSettingsData.Settings!=null && !workflowSettingsData.Settings.Entries.Any(x => x.Kind!="Constant")) {
				workflowSettingsData.Settings=null;//the catalog has nothing of the part to change
				workflowSettingsData.ProblemSettings=WorkflowSettingsData.LineNotOffered;
			}
			workflowSettingsData.ProblemCalendar=Read(_workflowAccess.IsCalendarServed,() => workflowSettingsData.Calendar=_apiWorkflow.GetCalendar(clinicNum));
			workflowSettingsData.ProblemSending=Read(_workflowAccess.IsSendingServed,() => workflowSettingsData.Sending=_apiWorkflow.GetSending());
			return workflowSettingsData;
		}

		private static string Read(bool isServed,Action actionRead) {
			if(!isServed) {
				return WorkflowSettingsData.LineNotOffered;
			}
			try {
				actionRead();
				return "";
			}
			catch(ApiException ex) {
				return ex.Message;
			}
		}

		public WorkflowListData<WorkflowRun> LoadRuns() {
			return ToList(_apiWorkflow.ListRuns(null));
		}

		///<summary>One page of a run's items; hashSetKeys: the keys of the rows shown already (kept in the answer for the next page).</summary>
		public WorkflowListData<WorkflowRunItem> LoadRunItems(long runNum,int offset,HashSet<string>? hashSetKeys=null) {
			HashSet<string> hashSetKeysUsed=hashSetKeys??new HashSet<string>(StringComparer.Ordinal);
			WorkflowListData<WorkflowRunItem> workflowListData=ToList(_apiWorkflow.ListRunItems(runNum,offset,hashSetKeysUsed));
			workflowListData.HashSetKeys=hashSetKeysUsed;
			return workflowListData;
		}

		public WorkflowListData<WorkflowRunItem> LoadHistory(long patNum,int offset,HashSet<string>? hashSetKeys=null) {
			HashSet<string> hashSetKeysUsed=hashSetKeys??new HashSet<string>(StringComparer.Ordinal);
			WorkflowListData<WorkflowRunItem> workflowListData=ToList(_apiWorkflow.ListHistory(patNum,offset,hashSetKeysUsed));
			workflowListData.HashSetKeys=hashSetKeysUsed;
			return workflowListData;
		}

		public WorkflowListData<WorkflowAlert> LoadAlerts() {
			return ToList(_apiWorkflow.ListAlerts());
		}

		private static WorkflowListData<T> ToList<T>(WorkflowPage<T> workflowPage) {
			WorkflowListData<T> workflowListData=new WorkflowListData<T> { IsMore=workflowPage.IsMore,OffsetNext=workflowPage.OffsetNext };
			workflowListData.ListItems.AddRange(workflowPage.Items);
			return workflowListData;
		}
	}
}
