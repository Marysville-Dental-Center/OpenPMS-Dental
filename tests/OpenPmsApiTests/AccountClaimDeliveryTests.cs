// ACCT-DELIVERY (docs/specs/account-claim-delivery.md; docs/port-notes/ACCT-DELIVERY.md): what a claim's row in the Account says for its newest
// delivery at the OpenPMS API, which claims are asked for, and the read against the fake API: claims sent another way are not asked, an API that
// does not answer changes nothing. Fictional numbers only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AccountClaimDeliveryTests {
		private const string BEFORE="Pri Claim $245.00 Example Dental Plan\r\n";
		private const string AFTER="\r\nClaim Number: 1041\r\nEstimated Payment Pending: $196.00";

		private static ClaimDeliveryState MakeState(string state,string waitingFor="",bool? isMayBeWithPayer=false) {
			ClearinghouseDelivery clearinghouseDelivery=FakeClearinghouseApi.MakeDelivery(41,state,state=="Failed" ? "The payer's site refused the subscriber ID." : "");
			clearinghouseDelivery.Parts[0].State=state;
			clearinghouseDelivery.Parts[0].MayBeWithPayer=isMayBeWithPayer;
			if(state=="Confirmed") {
				clearinghouseDelivery.Parts[0].ConfirmationNumber="EX-55501";
			}
			if(waitingFor!="") {
				clearinghouseDelivery.Parts[0].WaitingFor=waitingFor;
			}
			return OpenPmsApiClaimDelivery.GetState(clearinghouseDelivery);
		}

		private static string GetLine(string status,ClaimDeliveryState? claimDeliveryState) {
			string text=AccountClaimDelivery.GetDescription(BEFORE+status+AFTER,claimDeliveryState,x => x,x => x);
			StringAssert.StartsWith(text,BEFORE,"The carrier and the amount stay.");
			StringAssert.EndsWith(text,AFTER,"The lines below stay.");
			return text.Substring(BEFORE.Length,text.Length-BEFORE.Length-AFTER.Length);
		}

		[TestMethod]
		public void Sent_Delivered_EditClaimsWords_WithThePayersNumber() {
			ClaimDeliveryState claimDeliveryState=MakeState("Confirmed");
			string line=GetLine("Sent",claimDeliveryState);
			Assert.AreEqual(OpenPmsApiClaimDelivery.GetText(claimDeliveryState,x => x),line,"The same words in both places.");
			StringAssert.StartsWith(line,"Delivered (");
			StringAssert.Contains(line,"EX-55501");
		}

		[TestMethod]
		public void Failed_SaysSo_AndWhetherAnybodyHasToAct() {
			Assert.AreEqual("Failed",GetLine("Sent",MakeState("Failed")),"The reason is in Edit Claim.");
			Assert.AreEqual("Failed: tried again automatically",GetLine("Sent",MakeState("Failed","Site")));
			Assert.AreEqual("Failed: check with the payer before resending",GetLine("Sent",MakeState("Failed","",true)));
			Assert.AreEqual("Failed: check with the payer before resending",GetLine("Sent",MakeState("Failed","",null)),"Not known: as if it may.");
			Assert.AreEqual("May be with the payer: don't send it again",GetLine("Sent",MakeState("Failed","RecentClaimsCheck",true)),"It is looked for, not sent again.");
			Assert.AreEqual("Waiting to Send (last try failed)",GetLine("Waiting to Send",MakeState("Failed")),"Not like a new claim.");
			Assert.AreEqual("Waiting to Send",GetLine("Waiting to Send",MakeState("Failed","Site")));
		}

		[TestMethod]
		public void EverythingElse_AsToday() {
			foreach(string state in new[] { "Held","AwaitingMail","Mailed","Pending","Sent","Cancelled" }) {
				Assert.AreEqual("Sent",GetLine("Sent",MakeState(state)),state);
				Assert.AreEqual("Waiting to Send",GetLine("Waiting to Send",MakeState(state)),state);
			}
			Assert.AreEqual("Sent",GetLine("Sent",null),"Not read.");
			Assert.AreEqual("Sent",GetLine("Sent",OpenPmsApiClaimDelivery.GetState(null)),"The API has no delivery.");
			Assert.AreEqual("Waiting to Send",GetLine("Waiting to Send",MakeState("Confirmed")),"Set to send again after it was delivered.");
			Assert.AreEqual("Received 12/09/2026",GetLine("Received 12/09/2026",MakeState("Confirmed")));
			Assert.AreEqual("Unsent",GetLine("Unsent",MakeState("Failed")));
			Assert.AreEqual("Payment",AccountClaimDelivery.GetDescription("Payment",MakeState("Confirmed"),x => x,x => x),"A row of one line.");
		}

		[TestMethod]
		public void ClaimsAskedFor_SentAndWaitingClaims_NotTheirPayments_TheLastRowsFirst() {
			DataTable table=new DataTable();
			table.Columns.Add("ClaimNum",typeof(long));
			table.Columns.Add("ClaimPaymentNum",typeof(string));
			table.Columns.Add("description",typeof(string));
			table.Rows.Add(1,"0",BEFORE+"Sent"+AFTER);
			table.Rows.Add(2,"0",BEFORE+"Received 12/09/2026"+AFTER);
			table.Rows.Add(1,"1","Insurance Payment\r\nSent");
			table.Rows.Add(0,"0","Sent\r\nSent");
			table.Rows.Add(3,"0",BEFORE+"Waiting to Send");
			CollectionAssert.AreEqual(new[] { 3L,1L },AccountClaimDelivery.GetClaimNums(table,x => x));
		}

		private static Etrans MakeEtrans(long claimNum,long clearinghouseNum) {
			return new Etrans { EtransNum=claimNum,ClaimNum=claimNum,Etype=EtransType.ClaimSent,ClearingHouseNum=clearinghouseNum,DateTimeTrans=new DateTime(2026,12,7) };
		}

		private static EclaimsCommBridge? GetCommBridge(long clearinghouseNum) {
			return clearinghouseNum==5 ? EclaimsCommBridge.OpenPmsApi : EclaimsCommBridge.ClaimConnect;
		}

		[TestMethod]
		public void Read_OnlyTheClaimsSentThroughTheApi_NoneWithoutPermission() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			FakeClearinghouseApi fake=new FakeClearinghouseApi();
			ClearinghouseDelivery clearinghouseDelivery=FakeClearinghouseApi.MakeDelivery(41,"Confirmed","");
			clearinghouseDelivery.ClaimNum=1041;
			fake.ListDeliveries.Add(clearinghouseDelivery);
			fakeApiServer.Clearinghouse=fake;
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => apiSession);
			List<Etrans> listHistory=new List<Etrans> { MakeEtrans(1041,5),MakeEtrans(1042,6) };
			Dictionary<long,ClaimDeliveryState> dictStates=AccountClaimDelivery.ReadStates(clearinghouseApiClient,new List<long> { 1042,1041 },true,x => listHistory,
				GetCommBridge);
			Assert.AreEqual(ClaimDeliveryKind.Delivered,dictStates[1041].Kind);
			Assert.AreEqual(ClaimDeliveryKind.NotSentThroughApi,dictStates[1042].Kind);
			Assert.IsFalse(fakeApiServer.GetRequests().Any(x => x.PathAndQuery.Contains("1042")),"A claim sent another way is not asked for.");
			Assert.AreEqual(0,AccountClaimDelivery.ReadStates(clearinghouseApiClient,new List<long> { 1041 },false,x => throw new InvalidOperationException(),
				GetCommBridge).Count,"Neither Claim Send nor Claim View: nothing read.");
		}

		[TestMethod]
		public void Read_TheApiNotAnswering_OneTry_NothingChanges() {
			int countTries=0;
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => {
				countTries++;
				throw new ClearinghouseApiNotServedException("The OpenPMS API could not be reached.");
			});
			Dictionary<long,ClaimDeliveryState> dictStates=AccountClaimDelivery.ReadStates(clearinghouseApiClient,new List<long> { 1041,1043,1044 },true,
				x => x.Select(y => MakeEtrans(y,5)).ToList(),GetCommBridge);
			Assert.AreEqual(0,dictStates.Count,"The module keeps what it shows.");
			Assert.AreEqual(1,countTries,"The other claims are not tried.");
		}
	}
}
