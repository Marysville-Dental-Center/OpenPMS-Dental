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
| HL7 messages (`MessageParser.Process`, `EcwADT`, `EcwSIU`) | `upsertAppointmentFromHl7` |
| Database Maintenance, every check and the patient's tools | `runAppointmentsMaintenanceCheck` |
| Operatories, Combine (`Operatories.MergeOperatoriesIntoMaster`) | `mergeOperatories` |
| The module's Update Provs on Future Appts | `updateOperatoryAppointmentProviders` |
| Deleting a Web Sched ASAP blockout, which nothing makes any more | an operation, or the menu item's removal |
| A plan that no longer exists taken off appointments (`InsPlans.ResetAppointmentInsplanNum`) | insurance setup's repair |

Also direct, without a marked block, and theirs to route: `Providers.RemoveProvsFromFutureSchedule` and `Providers.Merge` (providers), `Employees.Delete` (employees), `InsPlans.ChangeReferences` (insurance setup). `glidewellacct` and `glidewellmsg` stay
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

## What a person notices once it is on

- A new appointment is on the schedule when Edit Appointment is saved, not while it is open.
- Breaking or unscheduling shows the broken procedure's window first, then saves once. A break refused after it must be entered again.
- A second person who drags the same appointment is told that it was moved, and sees where it is.
- An appointment that no longer fits after Edit Appointment is shortened or sent to the Unscheduled List by the same save, and the program says so.
- Edit Day: someone else's change of that day stops the save.
- Closing Operatories or Appointment Types with a change that is refused asks whether to lose it.
- Edit Lab Case stores a new lab case with Save, or before its lab slip.
- A copied appointment view is entered in the Audit Trail when it is made, also when its window is then cancelled.

## Gaps in the specification or the service

1. `AppointmentBroken` has no `BillingNote`: the broken procedure's account note is a second save.
2. `deleteAppointments` does not say which broken procedure it charted (`ProcNumsCompleted`): the note of 1 and Materials used are lost when an appointment is broken by its deletion.
3. `FitPlace` gives no reason (overlap or blockout), and fits scheduled appointments only: the program also shortened complete and broken ones and patient notes.
4. `FitPlace` unschedules an existing appointment whose start is covered; the program left it there, one step long. The program does not ask for it then.
5. `deleteAppointments` with `Source` `Pinboard` enters "Deleted from pinboard while closing" also for Clear, and refuses a pinned patient note (no date): the program sends `Schedule` for it, which needs Appointment Delete.
6. `createProcedures` dates a first visit today, not on the appointment's date, and cannot say that the procedures are for an appointment: those added in the window stay, attached to none, when it is cancelled.
7. `cancelNewAppointment` has no counterpart for a new appointment that was never stored: its "Create cancel" line is not written.
8. A new planned appointment pinned from the Chart is sent as finished (`IsDraft` false), so it is entered in the Audit Trail as created.
9. No operation writes the HL7 scheduling message; no operation deletes a Web Sched ASAP blockout.
10. `copyApptView` enters its line at once; there is no way to take a cancelled copy back without a second line.
11. `replaceOperatorys` does not take the two Web Sched links of an operatory.

Closed by `c4193ac`: `getAppointment` is open to the Chart's permission, so Edit Appointment opened from the Chart by a user without the Appointments module is saved. `saveAppointmentEdit` takes `LabCaseNums` since then; the lab cases still go in a request of
their own (`attachLabCases`).

## Tests

New: `AppointmentsSaveTests` (29) and `AppointmentsSetupTests` (17) in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types: the request, what the program's objects hold afterwards, a question, a refusal, a change
made elsewhere, a lost answer, and that with the area off the direct code runs and the API is never called. The windows themselves were built and their source rules checked; none was driven against the stand-in. An automation's appointment type and Edit
Appointment's group note on arrival have no test of their own.

Gate of 2026-12-23, a full build with analyzers and 47 suites: 10,008 tests, 9,819 passed, 188 skipped (galleries, devices), 1 failed: `M2APPTTests`, `Drag_RefusedOrCancelled_LeavesTheProceduresAlone`, which reads the module's source and found the
routed part's `return` first; it now looks after that part, and the suite passes (94 of 94). Among them: `OpenPmsApiTests` 1,926 passed, 24 skipped of 1,950; `UnitTests` 1,722, 3 skipped of 1,725; `UiRefreshTests` 476, 119 skipped of 595;
`ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `FormatParityTests` 21; `BAUDITTests` 86; `MiddleTierMockTests` 152. Not run: `WindowChecksTests`, and `-Mode Full`.
