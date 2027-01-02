# The program's periodic work catches up after downtime (CATCHUP-PROG)

The common rule "Periodic work catches up after downtime" (owner, 2026-12-13; CLAUDE.md) says a periodic task whose time came while it
could not run does what it missed when it is back, once each and never twice. Most periodic work runs in the OpenPMS API (the rule
"Periodic work runs in the OpenPMS API", 2026-12-12), but a few timers are still the program's, by earlier decisions or because their
area is still on the database path. An audit of those timers against the new rule found the four items below; the owner decided the open
ones on 2026-12-13 ([owner-questions.md](../decisions/owner-questions.md#catchup-prog-the-programs-periodic-work-catches-up-2026-12-13)).
Package **CATCHUP-PROG**. Status: items 1, 2 and 4 **built** ([port note CATCHUP-PROG](../port-notes/CATCHUP-PROG.md)); item 3 **built**
by PREDET-CATCHUP with its API part, `listDueWorkflowPredeterminations` (section 4; owner, 2026-12-13: "This release").

## Contents

1. [What each item does now](#1-what-each-item-does-now)
2. [Claim report retrieval at a time of day](#2-claim-report-retrieval-at-a-time-of-day)
3. [Task reminders that came due while the computer was idle](#3-task-reminders-that-came-due-while-the-computer-was-idle)
4. [Deferred predeterminations at the next sign-in](#4-deferred-predeterminations-at-the-next-sign-in)
5. [The empty job scheduler removed](#5-the-empty-job-scheduler-removed)
6. [The weekly signal purge](#6-the-weekly-signal-purge)
7. [Tests](#7-tests)
8. [Documents](#8-documents)
9. [Questions](#9-questions)

## 1. What each item does now

| Item | Today | After |
|---|---|---|
| Claim reports, "time of day" mode | Checked once per sign-in: signed in before the set time and still signed in, nothing is retrieved that day | At the set time every day while signed in, and once at sign-in when a day was missed |
| Task reminders | A reminder that came due while the computer was idle never pops up | Pops up once when the computer is active again |
| Deferred predeterminations | Wait until someone reopens that patient | Run at the next sign-in on one computer (section 4) |
| Vendor job scheduler | An empty per-minute scheduler with no job | Removed |
| Weekly signal purge | Run by the first program start of the week | Run by the OpenPMS API since SIGNAL-PURGE (section 6) |

## 2. Claim report retrieval at a time of day

**The code.** Setup > Family / Insurance > Clearinghouses keeps either an interval (`ClaimReportReceiveInterval`, 5 to 60 minutes) or a
time of day (`ClaimReportReceiveTime`); saving a time sets the interval to 0 (`FormClearinghouses`). The claim report thread
(`FormOpenDentalThreads.BeginClaimReportThread`, started at sign-in on every computer, working only on the `ClaimReportComputerName`
computer) is an `ODThread` with that interval, and an `ODThread` with an interval of 0 runs once and ends. So in time mode the check
(`Clearinghouses.IsTimeToRetrieveReports`: "after the time, and not yet today") ran once per sign-in. Signed in at 7:30 with the time at
8:00 and still signed in at 8:00, nothing was retrieved that day; a computer off over a weekend retrieved at the first sign-in after the
time on Monday, but not before it.

**The change.** In time mode the thread wakes every minute and retrieves when the last retrieval (`ClaimReportReceiveLastDateTime`, in the
database) is before the most recent set time: today's time once it has passed, otherwise yesterday's.

- At the set time each day, while signed in on that computer: one run.
- At sign-in, when the last run is before the most recent set time (the computer was off or signed out at that time, for a day or a
  week): one run. Once only, not once per missed day: reports wait at the clearinghouse, so one late run gets everything.
- Never twice: the run writes `ClaimReportReceiveLastDateTime` before it retrieves, and the next check compares against it. The minute
  checks only read two preferences; the folder import and the retrieval run only when it is time (and once at sign-in, as before, which
  imports reports downloaded by hand).
- Interval mode is unchanged: the thread's interval is the setting's, as before. The OpenPMS API clearinghouse stays skipped while the
  event stream retrieves its reports (API-EVENTS).

The decision is one function, `Clearinghouses.IsTimeToRetrieveAutomatic(now, lastRun, intervalMinutes, timeOfDay)`, and the most recent
set time `Clearinghouses.GetLastReceiveTime(now, timeOfDay)`, both free of the database so the tests give them the time.

Claim report retrieval stays in the program by an earlier owner decision ([od-service-jobs-api.md](od-service-jobs-api.md#5-outside-vendors-podium-carecredit-paysimple-transworld-other-clearinghouses-reports),
question 6: "Skip making changes to the built-in clearinghouse"); this only makes its timer meet the rule. Two copies of the program on one
terminal server with the report computer's name both run the thread, as they did in interval mode before; that is unchanged.

## 3. Task reminders that came due while the computer was idle

**The code before.** Each signal tick (`FormOpenDental.SignalsTick`) pops up the reminders (`PreprocessForTasks`). When the computer has been
inactive for `SignalInactiveMinutes`, the tick processes only high-priority signals and skips the task pass. After that, a tick pops up
only reminders that came due within the last `ProcessSigsIntervalInSecs`, so a reminder that came due while the computer was idle never
popped up. Only the first pass after sign-in pops up every due reminder that is still New (or unread, when new tasks are tracked by user).

**The owner's answer** (question 2): "Pop up once on return (Recommended)".

**The change.** A small class, `TaskReminderCatchUp` (business layer, no window), keeps how far reminders have been checked:

- The first pass after sign-in pops up every due reminder still New or unread, as before, and sets the mark to now.
- Each later pass takes the reminders due after the mark and up to now, and sets the mark to now. A reminder due within the last signal
  interval pops up as before. One due earlier than that (it came due while the computer was idle, so no pass ran) pops up only when it is
  still New or unread, the same test as the first pass.
- Never twice: the mark moves forward each pass, and the class remembers each reminder it handed out with its due time, so a reminder
  pops up again only if its due time is changed (snoozed) to a later one.
- The pass while idle is still skipped; the first pass after the computer is active again catches up.

## 4. Deferred predeterminations at the next sign-in

**The code.** After the provider decides yes, the Treatment Plan module waits for the quiet time (`PredetSettings.GetQuietMinutes`, 15
minutes by default) and then makes and sends the patient's preauthorizations (`ControlTreat.Predet.cs`, `PredetRunAsync`,
[predetermination-decision.md](predetermination-decision.md#3-after-yes-created-sent-and-posted-with-no-staff-step)). Moving to another
patient or closing the module runs them at once. If the program closes first, the decision waits until someone opens that patient's
Treatment Plan again (`PredetStartRunIfDue`, the per-patient catch-up).

**The owner's answer** (question 3): "At next sign-in (Recommended)". At program start or sign-in on any computer, every pending decision
older than the quiet time is run once, on one computer at a time, never twice.

**Its API part.** The decisions are the OpenPMS API's own data, kept in its own store, and `listWorkflowPredeterminations` reads one patient
only (`PatNum` is required); nothing in the practice database tells the program which patients have a decision waiting. The owner chose
to add the API part in this release (2026-12-13: "This release"), so the specification has a separate operation (OpenPMS-Dental-API
`44db44e`, its descriptions final in `f29ce4c`): **`listDueWorkflowPredeterminations`**, `GET /workflow/predeterminations/Due`, permission `TPModule` or `AppointmentsModule`.
Its query is `DecidedBefore` (required, with an offset, else `400`), `Offset` and `Limit` (at most 1000); its answer
`WorkflowPredeterminationDueList` lists `PatNum`, `ProcNum` and `DateTDecided` per procedure, ordered by `PatNum`, then `ProcNum`, with
`Next` and `ServerDateTime`. **Due** is a procedure in the state `Waiting` (decided Yes, in no sent preauthorization, not
`DeclinedOption`), still planned (`TP` or `TPi`, no lab procedure), of a patient whose every recorded decision (Yes or No, on any
procedure) is earlier than `DecidedBefore`, so a patient whose decisions are still being changed waits, as the quiet time does in the
module. Nothing is written.

**Built (PREDET-CATCHUP).** At each sign-in the main window starts one run on a thread of its own (`FormOpenDental.BeginPredetCatchUpThread`,
with the other sign-in threads in `FormOpenDentalThreads.SetThreads`; `PredetL.RunCatchUp`, never the UI thread):

1. **Nothing to do** without an API address, without a session (logged), or when `/capabilities` does not list
   `listDueWorkflowPredeterminations` under `/workflow/predeterminations` (unknown capabilities count as not listed): the per-patient
   catch-up remains.
2. **The lease:** one row in `forksetting`, key `PredetCatchUpLease`, value "owner|expiry (UTC)", the owner "{computer}/{process}/{random}"
   (`PredetCatchUpLease`, `PredetCatchUpLeaseValue`, as the removed vendor job lease of section 5). It is taken and renewed with a
   compare-and-set (`ForkSettings.UpdateValueIfUnchanged`: the row is written only over the exact value read, or made only when it has
   none) on the database server's clock (`MiscData.GetNowDateTime`), renewed before each patient and set blank when the run ends. Another
   computer signing in while it is held skips. It holds 10 minutes without renewal (`PredetCatchUpLease.Duration`), so a program killed
   mid-run frees it; this is a technical bound, not a practice behaviour, so it is a constant, not a setting. A run whose lease was taken
   over (it expired during one patient) stops before the next patient. With the setup lists saved through the API
   ([MA-ROUTE-1](../port-notes/MA-ROUTE-1.md#parity), 30) `takeWorkflowPredeterminationCatchUp` and
   `releaseWorkflowPredeterminationCatchUp` write the same row in the same form (`PredetCatchUpLease.CreateForApi`), so versions on either
   side of the change keep each other out.
3. **The read:** `DecidedBefore` is the API's time less the quiet time (`PredetSettings.GetQuietMinutes`). The API's time is the
   `ServerDateTime` of a first answer (a request with a `DecidedBefore` of 2000-01-01, which lists nothing), never this computer's clock.
   It is sent in UTC with its `Z`, in whole seconds (`2026-12-13T09:00:00Z`); the API answers `400` to a time without an offset.
   Then every page is read, by `Offset` (500 a page), before any patient runs, since running a patient changes what is due
   (`PredetClient.ReadDue`).
4. **The run:** the items grouped by patient (`PredetCatchUp.GroupByPatient`, in the API's order), and each patient run once with
   `PredetPreAuths.RunAndReport` (no renewals), exactly as the per-patient catch-up runs it. A patient whose run throws is logged with its
   number and tried again at the next catch-up; the others go on. A sign-out stops the run before the next patient.
5. **Skipped:** a `403` (the user lacks both module permissions) is logged with the status and code only and skipped quietly; the next
   sign-in by someone who has one runs it. The API not answering, or any other failure, is logged and skipped.
6. **Never twice:** the lease, and `RunAndReport`'s guard: a preauthorization only for procedures not already in one. A procedure in a
   preauthorization made but not sent stays `Waiting` and is listed again; the next run sends it, or reports it again
   (`reportWorkflowPredeterminationNotSent`), as the module does.

**Where the server sends them** (`SentByServer`, [predetermination-decision.md, section 9](predetermination-decision.md#9-who-makes-and-sends-them-the-server-or-the-program-predet-server)) there is no catch-up: the run ends before
the lease.

The per-patient catch-up (`PredetStartRunIfDue`) and the run on module close or patient change are unchanged. Claims stay on the database
path (the area rule), so this runs in the program. The log gets numbers, status codes and counts only.

## 5. The empty job scheduler removed

**The code.** `VendorJobHost` (the program) started a per-minute `ODThread` at sign-in that asked `VendorJobScheduler` (business layer)
to run the vendor packages' `IVendorBackgroundJob`s, one computer at a time through a lease row in `programproperty`
(`VendorJobLease.<job name>`). Its jobs (CareCredit's poll and batch, PaySimple's ACH status, EdgeExpress's reconciliation) moved to the
OpenPMS API (OS-VENDOR, OS-BILLING), so no job class is left: the thread found none and ended.

**The owner's answer** (question 4): "Remove it (Recommended)". So no periodic work can return to practice computers through it.

**Removed:** `OpenPmsDental/Logic/VendorDirect/VendorJobHost.cs`, `BeginVendorJobsThread` (the `VendorJobs` thread name stays, unused), and
`OpenPmsDentalBusiness/VendorDirect/VendorJobs.cs` (`IVendorBackgroundJob`, `IVendorJobLease`, `VendorJobLeaseValue`, `VendorJobLease`,
`VendorJobScheduler`). No fork table and no preference belongs to it.

**Its rows.** Releases up to 0.3.1 ran the jobs, so a practice database can hold their lease rows in `programproperty`
(`PropertyDesc` `VendorJobLease.PaySimpleAchStatus`, `VendorJobLease.CareCreditPoll`, `VendorJobLease.CareCreditBatch`,
`VendorJobLease.EdgeExpressReconcile`). They were hidden from the program link
windows and never copied to clinics. With the scheduler gone nothing reads or writes them, so a SQL fork step (2026121351,
`vendor_job_leases_removed`) deletes them, as step 2026110731 and FORKSET's steps removed the program's own rows from `preference`: they
are rows of the program's own in Open Dental's table, which the program does not keep there. Safe to run twice; an Open Dental database
has none. The hiding (`ProgramProperties.FilterProperties`, the copy to clinics, Edge Express setup) goes with them.

**Tests:** the scheduler's and the lease's tests are removed with the code; a test checks that no type named `VendorJobHost`,
`VendorJobScheduler` or `IVendorBackgroundJob` exists in the program's assemblies and that no thread starts it (the thread name
`VendorJobs` stays, obsolete, so later values keep their numbers), and the step's test checks it deletes the lease rows only.

## 6. The weekly signal purge

`Signalods.ClearOldSignals`, called at program start (`FormOpenDental`), deletes signals older than two days when the last purge
(`SignalLastClearedDate`) is more than a week old. It is practice-wide housekeeping run by whichever program starts first, so by the
periodic rule it belongs in the OpenPMS API's workflow. It already catches up by itself, since it deletes by age. It moved on
2026-12-16 (owner: "Moving the weekly signal purge to the OpenPMS API do this now"): the API's workflow job `SignalPurge` runs it,
and the program no longer does ([signal-purge-api.md](signal-purge-api.md), [port note SIGNAL-PURGE](../port-notes/SIGNAL-PURGE.md)).

## 7. Tests

Time comes from parameters (the functions take `now`), so no test waits on the clock.

- **Claim reports** (BCLAIMTests, `ClaimReportTimeTests`): interval mode unchanged; time mode: a missed day runs once at sign-in; signed in
  before the time, nothing until the time, then one run; after a run, no second run that day; a week missed is one run; a first run with no
  last time; midnight edges.
- **Task reminders** (BTASKTests, `TaskReminderCatchUpTests`): due within the interval pops up; due while idle and still New pops up once on
  return; read or done while idle does not; never twice across passes; snoozed to later pops up again at the new time; the first pass after
  sign-in sets the mark.
- **Scheduler removal** (VendorDirectTests): no host, scheduler or job interface; the step deletes only `VendorJobLease.%` rows and is safe
  to run twice (database test); ForkMigrationTests' step list and `new-database.sql`.
- **Predeterminations** (OpenPmsApiTests `PredetCatchUpTests`, against the fake API's `listDueWorkflowPredeterminations`): `DecidedBefore`
  is the API's `ServerDateTime` less the quiet time, and only patients quiet since then are due (one decided within the quiet time, or with
  a later No on another procedure, is not); two pages are read before the first patient runs; each patient runs once, in the API's order;
  the lease: another computer holding it does nothing, it expires, its release frees it, a lease taken over stops the run; `403` and the API
  not answering are skipped and the lease released; no capability (or unknown capabilities) asks nothing; a patient's failure does not stop
  the others, a sign-out does. M2CARRIERTests `PredetDbTests`: the lease's compare-and-set on a scratch database, and two catch-ups of the
  same patient make one preauthorization (the guard).

## 8. Documents

A port note ([CATCHUP-PROG](../port-notes/CATCHUP-PROG.md)), a line in the release notes, the roadmap item (section 6), the fork migration
README's step row, the vendor-direct and OS-VENDOR notes that named the job host. No window's look changes, so no gallery.

## 9. Questions

1. **Item 3's API part**: the catch-up needs a list of waiting decisions across patients (section 4). Asked of the owner on 2026-12-13,
   answered **"This release"**: `listDueWorkflowPredeterminations` (specification `44db44e`, `f29ce4c`), built (PREDET-CATCHUP).
