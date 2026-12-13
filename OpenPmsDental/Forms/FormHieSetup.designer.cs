namespace OpenPmsDental{
	partial class FormHieSetup {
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
			this.butSave = new OpenPmsDental.UI.Button();
			this.comboClinic = new OpenPmsDental.UI.ComboBoxClinicPicker();
			this.checkEnabled = new OpenPmsDental.UI.CheckBox();
			this.checkMedicaidOnly = new OpenPmsDental.UI.CheckBox();
			this.textExportPath = new System.Windows.Forms.TextBox();
			this.labelExportPath = new System.Windows.Forms.Label();
			this.labelExportTimeOfDay = new System.Windows.Forms.Label();
			this.dateTimeOfExportCCD = new System.Windows.Forms.DateTimePicker();
			this.butBrowse = new OpenPmsDental.UI.Button();
			this.folderBrowserDialog = new System.Windows.Forms.FolderBrowserDialog();
			this.labelApiExport = new System.Windows.Forms.Label();
			this.SuspendLayout();
			// 
			// butSave
			// 
			this.butSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSave.Location = new System.Drawing.Point(460, 193);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 3;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			// 
			// comboClinic
			// 
			this.comboClinic.HqDescription = "Headquarters";
			this.comboClinic.IncludeUnassigned = true;
			this.comboClinic.Location = new System.Drawing.Point(111, 8);
			this.comboClinic.Name = "comboClinic";
			this.comboClinic.Size = new System.Drawing.Size(235, 23);
			this.comboClinic.TabIndex = 4;
			this.comboClinic.SelectionChangeCommitted += new System.EventHandler(this.comboClinic_SelectionChangeCommitted);
			// 
			// checkEnabled
			// 
			this.checkEnabled.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkEnabled.Location = new System.Drawing.Point(154, 35);
			this.checkEnabled.Name = "checkEnabled";
			this.checkEnabled.Size = new System.Drawing.Size(78, 20);
			this.checkEnabled.TabIndex = 15;
			this.checkEnabled.Text = "Is Enabled";
			this.checkEnabled.Click += new System.EventHandler(this.checkEnabled_Click);
			// 
			// checkMedicaidOnly
			// 
			this.checkMedicaidOnly.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkMedicaidOnly.Location = new System.Drawing.Point(154, 59);
			this.checkMedicaidOnly.Name = "checkMedicaidOnly";
			this.checkMedicaidOnly.Size = new System.Drawing.Size(113, 20);
			this.checkMedicaidOnly.TabIndex = 16;
			this.checkMedicaidOnly.Text = "Is Medicaid Only";
			// 
			// textExportPath
			// 
			this.textExportPath.Location = new System.Drawing.Point(154, 83);
			this.textExportPath.MaxLength = 255;
			this.textExportPath.Name = "textExportPath";
			this.textExportPath.Size = new System.Drawing.Size(345, 23);
			this.textExportPath.TabIndex = 18;
			// 
			// labelExportPath
			// 
			this.labelExportPath.Location = new System.Drawing.Point(48, 83);
			this.labelExportPath.Name = "labelExportPath";
			this.labelExportPath.Size = new System.Drawing.Size(100, 23);
			this.labelExportPath.TabIndex = 17;
			this.labelExportPath.Text = "Export CCD Path";
			this.labelExportPath.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelExportTimeOfDay
			// 
			this.labelExportTimeOfDay.Location = new System.Drawing.Point(8, 110);
			this.labelExportTimeOfDay.Name = "labelExportTimeOfDay";
			this.labelExportTimeOfDay.Size = new System.Drawing.Size(140, 23);
			this.labelExportTimeOfDay.TabIndex = 19;
			this.labelExportTimeOfDay.Text = "Export CCD Time of Day";
			this.labelExportTimeOfDay.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// dateTimeOfExportCCD
			// 
			this.dateTimeOfExportCCD.CustomFormat = " ";
			this.dateTimeOfExportCCD.Format = System.Windows.Forms.DateTimePickerFormat.Time;
			this.dateTimeOfExportCCD.Location = new System.Drawing.Point(154, 110);
			this.dateTimeOfExportCCD.Name = "dateTimeOfExportCCD";
			this.dateTimeOfExportCCD.ShowUpDown = true;
			this.dateTimeOfExportCCD.Size = new System.Drawing.Size(112, 23);
			this.dateTimeOfExportCCD.TabIndex = 20;
			this.dateTimeOfExportCCD.Value = new System.DateTime(2021, 4, 1, 21, 0, 0, 0);
			// 
			// butBrowse
			// 
			this.butBrowse.Location = new System.Drawing.Point(505, 83);
			this.butBrowse.Name = "butBrowse";
			this.butBrowse.Size = new System.Drawing.Size(30, 23);
			this.butBrowse.TabIndex = 21;
			this.butBrowse.Text = "...";
			this.butBrowse.UseVisualStyleBackColor = true;
			this.butBrowse.Click += new System.EventHandler(this.butBrowse_Click);
			// 
			// labelApiExport
			// 
			this.labelApiExport.Location = new System.Drawing.Point(8, 137);
			this.labelApiExport.Name = "labelApiExport";
			this.labelApiExport.Size = new System.Drawing.Size(527, 44);
			this.labelApiExport.TabIndex = 10;
			this.labelApiExport.Text = "The OpenPMS API writes the CCDs into this shared folder every 5 minutes for an hour from the time shown.";
			// 
			// FormHieSetup
			// 
			this.ClientSize = new System.Drawing.Size(543, 225);
			this.Controls.Add(this.labelApiExport);
			this.Controls.Add(this.butBrowse);
			this.Controls.Add(this.dateTimeOfExportCCD);
			this.Controls.Add(this.labelExportTimeOfDay);
			this.Controls.Add(this.textExportPath);
			this.Controls.Add(this.labelExportPath);
			this.Controls.Add(this.checkMedicaidOnly);
			this.Controls.Add(this.checkEnabled);
			this.Controls.Add(this.comboClinic);
			this.Controls.Add(this.butSave);
			this.Name = "FormHieSetup";
			this.Text = "HIE Setup";
			this.Load += new System.EventHandler(this.FormHieSetup_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private OpenPmsDental.UI.Button butSave;
		private UI.ComboBoxClinicPicker comboClinic;
		private OpenPmsDental.UI.CheckBox checkEnabled;
		private OpenPmsDental.UI.CheckBox checkMedicaidOnly;
		private System.Windows.Forms.TextBox textExportPath;
		private System.Windows.Forms.Label labelExportPath;
		private System.Windows.Forms.Label labelExportTimeOfDay;
		private System.Windows.Forms.DateTimePicker dateTimeOfExportCCD;
		private UI.Button butBrowse;
		private System.Windows.Forms.FolderBrowserDialog folderBrowserDialog;
		private System.Windows.Forms.Label labelApiExport;
	}
}