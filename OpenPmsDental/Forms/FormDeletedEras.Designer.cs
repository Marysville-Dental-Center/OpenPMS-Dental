namespace OpenPmsDental {
	partial class FormDeletedEras {
		private System.ComponentModel.IContainer components = null;

		protected override void Dispose(bool disposing) {
			if(disposing && (components != null)) {
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		private void InitializeComponent() {
			this.labelList = new System.Windows.Forms.Label();
			this.labelNote = new System.Windows.Forms.Label();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.butImportAgain = new OpenPmsDental.UI.Button();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// labelList
			//
			this.labelList.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelList.Location = new System.Drawing.Point(8, 8);
			this.labelList.Name = "labelList";
			this.labelList.Size = new System.Drawing.Size(603, 52);
			this.labelList.TabIndex = 0;
			//
			// gridMain
			//
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.Location = new System.Drawing.Point(8, 68);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(684, 308);
			this.gridMain.TabIndex = 2;
			this.gridMain.Title = "Deleted ERAs";
			this.gridMain.TranslationName = "TableDeletedEras";
			//
			// butRefresh
			//
			this.butRefresh.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butRefresh.Location = new System.Drawing.Point(617, 8);
			this.butRefresh.Name = "butRefresh";
			this.butRefresh.Size = new System.Drawing.Size(75, 24);
			this.butRefresh.TabIndex = 1;
			this.butRefresh.Text = "&Refresh";
			this.butRefresh.Click += new System.EventHandler(this.butRefresh_Click);
			//
			// labelNote
			//
			this.labelNote.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelNote.Location = new System.Drawing.Point(119, 388);
			this.labelNote.Name = "labelNote";
			this.labelNote.Size = new System.Drawing.Size(573, 24);
			this.labelNote.TabIndex = 4;
			this.labelNote.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butImportAgain
			//
			this.butImportAgain.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butImportAgain.Location = new System.Drawing.Point(8, 388);
			this.butImportAgain.Name = "butImportAgain";
			this.butImportAgain.Size = new System.Drawing.Size(105, 24);
			this.butImportAgain.TabIndex = 3;
			this.butImportAgain.Text = "&Import Again";
			this.butImportAgain.Click += new System.EventHandler(this.butImportAgain_Click);
			//
			// FormDeletedEras
			//
			this.ClientSize = new System.Drawing.Size(700, 420);
			this.Controls.Add(this.butImportAgain);
			this.Controls.Add(this.labelNote);
			this.Controls.Add(this.butRefresh);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.labelList);
			this.Name = "FormDeletedEras";
			this.Text = "Deleted ERAs";
			this.Load += new System.EventHandler(this.FormDeletedEras_Load);
			this.Shown += new System.EventHandler(this.FormDeletedEras_Shown);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label labelList;
		private System.Windows.Forms.Label labelNote;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.Button butImportAgain;
		private OpenPmsDental.UI.Button butRefresh;
	}
}
