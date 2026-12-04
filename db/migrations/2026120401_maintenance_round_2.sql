-- Routine maintenance round 2: a picture per checklist step, the failing answer of Yes/No results, and corrective actions
--
-- Fork migration step 2026120401 (package MAINT-2, docs/specs/routine-maintenance-2.md, section 5). Adds three columns to the program's own
-- maintenance tables: maintstep.ImageFileName (the step's reference picture in the images folder), maintfield.FailingAnswer (which answer of
-- a Yes/No field fails the check: 0 No, 1 Yes, 2 None) and maintrecord.CorrectiveActions (what was done about a failed check). Existing rows
-- get an empty picture, the failing answer No and empty corrective actions (the columns' implicit defaults: the step runs without a strict
-- sql_mode, and the columns are declared without defaults, as the tables' other columns are). The declarations in MaintenanceTables
-- (OpenPmsDentalBusiness/Misc/ForkMigrations/MaintenanceSteps.cs) already hold the columns, so on a database whose maintenance tables were
-- created from them this step changes nothing. Safe to run again: each column is added only when it is missing. Writes no row. No Open
-- Dental table changes. 2026120402 to 2026120409 are kept for this package.

-- log: Added maintstep.ImageFileName ({rows} rows)
ALTER TABLE `maintstep` ADD COLUMN IF NOT EXISTS `ImageFileName` varchar(255) NOT NULL AFTER `Description`;
-- log: Added maintfield.FailingAnswer ({rows} rows)
ALTER TABLE `maintfield` ADD COLUMN IF NOT EXISTS `FailingAnswer` tinyint(4) NOT NULL AFTER `IsRequired`;
-- log: Added maintrecord.CorrectiveActions ({rows} rows)
ALTER TABLE `maintrecord` ADD COLUMN IF NOT EXISTS `CorrectiveActions` text NOT NULL AFTER `Note`;
