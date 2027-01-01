# READS-TASKS: tasks, alerts and the signals without a row, what an answer must carry

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Before piece RD-4 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure) is built: what the Tasks area, Edit Task, the pop-ups and the alerts read today, what one answer has to bring in its place, and what is missing in the specification. The last part goes through the signals that tell of something no table holds.
Nothing is switched on by this note, and no code of a screen came with it.

**Compared:** the program at `e5c67076f` with OpenPMS-Dental-API's specification of 2026-12-27. By reading only: the service's code was not read, and nothing was run or measured. How the saves of this area go through the API is in [api-tasks-commlog.md](../specs/api-tasks-commlog.md); this note is about reading.

UCT is `User Controls/UserControlTasks.cs`, T `Data Interface/Tasks.cs`, TL `Data Interface/TaskLists.cs`, FTE `Forms/FormTaskEdit.cs`, FOD `Main Modules/FormOpenDental.cs`, CAP `Main Modules/ControlAppt.cs`.

**In short, as compared.** The rows of every table here could be read already, but no operation answered a screen; [now they do](#published-since).
Filling one tab of the Tasks area takes 8 to 12 questions today, and it is filled whole after each save and after most signals. So one operation is needed, here called **`getTaskView`**, for any tab or list. `getTaskEdit` is there and needs a few names more. `getMyTasks` and `getMyAlertItems` fit as they are, but for the names.
Of the signals without a row, four need an event of their own, and the others end or become the event of a row.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `ddba988`, 2026-12-27), compared with them; where the two differ, this section holds.

**The Tasks area: `getTaskView`, `GET /tasks/View`.** Section 1 with these names and differences:

| | In the specification | What the program takes from it, or does |
|---|---|---|
| Tab | the tabs of 1.1, and `Appointment` with `AptNum`: the tasks of an appointment, newest first (the window of section 3) | |
| Finished, archived | `FinishedSince` (a day), `IncludeArchived` | |
| The user's own filter | `Filter`: `None`, `Clinic` or `Region`, with `FilterClinicNums`, `FilterRegions`, `FilterPatNum`, `FilterDateFrom`, `FilterDateTo`; 0 among the clinics is "none". Whatever is asked, only clinics that the user may use | |
| Order | that of 1.4; new ones first only while the practice has the marks for each user (`TasksNewTrackedByUser`) | |
| How much | 500 tasks a page; a later page has tasks only | keeps path and lists of the first page |
| Notes | the newest 20 of each task and `NoteCount`; `listTaskNotes` has all | "and 35 more" |
| Lists | `Above` (the names above), `InboxUserNum` (the lowest number when two users have the same inbox, T11), `NewCount`, `IsSubscribed`, `IsBlocked`, `IsArchived`, `ETag` | |
| Names in texts | `References`, at most 1,000 | names beyond that stay as they stand in the text |
| Figures beside the tabs | `Counts` with `Open` and `Patient`, of all clinics | as today they are set with each fill. A change of them alone makes no screen old |
| Which lists the answer shows | `TaskListNums`; 0 is the main trunk; null on `Open`, `Patient` and `Appointment`, where any task counts. `UserNums` says whose marks | compares them with the event's (`ApiCovers.ReadList`, [READS-G](READS-G.md)) |

**The events name lists (T2):** `TaskListNums` in those of tasks, notes, attachments and lists has the old and the new list and all above them; `UserNum` in `task.unread.updated` whose mark it was. Without them an event counts for every list.

**The other answers**

