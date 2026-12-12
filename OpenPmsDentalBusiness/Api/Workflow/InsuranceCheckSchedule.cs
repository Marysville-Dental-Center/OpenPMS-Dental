// INSCHECK-TIME (docs/specs/consistency-fixes.md, section 3, F6; owner, 2026-12-11: "the API runs its daily insurance check at the time set in
// Scheduled Processes"): the OpenPMS API's InsuranceCheck workflow job runs daily at the times of the Ins Verify Batch rows of Scheduled Processes
// (TriggerFrom Practice, feature PracticeSchedule on /workflow/jobs). What Scheduled Processes says about it (GetView: its line, the Ins Verify
// Batch rows' last run, which batch verification boxes the job does), what Workflow Setup shows for such a job (its schedule read only, never
// sent), and the read of the job off the UI thread (Read). No window code: the windows only draw this.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>What Scheduled Processes shows about the insurance check: the line over the grid, the Time of Last Run of the Ins Verify Batch rows
	///(the API job's last run when IsLastRunFromApi; "" when it is not known), and which of the batch verification boxes can be changed, with the
	///note under them when one cannot.</summary>
	public sealed class InsuranceCheckScheduleView {
		public string Text { get; set; }="";
		public bool IsLastRunFromApi { get; set; }
		public string LastRunText { get; set; }="";
		public bool IsCreateAdjustmentsEnabled { get; set; }=true;
		public bool IsChangeInsHistEnabled { get; set; }=true;
		public string BoxesNote { get; set; }="";
	}

	///<summary>What Read found: the capabilities (null when the API could not be reached), and the insurance check job when the user may list the jobs
	///and they were read (IsJobRead; Job null then means there is none).</summary>
	public sealed class InsuranceCheckRead {
		public SystemCapabilities? Capabilities { get; set; }
		public WorkflowJob? Job { get; set; }
		public bool IsJobRead { get; set; }
	}

	public static class InsuranceCheckSchedule {
		public const string JobType="InsuranceCheck";
		public const string ResourcePath="/workflow/jobs";
		public const string FeaturePracticeSchedule="PracticeSchedule";
		public const string FeatureCreateAdjustments="InsBatchVerifyCreateAdjustments";
		public const string FeatureChangeInsHist="InsBatchVerifyChangeInsHist";
		public const string TriggerFromPractice="Practice";
		public const string CodeTriggerFromPractice="trigger_from_practice";
		public const string PathScheduledProcesses="Setup > Advanced Setup > Scheduled Processes";
		///<summary>At most this many times of a day are shown (the API's schedule is untrusted input).</summary>
		public const int MaxTimesShown=24;

		public const string TextServed="The OpenPMS API runs Ins Verify Batch at the times set here (Workflow Setup turns it on or off).";
		public const string TextNoTime="No time is set: the OpenPMS API runs no insurance check until one is added.";
		public const string TextOwnSchedule="The OpenPMS API runs Ins Verify Batch on its own schedule (Setup > Manage > Workflow).";
		public const string TextNotApi="Open PMS does not run Ins Verify Batch itself. With the OpenPMS API as the eligibility clearinghouse, the API "
			+"runs it.";
		public const string TextNoAddress="The OpenPMS API runs Ins Verify Batch. This computer has no OpenPMS API address, so its schedule and last run "
			+"are not shown here.";
		public const string TextNotReached="The OpenPMS API runs Ins Verify Batch. It could not be reached, so its schedule and last run are not shown here.";
		public const string TextReading="Reading the OpenPMS API's insurance check...";
		public const string TextLastRunInSetup="Workflow Setup shows its last run.";
		public const string TextNoJob="Workflow Setup has no insurance check yet: add one there.";
		public const string TextJobOff="The insurance check is off in Workflow Setup.";
		///<summary>The job form's line when the times are not known (a new job, or a schedule this build does not read).</summary>
		public const string TextScheduleFromPractice="Schedule: the Ins Verify Batch times in "+PathScheduledProcesses+".";
		///<summary>SP-RECALL: any job whose schedule is the practice's (the insurance check, Recall Sync).</summary>
		public const string TextTriggerFromPractice="This job runs at the times of its action in "+PathScheduledProcesses+": change them there.";

		#region Scheduled Processes
		///<summary>Whether the API takes the insurance check's times from Scheduled Processes (feature PracticeSchedule on /workflow/jobs).</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeaturePracticeSchedule);
		}

		///<summary>What Scheduled Processes shows about Ins Verify Batch (SP-RECALL: RecallSyncSchedule says the rest). isApiEligibility: the OpenPMS
		///API is the default eligibility clearinghouse; hasAddress: this computer has an API address; systemCapabilities: as read (null: not reached);
		///job: the InsuranceCheck job (null: none, or not read); listRows: the window's rows; isJobRead: the user may list the jobs and they were read.
		///Local facts only when the API is not the eligibility clearinghouse.</summary>
		public static InsuranceCheckScheduleView GetView(bool isApiEligibility,bool hasAddress,SystemCapabilities? systemCapabilities,WorkflowJob? job,
			IEnumerable<ScheduledProcess> listRows,bool isJobRead)
		{
			InsuranceCheckScheduleView insuranceCheckScheduleView=new InsuranceCheckScheduleView();
			if(!isApiEligibility) {
				insuranceCheckScheduleView.Text=TextNotApi;
				return insuranceCheckScheduleView;
			}
			List<string> listLines=new List<string>();
			if(!hasAddress) {
				listLines.Add(TextNoAddress);
			}
			else if(systemCapabilities==null) {
				listLines.Add(TextNotReached);
			}
			else if(!IsServed(systemCapabilities)) {
				//An older service: the line only, nothing else changes (the design: "and nothing else changes").
				listLines.Add(TextOwnSchedule);
			}
			else {
				bool hasTime=listRows.Any(x => x.ScheduledAction==ScheduledActionEnum.InsVerifyBatch && x.FrequencyToRun==FrequencyToRunEnum.Daily);
				List<string> listParts=new List<string> { hasTime ? TextServed : TextNoTime };
				if(!isJobRead) {
					listParts.Add(TextLastRunInSetup);
				}
				else if(job==null) {
					listParts.Add(TextNoJob);
				}
				else if(!job.Enabled) {
					listParts.Add(TextJobOff);
				}
				listLines.Add(string.Join(" ",listParts));
				insuranceCheckScheduleView.IsLastRunFromApi=true;
				if(isJobRead && job!=null && job.LastRunAt!=null) {
					insuranceCheckScheduleView.LastRunText=WorkflowTime.FromZoneName(systemCapabilities.TimeZone).Format(job.LastRunAt);
				}
				//A3 (the API session, 2026-12-11): the job does Check annual max, Check deductible and Change effective dates; the other two only
				//once the API lists them as features.
				insuranceCheckScheduleView.IsCreateAdjustmentsEnabled=ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureCreateAdjustments);
				insuranceCheckScheduleView.IsChangeInsHistEnabled=ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureChangeInsHist);
				insuranceCheckScheduleView.BoxesNote=GetBoxesNote(insuranceCheckScheduleView.IsCreateAdjustmentsEnabled,
					insuranceCheckScheduleView.IsChangeInsHistEnabled);
			}
			insuranceCheckScheduleView.Text=string.Join(Environment.NewLine,listLines);
			return insuranceCheckScheduleView;
		}

		///<summary>The note under the batch verification boxes for those the API's job does not do yet; "" when it does both.</summary>
		public static string GetBoxesNote(bool isCreateAdjustmentsEnabled,bool isChangeInsHistEnabled) {
			if(isCreateAdjustmentsEnabled && isChangeInsHistEnabled) {
				return "";
			}
			if(!isCreateAdjustmentsEnabled && !isChangeInsHistEnabled) {
				return "The OpenPMS API does not create adjustments or change insurance history yet.";
			}
			return !isCreateAdjustmentsEnabled ? "The OpenPMS API does not create adjustments yet." : "The OpenPMS API does not change insurance history yet.";
		}

		///<summary>Off the UI thread: opens this sign-in's session (funcSession) and reads the insurance check job when the API serves the practice's
		///schedule and the user may list the jobs (funcIsAuthorized: the program's permissions). Never throws for the API: what could not be read is
		///left out (logged with the status only).</summary>
		public static InsuranceCheckRead Read(Func<ApiSession> funcSession,Func<SystemCapabilities?> funcCapabilities,Func<EnumPermType,bool> funcIsAuthorized) {
			InsuranceCheckRead insuranceCheckRead=new InsuranceCheckRead();
			ApiSession apiSession;
			try {
				apiSession=funcSession();
				insuranceCheckRead.Capabilities=funcCapabilities();
			}
			catch(ApiException ex) {
				ApiLog.Write("INSCHECK-TIME: the OpenPMS API could not be reached: "+ex.ToLogLine());
				return insuranceCheckRead;
			}
			SystemCapabilities? systemCapabilities=insuranceCheckRead.Capabilities;
			if(systemCapabilities==null || !IsServed(systemCapabilities)) {
				return insuranceCheckRead;
			}
			if(!WorkflowAccess.FromCapabilities(systemCapabilities,funcIsAuthorized).IsJobsShown) {
				return insuranceCheckRead;
			}
			try {
				ApiWorkflow apiWorkflow=new ApiWorkflow(apiSession,new ApiETags(),systemCapabilities);
				insuranceCheckRead.Job=apiWorkflow.ListJobs(JobType).Items.FirstOrDefault(x => x.JobType==JobType);
				insuranceCheckRead.IsJobRead=true;
			}
			catch(ApiException ex) {
				ApiLog.Write("INSCHECK-TIME: the insurance check job could not be read: "+ex.ToLogLine());
			}
			return insuranceCheckRead;
		}
		#endregion Scheduled Processes

		#region Workflow Setup
		///<summary>The job takes its schedule from the practice's setup (TriggerFrom Practice): its Trigger is never edited or sent. An older service
		///sends no TriggerFrom (Job): its own schedule, edited as before.</summary>
		public static bool IsTriggerFromPractice(WorkflowJob workflowJob) {
			return string.Equals(workflowJob.TriggerFrom,TriggerFromPractice,StringComparison.Ordinal);
		}

		///<summary>For a new job of a type: a job of the type already says Practice, or the API serves the practice's schedule and the type is the
		///insurance check, or (SP-RECALL) the API runs Recall Sync (feature RecallSync) and the type is RecallSync: the specification names these the
		///jobs whose schedule is the practice's.</summary>
		public static bool IsTypeFromPractice(string jobType,IEnumerable<WorkflowJob> enumerableJobs,bool isPracticeScheduleServed,bool isRecallSyncServed=false) {
			if(enumerableJobs.Any(x => x.JobType==jobType && IsTriggerFromPractice(x))) {
				return true;
			}
			return (isPracticeScheduleServed && jobType==JobType) || (isRecallSyncServed && jobType==RecallSyncSchedule.JobType);
		}

		///<summary>The Scheduled Processes action whose times a practice job runs at, as the window names it: Recall Sync for RecallSync, else Ins
		///Verify Batch.</summary>
		public static string GetActionName(string? jobType) {
			return jobType==RecallSyncSchedule.JobType ? RecallSyncSchedule.ActionName : "Ins Verify Batch";
		}

		///<summary>The job form's line for a new job whose schedule is the practice's.</summary>
		public static string GetTextScheduleFromPractice(string? jobType) {
			return "Schedule: the "+GetActionName(jobType)+" times in "+PathScheduledProcesses+".";
		}

		///<summary>The only Trigger the API takes for such a job: {"Kind":"Schedule"} (anything else is 422 trigger_from_practice).</summary>
		public static JsonObject GetTriggerForPractice() {
			return new JsonObject { ["Kind"]="Schedule" };
		}

		///<summary>The job form of such a job: Trigger out of the schema (and of what is required) and out of the value, so the form neither draws nor
		///sends it.</summary>
		public static void RemoveTrigger(JsonObject jsonObjectSchema,JsonObject jsonObjectValue) {
			if(jsonObjectSchema["properties"] is JsonObject jsonObjectProperties) {
				jsonObjectProperties.Remove("Trigger");
			}
			if(jsonObjectSchema["required"] is JsonArray jsonArrayRequired) {
				JsonArray jsonArrayKept=new JsonArray();
				foreach(JsonNode? jsonNode in jsonArrayRequired) {
					string name=WorkflowForm.GetString(jsonNode);
					if(name!="Trigger") {
						jsonArrayKept.Add(name);
					}
				}
				jsonObjectSchema["required"]=jsonArrayKept;
			}
			jsonObjectValue.Remove("Trigger");
		}

		///<summary>The read-only schedule line of the insurance check's job form: the derived times (practice time, the user's short time), or that none
		///is set.</summary>
		public static string GetJobScheduleText(WorkflowTrigger? workflowTrigger) {
			return GetScheduleText(JobType,workflowTrigger);
		}

		///<summary>SP-RECALL: the read-only schedule line of the job form of any job whose schedule is the practice's, naming its action.</summary>
		public static string GetScheduleText(string? jobType,WorkflowTrigger? workflowTrigger) {
			string actionName=GetActionName(jobType);
			WorkflowSchedule? workflowSchedule=workflowTrigger?.Schedule;
			if(workflowSchedule==null) {
				return "Schedule: no time is set in "+PathScheduledProcesses+" ("+actionName+"), so the job runs only with Run now.";
			}
			List<string> listTimes=new List<string>();
			foreach(string time in (workflowSchedule.Times??new List<string>()).Take(MaxTimesShown)) {
				string? timeNormal=WorkflowForm.NormalizeTimeOfDay(ApiTransport.CleanText(time,10));
				if(timeNormal==null) {
					continue;
				}
				DateTime dateTime=new DateTime(2000,1,1,int.Parse(timeNormal.Substring(0,2),CultureInfo.InvariantCulture),
					int.Parse(timeNormal.Substring(3,2),CultureInfo.InvariantCulture),0);
				listTimes.Add(dateTime.ToString("t",CultureInfo.CurrentCulture));
			}
			if(workflowSchedule.Kind!="Daily" || listTimes.Count==0) {
				return GetTextScheduleFromPractice(jobType);
			}
			return "Schedule: daily at "+JoinWords(listTimes)+" (practice time), the "+actionName+" times in "+PathScheduledProcesses+".";
		}

		///<summary>"a", "a and b", "a, b and c".</summary>
		private static string JoinWords(List<string> listWords) {
			if(listWords.Count<2) {
				return string.Join("",listWords);
			}
			return string.Join(", ",listWords.Take(listWords.Count-1))+" and "+listWords[listWords.Count-1];
		}
		#endregion Workflow Setup
	}
}
