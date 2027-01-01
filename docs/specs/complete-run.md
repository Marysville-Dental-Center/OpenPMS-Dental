# The complete run: every window with every area on

One run of the built program in which every area is read and saved through the OpenPMS API, against a real service with made-up patients. It opens what can be opened and writes down, for each window, whether it works and how long it takes.
It judges no amounts and no texts: that is what the comparisons of [the trial](api-trial.md) are for. It finds what they can't: a window that doesn't open, asks for something the service doesn't have, or still asks the database.

## What it uses

| Part | From |
|---|---|
| the service, its database, its reset, the guard that nothing reaches the outside, and the recorder of every request with its status | the trial's kit (`tests/ApiTrialTests`: `KitPair`, `TrialGuard`, `RequestRecorder`) |
| the program with its main window in a process of its own, driven by a second thread | the window checks (`tests/WindowChecksTests/InProc`: `ProgramDriver`, `Ui`) |
| who asks the database | [NoDatabaseWatch](../../tools/NoDatabaseWatch/README.md), loaded into that process |

**What it can't find:** the run gives the program a connection that is made already, and its clicks are raised events. So it says nothing about the start of a computer with its own settings and certificate, nor about what lies under the mouse; and the kit answers quicker than a practice's server.
The other ways to look: [the start, slow answers, and the settings of a practice](../develop/testing.md#the-start-slow-answers-and-the-settings-of-a-practice).

The areas are switched on for that process alone, by the tests' own switches; the lists of the program (`ApiRouting.AreasInThisBuild`, `AreasReadInThisBuild`) are not touched. The code is in `tests/ApiTrialTests/Windows`.

## Start it

Build `tests/ApiTrialTests` and `tools/NoDatabaseWatch`, then `tools/ApiTrial/Run-ApiTrial.ps1 -Areas Windows` with the kit's `-Settings`, `-Reset` and `-Service`. `-MinutesPerArea` is its time.

- `-Action "menu:Setup;;module:"`: of the main window, only what has one of these words.
- `-Results <folder of a run before>`: goes on where that one stopped. Nothing is pressed twice.
- A file `windows-stop` in the results folder ends the run after the press that is going on.
- `OPMS_API_TRIAL_STACK` with the path of .NET's tool `dotnet-stack`: a window that doesn't answer is written down with where its thread stands.
- `-User trial.frontdesk`: as another user of the start, instead of the administrator. `OPMS_API_TRIAL_PATIENT` with a patient's number: with that patient.
- `-WithoutDatabase`: as the release that has no connection to a database. The program starts without one, somebody signs in with a made-up Windows account (the directory is a stand-in, `NoDirectory`), and the tests' guard (`DatabaseGuard`) refuses whatever
  still asks a database, before a connection, and notes who asked, even where the program says nothing about it. One question is asked on purpose at the start: if it isn't refused, the run ends there. So the run proves, for the state it is made with, that no workstation needs a database.
- `OPMS_API_TRIAL_DIRECT` with a file of window names, one in each line: instead of going through the program, the run makes and shows these windows directly, with the kit's made-up rows for what each one needs (`DirectOpen`). For
  windows that no run reaches. In them nothing is saved, and an error is only a hint: what such a window holds may not belong together.
- `-Unserved <file>`: the operations that this service does not have yet, with a word about each. The table marks them, so that they aren't taken for faults.

Without a service, `WindowRunTests` runs the same against a scratch database, for one window. `OPMS_API_TRIAL_WINDOWS` names others.

## How a window is reached

By itself, as staff do, with everything on in Setup > Show Features but Daycare, whose tables the schema doesn't have: with a made-up patient who has the most kinds of records, every item of the main menu, every tool bar button, each module, and in it every button, link, tab and page, the first row of each grid by a double click, and what a right click on it offers; in the schedule the first
appointment and an empty time, by a double click and by a right click. Where every row opens another window (the list of reports, the program links) or another kind of record (the Account's, the Chart's and the Treatment Plan's grids), each row is pressed: `everyrow.tsv`. A window that opens for the first time is treated the same way, up to six windows deep. One that was seen is closed at once, unless it now has something that it didn't have before (Add in a list that opened first to pick from; the parts of a record that is no longer new): then that is pressed, in up to four such forms. A window whose button closes it is opened again for the rest.

- **Save** comes last in each window, and once more with another record; the table has a column for it, apart from the opening. Before it, something is changed as staff would: a word is added to one harmless text (a note, a
  comment, a description), or, without one, an amount or a box to check. A window that saves nothing, or only says no, until it has one thing of its own gets that from `typed.tsv`: a value, a row of a list, or the first row of the
  list that a button opens. When the window still only says what is missing, a made-up name is typed and Save pressed again, then with a value in every empty box by its kind, then with Yes to what the window asks.
- **Payments:** with the word `PaymentScenes`, the payments of a front desk are done step by step: splits that the program makes, several family members, a payment plan, unearned money, an amount and a split changed, a payment deleted, an adjustment, a refund. Each is held against the kit's rows, with its audit lines, and opened again. Cards aren't used.
- **Somebody else in between:** with the word `SomebodyElse` among the run's words, the note under a treatment plan and the fee of Auto Ortho are opened, changed by the run's own process in the kit's database, and saved, answered with No and with Yes.
- **By hand:** where a record of money, appointments or prescriptions can't be opened again, the journal has every box as it was at the Save, and `Windows-stored.tsv` each row that the run made or changed in the kit's own database.
- **Each way:** in the windows of `everysave.tsv` the way in decides what is saved (a payment of the toolbar, one of a row, a transfer), so their Save is tried for every one. An ERA whose message has two payments is made of one that the kit has.
- **Kept or not:** after the Save the record is opened again, by the same press, or by the row that is new in the window that opened it, and another column says whether what was typed is there. Another record, told by its other
  fields, doesn't count as one that wasn't kept. A setting, an image, or a record that has no row there can't be looked at in this way; the list of presses says so. The kit's next reset undoes what was written.
- **A button alone:** before anything else is pressed in the window of a record that the same press opens again, each button beside a field (Today, Now, None, a choice from a list) is pressed by itself, saved with nothing else changed, and every box compared. A Save that sent nothing is told even when the window shows the change again: it can be what this computer remembers. A window
  that takes the record's "before" at the save, and not when it opens, sends nothing then, or takes the change for somebody else's; another change in the same save hides that.
- **Not pressed:** what prints, sends, calls, charges, uses a device, starts another program, takes something away, or ends the session. The words are in `notpressed.tsv`; the list of presses says each one with its reason, so nothing is passed over in silence.
- **Loading:** a press counts as somebody using the computer, as a real click does; else the program rests after ten minutes, and nothing loads in the background. A window that still says "Loading" ten seconds later is an error, the summary
  names it, and with more than five of them the run says that it proves nothing.
- **Codes:** the lists of codes that the kit has empty (SNOMED CT, ICD, LOINC, RxNorm, CPT, HCPCS, CVX, SOP) get four made-up ones each, so that what needs a code can be saved.
- **Message boxes** get No, else Cancel, else OK, and their words are kept. One that says that something has to be chosen first is answered as staff do: the first row of each grid and list is chosen (the second too when it asks for several), and the button pressed again. A file dialog is cancelled.
- **Nothing leaves the process:** a window with a browser in it therefore can't fill it. What the program sends to the outside goes to a proxy that isn't there, and the windows stand on a desktop of their own,
  where nobody sees them. The directory of Windows accounts is a stand-in that knows nobody, or the one made-up account. Windows itself refuses the process the clipboard, the computer's settings, and any other program.

An opening that takes longer than a second is done once more, and the faster time counts; the journal keeps both, with the clock's time of each press. Once may only say that the computer was busy.

A window that doesn't answer within a minute, or a press that ends the program, costs one line: the process is ended, and the run goes on in a new one.

What isn't reached this way: drawings that are clicked (the tooth chart, an image), right-click menus of WPF windows, and windows that only another program or a device opens. `not reached` in the table is therefore a question, not a fault.

## The clicks

`Run-ApiTrial.ps1 -Areas Clicks`, with the same settings (`-WithoutDatabase` too), presses in the same program only what staff do most, and measures it: the start of the program, each module opened, a patient chosen with each module open, a search, the next day in the schedule, an appointment dragged, and Edit
Appointment, Edit Procedure, New Payment, Edit Claim (one that was sent, one that waits to be sent) and a task, each opened and saved with a change. It takes about ten minutes.

- Each click is done six times; the first time in a process pays for what the program loads once and stands in a column of its own. The start is measured in five processes.
- **Requests, one after another, the window waits:** as [CLICKS](../port-notes/CLICKS.md) counts them. What the program asks for by itself, whoever clicks, is left out, and named in the last column.
- **Milliseconds:** from the click until the last answer is drawn; the one in the middle of five, and the slowest. Beside them for how long of it the window takes no click.
- **Not as counted:** the numbers counted by code are in `tests/ApiTrialTests/Windows/clicks.tsv`. A measured one that differs is a find: either the code asks for more than it needs, or the count is wrong.
- Questions are answered with Yes, so that the click is done; their words stand in the table.

- **The lists of the start:** `Lists.tsv` has how long the program's lists take, all together, each asked for alone, and as a computer asks that has them already ("all, unchanged"); and two reads that take long, Treatment Plan and Insurance Remaining. The first start here has no copy of the lists, the others have the one that it kept, as on a practice's computers; the copy is taken away afterwards.

The table is `Clicks.tsv`, each single click a line of `clicks.jsonl`. The code is `ClickRun.cs` and `ClickTable.cs`.

## The result

`Windows.tsv`, one row for each window of the program:

| Verdict | Meaning |
|---|---|
| error | an exception, an answer 400 or above (but 409, 412 and 422, by which the service says that it can't be done as things are now), or no answer, when it opened or when something in it was pressed: with the operation, status and request ID |
| still asks the database | the watch has a row of kind `Window` or `Thread` for it: with the method and the tables |
| says something | a message box came when it opened: its words |
| works | none of these |
| not reached | nothing opened it |

The worst counts, and the row has all of them, with two times (until it is shown, until nothing is asked any more) and the number of requests. `Windows-presses.tsv` has every press: what it opened, both times, what was said, and each request with its
status. The patients are made up. No result goes into the repository.
