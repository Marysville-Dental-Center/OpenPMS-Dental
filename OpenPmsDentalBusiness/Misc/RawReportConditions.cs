// The conditions that staff put together in Patients - Raw and Referrals - Raw, as the windows list them: a row for each value, the rows of one condition in brackets.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class RawReportConditions {
		private const string OR="OR ";
		private const string AND="AND ";
		///<summary>In front of a condition on the first or last visit. It is for HAVING, not for WHERE.</summary>
		private const string HAVING="*HAVING ";
		///<summary>For a first or last procedure: one without a date (0001-01-01, or 0000-00-00 in old rows) is none.</summary>
		public const string SQL_HAS_PROCDATE="procedurelog.ProcDate>='1880-01-01'";
		private const string SQL_HAS_BIRTHDATE="patient.Birthdate>='1880-01-01'";

		///<summary>A condition on a field with the values that were chosen, a row for each: one of them, or with "not equal" none of them.</summary>
		public static List<string> GetRows(string field,string comparison,IEnumerable<string> values) {
			string between=comparison=="<>" ? AND : OR;
			List<string> listRows=values.Select((x,i) => (i==0 ? "(" : between)+field+" "+comparison+" '"+POut.String(x)+"'").ToList();
			if(listRows.Count>0) {
				listRows[listRows.Count-1]+=")";
			}
			return listRows;
		}

		///<summary>The rows that are left without those at these places. A condition keeps its brackets for as long as it has a row.</summary>
		public static List<string> Remove(IEnumerable<string> rows,IEnumerable<int> places) {
			List<string> listRows=rows.ToList();
			foreach(int place in places.Distinct().OrderByDescending(x => x)) {
				bool isNext=IsNextValue(listRows[place]);
				bool isFirst=!isNext && listRows.Count>place+1 && IsNextValue(listRows[place+1]);
				bool isLast=listRows.Count==place+1 || !IsNextValue(listRows[place+1]);
				if(isFirst) {
					string rowNext=listRows[place+1];
					listRows[place+1]="("+rowNext.Substring(rowNext.IndexOf(' ')+1);
				}
				else if(isNext && isLast) {
					listRows[place-1]+=")";
				}
				listRows.RemoveAt(place);
			}
			return listRows;
		}

		///<summary>Whether the row is a further value of the condition above it.</summary>
		private static bool IsNextValue(string row) {
			return row.StartsWith(OR,StringComparison.Ordinal) || row.StartsWith(AND,StringComparison.Ordinal);
		}

		///<summary>All conditions but those on the first or last visit, for WHERE. Empty when there are none.</summary>
		public static string GetWhere(IEnumerable<string> rows) {
			string where="";
			foreach(string row in rows.Where(x => !x.StartsWith(HAVING,StringComparison.Ordinal))) {
				where+=(where=="" ? "" : IsNextValue(row) ? " " : " AND ")+row;
			}
			return where;
		}

		///<summary>All conditions on the first or last visit, for HAVING. Empty when there are none.</summary>
		public static string GetHaving(IEnumerable<string> rows) {
			return string.Join(" AND ",rows.Where(x => x.StartsWith(HAVING,StringComparison.Ordinal)).Select(x => x.Substring(HAVING.Length)));
		}

		///<summary>The query must leave out procedures without a date, see SQL_HAS_PROCDATE.</summary>
		public static string GetRowVisit(bool isFirst,string comparison,DateTime date) {
			return HAVING+(isFirst ? "MIN" : "MAX")+"(procdate) "+GetComparison(comparison,date);
		}

		///<summary>The day of a patient's first or last completed procedure. NULL when there is none, which meets no condition.</summary>
		public static string GetSqlCompleted(bool isFirst) {
			return "(SELECT "+(isFirst ? "MIN" : "MAX")+"(ProcDate) FROM procedurelog WHERE procedurelog.PatNum = patient.PatNum AND procedurelog.ProcStatus = "+POut.Enum<ProcStat>(ProcStat.C)
				+" AND "+SQL_HAS_PROCDATE+")";
		}

		public static string GetRowCompleted(bool isFirst,string comparison,DateTime date) {
			return GetSqlCompleted(isFirst)+" "+GetComparison(comparison,date);
		}

		///<summary>A patient without a birth date meets no condition on it. The window takes no date before 1880, so nobody can ask for the empty one.</summary>
		public static string GetRowBirthdate(string comparison,DateTime date) {
			return SQL_HAS_BIRTHDATE+" AND patient.Birthdate "+GetComparison(comparison,date);
		}

		///<summary>With LIKE it is the month of the date, otherwise the month and the day.</summary>
		public static string GetRowBirthday(string comparison,DateTime date) {
			if(comparison=="LIKE") {
				return SQL_HAS_BIRTHDATE+" AND MONTH(patient.Birthdate) = '"+POut.Int(date.Month)+"'";
			}
			return SQL_HAS_BIRTHDATE+" AND SUBSTRING(patient.Birthdate,6,5) "+comparison+" '"+POut.Date(date,false).Substring(5)+"'";
		}

		private static string GetComparison(string comparison,DateTime date) {
			return comparison+" "+(comparison=="LIKE" ? "'%"+POut.Date(date,false)+"%'" : POut.Date(date));
		}
	}
}
