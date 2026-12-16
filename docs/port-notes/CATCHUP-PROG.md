# CATCHUP-PROG: the program's periodic work catches up after downtime (all four items built)

Design: [catch-up-program.md](../specs/catch-up-program.md). The common rule "Periodic work catches up after downtime" (owner, 2026-12-13)
applied to the timers still in the program; the owner's answers of 2026-12-13 are in
[owner-questions.md](../decisions/owner-questions.md#catchup-prog-the-programs-periodic-work-catches-up-2026-12-13). No window's look
changes (no gallery). One fork migration step (2026121351, SQL), which deletes rows only. Item 3, the deferred predeterminations at the
next sign-in, waited for its API part and was built after by package PREDET-CATCHUP (owner, 2026-12-13: "This release"), recorded here.

## Done

- **Claim reports at a time of day** (design section 2).
  - `Clearinghouses.IsTimeToRetrieveAutomatic(now, last, intervalMinutes, timeOfDay)` and `GetLastReceiveTime(now, timeOfDay)`: in time
    mode a run is due when `ClaimReportReceiveLastDateTime` is before the most recent set time (today's once it has come, else
    yesterday's). `IsTimeToRetrieveReports`' automatic branch uses it; interval mode is the same rule as before (`>=` the interval).
  - `FormOpenDentalThreads.BeginClaimReportThread`: in time mode (interval 0) the thread looks every minute instead of running once and
    ending. Its first run (sign-in) calls `RetrieveReportsAutomatic` as before (it retrieves after a missed set time, and imports reports
    downloaded by hand); later runs return unless `Clearinghouses.IsTimeToRetrieveReportsAutomatic()` (two preferences, read without the
    cache) says the set time has come. Interval mode keeps the setting's interval. The OpenPMS API clearinghouse is still skipped while the
    event stream retrieves it.
- **Task reminders missed while idle** (section 3; owner: "Pop up once on return (Recommended)").
  - `TaskReminderCatchUp` (business layer, `Misc/`): `Start` on the first pass after sign-in records the reminders it popped up and sets the
    mark; `GetDue` takes the reminders due after the mark and up to now: within the last `ProcessSigsIntervalInSecs` as before, earlier
    (missed while the computer was idle) only when the database still has them New or unread (re-read with
    `Tasks.GetNewTasksThisUser(user, clinic, taskNums)`). A (TaskNum, due time) pair is handed out once; a reminder moved to a later time
    pops up again at that time.
  - `FormOpenDental.PreprocessForTasks`: the first pass calls `Start`; the "reminder due" branch takes `GetDueReminders()` in place of the
    interval-only check. The pass while idle is still skipped; the first active pass catches up.
- **The empty job scheduler removed** (section 5; owner: "Remove it (Recommended)").
  - Deleted: `OpenPmsDental/Logic/VendorDirect/VendorJobHost.cs`, `OpenPmsDentalBusiness/VendorDirect/VendorJobs.cs` (the job interface,
    the lease and the scheduler), `BeginVendorJobsThread` and its start. `FormODThreadNames.VendorJobs` stays, `[Obsolete]` and unused, so
    the later values keep their numbers (as `TimeSync` and `MaintenanceReminders`).
  - The lease rows' special cases go: `ProgramProperties.FilterProperties` and `InsertForClinic` no longer skip `VendorJobLease.*`, and
    Edge Express setup no longer re-reads them before saving.
  - Step 2026121351 (`db/migrations/2026121351_vendor_job_leases_removed.sql`) deletes the `programproperty` rows whose `PropertyDesc`
    starts with `VendorJobLease.`, which releases up to 0.3.1 wrote. No table, column or preference belonged to the host.
- **The weekly signal purge**: a roadmap item (design section 6); no code change. It moved to the OpenPMS API later
  ([port note SIGNAL-PURGE](SIGNAL-PURGE.md)).
- **Deferred predeterminations at the next sign-in** (section 4; owner: "At next sign-in (Recommended)" and, for its API part, "This
  release"; package PREDET-CATCHUP).
  - The specification pin moved to OpenPMS-Dental-API `f29ce4c` (two commits after `355f7d0`): `44db44e` adds
    `listDueWorkflowPredeterminations` (`GET /workflow/predeterminations/Due`); `tools/api-client/operations.txt` lists it and
    `ApiModels.g.cs` is regenerated (`WorkflowPredeterminationDue`, `WorkflowPredeterminationDueList`).
  - `PredetClient.IsDueServed` (the capabilities must list it; unknown capabilities ask nothing) and `PredetClient.ReadDue(quietMinutes)`:
    the API's time from a first answer that lists nothing, `DecidedBefore` its `ServerDateTime` less the quiet time (sent in UTC with its
    `Z`, whole seconds: the API answers 400 to a time without an offset), then every page by
    `Offset`; 403, the API not answering and other failures give an outcome and a log line with the status and code, never a throw.
  - `PredetCatchUp.Run` (business layer, `Api/Workflow/PredetCatchUp.cs`): the lease, the read, the items grouped by patient
    (`GroupByPatient`), one `RunAndReport` per patient with the lease renewed before each, the lease released at the end; a patient's
    failure is logged and the others go on; a sign-out or a lease taken over stops it.
  - `PredetCatchUpLease` (key `PredetCatchUpLease` in `forksetting`, "owner|expiry", 10 minutes, a technical bound and so a constant) on
    `ForkSettings.UpdateValueIfUnchanged`, a new compare-and-set of one row (no permission, log, cache or signal: it is a lease, not a
    setting) with the database server's clock.
  - `PredetL.RunCatchUp` and `FormOpenDental.BeginPredetCatchUpThread` (`FormOpenDentalPredetCatchUp.cs`; thread name
    `FormODThreadNames.PredetCatchUp`, added last): one run per sign-in on a worker thread, started with the other sign-in threads. The
    per-patient catch-up and the run on module close or patient change are unchanged.

## Tests

- BCLAIMTests `ClaimReportTimeTests`: the most recent set time; signed in before the time, one run at the time; signed in all week, one
  run a day; a missed weekend, one run at sign-in then today's at the time; a missed time today, one run; no second run the same day; a
  manual run before the time does not count for it; never retrieved; interval mode unchanged; the thread's wiring (source).
- BTASKTests `TaskReminderCatchUpTests`: due within the interval, once; due while idle, once on return and never again; read, done or
  deleted while idle, not shown; tracked by user uses unread; moved later, shown again at the new time; the first pass's reminders not
  repeated; the clock going back; the main window's wiring (source).
- VendorDirectTests `FoundationLayoutTests.JobHost_IsRemoved` (no files, no types, no thread start; the thread name obsolete);
  `ProgramPropertyDbTests` without the lease rows; OpenPmsApiTests `BillingChargesTests.VendorJobs_TheEdgeExpressReconcileJobIsTheApis`
  checks the scheduler type is gone.
- ForkMigrationTests `VendorJobLeasesRemovedStepTests`: the step's file, name and one statement; on a scratch database the four lease rows
  are deleted, the program link's own rows kept, a second run changes nothing.
- OpenPmsApiTests `PredetCatchUpTests` (the fake API serves `listDueWorkflowPredeterminations`): `DecidedBefore` from the API's time less the
  quiet time, sent as UTC with its `Z` (the query and `FormatDecidedBefore`), and who is due; two pages read before any patient runs, each patient once in the API's order; grouping; the lease (another
  computer does nothing, expiry, release, a lease taken over stops the run, its value's format); 403 and the API not answering skipped with
  the lease released; no capability or unknown capabilities, no call; a patient's failure does not stop the others, a sign-out does.
- OpenPmsApiTests `WorkflowApiTests.Generated_WorkflowOperations_HaveTheSpecificationsFlags`: 31 workflow operations, the new one's method, path and
  permission.
- M2CARRIERTests `PredetDbTests`: `CatchUpLease_OnTheDatabase_OneComputerAtATime` (the compare-and-set on a scratch database: made once,
  exact match, letter case; the lease taken, refused, taken over once expired, released; the program's lease on the server's clock) and
  `CatchUp_TwoSignIns_MakeOnePreauthorization` (the guard).
