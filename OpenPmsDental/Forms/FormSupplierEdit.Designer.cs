namespace OpenPmsDental{
	partial class FormSupplierEdit {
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
			this.label1 = new System.Windows.Forms.Label();
			this.textName = new System.Windows.Forms.TextBox();
			this.textPhone = new OpenPmsDental.ValidPhone();
			this.label2 = new System.Windows.Forms.Label();
			this.textCustomerId = new System.Windows.Forms.TextBox();
			this.label3 = new System.Windows.Forms.Label();
			this.textWebsite = new System.Windows.Forms.TextBox();
			this.label4 = new System.Windows.Forms.Label();
			this.textUserName = new System.Windows.Forms.TextBox();
			this.label5 = new System.Windows.Forms.Label();
			this.textPassword = new System.Windows.Forms.TextBox();
			this.butShowPassword = new OpenPmsDental.UI.Button();
			this.label6 = new System.Windows.Forms.Label();
			this.textNote = new System.Windows.Forms.TextBox();
			this.label7 = new System.Windows.Forms.Label();
			this.butDelete = new OpenPmsDental.UI.Button();
			this.butSave = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			// 
			// label1
			// 
			this.label1.Location = new System.Drawing.Point(86, 8);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(44, 23);
			this.label1.TabIndex = 4;
			this.label1.Text = "Name";
			this.label1.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textName
			// 
			this.textName.Location = new System.Drawing.Point(136, 8);
			this.textName.Name = "textName";
			this.textName.Size = new System.Drawing.Size(401, 20);
			this.textName.TabIndex = 0;
			// 
			// textPhone
			// 
			this.textPhone.Location = new System.Drawing.Point(136, 35);
			this.textPhone.Name = "textPhone";
			this.textPhone.Size = new System.Drawing.Size(144, 20);
			this.textPhone.TabIndex = 1;
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(82, 35);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(48, 23);
			this.label2.TabIndex = 8;
			this.label2.Text = "Phone";
			this.label2.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textCustomerId
			// 
			this.textCustomerId.Location = new System.Drawing.Point(136, 62);
			this.textCustomerId.Name = "textCustomerId";
			this.textCustomerId.Size = new System.Drawing.Size(144, 20);
			this.textCustomerId.TabIndex = 2;
			// 
			// label3
			// 
			this.label3.Location = new System.Drawing.Point(54, 62);
			this.label3.Name = "label3";
			this.label3.Size = new System.Drawing.Size(76, 23);
			this.label3.TabIndex = 10;
			this.label3.Text = "Customer Id";
			this.label3.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textWebsite
			// 
			this.textWebsite.Location = new System.Drawing.Point(136, 89);
			this.textWebsite.Name = "textWebsite";
			this.textWebsite.Size = new System.Drawing.Size(401, 20);
			this.textWebsite.TabIndex = 3;
			// 
			// label4
			// 
			this.label4.Location = new System.Drawing.Point(74, 89);
			this.label4.Name = "label4";
			this.label4.Size = new System.Drawing.Size(56, 23);
			this.label4.TabIndex = 12;
			this.label4.Text = "Website";
			this.label4.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textUserName
			// 
			this.textUserName.Location = new System.Drawing.Point(136, 116);
			this.textUserName.Name = "textUserName";
			this.textUserName.Size = new System.Drawing.Size(144, 20);
			this.textUserName.TabIndex = 4;
			// 
			// label5
			// 
			this.label5.Location = new System.Drawing.Point(58, 116);
			this.label5.Name = "label5";
			this.label5.Size = new System.Drawing.Size(72, 23);
			this.label5.TabIndex = 14;
			this.label5.Text = "User Name";
			this.label5.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textPassword
			// 
			this.textPassword.Location = new System.Drawing.Point(136, 143);
			this.textPassword.Name = "textPassword";
			this.textPassword.Size = new System.Drawing.Size(144, 20);
			this.textPassword.TabIndex = 5;
			this.textPassword.UseSystemPasswordChar = true;
			// 
			// butShowPassword
			// 
			this.butShowPassword.Location = new System.Drawing.Point(286, 143);
			this.butShowPassword.Name = "butShowPassword";
			this.butShowPassword.Size = new System.Drawing.Size(48, 20);
			this.butShowPassword.TabIndex = 6;
			this.butShowPassword.Text = "Show";
			this.butShowPassword.Click += new System.EventHandler(this.butShowPassword_Click);
			// 
			// label6
			// 
			this.label6.Location = new System.Drawing.Point(66, 143);
			this.label6.Name = "label6";
			this.label6.Size = new System.Drawing.Size(64, 23);
			this.label6.TabIndex = 16;
			this.label6.Text = "Password";
			this.label6.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textNote
			// 
			this.textNote.Location = new System.Drawing.Point(136, 170);
			this.textNote.Multiline = true;
			this.textNote.Name = "textNote";
			this.textNote.Size = new System.Drawing.Size(401, 60);
			this.textNote.TabIndex = 7;
			// 
			// label7
			// 
			this.label7.Location = new System.Drawing.Point(90, 170);
			this.label7.Name = "label7";
			this.label7.Size = new System.Drawing.Size(40, 23);
			this.label7.TabIndex = 18;
			this.label7.Text = "Note";
			this.label7.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// butDelete
			// 
			this.butDelete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butDelete.Icon = OpenPmsDental.UI.EnumIcons.DeleteX;
			this.butDelete.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butDelete.Location = new System.Drawing.Point(8, 268);
			this.butDelete.Name = "butDelete";
			this.butDelete.Size = new System.Drawing.Size(81, 26);
			this.butDelete.TabIndex = 8;
			this.butDelete.Text = "Delete";
			this.butDelete.Click += new System.EventHandler(this.butDelete_Click);
			// 
			// butSave
			// 
			this.butSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSave.Location = new System.Drawing.Point(501, 268);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 26);
			this.butSave.TabIndex = 9;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			// 
			// FormSupplierEdit
			// 
			this.ClientSize = new System.Drawing.Size(584, 302);
			this.Controls.Add(this.textNote);
			this.Controls.Add(this.label7);
			this.Controls.Add(this.butShowPassword);
			this.Controls.Add(this.textPassword);
			this.Controls.Add(this.label6);
			this.Controls.Add(this.textUserName);
			this.Controls.Add(this.label5);
			this.Controls.Add(this.textWebsite);
			this.Controls.Add(this.label4);
			this.Controls.Add(this.textCustomerId);
			this.Controls.Add(this.label3);
			this.Controls.Add(this.textPhone);
			this.Controls.Add(this.label2);
			this.Controls.Add(this.butDelete);
			this.Controls.Add(this.textName);
			this.Controls.Add(this.label1);
			this.Controls.Add(this.butSave);
			this.Name = "FormSupplierEdit";
			this.Text = "Supplier";
			this.Load += new System.EventHandler(this.FormSupplierEdit_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private OpenPmsDental.UI.Button butSave;
		private System.Windows.Forms.Label label1;
		private System.Windows.Forms.TextBox textName;
		private OpenPmsDental.UI.Button butDelete;
		private ValidPhone textPhone;
		private System.Windows.Forms.Label label2;
		private System.Windows.Forms.TextBox textCustomerId;
		private System.Windows.Forms.Label label3;
		private System.Windows.Forms.TextBox textWebsite;
		private System.Windows.Forms.Label label4;
		private System.Windows.Forms.TextBox textUserName;
		private System.Windows.Forms.Label label5;
		private System.Windows.Forms.TextBox textPassword;
		private OpenPmsDental.UI.Button butShowPassword;
		private System.Windows.Forms.Label label6;
		private System.Windows.Forms.TextBox textNote;
		private System.Windows.Forms.Label label7;
	}
}