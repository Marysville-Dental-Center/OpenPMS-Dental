// The gallery of OS-DATA (docs/specs/od-service-jobs-api.md, section 4; docs/port-notes/OS-DATA.md), as FitGallery draws Setup > Preferences >
// Family - General and Enterprise > Family (the Claim Snapshot group) and Setup > Advanced Setup > HIE: OPMS_UI_OSDATA_GALLERY_STATE "create"
// (snapshots when a claim is created), "service" (the OpenPMS API takes them at the run time, its last run) and "older" (an API that does not
// take them yet); for HIE Setup "served" (the API writes the CCDs into the shared folder, its last run) and "older". On main's tree (the before
// pictures) the pages are filled as their old Fill methods did (the group hidden while snapshots are taken at claim creation, the Enabled box
// read only on the Enterprise page); the new members are reached by reflection, so the file builds and runs on both. Fictional values only
// (an example.com share); nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the Claim Snapshot groups and HIE Setup (FitGallery).</summary>
	public static class OsDataGallery {
		public const string VARIABLE_STATE="OPMS_UI_OSDATA_GALLERY_STATE";
		public const string WINDOW_FAMILY="OpenPmsDental.UserControlFamilyGeneral";
		public const string WINDOW_ENTERPRISE="OpenPmsDental.UserControlEnterpriseFamily";
		public const string WINDOW_HIE="OpenPmsDental.FormHieSetup";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string[] _arrayStatesSnapshot={ "create","service","older" };
		private static readonly string[] _arrayStatesHie={ "served","older" };
		///<summary>The jobs' last runs: 11:30 PM and 10:00 PM on 2026-12-11 in the practice's time zone (America/Los_Angeles).</summary>
		private static readonly DateTimeOffset _dateTimeSnapshotRun=new DateTimeOffset(2026,12,12,7,30,0,TimeSpan.Zero);
		private static readonly DateTimeOffset _dateTimeHieRun=new DateTimeOffset(2026,12,12,6,0,0,TimeSpan.Zero);

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if((window==WINDOW_FAMILY || window==WINDOW_ENTERPRISE) && Array.IndexOf(_arrayStatesSnapshot,state)>=0) {
				PrepareSnapshot(root,state);
			}
			if(window==WINDOW_HIE && Array.IndexOf(_arrayStatesHie,state)>=0) {
				PrepareHie(root,state);
			}
		}

		private static void PrepareSnapshot(Control root,string state) {
			ClaimSnapshotTrigger claimSnapshotTrigger=state=="create" ? ClaimSnapshotTrigger.ClaimCreate : ClaimSnapshotTrigger.Service;
			OpenPmsDental.UI.ComboBox comboBox=(OpenPmsDental.UI.ComboBox)Find(root,"comboClaimSnapshotTriggerType");
			comboBox.Items.Clear();
			comboBox.Items.AddEnums<ClaimSnapshotTrigger>();
			comboBox.SetSelectedEnum(claimSnapshotTrigger);
			Find(root,"textClaimSnapshotRunTime").Text=new DateTime(2026,12,11,23,30,0).ToShortTimeString();
			if(ClickToCallGallery.FindByName(root,"checkClaimSnapshotEnabled") is OpenPmsDental.UI.CheckBox checkEnabled) {
				checkEnabled.Checked=true;//Family - General had no Enabled box before
			}
			Control? labelApi=ClickToCallGallery.FindByName(root,"labelClaimSnapshotApi");
			if(labelApi==null) {
				//Before: FillFamilyGeneral and FillEnterpriseFamily hid the group while snapshots were taken at claim creation.
				Control group=ClickToCallGallery.FindByName(root,"groupBoxClaimSnapshot")??Find(root,"groupClaimSnapshot");
				group.Visible=claimSnapshotTrigger!=ClaimSnapshotTrigger.ClaimCreate;
				return;
			}
			object dataJobsRead=MakeRead(state=="older" ? null : "ClaimSnapshot",MakeJob("ClaimSnapshot","Claim Snapshots",_dateTimeSnapshotRun,null));
			labelApi.Text=(string)GetDataJobs().GetMethod("GetClaimSnapshotText")!.Invoke(null,new object?[] { true,claimSnapshotTrigger,true,dataJobsRead })!;
		}

		private static void PrepareHie(Control root,string state) {
			((OpenPmsDental.UI.CheckBox)Find(root,"checkEnabled")).Checked=true;
			((OpenPmsDental.UI.CheckBox)Find(root,"checkMedicaidOnly")).Checked=true;
			Find(root,"textExportPath").Text=@"\\files.example.com\HieExport";
			((DateTimePicker)Find(root,"dateTimeOfExportCCD")).Value=new DateTime(2026,12,11,21,0,0);
			Control? labelApi=ClickToCallGallery.FindByName(root,"labelApiExport");
			if(labelApi==null) {
				return;
			}
			object dataJobsRead=MakeRead(state=="older" ? null : "HieExport",MakeJob("HieExport","HIE Export",_dateTimeHieRun,1));
			labelApi.Text=(string)GetDataJobs().GetMethod("GetHieText")!.Invoke(null,new object?[] { true,1L,true,dataJobsRead })!;
		}

		private static Type GetDataJobs() {
			return typeof(SystemCapabilities).Assembly.GetType("OpenPmsDentalBusiness.Api.Workflow.DataJobs")
				?? throw new InvalidOperationException("DataJobs is missing.");
		}

		///<summary>What the windows read from the API: capabilities with the feature (null: an older API that lists none), the job read.</summary>
		private static object MakeRead(string? feature,WorkflowJob workflowJob) {
			Type typeRead=typeof(SystemCapabilities).Assembly.GetType("OpenPmsDentalBusiness.Api.Workflow.DataJobsRead")
				?? throw new InvalidOperationException("DataJobsRead is missing.");
			object dataJobsRead=Activator.CreateInstance(typeRead)!;
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0",TimeZone="America/Los_Angeles" };
			SystemPart systemPart=new SystemPart { Name="workflow",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path="/workflow/jobs",Since="1.0",Operations=new List<string> { "listWorkflowJobs" },
				Features=feature==null ? null : new List<string> { feature } });
			systemCapabilities.Parts.Add(systemPart);
			typeRead.GetProperty("Capabilities")!.SetValue(dataJobsRead,systemCapabilities);
			((List<WorkflowJob>)typeRead.GetProperty("ListJobs")!.GetValue(dataJobsRead)!).Add(workflowJob);
			typeRead.GetProperty("IsJobRead")!.SetValue(dataJobsRead,true);
			return dataJobsRead;
		}

		private static WorkflowJob MakeJob(string jobType,string name,DateTimeOffset dateTimeLastRun,long? hieClinicNum) {
			WorkflowJob workflowJob=new WorkflowJob { JobNum=hieClinicNum==null ? 8 : 9,JobType=jobType,Name=name,Enabled=true,State="Idle",
				TriggerFrom="Practice",LastRunAt=dateTimeLastRun,LastRunState="Succeeded",Trigger=new WorkflowTrigger { Kind="Schedule" } };
			if(hieClinicNum!=null) {
				workflowJob.Settings=System.Text.Json.JsonDocument.Parse("{\"HieClinicNum\":"+hieClinicNum.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)+"}")
					.RootElement.Clone();
			}
			return workflowJob;
		}

		private static Control Find(Control root,string name) {
			return ClickToCallGallery.FindByName(root,name)??throw new InvalidOperationException(name+" not found");
		}
	}
}
