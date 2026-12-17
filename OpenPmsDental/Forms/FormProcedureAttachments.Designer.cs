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
			this.labelNeeds = new System.Windows.Forms.Label();
			this.thumbnailPicker = new OpenPmsDental.UI.ThumbnailPicker();
			this.labelNarrative = new System.Windows.Forms.Label();
			this.textNarrative = new System.Windows.Forms.TextBox();
			this.labelHint = new System.Windows.Forms.Label();
			this.butComplete = new OpenPmsDental.UI.Button();
			this.butSaveDraft = new OpenPmsDental.UI.Button();
			this.butLater = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// gridProcs
			//
			this.gridProcs.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridProcs.Location = new System.Drawing.Point(8, 8);
			this.gridProcs.Name = "gridProcs";
			this.gridProcs.Size = new System.Drawing.Size(992, 132);
			this.gridProcs.TabIndex = 0;
			this.gridProcs.Title = "Procedures";
			this.gridProcs.TranslationName = "TableProcedureAttachments";
			this.gridProcs.SelectionCommitted += new System.EventHandler(this.gridProcs_SelectionCommitted);
			//
			// labelNeeds
			//
			this.labelNeeds.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelNeeds.Location = new System.Drawing.Point(8, 148);
			this.labelNeeds.Name = "labelNeeds";
			this.labelNeeds.Size = new System.Drawing.Size(992, 68);
			this.labelNeeds.TabIndex = 1;
			//
			// thumbnailPicker
			//
			this.thumbnailPicker.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.thumbnailPicker.Location = new System.Drawing.Point(8, 224);
			this.thumbnailPicker.Name = "thumbnailPicker";
			this.thumbnailPicker.Size = new System.Drawing.Size(640, 364);
			this.thumbnailPicker.TabIndex = 2;
			this.thumbnailPicker.SelectionChanged += new System.EventHandler(this.thumbnailPicker_SelectionChanged);
			//
			// labelNarrative
			//
			this.labelNarrative.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelNarrative.Location = new System.Drawing.Point(656, 224);
			this.labelNarrative.Name = "labelNarrative";
			this.labelNarrative.Size = new System.Drawing.Size(344, 18);
			this.labelNarrative.TabIndex = 3;
			this.labelNarrative.Text = "Narrative (the provider\'s own words)";
			this.labelNarrative.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			//
			// textNarrative
			//
			this.textNarrative.AcceptsReturn = true;
			this.textNarrative.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textNarrative.Location = new System.Drawing.Point(656, 244);
			this.textNarrative.MaxLength = 2000;
			this.textNarrative.Multiline = true;
			this.textNarrative.Name = "textNarrative";
			this.textNarrative.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textNarrative.Size = new System.Drawing.Size(344, 344);
			this.textNarrative.TabIndex = 4;
			this.textNarrative.TextChanged += new System.EventHandler(this.textNarrative_TextChanged);
			//
			// labelHint
			//
			this.labelHint.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelHint.Location = new System.Drawing.Point(8, 600);
			this.labelHint.Name = "labelHint";
			this.labelHint.Size = new System.Drawing.Size(680, 32);
			this.labelHint.TabIndex = 5;
			this.labelHint.Text = "Click a picture to tick it or clear it. Ticked for you: the newest bitewing, periapical and panoramic of the procedure\'s teeth from the 12 months before it.";
			this.labelHint.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butComplete
			//
			this.butComplete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butComplete.Location = new System.Drawing.Point(696, 604);
			this.butComplete.Name = "butComplete";
			this.butComplete.Size = new System.Drawing.Size(96, 26);
			this.butComplete.TabIndex = 6;
			this.butComplete.Text = "&Complete";
			this.butComplete.Click += new System.EventHandler(this.butComplete_Click);
			//
			// butSaveDraft
			//
			this.butSaveDraft.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSaveDraft.Location = new System.Drawing.Point(800, 604);
			this.butSaveDraft.Name = "butSaveDraft";
			this.butSaveDraft.Size = new System.Drawing.Size(96, 26);
			this.butSaveDraft.TabIndex = 7;
			this.butSaveDraft.Text = "&Save Draft";
			this.butSaveDraft.Click += new System.EventHandler(this.butSaveDraft_Click);
			//
			// butLater
			//
			this.butLater.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butLater.Location = new System.Drawing.Point(904, 604);
			this.butLater.Name = "butLater";
			this.butLater.Size = new System.Drawing.Size(96, 26);
			this.butLater.TabIndex = 8;
			this.butLater.Text = "&Later";
			this.butLater.Click += new System.EventHandler(this.butLater_Click);
			//
			// FormProcedureAttachments
			//
			this.ClientSize = new System.Drawing.Size(1008, 640);
			this.Controls.Add(this.butLater);
			this.Controls.Add(this.butSaveDraft);
			this.Controls.Add(this.butComplete);
			this.Controls.Add(this.labelHint);
			this.Controls.Add(this.textNarrative);
			this.Controls.Add(this.labelNarrative);
			this.Controls.Add(this.thumbnailPicker);
			this.Controls.Add(this.labelNeeds);
			this.Controls.Add(this.gridProcs);
			this.Name = "FormProcedureAttachments";
			this.ShowInTaskbar = false;
			this.Text = "Attachments for the Claim";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormProcedureAttachments_FormClosing);
			this.Load += new System.EventHandler(this.FormProcedureAttachments_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private OpenPmsDental.UI.GridOD gridProcs;
		private System.Windows.Forms.Label labelNeeds;
		private OpenPmsDental.UI.ThumbnailPicker thumbnailPicker;
		private System.Windows.Forms.Label labelNarrative;
		private System.Windows.Forms.TextBox textNarrative;
		private System.Windows.Forms.Label labelHint;
		private OpenPmsDental.UI.Button butComplete;
		private OpenPmsDental.UI.Button butSaveDraft;
		private OpenPmsDental.UI.Button butLater;
	}
}
