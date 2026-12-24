// Skipped periods of a payment plan (docs/specs/api-ledger.md, section 9, number 75; package BUGS-LEDGER-75; owner, 2026-12-24: "Stays deleted"):
// the fork-only table payplanperiodskipped, one row per period of a dynamic payment plan whose charge staff deleted or moved away. The SQL step
// db/migrations/2026122401_pay_plan_periods_skipped.sql creates it, level 2026122401 of this feature's range 2026122401 to 2026122409; its one
// statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two together). No step writes a row.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The table of a payment plan's skipped periods, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the
	///schema verifier allows it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, and the adoption tools
	///hold it to empty.</summary>
	public class PayPlanPeriodSkippedTables:ForkTableSet {
		public const string TABLE_PAY_PLAN_PERIOD_SKIPPED="payplanperiodskipped";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026122401;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026122401_pay_plan_periods_skipped.sql";

		///<summary>One row per skipped period: the unique key on the plan and the date keeps a period once.</summary>
		public const string CREATE_PAY_PLAN_PERIOD_SKIPPED=@"CREATE TABLE `payplanperiodskipped` (
  `PayPlanPeriodSkippedNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `PayPlanNum` bigint(20) NOT NULL DEFAULT 0,
  `PeriodDate` date NOT NULL DEFAULT '0001-01-01',
  `SecUserNumEntry` bigint(20) NOT NULL DEFAULT 0,
  `SecDateTEntry` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`PayPlanPeriodSkippedNum`),
  UNIQUE KEY `PayPlanNumPeriodDate` (`PayPlanNum`,`PeriodDate`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Skipped periods of a payment plan"; }
		}

		public override string Levels {
			get { return "2026122401"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_PAY_PLAN_PERIOD_SKIPPED }; }
		}
	}
}
