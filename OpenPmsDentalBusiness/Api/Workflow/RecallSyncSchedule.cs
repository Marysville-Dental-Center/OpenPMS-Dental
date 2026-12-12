// SP-RECALL (docs/specs/scheduled-processes-api.md, sections 2, 3 and 6): the OpenPMS API's RecallSync workflow job runs Recall Sync daily at the
// times of the Recall Sync rows of Scheduled Processes (TriggerFrom Practice), once it lists the feature RecallSync on /workflow/jobs. What
// Scheduled Processes says about it (GetView: its line, the Recall Sync rows' last run) and the read of the job off the UI thread (Read). No window
// code: the window only draws this.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>What Scheduled Processes shows about Recall Sync (and Statements, which nothing runs yet): the line, and the Time of Last Run of the
	///Recall Sync rows (the API job's last run when IsLastRunFromApi; "" when it is not known).</summary>
	public sealed class RecallSyncScheduleView {
		public string Text { get; set; }="";
		public bool IsLastRunFromApi { get; set; }
		public string LastRunText { get; set; }="";
	}

	///<summary>What Read found: the capabilities (null when the API could not be reached), and the RecallSync job when the user may list the jobs and
	///they were read (IsJobRead; Job null then means there is none).</summary>
	public sealed class RecallSyncRead {
		public SystemCapabilities? Capabilities { get; set; }
		public WorkflowJob? Job { get; set; }
		public bool IsJobRead { get; set; }
	}

	public static class RecallSyncSchedule {
		public const string JobType="RecallSync";
		///<summary>The feature on /workflow/jobs: the API runs the job at the practice's Recall Sync times.</summary>
		public const string FeatureRecallSync="RecallSync";
		public const string ActionName="Recall Sync";

		///<summary>The line when the API does not run Recall Sync (Open PMS's words before SP-RECALL).</summary>
		public const string TextNotServed="Open PMS does not run Recall Sync or Statements.";
		public const string TextServed="The OpenPMS API runs Recall Sync at the times set here.";
		public const string TextNoTime="No Recall Sync time is set: the OpenPMS API runs it only from Recall Types.";
		public const string TextJobOff="It is off in Workflow Setup.";
		public const string TextNoJob="Workflow Setup has no Recall Sync job yet.";
		public const string TextStatements="Open PMS does not run Statements.";

		///<summary>Whether the API runs Recall Sync at the practice's times (feature RecallSync on /workflow/jobs).</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,InsuranceCheckSchedule.ResourcePath,FeatureRecallSync);
		}

		///<summary>What Scheduled Processes shows. systemCapabilities: as read (null: no address, or not reached); job: the RecallSync job (null: none,
		///or not read); listRows: the window's rows; isJobRead: the user may list the jobs and they were read.</summary>
		public static RecallSyncScheduleView GetView(SystemCapabilities? systemCapabilities,WorkflowJob? job,IEnumerable<ScheduledProcess> listRows,
			bool isJobRead)
		{
			RecallSyncScheduleView recallSyncScheduleView=new RecallSyncScheduleView();
			if(!IsServed(systemCapabilities)) {
				recallSyncScheduleView.Text=TextNotServed;
				return recallSyncScheduleView;
			}
			bool hasTime=listRows.Any(x => x.ScheduledAction==ScheduledActionEnum.RecallSync && x.FrequencyToRun==FrequencyToRunEnum.Daily);
			List<string> listParts=new List<string> { hasTime ? TextServed : TextNoTime };
			if(isJobRead && job==null) {
				listParts.Add(TextNoJob);
			}
			else if(isJobRead && job!=null && !job.Enabled) {
				listParts.Add(TextJobOff);
			}
			listParts.Add(TextStatements);
			recallSyncScheduleView.Text=string.Join(" ",listParts);
			recallSyncScheduleView.IsLastRunFromApi=true;
			if(isJobRead && job!=null && job.LastRunAt!=null) {
				recallSyncScheduleView.LastRunText=WorkflowTime.FromZoneName(systemCapabilities!.TimeZone).Format(job.LastRunAt);
			}
			return recallSyncScheduleView;
		}

		///<summary>Off the UI thread: opens this sign-in's session (funcSession) and reads the RecallSync job when the API runs it and the user may list
		///the jobs (funcIsAuthorized: the program's permissions). Never throws for the API: what could not be read is left out (logged with the status
		///only).</summary>
		public static RecallSyncRead Read(Func<ApiSession> funcSession,Func<SystemCapabilities?> funcCapabilities,Func<EnumPermType,bool> funcIsAuthorized) {
			RecallSyncRead recallSyncRead=new RecallSyncRead();
			ApiSession apiSession;
			try {
				apiSession=funcSession();
				recallSyncRead.Capabilities=funcCapabilities();
			}
			catch(ApiException ex) {
				ApiLog.Write("SP-RECALL: the OpenPMS API could not be reached: "+ex.ToLogLine());
				return recallSyncRead;
			}
			SystemCapabilities? systemCapabilities=recallSyncRead.Capabilities;
			if(systemCapabilities==null || !IsServed(systemCapabilities)) {
				return recallSyncRead;
			}
			if(!WorkflowAccess.FromCapabilities(systemCapabilities,funcIsAuthorized).IsJobsShown) {
				return recallSyncRead;
			}
			try {
				ApiWorkflow apiWorkflow=new ApiWorkflow(apiSession,new ApiETags(),systemCapabilities);
				recallSyncRead.Job=apiWorkflow.ListJobs(JobType).Items.FirstOrDefault(x => x.JobType==JobType);
				recallSyncRead.IsJobRead=true;
			}
			catch(ApiException ex) {
				ApiLog.Write("SP-RECALL: the Recall Sync job could not be read: "+ex.ToLogLine());
			}
			return recallSyncRead;
		}
	}
}
