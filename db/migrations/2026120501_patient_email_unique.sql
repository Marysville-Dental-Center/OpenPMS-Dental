-- Each patient has a different e-mail address: the patient portal column and its unique key (NonPatient, Archived and Deleted charts exempt)
--
-- Fork migration step 2026120501 (package UNIQUE-EMAIL, docs/specs/unique-patient-email.md, section 2; owner, 2026-12-05). The one recorded
-- exception to "never change Open Dental's tables": patient._portal_active_email, a virtual column that is the patient's e-mail address
-- when it is not empty and the chart is not NonPatient (1), Archived (3) or Deleted (4), and its unique key portal_active_email_uniq, so no
-- two other charts share an address (owner, 2026-12-05: "allow nonpatient, deleted and archived patient"; a merge archives the chart it
-- merges from). The comparison is the column's collation: case and trailing spaces are ignored. A database that has the column with the earlier, active
-- patients only expression gets the new one; one that already has it changes nothing. Safe to run again. Writes no row.
--
-- With two patients sharing an address the MODIFY or the key fails (duplicate entry) and the step stops, the table unchanged. The program
-- and the OpenPMS API run this check first, and do not run the step while it returns a row (UNIQUE-EMAIL, section 3):
-- check: SELECT p.`PatNum` FROM `patient` p INNER JOIN (SELECT `Email` FROM `patient` WHERE `Email`<>'' AND `PatStatus` NOT IN (1,3,4) GROUP BY `Email` HAVING COUNT(*)>1) d ON p.`Email`=d.`Email` WHERE p.`PatStatus` NOT IN (1,3,4) ORDER BY p.`PatNum`
-- 2026120502 to 2026120509 are kept for this package.

-- log: Added the patient portal column patient._portal_active_email
ALTER TABLE `patient` ADD COLUMN IF NOT EXISTS `_portal_active_email` varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' and `PatStatus` not in (1,3,4) then `Email` else NULL end) VIRTUAL;
-- log: Set patient._portal_active_email to the e-mail address of every chart but NonPatient, Archived and Deleted
ALTER TABLE `patient` MODIFY COLUMN `_portal_active_email` varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' and `PatStatus` not in (1,3,4) then `Email` else NULL end) VIRTUAL;
-- log: Added the unique key portal_active_email_uniq
ALTER TABLE `patient` ADD UNIQUE KEY IF NOT EXISTS `portal_active_email_uniq` (`_portal_active_email`);
