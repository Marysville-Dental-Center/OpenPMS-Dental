// The A/R Manager's question before accounts go to collection (docs/port-notes/READS-RECALLS.md, section 8): every selected account with outstanding claims is found, not only the first, so that each of them can be
// restricted from scheduling. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class OutstandingClaimsDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//what the test saves goes to this database, as the API would save it
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		private static Patient NewPatient(string fName,long guarantor=0) {
			return PatientT.CreatePatient(lName:"Sample",fName:fName,priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv),guarantor:guarantor);
		}

		private static void AddClaim(Patient patient,string claimStatus,string claimType) {
			OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(new Claim { PatNum=patient.PatNum,ClaimStatus=claimStatus,ClaimType=claimType,DateService=DateTime.Today,DateSent=DateTime.Today });
		}

		[TestMethod]
		public void EveryAccountWithOutstandingClaims_IsFound() {
			Patient guarantorFirst=NewPatient("First");
			Patient guarantorSecond=NewPatient("Second");
			Patient guarantorCapitation=NewPatient("Capitation");
			Patient guarantorReceived=NewPatient("Received");
			Patient guarantorPreAuth=NewPatient("PreAuth");
			Patient guarantorNotAsked=NewPatient("NotAsked");
			AddClaim(guarantorFirst,"S","P");
			AddClaim(NewPatient("Child",guarantorSecond.PatNum),"W","S");//of a member of the family
			AddClaim(guarantorCapitation,"U","Cap");
			AddClaim(guarantorReceived,"R","P");
			AddClaim(guarantorPreAuth,"S","PreAuth");
			AddClaim(guarantorNotAsked,"S","P");
			Patient[] arrayPatients=new[] { guarantorFirst,guarantorSecond,guarantorCapitation,guarantorReceived,guarantorPreAuth };
			List<long> listGuarNums=Claims.GetGuarantorsWithOutstanding(arrayPatients.Select(x => x.PatNum).ToList());
			Assert.AreEqual("First,Second,Capitation",string.Join(",",arrayPatients.Where(x => listGuarNums.Contains(x.PatNum)).Select(x => x.FName)));
			Assert.AreEqual(3,listGuarNums.Count);
			Assert.AreEqual(0,Claims.GetGuarantorsWithOutstanding(new List<long>()).Count);
		}
	}
}
