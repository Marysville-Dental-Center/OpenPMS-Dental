// Select Patient sorted by a column header (docs/specs/patient-select-sort.md; package PATSELECT-SORT; owner, 2026-12-22). The columns staff can
// sort by, the Select Patient display field each comes from, and the ORDER BY of Patients.GetPtDataTable for a column and direction. The order is
// built only from the fixed text below; nothing typed reaches it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>A Select Patient column the list can be sorted by. None: the usual order (exact matches, then last and first name).</summary>
	public enum PatientSelectSortColumn {
		None,
		PatNum,
		LastName,
		FirstName,
		Age,
		Status,
		HmPhone,
		WkPhone,
		WirelessPhone,
	}

	///<summary>The rules of Select Patient's header sorting.</summary>
	public static class PatientSelectSorts {
		///<summary>Ties are broken by name and PatNum, ascending, so a page never repeats or skips a patient.</summary>
		private const string TIE_BREAK="patient.LName,patient.FName,patient.PatNum";

		///<summary>The column a Select Patient display field (DisplayField.InternalName) sorts by; None for a column that is not sortable.</summary>
		public static PatientSelectSortColumn GetColumn(string? internalName) {
			switch(internalName) {
				case "PatNum": return PatientSelectSortColumn.PatNum;
				case "LastName": return PatientSelectSortColumn.LastName;
				case "First Name": return PatientSelectSortColumn.FirstName;
				case "Age": return PatientSelectSortColumn.Age;
				case "Status": return PatientSelectSortColumn.Status;
				case "Hm Phone": return PatientSelectSortColumn.HmPhone;
				case "Wk Phone": return PatientSelectSortColumn.WkPhone;
				case "Wireless Ph": return PatientSelectSortColumn.WirelessPhone;
				default: return PatientSelectSortColumn.None;
			}
		}

		///<summary>The PatientStatus values in the order of their names, A to Z: the order of the Status column as the window shows it.</summary>
		public static int[] GetStatusesByName() {
			return Enum.GetValues(typeof(PatientStatus)).Cast<PatientStatus>()
				.OrderBy(x => x.ToString(),StringComparer.Ordinal)
				.Select(x => (int)x)
				.ToArray();
		}

		///<summary>The ORDER BY list (without the words ORDER BY) for the column and direction; "" for None.</summary>
		public static string GetOrderBy(PatientSelectSortColumn column,bool isDescending) {
			string direction=isDescending ? " DESC" : "";
			switch(column) {
				case PatientSelectSortColumn.PatNum:
					return "patient.PatNum"+direction;
				case PatientSelectSortColumn.LastName:
					return "patient.LName"+direction+",patient.FName,patient.PatNum";
				case PatientSelectSortColumn.FirstName:
					return "patient.FName"+direction+",patient.LName,patient.PatNum";
				case PatientSelectSortColumn.Age:
					//Youngest first is the latest birth date first; no birth date (before 1880, as the window shows no age) is last both ways.
					return "(patient.Birthdate<'1880-01-01'),patient.Birthdate"+(isDescending ? "" : " DESC")+","+TIE_BREAK;
				case PatientSelectSortColumn.Status:
					return "FIELD(patient.PatStatus,"+string.Join(",",GetStatusesByName())+")"+direction+","+TIE_BREAK;
				case PatientSelectSortColumn.HmPhone:
					return GetPhoneOrderBy("patient.HmPhone",direction);
				case PatientSelectSortColumn.WkPhone:
					return GetPhoneOrderBy("patient.WkPhone",direction);
				case PatientSelectSortColumn.WirelessPhone:
					return GetPhoneOrderBy("patient.WirelessPhone",direction);
				default:
					return "";
			}
		}

		///<summary>A phone column as stored, with no number last both ways.</summary>
		private static string GetPhoneOrderBy(string column,string direction) {
			return "("+column+"=''),"+column+direction+","+TIE_BREAK;
		}
	}
}
