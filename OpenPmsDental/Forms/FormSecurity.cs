using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using CodeBase;
using System.Linq;

namespace OpenPmsDental {
	public partial class FormSecurity:FormODBase {
		///<summary>MA-ROUTE-SECURITY: a copy whose answer never came, with its start password (null for one that was typed): Copy User pressed again for the same user asks after that one.</summary>
		private OpenPmsDentalBusiness.Api.SecurityArea.UserCopy _userCopyKept;
		private string _startPasswordKept;

		public FormSecurity() {
			InitializeComponent();
			InitializeLayoutManager();
			Font=LayoutManagerForms.FontInitial;
			Lan.F(this);
		}
		
		private void FormSecurityEdit_Load(object sender,EventArgs e) {
			LayoutMenu();
			//userControlSecurityUserGroup must start out shorter to exactly match its designer.
			//This is because the UI.TabPage does not properly layout in designer.
			//This control is also used in FormCentralSecurity, where vertical space is less, so we initially match it here.
			//In addition, we had to properly anchor to all 4 sides to the TabPage.
			LayoutManager.MoveHeight(userControlSecurityUserGroup,ClientSize.Height-userControlSecurityUserGroup.Top-LayoutManager.Scale(UiGrid.PAD));//UI-12: the grid's padding below it
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Global Security Settings",globalSecuritySettingsToolStripMenuItem_Click));
			menuMain.Add(new MenuItemOD("Windows Accounts",windowsAccountsToolStripMenuItem_Click));
			if(Userods.HasUsersForCEMTNoCache()) {
				menuMain.Add(new MenuItemOD("CEMT Users",CEMTUsersToolStripMenuItem_Click));
			}
			menuMain.EndUpdate();
		}

		private void globalSecuritySettingsToolStripMenuItem_Click(object sender,EventArgs e) {
			using FormGlobalSecurity formGlobalSecurity = new FormGlobalSecurity();
			formGlobalSecurity.ShowDialog();//no refresh needed; settings changed in FormGlobalSecurity have no bearing on what displays in this form.
		}

		private void windowsAccountsToolStripMenuItem_Click(object sender,EventArgs e) {
			FormWindowsAccounts.ShowFor(this);//no refresh needed; this form does not show the Windows accounts
		}

		private void CEMTUsersToolStripMenuItem_Click(object sender,EventArgs e) {
			using FormSecurityCentralUserEdit formSecurityCentralUserEdit = new FormSecurityCentralUserEdit();
			formSecurityCentralUserEdit.ShowDialog();//no refresh needed; settings changed in FormGlobalSecurity have no bearing on what displays in this form.
		}

		private void userControlSecurityTabs_AddUserClick(object sender,SecurityEventArgs e) {
			Userod userod = new Userod();
			using FormUserEdit formUserEdit = new FormUserEdit(userod);
			formUserEdit.IsNew=true;
			formUserEdit.ShowDialog();
			if(formUserEdit.DialogResult == DialogResult.OK) {//update to reflect changes that were made in FormUserEdit.
				userControlSecurityUserGroup.FillGridUsers();//New user is not in grid yet, add them.
				userControlSecurityUserGroup.SelectedUser=formUserEdit.UserodCur;//Selects the user that was just added in the grid.
				userControlSecurityUserGroup.RefreshUserTabGroups();//Previously selected users User Groups are still selected, refresh for UserCur.
			}
		}		

		private void UserControlSecurityTabs_CopyUserClick(object sender,SecurityEventArgs e) {
			//validation is handled here in GetUniqueUsername(...) 
			Userod userod=e.User;
			if (userod is null) {
				MsgBox.Show(Lan.g(this,"Please select a user."));
				return;
			}		
			if(OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsOnForPasswords()) {
				CopyUserRouted(userod);
				return;
			}
			if(!Userods.TryGetUniqueUsername(userod.UserName+"(Copy)",0,false,false,out string newUserName)){//This should really never fail.
				MsgBox.Show(this,"Could not generate a unique username.");
				return;
			}
			//New username format; user.UserName(copy)(X)
			if(!TryGetPasswordOfCopy(newUserName,out string startPassword,out PasswordContainer passwordContainer,out bool isPasswordStrong)) {
				return;
			}
			Userod userodNew=null;
			if(!SecurityAreaL.TrySave(() => userodNew=Userods.CopyUser(userod,passwordContainer,isPasswordStrong,newUserName,
				isPasswordResetRequired:startPassword!=null && !DomainLogin.IsWindowsAccountsOnly)))//the alert subscriptions can be the API's (MA-ROUTE-TASKS)
			{
				userControlSecurityUserGroup.FillGridUsers();
				return;
			}
			ShowCopiedUser(userod,userodNew,startPassword);
		}

