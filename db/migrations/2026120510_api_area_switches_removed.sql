-- Routine maintenance goes through the OpenPMS API on every computer: the switch rows of before are removed
--
-- Fork migration step 2026120510 (package MAINT-API-2, docs/specs/maintenance-api.md, section 5; owner, 2026-12-05: "it's auto switched at
-- next release. No need for extra configuration."). From this release an area routed to the OpenPMS API goes through the API on every
-- computer, with no setting. This step removes the office-wide switch rows MAINT-API-1 read (`ApiAreaRouted<Area>` in the program's own
-- settings table), which nothing reads any more. It is also the level that comes with routing maintenance (ApiRouting.GetStepLevel): a
-- computer still on an earlier release finds this level unknown and stops at the version guard, so it never writes the maintenance tables
-- itself while the others write them through the API. Safe to run again. No Open Dental table changes.

-- log: Removed the switches of the areas routed to the OpenPMS API ({rows} rows)
DELETE FROM `forksetting` WHERE `SettingKey` LIKE 'ApiAreaRouted%';
