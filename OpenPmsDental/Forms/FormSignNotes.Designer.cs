namespace OpenPmsDental {
	partial class FormSignNotes {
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
			this.labelSignAs = new System.Windows.Forms.Label();
			this.butChangeUser = new OpenPmsDental.UI.Button();
			this.gridNotes = new OpenPmsDental.UI.GridOD();
			this.labelSignature = new System.Windows.Forms.Label();
			this.signatureBoxWrapper = new OpenPmsDental.UI.SignatureBoxWrapper();
			this.butSign = new OpenPmsDental.UI.Button();
			this.butCancel = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// labelSignAs
			//
			this.labelSignAs.Location = new System.Drawing.Point(8, 8);
			this.labelSignAs.Name = "labelSignAs";
			this.labelSignAs.Size = new System.Drawing.Size(420, 24);
			this.labelSignAs.TabIndex = 0;
			this.labelSignAs.Text = "Sign 1 note as:";
			this.labelSignAs.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butChangeUser
			//
			this.butChangeUser.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butChangeUser.Location = new System.Drawing.Point(476, 8);
			this.butChangeUser.Name = "butChangeUser";
			this.butChangeUser.Size = new System.Drawing.Size(100, 24);
			this.butChangeUser.TabIndex = 1;
			this.butChangeUser.Text = "Change User...";
			this.butChangeUser.Click += new System.EventHandler(this.butChangeUser_Click);
			//
			// gridNotes
			//
			this.gridNotes.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridNotes.Location = new System.Drawing.Point(8, 40);
			this.gridNotes.Name = "gridNotes";
			this.gridNotes.SelectionMode = OpenPmsDental.UI.GridSelectionMode.None;
			this.gridNotes.Size = new System.Drawing.Size(568, 160);
			this.gridNotes.TabIndex = 2;
			this.gridNotes.Title = "Notes to Sign";
			this.gridNotes.TranslationName = "TableSignNotes";
			//
			// labelSignature
			//
			this.labelSignature.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.labelSignature.Location = new System.Drawing.Point(8, 208);
			this.labelSignature.Name = "labelSignature";
			this.labelSignature.Size = new System.Drawing.Size(92, 24);
			this.labelSignature.TabIndex = 3;
			this.labelSignature.Text = "Signature";
			this.labelSignature.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// signatureBoxWrapper
			//
			this.signatureBoxWrapper.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.signatureBoxWrapper.Location = new System.Drawing.Point(106, 208);
			this.signatureBoxWrapper.Name = "signatureBoxWrapper";
			this.signatureBoxWrapper.Size = new System.Drawing.Size(386, 81);
			this.signatureBoxWrapper.TabIndex = 4;
			this.signatureBoxWrapper.UserSig = null;
			//
			// butSign
			//
			this.butSign.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSign.Location = new System.Drawing.Point(418, 301);
			this.butSign.Name = "butSign";
			this.butSign.Size = new System.Drawing.Size(75, 24);
			this.butSign.TabIndex = 6;
			this.butSign.Text = "&Sign";
			this.butSign.Click += new System.EventHandler(this.butSign_Click);
			//
			// butCancel
			//
			this.butCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butCancel.Location = new System.Drawing.Point(501, 301);
			this.butCancel.Name = "butCancel";
			this.butCancel.Size = new System.Drawing.Size(75, 24);
			this.butCancel.TabIndex = 7;
			this.butCancel.Text = "&Cancel";
			this.butCancel.Click += new System.EventHandler(this.butCancel_Click);
			//
			// FormSignNotes
			//
			this.ClientSize = new System.Drawing.Size(584, 333);
			this.Controls.Add(this.butCancel);
			this.Controls.Add(this.butSign);
			this.Controls.Add(this.signatureBoxWrapper);
			this.Controls.Add(this.labelSignature);
			this.Controls.Add(this.gridNotes);
			this.Controls.Add(this.butChangeUser);
			this.Controls.Add(this.labelSignAs);
			this.Name = "FormSignNotes";
			this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
			this.Text = "Sign Note";
			this.Load += new System.EventHandler(this.FormSignNotes_Load);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label labelSignAs;
		private UI.Button butChangeUser;
		private UI.GridOD gridNotes;
		private System.Windows.Forms.Label labelSignature;
		private UI.SignatureBoxWrapper signatureBoxWrapper;
		private UI.Button butSign;
		private UI.Button butCancel;
	}
}
