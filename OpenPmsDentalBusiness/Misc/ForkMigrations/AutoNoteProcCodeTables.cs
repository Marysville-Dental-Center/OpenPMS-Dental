// The visit's group note made on arrival (docs/specs/autonote-on-arrival.md; package AUTONOTE-ARRIVE): the fork-only table autonoteproccode,
// one row per auto note that names procedure codes, an annex of Open Dental's autonote. The SQL step db/migrations/2026122101_auto_note_proc_codes.sql
// creates it, level 2026122101 of this feature's range 2026122101 to 2026122109; its one statement is CREATE TABLE IF NOT EXISTS followed by
// this declaration (a test holds the two together). Auto Note Edit writes the rows; no step does.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The auto note procedure code table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema
	///verifier allows it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, and the adoption tools hold it
	///to empty.</summary>
	public class AutoNoteProcCodeTables:ForkTableSet {
		public const string TABLE_AUTO_NOTE_PROC_CODE="autonoteproccode";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026122101;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026122101_auto_note_proc_codes.sql";

		///<summary>One row per auto note with codes: the unique key on AutoNoteNum gives an auto note one list. ProcCodes is the list as typed:
		///codes and ranges separated by commas.</summary>
		public const string CREATE_AUTO_NOTE_PROC_CODE=@"CREATE TABLE `autonoteproccode` (
  `AutoNoteProcCodeNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `AutoNoteNum` bigint(20) NOT NULL DEFAULT 0,
  `ProcCodes` text NOT NULL,
  PRIMARY KEY (`AutoNoteProcCodeNum`),
  UNIQUE KEY `AutoNoteNum` (`AutoNoteNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Auto notes on arrival"; }
		}

		public override string Levels {
			get { return "2026122101"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_AUTO_NOTE_PROC_CODE }; }
		}
	}
}
