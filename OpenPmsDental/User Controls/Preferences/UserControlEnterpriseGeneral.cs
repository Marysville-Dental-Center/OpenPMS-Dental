using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlEnterpriseGeneral:UserControl,IPrefsPage {

		#region Fields - Private
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlEnterpriseGeneral() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
			checkPasswordsMustBeStrong.Click+=checkPasswordsMustBeStrong_Click;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void checkExactMatchPhoneNum_CheckedChanged(object sender,EventArgs e) {
			textEnterpriseExactMatchPhoneNumDigits.Enabled=checkEnterpriseExactMatchPhone.Checked;
		}

		private void checkPasswordsMustBeStrong_Click(object sender,EventArgs e) {
			if(checkPasswordsMustBeStrong.Checked) {
				return;
			}
			//The same question as in FormGlobalSecurity.
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Warning.  If this box is unchecked, the strong password flag on all users will be reset.  "
				+"If strong passwords are again turned on later, then each user will have to edit their password in order to cause the strong password flag to be set again."))
			{
				checkPasswordsMustBeStrong.Checked=true;
			}
		}

		///<summary>Empty when there is none, as in Global Security.</summary>
		private void ShowSecurityLock() {
			int daysLock=PrefC.GetInt(PrefName.SecurityLockDays);
			DateTime dateLock=PrefC.GetDate(PrefName.SecurityLockDate);
			textSecurityLockDays.Text=daysLock>0 ? daysLock.ToString() : "";
			textSecurityLockDate.Text=dateLock.Year>1880 ? dateLock.ToShortDateString() : "";
		}

		private void butChange_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {//as for FormGlobalSecurity, the other way to this window
				return;
			}
			//Copied from FormGlobalSecurity.
			using FormSecurityLock formSecurityLock=new FormSecurityLock();
			formSecurityLock.ShowDialog();//prefs are set invalid within that form if needed.
			ShowSecurityLock();
			checkSecurityLockIncludesAdmin.Checked=PrefC.GetBool(PrefName.SecurityLockIncludesAdmin);
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>Checks preferences that take user entry for errors, returns true if all entries are valid.</summary>
		private bool ValidateEntries() {
			string errorMsg="";
			//SecurityLogOffAfterMinutes
			if(textSecurityLogOffAfterMinutes.Text!="") {
				try {
					int logOffMinutes = Int32.Parse(textSecurityLogOffAfterMinutes.Text);
					if(logOffMinutes<0) {//Automatic log off must be a positive numerical value.
						throw new Exception();
					}
				}
				catch(Exception e) {
					e.DoNothing();
					errorMsg+="Log off after minutes is invalid. Must be a positive number.\r\n";
				}
			}
			//PatientSelectSearchMinChars
			if(!textPatientSelectSearchMinChars.IsValid()) {
				errorMsg+="The patient select number of characters before filling the grid must be a valid number.\r\n";
			}
			//PatientSelectSearchPauseMs
			if(!textPatientSelectSearchPauseMs.IsValid()) {
				errorMsg+="The patient select number of milliseconds to wait before filling the grid must be a valid number.\r\n";
			}
			if(!textEnterpriseExactMatchPhoneNumDigits.IsValid()) {
				errorMsg+="The number of phone digits for exact match searching must be between 1 and 25.\r\n";
			}
			if(errorMsg!="") {
				MsgBox.Show(this,"Please fix the following errors:\r\n"+errorMsg);
				return false;
			}
			return true;
		}

		///<summary>Load values from database for hidden preferences if they exist.  If a pref doesn't exist then the corresponding UI is hidden.</summary>
		private void FillHiddenPrefs() {
			FillOptionalPrefBool(checkDatabaseMaintenanceDisableOptimize,PrefName.DatabaseMaintenanceDisableOptimize);
			FillOptionalPrefBool(checkDatabaseMaintenanceSkipCheckTable,PrefName.DatabaseMaintenanceSkipCheckTable);
			checkHasClinicsEnabled.Checked=PrefC.HasClinicsEnabled;
			string updateStreamline=GetHiddenPrefString(PrefName.UpdateStreamLinePassword);
			if(updateStreamline!=null) {
				checkUpdateStreamlinePassword.Checked=(updateStreamline=="abracadabra");
			}
			else {
				checkUpdateStreamlinePassword.Visible=false;
			}
			string updateAlterLargeTablesDirectly=GetHiddenPrefString(PrefName.UpdateAlterLargeTablesDirectly);
			if(updateAlterLargeTablesDirectly!=null) {
				checkUpdateAlterLargeTablesDirectly.Checked=updateAlterLargeTablesDirectly=="1";
			}
			else {
				checkUpdateAlterLargeTablesDirectly.Visible=false;
			}
		}

		///<summary>Returns the ValueString of a pref or null if that pref is not found in the database.</summary>
		private string GetHiddenPrefString(PrefName prefName) {
			Pref prefHidden=null;
			try {
				prefHidden=Prefs.GetOne(prefName);
			}
			catch(Exception ex) {
				ex.DoNothing();
				return null;
			}
			return prefHidden.ValueString;
		}

		///<summary>Helper method for setting UI for boolean preferences.  Some of the preferences calling this may not exist in the database.</summary>
		private void FillOptionalPrefBool(UI.CheckBox checkBox,PrefName prefName) {
			string valueString=GetHiddenPrefString(prefName);
			if(valueString==null) {
				checkBox.Visible=false;
				return;
			}
			checkBox.Checked=PIn.Bool(valueString);
		}
		#endregion Methods - Private

		#region Methods - Public
		public void FillEnterpriseGeneral() {
			try {
				FillHiddenPrefs();
			}
			catch(Exception ex) {
				ex.DoNothing();//Suppress unhandled exceptions from hidden preferences, since they are read only.
			}
			//The settings Global Security has too can be changed here by the same users only.
			bool canEditSecurity=SecuritySettings.IsAuthorized();
			checkPasswordsMustBeStrong.Enabled=canEditSecurity;
			checkPasswordsStrongIncludeSpecial.Enabled=canEditSecurity;
			checkPasswordsWeakChangeToStrong.Enabled=canEditSecurity;
			//The Central Manager may keep the global lock for itself, as Global Security shows it too.
			bool isCentralLock=PrefC.GetBool(PrefName.CentralManagerSecurityLock);
			checkSecurityLockIncludesAdmin.Enabled=canEditSecurity && !isCentralLock;
			textSecurityLogOffAfterMinutes.Enabled=canEditSecurity;
			checkUserNameManualEntry.Enabled=canEditSecurity;
			butChange.Enabled=canEditSecurity && !isCentralLock;
			labelGlobalDateLockDisabled.Visible=isCentralLock;
			checkPasswordsMustBeStrong.Checked=PrefC.GetBool(PrefName.PasswordsMustBeStrong);
			checkPasswordsStrongIncludeSpecial.Checked=PrefC.GetBool(PrefName.PasswordsStrongIncludeSpecial);
			checkPasswordsWeakChangeToStrong.Checked=PrefC.GetBool(PrefName.PasswordsWeakChangeToStrong);
			checkSecurityLockIncludesAdmin.Checked=PrefC.GetBool(PrefName.SecurityLockIncludesAdmin);
			textSecurityLogOffAfterMinutes.Text=PrefC.GetInt(PrefName.SecurityLogOffAfterMinutes).ToString();
			checkUserNameManualEntry.Checked=PrefC.GetBool(PrefName.UserNameManualEntry);
			ShowSecurityLock();
			string patientSelectSearchMinChars=PrefC.GetString(PrefName.PatientSelectSearchMinChars);
			textPatientSelectSearchMinChars.Text=Math.Min(10,Math.Max(1,PIn.Int(patientSelectSearchMinChars,false))).ToString();//enforce minimum 1 maximum 10
			string patientSelectSearchPauseMs=PrefC.GetString(PrefName.PatientSelectSearchPauseMs);
			textPatientSelectSearchPauseMs.Text=Math.Min(10000,Math.Max(1,PIn.Int(patientSelectSearchPauseMs,false))).ToString();//enforce minimum 1 maximum 10000
			YN ynPatientSelectSearchWithEmptyParams=PIn.Enum<YN>(PrefC.GetInt(PrefName.PatientSelectSearchWithEmptyParams));
			if(ynPatientSelectSearchWithEmptyParams!=YN.Unknown) {
				checkPatientSelectSearchWithEmptyParams.CheckState=CheckState.Unchecked;
				checkPatientSelectSearchWithEmptyParams.Checked=ynPatientSelectSearchWithEmptyParams==YN.Yes;
			}
			textEnterpriseExactMatchPhoneNumDigits.Text=PrefC.GetInt(PrefName.EnterpriseExactMatchPhoneNumDigits).ToString();
			checkEnterpriseExactMatchPhone.Checked=PrefC.GetBool(PrefName.EnterpriseExactMatchPhone);
			checkEnableEmailAddressAutoComplete.Checked=PrefC.GetBool(PrefName.EnableEmailAddressAutoComplete);
			checkEnterpriseCommlogOmitDefaults.Checked=PrefC.GetBool(PrefName.EnterpriseCommlogOmitDefaults);
			checkDatabaseGlobalVariablesDontSet.Checked=PrefC.GetBool(PrefName.DatabaseGlobalVariablesDontSet);
		}

		public bool SaveEnterpriseGeneral() {
			if(!ValidateEntries()) {
				return false;
			}
			WritePrefs();
			return true;
		}

		///<summary>BUGS-ACCESS: one of the settings that decide how people sign in; SecuritySettings logs it under Security Admin.</summary>
		private bool SaveSecurity(PrefName prefName,string valueNew,Func<bool> funcWrite,string label) {
			return EditedPrefs.Save(prefName.ToString(),valueNew,() => PrefC.GetRawOrDefault(prefName.ToString(),null),funcWrite,label);
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			if(SecuritySettings.IsAuthorized()) {
				Changed|=SaveSecurity(PrefName.PasswordsMustBeStrong,POut.Bool(checkPasswordsMustBeStrong.Checked),() => SecuritySettings.UpdateBool(PrefName.PasswordsMustBeStrong,checkPasswordsMustBeStrong.Checked,SecuritySettings.LABEL_MUST_BE_STRONG),checkPasswordsMustBeStrong.Text);
				Changed|=SaveSecurity(PrefName.PasswordsStrongIncludeSpecial,POut.Bool(checkPasswordsStrongIncludeSpecial.Checked),() => SecuritySettings.UpdateBool(PrefName.PasswordsStrongIncludeSpecial,checkPasswordsStrongIncludeSpecial.Checked,SecuritySettings.LABEL_STRONG_SPECIAL),checkPasswordsStrongIncludeSpecial.Text);
				Changed|=SaveSecurity(PrefName.PasswordsWeakChangeToStrong,POut.Bool(checkPasswordsWeakChangeToStrong.Checked),() => SecuritySettings.UpdateBool(PrefName.PasswordsWeakChangeToStrong,checkPasswordsWeakChangeToStrong.Checked,SecuritySettings.LABEL_WEAK_TO_STRONG),checkPasswordsWeakChangeToStrong.Text);
				if(EditedPrefs.IsRecording || !PrefC.GetBool(PrefName.CentralManagerSecurityLock)) {//what was shown is always remembered; the Central Manager's lock is not written here
					Changed|=SaveSecurity(PrefName.SecurityLockIncludesAdmin,POut.Bool(checkSecurityLockIncludesAdmin.Checked),() => SecuritySettings.UpdateBool(PrefName.SecurityLockIncludesAdmin,checkSecurityLockIncludesAdmin.Checked,"Lock includes administrators"),checkSecurityLockIncludesAdmin.Text);
				}
				Changed|=SaveSecurity(PrefName.SecurityLogOffAfterMinutes,POut.Int(PIn.Int(textSecurityLogOffAfterMinutes.Text,false)),() => SecuritySettings.UpdateInt(PrefName.SecurityLogOffAfterMinutes,PIn.Int(textSecurityLogOffAfterMinutes.Text,false),SecuritySettings.LABEL_LOG_OFF_MINUTES),label10.Text);
				Changed|=SaveSecurity(PrefName.UserNameManualEntry,POut.Bool(checkUserNameManualEntry.Checked),() => SecuritySettings.UpdateBool(PrefName.UserNameManualEntry,checkUserNameManualEntry.Checked,SecuritySettings.LABEL_MANUAL_ENTRY),checkUserNameManualEntry.Text);
			}
			Changed|=EditedPrefs.UpdateInt(PrefName.PatientSelectSearchMinChars,PIn.Int(textPatientSelectSearchMinChars.Text,false),labelPatSelectMinChars.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.PatientSelectSearchPauseMs,PIn.Int(textPatientSelectSearchPauseMs.Text,false),labelPatSelectPauseMs.Text);
			if(EditedPrefs.IsRecording || checkPatientSelectSearchWithEmptyParams.CheckState!=CheckState.Indeterminate) {
				YN ynSearchWithEmptyParams=checkPatientSelectSearchWithEmptyParams.Checked ? YN.Yes : YN.No;
				if(checkPatientSelectSearchWithEmptyParams.CheckState==CheckState.Indeterminate) {
					ynSearchWithEmptyParams=YN.Unknown;
				}
				Changed|=EditedPrefs.UpdateInt(PrefName.PatientSelectSearchWithEmptyParams,(int)ynSearchWithEmptyParams,checkPatientSelectSearchWithEmptyParams.Text);
			}
			Changed|=EditedPrefs.UpdateInt(PrefName.EnterpriseExactMatchPhoneNumDigits,PIn.Int(textEnterpriseExactMatchPhoneNumDigits.Text,false),label2.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EnterpriseExactMatchPhone,checkEnterpriseExactMatchPhone.Checked,checkEnterpriseExactMatchPhone.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EnableEmailAddressAutoComplete,checkEnableEmailAddressAutoComplete.Checked,checkEnableEmailAddressAutoComplete.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EnterpriseCommlogOmitDefaults,checkEnterpriseCommlogOmitDefaults.Checked,checkEnterpriseCommlogOmitDefaults.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.DatabaseGlobalVariablesDontSet,checkDatabaseGlobalVariablesDontSet.Checked,checkDatabaseGlobalVariablesDontSet.Text);
		}
		#endregion Methods - Public
	}
}
