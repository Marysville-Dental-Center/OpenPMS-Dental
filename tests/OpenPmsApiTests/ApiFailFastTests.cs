// PERF-FIX (docs/specs/performance-fixes.md, 2.1): fail fast from the transport and the background recheck, against the fake API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiFailFastTests {
		private const string ADDRESS="api.example.com:8443";

		///<summary>The recheck's wait, opened by the test: each wait takes one Release.</summary>
		private sealed class GateDelay {
			private readonly SemaphoreSlim _semaphoreSlim=new SemaphoreSlim(0);
			private int _countWaits;

			public int CountWaits => Volatile.Read(ref _countWaits);

			public async Task DelayAsync(TimeSpan timeSpan) {
				Interlocked.Increment(ref _countWaits);
				await _semaphoreSlim.WaitAsync().ConfigureAwait(false);
			}

			public void Release() {
				_semaphoreSlim.Release();
			}
		}

		private static void WaitUntil(Func<bool> funcCondition,string message) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!funcCondition()) {
				if(stopwatch.Elapsed>TimeSpan.FromSeconds(20)) {
					Assert.Fail(message);
				}
				Thread.Sleep(10);
			}
		}

		[TestMethod]
		public void Transport_NoAnswerNotesFailure_AnyAnswerNotesSuccess() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog,apiFailFast:apiFailFast);
			apiFailFast.NoteFailure();
			fakeApiServer.HealthRefuseCode="client_not_registered";
			ApiException apiException=Assert.Throws<ApiForbiddenException>(() => apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth)));
			Assert.AreEqual(403,apiException.Status);
			Assert.IsFalse(apiFailFast.IsFailing(),"A refusal is an answer: the API is there.");
			fakeApiServer.HealthRefuseCode="";
			fakeApiServer.IsHealthDown=true;
			apiFailFast.NoteFailure();
			Assert.Throws<ApiException>(() => apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth)));
			Assert.IsFalse(apiFailFast.IsFailing(),"A server error is an answer too.");
			fakeApiServer.Stop();
			Assert.ThrowsExactly<ApiUnavailableException>(() => apiTransport.Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth)));
			Assert.IsTrue(apiFailFast.IsFailing(),"No answer: the routed areas fail at once from now on.");
		}

		[TestMethod]
		public void IsRouted_WhileFailing_ThrowsAtOnceWithoutAsking_ThenAnAnswerResumes() {
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			int countAsked=0;
			Func<SystemCapabilities?> funcKept=() => {
				countAsked++;
				return ApiAreaTests.CapabilitiesServingEveryArea();
			};
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Maintenance,true,funcKept,apiFailFast,ADDRESS));
			Assert.IsFalse(apiFailFast.IsFailing(),"Kept capabilities change nothing.");
			apiFailFast.NoteFailure();//a call of another area got no answer
			ApiAreaUnavailableException ex=Assert.ThrowsExactly<ApiAreaUnavailableException>(
				() => ApiRouting.IsRouted(ApiArea.Maintenance,true,funcKept,apiFailFast,ADDRESS));
			Assert.AreEqual(ApiAreaUnavailableException.CODE_NOT_ANSWERING,ex.Code);
			Assert.AreEqual("The OpenPMS API at api.example.com:8443 is not answering; maintenance cannot be used until it is back.",ex.Message,
				"The message staff saw after the time-out, now at once.");
			Assert.AreEqual(1,countAsked,"Nothing asked while failing.");
			apiFailFast.NoteSuccess();
			Assert.IsTrue(ApiRouting.IsRouted(ApiArea.Maintenance,true,funcKept,apiFailFast,ADDRESS));
		}

		[TestMethod]
		public void Recheck_OneAtATime_NeverOnTheCallersThread_UntilAnAnswer() {
			GateDelay gateDelay=new GateDelay();
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider(),gateDelay.DelayAsync);
			int threadIdTest=Environment.CurrentManagedThreadId;
			List<int> listThreadIds=new List<int>();
			int countRunning=0;
			int countRunningMax=0;
			bool isAnswering=false;
			apiFailFast.SetRecheck(() => {
				int running=Interlocked.Increment(ref countRunning);
				lock(listThreadIds) {
					listThreadIds.Add(Environment.CurrentManagedThreadId);
					countRunningMax=Math.Max(countRunningMax,running);
				}
				if(Volatile.Read(ref isAnswering)) {
					apiFailFast.NoteSuccess();
				}
				else {
					apiFailFast.NoteFailure();//the health check got no answer: noted by the transport, which starts no second recheck
				}
				Interlocked.Decrement(ref countRunning);
			});
			apiFailFast.NoteFailure();
			apiFailFast.NoteFailure();
			apiFailFast.NoteFailure();
			Assert.IsTrue(apiFailFast.IsRechecking());
			WaitUntil(() => gateDelay.CountWaits==1,"The recheck waits its interval first.");
			Assert.AreEqual(0,listThreadIds.Count,"Nothing checked before the interval.");
			gateDelay.Release();
			WaitUntil(() => gateDelay.CountWaits==2,"No answer: the recheck waits and tries again.");
			Assert.IsTrue(apiFailFast.IsFailing());
			Volatile.Write(ref isAnswering,true);
			gateDelay.Release();
			WaitUntil(() => !apiFailFast.IsRechecking(),"An answer ends the rechecks.");
			Assert.IsFalse(apiFailFast.IsFailing());
			Assert.AreEqual(2,listThreadIds.Count);
			Assert.IsFalse(listThreadIds.Contains(threadIdTest),"Never on the caller's thread.");
			Assert.AreEqual(1,countRunningMax,"One at a time.");
		}

		[TestMethod]
		public void Recheck_AnotherCallsAnswer_EndsItWithoutChecking() {
			GateDelay gateDelay=new GateDelay();
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider(),gateDelay.DelayAsync);
			int countChecks=0;
			apiFailFast.SetRecheck(() => Interlocked.Increment(ref countChecks));
			apiFailFast.NoteFailure();
			WaitUntil(() => gateDelay.CountWaits==1,"The recheck waits.");
			apiFailFast.NoteSuccess();
			gateDelay.Release();
			WaitUntil(() => !apiFailFast.IsRechecking(),"Ended.");
			Assert.AreEqual(0,countChecks);
			apiFailFast.SetRecheck(null);
			apiFailFast.NoteFailure();
			Assert.IsFalse(apiFailFast.IsRechecking(),"Without a health check (no transport yet) nothing starts.");
		}

		[TestMethod]
		public void HealthCheck_ThroughTheTransport_FindsTheApiAgain() {
			GateDelay gateDelay=new GateDelay();
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider(),gateDelay.DelayAsync);
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			fakeApiServer.IsHealthDown=true;//a 503 is an answer: the API is there
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,listLog,apiFailFast:apiFailFast);
			apiFailFast.SetRecheck(ApiFailFast.MakeHealthCheck(apiTransport));
			apiFailFast.NoteFailure();
			WaitUntil(() => gateDelay.CountWaits==1,"The recheck waits.");
			gateDelay.Release();
			WaitUntil(() => !apiFailFast.IsRechecking(),"The health check answered.");
			Assert.IsFalse(apiFailFast.IsFailing());
			RecordedRequest recordedRequest=fakeApiServer.GetRequests().Single();
			Assert.AreEqual("/api/v1/health",recordedRequest.PathAndQuery);
			Assert.AreEqual("",recordedRequest.GetHeader("Authorization"),"No token: no session's activity.");
		}

		[TestMethod]
		public void HealthCheck_ApiStillDown_KeepsFailingAndNeverThrows() {
			FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			string address=fakeApiServer.Address;
			fakeApiServer.Dispose();
			ApiFailFast apiFailFast=new ApiFailFast(new ManualTimeProvider());
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(address,listLog,apiFailFast:apiFailFast);
			ApiFailFast.MakeHealthCheck(apiTransport)();
			Assert.IsTrue(apiFailFast.IsFailing());
			Assert.AreEqual(0,listLog.Count(x => x.Contains("trying once more")),"The health check is not retried.");
		}
	}
}
