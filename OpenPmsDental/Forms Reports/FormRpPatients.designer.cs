using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormRpPatients {
		private System.ComponentModel.IContainer components=null;

		///<summary></summary>
		protected override void Dispose(bool disposing) {
			if(disposing) {
				if(components != null) {
					components.Dispose();
				}
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		private void InitializeComponent() {
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormRpPatients));
			this.butOK = new OpenPmsDental.UI.Button();
			this.tabPatients = new OpenPmsDental.UI.TabControl();
			this.tabData = new OpenPmsDental.UI.TabPage();
			this.listBoxRefType = new OpenPmsDental.UI.ListBox();
			this.label1 = new System.Windows.Forms.Label();
			this.textBox1 = new System.Windows.Forms.TextBox();
			this.labelReferredTo = new System.Windows.Forms.Label();
			this.listReferredToSelect = new OpenPmsDental.UI.ListBox();
			this.labelPatient = new System.Windows.Forms.Label();
			this.listPatientSelect = new OpenPmsDental.UI.ListBox();
			this.tabFilters = new OpenPmsDental.UI.TabPage();
			this.label2 = new System.Windows.Forms.Label();
			this.labelHelp = new System.Windows.Forms.Label();
			this.listBoxColumns = new OpenPmsDental.UI.ListBox();
			this.TextDate = new OpenPmsDental.ValidDate();
			this.TextValidAge = new OpenPmsDental.ValidNum();
			this.butDeleteFilter = new OpenPmsDental.UI.Button();
			this.butChangeFilter = new OpenPmsDental.UI.Button();
			this.listPrerequisites = new OpenPmsDental.UI.ListBox();
			this.butAddFilter = new OpenPmsDental.UI.Button();
			this.listConditions = new OpenPmsDental.UI.ListBox();
			this.TextBox = new System.Windows.Forms.TextBox();
			this.DropListFilter = new OpenPmsDental.UI.ComboBox();
			this.TextSQL = new System.Windows.Forms.TextBox();
			this.tabPatients.SuspendLayout();
			this.tabData.SuspendLayout();
			this.tabFilters.SuspendLayout();
			this.SuspendLayout();
			// 
			// butOK
			// 
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Enabled = false;
			this.butOK.Location = new System.Drawing.Point(879, 700);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(75, 26);
			this.butOK.TabIndex = 2;
			this.butOK.Text = "&OK";
			this.butOK.Click += new System.EventHandler(this.butOK_Click);
			// 
			// tabPatients
			// 
			this.tabPatients.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.tabPatients.Controls.Add(this.tabData);
			this.tabPatients.Controls.Add(this.tabFilters);
			this.tabPatients.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F);
			this.tabPatients.Location = new System.Drawing.Point(8, 8);
			this.tabPatients.Name = "tabPatients";
			this.tabPatients.Size = new System.Drawing.Size(946, 544);
			this.tabPatients.TabIndex = 1;
			// 
			// tabData
			// 
			this.tabData.Controls.Add(this.listBoxRefType);
			this.tabData.Controls.Add(this.label1);
			this.tabData.Controls.Add(this.textBox1);
			this.tabData.Controls.Add(this.labelReferredTo);
			this.tabData.Controls.Add(this.listReferredToSelect);
			this.tabData.Controls.Add(this.labelPatient);
			this.tabData.Controls.Add(this.listPatientSelect);
			this.tabData.Location = new System.Drawing.Point(2, 21);
			this.tabData.Name = "tabData";
			this.tabData.Size = new System.Drawing.Size(942, 521);
			this.tabData.TabIndex = 1;
			this.tabData.Text = "SELECT";
			// 
			// listBoxRefType
			// 
			this.listBoxRefType.Location = new System.Drawing.Point(220, 88);
			this.listBoxRefType.Name = "listBoxRefType";
			this.listBoxRefType.SelectionMode = OpenPmsDental.UI.SelectionMode.MultiExtended;
			this.listBoxRefType.Size = new System.Drawing.Size(120, 425);
			this.listBoxRefType.TabIndex = 16;
			this.listBoxRefType.Text = "listBoxOD1";
			this.listBoxRefType.SelectionChangeCommitted += new System.EventHandler(this.listBoxRefType_SelectionChangeCommitted);
			// 
			// label1
			// 
			this.label1.Location = new System.Drawing.Point(220, 66);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(120, 18);
			this.label1.TabIndex = 15;
			this.label1.Text = "Referral Type";
			this.label1.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// textBox1
			// 
			this.textBox1.BorderStyle = System.Windows.Forms.BorderStyle.None;
			this.textBox1.Location = new System.Drawing.Point(220, 24);
			this.textBox1.Multiline = true;
			this.textBox1.Name = "textBox1";
			this.textBox1.ReadOnly = true;
			this.textBox1.Size = new System.Drawing.Size(714, 38);
			this.textBox1.TabIndex = 13;
			this.textBox1.Text = resources.GetString("textBox1.Text");
			// 
			// labelReferredTo
			// 
			this.labelReferredTo.Location = new System.Drawing.Point(346, 66);
			this.labelReferredTo.Name = "labelReferredTo";
			this.labelReferredTo.Size = new System.Drawing.Size(168, 18);
			this.labelReferredTo.TabIndex = 8;
			this.labelReferredTo.Text = "Referred";
			this.labelReferredTo.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// listReferredToSelect
			// 
			this.listReferredToSelect.Location = new System.Drawing.Point(346, 88);
			this.listReferredToSelect.Name = "listReferredToSelect";
			this.listReferredToSelect.SelectionMode = OpenPmsDental.UI.SelectionMode.MultiExtended;
			this.listReferredToSelect.Size = new System.Drawing.Size(168, 425);
			this.listReferredToSelect.TabIndex = 7;
			this.listReferredToSelect.SelectedIndexChanged += new System.EventHandler(this.listReferredToSelect_SelectedIndexChanged);
			// 
			// labelPatient
			// 
			this.labelPatient.Location = new System.Drawing.Point(8, 8);
			this.labelPatient.Name = "labelPatient";
			this.labelPatient.Size = new System.Drawing.Size(170, 18);
			this.labelPatient.TabIndex = 4;
			this.labelPatient.Text = "Patient";
			this.labelPatient.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// listPatientSelect
			// 
			this.listPatientSelect.Location = new System.Drawing.Point(8, 28);
			this.listPatientSelect.Name = "listPatientSelect";
			this.listPatientSelect.SelectionMode = OpenPmsDental.UI.SelectionMode.MultiExtended;
			this.listPatientSelect.Size = new System.Drawing.Size(170, 485);
			this.listPatientSelect.TabIndex = 3;
			this.listPatientSelect.SelectedIndexChanged += new System.EventHandler(this.listPatientSelect_SelectedIndexChanged);
			// 
			// tabFilters
			// 
			this.tabFilters.Controls.Add(this.label2);
			this.tabFilters.Controls.Add(this.labelHelp);
			this.tabFilters.Controls.Add(this.listBoxColumns);
			this.tabFilters.Controls.Add(this.TextDate);
			this.tabFilters.Controls.Add(this.TextValidAge);
			this.tabFilters.Controls.Add(this.butDeleteFilter);
			this.tabFilters.Controls.Add(this.butChangeFilter);
			this.tabFilters.Controls.Add(this.listPrerequisites);
			this.tabFilters.Controls.Add(this.butAddFilter);
			this.tabFilters.Controls.Add(this.listConditions);
			this.tabFilters.Controls.Add(this.TextBox);
			this.tabFilters.Controls.Add(this.DropListFilter);
			this.tabFilters.Location = new System.Drawing.Point(2, 21);
			this.tabFilters.Name = "tabFilters";
			this.tabFilters.Size = new System.Drawing.Size(942, 521);
			this.tabFilters.TabIndex = 0;
			this.tabFilters.Text = "WHERE";
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(8, 8);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(123, 18);
			this.label2.TabIndex = 14;
			this.label2.Text = "WHERE";
			this.label2.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// labelHelp
			// 
			this.labelHelp.Location = new System.Drawing.Point(360, 8);
			this.labelHelp.Name = "labelHelp";
			this.labelHelp.Size = new System.Drawing.Size(262, 18);
			this.labelHelp.TabIndex = 13;
			// 
			// listBoxColumns
			// 
			this.listBoxColumns.Location = new System.Drawing.Point(360, 30);
			this.listBoxColumns.Name = "listBoxColumns";
			this.listBoxColumns.SelectionMode = OpenPmsDental.UI.SelectionMode.MultiExtended;
			this.listBoxColumns.Size = new System.Drawing.Size(262, 121);
			this.listBoxColumns.TabIndex = 12;
			this.listBoxColumns.Visible = false;
			this.listBoxColumns.SelectedIndexChanged += new System.EventHandler(this.listBoxColumns_SelectedIndexChanged);
			// 
			// TextDate
			// 
			this.TextDate.Location = new System.Drawing.Point(360, 30);
			this.TextDate.Name = "TextDate";
			this.TextDate.Size = new System.Drawing.Size(262, 20);
			this.TextDate.TabIndex = 11;
			// 
			// TextValidAge
			// 
			this.TextValidAge.Location = new System.Drawing.Point(360, 30);
			this.TextValidAge.Name = "TextValidAge";
			this.TextValidAge.ShowZero = false;
			this.TextValidAge.Size = new System.Drawing.Size(262, 20);
			this.TextValidAge.TabIndex = 10;
			this.TextValidAge.Visible = false;
			// 
			// butDeleteFilter
			// 
			this.butDeleteFilter.Enabled = false;
			this.butDeleteFilter.Icon = OpenPmsDental.UI.EnumIcons.DeleteX;
			this.butDeleteFilter.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butDeleteFilter.Location = new System.Drawing.Point(8, 371);
			this.butDeleteFilter.Name = "butDeleteFilter";
			this.butDeleteFilter.RightToLeft = System.Windows.Forms.RightToLeft.No;
			this.butDeleteFilter.Size = new System.Drawing.Size(110, 26);
			this.butDeleteFilter.TabIndex = 8;
			this.butDeleteFilter.Text = "      Delete Row";
			this.butDeleteFilter.Click += new System.EventHandler(this.butDeleteFilter_Click);
			// 
			// butChangeFilter
			// 
			this.butChangeFilter.Enabled = false;
			this.butChangeFilter.Location = new System.Drawing.Point(126, 371);
			this.butChangeFilter.Name = "butChangeFilter";
			this.butChangeFilter.Size = new System.Drawing.Size(110, 26);
			this.butChangeFilter.TabIndex = 9;
			this.butChangeFilter.Text = "Change Row";
			this.butChangeFilter.Click += new System.EventHandler(this.butChangeFilter_Click);
			// 
			// listPrerequisites
			// 
			this.listPrerequisites.Location = new System.Drawing.Point(8, 155);
			this.listPrerequisites.Name = "listPrerequisites";
			this.listPrerequisites.SelectionMode = OpenPmsDental.UI.SelectionMode.MultiExtended;
			this.listPrerequisites.Size = new System.Drawing.Size(608, 212);
			this.listPrerequisites.TabIndex = 7;
			this.listPrerequisites.SelectedIndexChanged += new System.EventHandler(this.listPrerequisites_SelectedIndexChanged);
			// 
			// butAddFilter
			// 
			this.butAddFilter.Enabled = false;
			this.butAddFilter.Location = new System.Drawing.Point(664, 30);
			this.butAddFilter.Name = "butAddFilter";
			this.butAddFilter.Size = new System.Drawing.Size(75, 23);
			this.butAddFilter.TabIndex = 6;
			this.butAddFilter.Text = "Add";
			this.butAddFilter.Click += new System.EventHandler(this.butAddFilter_Click);
			// 
			// listConditions
			// 
			this.listConditions.ItemStrings = new string[] {
        "LIKE",
        "=",
        ">",
        "<",
        ">=",
        "<=",
        "<>"};
			this.listConditions.Location = new System.Drawing.Point(232, 30);
			this.listConditions.Name = "listConditions";
			this.listConditions.Size = new System.Drawing.Size(78, 95);
			this.listConditions.TabIndex = 5;
			// 
			// TextBox
			// 
			this.TextBox.Location = new System.Drawing.Point(360, 30);
			this.TextBox.Name = "TextBox";
			this.TextBox.Size = new System.Drawing.Size(262, 20);
			this.TextBox.TabIndex = 2;
			this.TextBox.Visible = false;
			// 
			// DropListFilter
			// 
			this.DropListFilter.Location = new System.Drawing.Point(8, 30);
			this.DropListFilter.Name = "DropListFilter";
			this.DropListFilter.Size = new System.Drawing.Size(172, 23);
			this.DropListFilter.TabIndex = 1;
			this.DropListFilter.Text = "WHERE";
			this.DropListFilter.SelectedIndexChanged += new System.EventHandler(this.DropListFilter_SelectedIndexChanged);
			// 
			// TextSQL
			// 
			this.TextSQL.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.TextSQL.Location = new System.Drawing.Point(8, 560);
			this.TextSQL.Multiline = true;
			this.TextSQL.Name = "TextSQL";
			this.TextSQL.ReadOnly = true;
			this.TextSQL.Size = new System.Drawing.Size(946, 128);
			this.TextSQL.TabIndex = 38;
			// 
			// FormRpPatients
			// 
			this.AcceptButton = this.butOK;
			this.ClientSize = new System.Drawing.Size(962, 734);
			this.Controls.Add(this.tabPatients);
			this.Controls.Add(this.butOK);
			this.Controls.Add(this.TextSQL);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormRpPatients";
			this.ShowInTaskbar = false;
			this.Text = "Patients Report";
			this.tabPatients.ResumeLayout(false);
			this.tabData.ResumeLayout(false);
			this.tabData.PerformLayout();
			this.tabFilters.ResumeLayout(false);
			this.tabFilters.PerformLayout();
			this.ResumeLayout(false);
			this.PerformLayout();

		}
		#endregion

		private OpenPmsDental.UI.TabControl tabPatients;
		private OpenPmsDental.UI.TabPage tabFilters;
		private OpenPmsDental.UI.TabPage tabData;
		private OpenPmsDental.UI.ListBox listBoxColumns;
		private OpenPmsDental.UI.ListBox listPatientSelect;
		private OpenPmsDental.UI.ListBox listPrerequisites;
		private OpenPmsDental.UI.ListBox listReferredToSelect;
		private OpenPmsDental.UI.ListBox listConditions;
		private OpenPmsDental.UI.ComboBox DropListFilter;
		private OpenPmsDental.UI.Button butOK;
		private OpenPmsDental.UI.Button butAddFilter;
		private OpenPmsDental.UI.Button butDeleteFilter;
		private OpenPmsDental.UI.Button butChangeFilter;
		private System.Windows.Forms.TextBox TextSQL;
		private System.Windows.Forms.TextBox TextBox;
		private OpenPmsDental.ValidNum TextValidAge;
		private OpenPmsDental.ValidDate TextDate;
		private System.Windows.Forms.Label labelPatient;
		private System.Windows.Forms.Label labelReferredTo;
		private System.Windows.Forms.Label labelHelp;  //fields used in SELECT
		private System.Windows.Forms.TextBox textBox1;
		private Label label1;
		private UI.ListBox listBoxRefType;
		private Label label2;
	}
}
