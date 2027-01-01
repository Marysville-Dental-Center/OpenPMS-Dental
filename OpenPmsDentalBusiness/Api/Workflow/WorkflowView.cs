// API-2: what the Workflow window and the toolbar count show, with no window (docs/specs/openpms-api-mode.md, section 3.7.1): which tabs and
// buttons a user gets for what the server serves, the rows of each grid, the messages of failures, and the alert monitor of the main window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>What a user may see and do in the Workflow window: a tab when the server serves its read operations and the user holds one of their
	///permissions (x-permission names, mapped to EnumPermType by exact name; a name this build does not have allows nothing), a button when its
	///operation is served and allowed too. The API enforces all of it again.</summary>
	public sealed class WorkflowAccess {
		private static readonly ApiOperation[] _arrayOperationsJobs={ ApiOperations.ListWorkflowJobTypes,ApiOperations.ListWorkflowJobs,ApiOperations.GetWorkflowJob };
		private static readonly ApiOperation[] _arrayOperationsTemplates={ ApiOperations.ListWorkflowTemplates,ApiOperations.GetWorkflowTemplate };
		private readonly HashSet<string> _hashSetServed;
		private readonly Func<EnumPermType,bool> _funcIsAuthorized;

		public WorkflowAccess(HashSet<string> hashSetServed,Func<EnumPermType,bool> funcIsAuthorized) {
			_hashSetServed=hashSetServed;
			_funcIsAuthorized=funcIsAuthorized;
		}

		public static WorkflowAccess FromCapabilities(SystemCapabilities systemCapabilities,Func<EnumPermType,bool> funcIsAuthorized) {
			return new WorkflowAccess(ApiRouting.GetOperationsListed(systemCapabilities),funcIsAuthorized);
		}

		public bool IsServed(params ApiOperation[] arrayOperations) {
			return arrayOperations.All(x => _hashSetServed.Contains(x.OperationId));
		}

		///<summary>The operation names no permission, or the user holds one of those it names.</summary>
		public bool IsAllowed(ApiOperation apiOperation) {
			if(apiOperation.Permission=="") {
				return true;
			}
			foreach(string name in apiOperation.Permission.Split(',')) {
				if(TryGetPermission(name.Trim(),out EnumPermType enumPermType) && _funcIsAuthorized(enumPermType)) {
					return true;
				}
			}
			return false;
		}

		///<summary>An x-permission name as an EnumPermType: the exact name of a defined value, nothing else.</summary>
		public static bool TryGetPermission(string name,out EnumPermType enumPermType) {
			enumPermType=default;
			if(name=="" || !Enum.GetNames(typeof(EnumPermType)).Contains(name,StringComparer.Ordinal)) {
				return false;
			}
			enumPermType=(EnumPermType)Enum.Parse(typeof(EnumPermType),name,ignoreCase:false);
			return true;
		}

		private bool Can(params ApiOperation[] arrayOperations) {
			return IsServed(arrayOperations) && arrayOperations.All(IsAllowed);
		}

		///<summary>The permission that Jobs or Templates needs and the user doesn't have, as staff know it; "" when the tab is shown, or the server doesn't serve it. Where one of several is enough, the first.
		///</summary>
		public string GetPermissionMissing(WorkflowTab workflowTab) {
			ApiOperation[] arrayOperations=workflowTab==WorkflowTab.Jobs ? _arrayOperationsJobs : workflowTab==WorkflowTab.Templates ? _arrayOperationsTemplates : Array.Empty<ApiOperation>();
			ApiOperation? apiOperation=IsServed(arrayOperations) ? arrayOperations.FirstOrDefault(x => !IsAllowed(x)) : null;
			return apiOperation==null ? "" : ApiTransport.GetPermissionNames(apiOperation.Permission.Split(',')[0]);
		}

		///<summary>Workflow is offered: the server serves the alerts (ALERTS-ONE: counted in Alerts (n) and listed in the Alerts window for every user).
		///</summary>
		public bool IsWorkflowShown { get { return IsServed(ApiOperations.ListWorkflowAlerts); } }
		public bool IsJobsShown { get { return Can(_arrayOperationsJobs); } }
		public bool CanEditJobs { get { return IsJobsShown && Can(ApiOperations.CreateWorkflowJob,ApiOperations.UpdateWorkflowJob,ApiOperations.DeleteWorkflowJob); } }
		public bool CanPreviewJobs { get { return IsJobsShown && Can(ApiOperations.PreviewWorkflowJob); } }
		public bool CanRunJobs { get { return IsJobsShown && Can(ApiOperations.RunWorkflowJob); } }
		public bool IsTemplatesShown { get { return Can(_arrayOperationsTemplates); } }
		public bool CanEditTemplates { get { return IsTemplatesShown
			&& Can(ApiOperations.CreateWorkflowTemplate,ApiOperations.UpdateWorkflowTemplate,ApiOperations.DeleteWorkflowTemplate); } }
		public bool CanPreviewTemplates { get { return IsTemplatesShown && Can(ApiOperations.PreviewWorkflowTemplate); } }
		///<summary>API-SET-1: the alert task's settings, from the settings catalog; each entry's permission decides whether it can be changed.</summary>
		public bool IsSettingsServed { get { return IsServed(ApiOperations.GetSettingsCatalog,ApiOperations.GetSettingValues,ApiOperations.UpdateSettingValues); } }
		public bool IsCalendarServed { get { return IsServed(ApiOperations.GetWorkflowCalendar); } }
		public bool IsSendingServed { get { return IsServed(ApiOperations.GetWorkflowSending); } }
		///<summary>The Settings tab: any of its three parts served (a part not served says so, 3.7.1).</summary>
		public bool IsSettingsShown { get { return IsSettingsServed || IsCalendarServed || IsSendingServed; } }
		public bool CanEditSettings { get { return IsSettingsServed && IsAllowedByName("WorkflowSetup"); } }

		///<summary>Whether the user holds the permission (an EnumPermType name; "" allows): a catalog entry's Permission.</summary>
		public bool IsAllowedByName(string name) {
			if(name=="") {
				return true;
			}
			return TryGetPermission(name,out EnumPermType enumPermType) && _funcIsAuthorized(enumPermType);
		}
		public bool CanEditCalendar { get { return IsCalendarServed && Can(ApiOperations.UpdateWorkflowCalendar); } }
		public bool CanEditSending { get { return IsSendingServed && Can(ApiOperations.UpdateWorkflowSending); } }
		public bool IsRunsShown { get { return Can(ApiOperations.ListWorkflowRuns,ApiOperations.GetWorkflowRun,ApiOperations.ListWorkflowRunItems); } }
		public bool CanCancelRuns { get { return IsRunsShown && Can(ApiOperations.CancelWorkflowRun); } }
		public bool IsHistoryShown { get { return Can(ApiOperations.ListWorkflowHistory); } }
		public bool IsAlertsShown { get { return IsServed(ApiOperations.ListWorkflowAlerts); } }
		public bool CanActOnAlerts { get { return IsAlertsShown && Can(ApiOperations.AcknowledgeWorkflowAlert,ApiOperations.ResolveWorkflowAlert); } }
		///<summary>Changes the acting user of a job and of the workflow settings (and the settings of a job that acts as a user).</summary>
		public bool IsSecurityAdmin { get { return _funcIsAuthorized(EnumPermType.SecurityAdmin); } }
	}

	///<summary>One row of a grid: its cells, the object behind it, and whether it is drawn in the danger colour.</summary>
	public sealed class WorkflowGridRow {
		public List<string> ListCells { get; }=new List<string>();
		public object? Tag { get; set; }
		public bool IsDanger { get; set; }
	}

	///<summary>A grid's columns (title and width at 100%) and rows.</summary>
	public sealed class WorkflowGrid {
		public List<Tuple<string,int>> ListColumns { get; }=new List<Tuple<string,int>>();
		public List<WorkflowGridRow> ListRows { get; }=new List<WorkflowGridRow>();

		public WorkflowGrid Column(string title,int width) {
			ListColumns.Add(Tuple.Create(title,width));
			return this;
		}

		public WorkflowGridRow Add(object? tag,params string[] arrayCells) {
			WorkflowGridRow workflowGridRow=new WorkflowGridRow { Tag=tag };
			workflowGridRow.ListCells.AddRange(arrayCells);
			ListRows.Add(workflowGridRow);
			return workflowGridRow;
		}
	}

	///<summary>The rows of the window's grids and the texts of the API's values. Every text from the server is cleaned (control characters removed)
	///and bounded.</summary>
	public static class WorkflowView {
		///<summary>A text from the server for the user: control characters removed, at most maxLength characters (ApiTransport.CleanText).</summary>
		public static string Clean(string? text,int maxLength) {
			return ApiTransport.CleanText(text,maxLength);
		}

		///<summary>ALERT-OPEN (docs/specs/alert-open-targets.md, "Line breaks in the details"; owner, 2026-12-19, "Keep line breaks"): a text from the
		///server that keeps its lines: each CR, LF or CRLF becomes Environment.NewLine, every other control character is removed and each line
		///trimmed, a run of empty lines is one, none first or last; at most maxLength characters, the line breaks counted.</summary>
		public static string CleanLines(string? text,int maxLength) {
			if(string.IsNullOrEmpty(text) || maxLength<=0) {
				return "";
			}
			string[] arrayLines=text!.Split(new[] { "\r\n","\r","\n" },StringSplitOptions.None);
			List<string> listLines=new List<string>();
			int length=0;
			foreach(string line in arrayLines) {
				string lineClean=ApiTransport.CleanText(line,maxLength);
				if(lineClean=="" && (listLines.Count==0 || listLines[listLines.Count-1]=="")) {
					continue;//no empty line first, and one for a run of them
				}
				listLines.Add(lineClean);
				length+=lineClean.Length+Environment.NewLine.Length;
				if(length>maxLength) {
					break;
				}
			}
			while(listLines.Count>0 && listLines[listLines.Count-1]=="") {
				listLines.RemoveAt(listLines.Count-1);
			}
			string textClean=string.Join(Environment.NewLine,listLines);
			if(textClean.Length>maxLength) {
				textClean=textClean.Substring(0,maxLength).TrimEnd('\r','\n',' ');
			}
			return textClean;
		}

		///<summary>ALERT-OPEN: a text from the server on one line (a grid's cell, a title): each line break a space, every other control character
		///removed, at most maxLength characters.</summary>
		public static string CleanOneLine(string? text,int maxLength) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			return ApiTransport.CleanText(string.Join(" ",text!.Split(new[] { "\r\n","\r","\n" },StringSplitOptions.None).Select(x => x.Trim())),maxLength);
		}

		///<summary>"PartlySucceeded" as "Partly succeeded"; "" for none. For the API's enum values, which this build shows even when it does not know
		///them.</summary>
		public static string Words(string? value) {
			string text=ApiTransport.CleanText(value,60);
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<text.Length;i++) {
				char c=text[i];
				if(i>0 && char.IsUpper(c) && !char.IsUpper(text[i-1])) {
					stringBuilder.Append(' ');
					stringBuilder.Append(char.ToLowerInvariant(c));
					continue;
				}
				stringBuilder.Append(c);
			}
			return stringBuilder.ToString();
		}

		public static string GetJobState(WorkflowJob workflowJob) {
			switch(workflowJob.State) {
				case "Idle":
					return "Waiting";
				case "Paused":
					return "Off";
			}
			return Words(workflowJob.State);
		}

		public static string GetCounts(WorkflowRunCounts? workflowRunCounts) {
			if(workflowRunCounts==null) {
				return "";
			}
			List<string> listParts=new List<string>();
			void Part(string name,int? count) {
				if(count!=null && count>0) {
					listParts.Add(count.Value.ToString(CultureInfo.CurrentCulture)+" "+name);
				}
			}
			Part("sent",workflowRunCounts.Sent);
			Part("done",workflowRunCounts.Done);
			Part("skipped",workflowRunCounts.Skipped);
			Part("deferred",workflowRunCounts.Deferred);
			Part("failed",workflowRunCounts.Failed);
			return listParts.Count==0 ? "nothing" : string.Join(", ",listParts);
		}

		public static WorkflowGrid GetJobs(IEnumerable<WorkflowJob> enumerableJobs,IReadOnlyDictionary<string,WorkflowJobType> dictJobTypes,WorkflowTime workflowTime,
			Func<long?,string> funcClinicName)
		{
			WorkflowGrid workflowGrid=new WorkflowGrid().Column("Name",200).Column("Type",160).Column("On",40).Column("State",80).Column("Last run",200)
				.Column("Next run",130).Column("Clinic",110);
			foreach(WorkflowJob workflowJob in enumerableJobs) {
				string type=dictJobTypes.TryGetValue(workflowJob.JobType,out WorkflowJobType? workflowJobType) ? ApiTransport.CleanText(workflowJobType.Title,100)
					: ApiTransport.CleanText(workflowJob.JobType,100);
				string lastRun=workflowJob.LastRunAt==null ? "" : workflowTime.Format(workflowJob.LastRunAt)+" ("+Words(workflowJob.LastRunState)+")";
				string nextRun=workflowTime.Format(workflowJob.NextRunAt);
				if(nextRun=="" && InsuranceCheckSchedule.IsTriggerFromPractice(workflowJob) && workflowJob.Trigger?.Schedule==null) {
					//INSCHECK-TIME: no Ins Verify Batch row in Scheduled Processes; OS-DATA: snapshots not at a set time, the HIE setting off.
					nextRun=PracticeJobs.GetNoScheduleText(workflowJob.JobType);
				}
				WorkflowGridRow workflowGridRow=workflowGrid.Add(workflowJob,ApiTransport.CleanText(workflowJob.Name,100),type,workflowJob.Enabled ? "On" : "Off",
					GetJobState(workflowJob),lastRun,nextRun,funcClinicName(workflowJob.ClinicNum));
				workflowGridRow.IsDanger=workflowJob.State=="Failing";
			}
			return workflowGrid;
		}

		public static WorkflowGrid GetJobTypes(IEnumerable<WorkflowJobType> enumerableJobTypes,IEnumerable<WorkflowJob> enumerableJobs) {
			WorkflowGrid workflowGrid=new WorkflowGrid().Column("Type",200).Column("Area",90).Column("Can run",190).Column("What it does",420);
			HashSet<string> hashSetHaveJob=new HashSet<string>(enumerableJobs.Select(x => x.JobType),StringComparer.Ordinal);
			foreach(WorkflowJobType workflowJobType in enumerableJobTypes) {
				string availability=GetAvailability(workflowJobType.Availability);
				bool isTaken=workflowJobType.AllowsMultiple==false && hashSetHaveJob.Contains(workflowJobType.JobType);
				if(isTaken) {
					availability="Has a job already (one allowed)";
				}
				WorkflowGridRow workflowGridRow=workflowGrid.Add(workflowJobType,ApiTransport.CleanText(workflowJobType.Title,100),Words(workflowJobType.Category),
					availability,ApiTransport.CleanText(workflowJobType.Description,400));
				workflowGridRow.IsDanger=isTaken;
			}
			return workflowGrid;
		}

		///<summary>Whether a job of the type may be added (not when the type allows one and has one).</summary>
		public static bool CanAdd(WorkflowJobType workflowJobType,IEnumerable<WorkflowJob> enumerableJobs) {
			return workflowJobType.AllowsMultiple!=false || !enumerableJobs.Any(x => x.JobType==workflowJobType.JobType);
		}

		///<summary>Why a job of the type cannot be turned on, or "" when it can.</summary>
		public static string GetWhyCannotTurnOn(string? availability) {
			switch(availability) {
				case "WaitingForBillingEngine":
					return "This kind of job waits for the API's billing engine; until then Open PMS does this work. It can be saved, but not turned on.";
				case "Unconfigured":
					return "This kind of job needs an outside connection the practice has not turned on yet (a messaging provider or a clearinghouse "
						+"channel). It can be saved, but not turned on.";
			}
			return "";
		}

		public static string GetAvailability(string? availability) {
			switch(availability) {
				case "Available":
					return "Yes";
				case "WaitingForBillingEngine":
					return "Waits for the billing engine";
				case "Unconfigured":
					return "Needs a connection set up";
			}
			return Words(availability);
		}

		public static WorkflowGrid GetTemplates(IEnumerable<WorkflowTemplate> enumerableTemplates,IReadOnlyDictionary<long,string> dictJobNames,WorkflowTime workflowTime) {
			WorkflowGrid workflowGrid=new WorkflowGrid().Column("Name",200).Column("Job",180).Column("Step",110).Column("Channel",70).Column("Language",70)
				.Column("Changed",130);
			foreach(WorkflowTemplate workflowTemplate in enumerableTemplates) {
				string job=workflowTemplate.JobNum==null ? "Shared" : (dictJobNames.TryGetValue(workflowTemplate.JobNum.Value,out string? name) ? name
					: "#"+workflowTemplate.JobNum.Value.ToString(CultureInfo.InvariantCulture));
				workflowGrid.Add(workflowTemplate,ApiTransport.CleanText(workflowTemplate.Name,100),job,ApiTransport.CleanText(workflowTemplate.Step,40),
					Words(workflowTemplate.Channel),ApiTransport.CleanText(workflowTemplate.Language,20),workflowTime.Format(workflowTemplate.DateTimeModified));
			}
			return workflowGrid;
		}

		public static WorkflowGrid GetRuns(IEnumerable<WorkflowRun> enumerableRuns,IReadOnlyDictionary<long,string> dictJobNames,WorkflowTime workflowTime) {
			WorkflowGrid workflowGrid=new WorkflowGrid().Column("Job",200).Column("Started by",80).Column("State",110).Column("Queued",130).Column("Started",130)
				.Column("Ended",130).Column("Items",250);
			foreach(WorkflowRun workflowRun in enumerableRuns) {
				string job=dictJobNames.TryGetValue(workflowRun.JobNum,out string? name) ? name : ApiTransport.CleanText(workflowRun.JobType,100);
				WorkflowGridRow workflowGridRow=workflowGrid.Add(workflowRun,job,Words(workflowRun.Trigger),Words(workflowRun.State),
					workflowTime.Format(workflowRun.DateTimeQueued),workflowTime.Format(workflowRun.DateTimeStart),workflowTime.Format(workflowRun.DateTimeEnd),
					GetCounts(workflowRun.Counts));
				workflowGridRow.IsDanger=workflowRun.State=="Failed";
			}
			return workflowGrid;
		}

		public static bool CanCancel(WorkflowRun workflowRun) {
			return !IsEnded(workflowRun);
		}

		public static bool IsEnded(WorkflowRun workflowRun) {
			return workflowRun.State!="Queued" && workflowRun.State!="Running";
		}

		///<summary>A run's items, or a patient's history (withJob: the job's name first).</summary>
		///<summary>NAMES (record-names.md, section 6): the records a run item is about, from its numbers (ClaimNum, AptNum, its Resource, PatNum), each
		///with the words that name it in its detail ("claim 1234", "delivery 12") or none.</summary>
		public static List<RecordReference> GetItemReferences(WorkflowRunItem workflowRunItem) {
			List<(RecordKind kind,long num)> listKeys=new List<(RecordKind,long)>();
			if((workflowRunItem.ClaimNum??0)>0) {
				listKeys.Add((RecordKind.Claim,workflowRunItem.ClaimNum!.Value));
			}
			if((workflowRunItem.AptNum??0)>0) {
				listKeys.Add((RecordKind.Appointment,workflowRunItem.AptNum!.Value));
			}
			(RecordKind kind,long num)? keyResource=AlertList.GetResourceKey(workflowRunItem.Resource);
			if(keyResource!=null) {
				listKeys.Add(keyResource.Value);
			}
			if((workflowRunItem.PatNum??0)>0) {
				listKeys.Add((RecordKind.Patient,workflowRunItem.PatNum!.Value));
			}
			List<RecordReference> listReferencesApi=RecordNameText.FromApi(workflowRunItem.References?.Select(x => ((string?)x.Kind,x.Num,(string?)x.Text,x.Name,x.Withheld)),
				workflowRunItem.ReasonDetail);
			return RecordNameText.Combine(listReferencesApi,workflowRunItem.ReasonDetail,listKeys);
		}

		///<summary>NAMES: the names of the records the run items are about: the OpenPMS API's names (References' Name) as they are, the rest read with
		///funcRead (RecordNameReader.ReadAsSeen, off the UI thread); a delivery or a mailing the API did not name named by its item's claim.</summary>
		public static RecordNameBook ReadItemNames(IEnumerable<WorkflowRunItem> enumerableItems,Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> funcRead) {
			List<WorkflowRunItem> listItems=enumerableItems.ToList();
			List<RecordReference> listReferences=listItems.SelectMany(x => GetItemReferences(x)).ToList();
			if(listReferences.Count==0) {
				return RecordNameBook.Empty;
			}
			RecordNameBook recordNameBook=RecordNameText.ReadNames(listReferences,funcRead);
			foreach(WorkflowRunItem workflowRunItem in listItems.Where(x => (x.ClaimNum??0)>0)) {
				(RecordKind kind,long num)? keyResource=AlertList.GetResourceKey(workflowRunItem.Resource);
				if(keyResource!=null && (keyResource.Value.kind==RecordKind.Delivery || keyResource.Value.kind==RecordKind.Mailing)) {
					RecordNameReader.NameSendingByClaim(recordNameBook,keyResource.Value.kind,keyResource.Value.num,workflowRunItem.ClaimNum!.Value);
				}
			}
			return recordNameBook;
		}

		///<summary>NAMES: the record a double-click on a run item opens: its claim, else its appointment, else the delivery or mailing, else its
		///patient; null when none of them opens (or their names were not read).</summary>
		public static RecordName? GetItemRecord(WorkflowRunItem workflowRunItem,RecordNameBook recordNameBook) {
			List<RecordReference> listReferences=GetItemReferences(workflowRunItem);
			foreach(RecordKind recordKind in new[] { RecordKind.Claim,RecordKind.Appointment,RecordKind.Procedure,RecordKind.Task,RecordKind.Payment,
				RecordKind.Delivery,RecordKind.Mailing,RecordKind.Patient })
			{
				foreach(RecordReference recordReference in listReferences.Where(x => x.Kind==recordKind)) {
					RecordName? recordName=recordNameBook.Get(recordReference.Kind,recordReference.Num);
					if(RecordNameOpen.CanOpen(recordName)) {
						return recordName;
					}
				}
			}
			return null;
		}

		///<summary>NAMES: the About cell: the record the item is about besides its patient (a claim, an appointment, a delivery), by its short name
		///without its leading words; "" when there is none or it was not read.</summary>
		public static string GetItemAbout(WorkflowRunItem workflowRunItem,RecordNameBook recordNameBook) {
			foreach(RecordReference recordReference in GetItemReferences(workflowRunItem).Where(x => x.Kind!=RecordKind.Patient)) {
				RecordName? recordName=recordNameBook.Get(recordReference.Kind,recordReference.Num);
				if(recordName!=null) {
					return recordName.Subject;
				}
			}
			return "";
		}

		public static WorkflowGrid GetItems(IEnumerable<WorkflowRunItem> enumerableItems,WorkflowTime workflowTime,Func<long?,string> funcPatientName,bool withJob,
			RecordNameBook? recordNameBook=null)
		{
			WorkflowGrid workflowGrid=new WorkflowGrid();
			//A patient's history (withJob) names the job instead of the patient, who is the window's.
			if(withJob) {
				workflowGrid.Column("Job",250);
			}
			workflowGrid.Column("When",130);
			if(!withJob) {
				workflowGrid.Column("Patient",150);
			}
			if(recordNameBook!=null) {
				workflowGrid.Column("About",220);//NAMES: the claim or the appointment the item is about
			}
			workflowGrid.Column("Step",90).Column("Channel",70).Column("Sent to",140).Column("Outcome",80)
				.Column("Reason",140).Column("Detail",200);
			foreach(WorkflowRunItem workflowRunItem in enumerableItems) {
				List<string> listCells=new List<string>();
				if(withJob) {
					listCells.Add(ApiTransport.CleanText(workflowRunItem.JobName??workflowRunItem.JobType,100));
				}
				DateTimeOffset dateTimeWhen=workflowRunItem.ScheduledFor!=null && (workflowRunItem.Outcome=="Pending" || workflowRunItem.Outcome=="Deferred")
					? workflowRunItem.ScheduledFor.Value : workflowRunItem.DateTimeOccurred;
				listCells.Add(workflowTime.Format(dateTimeWhen));
				if(!withJob) {
					listCells.Add(funcPatientName(workflowRunItem.PatNum));
				}
				if(recordNameBook!=null) {
					listCells.Add(GetItemAbout(workflowRunItem,recordNameBook));
				}
				listCells.Add(ApiTransport.CleanText(workflowRunItem.Step,40));
				listCells.Add(Words(workflowRunItem.Channel));
				listCells.Add(ApiTransport.CleanText(workflowRunItem.Recipient,100));
				listCells.Add(Words(workflowRunItem.Outcome));
				listCells.Add(workflowRunItem.Reason=="None" ? "" : Words(workflowRunItem.Reason));
				string detail=ApiTransport.CleanText(workflowRunItem.ReasonDetail,500);
				if(recordNameBook!=null) {
					detail=RecordNameText.Render(detail,GetItemReferences(workflowRunItem),recordNameBook,isShort:true).Text;
				}
				listCells.Add(detail);
				WorkflowGridRow workflowGridRow=workflowGrid.Add(workflowRunItem,listCells.ToArray());
				workflowGridRow.IsDanger=workflowRunItem.Outcome=="Failed";
			}
			return workflowGrid;
		}

		public static WorkflowGrid GetPreview(IEnumerable<WorkflowPreviewItem> enumerableItems,WorkflowTime workflowTime,IReadOnlyDictionary<long,string> dictTemplateNames) {
			WorkflowGrid workflowGrid=new WorkflowGrid().Column("Patient",160).Column("Step",90).Column("Channel",70).Column("Sent to",140).Column("Template",140)
				.Column("Would",70).Column("Reason",140).Column("When",130);
			foreach(WorkflowPreviewItem workflowPreviewItem in enumerableItems) {
				string template=workflowPreviewItem.TemplateNum==null ? ""
					: dictTemplateNames.TryGetValue(workflowPreviewItem.TemplateNum.Value,out string? name) ? name
					: "#"+workflowPreviewItem.TemplateNum.Value.ToString(CultureInfo.InvariantCulture);
				string would=workflowPreviewItem.Outcome.StartsWith("Would",StringComparison.Ordinal) ? Words(workflowPreviewItem.Outcome.Substring(5))
					: Words(workflowPreviewItem.Outcome);
				workflowGrid.Add(workflowPreviewItem,ApiTransport.CleanText(workflowPreviewItem.PatientName,100),ApiTransport.CleanText(workflowPreviewItem.Step,40),
					Words(workflowPreviewItem.Channel),ApiTransport.CleanText(workflowPreviewItem.Recipient,100),template,would,
					workflowPreviewItem.Reason==null || workflowPreviewItem.Reason=="None" ? "" : Words(workflowPreviewItem.Reason),
					workflowTime.Format(workflowPreviewItem.ScheduledFor));
			}
			return workflowGrid;
		}

		///<summary>The selected alert's text: its detail, code and when it was acknowledged, with the notes. ALERTS-ONE: shown under the Alerts window's
		///grid (AlertList.GetDetail), with what the Workflow window's Alerts tab showed in its columns (raised, last, times, from).</summary>
		public static string GetAlertDetail(WorkflowAlert workflowAlert,WorkflowTime workflowTime,Func<long?,string> funcUserName) {
			List<string> listLines=new List<string>();
			//ALERT-OPEN: the title and the detail keep their line breaks (CleanLines); the grid's Description is on one line (AlertList)
			listLines.Add(CleanLines(workflowAlert.Title,200));
			string detail=CleanLines(workflowAlert.Detail,2000);
			if(detail!="") {
				listLines.Add(detail);
			}
			if(!string.IsNullOrEmpty(workflowAlert.Code)) {
				listLines.Add("Code: "+ApiTransport.CleanText(workflowAlert.Code,80));
			}
			if(workflowAlert.DateTimeAcknowledged!=null) {
				listLines.Add("Acknowledged "+workflowTime.Format(workflowAlert.DateTimeAcknowledged)+" by "+funcUserName(workflowAlert.AcknowledgedByUserNum)
					+(string.IsNullOrEmpty(workflowAlert.AcknowledgeNote) ? "" : ": "+ApiTransport.CleanText(workflowAlert.AcknowledgeNote,1000)));
			}
			if(workflowAlert.DateTimeResolved!=null) {
				listLines.Add("Resolved "+workflowTime.Format(workflowAlert.DateTimeResolved)
					+(workflowAlert.ResolvedBy=="Automatic" ? " on its own" : " by "+funcUserName(workflowAlert.ResolvedByUserNum))
					+(string.IsNullOrEmpty(workflowAlert.ResolveNote) ? "" : ": "+ApiTransport.CleanText(workflowAlert.ResolveNote,1000)));
			}
			return string.Join(Environment.NewLine,listLines);
		}

		///<summary>The message for a failed call: a 412 as "This <what> was changed on another computer...", a 400 with its field errors named by the
		///form's titles where the form has the field, and otherwise the exception's own message (3.3).</summary>
		public static string GetMessage(ApiException apiException,string what,WorkflowForm? workflowForm=null) {
			if(apiException is ApiPreconditionFailedException) {
				return ApiPreconditionFailedException.GetUserMessage(what);
			}
			string message=apiException.Message;
			if(apiException.Code=="job_type_unavailable") {
				message+=" This kind of job cannot run yet on this API server.";
			}
			if(apiException.Code=="run_in_progress") {
				message+=" A run of this job is in progress: turn the job off or wait for the run to end.";
			}
			if(apiException.Code==JobPreviews.CodeUnavailable && apiException.UserDetail!="") {
				message=message.TrimEnd('.')+". "+apiException.UserDetail;
			}
			if(apiException.Code=="job_disabled") {
				message+=" The job is off: turn it on first.";
			}
			if(apiException.Code=="job_required") {
				message+=" The OpenPMS API needs this job: turn it off instead.";//OS-DATA: the claim snapshot job, an HIE export job
			}
			if(apiException.Code=="job_made_by_implementation") {
				message+=" The OpenPMS API makes these jobs itself, one for each HIE setting in "+DataJobs.PathHieSetup+".";//OS-DATA
			}
			if(apiException.Code==InsuranceCheckSchedule.CodeTriggerFromPractice) {
				return InsuranceCheckSchedule.TextTriggerFromPractice;//INSCHECK-TIME: plain words, never the schedule's fields
			}
			if(apiException.FieldErrors.Count==0) {
				return message;
			}
			List<string> listLines=new List<string> { message };
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				listLines.Add(GetFieldTitle(apiFieldError.Field,workflowForm)+": "+(apiFieldError.Message=="" ? "not accepted." : apiFieldError.Message));
			}
			return string.Join(Environment.NewLine,listLines);
		}

		///<summary>"Settings.Steps[1].TemplateNum" as the title of the form's field there (the rows field for an index), or the API's name.</summary>
		public static string GetFieldTitle(string field,WorkflowForm? workflowForm) {
			if(workflowForm==null) {
				return field;
			}
			string path=field;
			while(path!="") {
				string pathNoIndex=System.Text.RegularExpressions.Regex.Replace(path,@"\[\d+\]","");
				WorkflowField? workflowField=workflowForm.GetField(pathNoIndex);
				if(workflowField!=null) {
					return workflowField.Title+(pathNoIndex==field ? "" : " ("+field+")");
				}
				int indexDot=path.LastIndexOf('.');
				path=indexDot<0 ? "" : path.Substring(0,indexDot);
			}
			return field;
		}

		///<summary>Whether a job's StartAt moved earlier (the user is asked first: the job then acts on what is dated since).</summary>
		public static bool IsStartMovedEarlier(DateTimeOffset dateTimeBefore,string? textNewUtc) {
			if(textNewUtc==null || !DateTimeOffset.TryParse(textNewUtc,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out DateTimeOffset dateTimeNew)) {
				return false;
			}
			return dateTimeNew<dateTimeBefore;
		}
	}

	public enum WorkflowAlertMonitorState {
		///<summary>No poll yet: nothing is shown.</summary>
		Off,
		///<summary>The server does not serve the workflow alerts: nothing is shown.</summary>
		NotServed,
		///<summary>The count of open alerts.</summary>
		Counted,
		///<summary>The last poll failed: "(?)", the message as the tooltip.</summary>
		Failed,
		///<summary>The session has ended: "sign in again"; no more polls this sign-in.</summary>
		Ended,
	}

	///<summary>What the poll found. ALERTS-ONE: counted in the Alerts menu (AlertList.GetMenuText); the toolbar's Workflow alerts (n) is gone.</summary>
	public sealed class WorkflowAlertStatus {
		public WorkflowAlertMonitorState State { get; }
		public int Count { get; }
		public bool IsMore { get; }
		public string Message { get; }

		public WorkflowAlertStatus(WorkflowAlertMonitorState workflowAlertMonitorState,int count,bool isMore,string message) {
			State=workflowAlertMonitorState;
			Count=count;
			IsMore=isMore;
			Message=message;
		}

		///<summary>Whether the API's alerts count in the Alerts menu: counted, or not known (the menu then shows "?", AlertList.GetMenuText).</summary>
		public bool IsShown { get { return State==WorkflowAlertMonitorState.Counted || State==WorkflowAlertMonitorState.Failed || State==WorkflowAlertMonitorState.Ended; } }
	}

	///<summary>The main window's poll of the open workflow alerts (3.7.1), on its own thread: the session opened on the first poll, the capabilities read
	///once per session, then one listWorkflowAlerts. Skipped while the user is inactive (a poll is activity on the API session); stops for the
	///sign-in once the session has ended. One per sign-in, a field of the main window; Poll is called from one thread at a time.</summary>
	public sealed class WorkflowAlertMonitor {
		///<summary>The inactivity after which polls stop when neither the alert nor the log-off setting is set.</summary>
		public static readonly TimeSpan InactiveLimitDefault=TimeSpan.FromMinutes(30);
		private readonly object _lock=new object();
		private readonly Func<ApiSession> _funcGetSession;
		private readonly ApiETags _apiETags;
		private readonly Action<string> _actionLog;
		private readonly Func<DateTime> _funcLastActivity;
		private readonly Func<DateTime> _funcNow;
		private readonly TimeSpan _timeSpanInactiveLimit;
		private SystemCapabilities? _systemCapabilities;
		private WorkflowAlertStatus _workflowAlertStatus=new WorkflowAlertStatus(WorkflowAlertMonitorState.Off,0,false,"");
		private string _logLast="";

		public WorkflowAlertMonitor(Func<ApiSession> funcGetSession,ApiETags apiETags,Action<string> actionLog,
			Func<DateTime> funcLastActivity,Func<DateTime> funcNow,TimeSpan timeSpanInactiveLimit)
		{
			_funcGetSession=funcGetSession;
			_apiETags=apiETags;
			_actionLog=actionLog;
			_funcLastActivity=funcLastActivity;
			_funcNow=funcNow;
			_timeSpanInactiveLimit=timeSpanInactiveLimit;
		}

		///<summary>The shortest of the alert inactivity and the log-off after inactivity that are set (minutes over 0), or InactiveLimitDefault.</summary>
		public static TimeSpan GetInactiveLimit(int alertInactiveMinutes,int logOffAfterMinutes) {
			List<int> listMinutes=new[] { alertInactiveMinutes,logOffAfterMinutes }.Where(x => x>0).ToList();
			return listMinutes.Count==0 ? InactiveLimitDefault : TimeSpan.FromMinutes(listMinutes.Min());
		}

		public WorkflowAlertStatus Status {
			get {
				lock(_lock) {
					return _workflowAlertStatus;
				}
			}
		}

		///<summary>The capabilities read in this session, or null before the first poll that reached the API.</summary>
		public SystemCapabilities? Capabilities {
			get {
				lock(_lock) {
					return _systemCapabilities;
				}
			}
		}

		///<summary>API-2b: the Workflow window's Refresh on its empty state looks again: the next poll reads the capabilities anew (a server whose workflow
		///part was turned on since).</summary>
		public void ForgetCapabilities() {
			lock(_lock) {
				_systemCapabilities=null;
			}
		}

		///<summary>Whether the user has been inactive longer than the limit: no poll then.</summary>
		public bool IsInactive() {
			return _funcNow()-_funcLastActivity()>_timeSpanInactiveLimit;
		}

		///<summary>Polls once (on the monitor's thread, never the UI thread) and returns the status. Never throws an ApiException.</summary>
		public WorkflowAlertStatus Poll() {
			WorkflowAlertStatus workflowAlertStatus=Status;
			if(workflowAlertStatus.State==WorkflowAlertMonitorState.Ended || IsInactive()) {
				return workflowAlertStatus;
			}
			try {
				ApiSession apiSession=_funcGetSession();
				SystemCapabilities? systemCapabilities=Capabilities;
				if(systemCapabilities==null) {
					systemCapabilities=apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
					lock(_lock) {
						_systemCapabilities=systemCapabilities;
					}
				}
				if(!ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.ListWorkflowAlerts.OperationId })) {
					return SetStatus(new WorkflowAlertStatus(WorkflowAlertMonitorState.NotServed,0,false,""));
				}
				ApiWorkflow apiWorkflow=new ApiWorkflow(apiSession,_apiETags,systemCapabilities);
				int count=apiWorkflow.CountOpenAlerts(out bool isMore);
				return SetStatus(new WorkflowAlertStatus(WorkflowAlertMonitorState.Counted,count,isMore,""));
			}
			catch(ApiException ex) {
				if(ex.Message==ApiSession.MessageEnded) {
					return SetStatus(new WorkflowAlertStatus(WorkflowAlertMonitorState.Ended,0,false,ex.Message));
				}
				return SetStatus(new WorkflowAlertStatus(WorkflowAlertMonitorState.Failed,0,false,ex.Message),ex.ToLogLine());
			}
			catch(JsonException ex) {
				return SetStatus(new WorkflowAlertStatus(WorkflowAlertMonitorState.Failed,0,false,"The OpenPMS API's answer could not be read."),
					"Workflow alerts: an answer could not be read ("+ex.GetType().Name+").");
			}
		}

		///<summary>Keeps the status, and logs when the state (or the failure) changes, not on every poll.</summary>
		private WorkflowAlertStatus SetStatus(WorkflowAlertStatus workflowAlertStatus,string logDetail="") {
			string log=workflowAlertStatus.State+(workflowAlertStatus.State==WorkflowAlertMonitorState.Failed ? " "+logDetail : "");
			bool isLog;
			lock(_lock) {
				_workflowAlertStatus=workflowAlertStatus;
				isLog=log!=_logLast;
				_logLast=log;
			}
			if(isLog && workflowAlertStatus.State!=WorkflowAlertMonitorState.Counted) {
				_actionLog("Workflow alerts: "+log);
			}
			return workflowAlertStatus;
		}
	}
}
