# Port note: SECLOGHASH, the security log's hash removed

Design: [specs/remove-security-log-hash.md](../specs/remove-security-log-hash.md). Owner decision of 2026-11-28 (the roadmap item "Remove
the security log's hash" and item 8 of "Remove security by obscurity"; [owner-questions.md](../decisions/owner-questions.md)). The
security log's counterpart of [NOHASH](NOHASH.md).

## What changed

- **No hash is written.** `SecurityLogs.MakeLogEntry(SecurityLog)` (where every single-entry overload and `MakeLogEntries` end),
  `MakeLogEntry(permType,listPatNums,logText)` and `MakeLogEntryNoCache` insert the entry and nothing else. The list overload no longer reads
  its entries back (that read only fed the hash): the `EntryLog` rows of `AppointmentCreate` entries take the user, key and source the
  inserted objects hold. `SecurityLogHashes.InsertSecurityLogHash`, `InsertSecurityLogHashNoCache` and `GetHashString` (the unkeyed
  SHA-256) are deleted.
- **No hash is read or checked.** `SecurityLogs.Refresh` (the Audit Trail's query) no longer joins `securityloghash`, so an entry with two
  hash rows shows once and the Rows limit counts entries; the non-column field `SecurityLog.LogHash` is gone. The Audit Trail draws every
  entry in the grid's default colour, on screen and printed.
- **The grid's logic left the form.** `OpenPmsDentalBusiness/Misc/AuditTrailGrid.cs` makes the Audit Trail's columns and rows (as
  `MaintHistoryGrid` does for its window); `FormAudit.FillGrid` keeps the query, the user names and a User Query's double click.
- **Kept:** the `securityloghash` table and its rows, `SecurityLogHash`, its generated CRUD and the `SecurityLogHashes` methods that only
  move rows (`GetOne`, `Insert`, `InsertNoCache`, `InsertMany`, `DeleteWithMaxPriKey`, `DeleteForSecurityLogEntries`). Remove old data still
  deletes the hash rows of the entries it deletes. No fork migration step: no schema or row changes. The comments that described the hash
  (`SecurityLogs`, `SecurityLogHash`, the merge list in `Patients.cs`) say what is true now.
- **Adoption expects no change to `securityloghash`.** `AdoptionRowCheck` requires the table identical row by row; the whole-table rule
  for it left `allowed-differences.adoption.json` and `ArrayWholeTables`; the rehearsal no longer snapshots it, so I4 and X2 compare it by its
  report, and X2 no longer counts `LogHash` differences.

## Tests

- New: `BAUDITTests.SecurityLogNoHashDbTests` (every write path writes no hash row; `AppointmentCreate` entry logs on both paths; `Refresh`
  shows each entry once and honours its limit with one or two hash rows; Remove old data deletes old entries with their hash rows),
  `BAUDITTests.AuditTrailGridTests` (no database: every row black, the columns and texts of the window), `NoHqTests.SecurityLogHashRemovedTests`
  (by reflection: the hash methods and `SecurityLog.LogHash` are gone, the table type, CRUD and row-moving methods stay; `FormAudit.cs`
  colours no row).
- Changed to expect no hash row: `BAUDITTests.PatientAuditDbTests` (the bulk clinic change), `ImagingCaptureTests` (three entries),
  `M2SHELLTests` (`DuplicateBlockoutDbTests`, `PatientSelectedAuditTests`), `ReleaseFlowTests.ReplaceUnreadableDbTests`.
- Adoption, stricter: `M201Tests.Migration26_1DbTests` and `P262SchemaTests.Adoption26_2DbTests` hold `securityloghash` unchanged;
  `RehearsalIntegrationTests`: the repeated step 4 leaves the report identical, and the negative control's added hash row fails both the row
  check and the report comparison.

## Checked

On 2026-11-29, in this package's worktree: the full build of `OpenDental.Local.slnf` (Debug, x64) through the build lane, 0 errors; the
gate `tools/run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput -Include ForkMigrationTests,AdoptionValidation.Tests`: 127
assemblies, 11,453 of 11,629 tests passed, 0 failed, 176 skipped (tests that need release output, published documents, a screen or an
opt-in variable), among them `BAUDITTests` 38/38, `NoHqTests` 143/143, `AdoptionValidation.Tests` 70/70, `ForkMigrationTests` 65/67,
`UnitTests` 1,728/1,731, `UiRefreshTests` 383/440 and `WindowChecksTests` 31/75 (the rest skipped). `python -I tools/check_doc_links.py`:
no broken link.

## Gallery

`UiRefreshTests.AuditTrailGalleryTests` (opt-in, `OPMS_UI_AUDIT_GALLERY`) draws FormAudit through `FitGallery` with ten synthetic entries,
before and after, at 100% and 150% (`tools/New-UiGallery.ps1` makes the page). FitGallery fills FormAudit's grid only when
`OPMS_UI_AUDIT_GALLERY_ENTRIES` asks, so FormAudit's other pictures (`UiApproved/baseline.tsv`) stay as they are. The before pictures colour
red the entries flagged as having no matching hash row, as the old rule did; the unkeyed hash is not in the code any more. Audit: only the
red rows differ (2.2% of the pixels at 100%, 1.0% at 150%); the layout is unchanged. At 150% the harness draws the grid's text at the test
process's 96 dpi while it sizes the rows at the scale, in both pictures alike; that is the harness, not this change. The owner reviews the
gallery with the others; an approval then goes to `approved.tsv`.

## Review

The design was reviewed by a separate agent before implementation; its findings and how they were applied are in the design's Review
section.

## Judgment calls

None needed the owner. Each is the conservative one, as NOHASH chose: the table, its rows, the CRUD and the row-moving methods stay; Remove
old data keeps deleting the hash rows of the entries it removes. `SecurityLog.LogHash`, a public field of the business assembly that was
never a column, is removed; a program outside this repository that compiled against it would need that line removed.
