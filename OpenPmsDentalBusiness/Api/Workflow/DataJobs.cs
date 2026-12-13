// OS-DATA (docs/specs/od-service-jobs-api.md, section 4; owner, 2026-12-12: "Close gaps from open Dental's service"): claim snapshots at a set
// time and the HIE export are the OpenPMS API's workflow jobs ClaimSnapshot and HieExport (OpenPMS-Dental-API 437b82d), their schedules the
// program's settings (TriggerFrom Practice). What the program's windows say about them: the Claim Snapshot group's line in Setup > Preferences
// (GetClaimSnapshotText), HIE Setup's line (GetHieText), the job form's schedule line in Workflow Setup (GetClaimSnapshotScheduleText,
// GetHieScheduleText); the read of the jobs off the UI thread (Read); HIE Setup's folder check through the API (CheckFolders). No window code:
// the windows only draw this.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>What Read found: the capabilities (null when the API could not be reached), and the jobs of the type when the user may list the jobs and
	///they were read (IsJobRead).</summary>
	public sealed class DataJobsRead {
		public SystemCapabilities? Capabilities { get; set; }
		public List<WorkflowJob> ListJobs { get; }=new List<WorkflowJob>();
		public bool IsJobRead { get; set; }
	}

	///<summary>One HIE setting whose export folder HIE Setup asks the API about: the clinic's name for the message ("" without clinics), and the
	///folder.</summary>
	public sealed class HieFolderToCheck {
		public string ClinicName { get; set; }="";
		public string PathExportCCD { get; set; }="";
	}

	///<summary>What CheckFolders found: the folders the API cannot use, each "clinic: why" (none: every folder is usable), or why nothing was checked
	///(TextNotChecked "" when the folders were checked or there was nothing to check).</summary>
	public sealed class HieFolderCheckResult {
		public List<string> ListProblems { get; }=new List<string>();
		public string TextNotChecked { get; set; }="";
		///<summary>The folders were not checked because the API cannot be reached: Save asks before it saves.</summary>
		public bool IsAskBeforeSave { get; set; }
	}

	public static class DataJobs {
		public const string ResourcePath="/workflow/jobs";
		public const string JobTypeClaimSnapshot="ClaimSnapshot";
		public const string JobTypeHieExport="HieExport";
		public const string FeatureClaimSnapshot="ClaimSnapshot";
		public const string FeatureHieExport="HieExport";
		public const string PathPreferences="Setup > Preferences > Family - General (Claim Snapshot)";
		public const string PathHieSetup="Setup > Advanced Setup > HIE";
		///<summary>At most this many folders are checked at one Save (one per clinic; the API's answers are untrusted input).</summary>
		public const int MaxFoldersChecked=200;

		public const string TextSnapshotsOff="Claim snapshots are off.";
		public const string TextSnapshotsClaimCreate="A snapshot is taken when a claim is created; the run time is not used.";
		public const string TextSnapshotsInsPayment="A snapshot is taken when an insurance payment is received; the run time is not used.";
		public const string TextSnapshotsServed="The OpenPMS API takes claim snapshots at this time.";
		public const string TextSnapshotsNotServed="This OpenPMS API does not take claim snapshots yet: none is taken at this time until it does.";
		public const string TextSnapshotsReading="Reading the OpenPMS API's claim snapshots...";
		public const string TextHieOff="The export is off for this setting.";
		public const string TextHieServed="The OpenPMS API writes the CCDs into this shared folder every 5 minutes for an hour from the time shown.";
		public const string TextHieNotServed="This OpenPMS API does not export CCDs yet: nothing is exported until it does.";
		public const string TextHieReading="Reading the OpenPMS API's HIE export...";
		public const string TextNoAddress="This computer has no OpenPMS API address to show its last run.";
		public const string TextNotReached="The OpenPMS API could not be reached to show its last run.";
		public const string TextLastRunInSetup="Workflow Setup shows its last run.";
		public const string TextJobPaused="The job is paused in Workflow Setup.";
		public const string TextNotRunYet="It has not run yet.";
		public const string TextSnapshotNoJob="Workflow Setup has no claim snapshot job yet.";
		public const string TextHieNewSetting="The OpenPMS API makes its job once this setting is saved.";
		public const string TextHieNoJob="The OpenPMS API makes its job shortly after this setting is saved.";

		///<summary>Whether the API lists the feature (ClaimSnapshot or HieExport) on /workflow/jobs.</summary>
		public static bool IsServed(SystemCapabilities? systemCapabilities,string feature) {
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,feature);
		}

		#region Preferences
		///<summary>The Claim Snapshot group's line. isEnabled: ClaimSnapshotEnabled; hasAddress: this computer has an API address; dataJobsRead: what Read
		///found (null: not read yet). The API is asked about only with the trigger Service, the one it serves.</summary>
		public static string GetClaimSnapshotText(bool isEnabled,ClaimSnapshotTrigger claimSnapshotTrigger,bool hasAddress,DataJobsRead? dataJobsRead) {
			if(!isEnabled) {
				return TextSnapshotsOff;
			}
			switch(claimSnapshotTrigger) {
				case ClaimSnapshotTrigger.ClaimCreate:
					return TextSnapshotsClaimCreate;
				case ClaimSnapshotTrigger.InsPayment:
					return TextSnapshotsInsPayment;
			}
			if(!hasAddress) {
				return TextSnapshotsServed+" "+TextNoAddress;
			}
			if(dataJobsRead==null) {
				return TextSnapshotsReading;
			}
			if(dataJobsRead.Capabilities==null) {
				return TextSnapshotsServed+" "+TextNotReached;
			}
			if(!IsServed(dataJobsRead.Capabilities,FeatureClaimSnapshot)) {
				return TextSnapshotsNotServed;
			}
			WorkflowJob? workflowJob=dataJobsRead.ListJobs.FirstOrDefault(x => x.JobType==JobTypeClaimSnapshot);
			return TextSnapshotsServed+" "+GetLastRunText(workflowJob,dataJobsRead,TextSnapshotNoJob);
		}
		#endregion Preferences

		#region HIE Setup
		///<summary>HIE Setup's line for the setting shown. isEnabled: its Enabled box; hieClinicNum: the saved setting's key (0: not saved yet).</summary>
		public static string GetHieText(bool isEnabled,long hieClinicNum,bool hasAddress,DataJobsRead? dataJobsRead) {
			if(!isEnabled) {
				return TextHieOff;
			}
			if(!hasAddress) {
				return TextHieServed+" "+TextNoAddress;
			}
			if(dataJobsRead==null) {
				return TextHieReading;
			}
			if(dataJobsRead.Capabilities==null) {
				return TextHieServed+" "+TextNotReached;
			}
			if(!IsServed(dataJobsRead.Capabilities,FeatureHieExport)) {
				return TextHieNotServed;
			}
			if(hieClinicNum<=0) {
				return TextHieServed+" "+TextHieNewSetting;
			}
			WorkflowJob? workflowJob=dataJobsRead.ListJobs.FirstOrDefault(x => x.JobType==JobTypeHieExport && GetHieClinicNum(x)==hieClinicNum);
			return TextHieServed+" "+GetLastRunText(workflowJob,dataJobsRead,TextHieNoJob);
		}

		///<summary>The HIE setting an HieExport job exports (its Settings' HieClinicNum), or 0.</summary>
		public static long GetHieClinicNum(WorkflowJob workflowJob) {
			JsonElement jsonElement=workflowJob.Settings;
			if(jsonElement.ValueKind!=JsonValueKind.Object || !jsonElement.TryGetProperty("HieClinicNum",out JsonElement jsonElementNum)
				|| jsonElementNum.ValueKind!=JsonValueKind.Number || !jsonElementNum.TryGetInt64(out long hieClinicNum) || hieClinicNum<0)
			{
				return 0;
			}
			return hieClinicNum;
		}

		///<summary>The message for a folder the API cannot use: the API's own Message (cleaned, without the path), else the reason in words.</summary>
		public static string GetFolderMessage(WorkflowHieExportFolder workflowHieExportFolder) {
			string message=ApiTransport.CleanText(workflowHieExportFolder.Message,300);
			if(message!="") {
				return message;
			}
			switch(workflowHieExportFolder.Reason) {
				case "NotValid":
					return "The folder is not a full folder path.";
				case "NotShared":
					return "The folder is not on a share the OpenPMS API reaches. Use a shared folder on its server.";
				case "NotFound":
					return "The folder does not exist on the share.";
				case "NotWritable":
					return "The OpenPMS API cannot make a file in the folder.";
			}
			return "The OpenPMS API cannot use the folder.";
		}

		///<summary>Off the UI thread, at Save: asks the API (checkHieExportFolder) about each different folder of the enabled settings. hasAddress: this
		///computer has an API address. With no address, or an API that does not export CCDs (no feature HieExport), nothing is checked and Save goes on
		///(the window's line says why); an API that cannot be reached is said, and Save asks. A folder the API answers about with an error is a problem
		///with the error's text. Never throws for the API.</summary>
		public static HieFolderCheckResult CheckFolders(IEnumerable<HieFolderToCheck> enumerableFolders,bool hasAddress,Func<ApiSession> funcSession,
			Func<SystemCapabilities?> funcCapabilities)
		{
			HieFolderCheckResult hieFolderCheckResult=new HieFolderCheckResult();
			List<HieFolderToCheck> listFolders=enumerableFolders.Where(x => !string.IsNullOrWhiteSpace(x.PathExportCCD)).Take(MaxFoldersChecked).ToList();
			if(listFolders.Count==0 || !hasAddress) {
				return hieFolderCheckResult;
			}
			ApiSession apiSession;
			SystemCapabilities? systemCapabilities;
			try {
				apiSession=funcSession();
				systemCapabilities=funcCapabilities();
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-DATA: HIE Setup could not reach the OpenPMS API: "+ex.ToLogLine());
				hieFolderCheckResult.TextNotChecked="The export folder could not be checked: the OpenPMS API could not be reached.";
				hieFolderCheckResult.IsAskBeforeSave=true;
				return hieFolderCheckResult;
			}
			if(systemCapabilities==null) {
				hieFolderCheckResult.TextNotChecked="The export folder could not be checked: the OpenPMS API could not be reached.";
				hieFolderCheckResult.IsAskBeforeSave=true;
				return hieFolderCheckResult;
			}
			if(!IsServed(systemCapabilities,FeatureHieExport)) {
				return hieFolderCheckResult;
			}
			ApiWorkflow apiWorkflow=new ApiWorkflow(apiSession,new ApiETags(),systemCapabilities);
			Dictionary<string,string> dictAnswers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			foreach(HieFolderToCheck hieFolderToCheck in listFolders) {
				string path=hieFolderToCheck.PathExportCCD.Trim();
				if(!dictAnswers.TryGetValue(path,out string? problem)) {
					try {
						WorkflowHieExportFolder workflowHieExportFolder=apiWorkflow.CheckHieExportFolder(path);
						problem=workflowHieExportFolder.Usable ? "" : GetFolderMessage(workflowHieExportFolder);
						//The reason only: a path can name a person's folder.
						ApiLog.Write("OS-DATA: HIE export folder checked: "+ApiTransport.CleanText(workflowHieExportFolder.Reason,20));
					}
					catch(ApiException ex) {
						ApiLog.Write("OS-DATA: the HIE export folder could not be checked: "+ex.ToLogLine());
						problem=ex.Status==403 ? "Checking the folder needs the Setup permission in the OpenPMS API."
							: "The folder could not be checked: "+ApiTransport.CleanText(ex.Message,200);
					}
					dictAnswers[path]=problem;
				}
				if(problem!="") {
					string clinicName=ApiTransport.CleanText(hieFolderToCheck.ClinicName,100);
					hieFolderCheckResult.ListProblems.Add(clinicName=="" ? problem : clinicName+": "+problem);
				}
			}
			return hieFolderCheckResult;
		}
		///<summary>What HIE Setup asks before it saves ("Save anyway?" after the problems or why nothing was checked), or "" to save at once.</summary>
		public static string GetSaveQuestion(HieFolderCheckResult hieFolderCheckResult) {
			if(hieFolderCheckResult.ListProblems.Count>0) {
				string head=hieFolderCheckResult.ListProblems.Count==1 ? "The OpenPMS API cannot write the CCDs into the export folder:"
					: "The OpenPMS API cannot write the CCDs into these export folders:";
				return head+"\r\n"+string.Join("\r\n",hieFolderCheckResult.ListProblems)+"\r\n\r\nSave anyway?";
			}
			if(hieFolderCheckResult.IsAskBeforeSave) {
				return hieFolderCheckResult.TextNotChecked+"\r\n\r\nSave anyway?";
			}
			return "";
		}
		#endregion HIE Setup

		#region Both
		///<summary>The last run part of a line: the job's last run in practice time with its outcome; or that Workflow Setup shows it (the user may not
		///list jobs), that there is no job (textNoJob), that it is paused or has not run.</summary>
		private static string GetLastRunText(WorkflowJob? workflowJob,DataJobsRead dataJobsRead,string textNoJob) {
			if(!dataJobsRead.IsJobRead) {
				return TextLastRunInSetup;
			}
			if(workflowJob==null) {
				return textNoJob;
			}
			if(!workflowJob.Enabled) {
				return TextJobPaused;
			}
			if(workflowJob.LastRunAt==null) {
				return TextNotRunYet;
			}
			WorkflowTime workflowTime=WorkflowTime.FromZoneName(dataJobsRead.Capabilities?.TimeZone);
			string state=WorkflowView.Words(workflowJob.LastRunState).ToLowerInvariant();
			return "Last run: "+workflowTime.Format(workflowJob.LastRunAt)+(state=="" ? "" : " ("+state+")")+".";
		}

		///<summary>Off the UI thread: opens this sign-in's session (funcSession) and reads the jobs of jobType when the API lists the feature and the user may
		///list the jobs (funcIsAuthorized: the program's permissions). Never throws for the API: what could not be read is left out (logged with the
		///status only).</summary>
		public static DataJobsRead Read(string jobType,string feature,Func<ApiSession> funcSession,Func<SystemCapabilities?> funcCapabilities,
			Func<EnumPermType,bool> funcIsAuthorized)
		{
			DataJobsRead dataJobsRead=new DataJobsRead();
			ApiSession apiSession;
			try {
				apiSession=funcSession();
				dataJobsRead.Capabilities=funcCapabilities();
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-DATA: the OpenPMS API could not be reached: "+ex.ToLogLine());
				return dataJobsRead;
			}
			SystemCapabilities? systemCapabilities=dataJobsRead.Capabilities;
			if(systemCapabilities==null || !IsServed(systemCapabilities,feature)) {
				return dataJobsRead;
			}
			if(!WorkflowAccess.FromCapabilities(systemCapabilities,funcIsAuthorized).IsJobsShown) {
				return dataJobsRead;
			}
			try {
				ApiWorkflow apiWorkflow=new ApiWorkflow(apiSession,new ApiETags(),systemCapabilities);
				dataJobsRead.ListJobs.AddRange(apiWorkflow.ListJobs(jobType).Items.Where(x => x.JobType==jobType));
				dataJobsRead.IsJobRead=true;
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-DATA: the "+jobType+" jobs could not be read: "+ex.ToLogLine());
			}
			return dataJobsRead;
		}
		#endregion Both

		#region Workflow Setup
		///<summary>The claim snapshot job form's schedule line: the run time (practice time, the user's short time), or that none is set.</summary>
		public static string GetClaimSnapshotScheduleText(WorkflowTrigger? workflowTrigger) {
			WorkflowSchedule? workflowSchedule=workflowTrigger?.Schedule;
			string? time=workflowSchedule?.Kind=="Daily" ? FormatTime(workflowSchedule.Times?.FirstOrDefault()) : null;
			if(time==null) {
				return "Schedule: none. Claim snapshots are not set to be taken at a set time (or its time is not valid) in "+PathPreferences
					+", so the job runs only with Run now.";
			}
			return "Schedule: daily at "+time+" (practice time), the run time in "+PathPreferences+".";
		}

		///<summary>An HIE export job form's schedule line: every 5 minutes from the export time for an hour (practice time), or that its setting is off.
		///</summary>
		public static string GetHieScheduleText(WorkflowTrigger? workflowTrigger) {
			WorkflowSchedule? workflowSchedule=workflowTrigger?.Schedule;
			string? start=workflowSchedule?.Kind=="Interval" ? FormatTime(workflowSchedule.WindowStart) : null;
			string? end=workflowSchedule?.Kind=="Interval" ? FormatTime(workflowSchedule.WindowEnd) : null;
			if(start==null || end==null) {
				return "Schedule: none. Its HIE setting is off in "+PathHieSetup+", so the job runs only with Run now.";
			}
			return "Schedule: every 5 minutes from "+start+" to "+end+" (practice time), from the export time in "+PathHieSetup+".";
		}

		///<summary>"HH:mm" as the user's short time, or null when it is not a time of day.</summary>
		private static string? FormatTime(string? text) {
			string? timeNormal=WorkflowForm.NormalizeTimeOfDay(ApiTransport.CleanText(text,10));
			if(timeNormal==null) {
				return null;
			}
			DateTime dateTime=new DateTime(2000,1,1,int.Parse(timeNormal.Substring(0,2),CultureInfo.InvariantCulture),
				int.Parse(timeNormal.Substring(3,2),CultureInfo.InvariantCulture),0);
			return dateTime.ToString("t",CultureInfo.CurrentCulture);
		}
		#endregion Workflow Setup
	}
}
