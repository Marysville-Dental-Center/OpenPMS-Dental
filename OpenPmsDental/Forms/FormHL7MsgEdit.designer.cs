namespace OpenPmsDental{
	partial class FormHL7MsgEdit {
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
			this.butOK = new OpenPmsDental.UI.Button();
			this.labelPatient = new System.Windows.Forms.Label();
			this.textMsgTxt = new System.Windows.Forms.TextBox();
			this.labelMsgTxt = new System.Windows.Forms.Label();
			this.labelHL7Status = new System.Windows.Forms.Label();
			this.textPatient = new System.Windows.Forms.TextBox();
			this.textAptNum = new System.Windows.Forms.TextBox();
			this.labelAptNum = new System.Windows.Forms.Label();
			this.textNote = new System.Windows.Forms.TextBox();
			this.labelNote = new System.Windows.Forms.Label();
			this.textDateTStamp = new OpenPmsDental.ValidDate();
			this.labelDateTStamp = new System.Windows.Forms.Label();
			this.textHL7Status = new System.Windows.Forms.TextBox();
			this.labelHL7MsgNum = new System.Windows.Forms.Label();
			this.textHL7MsgNum = new System.Windows.Forms.TextBox();
			this.butRetry = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			// 
			// butOK
			// 
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Location = new System.Drawing.Point(801,509);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(75,24);
			this.butOK.TabIndex = 3;
			this.butOK.Text = "&Save";
			this.butOK.Click += new System.EventHandler(this.butSave_Click);
			// 
			// butRetry
			// 
			this.butRetry.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butRetry.Location = new System.Drawing.Point(8,509);
			this.butRetry.Name = "butRetry";
			this.butRetry.Size = new System.Drawing.Size(100,24);
			this.butRetry.TabIndex = 4;
			this.butRetry.Text = "Process Again";
			this.butRetry.Visible = false;
			this.butRetry.Click += new System.EventHandler(this.butRetry_Click);
			// 
			// labelPatient
			// 
			this.labelPatient.Location = new System.Drawing.Point(78,62);
			this.labelPatient.Name = "labelPatient";
			this.labelPatient.Size = new System.Drawing.Size(48,23);
			this.labelPatient.TabIndex = 8;
			this.labelPatient.Text = "Patient";
			this.labelPatient.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textMsgTxt
			// 
			this.textMsgTxt.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textMsgTxt.Location = new System.Drawing.Point(132,143);
			this.textMsgTxt.Multiline = true;
			this.textMsgTxt.Name = "textMsgTxt";
			this.textMsgTxt.ReadOnly = true;
			this.textMsgTxt.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textMsgTxt.Size = new System.Drawing.Size(736,354);
			this.textMsgTxt.TabIndex = 15;
			// 
			// labelMsgTxt
			// 
			this.labelMsgTxt.Location = new System.Drawing.Point(42,143);
			this.labelMsgTxt.Name = "labelMsgTxt";
			this.labelMsgTxt.Size = new System.Drawing.Size(84,23);
			this.labelMsgTxt.TabIndex = 9;
			this.labelMsgTxt.Text = "Message Text";
			this.labelMsgTxt.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelHL7Status
			// 
			this.labelHL7Status.Location = new System.Drawing.Point(58,89);
			this.labelHL7Status.Name = "labelHL7Status";
			this.labelHL7Status.Size = new System.Drawing.Size(68,23);
			this.labelHL7Status.TabIndex = 10;
			this.labelHL7Status.Text = "HL7 Status";
			this.labelHL7Status.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textPatient
			// 
			this.textPatient.AutoSize = false;
			this.textPatient.Location = new System.Drawing.Point(132,62);
			this.textPatient.Name = "textPatient";
			this.textPatient.ReadOnly = true;
			this.textPatient.Size = new System.Drawing.Size(156,23);
			this.textPatient.TabIndex = 41;
			// 
			// textAptNum
			// 
			this.textAptNum.AutoSize = false;
			this.textAptNum.Location = new System.Drawing.Point(132,116);
			this.textAptNum.Name = "textAptNum";
			this.textAptNum.ReadOnly = true;
			this.textAptNum.Size = new System.Drawing.Size(72,23);
			this.textAptNum.TabIndex = 44;
			// 
			// labelAptNum
			// 
			this.labelAptNum.Location = new System.Drawing.Point(66,116);
			this.labelAptNum.Name = "labelAptNum";
			this.labelAptNum.Size = new System.Drawing.Size(60,23);
			this.labelAptNum.TabIndex = 43;
			this.labelAptNum.Text = "AptNum";
			this.labelAptNum.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textNote
			// 
			this.textNote.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textNote.Location = new System.Drawing.Point(402,8);
			this.textNote.Multiline = true;
			this.textNote.Name = "textNote";
			this.textNote.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textNote.Size = new System.Drawing.Size(466,108);
			this.textNote.TabIndex = 46;
			// 
			// labelNote
			// 
			this.labelNote.Location = new System.Drawing.Point(356,8);
			this.labelNote.Name = "labelNote";
			this.labelNote.Size = new System.Drawing.Size(40,23);
			this.labelNote.TabIndex = 45;
			this.labelNote.Text = "Note";
			this.labelNote.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textDateTStamp
			// 
			this.textDateTStamp.AutoSize = false;
			this.textDateTStamp.Location = new System.Drawing.Point(132,35);
			this.textDateTStamp.Name = "textDateTStamp";
			this.textDateTStamp.ReadOnly = true;
			this.textDateTStamp.Size = new System.Drawing.Size(156,23);
			this.textDateTStamp.TabIndex = 48;
			// 
			// labelDateTStamp
			// 
			this.labelDateTStamp.Location = new System.Drawing.Point(26,35);
			this.labelDateTStamp.Name = "labelDateTStamp";
			this.labelDateTStamp.Size = new System.Drawing.Size(100,23);
			this.labelDateTStamp.TabIndex = 47;
			this.labelDateTStamp.Text = "DateTime Stamp";
			this.labelDateTStamp.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textHL7Status
			// 
			this.textHL7Status.AutoSize = false;
			this.textHL7Status.Location = new System.Drawing.Point(132,89);
			this.textHL7Status.Name = "textHL7Status";
			this.textHL7Status.ReadOnly = true;
			this.textHL7Status.Size = new System.Drawing.Size(100,23);
			this.textHL7Status.TabIndex = 49;
			// 
			// labelHL7MsgNum
			// 
			this.labelHL7MsgNum.Location = new System.Drawing.Point(42,8);
			this.labelHL7MsgNum.Name = "labelHL7MsgNum";
			this.labelHL7MsgNum.Size = new System.Drawing.Size(84,23);
			this.labelHL7MsgNum.TabIndex = 50;
			this.labelHL7MsgNum.Text = "HL7MsgNum";
			this.labelHL7MsgNum.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textHL7MsgNum
			// 
			this.textHL7MsgNum.AutoSize = false;
			this.textHL7MsgNum.Location = new System.Drawing.Point(132,8);
			this.textHL7MsgNum.Name = "textHL7MsgNum";
			this.textHL7MsgNum.ReadOnly = true;
			this.textHL7MsgNum.Size = new System.Drawing.Size(72,23);
			this.textHL7MsgNum.TabIndex = 51;
			// 
			// FormHL7MsgEdit
			// 
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Inherit;
			this.ClientSize = new System.Drawing.Size(884,541);
			this.Controls.Add(this.butRetry);
			this.Controls.Add(this.butOK);
			this.Controls.Add(this.textHL7MsgNum);
			this.Controls.Add(this.labelHL7MsgNum);
			this.Controls.Add(this.textHL7Status);
			this.Controls.Add(this.textDateTStamp);
			this.Controls.Add(this.labelDateTStamp);
			this.Controls.Add(this.textNote);
			this.Controls.Add(this.labelNote);
			this.Controls.Add(this.textAptNum);
			this.Controls.Add(this.labelAptNum);
			this.Controls.Add(this.textPatient);
			this.Controls.Add(this.labelPatient);
			this.Controls.Add(this.textMsgTxt);
			this.Controls.Add(this.labelMsgTxt);
			this.Controls.Add(this.labelHL7Status);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormHL7MsgEdit";
			this.ShowInTaskbar = false;
			this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
			this.Text = "HL7 Message Edit";
			this.Load += new System.EventHandler(this.FormHL7DefSegmentEdit_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}
		#endregion

		private OpenPmsDental.UI.Button butRetry;
		private OpenPmsDental.UI.Button butOK;
		private System.Windows.Forms.Label labelPatient;
		private System.Windows.Forms.TextBox textMsgTxt;
		private System.Windows.Forms.Label labelMsgTxt;
		private System.Windows.Forms.Label labelHL7Status;
		private System.Windows.Forms.TextBox textPatient;
		private System.Windows.Forms.TextBox textAptNum;
		private System.Windows.Forms.Label labelAptNum;
		private System.Windows.Forms.TextBox textNote;
		private System.Windows.Forms.Label labelNote;
		private ValidDate textDateTStamp;
		private System.Windows.Forms.Label labelDateTStamp;
		private System.Windows.Forms.TextBox textHL7Status;
		private System.Windows.Forms.Label labelHL7MsgNum;
		private System.Windows.Forms.TextBox textHL7MsgNum;
	}
}
