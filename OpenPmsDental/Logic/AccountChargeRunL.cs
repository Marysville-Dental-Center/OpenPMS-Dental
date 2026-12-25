// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.14): what Billing/Finance Charges and Late Charges show of a run in the OpenPMS API: its progress with Stop, and what it did.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public static class AccountChargeRunL {
		///<summary>Starts a run and shows its progress until it ended. Cancel stops the run in the API, after the family it is at. Null when it was refused, or can no longer be watched; both are
		///shown.</summary>
		public static WorkflowBillingChargeRun? Run(IWin32Window owner,string textStart,Func<WorkflowBillingChargeRun> funcStart) {
			WorkflowBillingChargeRun? workflowBillingChargeRun=null;
			long runNumStopped=0;
			if(!LedgerL.TrySave(owner,() => {
				try {
					workflowBillingChargeRun=funcStart();
				}
				catch(ApiException ex) when(AccountChargeRuns.GetRunNumStopped(ex)!=0) {
					runNumStopped=AccountChargeRuns.GetRunNumStopped(ex);
				}
			})) {
				return null;
			}
			if(runNumStopped!=0) {//a run of this kind and day that anyone started and that did not get to its end
				if(!MsgBox.Show(owner,MsgBoxButtons.YesNo,"A run of these charges with this date did not get to its end. Go on with it, with the settings it was started with? No family is charged twice. "
					+"Click No to undo it instead."))
				{
					return null;
				}
				if(!LedgerL.TrySave(owner,() => workflowBillingChargeRun=AccountChargeRuns.Continue(owner,AccountChargeRuns.Read(runNumStopped)))) {
					return null;
				}
			}
			if(workflowBillingChargeRun==null) {
				return null;
			}
			(WorkflowBillingChargeRun? runEnded,bool isStopping)=Watch(owner,textStart,workflowBillingChargeRun,canStop:true);
			if(!isStopping) {
				return runEnded;
			}
			long runNum=workflowBillingChargeRun.RunNum;
			if(!LedgerL.TrySave(owner,() => AccountChargeRuns.Stop(runNum))) {
				return null;
			}
			return Watch(owner,Lans.g("AccountChargeRunL","Stopping")+"...",workflowBillingChargeRun,canStop:false).runEnded;
		}

		private static (WorkflowBillingChargeRun? runEnded,bool isStopping) Watch(IWin32Window owner,string textStart,WorkflowBillingChargeRun workflowBillingChargeRun,bool canStop) {
			WorkflowBillingChargeRun? runEnded=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=textStart;
			progressWin.ShowCancelButton=canStop;
			progressWin.ActionMain=() => {
				runEnded=AccountChargeRuns.WaitForEnd(workflowBillingChargeRun,
					x => ODEvent.Fire(ODEventType.ProgressBar,BillingChargeRuns.GetProgressText(x,Lans.g("AccountChargeRunL","accounts"))),progressWin.CancellationToken);
			};
			try {
				progressWin.ShowDialog();
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: run "+workflowBillingChargeRun.RunNum+" is no longer watched: "+ex.ToLogLine());
				MessageBox.Show(owner,Lans.g("AccountChargeRunL","The OpenPMS API is not answering. The run goes on there: look at the accounts, or open this window again, once it is back."));
				return (null,false);
			}
			return (runEnded,progressWin.IsCancelled);
		}

		///<summary>What a run did that is not simply done: stopped, failed, or done with problems, in the API's words. "" for a run that got to its end.</summary>
		public static string GetProblemText(WorkflowBillingChargeRun workflowBillingChargeRun) {
			switch(workflowBillingChargeRun.State) {
				case BillingChargeRuns.StateSucceeded:
					return "";
				case BillingChargeRuns.StateCancelled:
					return Lans.g("AccountChargeRunL","The run was stopped before its end.");
				default:
					return workflowBillingChargeRun.Message??Lans.g("AccountChargeRunL","The run failed in the OpenPMS API.");
			}
		}

		///<summary>After an undo: the patients whose charge stays because something is paid on it or it is on a payment plan, when the user wants to see them.</summary>
		public static void ShowSkipped(WorkflowBillingChargeRun workflowBillingChargeRun,string question) {
			List<long>? listPatNums=workflowBillingChargeRun.SkippedPatNums;
			if(listPatNums==null || listPatNums.Count==0 || MessageBox.Show(question,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
				return;
			}
			string message="";
			foreach(Patient patient in Patients.GetLimForPats(listPatNums)) {
				message+="PatNum: "+patient.PatNum+", "+patient.GetNameFL()+"\r\n";
			}
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(message);
			msgBoxCopyPaste.ShowDialog();
		}
	}
}
