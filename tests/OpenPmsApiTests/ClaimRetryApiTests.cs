// CH-RETRY (docs/specs/clearinghouse-followups.md, section 10; docs/port-notes/CH-RETRY.md): Retry, Retry by Mail and Retry by Fax of a failed
// delivery in Claims to Send, against the fake API. The question when the payer cannot have the claim (MayBeWithPayer false), the warning when
// it may (true) or does not say (null on a failed part), the body and the key opms-dlv{DeliveryNum}-retry-{Channel}-{Attempts}, a replay, 409 and
// 422 in the API's words, an API that does not offer the retry, and Retry by Fax shown only when the payer's fax channel takes claims. Fictional
// numbers and words only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimRetryApiTests {
		private const string ReasonRefused="The payer's site refused the subscriber ID.";
		private const string ReasonPartWay="The payer's site stopped answering after the claim was submitted.";

		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig(bool isRetryServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				Fake.IsRetryServed=isRetryServed;
				FakeApiServer.Clearinghouse=Fake;
				ApiTransport=ApiTestKit.CreateTransport(FakeApiServer.Address,new List<string>());
				ApiSession=ApiSession.Open(ApiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
				Client=new ClearinghouseApiClient(() => ApiSession);
			}

			public List<RecordedRequest> GetRequests(string pathStart) {
				return FakeApiServer.GetRequests().Where(x => x.PathAndQuery.StartsWith("/api/v1"+pathStart,StringComparison.Ordinal)).ToList();
			}

			public void Dispose() {
				ApiTransport.Dispose();
				FakeApiServer.Dispose();
			}
		}

		private static ClearinghousePayer MakePayer(long payerNum,string faxState) {
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=payerNum,Name="Example Dental Plan "+payerNum,
				PayerIds=new List<string> { "EX"+payerNum },CarrierNums=new List<long> { 50+payerNum },ElectronicClaims="Held" };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Electronic",State="Ok",Transactions=new List<string> { "Claims837" } });
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Transactions=new List<string> { "Claims837" } });
			if(faxState!="") {
				clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Fax",State=faxState,FaxNumber="555-0150",
					StateDetail=faxState=="Ok" ? null : "Faxing is not turned on at this practice.",
					Transactions=faxState=="Ok" ? new List<string> { "Claims837","Attachments" } : new List<string>() });
			}
			return clearinghousePayer;
		}

		[TestMethod]
		public void NotWithPayer_TheQuestionQuotesTheReason_AndOffersTheRetry_OnItsOwnChannel() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(21,ReasonRefused,false,2,"Electronic","Mail"));
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,21,null,out ClaimRetry? claimRetry,out string message),message);
			Assert.IsFalse(claimRetry!.IsWarning,"The payer does not have the claim.");
			Assert.AreEqual("opms-dlv21-retry-Electronic-2",claimRetry.Key);
			Assert.IsNull(claimRetry.ChannelSent,"Retry names no channel.");
			Assert.AreEqual(1,rig.GetRequests("/clearinghouse/deliveries/21").Count(x => x.Method=="GET"),"The delivery is read first.");
			string question=OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,x => x);
			Assert.IsFalse(question.Contains(OpenPmsApiClaimsToSend.MessageRetryWarning));
			StringAssert.Contains(question,OpenPmsApiClaimsToSend.MessageRetryWhy+" "+ReasonRefused,"The reason in the API's words.");
			StringAssert.Contains(question,"Part 1 (Claim): Electronic, Failed, attempts: 2");
			StringAssert.Contains(question,"Part 2 (Claim): Mail, Held","Every part is shown.");
			StringAssert.Contains(question,OpenPmsApiClaimsToSend.MessageRetryNotWithPayer);
			Assert.IsTrue(question.EndsWith(OpenPmsApiClaimsToSend.MessageRetrySame+" "+OpenPmsApiClaimsToSend.MessageRetryAsk,StringComparison.Ordinal),question);
			Assert.IsTrue(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry,out message),message);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/deliveries/21/Retry").Single();
			Assert.AreEqual("POST",recordedRequest.Method);
			Assert.AreEqual("{}",recordedRequest.Body.Trim(),"A retry on the part's own channel names no channel.");
			Assert.AreEqual("opms-dlv21-retry-Electronic-2",recordedRequest.GetHeader("Idempotency-Key"));
			Assert.AreEqual("Pending",rig.Fake.ListDeliveries[0].Parts[0].State);
			Assert.AreEqual("Held",rig.Fake.ListDeliveries[0].Parts[1].State,"Only the failed part goes again.");
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageRetried,OpenPmsApiClaimsToSend.GetRetriedMessage(claimRetry));
		}

		[TestMethod]
		public void MayBeWithPayer_TheQuestionWarnsFirst_AndStillAllowsTheRetry() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(22,ReasonPartWay,true,1));
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,22,null,out ClaimRetry? claimRetry,out string message),message);
			Assert.IsTrue(claimRetry!.IsWarning,"The window's default answer is then No.");
			string question=OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,x => x);
			Assert.IsTrue(question.StartsWith(OpenPmsApiClaimsToSend.MessageRetryWarning,StringComparison.Ordinal),"The warning first: "+question);
			Assert.AreEqual("The payer may already have this claim. Sending it again could reach the payer twice. Ask the payer first.",
				OpenPmsApiClaimsToSend.MessageRetryWarning);
			StringAssert.Contains(question,ReasonPartWay);
			Assert.IsFalse(question.Contains(OpenPmsApiClaimsToSend.MessageRetryNotWithPayer));
			Assert.IsTrue(question.EndsWith(OpenPmsApiClaimsToSend.MessageRetryAskAnyway,StringComparison.Ordinal));
			Assert.IsTrue(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry,out message),message);
			Assert.AreEqual(1,rig.Fake.ListRetries.Count,"Same-channel Retry is allowed after the warning.");
		}

		[TestMethod]
		public void MayBeWithPayer_OtherChannel_TheSameWarning() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(23,ReasonPartWay,true,1));
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,23,ClearinghouseApiClient.ChannelMail,out ClaimRetry? claimRetry,out string message),
				message);
			Assert.IsTrue(claimRetry!.IsWarning);
			string question=OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,x => x);
			Assert.IsTrue(question.StartsWith(OpenPmsApiClaimsToSend.MessageRetryWarning,StringComparison.Ordinal));
			StringAssert.Contains(question,OpenPmsApiClaimsToSend.MessageRetryMail);
		}

		[TestMethod]
		public void MayBeWithPayer_NullOnAFailedPart_IsTreatedAsTrue() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(24,ReasonRefused,null,1));
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,24,null,out ClaimRetry? claimRetry,out string message),message);
			Assert.IsTrue(claimRetry!.IsWarning,"A failed part that does not say may be with the payer.");
			//The delivery's own MayBeWithPayer true wins over a part's false; a part's true wins over the delivery's false.
			ClearinghouseDelivery clearinghouseDelivery=FakeClearinghouseApi.MakeFailedDelivery(25,ReasonRefused,false,1,"Electronic","Fax");
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsMayBeWithPayer(clearinghouseDelivery));
			clearinghouseDelivery.MayBeWithPayer=true;
			Assert.IsTrue(OpenPmsApiClaimsToSend.IsMayBeWithPayer(clearinghouseDelivery));
			clearinghouseDelivery.MayBeWithPayer=false;
			clearinghouseDelivery.Parts[1].State="Failed";
			clearinghouseDelivery.Parts[1].MayBeWithPayer=true;
			Assert.IsTrue(OpenPmsApiClaimsToSend.IsMayBeWithPayer(clearinghouseDelivery));
			clearinghouseDelivery.Parts[1].MayBeWithPayer=null;
			Assert.IsTrue(OpenPmsApiClaimsToSend.IsMayBeWithPayer(clearinghouseDelivery),"Null on a failed part.");
			clearinghouseDelivery.Parts[1].State="Held";
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsMayBeWithPayer(clearinghouseDelivery),"Null on a part that did not fail says nothing.");
		}

		[TestMethod]
		public void RetryByMail_SendsChannelMail_WithItsKey_AndAReplaySendsOnce() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(26,ReasonRefused,false,3));
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,26,ClearinghouseApiClient.ChannelMail,out ClaimRetry? claimRetry,out string message),
				message);
			Assert.AreEqual("opms-dlv26-retry-Mail-3",claimRetry!.Key);
			Assert.IsTrue(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry,out message),message);
			Assert.IsTrue(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry,out message),"A dropped connection's second send replays: "+message);
			Assert.AreEqual(1,rig.Fake.ListRetries.Count,"Retried once.");
			List<RecordedRequest> listRequests=rig.GetRequests("/clearinghouse/deliveries/26/Retry");
			Assert.AreEqual(2,listRequests.Count);
			using JsonDocument jsonDocument=JsonDocument.Parse(listRequests[0].Body);
			Assert.AreEqual("Mail",jsonDocument.RootElement.GetProperty("Channel").GetString());
			Assert.AreEqual(1,jsonDocument.RootElement.EnumerateObject().Count(),"Only the channel.");
			Assert.IsTrue(listRequests.All(x => x.GetHeader("Idempotency-Key")=="opms-dlv26-retry-Mail-3"));
			Assert.AreEqual("AwaitingMail",rig.Fake.ListDeliveries[0].State);
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageSentByMail,OpenPmsApiClaimsToSend.GetRetriedMessage(claimRetry));
		}

		[TestMethod]
		public void Key_OneRetryPerAttempt_ALaterFailureIsRetriedAgain() {
			Assert.AreEqual("opms-dlv5-retry-Electronic-0",OpenPmsApiClaimsToSend.MakeRetryKey(5,"Electronic",0));
			Assert.AreEqual("opms-dlv12345-retry-Fax-11",OpenPmsApiClaimsToSend.MakeRetryKey(12345,"Fax",11));
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(27,ReasonRefused,false,1));
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,27,null,out ClaimRetry? claimRetry,out string message),message);
			Assert.IsTrue(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry!,out message),message);
			//It fails again at the API: attempt 2.
			ClearinghouseDeliveryPart clearinghouseDeliveryPart=rig.Fake.ListDeliveries[0].Parts[0];
			clearinghouseDeliveryPart.State="Failed";
			clearinghouseDeliveryPart.FailReason=ReasonRefused;
			clearinghouseDeliveryPart.MayBeWithPayer=false;
			rig.Fake.ListDeliveries[0].State="Failed";
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,27,null,out ClaimRetry? claimRetryAgain,out message),message);
			Assert.AreEqual("opms-dlv27-retry-Electronic-2",claimRetryAgain!.Key);
			Assert.IsTrue(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetryAgain,out message),message);
			Assert.AreEqual(2,rig.Fake.ListRetries.Count,"The later failure was retried, not replayed.");
			//A channel that is the failed part's own is Retry: the same body and key.
			ClearinghouseDelivery clearinghouseDeliveryMail=FakeClearinghouseApi.MakeFailedDelivery(28,ReasonRefused,false,1,"Mail");
			ClaimRetry claimRetryMail=OpenPmsApiClaimsToSend.GetRetry(clearinghouseDeliveryMail,ClearinghouseApiClient.ChannelMail)!;
			Assert.IsNull(claimRetryMail.ChannelSent);
			Assert.AreEqual(OpenPmsApiClaimsToSend.GetRetry(clearinghouseDeliveryMail,null)!.Key,claimRetryMail.Key);
		}

		[TestMethod]
		public void Conflict409_NothingFailedAnyMore_InTheApisWords() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(29,ReasonRefused,false,1));
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,29,null,out ClaimRetry? claimRetry,out string message),message);
			//Someone else retried it between the question and the answer.
			rig.Fake.ListDeliveries[0].Parts[0].State="Pending";
			rig.Fake.ListDeliveries[0].State="Pending";
			Assert.IsFalse(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry!,out message));
			Assert.AreEqual("This delivery has no failed part to retry.",message,"The API's words.");
			rig.Fake.HashSetDeliveryNumsIncomplete.Add(29);
			Assert.IsFalse(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry!,out string messageIncomplete));
			Assert.AreEqual(FakeClearinghouseApi.TITLE_INCOMPLETE+"\r\n"+FakeClearinghouseApi.DETAIL_INCOMPLETE,messageIncomplete,"For which procedures it waits.");
			Assert.IsFalse(message.Contains("Synthetic detail"),"Never the problem's detail.");
			Assert.AreEqual(0,rig.Fake.ListRetries.Count);
			//Read again: nothing to ask.
			Assert.IsFalse(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,29,null,out ClaimRetry? claimRetryNone,out message));
			Assert.IsNull(claimRetryNone);
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageRetryNothingFailed,message);
		}

		[TestMethod]
		public void Unprocessable422_ChannelNotOffered_InTheApisWords() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(30,ReasonRefused,false,1));
			rig.Fake.HashSetChannelsUnavailable.Add("Mail");
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,30,ClearinghouseApiClient.ChannelMail,out ClaimRetry? claimRetry,out string message),
				message);
			Assert.IsFalse(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry!,out message));
			Assert.AreEqual("The payer cannot take this claim that way.",message);
			Assert.AreEqual("Failed",rig.Fake.ListDeliveries[0].State);
			Assert.AreEqual(0,rig.Fake.ListRetries.Count);
		}

		[TestMethod]
		public void RetryByFax_ShownOnlyWhenThePayersFaxTakesClaims_AndSendsChannelFax() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakePayer(3,"Ok"));
			rig.Fake.ListPayers.Add(MakePayer(4,"Disabled"));
			rig.Fake.ListPayers.Add(MakePayer(5,""));
			foreach(long payerNum in new long[] { 3,4,5 }) {
				ClearinghouseDelivery clearinghouseDelivery=FakeClearinghouseApi.MakeFailedDelivery(30+payerNum,ReasonRefused,false,1);
				clearinghouseDelivery.PayerNum=payerNum;
				rig.Fake.ListDeliveries.Add(clearinghouseDelivery);
			}
			List<HeldClaimRow> listRows=OpenPmsApiClaimsToSend.GetRows(rig.Client.ListDeliveries(ClearinghouseApiClient.StateFailed),
				x => new Dictionary<long,string>(),x => new Dictionary<long,string>());
			OpenPmsApiClaimsToSend.SetFax(listRows,rig.Client.ListPayers());
			Assert.IsTrue(OpenPmsApiClaimsToSend.IsRetryFaxShown(listRows.Single(x => x.PayerNum==3)),"Fax Ok with Claims837.");
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsRetryFaxShown(listRows.Single(x => x.PayerNum==4)),"A fax channel not Ok.");
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsRetryFaxShown(listRows.Single(x => x.PayerNum==5)),"No fax channel.");
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsRetryFaxShown(null),"No claim selected.");
			HeldClaimRow heldClaimRowSentAgain=listRows.Single(x => x.PayerNum==3);
			heldClaimRowSentAgain.State=OpenPmsApiClaimDelivery.StateSentAgain;
			Assert.IsFalse(OpenPmsApiClaimsToSend.IsRetryFaxShown(heldClaimRowSentAgain),"A claim sent again since is not retried.");
			heldClaimRowSentAgain.State=ClearinghouseApiClient.StateFailed;
			Assert.IsTrue(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,33,ClearinghouseApiClient.ChannelFax,out ClaimRetry? claimRetry,out string message),
				message);
			Assert.AreEqual("opms-dlv33-retry-Fax-1",claimRetry!.Key);
			Assert.IsTrue(OpenPmsApiClaimsToSend.Retry(rig.Client,claimRetry,out message),message);
			using JsonDocument jsonDocument=JsonDocument.Parse(rig.GetRequests("/clearinghouse/deliveries/33/Retry").Single().Body);
			Assert.AreEqual("Fax",jsonDocument.RootElement.GetProperty("Channel").GetString());
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageSentByFax,OpenPmsApiClaimsToSend.GetRetriedMessage(claimRetry));
		}

		[TestMethod]
		public void Refusal_OnlyAFailedClaimNotSentAgain() {
			Assert.AreEqual("",OpenPmsApiClaimsToSend.GetRetryRefusal(new HeldClaimRow { State=ClearinghouseApiClient.StateFailed }));
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageRetrySentAgain,
				OpenPmsApiClaimsToSend.GetRetryRefusal(new HeldClaimRow { State=OpenPmsApiClaimDelivery.StateSentAgain }));
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageRetryNotFailed,OpenPmsApiClaimsToSend.GetRetryRefusal(new HeldClaimRow { State="Held" }));
		}

		[TestMethod]
		public void NotServed_SaysSo_AndNothingIsAsked() {
			using Rig rig=new Rig(isRetryServed:false);
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeFailedDelivery(40,ReasonRefused,false,1));
			Assert.AreEqual(1,rig.Client.ListDeliveries(ClearinghouseApiClient.StateFailed).Count,"Failed is still listed.");
			Assert.IsFalse(OpenPmsApiClaimsToSend.ReadRetry(rig.Client,40,null,out ClaimRetry? claimRetry,out string message));
			Assert.IsNull(claimRetry);
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedRetry,message);
			Assert.AreEqual(0,rig.GetRequests("/clearinghouse/deliveries/40").Count);
		}

		[TestMethod]
		public void Question_TranslatesTheWindowsWords_NotTheApis() {
			ClaimRetry claimRetry=OpenPmsApiClaimsToSend.GetRetry(FakeClearinghouseApi.MakeFailedDelivery(41,ReasonPartWay,true,2,"Electronic","Mail"),
				ClearinghouseApiClient.ChannelFax)!;
			string question=OpenPmsApiClaimsToSend.GetRetryQuestion(claimRetry,x => "<"+x+">");
			StringAssert.Contains(question,"<"+OpenPmsApiClaimsToSend.MessageRetryWarning+">");
			StringAssert.Contains(question,"<"+OpenPmsApiClaimsToSend.MessageRetryWhy+"> "+ReasonPartWay,"The reason as the API wrote it.");
			StringAssert.Contains(question,"<Part> 1 (Claim): Electronic, Failed, <attempts:> 2");
			StringAssert.Contains(question,"<"+OpenPmsApiClaimsToSend.MessageRetryFax+"> <"+OpenPmsApiClaimsToSend.MessageRetryAskAnyway+">");
			ClearinghouseDelivery clearinghouseDeliveryNoReason=FakeClearinghouseApi.MakeFailedDelivery(42,"",false,0);
			clearinghouseDeliveryNoReason.Parts[0].FailReason=null;
			string questionNoReason=OpenPmsApiClaimsToSend.GetRetryQuestion(OpenPmsApiClaimsToSend.GetRetry(clearinghouseDeliveryNoReason,null)!,x => x);
			StringAssert.Contains(questionNoReason,OpenPmsApiClaimsToSend.MessageRetryWhy+" "+OpenPmsApiClaimsToSend.MessageRetryNoReason);
			Assert.IsFalse(questionNoReason.Contains("attempts:"),"No attempts given: none shown.");
		}
	}
}
