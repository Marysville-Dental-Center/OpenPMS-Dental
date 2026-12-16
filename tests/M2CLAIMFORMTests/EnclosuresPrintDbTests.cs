// CLAIM-ENCLOSURES (docs/specs/claim-enclosures.md): a synthetic claim printed on the installed ADA 2024 form, read for its Enclosures box
// (box 39) as FormClaimPrint fills it. Nothing is printed and no window is shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2CLAIMFORMTests {
	[TestClass]
	public class EnclosuresPrintDbTests {
		private const string ADA_2024="ADA 2024";

		[TestInitialize]
		public void TestInitialize() {
			ClaimFormDb.Begin();
			ClaimFormDb.RefreshCaches();
		}

		///<summary>A synthetic claim on the ADA 2024 form, its attachments changed by setUp, printed: what box 39 says.</summary>
		private static string PrintEnclosures(System.Action<Claim> setUp) {
			long claimFormNum=ClaimForms.InsertInternalIfMissing(ADA_2024);
			Assert.IsTrue(claimFormNum>0,"The ADA 2024 form is built in.");
			Dc217PrintDbTests.SyntheticClaim syntheticClaim=Dc217PrintDbTests.SyntheticClaim.Create("P",1,claimFormNum);
			Claim claim=Claims.GetClaim(syntheticClaim.ClaimNum);
			setUp(claim);
			OpenPmsDentalBusiness.Crud.ClaimCrud.Update(claim);
			ClaimPrintHarness claimPrintHarness=new ClaimPrintHarness(null,syntheticClaim.ClaimNum,syntheticClaim.PatNum);
			Assert.IsTrue(claimPrintHarness.FillDisplayStrings());
			Dictionary<string,string> dict=claimPrintHarness.FillPage(0);
			Assert.IsTrue(dict.ContainsKey("IsEnclosuresAttached"),"The ADA 2024 form has box 39.");
			return dict["IsEnclosuresAttached"];
		}

		[TestMethod]
		public void NothingAttached_PrintsN() {
			Assert.AreEqual("N",PrintEnclosures(x => { }));
		}

		[TestMethod]
		public void AnImageAttachedInEditClaim_PrintsY_WithNoRadiographCount() {
			Assert.AreEqual("Y",PrintEnclosures(x => {
				ClaimAttaches.Insert(new ClaimAttach { ClaimNum=x.ClaimNum,DisplayedFileName="bitewing.png",ActualFileName=x.ClaimNum+"_bitewing.png" });
			}));
		}

		[TestMethod]
		public void AnAttachmentIdAlone_PrintsY() {
			Assert.AreEqual("Y",PrintEnclosures(x => x.AttachmentID="NEA#1234567"));
		}

		[TestMethod]
		public void ARadiographCount_PrintsY_AsBefore() {
			Assert.AreEqual("Y",PrintEnclosures(x => x.Radiographs=2));
		}
	}
}
