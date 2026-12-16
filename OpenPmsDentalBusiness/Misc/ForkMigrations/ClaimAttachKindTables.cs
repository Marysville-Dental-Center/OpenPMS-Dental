// Claim attachment kinds (docs/specs/claim-enclosures.md; package CLAIM-ENCLOSURES-2): the fork-only table claimattachkind, one row per image
// file attached to a claim from the patient's images, with the image's type, an annex of Open Dental's claimattach keyed by its file name. The
// SQL step db/migrations/2026121601_claim_attach_kinds.sql creates it, level 2026121601 of this feature's range 2026121601 to 2026121609; its
// one statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the two together). Edit Claim writes the rows when an
// image is attached; no step does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The claim attachment kind table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema
	///verifier allows it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, and the adoption tools hold it
	///to empty.</summary>
	public class ClaimAttachKindTables:ForkTableSet {
		public const string TABLE_CLAIM_ATTACH_KIND="claimattachkind";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026121601;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026121601_claim_attach_kinds.sql";

		///<summary>One row per attachment file: the unique key on ActualFileName gives a file one kind.</summary>
		public const string CREATE_CLAIM_ATTACH_KIND=@"CREATE TABLE `claimattachkind` (
  `ClaimAttachKindNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `ActualFileName` varchar(255) NOT NULL DEFAULT '',
  `ImgType` tinyint(4) NOT NULL DEFAULT 0,
  PRIMARY KEY (`ClaimAttachKindNum`),
  UNIQUE KEY `ActualFileName` (`ActualFileName`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Claim attachment kinds"; }
		}

		public override string Levels {
			get { return "2026121601"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_CLAIM_ATTACH_KIND }; }
		}
	}
}
