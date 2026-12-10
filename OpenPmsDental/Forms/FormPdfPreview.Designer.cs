namespace OpenPmsDental {
	partial class FormPdfPreview {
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
			this.webViewPdf = new CodeBase.Controls.ODWebView2();
			this.butPrint = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			((System.ComponentModel.ISupportInitialize)(this.webViewPdf)).BeginInit();
			this.SuspendLayout();
			//
			// webViewPdf
			//
			this.webViewPdf.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.webViewPdf.CreationProperties = null;
			this.webViewPdf.Location = new System.Drawing.Point(8, 8);
			this.webViewPdf.Name = "webViewPdf";
			this.webViewPdf.Size = new System.Drawing.Size(844, 668);
			this.webViewPdf.TabIndex = 0;
			this.webViewPdf.ZoomFactor = 1D;
			//
			// butPrint
			//
			this.butPrint.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butPrint.Location = new System.Drawing.Point(8, 688);
			this.butPrint.Name = "butPrint";
			this.butPrint.Size = new System.Drawing.Size(75, 24);
			this.butPrint.TabIndex = 1;
			this.butPrint.Text = "&Print...";
			this.butPrint.Click += new System.EventHandler(this.butPrint_Click);
			//
			// butClose
			//
			this.butClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butClose.Location = new System.Drawing.Point(777, 688);
			this.butClose.Name = "butClose";
			this.butClose.Size = new System.Drawing.Size(75, 24);
			this.butClose.TabIndex = 2;
			this.butClose.Text = "Close";
			this.butClose.Click += new System.EventHandler(this.butClose_Click);
			//
			// FormPdfPreview
			//
			this.ClientSize = new System.Drawing.Size(860, 720);
			this.Controls.Add(this.butClose);
			this.Controls.Add(this.butPrint);
			this.Controls.Add(this.webViewPdf);
			this.Name = "FormPdfPreview";
			this.Text = "Print Preview";
			this.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.FormPdfPreview_FormClosed);
			this.Load += new System.EventHandler(this.FormPdfPreview_Load);
			((System.ComponentModel.ISupportInitialize)(this.webViewPdf)).EndInit();
			this.ResumeLayout(false);

		}

		#endregion

		private CodeBase.Controls.ODWebView2 webViewPdf;
		private OpenPmsDental.UI.Button butPrint;
		private OpenPmsDental.UI.Button butClose;
	}
}
