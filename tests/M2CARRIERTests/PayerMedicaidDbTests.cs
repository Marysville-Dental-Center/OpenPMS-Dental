// PAYERS-ONE (docs/specs/consistency-fixes.md, section 5; docs/port-notes/PAYERS-ONE.md): Edit Payer's Medicaid payer saved to the program's
// electid rows on a scratch database (see ScratchDb), and read back as the 837 reads it (ElectIDs.IsMedicaid): a row added for an ID with none
// (the payer's name, the OpenPMS API's connection), every row of an ID changed, nothing added to clear it, the other computers signalled.
// Synthetic payer IDs ("ZP...") and names only. Skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace M2CARRIERTests {
	[TestClass]
	public class PayerMedicaidDbTests {
		private static readonly string DB_NAME=ScratchDb.NewName();
		private static string _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			try {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				ScratchDb.Create(DB_NAME);
			}
			catch(Exception ex) {
				_skipReason="Could not build the scratch database: "+ex.GetBaseException().Message;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null || Environment.GetEnvironmentVariable("M2CARRIER_TEST_KEEP_DB")=="1") {
				return;
			}
			try {
				ScratchDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//Harmless to leave behind; the name is unique to this run.
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(DB_NAME);
			Security.CurUser=new Userod { UserNum=1,UserName="payersone" };
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			DataCore.NonQ("DELETE FROM electid WHERE PayorID LIKE 'ZP%'");
			ElectIDs.RefreshCache();
		}

		private static List<ElectID> GetRows(string payerId) {
			return ElectIDs.GetDeepCopy().Where(x => x.PayorID==payerId).ToList();
		}

		[TestMethod]
		public void SaveMedicaid_AddsARowForANewId_ReadByThe837() {
			Assert.IsFalse(ElectIDs.IsMedicaid("ZP001"));
			long countSignals=long.Parse(DataCore.GetScalar("SELECT COUNT(*) FROM signalod"),CultureInfo.InvariantCulture);
			OpenPmsApiPayerList.SaveMedicaid(5,new List<string> { "ZP001" },"Example Medicaid Plan",true);
			ElectID electID=GetRows("ZP001").Single();
			Assert.IsTrue(electID.IsMedicaid);
			Assert.AreEqual("Example Medicaid Plan",electID.CarrierName);
			Assert.AreEqual(EclaimsCommBridge.OpenPmsApi,electID.CommBridge);
			Assert.IsTrue(ElectIDs.IsMedicaid("ZP001"),"The 837 marks the payer ID Medicaid.");
			Assert.IsTrue(long.Parse(DataCore.GetScalar("SELECT COUNT(*) FROM signalod"),CultureInfo.InvariantCulture)>countSignals,"The other computers are told.");
			OpenPmsApiPayerList.SaveMedicaid(5,new List<string> { "ZP001" },"Example Medicaid Plan",false);
			Assert.IsFalse(ElectIDs.IsMedicaid("ZP001"));
			Assert.AreEqual(1,GetRows("ZP001").Count,"Cleared in its row; nothing added or deleted.");
		}

		[TestMethod]
		public void SaveMedicaid_ChangesEveryRowOfTheId_NoRowAddedToClear() {
			ElectIDs.Insert(new ElectID { PayorID="ZP100",CarrierName="Alpha Example",IsMedicaid=false,ProviderTypes="",Comments="Kept",
				CommBridge=EclaimsCommBridge.ClaimConnect,Attributes="0,1" });
			ElectIDs.Insert(new ElectID { PayorID="ZP100",CarrierName="Beta Example",IsMedicaid=false,ProviderTypes="",Comments="",
				CommBridge=EclaimsCommBridge.None,Attributes="" });
			OpenPmsApiPayerList.SaveMedicaid(6,new List<string> { "ZP100","ZP101" },"Example Mutual",false);
			Assert.AreEqual(0,GetRows("ZP101").Count,"Not Medicaid needs no row.");
			OpenPmsApiPayerList.SaveMedicaid(6,new List<string> { "ZP100" },"Example Mutual",true);
			List<ElectID> listRows=GetRows("ZP100");
			Assert.AreEqual(2,listRows.Count);
			Assert.IsTrue(listRows.All(x => x.IsMedicaid),"Every row of the ID, whichever the 837 reads first.");
			ElectID electIDAlpha=listRows.Single(x => x.CarrierName=="Alpha Example");
			Assert.AreEqual(EclaimsCommBridge.ClaimConnect,electIDAlpha.CommBridge,"Only IsMedicaid changes.");
			Assert.AreEqual("Kept",electIDAlpha.Comments);
			Assert.AreEqual("0,1",electIDAlpha.Attributes);
			Assert.IsTrue(ElectIDs.IsMedicaid("ZP100"));
		}
	}
}
