# Port note: FORKSET-2 (the program's other settings move to its settings table)

Why: the owner's answers of 2026-11-29 ("All as recommended", [specs/crm.md](../specs/crm.md) 12.15, answer 9): the program's own settings
leave Open Dental's `preference` table; FORKSET built the table `forksetting` and moved the CRM's two, and "the other Fork* preference rows
follow over time". Design: [specs/fork-settings-table.md](../specs/fork-settings-table.md), section "FORKSET-2: the other settings", approved in
its review of 2026-11-30 with four answers (below).

## What changes

1. **The SQL step** `db/migrations/2026113001_fork_settings_moved.sql` (level 2026113001; 2026113002 to 2026113009 kept): for each of
   fifteen rows, FORKSET's statement copies the value to `forksetting` (`INSERT ... SELECT ... WHERE NOT EXISTS`, the value as it is,
   `DateTEdit` `0001-01-01`, the highest `PrefNum` when a name is there twice; a row already in `forksetting` wins), then deletes each
   preference row once its value is there. Each statement has a `-- log:` line, so on an Open Dental database, which has none of the rows,
   the step "found nothing to change". The rows: the fourteen `Fork*` setting rows (each key is the name without `Fork`) and
   `BillingStatementInserterBarcode` (the same key).
2. **`ForkSettingKeys`** (`Data Interface/ForkSettingKeys.cs`, `#nullable enable`): the fixed catalog of those fifteen keys, each with the
   preference row it came from, its package, the name a person reads in the security log, a formatter that shows a stored value as the owner
   reads it ("On", "30 days", "3000 ms", "Warn"), and its size limit. The DentalXChange identity and the EHR import record have no formatter:
   their entries say only "changed". The EHR record may hold 60,000 bytes in UTF-8 (the column holds 65,535); every other key 4,000
   characters. The CRM's two keys (FORKSET) are not listed and keep FORKSET's rules.
