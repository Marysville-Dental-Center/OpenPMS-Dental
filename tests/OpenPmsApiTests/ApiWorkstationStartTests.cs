// API-READS, piece L5 (docs/specs/api-reads.md, section 15.2): whether a program may go on (ProgramGate, RunningProgramCheck) and whether it is to close (WorkstationHeartbeat), when both are asked of
// the OpenPMS API: the same rule and the same words as with the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ApiWorkstationStartTests {
		private const string BUILD="aaaaaaaaaaaa1111";
		private static readonly ReleaseIdentity _releaseIdentityRunning=new ReleaseIdentity { ReleaseVersion="0.6",BuildId=BUILD };

		///<summary>A practice whose database has every step of this build, and whose release this program runs.</summary>
		private static SystemProgramStatus Current() {
			IForkMigrationRunner runner=ForkMigrationHandOff.Runner;
			return new SystemProgramStatus { DataBaseVersion="99.0.0.0",ProgramVersion="99.0.0.0",SchemaLevel=runner.LatestLevel,SchemaCompat="25.3.48",
				AdoptedFrom="source=25.3.48.0;started=2026-10-19T00:00:00Z;adopted=2026-10-19T00:01:00Z",MigrationsApplied=runner.GetLevels(),ReleaseVersion="0.6",BuildId=BUILD,UpdateServerName="",
				UpdateComputerName="",ServerDateTime=new DateTimeOffset(2026,12,10,9,0,0,TimeSpan.Zero) };
		}

		private static RunningProgramCheck Judge(SystemProgramStatus systemProgramStatus) {
			return RunningProgramCheck.Judge(ProgramGate.GetFacts(systemProgramStatus,x => x=="SERVER-1"),_releaseIdentityRunning,"Open PMS - Dental");
		}

		#region The rule
		[TestMethod]
		public void ThisReleaseAndEveryStep_GoesOn() {
			RunningProgramCheck runningProgramCheck=Judge(Current());
			Assert.IsTrue(runningProgramCheck.CanGoOn,runningProgramCheck.Message);
			Assert.AreEqual("",runningProgramCheck.Message);
		}

		///<summary>What the database's preferences give and what the answer gives is the same state.</summary>
		[TestMethod]
		public void TheAnswer_IsTheStateOfTheDatabase() {
			ForkDbState forkDbState=ProgramGate.GetState(Current());
			Assert.AreEqual(ForkReleases.FormatProgramVersion(_releaseIdentityRunning),forkDbState.ForkProgramVersion);
			Assert.AreEqual(string.Join(",",ForkMigrationHandOff.Runner.GetLevels()),forkDbState.ForkMigrationsApplied);
			forkDbState=ProgramGate.GetState(new SystemProgramStatus { DataBaseVersion="24.3.63.0",ProgramVersion="24.3.63.0" });
			Assert.IsNull(forkDbState.ForkProgramVersion);
			Assert.IsNull(forkDbState.ForkMigrationsApplied,"no list, not an empty one");
			Assert.IsNull(forkDbState.ForkSchemaLevel);
		}

		[TestMethod]
		public void ADatabaseOfANewerBuild_IsNotUsed() {
			SystemProgramStatus systemProgramStatus=Current();
			systemProgramStatus.SchemaLevel="2999123101";
			systemProgramStatus.MigrationsApplied.Add("2999123101");
			RunningProgramCheck runningProgramCheck=Judge(systemProgramStatus);
			Assert.IsFalse(runningProgramCheck.CanGoOn);
			Assert.IsFalse(runningProgramCheck.IsNewBuildPublished);
			StringAssert.Contains(runningProgramCheck.Message,"You will have to restart Open PMS - Dental to correct the version mismatch.");
		}

		///<summary>UPDATE-CHECK: the update server's build replaces this one, unless this computer may publish and its own is newer.</summary>
		[TestMethod]
		public void AnotherBuildIsPublished_ThisOneMayBeReplaced() {
			SystemProgramStatus systemProgramStatus=Current();
			systemProgramStatus.BuildId="bbbbbbbbbbbb2222";
			systemProgramStatus.ReleaseVersion="0.7";
			systemProgramStatus.UpdateServerName="SERVER-2";
			RunningProgramCheck runningProgramCheck=Judge(systemProgramStatus);
			Assert.IsFalse(runningProgramCheck.CanGoOn);
			Assert.IsTrue(runningProgramCheck.IsNewBuildPublished);
			StringAssert.Contains(runningProgramCheck.Message,"0.7");
			systemProgramStatus.UpdateServerName="SERVER-1";
			Assert.IsFalse(Judge(systemProgramStatus).CanGoOn,"the update server itself, with a build older than the published one");
			systemProgramStatus.UpdateServerName="";
			Assert.IsFalse(Judge(systemProgramStatus).CanGoOn,"any computer may publish, and the published one is newer");
			systemProgramStatus.ReleaseVersion="0.5";
			systemProgramStatus.UpdateServerName="SERVER-2";
			Assert.IsFalse(Judge(systemProgramStatus).CanGoOn,"newer than what is published, but another computer publishes");
			systemProgramStatus.UpdateServerName="SERVER-1";
			Assert.IsTrue(Judge(systemProgramStatus).CanGoOn,"the update server runs what it is about to publish");
			systemProgramStatus.UpdateServerName="";
			Assert.IsTrue(Judge(systemProgramStatus).CanGoOn,"any computer may publish, and its own is newer");
			systemProgramStatus.ReleaseManifest="not a manifest";
			Assert.IsTrue(Judge(systemProgramStatus).CanGoOn,"as with a row of the database that is not readable");
		}

		[TestMethod]
		public void AnUpdateIsRunning_OrFailed() {
			SystemProgramStatus systemProgramStatus=Current();
			systemProgramStatus.UpdateComputerName="SERVER-1";
			RunningProgramCheck runningProgramCheck=Judge(systemProgramStatus);
			Assert.IsTrue(runningProgramCheck.IsUpdateRunning);
			StringAssert.StartsWith(runningProgramCheck.Message,"An update is in progress on workstation: 'SERVER-1'.");
			systemProgramStatus.UpdateComputerName=null;
			systemProgramStatus.IsUpdateFailed=true;
			runningProgramCheck=Judge(systemProgramStatus);
			Assert.IsFalse(runningProgramCheck.CanGoOn || runningProgramCheck.IsUpdateRunning);
			StringAssert.StartsWith(runningProgramCheck.Message,"Your database is corrupted because an update failed.");
		}
		#endregion The rule

		#region Before the stream is opened
		private sealed class Gate {
			public readonly TimersClock Clock=new TimersClock();
			public readonly List<(RunningProgramCheck check,bool isUserAway)> ListTold=new List<(RunningProgramCheck check,bool isUserAway)>();
			public readonly ProgramGate ProgramGate;
			public SystemProgramStatus Status=Current();
			public ApiException? Exception;
			public int CountAsked;

			public Gate() {
				ProgramGate=new ProgramGate(x => {
					CountAsked++;
					return Exception==null ? Task.FromResult(Status) : Task.FromException<SystemProgramStatus>(Exception);
				},Judge,(check,isUserAway) => ListTold.Add((check,isUserAway)),Clock,x => { });
			}

			///<summary>"" when the stream may be opened, else the code.</summary>
			public string Pass(bool isUserAway,bool isFirst=false) {
				try {
					ProgramGate.PassAsync(isUserAway,isFirst,CancellationToken.None).GetAwaiter().GetResult();
					return "";
				}
				catch(ApiException ex) {
					return ex.Code;
				}
			}
		}

		[TestMethod]
		public void TheStartHasAsked_TheFirstStreamAsksNotAgain_EveryOtherDoes() {
			Gate gate=new Gate();
			Assert.IsTrue(gate.ProgramGate.CheckAsync(CancellationToken.None).GetAwaiter().GetResult().CanGoOn);
			Assert.AreEqual("",gate.Pass(isUserAway:true,isFirst:true));
			Assert.AreEqual(1,gate.CountAsked);
			Assert.AreEqual("",gate.Pass(isUserAway:false));
			Assert.AreEqual(2,gate.CountAsked,"after a cut: the server may have been away for an update");
			gate.Clock.Advance(TimeSpan.FromMinutes(1));
			Assert.AreEqual("",gate.Pass(isUserAway:true,isFirst:true));
			Assert.AreEqual(3,gate.CountAsked,"the log-on window was open for a while");
		}

		[TestMethod]
		public void AnUpdate_EndsTheProgram_ToldOnce_AndNoStreamIsOpened() {
			Gate gate=new Gate();
			gate.Status.UpdateComputerName="SERVER-1";
			Assert.AreEqual(ProgramGate.CODE_MUST_CLOSE,gate.Pass(isUserAway:false));
			Assert.AreEqual(ProgramGate.CODE_MUST_CLOSE,gate.Pass(isUserAway:false));
			Assert.AreEqual(1,gate.ListTold.Count);
			Assert.IsFalse(gate.ListTold[0].isUserAway,"there may be something to save");
		}

		///<summary>A newer build waits for the next break; a connection that is cut for a moment is none.</summary>
		[TestMethod]
		public void ANewBuild_ReplacesThisOne_WhenNobodyIsAtWork() {
			Gate gate=new Gate();
			gate.Status.BuildId="bbbbbbbbbbbb2222";
			gate.Status.ReleaseVersion="0.7";
			Assert.AreEqual("",gate.Pass(isUserAway:false));
			Assert.AreEqual(0,gate.ListTold.Count);
			Assert.AreEqual(ProgramGate.CODE_MUST_CLOSE,gate.Pass(isUserAway:true));
			Assert.IsTrue(gate.ListTold.Single().check.IsNewBuildPublished);
		}

		[TestMethod]
		public void AnApiThatDoesNotSayIt_OpensNoStream_AndEndsNothing() {
			Gate gate=new Gate { Exception=new ApiUnavailableException("getProgramStatus","The OpenPMS API does not answer.") };
			Assert.ThrowsExactly<ApiUnavailableException>(() => gate.ProgramGate.PassAsync(false,false,CancellationToken.None).GetAwaiter().GetResult());
			Assert.AreEqual(0,gate.ListTold.Count);
		}
		#endregion Before the stream is opened

		#region The heartbeat
		private sealed class Beats:IDisposable {
			public readonly TimersClock Clock=new TimersClock();
			///<summary>The API's clock is another one than this computer's.</summary>
			public static readonly TimeSpan ClockAhead=TimeSpan.FromHours(3);
			public readonly List<DateTimeOffset> ListSent=new List<DateTimeOffset>();
			public readonly List<bool> ListTold=new List<bool>();
			public readonly WorkstationHeartbeat Heartbeat;
			public ComputerHeartbeat Answer=new ComputerHeartbeat { SecondsBetween=60 };
			public Exception? Exception;
			public int CountAfter;

			public Beats() {
				Heartbeat=new WorkstationHeartbeat(() => {
					ListSent.Add(Clock.GetUtcNow());
					if(Exception!=null) {
						throw Exception;
					}
					return new ApiResponse<ComputerHeartbeat>(200,Answer,"",false,"",Clock.GetUtcNow()+ClockAhead,Clock.GetUtcNow());
				},x => x==71,ListTold.Add,() => CountAfter++,Clock,x => { });
			}

			public DateTimeOffset ServerNow => Clock.GetUtcNow()+ClockAhead;

			public void Dispose() {
				Heartbeat.Dispose();
			}
		}

		[TestMethod]
		public void Heartbeat_BeginsWithTheProgram_EveryThreeMinutes_AndEachMinuteDuringAnUpdate() {
			using Beats beats=new Beats();
			DateTimeOffset dateTimeStart=beats.Clock.GetUtcNow();
			beats.Heartbeat.Start();
			beats.Heartbeat.Start();
			beats.Clock.Advance(TimeSpan.FromMinutes(7));
			CollectionAssert.AreEqual(new[] { 0d,3d,6d },beats.ListSent.Select(x => (x-dateTimeStart).TotalMinutes).ToArray());
			Assert.AreEqual(3,beats.CountAfter);
			beats.Heartbeat.IsUpdating=true;//a minute after the last one: now
			beats.Clock.Advance(TimeSpan.FromMinutes(2.5));
			CollectionAssert.AreEqual(new[] { 0d,3d,6d,7d,8d,9d },beats.ListSent.Select(x => (x-dateTimeStart).TotalMinutes).ToArray());
			beats.Heartbeat.IsUpdating=false;
			beats.Clock.Advance(TimeSpan.FromMinutes(2));
			Assert.AreEqual(6,beats.ListSent.Count);
			beats.Clock.Advance(TimeSpan.FromMinutes(1));
			Assert.AreEqual(7,beats.ListSent.Count);
			beats.Heartbeat.Dispose();
			beats.Clock.Advance(TimeSpan.FromMinutes(10));
			Assert.AreEqual(7,beats.ListSent.Count);
		}

		///<summary>SecondsBetween: not more often than that, also during an update.</summary>
		[TestMethod]
		public void Heartbeat_NeverSoonerThanTheApiAsks() {
			using Beats beats=new Beats();
			beats.Answer.SecondsBetween=100;
			beats.Heartbeat.Start();
			beats.Clock.Advance(TimeSpan.Zero);
			beats.Heartbeat.IsUpdating=true;
			beats.Clock.Advance(TimeSpan.FromSeconds(99));
			Assert.AreEqual(1,beats.ListSent.Count);
			beats.Clock.Advance(TimeSpan.FromSeconds(1));
			Assert.AreEqual(2,beats.ListSent.Count);
		}

		///<summary>An API that is away is asked again after a minute, whatever went wrong: the timer never ends the program.</summary>
		[TestMethod]
		public void Heartbeat_ThatFails_IsSentAgain() {
			using Beats beats=new Beats { Exception=new ApiUnavailableException("recordComputerHeartbeat","The OpenPMS API does not answer.") };
			beats.Heartbeat.Start();
			beats.Clock.Advance(TimeSpan.FromSeconds(60));
			beats.Exception=new InvalidOperationException();
			beats.Clock.Advance(TimeSpan.FromSeconds(60));
			beats.Exception=null;
			beats.Clock.Advance(TimeSpan.FromSeconds(60));
			Assert.AreEqual(4,beats.ListSent.Count);
			Assert.AreEqual(1,beats.CountAfter);
		}

		[TestMethod]
		public void ToldToClose_AllProgramsOfTheWorkstation_SinceThisOneStarted() {
			using Beats beats=new Beats();
			beats.Answer.DateTimeShutdown=beats.ServerNow-TimeSpan.FromSeconds(1);
			beats.Heartbeat.Start();
			beats.Clock.Advance(TimeSpan.FromMinutes(1));
			Assert.AreEqual(0,beats.ListTold.Count,"told before this program was started: it was started again afterwards");
			beats.Answer.DateTimeShutdown=beats.ServerNow;
			beats.Clock.Advance(TimeSpan.FromMinutes(6));
			CollectionAssert.AreEqual(new[] { true },beats.ListTold,"once");
		}

		///<summary>On a remote desktop several programs have the same computer name: only the one whose session was chosen closes.</summary>
		[TestMethod]
		public void ToldToClose_OneSession_ItsOwnProgramOnly() {
			using Beats beats=new Beats();
			beats.Clock.Advance(TimeSpan.FromMinutes(5));
			beats.Answer.SessionsToldToClose=new List<ComputerHeartbeatSessionsToldToCloseItem> { new ComputerHeartbeatSessionsToldToCloseItem { SessionNum=70,DateTimeTold=beats.ServerNow } };
			beats.Heartbeat.Start();
			beats.Clock.Advance(TimeSpan.FromMinutes(1));
			Assert.AreEqual(0,beats.ListTold.Count);
			beats.Answer.SessionsToldToClose.Add(new ComputerHeartbeatSessionsToldToCloseItem { SessionNum=71,DateTimeTold=beats.ServerNow });
			beats.Clock.Advance(TimeSpan.FromMinutes(3));
			CollectionAssert.AreEqual(new[] { false },beats.ListTold);
		}
		#endregion The heartbeat

		///<summary>A sign-in's sessions, also those that were opened again and of the user before.</summary>
		[TestMethod]
		public void OwnSessions_AreThoseThisProgramOpened() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSignInSession apiSignInSession=new ApiSignInSession(() => ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1"),TimeProvider.System,() => DateTimeOffset.UtcNow,x => { });
			long sessionNumFirst=apiSignInSession.GetSession(null).SessionNum;
			apiSignInSession.EndSignIn(out _);
			long sessionNumSecond=apiSignInSession.GetSession(null).SessionNum;
			Assert.AreNotEqual(sessionNumFirst,sessionNumSecond);
			Assert.IsTrue(apiSignInSession.HasOpened(sessionNumFirst) && apiSignInSession.HasOpened(sessionNumSecond));
			Assert.IsFalse(apiSignInSession.HasOpened(sessionNumSecond+1));
		}
	}
}
