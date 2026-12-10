// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
namespace OpenPmsDental {
	partial class UserControlReleaseDefaults {
		private System.ComponentModel.IContainer components = null;

		#region Component Designer generated code
		private void InitializeComponent() {
			this.groupReleases = new OpenPmsDental.UI.GroupBox();
			this.labelIntro = new System.Windows.Forms.Label();
			this.labelMessage = new System.Windows.Forms.Label();
			this.gridRules = new OpenPmsDental.UI.GridOD();
			this.labelEditing = new System.Windows.Forms.Label();
			this.labelOps = new System.Windows.Forms.Label();
			this.comboOps = new OpenPmsDental.UI.ComboBox();
			this.labelTimes = new System.Windows.Forms.Label();
			this.textTimes = new System.Windows.Forms.TextBox();
			this.labelTimesHint = new System.Windows.Forms.Label();
			this.labelLatest = new System.Windows.Forms.Label();
			this.textLatest = new System.Windows.Forms.TextBox();
			this.labelLatestUnit = new System.Windows.Forms.Label();
			this.groupReleases.SuspendLayout();
			this.SuspendLayout();
			//
			// groupReleases
			//
			this.groupReleases.Controls.Add(this.labelIntro);
			this.groupReleases.Controls.Add(this.labelMessage);
			this.groupReleases.Controls.Add(this.gridRules);
			this.groupReleases.Controls.Add(this.labelEditing);
			this.groupReleases.Controls.Add(this.labelOps);
			this.groupReleases.Controls.Add(this.comboOps);
			this.groupReleases.Controls.Add(this.labelTimes);
			this.groupReleases.Controls.Add(this.textTimes);
			this.groupReleases.Controls.Add(this.labelTimesHint);
			this.groupReleases.Controls.Add(this.labelLatest);
			this.groupReleases.Controls.Add(this.textLatest);
			this.groupReleases.Controls.Add(this.labelLatestUnit);
			this.groupReleases.Location = new System.Drawing.Point(8, 8);
			this.groupReleases.Name = "groupReleases";
			this.groupReleases.Size = new System.Drawing.Size(850, 392);
			this.groupReleases.TabIndex = 0;
			this.groupReleases.Text = "Online scheduling releases";
			//
			// labelIntro
			//
			this.labelIntro.Location = new System.Drawing.Point(8, 22);
			this.labelIntro.Name = "labelIntro";
			this.labelIntro.Size = new System.Drawing.Size(834, 32);
			this.labelIntro.TabIndex = 0;
			this.labelIntro.Text = "This provider\'s defaults for scheduling releases: a release made without operatories or times takes them, an automatic release all three. The OpenPMS API keeps them in each online booking rule set that covers the provider; Save saves them with the provider (Patient Services Setup).";
			//
			// labelMessage
			//
			this.labelMessage.Location = new System.Drawing.Point(8, 58);
			this.labelMessage.Name = "labelMessage";
			this.labelMessage.Size = new System.Drawing.Size(834, 46);
			this.labelMessage.TabIndex = 1;
			this.labelMessage.Visible = false;
			//
			// gridRules
			//
			this.gridRules.Location = new System.Drawing.Point(8, 58);
			this.gridRules.Name = "gridRules";
			this.gridRules.Size = new System.Drawing.Size(834, 124);
			this.gridRules.TabIndex = 2;
			this.gridRules.Title = "Rule sets covering this provider";
			this.gridRules.TranslationName = "TableReleaseDefaults";
			this.gridRules.SelectionCommitted += new System.EventHandler(this.gridRules_SelectionCommitted);
			//
			// labelEditing
			//
			this.labelEditing.Location = new System.Drawing.Point(8, 190);
			this.labelEditing.Name = "labelEditing";
			this.labelEditing.Size = new System.Drawing.Size(834, 23);
			this.labelEditing.TabIndex = 3;
			this.labelEditing.Text = "The defaults in the rule set selected";
			this.labelEditing.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelOps
			//
			this.labelOps.Location = new System.Drawing.Point(8, 217);
			this.labelOps.Name = "labelOps";
			this.labelOps.Size = new System.Drawing.Size(104, 23);
			this.labelOps.TabIndex = 4;
			this.labelOps.Text = "Operatories";
			this.labelOps.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboOps
			//
			this.comboOps.Location = new System.Drawing.Point(118, 217);
			this.comboOps.Name = "comboOps";
			this.comboOps.SelectionModeMulti = true;
			this.comboOps.Size = new System.Drawing.Size(320, 23);
			this.comboOps.TabIndex = 5;
			this.comboOps.SelectionChangeCommitted += new System.EventHandler(this.Defaults_Changed);
			//
			// labelTimes
			//
			this.labelTimes.Location = new System.Drawing.Point(8, 244);
			this.labelTimes.Name = "labelTimes";
			this.labelTimes.Size = new System.Drawing.Size(104, 23);
			this.labelTimes.TabIndex = 6;
			this.labelTimes.Text = "Times";
			this.labelTimes.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textTimes
			//
			this.textTimes.AcceptsReturn = true;
			this.textTimes.Location = new System.Drawing.Point(118, 244);
			this.textTimes.MaxLength = 2000;
			this.textTimes.Multiline = true;
			this.textTimes.Name = "textTimes";
			this.textTimes.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textTimes.Size = new System.Drawing.Size(320, 104);
			this.textTimes.TabIndex = 7;
			this.textTimes.Leave += new System.EventHandler(this.Defaults_Changed);
			//
			// labelTimesHint
			//
			this.labelTimesHint.Location = new System.Drawing.Point(446, 244);
			this.labelTimesHint.Name = "labelTimesHint";
			this.labelTimesHint.Size = new System.Drawing.Size(396, 104);
			this.labelTimesHint.TabIndex = 8;
			this.labelTimesHint.Text = "One per line: the days (Mo Tu We Th Fr Sa Su, or a range such as Mo-Fr; none for every day) and the hours, for example Mo-Fr 08:00-12:00. Empty: any time in the provider\'s schedule.";
			//
			// labelLatest
			//
			this.labelLatest.Location = new System.Drawing.Point(8, 356);
			this.labelLatest.Name = "labelLatest";
			this.labelLatest.Size = new System.Drawing.Size(104, 23);
			this.labelLatest.TabIndex = 9;
			this.labelLatest.Text = "Latest date";
			this.labelLatest.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textLatest
			//
			this.textLatest.Location = new System.Drawing.Point(118, 356);
			this.textLatest.MaxLength = 3;
			this.textLatest.Name = "textLatest";
			this.textLatest.Size = new System.Drawing.Size(48, 23);
			this.textLatest.TabIndex = 10;
			this.textLatest.Leave += new System.EventHandler(this.Defaults_Changed);
			//
			// labelLatestUnit
			//
			this.labelLatestUnit.Location = new System.Drawing.Point(172, 356);
			this.labelLatestUnit.Name = "labelLatestUnit";
			this.labelLatestUnit.Size = new System.Drawing.Size(670, 23);
			this.labelLatestUnit.TabIndex = 11;
			this.labelLatestUnit.Text = "days after the release is made (blank: the rule set\'s)";
			this.labelLatestUnit.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// UserControlReleaseDefaults
			//
			this.Controls.Add(this.groupReleases);
			this.Name = "UserControlReleaseDefaults";
			this.Size = new System.Drawing.Size(866, 408);
			this.groupReleases.ResumeLayout(false);
			this.groupReleases.PerformLayout();
			this.ResumeLayout(false);
		}
		#endregion

		private OpenPmsDental.UI.GroupBox groupReleases;
		private System.Windows.Forms.Label labelIntro;
		private System.Windows.Forms.Label labelMessage;
		private OpenPmsDental.UI.GridOD gridRules;
		private System.Windows.Forms.Label labelEditing;
		private System.Windows.Forms.Label labelOps;
		private OpenPmsDental.UI.ComboBox comboOps;
		private System.Windows.Forms.Label labelTimes;
		private System.Windows.Forms.TextBox textTimes;
		private System.Windows.Forms.Label labelTimesHint;
		private System.Windows.Forms.Label labelLatest;
		private System.Windows.Forms.TextBox textLatest;
		private System.Windows.Forms.Label labelLatestUnit;
	}
}
