// API-READS, piece L5 (docs/specs/api-reads.md, section 15.2): the start of a program that reads through the OpenPMS API: one call opens the session and says what the server serves, all who need
// the session await the same one, and the event stream is there from the sign-in on, also when the API is down at that moment. While nothing is read through it, the start asks what it asked before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ApiStartTests {
		private const string PATH_SESSIONS="/api/v1/auth/sessions";
		private const string PATH_CAPABILITIES="/api/v1/capabilities";

		[TestCleanup]
		public void CleanUp() {
			ApiConnection.EndSession();
			ApiConnection.TransportOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			Security.CurUser=null;
			SetClinic(0,0,0);
		}

		private static void WaitUntil(Func<bool> funcIs,string what) {
			Assert.IsTrue(SpinWait.SpinUntil(funcIs,TimeSpan.FromSeconds(20)),"Not within 20 seconds: "+what);
		}

		private static int Count(FakeApiServer fakeApiServer,string pathAndQuery) {
			return fakeApiServer.GetRequests().Count(x => x.PathAndQuery==pathAndQuery);
		}

		private static void SetClinic(long clinicNum,long userNumOfClinic,long userNumWithoutClinic) {
			foreach((string name,long value) in new[] { ("_clinicNum",clinicNum),("_userNumOfClinic",userNumOfClinic),("_userNumWithoutClinic",userNumWithoutClinic) }) {
				typeof(Clinics).GetField(name,BindingFlags.NonPublic|BindingFlags.Static)!.SetValue(null,value);
			}
		}

		#region The session
		[TestMethod]
		public void WithCapabilities_OneCallOpensTheSessionAndSaysWhatIsServed() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSignInSession apiSignInSession=new ApiSignInSession(() => ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",withCapabilities:true),
				TimeProvider.System,() => DateTimeOffset.UtcNow,x => { });
			apiSignInSession.GetSession(null);
			Assert.AreEqual("1.0",apiSignInSession.GetCapabilities()?.ApiVersion);
			Assert.IsTrue(apiSignInSession.GetPracticeTime()?.IsPracticeZone==true,"The practice's time comes with them.");
			Assert.AreEqual(1,Count(fakeApiServer,PATH_SESSIONS));
			Assert.AreEqual(0,Count(fakeApiServer,PATH_CAPABILITIES));
		}

		[TestMethod]
		public void WithCapabilities_LeftOutByTheServer_TheyAreAskedFor() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.IsCapabilitiesIssued=false;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSignInSession apiSignInSession=new ApiSignInSession(() => ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",withCapabilities:true),
				TimeProvider.System,() => DateTimeOffset.UtcNow,x => { });
			apiSignInSession.GetSession(null);
			Assert.AreEqual("1.0",apiSignInSession.GetCapabilities()?.ApiVersion);
			Assert.AreEqual(1,Count(fakeApiServer,PATH_CAPABILITIES));
		}

		///<summary>TYPED-TEXT: a save that waits belongs to the user who made it. After the next sign-in it gets no session, and nothing is asked for it.</summary>
		[TestMethod]
		public void WorkOfASignInThatEnded_NeverGetsTheNextUsersSession() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			ApiConnection.TransportOverride=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			Security.CurUser=new Userod { UserNum=7,UserName="example" };
			ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Password);
			long generationSignIn=ApiConnection.GetGenerationSignIn();
			ApiSession apiSession=ApiConnection.GetSession();
			ApiConnection.RunInSignIn(generationSignIn,() => Assert.AreSame(apiSession,ApiConnection.GetSession()));
			ApiConnection.EndSession();
			Security.CurUser=new Userod { UserNum=8,UserName="another" };
			ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Password);
			ApiSession apiSessionNext=ApiConnection.GetSession();
			int countRequests=fakeApiServer.GetRequests().Count;
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ApiConnection.RunInSignIn(generationSignIn,() => ApiConnection.GetSession()));
			Assert.AreEqual("signed_out",ex.Code);
			Assert.AreEqual(countRequests,fakeApiServer.GetRequests().Count);
			Assert.AreSame(apiSessionNext,ApiConnection.GetSession(),"the next user's own work goes on");
		}

		///<summary>What a program of today asks: a session as before, and nothing sooner than somebody needs it.</summary>
		[TestMethod]
		public void NothingIsReadThroughTheApi_TheStartIsAsBefore() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			ApiConnection.TransportOverride=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			Security.CurUser=new Userod { UserNum=7,UserName="example" };
			ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Password);
			ApiConnection.OpenSessionSoon();
			Thread.Sleep(200);
			Assert.AreEqual(0,fakeApiServer.GetRequests().Count);
			Assert.IsNull(ApiConnection.GetEvents(),"no stream before a session");
			ApiConnection.GetSession();
			Assert.IsFalse(fakeApiServer.GetRequests().Single(x => x.PathAndQuery==PATH_SESSIONS).Body.Contains("WithCapabilities"));
			Assert.AreEqual(1,Count(fakeApiServer,PATH_CAPABILITIES));
		}

		///<summary>The user is known: the session is opened at once, and whoever needs it gets that one. The stream is there before it.</summary>
		[TestMethod]
		public void TheUserIsKnown_TheSessionIsOpenedAtOnce_OnceForAll() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.CreateDelayMs=300;
			ApiConnection.TransportOverride=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			Assert.IsNull(ApiConnection.GetEvents(),"nobody is signed in");
			ApiConnection.OpenSessionSoon();
			Security.CurUser=new Userod { UserNum=7,UserName="example" };
			ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.OperatingSystem);
			ApiConnection.OpenSessionSoon();
			ApiEventStream? apiEventStream=ApiConnection.GetEvents();
			Assert.IsNotNull(apiEventStream);
			ApiConnection.OpenSessionSoon();
			ApiSession apiSession=ApiConnection.GetSession();
			Assert.AreSame(apiSession,ApiConnection.GetSessionAsync().GetAwaiter().GetResult());
			Assert.AreSame(apiEventStream,ApiConnection.GetEvents());
			RecordedRequest recordedRequest=fakeApiServer.GetRequests().Single();
			Assert.AreEqual(PATH_SESSIONS,recordedRequest.PathAndQuery);
			StringAssert.Contains(recordedRequest.Body,"\"AuthMethod\":\"OperatingSystem\"");
			StringAssert.Contains(recordedRequest.Body,"\"WithCapabilities\":true");
			Assert.AreEqual(CodeBase.ODEnvironment.MachineName,(string?)System.Text.Json.Nodes.JsonNode.Parse(recordedRequest.Body)!["SessionName"],
				"The computer's name: by it the service knows a publish that this computer began before.");
		}

		///<summary>What is read to open the session may not wait for the session: its thread would wait for itself, a minute and more.</summary>
		[TestMethod]
		public void WhoeverOpensTheSession_AndNeedsIt_IsToldSoAtOnce() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSignInSession? apiSignInSession=null;
			string message="";
			long timestamp=0;
			TimeSpan timeSpan=TimeSpan.Zero;
			apiSignInSession=new ApiSignInSession(() => {
				timestamp=System.Diagnostics.Stopwatch.GetTimestamp();
				message=Assert.ThrowsExactly<ApiUnavailableException>(() => apiSignInSession!.GetSession(null)).Message;
				timeSpan=System.Diagnostics.Stopwatch.GetElapsedTime(timestamp);
				return ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1");
			},TimeProvider.System,() => DateTimeOffset.UtcNow,x => { });
			apiSignInSession.GetSession(null);
			Assert.AreEqual(ApiSignInSession.MessageOpening,message);
			Assert.IsTrue(timeSpan<TimeSpan.FromSeconds(5),timeSpan.ToString());
		}

		///<summary>The clinics come through the session, so its own clinic is the one that was chosen, without them.</summary>
		[TestMethod]
		public void TheSessionsClinic_IsTheOneChosen_WithoutTheLists() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;//any list would now be asked of the API, and there is none
			Security.CurUser=new Userod { UserNum=7,UserName="example" };
			Assert.IsNull(ApiConnection.GetClinicNum(),"before one is chosen: the user's default clinic");
			SetClinic(3,7,0);
			Assert.AreEqual(3L,ApiConnection.GetClinicNum());
			SetClinic(3,8,0);
			Assert.IsNull(ApiConnection.GetClinicNum(),"chosen for another user");
			SetClinic(3,7,7);
			Assert.IsNull(ApiConnection.GetClinicNum(),"a user who has no clinic names none");
		}
		#endregion The session

		#region The stream
		private sealed class Rig:IDisposable {
			public readonly TimersClock Clock=new TimersClock();
			public readonly FakeApiServer Server=ApiTestKit.StartServer();
			public readonly ApiTransport Transport;
			public readonly FollowedEventsApi Events;
			public readonly ApiSignInSession SignIn;
			public ApiException? ExceptionOpen;
			public long UserNum=7;
			public int CountOpens;

			public Rig() {
				Transport=ApiTestKit.CreateTransport(Server.Address,new List<string>());
				Events=new FollowedEventsApi(Clock) { Num=100 };
				SignIn=new ApiSignInSession(() => {
					Interlocked.Increment(ref CountOpens);
					return ExceptionOpen!=null ? throw ExceptionOpen : ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"EXAMPLE-WS1",withCapabilities:true);
				},Clock,() => Clock.GetUtcNow(),x => { },() => UserNum);
			}

			public ApiEventStream? GetStream() {
				return SignIn.GetEventsBeforeSession(generation => new ApiEventStream(async (apiEventStreamRequest,cancellationToken) => {
					await SignIn.GetSessionAsync(generation,cancellationToken);
					return await Events.OpenAsync(apiEventStreamRequest,cancellationToken);
				},Clock,true,x => { }));
			}

			public void Dispose() {
				SignIn.EndSignIn(out ApiEventStream? apiEventStream);
				apiEventStream?.Dispose();
				Transport.Dispose();
				Server.Dispose();
			}
		}

		[TestMethod]
		public void AnApiThatIsDownAtTheStart_TheStreamTriesAgainUntilItIsThere_AndSaysSo() {
			using Rig rig=new Rig { ExceptionOpen=new ApiUnavailableException("createAuthSession","The OpenPMS API does not answer.") };
			ApiEventStream apiEventStream=rig.GetStream()!;
			using ApiStreamWatch apiStreamWatch=new ApiStreamWatch(apiEventStream,rig.Clock,() => { });
			apiEventStream.Start(() => true);
			WaitUntil(() => rig.CountOpens>=1,"the first attempt");
			for(int i=0;i<10;i++) {
				Thread.Sleep(20);
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
			}
			WaitUntil(() => rig.CountOpens>=4,"the next attempts");
			WaitUntil(() => apiStreamWatch.Line!="","staff are told");
			rig.ExceptionOpen=null;
			for(int i=0;i<100 && !apiEventStream.IsConnected;i++) {
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
				Thread.Sleep(20);
			}
			Assert.IsTrue(apiEventStream.IsConnected);
			WaitUntil(() => apiStreamWatch.Line=="","and that it is over");
			Assert.IsNotNull(rig.SignIn.GetCapabilities(),"in the sign-in's session");
		}

		///<summary>A user who may not open a session is not refused once a second.</summary>
		[TestMethod]
		public void ARefusedSession_IsAskedForAgainAfterHalfAMinute() {
			using Rig rig=new Rig { ExceptionOpen=new ApiException("createAuthSession",403,"user_hidden","","Refused.") };
			ApiEventStream apiEventStream=rig.GetStream()!;
			apiEventStream.Start(() => true);
			WaitUntil(() => rig.CountOpens==1 && apiEventStream.Why=="Refused.","the first attempt");
			for(int i=0;i<25;i++) {
				Thread.Sleep(5);
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
			}
			Thread.Sleep(100);
			Assert.AreEqual(1,rig.CountOpens);
			for(int i=0;i<10;i++) {
				Thread.Sleep(5);
				rig.Clock.Advance(TimeSpan.FromSeconds(1));
			}
			WaitUntil(() => rig.CountOpens==2,"the second");
		}

		///<summary>Made before a session is open, it is still of one sign-in: the next user gets another, and the first one ends.</summary>
		[TestMethod]
		public void AnotherUser_AnotherStream_AndNobody_None() {
			using Rig rig=new Rig { ExceptionOpen=new ApiUnavailableException("createAuthSession","The OpenPMS API does not answer.") };
			ApiEventStream apiEventStream=rig.GetStream()!;
			apiEventStream.Start(() => true);
			bool isEnded=false;
			apiEventStream.EndTogether(new Ended(() => Volatile.Write(ref isEnded,true)));
			Assert.AreSame(apiEventStream,rig.GetStream());
			rig.UserNum=8;
			ApiEventStream? apiEventStreamNext=rig.GetStream();
			Assert.IsNotNull(apiEventStreamNext);
			Assert.AreNotSame(apiEventStream,apiEventStreamNext);
			WaitUntil(() => Volatile.Read(ref isEnded),"the first user's stream ended");
			rig.UserNum=0;
			Assert.IsNull(rig.GetStream());
		}

		private sealed class Ended:IDisposable {
			private readonly Action _action;

			public Ended(Action action) {
				_action=action;
			}

			public void Dispose() {
				_action();
			}
		}
		#endregion The stream
	}
}
