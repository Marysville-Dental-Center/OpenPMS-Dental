namespace OpenPmsDental {
	partial class FormWindowsAccounts {
		private System.ComponentModel.IContainer components = null;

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
			this.labelSummary = new System.Windows.Forms.Label();
			this.checkOnlyToLook = new OpenPmsDental.UI.CheckBox();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.butLinkSame = new OpenPmsDental.UI.Button();
			this.butChoose = new OpenPmsDental.UI.Button();
			this.butRemove = new OpenPmsDental.UI.Button();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// labelSummary
			//
			this.labelSummary.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			this.labelSummary.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) | System.Windows.Forms.AnchorStyles.Right)));
			this.labelSummary.Location = new System.Drawing.Point(8, 12);
			this.labelSummary.Name = "labelSummary";
			this.labelSummary.Size = new System.Drawing.Size(848, 32);
			this.labelSummary.TabIndex = 0;
			this.labelSummary.Text = "";
			//
			// checkOnlyToLook
			//
			this.checkOnlyToLook.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkOnlyToLook.Location = new System.Drawing.Point(864, 8);
			this.checkOnlyToLook.Name = "checkOnlyToLook";
			this.checkOnlyToLook.Size = new System.Drawing.Size(228, 23);
			this.checkOnlyToLook.TabIndex = 1;
			this.checkOnlyToLook.Text = "Only what needs a look";
			this.checkOnlyToLook.Click += new System.EventHandler(this.checkOnlyToLook_Click);
			//
			// gridMain
			//
			this.gridMain.AllowSortingByColumn = true;
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) | System.Windows.Forms.AnchorStyles.Left) | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.SelectionMode = OpenPmsDental.UI.GridSelectionMode.MultiExtended;
			this.gridMain.Title = "Users";
			this.gridMain.TranslationName = "TableWindowsAccounts";
			this.gridMain.Location = new System.Drawing.Point(8, 48);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(1084, 560);
			this.gridMain.TabIndex = 2;
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			this.gridMain.SelectionCommitted += new System.EventHandler(this.gridMain_SelectionCommitted);
			//
			// butLinkSame
			//
			this.butLinkSame.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butLinkSame.Location = new System.Drawing.Point(8, 620);
			this.butLinkSame.Name = "butLinkSame";
			this.butLinkSame.Size = new System.Drawing.Size(130, 24);
			this.butLinkSame.TabIndex = 3;
			this.butLinkSame.Text = "&Link to Same Name";
			this.butLinkSame.Click += new System.EventHandler(this.butLinkSame_Click);
			//
			// butChoose
			//
			this.butChoose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butChoose.Location = new System.Drawing.Point(146, 620);
			this.butChoose.Name = "butChoose";
			this.butChoose.Size = new System.Drawing.Size(110, 24);
			this.butChoose.TabIndex = 4;
			this.butChoose.Text = "C&hoose Account";
			this.butChoose.Click += new System.EventHandler(this.butChoose_Click);
			//
			// butRemove
			//
			this.butRemove.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butRemove.Location = new System.Drawing.Point(264, 620);
			this.butRemove.Name = "butRemove";
			this.butRemove.Size = new System.Drawing.Size(100, 24);
			this.butRemove.TabIndex = 5;
			this.butRemove.Text = "Re&move Link";
			this.butRemove.Click += new System.EventHandler(this.butRemove_Click);
			//
			// butRefresh
			//
			this.butRefresh.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butRefresh.Location = new System.Drawing.Point(372, 620);
			this.butRefresh.Name = "butRefresh";
			this.butRefresh.Size = new System.Drawing.Size(80, 24);
			this.butRefresh.TabIndex = 6;
			this.butRefresh.Text = "&Refresh";
			this.butRefresh.Click += new System.EventHandler(this.butRefresh_Click);
			//
			// butClose
			//
			this.butClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butClose.Location = new System.Drawing.Point(1012, 620);
			this.butClose.Name = "butClose";
			this.butClose.Size = new System.Drawing.Size(80, 24);
			this.butClose.TabIndex = 7;
			this.butClose.Text = "&Close";
			this.butClose.Click += new System.EventHandler(this.butClose_Click);
			//
			// FormWindowsAccounts
			//
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.ClientSize = new System.Drawing.Size(1100, 652);
			this.Controls.Add(this.labelSummary);
			this.Controls.Add(this.checkOnlyToLook);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.butLinkSame);
			this.Controls.Add(this.butChoose);
			this.Controls.Add(this.butRemove);
			this.Controls.Add(this.butRefresh);
			this.Controls.Add(this.butClose);
			this.Name = "FormWindowsAccounts";
			this.Text = "Windows Accounts";
			this.Load += new System.EventHandler(this.FormWindowsAccounts_Load);
			this.ResumeLayout(false);
		}

		#endregion

		private System.Windows.Forms.Label labelSummary;
		private OpenPmsDental.UI.CheckBox checkOnlyToLook;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.Button butLinkSame;
		private OpenPmsDental.UI.Button butChoose;
		private OpenPmsDental.UI.Button butRemove;
		private OpenPmsDental.UI.Button butRefresh;
		private OpenPmsDental.UI.Button butClose;
	}
}
