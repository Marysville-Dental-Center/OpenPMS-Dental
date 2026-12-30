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

		///<summary>Of a text that is filled in for a patient (an e-mail, a mount's text, the prefix of claims' identifiers): the names of the fields that this user may not see, else "". Read through the
		///OpenPMS API such a field is not filled in, and never by a mask: whoever may write a text would only have to name the field to read it. A program link's texts are not meant: they go to the other
		///program whole.</summary>
		public static string GetHiddenFieldNamed(string? text) {
			Meth.NoCheckMiddleTierRole();
			if(string.IsNullOrEmpty(text) || !Api.ApiRouting.IsReadInThisBuild(Api.ApiArea.Patients)) {
				return "";
			}
			bool isBirthdate=text.Contains("[Birthdate]",StringComparison.OrdinalIgnoreCase) || text.Contains("[Birthdate_yyyyMMdd]",StringComparison.OrdinalIgnoreCase);
			bool isBirthdateNamed=isBirthdate && !Security.IsAuthorized(EnumPermType.PatientDOBView,true);
			bool isSsnNamed=text.Contains("[SSN]",StringComparison.OrdinalIgnoreCase) && !Security.IsAuthorized(EnumPermType.PatientSSNView,true);
			if(isBirthdateNamed && isSsnNamed) {
				return Lans.g("Patients","the birth date and the Social Security number");
			}
			return isBirthdateNamed ? Lans.g("Patients","the birth date") : isSsnNamed ? Lans.g("Patients","the Social Security number") : "";
		}

		///<summary>What staff read before such a text is sent or saved; "" when it names no such field.</summary>
		public static string GetHiddenFieldProblem(string? text) {
			Meth.NoCheckMiddleTierRole();
			string named=GetHiddenFieldNamed(text);
			return named=="" ? "" : Lans.g("Patients","This text names")+" "+named+Lans.g("Patients",", which you may not see. Ask somebody who may, or take it out.");
		}
	}
}
