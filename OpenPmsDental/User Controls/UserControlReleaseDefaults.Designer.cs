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
			this.labelShared = new System.Windows.Forms.Label();
			this.labelOps = new System.Windows.Forms.Label();
			this.comboOps = new OpenPmsDental.UI.ComboBox();
			this.labelOpsHint = new System.Windows.Forms.Label();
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
			this.groupReleases.Controls.Add(this.labelOps);
			this.groupReleases.Controls.Add(this.comboOps);
			this.groupReleases.Controls.Add(this.labelOpsHint);
			this.groupReleases.Controls.Add(this.labelTimes);
			this.groupReleases.Controls.Add(this.textTimes);
			this.groupReleases.Controls.Add(this.labelTimesHint);
			this.groupReleases.Controls.Add(this.labelLatest);
			this.groupReleases.Controls.Add(this.textLatest);
			this.groupReleases.Controls.Add(this.labelLatestUnit);
			this.groupReleases.Controls.Add(this.labelShared);
			this.groupReleases.Controls.Add(this.gridRules);
			this.groupReleases.Location = new System.Drawing.Point(8, 8);
			this.groupReleases.Name = "groupReleases";
			this.groupReleases.Size = new System.Drawing.Size(850, 400);
			this.groupReleases.TabIndex = 0;
			this.groupReleases.Text = "Online scheduling releases";
			//
			// labelIntro
			//
			this.labelIntro.Location = new System.Drawing.Point(8, 22);
			this.labelIntro.Name = "labelIntro";
			this.labelIntro.Size = new System.Drawing.Size(834, 32);
			this.labelIntro.TabIndex = 0;
			this.labelIntro.Text = "This provider\'s defaults for scheduling releases: a release made without operatories, times or a latest date takes them, by hand or by an automatic rule. One set for the provider: Save writes it into every online booking rule set below, with the provider (Patient Services Setup).";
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
			this.gridRules.Location = new System.Drawing.Point(8, 268);
			this.gridRules.Name = "gridRules";
			this.gridRules.Size = new System.Drawing.Size(834, 124);
			this.gridRules.TabIndex = 14;
			this.gridRules.Title = "Rule sets covering this provider";
			this.gridRules.TranslationName = "TableReleaseDefaults";
			//
			// labelShared
			//
			this.labelShared.Location = new System.Drawing.Point(8, 224);
			this.labelShared.Name = "labelShared";
			this.labelShared.Size = new System.Drawing.Size(834, 36);
			this.labelShared.TabIndex = 13;
			this.labelShared.Text = "Every rule set below holds these defaults.";
			//
			// labelOps
			//
			this.labelOps.Location = new System.Drawing.Point(8, 58);
			this.labelOps.Name = "labelOps";
			this.labelOps.Size = new System.Drawing.Size(104, 23);
			this.labelOps.TabIndex = 2;
			this.labelOps.Text = "Operatories";
			this.labelOps.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// comboOps
			//
			this.comboOps.Location = new System.Drawing.Point(118, 58);
			this.comboOps.Name = "comboOps";
			this.comboOps.SelectionModeMulti = true;
			this.comboOps.Size = new System.Drawing.Size(320, 23);
			this.comboOps.TabIndex = 3;
			this.comboOps.SelectionChangeCommitted += new System.EventHandler(this.Defaults_Changed);
			//
			// labelOpsHint
			//
			this.labelOpsHint.Location = new System.Drawing.Point(446, 58);
			this.labelOpsHint.Name = "labelOpsHint";
			this.labelOpsHint.Size = new System.Drawing.Size(396, 23);
			this.labelOpsHint.TabIndex = 4;
			this.labelOpsHint.Text = "Each rule set gets those of them it offers.";
			this.labelOpsHint.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// labelTimes
			//
			this.labelTimes.Location = new System.Drawing.Point(8, 85);
			this.labelTimes.Name = "labelTimes";
			this.labelTimes.Size = new System.Drawing.Size(104, 23);
			this.labelTimes.TabIndex = 5;
			this.labelTimes.Text = "Times";
			this.labelTimes.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textTimes
			//
			this.textTimes.AcceptsReturn = true;
			this.textTimes.Location = new System.Drawing.Point(118, 85);
			this.textTimes.MaxLength = 2000;
			this.textTimes.Multiline = true;
			this.textTimes.Name = "textTimes";
			this.textTimes.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.textTimes.Size = new System.Drawing.Size(320, 104);
			this.textTimes.TabIndex = 6;
			this.textTimes.Leave += new System.EventHandler(this.Defaults_Changed);
			//
			// labelTimesHint
			//
			this.labelTimesHint.Location = new System.Drawing.Point(446, 85);
			this.labelTimesHint.Name = "labelTimesHint";
			this.labelTimesHint.Size = new System.Drawing.Size(396, 104);
			this.labelTimesHint.TabIndex = 7;
			this.labelTimesHint.Text = "One per line: the days (Mo Tu We Th Fr Sa Su, or a range such as Mo-Fr; none for every day) and the hours, for example Mo-Fr 08:00-12:00. Empty: any time in the provider\'s schedule.";
			//
			// labelLatest
			//
			this.labelLatest.Location = new System.Drawing.Point(8, 197);
			this.labelLatest.Name = "labelLatest";
			this.labelLatest.Size = new System.Drawing.Size(104, 23);
			this.labelLatest.TabIndex = 8;
			this.labelLatest.Text = "Latest date";
			this.labelLatest.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			//
			// textLatest
			//
			this.textLatest.Location = new System.Drawing.Point(118, 197);
			this.textLatest.MaxLength = 3;
			this.textLatest.Name = "textLatest";
			this.textLatest.Size = new System.Drawing.Size(48, 23);
			this.textLatest.TabIndex = 9;
			this.textLatest.Leave += new System.EventHandler(this.Defaults_Changed);
			//
			// labelLatestUnit
			//
			this.labelLatestUnit.Location = new System.Drawing.Point(172, 197);
			this.labelLatestUnit.Name = "labelLatestUnit";
			this.labelLatestUnit.Size = new System.Drawing.Size(670, 23);
			this.labelLatestUnit.TabIndex = 10;
			this.labelLatestUnit.Text = "days after the release is made (blank: the rule set\'s)";
			this.labelLatestUnit.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			//
			// UserControlReleaseDefaults
			//
			this.Controls.Add(this.groupReleases);
			this.Name = "UserControlReleaseDefaults";
			this.Size = new System.Drawing.Size(866, 416);
			this.groupReleases.ResumeLayout(false);
			this.groupReleases.PerformLayout();
			this.ResumeLayout(false);
		}
		#endregion

		private OpenPmsDental.UI.GroupBox groupReleases;
		private System.Windows.Forms.Label labelIntro;
		private System.Windows.Forms.Label labelMessage;
		private OpenPmsDental.UI.GridOD gridRules;
		private System.Windows.Forms.Label labelShared;
		private System.Windows.Forms.Label labelOps;
		private OpenPmsDental.UI.ComboBox comboOps;
		private System.Windows.Forms.Label labelOpsHint;
		private System.Windows.Forms.Label labelTimes;
		private System.Windows.Forms.TextBox textTimes;
		private System.Windows.Forms.Label labelTimesHint;
		private System.Windows.Forms.Label labelLatest;
		private System.Windows.Forms.TextBox textLatest;
		private System.Windows.Forms.Label labelLatestUnit;
	}
}
