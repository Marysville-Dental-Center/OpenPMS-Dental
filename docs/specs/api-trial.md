# The trial of the switched-off areas against the real OpenPMS API (API-TRIAL, design)

Status (2026-12-25): design, nothing built. It is the last check of the [migration plan](api-migration.md#8-checks) before an area is switched on: "the program against the real service on a scratch database".

## 1. Goal

The same action is done twice from the same start: by the program itself (**direct**) on database **A**, and through the OpenPMS API (**routed**) on database **B**. Then the two databases are compared, row by row, and so is
what staff would have been told. Each difference is one that a parity table already explains, or the trial fails.

The tests' stand-in cannot show this: it answers what we think the service answers. The parity tables were made by reading the service's code, not by running it.

Not part of it: speed, load, vendors' test accounts and signature pads (their lists stay in the port notes, "To try against the real service"), and any practice's data.

## 2. What the trial runs on

The API's repository keeps the kit: the service on the developer's own computer, a MariaDB of its own on another port than the tests' one, a reset of everything to the start in seconds, and the service's log. This repository keeps
the start (`tools/ApiTrial/`): `db/init/new-database.sql` at a commit given as a parameter, made-up patients, users and permissions, and old kinds of rows (zero dates, NULL texts, numbers that point nowhere, amounts with many
decimals, old signatures).

| | Database A | Database B |
|---|---|---|
| Written by | the program, direct | the service, and the program for what is not routed |
| Seen by the service | never | yes |
| Marks | `openpms_trial_start` (`SchemaCommit`, `Seed`, `MadeOn`), `openpms_trial_mark` (added by the kit) | the same, with the same values |

The harness is a new test project, `tests/ApiTrialTests`. It runs only when `OPMS_API_TRIAL` names the kit's settings file (addresses, database names, the trial user of the database, the trial's certificate). The file and its
keys are never in a repository.

## 3. Two processes, one script

Each side has a process of its own, started with the tests' `TestProbeHost`: one direct on A, one routed on B. The program keeps much in static memory (caches, ETags, kept saves, the signed-in user), so two sides in one process
would meet. Both get the same commands: *arrange*, *act*, *say*. Nothing but the routing differs.

An action, written once, in a list per area:

| Part | What |
|---|---|
| Area and name | `Procedures`, "Set Complete, with an estimate and a recall" |
| Parity rows | those it is expected to meet (may be empty) |
| User and permission | who does it, and the permission the window asks before |
| Arrange | makes the rows it needs, **direct on both sides**, so both have the same start |
| Between (seldom) | what somebody else changes after the window has read its rows, the same on both sides |
| Act | calls the business method or presses the window's button |

An action on an existing row runs once for each old kind of row the start has in that table: a save of one field must leave all others as they were.

**One action after the other, without a reset between them.** After each action both sides are compared; when they agree (allowed differences included), the next one starts from there. After a difference that is not allowed the kit
resets both, so one fault does not make the next ones fail. Each area starts from a reset.

## 4. The comparison

### 4.1 What changed

1. After an action the harness waits until both sides are quiet: the program's own background saves are done (`BackgroundSaves`, `RecallSyncs`), and the service has no work left from the request (section 11).
2. `CHECKSUM TABLE` over all tables finds those that changed. Only these are read, and compared with their rows before: added, changed, deleted, for A and for B.
3. The changes of A are matched with the changes of B; whole tables are compared once at the end of each area, so nothing is missed.

### 4.2 New keys

A row added on both sides may have another number. Added rows of a table are paired by their content, without the key and with the keys already paired replaced; what is left is paired in the order of the keys. A pair is kept
until the next reset. It explains a difference **only in a column that points to that table**. Which column points where comes from the table classes ("FK to ..."), and from a list of our own for the others: `securitylog.FKey` and
`signalod.FKey` by their type, and numbers inside texts (a log line that names a claim). A column in neither is compared as it is. Keys in another order are no difference.

### 4.3 Values

| Value | Rule |
|---|---|
| Time of the write (a list of columns: `SecDateTEdit`, `LogDateTime` ...) | both sides set it, or neither; each within the action's start and end, with 5 seconds either way |
| Any other date or time | equal; a zero date, NULL and an empty text are three values |
| Text | equal byte by byte, line ends too |
| Amount | equal as stored; a difference below 0.000001 is shown as "rounding" and needs its reason as any other |
| Signature | not compared as text: each side's is opened by the program and must be valid; `SigIsTopaz` and the signer are compared |
| Random values (GUIDs) | set on both sides; the same value everywhere it is used |

