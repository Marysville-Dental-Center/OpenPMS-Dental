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

		///<summary>docs/specs/api-reads.md, 8.6: the rules for passwords are not there and not changed; domain login has no switch and is stored as on, for the service asks what is stored.</summary>
		[TestMethod]
		public void WindowsAccountsOnly_TheRulesForPasswordsStayAsTheyAre() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.PasswordsMustBeStrong,"1"),(PrefName.PasswordsStrongIncludeSpecial,"1"),(PrefName.PasswordsWeakChangeToStrong,"0"),
				(PrefName.DomainLoginEnabled,"0"),(PrefName.DomainLoginPath,"LDAP://DC=example,DC=local"));
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			try {
				bool isShown=false;
				AccessRig.Run(() => {//shown: before that a window's controls can't be moved
					using FormGlobalSecurity formGlobalSecurity=new FormGlobalSecurity();
					formGlobalSecurity.ShowDialog();
				},actionWindow:form => {
					if(!(form is FormGlobalSecurity)) {
						return;
					}
					isShown=true;
					Control Find(string name) => AccessRig.Get<Control>(form,name);
					Assert.AreEqual(Find("checkPasswordsMustBeStrong").Top,Find("checkUserNameManualEntry").Top,"What stands below moves up.");
					Assert.AreEqual(Find("checkDomainLoginEnabled").Top,Find("textDomainLoginPath").Top);
					Assert.IsTrue(Find("groupBox1").Bottom<Find("groupBox2").Top);
					Assert.IsTrue(Find("groupBox2").Bottom<Find("checkAuditPatientSelected").Top);
					Assert.IsFalse(AccessRig.Get<TextBox>(form,"textDomainLoginPath").ReadOnly);
				});
				Assert.IsTrue(isShown);
				SaveGlobalSecurity();
				Assert.IsTrue(DomainLogin.IsEnabled());
			}
			finally {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			}
			Assert.AreEqual("1|1|0|1",string.Join("|",new[] { PrefName.PasswordsMustBeStrong,PrefName.PasswordsStrongIncludeSpecial,PrefName.PasswordsWeakChangeToStrong,PrefName.DomainLoginEnabled }
				.Select(x => ScratchDb.GetPrefRaw(x.ToString()))));
		}

		#region The path of the domain
		private const string PATH="LDAP://DC=example,DC=local";
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private const string LEFT="as it was";
		private const string GUID_OTHER="5f0c2a7e-1111-4c3b-9d2e-000000000002";

		///<summary>Two paths of the practice's domain, one of another domain, and nothing at the others.</summary>
		private sealed class DirectoryOfPaths:IDomainDirectory {
			public string GetDomainObjectGuid(string ldapPath) {
				switch(ldapPath) {
					case PATH:
					case "LDAP://server2/DC=example,DC=local":
						return GUID;
					case "LDAP://OU=Staff,DC=example,DC=local":
						return GUID_OTHER;
					default:
						throw new InvalidOperationException("The server is not operational.");
				}
			}

			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) => throw new InvalidOperationException();
			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) => throw new InvalidOperationException();
			public List<DirectoryAccount> GetAccounts(string ldapPath) => throw new InvalidOperationException();
			public string GetDistinguishedName(string ldapPath) => throw new InvalidOperationException();
			public string GetDefaultNamingContext() => throw new InvalidOperationException();
		}

		///<summary>Types a path and saves, with Windows accounts only. What was said, and whether the window closed.</summary>
		private static (string message,bool isSaved) SavePath(string path,DialogResult dialogResult) {
			bool isSaved=false;
			List<string> listMessages=AccessRig.Run(() => {
				using FormGlobalSecurity formGlobalSecurity=new FormGlobalSecurity();
				AccessRig.Call(formGlobalSecurity,"FormGlobalSecurity_Load");
				AccessRig.Get<Control>(formGlobalSecurity,"textDomainLoginPath").Text=path;
				AccessRig.Call(formGlobalSecurity,"butSave_Click");
				isSaved=formGlobalSecurity.DialogResult==DialogResult.OK;
			},new[] { DialogResult.OK,dialogResult });
			return (string.Join("|",listMessages),isSaved);
		}

		private static string GetStoredDomain() {
			return ScratchDb.GetPrefRaw("DomainLoginPath")+" "+ScratchDb.GetPrefRaw("DomainObjectGuid");
		}

		///<summary>With Windows accounts only, an empty path, one that leads nowhere or one of another domain kept everybody out from the next sign-in on, administrators too.</summary>
		[TestMethod]
		public void WindowsAccountsOnly_AWrongPathOfTheDomain_KeepsNobodyOut() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"1"),(PrefName.DomainLoginPath,PATH),(PrefName.DomainObjectGuid,GUID));
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			DomainLogin.Directory=new DirectoryOfPaths();
			try {
				(string message,bool isSaved)=SavePath("",DialogResult.Yes);
				StringAssert.Contains(message,"The domain path can't be empty");
				Assert.IsFalse(isSaved);
				(message,isSaved)=SavePath("LDAP://DC=exmaple,DC=local",DialogResult.Yes);
				StringAssert.Contains(message,"No domain answers at this path");
				StringAssert.Contains(message,"The server is not operational.");
				Assert.IsFalse(isSaved);
				(message,isSaved)=SavePath("LDAP://OU=Staff,DC=example,DC=local",DialogResult.No);
				StringAssert.Contains(message,"no administrator is linked to a Windows account of it");
				StringAssert.Contains(message,"link at least one administrator");
				Assert.IsFalse(isSaved);
				Assert.AreEqual(PATH+" "+GUID,GetStoredDomain(),"Nothing was stored.");
				Assert.AreEqual(("",true),SavePath(PATH,DialogResult.No),"Not another path: nothing is asked, not even the domain.");
				Assert.AreEqual(("",true),SavePath(" LDAP://server2/DC=example,DC=local ",DialogResult.No),"The same domain by another server.");
				Assert.AreEqual("LDAP://server2/DC=example,DC=local "+GUID,GetStoredDomain());
			}
			finally {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
				DomainLogin.Directory=null;
			}
		}

		private sealed class DirectoryOfThisComputer:IDomainDirectory {
			public string NamingContext="DC=example,DC=local";
			public string GetDomainObjectGuid(string ldapPath) => ldapPath==PATH ? GUID : throw new InvalidOperationException("The server is not operational.");
			public string GetDefaultNamingContext() => NamingContext!="" ? NamingContext : throw new System.Runtime.InteropServices.COMException("The specified domain either does not exist or could not be contacted.");
			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) => throw new InvalidOperationException();
			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) => throw new InvalidOperationException();
			public List<DirectoryAccount> GetAccounts(string ldapPath) => throw new InvalidOperationException();
			public string GetDistinguishedName(string ldapPath) => throw new InvalidOperationException();
		}

		///<summary>On a computer without a domain, or while its server is away, the offer to fill in the current domain ended in an unhandled error.</summary>
		[TestMethod]
		public void TheOfferOfTheCurrentDomain_WithoutADomain_SaysSo_AndFillsInNothing() {
			try {
				foreach((string namingContext,string path,string message) in new[] { ("",LEFT,"could not be contacted"),("DC=away,DC=local",LEFT,"The server is not operational."),("DC=example,DC=local",PATH,"") }) {
					DomainLogin.Directory=new DirectoryOfThisComputer { NamingContext=namingContext };
					List<string> listMessages=AccessRig.Run(() => {
						using FormGlobalSecurity formGlobalSecurity=new FormGlobalSecurity();
						Control textPath=AccessRig.Get<Control>(formGlobalSecurity,"textDomainLoginPath");
						textPath.Text=LEFT;
						AccessRig.Call(formGlobalSecurity,"OfferDomainPath");
						Assert.AreEqual(path,textPath.Text);
					});
					Assert.AreEqual(message=="" ? 1 : 2,listMessages.Count,string.Join("|",listMessages));
					StringAssert.Contains(listMessages.Last(),message);
				}
			}
			finally {
				DomainLogin.Directory=null;
			}
		}

		///<summary>A practice that moves to another domain can still say so.</summary>
		[TestMethod]
		public void WindowsAccountsOnly_AnotherDomain_IsSavedAfterAQuestion() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"1"),(PrefName.DomainLoginPath,PATH),(PrefName.DomainObjectGuid,GUID));
			AccessRig.NewUser("Synthetic-1",x => x.DomainUser=GUID_OTHER+"\\jsmith",AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			DomainLogin.Directory=new DirectoryOfPaths();
			try {
				(string message,bool isSaved)=SavePath("LDAP://OU=Staff,DC=example,DC=local",DialogResult.Yes);
				StringAssert.Contains(message,"can't sign in until they are linked again");
				Assert.IsFalse(message.Contains("no administrator"),message);
				Assert.IsTrue(isSaved);
				Assert.AreEqual("LDAP://OU=Staff,DC=example,DC=local "+GUID_OTHER,GetStoredDomain());
			}
			finally {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
				DomainLogin.Directory=null;
				DataCore.NonQ("UPDATE userod SET DomainUser=''");
				Userods.RefreshCache();
			}
		}
		#endregion The path of the domain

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

		///<summary>The settings that were in Preferences, Enterprise - General as well (SETTINGS-PLACES), and "Lock includes administrators" in the window of Change.</summary>
		[TestMethod]
		public void GlobalSecurity_SavesAndLogsEachSettingOfTheSignIn() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.CentralManagerSecurityLock,"0"));
			PrefName[] arrayPrefNames=new[] { PrefName.PasswordsMustBeStrong,PrefName.PasswordsStrongIncludeSpecial,PrefName.PasswordsWeakChangeToStrong,PrefName.UserNameManualEntry,
				PrefName.SecurityLogOffAfterMinutes };
			SaveGlobalSecurity(x => {
				SetChecked(x,"checkPasswordsMustBeStrong",true);
				SetChecked(x,"checkPasswordsStrongIncludeSpecial",true);
				SetChecked(x,"checkPasswordForceWeakToStrong",true);
				SetChecked(x,"checkUserNameManualEntry",true);
				AccessRig.Get<Control>(x,"textLogOffAfterMinutes").Text="15";
			});
			List<string> listTexts=AccessRig.LogTexts(_securityLogNum);
			foreach(PrefName prefName in arrayPrefNames) {
				Assert.AreNotEqual("0",ScratchDb.GetPrefRaw(prefName.ToString()),prefName.ToString());
				Assert.AreEqual(1,listTexts.Count(x => x.Contains("("+prefName+") changed from")),prefName+"\r\n"+string.Join("\r\n",listTexts));
			}
			AccessRig.Run(() => {
				using FormSecurityLock formSecurityLock=new FormSecurityLock();
				AccessRig.Call(formSecurityLock,"FormSecurityLock_Load");
				SetChecked(formSecurityLock,"checkAdmin",true);
				AccessRig.Call(formSecurityLock,"butSave_Click");
			});
			Assert.AreEqual("1",ScratchDb.GetPrefRaw("SecurityLockIncludesAdmin"));
			Assert.AreEqual(1,AccessRig.LogTexts(_securityLogNum,EnumPermType.SecurityGlobal).Count(x => x.Contains("Lock includes administrators changed from 'False' to 'True'")),"As the Global Lock window has always logged it.");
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

		#endregion Preferences, Enterprise - General (7)

		#region The global lock, set by the Central Manager
		private static void AssertEnterpriseLock(UserControlEnterpriseGeneral userControlEnterpriseGeneral,bool isEnabled,bool isLabelVisible) {
			Assert.AreEqual((isEnabled,isLabelVisible),(AccessRig.Get<Control>(userControlEnterpriseGeneral,"butChange").Enabled,
				AccessRig.Get<Control>(userControlEnterpriseGeneral,"labelGlobalDateLockDisabled").Visible));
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
