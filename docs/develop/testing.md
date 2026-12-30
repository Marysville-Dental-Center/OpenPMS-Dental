# Testing

Open PMS - Dental is tested far more than the code it started from. At the fork point (Open Dental 24.3.63) Open Dental's public source
had about 2,000 test methods, nearly all in `UnitTests`. Today there are 136 more test projects under `tests/`,
plus `NoHqTests`, about 339,000 lines and about 13,700 test methods in all (counted on 2026-12-20, the projects on 2026-12-25). Open Dental's own `UnitTests` are kept and run with them.

Counts are `[TestMethod]`/`[DataTestMethod]` attributes in the repository on 2026-11-24; data-driven tests run more cases than that.

## What the tests cover

| Area | Test projects | About |
|---|---|---|
| Open Dental's own unit tests | `UnitTests` (with `UnitTestsCore`) | 1,700 test methods, kept from the fork point |
| Features re-implemented from Open Dental 24.4 to 26.1 | `B*Tests` (appointments, claims, payments, perio, treatment plans, ...), `M2*Tests` (estimates, insurance plans, eClaims, sheets, ...), `M201Tests`, `M202Tests` | 2,200 |
| The chosen Open Dental 26.2 changes | `P262*Tests` (appointments, billing, claims, Glidewell lab cases, program links, perio, reports, tools, schema) | 430 |
| EHR, rebuilt in place of Open Dental's closed `EHR.dll` | `EhrTests` | 330 |
| Imaging and capture | `ImagingCaptureTests`, `ImagingDeviceManagerTests`, `ImagingTests`, `Helper32Tests`, `DicomReaderTests`, `CLAIMDCMTests`, `M2IMGTests` | 1,900 |
| Vendor links (bridges) | `VendorDirectTests`, `VBRIDGE*`, `VDXC2`, `VEDS`, `VGP`, `VPEARL*` | 1,350 |
| The tooth chart | `ToothChartImageTests` (pictures compared with approved ones), `ToothChartHostTests` | 300 |
| Independence from Open Dental Software, Inc. | `NoHqTests`: nothing calls Open Dental's servers, no registration keys, the brand texts | 140 |
| Security | `DbConnectionSecurityTests`, `DbGrantsTests`, `CryptoTests`, `SshHostKeyTests`, `PrintGuardTests` | 380 |
| The database | `ForkMigrationTests`, `InitSqlTests`, `P262SchemaTests`, `MaintenanceTests`, `InventoryTests` | 300 |
| The program against the OpenPMS API | `ApiTrialTests`: each action run twice from the same start and the two databases compared ([how it works](../../tests/ApiTrialTests/README.md)); without the API's trial service, the program against itself. `ApiTrialReadsTests`, `ApiTrialReportsTests`, `ApiTrialReportListsTests`: what the windows and reports read, both ways compared | 260 |
| What the program still asks the database with reading through the OpenPMS API on | [`tools/NoDatabaseWatch`](../../tools/NoDatabaseWatch/README.md): no suite of its own, it watches any suite and lists each question with its window | - |
| The look and the layout | `UiRefreshTests` (every window on the layout grid, fonts and colours from the theme, calendars), `WindowChecksTests` (the program started and its windows checked) | 500 |
| Build, libraries and release | `ReleaseFlowTests`, `ProjectFileTests`, `LibraryUpdateTests`, `LibraryBindingTests`, `NativeFirstTests`, `AttributionTests` | 700 |

## How they run

- **Synthetic data only.** Tests that need a database build a scratch database on the local MariaDB (`127.0.0.1:3306`) from the
  committed init file and the migrations, fill it with fictional data, and drop it at the end. No test reads office data, and none
  connects to another server.
- **The way with a database, whatever the release does.** Every test project begins with the areas of the program as they were before they moved to the OpenPMS API (`tests/Shared/TestAreas.cs`). A test of the way through the API switches it
  on itself, `ApiRouting.FuncIsRoutedOverride` for saves and `FuncIsReadRoutedOverride` for reads, and takes it back at its end.
- **No vendor or Open Dental servers.** `NoHqTests` runs in every mode and fails if any code path would call Open Dental Software's
  servers.
- **As on a screen at 100%, on every computer.** `run-tests.ps1` starts the tests with `__COMPAT_LAYER=DPIUNAWARE`, so that Windows gives them
  96 dots per inch whatever the screen's scale is; the tests of 125%, 150% and more make their scale themselves. A test started another way
  (Visual Studio, `vstest.console`) on a scaled screen can fail where it measures a text or compares a picture: set the variable first.
- **Once for each release as the screen is.** The Full run before a release is repeated with `-ScreenDpi` on a computer whose screen is scaled
  (125% or 150%). It finds what the program itself does wrong there, as rows of reports that were too high. Look at each red test: either the
  program is wrong, or the test measures or compares with a picture of 100%.
- **Pictures compared, not just code.** The tooth chart and the windows are drawn and compared with pictures the owner approved
  (`tests/WindowChecksTests/UiApproved/`).
- **Claim files, byte for byte.** What the program's own claim connections make of a made-up practice's claims stands in
  `tests/M2CLAIMFORMTests/ClaimFiles` ([port note](../port-notes/CLAIM-GOLDEN.md)).
