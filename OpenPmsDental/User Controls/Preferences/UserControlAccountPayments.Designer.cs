
namespace OpenPmsDental {
	partial class UserControlAccountPayments {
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
			this.butAllocations = new OpenPmsDental.UI.Button();
			this.labelAllocations = new System.Windows.Forms.Label();
			this.groupBoxPayPlans = new OpenPmsDental.UI.GroupBox();
			this.checkPayPlanRequireLockForAPR = new OpenPmsDental.UI.CheckBox();
			this.checkPayPlansExcludePastActivity = new OpenPmsDental.UI.CheckBox();
			this.labelTermsAndConditions = new System.Windows.Forms.Label();
			this.butPayPlanTermsAndConditions = new OpenPmsDental.UI.Button();
			this.checkPayPlansUseSheets = new OpenPmsDental.UI.CheckBox();
			this.checkPayPlanSaveSignedPdf = new OpenPmsDental.UI.CheckBox();
			this.label39 = new System.Windows.Forms.Label();
			this.comboPayPlansVersion = new OpenPmsDental.UI.ComboBox();
			this.comboDppUnearnedType = new OpenPmsDental.UI.ComboBox();
			this.checkHideDueNow = new OpenPmsDental.UI.CheckBox();
			this.label59 = new System.Windows.Forms.Label();
			this.label27 = new System.Windows.Forms.Label();
			this.textDynamicPayPlan = new OpenPmsDental.ValidTime();
			this.groupBoxPayments = new OpenPmsDental.UI.GroupBox();
			this.checkOnlinePaymentsMarkAsProcessed = new OpenPmsDental.UI.CheckBox();
			this.checkStoreCCTokens = new OpenPmsDental.UI.CheckBox();
			this.checkPaymentCompletedDisableMerchantButtons = new OpenPmsDental.UI.CheckBox();
			this.comboPaymentClinicSetting = new OpenPmsDental.UI.ComboBox();
			this.label38 = new System.Windows.Forms.Label();
			this.checkAllowEmailCCReceipt = new OpenPmsDental.UI.CheckBox();
			this.checkPaymentsPromptForPayType = new OpenPmsDental.UI.CheckBox();
			this.checkPayPlanItemDateShowProc = new OpenPmsDental.UI.CheckBox();
			this.groupBoxPayPlans.SuspendLayout();
			this.groupBoxPayments.SuspendLayout();
			this.SuspendLayout();
			// 
			// groupBoxPayPlans
			// 
			this.groupBoxPayPlans.Controls.Add(this.checkPayPlanItemDateShowProc);
			this.groupBoxPayPlans.Controls.Add(this.checkPayPlanRequireLockForAPR);
			this.groupBoxPayPlans.Controls.Add(this.comboPayPlansVersion);
			this.groupBoxPayPlans.Controls.Add(this.comboDppUnearnedType);
			this.groupBoxPayPlans.Controls.Add(this.textDynamicPayPlan);
			this.groupBoxPayPlans.Controls.Add(this.checkPayPlansExcludePastActivity);
			this.groupBoxPayPlans.Controls.Add(this.labelTermsAndConditions);
			this.groupBoxPayPlans.Controls.Add(this.butPayPlanTermsAndConditions);
			this.groupBoxPayPlans.Controls.Add(this.checkPayPlansUseSheets);
			this.groupBoxPayPlans.Controls.Add(this.checkPayPlanSaveSignedPdf);
			this.groupBoxPayPlans.Controls.Add(this.label39);
			this.groupBoxPayPlans.Controls.Add(this.checkHideDueNow);
			this.groupBoxPayPlans.Controls.Add(this.label59);
			this.groupBoxPayPlans.Controls.Add(this.label27);
			this.groupBoxPayPlans.Location = new System.Drawing.Point(8, 190);
			this.groupBoxPayPlans.Name = "groupBoxPayPlans";
			this.groupBoxPayPlans.Size = new System.Drawing.Size(478, 228);
			this.groupBoxPayPlans.TabIndex = 322;
			this.groupBoxPayPlans.Text = "Pay Plans";
			// 
			// checkPayPlanRequireLockForAPR
			// 
			this.checkPayPlanRequireLockForAPR.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPayPlanRequireLockForAPR.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPayPlanRequireLockForAPR.Location = new System.Drawing.Point(8, 176);
			this.checkPayPlanRequireLockForAPR.Name = "checkPayPlanRequireLockForAPR";
			this.checkPayPlanRequireLockForAPR.Size = new System.Drawing.Size(424, 20);
			this.checkPayPlanRequireLockForAPR.TabIndex = 322;
			this.checkPayPlanRequireLockForAPR.Text = "Require permanent lock to save a Payment Plan if there is an APR entered";
			// checkPayPlansExcludePastActivity
			// 
			this.checkPayPlansExcludePastActivity.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPayPlansExcludePastActivity.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPayPlansExcludePastActivity.Location = new System.Drawing.Point(8, 23);
			this.checkPayPlansExcludePastActivity.Name = "checkPayPlansExcludePastActivity";
			this.checkPayPlansExcludePastActivity.Size = new System.Drawing.Size(273, 20);
			this.checkPayPlansExcludePastActivity.TabIndex = 310;
			this.checkPayPlansExcludePastActivity.Text = "Payment Plans exclude past activity by default";
			// 
			// labelTermsAndConditions
			// 
			this.labelTermsAndConditions.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelTermsAndConditions.Location = new System.Drawing.Point(24, 149);
			this.labelTermsAndConditions.Name = "labelTermsAndConditions";
			this.labelTermsAndConditions.Size = new System.Drawing.Size(218, 23);
			this.labelTermsAndConditions.TabIndex = 321;
			this.labelTermsAndConditions.Text = "Payment Plan Terms and Conditions";
			this.labelTermsAndConditions.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butPayPlanTermsAndConditions
			// 
			this.butPayPlanTermsAndConditions.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butPayPlanTermsAndConditions.Location = new System.Drawing.Point(248, 149);
			this.butPayPlanTermsAndConditions.Name = "butPayPlanTermsAndConditions";
			this.butPayPlanTermsAndConditions.Size = new System.Drawing.Size(68, 23);
			this.butPayPlanTermsAndConditions.TabIndex = 317;
			this.butPayPlanTermsAndConditions.Text = "Edit";
			this.butPayPlanTermsAndConditions.Click += new System.EventHandler(this.butPayPlanTermsAndConditions_Click);
			// 
			// checkPayPlansUseSheets
			// 
			this.checkPayPlansUseSheets.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPayPlansUseSheets.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPayPlansUseSheets.Location = new System.Drawing.Point(8, 47);
			this.checkPayPlansUseSheets.Name = "checkPayPlansUseSheets";
			this.checkPayPlansUseSheets.Size = new System.Drawing.Size(200, 20);
			this.checkPayPlansUseSheets.TabIndex = 311;
			this.checkPayPlansUseSheets.Text = "Pay Plans use Sheets for printing";
			// 
			// checkPayPlanSaveSignedPdf
			// 
			this.checkPayPlanSaveSignedPdf.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPayPlanSaveSignedPdf.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPayPlanSaveSignedPdf.Location = new System.Drawing.Point(8, 71);
			this.checkPayPlanSaveSignedPdf.Name = "checkPayPlanSaveSignedPdf";
			this.checkPayPlanSaveSignedPdf.Size = new System.Drawing.Size(367, 20);
			this.checkPayPlanSaveSignedPdf.TabIndex = 312;
			this.checkPayPlanSaveSignedPdf.Text = "In eClipboard and ODTouch, save signed Payment Plans as PDF";
			this.checkPayPlanSaveSignedPdf.Visible = false;
			// 
			// label39
			// 
			this.label39.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label39.Location = new System.Drawing.Point(24, 122);
			this.label39.Name = "label39";
			this.label39.Size = new System.Drawing.Size(218, 23);
			this.label39.TabIndex = 320;
			this.label39.Text = "Payment plan unearned type";
			this.label39.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// comboPayPlansVersion
			// 
			this.comboPayPlansVersion.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.comboPayPlansVersion.Location = new System.Drawing.Point(246, 71);
			this.comboPayPlansVersion.Name = "comboPayPlansVersion";
			this.comboPayPlansVersion.Size = new System.Drawing.Size(194, 21);
			this.comboPayPlansVersion.TabIndex = 313;
			this.comboPayPlansVersion.Visible = false;
			this.comboPayPlansVersion.SelectionChangeCommitted += new System.EventHandler(this.comboPayPlansVersion_SelectionChangeCommitted);
			// 
			// comboDppUnearnedType
			// 
			this.comboDppUnearnedType.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.comboDppUnearnedType.Location = new System.Drawing.Point(248, 122);
			this.comboDppUnearnedType.Name = "comboDppUnearnedType";
			this.comboDppUnearnedType.Size = new System.Drawing.Size(222, 23);
			this.comboDppUnearnedType.TabIndex = 316;
			this.comboDppUnearnedType.Text = "comboBoxOD1";
			// 
			// checkHideDueNow
			// 
			this.checkHideDueNow.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkHideDueNow.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkHideDueNow.Location = new System.Drawing.Point(8, 71);
			this.checkHideDueNow.Name = "checkHideDueNow";
			this.checkHideDueNow.Size = new System.Drawing.Size(235, 20);
			this.checkHideDueNow.TabIndex = 314;
			this.checkHideDueNow.Text = "Hide \"Due Now\" in Payment Plans Grid";
			// 
			// label59
			// 
			this.label59.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label59.Location = new System.Drawing.Point(24, 95);
			this.label59.Name = "label59";
			this.label59.Size = new System.Drawing.Size(218, 23);
			this.label59.TabIndex = 319;
			this.label59.Text = "Pay Plan run time";
			this.label59.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// label27
			// 
			this.label27.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label27.Location = new System.Drawing.Point(24, 74);
			this.label27.Name = "label27";
			this.label27.Size = new System.Drawing.Size(446, 17);
			this.label27.TabIndex = 318;
			this.label27.Text = "Pay Plan charge logic";
			this.label27.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.label27.Visible = false;
			// 
			// textDynamicPayPlan
			// 
			this.textDynamicPayPlan.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.textDynamicPayPlan.Location = new System.Drawing.Point(248, 95);
			this.textDynamicPayPlan.Name = "textDynamicPayPlan";
			this.textDynamicPayPlan.Size = new System.Drawing.Size(68, 20);
			this.textDynamicPayPlan.TabIndex = 315;
			// 
			// groupBoxPayments
			// 
			this.groupBoxPayments.Controls.Add(this.comboPaymentClinicSetting);
			this.groupBoxPayments.Controls.Add(this.checkOnlinePaymentsMarkAsProcessed);
			this.groupBoxPayments.Controls.Add(this.checkStoreCCTokens);
			this.groupBoxPayments.Controls.Add(this.checkPaymentCompletedDisableMerchantButtons);
			this.groupBoxPayments.Controls.Add(this.label38);
			this.groupBoxPayments.Controls.Add(this.checkAllowEmailCCReceipt);
			this.groupBoxPayments.Controls.Add(this.checkPaymentsPromptForPayType);
			this.groupBoxPayments.Location = new System.Drawing.Point(8, 8);
			this.groupBoxPayments.Name = "groupBoxPayments";
			this.groupBoxPayments.Size = new System.Drawing.Size(478, 174);
			this.groupBoxPayments.TabIndex = 307;
			this.groupBoxPayments.Text = "Payments";
			// 
			// checkOnlinePaymentsMarkAsProcessed
			// 
			this.checkOnlinePaymentsMarkAsProcessed.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkOnlinePaymentsMarkAsProcessed.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkOnlinePaymentsMarkAsProcessed.Location = new System.Drawing.Point(8, 146);
			this.checkOnlinePaymentsMarkAsProcessed.Name = "checkOnlinePaymentsMarkAsProcessed";
			this.checkOnlinePaymentsMarkAsProcessed.Size = new System.Drawing.Size(217, 20);
			this.checkOnlinePaymentsMarkAsProcessed.TabIndex = 308;
			this.checkOnlinePaymentsMarkAsProcessed.Text = "Mark online payments as processed";
			// 
			// checkStoreCCTokens
			// 
			this.checkStoreCCTokens.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkStoreCCTokens.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkStoreCCTokens.Location = new System.Drawing.Point(8, 23);
			this.checkStoreCCTokens.Name = "checkStoreCCTokens";
			this.checkStoreCCTokens.Size = new System.Drawing.Size(229, 20);
			this.checkStoreCCTokens.TabIndex = 280;
			this.checkStoreCCTokens.Text = "Automatically store credit card tokens";
			// 
			// checkPaymentCompletedDisableMerchantButtons
			// 
			this.checkPaymentCompletedDisableMerchantButtons.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPaymentCompletedDisableMerchantButtons.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPaymentCompletedDisableMerchantButtons.Location = new System.Drawing.Point(8, 122);
			this.checkPaymentCompletedDisableMerchantButtons.Name = "checkPaymentCompletedDisableMerchantButtons";
			this.checkPaymentCompletedDisableMerchantButtons.Size = new System.Drawing.Size(300, 20);
			this.checkPaymentCompletedDisableMerchantButtons.TabIndex = 306;
			this.checkPaymentCompletedDisableMerchantButtons.Text = "Disable merchant buttons for completed payments";
			// 
			// comboPaymentClinicSetting
			// 
			this.comboPaymentClinicSetting.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.comboPaymentClinicSetting.Location = new System.Drawing.Point(248, 47);
			this.comboPaymentClinicSetting.Name = "comboPaymentClinicSetting";
			this.comboPaymentClinicSetting.Size = new System.Drawing.Size(222, 23);
			this.comboPaymentClinicSetting.TabIndex = 290;
			this.comboPaymentClinicSetting.SelectionChangeCommitted += new System.EventHandler(this.comboPaymentClinicSetting_ChangeCommitted);
			// 
			// label38
			// 
			this.label38.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label38.Location = new System.Drawing.Point(24, 47);
			this.label38.Margin = new System.Windows.Forms.Padding(0);
			this.label38.Name = "label38";
			this.label38.Size = new System.Drawing.Size(218, 23);
			this.label38.TabIndex = 291;
			this.label38.Text = "Default Clinic for patient payments";
			this.label38.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkAllowEmailCCReceipt
			// 
			this.checkAllowEmailCCReceipt.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkAllowEmailCCReceipt.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAllowEmailCCReceipt.Location = new System.Drawing.Point(8, 98);
			this.checkAllowEmailCCReceipt.Name = "checkAllowEmailCCReceipt";
			this.checkAllowEmailCCReceipt.Size = new System.Drawing.Size(210, 20);
			this.checkAllowEmailCCReceipt.TabIndex = 292;
			this.checkAllowEmailCCReceipt.Text = "Allow emailing credit card receipts";
			// 
			// checkPaymentsPromptForPayType
			// 
			this.checkPaymentsPromptForPayType.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPaymentsPromptForPayType.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPaymentsPromptForPayType.Location = new System.Drawing.Point(8, 74);
			this.checkPaymentsPromptForPayType.Name = "checkPaymentsPromptForPayType";
			this.checkPaymentsPromptForPayType.Size = new System.Drawing.Size(219, 20);
			this.checkPaymentsPromptForPayType.TabIndex = 284;
			this.checkPaymentsPromptForPayType.Text = "Payments prompt for Payment Type";
			this.checkPaymentsPromptForPayType.Click += new System.EventHandler(this.checkPaymentsPromptForPayType_Click);
			// 
			// checkPayPlanItemDateShowProc
			// 
			this.checkPayPlanItemDateShowProc.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkPayPlanItemDateShowProc.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPayPlanItemDateShowProc.Location = new System.Drawing.Point(8, 200);
			this.checkPayPlanItemDateShowProc.Name = "checkPayPlanItemDateShowProc";
			this.checkPayPlanItemDateShowProc.Size = new System.Drawing.Size(240, 20);
			this.checkPayPlanItemDateShowProc.TabIndex = 331;
			this.checkPayPlanItemDateShowProc.Text = "Use date of production as date showing";
			// 
			// labelAllocations
			// 
			this.labelAllocations.Location = new System.Drawing.Point(24, 426);
			this.labelAllocations.Name = "labelAllocations";
			this.labelAllocations.Size = new System.Drawing.Size(226, 23);
			this.labelAllocations.TabIndex = 323;
			this.labelAllocations.Text = "Unearned income and income transfers";
			this.labelAllocations.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butAllocations
			// 
			this.butAllocations.Location = new System.Drawing.Point(256, 426);
			this.butAllocations.Name = "butAllocations";
			this.butAllocations.Size = new System.Drawing.Size(120, 23);
			this.butAllocations.TabIndex = 324;
			this.butAllocations.Text = "Allocations";
			this.butAllocations.Click += new System.EventHandler(this.butAllocations_Click);
			// 
			// UserControlAccountPayments
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.butAllocations);
			this.Controls.Add(this.labelAllocations);
			this.Controls.Add(this.groupBoxPayPlans);
			this.Controls.Add(this.groupBoxPayments);
			this.Name = "UserControlAccountPayments";
			this.Size = new System.Drawing.Size(494, 660);
			this.groupBoxPayPlans.ResumeLayout(false);
			this.groupBoxPayPlans.PerformLayout();
			this.groupBoxPayments.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion
		private OpenPmsDental.UI.CheckBox checkPaymentCompletedDisableMerchantButtons;
		private OpenPmsDental.UI.CheckBox checkStoreCCTokens;
		private UI.ComboBox comboPaymentClinicSetting;
		private System.Windows.Forms.Label label38;
		private OpenPmsDental.UI.CheckBox checkPaymentsPromptForPayType;
		private OpenPmsDental.UI.CheckBox checkAllowEmailCCReceipt;
		private UI.GroupBox groupBoxPayments;
		private UI.Button butPayPlanTermsAndConditions;
		private System.Windows.Forms.Label labelTermsAndConditions;
		private OpenPmsDental.UI.CheckBox checkPayPlansExcludePastActivity;
		private OpenPmsDental.UI.CheckBox checkPayPlanSaveSignedPdf;
		private OpenPmsDental.UI.CheckBox checkPayPlansUseSheets;
		private System.Windows.Forms.Label label39;
		private OpenPmsDental.UI.CheckBox checkHideDueNow;
		private UI.ComboBox comboDppUnearnedType;
		private UI.ComboBox comboPayPlansVersion;
		private System.Windows.Forms.Label label59;
		private System.Windows.Forms.Label label27;
		private ValidTime textDynamicPayPlan;
		private UI.GroupBox groupBoxPayPlans;
		private OpenPmsDental.UI.CheckBox checkOnlinePaymentsMarkAsProcessed;
		private UI.CheckBox checkPayPlanRequireLockForAPR;
		private UI.CheckBox checkPayPlanItemDateShowProc;
		private System.Windows.Forms.Label labelAllocations;
		private UI.Button butAllocations;
	}
}
