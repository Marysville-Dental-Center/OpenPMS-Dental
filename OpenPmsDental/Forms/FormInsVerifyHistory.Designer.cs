namespace OpenPmsDental{
	partial class FormInsVerifyHistory {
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
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.gridPayer = new OpenPmsDental.UI.GridOD();
			this.labelPayer = new System.Windows.Forms.Label();
			this.SuspendLayout();
			//
			// gridMain
			//
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.Location = new System.Drawing.Point(8, 8);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(760, 260);
			this.gridMain.TabIndex = 0;
			this.gridMain.Title = "Verifications";
			this.gridMain.TranslationName = "TableInsVerifyHistory";
			//
			// gridPayer
			//
			this.gridPayer.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridPayer.Location = new System.Drawing.Point(8, 307);
			this.gridPayer.Name = "gridPayer";
			this.gridPayer.Size = new System.Drawing.Size(760, 180);
			this.gridPayer.TabIndex = 1;
			this.gridPayer.Title = "Read from the Payer";
			this.gridPayer.TranslationName = "TableInsVerifyPayer";
			//
			// labelPayer
			//
			this.labelPayer.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelPayer.AutoEllipsis = true;
			this.labelPayer.Location = new System.Drawing.Point(8, 276);
			this.labelPayer.Name = "labelPayer";
			this.labelPayer.Size = new System.Drawing.Size(760, 23);
			this.labelPayer.TabIndex = 2;
			this.labelPayer.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// FormInsVerifyHistory
			//
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.ClientSize = new System.Drawing.Size(776, 495);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.labelPayer);
			this.Controls.Add(this.gridPayer);
			this.Name = "FormInsVerifyHistory";
			this.Text = "Verification History";
			this.Load += new System.EventHandler(this.FormInsVerifyHistory_Load);
			this.ResumeLayout(false);

		}

		#endregion
		private UI.GridOD gridMain;
		private UI.GridOD gridPayer;
		private System.Windows.Forms.Label labelPayer;
	}
}
