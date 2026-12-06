// Edit Claim, one person at a time (docs/specs/fb2d-windows-beside-the-program.md, section 3.2; package FB-2d-1 part C): the fork-only table
// forkrecordlock, one row per record open for editing. The SQL step db/migrations/2026120301_record_locks.sql creates it, level 2026120301 of
// this feature's range 2026120301 to 2026120309; its one statement is CREATE TABLE IF NOT EXISTS followed by this declaration (a test holds the
// two together). No step writes a row: Edit Claim takes and gives back its lock.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>The record lock table, exactly as SHOW CREATE TABLE prints it on MariaDB 10.11. Not Open Dental schema: the schema verifier allows
	///it as an extra table and ForkTables.VerifyDatabase checks it. The SQL step creates it empty, and the adoption tools hold it to empty.</summary>
	public class RecordLockTables:ForkTableSet {
		public const string TABLE_RECORD_LOCK="forkrecordlock";
		///<summary>The level of the SQL step that creates the table.</summary>
		public const int LEVEL=2026120301;
		///<summary>The SQL step's file under db/migrations.</summary>
		public const string SQL_FILE_NAME="2026120301_record_locks.sql";

		///<summary>One row per locked record: the unique key on (RecordType, RecordNum) makes taking a lock one insert that succeeds or finds the
		///holder.</summary>
		public const string CREATE_RECORD_LOCK=@"CREATE TABLE `forkrecordlock` (
  `ForkRecordLockNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `RecordType` varchar(32) NOT NULL DEFAULT '',
  `RecordNum` bigint(20) NOT NULL DEFAULT 0,
  `UserNum` bigint(20) NOT NULL DEFAULT 0,
  `ComputerName` varchar(255) NOT NULL DEFAULT '',
  `DateTimeTaken` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  `DateTimeSeen` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`ForkRecordLockNum`),
  UNIQUE KEY `RecordTypeNum` (`RecordType`,`RecordNum`),
  KEY `UserNum` (`UserNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci";

		public override string Feature {
			get { return "Record locks"; }
		}

		public override string Levels {
			get { return "2026120301"; }
		}

		public override string[] ArrayCreateTables {
			get { return new[] { CREATE_RECORD_LOCK }; }
		}
	}
}
