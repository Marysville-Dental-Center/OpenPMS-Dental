// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Globalization;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>What fork migration step 2026122220 (db/migrations/2026122220_audit_ssn_removed.sql, AUDIT-SSN; owner, 2026-12-22: "Remove the numbers")
	///changes, worked out before adoption and read-only. Open Dental's form import window wrote the old and the new Social Security number into the
	///audit trail (securitylog, Sheet Edit): each "SSN changed from ..." line of those entries becomes "SSN changed", and the entries' old unkeyed
	///hashes (securityloghash) are deleted. migration-preview prints the counts, and adopt's row check (AdoptionRowCheck) holds the adopted copy to
	///exactly this. Counts only: no text of an entry is read out.</summary>
	public static class AuditSsnPlan {
		public const long STEP_LEVEL=2026122220;
		///<summary>EnumPermType.SheetEdit.</summary>
		public const int PERM_SHEET_EDIT=42;
		///<summary>The line, with the lines after it that belong to a value with line breaks (they have no " changed from '", as every field's line has),
		///as the SQL literal the step's file has, character for character (a test holds the file to it).</summary>
		public const string SQL_PATTERN=@"'(?-i)(?<![^\\r\\n])SSN changed from ''[^\\r\\n]*(?:[\\r\\n]+(?![^\\r\\n]* changed from '')[^\\r\\n]+)*'";
		public const string SQL_REPLACEMENT="'SSN changed'";

		public class Plan {
			///<summary>The audit trail entries whose text changes.</summary>
			public long CountEntries;
			///<summary>The hash rows of those entries, which are deleted.</summary>
			public long CountHashes;

			///<summary>What migration-preview prints for the step.</summary>
			public List<string> Lines() {
				string step="Step "+STEP_LEVEL.ToString(CultureInfo.InvariantCulture)+" (Social Security numbers in the audit trail)";
				if(CountEntries==0) {
					return new List<string> { step+" changes nothing: no audit trail entry of an imported form holds one." };
				}
				return new List<string> { step+" removes them from "+CountEntries+" audit trail entr"+(CountEntries==1 ? "y" : "ies")+" of imported forms: the line says "
					+"only \"SSN changed\"; the date, the user, the patient and the rest of the text stay. It deletes the "+CountHashes+" old hash row(s) of those "
					+"entries. Adopt's row check (step 4) requires exactly this. The original keeps them." };
			}
		}

		///<summary>The condition for an entry the step changes, for a securitylog table named by its alias.</summary>
		public static string GetSqlIsChanged(string alias) {
			return "("+alias+".PermType="+PERM_SHEET_EDIT.ToString(CultureInfo.InvariantCulture)+" AND IFNULL("+alias+".LogText REGEXP "+SQL_PATTERN+",0))";
		}

		///<summary>The text the step leaves in an entry of the original.</summary>
		public static string GetSqlTextAfter(string alias) {
			return "IF("+GetSqlIsChanged(alias)+",REGEXP_REPLACE("+alias+".LogText,"+SQL_PATTERN+","+SQL_REPLACEMENT+"),"+alias+".LogText)";
		}

		///<summary>The plan for a database on this server.</summary>
		public static Plan Make(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			Plan plan=new Plan();
			if(!Migration26_1Plan.HasTable(db,database,"securitylog")) {
				return plan;
			}
			plan.CountEntries=db.ScalarLong("SELECT COUNT(*) FROM `"+database+"`.securitylog a WHERE "+GetSqlIsChanged("a"));
			if(plan.CountEntries>0 && Migration26_1Plan.HasTable(db,database,"securityloghash")) {
				plan.CountHashes=db.ScalarLong("SELECT COUNT(*) FROM `"+database+"`.securityloghash h INNER JOIN `"+database+"`.securitylog a "
					+"ON a.SecurityLogNum=h.SecurityLogNum WHERE "+GetSqlIsChanged("a"));
			}
			return plan;
		}
	}
}
