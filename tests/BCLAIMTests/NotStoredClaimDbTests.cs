// Claims whose check, or whose secondary claim, failed (SILENT-READS; docs/port-notes/SILENT-READS.md): a failed question is no answer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.VendorDirect.Eds;

namespace BCLAIMTests {
	[TestClass]
	public class NotStoredClaimDbTests {
		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
		}

		///<summary>Before, the claim was taken for one without errors, and could be sent.</summary>
		[TestMethod]
		public void EdsChecks_ThatCannotReadTheClaim_KeepItFromBeingSent() {
			ClaimSendQueueItem queueItem=new ClaimSendQueueItem { ClaimNum=1,MissingData="",Warnings="" };
			DataCore.NonQ("RENAME TABLE claim TO claim_notstored");
			try {
				EdsClaimValidation.AddLocalChecksToQueueItem(new Clearinghouse { CommBridge=EclaimsCommBridge.EDS },queueItem);
			}
			finally {
				DataCore.NonQ("RENAME TABLE claim_notstored TO claim");
			}
			Assert.AreEqual("EDS: The claim could not be checked. Try again.",queueItem.MissingData);
			Assert.AreEqual("",queueItem.Warnings);
		}

		///<summary>Before, a secondary claim that was stored without its procedures was sent.</summary>
		[TestMethod]
		public void ASecondaryClaim_ThatWasStoredOnlyInPart_IsNotSent() {
			Claim claim=new Claim();
			Assert.IsNull(Canadian.TryCreateSecondaryClaim(claim,7,isAutomatic:true,hasAnswer:true,x => {
				x.ClaimNum=8;//stored, and then the database fails
				throw new InvalidOperationException("refused by the test");
			}));
			Assert.AreSame(claim,Canadian.TryCreateSecondaryClaim(claim,7,isAutomatic:true,hasAnswer:false,x => x));
		}
	}
}
