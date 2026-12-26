// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md, "Who may change what of a user"; owner, 2026-12-25): an administrator's badge, one's own password in Edit User and Edit Provider, what somebody without
// Security Admin gives a new user, and a badge of a user without a password. With the OpenPMS API's area off and on. On this run's scratch database (ScratchDb) with made-up users; the windows are
// driven unseen.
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
using OpenPmsDentalBusiness.Api.SecurityArea;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class AccessUserRulesTests {
		private readonly List<string> _listOperationIds=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			DataCore.NonQ("UPDATE userod SET BadgeId=''");//the other tests' badges
			SignInWith(EnumPermType.SecurityAdmin);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			SecurityCalls.FuncAnswerOverride=null;
			SecurityL.FuncPresentPasswordOverride=null;
		}

		private static void SignInWith(params EnumPermType[] arrayPermTypes) {
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(arrayPermTypes));
		}

		///<summary>From here on the area is the API's, whose answers are made here.</summary>
		private void SwitchOn() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Security;
			SecurityCalls.FuncAnswerOverride=x => {
				_listOperationIds.Add(x.Operation.OperationId);
				return null;
			};
		}

		#region An administrator's badge
		[TestMethod]
		public void ABadgeOfAnAdministrator_IsChangedAndGivenByAdministratorsOnly() {
			Userod userodAdmin=AccessRig.NewUser(actionFill:x => x.BadgeId="0004711",arrayUserGroupNums:AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			Userod userod=AccessRig.NewUser(actionFill:x => x.BadgeId="815");
			void Store(Userod userodStored,string badgeId) {
				Userod userodNew=userodStored.Copy();
				userodNew.BadgeId=badgeId;
				Userods.UpdateBadgeId(userodNew);
			}
			SignInWith(EnumPermType.BadgeIdEdit);
			foreach(bool isRouted in new[] { false,true }) {
				if(isRouted) {
					SwitchOn();
				}
				StringAssert.Contains(UserRules.GetRefusalOfBadge(userodAdmin,null),"This user has Security Admin.");
				StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(() => Store(userodAdmin,"")).Message,"This user has Security Admin.");
				StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(() => Store(Security.CurUser,"4711")).Message,"This badge belongs to a user with Security Admin.");
				Assert.AreEqual(0,_listOperationIds.Count);
				Assert.AreEqual("",UserRules.GetRefusalOfBadge(userod,null));
				Store(userod,"816");
			}
			CollectionAssert.AreEqual(new[] { "setUserodBadgeId" },_listOperationIds);
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.AreEqual("0004711",AccessRig.UserValue("BadgeId",userodAdmin.UserNum));
			Assert.AreEqual("816",AccessRig.UserValue("BadgeId",userod.UserNum));
			SignInWith(EnumPermType.SecurityAdmin);
			Store(userodAdmin,"4712");
			Assert.AreEqual("4712",AccessRig.UserValue("BadgeId",userodAdmin.UserNum));
		}

		///<summary>Add User has a badge box too.</summary>
		[TestMethod]
		public void AddUser_WithTheBadgeOfAnAdministrator_IsRefused() {
			AccessRig.NewUser(actionFill:x => x.BadgeId="4711",arrayUserGroupNums:AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			using PrefsFor prefsFor=new PrefsFor((PrefName.DefaultUserGroup,POut.Long(AccessRig.NewGroup())));
			SignInWith(EnumPermType.AddNewUser);
			string userName=AccessRig.NewName("new ");
			StringAssert.Contains(AddUser(userName,x => AccessRig.Get<Control>(x,"textBadgeId").Text="04711").Single(),"This badge belongs to a user with Security Admin.");
			Assert.IsNull(Userods.GetUserByNameNoCache(userName));
		}
		#endregion An administrator's badge

		#region One's own password
		[TestMethod]
		public void EditUser_OnesOwnPassword_AsksForThePresentOne_SomebodyElsesDoesNot() {
			Userod userodOther=AccessRig.NewUser("Synthetic-1");
			foreach(Userod userod in new[] { Security.CurUser,userodOther }) {
				bool isOwn=userod==Security.CurUser;
				List<string> listMessages=AccessRig.Run(() => {
					using FormUserEdit formUserEdit=new FormUserEdit(userod);
					AccessRig.Call(formUserEdit,"FormUserEdit_Load");
					AccessRig.Call(formUserEdit,"butPassword_Click");
					AccessRig.Call(formUserEdit,"butSave_Click");
				},actionWindow:form => {
					Assert.AreEqual(isOwn,AccessRig.Get<Control>(form,"textCurrent").Visible);
					AccessRig.Get<Control>(form,"textPassword").Text="Synthetic-2";
					AccessRig.Get<Control>(form,"textCurrent").Text="Synthetic-1";//not the one they signed in with
					if(isOwn) {
						AccessRig.Call(form,"butSave_Click");
						Assert.AreNotEqual(DialogResult.OK,form.DialogResult);
						AccessRig.Get<Control>(form,"textCurrent").Text="Synthetic-9";
					}
					AccessRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,form.DialogResult);
				});
				CollectionAssert.AreEqual(isOwn ? new[] { "Current password incorrect." } : new string[0],listMessages);
				Assert.IsTrue(Authentication.CheckPassword(Userods.GetUserNoCache(userod.UserNum),"Synthetic-2"));
			}
		}

		///<summary>An instructor's own window has a password box too.</summary>
		[TestMethod]
		public void EditProvider_AnInstructorsOwnPassword_AsksForThePresentOne() {
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("I"),"Ina","Example",FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,AccessRig.NewName("Fees ")));
			DataCore.NonQ("UPDATE provider SET IsInstructor=1 WHERE ProvNum="+POut.Long(provNum));
			Providers.RefreshCache();
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			Security.CurUser=AccessRig.NewUser("Synthetic-9",x => x.ProvNum=provNum,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.ProviderEdit,EnumPermType.AdminDentalInstructors));
			int countAsked=0;
			List<string> listMessages=AccessRig.Run(() => {
				using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProvFromDb(provNum) };
				AccessRig.Call(formProvEdit,"FormProvEdit_Load");
				AccessRig.Get<Control>(formProvEdit,"textPassword").Text="Synthetic-2";
				foreach(string passwordPresent in new[] { "Synthetic-1","Synthetic-9" }) {
					SecurityL.FuncPresentPasswordOverride=() => {
						countAsked++;
						return passwordPresent;
					};
					AccessRig.Call(formProvEdit,"butSave_Click");
				}
				Assert.AreEqual(DialogResult.OK,formProvEdit.DialogResult);
			});
			Assert.AreEqual(2,countAsked);
			CollectionAssert.Contains(listMessages,"Current password incorrect.");
			Assert.IsTrue(Authentication.CheckPassword(Userods.GetUserNoCache(Security.CurUser.UserNum),"Synthetic-2"));
			Assert.IsTrue(SecurityL.IsPresentPasswordShown(AccessRig.NewUser()),"Somebody else's is not asked for.");
		}
		#endregion One's own password

		#region Add User without Security Admin
		private static List<string> AddUser(string userName,Action<FormUserEdit> actionFill,Action<Form>? actionWindow=null) {
			return AccessRig.Run(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(new Userod(),isFromAddUser:true) { IsNew=true };
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Get<Control>(formUserEdit,"textUserName").Text=userName;
				actionFill(formUserEdit);
				AccessRig.Call(formUserEdit,"butSave_Click");
			},actionWindow:actionWindow);
		}

		[TestMethod]
		public void AddUser_WithoutSecurityAdmin_NoProvider_AndNoErxIdOfSomebodyElse() {
			ProviderT.CreateProvider(AccessRig.NewName("P"),"Pat","Example");
			Userod userodErx=AccessRig.NewUser();
			UserOdPrefs.Insert(new UserOdPref { UserNum=userodErx.UserNum,Fkey=Programs.GetCur(ProgramName.eRx).ProgramNum,FkeyType=UserOdFkeyType.Program,ValueString="12345" });
			UserOdPrefs.RefreshCache();
			using PrefsFor prefsFor=new PrefsFor((PrefName.DefaultUserGroup,POut.Long(AccessRig.NewGroup())));
			SignInWith(EnumPermType.AddNewUser);
			string userName=AccessRig.NewName("new ");
			string message=AddUser(userName,x => {
				Assert.IsFalse(AccessRig.Get<Control>(x,"listProv").Enabled);
				Assert.AreEqual(UserRules.GetTextProvider(),AccessRig.Get<Control>(x,"label4").Text);
				AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listProv").SelectedIndex=1;//all the same
			}).Single();
			Assert.AreEqual(UserRules.GetTextProvider(),message);
			message=AddUser(userName,x => AccessRig.Get<Control>(x,"textDoseSpotUserID").Text="12345").Single();
			StringAssert.Contains(message,"Another user has this DoseSpot User ID.");
			Assert.IsNull(Userods.GetUserByNameNoCache(userName));
			Assert.AreEqual("12345",UserOdPrefs.GetByUserAndFkeyType(userodErx.UserNum,UserOdFkeyType.Program).Single().ValueString);
			Assert.AreEqual(0,AddUser(userName,x => { }).Count);
			Assert.IsNotNull(Userods.GetUserByNameNoCache(userName));
			//An administrator chooses one.
			SignInWith(EnumPermType.SecurityAdmin);
			Assert.AreEqual(0,AddUser(AccessRig.NewName("new "),x => AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listProv").SelectedIndex=1).Count);
		}

		[TestMethod]
		public void AddUser_DoseSpotIds_AreComparedWithoutBlanksAroundThem() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.DefaultUserGroup,POut.Long(AccessRig.NewGroup())));
			Clinic clinic=ClinicT.CreateClinic(AccessRig.NewName("Clinic "));
			Clinics.RefreshCache();
			Userod[] arrayUserods={ AccessRig.NewUser(),AccessRig.NewUser() };
			string[] arrayIds={ AccessRig.NewName("d"),AccessRig.NewName("d") };
			UserOdPref MakePref(int i,long clinicNum,string valueString) {
				return new UserOdPref { UserNum=arrayUserods[i].UserNum,Fkey=Programs.GetCur(ProgramName.eRx).ProgramNum,FkeyType=UserOdFkeyType.Program,ClinicNum=clinicNum,ValueString=valueString };
			}
			UserOdPrefs.Insert(MakePref(0,0,arrayIds[0]));
			UserOdPrefs.Insert(MakePref(1,clinic.ClinicNum," "+arrayIds[1]+" "));
			UserOdPrefs.RefreshCache();
			SignInWith(EnumPermType.AddNewUser);
			string userName=AccessRig.NewName("new ");
			const string REFUSAL="Another user has this DoseSpot User ID.";
			StringAssert.Contains(AddUser(userName,x => {
				AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listClinic").SelectedIndex=0;
				AccessRig.Call(x,"butDoseSpotAdditional_Click");
			},form => AccessUserTests.TypeDoseSpotIdOfClinic(form,clinic.Abbr," "+arrayIds[0])).Single(),REFUSAL);
			foreach(string text in new[] { " "+arrayIds[0]+" ",arrayIds[1] }) {
				StringAssert.Contains(AddUser(userName,x => {
					AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listClinic").SelectedIndex=0;
					AccessRig.Get<Control>(x,"textDoseSpotUserID").Text=text;
				}).Single(),REFUSAL,text);
			}
			Assert.IsNull(Userods.GetUserByNameNoCache(userName));
		}

		[TestMethod]
		public void AddUser_BySomebodyRestrictedToClinics_GivesTheirOwnClinicsOnly() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.DefaultUserGroup,POut.Long(AccessRig.NewGroup())));
			Clinic clinicOwn=ClinicT.CreateClinic(AccessRig.NewName("Own "));
			Clinic clinicOther=ClinicT.CreateClinic(AccessRig.NewName("Other "));
			Clinics.RefreshCache();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",x => {
				x.ClinicIsRestricted=true;
				x.ClinicNum=clinicOwn.ClinicNum;
			},AccessRig.NewGroup(EnumPermType.AddNewUser));
			UserClinics.Sync(new List<UserClinic> { new UserClinic(clinicOwn.ClinicNum,Security.CurUser.UserNum) },Security.CurUser.UserNum);
			UserClinics.RefreshCache();
			string userName=AccessRig.NewName("new ");
			StringAssert.Contains(AddUser(userName,x => {
				CollectionAssert.AreEqual(new[] { clinicOwn.ClinicNum },AccessRig.Get<List<Clinic>>(x,"_listClinicsToGive").Select(y => y.ClinicNum).ToList());
				CollectionAssert.IsSubsetOf(new[] { clinicOwn.ClinicNum,clinicOther.ClinicNum },AccessRig.Get<List<Clinic>>(x,"_listClinics").Select(y => y.ClinicNum).ToList(),"Alerts: as before.");
				Assert.AreEqual(UserRules.GetTextClinics(),AccessRig.Get<Control>(x,"labelClinicsOfAdder").Text);
			}).Single(),"This user does not have a User Default Clinic set.");
			Assert.AreEqual(UserRules.GetTextClinics(),AddUser(userName,x => AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listClinic").SelectedIndex=0).Single());
			Assert.IsNull(Userods.GetUserByNameNoCache(userName));
			Assert.AreEqual(0,AddUser(userName,x => {
				AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listClinic").SelectedIndex=1;
				AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listClinicMulti").SetSelected(0);
			}).Count);
			Userod userodNew=Userods.GetUserByNameNoCache(userName);
			Assert.IsTrue(userodNew.ClinicIsRestricted);
			UserClinics.RefreshCache();
			CollectionAssert.AreEqual(new[] { clinicOwn.ClinicNum },UserClinics.GetForUser(userodNew.UserNum).Select(x => x.ClinicNum).ToList());
			Assert.AreEqual(UserRules.GetTextClinics(),UserRules.GetRefusalOfNewUser(0,false,isRestricted:true,new List<long> { clinicOwn.ClinicNum,clinicOther.ClinicNum }));
		}
		#endregion Add User without Security Admin

		#region A badge without a password
		[TestMethod]
		public void ABadge_OfAUserWithoutAPassword_SignsNobodyIn() {
			AccessRig.NewUser("",x => x.BadgeId="60606060");
			BadgeLogOnResult badgeLogOnResult=UserLogOn.CheckBadge("60606060");
			Assert.AreEqual(BadgeLogOnStatus.NoPassword,badgeLogOnResult.Status);
			Assert.IsNull(badgeLogOnResult.Userod);
			StringAssert.Contains(badgeLogOnResult.Message,"Ask your security admin for a password.");
		}

		///<summary>With domain login on, somebody with a Windows account needs no password of the program, and keeps the badge. A badge alone lets them choose none.</summary>
		[TestMethod]
		public void ABadge_OfAUserWithAWindowsAccount_SignsThemIn_WhileDomainLoginIsOn() {
			Userod userod=AccessRig.NewUser("",x => {
				x.BadgeId="60606061";
				x.DomainUser="example\\pat";
				x.IsPasswordResetRequired=true;
			});
			Assert.AreEqual(BadgeLogOnStatus.NoPassword,UserLogOn.CheckBadge("60606061").Status);
			using PrefsFor prefsFor=new PrefsFor((PrefName.DomainLoginEnabled,"1"));
			Assert.AreEqual(BadgeLogOnStatus.Found,UserLogOn.CheckBadge("60606061").Status);
			ApiConnection.NoteSignIn(userod,ApiAuthMethod.Badge);
			Security.CurUser=userod;
			PasswordResetStatus passwordResetStatus=UserLogOn.ResetPasswordIfRequired(userod,() => throw new AssertFailedException("No window for a new password."),out string message);
			Assert.AreEqual(PasswordResetStatus.SignInAnotherWay,passwordResetStatus);
			StringAssert.Contains(message,"Log on with your Windows account");
			Assert.IsTrue(Authentication.IsNoPassword(Userods.GetUserNoCache(userod.UserNum).Password));
			//Signed in with Windows they are asked for one, as before.
			ApiConnection.NoteSignIn(userod,ApiAuthMethod.Directory);
			Assert.AreEqual(PasswordResetStatus.Cancelled,UserLogOn.ResetPasswordIfRequired(userod,() => null,out _));
		}

		///<summary>eClinicalWorks keeps the passwords in its tight and full modes: a badge works as before then. In its stand-alone mode, and turned off, it is as without it.</summary>
		[TestMethod]
		public void ABadge_OfAUserWithoutAPassword_SignsThemIn_WhileEClinicalWorksKeepsThePasswords() {
			Userod userod=AccessRig.NewUser("",x => {
				x.BadgeId="60606062";
				x.IsPasswordResetRequired=true;
			});
			foreach((bool isOn,string mode,bool isFound) in new[] { (true,"0",true),(true,"1",false),(true,"2",true),(false,"0",false) }) {
				AccessRig.WithEcw(isOn,mode,() =>
					Assert.AreEqual(isFound ? BadgeLogOnStatus.Found : BadgeLogOnStatus.NoPassword,UserLogOn.CheckBadge("60606062").Status,isOn+mode));
			}
			//A badge alone lets them choose no password here either, and nobody tells them of a Windows account.
			ApiConnection.NoteSignIn(userod,ApiAuthMethod.Badge);
			Security.CurUser=userod;
			AccessRig.WithEcw(true,"0",() => {
				Assert.AreEqual(PasswordResetStatus.SignInAnotherWay,
					UserLogOn.ResetPasswordIfRequired(userod,() => throw new AssertFailedException("No window for a new password."),out string message));
				StringAssert.EndsWith(message,"Ask an administrator to give you a password.");
				Assert.IsFalse(message.Contains("Windows"));
			});
		}
		#endregion A badge without a password
	}
}
