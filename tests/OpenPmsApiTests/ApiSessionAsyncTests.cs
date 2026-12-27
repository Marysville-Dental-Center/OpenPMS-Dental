// API-READS, piece L5 (docs/specs/api-reads.md, sections 1.1 and 15.2): a window never waits for the session: not for the sign-in, not for a refresh, not for an API that is down.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiSessionAsyncTests {
		private const double MsAllowed=50;

		private static ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetCapabilities);
		}

		private static ApiSignInSession MakeSignIn(Func<ApiSession> funcOpen,TimeProvider timeProvider) {
			return new ApiSignInSession(funcOpen,timeProvider,() => timeProvider.GetUtcNow(),x => { });
		}

		///<summary>The longest time that the window of form took to answer while the task that func begins on its thread is under way.</summary>
		private static async Task<double> Measure(Form form,Func<Task> func) {
			bool isDone=false;
			double msLongest=0;
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			Task taskMouse=Task.Run(async () => {
				while(!Volatile.Read(ref isDone)) {
					long timestamp=Stopwatch.GetTimestamp();
					manualResetEventSlim.Set();
					form.Invoke(() => { });
					msLongest=Math.Max(msLongest,Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds);
					await Task.Delay(5).ConfigureAwait(false);
				}
			});
			manualResetEventSlim.Wait();//the first message is on its way, so that what func does before its first await counts too
			await func();
			Volatile.Write(ref isDone,true);
			await taskMouse;
			return msLongest;
		}

		///<summary>A busy computer can hold up any thread for 50 ms; a window that waits does so each time. So the best of three counts.</summary>
		private static void AssertGoesOn(string what,Func<double> funcMeasure) {
			List<double> listMs=new List<double>();
			while(listMs.Count<3 && !listMs.Any(x => x<=MsAllowed)) {
				listMs.Add(funcMeasure());
			}
			Assert.IsTrue(listMs.Min()<=MsAllowed,what+": the window stood still for "+string.Join(", ",listMs.Select(x => x.ToString("0")))+" ms.");
		}

		///<summary>The stand-in holds the sign-in back 2 seconds. A screen of ScreenLoader and an async method of the window ask at the same time.</summary>
		private static double MeasureSignIn(bool isWaiting) {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSignInSession apiSignInSession=MakeSignIn(() => ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1"),TimeProvider.System);
			fakeApiServer.CreateDelayMs=2000;
			double ms=0;
			ApiSendAsyncTests.RunInWindow(async form => {
				ms=await Measure(form,async () => {
					if(isWaiting) {
						apiSignInSession.GetSession(null);
						return;
					}
					long timestamp=Stopwatch.GetTimestamp();
					TaskCompletionSource<string> taskCompletionSource=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
					using ScreenLoader<string> screenLoader=new ScreenLoader<string>(SynchronizationContext.Current!);
					screenLoader.Start(async cancellationToken => {
						ApiSession apiSession=await apiSignInSession.GetSessionAsync(null,cancellationToken);
						return (await apiSession.SendAsync<SystemCapabilities>(MakeCall())).Value!.ApiVersion??"";
					},x => taskCompletionSource.SetResult(x),x => taskCompletionSource.SetException(x));
					ApiSession apiSessionWindow=await apiSignInSession.GetSessionAsync(null,CancellationToken.None);
					Assert.IsNotNull((await apiSessionWindow.SendAsync<SystemCapabilities>(MakeCall())).Value);
					Assert.AreNotEqual("",await taskCompletionSource.Task);
					Assert.IsTrue(screenLoader.IsShown);
					Assert.IsTrue(Stopwatch.GetElapsedTime(timestamp).TotalSeconds>=1.9,"The sign-in was held back.");
				});
			});
			Assert.AreEqual(1,fakeApiServer.GetRequests().Count(x => x.Method=="POST" && x.PathAndQuery=="/api/v1/auth/sessions"),"one sign-in for all");
			return ms;
		}

		[TestMethod]
		public void TheSignInHeldBack2Seconds_TheWindowGoesOnAnswering() {
			AssertGoesOn("The sign-in",() => MeasureSignIn(isWaiting:false));
		}

		///<summary>That the test above would see it.</summary>
		[TestMethod]
		public void AWindowThatWaitsForTheSignIn_IsSeenByTheMeasure() {
			Assert.IsTrue(MeasureSignIn(isWaiting:true)>1500);
		}

		[TestMethod]
		public void ARefreshHeldBack2Seconds_TheWindowGoesOnAnswering() {
			AssertGoesOn("The refresh",() => {
				using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
				ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
				using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>(),manualTimeProvider);
				ApiSignInSession apiSignInSession=MakeSignIn(() => ApiSession.Open(apiTransport,manualTimeProvider,7,ApiAuthMethod.Password,"EXAMPLE-WS1"),manualTimeProvider);
				apiSignInSession.GetSession(null);
				manualTimeProvider.Advance(TimeSpan.FromMinutes(14.5));
				fakeApiServer.RefreshDelayMs=2000;
				double ms=0;
				ApiSendAsyncTests.RunInWindow(async form => {
					ms=await Measure(form,async () => {
						ApiSession apiSession=await apiSignInSession.GetSessionAsync(null,CancellationToken.None);
						await Task.WhenAll(apiSession.SendAsync<SystemCapabilities>(MakeCall()),apiSession.SendAsync<SystemCapabilities>(MakeCall()));
					});
				});
				Assert.AreEqual(1,fakeApiServer.CountRefreshes);
				return ms;
			});
		}

		///<summary>An API that is down: the attempt takes its time and fails. Everybody who asked meanwhile learns it from that one attempt, a screen that was closed is not kept waiting, and the
		///next question is a new attempt.</summary>
		[TestMethod]
		public void TheApiIsDown_OneAttemptForAll_AndWhoGivesUpIsFreeAtOnce() {
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			int countOpens=0;
			ApiSignInSession apiSignInSession=MakeSignIn(() => {
				Interlocked.Increment(ref countOpens);
				Assert.IsTrue(manualResetEventSlim.Wait(TimeSpan.FromSeconds(30)));
				throw new ApiUnavailableException("createAuthSession","The OpenPMS API is not answering.");
			},TimeProvider.System);
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			ApiSendAsyncTests.RunInWindow(async form => {
				double ms=await Measure(form,async () => {
					Task<ApiSession> taskGivenUp=apiSignInSession.GetSessionAsync(null,cancellationTokenSource.Token);
					List<Task<ApiSession>> listTasks=Enumerable.Range(0,3).Select(x => apiSignInSession.GetSessionAsync(null,CancellationToken.None)).ToList();
					cancellationTokenSource.Cancel();
					await Assert.ThrowsAsync<OperationCanceledException>(() => taskGivenUp);
					Assert.IsFalse(manualResetEventSlim.IsSet);
					Assert.IsFalse(listTasks.Any(x => x.IsCompleted));
					manualResetEventSlim.Set();
					foreach(Task<ApiSession> task in listTasks) {
						await Assert.ThrowsExactlyAsync<ApiUnavailableException>(() => task);
					}
				});
				Assert.IsTrue(ms<1000,"The window stood still for "+ms+" ms.");
			});
			Assert.AreEqual(1,countOpens);
			ApiSendAsyncTests.RunInWindow(async form => await Assert.ThrowsExactlyAsync<ApiUnavailableException>(() => apiSignInSession.GetSessionAsync(null,CancellationToken.None)));
			Assert.AreEqual(2,countOpens);
		}

		///<summary>The user logs off while the session is being opened: what was asked before never gets the session of whoever signs in next.</summary>
		[TestMethod]
		public void TheUserLogsOffMeanwhile_NobodyGetsTheNextUsersSession() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			ApiSignInSession apiSignInSession=MakeSignIn(() => {
				Assert.IsTrue(manualResetEventSlim.Wait(TimeSpan.FromSeconds(30)));
				return ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1");
			},TimeProvider.System);
			long generation=apiSignInSession.GetGenerationSignIn();
			Task<ApiSession> taskFormer=apiSignInSession.GetSessionAsync(null,CancellationToken.None);
			apiSignInSession.EndSignIn(out _);
			Task<ApiSession> taskNext=apiSignInSession.GetSessionAsync(null,CancellationToken.None);
			manualResetEventSlim.Set();
			ApiSendAsyncTests.RunInWindow(async form => {
				ApiSession apiSession=await taskNext;
				Assert.IsTrue(apiSession.IsOpen);
				ApiException apiException=await Assert.ThrowsExactlyAsync<ApiException>(() => taskFormer);
				Assert.AreEqual("signed_out",apiException.Code);
				apiException=await Assert.ThrowsExactlyAsync<ApiException>(() => apiSignInSession.GetSessionAsync(generation,CancellationToken.None));
				Assert.AreEqual("signed_out",apiException.Code);
				Task<ApiSession> taskOpen=apiSignInSession.GetSessionAsync(null,CancellationToken.None);
				Assert.IsTrue(taskOpen.IsCompletedSuccessfully,"An open session is there at once.");
				Assert.AreSame(apiSession,await taskOpen);
			});
		}
	}
}
