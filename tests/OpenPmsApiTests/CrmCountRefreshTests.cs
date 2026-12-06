// CRM-1c: the inbox count read again after every action (docs/specs/crm.md, section 12.16; owner, 2026-12-02), against the fake API: after each action
// the fake models (Mark handled, Add note on a call, Not a fit, a status button, Spam, Business, Reopen, Put in inbox, a text sent, Add to Open PMS) the
// count shown is the API's, read again; rapid actions are coalesced into one more read; an older read's answer never replaces a newer one; a failed
// read is reported and the next action reads again. The reads run where the test says (at once, or queued, to hold one on its way). Synthetic data
// only: fictional people, 555-01xx numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CrmCountRefreshTests {
		private const long UserNum=7;

		///<summary>A server with four contacts waiting in the inbox (a missed call, a new number, an answered call that needs a note, a voicemail) and
		///one whose item was closed; a client; and the count refresh, its reads run at once or queued (IsQueued).</summary>
		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public FakeCommApi Comm { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public ApiETags ETags { get; }=new ApiETags();
			public CommClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();
			public CrmCountRefresh Refresh { get; }
			public bool IsQueued { get; set; }
			public Queue<Action> QueueBackground { get; }=new Queue<Action>();
			public List<CountCommInboxResponse> ListShown { get; }=new List<CountCommInboxResponse>();
			public List<ApiException> ListFailed { get; }=new List<ApiException>();
			public CommInboxItem ItemMissedCall { get; }
			public CommInboxItem ItemClosed { get; }
			public CommCall CallAnswered { get; }

			public Rig() {
				Server=ApiTestKit.StartServer();
				Comm=new FakeCommApi(Server);
				DateTimeOffset dateTimeEvent=Comm.ServerNow.AddMinutes(-30);
				Comm.AddContact("+15555550101","Alex","Sample","Lead");//1
				Comm.AddContact("+15555550102","","","New");//2
				Comm.AddContact("+15555550103","Morgan","Example","Lead");//3
				Comm.AddContact("+15555550104","Casey","Sample","Lead");//4
				Comm.AddContact("+15555550105","Robin","Example","Lead");//5
				ItemMissedCall=Comm.AddInboxItem(1,"MissedCall",dateTimeEvent);
				Comm.AddInboxItem(2,"NewNumber",dateTimeEvent);
				Comm.AddInboxItem(3,"CallNote",dateTimeEvent);
				Comm.AddInboxItem(4,"Voicemail",dateTimeEvent);
				ItemClosed=Comm.AddInboxItem(5,"MissedCall",dateTimeEvent,isOpen:false);
				CallAnswered=Comm.AddCall(3,"+15555550103",hasRecording:false);
				Server.Comm=Comm;
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Client=new CommClient(() => Session,ETags);
				Refresh=new CrmCountRefresh(() => Client.CountInbox(),RunInBackground,action => action(),x => ListShown.Add(x),x => ListFailed.Add(x));
			}

			private void RunInBackground(Action action) {
				if(IsQueued) {
					QueueBackground.Enqueue(action);
					return;
				}
				action();
			}

			///<summary>Runs the next queued read (its answer is then handled, as on the UI thread).</summary>
			public void RunNext() {
				QueueBackground.Dequeue()();
			}

			///<summary>How many times countCommInbox reached the server.</summary>
			public int CountReads() {
				return Server.GetRequests().Count(x => x.PathAndQuery.Split('?')[0].EndsWith("/comm/inbox/Count",StringComparison.Ordinal));
			}

			///<summary>The count shown last (contacts waiting), or null before any.</summary>
			public int? Shown {
				get {
					return ListShown.Count==0 ? (int?)null : ListShown[ListShown.Count-1].Contacts;
				}
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>Shows the count before the action, does the action, then reads again as the program does after it succeeds: the count shown is the
		///API's new one, read with one more countCommInbox.</summary>
		private static void AssertCountAfter(Action<Rig> actionDo,int countExpected,string what) {
			using Rig rig=new Rig();
			rig.Refresh.RequestAfterAction();
			Assert.AreEqual(4,rig.Shown,"Before: four contacts wait.");
			int countReadsBefore=rig.CountReads();
			actionDo(rig);
			rig.Refresh.RequestAfterAction();
			Assert.AreEqual(countReadsBefore+1,rig.CountReads(),what+": the count is read again from the API.");
			Assert.AreEqual(countExpected,rig.Shown,what+": the count shown is the API's after the action.");
			Assert.AreEqual(countExpected,rig.Client.CountInbox().Contacts,what+": the server agrees.");
			Assert.AreEqual(0,rig.ListFailed.Count);
		}

		[TestMethod]
		public void MarkHandled_CountDrops() {
			AssertCountAfter(rig => rig.Client.Handle(1,new[] { rig.ItemMissedCall.InboxItemNum },"Left VM",rig.Comm.ServerNow),3,"Mark handled");
		}

		[TestMethod]
		public void AddNote_OnTheAnsweredCall_CountDrops() {
			AssertCountAfter(rig => rig.Client.CreateNote(3,"Asked to move Thursday's visit; moved to the 9th.",false,callNum:rig.CallAnswered.CallNum),3,
				"A note on the answered call");
		}

		[TestMethod]
		public void NotAFit_CountDrops() {
			AssertCountAfter(rig => rig.Client.NotAFit(4,"TooFar",null),3,"Not a fit");
		}

		[TestMethod]
		public void StatusButtons_Spam_Business_CountDrops_Lead_ReadAgain() {
			AssertCountAfter(rig => rig.Client.Classify(2,"Spam",null,false),3,"Spam");
			AssertCountAfter(rig => rig.Client.Classify(2,"Business",null,false),3,"Business");
			AssertCountAfter(rig => rig.Client.Classify(2,"Lead",null,false),4,"Lead");//sorting as a lead closes nothing in the fake: read again all the same
		}

		[TestMethod]
		public void Reopen_And_PutInInbox_CountRises() {
			AssertCountAfter(rig => rig.Client.ReopenItem(rig.ItemClosed.InboxItemNum),5,"Reopen");
			AssertCountAfter(rig => rig.Client.PutInInbox(5,"Call back after the holiday."),5,"Put in inbox");
		}

		[TestMethod]
		public void TextSent_CountDrops() {
			AssertCountAfter(rig => rig.Client.SendText(new CommTextSend { ContactNum=1,Body="Yes, Saturday 9 is open." },"draft-key-count"),3,"A text sent");
		}

		[TestMethod]
		public void AddToOpenPms_ReadAgain() {
			AssertCountAfter(rig => rig.Client.CreatePatient(2,new List<long>()),4,"Add to Open PMS");
		}

		[TestMethod]
		public void RapidActions_Coalesced_OneMoreReadAfterTheOneOnItsWay() {
			using Rig rig=new Rig();
			rig.IsQueued=true;
			rig.Refresh.RequestAfterAction();
			Assert.IsTrue(rig.Refresh.IsReading);
			Assert.AreEqual(1,rig.QueueBackground.Count,"One read on its way.");
			rig.Client.Handle(1,new[] { rig.ItemMissedCall.InboxItemNum },"Left VM",rig.Comm.ServerNow);
			rig.Refresh.RequestAfterAction();
			rig.Client.NotAFit(4,"TooFar",null);
			rig.Refresh.RequestAfterAction();
			rig.Refresh.RequestAfterAction();
			Assert.AreEqual(1,rig.QueueBackground.Count,"Actions while a read is on its way start no read of their own.");
			rig.RunNext();
			Assert.AreEqual(1,rig.QueueBackground.Count,"One more read follows the one that was on its way.");
			rig.RunNext();
			Assert.AreEqual(0,rig.QueueBackground.Count,"No more.");
			Assert.IsFalse(rig.Refresh.IsReading);
			Assert.AreEqual(2,rig.CountReads(),"Four actions, two reads.");
			Assert.AreEqual(2,rig.Shown,"The last read shows the count after every action.");
		}

		[TestMethod]
		public void OlderRead_AnsweredLater_NotShownOverNewer() {
			using Rig rig=new Rig();
			//The poll's read starts before the action and is answered after the action's read.
			long ticketPoll=rig.Refresh.BeginRead();
			int countPoll=rig.Client.CountInbox().Contacts;
			rig.Client.Handle(1,new[] { rig.ItemMissedCall.InboxItemNum },"Left VM",rig.Comm.ServerNow);
			rig.Refresh.RequestAfterAction();
			Assert.AreEqual(3,rig.Shown);
			Assert.AreEqual(4,countPoll);
			Assert.IsFalse(rig.Refresh.IsNewest(ticketPoll),"The poll's older count is not shown over the action's.");
			//An action's read on its way while a later poll's answer is shown: the action's older answer is dropped.
			rig.IsQueued=true;
			rig.Refresh.RequestAfterAction();
			long ticketPollLater=rig.Refresh.BeginRead();
			Assert.IsTrue(rig.Refresh.IsNewest(ticketPollLater),"The later poll's answer is shown.");
			int countShownBefore=rig.ListShown.Count;
			rig.RunNext();
			Assert.AreEqual(countShownBefore,rig.ListShown.Count,"The action's read, older than the poll's shown, is not shown.");
			Assert.IsFalse(rig.Refresh.IsReading);
			Assert.AreEqual(4,rig.Refresh.CountReadsStarted);
		}

		[TestMethod]
		public void ReadFails_Reported_CountKept_NextActionReadsAgain() {
			bool isDown=true;
			int countReads=0;
			List<int> listShown=new List<int>();
			List<ApiException> listFailed=new List<ApiException>();
			CrmCountRefresh crmCountRefresh=new CrmCountRefresh(() => {
					countReads++;
					if(isDown) {
						throw new ApiUnavailableException("countCommInbox","The OpenPMS API is not answering.");
					}
					return new CountCommInboxResponse { Contacts=2,Items=3 };
				},action => action(),action => action(),x => listShown.Add(x.Contacts),x => listFailed.Add(x));
			crmCountRefresh.RequestAfterAction();
			Assert.AreEqual(1,listFailed.Count,"The failure is reported (the host logs it once).");
			Assert.AreEqual(0,listShown.Count,"Nothing shown: the badge keeps its count.");
			Assert.IsFalse(crmCountRefresh.IsReading);
			isDown=false;
			crmCountRefresh.RequestAfterAction();
			Assert.AreEqual(2,countReads);
			CollectionAssert.AreEqual(new List<int> { 2 },listShown);
		}
	}
}
