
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
			this.checkShowFeaturePatientClone = new OpenPmsDental.UI.CheckBox();
			this.checkShowFeatureSuperfamilies = new OpenPmsDental.UI.CheckBox();
			this.SuspendLayout();
			// 
			// checkShowFeeSchedGroups
			// 
			this.checkShowFeeSchedGroups.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowFeeSchedGroups.Location = new System.Drawing.Point(8, 56);
			this.checkShowFeeSchedGroups.Name = "checkShowFeeSchedGroups";
			this.checkShowFeeSchedGroups.Size = new System.Drawing.Size(170, 20);
			this.checkShowFeeSchedGroups.TabIndex = 287;
			this.checkShowFeeSchedGroups.Text = "Show Fee Schedule Groups";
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
			// UserControlEnterpriseFamily
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.checkShowFeeSchedGroups);
			this.Controls.Add(this.checkShowFeaturePatientClone);
			this.Controls.Add(this.checkShowFeatureSuperfamilies);
			this.Name = "UserControlEnterpriseFamily";
			this.Size = new System.Drawing.Size(494, 660);
			this.ResumeLayout(false);

		}

		#endregion

		private UI.CheckBox checkShowFeeSchedGroups;
		private UI.CheckBox checkShowFeaturePatientClone;
		private UI.CheckBox checkShowFeatureSuperfamilies;
	}
}
