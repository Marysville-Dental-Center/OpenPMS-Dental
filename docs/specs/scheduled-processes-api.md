# Scheduled Processes run by the OpenPMS API: Recall Sync, Statements, and the insurance check's two options

Status (2026-12-12): **design, decided**: the owner chose the recommendation in each of section 7's four questions. Owner decisions so far
([owner-questions.md](../decisions/owner-questions.md#scheduled-processes-rows-run-by-the-openpms-api-periodic-work-goes-to-the-api-2026-12-12)):
the OpenPMS API makes and sends statements and runs Recall Sync itself; the API part of Ins Verify Batch's Create Adjustments and Change
Ins History is written now; one design for the four; and the standing rule "Periodic work runs in the OpenPMS API" (CLAUDE.md), which
replaces the one-workstation runner of O-11 ([net10-plan.md](net10-plan.md)).

It follows the insurance check's move to the API ([consistency-fixes.md](consistency-fixes.md) section 3,
[port note INSCHECK-TIME](../port-notes/INSCHECK-TIME.md)), the workflow design ([API mode](openpms-api-mode.md) 3.7) and the UI rules
([ui-organization.md](ui-organization.md)). The API text referred to is the specification OpenPMS-Dental-API `01b8bb0` and the
service OpenPMS-Dental-API-Service `503604e`.

The rules applied: periodic work is a job of the API's workflow (owner, 2026-12-12); one writer per table, and an area moves to the API
whole, in one release (common rules; owner, 2026-11-30 and 2026-12-10); billing writes (procedures, claims, claim procedures, payments,
pay splits, adjustments) stay in the client until the API's billing engine exists, and an API feature must not turn into work for staff
because of that (API decisions, 2026-11-28); nothing is cut; Open Dental's behaviour is re-implemented from its public manual.

## Contents

1. [What Scheduled Processes holds today](#1-what-scheduled-processes-holds-today)
2. [Practice jobs: the shape all three share](#2-practice-jobs-the-shape-all-three-share)
3. [Recall Sync](#3-recall-sync)
4. [Statements](#4-statements)
5. [Ins Verify Batch: Create Adjustments and Change Ins History](#5-ins-verify-batch-create-adjustments-and-change-ins-history)
6. [The program's side](#6-the-programs-side)
7. [Questions for the owner](#7-questions-for-the-owner)
8. [Build plan](#8-build-plan)

## 1. What Scheduled Processes holds today

Setup > Advanced Setup > Scheduled Processes keeps rows of `scheduledprocess`: an action, Daily (Open Dental's only frequency) and a time.
Open Dental's background service ran them; Open PMS does not ship it.

| Action | Open Dental (public manual) | Open PMS today |
|---|---|---|
| Recall Sync | "Recalculate due dates for all patients based on current Recall Types"; a due date set by hand is kept | Nothing runs it. The same sync runs from the Recall Types window's Sync button (`Recalls.SynchAllPatients`); one patient's recalls are synced after each change to them (`Recalls.Synch`, 27 callers) |
| Ins Verify Batch | Verifies the patients on the Insurance Verification list at carriers trusted for real-time eligibility; options Create Adjustments, Check Deductible, Check Annual Max, Change Ins History, Change Effective Dates | The OpenPMS API's insurance check runs it at these times (INSCHECK-TIME) when the API is the eligibility clearinghouse. Create Adjustments and Change Ins History are greyed out until the API lists their features |
| Statements | "Generate and send electronic or emailed statements"; mail statements are made by staff in the Billing List; aging runs first; the Billing List's options and the Billing Defaults drive it | Nothing runs it. Open Dental's headless run is in the program (`BillingL.RunFromODService`), called only by tests |

## 2. Practice jobs: the shape all three share

The insurance check set the pattern; Recall Sync and Statements follow it:

- A workflow job type whose schedule is the practice's (`TriggerFrom` `Practice`): it runs daily at the time of each `scheduledprocess`
  row of its action, read on every scheduler pass; it never writes `scheduledprocess`. No row: no schedule, and a `NeedsPerson` alert
  naming Scheduled Processes, resolved when a time is set. Run now runs it at once.
- Its runs, items and history are the workflow's (the Workflow window), its failures alerts in the Alerts menu (ALERTS-ONE).
- The program finds it through `getCapabilities` features on `/workflow/jobs` (`RecallSync`, `Statements`), and only then says, in
  Scheduled Processes, that the API runs the row; without the feature the row keeps its "not run" line.
- One run at a time per job, kept by the API (the program's in-process guard in `SynchAllPatients` does not hold across computers).
- A run missed while the API was down is made once when it is back (Recall Sync every patient, Statements and the insurance check
  batch whoever is due, Aging as of today), never twice (common rule "Periodic work catches up after downtime", owner, 2026-12-13;
  the specification's [Catching up after downtime](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/reference/workflow-job-types.md)).

## 3. Recall Sync

**The job.** A `RecallSync` job type: for every patient with status Patient, the recalls their completed procedures call for are added
and recalculated from the current recall types: DatePrevious, DateDueCalc, DateDue (a due date set by hand is kept), DateScheduled; the
recall's status and note reset when DatePrevious changes, as Open Dental does. Rules where the program's two syncs differ:

| | Sync All (program) | One patient (program) | The API's job |
|---|---|---|---|
| Recall types | all with triggers | active only | **active only** (an inactive type is not applied) |
| Prophy/Perio switch (fork setting) | not applied | applied | **not applied**: turning the setting on never switches patients for earlier procedures, as the program documents |
| DateScheduled | set | not set (SynchScheduledApptFull does) | **set** |
| Security log | one line per batch | one per change | one run in the workflow history, with a count per change kind; the recall's own history line per changed recall |

**As specified** (specification `5c8de69`, service design `e04e8c6` `docs/recalls-area.md`): the job applies the one-patient rule
(`synchRecalls`, exactly the program's `Synch`) to every patient, without the Prophy/Perio switch, with DateScheduled; a patient with no
trigger procedure is left alone (the old Sync All gave such a patient a blank Prophy recall); `synchRecalls` sets DateScheduled too, and
`synchRecallsScheduled` covers appointment-only changes; every inserted and changed recall gets its security log line. The job is made
by the API, enabled (the owner, 2026-12-12: "Enabled, with alert (Recommended)"), paused but never deleted; the Recall Types window's
Sync runs it (`synchAllRecalls`, progress from `getRecallSynchProgress`). The Prophy/Perio switch becomes the API setting
`Recalls.SwitchProphyPerio` (the same `forksetting` row). The program routes recall writes when the API lists `RecallsArea`. The owner,
2026-12-12: Procedure Code Tools' Recall Types reset is removed ("Remove it (Recommended)": recall types are the practice's reference
data, kept as reviewed SQL); Database Maintenance's two recall repairs become API operations ("Move them to API (Recommended)").

**One writer.** `recall` already has two writers: the program (the sync, nine windows, status and merge) and the API (DateScheduled after
its appointment writes; `PUT /recalls/{RecallNum}`). An API Recall Sync next to the program's per-patient sync would be a second copy of
the recall rule. Two ways (question 1):

- **A. The recalls area moves to the API whole** (recommended). The API holds the one recall rule and is the only writer of `recall`,
  `recalltype` and `recalltrigger`. The program's 27 per-patient syncs, 11 DateScheduled updates, Recall Edit, Recalls for Patient,
  the Recall and Confirmation lists' statuses, ASAP, the Family module's recall edits, patient status and merge, and the Recall Types
  window (with its Sync button running the job) go through the API's operations, most of them specified already (`synchRecalls`,
  `setRecallStatuses`, `switchRecallType`, `/recalltypes`, `/recalltriggers`). A completed procedure stays a billing write in the
  program, so after it the program asks the API to sync that patient (`synchRecalls`). One release routes all of it, with no switch.
  The per-patient syncs are queued and sent in the background, one patient's pending requests merged into one, so a write never waits
  for the sync on the UI thread; log off waits at most 30 seconds for the queue ([performance-fixes.md](performance-fixes.md), 2.4).
- **B. The job only.** The API runs the nightly sync with its own copy of the rule; the program keeps the per-patient sync until the
  recalls area moves later. Smaller now, but two copies of the rule to keep equal, and `recall` keeps two writers.

## 4. Statements

**The job.** A `Statements` job type (the specification lists it, waiting for the billing engine) does what Open Dental's service did,
from the Billing Defaults and the Billing List's options (per clinic where set): aging first; unsent e-mail and electronic statements
from the last run deleted; statements created by the billing rules (billing types, age of account, exclusions, notes, dunning
messages, installment plans); each statement's PDF drawn and filed in the patient's documents (Statement category); e-mail statements
sent with the PDF attached; electronic statements sent to the practice's vendor (DentalXChange; Output to File, ClaimX, EDS as files);
each marked sent; failures stay unsent in the Billing List with the reason in the run. The `Aging` job type comes with it: aging is part
of a statement run and runs on its own at the automated aging time.

**The area moves whole.** Statements, statement products, e-bill accounts and aging then have one writer, the API: Billing Options,
the Billing List (send, delete, mark sent), the Statement window, the Account module's statements, receipts, invoices and limited
statements, late charges' statement products, and every aging run in the program (about 12 places) go through the API. The ledger
(procedures, payments, adjustments, claims) stays the program's billing writes, which the API reads. This is the first part of the
API's billing engine; statements and aging are not among the billing writes the 2026-11-28 decision keeps in the client.

**What the API needs that it does not have.**
- The statement's data set (Open Dental's account module for a statement: about 1,500 lines) and aging (about 900).
- The statement layout: the practice's statement sheet layouts, or the internal one, drawn to PDF (question 3). The API draws PDFs
  already (treatment plans, forms, the claim form) but has no sheet engine.
- E-mail with a PDF attachment (the API's e-mail is plain text without attachments today) and the statement e-mail's subject, body,
  fields and autograph.
- The four electronic statement vendors (about 1,400 lines; DentalXChange is an outside service, off until the practice sets it up).

**Mail statements** (question 2). Open Dental's service never mailed. Here the job can also make them: one print-ready PDF of the run's
mail statements, as the API's claim mailings do (CH-MAIL), and an alert in the Alerts menu; staff print it and mark it mailed. Or they
stay as today: staff make them in the Billing List.

Rough size: 5,000 to 6,500 lines of logic in the API, most of it the statement PDF and the account data set; the program side routes
about six windows and the aging runs. The largest package of this design.


**As specified** (specification `40a9198`, service design `4669547` `docs/statements-area.md`): feature `StatementsArea` on `/statements`;
the API is the only writer of `statement`, `statementprod`, `stmtlink`, `dunning`, `ebill`, statement documents and the stored aging. The
`Statements` and `Aging` jobs run in one billing lane (charge jobs first, then Aging, then Statements; never overlapping). Statement PDFs
are drawn by the API from the practice's sheet layouts; Print and Preview show that PDF. Mail and in-person statements go into a print
batch (an alert per batch) and are marked sent when the batch is marked printed. The Billing window's Pause becomes Cancel; the "Clear
aging lock" button retires. The owner, 2026-12-12: the e-statement vendors' sign-ins move to the API's key store and the database
columns are emptied ("Yes, to key store (Recommended)"); the program's Merge Patients goes through the API's merge, so every table keeps
one writer ("Merge through the API (Recommended)").
## 5. Ins Verify Batch: Create Adjustments and Change Ins History

Both run in the API's insurance check, only after the 271 passed (group number, plan dates, annual maximum and deductible match), and
only when the program's preference is on. Nothing changes in the program: the boxes turn on when the API lists the features
`InsBatchVerifyCreateAdjustments` and `InsBatchVerifyChangeInsHist` (built in INSCHECK-TIME).

**Change Ins History.** For each benefit line with a service date (`DTP*304`) and a category message, the plan's Insurance History row is
found (by category, then by procedure code) and its date set: a new existing-other procedure with the category's history code and its
history claim procedure, or the existing one's date moved (the rule of `createProcedureInsuranceHistory`, which the specification
declares not a billing write). The job writes these itself; no client operation is added. Future or invalid dates are skipped and
listed in the run; when several lines reach one row, the newest date is used. The patient's recalls are then synced (Insurance History
dates feed the previous date), so this feature is listed only with SP-RECALL's sync.

**Create Adjustments.** From the payer's remaining amounts (`EB*C*IND` and `EB*F*IND` with `29`) and the plan's individual deductible and
annual maximum, the benefit year's Adjustments to Insurance Benefits row is set so that the insurance used and deductible used outside
the practice's claims match the payer: used by the payer's figures, minus what the practice's own received and supplemental claim
procedures in the benefit year already count (claims not yet received are not in the payer's figures either), never below 0
(`adjustInsuranceBenefits`, which replaces the year's row; several rows in a year become one). Open Dental's batch inserts a new row
on each verification, which counts the same use again on the next verification; and a remaining-amount line without an amount is
ignored here, not read as 0. This is a billing write (claim procedures); the API writes it because otherwise it
would become work for staff (question 4).

**First, a check by the API's session:** whether the 271 answers its eligibility worker receives carry the remaining amounts and the
history dates at all. If not, the features are not listed and the boxes stay greyed out with their line.

## 6. The program's side

- **Scheduled Processes:** per row, the line says who runs it: "The OpenPMS API runs Recall Sync at these times." once its feature is
  listed, else the current "Open PMS does not run ..." line. Time of Last Run shows the job's last run, as for the insurance check.
- **Workflow Setup:** Recall Sync and Statements are practice jobs: their schedule shows read only, with the Scheduled Processes...
  button (as the insurance check).
- **Recall Types:** Sync runs the API's job now (Run now) and shows its progress from the run (with A of question 1).
- **Billing windows** route through the API (section 4); their look does not change.
- How-to: a page in [the how-to guides](../how-to/README.md) on what the API runs and where to see its runs, with the first package
  that changes a window.
- Galleries at 100% and 150% for the changed windows; tests of the routing with the fake API.

## 7. Questions for the owner

1. **Recall Sync: the recalls area moves to the API whole, or only the nightly job?** Recommended: whole (section 3, A): one recall rule,
   one writer of `recall`; the program's recall writes go through the API in one release.
2. **Mail statements: does the job make them too?** Recommended: yes, one print-ready PDF per run and an alert, as the claim mailings;
   staff print and mark them mailed. Or as Open Dental: staff make them in the Billing List.
3. **The statement's layout in the API: the practice's statement layouts, or one fixed layout?** Recommended: the practice's layouts
   (the statement sheet types drawn by the API), so a statement looks the same from the desk and from the job.
4. **Create Adjustments: the API writes the year's adjustment row to match the payer (replacing it), or as Open Dental (a new row each
   verification)?** Recommended: match the payer, replacing; Open Dental's way counts the same use twice.

The owner's answers (2026-12-12): 1 "Whole area (Recommended)"; 2 "Yes, print batch (Recommended)"; 3 "Practice's layouts
(Recommended)"; 4 "Match the payer (Recommended)". So SP-RECALL moves the recalls area whole (section 3, A).

## 8. Build plan

Packages, each a design-reviewed piece with its tests; the API's parts are written from here into the specification with a design for the
service, which its own session builds (owner, 2026-12-04). The generated client's pin moves with each, one track at a time.

| Package | Here | The API's session | Size |
|---|---|---|---|
| SP-INS: Create Adjustments, Change Ins History | spec and service design written (specification `17d7477`, service design `c2086a2`, `docs/insurance-check-writes.md`); no client operation | the 271 check, both writes; Change Ins History's feature only with SP-RECALL | small here, medium there |
| SP-RECALL: the `RecallSync` job (and, with A, the recalls area) | built: specification `5c8de69` and `192424f`, service design `e04e8c6` and `8257909` (`docs/recalls-area.md`); program: Scheduled Processes, Workflow Setup, Recall Types, every recall write routed, Database Maintenance's two repairs, Procedure Code Tools' reset removed ([port note SP-RECALL](../port-notes/SP-RECALL.md)) | the job, the recall rule, the recall operations | B: small; A: medium to large |
| SP-STMT: the `Statements` and `Aging` jobs, the statements area | spec: job types available, statement make/send operations, e-mail attachments, mailings; service design; program: billing windows and aging routed (built: [port note SP-STMT](../port-notes/SP-STMT.md), with Merge Patients through the API) | aging, the statement data set, the layout to PDF, e-mail attachments, vendors | large |

Order: SP-INS (nothing in the program), then SP-RECALL, then SP-STMT. A release routes each area on every computer, with no switch.
