namespace OpenPmsDental{
	partial class FormTransworldSetup {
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
			this.checkEnabled = new OpenPmsDental.UI.CheckBox();
			this.textSftpPassword = new System.Windows.Forms.TextBox();
			this.textSftpUsername = new System.Windows.Forms.TextBox();
			this.labelSftpPassword = new System.Windows.Forms.Label();
			this.labelSftpUsername = new System.Windows.Forms.Label();
			this.textSftpAddress = new System.Windows.Forms.TextBox();
			this.labelSftpAddress = new System.Windows.Forms.Label();
			this.textClientIdAccelerator = new System.Windows.Forms.TextBox();
			this.labelClientIdAccelerator = new System.Windows.Forms.Label();
			this.labelClinic = new System.Windows.Forms.Label();
			this.comboClinic = new OpenPmsDental.UI.ComboBox();
			this.groupClinicSettings = new OpenPmsDental.UI.GroupBox();
			this.label2 = new System.Windows.Forms.Label();
			this.label1 = new System.Windows.Forms.Label();
			this.comboNegAdjType = new OpenPmsDental.UI.ComboBox();
			this.comboPosAdjType = new OpenPmsDental.UI.ComboBox();
			this.checkThankYouLetter = new OpenPmsDental.UI.CheckBox();
			this.groupServicesEnabled = new OpenPmsDental.UI.GroupBox();
			this.checkAccelService = new OpenPmsDental.UI.CheckBox();
			this.checkPRService = new OpenPmsDental.UI.CheckBox();
			this.checkCollService = new OpenPmsDental.UI.CheckBox();
			this.groupSftpServerInfo = new OpenPmsDental.UI.GroupBox();
			this.labelSftpPort = new System.Windows.Forms.Label();
			this.textSftpPort = new OpenPmsDental.ValidNum();
			this.groupClientIDs = new OpenPmsDental.UI.GroupBox();
			this.textClientIdCollection = new System.Windows.Forms.TextBox();
			this.labelClientIdCollection = new System.Windows.Forms.Label();
			this.labelClinicEnable = new System.Windows.Forms.Label();
			this.labelSendTimeOfDay = new System.Windows.Forms.Label();
			this.textUpdatesTimeOfDay = new System.Windows.Forms.TextBox();
			this.labelODService = new System.Windows.Forms.Label();
			this.labelSftpPasswordState = new System.Windows.Forms.Label();
			this.butTestConnection = new OpenPmsDental.UI.Button();
			this.groupSendActivity = new OpenPmsDental.UI.GroupBox();
			this.labelPaidInFullBillType = new System.Windows.Forms.Label();
			this.comboPaidInFullBillType = new OpenPmsDental.UI.ComboBox();
			this.numericSendFrequency = new System.Windows.Forms.NumericUpDown();
			this.comboSendFrequencyUnits = new OpenPmsDental.UI.ComboBox();
			this.labelSendFrequency = new System.Windows.Forms.Label();
			this.groupClinicSettings.SuspendLayout();
			this.groupServicesEnabled.SuspendLayout();
			this.groupSftpServerInfo.SuspendLayout();
			this.groupClientIDs.SuspendLayout();
			this.groupSendActivity.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this.numericSendFrequency)).BeginInit();
			this.SuspendLayout();
			// 
			// butSave
			// 
			this.butSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSave.Location = new System.Drawing.Point(345, 650);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 4;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			// 
			// checkEnabled
			// 
			this.checkEnabled.Location = new System.Drawing.Point(194, 8);
			this.checkEnabled.Name = "checkEnabled";
			this.checkEnabled.Size = new System.Drawing.Size(164, 20);
			this.checkEnabled.TabIndex = 1;
			this.checkEnabled.Text = "Enabled (affects all clinics)";
			// 
			// textSftpPassword
			// 
			this.textSftpPassword.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textSftpPassword.AutoSize = false;
			this.textSftpPassword.Location = new System.Drawing.Point(178, 104);
			this.textSftpPassword.Name = "textSftpPassword";
			this.textSftpPassword.PasswordChar = '*';
			this.textSftpPassword.Size = new System.Drawing.Size(110, 23);
			this.textSftpPassword.TabIndex = 5;
			// 
			// textSftpUsername
			// 
			this.textSftpUsername.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textSftpUsername.AutoSize = false;
			this.textSftpUsername.Location = new System.Drawing.Point(178, 77);
			this.textSftpUsername.Name = "textSftpUsername";
			this.textSftpUsername.Size = new System.Drawing.Size(210, 23);
			this.textSftpUsername.TabIndex = 4;
			// 
			// labelSftpPassword
			// 
			this.labelSftpPassword.Location = new System.Drawing.Point(108, 104);
			this.labelSftpPassword.Name = "labelSftpPassword";
			this.labelSftpPassword.Size = new System.Drawing.Size(64, 23);
			this.labelSftpPassword.TabIndex = 0;
			this.labelSftpPassword.Text = "Password";
			this.labelSftpPassword.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelSftpUsername
			// 
			this.labelSftpUsername.Location = new System.Drawing.Point(108, 77);
			this.labelSftpUsername.Name = "labelSftpUsername";
			this.labelSftpUsername.Size = new System.Drawing.Size(64, 23);
			this.labelSftpUsername.TabIndex = 0;
			this.labelSftpUsername.Text = "Username";
			this.labelSftpUsername.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textSftpAddress
			// 
			this.textSftpAddress.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textSftpAddress.AutoSize = false;
			this.textSftpAddress.Location = new System.Drawing.Point(178, 23);
			this.textSftpAddress.Name = "textSftpAddress";
			this.textSftpAddress.Size = new System.Drawing.Size(210, 23);
			this.textSftpAddress.TabIndex = 2;
			// 
			// labelSftpAddress
			// 
			this.labelSftpAddress.Location = new System.Drawing.Point(116, 23);
			this.labelSftpAddress.Name = "labelSftpAddress";
			this.labelSftpAddress.Size = new System.Drawing.Size(56, 23);
			this.labelSftpAddress.TabIndex = 0;
			this.labelSftpAddress.Text = "Address";
			this.labelSftpAddress.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textClientIdAccelerator
			// 
			this.textClientIdAccelerator.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textClientIdAccelerator.AutoSize = false;
			this.textClientIdAccelerator.Location = new System.Drawing.Point(178, 23);
			this.textClientIdAccelerator.Name = "textClientIdAccelerator";
			this.textClientIdAccelerator.Size = new System.Drawing.Size(210, 23);
			this.textClientIdAccelerator.TabIndex = 0;
			// 
			// labelClientIdAccelerator
			// 
			this.labelClientIdAccelerator.Location = new System.Drawing.Point(100, 23);
			this.labelClientIdAccelerator.Name = "labelClientIdAccelerator";
			this.labelClientIdAccelerator.Size = new System.Drawing.Size(72, 23);
			this.labelClientIdAccelerator.TabIndex = 0;
			this.labelClientIdAccelerator.Text = "Accelerator";
			this.labelClientIdAccelerator.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelClinic
			// 
			this.labelClinic.Location = new System.Drawing.Point(144, 66);
			this.labelClinic.Name = "labelClinic";
			this.labelClinic.Size = new System.Drawing.Size(44, 23);
			this.labelClinic.TabIndex = 0;
			this.labelClinic.Text = "Clinic";
			this.labelClinic.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboClinic
			// 
			this.comboClinic.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.comboClinic.Location = new System.Drawing.Point(194, 66);
			this.comboClinic.Name = "comboClinic";
			this.comboClinic.Size = new System.Drawing.Size(220, 23);
			this.comboClinic.TabIndex = 2;
			this.comboClinic.SelectionChangeCommitted += new System.EventHandler(this.comboClinic_SelectionChangeCommitted);
			// 
			// groupClinicSettings
			// 
			this.groupClinicSettings.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.groupClinicSettings.Controls.Add(this.label2);
			this.groupClinicSettings.Controls.Add(this.label1);
			this.groupClinicSettings.Controls.Add(this.comboNegAdjType);
			this.groupClinicSettings.Controls.Add(this.comboPosAdjType);
			this.groupClinicSettings.Controls.Add(this.checkThankYouLetter);
			this.groupClinicSettings.Controls.Add(this.groupServicesEnabled);
			this.groupClinicSettings.Controls.Add(this.groupSftpServerInfo);
			this.groupClinicSettings.Controls.Add(this.groupClientIDs);
			this.groupClinicSettings.Location = new System.Drawing.Point(8, 97);
			this.groupClinicSettings.Name = "groupClinicSettings";
			this.groupClinicSettings.Size = new System.Drawing.Size(412, 423);
			this.groupClinicSettings.TabIndex = 3;
			this.groupClinicSettings.TabStop = false;
			this.groupClinicSettings.Text = "Clinic Settings";
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(28, 392);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(152, 23);
			this.label2.TabIndex = 241;
			this.label2.Text = "Exclude Negative Adj Type";
			this.label2.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label1
			// 
			this.label1.Location = new System.Drawing.Point(36, 365);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(144, 23);
			this.label1.TabIndex = 240;
			this.label1.Text = "Exclude Positive Adj Type";
			this.label1.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboNegAdjType
			// 
			this.comboNegAdjType.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.comboNegAdjType.Location = new System.Drawing.Point(186, 392);
			this.comboNegAdjType.Name = "comboNegAdjType";
			this.comboNegAdjType.Size = new System.Drawing.Size(218, 23);
			this.comboNegAdjType.TabIndex = 239;
			// 
			// comboPosAdjType
			// 
			this.comboPosAdjType.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.comboPosAdjType.Location = new System.Drawing.Point(186, 365);
			this.comboPosAdjType.Name = "comboPosAdjType";
			this.comboPosAdjType.Size = new System.Drawing.Size(218, 23);
			this.comboPosAdjType.TabIndex = 238;
			// 
			// checkThankYouLetter
			// 
			this.checkThankYouLetter.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkThankYouLetter.Location = new System.Drawing.Point(186, 341);
			this.checkThankYouLetter.Name = "checkThankYouLetter";
			this.checkThankYouLetter.Size = new System.Drawing.Size(181, 20);
			this.checkThankYouLetter.TabIndex = 6;
			this.checkThankYouLetter.Text = "\"Paid in Full\" thank you letter";
			// 
			// groupServicesEnabled
			// 
			this.groupServicesEnabled.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.groupServicesEnabled.Controls.Add(this.checkAccelService);
			this.groupServicesEnabled.Controls.Add(this.checkPRService);
			this.groupServicesEnabled.Controls.Add(this.checkCollService);
			this.groupServicesEnabled.Location = new System.Drawing.Point(8, 23);
			this.groupServicesEnabled.Name = "groupServicesEnabled";
			this.groupServicesEnabled.Size = new System.Drawing.Size(396, 51);
			this.groupServicesEnabled.TabIndex = 8;
			this.groupServicesEnabled.TabStop = false;
			this.groupServicesEnabled.Text = "Services Enabled";
			// 
			// checkAccelService
			// 
			this.checkAccelService.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAccelService.Checked = true;
			this.checkAccelService.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkAccelService.Location = new System.Drawing.Point(8, 23);
			this.checkAccelService.Name = "checkAccelService";
			this.checkAccelService.Size = new System.Drawing.Size(84, 20);
			this.checkAccelService.TabIndex = 9;
			this.checkAccelService.Text = "Accelerator";
			this.checkAccelService.CheckedChanged += new System.EventHandler(this.checkAccelService_CheckedChanged);
			// 
			// checkPRService
			// 
			this.checkPRService.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPRService.Checked = true;
			this.checkPRService.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkPRService.Location = new System.Drawing.Point(98, 23);
			this.checkPRService.Name = "checkPRService";
			this.checkPRService.Size = new System.Drawing.Size(105, 20);
			this.checkPRService.TabIndex = 8;
			this.checkPRService.Text = "Profit Recovery";
			this.checkPRService.CheckedChanged += new System.EventHandler(this.checkPRService_CheckedChanged);
			// 
			// checkCollService
			// 
			this.checkCollService.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkCollService.Checked = true;
			this.checkCollService.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkCollService.Location = new System.Drawing.Point(209, 23);
			this.checkCollService.Name = "checkCollService";
			this.checkCollService.Size = new System.Drawing.Size(151, 20);
			this.checkCollService.TabIndex = 7;
			this.checkCollService.Text = "Professional Collections";
			this.checkCollService.CheckedChanged += new System.EventHandler(this.checkCollService_CheckedChanged);
			// 
			// groupSftpServerInfo
			// 
			this.groupSftpServerInfo.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.groupSftpServerInfo.Controls.Add(this.labelSftpPort);
			this.groupSftpServerInfo.Controls.Add(this.textSftpAddress);
			this.groupSftpServerInfo.Controls.Add(this.textSftpPort);
			this.groupSftpServerInfo.Controls.Add(this.labelSftpAddress);
			this.groupSftpServerInfo.Controls.Add(this.textSftpPassword);
			this.groupSftpServerInfo.Controls.Add(this.textSftpUsername);
			this.groupSftpServerInfo.Controls.Add(this.labelSftpPassword);
			this.groupSftpServerInfo.Controls.Add(this.labelSftpUsername);
			this.groupSftpServerInfo.Controls.Add(this.labelSftpPasswordState);
			this.groupSftpServerInfo.Controls.Add(this.butTestConnection);
			this.groupSftpServerInfo.Location = new System.Drawing.Point(8, 82);
			this.groupSftpServerInfo.Name = "groupSftpServerInfo";
			this.groupSftpServerInfo.Size = new System.Drawing.Size(396, 162);
			this.groupSftpServerInfo.TabIndex = 6;
			this.groupSftpServerInfo.TabStop = false;
			this.groupSftpServerInfo.Text = "SFTP Server Details";
			// 
			// labelSftpPasswordState
			// 
			this.labelSftpPasswordState.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelSftpPasswordState.Location = new System.Drawing.Point(292, 104);
			this.labelSftpPasswordState.Name = "labelSftpPasswordState";
			this.labelSftpPasswordState.Size = new System.Drawing.Size(96, 23);
			this.labelSftpPasswordState.TabIndex = 8;
			this.labelSftpPasswordState.Text = "Not read yet";
			this.labelSftpPasswordState.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butTestConnection
			// 
			this.butTestConnection.Location = new System.Drawing.Point(178, 131);
			this.butTestConnection.Name = "butTestConnection";
			this.butTestConnection.Size = new System.Drawing.Size(120, 24);
			this.butTestConnection.TabIndex = 9;
			this.butTestConnection.Text = "Test connection";
			this.butTestConnection.Click += new System.EventHandler(this.butTestConnection_Click);
			// 
			// labelSftpPort
			// 
			this.labelSftpPort.Location = new System.Drawing.Point(136, 50);
			this.labelSftpPort.Name = "labelSftpPort";
			this.labelSftpPort.Size = new System.Drawing.Size(36, 23);
			this.labelSftpPort.TabIndex = 0;
			this.labelSftpPort.Text = "Port";
			this.labelSftpPort.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textSftpPort
			// 
			this.textSftpPort.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textSftpPort.AutoSize = false;
			this.textSftpPort.Location = new System.Drawing.Point(178, 50);
			this.textSftpPort.MaxLength = 5;
			this.textSftpPort.MaxVal = 65535;
			this.textSftpPort.Name = "textSftpPort";
			this.textSftpPort.ShowZero = false;
			this.textSftpPort.Size = new System.Drawing.Size(108, 23);
			this.textSftpPort.TabIndex = 3;
			// 
			// groupClientIDs
			// 
			this.groupClientIDs.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.groupClientIDs.Controls.Add(this.textClientIdAccelerator);
			this.groupClientIDs.Controls.Add(this.textClientIdCollection);
			this.groupClientIDs.Controls.Add(this.labelClientIdAccelerator);
			this.groupClientIDs.Controls.Add(this.labelClientIdCollection);
			this.groupClientIDs.Location = new System.Drawing.Point(8, 252);
			this.groupClientIDs.Name = "groupClientIDs";
			this.groupClientIDs.Size = new System.Drawing.Size(396, 81);
			this.groupClientIDs.TabIndex = 7;
			this.groupClientIDs.TabStop = false;
			this.groupClientIDs.Text = "Client IDs";
			// 
			// textClientIdCollection
			// 
			this.textClientIdCollection.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textClientIdCollection.AutoSize = false;
			this.textClientIdCollection.Location = new System.Drawing.Point(178, 50);
			this.textClientIdCollection.Name = "textClientIdCollection";
			this.textClientIdCollection.Size = new System.Drawing.Size(210, 23);
			this.textClientIdCollection.TabIndex = 1;
			// 
			// labelClientIdCollection
			// 
			this.labelClientIdCollection.Location = new System.Drawing.Point(20, 50);
			this.labelClientIdCollection.Name = "labelClientIdCollection";
			this.labelClientIdCollection.Size = new System.Drawing.Size(152, 23);
			this.labelClientIdCollection.TabIndex = 0;
			this.labelClientIdCollection.Text = "Profit Recovery/Collection";
			this.labelClientIdCollection.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelClinicEnable
			// 
			this.labelClinicEnable.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelClinicEnable.Location = new System.Drawing.Point(8, 32);
			this.labelClinicEnable.Name = "labelClinicEnable";
			this.labelClinicEnable.Size = new System.Drawing.Size(412, 32);
			this.labelClinicEnable.TabIndex = 0;
			this.labelClinicEnable.Text = "To enable Transworld Systems for a clinic, set the ID(s),\r\nSFTP address and port," +
    " and login credentials for that clinic.";
			this.labelClinicEnable.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelSendTimeOfDay
			// 
			this.labelSendTimeOfDay.Location = new System.Drawing.Point(8, 23);
			this.labelSendTimeOfDay.Name = "labelSendTimeOfDay";
			this.labelSendTimeOfDay.Size = new System.Drawing.Size(172, 23);
			this.labelSendTimeOfDay.TabIndex = 233;
			this.labelSendTimeOfDay.Text = "Send time";
			this.labelSendTimeOfDay.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textUpdatesTimeOfDay
			// 
			this.textUpdatesTimeOfDay.AutoSize = false;
			this.textUpdatesTimeOfDay.Location = new System.Drawing.Point(186, 23);
			this.textUpdatesTimeOfDay.Name = "textUpdatesTimeOfDay";
			this.textUpdatesTimeOfDay.Size = new System.Drawing.Size(56, 23);
			this.textUpdatesTimeOfDay.TabIndex = 232;
			this.textUpdatesTimeOfDay.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// labelODService
			// 
			this.labelODService.Location = new System.Drawing.Point(248, 23);
			this.labelODService.Name = "labelODService";
			this.labelODService.Size = new System.Drawing.Size(136, 23);
			this.labelODService.TabIndex = 2;
			this.labelODService.Text = "(by the OpenPMS API)";
			this.labelODService.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// groupSendActivity
			// 
			this.groupSendActivity.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.groupSendActivity.Controls.Add(this.labelPaidInFullBillType);
			this.groupSendActivity.Controls.Add(this.comboPaidInFullBillType);
			this.groupSendActivity.Controls.Add(this.numericSendFrequency);
			this.groupSendActivity.Controls.Add(this.comboSendFrequencyUnits);
			this.groupSendActivity.Controls.Add(this.labelSendFrequency);
			this.groupSendActivity.Controls.Add(this.labelSendTimeOfDay);
			this.groupSendActivity.Controls.Add(this.labelODService);
			this.groupSendActivity.Controls.Add(this.textUpdatesTimeOfDay);
			this.groupSendActivity.Location = new System.Drawing.Point(8, 528);
			this.groupSendActivity.Name = "groupSendActivity";
			this.groupSendActivity.Size = new System.Drawing.Size(412, 108);
			this.groupSendActivity.TabIndex = 234;
			this.groupSendActivity.TabStop = false;
			this.groupSendActivity.Text = "Account Activity Updates (affects all clinics)";
			// 
			// labelPaidInFullBillType
			// 
			this.labelPaidInFullBillType.Location = new System.Drawing.Point(44, 77);
			this.labelPaidInFullBillType.Name = "labelPaidInFullBillType";
			this.labelPaidInFullBillType.Size = new System.Drawing.Size(136, 23);
			this.labelPaidInFullBillType.TabIndex = 238;
			this.labelPaidInFullBillType.Text = "Paid in Full Billing Type";
			this.labelPaidInFullBillType.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboPaidInFullBillType
			// 
			this.comboPaidInFullBillType.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.comboPaidInFullBillType.Location = new System.Drawing.Point(186, 77);
			this.comboPaidInFullBillType.Name = "comboPaidInFullBillType";
			this.comboPaidInFullBillType.Size = new System.Drawing.Size(218, 23);
			this.comboPaidInFullBillType.TabIndex = 237;
			// 
			// numericSendFrequency
			// 
			this.numericSendFrequency.Location = new System.Drawing.Point(186, 50);
			this.numericSendFrequency.Maximum = new decimal(new int[] {
            60,
            0,
            0,
            0});
			this.numericSendFrequency.Minimum = new decimal(new int[] {
            1,
            0,
            0,
            0});
			this.numericSendFrequency.Name = "numericSendFrequency";
			this.numericSendFrequency.Size = new System.Drawing.Size(60, 23);
			this.numericSendFrequency.TabIndex = 236;
			this.numericSendFrequency.Value = new decimal(new int[] {
            1,
            0,
            0,
            0});
			// 
			// comboSendFrequencyUnits
			// 
			this.comboSendFrequencyUnits.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.comboSendFrequencyUnits.Location = new System.Drawing.Point(252, 50);
			this.comboSendFrequencyUnits.Name = "comboSendFrequencyUnits";
			this.comboSendFrequencyUnits.Size = new System.Drawing.Size(152, 23);
			this.comboSendFrequencyUnits.TabIndex = 235;
			this.comboSendFrequencyUnits.SelectedIndexChanged += new System.EventHandler(this.comboSendFrequencyUnits_SelectedIndexChanged);
			// 
			// labelSendFrequency
			// 
			this.labelSendFrequency.Location = new System.Drawing.Point(100, 50);
			this.labelSendFrequency.Name = "labelSendFrequency";
			this.labelSendFrequency.Size = new System.Drawing.Size(80, 23);
			this.labelSendFrequency.TabIndex = 234;
			this.labelSendFrequency.Text = "Repeat Every";
			this.labelSendFrequency.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// FormTransworldSetup
			// 
			this.ClientSize = new System.Drawing.Size(428, 682);
			this.Controls.Add(this.groupSendActivity);
			this.Controls.Add(this.labelClinicEnable);
			this.Controls.Add(this.groupClinicSettings);
			this.Controls.Add(this.labelClinic);
			this.Controls.Add(this.comboClinic);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.checkEnabled);
			this.Name = "FormTransworldSetup";
			this.Text = "Transworld SFTP Setup";
			this.Load += new System.EventHandler(this.FormTransworldSetup_Load);
			this.Shown += new System.EventHandler(this.FormTransworldSetup_Shown);
			this.groupClinicSettings.ResumeLayout(false);
			this.groupServicesEnabled.ResumeLayout(false);
			this.groupSftpServerInfo.ResumeLayout(false);
			this.groupSftpServerInfo.PerformLayout();
			this.groupClientIDs.ResumeLayout(false);
			this.groupClientIDs.PerformLayout();
			this.groupSendActivity.ResumeLayout(false);
			this.groupSendActivity.PerformLayout();
			((System.ComponentModel.ISupportInitialize)(this.numericSendFrequency)).EndInit();
			this.ResumeLayout(false);

		}

		#endregion

		private OpenPmsDental.UI.Button butSave;
		private OpenPmsDental.UI.CheckBox checkEnabled;
		private System.Windows.Forms.TextBox textSftpPassword;
		private System.Windows.Forms.TextBox textSftpUsername;
		private System.Windows.Forms.Label labelSftpPassword;
		private System.Windows.Forms.Label labelSftpUsername;
		private System.Windows.Forms.TextBox textSftpAddress;
		private System.Windows.Forms.Label labelSftpAddress;
		private System.Windows.Forms.TextBox textClientIdAccelerator;
		private System.Windows.Forms.Label labelClientIdAccelerator;
		private System.Windows.Forms.Label labelClinic;
		private OpenPmsDental.UI.ComboBox comboClinic;
		private OpenPmsDental.UI.GroupBox groupClinicSettings;
		private System.Windows.Forms.TextBox textClientIdCollection;
		private System.Windows.Forms.Label labelClientIdCollection;
		private OpenPmsDental.UI.CheckBox checkThankYouLetter;
		private ValidNum textSftpPort;
		private System.Windows.Forms.Label labelSftpPort;
		private System.Windows.Forms.Label labelClinicEnable;
		private OpenPmsDental.UI.GroupBox groupSftpServerInfo;
		private OpenPmsDental.UI.GroupBox groupClientIDs;
		private System.Windows.Forms.Label labelSendTimeOfDay;
		private System.Windows.Forms.TextBox textUpdatesTimeOfDay;
		private System.Windows.Forms.Label labelODService;
		private System.Windows.Forms.Label labelSftpPasswordState;
		private OpenPmsDental.UI.Button butTestConnection;
		private OpenPmsDental.UI.GroupBox groupSendActivity;
		private System.Windows.Forms.NumericUpDown numericSendFrequency;
		private OpenPmsDental.UI.ComboBox comboSendFrequencyUnits;
		private System.Windows.Forms.Label labelSendFrequency;
		private OpenPmsDental.UI.GroupBox groupServicesEnabled;
		private OpenPmsDental.UI.CheckBox checkAccelService;
		private OpenPmsDental.UI.CheckBox checkPRService;
		private OpenPmsDental.UI.CheckBox checkCollService;
		private System.Windows.Forms.Label labelPaidInFullBillType;
		private UI.ComboBox comboPaidInFullBillType;
		private UI.ComboBox comboNegAdjType;
		private UI.ComboBox comboPosAdjType;
		private System.Windows.Forms.Label label2;
		private System.Windows.Forms.Label label1;
	}
}