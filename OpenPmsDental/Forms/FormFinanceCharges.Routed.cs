// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.14): Billing/Finance Charges through the OpenPMS API: Run and Undo are runs of its job, which runs aging too, keeps the settings and the date, and
// writes the security log. The window checks and asks as before, shows the progress, and can go on with a run that it stopped.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormFinanceCharges {
		///<summary>A run of this window that did not get to its end, and that can go on.</summary>
		private WorkflowBillingChargeRun? _workflowBillingChargeRunStopped;

		private void RunRouted(DateTime date,string chargeType,List<string> listAnswered) {
			WorkflowBillingChargeRun? runStopped=_workflowBillingChargeRunStopped;
			if(runStopped!=null && MsgBox.Show(this,MsgBoxButtons.YesNo,"Go on with the run that did not get to its end, with the settings it was started with? No family is charged twice.")) {
				ShowRun(AccountChargeRunL.Run(this,Lan.g(this,"Gathering patients with aged balances")+"...",() => AccountChargeRuns.Continue(this,runStopped)),chargeType);
				return;
			}
			bool isFinance=radioFinanceCharge.Checked;
			WorkflowFinanceChargeRequest workflowFinanceChargeRequest=new WorkflowFinanceChargeRequest {
				Kind=isFinance ? AccountChargeRuns.KindFinance : AccountChargeRuns.KindBilling,
				ChargeDate=DateOnly.FromDateTime(date),
				AgeOfAccount=radio30.Checked ? "Over30" : radio60.Checked ? "Over60" : "Over90",
				BillingTypes=listBillType.SelectedIndices.Select(x => _listDefsBillingType[x].DefNum).ToList(),
				APR=isFinance ? PIn.Decimal(textAPR.Text) : (decimal?)null,
				AtLeast=isFinance ? PIn.Decimal(textAtLeast.Text) : (decimal?)null,
				OnlyIfOver=isFinance ? PIn.Decimal(textOver.Text) : (decimal?)null,
				IsCompound=isFinance ? checkCompound.Checked : (bool?)null,
				BillingChargeAmount=isFinance ? (decimal?)null : PIn.Decimal(textBillingCharge.Text),
				ExcludeInsPending=checkExcludeInsPending.Checked,
				DaysInsPendingExclude=textDaysInsPendingExclude.Value,
				ExcludeBadAddresses=checkBadAddress.Checked,
				ExcludeInactive=checkExcludeInactive.Checked,
				ExcludeWithoutTruthInLending=checkExcludeAccountNoTil.Checked,
				ExcludeLessThan=PIn.Decimal(textExcludeLessThan.Text),
				IgnoreInPerson=checkIgnoreInPerson.Checked,
				ExcludeNotBilledSince=textExcludeNotBilledSince.Text=="" ? (DateOnly?)null : DateOnly.FromDateTime(PIn.Date(textExcludeNotBilledSince.Text)),
				ProvNum=radioSpecificProv.Checked ? comboSpecificProv.GetSelectedProvNum() : (long?)null
			};
			ShowRun(AccountChargeRunL.Run(this,Lan.g(this,"Gathering patients with aged balances")+"...",
				() => AccountChargeRuns.RunFinance(this,workflowFinanceChargeRequest,listAnswered.ToArray(),LedgerL.Ask)),chargeType);
		}

		private void ShowRun(WorkflowBillingChargeRun? workflowBillingChargeRun,string chargeType) {
			if(workflowBillingChargeRun==null) {
				return;//refused: the window stays open
			}
			_workflowBillingChargeRunStopped=workflowBillingChargeRun.CanContinue==true ? workflowBillingChargeRun : null;
			Prefs.RefreshCache();//the API keeps the settings and the date of a run that got to its end
			string problem=AccountChargeRunL.GetProblemText(workflowBillingChargeRun);
			MessageBox.Show(Lan.g(this,chargeType+" charges added")+": "+(workflowBillingChargeRun.AdjustmentsMade??0)+(problem=="" ? "" : "\r\n\r\n"+problem));
			if(_workflowBillingChargeRunStopped==null) {
				DialogResult=DialogResult.OK;
			}
		}

		private void UndoRouted(DateTime dateUndo,string chargeType) {
			WorkflowBillingChargeRun? workflowBillingChargeRun=AccountChargeRunL.Run(this,Lan.g(this,"Deleting "+chargeType.ToLower()+" charge adjustments")+"...",
				() => AccountChargeRuns.UndoFinance(this,radioFinanceCharge.Checked ? AccountChargeRuns.KindFinance : AccountChargeRuns.KindBilling,dateUndo));
			if(workflowBillingChargeRun==null) {
				return;
			}
			string problem=AccountChargeRunL.GetProblemText(workflowBillingChargeRun);
			MessageBox.Show(Lan.g(this,chargeType+" charge adjustments deleted")+": "+(workflowBillingChargeRun.AdjustmentsDeleted??0)+(problem=="" ? "" : "\r\n\r\n"+problem));
			AccountChargeRunL.ShowSkipped(workflowBillingChargeRun,"Some "+chargeType.ToLower()+" charges could not be deleted because they have pay splits or a payment plans attached. "
				+"Would you like to see a list of the patients for whom we could not delete "+chargeType.ToLower()+" charges?");
			if(problem=="") {
				DialogResult=DialogResult.OK;
			}
		}
	}
}
