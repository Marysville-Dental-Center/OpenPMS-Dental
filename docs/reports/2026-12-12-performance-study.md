# Performance study, 2026-12-12

The program can feel sluggish. This study measures where the time goes: the start-up, the module switches, the common windows, the
database work, the UI thread and what the fork changed. It ranks the improvements by what they would save. It changes no code. Every
number comes from a measurement described below; where something could not be measured, the report says so and why.

## Summary

- **On one computer the database is not the bottleneck.** With the server on the same computer, every module switch takes 2 to 90 ms
  warm (median) on both test databases. The busiest appointment day takes 150 ms. The heaviest action, the Account module of a large
  family, runs 79 to 83 queries in 60 to 70 ms of SQL. Every hot query uses an index (section 6).
- **The time grows with the network.** Each query is at least one round trip. On a practice network the Account module of a large
  family waits 80 round trips, and the Chart module 35. At 2 ms a round trip (Wi-Fi) that adds 160 and 70 ms. At 10 ms (a remote office
  over a VPN) it adds 0.8 and 0.35 s. Three N+1 query patterns from Open Dental cause much of that count (opportunity 3).
- **The fork's own costs are at start-up and in the OpenPMS API calls.** The CRM module is built at start-up even when it is hidden (0.7 s
  of a 3.8 to 4.6 s start-up). The release identity hash, the job discovery and the migration step discovery cost about 0.4 s more. Routed
  areas call the API synchronously on the UI thread: the Account module asks the API for aging on every refresh. When the API stops
  answering after sign-in, each such call waits for its full time-out (10 s to connect, 30 s for an answer), because the fail-fast covers
  only the session's opening (opportunity 1).
- **The fork's UI layer costs little.** The themed painting (`UiControlPaint`) is about 5% of the measured paint time; the theme's
  fonts and pens are cached, and the rounded fills make one brush and one path per paint. `GridColumnFit` runs only in tests.

