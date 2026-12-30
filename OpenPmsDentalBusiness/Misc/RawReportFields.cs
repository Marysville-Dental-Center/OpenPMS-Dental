// PII-MASK (docs/specs/private-fields-on-screens.md): the fields staff choose for a report's columns and conditions (Patients - Raw, Referrals - Raw, the reports of the Recall and Confirmation lists). The fields a user may not see aren't offered.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	public static class RawReportFields {
		///<summary>By the name in the window's lists. A birthday comes from the birth date. An age is shown on every screen, so it stays.</summary>
		private static readonly Dictionary<string,EnumPermType> _dictPermissions=new Dictionary<string,EnumPermType>(StringComparer.OrdinalIgnoreCase) {
			["Birthdate"]=EnumPermType.PatientDOBView,
			["Birthday"]=EnumPermType.PatientDOBView,
			["SSN"]=EnumPermType.PatientSSNView,
		};
		///<summary>The condition on an age, up to its comparison. A birth date before 1880 is no date, as in RawReportConditions, so there is no age. The only place where the SQL of a report may name the birth date for a user who may not see it.</summary>
		public const string SQL_AGE="IF(patient.Birthdate >= '1880-01-01',TIMESTAMPDIFF(YEAR, patient.Birthdate,CURDATE()) ";
		///<summary>What stands in quotes is a value, no field. A quote inside is written \' or ''.</summary>
		private static readonly Regex _regexQuoted=new Regex(@"'(?:[^'\\]|\\.|'')*'",RegexOptions.Singleline);
		private static readonly Regex _regexField=new Regex(@"\b(?:Birthdate|SSN)\b",RegexOptions.IgnoreCase);

		///<summary>Whether this user may choose the field.</summary>
		public static bool IsOffered(string field) {
			return !_dictPermissions.TryGetValue(field,out EnumPermType permType) || Security.IsAuthorized(permType,true);
		}

		///<summary>The report's SQL, however it came about. False, after a message that names the permission, when it shows, compares or sorts by a field this user may not see.</summary>
		public static bool IsAllowed(string sql) {
			foreach(Match match in _regexField.Matches(_regexQuoted.Replace((sql??"").Replace(SQL_AGE,""),"''"))) {
				if(!Security.IsAuthorized(_dictPermissions[match.Value])) {
					return false;
				}
			}
			return true;
		}
	}
}
