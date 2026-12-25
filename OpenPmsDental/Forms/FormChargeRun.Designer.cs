namespace OpenPmsDental {
	partial class FormChargeRun {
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
			this.labelWhat = new System.Windows.Forms.Label();
			this.textHow = new System.Windows.Forms.RichTextBox();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.butGoOn = new OpenPmsDental.UI.Button();
			this.butUndo = new OpenPmsDental.UI.Button();
			this.butGoToAccount = new OpenPmsDental.UI.Button();
			this.butOpenSave = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// labelWhat
			//
			this.labelWhat.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.labelWhat.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.labelWhat.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.labelWhat.Location = new System.Drawing.Point(8, 8);
			this.labelWhat.Name = "labelWhat";
			this.labelWhat.Size = new System.Drawing.Size(784, 23);
			this.labelWhat.TabIndex = 0;
			this.labelWhat.Text = "The charges are not finished.";
			//
			// textHow
			//
			this.textHow.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.textHow.DetectUrls = false;
			this.textHow.ReadOnly = true;
			this.textHow.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textHow.Location = new System.Drawing.Point(8, 35);
			this.textHow.Name = "textHow";
			this.textHow.Size = new System.Drawing.Size(784, 88);
			this.textHow.TabIndex = 1;
			//
			// gridMain
			//
			this.gridMain.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.gridMain.TitleVisible = false;
			this.gridMain.TranslationName = "TableChargeRun";
			this.gridMain.Location = new System.Drawing.Point(8, 131);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(784, 285);
			this.gridMain.TabIndex = 2;
			this.gridMain.SelectionCommitted += new System.EventHandler(this.gridMain_SelectionCommitted);
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			//
			// butGoOn
			//
			this.butGoOn.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butGoOn.Location = new System.Drawing.Point(8, 428);
			this.butGoOn.Name = "butGoOn";
			this.butGoOn.Size = new System.Drawing.Size(80, 24);
			this.butGoOn.TabIndex = 3;
			this.butGoOn.Text = "Go On";
			this.butGoOn.Click += new System.EventHandler(this.butGoOn_Click);
			//
			// butUndo
			//
			this.butUndo.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butUndo.Location = new System.Drawing.Point(96, 428);
			this.butUndo.Name = "butUndo";
			this.butUndo.Size = new System.Drawing.Size(80, 24);
			this.butUndo.TabIndex = 4;
			this.butUndo.Text = "Undo";
			this.butUndo.Click += new System.EventHandler(this.butUndo_Click);
			//
			// butGoToAccount
			//
			this.butGoToAccount.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butGoToAccount.Location = new System.Drawing.Point(200, 428);
			this.butGoToAccount.Name = "butGoToAccount";
			this.butGoToAccount.Size = new System.Drawing.Size(100, 24);
			this.butGoToAccount.TabIndex = 5;
			this.butGoToAccount.Text = "Go to Account";
			this.butGoToAccount.Click += new System.EventHandler(this.butGoToAccount_Click);
			//
			// butOpenSave
			//
			this.butOpenSave.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butOpenSave.Location = new System.Drawing.Point(308, 428);
			this.butOpenSave.Name = "butOpenSave";
			this.butOpenSave.Size = new System.Drawing.Size(140, 24);
			this.butOpenSave.TabIndex = 6;
			this.butOpenSave.Text = "Open Unfinished Save";
			this.butOpenSave.Click += new System.EventHandler(this.butOpenSave_Click);
			//
			// butClose
			//
			this.butClose.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right);
			this.butClose.Location = new System.Drawing.Point(712, 428);
			this.butClose.Name = "butClose";
			this.butClose.Size = new System.Drawing.Size(80, 24);
			this.butClose.TabIndex = 7;
			this.butClose.Text = "Close";
			this.butClose.Click += new System.EventHandler(this.butClose_Click);
			//
			// FormChargeRun
			//
			this.ClientSize = new System.Drawing.Size(800, 460);
			this.Controls.Add(this.butClose);
			this.Controls.Add(this.butOpenSave);
			this.Controls.Add(this.butGoToAccount);
			this.Controls.Add(this.butUndo);
			this.Controls.Add(this.butGoOn);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.textHow);
			this.Controls.Add(this.labelWhat);
			this.Name = "FormChargeRun";
			this.Text = "Charges Not Finished";
			this.Load += new System.EventHandler(this.FormChargeRun_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.Label labelWhat;
		private System.Windows.Forms.RichTextBox textHow;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.Button butGoOn;
		private OpenPmsDental.UI.Button butUndo;
		private OpenPmsDental.UI.Button butGoToAccount;
		private OpenPmsDental.UI.Button butOpenSave;
		private OpenPmsDental.UI.Button butClose;
	}
}
