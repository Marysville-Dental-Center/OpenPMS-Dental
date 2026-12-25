// MA-ROUTE-LEDGER (docs/specs/charges-not-finished.md): Charges Not Finished as FitGallery draws it, with fictional patients (states chargerun-stopped, chargerun-paidsince and chargerun-undo). Nothing is read from a database
// or the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;

namespace UiRefreshTests {
	public static class ChargeRunGallery {
		public const string WINDOW="OpenPmsDental.FormChargeRun";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static bool IsState(string window,string state) {
			return window==WINDOW && state.StartsWith("chargerun-",StringComparison.Ordinal);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form form=root as Form??root.FindForm()??throw new InvalidOperationException(window+" has no form.");
			WorkflowBillingChargeRun workflowBillingChargeRun=state=="chargerun-undo"
				? new WorkflowBillingChargeRun { RunNum=503,JobType="LateCharges",State="Cancelled",IsUndo=true,ChargeDate=new DateOnly(2026,12,1),AdjustmentsDeleted=31,SkippedPatNums=new List<long> { 3 } }
				: new WorkflowBillingChargeRun { RunNum=501,JobType="FinanceCharges",Kind="Finance",State="PartlySucceeded",CanContinue=true,ChargeDate=new DateOnly(2026,12,1),AdjustmentsMade=118,Failed=2,
					Failures=new List<WorkflowBillingChargeRunFailuresItem> { new WorkflowBillingChargeRunFailuresItem { PatNum=1,Code="save_unfinished",LedgerSaveNum=33,
						Reason="The charge was saved only in part, and somebody has changed the account since." },
						new WorkflowBillingChargeRunFailuresItem { PatNum=2,Code="record_busy",Reason="The family's account was being saved by someone else." } } };
			if(state=="chargerun-paidsince") {//it went on, and one is still missing
				workflowBillingChargeRun.Failed=1;
				workflowBillingChargeRun.Failures!.RemoveAt(1);
				workflowBillingChargeRun.PaidSince=2;
				workflowBillingChargeRun.PaidSincePatNums=new List<long> { 2,3 };
			}
			form.GetType().GetMethod("Fill",FLAGS)!.Invoke(form,new object[] { workflowBillingChargeRun,new Dictionary<long,string> { [1]="Rivera, Alex",[2]="Example, Pat",[3]="Sample, Jordan" } });
		}
	}
}
