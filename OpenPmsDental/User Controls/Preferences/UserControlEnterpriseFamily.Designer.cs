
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
			this.butShowFeatures = new OpenPmsDental.UI.Button();
			this.labelShowFeatures = new System.Windows.Forms.Label();
			this.checkShowFeeSchedGroups = new OpenPmsDental.UI.CheckBox();
			this.SuspendLayout();
			// 
			// checkShowFeeSchedGroups
			// 
			this.checkShowFeeSchedGroups.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowFeeSchedGroups.Location = new System.Drawing.Point(8, 35);
			this.checkShowFeeSchedGroups.Name = "checkShowFeeSchedGroups";
			this.checkShowFeeSchedGroups.Size = new System.Drawing.Size(170, 20);
			this.checkShowFeeSchedGroups.TabIndex = 287;
			this.checkShowFeeSchedGroups.Text = "Show Fee Schedule Groups";
			// 
			// labelShowFeatures
			// 
			this.labelShowFeatures.Location = new System.Drawing.Point(24, 8);
			this.labelShowFeatures.Name = "labelShowFeatures";
			this.labelShowFeatures.Size = new System.Drawing.Size(226, 23);
			this.labelShowFeatures.TabIndex = 284;
			this.labelShowFeatures.Text = "Super Families, Patient Clone";
			this.labelShowFeatures.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butShowFeatures
			// 
			this.butShowFeatures.Location = new System.Drawing.Point(256, 8);
			this.butShowFeatures.Name = "butShowFeatures";
			this.butShowFeatures.Size = new System.Drawing.Size(120, 23);
			this.butShowFeatures.TabIndex = 285;
			this.butShowFeatures.Text = "Show Features";
			this.butShowFeatures.Click += new System.EventHandler(this.butShowFeatures_Click);
			// 
			// UserControlEnterpriseFamily
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.butShowFeatures);
			this.Controls.Add(this.labelShowFeatures);
			this.Controls.Add(this.checkShowFeeSchedGroups);
			this.Name = "UserControlEnterpriseFamily";
			this.Size = new System.Drawing.Size(494, 660);
			this.ResumeLayout(false);

		}

		#endregion

		private UI.CheckBox checkShowFeeSchedGroups;
		private System.Windows.Forms.Label labelShowFeatures;
		private UI.Button butShowFeatures;
	}
}
