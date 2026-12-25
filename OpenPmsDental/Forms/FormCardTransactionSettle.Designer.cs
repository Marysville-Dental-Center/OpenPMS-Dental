namespace OpenPmsDental {
	partial class FormCardTransactionSettle {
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
			this.labelQuestion = new System.Windows.Forms.Label();
			this.textFacts = new System.Windows.Forms.RichTextBox();
			this.radioAnswer1 = new System.Windows.Forms.RadioButton();
			this.labelNumber = new System.Windows.Forms.Label();
			this.textNumber = new System.Windows.Forms.TextBox();
			this.labelAmount = new System.Windows.Forms.Label();
			this.textAmount = new System.Windows.Forms.TextBox();
			this.gridPayments = new OpenPmsDental.UI.GridOD();
			this.radioAnswer2 = new System.Windows.Forms.RadioButton();
			this.labelNotSure = new System.Windows.Forms.Label();
			this.butCopy = new OpenPmsDental.UI.Button();
			this.butOpen = new OpenPmsDental.UI.Button();
			this.butSave = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// labelQuestion
			//
			this.labelQuestion.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.labelQuestion.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.labelQuestion.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.labelQuestion.Location = new System.Drawing.Point(8, 8);
			this.labelQuestion.Name = "labelQuestion";
			this.labelQuestion.Size = new System.Drawing.Size(568, 40);
			this.labelQuestion.TabIndex = 0;
			this.labelQuestion.Text = "Was this card charged?";
			//
			// textFacts
			//
			this.textFacts.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.textFacts.DetectUrls = false;
			this.textFacts.ReadOnly = true;
			this.textFacts.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textFacts.Location = new System.Drawing.Point(8, 52);
			this.textFacts.Name = "textFacts";
			this.textFacts.Size = new System.Drawing.Size(568, 100);
			this.textFacts.TabIndex = 1;
			//
			// radioAnswer1
			//
			this.radioAnswer1.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.radioAnswer1.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioAnswer1.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioAnswer1.Location = new System.Drawing.Point(8, 160);
			this.radioAnswer1.Name = "radioAnswer1";
			this.radioAnswer1.Size = new System.Drawing.Size(568, 34);
			this.radioAnswer1.TabIndex = 2;
			this.radioAnswer1.Text = "It was charged. The payment goes on the account now.";
			this.radioAnswer1.CheckedChanged += new System.EventHandler(this.radioAnswer_CheckedChanged);
			//
			// labelNumber
			//
			this.labelNumber.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.labelNumber.Location = new System.Drawing.Point(24, 198);
			this.labelNumber.Name = "labelNumber";
			this.labelNumber.Size = new System.Drawing.Size(130, 23);
			this.labelNumber.TabIndex = 3;
			this.labelNumber.Text = "Transaction number";
			//
			// textNumber
			//
			this.textNumber.MaxLength = 100;
			this.textNumber.Location = new System.Drawing.Point(160, 198);
			this.textNumber.Name = "textNumber";
			this.textNumber.Size = new System.Drawing.Size(200, 23);
			this.textNumber.TabIndex = 4;
			//
			// labelAmount
			//
			this.labelAmount.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.labelAmount.Location = new System.Drawing.Point(24, 225);
			this.labelAmount.Name = "labelAmount";
			this.labelAmount.Size = new System.Drawing.Size(130, 23);
			this.labelAmount.TabIndex = 5;
			this.labelAmount.Text = "Amount";
			//
			// textAmount
			//
			this.textAmount.Location = new System.Drawing.Point(160, 225);
			this.textAmount.Name = "textAmount";
			this.textAmount.Size = new System.Drawing.Size(100, 23);
			this.textAmount.TabIndex = 6;
			//
			// gridPayments
			//
			this.gridPayments.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.gridPayments.TitleVisible = false;
			this.gridPayments.TranslationName = "TableCardTransactionPayments";
			this.gridPayments.Location = new System.Drawing.Point(24, 252);
			this.gridPayments.Name = "gridPayments";
			this.gridPayments.Size = new System.Drawing.Size(552, 96);
			this.gridPayments.TabIndex = 7;
			//
			// radioAnswer2
			//
			this.radioAnswer2.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.radioAnswer2.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioAnswer2.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioAnswer2.Location = new System.Drawing.Point(8, 352);
			this.radioAnswer2.Name = "radioAnswer2";
			this.radioAnswer2.Size = new System.Drawing.Size(568, 34);
			this.radioAnswer2.TabIndex = 8;
			this.radioAnswer2.Text = "It was not charged. Nothing goes on the account, and the card can be run again.";
			this.radioAnswer2.CheckedChanged += new System.EventHandler(this.radioAnswer_CheckedChanged);
			//
			// labelNotSure
			//
			this.labelNotSure.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.labelNotSure.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.labelNotSure.Location = new System.Drawing.Point(8, 390);
			this.labelNotSure.Name = "labelNotSure";
			this.labelNotSure.Size = new System.Drawing.Size(568, 23);
			this.labelNotSure.TabIndex = 9;
			this.labelNotSure.Text = "Not sure yet? Close this window: it stays in the list.";
			//
			// butCopy
			//
			this.butCopy.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butCopy.Location = new System.Drawing.Point(8, 428);
			this.butCopy.Name = "butCopy";
			this.butCopy.Size = new System.Drawing.Size(80, 24);
			this.butCopy.TabIndex = 10;
			this.butCopy.Text = "Copy";
			this.butCopy.Click += new System.EventHandler(this.butCopy_Click);
			//
			// butOpen
			//
			this.butOpen.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butOpen.Location = new System.Drawing.Point(96, 428);
			this.butOpen.Name = "butOpen";
			this.butOpen.Size = new System.Drawing.Size(80, 24);
			this.butOpen.TabIndex = 11;
			this.butOpen.Text = "Open";
			this.butOpen.Click += new System.EventHandler(this.butOpen_Click);
			//
			// butSave
			//
			this.butSave.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right);
			this.butSave.Location = new System.Drawing.Point(496, 428);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(80, 24);
			this.butSave.TabIndex = 12;
			this.butSave.Text = "Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			//
			// FormCardTransactionSettle
			//
			this.ClientSize = new System.Drawing.Size(584, 460);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.butOpen);
			this.Controls.Add(this.butCopy);
			this.Controls.Add(this.labelNotSure);
			this.Controls.Add(this.radioAnswer2);
			this.Controls.Add(this.gridPayments);
			this.Controls.Add(this.textAmount);
			this.Controls.Add(this.labelAmount);
			this.Controls.Add(this.textNumber);
			this.Controls.Add(this.labelNumber);
			this.Controls.Add(this.radioAnswer1);
			this.Controls.Add(this.textFacts);
			this.Controls.Add(this.labelQuestion);
			this.Name = "FormCardTransactionSettle";
			this.Text = "Settle Card Transaction";
			this.Load += new System.EventHandler(this.FormCardTransactionSettle_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.Label labelQuestion;
		private System.Windows.Forms.RichTextBox textFacts;
		private System.Windows.Forms.RadioButton radioAnswer1;
		private System.Windows.Forms.Label labelNumber;
		private System.Windows.Forms.TextBox textNumber;
		private System.Windows.Forms.Label labelAmount;
		private System.Windows.Forms.TextBox textAmount;
		private OpenPmsDental.UI.GridOD gridPayments;
		private System.Windows.Forms.RadioButton radioAnswer2;
		private System.Windows.Forms.Label labelNotSure;
		private OpenPmsDental.UI.Button butCopy;
		private OpenPmsDental.UI.Button butOpen;
		private OpenPmsDental.UI.Button butSave;
	}
}
