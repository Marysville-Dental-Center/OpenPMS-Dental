// CLAIMS-MOVE-13 (S24; docs/specs/claims-move-program.md, section 8): the pay-as-total transfer of a by-total payment whose claim has no
// procedure rows makes an unearned patient payment; its clinic is the claim's (the code used to put the claim's number there). Legacy path,
// against the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace InsuranceTests {
	[TestClass]
	public class PayAsTotalClinicDbTests {
		[TestInitialize]
		public void TestInitialize() {
			InsDb.Begin();
		}

		[TestMethod]
		public void TransferClaimsAsTotal_ClaimWithNoProcedures_TheUnearnedPaymentHasTheClaimsClinic() {
			Patient patient=PatientT.CreatePatient("PayAsTotalClinic");
			long provNum=ProviderT.CreateProvider("PT");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Synthetic Dental Co");
			Claim claim=new Claim();
			claim.PatNum=patient.PatNum;
			claim.ClaimStatus="R";
			claim.ProvBill=provNum;
			claim.ProvTreat=provNum;
			claim.ClinicNum=9001;//not a number any claim here has
			Claims.Insert(claim);
			ClaimProcT.AddInsPaidAsTotal(patient.PatNum,insuranceInfo.PriInsPlan.PlanNum,provNum,200,insuranceInfo.PriInsSub.InsSubNum,0,0,claim.ClaimNum);
			ClaimTransferResult claimTransferResult=ClaimProcs.TransferClaimsAsTotalToProcedures(new List<long> { patient.PatNum });
			PaySplit paySplit=claimTransferResult.ListPaySplitsInserted.Single();
			Payment payment=Payments.GetPayment(paySplit.PayNum);
			Assert.IsNotNull(payment);
			Assert.AreEqual(9001L,payment.ClinicNum,"The claim's clinic, not its number.");
			Assert.AreNotEqual(claim.ClaimNum,payment.ClinicNum);
			Assert.AreEqual(200,payment.PayAmt,0.001);
		}
	}
}
