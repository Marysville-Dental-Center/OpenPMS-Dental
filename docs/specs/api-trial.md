# The trial of the switched-off areas against the real OpenPMS API (API-TRIAL, design)

Status (2026-12-26): the harness is built and runs, by itself and against the service ([port note](../port-notes/API-TRIAL.md); [README](../../tests/ApiTrialTests/README.md): how to run it and add an action); the actions follow in the order of section 9, and the
runs against the service when it is there. It is the last check of the [migration plan](api-migration.md#8-checks) before an area is switched on: "the program against the real service on a scratch database".

## 1. Goal

The same action is done twice from the same start: by the program itself (**direct**) on database **A**, and through the OpenPMS API (**routed**) on database **B**. Then the two databases are compared, row by row, and so is
what staff would have been told. Each difference is one that a parity table already explains, or the trial fails.

Reads change nothing and are compared in another way, both ways on database B in one process: [READS-G10](../port-notes/READS-G10.md).

The tests' stand-in cannot show this: it answers what we think the service answers. The parity tables were made by reading the service's code, not by running it.

Not part of it: speed, load, vendors' test accounts and signature pads (their lists stay in the port notes, "To try against the real service"), and any practice's data.

## 2. What the trial runs on

The API's repository keeps the kit: the service on the developer's own computer, a MariaDB of its own on another port than the tests' one, one reset for all databases (section 11), and the service's log. This repository keeps
the start (`tools/ApiTrial/`): `db/init/new-database.sql` at a commit given as a parameter, made-up patients, users and permissions, and old kinds of rows (zero dates, NULL texts, numbers that point nowhere, amounts with many
decimals, old signatures). The harness switches the export of summaries on in both, never due while a run lasts, so that the list of the patients to export is compared too.

| | Database A | Database B |
|---|---|---|
| Written by | the program, direct | the service, and the program for what is not routed |
| Seen by the service | never | yes |
| Start | `openpms_trial_start` (`SchemaCommit`, `Seed`, `MadeOn`) | the same values |
| Mark | `openpms_trial_mark`, added by the kit | another one, on purpose: a client of one database cannot write to the other unnoticed |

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
resets both, so one fault does not make the next ones fail. Each area starts from a reset, and so do its actions on old rows, which come last: an action before them may have deleted one.

## 4. The comparison

### 4.1 What changed

1. After an action the harness waits until both sides are quiet: the program's own background saves are done (`BackgroundSaves`, `RecallSyncs`), and the service has no work left from the request (section 11).
2. `CHECKSUM TABLE` over all tables finds those that changed. Only these are read, and compared with their rows before: added, changed, deleted, for A and for B.
3. Before the next action begins it looks once more: what a job or the service wrote after its answer is reported for the action before.
4. The changes of A are matched with the changes of B; whole tables are compared once at the end of each area, so nothing is missed.

### 4.2 New keys

A row added on both sides may have another number. Added rows of a table are paired by their content, without the key and with the keys already paired replaced; what is left is paired in the order of the keys. A pair is kept
until the next reset. It explains a difference **only in a column that points to that table**. Which column points where comes from the table classes ("FK to ..."), and from a list of our own for the others: `securitylog.FKey` and
`signalod.FKey` by their type, and numbers inside texts (a log line that names a claim). A column in neither is compared as it is. Keys in another order are no difference.

**A list written again.** Many lists are saved by deleting their rows and writing them again. A row that is then as it was, in every column but its own number, is the row that the other side left alone, when no column of any table can hold its
number. The result has a note of it.

**B's new rows get numbers far from A's**, another range for each table (`KeyNumbers`): with the same new number on both sides a wrong key would look right. The harness numbers B so after each reset, the kit's too, and does not start when the two
are not apart. On A only the tables that share a column of keys (a Reference with several tables) get ranges of their own, above every key of the start: else a new row of one of them could have the number of an old row of the other.

### 4.3 Values

| Value | Rule |
|---|---|
| Time of the write (a list of columns: `SecDateTEdit`, `LogDateTime` ...) | both sides write it, or neither: a time that only one side changed is a difference, whatever it says. Each within the action's start and end, with 5 seconds either way; or both the minute of the write, without seconds, as a window saves the time it shows; or so on the same other day (a reminder's next day has the time of now); or both copied from times that an action before wrote |
| Any other date or time | equal; a zero date, NULL and an empty text are three values |
| Text | equal byte by byte, line ends too |
| Amount | equal as stored; a difference below 0.000001 is shown as "rounding" and needs its reason as any other |
| Signature (notes, treatment plans and pictures) | not compared as text, since the time is in it, encrypted: each side's is opened by the program's own check, with the text the program signs, made from the row as that side stored it. It is valid on both sides or on neither, of the same person, and of the time of the write; `SigIsTopaz` and the signer are compared as any column |
| Random values (GUIDs) | set on both sides; the same value everywhere it is used |

