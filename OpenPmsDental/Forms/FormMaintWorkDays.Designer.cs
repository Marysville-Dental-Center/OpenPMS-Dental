namespace OpenPmsDental {
	partial class FormMaintWorkDays {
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

		#region Windows Form Designer generated code

		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent() {
			this.labelExplain = new System.Windows.Forms.Label();
			this.checkSun = new OpenPmsDental.UI.CheckBox();
			this.checkMon = new OpenPmsDental.UI.CheckBox();
			this.checkTue = new OpenPmsDental.UI.CheckBox();
			this.checkWed = new OpenPmsDental.UI.CheckBox();
			this.checkThu = new OpenPmsDental.UI.CheckBox();
			this.checkFri = new OpenPmsDental.UI.CheckBox();
			this.checkSat = new OpenPmsDental.UI.CheckBox();
			this.butSave = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// labelExplain
			//
			this.labelExplain.Location = new System.Drawing.Point(8, 8);
			this.labelExplain.Name = "labelExplain";
			this.labelExplain.Size = new System.Drawing.Size(404, 48);
			this.labelExplain.TabIndex = 0;
			this.labelExplain.Text = "Due dates move to the last work day before them. A work day is a day someone is scheduled and not a holiday; after the last scheduled day, these weekdays:";
			//
			// checkSun
			//
			this.checkSun.Location = new System.Drawing.Point(8, 62);
			this.checkSun.Name = "checkSun";
			this.checkSun.Size = new System.Drawing.Size(50, 20);
			this.checkSun.TabIndex = 1;
			this.checkSun.Text = "Sun";
			//
			// checkMon
			//
			this.checkMon.Location = new System.Drawing.Point(64, 62);
			this.checkMon.Name = "checkMon";
			this.checkMon.Size = new System.Drawing.Size(50, 20);
			this.checkMon.TabIndex = 2;
			this.checkMon.Text = "Mon";
			//
			// checkTue
			//
			this.checkTue.Location = new System.Drawing.Point(120, 62);
			this.checkTue.Name = "checkTue";
			this.checkTue.Size = new System.Drawing.Size(50, 20);
			this.checkTue.TabIndex = 3;
			this.checkTue.Text = "Tue";
			//
			// checkWed
			//
			this.checkWed.Location = new System.Drawing.Point(176, 62);
			this.checkWed.Name = "checkWed";
			this.checkWed.Size = new System.Drawing.Size(50, 20);
			this.checkWed.TabIndex = 4;
			this.checkWed.Text = "Wed";
			//
			// checkThu
			//
			this.checkThu.Location = new System.Drawing.Point(232, 62);
			this.checkThu.Name = "checkThu";
			this.checkThu.Size = new System.Drawing.Size(50, 20);
			this.checkThu.TabIndex = 5;
			this.checkThu.Text = "Thu";
			//
			// checkFri
			//
			this.checkFri.Location = new System.Drawing.Point(288, 62);
			this.checkFri.Name = "checkFri";
			this.checkFri.Size = new System.Drawing.Size(50, 20);
			this.checkFri.TabIndex = 6;
			this.checkFri.Text = "Fri";
			//
			// checkSat
			//
			this.checkSat.Location = new System.Drawing.Point(344, 62);
			this.checkSat.Name = "checkSat";
			this.checkSat.Size = new System.Drawing.Size(50, 20);
			this.checkSat.TabIndex = 7;
			this.checkSat.Text = "Sat";
			//
			// butSave
			//
			this.butSave.Location = new System.Drawing.Point(337, 118);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 8;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			//
			// FormMaintWorkDays
			//
			this.ClientSize = new System.Drawing.Size(420, 150);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.checkSat);
			this.Controls.Add(this.checkFri);
			this.Controls.Add(this.checkThu);
			this.Controls.Add(this.checkWed);
			this.Controls.Add(this.checkTue);
			this.Controls.Add(this.checkMon);
			this.Controls.Add(this.checkSun);
			this.Controls.Add(this.labelExplain);
			this.Name = "FormMaintWorkDays";
			this.Text = "Maintenance Work Days";
			this.Load += new System.EventHandler(this.FormMaintWorkDays_Load);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label labelExplain;
		private OpenPmsDental.UI.CheckBox checkSun;
		private OpenPmsDental.UI.CheckBox checkMon;
		private OpenPmsDental.UI.CheckBox checkTue;
		private OpenPmsDental.UI.CheckBox checkWed;
		private OpenPmsDental.UI.CheckBox checkThu;
		private OpenPmsDental.UI.CheckBox checkFri;
		private OpenPmsDental.UI.CheckBox checkSat;
		private OpenPmsDental.UI.Button butSave;
	}
}