		///<summary>The password of the copied user as it is typed, or a start password. Once people sign in with Windows accounts only nothing is asked, and the start password is told to nobody. False: Cancel.
		///</summary>
		private static bool TryGetPasswordOfCopy(string userName,out string startPassword,out PasswordContainer passwordContainer,out bool isPasswordStrong) {
			startPassword=null;
			passwordContainer=default;
			isPasswordStrong=true;
			if(!DomainLogin.IsWindowsAccountsOnly) {
				using FormUserPassword formUserPassword=new FormUserPassword(false,userName,isCopiedUser:true);
				formUserPassword.IsInSecurityWindow=true;//Do not show or validate current password UI since this is a new user.
				if(formUserPassword.ShowDialog()!=DialogResult.OK) {
					return false;
				}
				if(!formUserPassword.IsStartPassword) {
					passwordContainer=formUserPassword.PasswordContainer_;
					isPasswordStrong=formUserPassword.IsPasswordStrong;
					return true;
				}
			}
			startPassword=StartPasswords.Create();
			passwordContainer=StartPasswords.GetContainer(startPassword);
			return true;
		}

		///<summary>MA-ROUTE-SECURITY: the same through the OpenPMS API, in one save.</summary>
		private void CopyUserRouted(Userod userod) {
			if(_userCopyKept==null || !_userCopyKept.IsOf(userod)) {
				if(!Userods.TryGetUniqueUsername(userod.UserName+"(Copy)",0,false,false,out string newUserName)) {
					MsgBox.Show(this,"Could not generate a unique username.");
					return;
				}
				if(DomainLogin.IsWindowsAccountsOnly) {
					_userCopyKept=new OpenPmsDentalBusiness.Api.SecurityArea.UserCopy(userod,null,false,newUserName,isPasswordResetRequired:false);
				}
				else {
					if(!TryGetPasswordOfCopy(newUserName,out string startPasswordNew,out PasswordContainer passwordContainer,out bool isPasswordStrong)) {
						return;
					}
					_startPasswordKept=startPasswordNew;
					_userCopyKept=new OpenPmsDentalBusiness.Api.SecurityArea.UserCopy(userod,passwordContainer,isPasswordStrong,newUserName,isPasswordResetRequired:_startPasswordKept!=null);
				}
			}
			Userod userodNew=null;
			bool isKept=false;
			bool isSaved=SecurityAreaL.TrySave(() => {
				try {
					userodNew=_userCopyKept.Run();
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					isKept=!OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsRefusedForGood(ex);
					throw;
				}
			},textAgain:DomainLogin.IsWindowsAccountsOnly ? Lan.g(this,"It is not known whether the user was copied. Click Copy User again for the same user to be sure: it makes no second one.")
				: Lan.g(this,"It is not known whether the user was copied. Click Copy User again for the same user to be sure: it makes no second one, and the password stays the same."));
			string startPassword=_startPasswordKept;
			if(!isKept) {
				_userCopyKept=null;
				_startPasswordKept=null;
			}
			if(!isSaved) {
				userControlSecurityUserGroup.FillGridUsers();//also after an answer that was lost: the user may be there
				return;
			}
			ShowCopiedUser(userod,userodNew,startPassword);
		}

		private void ShowCopiedUser(Userod userod,Userod userodNew,string startPassword) {
			if(userodNew!=null) {
				AccessLog.UserCopied(userodNew.UserName,userod.UserName);
				if(startPassword!=null) {
					StartPasswordL.Show(userodNew.UserName,startPassword);
				}
			}
			DataValid.SetInvalid(InvalidType.Security,InvalidType.UserClinics);//Must be called after Userods.CopyUser(...)
			userControlSecurityUserGroup.FillGridUsers();
			userControlSecurityUserGroup.SelectedUser=userodNew;
			userControlSecurityUserGroup.RefreshUserTabGroups();
		}

		private void userControlSecurityTabs_EditUserClick(object sender,SecurityEventArgs e) {
			using FormUserEdit formUserEdit = new FormUserEdit(e.User);
			formUserEdit.ShowDialog();
			if(formUserEdit.DialogResult == DialogResult.OK) {//update to reflect changes that were made in FormUserEdit.
				userControlSecurityUserGroup.FillGridUsers();
				userControlSecurityUserGroup.RefreshUserTabGroups();
			}
		}

