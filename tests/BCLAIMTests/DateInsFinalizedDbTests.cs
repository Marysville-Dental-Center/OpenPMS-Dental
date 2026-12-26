// The date an insurance payment was finalized (claimproc.DateInsFinalized) on rows of earlier versions, whose empty date is 0000-00-00 or NULL: it was only written over 0001-01-01.
// Synthetic patients, carriers and made-up procedure codes only, in this suite's scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BCLAIMTests {
	[TestClass]
	public class DateInsFinalizedDbTests {
		private const string MODE_OLD="SET SESSION sql_mode=''; ";//an earlier version wrote them without the checks of today

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
		}

		///<summary>A received row of a claim. dateStored: as SQL. A column that takes no NULL is let take it for the test, as in an old database.</summary>
		private static ClaimProc NewRow(string dateStored,double insPayAmt,out Claim claim) {
			ClaimScenario scenario=ClaimScenario.Create("Z9771");
			claim=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"R",scenario.Procedure_.ProcDate);
			ClaimProc claimProc=BClaimDb.CreateClaimProc(scenario.Procedure_,scenario.PlanDental,scenario.InsSubNumDental,claim.ClaimNum,ClaimProcStatus.Received);
			DataCore.NonQ(MODE_OLD+"UPDATE claimproc SET InsPayAmt="+POut.Double(insPayAmt)+",DateInsFinalized="+dateStored+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			return claimProc;
		}

		private static string GetDate(ClaimProc claimProc) {
			return DataCore.GetScalar("SELECT IFNULL(DATE_FORMAT(DateInsFinalized,'%Y-%m-%d'),'NULL') FROM claimproc WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
		}

		private static void AssertWritten(Action<Claim,long> action) {
			string columnType=DataCore.GetScalar("SELECT COLUMN_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='"+BClaimDb.DbName+"' AND TABLE_NAME='claimproc' AND COLUMN_NAME='DateInsFinalized'");
			DataCore.NonQ(MODE_OLD+"ALTER TABLE claimproc MODIFY DateInsFinalized "+columnType+" NULL DEFAULT '0001-01-01'");
			try {
				string today=DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
				foreach((string stored,string expected) in new[] { ("'0001-01-01'",today),("'0000-00-00'",today),("NULL",today),("'2020-02-03'","2020-02-03") }) {
					ClaimProc claimProc=NewRow(stored,50,out Claim claim);
					ClaimPayment claimPayment=ClaimPaymentT.CreateClaimPayment(DateTime.Today,50,"4417","","","Example Carrier",DateTime.Today,0,0,0);
					action(claim,claimPayment.ClaimPaymentNum);
					Assert.AreEqual(expected,GetDate(claimProc),"stored as "+stored);
				}
			}
			finally {
				DataCore.NonQ(MODE_OLD+"UPDATE claimproc SET DateInsFinalized='0001-01-01' WHERE DateInsFinalized IS NULL");
				DataCore.NonQ(MODE_OLD+"ALTER TABLE claimproc MODIFY DateInsFinalized "+columnType+" NOT NULL DEFAULT '0001-01-01'");
			}
		}

		[TestMethod]
		public void AttachToPayment_WritesTheDateOverEveryEmptyOne() {
			AssertWritten((claim,claimPaymentNum) => ClaimProcs.AttachToPayment(claim.ClaimNum,claimPaymentNum,DateTime.Today,1));
		}

		[TestMethod]
		public void DateInsFinalizedHelper_WritesTheDateOverEveryEmptyOne() {
			AssertWritten((claim,claimPaymentNum) => {
				DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+POut.Long(claimPaymentNum)+" WHERE ClaimNum="+POut.Long(claim.ClaimNum));
				ClaimProcs.DateInsFinalizedHelper(claimPaymentNum,DateTime.MinValue);
			});
		}
	}
}
