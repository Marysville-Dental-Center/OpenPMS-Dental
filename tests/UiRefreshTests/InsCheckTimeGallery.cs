// The gallery of INSCHECK-TIME (docs/specs/consistency-fixes.md, section 3; docs/port-notes/INSCHECK-TIME.md), as FitGallery draws Scheduled
// Processes: OPMS_UI_INSCHECK_GALLERY_STATE "served" (the API runs Ins Verify Batch at the two rows' times, its last run in their Time of Last
// Run, Create Adjustments and Change Ins History disabled with the note), "no-setup" (the user without Workflow Setup: the last run blank),
// "no-time" (no Ins Verify Batch row), "older" (a service without PracticeSchedule) and "not-api" (another eligibility clearinghouse). The same
// fictional rows and boxes in every state; on main's tree (the before pictures, no ShowView) the rows are filled as the window's old FillGrid did.
// Fictional values only; nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Scheduled Processes (FitGallery).</summary>
	public static class InsCheckTimeGallery {
		public const string VARIABLE_STATE="OPMS_UI_INSCHECK_GALLERY_STATE";
		public const string WINDOW="OpenPmsDental.FormScheduledProcesses";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string[] _arrayStates={ "served","no-setup","no-time","older","not-api" };

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if(window!=WINDOW || Array.IndexOf(_arrayStates,state)<0) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			List<ScheduledProcess> listRows=GetRows(state);
			((OpenPmsDental.UI.CheckBox)Get(form,"checkCheckAnnualMax")).Checked=true;
			((OpenPmsDental.UI.CheckBox)Get(form,"checkCheckDeductable")).Checked=true;
			((OpenPmsDental.UI.CheckBox)Get(form,"checkChangeEffectiveDates")).Checked=true;
			MethodInfo? methodInfoShowView=form.GetType().GetMethod("ShowView",FLAGS);
			if(methodInfoShowView==null) {
				FillGridAsBefore((GridOD)Get(form,"gridMain"),listRows);
				return;
			}
			form.GetType().GetField("_listScheduledProcesses",FLAGS)!.SetValue(form,listRows);
			methodInfoShowView.Invoke(form,new object[] { GetView(state,listRows) });
		}

		///<summary>Ins Verify Batch at 5:00 AM and 1:00 PM and Recall Sync at 10:00 PM; "no-time" has the Recall Sync row only.</summary>
		private static List<ScheduledProcess> GetRows(string state) {
			List<ScheduledProcess> listRows=new List<ScheduledProcess>();
			if(state!="no-time") {
				listRows.Add(new ScheduledProcess { ScheduledProcessNum=1,ScheduledAction=ScheduledActionEnum.InsVerifyBatch,FrequencyToRun=FrequencyToRunEnum.Daily,
					TimeToRun=new DateTime(2026,12,11,5,0,0) });
				listRows.Add(new ScheduledProcess { ScheduledProcessNum=2,ScheduledAction=ScheduledActionEnum.InsVerifyBatch,FrequencyToRun=FrequencyToRunEnum.Daily,
					TimeToRun=new DateTime(2026,12,11,13,0,0) });
			}
			listRows.Add(new ScheduledProcess { ScheduledProcessNum=3,ScheduledAction=ScheduledActionEnum.RecallSync,FrequencyToRun=FrequencyToRunEnum.Daily,
				TimeToRun=new DateTime(2026,12,11,22,0,0) });
			return listRows;
		}

		private static InsuranceCheckScheduleView GetView(string state,List<ScheduledProcess> listRows) {
			if(state=="not-api") {
				return InsuranceCheckSchedule.GetView(false,true,null,null,listRows,false);
			}
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0",TimeZone="America/Los_Angeles" };
			SystemPart systemPart=new SystemPart { Name="workflow",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=InsuranceCheckSchedule.ResourcePath,Since="1.0",
				Features=state=="older" ? null : new List<string> { InsuranceCheckSchedule.FeaturePracticeSchedule } });
			systemCapabilities.Parts.Add(systemPart);
			WorkflowJob workflowJob=new WorkflowJob { JobNum=4,JobType=InsuranceCheckSchedule.JobType,Name="Insurance check",Enabled=true,State="Idle",
				TriggerFrom=InsuranceCheckSchedule.TriggerFromPractice,LastRunAt=new DateTimeOffset(2026,12,11,21,0,0,TimeSpan.Zero),
				Trigger=new WorkflowTrigger { Kind="Schedule" } };
			bool isJobRead=state!="no-setup";
			return InsuranceCheckSchedule.GetView(true,true,systemCapabilities,isJobRead ? workflowJob : null,listRows,isJobRead);
		}

		///<summary>The rows as the window's FillGrid had them before INSCHECK-TIME (its database read left out).</summary>
		private static void FillGridAsBefore(GridOD gridOD,List<ScheduledProcess> listRows) {
			gridOD.BeginUpdate();
			gridOD.Columns.Clear();
			gridOD.Columns.Add(new GridColumn("Scheduled Action",120));
			gridOD.Columns.Add(new GridColumn("Frequency to Run",148));
			gridOD.Columns.Add(new GridColumn("Time To Run",77));
			gridOD.Columns.Add(new GridColumn("Time of Last Run",155));
			gridOD.ListGridRows.Clear();
			foreach(ScheduledProcess scheduledProcess in listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(scheduledProcess.ScheduledAction.GetDescription());
				gridRow.Cells.Add(scheduledProcess.FrequencyToRun.GetDescription());
				gridRow.Cells.Add(scheduledProcess.TimeToRun.ToShortTimeString());
				gridRow.Cells.Add("");
				gridOD.ListGridRows.Add(gridRow);
			}
			gridOD.EndUpdate();
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}
	}
}
