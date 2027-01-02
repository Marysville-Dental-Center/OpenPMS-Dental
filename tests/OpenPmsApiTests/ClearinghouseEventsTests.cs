// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the clearinghouse's part of the event stream. A window's read again runs one at
// a time with one more queued and is not shown after the window closed; Claims to Send and Clearinghouse Payers read again quietly (null when the
// API failed). Fictional numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClearinghouseEventsTests {
		private static readonly TimeSpan _timeSpanWait=TimeSpan.FromSeconds(10);

		private static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.UtcNow+_timeSpanWait;
			while(!func()) {
				if(DateTime.UtcNow>dateTimeEnd) {
					Assert.Fail("Timed out waiting: "+what);
				}
				Thread.Sleep(10);
			}
		}

		private static Dictionary<long,string> GetNames(List<long> listNums) {
			return listNums.ToDictionary(x => x,x => "Sample "+x);
		}

		private static Dictionary<long,ClaimToSendInfo> GetClaims(List<long> listNums) {
			return listNums.ToDictionary(x => x,x => new ClaimToSendInfo { CarrierName="Sample "+x });
		}

		[TestMethod]
		public void Refresh_OneAtATimeWithOneMoreQueued() {
			List<int> listStatesRead=new List<int>();
			List<int> listStatesApplied=new List<int>();
			int countInside=0;
			int countOverlaps=0;
			using ManualResetEventSlim manualResetEventSlimRelease=new ManualResetEventSlim(false);
			using ApiEventRefresh<int,string> apiEventRefresh=new ApiEventRefresh<int,string>("a test window",state => {
				if(Interlocked.Increment(ref countInside)>1) {
					Interlocked.Increment(ref countOverlaps);
				}
				lock(listStatesRead) {
					listStatesRead.Add(state);
				}
				manualResetEventSlimRelease.Wait(_timeSpanWait);
				Interlocked.Decrement(ref countInside);
				return "read "+state;
			},(state,result) => {
				lock(listStatesApplied) {
					listStatesApplied.Add(state);
				}
			},null,x => { });
			apiEventRefresh.Request(1);
			WaitUntil(() => { lock(listStatesRead) { return listStatesRead.Count==1; } },"the first read");
			Assert.IsTrue(apiEventRefresh.IsBusy);
			for(int state=2;state<=6;state++) {
				apiEventRefresh.Request(state);//a burst while the first read runs: one more read, with the latest state
			}
			manualResetEventSlimRelease.Set();
			WaitUntil(() => !apiEventRefresh.IsBusy,"the reads done");
			lock(listStatesRead) {
				CollectionAssert.AreEqual(new List<int> { 1,6 },listStatesRead);
			}
			lock(listStatesApplied) {
				CollectionAssert.AreEqual(new List<int> { 1,6 },listStatesApplied);
			}
			Assert.AreEqual(0,countOverlaps);
		}

		[TestMethod]
		public void Refresh_NothingShownAfterTheWindowClosedOrWhenTheReadFailed() {
			List<string> listLog=new List<string>();
			int countApplied=0;
			using ManualResetEventSlim manualResetEventSlimRelease=new ManualResetEventSlim(false);
			ApiEventRefresh<int,string> apiEventRefresh=new ApiEventRefresh<int,string>("a test window",state => {
				manualResetEventSlimRelease.Wait(_timeSpanWait);
				return state==2 ? null : "read";
			},(state,result) => Interlocked.Increment(ref countApplied),null,line => { lock(listLog) { listLog.Add(line); } });
			apiEventRefresh.Request(1);
			apiEventRefresh.Dispose();//the window closed while it read
			manualResetEventSlimRelease.Set();
			WaitUntil(() => !apiEventRefresh.IsBusy,"the read done");
			Assert.AreEqual(0,countApplied);
			apiEventRefresh.Request(1);//nothing after Dispose
			Thread.Sleep(50);
			Assert.IsFalse(apiEventRefresh.IsBusy);
			using ApiEventRefresh<int,string> apiEventRefreshFailing=new ApiEventRefresh<int,string>("a test window",state => state==2 ? (string?)null
				: throw new InvalidOperationException("Synthetic"),(state,result) => Interlocked.Increment(ref countApplied),null,
				line => { lock(listLog) { listLog.Add(line); } });
			apiEventRefreshFailing.Request(2);//null: nothing to show
			WaitUntil(() => !apiEventRefreshFailing.IsBusy,"the null read");
			apiEventRefreshFailing.Request(3);//throws: logged by type
			WaitUntil(() => !apiEventRefreshFailing.IsBusy,"the failing read");
			Assert.AreEqual(0,countApplied);
			lock(listLog) {
				Assert.IsTrue(listLog.Any(x => x.Contains("could not read again: InvalidOperationException")));
				Assert.IsFalse(listLog.Any(x => x.Contains("Synthetic")));
			}
		}

		[TestMethod]
		public void ReadAgain_RowsOrNullWhenTheApiFailed() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			FakeClearinghouseApi fake=new FakeClearinghouseApi();
			fakeApiServer.Clearinghouse=fake;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => apiSession);
			fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(4,ClearinghouseApiClient.StateHeld,"",ClearinghouseApiClient.ChannelMail));
			fake.ListMailings.Add(FakeClearinghouseApi.MakeMailing(8));
			List<HeldClaimRow>? listHeld=OpenPmsApiClearinghouseEvents.ReadHeldRows(clearinghouseApiClient,false,ClaimsToSendClinics.All,GetNames,GetClaims);
			Assert.AreEqual(4,listHeld!.Single().DeliveryNum);
			Assert.AreEqual(0,OpenPmsApiClearinghouseEvents.ReadHeldRows(clearinghouseApiClient,true,ClaimsToSendClinics.All,GetNames,GetClaims)!.Count);
			Assert.AreEqual(8,OpenPmsApiClearinghouseEvents.ReadMailingRows(clearinghouseApiClient,null,ClaimsToSendClinics.All,GetNames,GetClaims)!.Single().MailingNum);
			Assert.IsNotNull(OpenPmsApiClearinghouseEvents.ReadPayerRows(clearinghouseApiClient,x => "Example Plan"));
			//Refused (403), dropped (not answering): null, the window keeps what it shows.
			fake.IsMailForbidden=true;
			Assert.IsNull(OpenPmsApiClearinghouseEvents.ReadMailingRows(clearinghouseApiClient,null,ClaimsToSendClinics.All,GetNames,GetClaims));
			fake.IsPayersForbidden=true;
			Assert.IsNull(OpenPmsApiClearinghouseEvents.ReadPayerRows(clearinghouseApiClient,x => "Example Plan"));
			fake.IsMailDropped=true;
			fake.IsMailForbidden=false;
			Assert.IsNull(OpenPmsApiClearinghouseEvents.ReadMailingRows(clearinghouseApiClient,null,ClaimsToSendClinics.All,GetNames,GetClaims));
			//Not offered: null.
			fake.IsHeldServed=false;
			fake.IsMailServed=false;
			ClearinghouseApiClient clearinghouseApiClientNotServed=new ClearinghouseApiClient(() => apiSession);
			Assert.IsNull(OpenPmsApiClearinghouseEvents.ReadHeldRows(clearinghouseApiClientNotServed,false,ClaimsToSendClinics.All,GetNames,GetClaims));
		}

		[TestMethod]
		public void GetIndicesToSelect_KeepsTheSelectionByKey() {
			List<MailingRow> listRows=new List<MailingRow> { new MailingRow { MailingNum=3 },new MailingRow { MailingNum=5 },new MailingRow { MailingNum=8 } };
			CollectionAssert.AreEqual(new List<int> { 0,2 },OpenPmsApiClearinghouseEvents.GetIndicesToSelect(listRows,new HashSet<long> { 3,8,9 },x => x.MailingNum));
			Assert.AreEqual(0,OpenPmsApiClearinghouseEvents.GetIndicesToSelect(listRows,new List<long>(),x => x.MailingNum).Count);
		}
	}
}
