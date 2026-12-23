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

## What is the same, and what is not

With the area off nothing differs but these, none of which staff see:

- Edit Letter Merge, Edit Pharmacy, Edit Chart View and Edit Required Field Condition save through one business method in place of a chain in the window; the statements and their order are the same.
- Setup > Reports saves the reports menu before its settings, since the API can refuse it.
- The log line of a merge of billing types or image categories is written before the signals, not after.

With the area routed:

- The other computers see a change at once, not when the list window closes.
- A save is refused when someone else changed the same row or list since the window loaded it. The program's own overwrote it.
- Filling the list of certifications or chart views writes nothing.
- A letter merge keeps the rows of its fields while their order allows it.
- This computer's settings (zoom, docks, the last clinic and view) are saved in the background, the changed columns alone; it no longer reads what another computer changed in them until the next start.
- An auto note's procedure codes cannot be changed (below).
- Reset Zoom is Setup's in the API, as the button's window asks; Database Maintenance's three fixes of these lists change nothing and say so.

## Gaps

In the specification: section 5.4 of the design. In the generated client, for the package that regenerates it: `setInsPlanPreferences`, `getAutoNote` and `getComputer` into `tools/api-client/operations.txt`, `AutoNote` and `ComputerPref`
into `rows.txt` (the unused columns of `ComputerPref` as not served). Until then `Api/SetupLists/SetupListOperations.cs` describes them by hand, and a test holds the two tables against their classes.

## Before the area is switched on

- The service's answers to the gaps, and `autonoteproccode` above all.
- The Central Manager's process answers `IsDirect` (it has no practice session).
- The step by step review against the program's code that [the plan](../specs/api-migration.md) asks for, and `DirectWriters.tsv`: these tables become `routed`.

## Tests run

- New: `SetupListsRowsTests` (15), `SetupListsSavesTests` (18) and `SetupListsDefinitionTests` (17). Every request they send was checked once against the specification's schemas (enums, nulls, required and unknown fields, path and
  query values): 99 operations, all valid.
- The full build of `OpenDental.Local.slnf` with analyzers, then 50 suites that cover the classes and windows changed (x64). The first run: 48 passed; two tests of `M2SHELLTests` and one of `ToothChartImageTests` read the
  source of windows whose saves moved into the business class, and now read them there; both suites pass since.
- `OpenPmsApiTests` 1,758 passed, 24 skipped (galleries) of 1,782; `ProjectFileTests` 171 of 172, 1 skipped (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `FormatParityTests` 21; `ODOPTSTests` 109;
  `UiRefreshTests` 476, 118 skipped (galleries) of 594. No window's layout changed.
- Not run: `WindowChecksTests`, and `-Mode Full`, which the batch's one full run covers.
