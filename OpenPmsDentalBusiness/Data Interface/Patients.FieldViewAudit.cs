// MA-ROUTE-ROWS (docs/specs/api-patients.md, 7.1): the Audit Trail's line when staff show a masked Social Security number or birth date, for each place that does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness {
	public partial class Patients {
		///<summary>Call before the number is shown: with the patients area saved through the OpenPMS API it throws ApiException when the line cannot be written, and the
		///number stays masked.</summary>
		public static void LogSsnView(long patNum,PatientImports.FieldViewPlace fieldViewPlace) {
			Meth.NoCheckMiddleTierRole();
			if(PatientCalls.IsRouted()) {
				PatientImports.LogFieldView(patNum,isSsn:true,fieldViewPlace);
				return;
			}
			string number=CultureInfo.CurrentCulture.Name.EndsWith("CA") ? "Social Insurance Number" : "Social Security Number";//Canadian. en-CA or fr-CA
			SecurityLogs.MakeLogEntry(EnumPermType.PatientSSNView,patNum,number+" unmasked in "+GetPlaceWords(fieldViewPlace));
		}

		///<summary>The same for a birth date.</summary>
		public static void LogBirthdateView(long patNum,PatientImports.FieldViewPlace fieldViewPlace) {
			Meth.NoCheckMiddleTierRole();
			if(PatientCalls.IsRouted()) {
				PatientImports.LogFieldView(patNum,isSsn:false,fieldViewPlace);
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.PatientDOBView,patNum,"Date of birth unmasked in "+GetPlaceWords(fieldViewPlace));
		}

		///<summary>READS-S3: writes the line and answers the number as it is stored. ssn: what this computer has, which is all while the patients are read from the database; through the OpenPMS API it
		///has a mask, and the API answers the number with the line. Throws as LogSsnView.</summary>
		///<param name="referralNum">For a place of Edit Referral, whose source has a number of its own.</param>
		public static string ViewSsn(long patNum,string ssn,PatientImports.FieldViewPlace fieldViewPlace,long referralNum=0) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {
				return PatientImports.ShowField(patNum,isSsn:true,fieldViewPlace,referralNum).SSN??"";
			}
			LogSsnView(patNum,fieldViewPlace);
			return ssn;
		}

		///<summary>The same for a birth date.</summary>
		public static DateTime ViewBirthdate(long patNum,DateTime birthdate,PatientImports.FieldViewPlace fieldViewPlace) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {
				return PatientImports.ShowField(patNum,isSsn:false,fieldViewPlace).Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
			}
			LogBirthdateView(patNum,fieldViewPlace);
			return birthdate;
		}

		private static string GetPlaceWords(PatientImports.FieldViewPlace fieldViewPlace) {
			return fieldViewPlace switch {
				PatientImports.FieldViewPlace.PatientEdit => "Patient Edit",
				PatientImports.FieldViewPlace.FamilyModule => "Family Module",
				PatientImports.FieldViewPlace.ChartModule => "Chart Module",
				PatientImports.FieldViewPlace.PatientSelect => "Patient Select",
				PatientImports.FieldViewPlace.AppointmentEdit => "Edit Appointment",
				PatientImports.FieldViewPlace.InsVerificationList => "Insurance Verification List",
				PatientImports.FieldViewPlace.FormImport => "Import Form",
				PatientImports.FieldViewPlace.AdvertisingPatientList => "Advertising Patient List",
				PatientImports.FieldViewPlace.MedLabEdit => "MedLab Edit",
				PatientImports.FieldViewPlace.Infobutton => "Infobutton",
				PatientImports.FieldViewPlace.ScreeningEdit => "Edit Screening",
				PatientImports.FieldViewPlace.CloneAdd => "Add Clone",
				PatientImports.FieldViewPlace.ReferralEdit => "Edit Referral",
				PatientImports.FieldViewPlace.PatientEmailShared => "Patients Sharing an E-mail Address",
				PatientImports.FieldViewPlace.PatientStatusTool => "Patient Status Setter",
				PatientImports.FieldViewPlace.EhrPatientList => "EHR Patient List",
				_ => throw new ArgumentOutOfRangeException(nameof(fieldViewPlace)),
			};
		}
	}
}
