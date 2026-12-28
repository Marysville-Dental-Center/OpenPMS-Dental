// PII-MASK (docs/specs/private-fields-on-screens.md): whether a patient's birth date and Social Security number are hidden on a screen, by one rule for every screen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness {
	public partial class Patients {
		///<summary>Whether birth dates are masked on a screen: the preference masks them for all, else for a user without the right. In memory, so it can be asked for each row.
		///Paper, files and what is stored are never masked.</summary>
		public static bool IsBirthdateHidden() {
			Meth.NoCheckMiddleTierRole();
			return PrefC.GetBool(PrefName.PatientDOBMasked) || !Security.IsAuthorized(EnumPermType.PatientDOBView,true);
		}

		///<summary>The same for Social Security numbers.</summary>
		public static bool IsSsnHidden() {
			Meth.NoCheckMiddleTierRole();
			return PrefC.GetBool(PrefName.PatientSSNMasked) || !Security.IsAuthorized(EnumPermType.PatientSSNView,true);
		}

		///<summary>A birth date as a screen shows it: xx/xx/xxxx when hidden, "" when there is none.</summary>
		public static string GetBirthdateShown(DateTime birthdate) {
			Meth.NoCheckMiddleTierRole();
			return DOBFormatHelper(birthdate,IsBirthdateHidden());
		}

		///<summary>A Social Security number as a screen shows it: xxx-xx-1234 when hidden, else as it is stored.</summary>
		public static string GetSsnShown(string? ssn) {
			Meth.NoCheckMiddleTierRole();
			return IsSsnHidden() ? SSNFormatHelper(ssn??"",true) : ssn??"";
		}
	}
}
