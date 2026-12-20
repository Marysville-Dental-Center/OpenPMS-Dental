
namespace OpenPmsDental {
	partial class UserControlImagingGeneral {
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
			this.groupBoxFunctionality = new OpenPmsDental.UI.GroupBox();
			this.checkImagingOrderDescending = new OpenPmsDental.UI.CheckBox();
			this.checkPDFLaunchWindow = new OpenPmsDental.UI.CheckBox();
			this.checkImagingAllowPdfJavascript = new OpenPmsDental.UI.CheckBox();
			this.groupImport = new OpenPmsDental.UI.GroupBox();
			this.textAutoImportFolder = new System.Windows.Forms.TextBox();
			this.textDefaultImageImportFolder = new System.Windows.Forms.TextBox();
			this.textImageCategoryDefault = new System.Windows.Forms.TextBox();
			this.textVideoImageCategoryDefault = new System.Windows.Forms.TextBox();
			this.label61 = new System.Windows.Forms.Label();
			this.label15 = new System.Windows.Forms.Label();
			this.butBrowseDefaultImageImportFolder = new OpenPmsDental.UI.Button();
			this.butBrowseAutoImportFolder = new OpenPmsDental.UI.Button();
			this.butVideoImageCategoryDefault = new OpenPmsDental.UI.Button();
			this.label41 = new System.Windows.Forms.Label();
			this.labelDefaultImageCategory = new System.Windows.Forms.Label();
			this.butBrowseImageCategoryDefault = new OpenPmsDental.UI.Button();
			this.labelCameraButtonOpens = new System.Windows.Forms.Label();
			this.comboCameraButtonOpens = new OpenPmsDental.UI.ComboBox();
			this.labelCameraButtonMountDef = new System.Windows.Forms.Label();
			this.comboCameraButtonMountDef = new OpenPmsDental.UI.ComboBox();
			this.groupBoxOD2 = new OpenPmsDental.UI.GroupBox();
			this.textDecimals = new OpenPmsDental.ValidNum();
			this.textScale = new OpenPmsDental.ValidDouble();
			this.textUnits = new System.Windows.Forms.TextBox();
			this.label34 = new System.Windows.Forms.Label();
			this.label35 = new System.Windows.Forms.Label();
			this.label36 = new System.Windows.Forms.Label();
			this.groupBoxFunctionality.SuspendLayout();
			this.groupImport.SuspendLayout();
			this.groupBoxOD2.SuspendLayout();
			this.SuspendLayout();
			// 
			// groupBoxFunctionality
			// 
			this.groupBoxFunctionality.Controls.Add(this.checkImagingOrderDescending);
			this.groupBoxFunctionality.Controls.Add(this.checkPDFLaunchWindow);
			this.groupBoxFunctionality.Controls.Add(this.checkImagingAllowPdfJavascript);
			this.groupBoxFunctionality.Location = new System.Drawing.Point(8, 214);
			this.groupBoxFunctionality.Name = "groupBoxFunctionality";
			this.groupBoxFunctionality.Size = new System.Drawing.Size(478, 99);
			this.groupBoxFunctionality.TabIndex = 320;
			this.groupBoxFunctionality.Text = "Functionality";
			// 
			// checkImagingOrderDescending
			// 
			this.checkImagingOrderDescending.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkImagingOrderDescending.Location = new System.Drawing.Point(8, 47);
			this.checkImagingOrderDescending.Name = "checkImagingOrderDescending";
			this.checkImagingOrderDescending.Size = new System.Drawing.Size(197, 20);
			this.checkImagingOrderDescending.TabIndex = 317;
			this.checkImagingOrderDescending.Text = "Sort images by date descending";
			// 
			// checkPDFLaunchWindow
			// 
			this.checkPDFLaunchWindow.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkPDFLaunchWindow.Location = new System.Drawing.Point(8, 23);
			this.checkPDFLaunchWindow.Name = "checkPDFLaunchWindow";
			this.checkPDFLaunchWindow.Size = new System.Drawing.Size(266, 20);
			this.checkPDFLaunchWindow.TabIndex = 306;
			this.checkPDFLaunchWindow.Text = "PDF files always launch in a separate window";
			//
			// checkImagingAllowPdfJavascript
			//
			this.checkImagingAllowPdfJavascript.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkImagingAllowPdfJavascript.Location = new System.Drawing.Point(8, 71);
			this.checkImagingAllowPdfJavascript.Name = "checkImagingAllowPdfJavascript";
			this.checkImagingAllowPdfJavascript.Size = new System.Drawing.Size(218, 20);
			this.checkImagingAllowPdfJavascript.TabIndex = 318;
			this.checkImagingAllowPdfJavascript.Text = "Allow JavaScript when viewing PDFs";
			//
			// groupImport
			// 
			this.groupImport.Controls.Add(this.textAutoImportFolder);
			this.groupImport.Controls.Add(this.textDefaultImageImportFolder);
			this.groupImport.Controls.Add(this.textImageCategoryDefault);
			this.groupImport.Controls.Add(this.textVideoImageCategoryDefault);
			this.groupImport.Controls.Add(this.label61);
			this.groupImport.Controls.Add(this.label15);
			this.groupImport.Controls.Add(this.butBrowseDefaultImageImportFolder);
			this.groupImport.Controls.Add(this.butBrowseAutoImportFolder);
			this.groupImport.Controls.Add(this.butVideoImageCategoryDefault);
			this.groupImport.Controls.Add(this.label41);
			this.groupImport.Controls.Add(this.labelDefaultImageCategory);
			this.groupImport.Controls.Add(this.butBrowseImageCategoryDefault);
			this.groupImport.Controls.Add(this.labelCameraButtonOpens);
			this.groupImport.Controls.Add(this.comboCameraButtonOpens);
			this.groupImport.Controls.Add(this.labelCameraButtonMountDef);
			this.groupImport.Controls.Add(this.comboCameraButtonMountDef);
			this.groupImport.Location = new System.Drawing.Point(8, 8);
			this.groupImport.Name = "groupImport";
			this.groupImport.Size = new System.Drawing.Size(478, 198);
			this.groupImport.TabIndex = 319;
			this.groupImport.Text = "Imports";
			// 
			// textAutoImportFolder
			// 
			this.textAutoImportFolder.Location = new System.Drawing.Point(248, 50);
			this.textAutoImportFolder.Name = "textAutoImportFolder";
			this.textAutoImportFolder.Size = new System.Drawing.Size(193, 23);
			this.textAutoImportFolder.TabIndex = 302;
			// 
			// textDefaultImageImportFolder
			// 
			this.textDefaultImageImportFolder.Location = new System.Drawing.Point(248, 23);
			this.textDefaultImageImportFolder.Name = "textDefaultImageImportFolder";
			this.textDefaultImageImportFolder.Size = new System.Drawing.Size(193, 23);
			this.textDefaultImageImportFolder.TabIndex = 300;
			// 
			// textImageCategoryDefault
			// 
			this.textImageCategoryDefault.Location = new System.Drawing.Point(248, 77);
			this.textImageCategoryDefault.Name = "textImageCategoryDefault";
			this.textImageCategoryDefault.Size = new System.Drawing.Size(193, 23);
			this.textImageCategoryDefault.TabIndex = 304;
			// 
			// textVideoImageCategoryDefault
			// 
			this.textVideoImageCategoryDefault.Location = new System.Drawing.Point(248, 108);
			this.textVideoImageCategoryDefault.Name = "textVideoImageCategoryDefault";
			this.textVideoImageCategoryDefault.Size = new System.Drawing.Size(193, 23);
			this.textVideoImageCategoryDefault.TabIndex = 311;
			// 
			// label61
			// 
			this.label61.Location = new System.Drawing.Point(24, 23);
			this.label61.Name = "label61";
			this.label61.Size = new System.Drawing.Size(218, 23);
			this.label61.TabIndex = 309;
			this.label61.Text = "Default import folder";
			this.label61.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// label15
			// 
			this.label15.Location = new System.Drawing.Point(24, 50);
			this.label15.Name = "label15";
			this.label15.Size = new System.Drawing.Size(218, 23);
			this.label15.TabIndex = 308;
			this.label15.Text = "Default folder for automatic import";
			this.label15.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butBrowseDefaultImageImportFolder
			// 
			this.butBrowseDefaultImageImportFolder.BackColor = System.Drawing.SystemColors.Control;
			this.butBrowseDefaultImageImportFolder.Location = new System.Drawing.Point(447, 23);
			this.butBrowseDefaultImageImportFolder.Name = "butBrowseDefaultImageImportFolder";
			this.butBrowseDefaultImageImportFolder.Size = new System.Drawing.Size(23, 23);
			this.butBrowseDefaultImageImportFolder.TabIndex = 301;
			this.butBrowseDefaultImageImportFolder.Text = "...";
			this.butBrowseDefaultImageImportFolder.UseVisualStyleBackColor = true;
			this.butBrowseDefaultImageImportFolder.Click += new System.EventHandler(this.butBrowseImportFolder_Click);
			// 
			// butBrowseAutoImportFolder
			// 
			this.butBrowseAutoImportFolder.BackColor = System.Drawing.SystemColors.Control;
			this.butBrowseAutoImportFolder.Location = new System.Drawing.Point(447, 50);
			this.butBrowseAutoImportFolder.Name = "butBrowseAutoImportFolder";
			this.butBrowseAutoImportFolder.Size = new System.Drawing.Size(23, 23);
			this.butBrowseAutoImportFolder.TabIndex = 303;
			this.butBrowseAutoImportFolder.Text = "...";
			this.butBrowseAutoImportFolder.UseVisualStyleBackColor = true;
			this.butBrowseAutoImportFolder.Click += new System.EventHandler(this.butBrowseAutoImportFolder_Click);
			// 
			// butVideoImageCategoryDefault
			// 
			this.butVideoImageCategoryDefault.BackColor = System.Drawing.SystemColors.Control;
			this.butVideoImageCategoryDefault.Location = new System.Drawing.Point(447, 108);
			this.butVideoImageCategoryDefault.Name = "butVideoImageCategoryDefault";
			this.butVideoImageCategoryDefault.Size = new System.Drawing.Size(23, 23);
			this.butVideoImageCategoryDefault.TabIndex = 312;
			this.butVideoImageCategoryDefault.Text = "...";
			this.butVideoImageCategoryDefault.UseVisualStyleBackColor = true;
			this.butVideoImageCategoryDefault.Click += new System.EventHandler(this.butVideoImageCategoryDefault_Click);
			// 
			// label41
			// 
			this.label41.Location = new System.Drawing.Point(24, 104);
			this.label41.Name = "label41";
			this.label41.Size = new System.Drawing.Size(218, 32);
			this.label41.TabIndex = 313;
			this.label41.Text = "Camera photo category";
			this.label41.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelDefaultImageCategory
			// 
			this.labelDefaultImageCategory.Location = new System.Drawing.Point(24, 77);
			this.labelDefaultImageCategory.Name = "labelDefaultImageCategory";
			this.labelDefaultImageCategory.Size = new System.Drawing.Size(218, 23);
			this.labelDefaultImageCategory.TabIndex = 310;
			this.labelDefaultImageCategory.Text = "Default Image Category";
			this.labelDefaultImageCategory.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butBrowseImageCategoryDefault
			// 
			this.butBrowseImageCategoryDefault.BackColor = System.Drawing.SystemColors.Control;
			this.butBrowseImageCategoryDefault.Location = new System.Drawing.Point(447, 77);
			this.butBrowseImageCategoryDefault.Name = "butBrowseImageCategoryDefault";
			this.butBrowseImageCategoryDefault.Size = new System.Drawing.Size(23, 23);
			this.butBrowseImageCategoryDefault.TabIndex = 305;
			this.butBrowseImageCategoryDefault.Text = "...";
			this.butBrowseImageCategoryDefault.UseVisualStyleBackColor = true;
			this.butBrowseImageCategoryDefault.Click += new System.EventHandler(this.butBrowseImageCategoryDefault_Click);
			// 
			// labelCameraButtonOpens
			// 
			this.labelCameraButtonOpens.Location = new System.Drawing.Point(24, 135);
			this.labelCameraButtonOpens.Name = "labelCameraButtonOpens";
			this.labelCameraButtonOpens.Size = new System.Drawing.Size(218, 23);
			this.labelCameraButtonOpens.TabIndex = 314;
			this.labelCameraButtonOpens.Text = "Camera button opens";
			this.labelCameraButtonOpens.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// comboCameraButtonOpens
			// 
			this.comboCameraButtonOpens.Location = new System.Drawing.Point(248, 135);
			this.comboCameraButtonOpens.Name = "comboCameraButtonOpens";
			this.comboCameraButtonOpens.Size = new System.Drawing.Size(222, 23);
			this.comboCameraButtonOpens.TabIndex = 315;
			this.comboCameraButtonOpens.SelectedIndexChanged += new System.EventHandler(this.comboCameraButtonOpens_SelectedIndexChanged);
			// 
			// labelCameraButtonMountDef
			// 
			this.labelCameraButtonMountDef.Location = new System.Drawing.Point(24, 162);
			this.labelCameraButtonMountDef.Name = "labelCameraButtonMountDef";
			this.labelCameraButtonMountDef.Size = new System.Drawing.Size(218, 23);
			this.labelCameraButtonMountDef.TabIndex = 316;
			this.labelCameraButtonMountDef.Text = "Photo mount layout";
			this.labelCameraButtonMountDef.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// comboCameraButtonMountDef
			// 
			this.comboCameraButtonMountDef.Location = new System.Drawing.Point(248, 162);
			this.comboCameraButtonMountDef.Name = "comboCameraButtonMountDef";
			this.comboCameraButtonMountDef.Size = new System.Drawing.Size(222, 23);
			this.comboCameraButtonMountDef.TabIndex = 317;
			// 
			// groupBoxOD2
			// 
			this.groupBoxOD2.Controls.Add(this.textDecimals);
			this.groupBoxOD2.Controls.Add(this.textScale);
			this.groupBoxOD2.Controls.Add(this.textUnits);
			this.groupBoxOD2.Controls.Add(this.label34);
			this.groupBoxOD2.Controls.Add(this.label35);
			this.groupBoxOD2.Controls.Add(this.label36);
			this.groupBoxOD2.Location = new System.Drawing.Point(8, 321);
			this.groupBoxOD2.Name = "groupBoxOD2";
			this.groupBoxOD2.Size = new System.Drawing.Size(478, 108);
			this.groupBoxOD2.TabIndex = 307;
			this.groupBoxOD2.Text = "Default Measurement Scale";
			// 
			// textDecimals
			// 
			this.textDecimals.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.textDecimals.Location = new System.Drawing.Point(248, 77);
			this.textDecimals.MaxVal = 20;
			this.textDecimals.Name = "textDecimals";
			this.textDecimals.Size = new System.Drawing.Size(48, 20);
			this.textDecimals.TabIndex = 2;
			// 
			// textScale
			// 
			this.textScale.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.textScale.Location = new System.Drawing.Point(248, 50);
			this.textScale.MaxVal = 100000000D;
			this.textScale.MinVal = -100000000D;
			this.textScale.Name = "textScale";
			this.textScale.Size = new System.Drawing.Size(48, 20);
			this.textScale.TabIndex = 1;
			// 
			// textUnits
			// 
			this.textUnits.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.textUnits.Location = new System.Drawing.Point(248, 23);
			this.textUnits.Name = "textUnits";
			this.textUnits.Size = new System.Drawing.Size(48, 20);
			this.textUnits.TabIndex = 0;
			this.textUnits.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// label34
			// 
			this.label34.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label34.Location = new System.Drawing.Point(24, 50);
			this.label34.Name = "label34";
			this.label34.Size = new System.Drawing.Size(218, 23);
			this.label34.TabIndex = 46;
			this.label34.Text = "Scale, pixels per unit";
			this.label34.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// label35
			// 
			this.label35.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label35.Location = new System.Drawing.Point(24, 23);
			this.label35.Name = "label35";
			this.label35.Size = new System.Drawing.Size(218, 23);
			this.label35.TabIndex = 45;
			this.label35.Text = "Optional Units (mm)";
			this.label35.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// label36
			// 
			this.label36.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label36.Location = new System.Drawing.Point(24, 77);
			this.label36.Name = "label36";
			this.label36.Size = new System.Drawing.Size(218, 23);
			this.label36.TabIndex = 44;
			this.label36.Text = "Decimal Places";
			this.label36.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// UserControlImagingGeneral
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.groupBoxFunctionality);
			this.Controls.Add(this.groupImport);
			this.Controls.Add(this.groupBoxOD2);
			this.Name = "UserControlImagingGeneral";
			this.Size = new System.Drawing.Size(494, 660);
			this.groupBoxFunctionality.ResumeLayout(false);
			this.groupImport.ResumeLayout(false);
			this.groupImport.PerformLayout();
			this.groupBoxOD2.ResumeLayout(false);
			this.groupBoxOD2.PerformLayout();
			this.ResumeLayout(false);

		}

		#endregion
		private UI.Button butVideoImageCategoryDefault;
		private System.Windows.Forms.Label label41;
		private System.Windows.Forms.TextBox textVideoImageCategoryDefault;
		private UI.GroupBox groupBoxOD2;
		private ValidNum textDecimals;
		private ValidDouble textScale;
		private System.Windows.Forms.TextBox textUnits;
		private System.Windows.Forms.Label label34;
		private System.Windows.Forms.Label label35;
		private System.Windows.Forms.Label label36;
		private UI.Button butBrowseImageCategoryDefault;
		private System.Windows.Forms.Label labelDefaultImageCategory;
		private System.Windows.Forms.TextBox textImageCategoryDefault;
		private UI.Button butBrowseAutoImportFolder;
		private UI.Button butBrowseDefaultImageImportFolder;
		private OpenPmsDental.UI.CheckBox checkPDFLaunchWindow;
		private System.Windows.Forms.Label label61;
		private System.Windows.Forms.TextBox textDefaultImageImportFolder;
		private System.Windows.Forms.Label label15;
		private System.Windows.Forms.TextBox textAutoImportFolder;
		private UI.GroupBox groupImport;
		private UI.GroupBox groupBoxFunctionality;
		private UI.CheckBox checkImagingOrderDescending;
		private UI.CheckBox checkImagingAllowPdfJavascript;
		private System.Windows.Forms.Label labelCameraButtonOpens;
		private UI.ComboBox comboCameraButtonOpens;
		private System.Windows.Forms.Label labelCameraButtonMountDef;
		private UI.ComboBox comboCameraButtonMountDef;
	}
}
