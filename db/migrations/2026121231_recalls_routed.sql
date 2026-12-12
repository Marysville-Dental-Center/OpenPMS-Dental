-- The recalls area goes through the OpenPMS API on every computer: the level that comes with routing it
--
-- Fork migration step 2026121231 (package SP-RECALL, docs/specs/scheduled-processes-api.md, section 3; owner, 2026-12-12: "Whole area
-- (Recommended)"). From this release every write of the recalls area (recall, recalltype, recalltrigger, and the automatic Prophy and Perio
-- switch) goes through the OpenPMS API, which keeps the one recall rule. This step is the level that comes with routing it
-- (ApiRouting.GetStepLevel): a computer still on an earlier release finds this level unknown and stops at the version guard, so it never writes
-- the recall tables itself while the others write them through the API. It changes no data: it removes a switch row for the area, which no
-- release wrote (areas have no switch since step 2026120510). Safe to run again. No Open Dental table changes.

-- log: The recalls area is routed to the OpenPMS API ({rows} switch rows removed)
DELETE FROM `forksetting` WHERE `SettingKey` = 'ApiAreaRoutedRecalls';
