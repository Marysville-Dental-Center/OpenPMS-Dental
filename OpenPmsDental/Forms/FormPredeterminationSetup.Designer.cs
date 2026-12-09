namespace OpenPmsDental {
	partial class FormPredeterminationSetup {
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
			this.labelExplain = new System.Windows.Forms.Label();
			this.labelCodes = new System.Windows.Forms.Label();
			this.textCodes = new System.Windows.Forms.TextBox();
			this.butCodes = new OpenPmsDental.UI.Button();
			this.labelQuiet = new System.Windows.Forms.Label();
			this.textQuiet = new OpenPmsDental.ValidNum();
			this.labelQuietUnit = new System.Windows.Forms.Label();
			this.groupFollowUp = new OpenPmsDental.UI.GroupBox();
			this.labelTolerance = new System.Windows.Forms.Label();
			this.textTolerance = new OpenPmsDental.ValidDouble();
			this.labelDaysBefore = new System.Windows.Forms.Label();
			this.textDaysBefore = new OpenPmsDental.ValidNum();
			this.labelDaysToAnswer = new System.Windows.Forms.Label();
			this.textDaysToAnswer = new OpenPmsDental.ValidNum();
			this.labelAnswersMeasured = new System.Windows.Forms.Label();
			this.textAnswersMeasured = new OpenPmsDental.ValidNum();
			this.labelAnswersNeeded = new System.Windows.Forms.Label();
			this.textAnswersNeeded = new OpenPmsDental.ValidNum();
			this.labelTaskList = new System.Windows.Forms.Label();
			this.comboTaskList = new OpenPmsDental.UI.ComboBox();
			this.labelFollowUpStatus = new System.Windows.Forms.Label();
			this.butSave = new OpenPmsDental.UI.Button();
			this.butCancel = new OpenPmsDental.UI.Button();
			this.groupFollowUp.SuspendLayout();
			this.SuspendLayout();
			//
			// labelExplain
			//
			this.labelExplain.Location = new System.Drawing.Point(8, 8);
			this.labelExplain.Name = "labelExplain";
			this.labelExplain.Size = new System.Drawing.Size(512, 48);
			this.labelExplain.TabIndex = 0;
			this.labelExplain.Text = "The Treatment Plan module\'s Predet column marks these codes with ?, as it does the codes the patient\'s carrier lists. Once the provider has left a patient\'s decisions alone for the quiet time, Open PMS makes and sends the predeterminations.";
			//
			// labelCodes
			//
			this.labelCodes.Location = new System.Drawing.Point(8, 64);
			this.labelCodes.Name = "labelCodes";
			this.labelCodes.Size = new System.Drawing.Size(226, 23);
			this.labelCodes.TabIndex = 1;
			this.labelCodes.Text = "Candidate procedure codes";
			this.labelCodes.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textCodes
			//
			this.textCodes.Location = new System.Drawing.Point(240, 64);
			this.textCodes.Name = "textCodes";
			this.textCodes.Size = new System.Drawing.Size(246, 23);
			this.textCodes.TabIndex = 2;
			//
			// butCodes
			//
			this.butCodes.Location = new System.Drawing.Point(492, 64);
			this.butCodes.Name = "butCodes";
			this.butCodes.Size = new System.Drawing.Size(28, 23);
			this.butCodes.TabIndex = 3;
			this.butCodes.Text = "...";
			this.butCodes.Click += new System.EventHandler(this.butCodes_Click);
			//
			// labelQuiet
			//
			this.labelQuiet.Location = new System.Drawing.Point(8, 91);
			this.labelQuiet.Name = "labelQuiet";
			this.labelQuiet.Size = new System.Drawing.Size(226, 23);
			this.labelQuiet.TabIndex = 4;
			this.labelQuiet.Text = "Quiet time before sending";
			this.labelQuiet.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textQuiet
			//
			this.textQuiet.Location = new System.Drawing.Point(240, 91);
			this.textQuiet.MaxVal = 240;
			this.textQuiet.MinVal = 1;
			this.textQuiet.Name = "textQuiet";
			this.textQuiet.Size = new System.Drawing.Size(60, 23);
			this.textQuiet.TabIndex = 5;
			//
			// labelQuietUnit
			//
			this.labelQuietUnit.Location = new System.Drawing.Point(306, 91);
			this.labelQuietUnit.Name = "labelQuietUnit";
			this.labelQuietUnit.Size = new System.Drawing.Size(214, 23);
			this.labelQuietUnit.TabIndex = 6;
			this.labelQuietUnit.Text = "minutes (1 to 240)";
			this.labelQuietUnit.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// groupFollowUp
			//
			this.groupFollowUp.Controls.Add(this.labelTolerance);
			this.groupFollowUp.Controls.Add(this.textTolerance);
			this.groupFollowUp.Controls.Add(this.labelDaysBefore);
			this.groupFollowUp.Controls.Add(this.textDaysBefore);
			this.groupFollowUp.Controls.Add(this.labelDaysToAnswer);
			this.groupFollowUp.Controls.Add(this.textDaysToAnswer);
			this.groupFollowUp.Controls.Add(this.labelAnswersMeasured);
			this.groupFollowUp.Controls.Add(this.textAnswersMeasured);
			this.groupFollowUp.Controls.Add(this.labelAnswersNeeded);
			this.groupFollowUp.Controls.Add(this.textAnswersNeeded);
			this.groupFollowUp.Controls.Add(this.labelTaskList);
			this.groupFollowUp.Controls.Add(this.comboTaskList);
			this.groupFollowUp.Controls.Add(this.labelFollowUpStatus);
			this.groupFollowUp.Location = new System.Drawing.Point(8, 126);
			this.groupFollowUp.Name = "groupFollowUp";
			this.groupFollowUp.Size = new System.Drawing.Size(512, 232);
			this.groupFollowUp.TabIndex = 7;
			this.groupFollowUp.Text = "Follow-up, kept by the OpenPMS API";
			//
			// labelTolerance
			//
			this.labelTolerance.Location = new System.Drawing.Point(8, 26);
			this.labelTolerance.Name = "labelTolerance";
			this.labelTolerance.Size = new System.Drawing.Size(218, 23);
			this.labelTolerance.TabIndex = 0;
			this.labelTolerance.Text = "Portion rise that files a task";
			this.labelTolerance.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textTolerance
			//
			this.textTolerance.Location = new System.Drawing.Point(232, 26);
			this.textTolerance.MaxVal = 1000000D;
			this.textTolerance.MinVal = 0D;
			this.textTolerance.Name = "textTolerance";
			this.textTolerance.Size = new System.Drawing.Size(80, 23);
			this.textTolerance.TabIndex = 1;
			//
			// labelDaysBefore
			//
			this.labelDaysBefore.Location = new System.Drawing.Point(8, 53);
			this.labelDaysBefore.Name = "labelDaysBefore";
			this.labelDaysBefore.Size = new System.Drawing.Size(218, 23);
			this.labelDaysBefore.TabIndex = 2;
			this.labelDaysBefore.Text = "No answer: task, work days before";
			this.labelDaysBefore.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textDaysBefore
			//
			this.textDaysBefore.Location = new System.Drawing.Point(232, 53);
			this.textDaysBefore.MaxVal = 30;
			this.textDaysBefore.MinVal = 0;
			this.textDaysBefore.Name = "textDaysBefore";
			this.textDaysBefore.Size = new System.Drawing.Size(60, 23);
			this.textDaysBefore.TabIndex = 3;
			//
			// labelDaysToAnswer
			//
			this.labelDaysToAnswer.Location = new System.Drawing.Point(8, 80);
			this.labelDaysToAnswer.Name = "labelDaysToAnswer";
			this.labelDaysToAnswer.Size = new System.Drawing.Size(218, 23);
			this.labelDaysToAnswer.TabIndex = 4;
			this.labelDaysToAnswer.Text = "Days to answer, until measured";
			this.labelDaysToAnswer.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textDaysToAnswer
			//
			this.textDaysToAnswer.Location = new System.Drawing.Point(232, 80);
			this.textDaysToAnswer.MaxVal = 90;
			this.textDaysToAnswer.MinVal = 1;
			this.textDaysToAnswer.Name = "textDaysToAnswer";
			this.textDaysToAnswer.Size = new System.Drawing.Size(60, 23);
			this.textDaysToAnswer.TabIndex = 5;
			//
			// labelAnswersMeasured
			//
			this.labelAnswersMeasured.Location = new System.Drawing.Point(8, 107);
			this.labelAnswersMeasured.Name = "labelAnswersMeasured";
			this.labelAnswersMeasured.Size = new System.Drawing.Size(218, 23);
			this.labelAnswersMeasured.TabIndex = 6;
			this.labelAnswersMeasured.Text = "Answers measured per payer";
			this.labelAnswersMeasured.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textAnswersMeasured
			//
			this.textAnswersMeasured.Location = new System.Drawing.Point(232, 107);
			this.textAnswersMeasured.MaxVal = 200;
			this.textAnswersMeasured.MinVal = 1;
			this.textAnswersMeasured.Name = "textAnswersMeasured";
			this.textAnswersMeasured.Size = new System.Drawing.Size(60, 23);
			this.textAnswersMeasured.TabIndex = 7;
			//
			// labelAnswersNeeded
			//
			this.labelAnswersNeeded.Location = new System.Drawing.Point(8, 134);
			this.labelAnswersNeeded.Name = "labelAnswersNeeded";
			this.labelAnswersNeeded.Size = new System.Drawing.Size(218, 23);
			this.labelAnswersNeeded.TabIndex = 8;
			this.labelAnswersNeeded.Text = "Answers needed to measure";
			this.labelAnswersNeeded.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textAnswersNeeded
			//
			this.textAnswersNeeded.Location = new System.Drawing.Point(232, 134);
			this.textAnswersNeeded.MaxVal = 200;
			this.textAnswersNeeded.MinVal = 1;
			this.textAnswersNeeded.Name = "textAnswersNeeded";
			this.textAnswersNeeded.Size = new System.Drawing.Size(60, 23);
			this.textAnswersNeeded.TabIndex = 9;
			//
			// labelTaskList
			//
			this.labelTaskList.Location = new System.Drawing.Point(8, 161);
			this.labelTaskList.Name = "labelTaskList";
			this.labelTaskList.Size = new System.Drawing.Size(218, 23);
			this.labelTaskList.TabIndex = 10;
			this.labelTaskList.Text = "Task list";
			this.labelTaskList.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboTaskList
			//
			this.comboTaskList.Location = new System.Drawing.Point(232, 161);
			this.comboTaskList.Name = "comboTaskList";
			this.comboTaskList.Size = new System.Drawing.Size(272, 23);
			this.comboTaskList.TabIndex = 11;
			//
			// labelFollowUpStatus
			//
			this.labelFollowUpStatus.Location = new System.Drawing.Point(8, 192);
			this.labelFollowUpStatus.Name = "labelFollowUpStatus";
			this.labelFollowUpStatus.Size = new System.Drawing.Size(496, 32);
			this.labelFollowUpStatus.TabIndex = 12;
			this.labelFollowUpStatus.Text = "Reading the OpenPMS API\'s settings...";
			//
			// butSave
			//
			this.butSave.Location = new System.Drawing.Point(364, 370);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 8;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			//
			// butCancel
			//
			this.butCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
			this.butCancel.Location = new System.Drawing.Point(445, 370);
			this.butCancel.Name = "butCancel";
			this.butCancel.Size = new System.Drawing.Size(75, 24);
			this.butCancel.TabIndex = 9;
			this.butCancel.Text = "&Cancel";
			//
			// FormPredeterminationSetup
			//
			this.CancelButton = this.butCancel;
			this.ClientSize = new System.Drawing.Size(528, 402);
			this.Controls.Add(this.butCancel);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.groupFollowUp);
			this.Controls.Add(this.labelQuietUnit);
			this.Controls.Add(this.textQuiet);
			this.Controls.Add(this.labelQuiet);
			this.Controls.Add(this.butCodes);
			this.Controls.Add(this.textCodes);
			this.Controls.Add(this.labelCodes);
			this.Controls.Add(this.labelExplain);
			this.Name = "FormPredeterminationSetup";
			this.Text = "Predeterminations";
			this.Load += new System.EventHandler(this.FormPredeterminationSetup_Load);
			this.groupFollowUp.ResumeLayout(false);
			this.groupFollowUp.PerformLayout();
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.Label labelExplain;
		private System.Windows.Forms.Label labelCodes;
		private System.Windows.Forms.TextBox textCodes;
		private OpenPmsDental.UI.Button butCodes;
		private System.Windows.Forms.Label labelQuiet;
		private OpenPmsDental.ValidNum textQuiet;
		private System.Windows.Forms.Label labelQuietUnit;
		private OpenPmsDental.UI.GroupBox groupFollowUp;
		private System.Windows.Forms.Label labelTolerance;
		private OpenPmsDental.ValidDouble textTolerance;
		private System.Windows.Forms.Label labelDaysBefore;
		private OpenPmsDental.ValidNum textDaysBefore;
		private System.Windows.Forms.Label labelDaysToAnswer;
		private OpenPmsDental.ValidNum textDaysToAnswer;
		private System.Windows.Forms.Label labelAnswersMeasured;
		private OpenPmsDental.ValidNum textAnswersMeasured;
		private System.Windows.Forms.Label labelAnswersNeeded;
		private OpenPmsDental.ValidNum textAnswersNeeded;
		private System.Windows.Forms.Label labelTaskList;
		private OpenPmsDental.UI.ComboBox comboTaskList;
		private System.Windows.Forms.Label labelFollowUpStatus;
		private OpenPmsDental.UI.Button butSave;
		private OpenPmsDental.UI.Button butCancel;
	}
}
