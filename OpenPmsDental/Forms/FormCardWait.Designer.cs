namespace OpenPmsDental {
	partial class FormCardWait {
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
			this.labelStatus = new System.Windows.Forms.Label();
			this.labelWhat = new System.Windows.Forms.Label();
			this.groupIfApproved = new OpenPmsDental.UI.GroupBox();
			this.radioKeep = new System.Windows.Forms.RadioButton();
			this.radioVoid = new System.Windows.Forms.RadioButton();
			this.butStop = new OpenPmsDental.UI.Button();
			this.groupIfApproved.SuspendLayout();
			this.SuspendLayout();
			//
			// labelStatus
			//
			this.labelStatus.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.labelStatus.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.labelStatus.Location = new System.Drawing.Point(8, 8);
			this.labelStatus.Name = "labelStatus";
			this.labelStatus.Size = new System.Drawing.Size(424, 24);
			this.labelStatus.TabIndex = 0;
			this.labelStatus.Text = "The server asks the card company...";
			this.labelStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelWhat
			//
			this.labelWhat.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.labelWhat.Location = new System.Drawing.Point(8, 36);
			this.labelWhat.Name = "labelWhat";
			this.labelWhat.Size = new System.Drawing.Size(424, 20);
			this.labelWhat.TabIndex = 1;
			this.labelWhat.Text = "Amount, company";
			this.labelWhat.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// groupIfApproved
			//
			this.groupIfApproved.Controls.Add(this.radioKeep);
			this.groupIfApproved.Controls.Add(this.radioVoid);
			this.groupIfApproved.Location = new System.Drawing.Point(8, 64);
			this.groupIfApproved.Name = "groupIfApproved";
			this.groupIfApproved.Size = new System.Drawing.Size(424, 72);
			this.groupIfApproved.TabIndex = 2;
			this.groupIfApproved.Text = "If you stop waiting and it is still approved";
			//
			// radioKeep
			//
			this.radioKeep.Checked = true;
			this.radioKeep.Location = new System.Drawing.Point(8, 20);
			this.radioKeep.Name = "radioKeep";
			this.radioKeep.Size = new System.Drawing.Size(400, 20);
			this.radioKeep.TabIndex = 0;
			this.radioKeep.TabStop = true;
			this.radioKeep.Text = "Enter the payment, and tell us with an alert";
			this.radioKeep.UseVisualStyleBackColor = true;
			//
			// radioVoid
			//
			this.radioVoid.Location = new System.Drawing.Point(8, 44);
			this.radioVoid.Name = "radioVoid";
			this.radioVoid.Size = new System.Drawing.Size(400, 20);
			this.radioVoid.TabIndex = 1;
			this.radioVoid.Text = "Void it, and tell us with an alert";
			this.radioVoid.UseVisualStyleBackColor = true;
			//
			// butStop
			//
			this.butStop.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right);
			this.butStop.Location = new System.Drawing.Point(332, 148);
			this.butStop.Name = "butStop";
			this.butStop.Size = new System.Drawing.Size(100, 24);
			this.butStop.TabIndex = 3;
			this.butStop.Text = "Stop waiting";
			this.butStop.Click += new System.EventHandler(this.butStop_Click);
			//
			// FormCardWait
			//
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.ClientSize = new System.Drawing.Size(440, 180);
			this.Controls.Add(this.butStop);
			this.Controls.Add(this.groupIfApproved);
			this.Controls.Add(this.labelWhat);
			this.Controls.Add(this.labelStatus);
			this.Name = "FormCardWait";
			this.Text = "Card";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormCardWait_FormClosing);
			this.Load += new System.EventHandler(this.FormCardWait_Load);
			this.groupIfApproved.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label labelStatus;
		private System.Windows.Forms.Label labelWhat;
		private OpenPmsDental.UI.GroupBox groupIfApproved;
		private System.Windows.Forms.RadioButton radioKeep;
		private System.Windows.Forms.RadioButton radioVoid;
		private OpenPmsDental.UI.Button butStop;
	}
}
