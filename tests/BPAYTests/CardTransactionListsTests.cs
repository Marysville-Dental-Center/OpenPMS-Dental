// The lists of card transactions by day and patient: the X-Charge batch check counts the whole last day of the range, and CareCredit's
// acknowledged errors follow the chosen patient, as the other errors do. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class CardTransactionListsTests {
		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(BPayDb.SkipReason!=null) {
				return;
			}
			DataCore.NonQ("DELETE FROM xchargetransaction WHERE BatchNum IN('90417','90418')");
			CareCreditWebResponseT.ClearCareCreditWebResponseTable();
		}

		private static void InsertXCharge(string batchNum,DateTime dateTime,double amount,double batchTotal) {
			XChargeTransactions.Insert(new XChargeTransaction {
				TransType="Purchase",Amount=amount,CCEntry="",PatNum=0,Result="APPROVED",ClerkID="",ResultCode="000",Expiration="",CCType="",
				CreditCardNum="",BatchNum=batchNum,ItemNum="1",ApprCode="",TransactionDateTime=dateTime,BatchTotal=batchTotal,
			});
		}

		[TestMethod]
		public void XChargeBatchCheck_CountsTheWholeLastDay() {
			DateTime dateLast=new DateTime(2026,3,5);
			InsertXCharge("90417",dateLast.AddDays(-1).AddHours(9),40,40);
			InsertXCharge("90417",dateLast.AddHours(15).AddMinutes(30),60,100);
			InsertXCharge("90418",dateLast.AddDays(1),25,25);
			DataTable table=XChargeTransactions.GetXChargeTransactionValidateBatchData(dateLast.AddDays(-1),dateLast);
			Assert.AreEqual(1,table.Rows.Count,"The day after the range is not in it.");
			Assert.AreEqual("90417",table.Rows[0]["BatchNum"].ToString());
			Assert.AreEqual(100,Convert.ToDouble(table.Rows[0]["Summed"]),0.001);
			Assert.AreEqual(100,Convert.ToDouble(table.Rows[0]["Total"]),0.001);
			Assert.AreEqual(0,Convert.ToDouble(table.Rows[0]["Difference"]),0.001);
		}

		[TestMethod]
		public void CareCreditErrors_AcknowledgedOnesFollowThePatient() {
			long patNum=BPayDb.CreatePatient("CareCreditA").PatNum;
			long patNumOther=BPayDb.CreatePatient("CareCreditB").PatNum;
			DateTime dateTime=new DateTime(2026,3,5,10,0,0);
			long[] arrayPatNums={ patNum,patNumOther };
			for(int i=0;i<arrayPatNums.Length;i++) {
				CareCreditWebResponse careCreditWebResponse=CareCreditWebResponseT.CreateCareCreditWebResponse(arrayPatNums[i],0,
					processingStatus:CareCreditWebStatus.ErrorAcknowledged,dateTimeStatus:dateTime,serviceType:CareCreditServiceType.Batch);
				DataCore.NonQ("UPDATE carecreditwebresponse SET DateTimeCompleted="+POut.DateT(dateTime)
					+" WHERE CareCreditWebResponseNum="+POut.Long(careCreditWebResponse.CareCreditWebResponseNum));
			}
			List<long> listPatNums=CareCreditWebResponses.GetBatchErrors(new List<long>(),dateTime.Date,dateTime.Date,true,patNum).Select(x => x.PatNum).ToList();
			CollectionAssert.AreEqual(new List<long> { patNum },listPatNums);
			listPatNums=CareCreditWebResponses.GetBatchErrors(new List<long>(),dateTime.Date,dateTime.Date,true).Select(x => x.PatNum).ToList();
			CollectionAssert.AreEquivalent(new List<long> { patNum,patNumOther },listPatNums,"Without a patient: everybody's.");
		}
	}
}
