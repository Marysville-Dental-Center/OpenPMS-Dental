-- Record locks: add the forkrecordlock table, which keeps a claim open in Edit Claim for one person at a time
--
-- Fork migration step 2026120301 (package FB-2d-1 part C, docs/specs/fb2d-windows-beside-the-program.md, section 3.2). Opening Edit Claim takes
-- the claim's lock (who, which computer, since when); anyone else gets the claim read-only until it is given back. This step only creates the
-- empty table; Edit Claim writes and deletes its rows. The statement is CREATE TABLE IF NOT EXISTS followed by the declaration of
-- RecordLockTables (OpenPmsDentalBusiness/Misc/ForkMigrations/RecordLockTables.cs), character for character; a test holds the two together,
-- and the schema verifier compares the table with that declaration. Safe to run again: an existing table is left alone. No Open Dental table
-- changes.

CREATE TABLE IF NOT EXISTS `forkrecordlock` (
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
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;
