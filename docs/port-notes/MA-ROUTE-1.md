# Port note: MA-ROUTE-1, part 1 of the setup lists through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-setup-lists-1.md](../specs/api-setup-lists-1.md) (sections 5 and 7), on the adapter of [API-ROWS](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `940405e`.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.SetupLists` was in no release yet (`ApiRouting.AreasInThisBuild`), so every save below still ran the program's own code.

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

**Not routed:** the ortho chart's `displayfield` rows (with `orthocharttablink`, M-G); `dispsupply` (its writer has no caller). Rows of these tables that other
areas' merges and imports write stay theirs: `insplanpreference` of plans copied and merged (M-F), `automationcondition` of combined carriers (M-F), `equipment` and `dispsupply` of merged providers (M-K), the default lists of
`definition` (procedure buttons: part 2; appointment procedures: M-B).

## What changed with the area off

None of it is seen by staff:

- Edit Letter Merge, Edit Pharmacy, Edit Chart View and Edit Required Field Condition save through one business method in place of a chain in the window; the statements and their order are the same.
- Setup > Reports saves the reports menu before its settings, since the API can refuse it.
- The log line of a merge of billing types or image categories is written before the signals, not after.

## Parity

For the whole area, [part 2](MA-ROUTE-2.md) included. Read through save by save on 2026-12-23: the program's own path, the routed one, and the service's code (`c591d7e`, specification `831d0d4`; the rows
to close by the API again at `a8e55bd`, specification `c8f097b`, at `842ec40dd` and at `527b3abb`,
where 15 was still open, and once more at `b716e25c` on 2026-12-25, where 15, 33 and 34 were open; all three are served since). Each difference has the verdict the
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
| 13 | Every list | The other computers are told at each save. The program tells them when the list window closes, so until then, or for good when it ends first, they work with the old list; HL7 Definitions also tells them of the preferences at every close, though none changed | BUG 24 of part 2 |
| 15 | Edit Auto Note: new, changed, deleted, dragged | The same: served since 2026-12-26. The note and its procedure codes (`ProcCodes`, the table `autonoteproccode`) are one save. Compared action by action | Closed |
| 33 | Database Maintenance, dates of zeros, and Spec Char for the names of definitions | Served since 2026-12-26 (`runSetupMaintenanceCheck`). The dates of zeros, compared action by action, are the same. Spec Char is not compared yet | To compare: Spec Char |
| 34 | Every save | **Refused** until the service lists `SetupListsArea` on `/definitions` | CLOSED (API): the area is listed where it is switched on |
| 35 | Up and Down of the questionnaire, the elements of the signals and the imaging devices | Every place is counted from 0, in the order shown. The program raises one place and lowers the other, so with one place twice, or a gap, a row jumps past another or lands on a taken place | BUG 26 of [part 2](../specs/api-setup-lists-2.md#9-bugs-found) |
| 36 | Quick Paste Notes, Save | The places are counted from 0 category by category, not over all notes in the order they had: the same order in every category, other numbers | SAME FOR STAFF, for the list the owner sees before the release |
| 37 | Chart view, Save | Only the columns that change are written; the program deletes them all and adds them again: the same columns in the same order, other keys, which nothing else keeps | SAME FOR STAFF, for the list the owner sees before the release |
| 38 | A new clinic gets the settings of X-Charge | The clinic's Auth Key is marked as high security, whatever Headquarters' row says | BUG 12 of part 2 |
| 39 | Database Maintenance, message buttons on one place | A button stored without a computer (NULL) counts with those for all computers (blank), as the program shows it | BUG 27 of [part 2](../specs/api-setup-lists-2.md#9-bugs-found) |
| 40 | Appointment Field Defs, Add, after a field was deleted | The new field goes last, at the highest place + 1. The program that writes to the database numbers all fields again instead: the same order | BUG 28 of [part 2](../specs/api-setup-lists-2.md#9-bugs-found) |
| 41 | Edit Procedure Button, a new button or another category, after a button was deleted | The button goes last, at the highest place + 1. The program took the number of buttons, the place of another one; it does the same as the API now | BUG 29 of [part 2](../specs/api-setup-lists-2.md#9-bugs-found) |
| 42 | Graphic reports, a group saved for the first time | Only the tabs and cells of the group that is saved are deleted. The program also deletes the cells that belong to no tab (`DashboardLayoutNum` 0), because a new tab has the number 0 until it is written; no window shows such a cell | Decision of the move's lead (2026-12-27), on the list of intended differences that the owner sees before the release |
| 43 | Database Maintenance, when it closes after a fix | A setup list is signalled when a row of it changed. The program tells the other computers of 14 kinds of setup lists though none changed, and reading the list of computers adds this computer when it is missing; through the API the first heartbeat after sign-in adds it | Decision of the move's lead (2026-12-27), on the list of intended differences that the owner sees before the release |
| 29 | The HL7 Windows service | Does not run: it stops at its start, and no definition can be turned on | OWNER: [a practice with HL7 stays on the version before](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23) until the API exchanges them ([design](../specs/api-hl7.md#5-steps), step 4; 5 for the older eClinicalWorks formats). Everywhere else there are none ([HL7-GUARD](HL7-GUARD.md)) |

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

Closed by the API with specification `c8f097b` (service files at `a8e55bd`), and used by the program:

- 17: the SFTP password's change leaves no line (`setup_programs.rs:559`). Nothing changed in the program.
- 18: a template without its RxNorm code is saved, and deleted, with Edit Rx alone in EHR mode, as the program opens it (`setup_trees.rs`, `may_change_template`). Nothing changed in the program.
- 20: the import's summary goes with the record (`LogText`), and there is one line (`ForkSettings.Save`, `ProgramSettingsSave`).
- 30: the lease is taken, renewed and released through the API (`PredetCatchUpLease.CreateForApi`). The service writes the same row in the same form, `owner|expiry`, by the database's clock (`catch_up.rs`), so a computer with an earlier
  version is kept out, and keeps the others out. The run has a session of its own for it, which ends after the lease is released, also when the user signed out meanwhile.
- 31: a Transworld clinic's new setting that is the practice's leaves no line (`setup_programs.rs`, `as_the_practices`). Nothing changed in the program.

Closed by the API at `842ec40dd`; nothing changed in the program:

- 32: the expiry date in the line of Bamboo's client certificate has the computer's format, as the session brings it (`LogFormat`), as every date of the log's lines.

The service also takes the preferences of a program link's window with the link now (`Preferences` of `saveProgramLink`, where `/programs` lists `LinkPreferences`), and the program sends them so ([MA-ROUTE-2](MA-ROUTE-2.md#program-links-erx-providers-and-settings)).

The bugs of the designs' section 9 ([part 1](../specs/api-setup-lists-1.md#9-bugs-found), [part 2](../specs/api-setup-lists-2.md#9-bugs-found)) that are fixed in the program too are no difference, nor are the owner's answers it has already
([RULES-B](RULES-B.md)). Not differences either: a letter merge keeps the rows of its fields while their order allows it; definitions, display fields and patient fields are signalled by the API and by the
program, whose other areas still write some of them, and a list signalled twice is only read twice; no window changes a chart view's Orion statuses. The wiki stays as it is until the new one ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)).

## Passwords typed again at a save

The OpenPMS API can ask for a stored password before it saves (409 `secret_needed_again`). One answer names every password that the save needs.

| Save | Named as | The window |
|---|---|---|
| `saveProgramLink` | `Secrets.<setting>`; for a clinic `Secrets.<setting>.<ClinicNum>`, split at the last dot when only digits follow | asks for each, with the clinic's name |
| `updateEmailAddress` | `Password` | asks |
| `saveHL7Def` | `SftpPassword` | asks |
| `savePreferences` | `EbillSignIns` | Electronic Billing asks for the sign-in of each account |
| `saveProgramLink` | 409 `confirm_required`, reason `users_type_again`, with `count` | a question with the number of users; Yes sends `Confirm` |

The same save is sent again with what was typed (`SecretsAgain.Save`). A password typed there is kept in memory until the save is answered, and is in no log, message or file. Cancel leaves the window open and nothing saved. A stored password of a user that is
empty counts as none.

## Before the area is switched on

- Row 15 of the table above: auto notes are served with the program's next release.
- `runSetupMaintenanceCheck` is served (row 33), and the feature is listed (row 34).
- The Central Manager's process answers `IsDirect` (it has no practice session).
- `DirectWriters.tsv`: these tables become `routed`.
- **To try on a test system**, with the real service and a copy of the database; the tests' stand-in is not the service:
  1. Each list once by the program and once by the API: added, changed, moved, hidden, deleted, refused while in use; the rows and the Audit Trail's lines compared.
  2. An auto note with procedure codes: added, its codes changed and emptied, moved, deleted; then a visit with one of them arrives.
  3. Every program link's setup window: opened, saved unchanged, saved with a new credential, and once by a user without Edit High Security Program Properties; the credentials read by the program and by the API afterwards.
  4. QuickBooks Online used by a user without Setup until its token is replaced, on two computers.
  5. Two computers signed in: a change on one is seen on the other; the same row changed on both, so the second is refused.
  6. A new computer: its first heartbeat at the log-on window, its printers, its settings kept after a restart; Setup, Computers shows it as running, and Shut Down clears it.
  7. The predeterminations' catch-up on two computers at once, one of them with the version before; and a user who logs off while it runs.
  8. An import of the EHR value sets: one line in the Audit Trail, the release shown in the Code System Importer.
  9. Database Maintenance: the fixes of the area's checks on a copy with such rows.
  10. The API stopped: every list opens to read, Save says why it cannot, and the program starts, logs on and closes.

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
- Specification `c8f097b` (2026-12-23): `ApiLogFormatsTests` (7), two more in `PredetCatchUpTests` (the lease beside an earlier version's own), and more in the tests of the program's settings, the employers and the auto notes.
  The generator of the API client takes a field the specification marks `x-beside` for no column. A full build with analyzers and 13 suites: 5,347 tests, 5,316 passed, 30 skipped, 1 failed: the number of workflow operations,
  two more now, corrected. The sign-in thread's own session for the lease (`PredetL.RunCatchUp`) and the import of an 834 file were built and read through, not run routed; nothing ran against the real service.
