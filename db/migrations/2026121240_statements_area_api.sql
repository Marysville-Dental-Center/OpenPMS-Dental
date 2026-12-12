-- The statements area and aging go through the OpenPMS API on every computer: the old aging lock is cleared
--
-- Fork migration step 2026121240 (package SP-STMT, docs/specs/scheduled-processes-api.md, section 4; owner, 2026-12-12: "Whole area
-- (Recommended)"). From this release the OpenPMS API is the one writer of statements, their documents and products, e-bills, dunning
-- messages and the stored aging, and it keeps one aging of all families at a time itself. The program no longer sets or clears the aging lock
-- (the preference AgingBeginDateTime, which the removed Clear button of Preferences > Account cleared), so a lock an earlier release left
-- set is cleared here once. It is also the level that comes with routing the area (ApiRouting.GetStepLevel): a computer still on an earlier
-- release finds this level unknown and stops at the version guard, so it never writes the area's tables itself while the others write them
-- through the API. Safe to run again. No Open Dental table or column changes.

-- log: Cleared the aging lock the program no longer keeps ({rows} rows)
UPDATE `preference` SET `ValueString`='' WHERE `PrefName`='AgingBeginDateTime' AND `ValueString`<>'';
