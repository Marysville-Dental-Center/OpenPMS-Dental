# Port note: BUGS-TASKS, the task, commlog and alert bugs

The bugs of [api-tasks-commlog.md](../specs/api-tasks-commlog.md), section 9: the 32 found when the area was inventoried, and six found while fixing them. Each is fixed once: here, when it is in a window or
a calculation that stays, or loses staff's data today; in the API, when it sits only in saving code the API's operation replaces. Section 9 says for each what the program does now, or exactly what the API
must do. With them, the owner's two answers of 2026-12-22 on tasks ([owner-questions.md](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)):

- **A changed description** (not the short one) marks the task unread for its readers and pops up, as a new note does (bug 1).
- **A read-only task** is finished only by its author, the person whose inbox holds it, or with Edit Read Only Tasks, everywhere. One method, `Tasks.IsFinishAllowed`, decides for the task window, the task lists,
  the Chart's Set Complete and the reminders in the Appointments module, and `Tasks.Update` refuses anything else before it writes. The task window has no words of its own for this (it greys Done), so the
  refusal is the program's own for a missing permission, naming Edit Read Only Tasks.

One fork step, `2026122210` (a preference; no table or column). No layout change. New texts: "Set in each practice's Edit User" on the Alert Subs tab of the Central Manager's Edit User, and "none" in a task's
history. A removed one: "A one-time routine needs to be run. ...".

## Fixed in the program

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1 A changed description told nobody | Marks and pop-up by `Tasks.IsPopupNeeded` | `Tasks.cs`, `FormTaskEdit.cs` | `Bug1_AChangedDescription_PopsUp_TheShortOneDoesNot`, `Bug1_AChangedDescription_IsMarkedForItsReaders_AndPopsUp` |
| 2 A refused save had already deleted everybody's marks | `Tasks.SaveFromTaskEdit`: the task, then the marks; the Chart's Set Complete too | `Tasks.cs`, `FormTaskEdit.cs`, `ControlChart.cs` | `Bug2_...` (3) |
| 3 A task twice for a user subscribed to a list and to one above it | Once | `Tasks.cs` | `Bug3_...` |
| 4 A task shown as new to the user who wrote its note | The author's mark no longer sets the flag | `TaskUnreads.cs` | `Bug4_...` |
| 5 (later) Deleting from the list logged "Task list no longer exists" always | The list's name | `UserControlTasks.cs` | `Bug5_...` |
| 7 Pasting a list with filters on stopped with an error | The lists below it, at any depth | `TaskLists.cs` | `Bug7_...` |
| 8 After Cut, a dated tab moved the repeating list instead of copying it (API: here because it loses the list) | Always a copy | `UserControlTasks.cs` | `Bug8_...` |
| 10 A repeating reminder with frequency 0, or weekly without a day, hung the program | They count as 1, and as its own weekday | `Tasks.cs` | `Bug10_...` |
| 11 A reminder on the 29th to 31st stayed on February's last day | It goes back to the highest day of its group | `Tasks.cs` | `Bug11_...` (3) |
| 12 The history stopped with an error at a priority from or to none | "none", or "(DELETED)" | `TaskHists.cs` | `Bug12_...` |
| 13 (later) A task whose new appointment was deleted could not be saved | Saved, "(appointment deleted)" in the line | `Tasks.cs` | `Bug13_...` |
| 14 Delete and paste named the acting user as the task's author (API: here because the author is lost for good) | `UserNumHist` holds who did it | `FormTaskEdit.cs`, `UserControlTasks.cs` | `Bug14_...` |
| 16 An attachment whose document was deleted could not be saved | Saved; a document that exists gets its description only, not its whole row | `TaskAttachments.cs`, `FormTaskAttachmentEdit.cs` | `Bug16_...` |
| 17 A new task deleted in its window was copied to the other lists | It is not | `FormTaskEdit.cs`, `FormTaskSearch.cs`, `ControlChart.DictatedLists.cs` | `Bug17_...` |
| 18 A reopened task kept its finished time | Cleared; the next finish is now | `Tasks.cs`, `FormTaskEdit.cs` | `Bug18_...`, `MarkDone_WritesTheTaskTheMarksAndTheHistory` |
| 19 After a refused Reply, Save sent the task to the other person | The list and the Done box are put back | `FormTaskEdit.cs` | `Bug19_...` (2) |
| 20 Another user's change of priority, category, short description, read-only or reminder was overwritten (API: here because it loses their change) | Such a save is refused, as for the other fields | `Tasks.cs`, `FormTaskEdit.cs` | `Bug20_...` |
| 24 The Central Manager's sync deleted other users' alert subscriptions | It leaves them alone, and its Edit User saves none | `CentralSyncHelper.cs`, `FormCentralUserEdit.cs`, `AlertSubs.cs` | `CentralSyncHelper_PushUsers_LeavesThePracticesAlertSubscriptions` |
| 25 Commlogs saved as the program closed that did not change or could not be edited; "No" kept the entry | See section 3.5.1 of the design | `FrmCommItem.xaml.cs`, `FrmCommItem.BesideProgram.cs`, `FormOpenDental.cs` | `Bug25_...` (2) |
| 26 The recall list's Commlog copied a deleted entry, and a signature, to the other patients | Neither | `FormRecallList.cs`, `Commlogs.cs`, `FrmCommItem.xaml.cs` | `Bug26_...` |
| 29 Double-clicking a deleted reminder stopped with an error | "Task already deleted.", and its row goes | `ControlAppt.cs` | `Bug29_...` |
| 32 A new database asked for a one-time routine | Step 2026122210; the program no longer asks | `UserControlTasks.cs`, `db/` | `TaskAncestorsRoutineStepTests` (3) |
| 33 (new) Cancel after a note on a done task saved the window's other changes | Only the task opened again | `FormTaskEdit.cs` | `Bug33_...` |
| 34 (new) Reply's note missing from the history, and told to nobody when the reply was refused | As after Add Note | `FormTaskEdit.cs` | `Bug19_...` (2) |
| 35 (new) A read-only task's attachments could be changed from the task list | Read only there too | `UserControlTasks.cs` | `Bug35_...` |
| 36 (new) Saving a commlog of a hidden type removed its type | It keeps it | `FrmCommItem.xaml.cs` | `Bug36_...` |
| 37 (new) A task list with a task of no priority did not show when no priority is the default | It sorts below the others | `Tasks.cs` | `Bug37_...` |
| 38 (new) After Done, the next change from the list was refused as "altered by someone else" | The finished time to the second, as the row has it | `Tasks.cs` | `MarkDone_WritesTheTaskTheMarksAndTheHistory` |
| 58 (later) Done on a done task added to its history, and gave one without a finished time the present time | It loses its unread marks and nothing else | `Tasks.cs` | `Bug58_...` |

