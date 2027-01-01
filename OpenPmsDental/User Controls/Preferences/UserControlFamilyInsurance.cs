using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using OpenPmsDentalBusiness;
using System.Diagnostics;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	public partial class UserControlFamilyInsurance:UserControl,IPrefsPage {

		#region Fields - Private
		///<summary>The user wants the COB rule in every plan too, once the preferences are saved.</summary>
		private bool _isCobRuleForAll;
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlFamilyInsurance() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void butPickPerVisitPatAmountProcCode_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK){
				return;
			}
			textPerVisitPatAmountProcCode.Text=formProcCodes.ListProcedureCodesSelected.First().ProcCode;
		}

		private void butPickPerVisitInsAmountProcCode_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult!=DialogResult.OK){
				return;
			}
			textPerVisitInsAmountProcCode.Text=formProcCodes.ListProcedureCodesSelected.First().ProcCode;
		}

		private void checkInsDefaultAssignmentOfBenefits_Click(object sender,EventArgs e) {
			//Users with Setup permission are always allowed to change the Checked property of this check box.
			//However, there is a second step when changing the value that can only be performed by users with the InsPlanChangeAssign permission.
			if(!Security.IsAuthorized(EnumPermType.InsPlanChangeAssign,true)) {
				return;
			}
			string promptMsg=Lan.g(this,"Would you like to immediately change all plans to use assignment of benefits?\r\n"
					+$"Warning: This will update all existing plans to render payment to the provider on all future claims.");
			if(!checkInsDefaultAssignmentOfBenefits.Checked) {
				promptMsg=Lan.g(this,"Would you like to immediately change all plans to not use assignment of benefits?\r\n"
					+$"Warning: This will update all existing plans to render payment to the patient on all future claims.");
			}
			if(MessageBox.Show(promptMsg,Lan.g(this,"Change all plans?"),MessageBoxButtons.YesNo)==DialogResult.No) {
				return;
			}
			long subsAffected=0;
			if(!InsuranceL.TrySave(() => subsAffected=InsSubs.SetAllSubsAssignBen(checkInsDefaultAssignmentOfBenefits.Checked))) {
				return;
			}
			if(!InsuranceCalls.IsOn()) {//else the API wrote the log
				SecurityLogs.MakeLogEntry(EnumPermType.InsPlanChangeAssign,0
					,Lan.g(this,"The following count of plan(s) had their assignment of benefits updated in the Family tab in Module Preferences:")+" "+POut.Long(subsAffected)
				);
			}
			MessageBox.Show(Lan.g(this,"Plans affected:")+" "+POut.Long(subsAffected));
		}

		private void checkInsDefaultShowUCRonClaims_Click(object sender,EventArgs e) {
			if(!checkInsDefaultShowUCRonClaims.Checked) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Would you like to immediately change all plans to show the office's standard provider fees on claims?")) {
				return;
			}
			long plansAffected=0;
			if(!InsuranceL.TrySave(() => plansAffected=InsPlans.SetAllPlansToShowUCR())) {
				return;
			}
			MessageBox.Show(Lan.g(this,"Plans affected: ")+plansAffected.ToString());
		}

		private void comboCobRule_SelectionChangeCommitted(object sender,EventArgs e) {
			_isCobRuleForAll=MsgBox.Show(this,MsgBoxButtons.YesNo,"Would you like to change the COB rule for all existing insurance plans? They are changed when you click Save.");
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		#endregion Methods - Private

		#region Methods - Public
		public void FillFamilyInsurance() {
			checkInsurancePlansShared.Checked=PrefC.GetBool(PrefName.InsurancePlansShared);
			checkPPOpercentage.Checked=PrefC.GetBool(PrefName.InsDefaultPPOpercent);
			checkCoPayFeeScheduleBlankLikeZero.Checked=PrefC.GetBool(PrefName.CoPay_FeeSchedule_BlankLikeZero);
			checkFixedBenefitBlankLikeZero.Checked=PrefC.GetBool(PrefName.FixedBenefitBlankLikeZero);
			checkOutOfNetworkBlankLikeZero.Checked=PrefC.GetBool(PrefName.InsOutOfNetworkBlankLikeZero);
			checkInsDefaultShowUCRonClaims.Checked=PrefC.GetBool(PrefName.InsDefaultShowUCRonClaims);
			checkInsDefaultAssignmentOfBenefits.Checked=PrefC.GetBool(PrefName.InsDefaultAssignBen);
			checkInsPPOsecWriteoffs.Checked=PrefC.GetBool(PrefName.InsPPOsecWriteoffs);
			checkClaimUseOverrideProcDescript.Checked=PrefC.GetBool(PrefName.ClaimPrintProcChartedDesc);
			checkClaimTrackingRequireError.Checked=PrefC.GetBool(PrefName.ClaimTrackingRequiresError);
			checkInsPlanExclusionsUseUCR.Checked=PrefC.GetBool(PrefName.InsPlanUseUcrFeeForExclusions);
			checkInsPlanExclusionsMarkDoNotBill.Checked=PrefC.GetBool(PrefName.InsPlanExclusionsMarkDoNotBillIns);
			checkPatInitBillingTypeFromPriInsPlan.Checked=PrefC.GetBool(PrefName.PatInitBillingTypeFromPriInsPlan);
			checkEnableZeroWriteoffOnAnnualMax.Checked=PrefC.GetBool(PrefName.InsPlansZeroWriteOffsOnAnnualMax);
			checkEnableZeroWriteoffOnLimitations.Checked=PrefC.GetBool(PrefName.InsPlansZeroWriteOffsOnFreqOrAging);
			for(int i=0;i<Enum.GetNames(typeof(EnumCobRule)).Length;i++) {
				comboCobRule.Items.Add(Lan.g("enumEnumCobRule",Enum.GetNames(typeof(EnumCobRule))[i]));
			}
			comboCobRule.SelectedIndex=PrefC.GetInt(PrefName.InsDefaultCobRule);
			List<EclaimCobInsPaidBehavior> listCobs=Enum.GetValues(typeof(EclaimCobInsPaidBehavior)).Cast<EclaimCobInsPaidBehavior>().ToList();
			listCobs.Remove(EclaimCobInsPaidBehavior.Default);//Exclude Default option, as it is only for the carrier edit window.
			//The following line is similar to ComboBoxPlus.AddEnums(), except we need to exclude Default enum value, thus we are forced to mimic.
			comboCobSendPaidByInsAt.Items.AddList(listCobs,x=>Lan.g("enum"+typeof(EclaimCobInsPaidBehavior).Name,ODPrimitiveExtensions.GetDescription(x)));
			comboCobSendPaidByInsAt.SetSelectedEnum(PrefC.GetEnum<EclaimCobInsPaidBehavior>(PrefName.ClaimCobInsPaidBehavior));
			textPerVisitPatAmountProcCode.Text=PrefC.GetString(PrefName.PerVisitPatAmountProcCode);
			textPerVisitInsAmountProcCode.Text=PrefC.GetString(PrefName.PerVisitInsAmountProcCode);
		}

		public bool SaveFamilyInsurance() {
			if(!string.IsNullOrWhiteSpace(textPerVisitPatAmountProcCode.Text) && !ProcedureCodes.IsValidCode(textPerVisitPatAmountProcCode.Text)) {
				MsgBox.Show(this,"Please enter a valid 'Patient copay procedure code'.");
				return false;
			}
			if(!string.IsNullOrWhiteSpace(textPerVisitInsAmountProcCode.Text) && !ProcedureCodes.IsValidCode(textPerVisitInsAmountProcCode.Text)) {
				MsgBox.Show(this,"Please enter a valid 'Insurance procedure code'.");
				return false;
			}
			if(textPerVisitPatAmountProcCode.Text==textPerVisitInsAmountProcCode.Text && !string.IsNullOrWhiteSpace(textPerVisitInsAmountProcCode.Text)) {
				MsgBox.Show(this,"'Per Visit' Procedure Codes must be different.");
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>What the user wanted for the existing plans. Called when every page is saved and it is known whose value stays where another computer changed one too.</summary>
		public void ChangeExisting() {
			if(!_isCobRuleForAll) {
				return;
			}
			EnumCobRule enumCobRule=(EnumCobRule)comboCobRule.SelectedIndex;
			PreferenceSave.AfterSaved(() => {//the OpenPMS API can still refuse the Save
				if(PrefC.GetInt(PrefName.InsDefaultCobRule)!=(int)enumCobRule) {
					MsgBox.Show(this,"The setting of another computer stays, so the COB rule of the existing insurance plans was not changed.");
					return;
				}
				if(!InsuranceL.TrySave(() => InsPlans.UpdateCobRuleForAll(enumCobRule))) {
					MsgBox.Show(this,"The preferences are saved. The COB rule of the existing insurance plans was not changed.");
				}
			});
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			Changed|=EditedPrefs.UpdateBool(PrefName.InsurancePlansShared,checkInsurancePlansShared.Checked,checkInsurancePlansShared.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsDefaultPPOpercent,checkPPOpercentage.Checked,checkPPOpercentage.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.CoPay_FeeSchedule_BlankLikeZero,checkCoPayFeeScheduleBlankLikeZero.Checked,checkCoPayFeeScheduleBlankLikeZero.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.FixedBenefitBlankLikeZero,checkFixedBenefitBlankLikeZero.Checked,checkFixedBenefitBlankLikeZero.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsOutOfNetworkBlankLikeZero,checkOutOfNetworkBlankLikeZero.Checked,checkOutOfNetworkBlankLikeZero.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsDefaultShowUCRonClaims,checkInsDefaultShowUCRonClaims.Checked,checkInsDefaultShowUCRonClaims.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsDefaultAssignBen,checkInsDefaultAssignmentOfBenefits.Checked,checkInsDefaultAssignmentOfBenefits.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsPPOsecWriteoffs,checkInsPPOsecWriteoffs.Checked,checkInsPPOsecWriteoffs.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimPrintProcChartedDesc,checkClaimUseOverrideProcDescript.Checked,checkClaimUseOverrideProcDescript.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.ClaimTrackingRequiresError,checkClaimTrackingRequireError.Checked,checkClaimTrackingRequireError.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsPlanExclusionsMarkDoNotBillIns,checkInsPlanExclusionsMarkDoNotBill.Checked,checkInsPlanExclusionsMarkDoNotBill.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsPlanUseUcrFeeForExclusions,checkInsPlanExclusionsUseUCR.Checked,checkInsPlanExclusionsUseUCR.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.PatInitBillingTypeFromPriInsPlan,checkPatInitBillingTypeFromPriInsPlan.Checked,checkPatInitBillingTypeFromPriInsPlan.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsPlansZeroWriteOffsOnAnnualMax,checkEnableZeroWriteoffOnAnnualMax.Checked,checkEnableZeroWriteoffOnAnnualMax.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.InsPlansZeroWriteOffsOnFreqOrAging,checkEnableZeroWriteoffOnLimitations.Checked,checkEnableZeroWriteoffOnLimitations.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.InsDefaultCobRule,comboCobRule.SelectedIndex,labelCobRule.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.ClaimCobInsPaidBehavior,(int)comboCobSendPaidByInsAt.GetSelected<EclaimCobInsPaidBehavior>(),labelCobSendPaidByOtherInsAt.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.PerVisitPatAmountProcCode,textPerVisitPatAmountProcCode.Text,labelPerVisitPatCopay.Text);
			Changed|=EditedPrefs.UpdateString(PrefName.PerVisitInsAmountProcCode,textPerVisitInsAmountProcCode.Text,labelPerVisitInsAmount.Text);
		}
		#endregion Methods - Public
	}
}
