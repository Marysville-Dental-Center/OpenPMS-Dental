using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlManageGeneral:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlManageGeneral() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
			//B-ERA (25.2): explain the GROUP-CODE syntax of the CARC list. Disposed with the control's components.
			components=components??new Container();
			ToolTip toolTipEraCarcs=new ToolTip(components);
			toolTipEraCarcs.AutoPopDelay=20000;
			toolTipEraCarcs.SetToolTip(textEraNoAutoProcessCarcCodes,EraCarcRules.GetSyntaxHelp());
			textEraNoAutoProcessCarcCodes.TextChanged+=textEraNoAutoProcessCarcCodes_TextChanged;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		///<summary>B-ERA (25.1): auto split only applies to the codes listed above it.</summary>
		private void textEraNoAutoProcessCarcCodes_TextChanged(object sender,EventArgs e) {
			checkEraAutoSplitCarcDenials.Enabled=!string.IsNullOrWhiteSpace(textEraNoAutoProcessCarcCodes.Text);
		}

		private void comboDepositSoftware_SelectionChangeCommitted(object sender,EventArgs e) {
			if(comboDepositSoftware.GetSelected<AccountingSoftware>()==AccountingSoftware.QuickBooksOnline
				&& !Programs.IsEnabled(ProgramName.QuickBooksOnline)) {
				//If users attempts to select QuickBooks Online but the program is not enabled, set accounting software back and alert them.
				comboDepositSoftware.SetSelected(PrefC.GetInt(PrefName.AccountingSoftware));
				MsgBox.Show(this,"QuickBooks Online must be enabled in Program Links before it can be selected as your Deposit Software.");
			}
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>Fills ComboEraAutomation with EraAutomationMode enum values. Excludes EraAutomationMode.UseGlobal because that value only applies to Carrier.EraAutomationOverride.</summary>
		private void FillComboEraAutomation() {
			List<EraAutomationMode> listEraAutomationModes=typeof(EraAutomationMode).GetEnumValues()
				.AsEnumerable<EraAutomationMode>()
				.Where(x => x!=EraAutomationMode.UseGlobal)
				.ToList();
			comboEraAutomation.Items.AddListEnum(listEraAutomationModes);
		}

		private void FillComboEraWriteOff () {
			List<EnumEraAutoPostWriteOff> listEraAutoPostWriteOffModes=typeof(EnumEraAutoPostWriteOff).GetEnumValues()
				.AsEnumerable<EnumEraAutoPostWriteOff>()
				.ToList();
			comboEraWriteoff.Items.AddListEnum(listEraAutoPostWriteOffModes);
		}

		/// <summary>Fills the CHK, ACH, FWT, and ERADefault comboboxes. If no def is chosen yet "None" is put in there</summary>
		private void FillEraPaymentTypeCombos(){
			//Add each of the defs and set the default for each ERA combobox
			FillComboEraPaymentTypeHelper(comboEraCheckPaymentType, PrefName.EraChkPaymentType);
			FillComboEraPaymentTypeHelper(comboAchPaymentType, PrefName.EraAchPaymentType);
			FillComboEraPaymentTypeHelper(comboFwtPaymentType, PrefName.EraFwtPaymentType);
			FillComboEraPaymentTypeHelper(comboEraDefaultPaymentType, PrefName.EraDefaultPaymentType);
		}

		private void FillComboEraPaymentTypeHelper(UI.ComboBox comboBox, PrefName prefName){
			comboBox.Items.Clear();
			comboBox.Items.AddDefNone();
			comboBox.Items.AddDefs(Defs.GetDefsForCategory(DefCat.InsurancePaymentType,true));
			comboBox.SetSelectedDefNum(PrefC.GetLong(prefName:prefName));
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillManageGeneral() {
			int claimZeroPayRollingDays=PrefC.GetInt(PrefName.ClaimPaymentNoShowZeroDate);
			if(claimZeroPayRollingDays>=0) {
				textClaimsReceivedDays.Text=(claimZeroPayRollingDays+1).ToString();//The minimum value is now 1 ("today"), to match other areas of OD.
			}
			for(int i=0;i<7;i++) {
				comboTimeCardOvertimeFirstDayOfWeek.Items.Add(Lan.g("enumDayOfWeek",Enum.GetNames(typeof(DayOfWeek))[i]));
			}
			comboTimeCardOvertimeFirstDayOfWeek.SelectedIndex=PrefC.GetInt(PrefName.TimeCardOvertimeFirstDayOfWeek);
			checkTimeCardADP.Checked=PrefC.GetBool(PrefName.TimeCardADPExportIncludesName);
			checkClaimsSendWindowValidateOnLoad.Checked=PrefC.GetBool(PrefName.ClaimsSendWindowValidatesOnLoad);
			checkScheduleProvEmpSelectAll.Checked=PrefC.GetBool(PrefName.ScheduleProvEmpSelectAll);
			checkClockEventAllowBreak.Checked=PrefC.GetBool(PrefName.ClockEventAllowBreak);
			checkEraAllowTotalPayment.Checked=PrefC.GetBool(PrefName.EraAllowTotalPayments);
			checkClaimPaymentBatchOnly.Checked=PrefC.GetBool(PrefName.ClaimPaymentBatchOnly);
			checkEraOneClaimPerPage.Checked=PrefC.GetBool(PrefName.EraPrintOneClaimPerPage);
			checkIncludeEraWOPercCoPay.Checked=PrefC.GetBool(PrefName.EraIncludeWOPercCoPay);
			checkShowAutoDeposit.Checked=PrefC.GetBool(PrefName.ShowAutoDeposit);
			FillComboEraAutomation();
			comboEraAutomation.SetSelectedEnum(PrefC.GetEnum<EraAutomationMode>(PrefName.EraAutomationBehavior));
			comboDepositSoftware.Items.AddEnums<AccountingSoftware>();
			comboDepositSoftware.SetSelectedEnum(PrefC.GetEnum<AccountingSoftware>(PrefName.AccountingSoftware));
			checkRxHideProvsWithoutDEA.Checked=PrefC.GetBool(PrefName.RxHideProvsWithoutDEA);
			checkAccountingInvoiceAttachmentsSaveInDatabase.Checked=PrefC.GetBool(PrefName.AccountingInvoiceAttachmentsSaveInDatabase);
			FillComboEraWriteOff();
			comboEraWriteoff.SetSelectedEnum(PrefC.GetEnum<EnumEraAutoPostWriteOff>(PrefName.EraAutoPostWriteOff));
			checkTimeCardUseLocal.Checked=PrefC.GetBool(PrefName.LocalTimeOverridesServerTime);
			FillEraPaymentTypeCombos();
			textEraNoAutoProcessCarcCodes.Text=PrefC.GetString(PrefName.EraNoAutoProcessCarcCodes);
			checkEraAutoSplitCarcDenials.Checked=EraAutoSplit.IsEnabled();//B-ERA
			checkEraAutoSplitCarcDenials.Enabled=!string.IsNullOrWhiteSpace(textEraNoAutoProcessCarcCodes.Text);
		}

		public bool SaveManageGeneral() {
			if(!textClaimsReceivedDays.IsValid()) {
				MsgBox.Show(this,"Show claims received after days must be a positive integer (max 50,000) or blank.");
				return false;
			}
			if(!EraCarcRules.IsValid(textEraNoAutoProcessCarcCodes.Text,out string errorEraCarcs)) {//B-ERA (25.2)
				MessageBox.Show(errorEraCarcs);
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateInt(PrefName.TimeCardOvertimeFirstDayOfWeek,comboTimeCardOvertimeFirstDayOfWeek.SelectedIndex,label16.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.TimeCardADPExportIncludesName,checkTimeCardADP.Checked,checkTimeCardADP.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimsSendWindowValidatesOnLoad,checkClaimsSendWindowValidateOnLoad.Checked,checkClaimsSendWindowValidateOnLoad.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ScheduleProvEmpSelectAll,checkScheduleProvEmpSelectAll.Checked,checkScheduleProvEmpSelectAll.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClockEventAllowBreak,checkClockEventAllowBreak.Checked,checkClockEventAllowBreak.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EraAllowTotalPayments,checkEraAllowTotalPayment.Checked,checkEraAllowTotalPayment.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.ClaimPaymentNoShowZeroDate,(textClaimsReceivedDays.Text=="")?-1:(PIn.Int(textClaimsReceivedDays.Text,false)-1),labelClaimsReceivedDays.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimPaymentBatchOnly,checkClaimPaymentBatchOnly.Checked,checkClaimPaymentBatchOnly.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EraPrintOneClaimPerPage,checkEraOneClaimPerPage.Checked,checkEraOneClaimPerPage.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EraIncludeWOPercCoPay,checkIncludeEraWOPercCoPay.Checked,checkIncludeEraWOPercCoPay.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ShowAutoDeposit,checkShowAutoDeposit.Checked,checkShowAutoDeposit.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.EraAutomationBehavior,(int)comboEraAutomation.GetSelected<EraAutomationMode>(),labelEraAutomation.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.AccountingSoftware,(int)comboDepositSoftware.GetSelected<AccountingSoftware>(),labelDepositSoftware.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.RxHideProvsWithoutDEA,checkRxHideProvsWithoutDEA.Checked,checkRxHideProvsWithoutDEA.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.AccountingInvoiceAttachmentsSaveInDatabase,checkAccountingInvoiceAttachmentsSaveInDatabase.Checked,checkAccountingInvoiceAttachmentsSaveInDatabase.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.EraChkPaymentType,comboEraCheckPaymentType.GetSelectedDefNum(),labelCHK.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.EraAchPaymentType,comboAchPaymentType.GetSelectedDefNum(),labelACH.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.EraFwtPaymentType,comboFwtPaymentType.GetSelectedDefNum(),labelFWT.Text);
			Changed|=EditedPrefs.UpdateLong(PrefName.EraDefaultPaymentType,comboEraDefaultPaymentType.GetSelectedDefNum(),labelERADefault.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.EraAutoPostWriteOff,(int)comboEraWriteoff.GetSelected<EnumEraAutoPostWriteOff>(),labelWriteOffs.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.LocalTimeOverridesServerTime,checkTimeCardUseLocal.Checked,checkTimeCardUseLocal.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.EraNoAutoProcessCarcCodes,textEraNoAutoProcessCarcCodes.Text,labelEraNoAutoProcessCarcCodes.Text);
			//B-ERA (25.1): only meaningful with codes listed; an empty list turns it off.
			bool isAutoSplit=checkEraAutoSplitCarcDenials.Checked && !string.IsNullOrWhiteSpace(textEraNoAutoProcessCarcCodes.Text);
			Changed|=EditedPrefs.Save(EraAutoSplit.PREF_NAME,POut.Bool(isAutoSplit),() => POut.Bool(EraAutoSplit.IsEnabled()),
				() => EraAutoSplit.SetEnabled(isAutoSplit),checkEraAutoSplitCarcDenials.Text);
		}
		#endregion Methods - Public
	}
}