**The list of write times is measured, not guessed:** the harness first runs every action direct on A *and* direct on B. What differs then is time or chance, and goes into the list by name. Anything else is a fault of the harness.

### 4.4 Beside the rows

- **Signals.** `signalod` is compared alone, as the set of what other computers would hear: type, kind of key, key (paired), and message. Order, repeats and numbers do not count.
- **Audit Trail.** `securitylog` line by line in order: permission, user, patient, key, words, computer, source, and the date the permission is checked against. The words are compared in English, as the API writes them.
- **HL7.** `hl7msg` rows, with the message's own time and control ID left out. A second start has an HL7 interface switched on; appointments, procedures and patients run on it too.
- **What staff see.** The answer of the call, the object as it is in memory afterwards (its key, its status), and each message or question in order, with its words and buttons.
- **The files** of the A to Z folder. Each side has a folder of its own, and names its files as it likes, so a file has its partner through the row that names it (`document`, `eobattach`, `ehramendment`, `claimattach`, `emailattach`): it must be there on both sides with the same bytes and the same ending, and named by as many rows. A DICOM file is compared without its own number, its study's number and the time it was made, which differ at each save. A PDF is never the same bytes twice (it has the time it was made and a number of its own): it is compared by its pages, their size, the number of things drawn on each, and the text, in which the time of the write and the keys of new rows may differ. Where only the numbers of things drawn differ, the difference names these instead of the bytes. A file that no row names is a difference when only one side has it. A routed area writes files through the API alone, while the program still reads them: a file changed by an action that asked the API to save nothing is a difference. The program's thumbnails do not count.

The trial's own tables (`openpms_trial_...`) are left out. Tables of the service's own database are not read. Tables that only the API fills in the practice database are allowed differences by name.

A new row of `language` that one side has alone is a note, not a difference: in every language but American English the program stores each text the first time a window shows it (`Lans.ConvertString`), and a routed program sends it to the API afterwards. A text that is changed or deleted is compared. The rule names this one table (`Comparer.DictAddedAloneLeftOut`).

**A list that one side deletes and writes again** (the fields of a claim form) has new keys there. A row that is again as it was is the row the other side has under the old key, by its content and, of rows that say the same, by its place in the list; what the other side changed in it is compared. A row that came back as another one is reported as deleted and added.

### 4.5 Allowed differences

`tests/ApiTrialTests/Allowed/<area>.tsv`: action, table, column (or message, signal, log line), what is allowed, and the parity row. In the column and the two values `*` is any text and `#` any digits: the balance of an old charge moves to the next age column as the days pass, so its row names `Bal*`. Tests hold it together with the port notes, without the service:

