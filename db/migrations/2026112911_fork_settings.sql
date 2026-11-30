-- Program settings: add the forksetting table and move the CRM's refresh settings into it, out of Open Dental's preference table
--
-- Fork migration step 2026112911 (package FORKSET, docs/specs/fork-settings-table.md). The program keeps the settings Open Dental does not have
-- in a table of its own instead of rows of its own in Open Dental's preference table. This step creates the table (CREATE TABLE IF NOT EXISTS
-- followed by the declaration of ForkSettingTables, OpenPmsDentalBusiness/Misc/ForkMigrations/ForkSettingTables.cs, character for character; a
-- test holds the two together, and the schema verifier compares the table with that declaration), then moves the CRM's two settings:
-- ForkCrmRefreshSeconds becomes CrmRefreshSeconds and ForkCrmPollActiveMinutes becomes CrmPollActiveMinutes. Each value is copied as it is (the
-- program applies the default and the bounds when it reads it), with DateTEdit 0001-01-01 because when it was last changed is not known; a row
-- already in forksetting wins. A preference row is deleted only once its value is in forksetting, so a step cut off part-way loses nothing when it
-- runs again. The two rows are the program's own: Open Dental never writes or reads them, so deleting them leaves preference with only the rows
-- Open Dental knows (as step 2026110731 did for release v0.0's rows). An Open Dental database has neither row: there only the table is created.

CREATE TABLE IF NOT EXISTS `forksetting` (
  `ForkSettingNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `SettingKey` varchar(255) NOT NULL,
  `SettingValue` text NOT NULL,
  `DateTEdit` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`ForkSettingNum`),
  UNIQUE KEY `SettingKey` (`SettingKey`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;

-- log: Moved the CRM setting ForkCrmRefreshSeconds from preference to forksetting CrmRefreshSeconds
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'CrmRefreshSeconds',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkCrmRefreshSeconds' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='CrmRefreshSeconds')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Moved the CRM setting ForkCrmPollActiveMinutes from preference to forksetting CrmPollActiveMinutes
INSERT INTO forksetting (SettingKey,SettingValue,DateTEdit)
  SELECT 'CrmPollActiveMinutes',ValueString,'0001-01-01 00:00:00' FROM preference
  WHERE PrefName='ForkCrmPollActiveMinutes' AND NOT EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='CrmPollActiveMinutes')
  ORDER BY PrefNum DESC LIMIT 1;

-- log: Deleted the preference row ForkCrmRefreshSeconds, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkCrmRefreshSeconds' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='CrmRefreshSeconds');

-- log: Deleted the preference row ForkCrmPollActiveMinutes, now in forksetting ({rows} row(s))
DELETE FROM preference
  WHERE PrefName='ForkCrmPollActiveMinutes' AND EXISTS (SELECT 1 FROM forksetting WHERE SettingKey='CrmPollActiveMinutes');
