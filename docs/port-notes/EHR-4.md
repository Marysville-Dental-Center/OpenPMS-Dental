# Port note: EHR-4 (the Measure Calc window; EHR-4b adds the measure fixtures; EHR-4c fixes the engine to the sheets)

## EHR-4a: the Measure Calc window

Package EHR-4a of `docs/specs/ehr-rebuild-plan.md` (section 7, sections 9.1 and 9.2), on branch `ehr/ehr4a-1` from `main` `2e5a61a67`.
The owner answered E-1 to E-19 as recommended on 2026-11-08; this package carries out E-1 (the window and its printout say "for internal
review only; this program is not certified; these numbers cannot be used to attest or to submit"), E-4 (the window opens from the EHR window
with no gate of its own, as in Open Dental), E-16 (the 2015 alternate exclusions are not modelled, and the window says so) and E-19 (below).
No schema change, no new `PrefName`, no new third-party file, no licensed content, and no project file edited (the program's and the test
project's default globs pick the new files up). Synthetic data only.

**Public basis.** The CMS EHR Incentive Program specification sheets for eligible professionals (Stage 1 for 2014, Stage 2, Modified Stage 2
for 2015 through 2017), the 2015-2017 final rule (80 FR 62762) for the year rule of section 9.2, and Open Dental's public manual page of the
Measure Calc window for what the window shows. Nothing was decompiled; `EHR.dll` was never looked at. What the old window did is known only
from the code that called it (`8c1703bdc^`: `EHR.FormEhrMeasures`, its `SelectedPatNum`, and the `PatientSelect` result of the EHR window).

### 1. The engine (`OpenPmsDentalBusiness/Data Interface/EhrMeasures.cs`)

| Plan item | Built |
|---|---|
| The bodies of the three `SelectAll*` move, unchanged, into a per-measure method safe on the Middle Tier | `GetMeasuresToCalc(stage)` holds `SelectAll`'s query and `SelectAllMu2`'s and `SelectAllMu2Mod`'s `GetMU2List`/`GetMU2ModList` plus their `RemoveAll`, word for word. `CalcMeasure(stage,ehrMeasure,dateStart,dateEnd,provNum)` holds the loop body (objective, measure, threshold, table, numerator and denominator, the three explanations, the exclusion count and its description, the elapsed time), the same calls in the same order for each stage. Both are Middle Tier methods (`Meth.GetObject`); `CalcMeasure` fills in the row it is given and returns it, or a copy over the Middle Tier. `SelectAll`, `SelectAllMu2` and `SelectAllMu2Mod` keep their signatures and their Middle Tier check and now call the two, so their results do not change (a test compares every field) |
| A public list of the measure types of each stage | `GetStageMeasureTypes(stage)`: 20 types for Stage 1 (`SelectAll`'s `ORDER BY MeasureType`), 22 for Stage 2 and 14 for Modified Stage 2 (the `ORDER BY FIELD` lists less the removed types). A test checks it against the rows `GetMeasuresToCalc` returns on a database built from `db/init/new-database.sql` |
| The engine guard | The five places that build the provider list (`GetTable`, `GetExclusionCount`, `GetTableMu2`, `GetExclusionCountMu2`, `GetTableMu2Mod`) now read `string provs=GetProvsOrNone(Db.GetScalar(command));`. An empty list (the provider's names have no `ehrprovkey` row) becomes **`-1`**, so the 107 `IN()` queries stay valid and match nothing. See section 3 for why not `0` |
| The work-table helper, on the server through `Meth` | `DropOldWorkTables(maxAgeSeconds)` (Middle Tier, `Meth.GetObject<List<string>>`) lists this database's `tempehrmeasure%` and `tempehrquality%` tables with `TIMESTAMPDIFF(SECOND,CREATE_TIME,NOW())` from `information_schema.TABLES` (`TABLE_SCHEMA=DATABASE()`, the server's own clock), drops each that `IsOldWorkTable` accepts and returns their names. On the server (after the `Meth` call) an age below `WORK_TABLE_MIN_AGE_SECONDS` (3600, one hour) is raised to it, whatever the client sent (lead fix round, item 5); the body is the private `DropWorkTablesOlderThan`. `IsOldWorkTable(name,ageSeconds,maxAgeSeconds)` is the pure rule: the name is `temp` + `ehrmeasure` or `ehrquality` + letters, digits and underscores only (safe between backticks), the age is known and at least the limit. `WORK_TABLE_MAX_AGE_SECONDS` is 86400 (one day, not "older than this run"). EHR-5 calls it the same way |
| For the detail and the provider list | `GetAuditTable(stage,...)` returns `GetTable`, `GetTableMu2` or `GetTableMu2Mod` (each a Middle Tier method of its own). `GetReportingProviders()` (Middle Tier, `Meth.GetTable`) returns `ProvNum` and `KeyGroup` (the smallest `EhrProvKeyNum` the provider's names match) for every provider with a row, by the same `LName`/`FName` join as the engine, so the list groups providers exactly as the engine counts them (the collation: case-insensitive, trailing spaces ignored) |
| The stage | `EhrMeasureStage` (Stage1, Stage2, ModifiedStage2), an enum at the end of the file. It is never stored, so `docs/port-notes/FORK-ENUMS.md` does not apply |
| E-19 | `EhrMeasures.Update` and the `ehrmeasure` table's `Numerator` and `Denominator` columns stay, unused: nothing in the window or the engine writes them (a test reads them back as `-1/-1` after every stage was calculated). The table's rows stay the list of measures each stage calculates |

The file holds one byte that is not UTF-8 (`0x92`, a Windows-1252 apostrophe in a Stage 1 measure text, unchanged since Open Dental). The
edits were applied byte for byte, so that byte and the CRLF line ends are as they were.

### 2. The window (`OpenPmsDental/Forms/FormEhrMeasureCalc.*`, `FormEhrMeasureCalcDetail.*`, `FormEHR.cs`)

- **Opening it.** `FormEHR.butMeasures_Click` (the plan's lines 526-529) no longer says "not available in this build": it opens
  `FormEhrMeasureCalc`, and when that closes with OK and a `SelectedPatNum`, sets `PatNum`, `EhrFormResultOnClose=PatientSelect` and closes
  with OK, as the old reflection call did; the Chart switches (`ControlChart.cs`, unchanged). Otherwise it refills its grid. No permission
  check of its own (E-4).
- **Top of the window** (section 9.1). Provider: one entry per `KeyGroup`, "Last, First (Abbr1, Abbr2)"; the number passed to the engine
  is the logged-on user's provider when it is one of the entry's, otherwise the first that is not hidden; the entry of the user's provider
  is selected. With no row at all the window says where to add one and Refresh stays off. Dates: 1 January to 31 December of this year.
  Stage: `GetDefaultStage(provider.EhrMuStage,PrefName.MeaningfulUseTwo)`, the rule of `FormEHR.FillGridMu` (1, 2, 3 give Stage 1, Stage 2,
  Modified Stage 2; any other value the preference: 1 Stage 2, 2 Modified Stage 2, otherwise Stage 1), set again when the provider changes.
  Refresh, Cancel, Print, Close, and the internal-review line in red under them.
- **Refresh.** Checks the dates (valid, both given, end not before start) and the provider, writes the period notes, then starts one
  `ODThread` that runs `FormEhrMeasureCalc.RunCalculation`: `DropOldWorkTables(WORK_TABLE_MAX_AGE_SECONDS)`, `GetMeasuresToCalc(stage)`,
  then for each row, if the cancel flag is not set, `CalcMeasure`. Each finished measure is added to the grid (`InvokeIfNotDisposed`), and
  the progress line names the measure being calculated. Cancel sets a `volatile` flag that the loop reads before each measure; there is no
  `ProgressWin`, no `Join` and no `Thread.Abort`. Closing the window sets the flag too; the thread ends after its measure and its results go
  nowhere. An error shows through `FriendlyException`, and the progress line then says at which measure the refresh stopped, with the
  error (lead fix round, item 3).
- **Grid.** Measure (`MeasureTypeTitleHelper` for Modified Stage 2, the type's name otherwise, as `FormEHR` does), Numerator, Denominator,
  Percent, Requirement, Exclusion Count. Green (178,255,178) when met. The rules are pure functions of `EhrMeasureCalcRules`, a second class
  in `FormEhrMeasureCalc.cs` (with `EhrMeasureRequirement`, `EhrMeasureRequirementKind` and `EhrMeasureCalcProvider`):

| Rule | Built |
|---|---|
| Met, "more than this percent" | denominator above 0 and numerator × 100 > threshold × denominator, in whole numbers (64-bit) |
| Modified Stage 2 by year (the year of the start date) | `ElectronicCopy` (patient electronic access, measure 2): at least 1 patient in 2015 and 2016. `SecureMessaging`: a yes/no attestation in 2015 ("Yes/no: the capability was fully enabled"; Percent "attestation, not calculated", never green), at least 1 patient in 2016. Every other measure, stage and year: the engine's threshold ("More than N%"); 2017 and later are the engine's 5% for both |
| Period notes | Modified Stage 2 across two calendar years or starting before 2015: one statement of the year whose requirements are shown (`GetRequirementsYearShown`: the start year, 2017 before 2015), with the two-year warning and "began in 2015" in it; Modified Stage 2 always: the 2015 alternate exclusions are not modelled (E-16); every stage: the stage's portal rows by the names the grid shows (lead fix round, items 4 and 6) |
| The removed portal | `ElectronicCopyAccess` in all three stages (lead decision, item 6), `ElectronicCopy` and `SecureMessaging` in Stage 2 and Modified Stage 2 show "depends on the removed patient portal" in Percent when not met, instead of a percent. When old data still meets one, it shows its percent and is green |
| −1 | Numerator and denominator show "not calculated", and so does Percent; an exclusion count of −1 (no count applies) is blank |
| Percent | "no patients in the denominator" for 0; otherwise the percent rounded down to one decimal (2 of 3 is "66.6%"), so a row never shows more than it has and an unmet row never reaches its threshold; a met row whose one decimal would show no more than its threshold gets as many decimals as it takes (4001 of 5000 against 80 is "80.02%"; lead fix round, item 1) |

- **Detail** (double-click a row, `FormEhrMeasureCalcDetail`). Measure name, provider, period and stage, Objective, Measure, the numerator,
  denominator and exclusion explanations, the exclusion count with its description ("No count applies to this measure." for −1), the
  numbers with the requirement, and the audit grid from `GetAuditTable` (PatNum, Patient, Explanation, Met "X"; the engine's columns,
  `EhrMeasures.cs` `GetTable`). The table is the one Measure Calc kept from an earlier opening of the measure, otherwise it is fetched on
  an `ODThread` with Cancel, the grid off meanwhile (lead fix round, item 2). Double-clicking a patient sets `SelectedPatNum` and closes with OK, as `FormEhrQualityMeasureEdit2014` does;
  Measure Calc then passes it up with OK (and stops a running refresh).
- **Print.** `PrinterL.TryPrintOrDebugRpPreview` with a forced preview (landscape): the title, provider, period, stage, the internal-review
  line, then the grid through `GridOD.PrintPage`.
- **Texts.** The window's own labels and messages go through `Lan`; the rule texts and the engine's texts are English, as the engine's are.
- **Rules of 3a, kept in advance** (section 6): no WinForms `ContextMenu`, `MenuItem` or `DataGrid`, no process, no `Thread.Abort`, no
  `Encoding.Default` or `GetEncoding`; numbers machine-read nowhere. The `.resx` files are the empty template of the other new windows (no
  resources).

### 3. Deviations and choices the plan left open

- **The guard is `-1`, not the plan's `0`.** The plan says an empty list "becomes `0`, which matches nothing". It does not: rows with no
  provider hold `ProvNum` 0. A medication entered in the medical window has `medicationpat.ProvNum` 0 and `MedicationNum` 0, so with `0`
  Stage 2's `CPOE_MedOrdersOnly` counted it for a provider with no row. Recorded check: with the guard changed to `0`,
  `ProviderWithNoKeyRow_NoSqlError_DenominatorZero` failed ("Expected:<0>. Actual:<1>. CPOE_MedOrdersOnly"); with `-1` it passes. No
  provider column holds −1. The window lists only providers with a row, so the guard matters only for other callers and stale names.
  Decided by the lead in the lead fix round (owner question 2): `-1` stays, and the plan's EHR-4a text now says so.
- **New business methods the plan did not name**: `GetMeasuresToCalc` (the plan's "public list" needed the rows, which carry
  `EhrMeasureNum`), `GetAuditTable`, `GetReportingProviders` (so the window groups providers by the engine's own join, not by a C# name
  comparison) and `IsOldWorkTable` (the helper's rule, testable without a day's wait). All at the end of `EhrMeasures.cs` except the moved
  bodies.
- **The reporting year is the start date's year.** Section 9.2 says "by the year of the reporting period"; a period across two years is
  warned about and uses the start year.
- **A met portal row shows its percent** (old data from before the portal was removed); only an unmet one is marked.
- **Print opens a preview** (`isForcedPreview`), as the launch check expects; the preview's own button prints.
- **Observation for the lead (decided in the lead fix round, item 6: marked).** `ElectronicCopyAccess` (patient electronic access, measure 1: timely online access provided)
  counts `EhrMeasureEventType.OnlineAccessProvided` events in all three stages. No code in this build writes that event any more (a search
  of the program and the business library finds it only where the engine reads it; Measure Events edits existing events and adds none), so
  that numerator is 0 unless an older database has the events. The plan marks two measures as
  portal measures; whether this third one should be marked too is a question for the owner (below).

### 4. Tests

`tests/EhrTests/MeasureCalcTests.cs` (18 tests; 25 after the lead fix round, section 7) and its fixture builder `tests/EhrTests/Support/MeasureCalcFixture.cs`. The database tests
share one scratch database on the local MariaDB (127.0.0.1:3306): `ehr4a_<UTC start>_<process>_<random>_main`, built by the first test that
needs it from `db/init/new-database.sql` (statement by statement) and the fork migrations, plus an empty `..._other` for the "another
database" check; both dropped by the class cleanup; leftovers older than 12 hours are dropped first, only names starting with `ehr4a_`.
`EHR_TEST_DB=skip` skips (inconclusive), `EHR_KEEP_DB=1` keeps them. The fixture: a provider with an `ehrprovkey` row and a second provider
record with the same names, a provider with no row, a made-up procedure code `TESTEX1`, four patients seen by the first two in 2016 and one
by the third, a problem definition with the made-up code `TEST0001` on two of them, a medication order by the keyed provider, and a
medication order with no provider (ProvNum 0) for the third provider's patient. Made-up names; no code of any licensed system is written.

The test cases:

| # | Test | What it checks |
|---|---|---|
| TC-1 | `DefaultStage_FollowsTheEhrWindow_ProviderStageFirst_ThenTheGlobalSetting` | The stage default for provider stages 0-3 and the preference 0, 1, 2 and an unknown value |
| TC-2 | `Requirement_ForEachStageMeasureAndYear_FollowsThe2015To2017Rule` | Section 9.2 for every stage, every measure of `GetStageMeasureTypes` and every year 2013-2019 (392 cases); the requirement texts; Stage 2 unaffected; the reporting year |
| TC-3 | `IsMet_MoreThanTheThreshold_AtLeastOnePatient_NeverAnAttestation` | 75% met against 50, 50% not, 0/0 and −1 not, whole-number boundaries, 5% not more than 5%, at least one patient, an attestation never; the green colour |
| TC-4 | `ResultText_NotCalculated_Attestation_Portal_NoPatients_Percent` | The Percent column's texts; the portal mark for the portal rows (seven since the lead fix round: `ElectronicCopyAccess` in all three stages, the other two in Stage 2 and Modified Stage 2); "75%" for Stage 2 e-prescribing 3 of 4; rounding down; the count texts |
| TC-5 | `PeriodNotes_TwoCalendarYears_AlternateExclusions_Portal` | The two-year warning with the year, the 2015 note, the alternate-exclusions note (E-16), the portal note (Stage 1's only note, `ElectronicCopyAccess`, since the lead fix round); the date errors |
| TC-6 | `ProviderChoices_OneEntryPerRowName_TheUsersProviderFirst` | Grouping by `KeyGroup`, the text with the abbreviations, the hidden-provider rule, the user's provider, a provider missing from the list, the default entry |
| TC-7 | `PatientPick_OkWithAPatientOnly` | `IsPatientPicked` (OK with a patient only) and `GetAuditPatNum` |
| TC-8 | `IsOldWorkTable_OnlyTheEnginesTables_OnlyWhenOldEnough` | One day exactly; younger, unknown age, unsafe names, other tables and `null` refused; case ignored as the server's `LIKE` does |
| TC-9 | `StageLists_AreTheRowsEachSelectAllCalculates` | `GetMeasuresToCalc` gives `GetStageMeasureTypes`' types in order for each stage, not yet calculated (scratch database) |
| TC-10 | `PerMeasureMethod_GivesWhatEachSelectAllGives` | `RunCalculation` (the window's path) equals `SelectAll`, `SelectAllMu2` and `SelectAllMu2Mod` field by field on the fixture; each audit table matches its numbers; Stage 1 problem list 2 of 4 (both records with the row's names counted); the same result from the other record; the engine's 5% thresholds of the two year-rule measures; E-19 (`ehrmeasure` still `-1/-1`, `Update` stays) |
| TC-11 | `ProviderWithNoKeyRow_NoSqlError_DenominatorZero` | All 56 measures of the three stages for a provider with no row: no SQL error, numerator and denominator 0 (the medication order with no provider not counted); the five guarded lists in the source; the guard's values |
| TC-12 | `Cancel_BetweenMeasures_StopsThere_AndLeavesNoWorkTable` | Cancelled after two measures: two results, the third never started, no work table in the database; cancelled before the first: none |
| TC-13 | `WorkTables_OnlyOldOnes_OfThisDatabase_AreDropped` | A refresh (one day) keeps tables made just now; `DropOldWorkTables(0)` keeps them too (the floor); the rule behind it at age 0 (`DropWorkTablesOlderThan`, through reflection) drops this database's `tempehrmeasure...` and `tempehrquality...` only; another table and another database's work table stay |
| TC-14 | `MiddleTier_WorkTableHelper_AndOneMeasureAtATime_RunOnTheServer` | Through the Middle Tier mock (`OpenDentalServerMockIIS`, `ClientMT`, a user with a known password): `DropOldWorkTables` (too new at one day, and at age 0, which the server raises to its floor), a whole Modified Stage 2 `RunCalculation` equal to the direct `SelectAllMu2Mod`, `GetReportingProviders`, `GetAuditTable` |
| TC-15 | `ReportingProviders_TheRecordsWithTheRowsNames_InOneGroup` | Both records with the row's names in one entry, the provider with no row absent, the entry's text |
| TC-16 | `PatientPick_TheAuditPatient_GoesUpToTheEhrWindowAsPatientSelect` | The audit table's patients are the fixture's four; in the source, the chain detail (OK and `SelectedPatNum`) → Measure Calc → `FormEHR` (`PatientSelect`, no new gate, the old message gone) → `ControlChart` |
| TC-17 | `Source_TheWindows_NoMenuNoProcessNoProgressWinNoJoin_OneThreadAndAFlag` | The four window files: no WinForms menu or `DataGrid`, no `Process.Start` or `new Process(`, no `ProgressWin`, `Thread.Abort`, `Encoding.Default`/`GetEncoding` or `Join`; one `ODThread`, the `volatile` flag read in the loop before `CalcMeasure`, the work tables dropped before the loop; the internal-review line on the window, the detail and the printout; `GridOD.PrintPage` |
| TC-18 | `Source_TheEngine_SelectAllCallsThePerMeasureMethod` | Each `SelectAll*` keeps its Middle Tier call and calls `GetMeasuresToCalc` and `CalcMeasure` for its stage; the Middle Tier calls of `CalcMeasure` and `DropOldWorkTables`; the helper stays in its own database |

Targeted runs (`run-tests.ps1 -Mode Targeted`, NoHqTests always included), after the full lane build: see section 6.

### 5. Launch checks (for a person, on a test database; screenshots)

The program was never started for this package. On a test database with EHR on (Setup, Show Features) and synthetic patients:

1. Setup, Chart, EHR, Provider Keys: add a row for a provider. Open a patient's Chart, click EHR, then **Measure Calc**. The window opens
   with that provider selected (or the logged-on user's provider), 1 January to 31 December of this year, the stage of the provider's
   Meaningful Use stage (Edit Provider) or of the global setting, and the red internal-review line.
2. With no provider row at all: the window says to add one in Provider Keys, and Refresh is off.
3. **Refresh**: the progress line names each measure as it is calculated; rows appear one by one. A met row is green and its Percent is
   more than the number of its Requirement: one decimal, rounded down, and more decimals when one would not show it above (4001 of 5000
   against "More than 80%" shows "80.02%", never "80%"). An unmet row's Percent is at or below that number (79.98% shows "79.9%").
   Exclusion counts show where the measure has one. If a measure fails, the error window shows, and afterwards the progress line says
   "Stopped with an error at measure N of M (name); K measures were calculated. Error: ...", never "Done".
4. Stage **Modified Stage 2**, period 1/1/2016 to 12/31/2016, Refresh: patient electronic access (VDT) and Secure Messaging show "At least
   1 patient"; with no portal data their Percent says "depends on the removed patient portal", and so does Electronic Access's (timely
   online access, in every stage). Period 2015: Secure Messaging shows
   "attestation, not calculated". Period 2017: both "More than 5%". The notes say that the 2015 alternate exclusions are not modelled.
5. Period 10/1/2015 to 3/31/2016 with Modified Stage 2: one note warns that the period spans two calendar years and says the 2015
   requirements are shown. Period 10/1/2014 to 3/31/2015: one note with the warning, "began in 2015" and the 2017 requirements. All notes
   show in full above the progress line.
6. Start a refresh on a database with many patients and click **Cancel** at once: it stops after the measure being calculated and the
   progress line says how many were done. Then in a query window: `SHOW TABLES LIKE 'tempehr%'` lists nothing.
7. Close the window during a refresh: it closes at once, and the program stays responsive.
8. Double-click a measure: the detail shows its objective, measure, the three explanations, the exclusion count and its patients with the
   explanation and "X" for met. While the list loads the hint says so, the grid is off and Cancel is on; Cancel stops waiting. Close and
   open the same measure again: the list shows at once. Double-click a patient: both windows and the EHR window close, and the Chart shows that patient.
9. **Print**: the preview shows the title, provider, period, stage, the internal-review line and the grid; landscape; more pages for a
   long list.
10. Through the Middle Tier (a workstation connected to the Middle Tier server): steps 3, 6 and 8 work the same.

### 5a. For the lead

- **Release notes**: written in `docs/release-notes/next.md` (a bullet in the opening list and the section "EHR: the Meaningful Use
  measures window (Measure Calc)").
- **Project baseline**: the program project gains four `Compile` items and two `EmbeddedResource` items by its default globs, and
  `tests/EhrTests` two `Compile` items; `tools/project-baseline` is re-recorded at the next gate.
- **Owner question 1** (`ElectronicCopyAccess` marked as depending on the removed portal?): decided by the lead, yes (section 7, item 6).
- **Owner question 2** (the guard's `-1` for an empty provider list): decided by the lead, it stays; the plan's EHR-4a text says so.
- **For EHR-4b**: the fixture builder and the ehr4a_ database are in `Support/MeasureCalcFixture.cs`; EHR-4b's spec cases can extend it or
  build their own. The engine's Stage 1 thresholds (`GetThreshold`) and Stage 2 thresholds (`GetThresholdMu2`) were not checked against the
  sheets here; that is EHR-4b's deviation list.
- **For EHR-5**: `EhrMeasures.DropOldWorkTables(EhrMeasures.WORK_TABLE_MAX_AGE_SECONDS)` before a quality-measure run.

### 6. Build and test record

Full lane build of `OpenDental.Local.slnf` (Debug|x86) at `f669d2236`: 0 errors, no warning in a changed file. Targeted runs
(`run-tests.ps1 -Mode Targeted`) after it:

| Assembly | Result |
|---|---|
| EhrTests | 147 of 147 passed (the 18 of section 4 among them; none inconclusive) |
| MiddleTierMockTests | 125 of 125 passed (its Middle Tier rules read the new business methods' IL) |
| NoHqTests | 57 of 57 passed |

The negative check of section 3 (the guard at `0`) was a separate build and run, then put back. `InitSqlTests` and `ForkMigrationTests`
are not affected (no schema change) and were not run. After the runs no `ehr4a_` database was left on the server.

### 7. Lead fix round (`ehr/ehr4a-2`)

From `ehr/ehr4a-1` `9097215dc` (both review rounds passed): the reviews' window findings and two lead decisions. The new tests were
committed first (`828a20ecd`, `6e596f28b`), built and run once on the code before any change; then one commit per change.

| # | Finding or decision | Change | Test (before the change, then after) |
|---|---|---|---|
| 1 | `GetPercentText` rounded down to one decimal, so 4001 of 5000 (80.02%) showed "80%" on a green row beside "More than 80%" | `GetResultText` passes a "more than" row's threshold to `GetPercentText(numerator,denominator,threshold)`: still one decimal rounded down (a value never shows more than it is, and an unmet row never reaches its threshold), and for a met row whose one decimal shows no more than its threshold, as many decimals as it takes, at most ten, which is enough for any `int` denominator ("80.02%"; 1000000001 of 2000000000 against 50 is "50.00000005%"). Launch check 3 says what the window shows | TC-19 `Percent_AJustMetRow_ShowsMoreThanItsThreshold_AnUnmetRowNoMore` (the three cases, the largest denominators, and every numerator of every denominator up to 300 against seven thresholds: met shows more, unmet no more, never more than the real value). Before: failed, "Expected:<80.02%>. Actual:<80%>" |
| 2 | The detail ran `GetAuditTable` on the window's thread | Measure Calc keeps, by measure type, the audit table a detail fetched for the last refresh (cleared by each refresh) and hands it to the detail when the measure is opened again (`TableAudit`, `HasTableAudit`). The main window has no table of its own to give: `CalcMeasure` keeps only the table's counts, and sending every measure's patient list back would carry them all over the Middle Tier on each refresh. Without one, the detail fetches it as the main window calculates: one `ODThread`, a Cancel button and a `volatile` flag, the patient grid off meanwhile, the answer through `InvokeIfNotDisposed`; closing the window stops waiting; an error shows and stays in the hint line | TC-20 `Detail_TheAuditTable_IsTheOneAlreadyFetched_OrComesOffTheWindowsThread` (source: one query, inside the `ODThread` worker; `InvokeIfNotDisposed`; Cancel and its flag; the grid off; Measure Calc passes and keeps the table). Before: failed, "The detail starts an ODThread." |
| 3 | After a measure threw, the progress line said "Done: N measures." | The refresh's thread records the measure it starts and the exception; the exit handler words the line with `EhrMeasureCalcRules.GetProgressEndText`: "Stopped with an error at measure 3 of 14 (Problems); 2 measures were calculated. Error: ..." (the message on one line), or "... before the first measure; none was calculated", which stays after the error window is closed. Cancelled and Done as before. These texts are now English rule texts, like the window's other rule texts | TC-21 `Refresh_AfterAnError_TheProgressLineSaysWhereItStopped_NotDone` (source: the refresh words its end through the rule, with no "Done:" of its own). Before: failed (no `GetProgressEndText`). TC-22 `ProgressEndText_AnErrorSaysWhereItStopped_AndKeepsTheMessage_NeverDone` (behavioural; it calls the new method, so it could not run before) |
| 4 | A Modified Stage 2 period from before 2015 into a later year got two contradicting notes ("the requirements of 2014 are shown", "the requirements of 2017 are shown") | `GetPeriodNotes` gives one statement when the period spans two calendar years or starts before 2015, with the two-year warning and "began in 2015" in it, naming the year `GetRequirementsYearShown` gives (the start year; 2017 before 2015), which is the year whose requirements `GetRequirement` applies. `labelNotes` from 56 to 80 px high, `labelProgress` from 18 to 30 (two lines, for an error), the grid from y 142 and 452 high to y 178 and 416 high | TC-23 `PeriodNotes_ModifiedStage2_OneStatementOfTheYearShown_AndTheLabelShowsEveryNote` (start years 2013-2018, one-year and two-year periods: one statement naming one year, the warning in it, and that year's requirements equal the grid's for all 14 measures; then the notes of every stage and period measured with `TextRenderer` in the window's font, Microsoft Sans Serif 8.25, at the designer's width against the designer's height, and no overlap of the notes, the progress line and the grid). Before: failed, "Expected:<1>. Actual:<2>" for 10/1/2013 to 3/31/2014. Measured: the longest combination (Modified Stage 2, 10/1/2014 to 3/31/2015) is 52 px at 976 px wide, with the old texts and the new; so the old 56 px label held it at the designed width, and the new 80 px holds it down to a notes width of about 550 px |
| 5 | `DropOldWorkTables` is a public Middle Tier method: a client could send 0 and drop a running calculation's work tables | `WORK_TABLE_MIN_AGE_SECONDS` = 3600 (one hour; the window's one day is above it). After the `Meth` call, in the code the server runs, `Math.Max(maxAgeSeconds,WORK_TABLE_MIN_AGE_SECONDS)`; the body moved unchanged to the private `DropWorkTablesOlderThan`, which TC-13 reaches through reflection for its age-0 drop (as TC-11 reaches `GetProvsOrNone`). TC-14's age-0 call through the mock now keeps its fresh table | TC-24 `WorkTables_TheServerKeepsAFloorOnTheAge_NoClientDropsATableInUse` (through the Middle Tier mock with 0, -1, 1, 59 and `int.MinValue`, then directly with 0: nothing dropped, and the table made just now stays; in the source the floor follows the `Meth` call; the floor is at least an hour and at most a day). Before: failed, "Through the Middle Tier, 0 s: the server raises it to the floor.(Different number of elements.)" |
| 6 | Lead decision (owner question 1): `ElectronicCopyAccess` counts `OnlineAccessProvided` events, which only granting portal access wrote (removed in `a99adc70b` and `133f16773`) | `IsPortalMeasure` is true for it in all three stages, under the same rule (a met row from old data shows its percent and is green; an unmet one says "depends on the removed patient portal"). The portal note names the stage's portal rows as the grid does, so Stage 1 now has one note. Plan section 9.2 and the release notes say so | TC-25 `ElectronicCopyAccess_CountsTheRemovedPortalsOnlineAccess_MarkedInEveryStage` (each stage lists it; marked at 0 of 40 and at 50%, its percent at 75%; the note names it; no `.cs` file of the program or the business library assigns the event). Before: failed, "Assert.IsTrue failed. Stage1". TC-4 (seven portal rows) and TC-5 (Stage 1's one note) changed with it |
| 7 | Lead decision (owner question 2): the `-1` guard stays | The plan's EHR-4a Work text says `-1`, decided, and why (section 3) | None needed (TC-11 and the negative check of section 3) |
| 8 | Optional | Done: TC-2 names the public source of the 2015 and 2016 years (80 FR 62762, 16 October 2015; 42 CFR 495.22(e); the CMS EP specification sheets for Modified Stage 2); the release notes' opening bullet in lower case like the others, and the Glidewell sub-bullet's full stop back. Not done: a behavioural test of the patient pick (it needs instances of the two windows, and these tests create none; TC-7 covers the rules and TC-16 the chain in the source) | |

**Found by the runs.** The before run at `6e596f28b` skipped the 14 database tests of EHR-1 (`ScratchDb`): "Could not build the scratch
database: The current user has been removed from the cache". TC-24 is the last Middle Tier test of the class and left the fixture's
Middle Tier user logged on; the EHR-1 database's first cache refresh then did not find that user. `MeasureCalcFixture.End()` now logs it
off (`4e03c8ed8`). TC-14 had not shown it, because a later database test of the class logged user 1 back on.

**Result files** (in `.git/od-tools/test-results/` of the main checkout): `ehr4a2-before.txt`, the new tests on the code before the
change (at `6e596f28b`: EhrTests 153, 133 passed, the six new ones failed as quoted above, 14 skipped as just described; NoHqTests 57 of
57; a first run at `828a20ecd`, which it overwrote, had the same six failures and no skip); `ehr4a2-final.txt`, after the full build.

**Build and Targeted runs.** Full lane build of `OpenDental.Local.slnf` (Debug|x86) at `4e03c8ed8`: 0 errors, no warning in a changed
file. Then `run-tests.ps1 -Mode Targeted -Include EhrTests,MiddleTierMockTests,NoHqTests`:

| Assembly | Result |
|---|---|
| EhrTests | 154 of 154 passed (MeasureCalcTests 25; none skipped or inconclusive) |
| MiddleTierMockTests | 125 of 125 passed (its IL rules accept the private `DropWorkTablesOlderThan`, reached only through the Middle Tier method) |
| NoHqTests | 57 of 57 passed |

No `ehr4a_` or `ehr1_` database was left on the server after the runs. Files changed in this round: `FormEhrMeasureCalc.cs`,
`FormEhrMeasureCalc.designer.cs`, `FormEhrMeasureCalcDetail.cs`, `FormEhrMeasureCalcDetail.designer.cs`, `EhrMeasures.cs` (the floor;
edited byte for byte, so the `0x92` byte and the CRLF line ends are kept), `MeasureCalcTests.cs`, `Support/MeasureCalcFixture.cs`, this
note, the plan (the status line, the EHR-4a Work text, section 9.2) and `docs/release-notes/next.md`.

## EHR-4b: the measure fixtures

Package EHR-4b of `docs/specs/ehr-rebuild-plan.md` (section 7, section 9.3), on branch `ehr/ehr4b-1` from `main` `e9c46c233`. Numbers
that a test has checked against the public specification sheets: for each stage, synthetic patients who meet and who miss each measure the
engine calculates, a recorded run of the three `SelectAll` calls as golden numbers, and the list below of where the engine and the sheets
disagree. **No engine code, schema, project file or other test file was changed**: the files are `tests/EhrTests/MeasureSpecTests.cs`,
`tests/EhrTests/Fixtures/MeasureSpecFixture.cs`, `tests/EhrTests/Fixtures/MeasureSpecGolden.txt` (the test project's default glob compiles
the fixture; the golden file is read from the repository folder, as the CDA tests read theirs), this section and the plan's status line.
Engine fixes are follow-ups the lead assigns. Two earlier attempts were stopped; their proposed deviations (D01 to D14 of the lead's
analysis) were each run here before being listed, and the IDs are kept.

**Public basis.** The CMS EHR Incentive Program specification sheets for eligible professionals (US government works), read as data from the
lead's download batches M and M2 of 2026-11-14; only their file names, dates and the rules the numbers come from are cited, in a comment
of each test, with a short paraphrase. The latest edition of each stage is cited first:

| Stage (engine call) | Latest edition (cited first) | Older edition (compared) |
|---|---|---|
| Stage 1 (`SelectAll`) | "Stage 1 (2014 Definition)", Last updated: May 2014, the 22 sheets of `EP_MU_TableOfContents.pdf` (`1_CPOE_for_Medication_Orders.pdf` and so on) | "Stage 1 (2013 Definition)", Last Updated: April 2013 (`2013DefinitionEP_*.pdf`): only `VitalSigns` follows it (D05) |
| Stage 2 (`SelectAllMu2`) | `Stage2_EPCore_1` to `_17` and `Stage2_EPMenu_1` to `_6`, Date issued October 2012 to November 2014; `Stage2_EPCore_15_SummaryCare.pdf` Last Updated: August, 2015. The last Stage 2 edition (2015 on is Modified Stage 2) | none |
| Modified Stage 2 (`SelectAllMu2Mod`) | "Objectives and Measures for 2018", Updated: July 2018 (`MedicaidEPModStage2_2018_Obj1.pdf` to `Obj10.pdf`) | the 2017 edition (`MedicaidEPStage2_Obj1.pdf` to `Obj10.pdf`, Updated: November 2016): the same numbers for every case here; its only difference that matters, Obj6's time rule (education may count up to the date of attestation), gives the same answer for D10 |

### 1. The fixture and how a case is counted

- **The database.** `Fixtures/MeasureSpecFixture.cs` builds an `ehr4b_<UTC start>_<process>_<random>_main` scratch database on the local
  MariaDB (127.0.0.1:3306) from `db/init/new-database.sql` and the fork migrations, as `Support/MeasureCalcFixture.cs` builds EHR-4a's; it
  is dropped by the class cleanup, leftovers older than 12 hours (`ehr4b_` only) first. `EHR_TEST_DB=skip` skips, `EHR_KEEP_DB=1` keeps it.
  After the runs no `ehr4b_` database was left on the server.
- **The practice.** One EP with an `ehrprovkey` row and a made-up all-digit NPI (the engine puts NPIs into `IN()` unquoted), one provider
  with no row, a made-up visit code `TESTV01`, and 87 patients (81 of them seen by the EP in 2014) under keys such as `Vs.Child2` or
  `Access.TuesdayMonday`, each with only the rows its case reads. Most are adults seen once, on Monday 3 March 2014. Events are written at 11:00, as the program writes them with the
  time they happened (this is what shows D15).
- **The period and the ages.** The reporting period is the calendar year 2014, and every patient is born before 14 November 2013. The engine
  takes two ages on today's date (D03, D04): from 14 November 2026 on, every fixture patient is old enough for both, so the golden numbers do
  not drift with the date. Modified Stage 2 is calculated on the same 2014 period; its sheets' rules do not depend on the year here (the
  window's year rule of section 9.2 is EHR-4a's and is not used).
- **The data rule (plan section 6).** Made-up names; made-up codes starting with `TEST` (`TESTV01`, `TEST0001`, the radiology LOINC-format
  code `TESTRAD1` of class RAD, which the radiology cases need because `RadiologyDateStartedUsing154` is 2021 in a new database);
  CDCREC race and ethnicity codes; the program's own "declined" constants; and the two codes the engine's source compares with (a smoking
  status, the first positive/negative lab result code), read from `EhrMeasures.cs` at run time (`MeasureSpecCodes`), never written. Dates
  for the `ehrlab` text column are built with `ToString("yyyyMMdd")`. `ValueSetSourceTests.Fixtures_HoldNoLiteralOfACodeFromTheEnginesLists`
  passes over the new files.
- **A case's numbers.** The engine's audit table of the measure (`GetAuditTable`: `GetTable`, `GetTableMu2` or `GetTableMu2Mod`, the table
  `CalcMeasure` counts) for the EP and the period, restricted to the case's patients: its rows are the case's denominator, its met rows the
  numerator. `AuditTables_AreWhatTheSelectAllCallsCount` checks, for all 56 measures, that the whole table's rows and met rows are exactly
  the numbers `SelectAll`, `SelectAllMu2` and `SelectAllMu2Mod` return.
- **A disagreement.** `SpecCheck.Deviation` records the sheet's pair and the engine's recorded pair: the test fails if the engine gives
  anything else (so a change is noticed), fails if the engine now gives the sheet's pair (take the ID off this list), and is otherwise
  Inconclusive with the ID. Meet and miss cases that agree are in tests that pass; each deviation has a test of its own.

### 2. The sheet map

Every measure of `GetStageMeasureTypes` (20, 22 and 14) is mapped to its sheet and the sheet's threshold in `GetSheetRules`;
`SheetMap_EveryMeasureOfEachStage_HasItsSheetOrIsListedWithoutOne` checks the map against the engine's lists, and
`Thresholds_EachStageAndMeasure_AreTheSheetsMoreThanPercent` checks every threshold the three calls return against it: **all 56 thresholds
match** ("more than N percent"; Modified Stage 2 `ElectronicCopy`'s "greater than 5 percent" is the same).

| Stage | Measure (engine) | Sheet (rule), threshold |
|---|---|---|
| 1 | ProblemList, MedicationList, AllergyList | `3_Maintain_Problem_ListEP`, `5_Active_Medication_List`, `6_Medication_Allergy_List` (Attestation Requirements), 80 |
| 1 | Demographics | `7_Record_Demographics`, 50 |
| 1 | Education | `6_Patient-Specific_Education_Resources`, 10 |
| 1 | ProvOrderEntry; CPOE_MedOrdersOnly | `1_CPOE_for_Medication_Orders`, NUMERATOR / DENOMINATOR; OPTIONAL NUMERATOR / DENOMINATOR, 30 |
| 1 | CPOE_PreviouslyOrdered | no sheet (D13), 30 |
| 1 | Rx | `4_e-prescribing`, 40 |
| 1 | VitalSigns | `2013DefinitionEP_8_Record_Vital_Signs` (April 2013), the first NUMERATOR / DENOMINATOR, 50 (D05) |
| 1 | VitalSigns2014; VitalSignsBMIOnly; VitalSignsBPOnly | `8_Record_Vital_Signs`: NUMERATOR / DENOMINATOR; EXCLUSION 3; EXCLUSION 4, 50 |
| 1 | Smoking | `9_Record_Smoking_Status`, 50 |
| 1 | Lab | `2_Clinical_Lab_Test_Results`, 40 |
| 1 | ClinicalSummaries | `13_Clinical_Summaries`, 50 |
| 1 | Reminders | `4_Patient_Reminders`, 20 |
| 1 | MedReconcile | `7_Medication_Reconciliation`, 50 |
| 1 | SummaryOfCare | `8_Transition_of_Care_Summary`, 50 |
| 1 | ElectronicCopyAccess | `11_Patient_Electronic_Access-`, 50 |
| 2 | CPOE_MedOrdersOnly; CPOE_RadiologyOrdersOnly; CPOE_LabOrdersOnly | `Stage2_EPCore_1_CPOE_MedicationOrders`, Measure 1, 60; Measure 2, 30; Measure 3, 30 |
| 2 | Rx | `Stage2_EPCore_2_ePrescribing`, 50 |
| 2 | Demographics | `Stage2_EPCore_3_RecordingDemographics`, 80 |
| 2 | VitalSigns; VitalSignsBMIOnly; VitalSignsBPOnly | `Stage2_EPCore_4_RecordVitalSigns`: the measure; EXCLUSIONS (3); EXCLUSIONS (4), 80 |
| 2 | Smoking | `Stage2_EPCore_5_RecordSmokingStatus`, 80 |
| 2 | ElectronicCopyAccess; ElectronicCopy | `Stage2_EPCore_7_PatientElectronicAccess`, Measure 1, 50; Measure 2, 5 |
| 2 | ClinicalSummaries | `Stage2_EPCore_8_ClinicalSummaries`, 50 |
| 2 | Lab | `Stage2_EPCore_10_ClinicalLabTestResults`, 55 |
| 2 | Reminders | `Stage2_EPCore_12_PreventiveCare`, 10 |
| 2 | Education | `Stage2_EPCore_13_PatientSpecificEdRes`, 10 |
| 2 | MedReconcile | `Stage2_EPCore_14_MedicationReconciliation`, 50 |
| 2 | SummaryOfCare; SummaryOfCareElectronic | `Stage2_EPCore_15_SummaryCare`, MEASURE 1, 50; MEASURE 2, 10 |
| 2 | SecureMessaging | `Stage2_EPCore_17_UseSecureElectronicMessaging`, 5 |
| 2 | FamilyHistory; ElectronicNote; LabImages | `Stage2_EPMenu_4_FamilyHealthHistory`, 20; `Stage2_EPMenu_2_ElectronicNotes`, 30; `Stage2_EPMenu_3_ImagingResults`, 10 |
| MS2 | CPOE_MedOrdersOnly; CPOE_LabOrdersOnly; CPOE_RadiologyOrdersOnly | `MedicaidEPModStage2_2018_Obj3`, Measure 1, 60; Measure 2, 30; Measure 3, 30 |
| MS2 | Rx | `MedicaidEPModStage2_2018_Obj4`, 50 |
| MS2 | SummaryOfCareElectronic | `MedicaidEPModStage2_2018_Obj5`, 10 |
| MS2 | Education | `MedicaidEPModStage2_2018_Obj6`, 10 |
| MS2 | MedReconcile | `MedicaidEPModStage2_2018_Obj7`, 50 |
| MS2 | ElectronicCopyAccess; ElectronicCopy | `MedicaidEPModStage2_2018_Obj8`, Measure 1, 50; Measure 2, 5 |
| MS2 | SecureMessaging | `MedicaidEPModStage2_2018_Obj9`, 5 |
| MS2 | SummaryOfCare, VitalSigns, Smoking, Demographics | no sheet (D12); Stage 2's 50, 80, 80, 80 |

### 3. Known deviations (EHR4B-Dnn)

Each numeric deviation was confirmed by a run (the test is Inconclusive with the ID; the numbers are the case's, sheet against engine).
D05, D12, D13 and D14 are entries without a number to compare: an older edition, measures with no sheet, and sheet rules the engine does
not compute. The IDs are those of the lead's analysis; D15 is new (found by this package's run), and D16 was found by EHR-4c. **EHR-4c
fixed every numeric deviation** (D01-D04, D06-D11, D15, D16, marked "fixed" below; the section "EHR-4c" says how); D05, D12, D13 and D14
stay as listed.

| ID | Stages | The engine | The sheet (latest edition; older where it differs) | Case: sheet / engine |
|---|---|---|---|---|
| EHR4B-D01 (fixed, EHR-4c) | 1, 2, MS2 (`ElectronicCopyAccess`) | Deadline: the first visit plus 4 days, plus 2 more only when the visit is after a Tuesday; a Tuesday visit's deadline is the Saturday | Within 4 business days (Monday to Friday): `11_Patient_Electronic_Access-` (May 2014), `Stage2_EPCore_7` (August 2014) Measure 1, `MedicaidEPModStage2_2018_Obj8` Measure 1 | Seen Tuesday 4 March, access Monday 10 March (the fourth business day): 1/1 / 0/1, each stage |
| EHR4B-D02 (fixed, EHR-4c) | 2 (`ClinicalSummaries`) | Each visit is compared with the patient's first summary ever (`MIN(DateTEvent)`), with no lower bound | Visits whose summary is provided within one business day of that visit: `Stage2_EPCore_8_ClinicalSummaries` (November 2014) | Two visits, one summary on the day of the first: 1/2 / 2/2 |
| EHR4B-D03 (fixed, EHR-4c) | 1, 2 (`Smoking`; MS2's has no sheet) | Age 13 or older on today's date | Unique patients age 13 or older seen in the period: `9_Record_Smoking_Status` (May 2014), `Stage2_EPCore_5` (October 2012) | A patient of 12 at the visit and all year: 0/0 / 0/1, both stages |
| EHR4B-D04 (fixed, EHR-4c) | 1 (`VitalSigns`) | Age 2 or older on today's date | Unique patients age 2 or over seen: `2013DefinitionEP_8_Record_Vital_Signs` (April 2013), the first numerator and denominator | An infant of 1 with height and weight: 0/0 / 0/1 (`VitalSigns2014`, Stage 2 and the blood-pressure measure agree with their sheets: 1/1, 1/1, 0/0) |
| EHR4B-D05 | 1 (`VitalSigns`) | Calculates the April 2013 edition's first numerator and denominator (age 2 or over, all three signs), beside `VitalSigns2014` | The May 2014 edition, `8_Record_Vital_Signs`, has only the newer definition (blood pressure from age 3), which `VitalSigns2014` follows | No number: the engine's `VitalSigns` agrees with the 2013 sheet (1/5 on the vital-signs patients) apart from D04 |
| EHR4B-D06 (fixed, EHR-4c) | 1 (`Reminders`) | "5 years old or younger" coded as younger than 5 at the start of the period (`Birthdate > start - 5 years`) | Unique patients 65 years old or older or 5 years old or younger: `4_Patient_Reminders` (May 2014) | A child who is 5 on every day of 2014, reminded: 1/1 / 0/0 |
| EHR4B-D07 (fixed, EHR-4c) | 2 (`Reminders`) | Patients whose primary provider is the EP, with two or more visit dates with any provider in the 24 months before | Two or more office visits with the EP in the 24 months before: `Stage2_EPCore_12_PreventiveCare` (October 2012) | Two visits with the EP, another primary provider, reminded: 1/1 / 0/0; two visits with another provider, the EP primary, reminded: 0/0 / 1/1 |
| EHR4B-D08 (fixed, EHR-4c) | 1, 2, MS2 (`MedReconcile`) | Counts patients seen by the EP in the period who had a transition received; met only when there are as many reconciliations as transitions | Transitions of care received by the EP in the period; those reconciled: `7_Medication_Reconciliation` (May 2014), `Stage2_EPCore_14` (October 2012), `MedicaidEPModStage2_2018_Obj7` | Two transitions, one reconciled: 1/2 / 0/1; a transition received and reconciled for a patient not seen in the period: 1/1 / 0/0; each stage |
| EHR4B-D09 (fixed, EHR-4c) | 2 (`SecureMessaging`) | A message from the patient of any date counts | A message sent by the patient to the EP during the reporting period: `Stage2_EPCore_17_UseSecureElectronicMessaging` (October 2012) | A patient seen whose only message is of the year before: 0/1 / 1/1 |
| EHR4B-D10 (fixed, EHR-4c) | MS2 (`Education`) | Education events of any date count | Within the reporting period when it is a full calendar year (`MedicaidEPModStage2_2018_Obj6`, Additional Information); the 2017 edition: no earlier than the start of the period's calendar year | Resources given only the year before: 0/1 / 1/1. (The Stage 1 and Stage 2 sheets give no time, so those stages are not compared.) |
| EHR4B-D11 (fixed, EHR-4c) | 1, 2 (`Lab`) | Every lab order by the EP in the period is in the denominator | Only tests whose results are a positive or negative affirmation or a number: `2_Clinical_Lab_Test_Results` (May 2014), `Stage2_EPCore_10` (November 2014) | A test with a free-text result: 0/0 / 0/1, both stages |
| EHR4B-D12 | MS2 (`SummaryOfCare`, `VitalSigns`, `Smoking`, `Demographics`) | Calculated, with Stage 2's queries and thresholds (50, 80, 80, 80) | No sheet: the 2015-2017 rule removed these objectives; neither the 2018 nor the 2017 edition has them (Obj5 has only the electronic exchange) | No number: `ModifiedStage2_TheMeasuresWithNoSheet_CountAsStage2Does_D12` checks they equal Stage 2's on the fixture; D03 applies to MS2's `Smoking` too |
| EHR4B-D13 | 1 (`CPOE_PreviouslyOrdered`) | Calculated: the patients for whom the EP previously ordered medications (the engine's comment names CMS FAQ #3257), 30 | No sheet: `1_CPOE_for_Medication_Orders` (May 2014) has the two numerators and denominators only; the FAQ is not in the batches | No number; the golden numbers cover it |
| EHR4B-D14 | all | Not calculated (`SelectAllMu2` and `SelectAllMu2Mod` remove the types the engine has for them) | Yes/no attestations and public health: Stage 1 (May 2014) `1_Drug_Formulary_Checks`, `2_Drug_Interaction_ChecksEP`, `3_Patient_Lists`, `9_Immunization_Registries_Data_Submission`, `10_Syndromic_Surveillance_Data_SubmissionEP`, `11_Clinical_Decision_Support_Rule`, `15_Core_ProtectElectronicHealthInformation`; Stage 2 `Stage2_EPCore_6_ClinicalDecisionSupport`, `_9_ProtectElectronicHealthInfo`, `_11_PatientLists`, `_16_ImmunizationRegistriesDataSubmission`, `Stage2_EPMenu_1_SyndromicSurveillanceDataSub`, `_5_ReportCancerCases`, `_6_ReportSpecificCases`, and `Stage2_EPCore_15` MEASURE 3; MS2 `Obj1` (security risk analysis), `Obj2` (both CDS measures, drug interaction checks), `Obj10` (public health). Rules inside computed measures: e-prescribing's formulary query (`Stage2_EPCore_2`, `MedicaidEPModStage2_2018_Obj4`: the engine counts prescriptions sent electronically and has no record of the query); Stage 2 e-prescribing's second denominator (with controlled substances) is not offered. The 2013 Stage 1 edition's `2013DefinitionEP_12_Electronic_Copy_of_Health_Information` is not calculated, which agrees with the May 2014 edition (it replaced it by patient electronic access) | No number |
| EHR4B-D15 (fixed, EHR-4c) | 1, 2, MS2 (`ElectronicCopyAccess`); 2 (`ClinicalSummaries`) | Compares the event's date and time (`PIn.Date` keeps the time) with a deadline at midnight of the last day, so an event during the last day misses (Stage 1's clinical summaries compare dates in SQL and are not affected) | The last business day counts: within 4 business days (the sheets of D01); within one business day (`Stage2_EPCore_8`) | Seen Monday, access Friday 11:00 (the fourth business day): 1/1 / 0/1, each stage; a summary the next business day at 11:00 (Tuesday after a Monday visit, Monday after a Friday visit): 1/1 / 0/1 each |
| EHR4B-D16 (fixed, EHR-4c) | 1 (`ClinicalSummaries`) | Deadline: the visit plus 5 days after a Wednesday, Thursday or Friday, plus 3 otherwise, so a Saturday visit's deadline is the Tuesday (found by EHR-4c; no EHR-4b case had a Saturday visit) | Within three business days: `13_Clinical_Summaries` (May 2014): after a Saturday, the Wednesday | Seen Saturday 8 March, the summary Wednesday 12 March: 1/1 / 0/1 |

**Proposed, checked and not listed.** Attempt A's "Stage 1 access threshold 50 against the 2013 sheet's at least 10": the May 2014 edition
(`11_Patient_Electronic_Access-`) says more than 50 percent, the engine's threshold; the April 2013 sheet's "at least 10 percent"
(`2013DefinitionEP_5_Patient_Electronic_Access`) belongs to the older timely-access measure, which the engine keeps as the deprecated
`TimelyAccess` (10) and does not calculate. The engine follows the latest edition, so this is no deviation. **Checked by a case, no
deviation:** Modified Stage 2 view, download or transmit takes the calendar year (an action of the year before: 0/1, as the 2018 sheet);
Modified Stage 2 secure messaging counts web mail sent by the EP and not a patient's message alone (1/3, as the 2018 sheet); an imaging
result still expected (`DocNum` -1) is missed; an unsigned progress note does not count; the e-prescribing example of the plan (4
prescriptions, 3 electronic: 75 percent) and a controlled substance in no denominator. **By reading only:** family history counts any
`familyhealth` row, and `FamilyRelationship` has only first-degree relatives (parent, sibling, offspring). Not compared with any sheet: the
exclusion counts (the sheets' exclusions are attestation choices); they are in the golden numbers.

### 4. Tests

`tests/EhrTests/MeasureSpecTests.cs`, 36 tests: 24 that pass and 12 deviation tests that are Inconclusive by design (one per row above with a
number, D15 in two: online access and clinical summaries). The meet and miss cases:

| Test | Stages | Meet / miss (sheet numbers) |
|---|---|---|
| `SheetMap_EveryMeasureOfEachStage_HasItsSheetOrIsListedWithoutOne` | all | the map of section 2 against `GetStageMeasureTypes` (no database) |
| `Fixture_TheWeekdaysTheBusinessDayCasesNeed_AndTheEnginesCodesReadAtRunTime` | all | the weekdays, the period, the ages today, the two codes read (no database) |
| `AuditTables_AreWhatTheSelectAllCallsCount` | all | the 56 measures' audit tables against the three calls |
| `Thresholds_EachStageAndMeasure_AreTheSheetsMoreThanPercent` | all | the 56 thresholds |
| `Golden_TheThreeSelectAllCalls_GiveTheRecordedNumbers` | all | `Fixtures/MeasureSpecGolden.txt` (numerator/denominator, threshold and exclusion count of each measure) |
| `ProblemMedicationAllergyLists_Stage1_...` | 1 | an entry, "none known", nothing: 2/3 each |
| `Demographics_...` | 1, 2 | all elements, declined, no ethnicity: 2/3 |
| `VitalSigns_EachNumerator_...` | 1, 2 | five patients: `VitalSigns2014` 2/5, BMI only 3/5, BP only 2/4, the 2013 `VitalSigns` 1/5; Stage 2 2/3 (the patients the sheet's "and/or" does not decide), 3/5, 2/4 |
| `Smoking_...` | 1, 2 | recorded, not recorded: 1/2 |
| `ModifiedStage2_TheMeasuresWithNoSheet_CountAsStage2Does_D12` | MS2 | the four measures equal Stage 2's |
| `Cpoe_...` | 1, 2, MS2 | Stage 1 by patient 1/2 (a patient with no medication in neither); orders 1/2; lab and radiology orders 1/2 each, a radiology order no lab order and the other way round (0/0) |
| `EPrescribing_...` | 1, 2, MS2 | 4 prescriptions, 3 electronic: 3/4 = 75 percent; a controlled substance in none |
| `LabResults_...` | 1, 2 | numeric, coded positive/negative (the engine's code), not incorporated, the older order with and without a panel: 3/5; radiology orders 0/0 |
| `ImagingResults_...` | 2 | attached, expected: 1/2 |
| `OnlineAccess_WithinFourBusinessDays_...` | 1, 2, MS2 | same day, third business day, sixth, none: 2/4 |
| `ViewDownloadTransmit_...` | 2, MS2 | in the period, none: 1/2; MS2 the year before: 0/1 |
| `ClinicalSummaries_WithinTheStagesBusinessDays_...` | 1, 2 | Stage 1: same day, next day, third business day, fourth, none, Friday to Monday: 4/6; two visits one summary 1/2. Stage 2: same day, third, fourth, none: 1/4 |
| `Education_ResourcesProvided_...` | 1, 2, MS2 | given, none: 1/2 |
| `Reminders_Stage1_...` | 1 | two of 68 (one reminded), a child of 3, an adult: 2/3 |
| `PreventiveCare_Stage2_...` | 2 | two prior visits reminded, not reminded, one visit: 1/2 |
| `MedReconcile_...` | 1, 2, MS2 | reconciled, not: 1/2 |
| `SummaryOfCare_...` | 1, 2, MS2 | provided, not, electronic: 2/3 (Stage 1, Stage 2 MEASURE 1); electronic 1/3 (Stage 2 MEASURE 2, MS2 Obj5) |
| `SecureMessaging_...` | 2, MS2 | Stage 2 from the patient, none: 1/2; MS2 web mail sent, none, a patient's message alone: 1/3 |
| `FamilyHistoryAndElectronicNotes_...` | 2 | a parent, none: 1/2; signed, unsigned, none: 1/3 |

The deviation tests: `..._D01`, `..._D02`, `..._D03`, `..._D04`, `..._D06`, `..._D07`, `..._D08`, `..._D09`, `..._D10`, `..._D11`, and
`OnlineAccess_OnTheFourthBusinessDay_IsTimely_D15` and `ClinicalSummaries_Stage2_ASummaryDuringTheNextBusinessDay_IsWithinOne_D15`.

### 5. Build and test record

Full lane build of `OpenDental.Local.slnf` (Debug|x86) at `c5a797b92`: 0 errors; the two warnings are the existing MSB3270 architecture
warnings, none in a changed file. Then `run-tests.ps1 -Mode Targeted -Include EhrTests,NoHqTests` (result files in
`.git/od-tools/test-results/` of the main checkout):

| Run | EhrTests | NoHqTests |
|---|---|---|
| `ehr4b-run1.txt` (first run, no golden file yet) | 244: 230 passed, 2 failed, 12 skipped. Failed: the golden test (no file; its message gave the lines recorded in `Fixtures/MeasureSpecGolden.txt`) and `ValueSetDbTests.LoadTime_AFullSyntheticRelease_LoadsInUnderASecond` (EHR-2's timing test: first load 1635 ms against its 1 second, on a machine with other builds running; it passed in the next run, and this package touches nothing it loads). Skipped: the 12 deviation tests, each Inconclusive with its recorded engine numbers, so every proposed numeric deviation and D15 was confirmed by this run | 57 of 57 passed |
| `ehr4b-final.txt` (after the full build) | 244: 232 passed, 0 failed, 12 skipped (the 12 deviation tests, Inconclusive by design; MeasureSpecTests 24 passed) | 57 of 57 passed |
| `ehr4b-3.txt` (review fix: `Vs.Child2` born 1 January 2012, so 2 on every day of 2014 and the vital-signs case holds whichever day the age is read on; full build 0 errors) | 244: 232 passed, 0 failed, 12 skipped, the same as above; the golden test and the vital-signs case passed unchanged | 57 of 57 passed |

Every meet and miss case agreed with its sheet on the first run, and no proposed deviation was dropped by a run (the threshold proposal
dropped above was dropped by reading the May 2014 edition). `InitSqlTests` and `ForkMigrationTests` were not run (no schema change). After
both runs no `ehr4b_` database was left on the server.

### 6. For the lead

- **Engine fixes** (plan section 15) are the numeric deviations D01-D04 and D06-D11, D15; each test fails when its fix lands, saying to take
  the ID off this list and make the case a sheet case, and the golden file is then recorded again. D01 and D15 together decide the business-day
  arithmetic of three measures. D05, D12 and D13 are choices for the owner (keep the older or extra measures, or drop them); D14 needs none.
- **Release notes**: none; the package adds tests only and changes nothing an office sees.
- **Project baseline**: `tests/EhrTests` gains two `Compile` items by its default glob (`MeasureSpecTests.cs`,
  `Fixtures/MeasureSpecFixture.cs`); the golden file is not an item. `tools/project-baseline` is re-recorded at the next gate.
- **Plan section 10.2** names `tests/EhrTests/Support/MeasureCalcFixture.cs` as EHR-4b's; it was not needed and not edited (EHR-4b builds its
  own fixture under `tests/EhrTests/Fixtures/`).

## EHR-4c: the engine fixed to the sheets

Package EHR-4c, assigned by the lead after EHR-4b (plan section 9.3), on branch `ehr/ehr4c-1` from `main` `282bfa06c`. Each numeric
deviation of EHR-4b's list now gives the latest sheet's numbers, in the audit tables of `GetTable` (Stage 1), `GetTableMu2` (Stage 2) and
`GetTableMu2Mod` (Modified Stage 2). Those tables are what `SelectAll`, `SelectAllMu2` and `SelectAllMu2Mod` count and what the Measure Calc
detail lists (`GetAuditTable`; `AuditTables_AreWhatTheSelectAllCallsCount` checks it for all 56 measures), so the window's numbers and its
patient lists follow the same rules. Files: `OpenPmsDentalBusiness/Data Interface/EhrMeasures.cs` (edited byte for byte, so the `0x92`
byte and the CRLF line ends are kept), `tests/EhrTests/MeasureSpecTests.cs`, `tests/EhrTests/Fixtures/MeasureSpecGolden.txt`, this
section and the marks in the list of section 3 above, the plan and `docs/release-notes/next.md`. **No schema change; no saved row is
changed** (the engine writes nothing; the `ehrmeasure` rows stay as they are). No project file was edited.

The sheets are those of EHR-4b's "Public basis" (batches M and M2 of 2026-11-14, read as data); the latest edition decides.

### 1. Each deviation fixed

Three private helpers, beside `GetProvsOrNone`, each with `Meth.NoCheckMiddleTierRole()` and called only from the three Middle Tier
methods: `AddBusinessDays` (the day N business days, Monday to Friday, after a date, the date's own day being day 0; the time dropped),
`IsOnlineAccessTimely` and `GetMedReconcileTransitions`.

| ID | Stages | The fix | The test (the sheet's numbers; the engine's before) |
|---|---|---|---|
| D01 | 1, 2, MS2 (`ElectronicCopyAccess`) | The deadline is `AddBusinessDays(first visit in the period, 4)`: seen Monday, the Friday; Tuesday, the next Monday; Saturday, the Thursday. The three stages share `IsOnlineAccessTimely`. Stage 1's query now takes the first access provided (`MIN`), as Stage 2's and Modified Stage 2's did; its join kept any one of several | `OnlineAccess_ATuesdayVisit_TheNextMondayIsTheFourthBusinessDay_D01`: 1/1 each stage (was 0/1) |
| D02 | 2 (`ClinicalSummaries`) | Each visit (patient and day) is joined with the summaries of its own day or later and takes the first of them, not the patient's first summary ever; met when that one is no later than `AddBusinessDays(visit, 1)` | `ClinicalSummaries_Stage2_ASummaryOfAnEarlierVisit_DoesNotCountForALaterOne_D02`: 1/2 (was 2/2) |
| D03 | 1, 2 (and MS2, D12) (`Smoking`) | `HAVING MIN(Birthdate)<=MAX(ProcDate)-INTERVAL 13 YEAR`: 13 or older at the last visit with the EP in the period, in place of today's date | `Smoking_APatientOf12AtTheVisit_IsNotInTheDenominator_D03`: 0/0 in Stage 1, Stage 2 and Modified Stage 2 (was 0/1) |
| D04 | 1 (`VitalSigns`) | The same with 2 years | `VitalSigns_AnInfantOf1_IsInNoDenominatorOfAge2_D04`: 0/0 (was 0/1) |
| D06 | 1 (`Reminders`) | `Birthdate > start - 6 years`: 5 years old or younger (the sixth birthday not yet reached) at the start of the period; 65 or older is unchanged | `Reminders_Stage1_AChildOf5AllYear_IsInTheDenominator_D06`: 1/1 (was 0/0) |
| D07 | 2 (`Reminders`) | The two office visits of the 24 months before the period are completed procedures of the EP's providers on two different days; the condition that the EP is the primary provider is removed. Kept: a birthdate entered and the status Patient (the sheet says nothing of them; they are not in the list) | `PreventiveCare_Stage2_TheVisitsAreWithTheEP_NotThePrimaryProvider_D07`: `Rem2.OtherPrimary` 1/1 (was 0/0), `Rem2.VisitsWithOther` 0/0 (was 1/1) |
| D08 | 1, 2, MS2 (`MedReconcile`) | `GetMedReconcileTransitions`: one row per transition of care received by the EP in the period, whether or not the patient had a visit: an incoming referral (`RefFrom`) marked as a transition of care and dated in the period, whose provider is one of the EP's, or which names none (`ProvNum` 0 or below: the referral window saves -1 on every incoming referral, `FrmRefAttachEdit`) for a patient whose primary provider is one of the EP's. A reconciliation event in the period counts for one transition: the latest one not yet reconciled dated on or before its day (the program's reconciliation events carry no link to a referral). Each row's explanation names the transition's date and the reconciliation's | `MedReconcile_TheDenominatorCountsTransitions_NotPatientsSeen_D08`: `MedRec.TwoOne` 1/2 (was 0/1), `MedRec.NoVisit` 1/1 (was 0/0), each stage |
| D09 | 2 (`SecureMessaging`) | The patient's message must be dated in the period (and the first such message is taken, where the join kept any) | `SecureMessaging_Stage2_AMessageOfTheYearBefore_DoesNotCount_D09`: 0/1 (was 1/1) |
| D10 | MS2 (`Education`) | Education events from 1 January of the period's first year to 31 December of its last: `MedicaidEPModStage2_2018_Obj6` (July 2018), Additional Information, counts the action within the period when it is a full calendar year, otherwise within the calendar year in which the period occurs; both are that calendar year for a period inside one year. Stage 1 and Stage 2 are unchanged (their sheets give no time) | `Education_ModifiedStage2_ResourcesOfTheYearBefore_DoNotCount_D10`: 0/1 (was 1/1) |
| D11 | 1, 2 (`Lab`) | An `ehrlab` order whose results are all neither a number (`NM`, `SN`) nor a coded positive/negative result of the engine's list is left out of the denominator; an order with no result yet stays in and is missed, as before; the older `medicalorder` lab orders are as before. The denominator text says so ("except those whose results are neither positive/negative nor numeric"; also Modified Stage 2's, which does not calculate `Lab`) | `LabResults_AFreeTextResult_IsNotInTheDenominator_D11`: 0/0 both stages (was 0/1) |
| D15 | 1, 2, MS2 (`ElectronicCopyAccess`); 2 (`ClinicalSummaries`) | With D01 and D02: a deadline is a date, and the event's date is compared with it (`.Date`), so an event at any time of the last business day counts | `OnlineAccess_OnTheFourthBusinessDay_IsTimely_D15`: 1/1 each stage (was 0/1); `ClinicalSummaries_Stage2_ASummaryDuringTheNextBusinessDay_IsWithinOne_D15`: `ClinSum.NextDay`, `ClinSum.FridayMonday` 1/1 each (was 0/1) |
| D16 | 1 (`ClinicalSummaries`) | Found by EHR-4c and fixed in the review round (`ehr/ehr4c-3`): Stage 1's SQL deadline gives a Saturday visit 4 days (the Wednesday); Wednesday to Friday keep 5 and Sunday to Tuesday 3, which were right. Still compared by date in SQL. Two fixture patients were added for it (`ClinSum.SaturdayWednesday`, `ClinSum.SaturdayThursday`, seen Saturday 8 March) | `ClinicalSummaries_Stage1_ASaturdayVisit_TheWednesdayIsTheThirdBusinessDay_D16`: Wednesday 1/1 (was 0/1), Thursday (the fourth business day) 0/1; Stage 2 (one business day, the Monday) 0/2 |

**The day of the age (D03, D04).** No sheet of the batches names a day other than the visit: the latest editions define the denominators
as "unique patients age 13 or older seen by the EP during the EHR reporting period" (`9_Record_Smoking_Status`, May 2014;
`Stage2_EPCore_5_RecordSmokingStatus`, October 2012) and "unique patients age 2 or over seen by the EP during the EHR reporting period"
(`2013DefinitionEP_8_Record_Vital_Signs`, April 2013, the first denominator). The engine takes the age at the patient's last visit with
the EP in the period, the oldest the patient is at any visit counted, which is also the day the engine's own exclusion counts already
use ("at the time of their last visit"). The Stage 1 reminders sheet (`4_Patient_Reminders`, May 2014) names no day and counts patients
not seen in the period, so D06 keeps the engine's day, the start of the period.

### 2. Kept as they were

As the owner's no-cut rule says: **D05** (Stage 1's 2013-edition `VitalSigns` beside `VitalSigns2014`), **D12** (the four Modified Stage 2
measures with no sheet: they still count as Stage 2's, and D03's fix applies to Modified Stage 2's `Smoking` too, which
`ModifiedStage2_TheMeasuresWithNoSheet_CountAsStage2Does_D12` checks), **D13** (`CPOE_PreviouslyOrdered`). **D14** (yes/no attestations and
rules the engine has no record of) stays not calculated. Exclusion counts and thresholds are unchanged.

### 3. The golden numbers that moved

`Fixtures/MeasureSpecGolden.txt` recorded again from the first EHR-4c run (its comment says so). 16 of the 56 lines moved, each by a
fixed deviation; no threshold and no exclusion count moved:

| Line | Before | After | Why |
|---|---|---|---|
| `SelectAll VitalSigns` | 1/81 | 1/80 | D04: `Vs.Infant` (1 at the visit) is in no denominator |
| `SelectAll Smoking`, `SelectAllMu2 Smoking`, `SelectAllMu2Mod Smoking` | 1/81 | 1/76 | D03: the five patients under 13 at their visit (`Vs.Child2`, `Vs.Infant`, `Smoke.Age12`, `Rem1.Child3`, `Rem1.Age5`) leave; 76 is now the exclusion count's own number of patients 13 or older at their last visit |
| `SelectAll Lab`, `SelectAllMu2 Lab` | 3/8 | 3/7 | D11: `Lab.Text` leaves |
| `SelectAll Reminders` | 2/5 | 3/6 | D06: `Rem1.Age5` (5 all year, reminded) joins |
| `SelectAll MedReconcile`, `SelectAllMu2 MedReconcile`, `SelectAllMu2Mod MedReconcile` | 1/3 | 3/5 | D08: a row per transition (`MedRec.TwoOne` is 1 of 2) and `MedRec.NoVisit` (1 of 1) joins |
| `SelectAll ElectronicCopyAccess`, `SelectAllMu2 ElectronicCopyAccess`, `SelectAllMu2Mod ElectronicCopyAccess` | 2/81 | 4/81 | D01: `Access.TuesdayMonday` met; D15: `Access.Friday` met |
| `SelectAllMu2 ClinicalSummaries` | 3/82 | 4/82 | D15: `ClinSum.NextDay` and `ClinSum.FridayMonday` met (+2); D02: the second visit of `ClinSum.TwoVisits` missed (-1) |
| `SelectAllMu2 SecureMessaging` | 2/81 | 1/81 | D09: `Msg.Before` (a message of 2013 only) missed |
| `SelectAllMu2Mod Education` | 2/81 | 1/81 | D10: `Edu.Before` (resources of 2013 only) missed |

`SelectAllMu2 Reminders` stays 2/3 with other patients (D07): `Rem2.OtherPrimary` (met) joins, `Rem2.VisitsWithOther` (met) leaves.

**Recorded again for D16 (review round, 2026-11-15, `ehr/ehr4c-3`).** The two Saturday patients are seen by the EP, so 31 of the 56
lines moved, each by them; no threshold moved:

| Lines | Before | After | Why |
|---|---|---|---|
| Every measure of unique patients seen (`ProblemList`, `Demographics`, `ElectronicCopyAccess` and the rest, all three stages) | N/81 (`VitalSigns` 1/80, `VitalSignsBPOnly` 2/79, `Smoking` 1/76) | N/83 (1/82, 2/81, 1/78) | The two patients join each denominator, met in none. The exclusion counts that count the EP's patients moved by 2 with them (79 to 81, 82 to 84, 76 to 78) |
| `SelectAll ClinicalSummaries` | 5/82 | 6/84 | D16: `ClinSum.SaturdayWednesday` met (the Wednesday is the third business day), `ClinSum.SaturdayThursday` missed (the fourth) |
| `SelectAllMu2 ClinicalSummaries` | 4/82 | 4/84 | Both missed: one business day after a Saturday is the Monday |

The numerators of the other lines and the visit-based lines (`ProvOrderEntry`, the CPOE lines, `Rx`, `Lab`, `Reminders`, `MedReconcile`,
`SummaryOfCare`, `LabImages`) did not move.

### 4. Tests

`MeasureSpecTests.cs`, 37 tests (36, and D16's of the review round), all pass, none Inconclusive. The 12 deviation tests keep their names (each ends in its ID) and assert the
sheet's numbers with `SpecCheck.Sheet`; each comment says what the engine gave before. D03's test also checks Modified Stage 2.
`SpecCheck.Deviation` stays, unused, for the next deviation found. The fixture (`Fixtures/MeasureSpecFixture.cs`) was unchanged in the first round: every case
of EHR-4b's list was there; the review round added D16's two Saturday patients (and D16's test, and two weekday checks in
`Fixture_TheWeekdaysTheBusinessDayCasesNeed_AndTheEnginesCodesReadAtRunTime`), as the review finding asked. `MeasureCalcTests.cs` is unchanged: none of its expected numbers moved (its fixture asserts only `ProblemList`'s
2/4 and that the window gives what the three calls give; `ProviderWithNoKeyRow_NoSqlError_DenominatorZero` still finds 0 everywhere: the
new reconciliation query reads a referral's provider only when it is positive, so the guard's `-1` never meets an incoming referral's
`-1`). Nothing else in `tests/EhrTests` changed, and no test assembly was added.

### 5. Found, not fixed (for the lead)

- **Stage 1 clinical summaries on a Saturday** (found here, fixed in the review round as EHR4B-D16; see section 1 and the list).
- **The EHR window's Stage 1 clinical summaries** (`GetMu`) have the same Saturday rule (3 days, plus 2 only after a Wednesday to Friday
  visit). It is not the Measure Calc window and keeps its own rules (next item), so the review round left it.
- **Holidays.** Business days are Monday to Friday, as the brief says; no sheet defines a holiday calendar.
- **The fixture's header comment** (`Fixtures/MeasureSpecFixture.cs`, lines 13-16) still says the engine takes two ages on today's date;
  the brief kept that file out of this package. The guard it describes still holds, and the test's own comment now says why it stays.
- **The EHR window's per-patient summaries** (`GetMu`, `GetMu2`, `GetMu2Mod`) keep their own rules (the last year from today, today's
  age); they are not the Measure Calc window and were not in the list.

### 6. Build and test record

Full lane build of `OpenDental.Local.slnf` (Debug|x86) at `d75cd52ee`: 0 errors; the warnings are the existing ones, none in a changed
file. Then `run-tests.ps1 -Mode Targeted` (result files in `.git/od-tools/test-results/` of the main checkout):

| Run | EhrTests | NoHqTests | MiddleTierMockTests |
|---|---|---|---|
| `ehr4c-run1.txt` (engine and tests committed, the golden file not yet recorded; `-Include EhrTests,NoHqTests`) | 250: 249 passed, 1 failed: the golden test, whose message gave the lines now recorded. Every deviation test passed on this first run | not built yet in this worktree (built by the full build) | not run |
| `ehr4c-final.txt` (after the full build; `-Include EhrTests,NoHqTests,MiddleTierMockTests`) | 250 of 250 passed (MeasureSpecTests 36; none skipped or inconclusive) | 57 of 57 passed | 125 of 125 passed (its Middle Tier rules accept the three private helpers) |

Review round (`ehr/ehr4c-3`, D16), full lane build of `OpenDental.Local.slnf` at `eabc4e6f1` (the engine fix and the test): 0 errors.
`ehr4c3-run1.txt` (`-Include EhrTests,NoHqTests,MiddleTierMockTests`): EhrTests 251, 250 passed, 1 failed: the golden test, whose message
gave the lines then recorded (D16's test passed); NoHqTests 57 of 57; MiddleTierMockTests 125 of 125. `ehr4c3-run2.txt` (the same, after
the golden file): EhrTests 251 of 251 (MeasureSpecTests 37), NoHqTests 57 of 57, MiddleTierMockTests 125 of 125.

No `ehr` scratch database was left on the server after the runs. EHR-4c adds no database test: the runs build EhrTests' existing
`ehr1_`, `ehr4a_` and `ehr4b_` scratch databases, each dropped by its class. `InitSqlTests` and `ForkMigrationTests` were not run (no
schema change).

### 7. For the lead

- **Release notes**: one bullet in `docs/release-notes/next.md`, section "EHR: the Meaningful Use measures window (Measure Calc)".
- **Project baseline**: no item added or removed.
- **Choices made here, for review**: D08 counts an incoming referral that names no provider for the patient's primary provider (the
  program records no receiving provider on incoming referrals); D06 keeps the start of the period as the day of the age.

## EHR-4d: the engine's follow-ups, and the EHR window on Measure Calc's rules

Package EHR-4d, the follow-up of EHR-4c assigned by the lead on 2026-11-15, on branch `ehr/ehr4d-1` from `main` `f19da99ce`. It closes
the open ends of EHR-4c (its section 5) and the lead's review items: four Measure Calc rules (D11, D08, D10, D06) and the EHR window's
per-patient summary (`GetMu`, `GetMu2`, `GetMu2Mod`, the grid of `FormEHR`), which kept the old rules. Files:
`OpenPmsDentalBusiness/Data Interface/EhrMeasures.cs` (edited byte for byte: the `0x92` byte and the CRLF line ends kept),
`tests/EhrTests/MeasureSpecTests.cs` (now a `partial` class), `tests/EhrTests/MeasureWindowTests.cs` (new, the other part of that class, so
the scratch database is built and dropped once), `tests/EhrTests/Fixtures/MeasureSpecFixture.cs`, `tests/EhrTests/Fixtures/MeasureSpecGolden.txt`,
this section and the plan. **No schema change; no saved row is changed; no project file was edited.** The lead's decisions on EHR-4c's
questions are kept: an incoming referral (ProvNum -1) is the patient's primary provider's transition, and the Stage 1 reminders take the
age at the period's start.

### 1. Measure Calc (the audit tables of the three stages)

| Item | The change | The test (the sheet's numbers; main's engine) |
|---|---|---|
| D11 (Stage 1, Stage 2 `Lab`) | The older lab orders (`medicalorder` of type Laboratory, `labpanel`, `labresult`; the 2011 edition) take the rule of the `ehrlab` branch: an order whose results are all neither a positive or negative affirmation nor a number is left out. `labresult` has no value type (the lab panel import keeps the whole OBX-5 field, components and all), so a result counts when its first component is a code of the engine's positive/negative list (`_snomedLabResult`), or it is the word positive or negative (POS, NEG), or, with the component separators taken out, a number with an optional comparator, ratio or range (5.5, `<200`, `1:128`, `2-5`): `GetWhereLabResultPosNegOrNumeric`. An order with a panel and no result row stays in, met by its panel as before (`Lab.OldPanel`), as an `ehrlab` order with no result stays in. The same query in `GetTableMu2Mod` (which does not calculate `Lab`) has the same change | `LabResults_TheOlderLabOrders_AFreeTextResult_IsNotInTheDenominator_D11`: `Lab.OldText` 0/0 both stages (main: 1/1); `Lab.OldNegative`, `Lab.OldCoded`, `Lab.OldNumeric` 3/3 |
| D08 (`MedReconcile`, three stages) | `GetMedReconcileTransitions` leaves out a deleted patient (`PatStatus` Deleted). The other measures leave such a patient out by needing a visit (the program sets Deleted only on a new patient cancelled before anything is entered, `Patients.Delete`); a transition needs no visit, so the status is checked. Inactive, archived, deceased, non-patient and prospective patients stay: a transition received in the period happened whatever the record's status now, and the visit-based measures count those patients too when they were seen | `MedReconcile_ADeletedPatientsTransition_IsInNoDenominator_D08`: `MedRec.Deleted` 0/0 each stage (main: 1/1) |
| D10 (Modified Stage 2 `Education`) | `MedicaidEPModStage2_2018_Obj6` (July 2018), Additional Information: the action counts within the period when it is a full calendar year, otherwise within the calendar year in which the period occurs. EHR-4c took 1 January of the period's first year to 31 December of its last, which for a period across a year boundary is two years for every patient. EHR-4d takes **the period's own calendar years a visit at a time**: the resources count when they are dated in the calendar year of one of the patient's visits with the EP in the period (an `INNER JOIN` of the events on the visits, `YEAR(ProcDate)=YEAR(DateTEvent)`). For a full calendar year, or a period inside one, this is the same calendar year as before; across a boundary a patient seen only in 2015 needs 2015's resources. The sheet does not define a period across a boundary (a Medicaid reporting period lies in one calendar year); this reading keeps the text's two cases and applies "the calendar year in which the period occurs" to each visit's part of the period | `Education_ModifiedStage2_APeriodAcrossAYearBoundary_TakesTheVisitsCalendarYear_D10`, period 1 July 2014 to 30 June 2015, seen 2 March 2015: resources of 3 March 2014 (`Edu.CrossBefore`) 0/1 (main: 1/1); of 3 August 2015 (`Edu.CrossAfter`) 1/1; Stage 1 and Stage 2 unchanged (any date) 2/2 |
| D06 (Stage 1 `Reminders`, exclusion count) | The count of the patients seen who are 65 or older or 5 or younger takes the ages at the period's start, the day the denominator takes them (the lead kept it), and needs a birthdate entered, as the denominator does; the description says so | `Reminders_Stage1_TheExclusionCount_TakesTheAgesAtThePeriodsStart_D06`, period 2015: `Rem1.Turns65` (64 on 1 January 2015, 65 at the visit) is in no denominator and the count is 0 (main: 1) |

### 2. The EHR window

`GetMu`, `GetMu2` and `GetMu2Mod` keep their signatures (`FormEHR` is unchanged) and call new overloads with a period, which do the
Middle Tier call: the window's period is the year before today, to today, as before (`EhrWindow_WithoutAPeriod_TakesTheYearBeforeToday`).
The window has no EP: it counts the patient's visits (completed procedures, broken appointments left out, as Measure Calc) with any
provider. The helpers are private, beside `AddBusinessDays` (the region "The EHR window's rules (EHR-4d)"); `MatchReconciliations` and
`IsOnlineAccessTimely` are shared with Measure Calc, so the two cannot drift apart.

| Measure (stages) | The window before | Now, as Measure Calc |
|---|---|---|
| `Smoking` (1, 2, MS2) | N/A under 13 today | N/A under 13 at the last visit in the period (D03) |
| `VitalSigns` (1, the 2013 edition) | blood pressure from 3 today, no age floor | N/A under 2 at the last visit (D04); blood pressure from 2, as height and weight (the 2013 edition's first numerator, D05) |
| `VitalSigns2014` (1), `VitalSigns` (2, MS2), `VitalSignsBPOnly` (1, 2) | blood pressure from 3 today | from 3 at the last visit |
| `ClinicalSummaries` (1) | 3 days, 5 after a Wednesday to Friday (a Saturday visit's deadline the Tuesday) | 3 business days (D16) |
| `ClinicalSummaries` (2) | 1 day, 3 after a Friday (a Saturday visit's deadline the Sunday) | 1 business day (D02, D15) |
| `ElectronicCopyAccess` (1, 2, MS2) | met by any access, whenever given | the first access no later than the fourth business day after the first visit in the period (D01, D15); N/A with no visit |
| `Reminders` (1) | today's age; an age of 0 (under 1) read as no birthdate; no visit asked | the age at the period's start (D06); no birthdate is `Birthdate` before 1880; N/A without a completed visit (any provider, as Measure Calc's query) after the day three years before the period's start (`ProcDate>dateStart-INTERVAL 3 YEAR`, no upper bound; the fix round, section 9) |
| `Reminders` (2) | two visit days in the two years before today, the period included | two visit days in the 24 months before the period; a birthdate entered |
| `MedReconcile` (1, 2, MS2) | met when the reconciliations of the last year were as many as the transitions | the transitions in the period, each reconciliation counting for one (D08, `MatchReconciliations`) |
| `Lab` (1, 2) | every `ehrlab` order of the patient (the date range was not applied), met by any result; the older lab orders never listed | the orders observed in the period, radiology orders and orders with free-text results only left out (D11); and the older lab orders (`medicalorder` of type Laboratory, `labpanel`, `labresult`) dated in the period, by the same rule as Measure Calc's `medicalorder` branch (an order whose results are all neither positive/negative nor numeric left out; an order with no result row kept, met when it has a panel; `IsLabResultPosNegOrNumeric(LabResult)`, the C# twin of `GetWhereLabResultPosNegOrNumeric`; the fix round, section 9); N/A with none left |
| `SecureMessaging` (2) | a message from the patient of any date | dated in the period (D09) |
| `SecureMessaging` (MS2) | web mail sent at any date | sent in the period's calendar years, as Measure Calc |
| `Education` (MS2) | any date | the calendar year of a visit in the period (D10 as above); N/A with no visit |

The window's other date checks (CPOE orders, prescriptions, the summaries of care, view/download/transmit, notes, imaging) take the period
in place of "the year before now"; the yes/no attestations still take the current calendar year. Where a measure checks no visit (smoking,
vital signs), a patient with no visit in the period takes the age on the period's last day, so the window still says what to enter.

**The tests** (`MeasureWindowTests.cs`): for each case, the window's Met and Measure Calc's (N/A when the measure's audit table for the EP and
the period has no row of the patient, met when every row is met) must both be the expected value. The window reads the patient from the
database, as `FormEHR` does. The cases are the fixture's existing patients over 2014 and the 2015 group:
`EhrWindow_AgesOnTheLastVisit_AsMeasureCalc` (`Smoke.Age12` N/A, was not met; `Vs.Infant` N/A in Stage 1 `VitalSigns` and met in the
others, `Vs.Child2` met in those (2 at the visit, no blood pressure asked), both were not met), `EhrWindow_BusinessDayDeadlines_AsMeasureCalc` (`ClinSum.SaturdayWednesday` met
in Stage 1, `Win.SaturdayMonday` met in Stage 2, `Access.NextTuesday` not met: each the other way before),
`EhrWindow_Reminders_AsMeasureCalc` (`Rem1.Child3`, `Rem1.Age5` met, were N/A; `Rem1.Turns65` N/A, was not met; since the fix round
`Rem1.NoVisit` and `Rem1.VisitThreeYears` N/A, were met, and `Rem1.VisitInThreeYears2015` met in 2015),
`EhrWindow_TransitionsLabsMessagesEducation_AsMeasureCalc` (`Win.ReconcileBefore` not met, was met; `Lab.Text` and the radiology orders
N/A; since the fix round the older lab orders of both stages: `Lab.OldPanel`, `Lab.OldNegative`, `Lab.OldCoded`, `Lab.OldNumeric` met,
`Lab.OldNoPanel` not met, all were N/A, and `Lab.OldText` N/A; `Msg.Before` not met in Stage 2; `Edu.Before` and `Edu.CrossBefore` not met
in Modified Stage 2). The old window cannot take a period, so these tests do not compile against main's engine; the "before" values are
read from its code. Not compared, because the window has no EP: `Rem2.VisitsWithOther` (visits with another provider), the referral's
provider, an `ehrlab` order's ordering provider and a `medicalorder`'s provider.

### 3. The edge cases of D02 and D08 (as the engine counts them, both measures and the window)

- **D02, one summary meeting two visits.** The program's clinical summary event carries no link to a visit, so each visit (patient and
  day) is joined with the summaries on or after its own day: one summary can meet two visits when it is within each one's deadline (seen
  Monday and Tuesday, one summary on Tuesday: both met in Stage 2; Stage 1's three business days likewise). A summary before a visit never
  counts for it (`ClinSum.TwoVisits`: the summary of 3 March does not meet the visit of 2 June).
- **D08, two reconciliations on one day.** Each counts for one transition: two transitions dated on or before that day are both reconciled;
  one reconciliation counts for one transition only, even when two transitions share its day. Two transitions on one day are ordered by
  their `RefAttachNum`.
- **D08, the matching.** The reconciliations of the period are taken in date order; each takes the latest transition not yet reconciled
  dated on or before its day (`MatchReconciliations`). The number reconciled is the most any pairing could give (every transition a
  reconciliation could take is also open to the later ones), so the greedy order decides only which transition a row names: the nearest
  one before the reconciliation. A reconciliation dated before every transition of the period counts for none (`Win.ReconcileBefore`); a
  transition of the period's last days reconciled after the period's end is not reconciled; a transition dated before the period is in no
  denominator, and a reconciliation in the period cannot count for it. Dates are compared, not times.

### 4. The golden numbers that moved

`Fixtures/MeasureSpecGolden.txt` recorded again (its comment says so). Two of the 56 lines moved; no threshold or exclusion count moved:

| Line | Before | After | Why |
|---|---|---|---|
| `SelectAll Lab`, `SelectAllMu2 Lab` | 3/7 | 6/10 | D11's cases: four older lab orders of new patients with no visit; three (`Lab.OldNegative`, `Lab.OldCoded`, `Lab.OldNumeric`) are in and met, the free-text one (`Lab.OldText`) is left out (main's engine gives 7/11) |

The other new patients are in no 2014 line: `MedRec.Deleted` (no visit) is left out by D08 (main's engine gives `MedReconcile` 4/6 in each
stage); the 2015 group (`Win.SaturdayMonday`, `Win.ReconcileBefore`, `Edu.CrossBefore`, `Edu.CrossAfter`, `Rem1.Turns65`, seen only on 7
and 2 March 2015) has no row dated in 2014's visits, and `Rem1.Turns65` is in no 2014 reminders denominator (63 on 1 January 2014).

### 5. Tests

`MeasureSpecTests` (both files), 46 tests: EHR-4c's 37 unchanged, four Measure Calc tests (section 1) and five window tests (section 2);
the weekday test checks the 2015 days. The fixture's header comment (its lines 13-18) now says the engine takes each age on a day of the
period, not today. The fixture gained 10 patients (`MakeEhr4dRows`): four with older lab orders and one deleted patient, none with a
visit; five seen only in 2015. **Each Measure Calc test fails on main's engine**: a run with `main`'s `EhrMeasures.cs` and the window file
set aside (`ehr4d-verify-mainengine.txt`) failed exactly the four tests and the golden test, with main's numbers given above.

### 6. Found, not fixed (for the lead)

- **The Stage 1 electronic copy in the window** (`GetMu`, `ElectronicCopy`) drops its weekend days (`deadlineDateCopy.AddDays(2)` is not
  kept), but the Stage 1 window never lists the measure (`GetMUList` leaves the deprecated type out), so the code is unreachable; left as it
  was. Measure Calc does not calculate it either (its SQL twin gives a Saturday request the Tuesday).
- **Smoking status in the window** is met by any non-empty `SmokingSnoMed`; Measure Calc counts only its listed codes.
- **Modified Stage 2 secure messaging and view/download/transmit** in Measure Calc take the period's calendar years (`DATE_FORMAT(...,'%Y-01-01')`
  to `'%Y-12-31'`), which widens across a year boundary as D10 did; not in this package's list.
- **Summary of care** (`RefTo` transitions) has no patient status check either, the same case as D08's deleted patients.
- **Release notes**: the EHR window's rows now follow Measure Calc; `docs/release-notes/next.md` was not edited (not in this package's
  list); a bullet under EHR-4c's may be wanted.

### 7. Build and test record

Full lane build of `OpenDental.Local.slnf` (Debug|x86) at `c9ff2ef95`: 0 errors; the warnings are the existing ones, none in a changed
file. `run-tests.ps1 -Mode Targeted` (result files in `.git/od-tools/test-results/` of the main checkout):

| Run | EhrTests | NoHqTests | MiddleTierMockTests |
|---|---|---|---|
| `ehr4d-run1.txt` (engine and tests, the golden file not yet recorded; `-Include EhrTests,NoHqTests`) | 261: 258 passed, 3 failed: the golden test (its message gave the two Lab lines recorded), a window case that passed the fixture's in-memory patient (null `SmokingSnoMed`; the test now reads the patient from the database, as `FormEHR` does), and a case for the Stage 1 electronic copy, which the window never lists (removed; section 6) | not built yet in this worktree | not run |
| `ehr4d-run2.txt` (the same, fixed; the golden file recorded) | 260 of 260 passed | not built yet | not run |
| `ehr4d-verify-mainengine.txt` (`main`'s `EhrMeasures.cs`, the window file set aside; not committed) | 255: 250 passed, 5 failed: the four Measure Calc tests of section 1 and the golden test | not built yet | not run |
| `ehr4d-final.txt` (after the full build; `-Include EhrTests,NoHqTests,MiddleTierMockTests`) | 260 of 260 passed (MeasureSpecTests 46) | 57 of 57 passed | 125 of 125 passed (its Middle Tier rules accept the overloads and the private helpers) |

No `ehr` scratch database was left on the server after the runs. `InitSqlTests` and `ForkMigrationTests` were not run (no schema change).

### 8. For the lead

- **Choices made here, for review**: D10's reading of a period across a year boundary (each visit's calendar year); D08 leaves out only
  deleted patients; the window counts visits with any provider (it has no EP) and keeps the year before today as its period.
- **Project baseline**: `tests/EhrTests` gains one `Compile` item by its default glob (`MeasureWindowTests.cs`); `tools/project-baseline` is
  re-recorded at the next gate.
- **Scratch databases**: the runs build EhrTests' existing scratch databases (`ehr1_`, `ehr4a_`, `ehr4b_`; the measure fixture keeps its
  `ehr4b_` prefix), each dropped by its class; EHR-4d adds no database of its own, so none is named `ehr4d_`.

### 9. Fix round (`ehr/ehr4d-3`, the review of `ehr/ehr4d-1`)

Two review findings on item 3 (the EHR window agrees with Measure Calc), both fixed; no schema change, no golden number moved.

- **Stage 1 reminders without a visit.** Measure Calc's Stage 1 denominator (`GetTable`, `Reminders`) takes only patients with a completed
  visit, broken appointments left out, with any provider, after the day three years before the period's start (`ProcDate>dateStart-INTERVAL
  3 YEAR`, no upper bound). `GetMu` asked no visit, so a patient of 65 or more with a reminder and no visit was met (or not met without a
  reminder) in the window and N/A in Measure Calc. `GetMu` now gives N/A ("No visit in the three years before the period.") when
  `GetVisitDays(listProcs,dateStart.Date.AddYears(-3).AddDays(1),DateTime.MaxValue)` is empty; the procedures are read once for this and
  the period's visit days. The check uses any provider, as the query does, so the window matches it exactly. Fixture patients (no 2014
  visit, so in no 2014 line): `Rem1.NoVisit` (68, reminded, no visit) and `Rem1.VisitThreeYears` (68, reminded, a visit on 1 January 2011,
  three years before the period's start to the day, so not after it) are N/A in 2014 in both; `Rem1.VisitInThreeYears2015` (64 at the start
  of 2014, 65 at the start of 2015, a visit on 2 January 2012 with the other provider, reminded on 2 March 2015) is N/A in 2014 and met in
  2015 in both. Its visit is with the other provider so that it stays out of Stage 2's 2014 reminders exclusion count (the EP's procedures
  of the 24 months before the period); with the EP that count moved from 7 to 8 in a first run, and the golden file was left as recorded.
- **The older lab orders in the window.** Measure Calc's Stage 1 and Stage 2 `Lab` UNION counts the `medicalorder`/`labpanel` orders (D11
  filters them since EHR-4d), and `FormEHR` still opens them (`FormEhrMedicalOrders`, `FormEhrMedicalOrderLabEdit`), but `FillMuLab` read
  only `ehrlab` rows: the `Lab.Old*` cases were met in Measure Calc and N/A in the window, and section 2 listed them as not compared.
  Option (a) of the review: `FillMuLab` (from `GetMu` and `GetMu2`) also takes the patient's laboratory medical orders dated in the period
  (`MedicalOrders.GetLabsByDate`, the query's `DATE(DateTimeOrder) BETWEEN`), with the query's rule: an order with no `labresult` row is
  kept, met when it has a panel; an order whose results are all neither positive/negative nor numeric is left out.
  `IsLabResultPosNegOrNumeric(LabResult)` is the C# twin of `GetWhereLabResultPosNegOrNumeric`: the first `^` component of the value
  (spaces trimmed, as `TRIM` and the padded `IN` comparison) in `_snomedLabResult`, or the value POSITIVE, NEGATIVE, POS or NEG (any case),
  or the value with `^` removed matching the same number pattern. The window has no EP, so an order of any provider counts (the query asks
  the EP's). `EhrWindow_TransitionsLabsMessagesEducation_AsMeasureCalc` now compares, for Stage 1 and Stage 2, `Lab.OldPanel`,
  `Lab.OldNegative`, `Lab.OldCoded`, `Lab.OldNumeric` (met), `Lab.OldNoPanel` (not met) and `Lab.OldText` (N/A).

Each new case fails on `ehr/ehr4d-1`'s engine by its code: the old `GetMu` gave the two reminded patients without a visit met, and the old
`FillMuLab` gave every older order N/A.

Runs (`.git/od-tools/test-results/` of the main checkout): `ehr4d-3-a.txt` (`-Include EhrTests,NoHqTests,MiddleTierMockTests`, before the
full build, so the other two were not built yet): EhrTests 259 of 260, the golden test failed on `SelectAllMu2 Reminders` exclusions 7 to 8
(`Rem1.VisitInThreeYears2015`'s visit with the EP; moved to the other provider); `ehr4d-3-b.txt` (EhrTests): 260 of 260. Full lane build of
`OpenDental.Local.slnf` (Debug|x86) at `4a141d3db`: 0 errors. `ehr4d-3-final.txt` (`-Include EhrTests,NoHqTests,MiddleTierMockTests`):
EhrTests 260 of 260, NoHqTests 57 of 57, MiddleTierMockTests 125 of 125. `InitSqlTests` and `ForkMigrationTests` not run (no schema change).

## The dates of lab orders (2026-12-26)

**Lab images in the EHR window.** `EhrLabs.GetAllForPatInDateRange` took two dates and did not use them (a TODO of Open Dental), so the
window's Stage 2 `LabImages` counted every lab order of the patient, whatever its date. The date that counts is
`ehrlab.ObservationDateTimeStart` (HL7 OBR-7, the start of the observation):

- Measure Calc's own query of `LabImages` selects the orders by it, and shows it in the audit table as the order's date;
- so do its queries of the neighbours, `Lab`, `CPOE_LabOrdersOnly` and `CPOE_RadiologyOrdersOnly`, and the window's code for those three;
- the sheet (`Stage2_EPMenu_3_ImagingResults`) asks for the tests ordered in the period; the row's other dates are the end of the
  observation, the result's and the requested timing, and nothing in the measures reads them as the order's.

The window now asks for the orders from the period's first day to its last, as Measure Calc does.

**The last day of the period.** The column is text: `20151231`, or with a time `20151231103000-0600`, as laboratories send it. Measure Calc and the
window's `Lab` compared the whole text, so an order of the period's last day with a time came after the period and was not counted. All of
them compare the first eight characters now, the day.

Tests, in `MeasureWindowTests`: `EhrWindow_LabImages_CountsTheOrdersObservedInThePeriod_AsMeasureCalc` and
`LabMeasures_AnOrderOfTheLastDayWithATime_IsInThePeriod`; each fails without the change. The fixture gained three patients with orders of 31
December 2015 and 1 January 2016, in no 2014 line, so no golden number moved for them.

**The exclusion counts.** `GetExclusionCountMu2` (Stage 2 and Modified Stage 2) counted the lab orders of `CPOE_LabOrdersOnly`, `Lab` and
`CPOE_RadiologyOrdersOnly` with the text date compared with a date of another form (`2015-12-31`) and the order's provider, most often an NPI,
compared with the provider's number: always 0. The sheets exclude an EP who writes fewer than 100 laboratory (radiology) orders in the period, so
0 looked like a right to the exclusion. `CountLabOrdersInPeriod` counts them now with the provider, the days and the LOINC code read as the two
CPOE measures read them. Five golden numbers moved, all from 0: the laboratory orders to 6 (three lines), the radiology orders to 4 (two lines). Test:
`LabAndRadiologyOrders_TheExclusionCount_CountsTheOrdersOfTheMeasure`.
