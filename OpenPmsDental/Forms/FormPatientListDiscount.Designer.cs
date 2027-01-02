namespace OpenPmsDental{
	partial class FormPatientListDiscount {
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
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.SuspendLayout();
			// 
			// gridMain
			// 
			this.gridMain.AccessibleDescription = "";
			this.gridMain.AccessibleName = "";
			this.gridMain.AllowSortingByColumn = true;
			this.gridMain.Location = new System.Drawing.Point(8, 8);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(501, 618);
			this.gridMain.TabIndex = 4;
			this.gridMain.Tag = "";
			this.gridMain.Title = "Patients (double-click a name to go to the patient)";
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			// 
			// FormPatientListDiscount
			// 
			this.ClientSize = new System.Drawing.Size(517, 634);
			this.Controls.Add(this.gridMain);
			this.Name = "FormPatientListDiscount";
			this.Text = "Patient List";
			this.Load += new System.EventHandler(this.FormPatientListDiscount_Load);
			this.ResumeLayout(false);

		}

		#endregion
		private UI.GridOD gridMain;
	}
}