# Port note: FORKSET (the program's own settings table)

Why: the owner's answers of 2026-11-29 ("All as recommended", [specs/crm.md](../specs/crm.md) 12.15, answer 9): the program's own settings
move out of Open Dental's `preference` table into a fork table of the program's own, starting with the CRM's. Design:
[specs/fork-settings-table.md](../specs/fork-settings-table.md), approved in its review of 2026-11-29 (the bookkeeping rows stay in
`preference` for good; no cache yet). The inbox wait colours are the OpenPMS API's practice setting (crm.md 12.15, answer 5) and are not added.

## What changes

1. **The table** (`OpenPmsDentalBusiness`):
   - the fork-only table `forksetting` (`ForkSettingNum`, `SettingKey` unique, `SettingValue` text, `DateTEdit`), declared in
     `ForkSettingTables` (a `ForkTableSet`), created by the **SQL step** `db/migrations/2026112911_fork_settings.sql` (level 2026112911;
     2026112912 to 2026112919 kept). Its first statement is `CREATE TABLE IF NOT EXISTS` followed by the declaration, character for
     character, which a test holds it to;
   - then the step copies `ForkCrmRefreshSeconds` to the row `CrmRefreshSeconds` and `ForkCrmPollActiveMinutes` to `CrmPollActiveMinutes`
     (`INSERT ... SELECT ... WHERE NOT EXISTS`, the value as it is, `DateTEdit` `0001-01-01`, the highest `PrefNum` when a name is there
     twice; a row already in `forksetting` wins) and deletes each preference row once its value is in `forksetting`. Each statement has a
     `-- log:` line, so on an Open Dental database, which has neither row, the step logs only its `CREATE TABLE`;
   - table class `ForkSetting`, generated CRUD `ForkSettingCrud` (xCrudGenerator, `crud=ForkSetting`).
2. **`ForkSettings`** (`Data Interface/ForkSettings.cs`, `#nullable enable`, no static state): `GetValue`, `GetValues` (one query) and
   `GetRows`, and `Save`, the table's one writer. Middle Tier aware; every statement with parameters on a connection of its own. `Save`
   checks the permission it is given on the server side, refuses the whole list for a bad key (1 to 64 ASCII letters and digits, a capital
   first), a bad value (over 4,000 characters, a control character but tab), a key twice (without case) or more than 20 keys; writes only
   the values that changed (ordinal) with `INSERT ... ON DUPLICATE KEY UPDATE` and `NOW()`; and writes one security-log entry naming each
   changed key with its old and new value. Not cached.
3. **The CRM** (`CrmRefreshSetting` in `Api/Comm/CrmSession.cs`): `Read()` returns both values (`CrmRefreshValues`) from one
   `ForkSettings.GetValues`, `FromValues` applies the defaults and bounds; `SaveBoth` and `Save` save through `ForkSettings.Save` with Setup
   and the prefix `CRM settings`. No `PrefC` and no signal any more. `PrefName` and `PrefNameActiveMinutes` stay as the names before
   FORKSET, for the step's test.
   - `CrmHost` reads the values when the CRM starts and at each refresh and keeps them in instance fields; the activity gate uses the kept
     value. A failed read is logged once (the exception's type only) and the last values stay.
   - Setup > CRM looks the same. `FrmCrmSettings()` opens with `Read()`; a refused save (no Setup on the server side) shows its message. The
     menu no longer writes "CRM refresh settings" on every OK: the save writes its entry, only when a value changed.
4. **Files beside the code**: `db/init/new-database.sql` regenerated (`tools/New-InitSql.ps1`, 464 tables, level 2026112911;
   `python -I tools/initsql.py check`: byte for byte); the adoption rule `TableAdded forksetting`; the migrations README (the step's row and
   the one exception: the migration bookkeeping rows stay in `preference`); the adoption runbook; crm.md 11.5, 11.6 and 12.7 and the CRM-1
   port note; the roadmap (the item listing the 14 other `Fork*` rows still to move, and the done entry). The new test project is in
   `OpenDental.sln` and `OpenDental.Local.slnf`.

## Decisions the build took

- The keys drop the `Fork` prefix (the table says whose they are).
- A failed read of the CRM's settings logs the exception's type, not its message: a database message can quote values.
- DEVSET's step test asserted its step was above every level; it now allows a later package's step above its kept range (2026112909), and
  FORKSET's test does the same for 2026112919.

## Tests

- **`tests/FORKSETTests`** (new, `[assembly: DoNotParallelize]`; one scratch database `forkset_<run>_db`, a 24.3.63 seed through the fork
  migration runner, dropped afterwards): the rules without a database (keys, values, whole-list refusals, changes, the log text, the CRM's
  defaults and bounds, no preference access left in `CrmRefreshSetting`); on the database the save with parameters, unchanged and changed
  values, edit times, the log entries, a change of case, a refused save, a user without Setup, the unique key, `GetValues`, the CRM's save
  and read through the table and not `preference`, and the declaration with `ForkTables` and `SchemaVerifier`.
- **`tests/ForkMigrationTests/ForkSettingStepTests.cs`**: the step's file, level, name and statements (the declaration, the four log
  lines), the table class, the adoption rule, the README, the design and `new-database.sql`; on scratch databases the move (other preference
  rows untouched, a second run changes nothing), an Open Dental database (only the table, `preference` checksum unchanged), and a row
  already in `forksetting`.
- `tools/test_sql_tools.py` passes (the step parses and applies with `sql_steps.py`).

## Gate

A full build of `OpenDental.Local.slnf` (Debug | x64, analyzers on): 0 errors. `toolsun-tests.ps1 -Mode Core -Platform x64
-RequireBuildOutput` (2026-11-30): 129 assemblies, 11,785 tests, 11,645 passed, 139 skipped, 1 failed: M2MISCTests'
`Cancel_RunParallelPool_StartsNoFurtherAction_NoWriteAfterTheCancel_ParentStops`, a timing test that passed when run again (the assembly
98 of 98), not touched by this package. FORKSETTests 15 of 15. The migration suites (`-Include ForkMigrationTests,M201Tests`):
ForkMigrationTests 77 passed, 2 skipped; M201Tests 24 passed, 2 skipped; NoHqTests 143 passed. `tools/test_sql_tools.py`: 11 passed.
