namespace OpenPmsDental{
	partial class FormErxSetup {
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
			this.groupErxOptions = new OpenPmsDental.UI.GroupBox();
			this.radioDoseSpotLegacy = new System.Windows.Forms.RadioButton();
			this.radioDoseSpot = new System.Windows.Forms.RadioButton();
			this.radioNewCrop = new System.Windows.Forms.RadioButton();
			this.labelInfo = new System.Windows.Forms.Label();
			this.tabControlVendors = new OpenPmsDental.UI.TabControl();
			this.tabPageDoseSpot = new OpenPmsDental.UI.TabPage();
			this.labelDoseSpotEnvironment = new System.Windows.Forms.Label();
			this.comboDoseSpotEnvironment = new System.Windows.Forms.ComboBox();
			this.labelSubscriptionKey = new System.Windows.Forms.Label();
			this.textSubscriptionKey = new System.Windows.Forms.TextBox();
			this.checkShowSubscriptionKey = new OpenPmsDental.UI.CheckBox();
			this.checkShowHiddenClinics = new OpenPmsDental.UI.CheckBox();
			this.checkDoseSpotByServer = new OpenPmsDental.UI.CheckBox();
			this.gridProperties = new OpenPmsDental.UI.GridOD();
			this.butDelete = new OpenPmsDental.UI.Button();
			this.butDoseSpotTest = new OpenPmsDental.UI.Button();
			this.tabPageNewCrop = new OpenPmsDental.UI.TabPage();
			this.labelNewCropEnvironment = new System.Windows.Forms.Label();
			this.comboNewCropEnvironment = new System.Windows.Forms.ComboBox();
			this.labelPartnerName = new System.Windows.Forms.Label();
			this.textPartnerName = new System.Windows.Forms.TextBox();
			this.labelAccountName = new System.Windows.Forms.Label();
			this.textAccountName = new System.Windows.Forms.TextBox();
			this.labelPassword = new System.Windows.Forms.Label();
			this.textPassword = new System.Windows.Forms.TextBox();
			this.checkShowPassword = new OpenPmsDental.UI.CheckBox();
			this.labelAccountId = new System.Windows.Forms.Label();
			this.textAccountId = new System.Windows.Forms.TextBox();
			this.butGenerateAccountId = new OpenPmsDental.UI.Button();
			this.butClearAccountId = new OpenPmsDental.UI.Button();
			this.labelSiteId = new System.Windows.Forms.Label();
			this.textSiteId = new System.Windows.Forms.TextBox();
			this.labelProductName = new System.Windows.Forms.Label();
			this.textProductName = new System.Windows.Forms.TextBox();
			this.label7 = new System.Windows.Forms.Label();
			this.textNewCropAccountID = new System.Windows.Forms.TextBox();
			this.butNewCropTest = new OpenPmsDental.UI.Button();
			this.gridNewCropProviders = new OpenPmsDental.UI.GridOD();
			this.groupErxOptions.SuspendLayout();
			this.tabControlVendors.SuspendLayout();
			this.tabPageDoseSpot.SuspendLayout();
			this.tabPageNewCrop.SuspendLayout();
			this.SuspendLayout();
			//
			// butSave
			//
			this.butSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSave.Location = new System.Drawing.Point(697, 597);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 3;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			//
			// checkEnabled
			//
			this.checkEnabled.Location = new System.Drawing.Point(12, 8);
			this.checkEnabled.Name = "checkEnabled";
			this.checkEnabled.Size = new System.Drawing.Size(66, 20);
			this.checkEnabled.TabIndex = 42;
			this.checkEnabled.Text = "Enabled";
			//
			// groupErxOptions
			//
			this.groupErxOptions.Controls.Add(this.radioDoseSpotLegacy);
			this.groupErxOptions.Controls.Add(this.radioDoseSpot);
			this.groupErxOptions.Controls.Add(this.radioNewCrop);
			this.groupErxOptions.Location = new System.Drawing.Point(12, 32);
			this.groupErxOptions.Name = "groupErxOptions";
			this.groupErxOptions.Size = new System.Drawing.Size(171, 99);
			this.groupErxOptions.TabIndex = 43;
			this.groupErxOptions.Text = "eRx Solution";
			//
			// radioDoseSpotLegacy
			//
			this.radioDoseSpotLegacy.Location = new System.Drawing.Point(8, 71);
			this.radioDoseSpotLegacy.Name = "radioDoseSpotLegacy";
			this.radioDoseSpotLegacy.Size = new System.Drawing.Size(154, 20);
			this.radioDoseSpotLegacy.TabIndex = 2;
			this.radioDoseSpotLegacy.Text = "DoseSpot with NewCrop";
			this.radioDoseSpotLegacy.UseVisualStyleBackColor = true;
			this.radioDoseSpotLegacy.Click += new System.EventHandler(this.radioDoseSpotLegacy_Click);
			//
			// radioDoseSpot
			//
			this.radioDoseSpot.Location = new System.Drawing.Point(8, 47);
			this.radioDoseSpot.Name = "radioDoseSpot";
			this.radioDoseSpot.Size = new System.Drawing.Size(75, 20);
			this.radioDoseSpot.TabIndex = 1;
			this.radioDoseSpot.Text = "DoseSpot";
			this.radioDoseSpot.UseVisualStyleBackColor = true;
			this.radioDoseSpot.Click += new System.EventHandler(this.radioDoseSpot_Click);
			//
			// radioNewCrop
			//
			this.radioNewCrop.Checked = true;
			this.radioNewCrop.Location = new System.Drawing.Point(8, 23);
			this.radioNewCrop.Name = "radioNewCrop";
			this.radioNewCrop.Size = new System.Drawing.Size(75, 20);
			this.radioNewCrop.TabIndex = 0;
			this.radioNewCrop.TabStop = true;
			this.radioNewCrop.Text = "NewCrop";
			this.radioNewCrop.UseVisualStyleBackColor = true;
			this.radioNewCrop.Click += new System.EventHandler(this.radioNewCrop_Click);
			//
			// labelInfo
			//
			this.labelInfo.Location = new System.Drawing.Point(189, 32);
			this.labelInfo.Name = "labelInfo";
			this.labelInfo.Size = new System.Drawing.Size(558, 62);
			this.labelInfo.TabIndex = 64;
			this.labelInfo.Text = "Prescriptions are written in the eRx vendor\'s own screens, opened from the Chart. Enter the values the office\'s agreement with the vendor provides. Keys and passwords are stored encrypted, and changing them needs the high-security program property permission. Nothing is sent to the vendor until eRx is enabled and its values are entered.";
			//
			// tabControlVendors
			//
			this.tabControlVendors.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.tabControlVendors.Controls.Add(this.tabPageDoseSpot);
			this.tabControlVendors.Controls.Add(this.tabPageNewCrop);
			this.tabControlVendors.Location = new System.Drawing.Point(12, 139);
			this.tabControlVendors.Name = "tabControlVendors";
			this.tabControlVendors.Size = new System.Drawing.Size(758, 446);
			this.tabControlVendors.TabIndex = 65;
			//
			// tabPageDoseSpot
			//
			this.tabPageDoseSpot.Controls.Add(this.labelDoseSpotEnvironment);
			this.tabPageDoseSpot.Controls.Add(this.comboDoseSpotEnvironment);
			this.tabPageDoseSpot.Controls.Add(this.labelSubscriptionKey);
			this.tabPageDoseSpot.Controls.Add(this.textSubscriptionKey);
			this.tabPageDoseSpot.Controls.Add(this.checkShowSubscriptionKey);
			this.tabPageDoseSpot.Controls.Add(this.checkShowHiddenClinics);
			this.tabPageDoseSpot.Controls.Add(this.checkDoseSpotByServer);
			this.tabPageDoseSpot.Controls.Add(this.gridProperties);
			this.tabPageDoseSpot.Controls.Add(this.butDelete);
			this.tabPageDoseSpot.Controls.Add(this.butDoseSpotTest);
			this.tabPageDoseSpot.Location = new System.Drawing.Point(2, 21);
			this.tabPageDoseSpot.Name = "tabPageDoseSpot";
			this.tabPageDoseSpot.Padding = new System.Windows.Forms.Padding(3);
			this.tabPageDoseSpot.Size = new System.Drawing.Size(752, 423);
			this.tabPageDoseSpot.TabIndex = 0;
			this.tabPageDoseSpot.Text = "DoseSpot";
			//
			// labelDoseSpotEnvironment
			//
			this.labelDoseSpotEnvironment.Location = new System.Drawing.Point(48, 8);
			this.labelDoseSpotEnvironment.Name = "labelDoseSpotEnvironment";
			this.labelDoseSpotEnvironment.Size = new System.Drawing.Size(80, 23);
			this.labelDoseSpotEnvironment.TabIndex = 0;
			this.labelDoseSpotEnvironment.Text = "Environment";
			this.labelDoseSpotEnvironment.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboDoseSpotEnvironment
			//
			this.comboDoseSpotEnvironment.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
			this.comboDoseSpotEnvironment.Location = new System.Drawing.Point(134, 8);
			this.comboDoseSpotEnvironment.Name = "comboDoseSpotEnvironment";
			this.comboDoseSpotEnvironment.Size = new System.Drawing.Size(140, 21);
			this.comboDoseSpotEnvironment.TabIndex = 1;
			//
			// labelSubscriptionKey
			//
			this.labelSubscriptionKey.Location = new System.Drawing.Point(28, 35);
			this.labelSubscriptionKey.Name = "labelSubscriptionKey";
			this.labelSubscriptionKey.Size = new System.Drawing.Size(100, 23);
			this.labelSubscriptionKey.TabIndex = 2;
			this.labelSubscriptionKey.Text = "Subscription Key";
			this.labelSubscriptionKey.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textSubscriptionKey
			//
			this.textSubscriptionKey.Location = new System.Drawing.Point(134, 35);
			this.textSubscriptionKey.Name = "textSubscriptionKey";
			this.textSubscriptionKey.Size = new System.Drawing.Size(300, 20);
			this.textSubscriptionKey.TabIndex = 3;
			this.textSubscriptionKey.UseSystemPasswordChar = true;
			//
			// checkShowSubscriptionKey
			//
			this.checkShowSubscriptionKey.Location = new System.Drawing.Point(440, 36);
			this.checkShowSubscriptionKey.Name = "checkShowSubscriptionKey";
			this.checkShowSubscriptionKey.Size = new System.Drawing.Size(74, 20);
			this.checkShowSubscriptionKey.TabIndex = 4;
			this.checkShowSubscriptionKey.Text = "Show key";
			this.checkShowSubscriptionKey.CheckedChanged += new System.EventHandler(this.checkShowSubscriptionKey_CheckedChanged);
			//
			// checkDoseSpotByServer
			//
			this.checkDoseSpotByServer.Location = new System.Drawing.Point(290, 9);
			this.checkDoseSpotByServer.Name = "checkDoseSpotByServer";
			this.checkDoseSpotByServer.Size = new System.Drawing.Size(400, 20);
			this.checkDoseSpotByServer.TabIndex = 2;
			this.checkDoseSpotByServer.Text = "The server contacts DoseSpot (keys stay on the server)";
			this.checkDoseSpotByServer.Visible = false;
			//
			// checkShowHiddenClinics
			//
			this.checkShowHiddenClinics.Location = new System.Drawing.Point(134, 62);
			this.checkShowHiddenClinics.Name = "checkShowHiddenClinics";
			this.checkShowHiddenClinics.Size = new System.Drawing.Size(133, 20);
			this.checkShowHiddenClinics.TabIndex = 6;
			this.checkShowHiddenClinics.Text = "Show Hidden Clinics";
			this.checkShowHiddenClinics.CheckedChanged += new System.EventHandler(this.checkShowHiddenClinics_CheckedChanged);
			//
			// gridProperties
			//
			this.gridProperties.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridProperties.Location = new System.Drawing.Point(8, 86);
			this.gridProperties.Name = "gridProperties";
			this.gridProperties.Size = new System.Drawing.Size(732, 296);
			this.gridProperties.TabIndex = 5;
			this.gridProperties.Title = "Clinics";
			this.gridProperties.TranslationName = "GridProperties";
			this.gridProperties.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridProperties_CellDoubleClick);
			//
			// butDelete
			//
			this.butDelete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butDelete.Icon = OpenPmsDental.UI.EnumIcons.DeleteX;
			this.butDelete.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butDelete.Location = new System.Drawing.Point(8, 386);
			this.butDelete.Name = "butDelete";
			this.butDelete.Size = new System.Drawing.Size(88, 24);
			this.butDelete.TabIndex = 63;
			this.butDelete.Text = "&Delete";
			this.butDelete.Click += new System.EventHandler(this.butDelete_Click);
			//
			// butDoseSpotTest
			//
			this.butDoseSpotTest.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butDoseSpotTest.Location = new System.Drawing.Point(632, 386);
			this.butDoseSpotTest.Name = "butDoseSpotTest";
			this.butDoseSpotTest.Size = new System.Drawing.Size(110, 24);
			this.butDoseSpotTest.TabIndex = 64;
			this.butDoseSpotTest.Text = "Test Connection";
			this.butDoseSpotTest.Click += new System.EventHandler(this.butDoseSpotTest_Click);
			//
			// tabPageNewCrop
			//
			this.tabPageNewCrop.Controls.Add(this.labelNewCropEnvironment);
			this.tabPageNewCrop.Controls.Add(this.comboNewCropEnvironment);
			this.tabPageNewCrop.Controls.Add(this.labelPartnerName);
			this.tabPageNewCrop.Controls.Add(this.textPartnerName);
			this.tabPageNewCrop.Controls.Add(this.labelAccountName);
			this.tabPageNewCrop.Controls.Add(this.textAccountName);
			this.tabPageNewCrop.Controls.Add(this.labelPassword);
			this.tabPageNewCrop.Controls.Add(this.textPassword);
			this.tabPageNewCrop.Controls.Add(this.checkShowPassword);
			this.tabPageNewCrop.Controls.Add(this.labelAccountId);
			this.tabPageNewCrop.Controls.Add(this.textAccountId);
			this.tabPageNewCrop.Controls.Add(this.butGenerateAccountId);
			this.tabPageNewCrop.Controls.Add(this.butClearAccountId);
			this.tabPageNewCrop.Controls.Add(this.labelSiteId);
			this.tabPageNewCrop.Controls.Add(this.textSiteId);
			this.tabPageNewCrop.Controls.Add(this.labelProductName);
			this.tabPageNewCrop.Controls.Add(this.textProductName);
			this.tabPageNewCrop.Controls.Add(this.label7);
			this.tabPageNewCrop.Controls.Add(this.textNewCropAccountID);
			this.tabPageNewCrop.Controls.Add(this.butNewCropTest);
			this.tabPageNewCrop.Controls.Add(this.gridNewCropProviders);
			this.tabPageNewCrop.Location = new System.Drawing.Point(2, 21);
			this.tabPageNewCrop.Name = "tabPageNewCrop";
			this.tabPageNewCrop.Padding = new System.Windows.Forms.Padding(3);
			this.tabPageNewCrop.Size = new System.Drawing.Size(754, 423);
			this.tabPageNewCrop.TabIndex = 1;
			this.tabPageNewCrop.Text = "NewCrop";
			//
			// labelNewCropEnvironment
			//
			this.labelNewCropEnvironment.Location = new System.Drawing.Point(48, 8);
			this.labelNewCropEnvironment.Name = "labelNewCropEnvironment";
			this.labelNewCropEnvironment.Size = new System.Drawing.Size(80, 23);
			this.labelNewCropEnvironment.TabIndex = 0;
			this.labelNewCropEnvironment.Text = "Environment";
			this.labelNewCropEnvironment.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboNewCropEnvironment
			//
			this.comboNewCropEnvironment.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
			this.comboNewCropEnvironment.Location = new System.Drawing.Point(134, 8);
			this.comboNewCropEnvironment.Name = "comboNewCropEnvironment";
			this.comboNewCropEnvironment.Size = new System.Drawing.Size(140, 21);
			this.comboNewCropEnvironment.TabIndex = 1;
			//
			// labelPartnerName
			//
			this.labelPartnerName.Location = new System.Drawing.Point(44, 35);
			this.labelPartnerName.Name = "labelPartnerName";
			this.labelPartnerName.Size = new System.Drawing.Size(84, 23);
			this.labelPartnerName.TabIndex = 2;
			this.labelPartnerName.Text = "Partner Name";
			this.labelPartnerName.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textPartnerName
			//
			this.textPartnerName.Location = new System.Drawing.Point(134, 35);
			this.textPartnerName.Name = "textPartnerName";
			this.textPartnerName.Size = new System.Drawing.Size(200, 20);
			this.textPartnerName.TabIndex = 3;
			//
			// labelAccountName
			//
			this.labelAccountName.Location = new System.Drawing.Point(36, 62);
			this.labelAccountName.Name = "labelAccountName";
			this.labelAccountName.Size = new System.Drawing.Size(92, 23);
			this.labelAccountName.TabIndex = 4;
			this.labelAccountName.Text = "Account Name";
			this.labelAccountName.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textAccountName
			//
			this.textAccountName.Location = new System.Drawing.Point(134, 62);
			this.textAccountName.Name = "textAccountName";
			this.textAccountName.Size = new System.Drawing.Size(200, 20);
			this.textAccountName.TabIndex = 5;
			//
			// labelPassword
			//
			this.labelPassword.Location = new System.Drawing.Point(64, 89);
			this.labelPassword.Name = "labelPassword";
			this.labelPassword.Size = new System.Drawing.Size(64, 23);
			this.labelPassword.TabIndex = 6;
			this.labelPassword.Text = "Password";
			this.labelPassword.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textPassword
			//
			this.textPassword.Location = new System.Drawing.Point(134, 89);
			this.textPassword.Name = "textPassword";
			this.textPassword.Size = new System.Drawing.Size(200, 20);
			this.textPassword.TabIndex = 7;
			this.textPassword.UseSystemPasswordChar = true;
			//
			// checkShowPassword
			//
			this.checkShowPassword.Location = new System.Drawing.Point(340, 88);
			this.checkShowPassword.Name = "checkShowPassword";
			this.checkShowPassword.Size = new System.Drawing.Size(52, 20);
			this.checkShowPassword.TabIndex = 8;
			this.checkShowPassword.Text = "Show";
			this.checkShowPassword.CheckedChanged += new System.EventHandler(this.checkShowPassword_CheckedChanged);
			//
			// labelAccountId
			//
			this.labelAccountId.Location = new System.Drawing.Point(56, 116);
			this.labelAccountId.Name = "labelAccountId";
			this.labelAccountId.Size = new System.Drawing.Size(72, 23);
			this.labelAccountId.TabIndex = 9;
			this.labelAccountId.Text = "Account ID";
			this.labelAccountId.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textAccountId
			//
			this.textAccountId.Location = new System.Drawing.Point(134, 116);
			this.textAccountId.Name = "textAccountId";
			this.textAccountId.Size = new System.Drawing.Size(200, 20);
			this.textAccountId.TabIndex = 10;
			//
			// butGenerateAccountId
			//
			this.butGenerateAccountId.Location = new System.Drawing.Point(340, 112);
			this.butGenerateAccountId.Name = "butGenerateAccountId";
			this.butGenerateAccountId.Size = new System.Drawing.Size(70, 24);
			this.butGenerateAccountId.TabIndex = 11;
			this.butGenerateAccountId.Text = "Generate";
			this.butGenerateAccountId.Click += new System.EventHandler(this.butGenerateAccountId_Click);
			//
			// butClearAccountId
			//
			this.butClearAccountId.Location = new System.Drawing.Point(414, 112);
			this.butClearAccountId.Name = "butClearAccountId";
			this.butClearAccountId.Size = new System.Drawing.Size(60, 24);
			this.butClearAccountId.TabIndex = 12;
			this.butClearAccountId.Text = "Clear";
			this.butClearAccountId.UseVisualStyleBackColor = true;
			this.butClearAccountId.Click += new System.EventHandler(this.butClearAccountId_Click);
			//
			// labelSiteId
			//
			this.labelSiteId.Location = new System.Drawing.Point(84, 143);
			this.labelSiteId.Name = "labelSiteId";
			this.labelSiteId.Size = new System.Drawing.Size(44, 23);
			this.labelSiteId.TabIndex = 13;
			this.labelSiteId.Text = "Site ID";
			this.labelSiteId.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textSiteId
			//
			this.textSiteId.Location = new System.Drawing.Point(134, 143);
			this.textSiteId.Name = "textSiteId";
			this.textSiteId.Size = new System.Drawing.Size(60, 20);
			this.textSiteId.TabIndex = 14;
			//
			// labelProductName
			//
			this.labelProductName.Location = new System.Drawing.Point(40, 170);
			this.labelProductName.Name = "labelProductName";
			this.labelProductName.Size = new System.Drawing.Size(88, 23);
			this.labelProductName.TabIndex = 15;
			this.labelProductName.Text = "Product Name";
			this.labelProductName.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textProductName
			//
			this.textProductName.Location = new System.Drawing.Point(134, 170);
			this.textProductName.Name = "textProductName";
			this.textProductName.Size = new System.Drawing.Size(200, 20);
			this.textProductName.TabIndex = 16;
			//
			// label7
			//
			this.label7.Location = new System.Drawing.Point(8, 197);
			this.label7.Name = "label7";
			this.label7.Size = new System.Drawing.Size(120, 23);
			this.label7.TabIndex = 17;
			this.label7.Text = "Previous Account ID";
			this.label7.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textNewCropAccountID
			//
			this.textNewCropAccountID.Location = new System.Drawing.Point(134, 197);
			this.textNewCropAccountID.Name = "textNewCropAccountID";
			this.textNewCropAccountID.ReadOnly = true;
			this.textNewCropAccountID.Size = new System.Drawing.Size(200, 20);
			this.textNewCropAccountID.TabIndex = 18;
			//
			// butNewCropTest
			//
			this.butNewCropTest.Location = new System.Drawing.Point(134, 224);
			this.butNewCropTest.Name = "butNewCropTest";
			this.butNewCropTest.Size = new System.Drawing.Size(110, 24);
			this.butNewCropTest.TabIndex = 19;
			this.butNewCropTest.Text = "Test Connection";
			this.butNewCropTest.Click += new System.EventHandler(this.butNewCropTest_Click);
			//
			// gridNewCropProviders
			//
			this.gridNewCropProviders.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridNewCropProviders.Location = new System.Drawing.Point(486, 8);
			this.gridNewCropProviders.Name = "gridNewCropProviders";
			this.gridNewCropProviders.Size = new System.Drawing.Size(260, 405);
			this.gridNewCropProviders.TabIndex = 20;
			this.gridNewCropProviders.Title = "Providers Enabled for NewCrop";
			this.gridNewCropProviders.TranslationName = "GridNewCropProviders";
			this.gridNewCropProviders.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridNewCropProviders_CellDoubleClick);
			//
			// FormErxSetup
			//
			this.ClientSize = new System.Drawing.Size(780, 629);
			this.Controls.Add(this.tabControlVendors);
			this.Controls.Add(this.labelInfo);
			this.Controls.Add(this.groupErxOptions);
			this.Controls.Add(this.checkEnabled);
			this.Controls.Add(this.butSave);
			this.Name = "FormErxSetup";
			this.Text = "eRx Setup";
			this.Load += new System.EventHandler(this.FormErxSetup_Load);
			this.groupErxOptions.ResumeLayout(false);
			this.tabPageDoseSpot.ResumeLayout(false);
			this.tabPageDoseSpot.PerformLayout();
			this.tabPageNewCrop.ResumeLayout(false);
			this.tabPageNewCrop.PerformLayout();
			this.tabControlVendors.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion

		private OpenPmsDental.UI.Button butSave;
		private OpenPmsDental.UI.CheckBox checkEnabled;
		private OpenPmsDental.UI.GroupBox groupErxOptions;
		private System.Windows.Forms.RadioButton radioDoseSpot;
		private System.Windows.Forms.RadioButton radioNewCrop;
		private System.Windows.Forms.RadioButton radioDoseSpotLegacy;
		private System.Windows.Forms.Label labelInfo;
		private OpenPmsDental.UI.TabControl tabControlVendors;
		private OpenPmsDental.UI.TabPage tabPageDoseSpot;
		private System.Windows.Forms.Label labelDoseSpotEnvironment;
		private System.Windows.Forms.ComboBox comboDoseSpotEnvironment;
		private System.Windows.Forms.Label labelSubscriptionKey;
		private System.Windows.Forms.TextBox textSubscriptionKey;
		private OpenPmsDental.UI.CheckBox checkDoseSpotByServer;
		private OpenPmsDental.UI.CheckBox checkShowSubscriptionKey;
		private OpenPmsDental.UI.CheckBox checkShowHiddenClinics;
		private UI.GridOD gridProperties;
		private UI.Button butDelete;
		private UI.Button butDoseSpotTest;
		private OpenPmsDental.UI.TabPage tabPageNewCrop;
		private System.Windows.Forms.Label labelNewCropEnvironment;
		private System.Windows.Forms.ComboBox comboNewCropEnvironment;
		private System.Windows.Forms.Label labelPartnerName;
		private System.Windows.Forms.TextBox textPartnerName;
		private System.Windows.Forms.Label labelAccountName;
		private System.Windows.Forms.TextBox textAccountName;
		private System.Windows.Forms.Label labelPassword;
		private System.Windows.Forms.TextBox textPassword;
		private OpenPmsDental.UI.CheckBox checkShowPassword;
		private System.Windows.Forms.Label labelAccountId;
		private System.Windows.Forms.TextBox textAccountId;
		private UI.Button butGenerateAccountId;
		private UI.Button butClearAccountId;
		private System.Windows.Forms.Label labelSiteId;
		private System.Windows.Forms.TextBox textSiteId;
		private System.Windows.Forms.Label labelProductName;
		private System.Windows.Forms.TextBox textProductName;
		private System.Windows.Forms.Label label7;
		private System.Windows.Forms.TextBox textNewCropAccountID;
		private UI.Button butNewCropTest;
		private UI.GridOD gridNewCropProviders;
	}
}
