
namespace OpenPmsDental {
	partial class UserControlEnterpriseReports {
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
			this.butReports = new OpenPmsDental.UI.Button();
			this.labelReports = new System.Windows.Forms.Label();
			this.SuspendLayout();
			// 
			// labelReports
			// 
			this.labelReports.Location = new System.Drawing.Point(24, 8);
			this.labelReports.Name = "labelReports";
			this.labelReports.Size = new System.Drawing.Size(226, 23);
			this.labelReports.TabIndex = 238;
			this.labelReports.Text = "Separate reporting server";
			this.labelReports.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butReports
			// 
			this.butReports.Location = new System.Drawing.Point(256, 8);
			this.butReports.Name = "butReports";
			this.butReports.Size = new System.Drawing.Size(120, 23);
			this.butReports.TabIndex = 239;
			this.butReports.Text = "Reports";
			this.butReports.Click += new System.EventHandler(this.butReports_Click);
			// 
			// UserControlEnterpriseReports
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.butReports);
			this.Controls.Add(this.labelReports);
			this.Name = "UserControlEnterpriseReports";
			this.Size = new System.Drawing.Size(494, 660);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label labelReports;
		private UI.Button butReports;
	}
}
