using System;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;
using OpenPmsDental.Bridges;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using CodeBase;
using OpenPmsDentalBusiness.Crud;
using System.Linq;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
///<summary></summary>
	public partial class FormInsPlan : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>The InsPlan is always inserted before opening this form.</summary>
		public bool IsNewPlan;
		///<summary>The PatPlan is always inserted before opening this form.</summary>
		public bool IsNewPatPlan;
		/// <summary>used in the emp dropdown logic</summary>
		private string _stringEmpOriginal;
		private bool _isMouseInListEmps;
		private List<Carrier> _listCarriersSimilar;
		private string _carrierOriginal;
		private bool _isMouseInListCarriers;
		private Carrier _carrier;
		private PatPlan _patPlan;
		private PatPlan _patPlanOld;
		private ArrayList _arrayListAdj=new ArrayList();
		///<summary>This is the current benefit list that displays on the form.  It does not get saved to the database until this form closes.</summary>
		private List<Benefit> _listBenefits;
		///<summary>The benefits of the plan shown and the patient's own ones as they are in the database, to compare _listBenefits with.</summary>
		private List<Benefit> _listBenefitsOld;
		///<summary>The substitution codes of the plan shown as edited in this window; null until they are. Saved with the plan.</summary>
		private List<SubstitutionLink> _listSubstitutionLinks;
		private List<SubstitutionLink> _listSubstitutionLinksOld;
		//<summary>Set to true if called from the list of insurance plans.  In this case, the planNum will be 0.  There will be no subscriber.  Benefits will be 'typical' rather than from one specific plan.  Upon saving, all similar plans will be set to be exactly the same as PlanCur.</summary>
		//public bool IsForAll;//Instead, just pass in a null subscriber.
		///<summary>Set to true from FormInsPlansMerge.  In this case, the insplan is read only, because it's much more complicated to allow user to change.</summary>
		//public bool IsReadOnly;
		private List<FeeSched> _listFeeSchedsStandard;
		private List<FeeSched> _listFeeSchedsCopay;
		private List<FeeSched> _listFeeSchedsOutOfNetwork;
		private List<FeeSched> _listFeeSchedsManualBlueBook;
		private bool _hasDropped=false;
		private bool _hasOrdinalChanged=false;
		private bool _hasCarrierChanged=false;
		private bool _hasDeleted=false;
		private InsSub _insSubOld;
		private DateTime _dateTimeInsPlanLastVerified;
		private DateTime _dateTimePatPlanLastVerified;
		///<summary>The carrier num when the window was loaded.  Used to track if carrier has been changed.</summary>
		private long _carrierNumOrig;
		///<summary>The employer num when the window was loaded.  Used to track if the employer has been changed.</summary>
		private string _employerNameOrig;
		private string _employerNameCur;
		private string _electIdCur;
		private ProcedureCode _procedureCodeOrthoAuto;
		private List<InsFilingCode> _listInsFilingCodes;
		private List<ClaimForm> _listClaimForms;
		//<summary>This is a field that is accessed only by clicking on the button because there's not room for it otherwise.  This variable should be treated just as if it was a visible textBox.</summary>
		//private string BenefitNotes;
		///<summary>Currently selected plan in the window.</summary>
		private InsPlan _insPlan;
		///<summary>This is a copy of PlanCur as it was originally when this form was opened.  
		///This is needed to determine whether plan was changed.  However, this is also reset when 'pick from list' is used.</summary>
		private InsPlan _insPlanOriginal;
		///<summary>Ins sub for the currently selected plan.</summary>
		private InsSub _insSub;
		private bool _didAddInsHistCP;
		/// <summary>displayed from within code, not designer</summary>
		private UI.ListBox _listBoxEmps;
		/// <summary>displayed from within code, not designer</summary>
		private UI.ListBox _listBoxCarriers;
		///<summary>The plan type that is selected in comboPlanType</summary>
		private InsPlanTypeComboItem _insPlanTypeComboItemSelected;

		///<summary>The original plan that was passed into this form. Assigned in the constructor, and again when the window reads it as it opens (ReadAtOpen), and should never be modified after that.  
		///This allows intelligent decisions about how to save changes.</summary>
		private InsPlan _insPlanOld;

		public long GetPlanCurNum() {
				return _insPlan.PlanNum;
		}

		///<summary>Called from ContrFamily and FormInsPlans. Must pass in the plan, patPlan, and sub, although patPlan and sub can be null.</summary>
		public FormInsPlan(InsPlan insPlan,PatPlan patPlan,InsSub insSub) {
			Cursor=Cursors.WaitCursor;
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Carrier>(textCarrier,nameof(Carrier.CarrierName));
			_textLimits.Set<Carrier>(textPhone,nameof(Carrier.Phone));
			_textLimits.Set<Carrier>(textAddress,nameof(Carrier.Address));
			_textLimits.Set<Carrier>(textAddress2,nameof(Carrier.Address2));
			_textLimits.Set<Carrier>(textCity,nameof(Carrier.City));
			_textLimits.Set<Carrier>(textState,nameof(Carrier.State));
			_textLimits.Set<Carrier>(textZip,nameof(Carrier.Zip));
			_textLimits.Set<Carrier>(textElectID,nameof(Carrier.ElectID));
			_textLimits.Set<InsSub>(textSubscriberID,nameof(InsSub.SubscriberID));
			_textLimits.Set<InsSub>(textSubscNote,nameof(InsSub.SubscNote));
			_textLimits.Set<InsPlan>(textGroupName,nameof(InsPlan.GroupName));
			_textLimits.Set<InsPlan>(textGroupNum,nameof(InsPlan.GroupNum));
			_textLimits.Set<InsPlan>(textBIN,nameof(InsPlan.RxBIN));
			_textLimits.Set<InsPlan>(textDivisionNo,nameof(InsPlan.DivisionNo));
			_textLimits.Set<InsPlan>(textPlanFlag,nameof(InsPlan.CanadianPlanFlag));
			_textLimits.Set<InsPlan>(textCanadianDiagCode,nameof(InsPlan.CanadianDiagnosticCode));
			_textLimits.Set<InsPlan>(textCanadianInstCode,nameof(InsPlan.CanadianInstitutionCode));
			_textLimits.Set<InsPlan>(textTrojanID,nameof(InsPlan.TrojanID));
			_textLimits.Set<InsPlan>(textPlanNote,nameof(InsPlan.PlanNote));
			_textLimits.Set<PatPlan>(textPatID,nameof(PatPlan.PatID));
			//CRM-3c (docs/specs/click-to-call.md): the call button in the carrier's phone field.
			ClickToCall.AddToField(textPhone,CallKind.Carrier);
			_insPlan=insPlan;
			_insPlanOld=_insPlan.Copy();
			_patPlan=patPlan;
			_patPlanOld=patPlan?.Copy();
			_insSub=insSub;
			_listBoxEmps=new UI.ListBox();//Instead of UI.ListBox for consistency with listBoxCarriers.
			_listBoxEmps.Location=GetDropDownLocation26_1(textEmployer);
			_listBoxEmps.Size=LayoutManager.ScaleSize(new Size(231,100));
			_listBoxEmps.Font=new Font(Font.FontFamily,LayoutManager.ScaleF(Font.Size));
			_listBoxEmps.Visible=false;
			_listBoxEmps.Click += new System.EventHandler(listBoxEmps_Click);
			_listBoxEmps.DoubleClick += new System.EventHandler(listBoxEmps_DoubleClick);
			_listBoxEmps.MouseEnter += new System.EventHandler(listBoxEmps_MouseEnter);
			_listBoxEmps.MouseLeave += new System.EventHandler(listBoxEmps_MouseLeave);
			LayoutManager.Add(_listBoxEmps,this);
			_listBoxEmps.BringToFront();
			_listBoxCarriers=new UI.ListBox();//Instead of UI.ListBox, for horiz scroll on a dropdown.
			_listBoxCarriers.Location=GetDropDownLocation26_1(textCarrier);
			_listBoxCarriers.Size=LayoutManager.ScaleSize(new Size(700,100));
			_listBoxCarriers.Font=new Font(Font.FontFamily,LayoutManager.ScaleF(Font.Size));
			_listBoxCarriers.Visible=false;
			_listBoxCarriers.Click += new System.EventHandler(listBoxCarriers_Click);
			_listBoxCarriers.DoubleClick += new System.EventHandler(listBoxCarriers_DoubleClick);
			_listBoxCarriers.MouseEnter += new System.EventHandler(listBoxCarriers_MouseEnter);
			_listBoxCarriers.MouseLeave += new System.EventHandler(listBoxCarriers_MouseLeave);
			LayoutManager.Add(_listBoxCarriers,this);
			_listBoxCarriers.BringToFront();
			//tbPercentPlan.CellClicked += new OpenPmsDental.ContrTable.CellEventHandler(tbPercentPlan_CellClicked);
			//tbPercentPat.CellClicked += new OpenPmsDental.ContrTable.CellEventHandler(tbPercentPat_CellClicked);
			Lan.F(this);
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				labelPatID.Text=Lan.g(this,"Dependant Code");
				labelCitySTZip.Text=Lan.g(this,"City,Prov,Post");   //Postal Code";
				butSearch.Visible=false;
				labelElectronicID.Text="EDI Code";
				comboElectIDdescript.Visible=false;
				labelGroupNum.Text=Lan.g(this,"Plan Number");
				checkIsPMP.Checked=(insPlan.CanadianPlanFlag!=null && insPlan.CanadianPlanFlag!="");
			}
			else{
				labelDivisionDash.Visible=false;
				textDivisionNo.Visible=false;
				//groupCanadian.Visible=false;
				HideCanadian26_1();
			}
			if(CultureInfo.CurrentCulture.Name.Length>=4 && CultureInfo.CurrentCulture.Name.Substring(3)=="GB") {//en-GB
				labelCitySTZip.Text=Lan.g(this,"City,Postcode");
			}
			panelPat.BackColor=Defs.GetFirstForCategory(DefCat.MiscColors).ItemColor;
			//labelViewRequestDocument.Text="         ";
			//if(!PrefC.GetBool(PrefName.CustomizedForPracticeWeb")) {
			//	butEligibility.Visible=false;
			//	labelViewRequestDocument.Visible=false;
			//}
			Cursor=Cursors.Default;
		}

		private void FormInsPlan_Load(object sender,System.EventArgs e) {
			Cursor=Cursors.WaitCursor;
			if(!ReadAtOpen()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			_insPlanOriginal=_insPlan.Copy();
			BesideProgram_KeepPlanStamp(_insPlanEditData.Plan?.SecDateTEdit);//FB-2d-2: the save-time check of a plan changed elsewhere
			_listInsFilingCodes=InsFilingCodes.GetDeepCopy();
			if(_insSub!=null) {
				_insSubOld=_insSub.Copy();
			}
			checkUseBlueBook.Visible=false; // hidden by default, shown only if bluebook feature is turned on and plan is category%
			comboOutOfNetwork.Enabled=true;
			comboManualBlueBook.Enabled=false;
			if(PrefC.GetEnum<AllowedFeeSchedsAutomate>(PrefName.AllowedFeeSchedsAutomate)==AllowedFeeSchedsAutomate.BlueBook && _insPlan.PlanType=="") {
				if(_insPlan.IsBlueBookEnabled) {
					comboOutOfNetwork.Enabled=false;
					comboManualBlueBook.Enabled=true;
				}
				checkUseBlueBook.Visible=true; // only show when bluebook is enabled and plan is Cat%. ""== Cat%
			}
			string perVisitPatAmountProcCode=PrefC.GetString(PrefName.PerVisitPatAmountProcCode);
			string perVisitInsAmountProcCode=PrefC.GetString(PrefName.PerVisitInsAmountProcCode);
			if(!string.IsNullOrWhiteSpace(perVisitPatAmountProcCode) && !string.IsNullOrWhiteSpace(perVisitInsAmountProcCode)) {
				labelPerVisit.Visible=false;
			}
			if(!Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {
				Label labelNoPermission=new Label();
				labelNoPermission.Text=Lan.g(this,"No Insurance Plan Edit permission.  Patient and Subscriber Information can still be saved.");
				labelNoPermission.Location=new Point(groupChanges.Location.X,groupChanges.Location.Y+10);
				labelNoPermission.Size=new Size(groupChanges.Size.Width+0,groupChanges.Size.Height);
				labelNoPermission.Visible=true;
				LayoutManager.Add(labelNoPermission,this);
				groupChanges.Visible=false;
				//It was decided by Nathan that restricting users from pressing the "Pick From List" button 
				//was an oversight and doesn't actually modify insurance information.
				//butPick.Enabled=false;
				butPickCarrier.Enabled=false;
				comboElectIDdescript.Enabled=false;
				checkIsMedical.Enabled=false;
				textEmployer.Enabled=false;
				textCarrier.Enabled=false;
				textPhone.Enabled=false;
				textAddress.Enabled=false;
				textAddress2.Enabled=false;
				textCity.Enabled=false;
				textState.Enabled=false;
				textZip.Enabled=false;
				textElectID.Enabled=false;
				butSearch.Enabled=false;
				comboSendElectronically.Enabled=false;
				textGroupName.Enabled=false;
				textGroupNum.Enabled=false;
				textLinkedNum.Enabled=false;
				textBIN.Enabled=false;
				textDivisionNo.Enabled=false;
				comboPlanType.Enabled=false;
				butSubstCodes.Enabled=false;
				checkAlternateCode.Enabled=false;
				checkCodeSubst.Enabled=false;
				checkClaimsUseUCR.Enabled=false;
				checkIsHidden.Enabled=false;
				comboFeeSched.Enabled=false;
				comboClaimForm.Enabled=false;
				comboCopay.Enabled=false;
				comboOutOfNetwork.Enabled=false;
				comboManualBlueBook.Enabled=false;
				comboCobRule.Enabled=false;
				comboFilingCode.Enabled=false;
				comboFilingCodeSubtype.Enabled=false;
				comboBillType.Enabled=false;
				comboExclusionFeeRule.Enabled=false;
				comboBoxZeroWriteOffsOnAnnualMaxLimitation.Enabled=false;
				comboZeroWriteOffsOnLimitationOrAging.Enabled=false;
				checkShowBaseUnits.Enabled=false;
				textPlanFlag.Enabled=false;
				checkIsPMP.Enabled=false;
				textCanadianDiagCode.Enabled=false;
				textCanadianInstCode.Enabled=false;
				textPlanNote.Enabled=false;
				//Job E31830 allows users without the InsPlanEdit permission to request electronic benefits and view request history.
				//butGetElectronic.Enabled=false;
				//butHistoryElect.Enabled=false;
				butImportTrojan.Enabled=false;
				butIapFind.Enabled=false;
				butBenefitNotes.Enabled=false;
				checkDontVerify.Enabled=false;
				textTrojanID.Enabled=false;
				checkUseBlueBook.Enabled=false;
				//Allow users to verify that the current insurance plan information is correct.  Since this doesn't affect the insurance plan itself,
				//it is acceptable to allow them to acknowledge correct plans.
				//butVerifyBenefits.Enabled=false;
				//textDateLastVerifiedBenefits.Enabled=false;
				butDelete.Enabled=false;
				textPerVisitPatAmount.Enabled=false;
				textPerVisitInsAmount.Enabled=false;
			}
			if(!Security.IsAuthorized(EnumPermType.InsuranceVerification,true)) {
				//Disable buttons that set UI to now.
				butVerifyPatPlan.Visible=false;//Using Visible instead of Enabled, Enabled makes the button background transparent and it looks strange.
				butVerifyBenefits.Visible=false;
				//Disable manual modification too.
				textDateLastVerifiedPatPlan.ReadOnly=true;
				textDateLastVerifiedBenefits.ReadOnly=true;
			}
			if(_insSub==null) {//editing from big list
				butPick.Visible=false;//This prevents an infinite loop
				//groupRequestBen.Visible=false;//might try to make this functional later, but not now.
				//groupRequestBen:---------------------------------------------
				butGetElectronic.Visible=false;
				butHistoryElect.Visible=false;
				labelHistElect.Visible=false;
				textElectBenLastDate.Visible=false;
				butImportTrojan.Visible=false;
				butIapFind.Visible=false;
				textTrojanID.Enabled=false;//view only
				butBenefitNotes.Visible=false;
				//end of groupRequestBen
				groupSubscriber.Visible=false;
				//radioChangeAll.Checked=true;//this logic needs to be repeated in OK.
				groupChanges.Visible=false;
				//benefitList=Benefits.RefreshForAll(PlanCur);
				//if(IsReadOnly) {
				//	butOK.Enabled=false;
				//}
				butDelete.Visible=false;
			}
			else {//editing from a patient
				if(PrefC.GetBool(PrefName.InsurancePlansShared)) {
					radioChangeAll.Checked=true;
				}
			}
			checkDontVerify.Checked=_insPlan.HideFromVerifyList;
			if(IsNewPlan) {//Regardless of whether from big list or from individual patient.  Overrides above settings.
				//radioCreateNew.Checked=true;//this logic needs to be repeated in OK.
				//groupChanges.Visible=false;//because it wouldn't make sense to apply anything to "all"
				if(PrefC.GetBool(PrefName.InsDefaultPPOpercent)) {
					_insPlan.PlanType="p";
					checkUseBlueBook.Visible=false;
				}
				_insPlan.CobRule=(EnumCobRule)PrefC.GetInt(PrefName.InsDefaultCobRule);
			}
			_listBenefits=_insPlanEditData.Benefits.Select(x => x.Copy()).ToList();
			_listBenefitsOld=_listBenefits.Select(x => x.Copy()).ToList();
			if(_insPlan.PlanNum!=0) {
				textInsPlanNum.Text=_insPlan.PlanNum.ToString();
			}
			if(PrefC.GetBool(PrefName.EasyHideCapitation)) {
				//groupCoPay.Visible=false;
				//comboCopay.Visible=false;
			}
			if(PrefC.GetBool(PrefName.EasyHideMedicaid)) {
				checkAlternateCode.Visible=false;
				label41.Visible=false;
			}
			Program program=Programs.GetCur(ProgramName.Trojan);
			if(program!=null && program.Enabled) {
				textTrojanID.Text=_insPlan.TrojanID;
			}
			else {
				//labelTrojan.Visible=false;
				labelTrojanID.Visible=false;
				butImportTrojan.Visible=false;
				textTrojanID.Visible=false;
			}
			program=Programs.GetCur(ProgramName.IAP);
			if(program==null || !program.Enabled) {
				//labelIAP.Visible=false;
				butIapFind.Visible=false;
			}
			if(!butIapFind.Visible && !butImportTrojan.Visible) {
				butBenefitNotes.Visible=false;
			}
			HideEmptyImportBenefits26_1();
			//FillPatData------------------------------
			if(_patPlan==null) {
				panelPat.Visible=false;
				//PatPlanCur is sometimes null
				butGetElectronic.Visible=false;
				butHistoryElect.Visible=false;
			}
			else {
				comboRelationship.Items.Clear();
				for(int i=0;i<Enum.GetNames(typeof(Relat)).Length;i++) {
					comboRelationship.Items.Add(Lan.g("enumRelat",Enum.GetNames(typeof(Relat))[i]));
					if((int)_patPlan.Relationship==i) {
						comboRelationship.SelectedIndex=i;
					}
				}
				if(_patPlan.PatPlanNum!=0) {
					textPatPlanNum.Text=_patPlan.PatPlanNum.ToString();
					if(IsNewPatPlan) {
						//Relationship is set to Self,  but the subscriber for the plan is not set to the current patient.
						if(comboRelationship.SelectedIndex==0 && _insSub.Subscriber!=_patPlan.PatNum) {
								comboRelationship.SelectedIndex=-1;
						}
					}
					else {
						if(_insPlanEditData.DateEligibilityVerified.Year>1880) {
							textDateLastVerifiedPatPlan.Text=_insPlanEditData.DateEligibilityVerified.ToShortDateString();
						}
					}
				}
				textOrdinal.Text=_patPlan.Ordinal.ToString();
				//The label for this checkbox is intentionally separate to prevent inadvertant clicking. Job 53588.
				checkIsPending.Checked=_patPlan.IsPending;
				textPatID.Text=_patPlan.PatID;
				ShowAdjustments(_insPlanEditData.Adjustments);
			}
			if(_insSub!=null) {
				textSubscriber.Text=_insPlanEditData.SubscriberName;
				textSubscriberID.Text=_insSub.SubscriberID;
				if(_insSub.DateEffective.Year < 1880) {
					textDateEffect.Text="";
				}
				else {
					textDateEffect.Text=_insSub.DateEffective.ToString("d");
				}
				if(_insSub.DateTerm.Year < 1880) {
					textDateTerm.Text="";
				}
				else {
					textDateTerm.Text=_insSub.DateTerm.ToString("d");
				}
				//The label for this checkbox is intentionally separate to prevent inadvertant clicking. Job 53588.
				checkRelease.Checked=_insSub.ReleaseInfo;
				//The label for this checkbox is intentionally separate to prevent inadvertant clicking. Job 53588.
				checkAssign.Checked=_insSub.AssignBen;
				textSubscNote.Text=_insSub.SubscNote;
			}
			_listFeeSchedsStandard=FeeScheds.GetListForType(FeeScheduleType.Normal,false);
			_listFeeSchedsCopay=FeeScheds.GetListForType(FeeScheduleType.CoPay,false)
				.Union(FeeScheds.GetListForType(FeeScheduleType.FixedBenefit,false))
				.ToList();
			_listFeeSchedsOutOfNetwork=FeeScheds.GetListForType(FeeScheduleType.OutNetwork,false);
			_listFeeSchedsManualBlueBook=FeeScheds.GetListForType(FeeScheduleType.ManualBlueBook,false);
			//Clearinghouse clearhouse=Clearinghouses.GetDefault();
			//if(clearhouse==null || clearhouse.CommBridge!=EclaimsCommBridge.ClaimConnect) {
			//	butEligibility.Visible=false;
			//}
			_employerNameOrig=Employers.GetName(_insPlan.EmployerNum);
			_employerNameCur=Employers.GetName(_insPlan.EmployerNum);
			_carrierNumOrig=_insPlan.CarrierNum;
			_listClaimForms=ClaimForms.GetDeepCopy(false);
			comboSendElectronically.Items.AddEnums<NoSendElectType>();//selected index set in FillFormWithPlanCur -> FillCarrier
			FillFormWithPlanCur(false);
			FillBenefits();
			ShowDateLastBenefitRequest(_insPlanEditData.DateLastBenefitRequest);
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				checkCodeSubst.Visible=false;
			}
			_dateTimePatPlanLastVerified=PIn.Date(textDateLastVerifiedPatPlan.Text);
			_procedureCodeOrthoAuto=null;
			if(_insPlan.OrthoAutoProcCodeNumOverride!=0) {
				_procedureCodeOrthoAuto=ProcedureCodes.GetProcCode(_insPlan.OrthoAutoProcCodeNumOverride);
			}
			FillOrtho();
			if(!Security.IsAuthorized(EnumPermType.InsPlanEdit,true) || !Security.IsAuthorized(EnumPermType.CarrierEdit,true)) {
				groupCarrier.Enabled=false;
			}
			ApplyLayout26_1();
			Cursor=Cursors.Default;
		}

		///<summary>Fills controls with ortho information.  Also hides the controls if needed.</summary>
		private void FillOrtho() {
			if(!PrefC.GetBool(PrefName.OrthoEnabled)) {
				butPatOrtho.Visible=false;
				groupOrtho.Visible=false;
				return;
			}
			comboOrthoClaimType.Items.Clear();
			for(int i = 0;i<Enum.GetValues(typeof(OrthoClaimType)).Length;i++) {
				comboOrthoClaimType.Items.Add(Lan.g("enumOrthoClaimType",((OrthoClaimType)i).GetDescription()));
				if((int)_insPlan.OrthoType==i) {
					comboOrthoClaimType.SelectedIndex = i;
				}
			}
			comboOrthoAutoProcPeriod.Items.Clear();
			for(int i=0;i<Enum.GetValues(typeof(OrthoAutoProcFrequency)).Length;i++) {
				comboOrthoAutoProcPeriod.Items.Add(Lan.g("enumOrthoAutoProcFrequency",((OrthoAutoProcFrequency)i).GetDescription()));
				if(i==(int)_insPlan.OrthoAutoProcFreq) {
					comboOrthoAutoProcPeriod.SelectedIndex=i;
				}
			}
			textOrthoAutoFee.Text=_insPlan.OrthoAutoFeeBilled.ToStringNetFx();
			checkOrthoWaitDays.Checked=_insPlan.OrthoAutoClaimDaysWait > 0;
			if(_procedureCodeOrthoAuto==null) {
				textOrthoAutoProc.Text=ProcedureCodes.GetProcCode(PrefC.GetLong(PrefName.OrthoAutoProcCodeNum)).ProcCode +" ("+ Lan.g(this,"Default")+")";
			}
			else {
				textOrthoAutoProc.Text=_procedureCodeOrthoAuto.ProcCode;
			}
			SetEnabledOrtho();
		}

		private void SetEnabledOrtho() {
			if(!Security.IsAuthorized(EnumPermType.InsPlanOrthoEdit,true)) {
				//Disable every control within the Ortho tab.
				for(int i=0;i<panelOrtho.Controls.Count;i++) {
					ODException.SwallowAnyException(() => { panelOrtho.Controls[i].Enabled=false; });
				}
				return;
			}
			if(comboOrthoClaimType.SelectedIndex==(int)OrthoClaimType.InitialPlusPeriodic) {
				comboOrthoAutoProcPeriod.Enabled=true;
				checkOrthoWaitDays.Enabled=true;
				labelAutoOrthoProcPeriod.Enabled=true;
				butPickOrthoProc.Enabled=true;
				labelOrthoAutoFee.Enabled=true;
				textOrthoAutoFee.Enabled=true;
				butDefaultAutoOrthoProc.Enabled=true;
			}
			else {
				comboOrthoAutoProcPeriod.Enabled=false;
				checkOrthoWaitDays.Checked=false;
				checkOrthoWaitDays.Enabled=false;
				labelAutoOrthoProcPeriod.Enabled=false;
				butPickOrthoProc.Enabled=false;
				labelOrthoAutoFee.Enabled=false;
				textOrthoAutoFee.Enabled=false;
				butDefaultAutoOrthoProc.Enabled=false;
			}
			if(comboOrthoClaimType.SelectedIndex==-1) {
				comboOrthoClaimType.SelectedIndex=0;
			}
			if(comboOrthoAutoProcPeriod.SelectedIndex==-1) {
				comboOrthoAutoProcPeriod.SelectedIndex=0;
			}	
		}

		///<summary>Uses PlanCur to fill out the information on the form.  Called once on startup and also if user picks a plan from template list.  This does not fill from SubCur, unlike FillPlanCurFromForm().</summary>
		private void FillFormWithPlanCur(bool isPicked) {
			Cursor=Cursors.WaitCursor;
			textEmployer.Text=Employers.GetName(_insPlan.EmployerNum);
			_employerNameCur=textEmployer.Text;
			textGroupName.Text=_insPlan.GroupName;
			textGroupNum.Text=_insPlan.GroupNum;
			textBIN.Text=_insPlan.RxBIN;//also when it is hidden: it is saved with the plan
			if(!PrefC.GetBool(PrefName.ShowFeatureEhr)) {
				labelBIN.Visible=false;
				textBIN.Visible=false;
			}
			textDivisionNo.Text=_insPlan.DivisionNo;//only visible in Canada
			textTrojanID.Text=_insPlan.TrojanID;
			comboPlanType.Items.Clear();
			//Items must be added in the same order in which they are listed in InsPlanTypeComboItem.
			comboPlanType.Items.Add(Lan.g(this,"Category Percentage"));
			comboPlanType.Items.Add(Lan.g(this,"PPO Percentage"));
			comboPlanType.Items.Add(Lan.g(this,"PPO Fixed Benefit"));
			comboPlanType.Items.Add(Lan.g(this,"Medicaid or Flat Co-pay"));
			//Capitation must always be last, since it is sometimes hidden.
			if(!PrefC.GetBool(PrefName.EasyHideCapitation)) {
				comboPlanType.Items.Add(Lan.g(this,"Capitation"));
				if(_insPlan.PlanType=="c") {
					comboPlanType.SelectedIndex=(int)InsPlanTypeComboItem.Capitation;
				}
			}
			if(_insPlan.PlanType=="") {
				comboPlanType.SelectedIndex=(int)InsPlanTypeComboItem.CategoryPercentage;
			}
			if(_insPlan.PlanType=="p") {
				comboPlanType.SelectedIndex=(int)InsPlanTypeComboItem.PPO;
				FeeSched feeSchedCopay=FeeScheds.GetFirstOrDefault(x => x.FeeSchedNum==_insPlan.CopayFeeSched 
					&& x.FeeSchedType==FeeScheduleType.FixedBenefit);
				if(feeSchedCopay!=null) {
					comboPlanType.SelectedIndex=(int)InsPlanTypeComboItem.PPOFixedBenefit;
				}
			}
			if(_insPlan.PlanType=="f") {
				comboPlanType.SelectedIndex=(int)InsPlanTypeComboItem.MedicaidOrFlatCopay;
			}
			_insPlanTypeComboItemSelected=PIn.Enum<InsPlanTypeComboItem>(comboPlanType.SelectedIndex);
			checkAlternateCode.Checked=_insPlan.UseAltCode;
			checkCodeSubst.Checked=_insPlan.CodeSubstNone;
			checkPpoSubWo.Checked=_insPlan.HasPpoSubstWriteoffs;
			checkIsMedical.Checked=_insPlan.IsMedical;
			if(!PrefC.GetBool(PrefName.ShowFeatureMedicalInsurance)) {
				checkIsMedical.Visible=false;//This line prevents most users from modifying the Medical Insurance checkbox by accident, because most offices are dental only.
				labelMedicalInsurance.Visible=false;
			}
			checkClaimsUseUCR.Checked=_insPlan.ClaimsUseUCR;
			if(IsNewPlan && _insPlan.PlanType=="" && PrefC.GetBool(PrefName.InsDefaultShowUCRonClaims) && !isPicked) {
				checkClaimsUseUCR.Checked=true;
			}
			if(IsNewPlan && !PrefC.GetBool(PrefName.InsDefaultAssignBen) && !isPicked) {
				checkAssign.Checked=false;
			}
			checkIsHidden.Checked=_insPlan.IsHidden;
			checkShowBaseUnits.Checked=_insPlan.ShowBaseUnits;
			comboFeeSched.Items.Clear();
			comboFeeSched.Items.AddNone<FeeSched>();
			comboFeeSched.Items.AddList(_listFeeSchedsStandard,x=>x.Description);
			comboFeeSched.SetSelectedKey<FeeSched>(_insPlan.FeeSched,x=>x.FeeSchedNum,x=>FeeScheds.GetDescription(x));
			comboClaimForm.Items.Clear();
			for(int i=0;i<_listClaimForms.Count;i++) {
				//The default claim form will always show even if hidden.
				if(_listClaimForms[i].IsHidden && _listClaimForms[i].ClaimFormNum!=_insPlan.ClaimFormNum && _listClaimForms[i].ClaimFormNum!=PrefC.GetLong(PrefName.DefaultClaimForm)) {
					continue;
				}
				string descript=_listClaimForms[i].Description;
				if(_listClaimForms[i].IsHidden) {
					descript+= " (hidden)";
				}
				comboClaimForm.Items.Add(descript,_listClaimForms[i]);
				if(_listClaimForms[i].ClaimFormNum==_insPlan.ClaimFormNum) {
					comboClaimForm.SelectedIndex=comboClaimForm.Items.Count-1;
				}
			}
			if(comboClaimForm.SelectedIndex==-1) {//Select the default claim form if no selection (always for new plans)
				comboClaimForm.SetSelectedKey<ClaimForm>(PrefC.GetLong(PrefName.DefaultClaimForm), x => x.ClaimFormNum);
			}
			FillComboCoPay();
			comboOutOfNetwork.Items.Clear();
			comboOutOfNetwork.Items.AddNone<FeeSched>();
			comboOutOfNetwork.Items.AddList(_listFeeSchedsOutOfNetwork,x=>x.Description);
			comboOutOfNetwork.SetSelectedKey<FeeSched>(_insPlan.AllowedFeeSched,x=>x.FeeSchedNum,x=>FeeScheds.GetDescription(x));
			comboManualBlueBook.Items.Clear();
			comboManualBlueBook.Items.AddNone<FeeSched>();
			comboManualBlueBook.Items.AddList(_listFeeSchedsManualBlueBook,x => x.Description);
			comboManualBlueBook.SetSelectedKey<FeeSched>(_insPlan.ManualFeeSchedNum,x => x.FeeSchedNum,x=>FeeScheds.GetDescription(x));
			comboCobRule.Items.Clear();
			for(int i=0;i<Enum.GetNames(typeof(EnumCobRule)).Length;i++) {
				comboCobRule.Items.Add(Lan.g("enumEnumCobRule",Enum.GetNames(typeof(EnumCobRule))[i]));
			}
			comboCobRule.SelectedIndex=(int)_insPlan.CobRule;			
			long selectedFilingCodeNum=_insPlan.FilingCode;
			if(_isBlankPlan && comboFilingCode.GetSelected<InsFilingCode>()!=null) {//a plan picked has its own
				selectedFilingCodeNum=comboFilingCode.GetSelected<InsFilingCode>().InsFilingCodeNum;
			}
			comboFilingCode.Items.Clear();
			for(int i=0;i<_listInsFilingCodes.Count;i++) {
				comboFilingCode.Items.Add(_listInsFilingCodes[i].Descript, _listInsFilingCodes[i]);
				if(_listInsFilingCodes[i].InsFilingCodeNum==selectedFilingCodeNum) {
					comboFilingCode.SelectedIndex=i;
				}
			}
			FillComboFilingSubtype(selectedFilingCodeNum);
			comboBillType.Items.Clear();
			comboBillType.Items.AddDefNone();
			comboBillType.Items.AddDefs(Defs.GetDefsForCategory(DefCat.BillingTypes,true));
			comboBillType.SetSelectedDefNum(_insPlan.BillingType); 
			comboExclusionFeeRule.Items.Clear();
			comboExclusionFeeRule.Items.AddEnums<ExclusionRule>();
			comboExclusionFeeRule.SetSelectedEnum(_insPlan.ExclusionFeeRule);
			comboBoxZeroWriteOffsOnAnnualMaxLimitation.Items.Clear();
			comboBoxZeroWriteOffsOnAnnualMaxLimitation.Items.AddList(Enum.GetValues(typeof(YN)).Cast<YN>(),(input)=>{ return input==YN.Unknown?"Default":input.GetDescription();});
			comboBoxZeroWriteOffsOnAnnualMaxLimitation.SetSelected((int)_insPlan.InsPlansZeroWriteOffsOnAnnualMaxOverride);
			comboZeroWriteOffsOnLimitationOrAging.Items.Clear();
			comboZeroWriteOffsOnLimitationOrAging.Items.AddList(Enum.GetValues(typeof(YN)).Cast<YN>(),(input)=>{ return input==YN.Unknown?"Default":input.GetDescription();});
			comboZeroWriteOffsOnLimitationOrAging.SetSelectedEnum((int)_insPlan.InsPlansZeroWriteOffsOnFreqOrAgingOverride);
			textPerVisitPatAmount.Text=_insPlan.PerVisitPatAmount.ToStringNetFx("f");
			textPerVisitInsAmount.Text=_insPlan.PerVisitInsAmount.ToStringNetFx("f");
			FillCarrier(_insPlan.CarrierNum);
			if(!Security.IsAuthorized(EnumPermType.CarrierCreate,true)) {
				textCarrier.Enabled=false;
				textPhone.Enabled=false;
				textAddress.Enabled=false;
				textAddress2.Enabled=false;
				textCity.Enabled=false;
				textState.Enabled=false;
				textZip.Enabled=false;
				textElectID.Enabled=false;
				butSearch.Enabled=false;
				comboSendElectronically.Enabled=false;
			}
			ShowOtherSubscribers();
			textPlanNote.Text=_insPlan.PlanNote;
			textPlanFlag.Text=_insPlan.CanadianPlanFlag;
			checkIsPMP.Checked=!string.IsNullOrEmpty(_insPlan.CanadianPlanFlag);
			textCanadianDiagCode.Text=_insPlan.CanadianDiagnosticCode;
			textCanadianInstCode.Text=_insPlan.CanadianInstitutionCode;
			checkDontVerify.Checked=_insPlan.HideFromVerifyList;
			checkUseBlueBook.Checked=_insPlan.IsBlueBookEnabled;
			//Only show a date if this insurance has ever been verified. Else empty: a plan picked must not show the date of the plan before it.
			textDateLastVerifiedBenefits.Text=_insPlanEditData.DateBenefitsVerified.Year>1880 ? _insPlanEditData.DateBenefitsVerified.ToShortDateString() : "";
			_dateTimeInsPlanLastVerified=PIn.Date(textDateLastVerifiedBenefits.Text);
			//if(PlanCur.BenefitNotes=="") {
			//	butBenefitNotes.Enabled=false;
			//}
			Cursor=Cursors.Default;
		}

		private List<FeeSched> GetFilteredCopayFeeSched(List<FeeSched> listFeeSchedCopays) {
			if(_insPlanTypeComboItemSelected==InsPlanTypeComboItem.PPOFixedBenefit) {
				labelCopayFeeSched.Text=Lan.g(this,"Fixed Benefit Amounts");
			}
			else {
				labelCopayFeeSched.Text=Lan.g(this,"Patient Co-pay Amounts");
			}
			List<FeeSched> listFeeSchedFiltered=new List<FeeSched>();
			for(int i=0;i<listFeeSchedCopays.Count;i++) {
				if(!IsFixedBenefitMismatch(listFeeSchedCopays[i])) {
					listFeeSchedFiltered.Add(listFeeSchedCopays[i].Copy());
				}
			}
			return listFeeSchedFiltered;
		}

		private void butOtherSubscribers_Click(object sender,EventArgs e) {
			using FormSubscribersList formSubscribersList=new FormSubscribersList();
			formSubscribersList.InsPlanCur = _insPlan;
			formSubscribersList.InsSubCur = _insSub;
			formSubscribersList.ShowDialog();
		}
		
		///<summary>Fills the carrier fields on the form based on the specified carrierNum.</summary>
		private void FillCarrier(long carrierNum) {
			_carrier=Carriers.GetCarrier(carrierNum);
			textCarrier.Text=_carrier.CarrierName;
			textPhone.Text=_carrier.Phone;
			textAddress.Text=_carrier.Address;
			textAddress2.Text=_carrier.Address2;
			textCity.Text=_carrier.City;
			textState.Text=_carrier.State;
			textZip.Text=_carrier.Zip;
			textElectID.Text=_carrier.ElectID;
			_electIdCur=textElectID.Text;
			FillPayor();
			comboSendElectronically.SetSelectedEnum(_carrier.NoSendElect);
		}

		private string GetSecurityLogMessage(Carrier carrierNew,Carrier carrierOld) {
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.AppendLine("Carrier changes:");
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.CarrierName,carrierOld.CarrierName,"name"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.Phone,carrierOld.Phone,"phone"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.Address,carrierOld.Address,"address"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.Address2,carrierOld.Address2,"address2"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.City,carrierOld.City,"city"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.State,carrierOld.State,"state"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.Zip,carrierOld.Zip,"zip"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.ElectID,carrierOld.ElectID,"electID"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.NoSendElect.ToString(),carrierOld.NoSendElect.ToString(),"send electronically"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.CobInsPaidBehaviorOverride.ToString(),carrierOld.CobInsPaidBehaviorOverride.ToString(),"send paid by other insurance"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.EraAutomationOverride.ToString(),carrierOld.EraAutomationOverride.ToString(),"ERA automation"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.OrthoInsPayConsolidate.ToString(),carrierOld.OrthoInsPayConsolidate.ToString(),"consolidate ortho ins payments"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.CarrierGroupName.ToString(),carrierOld.CarrierGroupName.ToString(),"carrier group"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.IsHidden.ToString(),carrierOld.IsHidden.ToString(),"is hidden"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.TrustedEtransFlags.ToString(),carrierOld.TrustedEtransFlags.ToString(),"is trusted"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.IsCDA.ToString(),carrierOld.IsCDA.ToString(),"is CDA"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.ApptTextBackColor.ToString(),carrierOld.ApptTextBackColor.ToString(),"text back color"));
			stringBuilder.Append(SecurityLogMessageHelper(carrierNew.IsCoinsuranceInverted.ToString(),carrierOld.IsCoinsuranceInverted.ToString(),"import benefit coinsurance inverted"));
			return stringBuilder.ToString();
		}

		private string SecurityLogMessageHelper(string newVal,string oldVal,string colVal) {
			if(oldVal!=newVal) {
				return $"Carrier {colVal} changed from '{oldVal}' to '{newVal}'\r\n";
			}
			return "";
		}

		///<summary>Only called from FillCarrier and textElectID_Validating. Fills comboElectIDdescript as appropriate.</summary>
		private void FillPayor() {
			//textElectIDdescript.Text=ElectIDs.GetDescript(textElectID.Text);
			if(OpenPmsApiPayerList.IsApiDentalClearinghouse()) {
				_=FillPayorFromApiAsync(textElectID.Text);//PAYERS-ONE: the API's payers, read off the UI thread
				return;
			}
			FillPayorNames(ElectIDs.GetDescripts(textElectID.Text));
		}

		///<summary>PAYERS-ONE (docs/specs/consistency-fixes.md, section 5): the names of the API's payers holding the electronic ID, read off the UI
		///thread; electid's when the API does not answer. A read finished after the ID changed again is dropped.</summary>
		private async System.Threading.Tasks.Task FillPayorFromApiAsync(string payerId) {
			FillPayorNames(new List<string>());
			if(payerId.Trim()=="") {
				return;
			}
			List<string> listPayorNames;
			try {
				OpenPmsDentalBusiness.Api.Clearinghouse.ClearinghouseApiClient clearinghouseApiClient=OpenPmsApiClaimsToSend.CreateClient();
				listPayorNames=await System.Threading.Tasks.Task.Run(() => OpenPmsApiPayerList.ReadPayerNames(clearinghouseApiClient,payerId,ElectIDs.GetDescripts));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("PAYERS-ONE: the payer names could not be read: "+ex.GetType().Name);
				return;
			}
			if(IsDisposed || textElectID.Text!=payerId) {
				return;
			}
			FillPayorNames(listPayorNames);
		}

		private void FillPayorNames(List<string> listPayorNames) {
			comboElectIDdescript.Items.Clear();
			if(listPayorNames.Count>1) {
				comboElectIDdescript.Items.Add("multiple payors use this ID");
			}
			for(int i=0;i<listPayorNames.Count;i++) {
				comboElectIDdescript.Items.Add(listPayorNames[i]);
			}
			if(listPayorNames.Count>0) {
				comboElectIDdescript.SelectedIndex=0;
			}
		}

		private void comboElectIDdescript_SelectedIndexChanged(object sender,System.EventArgs e) {
			if(comboElectIDdescript.Items.Count>0) {
				comboElectIDdescript.SelectedIndex=0;//always show the first item in the list
			}
		}

		private void comboPlanType_SelectionChangeCommitted(object sender,System.EventArgs e) {
			//MessageBox.Show(InsPlans.Cur.PlanType+","+listPlanType.SelectedIndex.ToString());
			if((_insPlan.PlanType=="" || _insPlan.PlanType=="p")
				&& comboPlanType.SelectedIndex.In((int)InsPlanTypeComboItem.MedicaidOrFlatCopay,(int)InsPlanTypeComboItem.Capitation)) 
			{
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"This will clear all percentages. Continue?")) {
					comboPlanType.SelectedIndex=(int)_insPlanTypeComboItemSelected;//Undo the selection change.
					return;
				}
				//Loop through the list backwards so i will be valid.
				for(int i=_listBenefits.Count-1;i>=0;i--) {
					if(((Benefit)_listBenefits[i]).BenefitType==InsBenefitType.CoInsurance) {
						_listBenefits.RemoveAt(i);
					}
				}
				//benefitList=new ArrayList();
				FillBenefits();
			}
			else if(comboPlanType.SelectedIndex==(int)InsPlanTypeComboItem.PPOFixedBenefit) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"This will set all percentages to 100%. Continue?")) {
					comboPlanType.SelectedIndex=(int)_insPlanTypeComboItemSelected;//Undo the selection change.
					return;
				}
				for(int i=0;i<_listBenefits.Count;i++) {
					if(_listBenefits[i].BenefitType==InsBenefitType.CoInsurance) {
						_listBenefits[i].Percent=100;
					}
				}
				FillBenefits();
			}
			InsPlanTypeComboItem InsPlanTypeComboItemPrevSelection=_insPlanTypeComboItemSelected;
			_insPlanTypeComboItemSelected=PIn.Enum<InsPlanTypeComboItem>(comboPlanType.SelectedIndex);
			switch(_insPlanTypeComboItemSelected) {
				case InsPlanTypeComboItem.CategoryPercentage:
					_insPlan.PlanType="";
					if(PrefC.GetEnum<AllowedFeeSchedsAutomate>(PrefName.AllowedFeeSchedsAutomate)==AllowedFeeSchedsAutomate.BlueBook) {
						checkUseBlueBook.Visible=true; //Only show checkbox if Blue Book is enabled.
					}
					break;
				case InsPlanTypeComboItem.PPO:
				case InsPlanTypeComboItem.PPOFixedBenefit:
					_insPlan.PlanType="p";
					checkUseBlueBook.Visible=false;
					break;
				case InsPlanTypeComboItem.MedicaidOrFlatCopay:
					_insPlan.PlanType="f";
					checkUseBlueBook.Visible=false;
					break;
				case InsPlanTypeComboItem.Capitation:
					_insPlan.PlanType="c";
					checkUseBlueBook.Visible=false;
					break;
				default:
					break;
			}
			SetAllowedFeeScheduleControls();
			if(PrefC.GetBool(PrefName.InsDefaultShowUCRonClaims)) {//otherwise, no automation on this field.
				if(_insPlan.PlanType=="") {
					checkClaimsUseUCR.Checked=true;
				}
				else {
					checkClaimsUseUCR.Checked=false;
				}
			}
			if(InsPlanTypeComboItemPrevSelection!=_insPlanTypeComboItemSelected//Selection has actually changed
				&& (InsPlanTypeComboItemPrevSelection==InsPlanTypeComboItem.PPOFixedBenefit || _insPlanTypeComboItemSelected==InsPlanTypeComboItem.PPOFixedBenefit))//Is or was Fixed Benefit
			{
				//Fix the comboCopay list to match the new selection type if changing to or from PPO Fixed Benefits only.
				//Changing between non-fixed benefit types shouldn't refill the list because that will try to change the current selection
				FillComboCoPay();
			}
		}

		///<summary></summary>
		private bool IsFixedBenefitMismatch(FeeSched feeSched) {
			if(feeSched is null) {
				return false;
			}			
			bool isFixedBenefitSched=(feeSched.FeeSchedType==FeeScheduleType.FixedBenefit);
			bool isFixedBenefitPlanType=(_insPlanTypeComboItemSelected==InsPlanTypeComboItem.PPOFixedBenefit);
			return(isFixedBenefitPlanType!=isFixedBenefitSched);
		}

		// <summary>Helper function that returns true if text width is longer than controler width</summary>
		//private bool IsHorizontalScrollBarVisibleForListBox(System.Windows.Forms.ListBox listBox) {
		//	if(!listBox.HorizontalScrollbar) {
		//		return false;
		//	}
		//	for(int i=0;i<listBox.Items.Count;i++) {
		//		int textWidth=TextRenderer.MeasureText(listBox.Items[i].ToString(),listBox.Font).Width;
		//		if(textWidth>listBox.Width) {
		//			return true;
		//		}
		//	}
		//	return false;
		//}

		/// <summary>Calculates the list box height and returns the value</summary>
		private int CalculateListBoxHeight<T>(UI.ListBox listBox, List<T> listItems) {
			//int horizontalScrollBarHeight=0;
			//if(IsHorizontalScrollBarVisibleForListBox(listBox)) {
			//	horizontalScrollBarHeight=17;
			//}
			//FB-4d (docs/specs/fb4-revisions.md, section 5): the list's own row height. Open Dental's 13 pixels a row fit its old font; the list's
			//rows are taller since UI-2, so one match showed half a row and the suggestions looked missing.
			int h=listBox.GetHeightForItems(listItems.Count);
			if(h > ClientSize.Height-listBox.Top) {
				h=ClientSize.Height-listBox.Top;
			}
			return h;
		}

		private void FillComboCoPay() {
			List<FeeSched> listFilteredCopayFeeSched=GetFilteredCopayFeeSched(_listFeeSchedsCopay);
			comboCopay.Items.Clear();
			comboCopay.Items.AddNone<FeeSched>();
			comboCopay.Items.AddList(listFilteredCopayFeeSched,x=>x.Description);
			comboCopay.SetSelectedKey<FeeSched>(_insPlan.CopayFeeSched,x=>x.FeeSchedNum,x=>FeeScheds.GetDescription(x));
		}

		private void butAdjAdd_Click(object sender,System.EventArgs e) {
			ClaimProc claimProc=ClaimProcs.CreateInsPlanAdjustment(_patPlan.PatNum,_insPlan.PlanNum,_insSub.InsSubNum);
			using FormInsAdj formInsAdj=new FormInsAdj(claimProc);
			formInsAdj.IsNew=true;
			formInsAdj.ShowDialog();
			RefreshAdjustments();
		}

		private void butHistory_Click(object sender,EventArgs e) {
			using FormInsHistSetup formInsHistSetup=new FormInsHistSetup(_patPlan.PatNum,_insSub);
			if(formInsHistSetup.ShowDialog()==DialogResult.Cancel) {
				return;
			}
			_didAddInsHistCP=true;
		}

		private void listAdj_DoubleClick(object sender,System.EventArgs e) {
			if(listAdj.SelectedIndex==-1) {
				return;
			}
			ClaimProc claimProc=null;
			if(!TryRead(() => claimProc=InsPlanEditData.GetToEdit((ClaimProc)_arrayListAdj[listAdj.SelectedIndex]))) {
				return;
			}
			using FormInsAdj formInsAdj=new FormInsAdj(claimProc);
			formInsAdj.ShowDialog();
			RefreshAdjustments();
		}

		///<summary>Button not visible if SubCur=null, editing from big list.</summary>
		private void butPick_Click(object sender,EventArgs e) {
			if(!IsNewPlan && !Security.IsAuthorized(EnumPermType.InsPlanPickListExisting,true)) {
				MsgBox.Show(this,"Permission required: 'Change existing Ins Plan using Pick From List'.\r\n"
					+"Alternatively, the Ins Plan can be dropped and a new plan may be added.");
				return;
			}
			FrmInsPlanSelect frmInsPlanSelect=new FrmInsPlanSelect();
			frmInsPlanSelect.empText=textEmployer.Text;
			frmInsPlanSelect.carrierText=textCarrier.Text;
			frmInsPlanSelect.ShowDialog();
			if(!frmInsPlanSelect.IsDialogOK) {
				return;
			}
			if(!IsNewPlan && !MsgBox.Show(this,MsgBoxButtons.OKCancel,"Are you sure you want to use the selected plan?  You should NOT use this if the patient is changing insurance.  Use the Drop button instead.")) {
				return;
			}
			bool isBlankPlan=frmInsPlanSelect.InsPlanSelected.PlanNum==0;
			//The plan picked with all that the window shows of it. After Blank that is the plan the window opened on: it is the one that is saved over.
			long planNumRead=isBlankPlan ? _insPlanOld.PlanNum : frmInsPlanSelect.InsPlanSelected.PlanNum;
			InsPlanEditData insPlanEditData=null;
			if(!TryRead(() => insPlanEditData=InsPlanEditData.Read(new InsPlanEditKeys(planNumRead,_insSub?.InsSubNum??0,_patPlan?.PatPlanNum??0)))) {
				return;
			}
			if(insPlanEditData.Plan==null) {
				MsgBox.Show(this,TEXT_GONE);
				return;
			}
			ShowPicked(insPlanEditData,isBlankPlan);
		}

		///<summary>The plan picked, with everything that the window shows of it: whatever stayed from the plan before would be saved into this one, for everybody on it.</summary>
		private void ShowPicked(InsPlanEditData insPlanEditData,bool isBlankPlan) {
			_insPlanEditData=insPlanEditData;
			_isBlankPlan=isBlankPlan;
			if(_isBlankPlan) {//user clicked Blank
				_insPlan=new InsPlan();
				_insPlan.PlanNum=_insPlanOld.PlanNum;
				textInsPlanNum.Text=_insPlan.PlanNum.ToString();
			}
			else {//user selected an existing plan
				_insPlan=insPlanEditData.Plan;
				textInsPlanNum.Text=_insPlan.PlanNum.ToString();
			}
			FillFormWithPlanCur(true);
			if(_isBlankPlan) {//user clicked blank
				_listBenefits=new List<Benefit>();
			}
			else {//user selected an existing plan
				_listBenefits=insPlanEditData.Benefits.Select(x => x.Copy()).ToList();
			}
			FillBenefits();
			//_listBenefitsOld is always what the database has for the plan now shown, so that only changes made after this point are saved. After Blank that
			//is the plan the window opened on, whose benefits are then deleted; it must not be a plan picked before Blank.
			_listBenefitsOld=insPlanEditData.Benefits.Select(x => x.Copy()).ToList();
			_listSubstitutionLinks=null;//those of the plan shown before
			_listSubstitutionLinksOld=null;
			_insPlanOriginal=_insPlan.Copy();
			BesideProgram_KeepPlanStamp(insPlanEditData.Plan.SecDateTEdit);//FB-2d-2: the picked plan's stamp
			_procedureCodeOrthoAuto=_insPlan.OrthoAutoProcCodeNumOverride==0 ? null : ProcedureCodes.GetProcCode(_insPlan.OrthoAutoProcCodeNumOverride);
			FillOrtho();
			//PlanNumOriginal is NOT reset here.
			//It's now similar to if we'd just opened a new form, except for SubCur still needs to be changed.
		}

		private void textEmployer_KeyUp(object sender,System.Windows.Forms.KeyEventArgs e) {
			//key up is used because that way it will trigger AFTER the textBox has been changed.
			if(e.KeyCode==Keys.Return) {
				_listBoxEmps.Visible=false;
				textGroupName.Focus();
				return;
			}
			if(textEmployer.Text=="") {
				_listBoxEmps.Visible=false;
				return;
			}
			if(e.KeyCode==Keys.Down) {
				if(_listBoxEmps.Items.Count==0) {
					return;
				}
				if(_listBoxEmps.SelectedIndex==-1) {
					_listBoxEmps.SelectedIndex=0;
					textEmployer.Text=_listBoxEmps.SelectedItem.ToString();
				}
				else if(_listBoxEmps.SelectedIndex==_listBoxEmps.Items.Count-1) {
					_listBoxEmps.SelectedIndex=-1;
					textEmployer.Text=_stringEmpOriginal;
				}
				else {
					_listBoxEmps.SelectedIndex++;
					textEmployer.Text=_listBoxEmps.SelectedItem.ToString();
				}
				textEmployer.SelectionStart=textEmployer.Text.Length;
				return;
			}
			if(e.KeyCode==Keys.Up) {
				if(_listBoxEmps.Items.Count==0) {
					return;
				}
				if(_listBoxEmps.SelectedIndex==-1) {
					_listBoxEmps.SelectedIndex=_listBoxEmps.Items.Count-1;
					textEmployer.Text=_listBoxEmps.SelectedItem.ToString();
				}
				else if(_listBoxEmps.SelectedIndex==0) {
					_listBoxEmps.SelectedIndex=-1;
					textEmployer.Text=_stringEmpOriginal;
				}
				else {
					_listBoxEmps.SelectedIndex--;
					textEmployer.Text=_listBoxEmps.SelectedItem.ToString();
				}
				textEmployer.SelectionStart=textEmployer.Text.Length;
				return;
			}
			if(textEmployer.Text.Length==1) {
				textEmployer.Text=textEmployer.Text.ToUpper();
				textEmployer.SelectionStart=1;
			}
			_stringEmpOriginal=textEmployer.Text;//the original text is preserved when using up and down arrows
			_listBoxEmps.Items.Clear();
			List<Employer> listEmployersSimilar=Employers.GetSimilarNames(textEmployer.Text);
			for(int i=0;i<listEmployersSimilar.Count;i++) {
				_listBoxEmps.Items.Add(listEmployersSimilar[i].EmpName);
			}
			int height=CalculateListBoxHeight<Employer>(_listBoxEmps,listEmployersSimilar);
			LayoutManager.MoveSize(_listBoxEmps,new Size(_listBoxEmps.Width,height));
			_listBoxEmps.Visible=true;
		}

		private void textEmployer_Leave(object sender,System.EventArgs e) {
			if(_isMouseInListEmps) {
				return;
			}
			_listBoxEmps.Visible=false;
		}

		private void listBoxEmps_Click(object sender,System.EventArgs e) {
			if(_listBoxEmps.SelectedItem==null) {
				return;
			}
			textEmployer.Text=_listBoxEmps.SelectedItem.ToString();
			textEmployer.Focus();
			textEmployer.SelectionStart=textEmployer.Text.Length;
			_listBoxEmps.Visible=false;
		}

		private void listBoxEmps_DoubleClick(object sender,System.EventArgs e) {
			//no longer used
			if(_listBoxEmps.SelectedIndex==-1) {
				return;
			}
			textEmployer.Text=_listBoxEmps.SelectedItem.ToString();
			textEmployer.Focus();
			textEmployer.SelectionStart=textEmployer.Text.Length;
			_listBoxEmps.Visible=false;
		}

		private void listBoxEmps_MouseEnter(object sender,System.EventArgs e) {
			_isMouseInListEmps=true;
		}

		private void listBoxEmps_MouseLeave(object sender,System.EventArgs e) {
			_isMouseInListEmps=false;
		}

		private void butPickCarrier_Click(object sender,EventArgs e) {
			using FormCarriers formCarriers=new FormCarriers();
			formCarriers.IsSelectMode=true;
			formCarriers.ShowDialog();
			if(formCarriers.DialogResult!=DialogResult.OK) {
				return;
			}
			FillCarrier(formCarriers.CarrierSelected.CarrierNum);
		}

		private void textCarrier_KeyUp(object sender,System.Windows.Forms.KeyEventArgs e) {
			if(e.KeyCode==Keys.Return) {
				if(_listBoxCarriers.SelectedIndex==-1) {
					textPhone.Focus();
				}
				else {
					FillCarrier(_listCarriersSimilar[_listBoxCarriers.SelectedIndex].CarrierNum);
					_listBoxCarriers.SelectedIndex=-1;//as in textCarrier_Leave
					textCarrier.Focus();
					textCarrier.SelectionStart=textCarrier.Text.Length;
				}
				_listBoxCarriers.Visible=false;
				return;
			}
			if(textCarrier.Text=="") {
				_listBoxCarriers.Visible=false;
				return;
			}
			if(e.KeyCode==Keys.Down) {
				if(_listBoxCarriers.Items.Count==0) {
					return;
				}
				if(_listBoxCarriers.SelectedIndex==-1) {
					_listBoxCarriers.SelectedIndex=0;
					textCarrier.Text=_listCarriersSimilar[_listBoxCarriers.SelectedIndex].CarrierName;
				}
				else if(_listBoxCarriers.SelectedIndex==_listBoxCarriers.Items.Count-1) {
					_listBoxCarriers.SelectedIndex=-1;
					textCarrier.Text=_carrierOriginal;
				}
				else {
					_listBoxCarriers.SelectedIndex++;
					textCarrier.Text=_listCarriersSimilar[_listBoxCarriers.SelectedIndex].CarrierName;
				}
				textCarrier.SelectionStart=textCarrier.Text.Length;
				return;
			}
			if(e.KeyCode==Keys.Up) {
				if(_listBoxCarriers.Items.Count==0) {
					return;
				}
				if(_listBoxCarriers.SelectedIndex==-1) {
					_listBoxCarriers.SelectedIndex=_listBoxCarriers.Items.Count-1;
					textCarrier.Text=_listCarriersSimilar[_listBoxCarriers.SelectedIndex].CarrierName;
				}
				else if(_listBoxCarriers.SelectedIndex==0) {
					_listBoxCarriers.SelectedIndex=-1;
					textCarrier.Text=_carrierOriginal;
				}
				else {
					_listBoxCarriers.SelectedIndex--;
					textCarrier.Text=_listCarriersSimilar[_listBoxCarriers.SelectedIndex].CarrierName;
				}
				textCarrier.SelectionStart=textCarrier.Text.Length;
				return;
			}
			if(textCarrier.Text.Length==1) {
				textCarrier.Text=textCarrier.Text.ToUpper();
				textCarrier.SelectionStart=1;
			}
			_carrierOriginal=textCarrier.Text;//the original text is preserved when using up and down arrows
			_listBoxCarriers.Items.Clear();
			_listCarriersSimilar=Carriers.GetSimilarNames(textCarrier.Text);
			for(int i=0;i<_listCarriersSimilar.Count;i++) {
				_listBoxCarriers.Items.Add(_listCarriersSimilar[i].CarrierName+", "
					+_listCarriersSimilar[i].Phone+", "
					+_listCarriersSimilar[i].Address+", "
					+_listCarriersSimilar[i].Address2+", "
					+_listCarriersSimilar[i].City+", "
					+_listCarriersSimilar[i].State+", "
					+_listCarriersSimilar[i].Zip);
			}
			int height=CalculateListBoxHeight<Carrier>(_listBoxCarriers,_listCarriersSimilar);
			LayoutManager.MoveSize(_listBoxCarriers,new Size(_listBoxCarriers.Width,height));
			_listBoxCarriers.Visible=true;
		}

		private void textCarrier_Leave(object sender,System.EventArgs e) {
			if(_isMouseInListCarriers) {
				return;
			}
			//or if user clicked on a different text box.
			if(_listBoxCarriers.SelectedIndex!=-1) {
				FillCarrier(_listCarriersSimilar[_listBoxCarriers.SelectedIndex].CarrierNum);
				_listBoxCarriers.SelectedIndex=-1;//or leaving the box once more would put this carrier over an address or phone typed since
			}
			_listBoxCarriers.Visible=false;
		}

		private void listBoxCarriers_Click(object sender,System.EventArgs e) {
			if(_listBoxCarriers.SelectedIndex==-1) {
				return;
			}
			FillCarrier(_listCarriersSimilar[_listBoxCarriers.SelectedIndex].CarrierNum);
			_listBoxCarriers.SelectedIndex=-1;//as in textCarrier_Leave
			textCarrier.Focus();
			textCarrier.SelectionStart=textCarrier.Text.Length;
			_listBoxCarriers.Visible=false;
		}

		private void listBoxCarriers_DoubleClick(object sender,System.EventArgs e) {
			//no longer used
		}

		private void listBoxCarriers_MouseEnter(object sender,System.EventArgs e) {
			_isMouseInListCarriers=true;
		}

		private void listBoxCarriers_MouseLeave(object sender,System.EventArgs e) {
			_isMouseInListCarriers=false;
		}

		private void textAddress_TextChanged(object sender,System.EventArgs e) {
			if(textAddress.Text.Length==1) {
				textAddress.Text=textAddress.Text.ToUpper();
				textAddress.SelectionStart=1;
			}
		}

		private void textAddress2_TextChanged(object sender,System.EventArgs e) {
			if(textAddress2.Text.Length==1) {
				textAddress2.Text=textAddress2.Text.ToUpper();
				textAddress2.SelectionStart=1;
			}
		}

		private void textCity_TextChanged(object sender,System.EventArgs e) {
			if(textCity.Text.Length==1) {
				textCity.Text=textCity.Text.ToUpper();
				textCity.SelectionStart=1;
			}
		}

		private void textState_TextChanged(object sender,System.EventArgs e) {
			if(CultureInfo.CurrentCulture.Name=="en-US" //if USA or Canada, capitalize first 2 letters
				|| CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				if(textState.Text.Length==1 || textState.Text.Length==2) {
					textState.Text=textState.Text.ToUpper();
					textState.SelectionStart=2;
				}
			}
			else {
				if(textState.Text.Length==1) {
					textState.Text=textState.Text.ToUpper();
					textState.SelectionStart=1;
				}
			}
		}

		private void textElectID_Validating(object sender,System.ComponentModel.CancelEventArgs e) {
			if(textElectID.Text=="" || textElectID.Text==_electIdCur) {
				return;
			}
			if(CultureInfo.CurrentCulture.Name.Length>=4 && CultureInfo.CurrentCulture.Name.Substring(3)=="CA") {//en-CA or fr-CA
				if(!Regex.IsMatch(textElectID.Text,@"^[0-9]{6}$")) {
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Carrier ID should be six digits long.  Continue anyway?")) {
						textElectID.Text=_electIdCur;//They clicked Cancel, set it back to what it was.
						e.Cancel=true;
						return;
					}
				}
			}
			//else{//anyplace including Canada
			List<string> listElectIDs=ElectIDs.GetDescripts(textElectID.Text);
			//PAYERS-ONE: with the OpenPMS API as the dental clearinghouse a new ID is fine (the API makes its payer when its first claim is sent).
			if(listElectIDs.Count==0 && !OpenPmsApiPayerList.IsApiDentalClearinghouse()) {//if none found in the predefined list
				if(!Carriers.ElectIdInUse(textElectID.Text)) {
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Electronic ID not found. Continue anyway?")) {
						textElectID.Text=_electIdCur;//They clicked Cancel, set it back to what it was.
						e.Cancel=true;
						return;
					}
				}
			}
			_electIdCur=textElectID.Text;
			FillPayor();
			//}
		}
		
		private void butChange_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPlanChangeSubsc)) {
				return;
			}
			string reasonNot="";
			if(!TryRead(() => reasonNot=InsPlanEditData.GetReasonNotToChangeSubscriber(_insSub.InsSubNum))) {
				return;
			}
			if(reasonNot!="") {
				if(PrefC.GetBool(PrefName.SubscriberAllowChangeAlways)) {
					DialogResult dialogResult=MessageBox.Show(Lan.g(this,"Warning!  Do not change unless fixing database corruption.  ")+"\r\n"+reasonNot);
					if(dialogResult!=DialogResult.OK) {
						return;
					}
				}
				else {
					MessageBox.Show(Lan.g(this,"Not allowed to change.")+"\r\n"+reasonNot);
					return;
				}
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Change subscriber?  This should not normally be needed.")) {
				return;
			}
			Family family=null;
			if(!TryRead(() => family=InsPlanEditData.GetFamilyOfSubscriber(GetKeys(),_insSub.Subscriber))) {
				return;
			}
			FrmFamilyMemberSelect frmFamilyMemberSelect=new FrmFamilyMemberSelect(family,true);
			frmFamilyMemberSelect.ShowDialog();
			if(frmFamilyMemberSelect.IsDialogCancel) {
				return;
			}
			string subscriberName=family.GetPatient(frmFamilyMemberSelect.SelectedPatNum)?.GetNameLF();
			if(subscriberName==null && !TryRead(() => subscriberName=InsPlanEditData.GetSubscriberName(frmFamilyMemberSelect.SelectedPatNum))) {
				return;
			}
			_insSub.Subscriber=frmFamilyMemberSelect.SelectedPatNum;
			textSubscriber.Text=subscriberName;
			textSubscriberID.Text="";
		}

		private void CheckAssign_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPlanChangeAssign)) {
				checkAssign.Checked=!checkAssign.Checked;
			}
		}

		private void butSearch_Click(object sender,System.EventArgs e) {
			//PAYERS-ONE (docs/specs/consistency-fixes.md, section 5): with the OpenPMS API as the dental clearinghouse, picked from Clearinghouse Payers.
			if(OpenPmsApiPayerList.GetPayerListWindow(OpenPmsApiPayerList.IsApiDentalClearinghouse())==PayerListWindow.ClearinghousePayers) {
				using FormClearinghousePayers formClearinghousePayers=new FormClearinghousePayers();
				formClearinghousePayers.IsSelectMode=true;
				if(formClearinghousePayers.ShowDialog()!=DialogResult.OK) {
					return;
				}
				textElectID.Text=formClearinghousePayers.PayerIdSelected;
				_electIdCur=textElectID.Text;
				FillPayor();
				return;
			}
			using FormElectIDs formElectIDs=new FormElectIDs();
			formElectIDs.IsSelectMode=true;
			formElectIDs.ShowDialog();
			if(formElectIDs.DialogResult!=DialogResult.OK) {
				return;
			}
			textElectID.Text=formElectIDs.ElectIDSelected.PayorID;
			_electIdCur=textElectID.Text;
			FillPayor();
			//textElectIDdescript.Text=FormE.selectedID.CarrierName;
		}

		private void FillComboFilingSubtype(long selectedFilingCode) {
			comboFilingCodeSubtype.Items.Clear();
			List<InsFilingCodeSubtype> listInsFilingCodeSubtype=InsFilingCodeSubtypes.GetForInsFilingCode(selectedFilingCode);
			for(int i=0;i<listInsFilingCodeSubtype.Count;i++) {
				comboFilingCodeSubtype.Items.Add(listInsFilingCodeSubtype[i].Descript,listInsFilingCodeSubtype[i]);
				if(_insPlan.FilingCodeSubtype==listInsFilingCodeSubtype[i].InsFilingCodeSubtypeNum) {
					comboFilingCodeSubtype.SelectedIndex=i;
				}
			}
		}
		
		private void comboFilingCode_SelectionChangeCommitted(object sender,EventArgs e) {
			InsFilingCode insFilingCode=comboFilingCode.GetSelected<InsFilingCode>();
			if(insFilingCode==null) {
				return;
			}
			FillComboFilingSubtype(insFilingCode.InsFilingCodeNum);
		}

		private void comboBillType_SelectionChangeCommitted(object sender,EventArgs e) {
			_insPlan.BillingType=comboBillType.GetSelectedDefNum();
		}

		private void comboExclusionFeeRule_SelectionChangeCommitted(object sender,EventArgs e) {
			_insPlan.ExclusionFeeRule=(ExclusionRule)comboExclusionFeeRule.SelectedIndex;
		}

		private void butImportTrojan_Click(object sender,System.EventArgs e) {
			//If SubCur is null, this button is not visible to click.
			if(CovCats.GetForEbenCat(EbenefitCategory.Diagnostic)==null
				|| CovCats.GetForEbenCat(EbenefitCategory.RoutinePreventive)==null
				|| CovCats.GetForEbenCat(EbenefitCategory.Restorative)==null
				|| CovCats.GetForEbenCat(EbenefitCategory.Endodontics)==null
				|| CovCats.GetForEbenCat(EbenefitCategory.Periodontics)==null
				|| CovCats.GetForEbenCat(EbenefitCategory.Prosthodontics)==null
				|| CovCats.GetForEbenCat(EbenefitCategory.Crowns)==null
				|| CovCats.GetForEbenCat(EbenefitCategory.OralSurgery)==null
				|| CovCats.GetForEbenCat(EbenefitCategory.Orthodontics)==null) 
			{
				MsgBox.Show(this,"You must first set up your insurance categories with corresponding electronic benefit categories: Diagnostic,RoutinePreventive, Restorative, Endodontics, Periodontics, Crowns, OralSurgery, Orthodontics, and Prosthodontics");
				return;
			}
			string file="";
			if(ODBuild.IsDebug()) {
				file=@"C:\Trojan\ETW\Planout.txt";
			}
			else {
				RegistryKey registryKey=Trojan.OpenInstallRegistryKey();//The 32-bit registry view, where Trojan's installer writes it
				if(registryKey==null) {//dmg Unix OS will exit here.
					MessageBox.Show("Trojan not installed properly.");
					return;
				}
				//C:\ETW
				if(registryKey.GetValue("INSTALLDIR")==null) {
					MessageBox.Show(@"Registry entry is missing and should be added manually.  LocalMachine\Software\TROJAN BENEFIT SERVICE. StringValue.  Name='INSTALLDIR',	value= path where the Trojan program is located.  Full path to directory, without trailing slash.");
					return;
				}
				file=ODFileUtils.CombinePaths(registryKey.GetValue("INSTALLDIR").ToString(),"Planout.txt");
			}
			if(!File.Exists(file)) {
				MessageBox.Show(file+" not found.  You should export from Trojan first.");
				return;
			}
			TrojanObject trojanObject=Trojan.ProcessTextToObject(File.ReadAllText(file));
			textTrojanID.Text=trojanObject.TROJANID;
			textEmployer.Text=trojanObject.ENAME;
			textGroupName.Text=trojanObject.PLANDESC;
			textPhone.Text=trojanObject.ELIGPHONE;
			textGroupNum.Text=trojanObject.POLICYNO;
			//checkNoSendElect.Checked=!troj.ECLAIMS;//Ignore this.  Even if Trojan says paper, most offices still send by clearinghouse.
			textElectID.Text=trojanObject.PAYERID;
			_electIdCur=textElectID.Text;
			textCarrier.Text=trojanObject.MAILTO;
			textAddress.Text=trojanObject.MAILTOST;
			textCity.Text=trojanObject.MAILCITYONLY;
			textState.Text=trojanObject.MAILSTATEONLY;
			textZip.Text=trojanObject.MAILZIPONLY;
			_insPlan.MonthRenew=(byte)trojanObject.MonthRenewal;
			if(_insSub.BenefitNotes!="") {
				_insSub.BenefitNotes+="\r\n--------------------------------\r\n";
			}
			//Each fetch adds all of it: the oldest go when there is no more room.
			_insSub.BenefitNotes=TextFit.Newest(_insSub.BenefitNotes+trojanObject.BenefitNotes,ColumnWidths.Get<InsSub>(nameof(InsSub.BenefitNotes)));
			if(trojanObject.PlanNote!="") {
				if(textPlanNote.Text=="") {
					textPlanNote.Text=trojanObject.PlanNote;
				}
				else {//must let user pick final note
					string[] stringArrayNote=new string[2];
					stringArrayNote[0]=textPlanNote.Text;
					stringArrayNote[1]=trojanObject.PlanNote;
					using FormNotePick formNotePick=new FormNotePick();
					formNotePick.StringArrayNotes=stringArrayNote;
					formNotePick.UseTrojanImportDescription=true;
					formNotePick.ShowDialog();
					if(formNotePick.DialogResult==DialogResult.OK) {
						textPlanNote.Text=formNotePick.NoteSelected;
					}
				}
			}
			//Clear exising benefits from screen, not db.
			//Keep all limitation or age limit benefits.
			List<Benefit> listBenefitsToKeep=_listBenefits.FindAll(x => Benefits.IsFrequencyLimitation(x) || Benefits.IsAgeLimit(x));
			BenefitYearlyMaxes.CarryOver(_listBenefits.FindAll(x => x.PatPlanNum==0),trojanObject.BenefitList);
			_listBenefits=new List<Benefit>();
			_listBenefits.AddRange(listBenefitsToKeep);
			for(int i=0;i<trojanObject.BenefitList.Count;i++) {
				//if(fields[2]=="Anniversary year") {
				//	usesAnnivers=true;
				//	MessageBox.Show("Warning.  Plan uses Anniversary year rather than Calendar year.  Please verify the Plan Start Date.");
				//}
				trojanObject.BenefitList[i].PlanNum=_insPlan.PlanNum;
				_listBenefits.Add(trojanObject.BenefitList[i].Copy());
			}
			if(!ODBuild.IsDebug()) {
				try {
					File.Delete(file);
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
			butBenefitNotes.Enabled=true;
			FillBenefits();
			/*if(resetFeeSched) {
				FeeSchedsStandard=FeeScheds.GetListForType(FeeScheduleType.Normal,false);
				FeeSchedsCopay=FeeScheds.GetListForType(FeeScheduleType.CoPay,false);
				FeeSchedsAllowed=FeeScheds.GetListForType(FeeScheduleType.Allowed,false);
				//if managed care, then do it a bit differently
				comboFeeSched.Items.Clear();
				comboFeeSched.Items.Add(Lan.g(this,"none"));
				comboFeeSched.SelectedIndex=0;
				for(int i=0;i<FeeSchedsStandard.Count;i++) {
					comboFeeSched.Items.Add(FeeSchedsStandard[i].Description);
					if(FeeSchedsStandard[i].FeeSchedNum==feeSchedNum)
						comboFeeSched.SelectedIndex=i+1;
				}
				comboCopay.Items.Clear();
				comboCopay.Items.Add(Lan.g(this,"none"));
				comboCopay.SelectedIndex=0;
				for(int i=0;i<FeeSchedsCopay.Count;i++) {
					comboCopay.Items.Add(FeeSchedsCopay[i].Description);
					//This will get set for managed care
					//if(FeeSchedsCopay[i].DefNum==PlanCur.CopayFeeSched)
					//	comboCopay.SelectedIndex=i+1;
				}
				comboAllowedFeeSched.Items.Clear();
				comboAllowedFeeSched.Items.Add(Lan.g(this,"none"));
				comboAllowedFeeSched.SelectedIndex=0;
				for(int i=0;i<FeeSchedsAllowed.Count;i++) {
					comboAllowedFeeSched.Items.Add(FeeSchedsAllowed[i].Description);
					//I would have set allowed for PPO, but we are probably going to deprecate this when we do coverage tables.
					//if(FeeSchedsAllowed[i].DefNum==PlanCur.AllowedFeeSched)
					//	comboAllowedFeeSched.SelectedIndex=i+1;
				}
			}*/
		}

		private void butIapFind_Click(object sender,System.EventArgs e) {
			//Insurance Answers Plus is a web site since 25.2: the button opens the office's IAP sign-in page (Program Links). The plan import from the
			//IAP desktop database is gone. No patient or plan data is sent.
			Iap.OpenLoginPage();
		}

		private void EligibilityCheckCanada(Clearinghouse clearinghouseHq) {
			if(!CanadaL.IsRequestAvailable(this,CanadaL.TextEligibilityNotAvailable)) {
				return;
			}
			if(!FillPlanCurFromForm()) {
				return;
			}
			Carrier carrier=Carriers.GetCarrier(_insPlan.CarrierNum);
			if(!carrier.IsCDA) {
				MsgBox.Show(this,"Eligibility only supported for CDAnet carriers.");
				return;
			}
			if((carrier.CanadianSupportedTypes & CanSupTransTypes.EligibilityTransaction_08) != CanSupTransTypes.EligibilityTransaction_08) {
				MsgBox.Show(this,"Eligibility not supported by this carrier.");
				return;
			}
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(clearinghouseHq,Clinics.ClinicNum);
			Cursor=Cursors.WaitCursor;
			//string result="";
			DateTime dateToday=DateTime.Today;
			Relat relat=(Relat)comboRelationship.SelectedIndex;
			string patID=textPatID.Text;
			try {
				CanadianOutput.SendElegibility(clearinghouseClin,_patPlan.PatNum,_insPlan,dateToday,relat,patID,true,_insSub,false,FormCCDPrint.PrintCCD);
				//textSubscriberID.Text,textPatID.Text,(Relat)comboRelationship.SelectedIndex,PlanCur.Subscriber,textDentaide.Text);
				//printout will happen in the line above.
			}
			catch(ApplicationException ex) {
				Cursor=Cursors.Default;
				MessageBox.Show(ex.Message);
				return;
			}
			//PlanCur.BenefitNotes+=result;
			//butBenefitNotes.Enabled=true;
			Cursor=Cursors.Default;
			RefreshDateLastBenefitRequest();
		}

		///<summary>This button is only visible if Trojan or IAP is enabled.  Always active.  Button not visible if SubCur==null.</summary>
		private void butBenefitNotes_Click(object sender,System.EventArgs e) {
			string otherBenefitNote="";
			if(_insSub.BenefitNotes=="") {
				//try to find some other similar notes. Never includes the current subscriber.
				//List<long> samePlans=InsPlans.GetPlanNumsOfSamePlans(textEmployer.Text,textGroupName.Text,textGroupNum.Text,
				//	textDivisionNo.Text,textCarrier.Text,checkIsMedical.Checked,PlanCur.PlanNum,false);
				if(!TryRead(() => otherBenefitNote=InsPlanEditData.GetBenefitNotesOfOther(GetKeys()))) {
					return;
				}
				if(otherBenefitNote=="") {
					MsgBox.Show(this,"No benefit note found.  Benefit notes are created when importing Trojan or IAP benefit information and are frequently read-only.  Store your own notes in the subscriber note instead.");
					return;
				}
				MsgBox.Show(this,"This plan does not have a benefit note, but a note was found for another subsriber of this plan.  You will be able to view this note, but not change it.");
			}
			using FormInsBenefitNotes formInsBenefitNotes=new FormInsBenefitNotes();
			if(_insSub.BenefitNotes!="") {
				formInsBenefitNotes.BenefitNotes=_insSub.BenefitNotes;
			}
			else {
				formInsBenefitNotes.BenefitNotes=otherBenefitNote;
			}
			formInsBenefitNotes.ShowDialog();
			if(formInsBenefitNotes.DialogResult==DialogResult.Cancel) {
				return;
			}
			if(_insSub.BenefitNotes!="") {
				_insSub.BenefitNotes=formInsBenefitNotes.BenefitNotes;
			}
		}

		private void butDelete_Click(object sender,System.EventArgs e) {
			string logText="";
			//this is a dual purpose button.  It sometimes deletes subscribers (inssubs), and sometimes the plan itself. 
			if(IsNewPlan) {
				DialogResult=DialogResult.Cancel;//original plan will get deleted in closing event.
				return;
			}
			string warningMsg="This plan doesn't have a carrier attached and probably is being created by another user right now.  Click OK to delete plan anyway.";
			if(_carrier.CarrierNum==0 && !MsgBox.Show(this,MsgBoxButtons.YesNo,warningMsg)) {
				return;
			}
			//1. Delete Subscriber---------------------------------------------------------------------------------------------------
			//Can only do this if there are other subscribers present.  If this is the last subscriber, then it attempts to delete the plan itself, down below.
			//Counted now, not when the window opened: Delete Plan, below, would take another person's subscription with it.
			int countOthers=0;
			if(!TryRead(() => countOthers=InsPlanEditData.CountOtherSubscriptions(GetKeys()))) {
				return;
			}
			if(countOthers>0) {//Other subscribers are present.  
				if(_insSub==null) {//viewing from big list
					MsgBox.Show(this,"Subscribers must be removed individually before deleting plan.");//by dropping, then using this same delete button.
					return;
				}
				else {//Came into here through a patient.
					DateTime dateTimeSubChange=_insSub.SecDateTEdit;
					if(_patPlan!=null) {
						if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"All patients attached to this subscription will be dropped and the subscription for this plan will be deleted. Continue?")) {
							return;
						}
					}
					//drop the plan


					//detach subscriber.
					try {
						InsSubs.DeleteAndUpdateAppts(_insSub.InsSubNum,_patPlan?.PatNum??0);//Checks dependencies first;  If none, deletes the inssub, claimprocs, patplans, and recomputes all estimates.
					}
					catch(ApplicationException ex) {
						MessageBox.Show(InsuranceCalls.GetUserText(ex));
						return;
					}
					if(InsuranceCalls.IsOn()) {//the API wrote the log
						_hasDeleted=true;
						DialogResult=DialogResult.OK;
						return;
					}
					logText=PatPlans.GetDeleteSubscriberLogText(Patients.GetPat(_insSub.Subscriber).GetNameFLnoPref(),_insSub.SubscriberID,_insPlan.PlanNum);
					_hasDeleted=true;
					//PatPlanCur will be null if editing insurance plans from Lists > Insurance Plans.
					SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,_patPlan?.PatNum??0,logText,_insPlan?.PlanNum??0,
						_insPlan.SecDateTEdit);
					DialogResult=DialogResult.OK;
					return;
				}
			}
			//or
			//2. Delete the plan itself-------------------------------------------------------------------------------------------------
			//This is the only subscriber, so delete inssub and insplan
			//Or this is the big list and there are no subscribers, so just delete the insplan.
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete Plan?")) {
				return;
			}
			DateTime dateTimePrevious=_insPlan.SecDateTEdit;
			try {
				InsPlans.DeleteAndUpdateAppts(_insPlan,_patPlan?.PatNum??0);//Checks dependencies first;  If none, deletes insplan, inssub, benefits, claimprocs, patplans, and recomputes all estimates.
			}
			catch(ApplicationException ex) {
				MessageBox.Show(InsuranceCalls.GetUserText(ex));
				return;
			}
			if(InsuranceCalls.IsOn()) {//the API wrote the log
				_hasDeleted=true;
				DialogResult=DialogResult.OK;
				return;
			}
			logText=PatPlans.GetDeletePlanLogText(Carriers.GetCarrier(_insPlan.CarrierNum).CarrierName,_insPlan.PlanNum);
			_hasDeleted=true;
			//PatPlanCur will be null if editing insurance plans from Lists > Insurance Plans.
			SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,_patPlan?.PatNum??0,logText,_insPlan?.PlanNum??0,
				dateTimePrevious);
			DialogResult=DialogResult.OK;
		}

		private void butDrop_Click(object sender,System.EventArgs e) {
			DropClickHelper();
		}

		///<summary>Returns true when successfully dropped.</summary>
		private bool DropClickHelper() {
			//Treat the Drop button just like the Delete and Cancel buttons if this is a new plan.
			if(IsNewPlan) {
				DialogResult=DialogResult.Cancel;//original plan will get deleted in closing event.
				return false;
			}
			string warningMsg="This plan doesn't have a carrier attached and probably is being created by another user right now.  Click OK to drop plan anyway.";
			if(_carrier.CarrierNum==0 && !MsgBox.Show(this,MsgBoxButtons.YesNo,warningMsg)) {
				return false;
			}
			//should we save the plan info first?  Probably not.
			//--
			//If they have a claim for this ins with today's date, don't let them drop.
			//We already have code in place to delete claimprocs when we drop ins, but the claimprocs attached to claims are protected.
			//The claim clearly needs to be deleted if they are dropping.  We need the user to delete the claim before they drop the plan.
			//We also have code in place to add new claimprocs when they add the correct insurance.
			//deletePatPlan refuses it for the same reason, so there is nothing to read for it here when the window reads through the API.
			List<Claim> listClaims=InsPlanEditData.IsOn() ? new List<Claim>() : Claims.Refresh(_patPlan.PatNum);
			for(int j=0;j<listClaims.Count;j++) {
				if(listClaims[j].PlanNum!=_insPlan.PlanNum) {//different insplan
					continue;
				}
				if(listClaims[j].DateService!=DateTime.Today) {//not today
					continue;
				}
				//Patient currently has a claim for the insplan they are trying to drop
				MsgBox.Show(this,"Please delete all of today's claims for this patient before dropping this plan.");
				return false;
			}
			if(InsuranceCalls.IsOn()) {//the API writes both logs
				if(!InsuranceL.TrySave(() => PatPlans.Delete(_patPlan.PatPlanNum))) {
					return false;
				}
				_hasDropped=true;
				DialogResult=DialogResult.OK;
				return true;
			}
			PatPlans.Delete(_patPlan.PatPlanNum);//Estimates recomputed within Delete()
			//PlanCur.ComputeEstimatesForCur();
			_hasDropped=true;
			string logText=PatPlans.GetDropLogText(Carriers.GetCarrier(_insPlan.CarrierNum).CarrierName,_insPlan.PlanNum);
			SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,_patPlan?.PatNum??0,logText,_insPlan?.PlanNum??0,
				_insPlan.SecDateTEdit);
			InsEditPatLogs.MakeLogEntry(null,_patPlan,InsEditPatLogType.PatPlan);
			DialogResult=DialogResult.OK;
			return true;
		}

		private void butLabel_Click(object sender,System.EventArgs e) {
			//TODO: Implement ODprintout pattern
			bool isCarrierEditor=Security.IsAuthorized(EnumPermType.CarrierEdit,suppressMessage:true);
			if(isCarrierEditor ? Carriers.IsNameBlank(textCarrier.Text) : _carrier.CarrierNum==0) {
				MsgBox.Show(this,"Please enter a carrier first.");
				return;
			}
			//If the user doesn't have CarrierEdit then they could not have modified the carrier info fields, just use the existing carrier;
			//Users without CarrierEdit should not call GetIdentical() because it can cause split carrier entries.
			if(!isCarrierEditor) {
				LabelSingle.PrintCarrier(_carrier.CarrierNum);//,pd.PrinterSettings.PrinterName);
				return;
			}
			Carrier carrier=new Carrier();
			carrier.CarrierName=textCarrier.Text;
			carrier.Phone=textPhone.Text;
			carrier.Address=textAddress.Text;
			carrier.Address2=textAddress2.Text;
			carrier.City=textCity.Text;
			carrier.State=textState.Text;
			carrier.Zip=textZip.Text;
			carrier.ElectID=textElectID.Text;
			carrier.NoSendElect=comboSendElectronically.GetSelected<NoSendElectType>();
			try {
				carrier=Carriers.GetIdentical(carrier);
			}
			catch(ApplicationException ex) {
				MessageBox.Show(InsuranceCalls.GetUserText(ex));
				return;//there is no carrier to print
			}	
			LabelSingle.PrintCarrier(carrier.CarrierNum);//,pd.PrinterSettings.PrinterName);
		}

		///<summary>This only fills the grid on the screen.  It does not get any data from the database.</summary>
		private void FillBenefits() {
			_listBenefits.Sort();
			gridBenefits.BeginUpdate();
			gridBenefits.Columns.Clear();
			GridColumn col=new GridColumn("Pat",28, HorizontalAlignment.Center);
			gridBenefits.Columns.Add(col);
			col=new GridColumn("Level",60);
			gridBenefits.Columns.Add(col);
			col=new GridColumn("Type",70);
			gridBenefits.Columns.Add(col);
			col=new GridColumn("Category",72);
			gridBenefits.Columns.Add(col);
			col=new GridColumn("%",30);//,HorizontalAlignment.Right);
			gridBenefits.Columns.Add(col);
			col=new GridColumn("Amt",40);//,HorizontalAlignment.Right);
			gridBenefits.Columns.Add(col);
			col=new GridColumn("Time Period",80);
			gridBenefits.Columns.Add(col);
			col=new GridColumn("Quantity",115);
			gridBenefits.Columns.Add(col);
			gridBenefits.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listBenefits.Count;i++) {
				row=new GridRow();
				if(_listBenefits[i].PatPlanNum==0) {//attached to plan
					row.Cells.Add("");
				}
				else {
					row.Cells.Add("X");
				}
				if(_listBenefits[i].CoverageLevel==BenefitCoverageLevel.None) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(Lan.g("enumBenefitCoverageLevel",_listBenefits[i].CoverageLevel.ToString()));
				}
				if(_listBenefits[i].BenefitType==InsBenefitType.CoInsurance && _listBenefits[i].Percent != -1) {
					row.Cells.Add("%");
				}
				else if(_listBenefits[i].BenefitType==InsBenefitType.WaitingPeriod) {
					row.Cells.Add(Lan.g(this,"Waiting Period"));
				}
				else if(Benefits.IsFrequencyLimitation(_listBenefits[i])) {
					row.Cells.Add(Lan.g(this,"Frequency"));
				}
				else {
					row.Cells.Add(Lan.g("enumInsBenefitType",_listBenefits[i].BenefitType.ToString()));
				}
				row.Cells.Add(Benefits.GetCategoryString(_listBenefits[i])); //already translated
				if(_listBenefits[i].Percent==-1 ) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listBenefits[i].Percent.ToString());
				}
				if(_listBenefits[i].MonetaryAmt == -1) {
					//if(((Benefit)benefitList[i]).BenefitType==InsBenefitType.Deductible) {
					//	row.Cells.Add(((Benefit)benefitList[i]).MonetaryAmt.ToString("n0"));
					//}
					//else {
					row.Cells.Add("");
					//}
				}
				else {
					row.Cells.Add(_listBenefits[i].MonetaryAmt.ToStringNetFx("n0"));
				}
				if(_listBenefits[i].TimePeriod==BenefitTimePeriod.None) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(Lan.g("enumBenefitTimePeriod",_listBenefits[i].TimePeriod.ToString()));
				}
				if(_listBenefits[i].Quantity>0) {
					if(_listBenefits[i].QuantityQualifier==BenefitQuantity.NumberOfServices
						&&(_listBenefits[i].TimePeriod==BenefitTimePeriod.ServiceYear
						|| _listBenefits[i].TimePeriod==BenefitTimePeriod.CalendarYear))
					{
						row.Cells.Add(_listBenefits[i].Quantity.ToString()+" "+Lan.g(this,"times per year")+" ");
					}
					else if(_listBenefits[i].QuantityQualifier==BenefitQuantity.NumberOfServices 
						&& _listBenefits[i].TimePeriod==BenefitTimePeriod.NumberInLast12Months) 
					{
						row.Cells.Add(_listBenefits[i].Quantity.ToString()+" "+Lan.g(this,"times in the last 12 months")+" ");
					}
					else {
						row.Cells.Add(_listBenefits[i].Quantity.ToString()+" "
							+Lan.g("enumBenefitQuantity",_listBenefits[i].QuantityQualifier.ToString()));
					}
				}
				else {//A limit in money has no quantity: whether it uses up the yearly maximum is there, when somebody decided it.
					row.Cells.Add(BenefitYearlyMaxRules.GetDecidedText(_listBenefits[i]));
				}
				gridBenefits.ListGridRows.Add(row);
			}
			gridBenefits.EndUpdate();
			/*if(allCalendarYear) {
				checkCalendarYear.CheckState=CheckState.Checked;
			}
			else if(allServiceYear) {
				checkCalendarYear.CheckState=CheckState.Unchecked;
			}
			else{
				checkCalendarYear.CheckState=CheckState.Indeterminate;
			}*/
		}

		private void gridBenefits_DoubleClick(object sender,EventArgs e) {
			if(IsNewPlan && _insPlan.PlanNum != _insPlanOld.PlanNum) {  //If adding a new plan and picked existing plan from list
				//==Travis 05/06/2015:  Allowing users to edit insurance benefits for new plans that were picked from the list was causing problems with 
				//	duplicating benefits.  This was the fix we decided to go with, as the issue didn't seem to be affecting existing plans for a patient.
				MessageBox.Show(Lan.g(this,"You have picked an existing insurance plan and changes cannot be made to benefits until you have saved the plan for this new subscriber.")
					+"\r\n"+Lan.g(this,"To edit, click OK and then open the edit insurance plan window again."));
				return;
			}
			long patPlanNum=0;
			if(_patPlan!=null) {
				patPlanNum=_patPlan.PatPlanNum;
			}
			using FormInsBenefits formInsBenefits=new FormInsBenefits(_insPlan.PlanNum,patPlanNum);
			formInsBenefits.ListBenefits=_listBenefits.Select(x => x.Copy()).ToList();
			formInsBenefits.Note=textSubscNote.Text;
			formInsBenefits.MonthRenew=_insPlan.MonthRenew;
			formInsBenefits.InsSub_=_insSub;
			formInsBenefits.ShowDialog();
			if(formInsBenefits.DialogResult!=DialogResult.OK) {
				return;
			}
			_listBenefits=formInsBenefits.ListBenefits;
			FillBenefits();
			textSubscNote.Text=formInsBenefits.Note;
			_insPlan.MonthRenew=formInsBenefits.MonthRenew;
		}

		///<summary>Gets an employerNum based on the name entered. Called from FillCur.  Returns false if the patient's plan is gone, which the user was told.</summary>
		private bool GetEmployerNum() {
			if(_insPlan.EmployerNum==0) {//no employer was previously entered.
				if(textEmployer.Text=="") {
					//no change - Use what's in the database if they truly didn't change anything (PlanCur has no emp, text is blank, and text was always blank, they didn't switch insplans)
					if(_patPlan!=null && _employerNameOrig=="" && _insPlan.PlanNum==_insPlanOriginal.PlanNum) {
						InsPlan insPlanDB=GetPlanOfPatPlan();
						if(insPlanDB==null) {
							return false;
						}
						_insPlan.EmployerNum=insPlanDB.EmployerNum;
						_insPlanOriginal.EmployerNum=insPlanDB.EmployerNum;
					}
				}
				else {
					_insPlan.EmployerNum=Employers.GetEmployerNum(textEmployer.Text);
				}
			}
			else {//an employer was previously entered
				if(textEmployer.Text=="") {
					_insPlan.EmployerNum=0;
				}
				//if text has changed - 
				else if(_employerNameOrig!=textEmployer.Text) {
					_insPlan.EmployerNum=Employers.GetEmployerNum(textEmployer.Text);
				}
				else {
					//no change - Use what's in the database
					if(_patPlan!=null) {
						InsPlan insPlanDB=GetPlanOfPatPlan();
						if(insPlanDB==null) {
							return false;
						}
						_insPlan.EmployerNum=insPlanDB.EmployerNum;
						_insPlanOriginal.EmployerNum=insPlanDB.EmployerNum;
					}
				}
			}
			return true;
		}

		private void butGetElectronic_Click(object sender,EventArgs e) {
			if(!TryReadNow()) {
				return;
			}
			if(IsPatPlanRemoved()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			//button not visible if SubCur is null
			if(PrefC.GetBool(PrefName.CustomizedForPracticeWeb)) {
				EligibilityCheckDentalXchange();
				return;
			}
			//Visible for everyone.
			Clearinghouse clearinghouseHq=Clearinghouses.GetDefaultEligibility();
			if(clearinghouseHq==null) {
				MsgBox.Show(this,"No clearinghouse is set as default.");
				return;
			}
			if(clearinghouseHq.CommBridge!=EclaimsCommBridge.ClaimConnect 
				&& clearinghouseHq.CommBridge!=EclaimsCommBridge.EDS
				&& clearinghouseHq.CommBridge!=EclaimsCommBridge.WebMD
				&& clearinghouseHq.CommBridge!=EclaimsCommBridge.OpenPmsApi//CH-API
				&& clearinghouseHq.Eformat!=ElectronicClaimFormat.Canadian
				&& !Plugins.HookMethod(this,"FormInsPlan.butGetElectronic_Click_is270Supported",clearinghouseHq))
			{
				string error="So far, eligibility checks only work with ClaimConnect, EDS, WebMD (Emdeon Dental), and CDAnet.";
				object[] objArrayParameters={error};
				Plugins.HookAddCode(this,"FormInsPlan.butGetElectronic_Click_270NotSupportedError",objArrayParameters);
				error=(string)objArrayParameters[0];
				MsgBox.Show(this,error);
				return;
			}
			if(clearinghouseHq.Eformat==ElectronicClaimFormat.Canadian) {
				EligibilityCheckCanada(clearinghouseHq);
				return;
			}
			//Validate the 271 settings before sending the request, otherwise the request might take 10-20 seconds to run, then the user might be blocked after waiting.
			//It is nicer to the user to not make them wait when they can fix the settings beforehand.
			string settingErrors271=X271.ValidateSettings();
			if(settingErrors271!="") {
				MessageBox.Show(settingErrors271);
				return;
			}
			if(!FillPlanCurFromForm()) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			try {
				Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(clearinghouseHq,Clinics.ClinicNum);
				string error;
				Etrans etrans;
				//CLAIMS-MOVE-11 (G29): with the claims area served the request goes through the OpenPMS API's requestEligibility, also off the UI thread.
				if(clearinghouseClin.CommBridge!=EclaimsCommBridge.OpenPmsApi && OpenPmsDentalBusiness.Api.ApiClaims.IsProgramSendingForApi()) {
					//LEGACY-SEND, slice LS-5: through the practice's own connection, and the OpenPMS API before and after: off the UI thread. The connections cannot be stopped.
					Etrans etransAsked=null;
					string errorAsked="";
					ClaimL.RunWaiting(Lan.g(this,"Waiting for the payer's answer..."),false,null,
						() => etransAsked=x270Controller.RequestBenefits(clearinghouseClin,_insPlan,_patPlan.PatNum,_carrier,_insSub,out errorAsked));
					etrans=etransAsked;
					error=errorAsked;
				}
				else if(clearinghouseClin.CommBridge==EclaimsCommBridge.OpenPmsApi || ClaimsOutsideRouted.IsServedNow()) {
					//CH-API (docs/specs/clearinghouse-openpms-api.md, 5): off the UI thread with Cancel, because a payer's site can take a minute or more.
					//After Cancel the answer comes with Get Reports and is kept with the request.
					Etrans etransWorker=null;
					string errorWorker="";
					ProgressWin progressWin=new ProgressWin();
					progressWin.StartingMessage=Lan.g(this,"Waiting for the payer's answer through the OpenPMS API...");
					progressWin.ActionMain=() => {
						etransWorker=x270Controller.RequestBenefits(clearinghouseClin,_insPlan,_patPlan.PatNum,_carrier,_insSub,out errorWorker,
							progressWin.CancellationToken);
					};
					progressWin.ShowDialog();
					if(progressWin.IsCancelled) {
						Cursor=Cursors.Default;
						MessageBox.Show(Lan.g(this,OpenPmsApiClearinghouse.MessagePending));
						return;
					}
					etrans=etransWorker;
					error=errorWorker;
				}
				else {
					etrans=x270Controller.RequestBenefits(clearinghouseClin,_insPlan,_patPlan.PatNum,_carrier,_insSub,out error);
				}
				if(etrans != null) {
					//show the user a list of benefits to pick from for import--------------------------
					bool isDependentRequest=(_patPlan.PatNum!=_insSub.Subscriber);
					Carrier carrier=Carriers.GetCarrier(_insPlan.CarrierNum);
					using FormEtrans270Edit formEtrans270Edit=new FormEtrans270Edit(_patPlan.PatPlanNum,_insPlan.PlanNum,_insSub.InsSubNum,isDependentRequest,_insSub.Subscriber,carrier.IsCoinsuranceInverted);
					formEtrans270Edit.EtransCur=etrans;
					formEtrans270Edit.IsInitialResponse=true;
					formEtrans270Edit.ListBenefits=_listBenefits;
					if(formEtrans270Edit.ShowDialog()==DialogResult.OK) {
						EB271.SetInsuranceHistoryDates(formEtrans270Edit.ListEB271sImported,_patPlan.PatNum,_insSub,etransNum271:etrans.AckEtransNum);
						#region Plan Notes
						string patName=Patients.GetNameLF(_patPlan.PatNum);
						List<string> listNotes=DTP271.GetNotes(formEtrans270Edit.ListDTP271s,isDependentRequest,patName,DateTime.Today,out DateTime dateTimePlanEnd,out string textPlanEnd);
						if(textPlanEnd!="") {
							textDateTerm.Text=textPlanEnd;
						}
						for(int i=0;i<listNotes.Count;i++) {
							textSubscNote.Text=textSubscNote.Text.Insert(0,listNotes[i]);
						}
						#endregion Plan Notes
						#region Drop plan and add popup
						if(isDependentRequest
							&& dateTimePlanEnd.Year > 1900 && dateTimePlanEnd < DateTime.Today
							&& MsgBox.Show(this,MsgBoxButtons.YesNo,"The plan has ended.  Would you like to drop this plan?"))
						{
							if(DropClickHelper()
								&& MsgBox.Show(this,MsgBoxButtons.YesNo,"Would you like to add a popup to collect new insurance information from patient?"))
							{
								Popup popup=new Popup();
								popup.PatNum=_patPlan.PatNum;
								popup.PopupLevel=EnumPopupLevel.Patient;
								popup.IsNew=true;
								popup.Description=Lan.g(this,"Insurance expired.  Collect new insurance information.");
								FrmPopupEdit frmPopupEdit=new FrmPopupEdit();
								frmPopupEdit.PopupCur=popup;
								frmPopupEdit.ShowDialog();
							}
						}
						#endregion Drop plan and add popup
					}
				}
				else if(!error.IsNullOrEmpty()) {
					MessageBox.Show(error);
				}
			}
			catch(Exception ex) {//although many errors will be caught and result in a response etrans.
				//this also catches validation errors such as missing info.
				Cursor=Cursors.Default;
				if(ex.Message.Contains("AAA*N**79*")) {
					MsgBox.Show(this,"There is a problem with your benefits request. Check with your clearinghouse to ensure"
						+" they support Real Time Eligibility for this carrier and verify that the correct electronic ID is entered.");
				}
				else{
					using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(ex.Message);
					msgBoxCopyPaste.ShowDialog();
				}
			}
			Cursor=Cursors.Default;
			RefreshDateLastBenefitRequest();
			FillBenefits();
		}

		private void butHistoryElect_Click(object sender,EventArgs e) {
			//button not visible if SubCur is null
			using FormBenefitElectHistory formBenefitElectHistory=new FormBenefitElectHistory(_insPlan.PlanNum,_patPlan.PatPlanNum,_insSub.InsSubNum,_insSub.Subscriber,_insPlan.CarrierNum,
				_patPlan.PatNum);
			formBenefitElectHistory.ListBenefits=_listBenefits;
			formBenefitElectHistory.ShowDialog();
			RefreshDateLastBenefitRequest();
			FillBenefits();
		}

		#region EligibilityCheckDentalXchange
		//This is not our code.   Added SPK/AAD 10/06 for eligibility check.-------------------------------------------------------------------------
		private void EligibilityCheckDentalXchange() {
			Cursor = Cursors.WaitCursor;
			DciEligibilityValues dciEligibilityValues;
			try {
				dciEligibilityValues=ReadEligibilityValues();
			}
			catch(ODException ex) {//a value that is missing, or not shown to the user
				Cursor=Cursors.Default;
				TaskSideWindows.Tell(this,ex.Message);
				return;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				Cursor=Cursors.Default;
				TaskSideWindows.TellNoAnswer(this,ex);
				return;
			}
			Clearinghouse clearinghouseHq=Clearinghouses.GetDefaultDental();
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(clearinghouseHq,Clinics.ClinicNum);
			if(clearinghouseClin==null) {
				MessageBox.Show(TEXT_ELIGIBILITY_LOGIN);
				Cursor = Cursors.Default;
				return;
			}
			try {
				ProcessEligibilityResponseDentalXchange(OpenPmsDentalBusiness.Eclaims.LegacyRequests.RunSignedIn(OpenPmsDentalBusiness.Eclaims.LegacyRequests.KindBenefitsPage,clearinghouseClin,0,
					x => LookupEligibilityDentalXchange(x.ClearinghouseClin,dciEligibilityValues)));
			}
			catch(ODException ex) {//in words for staff; ClaimConnect was not contacted
				MessageBox.Show(ex.Message);
			}
			catch{//Exception ex) {
				// SPK /AAD 8/16/08 Display more user friendly error message
				MessageBox.Show("Error : Inadequate data for response. Payer site may be unavailable.");
			}
			Cursor = Cursors.Default;
		}

		private const string TEXT_ELIGIBILITY_LOGIN="ClaimConnect login ID and password are required to check eligibility.";

		///<summary>ClaimConnect's answer. clearinghouseClin: with what this run signs in with. Throws ODException, before anything is sent, for what the practice has not set up.</summary>
		private string LookupEligibilityDentalXchange(Clearinghouse clearinghouseClin,DciEligibilityValues dciEligibilityValues) {
			if(clearinghouseClin.LoginID=="") {
				throw new ODException(TEXT_ELIGIBILITY_LOGIN);
			}
			// Set Credentials. The partner identity is the office's own (DxcPartnerIdentity); nothing is compiled in.
			OpenPmsDentalBusiness.VendorDirect.DentalXChange.DxcPartnerIdentity dxcPartnerIdentity=OpenPmsDentalBusiness.VendorDirect.DentalXChange.DxcPartnerIdentity.GetFor(clearinghouseClin);
			if(!dxcPartnerIdentity.IsConfigured) {
				throw new ODException(OpenPmsDentalBusiness.VendorDirect.DentalXChange.DxcPartnerIdentity.GetNotConfiguredMessage());
			}
			//S3a-6: the rpc/encoded call goes through SoapCaller (DciSoapClient) in place of the generated WebServiceService proxy.
			OpenPmsDentalBusiness.DciSoapClient DCIService = new OpenPmsDentalBusiness.DciSoapClient();
			OpenPmsDentalBusiness.com.dentalxchange.webservices.Credentials DCICredential 
				= new OpenPmsDentalBusiness.com.dentalxchange.webservices.Credentials();
			OpenPmsDentalBusiness.com.dentalxchange.webservices.Request DCIRequest = new OpenPmsDentalBusiness.com.dentalxchange.webservices.Request();
			DCICredential.serviceID = dxcPartnerIdentity.ServiceID;
			DCICredential.username = clearinghouseClin.LoginID;
			DCICredential.password = clearinghouseClin.Password;
			DCICredential.client = dxcPartnerIdentity.Client;
			DCICredential.version = "1";
			DCIRequest.content = PrepareEligibilityRequestDentalXchange(clearinghouseClin.LoginID,clearinghouseClin.Password,dciEligibilityValues);
			return DCIService.lookupEligibility(DCICredential,DCIRequest).content.ToString();
		}

		///<summary>Of the patient and of the subscriber that the window shows, whose ID the request has. Throws ODException when a birth date is missing or not shown to the user, and ApiException.</summary>
		private DciEligibilityValues ReadEligibilityValues() {
			DciEligibilityValues dciEligibilityValues=DciEligibilityValues.Read(_patPlan.PatNum,_insSub.Subscriber);
			dciEligibilityValues.CheckBirthdates(_patPlan.PatNum==_insSub.Subscriber);
			return dciEligibilityValues;
		}

		private string PrepareEligibilityRequestDentalXchange(string loginID,string passWord,DciEligibilityValues dciEligibilityValues) {
			string infoReceiverLastName;
			string infoReceiverFirstName;
			string practiceAddress1;
			string practiceAddress2;
			string practicePhone;
			string practiceCity;
			string practiceState;
			string practiceZip;
			string renderingProviderLastName;
			string renderingProviderFirstName;
			string GenderCode;
			string TaxoCode;
			string RelationShip;
			XmlDocument xmlDocument = new XmlDocument();
			XmlNode xmlNodeElig = xmlDocument.CreateNode(XmlNodeType.Element,"EligRequest","");
			xmlDocument.AppendChild(xmlNodeElig);
			// Prepare Namespace Attribute
			XmlAttribute xmlAttributeNameSpace = xmlDocument.CreateAttribute("xmlns","xsi","http://www.w3.org/2000/xmlns/");
			xmlAttributeNameSpace.Value = "http://www.w3.org/2001/XMLSchema-instance";
			xmlDocument.DocumentElement.SetAttributeNode(xmlAttributeNameSpace);
			// Prepare noNamespace Schema Location Attribute
			XmlAttribute xmlAttributeNoNameSpaceSchemaLocation = xmlDocument.CreateAttribute("xsi","noNamespaceSchemaLocation","http://www.w3.org/2001/XMLSchema-instance");
			//dmg Not sure what this is for. This path will not exist on Unix and will fail. In fact, this path
			//will either not exist or be read-only on most Windows boxes, so this path specification is probably
			//a bug, but has not caused any user complaints thus far.
			xmlAttributeNoNameSpaceSchemaLocation.Value = @"D:\eligreq.xsd";
			xmlDocument.DocumentElement.SetAttributeNode(xmlAttributeNoNameSpaceSchemaLocation);
			//  Prepare AuthInfo Node
			XmlNode xmlNodeAuthInfo = xmlDocument.CreateNode(XmlNodeType.Element,"AuthInfo","");
			//  Create UserName / Password ChildNode for AuthInfoNode
			XmlNode xmlNodeUserName = xmlDocument.CreateNode(XmlNodeType.Element,"UserName","");
			XmlNode xmlNodePassword = xmlDocument.CreateNode(XmlNodeType.Element,"Password","");
			//  Set Value of UserID / Password
			xmlNodeUserName.InnerText = loginID;
			xmlNodePassword.InnerText = passWord;
			//  Append UserName / Password to AuthInfoNode
			xmlNodeAuthInfo.AppendChild(xmlNodeUserName);
			xmlNodeAuthInfo.AppendChild(xmlNodePassword);
			//  Append AuthInfoNode To EligNode
			xmlNodeElig.AppendChild(xmlNodeAuthInfo);
			//  Prepare Information Receiver Node
			XmlNode xmlNodeInfoReceiver = xmlDocument.CreateNode(XmlNodeType.Element,"InformationReceiver","");
			XmlNode xmlNodeInfoAddress = xmlDocument.CreateNode(XmlNodeType.Element,"Address","");
			XmlNode xmlNodeInfoAddressName = xmlDocument.CreateNode(XmlNodeType.Element,"Name","");
			XmlNode xmlNodeInfoAddressFirstName = xmlDocument.CreateNode(XmlNodeType.Element,"FirstName","");
			XmlNode xmlNodeInfoAddressLastName = xmlDocument.CreateNode(XmlNodeType.Element,"LastName","");
			// Get Provider Information
			if(dciEligibilityValues.ProviderDefault==null) {
				infoReceiverFirstName = "Unknown";
				infoReceiverLastName = "Unknown";
				TaxoCode = "Unknown";
			}
			else {
				infoReceiverFirstName = dciEligibilityValues.ProviderDefault.Value.fName;
				infoReceiverLastName = dciEligibilityValues.ProviderDefault.Value.lName;
				// Case statement for TaxoCode
				switch(dciEligibilityValues.ProviderDefault.Value.specialty) {
					case 1:
						TaxoCode = "124Q00000X";
						break;
					case 2:
						TaxoCode = "1223D0001X";
						break;
					case 3:
						TaxoCode = "1223E0200X";
						break;
					case 4:
						TaxoCode = "1223P0106X";
						break;
					case 5:
						TaxoCode = "1223D0008X";
						break;
					case 6:
						TaxoCode = "1223S0112X";
						break;
					case 7:
						TaxoCode = "1223X0400X";
						break;
					case 8:
						TaxoCode = "1223P0221X";
						break;
					case 9:
						TaxoCode = "1223P0300X";
						break;
					case 10:
						TaxoCode = "1223P0700X";
						break;
					default:
						TaxoCode = "1223G0001X";
						break;
				}
			};
			xmlNodeInfoAddressFirstName.InnerText = infoReceiverFirstName;
			xmlNodeInfoAddressLastName.InnerText = infoReceiverLastName;
			xmlNodeInfoAddressName.AppendChild(xmlNodeInfoAddressFirstName);
			xmlNodeInfoAddressName.AppendChild(xmlNodeInfoAddressLastName);
			XmlNode xmlNodeInfoAddressLine1 = xmlDocument.CreateNode(XmlNodeType.Element,"AddressLine1","");
			XmlNode xmlNodeInfoAddressLine2 = xmlDocument.CreateNode(XmlNodeType.Element,"AddressLine2","");
			XmlNode xmlNodeInfoPhone = xmlDocument.CreateNode(XmlNodeType.Element,"Phone","");
			XmlNode xmlNodeInfoCity = xmlDocument.CreateNode(XmlNodeType.Element,"City","");
			XmlNode xmlNodeInfoState = xmlDocument.CreateNode(XmlNodeType.Element,"State","");
			XmlNode xmlNodeInfoZip = xmlDocument.CreateNode(XmlNodeType.Element,"Zip","");
			//  Populate Practioner demographic from hash table
			practiceAddress1 = PrefC.GetString(PrefName.PracticeAddress);
			practiceAddress2 = PrefC.GetString(PrefName.PracticeAddress2);
			// Format Phone
			if(PrefC.GetString(PrefName.PracticePhone).Length == 10 && TelephoneNumbers.IsFormattingAllowed()) {
				practicePhone = PrefC.GetString(PrefName.PracticePhone).Substring(0,3)
					+ "-" + PrefC.GetString(PrefName.PracticePhone).Substring(3,3)
					+ "-" + PrefC.GetString(PrefName.PracticePhone).Substring(6);
			}
			else {
				practicePhone = PrefC.GetString(PrefName.PracticePhone);
			}
			practiceCity = PrefC.GetString(PrefName.PracticeCity);
			practiceState = PrefC.GetString(PrefName.PracticeST);
			practiceZip = PrefC.GetString(PrefName.PracticeZip);
			xmlNodeInfoAddressLine1.InnerText = practiceAddress1;
			xmlNodeInfoAddressLine2.InnerText = practiceAddress2;
			xmlNodeInfoPhone.InnerText = practicePhone;
			xmlNodeInfoCity.InnerText = practiceCity;
			xmlNodeInfoState.InnerText = practiceState;
			xmlNodeInfoZip.InnerText = practiceZip;
			xmlNodeInfoAddress.AppendChild(xmlNodeInfoAddressName);
			xmlNodeInfoAddress.AppendChild(xmlNodeInfoAddressLine1);
			xmlNodeInfoAddress.AppendChild(xmlNodeInfoAddressLine2);
			xmlNodeInfoAddress.AppendChild(xmlNodeInfoPhone);
			xmlNodeInfoAddress.AppendChild(xmlNodeInfoCity);
			xmlNodeInfoAddress.AppendChild(xmlNodeInfoState);
			xmlNodeInfoAddress.AppendChild(xmlNodeInfoZip);
			xmlNodeInfoReceiver.AppendChild(xmlNodeInfoAddress);
			//SPK / AAD 8/13/08 Add NPI -- Begin
			XmlNode xmlNodeInfoReceiverProviderNPI = xmlDocument.CreateNode(XmlNodeType.Element,"NPI","");
			//Get Provider NPI #
			if(dciEligibilityValues.ProviderDefault!=null) {
				xmlNodeInfoReceiverProviderNPI.InnerText = dciEligibilityValues.ProviderDefault.Value.nationalProvID;
			};
			xmlNodeInfoReceiver.AppendChild(xmlNodeInfoReceiverProviderNPI);
			//SPK / AAD 8/13/08 Add NPI -- End
			XmlNode xmlNodeInfoCredential = xmlDocument.CreateNode(XmlNodeType.Element,"Credential","");
			XmlNode xmlNodeInfoCredentialType = xmlDocument.CreateNode(XmlNodeType.Element,"Type","");
			XmlNode xmlNodeInfoCredentialValue = xmlDocument.CreateNode(XmlNodeType.Element,"Value","");
			xmlNodeInfoCredentialType.InnerText = "TJ";
			xmlNodeInfoCredentialValue.InnerText = "123456789";
			xmlNodeInfoCredential.AppendChild(xmlNodeInfoCredentialType);
			xmlNodeInfoCredential.AppendChild(xmlNodeInfoCredentialValue);
			xmlNodeInfoReceiver.AppendChild(xmlNodeInfoCredential);
			XmlNode xmlNodeInfoTaxonomyCode = xmlDocument.CreateNode(XmlNodeType.Element,"TaxonomyCode","");
			xmlNodeInfoTaxonomyCode.InnerText = TaxoCode;
			xmlNodeInfoReceiver.AppendChild(xmlNodeInfoTaxonomyCode);
			//  Append InfoReceiver To EligNode
			xmlNodeElig.AppendChild(xmlNodeInfoReceiver);
			//  Payer Info
			XmlNode xmlNodeInfoPayer = xmlDocument.CreateNode(XmlNodeType.Element,"Payer","");
			XmlNode xmlNodeInfoPayerNEIC = xmlDocument.CreateNode(XmlNodeType.Element,"PayerNEIC","");
			xmlNodeInfoPayerNEIC.InnerText = textElectID.Text;
			xmlNodeInfoPayer.AppendChild(xmlNodeInfoPayerNEIC);
			xmlNodeElig.AppendChild(xmlNodeInfoPayer);
			//  Patient
			XmlNode xmlNodePatient = xmlDocument.CreateNode(XmlNodeType.Element,"Patient","");
			XmlNode xmlNodePatientName = xmlDocument.CreateNode(XmlNodeType.Element,"Name","");
			XmlNode xmlNodePatientFirstName = xmlDocument.CreateNode(XmlNodeType.Element,"FirstName","");
			XmlNode xmlNodePatientLastName = xmlDocument.CreateNode(XmlNodeType.Element,"LastName","");
			XmlNode xmlNodePatientDOB = xmlDocument.CreateNode(XmlNodeType.Element,"DOB","");
			XmlNode xmlNodePatientSubscriber = xmlDocument.CreateNode(XmlNodeType.Element,"SubscriberID","");
			XmlNode xmlNodePatientRelationship = xmlDocument.CreateNode(XmlNodeType.Element,"RelationshipCode","");
			XmlNode xmlNodePatientGender = xmlDocument.CreateNode(XmlNodeType.Element,"Gender","");
			if(dciEligibilityValues.Patient==null) {
				xmlNodePatientFirstName.InnerText = "Unknown";
				xmlNodePatientLastName.InnerText = "Unknown";
				xmlNodePatientDOB.InnerText = "99/99/9999";
				RelationShip = "??";
				GenderCode = "?";
			}
			else {
				xmlNodePatientFirstName.InnerText = dciEligibilityValues.Patient.FName;
				xmlNodePatientLastName.InnerText = dciEligibilityValues.Patient.LName;
				xmlNodePatientDOB.InnerText = dciEligibilityValues.Patient.Birthdate;
				RelationShip = DciEligibilityValues.GetRelationshipCode((Relat)comboRelationship.SelectedIndex);
				GenderCode = dciEligibilityValues.Patient.IsFemale ? "F" : "M";
			}
			xmlNodePatientName.AppendChild(xmlNodePatientFirstName);
			xmlNodePatientName.AppendChild(xmlNodePatientLastName);
			xmlNodePatientSubscriber.InnerText = textSubscriberID.Text;
			xmlNodePatientRelationship.InnerText = RelationShip;
			xmlNodePatientGender.InnerText = GenderCode;
			xmlNodePatient.AppendChild(xmlNodePatientName);
			xmlNodePatient.AppendChild(xmlNodePatientDOB);
			xmlNodePatient.AppendChild(xmlNodePatientSubscriber);
			xmlNodePatient.AppendChild(xmlNodePatientRelationship);
			xmlNodePatient.AppendChild(xmlNodePatientGender);
			xmlNodeElig.AppendChild(xmlNodePatient);
			//  Subscriber
			XmlNode xmlNodeSubscriber = xmlDocument.CreateNode(XmlNodeType.Element,"Subscriber","");
			XmlNode xmlNodeSubscriberName = xmlDocument.CreateNode(XmlNodeType.Element,"Name","");
			XmlNode xmlNodeSubscriberFirstName = xmlDocument.CreateNode(XmlNodeType.Element,"FirstName","");
			XmlNode xmlNodeSubscriberLastName = xmlDocument.CreateNode(XmlNodeType.Element,"LastName","");
			XmlNode xmlNodeSubscriberDOB = xmlDocument.CreateNode(XmlNodeType.Element,"DOB","");
			XmlNode xmlNodeSubscriberSubscriber = xmlDocument.CreateNode(XmlNodeType.Element,"SubscriberID","");
			XmlNode xmlNodeSubscriberRelationship = xmlDocument.CreateNode(XmlNodeType.Element,"RelationshipCode","");
			XmlNode xmlNodeSubscriberGender = xmlDocument.CreateNode(XmlNodeType.Element,"Gender","");
			if(dciEligibilityValues.Subscriber==null) {
				xmlNodeSubscriberFirstName.InnerText = "Unknown";
				xmlNodeSubscriberLastName.InnerText = "Unknown";
				xmlNodeSubscriberDOB.InnerText = "99/99/9999";
				GenderCode = "?";
			}
			else {
				xmlNodeSubscriberFirstName.InnerText = dciEligibilityValues.Subscriber.FName;
				xmlNodeSubscriberLastName.InnerText = dciEligibilityValues.Subscriber.LName;
				xmlNodeSubscriberDOB.InnerText = dciEligibilityValues.Subscriber.Birthdate;
				GenderCode = dciEligibilityValues.Subscriber.IsFemale ? "F" : "M";
			}
			xmlNodeSubscriberName.AppendChild(xmlNodeSubscriberFirstName);
			xmlNodeSubscriberName.AppendChild(xmlNodeSubscriberLastName);
			xmlNodeSubscriberSubscriber.InnerText = textSubscriberID.Text;
			xmlNodeSubscriberRelationship.InnerText = RelationShip;
			xmlNodeSubscriberGender.InnerText = GenderCode;
			xmlNodeSubscriber.AppendChild(xmlNodeSubscriberName);
			xmlNodeSubscriber.AppendChild(xmlNodeSubscriberDOB);
			xmlNodeSubscriber.AppendChild(xmlNodeSubscriberSubscriber);
			xmlNodeSubscriber.AppendChild(xmlNodeSubscriberRelationship);
			xmlNodeSubscriber.AppendChild(xmlNodeSubscriberGender);
			xmlNodeElig.AppendChild(xmlNodeSubscriber);
			//  Prepare Information Receiver Node
			XmlNode xmlNodeRenderingProvider = xmlDocument.CreateNode(XmlNodeType.Element,"RenderingProvider","");
			// SPK / AAD 8/13/08 Add Rendering Provider NPI It is same as Info Receiver NPI -- Start
			XmlNode xmlNodeRenderingProviderNPI = xmlDocument.CreateNode(XmlNodeType.Element,"NPI","");
			// SPK / AAD 8/13/08 Add Rendering Provider NPI It is same as Info Receiver NPI -- End
			XmlNode xmlNodeRenderingAddress = xmlDocument.CreateNode(XmlNodeType.Element,"Address","");
			XmlNode xmlNodeRenderingAddressName = xmlDocument.CreateNode(XmlNodeType.Element,"Name","");
			XmlNode xmlNodeRenderingAddressFirstName = xmlDocument.CreateNode(XmlNodeType.Element,"FirstName","");
			XmlNode xmlNodeRenderingAddressLastName = xmlDocument.CreateNode(XmlNodeType.Element,"LastName","");
			// Get Rendering Provider first and lastname
			if(dciEligibilityValues.ProviderPrimary!=null) {
				renderingProviderFirstName = dciEligibilityValues.ProviderPrimary.Value.fName;
				renderingProviderLastName = dciEligibilityValues.ProviderPrimary.Value.lName;
			}
			else {
				renderingProviderFirstName = infoReceiverFirstName;
				renderingProviderLastName = infoReceiverLastName;
			};
			xmlNodeRenderingAddressFirstName.InnerText = renderingProviderFirstName;
			xmlNodeRenderingAddressLastName.InnerText = renderingProviderLastName;
			xmlNodeRenderingAddressName.AppendChild(xmlNodeRenderingAddressFirstName);
			xmlNodeRenderingAddressName.AppendChild(xmlNodeRenderingAddressLastName);
			XmlNode xmlNodeRenderingAddressLine1 = xmlDocument.CreateNode(XmlNodeType.Element,"AddressLine1","");
			XmlNode xmlNodeRenderingAddressLine2 = xmlDocument.CreateNode(XmlNodeType.Element,"AddressLine2","");
			XmlNode xmlNodeRenderingPhone = xmlDocument.CreateNode(XmlNodeType.Element,"Phone","");
			XmlNode xmlNodeRenderingCity = xmlDocument.CreateNode(XmlNodeType.Element,"City","");
			XmlNode xmlNodeRenderingState = xmlDocument.CreateNode(XmlNodeType.Element,"State","");
			XmlNode xmlNodeRenderingZip = xmlDocument.CreateNode(XmlNodeType.Element,"Zip","");
			xmlNodeRenderingProviderNPI.InnerText = xmlNodeInfoReceiverProviderNPI.InnerText;
			xmlNodeRenderingAddressLine1.InnerText = practiceAddress1;
			xmlNodeRenderingAddressLine2.InnerText = practiceAddress2;
			xmlNodeRenderingPhone.InnerText = practicePhone;
			xmlNodeRenderingCity.InnerText = practiceCity;
			xmlNodeRenderingState.InnerText = practiceState;
			xmlNodeRenderingZip.InnerText = practiceZip;
			xmlNodeRenderingAddress.AppendChild(xmlNodeRenderingAddressName);
			xmlNodeRenderingAddress.AppendChild(xmlNodeRenderingAddressLine1);
			xmlNodeRenderingAddress.AppendChild(xmlNodeRenderingAddressLine2);
			xmlNodeRenderingAddress.AppendChild(xmlNodeRenderingPhone);
			xmlNodeRenderingAddress.AppendChild(xmlNodeRenderingCity);
			xmlNodeRenderingAddress.AppendChild(xmlNodeRenderingState);
			xmlNodeRenderingAddress.AppendChild(xmlNodeRenderingZip);
			XmlNode xmlNodeRenderingCredential = xmlDocument.CreateNode(XmlNodeType.Element,"Credential","");
			XmlNode xmlNodeRenderingCredentialType = xmlDocument.CreateNode(XmlNodeType.Element,"Type","");
			XmlNode xmlNodeRenderingCredentialValue = xmlDocument.CreateNode(XmlNodeType.Element,"Value","");
			xmlNodeRenderingCredentialType.InnerText = "TJ";
			xmlNodeRenderingCredentialValue.InnerText = "123456789";
			xmlNodeRenderingCredential.AppendChild(xmlNodeRenderingCredentialType);
			xmlNodeRenderingCredential.AppendChild(xmlNodeRenderingCredentialValue);
			XmlNode xmlNodeRenderingTaxonomyCode = xmlDocument.CreateNode(XmlNodeType.Element,"TaxonomyCode","");
			xmlNodeRenderingTaxonomyCode.InnerText = TaxoCode;
			xmlNodeRenderingProvider.AppendChild(xmlNodeRenderingAddress);
			// SPK / AAD 8/13/08 Add Rendering Provider NPI It is same as Info Receiver NPI -- Start
			xmlNodeRenderingProvider.AppendChild(xmlNodeRenderingProviderNPI);
			// SPK / AAD 8/13/08 Add NPI -- End
			xmlNodeRenderingProvider.AppendChild(xmlNodeRenderingCredential);
			xmlNodeRenderingProvider.AppendChild(xmlNodeRenderingTaxonomyCode);
			//  Append RenderingProvider To EligNode
			xmlNodeElig.AppendChild(xmlNodeRenderingProvider);
			return xmlDocument.OuterXml;
		}

		private void ProcessEligibilityResponseDentalXchange(string DCIResponse) {
			XmlDocument xmlDocument = new XmlDocument();
			XmlNode xmlNodeIsEligible;
			string IsEligibleStatus;
			xmlDocument.LoadXml(DCIResponse);
			xmlNodeIsEligible = xmlDocument.SelectSingleNode("EligBenefitResponse/isEligible");
			switch(xmlNodeIsEligible.InnerText) {
				case "0": // SPK
					// HINA Added 9/2. 
					// Open new form to display complete response Detail
					using(Form formDisplayEligibilityResponse = new FormEligibilityResponseDisplay(xmlDocument,_patPlan.PatNum)) {
						formDisplayEligibilityResponse.ShowDialog();
					}
					break;
				case "1": // SPK
					// Process Error code and Message Node AAD
					XmlNode xmlNodeErrorCode;
					XmlNode xmlNodeErrorMessage;
					xmlNodeErrorCode = xmlDocument.SelectSingleNode("EligBenefitResponse/Response/ErrorCode");
					xmlNodeErrorMessage = xmlDocument.SelectSingleNode("EligBenefitResponse/Response/ErrorMsg");
					IsEligibleStatus = textSubscriber.Text + " is Not Eligible. Error Code:";
					IsEligibleStatus += xmlNodeErrorCode.InnerText + " Error Description:" + xmlNodeErrorMessage.InnerText;
					MessageBox.Show(IsEligibleStatus);
					break;
				default:
					IsEligibleStatus = textSubscriber.Text + " Eligibility status is Unknown";
					MessageBox.Show(IsEligibleStatus);
					break;
			}
		}

		#endregion

		private bool IsEmployerValid() {
			InsPlan insPlanDB=GetPlanOfPatPlan();
			if(insPlanDB==null) {
				return false;
			}
			bool hasExistingEmployerChanged=(insPlanDB.CarrierNum!=0 && insPlanDB.EmployerNum!=_insPlan.EmployerNum && insPlanDB.PlanNum==_insPlan.PlanNum);//not new insplan and employer db not same as selection and insplan still used.
			if(_employerNameOrig=="") {//no employer was previously entered.
				if(textEmployer.Text=="") {
					//no change
				}
				else {
					if(!Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {//Employer was changed and they don't have perms to make new insplan (they picked plan from list).
						//Validate plan's employer in DB
						Employer employerDB=Employers.GetByName(textEmployer.Text);
						if(employerDB==null) {
							MsgBox.Show(this,"The Employer for this insurance plan has been combined or deleted since the plan was loaded.  Please choose another insurance plan.");
							return false;
						}
						if(hasExistingEmployerChanged) {//not a new insplan, and the employer was changed compared to what's in the DB.
							MsgBox.Show(this,"The Employer for this insurance plan has been changed since the plan was loaded.  Please choose another insurance plan.");
							return false;
						}
					}
					else { 
						//They do have perms and they chose an insurance plan or entered employer manually.  Could have entered in emp manually or picked from list, we don't care
					}
				}
			}
			else {//an employer was previously entered
				if(textEmployer.Text=="") {
					if(!Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {//Employer is now empty.  Need to see if the insplan in DB also has empty employer, or if someone else put one on it.
						if(hasExistingEmployerChanged) {//Not a new insplan and employer was changed
							MsgBox.Show(this,"The Employer for this insurance plan has been changed since the plan was loaded.  Please choose another insurance plan.");
							return false;
						}
					}
				}
				//if text has changed
				else if(_employerNameOrig!=textEmployer.Text) {//Employer text was changed since the window was loaded (picked from list or manually edited)
					if(!Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {//Without permission, they must have picked from list.  Verify employer still exists.  If it does, verify the insplan still has same employer.
						Employer employerDB=Employers.GetByName(textEmployer.Text);
						if(employerDB==null) {
							MsgBox.Show(this,"The Employer for this insurance plan has been combined or deleted since the plan was loaded.  Please choose another insurance plan.");
							return false;
						}						
						if(hasExistingEmployerChanged) {//Not a new insplan and employer was changed.
							MsgBox.Show(this,"The Employer for this insurance plan has been changed since the plan was loaded.  Please choose another insurance plan.");
							return false;
						}
					}
					else {//Are authorized
						if(_employerNameCur==textEmployer.Text) { //They picked from list and didn't change it manually.
							Employer employerDB=Employers.GetByName(textEmployer.Text);
							if(employerDB==null && !MsgBox.Show(this,MsgBoxButtons.YesNo,"The Employer entered for this insurance plan has been combined or deleted since the plan was loaded.  Do you want to override those changes?")) {
								return false;
							}
						
							if(hasExistingEmployerChanged && !MsgBox.Show(this,MsgBoxButtons.YesNo,"The Employer for this insurance plan has been changed since the plan was loaded.  Do you want to override those changes?")) {
								return false;
							}
						}
						else {
							//They changed it manually we don't care if it exists or not.
						}
					}
				}
				else {
					//Employer wasn't changed.
				}
			}
			return true;
		}

		private bool IsCarrierValid() {
			Carrier carrierForm=GetCarrierFromForm();
			InsPlan insPlanDB=GetPlanOfPatPlan();//Can have CarrierNum==0 if this is a new plan.
			if(insPlanDB==null) {
				return false;
			}
			bool hasExistingCarrierChanged=(insPlanDB.CarrierNum!=_carrier.CarrierNum && insPlanDB.CarrierNum!=0 && insPlanDB.CarrierNum!=_carrierNumOrig);
			if(_carrier.CarrierNum!=_carrierNumOrig && Carriers.Compare(carrierForm,_carrier)) {//Carrier was changed via "Pick From List" and not edited manually
				if(Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {
					if(Carriers.GetCarrierDB(_carrier.CarrierNum)==null && !MsgBox.Show(this,MsgBoxButtons.YesNo,"The Carrier selected has been combined or deleted since it was last picked.  Would you like to override those changes?")) {//Someone deleted/combined the carrier while the window was open.
						return false;
					}
					if(hasExistingCarrierChanged && !MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected insurance plan has had its Carrier changed since it was loaded.  Would you like to override those changes?")) {//Someone changed this insplan's carrier while the window was open.
						return false;
					}
				}
				else {//Not authorized
					if(Carriers.GetCarrierDB(_carrier.CarrierNum)==null) {
						MsgBox.Show(this,"The selected insurance plan has had its carrier combined or deleted since it was last picked.  Please choose another.");
						return false;
					}
					if(hasExistingCarrierChanged) {//Someone changed this insplan's carrier while the window was open.
						MsgBox.Show(this,"The selected insurance plan has had its Carrier changed since it was loaded.  Please choose another.");
						return false;
					}
				}
			}
			else if(!Carriers.Compare(carrierForm,_carrier)) {//Carrier edited manually (doesn't matter if it was picked from list or not, user without perms can't edit manually)
				if(hasExistingCarrierChanged && !MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected insurance plan has had its Carrier changed since it was loaded.  Would you like to override those changes?")) {//Someone changed this insplan's carrier while the window was open.
					return false;
				}
				//No need to look up if the carrier entered manually exists.  We can't tell if it doesn't exist or if it was deleted while the form was open.
				//If we look up a carrier using the info in the form, if it exists, then fine.  If it doesn't exist, is it because it was manually edited, or because someone else deleted it.
			}
			else if(_insPlanOld.PlanNum!=_insPlan.PlanNum) {//Plan was picked from list
				if(Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {
					if(insPlanDB.CarrierNum!=_carrier.CarrierNum && !MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected insurance plan has had its Carrier changed since it was loaded.  Would you like to override those changes?")) {
						return false;
					}
				}
				else {//Not authorized
					if(insPlanDB.CarrierNum!=_carrier.CarrierNum) {
						MsgBox.Show(this,"The selected insurance plan has had its Carrier changed since it was loaded.  Please choose another.");
						return false;
					}
				}
			}
			else {//Carrier information is the same from when it was loaded into the form and "Pick From List" wasn't used to change information.
				//Always use what's in the DB, no warnings
			}
			return true;
		}

		private Carrier GetCarrierFromForm() {
			Carrier carrier=new Carrier();
			carrier.CarrierName=textCarrier.Text;
			carrier.Phone=textPhone.Text;
			carrier.Address=textAddress.Text;
			carrier.Address2=textAddress2.Text;
			carrier.City=textCity.Text;
			carrier.State=textState.Text;
			carrier.Zip=textZip.Text;
			carrier.ElectID=textElectID.Text;
			carrier.NoSendElect=comboSendElectronically.GetSelected<NoSendElectType>();
			return carrier;
		}

		///<summary>Used from butGetElectronic_Click and from butOK_Click.  Returns false if unable to complete.  Also fills SubCur if not null.
		///isSaving: also asks about the received claims of a carrier whose name changes.  A new carrier, employer or fee schedule is made at the end,
		///after every check and question, so that Cancel or No leaves nothing behind.</summary>
		private bool FillPlanCurFromForm(bool isSaving=false) {
			if(_textLimits.IsTooLong()) {
				return false;
			}
			if(!textDateEffect.IsValid()
				|| !textDateTerm.IsValid()
				|| !textDateLastVerifiedBenefits.IsValid()
				|| !textDateLastVerifiedPatPlan.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return false;
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				if(textPlanFlag.Text!="" && textPlanFlag.Text!="A" && textPlanFlag.Text!="V" && textPlanFlag.Text!="N") {
					MsgBox.Show(this,"Plan flag must be A, V, N, or blank.");
					return false;
				}
				if(textPlanFlag.Text=="") {
					if(checkIsPMP.Checked) {
						MsgBox.Show(this,"The provincial medical plan checkbox must be unchecked when the plan flag is blank.");
						return false;
					}
				}
				else {
					if(!checkIsPMP.Checked) {
						MsgBox.Show(this,"The provincial medical plan checkbox must be checked when the plan flag is not blank.");
						return false;
					}
					if(textPlanFlag.Text=="A") {
						if(textCanadianDiagCode.Text=="" || textCanadianDiagCode.Text!=Canadian.TidyAN(textCanadianDiagCode.Text,textCanadianDiagCode.Text.Length,true)) {
							MsgBox.Show(this,"When plan flag is set to A, diagnostic code must be set and must be 6 characters or less in length.");
							return false;
						}
						if(textCanadianInstCode.Text=="" || textCanadianInstCode.Text!=Canadian.TidyAN(textCanadianInstCode.Text,textCanadianInstCode.Text.Length,true)) {
							MsgBox.Show(this,"When plan flag is set to A, institution code must be set and must be 6 characters or less in length.");
							return false;
						}
					}
				}
			}
			if(textSubscriberID.Text=="" && _insSub!=null) {
				MsgBox.Show(this,"Subscriber ID not allowed to be blank.");
				return false;
			}
			if(Carriers.IsNameBlank(textCarrier.Text)) {
				MsgBox.Show(this,"Carrier not allowed to be blank.");
				return false;
			}
			if(_patPlan!=null && !textOrdinal.IsValid()) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				return false;
			}
			if(comboRelationship.SelectedIndex==-1 && comboRelationship.Items.Count>0) {
				MsgBox.Show(this,"Relationship to Subscriber is not allowed to be blank.");
				return false;
			}
			if(_patPlan!=null && !IsEmployerValid()) {
				return false;
			}
			if(_patPlan!=null && !IsCarrierValid()) {
				return false;
			}
			if(!textOrthoAutoFee.IsValid()) {//else it is stored as 0
				MsgBox.Show(this,"Please enter a valid amount for 'Ortho Auto Fee'.");
				return false;
			}
			if(!textPerVisitPatAmount.IsValid()) {
				MsgBox.Show(this,"Please enter a valid amount for 'Patient Copay' in the 'Other Ins Info' tab.");
				return false;
			}
			if(!textPerVisitInsAmount.IsValid()) {
				MsgBox.Show(this,"Please enter a valid amount for 'Insurance' in the 'Other Ins Info' tab.");
				return false;
			}
			if(_insSub!=null) {
				//Subscriber: Only changed when user clicks change button.
				_insSub.SubscriberID=textSubscriberID.Text;
				_insSub.DateEffective=PIn.Date(textDateEffect.Text);
				_insSub.DateTerm=PIn.Date(textDateTerm.Text);
				_insSub.ReleaseInfo=checkRelease.Checked;
				_insSub.AssignBen=checkAssign.Checked;
				_insSub.SubscNote=textSubscNote.Text;
				//MonthRenew already handled inside benefit window.
			}
			_insPlan.GroupName=textGroupName.Text;
			_insPlan.GroupNum=textGroupNum.Text;
			_insPlan.RxBIN=textBIN.Text;
			_insPlan.DivisionNo=textDivisionNo.Text;//only visible in Canada
			//plantype already handled.
			if(comboClaimForm.SelectedIndex!=-1) {
				_insPlan.ClaimFormNum=comboClaimForm.GetSelected<ClaimForm>().ClaimFormNum;
			}
			_insPlan.UseAltCode=checkAlternateCode.Checked;
			_insPlan.CodeSubstNone=checkCodeSubst.Checked;
			_insPlan.HasPpoSubstWriteoffs=checkPpoSubWo.Checked;
			_insPlan.IsMedical=checkIsMedical.Checked;
			_insPlan.ClaimsUseUCR=checkClaimsUseUCR.Checked;
			_insPlan.IsHidden=checkIsHidden.Checked;
			_insPlan.ShowBaseUnits=checkShowBaseUnits.Checked;
			if(comboFeeSched.SelectedIndex==0) {
				_insPlan.FeeSched=0;
			}
			else if(comboFeeSched.SelectedIndex == -1) {//Hidden fee schedule selected in comboFeeSched
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected Fee Schedule has been hidden. Are you sure you want to continue?")) {
					return false;
				}
				_dictAnswers[InsPlanEditCalls.CodeHiddenFeeSched]=InsuranceCalls.Yes;
				_insPlan.FeeSched=_insPlanOriginal.FeeSched;
			}
			else{
				_insPlan.FeeSched=comboFeeSched.GetSelected<FeeSched>().FeeSchedNum;
			}
			if(comboCopay.SelectedIndex==0) {
				if(comboPlanType.SelectedIndex==(int)InsPlanTypeComboItem.PPOFixedBenefit) {
					MsgBox.Show(this,"Fixed Benefit insurance plans require a Fixed Benefit Amounts fee schedule to be selected.");
					return false;
				}
				_insPlan.CopayFeeSched=0;//none
			}
			else if(comboCopay.SelectedIndex==-1) {//CopayFeeSched is hidden or switching to/from PPO Fixed Benefits plan
				if(IsFixedBenefitMismatch(FeeScheds.GetFirstOrDefault(x => x.FeeSchedNum==comboCopay.GetSelectedKey<FeeSched>(x=>x.FeeSchedNum)))) {
					MessageBox.Show(Lans.g(this,"PPO Fixed Benefits Fee Schedules can only be assigned to PPO Fixed Benefits plan types. "
						+"Please make a valid selection from ")+labelCopayFeeSched.Text);
					return false;	
				}
				if(MessageBox.Show(this,Lans.g(this,"The selected ")+labelCopayFeeSched.Text
					+Lan.g(this," fee schedule has been hidden. Are you sure you want to continue?"),"",MessageBoxButtons.YesNo)==DialogResult.No) 
				{
					return false;
				}
				_dictAnswers[InsPlanEditCalls.CodeHiddenFeeSched]=InsuranceCalls.Yes;
				_insPlan.CopayFeeSched=_insPlanOriginal.CopayFeeSched;//No change, maintain hidden feesched.
			}
			else{
				_insPlan.CopayFeeSched=comboCopay.GetSelected<FeeSched>().FeeSchedNum;
			}
			bool isOutOfNetworkFeeSchedByName=false;
			if(comboOutOfNetwork.SelectedIndex==0) {
				_insPlan.AllowedFeeSched=0;
				isOutOfNetworkFeeSchedByName=(IsNewPlan
					&& _insPlan.PlanType==""//percentage
					&& PrefC.GetEnum<AllowedFeeSchedsAutomate>(PrefName.AllowedFeeSchedsAutomate)==AllowedFeeSchedsAutomate.LegacyBlueBook);
			}
			else if(comboOutOfNetwork.SelectedIndex==-1) {//Hidden fee schedule selected in comboAllowedFeeSched
				if(comboOutOfNetwork.Enabled 
					&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected Out Of Network fee schedule has been hidden. Are you sure you want to continue?"))
				{
					return false;
				}
				if(comboOutOfNetwork.Enabled) {
					_dictAnswers[InsPlanEditCalls.CodeHiddenFeeSched]=InsuranceCalls.Yes;
				}
				_insPlan.AllowedFeeSched=_insPlanOriginal.AllowedFeeSched;//No change, maintain hidden feesched.
			}
			else{
				_insPlan.AllowedFeeSched=comboOutOfNetwork.GetSelected<FeeSched>().FeeSchedNum;
			}
			if(comboManualBlueBook.SelectedIndex==-1) {
				if(comboManualBlueBook.Enabled
					&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"The selected Manual Blue book fee schedule has been hidden. Are you sure you want to continue?"))
				{
					return false;
				}
				if(comboManualBlueBook.Enabled) {
					_dictAnswers[InsPlanEditCalls.CodeHiddenFeeSched]=InsuranceCalls.Yes;
				}
				_insPlan.ManualFeeSchedNum=_insPlanOriginal.ManualFeeSchedNum;//No change, maintain hidden feesched.
			}
			else {
				_insPlan.ManualFeeSchedNum=comboManualBlueBook.GetSelected<FeeSched>().FeeSchedNum;
			}
			_insPlan.CobRule=(EnumCobRule)comboCobRule.SelectedIndex;
			//Canadian------------------------------------------------------------------------------------------
			_insPlan.CanadianPlanFlag=textPlanFlag.Text;//validated
			_insPlan.CanadianDiagnosticCode=textCanadianDiagCode.Text;//validated
			_insPlan.CanadianInstitutionCode=textCanadianInstCode.Text;//validated
			//Canadian end---------------------------------------------------------------------------------------
			_insPlan.TrojanID=textTrojanID.Text;
			_insPlan.PlanNote=textPlanNote.Text;
			_insPlan.HideFromVerifyList=checkDontVerify.Checked;
			//Ortho----------------------------------------------------------------------------------------------
			if(PrefC.GetBool(PrefName.OrthoEnabled)) {//else FillOrtho fills none of these boxes, and the plan keeps what it has
				OrthoClaimType[] OrthoClaimTypeArray=(OrthoClaimType[])Enum.GetValues(typeof(OrthoAutoProcFrequency));
				_insPlan.OrthoType=0;
				if(comboOrthoClaimType.SelectedIndex!=-1) {
					_insPlan.OrthoType=(OrthoClaimType)OrthoClaimTypeArray.GetValue(comboOrthoClaimType.SelectedIndex);
				}
				_insPlan.OrthoAutoProcCodeNumOverride=0;//overridden by practice default.
				if(_procedureCodeOrthoAuto!=null) {
					_insPlan.OrthoAutoProcCodeNumOverride=_procedureCodeOrthoAuto.CodeNum;
				}
				_insPlan.OrthoAutoProcFreq=0;
				if(comboOrthoAutoProcPeriod.SelectedIndex!=-1) {
					_insPlan.OrthoAutoProcFreq=(OrthoAutoProcFrequency)OrthoClaimTypeArray.GetValue(comboOrthoAutoProcPeriod.SelectedIndex);
				}
				_insPlan.OrthoAutoClaimDaysWait=0;
				if(checkOrthoWaitDays.Checked) {
					_insPlan.OrthoAutoClaimDaysWait=30;
				}
				_insPlan.OrthoAutoFeeBilled=PIn.Double(textOrthoAutoFee.Text);
			}
			_insPlan.PerVisitPatAmount=PIn.Double(textPerVisitPatAmount.Text);
			_insPlan.PerVisitInsAmount=PIn.Double(textPerVisitInsAmount.Text);
			if(!FillCarrierOfPlan(isSaving)) {
				return false;
			}
			if(IsMadeByTheApi(isSaving)) {
				return true;//the employer by its name and the out of network fee schedule, with the save
			}
			if(!GetEmployerNum()) {
				return false;
			}
			if(isOutOfNetworkFeeSchedByName && !InsuranceCalls.IsOn()) {//through the API the schedule is made by Save, not for a benefits request
				//add a fee schedule if needed
				FeeSched feeSched=FeeScheds.GetByExactName(_carrier.CarrierName,FeeScheduleType.OutNetwork);
				if(feeSched==null) {
					feeSched=new FeeSched();
					feeSched.Description=_carrier.CarrierName;
					feeSched.FeeSchedType=FeeScheduleType.OutNetwork;
					//sched.IsNew=true;
					feeSched.IsGlobal=true;
					feeSched.ItemOrder=FeeScheds.GetCount();
					FeeScheds.Insert(feeSched);
					DataValid.SetInvalid(InvalidType.FeeScheds);
				}
				_insPlan.AllowedFeeSched=feeSched.FeeSchedNum;
			}
			return true;
		}

		///<summary>Sets the plan's carrier to the one of the form: the same one, one found, or a new one, made last.  Returns false if the user has to
		///choose another carrier or cancels.</summary>
		private bool FillCarrierOfPlan(bool isSaving) {
			Carrier carrierNew=null;//set when the carrier of the form does not exist yet
			_carrierTyped=null;
			Carrier carrierOld=_carrier.Copy();
			if(Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {//User has the ability to edit carrier information.  Check for matches, create new Carrier if applicable.
				Carrier carrierForm=GetCarrierFromForm();
				if(_carrier.CarrierNum==_carrierNumOrig && Carriers.Compare(carrierForm,_carrier) && _insPlan.PlanNum==_insPlanOld.PlanNum) {
					//carrier is the same as it was originally, use what's in db if editing a patient's patplan.
					if(_patPlan!=null) {
						InsPlan insPlanDB=GetPlanOfPatPlan();
						if(insPlanDB==null) {
							return false;
						}
						_carrier=Carriers.GetCarrier(insPlanDB.CarrierNum);
						_insPlanOriginal.CarrierNum=_carrier.CarrierNum;
					}
					else {
						//Someone could have changed the insplan while the user was editing this window, do not overwrite the other users changes.
						InsPlan insPlanDB=_insPlanEditDataNow.GetPlanNow(_insPlan.PlanNum);
						if(insPlanDB==null) {
							MsgBox.Show(this,"Insurance plan has been combined or deleted since the window was opened.  Please press Cancel to continue and refresh the list of insurance plans.");
							return false;
						}
						_carrier=Carriers.GetCarrier(insPlanDB.CarrierNum);
						_insPlanOriginal.CarrierNum=_carrier.CarrierNum;
					}
				}
				else {
					long carrierNumFound=Carriers.GetIdenticalNum(carrierForm,carrierOld);
					if(carrierNumFound==0) {
						carrierNew=carrierForm;
					}
					else {
						_carrier=carrierForm;
						_carrier.CarrierNum=carrierNumFound;
					}
				}
			}
			else {//User does not have permission to edit carrier information.  
				//We don't care if carrier info is changed, only if it's removed.  
				//If it's removed, have them choose another.  If it's simply changed, just use the same prikey.
				if(Carriers.GetCarrier(_carrier.CarrierNum).CarrierName=="" && _insPlan.PlanNum!=_insPlanOld.PlanNum) {//Carrier not found, it must have been deleted or combined
					MsgBox.Show(this,"Selected carrier has been combined or deleted.  Please choose another insurance plan.");
					return false;
				}
				else if(_insPlan.PlanNum==_insPlanOld.PlanNum) {//Didn't switch insplan, they were only viewing.
					long planNumDb=_insPlanOld.PlanNum;
					if(_patPlan!=null) {
						//Another user could have edited this patient's plan at the same time and could have changed something about the pat plan so we need
						//to go to the database an make sure that we are "not changing anything" by saving potentially stale data to the db.
						//If we don't do this, then we would end up overriding any changes that other users did while we were in this edit window.
						InsPlan insPlanOfPatPlan=GetPlanOfPatPlan();
						if(insPlanOfPatPlan==null) {
							return false;
						}
						planNumDb=insPlanOfPatPlan.PlanNum;
					}
					InsPlan insPlanDB=_insPlanEditDataNow.GetPlanNow(planNumDb);
					if(insPlanDB==null) {
						MsgBox.Show(this,"Insurance plan has been combined or deleted since the window was opened.  Please press Cancel to continue and refresh the list of insurance plans.");
						return false;
					}
					_carrier=Carriers.GetCarrier(insPlanDB.CarrierNum);
					_insPlanOriginal.CarrierNum=_carrier.CarrierNum;
				}
			}
			string carrierNameNew=carrierNew?.CarrierName;
			if(carrierNew==null) {
				_insPlan.CarrierNum=_carrier.CarrierNum;
				if(_insPlan.CarrierNum!=_insPlanOriginal.CarrierNum) {
					carrierNameNew=Carriers.GetCarrier(_insPlan.CarrierNum).CarrierName;
				}
			}
			//The CarrierNum could change but the CarrierName might not.  Only warn if the name changes.
			if(isSaving 
				&& carrierNameNew!=null
				&& carrierNameNew!=Carriers.GetCarrier(_insPlanOriginal.CarrierNum).CarrierName
				&& !CheckForReceivedClaims())
			{
				return false;
			}
			if(carrierNew==null) {
				return true;
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Carrier not found.  Create new carrier?")) {
					return false;
				}
				using FormCarrierEdit formCarrierEdit=new FormCarrierEdit();
				formCarrierEdit.IsNew=true;
				formCarrierEdit.CarrierCur=Carriers.GetForSplit(carrierNew,carrierOld);
				formCarrierEdit.ShowDialog();
				if(formCarrierEdit.DialogResult!=DialogResult.OK) {
					return false;
				}
				_carrier=formCarrierEdit.CarrierCur;
			}
			else if(IsMadeByTheApi(isSaving)) {
				_carrierTyped=carrierNew;
				return true;
			}
			else {
				_carrier=Carriers.GetIdentical(carrierNew,carrierOld: carrierOld);
			}
			_insPlan.CarrierNum=_carrier.CarrierNum;
			return true;
		}

		///<summary>Warns user if there are received claims for this plan.  Returns true if user wants to proceed, or if there are no received claims for this plan.  Returns false if the user aborts.</summary>
		private bool CheckForReceivedClaims() {
			if(InsPlanEditData.IsOn()) {
				return true;//the API counts them and asks (carrier_received_claims)
			}
			//_patPlan will be null if editing insurance plans from Lists > Insurance Plans.
			long patNum=_patPlan?.PatNum??0;
			int claimCount=0;
			if(patNum==0) {//Editing insurance plans from Lists > Insurance Plans.
				//Check all claims for plan
				claimCount=Claims.GetCountReceived(_insPlanOriginal.PlanNum);
				if(claimCount!=0) {
					if(MessageBox.Show(Lan.g(this,"There are")+" "+claimCount+" "+Lan.g(this,"received claims for this insurance plan that will have the carrier changed")+".  "+Lan.g(this,"You should NOT do this if the patient is changing insurance")+".  "+Lan.g(this,"Use the Drop button instead")+".  "+Lan.g(this,"Continue")+"?","",MessageBoxButtons.OKCancel)==DialogResult.Cancel) {
						return false; //abort
					}
				}
			}
			else {//Editing insurance plans from Family module.
				if(radioChangeAll.Checked==true) {//Check radio button
					claimCount=Claims.GetCountReceived(_insPlanOriginal.PlanNum);
					if(claimCount!=0) {//Check all claims for plan
						if(MessageBox.Show(Lan.g(this,"There are")+" "+claimCount+" "+Lan.g(this,"received claims for this insurance plan that will have the carrier changed")+".  "+Lan.g(this,"You should NOT do this if the patient is changing insurance")+".  "+Lan.g(this,"Use the Drop button instead")+".  "+Lan.g(this,"Continue")+"?","",MessageBoxButtons.OKCancel)==DialogResult.Cancel) {
							return false; //abort
						}
					}
				}
				else {//Check claims for plan and patient only
					claimCount=Claims.GetCountReceived(_insPlanOriginal.PlanNum,_patPlan.InsSubNum);
					if(claimCount!=0) {
						if(MessageBox.Show(Lan.g(this,"There are")+" "+claimCount+" "+Lan.g(this,"received claims for this insurance plan that will have the carrier changed")+".  "+Lan.g(this,"You should NOT do this if the patient is changing insurance")+".  "+Lan.g(this,"Use the Drop button instead")+".  "+Lan.g(this,"Continue")+"?","",MessageBoxButtons.OKCancel)==DialogResult.Cancel) {
							return false; //abort
						}
					}
				}
			}
			if(claimCount!=0) {
				_dictAnswers[InsPlanEditCalls.CodeReceivedClaims]=InsuranceCalls.Yes;
			}
			return true;
		}

		///<summary>Enables/disables Out of network and Manual Blue Book ComboBoxes depending on if the blue book checkbox is visible and checked.</summary>
		private void SetAllowedFeeScheduleControls() {
			if(checkUseBlueBook.Checked && checkUseBlueBook.Visible) {
				comboOutOfNetwork.Enabled=false;
				comboManualBlueBook.Enabled=true;
			}
			else {
				comboOutOfNetwork.Enabled=true;
				comboManualBlueBook.Enabled=false;
			}
		}

		private void checkUseBlueBook_CheckedChanged(object sender,EventArgs e) {
			_insPlan.IsBlueBookEnabled=checkUseBlueBook.Checked;
			SetAllowedFeeScheduleControls();
		}

		private void comboFeeSched_SelectionChangeCommitted(object sender,EventArgs e) {
			if(_insPlan.PlanType=="" && comboFeeSched.SelectedIndex > 0) {
				checkUseBlueBook.Checked=false; // started with no fee sched, selected one
			}
			if(_insPlan.PlanType=="" && comboFeeSched.SelectedIndex <= 0) {
				checkUseBlueBook.Checked=true; // had a fee sched, selected none
			}
		}

		private void butSubstCodes_Click(object sender,EventArgs e) {
			InsPlan insPlanCurCopy=_insPlan.Copy();
			insPlanCurCopy.CodeSubstNone=checkCodeSubst.Checked;
			using FormInsPlanSubstitution formInsPlanSubstitution=new FormInsPlanSubstitution(insPlanCurCopy);
			formInsPlanSubstitution.ListSubstitutionLinks=_listSubstitutionLinks;
			if(_listSubstitutionLinks==null) {
				formInsPlanSubstitution.ListSubstitutionLinksOriginal=_insPlanEditData.GetSubstitutionLinks(_insPlan.PlanNum);
			}
			if(formInsPlanSubstitution.ShowDialog()==DialogResult.OK) {
				checkCodeSubst.Checked=insPlanCurCopy.CodeSubstNone;//Since the user can change this flag in the other window.
				if(_listSubstitutionLinks==null) {
					_listSubstitutionLinksOld=formInsPlanSubstitution.ListSubstitutionLinksOriginal;
				}
				_listSubstitutionLinks=formInsPlanSubstitution.ListSubstitutionLinks;//saved with the plan
			}
		}

		private void butVerifyPatPlan_Click(object sender,EventArgs e) {
			textDateLastVerifiedPatPlan.Text=DateTime.Today.ToShortDateString();
		}

		private void butVerifyBenefits_Click(object sender,EventArgs e) {
			textDateLastVerifiedBenefits.Text=DateTime.Today.ToShortDateString();
		}

		private void butAuditPat_Click(object sender,EventArgs e) {
			if(_patPlan==null) {
				return;
			}
			using FormInsEditPatLog formInsEditPatLog=new FormInsEditPatLog(_patPlan);
			formInsEditPatLog.ShowDialog();
		}

		private void butAudit_Click(object sender,EventArgs e) {
			if(!TryReadNow()) {
				return;
			}
			if(IsPatPlanRemoved()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			//The log of the employer typed, when it exists. Looking at the log must not make one.
			InsPlan insPlanForLogs=_insPlan.Copy();
			if(textEmployer.Text!=_employerNameOrig) {
				insPlanForLogs.EmployerNum=0;
				if(textEmployer.Text!="") {
					insPlanForLogs.EmployerNum=Employers.GetByName(textEmployer.Text)?.EmployerNum??0;
				}
			}
			using FormInsEditLogs formInsEditLogs = new FormInsEditLogs(insPlanForLogs,_listBenefits);
			formInsEditLogs.ShowDialog();
		}

		private void comboOrthoClaimType_SelectionChangeCommitted(object sender,EventArgs e) {
			SetEnabledOrtho();
		}

		private void butPatOrtho_Click(object sender,EventArgs e) {
			if(comboOrthoClaimType.SelectedIndex != (int)OrthoClaimType.InitialPlusPeriodic) {
				MsgBox.Show(this,"To view this setup window, the insurance plan must be set to have an Ortho Claim Type of Initial Plus Periodic.");
				return;
			}
			if(!textOrthoAutoFee.IsValid()) {
				MsgBox.Show(this,"Please enter a valid amount for 'Ortho Auto Fee'.");
				return;
			}
			double defaultFee=PIn.Double(textOrthoAutoFee.Text);
			string carrierName=PIn.String(textCarrier.Text);
			string subID=PIn.String(textSubscriberID.Text);
			if(defaultFee==0) {
				defaultFee=_insPlan.OrthoAutoFeeBilled;
			}
			if(!FormOrthoPat.TryGetPatient(this,_patPlan.PatNum,out Patient patient)) {
				return;
			}
			using FormOrthoPat formOrthoPat = new FormOrthoPat(_patPlan,_insPlan,carrierName,subID,defaultFee,patient);
			formOrthoPat.ShowDialog();
		}

		private void butPickOrthoProc_Click(object sender,EventArgs e) {
			using FormProcCodes formProcCodes = new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult == DialogResult.OK) {
				_procedureCodeOrthoAuto=ProcedureCodes.GetProcCode(formProcCodes.CodeNumSelected);
				textOrthoAutoProc.Text=_procedureCodeOrthoAuto.ProcCode;
			}
		}

		private void butDefaultAutoOrthoProc_Click(object sender,EventArgs e) {
			_procedureCodeOrthoAuto=null;
			textOrthoAutoProc.Text=ProcedureCodes.GetProcCode(PrefC.GetLong(PrefName.OrthoAutoProcCodeNum)).ProcCode+" ("+Lan.g(this,"Default")+")";
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(FinishUnansweredRouted()) {//FormInsPlan.Routed.cs
				return;
			}
			#region Validation
			if(!TryReadNow()) {
				return;
			}
			if(IsPatPlanRemoved()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(_insPlan==null || _insPlanEditDataNow.Plan==null) {
				MsgBox.Show(this,"The selected insurance plan was removed by another user and no longer exists.  Open insurance plan again to edit.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(_insSub!=null && _insPlanEditDataNow.IsPlanOfSubscriptionGone(_insSub.PlanNum)) {
				MsgBox.Show(this,"The subscriber's insurance plan was merged by another user and no longer exists.  Open insurance plan again to edit.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!BesideProgram_IsPlanUnchangedElsewhere()) {//FB-2d-2: changed in another window or on another computer since this one opened
				return;
			}
			_dictAnswers.Clear();
			if(DoShowBluebookDeletionMsgBox()) {
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,Lan.g(this,"Changing a plan's PlanType from Category Percentage to another type or having 'Use Blue Book' not checked will make the plan ineligible for Blue Book estimates and will delete all Blue Book data for the plan. Would you like to continue?")))
				{
					return;
				}
				_dictAnswers[InsPlanEditCalls.CodeBlueBookDeleted]=InsuranceCalls.Yes;
			}
			long selectedFilingCodeNum=0;
			if(comboFilingCode.GetSelected<InsFilingCode>()!=null) {
				selectedFilingCodeNum=comboFilingCode.GetSelected<InsFilingCode>().InsFilingCodeNum;
			}
			_insPlan.FilingCode=selectedFilingCodeNum;
			_insPlan.FilingCodeSubtype=0;
			if(comboFilingCodeSubtype.GetSelected<InsFilingCodeSubtype>()!=null) {
				_insPlan.FilingCodeSubtype=comboFilingCodeSubtype.GetSelected<InsFilingCodeSubtype>().InsFilingCodeSubtypeNum;
			}
			_insPlan.InsPlansZeroWriteOffsOnFreqOrAgingOverride=comboZeroWriteOffsOnLimitationOrAging.GetSelected<YN>();
			_insPlan.InsPlansZeroWriteOffsOnAnnualMaxOverride=comboBoxZeroWriteOffsOnAnnualMaxLimitation.GetSelected<YN>();
			#endregion Validation
			#region 1 - Validate Carrier Received Claims
			try {
				//We do not want to block users from creating new plans for subscribers if they do not have the InsPlanChangeAssign permission.
				//Therefore, we will only check the permission if they are editing an old plan.
				if(_insSubOld!=null && _insSubOld.AssignBen!=checkAssign.Checked && !Security.IsAuthorized(EnumPermType.InsPlanChangeAssign)) {
					return;
				}
				if(!FillPlanCurFromForm(isSaving:true)) {//also fills SubCur if not null
					return;
				}
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error Code 1")+".  "+Lan.g(this,"Please contact support")+"\r\n"+"\r\n"+ex.Message+"\r\n"+ex.StackTrace);
				return;
			}
			#endregion 1 - Validate Carrier Received Claims
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS: the rest of this method is one request
				if(SaveRouted()) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			#region 2 - InsPlanChangeAssign Log
			try {
				if(_insSubOld!=null) {//Editing an old plan for a subscriber.
					if(_insSubOld.AssignBen!=checkAssign.Checked) {
						//It is very possible that the user changed the patient associated to the ins sub.
						//We need to make a security log for the most recent patient (_subCur.Subscriber) instead of the original patient (_subOld.Subscriber) that was passed in.
						SecurityLogs.MakeLogEntry(EnumPermType.InsPlanChangeAssign,_insSub.Subscriber,Lan.g(this,"Assignment of Benefits (pay dentist) changed from")
							+" "+(_insSubOld.AssignBen?Lan.g(this,"checked"):Lan.g(this,"unchecked"))+" "
							+Lan.g(this,"to")
							+" "+(checkAssign.Checked?Lan.g(this,"checked"):Lan.g(this,"unchecked"))+" for plan "
							+Carriers.GetCarrier(_insPlan.CarrierNum).CarrierName);
					}
				}
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error Code 2")+".  "+Lan.g(this,"Please contact support")+"\r\n"+"\r\n"+ex.Message+"\r\n"+ex.StackTrace);
				return;
			}
			#endregion 2 - InsPlanChangeAssign Log
			#region 3 - PatPlan
			try {
				//Validation is finished at this point.
				//PatPlan-------------------------------------------------------------------------------------------
				if(_patPlan!=null) {
					if(PIn.Long(textOrdinal.Text)!=_patPlan.Ordinal) {//Ordinal changed by user
						_patPlan.Ordinal=(byte)(PatPlans.SetOrdinal(_patPlan.PatPlanNum,PIn.Int(textOrdinal.Text)));
						_hasOrdinalChanged=true;
					}
					else if(PIn.Long(textOrdinal.Text)!=PatPlans.GetByPatPlanNum(_patPlan.PatPlanNum).Ordinal) {
						//PatPlan's ordinal changed by somebody else and not this user, set it to what's in the DB for this update.
						_patPlan.Ordinal=PatPlans.GetByPatPlanNum(_patPlan.PatPlanNum).Ordinal;
					}
					_patPlan.IsPending=checkIsPending.Checked;
					_patPlan.Relationship=(Relat)comboRelationship.SelectedIndex;
					_patPlan.PatID=textPatID.Text;
					if(_patPlanOld!=null) {
						_patPlanOld.PatID=_patPlanOld.PatID??"";
					}
					PatPlans.Update(_patPlan,_patPlanOld);
					if(!PIn.Date(textDateLastVerifiedPatPlan.Text).Date.Equals(_dateTimePatPlanLastVerified.Date)) {
						InsVerifies.SetDateLastVerified(_patPlan.PatPlanNum,VerifyTypes.PatientEnrollment,PIn.Date(textDateLastVerifiedPatPlan.Text));
					}
					if(!IsNewPatPlan) {//Updated
						InsEditPatLogs.MakeLogEntry(_patPlan,_patPlanOld,InsEditPatLogType.PatPlan);
					}
				}
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error Code 3")+".  "+Lan.g(this,"Please contact support")+"\r\n"+"\r\n"+ex.Message+"\r\n"+ex.StackTrace);
				return;
			}
			//It is okay to set the plan num on the subscriber object at this point.
			//This is mainly for users that do not have the InsPlanEdit permission which should be allowed to manipulate subscribers.
			//The plan num could change again farther down if the user actually has permission to manipulate the ins plan.
			if(_insSub!=null) {
				_insSub.PlanNum=_insPlan.PlanNum;
			}
			#endregion 3 - PatPlan
			#region InsPlan Edit
			//Which plan is written, the one shown or one of this subscription's own, and what happens to its benefits: InsPlanEditSave decides.
			InsPlanEditSave insPlanEditSave=new InsPlanEditSave();
			insPlanEditSave.PlanOpened=_insPlanOld;
			insPlanEditSave.PlanShown=_insPlan;
			insPlanEditSave.PlanShownOriginal=_insPlanOriginal;
			insPlanEditSave.Sub=_insSub;
			insPlanEditSave.PatNum=_patPlan?.PatNum??0;
			insPlanEditSave.ListBenefitsOriginal=_listBenefitsOld;
			insPlanEditSave.ListBenefits=_listBenefits;
			insPlanEditSave.ListSubstitutionLinksOriginal=_listSubstitutionLinksOld;
			insPlanEditSave.ListSubstitutionLinks=_listSubstitutionLinks;
			insPlanEditSave.IsNewPlan=IsNewPlan;
			insPlanEditSave.IsForAll=radioChangeAll.Checked;
			insPlanEditSave.CanEditPlan=Security.IsAuthorized(EnumPermType.InsPlanEdit,true);
			insPlanEditSave.HasInsHist=_didAddInsHistCP;
			try {
				insPlanEditSave.Save();//also sets _insSub.PlanNum
			}
			catch(ApplicationException ex) when(insPlanEditSave.IsDeletingNewPlan) {
				MessageBox.Show(ex.Message);
				string region="5a";
				if(insPlanEditSave.CanEditPlan) {
					region=insPlanEditSave.IsPlanChanged?"6":"5";
				}
				SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,_patPlan?.PatNum??0
					,Lan.g(this,"FormInsPlan region "+region+" delete validation failed.  Plan was not deleted."),_insPlanOld.PlanNum,
					DateTime.MinValue); //new plan, no date needed.
				Close();
				return;
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error Code 4")+".  "+Lan.g(this,"Please contact support")+"\r\n"+"\r\n"+ex.Message+"\r\n"+ex.StackTrace);
				return;
			}
			//Saved: when something below fails and the user presses Save again, only what is changed from here on is saved.
			_listBenefitsOld=_listBenefits.Select(x => x.Copy()).ToList();
			_listSubstitutionLinks=null;
			_listSubstitutionLinksOld=null;
			BesideProgram_KeepPlanStamp(InsPlanEditCheck.GetStampNow(_insPlan.PlanNum));//the stamp of the plan as just saved
			#endregion InsPlan Edit
			#region InsSub Sync
			//The patients whose estimates were computed below, so the appointment estimates of the plan (end of this method) skip them.
			List<long> listPatNumsEstimated=new List<long>();
			try {
				if(!PIn.Date(textDateLastVerifiedBenefits.Text).Date.Equals(_dateTimeInsPlanLastVerified.Date)) {
					InsVerifies.SetDateLastVerified(_insPlan.PlanNum,VerifyTypes.InsuranceBenefit,PIn.Date(textDateLastVerifiedBenefits.Text));
				}
				//PatPlanCur.InsSubNum is already set before opening this window.  There is no possible way to change it from within this window.  Even if PlanNum changes, it's still the same inssub.  And even if inssub.Subscriber changes, it's still the same inssub.  So no change to PatPlanCur.InsSubNum is ever require from within this window.
				if(_insSub!=null) {//Update SubCur if needed
					InsSubs.Update(_insSub);//also saves the other fields besides PlanNum
					if(_insSubOld.Subscriber!=_insSub.Subscriber) {//If the subscriber was changed, include an audit trail entry
						Dictionary<long,string> dictPatNames=Patients.GetPatientNames(new List<long>() { _insSubOld.Subscriber,_insSub.Subscriber });
						//PatPlanCur will be null if editing insurance plans from Lists > Insurance Plans.
						//However, the Change button is invisible from List > Insurance Plans, so we can count on PatPlanCur not null.
						SecurityLogs.MakeLogEntry(EnumPermType.InsPlanChangeSubsc,_patPlan.PatNum,
							Lan.g(this,"Subscriber changed from")+" "+RecordReferenceText.Of(RecordKind.Patient,_insSubOld.Subscriber)+" "
							+Lan.g(this,"to")+" "+RecordReferenceText.Of(RecordKind.Patient,_insSub.Subscriber));//NAMES-2: references, not names
					}
					//Udate all claims, claimprocs, payplans, and etrans that are pointing at the inssub.InsSubNum since it may now be pointing at a new insplan.PlanNum.
					//CLAIMS-MOVE-12 (F4): with the claims area served, a refusal of its part is shown in the API's words and the save goes on.
					InsSubs.SynchPlanNumsForNewPlan(_insSub,isPlanChanged:_insSub.PlanNum!=_insSubOld.PlanNum);
					InsPlans.ComputeEstimatesForSubscriber(_insSub.Subscriber);
					listPatNumsEstimated=InsPlans.GetPatNumsForSubscriber(_insSub.Subscriber);
					InsEditPatLogs.MakeLogEntry(_insSub,_insSubOld,InsEditPatLogType.Subscriber);
				}
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error Code 11")+".  "+Lan.g(this,"Please contact support")+"\r\n"+"\r\n"+ex.Message+"\r\n"+ex.StackTrace);
				return;
			}
			#endregion InsSub Sync
			#region Carrier
			try {
				//Check for changes in the carrier
				Carrier carrierOrig=Carriers.GetCarrier(_insPlanOriginal.CarrierNum);
				Carrier carrierNew=Carriers.GetCarrier(_insPlan.CarrierNum);
				if(_insPlan.CarrierNum!=_insPlanOriginal.CarrierNum) {
					_hasCarrierChanged=true;
					//_patPlan will be null if editing insurance plans from Lists > Insurance Plans.				
					string carrierNameOrig=carrierOrig.CarrierName;
					string carrierNameNew=carrierNew.CarrierName;
					if(carrierNameOrig!=carrierNameNew) {//The CarrierNum could have changed but the CarrierName might not have changed.  Only make an audit entry if the name changed.
						SecurityLogs.MakeLogEntry(EnumPermType.InsPlanChangeCarrierName,_patPlan?.PatNum??0,Lan.g(this,"Carrier name changed in Edit Insurance Plan window from")+" "
							+(string.IsNullOrEmpty(carrierNameOrig)?"blank":carrierNameOrig)+" "+Lan.g(this,"to")+" "
							+(string.IsNullOrEmpty(carrierNameNew)?"blank":carrierNameNew),_insPlan.PlanNum,_insPlanOriginal.SecDateTEdit);
					}
					string message=GetSecurityLogMessage(carrierNew,carrierOrig);
					SecurityLogs.MakeLogEntry(EnumPermType.CarrierEdit,0,message);
				}
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error Code 12")+".  "+Lan.g(this,"Please contact support")+"\r\n"+"\r\n"+ex.Message+"\r\n"+ex.StackTrace);
				return;
			}
			#endregion Carrier
			#region Carrier FeeSched
			try {
				Carrier carrierCur=Carriers.GetCarrier(_insPlan.CarrierNum);
				if(_insPlanOriginal.FeeSched!=0 && _insPlanOriginal.FeeSched!=_insPlan.FeeSched) {
					string feeSchedOld=FeeScheds.GetDescription(_insPlanOriginal.FeeSched);
					string feeSchedNew=FeeScheds.GetDescription(_insPlan.FeeSched);
					string logText=Lan.g(this,"The fee schedule associated with")+" "+RecordReferenceText.Of(RecordKind.InsPlan,_insPlan.PlanNum)+" "+Lan.g(this,"for the carrier")+" "+carrierCur.CarrierName+" "+Lan.g(this,"was changed from")+" "+feeSchedOld+" "+Lan.g(this,"to")+" "+feeSchedNew;
					SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,_patPlan?.PatNum??0,logText,_insPlan?.PlanNum??0,
						_insPlanOriginal.SecDateTEdit);
				}
				if(InsPlanCrud.UpdateComparison(_insPlanOriginal,_insPlan)) {
					string logText=RecordReferenceText.Capitalize(RecordReferenceText.Of(RecordKind.InsPlan,_insPlan.PlanNum))+" "+Lan.g(this,"for the carrier")+" "+carrierCur.CarrierName+" "+Lan.g(this,"has changed.");
					SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,_patPlan?.PatNum??0,logText,_insPlan?.PlanNum??0,
						_insPlanOriginal.SecDateTEdit);
				}
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Error Code 13")+".  "+Lan.g(this,"Please contact support")+"\r\n"+"\r\n"+ex.Message+"\r\n"+ex.StackTrace);
				return;
			}
			#endregion Carrier FeeSched
			//InsBlueBook entries should only exist for category percentage plans.
			//Delete if no longer blue book eligible, otherwise update.
			if(_insPlan.PlanType!="" || !_insPlan.IsBlueBookEnabled) {
				InsBlueBooks.DeleteByPlanNums(_insPlan.PlanNum);
			}
			else {
				InsBlueBooks.UpdateByInsPlan(_insPlan);
			}
			#region Appointment Estimates
			//Open Dental 26.2 (P262-APPT): appointment estimates are updated when the plan is saved, for every patient the plan covers who has a
			//scheduled appointment from today on, not only the subscriber above. Only a user with InsPlanEdit can change the plan or its benefits,
			//so for anyone else nothing that this window saved changes another patient's estimates.
			if(Security.IsAuthorized(EnumPermType.InsPlanEdit,true)) {
				try {
					Cursor=Cursors.WaitCursor;
					InsPlans.ComputeEstimatesForApptsOnPlan(_insPlan.PlanNum,DateTime.Today,listPatNumsEstimated);
				}
				catch(Exception ex) {
					//The plan is saved; only the estimates of other patients' appointments are not brought up to date.
					Cursor=Cursors.Default;
					FriendlyException.Show(Lan.g(this,"The insurance plan was saved, but the estimates of the appointments of other patients on this plan "
						+"could not be updated."),ex);
				}
				finally {
					Cursor=Cursors.Default;
				}
			}
			#endregion Appointment Estimates
			DialogResult=DialogResult.OK;
		}

		///<summary>Check to see if we should show confirmation message to user about deleting bluebook data for the currently populated form. Returns true if the criteria are met to show, false otherwise.</summary>
		private bool DoShowBluebookDeletionMsgBox() {
			bool isBluebookOn=PrefC.GetEnum<AllowedFeeSchedsAutomate>(PrefName.AllowedFeeSchedsAutomate)==AllowedFeeSchedsAutomate.BlueBook;
			if(!isBluebookOn) {//Bluebook feature must be on to warn user.
				return false;
			}
			if(IsNewPlan && _insPlanOld.PlanNum==_insPlanOriginal.PlanNum) {//Never have to warn user because the plan is new and was not picked from the list.
				return false;
			}
			if(_insPlanOriginal.PlanType!="") {//Not Category Percentage plan so not bluebook eligible regardless if fee schedule changes.
				return false;
			}
			if((_insPlanOriginal.IsBlueBookEnabled && !checkUseBlueBook.Checked)	|| (_insPlanOriginal.PlanType=="" && _insPlan.PlanType!="")) {
				//Warn user because we have changed to use a fee schedule or from Category Percentage plan to a non-bluebook eligible plan.
				return true;
			}
			return false;
		}

		private void FormInsPlan_Closing(object sender, System.ComponentModel.CancelEventArgs e) {
			if(InsuranceCalls.IsOn()) {
				if(DialogResult==DialogResult.OK) {
					AfterBillingTypeSetRouted();
				}
				else {
					CancelNewRouted();
				}
				return;
			}
			if(DialogResult==DialogResult.OK) {
				List<long> listPatNumsForAppts=new List<long>();
				if(_patPlan!=null && (_hasDropped || _hasOrdinalChanged || _hasCarrierChanged || IsNewPatPlan || IsNewPlan || _hasDeleted || 
					_insPlan.IsMedical!=_insPlanOld.IsMedical)) 
				{
					listPatNumsForAppts.Add(_patPlan.PatNum);
				}
				if(_insSub!=null && _insSubOld!=null && _insSub.PlanNum!=_insSubOld.PlanNum) {
					//The subscription is on another plan now, picked or new: so are the appointments of everyone it covers.
					listPatNumsForAppts.AddRange(PatPlans.GetListByInsSubNums(new List<long> { _insSub.InsSubNum }).Select(x => x.PatNum));
				}
				AppointmentL.TrySave(this,() => Appointments.UpdateInsPlansForPats(listPatNumsForAppts));
				if(IsNewPatPlan//Only when assigning new insurance
					&& _patPlan.Ordinal==1//Primary insurance.
					&& _insPlan.BillingType!=0//Selection made.
					&& Security.IsAuthorized(EnumPermType.PatientBillingEdit,true)
					&& PrefC.GetBool(PrefName.PatInitBillingTypeFromPriInsPlan))
				{
					SaveBillingTypeOfPlan(_insPlan.BillingType);
				}
				return;
			}
			//So, user cancelled a new entry
			if(IsNewPlan) {//this would also be new coverage
				//warning: If user clicked 'pick from list' button, then we don't want to delete an existing plan used by others
				try {
					if(_insSub!=null) {
						InsSubs.Delete(_insSub.InsSubNum);
					}
					InsPlans.Delete(_insPlanOld,canDeleteInsSub:false,doInsertInsEditLogs:false);//does dependency checking.
					InsEditLogs.DeletePreInsertedLogsForPlanNum(_insPlanOld.PlanNum);
					//Ok to delete these adjustments because we deleted the benefits in Benefits.DeleteForPlan().
					//CLAIMS-MOVE-9 (G8): with the claims area served, the subscriber's delete above (reassignClaimReferences, SubscriberDeleted) deleted
					//every claimproc row of the subscriber, these adjustments with them.
					if(!ClaimsOutsideRouted.IsServedNow()) {
						ClaimProcs.DeleteMany(_arrayListAdj.ToArray().Cast<ClaimProc>().ToList());
					}
				}
				catch(ApplicationException ex) {
					MessageBox.Show(ex.Message);
					SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,_patPlan?.PatNum??0
						,Lan.g(this,"FormInsPlan_Closing delete validation failed.  Plan was not deleted."),_insPlanOld.PlanNum,DateTime.MinValue);//new plan, no date needed.
					return;
				}
			}
			if(IsNewPatPlan) {
				PatPlans.Delete(_patPlan.PatPlanNum);//no need to check dependencies.  Maintains ordinals and recomputes estimates.
			}
		}

		///<summary>Gives the patient the billing type of the new primary plan, when it is another one.</summary>
		private void SaveBillingTypeOfPlan(long billingType) {
			Patient patient=Patients.GetPat(_patPlan.PatNum);
			if(patient.BillingType==billingType) {
				return;
			}
			Patient patNew=patient.Copy();
			patNew.BillingType=billingType;
			if(!SetupListsL.TrySave(() => Patients.Update(patNew,patient))) {
				return;//The plan is saved, the billing type is not.
			}
			//This needs to be the last call due to automation possibily leaving the form in a closing limbo.
			AutomationL.Trigger(EnumAutomationTrigger.BillingTypeSet,null,patNew.PatNum);
			Patients.InsertBillTypeChangeSecurityLogEntry(patient,patNew);
		}

		///<summary>Check if PatPlan was dropped since window was opened. After TryReadNow.</summary>
		private bool IsPatPlanRemoved() {
			if(_patPlan!=null && _insPlanEditDataNow.PatPlan==null) {
				MsgBox.Show(this,TEXT_GONE);
				return true;
			}
			return false;
		}

		///<summary>The plan the patient's coverage has now.  Null if another user removed the coverage, its subscription or the plan since the check at the start of the save; the user is told.
		///Only when _patPlan is not null, and after TryReadNow.</summary>
		private InsPlan GetPlanOfPatPlan() {
			InsPlan insPlanDB=_insPlanEditDataNow.GetPlanOfCoverage();
			if(insPlanDB==null) {
				MsgBox.Show(this,TEXT_GONE);
			}
			return insPlanDB;
		}

		///<summary>This is related to insplan.PlanType, but that column is a string.
		///We should have used an enum instead of string values for insplan.PlanType to begin with.
		///However, too late to change now.  This enum makes this form more human readable.</summary>
		private enum InsPlanTypeComboItem {
			///<summary>0</summary>
			CategoryPercentage,
			///<summary>1</summary>
			PPO,
			///<summary>2</summary>
			PPOFixedBenefit,
			///<summary>3</summary>
			MedicaidOrFlatCopay,
			///<summary>4</summary>
			Capitation,
		}
	}
}
