# Port note: MA-ROUTE-APPT, appointments and schedules through the OpenPMS API, switched off

Design: [api-appointments.md](../specs/api-appointments.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `682c7be`; the client is at `720d4db`.
**The program is unchanged:** `ApiArea.Appointments` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. It is switched on together with procedures and treatment plans, and only when no `AppointmentCalls.KeepDirect` is left:
the API says so itself, by listing `AppointmentsArea` once its second round (lab cases inside Edit Appointment, the maintenance checks, HL7, the operatory tools) is served.

Routed, a save makes no direct write of these tables, signals nothing and writes no log line that the API writes. A refusal is shown in the API's words, nothing is saved, and the screen is read again: an appointment dragged is back where it was.

## Tables and saves

15 tables: `appointment` and `histappointment`, `apptfield`, `appointmenttype`, `appointmentrule`, `apptview`, `apptviewitem`, `userodapptview`, `operatory`, `schedule`, `scheduleop`, `labcase`, `labcaseproduct`, `laboratory`, `labturnaround`. The code is in
`OpenPmsDentalBusiness/Api/Appointments`. The tests are in `tests/OpenPmsApiTests`: **A** `AppointmentsSaveTests`, **S** `AppointmentsSetupTests`.

| Table or save | Method routed | Operation | Test |
|---|---|---|---|
| Edit Appointment, Save: the appointment, its procedures attached, detached, taken from another, completed or taken back, its break, its place | `AppointmentEdits.Save` (`FormApptEdit.Routed.cs`) | `getAppointment`, `saveAppointmentEdit` | A |
| Edit Appointment, a new one: stored by Save, or as a draft for Lab, Requirements, a custom field or a task; Cancel | `AppointmentEdits.Save`, `CancelNew` | `saveAppointmentEdit` (`IsDraft`), `cancelNewAppointment` | A |
| Edit Appointment, quick procedures, the type's procedures, Remove | `AppointmentProcedures.Add`, `Delete`, `ApptEdit.QuickAddProcs`, `Appointments.ApptTypeMissingProcHelper` | `createProcedures`, `deleteProcedures` | A; the first is `ProceduresSaveTests`' |
| Delete: Edit Appointment, the module, the Unscheduled List, a pinned one, a patient set to Deceased | `AppointmentSaves.Delete` | `deleteAppointments` | A |
| Drag on the schedule, and drop from the pinboard | `AppointmentSaves.Move` | `getAppointment`, `moveAppointment` | A |
| A planned appointment scheduled | `AppointmentSaves.SchedulePlanned` | `schedulePlannedAppointment` | A |
| A recall's appointment: Recall List, Make Recall Appointment | `AppointmentSaves.CreateRecall` | `createRecallAppointment` | A |
| Break, Send to Unscheduled List | `AppointmentL.BreakRouted`, `UnscheduleRouted` | `breakAppointment`, `unscheduleAppointment` | A |
| Confirmation, seating, dismissal: the module, its text messages, the Confirmation List | `Appointments.SetConfirmed`, `AppointmentSaves.ConfirmMany` | `confirmAppointment`, `confirmAppointments` | A |
| Set Complete | `Appointments.CompleteRouted` (the procedures area) | `completeAppointment` | `ProceduresSaveTests` |
| Resize on the schedule | `Appointments.SetPattern` | `getAppointment`, `resizeAppointment` | A |
| Pinboard, Change Provider | `AppointmentSaves.ChangeProvider` | `changeAppointmentProvider` | A |
| ASAP, the ASAP List, an automation | `Appointments.SetPriority` | `setAppointmentsPriority` | A |
| Automation: appointment type | `Automations.Trigger` | `setAppointmentType` | none |
| Custom fields | `ApptFields.Upsert`, `DeleteFieldForAppt` | `setAppointmentField` | A |
| Planned appointments in the Chart: order, Done | `AppointmentSaves.ReorderPlanned`, `SetPlannedDone` | `reorderPlannedAppointments`, `setPlannedAppointmentsDone` | A |
| Time locked for all | `Appointments.SetAptTimeLocked` | `lockAllAppointmentTimes` | A |
| The plans of the appointments ahead | `Appointments.UpdateInsPlansForPat`, `UpdateInsPlansForPats` | `syncAppointmentInsPlans` | A |
| Descriptions: Database Maintenance's Appt Procs, a procedure changed | `Appointments.UpdateProcDescriptForAppts` | `refreshAppointmentDescriptions` | A |
| Edit Day | `ScheduleSaves.SaveDay` | `getScheduleDay`, `saveScheduleDay` | S |
| Schedule window: Clear, Paste, Repeat | `Schedules.Clear`, `ScheduleSaves.Copy` | `clearSchedules`, `copySchedules` | S |
| Blockouts: new, pasted, edited, dragged, resized, deleted, cut, copied | `Schedules.SaveBlockout`, `DeleteBlockout`, `ScheduleSaves.MoveBlockout`, `LogBlockoutCopied` | `getScheduleBlock`, `createBlockout`, `updateBlockout`, `moveBlockout`, `deleteBlockout`, `logBlockoutCopied` | S |
| Blockouts of a day, an operatory, a clinic cleared; days and weeks copied | `Schedules.ClearBlockoutsForDay`, `ForOp`, `ForClinic`, `CopyBlockouts` | `clearBlockouts`, `copyBlockouts` | S |
| Appointment views: save, copy, order, delete | `AppointmentSetupSaves.SaveView`, `ApptViews.CopyView`, `ReorderViews`, `ApptViews.Delete` | `getApptViewWhole`, `saveApptView`, `copyApptView`, `reorderApptViews`, `deleteApptView` | S |
| The view a user opened | `UserodApptViews.InsertOrUpdate` | `setUserApptView`, in the background | S |
| Operatories: the list, the setup wizard | `Operatories.Sync` | `getAllOperatorys`, `replaceOperatorys` | S |
| Appointment types with the window's two checks and the color of the appointments ahead | `AppointmentSetupSaves.SaveAppointmentTypes` | `getAllAppointmentTypes`, `replaceAppointmentTypes` | S |
| Double booking rules | `AppointmentRules.Insert`, `Update`, `Delete` | create, update and delete of the row | S |
| Lab cases with their products; attached; deleted | `LabSaves.SaveCase`, `LabCases.AttachToAppt`, `AttachToPlannedAppt`, `Delete` | `getLabCaseWhole`, `saveLabCase`, `attachLabCases`, `deleteLabCase` | S |
| Laboratories with their turnaround times | `LabSaves.SaveLaboratory`, `Laboratories.Delete` | `getLaboratoryWhole`, `saveLaboratory`, `deleteLaboratory` | S |

- **Someone else's change is never overwritten.** A drag, a drop, a break or a resize compares the appointment with what the schedule drew, then sends its ETag: the second of two people is told, and nothing is done. Edit Appointment sends only what the
  user changed, and is refused when the appointment was moved, or one of those columns changed, since it was loaded. Hours, blockouts, views, lab cases and laboratories compare the whole record.
- **A question the window asked itself is answered in the request**; one the API finds alone is shown in its words. No stops the save, except where No is a choice (prospective, provider fees, completed procedures' provider, reset confirmation).
- **Writers without a routed save** throw when they are called while the area is on (`AppointmentCalls.CheckDirect`): `Appointments.Insert`, `Update`, `Sync` and `Delete` among them.
- **A move waits as before**: one read and one save, and the module shows what is stored. Only the view a user opened is stored behind the module.
- **Claims, dictation and recorded visits** go by the appointment's times and by the `Appointment` signal, which the API writes; the status answer puts the seat time into the program's own row at once.
- **Found by the tests and fixed**: a question of the API whose code has capitals (`ScheduleReplace`) was read as a plain refusal (`ApiTransport.CleanQuestionCode`).
- The 7 tables first described by hand, and the 5 whole reads, are generated since MA-ROUTE-ROWS-2 (`tools/api-client/rows.txt`, `operations.txt`). Compared column by column they were the same; the generated ones also have the plain creates, updates
  and deletes of `appointment`, `schedule`, `labcase`, `labcaseproduct` and `labturnaround`, and the create and update of one `operatory`, which the area leaves to its own saves.

## Not routed, and why

Each of these keeps writing the tables itself, inside `AppointmentCalls.KeepDirect`, and has to be gone before the area is switched on:

| What | Waits for |
|---|---|
| HL7 messages (`MessageParser.Process`, `EcwADT`, `EcwSIU`) | the HL7 area; `importHl7Appointment` is served |
| Database Maintenance, every check and the patient's tools | nothing any more: to be routed to `runAppointmentsMaintenanceCheck` |
| Operatories, Combine (`Operatories.MergeOperatoriesIntoMaster`) | nothing any more: to be routed to `mergeOperatories` |
| The module's Update Provs on Future Appts | nothing any more: to be routed to `updateOperatoryAppointmentProviders` |
| Deleting a Web Sched ASAP blockout, which nothing makes any more | an operation, or the menu item's removal |
| A plan that no longer exists taken off appointments (`InsPlans.ResetAppointmentInsplanNum`) | insurance setup's repair |

Also direct, without a marked block, and theirs to route: `Providers.RemoveProvsFromFutureSchedule` (providers; their merge is `mergeProviders`), `Employees.Delete` (employees), `InsPlans.ChangeReferences` (insurance setup). `glidewellacct` and `glidewellmsg` stay
the program's: one holds a vendor's key, the other is written only after that vendor answered. The scheduling message of HL7 (SIU) is still written by the program, after each save. Requirements of a student and the tasks of an appointment belong to their areas.

## Mixed saves

What the program does beside the API's part, always after it:

| Save | Directly after | If that fails |
|---|---|---|
| Break, by any path | the adjustment, the commlog entry, the broken procedure's account note, the automation | the appointment is broken |
| Any save, with an HL7 definition | the scheduling message | the appointment is saved |
| Operatories | their Web Sched links (setup lists) | the operatories are saved |
| An insurance change | the plans of the appointments ahead | the refusal is shown; the insurance is saved |
| A patient set to Deceased | the appointments ahead | the patient is saved |

## Parity

Read through save by save on 2026-12-23: the program's own path, the routed one, and the service's code (`c591d7e`, specification `831d0d4`). Each difference has the verdict the
[plan](../specs/api-migration.md) asks for. Service files are under `crates/api/src/routes/core/` of the API's service; BI/ is
`OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. With the area off nothing differs.

| # | Save | Difference, routed | Verdict |
|---|---|---|---|
| 1 | Every save | API away: a drag is refused at once and the appointment is back where it was; windows stay open; the opened view is not stored | OWNER: ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 2 | Every save | Someone else's change stops it: a second drag, a break, Edit Appointment, Edit Day, a list (closing Operatories or Appointment Types then asks whether to lose the changes), a delete of one that left the Unscheduled List | OWNER: ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 3 | Break and unschedule of a complete appointment | Entered under Edit Completed Appointment | BUG 5 |
| 4 | A procedure moved between appointments | The line on the old appointment has the new date | BUG 6 |
| 5 | The Confirmation List's e-mails | The change of status is in the Audit Trail | BUG 9 |
| 6 | Edit Blockout | The operatories it left are told too | BUG 14 |
| 7 | Edit Day, Clear | The Audit Trail says what was saved, and nothing for a cancelled window | BUG 15 |
| 8 | A resize shortened by a blockout | Logged with the length saved | BUG 17 |
| 9 | Deleting a laboratory | Its turnaround times go with it | BUG 21 |
| 10 | A blockout replaced by another | Its deletion is logged | BUG 29 |
| 11 | A drag that resets the confirmation | The missing space in the line | BUG 30 |
| 12 | Edit Appointment, an appointment whose start is under another one | Sent to the Unscheduled List. The program cuts it to one step and leaves it there, still overlapping | BUG, no number |
| 13 | A double click for a recall, or for an appointment of the Unscheduled List, on a time that is partly taken | **Refused** for the overlap, the blockout or double booking, and the frequency is asked; the program places it, then shortens it to fit or sends it to the pinboard (M/ControlAppt.cs:315, 4640) | CLOSE (API): `FitPlace` for `createRecallAppointment` and `moveAppointment` from there (`appt_move.rs:212`, `526`) |
| 14 | Arrival, by any path | **The visit's group note is not made** (BI/Appointments.cs:3417) | CLOSE (API): with `autonoteproccode`, in the program's next release (the service's `on_arrival`) |
| 15 | An automation that sets the type or the ASAP mark | Edit Appointment is asked of the user who set it off; the program asks nothing (BI/Automations.cs:288) | CLOSE (API): none for the source `Automation` (`appt_small.rs:238`, `789`; `spec.rs:2582`, `2670`) |
| 16 | Resize of a completed appointment on the schedule | Edit Completed Appointment is asked, and the line is under it; the program asks Resize Appointment alone and logs under Edit Appointment (`ControlApptPanel.cs:1162`) | CLOSE (API): as the program (`appt_small.rs:695`, `704`) |
| 17 | Break by deletion | The broken procedure is not named in the answer, so its account note and Materials used are not saved | CLOSE (API): `ProcNumsCompleted` in the answer of `deleteAppointments` (`appt_delete.rs:286`) |
| 18 | Break | The broken procedure's account note is a second save | CLOSE (API): `BillingNote` in `Broken` (`appt_break.rs:49`) |
| 19 | Edit Appointment, a complete or broken appointment or a patient note that no longer fits | Not shortened; the program shortens it. The program also cannot say whether an appointment or a blockout was in the way | CLOSE (API): fit them too, and give the reason (`appt_edit.rs:421`) |
| 20 | The pinboard's Clear | The line says "Deleted from pinboard while closing"; a pinned patient note cannot be deleted without Delete Appointment | CLOSE (API): a source for Clear, and patient notes (`appt_delete.rs:86`, `152`) |
| 21 | Pinboard, Change Provider | Move or Create Appointment is asked and a line written; the program does neither. The design decided it, not the owner | CLOSE (API): as the program, or put it to the owner (`appt_small.rs:742`, `768`) |
| 22 | Quick procedures added to an appointment of a new patient | The first visit is today, not the appointment's date | CLOSE (API): take the appointment's date (`proc_create.rs:279`) |
| 23 | A deleted patient who gets an appointment | Archived without its line; [bug 17 of patients](../specs/api-patients.md#9-bugs-found) wants it | CLOSE (API): write it (`appt_edit.rs:888`) |
| 24 | A new planned appointment pinned from the Chart | Entered as created; the program enters nothing until it is scheduled | CLOSE (API): no line for one made for the pinboard, planned ones too (`appt_edit.rs:800`) |
| 25 | A copied view, its window then cancelled | The line is there; the program writes it at OK (F/FormApptViews.cs:138) | CLOSE (API): log a copy when it is first saved, or take the line back with its delete (`apptviews.rs:221`) |
| 26 | A new appointment by double click (new patient, patient note, planned) | On the schedule only once it is saved, so another computer can take the time; cancelled, there is no "Create cancel" line | CLOSE (program): store a draft (`IsDraft`) when the window opens, and `cancelNewAppointment` at Cancel (M/ControlAppt.Routed.cs:48) |
| 27 | Completed procedures of another provider | The message is shown twice, as in [procedures](MA-ROUTE-PROC.md#parity) | CLOSE (program): F/FormApptEdit.Routed.cs:87, M/ControlAppt.cs:1094 |
| 28 | A break that is refused | What was typed in the Broken Procedure window is lost | CLOSE (program): keep it and open the window with it again (`AppointmentL.Routed.cs:211`) |
| 29 | Operatories, Combine; Update Provs on Future Appts; Database Maintenance | Still written by the program; `mergeOperatories`, `updateOperatoryAppointmentProviders` and `runAppointmentsMaintenanceCheck` are served now | CLOSE (program): route them (BI/Operatories.cs:371, M/ControlAppt.cs:4162, F/FormDatabaseMaintenance.cs:932, F/FormDatabaseMaintenancePat.cs:205, 324, 405) |
| 30 | Deleting a Web Sched ASAP blockout; a plan that is gone taken off appointments; a provider or employee removed | Still written by the program | CLOSE (program): remove the menu item or use `deleteBlockout` (M/ControlAppt.cs:2337); the others with insurance setup (BI/InsPlans.cs:1656), providers and employees |
| 31 | HL7 messages | Still written by the program; `importHl7Appointment` is served | CLOSE (program): with the HL7 design (`HL7/MessageParser.cs:24`, `HL7old/EcwADT.cs:11`, `EcwSIU.cs:10`) |

The bugs of the design's [section 9](../specs/api-appointments.md#9-bugs-found) that are fixed in the program too are no difference, nor are the owner's answers the program has already (planned appointments' deletes, double booking over the
provider's day, arrival from the Confirmation List, [RULES-A](RULES-A.md)). Not differences either: procedures added in a new appointment's window stay after Cancel, as before; the Web Sched links of an operatory are saved after the list; a lab case is stored by its Save.

## Tests

New: `AppointmentsSaveTests` (29) and `AppointmentsSetupTests` (17) in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types: the request, what the program's objects hold afterwards, a question, a refusal, a change
made elsewhere, a lost answer, and that with the area off the direct code runs and the API is never called. The windows themselves were built and their source rules checked; none was driven against the stand-in. An automation's appointment type and Edit
Appointment's group note on arrival have no test of their own.

Gate of 2026-12-23, a full build with analyzers and 47 suites: 10,008 tests, 9,819 passed, 188 skipped (galleries, devices), 1 failed: `M2APPTTests`, `Drag_RefusedOrCancelled_LeavesTheProceduresAlone`, which reads the module's source and found the
routed part's `return` first; it now looks after that part, and the suite passes (94 of 94). Among them: `OpenPmsApiTests` 1,926 passed, 24 skipped of 1,950; `UnitTests` 1,722, 3 skipped of 1,725; `UiRefreshTests` 476, 119 skipped of 595;
`ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `FormatParityTests` 21; `BAUDITTests` 86; `MiddleTierMockTests` 152. Not run: `WindowChecksTests`, and `-Mode Full`.
