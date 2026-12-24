// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.14): Late Charges through the OpenPMS API: Run and Undo are runs of its job, which finds the statements, makes or deletes the charges, keeps the date,
// writes the security log and runs aging. The window checks and asks as before, shows the progress, and can go on with a run that it stopped.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormLateCharges {
		///<summary>A run of this window that did not get to its end, and that can go on.</summary>
		private WorkflowBillingChargeRun? _workflowBillingChargeRunStopped;

		private void RunRouted() {
			WorkflowBillingChargeRun? runStopped=_workflowBillingChargeRunStopped;
			Func<WorkflowBillingChargeRun> funcStart;
			if(runStopped!=null && MsgBox.Show(this,MsgBoxButtons.YesNo,"Go on with the run that did not get to its end, with the settings it was started with? No family is charged twice.")) {
				funcStart=() => AccountChargeRuns.Continue(this,runStopped);
			}
			else {
				WorkflowLateChargeRequest workflowLateChargeRequest=new WorkflowLateChargeRequest {
					ChargeDate=DateOnly.FromDateTime(PIn.Date(textDateNewCharges.Text)),
					DaysFrom=PIn.Int(textDateRangeStart.Text),
					DaysTo=PIn.Int(textDateRangeEnd.Text),
					BillingTypes=listBillType.GetListSelected<Def>().Select(x => x.DefNum).ToList(),
					Percent=PIn.Int(textChargePercent.Text),
					MinCharge=PIn.Decimal(textMinCharge.Text),
					MaxCharge=PIn.Decimal(textMaxCharge.Text),
					ExcludeLessThan=PIn.Decimal(textExcludeLessThan.Text),
					ExcludeWithoutTruthInLending=checkExcludeAccountNoTil.Checked,
					ExcludeExistingLateCharges=checkExcludeExistingLateCharges.Checked,
					ProvNum=radioSpecificProv.Checked ? comboSpecificProv.GetSelectedProvNum() : (long?)null
				};
				funcStart=() => AccountChargeRuns.RunLate(this,workflowLateChargeRequest);
			}
			WorkflowBillingChargeRun? workflowBillingChargeRun=AccountChargeRunL.Run(this,Lan.g(this,"Creating Late Charges..."),funcStart);
			if(workflowBillingChargeRun==null) {
				return;//refused: the window stays open
			}
			_workflowBillingChargeRunStopped=workflowBillingChargeRun.CanContinue==true ? workflowBillingChargeRun : null;
			Prefs.RefreshCache();//the API keeps the date of a run that got to its end
			string problem=AccountChargeRunL.GetProblemText(workflowBillingChargeRun);
			MessageBox.Show(this,problem=="" ? Lan.g(this,"Late Charges ran successfully. Adjustments created:")+" "+(workflowBillingChargeRun.AdjustmentsMade??0)
				: Lan.g(this,"Adjustments created:")+" "+(workflowBillingChargeRun.AdjustmentsMade??0)+"\r\n\r\n"+problem);
			if(_workflowBillingChargeRunStopped==null) {
				DialogResult=DialogResult.OK;
			}
		}

		private void UndoRouted(DateTime dateUndo) {
			WorkflowBillingChargeRun? workflowBillingChargeRun=AccountChargeRunL.Run(this,Lan.g(this,"Deleting Late Charge Adjustments..."),() => AccountChargeRuns.UndoLate(this,dateUndo));
			if(workflowBillingChargeRun==null) {
				return;
			}
			string problem=AccountChargeRunL.GetProblemText(workflowBillingChargeRun);
			MessageBox.Show(Lan.g(this,"Late charge adjustments deleted:")+" "+(workflowBillingChargeRun.AdjustmentsDeleted??0)+(problem=="" ? "" : "\r\n\r\n"+problem));
			AccountChargeRunL.ShowSkipped(workflowBillingChargeRun,Lan.g(this,"Some late charges could not be deleted because they have pay splits or a payment plans attached. "
				+"Would you like to see a list of the patients for whom we could not delete late charges?"));
			if(problem=="") {
				DialogResult=DialogResult.OK;
			}
		}
	}
}
