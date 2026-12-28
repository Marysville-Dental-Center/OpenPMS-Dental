// The patient whose claim it is, for the windows that attach images to a claim: the Account lists the claims of the whole family, so this is not
// always the patient it is open for. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class PatientOfClaimDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		[TestMethod]
		public void ClaimOfAnotherFamilyMember_GetsItsOwnPatient() {
			string suffix=Guid.NewGuid().ToString("N").Substring(0,8);
			Patient patientShown=PatientT.CreatePatient(suffix,lName:"Claimtest",fName:"Shown");
			Patient patientOther=PatientT.CreatePatient(suffix,lName:"Claimtest",fName:"Other",guarantor:patientShown.PatNum);
			Claim claim=new Claim { PatNum=patientOther.PatNum };
			Assert.AreEqual(patientOther.PatNum,ClaimL.GetPatientOfClaim(claim,patientShown).PatNum);
			Assert.AreEqual(patientOther.PatNum,ClaimL.GetPatientOfClaim(claim,null).PatNum);
			claim.PatNum=patientShown.PatNum;
			Assert.AreSame(patientShown,ClaimL.GetPatientOfClaim(claim,patientShown));
		}
	}
}
