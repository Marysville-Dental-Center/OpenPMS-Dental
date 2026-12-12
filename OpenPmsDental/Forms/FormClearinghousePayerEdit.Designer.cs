namespace OpenPmsDental {
	partial class FormClearinghousePayerEdit {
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
			this.labelName = new System.Windows.Forms.Label();
			this.textName = new System.Windows.Forms.TextBox();
			this.labelPayerIds = new System.Windows.Forms.Label();
			this.textPayerIds = new System.Windows.Forms.TextBox();
			this.labelCarriers = new System.Windows.Forms.Label();
			this.textCarriers = new System.Windows.Forms.TextBox();
			this.butCarriers = new OpenPmsDental.UI.Button();
			this.textCarrierNotes = new System.Windows.Forms.TextBox();
			this.labelFax = new System.Windows.Forms.Label();
			this.textFax = new System.Windows.Forms.TextBox();
			this.groupAddress = new OpenPmsDental.UI.GroupBox();
			this.labelCarrierAddress = new System.Windows.Forms.Label();
			this.butEditCarrierAddress = new OpenPmsDental.UI.Button();
			this.labelAddressNote = new System.Windows.Forms.Label();
			this.labelAddress = new System.Windows.Forms.Label();
			this.textAddress = new System.Windows.Forms.TextBox();
			this.labelAddress2 = new System.Windows.Forms.Label();
			this.textAddress2 = new System.Windows.Forms.TextBox();
			this.labelCity = new System.Windows.Forms.Label();
			this.textCity = new System.Windows.Forms.TextBox();
			this.textState = new System.Windows.Forms.TextBox();
			this.textZip = new System.Windows.Forms.TextBox();
			this.labelOrder = new System.Windows.Forms.Label();
			this.listOrder = new OpenPmsDental.UI.ListBox();
			this.butUp = new OpenPmsDental.UI.Button();
			this.butDown = new OpenPmsDental.UI.Button();
			this.labelTaxId = new System.Windows.Forms.Label();
			this.textTaxId = new System.Windows.Forms.TextBox();
			this.butEditCarrierTaxId = new OpenPmsDental.UI.Button();
			this.labelTaxIdFrom = new System.Windows.Forms.Label();
			this.checkAutomatic = new OpenPmsDental.UI.CheckBox();
			this.checkMedicaid = new OpenPmsDental.UI.CheckBox();
			this.labelNotes = new System.Windows.Forms.Label();
			this.textNotes = new System.Windows.Forms.TextBox();
			this.labelChannels = new System.Windows.Forms.Label();
			this.textChannels = new System.Windows.Forms.TextBox();
			this.butSave = new OpenPmsDental.UI.Button();
			this.butCancel = new OpenPmsDental.UI.Button();
			this.groupAddress.SuspendLayout();
			this.SuspendLayout();
			//
			// labelName
			//
			this.labelName.Location = new System.Drawing.Point(8, 8);
			this.labelName.Name = "labelName";
			this.labelName.Size = new System.Drawing.Size(150, 23);
			this.labelName.TabIndex = 0;
			this.labelName.Text = "Name";
			this.labelName.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textName
			//
			this.textName.Location = new System.Drawing.Point(164, 8);
			this.textName.MaxLength = 100;
			this.textName.Name = "textName";
			this.textName.Size = new System.Drawing.Size(380, 23);
			this.textName.TabIndex = 1;
			//
			// labelPayerIds
			//
			this.labelPayerIds.Location = new System.Drawing.Point(8, 35);
			this.labelPayerIds.Name = "labelPayerIds";
			this.labelPayerIds.Size = new System.Drawing.Size(150, 23);
			this.labelPayerIds.TabIndex = 2;
			this.labelPayerIds.Text = "Payer IDs";
			this.labelPayerIds.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textPayerIds
			//
			this.textPayerIds.Location = new System.Drawing.Point(164, 35);
			this.textPayerIds.MaxLength = 200;
			this.textPayerIds.Name = "textPayerIds";
			this.textPayerIds.Size = new System.Drawing.Size(380, 23);
			this.textPayerIds.TabIndex = 3;
			//
			// labelCarriers
			//
			this.labelCarriers.Location = new System.Drawing.Point(8, 62);
			this.labelCarriers.Name = "labelCarriers";
			this.labelCarriers.Size = new System.Drawing.Size(150, 23);
			this.labelCarriers.TabIndex = 4;
			this.labelCarriers.Text = "Carriers";
			this.labelCarriers.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textCarriers
			//
			this.textCarriers.Location = new System.Drawing.Point(164, 62);
			this.textCarriers.Name = "textCarriers";
			this.textCarriers.ReadOnly = true;
			this.textCarriers.Size = new System.Drawing.Size(299, 23);
			this.textCarriers.TabIndex = 5;
			//
			// butCarriers
			//
			this.butCarriers.Location = new System.Drawing.Point(469, 62);
			this.butCarriers.Name = "butCarriers";
			this.butCarriers.Size = new System.Drawing.Size(75, 24);
			this.butCarriers.TabIndex = 6;
			this.butCarriers.Text = "C&hoose...";
			this.butCarriers.Click += new System.EventHandler(this.butCarriers_Click);
			//
			// textCarrierNotes
			//
			this.textCarrierNotes.Location = new System.Drawing.Point(164, 89);
			this.textCarrierNotes.Multiline = true;
			this.textCarrierNotes.Name = "textCarrierNotes";
			this.textCarrierNotes.ReadOnly = true;
			this.textCarrierNotes.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textCarrierNotes.Size = new System.Drawing.Size(380, 104);
			this.textCarrierNotes.TabIndex = 7;
			//
			// labelFax
			//
			this.labelFax.Location = new System.Drawing.Point(8, 201);
			this.labelFax.Name = "labelFax";
			this.labelFax.Size = new System.Drawing.Size(150, 23);
			this.labelFax.TabIndex = 8;
			this.labelFax.Text = "Claims fax number";
			this.labelFax.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textFax
			//
			this.textFax.Location = new System.Drawing.Point(164, 201);
			this.textFax.MaxLength = 20;
			this.textFax.Name = "textFax";
			this.textFax.Size = new System.Drawing.Size(120, 23);
			this.textFax.TabIndex = 9;
			//
			// groupAddress
			//
			this.groupAddress.Controls.Add(this.labelCarrierAddress);
			this.groupAddress.Controls.Add(this.butEditCarrierAddress);
			this.groupAddress.Controls.Add(this.labelAddressNote);
			this.groupAddress.Controls.Add(this.labelAddress);
			this.groupAddress.Controls.Add(this.textAddress);
			this.groupAddress.Controls.Add(this.labelAddress2);
			this.groupAddress.Controls.Add(this.textAddress2);
			this.groupAddress.Controls.Add(this.labelCity);
			this.groupAddress.Controls.Add(this.textCity);
			this.groupAddress.Controls.Add(this.textState);
			this.groupAddress.Controls.Add(this.textZip);
			this.groupAddress.Location = new System.Drawing.Point(8, 232);
			this.groupAddress.Name = "groupAddress";
			this.groupAddress.Size = new System.Drawing.Size(536, 169);
			this.groupAddress.TabIndex = 10;
			this.groupAddress.Text = "Claims mailing address";
			//
			// labelCarrierAddress
			//
			this.labelCarrierAddress.AutoEllipsis = true;
			this.labelCarrierAddress.Location = new System.Drawing.Point(156, 26);
			this.labelCarrierAddress.Name = "labelCarrierAddress";
			this.labelCarrierAddress.Size = new System.Drawing.Size(266, 23);
			this.labelCarrierAddress.TabIndex = 0;
			this.labelCarrierAddress.Text = "PO Box 0000, Springfield, ST 00000";
			this.labelCarrierAddress.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butEditCarrierAddress
			//
			this.butEditCarrierAddress.Location = new System.Drawing.Point(428, 26);
			this.butEditCarrierAddress.Name = "butEditCarrierAddress";
			this.butEditCarrierAddress.Size = new System.Drawing.Size(100, 24);
			this.butEditCarrierAddress.TabIndex = 1;
			this.butEditCarrierAddress.Text = "&Edit Carrier...";
			this.butEditCarrierAddress.Click += new System.EventHandler(this.butEditCarrierAddress_Click);
			//
			// labelAddressNote
			//
			this.labelAddressNote.Location = new System.Drawing.Point(156, 53);
			this.labelAddressNote.Name = "labelAddressNote";
			this.labelAddressNote.Size = new System.Drawing.Size(372, 23);
			this.labelAddressNote.TabIndex = 2;
			this.labelAddressNote.Text = "A claim is mailed to its own carrier's address.";
			this.labelAddressNote.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelAddress
			//
			this.labelAddress.Location = new System.Drawing.Point(8, 80);
			this.labelAddress.Name = "labelAddress";
			this.labelAddress.Size = new System.Drawing.Size(142, 23);
			this.labelAddress.TabIndex = 3;
			this.labelAddress.Text = "Address";
			this.labelAddress.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textAddress
			//
			this.textAddress.Location = new System.Drawing.Point(156, 80);
			this.textAddress.MaxLength = 100;
			this.textAddress.Name = "textAddress";
			this.textAddress.Size = new System.Drawing.Size(372, 23);
			this.textAddress.TabIndex = 4;
			//
			// labelAddress2
			//
			this.labelAddress2.Location = new System.Drawing.Point(8, 107);
			this.labelAddress2.Name = "labelAddress2";
			this.labelAddress2.Size = new System.Drawing.Size(142, 23);
			this.labelAddress2.TabIndex = 5;
			this.labelAddress2.Text = "Address 2";
			this.labelAddress2.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textAddress2
			//
			this.textAddress2.Location = new System.Drawing.Point(156, 107);
			this.textAddress2.MaxLength = 100;
			this.textAddress2.Name = "textAddress2";
			this.textAddress2.Size = new System.Drawing.Size(372, 23);
			this.textAddress2.TabIndex = 6;
			//
			// labelCity
			//
			this.labelCity.Location = new System.Drawing.Point(8, 134);
			this.labelCity.Name = "labelCity";
			this.labelCity.Size = new System.Drawing.Size(142, 23);
			this.labelCity.TabIndex = 7;
			this.labelCity.Text = "City, State, ZIP";
			this.labelCity.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textCity
			//
			this.textCity.Location = new System.Drawing.Point(156, 134);
			this.textCity.MaxLength = 100;
			this.textCity.Name = "textCity";
			this.textCity.Size = new System.Drawing.Size(180, 23);
			this.textCity.TabIndex = 8;
			//
			// textState
			//
			this.textState.CharacterCasing = System.Windows.Forms.CharacterCasing.Upper;
			this.textState.Location = new System.Drawing.Point(342, 134);
			this.textState.MaxLength = 2;
			this.textState.Name = "textState";
			this.textState.Size = new System.Drawing.Size(50, 23);
			this.textState.TabIndex = 9;
			//
			// textZip
			//
			this.textZip.Location = new System.Drawing.Point(398, 134);
			this.textZip.MaxLength = 10;
			this.textZip.Name = "textZip";
			this.textZip.Size = new System.Drawing.Size(130, 23);
			this.textZip.TabIndex = 11;
			//
			// labelOrder
			//
			this.labelOrder.Location = new System.Drawing.Point(8, 409);
			this.labelOrder.Name = "labelOrder";
			this.labelOrder.Size = new System.Drawing.Size(150, 23);
			this.labelOrder.TabIndex = 11;
			this.labelOrder.Text = "Channel order";
			this.labelOrder.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// listOrder
			//
			this.listOrder.Location = new System.Drawing.Point(164, 409);
			this.listOrder.Name = "listOrder";
			this.listOrder.Size = new System.Drawing.Size(120, 51);
			this.listOrder.TabIndex = 12;
			//
			// butUp
			//
			this.butUp.Location = new System.Drawing.Point(290, 409);
			this.butUp.Name = "butUp";
			this.butUp.Size = new System.Drawing.Size(75, 24);
			this.butUp.TabIndex = 13;
			this.butUp.Text = "&Up";
			this.butUp.Click += new System.EventHandler(this.butUp_Click);
			//
			// butDown
			//
			this.butDown.Location = new System.Drawing.Point(290, 436);
			this.butDown.Name = "butDown";
			this.butDown.Size = new System.Drawing.Size(75, 24);
			this.butDown.TabIndex = 14;
			this.butDown.Text = "&Down";
			this.butDown.Click += new System.EventHandler(this.butDown_Click);
			//
			// labelTaxId
			//
			this.labelTaxId.Location = new System.Drawing.Point(8, 468);
			this.labelTaxId.Name = "labelTaxId";
			this.labelTaxId.Size = new System.Drawing.Size(150, 23);
			this.labelTaxId.TabIndex = 15;
			this.labelTaxId.Text = "Tax ID";
			this.labelTaxId.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textTaxId
			//
			this.textTaxId.Location = new System.Drawing.Point(164, 468);
			this.textTaxId.MaxLength = 10;
			this.textTaxId.Name = "textTaxId";
			this.textTaxId.Size = new System.Drawing.Size(120, 23);
			this.textTaxId.TabIndex = 16;
			//
			// butEditCarrierTaxId
			//
			this.butEditCarrierTaxId.Location = new System.Drawing.Point(444, 468);
			this.butEditCarrierTaxId.Name = "butEditCarrierTaxId";
			this.butEditCarrierTaxId.Size = new System.Drawing.Size(100, 24);
			this.butEditCarrierTaxId.TabIndex = 17;
			this.butEditCarrierTaxId.Text = "Edit Ca&rrier...";
			this.butEditCarrierTaxId.Click += new System.EventHandler(this.butEditCarrierTaxId_Click);
			//
			// labelTaxIdFrom
			//
			this.labelTaxIdFrom.Location = new System.Drawing.Point(164, 495);
			this.labelTaxIdFrom.Name = "labelTaxIdFrom";
			this.labelTaxIdFrom.Size = new System.Drawing.Size(380, 32);
			this.labelTaxIdFrom.TabIndex = 18;
			this.labelTaxIdFrom.Text = "From Sample Dental Plan.";
			this.labelTaxIdFrom.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// checkAutomatic
			//
			this.checkAutomatic.Location = new System.Drawing.Point(164, 531);
			this.checkAutomatic.Name = "checkAutomatic";
			this.checkAutomatic.Size = new System.Drawing.Size(380, 23);
			this.checkAutomatic.TabIndex = 19;
			this.checkAutomatic.Text = "Send claims automatically";
			//
			// checkMedicaid
			//
			this.checkMedicaid.Location = new System.Drawing.Point(164, 558);
			this.checkMedicaid.Name = "checkMedicaid";
			this.checkMedicaid.Size = new System.Drawing.Size(380, 23);
			this.checkMedicaid.TabIndex = 20;
			this.checkMedicaid.Text = "Medicaid payer";
			//
			// labelNotes
			//
			this.labelNotes.Location = new System.Drawing.Point(8, 585);
			this.labelNotes.Name = "labelNotes";
			this.labelNotes.Size = new System.Drawing.Size(150, 23);
			this.labelNotes.TabIndex = 21;
			this.labelNotes.Text = "Notes";
			this.labelNotes.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textNotes
			//
			this.textNotes.Location = new System.Drawing.Point(164, 585);
			this.textNotes.MaxLength = 1000;
			this.textNotes.Multiline = true;
			this.textNotes.Name = "textNotes";
			this.textNotes.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textNotes.Size = new System.Drawing.Size(380, 60);
			this.textNotes.TabIndex = 22;
			//
			// labelChannels
			//
			this.labelChannels.Location = new System.Drawing.Point(8, 653);
			this.labelChannels.Name = "labelChannels";
			this.labelChannels.Size = new System.Drawing.Size(150, 23);
			this.labelChannels.TabIndex = 23;
			this.labelChannels.Text = "Channels";
			this.labelChannels.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textChannels
			//
			this.textChannels.Location = new System.Drawing.Point(164, 653);
			this.textChannels.Multiline = true;
			this.textChannels.Name = "textChannels";
			this.textChannels.ReadOnly = true;
			this.textChannels.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textChannels.Size = new System.Drawing.Size(380, 60);
			this.textChannels.TabIndex = 24;
			//
			// butSave
			//
			this.butSave.Location = new System.Drawing.Point(388, 725);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 25;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			//
			// butCancel
			//
			this.butCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
			this.butCancel.Location = new System.Drawing.Point(469, 725);
			this.butCancel.Name = "butCancel";
			this.butCancel.Size = new System.Drawing.Size(75, 24);
			this.butCancel.TabIndex = 26;
			this.butCancel.Text = "&Cancel";
			//
			// FormClearinghousePayerEdit
			//
			this.CancelButton = this.butCancel;
			this.ClientSize = new System.Drawing.Size(552, 757);
			this.Controls.Add(this.butCancel);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.textChannels);
			this.Controls.Add(this.labelChannels);
			this.Controls.Add(this.textNotes);
			this.Controls.Add(this.labelNotes);
			this.Controls.Add(this.checkMedicaid);
			this.Controls.Add(this.checkAutomatic);
			this.Controls.Add(this.labelTaxIdFrom);
			this.Controls.Add(this.butEditCarrierTaxId);
			this.Controls.Add(this.textTaxId);
			this.Controls.Add(this.labelTaxId);
			this.Controls.Add(this.butDown);
			this.Controls.Add(this.butUp);
			this.Controls.Add(this.listOrder);
			this.Controls.Add(this.labelOrder);
			this.Controls.Add(this.groupAddress);
			this.Controls.Add(this.textFax);
			this.Controls.Add(this.labelFax);
			this.Controls.Add(this.textCarrierNotes);
			this.Controls.Add(this.butCarriers);
			this.Controls.Add(this.textCarriers);
			this.Controls.Add(this.labelCarriers);
			this.Controls.Add(this.textPayerIds);
			this.Controls.Add(this.labelPayerIds);
			this.Controls.Add(this.textName);
			this.Controls.Add(this.labelName);
			this.Name = "FormClearinghousePayerEdit";
			this.Text = "Edit Payer";
			this.Load += new System.EventHandler(this.FormClearinghousePayerEdit_Load);
			this.groupAddress.ResumeLayout(false);
			this.groupAddress.PerformLayout();
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.Label labelName;
		private System.Windows.Forms.TextBox textName;
		private System.Windows.Forms.Label labelPayerIds;
		private System.Windows.Forms.TextBox textPayerIds;
		private System.Windows.Forms.Label labelCarriers;
		private System.Windows.Forms.TextBox textCarriers;
		private OpenPmsDental.UI.Button butCarriers;
		private System.Windows.Forms.TextBox textCarrierNotes;
		private System.Windows.Forms.Label labelFax;
		private System.Windows.Forms.TextBox textFax;
		private OpenPmsDental.UI.GroupBox groupAddress;
		private System.Windows.Forms.Label labelCarrierAddress;
		private OpenPmsDental.UI.Button butEditCarrierAddress;
		private System.Windows.Forms.Label labelAddressNote;
		private System.Windows.Forms.Label labelAddress;
		private System.Windows.Forms.TextBox textAddress;
		private System.Windows.Forms.Label labelAddress2;
		private System.Windows.Forms.TextBox textAddress2;
		private System.Windows.Forms.Label labelCity;
		private System.Windows.Forms.TextBox textCity;
		private System.Windows.Forms.TextBox textState;
		private System.Windows.Forms.TextBox textZip;
		private System.Windows.Forms.Label labelOrder;
		private OpenPmsDental.UI.ListBox listOrder;
		private OpenPmsDental.UI.Button butUp;
		private OpenPmsDental.UI.Button butDown;
		private System.Windows.Forms.Label labelTaxId;
		private System.Windows.Forms.TextBox textTaxId;
		private OpenPmsDental.UI.Button butEditCarrierTaxId;
		private System.Windows.Forms.Label labelTaxIdFrom;
		private OpenPmsDental.UI.CheckBox checkAutomatic;
		private OpenPmsDental.UI.CheckBox checkMedicaid;
		private System.Windows.Forms.Label labelNotes;
		private System.Windows.Forms.TextBox textNotes;
		private System.Windows.Forms.Label labelChannels;
		private System.Windows.Forms.TextBox textChannels;
		private OpenPmsDental.UI.Button butSave;
		private OpenPmsDental.UI.Button butCancel;
	}
}
