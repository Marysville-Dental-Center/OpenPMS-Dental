// BUGS-ACCESS: who gets signed in, and with what: domain sign-in at program start, badges, passwords, the lockout and the password a user must change
// at log-on. On this run's scratch database (ScratchDb) with made-up users.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class AccessLogOnTests {
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private const string GUID_OTHER="5f0c2a7e-2222-4c3b-9d2e-000000000002";
		private const string DOMAIN="DC=example,DC=local";

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			DataCore.NonQ("UPDATE userod SET BadgeId=''");//the other tests' badges
		}

		#region Domain sign-in at program start (1)
		private static string StartupUser(string domainUserFromCmd,string windowsUserName="jsmith",string distinguishedName=DOMAIN,string context=DOMAIN,
			string domainGuid=GUID,string domainGuidPref=GUID)
		{
			return DomainLogin.GetStartupDomainUser(domainUserFromCmd,windowsUserName,distinguishedName,context,domainGuid,domainGuidPref);
		}

		[TestMethod]
		public void Startup_TheWindowsUserOfTheDomain_IsSignedIn() {
			Assert.AreEqual(GUID+"\\jsmith",StartupUser(""));
			Assert.AreEqual(GUID+"\\jsmith",StartupUser("",distinguishedName:"OU=Staff,DC=Example,DC=local"));
		}

		[TestMethod]
		public void Startup_AnotherDomainOrPath_GetsTheLogOnWindow() {
			Assert.AreEqual("",StartupUser("",distinguishedName:"DC=other,DC=local"));
			Assert.AreEqual("",StartupUser("",domainGuid:GUID_OTHER));
			Assert.AreEqual("",StartupUser("",distinguishedName:"DC=north,DC=example,DC=local"),"A domain below the Windows user's is another domain.");
		}

		[TestMethod]
		public void Startup_FromTheCentralManager_TheSameWindowsUser_IsSignedIn() {
			string signedIn=StartupUser(GUID+"\\JSmith");//as the Central Manager stored it
			Assert.IsTrue(string.Equals(GUID+"\\jsmith",signedIn,StringComparison.OrdinalIgnoreCase),signedIn);
			signedIn=StartupUser(GUID+"\\jsmith",domainGuidPref:GUID_OTHER);//the login path was changed since: the domain is the one at the path
			Assert.AreEqual(GUID+"\\jsmith",signedIn);
		}

		[TestMethod]
		public void Startup_FromTheCommandLine_OnlyTheWindowsUserWhoRunsTheProgram() {
			Assert.AreEqual("",StartupUser(GUID+"\\admin"));
			Assert.AreEqual("",StartupUser(GUID_OTHER+"\\jsmith"));
			Assert.AreEqual("",StartupUser("jsmith"));
			Assert.AreEqual("",StartupUser(GUID+"\\jsmith",distinguishedName:"DC=other,DC=local"));
		}

		///<summary>A directory that knows one account.</summary>
		private sealed class OneAccountDirectory:IDomainDirectory {
			public int CountGuidRead;

			public DirectoryAccountState State=DirectoryAccountState.Active;
			public int CountStateAsked;

			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) {
				return new DirectoryReply(accountName=="jsmith" && password=="Synthetic-1" ? DirectoryAnswer.Right : DirectoryAnswer.Wrong);
			}

			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) {
				CountStateAsked++;
				return accountName=="jsmith" ? State : DirectoryAccountState.Missing;
			}

			public List<DirectoryAccount> GetAccounts(string ldapPath) {
				return new List<DirectoryAccount> { new DirectoryAccount("jsmith","",State) };
			}

			public string GetDistinguishedName(string ldapPath) {
				return "OU=Staff,"+DOMAIN;
			}

			public string GetDefaultNamingContext() {
				return DOMAIN;
			}

			public string GetDomainObjectGuid(string ldapPath) {
				CountGuidRead++;
				return GUID;
			}
		}

		private static void SignIn(Userod userod) {
			Security.IsUserLoggedIn=false;
			Security.CurUser=userod;
			Security.IsUserLoggedIn=true;
		}

		///<summary>SIGNIN-1: the start signs in the Windows user without asking only while the domain says that the account is active; else the log-on window comes.</summary>
		[TestMethod]
		public void Startup_OnlyAnActiveAccount_IsSignedInWithoutAsking() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"1"),(PrefName.DomainLoginPath,"LDAP://OU=Staff,"+DOMAIN),(PrefName.DomainObjectGuid,GUID));
			DataCore.NonQ("UPDATE userod SET DomainUser=''");
			Userod userod=AccessRig.NewUser("Synthetic-2",x => x.DomainUser=GUID+"\\jsmith",AccessRig.NewGroup(EnumPermType.Setup));
			OneAccountDirectory oneAccountDirectory=new OneAccountDirectory();
			Assert.AreEqual(userod.UserNum,DomainLogin.GetStartupUsers("","jsmith",oneAccountDirectory).Keys.Single());
			Assert.AreEqual(1,oneAccountDirectory.CountStateAsked);
			foreach(DirectoryAccountState directoryAccountState in new[] { DirectoryAccountState.Off,DirectoryAccountState.LockedOut,DirectoryAccountState.Missing,DirectoryAccountState.NoAnswer }) {
				oneAccountDirectory.State=directoryAccountState;
				Assert.AreEqual(0,DomainLogin.GetStartupUsers("","jsmith",oneAccountDirectory).Count,directoryAccountState.ToString());
			}
			//Linked to nobody, or another Windows user than the command line names: the domain is not asked.
			oneAccountDirectory.CountStateAsked=0;
			Assert.AreEqual(0,DomainLogin.GetStartupUsers("","someoneelse",oneAccountDirectory).Count);
			Assert.AreEqual(0,DomainLogin.GetStartupUsers(GUID+"\\admin","jsmith",oneAccountDirectory).Count);
			Assert.AreEqual(0,oneAccountDirectory.CountStateAsked);
		}

		///<summary>A practice whose domain's identifier is not stored: nobody who may not decide on it stores it, and domain sign-in works all the same (MA-ROUTE-PREFS).</summary>
		[TestMethod]
		public void WithoutAStoredDomain_DomainSignInWorks_AndOnlySecurityAdminStoresIt() {
			Userod userodWas=Security.CurUser;
			using PrefsFor prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"1"),(PrefName.DomainLoginPath,"LDAP://"+DOMAIN),(PrefName.DomainObjectGuid,""));
			DataCore.NonQ("UPDATE userod SET DomainUser=''");
			Userod userod=AccessRig.NewUser("Synthetic-2",x => x.DomainUser=GUID+"\\jsmith",AccessRig.NewGroup(EnumPermType.Setup));
			OneAccountDirectory oneAccountDirectory=new OneAccountDirectory();
			DomainLogin.Directory=oneAccountDirectory;
			DomainGuid.Forget();
			Security.CurUser=null;
			try {
				for(int i=0;i<2;i++) {//two starts of the program: found anew each time
					DomainGuid.Forget();
					string domainUser=StartupUser("",domainGuidPref:DomainGuid.GetOrTake(GUID));
					Assert.AreEqual(userod.UserNum,Userods.GetUsersByDomainUserNameNoCache(domainUser).Keys.Single());
					SignIn(userod);
					Assert.AreEqual("",ScratchDb.GetPrefRaw("DomainObjectGuid"),"This user may not store it.");
					Prefs.RefreshCache();//another computer changed a setting
					Assert.AreEqual(GUID,DomainGuid.Get());
					//A signature box's Change User in the same run of the program.
					DomainSwitchResult domainSwitchResult=DomainLogin.AuthenticateForSwitch("jsmith","Synthetic-1");
					Assert.AreEqual(userod.UserNum,domainSwitchResult.ListUserods.Single().UserNum,domainSwitchResult.Message);
				}
				Assert.AreEqual(0,oneAccountDirectory.CountGuidRead,"What the start found.");
				//Change User's own window, where the start was not by domain.
				DomainGuid.Forget();
				Userod userodSwitch=null!;
				AccessRig.Run(() => {
					using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:true);
					AccessRig.Get<System.Windows.Forms.TextBox>(formLogOn,"textUser").Text="jsmith";
					AccessRig.Get<System.Windows.Forms.TextBox>(formLogOn,"textPassword").Text="Synthetic-1";
					AccessRig.Call(formLogOn,"SwitchWithDomainLogin");
					userodSwitch=formLogOn.UserodSimpleSwitch;
				});
				Assert.AreEqual(userod.UserNum,userodSwitch.UserNum);
				Assert.AreEqual(GUID,DomainGuid.Get());
				Assert.AreEqual("",ScratchDb.GetPrefRaw("DomainObjectGuid"));
				//Found at another path: not used, not stored.
				Userod userodAdmin=AccessRig.NewUser("Synthetic-3",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
				ScratchDb.SetPrefRaw("DomainLoginPath","LDAP://DC=other,DC=local");
				SignIn(userodAdmin);
				Assert.AreEqual("",DomainGuid.Get());
				Assert.AreEqual("",ScratchDb.GetPrefRaw("DomainObjectGuid"));
				ScratchDb.SetPrefRaw("DomainLoginPath","LDAP://"+DOMAIN);
				SignIn(userodAdmin);
				Assert.AreEqual(GUID,ScratchDb.GetPrefRaw("DomainObjectGuid"));
				Assert.AreEqual(GUID,DomainGuid.GetOrTake(GUID_OTHER),"The stored one counts: another domain gets the log-on window.");
			}
			finally {
				DomainLogin.Directory=null;
				DomainGuid.Forget();
				Security.IsUserLoggedIn=false;
				Security.CurUser=userodWas;
			}
		}

		[TestMethod]
		public void Startup_WithoutAKnownDomainOrUser_GetsTheLogOnWindow() {
			Assert.AreEqual("",StartupUser("",context:""));
			Assert.AreEqual("",StartupUser("",windowsUserName:""));
			Assert.AreEqual("",StartupUser("\\jsmith",domainGuid:"",domainGuidPref:""));
		}
		#endregion Domain sign-in at program start (1)

		#region Badges (2)
		///<summary>A badge number of 8 digits that no other test's user has.</summary>
		private static string NewBadge() {
			return new Random().Next(10000000,99999999).ToString();
		}

		[TestMethod]
		public void Badge_SignsInItsUser() {
			string badge=NewBadge();
			Userod userod=AccessRig.NewUser(actionFill:x => x.BadgeId=badge);
			BadgeLogOnResult result=UserLogOn.CheckBadge(badge);
			Assert.AreEqual(BadgeLogOnStatus.Found,result.Status);
			Assert.AreEqual(userod.UserNum,result.Userod!.UserNum);
			Assert.AreEqual(BadgeLogOnStatus.Found,UserLogOn.CheckBadge("0000"+badge).Status,"The reader's leading zeros, as before.");
		}

		[TestMethod]
		public void Badge_OfNobody_SignsNobodyIn() {
			BadgeLogOnResult result=UserLogOn.CheckBadge("00000000");
			Assert.AreEqual(BadgeLogOnStatus.NotFound,result.Status);
			Assert.IsNull(result.Userod);
			Assert.AreEqual(BadgeLogOnStatus.NotFound,UserLogOn.CheckBadge("").Status);
		}

		[TestMethod]
		public void Badge_NumberZero_IsNoBadge() {
			AccessRig.NewUser(actionFill:x => x.BadgeId="0");
			AccessRig.NewUser(actionFill:x => x.BadgeId="0");
			Assert.AreEqual(BadgeLogOnStatus.NotFound,UserLogOn.CheckBadge("00000000").Status);
			Assert.AreEqual(BadgeLogOnStatus.NotFound,UserLogOn.CheckBadge("12345670").Status);
			Userod userod=AccessRig.NewUser(actionFill:x => x.BadgeId="12345670");
			BadgeLogOnResult result=UserLogOn.CheckBadge("12345670");
			Assert.AreEqual(BadgeLogOnStatus.Found,result.Status);
			Assert.AreEqual(userod.UserNum,result.Userod!.UserNum);
		}

		[TestMethod]
		public void Badge_OfAHiddenUser_SignsNobodyIn() {
			string badge=NewBadge();
			AccessRig.NewUser(actionFill:x => { x.BadgeId=badge; x.IsHidden=true; });
			Assert.AreEqual(BadgeLogOnStatus.NotFound,UserLogOn.CheckBadge(badge).Status);
		}

		[TestMethod]
		public void Badge_GivenOnFromAHiddenUser_SignsInTheShownOne() {
			string badge=NewBadge();
			AccessRig.NewUser(actionFill:x => { x.BadgeId=badge; x.IsHidden=true; });
			Userod userod=AccessRig.NewUser(actionFill:x => x.BadgeId=badge);
			BadgeLogOnResult result=UserLogOn.CheckBadge(badge);
			Assert.AreEqual(BadgeLogOnStatus.Found,result.Status);
			Assert.AreEqual(userod.UserNum,result.Userod!.UserNum);
		}

		[TestMethod]
		public void Badge_OfTwoShownUsers_SignsNobodyIn_AndSaysSo() {
			string badge=NewBadge();
			AccessRig.NewUser(actionFill:x => x.BadgeId=badge);
			AccessRig.NewUser(actionFill:x => x.BadgeId=badge);
			BadgeLogOnResult result=UserLogOn.CheckBadge(badge);
			Assert.AreEqual(BadgeLogOnStatus.SeveralUsers,result.Status);
			Assert.IsNull(result.Userod);
			Assert.AreNotEqual("",result.Message);
			Assert.IsFalse(result.Message.Contains(badge));
		}

		[TestMethod]
		public void Badge_OfALockedUser_SignsNobodyIn_UntilTheTimeIsOver() {
			string badge=NewBadge();
			Userod userod=AccessRig.NewUser(actionFill:x => x.BadgeId=badge);
			DataCore.NonQ("UPDATE userod SET FailedAttempts=5,DateTFail=NOW() WHERE UserNum="+POut.Long(userod.UserNum));
			BadgeLogOnResult result=UserLogOn.CheckBadge(badge);
			Assert.AreEqual(BadgeLogOnStatus.LockedOut,result.Status);
			Assert.IsNull(result.Userod);
			StringAssert.Contains(result.Message,"locked");
			DataCore.NonQ("UPDATE userod SET DateTFail=NOW()-INTERVAL 6 MINUTE WHERE UserNum="+POut.Long(userod.UserNum));
			Assert.AreEqual(BadgeLogOnStatus.Found,UserLogOn.CheckBadge(badge).Status);
		}
		#endregion Badges (2)

		#region Passwords (3, 5)
		private static bool CanLogOn(string userName,string password) {
			return Userods.CheckUserAndPassword(userName,password,isEcw:false,hasExceptions:false)!=null;
		}

		[TestMethod]
		public void Password_TheRightOneSignsIn_AnotherDoesNot() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			Assert.IsTrue(CanLogOn(userod.UserName,"Synthetic-1"));
			Assert.IsTrue(CanLogOn(userod.UserName.ToUpper(),"Synthetic-1"));
			Assert.IsFalse(CanLogOn(userod.UserName,"synthetic-1"));
			Assert.IsFalse(CanLogOn(userod.UserName,""));
		}

		[TestMethod]
		public void Password_OfAnOlderKind_SignsInAndIsStoredAnew() {
			Userod userod=AccessRig.NewUser("",x => x.Password=Authentication.HashPasswordMD5("Synthetic-1",false));
			Assert.IsTrue(CanLogOn(userod.UserName,"Synthetic-1"));
			StringAssert.StartsWith(AccessRig.UserValue("Password",userod.UserNum),"SHA3_512$");
			Assert.IsTrue(CanLogOn(userod.UserName,"Synthetic-1"));
		}


		[TestMethod]
		public void Password_StoredButUnreadable_IsNotBlank() {
			foreach(string stored in new[] { "0123456789abcdef0123456789abcdef","NEWKIND$c2FsdA==$aGFzaA==","SHA3_512$c2FsdA==","SHA3_512$c2FsdA==$","None$$x","text" }) {
				Userod userod=AccessRig.NewUser("",x => x.Password=stored);
				Assert.IsFalse(CanLogOn(userod.UserName,""),stored);
				Assert.IsFalse(CanLogOn(userod.UserName,stored),stored);
			}
		}

		[TestMethod]
		public void Password_FiveFailuresLock_AndTheRightOneSignsInWhenTheTimeIsOver() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			for(int i=0;i<5;i++) {
				Assert.IsFalse(CanLogOn(userod.UserName,"wrong"));
			}
			Assert.IsFalse(CanLogOn(userod.UserName,"Synthetic-1"));
			DataCore.NonQ("UPDATE userod SET DateTFail=NOW()-INTERVAL 6 MINUTE WHERE UserNum="+POut.Long(userod.UserNum));
			Assert.IsTrue(CanLogOn(userod.UserName,"Synthetic-1"));
		}

		[TestMethod]
		public void PasswordChanged_KeepsWhatAnAdministratorChangedMeanwhile() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			DataCore.NonQ("UPDATE userod SET IsHidden=1,BadgeId='4711' WHERE UserNum="+POut.Long(userod.UserNum));
			Userods.UpdatePassword(userod,Authentication.GenerateLoginDetailsSHA512("Synthetic-2"),true);
			Assert.AreEqual("1",AccessRig.UserValue("IsHidden",userod.UserNum));
			Assert.AreEqual("4711",AccessRig.UserValue("BadgeId",userod.UserNum));
			Assert.AreEqual("1",AccessRig.UserValue("PasswordIsStrong",userod.UserNum));
			Assert.IsTrue(Authentication.CheckPassword(Userods.GetUserNoCache(userod.UserNum),"Synthetic-2"));
		}

		[TestMethod]
		public void PasswordChangedAtLogOnBecauseItWasWeak_IsStored() {
			Userod userod=AccessRig.NewUser("weak");
			using PrefsFor prefsFor=new PrefsFor((PrefName.PasswordsMustBeStrong,"1"),(PrefName.PasswordsWeakChangeToStrong,"1"));
			Assert.AreNotEqual("",Userods.IsPasswordStrong("weak"));
			Userod userodSignedIn=Userods.CheckUserAndPassword(userod.UserName,"weak",isEcw:false);
			Userods.UpdatePassword(userodSignedIn,Authentication.GenerateLoginDetailsSHA512("Synthetic-2"),true);//as SecurityL.ChangePassword
			Assert.IsTrue(CanLogOn(userod.UserName,"Synthetic-2"));
			Assert.IsFalse(CanLogOn(userod.UserName,"weak"));
		}
		#endregion Passwords (3, 5)

		#region What each sign-in and small window writes (5, 15)
		[TestMethod]
		public void LastSignIn_WritesThatDateAlone() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			DataCore.NonQ("UPDATE userod SET IsHidden=1,FailedAttempts=3 WHERE UserNum="+POut.Long(userod.UserNum));//another computer, after the user was read
			userod.DateTLastLogin=new DateTime(2026,12,1,8,0,0);
			Userods.UpdateDateTLastLogin(userod);
			Assert.AreEqual(new DateTime(2026,12,1,8,0,0),PIn.DateT(AccessRig.UserValue("DateTLastLogin",userod.UserNum)));
			Assert.AreEqual("1",AccessRig.UserValue("IsHidden",userod.UserNum));
			Assert.AreEqual("3",AccessRig.UserValue("FailedAttempts",userod.UserNum));
		}

		[TestMethod]
		public void Unlock_ForgetsTheFailures_AndStoresNothingElse() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			DataCore.NonQ("UPDATE userod SET FailedAttempts=5,DateTFail=NOW() WHERE UserNum="+POut.Long(userod.UserNum));
			userod.SetPassword(Authentication.GenerateLoginDetailsSHA512("typed, not saved"));
			userod.UserName="typed, not saved";
			Userods.Unlock(userod);
			Userod userodDb=Userods.GetUserNoCache(userod.UserNum);
			Assert.AreEqual(0,userodDb.FailedAttempts);
			Assert.IsTrue(userodDb.DateTFail.Year<1880);
			Assert.AreNotEqual("typed, not saved",userodDb.UserName);
			Assert.IsTrue(CanLogOn(userodDb.UserName,"Synthetic-1"));
		}

		[TestMethod]
		public void BadgeAndInbox_AreWrittenAlone() {
			Userod userod=AccessRig.NewUser("Synthetic-1");
			DataCore.NonQ("UPDATE userod SET IsHidden=1,TaskListInBox=7 WHERE UserNum="+POut.Long(userod.UserNum));
			userod.BadgeId="4712";
			Userods.UpdateBadgeId(userod);
			Assert.AreEqual("4712",AccessRig.UserValue("BadgeId",userod.UserNum));
			Assert.AreEqual("1",AccessRig.UserValue("IsHidden",userod.UserNum));
			Assert.AreEqual("7",AccessRig.UserValue("TaskListInBox",userod.UserNum));
			DataCore.NonQ("UPDATE userod SET BadgeId='4713' WHERE UserNum="+POut.Long(userod.UserNum));
			userod.TaskListInBox=9;
			Userods.UpdateTaskListInBox(userod);
			Assert.AreEqual("9",AccessRig.UserValue("TaskListInBox",userod.UserNum));
			Assert.AreEqual("4713",AccessRig.UserValue("BadgeId",userod.UserNum));
			Assert.AreEqual("1",AccessRig.UserValue("IsHidden",userod.UserNum));
		}
		#endregion What each sign-in and small window writes (5, 15)

		#region The password a user must change (14)
		private static NewPassword Typed(string password) {
			return new NewPassword { Container=Authentication.GenerateLoginDetailsSHA512(password),IsStrong=true,Typed=password };
		}

		[TestMethod]
		public void PasswordReset_NotRequired_AsksNothing() {
			Userod userod=AccessRig.NewUser();
			Assert.AreEqual(PasswordResetStatus.NotRequired,UserLogOn.ResetPasswordIfRequired(userod,() => throw new AssertFailedException("Asked."),out _));
		}

		[TestMethod]
		public void PasswordReset_StoresTheNewOne_AndIsNotAskedAgain() {
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.IsPasswordResetRequired=true);
			Assert.AreEqual(PasswordResetStatus.Changed,UserLogOn.ResetPasswordIfRequired(userod,() => Typed("Synthetic-2"),out string message),message);
			Assert.IsTrue(CanLogOn(userod.UserName,"Synthetic-2"));
			Assert.IsFalse(Userods.GetUserNoCache(userod.UserNum).IsPasswordResetRequired);
			Assert.IsFalse(userod.IsPasswordResetRequired);
		}

		[TestMethod]
		public void PasswordReset_Cancelled_ChangesNothing() {
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.IsPasswordResetRequired=true);
			Assert.AreEqual(PasswordResetStatus.Cancelled,UserLogOn.ResetPasswordIfRequired(userod,() => null,out _));
			Assert.IsFalse(CanLogOn(userod.UserName,""));
			Assert.IsTrue(CanLogOn(userod.UserName,"Synthetic-1"));
			Assert.IsTrue(Userods.GetUserNoCache(userod.UserNum).IsPasswordResetRequired);
		}

		[TestMethod]
		public void PasswordReset_ThatCannotBeStored_IsAskedAgainNextTime() {
			Userod userod=AccessRig.NewUser("Synthetic-1",x => x.IsPasswordResetRequired=true);
			//The save refuses a user without a group.
			DataCore.NonQ("DELETE FROM usergroupattach WHERE UserNum="+POut.Long(userod.UserNum));
			UserGroupAttaches.RefreshCache();
			Assert.AreEqual(PasswordResetStatus.NotSaved,UserLogOn.ResetPasswordIfRequired(userod,() => Typed("Synthetic-2"),out string message));
			Assert.AreNotEqual("",message);
			Assert.IsTrue(CanLogOn(userod.UserName,"Synthetic-1"));
			Assert.IsTrue(Userods.GetUserNoCache(userod.UserNum).IsPasswordResetRequired);
			Assert.IsTrue(userod.IsPasswordResetRequired);
		}
		#endregion The password a user must change (14)
	}
}
