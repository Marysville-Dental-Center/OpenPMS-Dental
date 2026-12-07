// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
namespace OpenPmsDental {
	partial class UserControlSchedulingRelease {
		private System.ComponentModel.IContainer components = null;

		#region Component Designer generated code
		private void InitializeComponent() {
			this.labelChoice = new System.Windows.Forms.Label();
			this.comboChoice = new OpenPmsDental.UI.ComboBox();
			this.labelStateCaption = new System.Windows.Forms.Label();
			this.labelState = new System.Windows.Forms.Label();
			this.panelSelf = new System.Windows.Forms.Panel();
			this.labelOptions = new System.Windows.Forms.Label();
			this.butAddOption = new OpenPmsDental.UI.Button();
			this.butRemoveOption = new OpenPmsDental.UI.Button();
			this.gridOptions = new OpenPmsDental.UI.GridOD();
			this.labelPreview = new System.Windows.Forms.Label();
			this.labelEarliest = new System.Windows.Forms.Label();
			this.textEarliest = new OpenPmsDental.ValidDate();
			this.labelLatest = new System.Windows.Forms.Label();
			this.textLatest = new OpenPmsDental.ValidDate();
			this.labelOps = new System.Windows.Forms.Label();
			this.comboOps = new OpenPmsDental.UI.ComboBox();
			this.labelAfter = new System.Windows.Forms.Label();
			this.comboAfter = new OpenPmsDental.UI.ComboBox();
			this.textAfterMin = new OpenPmsDental.ValidNum();
			this.labelAfterTo = new System.Windows.Forms.Label();
			this.textAfterMax = new OpenPmsDental.ValidNum();
			this.labelAfterDays = new System.Windows.Forms.Label();
			this.labelNotePatient = new System.Windows.Forms.Label();
			this.textNotePatient = new System.Windows.Forms.TextBox();
			this.panelStaff = new System.Windows.Forms.Panel();
			this.labelUrgency = new System.Windows.Forms.Label();
			this.comboUrgency = new OpenPmsDental.UI.ComboBox();
			this.labelParts = new System.Windows.Forms.Label();
			this.checkMorning = new OpenPmsDental.UI.CheckBox();
			this.checkAfternoon = new OpenPmsDental.UI.CheckBox();
			this.checkEvening = new OpenPmsDental.UI.CheckBox();
			this.checkAssistant = new OpenPmsDental.UI.CheckBox();
			this.checkRecall = new OpenPmsDental.UI.CheckBox();
			this.labelStaffLatest = new System.Windows.Forms.Label();
			this.textStaffLatest = new OpenPmsDental.ValidDate();
			this.labelNoteStaff = new System.Windows.Forms.Label();
			this.textNoteStaff = new System.Windows.Forms.TextBox();
			this.checkNotify = new OpenPmsDental.UI.CheckBox();
			this.butHandToStaff = new OpenPmsDental.UI.Button();
			this.butWithdraw = new OpenPmsDental.UI.Button();
			this.panelSelf.SuspendLayout();
			this.panelStaff.SuspendLayout();
			this.SuspendLayout();
			//
			// labelChoice
			//
			this.labelChoice.Location = new System.Drawing.Point(8, 8);
			this.labelChoice.Name = "labelChoice";
			this.labelChoice.Size = new System.Drawing.Size(110, 23);
			this.labelChoice.TabIndex = 0;
			this.labelChoice.Text = "Scheduling";
			this.labelChoice.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboChoice
			//
			this.comboChoice.Location = new System.Drawing.Point(124, 8);
			this.comboChoice.Name = "comboChoice";
			this.comboChoice.Size = new System.Drawing.Size(302, 23);
			this.comboChoice.TabIndex = 1;
			this.comboChoice.SelectionChangeCommitted += new System.EventHandler(this.comboChoice_SelectionChangeCommitted);
			//
			// labelStateCaption
			//
			this.labelStateCaption.Location = new System.Drawing.Point(8, 35);
			this.labelStateCaption.Name = "labelStateCaption";
			this.labelStateCaption.Size = new System.Drawing.Size(110, 23);
			this.labelStateCaption.TabIndex = 2;
			this.labelStateCaption.Text = "State";
			this.labelStateCaption.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// labelState
			//
			this.labelState.Location = new System.Drawing.Point(124, 35);
			this.labelState.Name = "labelState";
			this.labelState.Size = new System.Drawing.Size(302, 23);
			this.labelState.TabIndex = 3;
			this.labelState.Text = "Not released";
			this.labelState.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// panelSelf
			//
			this.panelSelf.Controls.Add(this.labelOptions);
			this.panelSelf.Controls.Add(this.butAddOption);
			this.panelSelf.Controls.Add(this.butRemoveOption);
			this.panelSelf.Controls.Add(this.gridOptions);
			this.panelSelf.Controls.Add(this.labelPreview);
			this.panelSelf.Controls.Add(this.labelEarliest);
			this.panelSelf.Controls.Add(this.textEarliest);
			this.panelSelf.Controls.Add(this.labelLatest);
			this.panelSelf.Controls.Add(this.textLatest);
			this.panelSelf.Controls.Add(this.labelOps);
			this.panelSelf.Controls.Add(this.comboOps);
			this.panelSelf.Controls.Add(this.labelAfter);
			this.panelSelf.Controls.Add(this.comboAfter);
			this.panelSelf.Controls.Add(this.textAfterMin);
			this.panelSelf.Controls.Add(this.labelAfterTo);
			this.panelSelf.Controls.Add(this.textAfterMax);
			this.panelSelf.Controls.Add(this.labelAfterDays);
			this.panelSelf.Controls.Add(this.labelNotePatient);
			this.panelSelf.Controls.Add(this.textNotePatient);
			this.panelSelf.Location = new System.Drawing.Point(0, 62);
			this.panelSelf.Name = "panelSelf";
			this.panelSelf.Size = new System.Drawing.Size(434, 212);
			this.panelSelf.TabIndex = 4;
			//
			// labelOptions
			//
			this.labelOptions.Location = new System.Drawing.Point(8, 0);
			this.labelOptions.Name = "labelOptions";
			this.labelOptions.Size = new System.Drawing.Size(110, 23);
			this.labelOptions.TabIndex = 0;
			this.labelOptions.Text = "Options";
			this.labelOptions.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// butAddOption
			//
			this.butAddOption.Location = new System.Drawing.Point(43, 27);
			this.butAddOption.Name = "butAddOption";
			this.butAddOption.Size = new System.Drawing.Size(75, 24);
			this.butAddOption.TabIndex = 1;
			this.butAddOption.Text = "Add";
			this.butAddOption.Click += new System.EventHandler(this.butAddOption_Click);
			//
			// butRemoveOption
			//
			this.butRemoveOption.Location = new System.Drawing.Point(43, 54);
			this.butRemoveOption.Name = "butRemoveOption";
			this.butRemoveOption.Size = new System.Drawing.Size(75, 24);
			this.butRemoveOption.TabIndex = 2;
			this.butRemoveOption.Text = "Remove";
			this.butRemoveOption.Click += new System.EventHandler(this.butRemoveOption_Click);
			//
			// gridOptions
			//
			this.gridOptions.Location = new System.Drawing.Point(124, 0);
			this.gridOptions.Name = "gridOptions";
			this.gridOptions.Size = new System.Drawing.Size(302, 77);
			this.gridOptions.TabIndex = 3;
			this.gridOptions.Title = null;
			this.gridOptions.TitleVisible = false;
			this.gridOptions.TranslationName = "TableSchedulingOptions";
			this.gridOptions.CellLeave += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridOptions_CellLeave);
			//
			// labelPreview
			//
			this.labelPreview.Location = new System.Drawing.Point(124, 81);
			this.labelPreview.Name = "labelPreview";
			this.labelPreview.Size = new System.Drawing.Size(302, 23);
			this.labelPreview.TabIndex = 4;
			this.labelPreview.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelEarliest
			//
			this.labelEarliest.Location = new System.Drawing.Point(8, 108);
			this.labelEarliest.Name = "labelEarliest";
			this.labelEarliest.Size = new System.Drawing.Size(110, 23);
			this.labelEarliest.TabIndex = 5;
			this.labelEarliest.Text = "Earliest";
			this.labelEarliest.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textEarliest
			//
			this.textEarliest.Location = new System.Drawing.Point(124, 108);
			this.textEarliest.Name = "textEarliest";
			this.textEarliest.Size = new System.Drawing.Size(90, 23);
			this.textEarliest.TabIndex = 6;
			this.textEarliest.Leave += new System.EventHandler(this.Option_Changed);
			//
			// labelLatest
			//
			this.labelLatest.Location = new System.Drawing.Point(220, 108);
			this.labelLatest.Name = "labelLatest";
			this.labelLatest.Size = new System.Drawing.Size(50, 23);
			this.labelLatest.TabIndex = 7;
			this.labelLatest.Text = "Latest";
			this.labelLatest.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textLatest
			//
			this.textLatest.Location = new System.Drawing.Point(276, 108);
			this.textLatest.Name = "textLatest";
			this.textLatest.Size = new System.Drawing.Size(90, 23);
			this.textLatest.TabIndex = 8;
			this.textLatest.Leave += new System.EventHandler(this.Option_Changed);
			//
			// labelOps
			//
			this.labelOps.Location = new System.Drawing.Point(8, 135);
			this.labelOps.Name = "labelOps";
			this.labelOps.Size = new System.Drawing.Size(110, 23);
			this.labelOps.TabIndex = 9;
			this.labelOps.Text = "Operatories";
			this.labelOps.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboOps
			//
			this.comboOps.Location = new System.Drawing.Point(124, 135);
			this.comboOps.Name = "comboOps";
			this.comboOps.SelectionModeMulti = true;
			this.comboOps.Size = new System.Drawing.Size(302, 23);
			this.comboOps.TabIndex = 10;
			this.comboOps.SelectionChangeCommitted += new System.EventHandler(this.Option_Changed);
			//
			// labelAfter
			//
			this.labelAfter.Location = new System.Drawing.Point(8, 162);
			this.labelAfter.Name = "labelAfter";
			this.labelAfter.Size = new System.Drawing.Size(110, 23);
			this.labelAfter.TabIndex = 11;
			this.labelAfter.Text = "After visit";
			this.labelAfter.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboAfter
			//
			this.comboAfter.Location = new System.Drawing.Point(124, 162);
			this.comboAfter.Name = "comboAfter";
			this.comboAfter.Size = new System.Drawing.Size(150, 23);
			this.comboAfter.TabIndex = 12;
			this.comboAfter.SelectionChangeCommitted += new System.EventHandler(this.Option_Changed);
			//
			// textAfterMin
			//
			this.textAfterMin.Location = new System.Drawing.Point(280, 162);
			this.textAfterMin.MaxVal = 3650;
			this.textAfterMin.Name = "textAfterMin";
			this.textAfterMin.Size = new System.Drawing.Size(36, 23);
			this.textAfterMin.TabIndex = 13;
			this.textAfterMin.Leave += new System.EventHandler(this.Option_Changed);
			//
			// labelAfterTo
			//
			this.labelAfterTo.Location = new System.Drawing.Point(316, 162);
			this.labelAfterTo.Name = "labelAfterTo";
			this.labelAfterTo.Size = new System.Drawing.Size(22, 23);
			this.labelAfterTo.TabIndex = 14;
			this.labelAfterTo.Text = "to";
			this.labelAfterTo.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			//
			// textAfterMax
			//
			this.textAfterMax.Location = new System.Drawing.Point(338, 162);
			this.textAfterMax.MaxVal = 3650;
			this.textAfterMax.Name = "textAfterMax";
			this.textAfterMax.ShowZero = false;
			this.textAfterMax.Size = new System.Drawing.Size(36, 23);
			this.textAfterMax.TabIndex = 15;
			this.textAfterMax.Leave += new System.EventHandler(this.Option_Changed);
			//
			// labelAfterDays
			//
			this.labelAfterDays.Location = new System.Drawing.Point(380, 162);
			this.labelAfterDays.Name = "labelAfterDays";
			this.labelAfterDays.Size = new System.Drawing.Size(46, 23);
			this.labelAfterDays.TabIndex = 16;
			this.labelAfterDays.Text = "days";
			this.labelAfterDays.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelNotePatient
			//
			this.labelNotePatient.Location = new System.Drawing.Point(8, 189);
			this.labelNotePatient.Name = "labelNotePatient";
			this.labelNotePatient.Size = new System.Drawing.Size(110, 23);
			this.labelNotePatient.TabIndex = 17;
			this.labelNotePatient.Text = "Note to patient";
			this.labelNotePatient.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textNotePatient
			//
			this.textNotePatient.Location = new System.Drawing.Point(124, 189);
			this.textNotePatient.MaxLength = 500;
			this.textNotePatient.Name = "textNotePatient";
			this.textNotePatient.Size = new System.Drawing.Size(302, 23);
			this.textNotePatient.TabIndex = 18;
			//
			// panelStaff
			//
			this.panelStaff.Controls.Add(this.labelUrgency);
			this.panelStaff.Controls.Add(this.comboUrgency);
			this.panelStaff.Controls.Add(this.labelParts);
			this.panelStaff.Controls.Add(this.checkMorning);
			this.panelStaff.Controls.Add(this.checkAfternoon);
			this.panelStaff.Controls.Add(this.checkEvening);
			this.panelStaff.Controls.Add(this.checkAssistant);
			this.panelStaff.Controls.Add(this.checkRecall);
			this.panelStaff.Controls.Add(this.labelStaffLatest);
			this.panelStaff.Controls.Add(this.textStaffLatest);
			this.panelStaff.Location = new System.Drawing.Point(0, 62);
			this.panelStaff.Name = "panelStaff";
			this.panelStaff.Size = new System.Drawing.Size(434, 212);
			this.panelStaff.TabIndex = 5;
			this.panelStaff.Visible = false;
			//
			// labelUrgency
			//
			this.labelUrgency.Location = new System.Drawing.Point(8, 0);
			this.labelUrgency.Name = "labelUrgency";
			this.labelUrgency.Size = new System.Drawing.Size(110, 23);
			this.labelUrgency.TabIndex = 0;
			this.labelUrgency.Text = "Urgency";
			this.labelUrgency.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboUrgency
			//
			this.comboUrgency.Location = new System.Drawing.Point(124, 0);
			this.comboUrgency.Name = "comboUrgency";
			this.comboUrgency.Size = new System.Drawing.Size(150, 23);
			this.comboUrgency.TabIndex = 1;
			this.comboUrgency.SelectionChangeCommitted += new System.EventHandler(this.comboUrgency_SelectionChangeCommitted);
			//
			// labelParts
			//
			this.labelParts.Location = new System.Drawing.Point(8, 27);
			this.labelParts.Name = "labelParts";
			this.labelParts.Size = new System.Drawing.Size(110, 18);
			this.labelParts.TabIndex = 2;
			this.labelParts.Text = "Only";
			this.labelParts.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// checkMorning
			//
			this.checkMorning.Location = new System.Drawing.Point(124, 27);
			this.checkMorning.Name = "checkMorning";
			this.checkMorning.Size = new System.Drawing.Size(84, 18);
			this.checkMorning.TabIndex = 3;
			this.checkMorning.Text = "Mornings";
			//
			// checkAfternoon
			//
			this.checkAfternoon.Location = new System.Drawing.Point(214, 27);
			this.checkAfternoon.Name = "checkAfternoon";
			this.checkAfternoon.Size = new System.Drawing.Size(96, 18);
			this.checkAfternoon.TabIndex = 4;
			this.checkAfternoon.Text = "Afternoons";
			//
			// checkEvening
			//
			this.checkEvening.Location = new System.Drawing.Point(316, 27);
			this.checkEvening.Name = "checkEvening";
			this.checkEvening.Size = new System.Drawing.Size(84, 18);
			this.checkEvening.TabIndex = 5;
			this.checkEvening.Text = "Evenings";
			//
			// checkAssistant
			//
			this.checkAssistant.Location = new System.Drawing.Point(124, 49);
			this.checkAssistant.Name = "checkAssistant";
			this.checkAssistant.Size = new System.Drawing.Size(302, 18);
			this.checkAssistant.TabIndex = 6;
			this.checkAssistant.Text = "Needs an assistant";
			//
			// checkRecall
			//
			this.checkRecall.Location = new System.Drawing.Point(124, 71);
			this.checkRecall.Name = "checkRecall";
			this.checkRecall.Size = new System.Drawing.Size(302, 18);
			this.checkRecall.TabIndex = 7;
			this.checkRecall.Text = "With the next hygiene visit where possible";
			//
			// labelStaffLatest
			//
			this.labelStaffLatest.Location = new System.Drawing.Point(8, 93);
			this.labelStaffLatest.Name = "labelStaffLatest";
			this.labelStaffLatest.Size = new System.Drawing.Size(110, 23);
			this.labelStaffLatest.TabIndex = 8;
			this.labelStaffLatest.Text = "By";
			this.labelStaffLatest.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textStaffLatest
			//
			this.textStaffLatest.Location = new System.Drawing.Point(124, 93);
			this.textStaffLatest.Name = "textStaffLatest";
			this.textStaffLatest.Size = new System.Drawing.Size(90, 23);
			this.textStaffLatest.TabIndex = 9;
			//
			// labelNoteStaff
			//
			this.labelNoteStaff.Location = new System.Drawing.Point(8, 278);
			this.labelNoteStaff.Name = "labelNoteStaff";
			this.labelNoteStaff.Size = new System.Drawing.Size(110, 23);
			this.labelNoteStaff.TabIndex = 6;
			this.labelNoteStaff.Text = "Note to staff";
			this.labelNoteStaff.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textNoteStaff
			//
			this.textNoteStaff.Location = new System.Drawing.Point(124, 278);
			this.textNoteStaff.MaxLength = 1000;
			this.textNoteStaff.Name = "textNoteStaff";
			this.textNoteStaff.Size = new System.Drawing.Size(302, 23);
			this.textNoteStaff.TabIndex = 7;
			//
			// checkNotify
			//
			this.checkNotify.Location = new System.Drawing.Point(124, 308);
			this.checkNotify.Name = "checkNotify";
			this.checkNotify.Size = new System.Drawing.Size(125, 18);
			this.checkNotify.TabIndex = 8;
			this.checkNotify.Text = "Notify the patient";
			//
			// butHandToStaff
			//
			this.butHandToStaff.Location = new System.Drawing.Point(255, 305);
			this.butHandToStaff.Name = "butHandToStaff";
			this.butHandToStaff.Size = new System.Drawing.Size(90, 24);
			this.butHandToStaff.TabIndex = 9;
			this.butHandToStaff.Text = "Hand to staff";
			this.butHandToStaff.Click += new System.EventHandler(this.butHandToStaff_Click);
			//
			// butWithdraw
			//
			this.butWithdraw.Location = new System.Drawing.Point(351, 305);
			this.butWithdraw.Name = "butWithdraw";
			this.butWithdraw.Size = new System.Drawing.Size(75, 24);
			this.butWithdraw.TabIndex = 10;
			this.butWithdraw.Text = "Withdraw";
			this.butWithdraw.Click += new System.EventHandler(this.butWithdraw_Click);
			//
			// UserControlSchedulingRelease
			//
			this.Controls.Add(this.labelChoice);
			this.Controls.Add(this.comboChoice);
			this.Controls.Add(this.labelStateCaption);
			this.Controls.Add(this.labelState);
			this.Controls.Add(this.panelSelf);
			this.Controls.Add(this.panelStaff);
			this.Controls.Add(this.labelNoteStaff);
			this.Controls.Add(this.textNoteStaff);
			this.Controls.Add(this.checkNotify);
			this.Controls.Add(this.butHandToStaff);
			this.Controls.Add(this.butWithdraw);
			this.Name = "UserControlSchedulingRelease";
			this.Size = new System.Drawing.Size(434, 337);
			this.panelSelf.ResumeLayout(false);
			this.panelSelf.PerformLayout();
			this.panelStaff.ResumeLayout(false);
			this.panelStaff.PerformLayout();
			this.ResumeLayout(false);
		}
		#endregion

