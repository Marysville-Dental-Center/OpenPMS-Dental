// Visits on procedure buttons (docs/specs/fb3-revisions.md section 6; package FB-3e): the fork-only table procbuttonitemvisit, one row per
// procedure button code that has a visit, an annex of Open Dental's procbuttonitem. The SQL step db/migrations/2026121101_proc_button_visits.sql
// creates it, level 2026121101 of this feature's range 2026121101 to 2026121109; its one statement is CREATE TABLE IF NOT EXISTS followed by
// this declaration (a test holds the two together). Edit Procedure Button writes the rows with the button's items; no step does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The procedure button visit table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema
	///verifier allows it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, and the adoption tools hold it
	///to empty.</summary>
	public class ProcButtonVisitTables:ForkTableSet {
		public const string TABLE_PROC_BUTTON_ITEM_VISIT="procbuttonitemvisit";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026121101;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026121101_proc_button_visits.sql";

		///<summary>One row per button code with a visit: the unique key on ProcButtonItemNum gives a code one visit.</summary>
		public const string CREATE_PROC_BUTTON_ITEM_VISIT=@"CREATE TABLE `procbuttonitemvisit` (
  `ProcButtonItemVisitNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `ProcButtonItemNum` bigint(20) NOT NULL DEFAULT 0,
  `Visit` int(11) NOT NULL DEFAULT 0,
  PRIMARY KEY (`ProcButtonItemVisitNum`),
  UNIQUE KEY `ProcButtonItemNum` (`ProcButtonItemNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Visits on procedure buttons"; }
		}

		public override string Levels {
			get { return "2026121101"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_PROC_BUTTON_ITEM_VISIT }; }
		}
	}
}
