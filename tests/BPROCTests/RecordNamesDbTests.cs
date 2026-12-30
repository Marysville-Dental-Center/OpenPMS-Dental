// NAMES-2 (docs/specs/record-names-2.md, section 3): names of records that the reader made wrong or without a part: a procedure for a quadrant, an arch or a sextant, a payment plan, a clinic. On a scratch
// database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RecordNamesDbTests {
		private static readonly DateTime _date=new DateTime(2026,6,30);

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		private static string GetName(RecordKind recordKind,long num) {
			return RecordNameReader.Read(new[] { (recordKind,num) }).Get(recordKind,num)!.Full;
		}

		///<summary>UL was tidied like the surfaces of a tooth and shown as L, and a sextant was left out.</summary>
		[TestMethod]
		[DataRow("ZNMQ1",TreatmentArea.Quad,"","UL","ZNMQ1 UL, 6/30/2026")]
		[DataRow("ZNMX1",TreatmentArea.Sextant,"","3","ZNMX1 3, 6/30/2026")]
		[DataRow("ZNMA1",TreatmentArea.Arch,"","U","ZNMA1 U, 6/30/2026")]
		[DataRow("ZNMS1",TreatmentArea.Surf,"30","DOM","ZNMS1 #30 MOD, 6/30/2026")]
		public void AProcedure_HasItsAreaAsItIsStored_AndTheSurfacesInTheirOrder(string procCode,TreatmentArea treatmentArea,string toothNum,string surf,string expected) {
			Patient patient=PatientT.CreatePatient(suffix:"Names",lName:"Sample",fName:"Jane");
			ProcedureCodeT.CreateProcCode(procCode,treatmentArea:treatmentArea);
			Procedure procedure=ProcedureT.CreateProcedure(patient,procCode,ProcStat.TP,toothNum,50,_date,surf:surf);
			Assert.AreEqual(expected,RecordNameReader.ReadProcedureTexts(new[] { procedure.ProcNum })![procedure.ProcNum]);
			StringAssert.StartsWith(GetName(RecordKind.Procedure,procedure.ProcNum),"the procedure "+expected+", Sample");
		}

		[TestMethod]
		public void APaymentPlan_HasItsAmount_BehindTheDate() {
			Patient patient=PatientT.CreatePatient(suffix:"Names",lName:"Sample",fName:"Jane");
			PayPlan payPlan=PayPlanT.CreatePayPlan(patient.PatNum,1200,600,_date,patient.PriProv);
			string name=GetName(RecordKind.PayPlan,payPlan.PayPlanNum);
			StringAssert.StartsWith(name,"the payment plan of Sample");
			StringAssert.EndsWith(name,", 6/30/2026, $1,200.00");
		}

		[TestMethod]
		public void AClinicWithoutAnAbbreviation_IsNamedByItsDescription() {
			Clinic clinic=ClinicT.CreateClinic("Sample North");
			Assert.AreEqual("Sample North",GetName(RecordKind.Clinic,clinic.ClinicNum));
			clinic.Abbr="";
			clinic.Description="Sample North Side";
			Clinics.Update(clinic);
			Clinics.RefreshCache();
			Assert.AreEqual("Sample North Side",GetName(RecordKind.Clinic,clinic.ClinicNum));
		}
	}
}