**The list of write times is measured, not guessed:** the harness first runs every action direct on A *and* direct on B. What differs then is time or chance, and goes into the list by name. Anything else is a fault of the harness.

### 4.4 Beside the rows

- **Signals.** `signalod` is compared alone, as the set of what other computers would hear: type, kind of key, key (paired), and message. Order, repeats and numbers do not count.
- **Audit Trail.** `securitylog` line by line in order: permission, user, patient, key, words, computer, source, and the date the permission is checked against. The words are compared in English, as the API writes them.
- **HL7.** `hl7msg` rows, with the message's own time and control ID left out. A second start has an HL7 interface switched on; appointments, procedures and patients run on it too.
- **What staff see.** The answer of the call, the object as it is in memory afterwards (its key, its status), and each message or question in order, with its words and buttons.
- **The files** of the A to Z folder, where an area writes them (images, treatment plans as PDF): which there are, their folder and size.

The two marks are left out. Tables of the service's own database are not read. Tables that only the API fills in the practice database are allowed differences by name.

### 4.5 Allowed differences

`tests/ApiTrialTests/Allowed/<area>.tsv`: action, table, column (or message, signal, log line), what is allowed, and the parity row. Tests hold it together with the port notes, without the service:

- the parity row exists, and its verdict is BUG or OWNER. A row "to close" allows nothing: the action fails until it is closed;
- an entry whose difference did not happen fails as well: either the API or the table is out of date;
- a new difference is never put on the list by the person who found it alone: it first gets its row and its verdict, as [the plan](api-migration.md#8-checks) asks.

The rows of the tables without numbers (treatment plans, chart, accounting, settings) get numbers first.

A difference is reported with area, action, table, column, both values, and each request of the action: operation, status and request ID, which finds it in the service's log. The harness reads the IDs in a handler of its own
around the HTTP client, so nothing changes in the program.

### 4.6 What is the API's already

In every build recalls, statements, e-mail, opt-outs, merging patients and some maintenance go through the API; the program has no recall rule of its own any more. On A there is no service, so a completed procedure makes no recall
there. In the first round `recall` and what follows from it are not compared with A: actions that lead to one say which recalls B must have. If that is not enough, the kit gets a second service on A with only the areas of
today's build; then A is exactly what practices run now.

## 5. Where the actions come from

`tests/OpenPmsApiTests` has about 1,300 tests of routed areas, 658 of them in the first eight. **None can run against a real address by a switch alone:** they have no database, their objects have made-up keys, and the answers are
served by hand; they check what is *sent*. They stay as they are. They remain the place for refusals, lost answers and bad answers (about a third), which a real service cannot be made to give on demand.

What can be used again:

| Source | Used for |
|---|---|
| About 275 tests of the first eight areas that only call a save and look at the request | the list of actions: which method, which cases |
| The tests on a database (`B*Tests`, `M2*Tests`, about 40 projects) and `UnitTestsCore` (`PatientT`, `ProcedureT` ...) | arranging rows, and cases whose result is known |
| The parity tables | at least one action for each BUG and OWNER row that a run can show |
| The port notes' "To try against the real service" | the windows and the program itself (section 8) |

So: one harness, a list of actions per area, each written once and run on both sides. No copies of tests, and no second version of the 658.

**When an area is complete is counted, not felt.** The harness writes down each operation it called. An area passes only when every operation the area needs (`ApiRouting.GetOperationIds`, about 300 in the seven
areas after setup lists) was called by an action that changed a row, or is on a short list with its reason (a vendor's account is needed). A new operation without an action fails.

## 6. Areas on, for the trial only

`ApiRouting.AreasInThisBuild` stays as it is. The routed process sets `ApiRouting.FuncIsRoutedOverride`, which exists for tests and is null in the program; the direct process sets it to "none". There is **no** setting, file,
environment variable or command-line switch in the program for it, and the trial adds none: a new test fails when any file outside `tests/`, `UnitTests/` and `tools/` assigns it.

The override skips the check whether the server serves the area, so the harness makes it itself, before anything else: `ApiRouting.IsAreaServed` with the capabilities of the trial's service. An area that is not served is
reported as not run, with the operations that are missing.

Which areas are on together follows the plan, not the area under test: procedures, appointments and treatment plans in one group; patients, insurance and chart in the next; then tasks; each group with those before it.
An area alone, which no practice will ever have, would find faults nobody can meet.

On the service's side the areas are on by a setting that only a trial database makes valid.

## 7. The same clock, user, clinic and permissions

- **Clock.** Both sides use the real time. Program and service cannot be given a false one together: the program asks the computer in some 2,000 places and the database in others. The harness compares three clocks first (this
  computer, the trial's MariaDB, the service's answer) and does not start when they are more than 2 seconds or a time zone apart; Linux under Windows can fall behind after sleep. The two sides act at the same moment. No action
  starts within two minutes of midnight. Actions use days counted from today, never fixed dates.
- **User, clinic, computer.** Both sides set the same `Security.CurUser`, clinic and computer name. The routed side opens its session with them (`ApiSession.Open`), with the trial's certificate, as the program does after sign-in.
- **Permissions** are rows of the start, the same on both sides. The start has at least an administrator, someone at the front desk, someone without the permission, and someone with a limit in days.
- **What a user may not do.** In the program the window asks, not the save. So before each action the harness asks `Security.IsAuthorized` on both sides, as the window does. If the answer is no, the direct side does nothing;
  the routed side sends the request **all the same**, which must be refused and change no row. Every action that needs a permission runs once so, for every permission it needs.
- **Settings of the computer** (culture en-US, time zone) are the same; a second short run uses a clinic with another setting set.

## 8. Three steps

| Step | What acts | What it adds |
|---|---|---|
| 1. Saves | the business methods, no window | rows, signals, log, HL7, answers. Most of the faults, at little cost |
| 2. Windows | real windows in both processes: open, fill in, press OK | what the window reads and sends beside the row, its questions and texts, whether it stays open. By the rig of `ODOPTSTests` (`AccessRig`) and `BPROCTests` (`WindowRig`), made one in `tests/Shared` |
| 3. The program | the built program on database B, started and driven as `WindowChecksTests` does, two of them for two computers | sign-in, modules, refresh and pop-ups on the other computer, the service stopped and started again |

Step 2 has a list too: each window and button of the port note's table "Method or window routed". In step 3 the areas are switched on from outside, by the start-up hook the window checks use already, so the program on disk is the one of
the build. Step 3 needs the trial's certificate in this computer's store, which a person installs; steps 1 and 2 read it from the kit's file.

An area is switched on only after its steps 1 and 2 and its part of step 3. What needs a signature pad or a vendor's account is done by hand on the same databases and written down with the area.

## 9. The order

1. **The harness by itself**, without the service: direct against direct on two scratch databases of the tests' MariaDB (section 4.3), and made-up differences, each of which it must find. This can start now.
2. Step 1 for the areas the service serves in full: procedures, patients, appointments, treatment plans, insurance, chart, tasks; then time clock, supplies, accounting, settings.
3. Setup lists, images and forms when the service serves the rest of their operations; the ledger, and deposits with accounting, after that.
4. Step 2 follows area by area as soon as step 1 of the area passes; step 3 once per group.

A difference is a fault of the API (reported to it with action and request ID), of the program (fixed here, with a test) or of the harness. The area's port note gets a line for each pass: the date, both commits, how many
actions ran, and what was not run.

## 10. When it does not run, and what it refuses

**Skipped** (inconclusive, never passed), with the reason in the result: `OPMS_API_TRIAL` is not set; the service or its database does not answer; an area is not served. The run's last line says "API trial: NOT RUN" or gives the
counts, and the runner shows it, so that a skipped trial is not taken for a good one.

**Refused** (failed, before the first write, and again after each reset):

- an address that is not this computer's: the name must lead only to loopback addresses, for the API and for both databases;
- a database without both marks, or with different ones on A and B, or on the port of the tests' MariaDB (but for the harness by itself, which makes its own scratch databases);
- a service that is not on B: it must name the mark of its database (section 11). Otherwise something else on this computer might be written to;
- a start in which an outside connection is on (e-mail, texting, cards, claims, e-prescribing, HL7 folders outside the trial's).

The check is one class, used by both processes and by the connection they get, so no action can go round it; its tests need no service. The trial changes nothing in the program's own connection rules.

What it leaves: the kit's databases are reset at the end; the results go into a folder outside the repository; both processes end with the run. All data is made up.

## 11. What the kit has to give

1. Reset of A and B together, with the service's own database and caches, and a sign when it is ready again.
2. The mark of the service's database in an answer of the service.
3. A way to know that nothing is left to do from earlier requests, and scheduled jobs that run only when asked.
4. What the service keeps in memory (settings, permissions, definitions), and how it is told of a row that was arranged directly.
5. The old kinds of rows by name, so an action can ask for "a procedure with a zero date".
6. A certificate for the client as a file, and one for the service that is valid for `localhost`.

## 12. To decide

- **Recalls on A** (4.6): recommended is to start without a second service.
- **Which run counts:** recommended is that a pass counts for the service's and the program's commit it names, and that the areas of a release are run once more on that release's commit.
