// The sensor software's display image beside the 16-bit original (docs/specs/xray-display-rendering.md, package IMG-DISP-2): the fork-only table
// documentpair, the link between the two documents of one X-ray. The SQL step db/migrations/2026120201_document_pairs.sql creates it, level
// 2026120201 of this feature's range 2026120201 to 2026120209; its one statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a
// test holds the two together). No step writes a row: the capture saver links each pair it stores.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The document pair table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema verifier allows
	///it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, so on an adopted database it changes nothing
	///else, and the adoption tools hold it to empty. An annex of the documents area, like documentadjust.</summary>
	public class DocumentPairTables:ForkTableSet {
		public const string TABLE_DOCUMENT_PAIR="documentpair";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026120201;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026120201_document_pairs.sql";

		///<summary>One row per pair; a document is in at most one pair (the unique keys on both DocNums).</summary>
		public const string CREATE_DOCUMENT_PAIR=@"CREATE TABLE `documentpair` (
  `DocumentPairNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `DocNumOriginal` bigint(20) NOT NULL,
  `DocNumDisplay` bigint(20) NOT NULL,
  `CaptureId` varchar(255) NOT NULL DEFAULT '',
  `Rendering` varchar(32) NOT NULL DEFAULT '',
  `Adjustments` varchar(1000) NOT NULL DEFAULT '',
  `ImagingDeviceNum` bigint(20) NOT NULL DEFAULT 0,
  `DateTCreated` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`DocumentPairNum`),
  UNIQUE KEY `DocNumOriginal` (`DocNumOriginal`),
  UNIQUE KEY `DocNumDisplay` (`DocNumDisplay`),
  KEY `CaptureId` (`CaptureId`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Document pairs"; }
		}

		public override string Levels {
			get { return "2026120201"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_DOCUMENT_PAIR }; }
		}
	}
}
