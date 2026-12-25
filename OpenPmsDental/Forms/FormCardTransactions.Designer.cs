namespace OpenPmsDental {
	partial class FormCardTransactions {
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
			this.labelFrom = new System.Windows.Forms.Label();
			this.textDateFrom = new OpenPmsDental.ValidDate();
			this.labelTo = new System.Windows.Forms.Label();
			this.textDateTo = new OpenPmsDental.ValidDate();
			this.labelPatient = new System.Windows.Forms.Label();
			this.textPatient = new System.Windows.Forms.TextBox();
			this.butPatient = new OpenPmsDental.UI.Button();
			this.butPatientAll = new OpenPmsDental.UI.Button();
			this.labelStatus = new System.Windows.Forms.Label();
			this.comboStatus = new OpenPmsDental.UI.ComboBox();
			this.labelCompany = new System.Windows.Forms.Label();
			this.comboCompany = new OpenPmsDental.UI.ComboBox();
			this.comboClinic = new OpenPmsDental.UI.ComboBoxClinicPicker();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.panelKept = new System.Windows.Forms.Panel();
			this.labelKept = new System.Windows.Forms.Label();
			this.butSendNow = new OpenPmsDental.UI.Button();
			this.tabMain = new OpenPmsDental.UI.TabControl();
			this.tabPageSettle = new OpenPmsDental.UI.TabPage();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.tabPageAll = new OpenPmsDental.UI.TabPage();
			this.textBox = new System.Windows.Forms.RichTextBox();
			this.butSettle = new OpenPmsDental.UI.Button();
			this.butOpenPayment = new OpenPmsDental.UI.Button();
			this.butGoToAccount = new OpenPmsDental.UI.Button();
			this.butVoid = new OpenPmsDental.UI.Button();
			this.butReturn = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			this.panelKept.SuspendLayout();
			this.tabMain.SuspendLayout();
			this.tabPageSettle.SuspendLayout();
			this.tabPageAll.SuspendLayout();
			this.SuspendLayout();
			//
			// labelFrom
			//
			this.labelFrom.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.labelFrom.Location = new System.Drawing.Point(8, 8);
			this.labelFrom.Name = "labelFrom";
			this.labelFrom.Size = new System.Drawing.Size(34, 23);
			this.labelFrom.TabIndex = 0;
			this.labelFrom.Text = "From";
			//
			// textDateFrom
			//
			this.textDateFrom.Location = new System.Drawing.Point(48, 8);
			this.textDateFrom.Name = "textDateFrom";
			this.textDateFrom.Size = new System.Drawing.Size(88, 23);
			this.textDateFrom.TabIndex = 1;
			//
			// labelTo
			//
			this.labelTo.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.labelTo.Location = new System.Drawing.Point(144, 8);
			this.labelTo.Name = "labelTo";
			this.labelTo.Size = new System.Drawing.Size(20, 23);
			this.labelTo.TabIndex = 2;
			this.labelTo.Text = "To";
			//
			// textDateTo
			//
			this.textDateTo.Location = new System.Drawing.Point(170, 8);
			this.textDateTo.Name = "textDateTo";
			this.textDateTo.Size = new System.Drawing.Size(88, 23);
			this.textDateTo.TabIndex = 3;
			//
			// labelPatient
			//
			this.labelPatient.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.labelPatient.Location = new System.Drawing.Point(266, 8);
			this.labelPatient.Name = "labelPatient";
			this.labelPatient.Size = new System.Drawing.Size(46, 23);
			this.labelPatient.TabIndex = 4;
			this.labelPatient.Text = "Patient";
			//
			// textPatient
			//
			this.textPatient.ReadOnly = true;
			this.textPatient.Location = new System.Drawing.Point(318, 8);
			this.textPatient.Name = "textPatient";
			this.textPatient.Size = new System.Drawing.Size(140, 23);
			this.textPatient.TabIndex = 5;
			//
			// butPatient
			//
			this.butPatient.Location = new System.Drawing.Point(462, 8);
			this.butPatient.Name = "butPatient";
			this.butPatient.Size = new System.Drawing.Size(24, 23);
			this.butPatient.TabIndex = 6;
			this.butPatient.Text = "...";
			this.butPatient.Click += new System.EventHandler(this.butPatient_Click);
			//
			// butPatientAll
			//
			this.butPatientAll.Location = new System.Drawing.Point(490, 8);
			this.butPatientAll.Name = "butPatientAll";
			this.butPatientAll.Size = new System.Drawing.Size(36, 23);
			this.butPatientAll.TabIndex = 7;
			this.butPatientAll.Text = "All";
			this.butPatientAll.Click += new System.EventHandler(this.butPatientAll_Click);
			//
			// labelStatus
			//
			this.labelStatus.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.labelStatus.Location = new System.Drawing.Point(534, 8);
			this.labelStatus.Name = "labelStatus";
			this.labelStatus.Size = new System.Drawing.Size(42, 23);
			this.labelStatus.TabIndex = 8;
			this.labelStatus.Text = "Status";
			//
			// comboStatus
			//
			this.comboStatus.Location = new System.Drawing.Point(582, 8);
			this.comboStatus.Name = "comboStatus";
			this.comboStatus.Size = new System.Drawing.Size(110, 23);
			this.comboStatus.TabIndex = 9;
			this.comboStatus.SelectionChangeCommitted += new System.EventHandler(this.Filter_Changed);
			//
			// labelCompany
			//
			this.labelCompany.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.labelCompany.Location = new System.Drawing.Point(700, 8);
			this.labelCompany.Name = "labelCompany";
			this.labelCompany.Size = new System.Drawing.Size(86, 23);
			this.labelCompany.TabIndex = 10;
			this.labelCompany.Text = "Card company";
			//
			// comboCompany
			//
			this.comboCompany.Location = new System.Drawing.Point(792, 8);
			this.comboCompany.Name = "comboCompany";
			this.comboCompany.Size = new System.Drawing.Size(170, 23);
			this.comboCompany.TabIndex = 11;
			this.comboCompany.SelectionChangeCommitted += new System.EventHandler(this.Filter_Changed);
			//
			// comboClinic
			//
			this.comboClinic.IncludeAll = true;
			this.comboClinic.IncludeUnassigned = true;
			this.comboClinic.Location = new System.Drawing.Point(970, 8);
			this.comboClinic.Name = "comboClinic";
			this.comboClinic.Size = new System.Drawing.Size(206, 23);
			this.comboClinic.TabIndex = 12;
			this.comboClinic.SelectionChangeCommitted += new System.EventHandler(this.Filter_Changed);
			//
			// butRefresh
			//
			this.butRefresh.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right);
			this.butRefresh.Location = new System.Drawing.Point(1181, 8);
			this.butRefresh.Name = "butRefresh";
			this.butRefresh.Size = new System.Drawing.Size(75, 23);
			this.butRefresh.TabIndex = 13;
			this.butRefresh.Text = "Refresh";
			this.butRefresh.Click += new System.EventHandler(this.Filter_Changed);
			//
			// panelKept
			//
			this.panelKept.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.panelKept.Controls.Add(this.labelKept);
			this.panelKept.Controls.Add(this.butSendNow);
			this.panelKept.Visible = false;
			this.panelKept.Location = new System.Drawing.Point(8, 35);
			this.panelKept.Name = "panelKept";
			this.panelKept.Size = new System.Drawing.Size(1248, 32);
			this.panelKept.TabIndex = 14;
			//
			// labelKept
			//
			this.labelKept.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.labelKept.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.labelKept.Location = new System.Drawing.Point(8, 0);
			this.labelKept.Name = "labelKept";
			this.labelKept.Size = new System.Drawing.Size(1142, 32);
			this.labelKept.TabIndex = 0;
			this.labelKept.Text = "This computer has an answer from a card company that is not recorded yet: it is sent again by itself. Do not run that card again.";
			//
			// butSendNow
			//
			this.butSendNow.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right);
			this.butSendNow.Location = new System.Drawing.Point(1164, 4);
			this.butSendNow.Name = "butSendNow";
			this.butSendNow.Size = new System.Drawing.Size(80, 24);
			this.butSendNow.TabIndex = 1;
			this.butSendNow.Text = "Send Now";
			this.butSendNow.Click += new System.EventHandler(this.butSendNow_Click);
			//
			// tabMain
			//
			this.tabMain.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.tabMain.Controls.Add(this.tabPageSettle);
			this.tabMain.Controls.Add(this.tabPageAll);
			this.tabMain.Location = new System.Drawing.Point(8, 35);
			this.tabMain.Name = "tabMain";
			this.tabMain.Size = new System.Drawing.Size(1248, 469);
			this.tabMain.TabIndex = 15;
			this.tabMain.SelectedIndexChanged += new System.EventHandler(this.tabMain_SelectedIndexChanged);
			//
			// tabPageSettle
			//
			this.tabPageSettle.Controls.Add(this.gridMain);
			this.tabPageSettle.Location = new System.Drawing.Point(2, 21);
			this.tabPageSettle.Name = "tabPageSettle";
			this.tabPageSettle.Size = new System.Drawing.Size(1244, 446);
			this.tabPageSettle.TabIndex = 0;
			this.tabPageSettle.Text = "To settle";
			//
			// gridMain
			//
			this.gridMain.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.gridMain.TitleVisible = false;
			this.gridMain.TranslationName = "TableCardTransactions";
			this.gridMain.Location = new System.Drawing.Point(0, 0);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(1244, 446);
			this.gridMain.TabIndex = 0;
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			this.gridMain.SelectionCommitted += new System.EventHandler(this.gridMain_SelectionCommitted);
			//
			// tabPageAll
			//
			this.tabPageAll.Location = new System.Drawing.Point(2, 21);
			this.tabPageAll.Name = "tabPageAll";
			this.tabPageAll.Size = new System.Drawing.Size(1244, 446);
			this.tabPageAll.TabIndex = 1;
			this.tabPageAll.Text = "All";
			//
			// textBox
			//
			this.textBox.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.textBox.DetectUrls = false;
			this.textBox.ReadOnly = true;
			this.textBox.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textBox.Location = new System.Drawing.Point(8, 512);
			this.textBox.Name = "textBox";
			this.textBox.Size = new System.Drawing.Size(1248, 104);
			this.textBox.TabIndex = 16;
			//
			// butSettle
			//
			this.butSettle.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butSettle.Location = new System.Drawing.Point(8, 628);
			this.butSettle.Name = "butSettle";
			this.butSettle.Size = new System.Drawing.Size(80, 24);
			this.butSettle.TabIndex = 17;
			this.butSettle.Text = "Settle";
			this.butSettle.Click += new System.EventHandler(this.butSettle_Click);
			//
			// butOpenPayment
			//
			this.butOpenPayment.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butOpenPayment.Location = new System.Drawing.Point(96, 628);
			this.butOpenPayment.Name = "butOpenPayment";
			this.butOpenPayment.Size = new System.Drawing.Size(100, 24);
			this.butOpenPayment.TabIndex = 18;
			this.butOpenPayment.Text = "Open Payment";
			this.butOpenPayment.Click += new System.EventHandler(this.butOpenPayment_Click);
			//
			// butGoToAccount
			//
			this.butGoToAccount.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butGoToAccount.Location = new System.Drawing.Point(204, 628);
			this.butGoToAccount.Name = "butGoToAccount";
			this.butGoToAccount.Size = new System.Drawing.Size(100, 24);
			this.butGoToAccount.TabIndex = 19;
			this.butGoToAccount.Text = "Go to Account";
			this.butGoToAccount.Click += new System.EventHandler(this.butGoToAccount_Click);
			//
			// butVoid
			//
			this.butVoid.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butVoid.Location = new System.Drawing.Point(312, 628);
			this.butVoid.Name = "butVoid";
			this.butVoid.Size = new System.Drawing.Size(80, 24);
			this.butVoid.TabIndex = 20;
			this.butVoid.Text = "Void";
			this.butVoid.Click += new System.EventHandler(this.butVoid_Click);
			//
			// butReturn
			//
			this.butReturn.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butReturn.Location = new System.Drawing.Point(400, 628);
			this.butReturn.Name = "butReturn";
			this.butReturn.Size = new System.Drawing.Size(80, 24);
			this.butReturn.TabIndex = 21;
			this.butReturn.Text = "Return";
			this.butReturn.Click += new System.EventHandler(this.butReturn_Click);
			//
			// butClose
			//
			this.butClose.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right);
			this.butClose.Location = new System.Drawing.Point(1176, 628);
			this.butClose.Name = "butClose";
			this.butClose.Size = new System.Drawing.Size(80, 24);
			this.butClose.TabIndex = 22;
			this.butClose.Text = "Close";
			this.butClose.Click += new System.EventHandler(this.butClose_Click);
			//
			// FormCardTransactions
			//
			this.ClientSize = new System.Drawing.Size(1264, 660);
			this.Controls.Add(this.butClose);
			this.Controls.Add(this.butReturn);
			this.Controls.Add(this.butVoid);
			this.Controls.Add(this.butGoToAccount);
			this.Controls.Add(this.butOpenPayment);
			this.Controls.Add(this.butSettle);
			this.Controls.Add(this.textBox);
			this.Controls.Add(this.tabMain);
			this.Controls.Add(this.panelKept);
			this.Controls.Add(this.butRefresh);
			this.Controls.Add(this.comboClinic);
			this.Controls.Add(this.comboCompany);
			this.Controls.Add(this.labelCompany);
			this.Controls.Add(this.comboStatus);
			this.Controls.Add(this.labelStatus);
			this.Controls.Add(this.butPatientAll);
			this.Controls.Add(this.butPatient);
			this.Controls.Add(this.textPatient);
			this.Controls.Add(this.labelPatient);
			this.Controls.Add(this.textDateTo);
			this.Controls.Add(this.labelTo);
			this.Controls.Add(this.textDateFrom);
			this.Controls.Add(this.labelFrom);
			this.Name = "FormCardTransactions";
			this.Text = "Card Transactions";
			this.Load += new System.EventHandler(this.FormCardTransactions_Load);
			this.panelKept.ResumeLayout(false);
			this.tabMain.ResumeLayout(false);
			this.tabPageSettle.ResumeLayout(false);
			this.tabPageAll.ResumeLayout(false);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.Label labelFrom;
		private OpenPmsDental.ValidDate textDateFrom;
		private System.Windows.Forms.Label labelTo;
		private OpenPmsDental.ValidDate textDateTo;
		private System.Windows.Forms.Label labelPatient;
		private System.Windows.Forms.TextBox textPatient;
		private OpenPmsDental.UI.Button butPatient;
		private OpenPmsDental.UI.Button butPatientAll;
		private System.Windows.Forms.Label labelStatus;
		private OpenPmsDental.UI.ComboBox comboStatus;
		private System.Windows.Forms.Label labelCompany;
		private OpenPmsDental.UI.ComboBox comboCompany;
		private OpenPmsDental.UI.ComboBoxClinicPicker comboClinic;
		private OpenPmsDental.UI.Button butRefresh;
		private System.Windows.Forms.Panel panelKept;
		private System.Windows.Forms.Label labelKept;
		private OpenPmsDental.UI.Button butSendNow;
		private OpenPmsDental.UI.TabControl tabMain;
		private OpenPmsDental.UI.TabPage tabPageSettle;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.TabPage tabPageAll;
		private System.Windows.Forms.RichTextBox textBox;
		private OpenPmsDental.UI.Button butSettle;
		private OpenPmsDental.UI.Button butOpenPayment;
		private OpenPmsDental.UI.Button butGoToAccount;
		private OpenPmsDental.UI.Button butVoid;
		private OpenPmsDental.UI.Button butReturn;
		private OpenPmsDental.UI.Button butClose;
	}
}
