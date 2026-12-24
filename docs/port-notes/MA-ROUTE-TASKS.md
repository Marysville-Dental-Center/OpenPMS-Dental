# Port note: MA-ROUTE-TASKS, tasks, commlogs, alerts and staff messages through the OpenPMS API, switched off

Design: [api-tasks-commlog.md](../specs/api-tasks-commlog.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the
fork's own. Specification: OpenPMS-Dental-API `bbb503c`. The API does not serve the area's operations yet but `createTask`, `finishTask` and four reads.
**The program is unchanged:** `ApiArea.TasksCommlog` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. Fixed with the area off too: bugs 40, 41 and 42
([section 9](../specs/api-tasks-commlog.md#9-bugs-found)).

Routed, a save makes no direct write of these tables, signals nothing and writes no log line. A refusal is shown in the program's words where it had some, else in the API's; nothing is saved, and the window
stays open with what was typed.

## Tables and saves

DI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, MM/ `OpenPmsDental/Main Modules/`, UC/ `OpenPmsDental/User Controls/`. The code is in `OpenPmsDentalBusiness/Api/Tasks`; the tests are in
`tests/OpenPmsApiTests`: **C** `TasksCommlogTests`, **E** `TasksEditTests`, **L** `TasksListTests`, **A** `TasksAlertTests`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| `commlog`: the window: Save, the autosave, closed without saving, Delete, the window that always stays open | `FrmCommItem`, `CommlogWindowSave` | `getCommlog`, `createCommlog`, `updateCommlog`, `deleteCommlog` | C |
| `commlog`: what the program records by itself, one or many: recall and confirmation lists, letters, postcards, unscheduled list, text messages, repeating charges, discount plans, a returned call, Paperless Technology, the dictated visit | DI/`Commlogs.Insert`, `InsertMany`, `InsertForRecallsOrReactivations`, each with its `CommlogOrigin` | `createCommlogs`, 500 a call | C |
| `commlog`: of a referral source; the recall undo | `FrmCommReferral`, `FrmReferralEdit`; F/FormRecallListUndo | the same; `undoRecallCommlogs` | C |
| a commlog that could not be saved as the program closed | `CommlogsKept` on this computer, `CommlogL.Offer` | `createCommlog` again, with its key | C |
| `task`: a new one with its notes, attachments and copies in more lists | F/FormTaskEdit and the five places that add a task | `createTask` | E |
| `task`: Save, Send To, Reply, Done, opened again, the finished time typed | F/FormTaskEdit | `getTask`, `updateTask` | E |
| `task`: Done, priority, Send to Me, cut and pasted, copied and pasted, deleted in a list; Done in the Chart and the Appointments module; Withdraw of a predetermination | UC/UserControlTasks, MM/ControlChart, MM/ControlAppt, DI/`PredetPreAuths` | `updateTask` with `Reason`, `finishTask`, `copyTask`, `deleteTask` | E |
| `taskunread`: read, viewed, the user's own mark as a window closes | UC/UserControlTasks, F/FormTaskEdit | `markTaskRead`, with `Only` | E |
| `tasknote`: added, changed, deleted, also on a task that is done | F/FormTaskNoteEdit | create, get, update, delete, with `KeepDone` | E |
| `taskattachment`: added, changed, deleted | F/FormTaskAttachmentEdit, FormTaskAttachments, `TaskAttachmentWindows` | create, get, update, delete | E |
| the two lines without a write: a reminder shown, a task's text copied | MM/FormOpenDental, F/FormTaskEdit | `logTaskAction`, in the background | |
| `tasklist`: added, changed, moved with all in it, archived, unarchived, deleted | DI/`TaskLists`, F/FormTaskListEdit, UC/UserControlTasks | create, get, update, `moveTaskList`, `archiveTaskList`, `unarchiveTaskList`, delete | L |
| `tasksubscription`: subscribed, ended | DI/`TaskSubscriptions.TrySubscList`, `UnsubscList` | list, create, get, delete | L |
| the older repeating tasks of a day, a week, a month | UC/UserControlTasks | `refreshDatedTasks` | L |
| `taskhist`: old entries deleted by the backup tool | DI/`TaskHists.DeleteBeforeDate` | `deleteTaskHistory` | L |
| the user's tasks at start-up, on a signal, on an event, with what decides a pop-up (a read) | DI/`Tasks.GetNewTasksThisUser`, `TaskReads`, `TaskEvents`, `TaskPopupOnce` | `getMyTasks` | L |
| `alertitem`: raised, deleted by staff, deleted because it is settled | DI/`AlertItems.Insert`, `Delete`, `DeleteFor`; DI/`PredetPreAuths` | `createAlertItem`, `deleteAlertItems` | A |
| `alertread`: read, all duplicates at once | MM/FormOpenDental | `markAlertItemsRead` | A |
| `alertcategory`, `alertcategorylink`: saved, copied, deleted | `FrmAlertCategoryEdit`, F/FormAlertCategorySetup | `getAlertCategory`, `saveAlertCategory`, `copyAlertCategory`, `deleteAlertCategory` | A |
| `alertsub`: Edit User, Copy User | F/FormUserEdit, DI/`Userods.CopyUser` | `replaceAlertSubs` | A |
| `sigmessage`: sent, acknowledged, a lit button | MM/ControlManage, MM/FormOpenDental | `createSigMessage`, `ackSigMessages`, `ackSigMessageButton` | A |
| Database Maintenance: 7 checks | DI/`DatabaseMaintenances` (Fix; Check only reads) | `runTasksMaintenanceCheck` | A |

15 tables are the API's then: `commlog`, `task`, `tasknote`, `tasklist`, `tasksubscription`, `taskunread`, `taskancestor`, `taskhist`, `taskattachment`, `alertitem`, `alertread`, `alertcategory`, `alertcategorylink`,
`alertsub`, `sigmessage`. Every method that writes one of them is routed or starts with `TaskCalls.CheckDirect` and stops when the area is on (A, `EveryWriterOfTheAreasTables_AsksWhetherTheAreaIsRouted`).

- **A commlog someone typed is not lost.** The autosave runs in the background and says in the title when it could not store the entry. A create without an answer is sent again word for word, so the entry is made
  once. When the program is closed without asking and the entry cannot be saved, it is kept on this computer, protected by Windows for the Windows user, and offered at the next sign-in of the same user; this holds for
  direct saves too (bug 40).
- **What someone else changed** is refused, not written over, in the words tasks always had: "altered by someone else".
- **A new task has no row while its window is open.** Its notes and attachments wait in the window; Cancel writes nothing.
- **The program's own signals** are known by their numbers, from the answers and from the header `Openpms-Signal-Nums`, so its lists do not read a save again.
- **A pop-up** comes with the event `task.popup`, at once, and the refresh signal that says the same later does not show it twice; nor does the signal's own refresh go missing when no stream is open. The program asks for
  tasks only for that event and `task.unread.updated`: what `refreshDatedTasks` makes comes as other events, on which the dated tab does nothing.
- **While the API does not answer** the user's tasks are read from the database, so reminders still pop up; no mark and no log line is written then.
- **An alert never stops the work that raises it.** One without an answer is sent again for up to a day, with its key, while the program runs; one refused is logged.

## Not routed

| Part | Tables | What is missing |
|---|---|---|
| Reads of lists, counts, tabs, the commlogs of the Chart and the Account, the alerts menu | none written | they move with [the reads](../specs/api-migration.md#7-reads). `listTaskListCounts` was compared only |
| Database Maintenance, the tools over notes (null characters, characters that do not print, blank lines) for commlogs | `commlog` | an operation, as they walk every note table ([MA-ROUTE-PAT](MA-ROUTE-PAT.md#parity), row 16) |
| Setup > Tasks > Inboxes: `userod.TaskListInBox` | the users' area | theirs |
| The Central Manager's sync | writes no `alertsub` (bug 24) | nothing |

## Mixed saves

| Save | Written directly | If the other part fails |
|---|---|---|
| A commlog of a list, a letter, a text, a repeating charge, a discount plan | before it: what it is about, while its area is not on | shown with what was done; an entry with typed text is kept on this computer |
| Recall lists, "set status and commlog" | after it: the statuses | the commlogs are there; the status is set again |
| Add Family, a referral source saved or merged | with it | see "Before the area is switched on" |
| Edit User, Copy User | before it: the user | shown, or in the program's log for a copy; the subscriptions are set again in Edit User |
| A cleared signature | before or after it: the procedure | the alert is raised later |

## Parity

Every difference from the program, each a **BUG** the move fixes (its number in section 9 of the [design](../specs/api-tasks-commlog.md#9-bugs-found)), **OWNER**, a decision of the owner, **CLOSE (API)** (its
number in the list below), or **CLOSE (program)**.

| # | What | The program | Routed | Verdict |
|---|---|---|---|---|
| 1 | A commlog, a list, a note, an attachment or an alert category someone else changed since the window opened | the last save wins | refused, with a message | OWNER ("Refuse with a message", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| 2 | The API does not answer | (the database is there) | the save is refused, what was typed stays | OWNER ("Unavailable until back", the same day) |
| 3 | A changed commlog | the earlier text is lost | kept by the API | OWNER ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)) |
| 4 | Audit Trail, every line | words in the computer's language | English | OWNER ([2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)) |
| 5 | A task moved in or out of a list below another | the lists above it are not all right | right | BUG 6 |
| 6 | A subscription to a list that is someone's inbox | the owner's marks | the subscriber's | BUG 9 |
| 7 | A task on an appointment that was deleted meanwhile | "Object reference not set", not saved | saved, "(appointment deleted)" in the line | BUG 13 |
| 8 | A task sent to several lists: its notes; the line `New task added` | the time of sending; no line | the notes' own time; a line for each | BUG 15 |
| 9 | A list archived with lists below it | those keep subscribers, reminders and inboxes | the whole tree | BUG 21 |
| 10 | The withdraw task of a predetermination | no pop-up, no mark, no line | as any new task | BUG 22 |
| 11 | An alert category deleted | other computers keep its types; subscriptions stay | both signals, no subscriptions left | BUG 23 |
| 12 | Commlog for several patients of the recall list | one log line | one for each | BUG 26 |
| 13 | "Returned Call" | logged when the note's window opens, twice when saved | once, with the note | BUG 27 |
| 14 | An entry for a CallFire text | logged as an edit | as a new entry | BUG 28 |
| 15 | Lists taken out of a ring by Database Maintenance | the lists above their tasks stay wrong | rebuilt | BUG 30 |
| 16 | Marks and signals | the signal goes first | marks first | BUG 31 |
| 17 | A task copied, changed by someone, then pasted | the text as it was when copied | as it is now | BUG 43 |
| 18 | A new task while its window is open | an empty row, which stays for good when the program ends; Cancel deletes it with a line in the Audit Trail | no row and no line before Save | BUG 47 |
| 19 | Several notes changed in one task window | one history entry as the window is saved | one for each note | CLOSE (API), 1 |
| 20 | Edit Task List closed with Cancel | tells the other computers of a change | tells nobody, as nothing changed | BUG 44 |
| 21 | Setup > Alert Categories opened and closed | a line in the Audit Trail | a line for each save, none for looking | BUG 45 |
| 22 | Some alert windows closed (e-mail addresses, CareCredit) | a signal for a service that is gone | none | BUG 46 |
| 23 | Alert subscriptions someone else changed since Edit User was opened | mixed with these | refused, the rest of the user is saved | OWNER, as 1 |
| 24 | Database Maintenance, the note tools for commlogs | written by the program | still written by the program | CLOSE (API), 2 |
| 25 | Old task history deleted in the backup window | the window's line `Backup` | the same line, by the program | CLOSE (API), 3: the operation must not write one too |

25 differences: 17 bugs of the program, 5 of the owner, 3 to close by the API, none by the program. Bug 42 (a dated tab copied a finished repeating task again) is fixed in the program's direct code, so it is no difference any more. Everything else was compared and is the same: rows and their defaults, the finished time, priorities,
the reminders' next ones, who gets a mark and a pop-up for each button, permissions and the date limit, the questions and refusals' words, what a paste does in each tab, the inbox rules.

## To close by the API

1. **The history of a task's notes.** The program writes one `taskhist` row when the window is saved, with `IsNoteChange` for all notes changed in it; `createTaskNote`, `updateTaskNote` and `deleteTaskNote` write one each.
   Either `KeepHistory`: false on the three, with the row written by the window's `updateTask` (a `NotesChanged`: true there), or the owner accepts a row for each note, which says more.
2. **`runTasksMaintenanceCheck`: the tools over notes for `commlog`** (null characters, characters that do not print, blank lines). Best with one operation for every note table, as with the other areas'
   ([MA-ROUTE-PAT](MA-ROUTE-PAT.md#parity), row 16). `PatientMissing` is the patients area's `runPatientsMaintenanceCheck`, which has commlogs too, by the program's own rule.
3. **`deleteTaskHistory`: say that it writes no security-log line**: the backup window writes its own `Backup` line, which names all it removed.
4. The capabilities do not name the area's feature yet: the program expects `TasksCommlogArea` on `/tasks`.

Asked and answered by the API's session (2026-12-23), so no difference: `OfNewEntry`, and `Reason=AutosaveDiscarded` of a delete, are accepted for the user's own entry made since they signed in, or in the last 24 hours,
so that a window that made its entry needs no Commlog Edit however long it is open, as in the program; a task's `IsReadOnly` changes only under the program's own rule (`Tasks.IsAuthorizedOrOwner`), and the program never sends
a changed one, as its box is hidden; an entry gets another patient only when it is nobody's.

To confirm when they are served, no difference expected: a commlog whose `CommDateTime` has seconds is stored as sent when it is signed; `createCommlogs` with the same patient twice in one call and `TypeAuto` RECALL makes one
entry; `replaceAlertSubs` in a practice without clinics stores `ClinicNum` 0; `ackSigMessageButton` takes `ButtonIndex` from 0 and compares it with `LightRow - 1`.

## Before the area is switched on

- **With patients, or after them.** Add Family and a referral source's Save and Merge write commlogs in the same step as the patient's or the referral's rows; while those are direct they would write a commlog beside the
  API. `Commlogs.Update` and `Referrals.MergeReferrals` stop then.
- Every operation listed above served, and the list to close. `DirectWriters.tsv`: these tables become `routed`.
- **To try against the real service**; the tests' stand-in is not the service:
  1. Two computers: a new task, a note, a changed description, Send To three lists: who gets a mark and a pop-up, by user and by status, compared with the program's own.
  2. A pop-up with the stream open and closed, and once with the API stopped: one window each time.
  3. A commlog typed while the API is stopped, all workstations shut down, the program started again.
  4. Each button of Edit Task and of the task lists, by the program and by the API, the rows of the 15 tables compared.
  5. The dated tabs on two computers at once, with repeating lists.
  6. A signed commlog, with the mouse and with a pad, changed and opened again.

## Tests

New in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types: `TasksCommlogTests` (20), `TasksEditTests` (14), `TasksListTests` (11), `TasksAlertTests` (10). The Commlog window was driven
against the stand-in; the task windows and lists were built and their source rules checked, but **not driven against the stand-in**. New in `FB2Tests`, on the windows and a scratch database: one each for bugs 40, 41 and 42, each of which failed on the code before.

Gate of 2026-12-23, a full build with analyzers and 55 suites: in 54 of them 10,995 tests, 10,906 passed, 82 skipped (galleries, devices), 7 failed. Two were source tests of a changed line, two the middle tier's rule
against a private method and one the count of direct writes of `commlog`, all corrected (`DirectWriters.tsv` is unchanged); one was the new test of bug 41, which did not type the name; one, in `ReleaseFlowTests`, needs
`opms_sip.dll`, which `tools/Build-Softphone.ps1` builds and this build did not. After the corrections and the fix of bug 42 a full build and 16 suites, of which 15 ended: 5,445 tests, 5,414 passed, 30 skipped, 1 failed, a
second line of the same source test (corrected, its suite's 10 attachment tests pass). Among them `OpenPmsApiTests` 2,249 passed, 24 skipped of 2,273; `UnitTests` 1,722, 3 skipped of 1,725; `FB2Tests` 434, 2 skipped of
436; `ProjectFileTests` 171, 1 skipped of 172; `MiddleTierMockTests` 152; `NoHqTests` 147; `BAUDITTests` 87; `BTASKTests` 57; `M2RECURTests` 55; `P262MiscTests` 46; `BDBMTests` 30; `FormatParityTests` 21.

**`UiRefreshTests` did not end in either run**: it stopped in `BlockingWindows_HaveTheirs_AndTheBarsBehindStillWork`, a test of the visit's bars, which click what is on the screen. Without that test: 594 tests, 502 passed,
90 skipped, 2 failed, both of the same class. Another working tree failed the same three the same evening, and nothing they use was changed here. To be run again with the screen free. Not run: `WindowChecksTests`, and
`-Mode Full`.

The release-note lines are in [next.md](../release-notes/next.md).
