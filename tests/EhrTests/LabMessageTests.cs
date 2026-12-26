// A message with the results of a laboratory (EhrLabs.ProcessHl7Message): what the laboratory leaves out at the end of a segment. No database, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EhrTests {
	[TestClass]
	public class LabMessageTests {
		private const string LABORATORY="Example Laboratory^L^^^^CLIA&2.16.840.1.113883.4.7&ISO^XX^^^00D0000000";

		private static EhrLab Read(string obx,string spm="SPM|1|||119364003^Serum^SCT|||||||||||||20260302090000-0800") {
			string message=string.Join("\r\n",
				"MSH|^~\\&|Lab|Example Laboratory|||20260302110000-0800||ORU^R01^ORU_R01|1|T|2.5.1|||||||||2.16.840.1.113883.9.17",
				"PID|1||100^^^Trial&2.16.840.1.113883.19.5.9&ISO||Example^Robin",
				"ORC|RE|A7^Trial^2.16.840.1.113883.19.5.7^ISO|F7^Lab^2.16.840.1.113883.19.5.8^ISO|||||||||57422^Example^Kim^^^^^^NPI&2.16.840.1.113883.4.6&ISO^L^^^NPI",
				"OBR|1||F7^Lab^2.16.840.1.113883.19.5.8^ISO|2345-7^Glucose^LN|||20260302090000-0800|||||||||||||||20260302100000-0800|||F",
				obx,spm);
			return EhrLabs.ProcessHl7Message(message,new Patient { PatNum=5 },true).Single();
		}

		///<summary>The physician in charge of the laboratory (OBX-25) is optional in the standard.</summary>
		[TestMethod]
		public void AResultWithoutTheLaboratorysPhysician_IsKept() {
			EhrLabResult ehrLabResult=Read("OBX|1|NM|2345-7^Glucose^LN||95|mg/dL^^UCUM|70-105||||F|||20260302090000-0800|||||20260302093000-0800||||"+LABORATORY+"|1 Example St^^Salem^OR^97301")
				.ListEhrLabResults.Single();
			Assert.AreEqual(95,ehrLabResult.ObservationValueNumeric);
			Assert.AreEqual("00D0000000",ehrLabResult.PerformingOrganizationIdentifier);
			Assert.AreEqual("",ehrLabResult.MedicalDirectorID);
		}

		[TestMethod]
		public void AResultWithoutItsLaboratoryAndTheNameOfItsUnit_IsRead() {
			EhrLab ehrLab=Read("OBX|1|NM|2345-7^Glucose^LN||95|mg/dL|70-105||||F");
			Assert.AreEqual("mg/dL",ehrLab.ListEhrLabResults.Single().UnitsID);
			Assert.AreEqual("",ehrLab.ListEhrLabResults.Single().PerformingOrganizationName);
			Assert.AreEqual("119364003",ehrLab.ListEhrLabSpecimens.Single().SpecimenTypeID);
		}

		[TestMethod]
		public void AFullResult_IsReadAsBefore() {
			EhrLabResult ehrLabResult=Read("OBX|1|NM|2345-7^Glucose^LN||95|mg/dL^milligrams^UCUM|70-105||||F|||20260302090000-0800|||||20260302093000-0800||||"+LABORATORY
				+"|1 Example St^^Salem^OR^97301|1234^Example^Alex").ListEhrLabResults.Single();
			Assert.AreEqual("milligrams",ehrLabResult.UnitsText);
			Assert.AreEqual("2.16.840.1.113883.4.7",ehrLabResult.PerformingOrganizationNameAssigningAuthorityUniversalId);
			Assert.AreEqual("1234",ehrLabResult.MedicalDirectorID);
		}
	}
}
