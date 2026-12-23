-- Audit trail: the Social Security numbers that importing a patient form wrote into its entries are removed
--
-- Fork migration step 2026122220 (package AUDIT-SSN, docs/port-notes/AUDIT-SSN.md; owner, 2026-12-22: "Remove the numbers"). The form import
-- window, Open Dental's and this program's up to 0.5.3, wrote one Sheet Edit (PermType 42) audit trail entry with a line for each field it
-- changed, among them "SSN changed from '<old>' to '<new>'". Each such line becomes "SSN changed", as the program writes it now; the entry keeps
-- its date, user, patient and other lines. This changes rows of Open Dental's table, once, by the owner's decision, and only a backup can undo
-- it. The values are what a person typed, so the line is taken to its end, whatever it holds; it starts the text or follows a line break. A
-- value may hold line breaks too: every field's line has " changed from '", so a following line with text and without those words belongs to
-- the value and goes with it; the line break before the next field, or at the end of the text, stays. The old hash of such an entry goes
-- first: it has no key, so the number could be found again by trying them all. Cut off between the two statements or run again, the step ends
-- the same. The log gives counts only. No table or column changes.

-- log: Deleted the old hashes of the audit trail entries below ({rows} rows)
DELETE `securityloghash` FROM `securityloghash` INNER JOIN `securitylog` ON `securitylog`.`SecurityLogNum`=`securityloghash`.`SecurityLogNum`
WHERE `securitylog`.`PermType`=42 AND `securitylog`.`LogText` REGEXP '(?-i)(?<![^\\r\\n])SSN changed from ''[^\\r\\n]*(?:[\\r\\n]+(?![^\\r\\n]* changed from '')[^\\r\\n]+)*';

-- log: Removed the Social Security numbers from the audit trail entries of imported forms ({rows} rows)
UPDATE `securitylog` SET `LogText`=REGEXP_REPLACE(`LogText`,'(?-i)(?<![^\\r\\n])SSN changed from ''[^\\r\\n]*(?:[\\r\\n]+(?![^\\r\\n]* changed from '')[^\\r\\n]+)*','SSN changed')
WHERE `PermType`=42 AND `LogText` REGEXP '(?-i)(?<![^\\r\\n])SSN changed from ''[^\\r\\n]*(?:[\\r\\n]+(?![^\\r\\n]* changed from '')[^\\r\\n]+)*';
