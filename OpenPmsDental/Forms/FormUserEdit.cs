using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SecurityArea;
using OpenPmsDentalBusiness.Api.TasksArea;
using System.Linq;
using System.Collections.Generic;
using System.DirectoryServices;
using CodeBase;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormUserEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		///<summary></summary>
		public Userod UserodCur;
		///<summary>The user as the window opened. Save writes only what differs from it.</summary>
		private Userod _userodOld;
		private readonly ToolTip _toolTipBadge=new ToolTip();
		private List<AlertSub> _listAlertSubsUserTypesOld;
		private List<UserGroup> _listUserGroups;
		private List<Clinic> _listClinics;
		///<summary>The password that was entered in FormUserPassword.</summary>
		private string _passwordTyped;
		///<summary>Save gives the user a start password: chosen with the password button, or a new user without a typed one.</summary>
		private bool _isStartPassword;
		///<summary>Fills the badge box when a card is swiped in it.</summary>
		private readonly BadgeSwipe _badgeSwipe=new BadgeSwipe();
		///<summary>The alert categories that are available to be selected. Some alert types will not be displayed if this is not OD HQ.</summary>
		private List<AlertCategory> _listAlertCategories;
		///<summary>The UserOdPref for DoseSpot User ID.</summary>
		private UserOdPref _userOdPrefDoseSpotDefault;
		private List<Employee> _listEmployees;
		private List<Provider> _listProviders;
		private bool _isFromAddUser;
		///<summary>Somebody without Security Admin adds the user, who is restricted to clinics themselves: they give their own clinics only.</summary>
		private bool _isAddedByRestrictedUser;
		///<summary>The clinics of the Clinics tab. Alerts can be subscribed to at every clinic.</summary>
		private List<Clinic> _listClinicsToGive;
		private bool _isFromCentralUserEdit;
		private List<UserOdPref> _listUserOdPrefsDoseSpotOld;
		///<summary>The settings of this user that the window shows, as the OpenPMS API gave them with the user (UserEdit.GetForWindow); null when they are not read that way.</summary>
		private List<UserOdPref> _listUserOdPrefsRead;
		private List<UserOdPref> _listUserOdPrefsDoseSpotNew;
		private bool _isFillingList;
		private UserOdPref _userOdPrefLogOffAfterMinutes;
		private string _logOffAfterMinutesInitialValue;
		///<summary>MA-ROUTE-SECURITY: the user's clinics as the window opened, those of the list only.</summary>
		private List<long> _listClinicNumsOld=new List<long>();
		private List<long> _listUserGroupNumsOld=new List<long>();
		///<summary>MA-ROUTE-SECURITY: the API's questions that were answered with Yes in this window.</summary>
		private readonly List<string> _listConfirmed=new List<string>();
		///<summary>MA-ROUTE-SECURITY: what those questions were about. Changed since, they are asked anew.</summary>
		private string _textConfirmed="";
		///<summary>The start password of a Save that was not done: Save pressed again gives the same one, for the user may have it already.</summary>
		private string _startPassword;
		private PasswordContainer _passwordContainerStart;

		///<summary></summary>
		public FormUserEdit(Userod userod,bool isFromAddUser=false,bool isFromCentralUserEdit=false) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<UserOdPref>(textDoseSpotUserID,nameof(UserOdPref.ValueString));
			_textLimits.Set<UserOdPref>(textLogOffAfterMinutes,nameof(UserOdPref.ValueString));
			_textLimits.Set<Userod>(textUserName,nameof(Userod.UserName));
			_textLimits.Set<Userod>(textBadgeId,nameof(Userod.BadgeId));
			Lan.F(this);
			UserodCur=userod.Copy();
			_userodOld=userod.Copy();
			_isFromAddUser=isFromAddUser;
			_isFromCentralUserEdit=isFromCentralUserEdit;
			textBadgeId.KeyPress+=textBadgeId_KeyPress;
			Disposed+=(sender,e) => _toolTipBadge.Dispose();
		}

		private void textBadgeId_KeyPress(object sender,KeyPressEventArgs e) {
			string number=_badgeSwipe.Add(e.KeyChar);
			if(number==null) {
				return;
			}
			textBadgeId.Text=number;//in place of what was in the box
			textBadgeId.SelectionStart=number.Length;
			e.Handled=true;
		}

		private void FormUserEdit_Load(object sender, System.EventArgs e) {
			if(UserodCur.UserNum!=0 && SecurityCalls.IsOnForPasswords() && OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Security)) {//READS-SETUP
				Userod userod=null;
				bool hasBadge=false;
				if(!SecurityAreaL.TrySave(() => userod=UserEdit.GetForWindow(UserodCur,out hasBadge,out _listUserOdPrefsRead))) {
					DialogResult=DialogResult.Cancel;
					return;
				}
				UserodCur=userod;
				_userodOld=userod.Copy();
				textBadgeId.PlaceholderText=hasBadge ? Lan.g(this,"(set)") : "";
				_toolTipBadge.SetToolTip(textBadgeId,Lan.g(this,"The number of a badge is not shown. Blank keeps it as it is. To take a badge away: Setup, Users and Security, Security Badges."));
			}
			_userOdPrefLogOffAfterMinutes=_listUserOdPrefsRead!=null ? _listUserOdPrefsRead.Find(x => x.FkeyType==UserOdFkeyType.LogOffTimerOverride)
				: UserOdPrefs.GetByUserAndFkeyType(UserodCur.UserNum,UserOdFkeyType.LogOffTimerOverride).FirstOrDefault();
			_logOffAfterMinutesInitialValue=_userOdPrefLogOffAfterMinutes?.ValueString??"";
			textLogOffAfterMinutes.Text=_logOffAfterMinutesInitialValue;
			checkIsHidden.Checked=UserodCur.IsHidden;
			if(UserodCur.UserNum!=0) {
				textUserNum.Text=UserodCur.UserNum.ToString();
			}
			textUserName.Text=UserodCur.UserName;
			textDomainUser.Text=DomainLogin.GetAccountName(UserodCur.DomainUser);
			if(!DomainLogin.IsSwitchedOn()) {
				labelDomainUser.Visible=false;
				textDomainUser.Visible=false;
				butPickDomainUser.Visible=false;
			}
			checkRequireReset.Checked=UserodCur.IsPasswordResetRequired;
			_listUserGroups=UserGroups.GetList(_isFromCentralUserEdit);
			_listUserGroupNumsOld=UserGroupAttaches.GetForUser(UserodCur.UserNum).Select(x => x.UserGroupNum).ToList();
			_isFillingList=true;
			for(int i=0;i<_listUserGroups.Count;i++){
				listUserGroup.Items.Add(_listUserGroups[i].Description,_listUserGroups[i]);
				if(!_isFromAddUser && UserodCur.IsInUserGroup(_listUserGroups[i].UserGroupNum)) {
					listUserGroup.SetSelected(i);
				}
				if(_isFromAddUser && _listUserGroups[i].UserGroupNum==PrefC.GetLong(PrefName.DefaultUserGroup)) {
					listUserGroup.SetSelected(i);
				}
			}
			if(listUserGroup.SelectedIndices.Count==0){//never allowed to delete last group, so this won't fail
				listUserGroup.SelectedIndex=0;
			}
			_isFillingList=false;
			securityTreeUser.FillTreePermissionsInitial();
			RefreshUserTree();
			listEmployee.Items.Clear();
			listEmployee.Items.Add(Lan.g(this,"none"));
			listEmployee.SelectedIndex=0;
			_listEmployees=Employees.GetDeepCopy(true);
			if(UserodCur.EmployeeNum!=0 && !_listEmployees.Exists(x => x.EmployeeNum==UserodCur.EmployeeNum)) {
				Employee employeeHidden=Employees.GetEmp(UserodCur.EmployeeNum);//stays in the list, or a save would take it from the user
				if(employeeHidden!=null) {
					_listEmployees.Add(employeeHidden);
				}
			}
			for(int i=0;i<_listEmployees.Count;i++){
				listEmployee.Items.Add(Employees.GetNameFL(_listEmployees[i]));
				if(UserodCur.EmployeeNum==_listEmployees[i].EmployeeNum) {
					listEmployee.SelectedIndex=i+1;
				}
			}
			listProv.Items.Clear();
			listProv.Items.Add(Lan.g(this,"none"));
			listProv.SelectedIndex=0;
			_listProviders=Providers.GetDeepCopy(true);
			if(UserodCur.ProvNum!=0 && !_listProviders.Exists(x => x.ProvNum==UserodCur.ProvNum)) {
				Provider providerHidden=Providers.GetProv(UserodCur.ProvNum);
				if(providerHidden!=null) {
					_listProviders.Add(providerHidden);
				}
			}
			for(int i=0;i<_listProviders.Count;i++) {
				listProv.Items.Add(_listProviders[i].GetLongDesc());
				if(UserodCur.ProvNum==_listProviders[i].ProvNum) {
					listProv.SelectedIndex=i+1;
				}
			}
			bool isAddedWithoutAdmin=_isFromAddUser && !Security.IsAuthorized(EnumPermType.SecurityAdmin,true);
			if(isAddedWithoutAdmin) {//owner, 2026-12-25: UserRules.GetRefusalOfNewUser
				listProv.Enabled=false;
				label4.Text=UserRules.GetTextProvider();
			}
			_isAddedByRestrictedUser=isAddedWithoutAdmin && PrefC.HasClinicsEnabled && Security.CurUser.ClinicIsRestricted;
			_listClinics=Clinics.GetDeepCopy(true);
			_listClinicsToGive=_isAddedByRestrictedUser ? Clinics.GetForUserod(Security.CurUser) : _listClinics;
			if(!InsuranceL.TrySave(() => _listAlertSubsUserTypesOld=AlertSubs.GetAllForUser(UserodCur.UserNum))) {//READS-SETUP: not known, so not to be saved as none
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!_isFromCentralUserEdit) {//Hidden clinics that are the user's stay in the lists, or a save would take them from the user, or ask for another default clinic.
				List<long> listClinicNumsOfUser=_listAlertSubsUserTypesOld.Select(x => x.ClinicNum).ToList();
				if(UserodCur.ClinicIsRestricted) {//Rows left from before say nothing about a user who sees every clinic, and shown they would restrict the user.
					listClinicNumsOfUser.AddRange(UserClinics.GetForUser(UserodCur.UserNum).Select(x => x.ClinicNum));
				}
				_listClinics.AddRange(Clinics.GetWhere(x => x.IsHidden && (x.ClinicNum==UserodCur.ClinicNum || listClinicNumsOfUser.Contains(x.ClinicNum))));
			}
			List<long> listClinicNumsSubscribed;
			bool isAllClinicsSubscribed=false;
			if(_listAlertSubsUserTypesOld.Select(x => x.ClinicNum).Contains(-1)) {//User subscribed to all clinics
				isAllClinicsSubscribed=true;
				listClinicNumsSubscribed=_listClinics.Select(x => x.ClinicNum).Distinct().ToList();
			}
			else {
				listClinicNumsSubscribed=_listAlertSubsUserTypesOld.Select(x => x.ClinicNum).Distinct().ToList();
			}
			List<long> listAlertCategoryNums=_listAlertSubsUserTypesOld.Select(x => x.AlertCategoryNum).Distinct().ToList();
			listAlertSubMulti.Items.Clear();
			_listAlertCategories=AlertCategories.GetDeepCopy();
			List<long> listAlertCategoryNumsUser=_listAlertSubsUserTypesOld.Select(x => x.AlertCategoryNum).ToList();
			for(int i=0;i<_listAlertCategories.Count;i++) {
				listAlertSubMulti.Items.Add(Lan.g(this,AlertCategories.GetDescriptionShown(_listAlertCategories[i])));
				listAlertSubMulti.SetSelected(i,listAlertCategoryNumsUser.Contains(_listAlertCategories[i].AlertCategoryNum));
			}
			if(!PrefC.HasClinicsEnabled) {
				tabClinics.Enabled=false;//Disables all controls in the clinics tab.  Tab is still selectable.
				listAlertSubsClinicsMulti.Visible=false;
				labelAlertClinic.Visible=false;
			}
			else {
				listClinic.Items.Clear();
				listClinic.Items.Add(Lan.g(this,"All"));
				listAlertSubsClinicsMulti.Items.Add(Lan.g(this,"All"));
				listAlertSubsClinicsMulti.Items.Add(Lan.g(this,"Headquarters"));
				if(_isAddedByRestrictedUser) {//All is not theirs to give: none is chosen yet
					labelClinicsOfAdder.Text=UserRules.GetTextClinics();
					labelClinicsOfAdder.Visible=true;
				}
				else if(UserodCur.ClinicNum==0 && !UserodCur.ClinicIsRestricted) {//Unrestricted. A restricted user without a default clinic gets none selected: Save asks for it.
					listClinic.SetSelected(0);
					listClinicMulti.Enabled=false;
				}
				if(isAllClinicsSubscribed) {//They are subscribed to all clinics
					listAlertSubsClinicsMulti.SetSelected(0);
				}
				else if(listClinicNumsSubscribed.Contains(0)) {//They are subscribed to Headquarters
					listAlertSubsClinicsMulti.SetSelected(1);
				}
				List<UserClinic> listUserClinics=UserClinics.GetForUser(UserodCur.UserNum);
				_listClinicNumsOld=listUserClinics.Select(x => x.ClinicNum).Where(IsClinicShown).ToList();
				string GetAbbr(Clinic clinic) {
					return clinic.Abbr+(clinic.IsHidden ? " "+Lan.g("Defs","(hidden)") : "");
				}
				for(int i=0;i<_listClinicsToGive.Count;i++) {
					listClinic.Items.Add(GetAbbr(_listClinicsToGive[i]));
					listClinicMulti.Items.Add(GetAbbr(_listClinicsToGive[i]));
					if(UserodCur.ClinicNum==_listClinicsToGive[i].ClinicNum) {
						listClinic.SetSelected(i+1);
					}
					if((UserodCur.ClinicNum!=0 || UserodCur.ClinicIsRestricted) && listUserClinics.Exists(x => x.ClinicNum==_listClinicsToGive[i].ClinicNum)) {
						listClinicMulti.SetSelected(i);//No "All" option, don't select i+1
					}
				}
				for(int i=0;i<_listClinics.Count;i++) {
					listAlertSubsClinicsMulti.Items.Add(GetAbbr(_listClinics[i]));
					if(!isAllClinicsSubscribed && _listAlertSubsUserTypesOld.Exists(x => x.ClinicNum==_listClinics[i].ClinicNum)) {
						listAlertSubsClinicsMulti.SetSelected(i+2);//All+HQ
					}
				}
			}
			if(DomainLogin.IsWindowsAccountsOnly) {//nobody has a password here (docs/specs/api-reads.md, 8.6)
				butPassword.Visible=false;
				LayoutManager.MoveLocation(butUnlock,butPassword.Location);
				checkRequireReset.Visible=false;
				LayoutManager.MoveLocation(checkIsHidden,checkRequireReset.Location);
			}
			else if(!UserEdit.HasPassword(UserodCur)) {
				butPassword.Text=Lan.g(this,"Create Password");
			}
			if(IsNew) {
				butUnlock.Visible=false;
			}
			List<long> listClinicNumsDoseSpot=Clinics.GetForUserod(Security.CurUser,true).Select(x => x.ClinicNum)
				.Union(new List<long>() { 0 })//Always include 0 clinic, this is the default, NOT a headquarters only value.
				.Distinct()
				.ToList();
			long programNumErx=Programs.GetCur(ProgramName.eRx).ProgramNum;
			_listUserOdPrefsDoseSpotOld=_listUserOdPrefsRead!=null ? _listUserOdPrefsRead.FindAll(x => x.FkeyType==UserOdFkeyType.Program && listClinicNumsDoseSpot.Contains(x.ClinicNum))
				: UserOdPrefs.GetByUserAndFkeyAndFkeyType(UserodCur.UserNum,programNumErx,UserOdFkeyType.Program,listClinicNumsDoseSpot);
			_listUserOdPrefsDoseSpotNew=_listUserOdPrefsDoseSpotOld.Select(x => x.Clone()).ToList();
			_userOdPrefDoseSpotDefault=_listUserOdPrefsDoseSpotNew.Find(x => x.ClinicNum==0);
			if(_userOdPrefDoseSpotDefault==null) {
				_userOdPrefDoseSpotDefault=_listUserOdPrefsRead!=null ? new UserOdPref { IsNew=true,UserNum=UserodCur.UserNum,FkeyType=UserOdFkeyType.Program,Fkey=programNumErx,ValueString="" }
					: DoseSpot.GetDoseSpotUserIdFromPref(UserodCur.UserNum,0);
				_listUserOdPrefsDoseSpotNew.Add(_userOdPrefDoseSpotDefault);
			}
			textDoseSpotUserID.Text=_userOdPrefDoseSpotDefault.ValueString;
			if(_isFromAddUser && !Security.IsAuthorized(EnumPermType.SecurityAdmin,true)) {
				butPassword.Visible=false;
				checkRequireReset.Checked=!DomainLogin.IsWindowsAccountsOnly;
				checkRequireReset.Enabled=false;
				butUnlock.Visible=false;
				}
			if(!PrefC.HasClinicsEnabled) {
				butDoseSpotAdditional.Visible=false;
			}
			if(_isFromCentralUserEdit) {
				tabControl1.TabPages.Remove(tabClinics);
				tabControl1.TabPages.Remove(tabAlertSubs);
				textDomainUser.Enabled=false;
				textUserName.Enabled=false;
				checkRequireReset.Enabled=false;
				checkIsHidden.Enabled=false;
				labelAutoLogoff.Enabled=false;
				textLogOffAfterMinutes.Enabled=false;
				listUserGroup.Enabled=false;
				butPassword.Enabled=false;
				butUnlock.Enabled=false;
			}
			textBadgeId.Text=UserEdit.IsBadgeKnown(UserodCur) ? UserodCur.BadgeId : "";
		}

		private bool IsClinicShown(long clinicNum) {
			return _listClinics.Exists(x => x.ClinicNum==clinicNum);
		}

		///<summary>Refreshes the security tree in the "Users" tab.</summary>
		private void RefreshUserTree() {
			securityTreeUser.FillForUserGroup(listUserGroup.GetListSelected<UserGroup>().Select(x => x.UserGroupNum).ToList());
		}

		private void listUserGroup_SelectedIndexChanged(object sender,EventArgs e) {
			if(_isFillingList) {
				return;
			}
			RefreshUserTree();
		}

		private void butPickDomainUser_Click(object sender,EventArgs e) {
			//DirectoryEntry does recognize an empty string as a valid LDAP entry and will just return all logins from all available domains
			//But all logins should be on the same domain, so this field is required
			if(string.IsNullOrWhiteSpace(PrefC.GetString(PrefName.DomainLoginPath))) {
				MsgBox.Show(this,"DomainLoginPath is missing in security settings. DomainLoginPath is required before assigning domain logins to user accounts.");
				return;
			}
			//Try to access the specified DomainLoginPath
			try {
				DirectoryEntry.Exists(PrefC.GetString(PrefName.DomainLoginPath));
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"An error occurred while attempting to access the provided DomainLoginPath:")+" "+ex.Message);
				return;
			}
			using FormDomainUserPick formDomainUserPick=new FormDomainUserPick();
			formDomainUserPick.ShowDialog();
			if(formDomainUserPick.DialogResult==DialogResult.OK && formDomainUserPick.SelectedDomainName!=null) { //only check for null, as empty string should clear the field
				UserodCur.DomainUser=DomainLogin.BuildDomainUser(DomainGuid.Get(),formDomainUserPick.SelectedDomainName);//"" for None
				textDomainUser.Text=formDomainUserPick.SelectedDomainName;
			}
		}

		private void listClinic_MouseClick(object sender,MouseEventArgs e) {
			int idx=listClinic.IndexFromPoint(e.Location);
			if(idx==-1){
				return;
			}
			if(idx==0 && _isAddedByRestrictedUser) {
				listClinic.SetAll(false);
				MessageBox.Show(UserRules.GetTextClinics());
				return;
			}
			if(idx==0){//all
				listClinicMulti.Enabled=false;
				listClinicMulti.SetAll(false);
			}
			else{
				listClinicMulti.Enabled=true;
			}
		}

		private void butPassword_Click(object sender, System.EventArgs e) {
			bool isCreate=!UserEdit.HasPassword(UserodCur);
			using FormUserPassword formUserPassword=new FormUserPassword(isCreate,UserodCur.UserName);
			//One's own password is changed only by somebody who knows it (owner, 2026-12-25); one without a stored password has nothing to show.
			formUserPassword.IsInSecurityWindow=UserodCur.UserNum==0 || UserodCur.UserNum!=Security.CurUser.UserNum || Authentication.IsNoPassword(Security.CurUser.Password);
			formUserPassword.IsUserNameFinal=false;//Save compares it with the name as it is then
			formUserPassword.ShowDialog();
			if(formUserPassword.DialogResult==DialogResult.Cancel){
				return;
			}
			_isStartPassword=formUserPassword.IsStartPassword;
			if(_isStartPassword) {
				checkRequireReset.Checked=true;
				butPassword.Text=Lan.g(this,"Change Password");
				return;
			}
			UserodCur.SetPassword(formUserPassword.PasswordContainer_);
			UserodCur.PasswordIsStrong=formUserPassword.IsPasswordStrong;
			_passwordTyped=formUserPassword.PasswordTyped;
			if(string.IsNullOrEmpty(UserodCur.PasswordHash)) {
				butPassword.Text=Lan.g(this,"Create Password");
			}
			else{
				butPassword.Text=Lan.g(this,"Change Password");
			}
		}

		private void butUnlock_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Users can become locked when invalid credentials have been entered several times in a row.\r\n"
				+"Unlock this user so that more log in attempts can be made?"))
			{
				return;
			}
			try {
				Userods.Unlock(UserodCur);//what else was changed here waits for Save
				AccessLog.UserUnlocked(_userodOld.UserName);
				MsgBox.Show(this,"User has been unlocked.");
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//MA-ROUTE-SECURITY
				SecurityAreaL.ShowRefusal(ex);
			}
			catch(Exception) {
				MsgBox.Show(this,"There was a problem unlocking this user.  Please call support or wait the allotted lock time.");
			}
		}

		private void butDoseSpotAdditional_Click(object sender,EventArgs e) {
			_userOdPrefDoseSpotDefault.ValueString=textDoseSpotUserID.Text;
			using FormUserPrefAdditional formUserPrefAdditional=new FormUserPrefAdditional(_listUserOdPrefsDoseSpotNew,UserodCur);
			formUserPrefAdditional.ShowDialog();
			if(formUserPrefAdditional.DialogResult==DialogResult.OK) {
				_listUserOdPrefsDoseSpotNew=formUserPrefAdditional.ListUserOdPrefsOut;
				_userOdPrefDoseSpotDefault=_listUserOdPrefsDoseSpotNew.Find(x => x.ClinicNum==0);
				textDoseSpotUserID.Text=_userOdPrefDoseSpotDefault.ValueString;
			}
		}

		private bool IsValidLogOffMinutes() {
			if(!(textLogOffAfterMinutes.Text=="") && (!int.TryParse(textLogOffAfterMinutes.Text,out int minutes) || minutes<0)) {
				MsgBox.Show(this,"Invalid 'Automatic logoff time in minutes'.\r\n" +
					"Must be blank, 0, or a positive integer.");
				return false;
			}
			return true;
		}

		private bool SaveLogOffPreferences() {
			bool isCacheInvalid=false;
			if(textLogOffAfterMinutes.Text.IsNullOrEmpty() && !_logOffAfterMinutesInitialValue.IsNullOrEmpty()) {
				UserOdPrefs.Delete(_userOdPrefLogOffAfterMinutes.UserOdPrefNum);
				isCacheInvalid=true;
			}
			else if(textLogOffAfterMinutes.Text!=_logOffAfterMinutesInitialValue) { //Only do this if the value has changed
				if(_userOdPrefLogOffAfterMinutes==null) {
					_userOdPrefLogOffAfterMinutes=new UserOdPref() { Fkey=0, FkeyType=UserOdFkeyType.LogOffTimerOverride, UserNum=UserodCur.UserNum };
				}
				_userOdPrefLogOffAfterMinutes.ValueString=textLogOffAfterMinutes.Text;
				UserOdPrefs.Upsert(_userOdPrefLogOffAfterMinutes);
				isCacheInvalid=true;
				ShowLogOffOverrideOff();
			}
			return isCacheInvalid;
		}

		private void ShowLogOffOverrideOff() {
			if(!PrefC.GetBool(PrefName.SecurityLogOffAllowUserOverride)) {
				MsgBox.Show(this,"User logoff overrides will not take effect until the Global Security setting \"Allow user override for automatic logoff\" is checked");
			}
		}

		///<summary>The user's name for the question and the Audit Trail line of the DoseSpot IDs. An ID can be left of a user who is not among the users any more (an old database).</summary>
		private string GetNameOrUnknown(long userNum) {
			return Userods.GetUser(userNum)?.UserName ?? "(unknown)";
		}

		///<summary>MA-ROUTE-SECURITY: the user with everything of this window, as one save through the OpenPMS API, which writes the Audit Trail and tells the other computers. listClinicNums: the
		///clinics picked in the list. Refused, the window stays open with what was typed. isErxAsked: the question of the DoseSpot IDs was answered with OK.</summary>
		private void SaveRouted(List<long> listClinicNums,bool isRestricted,bool isErxAsked,string startPassword) {
			UserEditRows rowsOld=new UserEditRows { UserGroupNums=_listUserGroupNumsOld,ClinicNums=_listClinicNumsOld,
				IsRestricted=_userodOld.ClinicIsRestricted,LogOffAfterMinutes=ToMinutes(_logOffAfterMinutesInitialValue),DictErxIds=ToErxIds(_listUserOdPrefsDoseSpotOld),
				AlertCategoryNums=_listAlertSubsUserTypesOld.Select(x => x.AlertCategoryNum).Distinct().ToList(),
				AlertClinicNums=_listAlertSubsUserTypesOld.Select(x => x.ClinicNum).Distinct().Where(x => x<=0 || IsClinicShown(x)).ToList() };
			GetAlertSubsNew(out List<long> listAlertCategoryNums,out List<long> listAlertClinicNums,out bool isAlertsChanged);
			UserEditRows rows=new UserEditRows { UserGroupNums=listUserGroup.GetListSelected<UserGroup>().Select(x => x.UserGroupNum).ToList(),ClinicNums=listClinicNums,IsRestricted=isRestricted,
				LogOffAfterMinutes=ToMinutes(textLogOffAfterMinutes.Text),DictErxIds=ToErxIds(_listUserOdPrefsDoseSpotNew),AlertCategoryNums=listAlertCategoryNums,
				AlertClinicNums=listAlertClinicNums,IsAlertsChanged=isAlertsChanged };
			if(!PrefC.HasClinicsEnabled) {//nothing of the clinics is shown, and it stays as it was
				rows.ClinicNums=rowsOld.ClinicNums;
				rows.IsRestricted=rowsOld.IsRestricted;
			}
			string textConfirmed=UserodCur.IsHidden+"|"+string.Join("|",rows.DictErxIds.OrderBy(x => x.Key).Select(x => x.Key+"="+x.Value));
			if(textConfirmed!=_textConfirmed) {
				_listConfirmed.Clear();
				_textConfirmed=textConfirmed;
			}
			if(isErxAsked && !_listConfirmed.Contains(UserEdit.REASON_ERX_IDS)) {
				_listConfirmed.Add(UserEdit.REASON_ERX_IDS);
			}
			PasswordContainer? passwordContainer=startPassword!=null || _passwordTyped!=null ? UserodCur.GetPasswordContainer() : (PasswordContainer?)null;
			OpenPmsDentalBusiness.Api.UserodSaved userodSaved=null;
			if(!SecurityAreaL.TrySave(() => userodSaved=UserEdit.Save(this,UserodCur,_userodOld,rows,rowsOld,passwordContainer,IsClinicShown,_listConfirmed,SecurityAreaL.Confirm))) {
				return;
			}
			if(UserodCur.UserNum==Security.CurUser.UserNum) {
				Security.CurUser=UserodCur.Copy();
				if(_passwordTyped!=null) {
					Security.PasswordTyped=_passwordTyped;
				}
			}
			List<InvalidType> listInvalidTypes=new List<InvalidType> { InvalidType.Security,InvalidType.UserClinics,InvalidType.UserOdPrefs };
			if(_userodOld.ProvNum!=0 && _userodOld.ProvNum!=UserodCur.ProvNum) {
				listInvalidTypes.Add(InvalidType.Providers);//no longer an instructor
			}
			if(userodSaved!=null) {
				DataValid.SetInvalidNoSignal(listInvalidTypes.ToArray());
			}
			if(userodSaved!=null && userodSaved.KeptClinicNums.Count>0) {
				MessageBox.Show(Lan.g(this,"The user keeps these clinics, which are hidden:")+" "+string.Join(", ",userodSaved.KeptClinicNums.Select(x => Clinics.GetAbbr(x)))+"\r\n"
					+Lan.g(this,"To take them away, show them in Clinics first."));
			}
			if(rows.LogOffAfterMinutes!=null && rows.LogOffAfterMinutes!=rowsOld.LogOffAfterMinutes) {
				ShowLogOffOverrideOff();
			}
			if(startPassword!=null) {
				StartPasswordL.Show(UserodCur.UserName,startPassword);
			}
			TellWithoutWindowsAccount();
			DialogResult=DialogResult.OK;
		}

		///<summary>The user is stored and has no way in: where people sign in with Windows accounts only, one without a link has none, not with a badge either (UserLogOn.CheckBadge).</summary>
		private void TellWithoutWindowsAccount() {
			if(!DomainLogin.IsWindowsAccountsOnly || UserodCur.IsHidden || DomainLogin.IsLinked(UserodCur.DomainUser)) {
				return;
			}
			MessageBox.Show(this,Lan.g(this,"This user is saved, but has no Windows account yet and cannot sign in to Open PMS, not with a badge either, until one is linked: click ... beside Domain User in this window."));
		}

		private static int? ToMinutes(string text) {
			return int.TryParse(text,out int minutes) ? minutes : (int?)null;
		}

		///<summary>By clinic, without the blank ones.</summary>
		private static Dictionary<long,string> ToErxIds(List<UserOdPref> listUserOdPrefs) {
			return listUserOdPrefs.FindAll(x => !string.IsNullOrWhiteSpace(x.ValueString)).GroupBy(x => x.ClinicNum).ToDictionary(x => x.Key,x => x.First().ValueString);
		}

		///<summary>The alert subscriptions as the lists have them now: every category picked at every clinic picked. Those of hidden clinics, which the list does not show, stay with their
		///categories, unless every clinic is picked.</summary>
		private List<AlertSub> GetAlertSubsNew(out List<long> listAlertCategoryNums,out List<long> listClinicNums,out bool isChanged) {
			//List of AlertTypes that are selected.
			List<long> listAlertCatagoryNumsUser=new List<long>();
			for(int i=0;i<listAlertSubMulti.SelectedIndices.Count;i++) {
				listAlertCatagoryNumsUser.Add(_listAlertCategories[listAlertSubMulti.SelectedIndices[i]].AlertCategoryNum);
			}
			List<long> listClinicNumsPicked=new List<long>();
			for(int i=0;i<listAlertSubsClinicsMulti.SelectedIndices.Count;i++) {
				if(listAlertSubsClinicsMulti.SelectedIndices[i]==0) {//All
					listClinicNumsPicked.Add(-1);//Add All
					break;
				}
				if(listAlertSubsClinicsMulti.SelectedIndices[i]==1) {//HQ
					listClinicNumsPicked.Add(0);
					continue;
				}
				Clinic clinic=_listClinics[listAlertSubsClinicsMulti.SelectedIndices[i]-2];//Subtract 2 for 'All' and 'HQ'
				listClinicNumsPicked.Add(clinic.ClinicNum);
			}
			List<AlertSub> listAlertSubsNew=_listAlertSubsUserTypesOld.Select(x => x.Copy()).ToList();
			//Remove AlertTypes that have been deselected through either deslecting the type or clinic.
			listAlertSubsNew.RemoveAll(x => !listAlertCatagoryNumsUser.Contains(x.AlertCategoryNum));
			if(PrefC.HasClinicsEnabled) {
				listAlertSubsNew.RemoveAll(x => !listClinicNumsPicked.Contains(x.ClinicNum) && (x.ClinicNum<=0 || IsClinicShown(x.ClinicNum) || listClinicNumsPicked.Contains(-1)));
			}
			for(int i = 0;i<listAlertCatagoryNumsUser.Count;i++) {
				if(!PrefC.HasClinicsEnabled) {
					if(!_listAlertSubsUserTypesOld.Exists(x => x.AlertCategoryNum==listAlertCatagoryNumsUser[i])) {//Was not subscribed to type.
						listAlertSubsNew.Add(new AlertSub(UserodCur.UserNum,0,listAlertCatagoryNumsUser[i]));
					}
					continue;
				}
				//Clinics enabled.
				for(int j = 0;j<listClinicNumsPicked.Count;j++) {
					if(!_listAlertSubsUserTypesOld.Exists(x => x.ClinicNum==listClinicNumsPicked[j] && x.AlertCategoryNum==listAlertCatagoryNumsUser[i])) {//Was not subscribed to type.
						listAlertSubsNew.Add(new AlertSub(UserodCur.UserNum,listClinicNumsPicked[j],listAlertCatagoryNumsUser[i]));
						continue;
					}
				}
			}
			listAlertCategoryNums=listAlertCatagoryNumsUser;
			listClinicNums=listClinicNumsPicked;
			isChanged=listAlertSubsNew.Count!=_listAlertSubsUserTypesOld.Count || listAlertSubsNew.Exists(x => x.AlertSubNum==0);
			return listAlertSubsNew;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textUserName.Text==""){
				MsgBox.Show(this,"Please enter a username.");
				return;
			}
			if(IsNew && textUserName.Text!=textUserName.Text.TrimEnd()) {
				MsgBox.Show(this,"User Name cannot end with white space.");
				return;
			}

			if(PrefC.HasClinicsEnabled && listClinic.SelectedIndex==-1) {
				MsgBox.Show(this,"This user does not have a User Default Clinic set.  Please choose one to continue.");
				return;
			}
			if(listUserGroup.SelectedIndices.Count == 0) {
				MsgBox.Show(this,"Users must have at least one user group associated. Please select a user group to continue.");
				return;
			}
			if(_isFromAddUser && !Security.IsAuthorized(EnumPermType.SecurityAdmin,true)) {
				if(listUserGroup.SelectedIndices.Count!=1
					|| !listUserGroup.GetListSelected<UserGroup>().Select(x => x.UserGroupNum).Contains(PrefC.GetLong(PrefName.DefaultUserGroup))) 
				{
					MsgBox.Show(this,"This user must be assigned to the default user group.");
					for(int i=0;i<listUserGroup.Items.Count;i++) {
						if(((UserGroup)listUserGroup.Items.GetObjectAt(i)).UserGroupNum==PrefC.GetLong(PrefName.DefaultUserGroup)) {
							listUserGroup.SetSelected(i);
						}
						else {
							listUserGroup.SetSelected(i,false);
						}
					}
					return;
				}
				if(UserGroups.GetRefusalAddUser()!="") {//also when the group got it while this window was open
					MessageBox.Show(UserGroups.GetRefusalAddUser());
					return;
				}
			}
			if(!_isStartPassword && UserLogOn.GetRefusalOfPassword(_passwordTyped,textUserName.Text)!="") {
				MessageBox.Show(UserLogOn.GetRefusalOfPassword(_passwordTyped,textUserName.Text));
				return;
			}
			if(!IsValidLogOffMinutes()) {
				return;
			}
			List<UserClinic> listUserClinics=new List<UserClinic>();
			List<long> listClinicNumsPicked=new List<long>();
			bool isStillRestricted=_userodOld.ClinicIsRestricted;//with clinics turned off nothing of this is shown, and it stays as it was
			if(PrefC.HasClinicsEnabled) {//Check to see if users have restricted clinics set.
				for(int i=0;i<listClinicMulti.SelectedIndices.Count;i++) {
					listUserClinics.Add(new UserClinic(_listClinicsToGive[listClinicMulti.SelectedIndices[i]].ClinicNum,UserodCur.UserNum));
				}
				listClinicNumsPicked=listUserClinics.Select(x => x.ClinicNum).ToList();
				bool isForAll=listClinic.SelectedIndex==0;
				List<UserClinic> listUserClinicsOld=UserClinics.GetForUser(UserodCur.UserNum);
				if(_userodOld.ClinicIsRestricted && !isForAll) {
					//The user's clinics that are hidden now are not in the list. They stay the user's.
					listUserClinics.AddRange(listUserClinicsOld.FindAll(x => !_listClinics.Exists(y => y.ClinicNum==x.ClinicNum)).Select(x => new UserClinic(x.ClinicNum,UserodCur.UserNum)));
				}
				isStillRestricted=listUserClinics.Count>0;
				if(!isStillRestricted && _userodOld.ClinicIsRestricted && !isForAll) {
					if(listUserClinicsOld.Count==0 || _isFromCentralUserEdit) {
						isStillRestricted=true;//restricted without a clinic, before and now: nobody chose that this user sees every clinic
					}
					else if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"This user was restricted to clinics. With no clinic chosen the user sees every clinic. Continue?")) {
						return;
					}
				}
				//If they set the user up with a default clinic and it's not in the restricted list, return.
				if(listUserClinics.Count>0 && (listClinic.SelectedIndex==0 || !listUserClinics.Exists(x => x.ClinicNum==_listClinicsToGive[listClinic.SelectedIndex-1].ClinicNum))) {
					MsgBox.Show(this,"User cannot have a default clinic that they are not restricted to.");
					return;
				}
			}
			if(PrefC.HasClinicsEnabled) {
				UserodCur.ClinicNum=listClinic.SelectedIndex==0 ? 0 : _listClinicsToGive[listClinic.SelectedIndex-1].ClinicNum;
			}
			UserodCur.ClinicIsRestricted=isStillRestricted;
			UserodCur.IsHidden=checkIsHidden.Checked;
			UserodCur.IsPasswordResetRequired=checkRequireReset.Checked;
			UserodCur.UserName=textUserName.Text;
			if(listEmployee.SelectedIndex==0){
				UserodCur.EmployeeNum=0;
			}
			else{
				UserodCur.EmployeeNum=_listEmployees[listEmployee.SelectedIndex-1].EmployeeNum;
			}
			if(listProv.SelectedIndex==0) {
				UserodCur.ProvNum=0;
			}
			else {
				UserodCur.ProvNum=_listProviders[listProv.SelectedIndex-1].ProvNum;
			}
			bool isShownAgain=_userodOld.IsHidden && !UserodCur.IsHidden;//somebody else can have got the number meanwhile
			string refusalBadge=textBadgeId.Text==(UserEdit.IsBadgeKnown(_userodOld) ? _userodOld.BadgeId??"" : "") && !isShownAgain ? "" : UserRules.GetRefusalOfBadge(UserodCur,textBadgeId.Text);
			if(refusalBadge!="") {
				MessageBox.Show(refusalBadge);
				return;
			}
			UserodCur.BadgeId=textBadgeId.Text;
			//Asked before anything is saved, so that Cancel leaves everything as it was.
			//This list is filled on load with all of the prefs for the current user and contains any changes made in FormUserPrefAdditional. The IDs are stored without blanks around them.
			_userOdPrefDoseSpotDefault.ValueString=textDoseSpotUserID.Text;
			_listUserOdPrefsDoseSpotNew.ForEach(x => x.ValueString=DoseSpot.TrimUserId(x.ValueString));
			List<UserOdPref> listUserOdPrefsSameID=null;
			if(!SecurityAreaL.TrySave(() => listUserOdPrefsSameID=DoseSpot.GetUserIdsOfOthers(UserodCur.UserNum,_listUserOdPrefsDoseSpotNew.Select(x => x.ValueString)))) {
				return;//not known whether somebody else has one of them
			}
			string refusalNewUser=_isFromAddUser ? UserRules.GetRefusalOfNewUser(UserodCur.ProvNum,listUserOdPrefsSameID.Count>0,isStillRestricted,listClinicNumsPicked) : "";
			if(refusalNewUser!="") {
				MessageBox.Show(refusalNewUser);
				return;
			}
			if(listUserOdPrefsSameID.Count>0) {
				List<long> listUserNums=listUserOdPrefsSameID.Select(x => x.UserNum).Distinct().ToList();
				string message=$@"Duplicate DoseSpot ID(s) found on multiple users.
DoseSpot ID(s):
{string.Join(", ",listUserOdPrefsSameID.Select(x => DoseSpot.TrimUserId(x.ValueString)).Distinct())}
Affected users:
{string.Join(", ",listUserNums.Select(x => GetNameOrUnknown(x)))}
Click OK to remove the DoseSpot ID(s) from all other users. Only the current user, {UserodCur.UserName}, will have the listed ID(s). Click Cancel to manually remove the listed ID(s) from the current user before continuing.";
				if(!MsgBox.Show(MsgBoxButtons.OKCancel,message,"Duplicate DoseSpot IDs found")) {
					return;
				}
			}
			if(DomainLogin.IsWindowsAccountsOnly && !IsNew && !_isFromCentralUserEdit && !_userodOld.IsHidden && DomainLogin.IsLinked(_userodOld.DomainUser) && UserRules.IsAdmin(_userodOld)
				&& (UserodCur.IsHidden || !DomainLogin.IsLinked(UserodCur.DomainUser)
					|| !listUserGroup.GetListSelected<UserGroup>().Exists(x => GroupPermissions.HasPermission(x.UserGroupNum,EnumPermType.SecurityAdmin,0))))
			{
				bool isLastAdmin=false;
				if(!SecurityAreaL.TrySave(() => isLastAdmin=WindowsAccountList.IsLastAdminNow(UserodCur.UserNum)) || (isLastAdmin && !RiskyStepL.ConfirmLastAdmin())) {
					return;
				}
			}
			string startPassword=null;
			bool isWithoutPassword=DomainLogin.IsWindowsAccountsOnly && SecurityCalls.IsOnForPasswords();//the API is told of none
			if(!isWithoutPassword && (_isStartPassword || (IsNew && _passwordTyped==null))) {
				if(_startPassword==null) {
					_startPassword=StartPasswords.Create();
					_passwordContainerStart=StartPasswords.GetContainer(_startPassword);
				}
				startPassword=_startPassword;
				StartPasswords.GiveTo(UserodCur,_passwordContainerStart);//must be changed at the first log on, whatever the box says
			}
			if(SecurityCalls.IsOnForPasswords()) {
				SaveRouted(listClinicNumsPicked,isStillRestricted,isErxAsked:listUserOdPrefsSameID.Count>0,startPassword);
				return;
			}
			using IDisposable keptDirect=SecurityCalls.IsOn() ? SecurityCalls.KeepDirect(SecurityDirect.EClinicalWorks) : null;
			if(IsNew) {
				try {
					Userods.Insert(UserodCur,listUserGroup.GetListSelected<UserGroup>().Select(x => x.UserGroupNum).ToList());
				}
				catch (Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
				for(int i = 0;i<_listUserOdPrefsDoseSpotNew.Count;i++) {
					//Set the userodprefs to the new user's UserNum that was just retreived from the database.
					_listUserOdPrefsDoseSpotNew[i].UserNum=UserodCur.UserNum;
				}
				for(int i = 0;i<listUserClinics.Count;i++) {
					//Set the user clinic's UserNum to the one we just inserted.
					listUserClinics[i].UserNum=UserodCur.UserNum;
				}
				SecurityLogs.MakeLogEntry(EnumPermType.AddNewUser,0,"New user '"+UserodCur.UserName+"' added");
				AccessLog.WindowsAccountChanged(UserodCur.UserNum,UserodCur.DomainUser,"");
			}
			else{
				List<UserGroup> listUserGroupsNew=listUserGroup.GetListSelected<UserGroup>();
				List<UserGroup> listUserGroupsOld=UserodCur.GetGroups();
				try {
					Userods.UpdateChanged(UserodCur,_userodOld,listUserGroupsNew.Select(x => x.UserGroupNum).ToList());
				}
				catch (Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
				//if this is the current user, update the user, credentials, etc.
				if(UserodCur.UserNum==Security.CurUser.UserNum) {
					Security.CurUser=UserodCur.Copy();
					if(_passwordTyped!=null) {
						Security.PasswordTyped=_passwordTyped; //update the password typed for middle tier refresh
					}
				}
				if(_userodOld.ProvNum!=0 && _userodOld.ProvNum!=UserodCur.ProvNum) {
					Providers.ClearIsInstructor(_userodOld.ProvNum);//If there are more than 1 users associated to this provider, they will no longer be an instructor.
					DataValid.SetInvalid(InvalidType.Providers);
				}
				if(UserodCur.IsHidden!=_userodOld.IsHidden) {
					AccessLog.UserHiddenOrShown(UserodCur.UserName,UserodCur.IsHidden);
				}
				AccessLog.WindowsAccountChanged(UserodCur.UserNum,UserodCur.DomainUser,_userodOld.DomainUser);
				if(_passwordTyped!=null || startPassword!=null) {
					AccessLog.PasswordChanged(UserodCur.UserName);
				}
				//Log changes to the User's UserGroups.
				Func<List<UserGroup>,List<UserGroup>,List<UserGroup>> funcGetMissing=(listUserGroups1,listUserGroups2) => {
					List<UserGroup> listUserGroupsRet=new List<UserGroup>();
					for(int i = 0;i<listUserGroups1.Count;i++) {
						if(listUserGroups2.Exists(x => x.UserGroupNum==listUserGroups1[i].UserGroupNum)) {
							continue;
						}
						listUserGroupsRet.Add(listUserGroups1[i]);
					}
					return listUserGroupsRet;
				};
				List<UserGroup> listUserGroupsRemoved=funcGetMissing(listUserGroupsOld,listUserGroupsNew);
				List<UserGroup> listUserGroupsAdded=funcGetMissing(listUserGroupsNew,listUserGroupsOld);
				if(listUserGroupsRemoved.Count>0) {//Only log if there are items in the list
					SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"User "+UserodCur.UserName+
						" removed from User group(s): "+string.Join(", ",listUserGroupsRemoved.Select(x => x.Description).ToArray())+" by: "+Security.CurUser.UserName);
				}
				if(listUserGroupsAdded.Count>0) {//Only log if there are items in the list.
					SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"User "+UserodCur.UserName+
						" added to User group(s): "+string.Join(", ",listUserGroupsAdded.Select(x => x.Description).ToArray())+" by: "+Security.CurUser.UserName);
				}
			}
			if(PrefC.HasClinicsEnabled && UserClinics.Sync(listUserClinics,UserodCur.UserNum)) {//Either syncs new list, or clears old list if no longer restricted.
				DataValid.SetInvalid(InvalidType.UserClinics);
			}
			HashSet<long> hashSetUserNumsSettings=new HashSet<long>();//whose settings change here
			if(listUserOdPrefsSameID.Count>0) {//OK was clicked above
				//Clear the IDs from other users
				hashSetUserNumsSettings.UnionWith(listUserOdPrefsSameID.Select(x => x.UserNum));
				List<UserOdPref> listOtherUsersCleared=listUserOdPrefsSameID.Select(x => x.Clone()).ToList();
				listOtherUsersCleared.ForEach(x => x.ValueString="");
				UserOdPrefs.Sync(listOtherUsersCleared,listUserOdPrefsSameID);
				string logText="";
				for(int i=0;i<listUserOdPrefsSameID.Count;i++) {
					logText+=$"DoseSpot ID {DoseSpot.TrimUserId(listUserOdPrefsSameID[i].ValueString)} removed from user {GetNameOrUnknown(listUserOdPrefsSameID[i].UserNum)}\r\n";
				}
				SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,logText+$"The DoseSpot ID(s) have been added to {UserodCur.UserName}.");
			}
			//DoseSpot User ID Insert/Update/Delete
			//Only IDs are stored. The sync below deletes the row of one that was cleared; the user's IDs for other clinics stay.
			_listUserOdPrefsDoseSpotNew.RemoveAll(x => string.IsNullOrWhiteSpace(x.ValueString));
			DataValid.SetInvalid(InvalidType.Security);
			List<AlertSub> _listAlertSubsUserTypesNew=GetAlertSubsNew(out List<long> listAlertCatagoryNumsUser,out List<long> listClinicNums,out bool isAlertsChanged);
			bool isSettingsChanged=SaveLogOffPreferences();
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS: after the user's own rows, and only when they change
				if(isAlertsChanged) {
					SetupListsL.TrySave(() => AlertSaves.ReplaceSubs(UserodCur.UserNum,listAlertCatagoryNumsUser,AlertSaves.AddHiddenClinics(listClinicNums,_listAlertSubsUserTypesNew,IsClinicShown),
						_listAlertSubsUserTypesOld.Select(x => x.AlertSubNum).ToList()));//refused: said, and the rest of the user is saved
				}
			}
			else {
				AlertSubs.Sync(_listAlertSubsUserTypesNew,_listAlertSubsUserTypesOld);
			}
			try {
				isSettingsChanged|=UserOdPrefs.Sync(_listUserOdPrefsDoseSpotNew,_listUserOdPrefsDoseSpotOld);
			}
			catch(ApplicationException ex) {//somebody else got the ID since it was looked for above: the user is stored without it
				MessageBox.Show(ex.Message);
			}
			if(isSettingsChanged) {
				hashSetUserNumsSettings.Add(UserodCur.UserNum);
			}
			if(hashSetUserNumsSettings.Count>0) {
				DataValid.SetInvalidNoSignal(InvalidType.UserOdPrefs);
				foreach(long userNum in hashSetUserNumsSettings) {
					Signalods.SetInvalid(InvalidType.UserOdPrefs,KeyType.UserOd,userNum);//a computer reads them again when they are of its user, not of the administrator at this window
				}
			}
			if(startPassword!=null) {
				StartPasswordL.Show(UserodCur.UserName,startPassword);
			}
			TellWithoutWindowsAccount();
			DialogResult=DialogResult.OK;
		}

	}
}