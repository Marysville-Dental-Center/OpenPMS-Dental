// The log-off's one limit (ApiWaitLimit) against a stand-in of the API that takes requests and never answers. Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiWaitLimitTests {
		private static readonly TimeSpan MAX=TimeSpan.FromSeconds(4);

		///<summary>With a session, on a server that keeps every request while manualResetEventSlim isn't set.</summary>
		private static void WithServer(Action<ApiSession,FakeApiServer,ManualResetEventSlim> action) {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim(true);
			fakeApiServer.ClearRequests();
			fakeApiServer.FuncRaw=x => {
				manualResetEventSlim.Wait(TimeSpan.FromSeconds(60));
				return null;
			};
			try {
				action(apiSession,fakeApiServer,manualResetEventSlim);
			}
			finally {
				manualResetEventSlim.Set();
			}
		}

		private static void Ask(ApiSession apiSession) {
			apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities));
		}

		private static ApiUnavailableException Fails(ApiSession apiSession) {
			return Assert.ThrowsExactly<ApiUnavailableException>(() => Ask(apiSession));
		}

		///<summary>Five saves waited 30 seconds each. Together they wait once now, and what isn't sent any more can't have been done.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void ManyCalls_ToAServerThatNeverAnswers_WaitOnceTogether() {
			WithServer((apiSession,fakeApiServer,manualResetEventSlim) => {
				manualResetEventSlim.Reset();
				Stopwatch stopwatch=Stopwatch.StartNew();
				using(ApiWaitLimit.Begin(MAX,Environment.CurrentManagedThreadId)) {
					Assert.IsTrue(Fails(apiSession).IsMaybeDone,"It went out.");
					for(int i=0;i<4;i++) {
						Assert.IsFalse(Fails(apiSession).IsMaybeDone,"Not sent.");
					}
					TimeSpan timeSpanEarly=TimeSpan.FromMilliseconds(50);//a wait can end a moment early
					Assert.IsTrue(ApiWaitLimit.Cap(TimeSpan.FromSeconds(10))<timeSpanEarly);
					ApiWaitLimit.Wait(TimeSpan.FromSeconds(10),x => Assert.IsTrue(x<timeSpanEarly,x.ToString()));
				}
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(12),stopwatch.Elapsed.ToString());
				Assert.AreEqual(1,fakeApiServer.GetRequests().Count);
				Assert.AreEqual(TimeSpan.FromSeconds(10),ApiWaitLimit.Cap(TimeSpan.FromSeconds(10)));
				manualResetEventSlim.Set();
				Ask(apiSession);//as before, after it
			});
		}

		///<summary>A slow server is no silent one: its answers cost nothing of the time.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void CallsThatAreAnswered_AreNeverCutShort() {
			WithServer((apiSession,fakeApiServer,manualResetEventSlim) => {
				fakeApiServer.FuncRaw=x => {
					Thread.Sleep(500);
					return null;
				};
				using(ApiWaitLimit.Begin(MAX,Environment.CurrentManagedThreadId)) {
					for(int i=0;i<10;i++) {//longer together than MAX
						Ask(apiSession);
					}
					Assert.AreEqual(MAX,ApiWaitLimit.Cap(TimeSpan.FromSeconds(10)));
				}
			});
		}

		///<summary>A save that is cut off after a moment may have been done. So it is not begun: then "not saved" is true.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void WithTooLittleTimeLeft_NothingIsSent() {
			WithServer((apiSession,fakeApiServer,manualResetEventSlim) => {
				using(ApiWaitLimit.Begin(ApiWaitLimit.LeastToSend+TimeSpan.FromSeconds(1),Environment.CurrentManagedThreadId)) {
					ApiWaitLimit.Wait(TimeSpan.FromSeconds(1.5),x => Thread.Sleep(x));
					Assert.IsFalse(Fails(apiSession).IsMaybeDone);
					Assert.AreEqual(0,fakeApiServer.GetRequests().Count);
				}
			});
		}

		///<summary>The log-off writes lines of its own into the audit trail. They are sent also when its time is used up: nobody can enter them again.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void ALineOfTheLogOffItself_IsSent_WhenTheTimeIsUsedUp() {
			WithServer((apiSession,fakeApiServer,manualResetEventSlim) => {
				PrintLogQueue printLogQueue=new PrintLogQueue((body,key,generation) => Ask(apiSession),() => 1,TimeProvider.System,_ => { },funcGetUserNum:() => 7);
				using(ApiWaitLimit.Begin(TimeSpan.Zero,-1)) {
					Assert.IsFalse(Fails(apiSession).IsMaybeDone,"The log-off sends nothing more.");
					printLogQueue.Enqueue(new System.Text.Json.Nodes.JsonObject { ["StatementNum"]=1 });
					printLogQueue.EndSignIn(ApiWaitLimit.OfLines);
				}
				Assert.AreEqual(1,fakeApiServer.GetRequests().Count);
			});
		}

		///<summary>What the log-off starts is in it, on the windows' thread by Invoke and on a thread of its own; what was at work before is not.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void ItHoldsForWhatTheLogOffStarts_AndForNothingElse() {
			using ManualResetEventSlim manualResetEventSlimAsked=new ManualResetEventSlim();
			TimeSpan timeSpanOfOther=TimeSpan.Zero;
			Thread threadOther=new Thread(() => {
				manualResetEventSlimAsked.Wait();
				timeSpanOfOther=ApiWaitLimit.Cap(TimeSpan.FromSeconds(30));
			});
			threadOther.Start();
			ApiSendAsyncTests.RunInWindow(async form => {
				int managedThreadIdWindows=Environment.CurrentManagedThreadId;
				await Task.Factory.StartNew(() => {//as the program's own log-off, on a thread beside the windows
					using(ApiWaitLimit.Begin(MAX,-1)) {
						Assert.AreEqual(MAX,form.Invoke(() => ApiWaitLimit.Cap(TimeSpan.FromSeconds(30))),"The windows' thread, by Invoke.");
						Assert.AreEqual(MAX,Task.Run(() => ApiWaitLimit.Cap(TimeSpan.FromSeconds(30))).GetAwaiter().GetResult(),"A thread that it starts.");
					}
					using(ApiWaitLimit.Begin(MAX,managedThreadIdWindows)) {
						manualResetEventSlimAsked.Set();
						threadOther.Join();
						form.Invoke(() => {
							ApiWaitLimit.EndCurrent();//the log-on window comes
							Assert.AreEqual(TimeSpan.FromSeconds(30),ApiWaitLimit.Cap(TimeSpan.FromSeconds(30)));
						});
						Assert.AreEqual(TimeSpan.FromSeconds(30),ApiWaitLimit.Cap(TimeSpan.FromSeconds(30)));
					}
				},TaskCreationOptions.LongRunning);
			});
			Assert.AreEqual(TimeSpan.FromSeconds(30),timeSpanOfOther,"A thread of its own, for example one that sends a claim.");
		}
	}
}
