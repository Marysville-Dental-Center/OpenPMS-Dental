// RD-9 (docs/port-notes/READS-RD9.md, section 2): the sign-in's questions, asked of the service with the certificate alone: what is sent, what is kept, and what is said when it refuses.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SignInFromApiTests {
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private const string ETAG="\"names-1\"";
		private FakeApiServer _server=null!;
		private SignInFromApi _source=null!;
		private readonly List<string> _listLog=new List<string>();
		private AuthSignInScreen _screen=null!;
		private AuthDirectoryUsers _users=null!;
		private (int status,string code,int retryAfter)? _refusal;

		[TestInitialize]
		public void TestInitialize() {
			_refusal=null;
			_screen=new AuthSignInScreen { IsBadgeAlone=true,Users=new List<AuthSignInScreenUser> { new AuthSignInScreenUser { UserNum=12,UserName="alpha" },new AuthSignInScreenUser { UserNum=15,UserName="zeta" } } };
			_users=new AuthDirectoryUsers { Account="jsmith",Items=new List<AuthDirectoryUser> { User(12,"alpha"),User(15,"zeta") } };
			_server=ApiTestKit.StartServer();
			_server.FuncRaw=Answer;
			ApiTransport apiTransport=ApiTestKit.CreateTransport(_server.Address,_listLog);
			_source=new SignInFromApi(() => apiTransport);
		}

		[TestCleanup]
		public void TestCleanup() {
			_server.Dispose();
		}

		private static AuthDirectoryUser User(long userNum,string userName,bool isLockedOut=false) {
			return new AuthDirectoryUser { UserNum=userNum,UserName=userName,DisplayName=userName,IsLockedOut=isLockedOut,FailedAttempts=isLockedOut ? 5 : 0 };
		}

		private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			string path=recordedRequest.PathAndQuery;
			if(!path.Contains("/auth/signinscreen") && !path.Contains("/auth/directory")) {
				return null;
			}
			if(_refusal!=null) {
				FakeRawAnswer refused=Json(new { type="about:blank",title="Refused",status=_refusal.Value.status,code=_refusal.Value.code,detail="Refused." },_refusal.Value.status);
				refused.ContentType="application/problem+json";
				refused.DictHeaders["Retry-After"]=_refusal.Value.retryAfter.ToString();
				return refused;
			}
			if(path.EndsWith("/auth/signinscreen")) {
				if(recordedRequest.GetHeader("If-None-Match")==ETAG) {
					return new FakeRawAnswer { Status=304,DictHeaders=new Dictionary<string,string> { ["ETag"]=ETAG } };
				}
				FakeRawAnswer names=Json(_screen);
				names.DictHeaders["ETag"]=ETAG;
				return names;
			}
			if(path.EndsWith("/auth/directory")) {
				return Json(new AuthDirectory { Enabled=true,IsUsable=true,Path="LDAP://DC=example,DC=local",DomainObjectGuid=GUID,Unusable="" });//the service sends null; this program's JSON leaves null out
			}
			return path.EndsWith("/Attempts") ? Json(new AuthDirectoryAttempt { Outcome="Recorded",Items=_users.Items }) : Json(_users);
		}

		private static FakeRawAnswer Json(object value,int status=200) {
			return new FakeRawAnswer { Status=status,Body=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options)) };
		}

		private List<string> GetAsked() {
			return _server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring(x.PathAndQuery.IndexOf("/auth"))+(x.Body=="" ? "" : " "+x.Body)).ToList();
		}

		[TestMethod]
		public void TheWindow_IsAskedForOnceForEachOpening_AndNotReadAgainWhileItIsTheSame() {
			_source.Open();
			CollectionAssert.AreEqual(new[] { "alpha","zeta" },_source.GetUserNames(false));
			Assert.AreEqual("zeta",_source.GetUserName(15));
			Assert.AreEqual("",_source.GetUserName(99));
			Assert.IsTrue(_source.IsBadgeAlone);
			Assert.IsFalse(_source.IsNameTyped);
			Assert.IsFalse(_source.HasUsersOfCentralManager());
			Assert.AreEqual(1,_server.GetRequests().Count);
			_source.Open();
			Assert.AreEqual(ETAG,_server.GetRequests()[1].GetHeader("If-None-Match"));
			CollectionAssert.AreEqual(new[] { "alpha","zeta" },_source.GetUserNames(false),"304: as before.");
			Assert.IsTrue(_server.GetRequests().All(x => x.GetHeader("Authorization")==""),"With the certificate alone.");
		}

		[TestMethod]
		public void AnAccount_FindsItsUsers_AndTheAttemptNamesThem() {
			List<Userod> listUserods=_source.GetUsersOfAccount(GUID+"\\jsmith");
			CollectionAssert.AreEqual(new[] { 12L,15L },listUserods.Select(x => x.UserNum).ToArray());
			Assert.AreEqual(GUID+"\\jsmith",listUserods[0].DomainUser);
			Assert.IsFalse(listUserods.Exists(x => _source.IsLockedOut(x)));
			_users.Items=new List<AuthDirectoryUser> { User(12,"alpha",isLockedOut:true) };
			List<Userod> listAfter=_source.RecordAttempt(listUserods.Take(1).ToList(),false);
			Assert.IsTrue(_source.IsLockedOut(listAfter.Single()),"The answer of the attempt says it.");
			RecordAuthDirectoryAttemptRequest request=JsonSerializer.Deserialize<RecordAuthDirectoryAttemptRequest>(_server.GetRequests().Last().Body,ApiJson.Options)!;
			Assert.AreEqual("jsmith",request.Account);
			Assert.IsFalse(request.Succeeded);
			CollectionAssert.AreEqual(new[] { 12L },request.UserNums);
			_users.Items=new List<AuthDirectoryUser> { User(12,"alpha") };
			Assert.IsFalse(_source.IsLockedOut(_source.GetUsersOfAccount(GUID+"\\jsmith").Single()),"The lock is over when the service says so.");
			Assert.AreEqual(0,_source.GetUsersOfAccount("").Count,"Nothing to ask about.");
			Assert.IsFalse(_listLog.Exists(x => x.Contains("jsmith")),"An account name is never logged.");
		}

		[TestMethod]
		public void ABadge_IsAskedAboutAtEachSwipe() {
			_users=new AuthDirectoryUsers { Account="jsmith",Outcome="Found",Items=new List<AuthDirectoryUser> { User(12,"alpha") } };
			for(int i=0;i<2;i++) {
				SignInBadge signInBadge=_source.FindBadge("00004711");
				Assert.AreEqual(SignInBadgeOutcome.Found,signInBadge.Outcome);
				Assert.AreEqual(GUID+"\\jsmith",signInBadge.Userod!.DomainUser);
			}
			Assert.AreEqual(2,_server.GetRequests().Count(x => x.Body.Contains("BadgeNumber")));
			_users=new AuthDirectoryUsers { Outcome="Found",Items=new List<AuthDirectoryUser> { User(12,"alpha") } };
			Assert.AreEqual("",_source.FindBadge("00004711").Userod!.DomainUser,"Linked to no account.");
			foreach((string outcome,SignInBadgeOutcome expected) in new[] { ("Several",SignInBadgeOutcome.Several),("EndOnly",SignInBadgeOutcome.EndOnly),("NotFound",SignInBadgeOutcome.NotFound),
				("SomethingNew",SignInBadgeOutcome.NotFound) })
			{
				_users=new AuthDirectoryUsers { Outcome=outcome };
				SignInBadge signInBadge=_source.FindBadge("00004711");
				Assert.AreEqual(expected,signInBadge.Outcome,outcome);
				Assert.IsNull(signInBadge.Userod);
			}
			Assert.IsFalse(_listLog.Exists(x => x.Contains("4711")),"A badge number is never logged.");
		}

		[TestMethod]
		public void ARefusal_SaysWhatToDo() {
			Assert.AreEqual("jsmith",_source.GetAccountOfUser(12));
			_refusal=(429,SignInFromApi.CODE_RATE_LIMITED,37);
			ApiException apiException=Assert.Throws<ApiException>(() => _source.GetAccountOfUser(12));
			StringAssert.Contains(SignInFromApi.GetText(apiException),"37 seconds");
			StringAssert.Contains(SignInFromApi.GetText(apiException),"type your Windows account");
			_refusal=(409,SignInFromApi.CODE_NAMES_NOT_SHOWN,0);
			StringAssert.Contains(SignInFromApi.GetText(Assert.Throws<ApiException>(() => _source.GetAccountOfUser(12))),"Type your Windows account");
		}

		///<summary>A test begins with the way of before version 1.0 (tests/Shared/TestAreas.cs): both switches are off, and one alone changes nothing.</summary>
		[TestMethod]
		public void InThisBuild_TheDatabaseAnswers() {
			Assert.IsInstanceOfType(SignInSource.Get(),typeof(SignInFromDatabase));
			try {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
				Assert.IsInstanceOfType(SignInSource.Get(),typeof(SignInFromDatabase));
				ApiRouting.FuncIsReadRoutedOverride=x => true;
				Assert.IsInstanceOfType(SignInSource.Get(),typeof(SignInFromApi));
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
				Assert.IsInstanceOfType(SignInSource.Get(),typeof(SignInFromDatabase));
			}
			finally {
				DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
	}
}
