// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the event stream's parser and the stream against the fake API: events in order
// and coalesced, the resume after a drop with Last-Event-ID, a reset read again, closed while the user is idle and reopened, a new pattern asked
// for, a refusal, the session ended, a silent connection, a malformed event, and the stop. Synthetic data only.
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
	public class ApiEventsTests {
		private const long UserNum=7;
		private static readonly TimeSpan _timeSpanWait=TimeSpan.FromSeconds(10);

		private sealed class Harness:IDisposable {
			public readonly FakeApiServer Server;
			public readonly ApiTransport Transport;
			public readonly ApiSession Session;
			public readonly List<string> ListLog=new List<string>();
			public readonly ApiEventStreamOptions Options=new ApiEventStreamOptions {
				ReadTimeout=TimeSpan.FromSeconds(5),
				ListBackoff=new[] { TimeSpan.FromMilliseconds(20) },
				IdleCheck=TimeSpan.FromMilliseconds(20),
			};
			private readonly List<ApiEventStream> _listStreams=new List<ApiEventStream>();

			public Harness() {
				Server=ApiTestKit.StartServer();
				Server.Events=new FakeEventsApi();
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			}

			public FakeEventsApi Events {
				get {
					return Server.Events!;
				}
			}

			public ApiEventStream CreateStream() {
				ApiEventStream apiEventStream=new ApiEventStream(Session.OpenEventStreamAsync,TimeProvider.System,Log,Options);
				_listStreams.Add(apiEventStream);
				return apiEventStream;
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

			public void Dispose() {
				foreach(ApiEventStream apiEventStream in _listStreams) {
					apiEventStream.Dispose();
				}
				Transport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>What a subscriber got: each batch's EventNums, and how many times it read again.</summary>
		private sealed class Received {
			private readonly object _lock=new object();
			private readonly List<List<long>> _listBatches=new List<List<long>>();
			private int _countRereads;

			public void Add(IReadOnlyList<ApiEvent> listEvents) {
				lock(_lock) {
					_listBatches.Add(listEvents.Select(x => x.EventNum).ToList());
				}
			}

			public void Reread() {
				lock(_lock) {
					_countRereads++;
				}
			}

			public List<long> GetEventNums() {
				lock(_lock) {
					return _listBatches.SelectMany(x => x).ToList();
				}
			}

			public int CountRereads {
				get {
					lock(_lock) {
						return _countRereads;
					}
				}
			}
		}

		private static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.UtcNow+_timeSpanWait;
			while(!func()) {
				if(DateTime.UtcNow>dateTimeEnd) {
					Assert.Fail("Timed out waiting: "+what);
				}
				Thread.Sleep(10);
			}
		}

		private static List<ApiEvent> ReadAll(params string[] arrayLines) {
			ApiEventParser apiEventParser=new ApiEventParser();
			List<ApiEvent> listEvents=new List<ApiEvent>();
			foreach(string line in arrayLines) {
				ApiEvent? apiEvent=apiEventParser.ReadLine(line,out bool isReset);
				Assert.IsFalse(isReset);
				if(apiEvent!=null) {
					listEvents.Add(apiEvent);
				}
			}
			return listEvents;
		}

		private const string Data41="{\"EventNum\":41,\"Type\":\"clearinghouse.delivery.updated\",\"Resource\":\"/clearinghouse/deliveries/9\",\"Key\":9,"
			+"\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}";

		[TestMethod]
		public void Parser_ReadsAnEventAndSkipsComments() {
			List<ApiEvent> listEvents=ReadAll(": keepalive","","id: 41","event: clearinghouse.delivery.updated","data: "+Data41,"");
			Assert.AreEqual(1,listEvents.Count);
			Assert.AreEqual(41L,listEvents[0].EventNum);
			Assert.AreEqual("clearinghouse.delivery.updated",listEvents[0].Type);
			Assert.AreEqual("/clearinghouse/deliveries/9",listEvents[0].Resource);
			Assert.AreEqual(9L,listEvents[0].Key);
			Assert.IsNull(listEvents[0].PatNum);
			//Data in two lines is joined with a line feed (JSON allows it).
			List<ApiEvent> listTwoLines=ReadAll("id: 41","event: clearinghouse.delivery.updated","data: {\"EventNum\":41,",
				"data: \"Type\":\"clearinghouse.delivery.updated\",\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}","");
			Assert.AreEqual(41L,listTwoLines.Single().EventNum);
		}

		[TestMethod]
		public void Parser_ReadsAReset() {
			ApiEventParser apiEventParser=new ApiEventParser();
			Assert.IsNull(apiEventParser.ReadLine("event: reset",out bool isReset));
			Assert.IsFalse(isReset);
			apiEventParser.ReadLine("data: {}",out isReset);
			Assert.IsNull(apiEventParser.ReadLine("",out isReset));
			Assert.IsTrue(isReset);
		}

		[TestMethod]
		public void Parser_RefusesWhatIsNotAnEvent() {
			//An id that is not a number, data that is not a SystemEvent, an id or type that does not match, a line over the bound.
			Assert.ThrowsExactly<ApiEventStreamException>(() => ReadAll("id: x41","event: clearinghouse.delivery.updated","data: "+Data41,""));
			Assert.ThrowsExactly<ApiEventStreamException>(() => ReadAll("id: 41","event: clearinghouse.delivery.updated","data: {not json",""));
			Assert.ThrowsExactly<ApiEventStreamException>(() => ReadAll("id: 41","event: clearinghouse.delivery.updated","data: {\"EventNum\":41}",""));
			Assert.ThrowsExactly<ApiEventStreamException>(() => ReadAll("id: 42","event: clearinghouse.delivery.updated","data: "+Data41,""));
			Assert.ThrowsExactly<ApiEventStreamException>(() => ReadAll("id: 41","event: clearinghouse.payer.updated","data: "+Data41,""));
			Assert.ThrowsExactly<ApiEventStreamException>(() => ReadAll("data: "+new string('x',ApiEventParser.MaxLineChars+1)));
			//The message names the event by number and type only, never its data.
			ApiEventStreamException ex=Assert.ThrowsExactly<ApiEventStreamException>(() =>
				ReadAll("id: 41","event: clearinghouse.delivery.updated","data: {\"EventNum\":41,\"Type\":\"Synthetic Patient\"}",""));
			StringAssert.Contains(ex.Message,"41");
			Assert.IsFalse(ex.Message.Contains("Synthetic"));
		}

		[TestMethod]
		public void Patterns_MatchTypesAndFamilies() {
			Assert.IsTrue(ApiEventParser.IsPattern("clearinghouse.report.available"));
			Assert.IsTrue(ApiEventParser.IsPattern("workflow.alert.*"));
			Assert.IsFalse(ApiEventParser.IsPattern("*"));
			Assert.IsFalse(ApiEventParser.IsPattern("Clearinghouse,x"));
			Assert.IsTrue(ApiEventParser.IsMatch("clearinghouse.delivery.*","clearinghouse.delivery.updated"));
			Assert.IsFalse(ApiEventParser.IsMatch("clearinghouse.delivery.*","clearinghouse.deliveryx.updated"));
			Assert.IsTrue(ApiEventParser.IsMatch("clearinghouse.payer.updated","clearinghouse.payer.updated"));
			Assert.IsFalse(ApiEventParser.IsMatch("clearinghouse.payer.updated","clearinghouse.payer.updated2"));
		}

		[TestMethod]
		public void Backoff_IsTheDesignsSchedule() {
			ApiEventStream apiEventStream=new ApiEventStream((a,b,c,d,e) => throw new InvalidOperationException(),TimeProvider.System,x => { });
			List<int> listSeconds=Enumerable.Range(0,8).Select(x => (int)apiEventStream.GetBackoff(x).TotalSeconds).ToList();
			CollectionAssert.AreEqual(new[] { 1,2,5,10,30,60,60,60 },listSeconds);
			Assert.AreEqual(ApiEventStreamState.Off,apiEventStream.State);
		}

		[TestMethod]
		public void IsServed_NeedsTheOperation() {
			Assert.IsFalse(ApiEventStream.IsServed(null));
		}

		[TestMethod]
		public void Stream_DeliversInOrderAndAsksForEveryPattern() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received receivedDelivery=new Received();
			Received receivedPayer=new Received();
			apiEventStream.Subscribe("clearinghouse.delivery.*",receivedDelivery.Add);
			apiEventStream.Subscribe("clearinghouse.payer.updated",receivedPayer.Add);
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			WaitUntil(() => apiEventStream.IsConnected,"connected");
			FakeEventsApi.FakeEventConnection fakeEventConnection=harness.Events.GetConnections()[0];
			Assert.AreEqual("clearinghouse.delivery.*,clearinghouse.payer.updated",fakeEventConnection.Types);
			Assert.AreEqual("",fakeEventConnection.LastEventId);
			harness.Events.SendKeepalive();
			for(long eventNum=1;eventNum<=20;eventNum++) {
				harness.Events.Send(eventNum,"clearinghouse.delivery.updated","/clearinghouse/deliveries/"+eventNum,eventNum);
			}
			harness.Events.Send(21,"clearinghouse.payer.updated","/clearinghouse/payers/3",3);
			harness.Events.Send(22,"workflow.alert.created","/workflow/alerts/5",5);//asked for by nobody: no subscriber gets it
			WaitUntil(() => receivedDelivery.GetEventNums().Count==20 && receivedPayer.GetEventNums().Count==1,"the events");
			CollectionAssert.AreEqual(Enumerable.Range(1,20).Select(x => (long)x).ToList(),receivedDelivery.GetEventNums());
			CollectionAssert.AreEqual(new List<long> { 21 },receivedPayer.GetEventNums());
			WaitUntil(() => apiEventStream.EventNumLast==22,"the last event");
		}

		[TestMethod]
		public void Stream_ResumesAfterADropWithLastEventId() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received received=new Received();
			apiEventStream.Subscribe("clearinghouse.report.available",received.Add);
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			harness.Events.Send(7,"clearinghouse.report.available","/clearinghouse/reports/2",2);
			WaitUntil(() => received.GetEventNums().Count==1,"event 7");
			harness.Events.Drop();
			Assert.IsTrue(harness.Events.WaitForConnection(2,_timeSpanWait),"reconnected after the drop");
			Assert.AreEqual("7",harness.Events.GetConnections()[1].LastEventId);
			Assert.AreEqual("",harness.Events.GetConnections()[0].Background,"The first open follows the sign-in: it counts as activity.");
			Assert.AreEqual("true",harness.Events.GetConnections()[1].Background,"A reconnect without input never keeps the session active.");
			harness.Events.Send(8,"clearinghouse.report.available","/clearinghouse/reports/3",3);
			WaitUntil(() => received.GetEventNums().Count==2,"event 8");
			//The API closing the stream (its token expired) reconnects too, with the last id.
			harness.Events.Close();
			Assert.IsTrue(harness.Events.WaitForConnection(3,_timeSpanWait),"reconnected after the close");
			Assert.AreEqual("8",harness.Events.GetConnections()[2].LastEventId);
			Assert.AreEqual("true",harness.Events.GetConnections()[2].Background);
			StringAssert.Contains(harness.GetLog(),"Events: the connection dropped");
		}

		///<summary>Accounting: another computer's new name of an account is read at its event, only while the area is on.</summary>
		[TestMethod]
		public void AnAccountChangedElsewhere_IsReadAgain() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			int count=0;
			Assert.IsNull(OpenPmsDentalBusiness.Api.AccountingArea.AccountingEvents.SubscribeAccounts(apiEventStream,() => Interlocked.Increment(ref count)));
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Accounting;
			try {
				Assert.IsNotNull(OpenPmsDentalBusiness.Api.AccountingArea.AccountingEvents.SubscribeAccounts(apiEventStream,() => Interlocked.Increment(ref count)));
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=null;
			}
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			harness.Events.Send(40,"account.updated","/accounts/5",5);
			WaitUntil(() => Volatile.Read(ref count)==1,"the account");
			harness.Events.SendReset();
			WaitUntil(() => Volatile.Read(ref count)==2,"the reset");
			StringAssert.Contains(ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Main Modules","FormOpenDentalEvents.cs"),"AccountingEvents.SubscribeAccounts(apiEventStream,() => Accounts.RefreshCache())");
		}

		[TestMethod]
		public void Stream_ResetReadsAgain() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received received=new Received();
			Received receivedNoReread=new Received();
			apiEventStream.Subscribe("workflow.alert.*",received.Add,received.Reread);
			apiEventStream.Subscribe("clearinghouse.payer.updated",receivedNoReread.Add);
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			harness.Events.SendReset();
			WaitUntil(() => received.CountRereads==1,"the reset");
			harness.Events.Send(30,"workflow.alert.created","/workflow/alerts/5",5);
			WaitUntil(() => received.GetEventNums().Count==1,"the event after the reset");
			Assert.AreEqual(0,receivedNoReread.CountRereads);
			StringAssert.Contains(harness.GetLog(),"Events: reset");
		}

		///<summary>READS-G4: opened again without a number to go on from, because no event had come yet or the numbers began again: what happened in between is not sent, so everybody reads again.</summary>
		[TestMethod]
		public void Stream_OpenedAgainWithoutANumberReadsAgain() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received received=new Received();
			apiEventStream.Subscribe("workflow.alert.*",received.Add,received.Reread);
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			WaitUntil(() => apiEventStream.IsConnected,"connected");
			Assert.AreEqual(0,received.CountRereads);
			harness.Events.Drop();
			Assert.IsTrue(harness.Events.WaitForConnection(2,_timeSpanWait));
			WaitUntil(() => received.CountRereads==1,"read again");
			harness.Events.Send(500,"workflow.alert.created","/workflow/alerts/5",5);
			WaitUntil(() => received.GetEventNums().Count==1,"event 500");
			harness.Events.Drop();
			Assert.IsTrue(harness.Events.WaitForConnection(3,_timeSpanWait));
			Assert.AreEqual("500",harness.Events.GetConnections()[2].LastEventId);
			//The database was restored: the numbers begin again below 500, and the stream goes on from them.
			harness.Events.SendReset();
			WaitUntil(() => received.CountRereads==2,"the reset");
			harness.Events.Send(20,"workflow.alert.created","/workflow/alerts/5",5);
			WaitUntil(() => received.GetEventNums().Count==2,"event 20");
			harness.Events.Drop();
			Assert.IsTrue(harness.Events.WaitForConnection(4,_timeSpanWait));
			Assert.AreEqual("20",harness.Events.GetConnections()[3].LastEventId);
			Assert.AreEqual(2,received.CountRereads);
		}

		[TestMethod]
		public void Stream_CatchUpOnEveryConnect() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received received=new Received();
			apiEventStream.Subscribe("clearinghouse.report.available",received.Add,received.Reread,isRereadOnConnect:true);
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			WaitUntil(() => received.CountRereads==1,"the catch-up on connect");
			harness.Events.Drop();
			Assert.IsTrue(harness.Events.WaitForConnection(2,_timeSpanWait));
			WaitUntil(() => received.CountRereads==2,"the catch-up on reconnect");
		}

		[TestMethod]
		public void Stream_ClosesWhileIdleAndReopens() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received received=new Received();
			apiEventStream.Subscribe("workflow.alert.*",received.Add);
			bool isActive=true;
			apiEventStream.Start(() => Volatile.Read(ref isActive));
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			harness.Events.Send(3,"workflow.alert.created","/workflow/alerts/5",5);
			WaitUntil(() => received.GetEventNums().Count==1,"event 3");
			Volatile.Write(ref isActive,false);
			harness.Events.SendKeepalive();//the next line read sees the user idle
			WaitUntil(() => harness.Events.GetConnections()[0].IsClosedByClient,"closed while idle");
			WaitUntil(() => apiEventStream.Why==ApiEventStream.WhyInactive,"the state follows the closing");
			Assert.AreEqual(ApiEventStreamState.NotConnected,apiEventStream.State);
			Thread.Sleep(100);
			Assert.AreEqual(1,harness.Events.GetConnections().Count,"nothing opened while idle");
			Volatile.Write(ref isActive,true);
			Assert.IsTrue(harness.Events.WaitForConnection(2,_timeSpanWait),"reopened at the next input");
			Assert.AreEqual("3",harness.Events.GetConnections()[1].LastEventId);
			Assert.AreEqual("",harness.Events.GetConnections()[1].Background,"The reopen at the user's input counts as activity.");
		}

		[TestMethod]
		public void Stream_NewPatternReconnects() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received received=new Received();
			ApiEventSubscription apiEventSubscription=apiEventStream.Subscribe("workflow.alert.*",received.Add);
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			WaitUntil(() => apiEventStream.IsConnected,"connected");
			Received receivedHeld=new Received();
			using(apiEventStream.Subscribe("clearinghouse.delivery.*",receivedHeld.Add)) {
				Assert.IsTrue(harness.Events.WaitForConnection(2,_timeSpanWait),"reconnected for the new pattern");
				Assert.AreEqual("clearinghouse.delivery.*,workflow.alert.*",harness.Events.GetConnections()[1].Types);
				harness.Events.Send(4,"clearinghouse.delivery.updated","/clearinghouse/deliveries/1",1);
				WaitUntil(() => receivedHeld.GetEventNums().Count==1,"the held window's event");
			}
			//Unsubscribed: it gets nothing more; the open stream keeps its Types until it reconnects.
			harness.Events.Send(5,"clearinghouse.delivery.updated","/clearinghouse/deliveries/1",1);
			harness.Events.Send(6,"workflow.alert.created","/workflow/alerts/5",5);
			WaitUntil(() => received.GetEventNums().Count==1,"the alert");
			Assert.AreEqual(1,receivedHeld.GetEventNums().Count);
			Assert.AreEqual("workflow.alert.*",apiEventStream.GetTypes());
			apiEventSubscription.Dispose();
			Assert.AreEqual("",apiEventStream.GetTypes());
		}

		[TestMethod]
		public void Stream_RefusedOrNotServedRetries() {
			foreach(int status in new[] { 403,404,503 }) {
				using Harness harness=new Harness();
				harness.Events.RefuseStatus=status;
				if(status==404) {
					harness.Server.Events=null;//an API without the stream
				}
				ApiEventStream apiEventStream=harness.CreateStream();
				apiEventStream.Subscribe("workflow.alert.*",x => { });
				apiEventStream.Start(() => true);
				WaitUntil(() => apiEventStream.State==ApiEventStreamState.NotConnected && apiEventStream.Why!="","not connected: "+status);
				Assert.AreNotEqual("",apiEventStream.Why);
				WaitUntil(() => harness.Server.GetRequests().Count(x => x.PathAndQuery.StartsWith("/api/v1/events",StringComparison.Ordinal))>=2,
					"tried again: "+status);
			}
		}

		[TestMethod]
		public void Stream_NotAnsweringRetries() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			apiEventStream.Subscribe("workflow.alert.*",x => { });
			harness.Server.Dispose();//the API down
			apiEventStream.Start(() => true);
			WaitUntil(() => apiEventStream.State==ApiEventStreamState.NotConnected && apiEventStream.Why!="","not connected");
			Assert.AreNotEqual(ApiEventStreamState.Off,apiEventStream.State);
		}

		[TestMethod]
		public void Stream_StopsWhenTheSessionEnded() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			apiEventStream.Subscribe("workflow.alert.*",x => { });
			harness.Server.EndAllSessions();
			apiEventStream.Start(() => true);
			WaitUntil(() => apiEventStream.State==ApiEventStreamState.Off && apiEventStream.Why!="","stopped");
			int countRequests=harness.Server.GetRequests().Count;
			Thread.Sleep(150);
			Assert.AreEqual(countRequests,harness.Server.GetRequests().Count,"nothing tried again");
		}

		[TestMethod]
		public void Stream_SilentConnectionReconnects() {
			using Harness harness=new Harness();
			harness.Options.ReadTimeout=TimeSpan.FromMilliseconds(300);
			ApiEventStream apiEventStream=harness.CreateStream();
			apiEventStream.Subscribe("workflow.alert.*",x => { });
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			Assert.IsTrue(harness.Events.WaitForConnection(2,_timeSpanWait),"reconnected after the read timeout");
			StringAssert.Contains(harness.GetLog(),"sent nothing for");
		}

		[TestMethod]
		public void Stream_MalformedEventReconnectsAndLogsNoData() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received received=new Received();
			apiEventStream.Subscribe("workflow.alert.*",received.Add);
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			harness.Events.SendRaw("id: 9\r\nevent: workflow.alert.created\r\ndata: {\"Synthetic Patient\":1}\r\n\r\n");
			Assert.IsTrue(harness.Events.WaitForConnection(2,_timeSpanWait),"reconnected after the malformed event");
			Assert.AreEqual("",harness.Events.GetConnections()[1].LastEventId,"the malformed event is not taken");
			Assert.IsFalse(harness.GetLog().Contains("Synthetic"));
			//CRLF line ends are read as line ends.
			harness.Events.SendRaw("id: 10\r\nevent: workflow.alert.created\r\ndata: {\"EventNum\":10,\"Type\":\"workflow.alert.created\","
				+"\"ServerDateTime\":\"2026-12-10T09:00:00Z\"}\r\n\r\n");
			WaitUntil(() => received.GetEventNums().Count==1,"the CRLF event");
		}

		[TestMethod]
		public void Stream_DisposeClosesTheConnection() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			Received received=new Received();
			apiEventStream.Subscribe("workflow.alert.*",received.Add);
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			apiEventStream.Dispose();
			Assert.AreEqual(ApiEventStreamState.Off,apiEventStream.State);
			WaitUntil(() => harness.Events.GetConnections()[0].IsClosedByClient,"closed");
			apiEventStream.Start(() => true);//nothing after Dispose
			Thread.Sleep(100);
			Assert.AreEqual(1,harness.Events.GetConnections().Count);
			Assert.AreEqual(ApiEventStreamState.Off,apiEventStream.State);
		}

		[TestMethod]
		public void Subscription_DeliveriesAreOneAtATimeAndCoalesced() {
			using Harness harness=new Harness();
			ApiEventStream apiEventStream=harness.CreateStream();
			List<int> listBatchSizes=new List<int>();
			int countInside=0;
			int countOverlaps=0;
			using ManualResetEventSlim manualResetEventSlimRelease=new ManualResetEventSlim(false);
			apiEventStream.Subscribe("workflow.alert.*",listEvents => {
				if(Interlocked.Increment(ref countInside)>1) {
					Interlocked.Increment(ref countOverlaps);
				}
				lock(listBatchSizes) {
					listBatchSizes.Add(listEvents.Count);
				}
				manualResetEventSlimRelease.Wait(_timeSpanWait);//the first delivery is slow: the rest wait and come as one batch
				Interlocked.Decrement(ref countInside);
			});
			apiEventStream.Start(() => true);
			Assert.IsTrue(harness.Events.WaitForConnection(1,_timeSpanWait));
			harness.Events.Send(1,"workflow.alert.created","/workflow/alerts/5",5);
			WaitUntil(() => { lock(listBatchSizes) { return listBatchSizes.Count==1; } },"the first delivery");
			for(long eventNum=2;eventNum<=6;eventNum++) {
				harness.Events.Send(eventNum,"workflow.alert.updated","/workflow/alerts/5",5);
			}
			WaitUntil(() => apiEventStream.EventNumLast==6,"the rest received");
			manualResetEventSlimRelease.Set();
			WaitUntil(() => { lock(listBatchSizes) { return listBatchSizes.Sum()==6; } },"the rest delivered");
			lock(listBatchSizes) {
				CollectionAssert.AreEqual(new List<int> { 1,5 },listBatchSizes);
			}
			Assert.AreEqual(0,countOverlaps);
		}
	}
}
