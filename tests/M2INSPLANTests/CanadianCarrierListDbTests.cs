// BUGS-INSURANCE-5 (docs/port-notes/BUGS-INSURANCE-5.md): the Canadian carrier list (n-cpl.json) with carriers that lack an address, versions or a name, on the scratch database.
// The list is made here; no program is asked for it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using OpenPmsDentalBusiness;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class CanadianCarrierListDbTests {
		private const ItransImportFields ALL=ItransImportFields.Phone|ItransImportFields.Address|ItransImportFields.Name|ItransImportFields.AddMissing;
		private const string LAST="{\"Name\":{\"En\":\"Example Last\",\"Fr\":\"Exemple Dernier\"},\"Bin\":\"900009\",\"Versions\":[\"02\",\"04\"],\"Claim_11\":\"Y\",\"Address\":[{\"Street1\":\"9 Test St\","
			+"\"City\":\"Sampletown\",\"Province\":\"ON\",\"Postal_Code\":\"A1A 1A1\"}]}";

		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
			DataCore.NonQ("DELETE FROM carrier WHERE ElectID LIKE '9000%' OR (IsCDA=1 AND ElectID='')");
			Carriers.RefreshCache();
		}

		private static int Import(string carriers,ItransImportFields itransImportFields=ALL) {
			ItransNCpl itransNCpl=JsonConvert.DeserializeObject<ItransNCpl>("{\"Carriers\":["+carriers+"]}")!;
			int countFailed=ItransNCpl.UpdateCarriersFromJsonList(itransNCpl,isAutomatic:false,itransImportFields);
			Carriers.RefreshCache();
			return countFailed;
		}

		///<summary>SILENT-READS: before, "Done." whatever failed, and a list that was imported only in part was not imported again.</summary>
		[TestMethod]
		public void ACarrierThatCannotBeSaved_IsCounted_AndTheOthersGoOn() {
			Insert("900002");
			foreach(string what in new[] { "INSERT","UPDATE" }) {
				DataCore.NonQ("CREATE TRIGGER notstoredcarrier"+what+" BEFORE "+what+" ON carrier FOR EACH ROW BEGIN IF NEW.ElectID IN ('900001','900002') THEN SIGNAL SQLSTATE '45000' "
					+"SET MESSAGE_TEXT='refused by the test'; END IF; END");
			}
			const string TWO="{\"Bin\":\"900001\",\"Name\":{\"En\":\"Example One\",\"Fr\":\"Exemple Un\"},\"Versions\":[\"04\"]},"
				+"{\"Bin\":\"900002\",\"Name\":{\"En\":\"Stored Name\",\"Fr\":\"\"},\"Versions\":[\"04\"]},";
			try {
				Assert.AreEqual(2,Import(TWO+LAST));
			}
			finally {
				DataCore.NonQ("DROP TRIGGER notstoredcarrierINSERT");
				DataCore.NonQ("DROP TRIGGER notstoredcarrierUPDATE");
			}
			AssertTheLastIsThere();
			Assert.AreEqual(0,Import(TWO+LAST));
		}

		private static Carrier Insert(string electID) {
			Carrier carrier=new Carrier { CarrierName="Stored Name",ElectID=electID,IsCDA=true,CDAnetVersion="02",City="Oldtown",CanadianSupportedTypes=CanSupTransTypes.ClaimReversal_02 };
			Carriers.Insert(carrier);
			Carriers.RefreshCache();
			return carrier;
		}

		private static string Show(Carrier carrier) {
			return string.Join("|",carrier.CarrierName,carrier.Address,carrier.City,carrier.CDAnetVersion);
		}

		private static string ShowOnly(string electID) {
			return Show(Carriers.GetAllByElectId(electID).Single());
		}

		private static void AssertTheLastIsThere() {
			Assert.AreEqual("Example Last|9 Test St|Sampletown|04",ShowOnly("900009"),"The rest of the file goes on.");
		}

		[TestMethod]
		[DataRow("{\"Bin\":\"900001\",\"Name\":{\"En\":\"Example One\",\"Fr\":\"Exemple Un\"},\"Versions\":[\"04\"]}","Example One|||04",DisplayName="A new one without an address")]
		[DataRow("{\"Bin\":\"900001\",\"Name\":{\"En\":\"Example One\",\"Fr\":\"Exemple Un\"},\"Versions\":[\"04\"],\"Address\":[null]}","Example One|||04",DisplayName="A new one with an empty address")]
		[DataRow("{\"Bin\":\"900001\",\"Name\":{\"En\":\"Example One\",\"Fr\":\"Exemple Un\"},\"Address\":[]}","Example One|||",DisplayName="A new one without versions")]
		[DataRow("{\"Bin\":\"900001\",\"Name\":{\"En\":\"Example One\",\"Fr\":\"Exemple Un\"},\"Versions\":[],\"Address\":[]}","Example One|||",DisplayName="A new one with an empty list of versions")]
		[DataRow("{\"Bin\":\"900001\",\"Name\":{\"En\":\"Example One\",\"Fr\":\"Exemple Un\"},\"Versions\":[\"new\",\"123\",\"-4\",null,\"02\"],\"Address\":[]}","Example One|||02",DisplayName="A new one with versions that are none")]
		public void ANewCarrier_IsAdded_WithoutWhatTheFileLacks(string carrier,string expected) {
			Import(carrier+","+LAST);
			Assert.AreEqual(expected,ShowOnly("900001"));
			AssertTheLastIsThere();
		}

		///<summary>With the names of another carrier of the same ElectID stored, the French name is asked for.</summary>
		[TestMethod]
		public void ANewCarrier_WithoutAFrenchName_IsAdded() {
			Insert("900001");
			Import("{\"Bin\":\"900001\",\"Name\":{\"En\":\"Example One\"},\"Versions\":[\"04\"],\"Address\":[]},"+LAST,ItransImportFields.AddMissing);
			CollectionAssert.AreEquivalent(new[] { "Example One|||04","Stored Name||Oldtown|04" },Carriers.GetAllByElectId("900001").Select(Show).ToList());
			AssertTheLastIsThere();
		}

		[TestMethod]
		public void AStoredCarrier_KeepsWhatTheFileLacks() {
			Insert("900001");
			Insert("900002");
			Import("{\"Bin\":\"900001\",\"Claim_11\":\"Y\"},{\"Bin\":\"900002\",\"Name\":{\"Fr\":\"Exemple Deux\"},\"Address\":[{\"Attention\":\"Claims\"}],\"Versions\":[]},"+LAST);
			Assert.AreEqual("Stored Name||Oldtown|02",ShowOnly("900001"));
			Assert.AreEqual("Stored Name||Oldtown|02",ShowOnly("900002"));
			Assert.AreEqual(CanSupTransTypes.ClaimAckEmbedded_11e,Carriers.GetAllByElectId("900001").Single().CanadianSupportedTypes,"What the file does have is taken.");
			AssertTheLastIsThere();
		}

		///<summary>One without an ElectID was taken for every Canadian carrier that has none.</summary>
		[TestMethod]
		public void ACarrierWithoutAnElectID_OrAnEmptyOne_IsPassedOver() {
			Carrier carrier=Insert("");
			Import("null,{\"Name\":{\"En\":\"Example None\",\"Fr\":\"\"},\"Versions\":[\"04\"],\"Address\":[]},{\"Bin\":\"\",\"Name\":{\"En\":\"Example None\",\"Fr\":\"\"},\"Versions\":[\"04\"],\"Address\":[]},"+LAST);
			Assert.AreEqual("Stored Name||Oldtown|02",Show(Carriers.GetCarrier(carrier.CarrierNum)));
			Assert.AreEqual(0,Count("carrier WHERE CarrierName='Example None'"));
			AssertTheLastIsThere();
		}

		///<summary>A transaction type that is null is one that the carrier does not say anything about; a network that is null is none.</summary>
		[TestMethod]
		public void NullsInTheFile_AreAsIfLeftOut() {
			Import("{\"Bin\":\"900001\",\"Name\":{\"En\":\"Example One\",\"Fr\":\"Exemple Un\"},\"Versions\":[\"04\"],\"Address\":[],\"Claim_11\":null,\"Claim_21\":\"Y\",\"Network\":[null]},"+LAST);
			Assert.AreEqual(CanSupTransTypes.ClaimEobEmbedded_21e,Carriers.GetAllByElectId("900001").Single().CanadianSupportedTypes);
			AssertTheLastIsThere();
		}

		[TestMethod]
		public void TextsThatAreTooLong_AreCutAsTheColumnStoresThem() {
			string longText=new string('x',5000);
			Import("{\"Bin\":\"900001\",\"Name\":{\"En\":\""+longText+"\",\"Fr\":\"\"},\"Versions\":[\"04\"],\"Address\":[{\"Street1\":\""+longText+"\",\"City\":\""+longText+"\"}]},"+LAST);
			Carrier carrier=Carriers.GetAllByElectId("900001").Single();
			Assert.AreEqual(ColumnWidths.Get<Carrier>(nameof(Carrier.CarrierName)).Max,carrier.CarrierName.Length);
			Assert.AreEqual(ColumnWidths.Get<Carrier>(nameof(Carrier.City)).Max,carrier.City.Length);
			AssertTheLastIsThere();
		}

		[TestMethod]
		public void AWholeCarrier_IsTakenAsBefore() {
			Insert("900009");
			Import(LAST,ItransImportFields.Address|ItransImportFields.Name);
			Assert.AreEqual("Example Last|9 Test St|Sampletown|04",ShowOnly("900009"));
			Assert.AreEqual(CanSupTransTypes.ClaimAckEmbedded_11e,Carriers.GetAllByElectId("900009").Single().CanadianSupportedTypes);
		}
	}
}