		private System.Windows.Forms.Label labelChoice;
		private OpenPmsDental.UI.ComboBox comboChoice;
		private System.Windows.Forms.Label labelStateCaption;
		private System.Windows.Forms.Label labelState;
		private System.Windows.Forms.Panel panelSelf;
		private System.Windows.Forms.Label labelOptions;
		private OpenPmsDental.UI.Button butAddOption;
		private OpenPmsDental.UI.Button butRemoveOption;
		private OpenPmsDental.UI.GridOD gridOptions;
		private System.Windows.Forms.Label labelPreview;
		private System.Windows.Forms.Label labelEarliest;
		private OpenPmsDental.ValidDate textEarliest;
		private System.Windows.Forms.Label labelLatest;
		private OpenPmsDental.ValidDate textLatest;
		private System.Windows.Forms.Label labelOps;
		private OpenPmsDental.UI.ComboBox comboOps;
		private System.Windows.Forms.Label labelAfter;
		private OpenPmsDental.UI.ComboBox comboAfter;
		private OpenPmsDental.ValidNum textAfterMin;
		private System.Windows.Forms.Label labelAfterTo;
		private OpenPmsDental.ValidNum textAfterMax;
		private System.Windows.Forms.Label labelAfterDays;
		private System.Windows.Forms.Label labelNotePatient;
		private System.Windows.Forms.TextBox textNotePatient;
		private System.Windows.Forms.Panel panelStaff;
		private System.Windows.Forms.Label labelUrgency;
		private OpenPmsDental.UI.ComboBox comboUrgency;
		private System.Windows.Forms.Label labelParts;
		private OpenPmsDental.UI.CheckBox checkMorning;
		private OpenPmsDental.UI.CheckBox checkAfternoon;
		private OpenPmsDental.UI.CheckBox checkEvening;
		private OpenPmsDental.UI.CheckBox checkAssistant;
		private OpenPmsDental.UI.CheckBox checkRecall;
		private System.Windows.Forms.Label labelStaffLatest;
		private OpenPmsDental.ValidDate textStaffLatest;
		private System.Windows.Forms.Label labelNoteStaff;
		private System.Windows.Forms.TextBox textNoteStaff;
		private OpenPmsDental.UI.CheckBox checkNotify;
		private OpenPmsDental.UI.Button butHandToStaff;
		private OpenPmsDental.UI.Button butWithdraw;
	}
}
