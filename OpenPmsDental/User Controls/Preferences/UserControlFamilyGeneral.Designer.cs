
namespace OpenPmsDental {
	partial class UserControlFamilyGeneral {
		/// <summary> 
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary> 
		/// Clean up any resources being used.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose(bool disposing) {
		if(disposing && (components != null)) {
		components.Dispose();
		}
		base.Dispose(disposing);
		}

		#region Component Designer generated code

		/// <summary> 
		/// Required method for Designer support - do not modify 
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent() {
			this.butShowFeatures = new OpenPmsDental.UI.Button();
			this.labelShowFeatures = new System.Windows.Forms.Label();
			this.groupBoxHIPAA = new OpenPmsDental.UI.GroupBox();
			this.checkFamPhiAccess = new OpenPmsDental.UI.CheckBox();
			this.checkPatientSSNMasked = new OpenPmsDental.UI.CheckBox();
			this.checkPatientDOBMasked = new OpenPmsDental.UI.CheckBox();
			this.groupBoxPatientEdit = new OpenPmsDental.UI.GroupBox();
			this.checkAddressVerifyWithUSPS = new OpenPmsDental.UI.CheckBox();
			this.checkTextMsgOkStatusTreatAsNo = new OpenPmsDental.UI.CheckBox();
			this.checkDoSendOptOutText = new OpenPmsDental.UI.CheckBox();
			this.checkAutoFillPatEmail = new OpenPmsDental.UI.CheckBox();
			this.checkPreferredPronouns = new OpenPmsDental.UI.CheckBox();
			this.checkSameForFamily = new OpenPmsDental.UI.CheckBox();
			this.checkPatientPhoneUsePhonenumberTable = new OpenPmsDental.UI.CheckBox();
			this.butSyncPhNums = new OpenPmsDental.UI.Button();
			this.checkPreferredReferrals = new OpenPmsDental.UI.CheckBox();
			this.checkAllowPatsAtHQ = new OpenPmsDental.UI.CheckBox();
			this.checkSelectProv = new OpenPmsDental.UI.CheckBox();
			this.groupBoxClaimSnapshot = new OpenPmsDental.UI.GroupBox();
			this.checkClaimSnapshotEnabled = new OpenPmsDental.UI.CheckBox();
			this.labelClaimSnapshotApi = new System.Windows.Forms.Label();
			this.comboClaimSnapshotTriggerType = new OpenPmsDental.UI.ComboBox();
			this.textClaimSnapshotRunTime = new System.Windows.Forms.TextBox();
			this.label30 = new System.Windows.Forms.Label();
			this.label31 = new System.Windows.Forms.Label();
			this.groupBoxSuperFamily = new OpenPmsDental.UI.GroupBox();
			this.comboSuperFamSort = new OpenPmsDental.UI.ComboBox();
			this.labelSuperFamSort = new System.Windows.Forms.Label();
			this.checkSuperFamSync = new OpenPmsDental.UI.CheckBox();
			this.checkSuperFamAddIns = new OpenPmsDental.UI.CheckBox();
			this.checkCloneCreateSuperFamily = new OpenPmsDental.UI.CheckBox();
			this.groupBoxHIPAA.SuspendLayout();
			this.groupBoxPatientEdit.SuspendLayout();
			this.groupBoxClaimSnapshot.SuspendLayout();
			this.groupBoxSuperFamily.SuspendLayout();
			this.SuspendLayout();
			// 
			// groupBoxHIPAA
			// 
			this.groupBoxHIPAA.Controls.Add(this.checkFamPhiAccess);
			this.groupBoxHIPAA.Controls.Add(this.checkPatientSSNMasked);
			this.groupBoxHIPAA.Controls.Add(this.checkPatientDOBMasked);
			this.groupBoxHIPAA.Location = new System.Drawing.Point(8, 284);
			this.groupBoxHIPAA.Name = "groupBoxHIPAA";
			this.groupBoxHIPAA.Size = new System.Drawing.Size(478, 99);
			this.groupBoxHIPAA.TabIndex = 310;
			this.groupBoxHIPAA.Text = "HIPAA";
			// 
			// checkFamPhiAccess
			// 
			this.checkFamPhiAccess.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkFamPhiAccess.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkFamPhiAccess.Location = new System.Drawing.Point(8, 23);
			this.checkFamPhiAccess.Name = "checkFamPhiAccess";
			this.checkFamPhiAccess.Size = new System.Drawing.Size(415, 20);
			this.checkFamPhiAccess.TabIndex = 298;
			this.checkFamPhiAccess.Text = "Allow guarantor access to family health information in the Patient Portal";
			// 
			// checkPatientSSNMasked
			// 
			this.checkPatientSSNMasked.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPatientSSNMasked.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPatientSSNMasked.Location = new System.Drawing.Point(8, 47);
			this.checkPatientSSNMasked.Name = "checkPatientSSNMasked";
			this.checkPatientSSNMasked.Size = new System.Drawing.Size(228, 20);
			this.checkPatientSSNMasked.TabIndex = 303;
			this.checkPatientSSNMasked.Text = "Mask patient Social Security Numbers";
			// 
			// checkPatientDOBMasked
			// 
			this.checkPatientDOBMasked.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPatientDOBMasked.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPatientDOBMasked.Location = new System.Drawing.Point(8, 71);
			this.checkPatientDOBMasked.Name = "checkPatientDOBMasked";
			this.checkPatientDOBMasked.Size = new System.Drawing.Size(164, 20);
			this.checkPatientDOBMasked.TabIndex = 304;
			this.checkPatientDOBMasked.Text = "Mask patient date of birth";
			// 
			// groupBoxPatientEdit
			// 
			this.groupBoxPatientEdit.Controls.Add(this.checkAddressVerifyWithUSPS);
			this.groupBoxPatientEdit.Controls.Add(this.checkTextMsgOkStatusTreatAsNo);
			this.groupBoxPatientEdit.Controls.Add(this.checkDoSendOptOutText);
			this.groupBoxPatientEdit.Controls.Add(this.checkAutoFillPatEmail);
			this.groupBoxPatientEdit.Controls.Add(this.checkPreferredPronouns);
			this.groupBoxPatientEdit.Controls.Add(this.checkSameForFamily);
			this.groupBoxPatientEdit.Controls.Add(this.checkPatientPhoneUsePhonenumberTable);
			this.groupBoxPatientEdit.Controls.Add(this.butSyncPhNums);
			this.groupBoxPatientEdit.Controls.Add(this.checkPreferredReferrals);
			this.groupBoxPatientEdit.Controls.Add(this.checkAllowPatsAtHQ);
			this.groupBoxPatientEdit.Controls.Add(this.checkSelectProv);
			this.groupBoxPatientEdit.Location = new System.Drawing.Point(8, 8);
			this.groupBoxPatientEdit.Name = "groupBoxPatientEdit";
			this.groupBoxPatientEdit.Size = new System.Drawing.Size(478, 268);
			this.groupBoxPatientEdit.TabIndex = 309;
			this.groupBoxPatientEdit.Text = "Patient Edit";
			// 
			// checkAddressVerifyWithUSPS
			// 
			this.checkAddressVerifyWithUSPS.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkAddressVerifyWithUSPS.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAddressVerifyWithUSPS.Location = new System.Drawing.Point(8, 240);
			this.checkAddressVerifyWithUSPS.Name = "checkAddressVerifyWithUSPS";
			this.checkAddressVerifyWithUSPS.Size = new System.Drawing.Size(171, 20);
			this.checkAddressVerifyWithUSPS.TabIndex = 309;
			this.checkAddressVerifyWithUSPS.Text = "Verify Addresses with USPS";
			// 
			// checkTextMsgOkStatusTreatAsNo
			// 
			this.checkTextMsgOkStatusTreatAsNo.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkTextMsgOkStatusTreatAsNo.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkTextMsgOkStatusTreatAsNo.Location = new System.Drawing.Point(8, 23);
			this.checkTextMsgOkStatusTreatAsNo.Name = "checkTextMsgOkStatusTreatAsNo";
			this.checkTextMsgOkStatusTreatAsNo.Size = new System.Drawing.Size(379, 20);
			this.checkTextMsgOkStatusTreatAsNo.TabIndex = 296;
			this.checkTextMsgOkStatusTreatAsNo.Text = "Text Msg OK, assume default is \'No\' for patients with no selection";
			// 
			// checkDoSendOptOutText
			// 
			this.checkDoSendOptOutText.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkDoSendOptOutText.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkDoSendOptOutText.Location = new System.Drawing.Point(8, 47);
			this.checkDoSendOptOutText.Name = "checkDoSendOptOutText";
			this.checkDoSendOptOutText.Size = new System.Drawing.Size(458, 20);
			this.checkDoSendOptOutText.TabIndex = 310;
			this.checkDoSendOptOutText.Text = "Text the patient once to confirm it when staff change \'Text OK\' from \'Yes\' to \'No\'";
			// 
			// checkAutoFillPatEmail
			// 
			this.checkAutoFillPatEmail.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkAutoFillPatEmail.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAutoFillPatEmail.Location = new System.Drawing.Point(8, 119);
			this.checkAutoFillPatEmail.Name = "checkAutoFillPatEmail";
			this.checkAutoFillPatEmail.Size = new System.Drawing.Size(438, 20);
			this.checkAutoFillPatEmail.TabIndex = 301;
			this.checkAutoFillPatEmail.Text = "Autofill patient\'s email with the guarantor\'s when adding many new patients";
			// 
			// checkPreferredPronouns
			// 
			this.checkPreferredPronouns.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPreferredPronouns.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPreferredPronouns.Location = new System.Drawing.Point(8, 191);
			this.checkPreferredPronouns.Name = "checkPreferredPronouns";
			this.checkPreferredPronouns.Size = new System.Drawing.Size(227, 20);
			this.checkPreferredPronouns.TabIndex = 308;
			this.checkPreferredPronouns.Text = "Show Preferred Pronouns for Patients";
			// 
			// checkSameForFamily
			// 
			this.checkSameForFamily.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkSameForFamily.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkSameForFamily.Location = new System.Drawing.Point(8, 167);
			this.checkSameForFamily.Name = "checkSameForFamily";
			this.checkSameForFamily.Size = new System.Drawing.Size(458, 20);
			this.checkSameForFamily.TabIndex = 305;
			this.checkSameForFamily.Text = "In Patient Edit window, checks for \"Same for Entire Family\" default to unchecked";
			// 
			// checkPatientPhoneUsePhonenumberTable
			// 
			this.checkPatientPhoneUsePhonenumberTable.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPatientPhoneUsePhonenumberTable.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPatientPhoneUsePhonenumberTable.Location = new System.Drawing.Point(8, 215);
			this.checkPatientPhoneUsePhonenumberTable.Name = "checkPatientPhoneUsePhonenumberTable";
			this.checkPatientPhoneUsePhonenumberTable.Size = new System.Drawing.Size(385, 20);
			this.checkPatientPhoneUsePhonenumberTable.TabIndex = 306;
			this.checkPatientPhoneUsePhonenumberTable.Text = "Store patient phone numbers in a separate table for patient search";
			this.checkPatientPhoneUsePhonenumberTable.Click += new System.EventHandler(this.checkPatientPhoneUsePhoneNumberTable_Click);
			// 
			// butSyncPhNums
			// 
			this.butSyncPhNums.Location = new System.Drawing.Point(399, 215);
			this.butSyncPhNums.Name = "butSyncPhNums";
			this.butSyncPhNums.Size = new System.Drawing.Size(49, 21);
			this.butSyncPhNums.TabIndex = 307;
			this.butSyncPhNums.Text = "Sync";
			this.butSyncPhNums.Click += new System.EventHandler(this.butSyncPhNums_Click);
			// 
			// checkPreferredReferrals
			// 
			this.checkPreferredReferrals.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPreferredReferrals.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPreferredReferrals.Location = new System.Drawing.Point(8, 95);
			this.checkPreferredReferrals.Name = "checkPreferredReferrals";
			this.checkPreferredReferrals.Size = new System.Drawing.Size(381, 20);
			this.checkPreferredReferrals.TabIndex = 300;
			this.checkPreferredReferrals.Text = "In Select Referral window, only show preferred referrals by default";
			// 
			// checkAllowPatsAtHQ
			// 
			this.checkAllowPatsAtHQ.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkAllowPatsAtHQ.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAllowPatsAtHQ.Location = new System.Drawing.Point(8, 143);
			this.checkAllowPatsAtHQ.Name = "checkAllowPatsAtHQ";
			this.checkAllowPatsAtHQ.Size = new System.Drawing.Size(334, 20);
			this.checkAllowPatsAtHQ.TabIndex = 302;
			this.checkAllowPatsAtHQ.Text = "Allow new patients to be added with an unassigned clinic";
			// 
			// checkSelectProv
			// 
			this.checkSelectProv.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkSelectProv.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkSelectProv.Location = new System.Drawing.Point(8, 71);
			this.checkSelectProv.Name = "checkSelectProv";
			this.checkSelectProv.Size = new System.Drawing.Size(434, 20);
			this.checkSelectProv.TabIndex = 295;
			this.checkSelectProv.Text = "Pri Prov defaults to \'Select Provider\' in Patient Edit and Add Family windows";
			// 
			// groupBoxClaimSnapshot
			// 
			this.groupBoxClaimSnapshot.Controls.Add(this.checkClaimSnapshotEnabled);
			this.groupBoxClaimSnapshot.Controls.Add(this.labelClaimSnapshotApi);
			this.groupBoxClaimSnapshot.Controls.Add(this.comboClaimSnapshotTriggerType);
			this.groupBoxClaimSnapshot.Controls.Add(this.textClaimSnapshotRunTime);
			this.groupBoxClaimSnapshot.Controls.Add(this.label30);
			this.groupBoxClaimSnapshot.Controls.Add(this.label31);
			this.groupBoxClaimSnapshot.Location = new System.Drawing.Point(8, 525);
			this.groupBoxClaimSnapshot.Name = "groupBoxClaimSnapshot";
			this.groupBoxClaimSnapshot.Size = new System.Drawing.Size(478, 141);
			this.groupBoxClaimSnapshot.TabIndex = 284;
			this.groupBoxClaimSnapshot.Text = "Claim Snapshot";
			// 
			// checkClaimSnapshotEnabled
			// 
			this.checkClaimSnapshotEnabled.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkClaimSnapshotEnabled.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimSnapshotEnabled.Location = new System.Drawing.Point(24, 23);
			this.checkClaimSnapshotEnabled.Name = "checkClaimSnapshotEnabled";
			this.checkClaimSnapshotEnabled.Size = new System.Drawing.Size(178, 20);
			this.checkClaimSnapshotEnabled.TabIndex = 220;
			this.checkClaimSnapshotEnabled.Text = "Claim Snapshot Enabled";
			this.checkClaimSnapshotEnabled.Click += new System.EventHandler(this.checkClaimSnapshotEnabled_Click);
			// 
			// labelClaimSnapshotApi
			// 
			this.labelClaimSnapshotApi.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelClaimSnapshotApi.Location = new System.Drawing.Point(24, 101);
			this.labelClaimSnapshotApi.Name = "labelClaimSnapshotApi";
			this.labelClaimSnapshotApi.Size = new System.Drawing.Size(446, 32);
			this.labelClaimSnapshotApi.TabIndex = 225;
			this.labelClaimSnapshotApi.Text = "A snapshot is taken when a claim is created; the run time is not used.";
			// 
			// comboClaimSnapshotTriggerType
			// 
			this.comboClaimSnapshotTriggerType.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.comboClaimSnapshotTriggerType.Location = new System.Drawing.Point(192, 47);
			this.comboClaimSnapshotTriggerType.Name = "comboClaimSnapshotTriggerType";
			this.comboClaimSnapshotTriggerType.Size = new System.Drawing.Size(278, 23);
			this.comboClaimSnapshotTriggerType.TabIndex = 221;
			this.comboClaimSnapshotTriggerType.SelectionChangeCommitted += new System.EventHandler(this.comboClaimSnapshotTriggerType_ChangeCommitted);
			// 
			// textClaimSnapshotRunTime
			// 
			this.textClaimSnapshotRunTime.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.textClaimSnapshotRunTime.Location = new System.Drawing.Point(192, 74);
			this.textClaimSnapshotRunTime.Name = "textClaimSnapshotRunTime";
			this.textClaimSnapshotRunTime.Size = new System.Drawing.Size(112, 23);
			this.textClaimSnapshotRunTime.TabIndex = 222;
			this.textClaimSnapshotRunTime.Validating += new System.ComponentModel.CancelEventHandler(this.textClaimSnapShotRunTime_Validating);
			// 
			// label30
			// 
			this.label30.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label30.Location = new System.Drawing.Point(24, 74);
			this.label30.Name = "label30";
			this.label30.Size = new System.Drawing.Size(162, 23);
			this.label30.TabIndex = 223;
			this.label30.Text = "Service Run Time";
			this.label30.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// label31
			// 
			this.label31.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label31.Location = new System.Drawing.Point(24, 47);
			this.label31.Name = "label31";
			this.label31.Size = new System.Drawing.Size(162, 23);
			this.label31.TabIndex = 224;
			this.label31.Text = "Claim Snapshot Trigger";
			this.label31.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// groupBoxSuperFamily
			// 
			this.groupBoxSuperFamily.Controls.Add(this.comboSuperFamSort);
			this.groupBoxSuperFamily.Controls.Add(this.labelSuperFamSort);
			this.groupBoxSuperFamily.Controls.Add(this.checkSuperFamSync);
			this.groupBoxSuperFamily.Controls.Add(this.checkSuperFamAddIns);
			this.groupBoxSuperFamily.Controls.Add(this.checkCloneCreateSuperFamily);
			this.groupBoxSuperFamily.Location = new System.Drawing.Point(8, 391);
			this.groupBoxSuperFamily.Name = "groupBoxSuperFamily";
			this.groupBoxSuperFamily.Size = new System.Drawing.Size(478, 126);
			this.groupBoxSuperFamily.TabIndex = 283;
			this.groupBoxSuperFamily.Text = "Super Family";
			// 
			// comboSuperFamSort
			// 
			this.comboSuperFamSort.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.comboSuperFamSort.Location = new System.Drawing.Point(192, 23);
			this.comboSuperFamSort.Name = "comboSuperFamSort";
			this.comboSuperFamSort.Size = new System.Drawing.Size(278, 23);
			this.comboSuperFamSort.TabIndex = 217;
			// 
			// labelSuperFamSort
			// 
			this.labelSuperFamSort.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelSuperFamSort.Location = new System.Drawing.Point(24, 23);
			this.labelSuperFamSort.Name = "labelSuperFamSort";
			this.labelSuperFamSort.Size = new System.Drawing.Size(162, 23);
			this.labelSuperFamSort.TabIndex = 218;
			this.labelSuperFamSort.Text = "Super family sorting strategy";
			this.labelSuperFamSort.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkSuperFamSync
			// 
			this.checkSuperFamSync.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkSuperFamSync.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkSuperFamSync.Location = new System.Drawing.Point(8, 50);
			this.checkSuperFamSync.Name = "checkSuperFamSync";
			this.checkSuperFamSync.Size = new System.Drawing.Size(361, 20);
			this.checkSuperFamSync.TabIndex = 219;
			this.checkSuperFamSync.Text = "Allow syncing patient information to all super family members";
			// 
			// checkSuperFamAddIns
			// 
			this.checkSuperFamAddIns.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkSuperFamAddIns.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkSuperFamAddIns.Location = new System.Drawing.Point(8, 74);
			this.checkSuperFamAddIns.Name = "checkSuperFamAddIns";
			this.checkSuperFamAddIns.Size = new System.Drawing.Size(431, 20);
			this.checkSuperFamAddIns.TabIndex = 221;
			this.checkSuperFamAddIns.Text = "Copy super guarantor\'s primary insurance to all new super family members";
			// 
			// checkCloneCreateSuperFamily
			// 
			this.checkCloneCreateSuperFamily.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkCloneCreateSuperFamily.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkCloneCreateSuperFamily.Location = new System.Drawing.Point(8, 98);
			this.checkCloneCreateSuperFamily.Name = "checkCloneCreateSuperFamily";
			this.checkCloneCreateSuperFamily.Size = new System.Drawing.Size(354, 20);
			this.checkCloneCreateSuperFamily.TabIndex = 227;
			this.checkCloneCreateSuperFamily.Text = "New patient clones use super family instead of regular family";
			this.checkCloneCreateSuperFamily.Click += new System.EventHandler(this.checkCloneCreateSuperFamily_Click);
			// 
			// labelShowFeatures
			// 
			this.labelShowFeatures.Location = new System.Drawing.Point(24, 674);
			this.labelShowFeatures.Name = "labelShowFeatures";
			this.labelShowFeatures.Size = new System.Drawing.Size(226, 23);
			this.labelShowFeatures.TabIndex = 311;
			this.labelShowFeatures.Text = "Google Maps in Edit Patient";
			this.labelShowFeatures.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butShowFeatures
			// 
			this.butShowFeatures.Location = new System.Drawing.Point(256, 674);
			this.butShowFeatures.Name = "butShowFeatures";
			this.butShowFeatures.Size = new System.Drawing.Size(120, 23);
			this.butShowFeatures.TabIndex = 312;
			this.butShowFeatures.Text = "Show Features";
			this.butShowFeatures.Click += new System.EventHandler(this.butShowFeatures_Click);
			// 
			// UserControlFamilyGeneral
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.butShowFeatures);
			this.Controls.Add(this.labelShowFeatures);
			this.Controls.Add(this.groupBoxHIPAA);
			this.Controls.Add(this.groupBoxPatientEdit);
			this.Controls.Add(this.groupBoxClaimSnapshot);
			this.Controls.Add(this.groupBoxSuperFamily);
			this.Name = "UserControlFamilyGeneral";
			this.Size = new System.Drawing.Size(494, 705);
			this.groupBoxHIPAA.ResumeLayout(false);
			this.groupBoxPatientEdit.ResumeLayout(false);
			this.groupBoxClaimSnapshot.ResumeLayout(false);
			this.groupBoxClaimSnapshot.PerformLayout();
			this.groupBoxSuperFamily.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion
		private UI.GroupBox groupBoxClaimSnapshot;
		private UI.CheckBox checkClaimSnapshotEnabled;
		private System.Windows.Forms.Label labelClaimSnapshotApi;
		private UI.ComboBox comboClaimSnapshotTriggerType;
		private System.Windows.Forms.TextBox textClaimSnapshotRunTime;
		private System.Windows.Forms.Label label30;
		private System.Windows.Forms.Label label31;
		private UI.GroupBox groupBoxSuperFamily;
		private UI.ComboBox comboSuperFamSort;
		private System.Windows.Forms.Label labelSuperFamSort;
		private OpenPmsDental.UI.CheckBox checkSuperFamSync;
		private OpenPmsDental.UI.CheckBox checkSuperFamAddIns;
		private OpenPmsDental.UI.CheckBox checkCloneCreateSuperFamily;
		private UI.Button butSyncPhNums;
		private OpenPmsDental.UI.CheckBox checkPatientPhoneUsePhonenumberTable;
		private OpenPmsDental.UI.CheckBox checkSameForFamily;
		private OpenPmsDental.UI.CheckBox checkPatientDOBMasked;
		private OpenPmsDental.UI.CheckBox checkPatientSSNMasked;
		private OpenPmsDental.UI.CheckBox checkAllowPatsAtHQ;
		private OpenPmsDental.UI.CheckBox checkAutoFillPatEmail;
		private OpenPmsDental.UI.CheckBox checkPreferredReferrals;
		private OpenPmsDental.UI.CheckBox checkTextMsgOkStatusTreatAsNo;
		private OpenPmsDental.UI.CheckBox checkFamPhiAccess;
		private OpenPmsDental.UI.CheckBox checkSelectProv;
		private OpenPmsDental.UI.CheckBox checkPreferredPronouns;
		private UI.GroupBox groupBoxPatientEdit;
		private UI.GroupBox groupBoxHIPAA;
		private UI.CheckBox checkAddressVerifyWithUSPS;
		private UI.CheckBox checkDoSendOptOutText;
		private System.Windows.Forms.Label labelShowFeatures;
		private UI.Button butShowFeatures;
	}
}
