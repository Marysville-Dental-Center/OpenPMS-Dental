// Declined treatment plans (docs/specs/declined-treatment-plans.md; package TP-DECLINE): the fork-only table treatplandecline, one row per saved
// plan the patient declined by signing another. The SQL step db/migrations/2026121001_treatplan_declined.sql creates it, level 2026121001 of this
// feature's range 2026121001 to 2026121009; its one statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two
// together). The OpenPMS API writes the rows; no step does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The declined treatment plan table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema
	///verifier allows it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, and the adoption tools hold it
	///to empty.</summary>
	public class TreatPlanDeclineTables:ForkTableSet {
		public const string TABLE_TREAT_PLAN_DECLINE="treatplandecline";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026121001;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026121001_treatplan_declined.sql";

		///<summary>One row per declined saved plan: the unique key on TreatPlanNum declines a plan at most once.</summary>
		public const string CREATE_TREAT_PLAN_DECLINE=@"CREATE TABLE `treatplandecline` (
  `TreatPlanDeclineNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `TreatPlanNum` bigint(20) NOT NULL DEFAULT 0,
  `TreatPlanNumChosen` bigint(20) NOT NULL DEFAULT 0,
  `DateTDeclined` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`TreatPlanDeclineNum`),
  UNIQUE KEY `TreatPlanNum` (`TreatPlanNum`),
  KEY `TreatPlanNumChosen` (`TreatPlanNumChosen`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Declined treatment plans"; }
		}

		public override string Levels {
			get { return "2026121001"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_TREAT_PLAN_DECLINE }; }
		}
	}
}
