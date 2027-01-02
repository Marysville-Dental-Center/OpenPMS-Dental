# Tasks, commlog and alerts onto the OpenPMS API (API-MIGRATE, track M-I)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0; the program's side was built on 2026-12-23 (7.1, [MA-ROUTE-TASKS](../port-notes/MA-ROUTE-TASKS.md)), against the specification `fe8ef7e`.
The questions of section 10 are answered. The program's own bugs of section 9 are fixed ([BUGS-TASKS](../port-notes/BUGS-TASKS.md)), and sections 2 to 4 say what the program does since then; line
numbers are those of the commit below.

Read against the program at `617fed054`, the specification `8e375d1` and the service `653ad02`. Paths: `DI/` is `OpenPmsDentalBusiness/Data Interface/`, `B/` is
`OpenPmsDentalBusiness/`, `F/` is `OpenPmsDental/Forms/`, `MM/` is `OpenPmsDental/Main Modules/`, `UC/` is `OpenPmsDental/User Controls/`, `Frm/` is `WpfControlsOD/Frms/`.
"Signal X" is a `signalod` row of `InvalidType.X`; "mark" is a `taskunread` row; "history" is a `taskhist` row; "by user" is the preference `TasksNewTrackedByUser`.

## 1. Summary

1. 17 tables: 15 to move, 1 that is the server's own (`commloghist`), 1 shared by every area (`signalod`, which gets no operation). About 170 call sites write them from outside their own classes.
2. A task save is many statements today: about 20 for a new task in a list two levels deep, 9 to 12 for a note, 6 for Done (section 4.1). Each becomes **one** call, so unread marks
   and pop-ups get
   faster at the writer. At the reader the periodic check stays as it is until reads move; then an event replaces it.
3. Hard: (a) who gets a mark and a pop-up depends on **which button** was pressed, not on the change: the caller must say it (`Notify`); (b) a new task is written before its window
   opens, for its number;
   (c) a finished repeating reminder makes the next one, with dates computed by the program's own rules (3.2.4).
4. The served `createTask` and `finishTask` miss log lines, signals and marks (5.2), and `finishTask` refuses repeating reminders.
5. Commlogs: 32 calls that write them, in 9 areas, and 4 writers in the service. One operation, `createCommlogs`, serves them all (3.5.3). Texts, e-mails, calls and CRM notes are
   **not** commlogs; they are already the API's.
6. Alerts: the program still raises two kinds (a cleared signature, a Pearl error) and one that only its direct e-mail code can raise. All others are the API's workflow alerts
   already.
7. Build order: (a) correct `createTask` and `finishTask`, then tasks, notes, marks; (b) lists, subscriptions, archive; (c) commlogs; (d) alerts, staff messages; (e) legacy
   repeating tasks, maintenance.
8. The area can be switched on alone. Its ties are small (section 8): other areas' windows that write a commlog or an alert call this area's operations from the first day.

## 2. Tables

| Table | Verdict | Notes |
|---|---|---|
| `task` | kept | `TriagePosition` is never written by a window; `TaskListNum` -1 is a new task not saved yet |
| `tasknote` | kept | `DateTimeNote` is always the server's time on insert, whatever the row says (`B/Crud/TaskNoteCrud.cs:104`) |
| `tasklist` | kept | |
| `tasksubscription` | kept | only `TaskListNum` is used; `TaskNum` is always 0 |
| `taskunread` | kept | no unique key on task and user: duplicates are possible |
| `taskancestor` | kept, derived | one row per list from the task's own to the trunk; no operation of its own |
| `taskhist` | kept | written with a save; deleted by date in Backup |
| `taskattachment` | kept | points at a `document` (M-H) or holds text |
| `commlog` | kept | |
| `commloghist` | not in the practice's database | the server keeps a version with each change of an entry in a table of its own, and the commlog's window shows them ([parity-web.md](parity-web.md), section 11). Question 3 |
| `alertitem`, `alertread` | kept | |
| `alertsub` | kept | saved with a user (Edit User, Copy User): the windows are M-K's, the operation is here |
| `alertcategory`, `alertcategorylink` | kept | cached (`AlertCategories`, `AlertCategoryLinks`) |
| `sigmessage` | kept | staff messages (the message lights). Buttons and elements (`sigbutdef`, `sigelementdef`) are M-A's |
| `signalod` | **shared** | every area's refresh signals; inserted only, purged by the API (3.8). No operation |

What the rough count listed wrongly: `task` in `DI/Tasks.cs:1464,1467` is in a comment. What it missed: `commlog.ReferralNum` in `DI/Referrals.cs:426` (merge),
`userod.TaskListInBox` written by archiving a list
(`DI/Userods.cs:805`), and three note tools of Database Maintenance that name `commlog` in lists (3.9).

### 2.1 Dead writers of kept tables (no caller: remove, do not move)

