
namespace OpenPmsDental {
	partial class UserControlAccountClaimReceive {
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
			this.groupBoxClaimsSecondary = new OpenPmsDental.UI.GroupBox();
			this.groupBoxClaimEditLock = new OpenPmsDental.UI.GroupBox();
			this.labelClaimEditLockMinutes = new System.Windows.Forms.Label();
			this.textClaimEditLockMinutes = new OpenPmsDental.ValidNum();
			this.checkClaimUpdateFeeForSecondary = new OpenPmsDental.UI.CheckBox();
			this.groupBoxClaimsMedical = new OpenPmsDental.UI.GroupBox();
			this.checkClaimMedReceivedPromptForPrimaryClaim = new OpenPmsDental.UI.CheckBox();
			this.checkClaimMedReceivedForcePrimaryStatus = new OpenPmsDental.UI.CheckBox();
			this.checkClaimMedReceivedPromptForMedicalEob = new OpenPmsDental.UI.CheckBox();
			this.groupBoxClaimsPayments = new OpenPmsDental.UI.GroupBox();
			this.comboClaimCredit = new OpenPmsDental.UI.ComboBox();
			this.checkClaimPaymentPickStatementType = new OpenPmsDental.UI.CheckBox();
			this.checkNoInitialPrimaryInsMoreThanProc = new OpenPmsDental.UI.CheckBox();
			this.checkAllowProcAdjFromClaim = new OpenPmsDental.UI.CheckBox();
			this.checkInsPayNoWriteoffMoreThanProc = new OpenPmsDental.UI.CheckBox();
			this.labelClaimCredit = new System.Windows.Forms.Label();
			this.groupBoxOD2 = new OpenPmsDental.UI.GroupBox();
			this.checkClaimPrimaryReceivedRecalcSecondary = new OpenPmsDental.UI.CheckBox();
			this.checkClaimFinalizeWarning = new OpenPmsDental.UI.CheckBox();
			this.checkInsAutoReceiveNoAssign = new OpenPmsDental.UI.CheckBox();
			this.checkShowClaimPatResp = new OpenPmsDental.UI.CheckBox();
			this.checkPromptForSecondaryClaim = new OpenPmsDental.UI.CheckBox();
			this.checkClaimPrimaryRecievedForceSecondaryStatus = new OpenPmsDental.UI.CheckBox();
			this.checkShowClaimPayTracking = new OpenPmsDental.UI.CheckBox();
			this.checkInsEstRecalcReceived = new OpenPmsDental.UI.CheckBox();
			this.checkClaimTrackingExcludeNone = new OpenPmsDental.UI.CheckBox();
			this.groupBoxClaimsSecondary.SuspendLayout();
			this.groupBoxClaimEditLock.SuspendLayout();
			this.groupBoxClaimsMedical.SuspendLayout();
			this.groupBoxClaimsPayments.SuspendLayout();
			this.groupBoxOD2.SuspendLayout();
			this.SuspendLayout();
			// 
			// groupBoxClaimsSecondary
			// 
			this.groupBoxClaimsSecondary.Controls.Add(this.checkClaimUpdateFeeForSecondary);
			this.groupBoxClaimsSecondary.Location = new System.Drawing.Point(8, 524);
			this.groupBoxClaimsSecondary.Name = "groupBoxClaimsSecondary";
			this.groupBoxClaimsSecondary.Size = new System.Drawing.Size(478, 51);
			this.groupBoxClaimsSecondary.TabIndex = 5;
			this.groupBoxClaimsSecondary.Text = "Secondary Claims";
			// 
			// checkClaimUpdateFeeForSecondary
			// 
			this.checkClaimUpdateFeeForSecondary.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimUpdateFeeForSecondary.Location = new System.Drawing.Point(8, 23);
			this.checkClaimUpdateFeeForSecondary.Name = "checkClaimUpdateFeeForSecondary";
			this.checkClaimUpdateFeeForSecondary.Size = new System.Drawing.Size(428, 20);
			this.checkClaimUpdateFeeForSecondary.TabIndex = 0;
			this.checkClaimUpdateFeeForSecondary.Text = "Update the fee on unsent secondary claims when a procedure fee changes";
			// 
			// groupBoxClaimsMedical
			// 
			this.groupBoxClaimsMedical.Controls.Add(this.checkClaimMedReceivedPromptForPrimaryClaim);
			this.groupBoxClaimsMedical.Controls.Add(this.checkClaimMedReceivedForcePrimaryStatus);
			this.groupBoxClaimsMedical.Controls.Add(this.checkClaimMedReceivedPromptForMedicalEob);
			this.groupBoxClaimsMedical.Location = new System.Drawing.Point(8, 417);
			this.groupBoxClaimsMedical.Name = "groupBoxClaimsMedical";
			this.groupBoxClaimsMedical.Size = new System.Drawing.Size(478, 99);
			this.groupBoxClaimsMedical.TabIndex = 4;
			this.groupBoxClaimsMedical.Text = "Claims Medical";
			// 
			// checkClaimMedReceivedPromptForPrimaryClaim
			// 
			this.checkClaimMedReceivedPromptForPrimaryClaim.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimMedReceivedPromptForPrimaryClaim.Location = new System.Drawing.Point(8, 23);
			this.checkClaimMedReceivedPromptForPrimaryClaim.Name = "checkClaimMedReceivedPromptForPrimaryClaim";
			this.checkClaimMedReceivedPromptForPrimaryClaim.Size = new System.Drawing.Size(164, 20);
			this.checkClaimMedReceivedPromptForPrimaryClaim.TabIndex = 0;
			this.checkClaimMedReceivedPromptForPrimaryClaim.Text = "Prompt for primary claims";
			// 
			// checkClaimMedReceivedForcePrimaryStatus
			// 
			this.checkClaimMedReceivedForcePrimaryStatus.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimMedReceivedForcePrimaryStatus.Location = new System.Drawing.Point(8, 47);
			this.checkClaimMedReceivedForcePrimaryStatus.Name = "checkClaimMedReceivedForcePrimaryStatus";
			this.checkClaimMedReceivedForcePrimaryStatus.Size = new System.Drawing.Size(462, 20);
			this.checkClaimMedReceivedForcePrimaryStatus.TabIndex = 1;
			this.checkClaimMedReceivedForcePrimaryStatus.Text = "Remove \'Do Nothing\' for primary claims with \'Hold Until Pri Received\' or \'Unsent\'" +
    "";
			//
			// checkClaimMedReceivedPromptForMedicalEob
			//
			this.checkClaimMedReceivedPromptForMedicalEob.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimMedReceivedPromptForMedicalEob.Location = new System.Drawing.Point(8, 71);
			this.checkClaimMedReceivedPromptForMedicalEob.Name = "checkClaimMedReceivedPromptForMedicalEob";
			this.checkClaimMedReceivedPromptForMedicalEob.Size = new System.Drawing.Size(254, 20);
			this.checkClaimMedReceivedPromptForMedicalEob.TabIndex = 2;
			this.checkClaimMedReceivedPromptForMedicalEob.Text = "Prompt for Medical EOB on primary claims";
			//
			// groupBoxClaimsPayments
			// 
			this.groupBoxClaimsPayments.Controls.Add(this.comboClaimCredit);
			this.groupBoxClaimsPayments.Controls.Add(this.checkClaimPaymentPickStatementType);
			this.groupBoxClaimsPayments.Controls.Add(this.checkNoInitialPrimaryInsMoreThanProc);
			this.groupBoxClaimsPayments.Controls.Add(this.checkAllowProcAdjFromClaim);
			this.groupBoxClaimsPayments.Controls.Add(this.checkInsPayNoWriteoffMoreThanProc);
			this.groupBoxClaimsPayments.Controls.Add(this.labelClaimCredit);
			this.groupBoxClaimsPayments.Location = new System.Drawing.Point(8, 259);
			this.groupBoxClaimsPayments.Name = "groupBoxClaimsPayments";
			this.groupBoxClaimsPayments.Size = new System.Drawing.Size(478, 150);
			this.groupBoxClaimsPayments.TabIndex = 2;
			this.groupBoxClaimsPayments.Text = "Claims Payments";
			// 
			// comboClaimCredit
			// 
			this.comboClaimCredit.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.comboClaimCredit.Location = new System.Drawing.Point(236, 47);
			this.comboClaimCredit.Name = "comboClaimCredit";
			this.comboClaimCredit.Size = new System.Drawing.Size(234, 23);
			this.comboClaimCredit.TabIndex = 1;
			// 
			// checkClaimPaymentPickStatementType
			// 
			this.checkClaimPaymentPickStatementType.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimPaymentPickStatementType.Location = new System.Drawing.Point(8, 122);
			this.checkClaimPaymentPickStatementType.Name = "checkClaimPaymentPickStatementType";
			this.checkClaimPaymentPickStatementType.Size = new System.Drawing.Size(253, 20);
			this.checkClaimPaymentPickStatementType.TabIndex = 291;
			this.checkClaimPaymentPickStatementType.Text = "Claim payments prompt for Payment Type";
			// 
			// checkNoInitialPrimaryInsMoreThanProc
			// 
			this.checkNoInitialPrimaryInsMoreThanProc.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkNoInitialPrimaryInsMoreThanProc.Location = new System.Drawing.Point(8, 98);
			this.checkNoInitialPrimaryInsMoreThanProc.Name = "checkNoInitialPrimaryInsMoreThanProc";
			this.checkNoInitialPrimaryInsMoreThanProc.Size = new System.Drawing.Size(459, 20);
			this.checkNoInitialPrimaryInsMoreThanProc.TabIndex = 3;
			this.checkNoInitialPrimaryInsMoreThanProc.Text = "Initial primary insurance payment and write-off cannot exceed adjusted proc fee";
			// 
			// checkAllowProcAdjFromClaim
			// 
			this.checkAllowProcAdjFromClaim.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAllowProcAdjFromClaim.Location = new System.Drawing.Point(8, 23);
			this.checkAllowProcAdjFromClaim.Name = "checkAllowProcAdjFromClaim";
			this.checkAllowProcAdjFromClaim.Size = new System.Drawing.Size(315, 20);
			this.checkAllowProcAdjFromClaim.TabIndex = 0;
			this.checkAllowProcAdjFromClaim.Text = "Allow procedure adjustments from Edit Claim window";
			// 
			// checkInsPayNoWriteoffMoreThanProc
			// 
			this.checkInsPayNoWriteoffMoreThanProc.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkInsPayNoWriteoffMoreThanProc.Location = new System.Drawing.Point(8, 74);
			this.checkInsPayNoWriteoffMoreThanProc.Name = "checkInsPayNoWriteoffMoreThanProc";
			this.checkInsPayNoWriteoffMoreThanProc.Size = new System.Drawing.Size(345, 20);
			this.checkInsPayNoWriteoffMoreThanProc.TabIndex = 2;
			this.checkInsPayNoWriteoffMoreThanProc.Text = "Disallow write-offs greater than the adjusted procedure fee";
			// 
			// labelClaimCredit
			// 
			this.labelClaimCredit.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelClaimCredit.Location = new System.Drawing.Point(24, 47);
			this.labelClaimCredit.Name = "labelClaimCredit";
			this.labelClaimCredit.Size = new System.Drawing.Size(206, 23);
			this.labelClaimCredit.TabIndex = 290;
			this.labelClaimCredit.Text = "Payment exceeds procedure balance";
			this.labelClaimCredit.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// groupBoxOD2
			// 
			this.groupBoxOD2.Controls.Add(this.checkClaimPrimaryReceivedRecalcSecondary);
			this.groupBoxOD2.Controls.Add(this.checkClaimFinalizeWarning);
			this.groupBoxOD2.Controls.Add(this.checkInsAutoReceiveNoAssign);
			this.groupBoxOD2.Controls.Add(this.checkShowClaimPatResp);
			this.groupBoxOD2.Controls.Add(this.checkPromptForSecondaryClaim);
			this.groupBoxOD2.Controls.Add(this.checkClaimPrimaryRecievedForceSecondaryStatus);
			this.groupBoxOD2.Controls.Add(this.checkShowClaimPayTracking);
			this.groupBoxOD2.Controls.Add(this.checkInsEstRecalcReceived);
			this.groupBoxOD2.Controls.Add(this.checkClaimTrackingExcludeNone);
			this.groupBoxOD2.Location = new System.Drawing.Point(8, 8);
			this.groupBoxOD2.Name = "groupBoxOD2";
			this.groupBoxOD2.Size = new System.Drawing.Size(478, 243);
			this.groupBoxOD2.TabIndex = 1;
			this.groupBoxOD2.Text = "Claims Receive";
			// 
			// checkClaimPrimaryReceivedRecalcSecondary
			// 
			this.checkClaimPrimaryReceivedRecalcSecondary.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimPrimaryReceivedRecalcSecondary.Location = new System.Drawing.Point(8, 215);
			this.checkClaimPrimaryReceivedRecalcSecondary.Name = "checkClaimPrimaryReceivedRecalcSecondary";
			this.checkClaimPrimaryReceivedRecalcSecondary.Size = new System.Drawing.Size(395, 20);
			this.checkClaimPrimaryReceivedRecalcSecondary.TabIndex = 9;
			this.checkClaimPrimaryReceivedRecalcSecondary.Text = "Auto update next insurance claim estimates when a claim is received";
			// 
			// checkClaimFinalizeWarning
			// 
			this.checkClaimFinalizeWarning.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimFinalizeWarning.Location = new System.Drawing.Point(8, 191);
			this.checkClaimFinalizeWarning.Name = "checkClaimFinalizeWarning";
			this.checkClaimFinalizeWarning.Size = new System.Drawing.Size(301, 20);
			this.checkClaimFinalizeWarning.TabIndex = 8;
			this.checkClaimFinalizeWarning.Text = "Warn users to finalize payments for received claims";
			// 
			// checkInsAutoReceiveNoAssign
			// 
			this.checkInsAutoReceiveNoAssign.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkInsAutoReceiveNoAssign.Location = new System.Drawing.Point(8, 167);
			this.checkInsAutoReceiveNoAssign.Name = "checkInsAutoReceiveNoAssign";
			this.checkInsAutoReceiveNoAssign.Size = new System.Drawing.Size(299, 20);
			this.checkInsAutoReceiveNoAssign.TabIndex = 7;
			this.checkInsAutoReceiveNoAssign.Text = "Auto receive claims with no assignment of benefits";
			// 
			// checkShowClaimPatResp
			// 
			this.checkShowClaimPatResp.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowClaimPatResp.Location = new System.Drawing.Point(8, 119);
			this.checkShowClaimPatResp.Name = "checkShowClaimPatResp";
			this.checkShowClaimPatResp.Size = new System.Drawing.Size(412, 20);
			this.checkShowClaimPatResp.TabIndex = 5;
			this.checkShowClaimPatResp.Text = "Show Patient Responsibility column in the Edit Claim/Payment windows";
			// 
			// checkPromptForSecondaryClaim
			// 
			this.checkPromptForSecondaryClaim.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPromptForSecondaryClaim.Location = new System.Drawing.Point(8, 47);
			this.checkPromptForSecondaryClaim.Name = "checkPromptForSecondaryClaim";
			this.checkPromptForSecondaryClaim.Size = new System.Drawing.Size(237, 20);
			this.checkPromptForSecondaryClaim.TabIndex = 2;
			this.checkPromptForSecondaryClaim.Text = "Prompt for claims of the next insurance";
			// 
			// checkClaimPrimaryRecievedForceSecondaryStatus
			// 
			this.checkClaimPrimaryRecievedForceSecondaryStatus.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimPrimaryRecievedForceSecondaryStatus.Location = new System.Drawing.Point(8, 143);
			this.checkClaimPrimaryRecievedForceSecondaryStatus.Name = "checkClaimPrimaryRecievedForceSecondaryStatus";
			this.checkClaimPrimaryRecievedForceSecondaryStatus.Size = new System.Drawing.Size(354, 20);
			this.checkClaimPrimaryRecievedForceSecondaryStatus.TabIndex = 6;
			this.checkClaimPrimaryRecievedForceSecondaryStatus.Text = "Remove \'Do Nothing\' from the next insurance claims prompt";
			// 
			// checkShowClaimPayTracking
			// 
			this.checkShowClaimPayTracking.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowClaimPayTracking.Location = new System.Drawing.Point(8, 95);
			this.checkShowClaimPayTracking.Name = "checkShowClaimPayTracking";
			this.checkShowClaimPayTracking.Size = new System.Drawing.Size(392, 20);
			this.checkShowClaimPayTracking.TabIndex = 4;
			this.checkShowClaimPayTracking.Text = "Show Payment Tracking column in the Edit Claim/Payment windows";
			// 
			// checkInsEstRecalcReceived
			// 
			this.checkInsEstRecalcReceived.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkInsEstRecalcReceived.Location = new System.Drawing.Point(8, 71);
			this.checkInsEstRecalcReceived.Name = "checkInsEstRecalcReceived";
			this.checkInsEstRecalcReceived.Size = new System.Drawing.Size(303, 20);
			this.checkInsEstRecalcReceived.TabIndex = 3;
			this.checkInsEstRecalcReceived.Text = "Recalculate estimates for received claim procedures";
			// 
			// checkClaimTrackingExcludeNone
			// 
			this.checkClaimTrackingExcludeNone.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimTrackingExcludeNone.Location = new System.Drawing.Point(8, 23);
			this.checkClaimTrackingExcludeNone.Name = "checkClaimTrackingExcludeNone";
			this.checkClaimTrackingExcludeNone.Size = new System.Drawing.Size(323, 20);
			this.checkClaimTrackingExcludeNone.TabIndex = 0;
			this.checkClaimTrackingExcludeNone.Text = "Exclude \'None\' as an option on Custom Tracking Status";
			// 
			// groupBoxClaimEditLock
			// 
			this.groupBoxClaimEditLock.Controls.Add(this.labelClaimEditLockMinutes);
			this.groupBoxClaimEditLock.Controls.Add(this.textClaimEditLockMinutes);
			this.groupBoxClaimEditLock.Location = new System.Drawing.Point(8, 583);
			this.groupBoxClaimEditLock.Name = "groupBoxClaimEditLock";
			this.groupBoxClaimEditLock.Size = new System.Drawing.Size(478, 51);
			this.groupBoxClaimEditLock.TabIndex = 6;
			this.groupBoxClaimEditLock.Text = "Edit Claim";
			// 
			// labelClaimEditLockMinutes
			// 
			this.labelClaimEditLockMinutes.Location = new System.Drawing.Point(24, 23);
			this.labelClaimEditLockMinutes.Name = "labelClaimEditLockMinutes";
			this.labelClaimEditLockMinutes.Size = new System.Drawing.Size(206, 23);
			this.labelClaimEditLockMinutes.TabIndex = 0;
			this.labelClaimEditLockMinutes.Text = "Free a stopped computer's hold (min)";
			this.labelClaimEditLockMinutes.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textClaimEditLockMinutes
			// 
			this.textClaimEditLockMinutes.Location = new System.Drawing.Point(236, 23);
			this.textClaimEditLockMinutes.MaxVal = 60;
			this.textClaimEditLockMinutes.MinVal = 1;
			this.textClaimEditLockMinutes.Name = "textClaimEditLockMinutes";
			this.textClaimEditLockMinutes.ShowZero = false;
			this.textClaimEditLockMinutes.Size = new System.Drawing.Size(72, 23);
			this.textClaimEditLockMinutes.TabIndex = 1;			// 
			// labelAllocations
			// 
			this.labelAllocations.Location = new System.Drawing.Point(24, 642);
			this.labelAllocations.Name = "labelAllocations";
			this.labelAllocations.Size = new System.Drawing.Size(226, 23);
			this.labelAllocations.TabIndex = 7;
			this.labelAllocations.Text = "Provider income transfer window";
			this.labelAllocations.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butAllocations
			// 
			this.butAllocations.Location = new System.Drawing.Point(256, 642);
			this.butAllocations.Name = "butAllocations";
			this.butAllocations.Size = new System.Drawing.Size(120, 23);
			this.butAllocations.TabIndex = 8;
			this.butAllocations.Text = "Allocations";
			this.butAllocations.Click += new System.EventHandler(this.butAllocations_Click);
			// 
			// UserControlAccountClaimReceive
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.butAllocations);
			this.Controls.Add(this.labelAllocations);
			this.Controls.Add(this.groupBoxClaimsSecondary);
			this.Controls.Add(this.groupBoxClaimEditLock);
			this.Controls.Add(this.groupBoxClaimsMedical);
			this.Controls.Add(this.groupBoxClaimsPayments);
			this.Controls.Add(this.groupBoxOD2);
			this.Name = "UserControlAccountClaimReceive";
			this.Size = new System.Drawing.Size(494, 673);
			this.groupBoxClaimsSecondary.ResumeLayout(false);
			this.groupBoxClaimEditLock.ResumeLayout(false);
			this.groupBoxClaimEditLock.PerformLayout();
			this.groupBoxClaimsMedical.ResumeLayout(false);
			this.groupBoxClaimsPayments.ResumeLayout(false);
			this.groupBoxOD2.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion
		private OpenPmsDental.UI.CheckBox checkClaimPrimaryRecievedForceSecondaryStatus;
		private OpenPmsDental.UI.CheckBox checkShowClaimPayTracking;
		private OpenPmsDental.UI.CheckBox checkShowClaimPatResp;
		private OpenPmsDental.UI.CheckBox checkInsEstRecalcReceived;
		private OpenPmsDental.UI.CheckBox checkPromptForSecondaryClaim;
		private OpenPmsDental.UI.CheckBox checkInsPayNoWriteoffMoreThanProc;
		private OpenPmsDental.UI.CheckBox checkClaimTrackingExcludeNone;
		private System.Windows.Forms.Label labelClaimCredit;
		private UI.ComboBox comboClaimCredit;
		private OpenPmsDental.UI.CheckBox checkAllowProcAdjFromClaim;
		private UI.GroupBox groupBoxOD2;
		private UI.GroupBox groupBoxClaimsPayments;
		private OpenPmsDental.UI.CheckBox checkNoInitialPrimaryInsMoreThanProc;
		private OpenPmsDental.UI.CheckBox checkInsAutoReceiveNoAssign;
		private OpenPmsDental.UI.CheckBox checkClaimPaymentPickStatementType;
		private UI.CheckBox checkClaimFinalizeWarning;
		private UI.CheckBox checkClaimPrimaryReceivedRecalcSecondary;
		private UI.GroupBox groupBoxClaimsMedical;
		private UI.CheckBox checkClaimMedReceivedPromptForPrimaryClaim;
		private UI.CheckBox checkClaimMedReceivedForcePrimaryStatus;
		private UI.CheckBox checkClaimMedReceivedPromptForMedicalEob;
		private UI.GroupBox groupBoxClaimsSecondary;
		private UI.GroupBox groupBoxClaimEditLock;
		private System.Windows.Forms.Label labelClaimEditLockMinutes;
		private ValidNum textClaimEditLockMinutes;
		private UI.CheckBox checkClaimUpdateFeeForSecondary;
		private System.Windows.Forms.Label labelAllocations;
		private UI.Button butAllocations;
	}

}

