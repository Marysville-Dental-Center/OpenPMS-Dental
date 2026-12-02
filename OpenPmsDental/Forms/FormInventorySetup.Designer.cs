namespace OpenPmsDental {
	partial class FormInventorySetup {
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
			this.checkEnabled = new OpenPmsDental.UI.CheckBox();
			this.labelEnabled = new System.Windows.Forms.Label();
			this.labelExpiryDays = new System.Windows.Forms.Label();
			this.textExpiryDays = new OpenPmsDental.ValidNum();
			this.labelExpiryNote = new System.Windows.Forms.Label();
			this.butSave = new OpenPmsDental.UI.Button();
			this.butDefaultMaterials = new OpenPmsDental.UI.Button();
			this.SuspendLayout();
			//
			// checkEnabled
			//
			this.checkEnabled.Location = new System.Drawing.Point(8, 8);
			this.checkEnabled.Name = "checkEnabled";
			this.checkEnabled.Size = new System.Drawing.Size(150, 20);
			this.checkEnabled.TabIndex = 0;
			this.checkEnabled.Text = "Inventory tracking is on";
			//
			// labelEnabled
			//
			this.labelEnabled.Location = new System.Drawing.Point(24, 30);
			this.labelEnabled.Name = "labelEnabled";
			this.labelEnabled.Size = new System.Drawing.Size(420, 66);
			this.labelEnabled.TabIndex = 1;
			this.labelEnabled.Text = "When a procedure whose code has default materials is completed, the Materials used window opens, and what is confirmed" +
    " there is deducted from stock. Low-stock and expiring alerts are raised. While it is off, nothing opens and nothing is deducted.";
			//
			// labelExpiryDays
			//
			this.labelExpiryDays.Location = new System.Drawing.Point(8, 104);
			this.labelExpiryDays.Name = "labelExpiryDays";
			this.labelExpiryDays.Size = new System.Drawing.Size(228, 23);
			this.labelExpiryDays.TabIndex = 2;
			this.labelExpiryDays.Text = "Expiring alert, days before the expiry date";
			this.labelExpiryDays.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// textExpiryDays
			//
			this.textExpiryDays.Location = new System.Drawing.Point(242, 104);
			this.textExpiryDays.MaxVal = 3650;
			this.textExpiryDays.MinVal = 0;
			this.textExpiryDays.Name = "textExpiryDays";
			this.textExpiryDays.Size = new System.Drawing.Size(48, 23);
			this.textExpiryDays.TabIndex = 3;
			//
			// labelExpiryNote
			//
			this.labelExpiryNote.Location = new System.Drawing.Point(296, 106);
			this.labelExpiryNote.Name = "labelExpiryNote";
			this.labelExpiryNote.Size = new System.Drawing.Size(140, 18);
			this.labelExpiryNote.TabIndex = 4;
			this.labelExpiryNote.Text = "0 turns it off";
			this.labelExpiryNote.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butSave
			//
			this.butSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSave.Location = new System.Drawing.Point(369, 146);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 5;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			//
			// butDefaultMaterials
			//
			this.butDefaultMaterials.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butDefaultMaterials.Location = new System.Drawing.Point(8, 146);
			this.butDefaultMaterials.Name = "butDefaultMaterials";
			this.butDefaultMaterials.Size = new System.Drawing.Size(140, 24);
			this.butDefaultMaterials.TabIndex = 6;
			this.butDefaultMaterials.Text = "Default &Materials...";
			this.butDefaultMaterials.Click += new System.EventHandler(this.butDefaultMaterials_Click);
			//
			// FormInventorySetup
			//
			this.ClientSize = new System.Drawing.Size(452, 178);
			this.Controls.Add(this.butDefaultMaterials);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.labelExpiryNote);
			this.Controls.Add(this.textExpiryDays);
			this.Controls.Add(this.labelExpiryDays);
			this.Controls.Add(this.labelEnabled);
			this.Controls.Add(this.checkEnabled);
			this.Name = "FormInventorySetup";
			this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
			this.Text = "Inventory Setup";
			this.Load += new System.EventHandler(this.FormInventorySetup_Load);
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private UI.CheckBox checkEnabled;
		private System.Windows.Forms.Label labelEnabled;
		private System.Windows.Forms.Label labelExpiryDays;
		private ValidNum textExpiryDays;
		private System.Windows.Forms.Label labelExpiryNote;
		private UI.Button butSave;
		private UI.Button butDefaultMaterials;
	}
}
