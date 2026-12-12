namespace OpenPmsDental{
	partial class FormPodiumSetup {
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
			this.labelApiSends = new System.Windows.Forms.Label();
			this.labelAPITokenState = new System.Windows.Forms.Label();
			this.comboClinic = new OpenPmsDental.UI.ComboBoxClinicPicker();
			this.label9 = new System.Windows.Forms.Label();
			this.label8 = new System.Windows.Forms.Label();
			this.label7 = new System.Windows.Forms.Label();
			this.textLocationID = new System.Windows.Forms.TextBox();
			this.textAPIToken = new System.Windows.Forms.TextBox();
			this.textIntegrationName = new System.Windows.Forms.TextBox();
			this.groupBox3 = new OpenPmsDental.UI.GroupBox();
			this.radioTimeDismissedNewPat = new System.Windows.Forms.RadioButton();
			this.radioTimeArrivedNewPat = new System.Windows.Forms.RadioButton();
			this.radioSetCompleteNewPat = new System.Windows.Forms.RadioButton();
			this.groupBox2 = new OpenPmsDental.UI.GroupBox();
			this.radioTimeDismissedExistingPat = new System.Windows.Forms.RadioButton();
			this.radioTimeArrivedExistingPat = new System.Windows.Forms.RadioButton();
			this.radioSetCompleteExistingPat = new System.Windows.Forms.RadioButton();
			this.groupBox1 = new OpenPmsDental.UI.GroupBox();
			this.label2 = new System.Windows.Forms.Label();
			this.textApptSetComplete = new OpenPmsDental.ValidDouble();
			this.label1 = new System.Windows.Forms.Label();
			this.textApptTimeArrived = new OpenPmsDental.ValidDouble();
			this.textApptTimeDismissed = new OpenPmsDental.ValidDouble();
			this.label4 = new System.Windows.Forms.Label();
			this.checkEnabled = new OpenPmsDental.UI.CheckBox();
			this.butSave = new OpenPmsDental.UI.Button();
			this.checkShowCommlogsInChart = new OpenPmsDental.UI.CheckBox();
			this.groupBox3.SuspendLayout();
			this.groupBox2.SuspendLayout();
			this.groupBox1.SuspendLayout();
			this.SuspendLayout();
			// 
			// labelApiSends
			// 
			this.labelApiSends.Location = new System.Drawing.Point(212, 113);
			this.labelApiSends.Name = "labelApiSends";
			this.labelApiSends.Size = new System.Drawing.Size(312, 20);
			this.labelApiSends.TabIndex = 121;
			this.labelApiSends.Text = "The OpenPMS API sends the invitations.";
			this.labelApiSends.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelAPITokenState
			// 
			this.labelAPITokenState.Location = new System.Drawing.Point(404, 59);
			this.labelAPITokenState.Name = "labelAPITokenState";
			this.labelAPITokenState.Size = new System.Drawing.Size(120, 23);
			this.labelAPITokenState.TabIndex = 122;
			this.labelAPITokenState.Text = "Not read yet";
			this.labelAPITokenState.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// comboClinic
			// 
			this.comboClinic.HqDescription = "Headquarters";
			this.comboClinic.IncludeUnassigned = true;
			this.comboClinic.Location = new System.Drawing.Point(169, 161);
			this.comboClinic.Name = "comboClinic";
			this.comboClinic.Size = new System.Drawing.Size(195, 23);
			this.comboClinic.TabIndex = 120;
			this.comboClinic.SelectionChangeCommitted += new System.EventHandler(this.comboClinic_SelectionChangeCommitted);
			// 
			// label9
			// 
			this.label9.Location = new System.Drawing.Point(78, 86);
			this.label9.Name = "label9";
			this.label9.Size = new System.Drawing.Size(128, 23);
			this.label9.TabIndex = 118;
			this.label9.Text = "Location ID (required)";
			this.label9.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label8
			// 
			this.label8.Location = new System.Drawing.Point(86, 59);
			this.label8.Name = "label8";
			this.label8.Size = new System.Drawing.Size(120, 23);
			this.label8.TabIndex = 117;
			this.label8.Text = "API Token (required)";
			this.label8.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label7
			// 
			this.label7.Location = new System.Drawing.Point(26, 32);
			this.label7.Name = "label7";
			this.label7.Size = new System.Drawing.Size(180, 23);
			this.label7.TabIndex = 116;
			this.label7.Text = "Integration name (required)";
			this.label7.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textLocationID
			// 
			this.textLocationID.Location = new System.Drawing.Point(212, 86);
			this.textLocationID.Name = "textLocationID";
			this.textLocationID.Size = new System.Drawing.Size(312, 20);
			this.textLocationID.TabIndex = 115;
			// 
			// textAPIToken
			// 
			this.textAPIToken.Location = new System.Drawing.Point(212, 59);
			this.textAPIToken.Name = "textAPIToken";
			this.textAPIToken.Size = new System.Drawing.Size(188, 20);
			this.textAPIToken.TabIndex = 114;
			this.textAPIToken.UseSystemPasswordChar = true;
			// 
			// textIntegrationName
			// 
			this.textIntegrationName.Location = new System.Drawing.Point(212, 32);
			this.textIntegrationName.Name = "textIntegrationName";
			this.textIntegrationName.Size = new System.Drawing.Size(312, 20);
			this.textIntegrationName.TabIndex = 113;
			// 
			// groupBox3
			// 
			this.groupBox3.Controls.Add(this.radioTimeDismissedNewPat);
			this.groupBox3.Controls.Add(this.radioTimeArrivedNewPat);
			this.groupBox3.Controls.Add(this.radioSetCompleteNewPat);
			this.groupBox3.Location = new System.Drawing.Point(378, 192);
			this.groupBox3.Name = "groupBox3";
			this.groupBox3.Size = new System.Drawing.Size(148, 99);
			this.groupBox3.TabIndex = 112;
			this.groupBox3.TabStop = false;
			this.groupBox3.Text = "New Patient Trigger";
			// 
			// radioTimeDismissedNewPat
			// 
			this.radioTimeDismissedNewPat.Location = new System.Drawing.Point(8, 71);
			this.radioTimeDismissedNewPat.Name = "radioTimeDismissedNewPat";
			this.radioTimeDismissedNewPat.Size = new System.Drawing.Size(108, 20);
			this.radioTimeDismissedNewPat.TabIndex = 5;
			this.radioTimeDismissedNewPat.TabStop = true;
			this.radioTimeDismissedNewPat.Text = "Time Dismissed";
			this.radioTimeDismissedNewPat.UseVisualStyleBackColor = true;
			this.radioTimeDismissedNewPat.CheckedChanged += new System.EventHandler(this.RadioButton_CheckChanged);
			// 
			// radioTimeArrivedNewPat
			// 
			this.radioTimeArrivedNewPat.Location = new System.Drawing.Point(8, 47);
			this.radioTimeArrivedNewPat.Name = "radioTimeArrivedNewPat";
			this.radioTimeArrivedNewPat.Size = new System.Drawing.Size(93, 20);
			this.radioTimeArrivedNewPat.TabIndex = 4;
			this.radioTimeArrivedNewPat.TabStop = true;
			this.radioTimeArrivedNewPat.Text = "Time Arrived";
			this.radioTimeArrivedNewPat.UseVisualStyleBackColor = true;
			this.radioTimeArrivedNewPat.CheckedChanged += new System.EventHandler(this.RadioButton_CheckChanged);
			// 
			// radioSetCompleteNewPat
			// 
			this.radioSetCompleteNewPat.Location = new System.Drawing.Point(8, 23);
			this.radioSetCompleteNewPat.Name = "radioSetCompleteNewPat";
			this.radioSetCompleteNewPat.Size = new System.Drawing.Size(94, 20);
			this.radioSetCompleteNewPat.TabIndex = 3;
			this.radioSetCompleteNewPat.TabStop = true;
			this.radioSetCompleteNewPat.Text = "Set complete";
			this.radioSetCompleteNewPat.UseVisualStyleBackColor = true;
			this.radioSetCompleteNewPat.CheckedChanged += new System.EventHandler(this.RadioButton_CheckChanged);
			// 
			// groupBox2
			// 
			this.groupBox2.Controls.Add(this.radioTimeDismissedExistingPat);
			this.groupBox2.Controls.Add(this.radioTimeArrivedExistingPat);
			this.groupBox2.Controls.Add(this.radioSetCompleteExistingPat);
			this.groupBox2.Location = new System.Drawing.Point(212, 192);
			this.groupBox2.Name = "groupBox2";
			this.groupBox2.Size = new System.Drawing.Size(158, 99);
			this.groupBox2.TabIndex = 111;
			this.groupBox2.TabStop = false;
			this.groupBox2.Text = "Existing Patient Trigger";
			// 
			// radioTimeDismissedExistingPat
			// 
			this.radioTimeDismissedExistingPat.Location = new System.Drawing.Point(8, 71);
			this.radioTimeDismissedExistingPat.Name = "radioTimeDismissedExistingPat";
			this.radioTimeDismissedExistingPat.Size = new System.Drawing.Size(108, 20);
			this.radioTimeDismissedExistingPat.TabIndex = 2;
			this.radioTimeDismissedExistingPat.TabStop = true;
			this.radioTimeDismissedExistingPat.Text = "Time Dismissed";
			this.radioTimeDismissedExistingPat.UseVisualStyleBackColor = true;
			this.radioTimeDismissedExistingPat.CheckedChanged += new System.EventHandler(this.RadioButton_CheckChanged);
			// 
			// radioTimeArrivedExistingPat
			// 
			this.radioTimeArrivedExistingPat.Location = new System.Drawing.Point(8, 47);
			this.radioTimeArrivedExistingPat.Name = "radioTimeArrivedExistingPat";
			this.radioTimeArrivedExistingPat.Size = new System.Drawing.Size(93, 20);
			this.radioTimeArrivedExistingPat.TabIndex = 1;
			this.radioTimeArrivedExistingPat.TabStop = true;
			this.radioTimeArrivedExistingPat.Text = "Time Arrived";
			this.radioTimeArrivedExistingPat.UseVisualStyleBackColor = true;
			this.radioTimeArrivedExistingPat.CheckedChanged += new System.EventHandler(this.RadioButton_CheckChanged);
			// 
			// radioSetCompleteExistingPat
			// 
			this.radioSetCompleteExistingPat.Location = new System.Drawing.Point(8, 23);
			this.radioSetCompleteExistingPat.Name = "radioSetCompleteExistingPat";
			this.radioSetCompleteExistingPat.Size = new System.Drawing.Size(94, 20);
			this.radioSetCompleteExistingPat.TabIndex = 0;
			this.radioSetCompleteExistingPat.TabStop = true;
			this.radioSetCompleteExistingPat.Text = "Set complete";
			this.radioSetCompleteExistingPat.UseVisualStyleBackColor = true;
			this.radioSetCompleteExistingPat.CheckedChanged += new System.EventHandler(this.RadioButton_CheckChanged);
			// 
			// groupBox1
			// 
			this.groupBox1.Controls.Add(this.label2);
			this.groupBox1.Controls.Add(this.textApptSetComplete);
			this.groupBox1.Controls.Add(this.label1);
			this.groupBox1.Controls.Add(this.textApptTimeArrived);
			this.groupBox1.Controls.Add(this.textApptTimeDismissed);
			this.groupBox1.Controls.Add(this.label4);
			this.groupBox1.Location = new System.Drawing.Point(212, 299);
			this.groupBox1.Name = "groupBox1";
			this.groupBox1.Size = new System.Drawing.Size(312, 108);
			this.groupBox1.TabIndex = 110;
			this.groupBox1.TabStop = false;
			this.groupBox1.Text = "Trigger Rules";
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(50, 79);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(238, 18);
			this.label2.TabIndex = 110;
			this.label2.Text = "minutes after patient dismissed.";
			this.label2.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// textApptSetComplete
			// 
			this.textApptSetComplete.Location = new System.Drawing.Point(8, 23);
			this.textApptSetComplete.MaxVal = 5000D;
			this.textApptSetComplete.MinVal = 5D;
			this.textApptSetComplete.Name = "textApptSetComplete";
			this.textApptSetComplete.Size = new System.Drawing.Size(36, 23);
			this.textApptSetComplete.TabIndex = 106;
			// 
			// label1
			// 
			this.label1.Location = new System.Drawing.Point(50, 52);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(238, 18);
			this.label1.TabIndex = 109;
			this.label1.Text = "minutes after patient arrived.\r\n";
			this.label1.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// textApptTimeArrived
			// 
			this.textApptTimeArrived.Location = new System.Drawing.Point(8, 50);
			this.textApptTimeArrived.MaxVal = 5000D;
			this.textApptTimeArrived.MinVal = 5D;
			this.textApptTimeArrived.Name = "textApptTimeArrived";
			this.textApptTimeArrived.Size = new System.Drawing.Size(36, 23);
			this.textApptTimeArrived.TabIndex = 107;
			// 
			// textApptTimeDismissed
			// 
			this.textApptTimeDismissed.Location = new System.Drawing.Point(8, 77);
			this.textApptTimeDismissed.MaxVal = 5000D;
			this.textApptTimeDismissed.MinVal = 5D;
			this.textApptTimeDismissed.Name = "textApptTimeDismissed";
			this.textApptTimeDismissed.Size = new System.Drawing.Size(36, 23);
			this.textApptTimeDismissed.TabIndex = 108;
			// 
			// label4
			// 
			this.label4.Location = new System.Drawing.Point(50, 25);
			this.label4.Name = "label4";
			this.label4.Size = new System.Drawing.Size(238, 18);
			this.label4.TabIndex = 97;
			this.label4.Text = "minutes after appointment completed.\r\n";
			this.label4.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// checkEnabled
			// 
			this.checkEnabled.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkEnabled.Location = new System.Drawing.Point(212, 8);
			this.checkEnabled.Name = "checkEnabled";
			this.checkEnabled.Size = new System.Drawing.Size(66, 20);
			this.checkEnabled.TabIndex = 106;
			this.checkEnabled.Text = "Enabled";
			// 
			// butSave
			// 
			this.butSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSave.Location = new System.Drawing.Point(548, 419);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 3;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			// 
			// checkShowCommlogsInChart
			// 
			this.checkShowCommlogsInChart.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowCommlogsInChart.Location = new System.Drawing.Point(212, 137);
			this.checkShowCommlogsInChart.Name = "checkShowCommlogsInChart";
			this.checkShowCommlogsInChart.Size = new System.Drawing.Size(227, 20);
			this.checkShowCommlogsInChart.TabIndex = 123;
			this.checkShowCommlogsInChart.Text = "Show commlogs in chart and account";
			// 
			// FormPodiumSetup
			// 
			this.ClientSize = new System.Drawing.Size(631, 451);
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.Controls.Add(this.checkShowCommlogsInChart);
			this.Controls.Add(this.labelApiSends);
			this.Controls.Add(this.labelAPITokenState);
			this.Controls.Add(this.comboClinic);
			this.Controls.Add(this.label9);
			this.Controls.Add(this.label8);
			this.Controls.Add(this.label7);
			this.Controls.Add(this.textLocationID);
			this.Controls.Add(this.textAPIToken);
			this.Controls.Add(this.textIntegrationName);
			this.Controls.Add(this.groupBox3);
			this.Controls.Add(this.groupBox2);
			this.Controls.Add(this.groupBox1);
			this.Controls.Add(this.checkEnabled);
			this.Controls.Add(this.butSave);
			this.Name = "FormPodiumSetup";
			this.Text = "Podium Setup";
			this.Load += new System.EventHandler(this.FormPodiumSetup_Load);
			this.Shown += new System.EventHandler(this.FormPodiumSetup_Shown);
			this.groupBox3.ResumeLayout(false);
			this.groupBox2.ResumeLayout(false);
			this.groupBox1.ResumeLayout(false);
			this.groupBox1.PerformLayout();
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private OpenPmsDental.UI.Button butSave;
		private OpenPmsDental.UI.CheckBox checkEnabled;
		private System.Windows.Forms.Label label4;
		private ValidDouble textApptTimeDismissed;
		private ValidDouble textApptTimeArrived;
		private System.Windows.Forms.Label label1;
		private ValidDouble textApptSetComplete;
		private System.Windows.Forms.Label label2;
		private OpenPmsDental.UI.GroupBox groupBox1;
		private System.Windows.Forms.RadioButton radioSetCompleteExistingPat;
		private System.Windows.Forms.RadioButton radioTimeArrivedExistingPat;
		private System.Windows.Forms.RadioButton radioTimeDismissedExistingPat;
		private OpenPmsDental.UI.GroupBox groupBox2;
		private System.Windows.Forms.RadioButton radioSetCompleteNewPat;
		private System.Windows.Forms.RadioButton radioTimeArrivedNewPat;
		private System.Windows.Forms.RadioButton radioTimeDismissedNewPat;
		private OpenPmsDental.UI.GroupBox groupBox3;
		private System.Windows.Forms.TextBox textIntegrationName;
		private System.Windows.Forms.TextBox textAPIToken;
		private System.Windows.Forms.TextBox textLocationID;
		private System.Windows.Forms.Label label7;
		private System.Windows.Forms.Label label8;
		private System.Windows.Forms.Label label9;
		private OpenPmsDental.UI.ComboBoxClinicPicker comboClinic;
		private System.Windows.Forms.Label labelApiSends;
		private System.Windows.Forms.Label labelAPITokenState;
		private OpenPmsDental.UI.CheckBox checkShowCommlogsInChart;
	}
}