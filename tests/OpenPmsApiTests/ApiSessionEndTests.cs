// API-SESSION-END (docs/specs/openpms-api-mode.md, section 3.14; owner, 2026-12-14): a refused refresh says how the session ended (specification
// b258ec8, AuthRefreshRefused): Idle and Expired reopen on the user's activity, every other reason stays ended, and an answer without a reason keeps
// the program's own decision (3.13). The moment of an Idle end follows the use the API counts; a background call's refresh carries
// Openpms-Background. Against the fake API, which tells the reason as the service does, with a clock the tests move.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiSessionEndTests {
		private const long UserNum=7;
		private const string PathRefresh="/api/v1/auth/sessions/Refresh";

		///<summary>The fake API, a clock the test moves, and the sign-in's session as ApiConnection keeps it, with the user's last input.</summary>
		private sealed class Rig:IDisposable {
			public readonly FakeApiServer Server;
			public readonly ManualTimeProvider Clock=new ManualTimeProvider();
			public readonly ApiTransport Transport;
			public readonly List<string> ListLog=new List<string>();
			public readonly ApiSignInSession SignIn;
			private DateTimeOffset _dateTimeLastActivity;

			public Rig(string? idleTimeout="00:20:00") {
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

			public List<RecordedRequest> GetRefreshes() {
				return Server.GetRequests().Where(x => x.Method=="POST" && x.PathAndQuery==PathRefresh).ToList();
			}

			public void Send(ApiSession apiSession,bool isBackground) {
				apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities) { IsBackground=isBackground });
			}

			///<summary>A user's call through the sign-in's session, which fails.</summary>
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
		public void IdleTold_Reopens_WhereTheProgramsOwnClockReadAnEarlyEnd() {
			//3.13's case: a background request at minute 10 kept the program's own last use fresh, so by its clock a 401 at minute 25 was not
			//certainly idle. The API says Idle: it did not count that request (Openpms-Background), so the session is reopened on the user's activity.
			using Rig rig=new Rig();
			DateTimeOffset dateTimeOpen=rig.Clock.GetUtcNow();
			ApiSession apiSessionFirst=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromMinutes(10));
			rig.Send(apiSessionFirst,isBackground:true);
			rig.Clock.Advance(TimeSpan.FromMinutes(15));
			rig.Server.EndAllSessions("Idle");
			rig.Act();
			ApiException apiException=rig.CallFails();
			Assert.AreEqual(ApiSession.MessageTimedOut,apiException.Message);
			Assert.AreEqual("Idle",apiException.EndedReason);
			Assert.AreEqual(ApiSessionEnd.Idle,apiSessionFirst.EndReason);
			Assert.AreEqual(dateTimeOpen+TimeSpan.FromMinutes(20),apiSessionFirst.DateTimeEnded,"The counted use (the open) plus the idle time-out.");
			ApiSession apiSessionSecond=rig.SignIn.GetSession(null);
			Assert.AreNotEqual(apiSessionFirst.SessionNum,apiSessionSecond.SessionNum);
			Assert.AreEqual(2,rig.CountCreates);
			StringAssert.Contains(rig.GetLog(),"refreshAuthSession: status=401 code=session_ended reason=Idle request=");
		}

		[TestMethod]
		public void ExpiredTold_EndsNow_WhenTheProgramCountedLater_AndReopensOnLaterInput() {
			using Rig rig=new Rig(null);
			ApiSession apiSessionFirst=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromMinutes(16));
			rig.Server.EndAllSessions("Expired");
			rig.Act();
			DateTimeOffset dateTimeFound=rig.Clock.GetUtcNow();
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.CallFails().Message);
			Assert.AreEqual(ApiSessionEnd.Expired,apiSessionFirst.EndReason);
			Assert.AreEqual(dateTimeFound,apiSessionFirst.DateTimeEnded,"Never later than now: the program counted its 12 hours as later.");
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.GetSessionFails().Message,"The input came no later than the end found: not yet.");
			rig.Clock.Advance(TimeSpan.FromSeconds(1));
			rig.Act();
			Assert.AreNotEqual(apiSessionFirst.SessionNum,rig.SignIn.GetSession(null).SessionNum);
			Assert.AreEqual(2,rig.CountCreates);
		}

		[TestMethod]
		[DataRow("SignedOut")]
		[DataRow("Revoked")]
		[DataRow("RefreshReused")]
		[DataRow("ClientRevoked")]
		[DataRow("SomeReasonNotYetKnown")]
		public void OtherReasonTold_StaysEnded_WhereTheProgramsOwnClockReadIdle(string endedReason) {
			//No request for 25 minutes with a 20-minute time-out: by the program's own clock certainly idle. The API's word decides.
			using Rig rig=new Rig();
			ApiSession apiSession=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromMinutes(25));
			rig.Server.EndAllSessions(endedReason);
			rig.Act();
			ApiException apiException=rig.CallFails();
			Assert.AreEqual(ApiSession.MessageEnded,apiException.Message);
			Assert.AreEqual("session_ended",apiException.Code);
			Assert.AreEqual(ApiSessionEnd.Early,apiSession.EndReason);
			Assert.AreEqual(ApiSession.MessageEnded,rig.GetSessionFails().Message);
			rig.Clock.Advance(TimeSpan.FromHours(13));
			rig.Act();
			Assert.AreEqual(ApiSession.MessageEnded,rig.GetSessionFails().Message,"Decided when found, never again later.");
			Assert.AreEqual(1,rig.CountCreates);
			StringAssert.Contains(rig.GetLog(),"code=session_ended reason="+endedReason+" request=");
		}

		[TestMethod]
		public void TokenBoundToAnotherClient_StaysEnded() {
			using Rig rig=new Rig();
			ApiSession apiSession=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromMinutes(25));
			rig.Server.RefreshRefusalCode="token_bound_to_another_client";
			rig.Server.EndAllSessions();
			rig.Act();
			Assert.AreEqual(ApiSession.MessageEnded,rig.CallFails().Message);
			Assert.AreEqual(ApiSessionEnd.Early,apiSession.EndReason);
			Assert.AreEqual(ApiSession.MessageEnded,rig.GetSessionFails().Message);
			Assert.AreEqual(1,rig.CountCreates);
		}

		[TestMethod]
		[DataRow("invalid_token")]
		[DataRow("")]
		public void NoReasonTold_KeepsTheProgramsOwnDecision(string code) {
			//"" is session_ended alone, as a service before 65dfd01 answers: certainly idle by the program's clock, so reopened; and with a
			//background request at minute 10, early, as 3.13 decides.
			using(Rig rig=new Rig()) {
				rig.Server.RefreshRefusalCode=code;
				ApiSession apiSession=rig.SignIn.GetSession(null);
				rig.Clock.Advance(TimeSpan.FromMinutes(25));
				rig.Server.EndAllSessions();
				rig.Act();
				Assert.AreEqual(ApiSession.MessageTimedOut,rig.CallFails().Message);
				Assert.AreEqual(ApiSessionEnd.Idle,apiSession.EndReason);
				Assert.AreNotEqual(apiSession.SessionNum,rig.SignIn.GetSession(null).SessionNum);
			}
			using(Rig rig=new Rig()) {
				rig.Server.RefreshRefusalCode=code;
				ApiSession apiSession=rig.SignIn.GetSession(null);
				rig.Clock.Advance(TimeSpan.FromMinutes(10));
				rig.Send(apiSession,isBackground:true);
				rig.Clock.Advance(TimeSpan.FromMinutes(15));
				rig.Server.EndAllSessions();
				rig.Act();
				Assert.AreEqual(ApiSession.MessageEnded,rig.CallFails().Message);
				Assert.AreEqual(ApiSessionEnd.Early,apiSession.EndReason);
			}
		}

		[TestMethod]
		public void ReasonOfUnsafeCharacters_IsDropped_AndTheProgramDecides() {
			using Rig rig=new Rig();
			ApiSession apiSession=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromMinutes(25));
			rig.Server.EndAllSessions("Revoked <b>now</b>");
			rig.Act();
			ApiException apiException=rig.CallFails();
			Assert.AreEqual("",apiException.EndedReason);
			Assert.AreEqual(ApiSessionEnd.Idle,apiSession.EndReason,"session_ended without a usable reason: certainly idle by the program's clock.");
			Assert.IsFalse(rig.GetLog().Contains("<b>"),"Never logged.");
			Assert.IsFalse(rig.GetLog().Contains("reason="));
		}

		[TestMethod]
		public void IdleMoment_FollowsTheCountedUse_NotABackgroundRequest() {
			using Rig rig=new Rig();
			DateTimeOffset dateTimeOpen=rig.Clock.GetUtcNow();
			ApiSession apiSession=rig.SignIn.GetSession(null);
			rig.Clock.Advance(TimeSpan.FromMinutes(5));
			rig.Send(apiSession,isBackground:false);
			rig.Clock.Advance(TimeSpan.FromMinutes(5));
			rig.Send(apiSession,isBackground:true);
			rig.Clock.Advance(TimeSpan.FromMinutes(20));
			rig.Server.EndAllSessions("Idle");
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.CallFails().Message);
			Assert.AreEqual(dateTimeOpen+TimeSpan.FromMinutes(25),apiSession.DateTimeEnded);
			//The last input (the sign-in) came before the end: no reopen until the user acts again.
			Assert.AreEqual(ApiSession.MessageTimedOut,rig.GetSessionFails().Message);
			rig.Act();
			Assert.AreNotEqual(apiSession.SessionNum,rig.SignIn.GetSession(null).SessionNum);
		}

		[TestMethod]
		public void BackgroundCallsRefresh_CarriesTheHeader_AUsersCallsDoesNot() {
			using Rig rig=new Rig(null);
			ApiSession apiSession=rig.SignIn.GetSession(null);
			rig.Clock.Advance(rig.Server.AccessTokenLifetime);
			rig.Send(apiSession,isBackground:true);
			List<RecordedRequest> listRefreshes=rig.GetRefreshes();
			Assert.AreEqual(1,listRefreshes.Count);
			Assert.AreEqual("true",listRefreshes[0].GetHeader(ApiTransport.HeaderBackground));
			RecordedRequest recordedRequestCall=rig.Server.GetRequests().Last(x => x.PathAndQuery=="/api/v1/capabilities");
			Assert.AreEqual("true",recordedRequestCall.GetHeader(ApiTransport.HeaderBackground),"The background call itself too.");
			rig.Clock.Advance(rig.Server.AccessTokenLifetime);
			rig.Send(apiSession,isBackground:false);
			listRefreshes=rig.GetRefreshes();
			Assert.AreEqual(2,listRefreshes.Count);
			Assert.AreEqual("",listRefreshes[1].GetHeader(ApiTransport.HeaderBackground));
			Assert.AreEqual("",rig.Server.GetRequests().Last(x => x.PathAndQuery=="/api/v1/capabilities").GetHeader(ApiTransport.HeaderBackground));
			//The event stream's background reconnect takes its token the same way.
			rig.Clock.Advance(rig.Server.AccessTokenLifetime);
			apiSession.GetAccessToken(isBackground:true);
			Assert.AreEqual("true",rig.GetRefreshes()[2].GetHeader(ApiTransport.HeaderBackground));
		}

		[TestMethod]
		public void DecideEndTold_AtItsEdges() {
			Assert.AreEqual(ApiSessionEnd.Idle,ApiSession.DecideEndTold("session_ended","Idle"));
			Assert.AreEqual(ApiSessionEnd.Expired,ApiSession.DecideEndTold("session_ended","Expired"));
			foreach(string endedReason in new[] { "SignedOut","Revoked","RefreshReused","ClientRevoked","idle","Unknown" }) {
				Assert.AreEqual(ApiSessionEnd.Early,ApiSession.DecideEndTold("session_ended",endedReason),endedReason);
			}
			Assert.AreEqual(ApiSessionEnd.Early,ApiSession.DecideEndTold("token_bound_to_another_client",""));
			Assert.IsNull(ApiSession.DecideEndTold("session_ended",""));
			Assert.IsNull(ApiSession.DecideEndTold("session_ended",null));
			Assert.IsNull(ApiSession.DecideEndTold("invalid_token","Idle"),"A reason only with session_ended.");
			Assert.IsNull(ApiSession.DecideEndTold("",""));
			Assert.IsNull(ApiSession.DecideEndTold(null,null));
		}

		[TestMethod]
		public void GetDateTimeEndedTold_NeverLaterThanNow() {
			DateTimeOffset dateTimeNow=new DateTimeOffset(2026,12,14,9,0,0,TimeSpan.Zero);
			TimeSpan timeSpanIdle=TimeSpan.FromMinutes(20);
			Assert.AreEqual(dateTimeNow.AddMinutes(-5),ApiSession.GetDateTimeEndedTold(ApiSessionEnd.Idle,dateTimeNow,null,timeSpanIdle,
				dateTimeNow.AddMinutes(-25)));
			Assert.AreEqual(dateTimeNow,ApiSession.GetDateTimeEndedTold(ApiSessionEnd.Idle,dateTimeNow,null,timeSpanIdle,dateTimeNow.AddMinutes(-5)));
			Assert.AreEqual(dateTimeNow,ApiSession.GetDateTimeEndedTold(ApiSessionEnd.Idle,dateTimeNow,null,null,dateTimeNow.AddMinutes(-25)));
			Assert.AreEqual(dateTimeNow.AddMinutes(-1),ApiSession.GetDateTimeEndedTold(ApiSessionEnd.Expired,dateTimeNow,dateTimeNow.AddMinutes(-1),
				timeSpanIdle,dateTimeNow));
			Assert.AreEqual(dateTimeNow,ApiSession.GetDateTimeEndedTold(ApiSessionEnd.Expired,dateTimeNow,dateTimeNow.AddHours(1),timeSpanIdle,
				dateTimeNow));
			Assert.AreEqual(dateTimeNow,ApiSession.GetDateTimeEndedTold(ApiSessionEnd.Expired,dateTimeNow,null,timeSpanIdle,dateTimeNow));
			Assert.AreEqual(dateTimeNow,ApiSession.GetDateTimeEndedTold(ApiSessionEnd.Early,dateTimeNow,dateTimeNow.AddHours(-1),timeSpanIdle,
				dateTimeNow.AddHours(-1)));
		}
	}
}
