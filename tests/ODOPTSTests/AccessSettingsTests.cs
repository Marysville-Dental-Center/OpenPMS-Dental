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

		///<summary>The page showed 1/1/0001 and 0 when there is no lock, until Change was pressed.</summary>
		[TestMethod]
		public void EnterpriseGeneral_WithoutALock_ShowsNoDateAndNoDays() {
			foreach((string date,string days,string shown) in new[] { ("0001-01-01","0","|"),("2026-03-04","0",new DateTime(2026,3,4).ToShortDateString()+"|"),("0001-01-01","30","|30") }) {
				using PrefsFor prefsFor=new PrefsFor((PrefName.SecurityLockDate,date),(PrefName.SecurityLockDays,days));
				AccessRig.Run(() => {
					using UserControlEnterpriseGeneral userControlEnterpriseGeneral=new UserControlEnterpriseGeneral();
					userControlEnterpriseGeneral.FillEnterpriseGeneral();
					Assert.AreEqual(shown,AccessRig.Get<Control>(userControlEnterpriseGeneral,"textSecurityLockDate").Text+"|"+AccessRig.Get<Control>(userControlEnterpriseGeneral,"textSecurityLockDays").Text);
				});
			}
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

		#region The global lock, set by the Central Manager
		private static void AssertEnterpriseLock(UserControlEnterpriseGeneral userControlEnterpriseGeneral,bool isEnabled,bool isLabelVisible) {
			Assert.AreEqual((isEnabled,isEnabled,isLabelVisible),(AccessRig.Get<Control>(userControlEnterpriseGeneral,"butChange").Enabled,
				AccessRig.Get<Control>(userControlEnterpriseGeneral,"checkSecurityLockIncludesAdmin").Enabled,AccessRig.Get<Control>(userControlEnterpriseGeneral,"labelGlobalDateLockDisabled").Visible));
		}

		///<summary>The page is filled more than once: what is off follows the setting and the user of each time.</summary>
		[TestMethod]
		public void EnterpriseGeneral_UnderTheCentralLock_TheLockIsOff() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.CentralManagerSecurityLock,"1"));
			AccessRig.Run(() => {
				using UserControlEnterpriseGeneral userControlEnterpriseGeneral=new UserControlEnterpriseGeneral();
				userControlEnterpriseGeneral.FillEnterpriseGeneral();
				AssertEnterpriseLock(userControlEnterpriseGeneral,false,true);
				ScratchDb.SetPrefRaw("CentralManagerSecurityLock","0");
				userControlEnterpriseGeneral.FillEnterpriseGeneral();
				AssertEnterpriseLock(userControlEnterpriseGeneral,true,false);
				Userod userod=Security.CurUser;
				SignInWith(EnumPermType.Setup);
				userControlEnterpriseGeneral.FillEnterpriseGeneral();
				AssertEnterpriseLock(userControlEnterpriseGeneral,false,false);
				Security.CurUser=userod;
				userControlEnterpriseGeneral.FillEnterpriseGeneral();
				AssertEnterpriseLock(userControlEnterpriseGeneral,true,false);
			});
		}

		///<summary>Also when the central lock comes while the page is open.</summary>
		[TestMethod]
		public void EnterpriseGeneral_UnderTheCentralLock_SavesEverythingButTheLock() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.CentralManagerSecurityLock,"0"));
			SaveEnterpriseGeneral(x => {
				ChangeSecuritySettings(x);
				ScratchDb.SetPrefRaw("CentralManagerSecurityLock","1");
			});
			Assert.AreEqual("0",ScratchDb.GetPrefRaw("SecurityLockIncludesAdmin"));
			Assert.AreEqual("1",ScratchDb.GetPrefRaw("PasswordsMustBeStrong"));
			Assert.AreEqual(0,AccessRig.LogTexts(_securityLogNum,EnumPermType.SecurityGlobal).Count);
		}

		[TestMethod]
		public void SecurityLock_UnderTheCentralLock_SavesNothing_AndSaysWhy() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.CentralManagerSecurityLock,"0"),(PrefName.SecurityLockDate,"0001-01-01"),(PrefName.SecurityLockDays,"0"));
			List<string> listMessages=AccessRig.Run(() => {
				using FormSecurityLock formSecurityLock=new FormSecurityLock();
				AccessRig.Call(formSecurityLock,"FormSecurityLock_Load");
				AccessRig.Get<Control>(formSecurityLock,"textDays").Text="30";
				SetChecked(formSecurityLock,"checkAdmin",true);
				DataCore.NonQ("UPDATE preference SET ValueString='1' WHERE PrefName='CentralManagerSecurityLock'");//from the Central Manager, not in this computer's cache yet
				AccessRig.Call(formSecurityLock,"butSave_Click");
				Assert.AreEqual(DialogResult.None,formSecurityLock.DialogResult);
			});
			Assert.AreEqual(("0","0","0001-01-01"),(ScratchDb.GetPrefRaw("SecurityLockDays"),ScratchDb.GetPrefRaw("SecurityLockIncludesAdmin"),ScratchDb.GetPrefRaw("SecurityLockDate")));
			Assert.AreEqual(1,listMessages.Count);
			StringAssert.Contains(listMessages[0],"Central Management Tool");
		}

		[TestMethod]
		public void GlobalSecurity_UnderTheCentralLock_TheLockIsOff() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.CentralManagerSecurityLock,"1"),(PrefName.SecurityLockDays,"30"),(PrefName.SecurityLockDate,"2026-11-30"));
			SaveGlobalSecurity(x => {
				Assert.IsFalse(AccessRig.Get<Control>(x,"butChange").Enabled);
				AccessRig.Get<Control>(x,"textDaysLock").Text="";
				AccessRig.Get<Control>(x,"textDateLock").Text="";
			});
			Assert.AreEqual(("30","2026-11-30","0"),(ScratchDb.GetPrefRaw("SecurityLockDays"),ScratchDb.GetPrefRaw("SecurityLockDate"),ScratchDb.GetPrefRaw("SecurityLockIncludesAdmin")));
		}
		#endregion The global lock, set by the Central Manager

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
