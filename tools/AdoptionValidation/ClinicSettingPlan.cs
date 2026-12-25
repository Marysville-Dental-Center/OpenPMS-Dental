// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>What fork migration step 2026122510 (db/migrations/2026122510_clinic_settings_without_a_clinic.sql; owner, 2026-12-25: "Yes remove") changes, worked out before adoption and read-only: the
	///rows of three settings that Edit Clinic stored for a new clinic without its number (clinicpref, ClinicNum 0) are deleted, and an entry in the audit trail names each. migration-preview prints the
	///count, and adopt's row check (AdoptionRowCheck) holds the adopted copy to exactly this.</summary>
	public static class ClinicSettingPlan {
		public const long STEP_LEVEL=2026122510;
		public const string TABLE_CLINICPREF="clinicpref";
		///<summary>The rows that go, of the table with this alias.</summary>
		public static string GetSqlIsRemoved(string alias) {
			return "("+alias+".ClinicNum=0 AND "+alias+".PrefName IN ('PracticeDefaultBillType','InsDefaultAssignBen','InsAutoReceiveNoAssign'))";
		}

		public class Plan {
			///<summary>The rows that are deleted, each with an audit trail entry.</summary>
			public long CountRows;

			///<summary>What migration-preview prints for the step.</summary>
			public List<string> Lines() {
				string step="Step "+STEP_LEVEL.ToString(CultureInfo.InvariantCulture)+" (settings of clinics stored without a clinic)";
				if(CountRows==0) {
					return new List<string> { step+" changes nothing: none of the three settings of a clinic is stored without one." };
				}
				return new List<string> { step+" deletes "+CountRows+" clinicpref row(s) with ClinicNum 0 (PracticeDefaultBillType, InsDefaultAssignBen, InsAutoReceiveNoAssign), which were meant for a new clinic, and writes "
					+CountRows+" audit trail entry(ies) with their names and values. Claims and new patients without a clinic follow the practice's settings then, or their insurance plan. Adopt's row check (step 4) requires "
					+"exactly this. The original keeps them." };
			}
		}

		///<summary>The plan for a database on this server.</summary>
		public static Plan Make(Db db,string database) {
			return new Plan { CountRows=!Migration26_1Plan.HasTable(db,database,TABLE_CLINICPREF) ? 0
				: db.ScalarLong("SELECT COUNT(*) FROM `"+database+"`."+TABLE_CLINICPREF+" a WHERE "+GetSqlIsRemoved("a")) };
		}

		///<summary>Whether an audit trail entry is the step's.</summary>
		public static bool IsEntry(string logText) {
			return Regex.IsMatch(logText??"",@"^Update: removed the setting (?:PracticeDefaultBillType|InsDefaultAssignBen|InsAutoReceiveNoAssign)=[^=]*, which was stored without a clinic by mistake\. ",
				RegexOptions.CultureInvariant);
		}
	}
}
