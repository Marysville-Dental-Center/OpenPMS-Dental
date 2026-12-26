// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.1, 4.2 and section 11): a user's own password, the change asked for at sign-in, and an older stored form renewed, against the
// fake API: a new session first, the salted hash alone, and signing in that depends on none of it. Made-up passwords only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SecurityPasswordTests {
		private const string PASSWORD="Synthetic-Pass-77";
		private const string PATH="POST /userods/7/SetPasswordHash";
		private SecurityKit _kit=null!;
		private PasswordContainer _passwordContainer;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SecurityKit();
			_kit.Api.Serve(ApiOperations.SetUserodPasswordHash,call => null);
			_passwordContainer=Authentication.GenerateLoginDetailsSHA512(PASSWORD);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		///<summary>Neither the password nor its hash is anywhere but in the one request's body.</summary>
		private void AssertNothingLeaks(params string[] arrayTexts) {
			foreach(RecordedRequest recordedRequest in _kit.Server.GetRequests()) {
				Assert.IsFalse(recordedRequest.GetAllText().Contains(PASSWORD),recordedRequest.PathAndQuery);
				if(!recordedRequest.PathAndQuery.EndsWith("/SetPasswordHash",StringComparison.Ordinal)) {
					Assert.IsFalse(recordedRequest.GetAllText().Contains(_passwordContainer.Hash),recordedRequest.PathAndQuery);
				}
			}
			foreach(string text in arrayTexts.Append(_kit.GetLog())) {
				Assert.IsFalse(text.Contains(PASSWORD) || text.Contains(_passwordContainer.Hash) || text.Contains(_passwordContainer.Salt),text);
			}
		}

		[TestMethod]
		public void OwnPassword_InASessionOpenedForIt_AndTheProgramGoesOnWithThatOne() {
			ApiSession apiSessionWas=_kit.Session;
			Userods.UpdatePassword(Security.CurUser,_passwordContainer,isPasswordStrong:true);
			List<RecordedRequest> listRequests=_kit.Server.GetRequests();
			Assert.AreNotSame(apiSessionWas,_kit.Session);
			Assert.AreNotEqual(apiSessionWas.SessionNum,_kit.Session.SessionNum);
			JsonObject jsonObject=_kit.GetBody();
			CollectionAssert.AreEquivalent(new[] { "PasswordHash","IsStrong","Reason" },jsonObject.Select(x => x.Key).ToList());
			Assert.AreEqual(_passwordContainer.ToString(),jsonObject["PasswordHash"]!.GetValue<string>());
			Assert.AreEqual("Own",jsonObject["Reason"]!.GetValue<string>());
			Assert.AreEqual("Bearer "+_kit.Session.GetAccessToken(),listRequests.Last().GetHeader("Authorization"));
			AssertNothingLeaks();
			_kit.AssertRequests("POST /auth/sessions",PATH);
		}

		[TestMethod]
		public void OwnPassword_OfAnotherUser_IsNeverSentFromHere() {
			Assert.ThrowsExactly<InvalidOperationException>(() => PasswordSaves.SetOwn(new Userod { UserNum=8 },_passwordContainer,true,ApiAuthMethod.Password));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void OwnPassword_Refused_SaysWhy_WithoutTheHash() {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"password_is_user_name","Not this one.",x => x["detail"]="The password may not be the user name.");
			ApiException exception=Assert.ThrowsExactly<ApiException>(() => Userods.UpdatePassword(Security.CurUser,_passwordContainer,true));
			Assert.IsTrue(PasswordSaves.IsAboutPassword(exception));
			Assert.AreEqual("The password may not be the user name.",OpenPmsDental.SecurityAreaL.GetText(exception));
			AssertNothingLeaks(exception.ToString(),exception.ToLogLine());
		}

		#region The change asked for at sign-in
		private static NewPassword MakeNewPassword(PasswordContainer passwordContainer) {
			return new NewPassword { Container=passwordContainer,IsStrong=true,Typed=PASSWORD };
		}

		[TestMethod]
		public void AskedForAtSignIn_IsStored_AndDone() {
			Security.CurUser.IsPasswordResetRequired=true;
			Assert.AreEqual(PasswordResetStatus.Changed,UserLogOn.ResetPasswordIfRequired(Security.CurUser,() => MakeNewPassword(_passwordContainer),out string message));
			Assert.AreEqual("",message);
			Assert.IsFalse(Security.CurUser.IsPasswordResetRequired);
			AssertNothingLeaks();
			_kit.AssertRequests("POST /auth/sessions",PATH);
		}

		[TestMethod]
		public void AskedForAtSignIn_TheApiAway_OrRefusing_SignsInWithTheOldOne() {
			foreach(FakeSetupListsApi.Refusal? refusal in new[] { null,new FakeSetupListsApi.Refusal(403,"sign_in_again","Sign in again."),
				new FakeSetupListsApi.Refusal(422,"invalid_hash","Not a hash."),new FakeSetupListsApi.Refusal(500,"internal_error","Broken.") }) {
				Security.CurUser.IsPasswordResetRequired=true;
				if(refusal==null) {
					PasswordSaves.FuncOpenAgainOverride=x => throw new ApiUnavailableException("createAuthSession","Not answering.");
				}
				else {
					PasswordSaves.FuncOpenAgainOverride=x => _kit.Session;
					_kit.Api.RefusalNext=refusal;
				}
				Assert.AreEqual(PasswordResetStatus.NotSaved,UserLogOn.ResetPasswordIfRequired(Security.CurUser,() => MakeNewPassword(_passwordContainer),out string message));
				Assert.IsTrue(Security.CurUser.IsPasswordResetRequired,"Asked again at the next log on.");
				StringAssert.Contains(message,"at your next log on.");
				if(refusal==null) {
					Assert.AreEqual("Your password must be changed, but the OpenPMS API is not answering. You will be asked again at your next log on.",message);
				}
				AssertNothingLeaks(message);
			}
		}

		///<summary>Only these are about what was typed; nothing else holds anybody at the log-on window.</summary>
		[TestMethod]
		public void OnlyARefusalOfWhatWasTyped_AsksForAnotherPassword() {
			CollectionAssert.AreEqual(new[] { "password_blank","password_not_strong","password_is_user_name" },
				new[] { "password_blank","password_not_strong","password_is_user_name","invalid_hash","user_not_available","validation_failed","idempotency_mismatch","" }
				.Where(x => PasswordSaves.IsAboutPassword(new ApiException("setUserodPasswordHash",422,x,"","Refused."))).ToArray());
			Assert.IsFalse(PasswordSaves.IsAboutPassword(new ApiException("setUserodPasswordHash",409,"password_not_strong","","Refused.")));
		}

		///<summary>A badge shows no password: the API hears that it was a badge, and the user is let in and asked again when it takes no new one.</summary>
		[TestMethod]
		public void AskedForAfterABadge_SaysBadge_AndSignsIn() {
			ApiAuthMethod? apiAuthMethod=null;
			Security.CurUser.IsPasswordResetRequired=true;
			ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Badge);
			try {
				PasswordSaves.FuncOpenAgainOverride=x => {
					apiAuthMethod=x;
					return _kit.Session;
				};
				Assert.IsFalse(UserLogOn.IsPresentPasswordAsked(Security.CurUser),"None is stored.");
				Security.CurUser.SetPassword(Authentication.GenerateLoginDetailsSHA512("Synthetic-1"));
				Assert.IsTrue(UserLogOn.IsPresentPasswordAsked(Security.CurUser));
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"sign_in_again","Sign in again.");
				Assert.AreEqual(PasswordResetStatus.NotSaved,UserLogOn.ResetPasswordIfRequired(Security.CurUser,() => MakeNewPassword(_passwordContainer),out _));
				Assert.AreEqual(ApiAuthMethod.Badge,apiAuthMethod);
				NewPassword newPassword=MakeNewPassword(_passwordContainer);
				newPassword.IsPresentPasswordChecked=true;
				Assert.AreEqual(PasswordResetStatus.Changed,UserLogOn.ResetPasswordIfRequired(Security.CurUser,() => newPassword,out _));
				Assert.AreEqual(ApiAuthMethod.Password,apiAuthMethod,"They have just shown it.");
				Assert.AreEqual(ApiAuthMethod.Badge,ApiConnection.GetAuthMethod(Security.CurUser),"The sign-in was the badge's all the same.");
			}
			finally {
				ApiConnection.EndSession();
			}
		}
		#endregion The change asked for at sign-in

		#region An older stored form
		[TestMethod]
		public void Renewal_IsSentOnceItsUserIsSignedIn_InTheBackground() {
			PasswordSaves.KeepRenewal(SecurityKit.UserNumMe,_passwordContainer);
			_kit.AssertRequests();
			Security.IsUserLoggedIn=true;
			JsonObject jsonObject=_kit.GetBody();
			CollectionAssert.AreEquivalent(new[] { "PasswordHash","Reason" },jsonObject.Select(x => x.Key).ToList());
			Assert.AreEqual("Upgrade",jsonObject["Reason"]!.GetValue<string>());
			Assert.AreEqual("true",_kit.Server.GetRequests().Last().GetHeader("Openpms-Background"));
			AssertNothingLeaks();
			_kit.AssertRequests(PATH);
			Security.IsUserLoggedIn=true;
			_kit.AssertRequests();//once
		}

		[TestMethod]
		public void Renewal_OfWhoeverElseTypedAPassword_IsForgotten_AndAFailureSaysNothing() {
			PasswordSaves.KeepRenewal(8,_passwordContainer);//Change User of a signature box
			PasswordSaves.SendRenewal(SecurityKit.UserNumMe);
			PasswordSaves.SendRenewal(8);
			_kit.AssertRequests();
			PasswordSaves.KeepRenewal(SecurityKit.UserNumMe,_passwordContainer);
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"sign_in_again","Sign in again.");
			PasswordSaves.SendRenewal(SecurityKit.UserNumMe);
			StringAssert.Contains(_kit.GetLog(),"sign_in_again");
			AssertNothingLeaks();
		}
		#endregion An older stored form

		#region The new session
		[TestMethod]
		public void OpenAgain_TakesThePlaceOfTheOpenSession_AndKeepsItsUnansweredSaves() {
			ApiSignInSession apiSignInSession=new ApiSignInSession(() => ApiSession.Open(_kit.Transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1"),TimeProvider.System,
				() => DateTimeOffset.UtcNow,x => { });
			ApiSession apiSessionFirst=apiSignInSession.GetSession(null);
			ApiSession apiSession=apiSignInSession.OpenAgain(() => ApiSession.Open(_kit.Transport,TimeProvider.System,7,ApiAuthMethod.Directory,"WORKSTATION-1"),out ApiSession? apiSessionFormer);
			Assert.AreSame(apiSessionFirst,apiSessionFormer);
			Assert.AreSame(apiSession,apiSignInSession.GetSession(null));
			Assert.AreSame(apiSessionFirst.KeptSaves,apiSession.KeptSaves);
			StringAssert.Contains(_kit.GetBody().ToJsonString(),"\"AuthMethod\":\"Directory\"");
			Assert.ThrowsExactly<ApiUnavailableException>(() => apiSignInSession.OpenAgain(() => throw new ApiUnavailableException("createAuthSession","Not answering."),out _));
			Assert.AreSame(apiSession,apiSignInSession.GetSession(null),"The open one stays.");
			_kit.Server.EndAllSessions();
			Assert.ThrowsExactly<ApiException>(() => apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)));
			Assert.AreEqual(401,Assert.ThrowsExactly<ApiException>(() => apiSignInSession.OpenAgain(() => ApiSession.Open(_kit.Transport,TimeProvider.System,7,ApiAuthMethod.Password,"W"),out _))
				.Status,"One that the API ended before its time is not replaced here either.");
		}

		///<summary>A password that must be changed at sign-in is saved before anything else, so its session is the sign-in's first: the practice's time comes with it too (API-CLOCK).</summary>
		[TestMethod]
		public void OpenAgain_AsTheFirstSession_KnowsThePracticesTime() {
			ApiSignInSession apiSignInSession=new ApiSignInSession(() => throw new AssertFailedException("Opened already."),TimeProvider.System,() => DateTimeOffset.UtcNow,x => { });
			Assert.IsNull(apiSignInSession.GetPracticeTime());
			ApiSession apiSession=apiSignInSession.OpenAgain(() => ApiSession.Open(_kit.Transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1"),out ApiSession? apiSessionFormer);
			Assert.IsNull(apiSessionFormer);
			Assert.AreSame(apiSession,apiSignInSession.GetSession(null));
			Assert.IsTrue(apiSignInSession.GetPracticeTime()!.IsPracticeZone);
		}
		#endregion The new session
	}
}
