# Testing

Open PMS - Dental is tested far more than the code it started from. At the fork point (Open Dental 24.3.63) Open Dental's public source
had about 2,000 test methods, nearly all in `UnitTests`. Today there are 139 more test projects under `tests/`, plus `NoHqTests`: about 639,000 lines, and about 23,500 test methods together with Open Dental's own `UnitTests`, which are kept
and run with them.

On January 1, 2027, every suite was run on version 1.1, those that its last changes touch once more: 139 suites, 25,921 tests passed, none failed, 421 skipped.

Counts of test methods are `[TestMethod]`/`[DataTestMethod]` attributes in the repository at version 1.1; data-driven tests run more cases than that.

## What the tests cover

| Area | Test projects | About |
|---|---|---|
| Open Dental's own unit tests | `UnitTests` (with `UnitTestsCore`) | 1,700 test methods, kept from the fork point |
| The modules, with the features re-implemented from Open Dental 24.4 to 26.1 | `B*Tests` (appointments, claims, payments, perio, treatment plans, ...), `M2*Tests` (estimates, insurance plans, eClaims, sheets, ...), `M201Tests`, `M202Tests` | 4,500 |
| The program through the OpenPMS API: what each window asks, shows and saves, lost answers, a colleague's change | `OpenPmsApiTests`, against a stand-in for the server | 5,700 |
| The chosen Open Dental 26.2 changes | `P262*Tests` (appointments, billing, claims, Glidewell lab cases, program links, perio, reports, tools, schema) | 420 |
| EHR, rebuilt in place of Open Dental's closed `EHR.dll` | `EhrTests` | 360 |
| Imaging and capture | `ImagingCaptureTests`, `ImagingDeviceManagerTests`, `ImagingTests`, `Helper32Tests`, `DicomReaderTests`, `CLAIMDCMTests`, `M2IMGTests` | 2,400 |
| Vendor links (bridges) | `VendorDirectTests`, `VBRIDGE*`, `VDXC2`, `VEDS`, `VGP`, `VPEARL*` | 1,300 |
| The tooth chart | `ToothChartImageTests` (pictures compared with approved ones), `ToothChartHostTests` | 330 |
| Independence from Open Dental Software, Inc. | `NoHqTests`: nothing calls Open Dental's servers, no registration keys, the brand texts | 150 |
| Security | `DbConnectionSecurityTests`, `DbGrantsTests`, `CryptoTests`, `SshHostKeyTests`, `PrintGuardTests` | 440 |
| The database | `ForkMigrationTests`, `InitSqlTests`, `P262SchemaTests`, `MaintenanceTests`, `InventoryTests` | 500 |
| The program against the OpenPMS API, which it needs at a practice | `ApiTrialTests`: each action run twice from the same start and the two databases compared ([how it works](../../tests/ApiTrialTests/README.md)); without the API's trial service, the program against itself. `ApiTrialReadsTests`, `ApiTrialReportsTests`, `ApiTrialReportListsTests`: what the windows and reports read, both ways compared | 240 |
| What the program still asks the database with reading through the OpenPMS API on | [`tools/NoDatabaseWatch`](../../tools/NoDatabaseWatch/README.md): no suite of its own, it watches any suite and lists each question with its window | - |
| The look and the layout | `UiRefreshTests` (every window on the layout grid, fonts and colours from the theme, calendars), `WindowChecksTests` (the program started and its windows checked) | 770 |
| Build, libraries and release | `ReleaseFlowTests`, `ProjectFileTests`, `LibraryUpdateTests`, `LibraryBindingTests`, `NativeFirstTests`, `AttributionTests` | 800 |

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
  practice. `OPMS_WINDOW_CHECKS_DIRECT=1` checks the windows on the scratch database in a build that works through the OpenPMS API only.
- **What needs a connected, unlocked screen**, and the galleries and guide pictures of a release: `tools/Make-ReleasePictures.ps1`, one step after the other (`-List` shows them, `-Only` repeats some).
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
  repeated alone before it counts. What red tests turned out to be, and how a complete run is done: [red-tests.md](red-tests.md).

- **One suite in several processes.** The tests of `OpenPmsApiTests` change statics, show windows and use a scratch database, so inside a process they take
  turns. `tools/Invoke-TestSuite.ps1`, which `run-tests.ps1` uses for a project with a `TestParts.txt`, runs it in four processes at the same time and adds
  their counts up. The file names the classes of the first three; every class that it does not name runs in the last, so a new class needs nothing. When
  the last one takes much longer than the others, give its slow classes a line.
- **One database for many classes.** Making a scratch database takes half a minute, most of it the upgrade. A suite that sets `ScratchDb.IsKept`
  (`tests/GroupNoteTests/ScratchDb.cs`; `OpenPmsApiTests` does) makes it once in each process: `Create` gives a class the database of the class before,
  with every table that is not as at the start made anew. A connection of a test's own takes the database's name from `ScratchDb.GetDatabase`.

