# ApiTrialTests: the program's own way against the OpenPMS API

The design is [docs/specs/api-trial.md](../../docs/specs/api-trial.md). One action runs twice from the same start: direct on database A, and on database B through the API. Then every row that changed is compared.

**Without the service** both sides run direct, on two scratch databases of the tests' MariaDB. That finds what is not the API's: the time of the write, a random value, a key,
or an action that is not the same twice.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Targeted -Include ApiTrialTests -Platform x64
$env:OPMS_API_TRIAL_DIRECT='Patients,Appointments'   # or all: these areas' actions too, direct against direct
$env:OPMS_API_TRIAL_ACTION='Set Complete;;recall'     # only the actions with one of these words
$env:OPMS_API_TRIAL_MINUTES='20'                      # for each area; the result names what was not reached
```

**All areas direct against direct** take two to two and a half hours with 12 threads (22 areas, 3,550 actions; `Claims` alone half an hour), so give them no shorter limit. An area's result file is written anew while it runs and says GOOD until a difference comes: read it when the area has ended.
What such a run shows besides true differences: a fault that only the direct way has and that both sides have alike ("The direct side broke"; the rows of `Allowed` that explain it are for the service's side and don't count here), numbers of new rows inside a text without a rule for it, and the clipboard on a locked screen.

An ordinary run has the tests of the comparison and the harness's own few actions. The actions of the areas run only when `OPMS_API_TRIAL_DIRECT` names their areas: each takes about a second, and all of them hold the machine for
long. The result of each area is in the test's output and in `%TEMP%\opms-api-trial\<area>.txt`: the actions, what staff saw, the tables compared and those that no action touched.

**Through the API** the trial needs the service's kit on this computer: the service, its MariaDB with both databases, and one command that resets them all.

```powershell
.\tools\ApiTrial\Run-ApiTrial.ps1 -Settings C:\trial\trial-info.txt -Reset C:\trial\reset.cmd -Service 0123abcd -Areas Procedures,Patients
```

`-Settings` is the kit's settings file (addresses, marks, certificates; never print it, never commit it), `-Reset` any command line that resets the kit and ends with 0 when the service answers again, `-Service` the service's commit, for
`KnownFaults/<commit>.tsv`. `-ServiceCommand` is a program or .cmd file that stops the service with `stop` and starts it with `start`: without it the actions that need the service away for a moment are left out. `-Action 'Set Complete'` runs only the actions with these words, to look at one again (one old row by its whole name, `'The city of an old row is changed [null-text 7000201'`); that never counts as a pass. Several are separated by `;;`. `-User trial.dayslimit` lets one user of
the start do everything, into a result of its own: what the program does not let that user begin is refused on both sides, and all else must be the same. The script runs one area after the other from a copy of the built test folder, each area with a time limit. A computer can have more
than one kit: one run at a time for each kit, and two at a time on the computer; the script waits for its turn. An ordinary test run leaves these tests out.

Each area begins and ends with a reset, and each difference costs one. Before it writes anything the harness checks that everything is on this computer, that both databases are of one start and have the marks that the settings name, that nothing
can reach the outside, and that the service answers with database B's mark; it checks the mark on every answer. After each action every save is sent again: with the same key, with the old ETag, and in the session of every user of
the start whom the window would have stopped.
An action that hangs is reported and the kit reset. A difference that is only a time or an answer that did not come is run once more by itself; the result shows both.

**A run past the API is no pass.** When no operation of an area under test was called, both sides were the program itself, and no difference means nothing: the result then has "PROBLEM NOT ROUTED" under its title, and a run whose first ten changes asked
nothing of the service is stopped. The area's own `ApiArea` has to be in its row of `ActionLists.cs` (`ListTests` checks it); `AreasTestedToo` names further areas that the list is for, `AreasWithoutOperations` one that calls none by design, with the reason.

The result is `<area>-routed.txt` in a folder of the run's own, which the script names (`-Results` chooses it), with the operations of the area that no action has called yet, and beside a difference each request with its ID.

**With the reads on.** `-ReadsOn` compares the saves as ever, but the routed side also reads through the API, in every area that the release reads so (`ApiRouting.AreasReadOfRelease`): a window then saves what the service gave it. It is a run of its own, not the
default, with `-Results` of its own: a difference can be a read's too. What an action arranges is still written and read in the database, and the lists are asked of the service again after it. The table `signalod` is left out, since a program that
reads its lists through the API writes no signals.

**The kit's two image folders** must let the service and the Windows user of the trial write into what the other one made: the program makes a patient's folder as soon as it looks for pictures. When the service runs in
Linux on this computer, a default ACL on both folders for the service's user does it.

**A moved practice.** `MovedPracticeRealServerTests` is the first start after a practice has moved to the OpenPMS API: the kit's start is then the moved practice. It holds the moved practice's numbers (patients, appointments, procedures,
payments, claims, the balances of 25 families) against those of the practice before, in the database and as the service answers them, and then starts the program without a database for `trial.admin` and for `trial.frontdesk`: the seven modules are
opened, and an appointment, a procedure, a payment and a task are saved. `OPMS_TRIAL_MOVED` names the folder with `source-numbers.tsv`, made in the practice's database before the move; `OPMS_API_TRIAL` and `OPMS_API_TRIAL_RESET` are
the kit's, as above. Without them it doesn't run. Build `tools/NoDatabaseWatch` first.

```powershell
mariadb -N --batch PRACTICE_BEFORE < tests\ApiTrialTests\Moved\practice-numbers.sql > C:\trial\source-numbers.tsv   # in cmd.exe
$env:OPMS_TRIAL_MOVED='C:\trial'; $env:OPMS_API_TRIAL='C:\trial\trial-info.txt'; $env:OPMS_API_TRIAL_RESET='C:\trial\reset.cmd'
vstest.console.exe tests\ApiTrialTests\bin\Debug\ApiTrialTests.dll /Platform:x64 "/logger:console;verbosity=normal" /TestCaseFilter:FullyQualifiedName~MovedPracticeRealServerTests
```

**Which users.** Each area runs once with the user each action names (the front desk, or the administrator for setup); the refusals of all other users are tried in that run. It runs once more with `-User trial.nopermission`. `-User trial.dayslimit`
and `-User trial.oneclinic` are for the areas in which a limit of days or a clinic decides something, `-User trial.admin` for those of setup.

**Refusals.** `-Refusals` compares nothing: before each save of an action the same request is sent by somebody with every right but those that the operation asks (`trial.allbutnamed`), or with `-User trial.nopermission` without any right, or with `-User trial.oneclinic` for rows of another clinic, and must be refused
([the design](../../docs/specs/api-trial.md#411-refusals)). Give `-Results` a folder that only the developers of the service read, and put nothing of it into the repository.

**Saves at once.** `-Together` compares nothing: each save of an action that names an ETag is sent four times at the same moment, and only one may be taken ([the design](../../docs/specs/api-trial.md#412-saves-at-once)).

**Claims to Canada** have a class of their own, `CanadaRealServerTests`, which compares nothing: it saves the setup, sends two made-up claims through a stand-in of the CDA's service (files in a folder of the test; no network is called) and
reads what the windows show of the server's answers. It runs alone, when `OPMS_API_TRIAL` names the kit's settings file and `OPMS_TRIAL_CANADA` a folder for its report `canada.txt`. The server's own setting for claims to Canada has to be on.
It sets the practice's region to `en-CA` through the API and puts it back, and deletes what it made but for the procedure codes 99901 to 99905 and what the server wrote of its own (the Audit Trail, alerts), so reset the kit after it.

```powershell
$env:OPMS_API_TRIAL='C:\trial\trial-info.txt'; $env:OPMS_TRIAL_CANADA='C:\trial\canada'   # filter: FullyQualifiedName~CanadaRealServerTests.AgainstTheRealServer
```

**The start** without the service is a new database with the trial's practice and its old rows ([tools/ApiTrial](../../tools/ApiTrial/README.md)), or the dump that `OPMS_API_TRIAL_START` names, which has made-up patients too.

**What a trial proves, and what not.** Both sides of it get what a computer has to find by itself: the harness hands the program a connection that is made already (`ApiConnection.TransportOverride`, in `RoutedConnection`), so nothing here reads a computer's settings file, its certificate or its office CA.
On the kit's own computer the answers are quick, and a press is a raised event, not a mouse. A run that is all good says that the two ways do the same. It doesn't say that the program starts, nor what staff see while an answer is on its way.
What to do for that, and with which helpers: [the start, slow answers, and the settings of a practice](../../docs/develop/testing.md#the-start-slow-answers-and-the-settings-of-a-practice).

## Add an action

Somebody who writes the actions of an area touches only `Actions/<Area>*.cs`, `Allowed/<Area>.tsv`, the area's row in `Actions/ActionLists.cs` and its parity table. What `Trial/` or `Compare/` lacks is for all areas: agree on it with who keeps the harness.

1. Find the area's list, `Actions/<Area>Actions.cs` (a new area: a class like it, and a row in `Actions/ActionLists.cs` with its track of [DirectWriters.tsv](../ProjectFileTests/DirectWriters.tsv)).
2. Write a `TrialAction` with a name in the words of the front desk, and:

| Part | What goes in |
|---|---|
| `Arrange` | makes the rows, always direct, with `PatientT`, `ProcedureT` and the others of `UnitTestsCore`, and keeps their **keys**: `x.Keys["patient"]=...` |
| `Act` | reads the rows by those keys, as the window does, and does **what the click does**. Look where the program decides between its own way and the API (`ProceduresArea.IsOn()` and its like): when that is in a business method, call the method; when it is in a window, open the window and press its button |
| `x.Windows["FormX"]` | what to do in a window that opens: `Type(form,"textNote","...")`, `Press(form,"butSave_Click")`, `Get<T>`, `Set` (`WindowParts`). A WPF window goes by its own class, `x.Windows[nameof(FrmX)]`; a progress window is left alone. A window whose loading broke off is not worked in: it is put away without a save, and the action is a PROBLEM. A window that such a click opens gets its own action in the same way. Any other window is closed. Open it with `ShowDialog`, as the program does |
| `x.Folder` | an empty folder of this action and side, for a file to import or export; gone after the action, and "(folder)" in what is said |
| `x.Answers["words of the question"]` | the answer to a message box; Yes or OK to any other, also when the program shows it on the thread of a progress window. Every message and window is kept in what staff see |
| `KindsOf="procedurelog"` | instead of a row of its own: the action runs once for each old row of that table that the start has by name (a zero date, a NULL text, a provider who is gone), with its key in `x.Keys["procedurelog"]`. A save of one field must leave the others as they were |
| `x.Say(...)`, `x.SayKey(...)` | what staff would see: the answer, a message, the new row's key |
| `Permission` | what the window asks before, with `DaysAgo` when it asks for the date of an older row; `User`, if it is not the front desk (`TrialUser`): `Administrator` for what only setup may do. What the user cannot reach without the module needs the module's own permission: `TrialAction.In(EnumPermType.ChartModule)` over the list in `ActionLists.cs` gives it to each action that names none. `PermissionBefore` is what the window before asks besides. A `TrialRace` has a `Permission` too |
| `ChangesNothing` | why no row changes on either side, when that is the point: Cancel is pressed, the window refuses. An action that changes nothing and does not say why is a PROBLEM, because two sides that do nothing are always the same. Of the old rows (`KindsOf`) a message or a box that is off is reason enough |
| `Read` and `Between` | only when somebody else changes a row while the window is open: `Read` keeps what the window read in `x.Kept`, `Between` is the other person's change |

3. Run the area. What differs is shown with a hint:

| Shown | What to do |
|---|---|
| "both the time of the write" | a row in `Columns.tsv`, kind `Time`; `TimeBefore` for a time that the program reckons back from now |
| "the same new row of ..." | the column holds a key: `Reference`, or `Text` for a number inside words. Many are known already from "FK to table.Column" in the table class |
| two random values | `Random` |
| "(what is in the signature)" | who signed, and when, as the program's own check opened it on each side; "invalid" is what staff would see as an invalid signature. A column of another table: kind `Signature`, and what the program signs there in `Compare/Signatures.cs` |
| "only one side wrote the time" | a fault, however close the two times are: one side did not write the column. Each action begins more than a second after its rows were arranged, so a time written again is another one |
| "written after the action was done and compared" | a job, or work after the answer: it is reported for the action before the one that was about to begin |
| a name, a date | the action is not the same twice: `PatientT` makes up names unless it is given both `lName` and `fName`; count days from `DateTime.Today` |
| "only keys of the same new rows differ" | a text that names records by number: `Text`; `TextRemoved` where the record may have been made and removed within the action and no key beside the text names it |
| "a new row: ... is empty, the class starts with ..." | a new row of the API lacks the value the program's table class gives it ([api-class-defaults.tsv](../../docs/specs/api-class-defaults.tsv)): a fault of the API |
| "UNEXPLAINED", "DIFFERENT, 2 of 5 unexplained" | nothing on the lists explains this difference: look at it, whatever else of the action is known. The top of the report counts these actions |
| "DIFFERENT in a known way" | a known fault of this build explains every difference (`known: ... <- the fault`), or they are empty values that keep their old form (0000-00-00, NULL) on one side only, when `KnownFaults` has the class `empty` for the service: shown once for each table and counted |
| "Not possible: ... is off" | the button or field was grey on that side. A click on it does nothing for staff either |
| "Nothing was changed and nothing said" | the action does nothing. Often a row is missing in `Arrange` |
| `File`, "no file", other bytes | the file that the row names (images, EOBs, amendments) is missing on one side or is another one. The hint says when it is the same picture, and of two PDFs the first line in which they say something else |
| "(no row names it)" | a file under the image folder that only one side left; when both did, a note says so |
| a refusal with its words | the first part of the service's answer stands behind the request's ID: which field, and why |
| "note: the direct side wrote rows again as they were" | no difference: a list deleted and written again, whose rows nothing can point to |
| "The direct side broke" | an exception that is no refusal; the lines say where |

**One save for each action.** What is added and deleted in one action leaves nothing to compare, so "added", "changed" and "deleted" are three actions, and the second and third arrange what the first one makes. Take patients from
`Rows.NewPatient`.

Look at what staff saw (`said`) and at the tables, too: an action that is refused on both sides, or that changes less than it should, is the same on both and proves little.

4. When the service is there, what still differs is a fault of the API or of the program, or it is allowed: a row in `Allowed/<Area>.tsv` with its row of the port note's parity table, whose verdict must be BUG or OWNER. Recalls, which only the API writes in every build, are written on the direct side by the rules the program had before (`Actions/ServedBefore.cs`).
   In its values `*` is any text and `#` any digits.

   A fault of the service's build that is known and corrected in the next one goes into `KnownFaults/<commit>.tsv`: with the differences it makes, as the report writes them: the action still fails, and the fault is named beside each of these differences. Any other difference of the action stays unexplained. An entry whose operation is called without the fault fails too, unless its
   status ends with `?` (met only in the case that the entry names). A second list of the same form may be given from outside the repository, by its path in `OPMS_API_TRIAL_PRIVATE_FAULTS`: the result counts what it explains by itself.

