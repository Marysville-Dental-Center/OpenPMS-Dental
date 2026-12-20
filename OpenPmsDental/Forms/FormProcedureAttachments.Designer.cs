namespace OpenPmsDental {
	partial class FormProcedureAttachments {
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
			this.gridProcs = new OpenPmsDental.UI.GridOD();
			this.checkSeparately = new OpenPmsDental.UI.CheckBox();
			this.labelNeeds = new System.Windows.Forms.Label();
			this.labelPictures = new System.Windows.Forms.Label();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.thumbnailPicker = new OpenPmsDental.UI.ThumbnailPicker();
			this.labelPreview = new System.Windows.Forms.Label();
			this.pictureBoxPreview = new System.Windows.Forms.PictureBox();
			this.labelNarrative = new System.Windows.Forms.Label();
			this.butQuickPaste = new OpenPmsDental.UI.Button();
			this.textNarrative = new OpenPmsDental.ODtextBox();
			this.labelHint = new System.Windows.Forms.Label();
			this.butComplete = new OpenPmsDental.UI.Button();
			this.butSaveDraft = new OpenPmsDental.UI.Button();
			this.butLater = new OpenPmsDental.UI.Button();
			((System.ComponentModel.ISupportInitialize)(this.pictureBoxPreview)).BeginInit();
			this.SuspendLayout();
			//
			// gridProcs
			//
			this.gridProcs.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridProcs.Location = new System.Drawing.Point(8, 8);
			this.gridProcs.Name = "gridProcs";
			this.gridProcs.Size = new System.Drawing.Size(1216, 132);
			this.gridProcs.TabIndex = 0;
			this.gridProcs.Title = "Procedures";
			this.gridProcs.TranslationName = "TableProcedureAttachments";
			this.gridProcs.SelectionCommitted += new System.EventHandler(this.gridProcs_SelectionCommitted);
			//
			// checkSeparately
			//
			this.checkSeparately.Location = new System.Drawing.Point(8, 148);
			this.checkSeparately.Name = "checkSeparately";
			this.checkSeparately.Size = new System.Drawing.Size(260, 18);
			this.checkSeparately.TabIndex = 1;
			this.checkSeparately.Text = "Separately for each procedure";
			this.checkSeparately.Click += new System.EventHandler(this.checkSeparately_Click);
			//
			// labelNeeds
			//
			this.labelNeeds.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelNeeds.Location = new System.Drawing.Point(8, 174);
			this.labelNeeds.Name = "labelNeeds";
			this.labelNeeds.Size = new System.Drawing.Size(1216, 84);
			this.labelNeeds.TabIndex = 2;
			//
			// labelPictures
			//
			this.labelPictures.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelPictures.Location = new System.Drawing.Point(8, 266);
			this.labelPictures.Name = "labelPictures";
			this.labelPictures.Size = new System.Drawing.Size(536, 36);
			this.labelPictures.TabIndex = 3;
			this.labelPictures.Text = "Pictures";
			this.labelPictures.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butRefresh
			//
			this.butRefresh.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butRefresh.Location = new System.Drawing.Point(552, 271);
			this.butRefresh.Name = "butRefresh";
			this.butRefresh.Size = new System.Drawing.Size(96, 26);
			this.butRefresh.TabIndex = 4;
			this.butRefresh.Text = "&Refresh";
			this.butRefresh.Click += new System.EventHandler(this.butRefresh_Click);
			//
			// thumbnailPicker
			//
			this.thumbnailPicker.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.thumbnailPicker.Location = new System.Drawing.Point(8, 310);
			this.thumbnailPicker.Name = "thumbnailPicker";
			this.thumbnailPicker.Size = new System.Drawing.Size(640, 374);
			this.thumbnailPicker.TabIndex = 5;
			this.thumbnailPicker.SelectionChanged += new System.EventHandler(this.thumbnailPicker_SelectionChanged);
			this.thumbnailPicker.MouseDown += new System.Windows.Forms.MouseEventHandler(this.thumbnailPicker_MouseDown);
			this.thumbnailPicker.MouseLeave += new System.EventHandler(this.thumbnailPicker_MouseLeave);
			this.thumbnailPicker.MouseMove += new System.Windows.Forms.MouseEventHandler(this.thumbnailPicker_MouseMove);
			//
			// labelPreview
			//
			this.labelPreview.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelPreview.Location = new System.Drawing.Point(656, 266);
			this.labelPreview.Name = "labelPreview";
			this.labelPreview.Size = new System.Drawing.Size(568, 18);
			this.labelPreview.TabIndex = 6;
			this.labelPreview.Text = "Point at a picture to see it here";
			this.labelPreview.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			//
			// pictureBoxPreview
			//
			this.pictureBoxPreview.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.pictureBoxPreview.Location = new System.Drawing.Point(656, 288);
			this.pictureBoxPreview.Name = "pictureBoxPreview";
			this.pictureBoxPreview.Size = new System.Drawing.Size(568, 228);
			this.pictureBoxPreview.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pictureBoxPreview.TabIndex = 7;
			this.pictureBoxPreview.TabStop = false;
			//
			// labelNarrative
			//
			this.labelNarrative.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelNarrative.Location = new System.Drawing.Point(656, 528);
			this.labelNarrative.Name = "labelNarrative";
			this.labelNarrative.Size = new System.Drawing.Size(464, 18);
			this.labelNarrative.TabIndex = 8;
			this.labelNarrative.Text = "Narrative (the provider\'s own words)";
			this.labelNarrative.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			//
			// butQuickPaste
			//
			this.butQuickPaste.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butQuickPaste.Location = new System.Drawing.Point(1128, 524);
			this.butQuickPaste.Name = "butQuickPaste";
			this.butQuickPaste.Size = new System.Drawing.Size(96, 26);
			this.butQuickPaste.TabIndex = 9;
			this.butQuickPaste.Text = "&Quick Paste";
			this.butQuickPaste.Click += new System.EventHandler(this.butQuickPaste_Click);
			//
			// textNarrative
			//
			this.textNarrative.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textNarrative.DetectLinksEnabled = false;
			this.textNarrative.DetectUrls = false;
			this.textNarrative.Location = new System.Drawing.Point(656, 558);
			this.textNarrative.MaxLength = 2000;
			this.textNarrative.Name = "textNarrative";
			this.textNarrative.QuickPasteType = OpenPmsDentalBusiness.EnumQuickPasteType.Claim;
			this.textNarrative.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textNarrative.Size = new System.Drawing.Size(568, 126);
			this.textNarrative.TabIndex = 10;
			this.textNarrative.Text = "";
			this.textNarrative.TextChanged += new System.EventHandler(this.textNarrative_TextChanged);
			//
			// labelHint
			//
			this.labelHint.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelHint.Location = new System.Drawing.Point(8, 696);
			this.labelHint.Name = "labelHint";
			this.labelHint.Size = new System.Drawing.Size(904, 32);
			this.labelHint.TabIndex = 11;
			this.labelHint.Text = "Click a picture to tick it or clear it; the picture under the mouse shows large on the right. Ticked for you: the newest bitewing, periapical and panoramic of the procedure\'s teeth from the last 12 months.";
			this.labelHint.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butComplete
			//
			this.butComplete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butComplete.Location = new System.Drawing.Point(920, 700);
			this.butComplete.Name = "butComplete";
			this.butComplete.Size = new System.Drawing.Size(96, 26);
			this.butComplete.TabIndex = 12;
			this.butComplete.Text = "&Complete";
			this.butComplete.Click += new System.EventHandler(this.butComplete_Click);
			//
			// butSaveDraft
			//
			this.butSaveDraft.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSaveDraft.Location = new System.Drawing.Point(1024, 700);
			this.butSaveDraft.Name = "butSaveDraft";
			this.butSaveDraft.Size = new System.Drawing.Size(96, 26);
			this.butSaveDraft.TabIndex = 13;
			this.butSaveDraft.Text = "&Save Draft";
			this.butSaveDraft.Click += new System.EventHandler(this.butSaveDraft_Click);
			//
			// butLater
			//
			this.butLater.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butLater.Location = new System.Drawing.Point(1128, 700);
			this.butLater.Name = "butLater";
			this.butLater.Size = new System.Drawing.Size(96, 26);
			this.butLater.TabIndex = 14;
			this.butLater.Text = "&Later";
			this.butLater.Click += new System.EventHandler(this.butLater_Click);
			//
			// FormProcedureAttachments
			//
			this.ClientSize = new System.Drawing.Size(1232, 736);
			this.Controls.Add(this.butLater);
			this.Controls.Add(this.butSaveDraft);
			this.Controls.Add(this.butComplete);
			this.Controls.Add(this.labelHint);
			this.Controls.Add(this.textNarrative);
			this.Controls.Add(this.butQuickPaste);
			this.Controls.Add(this.labelNarrative);
			this.Controls.Add(this.pictureBoxPreview);
			this.Controls.Add(this.labelPreview);
			this.Controls.Add(this.thumbnailPicker);
			this.Controls.Add(this.butRefresh);
			this.Controls.Add(this.labelPictures);
			this.Controls.Add(this.labelNeeds);
			this.Controls.Add(this.checkSeparately);
			this.Controls.Add(this.gridProcs);
			this.Name = "FormProcedureAttachments";
			this.ShowInTaskbar = false;
			this.Text = "Attachments for the Claim";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormProcedureAttachments_FormClosing);
			this.Load += new System.EventHandler(this.FormProcedureAttachments_Load);
			((System.ComponentModel.ISupportInitialize)(this.pictureBoxPreview)).EndInit();
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private OpenPmsDental.UI.GridOD gridProcs;
		private OpenPmsDental.UI.CheckBox checkSeparately;
		private System.Windows.Forms.Label labelNeeds;
		private System.Windows.Forms.Label labelPictures;
		private OpenPmsDental.UI.Button butRefresh;
		private OpenPmsDental.UI.ThumbnailPicker thumbnailPicker;
		private System.Windows.Forms.Label labelPreview;
		private System.Windows.Forms.PictureBox pictureBoxPreview;
		private System.Windows.Forms.Label labelNarrative;
		private OpenPmsDental.UI.Button butQuickPaste;
		private OpenPmsDental.ODtextBox textNarrative;
		private System.Windows.Forms.Label labelHint;
		private OpenPmsDental.UI.Button butComplete;
		private OpenPmsDental.UI.Button butSaveDraft;
		private OpenPmsDental.UI.Button butLater;
	}
}
