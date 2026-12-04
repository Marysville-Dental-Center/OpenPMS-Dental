namespace OpenPmsDental {
	partial class FormMaintRecordEdit {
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
			this.labelItem = new System.Windows.Forms.Label();
			this.textDescription = new System.Windows.Forms.TextBox();
			this.labelDue = new System.Windows.Forms.Label();
			this.labelDateDone = new System.Windows.Forms.Label();
			this.textDateDone = new OpenPmsDental.ValidDate();
			this.labelDoneBy = new System.Windows.Forms.Label();
			this.gridSteps = new OpenPmsDental.UI.GridOD();
			this.butCheckAll = new OpenPmsDental.UI.Button();
			this.gridFields = new OpenPmsDental.UI.GridOD();
			this.butEnterValue = new OpenPmsDental.UI.Button();
			this.labelNote = new System.Windows.Forms.Label();
			this.textNote = new OpenPmsDental.ODtextBox();
			this.butSave = new OpenPmsDental.UI.Button();
			this.pictureStep = new System.Windows.Forms.PictureBox();
			this.labelPictureNone = new System.Windows.Forms.Label();
			this.butViewPicture = new OpenPmsDental.UI.Button();
			this.labelCorrective = new System.Windows.Forms.Label();
			this.textCorrective = new OpenPmsDental.ODtextBox();
			((System.ComponentModel.ISupportInitialize)(this.pictureStep)).BeginInit();
			this.SuspendLayout();
			//
			// labelItem
			//
			this.labelItem.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.labelItem.Location = new System.Drawing.Point(8, 8);
			this.labelItem.Name = "labelItem";
			this.labelItem.Size = new System.Drawing.Size(744, 20);
			this.labelItem.TabIndex = 0;
			this.labelItem.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// textDescription
			//
			this.textDescription.BackColor = System.Drawing.SystemColors.Control;
			this.textDescription.Location = new System.Drawing.Point(8, 32);
			this.textDescription.Multiline = true;
			this.textDescription.Name = "textDescription";
			this.textDescription.ReadOnly = true;
			this.textDescription.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textDescription.Size = new System.Drawing.Size(744, 50);
			this.textDescription.TabIndex = 1;
			this.textDescription.TabStop = false;
			//
			// labelDue
			//
			this.labelDue.Location = new System.Drawing.Point(8, 92);
			this.labelDue.Name = "labelDue";
			this.labelDue.Size = new System.Drawing.Size(250, 20);
			this.labelDue.TabIndex = 2;
			this.labelDue.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelDateDone
			//
			this.labelDateDone.Location = new System.Drawing.Point(294, 90);
			this.labelDateDone.Name = "labelDateDone";
			this.labelDateDone.Size = new System.Drawing.Size(68, 23);
			this.labelDateDone.TabIndex = 3;
			this.labelDateDone.Text = "Date done";
			this.labelDateDone.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textDateDone
			//
			this.textDateDone.Location = new System.Drawing.Point(368, 90);
			this.textDateDone.Name = "textDateDone";
			this.textDateDone.Size = new System.Drawing.Size(100, 20);
			this.textDateDone.TabIndex = 4;
			//
			// labelDoneBy
			//
			this.labelDoneBy.Location = new System.Drawing.Point(474, 92);
			this.labelDoneBy.Name = "labelDoneBy";
			this.labelDoneBy.Size = new System.Drawing.Size(278, 20);
			this.labelDoneBy.TabIndex = 5;
			this.labelDoneBy.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// gridSteps
			//
			this.gridSteps.Location = new System.Drawing.Point(8, 121);
			this.gridSteps.Name = "gridSteps";
			this.gridSteps.Size = new System.Drawing.Size(498, 165);
			this.gridSteps.TabIndex = 6;
			this.gridSteps.Title = "Checklist (click a step to tick it)";
			this.gridSteps.TranslationName = "TableMaintRecordSteps";
			this.gridSteps.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridSteps_CellClick);
			//
			// butCheckAll
			//
			this.butCheckAll.Location = new System.Drawing.Point(8, 290);
			this.butCheckAll.Name = "butCheckAll";
			this.butCheckAll.Size = new System.Drawing.Size(90, 24);
			this.butCheckAll.TabIndex = 7;
			this.butCheckAll.Text = "Tick All";
			this.butCheckAll.Click += new System.EventHandler(this.butCheckAll_Click);
			//
			// gridFields
			//
			this.gridFields.Location = new System.Drawing.Point(8, 322);
			this.gridFields.Name = "gridFields";
			this.gridFields.Size = new System.Drawing.Size(744, 165);
			this.gridFields.TabIndex = 8;
			this.gridFields.Title = "Results (double-click a result to enter it)";
			this.gridFields.TranslationName = "TableMaintRecordFields";
			this.gridFields.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridFields_CellDoubleClick);
			//
			// butEnterValue
			//
			this.butEnterValue.Location = new System.Drawing.Point(8, 491);
			this.butEnterValue.Name = "butEnterValue";
			this.butEnterValue.Size = new System.Drawing.Size(90, 24);
			this.butEnterValue.TabIndex = 9;
			this.butEnterValue.Text = "Enter Value";
			this.butEnterValue.Click += new System.EventHandler(this.butEnterValue_Click);
			//
			// labelNote
			//
			this.labelNote.Location = new System.Drawing.Point(8, 523);
			this.labelNote.Name = "labelNote";
			this.labelNote.Size = new System.Drawing.Size(100, 23);
			this.labelNote.TabIndex = 10;
			this.labelNote.Text = "Note";
			this.labelNote.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textNote
			//
			this.textNote.AcceptsTab = true;
			this.textNote.BackColor = System.Drawing.SystemColors.Window;
			this.textNote.DetectLinksEnabled = false;
			this.textNote.DetectUrls = false;
			this.textNote.Location = new System.Drawing.Point(114, 523);
			this.textNote.Name = "textNote";
			this.textNote.QuickPasteType = OpenPmsDentalBusiness.EnumQuickPasteType.Equipment;
			this.textNote.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textNote.Size = new System.Drawing.Size(638, 50);
			this.textNote.TabIndex = 11;
			this.textNote.Text = "";
			//
			// pictureStep
			//
			this.pictureStep.Location = new System.Drawing.Point(512, 121);
			this.pictureStep.Name = "pictureStep";
			this.pictureStep.Size = new System.Drawing.Size(240, 165);
			this.pictureStep.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pictureStep.TabIndex = 13;
			this.pictureStep.TabStop = false;
			this.pictureStep.DoubleClick += new System.EventHandler(this.pictureStep_DoubleClick);
			//
			// labelPictureNone
			//
			this.labelPictureNone.Location = new System.Drawing.Point(512, 121);
			this.labelPictureNone.Name = "labelPictureNone";
			this.labelPictureNone.Size = new System.Drawing.Size(240, 165);
			this.labelPictureNone.TabIndex = 14;
			this.labelPictureNone.Text = "Select a step to see its picture";
			this.labelPictureNone.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			//
			// butViewPicture
			//
			this.butViewPicture.Location = new System.Drawing.Point(512, 290);
			this.butViewPicture.Name = "butViewPicture";
			this.butViewPicture.Size = new System.Drawing.Size(100, 24);
			this.butViewPicture.TabIndex = 15;
			this.butViewPicture.Text = "View Picture";
			this.butViewPicture.Click += new System.EventHandler(this.butViewPicture_Click);
			//
			// labelCorrective
			//
			this.labelCorrective.Location = new System.Drawing.Point(8, 579);
			this.labelCorrective.Name = "labelCorrective";
			this.labelCorrective.Size = new System.Drawing.Size(100, 36);
			this.labelCorrective.TabIndex = 16;
			this.labelCorrective.Text = "Corrective actions";
			this.labelCorrective.TextAlign = System.Drawing.ContentAlignment.TopRight;
			//
			// textCorrective
			//
			this.textCorrective.AcceptsTab = true;
			this.textCorrective.DetectLinksEnabled = false;
			this.textCorrective.DetectUrls = false;
			this.textCorrective.Location = new System.Drawing.Point(114, 579);
			this.textCorrective.Name = "textCorrective";
			this.textCorrective.QuickPasteType = OpenPmsDentalBusiness.EnumQuickPasteType.Equipment;
			this.textCorrective.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textCorrective.Size = new System.Drawing.Size(638, 50);
			this.textCorrective.TabIndex = 17;
			this.textCorrective.Text = "";
			//
			// butSave
			//
			this.butSave.Location = new System.Drawing.Point(677, 641);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 12;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			//
			// FormMaintRecordEdit
			//
			this.ClientSize = new System.Drawing.Size(760, 673);
			this.Controls.Add(this.textCorrective);
			this.Controls.Add(this.labelCorrective);
			this.Controls.Add(this.butViewPicture);
			this.Controls.Add(this.labelPictureNone);
			this.Controls.Add(this.pictureStep);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.textNote);
			this.Controls.Add(this.labelNote);
			this.Controls.Add(this.butEnterValue);
			this.Controls.Add(this.gridFields);
			this.Controls.Add(this.butCheckAll);
			this.Controls.Add(this.gridSteps);
			this.Controls.Add(this.labelDoneBy);
			this.Controls.Add(this.textDateDone);
			this.Controls.Add(this.labelDateDone);
			this.Controls.Add(this.labelDue);
			this.Controls.Add(this.textDescription);
			this.Controls.Add(this.labelItem);
			this.Name = "FormMaintRecordEdit";
			this.Text = "Record Maintenance";
			this.Load += new System.EventHandler(this.FormMaintRecordEdit_Load);
			this.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.FormMaintRecordEdit_FormClosed);
			((System.ComponentModel.ISupportInitialize)(this.pictureStep)).EndInit();
			this.ResumeLayout(false);
			this.PerformLayout();

		}

		#endregion

		private System.Windows.Forms.Label labelItem;
		private System.Windows.Forms.TextBox textDescription;
		private System.Windows.Forms.Label labelDue;
		private System.Windows.Forms.Label labelDateDone;
		private OpenPmsDental.ValidDate textDateDone;
		private System.Windows.Forms.Label labelDoneBy;
		private OpenPmsDental.UI.GridOD gridSteps;
		private OpenPmsDental.UI.Button butCheckAll;
		private OpenPmsDental.UI.GridOD gridFields;
		private OpenPmsDental.UI.Button butEnterValue;
		private System.Windows.Forms.Label labelNote;
		private OpenPmsDental.ODtextBox textNote;
		private OpenPmsDental.UI.Button butSave;
		private System.Windows.Forms.PictureBox pictureStep;
		private System.Windows.Forms.Label labelPictureNone;
		private OpenPmsDental.UI.Button butViewPicture;
		private System.Windows.Forms.Label labelCorrective;
		private OpenPmsDental.ODtextBox textCorrective;
	}
}
