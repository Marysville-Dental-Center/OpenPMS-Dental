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
		private bool _doUsePhonenumTable=false;
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		public List<PrefValSync> ListPrefValSyncs;
		#endregion Fields - Public

		#region Constructors
		public UserControlEnterpriseGeneral() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
			checkPasswordsMustBeStrong.Click+=checkPasswordsMustBeStrong_Click;
		}
		#endregion Constructors

		#region Events
		public event EventHandler SyncChanged;
		#endregion Events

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

		private void butChange_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {//as for FormGlobalSecurity, the other way to this window
				return;
			}
			//Copied from FormGlobalSecurity.
			using FormSecurityLock formSecurityLock=new FormSecurityLock();
			formSecurityLock.ShowDialog();//prefs are set invalid within that form if needed.
			if(PrefC.GetInt(PrefName.SecurityLockDays)>0) {
				textSecurityLockDays.Text=PrefC.GetInt(PrefName.SecurityLockDays).ToString();
			}
			else {
				textSecurityLockDays.Text="";
			}
			if(PrefC.GetDate(PrefName.SecurityLockDate).Year>1880) {
				textSecurityLockDate.Text=PrefC.GetDate(PrefName.SecurityLockDate).ToShortDateString();
			}
			else {
				textSecurityLockDate.Text="";
			}
			checkSecurityLockIncludesAdmin.Checked=PrefC.GetBool(PrefName.SecurityLockIncludesAdmin);
		}

		private void butSyncPhNums_Click(object sender,EventArgs e) {
			if(SyncPhoneNums()) {
				MsgBox.Show(this,"Done");
			}
		}
		#endregion Methods - Event Handlers

		#region Methods - Event Handlers Sync
		private void textSignalInactiveMinutes_Validating(object sender,CancelEventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.SignalInactiveMinutes);
			if(!textSignalInactiveMinutes.IsValid()) {
				string errorMsg="Disable signal interval must be a valid number or blank.\r\n";
				MsgBox.Show(this,"Please fix the following errors:\r\n"+errorMsg);
				return;
			}
			prefValSync.PrefVal=POut.Int(textSignalInactiveMinutes.Value);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void textProcessSigsIntervalInSecs_Validating(object sender,CancelEventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ProcessSigsIntervalInSecs);
			if(!textProcessSigsIntervalInSecs.IsValid()) {
				string errorMsg="Signal interval must be a valid number or blank.\r\n";
				MsgBox.Show(this,"Please fix the following errors:\r\n"+errorMsg);
				return;
			}
			prefValSync.PrefVal=POut.Int(textProcessSigsIntervalInSecs.Value);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void checkPatientPhoneUsePhoneNumberTable_Click(object sender,EventArgs e) {
			if(!_doUsePhonenumTable && checkPatientPhoneUsePhonenumberTable.Checked) {
				string msgText="When enabling the use of the phonenumber table a one-time sync of patient phone numbers needs to take place.  This could "+
					"take a couple minutes.  Continue?";
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,msgText) || !SyncPhoneNums()) {
					checkPatientPhoneUsePhonenumberTable.Checked=false;//without its numbers a search by phone would miss patients
					return;
				}
				MsgBox.Show(this,"Done");
			}
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PatientPhoneUsePhonenumberTable);
			prefValSync.PrefVal=POut.Bool(checkPatientPhoneUsePhonenumberTable.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void checkPatientSelectFilterRestrictedClinics_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PatientSelectFilterRestrictedClinics);
			prefValSync.PrefVal=POut.Bool(checkPatientSelectFilterRestrictedClinics.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}

		private void checkEnterpriseAllowRefreshWhileTyping_Click(object sender,EventArgs e) {
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.EnterpriseAllowRefreshWhileTyping);
			prefValSync.PrefVal=POut.Bool(checkEnterpriseAllowRefreshWhileTyping.Checked);
			SyncChanged?.Invoke(this,new EventArgs());
		}
		#endregion Methods - Event Handlers Sync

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
			//ProcessSigsIntervalInSecs
			if(!textProcessSigsIntervalInSecs.IsValid()) {
				errorMsg+="Signal interval must be a valid number or blank.\r\n";
			}
			//SignalInactiveMinutes
			if(!textSignalInactiveMinutes.IsValid()) {
				errorMsg+="Disable signal interval must be a valid number or blank.\r\n";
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
			//if(!_doUsePhonenumTable && checkPatientPhoneUsePhonenumberTable.Checked) {
			//	string msgText="When enabling the use of the phonenumber table a one-time sync of patient phone numbers needs to take place.  This could "+
			//		"take a couple minutes.  Continue?";
			//	if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,msgText)) {
			//		return false;
			//	}
			//	if(!SyncPhoneNums()) {
			//		return false;
			//	}
			//	MsgBox.Show(this,"Done");
			//}
			return true;
		}

		private bool SyncPhoneNums() {
			UI.ProgressWin progressOD=new UI.ProgressWin();
			progressOD.ShowCancelButton=false;
			progressOD.ActionMain=PhoneNumbers.SyncAllPats;
			progressOD.StartingMessage=Lan.g(this,"Syncing all patient phone numbers to the phonenumber table")+"...";
			try{
				progressOD.ShowDialog();
			}
			catch(Exception ex){
				MsgBox.Show(Lan.g(this,"The patient phone number sync failed with the message")+":\r\n"+ex.Message+"\r\n"+Lan.g(this,"Please try again."));
				return false;
			}
			if(progressOD.IsCancelled){
				return false;
			}
			_doUsePhonenumTable=true;//so it won't sync again if you clicked the button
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
			textSecurityLockDate.Text=PrefC.GetDate(PrefName.SecurityLockDate).ToShortDateString();
			textSecurityLockDays.Text=PrefC.GetInt(PrefName.SecurityLockDays).ToString();
			//long signalInactiveMinutes=PrefC.GetLong(PrefName.SignalInactiveMinutes);
			//textSignalInactiveMinutes.Text=(signalInactiveMinutes==0 ? "" : signalInactiveMinutes.ToString());
			//long sigIntervalSeconds=PrefC.GetLong(PrefName.ProcessSigsIntervalInSecs);
			//textProcessSigsIntervalInSecs.Text=(sigIntervalSeconds==0 ? "" : sigIntervalSeconds.ToString());
			string patientSelectSearchMinChars=PrefC.GetString(PrefName.PatientSelectSearchMinChars);
			textPatientSelectSearchMinChars.Text=Math.Min(10,Math.Max(1,PIn.Int(patientSelectSearchMinChars,false))).ToString();//enforce minimum 1 maximum 10
			string patientSelectSearchPauseMs=PrefC.GetString(PrefName.PatientSelectSearchPauseMs);
			textPatientSelectSearchPauseMs.Text=Math.Min(10000,Math.Max(1,PIn.Int(patientSelectSearchPauseMs,false))).ToString();//enforce minimum 1 maximum 10000
			YN ynPatientSelectSearchWithEmptyParams=PIn.Enum<YN>(PrefC.GetInt(PrefName.PatientSelectSearchWithEmptyParams));
			if(ynPatientSelectSearchWithEmptyParams!=YN.Unknown) {
				checkPatientSelectSearchWithEmptyParams.CheckState=CheckState.Unchecked;
				checkPatientSelectSearchWithEmptyParams.Checked=ynPatientSelectSearchWithEmptyParams==YN.Yes;
			}
			//_doUsePhonenumTable=PrefC.GetBool(PrefName.PatientPhoneUsePhonenumberTable);
			//checkPatientPhoneUsePhonenumberTable.Checked=_doUsePhonenumTable;
			//checkPatientSelectFilterRestrictedClinics.Checked=PrefC.GetBool(PrefName.PatientSelectFilterRestrictedClinics);
			textEnterpriseExactMatchPhoneNumDigits.Text=PrefC.GetInt(PrefName.EnterpriseExactMatchPhoneNumDigits).ToString();
			checkEnterpriseExactMatchPhone.Checked=PrefC.GetBool(PrefName.EnterpriseExactMatchPhone);
			//checkEnterpriseAllowRefreshWhileTyping.Checked=PrefC.GetBool(PrefName.EnterpriseAllowRefreshWhileTyping);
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
			//(synced) Changed|=Prefs.UpdateLong(PrefName.SignalInactiveMinutes,PIn.Long(textSignalInactiveMinutes.Text));
			//(synced) Changed|=Prefs.UpdateLong(PrefName.ProcessSigsIntervalInSecs,PIn.Long(textProcessSigsIntervalInSecs.Text));
			Changed|=EditedPrefs.UpdateInt(PrefName.PatientSelectSearchMinChars,PIn.Int(textPatientSelectSearchMinChars.Text,false),labelPatSelectMinChars.Text);
			Changed|=EditedPrefs.UpdateInt(PrefName.PatientSelectSearchPauseMs,PIn.Int(textPatientSelectSearchPauseMs.Text,false),labelPatSelectPauseMs.Text);
			if(EditedPrefs.IsRecording || checkPatientSelectSearchWithEmptyParams.CheckState!=CheckState.Indeterminate) {
				YN ynSearchWithEmptyParams=checkPatientSelectSearchWithEmptyParams.Checked ? YN.Yes : YN.No;
				if(checkPatientSelectSearchWithEmptyParams.CheckState==CheckState.Indeterminate) {
					ynSearchWithEmptyParams=YN.Unknown;
				}
				Changed|=EditedPrefs.UpdateInt(PrefName.PatientSelectSearchWithEmptyParams,(int)ynSearchWithEmptyParams,checkPatientSelectSearchWithEmptyParams.Text);
			}
			//Changed|=Prefs.UpdateBool(PrefName.PatientPhoneUsePhonenumberTable,checkPatientPhoneUsePhonenumberTable.Checked);
			//Changed|=Prefs.UpdateBool(PrefName.PatientSelectFilterRestrictedClinics,checkPatientSelectFilterRestrictedClinics.Checked);
			Changed|=EditedPrefs.UpdateInt(PrefName.EnterpriseExactMatchPhoneNumDigits,PIn.Int(textEnterpriseExactMatchPhoneNumDigits.Text,false),label2.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EnterpriseExactMatchPhone,checkEnterpriseExactMatchPhone.Checked,checkEnterpriseExactMatchPhone.Text);
			//Changed|=Prefs.UpdateBool(PrefName.EnterpriseAllowRefreshWhileTyping,checkEnterpriseAllowRefreshWhileTyping.Checked);
			Changed|=EditedPrefs.UpdateBool(PrefName.EnableEmailAddressAutoComplete,checkEnableEmailAddressAutoComplete.Checked,checkEnableEmailAddressAutoComplete.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.EnterpriseCommlogOmitDefaults,checkEnterpriseCommlogOmitDefaults.Checked,checkEnterpriseCommlogOmitDefaults.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.DatabaseGlobalVariablesDontSet,checkDatabaseGlobalVariablesDontSet.Checked,checkDatabaseGlobalVariablesDontSet.Text);
		}

		public void FillSynced(){
			//This will revert invalid Values back to the PrefVal if other prefs are updated before invalid Values are fixed
			PrefValSync prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.SignalInactiveMinutes);
			textSignalInactiveMinutes.Value=PIn.Int(prefValSync.PrefVal);//0 shows as empty
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.ProcessSigsIntervalInSecs);
			textProcessSigsIntervalInSecs.Value=PIn.Int(prefValSync.PrefVal);//0 shows as empty
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PatientPhoneUsePhonenumberTable);
			_doUsePhonenumTable=PIn.Bool(prefValSync.PrefVal);
			checkPatientPhoneUsePhonenumberTable.Checked=_doUsePhonenumTable;
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.PatientSelectFilterRestrictedClinics);
			checkPatientSelectFilterRestrictedClinics.Checked=PIn.Bool(prefValSync.PrefVal);
			prefValSync=ListPrefValSyncs.Find(x=>x.PrefName_==PrefName.EnterpriseAllowRefreshWhileTyping);
			checkEnterpriseAllowRefreshWhileTyping.Checked=PIn.Bool(prefValSync.PrefVal);
		}
		#endregion Methods - Public
	}
}
