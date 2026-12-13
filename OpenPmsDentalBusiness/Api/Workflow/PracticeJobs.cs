// OS-DATA (docs/specs/od-service-jobs-api.md, section 4): the OpenPMS API's workflow jobs whose schedule is a setting of the program (TriggerFrom
// Practice): the insurance check and Recall Sync (Scheduled Processes, INSCHECK-TIME and SP-RECALL), claim snapshots (Preferences) and the HIE
// export (HIE Setup). What Workflow
// Setup shows for them: the schedule line of a job's form, the window its button opens, the Jobs tab's Next run when there is no schedule, and
// which kinds New does not offer (the API makes the HIE export's jobs). No window code.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>The program's window that holds a practice job's schedule.</summary>
	public enum PracticeSetupWindow {
		None,
		ScheduledProcesses,
		Preferences,
		HieSetup,
	}

	public static class PracticeJobs {
		///<summary>The window holding the job type's schedule (None for a job type this build does not know as the practice's).</summary>
		public static PracticeSetupWindow GetSetupWindow(string jobType) {
			switch(jobType) {
				case InsuranceCheckSchedule.JobType:
				case RecallSyncSchedule.JobType:
					return PracticeSetupWindow.ScheduledProcesses;
				case DataJobs.JobTypeClaimSnapshot:
					return PracticeSetupWindow.Preferences;
				case DataJobs.JobTypeHieExport:
					return PracticeSetupWindow.HieSetup;
			}
			return PracticeSetupWindow.None;
		}

		///<summary>The job form's button to that window, its access key after the underscore ("" for none).</summary>
		public static string GetSetupButtonText(string jobType) {
			switch(GetSetupWindow(jobType)) {
				case PracticeSetupWindow.ScheduledProcesses:
					return "_Scheduled Processes...";
				case PracticeSetupWindow.Preferences:
					return "Pre_ferences...";
				case PracticeSetupWindow.HieSetup:
					return "_HIE Setup...";
			}
			return "";
		}

		///<summary>A new job of the type takes its schedule from the practice: a job of the type already says Practice, or the API serves the practice's
		///schedule for it (the insurance check with PracticeSchedule, Recall Sync with RecallSync, claim snapshots with ClaimSnapshot). HIE export jobs
		///are never added (IsAddHidden).</summary>
		public static bool IsTypeFromPractice(string jobType,IEnumerable<WorkflowJob> enumerableJobs,bool isPracticeScheduleServed,bool isRecallSyncServed,
			bool isClaimSnapshotServed)
		{
			if(InsuranceCheckSchedule.IsTypeFromPractice(jobType,enumerableJobs,isPracticeScheduleServed,isRecallSyncServed)) {
				return true;
			}
			return isClaimSnapshotServed && jobType==DataJobs.JobTypeClaimSnapshot;
		}

		///<summary>New does not offer the kind: the API makes one HIE export job per HIE setting (409 job_made_by_implementation otherwise).</summary>
		public static bool IsAddHidden(string jobType) {
			return jobType==DataJobs.JobTypeHieExport;
		}

		///<summary>The read-only schedule line of a practice job's form, from the schedule the API derived.</summary>
		public static string GetJobScheduleText(WorkflowJob workflowJob) {
			switch(workflowJob.JobType) {
				case DataJobs.JobTypeClaimSnapshot:
					return DataJobs.GetClaimSnapshotScheduleText(workflowJob.Trigger);
				case DataJobs.JobTypeHieExport:
					return DataJobs.GetHieScheduleText(workflowJob.Trigger);
			}
			return InsuranceCheckSchedule.GetScheduleText(workflowJob.JobType,workflowJob.Trigger);
		}

		///<summary>The line of a new job's form, whose schedule is not known until the API has it.</summary>
		public static string GetNewJobScheduleText(string jobType) {
			if(jobType==DataJobs.JobTypeClaimSnapshot) {
				return "Schedule: the run time in "+DataJobs.PathPreferences+".";
			}
			return InsuranceCheckSchedule.GetTextScheduleFromPractice(jobType);
		}

		///<summary>The Jobs tab's Next run of a practice job with no schedule: why there is none.</summary>
		public static string GetNoScheduleText(string jobType) {
			switch(jobType) {
				case DataJobs.JobTypeClaimSnapshot:
					return "Not at a set time";
				case DataJobs.JobTypeHieExport:
					return "Setting off";
			}
			return "No time set";
		}
	}
}