The ten opportunities, ranked, are in [section 8](#8-opportunities-ranked). The measurements after the fixes the owner chose are in [section 11](#11-after-the-fixes-perf-fix).

## 1. The test computer and the method

- **Computer:** the project's build PC: Intel Core i7-10700T (8 cores, 2.0 GHz base, a 35 W part), 32 GB RAM, Windows 11 Pro. Other
  sessions built and tested on it at the same time; every database run held the machine-wide test lock, so no other database work ran
  during a measurement.
- **Database:** MariaDB 10.11.19 on the same computer (loopback, TLS on, as the program connects). All network costs here are loopback
  costs; section 7 projects them onto a practice network.
- **Program:** `main` at `fb8dd410c`, built Debug x64 (the configuration the tests use). A Release build is faster at CPU-bound work, so
  the CPU times here are an upper bound; query counts do not depend on the build.
- **Data:** two synthetic databases made by the project's synthetic-data tool, with the standard configuration of a new database
  (`db/init/new-database.sql`) merged in (definitions, preferences, programs, claim forms, permissions of the administrator group):

  | Database | Size | Patients | Appointments | Procedures | Claims | Pay splits | Adjustments |
  |---|---:|---:|---:|---:|---:|---:|---:|
  | Medium | 35 MB | 1,355 | 5,846 | 16,073 | 3,523 | 6,878 | 1,293 |
  | Large | 268 MB | 9,158 | 50,195 | 135,390 | 33,149 | 59,687 | 13,302 |

  The synthetic procedure code table has 46 codes (a new database has 579; an office with the full code set has thousands), and the
  patients have no imaging documents. Both matter below.
- **Picks:** for each database the harness picks a *typical* patient (the median procedure count), the patient with the most procedures
  (*heavy*), the family with the most completed procedures (*heavy account*), the busiest appointment day (22 appointments in the medium
  database, 97 in the large one) and the claim with the most procedures (7 and 8).

Four tools:

1. **A harness** (kept outside the repository) that loads the business layer against a scratch database as the program's start-up does,
   hosts each module control in an off-screen window, as the window galleries do, and runs each action 4 times: one cold, three warm.
   In *count* mode it turns on the program's `QueryMonitor` and records the query count, the SQL time and the repeated query shapes. In
   *time* mode the monitor is off and only the wall time counts. The paint time is the module drawn into a bitmap, control by control
   (`DrawToBitmap`). This is slower than a real paint but in the same proportion for every module.
2. **The real program's start-up**, three times per database, timed by its own start-up log (`Verbose.txt`) and the server's slow log at
   `long_query_time=0` (every statement), restored afterwards.
3. **Sampled stack traces** (`dotnet-trace`, sampled thread time) of the harness passes and of one real start-up: where the UI thread
   spends its time.
4. **`EXPLAIN`** of the 15 statements with the most server time in the module and window passes on the large database.

Medians of the warm runs are reported; the spread between warm runs was under 20% except where noted.

## 2. Start-up to a usable main window

From the process start: the window title appears after **1.7 to 2.0 s**. The start-up ends (`FormOpenDentalShown end`, the
Appointments module shown and signed in) after **3.8 to 4.2 s** on the medium database and 3.8 to 4.6 s on the large one. The start-up runs
158 statements in 63 to 78 ms of server time. The first run on the large database took 570 ms, 510 of them in one statement (below).

| Step (start-up log, 3 runs on each database) | ms | What the trace shows inside |
|---|---:|---|
| `FormOpenDental` constructor | 1,320 to 1,570 | the CRM module's WPF control, 705 ms (`InitializeCrm`, `CtrlCrm.InitializeComponent`); the Chart module, 310 ms, of which 170 to 215 ms is the tooth chart reading its tooth models (`ToothGraphic.ImportObj`); the Account module, 95 ms |
| Load: `LayoutMenu` | 270 to 320 | `MenuStripOD.LayoutItems` measuring every dropdown's width (`GetDropdownWidth`, 290 ms) and laying the menu out again for each item whose `Available` changes |
| Connect, plug-ins | 200 to 230 | |
| Version checks and migrations (`PrefsStartup`) | 330 to 380 (880 on the first, cold run on the large database) | the release identity: SHA-256 of the program's files (`ForkReleases.ComputeBuildId`), 190 ms; the fork version guard, 120 ms; the migration step discovery by reflection, about 100 ms (harness); the check for disabled indexes on `information_schema.STATISTICS`, 18 ms warm, **510 ms cold** on the large database |
| Caches (`RefreshLocalData`) | 310 to 360 | 119 queries, 90 to 110 ms of it SQL (section 5) |
| Imaging control, sign-in, A to Z folder | 250 to 280 | |
| First module (Appointments), threads | 510 to 580 | job discovery by reflection on the UI thread (`VendorJobScheduler.DiscoverJobs`), 115 ms; the appointment view |

The fork's own share of the start-up: the CRM control (0.7 s), the release identity hash (0.19 s), the job discovery (0.12 s) and the
migration step discovery (about 0.1 s), about **1.1 s of the 3.8 to 4.2 s**. When nothing is pending, the migration check itself is 4 queries
in about 4 ms. Open Dental's own share: the menu layout (0.3 s), the tooth models (0.2 s) and the module constructors.

## 3. Module switches

Selecting a patient in a module, as a module switch does. Wall time without the query monitor; queries and SQL time from the count
runs. Paint is the bitmap paint described in section 1.

| Module, patient | Medium: cold / warm ms | Large: cold / warm ms | Paint ms | Queries (warm) | SQL ms (warm) |
|---|---:|---:|---:|---:|---:|
| Appointments, typical | 101 / 38 | 121 / 45 | 54 | 11 | 14 to 20 |
| Appointments, busiest day | 104 / 50 (22 appts) | 150 / 133 (97 appts) | 53 / 54 | 18 | 24 / 36 |
| Family, typical | 146 / 25 | 87 / 17 | 19 to 25 | 15 to 20 | 9 to 14 |
| Family, heavy | 37 / 28 | 54 / 27 | 22 to 31 | 20 to 23 | 13 to 14 |
| Account, typical | 158 / 47 | 156 / 47 | 74 | 35 to 45 | 38 to 42 |
| Account, heavy | 104 / 71 | 96 / 87 | 69 to 81 | 79 to 83 | 64 to 66 |
| Account, heavy account | 63 / 63 | 85 / 84 | 72 to 78 | 67 to 78 | 60 to 61 |
| Treatment Plan, typical | 37 / 19 | 31 / 13 | 27 to 31 | 13 to 19 | 8 to 15 |
| Treatment Plan, heavy | 122 / 49 | 124 / 40 | 34 | 31 to 36 | 22 to 25 |
| Chart, typical | 166 / 43 | 160 / 37 | 57 to 61 | 31 to 33 | 14 to 16 |
| Chart, heavy | 62 / 54 | 51 / 48 | 58 to 63 | 34 to 37 | 22 to 23 |
| Imaging (no documents) | 81 / 27 | 71 / 25 | 34 to 36 | 12 | 4 |
| Manage | 14 / 2 | 14 / 2 | 44 to 53 | 1 | 0 |

The first use of each module costs more (module construction is part of the start-up, section 2): in the harness, Appointments 263 ms,
Account 170 ms, Chart 540 to 570 ms, Imaging 720 to 740 ms (most of it the first WPF use: BAML loading and the WPF media context).
Family, Treatment Plan and Manage take 35 to 52 ms.

Timers and resizing:

- **`ControlAppt.TickRefresh`** (every minute while the Appointments module shows): 3 queries, 22 ms on the 22-appointment day, **53 to
  60 ms on the 97-appointment day**, almost all of it redrawing the appointment panel on the UI thread.
- **Resizing the main window:** the Appointments module 39 to 47 ms on the 22-appointment day and 91 to 110 ms on the 97-appointment day;
  the Account module 5 to 9 ms; Family under 1 ms (layout only, paint not included).
- **The signal poll** (`timerSignals`, idle): 1 query, under 1 ms, on the UI thread (a WinForms timer); the cache refills a signal causes run there too. 15 idle seconds after start-up ran 16 statements.
- **Patient search:** one query per search, 3 to 34 ms; the search can wait for a pause in typing (`PatientSelectSearchPauseMs`).

## 4. Common windows

Opened and loaded as the program does (constructor, handles, `Load`), then closed. The user is the administrator group of a new database.

| Window | Medium: cold / warm ms | Large: cold / warm ms | Queries | SQL ms | Where the time goes (trace, per opening) |
|---|---:|---:|---:|---:|---|
| Edit Claim (7 and 8 procedures) | 695 / 275 | 676 / 330 | 18 | 18 to 20 | constructor 116 ms (of it `InitializeComponent` 86 ms), `Load` 76 ms, dispose 35 ms; the rest is the layout manager and the tab control laying the form out |
| Claims to Send | 124 / 110 | 167 / 108 | 6 | 3 to 12 | opens the E-claim Reports window and retrieves the clearinghouse's reports at once (below) |
| Edit Appointment | 224 / 106 | 205 / 105 | 27 to 31 | 36 to 37 | `ApptEdit.GetLoadData` 58 ms |
| Edit Patient | 204 / 150 | 208 / 164 | 12 to 14 | 4 to 5 | constructor 32 ms, `Load` 28 ms, dispose 26 ms, then layout |

**Claims to Send retrieves reports every time it opens.** `FormClaimsSend_Load` shows `FormClaimReports` in automatic mode as a modal
window. Its `Shown` handler calls `Clearinghouses.RetrieveAndImport` on the UI thread and shows any error in a message box. This is
Open Dental's behaviour. With a clearinghouse on the network, each opening of Claims to Send waits for that transfer. The time could not be
measured here: the synthetic clearinghouse has a fictional folder, so the retrieval failed at once.

**The harness hang on 2026-12-12** came from this window and was the harness's fault. The harness runs with `ODBuild.IsUnitTest`, which makes
the message box throw. The exception in the posted `Shown` callback opened WinForms' unhandled-exception dialog, which the harness's dialog
closer did not handle (it closed only `#32770` message boxes). The harness now closes any window the program opens, logs unhandled
exceptions instead of showing them, times out a step after 60 s with a stack dump, and runs in chunks of under a minute under the lock.
The program's part is the modal retrieval above.

## 5. The UI thread

**Synchronous database work on the UI thread** is Open Dental's design and stays the main cost: every module switch and window load above
runs its queries on the UI thread. The Account module splits its load over four threads (`AccountModules.GetAll`, `ODThread.RunParallel`)
and waits for them. The caches refill on the UI thread when a signal invalidates them. In the harness each cache alone costs 0.2 to 25 ms
(the claim forms 25 ms, the computers 16 ms, the sheets 15 ms). All of them (`AllLocal`) take 119 queries in 90 to 110 ms.

**OpenPMS API calls on the UI thread** (`ApiTransport` uses a synchronous `HttpClient.Send`):

| Call | When | Code |
|---|---|---|
| `updateAccountAging` | every Account module refresh, when statements are routed | `AccountModules.GetAll` → `Ledgers.ComputeAging` → `ApiStatements.UpdateAccountAging` |
| `updateFamiliesAging`, one call per 1,000 families (correction: this study first read the per-guarantor loop of the database path, which the program no longer takes; the calls were batched since SP-STMT) | Batch insurance payment, Edit ERA (835) | `FormClaimPayBatch.RunAgingForClaims`, `FormEtrans835Edit.RunAgingForClaims` → `StatementRunL.UpdateAging` |
| `synchRecalls`, `synchRecallsScheduled` | after appointment and procedure changes (17 call sites in the program's windows and modules, more in the business layer: the Appointments module's moves and status changes, completing procedures in the Chart, Edit Appointment, Edit Procedure) | `Recalls.Synch`, `Recalls.SynchScheduledApptFull` through `ApiRecalls.TryAfterWrite` |

Already off the UI thread: the CRM module's check (`StartCrm`).

**What an API outage costs.** Opening the session is protected: after a failure, `ApiFailFast` makes the routed areas fail at once for
30 s. Once the session is open, though, `ApiRouting.IsRouted` reads the cached capabilities and calls `NoteSuccess`. A call that then fails
(`ApiTransport.SendWithRetry`, `ApiUnavailableException`) does not note a failure. Every routed call during an outage waits its own
time-out: 10 s when the server cannot be reached, 30 s when it accepts the connection and does not answer, and twice for a GET that may be
retried. The Account module's aging catches the failure and shows the stored aging, but only after the wait. This was read from the code;
no API server ran here (section 9).

**Timers on the UI thread:** `timerTimeIndic` (each minute: `TickRefresh`, above), `timerWaitingRoom` and `timerUpdateTime` (each second;
local work, no query), and `timerSignals` (the signal interval). None runs a query each second.

## 6. The database: query patterns and indexes

The server's view of the module pass on the large database (slow log, every statement): 2,198 statements in 1.45 s of server time. The
statements with the most server time:

| Statement | Count | Server ms | Note |
|---|---:|---:|---|
| `SELECT D.* FROM inssub D,((… Subscriber=… OR …) UNION (… patplan …)) C …` (`InsSubs.RefreshForFam`) | 48 | 224 | 4.6 ms each; run by Family, Account, Treatment Plan and Chart on each switch; uses its indexes |
| Account pay split aggregate (`MAX(CheckNum)… FROM paysplit …`) | 12 | 127 | 10 ms each; indexed |
| Appointment view (`SELECT DISTINCT patient.Address …`) | 16 | 102 | indexed (`indexAptDateTime`) |
| Employee and provider schedules for the day | 32 | 145 | indexed (`SchedDate`) |
| Aging of the family (`tSums`) | 12 | 58 | derived tables of a few hundred rows |
| `SELECT SUM(AdjAmt) FROM adjustment WHERE ProcNum IN(…)` | **268** | 21 | **one per claim of the family**: N+1 |
| `SELECT DISTINCT f.* … patient p INNER JOIN patient f ON f.Guarantor=p.Guarantor` (`Patients.GetFamily`) | 75 | 26 | twice per module switch |

`EXPLAIN` of the 15 statements with the most server time in the module pass and in the window pass found **no full scan of a large table
in the program's hot paths**. The full scans were the cache loads (claim form items, 1,194 rows; electronic IDs, 718 rows), a two-row field
definition table and the harness's own pick queries. No index is missing.

**N+1 and whole-table reads** (static scan, confirmed by the query shapes):

- **Account module, claims:** `AccountModules` (line 1627) sums the adjustments of each claim's procedures with one query per claim
  (`Adjustments.GetTotForProcs`) and scans every claim-procedure row once per claim (`FindAll`, O(claims × rows)). That is 22 queries per
  select for the heavy family. A family with 200 claims would run 200.
- **Account module, insurance estimates:** `ControlAccount.FillInsEstBreakdown` (line 3171) reads each row's procedure code from the
  database (`ProcedureCodes.GetProcCodeFromDb`) instead of the cache: 12 queries per select for the heavy family.
- **Chart module, progress notes:** `ChartModules.GetProgNotes` (line 136) reads the whole `procedurecode` table on every Chart refresh
  (`ProcedureCodes.GetAllCodes`) to build a dictionary the cache already holds. It is 46 rows here; in an office with a full code set it is
  thousands of rows, each refresh.
- **Patient search:** one query per search after a typing pause; no per-keystroke refill.
- **Start-up:** the disabled-index check (`MiscData.GetTablesDisabledIndexes`) reads `information_schema.STATISTICS` on every start: 18 ms
  warm, 510 ms cold on the 268 MB database. It grows with the number of tables and indexes.

The three N+1 patterns and the start-up check come from Open Dental.

## 7. What a practice network adds

Each query is at least one network round trip. On loopback a round trip is a few hundredths of a millisecond and is hidden in the numbers
above; on a practice network it is not. The added wait per action, from the warm query counts:

| Action | Queries | + at 0.5 ms (wired LAN) | + at 2 ms (Wi-Fi) | + at 10 ms (remote office, VPN) |
|---|---:|---:|---:|---:|
| Account, heavy family | 80 | 40 ms | 160 ms | 0.8 s |
| Chart, heavy | 36 | 18 ms | 72 ms | 0.36 s |
| Treatment Plan, heavy | 34 | 17 ms | 68 ms | 0.34 s |
| Edit Appointment | 29 | 15 ms | 58 ms | 0.29 s |
| Family, heavy | 22 | 11 ms | 44 ms | 0.22 s |
| Appointments, any day | 11 to 18 | 9 ms | 36 ms | 0.18 s |
| Start-up | 158 | 80 ms | 0.3 s | 1.6 s |

These are projections, not measurements (section 9). The round-trip counts are what the query reductions in section 8 lower.

## 8. Opportunities, ranked

Ranked by the time they save a typical user, weighted by how often the action happens. *Fork* or *Open Dental* says whose code it is.

| # | Opportunity | Measured cost | Fix | Expected gain | Risk | Size |
|---|---|---|---|---|---|---|
| 1 | **API calls wait their full time-out in an outage** (fork) | read from the code: 10 to 30 s per routed call while the API is down after sign-in; one synchronous round trip per Account refresh in normal use (not measurable here) | Note a failure in `ApiFailFast` when a routed call gets no answer, and stop resetting it from the cached capabilities; run the Account aging after the module shows (show the stored aging, update the aging boxes when the API answers); queue the best-effort recall syncs (`TryAfterWrite`) to a background worker in order | An outage costs one time-out per 30 s instead of one per click; one round trip less on every Account view | Medium: the aging shows the stored values for a moment; the recall syncs must keep their order | M |
| 2 | **CRM control built at start-up even when hidden** (fork, CRM-1) | 705 ms of the start-up (`CtrlCrm.InitializeComponent`, loading its XAML) | Build `ControlCrm` when it is first shown | 0.4 to 0.7 s off every start-up (part of it is the first WPF use, which then moves to the first WPF window) | Low | S |
| 3 | **N+1 queries in the Account and Chart modules** (Open Dental) | 22 + 12 extra queries per heavy-family Account select (34 of 80); a whole `procedurecode` read per Chart refresh | One `SUM(AdjAmt) … GROUP BY ProcNum` for all the family's claims, and a dictionary instead of `FindAll` per claim; procedure codes from the cache in `FillInsEstBreakdown` and `GetProgNotes` | Account heavy family from 80 to about 46 queries (−40%): −17 ms on a wired LAN, −68 ms on Wi-Fi, −0.34 s over a VPN; Chart: no whole-table read per refresh | Low: Open Dental code, covered by the account and chart tests | S |
| 4 | **Start-up work on the UI thread** (fork) | release identity hash 190 ms, job discovery 115 ms, migration step discovery about 100 ms | Compute the build id once per installed build (keep it with the files, compare size and time) or on a background thread while the connection opens; discover the jobs on the job thread; discover the steps once (a generated list) | About 0.3 to 0.4 s off every start-up | Low: the version guard must still see the same identity | S |
| 5 | **Menu layout at start-up** (Open Dental's `MenuStripOD`) | 270 to 320 ms in `LayoutMenu`; 590 ms in `MenuStripOD.LayoutItems` across the start-up | Suspend the layout while the menu is built and the items' `Available` set; measure a dropdown's width when it first opens | About 0.3 s off every start-up | Low to medium: the menu's look (gallery) | S to M |
| 6 | **Claims to Send retrieves reports in a modal on every opening** (Open Dental) | the clearinghouse transfer on each opening (not measurable here); a message box on each failure | Retrieve the reports as a job of the OpenPMS API's workflow (periodic work runs in the API), and open Claims to Send without the automatic retrieval | The whole retrieval time on each opening | Medium: a behaviour change; staff lose the automatic refresh when they open the window (the job replaces it) | M |
| 7 | **The disabled-index check on every start-up** (Open Dental) | 18 ms warm, 510 ms cold on 268 MB; grows with the database | Run it once a day, or as part of the API's deploy checks | Up to 0.5 s on a cold server, more on a large database | Low | S |
| 8 | **Tooth chart models read at every start** (Open Dental) | 170 to 215 ms (`ToothGraphic.ImportObj`) | Build the Chart's tooth chart when the Chart is first shown, or keep the parsed models in a compact form | About 0.2 s off the start-up (it moves to the first Chart use) | Low | M |
| 9 | **Edit Claim opening** (Open Dental's form) | 275 to 330 ms warm, 0.7 s cold, 18 queries; CPU in construction, layout and dispose | Build the rarely used tabs when they are first shown | Up to about 100 ms per opening (an estimate: the construction and layout of the tabs not shown) | Medium: a large form; the window tests and gallery | M |
| 10 | **The busy-day appointment refresh each minute** (Open Dental) | 53 to 60 ms of UI thread per minute with 97 appointments, 22 ms with 22 | Redraw only the time line when nothing else changed | About 50 ms per minute on a busy schedule | Low | S |

Not worth changing now: the cache refills (0.2 to 25 ms each), the signal poll (under 1 ms), the patient search (debounced, one query),
the module switches on a single computer (2 to 90 ms warm) and the fork's themed painting (about 5% of the paint).

## 9. What could not be measured

- **The OpenPMS API's round trips and the outage times:** no API server runs on the test computer. The harness routed nothing to the API
  (`FuncIsRoutedOverride`). Their costs come from the code (section 5) and need a measurement against a running API.
- **A practice network:** the database was on loopback, so section 7 projects the network cost from the query counts.
- **A Release build:** the CPU times are from Debug.
- **Images:** the synthetic patients have no documents, so the Imaging module was timed with empty folders. The cost of loading and
  drawing thumbnails is not in these numbers.
- **The Chart module's resizing:** the harness cannot resize the Chart once its tooth chart's grip panel is in place (it is added outside
  the layout manager).
- **Many users at once:** one program ran. Signal volume, locks and the cache refills that other users' changes cause were not measured.
- **The full procedure code set:** the synthetic database has 46 codes, so the Chart's whole-table read is small here.

## 10. Method notes

- Harness, scripts and raw results stayed outside the repository. The scratch databases (`perfstudy_*`) were dropped and the program's
  start-up logs were deleted after the study.
- The synthetic databases needed the standard configuration of a new database (preferences, definitions, programs) before the program
  would load them. The administrator group got the new database's administrator permissions, and a default clearinghouse was set, so the
  windows open as an administrator's would.
- The harness hosts the modules off screen and turns on `ODBuild.IsUnitTest`, so a message box throws instead of waiting. A watchdog closes
  any window the program opens, records it, and stops a step after 60 s with a stack dump; each run under the database lock lasted under a
  minute.

## 11. After the fixes (PERF-FIX)

The owner chose opportunities 1 (API calls that do not freeze), 2 (a faster start-up) and 3 (fewer queries); they are built as
[PERF-FIX](../specs/performance-fixes.md). The same harness and start-up runs, on two new synthetic databases of the same sizes, before
and after the package:

| Measure | Before | After |
|---|---:|---:|
| Start-up to `FormOpenDentalShown end`, from the process start, medium / large (median of 3) | 3,850 / 3,925 ms | 2,722 / 2,772 ms |
| Window title shown, medium / large (median of 3) | 1,825 / 1,807 ms | 1,057 / 1,065 ms |
| `FormOpenDental` constructor (the CRM control), median of 6 | 1,376 ms | 700 ms |
| `LayoutMenu` | 298 ms | 65 ms |
| Version checks and migrations (`PrefsStartup`: release identity, step discovery) | 342 ms | 68 ms |
| First module and threads (job discovery) | 491 ms | 384 ms |
| Caches (`RefreshLocalData`) | 326 ms | 413 ms |
| Imaging control | 94 ms | 312 ms |
| Account, heavy-chart family, medium / large: queries / SQL ms (warm) | 83 / 67; 79 / 65 | 47 / 62; 40 / 55 |
| Account, heavy-account family, medium / large: queries / SQL ms (warm) | 67 / 59; 78 / 55 | 40 / 50; 41 / 56 |
| Chart, heavy, medium / large: queries (warm) | 37; 34 | 36; 33 |
| Account module refresh with the API not answering | 10 to 30 s each time (from the code) | at once after the first time-out (`ApiFailFastTests`) |

Measured on 2026-12-13 on the two synthetic databases, one computer, the server on it. The start-up gains about 1.1 s (29%): the CRM
control, the menu layout and the release identity and step discovery leave the start-up's path. Two steps grew because work moved: the
Imaging control now pays a first-use cost the CRM control paid before, most likely loading the WPF libraries (about 0.2 s), and the caches run beside the
warm-up thread (about 0.09 s). The Account module of a large family runs 27 to 39 fewer queries, its SQL time 0 to 15% less on one
computer; on a network each query saved is a round trip. The Chart saves the one whole-table read of `procedurecode`, which is small
here (46 codes) and grows with the practice's code list. Module paint times and the other module switches did not change.

Both builds were measured with the same files: a build of the program project alone lacks `Direct2dWrapper.dll`, which the full
solution build has, and the harness's off-screen paint times differ by up to three times with and without it.