The names of patients are made up, phones are 555-01xx, and nothing in an action may reach the outside.

## Reads

A read that the API can answer is compared with the program's own, on database B, one after the other in one process, for four users ([READS-G10](../../docs/port-notes/READS-G10.md)). Three test projects do it on scratch databases, direct against direct and through a stand-in for the service, and can run at the same time: `ApiTrialReadsTests` the windows and lists, `ApiTrialReportsTests` the reports of the groups 1 and 2, `ApiTrialReportListsTests` those of the groups 3 to 5 (`ReadGroup`). What they share is in this project: the reads, the made-up rows and the comparing (`ReadsTests`, the base of their classes). In each, five databases with the same rows, each with a process and a stand-in of its own, share the reads out among them (`ReadRun.Beside`); in `ApiTrialReadsTests` the short tests run five at a time too. Whether a read wrote anything is asked of the database after every single one; only direct against direct is that left out when none of the process's statements may have written, and there the database is asked before and after each read's cases, where a change that no statement explains stops the read. Against the kit there is one database, and the reads run one after the other:

```powershell
.\tools\ApiTrial\Run-ApiTrial.ps1 -Settings C:\trial\trial-info.txt -Reset C:\trial\reset.cmd -Service 0123abcd -Areas Reads
.\tools\ApiTrial\Run-ApiTrial.ps1 ... -Areas Reads -Action 'Schedule;;List Providers'    # only the reads with these words: never counts as a pass
.\tools\ApiTrial\Run-ApiTrial.ps1 ... -Areas Reads -User trial.oneclinic                 # one user alone
.\tools\ApiTrial\Run-ApiTrial.ps1 ... -Areas Reads -Action 'Report, ' -WithoutClinics    # as in a practice without clinics
```

