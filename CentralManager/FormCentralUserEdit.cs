using System;
using System.Collections.Generic;
using System.Data;
using System.DirectoryServices;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace CentralManager {
	public partial class FormCentralUserEdit:Form {
		public Userod UserCur;
		private bool _isFillingList;
		///<summary>The password that was entered in FormCentralUserPasswordEdit.</summary>
		private string _passwordTyped;
		///<summary>The user as the window opened. OK writes only what differs from it.</summary>
		private Userod _userodOld;

		public FormCentralUserEdit(Userod user) {
			InitializeComponent();
			UiPlainWindow.Attach(this);//UI-PLAIN: the look of the program's windows (docs/port-notes/UI-PLAIN.md)
			UserCur=user.Copy();
			_userodOld=user.Copy();
		}		

		private void FormCentralUserEdit_Load(object sender,EventArgs e) {
			checkIsHidden.Checked=UserCur.IsHidden;
			textUserName.Text=UserCur.UserName;
			List<UserGroup> listUserGroups=UserGroups.GetDeepCopy();
			_isFillingList=true;
			for(int i = 0;i < listUserGroups.Count;i++) {
				UserGroup groupCur=listUserGroups[i];
				listUserGroup.Items.Add(groupCur.Description,groupCur);
				if(UserCur.IsInUserGroup(groupCur.UserGroupNum)){
					listUserGroup.SetSelected(i,true);
				}
			}
			if(listUserGroup.SelectedIndices.Count==0){//never allowed to delete last group, so this won't fail
				listUserGroup.SelectedIndex=0;
			}
			_isFillingList=false;
			securityTreeUser.FillTreePermissionsInitial();
			RefreshUserTree();
			if(UserCur.PasswordHash==""){
				butPassword.Text="Create Password";
			}
			listAlertSubMulti.Items.Clear();
			//Every defined value, not 0..count-1: this program's own values count down from 127 (docs/port-notes/FORK-ENUMS.md).
			List<AlertType> listAlertTypes=Enum.GetValues(typeof(AlertType)).Cast<AlertType>().ToList();
			for(int i=0;i<listAlertTypes.Count;i++){
				AlertType alertType=listAlertTypes[i];
				listAlertSubMulti.Items.Add(alertType.ToString());
			}
			//The list is not saved here (docs/specs/api-tasks-commlog.md, bug 24): nothing reads subscriptions in this database, and the sync leaves those of each
			//practice alone.
			listAlertSubMulti.Enabled=false;
			label7.Text="Set in each practice's Edit User";
			if(UserCur.IsNew) {
				butUnlock.Visible=false;
			}
			if(!string.IsNullOrEmpty(UserCur.DomainUser) && UserCur.DomainUser.Split('\\').Length>1) {
				textDomainUser.Text=UserCur.DomainUser.Split('\\')[1];
			}
			if(!PrefC.GetBool(PrefName.DomainLoginEnabled)) {
				labelDomainUser.Visible=false;
				textDomainUser.Visible=false;
				butPickDomainUser.Visible=false;
			}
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
				OpenPmsDental.MessageBox.Show(Lan.g(this,"An error occurred while attempting to access the provided DomainLoginPath:")+" "+ex.Message);
				return;
			}
			using FormDomainUserPick FormDU=new FormDomainUserPick();
			if(FormDU.ShowDialog()==DialogResult.OK && FormDU.SelectedDomainName!=null) { //only check for null, as empty string should clear the field
				UserCur.DomainUser=$@"{DomainGuid.Get()}\{FormDU.SelectedDomainName}"; 
				textDomainUser.Text=FormDU.SelectedDomainName;//only display username
			}
		}

		private void butPassword_Click(object sender,EventArgs e) {
			bool isCreate=false;
			if(string.IsNullOrEmpty(UserCur.PasswordHash)) {
				isCreate=true;
			}
			using FormCentralUserPasswordEdit FormCPE=new FormCentralUserPasswordEdit(isCreate,UserCur.UserName);
				//One's own password is changed only by somebody who knows it, as in the program's Edit User (owner, 2026-12-25).
				FormCPE.IsInSecurityWindow=UserCur.UserNum==0 || UserCur.UserNum!=Security.CurUser?.UserNum;
				FormCPE.IsUserNameFinal=false;//OK compares it with the name as it is then
			FormCPE.ShowDialog();
			if(FormCPE.DialogResult==DialogResult.Cancel){
				return;
			}
			UserCur.SetPassword(FormCPE.LoginDetails);
			UserCur.PasswordIsStrong=FormCPE.IsPassWordStrong;
			_passwordTyped=FormCPE.PasswordTyped;
			if(UserCur.PasswordHash==""){
				butPassword.Text="Create Password";
			}
			else{
				butPassword.Text="Change Password";
			}
		}

		private void butUnlock_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Users can become locked when invalid credentials have been entered several times in a row.\r\n"
				+"Unlock this user so that more log in attempts can be made?")) 
			{
				return;
			}
			try {
				Userods.Unlock(UserCur);//what else was changed here waits for OK
				AccessLog.UserUnlocked(_userodOld.UserName);
				MsgBox.Show(this,"User has been unlocked.");
			}
			catch(Exception) {
				MsgBox.Show(this,"There was a problem unlocking this user.  Please call support or wait the allotted lock time.");
			}
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(textUserName.Text=="") {
				OpenPmsDental.MessageBox.Show(this,"Please enter a username.");
				return;
			}
			if(UserCur.IsNew && textUserName.Text!=textUserName.Text.TrimEnd()) {
				MsgBox.Show(this,"User Name cannot end with white space.");
				return;
			}
			if(UserLogOn.GetRefusalOfPassword(_passwordTyped,textUserName.Text)!="") {
				OpenPmsDental.MessageBox.Show(UserLogOn.GetRefusalOfPassword(_passwordTyped,textUserName.Text));
				return;
			}
			if(listUserGroup.SelectedIndices.Count==0) {
				OpenPmsDental.MessageBox.Show(this,"Every user must be associated to at least one User Group.");
				return;
			}
			UserCur.IsHidden=checkIsHidden.Checked;
			UserCur.UserName=textUserName.Text;
			if(UserCur.UserNum==Security.CurUser.UserNum) {
				Security.CurUser.UserName=textUserName.Text;
				//They changed their logged in user's information.  Update for when they sync then attempt to connect to remote DB.
			}
			UserCur.EmployeeNum=0;
			UserCur.ProvNum=0;
			UserCur.ClinicNum=0;
			UserCur.ClinicIsRestricted=false;
			string startPassword=null;
			try{
				if(UserCur.IsNew){
					if(string.IsNullOrEmpty(_passwordTyped)) {
						startPassword=StartPasswords.GiveTo(UserCur);
					}
					//also updates the user's UserNumCEMT to be the user's usernum.
					long userNum=Userods.Insert(UserCur,listUserGroup.GetListSelected<UserGroup>().Select(x => x.UserGroupNum).ToList(),true);
				}
				else{
					Userods.UpdateChanged(UserCur,_userodOld,listUserGroup.GetListSelected<UserGroup>().Select(x => x.UserGroupNum).ToList());
					if(UserCur.IsHidden!=_userodOld.IsHidden) {
						AccessLog.UserHiddenOrShown(UserCur.UserName,UserCur.IsHidden);
					}
					if(_passwordTyped!=null) {
						AccessLog.PasswordChanged(UserCur.UserName);
					}
					if(UserCur.UserNum==Security.CurUser.UserNum) {
						Security.CurUser=UserCur.Copy();
						if(_passwordTyped!=null) {
							Security.PasswordTyped=_passwordTyped;//update the password typed for middle tier
						}
					}
				}
			}
			catch(Exception ex){
				OpenPmsDental.MessageBox.Show(ex.Message);
				return;
			}
			Cache.Refresh(InvalidType.Security);
			if(startPassword!=null) {
				using CodeBase.MsgBoxCopyPaste msgBoxCopyPaste=new CodeBase.MsgBoxCopyPaste(
					StartPasswords.GetText(new List<(string,string)> { (UserCur.UserName,startPassword) }));
				msgBoxCopyPaste.Text="Start Password";
				msgBoxCopyPaste.ShowDialog();
			}
			DialogResult=DialogResult.OK;
		}

		private void butCancel_Click(object sender,EventArgs e) {
			DialogResult=DialogResult.Cancel;
		}
	}
}
