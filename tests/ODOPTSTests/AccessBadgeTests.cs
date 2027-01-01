// SIGNIN-1 (docs/specs/api-reads.md, 8.4; owner, 2026-12-27): a badge signs in only the user of an active Windows account, which the domain is asked about at every swipe, and a badge belongs to one
// user. On this run's scratch database (ScratchDb) with made-up users and a directory made here; no real directory is asked. The log-on window is driven unseen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class AccessBadgeTests {
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private const string GUID_OTHER="5f0c2a7e-2222-4c3b-9d2e-000000000002";
		private const string BADGE="70707070";
		private PrefsFor _prefsFor=null!;
		private readonly DirectoryOfTest _directory=new DirectoryOfTest();

		internal sealed class DirectoryOfTest:IDomainDirectory {
			public DirectoryAccountState State=DirectoryAccountState.Active;
			public bool IsAway;
			///<summary>Set: the domain answers. Not set: it is silent, as one whose server is switched off.</summary>
			public readonly ManualResetEventSlim Answers=new ManualResetEventSlim(true);
			public readonly List<string> ListAsked=new List<string>();

			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) {
				lock(ListAsked) {
					ListAsked.Add(accountName);
				}
				Answers.Wait(TimeSpan.FromSeconds(30));
				return IsAway ? throw new InvalidOperationException("The server is not operational.") : State;
			}

			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) => throw new InvalidOperationException("A badge has no password.");
			public List<DirectoryAccount> GetAccounts(string ldapPath) => throw new InvalidOperationException("Only the badge's own account is asked about.");
			public string GetDomainObjectGuid(string ldapPath) => GUID;
			public string GetDistinguishedName(string ldapPath) => "DC=example,DC=local";
			public string GetDefaultNamingContext() => "DC=example,DC=local";
		}

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			DataCore.NonQ("UPDATE userod SET BadgeId=''");//the other tests' badges
			_prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"1"),(PrefName.DomainLoginPath,"LDAP://DC=example,DC=local"),(PrefName.DomainObjectGuid,GUID),
				(PrefName.SecurityBadgesRequirePassword,"0"));
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			DomainLogin.Directory=_directory;
		}

		[TestCleanup]
		public void TestCleanup() {
			_directory.Answers.Set();
			DomainLogin.Directory=null;
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			_prefsFor.Dispose();
			Security.IsUserLoggedIn=false;
		}

		private static Userod NewUser(string badgeId=BADGE,string domainUser=GUID+"\\pat",string password="Synthetic-1",bool isHidden=false) {
			return AccessRig.NewUser(password,x => (x.BadgeId,x.DomainUser,x.IsHidden)=(badgeId,domainUser,isHidden));
		}

		private static BadgeLogOnResult Swipe(TimeSpan? timeForDirectory=null) {
			return UserLogOn.CheckBadgeAsync(BADGE,timeForDirectory).GetAwaiter().GetResult();
		}

		#region Who is signed in
		///<summary>Also a user without a password of the program, and at each swipe anew: whoever is switched off in Windows between two swipes is out at the second one.</summary>
		[TestMethod]
		public void ABadge_SignsIn_WhileItsWindowsAccountIsActive() {
			Userod userod=NewUser(password:"");
			foreach((DirectoryAccountState state,BadgeLogOnStatus status,string text) in new[] {
				(DirectoryAccountState.Active,BadgeLogOnStatus.Found,""),
				(DirectoryAccountState.Off,BadgeLogOnStatus.WindowsAccountNotActive,"switched off, has expired"),
				(DirectoryAccountState.LockedOut,BadgeLogOnStatus.WindowsAccountNotActive,"is locked in Windows"),
				(DirectoryAccountState.Missing,BadgeLogOnStatus.WindowsAccountNotActive,"no longer exists"),
				(DirectoryAccountState.NoAnswer,BadgeLogOnStatus.NoAnswer,"can't be reached"),
				(DirectoryAccountState.Active,BadgeLogOnStatus.Found,"") })
			{
				_directory.State=state;
				BadgeLogOnResult badgeLogOnResult=Swipe();
				Assert.AreEqual(status,badgeLogOnResult.Status,state.ToString());
				StringAssert.Contains(badgeLogOnResult.Message,text);
				Assert.AreEqual(status==BadgeLogOnStatus.Found ? userod.UserNum : 0,badgeLogOnResult.Userod?.UserNum??0);
				Assert.IsFalse(badgeLogOnResult.Message.Contains(userod.UserName) || badgeLogOnResult.Message.Contains("pat"),"The badge was found by somebody, perhaps.");
			}
			Assert.AreEqual(6,_directory.ListAsked.Count);
			Assert.IsTrue(_directory.ListAsked.TrueForAll(x => x=="pat"));
			Assert.AreEqual("0",AccessRig.UserValue("FailedAttempts",userod.UserNum),"Nothing of it is a wrong attempt.");
		}

		[TestMethod]
		public void ABadge_WithoutAnAnswerOfTheDomain_SignsNobodyIn_AndDoesNotWaitLong() {
			NewUser();
			_directory.IsAway=true;
			Assert.AreEqual(BadgeLogOnStatus.NoAnswer,Swipe().Status);
			_directory.IsAway=false;
			_directory.Answers.Reset();
			BadgeLogOnResult badgeLogOnResult=Swipe(TimeSpan.FromMilliseconds(100));
			Assert.AreEqual(BadgeLogOnStatus.NoAnswer,badgeLogOnResult.Status);
			Assert.IsNull(badgeLogOnResult.Userod);
			StringAssert.Contains(badgeLogOnResult.Message,"Log on with your user name and password.");
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			StringAssert.Contains(Swipe(TimeSpan.FromMilliseconds(100)).Message,"Try your Windows account and its password.");
		}

		///<summary>Until people sign in with Windows accounts only, a badge without one goes on as before; from then on it ends with the passwords, by the same switch. The domain is never asked about somebody
		///who has no account there.</summary>
		[TestMethod]
		public void ABadge_WithoutAWindowsAccount_WorksUntilWindowsAccountsOnly() {
			Assert.IsFalse(DomainLogin.IsWindowsAccountsOnly,"This build.");
			foreach(string domainUser in new[] { "",GUID+"\\",GUID_OTHER+"\\pat" }) {
				foreach(string password in new[] { "Synthetic-1","" }) {
					Userod userod=NewUser(domainUser:domainUser,password:password);
					DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => false;
					bool isAsBefore=password!="" || DomainLogin.IsLinked(domainUser);
					Assert.AreEqual(isAsBefore ? BadgeLogOnStatus.Found : BadgeLogOnStatus.NoPassword,Swipe().Status,domainUser+" "+password);
					DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
					BadgeLogOnResult badgeLogOnResult=Swipe();
					Assert.AreEqual(BadgeLogOnStatus.NoWindowsAccount,badgeLogOnResult.Status,domainUser+" "+password);
					Assert.IsNull(badgeLogOnResult.Userod);
					StringAssert.Contains(badgeLogOnResult.Message,"linked to a Windows account");
					DataCore.NonQ("UPDATE userod SET BadgeId='' WHERE UserNum="+POut.Long(userod.UserNum));
				}
			}
			Assert.AreEqual(0,_directory.ListAsked.Count);
		}

		///<summary>A user with a link is asked about in both states, with eClinicalWorks too; without domain login nobody is, and the badge goes on as before.</summary>
		[TestMethod]
		public void ABadge_WithAWindowsAccount_IsAskedAbout_InBothStates() {
			NewUser();
			_directory.State=DirectoryAccountState.Off;
			foreach(bool isOnly in new[] { false,true }) {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => isOnly;
				Assert.AreEqual(BadgeLogOnStatus.WindowsAccountNotActive,Swipe().Status,isOnly.ToString());
				AccessRig.WithEcw(true,"0",() => Assert.AreEqual(BadgeLogOnStatus.WindowsAccountNotActive,Swipe().Status,"eClinicalWorks "+isOnly));
			}
			Assert.AreEqual(4,_directory.ListAsked.Count);
			using(new PrefsFor((PrefName.DomainLoginEnabled,"0"))) {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => false;
				Assert.AreEqual(BadgeLogOnStatus.Found,Swipe().Status);
			}
			Assert.AreEqual(4,_directory.ListAsked.Count);
		}
		#endregion Who is signed in

		#region The window
		///<summary>Swipes a badge in the log-on window and does something while the domain is silent. Returns the messages shown.</summary>
		private List<string> SwipeInWindow(Action<FormLogOn> actionAfter,Action<FormLogOn>? actionWhileChecking=null,string badge=BADGE) {
			return AccessRig.Run(() => {
				using WindowsFormsSynchronizationContext windowsFormsSynchronizationContext=new WindowsFormsSynchronizationContext();
				SynchronizationContext.SetSynchronizationContext(windowsFormsSynchronizationContext);
				using FormLogOn formLogOn=new FormLogOn(isSimpleSwitch:true);
				formLogOn.CreateControl();
				AccessRig.Call(formLogOn,"FormLogOn_Load");
				AccessRig.Get<TextBox>(formLogOn,"textPassword").Text="ab"+badge;//the reader types into the box
				typeof(FormLogOn).GetField("_keyboardInput",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(formLogOn,badge);
				_directory.Answers.Reset();
				AccessRig.Call(formLogOn,"_dispatcherTimer_Tick");
				//Here again although the domain has not answered: the swipe does not hold the window.
				ScreenLoader<BadgeLogOnResult> screenLoader=AccessRig.Get<ScreenLoader<BadgeLogOnResult>>(formLogOn,"_screenLoaderBadge");
				Assert.IsTrue(screenLoader.IsLoading);
				Assert.AreEqual("Checking your badge...",AccessRig.Get<Control>(formLogOn,"labelSwipeBadge").Text);
				Assert.AreEqual("ab",AccessRig.Get<Control>(formLogOn,"textPassword").Text);
				actionWhileChecking?.Invoke(formLogOn);
				_directory.Answers.Set();
				for(int i=0;i<1000 && screenLoader.IsLoading;i++) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
				Application.DoEvents();
				Assert.IsFalse(screenLoader.IsLoading);
				Assert.AreEqual("or swipe your badge",AccessRig.Get<Control>(formLogOn,"labelSwipeBadge").Text);
				actionAfter(formLogOn);
			});
		}

		[TestMethod]
		public void TheWindow_SignsInWhenTheDomainHasAnswered() {
			Userod userod=NewUser();
			List<string> listMessages=SwipeInWindow(x => {
				Assert.AreEqual(DialogResult.OK,x.DialogResult);
				Assert.AreEqual(userod.UserNum,x.UserodSimpleSwitch.UserNum);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
		}

		[TestMethod]
		public void TheWindow_SaysWhyABadgeIsRefused_AndStaysForAnotherWay() {
			NewUser();
			void AssertNobody(FormLogOn formLogOn) {
				Assert.AreEqual(DialogResult.None,formLogOn.DialogResult);
				Assert.IsNull(formLogOn.UserodSimpleSwitch);
			}
			_directory.State=DirectoryAccountState.Off;
			StringAssert.Contains(SwipeInWindow(AssertNobody).Single(),"switched off");
			_directory.IsAway=true;
			StringAssert.Contains(SwipeInWindow(x => {
				AssertNobody(x);
				Assert.IsTrue(AccessRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkUseDomainLogin").Checked,"Windows sign-in is offered.");
			}).Single(),"can't be reached");
			//Numbers of no badge are somebody's typing after all.
			Assert.AreEqual(0,SwipeInWindow(x => {
				AssertNobody(x);
				Assert.AreEqual("ab12121212",AccessRig.Get<Control>(x,"textPassword").Text);
			},badge:"12121212").Count);
		}

		///<summary>Whoever types their password meanwhile is not signed in a second time by the badge, nor told about it.</summary>
		[TestMethod]
		public void TheWindow_OkWhileABadgeIsChecked_GivesTheBadgeUp() {
			NewUser();
			Userod userodTyping=AccessRig.NewUser("Synthetic-2");
			List<string> listMessages=SwipeInWindow(x => {
				Assert.AreEqual(userodTyping.UserNum,x.UserodSimpleSwitch.UserNum);
				Assert.AreEqual(DialogResult.OK,x.DialogResult);
			},x => {
				OpenPmsDental.UI.ListBox listUser=AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listUser");
				listUser.SelectedIndex=listUser.Items.GetAll<string>().IndexOf(userodTyping.UserName);
				AccessRig.Get<Control>(x,"textPassword").Text="Synthetic-2";
				AccessRig.Call(x,"butOK_Click");
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
		}
		#endregion The window

		#region One badge, one user
		[TestMethod]
		public void ANumberThatAnotherUserHas_IsRefused_WhereverItIsEntered() {
			Userod userodOwner=NewUser("0"+BADGE);
			Userod userod=AccessRig.NewUser();
			Userod userodNew=userod.Copy();
			userodNew.BadgeId=BADGE;
			string message=Assert.ThrowsExactly<ApplicationException>(() => Userods.UpdateBadgeId(userodNew)).Message;
			StringAssert.StartsWith(message,"Another user has this badge number already: "+userodOwner.UserName);
			Assert.IsFalse(message.Contains(BADGE));
			Assert.AreEqual("",AccessRig.UserValue("BadgeId",userod.UserNum));
			//A new user, added by an administrator too.
			Userod userodAdded=new Userod { UserName=AccessRig.NewName("new "),BadgeId=BADGE };
			StringAssert.StartsWith(Assert.ThrowsExactly<ApplicationException>(() => Userods.Insert(userodAdded,new List<long> { AccessRig.NewGroup() })).Message,"Another user has this badge number");
			Assert.IsNull(Userods.GetUserByNameNoCache(userodAdded.UserName));
			//One's own number, no number, and that of a hidden user are free.
			Assert.AreEqual("",UserRules.GetRefusalOfBadge(userodOwner,BADGE));
			Assert.AreEqual("",UserRules.GetRefusalOfBadge(userod,"000"));
			DataCore.NonQ("UPDATE userod SET IsHidden=1 WHERE UserNum="+POut.Long(userodOwner.UserNum));
			Userods.UpdateBadgeId(userodNew);
			Assert.AreEqual(BADGE,AccessRig.UserValue("BadgeId",userod.UserNum));
		}

		///<summary>A hidden user keeps their number, which may have gone to somebody else since.</summary>
		[TestMethod]
		public void EditUser_AHiddenUserWhoseNumberSomebodyElseHas_IsNotShownAgainWithIt() {
			NewUser();
			Userod userodHidden=NewUser(domainUser:"",isHidden:true);
			void Save(bool isEmptied) {
				using FormUserEdit formUserEdit=new FormUserEdit(userodHidden);
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Get<OpenPmsDental.UI.CheckBox>(formUserEdit,"checkIsHidden").Checked=false;
				if(isEmptied) {
					AccessRig.Get<Control>(formUserEdit,"textBadgeId").Text="";
				}
				AccessRig.Call(formUserEdit,"butSave_Click");
			}
			StringAssert.StartsWith(AccessRig.Run(() => Save(false)).Single(),"Another user has this badge number already:");
			Assert.AreEqual("1",AccessRig.UserValue("IsHidden",userodHidden.UserNum));
			Assert.AreEqual(0,AccessRig.Run(() => Save(true)).Count);
			Assert.AreEqual("0",AccessRig.UserValue("IsHidden",userodHidden.UserNum));
		}
		#endregion One badge, one user
	}
}
