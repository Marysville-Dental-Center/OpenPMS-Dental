namespace OpenPmsDental {
	partial class FormScheduleCopy {
		private System.ComponentModel.IContainer components = null;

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
			this.panelWarning = new System.Windows.Forms.Panel();
			this.labelWarning = new System.Windows.Forms.Label();
			this.butSchedule = new OpenPmsDental.UI.Button();
			this.labelDay = new System.Windows.Forms.Label();
			this.comboDay = new OpenPmsDental.UI.ComboBox();
			this.labelSort = new System.Windows.Forms.Label();
			this.comboSort = new OpenPmsDental.UI.ComboBox();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.labelAlerts = new System.Windows.Forms.Label();
			this.butPrint = new OpenPmsDental.UI.Button();
			this.butClose = new OpenPmsDental.UI.Button();
			this.panelWarning.SuspendLayout();
			this.SuspendLayout();
			//
			// panelWarning
			//
			this.panelWarning.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.panelWarning.Controls.Add(this.labelWarning);
			this.panelWarning.Controls.Add(this.butSchedule);
			this.panelWarning.Location = new System.Drawing.Point(8, 8);
			this.panelWarning.Name = "panelWarning";
			this.panelWarning.Size = new System.Drawing.Size(1204, 36);
			this.panelWarning.TabIndex = 0;
			//
			// labelWarning
			//
			this.labelWarning.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.labelWarning.Location = new System.Drawing.Point(8, 2);
			this.labelWarning.Name = "labelWarning";
			this.labelWarning.Size = new System.Drawing.Size(1036, 32);
			this.labelWarning.TabIndex = 0;
			this.labelWarning.Text = "";
			this.labelWarning.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butSchedule
			//
			this.butSchedule.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right);
			this.butSchedule.Location = new System.Drawing.Point(1052, 6);
			this.butSchedule.Name = "butSchedule";
			this.butSchedule.Size = new System.Drawing.Size(144, 24);
			this.butSchedule.TabIndex = 1;
			this.butSchedule.Text = "&Show the Schedule";
			this.butSchedule.Visible = false;
			this.butSchedule.Click += new System.EventHandler(this.butSchedule_Click);
			//
			// labelDay
			//
			this.labelDay.Location = new System.Drawing.Point(8, 52);
			this.labelDay.Name = "labelDay";
			this.labelDay.Size = new System.Drawing.Size(40, 23);
			this.labelDay.TabIndex = 1;
			this.labelDay.Text = "Day";
			this.labelDay.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// comboDay
			//
			this.comboDay.Location = new System.Drawing.Point(54, 52);
			this.comboDay.Name = "comboDay";
			this.comboDay.Size = new System.Drawing.Size(264, 23);
			this.comboDay.TabIndex = 2;
			this.comboDay.SelectionChangeCommitted += new System.EventHandler(this.comboDay_SelectionChangeCommitted);
			//
			// labelSort
			//
			this.labelSort.Location = new System.Drawing.Point(334, 52);
			this.labelSort.Name = "labelSort";
			this.labelSort.Size = new System.Drawing.Size(64, 23);
			this.labelSort.TabIndex = 3;
			this.labelSort.Text = "Order by";
			this.labelSort.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// comboSort
			//
			this.comboSort.Location = new System.Drawing.Point(404, 52);
			this.comboSort.Name = "comboSort";
			this.comboSort.Size = new System.Drawing.Size(128, 23);
			this.comboSort.TabIndex = 4;
			this.comboSort.SelectionChangeCommitted += new System.EventHandler(this.comboSort_SelectionChangeCommitted);
			//
			// gridMain
			//
			this.gridMain.Anchor = (System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.gridMain.Location = new System.Drawing.Point(8, 83);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(1204, 545);
			this.gridMain.TabIndex = 5;
			this.gridMain.SelectionMode = OpenPmsDental.UI.GridSelectionMode.OneRow;
			this.gridMain.Title = "Appointments";
			this.gridMain.TranslationName = "TableScheduleCopy";
			//
			// labelAlerts
			//
			this.labelAlerts.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
			this.labelAlerts.Location = new System.Drawing.Point(8, 632);
			this.labelAlerts.Name = "labelAlerts";
			this.labelAlerts.Size = new System.Drawing.Size(1204, 20);
			this.labelAlerts.TabIndex = 6;
			this.labelAlerts.Text = "";
			this.labelAlerts.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// butPrint
			//
			this.butPrint.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left);
			this.butPrint.Location = new System.Drawing.Point(8, 660);
			this.butPrint.Name = "butPrint";
			this.butPrint.Size = new System.Drawing.Size(80, 24);
			this.butPrint.TabIndex = 7;
			this.butPrint.Text = "&Print";
			this.butPrint.Click += new System.EventHandler(this.butPrint_Click);
			//
			// butClose
			//
			this.butClose.Anchor = (System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right);
			this.butClose.Location = new System.Drawing.Point(1132, 660);
			this.butClose.Name = "butClose";
			this.butClose.Size = new System.Drawing.Size(80, 24);
			this.butClose.TabIndex = 8;
			this.butClose.Text = "&Close";
			this.butClose.Click += new System.EventHandler(this.butClose_Click);
			//
			// FormScheduleCopy
			//
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			this.ClientSize = new System.Drawing.Size(1220, 692);
			this.Controls.Add(this.panelWarning);
			this.Controls.Add(this.labelDay);
			this.Controls.Add(this.comboDay);
			this.Controls.Add(this.labelSort);
			this.Controls.Add(this.comboSort);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.labelAlerts);
			this.Controls.Add(this.butPrint);
			this.Controls.Add(this.butClose);
			this.Name = "FormScheduleCopy";
			this.Text = "Schedule Copy";
			this.Load += new System.EventHandler(this.FormScheduleCopy_Load);
			this.panelWarning.ResumeLayout(false);
			this.ResumeLayout(false);
		}

		#endregion

		private System.Windows.Forms.Panel panelWarning;
		private System.Windows.Forms.Label labelWarning;
		private OpenPmsDental.UI.Button butSchedule;
		private System.Windows.Forms.Label labelDay;
		private OpenPmsDental.UI.ComboBox comboDay;
		private System.Windows.Forms.Label labelSort;
		private OpenPmsDental.UI.ComboBox comboSort;
		private OpenPmsDental.UI.GridOD gridMain;
		private System.Windows.Forms.Label labelAlerts;
		private OpenPmsDental.UI.Button butPrint;
		private OpenPmsDental.UI.Button butClose;
	}
}
