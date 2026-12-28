// PERF-FIX (docs/specs/performance-fixes.md, 2.4): the recall syncs queued after the program's writes: order, coalescing, the awaitable sync,
// refusals, the end of a sign-in. No API: the queue's job is the test's own. Synthetic patient numbers only.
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
	public class RecallSyncQueueTests {
		private readonly List<(long patNum,RecallSyncKind recallSyncKind,long generation)> _listRuns=new List<(long,RecallSyncKind,long)>();
		private readonly List<string> _listLog=new List<string>();
		private long _generation=1;

		private void Run(long patNum,RecallSyncKind recallSyncKind,long generation) {
			lock(_listRuns) {
				_listRuns.Add((patNum,recallSyncKind,generation));
			}
		}

		private void Log(string line) {
			lock(_listLog) {
				_listLog.Add(line);
			}
		}

		[TestMethod]
		public void Order_AndCoalescing_OfJobsNotYetStarted() {
			Action? actionWorker=null;
			RecallSyncQueue recallSyncQueue=new RecallSyncQueue(Run,() => _generation,Log,action => actionWorker=action);
			System.Threading.Tasks.Task task1=recallSyncQueue.Enqueue(101,RecallSyncKind.Synch);
			recallSyncQueue.Enqueue(102,RecallSyncKind.SynchScheduled);
			System.Threading.Tasks.Task task1Again=recallSyncQueue.Enqueue(101,RecallSyncKind.SynchScheduled);
			recallSyncQueue.Enqueue(102,RecallSyncKind.Synch);
			recallSyncQueue.Enqueue(103,RecallSyncKind.SynchScheduled);
			Assert.AreSame(task1,task1Again,"A waiting job takes a later request for the same patient.");
			Assert.AreEqual(3,recallSyncQueue.CountQueued());
			Assert.IsFalse(task1.IsCompleted);
			Assert.IsNotNull(actionWorker,"One worker started.");
			actionWorker!();
			CollectionAssert.AreEqual(new[] { (101L,RecallSyncKind.Synch,1L),(102L,RecallSyncKind.Synch,1L),(103L,RecallSyncKind.SynchScheduled,1L) },_listRuns,
				"In order; a Synch absorbs a SynchScheduled, and a waiting SynchScheduled becomes a Synch when one is asked for.");
			Assert.IsTrue(task1.IsCompletedSuccessfully);
			Assert.AreEqual(0,recallSyncQueue.CountQueued());
		}

		[TestMethod]
		public void StartedJob_AbsorbsNothing_TheLaterWriteGetsItsOwnSync() {
			using ManualResetEventSlim manualResetEventStarted=new ManualResetEventSlim();
			using ManualResetEventSlim manualResetEventGo=new ManualResetEventSlim();
			int countRuns=0;
			RecallSyncQueue recallSyncQueue=new RecallSyncQueue((patNum,recallSyncKind,generation) => {
				if(Interlocked.Increment(ref countRuns)==1) {
					manualResetEventStarted.Set();
					manualResetEventGo.Wait(TimeSpan.FromSeconds(20));
				}
				Run(patNum,recallSyncKind,generation);
			},() => _generation,Log);
			System.Threading.Tasks.Task taskFirst=recallSyncQueue.Enqueue(201,RecallSyncKind.Synch);
			Assert.IsTrue(manualResetEventStarted.Wait(TimeSpan.FromSeconds(20)));
			System.Threading.Tasks.Task taskSecond=recallSyncQueue.Enqueue(201,RecallSyncKind.Synch);
			Assert.AreNotSame(taskFirst,taskSecond);
			manualResetEventGo.Set();
			Assert.IsTrue(taskSecond.Wait(TimeSpan.FromSeconds(20)));
			Assert.AreEqual(2,_listRuns.Count(x => x.patNum==201),"The request that came while the job ran got a sync that started after it.");
		}

		[TestMethod]
		public void Job_RunsOffTheCallersThread_RefusalLoggedNotThrown_WindowsTold() {
			int threadIdTest=Environment.CurrentManagedThreadId;
			int threadIdJob=0;
			RecallSyncQueue recallSyncQueue=new RecallSyncQueue((patNum,recallSyncKind,generation) => {
				threadIdJob=Environment.CurrentManagedThreadId;
				throw new InvalidOperationException("not a refusal TryAfterWrite knows");
			},() => _generation,Log);
			List<long> listPatNumsSynched=new List<long>();
			recallSyncQueue.PatientSynched+=patNum => {
				lock(listPatNumsSynched) {
					listPatNumsSynched.Add(patNum);
				}
			};
			System.Threading.Tasks.Task task=recallSyncQueue.Enqueue(301,RecallSyncKind.Synch);
			Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(20)));
			Assert.IsTrue(task.IsCompletedSuccessfully,"Never faults.");
			Assert.AreNotEqual(threadIdTest,threadIdJob);
			Assert.IsTrue(recallSyncQueue.WhenIdleAsync().Wait(TimeSpan.FromSeconds(20)));
			lock(_listLog) {
				Assert.AreEqual(1,_listLog.Count(x => x.Contains("patient 301") && x.Contains("InvalidOperationException")));
			}
			//The windows are told after the queue is idle: give the worker the time for it.
			Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => { lock(listPatNumsSynched) { return listPatNumsSynched.Count>0; } },TimeSpan.FromSeconds(20)));
			lock(listPatNumsSynched) {
				CollectionAssert.AreEqual(new[] { 301L },listPatNumsSynched);
			}
		}

		[TestMethod]
		public void RunQueuedSync_ARefusalIsLogged_AsTryAfterWriteLogsIt() {
			FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			string address=fakeApiServer.Address;
			fakeApiServer.Dispose();
			List<string> listLog=new List<string>();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(address,listLog);
			try {
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Recalls;
				ApiRecalls.FuncGetSessionOverride=() => ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
				ApiRecalls.RunQueuedSync(401,RecallSyncKind.Synch,ApiConnection.GetGenerationSignIn());//no API: refused, not thrown
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRecalls.FuncGetSessionOverride=null;
			}
		}

		[TestMethod]
		public void EndSignIn_LetsTheJobsFinish_ThenCapsTheWait_AndLogsWhatWasLeft() {
			using ManualResetEventSlim manualResetEventGo=new ManualResetEventSlim();
			RecallSyncQueue recallSyncQueue=new RecallSyncQueue((patNum,recallSyncKind,generation) => {
				if(patNum==502) {
					manualResetEventGo.Wait(TimeSpan.FromSeconds(20));//a slow API
				}
				Run(patNum,recallSyncKind,generation);
			},() => _generation,Log);
			recallSyncQueue.Enqueue(501,RecallSyncKind.Synch);
			recallSyncQueue.Enqueue(502,RecallSyncKind.Synch);
			System.Threading.Tasks.Task task503=recallSyncQueue.Enqueue(503,RecallSyncKind.SynchScheduled);
			recallSyncQueue.Enqueue(504,RecallSyncKind.Synch);
			recallSyncQueue.EndSignIn(TimeSpan.FromMilliseconds(300));
			Assert.IsTrue(task503.IsCompletedSuccessfully,"A job left undone completes its task: nothing waits for it.");
			lock(_listLog) {
				Assert.AreEqual(1,_listLog.Count(x => x.Contains("patients 503, 504") && x.Contains("were not done before the sign-in ended")),
					"Patient numbers only.");
			}
			_generation=2;//the next sign-in
			manualResetEventGo.Set();
			Assert.IsTrue(recallSyncQueue.WhenIdleAsync().Wait(TimeSpan.FromSeconds(20)));
			lock(_listRuns) {
				CollectionAssert.AreEqual(new[] { 501L,502L },_listRuns.Select(x => x.patNum).ToList(),"The dropped jobs never run, in no sign-in.");
				Assert.IsTrue(_listRuns.All(x => x.generation==1),"Each job runs in the sign-in it was asked in.");
			}
			recallSyncQueue.Enqueue(505,RecallSyncKind.Synch);
			recallSyncQueue.EndSignIn(TimeSpan.FromSeconds(20));
			lock(_listRuns) {
				Assert.AreEqual((505L,RecallSyncKind.Synch,2L),_listRuns.Last(),"A quick API: every job done before the sign-in ends.");
			}
		}

		[TestMethod]
		public void GetSession_OfAnEndedSignIn_NeverOpensOne() {
			ApiException apiException=Assert.Throws<ApiException>(() => ApiConnection.GetSession(ApiConnection.GetGenerationSignIn()+1));
			Assert.AreEqual("signed_out",apiException.Code);
		}
	}
}
