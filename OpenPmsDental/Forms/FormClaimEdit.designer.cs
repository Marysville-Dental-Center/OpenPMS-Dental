namespace OpenPmsDental {
	partial class FormClaimEdit {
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
			this.components = new System.ComponentModel.Container();
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormClaimEdit));
			this.label30 = new System.Windows.Forms.Label();
			this.label31 = new System.Windows.Forms.Label();
			this.label32 = new System.Windows.Forms.Label();
			this.label33 = new System.Windows.Forms.Label();
			this.label34 = new System.Windows.Forms.Label();
			this.label35 = new System.Windows.Forms.Label();
			this.contextMenuAttachments = new System.Windows.Forms.ContextMenuStrip(this.components);
			this.menuItemOpen = new System.Windows.Forms.ToolStripMenuItem();
			this.menuItemRename = new System.Windows.Forms.ToolStripMenuItem();
			this.menuItemRemove = new System.Windows.Forms.ToolStripMenuItem();
			this.contextAdjust = new System.Windows.Forms.ContextMenuStrip(this.components);
			this.menuItemAddAdj = new System.Windows.Forms.ToolStripMenuItem();
			this.butViewEob = new OpenPmsDental.UI.Button();
			this.groupFinalizePayment = new OpenPmsDental.UI.GroupBox();
			this.butBatch = new OpenPmsDental.UI.Button();
			this.butThisClaimOnly = new OpenPmsDental.UI.Button();
			this.labelBatch = new System.Windows.Forms.Label();
			this.tabControlMain = new OpenPmsDental.UI.TabControl();
			this.tabGeneral = new OpenPmsDental.UI.TabPage();
			this.panel2 = new System.Windows.Forms.Panel();
			this.groupProsth = new OpenPmsDental.UI.GroupBox();
			this.labelMissingTeeth = new System.Windows.Forms.Label();
			this.textPriorDate = new OpenPmsDental.ValidDate();
			this.label18 = new System.Windows.Forms.Label();
			this.radioProsthN = new System.Windows.Forms.RadioButton();
			this.radioProsthR = new System.Windows.Forms.RadioButton();
			this.radioProsthI = new System.Windows.Forms.RadioButton();
			this.label16 = new System.Windows.Forms.Label();
			this.groupReferral = new OpenPmsDental.UI.GroupBox();
			this.label45 = new System.Windows.Forms.Label();
			this.textRefProv = new System.Windows.Forms.TextBox();
			this.butReferralEdit = new OpenPmsDental.UI.Button();
			this.label47 = new System.Windows.Forms.Label();
			this.butReferralNone = new OpenPmsDental.UI.Button();
			this.butReferralSelect = new OpenPmsDental.UI.Button();
			this.textRefNum = new System.Windows.Forms.TextBox();
			this.label46 = new System.Windows.Forms.Label();
			this.groupAccident = new OpenPmsDental.UI.GroupBox();
			this.comboAccident = new OpenPmsDental.UI.ComboBox();
			this.label44 = new System.Windows.Forms.Label();
			this.textAccidentDate = new OpenPmsDental.ValidDate();
			this.label42 = new System.Windows.Forms.Label();
			this.textAccidentST = new System.Windows.Forms.TextBox();
			this.labelAccidentST = new System.Windows.Forms.Label();
			this.groupOrtho = new OpenPmsDental.UI.GroupBox();
			this.textOrthoTotalM = new OpenPmsDental.ValidNum();
			this.label96 = new System.Windows.Forms.Label();
			this.textOrthoDate = new OpenPmsDental.ValidDate();
			this.labelOrthoDate = new System.Windows.Forms.Label();
			this.textOrthoRemainM = new OpenPmsDental.ValidNum();
			this.checkIsOrtho = new OpenPmsDental.UI.CheckBox();
			this.labelOrthoRemainM = new System.Windows.Forms.Label();
			this.comboEmployRelated = new OpenPmsDental.UI.ComboBox();
			this.labelNote = new System.Windows.Forms.Label();
			this.comboPlaceService = new OpenPmsDental.UI.ComboBox();
			this.textNote = new OpenPmsDental.ODtextBox();
			this.label48 = new System.Windows.Forms.Label();
			this.label49 = new System.Windows.Forms.Label();
			this.tabAttachments = new OpenPmsDental.UI.TabPage();
			this.panel1 = new System.Windows.Forms.Panel();
			this.tabControlAttach = new OpenPmsDental.UI.TabControl();
			this.tabDXC = new OpenPmsDental.UI.TabPage();
			this.labelWorkflowMsg = new System.Windows.Forms.Label();
			this.labelDxcAttachmentState = new System.Windows.Forms.Label();
			this.tabNEA = new OpenPmsDental.UI.TabPage();
			this.groupAttachments = new OpenPmsDental.UI.GroupBox();
			this.label65 = new System.Windows.Forms.Label();
			this.textAttachID = new System.Windows.Forms.TextBox();
			this.label64 = new System.Windows.Forms.Label();
			this.radioAttachElect = new System.Windows.Forms.RadioButton();
			this.radioAttachMail = new System.Windows.Forms.RadioButton();
			this.checkAttachMisc = new OpenPmsDental.UI.CheckBox();
			this.checkAttachPerio = new OpenPmsDental.UI.CheckBox();
			this.checkAttachNarrative = new OpenPmsDental.UI.CheckBox();
			this.checkAttachEoB = new OpenPmsDental.UI.CheckBox();
			this.label63 = new System.Windows.Forms.Label();
			this.textAttachModels = new OpenPmsDental.ValidNum();
			this.labelOralImages = new System.Windows.Forms.Label();
			this.textAttachImages = new OpenPmsDental.ValidNum();
			this.labelRadiographs = new System.Windows.Forms.Label();
			this.textRadiographs = new OpenPmsDental.ValidNum();
			this.groupAttachedImages = new OpenPmsDental.UI.GroupBox();
			this.butExport = new OpenPmsDental.UI.Button();
			this.butAttachAdd = new OpenPmsDental.UI.Button();
			this.butAttachPrimaryEob = new OpenPmsDental.UI.Button();
			this.butAttachPerio = new OpenPmsDental.UI.Button();
			this.labelAttachedImagesWillNotBeSent = new System.Windows.Forms.Label();
			this.listAttachments = new OpenPmsDental.UI.ListBox();
			this.tabEDS = new OpenPmsDental.UI.TabPage();
			this.butEDSClaimAttachment = new OpenPmsDental.UI.Button();
			this.textEDSAttachmentID = new OpenPmsDental.ODtextBox();
			this.label7 = new System.Windows.Forms.Label();
			this.gridEDSSent = new OpenPmsDental.UI.GridOD();
			this.labelEdsValidationState = new System.Windows.Forms.Label();
			this.tabCanadianAttachments = new OpenPmsDental.UI.TabPage();
			this.groupCanadianAttachedImages = new OpenPmsDental.UI.GroupBox();
			this.butCanadianExport = new OpenPmsDental.UI.Button();
			this.butCanadianAttachAdd = new OpenPmsDental.UI.Button();
			this.butCanadianAttachPerio = new OpenPmsDental.UI.Button();
			this.listCanadianAttachments = new OpenPmsDental.UI.ListBox();
			this.butSendCanadaAttachments = new OpenPmsDental.UI.Button();
			this.tabMisc = new OpenPmsDental.UI.TabPage();
			this.panel3 = new System.Windows.Forms.Panel();
			this.comboCorrectionType = new OpenPmsDental.UI.ComboBox();
			this.textClaimIdOriginal = new System.Windows.Forms.TextBox();
			this.textShareOfCost = new OpenPmsDental.ValidDouble();
			this.labelClaimIdOriginal = new System.Windows.Forms.Label();
			this.labelClaimIdentifier = new System.Windows.Forms.Label();
			this.labelShareOfCost = new System.Windows.Forms.Label();
			this.comboSpecialProgram = new OpenPmsDental.UI.ComboBox();
			this.labelClaimIdentifierDentiCal = new System.Windows.Forms.Label();
			this.textClaimIdentifier = new System.Windows.Forms.TextBox();
			this.labelOrigRefNumDentiCal = new System.Windows.Forms.Label();
			this.labelSpecialProgram = new System.Windows.Forms.Label();
			this.labelPriorAuthDentiCal = new System.Windows.Forms.Label();
			this.textPriorAuth = new System.Windows.Forms.TextBox();
			this.textOrigRefNum = new System.Windows.Forms.TextBox();
			this.labelOrigRefNum = new System.Windows.Forms.Label();
			this.labelCorrectionType = new System.Windows.Forms.Label();
			this.labelPriorAuth = new System.Windows.Forms.Label();
			this.tabUB04 = new OpenPmsDental.UI.TabPage();
			this.panel4 = new System.Windows.Forms.Panel();
			this.groupBox4 = new OpenPmsDental.UI.GroupBox();
			this.butPickOrderProvInternal = new OpenPmsDental.UI.Button();
			this.textOrderingProviderOverride = new System.Windows.Forms.TextBox();
			this.butPickOrderProvReferral = new OpenPmsDental.UI.Button();
			this.butNoneOrderProv = new OpenPmsDental.UI.Button();
			this.groupDateOtherCondOrTreatment = new OpenPmsDental.UI.GroupBox();
			this.textDateOther = new OpenPmsDental.ValidDate();
			this.labelDateOtherQualifier = new System.Windows.Forms.Label();
			this.labelDateOther = new System.Windows.Forms.Label();
			this.comboDateOtherQualifier = new OpenPmsDental.UI.ComboBox();
			this.groupUb04 = new OpenPmsDental.UI.GroupBox();
			this.labelBillType = new System.Windows.Forms.Label();
			this.groupValueCodes = new OpenPmsDental.UI.GroupBox();
			this.textVC41dAmt = new System.Windows.Forms.TextBox();
			this.textVC41cAmt = new System.Windows.Forms.TextBox();
			this.textVC41bAmt = new System.Windows.Forms.TextBox();
			this.textVC41aAmt = new System.Windows.Forms.TextBox();
			this.textVC41dCode = new System.Windows.Forms.TextBox();
			this.textVC41cCode = new System.Windows.Forms.TextBox();
			this.textVC41bCode = new System.Windows.Forms.TextBox();
			this.textVC41aCode = new System.Windows.Forms.TextBox();
			this.labelVC41Amt = new System.Windows.Forms.Label();
			this.labelVC41Code = new System.Windows.Forms.Label();
			this.labelVC41d = new System.Windows.Forms.Label();
			this.labelVC41c = new System.Windows.Forms.Label();
			this.labelVC41b = new System.Windows.Forms.Label();
			this.labelVC41a = new System.Windows.Forms.Label();
			this.textVC40dAmt = new System.Windows.Forms.TextBox();
			this.textVC40cAmt = new System.Windows.Forms.TextBox();
			this.textVC40bAmt = new System.Windows.Forms.TextBox();
			this.textVC40aAmt = new System.Windows.Forms.TextBox();
			this.textVC40dCode = new System.Windows.Forms.TextBox();
			this.textVC40cCode = new System.Windows.Forms.TextBox();
			this.textVC40bCode = new System.Windows.Forms.TextBox();
			this.textVC40aCode = new System.Windows.Forms.TextBox();
			this.labelVC40Amt = new System.Windows.Forms.Label();
			this.labelVC40Code = new System.Windows.Forms.Label();
			this.labelVC40d = new System.Windows.Forms.Label();
			this.labelVC40c = new System.Windows.Forms.Label();
			this.labelVC40b = new System.Windows.Forms.Label();
			this.labelVC40a = new System.Windows.Forms.Label();
			this.labelVC41 = new System.Windows.Forms.Label();
			this.labelVC40 = new System.Windows.Forms.Label();
			this.labelVC39 = new System.Windows.Forms.Label();
			this.textVC39dAmt = new System.Windows.Forms.TextBox();
			this.textVC39cAmt = new System.Windows.Forms.TextBox();
			this.textVC39bAmt = new System.Windows.Forms.TextBox();
			this.textVC39aAmt = new System.Windows.Forms.TextBox();
			this.textVC39dCode = new System.Windows.Forms.TextBox();
			this.textVC39cCode = new System.Windows.Forms.TextBox();
			this.textVC39bCode = new System.Windows.Forms.TextBox();
			this.textVC39aCode = new System.Windows.Forms.TextBox();
			this.labelVC39Amt = new System.Windows.Forms.Label();
			this.labelVC39Code = new System.Windows.Forms.Label();
			this.labelVC39d = new System.Windows.Forms.Label();
			this.labelVC39c = new System.Windows.Forms.Label();
			this.labelVC39b = new System.Windows.Forms.Label();
			this.labelVC39a = new System.Windows.Forms.Label();
			this.groupBox1 = new OpenPmsDental.UI.GroupBox();
			this.labelCode10 = new System.Windows.Forms.Label();
			this.labelCode9 = new System.Windows.Forms.Label();
			this.labelCode8 = new System.Windows.Forms.Label();
			this.labelCode7 = new System.Windows.Forms.Label();
			this.labelCode6 = new System.Windows.Forms.Label();
			this.labelCode5 = new System.Windows.Forms.Label();
			this.labelCode4 = new System.Windows.Forms.Label();
			this.labelCode3 = new System.Windows.Forms.Label();
			this.labelCode2 = new System.Windows.Forms.Label();
			this.labelCode1 = new System.Windows.Forms.Label();
			this.labelCode0 = new System.Windows.Forms.Label();
			this.textCode10 = new System.Windows.Forms.TextBox();
			this.textCode9 = new System.Windows.Forms.TextBox();
			this.textCode8 = new System.Windows.Forms.TextBox();
			this.textCode7 = new System.Windows.Forms.TextBox();
			this.textCode6 = new System.Windows.Forms.TextBox();
			this.textCode5 = new System.Windows.Forms.TextBox();
			this.textCode4 = new System.Windows.Forms.TextBox();
			this.textCode3 = new System.Windows.Forms.TextBox();
			this.textCode2 = new System.Windows.Forms.TextBox();
			this.textCode1 = new System.Windows.Forms.TextBox();
			this.textCode0 = new System.Windows.Forms.TextBox();
			this.textBillType = new System.Windows.Forms.TextBox();
			this.labelAdmissionType = new System.Windows.Forms.Label();
			this.textPatientStatus = new System.Windows.Forms.TextBox();
			this.textAdmissionType = new System.Windows.Forms.TextBox();
			this.labelPatientStatus = new System.Windows.Forms.Label();
			this.labelAdmissionSource = new System.Windows.Forms.Label();
			this.textAdmissionSource = new System.Windows.Forms.TextBox();
			this.checkIsOutsideLab = new OpenPmsDental.UI.CheckBox();
			this.groupDateIllnessInjuryPreg = new OpenPmsDental.UI.GroupBox();
			this.comboDateIllnessQualifier = new OpenPmsDental.UI.ComboBox();
			this.textDateIllness = new OpenPmsDental.ValidDate();
			this.labelDateIllness = new System.Windows.Forms.Label();
			this.labelDateIllnessQualifier = new System.Windows.Forms.Label();
			this.tabCanadian = new OpenPmsDental.UI.TabPage();
			this.panel5 = new System.Windows.Forms.Panel();
			this.groupBox9 = new OpenPmsDental.UI.GroupBox();
			this.label73 = new System.Windows.Forms.Label();
			this.label72 = new System.Windows.Forms.Label();
			this.comboReferralReason = new OpenPmsDental.UI.ComboBox();
			this.textReferralProvider = new System.Windows.Forms.TextBox();
			this.textCanadaTransRefNum = new System.Windows.Forms.TextBox();
			this.textCanadianAccidentDate = new OpenPmsDental.ValidDate();
			this.groupCanadaOrthoPredeterm = new OpenPmsDental.UI.GroupBox();
			this.textCanadaExpectedPayCycle = new System.Windows.Forms.TextBox();
			this.textCanadaAnticipatedPayAmount = new System.Windows.Forms.TextBox();
			this.label82 = new System.Windows.Forms.Label();
			this.textCanadaNumPaymentsAnticipated = new System.Windows.Forms.TextBox();
			this.label81 = new System.Windows.Forms.Label();
			this.textCanadaTreatDuration = new System.Windows.Forms.TextBox();
			this.label80 = new System.Windows.Forms.Label();
			this.label79 = new System.Windows.Forms.Label();
			this.textCanadaInitialPayment = new System.Windows.Forms.TextBox();
			this.label78 = new System.Windows.Forms.Label();
			this.label77 = new System.Windows.Forms.Label();
			this.textDateCanadaEstTreatStartDate = new OpenPmsDental.ValidDate();
			this.groupBox8 = new OpenPmsDental.UI.GroupBox();
			this.checkImages = new OpenPmsDental.UI.CheckBox();
			this.checkXrays = new OpenPmsDental.UI.CheckBox();
			this.checkModels = new OpenPmsDental.UI.CheckBox();
			this.checkCorrespondence = new OpenPmsDental.UI.CheckBox();
			this.checkEmail = new OpenPmsDental.UI.CheckBox();
			this.label76 = new System.Windows.Forms.Label();
			this.groupMaxPros = new OpenPmsDental.UI.GroupBox();
			this.comboMaxProsth = new OpenPmsDental.UI.ComboBox();
			this.label69 = new System.Windows.Forms.Label();
			this.textDateInitialUpper = new OpenPmsDental.ValidDate();
			this.label70 = new System.Windows.Forms.Label();
			this.comboMaxProsthMaterial = new OpenPmsDental.UI.ComboBox();
			this.label71 = new System.Windows.Forms.Label();
			this.butReverse = new OpenPmsDental.UI.Button();
			this.groupMandPros = new OpenPmsDental.UI.GroupBox();
			this.comboMandProsth = new System.Windows.Forms.ComboBox();
			this.label66 = new System.Windows.Forms.Label();
			this.textDateInitialLower = new OpenPmsDental.ValidDate();
			this.label67 = new System.Windows.Forms.Label();
			this.comboMandProsthMaterial = new OpenPmsDental.UI.ComboBox();
			this.label68 = new System.Windows.Forms.Label();
			this.textMissingTeeth = new System.Windows.Forms.TextBox();
			this.butMissingTeethHelp = new OpenPmsDental.UI.Button();
			this.labelCanadaMissingTeeth = new System.Windows.Forms.Label();
			this.label43 = new System.Windows.Forms.Label();
			this.labelExtractedTeeth = new System.Windows.Forms.Label();
			this.checkCanadianIsOrtho = new OpenPmsDental.UI.CheckBox();
			this.listExtractedTeeth = new OpenPmsDental.UI.ListBox();
			this.tabHistory = new OpenPmsDental.UI.TabPage();
			this.labelHistoryNone = new System.Windows.Forms.Label();
			this.butAdd = new OpenPmsDental.UI.Button();
			this.gridStatusHistory = new OpenPmsDental.UI.GridOD();
			this.butViewEra = new OpenPmsDental.UI.Button();
			this.butPickProvTreat = new OpenPmsDental.UI.Button();
			this.butPickProvBill = new OpenPmsDental.UI.Button();
			this.butResend = new OpenPmsDental.UI.Button();
			this.labelDelivery = new System.Windows.Forms.Label();
			this.labelDeliveryState = new System.Windows.Forms.Label();
			this.butClaimsToSend = new OpenPmsDental.UI.Button();
			this.butSendAgain = new OpenPmsDental.UI.Button();
			this.butSendNow = new OpenPmsDental.UI.Button();
			this.textDateSent = new OpenPmsDental.ValidDate();
			this.labelDateSent = new System.Windows.Forms.Label();
			this.comboClaimForm = new OpenPmsDental.UI.ComboBox();
			this.label87 = new System.Windows.Forms.Label();
			this.comboMedType = new OpenPmsDental.UI.ComboBox();
			this.label86 = new System.Windows.Forms.Label();
			this.comboClaimType = new OpenPmsDental.UI.ComboBox();
			this.butHistory = new OpenPmsDental.UI.Button();
			this.textReasonUnder = new System.Windows.Forms.TextBox();
			this.label4 = new System.Windows.Forms.Label();
			this.gridPay = new OpenPmsDental.UI.GridOD();
			this.groupEnterPayment = new OpenPmsDental.UI.GroupBox();
			this.butPaySupp = new OpenPmsDental.UI.Button();
			this.butPayTotal = new OpenPmsDental.UI.Button();
			this.butPayProc = new OpenPmsDental.UI.Button();
			this.butSavePayment = new OpenPmsDental.UI.Button();
			this.butUndoPayment = new OpenPmsDental.UI.Button();
			this.butWriteOffUnpaid = new OpenPmsDental.UI.Button();
			this.butDeductiblePayment = new OpenPmsDental.UI.Button();
			this.textAllowedTotal = new OpenPmsDental.ValidDouble();
			this.label20 = new System.Windows.Forms.Label();
			this.butSend = new OpenPmsDental.UI.Button();
			this.gridProc = new OpenPmsDental.UI.GridOD();
			this.butSplit = new OpenPmsDental.UI.Button();
			this.butLabel = new OpenPmsDental.UI.Button();
			this.comboClinic = new OpenPmsDental.UI.ComboBoxClinicPicker();
			this.textDateService = new OpenPmsDental.ValidDate();
			this.textWriteOff = new OpenPmsDental.ValidDouble();
			this.textInsPayEst = new System.Windows.Forms.TextBox();
			this.textInsPayAmt = new OpenPmsDental.ValidDouble();
			this.textClaimFee = new System.Windows.Forms.TextBox();
			this.textDedApplied = new OpenPmsDental.ValidDouble();
			this.textPredeterm = new System.Windows.Forms.TextBox();
			this.textDateSentOrig = new OpenPmsDental.ValidDate();
			this.textDateRec = new OpenPmsDental.ValidDate();
			this.butPreview = new OpenPmsDental.UI.Button();
			this.butPrint = new OpenPmsDental.UI.Button();
			this.butRecalc = new OpenPmsDental.UI.Button();
			this.butDelete = new OpenPmsDental.UI.Button();
			this.butSave = new OpenPmsDental.UI.Button();
			this.groupBox3 = new OpenPmsDental.UI.GroupBox();
			this.butOtherNone = new OpenPmsDental.UI.Button();
			this.butOtherCovChange = new OpenPmsDental.UI.Button();
			this.comboPatRelat2 = new OpenPmsDental.UI.ComboBox();
			this.label10 = new System.Windows.Forms.Label();
			this.textPlan2 = new System.Windows.Forms.TextBox();
			this.groupBox2 = new OpenPmsDental.UI.GroupBox();
			this.comboPatRelat = new OpenPmsDental.UI.ComboBox();
			this.label5 = new System.Windows.Forms.Label();
			this.textPlan = new System.Windows.Forms.TextBox();
			this.label9 = new System.Windows.Forms.Label();
			this.label2 = new System.Windows.Forms.Label();
			this.comboProvTreat = new OpenPmsDental.UI.ComboBox();
			this.comboProvBill = new OpenPmsDental.UI.ComboBox();
			this.label21 = new System.Windows.Forms.Label();
			this.labelPredeterm = new System.Windows.Forms.Label();
			this.labelDateService = new System.Windows.Forms.Label();
			this.label3 = new System.Windows.Forms.Label();
			this.label1 = new System.Windows.Forms.Label();
			this.label6 = new System.Windows.Forms.Label();
			this.label8 = new System.Windows.Forms.Label();
			this._recalcErrorProvider = new System.Windows.Forms.ErrorProvider(this.components);
			this.comboClaimStatus = new OpenPmsDental.UI.ComboBox();
			this.textPatResp = new OpenPmsDental.ValidDouble();
			this.groupBoxPendingPayment = new OpenPmsDental.UI.GroupBox();
			this.butInsuranceOverpaid = new OpenPmsDental.UI.Button();
			this.butInsuranceUnderpaid = new OpenPmsDental.UI.Button();
			this.groupFinalizePayment.SuspendLayout();
			this.tabControlMain.SuspendLayout();
			this.tabGeneral.SuspendLayout();
			this.panel2.SuspendLayout();
			this.groupProsth.SuspendLayout();
			this.groupReferral.SuspendLayout();
			this.groupAccident.SuspendLayout();
			this.groupOrtho.SuspendLayout();
			this.tabAttachments.SuspendLayout();
			this.panel1.SuspendLayout();
			this.tabControlAttach.SuspendLayout();
			this.tabDXC.SuspendLayout();
			this.tabNEA.SuspendLayout();
			this.groupAttachments.SuspendLayout();
			this.groupAttachedImages.SuspendLayout();
			this.tabEDS.SuspendLayout();
			this.tabCanadianAttachments.SuspendLayout();
			this.groupCanadianAttachedImages.SuspendLayout();
			this.tabMisc.SuspendLayout();
			this.panel3.SuspendLayout();
			this.tabUB04.SuspendLayout();
			this.panel4.SuspendLayout();
			this.groupBox4.SuspendLayout();
			this.groupDateOtherCondOrTreatment.SuspendLayout();
			this.groupUb04.SuspendLayout();
			this.groupValueCodes.SuspendLayout();
			this.groupBox1.SuspendLayout();
			this.groupDateIllnessInjuryPreg.SuspendLayout();
			this.tabCanadian.SuspendLayout();
			this.panel5.SuspendLayout();
			this.groupBox9.SuspendLayout();
			this.groupCanadaOrthoPredeterm.SuspendLayout();
			this.groupBox8.SuspendLayout();
			this.groupMaxPros.SuspendLayout();
			this.groupMandPros.SuspendLayout();
			this.tabHistory.SuspendLayout();
			this.groupEnterPayment.SuspendLayout();
			this.groupBox3.SuspendLayout();
			this.groupBox2.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this._recalcErrorProvider)).BeginInit();
			this.groupBoxPendingPayment.SuspendLayout();
			this.SuspendLayout();
			// 
			// label30
			// 
			this.label30.AutoSize = true;
			this.label30.Location = new System.Drawing.Point(358, 16);
			this.label30.Name = "label30";
			this.label30.Size = new System.Drawing.Size(42, 13);
			this.label30.TabIndex = 48;
			this.label30.Text = "amount";
			// 
			// label31
			// 
			this.label31.AutoSize = true;
			this.label31.Location = new System.Drawing.Point(314, 16);
			this.label31.Name = "label31";
			this.label31.Size = new System.Drawing.Size(31, 13);
			this.label31.TabIndex = 47;
			this.label31.Text = "code";
			// 
			// label32
			// 
			this.label32.AutoSize = true;
			this.label32.Location = new System.Drawing.Point(295, 92);
			this.label32.Name = "label32";
			this.label32.Size = new System.Drawing.Size(13, 13);
			this.label32.TabIndex = 46;
			this.label32.Text = "d";
			// 
			// label33
			// 
			this.label33.AutoSize = true;
			this.label33.Location = new System.Drawing.Point(295, 73);
			this.label33.Name = "label33";
			this.label33.Size = new System.Drawing.Size(13, 13);
			this.label33.TabIndex = 45;
			this.label33.Text = "c";
			// 
			// label34
			// 
			this.label34.AutoSize = true;
			this.label34.Location = new System.Drawing.Point(295, 54);
			this.label34.Name = "label34";
			this.label34.Size = new System.Drawing.Size(13, 13);
			this.label34.TabIndex = 44;
			this.label34.Text = "b";
			// 
			// label35
			// 
			this.label35.AutoSize = true;
			this.label35.Location = new System.Drawing.Point(295, 35);
			this.label35.Name = "label35";
			this.label35.Size = new System.Drawing.Size(13, 13);
			this.label35.TabIndex = 43;
			this.label35.Text = "a";
			// 
			// contextMenuAttachments
			// 
			this.contextMenuAttachments.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.menuItemOpen,
            this.menuItemRename,
            this.menuItemRemove});
			this.contextMenuAttachments.Opening += new System.ComponentModel.CancelEventHandler(this.contextMenuAttachments_Popup);
			// 
			// menuItemOpen
			// 
			this.menuItemOpen.Text = "Open";
			this.menuItemOpen.Click += new System.EventHandler(this.menuItemOpen_Click);
			// 
			// menuItemRename
			// 
			this.menuItemRename.Text = "Rename";
			this.menuItemRename.Click += new System.EventHandler(this.menuItemRename_Click);
			// 
			// menuItemRemove
			// 
			this.menuItemRemove.Text = "Remove";
			this.menuItemRemove.Click += new System.EventHandler(this.menuItemRemove_Click);
			// 
			// contextAdjust
			// 
			this.contextAdjust.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.menuItemAddAdj});
			this.contextAdjust.Opening += new System.ComponentModel.CancelEventHandler(this.contextAdjust_Popup);
			// 
			// menuItemAddAdj
			// 
			this.menuItemAddAdj.Enabled = false;
			this.menuItemAddAdj.Text = "Add Adjustment";
			this.menuItemAddAdj.Click += new System.EventHandler(this.menuItemAddAdj_Click);
			// 
			// butViewEob
			// 
			this.butViewEob.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butViewEob.Location = new System.Drawing.Point(108, 444);
			this.butViewEob.Name = "butViewEob";
			this.butViewEob.Size = new System.Drawing.Size(94, 23);
			this.butViewEob.TabIndex = 266;
			this.butViewEob.Text = "View EOB";
			this.butViewEob.Click += new System.EventHandler(this.butViewEob_Click);
			// 
			// groupFinalizePayment
			// 
			this.groupFinalizePayment.Controls.Add(this.butBatch);
			this.groupFinalizePayment.Controls.Add(this.butThisClaimOnly);
			this.groupFinalizePayment.Controls.Add(this.labelBatch);
			this.groupFinalizePayment.Location = new System.Drawing.Point(585, 475);
			this.groupFinalizePayment.Name = "groupFinalizePayment";
			this.groupFinalizePayment.Size = new System.Drawing.Size(184, 121);
			this.groupFinalizePayment.TabIndex = 265;
			this.groupFinalizePayment.Text = "Finalize Payment";
			// 
			// butBatch
			// 
			this.butBatch.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butBatch.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butBatch.Location = new System.Drawing.Point(8, 23);
			this.butBatch.Name = "butBatch";
			this.butBatch.Size = new System.Drawing.Size(104, 23);
			this.butBatch.TabIndex = 150;
			this.butBatch.Text = "Batch";
			this.butBatch.Click += new System.EventHandler(this.butBatch_Click);
			// 
			// butThisClaimOnly
			// 
			this.butThisClaimOnly.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butThisClaimOnly.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butThisClaimOnly.Location = new System.Drawing.Point(8, 90);
			this.butThisClaimOnly.Name = "butThisClaimOnly";
			this.butThisClaimOnly.Size = new System.Drawing.Size(104, 23);
			this.butThisClaimOnly.TabIndex = 264;
			this.butThisClaimOnly.Text = "This Claim";
			this.butThisClaimOnly.Click += new System.EventHandler(this.butThisClaimOnly_Click);
			// 
			// labelBatch
			// 
			this.labelBatch.Location = new System.Drawing.Point(8, 50);
			this.labelBatch.Name = "labelBatch";
			this.labelBatch.Size = new System.Drawing.Size(168, 36);
			this.labelBatch.TabIndex = 151;
			this.labelBatch.Text = "Click Batch after entering all ins payments for one EOB; or";
			this.labelBatch.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// tabControlMain
			// 
			this.tabControlMain.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.tabControlMain.Controls.Add(this.tabGeneral);
			this.tabControlMain.Controls.Add(this.tabHistory);
			this.tabControlMain.Controls.Add(this.tabMisc);
			this.tabControlMain.Controls.Add(this.tabAttachments);
			this.tabControlMain.Controls.Add(this.tabUB04);
			this.tabControlMain.Controls.Add(this.tabCanadian);
			this.tabControlMain.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F);
			this.tabControlMain.Location = new System.Drawing.Point(8, 604);
			this.tabControlMain.Name = "tabControlMain";
			this.tabControlMain.Size = new System.Drawing.Size(1152, 362);
			this.tabControlMain.TabIndex = 133;
			this.tabControlMain.SelectedIndexChanged += new System.EventHandler(this.tabControlMain_SelectedIndexChanged);
			// 
			// tabGeneral
			// 
			this.tabGeneral.Controls.Add(this.panel2);
			this.tabGeneral.Location = new System.Drawing.Point(2, 21);
			this.tabGeneral.Name = "tabGeneral";
			this.tabGeneral.Size = new System.Drawing.Size(1144, 339);
			this.tabGeneral.TabIndex = 2;
			this.tabGeneral.Text = "General";
			// 
			// panel2
			// 
			this.panel2.AutoScroll = true;
			this.panel2.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
			this.panel2.Controls.Add(this.groupProsth);
			this.panel2.Controls.Add(this.groupReferral);
			this.panel2.Controls.Add(this.groupAccident);
			this.panel2.Controls.Add(this.groupOrtho);
			this.panel2.Controls.Add(this.comboEmployRelated);
			this.panel2.Controls.Add(this.labelNote);
			this.panel2.Controls.Add(this.comboPlaceService);
			this.panel2.Controls.Add(this.textNote);
			this.panel2.Controls.Add(this.label48);
			this.panel2.Controls.Add(this.label49);
			this.panel2.Dock = System.Windows.Forms.DockStyle.Fill;
			this.panel2.Location = new System.Drawing.Point(0, 0);
			this.panel2.Name = "panel2";
			this.panel2.Size = new System.Drawing.Size(1144, 141);
			this.panel2.TabIndex = 150;
			// 
			// groupProsth
			// 
			this.groupProsth.Controls.Add(this.labelMissingTeeth);
			this.groupProsth.Controls.Add(this.textPriorDate);
			this.groupProsth.Controls.Add(this.label18);
			this.groupProsth.Controls.Add(this.radioProsthN);
			this.groupProsth.Controls.Add(this.radioProsthR);
			this.groupProsth.Controls.Add(this.radioProsthI);
			this.groupProsth.Controls.Add(this.label16);
			this.groupProsth.Location = new System.Drawing.Point(8, 8);
			this.groupProsth.Name = "groupProsth";
			this.groupProsth.Size = new System.Drawing.Size(377, 134);
			this.groupProsth.TabIndex = 9;
			this.groupProsth.Text = "Crown, Bridge, or Denture";
			// 
			// labelMissingTeeth
			// 
			this.labelMissingTeeth.Location = new System.Drawing.Point(8, 94);
			this.labelMissingTeeth.Name = "labelMissingTeeth";
			this.labelMissingTeeth.Size = new System.Drawing.Size(361, 32);
			this.labelMissingTeeth.TabIndex = 28;
			this.labelMissingTeeth.Text = "For bridges, dentures, and partials, missing teeth must have been correctly enter" +
    "ed in the Chart module. ";
			// 
			// textPriorDate
			// 
			this.textPriorDate.Location = new System.Drawing.Point(168, 47);
			this.textPriorDate.Name = "textPriorDate";
			this.textPriorDate.Size = new System.Drawing.Size(64, 23);
			this.textPriorDate.TabIndex = 3;
			// 
			// label18
			// 
			this.label18.Location = new System.Drawing.Point(8, 74);
			this.label18.Name = "label18";
			this.label18.Size = new System.Drawing.Size(263, 18);
			this.label18.TabIndex = 29;
			this.label18.Text = "(Might need a note. Might need to attach x-ray)";
			// 
			// radioProsthN
			// 
			this.radioProsthN.Location = new System.Drawing.Point(168, 23);
			this.radioProsthN.Name = "radioProsthN";
			this.radioProsthN.Size = new System.Drawing.Size(41, 20);
			this.radioProsthN.TabIndex = 0;
			this.radioProsthN.Text = "No";
			this.radioProsthN.Click += new System.EventHandler(this.radioProsthN_Click);
			// 
			// radioProsthR
			// 
			this.radioProsthR.Location = new System.Drawing.Point(275, 23);
			this.radioProsthR.Name = "radioProsthR";
			this.radioProsthR.Size = new System.Drawing.Size(94, 20);
			this.radioProsthR.TabIndex = 2;
			this.radioProsthR.Text = "Replacement";
			this.radioProsthR.Click += new System.EventHandler(this.radioProsthR_Click);
			// 
			// radioProsthI
			// 
			this.radioProsthI.Location = new System.Drawing.Point(215, 23);
			this.radioProsthI.Name = "radioProsthI";
			this.radioProsthI.Size = new System.Drawing.Size(54, 20);
			this.radioProsthI.TabIndex = 1;
			this.radioProsthI.Text = "Initial";
			this.radioProsthI.Click += new System.EventHandler(this.radioProsthI_Click);
			// 
			// label16
			// 
			this.label16.Location = new System.Drawing.Point(26, 47);
			this.label16.Name = "label16";
			this.label16.Size = new System.Drawing.Size(136, 23);
			this.label16.TabIndex = 16;
			this.label16.Text = "Prior Date of Placement";
			this.label16.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// groupReferral
			// 
			this.groupReferral.Controls.Add(this.label45);
			this.groupReferral.Controls.Add(this.textRefProv);
			this.groupReferral.Controls.Add(this.butReferralEdit);
			this.groupReferral.Controls.Add(this.label47);
			this.groupReferral.Controls.Add(this.butReferralNone);
			this.groupReferral.Controls.Add(this.butReferralSelect);
			this.groupReferral.Controls.Add(this.textRefNum);
			this.groupReferral.Controls.Add(this.label46);
			this.groupReferral.Location = new System.Drawing.Point(394, 150);
			this.groupReferral.Name = "groupReferral";
			this.groupReferral.Size = new System.Drawing.Size(317, 143);
			this.groupReferral.TabIndex = 118;
			this.groupReferral.Text = "Claim Referral";
			// 
			// label45
			// 
			this.label45.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label45.Location = new System.Drawing.Point(8, 23);
			this.label45.Name = "label45";
			this.label45.Size = new System.Drawing.Size(287, 32);
			this.label45.TabIndex = 133;
			this.label45.Text = "Only enter referring provider and referral number if required by your insurance c" +
    "arrier.";
			// 
			// textRefProv
			// 
			this.textRefProv.BackColor = System.Drawing.SystemColors.Window;
			this.textRefProv.AutoSize = false;
			this.textRefProv.Location = new System.Drawing.Point(126, 57);
			this.textRefProv.Name = "textRefProv";
			this.textRefProv.ReadOnly = true;
			this.textRefProv.Size = new System.Drawing.Size(183, 23);
			this.textRefProv.TabIndex = 139;
			// 
			// butReferralEdit
			// 
			this.butReferralEdit.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butReferralEdit.Location = new System.Drawing.Point(252, 84);
			this.butReferralEdit.Name = "butReferralEdit";
			this.butReferralEdit.Size = new System.Drawing.Size(57, 24);
			this.butReferralEdit.TabIndex = 144;
			this.butReferralEdit.Text = "Edit";
			this.butReferralEdit.Click += new System.EventHandler(this.butReferralEdit_Click);
			// 
			// label47
			// 
			this.label47.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label47.Location = new System.Drawing.Point(12, 57);
			this.label47.Name = "label47";
			this.label47.Size = new System.Drawing.Size(108, 23);
			this.label47.TabIndex = 131;
			this.label47.Text = "Referring Provider";
			this.label47.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// butReferralNone
			// 
			this.butReferralNone.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butReferralNone.Location = new System.Drawing.Point(126, 84);
			this.butReferralNone.Name = "butReferralNone";
			this.butReferralNone.Size = new System.Drawing.Size(57, 24);
			this.butReferralNone.TabIndex = 135;
			this.butReferralNone.Text = "&None";
			this.butReferralNone.Click += new System.EventHandler(this.butReferralNone_Click);
			// 
			// butReferralSelect
			// 
			this.butReferralSelect.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butReferralSelect.Location = new System.Drawing.Point(189, 84);
			this.butReferralSelect.Name = "butReferralSelect";
			this.butReferralSelect.Size = new System.Drawing.Size(57, 24);
			this.butReferralSelect.TabIndex = 138;
			this.butReferralSelect.Text = "Select";
			this.butReferralSelect.Click += new System.EventHandler(this.butReferralSelect_Click);
			// 
			// textRefNum
			// 
			this.textRefNum.Location = new System.Drawing.Point(126, 112);
			this.textRefNum.Name = "textRefNum";
			this.textRefNum.Size = new System.Drawing.Size(183, 23);
			this.textRefNum.TabIndex = 127;
			// 
			// label46
			// 
			this.label46.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label46.Location = new System.Drawing.Point(20, 112);
			this.label46.Name = "label46";
			this.label46.Size = new System.Drawing.Size(100, 23);
			this.label46.TabIndex = 132;
			this.label46.Text = "Referral Number";
			this.label46.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// groupAccident
			// 
			this.groupAccident.Controls.Add(this.comboAccident);
			this.groupAccident.Controls.Add(this.label44);
			this.groupAccident.Controls.Add(this.textAccidentDate);
			this.groupAccident.Controls.Add(this.label42);
			this.groupAccident.Controls.Add(this.textAccidentST);
			this.groupAccident.Controls.Add(this.labelAccidentST);
			this.groupAccident.Location = new System.Drawing.Point(8, 208);
			this.groupAccident.Name = "groupAccident";
			this.groupAccident.Size = new System.Drawing.Size(377, 108);
			this.groupAccident.TabIndex = 149;
			this.groupAccident.Text = "Accident";
			// 
			// comboAccident
			// 
			this.comboAccident.Location = new System.Drawing.Point(168, 23);
			this.comboAccident.Name = "comboAccident";
			this.comboAccident.Size = new System.Drawing.Size(100, 23);
			this.comboAccident.TabIndex = 142;
			// 
			// label44
			// 
			this.label44.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label44.Location = new System.Drawing.Point(74, 50);
			this.label44.Name = "label44";
			this.label44.Size = new System.Drawing.Size(88, 23);
			this.label44.TabIndex = 130;
			this.label44.Text = "Accident Date";
			this.label44.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textAccidentDate
			// 
			this.textAccidentDate.AutoSize = false;
			this.textAccidentDate.Location = new System.Drawing.Point(168, 50);
			this.textAccidentDate.Name = "textAccidentDate";
			this.textAccidentDate.Size = new System.Drawing.Size(76, 23);
			this.textAccidentDate.TabIndex = 128;
			// 
			// label42
			// 
			this.label42.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label42.Location = new System.Drawing.Point(62, 23);
			this.label42.Name = "label42";
			this.label42.Size = new System.Drawing.Size(100, 23);
			this.label42.TabIndex = 143;
			this.label42.Text = "Accident Related";
			this.label42.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textAccidentST
			// 
			this.textAccidentST.Location = new System.Drawing.Point(168, 77);
			this.textAccidentST.Name = "textAccidentST";
			this.textAccidentST.Size = new System.Drawing.Size(32, 23);
			this.textAccidentST.TabIndex = 129;
			// 
			// labelAccidentST
			// 
			this.labelAccidentST.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.labelAccidentST.Location = new System.Drawing.Point(74, 77);
			this.labelAccidentST.Name = "labelAccidentST";
			this.labelAccidentST.Size = new System.Drawing.Size(88, 23);
			this.labelAccidentST.TabIndex = 134;
			this.labelAccidentST.Text = "Accident State";
			this.labelAccidentST.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// groupOrtho
			// 
			this.groupOrtho.Controls.Add(this.textOrthoTotalM);
			this.groupOrtho.Controls.Add(this.label96);
			this.groupOrtho.Controls.Add(this.textOrthoDate);
			this.groupOrtho.Controls.Add(this.labelOrthoDate);
			this.groupOrtho.Controls.Add(this.textOrthoRemainM);
			this.groupOrtho.Controls.Add(this.checkIsOrtho);
			this.groupOrtho.Controls.Add(this.labelOrthoRemainM);
			this.groupOrtho.Location = new System.Drawing.Point(394, 8);
			this.groupOrtho.Name = "groupOrtho";
			this.groupOrtho.Size = new System.Drawing.Size(317, 134);
			this.groupOrtho.TabIndex = 11;
			this.groupOrtho.Text = "Ortho";
			// 
			// textOrthoTotalM
			// 
			this.textOrthoTotalM.AutoSize = false;
			this.textOrthoTotalM.Location = new System.Drawing.Point(126, 74);
			this.textOrthoTotalM.Name = "textOrthoTotalM";
			this.textOrthoTotalM.Size = new System.Drawing.Size(40, 23);
			this.textOrthoTotalM.TabIndex = 105;
			// 
			// label96
			// 
			this.label96.Location = new System.Drawing.Point(36, 74);
			this.label96.Name = "label96";
			this.label96.Size = new System.Drawing.Size(84, 23);
			this.label96.TabIndex = 106;
			this.label96.Text = "Months Total";
			this.label96.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textOrthoDate
			// 
			this.textOrthoDate.AutoSize = false;
			this.textOrthoDate.Location = new System.Drawing.Point(126, 47);
			this.textOrthoDate.Name = "textOrthoDate";
			this.textOrthoDate.Size = new System.Drawing.Size(64, 23);
			this.textOrthoDate.TabIndex = 1;
			// 
			// labelOrthoDate
			// 
			this.labelOrthoDate.Location = new System.Drawing.Point(12, 47);
			this.labelOrthoDate.Name = "labelOrthoDate";
			this.labelOrthoDate.Size = new System.Drawing.Size(108, 23);
			this.labelOrthoDate.TabIndex = 104;
			this.labelOrthoDate.Text = "Date of Placement";
			this.labelOrthoDate.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textOrthoRemainM
			// 
			this.textOrthoRemainM.AutoSize = false;
			this.textOrthoRemainM.Location = new System.Drawing.Point(126, 101);
			this.textOrthoRemainM.Name = "textOrthoRemainM";
			this.textOrthoRemainM.Size = new System.Drawing.Size(40, 23);
			this.textOrthoRemainM.TabIndex = 2;
			// 
			// checkIsOrtho
			// 
			this.checkIsOrtho.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkIsOrtho.Location = new System.Drawing.Point(126, 23);
			this.checkIsOrtho.Name = "checkIsOrtho";
			this.checkIsOrtho.Size = new System.Drawing.Size(87, 20);
			this.checkIsOrtho.TabIndex = 0;
			this.checkIsOrtho.Text = "Is For Ortho";
			// 
			// labelOrthoRemainM
			// 
			this.labelOrthoRemainM.Location = new System.Drawing.Point(8, 101);
			this.labelOrthoRemainM.Name = "labelOrthoRemainM";
			this.labelOrthoRemainM.Size = new System.Drawing.Size(112, 23);
			this.labelOrthoRemainM.TabIndex = 102;
			this.labelOrthoRemainM.Text = "Months Remaining";
			this.labelOrthoRemainM.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboEmployRelated
			// 
			this.comboEmployRelated.Location = new System.Drawing.Point(176, 177);
			this.comboEmployRelated.Name = "comboEmployRelated";
			this.comboEmployRelated.Size = new System.Drawing.Size(156, 23);
			this.comboEmployRelated.TabIndex = 141;
			// 
			// labelNote
			// 
			this.labelNote.Location = new System.Drawing.Point(724, 8);
			this.labelNote.Name = "labelNote";
			this.labelNote.Size = new System.Drawing.Size(412, 16);
			this.labelNote.TabIndex = 19;
			this.labelNote.Text = "Claim Note (this will show on the claim when submitted)";
			// 
			// comboPlaceService
			// 
			this.comboPlaceService.Location = new System.Drawing.Point(176, 150);
			this.comboPlaceService.Name = "comboPlaceService";
			this.comboPlaceService.Size = new System.Drawing.Size(156, 23);
			this.comboPlaceService.TabIndex = 140;
			// 
			// textNote
			// 
			this.textNote.AcceptsTab = true;
			this.textNote.BackColor = System.Drawing.SystemColors.Window;
			this.textNote.DetectLinksEnabled = false;
			this.textNote.DetectUrls = false;
			this.textNote.Location = new System.Drawing.Point(724, 26);
			this.textNote.MaxLength = 400;
			this.textNote.Name = "textNote";
			this.textNote.QuickPasteType = OpenPmsDentalBusiness.EnumQuickPasteType.Claim;
			this.textNote.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textNote.Size = new System.Drawing.Size(412, 136);
			this.textNote.TabIndex = 118;
			this.textNote.Text = "";
			// 
			// label48
			// 
			this.label48.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label48.Location = new System.Drawing.Point(74, 150);
			this.label48.Name = "label48";
			this.label48.Size = new System.Drawing.Size(96, 23);
			this.label48.TabIndex = 136;
			this.label48.Text = "Place of Service";
			this.label48.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label49
			// 
			this.label49.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label49.Location = new System.Drawing.Point(46, 177);
			this.label49.Name = "label49";
			this.label49.Size = new System.Drawing.Size(124, 23);
			this.label49.TabIndex = 137;
			this.label49.Text = "Employment Related";
			this.label49.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// tabAttachments
			// 
			this.tabAttachments.Controls.Add(this.panel1);
			this.tabAttachments.Location = new System.Drawing.Point(2, 21);
			this.tabAttachments.Name = "tabAttachments";
			this.tabAttachments.Padding = new System.Windows.Forms.Padding(3);
			this.tabAttachments.Size = new System.Drawing.Size(1144, 282);
			this.tabAttachments.TabIndex = 6;
			this.tabAttachments.Text = "Attachments";
			// 
			// panel1
			// 
			this.panel1.AutoScroll = true;
			this.panel1.Controls.Add(this.tabControlAttach);
			this.panel1.Dock = System.Windows.Forms.DockStyle.Fill;
			this.panel1.Location = new System.Drawing.Point(3, 3);
			this.panel1.Name = "panel1";
			this.panel1.Size = new System.Drawing.Size(1138, 135);
			this.panel1.TabIndex = 153;
			// 
			// tabControlAttach
			// 
			this.tabControlAttach.Controls.Add(this.tabDXC);
			this.tabControlAttach.Controls.Add(this.tabNEA);
			this.tabControlAttach.Controls.Add(this.tabEDS);
			this.tabControlAttach.Controls.Add(this.tabCanadianAttachments);
			this.tabControlAttach.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F);
			this.tabControlAttach.Location = new System.Drawing.Point(8, 8);
			this.tabControlAttach.Name = "tabControlAttach";
			this.tabControlAttach.Size = new System.Drawing.Size(912, 266);
			this.tabControlAttach.TabIndex = 152;
			// 
			// tabDXC
			// 
			this.tabDXC.Controls.Add(this.labelWorkflowMsg);
			this.tabDXC.Controls.Add(this.labelDxcAttachmentState);
			this.tabDXC.Location = new System.Drawing.Point(2, 21);
			this.tabDXC.Name = "tabDXC";
			this.tabDXC.Padding = new System.Windows.Forms.Padding(3);
			this.tabDXC.Size = new System.Drawing.Size(667, 198);
			this.tabDXC.TabIndex = 1;
			this.tabDXC.Text = "DentalXChange";
			// 
			// labelWorkflowMsg
			// 
			this.labelWorkflowMsg.Location = new System.Drawing.Point(8, 8);
			this.labelWorkflowMsg.Name = "labelWorkflowMsg";
			this.labelWorkflowMsg.Size = new System.Drawing.Size(263, 27);
			this.labelWorkflowMsg.TabIndex = 155;
			this.labelWorkflowMsg.Text = "Use right-click options on Claim";
			//
			// labelDxcAttachmentState
			//
			this.labelDxcAttachmentState.Location = new System.Drawing.Point(8, 37);
			this.labelDxcAttachmentState.Name = "labelDxcAttachmentState";
			this.labelDxcAttachmentState.Size = new System.Drawing.Size(650, 40);
			this.labelDxcAttachmentState.TabIndex = 156;
			this.labelDxcAttachmentState.Text = "No attachments submitted to DentalXChange.";
			// 
			// tabNEA
			// 
			this.tabNEA.Controls.Add(this.groupAttachments);
			this.tabNEA.Controls.Add(this.groupAttachedImages);
			this.tabNEA.Location = new System.Drawing.Point(2, 21);
			this.tabNEA.Name = "tabNEA";
			this.tabNEA.Padding = new System.Windows.Forms.Padding(3);
			this.tabNEA.Size = new System.Drawing.Size(667, 243);
			this.tabNEA.TabIndex = 0;
			this.tabNEA.Text = "NEA/Manual";
			// 
			// groupAttachments
			// 
			this.groupAttachments.Controls.Add(this.label65);
			this.groupAttachments.Controls.Add(this.textAttachID);
			this.groupAttachments.Controls.Add(this.label64);
			this.groupAttachments.Controls.Add(this.radioAttachElect);
			this.groupAttachments.Controls.Add(this.radioAttachMail);
			this.groupAttachments.Controls.Add(this.checkAttachMisc);
			this.groupAttachments.Controls.Add(this.checkAttachPerio);
			this.groupAttachments.Controls.Add(this.checkAttachNarrative);
			this.groupAttachments.Controls.Add(this.checkAttachEoB);
			this.groupAttachments.Controls.Add(this.label63);
			this.groupAttachments.Controls.Add(this.textAttachModels);
			this.groupAttachments.Controls.Add(this.labelOralImages);
			this.groupAttachments.Controls.Add(this.textAttachImages);
			this.groupAttachments.Controls.Add(this.labelRadiographs);
			this.groupAttachments.Controls.Add(this.textRadiographs);
			this.groupAttachments.Location = new System.Drawing.Point(8, 8);
			this.groupAttachments.Name = "groupAttachments";
			this.groupAttachments.Size = new System.Drawing.Size(440, 227);
			this.groupAttachments.TabIndex = 149;
			this.groupAttachments.Text = "Attachments";
			// 
			// label65
			// 
			this.label65.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label65.Location = new System.Drawing.Point(8, 23);
			this.label65.Name = "label65";
			this.label65.Size = new System.Drawing.Size(313, 18);
			this.label65.TabIndex = 152;
			this.label65.Text = "The attachments indicated here must be sent separately.";
			// 
			// textAttachID
			// 
			this.textAttachID.Location = new System.Drawing.Point(288, 196);
			this.textAttachID.Name = "textAttachID";
			this.textAttachID.Size = new System.Drawing.Size(144, 23);
			this.textAttachID.TabIndex = 133;
			// 
			// label64
			// 
			this.label64.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label64.Location = new System.Drawing.Point(170, 148);
			this.label64.Name = "label64";
			this.label64.Size = new System.Drawing.Size(149, 32);
			this.label64.TabIndex = 134;
			this.label64.Text = "Attachment ID Number\r\n(example: NEA#1234567)";
			this.label64.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// radioAttachElect
			// 
			this.radioAttachElect.Location = new System.Drawing.Point(204, 71);
			this.radioAttachElect.Name = "radioAttachElect";
			this.radioAttachElect.Size = new System.Drawing.Size(95, 20);
			this.radioAttachElect.TabIndex = 129;
			this.radioAttachElect.Text = "Electronically";
			// 
			// radioAttachMail
			// 
			this.radioAttachMail.Checked = true;
			this.radioAttachMail.Location = new System.Drawing.Point(204, 44);
			this.radioAttachMail.Name = "radioAttachMail";
			this.radioAttachMail.Size = new System.Drawing.Size(64, 20);
			this.radioAttachMail.TabIndex = 128;
			this.radioAttachMail.TabStop = true;
			this.radioAttachMail.Text = "By Mail";
			// 
			// checkAttachMisc
			// 
			this.checkAttachMisc.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAttachMisc.Location = new System.Drawing.Point(158, 197);
			this.checkAttachMisc.Name = "checkAttachMisc";
			this.checkAttachMisc.Size = new System.Drawing.Size(124, 20);
			this.checkAttachMisc.TabIndex = 125;
			this.checkAttachMisc.Text = "Misc Support Data";
			// 
			// checkAttachPerio
			// 
			this.checkAttachPerio.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAttachPerio.Location = new System.Drawing.Point(31, 172);
			this.checkAttachPerio.Name = "checkAttachPerio";
			this.checkAttachPerio.Size = new System.Drawing.Size(83, 20);
			this.checkAttachPerio.TabIndex = 124;
			this.checkAttachPerio.Text = "Perio Chart";
			// 
			// checkAttachNarrative
			// 
			this.checkAttachNarrative.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAttachNarrative.Location = new System.Drawing.Point(31, 148);
			this.checkAttachNarrative.Name = "checkAttachNarrative";
			this.checkAttachNarrative.Size = new System.Drawing.Size(72, 20);
			this.checkAttachNarrative.TabIndex = 123;
			this.checkAttachNarrative.Text = "Narrative";
			// 
			// checkAttachEoB
			// 
			this.checkAttachEoB.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkAttachEoB.Location = new System.Drawing.Point(158, 124);
			this.checkAttachEoB.Name = "checkAttachEoB";
			this.checkAttachEoB.Size = new System.Drawing.Size(43, 20);
			this.checkAttachEoB.TabIndex = 122;
			this.checkAttachEoB.Text = "EoB";
			// 
			// label63
			// 
			this.label63.Location = new System.Drawing.Point(100, 97);
			this.label63.Name = "label63";
			this.label63.Size = new System.Drawing.Size(52, 23);
			this.label63.TabIndex = 121;
			this.label63.Text = "Models";
			this.label63.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textAttachModels
			// 
			this.textAttachModels.ForeColor = System.Drawing.SystemColors.WindowText;
			this.textAttachModels.AutoSize = false;
			this.textAttachModels.Location = new System.Drawing.Point(158, 97);
			this.textAttachModels.Name = "textAttachModels";
			this.textAttachModels.Size = new System.Drawing.Size(40, 23);
			this.textAttachModels.TabIndex = 120;
			this.textAttachModels.Text = "0";
			// 
			// labelOralImages
			// 
			this.labelOralImages.Location = new System.Drawing.Point(76, 70);
			this.labelOralImages.Name = "labelOralImages";
			this.labelOralImages.Size = new System.Drawing.Size(76, 23);
			this.labelOralImages.TabIndex = 119;
			this.labelOralImages.Text = "Oral Images";
			this.labelOralImages.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textAttachImages
			// 
			this.textAttachImages.ForeColor = System.Drawing.SystemColors.WindowText;
			this.textAttachImages.AutoSize = false;
			this.textAttachImages.Location = new System.Drawing.Point(158, 70);
			this.textAttachImages.Name = "textAttachImages";
			this.textAttachImages.Size = new System.Drawing.Size(40, 23);
			this.textAttachImages.TabIndex = 118;
			this.textAttachImages.Text = "0";
			// 
			// labelRadiographs
			// 
			this.labelRadiographs.Location = new System.Drawing.Point(72, 43);
			this.labelRadiographs.Name = "labelRadiographs";
			this.labelRadiographs.Size = new System.Drawing.Size(80, 23);
			this.labelRadiographs.TabIndex = 117;
			this.labelRadiographs.Text = "Radiographs";
			this.labelRadiographs.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textRadiographs
			// 
			this.textRadiographs.ForeColor = System.Drawing.SystemColors.WindowText;
			this.textRadiographs.AutoSize = false;
			this.textRadiographs.Location = new System.Drawing.Point(158, 43);
			this.textRadiographs.Name = "textRadiographs";
			this.textRadiographs.Size = new System.Drawing.Size(40, 23);
			this.textRadiographs.TabIndex = 116;
			this.textRadiographs.Text = "0";
			// 
			// groupAttachedImages
			// 
			this.groupAttachedImages.Controls.Add(this.butExport);
			this.groupAttachedImages.Controls.Add(this.butAttachAdd);
			this.groupAttachedImages.Controls.Add(this.butAttachPrimaryEob);
			this.groupAttachedImages.Controls.Add(this.butAttachPerio);
			this.groupAttachedImages.Controls.Add(this.labelAttachedImagesWillNotBeSent);
			this.groupAttachedImages.Controls.Add(this.listAttachments);
			this.groupAttachedImages.Location = new System.Drawing.Point(456, 8);
			this.groupAttachedImages.Name = "groupAttachedImages";
			this.groupAttachedImages.Size = new System.Drawing.Size(440, 227);
			this.groupAttachedImages.TabIndex = 150;
			this.groupAttachedImages.Text = "Attached Files";
			// 
			// butExport
			// 
			this.butExport.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butExport.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butExport.Location = new System.Drawing.Point(370, 57);
			this.butExport.Name = "butExport";
			this.butExport.Size = new System.Drawing.Size(62, 24);
			this.butExport.TabIndex = 150;
			this.butExport.Text = "Export";
			this.butExport.Click += new System.EventHandler(this.butExport_Click);
			// 
			// butAttachAdd
			// 
			this.butAttachAdd.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butAttachAdd.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butAttachAdd.Location = new System.Drawing.Point(234, 57);
			this.butAttachAdd.Name = "butAttachAdd";
			this.butAttachAdd.Size = new System.Drawing.Size(62, 24);
			this.butAttachAdd.TabIndex = 147;
			this.butAttachAdd.Text = "Add";
			this.butAttachAdd.Click += new System.EventHandler(this.butAttachAdd_Click);
			// 
			// butAttachPrimaryEob
			// 
			this.butAttachPrimaryEob.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butAttachPrimaryEob.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butAttachPrimaryEob.Location = new System.Drawing.Point(142, 57);
			this.butAttachPrimaryEob.Name = "butAttachPrimaryEob";
			this.butAttachPrimaryEob.Size = new System.Drawing.Size(86, 24);
			this.butAttachPrimaryEob.TabIndex = 148;
			this.butAttachPrimaryEob.Text = "Primary EOB";
			this.butAttachPrimaryEob.Visible = false;
			this.butAttachPrimaryEob.Click += new System.EventHandler(this.butAttachPrimaryEob_Click);
			// 
			// butAttachPerio
			// 
			this.butAttachPerio.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butAttachPerio.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butAttachPerio.Location = new System.Drawing.Point(302, 57);
			this.butAttachPerio.Name = "butAttachPerio";
			this.butAttachPerio.Size = new System.Drawing.Size(62, 24);
			this.butAttachPerio.TabIndex = 146;
			this.butAttachPerio.Text = "Perio";
			this.butAttachPerio.Click += new System.EventHandler(this.butAttachPerio_Click);
			// 
			// labelAttachedImagesWillNotBeSent
			// 
			this.labelAttachedImagesWillNotBeSent.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.labelAttachedImagesWillNotBeSent.Location = new System.Drawing.Point(8, 23);
			this.labelAttachedImagesWillNotBeSent.Name = "labelAttachedImagesWillNotBeSent";
			this.labelAttachedImagesWillNotBeSent.Size = new System.Drawing.Size(424, 32);
			this.labelAttachedImagesWillNotBeSent.TabIndex = 151;
			this.labelAttachedImagesWillNotBeSent.Text = "These files will NOT be automatically sent with an electronic claim.";
			// 
			// listAttachments
			// 
			this.listAttachments.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.listAttachments.Location = new System.Drawing.Point(8, 85);
			this.listAttachments.Name = "listAttachments";
			this.listAttachments.Size = new System.Drawing.Size(416, 69);
			this.listAttachments.TabIndex = 149;
			this.listAttachments.DoubleClick += new System.EventHandler(this.listAttachments_DoubleClick);
			this.listAttachments.MouseDown += new System.Windows.Forms.MouseEventHandler(this.listAttachments_MouseDown);
			// 
			// tabEDS
			// 
			this.tabEDS.Controls.Add(this.butEDSClaimAttachment);
			this.tabEDS.Controls.Add(this.textEDSAttachmentID);
			this.tabEDS.Controls.Add(this.label7);
			this.tabEDS.Controls.Add(this.gridEDSSent);
			this.tabEDS.Controls.Add(this.labelEdsValidationState);
			this.tabEDS.Location = new System.Drawing.Point(2, 21);
			this.tabEDS.Name = "tabEDS";
			this.tabEDS.Size = new System.Drawing.Size(667, 204);
			this.tabEDS.TabIndex = 5;
			this.tabEDS.Text = "EDS";
			// 
			// butEDSClaimAttachment
			// 
			this.butEDSClaimAttachment.Location = new System.Drawing.Point(8, 67);
			this.butEDSClaimAttachment.Name = "butEDSClaimAttachment";
			this.butEDSClaimAttachment.Size = new System.Drawing.Size(113, 24);
			this.butEDSClaimAttachment.TabIndex = 156;
			this.butEDSClaimAttachment.Text = "Add Attachment";
			this.butEDSClaimAttachment.UseVisualStyleBackColor = true;
			this.butEDSClaimAttachment.Click += new System.EventHandler(this.butEDSClaimAttachment_Click);
			// 
			// textEDSAttachmentID
			// 
			this.textEDSAttachmentID.AcceptsTab = true;
			this.textEDSAttachmentID.BackColor = System.Drawing.SystemColors.Control;
			this.textEDSAttachmentID.DetectLinksEnabled = false;
			this.textEDSAttachmentID.DetectUrls = false;
			this.textEDSAttachmentID.Location = new System.Drawing.Point(8, 42);
			this.textEDSAttachmentID.Name = "textEDSAttachmentID";
			this.textEDSAttachmentID.QuickPasteType = OpenPmsDentalBusiness.EnumQuickPasteType.Claim;
			this.textEDSAttachmentID.ReadOnly = true;
			this.textEDSAttachmentID.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
			this.textEDSAttachmentID.Size = new System.Drawing.Size(176, 21);
			this.textEDSAttachmentID.TabIndex = 154;
			this.textEDSAttachmentID.Text = "";
			// 
			// label7
			// 
			this.label7.AutoSize = false;
			this.label7.Location = new System.Drawing.Point(8, 20);
			this.label7.Name = "label7";
			this.label7.Size = new System.Drawing.Size(88, 20);
			this.label7.TabIndex = 155;
			this.label7.Text = "Attachment ID";
			// 
			// gridEDSSent
			// 
			this.gridEDSSent.Location = new System.Drawing.Point(200, 8);
			this.gridEDSSent.Name = "gridEDSSent";
			this.gridEDSSent.Size = new System.Drawing.Size(261, 188);
			this.gridEDSSent.TabIndex = 153;
			this.gridEDSSent.Title = "Attachments Sent";
			this.gridEDSSent.TranslationName = "gridSent";
			this.gridEDSSent.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridSent_CellDoubleClick);
			// 
			// labelEdsValidationState
			// 
			this.labelEdsValidationState.Location = new System.Drawing.Point(467, 8);
			this.labelEdsValidationState.Name = "labelEdsValidationState";
			this.labelEdsValidationState.Size = new System.Drawing.Size(195, 188);
			this.labelEdsValidationState.TabIndex = 157;
			this.labelEdsValidationState.Text = "";
			// 
			// tabCanadianAttachments
			// 
			this.tabCanadianAttachments.Controls.Add(this.groupCanadianAttachedImages);
			this.tabCanadianAttachments.Controls.Add(this.butSendCanadaAttachments);
			this.tabCanadianAttachments.Location = new System.Drawing.Point(2, 21);
			this.tabCanadianAttachments.Name = "tabCanadianAttachments";
			this.tabCanadianAttachments.Size = new System.Drawing.Size(667, 198);
			this.tabCanadianAttachments.TabIndex = 4;
			this.tabCanadianAttachments.Text = "Canadian";
			// 
			// groupCanadianAttachedImages
			// 
			this.groupCanadianAttachedImages.Controls.Add(this.butCanadianExport);
			this.groupCanadianAttachedImages.Controls.Add(this.butCanadianAttachAdd);
			this.groupCanadianAttachedImages.Controls.Add(this.butCanadianAttachPerio);
			this.groupCanadianAttachedImages.Controls.Add(this.listCanadianAttachments);
			this.groupCanadianAttachedImages.Location = new System.Drawing.Point(135, 8);
			this.groupCanadianAttachedImages.Name = "groupCanadianAttachedImages";
			this.groupCanadianAttachedImages.Size = new System.Drawing.Size(328, 154);
			this.groupCanadianAttachedImages.TabIndex = 270;
			this.groupCanadianAttachedImages.Text = "Attached Files";
			// 
			// butCanadianExport
			// 
			this.butCanadianExport.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butCanadianExport.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butCanadianExport.Location = new System.Drawing.Point(258, 23);
			this.butCanadianExport.Name = "butCanadianExport";
			this.butCanadianExport.Size = new System.Drawing.Size(62, 24);
			this.butCanadianExport.TabIndex = 150;
			this.butCanadianExport.Text = "Export";
			this.butCanadianExport.Click += new System.EventHandler(this.butCanadianExport_Click);
			// 
			// butCanadianAttachAdd
			// 
			this.butCanadianAttachAdd.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butCanadianAttachAdd.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butCanadianAttachAdd.Location = new System.Drawing.Point(122, 23);
			this.butCanadianAttachAdd.Name = "butCanadianAttachAdd";
			this.butCanadianAttachAdd.Size = new System.Drawing.Size(62, 24);
			this.butCanadianAttachAdd.TabIndex = 147;
			this.butCanadianAttachAdd.Text = "Add";
			this.butCanadianAttachAdd.Click += new System.EventHandler(this.butCanadianAttachAdd_Click);
			// 
			// butCanadianAttachPerio
			// 
			this.butCanadianAttachPerio.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.butCanadianAttachPerio.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.butCanadianAttachPerio.Location = new System.Drawing.Point(190, 23);
			this.butCanadianAttachPerio.Name = "butCanadianAttachPerio";
			this.butCanadianAttachPerio.Size = new System.Drawing.Size(62, 24);
			this.butCanadianAttachPerio.TabIndex = 146;
			this.butCanadianAttachPerio.Text = "Perio";
			this.butCanadianAttachPerio.Click += new System.EventHandler(this.butCanadianAttachPerio_Click);
			// 
			// listCanadianAttachments
			// 
			this.listCanadianAttachments.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.listCanadianAttachments.Location = new System.Drawing.Point(8, 51);
			this.listCanadianAttachments.Name = "listCanadianAttachments";
			this.listCanadianAttachments.Size = new System.Drawing.Size(304, 95);
			this.listCanadianAttachments.TabIndex = 149;
			this.listCanadianAttachments.DoubleClick += new System.EventHandler(this.listCanadianAttachments_DoubleClick);
			this.listCanadianAttachments.MouseDown += new System.Windows.Forms.MouseEventHandler(this.listCanadianAttachments_MouseDown);
			// 
			// butSendCanadaAttachments
			// 
			this.butSendCanadaAttachments.Location = new System.Drawing.Point(16, 8);
			this.butSendCanadaAttachments.Name = "butSendCanadaAttachments";
			this.butSendCanadaAttachments.Size = new System.Drawing.Size(113, 24);
			this.butSendCanadaAttachments.TabIndex = 269;
			this.butSendCanadaAttachments.Text = "Send Attachments";
			this.butSendCanadaAttachments.Click += new System.EventHandler(this.butSendCanadaAttachments_Click);
			// 
			// tabMisc
			// 
			this.tabMisc.AutoScroll = true;
			this.tabMisc.Controls.Add(this.panel3);
			this.tabMisc.Location = new System.Drawing.Point(2, 21);
			this.tabMisc.Name = "tabMisc";
			this.tabMisc.Padding = new System.Windows.Forms.Padding(3);
			this.tabMisc.Size = new System.Drawing.Size(1144, 201);
			this.tabMisc.TabIndex = 4;
			this.tabMisc.Text = "Misc";
			// 
			// panel3
			// 
			this.panel3.AutoScroll = true;
			this.panel3.Controls.Add(this.comboCorrectionType);
			this.panel3.Controls.Add(this.textClaimIdOriginal);
			this.panel3.Controls.Add(this.textShareOfCost);
			this.panel3.Controls.Add(this.labelClaimIdOriginal);
			this.panel3.Controls.Add(this.labelClaimIdentifier);
			this.panel3.Controls.Add(this.labelShareOfCost);
			this.panel3.Controls.Add(this.comboSpecialProgram);
			this.panel3.Controls.Add(this.labelClaimIdentifierDentiCal);
			this.panel3.Controls.Add(this.textClaimIdentifier);
			this.panel3.Controls.Add(this.labelOrigRefNumDentiCal);
			this.panel3.Controls.Add(this.labelSpecialProgram);
			this.panel3.Controls.Add(this.labelPriorAuthDentiCal);
			this.panel3.Controls.Add(this.textPriorAuth);
			this.panel3.Controls.Add(this.textOrigRefNum);
			this.panel3.Controls.Add(this.labelOrigRefNum);
			this.panel3.Controls.Add(this.labelCorrectionType);
			this.panel3.Controls.Add(this.labelPriorAuth);
			this.panel3.Dock = System.Windows.Forms.DockStyle.Fill;
			this.panel3.Location = new System.Drawing.Point(3, 3);
			this.panel3.Name = "panel3";
			this.panel3.Size = new System.Drawing.Size(1138, 135);
			this.panel3.TabIndex = 168;
			// 
			// comboCorrectionType
			// 
			this.comboCorrectionType.Location = new System.Drawing.Point(176, 8);
			this.comboCorrectionType.Name = "comboCorrectionType";
			this.comboCorrectionType.Size = new System.Drawing.Size(152, 23);
			this.comboCorrectionType.TabIndex = 155;
			// 
			// textClaimIdOriginal
			// 
			this.textClaimIdOriginal.AutoSize = false;
			this.textClaimIdOriginal.Location = new System.Drawing.Point(176, 89);
			this.textClaimIdOriginal.Name = "textClaimIdOriginal";
			this.textClaimIdOriginal.ReadOnly = true;
			this.textClaimIdOriginal.Size = new System.Drawing.Size(152, 23);
			this.textClaimIdOriginal.TabIndex = 166;
			// 
			// textShareOfCost
			// 
			this.textShareOfCost.AutoSize = false;
			this.textShareOfCost.Location = new System.Drawing.Point(176, 170);
			this.textShareOfCost.MaxVal = 100000000D;
			this.textShareOfCost.MinVal = 0D;
			this.textShareOfCost.Name = "textShareOfCost";
			this.textShareOfCost.Size = new System.Drawing.Size(152, 23);
			this.textShareOfCost.TabIndex = 165;
			// 
			// labelClaimIdOriginal
			// 
			this.labelClaimIdOriginal.Location = new System.Drawing.Point(34, 89);
			this.labelClaimIdOriginal.Name = "labelClaimIdOriginal";
			this.labelClaimIdOriginal.Size = new System.Drawing.Size(136, 23);
			this.labelClaimIdOriginal.TabIndex = 167;
			this.labelClaimIdOriginal.Text = "Default Claim Identifier";
			this.labelClaimIdOriginal.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelClaimIdentifier
			// 
			this.labelClaimIdentifier.Location = new System.Drawing.Point(30, 116);
			this.labelClaimIdentifier.Name = "labelClaimIdentifier";
			this.labelClaimIdentifier.Size = new System.Drawing.Size(140, 23);
			this.labelClaimIdentifier.TabIndex = 157;
			this.labelClaimIdentifier.Text = "Claim Identifier (CLM01)";
			this.labelClaimIdentifier.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelShareOfCost
			// 
			this.labelShareOfCost.Location = new System.Drawing.Point(42, 170);
			this.labelShareOfCost.Name = "labelShareOfCost";
			this.labelShareOfCost.Size = new System.Drawing.Size(128, 23);
			this.labelShareOfCost.TabIndex = 164;
			this.labelShareOfCost.Text = "Share of Cost Amount";
			this.labelShareOfCost.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboSpecialProgram
			// 
			this.comboSpecialProgram.Location = new System.Drawing.Point(176, 62);
			this.comboSpecialProgram.Name = "comboSpecialProgram";
			this.comboSpecialProgram.Size = new System.Drawing.Size(152, 23);
			this.comboSpecialProgram.TabIndex = 144;
			// 
			// labelClaimIdentifierDentiCal
			// 
			this.labelClaimIdentifierDentiCal.Location = new System.Drawing.Point(334, 119);
			this.labelClaimIdentifierDentiCal.Name = "labelClaimIdentifierDentiCal";
			this.labelClaimIdentifierDentiCal.Size = new System.Drawing.Size(165, 17);
			this.labelClaimIdentifierDentiCal.TabIndex = 162;
			this.labelClaimIdentifierDentiCal.Text = "Denti-Cal PDCN";
			this.labelClaimIdentifierDentiCal.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textClaimIdentifier
			// 
			this.textClaimIdentifier.AutoSize = false;
			this.textClaimIdentifier.Location = new System.Drawing.Point(176, 116);
			this.textClaimIdentifier.Name = "textClaimIdentifier";
			this.textClaimIdentifier.Size = new System.Drawing.Size(152, 23);
			this.textClaimIdentifier.TabIndex = 156;
			// 
			// labelOrigRefNumDentiCal
			// 
			this.labelOrigRefNumDentiCal.Location = new System.Drawing.Point(334, 146);
			this.labelOrigRefNumDentiCal.Name = "labelOrigRefNumDentiCal";
			this.labelOrigRefNumDentiCal.Size = new System.Drawing.Size(165, 17);
			this.labelOrigRefNumDentiCal.TabIndex = 161;
			this.labelOrigRefNumDentiCal.Text = "Denti-Cal Replacement DCN";
			this.labelOrigRefNumDentiCal.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// labelSpecialProgram
			// 
			this.labelSpecialProgram.Location = new System.Drawing.Point(70, 62);
			this.labelSpecialProgram.Name = "labelSpecialProgram";
			this.labelSpecialProgram.Size = new System.Drawing.Size(100, 23);
			this.labelSpecialProgram.TabIndex = 143;
			this.labelSpecialProgram.Text = "Special Program";
			this.labelSpecialProgram.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelPriorAuthDentiCal
			// 
			this.labelPriorAuthDentiCal.Location = new System.Drawing.Point(334, 38);
			this.labelPriorAuthDentiCal.Name = "labelPriorAuthDentiCal";
			this.labelPriorAuthDentiCal.Size = new System.Drawing.Size(165, 17);
			this.labelPriorAuthDentiCal.TabIndex = 160;
			this.labelPriorAuthDentiCal.Text = "Denti-Cal NOA DCN";
			this.labelPriorAuthDentiCal.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// textPriorAuth
			// 
			this.textPriorAuth.AutoSize = false;
			this.textPriorAuth.Location = new System.Drawing.Point(176, 35);
			this.textPriorAuth.Name = "textPriorAuth";
			this.textPriorAuth.Size = new System.Drawing.Size(152, 23);
			this.textPriorAuth.TabIndex = 141;
			// 
			// textOrigRefNum
			// 
			this.textOrigRefNum.AutoSize = false;
			this.textOrigRefNum.Location = new System.Drawing.Point(176, 143);
			this.textOrigRefNum.Name = "textOrigRefNum";
			this.textOrigRefNum.Size = new System.Drawing.Size(152, 23);
			this.textOrigRefNum.TabIndex = 158;
			// 
			// labelOrigRefNum
			// 
			this.labelOrigRefNum.Location = new System.Drawing.Point(30, 143);
			this.labelOrigRefNum.Name = "labelOrigRefNum";
			this.labelOrigRefNum.Size = new System.Drawing.Size(140, 23);
			this.labelOrigRefNum.TabIndex = 159;
			this.labelOrigRefNum.Text = "Original Reference Num";
			this.labelOrigRefNum.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelCorrectionType
			// 
			this.labelCorrectionType.Location = new System.Drawing.Point(74, 8);
			this.labelCorrectionType.Name = "labelCorrectionType";
			this.labelCorrectionType.Size = new System.Drawing.Size(96, 23);
			this.labelCorrectionType.TabIndex = 154;
			this.labelCorrectionType.Text = "Correction Type";
			this.labelCorrectionType.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelPriorAuth
			// 
			this.labelPriorAuth.Location = new System.Drawing.Point(26, 35);
			this.labelPriorAuth.Name = "labelPriorAuth";
			this.labelPriorAuth.Size = new System.Drawing.Size(144, 23);
			this.labelPriorAuth.TabIndex = 142;
			this.labelPriorAuth.Text = "Prior Authorization (rare)";
			this.labelPriorAuth.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// tabUB04
			// 
			this.tabUB04.Controls.Add(this.panel4);
			this.tabUB04.Location = new System.Drawing.Point(2, 21);
			this.tabUB04.Name = "tabUB04";
			this.tabUB04.Padding = new System.Windows.Forms.Padding(3);
			this.tabUB04.Size = new System.Drawing.Size(1144, 141);
			this.tabUB04.TabIndex = 0;
			this.tabUB04.Text = "Medical";
			// 
			// panel4
			// 
			this.panel4.AutoScroll = true;
			this.panel4.Controls.Add(this.groupBox4);
			this.panel4.Controls.Add(this.groupDateOtherCondOrTreatment);
			this.panel4.Controls.Add(this.groupUb04);
			this.panel4.Controls.Add(this.checkIsOutsideLab);
			this.panel4.Controls.Add(this.groupDateIllnessInjuryPreg);
			this.panel4.Dock = System.Windows.Forms.DockStyle.Fill;
			this.panel4.Location = new System.Drawing.Point(0, 0);
			this.panel4.Name = "panel4";
			this.panel4.Size = new System.Drawing.Size(1144, 339);
			this.panel4.TabIndex = 79;
			// 
			// groupBox4
			// 
			this.groupBox4.Controls.Add(this.butPickOrderProvInternal);
			this.groupBox4.Controls.Add(this.textOrderingProviderOverride);
			this.groupBox4.Controls.Add(this.butPickOrderProvReferral);
			this.groupBox4.Controls.Add(this.butNoneOrderProv);
			this.groupBox4.Location = new System.Drawing.Point(8, 8);
			this.groupBox4.Name = "groupBox4";
			this.groupBox4.Size = new System.Drawing.Size(322, 81);
			this.groupBox4.TabIndex = 1;
			this.groupBox4.Text = "Ordering Provider Override";
			// 
			// butPickOrderProvInternal
			// 
			this.butPickOrderProvInternal.Location = new System.Drawing.Point(8, 23);
			this.butPickOrderProvInternal.Name = "butPickOrderProvInternal";
			this.butPickOrderProvInternal.Size = new System.Drawing.Size(64, 23);
			this.butPickOrderProvInternal.TabIndex = 1;
			this.butPickOrderProvInternal.Text = "Internal";
			this.butPickOrderProvInternal.Click += new System.EventHandler(this.butPickOrderProvInternal_Click);
			// 
			// textOrderingProviderOverride
			// 
			this.textOrderingProviderOverride.BackColor = System.Drawing.SystemColors.Control;
			this.textOrderingProviderOverride.Location = new System.Drawing.Point(8, 50);
			this.textOrderingProviderOverride.Name = "textOrderingProviderOverride";
			this.textOrderingProviderOverride.ReadOnly = true;
			this.textOrderingProviderOverride.Size = new System.Drawing.Size(306, 23);
			this.textOrderingProviderOverride.TabIndex = 0;
			this.textOrderingProviderOverride.TabStop = false;
			// 
			// butPickOrderProvReferral
			// 
			this.butPickOrderProvReferral.Location = new System.Drawing.Point(78, 23);
			this.butPickOrderProvReferral.Name = "butPickOrderProvReferral";
			this.butPickOrderProvReferral.Size = new System.Drawing.Size(64, 23);
			this.butPickOrderProvReferral.TabIndex = 2;
			this.butPickOrderProvReferral.Text = "Referral";
			this.butPickOrderProvReferral.Click += new System.EventHandler(this.butPickOrderProvReferral_Click);
			// 
			// butNoneOrderProv
			// 
			this.butNoneOrderProv.Location = new System.Drawing.Point(148, 23);
			this.butNoneOrderProv.Name = "butNoneOrderProv";
			this.butNoneOrderProv.Size = new System.Drawing.Size(64, 23);
			this.butNoneOrderProv.TabIndex = 3;
			this.butNoneOrderProv.Text = "None";
			this.butNoneOrderProv.Click += new System.EventHandler(this.butNoneOrderProv_Click);
			// 
			// groupDateOtherCondOrTreatment
			// 
			this.groupDateOtherCondOrTreatment.Controls.Add(this.textDateOther);
			this.groupDateOtherCondOrTreatment.Controls.Add(this.labelDateOtherQualifier);
			this.groupDateOtherCondOrTreatment.Controls.Add(this.labelDateOther);
			this.groupDateOtherCondOrTreatment.Controls.Add(this.comboDateOtherQualifier);
			this.groupDateOtherCondOrTreatment.Location = new System.Drawing.Point(8, 186);
			this.groupDateOtherCondOrTreatment.Name = "groupDateOtherCondOrTreatment";
			this.groupDateOtherCondOrTreatment.Size = new System.Drawing.Size(322, 81);
			this.groupDateOtherCondOrTreatment.TabIndex = 3;
			this.groupDateOtherCondOrTreatment.Text = "Other Condition or Treatment";
			// 
			// textDateOther
			// 
			this.textDateOther.AutoSize = false;
			this.textDateOther.Location = new System.Drawing.Point(98, 23);
			this.textDateOther.Name = "textDateOther";
			this.textDateOther.Size = new System.Drawing.Size(80, 23);
			this.textDateOther.TabIndex = 1;
			// 
			// labelDateOtherQualifier
			// 
			this.labelDateOtherQualifier.Location = new System.Drawing.Point(8, 50);
			this.labelDateOtherQualifier.Name = "labelDateOtherQualifier";
			this.labelDateOtherQualifier.Size = new System.Drawing.Size(84, 23);
			this.labelDateOtherQualifier.TabIndex = 0;
			this.labelDateOtherQualifier.Text = "Date Qualifier";
			this.labelDateOtherQualifier.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelDateOther
			// 
			this.labelDateOther.Location = new System.Drawing.Point(56, 23);
			this.labelDateOther.Name = "labelDateOther";
			this.labelDateOther.Size = new System.Drawing.Size(36, 23);
			this.labelDateOther.TabIndex = 0;
			this.labelDateOther.Text = "Date";
			this.labelDateOther.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboDateOtherQualifier
			// 
			this.comboDateOtherQualifier.Location = new System.Drawing.Point(98, 50);
			this.comboDateOtherQualifier.Name = "comboDateOtherQualifier";
			this.comboDateOtherQualifier.Size = new System.Drawing.Size(216, 23);
			this.comboDateOtherQualifier.TabIndex = 2;
			// 
			// groupUb04
			// 
			this.groupUb04.Controls.Add(this.labelBillType);
			this.groupUb04.Controls.Add(this.groupValueCodes);
			this.groupUb04.Controls.Add(this.groupBox1);
			this.groupUb04.Controls.Add(this.textBillType);
			this.groupUb04.Controls.Add(this.labelAdmissionType);
			this.groupUb04.Controls.Add(this.textPatientStatus);
			this.groupUb04.Controls.Add(this.textAdmissionType);
			this.groupUb04.Controls.Add(this.labelPatientStatus);
			this.groupUb04.Controls.Add(this.labelAdmissionSource);
			this.groupUb04.Controls.Add(this.textAdmissionSource);
			this.groupUb04.Location = new System.Drawing.Point(338, 8);
			this.groupUb04.Name = "groupUb04";
			this.groupUb04.Size = new System.Drawing.Size(686, 266);
			this.groupUb04.TabIndex = 5;
			this.groupUb04.Text = "UB04";
			// 
			// labelBillType
			// 
			this.labelBillType.Location = new System.Drawing.Point(60, 23);
			this.labelBillType.Name = "labelBillType";
			this.labelBillType.Size = new System.Drawing.Size(116, 23);
			this.labelBillType.TabIndex = 0;
			this.labelBillType.Text = "Type of Bill (3 digit)";
			this.labelBillType.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// groupValueCodes
			// 
			this.groupValueCodes.Controls.Add(this.textVC41dAmt);
			this.groupValueCodes.Controls.Add(this.textVC41cAmt);
			this.groupValueCodes.Controls.Add(this.textVC41bAmt);
			this.groupValueCodes.Controls.Add(this.textVC41aAmt);
			this.groupValueCodes.Controls.Add(this.textVC41dCode);
			this.groupValueCodes.Controls.Add(this.textVC41cCode);
			this.groupValueCodes.Controls.Add(this.textVC41bCode);
			this.groupValueCodes.Controls.Add(this.textVC41aCode);
			this.groupValueCodes.Controls.Add(this.labelVC41Amt);
			this.groupValueCodes.Controls.Add(this.labelVC41Code);
			this.groupValueCodes.Controls.Add(this.labelVC41d);
			this.groupValueCodes.Controls.Add(this.labelVC41c);
			this.groupValueCodes.Controls.Add(this.labelVC41b);
			this.groupValueCodes.Controls.Add(this.labelVC41a);
			this.groupValueCodes.Controls.Add(this.textVC40dAmt);
			this.groupValueCodes.Controls.Add(this.textVC40cAmt);
			this.groupValueCodes.Controls.Add(this.textVC40bAmt);
			this.groupValueCodes.Controls.Add(this.textVC40aAmt);
			this.groupValueCodes.Controls.Add(this.textVC40dCode);
			this.groupValueCodes.Controls.Add(this.textVC40cCode);
			this.groupValueCodes.Controls.Add(this.textVC40bCode);
			this.groupValueCodes.Controls.Add(this.textVC40aCode);
			this.groupValueCodes.Controls.Add(this.labelVC40Amt);
			this.groupValueCodes.Controls.Add(this.labelVC40Code);
			this.groupValueCodes.Controls.Add(this.labelVC40d);
			this.groupValueCodes.Controls.Add(this.labelVC40c);
			this.groupValueCodes.Controls.Add(this.labelVC40b);
			this.groupValueCodes.Controls.Add(this.labelVC40a);
			this.groupValueCodes.Controls.Add(this.labelVC41);
			this.groupValueCodes.Controls.Add(this.labelVC40);
			this.groupValueCodes.Controls.Add(this.labelVC39);
			this.groupValueCodes.Controls.Add(this.textVC39dAmt);
			this.groupValueCodes.Controls.Add(this.textVC39cAmt);
			this.groupValueCodes.Controls.Add(this.textVC39bAmt);
			this.groupValueCodes.Controls.Add(this.textVC39aAmt);
			this.groupValueCodes.Controls.Add(this.textVC39dCode);
			this.groupValueCodes.Controls.Add(this.textVC39cCode);
			this.groupValueCodes.Controls.Add(this.textVC39bCode);
			this.groupValueCodes.Controls.Add(this.textVC39aCode);
			this.groupValueCodes.Controls.Add(this.labelVC39Amt);
			this.groupValueCodes.Controls.Add(this.labelVC39Code);
			this.groupValueCodes.Controls.Add(this.labelVC39d);
			this.groupValueCodes.Controls.Add(this.labelVC39c);
			this.groupValueCodes.Controls.Add(this.labelVC39b);
			this.groupValueCodes.Controls.Add(this.labelVC39a);
			this.groupValueCodes.Location = new System.Drawing.Point(246, 104);
			this.groupValueCodes.Name = "groupValueCodes";
			this.groupValueCodes.Size = new System.Drawing.Size(432, 154);
			this.groupValueCodes.TabIndex = 6;
			this.groupValueCodes.Text = "Value Codes";
			// 
			// textVC41dAmt
			// 
			this.textVC41dAmt.AutoSize = false;
			this.textVC41dAmt.Location = new System.Drawing.Point(358, 123);
			this.textVC41dAmt.Name = "textVC41dAmt";
			this.textVC41dAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC41dAmt.TabIndex = 24;
			this.textVC41dAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC41cAmt
			// 
			this.textVC41cAmt.AutoSize = false;
			this.textVC41cAmt.Location = new System.Drawing.Point(358, 96);
			this.textVC41cAmt.Name = "textVC41cAmt";
			this.textVC41cAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC41cAmt.TabIndex = 23;
			this.textVC41cAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC41bAmt
			// 
			this.textVC41bAmt.AutoSize = false;
			this.textVC41bAmt.Location = new System.Drawing.Point(358, 69);
			this.textVC41bAmt.Name = "textVC41bAmt";
			this.textVC41bAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC41bAmt.TabIndex = 22;
			this.textVC41bAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC41aAmt
			// 
			this.textVC41aAmt.AutoSize = false;
			this.textVC41aAmt.Location = new System.Drawing.Point(358, 42);
			this.textVC41aAmt.Name = "textVC41aAmt";
			this.textVC41aAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC41aAmt.TabIndex = 21;
			this.textVC41aAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC41dCode
			// 
			this.textVC41dCode.AutoSize = false;
			this.textVC41dCode.Location = new System.Drawing.Point(326, 123);
			this.textVC41dCode.MaxLength = 2;
			this.textVC41dCode.Name = "textVC41dCode";
			this.textVC41dCode.Size = new System.Drawing.Size(26, 23);
			this.textVC41dCode.TabIndex = 20;
			this.textVC41dCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC41cCode
			// 
			this.textVC41cCode.AutoSize = false;
			this.textVC41cCode.Location = new System.Drawing.Point(326, 96);
			this.textVC41cCode.MaxLength = 2;
			this.textVC41cCode.Name = "textVC41cCode";
			this.textVC41cCode.Size = new System.Drawing.Size(26, 23);
			this.textVC41cCode.TabIndex = 19;
			this.textVC41cCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC41bCode
			// 
			this.textVC41bCode.AutoSize = false;
			this.textVC41bCode.Location = new System.Drawing.Point(326, 69);
			this.textVC41bCode.MaxLength = 2;
			this.textVC41bCode.Name = "textVC41bCode";
			this.textVC41bCode.Size = new System.Drawing.Size(26, 23);
			this.textVC41bCode.TabIndex = 18;
			this.textVC41bCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC41aCode
			// 
			this.textVC41aCode.AutoSize = false;
			this.textVC41aCode.Location = new System.Drawing.Point(326, 42);
			this.textVC41aCode.MaxLength = 2;
			this.textVC41aCode.Name = "textVC41aCode";
			this.textVC41aCode.Size = new System.Drawing.Size(26, 23);
			this.textVC41aCode.TabIndex = 17;
			this.textVC41aCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// labelVC41Amt
			// 
			this.labelVC41Amt.Location = new System.Drawing.Point(358, 23);
			this.labelVC41Amt.Name = "labelVC41Amt";
			this.labelVC41Amt.Size = new System.Drawing.Size(66, 17);
			this.labelVC41Amt.TabIndex = 0;
			this.labelVC41Amt.Text = "amount";
			this.labelVC41Amt.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelVC41Code
			// 
			this.labelVC41Code.Location = new System.Drawing.Point(320, 23);
			this.labelVC41Code.Name = "labelVC41Code";
			this.labelVC41Code.Size = new System.Drawing.Size(38, 17);
			this.labelVC41Code.TabIndex = 0;
			this.labelVC41Code.Text = "code";
			this.labelVC41Code.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelVC41d
			// 
			this.labelVC41d.Location = new System.Drawing.Point(296, 123);
			this.labelVC41d.Name = "labelVC41d";
			this.labelVC41d.Size = new System.Drawing.Size(24, 23);
			this.labelVC41d.TabIndex = 0;
			this.labelVC41d.Text = "d";
			this.labelVC41d.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC41c
			// 
			this.labelVC41c.Location = new System.Drawing.Point(296, 96);
			this.labelVC41c.Name = "labelVC41c";
			this.labelVC41c.Size = new System.Drawing.Size(24, 23);
			this.labelVC41c.TabIndex = 0;
			this.labelVC41c.Text = "c";
			this.labelVC41c.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC41b
			// 
			this.labelVC41b.Location = new System.Drawing.Point(296, 69);
			this.labelVC41b.Name = "labelVC41b";
			this.labelVC41b.Size = new System.Drawing.Size(24, 23);
			this.labelVC41b.TabIndex = 0;
			this.labelVC41b.Text = "b";
			this.labelVC41b.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC41a
			// 
			this.labelVC41a.Location = new System.Drawing.Point(296, 42);
			this.labelVC41a.Name = "labelVC41a";
			this.labelVC41a.Size = new System.Drawing.Size(24, 23);
			this.labelVC41a.TabIndex = 0;
			this.labelVC41a.Text = "a";
			this.labelVC41a.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// textVC40dAmt
			// 
			this.textVC40dAmt.AutoSize = false;
			this.textVC40dAmt.Location = new System.Drawing.Point(214, 123);
			this.textVC40dAmt.Name = "textVC40dAmt";
			this.textVC40dAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC40dAmt.TabIndex = 16;
			this.textVC40dAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC40cAmt
			// 
			this.textVC40cAmt.AutoSize = false;
			this.textVC40cAmt.Location = new System.Drawing.Point(214, 96);
			this.textVC40cAmt.Name = "textVC40cAmt";
			this.textVC40cAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC40cAmt.TabIndex = 15;
			this.textVC40cAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC40bAmt
			// 
			this.textVC40bAmt.AutoSize = false;
			this.textVC40bAmt.Location = new System.Drawing.Point(214, 69);
			this.textVC40bAmt.Name = "textVC40bAmt";
			this.textVC40bAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC40bAmt.TabIndex = 14;
			this.textVC40bAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC40aAmt
			// 
			this.textVC40aAmt.AutoSize = false;
			this.textVC40aAmt.Location = new System.Drawing.Point(214, 42);
			this.textVC40aAmt.Name = "textVC40aAmt";
			this.textVC40aAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC40aAmt.TabIndex = 13;
			this.textVC40aAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC40dCode
			// 
			this.textVC40dCode.AutoSize = false;
			this.textVC40dCode.Location = new System.Drawing.Point(182, 123);
			this.textVC40dCode.MaxLength = 2;
			this.textVC40dCode.Name = "textVC40dCode";
			this.textVC40dCode.Size = new System.Drawing.Size(26, 23);
			this.textVC40dCode.TabIndex = 12;
			this.textVC40dCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC40cCode
			// 
			this.textVC40cCode.AutoSize = false;
			this.textVC40cCode.Location = new System.Drawing.Point(182, 96);
			this.textVC40cCode.MaxLength = 2;
			this.textVC40cCode.Name = "textVC40cCode";
			this.textVC40cCode.Size = new System.Drawing.Size(26, 23);
			this.textVC40cCode.TabIndex = 11;
			this.textVC40cCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC40bCode
			// 
			this.textVC40bCode.AutoSize = false;
			this.textVC40bCode.Location = new System.Drawing.Point(182, 69);
			this.textVC40bCode.MaxLength = 2;
			this.textVC40bCode.Name = "textVC40bCode";
			this.textVC40bCode.Size = new System.Drawing.Size(26, 23);
			this.textVC40bCode.TabIndex = 10;
			this.textVC40bCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC40aCode
			// 
			this.textVC40aCode.AutoSize = false;
			this.textVC40aCode.Location = new System.Drawing.Point(182, 42);
			this.textVC40aCode.MaxLength = 2;
			this.textVC40aCode.Name = "textVC40aCode";
			this.textVC40aCode.Size = new System.Drawing.Size(26, 23);
			this.textVC40aCode.TabIndex = 9;
			this.textVC40aCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// labelVC40Amt
			// 
			this.labelVC40Amt.Location = new System.Drawing.Point(214, 23);
			this.labelVC40Amt.Name = "labelVC40Amt";
			this.labelVC40Amt.Size = new System.Drawing.Size(66, 17);
			this.labelVC40Amt.TabIndex = 0;
			this.labelVC40Amt.Text = "amount";
			this.labelVC40Amt.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelVC40Code
			// 
			this.labelVC40Code.Location = new System.Drawing.Point(176, 23);
			this.labelVC40Code.Name = "labelVC40Code";
			this.labelVC40Code.Size = new System.Drawing.Size(38, 17);
			this.labelVC40Code.TabIndex = 0;
			this.labelVC40Code.Text = "code";
			this.labelVC40Code.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelVC40d
			// 
			this.labelVC40d.Location = new System.Drawing.Point(152, 123);
			this.labelVC40d.Name = "labelVC40d";
			this.labelVC40d.Size = new System.Drawing.Size(24, 23);
			this.labelVC40d.TabIndex = 0;
			this.labelVC40d.Text = "d";
			this.labelVC40d.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC40c
			// 
			this.labelVC40c.Location = new System.Drawing.Point(152, 96);
			this.labelVC40c.Name = "labelVC40c";
			this.labelVC40c.Size = new System.Drawing.Size(24, 23);
			this.labelVC40c.TabIndex = 0;
			this.labelVC40c.Text = "c";
			this.labelVC40c.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC40b
			// 
			this.labelVC40b.Location = new System.Drawing.Point(152, 69);
			this.labelVC40b.Name = "labelVC40b";
			this.labelVC40b.Size = new System.Drawing.Size(24, 23);
			this.labelVC40b.TabIndex = 0;
			this.labelVC40b.Text = "b";
			this.labelVC40b.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC40a
			// 
			this.labelVC40a.Location = new System.Drawing.Point(152, 42);
			this.labelVC40a.Name = "labelVC40a";
			this.labelVC40a.Size = new System.Drawing.Size(24, 23);
			this.labelVC40a.TabIndex = 0;
			this.labelVC40a.Text = "a";
			this.labelVC40a.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC41
			// 
			this.labelVC41.Location = new System.Drawing.Point(296, 23);
			this.labelVC41.Name = "labelVC41";
			this.labelVC41.Size = new System.Drawing.Size(24, 17);
			this.labelVC41.TabIndex = 0;
			this.labelVC41.Text = "41";
			this.labelVC41.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelVC40
			// 
			this.labelVC40.Location = new System.Drawing.Point(152, 23);
			this.labelVC40.Name = "labelVC40";
			this.labelVC40.Size = new System.Drawing.Size(24, 17);
			this.labelVC40.TabIndex = 0;
			this.labelVC40.Text = "40";
			this.labelVC40.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelVC39
			// 
			this.labelVC39.Location = new System.Drawing.Point(8, 23);
			this.labelVC39.Name = "labelVC39";
			this.labelVC39.Size = new System.Drawing.Size(24, 17);
			this.labelVC39.TabIndex = 0;
			this.labelVC39.Text = "39";
			this.labelVC39.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// textVC39dAmt
			// 
			this.textVC39dAmt.AutoSize = false;
			this.textVC39dAmt.Location = new System.Drawing.Point(70, 123);
			this.textVC39dAmt.Name = "textVC39dAmt";
			this.textVC39dAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC39dAmt.TabIndex = 8;
			this.textVC39dAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC39cAmt
			// 
			this.textVC39cAmt.AutoSize = false;
			this.textVC39cAmt.Location = new System.Drawing.Point(70, 96);
			this.textVC39cAmt.Name = "textVC39cAmt";
			this.textVC39cAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC39cAmt.TabIndex = 7;
			this.textVC39cAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC39bAmt
			// 
			this.textVC39bAmt.AutoSize = false;
			this.textVC39bAmt.Location = new System.Drawing.Point(70, 69);
			this.textVC39bAmt.Name = "textVC39bAmt";
			this.textVC39bAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC39bAmt.TabIndex = 6;
			this.textVC39bAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC39aAmt
			// 
			this.textVC39aAmt.AutoSize = false;
			this.textVC39aAmt.Location = new System.Drawing.Point(70, 42);
			this.textVC39aAmt.Name = "textVC39aAmt";
			this.textVC39aAmt.Size = new System.Drawing.Size(66, 23);
			this.textVC39aAmt.TabIndex = 5;
			this.textVC39aAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textVC39dCode
			// 
			this.textVC39dCode.AutoSize = false;
			this.textVC39dCode.Location = new System.Drawing.Point(38, 123);
			this.textVC39dCode.MaxLength = 2;
			this.textVC39dCode.Name = "textVC39dCode";
			this.textVC39dCode.Size = new System.Drawing.Size(26, 23);
			this.textVC39dCode.TabIndex = 4;
			this.textVC39dCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC39cCode
			// 
			this.textVC39cCode.AutoSize = false;
			this.textVC39cCode.Location = new System.Drawing.Point(38, 96);
			this.textVC39cCode.MaxLength = 2;
			this.textVC39cCode.Name = "textVC39cCode";
			this.textVC39cCode.Size = new System.Drawing.Size(26, 23);
			this.textVC39cCode.TabIndex = 3;
			this.textVC39cCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC39bCode
			// 
			this.textVC39bCode.AutoSize = false;
			this.textVC39bCode.Location = new System.Drawing.Point(38, 69);
			this.textVC39bCode.MaxLength = 2;
			this.textVC39bCode.Name = "textVC39bCode";
			this.textVC39bCode.Size = new System.Drawing.Size(26, 23);
			this.textVC39bCode.TabIndex = 2;
			this.textVC39bCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textVC39aCode
			// 
			this.textVC39aCode.AutoSize = false;
			this.textVC39aCode.Location = new System.Drawing.Point(38, 42);
			this.textVC39aCode.MaxLength = 2;
			this.textVC39aCode.Name = "textVC39aCode";
			this.textVC39aCode.Size = new System.Drawing.Size(26, 23);
			this.textVC39aCode.TabIndex = 1;
			this.textVC39aCode.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// labelVC39Amt
			// 
			this.labelVC39Amt.Location = new System.Drawing.Point(70, 23);
			this.labelVC39Amt.Name = "labelVC39Amt";
			this.labelVC39Amt.Size = new System.Drawing.Size(66, 17);
			this.labelVC39Amt.TabIndex = 0;
			this.labelVC39Amt.Text = "amount";
			this.labelVC39Amt.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelVC39Code
			// 
			this.labelVC39Code.Location = new System.Drawing.Point(32, 23);
			this.labelVC39Code.Name = "labelVC39Code";
			this.labelVC39Code.Size = new System.Drawing.Size(38, 17);
			this.labelVC39Code.TabIndex = 0;
			this.labelVC39Code.Text = "code";
			this.labelVC39Code.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelVC39d
			// 
			this.labelVC39d.Location = new System.Drawing.Point(8, 123);
			this.labelVC39d.Name = "labelVC39d";
			this.labelVC39d.Size = new System.Drawing.Size(24, 23);
			this.labelVC39d.TabIndex = 0;
			this.labelVC39d.Text = "d";
			this.labelVC39d.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC39c
			// 
			this.labelVC39c.Location = new System.Drawing.Point(8, 96);
			this.labelVC39c.Name = "labelVC39c";
			this.labelVC39c.Size = new System.Drawing.Size(24, 23);
			this.labelVC39c.TabIndex = 0;
			this.labelVC39c.Text = "c";
			this.labelVC39c.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC39b
			// 
			this.labelVC39b.Location = new System.Drawing.Point(8, 69);
			this.labelVC39b.Name = "labelVC39b";
			this.labelVC39b.Size = new System.Drawing.Size(24, 23);
			this.labelVC39b.TabIndex = 0;
			this.labelVC39b.Text = "b";
			this.labelVC39b.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// labelVC39a
			// 
			this.labelVC39a.Location = new System.Drawing.Point(8, 42);
			this.labelVC39a.Name = "labelVC39a";
			this.labelVC39a.Size = new System.Drawing.Size(24, 23);
			this.labelVC39a.TabIndex = 0;
			this.labelVC39a.Text = "a";
			this.labelVC39a.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// groupBox1
			// 
			this.groupBox1.Controls.Add(this.labelCode10);
			this.groupBox1.Controls.Add(this.labelCode9);
			this.groupBox1.Controls.Add(this.labelCode8);
			this.groupBox1.Controls.Add(this.labelCode7);
			this.groupBox1.Controls.Add(this.labelCode6);
			this.groupBox1.Controls.Add(this.labelCode5);
			this.groupBox1.Controls.Add(this.labelCode4);
			this.groupBox1.Controls.Add(this.labelCode3);
			this.groupBox1.Controls.Add(this.labelCode2);
			this.groupBox1.Controls.Add(this.labelCode1);
			this.groupBox1.Controls.Add(this.labelCode0);
			this.groupBox1.Controls.Add(this.textCode10);
			this.groupBox1.Controls.Add(this.textCode9);
			this.groupBox1.Controls.Add(this.textCode8);
			this.groupBox1.Controls.Add(this.textCode7);
			this.groupBox1.Controls.Add(this.textCode6);
			this.groupBox1.Controls.Add(this.textCode5);
			this.groupBox1.Controls.Add(this.textCode4);
			this.groupBox1.Controls.Add(this.textCode3);
			this.groupBox1.Controls.Add(this.textCode2);
			this.groupBox1.Controls.Add(this.textCode1);
			this.groupBox1.Controls.Add(this.textCode0);
			this.groupBox1.Location = new System.Drawing.Point(246, 23);
			this.groupBox1.Name = "groupBox1";
			this.groupBox1.Size = new System.Drawing.Size(432, 73);
			this.groupBox1.TabIndex = 5;
			this.groupBox1.Text = "Condition Codes";
			// 
			// labelCode10
			// 
			this.labelCode10.Location = new System.Drawing.Point(325, 23);
			this.labelCode10.Name = "labelCode10";
			this.labelCode10.Size = new System.Drawing.Size(32, 17);
			this.labelCode10.TabIndex = 0;
			this.labelCode10.Text = "28";
			this.labelCode10.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode9
			// 
			this.labelCode9.Location = new System.Drawing.Point(293, 23);
			this.labelCode9.Name = "labelCode9";
			this.labelCode9.Size = new System.Drawing.Size(32, 17);
			this.labelCode9.TabIndex = 0;
			this.labelCode9.Text = "27";
			this.labelCode9.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode8
			// 
			this.labelCode8.Location = new System.Drawing.Point(261, 23);
			this.labelCode8.Name = "labelCode8";
			this.labelCode8.Size = new System.Drawing.Size(32, 17);
			this.labelCode8.TabIndex = 0;
			this.labelCode8.Text = "26";
			this.labelCode8.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode7
			// 
			this.labelCode7.Location = new System.Drawing.Point(229, 23);
			this.labelCode7.Name = "labelCode7";
			this.labelCode7.Size = new System.Drawing.Size(32, 17);
			this.labelCode7.TabIndex = 0;
			this.labelCode7.Text = "25";
			this.labelCode7.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode6
			// 
			this.labelCode6.Location = new System.Drawing.Point(197, 23);
			this.labelCode6.Name = "labelCode6";
			this.labelCode6.Size = new System.Drawing.Size(32, 17);
			this.labelCode6.TabIndex = 0;
			this.labelCode6.Text = "24";
			this.labelCode6.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode5
			// 
			this.labelCode5.Location = new System.Drawing.Point(165, 23);
			this.labelCode5.Name = "labelCode5";
			this.labelCode5.Size = new System.Drawing.Size(32, 17);
			this.labelCode5.TabIndex = 0;
			this.labelCode5.Text = "23";
			this.labelCode5.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode4
			// 
			this.labelCode4.Location = new System.Drawing.Point(133, 23);
			this.labelCode4.Name = "labelCode4";
			this.labelCode4.Size = new System.Drawing.Size(32, 17);
			this.labelCode4.TabIndex = 0;
			this.labelCode4.Text = "22";
			this.labelCode4.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode3
			// 
			this.labelCode3.Location = new System.Drawing.Point(101, 23);
			this.labelCode3.Name = "labelCode3";
			this.labelCode3.Size = new System.Drawing.Size(32, 17);
			this.labelCode3.TabIndex = 0;
			this.labelCode3.Text = "21";
			this.labelCode3.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode2
			// 
			this.labelCode2.Location = new System.Drawing.Point(69, 23);
			this.labelCode2.Name = "labelCode2";
			this.labelCode2.Size = new System.Drawing.Size(32, 17);
			this.labelCode2.TabIndex = 0;
			this.labelCode2.Text = "20";
			this.labelCode2.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode1
			// 
			this.labelCode1.Location = new System.Drawing.Point(37, 23);
			this.labelCode1.Name = "labelCode1";
			this.labelCode1.Size = new System.Drawing.Size(32, 17);
			this.labelCode1.TabIndex = 0;
			this.labelCode1.Text = "19";
			this.labelCode1.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// labelCode0
			// 
			this.labelCode0.Location = new System.Drawing.Point(5, 23);
			this.labelCode0.Name = "labelCode0";
			this.labelCode0.Size = new System.Drawing.Size(32, 17);
			this.labelCode0.TabIndex = 0;
			this.labelCode0.Text = "18";
			this.labelCode0.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
			// 
			// textCode10
			// 
			this.textCode10.Location = new System.Drawing.Point(328, 42);
			this.textCode10.MaxLength = 2;
			this.textCode10.Name = "textCode10";
			this.textCode10.Size = new System.Drawing.Size(26, 23);
			this.textCode10.TabIndex = 11;
			this.textCode10.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode9
			// 
			this.textCode9.Location = new System.Drawing.Point(296, 42);
			this.textCode9.MaxLength = 2;
			this.textCode9.Name = "textCode9";
			this.textCode9.Size = new System.Drawing.Size(26, 23);
			this.textCode9.TabIndex = 10;
			this.textCode9.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode8
			// 
			this.textCode8.Location = new System.Drawing.Point(264, 42);
			this.textCode8.MaxLength = 2;
			this.textCode8.Name = "textCode8";
			this.textCode8.Size = new System.Drawing.Size(26, 23);
			this.textCode8.TabIndex = 9;
			this.textCode8.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode7
			// 
			this.textCode7.Location = new System.Drawing.Point(232, 42);
			this.textCode7.MaxLength = 2;
			this.textCode7.Name = "textCode7";
			this.textCode7.Size = new System.Drawing.Size(26, 23);
			this.textCode7.TabIndex = 8;
			this.textCode7.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode6
			// 
			this.textCode6.Location = new System.Drawing.Point(200, 42);
			this.textCode6.MaxLength = 2;
			this.textCode6.Name = "textCode6";
			this.textCode6.Size = new System.Drawing.Size(26, 23);
			this.textCode6.TabIndex = 7;
			this.textCode6.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode5
			// 
			this.textCode5.Location = new System.Drawing.Point(168, 42);
			this.textCode5.MaxLength = 2;
			this.textCode5.Name = "textCode5";
			this.textCode5.Size = new System.Drawing.Size(26, 23);
			this.textCode5.TabIndex = 6;
			this.textCode5.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode4
			// 
			this.textCode4.Location = new System.Drawing.Point(136, 42);
			this.textCode4.MaxLength = 2;
			this.textCode4.Name = "textCode4";
			this.textCode4.Size = new System.Drawing.Size(26, 23);
			this.textCode4.TabIndex = 5;
			this.textCode4.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode3
			// 
			this.textCode3.Location = new System.Drawing.Point(104, 42);
			this.textCode3.MaxLength = 2;
			this.textCode3.Name = "textCode3";
			this.textCode3.Size = new System.Drawing.Size(26, 23);
			this.textCode3.TabIndex = 4;
			this.textCode3.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode2
			// 
			this.textCode2.Location = new System.Drawing.Point(72, 42);
			this.textCode2.MaxLength = 2;
			this.textCode2.Name = "textCode2";
			this.textCode2.Size = new System.Drawing.Size(26, 23);
			this.textCode2.TabIndex = 3;
			this.textCode2.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode1
			// 
			this.textCode1.Location = new System.Drawing.Point(40, 42);
			this.textCode1.MaxLength = 2;
			this.textCode1.Name = "textCode1";
			this.textCode1.Size = new System.Drawing.Size(26, 23);
			this.textCode1.TabIndex = 2;
			this.textCode1.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textCode0
			// 
			this.textCode0.Location = new System.Drawing.Point(8, 42);
			this.textCode0.MaxLength = 2;
			this.textCode0.Name = "textCode0";
			this.textCode0.Size = new System.Drawing.Size(26, 23);
			this.textCode0.TabIndex = 1;
			this.textCode0.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
			// 
			// textBillType
			// 
			this.textBillType.AutoSize = false;
			this.textBillType.Location = new System.Drawing.Point(182, 23);
			this.textBillType.Name = "textBillType";
			this.textBillType.Size = new System.Drawing.Size(48, 23);
			this.textBillType.TabIndex = 1;
			// 
			// labelAdmissionType
			// 
			this.labelAdmissionType.Location = new System.Drawing.Point(36, 50);
			this.labelAdmissionType.Name = "labelAdmissionType";
			this.labelAdmissionType.Size = new System.Drawing.Size(140, 23);
			this.labelAdmissionType.TabIndex = 0;
			this.labelAdmissionType.Text = "Admission Type (1 digit)";
			this.labelAdmissionType.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textPatientStatus
			// 
			this.textPatientStatus.Location = new System.Drawing.Point(182, 104);
			this.textPatientStatus.Name = "textPatientStatus";
			this.textPatientStatus.Size = new System.Drawing.Size(48, 23);
			this.textPatientStatus.TabIndex = 4;
			// 
			// textAdmissionType
			// 
			this.textAdmissionType.AutoSize = false;
			this.textAdmissionType.Location = new System.Drawing.Point(182, 50);
			this.textAdmissionType.Name = "textAdmissionType";
			this.textAdmissionType.Size = new System.Drawing.Size(48, 23);
			this.textAdmissionType.TabIndex = 2;
			// 
			// labelPatientStatus
			// 
			this.labelPatientStatus.Location = new System.Drawing.Point(48, 104);
			this.labelPatientStatus.Name = "labelPatientStatus";
			this.labelPatientStatus.Size = new System.Drawing.Size(128, 23);
			this.labelPatientStatus.TabIndex = 0;
			this.labelPatientStatus.Text = "Patient Status (2 digit)";
			this.labelPatientStatus.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelAdmissionSource
			// 
			this.labelAdmissionSource.Location = new System.Drawing.Point(24, 77);
			this.labelAdmissionSource.Name = "labelAdmissionSource";
			this.labelAdmissionSource.Size = new System.Drawing.Size(152, 23);
			this.labelAdmissionSource.TabIndex = 0;
			this.labelAdmissionSource.Text = "Admission Source (1 char)";
			this.labelAdmissionSource.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textAdmissionSource
			// 
			this.textAdmissionSource.AutoSize = false;
			this.textAdmissionSource.Location = new System.Drawing.Point(182, 77);
			this.textAdmissionSource.Name = "textAdmissionSource";
			this.textAdmissionSource.Size = new System.Drawing.Size(48, 23);
			this.textAdmissionSource.TabIndex = 3;
			// 
			// checkIsOutsideLab
			// 
			this.checkIsOutsideLab.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.checkIsOutsideLab.Location = new System.Drawing.Point(8, 275);
			this.checkIsOutsideLab.Name = "checkIsOutsideLab";
			this.checkIsOutsideLab.Size = new System.Drawing.Size(100, 20);
			this.checkIsOutsideLab.TabIndex = 4;
			this.checkIsOutsideLab.Text = "Is Outside Lab";
			// 
			// groupDateIllnessInjuryPreg
			// 
			this.groupDateIllnessInjuryPreg.Controls.Add(this.comboDateIllnessQualifier);
			this.groupDateIllnessInjuryPreg.Controls.Add(this.textDateIllness);
			this.groupDateIllnessInjuryPreg.Controls.Add(this.labelDateIllness);
			this.groupDateIllnessInjuryPreg.Controls.Add(this.labelDateIllnessQualifier);
			this.groupDateIllnessInjuryPreg.Location = new System.Drawing.Point(8, 97);
			this.groupDateIllnessInjuryPreg.Name = "groupDateIllnessInjuryPreg";
			this.groupDateIllnessInjuryPreg.Size = new System.Drawing.Size(322, 81);
			this.groupDateIllnessInjuryPreg.TabIndex = 2;
			this.groupDateIllnessInjuryPreg.Text = "Current Illness, Injury, or Pregnancy (LMP)";
			// 
			// comboDateIllnessQualifier
			// 
			this.comboDateIllnessQualifier.Location = new System.Drawing.Point(98, 50);
			this.comboDateIllnessQualifier.Name = "comboDateIllnessQualifier";
			this.comboDateIllnessQualifier.Size = new System.Drawing.Size(216, 23);
			this.comboDateIllnessQualifier.TabIndex = 2;
			// 
			// textDateIllness
			// 
			this.textDateIllness.AutoSize = false;
			this.textDateIllness.Location = new System.Drawing.Point(98, 23);
			this.textDateIllness.Name = "textDateIllness";
			this.textDateIllness.Size = new System.Drawing.Size(80, 23);
			this.textDateIllness.TabIndex = 1;
			// 
			// labelDateIllness
			// 
			this.labelDateIllness.Location = new System.Drawing.Point(56, 23);
			this.labelDateIllness.Name = "labelDateIllness";
			this.labelDateIllness.Size = new System.Drawing.Size(36, 23);
			this.labelDateIllness.TabIndex = 0;
			this.labelDateIllness.Text = "Date";
			this.labelDateIllness.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelDateIllnessQualifier
			// 
			this.labelDateIllnessQualifier.Location = new System.Drawing.Point(8, 50);
			this.labelDateIllnessQualifier.Name = "labelDateIllnessQualifier";
			this.labelDateIllnessQualifier.Size = new System.Drawing.Size(84, 23);
			this.labelDateIllnessQualifier.TabIndex = 0;
			this.labelDateIllnessQualifier.Text = "Date Qualifier";
			this.labelDateIllnessQualifier.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// tabCanadian
			// 
			this.tabCanadian.Controls.Add(this.panel5);
			this.tabCanadian.Location = new System.Drawing.Point(2, 21);
			this.tabCanadian.Name = "tabCanadian";
			this.tabCanadian.Size = new System.Drawing.Size(1144, 141);
			this.tabCanadian.TabIndex = 3;
			this.tabCanadian.Text = "Canadian";
			// 
			// panel5
			// 
			this.panel5.AutoScroll = true;
			this.panel5.Controls.Add(this.groupBox9);
			this.panel5.Controls.Add(this.textCanadaTransRefNum);
			this.panel5.Controls.Add(this.textCanadianAccidentDate);
			this.panel5.Controls.Add(this.groupCanadaOrthoPredeterm);
			this.panel5.Controls.Add(this.groupBox8);
			this.panel5.Controls.Add(this.label76);
			this.panel5.Controls.Add(this.groupMaxPros);
			this.panel5.Controls.Add(this.butReverse);
			this.panel5.Controls.Add(this.groupMandPros);
			this.panel5.Controls.Add(this.textMissingTeeth);
			this.panel5.Controls.Add(this.butMissingTeethHelp);
			this.panel5.Controls.Add(this.labelCanadaMissingTeeth);
			this.panel5.Controls.Add(this.label43);
			this.panel5.Controls.Add(this.labelExtractedTeeth);
			this.panel5.Controls.Add(this.checkCanadianIsOrtho);
			this.panel5.Controls.Add(this.listExtractedTeeth);
			this.panel5.Dock = System.Windows.Forms.DockStyle.Fill;
			this.panel5.Location = new System.Drawing.Point(0, 0);
			this.panel5.Name = "panel5";
			this.panel5.Size = new System.Drawing.Size(1144, 383);
			this.panel5.TabIndex = 149;
			// 
			// groupBox9
			// 
			this.groupBox9.Controls.Add(this.label73);
			this.groupBox9.Controls.Add(this.label72);
			this.groupBox9.Controls.Add(this.comboReferralReason);
			this.groupBox9.Controls.Add(this.textReferralProvider);
			this.groupBox9.Location = new System.Drawing.Point(8, 8);
			this.groupBox9.Name = "groupBox9";
			this.groupBox9.Size = new System.Drawing.Size(386, 88);
			this.groupBox9.TabIndex = 11;
			this.groupBox9.Text = "Referring Provider";
			// 
			// label73
			// 
			this.label73.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label73.Location = new System.Drawing.Point(18, 23);
			this.label73.Name = "label73";
			this.label73.Size = new System.Drawing.Size(144, 30);
			this.label73.TabIndex = 2;
			this.label73.Text = "CDA Number\r\nor Identifier";
			this.label73.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label72
			// 
			this.label72.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label72.Location = new System.Drawing.Point(110, 57);
			this.label72.Name = "label72";
			this.label72.Size = new System.Drawing.Size(52, 23);
			this.label72.TabIndex = 4;
			this.label72.Text = "Reason";
			this.label72.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboReferralReason
			// 
			this.comboReferralReason.Location = new System.Drawing.Point(168, 57);
			this.comboReferralReason.Name = "comboReferralReason";
			this.comboReferralReason.Size = new System.Drawing.Size(210, 23);
			this.comboReferralReason.TabIndex = 1;
			// 
			// textReferralProvider
			// 
			this.textReferralProvider.Location = new System.Drawing.Point(168, 26);
			this.textReferralProvider.Name = "textReferralProvider";
			this.textReferralProvider.Size = new System.Drawing.Size(100, 23);
			this.textReferralProvider.TabIndex = 0;
			// 
			// textCanadaTransRefNum
			// 
			this.textCanadaTransRefNum.AutoSize = false;
			this.textCanadaTransRefNum.Location = new System.Drawing.Point(176, 131);
			this.textCanadaTransRefNum.Name = "textCanadaTransRefNum";
			this.textCanadaTransRefNum.ReadOnly = true;
			this.textCanadaTransRefNum.Size = new System.Drawing.Size(100, 23);
			this.textCanadaTransRefNum.TabIndex = 148;
			// 
			// textCanadianAccidentDate
			// 
			this.textCanadianAccidentDate.Location = new System.Drawing.Point(176, 104);
			this.textCanadianAccidentDate.Name = "textCanadianAccidentDate";
			this.textCanadianAccidentDate.Size = new System.Drawing.Size(80, 23);
			this.textCanadianAccidentDate.TabIndex = 138;
			// 
			// groupCanadaOrthoPredeterm
			// 
			this.groupCanadaOrthoPredeterm.Controls.Add(this.textCanadaExpectedPayCycle);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.textCanadaAnticipatedPayAmount);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.label82);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.textCanadaNumPaymentsAnticipated);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.label81);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.textCanadaTreatDuration);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.label80);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.label79);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.textCanadaInitialPayment);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.label78);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.label77);
			this.groupCanadaOrthoPredeterm.Controls.Add(this.textDateCanadaEstTreatStartDate);
			this.groupCanadaOrthoPredeterm.Enabled = false;
			this.groupCanadaOrthoPredeterm.Location = new System.Drawing.Point(8, 186);
			this.groupCanadaOrthoPredeterm.Name = "groupCanadaOrthoPredeterm";
			this.groupCanadaOrthoPredeterm.Size = new System.Drawing.Size(386, 189);
			this.groupCanadaOrthoPredeterm.TabIndex = 147;
			this.groupCanadaOrthoPredeterm.Text = "Ortho Treatment (Predetermination Only)";
			// 
			// textCanadaExpectedPayCycle
			// 
			this.textCanadaExpectedPayCycle.Location = new System.Drawing.Point(212, 131);
			this.textCanadaExpectedPayCycle.Name = "textCanadaExpectedPayCycle";
			this.textCanadaExpectedPayCycle.Size = new System.Drawing.Size(80, 23);
			this.textCanadaExpectedPayCycle.TabIndex = 158;
			// 
			// textCanadaAnticipatedPayAmount
			// 
			this.textCanadaAnticipatedPayAmount.Location = new System.Drawing.Point(212, 158);
			this.textCanadaAnticipatedPayAmount.Name = "textCanadaAnticipatedPayAmount";
			this.textCanadaAnticipatedPayAmount.Size = new System.Drawing.Size(80, 23);
			this.textCanadaAnticipatedPayAmount.TabIndex = 157;
			// 
			// label82
			// 
			this.label82.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label82.Location = new System.Drawing.Point(62, 158);
			this.label82.Name = "label82";
			this.label82.Size = new System.Drawing.Size(144, 23);
			this.label82.TabIndex = 156;
			this.label82.Text = "Anticipated Pay Amount";
			this.label82.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textCanadaNumPaymentsAnticipated
			// 
			this.textCanadaNumPaymentsAnticipated.Location = new System.Drawing.Point(212, 104);
			this.textCanadaNumPaymentsAnticipated.Name = "textCanadaNumPaymentsAnticipated";
			this.textCanadaNumPaymentsAnticipated.Size = new System.Drawing.Size(80, 23);
			this.textCanadaNumPaymentsAnticipated.TabIndex = 155;
			// 
			// label81
			// 
			this.label81.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label81.Location = new System.Drawing.Point(18, 104);
			this.label81.Name = "label81";
			this.label81.Size = new System.Drawing.Size(188, 23);
			this.label81.TabIndex = 154;
			this.label81.Text = "Number of Payments Anticipated";
			this.label81.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textCanadaTreatDuration
			// 
			this.textCanadaTreatDuration.Location = new System.Drawing.Point(212, 50);
			this.textCanadaTreatDuration.Name = "textCanadaTreatDuration";
			this.textCanadaTreatDuration.Size = new System.Drawing.Size(80, 23);
			this.textCanadaTreatDuration.TabIndex = 153;
			// 
			// label80
			// 
			this.label80.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label80.Location = new System.Drawing.Point(38, 50);
			this.label80.Name = "label80";
			this.label80.Size = new System.Drawing.Size(168, 23);
			this.label80.TabIndex = 152;
			this.label80.Text = "Treatment Duration (Months)";
			this.label80.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label79
			// 
			this.label79.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label79.Location = new System.Drawing.Point(14, 131);
			this.label79.Name = "label79";
			this.label79.Size = new System.Drawing.Size(192, 23);
			this.label79.TabIndex = 150;
			this.label79.Text = "Expected Payment Cycle (Months)";
			this.label79.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textCanadaInitialPayment
			// 
			this.textCanadaInitialPayment.Location = new System.Drawing.Point(212, 77);
			this.textCanadaInitialPayment.Name = "textCanadaInitialPayment";
			this.textCanadaInitialPayment.Size = new System.Drawing.Size(80, 23);
			this.textCanadaInitialPayment.TabIndex = 149;
			// 
			// label78
			// 
			this.label78.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label78.Location = new System.Drawing.Point(114, 77);
			this.label78.Name = "label78";
			this.label78.Size = new System.Drawing.Size(92, 23);
			this.label78.TabIndex = 141;
			this.label78.Text = "Initial Payment";
			this.label78.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label77
			// 
			this.label77.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label77.Location = new System.Drawing.Point(30, 23);
			this.label77.Name = "label77";
			this.label77.Size = new System.Drawing.Size(176, 23);
			this.label77.TabIndex = 140;
			this.label77.Text = "Estimated Treatment Start Date";
			this.label77.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textDateCanadaEstTreatStartDate
			// 
			this.textDateCanadaEstTreatStartDate.Location = new System.Drawing.Point(212, 23);
			this.textDateCanadaEstTreatStartDate.Name = "textDateCanadaEstTreatStartDate";
			this.textDateCanadaEstTreatStartDate.Size = new System.Drawing.Size(80, 23);
			this.textDateCanadaEstTreatStartDate.TabIndex = 139;
			// 
			// groupBox8
			// 
			this.groupBox8.Controls.Add(this.checkImages);
			this.groupBox8.Controls.Add(this.checkXrays);
			this.groupBox8.Controls.Add(this.checkModels);
			this.groupBox8.Controls.Add(this.checkCorrespondence);
			this.groupBox8.Controls.Add(this.checkEmail);
			this.groupBox8.Location = new System.Drawing.Point(765, 207);
			this.groupBox8.Name = "groupBox8";
			this.groupBox8.Size = new System.Drawing.Size(172, 147);
			this.groupBox8.TabIndex = 10;
			this.groupBox8.Text = "Materials Forwarded";
			// 
			// checkImages
			// 
			this.checkImages.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.checkImages.Location = new System.Drawing.Point(8, 119);
			this.checkImages.Name = "checkImages";
			this.checkImages.Size = new System.Drawing.Size(62, 20);
			this.checkImages.TabIndex = 4;
			this.checkImages.Text = "Images";
			// 
			// checkXrays
			// 
			this.checkXrays.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.checkXrays.Location = new System.Drawing.Point(8, 95);
			this.checkXrays.Name = "checkXrays";
			this.checkXrays.Size = new System.Drawing.Size(57, 20);
			this.checkXrays.TabIndex = 3;
			this.checkXrays.Text = "X-rays";
			// 
			// checkModels
			// 
			this.checkModels.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.checkModels.Location = new System.Drawing.Point(8, 71);
			this.checkModels.Name = "checkModels";
			this.checkModels.Size = new System.Drawing.Size(63, 20);
			this.checkModels.TabIndex = 2;
			this.checkModels.Text = "Models";
			// 
			// checkCorrespondence
			// 
			this.checkCorrespondence.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.checkCorrespondence.Location = new System.Drawing.Point(8, 47);
			this.checkCorrespondence.Name = "checkCorrespondence";
			this.checkCorrespondence.Size = new System.Drawing.Size(112, 20);
			this.checkCorrespondence.TabIndex = 1;
			this.checkCorrespondence.Text = "Correspondence";
			// 
			// checkEmail
			// 
			this.checkEmail.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.checkEmail.Location = new System.Drawing.Point(8, 23);
			this.checkEmail.Name = "checkEmail";
			this.checkEmail.Size = new System.Drawing.Size(57, 20);
			this.checkEmail.TabIndex = 0;
			this.checkEmail.Text = "E-Mail";
			// 
			// label76
			// 
			this.label76.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label76.Location = new System.Drawing.Point(78, 131);
			this.label76.Name = "label76";
			this.label76.Size = new System.Drawing.Size(92, 23);
			this.label76.TabIndex = 146;
			this.label76.Text = "Trans Ref Num";
			this.label76.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// groupMaxPros
			// 
			this.groupMaxPros.Controls.Add(this.comboMaxProsth);
			this.groupMaxPros.Controls.Add(this.label69);
			this.groupMaxPros.Controls.Add(this.textDateInitialUpper);
			this.groupMaxPros.Controls.Add(this.label70);
			this.groupMaxPros.Controls.Add(this.comboMaxProsthMaterial);
			this.groupMaxPros.Controls.Add(this.label71);
			this.groupMaxPros.Location = new System.Drawing.Point(402, 8);
			this.groupMaxPros.Name = "groupMaxPros";
			this.groupMaxPros.Size = new System.Drawing.Size(355, 108);
			this.groupMaxPros.TabIndex = 12;
			this.groupMaxPros.Text = "Maxillary Prosthesis";
			// 
			// comboMaxProsth
			// 
			this.comboMaxProsth.Location = new System.Drawing.Point(160, 23);
			this.comboMaxProsth.Name = "comboMaxProsth";
			this.comboMaxProsth.Size = new System.Drawing.Size(187, 23);
			this.comboMaxProsth.TabIndex = 14;
			this.comboMaxProsth.SelectionChangeCommitted += new System.EventHandler(this.comboMaxProsth_SelectionChangeCommitted);
			// 
			// label69
			// 
			this.label69.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label69.Location = new System.Drawing.Point(14, 23);
			this.label69.Name = "label69";
			this.label69.Size = new System.Drawing.Size(140, 23);
			this.label69.TabIndex = 1;
			this.label69.Text = "Initial placement upper?";
			this.label69.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textDateInitialUpper
			// 
			this.textDateInitialUpper.Location = new System.Drawing.Point(160, 50);
			this.textDateInitialUpper.Name = "textDateInitialUpper";
			this.textDateInitialUpper.Size = new System.Drawing.Size(80, 23);
			this.textDateInitialUpper.TabIndex = 2;
			// 
			// label70
			// 
			this.label70.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label70.Location = new System.Drawing.Point(86, 50);
			this.label70.Name = "label70";
			this.label70.Size = new System.Drawing.Size(68, 23);
			this.label70.TabIndex = 3;
			this.label70.Text = "Initial Date";
			this.label70.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboMaxProsthMaterial
			// 
			this.comboMaxProsthMaterial.Location = new System.Drawing.Point(160, 77);
			this.comboMaxProsthMaterial.Name = "comboMaxProsthMaterial";
			this.comboMaxProsthMaterial.Size = new System.Drawing.Size(187, 23);
			this.comboMaxProsthMaterial.TabIndex = 4;
			// 
			// label71
			// 
			this.label71.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label71.Location = new System.Drawing.Point(42, 77);
			this.label71.Name = "label71";
			this.label71.Size = new System.Drawing.Size(112, 23);
			this.label71.TabIndex = 7;
			this.label71.Text = "Prosthesis Material";
			this.label71.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// butReverse
			// 
			this.butReverse.Enabled = false;
			this.butReverse.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butReverse.Location = new System.Drawing.Point(282, 131);
			this.butReverse.Name = "butReverse";
			this.butReverse.Size = new System.Drawing.Size(59, 23);
			this.butReverse.TabIndex = 138;
			this.butReverse.Text = "Reverse";
			this.butReverse.Click += new System.EventHandler(this.butReverse_Click);
			// 
			// groupMandPros
			// 
			this.groupMandPros.Controls.Add(this.comboMandProsth);
			this.groupMandPros.Controls.Add(this.label66);
			this.groupMandPros.Controls.Add(this.textDateInitialLower);
			this.groupMandPros.Controls.Add(this.label67);
			this.groupMandPros.Controls.Add(this.comboMandProsthMaterial);
			this.groupMandPros.Controls.Add(this.label68);
			this.groupMandPros.Location = new System.Drawing.Point(402, 124);
			this.groupMandPros.Name = "groupMandPros";
			this.groupMandPros.Size = new System.Drawing.Size(355, 108);
			this.groupMandPros.TabIndex = 13;
			this.groupMandPros.Text = "Mandibular Prosthesis";
			// 
			// comboMandProsth
			// 
			this.comboMandProsth.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
			this.comboMandProsth.FormattingEnabled = true;
			this.comboMandProsth.Location = new System.Drawing.Point(160, 23);
			this.comboMandProsth.Name = "comboMandProsth";
			this.comboMandProsth.Size = new System.Drawing.Size(187, 23);
			this.comboMandProsth.TabIndex = 14;
			this.comboMandProsth.SelectionChangeCommitted += new System.EventHandler(this.comboMandProsth_SelectionChangeCommitted);
			// 
			// label66
			// 
			this.label66.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label66.Location = new System.Drawing.Point(18, 23);
			this.label66.Name = "label66";
			this.label66.Size = new System.Drawing.Size(136, 23);
			this.label66.TabIndex = 1;
			this.label66.Text = "Initial placement lower?";
			this.label66.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textDateInitialLower
			// 
			this.textDateInitialLower.Location = new System.Drawing.Point(160, 50);
			this.textDateInitialLower.Name = "textDateInitialLower";
			this.textDateInitialLower.Size = new System.Drawing.Size(80, 23);
			this.textDateInitialLower.TabIndex = 2;
			// 
			// label67
			// 
			this.label67.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label67.Location = new System.Drawing.Point(86, 50);
			this.label67.Name = "label67";
			this.label67.Size = new System.Drawing.Size(68, 23);
			this.label67.TabIndex = 3;
			this.label67.Text = "Initial Date";
			this.label67.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboMandProsthMaterial
			// 
			this.comboMandProsthMaterial.Location = new System.Drawing.Point(160, 77);
			this.comboMandProsthMaterial.Name = "comboMandProsthMaterial";
			this.comboMandProsthMaterial.Size = new System.Drawing.Size(187, 23);
			this.comboMandProsthMaterial.TabIndex = 4;
			// 
			// label68
			// 
			this.label68.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label68.Location = new System.Drawing.Point(42, 77);
			this.label68.Name = "label68";
			this.label68.Size = new System.Drawing.Size(112, 23);
			this.label68.TabIndex = 7;
			this.label68.Text = "Prosthesis Material";
			this.label68.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// textMissingTeeth
			// 
			this.textMissingTeeth.Location = new System.Drawing.Point(765, 155);
			this.textMissingTeeth.Multiline = true;
			this.textMissingTeeth.Name = "textMissingTeeth";
			this.textMissingTeeth.Size = new System.Drawing.Size(172, 44);
			this.textMissingTeeth.TabIndex = 144;
			// 
			// butMissingTeethHelp
			// 
			this.butMissingTeethHelp.Location = new System.Drawing.Point(912, 8);
			this.butMissingTeethHelp.Name = "butMissingTeethHelp";
			this.butMissingTeethHelp.Size = new System.Drawing.Size(25, 23);
			this.butMissingTeethHelp.TabIndex = 137;
			this.butMissingTeethHelp.Text = "?";
			this.butMissingTeethHelp.Click += new System.EventHandler(this.butMissingTeethHelp_Click);
			// 
			// labelCanadaMissingTeeth
			// 
			this.labelCanadaMissingTeeth.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.labelCanadaMissingTeeth.Location = new System.Drawing.Point(765, 136);
			this.labelCanadaMissingTeeth.Name = "labelCanadaMissingTeeth";
			this.labelCanadaMissingTeeth.Size = new System.Drawing.Size(172, 17);
			this.labelCanadaMissingTeeth.TabIndex = 143;
			this.labelCanadaMissingTeeth.Text = "Missing Teeth";
			this.labelCanadaMissingTeeth.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// label43
			// 
			this.label43.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.label43.Location = new System.Drawing.Point(82, 104);
			this.label43.Name = "label43";
			this.label43.Size = new System.Drawing.Size(88, 23);
			this.label43.TabIndex = 139;
			this.label43.Text = "Accident Date";
			this.label43.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelExtractedTeeth
			// 
			this.labelExtractedTeeth.ImeMode = System.Windows.Forms.ImeMode.NoControl;
			this.labelExtractedTeeth.Location = new System.Drawing.Point(765, 8);
			this.labelExtractedTeeth.Name = "labelExtractedTeeth";
			this.labelExtractedTeeth.Size = new System.Drawing.Size(141, 23);
			this.labelExtractedTeeth.TabIndex = 142;
			this.labelExtractedTeeth.Text = "Extracted Teeth";
			this.labelExtractedTeeth.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// checkCanadianIsOrtho
			// 
			this.checkCanadianIsOrtho.Location = new System.Drawing.Point(176, 158);
			this.checkCanadianIsOrtho.Name = "checkCanadianIsOrtho";
			this.checkCanadianIsOrtho.Size = new System.Drawing.Size(185, 20);
			this.checkCanadianIsOrtho.TabIndex = 140;
			this.checkCanadianIsOrtho.Text = "Treatment Required for Ortho";
			// 
			// listExtractedTeeth
			// 
			this.listExtractedTeeth.Location = new System.Drawing.Point(765, 33);
			this.listExtractedTeeth.Name = "listExtractedTeeth";
			this.listExtractedTeeth.Size = new System.Drawing.Size(172, 95);
			this.listExtractedTeeth.TabIndex = 141;
			// 
			// tabHistory
			// 
			this.tabHistory.Controls.Add(this.labelHistoryNone);
			this.tabHistory.Controls.Add(this.butAdd);
			this.tabHistory.Controls.Add(this.gridStatusHistory);
			this.tabHistory.Location = new System.Drawing.Point(2, 21);
			this.tabHistory.Name = "tabHistory";
			this.tabHistory.Padding = new System.Windows.Forms.Padding(3);
			this.tabHistory.Size = new System.Drawing.Size(1144, 141);
			this.tabHistory.TabIndex = 5;
			this.tabHistory.Text = "Status History";
			// 
			// labelHistoryNone
			// 
			this.labelHistoryNone.Location = new System.Drawing.Point(92, 8);
			this.labelHistoryNone.Name = "labelHistoryNone";
			this.labelHistoryNone.Size = new System.Drawing.Size(332, 18);
			this.labelHistoryNone.TabIndex = 158;
			this.labelHistoryNone.Text = "(no defs are defined for the ClaimCustomTracking category)";
			this.labelHistoryNone.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			// 
			// butAdd
			// 
			this.butAdd.Icon = OpenPmsDental.UI.EnumIcons.Add;
			this.butAdd.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butAdd.Location = new System.Drawing.Point(6, 6);
			this.butAdd.Name = "butAdd";
			this.butAdd.Size = new System.Drawing.Size(84, 24);
			this.butAdd.TabIndex = 157;
			this.butAdd.Text = "Add";
			this.butAdd.Click += new System.EventHandler(this.butAdd_Click);
			// 
			// gridStatusHistory
			// 
			this.gridStatusHistory.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridStatusHistory.Location = new System.Drawing.Point(6, 33);
			this.gridStatusHistory.Name = "gridStatusHistory";
			this.gridStatusHistory.Size = new System.Drawing.Size(1098, 108);
			this.gridStatusHistory.TabIndex = 156;
			this.gridStatusHistory.Title = "Claim Custom Tracking Status History";
			this.gridStatusHistory.TranslationName = "TableStatusHistory";
			this.gridStatusHistory.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridStatusHistory_CellDoubleClick);
			// 
			// butViewEra
			// 
			this.butViewEra.Location = new System.Drawing.Point(8, 444);
			this.butViewEra.Name = "butViewEra";
			this.butViewEra.Size = new System.Drawing.Size(94, 23);
			this.butViewEra.TabIndex = 263;
			this.butViewEra.Text = "View ERA";
			this.butViewEra.Click += new System.EventHandler(this.butViewEra_Click);
			// 
			// butPickProvTreat
			// 
			this.butPickProvTreat.Location = new System.Drawing.Point(556, 116);
			this.butPickProvTreat.Name = "butPickProvTreat";
			this.butPickProvTreat.Size = new System.Drawing.Size(23, 23);
			this.butPickProvTreat.TabIndex = 262;
			this.butPickProvTreat.Text = "...";
			this.butPickProvTreat.Click += new System.EventHandler(this.butPickProvTreat_Click);
			// 
			// butPickProvBill
			// 
			this.butPickProvBill.Location = new System.Drawing.Point(556, 89);
			this.butPickProvBill.Name = "butPickProvBill";
			this.butPickProvBill.Size = new System.Drawing.Size(23, 23);
			this.butPickProvBill.TabIndex = 261;
			this.butPickProvBill.Text = "...";
			this.butPickProvBill.Click += new System.EventHandler(this.butPickProvBill_Click);
			// 
			// butResend
			// 
			this.butResend.Location = new System.Drawing.Point(210, 116);
			this.butResend.Name = "butResend";
			this.butResend.Size = new System.Drawing.Size(51, 23);
			this.butResend.TabIndex = 154;
			this.butResend.Text = "Resend";
			this.butResend.Click += new System.EventHandler(this.butResend_Click);
			// 
			// labelDelivery
			// 
			this.labelDelivery.Location = new System.Drawing.Point(22, 170);
			this.labelDelivery.Name = "labelDelivery";
			this.labelDelivery.Size = new System.Drawing.Size(88, 23);
			this.labelDelivery.TabIndex = 169;
			this.labelDelivery.Text = "Delivery";
			this.labelDelivery.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.labelDelivery.Visible = false;
			// 
			// labelDeliveryState
			// 
			this.labelDeliveryState.AutoEllipsis = true;
			this.labelDeliveryState.Location = new System.Drawing.Point(116, 170);
			this.labelDeliveryState.Name = "labelDeliveryState";
			this.labelDeliveryState.Size = new System.Drawing.Size(463, 23);
			this.labelDeliveryState.TabIndex = 170;
			this.labelDeliveryState.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.labelDeliveryState.Visible = false;
			// 
			// butClaimsToSend
			// 
			this.butClaimsToSend.Location = new System.Drawing.Point(116, 197);
			this.butClaimsToSend.Name = "butClaimsToSend";
			this.butClaimsToSend.Size = new System.Drawing.Size(108, 23);
			this.butClaimsToSend.TabIndex = 171;
			this.butClaimsToSend.Text = "Claims to Send";
			this.butClaimsToSend.Visible = false;
			this.butClaimsToSend.Click += new System.EventHandler(this.butClaimsToSend_Click);
			// 
			// butSendAgain
			// 
			this.butSendAgain.Location = new System.Drawing.Point(230, 197);
			this.butSendAgain.Name = "butSendAgain";
			this.butSendAgain.Size = new System.Drawing.Size(88, 23);
			this.butSendAgain.TabIndex = 172;
			this.butSendAgain.Text = "Send Later";
			this.butSendAgain.Visible = false;
			this.butSendAgain.Click += new System.EventHandler(this.butSendAgain_Click);
			// 
			// butSendNow
			// 
			this.butSendNow.Location = new System.Drawing.Point(324, 197);
			this.butSendNow.Name = "butSendNow";
			this.butSendNow.Size = new System.Drawing.Size(88, 23);
			this.butSendNow.TabIndex = 173;
			this.butSendNow.Text = "Send Now";
			this.butSendNow.Visible = false;
			this.butSendNow.Click += new System.EventHandler(this.butSendNow_Click);
			// 
			// textDateSent
			// 
			this.textDateSent.AutoSize = false;
			this.textDateSent.Location = new System.Drawing.Point(116, 116);
			this.textDateSent.Name = "textDateSent";
			this.textDateSent.Size = new System.Drawing.Size(88, 23);
			this.textDateSent.TabIndex = 152;
			// 
			// labelDateSent
			// 
			this.labelDateSent.Location = new System.Drawing.Point(46, 116);
			this.labelDateSent.Name = "labelDateSent";
			this.labelDateSent.Size = new System.Drawing.Size(64, 23);
			this.labelDateSent.TabIndex = 153;
			this.labelDateSent.Text = "Date Sent";
			this.labelDateSent.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboClaimForm
			// 
			this.comboClaimForm.Location = new System.Drawing.Point(400, 62);
			this.comboClaimForm.Name = "comboClaimForm";
			this.comboClaimForm.Size = new System.Drawing.Size(150, 23);
			this.comboClaimForm.TabIndex = 148;
			// 
			// label87
			// 
			this.label87.Location = new System.Drawing.Point(322, 62);
			this.label87.Name = "label87";
			this.label87.Size = new System.Drawing.Size(72, 23);
			this.label87.TabIndex = 147;
			this.label87.Text = "ClaimForm";
			this.label87.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboMedType
			// 
			this.comboMedType.Location = new System.Drawing.Point(400, 35);
			this.comboMedType.Name = "comboMedType";
			this.comboMedType.Size = new System.Drawing.Size(150, 23);
			this.comboMedType.TabIndex = 146;
			// 
			// label86
			// 
			this.label86.Location = new System.Drawing.Point(326, 35);
			this.label86.Name = "label86";
			this.label86.Size = new System.Drawing.Size(68, 23);
			this.label86.TabIndex = 145;
			this.label86.Text = "Med/Dent";
			this.label86.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboClaimType
			// 
			this.comboClaimType.Enabled = false;
			this.comboClaimType.Location = new System.Drawing.Point(116, 35);
			this.comboClaimType.Name = "comboClaimType";
			this.comboClaimType.Size = new System.Drawing.Size(150, 23);
			this.comboClaimType.TabIndex = 140;
			// 
			// butHistory
			// 
			this.butHistory.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butHistory.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butHistory.Location = new System.Drawing.Point(492, 978);
			this.butHistory.Name = "butHistory";
			this.butHistory.Size = new System.Drawing.Size(86, 24);
			this.butHistory.TabIndex = 136;
			this.butHistory.Text = "History";
			this.butHistory.Click += new System.EventHandler(this.butHistory_Click);
			// 
			// textReasonUnder
			// 
			this.textReasonUnder.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textReasonUnder.Location = new System.Drawing.Point(777, 494);
			this.textReasonUnder.MaxLength = 255;
			this.textReasonUnder.Multiline = true;
			this.textReasonUnder.Name = "textReasonUnder";
			this.textReasonUnder.Size = new System.Drawing.Size(383, 102);
			this.textReasonUnder.TabIndex = 130;
			// 
			// label4
			// 
			this.label4.Location = new System.Drawing.Point(777, 475);
			this.label4.Name = "label4";
			this.label4.Size = new System.Drawing.Size(383, 17);
			this.label4.TabIndex = 131;
			this.label4.Text = "Reasons underpaid:  (shows on patient bill)";
			this.label4.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
			// 
			// gridPay
			// 
			this.gridPay.Location = new System.Drawing.Point(8, 475);
			this.gridPay.Name = "gridPay";
			this.gridPay.Size = new System.Drawing.Size(569, 121);
			this.gridPay.TabIndex = 135;
			this.gridPay.Title = "Insurance Payments";
			this.gridPay.TranslationName = "TableClaimPay";
			this.gridPay.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridPay_CellDoubleClick);
			this.gridPay.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridPay_CellClick);
			// 
			// groupEnterPayment
			// 
			this.groupEnterPayment.Controls.Add(this.butSavePayment);
			this.groupEnterPayment.Controls.Add(this.butUndoPayment);
			this.groupEnterPayment.Controls.Add(this.butWriteOffUnpaid);
			this.groupEnterPayment.Controls.Add(this.butDeductiblePayment);
			this.groupEnterPayment.Controls.Add(this.butPaySupp);
			this.groupEnterPayment.Controls.Add(this.butPayTotal);
			this.groupEnterPayment.Controls.Add(this.butPayProc);
			this.groupEnterPayment.Location = new System.Drawing.Point(892, 8);
			this.groupEnterPayment.Name = "groupEnterPayment";
			this.groupEnterPayment.Size = new System.Drawing.Size(268, 135);
			this.groupEnterPayment.TabIndex = 132;
			this.groupEnterPayment.Text = "Enter Payment";
			// 
			// butPaySupp
			// 
			this.butPaySupp.Location = new System.Drawing.Point(8, 77);
			this.butPaySupp.Name = "butPaySupp";
			this.butPaySupp.Size = new System.Drawing.Size(114, 23);
			this.butPaySupp.TabIndex = 102;
			this.butPaySupp.Text = "S&upplemental";
			this.butPaySupp.Click += new System.EventHandler(this.butPaySupp_Click);
			// 
			// butPayTotal
			// 
			this.butPayTotal.Location = new System.Drawing.Point(8, 23);
			this.butPayTotal.Name = "butPayTotal";
			this.butPayTotal.Size = new System.Drawing.Size(114, 23);
			this.butPayTotal.TabIndex = 100;
			this.butPayTotal.Text = "As &Total";
			this.butPayTotal.Click += new System.EventHandler(this.butPayTotal_Click);
			// 
			// butSavePayment
			// 
			this.butSavePayment.Location = new System.Drawing.Point(146, 23);
			this.butSavePayment.Name = "butSavePayment";
			this.butSavePayment.Size = new System.Drawing.Size(114, 23);
			this.butSavePayment.TabIndex = 103;
			this.butSavePayment.Text = "Save Payment";
			this.butSavePayment.Click += new System.EventHandler(this.butSavePayment_Click);
			// 
			// butUndoPayment
			// 
			this.butUndoPayment.Location = new System.Drawing.Point(146, 50);
			this.butUndoPayment.Name = "butUndoPayment";
			this.butUndoPayment.Size = new System.Drawing.Size(114, 23);
			this.butUndoPayment.TabIndex = 104;
			this.butUndoPayment.Text = "Undo";
			this.butUndoPayment.Click += new System.EventHandler(this.butUndoPayment_Click);
			// 
			// butWriteOffUnpaid
			// 
			this.butWriteOffUnpaid.Location = new System.Drawing.Point(146, 77);
			this.butWriteOffUnpaid.Name = "butWriteOffUnpaid";
			this.butWriteOffUnpaid.Size = new System.Drawing.Size(114, 23);
			this.butWriteOffUnpaid.TabIndex = 105;
			this.butWriteOffUnpaid.Text = "Write Off Unpaid";
			this.butWriteOffUnpaid.Click += new System.EventHandler(this.butWriteOffUnpaid_Click);
			// 
			// butDeductiblePayment
			// 
			this.butDeductiblePayment.Location = new System.Drawing.Point(8, 104);
			this.butDeductiblePayment.Name = "butDeductiblePayment";
			this.butDeductiblePayment.Size = new System.Drawing.Size(114, 23);
			this.butDeductiblePayment.TabIndex = 106;
			this.butDeductiblePayment.Text = "Deductible";
			this.butDeductiblePayment.Click += new System.EventHandler(this.butDeductiblePayment_Click);
			// 
			// textAllowedTotal
			// 
			this.textAllowedTotal.Location = new System.Drawing.Point(566, 444);
			this.textAllowedTotal.MaxVal = 100000000D;
			this.textAllowedTotal.MinVal = -100000000D;
			this.textAllowedTotal.Name = "textAllowedTotal";
			this.textAllowedTotal.ReadOnly = true;
			this.textAllowedTotal.Size = new System.Drawing.Size(63, 23);
			this.textAllowedTotal.TabIndex = 4;
			this.textAllowedTotal.TabStop = false;
			this.textAllowedTotal.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// butPayProc
			// 
			this.butPayProc.Location = new System.Drawing.Point(8, 50);
			this.butPayProc.Name = "butPayProc";
			this.butPayProc.Size = new System.Drawing.Size(114, 23);
			this.butPayProc.TabIndex = 101;
			this.butPayProc.Text = "&By Procedure";
			this.butPayProc.Click += new System.EventHandler(this.butPayProc_Click);
			// 
			// label20
			// 
			this.label20.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.label20.Location = new System.Drawing.Point(909, 968);
			this.label20.Name = "label20";
			this.label20.Size = new System.Drawing.Size(168, 34);
			this.label20.TabIndex = 92;
			this.label20.Text = "(payment changes are saved as they are made)";
			this.label20.TextAlign = System.Drawing.ContentAlignment.BottomRight;
			// 
			// butSend
			// 
			this.butSend.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butSend.Icon = OpenPmsDental.UI.EnumIcons.Send;
			this.butSend.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butSend.Location = new System.Drawing.Point(400, 978);
			this.butSend.Name = "butSend";
			this.butSend.Size = new System.Drawing.Size(86, 24);
			this.butSend.TabIndex = 130;
			this.butSend.Text = "Send";
			this.butSend.Click += new System.EventHandler(this.butSend_Click);
			// 
			// gridProc
			// 
			this.gridProc.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.gridProc.Location = new System.Drawing.Point(8, 240);
			this.gridProc.MinimumSize = new System.Drawing.Size(1149, 200);
			this.gridProc.Name = "gridProc";
			this.gridProc.SelectionMode = OpenPmsDental.UI.GridSelectionMode.MultiExtended;
			this.gridProc.Size = new System.Drawing.Size(1152, 200);
			this.gridProc.TabIndex = 128;
			this.gridProc.Title = "Procedures";
			this.gridProc.TranslationName = "TableClaimProc";
			this.gridProc.CellDoubleClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridProc_CellDoubleClick);
			this.gridProc.CellClick += new OpenPmsDental.UI.ODGridClickEventHandler(this.gridProc_CellClick);
			// 
			// butSplit
			// 
			this.butSplit.Location = new System.Drawing.Point(900, 151);
			this.butSplit.Name = "butSplit";
			this.butSplit.Size = new System.Drawing.Size(114, 23);
			this.butSplit.TabIndex = 127;
			this.butSplit.Text = "Split Claim";
			this.butSplit.Click += new System.EventHandler(this.butSplit_Click);
			// 
			// butLabel
			// 
			this.butLabel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butLabel.Image = OpenPmsDental.UI.IconLibrary.GetBitmap(OpenPmsDental.UI.EnumIcons.Label,18,16);
			this.butLabel.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butLabel.Location = new System.Drawing.Point(123, 978);
			this.butLabel.Name = "butLabel";
			this.butLabel.Size = new System.Drawing.Size(81, 24);
			this.butLabel.TabIndex = 126;
			this.butLabel.Text = "Label";
			this.butLabel.Click += new System.EventHandler(this.butLabel_Click);
			// 
			// comboClinic
			// 
			this.comboClinic.Enabled = false;
			this.comboClinic.HqDescription = "None";
			this.comboClinic.IncludeUnassigned = true;
			this.comboClinic.Location = new System.Drawing.Point(357, 8);
			this.comboClinic.Name = "comboClinic";
			this.comboClinic.Size = new System.Drawing.Size(193, 23);
			this.comboClinic.TabIndex = 121;
			this.comboClinic.SelectionChangeCommitted += new System.EventHandler(this.ComboClinic_SelectionChangeCommitted);
			// 
			// textDateService
			// 
			this.textDateService.AutoSize = false;
			this.textDateService.Location = new System.Drawing.Point(116, 62);
			this.textDateService.Name = "textDateService";
			this.textDateService.Size = new System.Drawing.Size(88, 23);
			this.textDateService.TabIndex = 119;
			// 
			// textWriteOff
			// 
			this.textWriteOff.AutoSize = false;
			this.textWriteOff.Location = new System.Drawing.Point(752, 444);
			this.textWriteOff.MaxVal = 100000000D;
			this.textWriteOff.MinVal = -100000000D;
			this.textWriteOff.Name = "textWriteOff";
			this.textWriteOff.ReadOnly = true;
			this.textWriteOff.Size = new System.Drawing.Size(63, 23);
			this.textWriteOff.TabIndex = 113;
			this.textWriteOff.TabStop = false;
			this.textWriteOff.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textInsPayEst
			// 
			this.textInsPayEst.AutoSize = false;
			this.textInsPayEst.Location = new System.Drawing.Point(628, 444);
			this.textInsPayEst.Name = "textInsPayEst";
			this.textInsPayEst.ReadOnly = true;
			this.textInsPayEst.Size = new System.Drawing.Size(63, 23);
			this.textInsPayEst.TabIndex = 40;
			this.textInsPayEst.TabStop = false;
			this.textInsPayEst.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textInsPayAmt
			// 
			this.textInsPayAmt.AutoSize = false;
			this.textInsPayAmt.Location = new System.Drawing.Point(690, 444);
			this.textInsPayAmt.MaxVal = 100000000D;
			this.textInsPayAmt.MinVal = -100000000D;
			this.textInsPayAmt.Name = "textInsPayAmt";
			this.textInsPayAmt.ReadOnly = true;
			this.textInsPayAmt.Size = new System.Drawing.Size(63, 23);
			this.textInsPayAmt.TabIndex = 6;
			this.textInsPayAmt.TabStop = false;
			this.textInsPayAmt.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textClaimFee
			// 
			this.textClaimFee.Location = new System.Drawing.Point(442, 444);
			this.textClaimFee.Name = "textClaimFee";
			this.textClaimFee.ReadOnly = true;
			this.textClaimFee.Size = new System.Drawing.Size(63, 23);
			this.textClaimFee.TabIndex = 51;
			this.textClaimFee.TabStop = false;
			this.textClaimFee.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textDedApplied
			// 
			this.textDedApplied.Location = new System.Drawing.Point(504, 444);
			this.textDedApplied.MaxVal = 100000000D;
			this.textDedApplied.MinVal = -100000000D;
			this.textDedApplied.Name = "textDedApplied";
			this.textDedApplied.ReadOnly = true;
			this.textDedApplied.Size = new System.Drawing.Size(63, 23);
			this.textDedApplied.TabIndex = 4;
			this.textDedApplied.TabStop = false;
			this.textDedApplied.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// textPredeterm
			// 
			this.textPredeterm.Location = new System.Drawing.Point(400, 143);
			this.textPredeterm.Name = "textPredeterm";
			this.textPredeterm.Size = new System.Drawing.Size(179, 23);
			this.textPredeterm.TabIndex = 1;
			// 
			// textDateSentOrig
			// 
			this.textDateSentOrig.AutoSize = false;
			this.textDateSentOrig.Location = new System.Drawing.Point(116, 89);
			this.textDateSentOrig.Name = "textDateSentOrig";
			this.textDateSentOrig.ReadOnly = true;
			this.textDateSentOrig.Size = new System.Drawing.Size(88, 23);
			this.textDateSentOrig.TabIndex = 6;
			// 
			// textDateRec
			// 
			this.textDateRec.AutoSize = false;
			this.textDateRec.Location = new System.Drawing.Point(116, 143);
			this.textDateRec.Name = "textDateRec";
			this.textDateRec.Size = new System.Drawing.Size(88, 23);
			this.textDateRec.TabIndex = 7;
			// 
			// butPreview
			// 
			this.butPreview.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butPreview.Image = OpenPmsDental.UI.IconLibrary.GetBitmap(OpenPmsDental.UI.EnumIcons.Preview,17,16);
			this.butPreview.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butPreview.Location = new System.Drawing.Point(210, 978);
			this.butPreview.Name = "butPreview";
			this.butPreview.Size = new System.Drawing.Size(92, 24);
			this.butPreview.TabIndex = 115;
			this.butPreview.Text = "P&review";
			this.butPreview.Click += new System.EventHandler(this.butPreview_Click);
			// 
			// butPrint
			// 
			this.butPrint.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butPrint.Image = OpenPmsDental.UI.IconLibrary.GetBitmap(OpenPmsDental.UI.EnumIcons.Print,16,16);
			this.butPrint.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butPrint.Location = new System.Drawing.Point(308, 978);
			this.butPrint.Name = "butPrint";
			this.butPrint.Size = new System.Drawing.Size(86, 24);
			this.butPrint.TabIndex = 114;
			this.butPrint.Text = "&Print";
			this.butPrint.Click += new System.EventHandler(this.ButPrint_Click);
			// 
			// butRecalc
			// 
			this.butRecalc.Location = new System.Drawing.Point(893, 444);
			this.butRecalc.Name = "butRecalc";
			this.butRecalc.Size = new System.Drawing.Size(148, 23);
			this.butRecalc.TabIndex = 112;
			this.butRecalc.Text = "Recalculate &Estimates";
			this.butRecalc.Click += new System.EventHandler(this.butRecalc_Click);
			// 
			// butDelete
			// 
			this.butDelete.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.butDelete.Icon = OpenPmsDental.UI.EnumIcons.DeleteX;
			this.butDelete.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
			this.butDelete.Location = new System.Drawing.Point(8, 978);
			this.butDelete.Name = "butDelete";
			this.butDelete.Size = new System.Drawing.Size(91, 24);
			this.butDelete.TabIndex = 106;
			this.butDelete.Text = "&Delete";
			this.butDelete.Click += new System.EventHandler(this.butDelete_Click);
			// 
			// butSave
			// 
			this.butSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.butSave.Location = new System.Drawing.Point(1085, 978);
			this.butSave.Name = "butSave";
			this.butSave.Size = new System.Drawing.Size(75, 24);
			this.butSave.TabIndex = 14;
			this.butSave.Text = "&Save";
			this.butSave.Click += new System.EventHandler(this.butSave_Click);
			// 
			// groupBox3
			// 
			this.groupBox3.Controls.Add(this.butOtherNone);
			this.groupBox3.Controls.Add(this.butOtherCovChange);
			this.groupBox3.Controls.Add(this.comboPatRelat2);
			this.groupBox3.Controls.Add(this.label10);
			this.groupBox3.Controls.Add(this.textPlan2);
			this.groupBox3.Location = new System.Drawing.Point(595, 97);
			this.groupBox3.Name = "groupBox3";
			this.groupBox3.Size = new System.Drawing.Size(289, 81);
			this.groupBox3.TabIndex = 111;
			this.groupBox3.Text = "Other Coverage";
			// 
			// butOtherNone
			// 
			this.butOtherNone.Location = new System.Drawing.Point(216, 23);
			this.butOtherNone.Name = "butOtherNone";
			this.butOtherNone.Size = new System.Drawing.Size(65, 23);
			this.butOtherNone.TabIndex = 5;
			this.butOtherNone.Text = "None";
			this.butOtherNone.Click += new System.EventHandler(this.butOtherNone_Click);
			// 
			// butOtherCovChange
			// 
			this.butOtherCovChange.Location = new System.Drawing.Point(145, 23);
			this.butOtherCovChange.Name = "butOtherCovChange";
			this.butOtherCovChange.Size = new System.Drawing.Size(65, 23);
			this.butOtherCovChange.TabIndex = 4;
			this.butOtherCovChange.Text = "Change";
			this.butOtherCovChange.Click += new System.EventHandler(this.butOtherCovChange_Click);
			// 
			// comboPatRelat2
			// 
			this.comboPatRelat2.Location = new System.Drawing.Point(90, 50);
			this.comboPatRelat2.Name = "comboPatRelat2";
			this.comboPatRelat2.Size = new System.Drawing.Size(191, 23);
			this.comboPatRelat2.TabIndex = 3;
			// 
			// label10
			// 
			this.label10.Location = new System.Drawing.Point(8, 50);
			this.label10.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.label10.Name = "label10";
			this.label10.Size = new System.Drawing.Size(76, 23);
			this.label10.TabIndex = 2;
			this.label10.Text = "Relationship";
			// 
			// textPlan2
			// 
			this.textPlan2.Location = new System.Drawing.Point(8, 23);
			this.textPlan2.Name = "textPlan2";
			this.textPlan2.ReadOnly = true;
			this.textPlan2.Size = new System.Drawing.Size(131, 23);
			this.textPlan2.TabIndex = 1;
			// 
			// groupBox2
			// 
			this.groupBox2.Controls.Add(this.comboPatRelat);
			this.groupBox2.Controls.Add(this.label5);
			this.groupBox2.Controls.Add(this.textPlan);
			this.groupBox2.Location = new System.Drawing.Point(595, 8);
			this.groupBox2.Name = "groupBox2";
			this.groupBox2.Size = new System.Drawing.Size(289, 81);
			this.groupBox2.TabIndex = 110;
			this.groupBox2.Text = "Insurance Plan";
			// 
			// comboPatRelat
			// 
			this.comboPatRelat.Location = new System.Drawing.Point(90, 50);
			this.comboPatRelat.Name = "comboPatRelat";
			this.comboPatRelat.Size = new System.Drawing.Size(191, 23);
			this.comboPatRelat.TabIndex = 3;
			// 
			// label5
			// 
			this.label5.Location = new System.Drawing.Point(8, 50);
			this.label5.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			this.label5.Name = "label5";
			this.label5.Size = new System.Drawing.Size(76, 23);
			this.label5.TabIndex = 2;
			this.label5.Text = "Relationship";
			// 
			// textPlan
			// 
			this.textPlan.Location = new System.Drawing.Point(8, 23);
			this.textPlan.Name = "textPlan";
			this.textPlan.ReadOnly = true;
			this.textPlan.Size = new System.Drawing.Size(273, 23);
			this.textPlan.TabIndex = 1;
			// 
			// label9
			// 
			this.label9.Location = new System.Drawing.Point(38, 35);
			this.label9.Name = "label9";
			this.label9.Size = new System.Drawing.Size(72, 23);
			this.label9.TabIndex = 109;
			this.label9.Text = "Claim Type";
			this.label9.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label2
			// 
			this.label2.Location = new System.Drawing.Point(30, 8);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(80, 23);
			this.label2.TabIndex = 104;
			this.label2.Text = "Claim Status";
			this.label2.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// comboProvTreat
			// 
			this.comboProvTreat.Location = new System.Drawing.Point(400, 116);
			this.comboProvTreat.Name = "comboProvTreat";
			this.comboProvTreat.Size = new System.Drawing.Size(150, 23);
			this.comboProvTreat.TabIndex = 99;
			// 
			// comboProvBill
			// 
			this.comboProvBill.Location = new System.Drawing.Point(400, 89);
			this.comboProvBill.Name = "comboProvBill";
			this.comboProvBill.Size = new System.Drawing.Size(150, 23);
			this.comboProvBill.TabIndex = 97;
			// 
			// label21
			// 
			this.label21.Location = new System.Drawing.Point(290, 116);
			this.label21.Name = "label21";
			this.label21.Size = new System.Drawing.Size(104, 23);
			this.label21.TabIndex = 93;
			this.label21.Text = "Treating Provider";
			this.label21.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelPredeterm
			// 
			this.labelPredeterm.Location = new System.Drawing.Point(282, 143);
			this.labelPredeterm.Name = "labelPredeterm";
			this.labelPredeterm.Size = new System.Drawing.Size(112, 23);
			this.labelPredeterm.TabIndex = 11;
			this.labelPredeterm.Text = "Predeterm Benefits";
			this.labelPredeterm.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// labelDateService
			// 
			this.labelDateService.Location = new System.Drawing.Point(18, 62);
			this.labelDateService.Name = "labelDateService";
			this.labelDateService.Size = new System.Drawing.Size(92, 23);
			this.labelDateService.TabIndex = 8;
			this.labelDateService.Text = "Date of Service";
			this.labelDateService.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label3
			// 
			this.label3.Location = new System.Drawing.Point(302, 89);
			this.label3.Name = "label3";
			this.label3.Size = new System.Drawing.Size(92, 23);
			this.label3.TabIndex = 2;
			this.label3.Text = "Billing Provider";
			this.label3.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label1
			// 
			this.label1.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.label1.Location = new System.Drawing.Point(392, 444);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(44, 23);
			this.label1.TabIndex = 50;
			this.label1.Text = "Totals";
			this.label1.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label6
			// 
			this.label6.Location = new System.Drawing.Point(22, 143);
			this.label6.Name = "label6";
			this.label6.Size = new System.Drawing.Size(88, 23);
			this.label6.TabIndex = 5;
			this.label6.Text = "Date Received";
			this.label6.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// label8
			// 
			this.label8.Location = new System.Drawing.Point(22, 89);
			this.label8.Name = "label8";
			this.label8.Size = new System.Drawing.Size(88, 23);
			this.label8.TabIndex = 7;
			this.label8.Text = "Date Orig Sent";
			this.label8.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
			// 
			// _recalcErrorProvider
			// 
			this._recalcErrorProvider.ContainerControl = this;
			// 
			// comboClaimStatus
			// 
			this.comboClaimStatus.Location = new System.Drawing.Point(116, 8);
			this.comboClaimStatus.Name = "comboClaimStatus";
			this.comboClaimStatus.Size = new System.Drawing.Size(150, 23);
			this.comboClaimStatus.TabIndex = 267;
			this.comboClaimStatus.SelectionChangeCommitted += new System.EventHandler(this.comboClaimStatus_SelectionChangeCommitted);
			// 
			// textPatResp
			// 
			this.textPatResp.AutoSize = false;
			this.textPatResp.Location = new System.Drawing.Point(814, 444);
			this.textPatResp.MaxVal = 100000000D;
			this.textPatResp.MinVal = -100000000D;
			this.textPatResp.Name = "textPatResp";
			this.textPatResp.ReadOnly = true;
			this.textPatResp.Size = new System.Drawing.Size(63, 23);
			this.textPatResp.TabIndex = 268;
			this.textPatResp.TabStop = false;
			this.textPatResp.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
			// 
			// groupBoxPendingPayment
			// 
			this.groupBoxPendingPayment.Controls.Add(this.butInsuranceOverpaid);
			this.groupBoxPendingPayment.Controls.Add(this.butInsuranceUnderpaid);
			this.groupBoxPendingPayment.Location = new System.Drawing.Point(1030, 151);
			this.groupBoxPendingPayment.Name = "groupBoxPendingPayment";
			this.groupBoxPendingPayment.Size = new System.Drawing.Size(130, 81);
			this.groupBoxPendingPayment.TabIndex = 133;
			this.groupBoxPendingPayment.Text = "Pending Payment";
			// 
			// butInsuranceOverpaid
			// 
			this.butInsuranceOverpaid.Location = new System.Drawing.Point(8, 23);
			this.butInsuranceOverpaid.Name = "butInsuranceOverpaid";
			this.butInsuranceOverpaid.Size = new System.Drawing.Size(114, 23);
			this.butInsuranceOverpaid.TabIndex = 100;
			this.butInsuranceOverpaid.Text = "&Ins Overpaid";
			this.butInsuranceOverpaid.Click += new System.EventHandler(this.butInsuranceOverpaid_Click);
			// 
			// butInsuranceUnderpaid
			// 
			this.butInsuranceUnderpaid.Location = new System.Drawing.Point(8, 50);
			this.butInsuranceUnderpaid.Name = "butInsuranceUnderpaid";
			this.butInsuranceUnderpaid.Size = new System.Drawing.Size(114, 23);
			this.butInsuranceUnderpaid.TabIndex = 101;
			this.butInsuranceUnderpaid.Text = "&Ins Underpaid";
			this.butInsuranceUnderpaid.Click += new System.EventHandler(this.butInsuranceUnderpaid_Click);
			// 
			// FormClaimEdit
			// 
			this.AutoScroll = true;
			this.ClientSize = new System.Drawing.Size(1168, 1010);
			this.Controls.Add(this.groupBoxPendingPayment);
			this.Controls.Add(this.textPatResp);
			this.Controls.Add(this.comboClaimStatus);
			this.Controls.Add(this.butViewEob);
			this.Controls.Add(this.groupFinalizePayment);
			this.Controls.Add(this.tabControlMain);
			this.Controls.Add(this.butViewEra);
			this.Controls.Add(this.butPickProvTreat);
			this.Controls.Add(this.butPickProvBill);
			this.Controls.Add(this.butResend);
			this.Controls.Add(this.labelDelivery);
			this.Controls.Add(this.labelDeliveryState);
			this.Controls.Add(this.butClaimsToSend);
			this.Controls.Add(this.butSendAgain);
			this.Controls.Add(this.butSendNow);
			this.Controls.Add(this.textDateSent);
			this.Controls.Add(this.labelDateSent);
			this.Controls.Add(this.comboClaimForm);
			this.Controls.Add(this.label87);
			this.Controls.Add(this.comboMedType);
			this.Controls.Add(this.label86);
			this.Controls.Add(this.comboClaimType);
			this.Controls.Add(this.butHistory);
			this.Controls.Add(this.textReasonUnder);
			this.Controls.Add(this.label4);
			this.Controls.Add(this.gridPay);
			this.Controls.Add(this.groupEnterPayment);
			this.Controls.Add(this.label20);
			this.Controls.Add(this.butSend);
			this.Controls.Add(this.gridProc);
			this.Controls.Add(this.butSplit);
			this.Controls.Add(this.butLabel);
			this.Controls.Add(this.comboClinic);
			this.Controls.Add(this.textDateService);
			this.Controls.Add(this.textWriteOff);
			this.Controls.Add(this.textInsPayEst);
			this.Controls.Add(this.textInsPayAmt);
			this.Controls.Add(this.textClaimFee);
			this.Controls.Add(this.textAllowedTotal);
			this.Controls.Add(this.textDedApplied);
			this.Controls.Add(this.textPredeterm);
			this.Controls.Add(this.textDateSentOrig);
			this.Controls.Add(this.textDateRec);
			this.Controls.Add(this.butPreview);
			this.Controls.Add(this.butPrint);
			this.Controls.Add(this.butRecalc);
			this.Controls.Add(this.butDelete);
			this.Controls.Add(this.butSave);
			this.Controls.Add(this.groupBox3);
			this.Controls.Add(this.groupBox2);
			this.Controls.Add(this.label9);
			this.Controls.Add(this.label2);
			this.Controls.Add(this.comboProvTreat);
			this.Controls.Add(this.comboProvBill);
			this.Controls.Add(this.label21);
			this.Controls.Add(this.labelPredeterm);
			this.Controls.Add(this.labelDateService);
			this.Controls.Add(this.label3);
			this.Controls.Add(this.label1);
			this.Controls.Add(this.label6);
			this.Controls.Add(this.label8);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.Name = "FormClaimEdit";
			this.ShowInTaskbar = false;
			this.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
			this.Text = "Edit Claim";
			this.Closing += new System.ComponentModel.CancelEventHandler(this.FormClaimEdit_FormClosing);
			this.Load += new System.EventHandler(this.FormClaimEdit_Load);
			this.Shown += new System.EventHandler(this.FormClaimEdit_Shown);
			this.LocationChanged += new System.EventHandler(this.FormClaimEdit_LocationChanged);
			this.Paint += new System.Windows.Forms.PaintEventHandler(this.FormClaimEdit_Paint);
			this.groupFinalizePayment.ResumeLayout(false);
			this.tabControlMain.ResumeLayout(false);
			this.tabGeneral.ResumeLayout(false);
			this.panel2.ResumeLayout(false);
			this.groupProsth.ResumeLayout(false);
			this.groupProsth.PerformLayout();
			this.groupReferral.ResumeLayout(false);
			this.groupReferral.PerformLayout();
			this.groupAccident.ResumeLayout(false);
			this.groupAccident.PerformLayout();
			this.groupOrtho.ResumeLayout(false);
			this.groupOrtho.PerformLayout();
			this.tabAttachments.ResumeLayout(false);
			this.panel1.ResumeLayout(false);
			this.tabControlAttach.ResumeLayout(false);
			this.tabDXC.ResumeLayout(false);
			this.tabNEA.ResumeLayout(false);
			this.groupAttachments.ResumeLayout(false);
			this.groupAttachments.PerformLayout();
			this.groupAttachedImages.ResumeLayout(false);
			this.tabEDS.ResumeLayout(false);
			this.tabEDS.PerformLayout();
			this.tabCanadianAttachments.ResumeLayout(false);
			this.groupCanadianAttachedImages.ResumeLayout(false);
			this.tabMisc.ResumeLayout(false);
			this.panel3.ResumeLayout(false);
			this.panel3.PerformLayout();
			this.tabUB04.ResumeLayout(false);
			this.panel4.ResumeLayout(false);
			this.groupBox4.ResumeLayout(false);
			this.groupBox4.PerformLayout();
			this.groupDateOtherCondOrTreatment.ResumeLayout(false);
			this.groupDateOtherCondOrTreatment.PerformLayout();
			this.groupUb04.ResumeLayout(false);
			this.groupUb04.PerformLayout();
			this.groupValueCodes.ResumeLayout(false);
			this.groupValueCodes.PerformLayout();
			this.groupBox1.ResumeLayout(false);
			this.groupBox1.PerformLayout();
			this.groupDateIllnessInjuryPreg.ResumeLayout(false);
			this.groupDateIllnessInjuryPreg.PerformLayout();
			this.tabCanadian.ResumeLayout(false);
			this.panel5.ResumeLayout(false);
			this.panel5.PerformLayout();
			this.groupBox9.ResumeLayout(false);
			this.groupBox9.PerformLayout();
			this.groupCanadaOrthoPredeterm.ResumeLayout(false);
			this.groupCanadaOrthoPredeterm.PerformLayout();
			this.groupBox8.ResumeLayout(false);
			this.groupMaxPros.ResumeLayout(false);
			this.groupMaxPros.PerformLayout();
			this.groupMandPros.ResumeLayout(false);
			this.groupMandPros.PerformLayout();
			this.tabHistory.ResumeLayout(false);
			this.groupEnterPayment.ResumeLayout(false);
			this.groupBox3.ResumeLayout(false);
			this.groupBox3.PerformLayout();
			this.groupBox2.ResumeLayout(false);
			this.groupBox2.PerformLayout();
			((System.ComponentModel.ISupportInitialize)(this._recalcErrorProvider)).EndInit();
			this.groupBoxPendingPayment.ResumeLayout(false);
			this.ResumeLayout(false);
			this.PerformLayout();

		}
		#endregion
		
		private System.Windows.Forms.Label label1;
		private System.Windows.Forms.Label label2;
		private System.Windows.Forms.Label label3;
		private System.Windows.Forms.Label label5;
		private System.Windows.Forms.Label label6;
		private System.Windows.Forms.Label labelBillType;
		private System.Windows.Forms.Label label8;
		private System.Windows.Forms.Label label9;
		private System.Windows.Forms.Label label10;
		private System.Windows.Forms.Label labelVC39a;
		private System.Windows.Forms.Label labelVC39b;
		private System.Windows.Forms.Label labelVC39c;
		private System.Windows.Forms.Label labelVC39d;
		private System.Windows.Forms.Label labelVC39Code;
		private System.Windows.Forms.Label label16;
		private System.Windows.Forms.Label labelVC40Amt;
		private System.Windows.Forms.Label label18;
		private System.Windows.Forms.Label labelVC40Code;
		private System.Windows.Forms.Label label20;
		private System.Windows.Forms.Label label21;
		private System.Windows.Forms.Label labelVC39Amt;
		private System.Windows.Forms.Label labelVC40d;
		private System.Windows.Forms.Label labelVC40c;
		private System.Windows.Forms.Label labelVC39;
		private System.Windows.Forms.Label labelVC40;
		private System.Windows.Forms.Label labelVC41;
		private System.Windows.Forms.Label labelVC40b;
		private System.Windows.Forms.Label labelVC40a;
		private System.Windows.Forms.Label label30;
		private System.Windows.Forms.Label label31;
		private System.Windows.Forms.Label label32;
		private System.Windows.Forms.Label label33;
		private System.Windows.Forms.Label label34;
		private System.Windows.Forms.Label label35;
		private System.Windows.Forms.Label labelVC41Amt;
		private System.Windows.Forms.Label labelVC41Code;
		private System.Windows.Forms.Label labelVC41d;
		private System.Windows.Forms.Label labelVC41c;
		private System.Windows.Forms.Label labelVC41b;
		private System.Windows.Forms.Label labelVC41a;
		private System.Windows.Forms.Label label43;
		private System.Windows.Forms.Label label44;
		private System.Windows.Forms.Label label45;
		private System.Windows.Forms.Label label46;
		private System.Windows.Forms.Label label4;
		private System.Windows.Forms.Label label42;
		private System.Windows.Forms.Label label47;
		private System.Windows.Forms.Label label48;
		private System.Windows.Forms.Label label49;
		private System.Windows.Forms.Label labelCode10;
		private System.Windows.Forms.Label labelCode9;
		private System.Windows.Forms.Label labelCode8;
		private System.Windows.Forms.Label labelCode7;
		private System.Windows.Forms.Label labelCode6;
		private System.Windows.Forms.Label labelCode5;
		private System.Windows.Forms.Label labelCode4;
		private System.Windows.Forms.Label labelCode3;
		private System.Windows.Forms.Label labelCode2;
		private System.Windows.Forms.Label labelCode1;
		private System.Windows.Forms.Label labelCode0;
		private System.Windows.Forms.Label labelAttachedImagesWillNotBeSent;
		private System.Windows.Forms.Label label63;
		private System.Windows.Forms.Label label64;
		private System.Windows.Forms.Label label65;
		private System.Windows.Forms.Label label66;
		private System.Windows.Forms.Label label67;
		private System.Windows.Forms.Label label68;
		private System.Windows.Forms.Label label69;
		private System.Windows.Forms.Label label70;
		private System.Windows.Forms.Label label71;
		private System.Windows.Forms.Label label72;
		private System.Windows.Forms.Label label73;
		private System.Windows.Forms.Label labelShareOfCost;
		private System.Windows.Forms.Label label76;
		private System.Windows.Forms.Label label77;
		private System.Windows.Forms.Label label78;
		private System.Windows.Forms.Label label79;
		private System.Windows.Forms.Label label80;
		private System.Windows.Forms.Label label81;
		private System.Windows.Forms.Label label82;
		private System.Windows.Forms.Label labelAdmissionType;
		private System.Windows.Forms.Label labelAdmissionSource;
		private System.Windows.Forms.Label labelPatientStatus;
		private System.Windows.Forms.Label label86;
		private System.Windows.Forms.Label label87;
		private System.Windows.Forms.Label labelClaimIdentifierDentiCal;
		private System.Windows.Forms.Label labelCorrectionType;
		private System.Windows.Forms.Label labelClaimIdentifier;
		private System.Windows.Forms.Label labelOrigRefNum;
		private System.Windows.Forms.Label labelOrigRefNumDentiCal;
		private System.Windows.Forms.Label labelPriorAuthDentiCal;
		private System.Windows.Forms.Label label96;
		private OpenPmsDental.UI.GroupBox groupBox1;
		private OpenPmsDental.UI.GroupBox groupBox2;
		private OpenPmsDental.UI.GroupBox groupBox3;
		private OpenPmsDental.UI.GroupBox groupBox4;
		private OpenPmsDental.UI.GroupBox groupBox8;
		private OpenPmsDental.UI.GroupBox groupBox9;
		private System.Windows.Forms.Label labelNote;
		private OpenPmsDental.UI.GroupBox groupProsth;
		private System.Windows.Forms.Label labelMissingTeeth;
		private System.Windows.Forms.TextBox textPredeterm;
		private OpenPmsDental.ValidDate textDateRec;
		private OpenPmsDental.ValidDate textDateSentOrig;
		private OpenPmsDental.UI.Button butSave;
		private System.Windows.Forms.RadioButton radioProsthN;
		private System.Windows.Forms.RadioButton radioProsthR;
		private System.Windows.Forms.RadioButton radioProsthI;
		private System.Windows.Forms.TextBox textPlan;
		private System.Windows.Forms.TextBox textClaimFee;
		private OpenPmsDental.ValidDouble textDedApplied;
		private OpenPmsDental.ValidDouble textInsPayAmt;
		private OpenPmsDental.ValidDate textPriorDate;
		private OpenPmsDental.UI.GroupBox groupOrtho;
		private System.Windows.Forms.Label labelOrthoRemainM;
		private OpenPmsDental.UI.CheckBox checkIsOrtho;
		private OpenPmsDental.ValidNum textOrthoRemainM;
		private OpenPmsDental.ValidDate textOrthoDate;
		private System.Windows.Forms.Label labelOrthoDate;
		private System.Windows.Forms.Label labelPredeterm;
		private System.Windows.Forms.Label labelDateService;
		private UI.ComboBox comboProvBill;
		private UI.ComboBox comboProvTreat;
		private OpenPmsDental.UI.Button butDelete;
		private OpenPmsDental.UI.ComboBox comboPatRelat;
		private OpenPmsDental.UI.ComboBox comboPatRelat2;
		private System.Windows.Forms.TextBox textPlan2;
		private OpenPmsDental.UI.Button butRecalc;
		private System.Windows.Forms.TextBox textInsPayEst;
		private OpenPmsDental.ValidDouble textWriteOff;
		private OpenPmsDental.UI.Button butPreview;
		private OpenPmsDental.UI.Button butPrint;
		private OpenPmsDental.UI.Button butOtherNone;
		private OpenPmsDental.UI.Button butOtherCovChange;
		private OpenPmsDental.ODtextBox textNote;
		private UI.ComboBoxClinicPicker comboClinic;
		private OpenPmsDental.UI.Button butLabel;
		private OpenPmsDental.UI.Button butSplit;
		private OpenPmsDental.UI.Button butSend;
		private OpenPmsDental.UI.Button butHistory;
		private OpenPmsDental.ValidDate textDateService;
		private UI.Button butExport;
		private UI.Button butAttachAdd;
		private UI.Button butAttachPrimaryEob;
		private UI.Button butAttachPerio;
		private OpenPmsDental.UI.Button butPaySupp;
		private OpenPmsDental.UI.Button butPayTotal;
		private OpenPmsDental.UI.Button butPayProc;
		private UI.Button butSavePayment;
		private UI.Button butUndoPayment;
		private UI.Button butWriteOffUnpaid;
		private UI.Button butDeductiblePayment;
		private ValidDouble textAllowedTotal;
		private OpenPmsDental.UI.Button butReferralSelect;
		private OpenPmsDental.UI.Button butReferralNone;
		private OpenPmsDental.UI.Button butReferralEdit;
		private OpenPmsDental.UI.Button butMissingTeethHelp;
		private UI.Button butBatch;
		private UI.Button butReverse;
		private UI.Button butViewEra;
		private UI.Button butResend;
		private System.Windows.Forms.Label labelDelivery;
		private System.Windows.Forms.Label labelDeliveryState;
		private UI.Button butClaimsToSend;
		private UI.Button butSendAgain;
		private UI.Button butSendNow;
		private UI.Button butPickProvBill;
		private UI.Button butPickProvTreat;
		private UI.Button butPickOrderProvReferral;
		private UI.Button butNoneOrderProv;
		private UI.Button butPickOrderProvInternal;
		private UI.Button butAdd;
		private OpenPmsDental.UI.CheckBox checkImages;
		private OpenPmsDental.UI.CheckBox checkXrays;
		private OpenPmsDental.UI.CheckBox checkModels;
		private OpenPmsDental.UI.CheckBox checkCorrespondence;
		private OpenPmsDental.UI.CheckBox checkEmail;
		private OpenPmsDental.UI.ComboBox comboReferralReason;
		private System.Windows.Forms.TextBox textReferralProvider;
		private OpenPmsDental.UI.ComboBox comboMaxProsth;
		private OpenPmsDental.UI.GroupBox groupMandPros;
		private System.Windows.Forms.ComboBox comboMandProsth;
		private ValidDate textDateInitialLower;
		private OpenPmsDental.UI.ComboBox comboMandProsthMaterial;
		private ValidDate textCanadianAccidentDate;
		private OpenPmsDental.UI.GroupBox groupAccident;
		private OpenPmsDental.UI.CheckBox checkCanadianIsOrtho;
		private System.Windows.Forms.TextBox textMissingTeeth;
		private System.Windows.Forms.Label labelCanadaMissingTeeth;
		private System.Windows.Forms.Label labelExtractedTeeth;
		private OpenPmsDental.UI.ListBox listExtractedTeeth;
		private OpenPmsDental.UI.GroupBox groupValueCodes;
		private System.Windows.Forms.TextBox textVC39dAmt;
		private System.Windows.Forms.TextBox textVC39cAmt;
		private System.Windows.Forms.TextBox textVC39bAmt;
		private System.Windows.Forms.TextBox textVC39aAmt;
		private System.Windows.Forms.TextBox textVC39dCode;
		private System.Windows.Forms.TextBox textVC39cCode;
		private System.Windows.Forms.TextBox textVC39bCode;
		private System.Windows.Forms.TextBox textVC39aCode;
		private System.Windows.Forms.TextBox textVC40dAmt;
		private System.Windows.Forms.TextBox textVC40cAmt;
		private System.Windows.Forms.TextBox textVC40bAmt;
		private System.Windows.Forms.TextBox textVC40aAmt;
		private System.Windows.Forms.TextBox textVC40dCode;
		private System.Windows.Forms.TextBox textVC40cCode;
		private System.Windows.Forms.TextBox textVC40bCode;
		private System.Windows.Forms.TextBox textVC40aCode;
		private System.Windows.Forms.TextBox textVC41dAmt;
		private System.Windows.Forms.TextBox textVC41cAmt;
		private System.Windows.Forms.TextBox textVC41bAmt;
		private System.Windows.Forms.TextBox textVC41aAmt;
		private System.Windows.Forms.TextBox textVC41dCode;
		private System.Windows.Forms.TextBox textVC41cCode;
		private System.Windows.Forms.TextBox textVC41bCode;
		private System.Windows.Forms.TextBox textVC41aCode;
		private System.Windows.Forms.TextBox textReasonUnder;
		private OpenPmsDental.UI.ComboBox comboAccident;
		private System.Windows.Forms.Label labelAccidentST;
		private OpenPmsDental.UI.ComboBox comboEmployRelated;
		private System.Windows.Forms.TextBox textAccidentST;
		private OpenPmsDental.UI.ComboBox comboPlaceService;
		private ValidDate textAccidentDate;
		private System.Windows.Forms.TextBox textRefProv;
		private System.Windows.Forms.TextBox textRefNum;
		private System.Windows.Forms.TextBox textCode10;
		private System.Windows.Forms.TextBox textCode9;
		private System.Windows.Forms.TextBox textCode8;
		private System.Windows.Forms.TextBox textCode7;
		private System.Windows.Forms.TextBox textCode6;
		private System.Windows.Forms.TextBox textCode5;
		private System.Windows.Forms.TextBox textCode4;
		private System.Windows.Forms.TextBox textCode3;
		private System.Windows.Forms.TextBox textCode2;
		private System.Windows.Forms.TextBox textCode1;
		private System.Windows.Forms.TextBox textCode0;
		private OpenPmsDental.UI.GroupBox groupMaxPros;
		private ValidDate textDateInitialUpper;
		private OpenPmsDental.UI.ComboBox comboMaxProsthMaterial;
		private OpenPmsDental.UI.GroupBox groupCanadaOrthoPredeterm;
		private ValidDate textDateCanadaEstTreatStartDate;
		private System.Windows.Forms.TextBox textCanadaTransRefNum;
		private System.Windows.Forms.TextBox textCanadaInitialPayment;
		private System.Windows.Forms.TextBox textCanadaTreatDuration;
		private System.Windows.Forms.TextBox textCanadaNumPaymentsAnticipated;
		private System.Windows.Forms.TextBox textCanadaAnticipatedPayAmount;
		private System.Windows.Forms.TextBox textCanadaExpectedPayCycle;
		private OpenPmsDental.UI.ComboBox comboClaimType;
		private System.Windows.Forms.TextBox textPriorAuth;
		private System.Windows.Forms.Label labelPriorAuth;
		private OpenPmsDental.UI.ComboBox comboSpecialProgram;
		private System.Windows.Forms.Label labelSpecialProgram;
		private System.Windows.Forms.TextBox textBillType;
		private System.Windows.Forms.TextBox textPatientStatus;
		private System.Windows.Forms.TextBox textAdmissionSource;
		private System.Windows.Forms.TextBox textAdmissionType;
		private OpenPmsDental.UI.ComboBox comboMedType;
		private OpenPmsDental.UI.ComboBox comboClaimForm;
		private System.Windows.Forms.Label labelBatch;
		private ValidDate textDateSent;
		private System.Windows.Forms.Label labelDateSent;
		private System.Windows.Forms.TextBox textOrigRefNum;
		private System.Windows.Forms.TextBox textClaimIdentifier;
		private OpenPmsDental.UI.ComboBox comboCorrectionType;
		private OpenPmsDental.UI.GroupBox groupAttachments;
		private System.Windows.Forms.TextBox textAttachID;
		private System.Windows.Forms.RadioButton radioAttachElect;
		private System.Windows.Forms.RadioButton radioAttachMail;
		private OpenPmsDental.UI.CheckBox checkAttachMisc;
		private OpenPmsDental.UI.CheckBox checkAttachPerio;
		private OpenPmsDental.UI.CheckBox checkAttachNarrative;
		private OpenPmsDental.UI.CheckBox checkAttachEoB;
		private ValidNum textAttachModels;
		private System.Windows.Forms.Label labelOralImages;
		private ValidNum textAttachImages;
		private System.Windows.Forms.Label labelRadiographs;
		private ValidNum textRadiographs;
		private ValidDouble textShareOfCost;
		private OpenPmsDental.UI.GroupBox groupEnterPayment;
		private OpenPmsDental.UI.GroupBox groupReferral;
		private OpenPmsDental.UI.GroupBox groupUb04;
		private OpenPmsDental.UI.GroupBox groupAttachedImages;
		private OpenPmsDental.UI.ListBox listAttachments;
		private OpenPmsDental.UI.TabControl tabControlMain;
		private OpenPmsDental.UI.TabPage tabUB04;
		private OpenPmsDental.UI.TabPage tabGeneral;
		private OpenPmsDental.UI.TabPage tabCanadian;
		private OpenPmsDental.UI.TabPage tabCanadianAttachments;
		private ValidNum textOrthoTotalM;
		private OpenPmsDental.UI.TabPage tabHistory;
		private OpenPmsDental.UI.TabPage tabAttachments;
		private OpenPmsDental.UI.TabPage tabMisc;
		private System.Windows.Forms.TextBox textOrderingProviderOverride;
		private UI.GridOD gridPay;
		private System.Windows.Forms.ContextMenuStrip contextMenuAttachments;
		private System.Windows.Forms.ToolStripMenuItem menuItemOpen;
		private System.Windows.Forms.ToolStripMenuItem menuItemRename;
		private System.Windows.Forms.ToolStripMenuItem menuItemRemove;
		private UI.GridOD gridStatusHistory;
		private UI.GridOD gridProc;
		private System.Windows.Forms.ContextMenuStrip contextAdjust;
		private System.Windows.Forms.ToolStripMenuItem menuItemAddAdj;
		private System.Windows.Forms.TextBox textClaimIdOriginal;
		private System.Windows.Forms.Label labelClaimIdOriginal;
		private OpenPmsDental.UI.GroupBox groupFinalizePayment;
		private UI.Button butThisClaimOnly;
		private UI.Button butViewEob;
		private OpenPmsDental.UI.TabControl tabControlAttach;
		private OpenPmsDental.UI.TabPage tabNEA;
		private OpenPmsDental.UI.TabPage tabDXC;
		private System.Windows.Forms.ErrorProvider _recalcErrorProvider;
		private OpenPmsDental.UI.GroupBox groupDateOtherCondOrTreatment;
		private ValidDate textDateOther;
		private System.Windows.Forms.Label labelDateOtherQualifier;
		private System.Windows.Forms.Label labelDateOther;
		private UI.ComboBox comboDateOtherQualifier;
		private System.Windows.Forms.Label labelDateIllnessQualifier;
		private UI.ComboBox comboDateIllnessQualifier;
		private ValidDate textDateIllness;
		private System.Windows.Forms.Label labelDateIllness;
		private OpenPmsDental.UI.GroupBox groupDateIllnessInjuryPreg;
		private OpenPmsDental.UI.CheckBox checkIsOutsideLab;
		private OpenPmsDental.UI.ComboBox comboClaimStatus;
		private ValidDouble textPatResp;
		private System.Windows.Forms.Label labelHistoryNone;
		private UI.Button butSendCanadaAttachments;
		private UI.GroupBox groupCanadianAttachedImages;
		private UI.Button butCanadianExport;
		private UI.Button butCanadianAttachAdd;
		private UI.Button butCanadianAttachPerio;
		private UI.ListBox listCanadianAttachments;
		private System.Windows.Forms.Panel panel2;
		private System.Windows.Forms.Panel panel1;
		private System.Windows.Forms.Panel panel3;
		private System.Windows.Forms.Panel panel4;
		private System.Windows.Forms.Panel panel5;
		private UI.GroupBox groupBoxPendingPayment;
		private UI.Button butInsuranceOverpaid;
		private UI.Button butInsuranceUnderpaid;
		private UI.TabPage tabEDS;
		private UI.Button butEDSClaimAttachment;
		private ODtextBox textEDSAttachmentID;
		private System.Windows.Forms.Label label7;
		private UI.GridOD gridEDSSent;
		private System.Windows.Forms.Label labelWorkflowMsg;
		private System.Windows.Forms.Label labelDxcAttachmentState;
		private System.Windows.Forms.Label labelEdsValidationState;
	}
}
