// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the age on a day for a user who may not see the birth date. The API tells the age beside the patient, so nothing else is asked, least of all a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class PatientAges {
		///<summary>The youngest and the oldest that the patient can have been on the day, in whole years as Vitalsigns.GetAgeOnDateTaken counts them; -1 before birth. The same age twice when the birth date is told, and
		///when the day is the one for which the API counted the age; on another day a birthday may lie between, which nobody knows then. (-1,-1) for somebody without a birth date. Null: neither is told.</summary>
		public static (int youngest,int oldest)? GetOnDay(DbPatient patient,DateTime day) {
			if(patient.IsBirthdateTold) {
				int age=Vitalsigns.GetAgeOnDateTaken(patient.Birthdate,day);
				return (age,age);
			}
			if(patient.AgeTold==null) {
				return null;
			}
			//The API counts to the day on which the patient died, else to today.
			DateTime dayTold=patient.DateTimeDeceased.Year<1880 ? PracticeClock.GetNow().Date : patient.DateTimeDeceased.Date;
			DateTime birthdateLast=dayTold.AddYears(-patient.AgeTold.Value);
			DateTime birthdateFirst=dayTold.AddYears(-patient.AgeTold.Value-1).AddDays(1);
			return (Vitalsigns.GetAgeOnDateTaken(birthdateLast,day),Vitalsigns.GetAgeOnDateTaken(birthdateFirst,day));
		}
	}
}
