using System.Drawing;

namespace OpenPmsDental {
	partial class ControlTreat {
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components=null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose( bool disposing ){
			if( disposing ){
				components?.Dispose();
			}
			base.Dispose( disposing );
		}
		#region Windows Form Designer generated code
		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent(){
			this.components = new System.ComponentModel.Container();
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(ControlTreat));
			this.label1 = new System.Windows.Forms.Label();
			this.listSetPr = new OpenPmsDental.UI.ListBox();
			this.pd2 = new System.Drawing.Printing.PrintDocument();
			this.gridMain = new OpenPmsDental.UI.GridOD();
			this.gridPrint = new OpenPmsDental.UI.GridOD();
			this.gridPreAuth = new OpenPmsDental.UI.GridOD();
			this.gridPlans = new OpenPmsDental.UI.GridOD();
			this.dateTimeTP = new System.Windows.Forms.DateTimePicker();
			this.tabControlShowSort = new OpenPmsDental.UI.TabControl();
			this.tabPageShow = new OpenPmsDental.UI.TabPage();
			this.checkShowDiscount = new OpenPmsDental.UI.CheckBox();
			this.checkShowTotals = new OpenPmsDental.UI.CheckBox();
			this.checkShowMaxDed = new OpenPmsDental.UI.CheckBox();
			this.checkShowSubtotals = new OpenPmsDental.UI.CheckBox();
			this.checkShowFees = new OpenPmsDental.UI.CheckBox();
			this.checkShowIns = new OpenPmsDental.UI.CheckBox();
			this.checkShowCompleted = new OpenPmsDental.UI.CheckBox();
			this.tabPageSort = new OpenPmsDental.UI.TabPage();
			this.label6 = new System.Windows.Forms.Label();
			this.radioTreatPlanSortTooth = new System.Windows.Forms.RadioButton();
			this.radioTreatPlanSortOrder = new System.Windows.Forms.RadioButton();
			this.tabPagePrint = new OpenPmsDental.UI.TabPage();
			this.checkPrintClassic = new OpenPmsDental.UI.CheckBox();
			this.labelCheckInsFrequency = new System.Windows.Forms.Label();
			this.contextMenuPreAuthGrid = new System.Windows.Forms.ContextMenuStrip(this.components);
			this.menuItemSnipAttachment = new System.Windows.Forms.ToolStripMenuItem();
			this.menuItemSelectImage = new System.Windows.Forms.ToolStripMenuItem();
			this.menuItemPasteAttachment = new System.Windows.Forms.ToolStripMenuItem();
			this.menuItemAttachmentHistory = new System.Windows.Forms.ToolStripMenuItem();
			this.userControlIndIns = new OpenPmsDental.DashIndividualInsurance();
			this.userControlFamIns = new OpenPmsDental.DashFamilyInsurance();
			this.butPlannedAppt = new OpenPmsDental.UI.Button();
			this.butRefresh = new OpenPmsDental.UI.Button();
			this.butSaveTP = new OpenPmsDental.UI.Button();
			this.butDeleteProcs = new OpenPmsDental.UI.Button();
			this.butNewTP = new OpenPmsDental.UI.Button();
			this.butInsRem = new OpenPmsDental.UI.Button();
			this.ToolBarMain = new OpenPmsDental.UI.ToolBarOD();
			this.textNote = new OpenPmsDental.ODtextBox();
			this.menuConsent = new System.Windows.Forms.ContextMenuStrip(this.components);
			this.userControlIndDis = new OpenPmsDental.DashIndividualDiscount();
			this.tabControlShowSort.SuspendLayout();
			this.tabPageShow.SuspendLayout();
			this.tabPageSort.SuspendLayout();
			this.tabPagePrint.SuspendLayout();
			this.SuspendLayout();
			// 
			// label1
			// 
			this.label1.Font = new System.Drawing.Font("Microsoft Sans Serif", 8F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.label1.Location = new System.Drawing.Point(799, 188);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(92, 17);
			this.label1.TabIndex = 4;
			this.label1.Text = "Set Priority";
			this.label1.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// listSetPr
			// 
			this.listSetPr.Location = new System.Drawing.Point(799, 207);
			this.listSetPr.Name = "listSetPr";
			this.listSetPr.Size = new System.Drawing.Size(92, 195);
			this.listSetPr.TabIndex = 5;
			this.listSetPr.MouseDown += new System.Windows.Forms.MouseEventHandler(this.listSetPr_MouseDown);
			// 
			// gridMain
			// 
			this.gridMain.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left)));
			this.gridMain.HScrollVisible = true;
			this.gridMain.Location = new System.Drawing.Point(0, 188);
			this.gridMain.Name = "gridMain";
			this.gridMain.SelectionMode = OpenPmsDental.UI.GridSelectionMode.MultiExtended;
			this.gridMain.Size = new System.Drawing.Size(795, 462);
			this.gridMain.TabIndex = 59;
			this.gridMain.Title = "Procedures";
			this.gridMain.TranslationName = "TableTP";
			this.gridMain.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellDoubleClick);
			this.gridMain.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridMain_CellClick);
			this.gridMain.KeyDown += new System.Windows.Forms.KeyEventHandler(this.gridMain_KeyDown);
			// 
			// gridPrint
			// 
			this.gridPrint.Location = new System.Drawing.Point(0, 0);
			this.gridPrint.Name = "gridPrint";
			this.gridPrint.Size = new System.Drawing.Size(150, 150);
			this.gridPrint.TabIndex = 0;
			this.gridPrint.Title = null;
			this.gridPrint.TranslationName = "TablePrint";
			// 
			// gridPreAuth
			// 
			this.gridPreAuth.ContextMenuStrip = this.contextMenuPreAuthGrid;
			this.gridPreAuth.DoAddGridItemsToContextMenuStrip = true;
			this.gridPreAuth.Location = new System.Drawing.Point(894, 29);
			this.gridPreAuth.Name = "gridPreAuth";
			this.gridPreAuth.Size = new System.Drawing.Size(298, 155);
			this.gridPreAuth.TabIndex = 62;
			this.gridPreAuth.Title = "Pre Authorizations";
			this.gridPreAuth.TranslationName = "TablePreAuth";
			this.gridPreAuth.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridPreAuth_CellDoubleClick);
			this.gridPreAuth.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridPreAuth_CellClick);
			// 
			// contextMenuPreAuthGrid
			// 
			this.contextMenuPreAuthGrid.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.menuItemSnipAttachment,
            this.menuItemSelectImage,
            this.menuItemPasteAttachment,
            this.menuItemAttachmentHistory});
			this.contextMenuPreAuthGrid.Opening += new System.ComponentModel.CancelEventHandler(this.contextMenuPreAuthGrid_Popup);
			// 
			// menuItemSnipAttachment
			// 
			this.menuItemSnipAttachment.Text = "Snip Attachment for DentalXChange";
			this.menuItemSnipAttachment.Click += new System.EventHandler(this.menuItemSnipAttachment_Click);
			// 
			// menuItemSelectImage
			// 
			this.menuItemSelectImage.Text = "Select Attachment for DentalXChange";
			this.menuItemSelectImage.Click += new System.EventHandler(this.menuItemSelectImage_Click);
			// 
			// menuItemPasteAttachment
			// 
			this.menuItemPasteAttachment.Text = "Paste Attachment(s) for DentalXChange";
			this.menuItemPasteAttachment.Click += new System.EventHandler(this.menuItemPasteAttachment_Click);
			// 
			// menuItemAttachmentHistory
			// 
			this.menuItemAttachmentHistory.Text = "View Sent Attachments for DentalXChange";
			this.menuItemAttachmentHistory.Click += new System.EventHandler(this.menuItemAttachmentHistory_Click);
			// 
			// gridPlans
			// 
			this.gridPlans.Location = new System.Drawing.Point(0, 29);
			this.gridPlans.Name = "gridPlans";
			this.gridPlans.Size = new System.Drawing.Size(626, 155);
			this.gridPlans.TabIndex = 60;
			this.gridPlans.Title = "Treatment Plans";
			this.gridPlans.TranslationName = "TableTPList";
			this.gridPlans.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridPlans_CellDoubleClick);
			this.gridPlans.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridPlans_CellClick);
			// 
			// dateTimeTP
			// 
			this.dateTimeTP.Format = System.Windows.Forms.DateTimePickerFormat.Short;
			this.dateTimeTP.Location = new System.Drawing.Point(899, 207);
			this.dateTimeTP.Name = "dateTimeTP";
			this.dateTimeTP.Size = new System.Drawing.Size(93, 23);
			this.dateTimeTP.TabIndex = 71;
			this.dateTimeTP.CloseUp += new System.EventHandler(this.dateTimeTP_OnLeave);
			// 
			// tabControlShowSort
			// 
			this.tabControlShowSort.Controls.Add(this.tabPageShow);
			this.tabControlShowSort.Controls.Add(this.tabPageSort);
			this.tabControlShowSort.Controls.Add(this.tabPagePrint);
			this.tabControlShowSort.Location = new System.Drawing.Point(724, 29);
			this.tabControlShowSort.Name = "tabControlShowSort";
			this.tabControlShowSort.Size = new System.Drawing.Size(166, 155);
			this.tabControlShowSort.TabIndex = 73;
			// 
			// tabPageShow
			// 
			this.tabPageShow.Controls.Add(this.checkShowDiscount);
			this.tabPageShow.Controls.Add(this.checkShowTotals);
			this.tabPageShow.Controls.Add(this.checkShowMaxDed);
			this.tabPageShow.Controls.Add(this.checkShowSubtotals);
			this.tabPageShow.Controls.Add(this.checkShowFees);
			this.tabPageShow.Controls.Add(this.checkShowIns);
			this.tabPageShow.Controls.Add(this.checkShowCompleted);
			this.tabPageShow.Location = new System.Drawing.Point(2, 21);
			this.tabPageShow.Name = "tabPageShow";
			this.tabPageShow.Padding = new System.Windows.Forms.Padding(3);
			this.tabPageShow.Size = new System.Drawing.Size(162, 132);
			this.tabPageShow.TabIndex = 0;
			this.tabPageShow.Text = "Show";
			// 
			// checkShowDiscount
			// 
			this.checkShowDiscount.Checked = true;
			this.checkShowDiscount.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkShowDiscount.Location = new System.Drawing.Point(23, 75);
			this.checkShowDiscount.Name = "checkShowDiscount";
			this.checkShowDiscount.Size = new System.Drawing.Size(128, 18);
			this.checkShowDiscount.TabIndex = 32;
			this.checkShowDiscount.Text = "Discount";
			this.checkShowDiscount.Click += new System.EventHandler(this.checkShowDiscount_Click);
			// 
			// checkShowTotals
			// 
			this.checkShowTotals.Checked = true;
			this.checkShowTotals.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkShowTotals.Location = new System.Drawing.Point(23, 111);
			this.checkShowTotals.Name = "checkShowTotals";
			this.checkShowTotals.Size = new System.Drawing.Size(128, 18);
			this.checkShowTotals.TabIndex = 31;
			this.checkShowTotals.Text = "Totals";
			this.checkShowTotals.Click += new System.EventHandler(this.checkShowTotals_Click);
			// 
			// checkShowMaxDed
			// 
			this.checkShowMaxDed.Checked = true;
			this.checkShowMaxDed.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkShowMaxDed.Location = new System.Drawing.Point(5, 21);
			this.checkShowMaxDed.Name = "checkShowMaxDed";
			this.checkShowMaxDed.Size = new System.Drawing.Size(152, 18);
			this.checkShowMaxDed.TabIndex = 30;
			this.checkShowMaxDed.Text = "Use Ins Max and Deduct";
			this.checkShowMaxDed.Click += new System.EventHandler(this.checkShowMaxDed_Click);
			// 
			// checkShowSubtotals
			// 
			this.checkShowSubtotals.Checked = true;
			this.checkShowSubtotals.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkShowSubtotals.Location = new System.Drawing.Point(23, 93);
			this.checkShowSubtotals.Name = "checkShowSubtotals";
			this.checkShowSubtotals.Size = new System.Drawing.Size(128, 18);
			this.checkShowSubtotals.TabIndex = 29;
			this.checkShowSubtotals.Text = "Subtotals";
			this.checkShowSubtotals.Click += new System.EventHandler(this.checkShowSubtotals_Click);
			// 
			// checkShowFees
			// 
			this.checkShowFees.Checked = true;
			this.checkShowFees.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkShowFees.Location = new System.Drawing.Point(5, 39);
			this.checkShowFees.Name = "checkShowFees";
			this.checkShowFees.Size = new System.Drawing.Size(146, 18);
			this.checkShowFees.TabIndex = 28;
			this.checkShowFees.Text = "Fees";
			this.checkShowFees.Click += new System.EventHandler(this.checkShowFees_Click);
			// 
			// checkShowIns
			// 
			this.checkShowIns.Checked = true;
			this.checkShowIns.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkShowIns.Location = new System.Drawing.Point(23, 57);
			this.checkShowIns.Name = "checkShowIns";
			this.checkShowIns.Size = new System.Drawing.Size(128, 18);
			this.checkShowIns.TabIndex = 27;
			this.checkShowIns.Text = "Insurance Estimates";
			this.checkShowIns.Click += new System.EventHandler(this.checkShowIns_Click);
			// 
			// checkShowCompleted
			// 
			this.checkShowCompleted.Checked = true;
			this.checkShowCompleted.CheckState = System.Windows.Forms.CheckState.Checked;
			this.checkShowCompleted.Location = new System.Drawing.Point(5, 3);
			this.checkShowCompleted.Name = "checkShowCompleted";
			this.checkShowCompleted.Size = new System.Drawing.Size(150, 18);
			this.checkShowCompleted.TabIndex = 26;
			this.checkShowCompleted.Text = "Graphical Completed Tx";
			this.checkShowCompleted.Click += new System.EventHandler(this.checkShowCompleted_Click);
			// 
			// tabPageSort
			// 
			this.tabPageSort.Controls.Add(this.label6);
			this.tabPageSort.Controls.Add(this.radioTreatPlanSortTooth);
			this.tabPageSort.Controls.Add(this.radioTreatPlanSortOrder);
			this.tabPageSort.Location = new System.Drawing.Point(2, 21);
			this.tabPageSort.Name = "tabPageSort";
			this.tabPageSort.Padding = new System.Windows.Forms.Padding(3);
			this.tabPageSort.Size = new System.Drawing.Size(162, 132);
			this.tabPageSort.TabIndex = 1;
			this.tabPageSort.Text = "Sort by";
			// 
			// label6
			// 
			this.label6.Location = new System.Drawing.Point(3, 3);
			this.label6.Name = "label6";
			this.label6.Size = new System.Drawing.Size(159, 33);
			this.label6.TabIndex = 74;
			this.label6.Text = "Order procedures by priority, then date, then";
			this.label6.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// radioTreatPlanSortTooth
			// 
			this.radioTreatPlanSortTooth.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.radioTreatPlanSortTooth.Location = new System.Drawing.Point(5, 38);
			this.radioTreatPlanSortTooth.Name = "radioTreatPlanSortTooth";
			this.radioTreatPlanSortTooth.Size = new System.Drawing.Size(116, 18);
			this.radioTreatPlanSortTooth.TabIndex = 73;
			this.radioTreatPlanSortTooth.Text = "Tooth";
			this.radioTreatPlanSortTooth.UseVisualStyleBackColor = true;
			this.radioTreatPlanSortTooth.MouseClick += new System.Windows.Forms.MouseEventHandler(this.radioTreatPlanSortTooth_MouseClick);
			// 
			// radioTreatPlanSortOrder
			// 
			this.radioTreatPlanSortOrder.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.radioTreatPlanSortOrder.Checked = true;
			this.radioTreatPlanSortOrder.Location = new System.Drawing.Point(5, 56);
			this.radioTreatPlanSortOrder.Name = "radioTreatPlanSortOrder";
			this.radioTreatPlanSortOrder.Size = new System.Drawing.Size(126, 18);
			this.radioTreatPlanSortOrder.TabIndex = 72;
			this.radioTreatPlanSortOrder.TabStop = true;
			this.radioTreatPlanSortOrder.Text = "Order Entered";
			this.radioTreatPlanSortOrder.UseVisualStyleBackColor = true;
			this.radioTreatPlanSortOrder.MouseClick += new System.Windows.Forms.MouseEventHandler(this.radioTreatPlanSortTooth_MouseClick);
			// 
			// tabPagePrint
			// 
			this.tabPagePrint.Controls.Add(this.checkPrintClassic);
			this.tabPagePrint.Location = new System.Drawing.Point(2, 21);
			this.tabPagePrint.Name = "tabPagePrint";
			this.tabPagePrint.Padding = new System.Windows.Forms.Padding(3);
			this.tabPagePrint.Size = new System.Drawing.Size(162, 132);
			this.tabPagePrint.TabIndex = 2;
			this.tabPagePrint.Text = "Printing";
			// 
			// checkPrintClassic
			// 
			this.checkPrintClassic.Location = new System.Drawing.Point(5, 3);
			this.checkPrintClassic.Name = "checkPrintClassic";
			this.checkPrintClassic.Size = new System.Drawing.Size(146, 18);
			this.checkPrintClassic.TabIndex = 27;
			this.checkPrintClassic.Text = "Print using classic view";
			// 
			// labelCheckInsFrequency
			// 
			this.labelCheckInsFrequency.Font = new System.Drawing.Font("Microsoft Sans Serif", 8F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.labelCheckInsFrequency.Location = new System.Drawing.Point(899, 188);
			this.labelCheckInsFrequency.Name = "labelCheckInsFrequency";
			this.labelCheckInsFrequency.Size = new System.Drawing.Size(93, 17);
			this.labelCheckInsFrequency.TabIndex = 74;
			this.labelCheckInsFrequency.Text = "Estimates as of:";
			this.labelCheckInsFrequency.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// userControlIndIns
			// 
			this.userControlIndIns.Location = new System.Drawing.Point(799, 490);
			this.userControlIndIns.Name = "userControlIndIns";
			this.userControlIndIns.Size = new System.Drawing.Size(193, 160);
			this.userControlIndIns.TabIndex = 77;
			// 
			// userControlFamIns
			// 
			this.userControlFamIns.Location = new System.Drawing.Point(799, 406);
			this.userControlFamIns.Name = "userControlFamIns";
			this.userControlFamIns.Size = new System.Drawing.Size(193, 80);
			this.userControlFamIns.TabIndex = 76;
			// 
			// butPlannedAppt
			// 
			this.butPlannedAppt.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butPlannedAppt.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butPlannedAppt.Location = new System.Drawing.Point(630, 161);
			this.butPlannedAppt.Name = "butPlannedAppt";
			this.butPlannedAppt.Size = new System.Drawing.Size(90, 23);
			this.butPlannedAppt.TabIndex = 75;
			this.butPlannedAppt.Text = "Plan Appt";
			this.butPlannedAppt.Click += new System.EventHandler(this.butPlannedAppt_Click);
			// 
			// butRefresh
			// 
			this.butRefresh.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butRefresh.Location = new System.Drawing.Point(630, 134);
			this.butRefresh.Name = "butRefresh";
			this.butRefresh.Size = new System.Drawing.Size(90, 23);
			this.butRefresh.TabIndex = 72;
			this.butRefresh.Text = "Refresh";
			this.butRefresh.Click += new System.EventHandler(this.butRefresh_Click);
			// 
			// butSaveTP
			// 
			this.butSaveTP.Image = OpenPmsDental.UI.IconLibrary.GetBitmap(OpenPmsDental.UI.EnumIcons.Copy,22,22);
			this.butSaveTP.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butSaveTP.Location = new System.Drawing.Point(630, 56);
			this.butSaveTP.Name = "butSaveTP";
			this.butSaveTP.Size = new System.Drawing.Size(90, 23);
			this.butSaveTP.TabIndex = 70;
			this.butSaveTP.Text = "Save TP";
			this.butSaveTP.Click += new System.EventHandler(this.butSaveTP_Click);
			// 
			// butDeleteProcs
			// 
			this.butDeleteProcs.Icon = OpenPmsDental.UI.EnumIcons.DeleteX;
			this.butDeleteProcs.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butDeleteProcs.Location = new System.Drawing.Point(630, 83);
			this.butDeleteProcs.Name = "butDeleteProcs";
			this.butDeleteProcs.Size = new System.Drawing.Size(90, 23);
			this.butDeleteProcs.TabIndex = 71;
			this.butDeleteProcs.Text = "Delete";
			this.butDeleteProcs.Click += new System.EventHandler(this.butDeleteProcs_Click);
			// 
			// butNewTP
			// 
			this.butNewTP.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butNewTP.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butNewTP.Location = new System.Drawing.Point(630, 29);
			this.butNewTP.Name = "butNewTP";
			this.butNewTP.Size = new System.Drawing.Size(90, 23);
			this.butNewTP.TabIndex = 69;
			this.butNewTP.Text = "New TP";
			this.butNewTP.Click += new System.EventHandler(this.butNewTP_Click);
			// 
			// butInsRem
			// 
			this.butInsRem.Location = new System.Drawing.Point(917, 386);
			this.butInsRem.Name = "butInsRem";
			this.butInsRem.Size = new System.Drawing.Size(75, 16);
			this.butInsRem.TabIndex = 68;
			this.butInsRem.Text = "Ins Rem";
			this.butInsRem.Visible = false;
			this.butInsRem.Click += new System.EventHandler(this.butInsRem_Click);
			// 
			// ToolBarMain
			// 
			this.ToolBarMain.Dock = System.Windows.Forms.DockStyle.Top;
			this.ToolBarMain.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F);
			this.ToolBarMain.Location = new System.Drawing.Point(0, 0);
			this.ToolBarMain.Name = "ToolBarMain";
			this.ToolBarMain.Size = new System.Drawing.Size(1195, 25);
			this.ToolBarMain.TabIndex = 58;
			this.ToolBarMain.ButtonClick += new OpenPmsDental.UI.ODToolBarButtonClickEventHandler(this.ToolBarMain_ButtonClick);
			// 
			// textNote
			// 
			this.textNote.AcceptsTab = true;
			this.textNote.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.textNote.BackColor = System.Drawing.SystemColors.Control;
			this.textNote.DetectLinksEnabled = false;
			this.textNote.DetectUrls = false;
			this.textNote.Location = new System.Drawing.Point(0, 654);
			this.textNote.Name = "textNote";
			this.textNote.QuickPasteType = OpenPmsDentalBusiness.EnumQuickPasteType.TreatPlan;
			this.textNote.ReadOnly = true;
			this.textNote.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textNote.Size = new System.Drawing.Size(795, 52);
			this.textNote.SpellCheckIsEnabled = false;
			this.textNote.TabIndex = 54;
			this.textNote.Text = "";
			this.textNote.TextChanged += new System.EventHandler(this.textNote_TextChanged);
			this.textNote.Leave += new System.EventHandler(this.textNote_Leave);
			// 
			// menuConsent
			// 
			this.menuConsent.Opening += new System.ComponentModel.CancelEventHandler(this.menuConsent_Popup);
			// 
			// userControlIndDis
			// 
			this.userControlIndDis.Location = new System.Drawing.Point(799, 406);
			this.userControlIndDis.Name = "userControlIndDis";
			this.userControlIndDis.Size = new System.Drawing.Size(174, 108);
			this.userControlIndDis.TabIndex = 79;
			// 
			// ControlTreat
			// 
			this.Controls.Add(this.userControlIndDis);
			this.Controls.Add(this.butInsRem);
			this.Controls.Add(this.userControlIndIns);
			this.Controls.Add(this.userControlFamIns);
			this.Controls.Add(this.butPlannedAppt);
			this.Controls.Add(this.labelCheckInsFrequency);
			this.Controls.Add(this.tabControlShowSort);
			this.Controls.Add(this.butRefresh);
			this.Controls.Add(this.dateTimeTP);
			this.Controls.Add(this.butSaveTP);
			this.Controls.Add(this.butDeleteProcs);
			this.Controls.Add(this.butNewTP);
			this.Controls.Add(this.gridMain);
			this.Controls.Add(this.listSetPr);
			this.Controls.Add(this.ToolBarMain);
			this.Controls.Add(this.label1);
			this.Controls.Add(this.gridPreAuth);
			this.Controls.Add(this.gridPlans);
			this.Controls.Add(this.textNote);
			this.Name = "ControlTreat";
			this.Size = new System.Drawing.Size(1195, 708);
			this.tabControlShowSort.ResumeLayout(false);
			this.tabPageShow.ResumeLayout(false);
			this.tabPageSort.ResumeLayout(false);
			this.tabPagePrint.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion

		private System.Windows.Forms.Label label1;
		private OpenPmsDental.UI.ListBox listSetPr;
		private UI.Button butRefresh;
		private OpenPmsDental.UI.TabControl tabControlShowSort;
		private OpenPmsDental.UI.TabPage tabPageShow;
		private OpenPmsDental.UI.CheckBox checkShowDiscount;
		private OpenPmsDental.UI.CheckBox checkShowTotals;
		private OpenPmsDental.UI.CheckBox checkShowMaxDed;
		private OpenPmsDental.UI.CheckBox checkShowSubtotals;
		private OpenPmsDental.UI.CheckBox checkShowFees;
		private OpenPmsDental.UI.CheckBox checkShowIns;
		private OpenPmsDental.UI.CheckBox checkShowCompleted;
		private OpenPmsDental.UI.TabPage tabPageSort;
		private System.Windows.Forms.Label label6;
		private System.Windows.Forms.RadioButton radioTreatPlanSortTooth;
		private System.Windows.Forms.RadioButton radioTreatPlanSortOrder;
		private System.Windows.Forms.Label labelCheckInsFrequency;
		private OpenPmsDental.UI.TabPage tabPagePrint;
		private OpenPmsDental.UI.CheckBox checkPrintClassic;
		private UI.Button butPlannedAppt;
		private DashFamilyInsurance userControlFamIns;
		private DashIndividualDiscount userControlIndDis;
		private DashIndividualInsurance userControlIndIns;
		private UI.Button butInsRem;
		private UI.Button butNewTP;
		private UI.Button butSaveTP;
		private UI.Button butDeleteProcs;
		private System.Windows.Forms.ContextMenuStrip contextMenuPreAuthGrid;
		private System.Windows.Forms.ToolStripMenuItem menuItemSnipAttachment;
		private System.Windows.Forms.ToolStripMenuItem menuItemSelectImage;
		private System.Windows.Forms.ToolStripMenuItem menuItemPasteAttachment;
		private System.Windows.Forms.ToolStripMenuItem menuItemAttachmentHistory;
		private System.Drawing.Printing.PrintDocument pd2;
		private OpenPmsDental.UI.GridOD gridMain;
		private OpenPmsDental.UI.GridOD gridPrint;
		private OpenPmsDental.UI.GridOD gridPreAuth;
		private System.Windows.Forms.ContextMenuStrip menuConsent;
		private OpenPmsDental.UI.ToolBarOD ToolBarMain;
		private OpenPmsDental.UI.GridOD gridPlans;
		private System.Windows.Forms.DateTimePicker dateTimeTP;
		private ODtextBox textNote;
	}
}