The result is `Reads-routed.txt`: each read and user, what differs with the ID of its request, what the specification leaves out, and at its end the times and calls of both ways. A read that is slower than the direct one is named there and fails nothing.

| Shown | What it means |
|---|---|
| "DIFFERENT" with `Value`, `Type`, `Order`, `Missing`, `Added`, `Column` | the two results are not the same: a fault of the API or of the program, or a row in `Allowed/Reads` with its section of a port note |
| `Refused` | the API refused a user who may see it, or answered one who may not |
| `Wrote` | something was written while it was read, beside the lines that the read names |
| "KNOWN" | a fault of this build of the service that `KnownFaults/Reads/<build>.tsv` names, with when it is corrected. It allows nothing: the read is still different |
| "A known fault that is gone" | the build has it corrected: the row goes. For the next build, copy the file to that build's name before the first run, so each corrected fault says this and none stays. `stand-in.tsv` is the list for the specification itself: what the program has and the client cannot name yet |
| "rows that are sorted alike came in another order" | not a difference. On a screen that shows such rows together a line can jump between two readings: that screen needs a second key ([which](../../docs/port-notes/READS-G10.md#rows-that-are-sorted-alike)) |
| "NOT ROUTED" | the service was not asked: both ways were the program itself, and no difference means nothing |
| "NOT SERVED" | the service does not list the operation: nothing was compared |
| "NO ARGUMENTS" | the data have nothing to ask for |
| "Without a row for any user" | only the columns were compared |

**Where the time of a read goes:** `-Action parts` measures three reads on up to six ways, from the program down to a client inside the service's machine ([READS-G10](../../docs/port-notes/READS-G10.md#times)). It compares nothing.

**The lists while the event stream runs** are a test of their own, `-Action stream` (also part of a run without `-Action`): a change by another session, a reset, unchanged lists. It adds one definition and deletes it.

### Add a read

Whoever lets a method or a screen read through the API adds its line in the same piece of work. `tests/ProjectFileTests` (`ReadTrialTests`) fails while a method has `ApiRouting.IsReadRouted` and no read names it. `Reads/InsuranceReads.cs` is a short example with all that belongs to one.
A window that asks `ApiRouting.IsReadInThisBuild` has a line in `Reads/WindowSwitches.cs`: the read that compares it, or why none does; "Open:" there says what is still to be compared.

1. In `Reads/<Area>Reads.cs` (a new area: a class like it, and its name in `ReadLists.All`, `Reads/ReadTrial.cs`):

```csharp
yield return new ReadTrial("Recalls.GetList") { Covers=new[] { "Recalls.GetList" },Rights=new[] { EnumPermType.FamilyModule },Operations=new[] { ApiOperations.GetRecall },
	Cases=x => x.GetNums("SELECT PatNum FROM recall GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 20").Select(patNum => new ReadCase("PatNum "+patNum,() => Recalls.GetList(patNum))) };
```

| Part | What goes in |
|---|---|
| `Covers` | the methods with a line for the API that it goes through, `"Class.Method"` |
| `Rights`, `Operations` | the operations it asks, and their permissions in the specification, any one of which is enough. A test compares the two |
| `Cases` | the calls, their arguments taken from the data (`GetNums`, `GetDates`, `GetClinicNums`): the largest, the edges, one that finds nothing. The name has numbers and dates only |
| `ReadCase(name,direct,routed)` | `routed` only when the program's method has no line for the API yet: it then says how the API is asked |
| `Rules.Keys` | the columns that tell the rows of a table apart. A row of a table's class has its key already. Without a key, rows are compared by their place |
| `Rules.NumberColumns` | texts that the program takes for numbers |
| `Rules.TablesWithoutOrder` | tables whose order the program does not use; say why |
| `Rules.OrderColumns` | the columns that the program's question sorts by, when several rows can be the same in them |
| `Rules.ColumnsLeftOut`, `RowsLeftOut` | what the **specification** leaves out |
| `AsShown` | what the window makes of the program's own result for this user: what it hides, masks or sorts. Name the decision |
| `Writes` | the lines of the Audit Trail that opening it writes, once within 30 minutes; with `IsLineEachTime`, one for each opening; with `IsLineEachHour`, a report: one within an hour, however often it is run |

A report is a line in `Reads/ReportReads.cs`, `ReportReadsMore.cs`, `ReportReadsLists.cs` or `ReportReadsRaw.cs`: its entry in the Reports menu, its window, and what is chosen there before OK is pressed. What the page shows is taken from it by itself.

2. Give the scratch database rows for it in `ReadsTests.SQL_START`: patients of their own, as the stand-in's answers for the schedule know no insurance and no procedures.
   Their numbers come from the ranges at the head of `ReadsTests.cs`; a number given twice stops each of the three projects at its start, with both rows named.
   Give the stand-in its answer in `Reads/ReadsStandIn.cs` (`Answer` chooses by the operation), made with its own SQL and not with the program's method: else both ways are the same by themselves.
   Only when another suite tries the answer already, name the operation in `arrayOperationsElsewhere` (`ReadsTests`), with that suite.
   A test that changes the answer shows that the read finds it (`AssertFound`). Then run the project with the read, `ReadComparerTests` and `ReadTrialTests`; they need the tests' MariaDB and no service.
   The tests that compare every read take minutes. While you work on a few, `$env:OPMS_TRIAL_READS='Chart|Perio'` limits them to the reads with one of these parts in their names; a part that no read has is an error, and a project without such a read skips the test. Before the work is handed over they run without it.
   Add a line to the note's table, [The reads so far](../../docs/port-notes/READS-G10.md#the-reads-so-far).
3. What still differs against the service is a fault, or a row in `Allowed/Reads/<port note>.tsv` (in `Allowed/Reads/Service/` when it does not happen with the stand-in and its data): read, kind, table, column, the two values, and the port note with the letter of its section, which names the column.

## Windows

The complete run: the program with its main window and every area on, which opens every window by itself and writes down how each one did. What it does and how to start it:
[docs/specs/complete-run.md](../../docs/specs/complete-run.md). The code is in `Windows`; what is not pressed, and why, in `Windows/notpressed.tsv`.

## One window alone, against the service

Some classes connect the program by themselves, so each runs alone in its process, and only when its variable asks for it. Without it they say NOT RUN:

- `RxAllergiesRealServerTests`, with `$env:OPMS_TRIAL_RX_ALLERGIES='1'`: Edit Rx and the server's question about the patient's allergies ([rx-allergies.md](../../docs/specs/rx-allergies.md)). It needs a debug build, which shows the preview in place of printing, and a server that
  lists `AllergyAsked` on `/rxpats`. Its made-up patient stays in the trial's database; the prescriptions and allergies are deleted again.
- `BuiltInSheetsRealServerTests`, with `$env:OPMS_TRIAL_SHEETS` naming a folder for its pictures: the built-in sheets.

## Two at once

A `TrialRace` has two actions and what must be true afterwards (`SayAfter`, which may not say nothing): sums, statuses, how many rows; no keys, and nothing that names the order. It gets its rows by `x.Keys` only, because the two
run in two processes.

The direct side does them one after the other, in both orders, each on rows of its own. The routed side does them at once and must match one of the two orders in **all** rows, signals and lines of the Audit Trail (their order apart)
and in what was said. Direct against direct both sides do them one after the other. A known fault counts here too, by the race's name and the operations that were called: the nearer order is the one that leaves less unexplained.

Which of the two is refused depends on the moment, so a race needs its allowed rows for both. The row for what was said names all of it, the refusal included, and `SayAfter` says what was saved and how many lines the Audit Trail has
(`Rows.SayLines`): then nothing is allowed that is missing although both were told that they saved.

## How it is built

| Folder | What |
|---|---|
| `Compare/` | the comparison: `Comparer` pairs new rows and compares, `KeyPairs` keeps which new key is which, `FileComparer` does the same for the files that the rows name (`PdfText` reads a PDF), `Signatures` opens signatures, `ColumnRules` says what a column holds, `AllowedList` and `ParityTable` what may differ. No database; `ComparerTests` shows each rule |
| `Trial/` | `TrialRun` runs an area; `SideHost` is the process of one side, `WindowThread` its windows; `DatabaseWatcher` and `FileWatcher` read what changed; `ScratchPair` makes the two scratch databases, and more of them for `ReadsTests`, `KitPair` has the two of the service's kit (`TrialSettings`), `RoutedConnection` the way to the service, `KeyNumbers` gives B's new rows numbers far from A's; `RequestRecorder` checks each answer's mark and sends saves again; `TrialGuard` refuses every database and address that is not a trial's |
| `Actions/` | the actions |
| `Reads/` | the reads: `ReadTrial` is one, `<Area>Reads` have them, `ReadsHost` runs both ways in the side's process, `ReadRun` asks it for each user and writes the result, `ReadWrites` judges what was written, `ReadsStandIn` answers in the service's place. `Compare/ReadResult` makes tables of any result, `Compare/ReadComparer` compares them |
