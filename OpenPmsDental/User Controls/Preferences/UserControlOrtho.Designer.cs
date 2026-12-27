
namespace OpenPmsDental {
	partial class UserControlOrtho {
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
			this.checkOrthoChartLoggingOn = new OpenPmsDental.UI.CheckBox();
			this.label5 = new System.Windows.Forms.Label();
			this.butOrthoPrescriptions = new OpenPmsDental.UI.Button();
			this.label4 = new System.Windows.Forms.Label();
			this.butOrthoHardwareSpecs = new OpenPmsDental.UI.Button();
			this.checkOrthoShowInChart = new OpenPmsDental.UI.CheckBox();
			this.checkDebondOverridesMonthsTreat = new OpenPmsDental.UI.CheckBox();
			this.groupOrthoCaseProcedures = new OpenPmsDental.UI.GroupBox();
			this.labelCommaSeparate = new System.Windows.Forms.Label();
			this.textDebondCodes = new System.Windows.Forms.TextBox();
			this.labelVisitCodes = new System.Windows.Forms.Label();
			this.textBandingCodes = new System.Windows.Forms.TextBox();
			this.labelDebondCodes = new System.Windows.Forms.Label();
			this.textVisitCodes = new System.Windows.Forms.TextBox();
			this.labelBandingCodes = new System.Windows.Forms.Label();
			this.groupBox4 = new OpenPmsDental.UI.GroupBox();
			this.butDelete = new OpenPmsDental.UI.Button();
			this.listboxOrthoPlacementProcs = new OpenPmsDental.UI.ListBox();
			this.label29 = new System.Windows.Forms.Label();
			this.butPlacementProcsEdit = new OpenPmsDental.UI.Button();
			this.textOrthoMonthsTreat = new OpenPmsDental.ValidNum();
			this.checkConsolidateInsPayment = new OpenPmsDental.UI.CheckBox();
			this.butPickOrthoProc = new OpenPmsDental.UI.Button();
			this.textOrthoAutoProc = new System.Windows.Forms.TextBox();
			this.label3 = new System.Windows.Forms.Label();
			this.label2 = new System.Windows.Forms.Label();
			this.checkOrthoEnabled = new OpenPmsDental.UI.CheckBox();
			this.label1 = new System.Windows.Forms.Label();
			this.checkOrthoClaimUseDatePlacement = new OpenPmsDental.UI.CheckBox();
			this.checkOrthoClaimMarkAsOrtho = new OpenPmsDental.UI.CheckBox();
			this.checkOrthoFinancialInfoInChart = new OpenPmsDental.UI.CheckBox();
			this.butOrthoDisplayFields = new OpenPmsDental.UI.Button();
			this.checkApptModuleShowOrthoChartItem = new OpenPmsDental.UI.CheckBox();
			this.groupOrthoCaseProcedures.SuspendLayout();
			this.groupBox4.SuspendLayout();
			this.SuspendLayout();
			// 
			// checkOrthoChartLoggingOn
			// 
			this.checkOrthoChartLoggingOn.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkOrthoChartLoggingOn.Location = new System.Drawing.Point(8, 624);
			this.checkOrthoChartLoggingOn.Name = "checkOrthoChartLoggingOn";
			this.checkOrthoChartLoggingOn.Size = new System.Drawing.Size(237, 20);
			this.checkOrthoChartLoggingOn.TabIndex = 271;
			this.checkOrthoChartLoggingOn.Text = "Turn on Logging (only use if instructed)";
			// 
			// label5
			// 
			this.label5.Location = new System.Drawing.Point(24, 335);
			this.label5.Name = "label5";
			this.label5.Size = new System.Drawing.Size(226, 23);
			this.label5.TabIndex = 270;
			this.label5.Text = "Ortho Prescriptions";
			this.label5.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butOrthoPrescriptions
			// 
			this.butOrthoPrescriptions.Location = new System.Drawing.Point(256, 335);
			this.butOrthoPrescriptions.Name = "butOrthoPrescriptions";
			this.butOrthoPrescriptions.Size = new System.Drawing.Size(75, 23);
			this.butOrthoPrescriptions.TabIndex = 269;
			this.butOrthoPrescriptions.Text = "Setup";
			this.butOrthoPrescriptions.Click += new System.EventHandler(this.butOrthoPrescriptions_Click);
			// 
			// label4
			// 
			this.label4.Location = new System.Drawing.Point(24, 308);
			this.label4.Name = "label4";
			this.label4.Size = new System.Drawing.Size(226, 23);
			this.label4.TabIndex = 268;
			this.label4.Text = "Ortho Hardware Specs";
			this.label4.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butOrthoHardwareSpecs
			// 
			this.butOrthoHardwareSpecs.Location = new System.Drawing.Point(256, 308);
			this.butOrthoHardwareSpecs.Name = "butOrthoHardwareSpecs";
			this.butOrthoHardwareSpecs.Size = new System.Drawing.Size(75, 23);
			this.butOrthoHardwareSpecs.TabIndex = 267;
			this.butOrthoHardwareSpecs.Text = "Setup";
			this.butOrthoHardwareSpecs.Click += new System.EventHandler(this.butOrthoHardwareSpecs_Click);
			// 
			// checkOrthoShowInChart
			// 
			this.checkOrthoShowInChart.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkOrthoShowInChart.Location = new System.Drawing.Point(8, 8);
			this.checkOrthoShowInChart.Name = "checkOrthoShowInChart";
			this.checkOrthoShowInChart.Size = new System.Drawing.Size(265, 20);
			this.checkOrthoShowInChart.TabIndex = 266;
			this.checkOrthoShowInChart.Text = "Show Ortho button and tab in Chart Module";
			// 
			// checkDebondOverridesMonthsTreat
			// 
			this.checkDebondOverridesMonthsTreat.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkDebondOverridesMonthsTreat.Location = new System.Drawing.Point(8, 128);
			this.checkDebondOverridesMonthsTreat.Name = "checkDebondOverridesMonthsTreat";
			this.checkDebondOverridesMonthsTreat.Size = new System.Drawing.Size(348, 20);
			this.checkDebondOverridesMonthsTreat.TabIndex = 252;
			this.checkDebondOverridesMonthsTreat.Text = "Completing Debond procedure overrides months treatment";
			// 
			// groupOrthoCaseProcedures
			// 
			this.groupOrthoCaseProcedures.Controls.Add(this.labelCommaSeparate);
			this.groupOrthoCaseProcedures.Controls.Add(this.textDebondCodes);
			this.groupOrthoCaseProcedures.Controls.Add(this.labelVisitCodes);
			this.groupOrthoCaseProcedures.Controls.Add(this.textBandingCodes);
			this.groupOrthoCaseProcedures.Controls.Add(this.labelDebondCodes);
			this.groupOrthoCaseProcedures.Controls.Add(this.textVisitCodes);
			this.groupOrthoCaseProcedures.Controls.Add(this.labelBandingCodes);
			this.groupOrthoCaseProcedures.Location = new System.Drawing.Point(8, 489);
			this.groupOrthoCaseProcedures.Name = "groupOrthoCaseProcedures";
			this.groupOrthoCaseProcedures.Size = new System.Drawing.Size(478, 127);
			this.groupOrthoCaseProcedures.TabIndex = 265;
			this.groupOrthoCaseProcedures.Text = "Ortho Case Procedures";
			// 
			// labelCommaSeparate
			// 
			this.labelCommaSeparate.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelCommaSeparate.Location = new System.Drawing.Point(92, 23);
			this.labelCommaSeparate.Name = "labelCommaSeparate";
			this.labelCommaSeparate.Size = new System.Drawing.Size(246, 17);
			this.labelCommaSeparate.TabIndex = 248;
			this.labelCommaSeparate.Text = "(all codes should be separated by a comma)";
			this.labelCommaSeparate.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textDebondCodes
			// 
			this.textDebondCodes.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.textDebondCodes.Location = new System.Drawing.Point(248, 96);
			this.textDebondCodes.Name = "textDebondCodes";
			this.textDebondCodes.Size = new System.Drawing.Size(222, 23);
			this.textDebondCodes.TabIndex = 16;
			// 
			// labelVisitCodes
			// 
			this.labelVisitCodes.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelVisitCodes.Location = new System.Drawing.Point(24, 69);
			this.labelVisitCodes.Name = "labelVisitCodes";
			this.labelVisitCodes.Size = new System.Drawing.Size(218, 23);
			this.labelVisitCodes.TabIndex = 229;
			this.labelVisitCodes.Text = "Visit Codes";
			this.labelVisitCodes.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textBandingCodes
			// 
			this.textBandingCodes.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.textBandingCodes.Location = new System.Drawing.Point(248, 42);
			this.textBandingCodes.Name = "textBandingCodes";
			this.textBandingCodes.Size = new System.Drawing.Size(222, 23);
			this.textBandingCodes.TabIndex = 14;
			// 
			// labelDebondCodes
			// 
			this.labelDebondCodes.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelDebondCodes.Location = new System.Drawing.Point(24, 96);
			this.labelDebondCodes.Name = "labelDebondCodes";
			this.labelDebondCodes.Size = new System.Drawing.Size(218, 23);
			this.labelDebondCodes.TabIndex = 228;
			this.labelDebondCodes.Text = "Debond Codes";
			this.labelDebondCodes.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textVisitCodes
			// 
			this.textVisitCodes.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.textVisitCodes.Location = new System.Drawing.Point(248, 69);
			this.textVisitCodes.Name = "textVisitCodes";
			this.textVisitCodes.Size = new System.Drawing.Size(222, 23);
			this.textVisitCodes.TabIndex = 15;
			// 
			// labelBandingCodes
			// 
			this.labelBandingCodes.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelBandingCodes.Location = new System.Drawing.Point(24, 42);
			this.labelBandingCodes.Name = "labelBandingCodes";
			this.labelBandingCodes.Size = new System.Drawing.Size(218, 23);
			this.labelBandingCodes.TabIndex = 227;
			this.labelBandingCodes.Text = "Banding Codes";
			this.labelBandingCodes.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// groupBox4
			// 
			this.groupBox4.Controls.Add(this.butDelete);
			this.groupBox4.Controls.Add(this.listboxOrthoPlacementProcs);
			this.groupBox4.Controls.Add(this.label29);
			this.groupBox4.Controls.Add(this.butPlacementProcsEdit);
			this.groupBox4.Location = new System.Drawing.Point(8, 366);
			this.groupBox4.Name = "groupBox4";
			this.groupBox4.Size = new System.Drawing.Size(478, 115);
			this.groupBox4.TabIndex = 264;
			this.groupBox4.Text = "Ortho Placement Procedures";
			// 
			// butDelete
			// 
			this.butDelete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butDelete.Icon = OpenPmsDental.UI.EnumIcons.DeleteX;
			this.butDelete.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butDelete.Location = new System.Drawing.Point(102, 61);
			this.butDelete.Name = "butDelete";
			this.butDelete.Size = new System.Drawing.Size(72, 23);
			this.butDelete.TabIndex = 13;
			this.butDelete.Text = "Delete";
			this.butDelete.Click += new System.EventHandler(this.butDelete_Click);
			// 
			// listboxOrthoPlacementProcs
			// 
			this.listboxOrthoPlacementProcs.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.listboxOrthoPlacementProcs.IntegralHeight = false;
			this.listboxOrthoPlacementProcs.Location = new System.Drawing.Point(248, 23);
			this.listboxOrthoPlacementProcs.Name = "listboxOrthoPlacementProcs";
			this.listboxOrthoPlacementProcs.SelectionMode = OpenPmsDental.UI.SelectionMode.MultiExtended;
			this.listboxOrthoPlacementProcs.Size = new System.Drawing.Size(93, 84);
			this.listboxOrthoPlacementProcs.TabIndex = 197;
			// 
			// label29
			// 
			this.label29.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label29.Location = new System.Drawing.Point(24, 23);
			this.label29.Name = "label29";
			this.label29.Size = new System.Drawing.Size(218, 36);
			this.label29.TabIndex = 223;
			this.label29.Text = "Current Procedures to Consider for Patients\' Date Placement";
			this.label29.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// butPlacementProcsEdit
			// 
			this.butPlacementProcsEdit.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butPlacementProcsEdit.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butPlacementProcsEdit.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butPlacementProcsEdit.Location = new System.Drawing.Point(24, 61);
			this.butPlacementProcsEdit.Name = "butPlacementProcsEdit";
			this.butPlacementProcsEdit.Size = new System.Drawing.Size(72, 23);
			this.butPlacementProcsEdit.TabIndex = 12;
			this.butPlacementProcsEdit.Text = "Add";
			this.butPlacementProcsEdit.Click += new System.EventHandler(this.butPlacementProcsEdit_Click);
			// 
			// textOrthoMonthsTreat
			// 
			this.textOrthoMonthsTreat.Location = new System.Drawing.Point(256, 152);
			this.textOrthoMonthsTreat.Name = "textOrthoMonthsTreat";
			this.textOrthoMonthsTreat.ShowZero = false;
			this.textOrthoMonthsTreat.Size = new System.Drawing.Size(52, 23);
			this.textOrthoMonthsTreat.TabIndex = 253;
			// 
			// checkConsolidateInsPayment
			// 
			this.checkConsolidateInsPayment.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkConsolidateInsPayment.Location = new System.Drawing.Point(8, 257);
			this.checkConsolidateInsPayment.Name = "checkConsolidateInsPayment";
			this.checkConsolidateInsPayment.Size = new System.Drawing.Size(234, 20);
			this.checkConsolidateInsPayment.TabIndex = 258;
			this.checkConsolidateInsPayment.Text = "Consolidate Ortho Insurance Payments";
			// 
			// butPickOrthoProc
			// 
			this.butPickOrthoProc.Location = new System.Drawing.Point(342, 230);
			this.butPickOrthoProc.Name = "butPickOrthoProc";
			this.butPickOrthoProc.Size = new System.Drawing.Size(23, 23);
			this.butPickOrthoProc.TabIndex = 257;
			this.butPickOrthoProc.Text = "...";
			this.butPickOrthoProc.Click += new System.EventHandler(this.butPickOrthoProc_Click);
			// 
			// textOrthoAutoProc
			// 
			this.textOrthoAutoProc.Location = new System.Drawing.Point(256, 230);
			this.textOrthoAutoProc.Name = "textOrthoAutoProc";
			this.textOrthoAutoProc.ReadOnly = true;
			this.textOrthoAutoProc.Size = new System.Drawing.Size(80, 23);
			this.textOrthoAutoProc.TabIndex = 256;
			// 
			// label3
			// 
			this.label3.Location = new System.Drawing.Point(24, 230);
			this.label3.Name = "label3";
			this.label3.Size = new System.Drawing.Size(226, 23);
			this.label3.TabIndex = 263;
			this.label3.Text = "Default Ortho Auto Proc";
			this.label3.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(24, 281);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(226, 23);
			this.label2.TabIndex = 262;
			this.label2.Text = "Ortho Chart Display Fields";
			this.label2.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkOrthoEnabled
			// 
			this.checkOrthoEnabled.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkOrthoEnabled.Location = new System.Drawing.Point(8, 32);
			this.checkOrthoEnabled.Name = "checkOrthoEnabled";
			this.checkOrthoEnabled.Size = new System.Drawing.Size(224, 20);
			this.checkOrthoEnabled.TabIndex = 248;
			this.checkOrthoEnabled.Text = "Show Auto Ortho in Account Module";
			// 
			// label1
			// 
			this.label1.Location = new System.Drawing.Point(24, 152);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(226, 23);
			this.label1.TabIndex = 261;
			this.label1.Text = "Default months treatment";
			this.label1.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkOrthoClaimUseDatePlacement
			// 
			this.checkOrthoClaimUseDatePlacement.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkOrthoClaimUseDatePlacement.Location = new System.Drawing.Point(8, 104);
			this.checkOrthoClaimUseDatePlacement.Name = "checkOrthoClaimUseDatePlacement";
			this.checkOrthoClaimUseDatePlacement.Size = new System.Drawing.Size(327, 20);
			this.checkOrthoClaimUseDatePlacement.TabIndex = 251;
			this.checkOrthoClaimUseDatePlacement.Text = "Use the first ortho procedure date as Date of Placement";
			// 
			// checkOrthoClaimMarkAsOrtho
			// 
			this.checkOrthoClaimMarkAsOrtho.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkOrthoClaimMarkAsOrtho.Location = new System.Drawing.Point(8, 80);
			this.checkOrthoClaimMarkAsOrtho.Name = "checkOrthoClaimMarkAsOrtho";
			this.checkOrthoClaimMarkAsOrtho.Size = new System.Drawing.Size(304, 20);
			this.checkOrthoClaimMarkAsOrtho.TabIndex = 250;
			this.checkOrthoClaimMarkAsOrtho.Text = "Mark claims as Ortho if they have Ortho procedures";
			// 
			// checkOrthoFinancialInfoInChart
			// 
			this.checkOrthoFinancialInfoInChart.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkOrthoFinancialInfoInChart.Location = new System.Drawing.Point(8, 56);
			this.checkOrthoFinancialInfoInChart.Name = "checkOrthoFinancialInfoInChart";
			this.checkOrthoFinancialInfoInChart.Size = new System.Drawing.Size(287, 20);
			this.checkOrthoFinancialInfoInChart.TabIndex = 249;
			this.checkOrthoFinancialInfoInChart.Text = "Show Auto Ortho information in the Ortho Chart";
			// 
			// butOrthoDisplayFields
			// 
			this.butOrthoDisplayFields.Location = new System.Drawing.Point(256, 281);
			this.butOrthoDisplayFields.Name = "butOrthoDisplayFields";
			this.butOrthoDisplayFields.Size = new System.Drawing.Size(75, 23);
			this.butOrthoDisplayFields.TabIndex = 259;
			this.butOrthoDisplayFields.Text = "Edit";
			this.butOrthoDisplayFields.Click += new System.EventHandler(this.butOrthoDisplayFields_Click);
			// 
			// checkApptModuleShowOrthoChartItem
			// 
			this.checkApptModuleShowOrthoChartItem.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkApptModuleShowOrthoChartItem.Location = new System.Drawing.Point(8, 179);
			this.checkApptModuleShowOrthoChartItem.Name = "checkApptModuleShowOrthoChartItem";
			this.checkApptModuleShowOrthoChartItem.Size = new System.Drawing.Size(252, 20);
			this.checkApptModuleShowOrthoChartItem.TabIndex = 254;
			this.checkApptModuleShowOrthoChartItem.Text = "Show Ortho Chart in appointment options";
			// 
			// labelShowFeatures
			// 
			this.labelShowFeatures.Location = new System.Drawing.Point(24, 203);
			this.labelShowFeatures.Name = "labelShowFeatures";
			this.labelShowFeatures.Size = new System.Drawing.Size(226, 23);
			this.labelShowFeatures.TabIndex = 255;
			this.labelShowFeatures.Text = "Patient Clone";
			this.labelShowFeatures.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butShowFeatures
			// 
			this.butShowFeatures.Location = new System.Drawing.Point(256, 203);
			this.butShowFeatures.Name = "butShowFeatures";
			this.butShowFeatures.Size = new System.Drawing.Size(120, 23);
			this.butShowFeatures.TabIndex = 256;
			this.butShowFeatures.Text = "Show Features";
			this.butShowFeatures.Click += new System.EventHandler(this.butShowFeatures_Click);
			// 
			// UserControlOrtho
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.butShowFeatures);
			this.Controls.Add(this.labelShowFeatures);
			this.Controls.Add(this.checkOrthoChartLoggingOn);
			this.Controls.Add(this.label5);
			this.Controls.Add(this.butOrthoPrescriptions);
			this.Controls.Add(this.label4);
			this.Controls.Add(this.butOrthoHardwareSpecs);
			this.Controls.Add(this.checkOrthoShowInChart);
			this.Controls.Add(this.checkDebondOverridesMonthsTreat);
			this.Controls.Add(this.groupOrthoCaseProcedures);
			this.Controls.Add(this.groupBox4);
			this.Controls.Add(this.textOrthoMonthsTreat);
			this.Controls.Add(this.checkConsolidateInsPayment);
			this.Controls.Add(this.butPickOrthoProc);
			this.Controls.Add(this.textOrthoAutoProc);
			this.Controls.Add(this.label3);
			this.Controls.Add(this.label2);
			this.Controls.Add(this.checkOrthoEnabled);
			this.Controls.Add(this.label1);
			this.Controls.Add(this.checkOrthoClaimUseDatePlacement);
			this.Controls.Add(this.checkOrthoClaimMarkAsOrtho);
			this.Controls.Add(this.checkOrthoFinancialInfoInChart);
			this.Controls.Add(this.butOrthoDisplayFields);
			this.Controls.Add(this.checkApptModuleShowOrthoChartItem);
			this.Name = "UserControlOrtho";
			this.Size = new System.Drawing.Size(494, 660);
			this.groupOrthoCaseProcedures.ResumeLayout(false);
			this.groupOrthoCaseProcedures.PerformLayout();
			this.groupBox4.ResumeLayout(false);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private UI.CheckBox checkOrthoChartLoggingOn;
		private System.Windows.Forms.Label label5;
		private UI.Button butOrthoPrescriptions;
		private System.Windows.Forms.Label label4;
		private UI.Button butOrthoHardwareSpecs;
		private UI.CheckBox checkOrthoShowInChart;
		private UI.CheckBox checkDebondOverridesMonthsTreat;
		private UI.GroupBox groupOrthoCaseProcedures;
		private System.Windows.Forms.Label labelCommaSeparate;
		private System.Windows.Forms.TextBox textDebondCodes;
		private System.Windows.Forms.Label labelVisitCodes;
		private System.Windows.Forms.TextBox textBandingCodes;
		private System.Windows.Forms.Label labelDebondCodes;
		private System.Windows.Forms.TextBox textVisitCodes;
		private System.Windows.Forms.Label labelBandingCodes;
		private UI.GroupBox groupBox4;
		private UI.Button butDelete;
		private UI.ListBox listboxOrthoPlacementProcs;
		private System.Windows.Forms.Label label29;
		private UI.Button butPlacementProcsEdit;
		private ValidNum textOrthoMonthsTreat;
		private UI.CheckBox checkConsolidateInsPayment;
		private UI.Button butPickOrthoProc;
		private System.Windows.Forms.TextBox textOrthoAutoProc;
		private System.Windows.Forms.Label label3;
		private System.Windows.Forms.Label label2;
		private UI.CheckBox checkOrthoEnabled;
		private System.Windows.Forms.Label label1;
		private UI.CheckBox checkOrthoClaimUseDatePlacement;
		private UI.CheckBox checkOrthoClaimMarkAsOrtho;
		private UI.CheckBox checkOrthoFinancialInfoInChart;
		private UI.Button butOrthoDisplayFields;
		private UI.CheckBox checkApptModuleShowOrthoChartItem;
		private System.Windows.Forms.Label labelShowFeatures;
		private UI.Button butShowFeatures;
	}
}
