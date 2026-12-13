using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormUpdateSetup {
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
			this.labelRecopy = new System.Windows.Forms.Label();
			this.butRecopy = new OpenPmsDental.UI.Button();
			this.butSave = new OpenPmsDental.UI.Button();
			this.butChangeTime = new OpenPmsDental.UI.Button();
			this.textUpdateTime = new System.Windows.Forms.TextBox();
			this.label12 = new System.Windows.Forms.Label();
			this.labelUpdateCheck = new System.Windows.Forms.Label();
			this.textUpdateCheckMinutes = new System.Windows.Forms.TextBox();
			this.labelUpdateCheckMinutes = new System.Windows.Forms.Label();
			this.SuspendLayout();
			//
			// labelRecopy
			//
			this.labelRecopy.Location = new System.Drawing.Point(8, 35);
			this.labelRecopy.Name = "labelRecopy";
			this.labelRecopy.Size = new System.Drawing.Size(235, 34);
			this.labelRecopy.TabIndex = 53;
			this.labelRecopy.Text = "Publishes this build into the database; the other computers update to it.";
			this.labelRecopy.TextAlign = System.Drawing.ContentAlignment.TopRight;
			//
			// butRecopy
			//
			this.butRecopy.Location = new System.Drawing.Point(249, 32);
			this.butRecopy.Name = "butRecopy";
			this.butRecopy.Size = new System.Drawing.Size(67, 24);
			this.butRecopy.TabIndex = 54;
			this.butRecopy.Text = "Recopy";
			this.butRecopy.Click += new System.EventHandler(this.butRecopy_Click);
			//
			// butSave
			//
			this.butSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSave.Location = new System.Drawing.Point(656, 110);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 1;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			//
			// butChangeTime
			//
			this.butChangeTime.Location = new System.Drawing.Point(447, 8);
			this.butChangeTime.Name = "butChangeTime";
			this.butChangeTime.Size = new System.Drawing.Size(67, 20);
			this.butChangeTime.TabIndex = 58;
			this.butChangeTime.Text = "Change";
			this.butChangeTime.Click += new System.EventHandler(this.butChangeTime_Click);
			//
			// textUpdateTime
			//
			this.textUpdateTime.Font = new System.Drawing.Font("Courier New", 8.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.textUpdateTime.Location = new System.Drawing.Point(249, 8);
			this.textUpdateTime.Name = "textUpdateTime";
			this.textUpdateTime.ReadOnly = true;
			this.textUpdateTime.Size = new System.Drawing.Size(192, 20);
			this.textUpdateTime.TabIndex = 55;
			//
			// label12
			//
			this.label12.Location = new System.Drawing.Point(95, 8);
			this.label12.Name = "label12";
			this.label12.Size = new System.Drawing.Size(148, 20);
			this.label12.TabIndex = 56;
			this.label12.Text = "Update Notification Time";
			this.label12.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// labelUpdateCheck
			//
			this.labelUpdateCheck.Location = new System.Drawing.Point(8, 75);
			this.labelUpdateCheck.Name = "labelUpdateCheck";
			this.labelUpdateCheck.Size = new System.Drawing.Size(235, 23);
			this.labelUpdateCheck.TabIndex = 59;
			this.labelUpdateCheck.Text = "Check for a new version every";
			this.labelUpdateCheck.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textUpdateCheckMinutes
			//
			this.textUpdateCheckMinutes.Location = new System.Drawing.Point(249, 75);
			this.textUpdateCheckMinutes.Name = "textUpdateCheckMinutes";
			this.textUpdateCheckMinutes.Size = new System.Drawing.Size(48, 23);
			this.textUpdateCheckMinutes.TabIndex = 60;
			//
			// labelUpdateCheckMinutes
			//
			this.labelUpdateCheckMinutes.Location = new System.Drawing.Point(303, 75);
			this.labelUpdateCheckMinutes.Name = "labelUpdateCheckMinutes";
			this.labelUpdateCheckMinutes.Size = new System.Drawing.Size(428, 23);
			this.labelUpdateCheckMinutes.TabIndex = 61;
			this.labelUpdateCheckMinutes.Text = "minutes while the program is in use (0: never)";
			this.labelUpdateCheckMinutes.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// FormUpdateSetup
			//
			this.ClientSize = new System.Drawing.Size(739, 142);
			this.Controls.Add(this.butChangeTime);
			this.Controls.Add(this.textUpdateTime);
			this.Controls.Add(this.label12);
			this.Controls.Add(this.butRecopy);
			this.Controls.Add(this.labelRecopy);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.labelUpdateCheck);
			this.Controls.Add(this.textUpdateCheckMinutes);
			this.Controls.Add(this.labelUpdateCheckMinutes);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormUpdateSetup";
			this.ShowInTaskbar = false;
			this.Text = "Update Setup";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormUpdateSetup_FormClosing);
			this.Load += new System.EventHandler(this.FormUpdateSetup_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}
		#endregion
		private OpenPmsDental.UI.Button butSave;
		private Label labelRecopy;
		private OpenPmsDental.UI.Button butRecopy;
		private UI.Button butChangeTime;
		private TextBox textUpdateTime;
		private Label label12;
		private Label labelUpdateCheck;
		private TextBox textUpdateCheckMinutes;
		private Label labelUpdateCheckMinutes;
	}
}
