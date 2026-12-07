-- Patient Services Setup for the user groups with Setup
--
-- Fork migration step 2026120701 (package API-SET, docs/specs/api-practice-settings.md, section 6; owner, 2026-12-07: "One: Patient Services
-- Setup", granted to "Groups that hold Setup"). Open PMS has no eServices: the new fork-only permission Patient Services Setup
-- (PatientServicesSetup, 10206) guards saving the settings and rules of what patients do on their own (online booking, the forms they owe, the
-- patient app), which the OpenPMS API checks in place of eServices Setup. This step gives it to every user group that has Setup (8), as the
-- Image Adjust Presets grant does, so whoever sets up the practice today can set these too. Only missing rows are inserted (FKey 0, NewerDate
-- 0001-01-01, NewerDays 0), group by group in UserGroupNum order, the same rows as PatientServicesSetupGrant.Plan, which the adoption tools
-- use to preview and check this step. A Setup row's FKey or date limit does not matter. Safe to run again: a second run inserts nothing. The
-- runner runs it once per database, so a grant an administrator removes later is not given back. No schema change. The "-- log:" line is
-- what the adoption log shows when the statement inserts a row.

-- log: Granted PatientServicesSetup to {rows} user group(s) with Setup
INSERT INTO `grouppermission` (`NewerDate`,`NewerDays`,`UserGroupNum`,`PermType`,`FKey`)
SELECT '0001-01-01',0,src.`UserGroupNum`,10206,0
FROM (SELECT DISTINCT `UserGroupNum` FROM `grouppermission` WHERE `PermType`=8) src
WHERE NOT EXISTS (SELECT 1 FROM `grouppermission` gp WHERE gp.`UserGroupNum`=src.`UserGroupNum` AND gp.`PermType`=10206)
ORDER BY src.`UserGroupNum`;
