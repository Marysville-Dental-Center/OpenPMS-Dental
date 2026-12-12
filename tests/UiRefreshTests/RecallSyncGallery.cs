// The gallery of SP-RECALL (docs/specs/scheduled-processes-api.md, sections 3 and 6; docs/port-notes/SP-RECALL.md), as FitGallery draws the
// windows, by OPMS_UI_RECALLSYNC_GALLERY_STATE:
// - Scheduled Processes: "recall-served" (the OpenPMS API runs Recall Sync at the row's time, its last run in the row's Time of Last Run),
//   "recall-off" (the job is off in Workflow Setup), "recall-no-time" (no Recall Sync row); the insurance check is the API's in each (its
//   INSCHECK-TIME "served" state). On a tree without SP-RECALL (the before pictures, no SetRecallSyncView) only the insurance check's view is set.
// - Recall Types: "recall-idle" (the line before a run), "recall-running" (a run's progress), "recall-done", "recall-unavailable" (the API cannot
//   be used: Sync and the switch greyed). The grid holds the same fictional recall types in every state, as Load would fill it.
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
	///<summary>The gallery's preparation of Scheduled Processes and Recall Types (FitGallery).</summary>
	public static class RecallSyncGallery {
		public const string VARIABLE_STATE="OPMS_UI_RECALLSYNC_GALLERY_STATE";
		public const string WINDOW_SCHEDULED="OpenPmsDental.FormScheduledProcesses";
		public const string WINDOW_TYPES="OpenPmsDental.FormRecallTypes";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string[] _arrayStatesScheduled={ "recall-served","recall-off","recall-no-time" };
		private static readonly string[] _arrayStatesTypes={ "recall-idle","recall-running","recall-done","recall-unavailable" };

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			if(window==WINDOW_SCHEDULED && Array.IndexOf(_arrayStatesScheduled,state)>=0) {
				PrepareScheduled(form,state);
			}
			else if(window==WINDOW_TYPES && Array.IndexOf(_arrayStatesTypes,state)>=0) {
				PrepareTypes(form,state);
			}
		}

		private static void PrepareScheduled(Form form,string state) {
			List<ScheduledProcess> listRows=new List<ScheduledProcess> {
				new ScheduledProcess { ScheduledProcessNum=1,ScheduledAction=ScheduledActionEnum.InsVerifyBatch,FrequencyToRun=FrequencyToRunEnum.Daily,
					TimeToRun=new DateTime(2026,12,11,5,0,0) },
				new ScheduledProcess { ScheduledProcessNum=2,ScheduledAction=ScheduledActionEnum.InsVerifyBatch,FrequencyToRun=FrequencyToRunEnum.Daily,
					TimeToRun=new DateTime(2026,12,11,13,0,0) }
			};
			if(state!="recall-no-time") {
				listRows.Add(new ScheduledProcess { ScheduledProcessNum=3,ScheduledAction=ScheduledActionEnum.RecallSync,FrequencyToRun=FrequencyToRunEnum.Daily,
					TimeToRun=new DateTime(2026,12,11,22,0,0) });
			}
			((OpenPmsDental.UI.CheckBox)Get(form,"checkCheckAnnualMax")).Checked=true;
			((OpenPmsDental.UI.CheckBox)Get(form,"checkCheckDeductable")).Checked=true;
			((OpenPmsDental.UI.CheckBox)Get(form,"checkChangeEffectiveDates")).Checked=true;
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0",TimeZone="America/Los_Angeles" };
			SystemPart systemPart=new SystemPart { Name="workflow",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=InsuranceCheckSchedule.ResourcePath,Since="1.0",
				Features=new List<string> { InsuranceCheckSchedule.FeaturePracticeSchedule,"RecallSync" } });
			systemCapabilities.Parts.Add(systemPart);
			WorkflowJob workflowJobIns=new WorkflowJob { JobNum=4,JobType=InsuranceCheckSchedule.JobType,Name="Insurance check",Enabled=true,State="Idle",
				TriggerFrom=InsuranceCheckSchedule.TriggerFromPractice,LastRunAt=new DateTimeOffset(2026,12,11,21,0,0,TimeSpan.Zero),
				Trigger=new WorkflowTrigger { Kind="Schedule" } };
			MethodInfo? methodInfoSetRecall=form.GetType().GetMethod("SetRecallSyncView",FLAGS);
			if(methodInfoSetRecall!=null) {
				WorkflowJob workflowJobRecall=new WorkflowJob { JobNum=5,JobType="RecallSync",Name="Recall Sync",Enabled=state!="recall-off",State="Idle",
					TriggerFrom=InsuranceCheckSchedule.TriggerFromPractice,LastRunAt=new DateTimeOffset(2026,12,11,6,0,0,TimeSpan.Zero),
					Trigger=new WorkflowTrigger { Kind="Schedule" } };
				methodInfoSetRecall.Invoke(form,new object[] { InvokeStatic("OpenPmsDentalBusiness.Api.Workflow.RecallSyncSchedule","GetView",
					systemCapabilities,workflowJobRecall,listRows,true)! });
			}
			form.GetType().GetField("_listScheduledProcesses",FLAGS)!.SetValue(form,listRows);
			form.GetType().GetMethod("ShowView",FLAGS)!.Invoke(form,new object[] {
				InsuranceCheckSchedule.GetView(true,true,systemCapabilities,workflowJobIns,listRows,true) });
		}

		private static void PrepareTypes(Form form,string state) {
			GridOD gridOD=(GridOD)Get(form,"gridMain");
			gridOD.BeginUpdate();
			gridOD.Columns.Clear();
			gridOD.Columns.Add(new GridColumn("Description",110));
			gridOD.Columns.Add(new GridColumn("Special Type",110));
			gridOD.Columns.Add(new GridColumn("Triggers",190));
			gridOD.Columns.Add(new GridColumn("Interval",60));
			gridOD.Columns.Add(new GridColumn("Time Pattern",90));
			gridOD.Columns.Add(new GridColumn("Procedures",190));
			gridOD.ListGridRows.Clear();
			AddRow(gridOD,"Prophy","Prophy","D1110,D1120","6m","/XXXX/","D0120,D1110");
			AddRow(gridOD,"Child Prophy","ChildProphy","","6m","/XX/","D0120,D1120");
			AddRow(gridOD,"Perio","Perio","D4910","4m","/XXXXX/","D4910");
			AddRow(gridOD,"4BW","4BW","D0274","1y","","D0274");
			AddRow(gridOD,"Pano","Pano","D0330","5y","","D0330");
			gridOD.EndUpdate();
			Label label=(Label)Get(form,"label1");
			Type? typeFollower=typeof(ApiArea).Assembly.GetType("OpenPmsDentalBusiness.Api.RecallSynchFollower");
			if(typeFollower==null) {
				return;//before SP-RECALL: the window as it was
			}
			switch(state) {
				case "recall-running":
					label.Text=(string)InvokeStatic(typeFollower.FullName!,"GetText",MakeProgress("Running",5000,1250,0,3,1020))!;
					((OpenPmsDental.UI.Button)Get(form,"butSynch")).Enabled=false;
					break;
				case "recall-done":
					label.Text=(string)InvokeStatic(typeFollower.FullName!,"GetText",MakeProgress("PartlySucceeded",5000,5000,2,3,1020))!;
					break;
				case "recall-unavailable":
					label.Text=(string)typeFollower.GetField("TextUnavailable")!.GetValue(null)!;
					((OpenPmsDental.UI.Button)Get(form,"butSynch")).Enabled=false;
					((OpenPmsDental.UI.CheckBox)Get(form,"checkAutoSwitchProphyPerio")).Enabled=false;
					break;
			}
		}

		///<summary>A RecallSynchProgress by reflection, so this file builds on the before tree too (its client has no such type).</summary>
		private static object MakeProgress(string state,int patientsTotal,int patientsDone,int patientsFailed,int recallsAdded,int recallsChanged) {
			Type type=typeof(ApiArea).Assembly.GetType("OpenPmsDentalBusiness.Api.RecallSynchProgress") ?? throw new MissingMemberException("RecallSynchProgress");
			object progress=Activator.CreateInstance(type)!;
			type.GetProperty("State")!.SetValue(progress,state);
			SetNumber(type,progress,"PatientsTotal",patientsTotal);
			SetNumber(type,progress,"PatientsDone",patientsDone);
			SetNumber(type,progress,"PatientsFailed",patientsFailed);
			SetNumber(type,progress,"RecallsAdded",recallsAdded);
			SetNumber(type,progress,"RecallsChanged",recallsChanged);
			return progress;
		}

		private static void SetNumber(Type type,object target,string name,int value) {
			PropertyInfo propertyInfo=type.GetProperty(name) ?? throw new MissingMemberException(type.Name,name);
			Type typeValue=Nullable.GetUnderlyingType(propertyInfo.PropertyType)??propertyInfo.PropertyType;
			propertyInfo.SetValue(target,Convert.ChangeType(value,typeValue,System.Globalization.CultureInfo.InvariantCulture));
		}

		private static void AddRow(GridOD gridOD,params string[] arrayCells) {
			GridRow gridRow=new GridRow();
			foreach(string cell in arrayCells) {
				gridRow.Cells.Add(cell);
			}
			gridOD.ListGridRows.Add(gridRow);
		}

		///<summary>A static method of the program's assembly by name: the before tree's build does not have SP-RECALL's types.</summary>
		private static object? InvokeStatic(string typeName,string methodName,params object?[] arrayArgs) {
			Type type=typeof(ApiArea).Assembly.GetType(typeName) ?? throw new MissingMemberException(typeName);
			MethodInfo methodInfo=type.GetMethod(methodName,BindingFlags.Static|BindingFlags.Public) ?? throw new MissingMethodException(typeName,methodName);
			return methodInfo.Invoke(null,arrayArgs);
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}
	}
}
