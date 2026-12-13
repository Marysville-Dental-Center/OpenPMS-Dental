
namespace OpenPmsDental {
	partial class UserControlEnterpriseFamily {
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
			this.checkShowFeeSchedGroups = new OpenPmsDental.UI.CheckBox();
			this.groupClaimSnapshot = new OpenPmsDental.UI.GroupBox();
			this.labelClaimSnapshotApi = new System.Windows.Forms.Label();
			this.textClaimSnapshotRunTime = new System.Windows.Forms.TextBox();
			this.comboClaimSnapshotTriggerType = new OpenPmsDental.UI.ComboBox();
			this.labelClaimSnapshotTrigger = new System.Windows.Forms.Label();
			this.labelClaimSnapshotRunTime = new System.Windows.Forms.Label();
			this.checkShowFeaturePatientClone = new OpenPmsDental.UI.CheckBox();
			this.checkShowFeatureSuperfamilies = new OpenPmsDental.UI.CheckBox();
			this.checkClaimSnapshotEnabled = new OpenPmsDental.UI.CheckBox();
			this.checkCloneCreateSuperFamily = new OpenPmsDental.UI.CheckBox();
			this.groupClaimSnapshot.SuspendLayout();
			this.SuspendLayout();
			// 
			// checkShowFeeSchedGroups
			// 
			this.checkShowFeeSchedGroups.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowFeeSchedGroups.Location = new System.Drawing.Point(8, 80);
			this.checkShowFeeSchedGroups.Name = "checkShowFeeSchedGroups";
			this.checkShowFeeSchedGroups.Size = new System.Drawing.Size(170, 20);
			this.checkShowFeeSchedGroups.TabIndex = 287;
			this.checkShowFeeSchedGroups.Text = "Show Fee Schedule Groups";
			// 
			// groupClaimSnapshot
			// 
			this.groupClaimSnapshot.Controls.Add(this.checkClaimSnapshotEnabled);
			this.groupClaimSnapshot.Controls.Add(this.labelClaimSnapshotApi);
			this.groupClaimSnapshot.Controls.Add(this.textClaimSnapshotRunTime);
			this.groupClaimSnapshot.Controls.Add(this.comboClaimSnapshotTriggerType);
			this.groupClaimSnapshot.Controls.Add(this.labelClaimSnapshotTrigger);
			this.groupClaimSnapshot.Controls.Add(this.labelClaimSnapshotRunTime);
			this.groupClaimSnapshot.Location = new System.Drawing.Point(8, 108);
			this.groupClaimSnapshot.Name = "groupClaimSnapshot";
			this.groupClaimSnapshot.Size = new System.Drawing.Size(478, 141);
			this.groupClaimSnapshot.TabIndex = 286;
			this.groupClaimSnapshot.Text = "Claim Snapshot";
			// 
			// labelClaimSnapshotApi
			// 
			this.labelClaimSnapshotApi.Location = new System.Drawing.Point(24, 101);
			this.labelClaimSnapshotApi.Name = "labelClaimSnapshotApi";
			this.labelClaimSnapshotApi.Size = new System.Drawing.Size(446, 32);
			this.labelClaimSnapshotApi.TabIndex = 273;
			this.labelClaimSnapshotApi.Text = "A snapshot is taken when a claim is created; the run time is not used.";
			// 
			// textClaimSnapshotRunTime
			// 
			this.textClaimSnapshotRunTime.Location = new System.Drawing.Point(132, 74);
			this.textClaimSnapshotRunTime.Name = "textClaimSnapshotRunTime";
			this.textClaimSnapshotRunTime.Size = new System.Drawing.Size(96, 20);
			this.textClaimSnapshotRunTime.TabIndex = 270;
			this.textClaimSnapshotRunTime.Validating += new System.ComponentModel.CancelEventHandler(this.textClaimSnapShotRunTime_Validating);
			// 
			// comboClaimSnapshotTriggerType
			// 
			this.comboClaimSnapshotTriggerType.Location = new System.Drawing.Point(132, 47);
			this.comboClaimSnapshotTriggerType.Name = "comboClaimSnapshotTriggerType";
			this.comboClaimSnapshotTriggerType.Size = new System.Drawing.Size(338, 23);
			this.comboClaimSnapshotTriggerType.TabIndex = 269;
			this.comboClaimSnapshotTriggerType.SelectionChangeCommitted += new System.EventHandler(this.comboClaimSnapshotTriggerType_ChangeCommitted);
			// 
			// labelClaimSnapshotTrigger
			// 
			this.labelClaimSnapshotTrigger.Location = new System.Drawing.Point(24, 47);
			this.labelClaimSnapshotTrigger.Name = "labelClaimSnapshotTrigger";
			this.labelClaimSnapshotTrigger.Size = new System.Drawing.Size(102, 23);
			this.labelClaimSnapshotTrigger.TabIndex = 272;
			this.labelClaimSnapshotTrigger.Text = "Snapshot Trigger";
			this.labelClaimSnapshotTrigger.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelClaimSnapshotRunTime
			// 
			this.labelClaimSnapshotRunTime.Location = new System.Drawing.Point(24, 74);
			this.labelClaimSnapshotRunTime.Name = "labelClaimSnapshotRunTime";
			this.labelClaimSnapshotRunTime.Size = new System.Drawing.Size(102, 23);
			this.labelClaimSnapshotRunTime.TabIndex = 271;
			this.labelClaimSnapshotRunTime.Text = "Service Run Time";
			this.labelClaimSnapshotRunTime.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkShowFeaturePatientClone
			// 
			this.checkShowFeaturePatientClone.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowFeaturePatientClone.Location = new System.Drawing.Point(8, 32);
			this.checkShowFeaturePatientClone.Name = "checkShowFeaturePatientClone";
			this.checkShowFeaturePatientClone.Size = new System.Drawing.Size(95, 20);
			this.checkShowFeaturePatientClone.TabIndex = 285;
			this.checkShowFeaturePatientClone.Text = "Patient Clone";
			this.checkShowFeaturePatientClone.Click += new System.EventHandler(this.checkShowFeaturePatientClone_Click);
			// 
			// checkShowFeatureSuperfamilies
			// 
			this.checkShowFeatureSuperfamilies.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowFeatureSuperfamilies.Location = new System.Drawing.Point(8, 8);
			this.checkShowFeatureSuperfamilies.Name = "checkShowFeatureSuperfamilies";
			this.checkShowFeatureSuperfamilies.Size = new System.Drawing.Size(101, 20);
			this.checkShowFeatureSuperfamilies.TabIndex = 284;
			this.checkShowFeatureSuperfamilies.Text = "Super Families";
			this.checkShowFeatureSuperfamilies.Click += new System.EventHandler(this.checkShowFeatureSuperFamilies_Click);
			// 
			// checkClaimSnapshotEnabled
			// 
			this.checkClaimSnapshotEnabled.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimSnapshotEnabled.Location = new System.Drawing.Point(24, 23);
			this.checkClaimSnapshotEnabled.Name = "checkClaimSnapshotEnabled";
			this.checkClaimSnapshotEnabled.Size = new System.Drawing.Size(178, 20);
			this.checkClaimSnapshotEnabled.TabIndex = 268;
			this.checkClaimSnapshotEnabled.Text = "Claim Snapshot Enabled";
			this.checkClaimSnapshotEnabled.Click += new System.EventHandler(this.checkClaimSnapshotEnabled_Click);
			// 
			// checkCloneCreateSuperFamily
			// 
			this.checkCloneCreateSuperFamily.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkCloneCreateSuperFamily.Location = new System.Drawing.Point(8, 56);
			this.checkCloneCreateSuperFamily.Name = "checkCloneCreateSuperFamily";
			this.checkCloneCreateSuperFamily.Size = new System.Drawing.Size(354, 20);
			this.checkCloneCreateSuperFamily.TabIndex = 283;
			this.checkCloneCreateSuperFamily.Text = "New patient clones use super family instead of regular family";
			this.checkCloneCreateSuperFamily.Click += new System.EventHandler(this.checkCloneCreateSuperFamily_Click);
			// 
			// UserControlEnterpriseFamily
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.checkShowFeeSchedGroups);
			this.Controls.Add(this.groupClaimSnapshot);
			this.Controls.Add(this.checkShowFeaturePatientClone);
			this.Controls.Add(this.checkShowFeatureSuperfamilies);
			this.Controls.Add(this.checkCloneCreateSuperFamily);
			this.Name = "UserControlEnterpriseFamily";
			this.Size = new System.Drawing.Size(494, 660);
			this.groupClaimSnapshot.ResumeLayout(false);
			this.groupClaimSnapshot.PerformLayout();
			this.ResumeLayout(false);

		}

		#endregion

		private UI.CheckBox checkShowFeeSchedGroups;
		private UI.GroupBox groupClaimSnapshot;
		private System.Windows.Forms.TextBox textClaimSnapshotRunTime;
		private UI.ComboBox comboClaimSnapshotTriggerType;
		private System.Windows.Forms.Label labelClaimSnapshotTrigger;
		private System.Windows.Forms.Label labelClaimSnapshotRunTime;
		private UI.CheckBox checkShowFeaturePatientClone;
		private UI.CheckBox checkShowFeatureSuperfamilies;
		private UI.CheckBox checkClaimSnapshotEnabled;
		private System.Windows.Forms.Label labelClaimSnapshotApi;
		private UI.CheckBox checkCloneCreateSuperFamily;
	}
}