| Point | In the specification |
|---|---|
| T5 | `getTaskEdit` with the list's path, `About`, `References`, each attachment's document, `ReminderCount` (those of the group that are due after this one), and the parts `Readers` and `History` |
| T9 | `getMyTasks` with `About`, `References`, the list's name, and `TaskNums` for the tasks of several events |
| T10 | `searchTasks` (by POST, reads only) with path and, with `IncludeNotes`, the notes; `HasMore` in place of a next page. `getTaskListTree` has every list, for the three windows of section 3 |
| How old | `getTaskEdit` compares the task itself (`By: Key`); a note or an attachment always comes with `task.updated`. `getMyTasks` answers with `TaskListNums`, the lists that the user follows and those of its tasks: only an event that names one of them concerns the user, and then it is enough to ask for that task (`With: TaskNums`). A task that was moved names the old and the new list, a new one its list, each with all above. Following or leaving a list is `tasksubscription.*`: then everything is asked for again. A task in no list that the user follows is never in it |
| T8 | `getMyAlertItems` says what makes it old; `markAlertItemsRead` and the two that delete alerts name it |
| E5 | `countUnfinalizedInsPayments`, `GET /claimpayments/UnfinalizedCount`, asked when the menu is opened; 403 for a user who may not open that report |
| Rows | each task of `getTaskView` has the whole path of its list and its attachments by number; `SortByAppointment` is the practice's choice, sent by the program; the tabs `Patient` and `Appointment` also have reminders that are due later |
| Saves | those of tasks, notes, attachments, lists and subscriptions name `getTaskView`, those of one task `getTaskEdit` too; `refreshDatedTasks` also |
| E1 | `workstation.shutdown`, from `clearComputerHeartbeats` and `closeWorkstationSessions`. How the program acts on it: [READS-G, what is left of L5](READS-G.md#l5-the-start-second-half) |
| E2 | `listAuthSessions` for a user with `Setup`: the open sessions of staff, with the program's name for it and when it was last used |
| E3 | the kiosks, `/frontdesk/kiosks`: list, open, get, close, load a patient's forms, clear, and the password that leaves the kiosk, with the event `frontdesk.kiosk.updated`. `getFrontdeskKiosk` answers 404 when it was removed: the kiosk closes. Loading refuses a patient without forms (`no_forms`) and a kiosk that is in use (`occupied`); clearing with `PatNum` clears that patient only |
| E4 | `listSigMessages` with `OpenOrSince` and `SigMessageNums` |
| E6 | `getProgramStatus`, with the computer's certificate alone |

**T1, whose clinics' tasks** (owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round)): what a user may see in a list is found by Search, counted and shown at its appointment. For a user who is limited to clinics that is the tasks of these clinics and those of none, whatever filter the list has, also where the practice has the task filters disabled; a list without a filter shows every task to everybody else. The program does so now; the specification still differs in three points, to be made like the program:

- On the tab `Appointment` the tasks that the user could not see in their list are left out.
- `Counts` has the tasks that the user could see, not those of all clinics.
- `searchTasks` does not say whose clinics' tasks it finds: the same ones.

# Part 1. The Tasks area

## 1. `getTaskView`

### 1.1 The question

`GET /tasks/View`, open to anyone who is signed in (as the area is), with

| Parameter | Today |
|---|---|
| `Tab` | `User` (the lists the user is subscribed to), `New` (new for the user), `Open` (open tasks the user made for patients), `Patient`, `Main`, `Reminders`, and where the practice still uses them (`TasksUseRepeating`) `Repeating`, `Day`, `Week`, `Month` |
| `TaskListNum` | the list that is open below the tab. Left out: the tab's top level |
| `TopTaskListNum` | the list by which the user came to it. In somebody's inbox "new" counts that person's marks and not the viewer's, also in the lists below (`GetMailboxUserNumByAncestor`) |
| `PatNum` | tab `Patient` |
| `Date` | the three dated tabs |
| `FinishedSince` | "Show Finished Tasks" is on, and from which day. Left out: open tasks only |
| `IncludeArchived` | archived lists too |
| `ClinicNum` | the clinic the program is on, for the lists that filter by clinic or region |
| `FilterClinicNums`, `FilterRegions`, `FilterPatNum`, `FilterDateFrom`, `FilterDateTo` | the Filter button, where the user chose something other than the list's own filter |
| `Next` | the next tasks |

### 1.2 Always in it

| | What | Today, and who works it out from now on |
|---|---|---|
| Path | the lists from the top down to the open one: name, whose inbox it is, archived or not, its filter | kept by the window while it goes down. A jump to a list reads each parent alone. From now on the answer has it, so a jump is one call |
| Lists | each list of this level: its row, whose inbox it is, the names of up to two lists above it (tab `User` shows them), how many new tasks are in it and below it, whether the user is subscribed, whether the user blocks its pop-ups | TL `RefreshUserTrunk`, `RefreshMainTrunk`, `RefreshChildren` and three more, each with a count over `taskancestor`. The service's `listTaskListCounts` has the counts already |
| Tasks | each task: its row, `ETag`, new for the user or not (`IsNew` as in `getMyTasks`), the name of its list on the tabs that mix lists, whether it has attachments | T `RefreshChildren`, `RefreshUserNew`, `RefreshOpenTickets`, `RefreshPatientTickets`, `RefreshMainTrunk` and three more; `TaskAttachments.GetForTaskNums` |
| What a task is about | for a patient: name. For an appointment: patient, name, time, status, procedures, note; or that the patient or the appointment is gone | the patient by a join; the appointments by `Tasks.GetApptObjDescripts` |
| Notes | of each task all, in order: who, when, text | `TaskNotes.RefreshForTasks`. The collapsed view shows the last one only, but a click opens the row without a question, so all come |
| Names in texts | for each record reference in a text or a note, its name | `TaskTextNames.Name`, a read of its own at each fill. The answer brings the references' names in the form of `RecordReference`; the program puts them in place |
| Beside the tabs | how many open tasks the user made, and how many the chosen patient has | `GetCountOpenTickets`, `GetCountPatientTickets`, the second after every fill |

Colours, icons, the words "Done", "Unscheduled" and "patient deleted", and the shortening to 250 characters stay with the program. Priorities, categories and users come from the lists in memory.

### 1.3 Which rows

- **Trunks** (the top level of a tab) show lists without a parent that are not dated and not repeating. `Main` and `Reminders` differ: a list on a trunk is in both, a task is a reminder when it has a `ReminderGroupId`.
- **Reminders that are due later** are left out everywhere but on the tabs `Reminders` and `Patient`, and in Tasks of an appointment.
- **Finished tasks** are shown from the day chosen, by `DateTimeFinished`; one without that time (a task from an old version) is shown with them on every tab, so that somebody can put it right, as a list shows it today and the top level does not (T6).
- **`New`** has each task that is not done and has an unread mark of the user, once, in whatever list it is, archived ones too.
- **`Patient`** has the tasks of that patient that are not done, repeating ones left out as in the count (T4). It has the tasks for the patient, not those for their appointments, as today.
- **Archived lists:** hidden with all that is below them, unless asked for.

### 1.4 In which order

Lists by name, then by the time of entry, then by key. Tasks:

1. In a list for appointments, when the practice sorts by appointment (`TaskSortApptDateTime`): tasks with an appointment first, by its time; those unscheduled or without one last.
2. New ones before the others.
3. By the place of the priority in its definitions; a task without a priority counts as the practice's default one, a priority that is gone comes last.
4. By `DateTimeEntry`, then `TaskNum`.

On `New` 3 and 4 count, on the top level of a tab and on `Open` and `Patient` only 4. The order is written into the description, as the service pages by it. Today equal times are in the order the database happens to give (T7).

### 1.5 Whose clinics

The rule today is each list's own filter (`GlobalTaskFilterType`: by the practice's default, off, clinic, region) with `TasksGlobalFilterType`, against the clinic the program is on, or against what the Filter button chose. With a filter, only rows of the user's clinics come; a task without a patient and without a clinic always comes.

