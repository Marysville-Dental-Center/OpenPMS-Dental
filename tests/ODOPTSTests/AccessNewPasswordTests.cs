// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md, "New passwords"): the owner's answers of 2026-12-25: a new password is never the user name, wherever one is typed; and who signed in with a badge
// alone and must choose a new password types the present one first. On this run's scratch database (ScratchDb), with the OpenPMS API away. Made-up users only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class AccessNewPasswordTests {
		private const string REFUSED="The password can't be the same as the user name. Choose another one.";
		private PrefsFor _prefsFor=null!;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_prefsFor=new PrefsFor((PrefName.PasswordsMustBeStrong,"0"),(PrefName.PasswordsWeakChangeToStrong,"0"));
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup));
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiConnection.EndSession();
			Security.IsUserLoggedIn=false;
			_prefsFor.Dispose();
		}

		private static bool HasPassword(long userNum,string password) {
			return Authentication.CheckPassword(Userods.GetUserNoCache(userNum),password);
		}

		private static void Type(Control form,string? current,string password) {
			if(current!=null) {
				AccessRig.Get<Control>(form,"textCurrent").Text=current;
			}
			AccessRig.Get<Control>(form,"textPassword").Text=password;
			AccessRig.Call(form,"butSave_Click");
		}

		#region The user name as the password
		[TestMethod]
		[DataRow("jane","jane",true)]
		[DataRow(" JANE ","jane",true)]
		[DataRow("jane","Jane ",true)]
		[DataRow("jane1","jane",false)]
		[DataRow("ja ne","jane",false)]
		[DataRow("","",false)]
		[DataRow(null,"jane",false)]
		public void TheUserName_IsNoPassword(string? password,string userName,bool isRefused) {
			Assert.AreEqual(isRefused ? REFUSED : "",UserLogOn.GetRefusalOfPassword(password!,userName));
		}

		///<summary>Whoever has it already goes on with it.</summary>
		[TestMethod]
		public void SigningIn_WithIt_Works() {
			string userName=AccessRig.NewName("jane");
			Userod userod=AccessRig.NewUser(userName,x => x.UserName=userName);
			Assert.AreEqual(userod.UserNum,Userods.CheckUserAndPassword(userName,userName,isEcw:false).UserNum);
		}

		[TestMethod]
		public void OnesOwnPassword_AndTheChangeAtLogOn_RefuseIt() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			Security.CurUser=userod;
			List<string> listMessages=AccessRig.Run(() => {
				Security.CurUser=userod;
				Assert.IsFalse(SecurityL.ChangePassword(isForcedLogOff:false));
			},actionWindow:form => Type(form,"Synthetic-1",userod.UserName.ToUpper()));
			CollectionAssert.AreEqual(new[] { REFUSED },listMessages);
			listMessages=AccessRig.Run(() => {
				Security.CurUser=userod;
				Assert.IsNull(SecurityL.AskNewPassword());
			},actionWindow:form => Type(form,userod.UserName,userod.UserName));
			CollectionAssert.AreEqual(new[] { REFUSED },listMessages);
			Assert.IsTrue(HasPassword(userod.UserNum,"Synthetic-1"));
		}

		///<summary>The password for a copy, whose name is known by then.</summary>
		[TestMethod]
		public void CopyUser_RefusesIt() {
			CollectionAssert.AreEqual(new[] { REFUSED },AccessRig.Run(() => {
				using FormUserPassword formUserPassword=new FormUserPassword(false,"Sam(Copy)",isCopiedUser:true) { IsInSecurityWindow=true };
				formUserPassword.CreateControl();
				Type(formUserPassword,null,"sam(copy)");
				Assert.AreEqual(DialogResult.None,formUserPassword.DialogResult);
			}));
		}

		///<summary>A new name and a new password of one save are compared with each other, in whichever order they are typed.</summary>
		[TestMethod]
		public void EditUser_ComparesTheNameAndThePassword_OfTheSameSave() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			string nameOld=userod.UserName;
			string nameNew=AccessRig.NewName("new ");
			List<string> Edit(Userod userodNow,string password,string name,DialogResult dialogResult) {
				return AccessRig.Run(() => {
					using FormUserEdit formUserEdit=new FormUserEdit(userodNow);
					AccessRig.Call(formUserEdit,"FormUserEdit_Load");
					AccessRig.Call(formUserEdit,"butPassword_Click");
					AccessRig.Get<Control>(formUserEdit,"textUserName").Text=name;
					AccessRig.Call(formUserEdit,"butSave_Click");
					Assert.AreEqual(dialogResult,formUserEdit.DialogResult);
				},actionWindow:form => Type(form,null,password));
			}
			CollectionAssert.AreEqual(new[] { REFUSED },Edit(userod.Copy(),nameNew,nameNew,DialogResult.None));
			Assert.IsTrue(HasPassword(userod.UserNum,"Synthetic-1"));
			Assert.AreEqual(0,Edit(userod.Copy(),nameOld,nameNew,DialogResult.OK).Count,"The name they had is not their name any more.");
			Assert.IsTrue(HasPassword(userod.UserNum,nameOld));
		}

		[TestMethod]
		public void AddUser_RefusesIt_AndAStartPasswordIsNotCompared() {
			string name=AccessRig.NewName("new ");
			bool isTyped=true;
			List<string> listMessages=AccessRig.Run(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(new Userod()) { IsNew=true };
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=name;
				AccessRig.Get<OpenPmsDental.UI.ListBox>(formUserEdit,"listUserGroup").SetSelected(0);
				AccessRig.Call(formUserEdit,"butPassword_Click");
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.None,formUserEdit.DialogResult);
				isTyped=false;
				AccessRig.Call(formUserEdit,"butPassword_Click");//an empty box: a start password
				AccessRig.Call(formUserEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formUserEdit.DialogResult);
			},actionWindow:form => {
				if(form is FormUserPassword) {
					Type(form,null,isTyped ? name : "");
				}
			});
			Assert.AreEqual(REFUSED,listMessages[0]);
			Assert.IsFalse(listMessages.Skip(1).Contains(REFUSED));
			Assert.IsFalse(HasPassword(Userods.GetUserByNameNoCache(name).UserNum,name));
		}

		///<summary>A student or an instructor who has a user, in their windows (UpdateNameAndPassword is their save).</summary>
		[TestMethod]
		public void StudentsAndInstructors_AreRefusedIt() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			Userod userod=AccessRig.NewUser("Synthetic-1");
			Assert.AreEqual(REFUSED,Assert.ThrowsExactly<ApplicationException>(() => Userods.UpdateNameAndPassword(userod,"Example","example")).Message);
			Assert.IsTrue(HasPassword(userod.UserNum,"Synthetic-1"));
			long countProviders=AccessRig.MaxNum("provider","ProvNum");
			string name=AccessRig.NewName("stud");
			SchoolClasses.Insert(new SchoolClass { GradYear=2033,Descript="Synthetic" });
			SchoolClasses.RefreshCache();
			CollectionAssert.AreEqual(new[] { REFUSED },AccessRig.Run(() => {
				using FormProvStudentEdit formProvStudentEdit=new FormProvStudentEdit { ProviderStudent=new Provider { IsNew=true } };
				AccessRig.Call(formProvStudentEdit,"FormProvStudentEdit_Load");
				AccessRig.Get<Control>(formProvStudentEdit,"textFirstName").Text="Sue";
				AccessRig.Get<Control>(formProvStudentEdit,"textLastName").Text="Example";
				AccessRig.Get<Control>(formProvStudentEdit,"textAbbr").Text="ExamS";
				AccessRig.Get<Control>(formProvStudentEdit,"textUserName").Text=name;
				AccessRig.Get<Control>(formProvStudentEdit,"textPassword").Text=name;
				AccessRig.Call(formProvStudentEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.None,formProvStudentEdit.DialogResult);
			}));
			Assert.AreEqual(countProviders,AccessRig.MaxNum("provider","ProvNum"),"Nothing was saved.");
		}

		///<summary>The windows that no test opens: the Central Manager's two, and a new instructor's; and the main window takes the window of the tests here.</summary>
		[TestMethod]
		public void TheOtherWindows_AskTheSameRule() {
			foreach((string folder,string file) in new[] { ("CentralManager","FormCentralUserPasswordEdit.cs"),("CentralManager","FormCentralUserEdit.cs") }) {
				StringAssert.Contains(ScratchDb.ReadRepoFile(folder,file),"UserLogOn.GetRefusalOfPassword(",file);
			}
			StringAssert.Contains(ScratchDb.ReadRepoFile("CentralManager","FormCentralUserPasswordEdit.cs"),"UserLogOn.CheckPresentPassword(user,textCurrent.Text,isAfterBadge:false)");
			StringAssert.Contains(ScratchDb.ReadRepoFile("OpenPmsDental","Forms","FormProvEdit.cs"),"UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text)");
			StringAssert.Contains(ScratchDb.ReadRepoFile("OpenPmsDental","Main Modules","FormOpenDental.cs"),"SecurityL.AskNewPassword()");
		}
		#endregion The user name as the password

		#region The present password after a badge
		private static Userod NewUserWithBadge(string password) {
			Userod userod=AccessRig.NewUser(password,x => x.IsPasswordResetRequired=true);
			return Userods.GetUserNoCache(userod.UserNum);
		}

		///<summary>The change that the main window asks for at sign-in; what it says, and how it ended.</summary>
		private static (PasswordResetStatus,List<string>) SignIn(Userod userod,ApiAuthMethod apiAuthMethod,Action<Form> actionWindow) {
			PasswordResetStatus passwordResetStatus=PasswordResetStatus.NotRequired;
			List<string> listMessages=AccessRig.Run(() => {
				ApiConnection.NoteSignIn(userod,apiAuthMethod);
				Security.CurUser=userod;
				passwordResetStatus=UserLogOn.ResetPasswordIfRequired(userod,SecurityL.AskNewPassword,out _);
				Assert.AreEqual(apiAuthMethod,ApiConnection.GetAuthMethod(userod),"The sign-in is what it was.");
			},actionWindow:actionWindow);
			return (passwordResetStatus,listMessages);
		}

		[TestMethod]
		public void AfterABadge_ThePresentPasswordIsAskedForFirst_AndAWrongOneCounts() {
			Userod userod=NewUserWithBadge("Synthetic-1");
			(PasswordResetStatus passwordResetStatus,List<string> listMessages)=SignIn(userod,ApiAuthMethod.Badge,form => {
				Assert.AreEqual("Current Password",AccessRig.Get<Control>(form,"labelCurrent").Text);
				Type(form,"wrong","Synthetic-2");
				Assert.AreEqual("1",AccessRig.UserValue("FailedAttempts",userod.UserNum));
				Assert.IsTrue(HasPassword(userod.UserNum,"Synthetic-1"));
				Type(form,"Synthetic-1","Synthetic-2");
			});
			Assert.AreEqual(PasswordResetStatus.Changed,passwordResetStatus);
			Assert.AreEqual(2,listMessages.Count);
			StringAssert.StartsWith(listMessages[0],"You signed in with your badge and must choose a new password. Type your current password first.");
			StringAssert.StartsWith(listMessages[1],"Current password incorrect.");
			Assert.IsTrue(listMessages.All(x => x.Contains("ask an administrator to give you a new one")));
			Assert.IsTrue(HasPassword(userod.UserNum,"Synthetic-2"));
			Assert.AreEqual("0",AccessRig.UserValue("IsPasswordResetRequired",userod.UserNum));
		}

		[TestMethod]
		public void AfterABadge_TooManyWrongOnes_LockTheUser() {
			Userod userod=NewUserWithBadge("Synthetic-1");
			(PasswordResetStatus passwordResetStatus,List<string> listMessages)=SignIn(userod,ApiAuthMethod.Badge,form => {
				for(int i=0;i<5;i++) {
					Type(form,"wrong"+i,"Synthetic-2");
				}
				Type(form,"Synthetic-1","Synthetic-2");
			});
			Assert.AreEqual(PasswordResetStatus.Cancelled,passwordResetStatus,"As when the window is closed today: nobody is signed in.");
			StringAssert.StartsWith(listMessages.Last(),"Account has been locked due to failed log in attempts.");
			Assert.IsTrue(HasPassword(userod.UserNum,"Synthetic-1"));
			Assert.IsTrue(Userods.IsLockedOut(Userods.GetUserNoCache(userod.UserNum),MiscData.GetNowDateTime()));
		}

		///<summary>With none stored a badge alone lets nobody choose one (AccessUserRulesTests, "A badge without a password").</summary>
		[TestMethod]
		public void AfterAPassword_OrWithNoneStored_NobodyIsAskedForThePresentOne() {
			foreach((string password,ApiAuthMethod apiAuthMethod) in new[] { ("Synthetic-1",ApiAuthMethod.Password),("Synthetic-1",ApiAuthMethod.OperatingSystem),("",ApiAuthMethod.Directory) }) {
				Userod userod=NewUserWithBadge(password);
				(PasswordResetStatus passwordResetStatus,List<string> listMessages)=SignIn(userod,apiAuthMethod,form => {
					Assert.AreEqual("New Password",AccessRig.Get<Control>(form,"labelCurrent").Text);
					Type(form,"Synthetic-2","Synthetic-2");
				});
				Assert.AreEqual(PasswordResetStatus.Changed,passwordResetStatus);
				Assert.AreEqual(0,listMessages.Count);
			}
		}
		#endregion The present password after a badge
	}
}
