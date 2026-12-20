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
			this.panelSend = new System.Windows.Forms.Panel();
			this.butSend = new OpenPmsDental.UI.Button();
			this.butSendMail = new OpenPmsDental.UI.Button();
			this.butSendFax = new OpenPmsDental.UI.Button();
			this.panelMail = new System.Windows.Forms.Panel();
			this.butPrint = new OpenPmsDental.UI.Button();
			this.labelLabels = new System.Windows.Forms.Label();
			this.comboLabels = new OpenPmsDental.UI.ComboBox();
			this.butView = new OpenPmsDental.UI.Button();
			this.butMarkMailed = new OpenPmsDental.UI.Button();
			this.butCancelMailing = new OpenPmsDental.UI.Button();
			this.panelRetry = new System.Windows.Forms.Panel();
			this.butRetry = new OpenPmsDental.UI.Button();
			this.butRetryMail = new OpenPmsDental.UI.Button();
			this.butRetryFax = new OpenPmsDental.UI.Button();
			this.panelSeat = new System.Windows.Forms.Panel();
			this.butSeatOpen = new OpenPmsDental.UI.Button();
			this.butSeatKeepWaiting = new OpenPmsDental.UI.Button();
			this.butSeatPrepDate = new OpenPmsDental.UI.Button();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			this.panelSend.SuspendLayout();
			this.panelMail.SuspendLayout();
			this.panelRetry.SuspendLayout();
			this.panelSeat.SuspendLayout();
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
			// panelSend
			//
			this.panelSend.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.panelSend.Controls.Add(this.butSendFax);
			this.panelSend.Controls.Add(this.butSendMail);
			this.panelSend.Controls.Add(this.butSend);
			this.panelSend.Location = new System.Drawing.Point(8, 488);
			this.panelSend.Name = "panelSend";
			this.panelSend.Size = new System.Drawing.Size(566, 24);
			this.panelSend.TabIndex = 4;
			//
			// butSend
			//
			this.butSend.Location = new System.Drawing.Point(0, 0);
			this.butSend.Name = "butSend";
			this.butSend.Size = new System.Drawing.Size(75, 24);
			this.butSend.TabIndex = 0;
			this.butSend.Text = "&Send";
			this.butSend.Click += new System.EventHandler(this.butSend_Click);
			//
			// butSendMail
			//
			this.butSendMail.Location = new System.Drawing.Point(81, 0);
			this.butSendMail.Name = "butSendMail";
			this.butSendMail.Size = new System.Drawing.Size(100, 24);
			this.butSendMail.TabIndex = 1;
			this.butSendMail.Text = "Send by &Mail";
			this.butSendMail.Click += new System.EventHandler(this.butSendMail_Click);
			//
			// butSendFax
			//
			this.butSendFax.Location = new System.Drawing.Point(187, 0);
			this.butSendFax.Name = "butSendFax";
			this.butSendFax.Size = new System.Drawing.Size(100, 24);
			this.butSendFax.TabIndex = 2;
			this.butSendFax.Text = "Send by &Fax";
			this.butSendFax.Click += new System.EventHandler(this.butSendFax_Click);
			//
			// panelMail
			//
			this.panelMail.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.panelMail.Controls.Add(this.butCancelMailing);
			this.panelMail.Controls.Add(this.butMarkMailed);
			this.panelMail.Controls.Add(this.butView);
			this.panelMail.Controls.Add(this.comboLabels);
			this.panelMail.Controls.Add(this.labelLabels);
			this.panelMail.Controls.Add(this.butPrint);
			this.panelMail.Location = new System.Drawing.Point(8, 488);
			this.panelMail.Name = "panelMail";
			this.panelMail.Size = new System.Drawing.Size(566, 24);
			this.panelMail.TabIndex = 5;
			this.panelMail.Visible = false;
			//
			// butPrint
			//
			this.butPrint.Location = new System.Drawing.Point(0, 0);
			this.butPrint.Name = "butPrint";
			this.butPrint.Size = new System.Drawing.Size(75, 24);
			this.butPrint.TabIndex = 0;
			this.butPrint.Text = "&Print";
			this.butPrint.Click += new System.EventHandler(this.butPrint_Click);
			//
			// labelLabels
			//
			this.labelLabels.Location = new System.Drawing.Point(81, 0);
			this.labelLabels.Name = "labelLabels";
			this.labelLabels.Size = new System.Drawing.Size(48, 24);
			this.labelLabels.TabIndex = 1;
			this.labelLabels.Text = "Labels";
			this.labelLabels.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboLabels
			//
			this.comboLabels.Location = new System.Drawing.Point(133, 0);
			this.comboLabels.Name = "comboLabels";
			this.comboLabels.Size = new System.Drawing.Size(130, 23);
			this.comboLabels.TabIndex = 2;
			//
			// butView
			//
			this.butView.Location = new System.Drawing.Point(269, 0);
			this.butView.Name = "butView";
			this.butView.Size = new System.Drawing.Size(75, 24);
			this.butView.TabIndex = 3;
			this.butView.Text = "&View";
			this.butView.Click += new System.EventHandler(this.butView_Click);
			//
			// butMarkMailed
			//
			this.butMarkMailed.Location = new System.Drawing.Point(350, 0);
			this.butMarkMailed.Name = "butMarkMailed";
			this.butMarkMailed.Size = new System.Drawing.Size(100, 24);
			this.butMarkMailed.TabIndex = 4;
			this.butMarkMailed.Text = "&Mark Mailed...";
			this.butMarkMailed.Click += new System.EventHandler(this.butMarkMailed_Click);
			//
			// butCancelMailing
			//
			this.butCancelMailing.Location = new System.Drawing.Point(456, 0);
			this.butCancelMailing.Name = "butCancelMailing";
			this.butCancelMailing.Size = new System.Drawing.Size(110, 24);
			this.butCancelMailing.TabIndex = 5;
			this.butCancelMailing.Text = "Cance&l Mailing...";
			this.butCancelMailing.Click += new System.EventHandler(this.butCancelMailing_Click);
			//
			// panelRetry
			//
			this.panelRetry.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.panelRetry.Controls.Add(this.butRetryFax);
			this.panelRetry.Controls.Add(this.butRetryMail);
			this.panelRetry.Controls.Add(this.butRetry);
			this.panelRetry.Location = new System.Drawing.Point(8, 488);
			this.panelRetry.Name = "panelRetry";
			this.panelRetry.Size = new System.Drawing.Size(566, 24);
			this.panelRetry.TabIndex = 6;
			this.panelRetry.Visible = false;
			//
			// butRetry
			//
			this.butRetry.Location = new System.Drawing.Point(0, 0);
			this.butRetry.Name = "butRetry";
			this.butRetry.Size = new System.Drawing.Size(75, 24);
			this.butRetry.TabIndex = 0;
			this.butRetry.Text = "Re&try...";
			this.butRetry.Click += new System.EventHandler(this.butRetry_Click);
			//
			// butRetryMail
			//
			this.butRetryMail.Location = new System.Drawing.Point(81, 0);
			this.butRetryMail.Name = "butRetryMail";
			this.butRetryMail.Size = new System.Drawing.Size(110, 24);
			this.butRetryMail.TabIndex = 1;
			this.butRetryMail.Text = "Retry by &Mail...";
			this.butRetryMail.Click += new System.EventHandler(this.butRetryMail_Click);
			//
			// butRetryFax
			//
			this.butRetryFax.Location = new System.Drawing.Point(197, 0);
			this.butRetryFax.Name = "butRetryFax";
			this.butRetryFax.Size = new System.Drawing.Size(110, 24);
			this.butRetryFax.TabIndex = 2;
			this.butRetryFax.Text = "Retry by &Fax...";
			this.butRetryFax.Visible = false;
			this.butRetryFax.Click += new System.EventHandler(this.butRetryFax_Click);
			//
			// panelSeat
			//
			this.panelSeat.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.panelSeat.Controls.Add(this.butSeatPrepDate);
			this.panelSeat.Controls.Add(this.butSeatKeepWaiting);
			this.panelSeat.Controls.Add(this.butSeatOpen);
			this.panelSeat.Location = new System.Drawing.Point(8, 488);
			this.panelSeat.Name = "panelSeat";
			this.panelSeat.Size = new System.Drawing.Size(566, 24);
			this.panelSeat.TabIndex = 9;
			this.panelSeat.Visible = false;
			//
			// butSeatOpen
			//
			this.butSeatOpen.Location = new System.Drawing.Point(0, 0);
			this.butSeatOpen.Name = "butSeatOpen";
			this.butSeatOpen.Size = new System.Drawing.Size(75, 24);
			this.butSeatOpen.TabIndex = 0;
			this.butSeatOpen.Text = "&Open";
			this.butSeatOpen.Click += new System.EventHandler(this.butSeatOpen_Click);
			//
			// butSeatKeepWaiting
			//
			this.butSeatKeepWaiting.Location = new System.Drawing.Point(81, 0);
			this.butSeatKeepWaiting.Name = "butSeatKeepWaiting";
			this.butSeatKeepWaiting.Size = new System.Drawing.Size(100, 24);
			this.butSeatKeepWaiting.TabIndex = 1;
			this.butSeatKeepWaiting.Text = "&Keep Waiting";
			this.butSeatKeepWaiting.Click += new System.EventHandler(this.butSeatKeepWaiting_Click);
			//
			// butSeatPrepDate
			//
			this.butSeatPrepDate.Location = new System.Drawing.Point(187, 0);
			this.butSeatPrepDate.Name = "butSeatPrepDate";
			this.butSeatPrepDate.Size = new System.Drawing.Size(120, 24);
			this.butSeatPrepDate.TabIndex = 2;
			this.butSeatPrepDate.Text = "Send on &Prep Date";
			this.butSeatPrepDate.Click += new System.EventHandler(this.butSeatPrepDate_Click);
			//
			// butRefresh
			//
			this.butRefresh.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butRefresh.Location = new System.Drawing.Point(696, 488);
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
			this.Controls.Add(this.panelSeat);
			this.Controls.Add(this.panelRetry);
			this.Controls.Add(this.panelMail);
			this.Controls.Add(this.panelSend);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.labelInfo);
			this.Controls.Add(this.comboShow);
			this.Controls.Add(this.labelShow);
			this.Name = "FormClaimsHeld";
			this.Text = "Claims to Send";
			this.Load += new System.EventHandler(this.FormClaimsHeld_Load);
			this.panelSend.ResumeLayout(false);
			this.panelMail.ResumeLayout(false);
			this.panelRetry.ResumeLayout(false);
			this.panelSeat.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label labelShow;
		private OpenPmsDental.UI.ComboBox comboShow;
		private System.Windows.Forms.Label labelInfo;
		private OpenPmsDental.UI.GridOD gridMain;
		private System.Windows.Forms.Panel panelSend;
		private OpenPmsDental.UI.Button butSend;
		private OpenPmsDental.UI.Button butSendMail;
		private OpenPmsDental.UI.Button butSendFax;
		private System.Windows.Forms.Panel panelMail;
		private OpenPmsDental.UI.Button butPrint;
		private System.Windows.Forms.Label labelLabels;
		private OpenPmsDental.UI.ComboBox comboLabels;
		private OpenPmsDental.UI.Button butView;
		private OpenPmsDental.UI.Button butMarkMailed;
		private OpenPmsDental.UI.Button butCancelMailing;
		private System.Windows.Forms.Panel panelRetry;
		private OpenPmsDental.UI.Button butRetry;
		private OpenPmsDental.UI.Button butRetryMail;
		private OpenPmsDental.UI.Button butRetryFax;
		private System.Windows.Forms.Panel panelSeat;
		private OpenPmsDental.UI.Button butSeatOpen;
		private OpenPmsDental.UI.Button butSeatKeepWaiting;
		private OpenPmsDental.UI.Button butSeatPrepDate;
		private OpenPmsDental.UI.Button butRefresh;
		private OpenPmsDental.UI.Button butClose;
	}
}
