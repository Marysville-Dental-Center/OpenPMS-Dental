using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDental.UI;
using System.Text.RegularExpressions;
using System.ComponentModel;
using OpenPmsDentalBusiness.Softphone;
using OpenPmsDentalBusiness.Api.SecurityArea;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormClinicEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Clinic ClinicCur;
		//private List<Provider> _listProv;
		///<summary>True if an HL7Def is enabled with the type HL7InternalType.MedLabv2_3, otherwise false.</summary>
		private bool _isMedLabHL7DefEnabled;
		///<summary>DefLink.FKey is ClinicNum to link to defs representing specialties for that clinic.</summary>
		public List<DefLink> ListDefLinksSpecialties;
		///<summary>As the window read them, for their save.</summary>
		private List<DefLink> _listDefLinksSpecialtiesOld=new List<DefLink>();
		///<summary>What Save leaves for SaveSpecialtiesAndPrefs: the clinic's own value, null for the practice's. Empty until then.</summary>
		private readonly Dictionary<PrefName,string> _dictionaryPrefs=new Dictionary<PrefName,string>();
		///<summary>List of clinics that will be used for validation. Hidden clinics and ClinicCur will not be present in this list. Some clinics in this list may not reflect what is in the cache or the database.</summary>
		private List<Clinic> _listClinicsForValidation;
		///<summary>MA-ROUTE-SECURITY: whether Save stored the clinic with everything of this window through the OpenPMS API. Else whoever opened the window stores it (SaveSpecialtiesAndPrefs).</summary>
		public bool IsSavedByApi;
		///<summary>MA-ROUTE-SECURITY: the clinic and what goes with it as the window opened.</summary>
		private Clinic _clinicOld;
		private ClinicEditRows _clinicEditRowsOld;

		///<summary>Provide the clinic that will be edited. Optionally provide a list of clinics with local changes if in the middle of editing multiple clinics in memory.</summary>
		public FormClinicEdit(Clinic clinic,List<Clinic> listClinics=null) {
			ClinicCur=SecurityCalls.IsOn() ? clinic.Copy() : clinic;//routed, a Save that is refused leaves the caller's as it is
			_clinicOld=clinic.Copy();
			//Initialize the list of clinics for validation with all non-hidden clinics in the cache.
			_listClinicsForValidation=Clinics.GetWhere(x => x.ClinicNum!=ClinicCur.ClinicNum,isShort:true);
			//Override any cached clinics with the list of clinics that were passed in. A user could be in the middle of editing the entire list of all clinics in memory.
			if(!listClinics.IsNullOrEmpty()) {
				List<long> listClinicNums=listClinics.Select(x => x.ClinicNum).ToList();
				//Remove clinics passed in since the ones passed in can have different values.
				_listClinicsForValidation.RemoveAll(x => listClinicNums.Contains(x.ClinicNum));
				//Add the clinics passed to the class wide list. This will have all of the clinics that were passed in.
				_listClinicsForValidation.AddRange(listClinics.FindAll(x => !x.IsHidden && x.ClinicNum!=ClinicCur.ClinicNum));
			}
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Clinic>(textClinicAbbr,nameof(Clinic.Abbr));
			_textLimits.Set<Clinic>(textDescription,nameof(Clinic.Description));
			_textLimits.Set<Clinic>(textAddress,nameof(Clinic.Address));
			_textLimits.Set<Clinic>(textAddress2,nameof(Clinic.Address2));
			_textLimits.Set<Clinic>(textCity,nameof(Clinic.City));
			_textLimits.Set<Clinic>(textState,nameof(Clinic.State));
			_textLimits.Set<Clinic>(textZip,nameof(Clinic.Zip));
			_textLimits.Set<Clinic>(textBillingAddress,nameof(Clinic.BillingAddress));
			_textLimits.Set<Clinic>(textBillingAddress2,nameof(Clinic.BillingAddress2));
			_textLimits.Set<Clinic>(textBillingCity,nameof(Clinic.BillingCity));
			_textLimits.Set<Clinic>(textBillingST,nameof(Clinic.BillingState));
			_textLimits.Set<Clinic>(textBillingZip,nameof(Clinic.BillingZip));
			_textLimits.Set<Clinic>(textPayToAddress,nameof(Clinic.PayToAddress));
			_textLimits.Set<Clinic>(textPayToAddress2,nameof(Clinic.PayToAddress2));
			_textLimits.Set<Clinic>(textPayToCity,nameof(Clinic.PayToCity));
			_textLimits.Set<Clinic>(textPayToST,nameof(Clinic.PayToState));
			_textLimits.Set<Clinic>(textPayToZip,nameof(Clinic.PayToZip));
			_textLimits.Set<Clinic>(textBankNumber,nameof(Clinic.BankNumber));
			_textLimits.Set<Clinic>(textClinicEmailAliasOverride,nameof(Clinic.EmailAliasOverride));
			_textLimits.Set<Clinic>(textMedLabAcctNum,nameof(Clinic.MedLabAccountNum));
			_textLimits.Set<Clinic>(textSchedRules,nameof(Clinic.SchedNote));
			//CRM-3c (docs/specs/click-to-call.md): the call button in the clinic's phone field.
			ClickToCall.AddToField(textPhone,CallKind.Clinic);
			Lan.F(this);
		}

		private void FormClinicEdit_Load(object sender, System.EventArgs e) {
			List<long> listSpecialtyDefNums=null;
			if(SecurityCalls.IsOn() && ClinicCur.ClinicNum!=0 && ApiRouting.IsReadInThisBuild(ApiArea.Security)) {//READS-SETUP: the clinic as it is now, with its specialties, in one call
				int itemOrder=ClinicCur.ItemOrder;//the order can be changed in the list and not saved yet
				(ClinicCur,listSpecialtyDefNums)=ClinicEdit.Read(ClinicCur.ClinicNum);
				ClinicCur.ItemOrder=itemOrder;
				_clinicOld=ClinicCur.Copy();
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				label11.Text=Lang.g(this,"City, Prov, Postal");
				label20.Text=Lang.g(this,"City, Prov, Postal");
				label15.Text=Lang.g(this,"City, Prov, Postal");
			}
			checkIsMedicalOnly.Checked=ClinicCur.IsMedicalOnly;
			if(Programs.UsingEcwTightOrFullMode()) {
				checkIsMedicalOnly.Visible=false;
			}
			if(ClinicCur.ClinicNum!=0) {
				textClinicNum.Text=ClinicCur.ClinicNum.ToString();
			}
			textExternalID.Text=ClinicCur.ExternalID.ToString();
			textDescription.Text=ClinicCur.Description;
			textClinicAbbr.Text=ClinicCur.Abbr;
			textPhone.Text=TelephoneNumbers.ReFormat(ClinicCur.Phone);
			textFax.Text=TelephoneNumbers.ReFormat(ClinicCur.Fax);
			checkUseBillingAddressOnClaims.Checked=ClinicCur.UseBillAddrOnClaims;
			checkExcludeFromInsVerifyList.Checked=ClinicCur.IsInsVerifyExcluded;
			if(PrefC.GetBool(PrefName.RxHasProc)) {
				checkProcCodeRequired.Enabled=true;
				checkProcCodeRequired.Checked=(ClinicCur.IsNew || ClinicCur.HasProcOnRx);
			}
			checkHidden.Checked=ClinicCur.IsHidden;
			textAddress.Text=ClinicCur.Address;
			textAddress2.Text=ClinicCur.Address2;
			textCity.Text=ClinicCur.City;
			textState.Text=ClinicCur.State;
			textZip.Text=ClinicCur.Zip;
			textBillingAddress.Text=ClinicCur.BillingAddress;
			textBillingAddress2.Text=ClinicCur.BillingAddress2;
			textBillingCity.Text=ClinicCur.BillingCity;
			textBillingST.Text=ClinicCur.BillingState;
			textBillingZip.Text=ClinicCur.BillingZip;
			textPayToAddress.Text=ClinicCur.PayToAddress;
			textPayToAddress2.Text=ClinicCur.PayToAddress2;
			textPayToCity.Text=ClinicCur.PayToCity;
			textPayToST.Text=ClinicCur.PayToState;
			textPayToZip.Text=ClinicCur.PayToZip;
			textBankNumber.Text=ClinicCur.BankNumber;
			textSchedRules.Text=ClinicCur.SchedNote;
			comboPlaceService.Items.Clear();
			comboPlaceService.Items.AddList<string>(Enum.GetNames(typeof(PlaceOfService)));
			comboPlaceService.SelectedIndex=(int)ClinicCur.DefaultPlaceService;
			comboInsBillingProv.Items.AddProvsAbbr(Providers.GetProvsForClinic(ClinicCur.ClinicNum));
			if(ClinicCur.InsBillingProv==0){
				radioInsBillingProvDefault.Checked=true;//default=0
			}
			else if(ClinicCur.InsBillingProv==-1){
				radioInsBillingProvTreat.Checked=true;//treat=-1
			}
			else{
				radioInsBillingProvSpecific.Checked=true;//specific=any number >0. Foreign key to ProvNum
				comboInsBillingProv.SetSelectedProvNum(ClinicCur.InsBillingProv);
			}
			comboDefaultProvider.Items.AddProvsAbbr(Providers.GetProvsForClinic(ClinicCur.ClinicNum));
			if(ClinicCur.DefaultProv>0){
				comboDefaultProvider.SetSelectedProvNum(ClinicCur.DefaultProv);
			}
			ListDefLinksSpecialties=listSpecialtyDefNums?.ConvertAll(x => new DefLink { DefNum=x,FKey=ClinicCur.ClinicNum,LinkType=DefLinkType.ClinicSpecialty })
				??DefLinks.GetDefLinksForClinicSpecialties(ClinicCur.ClinicNum);
			_listDefLinksSpecialtiesOld=ListDefLinksSpecialties.ToList();
			FillSpecialty();
			comboRegion.Items.Clear();
			comboRegion.Items.AddDefNone();
			comboRegion.Items.AddDefs(Defs.GetDefsForCategory(DefCat.Regions,true));
			comboRegion.SetSelectedDefNum(ClinicCur.Region);
			//Pre-select billing type if there is a clinicpref associated to the chosen clinic, otherwise "Use Global Preference".
			comboDefaultBillingType.Items.AddDefNone(Lan.g(this,"Use Global Preference"));
			comboDefaultBillingType.Items.AddDefs(Defs.GetDefsForCategory(DefCat.BillingTypes,true));
			//A new clinic has no number yet, and no value of its own. Rows with 0 are not a clinic's.
			comboDefaultBillingType.SetSelectedDefNum(ClinicCur.ClinicNum==0 ? 0 : ClinicPrefs.GetLong(PrefName.PracticeDefaultBillType,ClinicCur.ClinicNum));
			comboInsAutoReceiveNoAssign.Items.Add("Off");
			comboInsAutoReceiveNoAssign.Items.Add("On");
			comboInsAutoReceiveNoAssign.Items.Add("Use Global Preference");
			comboInsAutoReceiveNoAssign.SetSelected(2);//Default to use global preference.
			ClinicPref clinicPrefInsAutoReceiveNoAssign=ClinicPrefs.GetPref(PrefName.InsAutoReceiveNoAssign,ClinicCur.ClinicNum);
			if(clinicPrefInsAutoReceiveNoAssign!=null && ClinicCur.ClinicNum!=0) {
				comboInsAutoReceiveNoAssign.SetSelected(PIn.Int(clinicPrefInsAutoReceiveNoAssign.ValueString));
			}
			//"Always Assign Benefits to the Patient" checkbox is an override. If the clinic has this pref value, this means it is checked.
			ClinicPref clinicPrefAlwaysAssignBenToPatient=ClinicPrefs.GetPref(PrefName.InsDefaultAssignBen,ClinicCur.ClinicNum);
			if(clinicPrefAlwaysAssignBenToPatient!=null && ClinicCur.ClinicNum!=0) {
				checkAlwaysAssignBenToPatient.Checked=true;
			}
			EmailAddress emailAddress=EmailAddresses.GetOne(ClinicCur.EmailAddressNum);
			if(emailAddress!=null) {
				textEmail.Text=emailAddress.GetFrom();
				butEmailNone.Enabled=true;
			}
			textClinicEmailAliasOverride.Text=ClinicCur.EmailAliasOverride;
			_isMedLabHL7DefEnabled=HL7Defs.IsExistingHL7Enabled(0,true);
			if(_isMedLabHL7DefEnabled) {
				textMedLabAcctNum.Visible=true;
				labelMedLabAcctNum.Visible=true;
				textMedLabAcctNum.Text=ClinicCur.MedLabAccountNum;
			}
			comboBoxTimeZone.Items.Clear();
			List<TimeZoneInfo> listTimeZoneInfos=TimeZoneInfo.GetSystemTimeZones().ToList();
			comboBoxTimeZone.Items.AddList(listTimeZoneInfos, x=> x.DisplayName);
			for(int i=0;i<listTimeZoneInfos.Count;i++) {
				if(ClinicCur.TimeZone==listTimeZoneInfos[i].Id) {
					comboBoxTimeZone.SetSelected(i);
				}
			}
			if(comboBoxTimeZone.SelectedIndex<0) {
				int index=comboBoxTimeZone.Items.GetAll<TimeZoneInfo>().FindIndex(x => x.Id==TimeZoneInfo.Local.Id);
				if(index>-1) {
					comboBoxTimeZone.SetSelected(index);
				}
			}
			_clinicEditRowsOld=GetRows();
		}

		private ClinicEditRows GetRows() {
			return new ClinicEditRows { SpecialtyDefNums=ListDefLinksSpecialties.ConvertAll(x => x.DefNum),
				DefaultBillingType=comboDefaultBillingType.GetSelectedDefNum(),IsBenefitToPatient=checkAlwaysAssignBenToPatient.Checked,
				AutoReceiveNoAssign=comboInsAutoReceiveNoAssign.SelectedIndex==2 ? (bool?)null : comboInsAutoReceiveNoAssign.SelectedIndex==1,IsMedLabShown=_isMedLabHL7DefEnabled };
		}

		private void butPickInsBillingProv_Click(object sender,EventArgs e) {
			FrmProviderPick frmProviderPick=new FrmProviderPick(comboInsBillingProv.Items.GetAll<Provider>());
			frmProviderPick.ProvNumSelected=comboInsBillingProv.GetSelectedProvNum();
			frmProviderPick.ShowDialog();
			if(!frmProviderPick.IsDialogOK) {
				return;
			}
			comboInsBillingProv.SetSelectedProvNum(frmProviderPick.ProvNumSelected);
		}

		private void butPickDefaultProv_Click(object sender,EventArgs e) {
			FrmProviderPick frmProviderPick=new FrmProviderPick(comboDefaultProvider.Items.GetAll<Provider>());
			frmProviderPick.ProvNumSelected=comboDefaultProvider.GetSelectedProvNum();//this is 0 if selectedIndex -1
			frmProviderPick.ShowDialog();
			if(!frmProviderPick.IsDialogOK) {
				return;
			}
			if(frmProviderPick.ProvNumSelected>0){
				comboDefaultProvider.SetSelectedProvNum(frmProviderPick.ProvNumSelected);
			}
		}

		private void butNone_Click(object sender,EventArgs e) {
			comboDefaultProvider.SetSelectedProvNum(0);
		}

		private void FillSpecialty() {
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ClinicSpecialty);
			gridSpecialty.BeginUpdate();
			gridSpecialty.Columns.Clear();
			gridSpecialty.Columns.Add(new GridColumn(Lan.g(gridSpecialty.TranslationName,"Specialty"),100));
			gridSpecialty.ListGridRows.Clear();
			GridRow row;
			string specialtyDescript;
			for(int i = 0;i<ListDefLinksSpecialties.Count;i++) {
				row=new GridRow();
				specialtyDescript="";
				Def def = listDefs.FirstOrDefault(x => x.DefNum==ListDefLinksSpecialties[i].DefNum);
				if(def!=null) {
					specialtyDescript=def.ItemName+(def.IsHidden ? (" ("+Lan.g(this,"hidden")+")") : "");
				}
				row.Cells.Add(specialtyDescript);
				row.Tag=ListDefLinksSpecialties[i];
				gridSpecialty.ListGridRows.Add(row);
			}
			gridSpecialty.EndUpdate();
		}
		
		private void butAdd_Click(object sender,EventArgs e) {
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ClinicSpecialty);
			formDefinitionPicker.HasShowHiddenOption=false;
			formDefinitionPicker.IsMultiSelectionMode=true;
			formDefinitionPicker.ShowDialog();
			if(formDefinitionPicker.DialogResult==DialogResult.OK) {
				for(int i=0;i<formDefinitionPicker.ListDefsSelected.Count;i++) {
					if(ListDefLinksSpecialties.Any(x => x.DefNum==formDefinitionPicker.ListDefsSelected[i].DefNum)) {
						continue;//Definition already added to this clinic. 
					}
					DefLink defLink=new DefLink();
					defLink.DefNum=formDefinitionPicker.ListDefsSelected[i].DefNum;
					defLink.FKey=ClinicCur.ClinicNum;//could be 0 if IsNew
					defLink.LinkType=DefLinkType.ClinicSpecialty;
					ListDefLinksSpecialties.Add(defLink);
				}
				FillSpecialty();
			}
		}

		private void butRemove_Click(object sender,EventArgs e) {
			if(gridSpecialty.SelectedIndices.Length==0) {
				MessageBox.Show(Lan.g(this,"Please select a specialty first."));
				return;
			}
			gridSpecialty.SelectedIndices
				.Select(x => (DefLink)gridSpecialty.ListGridRows[x].Tag).ToList()
				.ForEach(x => ListDefLinksSpecialties.Remove(x));
			FillSpecialty();
		}

		private void butEmail_Click(object sender,EventArgs e) {
			using FormEmailAddresses formEmailAddresses=new FormEmailAddresses();
			formEmailAddresses.IsSelectionMode=true;
			formEmailAddresses.ShowDialog();
			if(formEmailAddresses.DialogResult!=DialogResult.OK) {
				return;
			}
			ClinicCur.EmailAddressNum=formEmailAddresses.EmailAddressNum;
			textEmail.Text=EmailAddresses.GetOne(formEmailAddresses.EmailAddressNum).GetFrom();
			butEmailNone.Enabled=true;
		}

		private void buttDetachEmail_Click(object sender,EventArgs e) {
			ClinicCur.EmailAddressNum=0;
			textEmail.Text="";
			butEmailNone.Enabled=false;
		}

		///<summary>Stores the clinic's specialties and its own values of three preferences as the window has them. The window does not store the clinic itself: whoever opened it does, and calls
		///this then. clinicNum is the clinic's number, which a new clinic gets with its insert. Returns true if a specialty changed; the other computers are told of the preferences here.</summary>
		public bool SaveSpecialtiesAndPrefs(long clinicNum) {
			bool hasPrefsChanged=false;
			foreach(KeyValuePair<PrefName,string> keyValuePair in _dictionaryPrefs) {
				hasPrefsChanged|=keyValuePair.Value==null ? ClinicPrefs.DeletePrefs(clinicNum,new List<PrefName> { keyValuePair.Key })>0 : ClinicPrefs.Upsert(keyValuePair.Key,clinicNum,keyValuePair.Value);
			}
			if(hasPrefsChanged) {
				DataValid.SetInvalid(InvalidType.ClinicPrefs);
			}
			ListDefLinksSpecialties.ForEach(x => x.FKey=clinicNum);
			bool hasChanged=false;
			SetupSaveL.TrySaveAfter(() => hasChanged=DefLinks.SetLinks(DefLinkType.ClinicSpecialty,clinicNum,ListDefLinksSpecialties.ConvertAll(x => x.DefNum),
				_listDefLinksSpecialtiesOld),Lan.g(this,"The clinic was saved, but its specialties were not changed."));
			return hasChanged;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			#region Validation 
			if(textDescription.Text==""){
				MsgBox.Show(this,"Description cannot be blank.");
				return;
			}
			if(textClinicAbbr.Text==""){
				MsgBox.Show(this,"Abbreviation cannot be blank.");
				return;
			}
			if(radioInsBillingProvSpecific.Checked && comboInsBillingProv.GetSelectedProvNum()==0){//a provider who was hidden since stays 
				MsgBox.Show(this,"You must select a provider.");
				return;
			}
			//Check to see if abbr already exists. The check will only happen for non-hidden clinics.
			if(!checkHidden.Checked && _listClinicsForValidation.Any(x => x.Abbr.ToLower()==textClinicAbbr.Text.ToLower().Trim())) {
				MsgBox.Show(this,"Abbreviation already exists.");
				return;
			}
			string phone=textPhone.Text;
			if(Application.CurrentCulture.Name=="en-US"){
				phone=phone.Replace("(","");
				phone=phone.Replace(")","");
				phone=phone.Replace(" ","");
				phone=phone.Replace("-","");
				if(phone.Length!=0 && phone.Length!=10){
					MsgBox.Show(this,"Invalid phone");
					return;
				}
			}
			string fax=textFax.Text;
			if(Application.CurrentCulture.Name=="en-US") {
				fax=fax.Replace("(","");
				fax=fax.Replace(")","");
				fax=fax.Replace(" ","");
				fax=fax.Replace("-","");
				if(fax.Length!=0 && fax.Length!=10) {
					MsgBox.Show(this,"Invalid fax");
					return;
				}
			}
			if(_isMedLabHL7DefEnabled //MedLab HL7 def is enabled, so textMedLabAcctNum is visible
				&& !SecurityCalls.IsOn() //the save itself refuses an account in use, and the list in memory can be without the accounts of the others
				&& !string.IsNullOrWhiteSpace(textMedLabAcctNum.Text) //MedLabAcctNum has been entered
				&& Clinics.GetWhere(x => x.ClinicNum!=ClinicCur.ClinicNum)
						.Any(x => x.MedLabAccountNum==textMedLabAcctNum.Text.Trim())) //this account num is already in use by another Clinic
			{
				MsgBox.Show(this,"The MedLab Account Number entered is already in use by another clinic.");
				return;
			}
			if(checkHidden.Checked) {
				//ensure that there are no users who have only this clinic assigned to them.
				List<Userod> listUserodsRestricted = Userods.GetUsersOnlyThisClinic(ClinicCur.ClinicNum);
				if(listUserodsRestricted.Count > 0) {
					MessageBox.Show(Lan.g(this,"You may not hide this clinic as the following users are restricted to only this clinic") + ": "
						+ string.Join(", ",listUserodsRestricted.Select(x => x.UserName)));
					return;
				}
			}
			long externalID=0;
			if(textExternalID.Text != "") {
				try {
					externalID=long.Parse(textExternalID.Text);
				}
				catch {
					MsgBox.Show(this,"Please fix data entry errors first."+"\r\n"+", The External ID must be a number. No letters or symbols allowed.");
					return;
				}
			}
			if(!Regex.IsMatch(textClinicEmailAliasOverride.Text,"^[A-Za-z0-9.@]*$")) {
				MsgBox.Show(this,"The Email Alias Override can only contain letters, numbers, period (.), and the at sign (@).");
				return;
			}
			#endregion Validation
			#region Set Values
			ClinicCur.IsMedicalOnly=checkIsMedicalOnly.Checked;
			ClinicCur.IsInsVerifyExcluded=checkExcludeFromInsVerifyList.Checked;
			ClinicCur.HasProcOnRx=checkProcCodeRequired.Checked;
			ClinicCur.Abbr=textClinicAbbr.Text;
			ClinicCur.Description=textDescription.Text;
			ClinicCur.Phone=phone;
			ClinicCur.Fax=fax;
			ClinicCur.Address=textAddress.Text;
			ClinicCur.Address2=textAddress2.Text;
			ClinicCur.City=textCity.Text;
			ClinicCur.State=textState.Text;
			ClinicCur.Zip=textZip.Text;
			ClinicCur.BillingAddress=textBillingAddress.Text;
			ClinicCur.BillingAddress2=textBillingAddress2.Text;
			ClinicCur.BillingCity=textBillingCity.Text;
			ClinicCur.BillingState=textBillingST.Text;
			ClinicCur.BillingZip=textBillingZip.Text;
			ClinicCur.PayToAddress=textPayToAddress.Text;
			ClinicCur.PayToAddress2=textPayToAddress2.Text;
			ClinicCur.PayToCity=textPayToCity.Text;
			ClinicCur.PayToState=textPayToST.Text;
			ClinicCur.PayToZip=textPayToZip.Text;
			ClinicCur.BankNumber=textBankNumber.Text;
			ClinicCur.DefaultPlaceService=(PlaceOfService)comboPlaceService.SelectedIndex;
			ClinicCur.UseBillAddrOnClaims=checkUseBillingAddressOnClaims.Checked;
			ClinicCur.IsHidden=checkHidden.Checked;
			ClinicCur.ExternalID=externalID;
			ClinicCur.EmailAliasOverride=textClinicEmailAliasOverride.Text.Trim();
			ClinicCur.Region=comboRegion.GetSelectedDefNum();
			if(radioInsBillingProvDefault.Checked){//default=0
				ClinicCur.InsBillingProv=0;
			}
			else if(radioInsBillingProvTreat.Checked){//treat=-1
				ClinicCur.InsBillingProv=-1;
			}
			else{
				ClinicCur.InsBillingProv=comboInsBillingProv.GetSelectedProvNum();
			}
			ClinicCur.DefaultProv=comboDefaultProvider.GetSelectedProvNum();//0 for selectedIndex -1
			if(_isMedLabHL7DefEnabled) {
				ClinicCur.MedLabAccountNum=textMedLabAcctNum.Text.Trim();
			}
			ClinicCur.SchedNote=textSchedRules.Text;
			if(comboBoxTimeZone.SelectedIndex>-1){
				ClinicCur.TimeZone=comboBoxTimeZone.GetSelected<TimeZoneInfo>().Id;
			}
			//Stored by SaveSpecialtiesAndPrefs, once the clinic has a number. Null: the practice's value, so no row.
			_dictionaryPrefs[PrefName.PracticeDefaultBillType]=comboDefaultBillingType.GetSelectedDefNum()!=0 ? POut.Long(comboDefaultBillingType.GetSelectedDefNum()) : null;
			//If checked, a row that says no. Unchecked is not a value of its own.
			_dictionaryPrefs[PrefName.InsDefaultAssignBen]=checkAlwaysAssignBenToPatient.Checked ? "0" : null;
			_dictionaryPrefs[PrefName.InsAutoReceiveNoAssign]=comboInsAutoReceiveNoAssign.SelectedIndex==2 ? null : POut.Int(comboInsAutoReceiveNoAssign.SelectedIndex);//2=Use Global Preference
			#endregion Set Values
			if(SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY: in one request, for whoever opened the window
				if(!SecurityAreaL.TrySave(() => ClinicEdit.Save(this,ClinicCur,_clinicOld,GetRows(),_clinicEditRowsOld))) {
					return;
				}
				IsSavedByApi=true;
				DataValid.SetInvalidNoSignal(InvalidType.Providers,InvalidType.ClinicPrefs,InvalidType.Programs);
			}
			DialogResult=DialogResult.OK;
		}

		private void checkHidden_CheckedChanged(object sender,EventArgs e) {
			if(!checkHidden.Checked) { //Unhiding clinic
				return;
			}
			//User is trying to hide clinic
			long numPatients=Clinics.GetPatientCount(ClinicCur.ClinicNum);
			if(numPatients>0) { //Patients attached to this clinic
				MsgBox.Show(this,"There are "+numPatients+" patient(s) attached to this clinic. It cannot be hidden until they are removed.");
				checkHidden.Checked=false; //Return box to unchecked
			}
		}

	}
}