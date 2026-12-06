-- Listen to Call Recordings for the user groups with Security Admin
--
-- Fork migration step 2026120520 (a follow-up of package API-PERMS, docs/specs/openpms-api-permissions.md, section 5; owner, 2026-12-05:
-- the Admin group gets it by default). Step 2026112801 gave CallRecordingListen (10201) to no group, so nobody could play a call recording
-- until an administrator ticked it in Security. This step gives it to every user group that has Security Admin (24), as the routine
-- maintenance grants do (2026110206). Only missing rows are inserted (FKey 0, NewerDate 0001-01-01, NewerDays 0), group by group in
-- UserGroupNum order, the same rows as CallRecordingListenGrant.Plan, which the adoption tools use to preview and check this step. A Security
-- Admin row's FKey or date limit does not matter. Safe to run again: a second run inserts nothing. The runner runs it once per database, so
-- a grant an administrator removes later is not given back. No schema change. The "-- log:" line is what the adoption log shows when the
-- statement inserts a row.

-- log: Granted CallRecordingListen to {rows} user group(s) with SecurityAdmin
INSERT INTO `grouppermission` (`NewerDate`,`NewerDays`,`UserGroupNum`,`PermType`,`FKey`)
SELECT '0001-01-01',0,src.`UserGroupNum`,10201,0
FROM (SELECT DISTINCT `UserGroupNum` FROM `grouppermission` WHERE `PermType`=24) src
WHERE NOT EXISTS (SELECT 1 FROM `grouppermission` gp WHERE gp.`UserGroupNum`=src.`UserGroupNum` AND gp.`PermType`=10201)
ORDER BY src.`UserGroupNum`;
