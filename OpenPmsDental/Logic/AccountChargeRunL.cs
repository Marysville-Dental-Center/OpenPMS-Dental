// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.14; docs/specs/charges-not-finished.md): what Billing/Finance Charges, Late Charges and Charges Not Finished show of a run in the OpenPMS API: its progress
// with Stop, and what it did. One that did not get to its end, or that left patients out, is shown in Charges Not Finished (FormChargeRun).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public static class AccountChargeRunL {
		///<summary>Starts a run and shows its progress until it ended. Cancel stops the run in the API, after the family it is at. When an earlier run of these charges and this date, or an undo of it, did not
		///get to its end, nothing new is started: the user is told so and that run is returned, to be finished or undone. Null when it was refused, or can no longer be watched; both are shown.</summary>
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
			if(runNumStopped!=0) {//of this kind and day, whoever started it
				if(!LedgerL.TrySave(owner,() => workflowBillingChargeRun=AccountChargeRuns.Read(runNumStopped))) {
					return null;
				}
				MessageBox.Show(owner,Lans.g("AccountChargeRunL","Nothing new was started.")+"\r\n\r\n"+ChargeRunText.GetFirst(workflowBillingChargeRun!));
				return workflowBillingChargeRun;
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

		///<summary>For a window that is about to close: a run that is not finished is shown in Charges Not Finished once that window is closed, and true is returned.</summary>
		public static bool ShowIfUnfinished(WorkflowBillingChargeRun workflowBillingChargeRun) {
			if(BillingChargeRuns.IsEnded(workflowBillingChargeRun) && !ChargeRunText.IsUnfinished(workflowBillingChargeRun)) {
				return false;
			}
			System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=1 };//the next message after the modal window is gone: shown before, it would end up behind the main window
			timer.Tick+=(sender,e) => {
				timer.Dispose();
				Show(workflowBillingChargeRun);
			};
			timer.Start();
			return true;
		}

		///<summary>The window on this run, or the one that is open for it.</summary>
		private static void Show(WorkflowBillingChargeRun workflowBillingChargeRun) {
			FormChargeRun? formChargeRun=Application.OpenForms.OfType<FormChargeRun>().FirstOrDefault(x => x.RunNum==workflowBillingChargeRun.RunNum);
			if(formChargeRun==null) {
				formChargeRun=new FormChargeRun(workflowBillingChargeRun);
				formChargeRun.Show();
			}
			if(formChargeRun.WindowState==FormWindowState.Minimized) {
				formChargeRun.WindowState=FormWindowState.Normal;
			}
			formChargeRun.BringToFront();
		}

		///<summary>For the alert of a run that did not get to its end. False when the run can't be read or is of another job: it is then shown as any run. It needs the permission of the two windows.</summary>
		public static bool TryOpen(long runNum) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return true;//it was said
			}
			WorkflowBillingChargeRun workflowBillingChargeRun;
			try {
				workflowBillingChargeRun=AccountChargeRuns.Read(runNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: run "+runNum+" could not be read for its alert: "+ex.ToLogLine());
				return false;
			}
			if(!ChargeRunText.IsOfCharges(workflowBillingChargeRun)) {
				return false;
			}
			Show(workflowBillingChargeRun);
			return true;
		}

		///<summary>What there is to say of a run that got to its end, beside its count: balances that the server is still working out, or what the API says. "" for nothing. One that did not get to its end is
		///shown in Charges Not Finished (ShowIfUnfinished).</summary>
		public static string GetProblemText(WorkflowBillingChargeRun workflowBillingChargeRun) {
			string balances=ChargeRunText.GetBalancesText(workflowBillingChargeRun);
			if(balances!="") {
				return balances;
			}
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
		public static void ShowSkipped(Form owner,WorkflowBillingChargeRun workflowBillingChargeRun,string question) {
			List<long>? listPatNums=workflowBillingChargeRun.SkippedPatNums;
			if(listPatNums==null || listPatNums.Count==0 || MessageBox.Show(question,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
				return;
			}
			string message="";
			List<Patient> listPatients;
			if(ApiRouting.IsReadInThisBuild(ApiArea.Ledger)) {
				listPatients=new List<Patient>();
				if(!ApiListWindow.TryRead(owner,() => listPatients=AccountChargeRuns.GetPatients(listPatNums))) {
					return;
				}
			}
			else {
				listPatients=AccountChargeRuns.GetPatients(listPatNums);
			}
			foreach(Patient patient in listPatients) {
				message+="PatNum: "+patient.PatNum+", "+patient.GetNameFL()+"\r\n";
			}
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(message);
			msgBoxCopyPaste.ShowDialog();
		}
	}
}