		private void userControlSecurityTabs_AddUserGroupClick(object sender,SecurityEventArgs e) {
			UserGroup userGroup = new UserGroup();
			FrmUserGroupEdit frmUserGroupEdit = new FrmUserGroupEdit(userGroup);
			frmUserGroupEdit.IsNew=true;
			frmUserGroupEdit.ShowDialog();
			if(frmUserGroupEdit.IsDialogOK) {
				userControlSecurityUserGroup.FillListUserGroupTabUserGroups();//update to reflect changes that were made in FormUserGroupEdit.
				userControlSecurityUserGroup.SelectedUserGroup=userGroup;
			}
		}

		private void userControlSecurityTabs_EditUserGroupClick(object sender,SecurityEventArgs e) {
			FrmUserGroupEdit frmUserGroupEdit = new FrmUserGroupEdit(e.Group);
			frmUserGroupEdit.ShowDialog();
			if(frmUserGroupEdit.IsDialogOK) {
				userControlSecurityUserGroup.FillListUserGroupTabUserGroups();
			}
		}

		private DialogResult userControlSecurityTabs_ReportPermissionChecked(object sender,SecurityEventArgs e) {
			GroupPermission groupPermission = e.Perm;
			using FormReportSetup formReportSetup = new FormReportSetup(groupPermission.UserGroupNum,true);
			formReportSetup.ShowDialog();//FormReportSetup will handle all add/deleting report permissions, including FKey of 0.
			return formReportSetup.DialogResult;
		}

		private DialogResult userControlSecurityTabs_GroupPermissionChecked(object sender,SecurityEventArgs e) {
			using FormGroupPermEdit formGroupPermEdit = new FormGroupPermEdit(e.Perm);
			formGroupPermEdit.IsNew=true;
			formGroupPermEdit.ShowDialog();
			return formGroupPermEdit.DialogResult;
		}

		private DialogResult userControlSecurityTabs_AdjustmentTypeDenyPermissionChecked(object sender,SecurityEventArgs e) {
			List<GroupPermission> listGroupPermissionsOld=GroupPermissions.GetAdjustmentTypeDenyPermsForUserGroup(e.Perm.UserGroupNum);
			List<Def> listDefsAll=Defs.GetDefsForCategory(DefCat.AdjTypes);
			List<Def> listDefs=Defs.GetDefs(DefCat.AdjTypes,listGroupPermissionsOld.Select(x => x.FKey).ToList());
			if(listGroupPermissionsOld.Any(x => x.FKey==0)) {//All individual permissions.
				listDefs=listDefsAll.Select(x => x.Copy()).ToList();
			}
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.AdjTypes,listDefs);
			formDefinitionPicker.IsMultiSelectionMode=true;
			formDefinitionPicker.HasShowHiddenOption=true;
			formDefinitionPicker.ShowDialog();
			if(formDefinitionPicker.DialogResult!=DialogResult.OK) {
				return DialogResult.Cancel;
			}
			List<GroupPermission> listGroupPermissionsNew=new List<GroupPermission>();
			GroupPermission groupPermission=null;
			List<Def> listDefsSelected=formDefinitionPicker.ListDefsSelected;
			if(listDefsSelected.Count==listDefsAll.Count) {//Selected all individual permissions.
				groupPermission=new GroupPermission();
				groupPermission.UserGroupNum=e.Perm.UserGroupNum;
				groupPermission.PermType=EnumPermType.AdjustmentTypeDeny;
				groupPermission.FKey=0;
				listGroupPermissionsNew.Add(groupPermission);
				return SaveAdjustmentTypesDenied(listGroupPermissionsNew,listGroupPermissionsOld);
			}
			//Selected none or some individual permissions.
			for(int i=0;i<listDefsSelected.Count;i++) {
				groupPermission=listGroupPermissionsOld.Find(x => x.FKey==listDefsSelected[i].DefNum);
				if(groupPermission==null) { 
					groupPermission=new GroupPermission();
					groupPermission.UserGroupNum=e.Perm.UserGroupNum;
					groupPermission.PermType=EnumPermType.AdjustmentTypeDeny;
					groupPermission.FKey=listDefsSelected[i].DefNum;
				}
				listGroupPermissionsNew.Add(groupPermission);
			}
			return SaveAdjustmentTypesDenied(listGroupPermissionsNew,listGroupPermissionsOld);
		}

		private DialogResult SaveAdjustmentTypesDenied(List<GroupPermission> listGroupPermissionsNew,List<GroupPermission> listGroupPermissionsOld) {
			bool isSaved=SecurityAreaL.TrySave(() => GroupPermissions.Sync(listGroupPermissionsNew,listGroupPermissionsOld));//MA-ROUTE-SECURITY
			return isSaved ? DialogResult.OK : DialogResult.Cancel;
		}

		private void FormSecurityEdit_FormClosing(object sender,FormClosingEventArgs e) {
			DataValid.SetInvalid(InvalidType.Security);
		}

	}
}