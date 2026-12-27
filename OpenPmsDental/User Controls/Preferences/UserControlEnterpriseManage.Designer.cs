
namespace OpenPmsDental {
	partial class UserControlEnterpriseManage {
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
			this.butTasks = new OpenPmsDental.UI.Button();
			this.labelTasks = new System.Windows.Forms.Label();
			this.checkEraStrictClaimMatching = new OpenPmsDental.UI.CheckBox();
			this.checkEraRefreshOnLoad = new OpenPmsDental.UI.CheckBox();
			this.checkEraShowStatusAndClinic = new OpenPmsDental.UI.CheckBox();
			this.SuspendLayout();
			// 
			// checkEra835sStrictClaimMatching
			// 
			this.checkEraStrictClaimMatching.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkEraStrictClaimMatching.Location = new System.Drawing.Point(8, 32);
			this.checkEraStrictClaimMatching.Name = "checkEra835sStrictClaimMatching";
			this.checkEraStrictClaimMatching.Size = new System.Drawing.Size(239, 20);
			this.checkEraStrictClaimMatching.TabIndex = 277;
			this.checkEraStrictClaimMatching.Text = "ERA 835s use strict claim date matching";
			// 
			// checkEra835sRefreshOnLoad
			// 
			this.checkEraRefreshOnLoad.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkEraRefreshOnLoad.Location = new System.Drawing.Point(8, 8);
			this.checkEraRefreshOnLoad.Name = "checkEra835sRefreshOnLoad";
			this.checkEraRefreshOnLoad.Size = new System.Drawing.Size(232, 20);
			this.checkEraRefreshOnLoad.TabIndex = 276;
			this.checkEraRefreshOnLoad.Text = "ERA 835s window refresh data on load";
			// 
			// checkEra835sShowStatusAndClinic
			// 
			this.checkEraShowStatusAndClinic.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkEraShowStatusAndClinic.Location = new System.Drawing.Point(8, 56);
			this.checkEraShowStatusAndClinic.Name = "checkEra835sShowStatusAndClinic";
			this.checkEraShowStatusAndClinic.Size = new System.Drawing.Size(308, 20);
			this.checkEraShowStatusAndClinic.TabIndex = 278;
			this.checkEraShowStatusAndClinic.Text = "ERA 835s window show status and clinic information";
			// 
			// labelTasks
			// 
			this.labelTasks.Location = new System.Drawing.Point(24, 80);
			this.labelTasks.Name = "labelTasks";
			this.labelTasks.Size = new System.Drawing.Size(226, 23);
			this.labelTasks.TabIndex = 279;
			this.labelTasks.Text = "Manual refresh of the task lists";
			this.labelTasks.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butTasks
			// 
			this.butTasks.Location = new System.Drawing.Point(256, 80);
			this.butTasks.Name = "butTasks";
			this.butTasks.Size = new System.Drawing.Size(120, 23);
			this.butTasks.TabIndex = 280;
			this.butTasks.Text = "Tasks";
			this.butTasks.Click += new System.EventHandler(this.butTasks_Click);
			// 
			// UserControlEnterpriseManage
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.butTasks);
			this.Controls.Add(this.labelTasks);
			this.Controls.Add(this.checkEraStrictClaimMatching);
			this.Controls.Add(this.checkEraRefreshOnLoad);
			this.Controls.Add(this.checkEraShowStatusAndClinic);
			this.Name = "UserControlEnterpriseManage";
			this.Size = new System.Drawing.Size(494, 660);
			this.ResumeLayout(false);

		}

		#endregion

		private UI.CheckBox checkEraStrictClaimMatching;
		private UI.CheckBox checkEraRefreshOnLoad;
		private UI.CheckBox checkEraShowStatusAndClinic;
		private System.Windows.Forms.Label labelTasks;
		private UI.Button butTasks;
	}
}
