using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.DirectoryServices;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	public partial class FormGlobalSecurity:FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		///<summary>The ObjectGuid for the domain path entered.</summary>
		private string _domainObjectGuid;
		///<summary>The box as the window opened. The reminder's date is written only when the box is changed.</summary>
		private bool _isBackupReminderDisabledOld;
		private bool _isDomainPathOffered;

		public FormGlobalSecurity() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormGlobalSecurity_Load(object sender,EventArgs e) {
			textLogOffAfterMinutes.Text=PrefC.GetInt(PrefName.SecurityLogOffAfterMinutes).ToString();
			checkAllowLogoffOverride.Checked=PrefC.GetBool(PrefName.SecurityLogOffAllowUserOverride);
			checkPasswordsMustBeStrong.Checked=PrefC.GetBool(PrefName.PasswordsMustBeStrong);
			checkPasswordsStrongIncludeSpecial.Checked=PrefC.GetBool(PrefName.PasswordsStrongIncludeSpecial);
			checkPasswordForceWeakToStrong.Checked=PrefC.GetBool(PrefName.PasswordsWeakChangeToStrong);
			checkTimecardSecurityEnabled.Checked=PrefC.GetBool(PrefName.TimecardSecurityEnabled);
			checkCannotEditPastPayPeriods.Checked=PrefC.GetBool(PrefName.TimecardUsersCantEditPastPayPeriods);
			checkCannotEditOwn.Checked=PrefC.GetBool(PrefName.TimecardUsersDontEditOwnCard);
			checkCannotEditOwn.Enabled=checkTimecardSecurityEnabled.Checked;
			checkCannotEditPastPayPeriods.Enabled=checkTimecardSecurityEnabled.Checked;
			checkDomainLoginEnabled.Checked=DomainLogin.IsSwitchedOn();//with Windows accounts only Save stores it so, for the service asks the stored switch
			textDomainLoginPath.ReadOnly=!checkDomainLoginEnabled.Checked;
			textDomainLoginPath.Text=PrefC.GetString(PrefName.DomainLoginPath);
			checkDomainLoginForSigBoxes.Checked=DomainLogin.IsForSigBoxesSettingOn();//ODOPTS: Open Dental's DomainLoginForSigBoxes, on when missing
			checkLogOffWindows.Checked=PrefC.GetBool(PrefName.SecurityLogOffWithWindows);
			checkUserNameManualEntry.Checked=PrefC.GetBool(PrefName.UserNameManualEntry);
			checkBadgeLogIn.Checked=PrefC.GetBool(PrefName.SecurityBadgesRequirePassword);
			checkMaintainPatient.Checked=PrefC.GetBool(PrefName.PatientMaintainedOnUserChange);
			checkAuditPatientSelected.Checked=PatientSelectedAudit.IsEnabled();
			if(!PrefC.HasClinicsEnabled) {
				//This pref only matters when clinics are turned on. When clinics are off it behaves the same as if the pref were on. 
				checkMaintainPatient.Visible=false;
			}
			if(PrefC.GetDate(PrefName.BackupReminderLastDateRun).ToShortDateString()==DateTime.MaxValue.AddMonths(-1).ToShortDateString()) {
				checkDisableBackupReminder.Checked=true;
			}
			_isBackupReminderDisabledOld=checkDisableBackupReminder.Checked;
			if(PrefC.GetInt(PrefName.SecurityLockDays)>0) {
				textDaysLock.Text=PrefC.GetInt(PrefName.SecurityLockDays).ToString();
			}
			if(PrefC.GetDate(PrefName.SecurityLockDate).Year>1880) {
				textDateLock.Text=PrefC.GetDate(PrefName.SecurityLockDate).ToShortDateString();
			}
			if(PrefC.GetBool(PrefName.CentralManagerSecurityLock)) {
				butChange.Enabled=false;
				labelGlobalDateLockDisabled.Visible=true;
			}
			List<UserGroup> listGroupsNotAdmin=UserGroups.GetList().FindAll(x => !GroupPermissions.HasPermission(x.UserGroupNum,EnumPermType.SecurityAdmin,0));
			for(int i=0;i<listGroupsNotAdmin.Count;i++){
				comboGroups.Items.Add(listGroupsNotAdmin[i].Description,listGroupsNotAdmin[i]);
				if(PrefC.GetLong(PrefName.DefaultUserGroup)==listGroupsNotAdmin[i].UserGroupNum) {
					comboGroups.SelectedIndex=i;
				}
			}
			if(DomainLogin.IsWindowsAccountsOnly) {
				HidePasswordRules();
			}
		}

		///<summary>With Windows accounts only (docs/specs/api-reads.md, 8.6) the rules for passwords are the domain's, and domain login is always on: of its box the path stays. What stands below moves up. The rules
		///stay stored as they are.</summary>
		private void HidePasswordRules() {
			foreach(Control control in new Control[] { checkPasswordsMustBeStrong,checkPasswordsStrongIncludeSpecial,checkPasswordForceWeakToStrong,checkDomainLoginEnabled,checkDomainLoginForSigBoxes }) {
				control.Visible=false;
			}
			int margin=groupBox1.Height-checkDomainLoginForSigBoxes.Bottom;
			LayoutManager.MoveLocation(labelDomainPath,new Point(labelDomainPath.Left,checkDomainLoginEnabled.Top));
			LayoutManager.MoveLocation(textDomainLoginPath,new Point(textDomainLoginPath.Left,checkDomainLoginEnabled.Top));
			int heightGroup=textDomainLoginPath.Bottom+margin;
			int pixelsUpGroup=groupBox1.Height-heightGroup;
			int topGroup=groupBox1.Top;
			int pixelsUp=checkUserNameManualEntry.Top-checkPasswordsMustBeStrong.Top;
			LayoutManager.MoveHeight(groupBox1,heightGroup);
			foreach(Control control in new Control[] { checkUserNameManualEntry,checkBadgeLogIn,checkMaintainPatient,comboGroups,labelPermission,textLogOffAfterMinutes,label3,checkAllowLogoffOverride,
				groupBox1,groupBox2,checkAuditPatientSelected })
			{
				LayoutManager.MoveLocation(control,new Point(control.Left,control.Top-pixelsUp-(control.Top>topGroup ? pixelsUpGroup : 0)));
			}
			textDomainLoginPath.Enter+=textDomainLoginPath_Enter;
		}

		///<summary>In place of the click on the switch: this computer's own domain is offered once while there is no path.</summary>
		private void textDomainLoginPath_Enter(object sender,EventArgs e) {
			if(_isDomainPathOffered || !string.IsNullOrWhiteSpace(textDomainLoginPath.Text)) {
				return;
			}
			_isDomainPathOffered=true;
			OfferDomainPath();
		}

		private void checkTimecardSecurityEnabled_Click(object sender,EventArgs e) {
			if(!checkTimecardSecurityEnabled.Checked) {
				checkCannotEditOwn.Checked=false;
				checkCannotEditPastPayPeriods.Checked=false;
			}
			checkCannotEditOwn.Enabled=checkTimecardSecurityEnabled.Checked;//can't edit timecards at all
			checkCannotEditPastPayPeriods.Enabled=checkTimecardSecurityEnabled.Checked;//can only edit own timecard for current pay period
		}

		private void checkCanEditOwnCur_Click(object sender,EventArgs e) {
			if(checkCannotEditPastPayPeriods.Checked) {//one or other can be checked but not both, both can be unchecked
				checkCannotEditOwn.Checked=false;
			}
		}

		private void checkCannotEditOwn_Click(object sender,EventArgs e) {
			if(checkCannotEditOwn.Checked) {//one or other can be checked but not both, both can be unchecked
				checkCannotEditPastPayPeriods.Checked=false;
			}
		}

		private void checkDomainLoginEnabled_CheckedChanged(object sender,EventArgs e) {
			textDomainLoginPath.ReadOnly=!checkDomainLoginEnabled.Checked;
		}

		private void checkDomainLoginEnabled_MouseUp(object sender,MouseEventArgs e) {
			if(!checkDomainLoginEnabled.Checked || !string.IsNullOrWhiteSpace(textDomainLoginPath.Text)) {
				return;
			}
			OfferDomainPath();
		}

		private void OfferDomainPath() {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Would you like to use your current domain as the domain login path?")) {
				return;
			}
			string ldapPath="";
			string domainObjectGuid="";
			string problem="";
			Cursor=Cursors.WaitCursor;
			try {
				IDomainDirectory domainDirectory=DomainLogin.GetDirectory();
				string defaultNamingContext=domainDirectory.GetDefaultNamingContext();
				if(!string.IsNullOrWhiteSpace(defaultNamingContext)) {
					ldapPath="LDAP://"+defaultNamingContext;
					domainObjectGuid=domainDirectory.GetDomainObjectGuid(ldapPath);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//as DomainLogin.CheckPath: Windows throws many kinds on a computer without a domain, or when its server is away
				problem=ex.Message;
			}
			Cursor=Cursors.Default;
			if(string.IsNullOrWhiteSpace(domainObjectGuid)) {
				MessageBox.Show((Lan.g(this,"Unable to bind to the current domain.")+"\r\n\r\n"+problem).Trim());
				return;
			}
			textDomainLoginPath.Text=ldapPath;
			_domainObjectGuid=domainObjectGuid;
		}

		///<summary>Validation for the domain login path provided. 
		///Accepted formats are those listed here: https://msdn.microsoft.com/en-us/library/aa746384(v=vs.85).aspx, excluding plain "LDAP:"
		///Does not check if there are users on the domain object, only that the domain object exists and can be searched.</summary>
		private void textDomainLoginPath_Leave(object sender,EventArgs e) {
			if(!checkDomainLoginEnabled.Checked) {
				return;
			}
			if(string.IsNullOrWhiteSpace(textDomainLoginPath.Text)) {
				MsgBox.Show(this,"Warning. Domain Login is enabled, but no path has been entered. If you do not provide a domain path,"
					+"you will not be able to assign domain logins to users.");
				_domainObjectGuid="";
			}
			else {
				DirectoryEntry directoryEntryTest=directoryEntryTest = new DirectoryEntry(textDomainLoginPath.Text);
				DirectorySearcher directorySearcher = new DirectorySearcher(directoryEntryTest);
				try {
					SearchResultCollection searchResultsCollectionTestResults = directorySearcher.FindAll(); //Just do a generic search to verify the object might have users on it
				}
				catch(Exception ex) {
					FriendlyException.Show(Lan.g(this,"An error occurred while attempting to access the provided Domain Login Path."),ex);
					return;
				}
				_domainObjectGuid=directoryEntryTest.Guid.ToString();
			}
		}

		private void checkPasswordsMustBeStrong_Click(object sender,EventArgs e) {
			if(checkPasswordsMustBeStrong.Checked) {//ensuring box is unchecked
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Warning.  If this box is unchecked, the strong password flag on all users will be reset.  "
				+"If strong passwords are again turned on later, then each user will have to edit their password in order to cause the strong password flag to be set again.")) 
			{
				checkPasswordsMustBeStrong.Checked=true;//recheck it.
				return;
			}
		}

		private void checkDisableBackupReminder_Click(object sender,EventArgs e) {
			//The window opens with Security Admin only. Turning the reminder on again needs no warning.
			if(checkDisableBackupReminder.Checked && !RiskyStepL.ConfirmWarning("The program then no longer reminds anyone each month to make a backup, on any computer. Without a backup, everything since the last one is lost when the "
				+"server fails.\r\n\r\nTurn the reminder off?"))
			{
				checkDisableBackupReminder.Checked=false;
			}
		}

		private void butChange_Click(object sender,EventArgs e) {
			using FormSecurityLock formSecurityLock = new FormSecurityLock();
			formSecurityLock.ShowDialog();//prefs are set invalid within that form if needed.
			if(PrefC.GetInt(PrefName.SecurityLockDays)>0) {
				textDaysLock.Text=PrefC.GetInt(PrefName.SecurityLockDays).ToString();
			}
			else {
				textDaysLock.Text="";
			}
			if(PrefC.GetDate(PrefName.SecurityLockDate).Year>1880) {
				textDateLock.Text=PrefC.GetDate(PrefName.SecurityLockDate).ToShortDateString();
			}
			else {
				textDateLock.Text="";
			}
		}

		///<summary>With Windows accounts only a wrong path keeps everybody out, administrators too, from the next sign-in on. False when the path is not to be saved, which was said. domainObjectGuid: to
		///store with it, null for none.</summary>
		private bool IsDomainPathAllowed(out string domainObjectGuid) {
			textDomainLoginPath.Text=textDomainLoginPath.Text.Trim();
			Cursor=Cursors.WaitCursor;
			DomainPathCheck domainPathCheck=DomainLogin.CheckPath(textDomainLoginPath.Text);
			Cursor=Cursors.Default;
			domainObjectGuid=domainPathCheck.DomainObjectGuid;
			if(domainPathCheck.Refusal!="") {
				MessageBox.Show(domainPathCheck.Refusal);
				return false;
			}
			if(!domainPathCheck.IsOtherDomain) {
				return true;
			}
			bool hasAdmin=false;
			string domainObjectGuidNew=domainObjectGuid;
			if(!SecurityAreaL.TrySave(() => hasAdmin=WindowsAccountList.HasAdminOfDomain(domainObjectGuidNew))) {
				return false;
			}
			if(hasAdmin) {
				return RiskyStepL.ConfirmWarning("This path leads to another domain than before, or to a part of it. Users who are linked to an account of the domain before can't sign in until they are "
					+"linked again, in Security, Windows Accounts.\r\n\r\nSave this path?");
			}
			return RiskyStepL.ConfirmWarning("This path leads to another domain than before, or to a part of it, and no administrator is linked to a Windows account of it. Once you log off, nobody can sign in "
				+"to Open PMS any more, on any computer, and only the practice's server can let people in again.\r\n\r\nSave it only if the practice has moved to that domain. Then stay signed in: right after "
				+"saving, open Security, Windows Accounts, and link at least one administrator to an account of the new domain. Log off only after that.\r\n\r\nSave this path?");
		}

		private void butSave_Click(object sender,EventArgs e) {
			int logOffMinutes;
			bool isLogOffMinutesParseValid = Int32.TryParse(textLogOffAfterMinutes.Text, out logOffMinutes);
			if(!isLogOffMinutesParseValid) {
				MsgBox.Show(this,"Please enter a numeric minute value.");
				return;
			}
			if(logOffMinutes<0) {//Automatic log off must be a positive numerical value.
				MsgBox.Show(this,"Log off after minutes is invalid.");
				return;
			}
			string domainObjectGuid=_domainObjectGuid;
			if(DomainLogin.IsWindowsAccountsOnly && !IsDomainPathAllowed(out domainObjectGuid)) {
				return;
			}
			DataValid.SetInvalid(InvalidType.Security);
			bool doInvalidatePrefs=false;
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request
				//BUGS-ACCESS: each change is logged with the old and the new value (SecuritySettings).
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.TimecardSecurityEnabled,checkTimecardSecurityEnabled.Checked,"Time card security enabled");
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.TimecardUsersCantEditPastPayPeriods,checkCannotEditPastPayPeriods.Checked,
					"Users cannot edit their own time card except current pay period");
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.TimecardUsersDontEditOwnCard,checkCannotEditOwn.Checked,"Users cannot edit their own time card");
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.SecurityLogOffWithWindows,checkLogOffWindows.Checked,"Log off user on Windows lock");
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.UserNameManualEntry,checkUserNameManualEntry.Checked,SecuritySettings.LABEL_MANUAL_ENTRY);
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.SecurityBadgesRequirePassword,checkBadgeLogIn.Checked,"When logging in with a badge, require a password");
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.PasswordsStrongIncludeSpecial,checkPasswordsStrongIncludeSpecial.Checked,SecuritySettings.LABEL_STRONG_SPECIAL);
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.PasswordsWeakChangeToStrong,checkPasswordForceWeakToStrong.Checked,SecuritySettings.LABEL_WEAK_TO_STRONG);
				doInvalidatePrefs |=SecuritySettings.UpdateInt(PrefName.SecurityLogOffAfterMinutes,logOffMinutes,SecuritySettings.LABEL_LOG_OFF_MINUTES);
				doInvalidatePrefs |=SecuritySettings.UpdateString(PrefName.DomainLoginPath,textDomainLoginPath.Text,"Domain Path");
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.DomainLoginEnabled,checkDomainLoginEnabled.Checked,"Domain Login Enabled");
				doInvalidatePrefs |=(domainObjectGuid!=null && Prefs.UpdateString(PrefName.DomainObjectGuid,domainObjectGuid));
				bool isForSigBoxesOld=DomainLogin.IsForSigBoxesSettingOn();
				if(DomainLogin.SetForSigBoxesSetting(checkDomainLoginForSigBoxes.Checked)) {//ODOPTS
					doInvalidatePrefs=true;
					OdOptions.LogChange(EnumPermType.SecurityAdmin,"Offer domain login in signature boxes' Change User",DomainLogin.PREF_FOR_SIG_BOXES,
						OdOptions.GetOnOff(isForSigBoxesOld),OdOptions.GetOnOff(checkDomainLoginForSigBoxes.Checked));
				}
				if(comboGroups.SelectedIndex==-1) {
					doInvalidatePrefs |=SecuritySettings.UpdateUserGroup(PrefName.DefaultUserGroup,0,"Default User Group");
				}
				else {
					doInvalidatePrefs |=SecuritySettings.UpdateUserGroup(PrefName.DefaultUserGroup,comboGroups.GetSelected<UserGroup>().UserGroupNum,"Default User Group");
				}
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.SecurityLogOffAllowUserOverride,checkAllowLogoffOverride.Checked,"Allow user override for automatic logoff");
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.PatientMaintainedOnUserChange,checkMaintainPatient.Checked,"Maintain selected patient when changing users");
				//The program's setting: ForkSettings.Save writes the security-log entry and the preference signal.
				PatientSelectedAudit.SetEnabled(checkAuditPatientSelected.Checked);
				//Unchecked, it also resets the users' strong password flags.
				doInvalidatePrefs |=SecuritySettings.UpdateBool(PrefName.PasswordsMustBeStrong,checkPasswordsMustBeStrong.Checked,SecuritySettings.LABEL_MUST_BE_STRONG);
				if(checkDisableBackupReminder.Checked!=_isBackupReminderDisabledOld) {//otherwise every save here would put off the monthly reminder
					DateTime dateTimeReminder=DateTime.Today;
					if(checkDisableBackupReminder.Checked) {
						dateTimeReminder=DateTime.MaxValue.AddMonths(-1); //if MaxValue, gives error on startup.
					}
					doInvalidatePrefs|=Prefs.UpdateDateT(PrefName.BackupReminderLastDateRun,dateTimeReminder);
					OdOptions.LogChange(EnumPermType.SecurityAdmin,"Disable monthly backup reminder",PrefName.BackupReminderLastDateRun.ToString(),
						OdOptions.GetOnOff(_isBackupReminderDisabledOld),OdOptions.GetOnOff(checkDisableBackupReminder.Checked));
				}
			})) {
				return;
			}
			if(doInvalidatePrefs) {
				DataValid.SetInvalid(InvalidType.Prefs);
			}
			DialogResult=DialogResult.OK;
		}
		
	}
}