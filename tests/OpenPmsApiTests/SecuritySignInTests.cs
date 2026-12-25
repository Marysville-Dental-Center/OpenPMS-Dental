// MA-ROUTE-SECURITY (docs/port-notes/MA-ROUTE-SECURITY.md) and API-RECONNECT (docs/specs/openpms-api-mode.md, 3.13): whose session the program works in, through the real ApiConnection and
// against the fake API: a session is its own user's, in every area, however the user changed; and what it says of the clinic and of how the user signed in. Made-up users only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SecuritySignInTests {
		private SecurityKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			ApiConnection.EndSession();
			_kit=new SecurityKit();
			ApiRows.FuncGetSessionOverride=null;
			PasswordSaves.FuncOpenAgainOverride=null;
			ApiConnection.TransportOverride=_kit.Transport;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiConnection.EndSession();
			ApiConnection.TransportOverride=null;
			_kit.Dispose();
		}

		private static void SignIn(long userNum,ApiAuthMethod apiAuthMethod=ApiAuthMethod.Password,bool isRestricted=false) {
			Userod userod=new Userod { UserNum=userNum,UserName="User"+userNum,ClinicIsRestricted=isRestricted };
			ApiConnection.NoteSignIn(userod,apiAuthMethod);
			Security.CurUser=userod;
		}

		///<summary>The guard for every area: they all take the session from here.</summary>
		[TestMethod]
		public void ASession_IsNeverGivenToAnotherUser() {
			SignIn(7);
			ApiSession apiSession7=ApiConnection.GetSession();
			long generationSignIn7=ApiConnection.GetGenerationSignIn();
			Assert.AreSame(apiSession7,ApiConnection.GetSession());
			SignIn(8);//nobody ended the session
			Assert.IsNull(ApiConnection.GetCapabilities());
			Assert.IsNull(ApiConnection.GetEvents());
			ApiSession apiSession8=ApiConnection.GetSession();
			Assert.AreEqual((7L,8L),(apiSession7.UserNum,apiSession8.UserNum));
			Assert.AreEqual("signed_out",Assert.ThrowsExactly<ApiException>(() => ApiConnection.GetSession(generationSignIn7)).Code,"Work of the user before is not done as the next one.");
			Assert.IsTrue(SpinWait.SpinUntil(() => !apiSession7.IsOpen,TimeSpan.FromSeconds(20)),"It is ended, not only put away.");
			Security.CurUser=null;
			Assert.ThrowsExactly<ApiConfigurationException>(() => ApiConnection.GetSession());
		}

		///<summary>Also when the user before never had a session: work asked in their sign-in opens none for the next one.</summary>
		[TestMethod]
		public void WorkOfTheUserBefore_WhoHadNoSession_IsNotDoneAsTheNextOne() {
			SignIn(7);
			long generationSignIn7=ApiConnection.GetGenerationSignIn();
			SignIn(8);
			Assert.AreEqual("signed_out",Assert.ThrowsExactly<ApiException>(() => ApiConnection.GetSession(generationSignIn7)).Code);
			_kit.AssertRequests();
		}

		[TestMethod]
		public void ASessionStillBeingOpened_WhenTheUserChanges_IsNotKept() {
			SignIn(7);
			_kit.Server.CreateDelayMs=700;
			System.Threading.Tasks.Task<ApiException?> task=System.Threading.Tasks.Task.Run<ApiException?>(() => {
				try {
					ApiConnection.GetSession();
					return null;
				}
				catch(ApiException ex) {
					return ex;
				}
			});
			Assert.IsTrue(SpinWait.SpinUntil(() => _kit.Server.GetRequests().Count>0,TimeSpan.FromSeconds(20)));
			SignIn(8);
			_kit.Server.CreateDelayMs=0;
			Assert.AreEqual(8,ApiConnection.GetSession().UserNum);
			Assert.AreEqual("signed_out",task.Result?.Code);
			Assert.AreEqual(8,ApiConnection.GetSession().UserNum);
		}

		///<summary>The first one's new password is refused, the log-on window stays open, and somebody else signs in.</summary>
		[TestMethod]
		public void APasswordRefusedAtLogOn_ThenAnotherUser_WhoWorksInTheirOwnSession() {
			_kit.Api.Serve(ApiOperations.SetUserodPasswordHash,call => null);
			SignIn(8);
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"password_not_strong","Choose another one.");
			Assert.ThrowsExactly<ApiException>(() => PasswordSaves.SetOwn(Security.CurUser,Authentication.GenerateLoginDetailsSHA512("Synthetic-1"),false,ApiAuthMethod.Password));
			SignIn(9);
			Assert.AreEqual(9,ApiConnection.GetSession().UserNum);
			_kit.Server.ClearRequests();
			PasswordSaves.SetOwn(Security.CurUser,Authentication.GenerateLoginDetailsSHA512("Synthetic-Pass-2"),true,ApiAuthMethod.Password);
			RecordedRequest recordedRequest=_kit.Server.GetRequests().Single(x => x.PathAndQuery.EndsWith("/SetPasswordHash",StringComparison.Ordinal));
			StringAssert.Contains(recordedRequest.PathAndQuery,"/userods/9/");
			Assert.AreEqual("Bearer "+ApiConnection.GetSession().GetAccessToken(),recordedRequest.GetHeader("Authorization"));
			Assert.AreEqual(9,ApiConnection.GetSession().UserNum);
		}

		[TestMethod]
		public void Settings_OfTwoUsers_GoInTheirOwnSessions() {
			_kit.Api.Serve(ApiOperations.SetUserOdPrefs,call => null);
			SignIn(7);
			ApiConnection.GetSession();
			UserOdPrefs.Insert(new UserOdPref { UserNum=7,FkeyType=UserOdFkeyType.TaskCollapse,ValueString="1" });
			SignIn(8);//without a word to the settings of the user before
			UserSettings.SendWaiting();
			Assert.IsFalse(_kit.Server.GetRequests().Any(x => x.PathAndQuery.EndsWith("/userodprefs/Set",StringComparison.Ordinal)),"Not in the next user's name.");
			UserOdPrefs.Insert(new UserOdPref { UserNum=8,FkeyType=UserOdFkeyType.TaskCollapse,ValueString="0" });
			UserSettings.SendWaiting();
			Assert.AreEqual("0",_kit.GetBody()["Items"]![0]!["ValueString"]!.GetValue<string>());
			Assert.AreEqual("Bearer "+ApiConnection.GetSession().GetAccessToken(),_kit.Server.GetRequests().Last(x => x.Body!="").GetHeader("Authorization"));
		}

		///<summary>Before the sign-in has chosen a clinic, the session names none: not the one of the user before.</summary>
		[TestMethod]
		public void TheClinic_IsNeverTheOneOfTheUserBefore() {
			SecurityKit.SetPref(PrefName.EasyNoClinics,"0");
			SecurityKit.SetPref(PrefName.ClinicTrackLast,"None");
			try {
				SignIn(7);
				Clinics.SetClinicNum(2);
				Assert.AreEqual(2,ApiConnection.GetClinicNum());
				SignIn(8);
				Assert.IsNull(ApiConnection.GetClinicNum());
				ApiConnection.GetSession();
				Assert.IsNull(_kit.GetBody()["ClinicNum"]);
				Security.CurUser.ClinicNum=1;
				Clinics.LoadClinicNumForUser();
				Assert.AreEqual(1,ApiConnection.GetClinicNum());
				SignIn(7);
				Assert.IsNull(ApiConnection.GetClinicNum());
			}
			finally {
				Clinics.SetClinicNum(0);
				SecurityKit.SetPref(PrefName.EasyNoClinics,"1");
			}
		}

		[TestMethod]
		public void HowTheUserSignedIn_IsToldAsItWas() {
			SignIn(7,ApiAuthMethod.Badge);
			ApiConnection.GetSession();
			Assert.AreEqual("Badge",_kit.GetBody()["AuthMethod"]!.GetValue<string>());
			ApiConnection.EndSession();
			Assert.AreEqual(ApiAuthMethod.Password,ApiConnection.GetAuthMethod(new Userod { UserNum=7 }),"Of that sign-in only.");
			SignIn(8,ApiAuthMethod.OperatingSystem);
			Assert.AreEqual(ApiAuthMethod.OperatingSystem,ApiConnection.GetAuthMethod(Security.CurUser));
			Assert.AreEqual(ApiAuthMethod.Password,ApiConnection.GetAuthMethod(new Userod { UserNum=9 }));
		}
	}
}
