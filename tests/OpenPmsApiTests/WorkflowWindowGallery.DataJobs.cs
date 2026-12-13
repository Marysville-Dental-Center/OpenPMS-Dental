// OS-DATA (docs/specs/od-service-jobs-api.md, section 4; docs/port-notes/OS-DATA.md): the gallery states of the claim snapshot and HIE export
// jobs in Workflow Setup: each job's form as the Jobs tab opens it, and the Jobs tab with both. On main's tree (the before pictures, no PracticeJobs)
// a job whose schedule is the practice's shows the insurance check's line and Scheduled Processes..., as that tree's FrmWorkflow does; the new
// members are reached by reflection, so the file runs on both. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	public partial class WorkflowWindowGallery {
		private static FrameworkElement CreateDataJobWindow(string state,WorkflowHarness workflowHarness,WorkflowWindowContext workflowWindowContext,
			WorkflowLoader workflowLoader)
		{
			(long jobNumClaimSnapshot,long jobNumHieExport)=workflowHarness.Server.Workflow.AddDataJobsForTest();
			if(state=="jobs-data") {
				FrmWorkflow frmWorkflow=new FrmWorkflow(workflowWindowContext);
				WorkflowGalleryKit.RaiseLoad(frmWorkflow);
				frmWorkflow.ShowJobs(workflowLoader.LoadJobs());
				frmWorkflow.SelectTab(WorkflowTab.Jobs);
				return frmWorkflow;
			}
			long jobNum=state=="job-form-claim-snapshot" ? jobNumClaimSnapshot : jobNumHieExport;
			WorkflowJob workflowJob=workflowLoader.Api.GetJob(jobNum);
			WorkflowJobType workflowJobType=workflowLoader.Api.ListJobTypes().Items.Single(x => x.JobType==workflowJob.JobType);
			JsonObject jsonObjectSchema=WorkflowSchemas.GetJob(workflowJobType,true,true,false);
			JsonObject jsonObjectJob=ApiWorkflow.ToJsonObject(workflowJob);
			JsonObject jsonObjectValue=new JsonObject();
			foreach(string name in new[] { "Name","Description","ClinicNum","StartAt","ActsAsUserNum","Trigger","Settings" }) {
				if(jsonObjectJob.TryGetPropertyValue(name,out JsonNode? jsonNode)) {
					jsonObjectValue[name]=jsonNode?.DeepClone();
				}
			}
			Type? typePracticeJobs=typeof(WorkflowForm).Assembly.GetType("OpenPmsDentalBusiness.Api.Workflow.PracticeJobs");
			InsuranceCheckSchedule.RemoveTrigger(jsonObjectSchema,jsonObjectValue);
			WorkflowSchemas.RemoveEmptySettings(jsonObjectSchema,jsonObjectValue);
			string textSchedule=typePracticeJobs==null ? InsuranceCheckSchedule.GetJobScheduleText(workflowJob.Trigger)
				: (string)typePracticeJobs.GetMethod("GetJobScheduleText")!.Invoke(null,new object[] { workflowJob })!;
			WorkflowForm workflowForm=new WorkflowForm(jsonObjectSchema,jsonObjectValue,workflowWindowContext.Time);
			FrmWorkflowForm frmWorkflowForm=new FrmWorkflowForm("Job: "+workflowJob.Name,workflowForm,workflowWindowContext,false);
			frmWorkflowForm.ActionExtra=x => { };
			frmWorkflowForm.TextSchedule=textSchedule;
			frmWorkflowForm.ActionSchedule=() => { };
			if(typePracticeJobs!=null) {
				string textButton=(string)typePracticeJobs.GetMethod("GetSetupButtonText")!.Invoke(null,new object[] { workflowJob.JobType })!;
				typeof(FrmWorkflowForm).GetProperty("TextScheduleButton")!.SetValue(frmWorkflowForm,textButton);
			}
			WorkflowGalleryKit.RaiseLoad(frmWorkflowForm);
			return frmWorkflowForm;
		}
	}
}
