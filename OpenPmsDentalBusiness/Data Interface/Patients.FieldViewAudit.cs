// MA-ROUTE-ROWS (docs/specs/api-patients.md, 7.1): the Audit Trail's line when staff show a masked Social Security number or birth date, for the four places that do.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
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

		private static string GetPlaceWords(PatientImports.FieldViewPlace fieldViewPlace) {
			return fieldViewPlace switch {
				PatientImports.FieldViewPlace.PatientEdit => "Patient Edit",
				PatientImports.FieldViewPlace.FamilyModule => "Family Module",
				PatientImports.FieldViewPlace.ChartModule => "Chart Module",
				_ => "Patient Select",
			};
		}
	}
}
