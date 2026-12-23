// Merging two providers and the claims' referring provider, which is a referral (docs/specs/api-patients.md, section 9, bug 43). A scratch database, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ProviderMergeDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		[TestMethod]
		public void Merge_ChangesTheClaimsProviders_NeverTheirReferral() {
			Patient patient=PatientT.CreatePatient(suffix:"Merge",lName:"Sample",fName:"Jane");
			long provNumFrom=ProviderT.CreateProvider("MergeFrom");
			long provNumInto=ProviderT.CreateProvider("MergeInto");
			//The referral of this claim has, by chance, the number of the provider that goes.
			Claim claim=new Claim { PatNum=patient.PatNum,ClaimStatus="S",ClaimType="P",ProvTreat=provNumFrom,ProvBill=provNumFrom,ReferringProv=provNumFrom };
			claim.ClaimNum=OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(claim);
			Providers.Merge(provNumFrom,provNumInto);
			Claim claimDb=OpenPmsDentalBusiness.Crud.ClaimCrud.SelectOne(claim.ClaimNum);
			Assert.AreEqual(provNumInto,claimDb.ProvTreat);
			Assert.AreEqual(provNumInto,claimDb.ProvBill);
			Assert.AreEqual(provNumFrom,claimDb.ReferringProv,"The claim's referral is still the same one.");
		}

		[TestMethod]
		public void IsAnother_ByNpi_WhateverTheNumbersOfTheRows() {
			Referral referral=new Referral { ReferralNum=5,NationalProvID="1234567893" };
			Assert.IsTrue(ClaimReferring.IsAnother(referral,new Provider { ProvNum=5,NationalProvID="1245319599" }),"The same row number is chance.");
			Assert.IsFalse(ClaimReferring.IsAnother(referral,new Provider { ProvNum=9,NationalProvID="1234567893" }));
			Assert.IsTrue(ClaimReferring.IsAnother(new Referral { ReferralNum=5 },new Provider { ProvNum=5,NationalProvID="1245319599" }));
			Assert.IsTrue(ClaimReferring.IsAnother(null,null),"No referral: the segment's writer leaves it out itself.");
		}
	}
}
