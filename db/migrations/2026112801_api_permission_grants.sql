-- OpenPMS API permissions: grant Communication Contacts, Workflow Setup and Analytics Drill Down to the groups with their stand-ins
--
-- Fork migration step 2026112801 (package API-PERMS, docs/specs/openpms-api-permissions.md; a SQL step since SQL-3). The OpenPMS API used
-- Open Dental permissions as stand-ins for four features of its own; this step gives three of the new fork-only permissions to the user
-- groups that hold those stand-ins, so nobody loses access on upgrade:
--   CommContacts (10200)       to every group with CommlogCreate (193) or CommlogEdit (43);
--   WorkflowSetup (10202)      to every group with EServicesSetup (91);
--   AnalyticsDrillDown (10203) to every group with UserQuery (19).
-- CallRecordingListen (10201) goes to no group: an administrator grants it deliberately.
-- Only missing rows are inserted (FKey 0, NewerDate 0001-01-01, NewerDays 0, as the other grant steps write theirs), rule by rule and group
-- by group in UserGroupNum order, the same rows as ApiPermissionGrants.Plan, which the adoption tools use to preview and check this step.
-- A source row's FKey or date limit does not matter. Safe to run again: a second run inserts nothing. The runner runs it once per
-- database, so a grant an administrator removes later is not given back. No schema change. Each "-- log:" line is what the adoption
-- log shows for the statement after it when it inserts a row (the adoption runbook, steps 0.2 and 4).

-- log: Granted CommContacts to {rows} user group(s) with CommlogCreate or CommlogEdit
INSERT INTO `grouppermission` (`NewerDate`,`NewerDays`,`UserGroupNum`,`PermType`,`FKey`)
SELECT '0001-01-01',0,src.`UserGroupNum`,10200,0
FROM (SELECT DISTINCT `UserGroupNum` FROM `grouppermission` WHERE `PermType` IN (193,43)) src
WHERE NOT EXISTS (SELECT 1 FROM `grouppermission` gp WHERE gp.`UserGroupNum`=src.`UserGroupNum` AND gp.`PermType`=10200)
ORDER BY src.`UserGroupNum`;

-- log: Granted WorkflowSetup to {rows} user group(s) with EServicesSetup
INSERT INTO `grouppermission` (`NewerDate`,`NewerDays`,`UserGroupNum`,`PermType`,`FKey`)
SELECT '0001-01-01',0,src.`UserGroupNum`,10202,0
FROM (SELECT DISTINCT `UserGroupNum` FROM `grouppermission` WHERE `PermType`=91) src
WHERE NOT EXISTS (SELECT 1 FROM `grouppermission` gp WHERE gp.`UserGroupNum`=src.`UserGroupNum` AND gp.`PermType`=10202)
ORDER BY src.`UserGroupNum`;

-- log: Granted AnalyticsDrillDown to {rows} user group(s) with UserQuery
INSERT INTO `grouppermission` (`NewerDate`,`NewerDays`,`UserGroupNum`,`PermType`,`FKey`)
SELECT '0001-01-01',0,src.`UserGroupNum`,10203,0
FROM (SELECT DISTINCT `UserGroupNum` FROM `grouppermission` WHERE `PermType`=19) src
WHERE NOT EXISTS (SELECT 1 FROM `grouppermission` gp WHERE gp.`UserGroupNum`=src.`UserGroupNum` AND gp.`PermType`=10203)
ORDER BY src.`UserGroupNum`;
