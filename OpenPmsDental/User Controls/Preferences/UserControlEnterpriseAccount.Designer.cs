
namespace OpenPmsDental {
	partial class UserControlEnterpriseAccount {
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
			this.checkAgingCalculateOnBatchClaimReceipt = new OpenPmsDental.UI.CheckBox();
			this.checkAgingReportShowAgePatPayplanPayments = new OpenPmsDental.UI.CheckBox();
			this.checkClaimReportReceivedByService = new OpenPmsDental.UI.CheckBox();
			this.comboRigorousAdjustments = new OpenPmsDental.UI.ComboBox();
			this.checkPaymentWindowDefaultHideSplits = new OpenPmsDental.UI.CheckBox();
			this.textClaimReportReceiveInterval = new System.Windows.Forms.TextBox();
			this.label41 = new System.Windows.Forms.Label();
			this.comboRigorousAccounting = new OpenPmsDental.UI.ComboBox();
			this.label39 = new System.Windows.Forms.Label();
			this.checkBillingShowTransSinceBalZero = new OpenPmsDental.UI.CheckBox();
			this.labelReportheckUnits = new System.Windows.Forms.Label();
			this.radioReceiveAtAnInterval = new System.Windows.Forms.RadioButton();
			this.radioReceiveAtASetTime = new System.Windows.Forms.RadioButton();
			this.textClaimReportReceiveTime = new OpenPmsDental.ValidTime();
			this.SuspendLayout();
			// 
			// checkAgingCalculateOnBatchClaimReceipt
			// 
			this.checkAgingCalculateOnBatchClaimReceipt.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAgingCalculateOnBatchClaimReceipt.Location = new System.Drawing.Point(8, 8);
			this.checkAgingCalculateOnBatchClaimReceipt.Name = "checkAgingCalculateOnBatchClaimReceipt";
			this.checkAgingCalculateOnBatchClaimReceipt.Size = new System.Drawing.Size(309, 20);
			this.checkAgingCalculateOnBatchClaimReceipt.TabIndex = 303;
			this.checkAgingCalculateOnBatchClaimReceipt.Text = "Aging calculated on receipt of batch claim payments";
			// 
			// checkAgingReportShowAgePatPayplanPayments
			// 
			this.checkAgingReportShowAgePatPayplanPayments.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAgingReportShowAgePatPayplanPayments.Enabled = false;
			this.checkAgingReportShowAgePatPayplanPayments.Location = new System.Drawing.Point(8, 32);
			this.checkAgingReportShowAgePatPayplanPayments.Name = "checkAgingReportShowAgePatPayplanPayments";
			this.checkAgingReportShowAgePatPayplanPayments.Size = new System.Drawing.Size(276, 20);
			this.checkAgingReportShowAgePatPayplanPayments.TabIndex = 279;
			this.checkAgingReportShowAgePatPayplanPayments.Text = "Aging Report Show Age Pat Payplan Payments";
			// 
			// checkClaimReportReceivedByService
			// 
			this.checkClaimReportReceivedByService.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimReportReceivedByService.Location = new System.Drawing.Point(8, 80);
			this.checkClaimReportReceivedByService.Name = "checkClaimReportReceivedByService";
			this.checkClaimReportReceivedByService.Size = new System.Drawing.Size(168, 20);
			this.checkClaimReportReceivedByService.TabIndex = 301;
			this.checkClaimReportReceivedByService.TabStop = false;
			this.checkClaimReportReceivedByService.Text = "Receive Reports by Service";
			// 
			// comboRigorousAdjustments
			// 
			this.comboRigorousAdjustments.Location = new System.Drawing.Point(256, 185);
			this.comboRigorousAdjustments.Name = "comboRigorousAdjustments";
			this.comboRigorousAdjustments.Size = new System.Drawing.Size(230, 23);
			this.comboRigorousAdjustments.TabIndex = 289;
			// 
			// checkPaymentWindowDefaultHideSplits
			// 
			this.checkPaymentWindowDefaultHideSplits.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPaymentWindowDefaultHideSplits.Location = new System.Drawing.Point(8, 212);
			this.checkPaymentWindowDefaultHideSplits.Name = "checkPaymentWindowDefaultHideSplits";
			this.checkPaymentWindowDefaultHideSplits.Size = new System.Drawing.Size(283, 20);
			this.checkPaymentWindowDefaultHideSplits.TabIndex = 284;
			this.checkPaymentWindowDefaultHideSplits.Text = "Hide paysplits from payment window by default";
			// 
			// textClaimReportReceiveInterval
			// 
			this.textClaimReportReceiveInterval.Location = new System.Drawing.Point(256, 104);
			this.textClaimReportReceiveInterval.MaxLength = 2147483647;
			this.textClaimReportReceiveInterval.Name = "textClaimReportReceiveInterval";
			this.textClaimReportReceiveInterval.Size = new System.Drawing.Size(28, 23);
			this.textClaimReportReceiveInterval.TabIndex = 299;
			// 
			// label41
			// 
			this.label41.Location = new System.Drawing.Point(24, 185);
			this.label41.Name = "label41";
			this.label41.Size = new System.Drawing.Size(226, 23);
			this.label41.TabIndex = 288;
			this.label41.Text = "Adjustments Allocation";
			this.label41.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// comboRigorousAccounting
			// 
			this.comboRigorousAccounting.Location = new System.Drawing.Point(256, 158);
			this.comboRigorousAccounting.Name = "comboRigorousAccounting";
			this.comboRigorousAccounting.Size = new System.Drawing.Size(230, 23);
			this.comboRigorousAccounting.TabIndex = 287;
			// 
			// label39
			// 
			this.label39.Location = new System.Drawing.Point(24, 158);
			this.label39.Name = "label39";
			this.label39.Size = new System.Drawing.Size(226, 23);
			this.label39.TabIndex = 285;
			this.label39.Text = "Paysplits Allocation";
			this.label39.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkBillingShowTransSinceBalZero
			// 
			this.checkBillingShowTransSinceBalZero.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkBillingShowTransSinceBalZero.Location = new System.Drawing.Point(8, 56);
			this.checkBillingShowTransSinceBalZero.Name = "checkBillingShowTransSinceBalZero";
			this.checkBillingShowTransSinceBalZero.Size = new System.Drawing.Size(240, 20);
			this.checkBillingShowTransSinceBalZero.TabIndex = 290;
			this.checkBillingShowTransSinceBalZero.Text = "Show all transactions since zero balance";
			// 
			// labelReportheckUnits
			// 
			this.labelReportheckUnits.Location = new System.Drawing.Point(290, 104);
			this.labelReportheckUnits.Name = "labelReportheckUnits";
			this.labelReportheckUnits.Size = new System.Drawing.Size(104, 23);
			this.labelReportheckUnits.TabIndex = 300;
			this.labelReportheckUnits.Text = "minutes (5 to 60)";
			this.labelReportheckUnits.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// radioReceiveAtAnInterval
			// 
			this.radioReceiveAtAnInterval.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioReceiveAtAnInterval.Checked = true;
			this.radioReceiveAtAnInterval.Location = new System.Drawing.Point(8, 105);
			this.radioReceiveAtAnInterval.Name = "radioReceiveAtAnInterval";
			this.radioReceiveAtAnInterval.RightToLeft = System.Windows.Forms.RightToLeft.No;
			this.radioReceiveAtAnInterval.Size = new System.Drawing.Size(136, 20);
			this.radioReceiveAtAnInterval.TabIndex = 297;
			this.radioReceiveAtAnInterval.TabStop = true;
			this.radioReceiveAtAnInterval.Text = "Receive at an interval";
			this.radioReceiveAtAnInterval.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.radioReceiveAtAnInterval.UseVisualStyleBackColor = true;
			this.radioReceiveAtAnInterval.CheckedChanged += new System.EventHandler(this.radioInterval_CheckedChanged);
			// 
			// radioReceiveAtASetTime
			// 
			this.radioReceiveAtASetTime.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioReceiveAtASetTime.Location = new System.Drawing.Point(8, 132);
			this.radioReceiveAtASetTime.Name = "radioReceiveAtASetTime";
			this.radioReceiveAtASetTime.RightToLeft = System.Windows.Forms.RightToLeft.No;
			this.radioReceiveAtASetTime.Size = new System.Drawing.Size(132, 20);
			this.radioReceiveAtASetTime.TabIndex = 298;
			this.radioReceiveAtASetTime.Text = "Receive at a set time";
			this.radioReceiveAtASetTime.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.radioReceiveAtASetTime.UseVisualStyleBackColor = true;
			// 
			// textClaimReportReceiveTime
			// 
			this.textClaimReportReceiveTime.Enabled = false;
			this.textClaimReportReceiveTime.Location = new System.Drawing.Point(256, 131);
			this.textClaimReportReceiveTime.Name = "textClaimReportReceiveTime";
			this.textClaimReportReceiveTime.Size = new System.Drawing.Size(230, 23);
			this.textClaimReportReceiveTime.TabIndex = 296;
			// 
			// UserControlEnterpriseAccount
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.checkAgingCalculateOnBatchClaimReceipt);
			this.Controls.Add(this.checkAgingReportShowAgePatPayplanPayments);
			this.Controls.Add(this.checkClaimReportReceivedByService);
			this.Controls.Add(this.comboRigorousAdjustments);
			this.Controls.Add(this.checkPaymentWindowDefaultHideSplits);
			this.Controls.Add(this.textClaimReportReceiveInterval);
			this.Controls.Add(this.label41);
			this.Controls.Add(this.comboRigorousAccounting);
			this.Controls.Add(this.label39);
			this.Controls.Add(this.checkBillingShowTransSinceBalZero);
			this.Controls.Add(this.labelReportheckUnits);
			this.Controls.Add(this.radioReceiveAtAnInterval);
			this.Controls.Add(this.radioReceiveAtASetTime);
			this.Controls.Add(this.textClaimReportReceiveTime);
			this.Name = "UserControlEnterpriseAccount";
			this.Size = new System.Drawing.Size(494, 660);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private UI.CheckBox checkAgingCalculateOnBatchClaimReceipt;
		private UI.CheckBox checkAgingReportShowAgePatPayplanPayments;
		private UI.CheckBox checkClaimReportReceivedByService;
		private UI.ComboBox comboRigorousAdjustments;
		private UI.CheckBox checkPaymentWindowDefaultHideSplits;
		private System.Windows.Forms.TextBox textClaimReportReceiveInterval;
		private System.Windows.Forms.Label label41;
		private UI.ComboBox comboRigorousAccounting;
		private System.Windows.Forms.Label label39;
		private UI.CheckBox checkBillingShowTransSinceBalZero;
		private System.Windows.Forms.Label labelReportheckUnits;
		private System.Windows.Forms.RadioButton radioReceiveAtAnInterval;
		private System.Windows.Forms.RadioButton radioReceiveAtASetTime;
		private ValidTime textClaimReportReceiveTime;
	}
}
