// CLAIM-ENCLOSURES (docs/specs/claim-enclosures.md): the rule of the claim form's Enclosures box, without a database or a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2CLAIMFORMTests {
	[TestClass]
	public class ClaimEnclosuresTests {
		private static Claim NewClaim() {
			return new Claim { AttachedFlags="",AttachmentID="" };
		}

		private static List<ClaimAttach> OneImage() {
			return new List<ClaimAttach> { new ClaimAttach { DisplayedFileName="bitewing.png",ActualFileName="1_bitewing.png" } };
		}

		[TestMethod]
		public void NothingAttached_IsN() {
			Assert.IsFalse(ClaimEnclosures.IsAttached(NewClaim(),null));
			Assert.IsFalse(ClaimEnclosures.IsAttached(NewClaim(),new List<ClaimAttach>()));
		}

		[TestMethod]
		public void AnImageInTheList_IsY_WithNoCountTyped() {
			Assert.IsTrue(ClaimEnclosures.IsAttached(NewClaim(),OneImage()));
		}

		[TestMethod]
		public void AnAttachmentId_IsY() {
			Claim claim=NewClaim();
			claim.AttachmentID="NEA#1234567";
			Assert.IsTrue(ClaimEnclosures.IsAttached(claim,null));
			claim.AttachmentID="   ";
			Assert.IsFalse(ClaimEnclosures.IsAttached(claim,null),"A blank ID is no ID.");
			claim.AttachmentID=null;
			Assert.IsFalse(ClaimEnclosures.IsAttached(claim,null));
		}

		[TestMethod]
		public void OpenDentalsCountsAndBoxes_StillY() {
			Claim claim=NewClaim();
			claim.Radiographs=2;
			Assert.IsTrue(ClaimEnclosures.IsAttached(claim,null));
			claim=NewClaim();
			claim.AttachedImages=1;
			Assert.IsTrue(ClaimEnclosures.IsAttached(claim,null));
			claim=NewClaim();
			claim.AttachedModels=1;
			Assert.IsTrue(ClaimEnclosures.IsAttached(claim,null));
		}

		[TestMethod]
		[DataRow("EoB")]
		[DataRow("Note")]
		[DataRow("Perio")]
		[DataRow("Misc")]
		[DataRow("Mail,Misc")]
		public void ABoxTicked_IsY(string flags) {
			Claim claim=NewClaim();
			claim.AttachedFlags=flags;
			Assert.IsTrue(ClaimEnclosures.HasCountOrBox(claim));
			Assert.IsTrue(ClaimEnclosures.IsAttached(claim,null));
		}

		[TestMethod]
		[DataRow("Mail")]
		[DataRow("Elect")]
		[DataRow("Mail,Submitted")]
		[DataRow("Unsup")]
		[DataRow((string)null)]
		public void ByMailOrElectronicallyAlone_IsN(string flags) {
			Claim claim=NewClaim();
			claim.AttachedFlags=flags;
			Assert.IsFalse(ClaimEnclosures.HasCountOrBox(claim));
			Assert.IsFalse(ClaimEnclosures.IsAttached(claim,null));
		}
	}
}
