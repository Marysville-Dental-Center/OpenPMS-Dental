// A limit that is separate from the yearly maximum (docs/specs/yearly-maximum-mark.md; package YEARLY-MAX; owner, 2026-12-29: "Add it"): the
// fork-only table benefityearlymax, one row per benefit for which a person decided whether it uses up the yearly maximum. The SQL step
// db/migrations/2026122901_benefit_yearly_max.sql creates it, level 2026122901 of this feature's range 2026122901 to 2026122909; its one
// statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two together). No step writes a row.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The table of the decided limits, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema verifier
	///allows it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, and the adoption tools hold it to empty.</summary>
	public class BenefitYearlyMaxTables:ForkTableSet {
		public const string TABLE_BENEFIT_YEARLY_MAX="benefityearlymax";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026122901;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026122901_benefit_yearly_max.sql";

		///<summary>One row per decided benefit: the unique key on the benefit keeps one.</summary>
		public const string CREATE_BENEFIT_YEARLY_MAX=@"CREATE TABLE `benefityearlymax` (
  `BenefitYearlyMaxNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `BenefitNum` bigint(20) NOT NULL,
  `BenefitDateTEntry` datetime NOT NULL,
  `IsSeparate` tinyint(4) NOT NULL,
  PRIMARY KEY (`BenefitYearlyMaxNum`),
  UNIQUE KEY `BenefitNum` (`BenefitNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "A limit that is separate from the yearly maximum"; }
		}

		public override string Levels {
			get { return "2026122901"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_BENEFIT_YEARLY_MAX }; }
		}
	}
}
