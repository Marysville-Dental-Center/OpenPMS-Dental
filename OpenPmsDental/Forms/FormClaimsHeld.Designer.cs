namespace OpenPmsDental {
	partial class FormClaimsHeld {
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
			this.labelShow = new System.Windows.Forms.Label();
			this.comboShow = new OpenPmsDental.UI.ComboBox();
			this.labelInfo = new System.Windows.Forms.Label();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.butSend = new OpenPmsDental.UI.Button();
			this.butSendMail = new OpenPmsDental.UI.Button();
			this.butSendFax = new OpenPmsDental.UI.Button();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// labelShow
			//
			this.labelShow.Location = new System.Drawing.Point(8, 8);
			this.labelShow.Name = "labelShow";
			this.labelShow.Size = new System.Drawing.Size(40, 23);
			this.labelShow.TabIndex = 0;
			this.labelShow.Text = "Show";
			this.labelShow.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboShow
			//
			this.comboShow.Location = new System.Drawing.Point(54, 8);
			this.comboShow.Name = "comboShow";
			this.comboShow.Size = new System.Drawing.Size(120, 23);
			this.comboShow.TabIndex = 1;
			this.comboShow.SelectionChangeCommitted += new System.EventHandler(this.comboShow_SelectionChangeCommitted);
			//
			// labelInfo
			//
			this.labelInfo.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelInfo.Location = new System.Drawing.Point(8, 39);
			this.labelInfo.Name = "labelInfo";
			this.labelInfo.Size = new System.Drawing.Size(844, 32);
			this.labelInfo.TabIndex = 2;
			//
			// gridMain
			//
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.Location = new System.Drawing.Point(8, 79);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(844, 397);
			this.gridMain.TabIndex = 3;
			this.gridMain.Title = "Held Claims";
			this.gridMain.TranslationName = "TableClaimsHeld";
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			this.gridMain.SelectionCommitted += new System.EventHandler(this.gridMain_SelectionCommitted);
			//
			// butSend
			//
			this.butSend.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butSend.Location = new System.Drawing.Point(8, 488);
			this.butSend.Name = "butSend";
			this.butSend.Size = new System.Drawing.Size(75, 24);
			this.butSend.TabIndex = 4;
			this.butSend.Text = "&Send";
			this.butSend.Click += new System.EventHandler(this.butSend_Click);
			//
			// butSendMail
			//
			this.butSendMail.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butSendMail.Location = new System.Drawing.Point(89, 488);
			this.butSendMail.Name = "butSendMail";
			this.butSendMail.Size = new System.Drawing.Size(100, 24);
			this.butSendMail.TabIndex = 5;
			this.butSendMail.Text = "Send by &Mail";
			this.butSendMail.Click += new System.EventHandler(this.butSendMail_Click);
			//
			// butSendFax
			//
			this.butSendFax.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butSendFax.Location = new System.Drawing.Point(195, 488);
			this.butSendFax.Name = "butSendFax";
			this.butSendFax.Size = new System.Drawing.Size(100, 24);
			this.butSendFax.TabIndex = 6;
			this.butSendFax.Text = "Send by &Fax";
			this.butSendFax.Click += new System.EventHandler(this.butSendFax_Click);
			//
			// butRefresh
			//
			this.butRefresh.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butRefresh.Location = new System.Drawing.Point(301, 488);
			this.butRefresh.Name = "butRefresh";
			this.butRefresh.Size = new System.Drawing.Size(75, 24);
			this.butRefresh.TabIndex = 7;
			this.butRefresh.Text = "&Refresh";
			this.butRefresh.Click += new System.EventHandler(this.butRefresh_Click);
			//
			// butClose
			//
			this.butClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butClose.Location = new System.Drawing.Point(777, 488);
			this.butClose.Name = "butClose";
			this.butClose.Size = new System.Drawing.Size(75, 24);
			this.butClose.TabIndex = 8;
			this.butClose.Text = "Close";
			this.butClose.Click += new System.EventHandler(this.butClose_Click);
			//
			// FormClaimsHeld
			//
			this.ClientSize = new System.Drawing.Size(860, 520);
			this.Controls.Add(this.butClose);
			this.Controls.Add(this.butRefresh);
			this.Controls.Add(this.butSendFax);
			this.Controls.Add(this.butSendMail);
			this.Controls.Add(this.butSend);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.labelInfo);
			this.Controls.Add(this.comboShow);
			this.Controls.Add(this.labelShow);
			this.Name = "FormClaimsHeld";
			this.Text = "Held Claims";
			this.Load += new System.EventHandler(this.FormClaimsHeld_Load);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label labelShow;
		private OpenPmsDental.UI.ComboBox comboShow;
		private System.Windows.Forms.Label labelInfo;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.Button butSend;
		private OpenPmsDental.UI.Button butSendMail;
		private OpenPmsDental.UI.Button butSendFax;
		private OpenPmsDental.UI.Button butRefresh;
		private OpenPmsDental.UI.Button butClose;
	}
}
