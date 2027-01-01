// HELD-CLAIMS (docs/specs/held-claims.md; docs/port-notes/HELD-CLAIMS.md): held claims and the payers' "Send claims automatically" against the fake
// API. The lists page by page, Send and Send by Mail with their keys and bodies, a replayed send, 409 and 422 as messages, the payer setting with
// If-Match and a 412, an API that does not offer the operations, and the rows the windows show; Send by Fax (HELD-FAX, section 7). Fictional
// numbers and names only.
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
	public class HeldClaimsApiTests {
		private sealed class Rig:IDisposable {
			public FakeApiServer FakeApiServer { get; }
			public FakeClearinghouseApi Fake { get; }=new FakeClearinghouseApi();
			public ApiTransport ApiTransport { get; }
			public ApiSession ApiSession { get; }
			public ClearinghouseApiClient Client { get; }

			public Rig(bool isHeldServed=true) {
				FakeApiServer=ApiTestKit.StartServer();
				Fake.IsHeldServed=isHeldServed;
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

		private static ClearinghousePayer MakePayer(long payerNum,string name,bool isSiteEntry,string electronicClaims="Held") {
			ClearinghousePayer clearinghousePayer=new ClearinghousePayer { PayerNum=payerNum,Name=name,PayerIds=new List<string> { "EX"+payerNum },
				CarrierNums=new List<long> { 50+payerNum },ElectronicClaims=electronicClaims };
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Electronic",State="Ok",
				Transactions=isSiteEntry ? new List<string> { "Claims837","Eligibility270" } : new List<string> { "Eligibility270" } });
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Mail",State="Ok",Transactions=new List<string> { "Claims837" } });
			return clearinghousePayer;
		}

		///<summary>A payer with a Fax channel in state (StateDetail detail), carrying claims and attachments as the API lists it.</summary>
		private static ClearinghousePayer MakePayerWithFax(long payerNum,string state,string detail="") {
			ClearinghousePayer clearinghousePayer=MakePayer(payerNum,"Example Fax Plan "+payerNum,isSiteEntry:true);
			clearinghousePayer.Channels.Add(new ClearinghousePayerChannel { Channel="Fax",State=state,StateDetail=detail=="" ? null : detail,
				FaxNumber="555-0150",Transactions=state=="Ok" ? new List<string> { "Claims837","Attachments" } : new List<string>() });
			return clearinghousePayer;
		}

		[TestMethod]
		public void SetFax_FromThePayersFaxChannel_TheDetailWhenItCannotTakeClaims() {
			const string detail="Faxing is not turned on at this practice: claims are faxed once it sends faxes (API_FAX=send)";
			List<ClearinghousePayer> listPayers=new List<ClearinghousePayer> {
				MakePayerWithFax(3,"Ok"),MakePayerWithFax(4,"Disabled",detail),MakePayer(5,"Example Mutual",isSiteEntry:true),MakePayerWithFax(6,"Disabled") };
			List<HeldClaimRow> listRows=new long[] { 3,4,5,6,99 }.Select(x => new HeldClaimRow { DeliveryNum=x,PayerNum=x,IsHeld=true }).ToList();
			OpenPmsApiClaimsToSend.SetFax(listRows,listPayers);
			Assert.IsTrue(listRows[0].HasFax && listRows[0].IsFaxOk);
			Assert.AreEqual("",OpenPmsApiClaimsToSend.GetFaxRefusal(listRows[0]));
			Assert.IsTrue(listRows[1].HasFax,"A disabled fax channel enables the button; the click says why.");
			Assert.IsFalse(listRows[1].IsFaxOk);
			Assert.AreEqual(detail,OpenPmsApiClaimsToSend.GetFaxRefusal(listRows[1]),"The API's words.");
			Assert.IsFalse(listRows[2].HasFax,"No fax number: no Fax channel.");
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageNoFax,OpenPmsApiClaimsToSend.GetFaxRefusal(listRows[2]));
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageFaxNotReady,OpenPmsApiClaimsToSend.GetFaxRefusal(listRows[3]),"No detail written.");
			Assert.IsFalse(listRows[4].HasFax,"A payer not listed.");
			OpenPmsApiClaimsToSend.SetFax(listRows,null);
			Assert.IsFalse(listRows.Any(x => x.HasFax),"Payers not read: no claim offers fax.");
		}

		[TestMethod]
		public void SendByFax_SendsChannelFax_WithItsKey_ThenTheClaimIsNoLongerHeld() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakePayerWithFax(3,"Ok"));
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(11,"Held"));
			List<HeldClaimRow> listRows=OpenPmsApiClaimsToSend.GetRows(rig.Client.ListDeliveries(ClearinghouseApiClient.StateHeld),
				x => new Dictionary<long,string>(),x => new Dictionary<long,string>());
			OpenPmsApiClaimsToSend.SetFax(listRows,rig.Client.ListPayers());
			Assert.AreEqual(3,listRows.Single().PayerNum,"The delivery's payer.");
			Assert.AreEqual("",OpenPmsApiClaimsToSend.GetFaxRefusal(listRows.Single()));
			Assert.IsTrue(OpenPmsApiClaimsToSend.Send(rig.Client,11,ClearinghouseApiClient.ChannelFax,out string message),message);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/deliveries/11/Send").Single();
			using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
			Assert.AreEqual("Fax",jsonDocument.RootElement.GetProperty("Channel").GetString());
			Assert.AreEqual(1,jsonDocument.RootElement.EnumerateObject().Count(),"Only the channel.");
			Assert.AreEqual("opms-dlv11-Fax",recordedRequest.GetHeader("Idempotency-Key"));
			Assert.AreEqual("Fax",rig.Fake.ListDeliveries[0].Parts[0].Channel);
			Assert.AreEqual(0,rig.Client.ListDeliveries(ClearinghouseApiClient.StateHeld).Count,"A faxed claim leaves Held.");
			Assert.IsFalse(OpenPmsApiClaimsToSend.Send(rig.Client,11,ClearinghouseApiClient.ChannelMail,out string messageAfter));
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageAlreadySent,messageAfter);
		}

		[TestMethod]
		public void SendByFax_ChannelNotOk_TheApiRefuses_InItsWords() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakePayerWithFax(3,"Disabled","Faxing is not turned on at this practice."));
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(12,"Held"));
			Assert.IsFalse(OpenPmsApiClaimsToSend.Send(rig.Client,12,ClearinghouseApiClient.ChannelFax,out string message));
			StringAssert.Contains(message,"The payer cannot take this claim that way.");
			Assert.AreEqual(0,rig.Fake.ListSends.Count);
			Assert.AreEqual("Held",rig.Fake.ListDeliveries[0].State);
		}

		[TestMethod]
		public void ListDeliveries_ReadsTheStateAsked_PageByPage() {
			using Rig rig=new Rig();
			for(int i=1;i<=130;i++) {
				rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(i,"Held"));
			}
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(500,"Failed","It was not entered: send it again."));
			List<ClearinghouseDelivery> listHeld=rig.Client.ListDeliveries(ClearinghouseApiClient.StateHeld);
			Assert.AreEqual(130,listHeld.Count);
			List<RecordedRequest> listRequests=rig.GetRequests("/clearinghouse/deliveries");
			Assert.AreEqual(2,listRequests.Count,"Two pages of 100.");
			Assert.IsTrue(listRequests.All(x => x.PathAndQuery.Contains("State=Held")));
			Assert.IsTrue(listRequests[1].PathAndQuery.Contains("Offset=100"));
			List<ClearinghouseDelivery> listFailed=rig.Client.ListDeliveries(ClearinghouseApiClient.StateFailed);
			Assert.AreEqual(500,listFailed.Single().DeliveryNum);
		}

		[TestMethod]
		public void Send_Electronic_SendsNoBody_WithOneKeyPerDeliveryAndChannel() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(5,"Held"));
			Assert.IsTrue(OpenPmsApiClaimsToSend.Send(rig.Client,5,null,out string message),message);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/deliveries/5/Send").Single();
			Assert.AreEqual("POST",recordedRequest.Method);
			Assert.AreEqual("{}",recordedRequest.Body.Trim(),"Send on the delivery's own channel names no channel.");
			Assert.AreEqual("opms-dlv5-Electronic",recordedRequest.GetHeader("Idempotency-Key"));
			Assert.AreEqual("Pending",rig.Fake.ListDeliveries[0].State);
			Assert.AreEqual(0,rig.Client.ListDeliveries(ClearinghouseApiClient.StateHeld).Count,"A sent claim leaves Held.");
		}

		[TestMethod]
		public void SendByMail_SendsChannelMail() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(6,"Held"));
			Assert.IsTrue(OpenPmsApiClaimsToSend.Send(rig.Client,6,ClearinghouseApiClient.ChannelMail,out string message),message);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/deliveries/6/Send").Single();
			using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
			Assert.AreEqual("Mail",jsonDocument.RootElement.GetProperty("Channel").GetString());
			Assert.AreEqual(1,jsonDocument.RootElement.EnumerateObject().Count(),"Only the channel.");
			Assert.AreEqual("opms-dlv6-Mail",recordedRequest.GetHeader("Idempotency-Key"));
			Assert.AreEqual("AwaitingMail",rig.Fake.ListDeliveries[0].State);
		}

		[TestMethod]
		public void Send_Twice_IsReplayed_AndAnotherWayAfterIsAlreadySent() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(7,"Held"));
			Assert.IsTrue(OpenPmsApiClaimsToSend.Send(rig.Client,7,null,out _));
			Assert.IsTrue(OpenPmsApiClaimsToSend.Send(rig.Client,7,null,out string messageAgain),"A retry with the same key replays the first answer: "
				+messageAgain);
			Assert.AreEqual(1,rig.Fake.ListSends.Count,"Sent once.");
			Assert.IsFalse(OpenPmsApiClaimsToSend.Send(rig.Client,7,ClearinghouseApiClient.ChannelMail,out string message));
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessageAlreadySent,message);
			Assert.AreEqual(1,rig.Fake.ListSends.Count);
		}

		///<summary>It said "This claim was already sent.", which it was not: nobody looked for what it waits for.</summary>
		[TestMethod]
		[DataRow(null)]
		[DataRow("Mail")]
		[DataRow("Fax")]
		public void Send_OfAClaimThatWaitsForItsAttachments_SaysSo_AndForWhich(string? channel) {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(13,"Held"));
			rig.Fake.HashSetDeliveryNumsIncomplete.Add(13);
			Assert.IsFalse(OpenPmsApiClaimsToSend.Send(rig.Client,13,channel,out string message));
			Assert.AreEqual(FakeClearinghouseApi.TITLE_INCOMPLETE+"\r\n"+FakeClearinghouseApi.DETAIL_INCOMPLETE,message);
			Assert.AreEqual(0,rig.Fake.ListSends.Count);
		}

		[TestMethod]
		public void Send_ChannelUnavailable_ShowsTheApisWords() {
			using Rig rig=new Rig();
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(8,"Held"));
			rig.Fake.HashSetChannelsUnavailable.Add("Mail");
			Assert.IsFalse(OpenPmsApiClaimsToSend.Send(rig.Client,8,ClearinghouseApiClient.ChannelMail,out string message));
			StringAssert.Contains(message,"The payer cannot take this claim that way.");
			Assert.IsFalse(message.Contains("Synthetic detail"),"The problem's detail is never shown.");
			Assert.AreEqual("Held",rig.Fake.ListDeliveries[0].State);
		}

		[TestMethod]
		public void NotServed_TheWindowsSaySo_AndNothingIsSent() {
			using Rig rig=new Rig(isHeldServed:false);
			rig.Fake.ListDeliveries.Add(FakeClearinghouseApi.MakeDelivery(9,"Held"));
			ClearinghouseApiNotServedException ex=Assert.ThrowsExactly<ClearinghouseApiNotServedException>(
				() => rig.Client.ListDeliveries(ClearinghouseApiClient.StateHeld));
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedDeliveries,ex.Message);
			Assert.IsFalse(OpenPmsApiClaimsToSend.Send(rig.Client,9,null,out string message));
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedDeliveries,message);
			Assert.AreEqual(ClearinghouseApiClient.MessageNotServedPayers,
				Assert.ThrowsExactly<ClearinghouseApiNotServedException>(() => rig.Client.ListPayers()).Message);
			Assert.AreEqual(0,rig.GetRequests("/clearinghouse/deliveries").Count+rig.GetRequests("/clearinghouse/payers").Count);
		}

		[TestMethod]
		public void GetRows_NamesFromTheProgram_ReasonFromTheFirstFailedPart() {
			ClearinghouseDelivery clearinghouseDeliveryFailed=FakeClearinghouseApi.MakeDelivery(10,"Held","","Electronic","Mail");
			clearinghouseDeliveryFailed.State="Failed";
			clearinghouseDeliveryFailed.Parts[0].State="Failed";
			clearinghouseDeliveryFailed.Parts[0].FailReason="Look for the claim on the payer's site before sending it again.";
			ClearinghouseDelivery clearinghouseDeliveryHeld=FakeClearinghouseApi.MakeDelivery(11,"Held");
			List<long> listPatNumsAsked=new List<long>();
			List<HeldClaimRow> listRows=OpenPmsApiClaimsToSend.GetRows(new List<ClearinghouseDelivery> { clearinghouseDeliveryFailed,clearinghouseDeliveryHeld },
				listPatNums => { listPatNumsAsked.AddRange(listPatNums); return listPatNums.ToDictionary(x => x,x => "Example, Patient"+x); },
				listClaimNums => listClaimNums.ToDictionary(x => x,x => "Example Dental Plan"));
			Assert.AreEqual(2,listRows.Count);
			CollectionAssert.AreEqual(new List<long> { 2010,2011 },listPatNumsAsked,"One lookup for every patient.");
			Assert.AreEqual("Example, Patient2010",listRows[0].PatientName);
			Assert.AreEqual("Example Dental Plan",listRows[0].CarrierName);
			Assert.AreEqual("Electronic, Mail",listRows[0].How);
			Assert.AreEqual("Failed",listRows[0].State);
			Assert.AreEqual("Look for the claim on the payer's site before sending it again.",listRows[0].Reason,"The API's words, as written.");
			Assert.IsTrue(listRows[0].IsHeld,"Its mail part is still held.");
			Assert.AreEqual("",listRows[1].Reason);
			Assert.AreEqual("EX11",listRows[1].ClaimIdentifier);
			Assert.AreEqual(0,OpenPmsApiClaimsToSend.GetRows(new List<ClearinghouseDelivery>(),x => throw new AssertFailedException("No lookup."),
				x => throw new AssertFailedException("No lookup.")).Count);
		}

		[TestMethod]
		public void PayerRows_SettingUsedOnlyForSiteEntryClaims_SortedByName() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakePayer(2,"Example Mutual",isSiteEntry:false));
			rig.Fake.ListPayers.Add(MakePayer(1,"Example Dental Plan",isSiteEntry:true,electronicClaims:"Automatic"));
			List<ClearinghousePayerRow> listRows=OpenPmsApiClaimsToSend.GetPayerRows(rig.Client.ListPayers(),x => "Carrier "+x);
			Assert.AreEqual("Example Dental Plan",listRows[0].Name);
			Assert.IsTrue(listRows[0].IsSettingUsed);
			Assert.IsTrue(listRows[0].IsAutomatic);
			Assert.AreEqual("Carrier 51",listRows[0].Carriers);
			Assert.AreEqual("Electronic (Ok), Mail (Ok)",listRows[0].Channels);
			Assert.IsFalse(listRows[1].IsSettingUsed,"Claims go by mail only: the setting changes nothing.");
		}

		[TestMethod]
		public void SetAutomatic_SendsIfMatch_AndOnlyElectronicClaims() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakePayer(1,"Example Dental Plan",isSiteEntry:true));
			Assert.IsTrue(OpenPmsApiClaimsToSend.SetAutomatic(rig.Client,1,true,out ClearinghousePayer? clearinghousePayer,out string message),message);
			Assert.AreEqual("Automatic",clearinghousePayer!.ElectronicClaims);
			RecordedRequest recordedRequest=rig.GetRequests("/clearinghouse/payers/1").Single(x => x.Method=="PUT");
			Assert.AreEqual("\"p1-1\"",recordedRequest.GetHeader("If-Match"));
			using JsonDocument jsonDocument=JsonDocument.Parse(recordedRequest.Body);
			Assert.AreEqual(1,jsonDocument.RootElement.EnumerateObject().Count(),"Nothing else of the payer is sent.");
			Assert.AreEqual("Automatic",jsonDocument.RootElement.GetProperty("ElectronicClaims").GetString());
			Assert.IsTrue(OpenPmsApiClaimsToSend.SetAutomatic(rig.Client,1,false,out clearinghousePayer,out message),message);
			Assert.AreEqual("Held",rig.Fake.ListPayers[0].ElectronicClaims);
		}

		[TestMethod]
		public void SetAutomatic_PayerChangedMeanwhile_SaysSo_AndReloads() {
			using Rig rig=new Rig();
			rig.Fake.ListPayers.Add(MakePayer(1,"Example Dental Plan",isSiteEntry:true));
			rig.Fake.PayerNumChangedAfterRead=1;//someone else saves between this read and the update
			Assert.IsFalse(OpenPmsApiClaimsToSend.SetAutomatic(rig.Client,1,true,out ClearinghousePayer? clearinghousePayer,out string message));
			Assert.AreEqual(OpenPmsApiClaimsToSend.MessagePayerChanged,message);
			Assert.IsNotNull(clearinghousePayer,"The row shows the payer as it is now.");
			Assert.AreEqual("Held",rig.Fake.ListPayers[0].ElectronicClaims);
		}
	}
}
