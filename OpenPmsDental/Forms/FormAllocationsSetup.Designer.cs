namespace OpenPmsDental{
	partial class FormAllocationsSetup {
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
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormAllocationsSetup));
			this.checkProviderIncomeTransferShows = new OpenPmsDental.UI.CheckBox();
			this.labelIncomeTransfersLimitToPatPayments = new System.Windows.Forms.Label();
			this.checkIncomeTransfersLimitToPatPayments = new OpenPmsDental.UI.CheckBox();
			this.labelIncTxfrTreatNegProdAsIncome = new System.Windows.Forms.Label();
			this.checkIncTxfrTreatNegProdAsIncome = new OpenPmsDental.UI.CheckBox();
			this.checkShowAllocateUnearnedPaymentPrompt = new OpenPmsDental.UI.CheckBox();
			this.checkAllowPrepayProvider = new OpenPmsDental.UI.CheckBox();
			this.comboPrepaymentUnearnedType = new OpenPmsDental.UI.ComboBox();
			this.labelPrepaymentUnearnedType = new System.Windows.Forms.Label();
			this.groupUnearnedIncome = new OpenPmsDental.UI.GroupBox();
			this.groupIncomeTransfers = new OpenPmsDental.UI.GroupBox();
			this.butOK = new OpenPmsDental.UI.Button();
			this.checkClaimPayByTotalSplitsAuto = new OpenPmsDental.UI.CheckBox();
			this.checkShowIncomeTransferManager = new OpenPmsDental.UI.CheckBox();
			this.label40 = new System.Windows.Forms.Label();
			this.butLineItem = new OpenPmsDental.UI.Button();
			this.butSimple = new OpenPmsDental.UI.Button();
			this.checkHidePaysplits = new OpenPmsDental.UI.CheckBox();
			this.groupBoxOD1 = new OpenPmsDental.UI.GroupBox();
			this.label3 = new System.Windows.Forms.Label();
			this.label2 = new System.Windows.Forms.Label();
			this.label1 = new System.Windows.Forms.Label();
			this.radioPayDont = new System.Windows.Forms.RadioButton();
			this.radioPayAuto = new System.Windows.Forms.RadioButton();
			this.radioPayEnforce = new System.Windows.Forms.RadioButton();
			this.groupBoxOD2 = new OpenPmsDental.UI.GroupBox();
			this.label7 = new System.Windows.Forms.Label();
			this.label6 = new System.Windows.Forms.Label();
			this.label8 = new System.Windows.Forms.Label();
			this.radioAdjustDont = new System.Windows.Forms.RadioButton();
			this.radioAdjustLink = new System.Windows.Forms.RadioButton();
			this.radioAdjustEnforce = new System.Windows.Forms.RadioButton();
			this.butDefault = new OpenPmsDental.UI.Button();
			this.labelPermission = new System.Windows.Forms.Label();
			this.groupBox5 = new OpenPmsDental.UI.GroupBox();
			this.labelRefundable = new System.Windows.Forms.Label();
			this.checkAllowPrePayToTpProcs = new OpenPmsDental.UI.CheckBox();
			this.checkIsRefundable = new OpenPmsDental.UI.CheckBox();
			this.label57 = new System.Windows.Forms.Label();
			this.comboTpUnearnedType = new OpenPmsDental.UI.ComboBox();
			this.label4 = new System.Windows.Forms.Label();
			this.checkIncomeTransfersMadeUponClaimReceived = new OpenPmsDental.UI.CheckBox();
			this.labelIncomeTransfersMadeUponClaimReceivedDesc = new System.Windows.Forms.Label();
			this.checkAdjustmentsOffset = new OpenPmsDental.UI.CheckBox();
			this.groupBoxOD1.SuspendLayout();
			this.groupBoxOD2.SuspendLayout();
			this.groupBox5.SuspendLayout();
			this.groupUnearnedIncome.SuspendLayout();
			this.groupIncomeTransfers.SuspendLayout();
			this.SuspendLayout();
			// 
			// butOK
			// 
			this.butOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butOK.Location = new System.Drawing.Point(809, 739);
			this.butOK.Name = "butOK";
			this.butOK.Size = new System.Drawing.Size(75, 24);
			this.butOK.TabIndex = 3;
			this.butOK.Text = "&Save";
			this.butOK.Click += new System.EventHandler(this.butSave_Click);
			// 
			// checkClaimPayByTotalSplitsAuto
			// 
			this.checkClaimPayByTotalSplitsAuto.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkClaimPayByTotalSplitsAuto.Location = new System.Drawing.Point(8, 442);
			this.checkClaimPayByTotalSplitsAuto.Name = "checkClaimPayByTotalSplitsAuto";
			this.checkClaimPayByTotalSplitsAuto.Size = new System.Drawing.Size(230, 20);
			this.checkClaimPayByTotalSplitsAuto.TabIndex = 304;
			this.checkClaimPayByTotalSplitsAuto.Text = "Claim Pay by Total splits automatically";
			// 
			// checkShowIncomeTransferManager
			// 
			this.checkShowIncomeTransferManager.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkShowIncomeTransferManager.Location = new System.Drawing.Point(8, 418);
			this.checkShowIncomeTransferManager.Name = "checkShowIncomeTransferManager";
			this.checkShowIncomeTransferManager.Size = new System.Drawing.Size(195, 20);
			this.checkShowIncomeTransferManager.TabIndex = 303;
			this.checkShowIncomeTransferManager.Text = "Show Income Transfer Manager";
			// 
			// label40
			// 
			this.label40.Location = new System.Drawing.Point(8, 8);
			this.label40.Name = "label40";
			this.label40.Size = new System.Drawing.Size(180, 64);
			this.label40.TabIndex = 302;
			this.label40.Text = "These buttons set everything above Unearned Income at once. Changes don\'t get saved until you click Save.";
			// 
			// butLineItem
			// 
			this.butLineItem.Location = new System.Drawing.Point(8, 80);
			this.butLineItem.Name = "butLineItem";
			this.butLineItem.Size = new System.Drawing.Size(180, 24);
			this.butLineItem.TabIndex = 301;
			this.butLineItem.Text = "Rigorous Line Item";
			this.butLineItem.Click += new System.EventHandler(this.butLineItem_Click);
			// 
			// butSimple
			// 
			this.butSimple.Location = new System.Drawing.Point(8, 136);
			this.butSimple.Name = "butSimple";
			this.butSimple.Size = new System.Drawing.Size(180, 24);
			this.butSimple.TabIndex = 300;
			this.butSimple.Text = "Simple";
			this.butSimple.Click += new System.EventHandler(this.butSimple_Click);
			// 
			// checkHidePaysplits
			// 
			this.checkHidePaysplits.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkHidePaysplits.Location = new System.Drawing.Point(8, 394);
			this.checkHidePaysplits.Name = "checkHidePaysplits";
			this.checkHidePaysplits.Size = new System.Drawing.Size(283, 20);
			this.checkHidePaysplits.TabIndex = 297;
			this.checkHidePaysplits.Text = "Hide paysplits from Payment window by default";
			// 
			// groupBoxOD1
			// 
			this.groupBoxOD1.Controls.Add(this.label3);
			this.groupBoxOD1.Controls.Add(this.label2);
			this.groupBoxOD1.Controls.Add(this.label1);
			this.groupBoxOD1.Controls.Add(this.radioPayDont);
			this.groupBoxOD1.Controls.Add(this.radioPayAuto);
			this.groupBoxOD1.Controls.Add(this.radioPayEnforce);
			this.groupBoxOD1.Location = new System.Drawing.Point(204, 8);
			this.groupBoxOD1.Name = "groupBoxOD1";
			this.groupBoxOD1.Size = new System.Drawing.Size(680, 139);
			this.groupBoxOD1.TabIndex = 305;
			this.groupBoxOD1.Text = "Paysplits";
			// 
			// label3
			// 
			this.label3.Location = new System.Drawing.Point(103, 61);
			this.label3.Name = "label3";
			this.label3.Size = new System.Drawing.Size(569, 32);
			this.label3.TabIndex = 317;
			this.label3.Text = "Highlight procedures before entering a payment to automatically split the payment" +
    " to those procedures.  Historical clutter can be reallocated by Transfer Manager" +
    " FIFO.\r\n";
			this.label3.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(103, 99);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(569, 32);
			this.label2.TabIndex = 315;
			this.label2.Text = "Usually no splits, so this looks simpler.  But if the office ever wishes to move " +
    "to payment of providers by collections, staff will need to be retrained.";
			this.label2.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// label1
			// 
			this.label1.Location = new System.Drawing.Point(103, 23);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(569, 32);
			this.label1.TabIndex = 306;
			this.label1.Text = "Payments are automatically split by procedure and provider validity is enforced. " +
    " Historical clutter must first be reallocated by Transfer Manager using Rigorous" +
    " complex splits.";
			this.label1.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// radioPayDont
			// 
			this.radioPayDont.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioPayDont.Location = new System.Drawing.Point(8, 97);
			this.radioPayDont.Name = "radioPayDont";
			this.radioPayDont.Size = new System.Drawing.Size(65, 20);
			this.radioPayDont.TabIndex = 297;
			this.radioPayDont.TabStop = true;
			this.radioPayDont.Text = "Manual";
			this.radioPayDont.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.radioPayDont.UseVisualStyleBackColor = true;
			// 
			// radioPayAuto
			// 
			this.radioPayAuto.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioPayAuto.Location = new System.Drawing.Point(8, 59);
			this.radioPayAuto.Name = "radioPayAuto";
			this.radioPayAuto.Size = new System.Drawing.Size(79, 20);
			this.radioPayAuto.TabIndex = 296;
			this.radioPayAuto.TabStop = true;
			this.radioPayAuto.Text = "Auto-Split";
			this.radioPayAuto.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.radioPayAuto.UseVisualStyleBackColor = true;
			// 
			// radioPayEnforce
			// 
			this.radioPayEnforce.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioPayEnforce.Location = new System.Drawing.Point(8, 21);
			this.radioPayEnforce.Name = "radioPayEnforce";
			this.radioPayEnforce.Size = new System.Drawing.Size(72, 20);
			this.radioPayEnforce.TabIndex = 295;
			this.radioPayEnforce.TabStop = true;
			this.radioPayEnforce.Text = "Rigorous";
			this.radioPayEnforce.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.radioPayEnforce.UseVisualStyleBackColor = true;
			// 
			// groupBoxOD2
			// 
			this.groupBoxOD2.Controls.Add(this.label7);
			this.groupBoxOD2.Controls.Add(this.label6);
			this.groupBoxOD2.Controls.Add(this.label8);
			this.groupBoxOD2.Controls.Add(this.radioAdjustDont);
			this.groupBoxOD2.Controls.Add(this.radioAdjustLink);
			this.groupBoxOD2.Controls.Add(this.radioAdjustEnforce);
			this.groupBoxOD2.Location = new System.Drawing.Point(204, 155);
			this.groupBoxOD2.Name = "groupBoxOD2";
			this.groupBoxOD2.Size = new System.Drawing.Size(680, 111);
			this.groupBoxOD2.TabIndex = 318;
			this.groupBoxOD2.Text = "Adjustments";
			// 
			// label7
			// 
			this.label7.Location = new System.Drawing.Point(103, 85);
			this.label7.Name = "label7";
			this.label7.Size = new System.Drawing.Size(569, 16);
			this.label7.TabIndex = 318;
			this.label7.Text = "Not paying providers by collections.";
			this.label7.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// label6
			// 
			this.label6.Location = new System.Drawing.Point(103, 61);
			this.label6.Name = "label6";
			this.label6.Size = new System.Drawing.Size(569, 16);
			this.label6.TabIndex = 316;
			this.label6.Text = "Adjustment links are made automatically, but can be edited.";
			this.label6.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// label8
			// 
			this.label8.Location = new System.Drawing.Point(103, 23);
			this.label8.Name = "label8";
			this.label8.Size = new System.Drawing.Size(569, 32);
			this.label8.TabIndex = 306;
			this.label8.Text = "Adjustments are automatically linked to procedures\r\nand validity is enforced.";
			this.label8.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// radioAdjustDont
			// 
			this.radioAdjustDont.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioAdjustDont.Location = new System.Drawing.Point(8, 83);
			this.radioAdjustDont.Name = "radioAdjustDont";
			this.radioAdjustDont.Size = new System.Drawing.Size(65, 20);
			this.radioAdjustDont.TabIndex = 297;
			this.radioAdjustDont.TabStop = true;
			this.radioAdjustDont.Text = "Manual";
			this.radioAdjustDont.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.radioAdjustDont.UseVisualStyleBackColor = true;
			// 
			// radioAdjustLink
			// 
			this.radioAdjustLink.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioAdjustLink.Location = new System.Drawing.Point(8, 59);
			this.radioAdjustLink.Name = "radioAdjustLink";
			this.radioAdjustLink.Size = new System.Drawing.Size(75, 20);
			this.radioAdjustLink.TabIndex = 296;
			this.radioAdjustLink.TabStop = true;
			this.radioAdjustLink.Text = "Link Only";
			this.radioAdjustLink.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.radioAdjustLink.UseVisualStyleBackColor = true;
			// 
			// radioAdjustEnforce
			// 
			this.radioAdjustEnforce.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.radioAdjustEnforce.Location = new System.Drawing.Point(8, 21);
			this.radioAdjustEnforce.Name = "radioAdjustEnforce";
			this.radioAdjustEnforce.Size = new System.Drawing.Size(72, 20);
			this.radioAdjustEnforce.TabIndex = 295;
			this.radioAdjustEnforce.TabStop = true;
			this.radioAdjustEnforce.Text = "Rigorous";
			this.radioAdjustEnforce.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.radioAdjustEnforce.UseVisualStyleBackColor = true;
			// 
			// butDefault
			// 
			this.butDefault.Location = new System.Drawing.Point(8, 108);
			this.butDefault.Name = "butDefault";
			this.butDefault.Size = new System.Drawing.Size(180, 24);
			this.butDefault.TabIndex = 320;
			this.butDefault.Text = "Default";
			this.butDefault.Click += new System.EventHandler(this.butDefault_Click);
			// 
			// labelPermission
			// 
			this.labelPermission.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.labelPermission.ForeColor = System.Drawing.Color.DarkRed;
			this.labelPermission.Location = new System.Drawing.Point(705, 739);
			this.labelPermission.Name = "labelPermission";
			this.labelPermission.Size = new System.Drawing.Size(88, 24);
			this.labelPermission.TabIndex = 318;
			this.labelPermission.Text = "No Permission";
			this.labelPermission.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// groupBox5
			// 
			this.groupBox5.Controls.Add(this.labelRefundable);
			this.groupBox5.Controls.Add(this.checkAllowPrePayToTpProcs);
			this.groupBox5.Controls.Add(this.checkIsRefundable);
			this.groupBox5.Controls.Add(this.label57);
			this.groupBox5.Controls.Add(this.comboTpUnearnedType);
			this.groupBox5.Location = new System.Drawing.Point(8, 274);
			this.groupBox5.Name = "groupBox5";
			this.groupBox5.Size = new System.Drawing.Size(876, 112);
			this.groupBox5.TabIndex = 322;
			this.groupBox5.Text = "Treatment Planned Prepayments";
			// 
			// labelRefundable
			// 
			this.labelRefundable.Location = new System.Drawing.Point(24, 45);
			this.labelRefundable.Name = "labelRefundable";
			this.labelRefundable.Size = new System.Drawing.Size(844, 32);
			this.labelRefundable.TabIndex = 317;
			this.labelRefundable.Text = resources.GetString("labelRefundable.Text");
			this.labelRefundable.TextAlign = System.Drawing.ContentAlignment.TopLeft;
			// 
			// checkAllowPrePayToTpProcs
			// 
			this.checkAllowPrePayToTpProcs.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAllowPrePayToTpProcs.Location = new System.Drawing.Point(8, 23);
			this.checkAllowPrePayToTpProcs.Name = "checkAllowPrePayToTpProcs";
			this.checkAllowPrePayToTpProcs.Size = new System.Drawing.Size(372, 20);
			this.checkAllowPrePayToTpProcs.TabIndex = 5;
			this.checkAllowPrePayToTpProcs.Text = "Allow prepayments to allocate to treatment planned procedures";
			this.checkAllowPrePayToTpProcs.Click += new System.EventHandler(this.checkAllowPrePayToTpProcs_Click);
			// 
			// checkIsRefundable
			// 
			this.checkIsRefundable.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkIsRefundable.Location = new System.Drawing.Point(396, 23);
			this.checkIsRefundable.Name = "checkIsRefundable";
			this.checkIsRefundable.Size = new System.Drawing.Size(219, 20);
			this.checkIsRefundable.TabIndex = 10;
			this.checkIsRefundable.Text = "TP prepayments are non-refundable";
			this.checkIsRefundable.Visible = false;
			// 
			// label57
			// 
			this.label57.Location = new System.Drawing.Point(8, 81);
			this.label57.Name = "label57";
			this.label57.Size = new System.Drawing.Size(288, 23);
			this.label57.TabIndex = 253;
			this.label57.Text = "Default treatment planned procedure unearned type";
			this.label57.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboTpUnearnedType
			// 
			this.comboTpUnearnedType.Location = new System.Drawing.Point(302, 81);
			this.comboTpUnearnedType.Name = "comboTpUnearnedType";
			this.comboTpUnearnedType.Size = new System.Drawing.Size(164, 23);
			this.comboTpUnearnedType.TabIndex = 15;
			// 
			// label4
			// 
			this.label4.Location = new System.Drawing.Point(328, 394);
			this.label4.Name = "label4";
			this.label4.Size = new System.Drawing.Size(420, 20);
			this.label4.TabIndex = 323;
			this.label4.Text = "Not recommended.  It\'s good to see the splits even if you don\'t change them.";
			this.label4.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkIncomeTransfersMadeUponClaimReceived
			// 
			this.checkIncomeTransfersMadeUponClaimReceived.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkIncomeTransfersMadeUponClaimReceived.Location = new System.Drawing.Point(8, 466);
			this.checkIncomeTransfersMadeUponClaimReceived.Name = "checkIncomeTransfersMadeUponClaimReceived";
			this.checkIncomeTransfersMadeUponClaimReceived.Size = new System.Drawing.Size(304, 20);
			this.checkIncomeTransfersMadeUponClaimReceived.TabIndex = 318;
			this.checkIncomeTransfersMadeUponClaimReceived.Text = "Make claim specific income transfers when received";
			this.checkIncomeTransfersMadeUponClaimReceived.ThreeState = true;
			this.checkIncomeTransfersMadeUponClaimReceived.CheckStateChanged += new System.EventHandler(this.checkAutoIncomeTransfer_CheckedStateChanged);
			// 
			// labelIncomeTransfersMadeUponClaimReceivedDesc
			// 
			this.labelIncomeTransfersMadeUponClaimReceivedDesc.Location = new System.Drawing.Point(328, 466);
			this.labelIncomeTransfersMadeUponClaimReceivedDesc.Name = "labelIncomeTransfersMadeUponClaimReceivedDesc";
			this.labelIncomeTransfersMadeUponClaimReceivedDesc.Size = new System.Drawing.Size(440, 20);
			this.labelIncomeTransfersMadeUponClaimReceivedDesc.TabIndex = 324;
			this.labelIncomeTransfersMadeUponClaimReceivedDesc.Text = "(Empty, no transfers), (x, automatic transfers), (square, follows paysplits rigor" +
    "ous)";
			this.labelIncomeTransfersMadeUponClaimReceivedDesc.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// checkAdjustmentsOffset
			// 
			this.checkAdjustmentsOffset.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAdjustmentsOffset.Location = new System.Drawing.Point(8, 490);
			this.checkAdjustmentsOffset.Name = "checkAdjustmentsOffset";
			this.checkAdjustmentsOffset.Size = new System.Drawing.Size(208, 20);
			this.checkAdjustmentsOffset.TabIndex = 325;
			this.checkAdjustmentsOffset.Text = "+/- Adjustments offset each other";
			// 
			// checkIncTxfrTreatNegProdAsIncome
			// 
			this.checkIncTxfrTreatNegProdAsIncome.Location = new System.Drawing.Point(8, 23);
			this.checkIncTxfrTreatNegProdAsIncome.Name = "checkIncTxfrTreatNegProdAsIncome";
			this.checkIncTxfrTreatNegProdAsIncome.Size = new System.Drawing.Size(314, 20);
			this.checkIncTxfrTreatNegProdAsIncome.TabIndex = 0;
			this.checkIncTxfrTreatNegProdAsIncome.Text = "Income transfers treat negative production as income";
			// 
			// labelIncTxfrTreatNegProdAsIncome
			// 
			this.labelIncTxfrTreatNegProdAsIncome.Location = new System.Drawing.Point(412, 25);
			this.labelIncTxfrTreatNegProdAsIncome.Name = "labelIncTxfrTreatNegProdAsIncome";
			this.labelIncTxfrTreatNegProdAsIncome.Size = new System.Drawing.Size(456, 32);
			this.labelIncTxfrTreatNegProdAsIncome.TabIndex = 1;
			this.labelIncTxfrTreatNegProdAsIncome.Text = "Applies to the Income Transfer Manager. Not recommended for offices that pay providers based on collections.";
			// 
			// checkIncomeTransfersLimitToPatPayments
			// 
			this.checkIncomeTransfersLimitToPatPayments.Location = new System.Drawing.Point(8, 59);
			this.checkIncomeTransfersLimitToPatPayments.Name = "checkIncomeTransfersLimitToPatPayments";
			this.checkIncomeTransfersLimitToPatPayments.Size = new System.Drawing.Size(381, 20);
			this.checkIncomeTransfersLimitToPatPayments.TabIndex = 2;
			this.checkIncomeTransfersLimitToPatPayments.Text = "Limit manual income transfers to the amount of patient payments";
			// 
			// labelIncomeTransfersLimitToPatPayments
			// 
			this.labelIncomeTransfersLimitToPatPayments.Location = new System.Drawing.Point(412, 61);
			this.labelIncomeTransfersLimitToPatPayments.Name = "labelIncomeTransfersLimitToPatPayments";
			this.labelIncomeTransfersLimitToPatPayments.Size = new System.Drawing.Size(456, 32);
			this.labelIncomeTransfersLimitToPatPayments.TabIndex = 3;
			this.labelIncomeTransfersLimitToPatPayments.Text = "Insurance income and adjustments cannot be moved into patient credit then. The automatic transfer tools are not affected.";
			// 
			// checkProviderIncomeTransferShows
			// 
			this.checkProviderIncomeTransferShows.Location = new System.Drawing.Point(8, 95);
			this.checkProviderIncomeTransferShows.Name = "checkProviderIncomeTransferShows";
			this.checkProviderIncomeTransferShows.Size = new System.Drawing.Size(420, 20);
			this.checkProviderIncomeTransferShows.TabIndex = 4;
			this.checkProviderIncomeTransferShows.Text = "Show provider income transfer window after entering insurance payment";
			// 
			// groupIncomeTransfers
			// 
			this.groupIncomeTransfers.Controls.Add(this.checkProviderIncomeTransferShows);
			this.groupIncomeTransfers.Controls.Add(this.labelIncomeTransfersLimitToPatPayments);
			this.groupIncomeTransfers.Controls.Add(this.checkIncomeTransfersLimitToPatPayments);
			this.groupIncomeTransfers.Controls.Add(this.labelIncTxfrTreatNegProdAsIncome);
			this.groupIncomeTransfers.Controls.Add(this.checkIncTxfrTreatNegProdAsIncome);
			this.groupIncomeTransfers.Location = new System.Drawing.Point(8, 604);
			this.groupIncomeTransfers.Name = "groupIncomeTransfers";
			this.groupIncomeTransfers.Size = new System.Drawing.Size(876, 123);
			this.groupIncomeTransfers.TabIndex = 327;
			this.groupIncomeTransfers.Text = "Income Transfers";
			// 
			// labelPrepaymentUnearnedType
			// 
			this.labelPrepaymentUnearnedType.Location = new System.Drawing.Point(8, 23);
			this.labelPrepaymentUnearnedType.Name = "labelPrepaymentUnearnedType";
			this.labelPrepaymentUnearnedType.Size = new System.Drawing.Size(288, 23);
			this.labelPrepaymentUnearnedType.TabIndex = 0;
			this.labelPrepaymentUnearnedType.Text = "Default unearned type for unallocated paysplits";
			this.labelPrepaymentUnearnedType.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboPrepaymentUnearnedType
			// 
			this.comboPrepaymentUnearnedType.Location = new System.Drawing.Point(302, 23);
			this.comboPrepaymentUnearnedType.Name = "comboPrepaymentUnearnedType";
			this.comboPrepaymentUnearnedType.Size = new System.Drawing.Size(164, 23);
			this.comboPrepaymentUnearnedType.TabIndex = 1;
			// 
			// checkAllowPrepayProvider
			// 
			this.checkAllowPrepayProvider.Location = new System.Drawing.Point(8, 50);
			this.checkAllowPrepayProvider.Name = "checkAllowPrepayProvider";
			this.checkAllowPrepayProvider.Size = new System.Drawing.Size(275, 20);
			this.checkAllowPrepayProvider.TabIndex = 2;
			this.checkAllowPrepayProvider.Text = "Allow assigning unearned income to providers";
			// 
			// checkShowAllocateUnearnedPaymentPrompt
			// 
			this.checkShowAllocateUnearnedPaymentPrompt.Location = new System.Drawing.Point(396, 50);
			this.checkShowAllocateUnearnedPaymentPrompt.Name = "checkShowAllocateUnearnedPaymentPrompt";
			this.checkShowAllocateUnearnedPaymentPrompt.Size = new System.Drawing.Size(366, 20);
			this.checkShowAllocateUnearnedPaymentPrompt.TabIndex = 3;
			this.checkShowAllocateUnearnedPaymentPrompt.Text = "Prompt user to allocate unearned income after creating a claim";
			// 
			// groupUnearnedIncome
			// 
			this.groupUnearnedIncome.Controls.Add(this.checkShowAllocateUnearnedPaymentPrompt);
			this.groupUnearnedIncome.Controls.Add(this.checkAllowPrepayProvider);
			this.groupUnearnedIncome.Controls.Add(this.comboPrepaymentUnearnedType);
			this.groupUnearnedIncome.Controls.Add(this.labelPrepaymentUnearnedType);
			this.groupUnearnedIncome.Location = new System.Drawing.Point(8, 518);
			this.groupUnearnedIncome.Name = "groupUnearnedIncome";
			this.groupUnearnedIncome.Size = new System.Drawing.Size(876, 78);
			this.groupUnearnedIncome.TabIndex = 326;
			this.groupUnearnedIncome.Text = "Unearned Income";
			// 
			// FormAllocationsSetup
			// 
			this.ClientSize = new System.Drawing.Size(892, 771);
			this.Controls.Add(this.groupUnearnedIncome);
			this.Controls.Add(this.groupIncomeTransfers);
			this.Controls.Add(this.checkAdjustmentsOffset);
			this.Controls.Add(this.labelIncomeTransfersMadeUponClaimReceivedDesc);
			this.Controls.Add(this.checkIncomeTransfersMadeUponClaimReceived);
			this.Controls.Add(this.label4);
			this.Controls.Add(this.groupBox5);
			this.Controls.Add(this.labelPermission);
			this.Controls.Add(this.butDefault);
			this.Controls.Add(this.groupBoxOD2);
			this.Controls.Add(this.groupBoxOD1);
			this.Controls.Add(this.checkClaimPayByTotalSplitsAuto);
			this.Controls.Add(this.butOK);
			this.Controls.Add(this.checkShowIncomeTransferManager);
			this.Controls.Add(this.label40);
			this.Controls.Add(this.butLineItem);
			this.Controls.Add(this.checkHidePaysplits);
			this.Controls.Add(this.butSimple);
			this.Name = "FormAllocationsSetup";
			this.Text = "Allocations Setup";
			this.Load += new System.EventHandler(this.FormAllocationsSetup_Load);
			this.groupBoxOD1.ResumeLayout(false);
			this.groupBoxOD2.ResumeLayout(false);
			this.groupBox5.ResumeLayout(false);
			this.groupUnearnedIncome.ResumeLayout(false);
			this.groupIncomeTransfers.ResumeLayout(false);
			this.ResumeLayout(false);

		}

		#endregion

		private OpenPmsDental.UI.Button butOK;
		private OpenPmsDental.UI.CheckBox checkClaimPayByTotalSplitsAuto;
		private OpenPmsDental.UI.CheckBox checkShowIncomeTransferManager;
		private System.Windows.Forms.Label label40;
		private UI.Button butLineItem;
		private UI.Button butSimple;
		private OpenPmsDental.UI.CheckBox checkHidePaysplits;
		private UI.GroupBox groupBoxOD1;
		private System.Windows.Forms.RadioButton radioPayEnforce;
		private System.Windows.Forms.RadioButton radioPayDont;
		private System.Windows.Forms.RadioButton radioPayAuto;
		private System.Windows.Forms.Label label2;
		private System.Windows.Forms.Label label1;
		private UI.GroupBox groupBoxOD2;
		private System.Windows.Forms.Label label6;
		private System.Windows.Forms.Label label8;
		private System.Windows.Forms.RadioButton radioAdjustDont;
		private System.Windows.Forms.RadioButton radioAdjustLink;
		private System.Windows.Forms.RadioButton radioAdjustEnforce;
		private UI.Button butDefault;
		private System.Windows.Forms.Label labelPermission;
		private UI.GroupBox groupBox5;
		private OpenPmsDental.UI.CheckBox checkAllowPrePayToTpProcs;
		private OpenPmsDental.UI.CheckBox checkIsRefundable;
		private System.Windows.Forms.Label label57;
		private UI.ComboBox comboTpUnearnedType;
		private System.Windows.Forms.Label label3;
		private System.Windows.Forms.Label labelRefundable;
		private System.Windows.Forms.Label label7;
		private System.Windows.Forms.Label label4;
		private OpenPmsDental.UI.CheckBox checkIncomeTransfersMadeUponClaimReceived;
		private System.Windows.Forms.Label labelIncomeTransfersMadeUponClaimReceivedDesc;
		private OpenPmsDental.UI.CheckBox checkAdjustmentsOffset;
		private UI.GroupBox groupIncomeTransfers;
		private UI.GroupBox groupUnearnedIncome;
		private System.Windows.Forms.Label labelPrepaymentUnearnedType;
		private UI.ComboBox comboPrepaymentUnearnedType;
		private UI.CheckBox checkAllowPrepayProvider;
		private UI.CheckBox checkShowAllocateUnearnedPaymentPrompt;
		private UI.CheckBox checkIncTxfrTreatNegProdAsIncome;
		private System.Windows.Forms.Label labelIncTxfrTreatNegProdAsIncome;
		private UI.CheckBox checkIncomeTransfersLimitToPatPayments;
		private System.Windows.Forms.Label labelIncomeTransfersLimitToPatPayments;
		private UI.CheckBox checkProviderIncomeTransferShows;
	}
}