`TaskHists.UpdateTaskNums`, `Delete`; `TaskSubscriptions.DeleteMany`, and `UpdateTaskListSubs` with a new list (only 0 is passed); `TaskAttachments.Update` with two arguments;
`AlertItems.Upsert`,
`CreateAlertsForNewWebmail` (with its `Sync`); `AlertReads.Update`, `Delete`, `DeleteForAlertItem`, `Sync`; `AlertSubs.Insert`, `Update`, `Delete`; `CommlogHists.Delete`,
`DeleteForCommlog`;
`AlertItems.CreateGenericAlert` (six calls, all in `PrefL.TryInstallOpenDentalService`, which nothing calls but a test keeps); `EdgeExpress.CNP.ReconcilePending` with
`InsertLateResultAlert`
(`B/WebBridges/EdgeExpress.cs:1305,1370`; the API's job does it, only tests call this one); `TaskAncestors.SynchAll` belongs to version 5.5's
upgrade: step 2026122210 set
its preference, and only tests call it now (bug 32). `Commlogs.GetIncompleteEntry`, `GetDateTimeOfLastEntryForPat` and the triage code (`Tasks.TriageTaskListNum`, `GetOfficeDowns`) are reads for
Open Dental's own office.

## 3. Writers

### 3.1 Who may do what with a task

No writer class checks a permission; the windows do. **The list below is the rule to build.** "Own task" (`FormTaskEdit.LoadTask`, `F/FormTaskEdit.cs:119-134`): the user made it,
it is in the user's own inbox,
and nobody else added a note.

| Action | Who | Where |
|---|---|---|
| Add a task, add a note, send, reply, copy, cut and paste, Send to Me, set priority, mark Done, reopen, mark read | anyone signed in, also on another person's task | everywhere |
| Change the description or the short description | own task, or `TaskEdit`. Without it the boxes are read only; **every other field can still be changed** | `F/FormTaskEdit.cs:141-150` |
| Change the author | anyone, by signing in as the new author (`FormLogOn`, simple switch). New task: "From User cannot be changed on new tasks. Save the task first." | `:810` |
| See the task's history (Audit) | `TaskEdit` (button hidden) | `:373` |
| Change a note, **also one's own** | `TaskNoteEdit` (with its refusal message on opening) | `F/FormTaskNoteEdit.cs:36` |
| Delete a note | `TaskDelete` | `:39` |
| Delete a task | `TaskDelete`; the author has no exception | `F/FormTaskEdit.cs:135`, `UC/UserControlTasks.cs:2512` |
| Add a task list | `TaskListCreate` | `UC/UserControlTasks.cs:1702` |
| Change, move, archive, unarchive, delete a list | anyone | `:1904`, `:1974`, `:2952`, `:2465` |
| Subscribe, unsubscribe | the signed-in user, for themselves | `:2851`, `:2871` |
| Add an attachment; change or delete one | anyone; `TaskEdit`, except on a new task | `F/FormTaskAttachmentEdit.cs:145` |
| Setup > Manage > Tasks (preferences, inboxes) | `Setup`; log `Setup` "Task" | `MM/FormOpenDental.cs:5381` |

**Read-only tasks** (`task.IsReadOnly`). The box that sets it is hidden (`F/FormTaskEdit.cs:384`), so new ones only come from data. `Tasks.IsAuthorizedOrOwner` (`DI/Tasks.cs:25`):
a new task; `EditReadOnlyTasks`; or the user made
it, it is in their inbox (or in no list), and nobody else added a note. For a read-only task:
- **finishing it (Done)** is only for its author, the user whose inbox holds it (its list is `userod.TaskListInBox`, never 0) or `EditReadOnlyTasks`, everywhere (owner, 2026-12-22, question
  2). One rule, `Tasks.IsFinishAllowed`, for the task window, the task list, the Chart's Set Complete and the reminders in the Appointments module; `Tasks.Update` refuses the rest
  whoever calls it, before anything is written. The refusal is the program's for a missing permission: "Not authorized.", "A user with the SecurityAdmin permission must grant you
  access for:", "Edit Read Only Tasks" (the window and the menus only grey Done);
- everything else in the window is off but Copy, Audit and Subscribers; Send To only for `IsAuthorizedOrOwner`; its notes do not open, its attachments open read only (also from the
  task list's menu, bug 35);
- in the task list Delete, Cut and Priority are off for everyone; Send to Me for `IsAuthorizedOrOwner` and for the user whose inbox holds it;
- marking it read stays anyone's.

**Another person's inbox** (by user only): the New box is off and shows that person's mark (`F/FormTaskEdit.cs:226-236`). Marking read there: "Not allowed to mark off tasks in
someone else's inbox."
(`UC/UserControlTasks.cs:2303`, `MM/ControlAppt.cs:1930`). A future reminder: "Not allowed to mark future Reminders as read." (`UC/UserControlTasks.cs:2309`).

The specification differs: `updateTask` asks `TaskEdit` for every field; a user may edit their own notes; deleting a note asks `TaskNoteEdit`; list changes ask `TaskListCreate`;
attachments always `TaskEdit`. The
program is right in each.

### 3.2 `task`

#### 3.2.1 The rules of a save

`Tasks.Update(new, old)` (`DI/Tasks.cs:1152`), in this order:

1. `Validate` (1276). Refusals, thrown as text and shown in a box:
   "Task cannot be tagged repeating and also have a date." / "Tasks that are repeating must have a status of New." / "In repeating tasks, only the main parents can have a task
   status." (repeating, in a list, with a
   date type) / "Not allowed to save changes because the task has been altered by someone else." (`WasTaskAltered` reads the row again and compares every column a user can change;
   bug 20) / a read-only task finished by somebody who may not (3.1).
2. The log lines (3.2.2), **before** the update.
3. When the status became Done and `ReminderGroupId` is not empty: `CopyReminderToNextDueDate` (3.2.4).
4. The whole row is updated.
5. When `TaskListNum` changed: `TaskAncestors.Synch` (delete the task's rows; one row for each list up to the trunk).

`Tasks.Insert` (1385) makes the three first checks, inserts (`DateTimeOriginal` is the server's time) and writes the ancestors. It writes no log line and no mark. `Tasks.Delete`
(1431): `securitylog.FKey` to 0 where
`PermType` 66 (`TaskNoteEdit`) named the task; then `task`, `taskancestor`, `tasknote`, `taskattachment`, `taskunread`. History stays. No in-use check.

#### 3.2.2 Log lines (`Tasks.TaskEditCreateLog`, 1527)

Patient: the task's patient, or its appointment's (0 when that is gone). `FKey` the task. Type `TaskEdit` unless given.

| Text | When |
|---|---|
| `New task added` | first save; then no other line of `Validate` |
| `Task marked done`, `Task marked new` | the status changed to it (nothing for Viewed) |
| `Task description edited` | |
| `Changed user from <old user name>` | |
| `Task object type changed from patient #<number> to object type patient #<number>`; `... from appointment for patient #<number>  <date time>  <procedures> ...`; `(appointment deleted)`; `from none`; `to object type none.` | the patient or appointment changed. The patients are record references (`RecordReferenceText`), in the program and in the API: logs hold numbers. The program stored their names until bug 13 was fixed |
| `Task moved from Main`; `Task moved from <list name>` | the list changed (a deleted list: its record reference) |
| `Deleted task` (from the trunk); `Deleted task from tasklist <list name>.`; `Deleted task from tasklist. Task list no longer exists.` | before the delete |
| `TaskDelete`, patient 0, `FKey` 0: `Task <n> deleted` | after it (`RecordReferenceText`, first letter raised), also for a new task that was cancelled |
| `TaskNoteEdit`: `Added task note`, `Task note changed`, `Automatically added task note: Returned Call`; `TaskDelete`: `Deleted note from task` | 3.3 |
| `Copied Task Note` | Copy button in the window (`F/FormTaskEdit.cs:839`) |
| `TaskReminderPopup`: `Reminder of task <n> shown to the user` | each time a reminder pops up on a computer (`MM/FormOpenDental.cs:3808`) |

No line for priority, category, short description, reminder fields, dates, read marks, attachments, or a pasted copy.

#### 3.2.3 Writers

"Pop-up" is signal TaskPopup on the task **and** `TaskUnreads.AddUnreads` (3.4). Signals "list" and "task" are TaskList (key = the list) and Task (key = the task).

| Writer | Writes | Pop-up | History | Signals |
|---|---|---|---|---|
| New task: `F/FormApptEdit.cs:1400`, `F/FormTaskSearch.cs:323`, `MM/ControlChart.DictatedLists.cs:240`, `MM/FormOpenDental.cs:2566`, `UC/UserControlTasks.cs:1772` | an empty row in list -1 before the window opens, author 0 | no | no | none |
| Edit Task, Save, Send To, Reply, Go To | 4.2 | by button | yes, if anything or a note changed; not for a new task | list, task; old list; TaskAuthor for the old and the new author when it changed; TaskPatient for the old and the new patient when it changed |
| Edit Task, extra lists of Send To (`SaveCopy`, `F/FormTaskEdit.cs:1312`; also `F/FormApptEdit.cs:1410`, `MM/ControlChart.DictatedLists.cs:251`) | a copy per list, a new reminder group when it is a reminder, notes, attachments | yes, but a copy for the user's own inbox opens on their screen instead, with no mark | no | list |
| Edit Task, X or Cancel on a new task (`:1500`) | the task deleted | | no | none; the `TaskDelete` line |
| Edit Task, closed without saving after a note was added to a Done task (`:1525-1537`) | status Viewed and no `DateTimeFinished`, nothing else (bug 33); an error is silent | yes | yes (`IsNoteChange`) | as a save |
| Delete: window `:1175`, list `UC/UserControlTasks.cs:2465` | 3.2.1 | no | yes, `UserNumHist` who deleted it | list, task |
| Done: list `UC/UserControlTasks.cs:1872`; reminders grid `MM/ControlAppt.cs:1969`; Chart's Set Complete `MM/ControlChart.cs:1334`; all three `Tasks.MarkDone` | status Done; `DateTimeFinished` now, to the second (a task already Done keeps its time); then all marks deleted | no | yes | task |
| Send to Me `UC/UserControlTasks.cs:2202` ("You do not have an inbox.") | the list | **no**, the task opens at once | yes | old list, new list, task |
| Paste after Cut `:2094` | list, `DateTask`, `DateType`, `IsRepeating`, `FromNum` 0; a new reminder group | yes, also for the user | yes, `Descript` replaced by `This task was cut from task list <path> and pasted into <path>` | old list, task, new list |
| Paste after Copy `:2172` | a new task with the notes and their own times (insert, then update); **no attachments** | yes | yes, `This task was copied from task <n> in task list <path>` | task, list |
| Priority (menu) `:2936` | `PriorityDefNum` | no | yes | task |
| Mark read, not by user `:2325`, `MM/ControlAppt.cs:1953` | status New to Viewed | no | **no** | task |
| Withdraw a predetermination `DI/PredetPreAuths.cs:301` | a new task with its text, `DateTimeEntry` now, no priority | marks only (bug 22) | no | task |
| The next reminder `DI/Tasks.cs:1183` | 3.2.4 | yes | no | (pop-up) |
| Dated tabs of the legacy repeating tasks `UC/UserControlTasks.cs:928,996` | 3.2.5 | no | no | none |
| Archive a list `DI/Tasks.cs:662` | `ReminderType` 0 for the list's own tasks | no | no | 3.7 |

Paste refusals: "Not allowed to move because the task has been altered by someone else."; "Tasks may not be pasted directly to the trunk of this tab.  Try pasting within a list
instead."; copying an open task of an appointment
while `TasksForApptAllowMultiple` is off: "Not allowed to copy Tasks with Appointments attached."

#### 3.2.4 Reminders

- A task is a reminder when `ReminderGroupId` is not empty, `ReminderType` is not 0 and the preference `TasksUseRepeating` is off. The group is 20 random letters and digits, tried
  until no task has it (`DI/Tasks.cs:648`).
  `DateTimeEntry` is when it is due.
- Saving with type Once: due at the date and time chosen. A new repeating one whose time has passed: `CalcTaskForwardDate`.
- **The next one** (`CopyReminderToNextDueDate`, 1168). Not for Once; not when the group has a task with a later `DateTimeEntry`. A copy of the task: new number, New,
  `DateTimeFinished` empty, `DateTimeEntry` moved forward, inserted (no log line,
  no notes, no attachments), then `AddUnreads` (a future reminder marks the acting user too), then signal TaskPopup. It is made **before** the finished task is updated.
- **Moving forward** (`CalcTaskForwardDate`, 1193). A frequency below 1 counts as 1. `floor` = today, or the task's own date when that is later. Steps are repeated until the date is after `floor`:
  Daily: + frequency days. Weekly: until also a ticked weekday (none ticked: the weekday of the date it starts from); from a Sunday - 6 + 7 x frequency days, else + 1 day. Monthly and
  Yearly: + frequency months or years, the day being the task's own, the time kept. The task's own day is worked out once, before the first step: when its date is the last day of its
  month, the highest day of the month among all tasks with its `ReminderGroupId` (its own day when that is higher, or without a group), else the day of its date; in each month it is
  cut to the month's length.
  Types are tested in this order (Daily, Weekly, Monthly, Yearly).

#### 3.2.5 Legacy repeating tasks (only with the preference `TasksUseRepeating`)

Opening the By Date, Week or Month tab at its trunk **writes**, on every refresh (`UC/UserControlTasks.cs:905-1000`): (1) each list shown that came from a repeating one (`FromNum`)
with no task marked done is deleted with everything in it
(`DeleteEntireList`); (2) each task with `FromNum` that is still New is deleted; (3) each repeating list of that date type without a copy on that date is duplicated with its lists,
tasks and notes (`DuplicateExistingList`, always a copy, whatever is on the clipboard: bug 8); (4) the same for
repeating tasks. No log, mark or signal. Two computers opening the same date at once can make two copies.

### 3.3 `tasknote`

`F/FormTaskNoteEdit.cs`, each at once, whatever becomes of the task's window. Checks: "Please enter a note, or delete this entry."; "The task for this note was deleted."; "Please
fix date.".
- **Add** (`:95`): log `TaskNoteEdit`. **Change** (`:103`; text or date): log. An unchanged note writes nothing. **Delete** (`:53`; "Delete?"): log `TaskDelete`.
- After each, the task window (`F/FormTaskEdit.cs:505-546`): signal TaskPopup, `AddUnreads`, then list and task. On a task that was Done when opened, the Done box is cleared, so
  closing the window in any way makes it Viewed.
- The history row for notes comes once, when the window closes (saved or not), with `IsNoteChange` 1.
- Copies: `SaveCopy` (bug 15), paste, `DuplicateExistingList`.

### 3.4 `taskunread`

| Method | What it writes | Called |
|---|---|---|
| `AddUnreads(task, acting user)` (`DI/TaskUnreads.cs:61`) | Nothing when the task is gone or Done. Then a mark for: the author, unless it is the acting user; **the acting user when it is a reminder due in the future**; every user subscribed to its list or a list above it, but the author and the acting user. Never a second mark for the same user | with every pop-up above |
| `SetRead(user, tasks)` (45) | deletes the user's marks | Save with New unticked (by user); the check box and Mark Read; the "read" column of New for User; closing Edit Task (not by user); subscribing, unsubscribing |
| `SetUnread(user, task)` (151) | one mark when there is none | Save with New ticked; Save of a future reminder |
| `DeleteForTask` (183) | all marks of the task | Done |
| `InsertManyForTasks` (24) | marks without looking for existing ones | subscribing (3.6) |

By user is **off** in a new database (`db/init/new-database.sql`). Then New is the task's status, shared by all; marks are still written, and the New for User tab still reads them.

### 3.5 `commlog`

#### 3.5.1 The Commlog window (`Frm/FrmCommItem.xaml.cs`)

- **Permission.** New: `CommlogCreate`, on opening. Existing: `CommlogEdit` with its date limit against the entry's `CommDateTime` as opened; without it Save and Delete are off.
  The author has no exception.
- **Checks**, joined under "Please fix the following error(s):": "Date / Time is required", "Date / Time is invalid", "End date is invalid"; with the preference
  `EnterpriseCommlogOmitDefaults` also "Type is required.",
  "Mode is required.", "SentOrReceived is required.". A blank note is allowed, except in the window that always stays open. "Error saving signature."
- **Save** (280): insert and log `CommlogCreate`, or update of the whole row and log `CommlogEdit`; both lines have **empty text** and `FKey` 0. An existing entry is updated and
  logged even when nothing changed; so is a new one after its first autosave.
- **A type that is hidden now** is not in the list; an entry that has it keeps it (bug 36).
- **The program closing** (`SaveWork`, `MM/FormOpenDental.cs:6981`). Without asking (all workstations shut down, an automatic log off): each open entry with unsaved changes that the user
  may save is saved, and a new one that has a note; one that did not change, a new blank one and one whose Save is off are not. With the question (the user closes or logs off): the
  windows beside the program ask for themselves, and only the window that always stays open is saved, when it has a note (bug 25).
- **Autosave** (313; preference `CommLogAutoSave`, new entries only): every 10 seconds when something differs. First time: insert, log `CommlogCreate` "Autosave"; then updates
  without a line. Closed without Save: the entry is deleted, log
  `CommlogEdit` "Autosaved Commlog Deleted".
- **Delete** (466; "Delete?"): refused with "Not allowed to delete a commlog attached to a text message." when `smsfrommobile.CommlogNum` names it (`DI/Commlogs.cs:149`); log
  `CommlogEdit` "Delete".
- **Signature.** Its key is the author's number, date and time, mode, direction and note (224). Changing any of those, or the type, clears it. Signing makes the signer the author.
- No signal: another computer sees a commlog when it opens the patient again.

Opened from: the toolbar and eCW's button (`MM/FormOpenDental.cs:2399`, `MM/ControlChart.cs:7418`), the Account's and Chart's lists (`MM/ControlAccount.cs:741`,
`MM/ControlChart.cs:2232`), Edit Appointment
(`F/FormApptEdit.cs:1035,1194`), a broken appointment (`OpenPmsDental/Logic/AppointmentL.cs:228`), the recall list (`F/FormRecallList.cs:472,1426`), automation
(`DI/Automations.cs:184`), Add Family (`Frm/FrmPatientAddAll.xaml.cs:1190`).

#### 3.5.2 Every writer, by area

T is `CommType`: `Commlogs.GetTypeAuto(x)` is the first definition of CommLogTypes whose value is `x`, else the first of the category, else 0. All of them set the date now and the
signed-in user, and **none checks a permission or writes a log line**, unless said.

| Area | Writer | T, mode, direction | Note |
|---|---|---|---|
| Here | the window (3.5.1) | as chosen | |
| Appointments (M-D) | Edit Appointment, Delete: patient note `F/FormApptEdit.cs:2196`, appointment `:2226` | APPT | `Deleted Pt NOTE from schedule, saved copy: ` + note; `Deleted Appt. & saved note: ` + procedures + `: ` + note. Asked first (`GetDeleteApptCommlogMessage`) |
| | the module, Delete `MM/ControlAppt.cs:1118,1145` | APPT | `Deleted Patient NOTE from schedule, saved copy: `; `Deleted Appointment & saved note: ` |
| | Unscheduled List, Delete `F/FormUnsched.cs:223` | APPT | `Deleted Appt. & saved note: `; one for each appointment with a note |
| | broken appointment (preference `BrokenApptCommLog`) | APPT, None | the window, with `Appt BROKEN for <procedures> <ddd> <date time>` |
| | appointment card printed `MM/ControlAppt.cs:4481` | MISC | `Appointment card sent`; inside the page's drawing code, so once for each time a page is drawn |
| | Confirmation List, postcards `F/FormConfirmList.cs:481` | MISC, Mail, Sent | `Confirmation postcard printed for <last, first>` and the address; one a row |
| Recalls (moved), M-C | recall and reactivation lists, after printing or e-mailing `F/FormRecallList.cs:1158` → `Commlogs.InsertForRecallOrReactivation` (`DI/Commlogs.cs:166`) | RECALL or REACT, Mail or Email, Sent | `Recall reminder.`, `Second Recall reminder.`, `Third ...`, `Recall reminder: <n+1>`; two spaces, the status name or `Status None`. **At most one a day** for the patient, type and mode; also an `ehrmeasureevent` ReminderSent, its text cut to 199 and `...` |
| | the lists' Commlog button and Set Status `:1434` | as the first | the window for the first patient; then the same entry, unsigned, for each other patient selected; none when it was deleted in the window |
| | Undo `F/FormRecallListUndo.cs:49` | | **deletes** every RECALL commlog of a day, whoever made it: `SecurityAdmin`; "Delete all <n> commlog entries?"; "Date is from more than one week ago.  Continue anyway?"; log `CommlogEdit` "Recall list undo tool ran", patient 0 |
| Patients (M-C) | Add Family `Frm/FrmPatientAddAll.xaml.cs:2946,3307` | MISC | the window's entry has no patient until the family is saved; then `PatNum` is set. Deleted when the window is cancelled |
| | referral commlogs `Frm/FrmCommReferral.xaml.cs:97,100` | a CommLogReferralTypes definition or 0 | no patient, `ReferralNum`, `CommReferralBehavior`; a blank note saves nothing; `ReferralEdit` to read and to save, for a referral not saved yet `ReferralAdd` too ([2026-12-26](../decisions/owner-questions.md#six-permissions-add-user-and-the-unearned-list-2026-12-26)), no line. Added to a new referral: saved with `ReferralNum` 0, set later, deleted on Cancel (`Frm/FrmReferralEdit.xaml.cs:332,440,468`). Deleted with the referral (`:351`), moved with a merge (`DI/Referrals.cs:426`) |
| Insurance (M-F) | discount plan dropped `F/FormDiscountPlanSubEdit.cs:95`, `MM/ControlFamily.cs:444`, `DI/DiscountPlanSubs.cs:186` | MISC | `Subscriber note from dropped discount plan, saved copy: ` + note |
| Ledger (M-J) | many repeating charges at once `F/FormRepeatChargeEditMulti.cs:102` | FIN | `From Multi Repeat Charge Edit: ` LF `ProcCode: <c>, Old Charge Amount: <a>, New Charge Amount: <b>` |
| | failed recurring charge `DI/RecurringChargeFailEmails.cs:252` | FIN, Email, Sent | `Recurring charge declined. E-mail sent to <address> (card ending in <4>, <amount>).` The API's job writes the same; whether the program still runs charges itself is M-J's |
| Images, letters (M-H) | letter merge, Print and Preview `F/FormLetterMerges.cs:346,454` | MISC, Mail, Sent | `Letter sent: <letter>. ` |
| Texting | CallFire `F/FormTxtMsgEdit.cs:129` | TEXT, Text, Sent, end = now | `<phone>,<message>` without commas; log `CommlogEdit` "Insert Text Message" (bug 28) |
| Bridges | Paperless Technology's file watcher `WpfControlsOD/Bridges/PaperlessTechnology.cs:372` | MISC, None, Received | what could not be imported |
| HL7, eCW, web services | **none** writes a commlog (searched) | | |

**Written by the service already:** `setRecallStatus` with `CommlogMode` (the once-a-day rule and the EHR event included; the program's recall list does not use it yet), the
attendance policy (`workflow/attendance.rs:429`), Podium
(`workflow/podium.rs:322`), the recurring charge's failure e-mail (`fail_email.rs:508`). Merge Patients moves them. **Already the API's and never commlogs:** texts, calls,
voicemail, e-mails and the CRM's notes (`/comm`, e-mail area).

#### 3.5.3 One operation for all of them: `createCommlogs`

`{Items[1..500]}`, each `{PatNum or ReferralNum, CommDateTime (null: now), TypeAuto or CommType, Mode_, SentOrReceived, Note, DateTimeEnd, CommSource, ProgramNum,
CommReferralBehavior, Signature...}` and one `Origin`:

| `Origin` | Permission | Log line | Rule |
|---|---|---|---|
| `Window` | `CommlogCreate` | `CommlogCreate`, empty text | |
| `Autosave` | `CommlogCreate` | `CommlogCreate` "Autosave" | |
| `RecallList`, `ReactivationList` | none | none | one a day for each patient, type and mode: answers the existing one, `Created` false; the EHR event |
| `TextMessage` | `TextMessageSend` | `CommlogCreate` "Insert Text Message" | |
| `Appointment`, `Postcard`, `Letter`, `DiscountPlan`, `RepeatingCharge`, `Import` | none | none | |
| `Referral` | none | none | `ReferralNum` 0 allowed: a new referral's |

All checks for all items first; one insert with several rows; one `commlog.created` for each. `GetTypeAuto` is the service's, so a caller sends the name, not a definition. The
specified `createCommlog` stays and is one item with
`Origin` Window. A signature is sealed by the API, as the other areas' signatures are when they move (owner, 2026-12-22). An operation of another area that saves a note itself
(`deleteAppointment` with `SaveNoteInCommlog`, `savePatientEdit`) calls the same function inside the service.

### 3.6 `tasklist`, `tasksubscription`, `taskancestor`

`ValidateTaskList` (`DI/TaskLists.cs:436`): "TaskList cannot be tagged repeating and also have a date."; "A TaskList with a date must also have a type selected."; "In repeating
tasklists, only the main parents can have a task status."

| Writer | Rule |
|---|---|
| Add `F/FormTaskListEdit.cs:113` | log `TaskListCreate`, patient 0: `<name> added`. Refused before: "Not allowed to add a task list to the trunk of the user tab.  Either use the subscription feature, or add it to a child list."; "Not allowed to add items to the 'New' tab."; "Not allowed to add a task list to the 'Patient Tasks' tab."; "Not allowed to add a repeating task list here. ..." |
| Edit `:124` | the whole row, no log line. The caller signals the parent list, also after Cancel (`UC/UserControlTasks.cs:1910`) |
| Cut and paste `:1974-2084` | "Cannot cut and paste a task list into itself.  Please move it into a different task list."; "Not allowed to paste directly to the trunk of this tab.  Try using the subscription feature instead."; with filters on, "Task filters are turned on in this task list or one of its sub lists.  Pasting will cause filtered tasks to move as well.  Affects all users.  Continue?" `MoveTaskList` (2375): the list, then every list below it (`Parent`, `IsRepeating`, `FromNum` 0, dates), and the ancestors of all their tasks. Into a list below itself (`MoveListIntoAncestor`, 2359): its direct lists go up to its old parent first (bug 6). Subscriptions stay. Signals: the old and the new parent, not for the trunk |
| Delete `:2465` | "Not allowed to delete a list unless it's empty.  This task list contains:" and counts of normal tasks, reminder tasks, filtered tasks, task lists; "Not allowed to delete task list because it is attached to a user inbox."; "Delete this empty list?". Subscriptions first, then `TaskLists.Delete` (`DI/TaskLists.cs:478`), which checks again: child lists ("Not allowed to delete task list because it still has child lists attached."), tasks ("... still has child tasks attached."), `userod.TaskListInBox`. No log line. Signal: the parent |
| Archive (2952; "Archiving a task list will remove all Subscribers. Continue?") `DI/TaskLists.cs:586` | status 1; `ReminderType` 0 on its tasks; its subscriptions deleted; `userod.TaskListInBox` 0; signal Security; then the parent's. No log line |
| Unarchive `:601` | status 0 only; signal: the parent |
| `TrySubscList` (`DI/TaskSubscriptions.cs:46`) | "User already subscribed."; else the row; then the user's marks on reminders newly in reach whose time has passed are deleted; then a mark on each **future** reminder in the list and the lists below it (without following a list already subscribed to), when not done and not unread. "Done". No signal, no line |
| `UnsubscList` (121) | the row; then the user's marks on future reminders no longer in reach are deleted |

Inboxes: `F/FormTaskInboxSetup.cs:98` saves `userod` (M-K). Pop-ups blocked per list and the two task options are `userodpref` rows (`F/FormTaskListBlock.cs:264`,
`F/FormTaskOptions.cs`): M-K.

### 3.7 Alerts

**Who writes what today**

| Alert | Raised by | Cleared by |
|---|---|---|
| `SignatureCleared`: "Procedure Note Changed for PatNum: ...", "Group Note Changed ...", "Locked ... Note Changed ..." | the program, for a signer who subscribes to the type: `F/FormProcEdit.cs:2851`, `F/FormProcEdit.NoteMerge.cs:147`, `F/FormProcGroup.cs:978,1029`, `F/FormProcNoteAppend.cs:129`, `MM/ControlChart.NoteInRow.cs:1145` | staff |
| `Pearl`: `<patient>, <category> folder, <file>.`, details in `ItemValue` | the program, for the user who sent the image (`B/Bridges/Pearl/Pearl.cs:522`) | staff |
| Generic: "The following email address needs to sign in to Microsoft 365 again: ..." | the program's direct e-mail code (`B/WebBridges/Microsoft365/Microsoft365Session.cs:719`), once a day for a mailbox. The e-mail area is routed; that no other path reaches it is not verified | staff |
| `CallbackRequested` | nobody any more | the program (`DI/Appointments.cs`, six places) and the service (`crates/core/src/signals.rs:156`) |
| `PredeterminationNotSent` | nobody any more | `DI/PredetPreAuths.cs:257` |
| maintenance, stock (types 126, 127, 118, 119) | nobody; older computers might | the service's jobs, each run |
| maintenance due, stock, clock, radiology orders, a job's failure, e-mail, claims, card results... | **the API**, as workflow alerts, in its own table | the API; Acknowledge and Resolve with Workflow Setup |
| "a new version is available" | this computer only; not stored | |

The Alerts window (`F/FormAlerts.cs`) lists both. Its count reads the program's alerts every `AlertCheckFrequencySeconds` (180) and the API's alerts on `workflow.alert.*`.

**Writes of the window** (`MM/FormOpenDental.cs:6675-6722`): Mark Read, Open and View Details insert an `alertread` for each alert not read yet (the row shown and its duplicates);
Delete, for alerts that allow it ("This will delete the alert for all
users. Are you sure you want to delete it?", or with the number), deletes the read marks, then the alerts; Acknowledge does Delete or else Mark Read on each selected one. No
permission, no log line, no signal.
Closing some windows opened from an alert sends signal AlertItems (`:6712`), which nothing reads any more: drop it.

**Who sees an alert** (`AlertItems.GetAlertsItemsForUser`, `DI/AlertItems.cs:108`): the types of the categories the user subscribes to at this clinic (or at all, `ClinicNum` -1),
alerts of this clinic; alerts for all clinics (-1) whose type is in any of
their subscriptions; and every alert addressed to the user. Two alerts equal in every field but the number are shown as one.

**What is left for this area:** the two kinds above, read marks, deletes, categories and subscriptions. *Decided:* they stay `alertitem` rows, so nothing changes on screen; the
signature alert is written by the API inside the note's save (M-B, M-D) and the Pearl alert by
`createAlertItem`. A later release may make both workflow alerts with a recipient and retire the four tables; that is not part of the move.

**Categories** (Setup > Users and Security > Alert Categories, `SecurityAdmin`, log `SecurityAdmin` "Alert Categories" on closing): Copy and Duplicate insert the category with `(Copy)` added and its
links (`F/FormAlertCategorySetup.cs:119`); Save replaces the links (`Crud.Sync`) and updates the name
(`Frm/FrmAlertCategoryEdit.xaml.cs:64`); Delete ("Are you sure you would like to delete this?") removes both. Built-in ones cannot be changed ("You can only edit custom alert
categories."). Signals AlertCategories, AlertCategoryLinks (bug 23).
Types marked as Open Dental's own are not listed, so saving a category drops its links to them: the API does the same (nothing raises them).

**Subscriptions:** Edit User replaces the user's rows with categories x clinics; -1 is "All", 0 "HQ"; without clinics `ClinicNum` 0 (`F/FormUserEdit.cs:517-556`). Copy User copies
them (`DI/Userods.cs:989`). The Central Manager neither reads nor writes them (bug 24).

### 3.8 `signalod` and `sigmessage`

**Signals.** The program inserts them from 216 places and through 420 `DataValid.SetInvalid` calls. The API inserts the same rows for what it does (Task, TaskPopup, TaskList,
TaskPatient, Appointment, Prefs, Security, Referral, and its areas' own), and since SIGNAL-PURGE it alone deletes
the old ones ([signal-purge-api.md](signal-purge-api.md)). Rows are only inserted (the purge and one maintenance check delete), so two writers do no harm; it is the one exception
to "one writer per table" and it ends with the reads.

| Signal | Until the reads move |
|---|---|
| of a save routed to the API | written by the API, never by the program too |
| of an area still direct | the program's |
| of this area's tables | the API's, from this area's switch: Task, TaskPopup, TaskList, TaskAuthor, TaskPatient, SigMessages, AlertCategories, AlertCategoryLinks |
| ShutDownNow, ActiveInstance, Print, the kiosk's, and any the program sends to other computers and not for a changed row | the program's to the end; they need events of their own when reads move (M-K) |
| AlertItems | dropped |

`signalod` gets no create operation: the specification excludes it, rightly.

**Staff messages** (`sigmessage`, no permission, no log line):

| Writer | Rule |
|---|---|
| Send, or a click on a ready message `MM/ControlManage.cs:516,564` | "Please type in a message first."; text, to, from, extra, message; `MessageDateTime` by the server; signal SigMessages with the message |
| a light button `MM/FormOpenDental.cs:3138` | the button's elements, `ToUser` the text of its user element; the same signal |
| Ack in the grid `MM/ControlManage.cs:481` | "Please select at least one item first."; `AckDateTime` the server's time, a call and a signal for each |
| a click on a lit button `MM/FormOpenDental.cs:3120` → `SigMessages.AckButton` (`DI/SigMessages.cs:70`) | every open message not newer than this computer's last signal, one of whose elements has that `LightRow`; one signal for each |

### 3.9 Many rows, tools, maintenance

| Tool | What it writes |
|---|---|
| Backup, remove old data `F/FormBackup.cs:713` | `taskhist` with `DateTStamp` on or before the date; log `Backup`: `TaskHists on/before <date> deleted.`; " TaskHist entries." |
| Merge Patients | `task.KeyNum`, `taskhist.KeyNum`, `commlog.PatNum`: the API's already |
| Database Maintenance (`DI/DatabaseMaintenances.cs`) | `SignalInFuture` 10317, `SigMessageInFuture` 10343: rows with a future time deleted. `TaskListsAbandonedRepeating` 10513: `FromNum` of a list that is gone cleared. `TaskListsWithCircularParentChild` 10551: a list `FIX TASKLISTS` is added and every list of a ring put in it (bug 30). `TasksCompletedWithInvalidFinishDateTime` 10605: the last note's time, else `DateTimeEntry`. `TaskSubscriptionsInvalid` 10645, `TaskUnreadsWithoutTasksAttached` 10673: rows without a parent deleted |
| the same, notes | `commlog.Note`: null characters (126), too many blank lines and tabs (611), characters GDI+ cannot draw, unsigned entries only (`DI/DatabaseMaintenances.InvalidCharsGdi.cs:33`). `PatientMissing` 11216: `commlog.PatNum` 0 without a referral |

## 4. Saves

### 4.1 Speed: statements today, calls after

A statement is one round trip to the database. `d` is how deep the list is (2 is usual). Security-log internals are not counted.

| Action | Written today | Read today | Statements | After |
|---|---|---|---|---|
| New task saved | empty task, its ancestors; then marks, log, task, ancestors, 5 signals | the task again, subscribers, `d`+1 lists | about 16 + 2`d` | `createTask`: 1 |
| Note added | note, log, marks (the author's: 2 more), 3 signals | task twice, subscribers, notes | 9 to 12 | `createTaskNote`: 1 |
| Task opened | **nothing** (by user: the mark goes on Save, or on the check box) | list, attachments, notes (up to 3 times), inbox, mark, patient or appointment | 6 to 9 | as today until reads move, then `getTaskEdit`: 1 |
| Saved unchanged (= read) | mark deleted, 2 signals | none | 3 | `markTaskRead`: 1 |
| Check box | mark deleted, 1 signal | mark, inbox | 4 | `markTaskRead`: 1 |
| Sent to another list | mark, log, task, ancestors, history, marks, 4 signals | as a save | about 14 + 2`d` | `updateTask`: 1 |
| Done | log, task, marks, history, 1 signal | the task | 6; a repeating reminder about 9 + 2`d` more | `finishTask`: 1 |
| Reminder comes due | one log line on each computer that shows it; the mark stays until read | its notes, all the user's lists with their counts, for a list not subscribed to directly up to (subscriptions x `d`) single reads, blocked lists | 4 to 30 | one background call, `logTaskAction`; the rest from what the check read |
| Periodic check (every `ProcessSigsIntervalInSecs`, 10 by default) | nothing | the server's time; urgent signals; the others. With task signals: the user's tasks among them, their notes, blocked lists | 3; 6 with task signals | unchanged until reads move; then none: events |

**So that marks and pop-ups are never slower:**

1. The API writes the marks **before** the signals and the event. The program often sends the pop-up signal first (bug 31).
2. Marks are written with one `INSERT ... SELECT` (the service's `tasks::insert` does it), with the author and future-reminder rules of 3.4 added.
3. The answer of every task operation holds the task as it is, its notes' count, and `MySummary {UnreadCount, ReminderDueCount, IsUnread}` for the caller, so the button's number
   and the grid need no read after a save.
4. `markTaskRead` is sent in the background: the grid shows the task read at once, as it does today before other computers know; a failure puts the mark back with the message in
   the status line.
5. **Events for one user.** `task.updated` goes to every computer, and each asks "is it mine?": that is today's cost. New type **`task.popup`** and **`task.unread.updated`**,
   delivered only to the streams of the users whose marks changed
   (`SystemEvent` has no recipient today: the service filters by user when it sends, the event keeps its shape). A computer then asks once, `getMyTasks {TaskNums}`, which answers
   tasks, notes, mark, whether the user is subscribed and whether the list is blocked: what
   the pop-up needs. The pop-up comes at once and not within 10 seconds.
6. Until the reads move the API writes the same signals as the program (3.2.3), so a computer notices a routed save exactly as it does now.

### 4.2 Edit Task, Save, Send To, Reply (`F/FormTaskEdit.cs`)

**Save** (`SaveCur` 906, `TrySaveAndShouldClose` 1127). Refused first: "One or more task note edit windows are open and must be closed."; "Please fix data entry errors first.";
"Please fix Date/Time Entry."; "Please fix Date/Time Finished.";
"Since no task list is selected, the Send To button must be used."; "Please enter a description."; "Reminder frequency must be a positive number."; "Since the weekly reminder
repeat option is selected, at least one day option must be chosen.";
no priorities defined: "There are no task priorities in Setup | Definitions.  There must be at least one in order to use the task system." (on opening). Then:

1. Fields: reminder type, frequency (0 for Once) and group; `DateTimeEntry`; a Done task whose list changed becomes Viewed. A task without a priority gets the default one: for a
   new reminder the first definition with value `R`, else the last with `D`, else the last visible.
   `DateTimeFinished`: a Done task that is opened again has none; one finished now gets now, unless another time than the one it already had was typed; else what the box says.
   Not by user: the status is New or Viewed by the New box.
2. A new task: `Tasks.Update` (log `New task added`). An existing one: if it changed elsewhere, "There have been changes to the task since it has been loaded.  You must refresh
   before saving. Would you like to refresh now?"; if a field differs, `Tasks.Update`. A refusal writes nothing at all.
3. Marks, after the task (`Tasks.SaveFromTaskEdit`): Done deletes all. Else by user: a future reminder marks the user; the user's own mark is set or deleted by the New box; in someone
   else's inbox only deleted.
4. History (existing, when a field or a note changed): the task as it was, `UserNumHist`, `IsNoteChange`.
5. Pop-up (`Tasks.IsPopupNeeded`) when: new; the description changed, not the short one, unless the task is finished with the same save (owner, 2026-12-22, question 1); a note changed
   and the task was Done; it became a reminder.
6. Signals (`SendSignalsRefillLocal` 1439), when anything changed.

**Send To** (1282): the first list chosen, then 1 to 4; `SaveCopy` for the others; pop-up when anything changed; signals. **Reply** (1226; "No inbox has been set up for this user
yet."): with nothing changed it asks for a note first; then as Send To, the list being the inbox of the last
other person who wrote. When it is refused the task keeps its list and its Done box, and a note written for it is told to its readers, as after Add Note (bugs 19, 34). **Closing** not by user: the user's marks on the task are deleted, whatever the button.

**Operations.** `createTask` `{task fields, Notes[], Attachments[], CopyToTaskListNums[], MarkUnread}` and `updateTask` (If-Match) `{changed fields, CopyToTaskListNums[], Notify,
MarkRead or MarkUnread}`.
- *Decided:* a new task is **not written before it is saved**. The window keeps its notes and attachments until then, as procedures will (M-B). Cancel writes nothing, so its
  `TaskDelete` line goes too. The number box is empty until the first save; Copy leaves the number out.
- `Notify` true: marks and `TaskPopup`. The program sends it for Send To, Reply, Paste, and in case 5; not for Send to Me, priority or a plain save. `createTask` always notifies,
  but the user's own copy (own inbox) gets no mark and is named in the answer (`OwnInboxTaskNum`), so the window opens it.
- Order in the service: every check (list exists, patient exists, author, priority, 3.2.1, the permission by field) → next reminder, when finished → task → ancestors →
  notes → attachments → copies → history → marks → log lines → signals → events.
  A stop part-way leaves a saved task with too few marks or signals; the same request sent again (Idempotency-Key) finishes them.
- A 412 answers the task as it is; the window shows its Refresh button, as today.

### 4.3 The others

| Save | Tables, in order | Operation |
|---|---|---|
| Note, Add / Change / Delete | `tasknote`; status Viewed when the task was Done; history (`IsNoteChange`); marks; log; signals | `createTaskNote`, `updateTaskNote`, `deleteTaskNote`. *Decided:* one history row for each note saved, and none when the window closes: the window no longer writes on Cancel |
| Done (list, reminders grid, Chart) | next reminder, task, marks, history, log, signal | `finishTask`; the answer has `NextTaskNum` |
| Mark read, mark unread | mark, or status Viewed; signal | `markTaskRead`, `markTaskUnread` |
| Delete a task | log, task and its rows, history, log, signals | `deleteTask`; the answer has `DocumentCount` for "This task has linked document(s). The task attachments have been deleted and the documents can be deleted via the imaging module, if desired." |
| Paste after Copy, `SaveCopy` alone | task, ancestors, notes with their times, attachments (`SaveCopy` only), history (paste only), marks, signals | `copyTask {TaskListNums[], DateTask, DateType, IsRepeating, WithAttachments}` |
| Paste after Cut, Send to Me | as `updateTask` | `updateTask` with the list; `HistoryText` is the service's when `Reason` is `Cut` |
| List: add, edit | `tasklist`, log, signal | `createTaskList`, `updateTaskList` |
| List: move | the list, the lists below, all ancestors of their tasks, 2 signals | `moveTaskList {Parent, DateTL, DateType, IsRepeating}` |
| List: delete, archive, unarchive | 3.6 | `deleteTaskList`, `archiveTaskList`, `unarchiveTaskList` |
| Subscribe, unsubscribe | 3.6 | `createTaskSubscription`, `deleteTaskSubscription` (they do the marks) |
| Dated tab shown | 3.2.5 | `refreshDatedTasks {Date, DateType}`, under a lock for the date and type, so two computers make one copy |
| Attachment | `document.Description` (M-H), then `taskattachment`; signal task. "Description field cannot be empty."; "Text field cannot be empty if no document is linked." | `createTaskAttachment`, `updateTaskAttachment`, `deleteTaskAttachment`; the service writes `document.Description` in the same call |
| Commlog window | 3.5.1 | `createCommlogs`, `updateCommlog` (If-Match), `deleteCommlog {Reason: Deleted or AutosaveDiscarded}` |
| Recall list: commlogs, then statuses | `commlog`, `ehrmeasureevent`, `recall` | recalls: `setRecallStatus` with `CommlogMode` and `CommlogNote`, one call a patient as today's status call; reactivations: `createCommlogs`, then `setReactivationStatus` (M-C) |
| Recall undo | `commlog` | `undoRecallCommlogs {Date, ExpectedCount}`: 409 when the count changed since it was shown |
| Alert category: Save; Copy | links, category; category, links | `saveAlertCategory {Description, AlertTypes[]}`; `copyAlertCategory` |
| A user's subscriptions | `alertsub` | `replaceAlertSubs {AlertCategoryNums[], ClinicNums[]}` |
| Alerts read; deleted | `alertread`; both | `markAlertItemsRead {AlertItemNums[]}`; `deleteAlertItems {AlertItemNums[]}` |
| Staff message, Ack | 3.8 | `createSigMessage`; `ackSigMessages {SigMessageNums[]}`; `ackSigMessageButton` |

## 5. Operations

S served, N specified but not served, X missing. **The program is right** unless a bug of section 9 is named.

### 5.1 Where the specification differs

- Permissions of tasks, notes, lists and attachments: 3.1. `updateTask`: `[]`, and `TaskEdit` (or own task) only when `Descript` or `DescriptOverride` is sent; the read-only rule
  on every field.
- `createTaskList`: `TaskListCreate`; `updateTaskList`, `deleteTaskList`, `archiveTaskList`, `unarchiveTaskList`: `[]`. `archiveTaskList` refuses (409) a list with an active list
  below it; the program archives it (bug 21).
- `reopenTask` clears `DateTimeFinished`; the program keeps it (bug 18: the specification is right).
- `createTaskNote` marks and reopens: as the program. `deleteTaskNote`: `TaskDelete`.
- `updateCommlog` and `deleteCommlog`: `CommlogEdit` with the date limit on the **stored** `CommDateTime`: right. A referral's commlogs need `ReferralEdit` instead (`ReferralAdd` too
  while the referral isn't saved), read and saved, when `ReferralNum` is set ([2026-12-26](../decisions/owner-questions.md#six-permissions-add-user-and-the-unearned-list-2026-12-26)).
- `createCommlog` requires `Note`; the program allows a blank one. `listCommlogHists`: the API saves each earlier version, and the program shows them (question 3).
- `createAlertItem` answers 409 for an alert that is there already: the program inserts it again and shows both as one. Keep the program's way, or a second change of the same note
  is an error for staff.
- An alert's `ClinicNum`: 0 is headquarters and **-1 is every clinic**; the specification says 0 is every clinic. It must be described as a number, not a key; the same for
  `alertsub.ClinicNum`.
- `alertcategories`: `SecurityAdmin` in the program, `Setup` in the specification. A user's own alert reads need no permission.
- `taskhists`: reading needs `TaskEdit` (the Audit button). `task.TaskListNum` -1 is never stored any more; 0 is the trunk.

### 5.2 `createTask` and `finishTask` as served (`routes/core/tasks.rs`, `crates/core/src/tasks.rs`)

| # | The service | The program | Change |
|---|---|---|---|
| 1 | "The program writes no security log for either" | `TaskEdit` `New task added`; `Task marked done` (3.2.2) | write both, for the jobs' tasks too, under the user they file as |
| 2 | marks subscribers but the author | also the author when somebody else files it, and the author of a future reminder | as 3.4; without it a reminder made through the API never pops up for the one who made it |
| 3 | signals TaskPopup, TaskList | also Task, TaskAuthor, TaskPatient | all five: else the Open Tasks and Patient Tasks tabs and the Chart do not show it |
| 4 | `ReminderType`, frequency and group taken as sent | the group is always made; frequency at least 1; weekly at least one day | check them: a frequency of 0 freezes a program that finishes it (bug 10) |
| 5 | `finishTask`: 409 `repeating_reminder` | makes the next one | port 3.2.4 |
| 6 | priority 0 when not sent | the default priority | set the default: the history window fails on 0 (bug 12) |
| 7 | `tasks::add_note` writes the row only | marks, log, history, signals | one function for `createTaskNote` and the jobs |
| 8 | the scheduling part appends to `task.Descript` with its own SQL (`scheduling/requests.rs:909`) | log, history | through the same update function |
| 9 | `finishTask` has no read-only check | 3.1 | add |

### 5.3 The list

| Operation | State | Notes |
|---|---|---|
| `listTasks`, `getTask`, `listTaskLists`, `getTaskList` | S | `TaskListNum` 0 must be askable (the trunk) |
| `createTask`, `finishTask` | S, wrong | 5.2; `Notes`, `Attachments`, `CopyToTaskListNums`, `NextTaskNum`, `MySummary` |
| `updateTask`, `deleteTask`, `markTaskRead`, `markTaskUnread`, `reopenTask` | N | 4.2, 4.3; `Notify` |
| `listUnreadTasks`, `listDueTaskReminders`, `listTaskListCounts` | N, short | reads. Replace the first two by `getMyTasks`; the counts need the task type (normal, reminders, all), the clinic and region filter and the inbox rule |
| `listTaskNotes`, `getTaskNote`, `createTaskNote`, `updateTaskNote`, `deleteTaskNote` | N | |
| `createTaskList`, `updateTaskList`, `deleteTaskList`, `archiveTaskList`, `unarchiveTaskList` | N | `Parent` only through `moveTaskList`; 409 `in_use` with the three kinds |
| `listTaskSubscriptions`, `getTaskSubscription`, `createTaskSubscription`, `deleteTaskSubscription` | N | only for the caller; 409 `already_subscribed`; the marks |
| `listTaskAncestors`, `listTaskUnreads` | N | reads |
| `listTaskAttachments`, `getTaskAttachment`, `createTaskAttachment`, `updateTaskAttachment`, `deleteTaskAttachment` | N | the task's patient, `document.Description` |
| `listTaskHists`, `getTaskHist` | N | |
| `getTaskEdit` | X | the window in one read: task with ETag, list, inbox owner, notes, attachments, mark, patient or appointment text, what the user may do. With the reads |
| `getMyTasks {TaskNums or all, ClinicNum}` | X | start-up and events: 4.1; `DISTINCT` tasks (bug 3) |
| `copyTask`, `moveTaskList`, `refreshDatedTasks` | X | 4.3 |
| `logTaskAction {TaskNum, Action: ReminderShown or Copied}` | X | the two lines a window causes without a write; in the background |
| `deleteTaskHistory {BeforeDate}` | X | permission `Backup`; answers the count |
| `listCommlogs`, `getCommlog`, `createCommlog`, `updateCommlog`, `deleteCommlog` | N | 3.5.1; reads must include a referral's entries |
| `listCommlogHists` | Y | question 3; the commlog's History |
| `getCommlogHist` | N | nothing needs one version alone |
| `createCommlogs`, `undoRecallCommlogs` | X | 3.5.3, 4.3 |
| `setRecallStatus` with `CommlogMode` | S | the program must start using it; check `EHR` text and note word for word against 3.5.2 |
| `listAlertItems`, `getAlertItem`, `createAlertItem`, `updateAlertItem`, `deleteAlertItem` | N | `updateAlertItem` is not needed |
| `listAlertReads`, `getAlertRead`, `createAlertRead`, `deleteAlertRead` | N | replaced by the two below for the program |
| `getMyAlertItems {ClinicNum}`, `markAlertItemsRead`, `deleteAlertItems` | X | the rule of who sees an alert is long: the service keeps it, with the read marks in the answer |
| `listAlertCategories` ... `deleteAlertCategoryLink` (5 and 4) | N | the links are written by the two below |
| `saveAlertCategory`, `copyAlertCategory` | X | `deleteAlertCategory` also deletes the links and the subscriptions (bug 23) |
| `listAlertSubs`, `getAlertSub`, `createAlertSub`, `updateAlertSub`, `deleteAlertSub` | N | |
| `replaceAlertSubs` | X | `SecurityAdmin`; on the user, part of the user's save once M-K is served |
| `listSigMessages`, `getSigMessage`, `createSigMessage`, `ackSigMessage`, `ackSigMessageButton` | N | `ackSigMessageButton`: the program finds messages by the **light row** of their elements, not by `ButtonIndex`, which it never writes |
| `ackSigMessages` | X | several at once |
| `runTasksMaintenanceCheck` | X | the seven checks of 3.9; the notes' tools with the note's own area |

Specified for this area: 72; served 6 (2 of them wrong); not served 66. Missing: 17. `popups`, auto notes, quick paste and referrals share the specification's file and belong to
M-C and M-A.

**Events:** `task.*`, `tasknote.*`, `tasklist.*`, `tasksubscription.*`, `taskattachment.*`, `commlog.*`, `alertitem.*`, `sigmessage.*` exist in the specification. Add `task.popup`,
`task.unread.updated` (4.1), `alertread.updated` for the user, and `taskhist` none.

## 6. Generic or by hand

| Table | Permission (create / update / delete) | Required | In-use check | Log | Signal |
|---|---|---|---|---|---|
| `sigmessage` create | `[]` | one of text or elements | - | none | SigMessages, key the message |
| `alertitem` create | `[]` | `Type`, `Description` | - | none | none; event |
| `tasklist` create, update | `TaskListCreate` / `[]` | `Descript`; the three rules of 3.6 (hook) | by hand | create: `<name> added` | TaskList, key the parent |
| `taskattachment` | `[]` / `TaskEdit` / `TaskEdit` | `Description`; text or document (hook); a new task's by its save | none | none | Task, key the task |
| `alertcategory` | by hand (`saveAlertCategory`) | | `alertsub` (bug 23) | none | both |

By hand: `task`, `tasknote`, `taskunread`, `taskancestor`, `taskhist`, `tasksubscription`, `commlog`, `alertread`, `alertsub`, and deletes of `tasklist` and `alertitem`. Nothing
here is saved as a whole list from a window but the alert categories' links and a user's subscriptions.

## 7. Program side

- **Area** `ApiArea.TasksCommlog`, "tasks, commlogs and alerts", outside `AreasInThisBuild` until every operation the program calls is served.
- **Routing in the business classes.** `Commlogs.Insert`, `Update`, `Delete`, `InsertForRecallOrReactivation`, `RecallUndo`; `AlertItems.Insert`, `Delete`, `DeleteFor`;
  `SigMessages.*`; `TaskLists.Insert`, `Update`, `Delete`, `Archive`, `Unarchive`; `TaskSubscriptions.TrySubscList`,
  `UnsubscList`; `TaskAttachments.*`; `TaskNotes.*`; `TaskHists.DeleteBeforeDate`. `Commlogs.Insert` needs an `Origin` parameter: a required one, so the compiler finds all 20
  callers.
- **Must throw when routed**, as `CommOptOuts.Upsert` does: `Tasks.Insert`, `Update(Task)`, `TaskAncestors.*`, `TaskUnreads.AddUnreads`, `SetUnread*`, `DeleteForTask`,
  `InsertManyForTasks`, `TaskHists.Insert`, `Tasks.TaskEditCreateLog`. A forgotten caller then fails in a test.
- **Windows that change:**

| Window | Change |
|---|---|
| `F/FormTaskEdit.cs` | new tasks without a row; keeps pending notes and attachments; one call for each button; `AddUnreads` and `SendSignalsRefillLocal` go, `RefillLocalTaskGrids` stays with the answer |
| `F/FormTaskNoteEdit.cs`, `F/FormTaskAttachments.cs`, `F/FormTaskAttachmentEdit.cs` | on a new task give the row back to the task window |
| the five places that add a task (3.2.3) | no insert; the lists chosen go into the window, which sends them as `CopyToTaskListNums`; `SaveCopy` after the window goes |
| `UC/UserControlTasks.cs` | Done, mark read, paste, Send to Me, priority, delete, move, archive, dated tabs: one call each |
| `MM/ControlAppt.cs:1916-2003`, `MM/ControlChart.cs:1334` | `markTaskRead`, `finishTask` |
| `F/FormRecallList.cs` | `setRecallStatus` carries the commlog; the Commlog button sends the other patients' entries in one call |
| `F/FormUnsched.cs`, `F/FormConfirmList.cs`, `F/FormRepeatChargeEditMulti.cs` | one call with many items |
| `MM/FormOpenDental.cs` | the alerts' marks and deletes in one call; `DataValid` signal AlertItems dropped |

- **Its own signals.** The program ignores the signals it wrote itself (`AddSentSignalNums`, `ReplicationDelay.NoteOwnSignal`). With the API writing them it must get their numbers,
  or each save reads the grids twice: the answers carry `SignalNums[]` until the reads move.
- **On a timer or without a click:** the commlog's autosave (10 s) must not wait on the screen's thread, and keeps the text when the API is away; a reminder's log line (background,
  dropped after a failure is logged); the dated tabs on each refresh; Edit Commlog's save when all workstations are
  shut down (`MM/FormOpenDental.cs:7009`): it needs an answer before the program ends, at most a few seconds; the Paperless Technology watcher; marks deleted when Edit Task closes
  (background).
- **The API away:** tasks, notes, commlogs and messages open for reading; Save says so and the window keeps the text. Reminders still pop up, as they are read from the database. A
  commlog typed during an outage must not be lost: the window stays open, and the shutdown path writes nothing but
  tells the user first.
- **Raw SQL outside the classes:** `DI/Referrals.cs:426`, `DI/DatabaseMaintenances.cs` (3.9), `DI/Userods.cs:805`. Joins that read these tables: `B/Db Multi Table/ChartModules.cs`,
  `AccountModules.cs`, `DI/Recalls.cs:1127`, `DI/Appointments.cs:3097`.
- **Preferences** of this area: `TasksNewTrackedByUser`, `TasksUseRepeating`, `TasksShowOpenTickets`, `TaskSortApptDateTime`, `TasksForApptAllowMultiple`, `TaskCategoryShow`,
  `TasksGlobalFilterType`, `TaskAttachmentCategory`, `TaskListAlwaysShowsAtBottom`, `CommLogAutoSave`,
  `AlertCheckFrequencySeconds`, `AlertInactiveMinutes`. Setup > Manage > Tasks saves nine of them in one `updateSettingValues`; its four `computerpref` columns with M-A's operation.

### 7.1 As built, switched off (MA-ROUTE-TASKS, 2026-12-23)

Every table, save, method, operation and test is in the [port note](../port-notes/MA-ROUTE-TASKS.md), with every [difference](../port-notes/MA-ROUTE-TASKS.md#parity), what is
[to close](../port-notes/MA-ROUTE-TASKS.md#to-close-by-the-api) and [to try](../port-notes/MA-ROUTE-TASKS.md#before-the-area-is-switched-on). The code is in `OpenPmsDentalBusiness/Api/Tasks`. Built otherwise than
planned above, or decided on the way:

- **With patients, or after them.** The area is not switched on before the patients area: Add Family and a referral source's Save and Merge write commlogs in one step with rows that are the patients area's. Section 8's
  "this area may move first" holds for the other ties.
- **Done in a list** is `updateTask` with If-Match and not `finishTask`, so that a task someone else changed is refused as before; `finishTask` only takes the marks of one that is done already.
- **`Notify`** is sent for Send To, for Reply, and when a window opens a done task again because its notes changed: notes are stored with `KeepDone`, which tells the readers of a task that is not done at once, nobody of one that is, and makes no history entry. `NotesChanged` goes
  with the window's save or delete, or alone when it is closed without either, and makes the one entry. A done task that got a note is opened again as before.
- **`MarkRead` or `MarkUnread`** goes with every save of Edit Task, by its New box. Where new is the task's status, `markTaskRead` takes `Only`: `Status` in a list, `Mark` as a window closes.
- **Pop-ups:** `task.popup` and `task.unread.updated` go to every computer, and each asks `getMyTasks` once for the tasks named; those not in the answer are not the user's. The refresh signals stay, and one that repeats
  an event does not show the task twice. While the API does not answer the tasks are read from the database, and no mark and no line is written.
- **The dated tabs** call `refreshDatedTasks` with a refresh of the tab and never because of an event: what it makes comes back as events, without a refresh signal, and would ask again for ever.
- **A commlog when the program closes** without asking: 5 seconds for the save, then it is kept on this computer (bug 40) with the request and its Idempotency-Key, and sent or offered at the next sign-in. It is thrown away only by its user, who saw it: when the window can't be opened then, the entry stays kept, and that is said.
- **An alert** raised beside other work never stops it; one without an answer is sent again for up to a day.
- **`listTaskListCounts`** has what the program's counts need; the program goes on reading them from the database until the reads move.

## 8. Ties to other areas

| Tie | Until the other area has moved |
|---|---|
| Commlogs of appointments, discount plans, repeating charges, letters, postcards, Add Family, referrals | this area may move first: `Commlogs.Insert` is routed for all of them, the window writes its own table as before, then the commlog. When the other area moves, its operation writes the entry itself |
| Another area moves first and saves a note as a commlog | the service writes that row with the function of 3.5.3 (`SaveNoteInCommlog`, api-appointments.md section 8): one insert, no second writer of a changed row |
| `ehrmeasureevent` of recall commlogs (M-G) | the API writes this one row from the first day; it does so for `setRecallStatus` |
| `document.Description` (M-H) | the API writes that column from the first day, as it writes documents already; importing a file stays the program's until M-H |
| `userod.TaskListInBox` on archive; signal Security (M-K) | the API writes that column in `archiveTaskList`; Setup > Manage > Tasks > Inboxes stays `Userods.Update` |
| `alertsub` in Edit User and Copy User (M-K) | after the user's direct save, `replaceAlertSubs`. The Central Manager writes other practices' databases without their API: its sync stays direct until M-K designs it, and leaves subscriptions alone (bug 24) |
| `alertitem` of a cleared signature (M-B, M-D), of Pearl (M-H) | `createAlertItem` after the save; with M-B served, inside it |
| `CallbackRequested` deletes in `DI/Appointments.cs` (M-D) | `deleteAlertItems`, routed in `AlertItems.DeleteFor`; the service does it in its own appointment writes |
| `securitylog.FKey` to 0 when a task is deleted | the API |
| `userodpref` (blocked lists, options), `computerpref` | M-K, M-A |
| Definitions in use: TaskPriorities, TaskCategories, CommLogTypes, CommLogReferralTypes (M-A) | their delete checks read `task` and `commlog`; nothing written |
| Merge Patients, the website's and the workflow's tasks | the service's; one insert, finish and note function (5.2) |

## 9. Bugs found

Each was read in the code; none was run. "Program" is fixed in a window or a calculation; "API" sits only in saving code the API replaces. After each entry: what became of it on 2026-12-22
([BUGS-TASKS](../port-notes/BUGS-TASKS.md)). "**Fixed**" is in the program, and what it says is the behaviour the API keeps; "**Fixed in the API**" is still wrong in the program, and says
exactly what the API must do.

1. `F/FormTaskEdit.cs:1139`: "notes or descript changed" compares the box with `TaskCur.Descript`, which `SaveCur` has just set from the box, so it is never true. Changing the
   description of someone's task marks it unread for nobody and pops up nowhere. Question 1. (Program)
    **Fixed.** A changed description, not the short one, marks the task for its author and subscribers but not for the user who changed it, and pops up. Not when the task is finished with the
    same save (`Tasks.IsPopupNeeded`).
2. `F/FormTaskEdit.cs:1009-1035`: the marks are deleted or set before the save can be refused (changed elsewhere, 1085 and 1097). Ticking Done on such a task removes everybody's
   marks and the task stays open. Rule: marks after the update. (Program)
    **Fixed.** `Tasks.SaveFromTaskEdit` writes the task, then the marks; a refusal writes nothing. The Chart's Set Complete did the same and is fixed with it. A future reminder saved in someone
    else's inbox now always marks the user who saves it: it did not when the inbox's owner had not read it.
3. `DI/Tasks.cs:598-613`: a user subscribed to a list and to a list above it gets the task twice (one row for each subscription). At sign-in the same reminder opens two windows, a
   due reminder too, and the number on the Tasks button is too high and stays so, as only one is removed. Rule: each task
   once. (Program, the read)
    **Fixed**, for every reader of `Tasks.GetNewTasksThisUser`.
4. `DI/TaskUnreads.cs:62-117`: `AddUnreads` leaves `task.IsUnread` true when the *author* was marked. After saving a note on somebody else's task, the trunk tabs, which refill
   without reading, show it as new to the user who wrote the note. Rule: the flag is the user's own. (Program)
    **Fixed.** `AddUnreads` no longer sets the flag for the author's mark. In someone else's inbox the window still holds the owner's mark in it, as that list shows it.
5. `UC/UserControlTasks.cs:2526-2534`: deleting from the list looks at `taskList`, which is always null there, so the log always says "Deleted task from tasklist. Task list no
   longer exists." Rule: the list's name, as the window does. (API)
    **Fixed**, in the program and in the API: `Deleted task from tasklist <list name>.`; `Deleted task from tasklist. Task list no longer exists.` only when the list is gone; `Deleted task` from the
    trunk.
6. `UC/UserControlTasks.cs:2359-2372`: a list moved into a list below itself leaves the ancestors of every task in it and in the lists below as they were: counts, marks and pop-ups
   follow the old place. Rule: rebuild them all. (API)
    **Fixed in the API**, not in the program: after the lists are saved, the `taskancestor` rows of every task in the moved list and in each list below it, at its old and its new place, are
    deleted and written again from the new parents.
7. `DI/TaskLists.cs:521-530`: `HasGlobalFilterTypeInTree` without its list argument uses the null argument and stops with an error. Pasting a list whose own filter is None while
   filters are on fails. With the argument it would walk all lists, not those below. (Program)
    **Fixed.** The list and every list below it, at any depth, each once.
8. `UC/UserControlTasks.cs:2404-2434`: the duplicate for a dated tab looks at `_wasCut`, the clipboard's state. After Cut, opening a dated tab **moves** the repeating list to that
   date in place of copying it, so it no longer repeats. Rule: always copy. (API)
    **Fixed**, here because it loses staff's repeating list today: always a copy. The API's `refreshDatedTasks` does the same.
9. `DI/TaskSubscriptions.cs:75-95`: subscribing to a list that is someone's inbox asks for the *owner's* marks. Future reminders the owner has not read get no mark for the new
   subscriber and never pop up by user; those already marked can be marked twice. Rule: the subscriber's marks. (API)
    **Fixed in the API**, not in the program: subscribing marks, for the subscriber, each reminder in the list and the lists below it (without following a list they already subscribed to) that is not
    done, is due in the future and has no mark of the subscriber's; it never asks for the inbox owner's marks, and never makes a second mark.
10. `DI/Tasks.cs:1193-1220`: a repeating reminder with frequency 0, or a weekly one with no day, never ends the loop: the program hangs when it is finished. The window prevents
    both; a row from elsewhere (the served `createTask`) does not. Rule: frequency below 1 counts as 1; no day counts as the
    task's own weekday. (Program)
    **Fixed.** "Its own weekday" is that of the date the calculation starts from.
11. `DI/Tasks.cs:1221-1232`: a monthly reminder on the 31st moves to the 28th in February and stays on the 28th; the same for the 29th and 30th, and a yearly one of 29 February.
    Rule: when the date is its month's last day, use the highest day of the group's tasks, cut to the month. (Program)
    **Fixed**, as proposed; the group's tasks are read once, before the first step, and a late finish that steps over several months keeps the day too (3.2.4).
12. `DI/TaskHists.cs:74-79`: the history window stops with an error when an entry's priority changed from or to none (0) or a deleted definition. Tasks made by the service and by
    Withdraw have no priority until first saved. Rule: "none". (Program)
    **Fixed.** "none" for no priority, "(DELETED)" for a deleted definition, as for a deleted list.
13. `DI/Tasks.cs:1346-1348`: attaching an appointment that was deleted meanwhile reads its patient before the null check; staff see "Object reference not set..." and cannot save.
    Rule: what the code means: the task is saved, with "(appointment deleted)" in the line. (API)
    **Fixed**, in the program and in the API: the task is saved, and the line says `to object type appointment for (appointment deleted)`; its patient is 0.
    The line names the patients by number in both (`Task object type changed from patient #1 to object type patient #2`); the program wrote their names until then (NAMES-2).
14. `F/FormTaskEdit.cs:1219`, `UC/UserControlTasks.cs:2184,2548`: delete and paste put the acting user in the history's `UserNum`, the author, not in `UserNumHist`: the author is
    lost from that row, and the next row reads "Task author changed". (API)
    **Fixed**, here because the deleted task's history is the only record of its author: `UserNum` stays the author, `UserNumHist` is who deleted or pasted it. Rows written before stay as they are.
15. `F/FormTaskEdit.cs:1325-1329`: a task sent to several lists copies the notes with the time of sending, as an insert always takes now. Paste restores their times. Neither writes
    `New task added`. Rule: the notes' own times, and the line. (API)
    **Fixed in the API**, not in the program: each copy's notes keep the original notes' `DateTimeNote` and author, and each new task, a sent copy or a pasted one, gets the line `New task added`.
16. `F/FormTaskAttachmentEdit.cs:217` (also 99): saving an attachment whose document was deleted stops with an error. Rule: save the text, leave the document. (Program)
    **Fixed.** The attachment is saved, its document left alone. A document that exists gets the description only: the whole row was written, over changes made to it since the window opened. Import
    on such an attachment stopped with the same error, and no longer does.
17. `F/FormApptEdit.cs:1409-1411`, `MM/ControlChart.DictatedLists.cs:248-251`: Delete in a new task's window answers OK, so with several lists chosen the deleted task is still
    copied to the others and pops up there. Rule: no copies. (Program)
    **Fixed**, in `SaveCopy` itself. New Task in the task search returned the deleted task's number and no longer does.
18. `F/FormTaskEdit.cs:1052-1057, 1528`: a Done task that is opened again keeps `DateTimeFinished`, and finishing it later keeps the first time (`UC/UserControlTasks.cs:1881`); the
    Chart writes now. Rule: cleared on reopening. (Program)
    **Fixed**, in the window, by Reply and Send To, and on Cancel. A task reopened by an earlier release still has its old time: finishing it now writes now, unless another time was typed
    (`Tasks.GetDateTimeFinished`).
19. `F/FormTaskEdit.cs:1252-1255, 1271-1274`: when Reply's save is refused the window keeps the other person's inbox as the task's list, without showing it; Save then sends the
    task there. Rule: put the list back. (Program)
    **Fixed.** The list and the Done box are put back, unless the user chose to refresh, which reads both.
20. `DI/Tasks.cs:1405-1429`: the check for someone else's change leaves out priority, category, short description, read-only and the reminder fields, and the whole row is written:
    such a change is overwritten. Rule: If-Match. (API)
    **Fixed**, here because it loses other people's changes today: the check compares every column a user can change, so such a save is refused with the words of 3.2.1. The API's If-Match does the
    same. The short description's box now stops at 255 characters, what its column holds; the rest was cut without a word.
21. `DI/TaskLists.cs:586-598`: archiving removes subscribers, reminders and inboxes of the list only. Lists below it are hidden too, but keep theirs: their tasks still pop up, from
    a list nobody can open. Rule: the whole tree. (API)
    **Fixed in the API**, not in the program: for the archived list and every list below it, `ReminderType` 0 on their tasks, their subscriptions deleted, `userod.TaskListInBox` 0 where it names one of
    them; signal Security. Only the list itself gets status 1.
22. `DI/PredetPreAuths.cs:301-303`: the withdraw task sends signal Task only: it does not pop up, and an open list does not show it. Rule: as any new task. (API)
    **Fixed in the API**, not in the program: marks as for any new task (3.4), then signals TaskPopup and Task on the task and TaskList on its list, and the line `New task added`.
23. `Frm/FrmAlertCategoryEdit.xaml.cs:90`: deleting a category names `AlertCategories` twice and never `AlertCategoryLinks`, so other computers keep the links and the alerts until
    they start again. Users' subscriptions to it stay behind. Rule: both signals; delete the subscriptions. (API)
    **Fixed in the API**, not in the program: `deleteAlertCategory` deletes the category, its links and the `alertsub` rows that name it, and signals AlertCategories and AlertCategoryLinks.
24. `CentralManager/Db/CentralSyncHelper.cs:298,369`, `DI/AlertSubs.cs:19`: the sync deletes, in each practice's database, the alert subscriptions of the users whose numbers equal
    the **central** database's numbers: other people's. It then inserts rows with the old `Type` column and no category, which
    nothing reads. `CentralManager/FormCentralUserEdit.cs:153-163` saves the same useless rows, for the signed-in user and not the one edited. Rule: do not touch subscriptions
    until M-K designs it. (Program, soon: it loses data)
    **Fixed.** The sync neither reads nor writes `alertsub` (`AlertSubs.DeleteAndInsertForSuperUsers` is gone), and the Central Manager's Edit User saves none: its Alert Subs list is off and says
    "Set in each practice's Edit User". Subscriptions it deleted before do not come back by themselves: staff set them again in Edit User.
25. `Frm/FrmCommItem.xaml.cs:428-437`: when all workstations are shut down every open commlog is saved, also one the user may not edit, and one that did not change; each writes a
    `CommlogEdit` line. Rule: only with the permission and a change. (Program)
    **Fixed**, and wider than described. Without asking (shutdown of all workstations, an automatic log off): what the user changed and may save, and a new entry with a note (3.5.1). With the
    question: the entry was saved before the window asked, so "No" kept it; now only the window that always stays open is saved. Each entry is saved once, not once for each open commlog, and one that
    fails does not stop the others.
26. `F/FormRecallList.cs:1427-1436`: the Commlog button for several patients. If the first entry was deleted in the window (possible once autosaved) the others still get it. A
    signature made for the first is copied and stays valid, as its key has no patient. No `CommlogCreate` line for the others.
    Rule: no copies after a delete; no signature on copies; a line each. (Program; the line: API)
    **Fixed.** No copies after a delete, and none is signed. The line, `CommlogCreate` with empty text for each other patient, is **fixed in the API**, not in the program.
27. `UC/UserControlTasks.cs:2255-2257`: "Automatically added task note: Returned Call" is logged when the note's window opens, also if the note is then cancelled; a saved one is
    logged twice. Rule: with the note. (API)
    **Fixed in the API**, not in the program: the line is written with the note, once, in place of `Added task note`: `Automatically added task note: Returned Call` when the note was started by Send to Me and Go
    To, whatever text it was saved with; none when it is cancelled.
28. `F/FormTxtMsgEdit.cs:130`: a new entry for a CallFire text is logged as `CommlogEdit`. Rule: `CommlogCreate`. (API)
    **Fixed in the API**, not in the program: `CommlogCreate` "Insert Text Message" (3.5.3, `Origin` TextMessage).
29. `MM/ControlAppt.cs:1908-1909`: double-clicking a reminder deleted elsewhere stops with an error; `UserControlTasks` checks for it. (Program)
    **Fixed.** "Task already deleted.", and its row goes from the list.
30. `DI/DatabaseMaintenances.cs:10585-10594`: lists taken out of a ring are put in `FIX TASKLISTS` without rebuilding the ancestors of their tasks. (API)
    **Fixed in the API**, not in the program: as bug 6, for every task in the lists taken out of the ring and in the lists below them.
31. `F/FormTaskEdit.cs:520, 544, 1143, 1256, 1273, 1304, 1535`, `UC/UserControlTasks.cs:2186`: the pop-up signal goes out before the marks. A computer that reads between the two
    misses the mark, and nothing tells it again. (API)
    **Fixed in the API**, not in the program: marks, then signals, then the event (4.1).
32. `UC/UserControlTasks.cs:394-404`, `db/init/new-database.sql:9417`: a **new** database has `TaskAncestorsAllSetInVersion55` 0, so the first computer that opens Tasks asks "A
    one-time routine needs to be run.  It will take a few
    minutes.  Do you have time right now?"; after No the patient's tasks do not follow the patient until the next start. Nothing needs the routine any more. Rule: the preference is
    1, by a step and in a new database. (Program)
    **Fixed**, by step 2026122210. The program no longer asks on any database.

Found while fixing them, all of the program:

33. `F/FormTaskEdit.cs:1528-1530`: Cancel after a note was added to a Done task opens the task again, and saved whatever else had been changed in the window with it: its author, its patient or appointment,
    the fields of a refused save. **Fixed.** Only the status and the finished time are written.
34. `F/FormTaskEdit.cs:1264-1279`: the note Reply asks for was not counted as a note: the history row did not say so, and after a refused reply the window did not show it and nobody was told of it. **Fixed.**
    As after Add Note.
35. `UC/UserControlTasks.cs:2349`: a read-only task's attachments, read only from the task's window, could be changed from the task list's menu. **Fixed.** Read only there too.
36. `Frm/FrmCommItem.xaml.cs:150-153`: saving a commlog whose type is hidden now set its type to none. **Fixed.** It keeps it. The API must keep a type it is not asked to change, hidden or not.
37. `DI/Tasks.cs:1584`: a list holding a task without a priority (12), or with a deleted one, stopped with an error instead of showing, when no priority is the default (value `D`) and another task has one.
    **Fixed.** Such a task sorts below the others.
38. `UC/UserControlTasks.cs:1882`, `MM/ControlAppt.cs:1977`: after Done, the task on screen had its finished time to the millisecond and its row to the second, so the next change to it from the
    list was refused with "altered by someone else". **Fixed.** Both to the second.
39. `DI/Tasks.cs:1274` (found by the API's builder): archiving a list turns its tasks' reminders off and leaves their group, and finishing such a task still made a copy of it with the same date; finishing
    that one made another. **Fixed.** Only a Daily, Weekly, Monthly or Yearly reminder has a next one. The API: the same.

Found while routing (MA-ROUTE-TASKS):

40. `Frm/FrmCommItem.xaml.cs:441-450`: a close without asking (all workstations shut down, an automatic log off) saves an open entry, and one that cannot be saved then, because a date is half typed or the database does
    not answer, was gone without a word. **Fixed**, in the program too: it is kept on this computer, protected by Windows for the Windows user, and offered when the same user signs in here again. A signature is made again.
41. `Frm/FrmReferralEdit.xaml.cs:423`: a new referral source with commlogs, saved, and No to "Referral of same name exists. Add anyway?": the window closed and its commlogs stayed, of no referral and no patient.
    **Fixed**, in the program too: they are deleted, as with Cancel.
42. `UC/UserControlTasks.cs:973-985, 1475-1492` (found by the API's builder too), dated tabs: a repeating task or list is copied to the day, week or month unless a copy is **shown**. One that is not shown, because it is done
    and Show Finished is off, because a clinic filter hides it, or because the list was archived, was copied again with every refresh of the tab. **Fixed**, in the program too: every copy counts
    (`Tasks.GetFromNumsDated`, `TaskLists.GetFromNumsDated`), as `refreshDatedTasks` does.
43. `UC/UserControlTasks.cs`, Copy and Paste: the task pasted is the one as it was when copied, also when somebody changed it since. **Fixed in the API**, not in the program: `copyTask` copies it as it is.
44. `UC/UserControlTasks.cs:1892`: Edit Task List closed with Cancel signals the list as changed, and every computer reads it again. **Fixed in the API**: only a save signals.
45. `MM/FormOpenDental.cs:4703`: opening and closing Setup > Users and Security > Alert Categories writes the line "Alert Categories", whether anything was changed or not. **Fixed in the API**: each save writes one.
46. `MM/FormOpenDental.cs:6751`: closing a window opened from an alert signals AlertItems to a service that Open PMS does not have. **Fixed**: not sent with the area on.
47. The five places that add a task (3.2.3): its empty row is stored before the window opens, in list -1. When the program ends meanwhile it stays for good, in no list; Cancel writes a line that a task was deleted.
    **Fixed in the API**: the row is written with Save.

In Database Maintenance ([BUGS-SIGNED-NOTES](../port-notes/BUGS-SIGNED-NOTES.md); 40 to 47 came with the area's routing), all of the program and **fixed**:

48. `DI/DatabaseMaintenances.cs:604`, `NotesWithTooMuchWhiteSpace` (Notes White Space): trimmed signed notes too, whose signature is made over the text and then showed as invalid. **The API must** (`cleanNotesWhiteSpace`):
    - never change a signed row: `commlog.Note` where `commlog.Signature!=''`; `procnote.Note` where `procnote.Signature!='' OR IFNULL(procnote.Signature2,'')!=''`. Each `procnote` row is one version of a note with its own
      signature, so the condition is the row's own, whichever version is shown. NULL counts as not signed. The other six columns (`appointment.Note`, `patient.FamFinUrgNote`, `patient.AddrNote`, `patfield.FieldValue`,
      `insplan.PlanNote`, `inssub.SubscNote`) are under no signature;
    - leave signed rows out of the number found or fixed, and add a line for each column that has any that would have been changed by one of the four passes, each row counted once, also when nothing else was found:
      `<table>.<column>: <count> signed, left as they are: <key column> <keys, by number, comma and space>`, at most 200 keys, then `, ...`.
49. The same file, 11751, `FixSpecialCharacters` (Spec Char), and the check `SpecialCharactersInNotes` 503: removed the character 0 from signed notes, with the same result: a signed note with that character is valid as it is.
    **The API must** (`cleanInvalidCharacters`, `runTasksMaintenanceCheck` and the other areas' `SpecialCharactersInNotes`): the same two conditions and the same lines, for the character 0 in `commlog.Note` and
    `procnote.Note`; the number of special characters found is without them. The other 17 columns of `ListTableAndColumns`, and `appointment.ProcDescript`, `procedurelog.Surf`, are under no signature.
50. The same file, 382, `DatesNoZeros`: set the column's own default, which is `0000-00-00` itself for 12 columns, `commlog.CommDateTime` among them, so the rows came back with the next check; three more columns have no
    default. **The API must** write `0001-01-01` where the default is a zero date or a column that takes no NULL has none (the 15 are listed in the port note), and the default elsewhere. A signed row keeps its date
    where the signature is made over it, is not counted, and gets the line of 48: `commlog.CommDateTime` with `Signature!=''`; `procedurelog.ProcDate` and `DateEntryC` of a procedure with the code `~GRP~` that has a `procnote`
    signed as in 48; `treatplan.DateTP` with `IFNULL(Signature,'')!='' OR SignaturePractice!=''`; `orthochartrow.DateTimeService` with `Signature!=''`. `securitylog.LogDateTime` is repaired like any other: no hash of the log is
    computed or checked.
51. The same file, 11751: Spec Char put each character it had found through `POut.String`, which turned the symbols U+2600 to U+27FF into U+FFFD then, so they were never removed from `appointment.ProcDescript`, `appointment.Note` and
    `patient.AddrNote`, and the check named them every time. **Fixed**: the character is a query parameter. The API: the same.
52. `FrmCommItem.xaml.cs`, GetSignatureKey: a commlog was signed over the text as typed, and the database keeps no emoji, so the signature showed as invalid at once. Through the API it would have been refused each time.
    **Fixed** on both ways, and for the other signed texts: [port note SIGNED-TEXTS](../port-notes/SIGNED-TEXTS.md).
53. `DI/Tasks.cs`, Insert: a new repeating task sent with Send To to a list that does not repeat is stored there: it repeats nowhere, and its window does not let it be done. **Fixed by the move**: `createTask` refuses it.
54. `F/FormTaskEdit.cs`, SaveCur: a new task whose Date/Time Entry was emptied is stored without one, and the window then shows the time of each opening. **Fixed by the move**: the time of saving.
55. `F/FormTaskAttachmentEdit.cs`, butSave: every Save writes the description into the document, over one changed in Imaging since. **Fixed by the move**: an attachment without a change writes nothing.
56. `DI/TaskLists.cs`, `DI/TaskAncestors.cs`, `F/FormTaskListSelect.cs`, `F/FormTaskListBlock.cs`: every walk from a list to the top went on for ever where lists are each other's parent (Database Maintenance's
    `TaskListsWithCircularParentChild` knows them), so Send To in Edit Task, and the tasks list, stopped the whole program. **Fixed in the program**: each list is passed once (`TaskBugDbTests`).
57. `UC/UserControlTasks.cs`, Done and the priority in a list; `DI/Tasks.cs`, `MarkDoneAndSignal`: only the task is signalled. A computer that shows the list above has no row for it, so the count of new tasks behind the
    name of the task's list stays as it was until something else refreshes it; saving in the task's window signals the list too. **Fixed in the API**, not in the program: every change of a task signals the task and its list.
58. `DI/Tasks.cs`, `MarkDone`: Done on a task that is done already wrote a history entry though nothing changed, and the present time as finished where it had none (rows of earlier versions).
    **Fixed**, in the program: it loses its unread marks, is signalled, and is otherwise as it was. `finishTask` does the same.

In the service: 5.2, rows 1 to 9.

## 10. Questions for the owner

**Answered (owner, 2026-12-22)** ([decision](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)): all three as recommended.

1. **A task whose description was changed: should it be marked unread and pop up for its readers, as a new note does?** The code means to and never did (bug 1). Recommended: yes,
   for the people subscribed to its list, but not for the short description.
2. **Read-only tasks** can be marked Done from the Chart and from the reminders in the Appointments module by anyone, while the task window refuses it. Recommended: the same rule
   everywhere (their author, the person whose inbox holds them, Edit Read Only Tasks).
3. **Should the earlier text of a changed commlog be kept?** Today it is lost; the table for it exists and is never written. Recommended: yes, the API keeps the entry as it was
   before each change (not each autosave), and a history button comes later with its own design.

Decided here, not asked: automatic commlogs stay possible for users without Commlog Create, as today; anyone may still move, finish and send any other task; one's own task notes
still need Task Note Edit to change; a new task is written only when saved; the log lines name patients by number.

## 11. Tests to keep or add

- Keep: `tests/BTASKTests/TaskBugDbTests.cs` and `tests/FB2Tests/TaskAndCommlogBugsTests.cs` (section 9, as the program behaves), `tests/BTASKTests` (reminder catch-up, attachment windows, categories, appointment tasks), `UnitTests/UnitTests/TasksTests.cs`, `TaskListsTests.cs`, `AlertItemsTests.cs`,
  `UnitTests/IntegrationTests/UserControlTasksTests.cs`, `tests/P262MiscTests/CommlogReferralTypesTests.cs`,
  `BSHELLTests.SignalPurgeMovedTests`, `AlertListTests`.
- **Marks, a table of cases against both sides:** author, acting user, subscriber of the list and of a list above, both at once; done; future reminder; by user and not; each button
  of 3.2.3. The same marks, signals, history rows and log lines from the program's direct code and from the API.
- Reminders: each type and frequency across month ends, leap years, a late finish, a future copy that exists, frequency 0, no weekday.
- Edit Task: each refusal in order and in words, nothing written after one; a new task cancelled writes nothing at all; Send To three lists with notes and attachments; Reply refused.
- Permissions: 3.1 row by row, own task with and without another person's note, read-only.
- Lists: move up, down, into itself, into a list below; ancestors of every task after each; archive of a tree; delete refused for each of the three reasons with nothing removed.
- Commlogs: each `Origin`; once a day for recalls; the date limit against the stored date; a delete refused by a text; the signature cleared by each field of its key; autosave with
  the API away.
- Alerts: who sees which (one clinic, all, headquarters, own); duplicates read and deleted together. Categories: both signals.
- Speed: with the area on, each action of 4.1 makes at most the calls of its last column (counted by the stand-in API), and no direct write of the 15 tables.
- Two computers opening the same dated tab at once make one copy.
