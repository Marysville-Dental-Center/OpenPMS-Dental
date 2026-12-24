using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlAccountClaimReceive:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlAccountClaimReceive() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

		#region Methods - Event Handlers
		private void butReplacements_Click(object sender,EventArgs e) {
			List<MessageReplaceType> listMessageReplaceTypes=new List<MessageReplaceType>();
			listMessageReplaceTypes.Add(MessageReplaceType.Patient);
			FrmMessageReplacements frmMessageReplacements=new FrmMessageReplacements(listMessageReplaceTypes);
			frmMessageReplacements.IsSelectionMode=true;
			frmMessageReplacements.ShowDialog();
			if(frmMessageReplacements.IsDialogCancel) {
				return;
			}
		}

		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillAccountClaimReceive() {
			checkProviderIncomeShows.Checked=PrefC.GetBool(PrefName.ProviderIncomeTransferShows);
			checkAllowProcAdjFromClaim.Checked=PrefC.GetBool(PrefName.AllowProcAdjFromClaim);
			comboClaimCredit.Items.AddList(Enum.GetNames(typeof(ClaimProcCreditsGreaterThanProcFee)));
			comboClaimCredit.SelectedIndex=PrefC.GetInt(PrefName.ClaimProcAllowCreditsGreaterThanProcFee);
			//textClaimIdPrefix.Text=PrefC.GetString(PrefName.ClaimIdPrefix);
			checkClaimTrackingExcludeNone.Checked=PrefC.GetBool(PrefName.ClaimTrackingStatusExcludesNone);
			checkInsPayNoWriteoffMoreThanProc.Checked=PrefC.GetBool(PrefName.InsPayNoWriteoffMoreThanProc);
			checkNoInitialPrimaryInsMoreThanProc.Checked=PrefC.GetBool(PrefName.InsPayNoInitialPrimaryMoreThanProc);
			checkPromptForSecondaryClaim.Checked=PrefC.GetBool(PrefName.PromptForSecondaryClaim);
			checkInsEstRecalcReceived.Checked=PrefC.GetBool(PrefName.InsEstRecalcReceived);
			checkShowClaimPayTracking.Checked=PrefC.GetBool(PrefName.ClaimEditShowPayTracking);
			checkShowClaimPatResp.Checked=PrefC.GetBool(PrefName.ClaimEditShowPatResponsibility);
			checkClaimPrimaryRecievedForceSecondaryStatus.Checked=PrefC.GetBool(PrefName.ClaimPrimaryRecievedForceSecondaryStatus);
			checkInsAutoReceiveNoAssign.Checked=PrefC.GetBool(PrefName.InsAutoReceiveNoAssign);
			checkClaimPaymentPickStatementType.Checked=PrefC.GetBool(PrefName.ClaimPaymentPickStatementType);
			checkClaimFinalizeWarning.Checked=PrefC.GetBool(PrefName.ClaimFinalizeWarning);
			checkClaimPrimaryReceivedRecalcSecondary.Checked=PrefC.GetBool(PrefName.ClaimPrimaryReceivedRecalcSecondary);
			checkClaimMedReceivedPromptForPrimaryClaim.Checked=PrefC.GetBool(PrefName.ClaimMedReceivedPromptForPrimaryClaim);
			checkClaimMedReceivedForcePrimaryStatus.Checked=PrefC.GetBool(PrefName.ClaimMedReceivedForcePrimaryStatus);
			//Open Dental 25.2 (B-CLAIM): kept in a fork-owned preference row until Open Dental's name is confirmed (see ClaimAttaches).
			checkClaimMedReceivedPromptForMedicalEob.Checked=ClaimAttaches.IsMedicalEobPromptEnabled();
			//ODOPTS: Open Dental's ClaimUpdateFeeForSecondary, read by name (off when the row is missing).
			checkClaimUpdateFeeForSecondary.Checked=ClaimFeeForSecondary.IsEnabled();
			//FB-2d-1 part C: the program's own setting (forksetting), 5 minutes by default.
			textClaimEditLockMinutes.Value=ClaimEditLocks.GetFreeMinutes();
		}

		public bool SaveAccountClaimReceive() {
			if(!textClaimEditLockMinutes.IsValid()) {
				MsgBox.Show(this,"Edit Claim: the minutes must be a whole number from 1 to 60.");
				return false;
			}
			WritePrefs();
			return true;
		}

		private bool SaveClaimUpdateFeeForSecondary() {
			bool isUpdateFeeForSecondaryOld=ClaimFeeForSecondary.IsEnabled();
			if(!ClaimFeeForSecondary.SetEnabled(checkClaimUpdateFeeForSecondary.Checked)) {
				return false;
			}
			OdOptions.LogChange(EnumPermType.Setup,ClaimFeeForSecondary.LABEL,ClaimFeeForSecondary.PREF_NAME,OdOptions.GetOnOff(isUpdateFeeForSecondaryOld),
				OdOptions.GetOnOff(checkClaimUpdateFeeForSecondary.Checked));
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.ProviderIncomeTransferShows,checkProviderIncomeShows.Checked,checkProviderIncomeShows.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AllowProcAdjFromClaim,checkAllowProcAdjFromClaim.Checked,checkAllowProcAdjFromClaim.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.ClaimProcAllowCreditsGreaterThanProcFee,comboClaimCredit.SelectedIndex,labelClaimCredit.Text);
			//Changed|=Prefs.UpdateString(PrefName.ClaimIdPrefix,textClaimIdPrefix.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimTrackingStatusExcludesNone,checkClaimTrackingExcludeNone.Checked,checkClaimTrackingExcludeNone.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsPayNoWriteoffMoreThanProc,checkInsPayNoWriteoffMoreThanProc.Checked,checkInsPayNoWriteoffMoreThanProc.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsPayNoInitialPrimaryMoreThanProc,checkNoInitialPrimaryInsMoreThanProc.Checked,checkNoInitialPrimaryInsMoreThanProc.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PromptForSecondaryClaim,checkPromptForSecondaryClaim.Checked,checkPromptForSecondaryClaim.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsEstRecalcReceived,checkInsEstRecalcReceived.Checked,checkInsEstRecalcReceived.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimEditShowPayTracking,checkShowClaimPayTracking.Checked,checkShowClaimPayTracking.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimEditShowPatResponsibility,checkShowClaimPatResp.Checked,checkShowClaimPatResp.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimPrimaryRecievedForceSecondaryStatus,checkClaimPrimaryRecievedForceSecondaryStatus.Checked,checkClaimPrimaryRecievedForceSecondaryStatus.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsAutoReceiveNoAssign,checkInsAutoReceiveNoAssign.Checked,checkInsAutoReceiveNoAssign.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimPaymentPickStatementType,checkClaimPaymentPickStatementType.Checked,checkClaimPaymentPickStatementType.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimFinalizeWarning,checkClaimFinalizeWarning.Checked,checkClaimFinalizeWarning.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimPrimaryReceivedRecalcSecondary,checkClaimPrimaryReceivedRecalcSecondary.Checked,checkClaimPrimaryReceivedRecalcSecondary.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimMedReceivedPromptForPrimaryClaim,checkClaimMedReceivedPromptForPrimaryClaim.Checked,checkClaimMedReceivedPromptForPrimaryClaim.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimMedReceivedForcePrimaryStatus,checkClaimMedReceivedForcePrimaryStatus.Checked,checkClaimMedReceivedForcePrimaryStatus.Text);
			Changed|=EditedPrefs.Save(ClaimAttaches.PREF_NAME_MEDICAL_EOB_PROMPT,POut.Bool(checkClaimMedReceivedPromptForMedicalEob.Checked),
				() => POut.Bool(ClaimAttaches.IsMedicalEobPromptEnabled()),
				() => ClaimAttaches.SetMedicalEobPromptEnabled(checkClaimMedReceivedPromptForMedicalEob.Checked),checkClaimMedReceivedPromptForMedicalEob.Text);
			Changed|=EditedPrefs.Save(ClaimFeeForSecondary.PREF_NAME,POut.Bool(checkClaimUpdateFeeForSecondary.Checked),
				() => POut.Bool(ClaimFeeForSecondary.IsEnabled()),SaveClaimUpdateFeeForSecondary,checkClaimUpdateFeeForSecondary.Text);
			//FB-2d-1 part C; ForkSettings.Save logs it
			Changed|=EditedPrefs.Save(ClaimEditLocks.KEY_FREE_MINUTES,POut.Int(textClaimEditLockMinutes.Value),() => POut.Int(ClaimEditLocks.GetFreeMinutes()),
				() => ClaimEditLocks.SaveFreeMinutes(textClaimEditLockMinutes.Value),labelClaimEditLockMinutes.Text);
		}
		#endregion Methods - Public
	}
}
