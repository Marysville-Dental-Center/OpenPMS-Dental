// PII-MASK (docs/specs/private-fields-on-screens.md): an Audit Trail entry's text as a screen shows it. What is stored stays as it is.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	public static class AuditTrailText {
		//The wordings: "Patient birthdate changed from 'x' to 'y'" (Patients.GetBirthdateChangeLogText and the OpenPMS API), "Birthdate changed from 'x' to 'y'" (an imported form or
		//eForm, by the program or the API), "SSN changed from 'x' to 'y'" (imported forms before 2026-12-22, where the step that removed the numbers has not run).
		private static readonly Regex _regexBirthdate=new Regex(@"(?<=\bbirth ?date changed from ')([^'\r\n]*)(' to ')([^'\r\n]*)(?=')",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		private static readonly Regex _regexSsn=new Regex(@"(?<=\bSSN changed from ')([^'\r\n]*)(' to ')([^'\r\n]*)(?=')",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

		///<summary>The entry's text for this user: birth dates and Social Security numbers masked without the right to see them. The preferences that mask them for everybody do not
		///count here, as there is no View. A User Query's text is shown as it is.</summary>
		public static string GetShown(SecurityLog securityLog) {
			return GetShown(securityLog.PermType.ToString(),securityLog.LogText);
		}

		///<summary>permName: the name of the entry's permission (EnumPermType), or one that only the OpenPMS API knows.</summary>
		public static string GetShown(string permName,string? logText) {
			if(permName==nameof(EnumPermType.UserQuery)) {
				return logText??"";
			}
			return GetShown(logText,!Security.IsAuthorized(EnumPermType.PatientDOBView,true),!Security.IsAuthorized(EnumPermType.PatientSSNView,true));
		}

		public static string GetShown(string? logText,bool isBirthdateHidden,bool isSsnHidden) {
			string text=logText??"";
			if(isBirthdateHidden) {
				text=_regexBirthdate.Replace(text,x => MaskDigits(x.Groups[1].Value)+x.Groups[2].Value+MaskDigits(x.Groups[3].Value));
			}
			if(isSsnHidden) {
				text=_regexSsn.Replace(text,x => MaskSsn(x.Groups[1].Value)+x.Groups[2].Value+MaskSsn(x.Groups[3].Value));
			}
			return text;
		}

		///<summary>One that is masked already, as the OpenPMS API answers it, stays as it is.</summary>
		private static string MaskSsn(string ssn) {
			return Patients.IsSSNMasked(ssn) ? ssn : Patients.SSNFormatHelper(ssn,true);
		}

		///<summary>As Patients.DOBFormatHelper, for a date that is a text already, in whatever format.</summary>
		public static string MaskDigits(string text) {
			return Regex.Replace(text,"[0-9]","x");
		}
	}
}
