# Remove the security log's hash

Owner decision of 2026-11-28 ([owner-questions.md](../decisions/owner-questions.md), "whether the OpenPMS API should write the security
log's hash"; the roadmap's "Smaller items" and item 8 of "Remove security by obscurity"): the OpenPMS API writes security-log entries
without the hash, and the program is to remove it too. The program stops writing `securityloghash` rows and the Audit Trail stops colouring
entries; the table stays, with its rows, so the schema still matches Open Dental's. Package **SECLOGHASH**. It is the security log's
counterpart of [remove-tamper-detection.md](remove-tamper-detection.md) (NOHASH, 0.1.1), and follows it: the schema and the stored values
stay, nothing computes or checks them.

## What Open Dental does, and what this program does today

Every `securitylog` entry the program writes gets a row in `securityloghash` (`SecurityLogHashNum`, `SecurityLogNum`, `LogHash`):
`SecurityLogHashes.GetHashString` is the Base64 SHA-256, without a key, of the entry's permission number, user, time, text, patient and
previous time (when set). The row is written right after the entry, from a fresh read of it (the database sets the time). The Audit Trail
(`FormAudit`) reads each entry with its `LogHash` (`SecurityLogs.Refresh` joins `securityloghash`), computes the hash again and draws the
row in red when the two differ: an entry with no hash row, a changed entry, or an entry written by another program.

What it protects is weak: there is no key, so anyone who can write SQL can change an entry and compute a matching hash, or delete both
rows. It costs a second insert and a read-back on every audit entry, and it already shows every entry the OpenPMS API writes in red. The
audit trail's real protection is that the program has no way to change or delete entries other than its administration's own tool (Remove
old data in the Backup window, behind the Backup permission), and, later, permissions the database or the OpenPMS API enforce.

## The change

**Kept (schema rule, "Fork schema changes compose with Open Dental's"):**

- The `securityloghash` table with its definition and every row in it. New entries simply have no row. No migration step: nothing in the
  schema or the stored rows changes.
- The table type `SecurityLogHash`, its CRUD (`Crud/SecurityLogHashCrud.cs`, generated) and the data-interface methods that only move rows:
  `SecurityLogHashes.GetOne`, `Insert`, `InsertNoCache`, `InsertMany`, `DeleteWithMaxPriKey` and `DeleteForSecurityLogEntries`.
- Remove old data (Manage, Backup; `SecurityLogs.DeleteBeforeDateInclusive`) still deletes the `securityloghash` rows of the entries it
  deletes, so it leaves no rows behind for entries that are gone; the window's "SecurityLog/SecurityLogHash" text and its log line stay
  true.
- `LargeTableHelper.BulkInsertSecurityLogHashes` (copies rows to an archive database; no caller, as `S3a-1` recorded), the logging of a
  failed `securityloghash` insert in `DataConnection`, xCrudGenerator's and DocumentationBuilder's table names, the frozen legacy
  `ConvertDatabases` chain, Open Dental's reference schemas and `db/init/new-database.sql` (the table, with no rows), and the scratch-database
  resets in the tests that list the table.

**Removed:**

| Part | Where |
|---|---|
| Writing the hash | `SecurityLogHashes.InsertSecurityLogHash` and `InsertSecurityLogHashNoCache`; their calls in `SecurityLogs.MakeLogEntry(SecurityLog)` (every single-entry overload, and `MakeLogEntries`, end there) and `SecurityLogs.MakeLogEntryNoCache`; the hash list in `SecurityLogs.MakeLogEntry(permType,listPatNums,logText)` (one insert per patient; the bulk clinic change calls it in batches of 500), and with it the read-back of the inserted entries that only fed the hash (the `EntryLog` rows of `AppointmentCreate` entries are made from the inserted objects, which hold the same user, key and source) |
| The hash function | `SecurityLogHashes.GetHashString` |
| Reading the hash | the `LEFT JOIN securityloghash` and the `LogHash` column in `SecurityLogs.Refresh` (the Audit Trail's query), and the field `SecurityLog.LogHash` (not a database column: `IsNotDbColumn`; the generated CRUD does not change) |
| The colour | `FormAudit.FillGrid`'s check that drew a row in red; the printed Audit Trail (the grid's own printing) loses it too |

`SecurityLogs.GetOne` loses its only caller (`InsertSecurityLogHash`) and stays, as a data-interface read. The comments that describe the
hash are brought up to date: `SecurityLogs.GetOne` and `MakeLogEntry(SecurityLog)`, the table type `SecurityLogHash` (Open Dental writes
the rows; this program neither writes nor reads them), and the patient merge's table list in `Patients.cs`, which leaves
`securitylog.PatNum` out "because it would show red in the audit trail": the behaviour stays (history is kept as it was written), only
the reason changes.