3. **`ForkSettings`**:
   - **The cache.** A nested `ForkSettingCache` (`CacheDictAbs<ForkSetting,string,ForkSetting>`, the whole table by key, without case) and
     its one static instance, the program's established cache mechanism, registered in `Cache.cs` with the preferences: filled, refreshed
     and cleared with `InvalidType.Prefs` in `GetCacheDs`, `FillCache` and `ClearCache`. It is used because five settings are read on hot
     paths: every patient change, every chart paint and module refresh, every signal check, every recall sync and every procedure
     completion. `GetCachedOrDefault(key,default)` reads it, filling it once when nothing did yet; it never throws (a failure reads as the
     default and logs the exception's type). A database without the table (one before step 2026112911, which startup, the version guard and
     the adoption tools fill preferences on) reads as an empty cache with one log line; any other error is thrown. Preferences filled anew
     (`Prefs.PrefCache.GotNewCache`) clear it, so a direct `Prefs.RefreshCache()`, or connecting to another database, makes it read the
     database again at its next use.
   - **`Save`** puts each changed value into the cache of the process that saved (on a Middle Tier client also the client's) and inserts one
     `InvalidType.Prefs` signal when anything changed. Its security-log entry shows a listed key by its display name and its values as a
     person reads them ("Patient selected audit: Off to On", "Inventory expiry alert: 30 days to 45 days"; a missing row written with the value
     it already read as shows the value once, "Inventory tracking: Off"); another key keeps FORKSET's text after its prefix. The prefix may be
     empty only when every key is listed. A key's own limit replaces the 4,000 characters.
4. **The owners** read through `GetCachedOrDefault` and write through `Save`, each with its window's permission; their `PREF_*` constants
   are `KEY_*` with the new keys, and their raw writes and Middle Tier wrappers are gone:

   | Owner | Keys | Permission |
   |---|---|---|
   | `PatientSelectedAudit` (`Misc/Shell26_1.cs`) | `AuditTrailPatientSelected` | Security Admin |
   | `DxcPartnerIdentity` | `DxcPartnerClient`, `DxcPartnerServiceID` (values not logged) | Setup |
   | `EhrValueSetImport` (`Data Interface/EhrCodes.cs`) | `EhrValueSetRelease` (not logged; the import's summary is the entry's prefix) | Setup |
   | `InventoryTracking` | `InventoryTrackingEnabled`, `InventoryExpiryAlertDays` | Setup, checked before the alert links and the grant |
   | `RecallProphyPerioSwitch` | `RecallSwitchProphyPerio` | Setup |
   | `ReplicationDelay` | `ReplicationSignalLookbackMs` (Open Dental's read-delay rows stay preferences) | Setup |
   | `RpProcNote` | `ReportsIncompleteProcsAllNoNotes` | Setup |
   | `StatementAutoSend` | `StatementSendSetupSaved` | Setup |
   | `TimeSyncCheck` (`Misc/WindowsTime.cs`) | `TimeSyncMode` | Setup |
   | `ToothChartExtractionGraphic` | `ToothChartShowCompletedExtractions` | Setup |
   | `WikiStaticExport` | `WikiReadOnlyExportPath`, `WikiReadOnlyAutoExport` | Setup |
   | `StatementInserterBarcode` | `BillingStatementInserterBarcode` | Billing |

5. **The windows** look the same (no gallery: nothing visible changes). Their own audit entries and signals for these settings go:
   Global Security Settings, Clearinghouse edit, Inventory Setup, Recall Types, Server Connections (keeps its read-delay line), Time
   Synchronization, the Chart preferences page, Wiki Setup and Statement Send Setup. The `GetChangeLogLine` helpers of the recall switch, the
   time check and the tooth chart, and `StatementAutoSend.GetSetupSavedHereLogText`, went with them; their display names keep the old
   sentences' wording ("Automatically switch between Prophy and Perio recall", "Check the database server's clock every 4 hours (time
   check)", "Show completed extractions with an X on the tooth chart").
6. **Files beside the code**: `db/init/new-database.sql` regenerated (`tools/New-InitSql.ps1`, level 2026113001, `ForkAdoptedFrom` with the
   new level; it had none of the rows); the migrations README (the step's row; the six bookkeeping rows are now the only rows of the
   program's own in `preference`); the adoption runbook (step 0.11 names the keys, step 4 lists the step); the specs and port notes that
   said a row lives in `preference`; the roadmap.

## Decisions

- Owner, 2026-11-30 (design review): (1) `BillingStatementInserterBarcode` moves too, under the same rule and step; (2) every owner reads
  through the cache, one path; (3) one security-log entry written by `ForkSettings.Save`, readable: the setting's display name and its
  values formatted, not raw stored values, the EHR record and the DentalXChange identity logging no values ("changed"); (4) the EHR record
  stays in `forksetting` with its own 60,000-byte limit in `ForkSettingKeys`.
- The display name and formatter of each key live in `ForkSettingKeys`, which the caller names by its key, rather than being passed with each
  save: `Save` runs on the Middle Tier server, and a formatter cannot cross that call.
- The CRM's keys are not in the catalog, so their entries keep FORKSET's text ("CRM settings: CrmRefreshSeconds 60 to 90"); the CRM's files
  belong to package CRM-1b, which can list them. A CRM save now also signals preferences (one row of `signalod`, harmless).
- The window-check harness (`tests/WindowChecksTests/Harness/ScratchDb.cs`, `IJTests` J14, `PZTests` #5), which must never let the program
  contact a time server, reads `TimeSyncMode` from `forksetting` and the old preference row of a copy from before the step, and stops when
  either is set.

## Tests

- **`tests/FORKSETTests`**: `ForkSettingKeysTests` (no database: the catalog, the readable log text, the two keys without values, the limits
  in characters and bytes) and `ForkSettingCacheDbTests` (the cache filled with the preferences' group and found without case, a direct
  preference refresh, a save updating the saver's cache with one signal and another workstation reading after it, the prefix rule, a database
  without the table; each of the fifteen settings' default with no row, a stored value, a save through its owner with its permission and its
  readable entry, refusals without the permission writing nothing (inventory before its grant), the EHR record up to 60,000 bytes).
- **`tests/ForkMigrationTests/ForkSettingsMovedStepTests.cs`**: the step's file, level, name and thirty statements held to
  `ForkSettingKeys`, the keys, the README, the design and `new-database.sql`; on scratch databases every row moving as it is (the EHR record
  above 4,000 characters, a folder, a duplicated row), the bookkeeping and Open Dental rows staying, a second run changing nothing, an Open
  Dental database unchanged (checksums), and a row already in `forksetting` winning.
- The owners' existing tests read and write `forksetting` and the new log texts: BSERVERTests, BWIKITests, BPRINTTests, EhrTests,
  InventoryTests, M2SHELLTests, ODOPTSTests, P262MiscTests, RegistryTests, SWMAPTests (the v0.0 rows test now runs the two settings steps
  after the renames), ToothChartImageTests, VendorDirectTests and WindowChecksTests.

## Gate

A full build of `OpenDental.Local.slnf` (Debug | x64, analyzers on): 0 errors. `tools\run-tests.ps1 -Mode Core -Platform x64
-RequireBuildOutput -Include ForkMigrationTests,M201Tests` (2026-11-30): 131 assemblies, 11,915 tests, 11,761 passed, 143 skipped, 11
failed: ToothChartImageTests 10 (its scene fixtures saved the extraction graphic as a scene user without Setup; fixed, the fixtures save
as a seed user with Setup, and the assembly then passed 260 of 267, 7 skipped) and M2MISCTests'
`Cancel_RunParallelPool_StartsNoFurtherAction_NoWriteAfterTheCancel_ParentStops`, the timing test FORKSET's gate also met, which passes
when run on its own and touches nothing of this package. FORKSETTests 25 of 25; ForkMigrationTests 84 passed, 2 skipped; M201Tests 24
passed, 2 skipped; InitSqlTests 26 of 26; NoHqTests 143 of 143. `python -I tools/initsql.py check`: the committed `new-database.sql`
writes back byte for byte; `tools/test_sql_tools.py`: 11 passed.
