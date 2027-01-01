// API-RECONNECT (docs/specs/openpms-api-mode.md, section 3.13; owner, 2026-12-13): a session that timed out (its 12 hours, or idle) is opened again
// for the same sign-in at the user's next activity; an early end (revoked) stays ended; the decision is taken once, when the end is found, and only
// when certain (every request counts as the session's use, background ones too). Against the fake API with a clock the tests move. The CRM follows.
// The fake refuses a refresh as a service before 65dfd01 did, without saying why; the API's word on it (3.14) is in ApiSessionEndTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiReconnectTests {
		private const long UserNum=7;
		private static readonly TimeSpan _timeSpanWait=TimeSpan.FromSeconds(10);

		///<summary>The fake API, a clock the test moves, and the sign-in's session as ApiConnection keeps it, with the user's last input in
		///LastActivity.</summary>
		private sealed class Rig:IDisposable {
			public readonly FakeApiServer Server;
			public readonly ManualTimeProvider Clock=new ManualTimeProvider();
			public readonly ApiTransport Transport;
			public readonly List<string> ListLog=new List<string>();
			public readonly ApiSignInSession SignIn;
			private DateTimeOffset _dateTimeLastActivity;

			public Rig(string? idleTimeout=null) {
				Server=ApiTestKit.StartServer();
				Server.SessionIdleTimeout=idleTimeout;
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog,Clock);
				_dateTimeLastActivity=Clock.GetUtcNow();
				SignIn=new ApiSignInSession(() => ApiSession.Open(Transport,Clock,UserNum,ApiAuthMethod.Password,"EXAMPLE-WS1"),Clock,
					() => LastActivity,Log);
			}

			public DateTimeOffset LastActivity {
				get {
					lock(ListLog) {
						return _dateTimeLastActivity;
					}
				}
			}

			///<summary>The user presses a key now.</summary>
			public void Act() {
				lock(ListLog) {
					_dateTimeLastActivity=Clock.GetUtcNow();
				}
			}

			public void Log(string line) {
				lock(ListLog) {
					ListLog.Add(line);
				}
			}

			public string GetLog() {
				lock(ListLog) {
					return string.Join("\n",ListLog);
				}
			}

			public int CountCreates {
				get {
					return Server.GetRequests().Count(x => x.Method=="POST" && x.PathAndQuery=="/api/v1/auth/sessions");
				}
			}

			///<summary>A call through the sign-in's session, which fails.</summary>
			public ApiException CallFails() {
				return Assert.ThrowsExactly<ApiException>(() => SignIn.GetSession(null).Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)));
			}

			public ApiException GetSessionFails() {
				return Assert.ThrowsExactly<ApiException>(() => SignIn.GetSession(null));
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		[TestMethod]
		public void Expired_ReopenedOnTheUsersActivity_NotBefore() {
			using Rig rig=new Rig();
			ApiSession apiSessionFirst=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			ApiException apiException=rig.CallFails();
			Assert.AreEqual(ApiSession.MessageTimedOut,apiException.Message);
			Assert.AreEqual(401,apiException.Status);
			Assert.AreEqual(ApiSessionEnd.Expired,apiSessionFirst.EndReason);
			Assert.AreEqual(0,rig.Server.CountRefreshes,"Certainly past its 12 hours: no refresh is sent.");
			//Background work with no input since the end: nothing is opened.
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.GetSessionFails().Message);
			Assert.AreEqual(1,rig.CountCreates);
			rig.Act();
			ApiSession apiSessionSecond=rig.SignIn.GetSession(null);
			Assert.IsTrue(apiSessionSecond.IsOpen);
			Assert.AreNotEqual(apiSessionFirst.SessionNum,apiSessionSecond.SessionNum);
			Assert.AreEqual(2,rig.CountCreates);
			Assert.AreEqual("America/Los_Angeles",apiSessionSecond.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!.TimeZone);
			Assert.IsNotNull(rig.SignIn.GetCapabilities(),"The new session's capabilities are read with it.");
			StringAssert.Contains(rig.GetLog(),"session "+apiSessionFirst.SessionNum+" timed out (Expired); session "+apiSessionSecond.SessionNum
				+" opened for the same sign-in");
			StringAssert.Contains(rig.Server.GetRequests().Last(x => x.PathAndQuery=="/api/v1/auth/sessions").Body,"\"UserNum\":7","The same user.");
		}

		///<summary>The API keeps each user's keys apart, and what one user saved is not another's: whoever signs in next has none of them, also when the program did not say that the user changed.</summary>
		[TestMethod]
		public void KeptSaves_AreNeverAnotherUsers() {
			using Rig rig=new Rig();
			long userNum=UserNum;
			ApiSignInSession apiSignInSession=new ApiSignInSession(() => ApiSession.Open(rig.Transport,rig.Clock,userNum,ApiAuthMethod.Password,"EXAMPLE-WS1"),rig.Clock,() => rig.LastActivity,rig.Log,() => userNum);
			ApiSession apiSessionFirst=apiSignInSession.GetSession(null);
			object saved=new object[1];
			apiSessionFirst.KeptSaves.Keep(saved,new ApiKeptSave("saved","",new System.Text.Json.Nodes.JsonObject()));
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));//and the session has timed out, too
			Assert.IsTrue(apiSignInSession.GetKeptSaves()!.IsMaybeDone(saved));
			userNum=UserNum+1;
			rig.Act();
			Assert.IsNull(apiSignInSession.GetKeptSaves());
			ApiSession apiSessionSecond=apiSignInSession.GetSession(null);
			Assert.AreEqual(UserNum+1,apiSessionSecond.UserNum);
			Assert.AreNotSame(apiSessionFirst.KeptSaves,apiSessionSecond.KeptSaves);
			Assert.IsFalse(apiSessionSecond.KeptSaves.IsMaybeDone(saved));
			//The first one again: their own come back, and what the other user kept is not among them.
			object savedOther=new object[1];
			apiSessionSecond.KeptSaves.Keep(savedOther,new ApiKeptSave("other","",new System.Text.Json.Nodes.JsonObject()));
			apiSignInSession.EndSignIn(out ApiEventStream? _);
			userNum=UserNum;
			rig.Act();
			ApiSession apiSessionThird=apiSignInSession.GetSession(null);
			Assert.AreEqual(UserNum,apiSessionThird.UserNum);
			Assert.IsTrue(apiSessionThird.KeptSaves.IsMaybeDone(saved));
			Assert.IsFalse(apiSessionThird.KeptSaves.IsMaybeDone(savedOther));
		}

		///<summary>Logging off and on is what staff do when the server does not answer, and the program does it by itself after a while: what got no answer is still known, and is not saved twice.</summary>
		[TestMethod]
		public void KeptSaves_AreThereAfterTheSameUserLoggedOffAndOn() {
			using Rig rig=new Rig();
			object saved=new object[1];
			ApiKeptSave apiKeptSave=new ApiKeptSave("saved","",new System.Text.Json.Nodes.JsonObject(),entry:new ApiKeptEntry("payment 5",new[] { 100m },"A payment of 100.00 for this patient",ApiOperations.SavePayment));
			ApiKeptSaves apiKeptSaves=rig.SignIn.GetSession(null).KeptSaves;
			apiKeptSaves.Keep(saved,apiKeptSave);
			apiKeptSaves.NoteMoney(apiKeptSave,isSettled:false);
			for(int i=0;i<2;i++) {
				rig.SignIn.EndSignIn(out ApiEventStream? _);
				Assert.IsNull(rig.SignIn.GetKeptSaves(),"Nobody is signed in.");
				ApiSession apiSession=rig.SignIn.GetSession(null);
				Assert.IsTrue(apiSession.KeptSaves.IsMaybeDone(saved));
				Assert.AreEqual(apiKeptSave.IdempotencyKey,apiSession.KeptSaves.GetUnanswered(new object[1],apiKeptSave.Entry!).Single().apiKeptSave.IdempotencyKey);
			}
		}

		[TestMethod]
		public void Idle_ReopenedOnTheUsersActivity() {
			using Rig rig=new Rig("00:20:00");
			ApiSession apiSessionFirst=rig.SignIn.GetSession(null);
			Assert.AreEqual(TimeSpan.FromMinutes(20),apiSessionFirst.IdleTimeout);
			object saved=new object[1];
			apiSessionFirst.KeptSaves.Keep(saved,new ApiKeptSave("saved","",new System.Text.Json.Nodes.JsonObject()));
			rig.Clock.Advance(TimeSpan.FromMinutes(25));
			rig.Server.EndAllSessions();//the API's idle end
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.CallFails().Message);
			Assert.AreEqual(ApiSessionEnd.Idle,apiSessionFirst.EndReason);
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.GetSessionFails().Message,"No input since the end: nothing opened.");
			Assert.IsTrue(rig.SignIn.GetKeptSaves()!.IsMaybeDone(saved),"A window that closes now asks, and nothing is opened for it.");
			Assert.AreEqual(1,rig.CountCreates);
			rig.Act();
			ApiSession apiSessionSecond=rig.SignIn.GetSession(null);
			Assert.AreNotEqual(apiSessionFirst.SessionNum,apiSessionSecond.SessionNum);
			Assert.AreEqual(2,rig.CountCreates);
			Assert.IsTrue(apiSessionSecond.KeptSaves.IsMaybeDone(saved),"The save that got no answer goes again with its key: with a new one it would be done twice.");
		}

		[TestMethod]
		public void EndedEarly_StaysEnded_AndIsNeverDecidedAgainLater() {
			using Rig rig=new Rig();
			ApiSession apiSessionFirst=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromMinutes(2));
			rig.Server.EndAllSessions();//revoked by an administrator
			ApiException apiException=rig.CallFails();
			Assert.AreEqual(ApiSession.MessageEnded,apiException.Message);
			Assert.AreEqual(ApiSessionEnd.Early,apiSessionFirst.EndReason);
			rig.Act();
			Assert.AreEqual(ApiSession.MessageEnded,rig.GetSessionFails().Message,"A revocation is never undone.");
			//Past its 12 hours and its idle time now, with fresh input: still the early end decided when it was found.
			rig.Clock.Advance(TimeSpan.FromHours(13));
			rig.Act();
			Assert.AreEqual(ApiSession.MessageEnded,rig.GetSessionFails().Message);
			Assert.AreEqual(1,rig.CountCreates);
		}

		[TestMethod]
		public void RevokedWhileBackgroundRequestsKeptAnIdleUsersSessionAlive_StaysEnded() {
			//By the program's own clock, which counts every request, Openpms-Background or not (3.13, when the API does not say why): a background poll
			//at minute 10 may have kept the session alive, so a 401 at
			//minute 25 with a 20-minute time-out is read as an early end (the revocation it is), never as idleness.
			using Rig rig=new Rig("00:20:00");
			ApiSession apiSession=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromMinutes(10));
			apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities) { IsBackground=true });
			rig.Clock.Advance(TimeSpan.FromMinutes(15));
			rig.Server.EndAllSessions();
			rig.Act();//the user came back
			Assert.AreEqual(ApiSession.MessageEnded,rig.CallFails().Message);
			Assert.AreEqual(ApiSessionEnd.Early,apiSession.EndReason);
			Assert.AreEqual(ApiSession.MessageEnded,rig.GetSessionFails().Message);
			Assert.AreEqual(1,rig.CountCreates);
		}

		[TestMethod]
		public void DecideEnd_TimedOutOnlyWhenCertain() {
			DateTimeOffset dateTimeStart=new DateTimeOffset(2026,1,5,8,0,0,TimeSpan.Zero);
			DateTimeOffset dateTimeExpires=dateTimeStart.AddHours(12);
			TimeSpan timeSpanIdle=TimeSpan.FromMinutes(20);
			Assert.AreEqual(ApiSessionEnd.Expired,ApiSession.DecideEnd(dateTimeExpires,dateTimeExpires,null,dateTimeExpires,null,out DateTimeOffset dateTimeEnded));
			Assert.AreEqual(dateTimeExpires,dateTimeEnded);
			Assert.AreEqual(ApiSessionEnd.Early,ApiSession.DecideEnd(dateTimeExpires.AddSeconds(-1),dateTimeExpires,null,dateTimeStart,null,out _),
				"A second before the expiry is not certain.");
			Assert.AreEqual(ApiSessionEnd.Idle,ApiSession.DecideEnd(dateTimeStart.AddMinutes(20),dateTimeExpires,timeSpanIdle,dateTimeStart,null,out dateTimeEnded));
			Assert.AreEqual(dateTimeStart.AddMinutes(20),dateTimeEnded);
			Assert.AreEqual(ApiSessionEnd.Early,ApiSession.DecideEnd(dateTimeStart.AddMinutes(19),dateTimeExpires,timeSpanIdle,dateTimeStart,null,out _));
			Assert.AreEqual(ApiSessionEnd.Early,ApiSession.DecideEnd(dateTimeStart.AddMinutes(25),dateTimeExpires,null,dateTimeStart,null,out _),
				"No idle time-out: an end before the expiry is early.");
			//A request (the event stream's connection, a poll) sent before the session could have idled out and still in flight may have kept it alive.
			Assert.AreEqual(ApiSessionEnd.Early,ApiSession.DecideEnd(dateTimeStart.AddMinutes(30),dateTimeExpires,timeSpanIdle,dateTimeStart,
				dateTimeStart.AddMinutes(5),out _));
			Assert.AreEqual(ApiSessionEnd.Idle,ApiSession.DecideEnd(dateTimeStart.AddMinutes(30),dateTimeExpires,timeSpanIdle,dateTimeStart,
				dateTimeStart.AddMinutes(21),out _),"A request sent after the idle end could not have kept it alive.");
		}

		[TestMethod]
		public void MayReopen_OnlyAfterATimeOut_AndTheUsersInputAfterIt() {
			DateTimeOffset dateTimeEnded=new DateTimeOffset(2026,1,5,20,0,0,TimeSpan.Zero);
			Assert.IsTrue(ApiSignInSession.MayReopen(ApiSessionEnd.Expired,dateTimeEnded,null,dateTimeEnded.AddSeconds(1),dateTimeEnded.AddMinutes(1)));
			Assert.IsFalse(ApiSignInSession.MayReopen(ApiSessionEnd.Expired,dateTimeEnded,null,dateTimeEnded,dateTimeEnded.AddMinutes(1)),
				"Input at the end, not after it.");
			Assert.IsFalse(ApiSignInSession.MayReopen(ApiSessionEnd.Early,dateTimeEnded,null,dateTimeEnded.AddMinutes(1),dateTimeEnded.AddMinutes(1)));
			Assert.IsFalse(ApiSignInSession.MayReopen(ApiSessionEnd.None,dateTimeEnded,null,dateTimeEnded.AddMinutes(1),dateTimeEnded.AddMinutes(1)));
			Assert.IsTrue(ApiSignInSession.MayReopen(ApiSessionEnd.Idle,dateTimeEnded,TimeSpan.FromMinutes(20),dateTimeEnded.AddMinutes(5),
				dateTimeEnded.AddMinutes(10)));
			Assert.IsFalse(ApiSignInSession.MayReopen(ApiSessionEnd.Idle,dateTimeEnded,TimeSpan.FromMinutes(20),dateTimeEnded.AddMinutes(5),
				dateTimeEnded.AddMinutes(40)),"The user was back after the end but is away again: background work opens nothing.");
		}

		[TestMethod]
		public void SignedOutOrANewSignIn_NothingReopenedForTheOldOne() {
			using Rig rig=new Rig();
			rig.SignIn.GetSession(null);
			long generation=rig.SignIn.GetGenerationSignIn();
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.CallFails().Message);
			rig.Act();
			ApiSession? apiSessionEnded=rig.SignIn.EndSignIn(out ApiEventStream? apiEventStream);//log off
			Assert.IsNotNull(apiSessionEnded);
			Assert.IsNull(apiEventStream);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.SignIn.GetSession(generation));
			Assert.AreEqual("signed_out",apiException.Code,"Work of the old sign-in opens nothing for the next.");
			Assert.AreEqual(1,rig.CountCreates);
			Assert.IsNull(rig.SignIn.GetCapabilities());
		}

		[TestMethod]
		public void ReopenRefused_StaysEnded_AndIsNotAskedAgain() {
			using Rig rig=new Rig();
			rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.CallFails().Message);
			rig.Server.RefuseSessionsCode="user_not_available";//hidden since sign-in
			rig.Act();
			ApiException apiException=rig.GetSessionFails();
			Assert.AreEqual(ApiSession.MessageEnded,apiException.Message);
			Assert.AreEqual(401,apiException.Status);
			Assert.AreEqual(2,rig.CountCreates);
			rig.Server.RefuseSessionsCode="";
			rig.Clock.Advance(TimeSpan.FromMinutes(5));
			rig.Act();
			Assert.AreEqual(ApiSession.MessageEnded,rig.GetSessionFails().Message,"Final for the sign-in.");
			Assert.AreEqual(2,rig.CountCreates);
			StringAssert.Contains(rig.GetLog(),"refused a new session");
			StringAssert.Contains(rig.GetLog(),"status=403 code=user_not_available");
		}

		///<summary>In the morning the computer wakes under the user's hand and has no network for some seconds: the session is there as soon as the network is, and nobody waits half a minute for it.</summary>
		[TestMethod]
		public void ReopenWithoutAnAnswer_IsTriedAgainSoon_AndNotAtEachCall() {
			using Rig rig=new Rig();
			bool isAway=false;
			int countTries=0;
			ApiSignInSession apiSignInSession=new ApiSignInSession(() => {
				countTries++;
				return isAway ? throw new ApiUnavailableException("createAuthSession","The OpenPMS API cannot be reached.")
					: ApiSession.Open(rig.Transport,rig.Clock,UserNum,ApiAuthMethod.Password,"EXAMPLE-WS1");
			},rig.Clock,() => rig.LastActivity,rig.Log);
			ApiSession apiSession=apiSignInSession.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromHours(14));
			Assert.ThrowsExactly<ApiException>(() => apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)));
			isAway=true;
			rig.Act();
			Assert.ThrowsExactly<ApiUnavailableException>(() => apiSignInSession.GetSession(null));
			rig.Clock.Advance(TimeSpan.FromSeconds(4));
			Assert.AreEqual(ApiSession.MessageTimedOut,Assert.ThrowsExactly<ApiException>(() => apiSignInSession.GetSession(null)).Message);
			Assert.AreEqual(2,countTries,"No loop.");
			isAway=false;
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			Assert.IsTrue(apiSignInSession.GetSession(null).IsOpen);
			Assert.AreEqual(3,countTries);
		}

		[TestMethod]
		public void TwoThreadsAtOnce_OneNewSession() {
			using Rig rig=new Rig();
			rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.CallFails().Message);
			rig.Act();
			rig.Server.CreateDelayMs=300;
			long[] arraySessionNums=new long[4];
			Exception?[] arrayExceptions=new Exception?[4];
			Thread[] arrayThreads=Enumerable.Range(0,4).Select(i => new Thread(() => {
				try {
					arraySessionNums[i]=rig.SignIn.GetSession(null).SessionNum;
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
			Assert.AreEqual(1,arraySessionNums.Distinct().Count());
			Assert.AreEqual(2,rig.CountCreates,"One open at sign-in, one reopen.");
			Assert.AreEqual(0,rig.Server.CountRevokes,"No extra session was opened.");
		}

		[TestMethod]
		public void EventStream_WaitsAfterATimeOut_AndConnectsThroughTheNewSession() {
			using Rig rig=new Rig();
			rig.Server.Events=new FakeEventsApi();
			rig.SignIn.GetSession(null);
			long generation=rig.SignIn.GetGenerationSignIn();
			ApiEventStreamOptions apiEventStreamOptions=new ApiEventStreamOptions {
				ReadTimeout=TimeSpan.FromSeconds(5),
				ListBackoff=new[] { TimeSpan.FromMilliseconds(20) },
				IdleCheck=TimeSpan.FromMilliseconds(20),
			};
			using ApiEventStream apiEventStream=new ApiEventStream((types,lastEventId,readTimeout,isBackground,cancellationToken) =>
				rig.SignIn.GetSession(generation).OpenEventStreamAsync(types,lastEventId,readTimeout,isBackground,cancellationToken),
				TimeProvider.System,rig.Log,apiEventStreamOptions);
			apiEventStream.Subscribe("workflow.alert.*",x => { });
			apiEventStream.Start(() => true);
			Assert.IsTrue(rig.Server.Events.WaitForConnection(1,_timeSpanWait));
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			rig.Server.Events.Drop();
			WaitUntil(() => apiEventStream.Why==ApiSession.MessageTimedOut,"the stream says it reconnects");
			Thread.Sleep(200);
			Assert.AreEqual(ApiEventStreamState.NotConnected,apiEventStream.State,"A time-out does not stop the stream for the sign-in.");
			Assert.AreEqual(1,rig.CountCreates,"No input since the end: its background reconnect opens nothing.");
			rig.Act();
			Assert.IsTrue(rig.Server.Events.WaitForConnection(2,_timeSpanWait),"connected through the new session");
			Assert.AreEqual(2,rig.CountCreates);
		}

		#region CRM
		private static CrmSession CheckCrm(Rig rig) {
			return CrmSession.Check(UserNum,x => true,() => rig.SignIn.GetSession(null),new ApiETags());
		}

		[TestMethod]
		public void Crm_EndedAfterATimeOut_AvailableAgainAfterTheReconnect() {
			using Rig rig=new Rig();
			rig.Server.Comm=new FakeCommApi(rig.Server);
			CrmSession crmSession=CheckCrm(rig);
			Assert.AreEqual(CrmState.Available,crmSession.State);
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => crmSession.Client.CountInbox());
			Assert.IsTrue(crmSession.ApplyRefresh(false,apiException));
			Assert.AreEqual(CrmState.Ended,crmSession.State);
			Assert.IsFalse(crmSession.IsEndFinal);
			Assert.IsTrue(crmSession.IsRecheckDue);
			Assert.AreEqual(ApiSession.MessageTimedOut,crmSession.MessageEnded,"The banner says it reconnects.");
			Assert.IsFalse(crmSession.CanWrite);
			Assert.IsFalse(crmSession.Recheck(x => true,() => rig.SignIn.GetSession(null)),"No input since the end: still ended.");
			Assert.AreEqual(CrmState.Ended,crmSession.State);
			rig.Act();
			Assert.IsTrue(crmSession.Recheck(x => true,() => rig.SignIn.GetSession(null)));
			Assert.AreEqual(CrmState.Available,crmSession.State);
			Assert.IsTrue(crmSession.CanWrite);
			crmSession.Client.CountInbox();
			Assert.IsFalse(crmSession.IsRecheckDue);
		}

		[TestMethod]
		public void Crm_EndedEarly_StaysEnded_WithSignInAgain() {
			using Rig rig=new Rig();
			rig.Server.Comm=new FakeCommApi(rig.Server);
			CrmSession crmSession=CheckCrm(rig);
			rig.Clock.Advance(TimeSpan.FromMinutes(2));
			rig.Server.EndAllSessions();
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => crmSession.Client.CountInbox());
			Assert.IsTrue(crmSession.ApplyRefresh(false,apiException));
			Assert.AreEqual(CrmState.Ended,crmSession.State);
			Assert.IsTrue(crmSession.IsEndFinal);
			Assert.IsFalse(crmSession.IsRecheckDue);
			Assert.AreEqual(ApiSession.MessageEnded,crmSession.MessageEnded);
			rig.Act();
			Assert.IsFalse(crmSession.Recheck(x => true,() => rig.SignIn.GetSession(null)));
			Assert.AreEqual(CrmState.Ended,crmSession.State);
			Assert.AreEqual(1,rig.CountCreates);
		}

		[TestMethod]
		public void Crm_ReopenRefusedDuringTheRecheck_TurnsFinal() {
			using Rig rig=new Rig();
			rig.Server.Comm=new FakeCommApi(rig.Server);
			CrmSession crmSession=CheckCrm(rig);
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			crmSession.ApplyRefresh(false,Assert.ThrowsExactly<ApiException>(() => crmSession.Client.CountInbox()));
			rig.Server.RefuseSessionsCode="user_not_available";
			rig.Act();
			Assert.IsTrue(crmSession.Recheck(x => true,() => rig.SignIn.GetSession(null)),"What the banner says changed.");
			Assert.AreEqual(CrmState.Ended,crmSession.State);
			Assert.IsTrue(crmSession.IsEndFinal);
			Assert.AreEqual(ApiSession.MessageEnded,crmSession.MessageEnded);
		}

		[TestMethod]
		public void Crm_OfALockedUser_SaysSo_AndIsBackWhenTheTimeIsOver() {
			using Rig rig=new Rig();
			rig.Server.Comm=new FakeCommApi(rig.Server);
			CrmSession crmSession=CheckCrm(rig);
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			crmSession.ApplyRefresh(false,Assert.ThrowsExactly<ApiException>(() => crmSession.Client.CountInbox()));
			rig.Server.LockedSeconds=240;
			rig.Act();
			Assert.IsTrue(crmSession.Recheck(x => true,() => rig.SignIn.GetSession(null)),"What the banner says changed.");
			Assert.IsFalse(crmSession.IsEndFinal);
			StringAssert.StartsWith(crmSession.MessageEnded,"Your user is locked until about ");
			rig.Server.LockedSeconds=0;
			rig.Clock.Advance(TimeSpan.FromSeconds(241));
			Assert.IsTrue(crmSession.Recheck(x => true,() => rig.SignIn.GetSession(null)));
			Assert.AreEqual(CrmState.Available,crmSession.State);
		}

		///<summary>Somebody typed wrong passwords for the user, whose session then times out while they work: they stay signed in, read until when, and nothing asks the API before.</summary>
		[TestMethod]
		public void Locked_SaysUntilWhen_AsksOnce_AndGoesOnWhenTheTimeIsOver() {
			using Rig rig=new Rig();
			ApiSession apiSessionFirst=rig.SignIn.GetSession(null);
			long generation=rig.SignIn.GetGenerationSignIn();
			rig.Clock.Advance(TimeSpan.FromHours(12)+TimeSpan.FromMinutes(1));
			rig.CallFails();
			rig.Server.LockedSeconds=200;
			rig.Act();
			ApiUserLockedException apiUserLockedException=Assert.ThrowsExactly<ApiUserLockedException>(() => rig.SignIn.GetSession(null));
			DateTime dateTimeUntil=TimeZoneInfo.ConvertTime(rig.Clock.GetUtcNow().AddSeconds(200),rig.Clock.LocalTimeZone).DateTime.AddMinutes(1).AddTicks(-1);
			StringAssert.StartsWith(apiUserLockedException.Message,"Your user is locked until about "+dateTimeUntil.ToShortTimeString()+", because a wrong password was entered for it");
			StringAssert.Contains(apiUserLockedException.Message,"You are still signed in.");
			//At the start nobody has a window open yet, and somebody else can log on instead.
			StringAssert.StartsWith(apiUserLockedException.MessageAtStart,"Your user is locked until about "+dateTimeUntil.ToShortTimeString()+", because a wrong password was entered for it");
			StringAssert.EndsWith(apiUserLockedException.MessageAtStart,"click Retry then, or let somebody else log on.");
			Assert.IsFalse(apiUserLockedException.MessageAtStart.Contains("still signed in"));
			//A save takes it as one that got no answer: surely not done, to be tried again.
			Assert.IsFalse(apiUserLockedException.IsMaybeDone);
			Assert.AreEqual(0,apiUserLockedException.Status);
			Assert.IsFalse(ApiSession.IsEndedException(apiUserLockedException));
			Assert.AreEqual(apiUserLockedException.Message,((ApiException)apiUserLockedException).GetNoAnswerText("Not answering."));
			Assert.AreEqual("Not answering.",new ApiUnavailableException("getTestItem","No answer.").GetNoAnswerText("Not answering."));
			//Whoever clicks on, and work in the background: the same words, nothing sent.
			for(int i=0;i<19;i++) {
				rig.Clock.Advance(TimeSpan.FromSeconds(10));
				rig.Act();
				Assert.AreEqual(apiUserLockedException.Message,Assert.ThrowsExactly<ApiUserLockedException>(() => rig.SignIn.GetSession(i%2==0 ? generation : (long?)null)).Message);
			}
			Assert.AreEqual(2,rig.CountCreates,"The first session, and one refusal.");
			//Still locked when the time is over: one more question, and a new time.
			rig.Clock.Advance(TimeSpan.FromSeconds(11));
			Assert.ThrowsExactly<ApiUserLockedException>(() => rig.SignIn.GetSession(null));
			Assert.ThrowsExactly<ApiUserLockedException>(() => rig.SignIn.GetSession(null));
			Assert.AreEqual(3,rig.CountCreates);
			rig.Server.LockedSeconds=0;
			rig.Clock.Advance(TimeSpan.FromSeconds(201));
			ApiSession apiSession=rig.SignIn.GetSession(generation);
			Assert.IsTrue(apiSession.IsOpen,"The same sign-in goes on.");
			Assert.AreNotEqual(apiSessionFirst.SessionNum,apiSession.SessionNum);
			Assert.AreEqual(4,rig.CountCreates);
		}

		///<summary>What Retry-After says is believed between 30 seconds and 5 minutes; and the next user to sign in does not wait for the one before.</summary>
		[TestMethod]
		public void Locked_AtTheFirstSession_TheTimeIsBounded_AndIsTheUsersOwn() {
			foreach((int secondsSaid,int secondsWaited) in new[] { (1,30),(86400,300) }) {
				using Rig rig=new Rig();
				rig.Server.LockedSeconds=secondsSaid;
				Assert.ThrowsExactly<ApiUserLockedException>(() => rig.SignIn.GetSession(null));
				rig.Server.LockedSeconds=0;
				rig.Clock.Advance(TimeSpan.FromSeconds(secondsWaited-1));
				Assert.ThrowsExactly<ApiUserLockedException>(() => rig.SignIn.GetSession(null));
				Assert.AreEqual(1,rig.CountCreates);
				rig.Clock.Advance(TimeSpan.FromSeconds(2));
				Assert.IsTrue(rig.SignIn.GetSession(null).IsOpen);
			}
			using Rig rigNext=new Rig();
			rigNext.Server.LockedSeconds=300;
			Assert.ThrowsExactly<ApiUserLockedException>(() => rigNext.SignIn.GetSession(null));
			rigNext.Server.LockedSeconds=0;
			rigNext.SignIn.EndSignIn(out _);
			Assert.IsTrue(rigNext.SignIn.GetSession(null).IsOpen);
		}

		///<summary>A new session after the password was typed again (a password change): refused, and the open one stays in its place.</summary>
		[TestMethod]
		public void Locked_WhenOpenedAgainAfterThePassword_KeepsTheOpenSession() {
			using Rig rig=new Rig();
			ApiSession apiSession=rig.SignIn.GetSession(null);
			rig.Server.LockedSeconds=300;
			Assert.ThrowsExactly<ApiUserLockedException>(() => rig.SignIn.OpenAgain(() => ApiSession.Open(rig.Transport,rig.Clock,UserNum,ApiAuthMethod.Password,"EXAMPLE-WS1"),out _));
			Assert.AreSame(apiSession,rig.SignIn.GetSession(null));
		}

		[TestMethod]
		public void Crm_NotServed_AvailableWhenTheCapabilitiesListItsOperations() {
			using Rig rig=new Rig();
			FakeCommApi fakeCommApi=new FakeCommApi(rig.Server);
			rig.Server.Comm=fakeCommApi;
			fakeCommApi.IsPartEnabled=false;
			CrmSession crmSession=CheckCrm(rig);
			Assert.AreEqual(CrmState.NotServed,crmSession.State);
			Assert.IsTrue(crmSession.IsRecheckDue,"NotServed is asked again at each refresh.");
			Assert.IsFalse(crmSession.Recheck(x => true,() => rig.SignIn.GetSession(null)));
			fakeCommApi.IsPartEnabled=true;
			Assert.IsTrue(crmSession.Recheck(x => true,() => rig.SignIn.GetSession(null)));
			Assert.AreEqual(CrmState.Available,crmSession.State);
		}

		[TestMethod]
		public void Crm_TextBandAndSend_SayItReconnects() {
			CrmTextBandInput crmTextBandInput=new CrmTextBandInput { CanSend=true,CanCheck=true,State=CrmState.Ended,MessageEnded=ApiSession.MessageTimedOut };
			CrmTextBandState crmTextBandState=CrmTextBand.Decide(crmTextBandInput);
			Assert.IsTrue(crmTextBandState.IsBoxReadOnly);
			Assert.AreEqual(ApiSession.MessageTimedOut,crmTextBandState.Message);
			Assert.AreEqual(ApiSession.MessageEnded,new CrmTextBandInput().MessageEnded,"An early end's words by default.");
			CrmTextSendOutcome crmTextSendOutcome=CrmTextSendResult.FromException(new ApiException("sendCommText",401,ApiSession.CodeTimedOut,"",
				ApiSession.MessageTimedOut));
			Assert.IsTrue(crmTextSendOutcome.IsNoAnswer,"Nothing was sent: the draft and its key are kept for the next press.");
			Assert.IsFalse(crmTextSendOutcome.IsEnded);
			Assert.AreEqual(ApiSession.MessageTimedOut,crmTextSendOutcome.Message);
		}
		#endregion CRM

		private static void WaitUntil(Func<bool> funcCondition,string what) {
			DateTime dateTimeLimit=DateTime.UtcNow+_timeSpanWait;
			while(!funcCondition()) {
				if(DateTime.UtcNow>dateTimeLimit) {
					Assert.Fail("Timed out waiting for "+what+".");
				}
				Thread.Sleep(10);
			}
		}
	}
}
