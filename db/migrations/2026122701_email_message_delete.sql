-- Email Delete for every user group
--
-- Fork migration step 2026122701 (docs/specs/openpms-api-permissions.md; owner, 2026-12-27: "Only for deleting (Recommended)"). Deleting a sent or
-- received e-mail asks for a permission of its own, the fork-only Email Delete (EmailMessageDelete, 10207); the OpenPMS API checks it from this step
-- on. Until now nothing was asked, so everybody could delete. This step gives it to every user group, so that nobody loses it with the update; an
-- administrator takes it from those who should not delete. Only missing rows are inserted (FKey 0, NewerDate 0001-01-01, NewerDays 0), in
-- UserGroupNum order, the same rows as EmailMessageDeleteGrant.Plan, which the adoption tools use to preview and check this step. Safe to run again:
-- a second run inserts nothing. The runner runs it once per database, so a grant that an administrator removes later is not given back. The rows are
-- in the program's own table forkgrouppermission (step 2026121241). No Open Dental table changes. The "-- log:" line is what the adoption log shows
-- when the statement inserts a row.

-- log: Granted EmailMessageDelete to {rows} user group(s), all that did not have it
INSERT INTO `forkgrouppermission` (`NewerDate`,`NewerDays`,`UserGroupNum`,`PermType`,`FKey`)
SELECT '0001-01-01',0,ug.`UserGroupNum`,10207,0
FROM `usergroup` ug
WHERE NOT EXISTS (SELECT 1 FROM `forkgrouppermission` f WHERE f.`UserGroupNum`=ug.`UserGroupNum` AND f.`PermType`=10207)
ORDER BY ug.`UserGroupNum`;
