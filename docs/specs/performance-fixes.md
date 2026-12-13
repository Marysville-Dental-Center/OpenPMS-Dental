# Performance fixes: API calls that do not freeze, a faster start-up, fewer queries

The owner, 2026-12-12: "program can be very sluggish. Find opportunities to improve performance". After the
[performance study](../reports/2026-12-12-performance-study.md) the owner chose three of its four proposals: "Faster startup (Recommended),
Fewer queries (Recommended), API calls don't freeze (Recommended)" ([owner-questions.md](../decisions/owner-questions.md#perf-fix-2026-12-12)).
The fourth, moving Claims to Send's report retrieval to a job of the OpenPMS API, was not chosen and is not part of this package. Package
**PERF-FIX**. Status: **built** ([port note PERF-FIX](../port-notes/PERF-FIX.md)); section 7 has the measurements.

## Contents

1. [Scope](#1-scope)
2. [API calls that do not freeze](#2-api-calls-that-do-not-freeze)
3. [A faster start-up](#3-a-faster-start-up)
4. [Fewer queries](#4-fewer-queries)
5. [What does not change](#5-what-does-not-change)
6. [Tests](#6-tests)
7. [Measuring before and after](#7-measuring-before-and-after)
8. [Documents and build plan](#8-documents-and-build-plan)
9. [Questions for the owner](#9-questions-for-the-owner)

## 1. Scope

The study's opportunities 1 to 5, as the owner chose them:

| Study | Fix | Section |
|---|---|---|
| 1 | Once the OpenPMS API stops answering, routed calls fail at once until a background recheck finds it again; the Account module's aging after the module shows; the aging of Batch insurance payment and Edit ERA off the UI thread; the recall syncs queued | 2 |
| 2 | The CRM module's WPF control built when the module is first shown | 3.1 |
| 4 | The release identity, the migration step discovery and the job discovery off the UI thread | 3.2, 3.3 |
| 5 | The main menu's drop-downs laid out when they open | 3.4 |
| 3 | One adjustments query per family in the Account module; procedure codes from the cache in the Account and Chart modules | 4 |

Every fix keeps what staff see and what is stored: the same values, the same messages, the same order of writes. Where a value now comes a
moment later (the Account module's aging) the section says so.

Other tracks run at the same time: UPDATE-CHECK (PrefL's pull, FormUpdate, the update copier, `FormOpenDental.IsDbConnectionSafe`, the
log folder) and FORK-ROWS (GroupPermissions, DocumentMiscs, ForkReleases). This package edits none of those files. Its one change in
`FormOpenDental.cs` is two lines that call the CRM module through its host control (3.1).

## 2. API calls that do not freeze

### 2.1 Fail fast after sign-in

**Today.** `ApiFailFast` protects the session's opening only. Once the session is open, `ApiRouting.IsRouted` reads the capabilities kept
from the opening and calls `NoteSuccess`; a routed call that then gets no answer (`ApiUnavailableException`) notes nothing. While the API
is down every routed call waits its own time-out on the calling thread: 10 s when the server cannot be reached, 30 s when it accepts the
connection and does not answer, twice for a call that is retried.

**Change.**

- **The transport notes every no-answer.** `ApiTransport` gets the process's `ApiFailFast` (an optional constructor argument; tests pass
  their own). A call that ends without an answer (connection refused or reset, TLS failure, time-out, the answer stopped) notes a failure;
  any HTTP answer, a refusal or a server error included, notes success, because the API answered. This covers every caller of the API, the
  routed areas and the CRM, the clearinghouse and the event stream alike: they talk to the same server.
- **`IsRouted` no longer resets the state from the kept capabilities.** Only an answer resets it. While it is failing, `IsRouted` throws
  `ApiAreaUnavailableException` "The OpenPMS API at ... is not answering; ... cannot be used until it is back." at once, the message staff
  see today after the wait.
- **A background recheck.** A routed call refused this way starts a recheck when none is running and none started within
  `ApiFailFast.RecheckInterval` (30 s, today's `Window`). The recheck runs on a thread-pool thread, never on the caller's: one `getHealth`
  (no token, the client certificate only; `503` read as an answer), with the connect time-out as its limit and no retry. Its answer, or any
  other call's answer, resets the state, and the routed areas work again at once.
- **Opening the session** keeps today's rule: a failure to open notes a failure.

Effect: during an outage, the first call waits its time-out once; every later routed call fails at once with the existing message, until
a recheck or any other answer finds the API again. No staff action is needed; the areas come back by themselves at most 30 s (plus one
health check) after the API does.

**Why the recheck interval is not a setting.** The behaviour-values rule makes a setting of a value that shapes how the practice runs.
This one does not: calls fail at once whatever its value, the recheck runs in the background, and the only effect of the interval is how
soon after the API's return the areas resume when nothing else has talked to it. Staff have nothing to decide there; the value stays a
constant, as `ApiFailFast.Window` is today, with its reason in the code.

### 2.2 The Account module's aging after the module shows

**Today.** `AccountModules.GetAll` ages the family first (`Ledgers.ComputeAging`, which is the API's `updateAccountAging` with the
statements area routed), then reads the family again so the aging boxes show the new figures. That is one API round trip, on the UI
thread, inside every Account module refresh; with the API down, a time-out per refresh before the module shows the stored aging.

**Change.**

- `AccountModules.GetAll` gets an overload with `isAgingDeferred`; the existing signature stays (shared signatures stay stable). The
  Account module defers the aging whenever the statements area goes through the API (always in the program; a test on a database keeps
  today's path, `StatementRunL.IsApiWay`). Everything else `GetAll` reads is unchanged: the ledger, the misc table, the family.
- After `RefreshModuleScreen`, a new class `AccountAgingAfterShow` (business layer, `Db Multi Table/AccountAgingAfterShow.cs`, no form
  code) runs the family's aging on a thread-pool thread, then reads the family once for the figures the aging writes: `BalOver90`,
  `Bal_61_90`, `Bal_31_60`, `Bal_0_30`, `BalTotal`, `InsEst`, `PayPlanDue` (`AccountAgingFigures`, by patient). On the UI thread, when the
  module still shows the same family from the same refresh, the module copies those figures into its family and calls `FillAging` again.
  A newer refresh supersedes an older one's result.
- A refusal or no answer is logged as today ("Aging: the family of patient ... kept its stored aging") and the stored aging stays on
  screen, now at once instead of after the time-out.
- **Actions that read the guarantor's stored aging wait for it.** Nothing writes the account from stale aging: the Account module's
  toolbar (Payment, Adjustment, Statement and the others), the items of the Statement drop-down (walkout, e-mail, receipt, invoice, limited
  statements, more), refund, income transfer, allocate unearned, the payment plan items and the double-clicks on the ledger and on a payment
  plan first wait for the family's pending aging: the handler returns, and runs again on the UI thread when the aging is done (an `async`
  wait with its try/catch); the UI thread is never blocked. The payment window writes a recurring charge's family balance from the
  guarantor's `BalTotal`; it opens only after the aging. The statement window and the statement items read the database. Finance charges,
  the aging reports, the Billing List and the A/R Manager are not opened from the Account module and run or read the aging themselves.

What staff see: the module shows at once with the aging stored last, and the aging boxes change a moment later when the figures moved
(normally one round trip, tens of milliseconds). The patient dashboard reads the family as the module refresh gave it and catches up at its
next refresh, as it does after any change made elsewhere.

### 2.3 Batch insurance payment and Edit ERA

The study read the windows' database path. Since SP-STMT both windows (`FormClaimPayBatch.RunAgingForClaims`,
`FormEtrans835Edit.RunAgingForClaims`) send the families' aging in one `updateFamiliesAging` call per 1,000 families
(`StatementRunL.UpdateAging`, `ApiStatements.MaxFamiliesPerAging`); the per-guarantor loop is the database path the program no longer takes.
They are already batched. What is left is the UI thread: the call runs there.

**Change.** `StatementRunL.UpdateAging` runs `Ledgers.ComputeAging` in a `ProgressWin` (the program's progress window: the action on a
background thread, the window modal over its owner with "Updating the families' aging..."). Its three callers keep their meaning: the
families' aging is done before the window goes on, a refusal is shown as today ("The account was saved, but its aging could not be
updated now: ..."). The Appointments module's broken-appointment charge (`ControlAppt`, one family) takes the same path. Cancel stops the
waiting, not the API's aging, which finishes on its own; the balances are then right at the next refresh.

### 2.4 The recall syncs, queued

**Today.** `Recalls.Synch` (`synchRecalls`) and `Recalls.SynchScheduledApptFull` (`synchRecallsScheduled`) run synchronously after the
program's own writes: 15 call sites in the program's windows and modules (the study counted 17 with two comments), 12 in the
business layer. Each is best effort already: a refusal is
logged, not thrown (`ApiRecalls.TryAfterWrite`), and the recalls follow at the patient's next change or the API's nightly Recall Sync.

**Change.** A new `RecallSyncQueue` (business layer, `OpenPmsDentalBusiness/Api`), one instance held by `ApiConnection` beside its
`FailFast`:

- `Recalls.Synch(patNum)` and `Recalls.SynchScheduledApptFull(patNum)` enqueue and return. One background worker runs the queue in order,
  each job through `TryAfterWrite` as today.
- **Coalescing.** A job not yet started absorbs a later request for the same patient: a second `Synch` adds nothing; a `Synch` absorbs a
  `SynchScheduled` (the API's `synchRecalls` also sets the scheduled dates); a `SynchScheduled` waiting in the queue becomes a `Synch` when
  one is asked for. A job that has started is never absorbed: a request that comes while it runs queues a new one, so every write is
  followed by a sync that starts after it. A pending job reads the patient's state when it runs, so merging pending duplicates loses
  nothing.
- **The user who made the change.** Each job carries the sign-in it was asked in (the session's generation). `ApiConnection.EndSession`
  (log off, user switch, exit) first lets the worker finish what is left of that sign-in's queue, waiting at most 30 seconds
  (`RecallSyncQueue.EndSignInLimit`; with the API failing, 2.1, each job is refused at once). Jobs still waiting then are dropped and
  logged by patient number only (the API's nightly Recall Sync catches them up). Then it signs out. A job never runs in another user's
  session: a job of an ended sign-in is refused.
- **Call sites that need the result** await it: `Recalls.SynchAsync(patNum)` returns a task that completes when that patient's queued
  sync (this request included) has run. Recalls for Patient (`FormRecallsPat.FillGrid`) syncs and then lists the patient's recalls; it
  awaits, in an `async` method with its try/catch.
- **The Family module**, the one module that lists recalls (`FamilyModules`), refreshes its recall list when the queue finishes a sync for
  a patient of the family it shows (`RecallSyncQueue.PatientSynched`, raised on the worker; the module marshals to its UI thread with
  `BeginInvoke` and reads the family's recalls again).
- The other call sites keep their meaning with the queue: each syncs after its write, and none reads the recalls before it goes on
  (FormApptEdit, FormApptProcs, FormApptsOther, FormProcEdit, FormProcEditAll, FormRepeatChargeEdit, AppointmentL twice, the Appointments
  module three times, the Chart module three times; the business layer's AutoCodes, InsHistCategories, InsHistDates, Procedures,
  Screens, TreatPlanProcDelete, ChartModules and Appointments). Windows that read recalls when a person opens them (the Recall List, Other
  Appointments, making a recall appointment) read what is stored, as they would after a sync the API refused; a sync still queued for
  the patient finishes within its one round trip.

With the API down, a queued job is refused at once (2.1) and logged; nothing waits on the UI thread.

## 3. A faster start-up

The guard keeps its place: nothing below writes, and the fork version guard still runs before the first write (index re-enabling, the
version backup, any conversion). The work moved off the UI thread only reads the program's own files and types.

### 3.1 The CRM module built when first shown

`InitializeCrm` builds `ControlCrm` at start-up, and `ControlCrm` builds the WPF module `CtrlCrm` (705 ms, `InitializeComponent` and its
XAML) even when the module is hidden. `ControlCrm` becomes the module's host that builds `CtrlCrm` the first time it is shown
(`OnVisibleChanged`). Until then it keeps what the CRM host and the main window give it (the session's UI object of `Initialize`, the
inbox count, the banner and its sync flag, write enabled, the unavailable text, the recheck action) and hands it to `CtrlCrm` when it is
built; `IsInboxShown` is false and `RefreshInboxFromTimer` does nothing while it is not built. `CrmHost`, `FormOpenDentalCrm` and the two
lines of `FormOpenDental` that refresh the shown module call these methods of `ControlCrm` instead of `CtrlCrm` itself. The module, its
look and its behaviour are unchanged; the cost moves from every start-up to the first opening of the CRM module (part of it is the first
WPF use, which other WPF windows then pay instead).

### 3.2 Release identity and migration step discovery off the UI thread

- **A warm-up thread.** `ProgramEntry.Main` starts `StartupWarmUp` (new, `OpenPmsDental/Logic`) on a background thread right before it
  makes the main window. It computes the release identity (`ForkReleases.GetRunningIdentity`: the SHA-256 of the program's files, 190 ms),
  the migration step discovery (below) and `ForkMigrationHandOff.Runner`, and fills `ForkTables`' cache. The main window's constructor,
  the menu and the connection take more than 1.5 s before the version checks need any of it, so the checks find the results ready.
- **No waiting on a task.** The checks call the same methods as today. `ForkReleases` is not changed (FORK-ROWS edits it): should the
  checks get there before the warm-up has finished, `GetRunningIdentity` computes the same identity again on the UI thread, as it does
  today. Nothing waits for the warm-up thread.
- **The migration steps, discovered once.** `ForkMigrationRunner.GetSteps()` reflects over the business assembly's types and reads the
  embedded SQL steps on every call, and start-up calls it several times (the guard's latest level and levels, the pending steps, the
  run). It keeps the discovered step types and SQL steps for the process (computed once, thread-safe with `Lazy<T>`) and still returns
  new instances on each call, ordered and validated as today. `GetSteps(params Assembly[])` for the tests' own assemblies is not cached.

### 3.3 The job discovery on the job thread

`VendorJobHost.Start` discovers the vendor jobs by reflection on the UI thread (115 ms) when the first module shows. The discovery moves
into the job thread's first run; when it finds no job, the thread ends (today it is never started). The jobs and their schedule are
unchanged. (Later the host itself was removed: [catch-up-program.md](catch-up-program.md#5-the-empty-job-scheduler-removed).)

### 3.4 The menu's drop-downs laid out when they open

`MenuStripOD.LayoutItems` lays out the whole menu, every drop-down and submenu measured item by item, each time an item is added, shown,
hidden or renamed: 290 ms in `LayoutMenu` and about 590 ms across the start-up, mostly re-laying drop-downs nobody has opened. It now lays
out the menu bar only and marks the drop-downs as needing a layout; a drop-down is laid out in its `DropDownOpening`, before Windows shows
it (mouse, keyboard and `PerformClick` alike), with the same widths and heights as today's formula. A change to an item of a drop-down that
is open lays it out again at once. `BeginUpdate` and `EndUpdate` keep their meaning. Every window with a `MenuOD` gets the same benefit.
The look is unchanged: the window checks compare the opened menus' pictures.

The tooth chart's models (opportunity 8) and the disabled-index check (opportunity 7) were not chosen and stay as they are.

## 4. Fewer queries

The results stay identical; each change has a test that compares the old and the new result on a synthetic family (6).

- **Account module, adjustments per claim.** `AccountModules.GetAccount` sums each claim's procedures' adjustments with one query per
  claim (`Adjustments.GetTotForProcs`) and scans every claim-procedure row once per claim. It now groups the claim-procedure rows by claim
  once, reads `SELECT ProcNum,SUM(AdjAmt) FROM adjustment WHERE ProcNum IN (...) GROUP BY ProcNum` once for every procedure on the
  family's claims, in the same data connection as the method's other queries, and adds each claim's procedures' sums. A procedure on two
  claims counts for each, as today. The value goes into `adjAmt_` with the same `ToStringNetFx()`; the test compares the texts for every
  claim. With no claims, no query runs.
- **Account module, insurance estimates.** `ControlAccount.FillInsEstBreakdown` reads each row's procedure code from the database
  (`ProcedureCodes.GetProcCodeFromDb`). It now reads the cache and goes to the database only for a code the cache does not have
  (`ProcedureCodes.GetProcCodeCacheFirst`, new; a code added on another computer whose signal has not arrived), so the code shown is the same.
- **Chart module, progress notes.** `ChartModules.GetProgNotes` reads the whole `procedurecode` table on every Chart refresh
  (`ProcedureCodes.GetAllCodes`). It now takes each code from the cache, and from the database only for a code the cache does not have,
  once per code per refresh (the same method). Before, it fell back from the database to the cache; the new order reads the same rows. A code edited on another
  computer shows its new text when the signal refreshes the cache, as the rest of the program does.

For the heavy family of the study this removes 22 adjustment queries and 12 procedure code queries per Account select (80 to about 46),
and one whole-table read per Chart refresh.

## 5. What does not change

- Claims to Send still retrieves the clearinghouse's reports when it opens (opportunity 6, not chosen).
- The messages staff see when the API cannot be used, word for word.
- Which table each area writes, and through what: every routed write still goes through the API, never to the database instead.
- The order of start-up: the guard before the first write, the migrations after it.
- No setting is added or removed (2.1 says why the recheck interval stays a constant).

## 6. Tests

New tests use no live API (the stand-in API `FakeApiServer` and the transport's test handler) and synthetic data only.

| Test | Suite | What it checks |
|---|---|---|
| `ApiFailFastTests` | OpenPmsApiTests | A no-answer through the transport notes a failure, an answered error does not; while failing, `IsRouted` throws at once without calling the server, also with capabilities kept; a recheck starts once per interval, never on the caller's thread; its answer, or any answer, resumes the areas; the session's opening as today |
| `RecallSyncQueueTests` | OpenPmsApiTests | Order; coalescing (Synch absorbs SynchScheduled, a started job absorbs nothing); `SynchAsync` completes after the patient's job; a refusal is logged, not thrown; `EndSession` runs the sign-in's pending jobs before signing out; a job never runs in a later sign-in; `PatientSynched` raised |
| Existing `RecallsApiTests` | OpenPmsApiTests | Adjusted to wait for the queue where they assert the fake API's calls |
| `AccountAgingDeferredTests` | BACCTTests (database) | `GetAll` with the aging deferred returns the same ledger, misc and family tables as today's path; `AccountAgingAfterShow` gives the figures the deferred aging stored |
| `QueryParityTests` | BACCTTests (database) | A synthetic family with claims sharing procedures, adjustments on some, none on others: each claim's `adjAmt_` text equal to the old per-claim query's (kept in the test as the oracle); one adjustments query for the family (`QueryMonitor`); procedure codes from the cache equal the database's; a code missing from the cache still read from the database, once per refresh, and the Chart's progress notes use it |
| `AccountAgingDeferredTests` (also) | BACCTTests (database) | `AgingUpdate.Run` runs the aging through the progress window's runner, off the calling thread; a refusal reaches the message as today |
| `StartupLazyTests` | BSHELLTests | No `CtrlCrm` before the first show, the state given before it there when it is built; the warm-up's parts, a failing one logged while the others run, on a background thread; a drop-down laid out on opening has the widths and heights of the layout of the whole menu, at 100% and 150%, a submenu waits for its own opening, a changed item is laid out again at the next opening |
| `StepDiscoveryCacheTests` | ForkMigrationTests | The cached step discovery gives the same steps, levels, order and statements as a fresh one, new objects on each call, from many threads at once |

The gate: a full `OpenDental.Local.slnf` build; `-Mode Targeted` with OpenPmsApiTests, BACCTTests, ForkMigrationTests, M2SHELLTests,
BSHELLTests, ToothChartHostTests (the Chart module), UiRefreshTests and WindowChecksTests (NoHqTests runs with every targeted run);
then, because these changes reach
the modules and the start-up, one `-Mode Full` under the lock.

## 7. Measuring before and after

The study's harness and method, on the same two synthetic databases (made again under the lock, dropped after): the module and window
passes in count and time modes, three real start-ups per database timed by the start-up log, and the slow log for the start-up's
statements. "Before" is `main` at this design's commit, "after" the package's last commit. The table goes here and into the study's
report:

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

The API's own round trips still cannot be measured here (no API server runs on the test computer); the outage behaviour is shown by the
tests with the stand-in API.

## 8. Documents and build plan

- This design, in [docs/README.md](../README.md); the owner's words in [owner-questions.md](../decisions/owner-questions.md#perf-fix-2026-12-12).
- [maintenance-api.md](maintenance-api.md) section 5 and [openpms-api-mode.md](openpms-api-mode.md): fail fast from the transport, the
  background recheck.
- [scheduled-processes-api.md](scheduled-processes-api.md) section 3: the recall syncs queued.
- The [performance study](../reports/2026-12-12-performance-study.md): the before/after table, and section 5's correction for Batch
  insurance payment and Edit ERA (one batched call since SP-STMT).
- Port note `docs/port-notes/PERF-FIX.md`.
- No how-to: nothing new for staff to do. A gallery only for the progress window of 2.3 (100% and 150%), the one picture that changes.

Build order, one commit each, each built and its suites run: (1) fail fast and the recheck; (2) the recall queue; (3) the Account aging
after show and the progress window for batch aging; (4) the queries; (5) the start-up (CRM, warm-up, job discovery, menu); (6) the
measurement, the documents, the gate and the full run.

## 9. Questions for the owner

None. The choices made here without asking, each with its reason above: the recheck interval stays a constant (2.1); the Account module
shows the stored aging for a moment and updates it (2.2, as the owner's choice describes); a sync still queued when a person opens a recall
window finishes within its round trip, and the Family module refreshes its recall list when it does (2.4).
