// OS-DATA (docs/specs/od-service-jobs-api.md, section 4; docs/port-notes/OS-DATA.md): claim snapshots and the HIE export as the OpenPMS API's
// practice jobs. What the Preferences groups, HIE Setup and Workflow Setup say in each case (DataJobs, PracticeJobs), and the routing against the
// stand-in API (FakeWorkflowApi, as the service of OpenPMS-Dental-API-Service docs/service-data-jobs.md answers): listWorkflowJobs?JobType=,
// checkHieExportFolder and its reasons, the 409s and the 422 of the two job types. No database, no window; fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DataJobsTests {
		private static readonly DateTimeOffset _dateTimeLastRun=new DateTimeOffset(2026,12,12,7,30,0,TimeSpan.Zero);

		///<summary>Capabilities with the workflow jobs resource and these features on it (none: an older service).</summary>
		private static SystemCapabilities Capabilities(params string[] arrayFeatures) {
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0",TimeZone="Etc/UTC" };
			SystemPart systemPart=new SystemPart { Name="workflow",Enabled=true };
			systemPart.Resources.Add(DataJobsResource(arrayFeatures));
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		private static SystemPartResourcesItem DataJobsResource(params string[] arrayFeatures) {
			return new SystemPartResourcesItem { Path=DataJobs.ResourcePath,Since="1.0",Operations=new List<string> { "listWorkflowJobs" },
				Features=arrayFeatures.Length==0 ? null : new List<string>(arrayFeatures) };
		}

		private static WorkflowJob Job(string jobType,long hieClinicNum=0,bool isEnabled=true,DateTimeOffset? dateTimeLastRun=null) {
			WorkflowJob workflowJob=new WorkflowJob { JobNum=5,JobType=jobType,Name=jobType,Enabled=isEnabled,State="Idle",TriggerFrom="Practice",
				LastRunAt=dateTimeLastRun,LastRunState=dateTimeLastRun==null ? null : "Succeeded" };
			if(hieClinicNum>0) {
				workflowJob.Settings=JsonDocument.Parse("{\"HieClinicNum\":"+hieClinicNum.ToString(CultureInfo.InvariantCulture)+"}").RootElement.Clone();
			}
			return workflowJob;
		}

		private static DataJobsRead Read(SystemCapabilities? systemCapabilities,bool isJobRead,params WorkflowJob[] arrayJobs) {
			DataJobsRead dataJobsRead=new DataJobsRead { Capabilities=systemCapabilities,IsJobRead=isJobRead };
			dataJobsRead.ListJobs.AddRange(arrayJobs);
			return dataJobsRead;
		}

		private static string LastRun() {
			return "Last run: "+WorkflowTime.FromZoneName("Etc/UTC").Format(_dateTimeLastRun)+" (succeeded).";
		}

		#region Preferences
		[TestMethod]
		public void ClaimSnapshotText_OffAndTheTriggersTheProgramTakes() {
			Assert.AreEqual(DataJobs.TextSnapshotsOff,DataJobs.GetClaimSnapshotText(false,ClaimSnapshotTrigger.Service,true,null));
			Assert.AreEqual(DataJobs.TextSnapshotsClaimCreate,DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.ClaimCreate,true,null),
				"the program takes it; the API is not asked");
			Assert.AreEqual(DataJobs.TextSnapshotsInsPayment,DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.InsPayment,false,null));
		}

		[TestMethod]
		public void ClaimSnapshotText_ServiceInEachCase() {
			Assert.AreEqual(DataJobs.TextSnapshotsServed+" "+DataJobs.TextNoAddress,DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,false,null));
			Assert.AreEqual(DataJobs.TextSnapshotsReading,DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,null));
			Assert.AreEqual(DataJobs.TextSnapshotsServed+" "+DataJobs.TextNotReached,
				DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,Read(null,false)));
			Assert.AreEqual(DataJobs.TextSnapshotsNotServed,
				DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,Read(Capabilities(DataJobs.FeatureHieExport),false)),"an older API");
			SystemCapabilities systemCapabilities=Capabilities(DataJobs.FeatureClaimSnapshot);
			Assert.AreEqual(DataJobs.TextSnapshotsServed+" "+DataJobs.TextLastRunInSetup,
				DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,Read(systemCapabilities,false)),"no Workflow Setup");
			Assert.AreEqual(DataJobs.TextSnapshotsServed+" "+DataJobs.TextSnapshotNoJob,
				DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,Read(systemCapabilities,true)));
			Assert.AreEqual(DataJobs.TextSnapshotsServed+" "+DataJobs.TextJobPaused,DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,
				Read(systemCapabilities,true,Job(DataJobs.JobTypeClaimSnapshot,isEnabled:false))));
			Assert.AreEqual(DataJobs.TextSnapshotsServed+" "+DataJobs.TextNotRunYet,DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,
				Read(systemCapabilities,true,Job(DataJobs.JobTypeClaimSnapshot))));
			Assert.AreEqual(DataJobs.TextSnapshotsServed+" "+LastRun(),DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,
				Read(systemCapabilities,true,Job(DataJobs.JobTypeClaimSnapshot,dateTimeLastRun:_dateTimeLastRun))));
		}
		#endregion Preferences

		#region HIE Setup
		[TestMethod]
		public void HieText_TheSettingShownAndItsJob() {
			Assert.AreEqual(DataJobs.TextHieOff,DataJobs.GetHieText(false,1,true,null));
			Assert.AreEqual(DataJobs.TextHieServed+" "+DataJobs.TextNoAddress,DataJobs.GetHieText(true,1,false,null));
			Assert.AreEqual(DataJobs.TextHieReading,DataJobs.GetHieText(true,1,true,null));
			Assert.AreEqual(DataJobs.TextHieServed+" "+DataJobs.TextNotReached,DataJobs.GetHieText(true,1,true,Read(null,false)));
			Assert.AreEqual(DataJobs.TextHieNotServed,DataJobs.GetHieText(true,1,true,Read(Capabilities(),false)));
			SystemCapabilities systemCapabilities=Capabilities(DataJobs.FeatureHieExport);
			Assert.AreEqual(DataJobs.TextHieServed+" "+DataJobs.TextHieNewSetting,DataJobs.GetHieText(true,0,true,Read(systemCapabilities,true)),"not saved yet");
			DataJobsRead dataJobsRead=Read(systemCapabilities,true,Job(DataJobs.JobTypeHieExport,hieClinicNum:2,dateTimeLastRun:_dateTimeLastRun));
			Assert.AreEqual(DataJobs.TextHieServed+" "+LastRun(),DataJobs.GetHieText(true,2,true,dataJobsRead));
			Assert.AreEqual(DataJobs.TextHieServed+" "+DataJobs.TextHieNoJob,DataJobs.GetHieText(true,3,true,dataJobsRead),"another setting's job is not this one");
			Assert.IsTrue(DataJobs.TextHieServed.Contains("every 5 minutes for an hour"));
		}

		[TestMethod]
		public void HieClinicNum_OnlyAWholeNumberInSettings() {
			Assert.AreEqual(4,DataJobs.GetHieClinicNum(Job(DataJobs.JobTypeHieExport,hieClinicNum:4)));
			Assert.AreEqual(0,DataJobs.GetHieClinicNum(Job(DataJobs.JobTypeHieExport)));
			WorkflowJob workflowJob=Job(DataJobs.JobTypeHieExport);
			workflowJob.Settings=JsonDocument.Parse("{\"HieClinicNum\":\"4\"}").RootElement.Clone();
			Assert.AreEqual(0,DataJobs.GetHieClinicNum(workflowJob));
			workflowJob.Settings=JsonDocument.Parse("{\"HieClinicNum\":-4}").RootElement.Clone();
			Assert.AreEqual(0,DataJobs.GetHieClinicNum(workflowJob));
		}

		[TestMethod]
		public void FolderMessage_TheApisWordsOrTheReason() {
			Assert.AreEqual("Use a shared folder.",DataJobs.GetFolderMessage(new WorkflowHieExportFolder { Usable=false,Reason="NotShared",
				Message="Use a shared folder.\u0007" }),"cleaned of control characters");
			Assert.AreEqual("The folder is not on a share the OpenPMS API reaches. Use a shared folder on its server.",
				DataJobs.GetFolderMessage(new WorkflowHieExportFolder { Usable=false,Reason="NotShared" }));
			Assert.AreEqual("The OpenPMS API cannot make a file in the folder.",
				DataJobs.GetFolderMessage(new WorkflowHieExportFolder { Usable=false,Reason="NotWritable" }));
			Assert.AreEqual("The OpenPMS API cannot use the folder.",DataJobs.GetFolderMessage(new WorkflowHieExportFolder { Usable=false,Reason="Later" }));
		}

		[TestMethod]
		public void SaveQuestion_OnlyWhenThereIsSomethingToSay() {
			Assert.AreEqual("",DataJobs.GetSaveQuestion(new HieFolderCheckResult()));
			HieFolderCheckResult hieFolderCheckResult=new HieFolderCheckResult();
			hieFolderCheckResult.ListProblems.Add("Main: The folder does not exist on the share.");
			string question=DataJobs.GetSaveQuestion(hieFolderCheckResult);
			StringAssert.StartsWith(question,"The OpenPMS API cannot write the CCDs into the export folder:");
			StringAssert.EndsWith(question,"Save anyway?");
			hieFolderCheckResult=new HieFolderCheckResult { TextNotChecked="Not checked.",IsAskBeforeSave=true };
			Assert.AreEqual("Not checked.\r\n\r\nSave anyway?",DataJobs.GetSaveQuestion(hieFolderCheckResult));
		}
		#endregion HIE Setup

		#region Workflow Setup
		[TestMethod]
		public void PracticeJobs_EachJobTypesWindowButtonAndNextRun() {
			Assert.AreEqual(PracticeSetupWindow.ScheduledProcesses,PracticeJobs.GetSetupWindow(InsuranceCheckSchedule.JobType));
			Assert.AreEqual(PracticeSetupWindow.Preferences,PracticeJobs.GetSetupWindow(DataJobs.JobTypeClaimSnapshot));
			Assert.AreEqual(PracticeSetupWindow.HieSetup,PracticeJobs.GetSetupWindow(DataJobs.JobTypeHieExport));
			Assert.AreEqual(PracticeSetupWindow.None,PracticeJobs.GetSetupWindow("AppointmentReminder"));
			Assert.AreEqual("_Scheduled Processes...",PracticeJobs.GetSetupButtonText(InsuranceCheckSchedule.JobType));
			Assert.AreEqual("Pre_ferences...",PracticeJobs.GetSetupButtonText(DataJobs.JobTypeClaimSnapshot));
			Assert.AreEqual("_HIE Setup...",PracticeJobs.GetSetupButtonText(DataJobs.JobTypeHieExport));
			Assert.IsTrue(PracticeJobs.IsAddHidden(DataJobs.JobTypeHieExport),"the API makes them");
			Assert.IsFalse(PracticeJobs.IsAddHidden(DataJobs.JobTypeClaimSnapshot));
			Assert.AreEqual("No time set",PracticeJobs.GetNoScheduleText(InsuranceCheckSchedule.JobType));
			Assert.AreEqual("Not at a set time",PracticeJobs.GetNoScheduleText(DataJobs.JobTypeClaimSnapshot));
			Assert.AreEqual("Setting off",PracticeJobs.GetNoScheduleText(DataJobs.JobTypeHieExport));
			Assert.IsTrue(PracticeJobs.IsTypeFromPractice(DataJobs.JobTypeClaimSnapshot,new List<WorkflowJob>(),false,false,true));
			Assert.IsFalse(PracticeJobs.IsTypeFromPractice(DataJobs.JobTypeClaimSnapshot,new List<WorkflowJob>(),true,true,false),"an older service");
			Assert.IsTrue(PracticeJobs.IsTypeFromPractice(InsuranceCheckSchedule.JobType,new List<WorkflowJob>(),true,false,false));
			//SP-RECALL's Recall Sync: Scheduled Processes, as the insurance check.
			Assert.IsTrue(PracticeJobs.IsTypeFromPractice(RecallSyncSchedule.JobType,new List<WorkflowJob>(),false,true,false));
			Assert.AreEqual(PracticeSetupWindow.ScheduledProcesses,PracticeJobs.GetSetupWindow(RecallSyncSchedule.JobType));
			Assert.AreEqual("_Scheduled Processes...",PracticeJobs.GetSetupButtonText(RecallSyncSchedule.JobType));
			Assert.AreEqual(InsuranceCheckSchedule.GetTextScheduleFromPractice(RecallSyncSchedule.JobType),
				PracticeJobs.GetNewJobScheduleText(RecallSyncSchedule.JobType));
		}

		[TestMethod]
		public void ScheduleText_TheTimesTheApiDerived() {
			string time2330=new DateTime(2000,1,1,23,30,0).ToString("t",CultureInfo.CurrentCulture);
			string time2100=new DateTime(2000,1,1,21,0,0).ToString("t",CultureInfo.CurrentCulture);
			string time2200=new DateTime(2000,1,1,22,0,0).ToString("t",CultureInfo.CurrentCulture);
			WorkflowJob workflowJob=Job(DataJobs.JobTypeClaimSnapshot);
			workflowJob.Trigger=new WorkflowTrigger { Kind="Schedule",Schedule=new WorkflowSchedule { Kind="Daily",Times=new List<string> { "23:30" } } };
			Assert.AreEqual("Schedule: daily at "+time2330+" (practice time), the run time in "+DataJobs.PathPreferences+".",PracticeJobs.GetJobScheduleText(workflowJob));
			workflowJob.Trigger=new WorkflowTrigger { Kind="Schedule" };
			StringAssert.StartsWith(PracticeJobs.GetJobScheduleText(workflowJob),"Schedule: none.");
			workflowJob=Job(DataJobs.JobTypeHieExport,hieClinicNum:1);
			workflowJob.Trigger=new WorkflowTrigger { Kind="Schedule",Schedule=new WorkflowSchedule { Kind="Interval",Every="00:05:00",WindowStart="21:00",
				WindowEnd="22:00" } };
			Assert.AreEqual("Schedule: every 5 minutes from "+time2100+" to "+time2200+" (practice time), from the export time in "+DataJobs.PathHieSetup+".",
				PracticeJobs.GetJobScheduleText(workflowJob));
			workflowJob.Trigger=new WorkflowTrigger { Kind="Schedule" };
			StringAssert.Contains(PracticeJobs.GetJobScheduleText(workflowJob),"Its HIE setting is off");
			workflowJob.Trigger=new WorkflowTrigger { Kind="Schedule",Schedule=new WorkflowSchedule { Kind="Interval",WindowStart="25:00",WindowEnd="x" } };
			StringAssert.StartsWith(PracticeJobs.GetJobScheduleText(workflowJob),"Schedule: none.","a time that is not one is not shown");
		}
		#endregion Workflow Setup

		#region Routing with the stand-in API
		private static SystemPart WorkflowPart(WorkflowHarness workflowHarness) {
			return workflowHarness.Capabilities.Parts.First(x => x.Name=="workflow");
		}

		private static int CountJobListings(WorkflowHarness workflowHarness) {
			return workflowHarness.Server.GetRequests().Count(x => x.Method=="GET" && x.PathAndQuery.Contains("JobType="));
		}

		[TestMethod]
		public void Read_ListsTheJobTypeOnly_WhenTheFeatureIsServed() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Server.Workflow.AddDataJobsForTest();
			workflowHarness.Server.Workflow.AddInsuranceCheckForTest(true,"05:00");
			WorkflowPart(workflowHarness).Resources.Add(DataJobsResource(DataJobs.FeatureClaimSnapshot,DataJobs.FeatureHieExport));
			Func<EnumPermType,bool> funcWorkflowSetup=x => x==EnumPermType.WorkflowSetup;
			DataJobsRead dataJobsRead=DataJobs.Read(DataJobs.JobTypeClaimSnapshot,DataJobs.FeatureClaimSnapshot,() => workflowHarness.Session,
				() => workflowHarness.Capabilities,funcWorkflowSetup);
			Assert.IsTrue(dataJobsRead.IsJobRead);
			Assert.AreEqual(DataJobs.JobTypeClaimSnapshot,dataJobsRead.ListJobs.Single().JobType,"listWorkflowJobs?JobType=ClaimSnapshot");
			Assert.IsTrue(workflowHarness.Server.GetRequests().Any(x => x.Method=="GET" && x.PathAndQuery.Contains("/workflow/jobs?")
				&& x.PathAndQuery.Contains("JobType=ClaimSnapshot")),string.Join(" | ",workflowHarness.Server.GetRequests().Select(x => x.PathAndQuery)));
			dataJobsRead=DataJobs.Read(DataJobs.JobTypeHieExport,DataJobs.FeatureHieExport,() => workflowHarness.Session,() => workflowHarness.Capabilities,
				funcWorkflowSetup);
			Assert.AreEqual(1,DataJobs.GetHieClinicNum(dataJobsRead.ListJobs.Single()));
			Assert.AreEqual("Interval",dataJobsRead.ListJobs.Single().Trigger.Schedule!.Kind);
			//No Workflow Setup: the capabilities only, no list.
			int countLog=CountJobListings(workflowHarness);
			dataJobsRead=DataJobs.Read(DataJobs.JobTypeClaimSnapshot,DataJobs.FeatureClaimSnapshot,() => workflowHarness.Session,
				() => workflowHarness.Capabilities,x => false);
			Assert.IsFalse(dataJobsRead.IsJobRead);
			Assert.IsNotNull(dataJobsRead.Capabilities);
			Assert.AreEqual(countLog,CountJobListings(workflowHarness));
		}

		[TestMethod]
		public void Read_AnOlderApi_ListsNothing() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Server.Workflow.AddDataJobsForTest();
			DataJobsRead dataJobsRead=DataJobs.Read(DataJobs.JobTypeClaimSnapshot,DataJobs.FeatureClaimSnapshot,() => workflowHarness.Session,
				() => workflowHarness.Capabilities,x => true);
			Assert.IsFalse(dataJobsRead.IsJobRead);
			Assert.AreEqual(0,dataJobsRead.ListJobs.Count);
			Assert.AreEqual(0,CountJobListings(workflowHarness));
			Assert.AreEqual(DataJobs.TextSnapshotsNotServed,DataJobs.GetClaimSnapshotText(true,ClaimSnapshotTrigger.Service,true,dataJobsRead));
		}

		[TestMethod]
		public void CheckFolders_TheApiAnswersForEachFolderOnce() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			WorkflowPart(workflowHarness).Resources.Add(DataJobsResource(DataJobs.FeatureHieExport));
			List<HieFolderToCheck> listFolders=new List<HieFolderToCheck> {
				new HieFolderToCheck { ClinicName="Headquarters",PathExportCCD=@"\\files.example.com\HieExport" },
				new HieFolderToCheck { ClinicName="North",PathExportCCD=@"\\files.example.com\HieExport" },
				new HieFolderToCheck { ClinicName="South",PathExportCCD="" },
			};
			HieFolderCheckResult hieFolderCheckResult=DataJobs.CheckFolders(listFolders,true,() => workflowHarness.Session,() => workflowHarness.Capabilities);
			Assert.AreEqual(0,hieFolderCheckResult.ListProblems.Count);
			Assert.AreEqual("",DataJobs.GetSaveQuestion(hieFolderCheckResult),"a usable folder saves at once");
			CollectionAssert.AreEqual(new[] { @"\\files.example.com\HieExport" },workflowHarness.Server.Workflow.ListHieFoldersChecked,
				"POST /workflow/hieexport/CheckFolder once for the folder both settings share");
			workflowHarness.Server.Workflow.HieFolderAnswer=new WorkflowHieExportFolder { Usable=false,Reason="NotShared" };
			hieFolderCheckResult=DataJobs.CheckFolders(listFolders,true,() => workflowHarness.Session,() => workflowHarness.Capabilities);
			CollectionAssert.AreEqual(new[] {
				"Headquarters: The folder is not on a share the OpenPMS API reaches. Use a shared folder on its server.",
				"North: The folder is not on a share the OpenPMS API reaches. Use a shared folder on its server." },hieFolderCheckResult.ListProblems);
			StringAssert.StartsWith(DataJobs.GetSaveQuestion(hieFolderCheckResult),"The OpenPMS API cannot write the CCDs into these export folders:");
			Assert.IsTrue(workflowHarness.Server.Workflow.ListBodies.Any(x => x.Item1=="POST /workflow/hieexport/CheckFolder"
				&& x.Item2.Contains("\"PathExportCCD\"")),"the body is WorkflowHieExportFolderCheck");
			//Without the Setup permission at the API: said, not thrown.
			workflowHarness.Server.Workflow.HashSetForbidden.Add("checkHieExportFolder");
			hieFolderCheckResult=DataJobs.CheckFolders(listFolders.Take(1),true,() => workflowHarness.Session,() => workflowHarness.Capabilities);
			Assert.AreEqual("Headquarters: Checking the folder needs the Setup permission in the OpenPMS API.",hieFolderCheckResult.ListProblems.Single());
		}

		[TestMethod]
		public void CheckFolders_NothingCheckedWithoutAnAddressOrTheFeature_AndAnUnreachableApiIsAsked() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			List<HieFolderToCheck> listFolders=new List<HieFolderToCheck> { new HieFolderToCheck { PathExportCCD=@"\\files.example.com\HieExport" } };
			HieFolderCheckResult hieFolderCheckResult=DataJobs.CheckFolders(listFolders,false,() => throw new InvalidOperationException("not called"),
				() => throw new InvalidOperationException("not called"));
			Assert.AreEqual("",DataJobs.GetSaveQuestion(hieFolderCheckResult),"no address: saved, the window's line says why");
			hieFolderCheckResult=DataJobs.CheckFolders(listFolders,true,() => workflowHarness.Session,() => workflowHarness.Capabilities);
			Assert.AreEqual("",DataJobs.GetSaveQuestion(hieFolderCheckResult),"an older API: nothing to ask it");
			Assert.AreEqual(0,workflowHarness.Server.Workflow.ListHieFoldersChecked.Count);
			hieFolderCheckResult=DataJobs.CheckFolders(listFolders,true,() => workflowHarness.Session,() => null);
			Assert.IsTrue(hieFolderCheckResult.IsAskBeforeSave);
			StringAssert.Contains(DataJobs.GetSaveQuestion(hieFolderCheckResult),"could not be reached");
		}

		[TestMethod]
		public void Jobs_TheApiMakesThemAndNeedsThem() {
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			(long jobNumClaimSnapshot,long jobNumHieExport)=workflowHarness.Server.Workflow.AddDataJobsForTest();
			ApiException apiException=Assert.Throws<ApiException>(() => workflowHarness.Api.CreateJob(new JsonObject { ["JobType"]=DataJobs.JobTypeHieExport,
				["Name"]="HIE Export 2",["Enabled"]=false,["Trigger"]=InsuranceCheckSchedule.GetTriggerForPractice() }));
			Assert.AreEqual(409,apiException.Status);
			Assert.AreEqual("job_made_by_implementation",apiException.Code);
			StringAssert.Contains(WorkflowView.GetMessage(apiException,"job"),DataJobs.PathHieSetup);
			foreach(long jobNum in new[] { jobNumClaimSnapshot,jobNumHieExport }) {
				workflowHarness.Api.GetJob(jobNum);
				apiException=Assert.Throws<ApiException>(() => workflowHarness.Api.DeleteJob(jobNum));
				Assert.AreEqual(409,apiException.Status);
				Assert.AreEqual("job_required",apiException.Code);
				StringAssert.Contains(WorkflowView.GetMessage(apiException,"job"),"turn it off instead");
			}
			workflowHarness.Api.GetJob(jobNumClaimSnapshot);
			apiException=Assert.Throws<ApiException>(() => workflowHarness.Api.UpdateJob(jobNumClaimSnapshot,new JsonObject {
				["Trigger"]=new JsonObject { ["Kind"]="Schedule",["Schedule"]=new JsonObject { ["Kind"]="Daily",["Times"]=new JsonArray("06:00") } } }));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual(InsuranceCheckSchedule.CodeTriggerFromPractice,apiException.Code);
			//The Jobs tab: no schedule says why.
			(long jobNumClaimSnapshotOff,long jobNumHieExportOff)=(jobNumClaimSnapshot,jobNumHieExport);
			List<WorkflowJob> listJobs=workflowHarness.Api.ListJobs().Items;
			foreach(WorkflowJob workflowJob in listJobs.Where(x => x.JobNum==jobNumClaimSnapshotOff || x.JobNum==jobNumHieExportOff)) {
				workflowJob.Trigger=new WorkflowTrigger { Kind="Schedule" };
				workflowJob.NextRunAt=null;
			}
			WorkflowGrid workflowGrid=WorkflowView.GetJobs(listJobs.Where(x => x.JobNum==jobNumClaimSnapshotOff || x.JobNum==jobNumHieExportOff),
				new Dictionary<string,WorkflowJobType>(),WorkflowTime.FromZoneName("Etc/UTC"),x => "");
			CollectionAssert.AreEquivalent(new[] { "Not at a set time","Setting off" },workflowGrid.ListRows.Select(x => x.ListCells[5]).ToList());
		}
		#endregion Routing with the stand-in API
	}
}
