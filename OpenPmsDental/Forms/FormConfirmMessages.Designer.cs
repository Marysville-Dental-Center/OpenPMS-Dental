namespace OpenPmsDental{
	partial class FormConfirmMessages {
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
			this.components = new System.ComponentModel.Container();
			this.timerFill = new System.Windows.Forms.Timer(this.components);
			this.labelSubject = new System.Windows.Forms.Label();
			this.textSubject = new System.Windows.Forms.TextBox();
			this.labelMessage = new System.Windows.Forms.Label();
			this.textMessage = new System.Windows.Forms.TextBox();
			this.labelFamily = new System.Windows.Forms.Label();
			this.textFamily = new System.Windows.Forms.TextBox();
			this.labelOnce = new System.Windows.Forms.Label();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.butSend = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// timerFill
			//
			this.timerFill.Interval = 300;
			this.timerFill.Tick += new System.EventHandler(this.timerFill_Tick);
			//
			// labelSubject
			//
			this.labelSubject.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left));
			this.labelSubject.Location = new System.Drawing.Point(8, 8);
			this.labelSubject.Name = "labelSubject";
			this.labelSubject.Size = new System.Drawing.Size(100, 23);
			this.labelSubject.TabIndex = 10;
			this.labelSubject.Text = "Subject";
			this.labelSubject.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textSubject
			//
			this.textSubject.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right));
			this.textSubject.Location = new System.Drawing.Point(112, 8);
			this.textSubject.Name = "textSubject";
			this.textSubject.Size = new System.Drawing.Size(664, 23);
			this.textSubject.TabIndex = 1;
			this.textSubject.AutoSize = false;
			//
			// labelMessage
			//
			this.labelMessage.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left));
			this.labelMessage.Location = new System.Drawing.Point(8, 39);
			this.labelMessage.Name = "labelMessage";
			this.labelMessage.Size = new System.Drawing.Size(100, 23);
			this.labelMessage.TabIndex = 11;
			this.labelMessage.Text = "Message";
			this.labelMessage.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textMessage
			//
			this.textMessage.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right));
			this.textMessage.Location = new System.Drawing.Point(112, 39);
			this.textMessage.Name = "textMessage";
			this.textMessage.Size = new System.Drawing.Size(664, 72);
			this.textMessage.TabIndex = 2;
			this.textMessage.AcceptsReturn = true;
			this.textMessage.Multiline = true;
			this.textMessage.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			//
			// labelFamily
			//
			this.labelFamily.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left));
			this.labelFamily.Location = new System.Drawing.Point(8, 119);
			this.labelFamily.Name = "labelFamily";
			this.labelFamily.Size = new System.Drawing.Size(100, 23);
			this.labelFamily.TabIndex = 12;
			this.labelFamily.Text = "For a family";
			this.labelFamily.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textFamily
			//
			this.textFamily.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right));
			this.textFamily.Location = new System.Drawing.Point(112, 119);
			this.textFamily.Name = "textFamily";
			this.textFamily.Size = new System.Drawing.Size(664, 72);
			this.textFamily.TabIndex = 3;
			this.textFamily.AcceptsReturn = true;
			this.textFamily.Multiline = true;
			this.textFamily.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			//
			// labelOnce
			//
			this.labelOnce.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right));
			this.labelOnce.Location = new System.Drawing.Point(112, 199);
			this.labelOnce.Name = "labelOnce";
			this.labelOnce.Size = new System.Drawing.Size(664, 23);
			this.labelOnce.TabIndex = 13;
			this.labelOnce.Text = "Changed here, the text is for this time only. The practice's own stays as it is in Setup.";
			this.labelOnce.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// gridMain
			//
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right));
			this.gridMain.Location = new System.Drawing.Point(8, 230);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(768, 278);
			this.gridMain.TabIndex = 4;
			this.gridMain.Title = "Messages";
			this.gridMain.TranslationName = "TableConfirmMessages";
			//
			// butSend
			//
			this.butSend.Anchor = ((System.Windows.Forms.AnchorStyles)(System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right));
			this.butSend.Location = new System.Drawing.Point(701, 520);
			this.butSend.Name = "butSend";
			this.butSend.Size = new System.Drawing.Size(75, 24);
			this.butSend.TabIndex = 5;
			this.butSend.Text = "&Send";
			this.butSend.Click += new System.EventHandler(this.butSend_Click);
			//
			// FormConfirmMessages
			//
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.ClientSize = new System.Drawing.Size(784, 552);
			this.Controls.Add(this.labelSubject);
			this.Controls.Add(this.textSubject);
			this.Controls.Add(this.labelMessage);
			this.Controls.Add(this.textMessage);
			this.Controls.Add(this.labelFamily);
			this.Controls.Add(this.textFamily);
			this.Controls.Add(this.labelOnce);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.butSend);
			this.Name = "FormConfirmMessages";
			this.Text = "Send Messages";
			this.Load += new System.EventHandler(this.FormConfirmMessages_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion
		private System.Windows.Forms.Timer timerFill;
		private System.Windows.Forms.Label labelSubject;
		private System.Windows.Forms.TextBox textSubject;
		private System.Windows.Forms.Label labelMessage;
		private System.Windows.Forms.TextBox textMessage;
		private System.Windows.Forms.Label labelFamily;
		private System.Windows.Forms.TextBox textFamily;
		private System.Windows.Forms.Label labelOnce;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.Button butSend;
	}
}
