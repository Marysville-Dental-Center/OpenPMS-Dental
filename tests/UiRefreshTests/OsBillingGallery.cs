// The gallery of OS-BILLING (docs/specs/od-service-jobs-api.md, section 7; docs/port-notes/OS-BILLING.md), as FitGallery draws the windows whose
// billing runs moved to the OpenPMS API, in its states "osbill-<state>" (OpenPmsDental.FormCreditRecurringCharges#osbill-list, ...). FitGallery runs
// no Load, has no database and no API, so the state is made here through the windows' own methods (by name), with fictional patients and numbers
// only: osbill-list (the cards due, one in doubt, one whose processor the API cannot use), osbill-running (a run going on in the API) and, for the
// preference pages, osbill-served (the notes shown when the API runs the job).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the OS-BILLING windows (FitGallery, after its sample content).</summary>
	public static class OsBillingGallery {
		public const string WINDOW_RECURRING="OpenPmsDental.FormCreditRecurringCharges";
		public const string WINDOW_REPEATING="OpenPmsDental.FormRepeatChargesUpdate";
		public const string WINDOW_BALANCER="OpenPmsDental.FormFamilyBalancer";
		public const string CONTROL_REC_AND_REP="OpenPmsDental.UserControlAccountRecAndRepCharges";
		public const string CONTROL_PAYMENTS="OpenPmsDental.UserControlAccountPayments";
		private const string STATE_PREFIX="osbill";
		private const string STATE_RUNNING="osbill-running";
		private const string STATE_SERVED="osbill-served";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window,string state) {
			if(!state.StartsWith(STATE_PREFIX,StringComparison.Ordinal)) {
				return;
			}
			if(window==CONTROL_REC_AND_REP && state==STATE_SERVED) {
				Control control=FindControl(root,"UserControlAccountRecAndRepCharges");
				((Control)Get(control,"labelRecurringChargesApi")).Visible=true;
				((Control)Get(control,"labelRepeatingChargesApi")).Visible=true;
				return;
			}
			if(window==CONTROL_PAYMENTS && state==STATE_SERVED) {
				Control control=FindControl(root,"UserControlAccountPayments");
				((Control)Get(control,"label59")).Text="Pay Plan run time (OpenPMS API)";
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			//FitGallery makes the window without its constructor, so the field initializers did not run.
			if(window==WINDOW_RECURRING) {
				SetIfNull(form,"_listRows",new List<RecurringChargeRow>());
				SetIfNull(form,"_listClinics",new List<OpenPmsDentalBusiness.Clinic>());
				SetIfNull(form,"_listProcessorColumns",new List<(string title,int width,long programNum)>());
				//As Load leaves it: Hide Bold checked and hidden (Open Dental's window), so no amount is bold.
				((OpenPmsDental.UI.CheckBox)Get(form,"checkHideBold")).Checked=true;
				((Control)Get(form,"checkHideBold")).Visible=false;
				Call(form,"ShowRows",RecurringChargeList.GetRows(GetDue(),GetName,x => ""));
				Call(form,"ShowCounts",0,0,0);//As Load leaves them: the counts are the run's.
				if(state==STATE_RUNNING) {
					((GridOD)Get(form,"gridMain")).SetAll(true);
					Call(form,"SetRunning",true);
					((Control)Get(form,"labelSelected")).Text="Selected=4";
					Call(form,"ShowRun",new WorkflowBillingChargeRun { RunNum=501,JobNum=10,JobType="RecurringCharges",State=BillingChargeRuns.StateRunning,
						Total=2,Done=1,Charged=1 });
				}
				return;
			}
			if(window==WINDOW_REPEATING && state==STATE_RUNNING) {
				((Control)Get(form,"butOK")).Enabled=false;
				Call(form,"ShowRun",new WorkflowBillingChargeRun { RunNum=502,JobNum=11,JobType="RepeatingCharges",State=BillingChargeRuns.StateRunning,
					Total=40,Done=12 });
				return;
			}
			if(window==WINDOW_BALANCER && state==STATE_RUNNING) {
				SetIfNull(form,"_stringBuilderLog",new System.Text.StringBuilder());
				object button=Get(form,"butRigorous");
				Call(form,"SetEnabledOnInteractableControls",false);
				Set(form,"_butRunning",button);
				((Control)button).Enabled=true;
				((Control)button).Text=FamilyBalancerRuns.GetButtonText("Rigorous",true);
				Call(form,"AddOutput",new List<string> { "======================================================================",
					"Rigorous started in the OpenPMS API at 12/12/2026 9:00:00 AM",
					"======================================================================" });
				Call(form,"ShowRun",new WorkflowBillingChargeRun { RunNum=503,JobNum=12,JobType="FamilyBalancer",State=BillingChargeRuns.StateRunning,
					Total=250,Done=96,PaymentsMade=14,Tool=BillingChargeRuns.ToolIncomeTransferRigorous,
					Output=new List<string> { "Guarantor 101: 2 transfers","Guarantor 102: no transfer","Guarantor 103: 1 transfer" } });
			}
		}

		///<summary>Four fictional cards due: two to charge, one in doubt, one whose processor the API cannot use.</summary>
		private static List<WorkflowRecurringChargeDue> GetDue() {
			return new List<WorkflowRecurringChargeDue> {
				MakeDue(1001,101,new DateOnly(2026,12,1),120m,0m,75m,null,true),
				MakeDue(1002,102,new DateOnly(2026,12,5),310.50m,150m,150m,null,true),
				MakeDue(1003,103,new DateOnly(2026,12,8),45m,0m,45m,901,true),
				MakeDue(1004,104,new DateOnly(2026,12,10),60m,0m,60m,null,false),
			};
		}

		private static WorkflowRecurringChargeDue MakeDue(long creditCardNum,long patNum,DateOnly dateCharge,decimal famBal,decimal payPlanDue,decimal amount,
			long? inDoubtNum,bool isUsable)
		{
			return new WorkflowRecurringChargeDue { CreditCardNum=creditCardNum,PatNum=patNum,Guarantor=patNum,ChargeDate=dateCharge,FamBal=famBal,
				PayPlanDue=payPlanDue,TotalDue=famBal+payPlanDue,RepeatAmt=amount,ChargeAmt=amount,IsRecurringActive=true,InDoubtRecurringChargeNum=inDoubtNum,
				ProcessorUsable=isUsable,ProgramNum=20,CardLast4="4242" };
		}

		private static string GetName(long patNum) {
			switch(patNum) {
				case 101: return "Sample, Alex";
				case 102: return "Example, Jordan";
				case 103: return "Fictional, Sam";
				default: return "Placeholder, Riley";
			}
		}

		private static Control FindControl(Control root,string typeName) {
			return FindControlOrNull(root,typeName) ?? throw new InvalidOperationException(typeName+" is not in the window.");
		}

		private static Control? FindControlOrNull(Control control,string typeName) {
			if(control.GetType().Name==typeName) {
				return control;
			}
			foreach(Control controlChild in control.Controls) {
				Control? controlFound=FindControlOrNull(controlChild,typeName);
				if(controlFound!=null) {
					return controlFound;
				}
			}
			return null;
		}

		private static void Call(object target,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=target.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(target.GetType().Name,name);
			methodInfo.Invoke(target,arrayArgs);
		}

		private static void Set(object target,string name,object value) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(target.GetType().Name,name);
			fieldInfo.SetValue(target,value);
		}

		private static void SetIfNull(object target,string name,object value) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(target.GetType().Name,name);
			if(fieldInfo.GetValue(target)==null) {
				fieldInfo.SetValue(target,value);
			}
		}

		private static object Get(object target,string name) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(target.GetType().Name,name);
			return fieldInfo.GetValue(target) ?? throw new InvalidOperationException(name+" is null.");
		}
	}
}
