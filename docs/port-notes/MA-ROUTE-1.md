# Port note: MA-ROUTE-1, part 1 of the setup lists through the OpenPMS API, switched off

Design: [api-setup-lists-1.md](../specs/api-setup-lists-1.md) (sections 5 and 7), on the adapter of [API-ROWS](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `940405e`.
**The program is unchanged:** `ApiArea.SetupLists` is in no release (`ApiRouting.AreasInThisBuild`), so every save below still runs the program's own code.

## Tables and saves

BI/ is `OpenPmsDentalBusiness/Data Interface/`. The tests are in `tests/OpenPmsApiTests`: **R** `SetupListsRowsTests`, **S** `SetupListsSavesTests`, **D** `SetupListsDefinitionTests`.

| Table or save | Method routed (BI/) | Operation | Test |
|---|---|---|---|
| `contact`, `stateabbr`, `letter`, `site`, `county`, `dictcustom`, `equipment`, `languageforeign`, `cert`, `certemployee`, `autonotecontrol` | `Insert`, `Update` (with the old row), `Delete` of each class | get, create, update and delete of each | R `PlainTables_Routed...`; the messages of a row in use; `CertEmployee_TheUserWhoSaves...` |
| `cert`, order | `Certs.SetOrder` | `reorderCerts` | R |
| `pharmclinic` of a prescription | `PharmClinics.Insert` | `createPharmClinic` | R |
| `insplanpreference` | `InsPlanPreferences.UpsertMany`, `DeleteMany` | `setInsPlanPreferences` | R |
| `autonote`: save, category, delete, import | `AutoNotes.SaveWithProcCodes`, `Insert`, `Update`, `UpdateCategory`, `Delete`, `Import` | `createAutoNote`, `updateAutoNote`, `deleteAutoNote`, `importAutoNotes` | R |
| `lettermerge` with `lettermergefield` | `LetterMerges.SaveWithFields`, `Delete` | `saveLetterMerge`, `deleteLetterMerge` | S |
| `pharmacy` with `pharmclinic` | `Pharmacies.SaveWithClinics`, `DeleteObject` | `savePharmacy`, `deletePharmacy` | S |
| `automation` with `automationcondition` | `Automations.SaveWithConditions`, `Delete` | `saveAutomation`, `deleteAutomation` | S |
| `chartview` with `displayfield` | `ChartViews.SaveWithDisplayFields`, `DeleteWithDisplayFields`, `Move` | `saveChartView`, `deleteChartView`, `setChartViewOrder` | S |
| `quickpastecat` with `quickpastenote` | `QuickPasteCats.SaveWithNotes` | `setQuickPasteNotes` | S |
| `fielddeflink` | `FieldDefLinks.Sync` | `replaceFieldDefLinks` | S |
| `displayfield` of a category | `DisplayFields.SaveListForCategory` | `setDisplayFields` | S |
| `displayreport` | `DisplayReports.Sync` | `setDisplayReports` | S |
| `dashboardlayout` with `dashboardcell` | `DashboardLayouts.SetDashboardLayout` | `setDashboardGroup` | S |
| `requiredfield`, `requiredfieldcondition` | `RequiredFields.InsertMany`, `DeleteMany`; `RequiredFieldConditions.SetConditions` | `addRequiredFields`, `removeRequiredFields`, `setRequiredFieldConditions` | S |
| `definition` | `Defs.Insert`, `Update`, `HideDef`, `Delete`, `SetOrder`, `MergeBillingTypes`, `MergeImageCats` | `createDefinition`, `updateDefinition`, `hideDefinition`, `deleteDefinition`, `setDefinitionOrder`, `mergeDefinitions` | D |
| `deflink` | `DefLinks.SetLinks` | `setDefLinks` | D |
| `computer` | `Computers.UpdateHeartBeat`, `ClearHeartBeat`, `ShutDownOthers`, `Delete` | `recordComputerHeartbeat`, `clearComputerHeartbeats`, `deleteComputer` | D |
| `computerpref` | `ComputerPrefs.Update` (both), `SetToSimpleGraphics`, `ResetZoom`, and the row added when it is missing | `createComputerPref`, `updateComputerPref`, `simplifyComputerGraphics`, `resetComputerZoom` | D |
| `printer` | `Printers.PutForSit`, `SetSimpleThroughApi` | `setPrinter`, `useSimplePrinterSetup` | D |
| `language` | `Lans.ConvertString`, `DeleteItems` | `createLanguages`, `deleteLanguages` | D |
| `languagepat` | `LanguagePats.UpsertPrefTranslation`, `SaveTranslationEFormField`, `DeleteForEFormFieldDef` | `setLanguagePat` | D |

`zipcode` was routed with API-ROWS. Every writer above runs with no database in the suite, so one that still wrote directly would fail.

**Not routed:** `autonoteproccode` (no operation: a changed list of codes is refused); the ortho chart's `displayfield` rows (with `orthocharttablink`, M-G); `dispsupply` (its writer has no caller). Rows of these tables that other
areas' merges and imports write stay theirs: `insplanpreference` of plans copied and merged (M-F), `automationcondition` of combined carriers (M-F), `equipment` and `dispsupply` of merged providers (M-K), the default lists of
`definition` (procedure buttons: part 2; appointment procedures: M-B).

## What changed with the area off

None of it is seen by staff:

- Edit Letter Merge, Edit Pharmacy, Edit Chart View and Edit Required Field Condition save through one business method in place of a chain in the window; the statements and their order are the same.
- Setup > Reports saves the reports menu before its settings, since the API can refuse it.
- The log line of a merge of billing types or image categories is written before the signals, not after.

## Parity

For the whole area, [part 2](MA-ROUTE-2.md) included. Read through save by save on 2026-12-23: the program's own path, the routed one, and the service's code (`c591d7e`, specification `831d0d4`; the rows
to close by the API again at `db3b082`, specification `7c43fd0`). Each difference has the verdict the
[plan](../specs/api-migration.md) asks for. Service files are under `crates/api/src/routes/core/` of the API's service; BI/ is
`OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. With the area off nothing differs.

| # | Save | Difference, routed | Verdict |
|---|---|---|---|
| 1 | Every save | API away: a list opens to read and its Save says so; this computer's settings, phrases shown for the first time and heartbeats wait and go later | OWNER: ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 2 | Every save | Refused when someone else changed the same row or list since the window loaded it | OWNER: ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 3 | Edit Auto Code, Mount, Prescription Template, Patient Field, HL7 Definition | Cancel discards everything done in the window; so two pick items are merged only when both are stored under the names shown | OWNER: [part 2, question 1](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 4 | Credentials of the program links | The API keeps them in its key store, beside the program's rows until every computer reads them from there | OWNER: [part 2, question 2](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 5 | Definitions, Delete | Logged | BUG 2 of part 1 |
| 6 | Hiding the unearned type or the image category a preference names | The other computers are told of the preference | BUG 5 of part 1 |
| 7 | An image category added by the TigerView bridge | The other computers are told | BUG 6 of part 1 |
| 8 | Letters, translations, auto note prompts | The other computers are told | BUG 7 of part 1 |
| 9 | Letter merge or pharmacy deleted | Its fields, its clinic links go with it | BUGS 10, 11 of part 1 |
| 10 | Patient field or program link deleted | Its pick items, its settings go with it | BUGS 4, 6 of part 2 |
| 11 | Procedure colours | The other computers are told | BUG 15 of part 2 |
| 12 | The program's settings | One colon in the log line, not two | BUG 17 of part 2 |
| 13 | Every list | The other computers are told at each save. The program tells them when the list window closes, so until then, or for good when it ends first, they work with the old list | BUG 24 of part 2 |
| 15 | Edit Auto Note: new, changed, deleted, dragged | **Refused:** `createAutoNote`, `updateAutoNote` and `deleteAutoNote` are in the specification and not served; a note's procedure codes are not in `AutoNoteCreate` and `AutoNoteUpdate` either | CLOSE (API): serve the three, with a list of the codes (the table `autonoteproccode`), in the program's next release (`docs/core-writes.md` of the service, "Built only with the program's next release"); the delete takes the codes and the sheet fields that name the note with it. The program then sends the codes (BI/AutoNotes.cs:132) |
| 17 | The SFTP password in Data Paths | A line in the Audit Trail, `SFTP's FTP Password was altered.`; the program writes none for it (F/FormPath.cs:356) | CLOSE (API): leave the change that `sftp(c)` lets through with Setup alone out of the lines too (`setup_programs.rs:546`, `857`) |
| 18 | Prescription template opened from Select Prescription for its RxNorm | With Edit Rx alone the missing code is saved; anything else changed in the same window is refused, and with it the code. The program saves the whole window (F/FormRxSelect.cs:129) | CLOSE (API): in `saveRxDef`, Edit Rx for any change of a stored template whose `RxCui` is still 0, not only for the code (`setup_trees.rs:53`, `gives_the_code`) |
| 20 | The record of an import of EHR value sets | Two lines in the Audit Trail: the API's, "EHR value-set import record: changed", and the program's with the import's summary. The program has both in one | CLOSE (API): with the import itself; or a text for the line in `updateProgramSettings` (`setup_settings.rs:151`, `505`) |
| 29 | The HL7 Windows service | Does not run: it stops at its start, and no definition can be turned on | OWNER: [a practice with HL7 stays on the version before](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23) until the API exchanges them ([design](../specs/api-hl7.md#5-steps), step 4; 5 for the older eClinicalWorks formats). Everywhere else there are none ([HL7-GUARD](HL7-GUARD.md)) |
| 30 | The lease of the predetermination catch-up | Still written by the program (`PredetCatchUp.cs:107`): the API lists the claims due, takes the decisions and the reports, and has neither an operation for the lease nor a job that runs the catch-up | CLOSE (API): a job of its workflow that runs the catch-up; the program's run and its lease then go |
| 31 | Transworld's settings marked high security, a clinic that gets its own | A line for each, also when the value is Headquarters'; the program writes one only for a value that differs | CLOSE (API): leave out of the lines a clinic's new row whose value is the practice's (`setup_programs.rs:760`, `857`). None of these is marked at the start but the SFTP password |

Closed on 2026-12-23 in the program (their numbers are left out above):

- 14: showing a list writes nothing in the program either (bug 25 of part 2).
- 24: a line the API writes with the save is left to it, and the program writes it only when there was nothing to send (`ProgramLinkSave.Log`, `SetupListsL.TrySaveProgramLink`). One is still the program's, as the API writes none: a Transworld
  clinic that gives up its own settings.
- 26: OK with nothing changed sends the definition's colour as it is, and the API writes the line.
- 27: the row a save answers is taken over by this computer, without undoing what it changed meanwhile (`ApiWorkstations.TakeStored`).
- 28: no second write, and the columns are read again.

Closed by the API with specification `7c43fd0` (service files as above, at `db3b082`), and used by the program:

- 16: QuickBooks Online's expiry goes with the refresh token (`RefreshTokenExpires` of `rotateProgramLinkSecret`, `setup_programs.rs:1343`), by any user (`QboTokenManager.cs`, `WriteRefreshTokenExpiresUtc`).
- 17, for the credentials that are not marked high security: Setup alone, no mark and no line (`setup_programs.rs:751`); and Setup alone for the SFTP password (`:546`). Nothing changed in the program.
- 18, for the missing code alone (`setup_trees.rs:53`). Nothing changed in the program.
- 19: a mount's layout is read with Setup too (`spec.rs:4719`). Nothing changed in the program.
- 20: `PerioAutoSaveSeconds` and `EhrValueSetRelease` are saved, the second up to 60,000 bytes (`setup_settings.rs:151`, `167`); the program writes the import's summary beside it.
- 21: Alphabetize asks for a line for every definition (`LogEach`, `definitions.rs`; `Defs.SetOrder`).
- 22: the fix of the three checks is the API's (`setup_programs.rs:1630`; `ProgramSettingsSave.FixByCheck`).
- 23: the columns with their tabs, `saveOrthoChartColumns` (`ortho_setup.rs:324`), with the chart's area ([MA-ROUTE-CHART](MA-ROUTE-CHART.md)).
- 25: the heartbeat goes with the computer's certificate alone (`workstations.rs:89`; `ApiWorkstations.RecordHeartbeat`, `ApiConnection.GetTransport`), so also at the log-on window and after a session has ended.

The bugs of the designs' section 9 ([part 1](../specs/api-setup-lists-1.md#9-bugs-found), [part 2](../specs/api-setup-lists-2.md#9-bugs-found)) that are fixed in the program too are no difference, nor are the owner's answers it has already
([RULES-B](RULES-B.md)). Not differences either: a letter merge keeps the rows of its fields while their order allows it; definitions, display fields and patient fields are signalled by the API and by the
program, whose other areas still write some of them, and a list signalled twice is only read twice; no window changes a chart view's Orion statuses. The wiki stays as it is until the new one ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)).

## Before the area is switched on

- Every row "CLOSE" of the table above, auto notes above all.
- The Central Manager's process answers `IsDirect` (it has no practice session).
- `DirectWriters.tsv`: these tables become `routed`.

## Tests run

- New: `SetupListsRowsTests` (15), `SetupListsSavesTests` (18) and `SetupListsDefinitionTests` (17). Every request they send was checked once against the specification's schemas (enums, nulls, required and unknown fields, path and
  query values): 99 operations, all valid.
- The full build of `OpenDental.Local.slnf` with analyzers, then 50 suites that cover the classes and windows changed (x64). The first run: 48 passed; two tests of `M2SHELLTests` and one of `ToothChartImageTests` read the
  source of windows whose saves moved into the business class, and now read them there; both suites pass since.
- `OpenPmsApiTests` 1,758 passed, 24 skipped (galleries) of 1,782; `ProjectFileTests` 171 of 172, 1 skipped (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `FormatParityTests` 21; `ODOPTSTests` 109;
  `UiRefreshTests` 476, 118 skipped (galleries) of 594. No window's layout changed.
- Not run: `WindowChecksTests`, and `-Mode Full`, which the batch's one full run covers.
- The program's side of "Parity" (2026-12-23): `SetupListOrderDbTests` (5, `BPROCTests`, a scratch database), four more in `OpenPmsApiTests`, two in `ProcedureBugsDbTests`; each fails with the code as it was. A full build with
  analyzers and 46 suites: 10,176 tests, 9,980 passed, 194 skipped, 2 failed: the list of the operations that take a signer, which the client's update had left behind, and a wait of an e-mail test that was rounded up to
  the limit it had to stay under (it may now reach it). The setup windows' own lines are checked in their source; none of those windows was driven against the stand-in.
- Specification `7c43fd0` and the lists of other areas (2026-12-23): six tests more in `SetupListOrderDbTests`, one for each kind of list, each failing with the windows as they were; one more in `ProgramLinkSaveTests`, and more in
  the tests of the heartbeat, the definitions' order and the token. A full build with analyzers and 33 suites: 8,290 tests, 8,127 passed, 162 skipped, 1 failed: `DirectWriters.tsv` is to be made shorter, as `supply` has two
  writes less. The line of an import of EHR value sets and `QboTokenManager`'s own store were read through, not run routed; nothing ran against the real service.
