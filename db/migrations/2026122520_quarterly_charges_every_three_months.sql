-- Quarterly repeating charges: from now on every three months
--
-- Fork migration step 2026122520 (docs/specs/api-ledger.md, section 9, number 88; owner, 2026-12-25: "Yes, every three"). A quarterly repeating
-- charge was billed every four months, counted from its start date; now it is billed every three, counted from the patient's last charge. The
-- OpenPMS API makes these charges, and its new version can be installed before this release. So the row RepeatChargeQuarterlyThreeMonths in the
-- program's settings table forksetting says from when on three months hold: with the row, the API counts three from the last charge; without it,
-- four as before. Its value is the time of this step in UTC, for a person who looks; only that the row is there counts. The program always counts
-- three and does not read it. Safe to run again: the row is written only when it is missing. No Open Dental table changes.

-- log: From now on quarterly repeating charges are billed every three months, counted from the last charge ({rows} row)
INSERT INTO `forksetting` (`SettingKey`,`SettingValue`,`DateTEdit`)
SELECT 'RepeatChargeQuarterlyThreeMonths',DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d %H:%i:%s'),'0001-01-01 00:00:00' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `forksetting` WHERE `SettingKey`='RepeatChargeQuarterlyThreeMonths');
