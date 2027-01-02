// API-0: the transport, the certificates and the session against the fake API (docs/specs/openpms-api-mode.md, section 3.11). The connection
// settings tool's Test (API-0b, section 3.9) is in ConnectionTestTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiTransportTests {
		private const long UserNum=7;

		private static ApiSession OpenSession(ApiTransport apiTransport,TimeProvider timeProvider) {
			return ApiSession.Open(apiTransport,timeProvider,UserNum,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
		}

		[TestMethod]
		public void Health_NeedsOnlyTheCertificate_AndBothCertificatesAreChecked() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiResponse<SystemHealth> apiResponse=apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth));
			Assert.AreEqual(200,apiResponse.Status);
			Assert.AreEqual("Ok",apiResponse.Value!.Status);
			RecordedRequest recordedRequest=fakeApiServer.GetRequests().Single();
			Assert.AreEqual("",recordedRequest.GetHeader("Authorization"),"No token for getHealth.");
			Assert.AreEqual(ApiTestKit.Pki.Client.Thumbprint,recordedRequest.ClientThumbprint,"The workstations' client certificate was presented.");
			Assert.AreEqual("/api/v1/health",recordedRequest.PathAndQuery);
		}

		[TestMethod]
		public void Health_503WithItsOwnSchema_IsReadWhenTheCallAcceptsIt() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.IsHealthDown=true;
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth)));
			Assert.AreEqual(503,apiException.Status);
			ApiResponse<SystemHealth> apiResponse=apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth) { StatusesAsAnswer=new[] { 503 } });
			Assert.AreEqual(503,apiResponse.Status);
			Assert.AreEqual("Down",apiResponse.Value!.Dependencies.Single(x => x.Name=="database").Status);
		}

		[TestMethod]
		public void Capabilities_AreRead_AndServeNoAreaOfThisBuild() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			SystemCapabilities systemCapabilities=apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			Assert.AreEqual("America/Los_Angeles",systemCapabilities.TimeZone);
			Assert.AreEqual("1.0",systemCapabilities.ApiVersion);
			Assert.AreEqual(0,ApiRouting.GetAreasServed(systemCapabilities).Count);
			Assert.IsTrue(ApiRouting.IsServed(systemCapabilities,new[] { "createAuthSession","signOutAuthSession" }));
			Assert.IsFalse(ApiRouting.IsServed(systemCapabilities,new[] { "getAppointment" }),"A part that is turned off serves nothing.");
			Assert.IsFalse(ApiRouting.IsServed(systemCapabilities,new[] { "createAuthSession","listFrontdeskDevices" }),"Every operation must be listed.");
			Assert.IsFalse(ApiRouting.IsServed(systemCapabilities,Array.Empty<string>()));
			Assert.IsTrue(fakeApiServer.GetRequests().Last().GetHeader("Authorization").StartsWith("Bearer at-",StringComparison.Ordinal));
		}

		[TestMethod]
		public void Session_OpensForTheUser_WithMethodClient_AndNoPassword() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			Assert.IsTrue(apiSession.IsOpen);
			RecordedRequest recordedRequest=fakeApiServer.GetRequests().Single();
			Assert.AreEqual("POST",recordedRequest.Method);
			Assert.AreEqual("/api/v1/auth/sessions",recordedRequest.PathAndQuery);
			StringAssert.Contains(recordedRequest.Body,"\"Method\":\"Client\"");
			StringAssert.Contains(recordedRequest.Body,"\"UserNum\":7");
			StringAssert.Contains(recordedRequest.Body,"\"AuthMethod\":\"Password\"");
			StringAssert.Contains(recordedRequest.Body,"\"SessionName\":\"EXAMPLE-WS1\"");
			StringAssert.Contains(recordedRequest.Body,"\"LogSource\":\"None\"","What is done in the session is logged as the program logs it.");
			StringAssert.Contains(recordedRequest.Body,"\"ClientVersion\":\""+ApiSession.GetClientVersion()+"\"","The same as in the heartbeat.");
			Assert.IsTrue(ApiSession.GetClientVersion().Length>0 && ApiSession.GetClientVersion().Length<=50);
			Assert.IsFalse(recordedRequest.Body.Contains("LogComputerName",StringComparison.Ordinal),"The log names the computer by SessionName, unless another name is given.");
			Assert.AreEqual(32,recordedRequest.GetHeader("Idempotency-Key").Length,"Every POST that takes one carries an Idempotency-Key.");
		}

		///<summary>On a remote desktop the Audit Trail names two computers (Security.GetComplexComputerName), while computerpref knows only the first.</summary>
		[TestMethod]
		public void Session_OnARemoteDesktop_GivesTheLogBothComputers() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession.Open(apiTransport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"EXAMPLE-WS1",null,"EXAMPLE-WS1, EXAMPLE-TS1");
			string body=fakeApiServer.GetRequests().Single().Body;
			StringAssert.Contains(body,"\"SessionName\":\"EXAMPLE-WS1\"");
			StringAssert.Contains(body,"\"LogComputerName\":\"EXAMPLE-WS1, EXAMPLE-TS1\"");
		}

		[TestMethod]
		public void NoRequest_EverCarriesAPasswordOrACredential() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			using(ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog,manualTimeProvider)) {
				ApiSession apiSession=OpenSession(apiTransport,manualTimeProvider);
				apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities));
				manualTimeProvider.Advance(TimeSpan.FromMinutes(15));
				apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities));
				apiSession.SignOut();
			}
			List<RecordedRequest> listRequests=fakeApiServer.GetRequests();
			Assert.IsTrue(listRequests.Count>=5,"Open, read, refresh, read, sign out.");
			foreach(RecordedRequest recordedRequest in listRequests) {
				//AuthMethod says how the program signed the user in ("Password": its own sign-in); no password goes with it.
				string text=recordedRequest.GetAllText().Replace("\"AuthMethod\":\"Password\"","");
				foreach(string forbidden in new[] { "password","passwd","pwd","pass\"","secret","hash","salt","MySqlPassword","dpapi1$" }) {
					Assert.IsFalse(text.IndexOf(forbidden,StringComparison.OrdinalIgnoreCase)>=0,"'"+forbidden+"' in: "+text);
				}
				Assert.AreEqual("127.0.0.1:"+fakeApiServer.Address.Split(':')[1],recordedRequest.Host,"Only the configured host.");
			}
		}

		[TestMethod]
		public void Refresh_IsLazy_RotatesTheRefreshToken_AndCountsOnTheWorkstationsClock() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			//The workstation's clock is a day off the server's: the lifetime the answer gives counts, not its absolute expiry.
			manualTimeProvider.Advance(TimeSpan.FromDays(1));
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog,manualTimeProvider);
			ApiSession apiSession=OpenSession(apiTransport,manualTimeProvider);
			string accessToken1=apiSession.GetAccessToken();
			Assert.AreEqual(0,fakeApiServer.CountRefreshes,"No refresh while the token is fresh, whatever the clocks say.");
			manualTimeProvider.Advance(TimeSpan.FromMinutes(13));
			Assert.AreEqual(accessToken1,apiSession.GetAccessToken());
			Assert.AreEqual(0,fakeApiServer.CountRefreshes,"Nothing on a timer.");
			manualTimeProvider.Advance(TimeSpan.FromMinutes(1.5));
			string accessToken2=apiSession.GetAccessToken();
			Assert.AreNotEqual(accessToken1,accessToken2,"Refreshed within a minute of the expiry.");
			Assert.AreEqual(1,fakeApiServer.CountRefreshes);
			manualTimeProvider.Advance(TimeSpan.FromMinutes(14.5));
			Assert.AreNotEqual(accessToken2,apiSession.GetAccessToken(),"The rotated refresh token works: no reuse.");
			Assert.AreEqual(2,fakeApiServer.CountRefreshes);
		}

		[TestMethod]
		public void Refresh_TwoThreadsAtOnce_RefreshOnce() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog,manualTimeProvider);
			ApiSession apiSession=OpenSession(apiTransport,manualTimeProvider);
			manualTimeProvider.Advance(TimeSpan.FromMinutes(14.5));
			fakeApiServer.RefreshDelayMs=300;
			string[] arrayTokens=new string[4];
			Exception?[] arrayExceptions=new Exception?[4];
			Thread[] arrayThreads=Enumerable.Range(0,4).Select(i => new Thread(() => {
				try {
					arrayTokens[i]=apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!.TimeZone;
					arrayTokens[i]=apiSession.GetAccessToken();
				}
				catch(Exception ex) {
					arrayExceptions[i]=ex;
				}
			})).ToArray();
			foreach(Thread thread in arrayThreads) {
				thread.Start();
			}
			foreach(Thread thread in arrayThreads) {
				thread.Join();
			}
			Assert.IsTrue(arrayExceptions.All(x => x==null),string.Join(" | ",arrayExceptions.Where(x => x!=null)));
			Assert.AreEqual(1,fakeApiServer.CountRefreshes,"One refresh: a refresh token used twice would end the session.");
			Assert.AreEqual(1,arrayTokens.Distinct().Count());
		}

		[TestMethod]
		public void Unauthorized_RefreshesOnce_AndSendsAgain() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			fakeApiServer.RejectCurrentAccessTokens();
			ApiResponse<SystemCapabilities> apiResponse=apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities));
			Assert.AreEqual(200,apiResponse.Status);
			Assert.AreEqual(1,fakeApiServer.CountRefreshes);
		}

		[TestMethod]
		public void EndedSession_FailsWithSignInAgain_AndIsNotReopened() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			fakeApiServer.EndAllSessions();
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)));
			Assert.AreEqual(ApiSession.MessageEnded,apiException.Message);
			Assert.IsFalse(apiSession.IsOpen);
			Assert.AreEqual(1,fakeApiServer.GetRequests().Count(x => x.PathAndQuery=="/api/v1/auth/sessions"),"No new session was opened.");
		}

		[TestMethod]
		public void SignOut_EndsTheSession_Revoke_UsesDelete() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog,manualTimeProvider);
			ApiSession apiSession=OpenSession(apiTransport,manualTimeProvider);
			//The access token expired while the user was idle: the sign-out refreshes first (SignOut needs a valid token).
			manualTimeProvider.Advance(TimeSpan.FromMinutes(20));
			Assert.IsTrue(apiSession.SignOut());
			Assert.IsFalse(apiSession.IsOpen);
			Assert.AreEqual(1,fakeApiServer.CountSignOuts);
			Assert.AreEqual(1,fakeApiServer.CountRefreshes);
			Assert.IsTrue(apiSession.SignOut(),"A second sign-out sends nothing.");
			Assert.AreEqual(1,fakeApiServer.CountSignOuts);
			ApiSession apiSessionTest=OpenSession(apiTransport,manualTimeProvider);
			Assert.IsTrue(apiSessionTest.Revoke());
			Assert.AreEqual(1,fakeApiServer.CountRevokes);
			Assert.AreEqual("/api/v1/auth/sessions/"+apiSessionTest.SessionNum,fakeApiServer.GetRequests().Last().PathAndQuery);
			Assert.AreEqual("DELETE",fakeApiServer.GetRequests().Last().Method);
		}

		[TestMethod]
		public void SignOut_WithTheApiGone_ReturnsFalse_QuicklyAndOnce() {
			FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			fakeApiServer.Dispose();
			System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
			Assert.IsFalse(apiSession.SignOut());
			Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(8),"At most the sign-out's time limit: "+stopwatch.Elapsed);
			Assert.IsFalse(apiSession.IsOpen,"The tokens are forgotten anyway.");
			Assert.IsFalse(listLog.Any(x => x.Contains("trying once more")),"The sign-out is never retried.");
		}

		[TestMethod]
		public void ProblemDetails_BecomeApiException_WithCodeAndRequestId_AndNoDetailInTheLog() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => apiSession.Send<TestItem>(new ApiCall(TestOperations.GetProblem)));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual("plan_changed",apiException.Code);
			Assert.AreEqual("req-7f3a9c",apiException.RequestId);
			Assert.AreEqual("The plan changed.",apiException.Message);
			Assert.IsTrue(listLog.Any(x => x.Contains("getTestProblem") && x.Contains("req-7f3a9c")),string.Join(" | ",listLog));
			Assert.IsFalse(listLog.Any(x => x.Contains("Synthetic detail")),"The problem's detail is never logged.");
			ApiForbiddenException apiForbiddenException=Assert.ThrowsExactly<ApiForbiddenException>(
				() => apiSession.Send<TestItem>(new ApiCall(TestOperations.GetForbidden)));
			//CRM-1 (crm.md 11.6): the permission by its display name.
			Assert.AreEqual("Not authorized for "+ApiTransportTestAccess.GetPermissionNames("Setup")+".",apiForbiddenException.Message,
				"From the operation's x-permission.");
			ApiException apiExceptionNotJson=Assert.ThrowsExactly<ApiException>(() => apiSession.Send<TestItem>(new ApiCall(TestOperations.GetNotJson)));
			Assert.AreEqual("invalid_answer",apiExceptionNotJson.Code);
		}

		[TestMethod]
		public void ClientNotRegistered_SaysToRegisterTheCertificate() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.RefuseSessionsCode="client_not_trusted_for_users";
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiForbiddenException apiForbiddenException=Assert.ThrowsExactly<ApiForbiddenException>(() => OpenSession(apiTransport,TimeProvider.System));
			StringAssert.Contains(apiForbiddenException.Message,"SHA-256");
		}

		///<summary>API-PIN2 (openpms-api-mode.md 3.12, item 4): a certificate no client is registered by, and a user that is a service account.</summary>
		[TestMethod]
		public void ClientUnregistered_And_ServiceAccount_HaveTheirWords() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			fakeApiServer.RefuseSessionsCode="client_unregistered";
			StringAssert.Contains(Assert.ThrowsExactly<ApiForbiddenException>(() => OpenSession(apiTransport,TimeProvider.System)).Message,"SHA-256");
			fakeApiServer.RefuseSessionsCode=ApiTransport.CodeServiceAccount;
			ApiForbiddenException apiForbiddenException=Assert.ThrowsExactly<ApiForbiddenException>(() => OpenSession(apiTransport,TimeProvider.System));
			Assert.AreEqual(ApiTransport.MessageServiceAccount,apiForbiddenException.Message);
			Assert.IsFalse(apiForbiddenException.Message.Contains("Open Dental"),"The program's name is Open PMS.");
		}

		///<summary>API-PIN2: the program writes its own log-on and log-off entries, so it never asks the server to (LogSignIn).</summary>
		[TestMethod]
		public void SessionRequest_NeverAsksTheServerToLogTheSignIn() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			OpenSession(apiTransport,TimeProvider.System);
			RecordedRequest recordedRequest=fakeApiServer.GetRequests().Last(x => x.Method=="POST" && x.PathAndQuery.EndsWith("/auth/sessions",StringComparison.Ordinal));
			Assert.IsFalse(recordedRequest.Body.Contains("LogSignIn"),recordedRequest.Body);
		}

		[TestMethod]
		public void ETag_IsKeptAndSentAsIfMatch_And412IsRefusedWithTheMessage() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			ApiETags apiETags=new ApiETags();
			Dictionary<string,long> dictPath=new Dictionary<string,long> { { "ItemNum",5 } };
			ApiResponse<TestItem> apiResponseGet=apiSession.Send<TestItem>(new ApiCall(TestOperations.GetItem) { PathValues=dictPath });
			Assert.AreEqual("\"v1\"",apiResponseGet.ETag);
			apiETags.Remember("/test/items/5",apiResponseGet.ETag);
			TestItem testItem=apiResponseGet.Value!;
			testItem.Name="Example item, renamed";
			ApiResponse<TestItem> apiResponsePut=apiSession.Send<TestItem>(new ApiCall(TestOperations.UpdateItem) { PathValues=dictPath,Body=testItem,
				IfMatch=apiETags.Get("/test/items/5") });
			Assert.AreEqual("\"v1\"",fakeApiServer.GetRequests().Last().GetHeader("If-Match"));
			apiETags.Remember("/test/items/5",apiResponsePut.ETag);
			Assert.AreEqual("\"v2\"",apiETags.Get("/test/items/5"));
			fakeApiServer.ChangeItemElsewhere(5);
			ApiPreconditionFailedException apiPreconditionFailedException=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => apiSession.Send<TestItem>(new ApiCall(TestOperations.UpdateItem) { PathValues=dictPath,Body=testItem,IfMatch=apiETags.Get("/test/items/5") }));
			Assert.AreEqual(412,apiPreconditionFailedException.Status);
			Assert.AreEqual("This appointment was changed on another computer. Close it and open it again to see the change.",
				ApiPreconditionFailedException.GetUserMessage("appointment"));
			int countBefore=fakeApiServer.GetRequests().Count;
			Assert.ThrowsExactly<ArgumentException>(() => apiSession.Send<TestItem>(new ApiCall(TestOperations.UpdateItem) { PathValues=dictPath,Body=testItem }));
			Assert.AreEqual(countBefore,fakeApiServer.GetRequests().Count,"A PUT without If-Match is refused before anything is sent.");
		}

		[TestMethod]
		public void IdempotencyKey_IsKeptForTheRetry_AndTheReplayIsSeen() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			fakeApiServer.IsNextCreateAnswerLost=true;
			ApiResponse<TestItem> apiResponse=apiSession.Send<TestItem>(new ApiCall(TestOperations.CreateItem) { Body=new TestItem { Name="Example" } });
			Assert.AreEqual(1,fakeApiServer.CountItemsCreated,"Created once although sent twice.");
			Assert.IsTrue(apiResponse.IsReplayed,"The retry got the first answer again.");
			List<RecordedRequest> listCreates=fakeApiServer.GetRequests().Where(x => x.PathAndQuery=="/api/v1/test/items").ToList();
			Assert.AreEqual(2,listCreates.Count);
			Assert.AreEqual(listCreates[0].GetHeader("Idempotency-Key"),listCreates[1].GetHeader("Idempotency-Key"));
			ApiResponse<TestItem> apiResponse2=apiSession.Send<TestItem>(new ApiCall(TestOperations.CreateItem) { Body=new TestItem { Name="Example 2" } });
			Assert.IsFalse(apiResponse2.IsReplayed);
			Assert.AreNotEqual(listCreates[0].GetHeader("Idempotency-Key"),apiResponse2.IdempotencyKey,"A new key per call.");
		}

		[TestMethod]
		public void ServerGoneAway_IsApiUnavailable_AndTheLogSaysHow() {
			FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			string address=fakeApiServer.Address;
			fakeApiServer.Dispose();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(address,listLog);
			ApiUnavailableException apiUnavailableException=Assert.ThrowsExactly<ApiUnavailableException>(
				() => apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth)));
			Assert.AreEqual("The OpenPMS API is not available right now. Please try again in a minute.",apiUnavailableException.Message);
			Assert.AreEqual("The OpenPMS API is not available right now.",ApiException.GetNoticeText(apiUnavailableException),"on a screen that keeps trying by itself");
			Assert.AreEqual("A reason of its own.",ApiException.GetNoticeText(new ApiException("getHealth",403,"","","A reason of its own.")));
			Assert.AreEqual("The answer of the OpenPMS API cannot be used.",ApiException.GetNoticeText(new InvalidOperationException("internal")));
			Assert.AreEqual(1,listLog.Count(x => x.Contains("trying once more")),"A GET is retried once after a failed connection.");
			Assert.IsTrue(listLog.Last().EndsWith("(ApiUnavailableException) is not answering. ConnectionError",StringComparison.Ordinal),listLog.Last());
		}

		[TestMethod]
		public void ServerCertificate_FromAnotherCa_Expired_OrForAnotherHost_IsRefused() {
			foreach((System.Security.Cryptography.X509Certificates.X509Certificate2 x509Certificate2,string reason) in new[] {
				(ApiTestKit.Pki.ServerOtherCa,"is not issued by the office CA"),
				(ApiTestKit.Pki.ServerExpired,"has expired or is not valid yet. This computer's clock says"),
				(ApiTestKit.Pki.ServerOtherHost,"does not name 127.0.0.1") })
			{
				using FakeApiServer fakeApiServer=ApiTestKit.StartServer(x509Certificate2);
				List<string> listLog=new List<string>();
				using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog);
				ApiUnavailableException apiUnavailableException=Assert.ThrowsExactly<ApiUnavailableException>(
					() => apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth)),reason);
				StringAssert.Contains(apiUnavailableException.Message,reason);
				Assert.AreEqual(0,fakeApiServer.GetRequests().Count,"Nothing was sent: "+reason);
			}
		}

		[TestMethod]
		public void ServerCertificate_WithTheOfficeCaOnlyInTheWindowsStore_IsNotEnough() {
			//The office CA collection decides, not the Windows root store: with another CA as the office's, the right server is refused.
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			System.Security.Cryptography.X509Certificates.X509Certificate2Collection x509Certificate2CollectionOther=
				new System.Security.Cryptography.X509Certificates.X509Certificate2Collection(
				System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadCertificate(ApiTestKit.Pki.CaOther.RawData));
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog,null,x509Certificate2CollectionOther);
			Assert.ThrowsExactly<ApiUnavailableException>(() => apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth)));
		}

		[TestMethod]
		public void Log_NeverHoldsATokenOrABody() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog,manualTimeProvider);
			ApiSession apiSession=OpenSession(apiTransport,manualTimeProvider);
			Assert.ThrowsExactly<ApiException>(() => apiSession.Send<TestItem>(new ApiCall(TestOperations.GetProblem)));
			fakeApiServer.RejectCurrentAccessTokens();
			apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities));
			fakeApiServer.EndAllSessions();
			Assert.ThrowsExactly<ApiException>(() => apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)));
			Assert.IsTrue(listLog.Count>0);
			foreach(string line in listLog) {
				Assert.IsFalse(line.Contains("at-") || line.Contains("rt-") || line.Contains("Bearer") || line.Contains("{"),"A token or body in the log: "+line);
				Assert.IsFalse(line.Contains("/api/v1"),"A path in the log: "+line);
			}
		}
	}
}
