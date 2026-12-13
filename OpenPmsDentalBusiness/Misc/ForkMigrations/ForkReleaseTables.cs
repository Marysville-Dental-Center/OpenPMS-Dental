// The program's release channel (docs/specs/fork-rows.md, package FORK-ROWS, section 4): the fork-only table forkreleasepart, where the published
// release's program part and runtime part are kept instead of rows of the program's own in Open Dental's documentmisc table (DocumentMiscType
// 100 to 103). The SQL step db/migrations/2026121242_fork_release_parts.sql creates it, level 2026121242 of this package's range 2026121241 to
// 2026121249; its first statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two together), and it copies the
// published release into it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The release channel table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema verifier
	///allows it as an extra table and ForkTables.VerifyDatabase checks it. On an Open Dental database the step creates it empty (there is no
	///published release of this program to copy), and the adoption tools hold it to empty.</summary>
	public class ForkReleaseTables:ForkTableSet {
		public const string TABLE_FORK_RELEASE_PART="forkreleasepart";
		///<summary>The level of the SQL step that creates the table and copies the published release into it (step B of FORK-ROWS).</summary>
		public const int LEVEL=2026121242;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026121242_fork_release_parts.sql";

		///<summary>One row per manifest and per segment of a part: the unique key on PartType and FileName makes "one manifest per part, one row per
		///segment" a rule of the table (ForkReleasePartType; the manifest's file name, or the four-digit segment number from 0001).</summary>
		public const string CREATE_FORK_RELEASE_PART=@"CREATE TABLE `forkreleasepart` (
  `ForkReleasePartNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `PartType` tinyint(4) NOT NULL,
  `FileName` varchar(255) NOT NULL,
  `DateCreated` date NOT NULL DEFAULT '0001-01-01',
  `RawBase64` longtext NOT NULL,
  PRIMARY KEY (`ForkReleasePartNum`),
  UNIQUE KEY `PartTypeFileName` (`PartType`,`FileName`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Release channel"; }
		}

		public override string Levels {
			get { return "2026121242"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_FORK_RELEASE_PART }; }
		}
	}
}
