-- Quarterly repeating charges: from now on every three months
--
-- Fork migration step 2026122520 (docs/specs/api-ledger.md, section 9; decided). A quarterly repeating
-- charge is billed every three months, counted from the patient's last charge. The
-- OpenPMS API makes these charges. The row RepeatChargeQuarterlyThreeMonths in the
-- program's settings table forksetting tells it that this rule holds for this database.
-- Its value is the time of this step in UTC, for a person who looks; only that the row is there counts. The program
-- does not read it. Safe to run again: the row is written only when it is missing. No Open Dental table changes.

-- log: From now on quarterly repeating charges are billed every three months, counted from the last charge ({rows} row)
INSERT INTO `forksetting` (`SettingKey`,`SettingValue`,`DateTEdit`)
SELECT 'RepeatChargeQuarterlyThreeMonths',DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d %H:%i:%s'),'0001-01-01 00:00:00' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `forksetting` WHERE `SettingKey`='RepeatChargeQuarterlyThreeMonths');
