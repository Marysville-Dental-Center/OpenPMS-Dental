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
	public partial class UserControlAccountClaimSend:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>Data Paths was opened from here: the main window looks for the custom reports of the A to Z folder again.</summary>
		public bool IsDataPathsShown;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlAccountClaimSend() {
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
			textClaimIdPrefix.Focus();
			int cursorIndex=textClaimIdPrefix.SelectionStart;
			textClaimIdPrefix.Text=textClaimIdPrefix.Text.Insert(cursorIndex,frmMessageReplacements.ReplacementTextSelected);
			textClaimIdPrefix.SelectionStart=cursorIndex+frmMessageReplacements.ReplacementTextSelected.Length;
		}

		#region Methods - Event Handlers Sync

		private void textClaimIdPrefix_Validating(object sender,CancelEventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimIdPrefix);
			prefValSync.PrefVal=textClaimIdPrefix.Text;
			SyncChanged?.Invoke(this,new EventArgs());
		}

		#endregion Method - Event Handlers Sync

		private void butDataPaths_Click(object sender,EventArgs e) {
			IsDataPathsShown=true;
			SettingsWindowL.ShowDataPaths();
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillAccountClaimSend() {
			checkPpoUseUcr.Checked=PrefC.GetBool(PrefName.InsPpoAlwaysUseUcrFee);
			checkClaimMedTypeIsInstWhenInsPlanIsMedical.Checked=PrefC.GetBool(PrefName.ClaimMedTypeIsInstWhenInsPlanIsMedical);
			checkClaimFormTreatDentSaysSigOnFile.Checked=PrefC.GetBool(PrefName.ClaimFormTreatDentSaysSigOnFile);
			textInsWriteoffDescript.Text=PrefC.GetString(PrefName.InsWriteoffDescript);
			checkEclaimsMedicalProvTreatmentAsOrdering.Checked=PrefC.GetBool(PrefName.ClaimMedProvTreatmentAsOrdering);
			checkEclaimsSeparateTreatProv.Checked=PrefC.GetBool(PrefName.EclaimsSeparateTreatProv);
			checkEclaimsSubscIDUsesPatID.Checked=PrefC.GetBool(PrefName.EclaimsSubscIDUsesPatID);
			checkClaimsValidateACN.Checked=PrefC.GetBool(PrefName.ClaimsValidateACN);
			//textClaimIdPrefix.Text=PrefC.GetString(PrefName.ClaimIdPrefix);
			foreach(ClaimZeroDollarProcBehavior procBehavior in Enum.GetValues(typeof(ClaimZeroDollarProcBehavior))) {
				comboZeroDollarProcClaimBehavior.Items.Add(Lan.g(this,procBehavior.ToString()));
			}
			comboZeroDollarProcClaimBehavior.SelectedIndex=PrefC.GetInt(PrefName.ClaimZeroDollarProcBehavior);
			checkPriClaimAllowSetToHoldUntilPriReceived.Checked=PrefC.GetBool(PrefName.PriClaimAllowSetToHoldUntilPriReceived);
			checkCanadianPpoLabEst.Checked=PrefC.GetBool(PrefName.CanadaCreatePpoLabEst);
			checkClaimEditRequireNoMissingData.Checked=PrefC.GetBool(PrefName.ClaimEditRequireNoMissingData);
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				checkCanadianPpoLabEst.Visible=false;
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {
				checkEclaimsSubscIDUsesPatID.Visible=false;
			}
		}

		public bool SaveAccountClaimSend() {
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.InsPpoAlwaysUseUcrFee,checkPpoUseUcr.Checked,checkPpoUseUcr.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimFormTreatDentSaysSigOnFile,checkClaimFormTreatDentSaysSigOnFile.Checked,checkClaimFormTreatDentSaysSigOnFile.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EclaimsSeparateTreatProv,checkEclaimsSeparateTreatProv.Checked,checkEclaimsSeparateTreatProv.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EclaimsSubscIDUsesPatID,checkEclaimsSubscIDUsesPatID.Checked,checkEclaimsSubscIDUsesPatID.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimsValidateACN,checkClaimsValidateACN.Checked,checkClaimsValidateACN.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimMedTypeIsInstWhenInsPlanIsMedical,checkClaimMedTypeIsInstWhenInsPlanIsMedical.Checked,checkClaimMedTypeIsInstWhenInsPlanIsMedical.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.InsWriteoffDescript,textInsWriteoffDescript.Text,label17.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimMedProvTreatmentAsOrdering,checkEclaimsMedicalProvTreatmentAsOrdering.Checked,checkEclaimsMedicalProvTreatmentAsOrdering.Text);
			//Changed|=Prefs.UpdateString(PrefName.ClaimIdPrefix,textClaimIdPrefix.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.ClaimZeroDollarProcBehavior,comboZeroDollarProcClaimBehavior.SelectedIndex,labelCreatingClaimsZeroProcedures.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.CanadaCreatePpoLabEst,checkCanadianPpoLabEst.Checked,checkCanadianPpoLabEst.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PriClaimAllowSetToHoldUntilPriReceived,checkPriClaimAllowSetToHoldUntilPriReceived.Checked,checkPriClaimAllowSetToHoldUntilPriReceived.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimEditRequireNoMissingData,checkClaimEditRequireNoMissingData.Checked,checkClaimEditRequireNoMissingData.Text);
		}

		public void FillSynced() {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ClaimIdPrefix);
			textClaimIdPrefix.Text=prefValSync.PrefVal;
		}
		#endregion Methods - Public
	}
}
