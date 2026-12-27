using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormTimeCardSetup {
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		protected override void Dispose(bool disposing) {
			if(disposing) {
				if(components != null) {
					components.Dispose();
				}
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code
		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent() {
			this.checkTimeCardADP = new OpenPmsDental.UI.CheckBox();
			this.checkTimeCardUseLocal = new OpenPmsDental.UI.CheckBox();
			this.labelClockEventAllowBreak = new System.Windows.Forms.Label();
			this.checkClockEventAllowBreak = new OpenPmsDental.UI.CheckBox();
			this.comboOvertimeFirstDayOfWeek = new OpenPmsDental.UI.ComboBox();
			this.labelOvertimeFirstDayOfWeek = new System.Windows.Forms.Label();
			this.checkUseDecimal = new OpenPmsDental.UI.CheckBox();
			this.groupBox1 = new OpenPmsDental.UI.GroupBox();
			this.checkShowSeconds = new OpenPmsDental.UI.CheckBox();
			this.checkAdjOverBreaks = new OpenPmsDental.UI.CheckBox();
			this.butAddRule = new OpenPmsDental.UI.Button();
			this.gridRules = new OpenPmsDental.UI.GridOD();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.butAdd = new OpenPmsDental.UI.Button();
			this.label2 = new System.Windows.Forms.Label();
			this.textADPCompanyCode = new System.Windows.Forms.TextBox();
			this.butGenerate = new OpenPmsDental.UI.Button();
			this.butDelete = new OpenPmsDental.UI.Button();
			this.checkHideOlder = new OpenPmsDental.UI.CheckBox();
			this.butDeleteRules = new OpenPmsDental.UI.Button();
			this.labelADPRunIID = new System.Windows.Forms.Label();
			this.textADPRunIID = new System.Windows.Forms.TextBox();
			this.groupBox1.SuspendLayout();
			this.SuspendLayout();
			// 
			// checkUseDecimal
			// 
			this.checkUseDecimal.Location = new System.Drawing.Point(8, 23);
			this.checkUseDecimal.Name = "checkUseDecimal";
			this.checkUseDecimal.Size = new System.Drawing.Size(266, 20);
			this.checkUseDecimal.TabIndex = 12;
			this.checkUseDecimal.Text = "Use decimal format rather than colon format";
			this.checkUseDecimal.Click += new System.EventHandler(this.checkUseDecimal_Click);
			// 
			// labelOvertimeFirstDayOfWeek
			// 
			this.labelOvertimeFirstDayOfWeek.Location = new System.Drawing.Point(24, 95);
			this.labelOvertimeFirstDayOfWeek.Name = "labelOvertimeFirstDayOfWeek";
			this.labelOvertimeFirstDayOfWeek.Size = new System.Drawing.Size(218, 23);
			this.labelOvertimeFirstDayOfWeek.TabIndex = 15;
			this.labelOvertimeFirstDayOfWeek.Text = "Time Card first day of week for overtime";
			this.labelOvertimeFirstDayOfWeek.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// comboOvertimeFirstDayOfWeek
			// 
			this.comboOvertimeFirstDayOfWeek.Location = new System.Drawing.Point(248, 95);
			this.comboOvertimeFirstDayOfWeek.Name = "comboOvertimeFirstDayOfWeek";
			this.comboOvertimeFirstDayOfWeek.Size = new System.Drawing.Size(124, 23);
			this.comboOvertimeFirstDayOfWeek.TabIndex = 16;
			this.comboOvertimeFirstDayOfWeek.SelectionChangeCommitted += new System.EventHandler(this.comboOvertimeFirstDayOfWeek_SelectionChangeCommitted);
			// 
			// checkClockEventAllowBreak
			// 
			this.checkClockEventAllowBreak.Location = new System.Drawing.Point(392, 23);
			this.checkClockEventAllowBreak.Name = "checkClockEventAllowBreak";
			this.checkClockEventAllowBreak.Size = new System.Drawing.Size(177, 20);
			this.checkClockEventAllowBreak.TabIndex = 17;
			this.checkClockEventAllowBreak.Text = "Allow paid 30 minute breaks";
			this.checkClockEventAllowBreak.Click += new System.EventHandler(this.checkClockEventAllowBreak_Click);
			// 
			// labelClockEventAllowBreak
			// 
			this.labelClockEventAllowBreak.Location = new System.Drawing.Point(408, 43);
			this.labelClockEventAllowBreak.Name = "labelClockEventAllowBreak";
			this.labelClockEventAllowBreak.Size = new System.Drawing.Size(286, 32);
			this.labelClockEventAllowBreak.TabIndex = 18;
			this.labelClockEventAllowBreak.Text = "Before you change this, clock everyone out and make the time card adjustments.";
			// 
			// checkTimeCardUseLocal
			// 
			this.checkTimeCardUseLocal.Location = new System.Drawing.Point(392, 79);
			this.checkTimeCardUseLocal.Name = "checkTimeCardUseLocal";
			this.checkTimeCardUseLocal.Size = new System.Drawing.Size(162, 20);
			this.checkTimeCardUseLocal.TabIndex = 19;
			this.checkTimeCardUseLocal.Text = "Time Cards use local time";
			this.checkTimeCardUseLocal.Click += new System.EventHandler(this.checkTimeCardUseLocal_Click);
			// 
			// groupBox1
			// 
			this.groupBox1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.groupBox1.Controls.Add(this.checkTimeCardUseLocal);
			this.groupBox1.Controls.Add(this.labelClockEventAllowBreak);
			this.groupBox1.Controls.Add(this.checkClockEventAllowBreak);
			this.groupBox1.Controls.Add(this.comboOvertimeFirstDayOfWeek);
			this.groupBox1.Controls.Add(this.labelOvertimeFirstDayOfWeek);
			this.groupBox1.Controls.Add(this.checkShowSeconds);
			this.groupBox1.Controls.Add(this.checkAdjOverBreaks);
			this.groupBox1.Controls.Add(this.checkUseDecimal);
			this.groupBox1.Location = new System.Drawing.Point(299, 591);
			this.groupBox1.Name = "groupBox1";
			this.groupBox1.Size = new System.Drawing.Size(702, 126);
			this.groupBox1.TabIndex = 14;
			this.groupBox1.TabStop = false;
			this.groupBox1.Text = "Options";
			// 
			// checkShowSeconds
			// 
			this.checkShowSeconds.Location = new System.Drawing.Point(8, 71);
			this.checkShowSeconds.Name = "checkShowSeconds";
			this.checkShowSeconds.Size = new System.Drawing.Size(302, 20);
			this.checkShowSeconds.TabIndex = 14;
			this.checkShowSeconds.Text = "Use seconds on time card when using colon format";
			this.checkShowSeconds.Click += new System.EventHandler(this.checkShowSeconds_Click);
			// 
			// checkAdjOverBreaks
			// 
			this.checkAdjOverBreaks.Location = new System.Drawing.Point(8, 47);
			this.checkAdjOverBreaks.Name = "checkAdjOverBreaks";
			this.checkAdjOverBreaks.Size = new System.Drawing.Size(364, 20);
			this.checkAdjOverBreaks.TabIndex = 13;
			this.checkAdjOverBreaks.Text = "Calc Daily button makes adjustments if breaks over 30 minutes.";
			this.checkAdjOverBreaks.Click += new System.EventHandler(this.checkAdjOverBreaks_Click);
			// 
			// butAddRule
			// 
			this.butAddRule.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butAddRule.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butAddRule.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butAddRule.Location = new System.Drawing.Point(299, 559);
			this.butAddRule.Name = "butAddRule";
			this.butAddRule.Size = new System.Drawing.Size(80, 24);
			this.butAddRule.TabIndex = 15;
			this.butAddRule.Text = "Add";
			this.butAddRule.Click += new System.EventHandler(this.butAddRule_Click);
			// 
			// gridRules
			// 
			this.gridRules.AllowSortingByColumn = true;
			this.gridRules.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridRules.HasAutoWrappedHeaders = true;
			this.gridRules.HasMultilineHeaders = true;
			this.gridRules.Location = new System.Drawing.Point(299, 32);
			this.gridRules.Name = "gridRules";
			this.gridRules.SelectionMode = OpenPmsDental.UI.GridSelectionMode.MultiExtended;
			this.gridRules.Size = new System.Drawing.Size(702, 523);
			this.gridRules.TabIndex = 13;
			this.gridRules.Title = "Rules";
			this.gridRules.TranslationName = "FormTimeCardSetup";
			this.gridRules.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridRules_CellDoubleClick);
			// 
			// gridMain
			// 
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left)));
			this.gridMain.Location = new System.Drawing.Point(19, 32);
			this.gridMain.Name = "gridMain";
			this.gridMain.SelectionMode = OpenPmsDental.UI.GridSelectionMode.MultiExtended;
			this.gridMain.Size = new System.Drawing.Size(272, 523);
			this.gridMain.TabIndex = 11;
			this.gridMain.Title = "Pay Periods";
			this.gridMain.TranslationName = "TablePayPeriods";
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			// 
			// butAdd
			// 
			this.butAdd.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butAdd.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butAdd.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butAdd.Location = new System.Drawing.Point(19, 559);
			this.butAdd.Name = "butAdd";
			this.butAdd.Size = new System.Drawing.Size(88, 24);
			this.butAdd.TabIndex = 10;
			this.butAdd.Text = "&Add One";
			this.butAdd.Click += new System.EventHandler(this.butAdd_Click);
			// 
			// label2
			// 
			this.label2.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.label2.Location = new System.Drawing.Point(13, 641);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(120, 23);
			this.label2.TabIndex = 17;
			this.label2.Text = "ADP Company Code";
			this.label2.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textADPCompanyCode
			// 
			this.textADPCompanyCode.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.textADPCompanyCode.Location = new System.Drawing.Point(139, 641);
			this.textADPCompanyCode.Name = "textADPCompanyCode";
			this.textADPCompanyCode.Size = new System.Drawing.Size(96, 23);
			this.textADPCompanyCode.TabIndex = 16;
			// 
			// butGenerate
			// 
			this.butGenerate.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butGenerate.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butGenerate.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butGenerate.Location = new System.Drawing.Point(19, 587);
			this.butGenerate.Name = "butGenerate";
			this.butGenerate.Size = new System.Drawing.Size(114, 23);
			this.butGenerate.TabIndex = 18;
			this.butGenerate.Text = "Generate Many";
			this.butGenerate.UseVisualStyleBackColor = true;
			this.butGenerate.Click += new System.EventHandler(this.butGenerate_Click);
			// 
			// butDelete
			// 
			this.butDelete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butDelete.Icon = OpenPmsDental.UI.EnumIcons.DeleteX;
			this.butDelete.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butDelete.Location = new System.Drawing.Point(179, 559);
			this.butDelete.Name = "butDelete";
			this.butDelete.Size = new System.Drawing.Size(112, 24);
			this.butDelete.TabIndex = 19;
			this.butDelete.Text = "Delete Selected";
			this.butDelete.Click += new System.EventHandler(this.butDelete_Click);
			// 
			// checkHideOlder
			// 
			this.checkHideOlder.Checked = true;
			this.checkHideOlder.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkHideOlder.Location = new System.Drawing.Point(19, 8);
			this.checkHideOlder.Name = "checkHideOlder";
			this.checkHideOlder.Size = new System.Drawing.Size(229, 20);
			this.checkHideOlder.TabIndex = 20;
			this.checkHideOlder.Text = "Hide pay periods older than 6 months";
			this.checkHideOlder.CheckedChanged += new System.EventHandler(this.checkHideOlder_CheckedChanged);
			// 
			// butDeleteRules
			// 
			this.butDeleteRules.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butDeleteRules.Icon = OpenPmsDental.UI.EnumIcons.DeleteX;
			this.butDeleteRules.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butDeleteRules.Location = new System.Drawing.Point(889, 559);
			this.butDeleteRules.Name = "butDeleteRules";
			this.butDeleteRules.Size = new System.Drawing.Size(112, 24);
			this.butDeleteRules.TabIndex = 21;
			this.butDeleteRules.Text = "Delete Selected";
			this.butDeleteRules.Click += new System.EventHandler(this.butDeleteRules_Click);
			// 
			// labelADPRunIID
			// 
			this.labelADPRunIID.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.labelADPRunIID.Location = new System.Drawing.Point(61, 614);
			this.labelADPRunIID.Name = "labelADPRunIID";
			this.labelADPRunIID.Size = new System.Drawing.Size(72, 23);
			this.labelADPRunIID.TabIndex = 23;
			this.labelADPRunIID.Text = "ADPRunIID";
			this.labelADPRunIID.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textADPRunIID
			// 
			this.textADPRunIID.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.textADPRunIID.Location = new System.Drawing.Point(139, 614);
			this.textADPRunIID.Name = "textADPRunIID";
			this.textADPRunIID.Size = new System.Drawing.Size(96, 23);
			this.textADPRunIID.TabIndex = 22;
			// 
			// checkTimeCardADP
			// 
			this.checkTimeCardADP.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.checkTimeCardADP.Location = new System.Drawing.Point(19, 668);
			this.checkTimeCardADP.Name = "checkTimeCardADP";
			this.checkTimeCardADP.Size = new System.Drawing.Size(223, 20);
			this.checkTimeCardADP.TabIndex = 24;
			this.checkTimeCardADP.Text = "ADP export includes employee name";
			this.checkTimeCardADP.Click += new System.EventHandler(this.checkTimeCardADP_Click);
			// 
			// FormTimeCardSetup
			// 
			this.ClientSize = new System.Drawing.Size(1020, 725);
			this.Controls.Add(this.checkTimeCardADP);
			this.Controls.Add(this.labelADPRunIID);
			this.Controls.Add(this.textADPRunIID);
			this.Controls.Add(this.butDeleteRules);
			this.Controls.Add(this.checkHideOlder);
			this.Controls.Add(this.butDelete);
			this.Controls.Add(this.butGenerate);
			this.Controls.Add(this.label2);
			this.Controls.Add(this.textADPCompanyCode);
			this.Controls.Add(this.butAddRule);
			this.Controls.Add(this.groupBox1);
			this.Controls.Add(this.gridRules);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.butAdd);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormTimeCardSetup";
			this.ShowInTaskbar = false;
			this.Text = "Time Card Setup";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormPayPeriods_FormClosing);
			this.Load += new System.EventHandler(this.FormPayPeriods_Load);
			this.groupBox1.ResumeLayout(false);
			this.ResumeLayout(false);
			this.PerformLayout();

		}
		#endregion

		private OpenPmsDental.UI.Button butAdd;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.CheckBox checkUseDecimal;
		private UI.GridOD gridRules;
		private OpenPmsDental.UI.GroupBox groupBox1;
		private OpenPmsDental.UI.Button butAddRule;
		private OpenPmsDental.UI.CheckBox checkAdjOverBreaks;
		private Label label2;
		private TextBox textADPCompanyCode;
		private OpenPmsDental.UI.CheckBox checkShowSeconds;
		private UI.Button butGenerate;
		private UI.Button butDelete;
		private OpenPmsDental.UI.CheckBox checkHideOlder;
		private UI.Button butDeleteRules;
		private Label labelADPRunIID;
		private TextBox textADPRunIID;
		private System.Windows.Forms.Label labelOvertimeFirstDayOfWeek;
		private UI.ComboBox comboOvertimeFirstDayOfWeek;
		private UI.CheckBox checkClockEventAllowBreak;
		private System.Windows.Forms.Label labelClockEventAllowBreak;
		private UI.CheckBox checkTimeCardUseLocal;
		private UI.CheckBox checkTimeCardADP;
	}
}
