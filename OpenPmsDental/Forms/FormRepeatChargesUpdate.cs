using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental{
	/// <summary>Tools > Repeating Charges. OS-BILLING (docs/specs/od-service-jobs-api.md, section 7): OK asks the OpenPMS API to run the repeating
	/// charges (runRepeatingCharges) and shows its progress (getBillingChargeRun) until it ends. The API holds the run's lock, writes the log entries,
	/// checks AvaTax and runs aging; with the feature not listed the run is refused, and the program never runs it itself.</summary>
	public partial class FormRepeatChargesUpdate :FormODBase{
		private BillingRunWatcher _billingRunWatcher;

		///<summary></summary>
		public FormRepeatChargesUpdate()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRepeatChargesUpdate_Load(object sender, EventArgs e) {
			checkRunAging.Checked=PrefC.GetBool(PrefName.RepeatingChargesRunAging);//this will cause the label text to be updated
			labelProgress.Text="";
		}

		private void checkRunAging_CheckedChanged(object sender,EventArgs e) {
			labelDescription.Text=Lan.g(this,"This will add completed procedures to each account that has a repeating charge set up.   The date of the "
				+"procedure will be based on the settings in the repeating charge.")+"\r\n\r\n"
				+GetBackdatingText()+"\r\n\r\n"
				+Lan.g(this,"If the repeating charge 'Creates Claim' check box is selected, and the patient has insurance, and the procedure added "
				+"is not marked as 'Do not usually bill to Ins', then a claim will be created for the procedure. If the patient has a secondary "
				+"insurance plan, a secondary claim will be created with a hold status.");
			if(!checkRunAging.Checked) {
				labelDescription.Text=labelDescription.Text+"\r\n\r\n"+Lan.g(this,"You should run aging when you are done.");
			}
		}

		///<summary>How far back the tool posts charges. 26.1: depends on the preference that allows backdating (RepeatChargeBackdating).</summary>
		private string GetBackdatingText() {
			if(RepeatChargeBackdating.IsAllowed()) {
				return Lan.g(this,"This tool must be run at least every month for the repeating charges to be added.  The procedure will be backdated up "
					+"to one month and 20 days.");
			}
			return Lan.g(this,"Backdating is turned off in Preferences, so no procedure is dated before today.  This tool must be run on each billing "
				+"date: a billing date that has passed is skipped, and the charge is added again on the next billing date.");
		}

		private void butOK_Click(object sender,EventArgs e) {
			bool isRunAging=checkRunAging.Checked;
			string idempotencyKey=BillingChargesClient.MakeIdempotencyKey(BillingChargesClient.FeatureRepeatingCharges,isRunAging ? "aging" : "",
				DateTimeOffset.UtcNow);
			BillingChargesClient billingChargesClient=null;
			if(!BillingChargesL.TryRun(BillingChargeTool.RepeatingCharges,Lan.g(this,"Asking the OpenPMS API to run the repeating charges..."),x => {
					billingChargesClient=x;
					return x.RunRepeatingCharges(isRunAging,idempotencyKey);
				},out WorkflowBillingChargeRun workflowBillingChargeRun))
			{
				return;
			}
			butOK.Enabled=false;
			checkRunAging.Enabled=false;
			ShowRun(workflowBillingChargeRun);
			if(BillingChargeRuns.IsEnded(workflowBillingChargeRun)) {
				Ended(workflowBillingChargeRun);
				return;
			}
			_billingRunWatcher=new BillingRunWatcher(billingChargesClient,workflowBillingChargeRun.RunNum,ShowRun,Ended,ShowError);
			_billingRunWatcher.Start();
		}

		private void ShowRun(WorkflowBillingChargeRun workflowBillingChargeRun) {
			labelProgress.Text=BillingChargeRuns.GetProgressText(workflowBillingChargeRun,"repeating charges");
		}

		private void ShowError(string message) {
			labelProgress.Text=message;
		}

		///<summary>The run ended: what it added, its problems, and the billing list refreshed, as the tool did when it ran here.</summary>
		private void Ended(WorkflowBillingChargeRun workflowBillingChargeRun) {
			MessageBox.Show(this,BillingChargeRuns.GetRepeatingChargesDoneText(workflowBillingChargeRun),Text);
			Signalods.SetInvalid(InvalidType.BillingList);
			DialogResult=DialogResult.OK;
		}

		private void FormRepeatChargesUpdate_FormClosing(object sender,FormClosingEventArgs e) {
			//A run still going on goes on in the OpenPMS API; the window only stops asking about it.
			_billingRunWatcher?.Dispose();
			_billingRunWatcher=null;
		}

	}
}