Run them with `tools/run-tests.ps1` (MariaDB 10.11 on `127.0.0.1:3306`, user `root`, blank password):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Targeted -Include ImagingCaptureTests -Platform x64
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Full -Platform x64
```

`Targeted` runs `NoHqTests` plus the named projects, `Core` runs everything but the slow migration and adoption projects, and `Full`
runs everything.

**Who still asks the database.** `DatabaseWaysTests` (`OpenPmsApiTests`, one to three minutes and 1.1 GB of memory, a Debug build only) reads the compiled program from its start, with every switch set to
"through the OpenPMS API", and compares who can still reach the database with `tests/OpenPmsApiTests/DatabaseWays.tsv`: a class, and the method it calls. The list only gets shorter: a new call fails, and
one that is gone has to leave it. After a change on purpose, write it anew with `OPMS_WRITE_DATABASE_WAYS=1` and look at the difference. Each switch has one value there: claims go out through the
program's own connections, the server serves everything, and nothing of a patient is hidden from the user. What it does not see (reflection, plug-ins, type arguments and a few more) stands at the top of
the test.

## The start, slow answers, and the settings of a practice

A program can pass every suite and every comparison and still have faults that show only when it is started as staff start it, since the tests go another way. So before a release, and after a change of the start, a module or the connection:

| What a test did | What it hid | What to do |
|---|---|---|
| It handed the program a ready connection (`ApiConnection.TransportOverride`) | Everything that comes before the first question: the settings file, the certificate, the office CA. The program never read them, and every test was green | Let one test go the whole way, from a settings file with an address: `ComputerCertificateTests` does (`OpenPmsApiTests`). What `TransportOverride` proves is only what comes after the connection. The complete run hands one over too, so it says nothing about the start |
| It had a database that could be asked, or a guard that answered for it | A question that is still sent to a database. On a computer without one the driver looks for a server on that computer, `DataConnection` takes it for a lost connection and tries for a minute, and then a `MySqlException` ends what was going on | Run the program with no database and without the tests' guard. Since 1.0.1 such a question is refused at once with `NoDatabaseException`, and the log names who asked (`WithoutDatabase`, installed by `ProgramEntry`; a test installs it itself, as `WithoutDatabaseTests` does). `Run-ApiTrial.ps1 -WithoutDatabase` finds who asks; it doesn't show what staff see then |
| The answers came in a few milliseconds | What happens while "Loading..." stands there: it comes only after 150 ms (`ScreenLoadNotice.DelayDefault`), and draws a module that has never had a patient. A click that asks the same again when it takes longer | Slow every answer: `FakeApiServer.AnswerDelayMs`, once with 400 and once with 2000. Or hold one back and let it go when you want (`HoldReads` of the modules' tests), which is quicker and the same each time. Look at **the first opening after each start**, for each module by itself: later ones find everything drawn already. Count the questions of one press with quick and with slow answers; they must be the same number (`ApiClickMemoryTests` has one) |
| It had the settings of the made-up practice | Whatever only another setting draws. A practice with a chart view ended the program where one without did not | Once each: with a chart view and without; clinics off and on; a program link with a button on the toolbars; EHR, and the ortho chart shown in the Chart. In a test, a row in the scratch database is enough |
| It raised the event (`Click("gridFamily",row)`, or a handler by reflection) | What Windows does with the mouse: which control gets the second press of a double click when something lies over the list by then, what a pressed button does after its window is covered | Send the message to the control: `PostMessage` with `WM_LBUTTONDOWN`, as `PressMouse` in `FamilyModuleTests` and the keys in `AccessKeyTests` do. A raised event is right for what the handler does, and says nothing about whether it is reached |
| It was built like the test, not like the program | `OpenPmsDentalBusiness` is built with overflow checks (`CheckForOverflowUnderflow`). A copy of a line of it in a small program of one's own ran well, and failed in the program | Call the program's own assembly from the test, or give the small program the same setting |

**Last, the finished setup on a real computer.** One computer of a domain that has never had the program, with the setup file as it will be published: install it, start it, sign in without being asked, open each module with a patient, close it, and start it once more.
Then look into [the two places where the program writes things down](../admin/when-a-computer-does-not-connect.md#where-the-program-writes-things-down). Nothing here replaces it: the certificate store, the domain and a mouse are only there.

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

`python -I tools/check_doc_links.py` checks every link of the Markdown files and of the project site (`site/index.html`, `site/web-app.html`): a relative link
must name a file of the repository and a `#fragment` a heading of the file it points to. The Docs workflow (`.github/workflows/docs.yml`)
runs it on every push to `main` and every pull request. `--external` also fetches the web addresses (slow; not part of the routine check).

## Text encoding

`python -I tools/check_utf8.py --check` checks that every tracked text file is UTF-8 ([specs/utf8-everywhere.md](../specs/utf8-everywhere.md)):
a file that does not decode as strict UTF-8, a UTF-16 file, a `.resx` file reference read in another encoding than `utf-8`, and a
PowerShell script with non-ASCII text but no UTF-8 byte order mark fail it, unless the script's allow-list names the file with its reason.
Without `--check` it reports every such byte with its line and whether it sits in a C# string, a comment or elsewhere; `--convert PATH...`
rewrites files from Windows-1252 or UTF-16 as UTF-8, keeping the line ends and the byte order mark. The Docs workflow runs the check on
every push to `main` and every pull request. Save new files as UTF-8.
