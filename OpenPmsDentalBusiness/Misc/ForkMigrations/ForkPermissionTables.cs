// The program's own permission grants (docs/specs/fork-rows.md, package FORK-ROWS): the fork-only table forkgrouppermission, where the grants of
// the program's own permissions (EnumPermType 10000 and up, ForkEnums.FIRST_VALUE) are kept instead of rows of the program's own in Open Dental's
// grouppermission table. The SQL step db/migrations/2026121241_fork_group_permissions.sql creates it, level 2026121241 of this package's range
// 2026121241 to 2026121249; its first statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two together), and it
// moves the grants out of grouppermission.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The program's permission grant table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11: grouppermission's columns and keys
	///under the table's own key name. Not Open Dental schema: the schema verifier allows it as an extra table and ForkTables.VerifyDatabase checks
	///it. On an Open Dental database adopted later the earlier grant steps write their rows into grouppermission and step 2026121241 moves them
	///here, so adoption fills it (AdoptionRowCheck holds it to the grant plans, "Program permissions:").</summary>
	public class ForkPermissionTables:ForkTableSet {
		public const string TABLE_FORK_GROUP_PERMISSION="forkgrouppermission";
		///<summary>The level of the SQL step that creates the table and moves the program's grants into it (step A of FORK-ROWS).</summary>
		public const int LEVEL=2026121241;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026121241_fork_group_permissions.sql";

		///<summary>One row per grant, as in grouppermission: no unique key (Open Dental's table has none), so two equal rows stay two.</summary>
		public const string CREATE_FORK_GROUP_PERMISSION=@"CREATE TABLE `forkgrouppermission` (
  `ForkGroupPermNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `NewerDate` date NOT NULL DEFAULT '0001-01-01',
  `NewerDays` int(11) NOT NULL,
  `UserGroupNum` bigint(20) NOT NULL,
  `PermType` smallint(6) NOT NULL,
  `FKey` bigint(20) NOT NULL,
  PRIMARY KEY (`ForkGroupPermNum`),
  KEY `FKey` (`FKey`),
  KEY `UserGroupNum` (`UserGroupNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Program permissions"; }
		}

		public override string Levels {
			get { return "2026121241"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_FORK_GROUP_PERMISSION }; }
		}
	}
}
