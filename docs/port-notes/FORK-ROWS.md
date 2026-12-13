# FORK-ROWS: the program's permission grants and release rows out of Open Dental's tables (FORK-ROWS-1, built)

Design: [fork-rows.md](../specs/fork-rows.md), from the owner's decision of 2026-12-12 ("Do the program's own permission numbers and release
rows still in Open Dental's tables"; the answers in [owner-questions.md](../decisions/owner-questions.md), "FORK-ROWS (2026-12-12)"). This is
FORK-ROWS-1; FORK-ROWS-2, in the release after it, stops writing the release rows to `documentmisc` and deletes them (design, section 4.5).

## Done

- **Step 2026121241** (`db/migrations/2026121241_fork_group_permissions.sql`): the table `forkgrouppermission` (`grouppermission`'s columns,
  keyed by `ForkGroupPermNum`), declared by `ForkPermissionTables`; every grant of a `PermType` from 10000 is copied with its dates and FKey,
  in key order, and a `grouppermission` row is deleted only once an equal row is in the new table, so a run cut off after the copy ends the
  same when run again. Safe to run twice.
- **Step 2026121242** (`db/migrations/2026121242_fork_release_parts.sql`): the table `forkreleasepart` (one row per part type and file
  name), declared by `ForkReleaseTables`; the published release is copied out of `documentmisc` (types 103, 102, 101, 100 to part types 3,
  2, 1, 0, in that order, so a manifest never stands without its segments); it deletes nothing.
- `db/init/new-database.sql` regenerated (470 tables, level 2026121242; the new database's grants of the program's permissions are in
  `forkgrouppermission`, `forkreleasepart` empty).
- **Grants** (`GroupPermissions`): every write goes to the table of its permission (`ForkEnums.IsForkOnly`): `Insert`, `Update`, `Delete`,
  their `NoCache` forms (the Central Manager's sync), `Sync` (split by kind, keys handed back to the caller's objects), `RemovePermission`,
  `GiveUserGroupPermissionAll`, `DeleteForPermTypeAndUserGroup`. Reads take `grouppermission` below 10000 and `forkgrouppermission` from
  10000, so a stray grant of the program's numbers left in `grouppermission` grants nothing. Before step 2026121241 has run (a test database
  with Open Dental's schema only) the reads take `grouppermission` as it is. `InventoryTracking`'s first-save grant, `UserGroups.Delete`
  (both tables), the date-limit maintenance check (`NewerDays`, both tables) and the Central Manager (it syncs only a database of its own
  `ForkSchemaLevel`, `CentralSyncHelper.GetSchemaLevelRefusal`) follow.
- **Release channel** (`ForkReleaseParts`, new): the manifest and segments of each part, `Replace` (segments first, manifest last, Middle
  Tier on the server). `ForkReleases` publishes and reads through it; during FORK-ROWS-1 `Publish` then writes the same rows to
  `documentmisc` for releases before it (`PublishForOlderReleases`); a failure there leaves the release published and says so
  (`ReleaseManifest.PublishWarning`, shown and logged by `PrefL.PublishRelease`). The program reads only `forkreleasepart`. Recopy's question
  for an unreadable manifest names both tables.
- **Backup:** `forkreleasepart` is copied one row at a time, as `documentmisc` (`MiscData.IsBackedUpOneRowAtATime`).
- **No rows left behind:** `ForkRowsCheck` finds a grant of the program's permissions in `grouppermission` or a missing table; the adoption
  row check (`AdoptionRowCheck`, "Program permissions:") holds `forkgrouppermission` to exactly the grants migration-preview lists (the grant
  plans now preview `forkgrouppermission` rows) and requires none left in `grouppermission`; `forkreleasepart` is held empty under "Fork
  tables:". `allowed-differences.adoption.json` has a `TableAdded` rule for each.
- **API client:** the pin moved to the specification commit with `/grouppermissions` over both tables (`tools/api-client/spec-pin.txt`).

## Choices made

- **Grant steps before 2026121241 keep writing `grouppermission`**, as they did when released: step 2026121241 moves their rows. A grant
  step added later writes `forkgrouppermission`.
- **Reads tolerate a database without `forkgrouppermission`** (an Open Dental reference database in a test, or a database between the
  program's start and its migration), writes do not: a write of the program's permission into a database without the table fails, rather
  than leaving a row in Open Dental's table.
- **Release rows in both tables for one release:** a computer still on an earlier release finds the update where it looks; the program
  itself never reads `documentmisc` for a release again.

## Tests

- New assembly `tests/FORKROWSTests` (`DoNotParallelize`; scratch databases `forkrows_<run>_db`): `RoutingTests` (no database: each
  `EnumPermType` to its table, no fork value takes dates, `SplitByTable`, the row types, the part types and step 2026121242's copy order),
  `GroupPermissionDbTests` (every writer lands in its table only, cache and Security read both, a stray row is ignored, Set All and Set None,
  deleting a user group, inventory tracking's grant once) and `ReleasePartDbTests` (`Replace` and the readers; a publish writes both tables
  and an older reader finds the same release; step 2026121242 copies a release published before FORK-ROWS, which then downloads and verifies
  from the new table).
- `tests/ForkMigrationTests/ForkRowsStepTests.cs`: both steps against their declarations, levels, README rows, adoption rules and
  `new-database.sql`; on scratch databases the grants move with their columns, equal rows stay two, a cut-off run ends the same, a second run
  changes nothing; the release rows go to their part types in publishing order, the newest row of a name, `documentmisc` kept, and a
  second run copies nothing; an Open Dental database gets only the tables.
- Changed: `ApiPermissionGrantStepTests` (the new database's grants rebuilt as before step 2026121241), `InventoryTests` (the grant's
  table), `ReleaseFlowTests` (the release in `forkreleasepart`), `MiddleTierMockTests` (`ForkReleaseParts.Replace` over the Middle Tier),
  `UnitTests` (`CentralManagerTests`: the level check), `AdoptionValidation.Tests` (the "Program permissions:" row check, tampered),
  `DbGrantsTests` (texts), `tools/test_sql_tools.py` (both SQL files twice with `sql_steps.py`).
