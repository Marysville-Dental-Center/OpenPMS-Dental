using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormRepeatChargesUpdate {
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		protected override void Dispose( bool disposing )
		{
			if( disposing )
			{
				if(components != null)
				{
					components.Dispose();
				}
			}
			base.Dispose( disposing );
		}

		#region Windows Form Designer generated code
		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent()
		{
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormRepeatChargesUpdate));
			this.butOK = new OpenPmsDental.UI.Button();
			this.checkRunAging = new OpenPmsDental.UI.CheckBox();
			this.labelDescription = new System.Windows.Forms.Label();
			this.labelProgress = new System.Windows.Forms.Label();
			this.SuspendLayout();
			// 
			// butOK
			// 
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Location = new System.Drawing.Point(437, 254);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(75, 26);
			this.butOK.TabIndex = 1;
			this.butOK.Text = "&OK";
			this.butOK.Click += new System.EventHandler(this.butOK_Click);
			// 
			// checkRunAging
			// 
			this.checkRunAging.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.checkRunAging.Location = new System.Drawing.Point(8, 258);
			this.checkRunAging.Name = "checkRunAging";
			this.checkRunAging.Size = new System.Drawing.Size(290, 18);
			this.checkRunAging.TabIndex = 4;
			this.checkRunAging.Text = "Run aging on accounts after posting charges.";
			this.checkRunAging.CheckedChanged += new System.EventHandler(this.checkRunAging_CheckedChanged);
			// 
			// labelDescription
			// 
			this.labelDescription.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelDescription.Location = new System.Drawing.Point(8, 8);
			this.labelDescription.Name = "labelDescription";
			this.labelDescription.Size = new System.Drawing.Size(504, 210);
			this.labelDescription.TabIndex = 5;
			this.labelDescription.Text = resources.GetString("labelDescription.Text");
			// 
			// labelProgress
			// 
			this.labelProgress.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelProgress.Location = new System.Drawing.Point(8, 226);
			this.labelProgress.Name = "labelProgress";
			this.labelProgress.Size = new System.Drawing.Size(504, 18);
			this.labelProgress.TabIndex = 6;
			this.labelProgress.Text = "Running in the OpenPMS API: 0 of 0 repeating charges.";
			this.labelProgress.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// FormRepeatChargesUpdate
			// 
			this.ClientSize = new System.Drawing.Size(520, 288);
			this.Controls.Add(this.labelProgress);
			this.Controls.Add(this.labelDescription);
			this.Controls.Add(this.checkRunAging);
			this.Controls.Add(this.butOK);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormRepeatChargesUpdate";
			this.ShowInTaskbar = false;
			this.Text = "Update Repeating Charges";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormRepeatChargesUpdate_FormClosing);
			this.Load += new System.EventHandler(this.FormRepeatChargesUpdate_Load);
			this.ResumeLayout(false);

		}
		#endregion
		private UI.Button butOK;
		private OpenPmsDental.UI.CheckBox checkRunAging;
		private Label labelDescription;
		private Label labelProgress;
	}
}
