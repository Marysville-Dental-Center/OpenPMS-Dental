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
| `definition` | `Defs.Insert`, `Update`, `HideDef`, `Delete`, `SetOrder`, `FixItemOrders`, `MergeBillingTypes`, `MergeImageCats` | `createDefinition`, `updateDefinition`, `hideDefinition`, `deleteDefinition`, `setDefinitionOrder`, `mergeDefinitions` | D |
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

For the whole area, [part 2](MA-ROUTE-2.md) included. Read through save by save on 2026-12-23: the program's own path, the routed one, and the service's code (`c591d7e`, specification `831d0d4`). Each difference has the verdict the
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
| 13 | Every list | The other computers are told at each save. The program tells them when the list window closes, so until then, or for good when it ends first, they work with the old list | BUG, no number |
| 14 | Lists with an order (certifications, chart views, mounts, buttons, fields), and the Chart's NewCrop check | Showing them writes nothing; a move numbers the list. The program writes places, and a disabled `providererx` row, whenever somebody looks, also for a user without the permission | BUG, no number |
| 15 | Edit Auto Note: new, changed, deleted, dragged | **Refused:** `createAutoNote`, `updateAutoNote` and `deleteAutoNote` are not served, nor a note's procedure codes | CLOSE (API): with the table `autonoteproccode`, in the program's next release; the delete takes the codes and the sheet fields that name the note with it (`setup_lists.rs`). The program then sends the codes (BI/AutoNotes.cs:132) |
| 16 | QuickBooks Online, any use by a user without Setup | The new expiry of the connection is refused, and with it the call to QuickBooks: `saveProgramLink` and its read ask for Setup | CLOSE (API): the expiry in `rotateProgramLinkSecret`, which any user may call (`setup_programs.rs:1277`; `QboTokenManager.cs:172`) |
| 17 | A credential of a program link that is not marked high security (CallFire, DentalTek, DemandForce, Divvy, Pearl), and the SFTP password in Data Paths | Asks for Edit High Security Program Properties, marks the row high security and logs it; the program asks for Setup alone and logs nothing | CLOSE (API): ask it, mark and log only for a row that is marked (`setup_programs.rs:541`, `743`), and Setup for the SFTP password (F/FormPath.cs:356) |
| 18 | Prescription template opened from Select Prescription for its RxNorm | Refused without Setup; the program asks for Edit Rx (F/FormRxSelect.cs:129) | CLOSE (API): take `RxEdit` for `RxCui` (`spec.rs:5856`) |
| 19 | Mounts, by a user without the Imaging module | Refused: `getMountDefWhole` asks for that module; the window asks for Setup | CLOSE (API): `Setup` too (`spec.rs:4711`) |
| 20 | Perio Setup, seconds between automatic saves; the record of an import of EHR value sets | Refused as unknown settings; the second is also longer than the 4,000 characters a value may have | CLOSE (API): add `PerioAutoSaveSeconds` and `EhrValueSetRelease` with its length (`setup_settings.rs:33`, `115`) |
| 21 | Definitions, Alphabetize | A line for each definition that moves; the program writes one for every definition of the category | CLOSE (API): a line for each one sent, when it is asked (`definitions.rs:996`) |
| 22 | Database Maintenance: automations without a sheet, computer settings twice, quick notes without a category | The fix changes nothing and says so | CLOSE (API): add the three checks (`setup_programs.rs:1562`; BI/DatabaseMaintenances.cs:1473, 4057, 9893) |
| 23 | The orthodontic chart's display fields | Still written by the program | CLOSE (API): with their tabs, in the chart's area; `setDisplayFields` refuses that category (`setup_whole.rs:424`) |
| 24 | PostcardMania, Glidewell, Global Payments V2, Microsoft 365 and CareCredit setup, the Bamboo certificate, Transworld's high security settings | Their Audit Trail lines are there **twice**: the API writes them now, and the program still does | CLOSE (program): not when routed (F/FormAdvertisingPostcardsSetup.cs:297, 304; F/FormGlidewellSetup.cs:107, 114; F/FormGlobalPaymentsV2Setup.cs:430; F/FormMicrosoft365Setup.cs:103; F/FormCareCreditSetup.cs:710; `PdmpCertificate.cs:303`; F/FormTransworldSetup.cs:482, 502) |
| 25 | A computer at the log-on window | It sends no heartbeat, so it is not counted among the running ones (BI/Computers.cs:175), and a new computer is not in the list before somebody signs in | CLOSE (API): take `recordComputerHeartbeat` from the computer's certificate alone (`workstations.rs:85` needs a session); the program then sends it without a user (BI/Computers.cs:221) |
| 26 | Edit Definition, OK with nothing changed | No line "Definition edited"; the program writes one, and so does the API when it is asked | CLOSE (program): send it (`ApiDefinitions.cs:51`) |
| 27 | This computer's settings (zoom, docks, the last clinic and view) | What another computer changed in them (Reset Zoom, simple graphics) is read at the next start; the program reads them again after each save | CLOSE (program): take the row the save answers (`ApiWorkstations.cs:198`, BI/ComputerPrefs.cs:189) |
| 28 | A patient field renamed | The super family grid's column is renamed by the API, then once more by the program, which finds nothing to do and so does not read the columns again | CLOSE (program): leave out the second write and read the display fields again (`PatFieldDefEdit.cs:168`) |
| 29 | The lease of the predetermination catch-up; the HL7 Windows service | Still written by the program | CLOSE (program): the first when the catch-up runs in the API (`PredetCatchUp.cs:107`), the second with the HL7 design |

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