**Moved, so the rule is testable without a window:** the Audit Trail's columns and rows are made by a new
`OpenPmsDentalBusiness/Misc/AuditTrailGrid.cs` (namespace `OpenPmsDentalBusiness`, the pattern of `Misc/Maintenance/MaintHistoryGrid.cs`;
`GridRow` and `GridColumn` live in the business layer): `GetColumns(translationName)` and `MakeRow(securityLog,userName)`, with the texts
`FillGrid` writes today (the module permissions' "...Viewed" names, a User Query's first 200 characters, a blank log source for None, no
Last Edit before 1880). The form keeps the database read, the user name look-up (its "Unknown(n)" text) and the double-click action of a
User Query row (`row.Tag`). Every row keeps the grid's default text colour (`GridRow.ColorText`, black).

**Not part of this change:** the other unkeyed hashes the roadmap lists as still to decide (`GatedSettingsHash.cs`,
`ChartLetters.LogHashMismatch`); the signatures (item 7); the `SecurityHash` columns (already NOHASH).

## Effect on data, on adoption and on Open Dental

- A database keeps the hash rows of the entries written before this version; entries written from this version on, and every entry the
  OpenPMS API writes, have none. Nothing reads the rows.
- **Adoption** (`Adoption.Run`) writes its one security-log entry as before, now without a hash row, so adoption no longer changes
  `securityloghash` at all (nothing else writes one: no fork migration step, no `.sql` step, not the synthetic generator):
  - `AdoptionRowCheck.CheckSecurityLogHash` expects `securityloghash` identical row by row (it failed on removed or changed rows and on
    added rows for entries adoption did not write; now any added row fails too). Its line reads "securityloghash: identical row by row (the
    program no longer writes it)." The class summary changes with it.
  - (The rule and the table's place in that list came back with fork step 2026122220 (and serve step 2026122310, card tokens, the same way), which deletes the hashes of the entries it removes Social
    Security numbers from; the row check allows exactly those: [AUDIT-SSN](../port-notes/AUDIT-SSN.md).)
  - `allowed-differences.adoption.json` loses its whole-table rule for `securityloghash`, and `AdoptionRowCheck.ArrayWholeTables` loses the
    table with it (`Migration26_1Tests` requires the two lists to be equal), so the report comparison of runbook step 6 fails on any change
    too. The rules file's description names the whole tables.
  - The rehearsal (`Rehearsal.cs`): `securityloghash` leaves `ArraySnapshotTables`, the tables that hold the time of adoption, which also
    feeds `GetTimeOfAdoptionRules` (X2 and the resumed-adoption test). Every place that read it from the `_snap` database or left it out of
    the report goes with it: in I4 (`IdempotencePass`) the report filter keeps out only `securitylog`, `diffLogHash` and its loop entry go
    and the detail text names `securitylog` alone; in X2 (`CompareSnapshots`, `CompareRuns`) the `securityloghash` comparison and
    `countLogHashes` go, and the comment and detail text say "preference and securitylog row by row". `securityloghash` is then compared by
    its report like every other table, and must be identical.
  - `HeadlessAdoption`'s log line and `AdoptionValidation`'s help text (`Program.cs`) keep naming `securityloghash` among the tables the row
    check covers (it still checks it, now as unchanged).
- **Open Dental** reading such a database would show this program's newer entries in red in its Audit Trail, as it already shows the
  OpenPMS API's. That is what the owner chose; the schema still matches, and Open Dental's next schema applies on top.
- **Middle Tier and the reporting server:** the removed methods ran on the server, and `Refresh` runs where it ran before
  (`ReportsComplex.RunFuncOnReportServer`); client and server are always the same build.

## What the user sees

The Audit Trail (and its printout) shows every entry in the same black text. Entries written by the OpenPMS API, and entries from before
an adoption or edited outside the program, are no longer drawn in red. An entry with more than one hash row no longer shows twice, so the
Rows limit returns exactly that many entries. Nothing else in the window changes: same columns, same layout.

## Tests

- **New `BAUDITTests.SecurityLogNoHashDbTests`** (scratch database): every write path, `MakeLogEntry` with a `SecurityLog`, with a
  permission and text, with a list of patients, `MakeLogEntries` and `MakeLogEntryNoCache`, writes its entries and no `securityloghash`
  row; `AppointmentCreate` entries still get their `EntryLog` rows on the single and the list path; `Refresh` returns an entry once whether it
  has no hash row, one or two (rows the test puts in with SQL), honours its row limit, and leaves those rows as they are;
  `DeleteBeforeDateInclusive` deletes the old entries (backdated with SQL: `LogDateTime` is set by the database) with their hash rows and
  keeps the newer entries and theirs.
- **New `BAUDITTests.AuditTrailGridTests`** (no database; `CurrentCulture` and `CurrentUICulture` pinned to en-US, so `Lans.g` never looks
  for a translation and the dates read as expected): every row's text colour is `Color.Black`; the texts `FillGrid` wrote (module names,
  the truncated User Query, a blank None source, an empty Last Edit) stay; `GetColumns` has the nine columns of today with their widths.
