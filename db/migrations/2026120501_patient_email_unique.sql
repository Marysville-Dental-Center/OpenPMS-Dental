-- Each patient has a different e-mail address: the patient portal column and its unique key, for every patient
--
-- Fork migration step 2026120501 (package UNIQUE-EMAIL, docs/specs/unique-patient-email.md, section 2; owner, 2026-12-05). The one recorded
-- exception to "never change Open Dental's tables": patient._portal_active_email, a virtual column that is the patient's e-mail address
-- when it is not empty, and its unique key portal_active_email_uniq, so no two patients (whatever their status) share an address. The
-- comparison is the column's collation: case and trailing spaces are ignored. A database that has the column with the earlier, active
-- patients only expression gets the new one; one that already has it changes nothing. Safe to run again. Writes no row.
--
-- With two patients sharing an address the MODIFY or the key fails (duplicate entry) and the step stops, the table unchanged. The program
-- and the OpenPMS API run this check first, and do not run the step while it returns a row (UNIQUE-EMAIL, section 3):
-- check: SELECT p.`PatNum` FROM `patient` p INNER JOIN (SELECT `Email` FROM `patient` WHERE `Email`<>'' GROUP BY `Email` HAVING COUNT(*)>1) d ON p.`Email`=d.`Email` ORDER BY p.`PatNum`
-- 2026120502 to 2026120509 are kept for this package.

-- log: Added the patient portal column patient._portal_active_email
ALTER TABLE `patient` ADD COLUMN IF NOT EXISTS `_portal_active_email` varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' then `Email` else NULL end) VIRTUAL;
-- log: Set patient._portal_active_email to every patient's e-mail address
ALTER TABLE `patient` MODIFY COLUMN `_portal_active_email` varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' then `Email` else NULL end) VIRTUAL;
-- log: Added the unique key portal_active_email_uniq
ALTER TABLE `patient` ADD UNIQUE KEY IF NOT EXISTS `portal_active_email_uniq` (`_portal_active_email`);
