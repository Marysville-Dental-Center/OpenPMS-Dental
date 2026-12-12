namespace OpenPmsDental {
	partial class FormClearinghousePayers {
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
			this.labelSetting = new System.Windows.Forms.Label();
			this.labelSearch = new System.Windows.Forms.Label();
			this.textSearch = new System.Windows.Forms.TextBox();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.butAdd = new OpenPmsDental.UI.Button();
			this.butEdit = new OpenPmsDental.UI.Button();
			this.butPayerIds = new OpenPmsDental.UI.Button();
			this.butOK = new OpenPmsDental.UI.Button();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// labelSetting
			//
			this.labelSetting.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelSetting.Location = new System.Drawing.Point(8, 8);
			this.labelSetting.Name = "labelSetting";
			this.labelSetting.Size = new System.Drawing.Size(914, 32);
			this.labelSetting.TabIndex = 0;
			//
			// labelSearch
			//
			this.labelSearch.Location = new System.Drawing.Point(8, 48);
			this.labelSearch.Name = "labelSearch";
			this.labelSearch.Size = new System.Drawing.Size(52, 23);
			this.labelSearch.TabIndex = 1;
			this.labelSearch.Text = "Search";
			this.labelSearch.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textSearch
			//
			this.textSearch.Location = new System.Drawing.Point(66, 48);
			this.textSearch.MaxLength = 100;
			this.textSearch.Name = "textSearch";
			this.textSearch.Size = new System.Drawing.Size(200, 23);
			this.textSearch.TabIndex = 2;
			this.textSearch.KeyDown += new System.Windows.Forms.KeyEventHandler(this.textSearch_KeyDown);
			//
			// gridMain
			//
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.Location = new System.Drawing.Point(8, 80);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(914, 396);
			this.gridMain.TabIndex = 4;
			this.gridMain.Title = "Clearinghouse Payers";
			this.gridMain.TranslationName = "TableClearinghousePayers";
			this.gridMain.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellClick);
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			//
			// butAdd
			//
			this.butAdd.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butAdd.Location = new System.Drawing.Point(8, 488);
			this.butAdd.Name = "butAdd";
			this.butAdd.Size = new System.Drawing.Size(75, 24);
			this.butAdd.TabIndex = 5;
			this.butAdd.Text = "&Add";
			this.butAdd.Click += new System.EventHandler(this.butAdd_Click);
			//
			// butEdit
			//
			this.butEdit.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butEdit.Location = new System.Drawing.Point(89, 488);
			this.butEdit.Name = "butEdit";
			this.butEdit.Size = new System.Drawing.Size(75, 24);
			this.butEdit.TabIndex = 6;
			this.butEdit.Text = "&Edit";
			this.butEdit.Click += new System.EventHandler(this.butEdit_Click);
			//
			// butPayerIds
			//
			this.butPayerIds.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butPayerIds.Location = new System.Drawing.Point(170, 488);
			this.butPayerIds.Name = "butPayerIds";
			this.butPayerIds.Size = new System.Drawing.Size(240, 24);
			this.butPayerIds.TabIndex = 7;
			this.butPayerIds.Text = "Other clearinghouses\' payer IDs...";
			this.butPayerIds.Visible = false;
			this.butPayerIds.Click += new System.EventHandler(this.butPayerIds_Click);
			//
			// butRefresh
			//
			this.butRefresh.Location = new System.Drawing.Point(272, 48);
			this.butRefresh.Name = "butRefresh";
			this.butRefresh.Size = new System.Drawing.Size(75, 24);
			this.butRefresh.TabIndex = 3;
			this.butRefresh.Text = "&Refresh";
			this.butRefresh.Click += new System.EventHandler(this.butRefresh_Click);
			//
			// butClose
			//
			this.butClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butClose.Location = new System.Drawing.Point(847, 488);
			this.butClose.Name = "butClose";
			this.butClose.Size = new System.Drawing.Size(75, 24);
			this.butClose.TabIndex = 9;
			this.butClose.Text = "Close";
			this.butClose.Click += new System.EventHandler(this.butClose_Click);
			//
			// butOK
			//
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Location = new System.Drawing.Point(766, 488);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(75, 24);
			this.butOK.TabIndex = 8;
			this.butOK.Text = "&OK";
			this.butOK.Visible = false;
			this.butOK.Click += new System.EventHandler(this.butOK_Click);
			//
			// FormClearinghousePayers
			//
			this.ClientSize = new System.Drawing.Size(930, 520);
			this.Controls.Add(this.butOK);
			this.Controls.Add(this.butPayerIds);
			this.Controls.Add(this.textSearch);
			this.Controls.Add(this.labelSearch);
			this.Controls.Add(this.butClose);
			this.Controls.Add(this.butRefresh);
			this.Controls.Add(this.butEdit);
			this.Controls.Add(this.butAdd);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.labelSetting);
			this.Name = "FormClearinghousePayers";
			this.Text = "Clearinghouse Payers";
			this.Load += new System.EventHandler(this.FormClearinghousePayers_Load);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label labelSetting;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.Button butAdd;
		private OpenPmsDental.UI.Button butEdit;
		private OpenPmsDental.UI.Button butRefresh;
		private OpenPmsDental.UI.Button butClose;
		private System.Windows.Forms.Label labelSearch;
		private System.Windows.Forms.TextBox textSearch;
		private OpenPmsDental.UI.Button butPayerIds;
		private OpenPmsDental.UI.Button butOK;
	}
}
