# The rest of the program onto the OpenPMS API (API-MIGRATE)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: **carried out.** Every area of it is saved and read through the OpenPMS API since version 1.0; what is left out stands with each area. This is the plan as it was written on 2026-12-22. The owner, 2026-12-22: "Start the full API migration", together with
the work on the API itself and in parallel as far as possible ([owner-questions.md](../decisions/owner-questions.md#the-full-api-migration-2026-12-22)).
It carries out sections 5 and 8 of the [API mode's design](openpms-api-mode.md) ("Table moves"). Nothing here is deployed or released by itself.

## 1. The end

1. **Writes.** Every table of the practice database has one writer, the OpenPMS API.
2. **Reads.** Then the program reads through the API too, so a workstation holds a certificate and no database account.

Writes are built first, area by area; reads follow once the areas they join are all served (section 7). **Both come to practices in one release** (owner, 2026-12-27: "Wait for everything"): until then every
area lands switched off and is tested in [the trial](api-trial.md).

## 2. Where it stands

Counted on 2026-12-22, `e91c561c7`, in the program's source (generated writer calls and SQL that inserts, updates or deletes; conversion and migration code left out),
against the specification `fdd89c4` and the service's code `f506c03`:

| | |
|---|---|
| Tables the program writes itself | 407 (about 1,250 writer calls and 1,990 SQL statements, default lists included) |
| Operations specified / served by the service | 2,132 / 703 |
| Tables in the new database, all MyISAM | 472 |
| Areas already routed | maintenance, e-mail, communication opt-outs, recalls, statements and aging, Merge Patients, claims |

The counts include tables of routed areas (their direct code stays for the tests and, for claims, for Legacy Open Dental claims) and tables of
features that were removed. The specification has a resource for nearly every other table; most of the missing work is the service's
operations, the program's routing, and the rules that live in the program's code today.

## 3. Rules

Those of the common rules and the API mode's design; what they mean here:

- **An area moves whole**, with one writer per table, and **keeps the program's logic**: each difference is a recorded bug fix the owner accepts, and
  each area is reviewed step by step against the program's code before the service lists its feature.
- **`main` stays releasable.** An area's routing lands switched off: it is an `ApiArea` that is not in `ApiRouting.AreasOfRelease`. One small change adds it,
  with its schema step, when the service serves the whole area. A release can be cut from `main` on any day without a half-moved area. Which areas go on only together, the program checks itself
  ([api-reads.md](api-reads.md#11-order-and-packages)).
- **One save, one call.** What the program saves together (a window's OK, Set Complete) becomes one operation of the API. The tables are MyISAM and roll nothing back, so the API
  makes every check before its first statement, holds a lock for the record, writes in the program's order, and is safe to repeat after a failure (Idempotency-Key). A window's
  save is never split into a chain of calls that can stop half way.
- **A list saved whole is one operation.** Where the program saves a list by comparing old and new (`Crud.Sync`, 55 calls), the API replaces the list in one call with If-Match, never row by row.
- **No setting per area** (owner, 2026-12-05): an area switches with its release. Claims alone have one, for who sends them
  ([legacy-claims-sending.md](legacy-claims-sending.md)): it is built before the first group that writes estimates is switched on.
- **While two areas of one save have not both moved**, the save makes the API's call first and its own writes after it, and says what was not saved; the design of the second area
  replaces both with one operation.
- **The API writes the security log** of what it does, as the program words it, and checks the permission; the program only hides what a user cannot do.
- **Someone else's change is never overwritten:** If-Match on every update; a refusal reloads with a message (owner, 2026-11-29: "Refuse with a message", [owner-questions.md](../decisions/owner-questions.md)).
- **Signals become events.** Another workstation learns of a change from the API's events. Until every area has moved, the API also writes the program's refresh signals, as it does today.
- **Tables of removed features** get no API: their dead writers are listed and left unreachable or removed, never moved.

## 4. Shared groundwork (F0), first

Every track depends on these, so they are built once:

| Piece | What | Where |
|---|---|---|
| F0-1 | **The list of direct writers, held by a test.** Every table the program still writes itself, with its area; a new direct writer of a moved table fails, and the list only gets shorter. It shows the migration's progress. **Built** (`tests/ProjectFileTests/DirectWriterTests.cs`, `DirectWriters.tsv`: 409 tables) | program |
| F0-2 | **Areas that land switched off**: the area known to the routing, its tests run against the stand-in API, the program unchanged. **Nothing to build:** `ApiRouting.IsRouted` answers false for an area outside `AreasInThisBuild`, as for claims | program |
| F0-3 | **Generated adapters for plain rows.** The specification's core schemas come from the program's table classes, so the mapping between a row and its API type (dates, colours, enums, empty values), and list, create, update and delete, are generated for each table and tested by one round trip per field: one table-driven adapter ([api-rows.md](api-rows.md)) | program |
| F0-4 | **The same on the service:** plain resources served from the catalog by one layer (permission, If-Match, checks, security log, events, refresh signals), with a hook where a table has a rule | service, its own design (`docs/core-writes.md` there), whose section 4 is the contract with F0-3 |

## 5. The areas

Each row is one track: one design, one area feature, one subagent in its own worktree. The order was agreed with the service's session, which builds three areas at a time.

| Wave | Track | Area | Tables, in short | Hard part |
|---|---|---|---|---|
| 1 | M-A | **Setup lists** | definitions, sites, ZIP codes, display fields, practice lists, letters, translations, automation, certifications, equipment, HL7 setup, program links, wiki, quick paste, auto notes, chart and mount layouts | many small tables; lists saved whole; credentials stay out of answers |
| 1 | M-B | **Procedures** | procedures, their notes, group notes, codes, code groups, multi-visit groups, orthodontic cases | completing a procedure touches estimates, recalls, supplies and claims in one save; appointments, chart, treatment plans and the ledger all wait for it |
| 1 | M-C | **Patients and family** | patients, notes, fields, race, restrictions, guardians, family moves, employers, addresses, referrals, popups | Edit Patient's one OK across many tables; family moves reach the ledger |
| 2 | M-D | **Appointments and schedule** | appointments, fields, types, rules, views, planned appointments, ASAP, schedules, blockouts, operatories, lab cases | double booking; Set Complete |
| 2 | M-E | **Treatment plans** | treatment plans, their procedures and attachments | signed and saved plans must not change |
| 2 | M-F | **Insurance setup and fees** | carriers, plans, subscribers, coverage, benefits, categories, discount plans, fee schedules, fees, blue book, verification | a shared plan changed for one patient; estimates follow each change |
| 3 | M-G | **Chart and clinical** | problems, allergies, medications, prescriptions, vitals, perio, tooth chart marks, orthodontic chart, EHR, labs, screening, dental school | many small tables; the EHR's measures read them |
| 3 | M-H | **Images, sheets and forms** | documents, mounts, drawings, devices, sheets, eForms and their layouts, chart letters | files and rows kept together; captured X-rays never lost when the API is away |
| 3 | M-I | **Tasks, commlog and alerts** | tasks, lists, notes, subscriptions, history, commlog, alerts, staff messages | unread marks and pop-ups at the speed of today's |
| 4 | M-J | **The ledger** | payments, splits, adjustments, payment plans, deposits, repeating charges, saved cards | income transfer rules; card payments made at the desk stay the program's and are recorded through the API |
| 4 | M-K | **Security and practice** | users, groups, their permissions, providers, clinics, computers, the security log | late on purpose: a mistake here locks people out |
| 4 | M-L | **Accounting, time clock and supplies** | accounts, transactions, reconciling, employees, clock events, pay periods, time cards, inventory | pay periods and rounding as today |

Inventories and designs, as each is ready: setup lists, [part 1](api-setup-lists-1.md) and [part 2](api-setup-lists-2.md) (M-A); [procedures](api-procedures.md) (M-B); [patients and family](api-patients.md) (M-C);
[appointments and schedule](api-appointments.md) (M-D); [treatment plans](api-treatment-plans.md) (M-E); [insurance setup and fees](api-insurance-setup.md) (M-F); [chart and clinical](api-chart-clinical.md) (M-G); [images, sheets and forms](api-images-forms.md) (M-H); [tasks, commlog and alerts](api-tasks-commlog.md) (M-I); [the ledger](api-ledger.md) (M-J); [users, permissions, providers and clinics](api-security-practice.md) (M-K), with [the preferences](api-preferences.md);
[accounting, time clock and supplies](api-accounting-time-supplies.md) (M-L).
Accounting is switched on together with deposits and payments, supplies with the procedures or before them, the time clock by itself.
Patients and family is switched on with the chart's area or after it: a sheet or an eForm that is imported changes both, and is one save with one line in the Audit Trail then.
The chart is switched on with procedures or after them, never before: completing a procedure writes tooth marks and the default encounter. Alone, the chart would send that encounter as a save of its own, after the procedure is stored,
and with the Chart Module permission, which not everybody who completes a visit has; with procedures it is part of their save. It also needs e-mail, which is routed in every build already
([MA-ROUTE-CHART](../port-notes/MA-ROUTE-CHART.md#before-the-area-is-switched-on)).
HL7 messages write the tables of most of these areas, so they have a design of their own: [HL7 messages](api-hl7.md). Its first step lets the areas be switched on at practices without HL7.

**What the inventories changed:** M-B, M-D and M-E write each other's rows in ordinary use (reading the Treatment Plan module brings the plans in step with the procedures; moving an appointment re-dates its procedures), and cloning
or adding a whole family writes coverage. So M-B, M-D and M-E are switched on in one release, and M-C with M-F in one. They are still built and reviewed one by one.
M-B needs M-A, M-C and M-F in the same release or before it too: a discount plan's change, the write-off update of all patients and the merges of billing types and referral sources write procedures.
`ApiAreaTests.Procedures_IsNotSwitchedOnWithoutTheAreasThatWriteProcedures` holds this.
M-I (tasks, commlogs, alerts) is switched on with M-C or after it: Add Family and the referral sources write commlogs in one step with the patients area's rows.

`preference` is one table with many owners: each key moves with the area whose behaviour it sets, and what is left moves with M-K. The security log is written by the API for what the API does from the
first area on.

M-B and M-J replace the specification's rule that billing writes stay in the client until the API has a billing engine: the engine exists since statements, billing charges and claims moved.

## 6. Order

F0 comes first on both sides, with wave 1's inventories beside it, as they only read the program. A wave is an order for the shared parts, not a wait: the next inventories start as soon as
someone is free, so the service always has the next area ready, and a track starts building once its design is reviewed and what it needs is on `main`. The specification's catalog, `operations.txt`
and the generated client are changed by one track at a time; the next rebases first. Gates hold the machine-wide lock. Reads come last (section 7).

**Each track's steps:** the inventory of every writer and its exact rule; the specification's changes; the design for the service (in its repository's words); the service
builds while the program's routing is built against the stand-in API; the step-by-step review; the feature listed; the area switched on in a release.

**Each inventory gives, per table:** every writer, by file and method, and what calls it; whether it saves a row or a whole list; the permission and its date limit; the security log's text; the refresh
signal (`InvalidType`); the in-use checks on delete and their words; the linked rows; what else it sets off (HL7, a link to another program). **Each design adds:** the operations, one per save; what is
checked and in what words; what another workstation sees and when; what staff see when the API is away; what stays direct and why; the tests; the questions only the owner can answer.

## 7. Reads

Designed in [api-reads.md](api-reads.md) (2026-12-27, with the owner's answers and the plan for building); pieces of its groundwork and of the lists in memory are built and switched off, and no screen uses them yet. In short:

- At the end a workstation has a certificate and no database account (owner, 2026-12-26: "We want no db access from the program").
- One typed operation answers one screen in one call, with its figures; plain rows and lists go through the adapter of [API-ROWS](api-rows.md); the lists kept in memory come in one call and are followed by events. No operation takes SQL.
- Every screen is as fast as today or faster, by a budget that a test checks. The answer to a save brings the screen's new state, and other computers show it within two seconds.
- 1,357 of the program's 2,903 reading methods answer a window and need this ([the inventory](api-reads.tsv), made by `tools/read_inventory.py`).
- Ten packages (RD-0 to RD-9), each switched off until the one release: the groundwork, the lists in memory, then area by area, reports, and signing in last.
- User Query and report files end, each computer keeps a copy of the schedule for the time the API is away, backups and repairs move to the server, and people sign in to the program, never to the API, with their Windows account only
  ([the owner's answers](api-reads.md#12-the-owners-answers)).

## 8. Checks

- F0-1's list, on every run.
- `GrantablePermissionTests`: every permission the program checks can be given in the Security window; the specification checks its own the same way.
- Per area: every writer has a route; with the area on, any direct database write of its tables fails the test; every field maps both ways; the refusals in the program's words.
- The service's own tests per area, on a synthetic database, and the program's rule tests run against both where they can.
- **Parity** (owner, 2026-12-23: "We want pairty for area move to API, unless it's a bug in the program"): a routed area does what the program does, to the staff and in the database: the same rows, amounts, dates, log lines,
  permissions, questions and texts. Each difference found has one of three verdicts in the area's port note: **a bug of the program** that the move fixes (named, with its number in the design's section 9), **a decision of the
  owner** (linked), or **to close**, by the API or by the program. "Different when routed" without a verdict is not one. An area with a row "to close" is not switched on.

  Compared with the service at `c591d7e` on 2026-12-23, difference by difference, and what was to close by the API again with its code at `842ec40dd` and `527b3abb` on 2026-12-24; every area but the ledger was read again at `b716e25c`, 2026-12-25 (read, not run). The table is of that day: **what it counts as to close by the API is closed, in every area (read in the service's code, 2026-12-29)**, and each row of the port notes says so:

  | Area | Differences | Bugs of the program | The owner's | To close by the API | To close by the program |
  |---|---|---|---|---|---|
  | [Setup lists](../port-notes/MA-ROUTE-1.md#parity) | 17 | 9 | 5 | 3 | 0 |
  | [Procedures](../port-notes/MA-ROUTE-PROC.md#parity) | 23 | 9 | 7 | 7 | 0 |
  | [Patients and family](../port-notes/MA-ROUTE-PAT.md#parity) | 16 | 10 | 5 | 1 | 0 |
  | [Appointments and schedule](../port-notes/MA-ROUTE-APPT.md#parity) | 17 | 11 | 3 | 3 | 0 |
  | [Treatment plans](../port-notes/MA-ROUTE-TP.md#every-difference-from-the-program) | 16 | 9 | 4 | 3 | 0 |
  | [Insurance setup and fees](../port-notes/MA-ROUTE-INS.md#parity) | 17 | 11 | 6 | 0 | 0 |
  | [Chart and clinical](../port-notes/MA-ROUTE-CHART.md#every-difference-from-the-program) | 49 | 28 | 8 | 13 | 0 |
  | [Tasks, commlogs and alerts](../port-notes/MA-ROUTE-TASKS.md#parity) | 31 | 20 | 5 | 6 | 0 |
  | [Accounting, time clock and supplies](../port-notes/MA-ROUTE-ACCT.md#parity) | 31 | 18 | 4 | 9 | 0 |
  | [The ledger](../port-notes/MA-ROUTE-LEDGER.md#every-difference-from-the-program), by the specification `8bd0e09`, which closed eleven; read in the service on 2026-12-25 | 30 | 10 | 6 | 14 | 0 |
  | [The practice's settings](../port-notes/MA-ROUTE-PREFS.md#parity) | 6 | 5 | 1 | 0 | 0 |
  | [Users, permissions, providers and clinics](../port-notes/MA-ROUTE-SECURITY.md#parity), by the specifications `fa5e3f7` and `07fadf5` (not served yet) | 27 | 14 | 9 | 4 | 0 |

  An area's feature that the service does not list yet is counted for setup lists and patients, whose tables have a row for it; none of the areas is listed at `b716e25c`.
  Three of those to close by the API wait for the program's next release, whose tables they need: auto notes (setup lists), the group note on arrival (appointments) and a lingual Class V (procedures; treatment plans count it too).
  What is to be tried on a test system before setup lists are switched on is in [its port note](../port-notes/MA-ROUTE-1.md#before-the-area-is-switched-on).

  No difference is left to close by the program. What it still has to build, which is no row of the table because the save is not routed yet or waits for the service (read through all port notes on 2026-12-24):

  | Area | What | What it needs |
  |---|---|---|
  | [The ledger](../port-notes/MA-ROUTE-LEDGER.md#not-routed) | the window of card transactions | [its design](card-transactions-window.md) is there; the window is to be built |
  | [Users, permissions, providers and clinics](../port-notes/MA-ROUTE-SECURITY.md#not-routed-and-why) | the Central Manager's push (`applyCentralSecurity`) | its operation's specification |
  | [Insurance setup](../port-notes/MA-ROUTE-INS.md#not-routed-and-why), [patients](../port-notes/MA-ROUTE-PAT.md#not-routed-and-why) | the marked direct blocks (`KeepDirect`: the 834 import while one of the two is on, a plan taken off appointments) | nothing: they end when the two are switched on together |

- Before an area is switched on: the step-by-step review, and the program against the real service on a scratch database ([api-trial.md](api-trial.md), design).

## 9. For the owner

None of these stops the designs. Each track's design adds its own.

1. **When the API is away.** As areas move, more of the program waits for the API; at the end all of it does. The rule stays that a moved area is unavailable, not written directly.
   Two places may need more: X-rays being captured (kept on the computer and filed when it is back, as M-H will design) and the day's schedule ([a copy for reading](api-reads.md#6-when-the-api-is-away); owner, 2026-12-27: "Schedule copy").
2. **User Query**: decided (owner, 2026-12-27): it ends, with all saved queries and report files ([api-reads.md](api-reads.md#91-user-query-and-report-files-end)).
3. **Signatures sealed by the API** as M-B, M-E, M-H and M-J move (roadmap, "Remove security by obscurity", item 7): decided (owner, 2026-12-22): yes.