- the parity row exists, and its verdict is BUG or OWNER, or it only follows from another row with such a verdict ("FOLLOWS FROM 4"). A row "to close" allows nothing: the action fails until it is closed;
- an entry whose difference did not happen fails as well: either the API or the table is out of date. Not so an entry of two at once (4.8), where chance decides who is first and how far the second gets, nor in a run of some of an action's old rows;
- a new difference is never put on the list by the person who found it alone: it first gets its row and its verdict, as [the plan](api-migration.md#8-checks) asks;
- a program that breaks on the direct side is explained only by a row of that very action with the very words of the report, never by one with `*`. What differs after an action's rows are changed back is compared with the action's own rows.

**Known faults of a build** of the service, which the next one corrects, are in a list of their own, `KnownFaults/<commit>.tsv`: area, action, operation, status, what, and the
differences it makes. They allow nothing. The action fails, and the report names the known fault beside each difference that it makes. An action counts as known only when every one of its differences is explained; an entry whose operation is called and no longer shows its fault fails too.

The rows of the tables without numbers (treatment plans, chart, accounting, settings) get numbers first.

A difference is reported with area, action, table, column, both values, and each request of the action: operation, status and request ID, which finds it in the service's log. The harness reads the IDs in a handler of its own
around the HTTP client, so nothing changes in the program.

### 4.6 What is the API's already

In every build recalls, statements, e-mail, opt-outs, merging patients and some maintenance go through the API; the program has no recall rule of its own any more. On A there is no service, so a completed procedure makes no recall
there. For the comparison side A does what the program did before: the recall rules of the last version that had them, in the harness (`ServedBefore`), and the program's own aging, which it still has. So the values are compared
too, and not only that the API wrote something. If that is not enough, the kit gets a second service on A with only the areas of today's build; then A is exactly what practices run now.

### 4.7 Every save sent again

The harness does this after every routed action, so no action has to:

- **with the same Idempotency-Key:** the answer must be the same, and no row may change;
- **as a new save with the ETag from before the action:** the row has been changed since, so it must be refused (412; 409 where a save compares field by field; 404 when the action deleted the row), and what was saved stands. Only an account's own content sent once more, with its description, is answered as done: it finishes the texts of the transactions. A file's save with its own `FileKey` is answered as the first time, and another file under that key is refused. A supply whose stock alone was changed keeps its version, so the same save is taken again;
- **as a new save by somebody who may not do it:** it must be refused with 403. Who only may not do it for an old date is told nothing by a deletion asked once more: the record is gone, and the
  service answers as it did at first, whoever asks. The run of the area as that user shows it, on a record that is there.

A save that another person signed (`Openpms-Signer`) is good only while that person's session is open, and the program closes it with the window. It is sent again with its key just before the session is closed.

### 4.8 Two at once

At the end of an area's group a few actions run in pairs: two computers save one patient; a payment and an adjustment in one family; two people complete the same procedure; a deposit while a payment is
edited. On A the two run one after the other, in both orders; on B at the same moment, from two processes. B must end as one of the two. What is compared is said by the pair itself: balances, statuses, how
many rows; and all their rows, signals and lines, with either order. The lines of the Audit Trail may come in turns.

One pair is one chance, so the pairs are also run in rounds (`OPMS_API_TRIAL_ROUNDS`, some 30 to 50 of each). A pair with two named saves (`MeetAt`) lets these two wait for each other, and from round to round one goes up to 60 ms
before or after the other (`OPMS_API_TRIAL_APART` names other distances). The second person must be refused and told, or both saves must fit together; a mixture of the two is a difference, with the number of its round. What stands afterwards is said when both are through, never while
one is still at it.

Some gaps are too small for chance: what a window has read, and the version its save goes with a moment later. For these a pair names the second person's request before which the first one's save must be answered (`SavedBefore`,
`TimesAsked`, `Trial/SaveBetweenTwo.cs`): the second person's program waits at exactly that request, so every round meets the gap, a single run too. When the two do not meet there, the pair fails and says why.

An action can also stop the service and start it again while a window is open (`-ServiceCommand` of `Run-ApiTrial.ps1`, a command that takes `stop` or `start`; without it such an action is not in the lists): the window says that nothing was saved, shows what is stored, and the same
click works when the service is there again.

Beside the result, `handles-*.tsv` has a line for each action that kept drawing handles (GDI) or window handles (USER) of its process: before, after, and after a full collection. A process may have 10,000, so the two sides start again
after 40 rounds, of one pair or of several, or as soon as one has more than 6,000.

### 4.9 What was compared, and what was not

The result of an area says apart: the actions run; those skipped, with the reason; the tables compared with changes; and the tables the area writes (`tests/ProjectFileTests/DirectWriters.tsv`, by track)
that no action touched. An action that changes nothing and says nothing fails, and an area in which nothing was compared is not good.

Two sides that both do nothing are equal. So each action says how many rows the direct side added, deleted and changed (`direct rows`), and the line `VOID` lists those that prove nothing: the direct side failed, changed nothing, or changed
only what any opening leaves (the computer's settings, the Audit Trail). An action that has to change nothing says why (`TrialAction.ChangesNothing`) and is not in it. The line is for a person to read: an action whose only work is a line of
the Audit Trail is in it too.

### 4.10 What a new row starts with

A create that leaves a column at the empty value of its type is wrong where the program's class starts with another (a patient's billing cycle day: 1). [api-class-defaults.tsv](api-class-defaults.tsv) lists table, column,
who sets it (the class, the insert, a method) and the value. It is made from the table classes and the source by `ClassDefaultsTests`, which fails when it is out of date, and the API's creates are held to it on their side.
The harness says beside a difference in a new row what the class starts with, and at an area's end which tables with such columns have had no new row yet.

### 4.11 Refusals

A comparison says little about a user without rights: the program stops them first, and most of their requests never leave. The refusals tried after each action (4.7) leave out what the actions name no right for. So an area
has a run of its own for them (`-Refusals`), on database B alone:

- each action is done by its own user. Just before each of its writing requests goes out, somebody who may not do it sends the same request: the same body, the ETag just read, a key and a session of their own, and none of the program's checks;
- the answer must be 403 with a right that the specification names for the operation, and no row, line, signal or file may change: both are read before and after each request;
- who sends it has **every right but those that the specification names** for the operation (`trial.allbutnamed`: the user `trial.nopermission`, whose group gets these rights in database B just before the request and loses them after it).
  Somebody without any right is refused by any check at all; this user shows that a right which should not be enough is, and that the specification's list is not whole;
- an operation for which the specification names no right (`x-permission`, which the generated client carries) is tried without any right. When what is in the body asks for one all the same, it is tried once more with every right but
  that one. It is open to every signed-in user. It is listed with what it changed, for a person to look at;
- an operation of the area that no action sends gets one request of its own, made from the operation's types and a row that is there. What needs more than that is written by hand in a file outside the repository
  (`OPMS_API_TRIAL_BY_HAND`), with the rights to try it with; such a request can also be one that must be **done** with the right of the window it belongs to;
- a request that was done and changed something is noted once for each operation and kind of body. The kit is then reset and the action done again without it, so that it hides nothing that comes after it.

It is done as `trial.allbutnamed`, when wanted as `trial.nopermission` without any right, and as `trial.oneclinic`, for whom every patient and what belongs to one is moved to another clinic first: such a request must be refused or not found. Who can do what they may not is told
in no public place, so the result goes into the run's folder, and the run itself says only whether there is something in it.

### 4.12 Saves at once

The races (4.8) show what two people see, but only for the records somebody wrote one for, and one race is one chance. A save that compares its ETag and writes afterwards, with nothing that keeps another save out between the two, loses the
first person's change. A save with an ETag that has gone old (4.7) does not find that. So an area has a run of its own for it (`-Together`), on database B alone:

- each action is done by its own user. Each of its saves that names an ETag goes out **four times at the same moment**, with the same body and the same ETag, each with a key of its own;
- one may be taken. The others must be refused because the record changed or is gone (412, 409, 404). The program goes on with the answer that was taken;
- when several are taken, the later ones wrote without looking: with other fields in them, the first person's change would be lost. A save that changed nothing leaves the ETag as it was, and is none of these;
- when several are taken, one more goes out after them. An operation that takes that one too takes a save that is already stored (or makes a new record each time), on purpose; one that refuses it compares without keeping
  the others out, and has the gap;
- timing decides, so a save that took one is no proof. An operation has as many chances as actions send it;
- the result names the operations of the area that need an ETag and that no action sends.

### 4.13 What is sent

The list Email sends messages. A kit has a stand-in for the mail server for it, on this computer and with nothing behind it (`TrialMail` and the `Mail…` lines of its settings file; `TrialMail.cs` has the names). A run without a kit has
one of the harness's own that does the same (`MailStandIn`). A trial without a stand-in refuses the list.

- **The recipient decides:** an address that begins with `taken` gets the message; at `doubt` the connection ends after the whole text and before the answer, so nobody knows whether it arrived; every other one is refused (550). Each way of
  sending is an action for all three.
- **The two sides act one after the other,** so that every message is known to be of the one or of the other. What each sent is compared: sender, recipients, subject and other headers, the parts with their kinds, names and contents, and what
  became of it. The time, the message's own number and how the text was packed for the way are left out.
- **The practice's layout is no difference:** a message to a patient that the API sends has the same text once more in the practice's layout beside it (the owner's decision of 2026-12-14). It is taken away for the comparison when it
  says all that the text says; when it does not, it is a difference. A message in HTML stands inside the layout as it is, and the program's copy of the HTML's source as its text for other readers is taken away. Neither is the kind of an attached file, which the program always calls unknown and the API takes from the name.
- **What the program itself sends in a run through the API is a difference,** whatever it says: with the area on the API, only the API sends.
- **A save that is sent again (4.7) must send no second message,** and one that is refused none at all.
- The kit's own e-mail address is the only one with a server, and its server must be the stand-in: the check for outside connections (section 10) asks for that after each reset. The user's own mailbox, which the actions of the inbox use, has no
  server, so that opening the inbox fetches nothing. Fetching is an action of its own; the stand-in has the same few messages each time.

Not covered: Direct messages, TLS, and the sign-ins of Google and Microsoft.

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
An area alone, which no practice will ever have, would find faults nobody can meet. Claims go through the API in every group: an estimate belongs to its claim's area, so without it the program would write itself what it never writes once the area is on.

On the service's side the areas are on by a setting that only a trial database makes valid.

## 7. The same clock, user, clinic and permissions

- **Clock.** An action begins more than a second after its rows were arranged, on both sides, so that a time it writes again is another one. Both sides use the real time. Program and service cannot be given a false one together: the program asks the computer in some 2,000 places and the database in others. The harness compares three clocks first (this
  computer, the trial's MariaDB, the service's answer) and does not start when they are more than 2 seconds or a time zone apart; Linux under Windows can fall behind after sleep. The two sides act at the same moment. No action
  starts within two minutes of midnight. Actions use days counted from today, never fixed dates.
- **User, clinic, computer.** Both sides set the same `Security.CurUser`, clinic and computer name. The routed side opens its session with them (`ApiSession.Open`), with the trial's certificate, as the program does after sign-in.
- **Permissions** are rows of the start, the same on both sides. The start has at least an administrator, someone at the front desk, someone without the permission, and someone with a limit in days.
- **What a user may not do.** In the program the window asks, not the save. So before each action the harness asks `Security.IsAuthorized` on both sides, as the window does. If the answer is no, the direct side does nothing;
  the routed side sends the request **all the same**, which must be refused and change no row. Every action that needs a permission runs once so, for every user of the start whom the window would stop: no rights, the front desk, a limit of seven days, one clinic.
- **What a user may do.** An action that names nobody is done by the front desk, not by an administrator, so a service that refuses the front desk something shows at once. A run can also have one user of the start do everything
  (`-User`, `OPMS_API_TRIAL_USER`): where the window lets that user begin, both sides must do the same.
- **Settings of the computer** (culture en-US, time zone) are the same; a second short run uses a clinic with another setting set.
- **Another time zone.** A short part of the run has Windows' time zone set, for the process, to another one than the practice's, with dates on both sides of a clock change: a date must stay the date that was typed.

## 8. Three steps

| Step | What acts | What it adds |
|---|---|---|
| 1. Saves | the business methods, and where the program decides in a window (some 500 places in the first eight areas, against 270 in the business methods), that window: opened, filled in, its own button pressed | rows, signals, log, HL7, answers, the questions and texts on the way. Most of the faults, at little cost |
| 2. Windows | the other windows and buttons of the area, in both processes | what a window reads and sends beside the row, whether it stays open |
| 3. The program | the built program on database B, started and driven as `WindowChecksTests` does, two of them for two computers | sign-in, modules, refresh and pop-ups on the other computer, the service stopped and started again |

Message boxes and windows that open on the way are answered as the action says, and what they say is compared (`tests/ApiTrialTests/Trial/WindowThread.cs`).
Step 2 has a list too: each window and button of the port note's table "Method or window routed". In step 3 the areas are switched on from outside, by the start-up hook the window checks use already, so the program on disk is the one of
the build. Step 3 needs the trial's certificate in this computer's store, which a person installs; steps 1 and 2 read it from the kit's file.

An area is switched on only after its steps 1 and 2 and its part of step 3. What needs a signature pad or a vendor's account is done by hand on the same databases and written down with the area.

## 9. The order

1. **The harness by itself**, without the service: direct against direct on two scratch databases of the tests' MariaDB (section 4.3), and made-up differences, each of which it must find. New rows of the second
   database get far higher numbers, so that a key nobody has named in the list shows, as a time does. Every action runs so first, and with each change of the program.
2. Step 1 for the areas the service serves in full: procedures, patients, appointments, treatment plans, insurance, chart, tasks; then time clock, supplies, accounting, settings.
3. Setup lists, images and forms when the service serves the rest of their operations; the ledger, and deposits with accounting, after that. Users, permissions, providers and clinics come last.
4. Step 2 follows area by area as soon as step 1 of the area passes; step 3 once per group.

A difference is a fault of the API (reported to it with action and request ID), of the program (fixed here, with a test) or of the harness. The area's port note gets a line for each pass: the date, both commits, how many
actions ran, and what was not run.

## 10. When it does not run, and what it refuses

**Skipped** (inconclusive, never passed), with the reason in the result: `OPMS_API_TRIAL` is not set; the service or its database does not answer; an area is not served. The run's last line says "API trial: NOT RUN" or gives the
counts, and the runner shows it, so that a skipped trial is not taken for a good one.

**Refused** (failed, before the first write, and again after each reset):

- an address that is not this computer's: the name must lead only to loopback addresses, for the API and for both databases;
- a database without its start or its mark, with another mark than the settings name for this side, with another start than the other one, or on the port of the tests' MariaDB (but for the harness by itself, which makes its own scratch databases);
- a service that is not on B: each of its answers must have B's mark (section 11). Otherwise something else on this computer might be written to;
- a start in which an outside connection is on (e-mail but to the stand-in of 4.13, texting, cards, claims, e-prescribing, HL7 folders outside the trial's); this is asked after a reset, not before it, because the reset is what takes away a connection that a run left.

The check is one class, used by both processes and by the connection they get, so no action can go round it; its tests need no service. The trial changes nothing in the program's own connection rules.

What it leaves: the kit's databases are reset at the end; the results go into a folder outside the repository; both processes end with the run. All data is made up.

## 11. What the kit has to give

1. One reset for A, B and the service's own database (sessions, idempotency keys, events, jobs, unfinished saves), by a restart; it is ready when `getStatus` answers.
2. The mark of the service's database in a header of **every** answer, `openpms-trial`, which no other service has. The harness checks it each time: an answer without it, or with another mark, ends the run.
3. A way to know that nothing is left to do from earlier requests, and scheduled jobs that run only when asked.
4. The clock, compared at each start.
5. The old kinds of rows by name, so an action can ask for "a procedure with a zero date".
6. A certificate for the client as a file, and one for the service that is valid for `localhost`.
7. The deletion of old Audit Trail entries (`deleteOldSecurityLogs`) set up as at a practice, under the names of the kit's databases, before the start is kept: so a reset keeps it. Without it that operation
   answers 503.
8. For the list Email: the stand-in for the mail server (4.13), with one folder for what the API sent and another for what the program sent, both emptied by a reset; and in both databases the same e-mail address with the stand-in as
   its servers, as the practice's default address.

The kit writes `trial-info.txt` into the trial's folder: the addresses, the certificates, `Seed`, `MadeOn` and `OldRows` of the start, and a password for each of its users (`SignIn.<user>`), which nothing prints.

**What the service keeps in memory.** It reads permissions, users, clinics, definitions, preferences, providers and codes anew with each request, so it sees a row that was arranged directly at the next one. Program links
and their properties it keeps for up to 60 seconds, unless they are written through the API, and the time zone and its own settings from its start on. So actions that arrange a program link come first in
their area, right after a reset.

## 12. Decided

- **Recalls on A** (4.6; 2026-12-25): no second service at first. The actions say which recalls B must have.
- **Which run counts** (2026-12-25): a pass counts for the two commits it names, the service's and the program's. The areas of a release are run once more on the release's commit.
