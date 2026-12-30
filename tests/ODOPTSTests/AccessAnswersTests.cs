// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md): start passwords, blank passwords, whole badge numbers and the age of the Audit Trail's entries that may be
// deleted. On this run's scratch database (ScratchDb) with made-up users; the windows are driven unseen (AccessRig).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class AccessAnswersTests {
		private static readonly DateTime _dateOld=new DateTime(2019,3,4);
		private long _securityLogNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			DataCore.NonQ("UPDATE userod SET BadgeId=''");//the other tests' badges
			SignInWith(EnumPermType.SecurityAdmin,EnumPermType.Setup,EnumPermType.Backup);
		}

		private void SignInWith(params EnumPermType[] arrayPermTypes) {
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(arrayPermTypes));
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
		}

		private static bool CanLogOn(string userName,string password) {
			return Userods.CheckUserAndPassword(userName,password,isEcw:false,hasExceptions:false)!=null;
		}

		#region Start passwords (1)
		///<summary>What the window with the start passwords says, one text for each time it opens; and what a Create Password window is answered with.</summary>
		private static List<string> RunAndRead(Action action,string? typed=null) {
			List<string> listTexts=new List<string>();
			AccessRig.Run(action,actionWindow:form => {
				if(form is CodeBase.MsgBoxCopyPaste msgBoxCopyPaste) {
					listTexts.Add(msgBoxCopyPaste.textMain.Text);
					return;//the rig closes it
				}
				if(form is FormUserPassword) {
					AccessRig.Get<Control>(form,"textPassword").Text=typed??"";
					AccessRig.Call(form,"butSave_Click");
				}
			});
			return listTexts;
		}

		///<summary>The user has the start password the window showed, must change it, and nothing else knows it.</summary>
		private void AssertStartPassword(string userName,List<string> listTexts) {
			Assert.AreEqual(1,listTexts.Count,"The window opens once.");
			Match match=Regex.Match(listTexts[0],"^"+Regex.Escape(userName)+@": +(\S+)\s*$",RegexOptions.Multiline);
			Assert.IsTrue(match.Success,"No start password for the user.");
			string password=match.Groups[1].Value;
			Assert.IsTrue(password.Length>=10);
			Assert.AreEqual("",Userods.IsPasswordStrong(password),"Strong whatever the settings.");
			Userod userod=Userods.GetUserByNameNoCache(userName);
			Assert.IsTrue(userod.IsPasswordResetRequired);
			Assert.IsTrue(userod.PasswordIsStrong);
			Assert.IsTrue(CanLogOn(userName,password));
			Assert.IsFalse(CanLogOn(userName,""));
			Assert.IsFalse(CanLogOn(userName,userName));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE LogText LIKE '%"+POut.String(password)+"%'"));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM userod WHERE Password LIKE '%"+POut.String(password)+"%'"));
		}

		[TestMethod]
		public void NewUser_WithoutATypedPassword_GetsAStartPassword() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.PasswordsMustBeStrong,"1"),(PrefName.PasswordsStrongIncludeSpecial,"1"));
			string userName=AccessRig.NewName("new");
			AssertStartPassword(userName,RunAndRead(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(new Userod()) { IsNew=true };
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userName;
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			}));
		}

		[TestMethod]
		public void NewUser_WithATypedPassword_HasThatOne() {
			string userName=AccessRig.NewName("new");
			List<string> listTexts=RunAndRead(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(new Userod()) { IsNew=true };
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userName;
				AccessRig.Call(formUserEdit,"butPassword_Click");
				AccessRig.Call(formUserEdit,"butSave_Click");
			},"Synthetic-3");
			Assert.AreEqual(0,listTexts.Count);
			Assert.IsTrue(CanLogOn(userName,"Synthetic-3"));
			Assert.IsFalse(Userods.GetUserByNameNoCache(userName).IsPasswordResetRequired);
		}

		[TestMethod]
		public void AddUser_WithoutSecurityAdmin_GetsAStartPassword() {
			long userGroupNum=AccessRig.NewGroup();
			SignInWith(EnumPermType.AddNewUser);
			using PrefsFor prefsFor=new PrefsFor((PrefName.DefaultUserGroup,POut.Long(userGroupNum)));
			string userName=AccessRig.NewName("new");
			AssertStartPassword(userName,RunAndRead(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(new Userod(),isFromAddUser:true) { IsNew=true };
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userName;
				AccessRig.Call(formUserEdit,"butSave_Click");
			}));
		}

		[TestMethod]
		public void EditUser_AnEmptyPassword_BecomesAStartPassword() {
			Userod userod=AccessRig.NewUser("");
			AssertStartPassword(userod.UserName,RunAndRead(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(userod);
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Call(formUserEdit,"butPassword_Click");
				AccessRig.Call(formUserEdit,"butSave_Click");
			}));
		}

		[TestMethod]
		public void CopiedUser_AnEmptyPassword_BecomesAStartPassword() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			List<string> listTexts=RunAndRead(() => {
				using FormSecurity formSecurity=new FormSecurity();
				AccessRig.Call(formSecurity,"UserControlSecurityTabs_CopyUserClick",null,new SecurityEventArgs(userod));
			});
			AssertStartPassword(userod.UserName+"(Copy)",listTexts);
		}

		[TestMethod]
		public void UsersForProviders_GetStartPasswords_InOneList() {
			List<string> listNames=new List<string>();
			for(int i=0;i<2;i++) {
				listNames.Add(AccessRig.NewName("L"));
				ProviderT.CreateProvider(AccessRig.NewName("P"),"",listNames[i]);
			}
			Providers.RefreshCache();
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"1"));
			List<string> listTexts=RunAndRead(() => {
				using FormProviderSetup formProviderSetup=new FormProviderSetup();
				AccessRig.Call(formProviderSetup,"FormProviderSetup_Load");
				AccessRig.Call(formProviderSetup,"RefreshTable",0);
				AccessRig.Call(formProviderSetup,"FillGrid",false);
				OpenPmsDental.UI.GridOD gridMain=AccessRig.Get<OpenPmsDental.UI.GridOD>(formProviderSetup,"gridMain");
				gridMain.SetAll(false);
				for(int i=0;i<gridMain.ListGridRows.Count;i++) {
					if(listNames.Contains(((Provider)gridMain.ListGridRows[i].Tag).LName)) {
						gridMain.SetSelected(i,true);
					}
				}
				AccessRig.Call(formProviderSetup,"butCreateUsers_Click");
			});
			foreach(string name in listNames) {
				AssertStartPassword(name,listTexts);
			}
		}

		[TestMethod]
		public void NewStudentAndInstructor_WithoutATypedPassword_GetStartPasswords() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"),(PrefName.SecurityGroupForStudents,POut.Long(AccessRig.NewGroup())),
				(PrefName.SecurityGroupForInstructors,POut.Long(AccessRig.NewGroup())));
			SchoolClasses.Insert(new SchoolClass { GradYear=2032,Descript=AccessRig.NewName("Class ") });
			SchoolClasses.RefreshCache();
			string userNameStudent=AccessRig.NewName("student");
			AssertStartPassword(userNameStudent,RunAndRead(() => {
				using FormProvStudentEdit formProvStudentEdit=new FormProvStudentEdit { ProviderStudent=new Provider { IsNew=true,FName="Sam",LName="Student" } };
				AccessRig.Call(formProvStudentEdit,"FormProvStudentEdit_Load");
				AccessRig.Get<Control>(formProvStudentEdit,"textAbbr").Text=AccessRig.NewName("S");
				AccessRig.Get<Control>(formProvStudentEdit,"textUserName").Text=userNameStudent;
				AccessRig.Call(formProvStudentEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formProvStudentEdit.DialogResult);
			}));
			string userNameInstructor=AccessRig.NewName("instructor");
			AssertStartPassword(userNameInstructor,RunAndRead(() => {
				using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=new Provider { IsNew=true,IsInstructor=true,FName="Ira",LName="Instructor" },IsNew=true };
				AccessRig.Call(formProvEdit,"FormProvEdit_Load");
				AccessRig.Get<Control>(formProvEdit,"textAbbr").Text=AccessRig.NewName("I");
				AccessRig.Get<Control>(formProvEdit,"textUserName").Text=userNameInstructor;
				AccessRig.Call(formProvEdit,"butSave_Click");
			}));
		}

		private static bool IsShownItself(Control control) {//also while its window is not shown
			MethodInfo methodInfo=typeof(Control).GetMethod("GetState",BindingFlags.Instance|BindingFlags.NonPublic)!;
			return (bool)methodInfo.Invoke(control,new[] { Enum.ToObject(methodInfo.GetParameters()[0].ParameterType,2) })!;
		}

		///<summary>The user can be saved and has a password that nobody was told, asks for none, and has to change none.</summary>
		private static void AssertNoPassword(string userName,List<string> listTexts) {
			Assert.AreEqual(0,listTexts.Count,"No start password is shown.");
			Userod userod=Userods.GetUserByNameNoCache(userName);
			Assert.IsFalse(userod.IsPasswordResetRequired);
			Assert.IsFalse(CanLogOn(userName,""));
			Assert.IsFalse(CanLogOn(userName,userName));
		}

		///<summary>docs/specs/api-reads.md, 8.6: with Windows accounts only no window asks for a password or shows one: Edit User, Copy User, Create Users, Edit Provider, Student Edit.</summary>
		[TestMethod]
		public void WindowsAccountsOnly_NoWindowHasAPassword() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"),(PrefName.SecurityGroupForStudents,POut.Long(AccessRig.NewGroup())),
				(PrefName.SecurityGroupForInstructors,POut.Long(AccessRig.NewGroup())),(PrefName.DomainLoginEnabled,"0"));
			SchoolClasses.Insert(new SchoolClass { GradYear=2032,Descript=AccessRig.NewName("Class ") });
			SchoolClasses.RefreshCache();
			string lName=AccessRig.NewName("L");
			ProviderT.CreateProvider(AccessRig.NewName("P"),"",lName);
			Providers.RefreshCache();
			Userod userodToCopy=AccessRig.NewUser("Synthetic-1");
			string userName=AccessRig.NewName("new");
			string userNameStudent=AccessRig.NewName("student");
			string userNameInstructor=AccessRig.NewName("instructor");
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			try {
				bool isShown=false;
				AccessRig.Run(() => {//shown: before that a window's controls can't be moved
					using FormUserEdit formUserEdit=new FormUserEdit(new Userod()) { IsNew=true };
					formUserEdit.ShowDialog();
				},actionWindow:form => {
					if(form is FormUserEdit) {
						isShown=true;
						Assert.AreEqual(AccessRig.Get<Control>(form,"butPassword").Location,AccessRig.Get<Control>(form,"butUnlock").Location,"No gap is left.");
						Assert.AreEqual(AccessRig.Get<Control>(form,"checkRequireReset").Location,AccessRig.Get<Control>(form,"checkIsHidden").Location);
					}
				});
				Assert.IsTrue(isShown);
				AssertNoPassword(userName,RunAndRead(() => {
					using FormUserEdit formUserEdit=new FormUserEdit(new Userod()) { IsNew=true };
					AccessRig.Call(formUserEdit,"FormUserEdit_Load");
					Assert.IsFalse(IsShownItself(AccessRig.Get<Control>(formUserEdit,"butPassword")));
					Assert.IsFalse(IsShownItself(AccessRig.Get<Control>(formUserEdit,"checkRequireReset")));
					Assert.IsTrue(IsShownItself(AccessRig.Get<Control>(formUserEdit,"textDomainUser")),"The account is the way in.");
					AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userName;
					AccessRig.Call(formUserEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
				}));
				AssertNoPassword(userodToCopy.UserName+"(Copy)",RunAndRead(() => {
					using FormSecurity formSecurity=new FormSecurity();
					AccessRig.Call(formSecurity,"UserControlSecurityTabs_CopyUserClick",null,new SecurityEventArgs(userodToCopy));
				}));
				AssertNoPassword(lName,RunAndRead(() => {
					using FormProviderSetup formProviderSetup=new FormProviderSetup();
					AccessRig.Call(formProviderSetup,"FormProviderSetup_Load");
					AccessRig.Call(formProviderSetup,"RefreshTable",0);
					AccessRig.Call(formProviderSetup,"FillGrid",false);
					OpenPmsDental.UI.GridOD gridMain=AccessRig.Get<OpenPmsDental.UI.GridOD>(formProviderSetup,"gridMain");
					gridMain.SetAll(false);
					gridMain.SetSelected(Enumerable.Range(0,gridMain.ListGridRows.Count).Single(x => ((Provider)gridMain.ListGridRows[x].Tag).LName==lName),true);
					AccessRig.Call(formProviderSetup,"butCreateUsers_Click");
				}));
				AssertNoPassword(userNameStudent,RunAndRead(() => {
					using FormProvStudentEdit formProvStudentEdit=new FormProvStudentEdit { ProviderStudent=new Provider { IsNew=true,FName="Sam",LName="Student" } };
					AccessRig.Call(formProvStudentEdit,"FormProvStudentEdit_Load");
					Assert.IsFalse(IsShownItself(AccessRig.Get<Control>(formProvStudentEdit,"textPassword")));
					AccessRig.Get<Control>(formProvStudentEdit,"textAbbr").Text=AccessRig.NewName("S");
					AccessRig.Get<Control>(formProvStudentEdit,"textUserName").Text=userNameStudent;
					AccessRig.Call(formProvStudentEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formProvStudentEdit.DialogResult);
				}));
				AssertNoPassword(userNameInstructor,RunAndRead(() => {
					using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=new Provider { IsNew=true,IsInstructor=true,FName="Ira",LName="Instructor" },IsNew=true };
					AccessRig.Call(formProvEdit,"FormProvEdit_Load");
					Assert.IsFalse(IsShownItself(AccessRig.Get<Control>(formProvEdit,"textPassword")));
					AccessRig.Get<Control>(formProvEdit,"textAbbr").Text=AccessRig.NewName("I");
					AccessRig.Get<Control>(formProvEdit,"textUserName").Text=userNameInstructor;
					AccessRig.Call(formProvEdit,"butSave_Click");
				}));
			}
			finally {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			}
		}
		#endregion Start passwords (1)

		#region Blank passwords (2)
		///<summary>Runs the action in a database in which only these users have a password, and puts every password back.</summary>
		internal static void WithPasswords(Action action,params Userod[] arrayUserods) {
			DataCore.NonQ("DROP TABLE IF EXISTS answerspassword");
			DataCore.NonQ("CREATE TABLE answerspassword AS SELECT UserNum,Password,IsHidden,DomainUser,IsPasswordResetRequired FROM userod");
			try {
				DataCore.NonQ("UPDATE userod SET Password=''"
					+(arrayUserods.Length==0 ? "" : " WHERE UserNum NOT IN("+string.Join(",",arrayUserods.Select(x => POut.Long(x.UserNum)))+")"));
				action();
			}
			finally {
				DataCore.NonQ("UPDATE userod INNER JOIN answerspassword ON answerspassword.UserNum=userod.UserNum SET userod.Password=answerspassword.Password,"
					+"userod.IsHidden=answerspassword.IsHidden,userod.DomainUser=answerspassword.DomainUser,"
					+"userod.IsPasswordResetRequired=answerspassword.IsPasswordResetRequired");
				DataCore.NonQ("DROP TABLE answerspassword");
			}
		}

		///<summary>Runs the action in a database like a new one: nobody has a password or a Windows account, domain login is off, and there is no patient. All of
		///it is put back.</summary>
		internal static void InANewDatabase(Action action) {
			using PrefsFor prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"0"),(PrefName.DomainLoginPath,""));
			WithPasswords(() => {
				DataCore.NonQ("UPDATE userod SET DomainUser='',IsPasswordResetRequired=0");
				DataCore.NonQ("RENAME TABLE patient TO answerspatient");
				try {
					DataCore.NonQ("CREATE TABLE patient LIKE answerspatient");
					action();
				}
				finally {
					DataCore.NonQ("DROP TABLE IF EXISTS patient");
					DataCore.NonQ("RENAME TABLE answerspatient TO patient");
				}
			});
		}

		internal static void AddPatient() {
			DataCore.NonQ("INSERT INTO patient (LName,FName) VALUES('Sampleton','Alex')");
		}

		///<summary>An administrator whose name comes first; an earlier test's is hidden.</summary>
		internal static Userod NewFirstAdmin() {
			DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE UserName LIKE ' A%'");
			Userod userod=AccessRig.NewUser("",x => x.UserName=" A"+AccessRig.NewName("admin"),AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			return userod;
		}

		[TestMethod]
		public void BlankPassword_SignsNobodyIn_AndSaysWhomToAsk() {
			foreach(string stored in new[] { "","None$$" }) {
				Userod userod=AccessRig.NewUser("",x => x.Password=stored);
				Assert.IsFalse(CanLogOn(userod.UserName,""),stored);
				string message=Assert.ThrowsExactly<ApplicationException>(() => Userods.CheckUserAndPassword(userod.UserName,"",isEcw:false)).Message;
				StringAssert.Contains(message,"security admin");
				Assert.IsFalse(CanLogOn(userod.UserName,"x"),stored);
			}
		}

		[TestMethod]
		public void BlankPassword_OfTheFirstAdministrator_OnlyWhileNobodyHasAPassword() {
			Userod userodAdmin=NewFirstAdmin();
			Userod userodStaff=AccessRig.NewUser("Synthetic-1");
			Userod userodBlank=AccessRig.NewUser("");
			InANewDatabase(() => {
				foreach(string stored in new[] { "","None$$" }) {
					DataCore.NonQ("UPDATE userod SET Password='"+stored+"' WHERE UserNum="+POut.Long(userodAdmin.UserNum));
					Assert.AreEqual(userodAdmin.UserNum,Userods.GetFirstSecurityAdminUserNumNoPasswordNoCache(),stored);
					Assert.IsTrue(CanLogOn(userodAdmin.UserName,""),stored);
				}
				Assert.IsFalse(CanLogOn(userodBlank.UserName,""),"Another user.");
				RemotingClient.MiddleTierRole=MiddleTierRole.ServerMT;
				try {
					Assert.IsFalse(CanLogOn(userodAdmin.UserName,""),"Over the Middle Tier.");
				}
				finally {
					RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
				}
				DataCore.NonQ("UPDATE userod SET Password='"+POut.String(userodStaff.Password)+"' WHERE UserNum="+POut.Long(userodStaff.UserNum));
				Assert.AreEqual(0,Userods.GetFirstSecurityAdminUserNumNoPasswordNoCache());
				Assert.IsFalse(CanLogOn(userodAdmin.UserName,""));
				Assert.IsTrue(CanLogOn(userodStaff.UserName,"Synthetic-1"));
				//A hidden user cannot log on, so their password does not count.
				DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE UserNum="+POut.Long(userodStaff.UserNum));
				Assert.IsTrue(CanLogOn(userodAdmin.UserName,""));
			});
		}

		///<summary>What the program's start does when nothing is given on the command line: the windows it opens, in order. The log-on window gets the action, or is
		///left with nobody logged on; the window for a new password gets a password.</summary>
		private static List<string> StartProgram(Action<Form>? actionLogOn=null) {
			List<string> listWindows=new List<string>();
			Security.CurUser=null;
			Security.IsUserLoggedIn=false;
			AccessRig.Run(() => {
				//The main window listens to events for as long as the program runs: here only until the test is over.
				List<FieldInfo> listFieldInfos=new[] { typeof(DataValid),typeof(GlobalFormOpenDental),typeof(FormLauncher) }
					.SelectMany(x => x.GetFields(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)).Where(x => typeof(Delegate).IsAssignableFrom(x.FieldType)).ToList();
				listFieldInfos.Add(typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)!);
				List<object?> listValues=listFieldInfos.Select(x => x.GetValue(null)).ToList();
				using FormOpenDental formOpenDental=new FormOpenDental(new[] { "PatNum=0" });//an argument: no splash window
				try {
					AccessRig.Call(formOpenDental,"LayoutMenu");
					ToolStripMenuItem menuItemFile=AccessRig.Get<OpenPmsDental.UI.MenuOD>(formOpenDental,"menuMain").GetMenuItems().OfType<ToolStripMenuItem>().Single(x => x.Text=="&File");
					Assert.IsTrue(menuItemFile.DropDownItems.OfType<ToolStripMenuItem>().Any(x => x.Text=="User Password"));
					listFieldInfos.Single(x => x.Name=="EventInvalid").SetValue(null,null);//its modules are not loaded, so there is nothing to refresh
					AccessRig.Call(formOpenDental,"LogOnOpenDentalUser","","","");
				}
				finally {
					for(int i=0;i<listFieldInfos.Count;i++) {
						listFieldInfos[i].SetValue(null,listValues[i]);
					}
					SystemEvents.SessionSwitch-=(SessionSwitchEventHandler)Delegate.CreateDelegate(typeof(SessionSwitchEventHandler),formOpenDental,"SystemEvents_SessionSwitch");
					SystemEvents.PowerModeChanged-=(PowerModeChangedEventHandler)Delegate.CreateDelegate(typeof(PowerModeChangedEventHandler),formOpenDental,
						"Visits_PowerModeChanged");
					Userods.SetIsCacheAllowed(true);
				}
			},actionWindow:form => {
				listWindows.Add(form.GetType().Name+(Security.CurUser==null ? "" : " "+Security.CurUser.UserName));
				if(form is FormUserPassword) {
					AccessRig.Get<Control>(form,"textCurrent").Text="Synthetic-7";
					AccessRig.Get<Control>(form,"textPassword").Text="Synthetic-7";
					AccessRig.Call(form,"butSave_Click");
					return;
				}
				if(actionLogOn!=null) {
					actionLogOn(form);
					return;
				}
				form.DialogResult=DialogResult.OK;
			});
			return listWindows;
		}

		[TestMethod]
		public void ProgramStart_DomainLogin_NobodyHasAPassword_TheLogOnWindow() {
			Userod userodAdmin=NewFirstAdmin();
			Userod userodStaff=AccessRig.NewUser("");
			InANewDatabase(() => {
				DataCore.NonQ("UPDATE userod SET DomainUser=CONCAT('guid\\\\user',UserNum)");
				ScratchDb.SetPrefRaw("DomainLoginPath","LDAP://127.0.0.1:1/DC=example,DC=local");//no directory answers there
				ScratchDb.SetPrefRaw("DomainLoginEnabled","1");
				List<string> listWindows=StartProgram();
				CollectionAssert.AreEqual(new[] { "FormLogOn" },listWindows,string.Join(", ",listWindows));
				Assert.IsNull(Security.CurUser);
				Assert.IsFalse(Security.IsUserLoggedIn);
			});
			DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE UserNum="+POut.Long(userodAdmin.UserNum));
		}

		[TestMethod]
		public void ProgramStart_ADatabaseWithAPatient_NobodyHasAPassword_TheLogOnWindow_ThenAPassword() {
			Userod userodAdmin=NewFirstAdmin();
			InANewDatabase(() => {
				AddPatient();
				List<string> listWindows=StartProgram(form => {
					OpenPmsDental.UI.ListBox listUser=AccessRig.Get<OpenPmsDental.UI.ListBox>(form,"listUser");
					listUser.SelectedIndex=listUser.Items.GetAll<string>().IndexOf(userodAdmin.UserName);
					AccessRig.Get<Control>(form,"textPassword").Text="";
					AccessRig.Call(form,"butOK_Click");
				});
				CollectionAssert.AreEqual(new[] { "FormLogOn","FormUserPassword "+userodAdmin.UserName },listWindows,string.Join(", ",listWindows));
				Assert.AreEqual(userodAdmin.UserNum,Security.CurUser!.UserNum);
				Assert.IsTrue(Security.IsUserLoggedIn);
				Assert.IsTrue(CanLogOn(userodAdmin.UserName,"Synthetic-7"));
				Assert.IsFalse(CanLogOn(userodAdmin.UserName,""));
			});
			DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE UserNum="+POut.Long(userodAdmin.UserNum));
		}

		[TestMethod]
		public void ProgramStart_ANewDatabase_OpensAsTheAdministrator() {
			Userod userodAdmin=NewFirstAdmin();
			InANewDatabase(() => {
				List<string> listWindows=StartProgram();
				Assert.AreEqual(0,listWindows.Count,string.Join(", ",listWindows));
				Assert.AreEqual(userodAdmin.UserNum,Security.CurUser!.UserNum);
				Assert.IsTrue(Security.IsUserLoggedIn);
				//As the file for a new database has it: they choose a password at once.
				DataCore.NonQ("UPDATE userod SET IsPasswordResetRequired=1 WHERE UserNum="+POut.Long(userodAdmin.UserNum));
				listWindows=StartProgram();
				CollectionAssert.AreEqual(new[] { "FormUserPassword "+userodAdmin.UserName },listWindows,string.Join(", ",listWindows));
			});
			DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE UserNum="+POut.Long(userodAdmin.UserNum));
		}

		///<summary>The log-on window with this user picked and the box left empty. Returns the messages shown.</summary>
		private static List<string> LogOnWithoutAPassword(string userName,bool isSimpleSwitch,out DialogResult dialogResult,out bool isWithoutPassword) {
			DialogResult dialogResultNow=DialogResult.None;
			bool isWithoutPasswordNow=false;
			Security.CurUser=null;
			Security.IsUserLoggedIn=false;
			List<string> listMessages=AccessRig.Run(() => {
				using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:isSimpleSwitch);
				AccessRig.Call(formLogOn,"FormLogOn_Load");
				OpenPmsDental.UI.ListBox listUser=AccessRig.Get<OpenPmsDental.UI.ListBox>(formLogOn,"listUser");
				listUser.SelectedIndex=listUser.Items.GetAll<string>().IndexOf(userName);
				AccessRig.Get<Control>(formLogOn,"textPassword").Text="";
				AccessRig.Call(formLogOn,"butOK_Click");
				dialogResultNow=formLogOn.DialogResult;
				FieldInfo? fieldInfo=typeof(FormLogOn).GetField("IsAdminWithoutPassword");
				isWithoutPasswordNow=fieldInfo!=null && (bool)fieldInfo.GetValue(formLogOn)!;
			});
			dialogResult=dialogResultNow;
			isWithoutPassword=isWithoutPasswordNow;
			return listMessages;
		}

		[TestMethod]
		public void LogOnWindow_AnAdministratorWithoutAPassword_WhenNoAdministratorHasAWayIn() {
			Userod userodAdmin=AccessRig.NewUser("",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			Userod userodAdmin2=AccessRig.NewUser("Synthetic-1",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			Userod userodStaff=AccessRig.NewUser("Synthetic-1");
			WithPasswords(() => {
				List<string> listMessages=LogOnWithoutAPassword(userodAdmin.UserName,false,out DialogResult dialogResult,out bool isWithoutPassword);
				Assert.AreEqual(DialogResult.OK,dialogResult,string.Join("\r\n",listMessages));
				Assert.IsTrue(isWithoutPassword,"The main window asks for a password at once.");
				Assert.AreEqual(userodAdmin.UserNum,Security.CurUser!.UserNum);
				Assert.IsFalse(Security.IsUserLoggedIn,"Not before that.");
				//Not for a signature or Change User.
				listMessages=LogOnWithoutAPassword(userodAdmin.UserName,true,out dialogResult,out _);
				Assert.AreEqual(DialogResult.None,dialogResult);
				Assert.AreEqual(1,listMessages.Count);
			},userodStaff);
			WithPasswords(() => {
				List<string> listMessages=LogOnWithoutAPassword(userodAdmin.UserName,false,out DialogResult dialogResult,out _);
				Assert.AreEqual(DialogResult.None,dialogResult);
				StringAssert.Contains(listMessages.Single(),"security admin");
				Assert.IsNull(Security.CurUser);
			},userodAdmin2);
		}

		[TestMethod]
		public void OwnPassword_CannotBeMadeBlank() {
			foreach(bool isReset in new[] { false,true }) {
				List<string> listMessages=AccessRig.Run(() => {
					using FormUserPassword formUserPassword=new FormUserPassword(false,Security.CurUser.UserName,isPasswordReset:isReset);
					AccessRig.Get<Control>(formUserPassword,"textCurrent").Text=isReset ? "" : "Synthetic-9";
					AccessRig.Get<Control>(formUserPassword,"textPassword").Text="";
					AccessRig.Call(formUserPassword,"butSave_Click");
					Assert.AreEqual(DialogResult.None,formUserPassword.DialogResult);
				});
				Assert.AreEqual(1,listMessages.Count);
			}
		}

		[TestMethod]
		public void DatabaseMaintenance_NamesTheUsersWithoutAPassword() {
			Userod userodBlank=AccessRig.NewUser("");
			Userod userodNone=AccessRig.NewUser("",x => x.Password="None$$");
			Userod userodHidden=AccessRig.NewUser("",x => x.IsHidden=true);
			Userod userod=AccessRig.NewUser("Synthetic-1");
			MethodInfo? methodInfo=typeof(DatabaseMaintenances).GetMethod("UserodWithoutPassword");
			Assert.IsNotNull(methodInfo);
			foreach(DbmMode dbmMode in new[] { DbmMode.Check,DbmMode.Fix }) {
				string log=(string)methodInfo!.Invoke(null,new object[] { false,dbmMode })!;
				StringAssert.Contains(log,userodBlank.UserName);
				StringAssert.Contains(log,userodNone.UserName);
				Assert.IsFalse(log.Contains(userodHidden.UserName));
				Assert.IsFalse(log.Contains(userod.UserName));
			}
			Assert.AreEqual("",AccessRig.UserValue("Password",userodBlank.UserNum),"The fix changes nothing.");
		}
		#endregion Blank passwords (2)

		#region Badges (3)
		[TestMethod]
		public void Badge_ANumberEnteredShort_SignsNobodyIn_AndSaysWhatToDo() {
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.BadgeId="5678");
			BadgeLogOnResult result=UserLogOn.CheckBadge("12345678");
			Assert.AreNotEqual(BadgeLogOnStatus.Found,result.Status);
			Assert.IsNull(result.Userod);
			StringAssert.Contains(result.Message,"whole number");
			Assert.IsFalse(result.Message.Contains(userod.UserName));
			Assert.AreEqual("",UserLogOn.CheckBadge("87654321").Message,"A card nobody has, as before.");
		}

		[TestMethod]
		public void Badge_LeadingZeros_MakeNoDifference() {
			foreach((string stored,string swiped) in new[] { ("5678","00005678"),("00005678","00005678"),("00005678","5678"),(" 5678 ","00005678") }) {
				Userod userod=AccessRig.NewUser("Synthetic-1",x => x.BadgeId=stored);
				BadgeLogOnResult result=UserLogOn.CheckBadge(swiped);
				Assert.AreEqual(BadgeLogOnStatus.Found,result.Status,stored+" "+swiped);
				Assert.AreEqual(userod.UserNum,result.Userod!.UserNum);
				DataCore.NonQ("UPDATE userod SET BadgeId='' WHERE UserNum="+POut.Long(userod.UserNum));
			}
		}
		#endregion Badges (3)

		#region Old Audit Trail entries (4)
		private static long NewOldEntry(DateTime date) {
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Synthetic old entry");
			long securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			DataCore.NonQ("UPDATE securitylog SET LogDateTime="+POut.DateT(date)+" WHERE SecurityLogNum="+POut.Long(securityLogNum));
			return securityLogNum;
		}

		private static string CountEntry(long securityLogNum) {
			return DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE SecurityLogNum="+POut.Long(securityLogNum));
		}

		[TestMethod]
		public void OldEntries_AreDeletedBySecurityAdminOnly() {
			long securityLogNum=NewOldEntry(_dateOld);
			SignInWith(EnumPermType.Backup);
			Assert.ThrowsExactly<ApplicationException>(() => SecurityLogs.DeleteBeforeDateInclusive(_dateOld));
			Assert.AreEqual("1",CountEntry(securityLogNum));
			SignInWith(EnumPermType.SecurityAdmin);
			Assert.ThrowsExactly<ApplicationException>(() => SecurityLogs.DeleteBeforeDateInclusive(_dateOld),"Backup is needed too.");
			Assert.AreEqual("1",CountEntry(securityLogNum));
		}

		[TestMethod]
		public void OldEntries_TheLastTwelveMonthsStay() {
			long securityLogNumNew=NewOldEntry(DateTime.Today.AddMonths(-11));
			foreach(DateTime date in new[] { DateTime.Today,DateTime.Today.AddMonths(-11),DateTime.Today.AddYears(-1) }) {
				string message=Assert.ThrowsExactly<ApplicationException>(() => SecurityLogs.DeleteBeforeDateInclusive(date)).Message;
				StringAssert.Contains(message,"12 months");
			}
			Assert.AreEqual("1",CountEntry(securityLogNumNew));
			long securityLogNumOld=NewOldEntry(DateTime.Today.AddYears(-1).AddDays(-1).AddHours(23));
			SecurityLogs.DeleteBeforeDateInclusive(DateTime.Today.AddYears(-1).AddDays(-1));
			Assert.AreEqual("0",CountEntry(securityLogNumOld));
			Assert.AreEqual("1",CountEntry(securityLogNumNew));
		}

		[TestMethod]
		public void OldEntries_Deleted_LeaveALineWithTheDateAndTheNumber() {
			DataCore.NonQ("DELETE FROM securitylog WHERE LogDateTime<'2019-12-31'");
			NewOldEntry(_dateOld);
			NewOldEntry(_dateOld.AddDays(-1));
			long securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			Assert.AreEqual(2,SecurityLogs.DeleteBeforeDateInclusive(_dateOld));
			Assert.AreEqual("2 Audit Trail entries up to "+_dateOld.ToShortDateString()+" deleted.",
				DataCore.GetScalar("SELECT LogText FROM securitylog WHERE SecurityLogNum>"+POut.Long(securityLogNum)+" ORDER BY SecurityLogNum DESC LIMIT 1"));
		}

		[TestMethod]
		public void RemoveOldData_OffersTheAuditTrailToSecurityAdmin() {
			bool IsOffered() {
				bool isOffered=false;
				AccessRig.Run(() => {
					using FormBackup formBackup=new FormBackup();
					AccessRig.Call(formBackup,"FormBackup_Load");
					OpenPmsDental.UI.CheckBox checkSecurityLog=AccessRig.Get<OpenPmsDental.UI.CheckBox>(formBackup,"checkSecurityLog");
					isOffered=checkSecurityLog.Checked && checkSecurityLog.Enabled;
				});
				return isOffered;
			}
			Assert.IsTrue(IsOffered());
			SignInWith(EnumPermType.Backup);
			Assert.IsFalse(IsOffered());
		}
		#endregion Old Audit Trail entries (4)
	}
}
