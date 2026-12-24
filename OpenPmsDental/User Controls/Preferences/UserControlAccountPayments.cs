using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlAccountPayments:UserControl,IPrefsPage {

		#region Fields - Private
		private string _payPlanTermsAndConditions;
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlAccountPayments() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers
		private void butPayPlanTermsAndConditions_Click(object sender,EventArgs e) {
			using FormMessageReplacementTextEdit formMessageReplacementTextEdit=new FormMessageReplacementTextEdit();
			formMessageReplacementTextEdit.TextEditorText=_payPlanTermsAndConditions;
			if(formMessageReplacementTextEdit.ShowDialog()!=DialogResult.OK) {
				return;
			}
			_payPlanTermsAndConditions=formMessageReplacementTextEdit.TextEditorText;
		}

		private void comboPayPlansVersion_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboPayPlansVersion.SelectedIndex==(int)PayPlanVersions.AgeCreditsAndDebits-1) {//Minus 1 because the enum starts at 1.
				checkHideDueNow.Visible=true;
			}
			else {
				checkHideDueNow.Visible=false;
			}
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PayPlansVersion);
			prefValSync.PrefVal=POut.Int(comboPayPlansVersion.SelectedIndex+1);//PrefVal is the enum which starts at 1 so add 1 to SelectedIndex to get Enum
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#region Methods - Event Handlers Sync
		private void comboPaymentClinicSetting_ChangeCommitted(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PaymentClinicSetting);
			prefValSync.PrefVal=POut.Int(comboPaymentClinicSetting.SelectedIndex);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void checkPaymentsPromptForPayType_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PaymentsPromptForPayType);
			prefValSync.PrefVal=POut.Bool(checkPaymentsPromptForPayType.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#endregion Methods - Event Handlers Sync

		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillAccountPayments() {
			checkStoreCCTokens.Checked=PrefC.GetBool(PrefName.StoreCCtokens);
			foreach(PayClinicSetting prompt in Enum.GetValues(typeof(PayClinicSetting))) {
				comboPaymentClinicSetting.Items.Add(Lan.g(this,prompt.GetDescription()));
			}
			//comboPaymentClinicSetting.SelectedIndex=PrefC.GetInt(PrefName.PaymentClinicSetting);
			//checkPaymentsPromptForPayType.Checked=PrefC.GetBool(PrefName.PaymentsPromptForPayType);
			comboUnallocatedSplits.Items.AddDefs(Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true));
			comboUnallocatedSplits.SetSelectedDefNum(PrefC.GetLong(PrefName.PrepaymentUnearnedType));
			checkAllowEmailCCReceipt.Checked=PrefC.GetBool(PrefName.AllowEmailCCReceipt);
			checkIncTxfrTreatNegProdAsIncome.Checked=PrefC.GetBool(PrefName.IncomeTransfersTreatNegativeProductionAsIncome);
			checkIncomeTransfersLimitToPatPayments.Checked=PrefC.GetBool(PrefName.IncomeTransfersLimitToPatPayments);
			checkPaymentCompletedDisableMerchantButtons.Checked=PrefC.GetBool(PrefName.PaymentsCompletedDisableMerchantButtons);
			checkAllowPrepayProvider.Checked=PrefC.GetBool(PrefName.AllowPrepayProvider);
			comboDppUnearnedType.Items.AddDefs(Defs.GetHiddenUnearnedDefs(true));
			comboDppUnearnedType.SetSelectedDefNum(PrefC.GetLong(PrefName.DynamicPayPlanPrepaymentUnearnedType));
			//Hidden until patients can sign a payment plan on a tablet or in the portal (settings-made-to-work.md, section 3): nothing reads it. Its stored value stays.
			checkPayPlanSaveSignedPdf.Checked=PrefC.GetBool(PrefName.PayPlanSaveSignedToPdf);
			checkHideDueNow.Checked=PrefC.GetBool(PrefName.PayPlanHideDueNow);//shown and saved with one of the plan versions only (FillSynced)
			checkPayPlansExcludePastActivity.Checked=PrefC.GetBool(PrefName.PayPlansExcludePastActivity);
			checkPayPlansUseSheets.Checked=PrefC.GetBool(PrefName.PayPlansUseSheets);
			checkPayPlanRequireLockForAPR.Checked=PrefC.GetBool(PrefName.PayPlanRequireLockForAPR);
			foreach(PayPlanVersions version in Enum.GetValues(typeof(PayPlanVersions))) {
				comboPayPlansVersion.Items.Add(Lan.g("enumPayPlanVersions",version.GetDescription()));
			}
			//comboPayPlansVersion.SelectedIndex=PrefC.GetInt(PrefName.PayPlansVersion) - 1;
			//if(comboPayPlansVersion.SelectedIndex==(int)PayPlanVersions.AgeCreditsAndDebits-1) {//Minus 1 because the enum starts at 1.
			//	checkHideDueNow.Visible=true;
			//	checkHideDueNow.Checked=PrefC.GetBool(PrefName.PayPlanHideDueNow);
			//} 
			//else {
			//	checkHideDueNow.Visible=false;
			//	checkHideDueNow.Checked=false;
			//}
			textDynamicPayPlan.Text=PrefC.GetDateT(PrefName.DynamicPayPlanRunTime).TimeOfDay.ToShortTimeString();
			//OS-BILLING: the OpenPMS API issues the dynamic payment plans' charges at this time once it lists them (it reads this preference).
			if(BillingChargesL.IsServedHere(OpenPmsDentalBusiness.Api.Workflow.BillingChargeTool.PayPlanCharges)) {
				label59.Text=Lan.g(this,"Pay Plan run time (OpenPMS API)");
			}
			_payPlanTermsAndConditions=PrefC.GetString(PrefName.PayPlanTermsAndConditions);
			checkShowAllocateUnearnedPaymentPrompt.Checked=PrefC.GetBool(PrefName.ShowAllocateUnearnedPaymentPrompt);
			checkOnlinePaymentsMarkAsProcessed.Checked=PrefC.GetBool(PrefName.OnlinePaymentsMarkAsProcessed);
			checkPayPlanItemDateShowProc.Checked=PrefC.GetBool(PrefName.PayPlanItemDateShowProc);
		}

		public bool SaveAccountPayments() {
			if(string.IsNullOrWhiteSpace(textDynamicPayPlan.Text) || !textDynamicPayPlan.IsValid()) {
				MsgBox.Show(this,"Payment plan time must be a valid time.");
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.PayPlansUseSheets,checkPayPlansUseSheets.Checked,checkPayPlansUseSheets.Text);
			//(synced) Changed|=Prefs.UpdateInt(PrefName.PayPlansVersion,comboPayPlansVersion.SelectedIndex+1);
			Changed|=EditedPrefs.UpdateBool(PrefName.PayPlansExcludePastActivity,checkPayPlansExcludePastActivity.Checked,checkPayPlansExcludePastActivity.Text);
			if(EditedPrefs.IsRecording || checkHideDueNow.Visible) {
				Changed|=EditedPrefs.UpdateBool(PrefName.PayPlanHideDueNow,checkHideDueNow.Checked,checkHideDueNow.Text);
			}
			Changed|=EditedPrefs.UpdateTime(PrefName.DynamicPayPlanRunTime,PIn.DateT(textDynamicPayPlan.Text),label59.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.DynamicPayPlanPrepaymentUnearnedType,comboDppUnearnedType.GetSelectedDefNum(),label39.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PayPlanSaveSignedToPdf,checkPayPlanSaveSignedPdf.Checked,checkPayPlanSaveSignedPdf.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.PayPlanTermsAndConditions,_payPlanTermsAndConditions,butPayPlanTermsAndConditions.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.StoreCCtokens,checkStoreCCTokens.Checked,checkStoreCCTokens.Text);
			//(synced) Changed|=Prefs.UpdateInt(PrefName.PaymentClinicSetting,comboPaymentClinicSetting.SelectedIndex);
			//(synced) Changed|=Prefs.UpdateBool(PrefName.PaymentsPromptForPayType,checkPaymentsPromptForPayType.Checked);
			Changed|=EditedPrefs.UpdateBool(PrefName.AllowEmailCCReceipt,checkAllowEmailCCReceipt.Checked,checkAllowEmailCCReceipt.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.IncomeTransfersTreatNegativeProductionAsIncome,checkIncTxfrTreatNegProdAsIncome.Checked,checkIncTxfrTreatNegProdAsIncome.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.IncomeTransfersLimitToPatPayments,checkIncomeTransfersLimitToPatPayments.Checked,
				checkIncomeTransfersLimitToPatPayments.Text,() => LogChange(
					"'Limit manual income transfers to the amount of patient payments' changed to "+(checkIncomeTransfersLimitToPatPayments.Checked ? "on" : "off")+"."));
			Changed|=EditedPrefs.UpdateBool(PrefName.PaymentsCompletedDisableMerchantButtons,checkPaymentCompletedDisableMerchantButtons.Checked,checkPaymentCompletedDisableMerchantButtons.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AllowPrepayProvider,checkAllowPrepayProvider.Checked,checkAllowPrepayProvider.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ShowAllocateUnearnedPaymentPrompt,checkShowAllocateUnearnedPaymentPrompt.Checked,checkShowAllocateUnearnedPaymentPrompt.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.OnlinePaymentsMarkAsProcessed,checkOnlinePaymentsMarkAsProcessed.Checked,checkOnlinePaymentsMarkAsProcessed.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PayPlanRequireLockForAPR,checkPayPlanRequireLockForAPR.Checked,checkPayPlanRequireLockForAPR.Text);
			if(comboUnallocatedSplits.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateLong(PrefName.PrepaymentUnearnedType,comboUnallocatedSplits.GetSelectedDefNum(),label28.Text);
			}
			Changed|=EditedPrefs.UpdateBool(PrefName.PayPlanItemDateShowProc,checkPayPlanItemDateShowProc.Checked,checkPayPlanItemDateShowProc.Text);
		}

		public void FillSynced(){
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PaymentClinicSetting);
			comboPaymentClinicSetting.SelectedIndex=PIn.Int(prefValSync.PrefVal);
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PaymentsPromptForPayType);
			checkPaymentsPromptForPayType.Checked=PIn.Bool(prefValSync.PrefVal);
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PayPlansVersion);
			comboPayPlansVersion.SelectedIndex=PIn.Int(prefValSync.PrefVal)-1;//PrefVal is the enum which starts at 1 so subtract 1 for SelectedIndex
			//25.1: the charge logic is no longer a choice. The combo stays hidden; a legacy mode shows as a read-only line, the default shows nothing.
			comboPayPlansVersion.Visible=false;
			label27.Text=PayPlanChargeLogic.GetReadOnlyText(PIn.Int(prefValSync.PrefVal));
			label27.Visible=PayPlanChargeLogic.IsLegacyMode(PIn.Int(prefValSync.PrefVal));
			//The line of an old charge logic and the box share one row: the box is only for the logic of today, so one of the two shows.
			if(comboPayPlansVersion.SelectedIndex==(int)PayPlanVersions.AgeCreditsAndDebits-1) {//Minus 1 because the enum starts at 1.
				checkHideDueNow.Visible=true;
			} 
			else {
				checkHideDueNow.Visible=false;
			}
		}
		#endregion Methods - Public

		///<summary>MA-ROUTE-PREFS: the OpenPMS API writes the line of a setting it saves.</summary>
		private static void LogChange(string logText) {
			if(!PrefsL.IsOn()) {
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,logText);
			}
		}
	}
}
