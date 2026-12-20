// Database tests for CH-DELIVERY (docs/specs/consistency-fixes.md, section 1; docs/port-notes/CH-DELIVERY.md): Send Again's save is the program's own
// write of the claim (Sent to Waiting to Send) with its security log line naming the failed delivery, and the claim's sends and prints are kept, so
// its history still shows the send through the OpenPMS API until the claim is sent or printed again. Which claims were sent through the API, read
// for many claims at once. Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace BCLAIMTests {
	[TestClass]
	public class ClaimDeliveryDbTests {
		///<summary>A ClearinghouseNum standing for the OpenPMS API's clearinghouse (the tests pass its connection, so no clearinghouse row is needed).
		///</summary>
		private const long ClearinghouseNumApi=990001;

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
		}

		private static EclaimsCommBridge? GetCommBridge(long clearinghouseNum) {
			return clearinghouseNum==ClearinghouseNumApi ? EclaimsCommBridge.OpenPmsApi : (EclaimsCommBridge?)null;
		}

		private static Claim CreateSentClaim(ClaimScenario scenario) {
			return BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"S",
				scenario.Procedure_.ProcDate);
		}

		private static Etrans InsertEtrans(Claim claim,EtransType etransType,long clearinghouseNum,DateTime dateTimeTrans) {
			Etrans etrans=new Etrans { PatNum=claim.PatNum,ClaimNum=claim.ClaimNum,Etype=etransType,ClearingHouseNum=clearinghouseNum,
				DateTimeTrans=dateTimeTrans };
			Etranss.Insert(etrans);
			return etrans;
		}

		[TestMethod]
		public void SendAgain_SavesWaitingToSend_LogsTheDelivery_KeepsTheHistory() {
			ClaimScenario scenario=ClaimScenario.Create("Z9741");
			Claim claim=CreateSentClaim(scenario);
			InsertEtrans(claim,EtransType.ClaimSent,ClearinghouseNumApi,new DateTime(2026,12,7,9,30,0));
			Assert.IsTrue(OpenPmsApiClaimDelivery.IsSentThroughApi(Etranss.GetHistoryOneClaim(claim.ClaimNum),GetCommBridge));
			//Send Again, then Save: the window's write of the claim, then its log line.
			Claim claimOld=claim.Copy();
			DateTime dateTimeClaimPrevious=claim.SecDateTEdit;
			claim.ClaimStatus=ClaimStatus.WaitingToSend.GetDescription(true);
			Claims.Update(claim,claimOld);
			OpenPmsApiClaimDelivery.LogSendAgain(EnumPermType.ClaimSentEdit,claim,41,dateTimeClaimPrevious);
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
			List<SecurityLog> listLogs=BClaimDb.GetLogs(EnumPermType.ClaimSentEdit,claim.ClaimNum);
			Assert.AreEqual(1,listLogs.Count);
			Assert.AreEqual("Delivery #41 failed at the OpenPMS API; set to Waiting to Send to send again.",listLogs[0].LogText);
			Assert.AreEqual(claim.PatNum,listLogs[0].PatNum);
			List<Etrans> listHistory=Etranss.GetHistoryOneClaim(claim.ClaimNum);
			Assert.AreEqual(1,listHistory.Count,"The send stays in the claim's history.");
			Assert.IsTrue(OpenPmsApiClaimDelivery.IsSentThroughApi(listHistory,GetCommBridge),"Until it is sent or printed again.");
			//Printed from Insurance Claims: no longer the API's delivery.
			InsertEtrans(claim,EtransType.ClaimPrinted,0,new DateTime(2026,12,8,10,0,0));
			Assert.IsFalse(OpenPmsApiClaimDelivery.IsSentThroughApi(Etranss.GetHistoryOneClaim(claim.ClaimNum),GetCommBridge));
		}

		[TestMethod]
		public void HistoryForClaims_ReadsManyClaims_PicksTheApisOnes() {
			ClaimScenario scenario=ClaimScenario.Create("Z9742");
			Claim claimApi=CreateSentClaim(scenario);
			Claim claimPrinted=CreateSentClaim(scenario);
			Claim claimOther=CreateSentClaim(scenario);
			InsertEtrans(claimApi,EtransType.ClaimSent,ClearinghouseNumApi,new DateTime(2026,12,7,9,0,0));
			InsertEtrans(claimPrinted,EtransType.ClaimSent,ClearinghouseNumApi,new DateTime(2026,12,7,9,0,0));
			InsertEtrans(claimPrinted,EtransType.ClaimPrinted,0,new DateTime(2026,12,7,11,0,0));
			InsertEtrans(claimOther,EtransType.ClaimSent,ClearinghouseNumApi+1,new DateTime(2026,12,7,9,0,0));
			InsertEtrans(claimOther,EtransType.StatusNotify_277,ClearinghouseNumApi,new DateTime(2026,12,7,12,0,0));//not a send or print
			List<long> listClaimNums=new List<long> { claimApi.ClaimNum,claimPrinted.ClaimNum,claimOther.ClaimNum };
			List<Etrans> listHistory=OpenPmsApiClaimDelivery.GetHistoryForClaims(listClaimNums);
			Assert.AreEqual(4,listHistory.Count,"Sends and prints only, as one claim's history reads them.");
			HashSet<long> hashSetApi=OpenPmsApiClaimDelivery.GetClaimNumsSentThroughApi(listHistory,GetCommBridge);
			CollectionAssert.AreEquivalent(new List<long> { claimApi.ClaimNum },hashSetApi.ToList());
			Assert.AreEqual(0,OpenPmsApiClaimDelivery.GetHistoryForClaims(new List<long>()).Count);
		}
	}
}
