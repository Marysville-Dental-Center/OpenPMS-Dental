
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
			this.butClearinghouses = new OpenPmsDental.UI.Button();
			this.labelClearinghouses = new System.Windows.Forms.Label();
			this.butAllocations = new OpenPmsDental.UI.Button();
			this.labelAllocations = new System.Windows.Forms.Label();
			this.butBillingDefaults = new OpenPmsDental.UI.Button();
			this.labelBillingDefaults = new System.Windows.Forms.Label();
			this.checkAgingCalculateOnBatchClaimReceipt = new OpenPmsDental.UI.CheckBox();
			this.checkAgingReportShowAgePatPayplanPayments = new OpenPmsDental.UI.CheckBox();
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
			// labelBillingDefaults
			// 
			this.labelBillingDefaults.Location = new System.Drawing.Point(24, 56);
			this.labelBillingDefaults.Name = "labelBillingDefaults";
			this.labelBillingDefaults.Size = new System.Drawing.Size(226, 23);
			this.labelBillingDefaults.TabIndex = 304;
			this.labelBillingDefaults.Text = "Transactions since zero balance";
			this.labelBillingDefaults.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butBillingDefaults
			// 
			this.butBillingDefaults.Location = new System.Drawing.Point(256, 56);
			this.butBillingDefaults.Name = "butBillingDefaults";
			this.butBillingDefaults.Size = new System.Drawing.Size(120, 23);
			this.butBillingDefaults.TabIndex = 305;
			this.butBillingDefaults.Text = "Billing Defaults";
			this.butBillingDefaults.Click += new System.EventHandler(this.butBillingDefaults_Click);
			// 
			// labelAllocations
			// 
			this.labelAllocations.Location = new System.Drawing.Point(24, 83);
			this.labelAllocations.Name = "labelAllocations";
			this.labelAllocations.Size = new System.Drawing.Size(226, 32);
			this.labelAllocations.TabIndex = 306;
			this.labelAllocations.Text = "Allocation of paysplits and adjustments, hiding paysplits";
			this.labelAllocations.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butAllocations
			// 
			this.butAllocations.Location = new System.Drawing.Point(256, 87);
			this.butAllocations.Name = "butAllocations";
			this.butAllocations.Size = new System.Drawing.Size(120, 23);
			this.butAllocations.TabIndex = 307;
			this.butAllocations.Text = "Allocations";
			this.butAllocations.Click += new System.EventHandler(this.butAllocations_Click);
			// 
			// labelClearinghouses
			// 
			this.labelClearinghouses.Location = new System.Drawing.Point(24, 119);
			this.labelClearinghouses.Name = "labelClearinghouses";
			this.labelClearinghouses.Size = new System.Drawing.Size(226, 23);
			this.labelClearinghouses.TabIndex = 308;
			this.labelClearinghouses.Text = "When claim reports are received";
			this.labelClearinghouses.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butClearinghouses
			// 
			this.butClearinghouses.Location = new System.Drawing.Point(256, 119);
			this.butClearinghouses.Name = "butClearinghouses";
			this.butClearinghouses.Size = new System.Drawing.Size(120, 23);
			this.butClearinghouses.TabIndex = 309;
			this.butClearinghouses.Text = "Clearinghouses";
			this.butClearinghouses.Click += new System.EventHandler(this.butClearinghouses_Click);
			// 
			// UserControlEnterpriseAccount
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.butClearinghouses);
			this.Controls.Add(this.labelClearinghouses);
			this.Controls.Add(this.butAllocations);
			this.Controls.Add(this.labelAllocations);
			this.Controls.Add(this.butBillingDefaults);
			this.Controls.Add(this.labelBillingDefaults);
			this.Controls.Add(this.checkAgingCalculateOnBatchClaimReceipt);
			this.Controls.Add(this.checkAgingReportShowAgePatPayplanPayments);
			this.Name = "UserControlEnterpriseAccount";
			this.Size = new System.Drawing.Size(494, 660);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private UI.CheckBox checkAgingCalculateOnBatchClaimReceipt;
		private UI.CheckBox checkAgingReportShowAgePatPayplanPayments;
		private System.Windows.Forms.Label labelBillingDefaults;
		private UI.Button butBillingDefaults;
		private System.Windows.Forms.Label labelAllocations;
		private UI.Button butAllocations;
		private System.Windows.Forms.Label labelClearinghouses;
		private UI.Button butClearinghouses;
	}
}