Read-only tasks: `ReadOnly_...` (2 in `BTASKTests`), `ReadOnlyTask_...` (2 in `FB2Tests`). The tests are in `tests/BTASKTests/TaskBugDbTests.cs` (business layer, scratch database), `tests/FB2Tests/TaskAndCommlogBugsTests.cs`
(the windows themselves, scratch database), `UnitTests` and `tests/ForkMigrationTests/TaskAncestorsRoutineStepTests.cs`.

## Fixed in the API, not in the program

| Bug | What the API does (in full in section 9) |
|---|---|
| 6 A list moved into one below it leaves its tasks' ancestors | Written again for every task moved |
| 9 Subscribing to an inbox leaves its future reminders unmarked | The subscriber's own marks |
| 15 Copies' notes get the time of sending, and no "New task added" | The notes' own times, and the line |
| 21 Archiving leaves the lists below with subscribers, reminders and inboxes | The whole tree |
| 22 The task of a withdrawn predetermination does not pop up | As any new task |
| 23 A deleted alert category: other computers keep its links | Both signals; its subscriptions go |
| 26 (part) No log line for the other patients' commlogs | One each |
| 27 "Returned Call" logged before the note is saved, and twice | With the note, once |
| 28 A text's commlog logged as an edit | As a create |
| 30 Lists taken out of a ring keep their tasks' ancestors | Written again |
| 31 The pop-up signal before the marks | Marks first |
| 57 A task done, or given another priority, in its list is still counted in the list above on other computers | The list is signalled too (`Bug57_...` in `FB2Tests` shows both) |

## Not a bug

None.

## Left

- Keeping a changed commlog's earlier text comes with the API (owner, 2026-12-22).
- Alert subscriptions the Central Manager's sync deleted before are not restored: nothing kept them.

## Tests run

Taken out again, the fixes make these fail: 16 of the 19 tests of `TaskBugDbTests` (bugs 1 to 4, 7, 10 to 12, 16, 18, 20, 37, 38 and a read-only task's refusal), all 15 of `TaskAndCommlogBugsTests` (bugs 1, 8,
14, 17, 19, 25, 26, 29, 33 to 36 and the read-only tasks) and `CentralSyncHelper_PushUsers_LeavesThePracticesAlertSubscriptions` (24).
The step's own tests (32) and the late finish of bug 11 were not run without their fix.

The gate (full build with analyzers, then the suites), on this branch:

