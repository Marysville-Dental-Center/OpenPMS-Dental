namespace OpenPmsDental{
	partial class FormAlerts {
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
			this.tabAlerts = new OpenPmsDental.UI.TabControl();
			this.tabPageAll = new OpenPmsDental.UI.TabPage();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.tabPageClaims = new OpenPmsDental.UI.TabPage();
			this.tabPagePatients = new OpenPmsDental.UI.TabPage();
			this.tabPageSetup = new OpenPmsDental.UI.TabPage();
			this.tabPageJobs = new OpenPmsDental.UI.TabPage();
			this.labelOpenForm = new System.Windows.Forms.Label();
			this.butViewDetails = new OpenPmsDental.UI.Button();
			this.butDelete = new OpenPmsDental.UI.Button();
			this.butOpenForm = new OpenPmsDental.UI.Button();
			this.butMarkAsRead = new OpenPmsDental.UI.Button();
			this.butAcknowledge = new OpenPmsDental.UI.Button();
			this.label1 = new System.Windows.Forms.Label();
			this.butResolve = new OpenPmsDental.UI.Button();
			this.textDetail = new System.Windows.Forms.RichTextBox();
			this.labelWorkflow = new System.Windows.Forms.Label();
			this.tabAlerts.SuspendLayout();
			this.tabPageAll.SuspendLayout();
			this.SuspendLayout();
			// 
			// tabAlerts
			// 
			this.tabAlerts.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.tabAlerts.Controls.Add(this.tabPageAll);
			this.tabAlerts.Controls.Add(this.tabPageClaims);
			this.tabAlerts.Controls.Add(this.tabPagePatients);
			this.tabAlerts.Controls.Add(this.tabPageSetup);
			this.tabAlerts.Controls.Add(this.tabPageJobs);
			this.tabAlerts.Location = new System.Drawing.Point(8, 8);
			this.tabAlerts.Name = "tabAlerts";
			this.tabAlerts.Size = new System.Drawing.Size(740, 441);
			this.tabAlerts.TabIndex = 0;
			this.tabAlerts.SelectedIndexChanged += new System.EventHandler(this.tabAlerts_SelectedIndexChanged);
			// 
			// tabPageAll
			// 
			this.tabPageAll.Controls.Add(this.gridMain);
			this.tabPageAll.Location = new System.Drawing.Point(2, 21);
			this.tabPageAll.Name = "tabPageAll";
			this.tabPageAll.Size = new System.Drawing.Size(736, 418);
			this.tabPageAll.TabIndex = 0;
			this.tabPageAll.Text = "All";
			// 
			// tabPageClaims
			// 
			this.tabPageClaims.Location = new System.Drawing.Point(2, 21);
			this.tabPageClaims.Name = "tabPageClaims";
			this.tabPageClaims.Size = new System.Drawing.Size(736, 418);
			this.tabPageClaims.TabIndex = 1;
			this.tabPageClaims.Text = "Claims";
			// 
			// tabPagePatients
			// 
			this.tabPagePatients.Location = new System.Drawing.Point(2, 21);
			this.tabPagePatients.Name = "tabPagePatients";
			this.tabPagePatients.Size = new System.Drawing.Size(736, 418);
			this.tabPagePatients.TabIndex = 2;
			this.tabPagePatients.Text = "Patients and appointments";
			// 
			// tabPageSetup
			// 
			this.tabPageSetup.Location = new System.Drawing.Point(2, 21);
			this.tabPageSetup.Name = "tabPageSetup";
			this.tabPageSetup.Size = new System.Drawing.Size(736, 418);
			this.tabPageSetup.TabIndex = 3;
			this.tabPageSetup.Text = "Setup";
			// 
			// tabPageJobs
			// 
			this.tabPageJobs.Location = new System.Drawing.Point(2, 21);
			this.tabPageJobs.Name = "tabPageJobs";
			this.tabPageJobs.Size = new System.Drawing.Size(736, 418);
			this.tabPageJobs.TabIndex = 4;
			this.tabPageJobs.Text = "Jobs and system";
			// 
			// gridMain
			// 
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.Location = new System.Drawing.Point(0, 0);
			this.gridMain.Name = "gridMain";
			this.gridMain.SelectionMode = OpenPmsDental.UI.GridSelectionMode.MultiExtended;
			this.gridMain.Size = new System.Drawing.Size(736, 418);
			this.gridMain.TitleVisible = false;
			this.gridMain.TabIndex = 1;
			this.gridMain.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridAlerts_CellClick);
			// 
			// labelOpenForm
			// 
			this.labelOpenForm.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelOpenForm.Location = new System.Drawing.Point(756, 120);
			this.labelOpenForm.TextAlign = System.Drawing.ContentAlignment.TopCenter;
			this.labelOpenForm.Name = "labelOpenForm";
			this.labelOpenForm.Size = new System.Drawing.Size(152, 54);
			this.labelOpenForm.TabIndex = 7;
			this.labelOpenForm.Text = "eServices eConnector Service";
			// 
			// butViewDetails
			// 
			this.butViewDetails.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butViewDetails.Enabled = false;
			this.butViewDetails.Location = new System.Drawing.Point(792, 36);
			this.butViewDetails.Name = "butViewDetails";
			this.butViewDetails.Size = new System.Drawing.Size(80, 24);
			this.butViewDetails.TabIndex = 3;
			this.butViewDetails.Text = "View Details";
			this.butViewDetails.UseVisualStyleBackColor = true;
			this.butViewDetails.Click += new System.EventHandler(this.butViewDetails_Click);
			// 
			// butDelete
			// 
			this.butDelete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butDelete.Enabled = false;
			this.butDelete.Location = new System.Drawing.Point(792, 64);
			this.butDelete.Name = "butDelete";
			this.butDelete.Size = new System.Drawing.Size(80, 24);
			this.butDelete.TabIndex = 4;
			this.butDelete.Text = "Delete";
			this.butDelete.UseVisualStyleBackColor = true;
			this.butDelete.Click += new System.EventHandler(this.butDelete_Click);
			// 
			// butOpenForm
			// 
			this.butOpenForm.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butOpenForm.Enabled = false;
			this.butOpenForm.Location = new System.Drawing.Point(792, 92);
			this.butOpenForm.Name = "butOpenForm";
			this.butOpenForm.Size = new System.Drawing.Size(80, 24);
			this.butOpenForm.TabIndex = 5;
			this.butOpenForm.Text = "Open";
			this.butOpenForm.UseVisualStyleBackColor = true;
			this.butOpenForm.Click += new System.EventHandler(this.butOpenForm_Click);
			// 
			// butMarkAsRead
			// 
			this.butMarkAsRead.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butMarkAsRead.Enabled = false;
			this.butMarkAsRead.Location = new System.Drawing.Point(792, 8);
			this.butMarkAsRead.Name = "butMarkAsRead";
			this.butMarkAsRead.Size = new System.Drawing.Size(80, 24);
			this.butMarkAsRead.TabIndex = 2;
			this.butMarkAsRead.Text = "Mark Read";
			this.butMarkAsRead.UseVisualStyleBackColor = true;
			this.butMarkAsRead.Click += new System.EventHandler(this.butMarkAsRead_Click);
			// 
			// butAcknowledge
			// 
			this.butAcknowledge.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butAcknowledge.Location = new System.Drawing.Point(792, 178);
			this.butAcknowledge.Name = "butAcknowledge";
			this.butAcknowledge.Size = new System.Drawing.Size(80, 24);
			this.butAcknowledge.TabIndex = 8;
			this.butAcknowledge.Text = "Acknowledge";
			this.butAcknowledge.UseVisualStyleBackColor = true;
			this.butAcknowledge.Click += new System.EventHandler(this.butAcknowledge_Click);
			// 
			// label1
			// 
			this.label1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.label1.Location = new System.Drawing.Point(756, 206);
			this.label1.TextAlign = System.Drawing.ContentAlignment.TopCenter;
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(152, 18);
			this.label1.TabIndex = 9;
			this.label1.Text = "(Delete or Mark Read)";
			// 
			// butResolve
			// 
			this.butResolve.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butResolve.Enabled = false;
			this.butResolve.Location = new System.Drawing.Point(792, 234);
			this.butResolve.Name = "butResolve";
			this.butResolve.Size = new System.Drawing.Size(80, 24);
			this.butResolve.TabIndex = 10;
			this.butResolve.Text = "Resolve";
			this.butResolve.UseVisualStyleBackColor = true;
			this.butResolve.Click += new System.EventHandler(this.butResolve_Click);
			// 
			// textDetail
			// 
			this.textDetail.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textDetail.Location = new System.Drawing.Point(8, 457);
			this.textDetail.DetectUrls = false;
			this.textDetail.Multiline = true;
			this.textDetail.Name = "textDetail";
			this.textDetail.ReadOnly = true;
			this.textDetail.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textDetail.MouseDoubleClick += new System.Windows.Forms.MouseEventHandler(this.textDetail_MouseDoubleClick);
			this.textDetail.Size = new System.Drawing.Size(755, 96);
			this.textDetail.TabIndex = 11;
			// 
			// labelWorkflow
			// 
			this.labelWorkflow.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelWorkflow.Location = new System.Drawing.Point(8, 561);
			this.labelWorkflow.Name = "labelWorkflow";
			this.labelWorkflow.Size = new System.Drawing.Size(755, 24);
			this.labelWorkflow.TabIndex = 12;
			this.labelWorkflow.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// FormAlerts
			// 
			this.ClientSize = new System.Drawing.Size(916, 593);
			this.Controls.Add(this.labelWorkflow);
			this.Controls.Add(this.textDetail);
			this.Controls.Add(this.butResolve);
			this.Controls.Add(this.label1);
			this.Controls.Add(this.butAcknowledge);
			this.Controls.Add(this.labelOpenForm);
			this.Controls.Add(this.butViewDetails);
			this.Controls.Add(this.tabAlerts);
			this.Controls.Add(this.butDelete);
			this.Controls.Add(this.butOpenForm);
			this.Controls.Add(this.butMarkAsRead);
			this.Name = "FormAlerts";
			this.Text = "Alerts";
			this.Load += new System.EventHandler(this.FormAlerts_Load);
			this.tabAlerts.ResumeLayout(false);
			this.tabPageAll.ResumeLayout(false);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion
		private UI.TabControl tabAlerts;
		private UI.TabPage tabPageAll;
		private UI.TabPage tabPageClaims;
		private UI.TabPage tabPagePatients;
		private UI.TabPage tabPageSetup;
		private UI.TabPage tabPageJobs;
		private UI.GridOD gridMain;
		private UI.Button butDelete;
		private UI.Button butOpenForm;
		private UI.Button butMarkAsRead;
		private UI.Button butViewDetails;
		private System.Windows.Forms.Label labelOpenForm;
		private UI.Button butAcknowledge;
		private System.Windows.Forms.Label label1;
		private UI.Button butResolve;
		private System.Windows.Forms.RichTextBox textDetail;
		private System.Windows.Forms.Label labelWorkflow;
	}
}