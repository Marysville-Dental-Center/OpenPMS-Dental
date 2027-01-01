-- The release that saves every area through the OpenPMS API: no earlier version works on this database any more
--
-- Fork migration step 2026123001 (package THE-SWITCH, docs/specs/api-reads.md, section 11; docs/specs/legacy-claims-sending.md, section 9). It does
-- two things. Its level is the mark of the release: a program of an earlier version finds a level that it does not know and stops at its start
-- (ForkVersionGuard), so it never writes the areas' tables beside the API. And it writes the row ClaimsLegacySendingOnly = 1 into the program's
-- settings table forksetting: every program on this database leaves the claims' data to the API, also where Legacy Open Dental claims is on and the
-- program sends the claims itself. The program and the API read it; nobody edits it. Safe to run again: the row is written only when it is missing.
-- No Open Dental table changes.
--
-- A program that is open while this runs would go on writing until it is closed. So Open PMS is closed on every computer first: the step does not
-- run while a computer was heard of in the last 7 minutes (the program notes it every 3 minutes and takes it back when it closes), and gives their
-- numbers (computer.ComputerNum). LastHeartBeat is in the server's own time. A time in the future is no sign of a running program.
-- check: SELECT `ComputerNum` FROM `computer` WHERE `LastHeartBeat` BETWEEN CONVERT_TZ(UTC_TIMESTAMP(),'+00:00','SYSTEM')-INTERVAL 7 MINUTE AND CONVERT_TZ(UTC_TIMESTAMP(),'+00:00','SYSTEM')+INTERVAL 1 MINUTE ORDER BY `ComputerNum`

-- log: Every area is saved through the OpenPMS API from now on, the claims' data too, whoever sends the claims ({rows} row)
INSERT INTO `forksetting` (`SettingKey`,`SettingValue`,`DateTEdit`)
SELECT 'ClaimsLegacySendingOnly','1','0001-01-01 00:00:00' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `forksetting` WHERE `SettingKey`='ClaimsLegacySendingOnly');