| Suite | Passed | Skipped | Failed |
|---|---|---|---|
| BTASKTests | 56 | 0 | 0 |
| FB2Tests | 380 | 2 | 0 |
| UnitTests | 1722 | 3 | 0 |
| ForkMigrationTests | 153 | 2 | 0 |
| InitSqlTests | 26 | 0 | 0 |
| AdoptionValidation.Tests | 72 | 0 | 0 |
| TaskCategoryTests | 21 | 0 | 0 |
| M2MISCTests | 98 | 0 | 0 |
| M2APPTTests | 94 | 0 | 0 |
| BAPPTTests | 61 | 0 | 0 |
| P262MiscTests | 46 | 0 | 0 |
| P262LinksTests | 61 | 0 | 0 |
| P262SchemaTests | 30 | 4 | 0 |
| RegistryTests | 53 | 0 | 0 |
| BSHELLTests | 91 | 0 | 0 |
| M2CARRIERTests | 104 | 0 | 0 |
| M201Tests | 24 | 2 | 0 |
| ODOPTSTests | 109 | 0 | 0 |
| N64ATests | 50 | 0 | 0 |
| MaintenanceTests | 127 | 0 | 0 |
| InventoryTests | 87 | 0 | 0 |
| FORKROWSTests | 21 | 0 | 0 |
| DbConnectionSecurityTests | 265 | 3 | 0 |
| LibraryBindingTests | 18 | 0 | 0 |
| MiddleTierMockTests | 152 | 0 | 0 |
| MiddleTierHostTests | 22 | 0 | 0 |
| OpenPmsApiTests | 1708 | 24 | 0 |
| SoftphoneTests | 72 | 15 | 0 |
| S3aM1Tests | 68 | 0 | 0 |
| NoHqTests | 147 | 0 | 0 |
| FormatParityTests | 21 | 0 | 0 |
| UiRefreshTests | 476 | 118 | 0 |
| WindowChecksTests | 31 | 48 | 0 |
| ReleaseFlowTests | 298 | 7 | 1 |
| ProjectFileTests | 170 | 1 | 1 |

`ReleaseFlowTests` fails in `BuiltOwnFiles_NameTheProductAndTheReleaseVersion` because this worktree has no `opms_sip.dll` (built by `tools/Build-Softphone.ps1`, not by the solution).
`ProjectFileTests` fails in `DirectWrites_AreExactlyThoseOfTheList_WhichOnlyGetsShorter`: it says "alertsub: 0 SQL writes, the list has 2: make the list shorter", which is bug 24. The first run of the gate also failed two tests of
`MiddleTierMockTests` (a private method that called the Middle Tier, now public) and one of `S3aM1Tests` (the reminders' menu has an Opening now, which its list of menus names); the counts above for those two
and for BTASKTests, FB2Tests, UnitTests, M2APPTTests, BAPPTTests, NoHqTests, FormatParityTests and UiRefreshTests are from the run after that, S3aM1Tests from one more after its list was changed.

`tests/ProjectFileTests/DirectWriters.tsv` was not changed here (the lead rewrites it).

## Proposed release notes

- Changing a task's description marks it unread and pops up for the people who follow it, as a new note does. The short description does not.
- A read-only task can be marked done only by its author, by the person whose inbox it is in, or with Edit Read Only Tasks: also in the Chart and in the reminders of the Appointments module.
- When saving a task is refused because someone else changed it, nobody's unread marks are lost any more, and a change someone else made to its priority, category, short description or reminder is no longer
  overwritten.
- A monthly reminder on the 29th, 30th or 31st goes back to that day after a short month, and a yearly one of February 29 comes back in leap years. A reminder without a frequency no longer freezes the program.
- A task that is opened again loses its finished time, and gets a new one when it is finished again.
- A refused Reply no longer sends the task to the other person at the next Save, and its note is told to the task's readers.
- Delete in a new task's window no longer leaves copies in the other lists chosen for it.
- A task reaches you once, also when you are subscribed to its list and to a list above it: one pop-up, and the right number on the Tasks button.
- Cancel after adding a note to a finished task no longer saves the other changes made in the window.
- Opening a dated task tab after Cut no longer moves the repeating list.
- Task history opens also for tasks that had no priority, and task lists show them when no priority is the default.
- A task attachment whose image was deleted can be saved again.
- Commlogs: when the program closes, only those you changed are saved, and an entry you chose not to save is not kept. An entry of a type that is hidden now keeps its type.
- Recall List, Commlog for several patients: nothing is entered for the others when you delete the entry, and a signature is not copied to them.
- **Central Manager:** syncing users no longer deletes alert subscriptions in the practices' databases. Subscriptions lost in an earlier sync have to be set again in Edit User, Alert Subs.
- A new database no longer asks to run a one-time routine when Tasks is opened (step 2026122210).