- **The program itself, started on a synthetic database.** `WindowChecksTests` starts the program (opt-in: `OPMS_WINDOW_CHECKS=1` and
  `OPMS_WINDOW_CHECKS_DUMP`, the synthetic dump) and checks windows and modules as a person sees them; `OPMS_WINDOW_CHECKS_GROUPS` picks
  groups, e.g. `FB4` (Account through every way a module moves, each module on the right side, the Delete key in a group note and in Tx Plan;
  [port note FB-4](../port-notes/FB-4.md)), `FB5` (the tooth chart dragged to the module's corner, a group note's menus and the Group Note
  window, the error window's message; [port note FB-4](../port-notes/FB-4.md#fb-4e-the-staffs-follow-up-after-05)), `RPTPERIOD` (reports opened from Reports > Standard start with its period;
  [port note RPT-PERIOD](../port-notes/RPT-PERIOD.md)).
  `SampleDumpTool` (`UiRefreshTests`, opt-in `OPMS_SAMPLE_DUMP=<file>`) writes that dump on any machine from the screenshots' fictional
  practice.
- **Measurements are opt-in, too.** `PerfTests` starts the program on a synthetic database of its own (5,000 patients, three years of
  appointments, generated X-rays) through a relay that counts every round trip to the database: `OPMS_PERF=1` and `OPMS_PERF_OUT`, a folder
  for its tables. `CountRoundTrips` gives the queries, round trips, bytes and image files of each click, the same on a busy computer;
  `MeasureLatency` adds a network's latency; `MeasureOpenConnections` counts the connections one workstation holds; `MeasureTimes` and `CompareRuntimes` need a quiet computer, and a Release build named by
  `OPMS_PERF_PROGRAM` for figures of what staff run. `ApiLatencyTests` (`OpenPmsApiTests`, the same two variables) measures what a sign-in, a read
  and a save through the OpenPMS API cost, with a network's latency added, against the tests' stand-in API ([speed.md](../specs/speed.md), section 6);
  `ReadBudgetTests` compares each screen that reads through the API with its budget and with the direct read ([READS-G](../port-notes/READS-G.md)); its count of calls runs always.
- **Every change is checked in full before it merges.** Each change is a small package: its own tests, an independent review, and then
  a full build and run of the 19 main suites on `main` before it is pushed. Work split into parallel tracks is checked differently:
  each track runs its build and the suites its change affects, and one `Full` run covers `main` once all the tracks have landed.
- **Several runs at once.** Up to three test runs share the local MariaDB while memory, processor and disk have room, never two of the same test
  project. A run of `tools/run-tests.ps1` runs three projects at once itself, so it has the database to itself. A test that fails beside others is
  repeated alone before it counts.

- **One suite in several processes.** The tests of `OpenPmsApiTests` change statics, show windows and use a scratch database, so inside a process they take
  turns. `tools/Invoke-TestSuite.ps1`, which `run-tests.ps1` uses for a project with a `TestParts.txt`, runs it in four processes at the same time and adds
  their counts up. The file names the classes of the first three; every class that it does not name runs in the last, so a new class needs nothing. When
  the last one takes much longer than the others, give its slow classes a line.
- **One database for many classes.** Making a scratch database takes half a minute, most of it the upgrade. A suite that sets `ScratchDb.IsKept`
  (`tests/GroupNoteTests/ScratchDb.cs`; `OpenPmsApiTests` does) makes it once in each process: `Create` gives a class the database of the class before,
  with every table that is not as at the start made anew. A connection of a test's own takes the database's name from `ScratchDb.GetDatabase`.

Run them with `tools/run-tests.ps1` (MariaDB 10.11 on `127.0.0.1:3306`, user `root`, blank password; see the [README](../../README.md)):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Targeted -Include ImagingCaptureTests -Platform x64
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Full -Platform x64
```

`Targeted` runs `NoHqTests` plus the named projects, `Core` runs everything but the slow migration and adoption projects, and `Full`
runs everything.

## The fillers' results

`FillCasesTests` (SheetTests) fills sheets and eForms from a list of cases with the program's own fillers and writes what they put in, one file
for each case, so another implementation of the fillers can be compared with them. It runs only when it is asked to: `OPMS_FILL_CASES` names a
folder with `patients.sql`, `layouts.sql` (fictional patients, sheets and eForms; both are loaded in one session) and `cases.json`, and
`OPMS_FILL_RESULTS` the folder for the results. It uses a scratch database of its own, the culture en-US without what Windows overrides, and
loads the data again after a case that wrote something. `report.tsv` beside the results names the cases that ended with an error and the
tables that a filler wrote to.

`FillClaimCasesTests` (M2CLAIMFORMTests) does the same for claim forms, as the printout fills them, page by page: `OPMS_CLAIM_FILL_CASES` names a folder with
`claims.sql`, `forms.sql` (fictional claims, and claim forms besides the program's own) and `cases.json`, `OPMS_CLAIM_FILL_RESULTS` the folder for the results.

## Documentation links

`python -I tools/check_doc_links.py` checks every link of the Markdown files and of the project site (`site/index.html`): a relative link
must name a file of the repository and a `#fragment` a heading of the file it points to. The Docs workflow (`.github/workflows/docs.yml`)
runs it on every push to `main` and every pull request. `--external` also fetches the web addresses (slow; not part of the routine check).

## Text encoding

`python -I tools/check_utf8.py --check` checks that every tracked text file is UTF-8 ([specs/utf8-everywhere.md](../specs/utf8-everywhere.md)):
a file that does not decode as strict UTF-8, a UTF-16 file, a `.resx` file reference read in another encoding than `utf-8`, and a
PowerShell script with non-ASCII text but no UTF-8 byte order mark fail it, unless the script's allow-list names the file with its reason.
Without `--check` it reports every such byte with its line and whether it sits in a C# string, a comment or elsewhere; `--convert PATH...`
rewrites files from Windows-1252 or UTF-16 as UTF-8, keeping the line ends and the byte order mark. The Docs workflow runs the check on
every push to `main` and every pull request. Save new files as UTF-8.
