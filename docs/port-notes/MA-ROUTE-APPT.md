# Port note: MA-ROUTE-APPT, appointments and schedules through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-appointments.md](../specs/api-appointments.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `7c43fd0`, the client's too; compared with the service `db3b082`, the rows to close by the API with `842ec40dd` and `527b3abb`: 14 was still open there and is closed since (2026-12-29).
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.Appointments` was not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. It was switched on together with procedures and treatment plans, and only when no `AppointmentCalls.KeepDirect` is left:
the API says so itself, by listing `AppointmentsArea` once its second round (lab cases inside Edit Appointment, the maintenance checks, HL7, the operatory tools) is served, as it is at `db3b082` but for the feature itself.

Routed, a save makes no direct write of these tables, signals nothing and writes no log line that the API writes. A refusal is shown in the API's words, nothing is saved, and the screen is read again: an appointment dragged is back where it was.

## Tables and saves

15 tables: `appointment` and `histappointment`, `apptfield`, `appointmenttype`, `appointmentrule`, `apptview`, `apptviewitem`, `userodapptview`, `operatory`, `schedule`, `scheduleop`, `labcase`, `labcaseproduct`, `laboratory`, `labturnaround`. The code is in
`OpenPmsDentalBusiness/Api/Appointments`. The tests are in `tests/OpenPmsApiTests`: **A** `AppointmentsSaveTests`, **S** `AppointmentsSetupTests`, **R** `AppointmentsRoundTwoTests`.

| Table or save | Method routed | Operation | Test |
|---|---|---|---|
| Edit Appointment, Save: the appointment, its procedures attached, detached, taken from another, completed or taken back, its break, its place | `AppointmentEdits.Save` (`FormApptEdit.Routed.cs`) | `getAppointment`, `saveAppointmentEdit` | A |
| Edit Appointment, a new one: a draft when its window opens, or for Lab, Requirements, a custom field or a task; Save; Cancel | `AppointmentEdits.StoreDraft`, `Save`, `CancelNew`, `CancelUnsaved` | `saveAppointmentEdit` (`IsDraft`, `IsPinned`, `LabCaseNums`), `cancelNewAppointment`, `cancelUnsavedAppointment` | A, **R** |
| Edit Appointment, quick procedures, the type's procedures, Remove | `AppointmentProcedures.Add`, `Delete`, `ApptEdit.QuickAddProcs`, `Appointments.ApptTypeMissingProcHelper` | `createProcedures` (`Source` `Appointment`), `deleteProcedures` | A, R |
| Delete: Edit Appointment, the module, the Unscheduled List, the pinboard's Clear and what is left on it at closing, a patient set to Deceased | `AppointmentSaves.Delete` | `deleteAppointments` | A, R |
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
| Appointment views: save, copy, order, delete | `AppointmentSetupSaves.SaveView`, `SaveCopy`, `ReorderViews`, `ApptViews.Delete` | `getApptViewWhole`, `saveApptView`, `copyApptView`, `reorderApptViews`, `deleteApptView` | S |
| The view a user opened | `UserodApptViews.InsertOrUpdate` | `setUserApptView`, in the background | S |
| Operatories: the list with their Web Sched appointment types, the setup wizard | `Operatories.Sync` | `getAllOperatorys`, `replaceOperatorys` | S |
| Operatories: Combine; Update Provs on Future Appts | `Operatories.MergeOperatoriesIntoMaster`, `AppointmentSetupSaves.UpdateProviders` | `mergeOperatories`, `updateOperatoryAppointmentProviders` | `ParityAppointmentsTests` |
| Database Maintenance, the 15 fixes that write these tables | `AppointmentMaintenance.Run` | `runAppointmentsMaintenanceCheck` | `ParityAppointmentsTests` |
| A provider hidden: off the schedule ahead; an employee deleted | `Providers.RemoveProvsFromFutureSchedule`, `Employees.Delete` | `removeProvidersFromSchedule`, `deleteEmployee` (`If-Match: *`: the program reads employees from the database) | R |
| Appointment types with the window's two checks and the color of the appointments ahead | `AppointmentSetupSaves.SaveAppointmentTypes` | `getAllAppointmentTypes`, `replaceAppointmentTypes` | S |
| Double booking rules | `AppointmentRules.Insert`, `Update`, `Delete` | create, update and delete of the row | S |
| Lab cases with their products; attached; deleted | `LabSaves.SaveCase`, `LabCases.AttachToAppt`, `AttachToPlannedAppt`, `Delete` | `getLabCaseWhole`, `saveLabCase`, `attachLabCases`, `deleteLabCase` | S |
| Laboratories with their turnaround times | `LabSaves.SaveLaboratory`, `Laboratories.Delete` | `getLaboratoryWhole`, `saveLaboratory`, `deleteLaboratory` | S |

- **Someone else's change is never overwritten.** A drag, a drop, a break or a resize compares the appointment with what the schedule drew, then sends its ETag: the second of two people is told, and nothing is done. Edit Appointment sends only what the
  user changed, and is refused when the appointment was moved, or one of those columns changed, since it was loaded. Hours, blockouts, views, lab cases and laboratories compare the whole record, the products of a lab case and a laboratory's turnaround times
  as in [LOST-CHANGES](LOST-CHANGES.md).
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
| HL7 messages (`MessageParser.Process`, `EcwADT`, `EcwSIU`) | the readers stop before the first row, and so does the HL7 service ([HL7-GUARD](HL7-GUARD.md)); the API takes the messages itself ([design](../specs/api-hl7.md)) |
| A plan that no longer exists taken off appointments (`InsPlans.ResetAppointmentInsplanNum`) | insurance setup: with it on, its own repair runs and this one is not called |

Also direct, without a marked block, and theirs to route: `Providers.Merge` (`mergeProviders`) and `InsPlans.ChangeReferences` (insurance setup). `glidewellacct` and `glidewellmsg` stay
the program's: one holds a vendor's key, the other is written only after that vendor answered. The scheduling message of HL7 (SIU) is still written by the program, after each save. Requirements of a student and the tasks of an appointment belong to their areas.

## A break without a broken procedure

When the user was shown no broken procedure, a break says so (`IsProcedureCharted` false; `AppointmentSaves.Break`, `AppointmentEdits`). Left out, the API goes by the practice's setting (`BrokenApptProcedure`), which can
have been changed on another computer and not be known here yet: it charted the procedure, with its fee, and nobody was asked. Where both kinds are charted the API then refuses the break (`broken_type_required`): the
program reads the settings again and says what to do.

## Mixed saves

What the program does beside the API's part, always after it:

| Save | Directly after | If that fails |
|---|---|---|
| Break, by any path | the adjustment, the commlog entry, the automation | the appointment is broken |
| Any save, with an HL7 definition | the scheduling message | the appointment is saved |
| A provider, saved as hidden | the schedule ahead | the provider is hidden, and staff are told that the hours are still there |
| An insurance change | the plans of the appointments ahead | the refusal is shown; the insurance is saved |
| A patient set to Deceased | the appointments ahead | the patient is saved |

## Parity

Read through save by save on 2026-12-23: the program's own path, the routed one, and the service's code (`c591d7e`, specification `831d0d4`); again with `db3b082` and `7c43fd0`, its round two; the rows to close once more against the
service at `842ec40dd` (2026-12-24), whose code is read, not run; what it takes the program sends already, tested on the stand-in (`AppointmentsRoundThreeTests`). The service was read again at `b716e25c` on 2026-12-25 (read, not run): 14 was still open; it is closed since, with the other rows of the API (2026-12-29). Each difference has the verdict the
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
| 14 | Arrival, by any path | **The visit's group note is not made** (BI/Appointments.cs:3417) | CLOSED (API): **not specified**: no operation that sets the arrival says that it makes the visit's group note, and `autonoteproccode` is not among its tables (the service's `on_arrival`) |
| 43 | Save of a new appointment that was stored as its window opened | Edit Appointment is asked beside Create Appointment | CLOSED (API): Create alone for the user's own draft (`appt_edit.rs`, `Input::read`) |
| 44 | A new appointment dropped from the pinboard; one of the Unscheduled List put where the schedule was double clicked | Move Appointment is asked; the program asks Create Appointment | CLOSED (API) |
| 31 | HL7 messages | Not taken: the HL7 service and its readers stop. `importHl7Appointment` is served | OWNER: [a practice with HL7 stays on the version before](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23) until the API exchanges them ([design](../specs/api-hl7.md#5-steps), step 4; 5 for the older eClinicalWorks formats). Everywhere else there are none ([HL7-GUARD](HL7-GUARD.md)) |
| 33 | A provider hidden, an employee deleted | The other computers read the schedule again; the employee's certifications go too, and nobody reports to the employee any more | BUG 35 |
| 34 | A resize that ends at the length there was (the lower edge clicked, or dragged back) | Nothing is written; the program writes a row of the appointment's history and the line "Appointment resized from the appointment module." (`ControlApptPanel.cs:1250`) | BUG 37 |
| 35 | A laboratory, an appointment view or a blockout changed | Its turnaround times, items and operatories that are the same keep their rows; the program deletes them all and writes them again. Nothing refers to such a row | BUG, found by the [trial](API-TRIAL.md) |
| 36 | Edit Appointment closed with Cancel | The billing list is not signalled: nothing was saved. The program signals it at every close (F/FormApptEdit.cs, `FormApptEdit_FormClosing`) | BUG, as 40 of [procedures](MA-ROUTE-PROC.md#parity) |
| 37 | Combine Operatories | The other computers are told that the appointments moved; the program tells them of the operatories only (F/FormOperatories.cs) | BUG, found by the trial |
| 38 | Database Maintenance corrects appointments, schedules, operatories or appointment views | The other computers are told with the correction. The program tells them when the window closes, and only of the lists they keep, so not of appointments and schedules (F/FormDatabaseMaintenance.cs, `FormDatabaseMaintenance_FormClosing`) | BUG, found by the trial |
| 39 | Database Maintenance corrects the order of planned appointments | The maintenance log calls it an update; the program calls it an insert (BI/DatabaseMaintenances.cs, `AppointmentPlannedDuplicateItemOrderPlanned`) | BUG, found by the trial |
| 40 | The schedule window (Setup, Schedules) is closed after something was pasted, repeated or cleared | Each change has its line in the Audit Trail. The program adds one without a text when the window closes (F/FormSchedule.cs, `FormSchedule_FormClosing`) | BUG, found by the trial |
| 41 | The first row of a planned appointment's history | The times arrived, seated and dismissed are the appointment's day at midnight, as those of any new appointment; the program leaves them empty in that row (`AppointmentL.CreatePlannedAppt`). No window shows them | BUG, found by the trial |
| 42 | A new appointment | The program writes a row of `entrylog` beside the Audit Trail's line (BI/SecurityLogs.cs, `MakeLogEntry`); the API writes none | CLOSED (API), found by the trial |

Closed by the program on 2026-12-23, each with a test on the stand-in (`ParityAppointmentsTests`): 27, the message about completed procedures of another provider is shown once; 28, a refused break offers the broken procedure's window again with what was
typed (when someone else changed the appointment meanwhile, its notes are shown to copy); 29, Combine Operatories, Update Provs on Future Appts and the 15 fixes of Database Maintenance go through `mergeOperatories`,
`updateOperatoryAppointmentProviders` and `runAppointmentsMaintenanceCheck`. Bug 34, an appointment that was there and starts under another one, is fixed in the program too.

Closed by the program on 2026-12-25: a time is sent with the practice's offset, not the computer's, in every area ([API-CLOCK](API-CLOCK.md)); the names in the log of Database Maintenance's check for hidden providers on appointment views are the
service's own, and the program no longer looks for numbers in it.

Closed by the API's round three (service `842ec40dd`), read in its code and used by the program already (`AppointmentsRoundThreeTests`):

- 12: an appointment that was there and whose start is taken by another keeps its place and its length, and the answer says why (`Kept`, `StartTaken`).
- 13: a recall's appointment, and one of the Unscheduled List, go where the schedule was double clicked, whatever is there (`FitPlace`), and are then made shorter or sent back; no frequency is asked.
- 15: an automation asks nothing when it is set to do just this at a new appointment and the user changed the appointment last ([what that covers](#automations)).
- 16: a resize asks Resize Appointment alone, of a completed appointment too, and its line is under Edit Appointment.
- 21: the pinboard's Change Provider asks for the Appointments module only and writes no line. It refuses a complete appointment, which the program never puts there (one completed on another computer while it lies there is row 2).
- 23: a deleted patient who gets an appointment is archived with a line, as [bug 17 of patients](../specs/api-patients.md#9-bugs-found) wants it; that is row 5 of [the patients' table](MA-ROUTE-PAT.md#parity).
- 26: the save that stores a new draft asks for no procedure, neither `ApptsRequireProc`'s nor the type's; every later one does.
- 30: `deleteBlockout` takes a Web Sched ASAP blockout, with Blockout Delete and the program's words.
- 32: a planned appointment of which procedures are elsewhere is entered by its window's save, and `cancelNewAppointment` takes it back.

Closed by the API's round two (`db3b082`) and used since (`AppointmentsRoundTwoTests`):

- 17 and 18: the broken procedure's account note goes with the break (`BillingNote`), and a delete that breaks first names the procedure (`ProcNumsCompleted`), so Materials used is told.
- 19: any status that stands on the schedule is fitted into its place, and the API says why (`PlacementReason`). Edit Appointment opened from the Chart or the patient's appointments asks for the shortening alone (`FitFrom` `Chart`), which needs no Resize Appointment.
- 20: the pinboard's Clear has a source of its own (`PinboardClear`): patient notes too, and no line, as in the program. `Pinboard` is what is left when the program closes.
- 22: procedures added in the window name the appointment's day (`AptDate`): the first visit is on it, or on none for a planned one of an appointment type.
- 24: the Pin button is `IsPinned`: checked as at OK, and entered when the appointment is put on the schedule. An appointment that was there is sent as such (`IsNew` false).
- 25: a copied view is stored by its window's OK, with its line; Cancel stores nothing. The rows of the removed mobile app are not copied; nothing reads them.
- 30, in part: a provider hidden is taken off the schedule, and an employee deleted, through the API. A plan that is gone is taken off appointments by insurance setup's own repair, once that area is on.
- Lab cases picked for an appointment that is not stored yet go with the save that stores it (`LabCaseNums`): they are picked first. For one that is stored, Lab attaches at once, as before.
- An operatory's Web Sched appointment types go with the list (`WebSchedDefNums`).

29 is struck: bugs 31 and 32 are fixed in the program too, as is 33 (HL7). Update Provs on Future Appts names the appointments it skipped by patient, date and time, with the area on and off.

The bugs of the design's [section 9](../specs/api-appointments.md#9-bugs-found) that are fixed in the program too are no difference, nor are the owner's answers the program has already (planned appointments' deletes, double booking over the
provider's day, arrival from the Confirmation List, [RULES-A](RULES-A.md)). Not differences either: procedures added in a new appointment's window stay after Cancel, as before; a lab case is stored by its Save.

### Automations

The program asks no permission for what an automation does to an appointment. Two actions change one, `SetApptASAP` and `SetApptType`, and they can be set up only with the triggers `ApptCreate` and `ApptNewPatCreate`. Those run in three places: Make Appointment
(`FormApptsOther.MakeAppointment`), and a double click for a patient just added, without and with the API (`ControlAppt`, `ControlAppt.Routed`). Every other trigger passes no appointment, so that the action only says "Invalid appointment for automation".

- A new appointment, in all of them: covered, also when it is set complete in its window.
- Make Appointment with one of the Unscheduled List, made on an earlier day or by somebody else: the appointment type is covered, since the user changed the appointment last and today, also when it was set complete in its window (service `842ec40dd`).
  The ASAP mark asks Edit Appointment, which the user has, since the window could not be saved without it.

What the other actions do is not the appointments': Change Pat Status goes through `setPatientStatus` with the reason `Automation` ([MA-ROUTE-PAT](MA-ROUTE-PAT.md)), the restriction of scheduling asks its permission in the program too, and the rest open a window or show a message.

## Tests

New: `AppointmentsSaveTests` (29) and `AppointmentsSetupTests` (17) in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types: the request, what the program's objects hold afterwards, a question, a refusal, a change
made elsewhere, a lost answer, and that with the area off the direct code runs and the API is never called. The windows themselves were built and their source rules checked; none was driven against the stand-in. An automation's appointment type and Edit
Appointment's group note on arrival have no test of their own.

Gate of 2026-12-23, a full build with analyzers and 47 suites: 10,008 tests, 9,819 passed, 188 skipped (galleries, devices), 1 failed: `M2APPTTests`, `Drag_RefusedOrCancelled_LeavesTheProceduresAlone`, which reads the module's source and found the
routed part's `return` first; it now looks after that part, and the suite passes (94 of 94). Among them: `OpenPmsApiTests` 1,926 passed, 24 skipped of 1,950; `UnitTests` 1,722, 3 skipped of 1,725; `UiRefreshTests` 476, 119 skipped of 595;
`ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `FormatParityTests` 21; `BAUDITTests` 86; `MiddleTierMockTests` 152. Not run: `WindowChecksTests`, and `-Mode Full`.

