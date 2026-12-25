using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormUserPassword : FormODBase {
		private bool _isCreate;
		public bool IsInSecurityWindow;
		public bool IsPasswordStrong;
		public string PasswordTyped;
		public PasswordContainer PasswordContainer_;
		///<summary>In the security windows: no password was typed, and the user shall get a start password (StartPasswords). The caller makes it.</summary>
		public bool IsStartPassword;
		///<summary>The user signed in with a badge: the current password is checked as at the log on, where a wrong one counts.</summary>
		public bool IsAfterBadge;
		///<summary>False where the user name can still change until the user is saved, and the caller compares the two then.</summary>
		public bool IsUserNameFinal=true;
		private bool _isPasswordReset;
		private bool _isCopiedUser;

		///<summary>Set isPasswwordReset to true if creating rather than changing a password.</summary>
		public FormUserPassword(bool isCreate,string username, bool isPasswordReset=false,bool isCopiedUser=false)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_isCreate=isCreate;
			textUserName.Text=username;
			_isPasswordReset=isPasswordReset;
			_isCopiedUser=isCopiedUser;
		}

		private void FormUserPassword_Load(object sender, System.EventArgs e) {
			if(_isCreate){
				Text=Lan.g(this,"Create Password");
			}
			if(_isCopiedUser) {
				Text=Lan.g(this,"Create Password for Copied User");
			}
			if(IsInSecurityWindow) {
				labelCurrent.Visible=false;
				textCurrent.Visible=false;
			}
			if(_isPasswordReset) {
				labelCurrent.Text="New Password";
				labelNew.Text="Re-Enter Password";
			}
		}

		private void checkShow_Click(object sender,EventArgs e) {
			//char ch=textPassword.PasswordChar;
			if(checkShow.Checked) {
				textPassword.PasswordChar='\0';
			}
			else {
				textPassword.PasswordChar='*';
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_isPasswordReset) {
				if(textPassword.Text!=textCurrent.Text || string.IsNullOrWhiteSpace(textPassword.Text)) {
					MsgBox.Show(this,"Passwords must match and not be empty.");
					return;
				}
			}
			else if(IsAfterBadge) {
				string message=UserLogOn.CheckPresentPassword(Security.CurUser,textCurrent.Text);
				if(message!="") {
					MessageBox.Show(message);
					return;
				}
			}
			else if(!IsInSecurityWindow
				&& !Authentication.CheckPassword(Security.CurUser,textCurrent.Text))
			{
				MsgBox.Show(this,"Current password incorrect.");
				return;
			}
			if(string.IsNullOrWhiteSpace(textPassword.Text)) {
				if(!IsInSecurityWindow) {
					MsgBox.Show(this,"Password may not be blank.");
					return;
				}
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"No password was typed. Make a start password for this user? It is shown once, and the user must change it at the first log on.")) {
					IsStartPassword=true;
					DialogResult=DialogResult.OK;
				}
				return;
			}
			string refusal=IsUserNameFinal ? UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text) : "";
			if(refusal!="") {
				MessageBox.Show(refusal);
				return;
			}
			string explanation=Userods.IsPasswordStrong(textPassword.Text);
			if(PrefC.GetBool(PrefName.PasswordsMustBeStrong)) {
				if(explanation!="") {
					MessageBox.Show(explanation);
					return;
				}
			}
			//If the PasswordsMustBeStrong preference is off, still store whether or not the password is strong in case the preference is turned on later
			IsPasswordStrong=string.IsNullOrEmpty(explanation);
			if(Programs.UsingEcwTightOrFullMode()) {//Same check as FormLogOn
				PasswordContainer_=Authentication.GenerateLoginDetails(textPassword.Text,HashTypes.MD5_ECW);
			}
			else {
				PasswordContainer_=Authentication.GenerateLoginDetailsSHA512(textPassword.Text);
			}
			PasswordTyped=textPassword.Text; //update the stored typed password for middle tier refresh
			DialogResult=DialogResult.OK;
		}

	}
}





















