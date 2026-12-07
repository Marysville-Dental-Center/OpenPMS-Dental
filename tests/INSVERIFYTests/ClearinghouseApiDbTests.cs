// CH-API (docs/specs/clearinghouse-openpms-api.md, sections 4 and 5; docs/port-notes/CH-API.md): what the clearinghouse connection to the OpenPMS
// API does in the database. With the API as the eligibility clearinghouse the program's batch verification does nothing (the API's job writes
// insverify: one writer); a late 271 finds its 270 by the batch number of this clearinghouse's 270 that has no answer yet. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace INSVERIFYTests {
	[TestClass]
	public class ClearinghouseApiDbTests {
		private long _clearinghouseDefaultEligibilityBefore;

		[TestInitialize]
		public void TestInitialize() {
			InsvDb.Begin();
			_clearinghouseDefaultEligibilityBefore=PrefC.GetLong(PrefName.ClearinghouseDefaultEligibility);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(InsvDb.SkipReason!=null) {
				return;
			}
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultEligibility,_clearinghouseDefaultEligibilityBefore);
			Cache.Refresh(InvalidType.Prefs,InvalidType.ClearHouses);
		}

		private static Clearinghouse InsertClearinghouse(EclaimsCommBridge commBridge) {
			Clearinghouse clearinghouse=new Clearinghouse { Description="Example "+commBridge,CommBridge=commBridge,
				Eformat=ElectronicClaimFormat.x837D_5010_dental,ISA07="ZZ",ISA08="OPENPMSAPI",GS03="OPENPMSAPI",ISA15="T" };
			Clearinghouses.Insert(clearinghouse);
			clearinghouse.HqClearinghouseNum=clearinghouse.ClearinghouseNum;
			Clearinghouses.Update(clearinghouse);
			return clearinghouse;
		}

		private static long InsertEtrans(long clearinghouseNum,EtransType etransType,int batchNumber,long ackEtransNum=0) {
			Etrans etrans=new Etrans { DateTimeTrans=DateTime.Now,ClearingHouseNum=clearinghouseNum,Etype=etransType,BatchNumber=batchNumber,
				AckEtransNum=ackEtransNum,Note="" };
			return Etranss.Insert(etrans);
		}

		[TestMethod]
		public void BatchVerification_WithTheApiAsEligibilityClearinghouse_DoesNothing() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.OpenPmsApi);
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultEligibility,clearinghouse.ClearinghouseNum);
			Cache.Refresh(InvalidType.Prefs,InvalidType.ClearHouses);
			Assert.AreEqual(EclaimsCommBridge.OpenPmsApi,Clearinghouses.GetDefaultEligibility().CommBridge);
			List<InsVerify> listInsVerifies=InsVerifies.TryBatchPatInsVerify();
			Assert.AreEqual(0,listInsVerifies.Count,"The API's job verifies; the program sends no 270 of its own.");
		}

		[TestMethod]
		public void GetWaiting270_FindsThisClearinghousesUnanswered270_ByItsBatchNumber() {
			Clearinghouse clearinghouse=InsertClearinghouse(EclaimsCommBridge.OpenPmsApi);
			Clearinghouse clearinghouseOther=InsertClearinghouse(EclaimsCommBridge.ClaimConnect);
			long etransNumAnswer=InsertEtrans(clearinghouse.ClearinghouseNum,EtransType.BenefitResponse271,0);
			InsertEtrans(clearinghouse.ClearinghouseNum,EtransType.BenefitInquiry270,9001,etransNumAnswer);//answered already
			long etransNumWaiting=InsertEtrans(clearinghouse.ClearinghouseNum,EtransType.BenefitInquiry270,9002);
			InsertEtrans(clearinghouseOther.ClearinghouseNum,EtransType.BenefitInquiry270,9003);//another clearinghouse's
			InsertEtrans(clearinghouse.ClearinghouseNum,EtransType.ClaimSent,9004);//not a 270
			Assert.AreEqual(etransNumWaiting,OpenPmsApiClearinghouse.GetWaiting270(clearinghouse.ClearinghouseNum,9002)?.EtransNum);
			Assert.IsNull(OpenPmsApiClearinghouse.GetWaiting270(clearinghouse.ClearinghouseNum,9001),"A 270 with its answer is not waiting.");
			Assert.IsNull(OpenPmsApiClearinghouse.GetWaiting270(clearinghouse.ClearinghouseNum,9003),"Another clearinghouse's 270 is not this one's.");
			Assert.IsNull(OpenPmsApiClearinghouse.GetWaiting270(clearinghouse.ClearinghouseNum,9004),"Only a 270.");
		}
	}
}
