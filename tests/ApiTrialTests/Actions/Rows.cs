// The rows the actions stand on, the same on both sides: names given, days counted from today.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ApiTrialTests.Actions {
	public static class Rows {
		///<summary>The Harbor Clinic of the start: clinics are on, and Edit Patient takes no new patient without one.</summary>
		public const long CLINIC=6000001;

		///<summary>PatientT gives everybody the chart number 0, which Edit Patient refuses as used twice.</summary>
		public static Patient NewPatient(string lName="Example",string fName="Robin",long guarantor=0) {
			Patient patient=PatientT.CreatePatient(lName:lName,fName:fName,phone:"(503)555-0100",clinicNum:CLINIC,birthDate:DateTime.Today.AddYears(-40),address:"1 First Street",city:"Salem",
				state:"OR",zip:"97301",guarantor:guarantor,ssn:"");
			Patient patientOld=patient.Copy();
			patient.ChartNumber="";
			Patients.Update(patient,patientOld);
			return Patients.GetPat(patient.PatNum);
		}

		///<summary>After two at once: how many lines the patient has in the Audit Trail. A save that is refused writes none, and an allowed row says so; with this, such a row does not allow that a line is
		///missing of two saves that both went through.</summary>
		public static void SayLines(TrialContext trialContext) {
			trialContext.Say("Lines in the Audit Trail",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+POut.Long(trialContext.Keys["patient"])));
		}

		///<summary>An operatory of the clinic.</summary>
		public static Operatory GetOperatory() {
			return Operatories.GetWhere(x => !x.IsHidden,true).OrderByDescending(x => x.ClinicNum==CLINIC).ThenBy(x => x.OperatoryNum).First();
		}
	}
}
