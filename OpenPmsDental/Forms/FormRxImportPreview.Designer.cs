namespace OpenPmsDental {
	partial class FormRxImportPreview {
		private System.ComponentModel.IContainer components = null;

		protected override void Dispose(bool disposing) {
			if(disposing && (components != null)) {
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		private void InitializeComponent() {
			this.butImport = new OpenPmsDental.UI.Button();
			this.butCancel = new OpenPmsDental.UI.Button();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.labelSummary = new System.Windows.Forms.Label();
			this.SuspendLayout();
			// 
			// butImport
			// 
			this.butImport.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butImport.Location = new System.Drawing.Point(828, 416);
			this.butImport.Name = "butImport";
			this.butImport.Size = new System.Drawing.Size(75, 24);
			this.butImport.TabIndex = 2;
			this.butImport.Text = "&Import";
			this.butImport.Click += new System.EventHandler(this.butImport_Click);
			// 
			// butCancel
			// 
			this.butCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butCancel.Location = new System.Drawing.Point(909, 416);
			this.butCancel.Name = "butCancel";
			this.butCancel.Size = new System.Drawing.Size(75, 24);
			this.butCancel.TabIndex = 3;
			this.butCancel.Text = "&Cancel";
			this.butCancel.Click += new System.EventHandler(this.butCancel_Click);
			// 
			// gridMain
			// 
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.HScrollVisible = true;
			this.gridMain.Location = new System.Drawing.Point(8, 33);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(976, 371);
			this.gridMain.TabIndex = 1;
			this.gridMain.Title = "Prescription Templates in the File";
			this.gridMain.TranslationName = "TableRxImportPreview";
			// 
			// labelSummary
			// 
			this.labelSummary.Location = new System.Drawing.Point(8, 8);
			this.labelSummary.Name = "labelSummary";
			this.labelSummary.Size = new System.Drawing.Size(976, 23);
			this.labelSummary.TabIndex = 4;
			this.labelSummary.Text = "templates will be added";
			this.labelSummary.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// FormRxImportPreview
			// 
			this.ClientSize = new System.Drawing.Size(992, 448);
			this.Controls.Add(this.labelSummary);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.butCancel);
			this.Controls.Add(this.butImport);
			this.Name = "FormRxImportPreview";
			this.Text = "Import Prescription Templates";
			this.Load += new System.EventHandler(this.FormRxImportPreview_Load);
			this.ResumeLayout(false);

		}

		#endregion

		private OpenPmsDental.UI.Button butImport;
		private OpenPmsDental.UI.Button butCancel;
		private UI.GridOD gridMain;
		private System.Windows.Forms.Label labelSummary;
	}
}
