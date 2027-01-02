// READS-G, piece G1 (docs/specs/api-reads.md, sections 5.3 and 15.1): Send and SendAsync do the same with every answer, failure, time limit and
// cancellation, the session's token included, and a window that awaits a call goes on answering.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiSendAsyncTests {
		private const string PROBLEM="application/problem+json";
		private const string TEXT_NOT_AVAILABLE="The OpenPMS API is not available right now. Please try again in a minute.";
		private const string ITEM="{\"ItemNum\":5,\"Name\":\"Example item\"}";
		private static readonly Dictionary<string,long> _dictPath=new Dictionary<string,long> { { "ItemNum",5 } };

		#region Both ways alike
		///<summary>Every kind of answer, once with Send and once with SendAsync: the same value or exception with all it says, the same requests, the same log.</summary>
		[TestMethod]
		public void EveryAnswer_IsTheSame_BothWays() {
			foreach((string what,ScriptedAnswer answer) in new[] {
				("an item",new ScriptedAnswer(200,ITEM) { ETag="\"v1\"" }),
				("a replayed answer with signals",new ScriptedAnswer(201,ITEM) { Headers={ ["Idempotent-Replayed"]="true",["Openpms-Signal-Nums"]="12,13,x" } }),
				("a member this build does not know",new ScriptedAnswer(200,"{\"ItemNum\":5,\"Name\":\"A\",\"New\":[1]}")),
				("no JSON",new ScriptedAnswer(200,"<html></html>") { MediaType="text/html" }),
				("broken JSON",new ScriptedAnswer(200,"{\"ItemNum\":")),
				("JSON null",new ScriptedAnswer(200,"null")),
				("nothing",new ScriptedAnswer(200,"")),
				("not changed",new ScriptedAnswer(304,"")),
				("bad request",MakeProblem(400,"validation_failed",",\"errors\":[{\"field\":\"Name\",\"message\":\"Too long.\",\"code\":\"too_long\"}]")),
				("unauthorized",MakeProblem(401,"unauthorized")),
				("forbidden",MakeProblem(403,"not_granted",",\"Permissions\":[\"Setup\"],\"DateLimit\":\"2026-12-01\"")),
				("not found",MakeProblem(404,"not_found")),
				("in use",MakeProblem(409,"in_use",",\"references\":[{\"kind\":\"Appointment\",\"num\":7,\"text\":\"an appointment\",\"name\":\"Example\"}],\"count\":3")),
				("in doubt",MakeProblem(409,"save_in_doubt")),
				("a question",MakeProblem(409,"question",",\"question\":{\"code\":\"auto_code\",\"text\":\"Change?\",\"choices\":[{\"label\":\"Yes\",\"value\":\"Yes\"}]}")),
				("changed elsewhere",MakeProblem(412,"precondition_failed")),
				("refused",MakeProblem(422,"plan_changed")),
				("too many",new ScriptedAnswer(429,"") { Headers={ ["Retry-After"]="7" } }),
				("a failure without a problem",new ScriptedAnswer(500,"oops") { MediaType="text/plain" }),
				("the image store",MakeProblem(503,ApiTransport.CodeStoreUnavailable)),
			}) {
				string outcome=AssertSameBothWays(what,TestOperations.CreateItem,() => new[] { answer });
				StringAssert.Contains(outcome,"requests=1;",what+": an answer, whatever its status, is never asked for again. "+outcome);
				if(answer.MediaType==PROBLEM) {//else both ways would only be the same in reading nothing of it
					StringAssert.Contains(outcome,"RequestId=\"req-",what+": the problem was read. "+outcome);
				}
			}
		}

		///<summary>What staff read when the API has no words of its own: for a server that is not there now what to do, and for an error what the administrator needs, in one last line.</summary>
		[TestMethod]
		public void AStatusWithoutWords_IsSaidPlainly_AndOnesOwnWordsStay() {
			foreach(int status in new[] { 502,503,504 }) {
				string outcome=AssertSameBothWays("status "+status,TestOperations.GetItem,() => new[] { new ScriptedAnswer(status,"") });
				StringAssert.StartsWith(outcome,"ApiException "+TEXT_NOT_AVAILABLE+" ");
				StringAssert.Contains(outcome,"\nlog: getTestItem: status="+status+" ");
			}
			foreach(string requestId in new[] { "","request-7" }) {
				ScriptedAnswer scriptedAnswer=requestId=="" ? new ScriptedAnswer(500,"<html>") : new ScriptedAnswer(500,"{\"type\":\"about:blank\",\"title\":\"\",\"status\":500,\"code\":\"internal_error\",\"instance\":\""+requestId+"\",\"detail\":\"\"}") { MediaType=PROBLEM };
				StringAssert.StartsWith(AssertSameBothWays("an error "+requestId,TestOperations.GetItem,() => new[] { scriptedAnswer }),
					"ApiException The OpenPMS API had an error. Please try again; if it stays, tell your administrator:\r\ngetTestItem, 500"+(requestId=="" ? "" : ", "+requestId)+" ");
			}
			StringAssert.StartsWith(AssertSameBothWays("its own words",TestOperations.GetItem,() => new[] { MakeProblem(503,"example_down") }),
				"ApiException The title. ");
		}

		[TestMethod]
		public void EveryFailureOfTheConnection_IsTheSame_BothWays() {
			ScriptedAnswer answerItem=new ScriptedAnswer(200,ITEM);
			string outcome=AssertSameBothWays("fails once, a read",TestOperations.GetItem,() => new[] { ScriptedAnswer.Fail(),answerItem });
			StringAssert.Contains(outcome,"requests=2;");
			StringAssert.Contains(outcome,"Example item");
			outcome=AssertSameBothWays("fails once, a save with a key",TestOperations.CreateItem,() => new[] { ScriptedAnswer.Fail(),answerItem });
			StringAssert.Contains(outcome,"keys=1","The same Idempotency-Key both times.");
			outcome=AssertSameBothWays("fails once, then refused",TestOperations.CreateItem,() => new[] { ScriptedAnswer.Fail(),MakeProblem(422,"idempotency_mismatch") });
			StringAssert.Contains(outcome,"earlierTryLost=True");
			outcome=AssertSameBothWays("fails twice",TestOperations.GetItem,() => new[] { ScriptedAnswer.Fail(),ScriptedAnswer.Fail() });
			StringAssert.Contains(outcome,"is not answering.");//in the log
			StringAssert.StartsWith(outcome,"ApiUnavailableException "+TEXT_NOT_AVAILABLE+" ");
			StringAssert.Contains(outcome,"failing=True");
			outcome=AssertSameBothWays("never repeated, with a key",TestOperations.CreateItemOnce,() => new[] { ScriptedAnswer.Fail(),answerItem });
			StringAssert.Contains(outcome,"requests=1;","Every try counts outside the practice: only a person asks again.");
			outcome=AssertSameBothWays("never repeated, although the call allows it",TestOperations.CreateItemOnce,() => new[] { ScriptedAnswer.Fail(),answerItem },x => x.IsRetryAllowed=true);
			StringAssert.Contains(outcome,"requests=1;");
			foreach(ApiOperation apiOperation in new[] { ApiOperations.RequestPdmpReport,ApiOperations.OpenPdmpReport,ApiOperations.OpenPostcardDesign,ApiOperations.TestPostcardAccount,ApiOperations.OpenErxPage,
				ApiOperations.RegisterErxClinic,ApiOperations.TestErxClinic,ApiOperations.CheckPostalAddress,ApiOperations.TestPostalAddressCheck,ApiOperations.CallPhoneNumber })
			{
				Assert.IsTrue(apiOperation.IsNeverRepeated && apiOperation.TakesIdempotencyKey,apiOperation.OperationId);
			}
			outcome=AssertSameBothWays("a change without a key",TestOperations.UpdateItem,() => new[] { ScriptedAnswer.Fail(),answerItem });
			StringAssert.Contains(outcome,"requests=1;","It may have been done: never sent again by itself.");
			outcome=AssertSameBothWays("the host is not found",TestOperations.GetItem,() => new[] { ScriptedAnswer.Fail(SocketError.HostNotFound),answerItem });
			StringAssert.Contains(outcome,"requests=1;");
			outcome=AssertSameBothWays("stops in the middle",TestOperations.GetItem,() => new[] { new ScriptedAnswer(200,ITEM) { End=BodyEnd.Broken },answerItem });
			StringAssert.Contains(outcome,"stopped while answering.");
			StringAssert.Contains(outcome,"requests=1;");
			outcome=AssertSameBothWays("too large, and it says so",TestOperations.GetItem,() => new[] { new ScriptedAnswer(200,ITEM) { LengthDeclared=ApiTransport.MaxAnswerBytes+1 } });
			StringAssert.Contains(outcome,"stopped while answering.");
			outcome=AssertSameBothWays("too large, without saying so",TestOperations.GetItem,() => new[] { new ScriptedAnswer(200,ITEM) { End=BodyEnd.Endless } });
			StringAssert.Contains(outcome,"stopped while answering.");
		}

		[TestMethod]
		public void TheTimeLimit_IsTheSame_BothWays_ForTheAnswerAndInItsMiddle() {
			TimeSpan timeSpan=TimeSpan.FromMilliseconds(200);
			string outcome=AssertSameBothWays("no answer",TestOperations.GetItem,() => new[] { ScriptedAnswer.Hang() },x => x.Timeout=timeSpan);
			StringAssert.Contains(outcome,"did not answer within 0 seconds.");//in the log
			StringAssert.StartsWith(outcome,"ApiUnavailableException "+TEXT_NOT_AVAILABLE+" ");
			StringAssert.Contains(outcome,"IsTimeUp=true");
			StringAssert.Contains(outcome,"requests=1;","The time is used up: not tried again.");
			StringAssert.Contains(outcome,"failing=True");
			outcome=AssertSameBothWays("it stalls",TestOperations.GetItem,() => new[] { new ScriptedAnswer(200,ITEM) { End=BodyEnd.Stalled } },x => x.Timeout=timeSpan);
			StringAssert.Contains(outcome,"stopped while answering.");
		}

		///<summary>.NET's own handler as the program has it, and no server behind it. noRoute: the connection never comes about, as to a computer that is switched off; handshake: it is made, and nobody says a word on it;
		///cut: it is made and closed at once; name: no such name; answer: cut while the answer comes.</summary>
		private static ApiTransport MakeTransport(string how,List<string> listLog,Action actionTried) {
			SocketsHttpHandler socketsHttpHandler=new SocketsHttpHandler { UseProxy=false,ConnectTimeout=TimeSpan.FromMilliseconds(300),ConnectCallback=async (context,cancellationToken) => {
				actionTried();
				if(how=="name") {
					throw new SocketException((int)SocketError.HostNotFound);
				}
				if(how=="noRoute") {
					await Task.Delay(Timeout.Infinite,cancellationToken);
				}
				using TcpListener tcpListener=new TcpListener(IPAddress.Loopback,0);
				tcpListener.Start();
				Socket socket=new Socket(SocketType.Stream,ProtocolType.Tcp);
				await socket.ConnectAsync(tcpListener.LocalEndpoint,cancellationToken);
				Socket socketServer=await tcpListener.AcceptSocketAsync(cancellationToken);
				if(how=="cut") {
					socketServer.Dispose();
				}
				else if(how=="answer") {
					byte[] arrayBuffer=new byte[4096];
					_=Task.Run(async () => {
						await socketServer.ReceiveAsync(arrayBuffer);
						await socketServer.SendAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 500\r\n\r\n{\"ItemNum\":"));
						await Task.Delay(100);
						socketServer.Dispose();
					},CancellationToken.None);
				}
				return new NetworkStream(socket,ownsSocket:true);
			} };
			Uri uri=new Uri((how=="answer" ? "http" : "https")+"://api.example.com:8443/api/v1/");
			ApiAddress apiAddress=ApiAddress.Parse("api.example.com:8443");
			return new ApiTransport(apiAddress,new HttpClient(new PlainHandler(socketsHttpHandler,how=="answer")) { BaseAddress=how=="answer" ? uri : apiAddress.BaseUri },null,listLog.Add);
		}

		///<summary>The server of the cut answer speaks without TLS.</summary>
		private sealed class PlainHandler:DelegatingHandler {
			private readonly bool _isPlain;

			public PlainHandler(HttpMessageHandler httpMessageHandler,bool isPlain):base(httpMessageHandler) {
				_isPlain=isPlain;
			}

			private HttpRequestMessage Change(HttpRequestMessage httpRequestMessage) {
				if(_isPlain) {
					httpRequestMessage.RequestUri=new UriBuilder(httpRequestMessage.RequestUri!) { Scheme="http" }.Uri;
				}
				return httpRequestMessage;
			}

			protected override HttpResponseMessage Send(HttpRequestMessage request,CancellationToken cancellationToken) {
				return base.Send(Change(request),cancellationToken);
			}

			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken) {
				return base.SendAsync(Change(request),cancellationToken);
			}
		}

		private static TException Refused<TException>(ApiTransport apiTransport,ApiCall apiCall,bool isAsync) where TException:Exception {
			return Assert.ThrowsExactly<TException>(() => {
				if(isAsync) {
					apiTransport.SendAsync<TestItem>(apiCall).GetAwaiter().GetResult();
				}
				else {
					apiTransport.Send<TestItem>(apiCall);
				}
			});
		}

		///<summary>However a request ends without an answer, it is "not available right now" and nothing else. A connection that is not made in time comes from .NET as a cancelled task.
		///mayHaveReached: a save of it is in doubt, and not one that never went out.</summary>
		[TestMethod]
		[DataRow("noRoute",1,false,"no connection was made in time.")]
		[DataRow("handshake",1,false,"no connection was made in time.")]
		[DataRow("cut",2,false,"")]
		[DataRow("name",1,false,"dns")]
		[DataRow("answer",1,true,"stopped while answering.")]
		public void NoAnswer_IsTheApiNotAvailable_WhateverTheNetworkSays(string how,int countTriesExpected,bool mayHaveReached,string reason) {
			foreach(bool isAsync in new[] { false,true }) {
				int countTries=0;
				List<string> listLog=new List<string>();
				using ApiTransport apiTransport=MakeTransport(how,listLog,() => Interlocked.Increment(ref countTries));
				ApiUnavailableException ex=Refused<ApiUnavailableException>(apiTransport,new ApiCall(TestOperations.GetItem) { PathValues=_dictPath,AccessToken="synthetic" },isAsync);
				Assert.AreEqual(TEXT_NOT_AVAILABLE,ex.Message,how);
				Assert.AreEqual(mayHaveReached,ex.MayHaveReachedApi,how);
				Assert.AreEqual(countTriesExpected,countTries,how+": not once more at once where that would wait as long again.");
				StringAssert.Contains(string.Join("\n",listLog),reason,how);
			}
		}

		///<summary>The person's own Cancel stays one, also while the connection is being made, and the log-off's shorter limit is a time that is up.</summary>
		[TestMethod]
		public void WhileNoConnectionIsMade_ACancelStaysACancel_AndTheCallsOwnLimitATimeThatIsUp() {
			foreach(bool isAsync in new[] { false,true }) {
				using ApiTransport apiTransport=MakeTransport("noRoute",new List<string>(),() => { });
				using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource(100);
				OperationCanceledException operationCanceledException=Refused<OperationCanceledException>(apiTransport,
					new ApiCall(TestOperations.GetItem) { PathValues=_dictPath,AccessToken="synthetic",CancellationToken=cancellationTokenSource.Token },isAsync);
				Assert.AreEqual(cancellationTokenSource.Token,operationCanceledException.CancellationToken);
				Assert.IsTrue(Refused<ApiUnavailableException>(apiTransport,new ApiCall(TestOperations.GetItem) { PathValues=_dictPath,AccessToken="synthetic",Timeout=TimeSpan.FromMilliseconds(100) },isAsync).IsTimeUp);
			}
		}

		[TestMethod]
		public void Cancelling_IsTheSame_BothWays_WheneverItComes() {
			foreach((string what,Func<ScriptedAnswer> funcAnswer,int cancelAfterMs) in new (string,Func<ScriptedAnswer>,int)[] {
				("before it is sent",() => new ScriptedAnswer(200,ITEM),0),
				("while no answer comes",ScriptedAnswer.Hang,100),
				("in the middle of the answer",() => new ScriptedAnswer(200,ITEM) { End=BodyEnd.Stalled },100),
			}) {
				CancellationTokenSource? cancellationTokenSource=null;
				try {
					Stopwatch stopwatch=Stopwatch.StartNew();
					string outcome=AssertSameBothWays(what,TestOperations.GetItem,() => new[] { funcAnswer() },apiCall => {
						cancellationTokenSource?.Dispose();
						cancellationTokenSource=new CancellationTokenSource();
						apiCall.CancellationToken=cancellationTokenSource.Token;
						if(cancelAfterMs==0) {
							cancellationTokenSource.Cancel();
						}
						else {
							cancellationTokenSource.CancelAfter(cancelAfterMs);
						}
					});
					StringAssert.Contains(outcome,nameof(OperationCanceledException)+" getTestItem: cancelled by the caller. own=True",what);
					StringAssert.Contains(outcome,"failing=False",what+": nobody's failure.");
					Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(15),what+": the caller does not wait for the time limit: "+stopwatch.Elapsed);
				}
				finally {
					cancellationTokenSource?.Dispose();
				}
			}
		}

		///<summary>What the operation does not allow is refused before anything is sent.</summary>
		[TestMethod]
		public void AWrongCall_IsRefused_BothWays_BeforeAnythingIsSent() {
			foreach(ApiCall apiCall in new[] { new ApiCall(TestOperations.UpdateItem) { PathValues=_dictPath,AccessToken="at-1",Body=new TestItem() },
				new ApiCall(TestOperations.GetItem) { PathValues=_dictPath },
				new ApiCall(TestOperations.GetItem) { PathValues=_dictPath,AccessToken="at-1",FilePart=new ApiFilePart("File","image/png",new byte[1]) } })
			{
				ScriptedHandler scriptedHandler=new ScriptedHandler(new ScriptedAnswer(200,ITEM));
				using ApiTransport apiTransport=MakeTransport(scriptedHandler,new List<string>(),null);
				Exception? exceptionWaiting=Catch(() => apiTransport.Send<TestItem>(apiCall));
				Exception? exceptionAwaited=Catch(() => Await(() => apiTransport.SendAsync<TestItem>(apiCall)));
				Assert.IsTrue(exceptionWaiting is ArgumentException || exceptionWaiting is InvalidOperationException,""+exceptionWaiting);
				Assert.AreEqual(exceptionWaiting!.GetType()+exceptionWaiting.Message,exceptionAwaited?.GetType()+exceptionAwaited?.Message);
				Assert.AreEqual(0,scriptedHandler.ListRequests.Count);
			}
		}

		///<summary>Send stays on its caller's thread from beginning to end, and what it runs is done when it comes back: nothing waits for a task.</summary>
		[TestMethod]
		public void Send_NeverLeavesItsThread_AndNeverWaitsForATask() {
			ScriptedHandler scriptedHandler=new ScriptedHandler(ScriptedAnswer.Fail(),new ScriptedAnswer(200,ITEM));
			List<int> listThreadsOfLog=new List<int>();
			using ApiTransport apiTransport=MakeTransport(scriptedHandler,new List<string>(),null,_ => listThreadsOfLog.Add(Environment.CurrentManagedThreadId));
			apiTransport.Send<TestItem>(MakeCall(TestOperations.GetItem));
			CollectionAssert.AreEqual(new[] { Environment.CurrentManagedThreadId },scriptedHandler.ListThreads.Concat(listThreadsOfLog).Distinct().ToList());
			Assert.IsTrue(scriptedHandler.ListAsync.All(x => !x),"HttpClient.Send, not a task.");
			TaskCompletionSource<int> taskCompletionSource=new TaskCompletionSource<int>();
			MethodInfo methodInfo=typeof(ApiTransport).GetMethod("TakeCompleted",BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(typeof(int));
			Assert.ThrowsExactly<InvalidOperationException>(() => methodInfo.Invoke(null,BindingFlags.DoNotWrapExceptions,null,new object[] { new ValueTask<int>(taskCompletionSource.Task) },null),
				"Refused, not waited for.");
			string root=ApiAreaTests.FindRepoRoot();
			foreach(string file in new[] { "ApiTransport.cs","ApiSession.cs" }) {
				string source=File.ReadAllText(Path.Combine(root,"OpenPmsDentalBusiness","Api",file));
				Assert.IsFalse(source.Contains(".Result;") || source.Contains(".Wait()") || source.Contains("Task.Run("),file);
				Assert.AreEqual(file=="ApiTransport.cs" ? 1 : 0,source.Split(".GetResult()").Length-1,file+": only TakeCompleted takes a result, of what is done.");
				foreach(string line in source.Split('\n').Where(x => x.Contains("await ") && !x.TrimStart().StartsWith("//",StringComparison.Ordinal))) {
					Assert.IsTrue(line.Contains(".ConfigureAwait(false)") || line.Contains("LeaveCallersThread()") || line.TrimEnd().EndsWith("cancellationTokenSourceLinked.Token)",StringComparison.Ordinal),
						file+": "+line.Trim());
				}
			}
		}
		#endregion Both ways alike

		#region Against the stand-in, with TLS and a session
		[TestMethod]
		public void Session_SendsAndRefreshes_AsSendDoes() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			ApiResponse<TestItem> apiResponse=Await(() => apiSession.SendAsync<TestItem>(MakeCall(TestOperations.GetItem)));
			Assert.AreEqual("\"v1\"",apiResponse.ETag);
			Assert.AreEqual("Example item",apiResponse.Value!.Name);
			fakeApiServer.RejectCurrentAccessTokens();
			Await(() => apiSession.SendAsync<TestItem>(MakeCall(TestOperations.GetItem)));
			Assert.AreEqual(1,fakeApiServer.CountRefreshes,"A 401: refreshed and sent again.");
			fakeApiServer.IsNextCreateAnswerLost=true;
			Assert.IsTrue(Await(() => apiSession.SendAsync<TestItem>(MakeCall(TestOperations.CreateItem))).IsReplayed);
			Assert.AreEqual(1,fakeApiServer.CountItemsCreated,"The cut connection: sent again with its key.");
			fakeApiServer.EndAllSessions();
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => Await(() => apiSession.SendAsync<TestItem>(MakeCall(TestOperations.GetItem))));
			Assert.AreEqual(ApiSession.MessageEnded,apiException.Message);
			Assert.IsFalse(apiSession.IsOpen);
		}

		[TestMethod]
		public void ServerGone_OrNotTheOffices_SaysTheSame_BothWays() {
			using(FakeApiServer fakeApiServer=ApiTestKit.StartServer(ApiTestKit.Pki.ServerOtherCa)) {
				AssertSameUnavailable(fakeApiServer.Address,"is not issued by the office CA");
			}
			FakeApiServer fakeApiServerGone=ApiTestKit.StartServer();
			fakeApiServerGone.Dispose();
			AssertSameUnavailable(fakeApiServerGone.Address,TEXT_NOT_AVAILABLE);
			void AssertSameUnavailable(string address,string expected) {
				List<string> listMessages=new List<string>();
				foreach(bool isAsync in new[] { false,true }) {
					using ApiTransport apiTransport=ApiTestKit.CreateTransport(address,new List<string>());
					ApiCall apiCall=new ApiCall(ApiOperations.GetHealth);
					listMessages.Add(Assert.ThrowsExactly<ApiUnavailableException>(() => {
						if(isAsync) {
							Await(() => apiTransport.SendAsync<SystemHealth>(apiCall));
						}
						else {
							apiTransport.Send<SystemHealth>(apiCall);
						}
					}).Message);
				}
				StringAssert.Contains(listMessages[0],expected);
				Assert.AreEqual(listMessages[0],listMessages[1]);
			}
		}

		///<summary>Calls of both ways that find the token at its end: one refresh, for the refresh token works once; and meanwhile whoever only looks at the session does not wait.</summary>
		[TestMethod]
		public void Refresh_ManyAtOnce_OfBothWays_RefreshOnce_AndNobodyWhoLooksWaits() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>(),manualTimeProvider);
			ApiSession apiSession=OpenSession(apiTransport,manualTimeProvider);
			manualTimeProvider.Advance(TimeSpan.FromMinutes(14.5));
			fakeApiServer.RefreshDelayMs=1500;
			fakeApiServer.ClearRequests();
			List<Task> listTasks=Enumerable.Range(0,8).Select(i => i%2==0 ? apiSession.SendAsync<TestItem>(MakeCall(TestOperations.GetItem))
				: Task.Factory.StartNew(() => apiSession.Send<TestItem>(MakeCall(TestOperations.GetItem)),TaskCreationOptions.LongRunning)).Cast<Task>().ToList();
			WaitUntil(() => fakeApiServer.GetRequests().Count>0,"the refresh");
			Assert.IsTrue(apiSession.IsOpen);
			Assert.AreEqual(ApiSessionEnd.None,apiSession.EndReason);
			Assert.IsFalse(listTasks.Any(x => x.IsCompleted),"The refresh is still under way: looking did not wait for it.");
			Await(() => Task.WhenAll(listTasks));
			Assert.AreEqual(1,fakeApiServer.CountRefreshes);
			Assert.AreEqual(9,fakeApiServer.GetRequests().Count);
		}

		///<summary>Another patient, while the token is being renewed: the call is given up and not sent, and the new tokens are kept.</summary>
		[TestMethod]
		public void Cancelling_DuringTheRefresh_NeverLosesTheSession() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>(),manualTimeProvider);
			ApiSession apiSession=OpenSession(apiTransport,manualTimeProvider);
			manualTimeProvider.Advance(TimeSpan.FromMinutes(14.5));
			fakeApiServer.RefreshDelayMs=1500;
			fakeApiServer.ClearRequests();
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			ApiCall apiCallRefreshing=MakeCall(TestOperations.GetItem);
			apiCallRefreshing.CancellationToken=cancellationTokenSource.Token;
			Task<ApiResponse<TestItem>> taskRefreshing=apiSession.SendAsync<TestItem>(apiCallRefreshing);
			WaitUntil(() => fakeApiServer.GetRequests().Count>0,"the refresh");
			ApiCall apiCallWaiting=MakeCall(TestOperations.GetItem);
			apiCallWaiting.CancellationToken=cancellationTokenSource.Token;
			Task<ApiResponse<TestItem>> taskWaiting=apiSession.SendAsync<TestItem>(apiCallWaiting);
			cancellationTokenSource.Cancel();
			Assert.ThrowsExactly<OperationCanceledException>(() => Await(() => taskWaiting));
			Assert.IsFalse(taskRefreshing.IsCompleted,"Who waits for others' refresh gives up at once.");
			Assert.ThrowsExactly<OperationCanceledException>(() => Await(() => taskRefreshing));
			Assert.AreEqual(1,fakeApiServer.GetRequests().Count,"Neither call was sent.");
			Await(() => apiSession.SendAsync<TestItem>(MakeCall(TestOperations.GetItem)));
			Assert.AreEqual(1,fakeApiServer.CountRefreshes,"The refresh was kept.");
			Assert.IsTrue(apiSession.IsOpen);
		}

		[TestMethod]
		public void SignOut_WaitsForTheRefreshUnderWay_AndEndsTheSessionItMade() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>(),manualTimeProvider);
			ApiSession apiSession=OpenSession(apiTransport,manualTimeProvider);
			manualTimeProvider.Advance(TimeSpan.FromMinutes(14.5));
			fakeApiServer.RefreshDelayMs=500;
			fakeApiServer.ClearRequests();
			Task<ApiResponse<TestItem>> task=apiSession.SendAsync<TestItem>(MakeCall(TestOperations.GetItem));
			WaitUntil(() => fakeApiServer.GetRequests().Count>0,"the refresh");
			Assert.IsTrue(apiSession.SignOut());
			Assert.AreEqual(1,fakeApiServer.CountRefreshes);
			Assert.AreEqual(1,fakeApiServer.CountSignOuts);
			Assert.IsFalse(apiSession.IsOpen);
			Catch(() => Await(() => task));//sent before the sign-out or refused after it
			Assert.AreEqual(ApiSessionEnd.Early,apiSession.EndReason);
			Assert.IsFalse(apiSession.IsOpen,"A call that ends later does not open it again.");
		}
		#endregion Against the stand-in, with TLS and a session

		#region The window
		///<summary>While the answer is held back the window's thread does what comes: 20 messages, one after the other, each answered before the next. Nothing of the call ran on it, and the
		///code after the await is back on it.</summary>
		[TestMethod]
		public void AWindowThatAwaits_GoesOnAnswering_WhileTheAnswerIsHeldBack() {
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			ScriptedHandler scriptedHandler=new ScriptedHandler(new ScriptedAnswer(200,ITEM) { HeldBack=manualResetEventSlim });
			List<int> listThreads=new List<int>();
			using ApiTransport apiTransport=MakeTransport(scriptedHandler,new List<string>(),null);
			RunInWindow(async form => {
				int threadWindow=Environment.CurrentManagedThreadId;
				int countAnswered=0;
				Task<ApiResponse<TestItem>> task=apiTransport.SendAsync<TestItem>(MakeCall(TestOperations.GetItem));
				Task taskMouse=Task.Run(() => {
					for(int i=0;i<20;i++) {
						form.Invoke(() => countAnswered++);
					}
					manualResetEventSlim.Set();
				});
				ApiResponse<TestItem> apiResponse=await task;
				Assert.AreEqual(20,countAnswered);
				Assert.AreEqual("Example item",apiResponse.Value!.Name);
				Assert.AreEqual(threadWindow,Environment.CurrentManagedThreadId);
				Assert.IsFalse(scriptedHandler.ListThreads.Contains(threadWindow));
				await taskMouse;
			});
		}

		///<summary>Opt-in (OPMS_PERF=1, OPMS_PERF_OUT), on a quiet computer: an answer held back 2 seconds by the stand-in, over TLS; the window answers within 50 ms all the while
		///(api-reads.md, 1.1). And what one awaited call costs beside one that waits.</summary>
		[TestMethod]
		public void MeasureTheWindow_AndOneAwaitedCall() {
			string folder=Environment.GetEnvironmentVariable("OPMS_PERF_OUT")??"";
			if(Environment.GetEnvironmentVariable("OPMS_PERF")!="1" || folder=="") {
				Assert.Inconclusive("Measurements are opt-in: set OPMS_PERF=1 and OPMS_PERF_OUT to a folder for the results.");
			}
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=OpenSession(apiTransport,TimeProvider.System);
			List<double> listMs=new List<double>();
			RunInWindow(async form => {
				await apiTransport.SendAsync<SystemHealth>(new ApiCall(ApiOperations.GetHealth));//compiled
				form.Invoke(() => { });
				fakeApiServer.CreateDelayMs=2000;
				Task<ApiResponse<AuthSessionIssued>> task=apiTransport.SendAsync<AuthSessionIssued>(new ApiCall(ApiOperations.CreateAuthSession) {
					Body=new CreateAuthSessionRequest { Method="Client",UserNum=7,AuthMethod="Password" } });
				Task taskMouse=Task.Run(async () => {
					while(!task.IsCompleted) {
						long ticks=Stopwatch.GetTimestamp();
						form.Invoke(() => { });
						listMs.Add(Stopwatch.GetElapsedTime(ticks).TotalMilliseconds);
						await Task.Delay(10);
					}
				});
				await task;
				await taskMouse;
			});
			StringBuilder stringBuilder=new StringBuilder("what\tms\r\n");
			Add("the window's longest time without an answer, "+listMs.Count+" messages in 2 seconds",listMs.Max());
			for(int pass=0;pass<3;pass++) {//the first pass compiles
				double msWaiting=Measure(() => apiSession.Send<TestItem>(MakeCall(TestOperations.GetItem)));
				double msAwaited=Measure(() => Await(() => apiSession.SendAsync<TestItem>(MakeCall(TestOperations.GetItem))));
				if(pass>0) {
					Add("one read, Send",msWaiting);
					Add("one read, SendAsync",msAwaited);
				}
			}
			Directory.CreateDirectory(folder);
			File.WriteAllText(Path.Combine(folder,"api-window.tsv"),stringBuilder.ToString());
			Assert.IsTrue(listMs.Count>50);
			Assert.IsTrue(listMs.Max()<=50,"The window stood still for "+listMs.Max()+" ms.");
			void Add(string what,double ms) {
				stringBuilder.Append(what+"\t"+Math.Round(ms,3).ToString(CultureInfo.InvariantCulture)+"\r\n");
			}
			double Measure(Action action) {
				Stopwatch stopwatch=Stopwatch.StartNew();
				for(int i=0;i<200;i++) {
					action();
				}
				return stopwatch.Elapsed.TotalMilliseconds/200;
			}
		}

		internal static void RunInWindow(Func<Form,Task> func) {
			Exception? exceptionThrown=null;
			Thread thread=new Thread(() => {
				using Form form=new Form();
				_=form.Handle;
				form.BeginInvoke(async () => {
					try {
						await func(form);
					}
					catch(Exception ex) {
						exceptionThrown=ex;
					}
					Application.ExitThread();
				});
				Application.Run();
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Start();
			if(!thread.Join(TimeSpan.FromSeconds(60))) {
				//A message box that nobody closes, for the most part
				Task<string> taskOpen=Task.Run(() => string.Join(" | ",Application.OpenForms.Cast<Form>().ToList().Select(x => x.GetType().Name+": "+string.Join(" ",x.Controls.Cast<Control>().Select(y => y.Text)))));
				Assert.Fail("The window did not come to its end. Open: "+(taskOpen.Wait(TimeSpan.FromSeconds(5)) ? taskOpen.Result : "not known"));
			}
			if(exceptionThrown!=null) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(exceptionThrown);
			}
		}
		#endregion The window

		#region Helpers
		private static ApiSession OpenSession(ApiTransport apiTransport,TimeProvider timeProvider) {
			return ApiSession.Open(apiTransport,timeProvider,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
		}

		private static void WaitUntil(Func<bool> funcIs,string what) {
			Assert.IsTrue(SpinWait.SpinUntil(funcIs,TimeSpan.FromSeconds(20)),"Not within 20 seconds: "+what);
		}

		///<summary>Runs an awaited call from a test, which has no window to keep alive: on the pool, for an earlier test's window may have left this thread a context.</summary>
		private static T Await<T>(Func<Task<T>> func) {
			return Task.Run(func).GetAwaiter().GetResult();
		}

		private static void Await(Func<Task> func) {
			Task.Run(func).GetAwaiter().GetResult();
		}

		private static Exception? Catch(Action action) {
			try {
				action();
				return null;
			}
			catch(Exception ex) {
				return ex;
			}
		}

		private static ScriptedAnswer MakeProblem(int status,string code,string more="") {
			return new ScriptedAnswer(status,"{\"type\":\"https://api.example.com/problems/"+code+"\",\"title\":\"The title.\",\"status\":"+status+",\"code\":\""+code+"\",\"instance\":\"req-"+status
				+"\",\"detail\":\"Synthetic detail.\""+more+"}") { MediaType=PROBLEM };
		}

		private static ApiTransport MakeTransport(ScriptedHandler scriptedHandler,List<string> listLog,ApiFailFast? apiFailFast,Action<string>? actionLog=null) {
			return new ApiTransport(ApiAddress.Parse("127.0.0.1:1"),new HttpClient(scriptedHandler) { Timeout=System.Threading.Timeout.InfiniteTimeSpan },null,actionLog??listLog.Add,true,null,apiFailFast);
		}

		private static ApiCall MakeCall(ApiOperation apiOperation) {
			ApiCall apiCall=new ApiCall(apiOperation) { AccessToken="at-1" };
			if(apiOperation.Method!="POST") {
				apiCall.PathValues=_dictPath;
			}
			if(apiOperation.TypeRequest!=null) {
				apiCall.Body=new TestItem { ItemNum=5,Name="Example" };
			}
			if(apiOperation.RequiresIfMatch) {
				apiCall.IfMatch="\"v1\"";
			}
			return apiCall;
		}

		///<summary>The call with Send and with SendAsync, each with a script of its own; returns what both came to, as text.</summary>
		private static string AssertSameBothWays(string what,ApiOperation apiOperation,Func<ScriptedAnswer[]> funcAnswers,Action<ApiCall>? actionCall=null) {
			string[] arrayOutcomes=new[] { false,true }.Select(isAsync => {
				List<string> listLog=new List<string>();
				ApiFailFast apiFailFast=new ApiFailFast(TimeProvider.System);
				ScriptedHandler scriptedHandler=new ScriptedHandler(funcAnswers());
				using ApiTransport apiTransport=MakeTransport(scriptedHandler,listLog,apiFailFast);
				ApiCall apiCall=MakeCall(apiOperation);
				actionCall?.Invoke(apiCall);
				string outcome;
				try {
					ApiResponse<TestItem> apiResponse=isAsync ? Await(() => apiTransport.SendAsync<TestItem>(apiCall)) : apiTransport.Send<TestItem>(apiCall);
					outcome="status="+apiResponse.Status+" "+apiResponse.Value!.ItemNum+" "+apiResponse.Value.Name+" etag="+apiResponse.ETag+" replayed="+apiResponse.IsReplayed
						+" signals="+string.Join(",",apiResponse.ListSignalNums);
					Assert.AreEqual(scriptedHandler.ListRequests.Last().key,apiResponse.IdempotencyKey);
				}
				catch(OperationCanceledException ex) {
					outcome=ex.GetType().Name+" "+ex.Message+" own="+(ex.CancellationToken==apiCall.CancellationToken);
				}
				catch(ApiException ex) {
					outcome=Describe(ex);
				}
				Assert.IsTrue(scriptedHandler.ListAsync.All(x => x==isAsync),what);
				return outcome+"\nrequests="+scriptedHandler.ListRequests.Count+"; "+string.Join(" | ",scriptedHandler.ListRequests.Select(x => x.text))
					+" keys="+scriptedHandler.ListRequests.Select(x => x.key).Distinct().Count()+" failing="+apiFailFast.IsFailing()+"\nlog: "+string.Join(" | ",listLog);
			}).ToArray();
			Assert.AreEqual(arrayOutcomes[0],arrayOutcomes[1],what);
			return arrayOutcomes[0];
		}

		///<summary>A read that the time limit ends is ended by disposing the answer or by the token, whichever comes first; no code tells the two apart.</summary>
		private static string NameInner(Exception? exception) {
			return exception is ObjectDisposedException || exception is OperationCanceledException ? "ended" : exception?.GetType().Name??"";
		}

		///<summary>All that an ApiException says: every public property of its own type and the types it comes from, below Exception.</summary>
		private static string Describe(ApiException apiException) {
			return apiException.GetType().Name+" "+apiException.Message+" inner="+NameInner(apiException.InnerException)+" earlierTryLost="+apiException.IsEarlierTryLost+" "
				+string.Join(" ",apiException.GetType().GetProperties().Where(x => typeof(ApiException).IsAssignableFrom(x.DeclaringType)).OrderBy(x => x.Name,StringComparer.Ordinal)
					.Select(x => x.Name+"="+System.Text.Json.JsonSerializer.Serialize(x.GetValue(apiException))));
		}

		private enum BodyEnd {
			Whole,
			///<summary>The connection breaks after the body's first half.</summary>
			Broken,
			///<summary>After the first half nothing comes any more.</summary>
			Stalled,
			///<summary>More and more comes.</summary>
			Endless,
		}

		///<summary>What the server does with one request.</summary>
		private sealed class ScriptedAnswer {
			public int Status { get; }
			public byte[] Body { get; }
			public string MediaType { get; set; }="application/json";
			public string ETag { get; set; }="";
			public Dictionary<string,string> Headers { get; }=new Dictionary<string,string>();
			public BodyEnd End { get; set; }
			public long? LengthDeclared { get; set; }
			public SocketError? Failure { get; private set; }
			///<summary>The answer comes once this is set.</summary>
			public ManualResetEventSlim? HeldBack { get; set; }

			public ScriptedAnswer(int status,string body) {
				Status=status;
				Body=Encoding.UTF8.GetBytes(body);
			}

			public static ScriptedAnswer Fail(SocketError socketError=SocketError.ConnectionReset) {
				return new ScriptedAnswer(0,"") { Failure=socketError };
			}

			public static ScriptedAnswer Hang() {
				return new ScriptedAnswer(200,ITEM) { HeldBack=new ManualResetEventSlim() };
			}
		}

		///<summary>Stands in for the network: answers each request with the next of its script, whichever way it was sent.</summary>
		private sealed class ScriptedHandler:HttpMessageHandler {
			private readonly Queue<ScriptedAnswer> _queueAnswers;
			public List<(string text,string key)> ListRequests { get; }=new List<(string,string)>();
			public List<int> ListThreads { get; }=new List<int>();
			public List<bool> ListAsync { get; }=new List<bool>();

			public ScriptedHandler(params ScriptedAnswer[] arrayAnswers) {
				_queueAnswers=new Queue<ScriptedAnswer>(arrayAnswers);
			}

			protected override HttpResponseMessage Send(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				cancellationToken.ThrowIfCancellationRequested();//as SocketsHttpHandler does
				ScriptedAnswer scriptedAnswer=Take(httpRequestMessage,false);
				scriptedAnswer.HeldBack?.Wait(cancellationToken);
				return Make(scriptedAnswer);
			}

			protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				cancellationToken.ThrowIfCancellationRequested();//as SocketsHttpHandler does
				ScriptedAnswer scriptedAnswer=Take(httpRequestMessage,true);
				while(scriptedAnswer.HeldBack!=null && !scriptedAnswer.HeldBack.IsSet) {
					await Task.Delay(5,cancellationToken);
				}
				return Make(scriptedAnswer);
			}

			private ScriptedAnswer Take(HttpRequestMessage httpRequestMessage,bool isAsync) {
				string key=httpRequestMessage.Headers.TryGetValues("Idempotency-Key",out IEnumerable<string>? enumerableKeys) ? enumerableKeys.Single() : "";
				string text=httpRequestMessage.Method+" "+httpRequestMessage.RequestUri+" "+httpRequestMessage.Version+" "
					+string.Join(";",httpRequestMessage.Headers.Where(x => x.Key!="Idempotency-Key").Select(x => x.Key+"="+string.Join(",",x.Value)));
				using(MemoryStream memoryStream=new MemoryStream()) {
					httpRequestMessage.Content?.CopyTo(memoryStream,null,CancellationToken.None);
					text+=" "+Encoding.UTF8.GetString(memoryStream.ToArray());
				}
				ListRequests.Add((text,key));
				ListThreads.Add(Environment.CurrentManagedThreadId);
				ListAsync.Add(isAsync);
				return _queueAnswers.Dequeue();
			}

			private static HttpResponseMessage Make(ScriptedAnswer scriptedAnswer) {
				if(scriptedAnswer.Failure!=null) {
					throw new HttpRequestException("The connection failed.",new SocketException((int)scriptedAnswer.Failure.Value));
				}
				HttpResponseMessage httpResponseMessage=new HttpResponseMessage((HttpStatusCode)scriptedAnswer.Status);
				httpResponseMessage.Content=new StreamContent(new ScriptedStream(scriptedAnswer.Body,scriptedAnswer.End));
				httpResponseMessage.Content.Headers.ContentLength=scriptedAnswer.LengthDeclared;
				httpResponseMessage.Content.Headers.TryAddWithoutValidation("Content-Type",scriptedAnswer.MediaType);
				if(scriptedAnswer.ETag!="") {
					httpResponseMessage.Headers.TryAddWithoutValidation("ETag",scriptedAnswer.ETag);
				}
				foreach(KeyValuePair<string,string> keyValuePair in scriptedAnswer.Headers) {
					httpResponseMessage.Headers.TryAddWithoutValidation(keyValuePair.Key,keyValuePair.Value);
				}
				return httpResponseMessage;
			}
		}

		///<summary>A body as it comes from a network, to its end or not; a read that waits ends when the stream is disposed, as a socket's does.</summary>
		private sealed class ScriptedStream:Stream {
			private readonly byte[] _arrayBytes;
			private readonly BodyEnd _bodyEnd;
			private readonly CancellationTokenSource _cancellationTokenSourceDisposed=new CancellationTokenSource();
			private int _position;

			public ScriptedStream(byte[] arrayBytes,BodyEnd bodyEnd) {
				_arrayBytes=arrayBytes;
				_bodyEnd=bodyEnd;
			}

			public override int Read(byte[] arrayBuffer,int offset,int count) {
				int countTaken=TakeNext(arrayBuffer.AsSpan(offset,count));
				if(countTaken<0) {
					_cancellationTokenSourceDisposed.Token.WaitHandle.WaitOne();
					throw new ObjectDisposedException(nameof(ScriptedStream));
				}
				return countTaken;
			}

			public override async ValueTask<int> ReadAsync(Memory<byte> memory,CancellationToken cancellationToken=default) {
				await Task.Yield();
				int countTaken=TakeNext(memory.Span);
				if(countTaken<0) {
					await Task.Delay(System.Threading.Timeout.Infinite,cancellationToken);
				}
				return countTaken;
			}

			///<summary>-1: nothing comes any more.</summary>
			private int TakeNext(Span<byte> span) {
				if(_bodyEnd==BodyEnd.Endless) {
					span.Fill((byte)' ');
					return span.Length;
				}
				int length=_bodyEnd==BodyEnd.Whole ? _arrayBytes.Length : _arrayBytes.Length/2;
				int count=Math.Min(span.Length,length-_position);
				if(count==0 && _bodyEnd==BodyEnd.Broken) {
					throw new IOException("The connection broke.");
				}
				if(count==0 && _bodyEnd==BodyEnd.Stalled) {
					return -1;
				}
				_arrayBytes.AsSpan(_position,count).CopyTo(span);
				_position+=count;
				return count;
			}

			protected override void Dispose(bool isDisposing) {
				_cancellationTokenSourceDisposed.Cancel();
				base.Dispose(isDisposing);
			}

			public override bool CanRead => true;
			public override bool CanSeek => false;
			public override bool CanWrite => false;
			public override long Length => throw new NotSupportedException();
			public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
			public override void Flush() { }
			public override long Seek(long offset,SeekOrigin seekOrigin) => throw new NotSupportedException();
			public override void SetLength(long value) => throw new NotSupportedException();
			public override void Write(byte[] arrayBuffer,int offset,int count) => throw new NotSupportedException();
		}
		#endregion Helpers
	}
}
