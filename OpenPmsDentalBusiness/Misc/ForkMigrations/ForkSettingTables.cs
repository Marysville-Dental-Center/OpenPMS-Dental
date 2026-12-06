// The program's own settings table (docs/specs/fork-settings-table.md, package FORKSET): the fork-only table forksetting, where the program keeps
// the settings Open Dental does not have, in place of rows of its own in Open Dental's preference table. The SQL step
// db/migrations/2026112911_fork_settings.sql creates it, level 2026112911 of this package's range 2026112911 to 2026112919; its first statement is
// CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two together), and it moves the CRM's two settings out of preference.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The program's settings table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema verifier
	///allows it as an extra table and ForkTables.VerifyDatabase checks it. On an Open Dental database the SQL step creates it empty (there are no
	///rows of the program's own to move), and the adoption tools hold it to empty.</summary>
	public class ForkSettingTables:ForkTableSet {
		public const string TABLE_FORK_SETTING="forksetting";
		///<summary>The level of the SQL step that creates the table and moves the CRM's settings into it.</summary>
		public const int LEVEL=2026112911;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026112911_fork_settings.sql";

		///<summary>One row per setting (the unique key SettingKey; the utf8mb3_general_ci collation compares the key without case).</summary>
		public const string CREATE_FORK_SETTING=@"CREATE TABLE `forksetting` (
  `ForkSettingNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `SettingKey` varchar(255) NOT NULL,
  `SettingValue` text NOT NULL,
  `DateTEdit` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`ForkSettingNum`),
  UNIQUE KEY `SettingKey` (`SettingKey`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Program settings"; }
		}

		public override string Levels {
			get { return "2026112911"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_FORK_SETTING }; }
		}
	}
}
