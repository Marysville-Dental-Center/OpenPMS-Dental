using CodeBase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDental {
	/// <summary>Used for user-specific settings that are unique to the Oryx bridge.</summary>
	public partial class FormOryxUserSettings:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>User pref holding the user's Oryx username.</summary>
		private UserOdPref _userNamePref;
		///<summary>User pref holding the user's Oryx password.</summary>
		private UserOdPref _passwordPref;
		///<summary>Oryx program bridge.</summary>
		private Program _progOryx;

		public FormOryxUserSettings() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<UserOdPref>(textUsername,nameof(UserOdPref.ValueString));
			Lan.F(this);
		}

		private void FormUserSetting_Load(object sender,EventArgs e) {
			_progOryx=Programs.GetCur(ProgramName.Oryx);
			_userNamePref=UserOdPrefs.GetByUserFkeyAndFkeyType(Security.CurUser.UserNum,_progOryx.ProgramNum,UserOdFkeyType.ProgramUserName)
				.FirstOrDefault();
			_passwordPref=UserOdPrefs.GetByUserFkeyAndFkeyType(Security.CurUser.UserNum,_progOryx.ProgramNum,UserOdFkeyType.ProgramPassword)
				.FirstOrDefault();
			if(_userNamePref!=null) {
				textUsername.Text=_userNamePref.ValueString;
			}
			if(SecurityCalls.IsOn()) {//MA-ROUTE-SECURITY: the OpenPMS API stores the password and never answers it
				labelPasswordStored.Visible=_passwordPref!=null && (!_passwordPref.IsValueTold() || !string.IsNullOrEmpty(_passwordPref.ValueString));//an empty one is none: it was removed when the server's address changed
				return;
			}
			if(_passwordPref!=null) {
				string passwordPlain;
				Secrets.Decrypt(_passwordPref.ValueString,out passwordPlain);
				textPassword.Text=passwordPlain;
			}
		}

		///<summary>MA-ROUTE-SECURITY: both in one request. An empty password box keeps the one that is stored, as the window says, and stores none where there is none.</summary>
		private void SaveRouted() {
			Dictionary<UserSettingKey,string> dictSettings=new Dictionary<UserSettingKey,string> {
				[new UserSettingKey(UserOdFkeyType.ProgramUserName,_progOryx.ProgramNum,0)]=textUsername.Text };
			if(textPassword.Text!="") {
				Secrets.Encrypt(textPassword.Text,out string passwordEncrypted);
				dictSettings[new UserSettingKey(UserOdFkeyType.ProgramPassword,_progOryx.ProgramNum,0)]=passwordEncrypted;
			}
			if(!SecurityAreaL.TrySave(() => UserSettings.SaveNow(dictSettings))) {
				return;
			}
			DataValid.SetInvalidNoSignal(InvalidType.UserOdPrefs);
			DialogResult=DialogResult.OK;
			Close();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(SecurityCalls.IsOn()) {
				SaveRouted();
				return;
			}
			_userNamePref=_userNamePref??new UserOdPref {
				Fkey=_progOryx.ProgramNum,
				FkeyType=UserOdFkeyType.ProgramUserName,
				UserNum=Security.CurUser.UserNum,
			};
			bool isPasswordToStore=_passwordPref!=null || textPassword.Text!="";//an empty one that was stored would count as one
			_passwordPref=_passwordPref??new UserOdPref {
				Fkey=_progOryx.ProgramNum,
				FkeyType=UserOdFkeyType.ProgramPassword,
				UserNum=Security.CurUser.UserNum,
			};
			_userNamePref.ValueString=textUsername.Text;
			Secrets.Encrypt(textPassword.Text,out _passwordPref.ValueString);
			UserOdPrefs.Upsert(_userNamePref);
			if(isPasswordToStore) {
				UserOdPrefs.Upsert(_passwordPref);
			}
			DataValid.SetInvalid(InvalidType.UserOdPrefs);
			DialogResult=DialogResult.OK;
			Close();
		}

	}
}