That stays, and "the user's clinics" means all of them, not the one the program is on. **A list without a filter shows a user who is limited to clinics the tasks of these and of no clinic,** and everybody else every task. "All" in the Task Filter is the same. Search, the figures and Tasks of an appointment take a task when the user could see it in its list (T1). Pop-ups, reminders and the figure beside Tasks go by the subscription, the clinic the program is on, and the same rule: a user who is limited to clinics gets them only for the tasks of these and of no clinic (owner, [2026-12-28](../decisions/owner-questions.md#looks-a-reports-social-security-numbers-and-the-schedule-copy-2026-12-28)), however the list is filtered. An event may still name another task; what `getMyTasks` leaves out is neither counted nor shown. The other figures still count some rows that a list leaves out (T4).

### 1.6 How much

- 500 tasks and `Next`; lists always all. An open list has some dozens of tasks. Finished ones "since" a day long ago are the case that needs pages.
- Notes are what weighs: a task that is used as a journal has hundreds. The answer brings the newest 20 of a task with the number of all, and Edit Task has all of them. The expanded view then says "and 35 more"; a click asks for them (`listTaskNotes`). **CLOSE (program)**
- Budget: that of a small screen, 1 call to fill and none after a save, 140 ms by cable and 160 ms by Wi-Fi, at most 60 ms of it in the service. Not measured. The counts for all lists of `Main` are what may not fit: today they join `task`, `taskancestor` and `taskunread` for each trunk. Section 5.4 of the design holds: open tasks are few, so the service starts from them and not from the ancestors.

### 1.7 What makes it old

| Events | By |
|---|---|
| `task.*`, `tasknote.*`, `taskattachment.*` | the task, when it is in the answer; `All` for `task.created`, `task.updated` and `task.deleted`, since a task may have come into the list |
| `task.unread.updated` | the user it names, or whose inbox it is |
| `tasklist.*`, `tasksubscription.*` | All |
| `appointment.*`, `patient.updated` | `PatNum` in `Covers` |

`Covers` has the patients of the tasks and of their appointments, not those of names inside texts: such a name may be old until the next fill, as today.

Also the **date** (reminders due, finished since), the **time** (a reminder becomes due at a minute: the program has it from `getMyTasks` and asks again then), **rights and clinics**, and the preferences `TasksNewTrackedByUser`, `TasksGlobalFilterType`, `TaskSortApptDateTime`, `TasksUseRepeating`, `TasksShowOpenTickets`.

**The key of a list must be in a task's event** (T2). Without it every open Tasks area asks again at each task that anybody saves, 1 call for each computer. With `TaskListNum` and the lists above it, old and new, only those that show it ask. It is no row and no text, so it needs no right.

### 1.8 Before and after a save

- **Before:** nothing is asked. The program decides on what it shows, and the service refuses what no longer holds (`If-Match`, as [api-tasks-commlog.md](../specs/api-tasks-commlog.md) says).
- **After:** each save made from the Tasks area names `getTaskView` in `Openpms-Screen` and gets the view back: make, change, move, finish, reopen, delete, copy a task; mark read and unread; a note; an attachment; make, change, move, archive, delete a list; subscribe and unsubscribe. 0 calls after it. `RefillLocalTaskGrids` and the list of own signals to be skipped (`RemoveSentSignalNums`) end.
- **By Date, By Week and By Month write while they are filled:** repeating tasks are copied to the day (`refreshDatedTasks`). That is a save which names the screen, still one call, and only when the day, week or month was not yet done. Reading alone never copies.
- **`EnterpriseManualRefreshMainTaskLists`:** the tabs Main and Reminders are filled only by Refresh. It is a choice of the program and stays: the program does not ask when an event comes, but colours Refresh.

## 2. Edit Task

`getTaskEdit` answers the task, its list, the owner of its inbox, notes, attachments, whether it is unread, and what the user may do. The window needs besides:

| | What | Today |
|---|---|---|
| Names | the patient's or the appointment's as in 1.2, and the names of records in the text and the notes | `Patients.GetPat`, `Appointments.GetOneApt`, `TaskTextNames`, three to five reads |
| Attachments | of each the document's description, date and category, so that the list needs no question for each | `TaskAttachments` and a read of the document for each |
| Path | the full path of the list | the list, then each parent |
| `Reminder` | how many tasks its reminder group has | T `GetCountReminderTasks` |
| Part `Readers` | who follows the task: user, read or unread. Hidden users left out, by name | FormTaskSubscribers, `TaskUnreads.GetForTask`. Asked for when the button is clicked |
| Part `History` | the older versions with the present one, newest last | FormTaskHist. `listTaskHists` has them, for whoever has `TaskEdit`, which is also when the window shows its button |

- **A new task** asks nothing: it is made when it is saved (`createTask`), no longer an empty row at the start that Cancel deletes. **CLOSE (program)**; the saves have that already.
- **Changed by event:** `task`, `tasknote`, `taskattachment`, `task.unread.updated` of this task; `appointment` and `patient` by `Covers`. The window never fills in again what is being typed: it says "changed" and offers Refresh, as today, and only when the answer differs. A task that was deleted turns the window into one that can only be read, as today.
- **Opening marks as read.** `markTaskRead` is a save beside the read; it names no screen and is sent when the window is shown. With the rule of today: not a reminder that is due later, and not somebody else's inbox.
- **Opened from an alert, a pop-up or the schedule:** 1 call. Today the opener reads the task, its list and its notes, and then the window reads them again.

## 3. The windows beside it

| Window | The answer | Verdict |
|---|---|---|
| **Search** | `searchTasks`, a read by POST: the words are free text and may be a name. Members: words and words not wanted (a phrase in quotes is one), who made it, name of the list, task numbers, made and finished from and to, priority, patient, whether notes, finished tasks and attachments count, and `Limit`. The answer: tasks as in 1.2 with path and notes, newest first by `DateTimeOriginal`, or the time of entry where that is empty. **It searches words in all tasks, so it is a read of a large table:** at most 50 unless "limit" is off, then 1,000 and `Next`, on the connection for reports with its time limit, and it can be cancelled | CLOSE (API) |
| **Tasks of an appointment** (FormTasksForAppt) | `getTaskView` cannot say it. A parameter `AptNum` of `listTasks` with the names, or `searchTasks` with the numbers: the first, as it is a filter on an index (`KeyNum` with `ObjectType`) | CLOSE (API) |
| **Other Appointments:** which appointments have an open task | a fact of that window's own answer ([READS-APPT.md](READS-APPT.md)) | CLOSE (API) |
| **Choose a list** (FormTaskListSelect), **inboxes** (FormTaskInboxSetup), **blocked lists** (FormTaskListBlocks) | one answer for all three: every list with path, parent, kind, inbox owner, archived or not, subscribed or not, blocked or not. There are some hundred, so all come and the program searches in them. Blocked lists read each level by a question for each list today | CLOSE (API) |
| **Reminders beside the schedule** | the due ones of `getMyTasks`, which the program holds. It lacks the names of 1.2: today two reads for each row, on the thread of the window | CLOSE (API) |
| **Tasks in the Chart's progress notes** | belong to the Chart's answer ([READS-CHART.md](READS-CHART.md)) | |
| **A document's tasks** (Imaging: does a task hold this document) | `listTaskAttachments` by `DocNum` fits | |

## 4. "New for me" and the pop-ups

`getMyTasks` answers this whole part: all tasks of the user at the start or when the user changes, and those of an event afterwards. It says for each whether it is new, who wrote the last note, and whether its list is blocked or archived.

- **At the start:** 1 call. The figure beside Tasks, the list of due reminders and the pop-ups come from it. `ServerDateTime` in it is the clock for "due": the program works out the time of the next reminder and needs no question until then.
- **After an event:** `task.popup` names one task; several in a second are asked for in one call (`TaskNums`). The rule of who hears a pop-up stays in the program (FOD `TaskPopupHelper`): not in kiosk mode, not above the limit of open windows, not one's own task or last note, not a blocked list.
- **`task.updated`, `tasklist.updated`, `tasksubscription.*`** change what "mine" is without a pop-up. A subscription is a reason to ask for all.
- **When the stream was cut:** everything once, and only what is new since the last answer pops up. Today a reminder that came due while a computer slept pops up when it wakes (`_taskReminderCatchUp`); that stays.
- **When the API is away** the program reads the database today so that reminders still pop up (T `GetNewTasksThisUser`). That ends with the move. The reminders already held still pop up at their time, as their times are known. **CLOSE (program)**
- It lacks the names of 1.2, for the reminders' list and for the pop-up window's title.

## 5. Alerts

| | Today | From now on |
|---|---|---|
| The program's alerts | three questions every `AlertCheckFrequencySeconds` (180), and after each click in the menu | `getMyAlertItems`, which has the same rule (types the user is subscribed to at this clinic, those for every clinic, those for the user) with `IsRead`. At the start, when the clinic or the user changes, and after `alertitem.*`, `alertread.*` and `alertsub.*` |
| The API's workflow alerts | a call at the same interval | the same call after `workflow.alert.*` |
| "Alerts (n)" | the sum of both and the notice of a new version | the same sum |
| Marking read, deleting | a save, then everything is read again | the save names `getMyAlertItems` and brings the list |

- **Two alerts that say the same** (all fields but the key) are one line in the menu. Marking or deleting it takes all of them. That stays with the program; but see TB9.
- An alert for a medical lab is shown only to a user with `ChartModule`. The rule is in `AlertItems.GetAlertsItemsForUser`.
- `x-changed-by`: `alertitem.*` All; `alertread.*` and `alertsub.*` by user; `alertcategory.*`, `alertcategorylink.*` All; rights and clinics.
- `AlertCheckFrequencySeconds` then only says how often the program asks although nothing came. 0 switches the asking off today; the menu then still follows events. `AlertInactiveMinutes` loses its reason, as an event costs an unattended computer nothing.

# Part 2. The signals without a row

A signal is today a row in `signalod`, asked for every `ProcessSigsIntervalInSecs` seconds (10). Most say "this table changed" and become the event of the row ([api-reads.md, 4.3](../specs/api-reads.md#43-other-computers)). These say something else:

| Signal | What it does today | From now on |
|---|---|---|
| `ShutDownNow` | "Shutdown Workstations" and an update tell every other computer to close. Read also by an unattended computer | an event of its own, `workstation.shutdown`, with the name of the computer that is left out and the reason (E1) |
| `ActiveInstance` | "Shutdown Workstations" ends one chosen program. The key names the running program | the same event with the session's key (E1) |
| who is signed in where | no signal: every program writes a row (`activeinstance`) every few minutes, and the window reads all | the service knows the open sessions; the window needs a list of them with computer, user and last activity (E2) |
| `Kiosk` | the manager's window and the kiosk tell each other that a patient was loaded or cleared, or that forms were added or handed in. The kiosk asks besides every 4 seconds | the front desk part's sessions (E3) |
| `EClipboard` | sent with a kiosk's patient; nobody listens | ends |
| `Print` | listed among those always read; nobody sends it and nothing is done with it | ends. "Print here" for another computer does not exist today, so nothing is lost |
| `SigMessages` | the buttons and lights, with the message's key | `sigmessage.created` and `sigmessage.updated` have a row. At the start `listSigMessages` with `Acknowledged=false`; the Manage module's list needs one filter more (E4) |
| `SmsTextMsgReceivedUnreadCount` | the number of unread texts, carried in the signal itself. Nobody sends it any more | `comm.text.received` and the inbox's own counts |
| `UnfinalizedPayMenuUpdate` | "Unfinalized Payments: n" in the Reports menu, the number in the signal itself. Nobody sends it any more (TB10) | E5 |
| `BillingList` | about 40 places send it after any change of an account, so that an open Billing window says "refresh" | `statement.*` and the events of the account's rows; which of them, says READS-RECALLS |
| `EmailMessages` | after e-mail was fetched, or read | `emailmessage.*` |
| `TPModule`, `AccModule`, `PerioExams` | "this patient's Treatment Plan, Account or perio exam changed" | the events of the rows, by `PatNum` |
| `AlertItems` | made a service that no longer exists run its alerts | ends |
| `ConnectionStoreClear` | the program's list of database connections | ends with the connections |
| `Task`, `TaskList`, `TaskAuthor`, `TaskPatient`, `TaskPopup` | five signals for one save, so that each tab knows whether it is concerned | the events of 1.7 and `task.popup` |
| those for phones, jobs and other work of Open Dental's own office | nobody sends them | end |

**A computer that wakes up** checks today that its version still fits the database, that no update is running, and that no update failed (FOD `IsDbConnectionSafe`), because it may have missed `ShutDownNow`. A computer that comes back to the stream must learn the same without the database: whether the update is still running is a preference; which version the practice runs, and whether this program may go on, is E6.

# Part 3. For the service

The verdicts: **BUG** the program is wrong; **OWNER** a choice for the owner, with our recommendation; **CLOSE (API)** the service adds it; **CLOSE (program)** the program adapts.

| | What | Verdict |
|---|---|---|
| T1 | **Whose clinics' tasks:** a task is found by Search, counted and shown at its appointment when it is of one of the user's clinics or of none, as in the lists (owner, 2026-12-27). **Done in the program** (`Tasks.GetAndClinicsOfUser`) | [decided](#published-since) |
| T2 | **`task.*` events name the task's list and the lists above it,** old and new, and the user whose mark changed | CLOSE (API) |
| T3 | **`getTaskView`** with sections 1.1 to 1.7, `Covers`, `x-changed-by`, `ETag` and `AsOf`; the saves of 1.8 name it | CLOSE (API) |
| T4 | **A figure counts the rows that the list shows.** Beside a tab and beside a list, by the same filter: clinics, repeating ones, archived ones | BUG, with the move |
| T5 | **`getTaskEdit`** with section 2 | CLOSE (API) |
| T6 | **A finished task without a finishing time** is handled one way (1.3) | BUG, with the move |
| T7 | **The order ends with the key,** for tasks, notes (`DateTimeNote`, then `TaskNoteNum`) and lists | BUG, with the move |
| T8 | **`getMyAlertItems`** says what makes it old, and the saves that mark or delete alerts name it | CLOSE (API) |
| T9 | **`getMyTasks`** with the names of 1.2, for reminders and pop-ups | CLOSE (API) |
| T10 | **`searchTasks`** and the list of all lists (section 3) | CLOSE (API) |
| T11 | **Whose inbox a list is, when two users have the same one:** today the database picks one. The lowest `UserNum`, written into the description | CLOSE (API) |
| E1 | **An event that closes programs,** to all but one computer or to one session. Only the service sends it, when a user with `Setup` asks for it; `clearComputerHeartbeats` is that call today; it says that it signals the clients, but no event type is listed for it | CLOSE (API) |
| E2 | **The open sessions of all users,** for "Shutdown Workstations", which a user with `Setup` opens: computer, user, last activity. `listAuthSessions` lists other users' sessions only for `SecurityAdmin`, and names no computer | CLOSE (API) |
| E3 | **The kiosk:** the specification replaces it by the front desk's shared devices. What the program's kiosk does today (load a patient's forms on a chosen device, clear them, see what is loaded) must be shown there step by step before the table is given up, with an event for "patient loaded" and "forms handed in" | CLOSE (API) |
| E4 | **`listSigMessages`:** "sent since, or not yet acknowledged, or acknowledged since" in one question. With today's filters it is two, and one acknowledged today but sent earlier is missed. And rows by several keys | CLOSE (API) |
| E5 | **The number of unfinalized insurance payments,** for the menu, for a user who may run that report: asked when the menu is opened, not kept current | CLOSE (API) |
| E6 | **"May this program go on":** release and build that the practice runs, from the service, when the stream begins again | CLOSE (API) |

# Part 4. The program's own bugs

All are in code that the move replaces. They are fixed with it, each with its test. TB9 is fixed already, and so are TB2 and TB3, for the code of today too: the words came to one place with piece B1.

| | Bug | Place |
|---|---|---|
| TB1 | After a refresh another list is selected than before, when a text filters the lists: the loop counts the filtered lists and compares with the unfiltered ones | UCT `FillGrid`, the loop over `listTaskLists` |
| TB2 | A finished task for an appointment does not say "Done:" with its date: the appointment's text replaces it. When the appointment is gone, both are missing | UCT 1131; CAP `SetReminderGridRow` |
| TB3 | On the tab for the patient's tasks a row starts with " - " in place of the patient's name, as the query does not bring it | T `RefreshPatientTickets` |
| TB4 | "Patient Tasks (n)" leaves out repeating tasks and the list shows them; "Open Tasks (n)" and the figures beside lists count tasks of clinics that the list then leaves out | T `GetCountPatientTickets`, `GetCountOpenTickets`; TL `BuildFilterWhereClause` |
| TB5 | Search with a list's name shows the path without the lists above it, as only the lists found are passed on. Without one, each list and each parent is read alone | T `GetDataSet` 261 to 276 |
| TB6 | Search "made from" does not find old tasks without `DateTimeOriginal`, though it sorts them, and shows them, by their time of entry | T `GetTasksNumsForSearch` |
| TB7 | A finished task without a finishing time is shown inside a list and not at the top level | T `RefreshChildren`, `RefreshMainTrunk` |
| TB8 | Notes and tasks of the same second change places between two fills | T, `TaskNotes.RefreshForTasks`, `TaskComparer` |
| TB9 | An alert that is raised again with the same words as one already read counts as read: only the first of the two is asked for its mark. **Fixed** | `FormOpenDentalThreads.cs` `CheckAlerts` |
| TB10 | "Unfinalized Payments" in the Reports menu never shows its number, as nothing sends the signal | FOD `UpdateUnfinalizedPayCount` |

# Part 5. Not read

The service's code; the Chart's progress notes (READS-CHART); the commlog, which belongs to the modules' answers and to Edit Commlog (`getCommlog` fits); the child care windows, whose signal `Children` has rows; the Messaging and Workflow windows, which read through the API already.

# Part 6. The plan for the build

Tasks, and with them the mailbox of [READS-RECALLS, sections 6 and 7](READS-RECALLS.md#6-a-mailbox): which files, in which order, with which tests. Written by reading this note against the groundwork as built ([G1, G2, G5](READS-G.md), [G3](READS-G3.md), [G4](READS-G4.md)) and the specification of 2026-12-27. What is built stands under [6.4](#64-what-is-built); nothing is switched on, and nothing was measured against a service.

## 6.1 What the groundwork gives, and what this needs of it

| | As built | For these screens |
|---|---|---|
| Asking | `SendAsync`, `ApiScreenRefresh`, `ScreenLoader` (G1, G4, G11) | a screen that follows events (a tab, Edit Task, a mailbox) is one `ApiScreenRefresh`, made anew for another tab, list, filter, task or box. A window that is asked once and does not follow (Search, choosing a list) is a `ScreenLoader` |
| No answer | `ApiScreenRefresh` writes into the log that nothing came, and tries again | the reading function given to it tells the window, which then says so beside the grid and keeps what it shows |
| A save with its screen | [`ApiSaveScope`](READS-G.md#g12-a-save-names-its-screen) (G12), for every save that goes through the session, so also `TaskCalls.Save`. A read by POST is named by the members of its body, without those searched for | the scope around the dialog or the save. For the mailbox also the generator's word which members are personal; until then a save there costs one call after it |
| One save, two open screens | the header names one screen | the one the save was made from. Every other open tab or window hears the save's event and asks once, or is told by a scope of its own around the first. A save in Edit Task names `getTaskEdit` if the window stays open, `getTaskView` if it closes and was opened from the Tasks area |
| Only the changed task | `ApiChangedBy.IsKeyEnough` says it; `ApiScreenRefresh` always asks for the whole | `getMyTasks` follows the stream by a class of its own (B2), which compares the event's lists with `TaskListNums` and gathers the keys, as `TaskEvents` does today for two of the types |
| "Changes by the clock" | asks again every minute (`GapForClock`) | set to an hour here. A reminder of the user's own comes in at its time, known from `getMyTasks`: then `RequireAnew` and `Check`. A minute would be a call a minute from every computer that shows the Tasks area |
| Several pages | one question, one answer | the first page follows the events. "More" asks with `Offset`, and its answer is used only with the same `AsOf`. When the first is read again, `Limit` is as many as are shown, at most 1,000 |
| "Unchanged" (304) | for GET only | `getTaskView`, `getTaskEdit`, `getTaskListTree`: yes. The mailbox is a POST, so each time it brings the rows of the box shown |
| Rows | `ApiRows` (G5), `TaskTables`, `TaskCalls.ToRow` | the `Task`, `TaskList`, `TaskNote` and `TaskAttachment` inside an answer become the program's rows with these. No second mapping |
| Names in texts | `StoredTextNamer` takes the function that reads the names | it is given one that looks into `References`, a new one for each answer, as it keeps a name for two minutes. A name that is not there leaves the text as it stands, and nothing is read for it |

**The rule for every piece:** the first line of a fill asks `ApiRouting.IsReadRouted` (`TasksCommlog`, for the mailbox `Email`). Yes: the new way, whole. No: the code of today, unchanged. No area is put into `AreasReadInThisBuild`, so nothing changes for a practice. Reading this way is right only when the saves go this way too, as only they send events; the tests switch both on.

## 6.2 The pieces

"New" files carry the logic; the windows only draw. All paths are in `OpenPmsDentalBusiness` or `OpenPmsDental`.

| | Piece | Files | Waits for |
|---|---|---|---|
| **B1** | **The answers as classes.** Question and answer of `getTaskView`, `getTaskEdit`, `getTaskListTree`, `searchTasks`; `Covers`, `TaskListNums`, `UserNums` given on; names from `References`; the words for what a task is about (TB2, TB3) in one place instead of two (`UserControlTasks.cs`, `ControlAppt.cs`) | new `Api/Tasks/TaskViewReads.cs`, `TaskEditReads.cs`, `TaskSearchReads.cs`, `TaskReferenceNames.cs`, `Logic/TaskAboutText.cs` | the generated client with these operations as they are published now |
| **B2** | **My tasks:** the figure beside Tasks, the reminders that are due, the pop-ups. All at the start and after `tasksubscription.*`, `tasklist.*` or `userodpref.*`; else, for an event of a list in `TaskListNums`, the tasks named, several in one call, whose lists are added to those known. When the API is away the reminders held still pop up at their time | new `Api/Tasks/MyTasksFollower.cs`; `Api/Tasks/TaskReads.cs` (`TaskEvents` goes into it); `Main Modules/FormOpenDentalTasks.cs`; one line each in `FormOpenDental.cs`, `FormOpenDentalThreads.cs`, and in `ControlAppt.cs` for the reminders beside the schedule | B1. The two shared files with L5 and with the day of the schedule: one after the other |
| **B3** | **The Tasks area.** One question for each tab, list or filter; a jump to a list is one call; the path from the answer; the order as it comes, not sorted again. `RefillLocalTaskGrids` and the own signals to be skipped are not used this way. The dated tabs call `refreshDatedTasks` when opened and never after an event | new `User Controls/UserControlTasks.Reads.cs`; `UserControlTasks.cs`, `.Routed.cs`; the calls of `RefreshTasks...` and `RefillLocal...` in `FormTaskEdit`, `ControlAppt`, `ControlChart`, `FormOpenDental` | B1. G12 for 0 calls after a save |
| **B4** | **Edit Task.** One call for whoever opens it (a tab, a pop-up, an alert, the schedule, the Chart); subscribers and history as parts when clicked; "changed" and Refresh when an event concerns it and the answer differs; a deleted task can only be read. `markTaskRead` after it is shown | new `Forms/FormTaskEdit.Reads.cs`; `FormTaskEdit.cs`, `.Routed.cs`; `FormTaskNoteEdit`, `FormTaskAttachments`, `FormTaskAttachmentEdit`, `FormTaskSubscribers`, `FormTaskHist` | B1; after B3, as both change who tells whom after a save |
| **B5** | **The windows beside it:** Search, Tasks of an appointment (the tab `Appointment`), choosing a list, inboxes, blocked lists. The last three share one answer | `FormTaskSearch`, `FormTasksForAppt`, `FormTaskListSelect`, `FormTaskInboxSetup`, `FormTaskListBlock` | B1 |
| **B6** | **Alerts.** Asked at the start, when the clinic or the user changes, and after the events of its `x-changed-by`; the three questions every 180 seconds end | new `Api/Tasks/MyAlertReads.cs`; `FormOpenDentalThreads.cs` (`CheckAlerts`) | B2, as it is the same place in the main window. G12 for 0 calls after marking or deleting |
| **B7** | **The mailbox.** Opened without a number: the user's first mailbox and the list of all come with it. One box, 200 messages and "more"; the other box when its tab is chosen; every search by the service, also without words; fetching new mail after the box is shown | new `Api/Email/MailboxReads.cs`, `Forms/FormEmailInbox.Reads.cs`; `FormEmailInbox.cs` | the client. G12, for a read by POST too, for 0 calls after a save |
| **B8** | **One message:** the preview, Edit Email Message, reply and forward; addresses to choose from by `listEmailContacts` | new `Api/Email/MessageReads.cs`; `FormEmailInbox.cs`, `FormEmailMessageEdit.cs` | B7 |
| **B9** | **The end of the package:** the operations in `ApiRouting.GetReadOperationIds`; the screens in `ReadScreen.All`. `DirectReaders.tsv` and `UiThreadReads.tsv` get no longer; they get shorter when today's code goes, which stays beside the new way until then; this note and the design say what is built | `ApiRouting.cs`, `tests/` | all |

**Order:** B1, B2, B3, B4 one after the other, as each stands on the one before or changes the same files. B5 can go beside B3. B6 after B2. B7 and B8 meet none of the others in any file and can go beside them.

**Left out on purpose:** tasks in the Chart's notes and in the module's own reads (`ChartModules.cs`) come with the Chart; the commlog with the modules. The unfinalized payments' number (TB10) belongs to the Reports menu: one call when it is opened, with B6.

## 6.3 The tests

The stand-in answers with what a test gives it: new `tests/OpenPmsApiTests/FakeTasksApi.cs` beside `FakeEmailApi.cs`, with synthetic tasks, lists and messages. Windows are built in memory, as `TasksCommlogTests` does. No database exists in that suite, so a read that still goes there fails.

| | What must hold | Where |
|---|---|---|
| **The question** | each tab, list, filter, "finished since" and archived gives exactly the parameters of 1.1; a word searched for never stands in the address of a call | new `TaskViewReadsTests` |
| **The answer** | each member arrives, also the ones that may be null; a missing `TaskListNums` or `Covers` is refused and not taken for "none"; a patient or appointment that is gone; names from `References`, `Withheld` ones, more than 1,000 | the same |
| **What is drawn** | the rows in the order of the answer; the selected row stays; path, figures, "and 35 more"; the words of `TaskAboutText` for every kind of task | new `TasksAreaReadTests` |
| **When it asks** | an event of the open list or of one below it: 1 call; of one above or beside it: 0. A mark of the user, of the inbox's owner, of somebody else: 1, 1, 0. A hundred events in a second: at most 2 calls. An old answer that comes after a save is not drawn. No question from a computer that nobody uses | the same; the rules themselves are held by `ApiScreenRefreshTests` |
| **After a save** | each save of 1.8 from the Tasks area: 0 calls with its screen, 1 without; a second open tab: 1. The dated tabs do not copy again for their own events | the same, once with and once without G12 |
| **My tasks** | one call at the start; three events at once are one call with three numbers; an event of a list that the user does not follow: 0 calls; a task moved out of a followed list goes, one moved in comes; following a list: everything once; no pop-up for one's own note, a blocked list, a task that is open, a reminder due later; a reminder pops up at its time without a call, also while the API is away, and once after the computer slept | new `MyTasksTests`, on a clock that the test moves |
| **Edit Task** | one call from each place that opens it; what is typed stays when somebody else changes the task; "changed" only when the answer differs; deleted meanwhile; `markTaskRead` not for a reminder due later or somebody else's inbox | new `TaskEditReadTests` |
| **The mailbox** | one box, one call; an event of another mailbox: 0; opened with no number, the first one is chosen; hidden and failed ones by the boxes, and a page is full; a searched word is never in a header; "more" after a message came in between shows none twice; a refused mailbox is said and shows nothing; the message's text is in no log | new `MailboxReadTests` |
| **The bugs** | TB1 to TB10 and MB1 to MB4, each with a test that fails with the code of today (an earlier fix keeps its own test, and it must pass both ways): TB1, TB2, MB1 and MB3 in the window; TB3 to TB8 and MB2 by showing the answer as it comes, with an answer made so that the old way would show another; TB9, TB10 and MB4 by counting. Each gets its line in the release notes when it reaches a practice | in the files above |
| **Budgets** | rows for "Tasks, a tab or a list", "Edit Task opens", "Search tasks", "A mailbox", "A message": 1 call each; opening a task that is new for the user sends one save more. The times are 140 / 160 ms as in 1.6, a goal; Search has none before a measure | `ReadBudgets.tsv`, `ReadBudgetTests` |
| **No question to the database** | the guard is on with every table of the area named, and each window is opened, used and closed | `ReadAreaTests` and the tests above |
| **Both ways alike** | every tab, list and window over the trial's data, for a user with all clinics and one limited to some; each difference is one of TB1 to TB9 or MB1 to MB4, one written under [Published since](#published-since), or a fault. This alone shows that the service's answer is right | the trial (`tests/ApiTrialTests`), when G10 is there and the service answers |

## 6.4 What is built

All of it is switched off (`TaskReads.IsOn`): a practice reads as before.

- **B1** and **B2** as planned. When the API is away while somebody signs in, that session follows no tasks by events: the figure and the pop-ups come as before then.
- **B3** as planned.
- **B4** as planned. The documents of attachments go by the Images area ([READS-IMAGES.md](READS-IMAGES.md)). The history takes the name of a list that the task was in before from the answer's `References`, and shows its number when it is not among them.
- **B5** as planned: `TaskSideReads`, each window with one `ScreenLoader`. Search without the limit takes page after page in the background and ends when the window closes. Save in the windows of the inboxes and the blocked lists waits for the lists.
- **The rest of B3 and B4** (`TaskClickReads`): what a click asks for once, on the window's thread. Without an answer it is said, and nothing happens.
  - Before a list is deleted: what is in it, by `getTaskView` on the tabs `Main` and `Reminders`, as a reminder that is due later comes on the second alone. A user who is limited to clinics is not told of tasks of others; the API refuses to delete the list then.
  - Before a list is pasted: `getTaskListTree`, for the lists above it and the filters below it.
  - An attachment opened from the list of tasks, a task number on the clipboard, and whether a task is still there before it is deleted: `getTaskEdit`.
  - A patient or an appointment that is picked in Edit Task or in the filter: their row.
  - A new task: `getTaskListTree`, for its list and whose inbox that is.
- **One task or one commlog by its number**, in the data layer, for every window that has no more: `Tasks.GetOne`, `Tasks.IsTaskDeleted`, its notes, its attachments and whether the user has read it by `getTaskEdit`, `Commlogs.GetOne` by `getCommlog`. A commlog kept on this computer is offered again at the next sign-in when the API is away.
- **B6** as planned: `MyAlertReads`, started with the sign-in's stream. With it, the stream is tried again once a minute when the API was away while somebody signed in, so B2's limit above holds until then only. The question whether the user may see "Unfinalized Payments" is answered from the lists held; a user who may not sees the name without a number.
- **B7** as planned. "More" is a button beside Delete, there only while the box has more than it shows; it adds 200 up to 1,000, the most that one answer has. An empty date is no limit, as in the reads from the database.
- **B8** as planned: `MessageReads`. A received message comes with its raw text, as the preview takes its pictures and its HTML from there and a reply quotes it; every other one without. The names of the files of attachments are a second question, only for a message that has some, asked at the same time. A message is marked as read after it is shown. When a mailbox has more than 500 addresses, what is typed is searched for as well. These still ask the database: the patient of a message, their next appointment for a template, and a message that is opened from the Account, the Chart or an appointment.
- **B9**: `ApiRouting.GetReadOperationIds` names what these screens read, for the tasks and for the mailbox. Five screens are in `ReadScreen.All` (`TasksScreens`): a tab, Edit Task, a search, a mailbox, a message; each has its budget in the [design](../specs/api-reads.md#11-load-fast), and a test holds its calls. The times are goals: none of them was measured.

**While building,** each piece runs `OpenPmsApiTests` for its own classes and `BTASKTests`, which hold the code of today; `ProjectFileTests` for the two lists. The window's look does not change, but for "and 35 more" and the notice that nothing came: these two get pictures.

## D. Differences that stay

Found by [ReadTrial](READS-G10.md), each allowed there by a line that names this section.

| What | Today | Through the API |
|---|---|---|
| The text before a task (`Before`) | the patient without the middle initial | with it, as Edit Task and the choice of a patient have it: it helps to tell patients apart (decided 2026-12-28) |
| The number on the tab Patient (`Patient`) for a user limited to clinics | also tasks of other clinics while the task filters are disabled | never these (decided 2026-12-28). The program counts the same way since `0788883ab`; the line goes when that commit is in |