- **New `NoHqTests.SecurityLogHashRemovedTests`** (by reflection, as `TamperDetectionRemovedTests`): `SecurityLogHashes` has no
  `GetHashString`, `InsertSecurityLogHash` or `InsertSecurityLogHashNoCache`; `SecurityLog` has no `LogHash`; the `SecurityLogHash` type,
  `SecurityLogHashCrud` and the kept `SecurityLogHashes` methods stay; and `FormAudit.cs` neither names `SecurityLogHashes` nor sets a row
  colour (a scan of that one file, through `RemovedAssembliesTests.GetRepositoryRoot`).
- **Changed to expect no hash row:** `BAUDITTests.PatientAuditDbTests` (the bulk clinic change in batches of 500: every patient logged, no
  hash row), `ImagingCaptureTests` (the capture hook, the capture settings and the session store entries), `M2SHELLTests`
  (`DuplicateBlockoutDbTests`, `PatientSelectedAuditTests`), `ReleaseFlowTests.ReplaceUnreadableDbTests`.
- **Adoption, stricter:** `M201Tests.Migration26_1DbTests` and `P262SchemaTests.Adoption26_2DbTests` take `securityloghash` out of the tables
  adoption may change (its checksum must stay); `AdoptionValidation.Tests.RehearsalIntegrationTests`: the repeated step 4 (which skips
  adoption) leaves the report identical (no difference at all), and the row check's negative control also adds a `securityloghash` row,
  which the row check fails and the report comparison under the rules file no longer allows; `Migration26_1Tests` compares
  `ArrayWholeTables` with the rules file as before. The rehearsal (`RehearsalIntegrationTests`, `SyntheticData.Tests`) passes with I4 and X2
  as above. `VendorDirectTests.EdgeExpress` creates the table as Open Dental has it and needs no change.
- **UI:** the before/after gallery of the Audit Trail at 100% and 150% (`UiRefreshTests.AuditTrailGallery`). `FitGallery` runs no Load and
  has no database, so the gallery asks it, through a variable of its own (as `BrandGallery` does), to fill FormAudit's grid with synthetic
  entries through `AuditTrailGrid`; without the variable FormAudit's picture stays as it is (`tests/WindowChecksTests/UiApproved`'s
  `baseline.tsv` and `approved.tsv` hold it). The before pictures colour red the synthetic entries flagged as having no matching hash row,
  as the old rule did (the unkeyed hash is not brought back into the code); the after pictures are the program's rows. The window's layout
  records do not change: no control moves. The owner reviews the gallery with the others at the end; an approval then goes to
  `approved.tsv` (not by this package).

## Documents

Port note [SECLOGHASH](../port-notes/SECLOGHASH.md); the roadmap (the item moves to "Done in the next version", item 8 of the table marked
done); [release-notes/next.md](../release-notes/next.md); [differences.md](../differences.md) (beside tamper detection); the adoption runbook
("Why steps 3 to 6.1 run without the program", step 4's expected row-check lines, step 6.1); the AdoptionValidation README (its rehearsal and
row-check passages, the stale "rehash's entries" with them) and the SyntheticData README; `CodeBase/Crypto/README.md`; the rules file's
description; and [remove-tamper-detection.md](remove-tamper-detection.md)'s "Not part of this change" (it points here). No how-to guide
mentions the Audit Trail's red entries or the hash, and this removes a behaviour rather than adding a feature, so no new guide; the
project site lists only the 0.1.1 summary. Port notes and reports of earlier packages (B-AUDIT, M1's validation report, S3a-1) are records
and stay as written.

## Review

Reviewed on 2026-11-29 by a separate read-only agent before implementation. Its findings, all applied above: the rehearsal reads
`securityloghash` from the snapshot in I4 and X2 beyond `ArraySnapshotTables`, so those reads and texts go too; the gallery's grid fill
must be opt-in, or FormAudit's approved default picture would change, and a "had no hash" flag on the synthetic entries draws the before
pictures without copying the hash back; `differences.md`, the merge comment in `Patients.cs`, the stale comments in `SecurityLogs`,
`SecurityLogHash` and `AdoptionRowCheck`, the READMEs and the runbook's real section names; the list overload inserts one entry at a time
(the batches are its caller's); the grid logic goes in `Misc` as `MaintHistoryGrid` does, and its test pins the culture; the source scan
uses `RemovedAssembliesTests.GetRepositoryRoot`; old entries are backdated with SQL; the repeated step 4 must leave no difference at all,
and the negative control checks the report comparison too; the Rows limit no longer counts duplicate rows.

## Open points

None for the owner: the decision names the parts. The judgment calls, each the conservative one and the same as NOHASH's: the table, its
rows, the CRUD and the row-moving methods stay; Remove old data keeps deleting the hash rows of the entries it deletes. One for the lead:
`SecurityLog.LogHash` is a public field of the business assembly; a program outside this repository that compiled against it would need
the line removed.