The parity round (2026-12-23): `ParityAppointmentsTests` and `ParityProceduresTests` (17) against the stand-in; on a database `AnAppointmentWhoseStartIsTaken_KeepsItsLength` and `EditProcedure_DoNotBillToIns_ThenCancel_IsAsItWas`, the second in the
window itself. The routed windows' own steps (the draft before Edit Appointment, the four buttons of a new procedure) are checked in the source (`BugsWiringTests`); none was driven against the stand-in or the real service. Gate: a full build with analyzers
and 26 suites, 4,924 tests, 4,777 passed, 147 skipped (galleries, devices), none failed: `OpenPmsApiTests` 2,096, 24 skipped of 2,120; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `M2APPTTests` 97; `BPROCTests` 122.

Round two (2026-12-23): `AppointmentsRoundTwoTests` (10) and one more in `AppointmentsSetupTests` against the stand-in; on a database, in `M2ApptDbTests`, the order of planned appointments, what a deleted appointment leaves, and HL7 messages without a time or a length. The
windows' own steps are checked in the source (`BugsWiringTests`); none was driven against the stand-in or the real service. Gate: a full build with analyzers and 26 suites, 7,769 tests, 7,617 passed, 151 skipped (galleries, devices), 1 failed:
`ProjectFileTests`, whose list of direct writers names 24 SQL writes of `appointment` where 22 are left (`DirectWriters.tsv`). Among them: `OpenPmsApiTests` 2,108, 24 skipped of 2,132; `M2APPTTests` 101; `UnitTests` 1,722, 3 skipped of 1,725;
`BDBMTests` 30; `MaintenanceTests` 127.

Round three (2026-12-23, `a71cb52`): `AppointmentsRoundThreeTests` (4) on the stand-in, the windows' steps in the source (`BugsWiringTests`); its gate is in [MA-ROUTE-PROC](MA-ROUTE-PROC.md#tests-run).

What the readings before the trial found (2026-12-25): the tests and the gate are in [MA-ROUTE-CHART](MA-ROUTE-CHART.md#tests).
