using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;
using OpenPmsDental.UI;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase;
using System.Data;
using System.Text;
using ClaimPaySplit=OpenPmsDentalBusiness.ClaimPaySplit;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormProvEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>Provider Identifiers showing in the list for this provider.</summary>
		private ProviderIdent[] ProviderIdentArray;
		private List<SchoolClass> _listSchoolClasses;
		private Userod _userodExisting;
		public Provider ProviderCur;
		private List<ProviderClinic> _listProviderClinicsOld;
		private List<ProviderClinic> _listProviderClinicsNew;
		private ProviderClinic _providerClinicDefault;
		///<summary>True when the eRx program link is enabled, so the eRx settings are shown and saved.</summary>
		private bool _isErxShown;
		///<summary>The clinics this provider is linked to. May include clinics the user does not have access to.</summary>
		private List<ProviderClinicLink> _listProviderClinicLinks=new List<ProviderClinicLink>();
		///<summary>The clinics this user has access to.</summary>
		private List<Clinic> _listClinicsForUser=new List<Clinic>();
		///<summary></summary>
		public bool IsNew;
		///<summary>MA-ROUTE-SECURITY: for a new provider, the one whose place they take in the list (ProviderEdit.GetInsertBefore); 0 for the last place, and in a dental school.</summary>
		public long ProvNumInsertBefore;
		///<summary>MA-ROUTE-SECURITY: whether the OpenPMS API saves what this window has: it writes the lines of the Audit Trail and gives a new provider their place.</summary>
		public bool IsSavedByApi;
		///<summary>MA-ROUTE-SECURITY: the provider and what goes with them as the window opened.</summary>
		private Provider _providerOld;
		private readonly ProviderEditRows _providerEditRowsOld=new ProviderEditRows();
		///<summary>MA-ROUTE-SECURITY: the supplemental IDs, kept here until Save.</summary>
		private List<ProviderIdent> _listProviderIdents;
		///<summary>MA-ROUTE-SECURITY: the start password of a Save that was not done: Save pressed again gives the same one, for the user may have it already.</summary>
		private string _startPassword;
		private PasswordContainer _passwordContainerStart;
		private readonly TypedPassword _typedPassword=new TypedPassword();

		///<summary></summary>
		public FormProvEdit(){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			_textLimits.Set<ProviderClinic>(textDEANum,nameof(ProviderClinic.DEANum));
			_textLimits.Set<ProviderClinic>(textStateLicense,nameof(ProviderClinic.StateLicense));
			_textLimits.Set<ProviderClinic>(textStateRxID,nameof(ProviderClinic.StateRxID));
			_textLimits.Set<ProviderClinic>(textStateWhereLicensed,nameof(ProviderClinic.StateWhereLicensed));
			_textLimits.Set<Provider>(textAbbr,nameof(Provider.Abbr));
			_textLimits.Set<Provider>(textLName,nameof(Provider.LName));
			_textLimits.Set<Provider>(textFName,nameof(Provider.FName));
			_textLimits.Set<Provider>(textMI,nameof(Provider.MI));
			_textLimits.Set<Provider>(textSuffix,nameof(Provider.Suffix));
			_textLimits.Set<Provider>(textPreferredName,nameof(Provider.PreferredName));
			_textLimits.Set<Provider>(textSSN,nameof(Provider.SSN));
			_textLimits.Set<Provider>(textMedicaidID,nameof(Provider.MedicaidID));
			_textLimits.Set<Provider>(textNationalProvID,nameof(Provider.NationalProvID));
			_textLimits.Set<Provider>(textCanadianOfficeNum,nameof(Provider.CanadianOfficeNum));
			_textLimits.Set<Provider>(textCustomID,nameof(Provider.CustomID));
			_textLimits.Set<Provider>(textSchedRules,nameof(Provider.SchedNote));
			_textLimits.Set<Provider>(textTaxonomyOverride,nameof(Provider.TaxonomyCodeOverride));
			_textLimits.Set<Userod>(textUserName,nameof(Userod.UserName));
			Lan.F(this);
			//ProvCur=provCur;
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				labelNPI.Text=Lan.g(this,"CDA Number");
			}
			else{
				labelCanadianOfficeNum.Visible=false;
				textCanadianOfficeNum.Visible=false;
			}
		}

		private void FormProvEdit_Load(object sender, System.EventArgs e) {
			//Half filled, Save would store what the boxes that were never filled say: a person, no billing override.
			if(!TaskSideWindows.TryRead(this,FillWindow)) {
				DialogResult=DialogResult.Cancel;
			}
		}

		private void FillWindow() {
			bool isSchoolUser=!PrefC.GetBool(PrefName.EasyHideDentalSchools) && (ProviderCur.SchoolClassNum!=0 || ProviderCur.IsInstructor);
			IsSavedByApi=isSchoolUser ? SecurityCalls.IsOnForPasswords() : SecurityCalls.IsOn();
			if(IsSavedByApi) {
				ProviderCur=ProviderCur.Copy();//a Save that is refused leaves the caller's as it is
			}
			List<ProviderClinic> listProviderClinicsRead=null;
			if(IsSavedByApi && ProviderCur.ProvNum!=0 && ApiRouting.IsReadInThisBuild(ApiArea.Security)) {//READS-SETUP: the provider as they are now, with their numbers, in one call
				(ProviderCur,listProviderClinicsRead)=ProviderEdit.Read(ProviderCur.ProvNum);
			}
			_providerOld=ProviderCur.Copy();
			//if(IsNew){
			//	Providers.Cur.SigOnFile=true;
			//	Providers.InsertCur();
				//one field handled from previous form
			//}
			comboEhrMu.Items.Add("Use Global");
			comboEhrMu.Items.Add("Stage 1");
			comboEhrMu.Items.Add("Stage 2");
			comboEhrMu.Items.Add("Modified Stage 2");
			comboEhrMu.SelectedIndex=ProviderCur.EhrMuStage;
			if(!PrefC.GetBool(PrefName.ShowFeatureEhr)) {
				comboEhrMu.Visible=false;
				labelEhrMU.Visible=false;
			}
			if(!PrefC.GetBool(PrefName.EasyHideDentalSchools) //Dental Schools is turned on
				&& (ProviderCur.SchoolClassNum!=0 || ProviderCur.IsInstructor))//Adding/Editing Students or Instructors
			{
				if(!ProviderCur.IsNew) {
					labelPassDescription.Visible=true;
					textProvNum.Text=ProviderCur.ProvNum.ToString();
					List<Userod> listUserods=Providers.GetAttachedUsers(ProviderCur.ProvNum);
					if(listUserods.Count>0) {
						textUserName.Text=listUserods[0].UserName;//Should always happen if they are a student.
						_userodExisting=listUserods[0];
					}
				}
				else {
					textUserName.Text=Providers.GetNextAvailableProvNum().ToString();//User-names are suggested to be the ProvNum of the provider.  This can be changed at will.
				}
				_listSchoolClasses=SchoolClasses.GetDeepCopy();
				for(int i=0;i<_listSchoolClasses.Count;i++) {
					comboSchoolClass.Items.Add(SchoolClasses.GetDescript(_listSchoolClasses[i]));
					comboSchoolClass.SelectedIndex=0;
					if(_listSchoolClasses[i].SchoolClassNum==ProviderCur.SchoolClassNum) {
						comboSchoolClass.SelectedIndex=i;
					}
				}
				if(ProviderCur.SchoolClassNum!=0) {
					labelSchoolClass.Visible=true;
					comboSchoolClass.Visible=true;
				}
				if(DomainLogin.IsWindowsAccountsOnly) {//nobody has a password here (docs/specs/api-reads.md, 8.6): the rows below move up
					label18.Visible=false;
					textPassword.Visible=false;
					labelPassDescription.Visible=false;
					int pixelsUp=checkIsInstructor.Top-textPassword.Top;
					foreach(Control control in new Control[] { checkIsInstructor,labelSchoolClass,comboSchoolClass }) {
						LayoutManager.MoveLocation(control,new Point(control.Left,control.Top-pixelsUp));
					}
				}
			}
			else {
				tabControlProvider.TabPages.Remove(tabDentalSchools);
			}
			if(Programs.IsEnabled(ProgramName.eClinicalWorks)) {
				textEcwID.Text=ProviderCur.EcwID;
			}
			else{
				labelEcwID.Visible=false;
				textEcwID.Visible=false;
			}
			List<EhrProvKey> listEhrProvKeys=EhrProvKeys.GetKeysByFLName(ProviderCur.LName,ProviderCur.FName);
			if(listEhrProvKeys.Count>0) {
				textLName.Enabled=false;
				textFName.Enabled=false;
			}
			else{
				textLName.Enabled=true;
				textFName.Enabled=true;
			}
			//We'll just always show the Anesthesia fields since they are part of the standard database.
			if(ProviderCur.ProvNum!=0) {
				textProviderID.Text=ProviderCur.ProvNum.ToString();
			}
			textAbbr.Text=ProviderCur.Abbr;
			textLName.Text=ProviderCur.LName;
			textFName.Text=ProviderCur.FName;
			textMI.Text=ProviderCur.MI;
			textSuffix.Text=ProviderCur.Suffix;
			textPreferredName.Text=ProviderCur.PreferredName;
			textSSN.Text=ProviderCur.SSN;
			dateTerm.SetDateTime(ProviderCur.DateTerm);
			if(ProviderCur.UsingTIN){
				radioTIN.Checked=true;
			}
			else {
				radioSSN.Checked=true;
			}
			_listClinicsForUser=Clinics.GetAllForUserod(Security.CurUser);
			_listProviderClinicsOld=listProviderClinicsRead??ProviderClinics.GetListForProvider(ProviderCur.ProvNum,
				_listClinicsForUser.Select(x => x.ClinicNum)
				.Union(new List<long>() { 0 })//Always include 0 clinic, this is the default, NOT a headquarters only value.
				.Distinct()
				.ToList());
			_listProviderClinicsNew=_listProviderClinicsOld.Select(x => x.Copy()).ToList();
			_providerEditRowsOld.ProviderClinics=_listProviderClinicsOld;
			_providerEditRowsOld.UserName=_userodExisting?.UserName;
			_providerClinicDefault=_listProviderClinicsNew.Find(x => x.ClinicNum==0);
			//Doesn't exist in Db, create a new one.
			if(_providerClinicDefault==null) {
				_providerClinicDefault=new ProviderClinic {
					ProvNum=ProviderCur.ProvNum,
					ClinicNum=0,
					DEANum=ProviderCur.DEANum,
					StateLicense=ProviderCur.StateLicense,
					StateRxID=ProviderCur.StateRxID,
					StateWhereLicensed=ProviderCur.StateWhereLicensed,
				};
				_listProviderClinicsNew.Add(_providerClinicDefault);
				_providerEditRowsOld.ProviderClinics=_listProviderClinicsOld.Append(_providerClinicDefault.Copy()).ToList();
			}
			textDEANum.Text=_providerClinicDefault.DEANum;
			textStateLicense.Text=_providerClinicDefault.StateLicense;
			textStateWhereLicensed.Text=_providerClinicDefault.StateWhereLicensed;
			textStateRxID.Text=_providerClinicDefault.StateRxID;
			//textBlueCrossID.Text=ProvCur.BlueCrossID;
			textMedicaidID.Text=ProviderCur.MedicaidID;
			textNationalProvID.Text=ProviderCur.NationalProvID;
			textCanadianOfficeNum.Text=ProviderCur.CanadianOfficeNum;
			textCustomID.Text=ProviderCur.CustomID;
			textSchedRules.Text=ProviderCur.SchedNote;
			checkIsSecondary.Checked=ProviderCur.IsSecondary;
			checkSigOnFile.Checked=ProviderCur.SigOnFile;
			checkIsHidden.Checked=ProviderCur.IsHidden;
			checkIsInstructor.Checked=ProviderCur.IsInstructor;
			odColorPickerAppt.AllowTransparentColor=true;
			odColorPickerOutline.AllowTransparentColor=true;
			// if porvider color is not set (new prov), set color to transparent, same as pressing "none" button.
			// Prevents issue where appointment background color was not set causing appointment to be transparent instead of white
			if(ProviderCur.ProvColor.Name=="0") {
				odColorPickerAppt.BackgroundColor=Color.Transparent;
			}
			else {
				odColorPickerAppt.BackgroundColor=ProviderCur.ProvColor;
			}
			odColorPickerOutline.BackgroundColor=ProviderCur.OutlineColor;
			checkIsHiddenOnReports.Checked=ProviderCur.IsHiddenReport;
			checkUseErx.Checked=(ProviderCur.IsErxEnabled!=ErxEnabledStatus.Disabled);
			//The eRx setting shows only once the office has turned on the eRx program link. Hidden, it keeps the provider's stored value.
			_isErxShown=Programs.IsEnabled(ProgramName.eRx);
			checkUseErx.Visible=_isErxShown;
			ErxOption erxOption=Erx.GetErxOption();
			if(erxOption==ErxOption.DoseSpotWithNewCrop && _isErxShown) {
				checkAllowLegacy.Visible=true;
				checkAllowLegacy.Checked=(ProviderCur.IsErxEnabled==ErxEnabledStatus.EnabledWithLegacy);
			}
			textBirthdate.Text="";
			textProdGoalHr.Text=ProviderCur.HourlyProdGoalAmt.ToStringNetFx("f");
			if(ProviderCur.Birthdate.Year>=1880) {
				textBirthdate.Text=ProviderCur.Birthdate.ToShortDateString();
			}
			listFeeSched.Items.AddList(FeeScheds.GetDeepCopy(true),x => x.Description);
			listFeeSched.SetSelectedKeyWithHidden<FeeSched>(ProviderCur.FeeSched,x => x.FeeSchedNum,x => FeeScheds.GetFirstOrDefault(y => y.FeeSchedNum==x),x => x.Description);
			if(ProviderCur.FeeSched==0 && (IsNew || ProviderCur.IsNew)){//only a new provider starts with the first one
				listFeeSched.SelectedIndex=0;
			}
			listSpecialty.Items.Clear();
			listSpecialty.Items.AddList(Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true),x => Lan.g("enumDentalSpecialty",x.ItemName));
			listSpecialty.SetSelectedDefNum(DefCat.ProviderSpecialties,ProviderCur.Specialty);
			if(ProviderCur.Specialty==0) {
				listSpecialty.SelectedIndex=0;//default to the first item in the list
			}
			textTaxonomyOverride.Text=ProviderCur.TaxonomyCodeOverride;
			FillGridProvIdent();
			//These radio buttons are used to properly filter the provider dropdowns on FormAnetheticRecord
			if (ProviderCur.AnesthProvType == 0)
				{
					radNone.Checked = true;
				}
			
			if (ProviderCur.AnesthProvType == 1)
				{
					radAnesthSurg.Checked = true;
				}

			if (ProviderCur.AnesthProvType == 2)
			{
				radAsstCirc.Checked = true;
			}
			checkIsCDAnet.Checked=ProviderCur.IsCDAnet;
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				checkIsCDAnet.Visible=true;
			}
			checkIsNotPerson.Checked=ProviderCur.IsNotPerson;
			comboProv.Items.AddProvNone();
			comboProv.Items.AddProvsFull(Providers.GetDeepCopy(true));
			comboProv.SetSelectedProvNum(ProviderCur.ProvNumBillingOverride);
			FillComboClaimForm();
			if(ProviderCur.ProvStatus==ProviderStatus.Deleted) {
				this.DisableAllExcept();
				//Make the cancel button the only thing the user can click on.
			}
			ReleaseDefaults_Load();//SREL-2: the Online Scheduling tab
			if(PrefC.HasClinicsEnabled) {
				_listProviderClinicLinks=ProviderClinicLinks.GetForProvider(ProviderCur.ProvNum);
				//If there are no ProviderClinicLinks, then the provider is associated to all clinics.
				bool doSelectAll=(_listProviderClinicLinks.Count==0 || _listClinicsForUser.All(x => _listProviderClinicLinks.Any(y => y.ClinicNum==x.ClinicNum)));
				List<Clinic> listClinicsForUserUnhidden=_listClinicsForUser.FindAll(x => !x.IsHidden);
				listBoxClinics.Items.AddList(listClinicsForUserUnhidden,x => x.Abbr);
				List<long> listClinicNumsForClinicLinks=_listProviderClinicLinks.Select(x => x.ClinicNum).ToList();;
				for(int i=0;i<listClinicsForUserUnhidden.Count;i++) {
					if(!doSelectAll && listClinicNumsForClinicLinks.Contains(listClinicsForUserUnhidden[i].ClinicNum)) {
						listBoxClinics.SetSelected(i,true);
					}
				}
				checkAllClinics.Checked=doSelectAll;
				_providerEditRowsOld.ClinicChoice=GetClinicChoice();
				return;
			}
			butClinicOverrides.Visible=false;
			groupClinicOverrides.Text="";
			tabControlProvider.TabPages.Remove(tabClinics);
		}

		///<summary>Open Dental 26.2: the provider's default claim form (provider.ClaimFormNum). "None" (0) means new claims use the insurance plan's
		///claim form as before. Hidden claim forms are listed only when they are this provider's.</summary>
		private void FillComboClaimForm() {
			comboClaimForm.Items.Clear();
			comboClaimForm.Items.Add(Lan.g(this,"None (use the plan's claim form)"),0L);
			List<ClaimForm> listClaimForms=ClaimForms.GetDeepCopy(false);
			for(int i=0;i<listClaimForms.Count;i++) {
				if(listClaimForms[i].IsHidden && listClaimForms[i].ClaimFormNum!=ProviderCur.ClaimFormNum) {
					continue;
				}
				string descript=listClaimForms[i].Description;
				if(listClaimForms[i].IsHidden) {
					descript+=" "+Lan.g(this,"(hidden)");
				}
				comboClaimForm.Items.Add(descript,listClaimForms[i].ClaimFormNum);
			}
			comboClaimForm.SetSelectedKey<long>(ProviderCur.ClaimFormNum,x => x);
			if(comboClaimForm.SelectedIndex==-1) {//The provider's claim form was deleted: show None, which is what new claims use.
				comboClaimForm.SelectedIndex=0;
			}
		}

		private void radioSSN_Click(object sender, System.EventArgs e) {
			ProviderCur.UsingTIN=false;
		}

		private void radioTIN_Click(object sender, System.EventArgs e) {
			ProviderCur.UsingTIN=true;
		}

		private ProviderClinicChoice GetClinicChoice() {
			return new ProviderClinicChoice(checkAllClinics.Checked,listBoxClinics.GetListSelected<Clinic>().Select(x => x.ClinicNum));
		}

		private void FillGridProvIdent() {
			if(_listProviderIdents==null) {
				ProviderIdents.RefreshCache();
				ProviderIdentArray=ProviderIdents.GetForProv(ProviderCur.ProvNum);
				_providerEditRowsOld.Idents=ProviderIdentArray.Select(x => x.Copy()).ToList();
				if(IsSavedByApi) {
					_listProviderIdents=ProviderIdentArray.Select(x => x.Copy()).ToList();
				}
			}
			if(IsSavedByApi) {
				ProviderIdentArray=_listProviderIdents.ToArray();
			}
			gridProvIdent.BeginUpdate();
			gridProvIdent.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableQueue","Payor ID"),90,HorizontalAlignment.Center);
			gridProvIdent.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","Type"),110,HorizontalAlignment.Center);
			gridProvIdent.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQueue","ID Number"),100,HorizontalAlignment.Center);
			gridProvIdent.Columns.Add(col);
			gridProvIdent.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<ProviderIdentArray.Length;i++)	{
				row=new GridRow();
				row.Cells.Add(ProviderIdentArray[i].PayorID);
				row.Cells.Add(ProviderIdentArray[i].SuppIDType.ToString());
				row.Cells.Add(ProviderIdentArray[i].IDNumber);
				gridProvIdent.ListGridRows.Add(row);
			}
			gridProvIdent.EndUpdate();
		}

		private void gridProvIdent_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			FrmProviderIdentEdit frmProviderIdentEdit=new FrmProviderIdentEdit();
			frmProviderIdentEdit.ProviderIdentCur=ProviderIdentArray[e.Row];
			frmProviderIdentEdit.IsKeptByCaller=IsSavedByApi;
			using IDisposable keptDirect=KeepDirect();
			frmProviderIdentEdit.ShowDialog();
			if(!IsSavedByApi && frmProviderIdentEdit.IsDialogOK) {
				DataValid.SetInvalid(InvalidType.ProviderIdents);
			}
			FillGridProvIdent();
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			FrmProviderIdentEdit frmProviderIdentEdit=new FrmProviderIdentEdit();
			frmProviderIdentEdit.ProviderIdentCur=new ProviderIdent();
			frmProviderIdentEdit.ProviderIdentCur.ProvNum=ProviderCur.ProvNum;
			frmProviderIdentEdit.IsNew=true;
			frmProviderIdentEdit.IsKeptByCaller=IsSavedByApi;
			using IDisposable keptDirect=KeepDirect();
			frmProviderIdentEdit.ShowDialog();
			if(IsSavedByApi && frmProviderIdentEdit.IsDialogOK) {
				_listProviderIdents.Add(frmProviderIdentEdit.ProviderIdentCur);
			}
			else if(frmProviderIdentEdit.IsDialogOK) {
				DataValid.SetInvalid(InvalidType.ProviderIdents);
			}
			FillGridProvIdent();
		}

		///<summary>MA-ROUTE-SECURITY: this window saves as before while eClinicalWorks keeps the passwords and it has a user (IsSavedByApi). Null when nothing needs it.</summary>
		private IDisposable KeepDirect() {
			return !IsSavedByApi && SecurityCalls.IsOn() ? SecurityCalls.KeepDirect(SecurityDirect.EClinicalWorks) : null;
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			int rowSelected=gridProvIdent.GetSelectedIndex();
			if(rowSelected==-1){
				MessageBox.Show(Lan.g(this,"Please select an item first."));
				return;
			}
			if(MessageBox.Show(Lan.g(this,"Delete the selected Provider Identifier?"),"",
				MessageBoxButtons.OKCancel)!=DialogResult.OK)
			{
				return;
			}
			if(IsSavedByApi) {
				_listProviderIdents.Remove(ProviderIdentArray[rowSelected]);
				FillGridProvIdent();
				return;
			}
			using IDisposable keptDirect=KeepDirect();
			ProviderIdents.Delete(ProviderIdentArray[rowSelected]);
			DataValid.SetInvalid(InvalidType.ProviderIdents);
			FillGridProvIdent();
		}

		private void butClinicOverrides_Click(object sender,EventArgs e) {
			//Update current changes in the form before going to look at all values
			_providerClinicDefault.DEANum=textDEANum.Text;
			_providerClinicDefault.StateLicense=textStateLicense.Text;
			_providerClinicDefault.StateRxID=textStateRxID.Text;
			_providerClinicDefault.StateWhereLicensed=textStateWhereLicensed.Text;
			using FormProvAdditional FormProvAdditional=new FormProvAdditional(_listProviderClinicsNew,ProviderCur);
			FormProvAdditional.ShowDialog();
			if(FormProvAdditional.DialogResult==DialogResult.OK) {
				_listProviderClinicsNew=FormProvAdditional.ListProviderClinicsOut;
				_providerClinicDefault=_listProviderClinicsNew.Find(x => x.ClinicNum==0);
				textDEANum.Text=_providerClinicDefault.DEANum;
				textStateLicense.Text=_providerClinicDefault.StateLicense;
				textStateRxID.Text=_providerClinicDefault.StateRxID;
				textStateWhereLicensed.Text=_providerClinicDefault.StateWhereLicensed;
			}
		}

		private void listBoxClinics_SelectedIndexChanged(object sender,EventArgs e) {
			if(checkAllClinics.Checked) {
				checkAllClinics.CheckedChanged-=checkAllClinics_CheckedChanged;
				checkAllClinics.Checked=false;
				checkAllClinics.CheckedChanged+=checkAllClinics_CheckedChanged;
			}
		}

		private void checkAllClinics_CheckedChanged(object sender,EventArgs e) {
			if(checkAllClinics.Checked) {
				listBoxClinics.SelectedIndexChanged-=listBoxClinics_SelectedIndexChanged;
				listBoxClinics.SelectedIndices.Clear();
				listBoxClinics.SelectedIndexChanged+=listBoxClinics_SelectedIndexChanged;
			}
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			List<string> listConfirmed=new List<string>();//MA-ROUTE-SECURITY: the questions answered with Yes, which the OpenPMS API would ask too
			if(!dateTerm.IsValid()) {
				MsgBox.Show(this,"Term Date invalid.");
				return;
			}
			if(textAbbr.Text=="") {
				MessageBox.Show(Lan.g(this,"Abbreviation not allowed to be blank."));
				return;
			}
			if(textSSN.Text.Contains("-")) {
				MsgBox.Show(this,"SSN/TIN not allowed to have dash.");
				return;
			}
			if(checkIsHidden.Checked) {
				if(PrefC.GetLong(PrefName.PracticeDefaultProv)==ProviderCur.ProvNum) {
					MsgBox.Show(this,"Not allowed to hide practice default provider.");
					return;
				}
				if(Clinics.IsDefaultClinicProvider(ProviderCur.ProvNum)) {
					MsgBox.Show(this,"Not allowed to hide a clinic default provider.");
					return;
				}
				if(PrefC.GetLong(PrefName.InsBillingProv)==ProviderCur.ProvNum) {
					if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"You are about to hide the default ins billing provider. Continue?")) {
						return;
					}
					listConfirmed.Add(ProviderEdit.REASON_DEFAULT_BILLING);
				}
				if(Clinics.IsInsBillingProvider(ProviderCur.ProvNum)) {
					if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"You are about to hide a clinic ins billing provider. Continue?")) {
						return;
					}
					listConfirmed.Add(ProviderEdit.REASON_CLINIC_BILLING);
				}
				List<ApptViewItem> listApptViewItems=ApptViewItems.GetForProvider(ProviderCur.ProvNum);
				if(!listApptViewItems.IsNullOrEmpty()) {	
					#region Provider Attached to View Check
					//Create a list of Provider associated Appointment Views
					List<ApptView> listApptView=listApptViewItems.Select(x => ApptViews.GetApptView(x.ApptViewNum)).Where(x => x!=null).ToList();
					//This list must be distincted before being shown to the user. A single Provider can be associated to the same "view" multiple times.
					if(!listApptView.IsNullOrEmpty()) {
						string listProviderAssociatedViews=string.Join("\r\n",listApptView.Select(x => x.Description).Distinct().OrderBy(x => x));
						string msg=Lans.g(this,"Not allowed to hide a Provider associated to an Appointment View.");
						msg+=("\r\n"+Lans.g(this,"To continue remove them from the following Appointment View(s):"));
						msg+=("\r\n"+listProviderAssociatedViews);
						MsgBox.Show(msg);
						return;
					}
					#endregion
				}
			}
			if(Providers.GetExists(x => x.ProvNum!=ProviderCur.ProvNum && x.Abbr==textAbbr.Text && PrefC.GetBool(PrefName.EasyHideDentalSchools))) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"This abbreviation is already in use by another provider.  Continue anyway?")) {
					return;
				}
				listConfirmed.Add(ProviderEdit.REASON_ABBR);
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA") && checkIsCDAnet.Checked) {
				if(textNationalProvID.Text!=OpenPmsDentalBusiness.Eclaims.Canadian.TidyAN(textNationalProvID.Text,9,true)) {
					MsgBox.Show(this,"CDA number must be 9 characters long and composed of numbers and letters only.");
					return;
				}
				if(textCanadianOfficeNum.Text!=OpenPmsDentalBusiness.Eclaims.Canadian.TidyAN(textCanadianOfficeNum.Text,4,true)) {
					MsgBox.Show(this,"Office number must be 4 characters long and composed of numbers and letters only.");
					return;
				}
			}
			if(checkIsNotPerson.Checked) {
				if(textFName.Text!="" || textMI.Text!="") {
					MsgBox.Show(this,"When the 'Not a Person' box is checked, the provider may not have a First Name or Middle Initial entered.");
					return;
				}
			}
			bool isBeingHidden=checkIsHidden.Checked && ProviderCur.IsHidden==false;
			if(isBeingHidden) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"If there are any future hours on this provider's schedule, they will be removed.  "
					+"This does not affect scheduled appointments or any other appointments in any way."))
				{
					return;
				}
				//Removed below, once the provider is saved as hidden: a later check can still refuse the save.
				listConfirmed.Add(ProviderEdit.REASON_SCHEDULE);
			}
			if(!PrefC.GetBool(PrefName.EasyHideDentalSchools) && (ProviderCur.IsInstructor || ProviderCur.SchoolClassNum!=0)) {//Is an Instructor or a Student
				if(textUserName.Text=="") {
					MsgBox.Show(this,"User Name is not allowed to be blank.");
					return;
				}
				if(ProviderCur.IsInstructor && textUserName.Text!=textUserName.Text.TrimEnd()) {
					MsgBox.Show(this,"User Name cannot end with white space.");
					return;
				}
				if(UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text)!="") {
					MessageBox.Show(UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text));
					return;
				}
				if(textPassword.Text!="" && !SecurityL.IsPresentPasswordShown(_userodExisting)) {
					return;
				}
			}
			long provNumClaimBillingOverride=comboProv.GetSelectedProvNum();
			if(provNumClaimBillingOverride!=0) {
				Provider providerClaimBillingOverride=comboProv.GetSelected<Provider>();
				if(providerClaimBillingOverride==null) {//Hidden provider, need to get them the normal way
					providerClaimBillingOverride=Providers.GetProv(provNumClaimBillingOverride);//Can return null if the provider doesn't exist
				}
				if(providerClaimBillingOverride!=null && !providerClaimBillingOverride.IsNotPerson) {//Override is a person.
					MsgBox.Show(this,"E-claim Billing Prov Override cannot be a person.");
					return;
				}
			}
			if(ProviderCur.IsNew == false && comboProv.GetSelectedProvNum()==ProviderCur.ProvNum) {//Override is the same provider.
				MsgBox.Show(this,"E-claim Billing Prov Override cannot be the same provider.");
				return;
			}
			if(ProviderCur.IsErxEnabled==ErxEnabledStatus.Disabled && checkUseErx.Checked) {//The user enabled eRx for this provider when it was previously disabled.
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"This lets the provider use electronic prescribing (eRx). The eRx vendor may charge the office for each "
					+"prescriber under the office's own agreement. eRx only works for the United States and its territories. Do you want to continue?"))
				{
					return;
				}
			}
			if(textBirthdate.Text!="" && !textBirthdate.IsValid()) {
				MsgBox.Show(this,"Birthdate invalid.");
				return;
			}
			if(!textProdGoalHr.IsValid()) {
				MsgBox.Show(this,"Hourly production goal invalid.");
				return;
			}
			ProviderCur.Abbr=textAbbr.Text;
			ProviderCur.LName=textLName.Text;
			ProviderCur.FName=textFName.Text;
			ProviderCur.MI=textMI.Text;
			ProviderCur.Suffix=textSuffix.Text;
			ProviderCur.PreferredName=textPreferredName.Text;
			ProviderCur.SSN=textSSN.Text;
			ProviderCur.StateLicense=textStateLicense.Text;
			_providerClinicDefault.StateLicense=textStateLicense.Text;
			ProviderCur.StateWhereLicensed=textStateWhereLicensed.Text;
			_providerClinicDefault.StateWhereLicensed=textStateWhereLicensed.Text;
			ProviderCur.DEANum=textDEANum.Text;
			_providerClinicDefault.DEANum=textDEANum.Text;
			ProviderCur.StateRxID=textStateRxID.Text;
			_providerClinicDefault.StateRxID=textStateRxID.Text;
			//ProvCur.BlueCrossID=textBlueCrossID.Text;
			ProviderCur.MedicaidID=textMedicaidID.Text;
			ProviderCur.NationalProvID=textNationalProvID.Text;
			ProviderCur.CanadianOfficeNum=textCanadianOfficeNum.Text;
			//EhrKey and EhrHasReportAccess set when user uses the ... button
			ProviderCur.IsSecondary=checkIsSecondary.Checked;
			ProviderCur.SigOnFile=checkSigOnFile.Checked;
			ProviderCur.IsHidden=checkIsHidden.Checked;
			ProviderCur.IsCDAnet=checkIsCDAnet.Checked;
			ProviderCur.ProvColor=odColorPickerAppt.BackgroundColor;
			ProviderCur.OutlineColor=odColorPickerOutline.BackgroundColor;
			ProviderCur.IsInstructor=checkIsInstructor.Checked;
			ProviderCur.EhrMuStage=comboEhrMu.SelectedIndex;
			ProviderCur.IsHiddenReport=checkIsHiddenOnReports.Checked;
			if(_isErxShown) {//Hidden while eRx is turned off: the stored value is kept as it is.
				ProviderCur.IsErxEnabled=checkUseErx.Checked?ErxEnabledStatus.Enabled:ErxEnabledStatus.Disabled;
				ErxOption erxOption=Erx.GetErxOption();
				//If the ErxOption is Legacy, we want to keep the EnabledStatus as EnabledWithLegacy.
				//If the office switches eRx Options we will know to prompt those providers which eRx solution to use until the office disables NewCrop.
				if(erxOption==ErxOption.DoseSpotWithNewCrop && checkAllowLegacy.Checked) {
					ProviderCur.IsErxEnabled=ErxEnabledStatus.EnabledWithLegacy;
				}
			}
			ProviderCur.CustomID=textCustomID.Text;
			ProviderCur.SchedNote=textSchedRules.Text;
			ProviderCur.Birthdate=PIn.Date(textBirthdate.Text);
			ProviderCur.HourlyProdGoalAmt=PIn.Double(textProdGoalHr.Text);
			ProviderCur.DateTerm=dateTerm.GetDateTime();
			if(!PrefC.GetBool(PrefName.EasyHideDentalSchools)) {
				if(ProviderCur.SchoolClassNum!=0) {
					ProviderCur.SchoolClassNum=_listSchoolClasses[comboSchoolClass.SelectedIndex].SchoolClassNum;
				}
			}
			ProviderCur.FeeSched=listFeeSched.GetSelectedKey<FeeSched>(x => x.FeeSchedNum);//also one that was hidden since
			ProviderCur.Specialty=listSpecialty.GetSelectedDefNum();
			ProviderCur.TaxonomyCodeOverride=textTaxonomyOverride.Text;
			if(radAnesthSurg.Checked) {
				ProviderCur.AnesthProvType=1;
			}
			else if(radAsstCirc.Checked) {
				ProviderCur.AnesthProvType=2;
			}
			else {
				ProviderCur.AnesthProvType=0;
			}
			ProviderCur.IsNotPerson=checkIsNotPerson.Checked;
			ProviderCur.ProvNumBillingOverride=comboProv.GetSelectedProvNum();
			if(comboClaimForm.SelectedIndex!=-1) {
				ProviderCur.ClaimFormNum=comboClaimForm.GetSelected<long>();//26.2: overrides the plan's claim form on new claims
			}
			if(!ReleaseDefaults_Save()) {//SREL-2: the provider's online scheduling defaults, sent before anything of the provider is saved
				return;
			}
			if(IsSavedByApi) {
				SaveRouted(listConfirmed);
				return;
			}
			using IDisposable keptDirectAll=KeepDirect();
			string startPassword=null;
			if(IsNew) {
				long provNum=Providers.Insert(ProviderCur);
				//Set the providerclinics to the new provider's ProvNum that was just retreived from the database.
				_listProviderClinicsNew.ForEach(x => x.ProvNum=provNum);
				if(ProviderCur.IsInstructor) {
					Userod userod=new Userod();
					userod.UserName=textUserName.Text;
					if(textPassword.Text=="") {
						startPassword=StartPasswords.GiveTo(userod);
					}
					else {
						userod.SetPassword(Authentication.GenerateLoginDetailsSHA512(textPassword.Text));
						userod.PasswordIsStrong=Userods.IsPasswordStrong(textPassword.Text)=="";
					}
					userod.ProvNum=provNum;
					try {
						Userods.Insert(userod,new List<long> { PrefC.GetLong(PrefName.SecurityGroupForInstructors) });
					}
					catch(Exception ex) {
						Providers.Delete(ProviderCur);
						MessageBox.Show(ex.Message);
						return;
					}
				}
			}
			else {
				try {
					if(_userodExisting!=null && (ProviderCur.IsInstructor || ProviderCur.SchoolClassNum!=0)) {
						if(Userods.UpdateNameAndPassword(_userodExisting,textUserName.Text,textPassword.Text)) {//an empty box keeps the password
							AccessLog.PasswordChanged(textUserName.Text);
						}
					}
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
				Providers.Update(ProviderCur);
				if(isBeingHidden && !AppointmentL.TrySave(this,() => Providers.RemoveProvFromFutureSchedule(ProviderCur.ProvNum))) {//MA-ROUTE-APPT
					MsgBox.Show(this,"The provider is hidden, but the hours ahead are still on the schedule. Clear them in the provider's schedule.");
				}
				ShowOutstandingClaims();
			}
			ProviderClinics.Sync(_listProviderClinicsNew,_listProviderClinicsOld);
			SaveClinicLinks();
			if(startPassword!=null) {
				StartPasswordL.Show(textUserName.Text,startPassword);
			}
			DialogResult = DialogResult.OK;
		}

		///<summary>MA-ROUTE-SECURITY: the provider with everything of this window in one request. Refused, the window stays open with nothing saved.</summary>
		private void SaveRouted(List<string> listConfirmed) {
			bool isSchoolUser=!PrefC.GetBool(PrefName.EasyHideDentalSchools) && (IsNew ? ProviderCur.IsInstructor
				: _userodExisting!=null && (ProviderCur.IsInstructor || ProviderCur.SchoolClassNum!=0));
			ProviderEditRows providerEditRows=new ProviderEditRows { ProviderClinics=_listProviderClinicsNew,ClinicChoice=PrefC.HasClinicsEnabled ? GetClinicChoice() : null,
				Idents=_listProviderIdents,UserName=isSchoolUser ? textUserName.Text : null };
			Userod userodPassword=null;
			string startPassword=null;
			if(isSchoolUser && textPassword.Text!="") {
				userodPassword=new Userod { UserNum=IsNew || _userodExisting==null ? 0 : _userodExisting.UserNum,PasswordIsStrong=Userods.IsPasswordStrong(textPassword.Text)=="" };
				userodPassword.SetPassword(_typedPassword.GetContainer(textPassword.Text));
			}
			else if(isSchoolUser && IsNew && !DomainLogin.IsWindowsAccountsOnly) {
				if(_startPassword==null) {
					_startPassword=StartPasswords.Create();
					_passwordContainerStart=StartPasswords.GetContainer(_startPassword);
				}
				startPassword=_startPassword;
				userodPassword=new Userod();
				StartPasswords.GiveTo(userodPassword,_passwordContainerStart);
			}
			OpenPmsDentalBusiness.Api.ProviderSaved providerSaved=null;
			if(!SecurityAreaL.TrySave(() => providerSaved=ProviderEdit.Save(this,ProviderCur,_providerOld,providerEditRows,_providerEditRowsOld,userodPassword,ProvNumInsertBefore,listConfirmed,
				SecurityAreaL.Confirm)))
			{
				return;
			}
			if(!IsNew) {
				ShowOutstandingClaims();
			}
			List<Clinic> listClinicsKept=_listClinicsForUser.FindAll(x => x.IsHidden && providerSaved!=null && providerSaved.KeptClinicNums.Contains(x.ClinicNum));
			if(listClinicsKept.Count>0) {
				MessageBox.Show(Lan.g(this,"The provider keeps these clinics, which are hidden:")+" "+string.Join(", ",listClinicsKept.Select(x => x.Abbr))+"\r\n"
					+Lan.g(this,"To take them away, show them in Clinics first."));
			}
			if(startPassword!=null) {
				StartPasswordL.Show(textUserName.Text,startPassword);
			}
			DataValid.SetInvalidNoSignal(InvalidType.ProviderIdents,InvalidType.ProviderClinicLink,InvalidType.Security);
			DialogResult=DialogResult.OK;
		}

		///<summary>Of a provider whose term date is past: their claims that are still open.</summary>
		private void ShowOutstandingClaims() {
				#region Date Term Check
				if(ProviderCur.DateTerm.Year > 1880 && ProviderCur.DateTerm < DateTime.Now) {
					List<ClaimPaySplit> listClaimPaySplits;
					int countElsewhere=0;
					if(ApiRouting.IsReadInThisBuild(ApiArea.Security)) {//READS-SETUP
						listClaimPaySplits=null;
						if(!SecurityAreaL.TrySave(() => (listClaimPaySplits,countElsewhere)=ProviderEdit.GetOpenClaims(ProviderCur.ProvNum))) {
							return;
						}
					}
					else {
						listClaimPaySplits=Claims.GetOutstandingClaimsByProvider(ProviderCur.ProvNum,ProviderCur.DateTerm);
					}
					StringBuilder stringBuilderClaimMessage=new StringBuilder(Lan.g(this,"Clinic\tPatNum\tPatient Name\tDate of Service\tClaim Status\tFee\tCarrier")+"\r\n");
					for(int i=0; i<listClaimPaySplits.Count;i++) {
						stringBuilderClaimMessage.Append(listClaimPaySplits[i].ClinicDesc+"\t"
							+POut.Long(listClaimPaySplits[i].PatNum)+"\t"
							+listClaimPaySplits[i].PatName+"\t"
							+listClaimPaySplits[i].DateClaim.ToShortDateString()+"\t");
						switch(listClaimPaySplits[i].ClaimStatus) {
							case "W":
								stringBuilderClaimMessage.Append("Waiting in Queue\t");
								break;
							case "H":
								stringBuilderClaimMessage.Append("Hold\t");
								break;
							case "U":
								stringBuilderClaimMessage.Append("Unsent\t");
								break;
							case "S":
								stringBuilderClaimMessage.Append("Sent\t");
								break;
							default:
								break;
						}
						stringBuilderClaimMessage.AppendLine(listClaimPaySplits[i].FeeBilled.ToStringNetFx()+"\t"+listClaimPaySplits[i].Carrier);
					}
					if(countElsewhere>0) {
						stringBuilderClaimMessage.AppendLine(ProviderEdit.GetOpenClaimsElsewhereText(countElsewhere));
					}
					using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(stringBuilderClaimMessage.ToString());
					msgBoxCopyPaste.Text=Lan.g(this,"Outstanding Claims for the Provider Whose Term Has Expired");
					if(listClaimPaySplits.Count > 0 || countElsewhere>0) {
						msgBoxCopyPaste.ShowDialog();
					}
				}
				#endregion Date Term Check
		}

		private void SaveClinicLinks() {
			if(PrefC.HasClinicsEnabled) {
				List<long> listClinicNumsSelectedLinks=listBoxClinics.GetListSelected<Clinic>().Select(x => x.ClinicNum).ToList();
				List<Clinic> listClinicsAll=Clinics.GetDeepCopy();
				List<long> listClinicNumsForUser=_listClinicsForUser.Select(x => x.ClinicNum).ToList();
				bool canUserAccessAllClinics=(_listClinicsForUser.Count==listClinicsAll.Count);
				if(checkAllClinics.Checked) {
					if(canUserAccessAllClinics) {
						listClinicNumsSelectedLinks.Clear();//No clinic links means the provider is associated to all clinics
					}
					else {
						listClinicNumsSelectedLinks=_listClinicsForUser.Select(x => x.ClinicNum).ToList();
					}
				}
				else {//'All' is not checked
					//The box leaves hidden clinics out: the provider keeps those they had.
					listClinicNumsSelectedLinks.AddRange(_listClinicsForUser.FindAll(x => x.IsHidden && _listProviderClinicLinks.Any(y => y.ClinicNum==x.ClinicNum)).Select(x => x.ClinicNum));
					bool isFromAllClinics=!canUserAccessAllClinics && _listProviderClinicLinks.Count==0;//in clinics this user does not see, too: those are added below
					if(listClinicNumsSelectedLinks.Count==0 && !isFromAllClinics
						&& !_listProviderClinicLinks.Any(x => x.ClinicNum > -1 && !listClinicNumsForUser.Contains(x.ClinicNum))) 
					{
						//The user wants to assign this provider to no clinics.
						listClinicNumsSelectedLinks.Add(-1);//Since no clinic links means the provider is associated to all clinics, we're gonna use -1.
					}
					else if(isFromAllClinics) {
						//The provider previously was associated to all clinics. We need to add in the clinics this user does not have access to.
						listClinicNumsSelectedLinks.AddRange(listClinicsAll.Where(x => !listClinicNumsForUser.Contains(x.ClinicNum)).Select(x => x.ClinicNum));
					}
				}
				List<ProviderClinicLink> listProviderClinicLinksNew=_listProviderClinicLinks.Select(x => x.Copy()).ToList();
				listProviderClinicLinksNew.RemoveAll(x => listClinicNumsForUser.Contains(x.ClinicNum) || x.ClinicNum==-1);
				listProviderClinicLinksNew.AddRange(listClinicNumsSelectedLinks.Select(x => new ProviderClinicLink(x,ProviderCur.ProvNum)));
				if(ProviderClinicLinks.Sync(listProviderClinicLinksNew,_listProviderClinicLinks)) {
					DataValid.SetInvalid(InvalidType.ProviderClinicLink);
				}
			}
		}

		private void FormProvEdit_Closing(object sender, System.ComponentModel.CancelEventArgs e) {
			if(DialogResult==DialogResult.OK) {
				//There can be a "hasChanged" boolean added in the future.  For now, due to FormProviderSetup, we need to refresh the cache just in case.
				SecurityAreaL.SetInvalid(InvalidType.Providers);
				return;
			}
			if(IsNew && !IsSavedByApi){
				using IDisposable keptDirect=KeepDirect();
				//UserPermissions.DeleteAllForProv(Providers.Cur.ProvNum);
				ProviderIdents.DeleteAllForProv(ProviderCur.ProvNum);
				if(!ProviderIdentArray.IsNullOrEmpty()) {
					DataValid.SetInvalid(InvalidType.ProviderIdents);
				}
				Providers.Delete(ProviderCur);
			}
		}

	}
}