// BUGS-ACCESS: the settings that decide how people sign in: who may change them, what is logged and what other computers hear. On this run's
// scratch database (ScratchDb).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class AccessSettingsTests {
		private PrefsFor _prefsFor=null!;
		private long _securityLogNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_prefsFor=new PrefsFor((PrefName.PasswordsMustBeStrong,"0"),(PrefName.PasswordsStrongIncludeSpecial,"0"),(PrefName.PasswordsWeakChangeToStrong,"0"),
				(PrefName.SecurityLockIncludesAdmin,"0"),(PrefName.SecurityLogOffAfterMinutes,"0"),(PrefName.UserNameManualEntry,"0"),
				(PrefName.BackupReminderLastDateRun,"2026-11-01"),(PrefName.TerminalClosePassword,"kiosk-1"),(PrefName.SecurityBadgesRequirePassword,"0"),
				(PrefName.DomainLoginPath,""),(PrefName.DefaultUserGroup,"0"));
			SignInWith(EnumPermType.SecurityAdmin,EnumPermType.Setup);
		}

		[TestCleanup]
		public void TestCleanup() {
			_prefsFor?.Dispose();
		}

		private void SignInWith(params EnumPermType[] arrayPermTypes) {
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(arrayPermTypes));
			Mark();
		}

		///<summary>From here on, the test looks at what is logged.</summary>
		private void Mark() {
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
		}

		private static void SetChecked(object window,string field,bool isChecked) {
			AccessRig.Get<OpenPmsDental.UI.CheckBox>(window,field).Checked=isChecked;
		}

		#region Global Security (13, 19)
		private static List<string> SaveGlobalSecurity(Action<FormGlobalSecurity>? actionChange=null) {
			return AccessRig.Run(() => {
				using FormGlobalSecurity formGlobalSecurity=new FormGlobalSecurity();
				AccessRig.Call(formGlobalSecurity,"FormGlobalSecurity_Load");
				actionChange?.Invoke(formGlobalSecurity);
				AccessRig.Call(formGlobalSecurity,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formGlobalSecurity.DialogResult);
			});
		}

		[TestMethod]
		public void GlobalSecurity_NothingChanged_WritesNothing() {
			SaveGlobalSecurity();//the first save may add rows the database did not have
			ScratchDb.SetPrefRaw("BackupReminderLastDateRun","2026-11-01");
			Mark();
			int count=AccessRig.CountPrefSignals(() => SaveGlobalSecurity());
			Assert.AreEqual(new DateTime(2026,11,1),PIn.Date(ScratchDb.GetPrefRaw("BackupReminderLastDateRun")),"The monthly reminder is not put off.");
			Assert.AreEqual(0,count);
			Assert.AreEqual(0,AccessRig.LogTexts(_securityLogNum).Count);
		}

		[TestMethod]
		public void GlobalSecurity_StrongPasswordsTurnedOn_ReachesTheOtherComputers() {
			SaveGlobalSecurity();
			ScratchDb.SetPrefRaw("BackupReminderLastDateRun",POut.Date(DateTime.Today,false));//so that this date is no change either
			int count=AccessRig.CountPrefSignals(() => SaveGlobalSecurity(x => SetChecked(x,"checkPasswordsMustBeStrong",true)));
			Assert.AreEqual("1",ScratchDb.GetPrefRaw("PasswordsMustBeStrong"));
			Assert.AreEqual(1,count);
		}

		[TestMethod]
		public void GlobalSecurity_StrongPasswordsTurnedOff_ForgetsTheUsersMarks() {
			ScratchDb.SetPrefRaw("PasswordsMustBeStrong","1");
			Userod userod=AccessRig.NewUser(actionFill:x => x.PasswordIsStrong=true);
			int count=AccessRig.CountPrefSignals(() => SaveGlobalSecurity(x => SetChecked(x,"checkPasswordsMustBeStrong",false)));
			Assert.AreEqual("0",AccessRig.UserValue("PasswordIsStrong",userod.UserNum));
			Assert.AreEqual(1,count);
		}

		[TestMethod]
		public void GlobalSecurity_EachChange_IsLogged() {
			SaveGlobalSecurity(x => {
				SetChecked(x,"checkPasswordsMustBeStrong",true);
				SetChecked(x,"checkBadgeLogIn",true);
				AccessRig.Get<Control>(x,"textLogOffAfterMinutes").Text="15";
				AccessRig.Get<Control>(x,"textDomainLoginPath").Text="LDAP://DC=example,DC=local";
			});
			List<string> listTexts=AccessRig.LogTexts(_securityLogNum);
			string texts=string.Join("\r\n",listTexts);
			CollectionAssert.Contains(listTexts,"Passwords must be strong (PasswordsMustBeStrong) changed from 'off' to 'on'.",texts);
			CollectionAssert.Contains(listTexts,"When logging in with a badge, require a password (SecurityBadgesRequirePassword) changed from 'off' to 'on'.",texts);
			CollectionAssert.Contains(listTexts,"Automatic logoff time in minutes (SecurityLogOffAfterMinutes) changed from '0' to '15'.",texts);
			CollectionAssert.Contains(listTexts,"Domain Path (DomainLoginPath) changed from 'blank' to 'LDAP://DC=example,DC=local'.",texts);
		}

		[TestMethod]
		public void GlobalSecurity_BackupReminder_FollowsItsBox() {
			SaveGlobalSecurity(x => SetChecked(x,"checkDisableBackupReminder",true));
			Assert.AreEqual(DateTime.MaxValue.AddMonths(-1).Date,PIn.Date(ScratchDb.GetPrefRaw("BackupReminderLastDateRun")).Date);
			SaveGlobalSecurity(x => SetChecked(x,"checkDisableBackupReminder",false));
			Assert.AreEqual(DateTime.Today,PIn.Date(ScratchDb.GetPrefRaw("BackupReminderLastDateRun")).Date);
		}
		#endregion Global Security (13, 19)

		#region Preferences, Enterprise - General (7)
		private static void SaveEnterpriseGeneral(Action<UserControlEnterpriseGeneral>? actionChange=null) {
			AccessRig.Run(() => {
				using UserControlEnterpriseGeneral userControlEnterpriseGeneral=new UserControlEnterpriseGeneral();
				userControlEnterpriseGeneral.FillEnterpriseGeneral();
				actionChange?.Invoke(userControlEnterpriseGeneral);
				Assert.IsTrue(userControlEnterpriseGeneral.SaveEnterpriseGeneral());
			});
		}

		private static void ChangeSecuritySettings(UserControlEnterpriseGeneral userControlEnterpriseGeneral) {
			SetChecked(userControlEnterpriseGeneral,"checkPasswordsMustBeStrong",true);
			SetChecked(userControlEnterpriseGeneral,"checkPasswordsStrongIncludeSpecial",true);
			SetChecked(userControlEnterpriseGeneral,"checkPasswordsWeakChangeToStrong",true);
			SetChecked(userControlEnterpriseGeneral,"checkSecurityLockIncludesAdmin",true);
			SetChecked(userControlEnterpriseGeneral,"checkUserNameManualEntry",true);
			AccessRig.Get<Control>(userControlEnterpriseGeneral,"textSecurityLogOffAfterMinutes").Text="15";
			SetChecked(userControlEnterpriseGeneral,"checkEnterpriseCommlogOmitDefaults",true);
		}

		private static readonly PrefName[] _arrayPrefNames=new[] { PrefName.PasswordsMustBeStrong,PrefName.PasswordsStrongIncludeSpecial,PrefName.PasswordsWeakChangeToStrong,
			PrefName.SecurityLockIncludesAdmin,PrefName.UserNameManualEntry,PrefName.SecurityLogOffAfterMinutes };

		[TestMethod]
		public void EnterpriseGeneral_WithoutSecurityAdmin_ChangesNoSecuritySetting() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EnterpriseCommlogOmitDefaults,"0"));
			SignInWith(EnumPermType.Setup);
			SaveEnterpriseGeneral(ChangeSecuritySettings);
			foreach(PrefName prefName in _arrayPrefNames) {
				Assert.AreEqual("0",ScratchDb.GetPrefRaw(prefName.ToString()),prefName.ToString());
			}
			Assert.AreEqual("1",ScratchDb.GetPrefRaw("EnterpriseCommlogOmitDefaults"),"The page's other settings are saved.");
		}

		[TestMethod]
		public void EnterpriseGeneral_WithSecurityAdmin_SavesAndLogsThem() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EnterpriseCommlogOmitDefaults,"0"));
			SaveEnterpriseGeneral(ChangeSecuritySettings);
			foreach(PrefName prefName in _arrayPrefNames) {
				Assert.AreNotEqual("0",ScratchDb.GetPrefRaw(prefName.ToString()),prefName.ToString());
			}
			List<string> listTextsAdmin=AccessRig.LogTexts(_securityLogNum);
			List<string> listTextsGlobal=AccessRig.LogTexts(_securityLogNum,EnumPermType.SecurityGlobal);
			foreach(PrefName prefName in _arrayPrefNames) {
				List<string> listTexts=prefName==PrefName.SecurityLockIncludesAdmin ? listTextsGlobal : listTextsAdmin;//as the Global Lock window logs it
				Assert.AreEqual(1,listTexts.Count(x => x.Contains("("+prefName+") changed from")),prefName+"\r\n"+string.Join("\r\n",listTexts));
			}
			Assert.AreEqual(1,listTextsGlobal.Count);
		}

		[TestMethod]
		public void EnterpriseGeneral_StrongPasswordsTurnedOff_ForgetsTheUsersMarks() {
			ScratchDb.SetPrefRaw("PasswordsMustBeStrong","1");
			Userod userod=AccessRig.NewUser(actionFill:x => x.PasswordIsStrong=true);
			SaveEnterpriseGeneral(x => SetChecked(x,"checkPasswordsMustBeStrong",false));
			Assert.AreEqual("0",ScratchDb.GetPrefRaw("PasswordsMustBeStrong"));
			Assert.AreEqual("0",AccessRig.UserValue("PasswordIsStrong",userod.UserNum));
		}
		#endregion Preferences, Enterprise - General (7)

		#region Kiosk Manager (26)
		private static void OpenKioskManager(string? typed,out string shown) {
			string shownNow="";
			AccessRig.Run(() => {
				using FormTerminalManager formTerminalManager=new FormTerminalManager(isSetupMode:true);
				AccessRig.Call(formTerminalManager,"FormTerminalManager_Load");
				Control textPassword=AccessRig.Get<Control>(formTerminalManager,"textPassword");
				shownNow=textPassword.Text;
				if(typed!=null) {
					textPassword.Text=typed;
				}
				AccessRig.Call(formTerminalManager,"butSave_Click");
				AccessRig.Call(formTerminalManager,"FormTerminalManager_FormClosing");
			});
			shown=shownNow;
		}

		[TestMethod]
		public void KioskManager_WithoutSetup_NeitherShowsNorChangesTheClosingPassword() {
			SignInWith(EnumPermType.AppointmentsModule);
			OpenKioskManager("kiosk-2",out string shown);
			Assert.AreEqual("kiosk-1",ScratchDb.GetPrefRaw("TerminalClosePassword"));
			Assert.AreEqual("",shown);
		}

		[TestMethod]
		public void KioskManager_WithSetup_ShowsAndChangesIt() {
			SignInWith(EnumPermType.Setup);
			OpenKioskManager("kiosk-2",out string shown);
			Assert.AreEqual("kiosk-1",shown);
			Assert.AreEqual("kiosk-2",ScratchDb.GetPrefRaw("TerminalClosePassword"));
			OpenKioskManager(null,out _);
			Assert.AreEqual("kiosk-2",ScratchDb.GetPrefRaw("TerminalClosePassword"));
		}
		#endregion Kiosk Manager (26)
	}
}
