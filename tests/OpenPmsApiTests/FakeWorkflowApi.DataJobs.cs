// OS-DATA (docs/specs/od-service-jobs-api.md, section 4; docs/port-notes/OS-DATA.md): the fake OpenPMS API's claim snapshot and HIE export jobs as
// the service of specification 437b82d serves them (OpenPMS-Dental-API-Service docs/service-data-jobs.md): ClaimSnapshot, one per practice, its
// schedule the program's claim snapshot run time (TriggerFrom Practice, 422 trigger_from_practice for any other Trigger), not deletable
// (409 job_required); HieExport, one per HIE setting, made only by the API (409 job_made_by_implementation), every 5 minutes for an hour from the
// setting's export time, not deletable while its setting exists; and checkHieExportFolder, whose answer a test sets. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeWorkflowApi {
		public const string JobTypeClaimSnapshot="ClaimSnapshot";
		public const string JobTypeHieExport="HieExport";
		///<summary>What checkHieExportFolder answers next (usable by default).</summary>
		public WorkflowHieExportFolder HieFolderAnswer { get; set; }=new WorkflowHieExportFolder { Usable=true,Reason="None" };
		///<summary>Every folder checkHieExportFolder was asked about, in order.</summary>
		public List<string> ListHieFoldersChecked { get; }=new List<string>();

		///<summary>The newest run of a job, and the job's last run with it, are now in this state.</summary>
		public void SetRunState(long jobNum,string state) {
			lock(_lock) {
				WorkflowRun workflowRun=ListRuns.First(x => x.JobNum==jobNum);
				workflowRun.State=state;
				_dictJobs[jobNum]["LastRunNum"]=workflowRun.RunNum;
				_dictJobs[jobNum]["LastRunAt"]="2026-11-29T18:00:00Z";
				_dictJobs[jobNum]["LastRunState"]=state;
			}
		}

		///<summary>OS-DATA: the ClaimSnapshot job (daily at 23:30, the run time of the program's Preferences; none: Schedule null) and the HieExport job of
		///HIE setting 1 (every 5 minutes from 21:00 to 22:00; off: Schedule null), with their job types, as the service makes them. Once: a second call
		///returns the same jobs. Returns their JobNums.</summary>
		public (long jobNumClaimSnapshot,long jobNumHieExport) AddDataJobsForTest(bool hasClaimSnapshotTime=true,bool isHieSettingOn=true) {
			lock(_lock) {
				if(!ListJobTypes.Any(x => x.JobType==JobTypeClaimSnapshot)) {
					ListJobTypes.Add(new WorkflowJobType { JobType=JobTypeClaimSnapshot,Title="Claim snapshots",Description="Claim snapshots at a set time.",
						Category="Claims",Availability="Available",AllowsMultiple=false,Triggers=new List<string> { "Schedule","Manual" },
						SettingsSchema=JsonDocument.Parse(@"{""type"":""object""}").RootElement.Clone() });
					ListJobTypes.Add(new WorkflowJobType { JobType=JobTypeHieExport,Title="HIE export",Description="Summaries of care into the HIE export folder.",
						Category="Patients",Availability="Available",AllowsMultiple=true,Triggers=new List<string> { "Schedule","Manual" },
						SettingsSchema=JsonDocument.Parse(@"{""type"":""object"",""properties"":{""HieClinicNum"":{""type"":""integer"",""title"":""HIE setting"",""readOnly"":true}}}")
							.RootElement.Clone() });
				}
				long jobNumClaimSnapshot=FindJob(JobTypeClaimSnapshot);
				if(jobNumClaimSnapshot==0) {
					AddJob(JobTypeClaimSnapshot,"Claim Snapshots",true,"Idle",@"{}");
					jobNumClaimSnapshot=_jobNumLast;
					JsonObject jsonObjectJob=_dictJobs[jobNumClaimSnapshot];
					jsonObjectJob["TriggerFrom"]="Practice";
					jsonObjectJob["Trigger"]=new JsonObject { ["Kind"]="Schedule",
						["Schedule"]=hasClaimSnapshotTime ? new JsonObject { ["Kind"]="Daily",["Times"]=new JsonArray("23:30") } : null };
					jsonObjectJob["LastRunAt"]="2026-12-12T07:30:00Z";
					jsonObjectJob["NextRunAt"]=hasClaimSnapshotTime ? "2026-12-13T07:30:00Z" : null;
				}
				long jobNumHieExport=FindJob(JobTypeHieExport);
				if(jobNumHieExport==0) {
					AddJob(JobTypeHieExport,"HIE Export",true,"Idle",@"{""HieClinicNum"":1}");
					jobNumHieExport=_jobNumLast;
					JsonObject jsonObjectJob=_dictJobs[jobNumHieExport];
					jsonObjectJob["TriggerFrom"]="Practice";
					jsonObjectJob["Trigger"]=new JsonObject { ["Kind"]="Schedule",
						["Schedule"]=isHieSettingOn ? new JsonObject { ["Kind"]="Interval",["Every"]="00:05:00",["WindowStart"]="21:00",["WindowEnd"]="22:00",
							["DaysOfWeek"]=new JsonArray("Sunday","Monday","Tuesday","Wednesday","Thursday","Friday","Saturday") } : null };
					jsonObjectJob["LastRunAt"]="2026-12-12T06:00:00Z";
					jsonObjectJob["NextRunAt"]=isHieSettingOn ? "2026-12-13T05:00:00Z" : null;
				}
				return (jobNumClaimSnapshot,jobNumHieExport);
			}
		}

		private long FindJob(string jobType) {
			return _dictJobs.Values.Where(x => x["JobType"]?.GetValue<string>()==jobType).Select(x => x["JobNum"]!.GetValue<long>()).FirstOrDefault();
		}

		///<summary>createWorkflowJob for the data jobs: an HieExport job is made only by the API; a ClaimSnapshot job takes only {"Kind":"Schedule"}.
		///Null: not refused.</summary>
		private FakeAnswer? RefuseDataJobCreate(string jobType,JsonObject jsonObjectBody) {
			if(jobType==JobTypeHieExport) {
				return Problem(409,"job_made_by_implementation","HIE Export jobs are made for each HIE setting in the program's HIE Setup.");
			}
			if(jobType==JobTypeClaimSnapshot && IsTriggerRefusedForPractice(jsonObjectBody)) {
				return Problem(422,"trigger_from_practice",GetTriggerFromPracticeTitle(jobType));
			}
			return null;
		}

		///<summary>deleteWorkflowJob: the ClaimSnapshot job, and an HieExport job (its setting exists in the fake), are required.</summary>
		private static bool IsDataJobRequired(JsonObject jsonObjectJob) {
			string jobType=jsonObjectJob["JobType"]?.GetValue<string>()??"";
			return jobType==JobTypeClaimSnapshot || jobType==JobTypeHieExport;
		}

		private static string GetTriggerFromPracticeTitle(string jobType) {
			if(jobType==JobTypeClaimSnapshot) {
				return "This job runs at the time set in the program's Preferences.";
			}
			if(jobType==JobTypeHieExport) {
				return "This job runs at the time set in the program's HIE Setup.";
			}
			return "This job runs at the times set in the program's Scheduled Processes.";
		}

		///<summary>POST /workflow/hieexport/CheckFolder: the folder asked about is kept; the answer is HieFolderAnswer.</summary>
		private FakeAnswer AnswerHieExport(string method,string body) {
			if(method!="POST") {
				return Problem(405,"method_not_allowed","No.");
			}
			JsonObject? jsonObjectBody=JsonNode.Parse(body==""? "{}" : body) as JsonObject;
			string path=jsonObjectBody?["PathExportCCD"]?.GetValue<string>()??"";
			if(path=="") {
				return Problem(400,"validation_failed","PathExportCCD is required.",new List<FieldError> { new FieldError { Field="PathExportCCD",Code="required",
					Message="Required." } });
			}
			ListHieFoldersChecked.Add(path);
			return Json(200,HieFolderAnswer,"");
		}
	}
}
