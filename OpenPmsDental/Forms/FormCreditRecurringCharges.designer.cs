using System;
using System.Windows.Forms;

namespace OpenPmsDental{
	partial class FormCreditRecurringCharges {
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
			this.checkHideBold = new OpenPmsDental.UI.CheckBox();
			this.groupCounts = new OpenPmsDental.UI.GroupBox();
			this.labelUpdated = new System.Windows.Forms.Label();
			this.labelFailed = new System.Windows.Forms.Label();
			this.labelCharged = new System.Windows.Forms.Label();
			this.labelSelected = new System.Windows.Forms.Label();
			this.labelTotal = new System.Windows.Forms.Label();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.groupClinics = new OpenPmsDental.UI.GroupBox();
			this.checkAllClin = new OpenPmsDental.UI.CheckBox();
			this.listClinics = new OpenPmsDental.UI.ListBox();
			this.butPrintList = new OpenPmsDental.UI.Button();
			this.butNone = new OpenPmsDental.UI.Button();
			this.butAll = new OpenPmsDental.UI.Button();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.butSend = new OpenPmsDental.UI.Button();
			this.textDate = new OpenPmsDental.ValidDate();
			this.butToday = new OpenPmsDental.UI.Button();
			this.groupDateFilter = new OpenPmsDental.UI.GroupBox();
			this.checkForceDuplicates = new OpenPmsDental.UI.CheckBox();
			this.butHistory = new OpenPmsDental.UI.Button();
			this.labelStatus = new System.Windows.Forms.Label();
			this.checkShowInactive = new OpenPmsDental.UI.CheckBox();
			this.groupCounts.SuspendLayout();
			this.groupClinics.SuspendLayout();
			this.groupDateFilter.SuspendLayout();
			this.SuspendLayout();
			// 
			// checkHideBold
			// 
			this.checkHideBold.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkHideBold.Location = new System.Drawing.Point(867, 102);
			this.checkHideBold.Name = "checkHideBold";
			this.checkHideBold.Size = new System.Drawing.Size(76, 20);
			this.checkHideBold.TabIndex = 55;
			this.checkHideBold.Text = "Hide Bold";
			this.checkHideBold.Click += new System.EventHandler(this.checkHideBold_Click);
			// 
			// groupCounts
			// 
			this.groupCounts.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.groupCounts.Controls.Add(this.labelUpdated);
			this.groupCounts.Controls.Add(this.labelFailed);
			this.groupCounts.Controls.Add(this.labelCharged);
			this.groupCounts.Controls.Add(this.labelSelected);
			this.groupCounts.Controls.Add(this.labelTotal);
			this.groupCounts.Location = new System.Drawing.Point(867, 414);
			this.groupCounts.Name = "groupCounts";
			this.groupCounts.Size = new System.Drawing.Size(183, 127);
			this.groupCounts.TabIndex = 34;
			this.groupCounts.TabStop = false;
			this.groupCounts.Text = "Counts";
			// 
			// labelUpdated
			// 
			this.labelUpdated.Location = new System.Drawing.Point(8, 79);
			this.labelUpdated.Name = "labelUpdated";
			this.labelUpdated.Size = new System.Drawing.Size(167, 18);
			this.labelUpdated.TabIndex = 33;
			this.labelUpdated.Text = "In doubt=0";
			this.labelUpdated.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelFailed
			// 
			this.labelFailed.Location = new System.Drawing.Point(8, 99);
			this.labelFailed.Name = "labelFailed";
			this.labelFailed.Size = new System.Drawing.Size(167, 16);
			this.labelFailed.TabIndex = 32;
			this.labelFailed.Text = "Failed=0";
			this.labelFailed.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelCharged
			// 
			this.labelCharged.Location = new System.Drawing.Point(8, 59);
			this.labelCharged.Name = "labelCharged";
			this.labelCharged.Size = new System.Drawing.Size(167, 18);
			this.labelCharged.TabIndex = 31;
			this.labelCharged.Text = "Charged=0";
			this.labelCharged.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelSelected
			// 
			this.labelSelected.Location = new System.Drawing.Point(8, 41);
			this.labelSelected.Name = "labelSelected";
			this.labelSelected.Size = new System.Drawing.Size(167, 16);
			this.labelSelected.TabIndex = 30;
			this.labelSelected.Text = "Selected=0";
			this.labelSelected.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelTotal
			// 
			this.labelTotal.Location = new System.Drawing.Point(8, 23);
			this.labelTotal.Name = "labelTotal";
			this.labelTotal.Size = new System.Drawing.Size(167, 16);
			this.labelTotal.TabIndex = 29;
			this.labelTotal.Text = "Total=0";
			this.labelTotal.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// gridMain
			// 
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridMain.Location = new System.Drawing.Point(8, 8);
			this.gridMain.Name = "gridMain";
			this.gridMain.SelectionMode = OpenPmsDental.UI.GridSelectionMode.MultiExtended;
			this.gridMain.Size = new System.Drawing.Size(851, 533);
			this.gridMain.TabIndex = 29;
			this.gridMain.Title = "Recurring Charges";
			this.gridMain.TranslationName = "TableRecurring";
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			this.gridMain.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellClick);
			// 
			// groupClinics
			// 
			this.groupClinics.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.groupClinics.Controls.Add(this.checkAllClin);
			this.groupClinics.Controls.Add(this.listClinics);
			this.groupClinics.Location = new System.Drawing.Point(867, 178);
			this.groupClinics.Name = "groupClinics";
			this.groupClinics.Size = new System.Drawing.Size(183, 228);
			this.groupClinics.TabIndex = 52;
			this.groupClinics.TabStop = false;
			this.groupClinics.Text = "Clinic Filter";
			// 
			// checkAllClin
			// 
			this.checkAllClin.Checked = true;
			this.checkAllClin.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkAllClin.Location = new System.Drawing.Point(8, 23);
			this.checkAllClin.Name = "checkAllClin";
			this.checkAllClin.Size = new System.Drawing.Size(36, 20);
			this.checkAllClin.TabIndex = 60;
			this.checkAllClin.Text = "All";
			this.checkAllClin.Click += new System.EventHandler(this.checkAllClin_Click);
			// 
			// listClinics
			// 
			this.listClinics.Location = new System.Drawing.Point(8, 47);
			this.listClinics.Name = "listClinics";
			this.listClinics.SelectionMode = OpenPmsDental.UI.SelectionMode.MultiExtended;
			this.listClinics.Size = new System.Drawing.Size(167, 173);
			this.listClinics.TabIndex = 65;
			this.listClinics.SelectedIndexChanged += new System.EventHandler(this.listClinics_SelectedIndexChanged);
			// 
			// butPrintList
			// 
			this.butPrintList.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butPrintList.Icon = OpenPmsDental.UI.EnumIcons.Print;
			this.butPrintList.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butPrintList.Location = new System.Drawing.Point(443, 553);
			this.butPrintList.Name = "butPrintList";
			this.butPrintList.Size = new System.Drawing.Size(88, 24);
			this.butPrintList.TabIndex = 80;
			this.butPrintList.Text = "&Print List";
			this.butPrintList.Click += new System.EventHandler(this.butPrintList_Click);
			// 
			// butNone
			// 
			this.butNone.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butNone.Location = new System.Drawing.Point(98, 553);
			this.butNone.Name = "butNone";
			this.butNone.Size = new System.Drawing.Size(75, 24);
			this.butNone.TabIndex = 75;
			this.butNone.Text = "&None";
			this.butNone.Click += new System.EventHandler(this.butNone_Click);
			// 
			// butAll
			// 
			this.butAll.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butAll.Location = new System.Drawing.Point(8, 553);
			this.butAll.Name = "butAll";
			this.butAll.Size = new System.Drawing.Size(75, 24);
			this.butAll.TabIndex = 70;
			this.butAll.Text = "&All";
			this.butAll.Click += new System.EventHandler(this.butAll_Click);
			// 
			// butRefresh
			// 
			this.butRefresh.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butRefresh.Location = new System.Drawing.Point(867, 8);
			this.butRefresh.Name = "butRefresh";
			this.butRefresh.Size = new System.Drawing.Size(183, 24);
			this.butRefresh.TabIndex = 40;
			this.butRefresh.Text = "&Refresh";
			this.butRefresh.Click += new System.EventHandler(this.butRefresh_Click);
			// 
			// butSend
			// 
			this.butSend.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSend.Location = new System.Drawing.Point(967, 553);
			this.butSend.Name = "butSend";
			this.butSend.Size = new System.Drawing.Size(75, 24);
			this.butSend.TabIndex = 1;
			this.butSend.Text = "&Send";
			this.butSend.Click += new System.EventHandler(this.butSend_Click);
			// 
			// labelStatus
			// 
			this.labelStatus.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.labelStatus.Location = new System.Drawing.Point(539, 556);
			this.labelStatus.Name = "labelStatus";
			this.labelStatus.Size = new System.Drawing.Size(420, 18);
			this.labelStatus.TabIndex = 86;
			this.labelStatus.Text = "Running in the OpenPMS API: 0 of 0 cards.";
			this.labelStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textDate
			// 
			this.textDate.Location = new System.Drawing.Point(8, 23);
			this.textDate.Name = "textDate";
			this.textDate.Size = new System.Drawing.Size(86, 23);
			this.textDate.TabIndex = 45;
			this.textDate.TextChanged += new System.EventHandler(this.textDate_TextChanged);
			// 
			// butToday
			// 
			this.butToday.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butToday.Location = new System.Drawing.Point(100, 23);
			this.butToday.Name = "butToday";
			this.butToday.Size = new System.Drawing.Size(75, 23);
			this.butToday.TabIndex = 50;
			this.butToday.Text = "&Today";
			this.butToday.Click += new System.EventHandler(this.butToday_Click);
			// 
			// groupDateFilter
			// 
			this.groupDateFilter.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.groupDateFilter.Controls.Add(this.butToday);
			this.groupDateFilter.Controls.Add(this.textDate);
			this.groupDateFilter.Location = new System.Drawing.Point(867, 40);
			this.groupDateFilter.Name = "groupDateFilter";
			this.groupDateFilter.Size = new System.Drawing.Size(183, 54);
			this.groupDateFilter.TabIndex = 35;
			this.groupDateFilter.TabStop = false;
			this.groupDateFilter.Text = "Date Filter";
			// 
			// checkForceDuplicates
			// 
			this.checkForceDuplicates.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkForceDuplicates.Location = new System.Drawing.Point(867, 150);
			this.checkForceDuplicates.Name = "checkForceDuplicates";
			this.checkForceDuplicates.Size = new System.Drawing.Size(112, 20);
			this.checkForceDuplicates.TabIndex = 81;
			this.checkForceDuplicates.Text = "Force Duplicates";
			// 
			// butHistory
			// 
			this.butHistory.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butHistory.Location = new System.Drawing.Point(344, 553);
			this.butHistory.Name = "butHistory";
			this.butHistory.Size = new System.Drawing.Size(75, 24);
			this.butHistory.TabIndex = 78;
			this.butHistory.Text = "&History";
			this.butHistory.Click += new System.EventHandler(this.butHistory_Click);
			// 
			// checkShowInactive
			// 
			this.checkShowInactive.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.checkShowInactive.Checked = true;
			this.checkShowInactive.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkShowInactive.Location = new System.Drawing.Point(867, 126);
			this.checkShowInactive.Name = "checkShowInactive";
			this.checkShowInactive.Size = new System.Drawing.Size(145, 20);
			this.checkShowInactive.TabIndex = 84;
			this.checkShowInactive.Text = "Show Inactive Charges";
			this.checkShowInactive.Click += new System.EventHandler(this.checkShowInactive_Click);
			// 
			// FormCreditRecurringCharges
			// 
			this.ClientSize = new System.Drawing.Size(1058, 585);
			this.Controls.Add(this.labelStatus);
			this.Controls.Add(this.checkShowInactive);
			this.Controls.Add(this.butHistory);
			this.Controls.Add(this.checkForceDuplicates);
			this.Controls.Add(this.groupDateFilter);
			this.Controls.Add(this.checkHideBold);
			this.Controls.Add(this.butPrintList);
			this.Controls.Add(this.butNone);
			this.Controls.Add(this.butAll);
			this.Controls.Add(this.butRefresh);
			this.Controls.Add(this.groupCounts);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.butSend);
			this.Controls.Add(this.groupClinics);
			this.Name = "FormCreditRecurringCharges";
			this.Text = "Credit Card Recurring Charges";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.FormCreditRecurringCharges_FormClosing);
			this.Load += new System.EventHandler(this.FormRecurringCharges_Load);
			this.groupCounts.ResumeLayout(false);
			this.groupClinics.ResumeLayout(false);
			this.groupDateFilter.ResumeLayout(false);
			this.groupDateFilter.PerformLayout();
			this.ResumeLayout(false);

		}

		#endregion

		private OpenPmsDental.UI.Button butSend;
		private System.Windows.Forms.Label labelStatus;
		private UI.GridOD gridMain;
		private OpenPmsDental.UI.GroupBox groupCounts;
		private System.Windows.Forms.Label labelFailed;
		private System.Windows.Forms.Label labelCharged;
		private System.Windows.Forms.Label labelSelected;
		private System.Windows.Forms.Label labelTotal;
		private UI.Button butRefresh;
		private UI.Button butNone;
		private UI.Button butAll;
		private UI.Button butPrintList;
		private OpenPmsDental.UI.CheckBox checkHideBold;
		private System.Windows.Forms.Label labelUpdated;
		private OpenPmsDental.UI.CheckBox checkAllClin;
		private OpenPmsDental.UI.ListBox listClinics;
		private OpenPmsDental.UI.GroupBox groupClinics;
		private ValidDate textDate;
		private UI.Button butToday;
		private OpenPmsDental.UI.GroupBox groupDateFilter;
		private OpenPmsDental.UI.CheckBox checkForceDuplicates;
		private UI.Button butHistory;
		private OpenPmsDental.UI.CheckBox checkShowInactive;
	}
}