# The program's periodic work catches up after downtime (CATCHUP-PROG)

The common rule "Periodic work catches up after downtime" (owner, 2026-12-13; CLAUDE.md) says a periodic task whose time came while it
could not run does what it missed when it is back, once each and never twice. Most periodic work runs in the OpenPMS API (the rule
"Periodic work runs in the OpenPMS API", 2026-12-12), but a few timers are still the program's, by earlier decisions or because their
area is still on the database path. An audit of those timers against the new rule found the four items below; the owner decided the open
ones on 2026-12-13 ([owner-questions.md](../decisions/owner-questions.md#catchup-prog-the-programs-periodic-work-catches-up-2026-12-13)).
Package **CATCHUP-PROG**. Status: items 1, 2 and 4 **built** ([port note CATCHUP-PROG](../port-notes/CATCHUP-PROG.md)); item 3 waits
for its API part (section 4).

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
| Deferred predeterminations | Wait until someone reopens that patient | Run at the next sign-in on one computer (needs an API part, section 4) |
| Vendor job scheduler | An empty per-minute scheduler with no job | Removed |
| Weekly signal purge | Run by the first program start of the week | Unchanged; a roadmap item moves it to the API |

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

**The code.** Each signal tick (`FormOpenDental.SignalsTick`) pops up the reminders (`PreprocessForTasks`). When the computer has been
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

**What it needs that is not there.** The decisions are the OpenPMS API's own data, kept in its own store (design section 4), and the
program can read them for one patient only: `listWorkflowPredeterminations` requires `PatNum`. Nothing in the practice database tells the
program which patients have a decision waiting. So the catch-up needs an API part, and per CLAUDE.md ("A new feature's API part is written
from here") its operation goes into the specification first. Proposed:

- `listWorkflowPredeterminations` without `PatNum` when `State=Waiting` is given, with `DecidedBefore` (a time): the procedures decided yes,
  not yet in a sent preauthorization, decided before that time, across patients, paged as the other lists are. Same permission.
- Or a separate operation, `listWorkflowPredeterminationsWaiting`, returning only `PatNum` and `ProcNum` pairs.

With it, the program's part is:

- At sign-in (the thread start in `FormOpenDentalThreads`, on a worker thread), when the server lists the operation: take a lease, list
  the patients with decisions waiting longer than the quiet time, and run each patient's `PredetPreAuths.RunAndReport` once.
- **The lease:** one row in `forksetting` (`PredetCatchUpLease`), "owner|expiry", taken with a compare-and-set update on the database
  server's clock, as the removed vendor job lease did (section 5): one computer runs the catch-up; another signing in while it runs skips.
- **Never twice:** `RunAndReport` makes a preauthorization only for procedures not already in one (the guard the per-patient catch-up
  relies on), and a patient whose run failed is reported to the API (PREDET-4) and tried again at the next catch-up, not in a loop.
- The per-patient catch-up and the run on module close or patient change stay. Claims stay on the database path (the area rule), so this
  stays in the program.

This item is not built until the lead (or the owner) chooses the API part; section 9.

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
periodic rule it belongs in the OpenPMS API's workflow. It already catches up by itself, since it deletes by age. A roadmap item records
the move ([roadmap](../roadmap.md)); nothing changes now.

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
- **Predeterminations:** when built (section 4): the catch-up runs each due patient once, skips one decided within the quiet time, respects
  a lease another computer holds, and does not run a patient twice.

## 8. Documents

A port note ([CATCHUP-PROG](../port-notes/CATCHUP-PROG.md)), a line in the release notes, the roadmap item (section 6), the fork migration
README's step row, the vendor-direct and OS-VENDOR notes that named the job host. No window's look changes, so no gallery.

## 9. Questions

1. **Item 3's API part** (for the lead): the catch-up needs a list of waiting decisions across patients (section 4). Add it to the
   specification (and the service's design), or keep item 3 to the per-patient catch-up until then?
