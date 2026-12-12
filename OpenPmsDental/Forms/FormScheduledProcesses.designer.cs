namespace OpenPmsDental{
	partial class FormScheduledProcesses {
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
			this.butAdd = new OpenPmsDental.UI.Button();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.groupBoxInsVerifyChecks = new OpenPmsDental.UI.GroupBox();
			this.checkChangeEffectiveDates = new OpenPmsDental.UI.CheckBox();
			this.checkChangeInsHist = new OpenPmsDental.UI.CheckBox();
			this.checkCheckDeductable = new OpenPmsDental.UI.CheckBox();
			this.checkCheckAnnualMax = new OpenPmsDental.UI.CheckBox();
			this.checkCreateAdjustments = new OpenPmsDental.UI.CheckBox();
			this.labelInsCheck = new System.Windows.Forms.Label();
			this.labelBoxesNote = new System.Windows.Forms.Label();
			this.groupBoxInsVerifyChecks.SuspendLayout();
			this.SuspendLayout();
			// 
			// butAdd
			// 
			this.butAdd.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butAdd.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butAdd.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butAdd.Location = new System.Drawing.Point(560, 64);
			this.butAdd.Name = "butAdd";
			this.butAdd.Size = new System.Drawing.Size(75, 24);
			this.butAdd.TabIndex = 5;
			this.butAdd.Text = "&Add";
			this.butAdd.UseVisualStyleBackColor = true;
			this.butAdd.Click += new System.EventHandler(this.butAdd_Click);
			// 
			// gridMain
			// 
			this.gridMain.AllowSortingByColumn = true;
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.HScrollVisible = true;
			this.gridMain.Location = new System.Drawing.Point(8, 64);
			this.gridMain.Name = "gridMain";
			this.gridMain.Size = new System.Drawing.Size(544, 529);
			this.gridMain.TabIndex = 4;
			this.gridMain.Title = null;
			this.gridMain.TranslationName = "TableScheduledProcess";
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.GridMain_CellDoubleClick);
			// 
			// groupBoxInsVerifyChecks
			// 
			this.groupBoxInsVerifyChecks.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.groupBoxInsVerifyChecks.Controls.Add(this.checkChangeEffectiveDates);
			this.groupBoxInsVerifyChecks.Controls.Add(this.checkChangeInsHist);
			this.groupBoxInsVerifyChecks.Controls.Add(this.checkCheckDeductable);
			this.groupBoxInsVerifyChecks.Controls.Add(this.checkCheckAnnualMax);
			this.groupBoxInsVerifyChecks.Controls.Add(this.checkCreateAdjustments);
			this.groupBoxInsVerifyChecks.Location = new System.Drawing.Point(560, 96);
			this.groupBoxInsVerifyChecks.Name = "groupBoxInsVerifyChecks";
			this.groupBoxInsVerifyChecks.Size = new System.Drawing.Size(171, 147);
			this.groupBoxInsVerifyChecks.TabIndex = 6;
			this.groupBoxInsVerifyChecks.Text = "Ins Verify Batch Preferences";
			// 
			// checkChangeEffectiveDates
			// 
			this.checkChangeEffectiveDates.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkChangeEffectiveDates.Location = new System.Drawing.Point(8, 119);
			this.checkChangeEffectiveDates.Name = "checkChangeEffectiveDates";
			this.checkChangeEffectiveDates.Size = new System.Drawing.Size(148, 20);
			this.checkChangeEffectiveDates.TabIndex = 12;
			this.checkChangeEffectiveDates.Text = "Change Effective Dates";
			// 
			// checkChangeInsHist
			// 
			this.checkChangeInsHist.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkChangeInsHist.Location = new System.Drawing.Point(8, 95);
			this.checkChangeInsHist.Name = "checkChangeInsHist";
			this.checkChangeInsHist.Size = new System.Drawing.Size(125, 20);
			this.checkChangeInsHist.TabIndex = 11;
			this.checkChangeInsHist.Text = "Change Ins History";
			// 
			// checkCheckDeductable
			// 
			this.checkCheckDeductable.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkCheckDeductable.Location = new System.Drawing.Point(8, 47);
			this.checkCheckDeductable.Name = "checkCheckDeductable";
			this.checkCheckDeductable.RightToLeft = System.Windows.Forms.RightToLeft.No;
			this.checkCheckDeductable.Size = new System.Drawing.Size(118, 20);
			this.checkCheckDeductable.TabIndex = 10;
			this.checkCheckDeductable.Text = "Check Deductible";
			// 
			// checkCheckAnnualMax
			// 
			this.checkCheckAnnualMax.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkCheckAnnualMax.Location = new System.Drawing.Point(8, 71);
			this.checkCheckAnnualMax.Name = "checkCheckAnnualMax";
			this.checkCheckAnnualMax.Size = new System.Drawing.Size(124, 20);
			this.checkCheckAnnualMax.TabIndex = 9;
			this.checkCheckAnnualMax.Text = "Check Annual Max";
			// 
			// checkCreateAdjustments
			// 
			this.checkCreateAdjustments.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkCreateAdjustments.Location = new System.Drawing.Point(8, 23);
			this.checkCreateAdjustments.Name = "checkCreateAdjustments";
			this.checkCreateAdjustments.Size = new System.Drawing.Size(129, 20);
			this.checkCreateAdjustments.TabIndex = 8;
			this.checkCreateAdjustments.Text = "Create Adjustments";
			// 
			// labelInsCheck
			// 
			this.labelInsCheck.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelInsCheck.Location = new System.Drawing.Point(8, 8);
			this.labelInsCheck.Name = "labelInsCheck";
			this.labelInsCheck.Size = new System.Drawing.Size(727, 48);
			this.labelInsCheck.TabIndex = 0;
			this.labelInsCheck.Text = "Open PMS does not run these processes itself.";
			// 
			// labelBoxesNote
			// 
			this.labelBoxesNote.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.labelBoxesNote.Location = new System.Drawing.Point(560, 251);
			this.labelBoxesNote.Name = "labelBoxesNote";
			this.labelBoxesNote.Size = new System.Drawing.Size(171, 64);
			this.labelBoxesNote.TabIndex = 0;
			this.labelBoxesNote.Text = "The OpenPMS API does not create adjustments or change insurance history yet.";
			this.labelBoxesNote.Visible = false;
			// 
			// FormScheduledProcesses
			// 
			this.ClientSize = new System.Drawing.Size(743, 601);
			this.Controls.Add(this.labelBoxesNote);
			this.Controls.Add(this.labelInsCheck);
			this.Controls.Add(this.groupBoxInsVerifyChecks);
			this.Controls.Add(this.butAdd);
			this.Controls.Add(this.gridMain);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormScheduledProcesses";
			this.Text = "Scheduled Processes";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormScheduledProcesses_FormClosing);
			this.Load += new System.EventHandler(this.FormScheduledProcesses_Load);
			this.groupBoxInsVerifyChecks.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion
		private UI.GridOD gridMain;
		private UI.Button butAdd;
		private UI.GroupBox groupBoxInsVerifyChecks;
		private OpenPmsDental.UI.CheckBox checkCheckDeductable;
		private OpenPmsDental.UI.CheckBox checkCheckAnnualMax;
		private OpenPmsDental.UI.CheckBox checkCreateAdjustments;
		private OpenPmsDental.UI.CheckBox checkChangeInsHist;
		private OpenPmsDental.UI.CheckBox checkChangeEffectiveDates;
		private System.Windows.Forms.Label labelInsCheck;
		private System.Windows.Forms.Label labelBoxesNote;
	}
}