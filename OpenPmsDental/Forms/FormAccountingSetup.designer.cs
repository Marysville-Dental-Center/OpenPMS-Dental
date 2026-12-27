using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormAccountingSetup {
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		protected override void Dispose( bool disposing )
		{
			if( disposing )
			{
				if(components != null)
				{
					components.Dispose();
				}
			}
			base.Dispose( disposing );
		}

		#region Windows Form Designer generated code
		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent()
		{
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormAccountingSetup));
			this.labelInvoiceAttachments = new System.Windows.Forms.Label();
			this.checkInvoiceAttachmentsSaveInDatabase = new OpenPmsDental.UI.CheckBox();
			this.comboDepositSoftware = new OpenPmsDental.UI.ComboBox();
			this.labelDepositSoftware = new System.Windows.Forms.Label();
			this.label1 = new System.Windows.Forms.Label();
			this.groupBox1 = new OpenPmsDental.UI.GroupBox();
			this.listAccountsDep = new OpenPmsDental.UI.ListBox();
			this.butRemove = new OpenPmsDental.UI.Button();
			this.butChange = new OpenPmsDental.UI.Button();
			this.label3 = new System.Windows.Forms.Label();
			this.textAccountInc = new System.Windows.Forms.TextBox();
			this.label2 = new System.Windows.Forms.Label();
			this.butAdd = new OpenPmsDental.UI.Button();
			this.groupAutomaticPayment = new OpenPmsDental.UI.GroupBox();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.butChangeCash = new OpenPmsDental.UI.Button();
			this.label4 = new System.Windows.Forms.Label();
			this.textAccountCashInc = new System.Windows.Forms.TextBox();
			this.label5 = new System.Windows.Forms.Label();
			this.butAddPay = new OpenPmsDental.UI.Button();
			this.butOK = new OpenPmsDental.UI.Button();
			this.groupBox1.SuspendLayout();
			this.groupAutomaticPayment.SuspendLayout();
			this.SuspendLayout();
			// 
			// label1
			// 
			this.label1.Location = new System.Drawing.Point(8, 52);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(172, 47);
			this.label1.TabIndex = 2;
			this.label1.Text = "User will get to pick from this list of accounts to deposit into";
			this.label1.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// groupBox1
			// 
			this.groupBox1.Controls.Add(this.listAccountsDep);
			this.groupBox1.Controls.Add(this.butRemove);
			this.groupBox1.Controls.Add(this.butChange);
			this.groupBox1.Controls.Add(this.label3);
			this.groupBox1.Controls.Add(this.textAccountInc);
			this.groupBox1.Controls.Add(this.label2);
			this.groupBox1.Controls.Add(this.butAdd);
			this.groupBox1.Controls.Add(this.label1);
			this.groupBox1.Location = new System.Drawing.Point(8, 39);
			this.groupBox1.Name = "groupBox1";
			this.groupBox1.Size = new System.Drawing.Size(537, 195);
			this.groupBox1.TabIndex = 0;
			this.groupBox1.Text = "Automatic Deposit Entries";
			// 
			// listAccountsDep
			// 
			this.listAccountsDep.Location = new System.Drawing.Point(186, 52);
			this.listAccountsDep.Name = "listAccountsDep";
			this.listAccountsDep.Size = new System.Drawing.Size(262, 108);
			this.listAccountsDep.TabIndex = 0;
			// 
			// butRemove
			// 
			this.butRemove.Location = new System.Drawing.Point(454, 80);
			this.butRemove.Name = "butRemove";
			this.butRemove.Size = new System.Drawing.Size(75, 24);
			this.butRemove.TabIndex = 2;
			this.butRemove.Text = "Remove";
			this.butRemove.Click += new System.EventHandler(this.butRemove_Click);
			// 
			// butChange
			// 
			this.butChange.Location = new System.Drawing.Point(454, 164);
			this.butChange.Name = "butChange";
			this.butChange.Size = new System.Drawing.Size(75, 23);
			this.butChange.TabIndex = 3;
			this.butChange.Text = "Change";
			this.butChange.Click += new System.EventHandler(this.butChange_Click);
			// 
			// label3
			// 
			this.label3.Location = new System.Drawing.Point(80, 164);
			this.label3.Name = "label3";
			this.label3.Size = new System.Drawing.Size(100, 23);
			this.label3.TabIndex = 33;
			this.label3.Text = "Income Account";
			this.label3.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textAccountInc
			// 
			this.textAccountInc.Location = new System.Drawing.Point(186, 164);
			this.textAccountInc.Name = "textAccountInc";
			this.textAccountInc.ReadOnly = true;
			this.textAccountInc.Size = new System.Drawing.Size(262, 23);
			this.textAccountInc.TabIndex = 34;
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(8, 23);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(521, 18);
			this.label2.TabIndex = 32;
			this.label2.Text = "Every time a deposit is created, an accounting transaction will also be automatic" +
    "ally created.";
			// 
			// butAdd
			// 
			this.butAdd.Location = new System.Drawing.Point(454, 52);
			this.butAdd.Name = "butAdd";
			this.butAdd.Size = new System.Drawing.Size(75, 24);
			this.butAdd.TabIndex = 1;
			this.butAdd.Text = "Add";
			this.butAdd.Click += new System.EventHandler(this.butAdd_Click);
			// 
			// groupAutomaticPayment
			// 
			this.groupAutomaticPayment.Controls.Add(this.gridMain);
			this.groupAutomaticPayment.Controls.Add(this.butChangeCash);
			this.groupAutomaticPayment.Controls.Add(this.label4);
			this.groupAutomaticPayment.Controls.Add(this.textAccountCashInc);
			this.groupAutomaticPayment.Controls.Add(this.label5);
			this.groupAutomaticPayment.Controls.Add(this.butAddPay);
			this.groupAutomaticPayment.Location = new System.Drawing.Point(8, 242);
			this.groupAutomaticPayment.Name = "groupAutomaticPayment";
			this.groupAutomaticPayment.Size = new System.Drawing.Size(537, 418);
			this.groupAutomaticPayment.TabIndex = 1;
			this.groupAutomaticPayment.Text = "Automatic Payment Entries";
			// 
			// gridMain
			// 
			this.gridMain.Location = new System.Drawing.Point(8, 115);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(521, 268);
			this.gridMain.TabIndex = 1;
			this.gridMain.Title = "Auto Payment Entries";
			this.gridMain.TranslationName = "TableAccountingAutoPay";
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			// 
			// butChangeCash
			// 
			this.butChangeCash.Location = new System.Drawing.Point(454, 387);
			this.butChangeCash.Name = "butChangeCash";
			this.butChangeCash.Size = new System.Drawing.Size(75, 23);
			this.butChangeCash.TabIndex = 2;
			this.butChangeCash.Text = "Change";
			this.butChangeCash.Click += new System.EventHandler(this.butChangeCash_Click);
			// 
			// label4
			// 
			this.label4.Location = new System.Drawing.Point(80, 387);
			this.label4.Name = "label4";
			this.label4.Size = new System.Drawing.Size(100, 23);
			this.label4.TabIndex = 33;
			this.label4.Text = "Income Account";
			this.label4.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textAccountCashInc
			// 
			this.textAccountCashInc.Location = new System.Drawing.Point(186, 387);
			this.textAccountCashInc.Name = "textAccountCashInc";
			this.textAccountCashInc.ReadOnly = true;
			this.textAccountCashInc.Size = new System.Drawing.Size(262, 23);
			this.textAccountCashInc.TabIndex = 34;
			// 
			// label5
			// 
			this.label5.Location = new System.Drawing.Point(8, 23);
			this.label5.Name = "label5";
			this.label5.Size = new System.Drawing.Size(521, 50);
			this.label5.TabIndex = 32;
			this.label5.Text = resources.GetString("label5.Text");
			// 
			// butAddPay
			// 
			this.butAddPay.Location = new System.Drawing.Point(454, 87);
			this.butAddPay.Name = "butAddPay";
			this.butAddPay.Size = new System.Drawing.Size(75, 24);
			this.butAddPay.TabIndex = 0;
			this.butAddPay.Text = "Add";
			this.butAddPay.Click += new System.EventHandler(this.butAddPay_Click);
			// 
			// butOK
			// 
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Location = new System.Drawing.Point(470, 684);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(75, 24);
			this.butOK.TabIndex = 2;
			this.butOK.Text = "&Save";
			this.butOK.Click += new System.EventHandler(this.butSave_Click);
			// 
			// labelDepositSoftware
			// 
			this.labelDepositSoftware.Location = new System.Drawing.Point(80, 8);
			this.labelDepositSoftware.Name = "labelDepositSoftware";
			this.labelDepositSoftware.Size = new System.Drawing.Size(108, 23);
			this.labelDepositSoftware.TabIndex = 3;
			this.labelDepositSoftware.Text = "Deposit Software";
			this.labelDepositSoftware.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboDepositSoftware
			// 
			this.comboDepositSoftware.Location = new System.Drawing.Point(194, 8);
			this.comboDepositSoftware.Name = "comboDepositSoftware";
			this.comboDepositSoftware.Size = new System.Drawing.Size(262, 23);
			this.comboDepositSoftware.TabIndex = 4;
			this.comboDepositSoftware.SelectionChangeCommitted += new System.EventHandler(this.comboDepositSoftware_SelectionChangeCommitted);
			// 
			// checkInvoiceAttachmentsSaveInDatabase
			// 
			this.checkInvoiceAttachmentsSaveInDatabase.Location = new System.Drawing.Point(8, 668);
			this.checkInvoiceAttachmentsSaveInDatabase.Name = "checkInvoiceAttachmentsSaveInDatabase";
			this.checkInvoiceAttachmentsSaveInDatabase.Size = new System.Drawing.Size(290, 20);
			this.checkInvoiceAttachmentsSaveInDatabase.TabIndex = 5;
			this.checkInvoiceAttachmentsSaveInDatabase.Text = "Save accounting invoice attachments in database";
			// 
			// labelInvoiceAttachments
			// 
			this.labelInvoiceAttachments.Location = new System.Drawing.Point(24, 690);
			this.labelInvoiceAttachments.Name = "labelInvoiceAttachments";
			this.labelInvoiceAttachments.Size = new System.Drawing.Size(440, 18);
			this.labelInvoiceAttachments.TabIndex = 6;
			this.labelInvoiceAttachments.Text = "If not, they stay in the folder they came from, on the local computer only.";
			// 
			// FormAccountingSetup
			// 
			this.ClientSize = new System.Drawing.Size(553, 716);
			this.Controls.Add(this.labelInvoiceAttachments);
			this.Controls.Add(this.checkInvoiceAttachmentsSaveInDatabase);
			this.Controls.Add(this.comboDepositSoftware);
			this.Controls.Add(this.labelDepositSoftware);
			this.Controls.Add(this.groupBox1);
			this.Controls.Add(this.groupAutomaticPayment);
			this.Controls.Add(this.butOK);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormAccountingSetup";
			this.ShowInTaskbar = false;
			this.Text = "Setup Accounting";
			this.Load += new System.EventHandler(this.FormAccountingSetup_Load);
			this.groupBox1.ResumeLayout(false);
			this.groupBox1.PerformLayout();
			this.groupAutomaticPayment.ResumeLayout(false);
			this.groupAutomaticPayment.PerformLayout();
			this.ResumeLayout(false);

		}
		#endregion
		private OpenPmsDental.UI.Button butOK;
		private Label label1;
		private OpenPmsDental.UI.Button butAdd;
		private OpenPmsDental.UI.GroupBox groupBox1;
		private Label label2;
		private OpenPmsDental.UI.Button butChange;
		private Label label3;
		private TextBox textAccountInc;
		private OpenPmsDental.UI.Button butRemove;
		private UI.ListBox listAccountsDep;
		private OpenPmsDental.UI.GroupBox groupAutomaticPayment;
		private OpenPmsDental.UI.Button butChangeCash;
		private Label label4;
		private TextBox textAccountCashInc;
		private Label label5;
		private OpenPmsDental.UI.Button butAddPay;
		private OpenPmsDental.UI.GridOD gridMain;
		private System.Windows.Forms.Label labelDepositSoftware;
		private UI.ComboBox comboDepositSoftware;
		private UI.CheckBox checkInvoiceAttachmentsSaveInDatabase;
		private System.Windows.Forms.Label labelInvoiceAttachments;
	}
}
