// READS-LINKS (docs/port-notes/READS-LINKS.md): whether a folder of the Trophy bridge is another patient's. On a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class TrophyFolderDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		///<summary>_ and % counted as patterns: "S_000012" was in use because of "S0000012", so a patient's own folder was passed over.</summary>
		[TestMethod]
		public void AFolder_IsInUseByItsOwnName_NotByASimilarOne() {
			Patient patient=PatientT.CreatePatient(suffix:"Trophy",lName:"Sample",fName:"Jane");
			Patient patientOld=patient.Copy();
			patient.TrophyFolder=@"S.rvg\S0000012";
			Patients.Update(patient,patientOld);
			Assert.IsTrue(Patients.IsTrophyFolderInUse("S0000012"));
			Assert.IsTrue(Patients.IsTrophyFolderInUse("s0000012"),"Windows makes no difference.");
			Assert.IsFalse(Patients.IsTrophyFolderInUse("S_000012"));
			Assert.IsFalse(Patients.IsTrophyFolderInUse("S%12"));
			Assert.IsFalse(Patients.IsTrophyFolderInUse("S0000013"));
		}
	}
}
