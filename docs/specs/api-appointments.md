# M-D: appointments and schedule through the OpenPMS API (inventory and design)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0. Inventory and design from the code (2026-12-23). The program side of the API's first round is built ([MA-ROUTE-APPT](../port-notes/MA-ROUTE-APPT.md)): 7.1 says how, and is right where the sections before it differ. Each bug of section 9 is fixed once (owner, 2026-12-22: "avoid fixing bugs twice, but they do need to be fixed in the end"): in the program ([port note BUGS-APPTS](../port-notes/BUGS-APPTS.md)) or in the API, as its entry says. The API builds the fixed behaviour of all of them. The questions of section 10 are answered (owner, 2026-12-22): as recommended. Line numbers are those of the reading, before the fixes.

Read on 2026-12-22 from the program's source on `main`, the specification `fdd89c4` and the service `f506c03`. Track of
[api-migration.md](api-migration.md). Everything below was read in the code; what was not is marked "not verified".

Short names used for paths: **Appts** = `OpenPmsDentalBusiness/Data Interface/Appointments.cs`, **Procs** = `.../Procedures.cs`, **Scheds** = `.../Schedules.cs`,
**Ops** = `.../Operatories.cs`, **DBM** = `.../DatabaseMaintenances.cs` (all in that folder), **ApptL** = `OpenPmsDental/Logic/AppointmentL.cs`,
**CAppt** = `OpenPmsDental/Main Modules/ControlAppt.cs`, **Panel** = `OpenPmsDental/UI/Appt/ControlApptPanel.cs`, **Pin** = `OpenPmsDental/UI/Appt/PinBoard.cs`,
**Edit** = `OpenPmsDental/Forms/FormApptEdit.cs`, **Other** = `OpenPmsDental/Forms/FormApptsOther.cs`, **Chart** = `OpenPmsDental/Main Modules/ControlChart.cs`.
Windows without a folder are in `OpenPmsDental/Forms` (`Form...`) or `WpfControlsOD/Frms` (`Frm...`). "S" after a line means shared with M-B.

## 1. Summary

- 19 tables: 16 kept, 1 kept but not reachable today (`glidewellmsg`), 2 dead (`plannedappt`, `asapcomm`). 63 live writing methods in the area's own classes and 24 outside them (15 are
  Database Maintenance checks), behind 68 saves.
- 97 operations are specified for these tables; the service serves 15 (11 reads; 4 appointment writes: update, confirm, arrive, note). 39 operations are missing from the specification.
- Hard: (1) Edit Appointment's OK, which writes the appointment, its procedures, other appointments, and **syncs again when it closes**; (2) moving, breaking and dropping
  from the pinboard, which ask up to nine questions in the middle of their writes; (3) Set Complete, shared with procedures, estimates, recalls, inventory and group notes.
- The program checked before it wrote only in part; the refusals that came after a write are fixed (section 9). The API makes every check and every question first.
- Build order: labs, rules, types, views, operatories (generic, no ties); schedules and blockouts (own rules, no ties); the small appointment writes (confirm, priority, resize,
  fields, order); then move, unschedule, delete, planned; then break, complete and Edit Appointment's save together with M-B.
- The service's existing appointment writes were made for online booking and differ from the program in 14 points (section 5.4). They must not be routed to as they are.

## 2. Tables

| Table | State | Why |
|---|---|---|
| `appointment` | kept | the area's centre |
| `histappointment` | kept | written by every appointment write; never by hand. `HistAppointments.Delete` has no caller |
| `apptfield` | kept | custom field values of one appointment |
| `appointmenttype` | kept | Setup list, saved whole |
| `appointmentrule` | kept | double booking rules |
| `apptview`, `apptviewitem` | kept | one view and its items are one record |
| `userodapptview` | kept | the view a user last used, per clinic. Its `Delete` is inside a comment (UserodApptViews.cs:157): not a writer |
| `operatory` | kept | Setup list, saved whole; hidden, never deleted |
| `schedule`, `scheduleop` | kept | provider and employee hours, practice notes, holidays, blockouts; a block and its operatories are one record |
| `labcase`, `labcaseproduct` | kept | a lab case and its products are one record |
| `laboratory`, `labturnaround` | kept | a laboratory and its turnaround times are one record |
| `glidewellacct` | kept | a dental lab vendor's accounts, **with an API key**. The specification leaves it out as credentials (`_excluded-1.yaml`) |
| `glidewellmsg` | kept, not reachable today | written only after a call to the vendor succeeded; `GlidewellClients.Current` is `GlidewellClientBlocked` (GlidewellClient.cs:125), which never succeeds |
| `plannedappt` | **dead** | its writers (`PlannedAppts.Insert`, `Update`) have no caller; the one use, Chart:9510, is inside a comment. A planned appointment is an `appointment` row (status 6) ordered by `ItemOrderPlanned` |
| `asapcomm` | **dead** | no class writes it: Open Dental's hosted Web Sched ASAP was removed. Only Merge Patients moves its `PatNum` (the API's already) |
| `apptfielddef` | M-A | the definition list. Its rename also updates `apptfield.FieldName`: a tie (section 8) |

The specification's `/plannedappts` and `/asapcomms` need no implementation for this area; `listPlannedAppts` should not be built.

Not in the regex count, found while reading: `Providers.Merge` rewrites `appointment.ProvNum`, `appointment.ProvHyg`, `apptviewitem.ProvNum`, `labcase.ProvNum`,
`operatory.ProvDentist`, `operatory.ProvHygienist` and `schedule.ProvNum` from a list of column names (Providers.cs:948 to 991; M-K). `Appointments.Sync` deletes through
`Appointments.Delete` (Crud/AppointmentCrud.cs:715). DBM's `OperatoryInvalidReference` inserts operatories with a given key (6386). `HL7/MessageParser.cs` and
`HL7old/EcwSIU.cs` write appointments from another program (service `OpenPmsDentalHL7`, a second process).

## 3. Writers

### 3.1 Rules that hold for every appointment write

**Permissions.** None of the appointment, schedule or blockout permissions takes a date or a lock (`GroupPermissions.PermTakesDates`, GroupPermissions.cs:877). Only
`ProcComplCreate` does, when an appointment is set complete. Every permission check of this area is in the windows, none in the business methods.

**History.** One `histappointment` row per change, a copy of the appointment **as it is after the write** (before it, for Deleted), with `HistUserNum`, `HistApptAction` (0 Created,
1 Changed, 2 Missed, 3 Cancelled, 4 Deleted) and `ApptSource` = the user's `EServiceType`, which is `None` (0) for staff
(HistAppointments.cs:117). No row when nobody is signed in. `Crud.Sync` writes no history for its inserts and updates, only for its deletes.

**Signals** (`Signalods.SetInvalidAppt(new, old)`, Signalods.cs:230). `IType` Appointment (68), `DateViewing` the appointment's time, one row each for: the new provider, new
hygienist (if any), new operatory (if any), the patient; and for the old place, the old provider, hygienist and operatory when they or the **day** changed, and the patient when the day
changed. Nothing for an appointment outside today to today + `ApptAutoRefreshRange` days (-1: always). For a delete the old appointment is passed as the new. The service has this
already (`signals::set_invalid_appt`) and it matches.

**Who listens.** The main window every `ProcessSigsIntervalInSecs`, the Appointments module once a minute (`TickRefresh`, CAppt:3508: only Appointment and Schedules signals), the
waiting room, and the pinboard. A row keyed by patient refreshes **every** open Appointments module, whatever day it shows (`IsApptRefreshNeeded`), so those rows matter most. Within one program, `ODEvent AppointmentEdited` refreshes the Dashboard's appointment grid; that is local and stays the program's.

**Callback alert.** `AlertItems.DeleteFor(CallbackRequested, AptNum)`: after `SetAptStatus` to anything but Scheduled, `SetAptStatusComplete`, a delete, `SetConfirmed` to anything
but `ApptEConfirmStatusDeclined`; after `Update` when the confirmation left that status, or the appointment is not Scheduled.

**HL7 and the health exchange queue.** Where a write below says "SIU Sxx": when an HL7 definition is enabled and it defines an outbound SIU, one `hl7msg` row (`HL7Status` OutPending,
`AptNum`, `PatNum`, the message text). "HIE": one `hiequeue` row for the patient when `HieClinics.IsEnabled()`. Both are written after the appointment.

**Audit texts** (Appts:5800 to 6062). A base text, then `\r\n` and the summary when it is not empty, cut to 4,000 characters ending in `…`. The lines, in this order, each
`Label: old → new`, only for what changed:
- `GetChangeSummary`: Provider, Hygienist, Assistant, Operatory, Date/Time, Length (`n min`), Status, Confirmed, Priority, Hygiene (`on`/`off`), New Patient, Mirror, Appointment Type,
  Clinic, then `Procedures added: D0120, ...`, `Procedures removed: ...` (code lists compared one for one, duplicates kept), then `Note changed` (never the text).
- `GetMoveSummary`: Date/Time, Operatory, Provider, Hygienist. `GetCreateSummary`: `Operatory: OP1`, `Provider: ...`, `Hygienist: ...`, `Length: 60 min`, `Mirror: on`, empty ones left out.
- `GetUnscheduleSummary`: `Status: Scheduled → Unscheduled List`, then `Previous slot: <date time>, <operatory>`.
- A key of 0 reads `none`; a key whose name is not found reads `#<key>`; a date before 1880 reads `none`; otherwise short date, a space, short time. Statuses read
  `Unscheduled List`, `Patient Note`, `Patient Note Completed`, else the enum name. Provider names are abbreviations (hidden ones too), the assistant `GetNameFL`.
- `AptDateTime.ToString()` in base texts is the workstation's culture (`12/22/2026 9:00:00 AM`): the API writes the practice's, en-US.
- Each entry carries `FKey` = `AptNum` and `DateTPrevious` = the appointment's `DateTStamp` before the write. Its `LogSource` is None from the program; the API's is 23.

**Procedures that follow the appointment (S)**: `Procedures.ChangeProcInAppointment` (Procs:2864), for each attached procedure the user may edit (`IsProcComplEditAuthorized`): not
complete, `ProvNum` = the code's default provider, else the hygienist for a hygiene code when the appointment has one, else the provider; `ClinicNum` = the appointment's; treatment
planned with a real `AptDateTime` and (the appointment not Planned, or the procedure only on this planned one), `ProcDate` = `AptDateTime`. `Procedures.SetProvidersInAppointment`
(Procs:1913) does it for a list, moves a banding procedure's orthodontic case dates, re-prices when asked, saves with `Procedures.Sync` and updates secondary claims (claims area).
Whether fees change is `Procedures.ShouldFeesChange` by `ProcFeeUpdatePrompt`: 0 no; 1 yes; 2 ask when the patient portion would differ ("The procedure's newly selected provider will
change the fee.  Would you like to update the procedure's fee to the newly selected provider's fee?"); 3 ask when the fee would differ ("Would you like to update procedure fee
amounts to the newly selected provider's fees?").

**Per visit procedures (S)**: `TryAddPerVisitProcCodesToAppt` (Appts:4101) when an appointment **becomes** Scheduled or Complete, the primary dental plan has `PerVisitPatAmount` or
`PerVisitInsAmount`, and `PerVisitPatAmountProcCode` or `PerVisitInsAmountProcCode` is set: adds each code once (not when the appointment has it), fee = the plan's amount, treatment
planned, attached; estimates; log `ProcEdit` "<code> treatment planned via per visit automation."; when Complete, then `SetCompleteInAppt`; then the description.

**The description**: `SetProcDescript` (Appts:2322) computes `ProcDescript` and `ProcsColored` from the attached procedures (`GetProcDescriptOne`, `ProcApptColors`).

### 3.2 `appointment`: the writing methods

| Method (Appts line) | Writes | With it |
|---|---|---|
| `Insert` 3210, `InsertIncludeAptNum` 3224 | one row; `SecUserNumEntry` the user; `Confirmed` 0 becomes the first unhidden ApptConfirmed definition; `ProvNum` 0 the first unhidden provider | history Created; signal (twice from `Insert`: once is enough) |
| `Update(new, old)` 3369 | the changed columns | signal new and old; when it became UnschedList, `Op`=0 through `SetAptStatus` (a second history row); history Changed when a column changed; callback alert |
| `SetAptStatus` 3257 | `AptStatus`, and `Op`=0 for UnschedList | callback alert, signal (new only), history Changed unless suppressed |
| `SetAptStatusComplete` 3284 | `AptStatus` Complete, `InsPlan1`, `InsPlan2` | the same |
| `SetPriority` 3302, `SetPattern` 3357 | one column | signal, history Changed |
| `SetConfirmed` 3325 | `Confirmed`; also now into `DateTimeArrived`, else `DateTimeSeated`, else `DateTimeDismissed` when the status is that trigger's (`AppointmentTimeArrivedTrigger`, ...Seated..., ...Dismissed...), when the status changes, or that time is not filled in for the appointment's day; the status it already has, with its time, writes nothing (4.8) | group note on arrival (3.5), callback alert, signal, history |
| `SetAptTimeLocked` 3314 | `TimeLocked`=1 on **every** row of the table | one signal Appointment, no key. No history, no log |
| `UpdateInsPlansForPat` 3396 | `InsPlan1` and `InsPlan2` (the patient's primary and secondary dental plans now) on every appointment of the patient not Complete, Broken, PtNote or PtNoteCompleted | one plain Appointment signal, only when one of them is in the refresh range. No history |
| `UpdateProcDescriptForAppts` 3456, `UpdateProcDescriptionForAppt` 3435 | `ProcDescript`, `ProcsColored` | through `Update` |
| `UpdateFutureApptColorForApptType` 3475 | `ColorOverride` of every appointment of the type from today on | through `Update`, one by one |
| `Delete(AptNum, hasSignal)` 3730 | see 3.4 | |
| `Delete(list)` 3801 | see 3.4 | one plain Appointment signal |
| `Sync(new, old)` 3879 | inserts, updates (changed columns), deletes | one `SetInvalidAppt` per appointment of both lists; a plain signal for an operatory merge (that argument is never sent: Ops:363) |

Dead, no caller outside tests: `UpsertApptFromWeb`, `ValidateApptForWeb`, `TryMoveApptWebHelper`, `IsSlotAvailable` (hosted Mobile Web), so `TryMoveAppointment` always runs with
`doValidation` false. `CopyApptStructure` (CAppt:3765) has no menu item. Do not port them.

### 3.3 What calls them

| From | Method | Permission (window) | Log | Section |
|---|---|---|---|---|
| Edit Appointment: OK, Pin, Finish & Send, and any button of a new one that needs a key | `ApptSaveHelper`, `Sync`, ... | see 4.1 | see 4.1 | 4.1 |
| Edit Appointment: Delete | `Sync` (delete) | see 4.6 | see 4.6 | 4.6 |
| Schedule: drag an appointment | `MoveValidatedAppointment` | `AppointmentMove`; a complete one also `AppointmentCompleteEdit` | 4.3 | 4.3 |
| Schedule: drag the bottom edge | `SetPattern` | `AppointmentResize` | `AppointmentEdit` "Appointment resized from the appointment module." + change summary | 4.9 |
| Pinboard: drop on the schedule | `Update` or `SchedulePlannedApt` | planned: `AppointmentCreate`; else none (checked when pinned) | 4.4 | 4.4 |
| Pinboard: right-click, change provider (Pin:279) | `Update` | none | none | 4.9 |
| Pinboard: Clear (CAppt:1377), and the program closing (Pin:35) | `Delete` of appointments still new (UnschedList, no date) | none | closing only: `AppointmentEdit` "Deleted from pinboard while closing Open PMS - Dental: <ProcDescript>" (no `FKey`) | 4.6 |
| Module, right-click: Break, Set Complete, Delete, Unschedule, ASAP | | | | 4.5 to 4.9 |
| Module: the confirmation list (CAppt:1235), Send Confirmation Text (2211) | `SetConfirmed` | `ApptConfirmStatusEdit` (the list is disabled without it); texting: `TextMessageSend` | 4.8 | 4.8 |
| Appointment too long after a save (CAppt:128, 166, 317, 4524) | `Update` (`Pattern`) | none | none | 4.2 |
| Appointment type not allowed on its blockout (CAppt:123, 161, 293, 4517) or its start covered (249, 300, 4509) | `Update` to UnschedList, kept on the pinboard | none | none | 4.2 |
| Double click on the schedule: new patient (CAppt:224), Other Appointments' New, Note, Recall, Recall Family (Other:202 to 520) | `CreateNewAppointment`, `Insert`, `FillAppointmentForRecall`, `Update` | `AppointmentCreate` | 4.2 | 4.2 |
| Chart, Treatment Plan: new planned appointment | `ApptL.CreatePlannedAppt` (ApptL:419) | `AppointmentCreate` | Edit's | 4.2 |
| Chart: planned Delete, Done, Up, Down (Chart:2785, 2924, 2899, 2799) | `Delete`, `Update` (`ItemOrderPlanned`) | **none** | **none** | 4.7 |
| Chart, Progress Notes: Set Complete on an appointment (Chart:1273) | `SetAptStatusComplete` | 4.10 | 4.10 | 4.10 |
| Confirmation List: status, e-mails, texts (FormConfirmList:330, 879, 1044) | `SetConfirmed` | status: `ApptConfirmStatusEdit` | 4.8 | 4.8 |
| ASAP List: Remove (FormASAP:268) | `SetPriority` Normal | `AppointmentEdit` | `AppointmentEdit` "Appointment priority set from ASAP to normal from ASAP list." | 4.9 |
| Unscheduled List: Delete (FormUnsched:181) | `Delete(list)` | `AppointmentEdit` | after it, per row, `AppointmentEdit` "Appointment deleted from the Unscheduled list." | 4.6 |
| Operatories: Combine; Update Provs on Future Appts | `Sync`; `MoveValidatedAppointment` | `Setup`; `Setup` and `AppointmentEdit` | 4.14 | 4.14 |
| Appointment Type Edit | `UpdateFutureApptColorForApptType` | `Setup` (menu) | none | 4.13 |
| Preferences, Appointments, General: "Time locked" ticked and answered Yes (UserControlApptGeneral.cs:37) | `SetAptTimeLocked` | the Preferences window's | none | 4.9 |
| Automations (Automations.cs:240 to 270): SetApptASAP, SetApptType | `Update` | none | none | 4.9 |
| Procedures saved or deleted (Procs:1554, 2242, 2248) **S** | descriptions | M-B's | none | 5 |
| Insurance Plan, Family module, plan or subscriber deleted (FormInsPlan:3586, 3607; ControlFamily:1950; InsPlans.cs:1532) | `UpdateInsPlansForPat`; `Sync` clearing a plan | M-F's | none | 8 |
| Edit Patient to Deceased (FormPatientEdit:2561), automation ChangePatStatus (Automations.cs:352) | `Delete` of each future scheduled appointment | M-C's | **none** | 8 |
| Reading the chart (ChartModules.cs:1477, 1878) | `ItemOrderPlanned` renumbered 1, 2, 3... **while reading** | none | none | 7 |
| Database Maintenance (3.12), Employee deleted (Employees.cs:205: `Assistant`=0), HL7 service | | | | 8 |

### 3.4 Deleting an appointment (`Appointments.Delete`, Appts:3730)

In this order; nothing when the row is gone:
1. `IsNewPatient`: `Procedures.SetDateFirstVisit(situation 3)`: the patient's `DateFirstVisit` becomes blank unless they have a complete procedure other than D9986 or D9987.
2. Procedures with status TP on it (planned or not) whose `ProcDate` is before 1880: `ProcDate` = today.
3. Procedures detached: `PlannedAptNum`=0 for a planned appointment, else `AptNum`=0. The same for its lab cases. **Procedures and lab cases are never deleted.**
4. Planned: `NextAptNum`=0 on appointments that named it.
5. Its `apptfield` rows deleted.
6. History Deleted (the row as it was). Callback alert deleted. `securitylog.FKey`=0 on entries of permissions 96, 25, 27, 26, 237, 238 that named it.
7. The row deleted; signal.

There is no in-use check. The caller writes the log **before** the delete, except the Unscheduled List, which writes it after (so its entries keep an `FKey` of a gone row).

### 3.5 Arrival and its group note (docs/specs/autonote-on-arrival.md; shared with M-B)

`ArrivalGroupNotes.MakeForArrived(AptNum, UserNum)` (ArrivalGroupNotes.cs:77) runs after the appointment is written, at two kinds of place:
- `SetConfirmed` with the arrival trigger's status, from the schedule and from the Confirmation List (its status box, e-mails and texts): always (also when it already had it);
- `MakeIfArrived` at the end of `ApptSaveHelper`: when `DateTimeArrived` has a time of day now and had none before (or there was no appointment before).

The rule, in order; each "stop" writes nothing: the appointment is not Scheduled or Complete, stop; no row in `autonoteproccode`, stop; its procedures (not deleted), none, stop; sort
them (`ProcedureLogic.SortProcedures`); for each code in order, every auto note whose list takes it, by name (case ignored) then key, once each; none, stop; any of the procedures already
in a `procgroupitem`, stop (once per visit). Text = the auto notes' `MainText`, trailing line breaks removed, blank ones dropped, joined with `\r\n`. The note: the patient's unsigned,
unlocked group note (`~GRP~`, status EC) of the appointment's date and clinic (`GroupNoteDefaultNotes.PickGroupNote`): a new `procnote` with the old text and the new appended; else a
new group note (`NewGroupNote`: the date, clinic, the appointment's provider, else `GroupNotes.GetDefaultProvNum`) with its own default note first. Then one `procgroupitem` per
procedure whose `GetAttachBlockReason` is null. No log, no signal, no question.

**In the API it is one rule called by every operation that can set arrival**: `confirmAppointment(s)`, `arriveAppointment`, `saveAppointmentEdit`, and the front desk's check-in (which
calls `core::appointments::arrive`). Until M-B serves procedures and notes, the API writes these three tables itself, as section 8 says. Idempotent by "once per visit".

### 3.6 Conflict checks, with their words

**Double booking** (`Appointments.IsDoubleBookingBlocked`, `GetDoubleBookedCodes`): on a drag and on a drop from the pinboard only, once, after the new provider question and the term dates; Edit Appointment
never checks it. Nothing when `appointmentrule` is empty. The provider tested is the hygienist when `IsHygiene`, else the provider, **as the appointment gets them there** (with `IsHygiene` and the pattern it
gets too); without that provider (0), nothing. The others: **all** the appointments of that provider, that day, in any operatory or clinic, read from the database; not Broken, UnschedList or Planned, not
this one (another appointment's provider by the same rule; patient notes count, as they did). Since 2026-12-22 ([inventory-answers.md](inventory-answers.md), A4). Both patterns are read in steps of `AppointmentTimeIncrement`, and only their `X` (provider time) counts. When an `X` coincides, the codes are
those of every appointment that overlaps, then this one's. Refused when an enabled rule's `CodeStart` to `CodeEnd` (`String.Compare`, both ends in) takes one of them: "Not allowed to double book: " + the
`RuleDesc` of the first code's first such rule.

| Check | Where | Rule | Words |
|---|---|---|---|
| Overlap in the operatory | `TryAdjustAppointment_HasOverlap` (Appts:4054); skipped when `ApptsAllowOverlap` | every appointment of the operatory that day, but this one and UnschedList (**Broken, complete and patient notes count**); start or end inside, or covering | drag and drop: "Appointment overlaps existing appointment or blockout." Another operatory is never found: refuse (section 9, 8) |
| Blockouts | `GetBlockoutsOverlappingNoSchedule` (Appts:4296); **also when overlaps are allowed** | a blockout of the operatory and day that overlaps and whose type has `NS` in `ItemValue`; or, when the appointment type lists `BlockoutTypes`, any overlapping blockout of another type | with overlaps allowed: "Appointment cannot be scheduled on a blockout marked as 'Block appointment scheduling'." or "Appointment type cannot be scheduled on this blockout."; else the overlap's words |
| New appointment by double click | `Panel`:882 | a 5 minute appointment there would sit on an `NS` blockout | "Appointment cannot be created on a blockout marked as 'Block appointment scheduling'" |
| Start on a blockout after a save | `CanScheduleAppointmentTypeOnBlockoutType` (CAppt:3940) | the start is inside such a blockout | "Appointment type cannot be scheduled on this blockout.  Moving appointment to pinboard." and it becomes UnschedList |
| Start covered after a save | `HasValidStartTime` (CAppt:3929), overlaps not allowed | the start is inside another appointment | "Appointment start time would overlap another appointment.  Moving appointment to pinboard." |
| Too long after a save | `TryAdjustAppointmentPattern` (CAppt:4809) | shortens from the end, 5 minutes at a time, to one step at least, until nothing overlaps | "Appointment is too long and would overlap another appointment or blockout.  Automatically shortened to fit." |
| Two days | Edit:2773, Panel:1331, CAppt:1494 | start and end on different days (compares `Day`) | "You cannot have an appointment that starts and ends on different days." |
| Term dates | `Providers.CheckApptProvidersTermDates` (Providers.cs:117) | provider or hygienist whose `DateTerm` is before `AptDateTime` | "The provider selected for this appointment has a Term Date prior to the selected day and time. Please select another provider." ("hygienist"; "The provider and hygienist ... have Term Dates prior ... another provider and hygienist"; completing: ends " to set the appointment complete.") |
| Specialty | `HasSpecialtyConflict` (Appts:4890), clinics on, `ApptSchedEnforceSpecialty` | the patient's specialty is not among the clinic's | Warn (a question): "The patient's specialty is not found in the operatory's/clinic's listed specialties.\r\nSchedule appointment anyway?"; Block: "Not allowed to schedule appointment. The patient's specialty is not found in the operatory's/clinic's listed specialties." |
| Patient restriction | `PatRestrictionL.IsRestricted(ApptSchedule)` | | the restriction's own message (M-C's list) |
| Insurance frequency | `Procedures.CheckFrequency` when `InsChecksFrequency`; `DiscountPlans.CheckDiscountFrequency...` for a patient on a discount plan (always) | attached procedures against the date | "Scheduling this appointment for this date will cause frequency conflicts for the following procedures:\r\n...\r\nDo you want to continue?" (discount plan, and Edit Appointment: "This appointment will cause frequency conflicts for the following procedures...") |
| Merged patient, Archived or Deceased | new appointments | | "Appointments cannot be scheduled for archived patients." ("deceased"); the merge question stays the program's |
| Changed elsewhere | `ApptEditCheck` (ApptEditCheck.cs:53), Edit Appointment's OK | time, operatory or status is not what the window last knew | "This appointment was moved, or its status changed, on the schedule or on another computer after this window opened, so it was not saved." |

### 3.7 Schedules and their operatories

A block is `schedule` + its `scheduleop` rows. Writers (Scheds): `Insert` (one, 689; many, 701), `Update(schedule)` 640 (links always rewritten), `Update(new, old)` 659 (links rewritten only
when they differ), `Delete` 784, `DeleteMany` 799, `Clear` 1910 (= `DeleteMany` of `GetSchedulesToDelete`), `SetForDay`/`Sync` 1796 to 1905, the three `ClearBlockoutsFor...` 1042 to 1123,
`ClearBlockouts` over a range 1954, `CopyBlockouts` 166, `ClearDuplicates` 2042 (maintenance).

**Validation** (`Validate`, 739, when asked): `StopTime` over 24:00, or `StartTime` after `StopTime`: "Stop time must be later than start time."; Open and shorter than 5 minutes: "Stop time
cannot be the same as the start time." `SetForDay` checks only start after stop.

**Signals.** `SetInvalidSched(schedules)` (Signalods.cs:370): `IType` Schedules, **only for blocks dated today**, one row per operatory and one per provider; over 1,000 rows, one row without a
date instead. A block with no operatory and no provider (a practice note, an employee) signals nothing. `SetInvalidSched(date)`: one row for the day, any day (day edit, clear for the
day). `SetInvalidSchedForOps`: one row per operatory, any day (clear by operatory, clinic, range).

**Overlap of blockouts** (`Overlaps`, 762): another blockout of the same day that shares an operatory and overlaps in time (touching is not overlapping).

**Blockout permissions** (`BlockoutPerms`): a type whose `ItemValue` has `NS` or `DC` needs `BlockoutsFlagged` for everything. Otherwise create, paste and copy: `BlockoutAdd`; edit, move and
resize: `Blockouts`; delete, cut and clear: `BlockoutDelete`. An edit needs the permission of the old and of the new type. Replacing needs the delete permission of each one replaced.
A bulk action needs one of the two kinds and leaves the other kind in place.

**Blockout log** (`BlockoutLogHelper`, 282), under the permission used, `PatNum` 0: "Blockout of type <type> <verb> operatory|operatories <names, comma space> on <date> for <start> - <stop>",
verb: `created for`, `edited to`, `cut from`, `deleted from`, `pasted to`, `copied from`. A clear: "Blockouts cleared on <date> " + "for operatory <name>" or "for clinic <name>"
(clinic 0: "Headquarters"), one entry per kind the user could clear. Moved or resized: "Blockout of type T moved|resized from <yyyy-MM-dd HH:mm-HH:mm, operatory OP>, to <...>".

**Hours log** (`Schedules`): "Schedule Added for A, B on <date>" (providers' formal names; employees' first names, a second entry), "Schedule Removed for ... on <date>", "<range> was
copied.", "Pasted schedule from <range> to <date>", "Repeated schedule n time(s) from <range> to <date>", and an entry with **empty text** when the Schedule window closes after a change
(FormSchedule:1042) or the day was opened from the module (CAppt:1899).

### 3.8 Operatories, types, rules, views

| Table: writer | What | Permission | Log | Signal | Rules |
|---|---|---|---|---|---|
| `operatory`: `Operatories.Sync` (Ops:255) from Setup > Operatories closing (FormOperatories:334, always), its Combine, and the Setup Wizard | whole list, `ItemOrder` = position | `Setup` | "Operatories" at the menu | Operatories | name: "Operatory name cannot be blank."; hide with a future appointment not UnschedList: "Operatory cannot be hidden if there are future appointments." After the rows, `deflink` rows (type Operatory) follow the lists of the old Web Sched categories, and links of operatories gone from the list are deleted. No delete in any window |
| `appointmenttype`: `Sync` (FormApptTypes:295) at closing, when changed | whole list, `ItemOrder` = position | `Setup` | "Appointment Types" at the menu; per type changed: `AppointmentTypeEdit` "Appointment Type "<name>" edited.\r\n" + the lines "BlockoutTypes changed from 'x' to 'y'", "CodeStr ...", "CodeStrRequired ..." | AppointmentTypes, Prefs | delete refused: "Not allowed to delete appointment types that are in use on an appointment." (`appointment.AppointmentTypeNum`), "Not allowed to delete appointment types that are in use by Web Sched New Pat Appt Types definitions." (`deflink` type AppointmentType). With it: preferences `AppointmentTypeShowPrompt`, `AppointmentTypeShowWarning`. No name check |
| `appointmentrule`: `Insert`, `Update`, `Delete` (FrmApptRuleEdit:51 to 78) | row | `Setup` | "Appointment Rules" at the menu | **Views** (that cache holds the rules) | "Description not allowed to be blank."; "Start and end codes must be valid procedure codes." |
| `apptview` + `apptviewitem`: FormApptViewEdit:640 to 773 | view + every item not mobile, deleted and inserted again; `IsMobile` items are left alone | `Setup` | "Appointment Views" at the menu | Views, at the list's closing | "At least one provider must be selected.", "At least one operatory must be selected.", "A description must be entered.", "Invalid Minimum Op width." (0 to 2000), "At least one row type must be displayed.", times. When the view changes clinic and was this computer's: `computerpref.ApptViewNum`=0 and the user's `userodapptview` of the old clinic = 0 |
| same: Copy (`ApptViewCopy.CopyView`) | later views of the clinic `ItemOrder`+1, the copy ("<name> (copy)", 255 at most) after its source, every item copied | `Setup` | at OK: `Setup` "Appointment view 'A' copied to 'B'" | Views | Cancel deletes the copy (the others keep their new order) |
| same: Delete (:624), Up, Down, renumbering when the list opens | view + all items (mobile too) | `Setup` | menu | Views | nothing clears `userodapptview` or `computerpref` that name it |
| `userodapptview`: `InsertOrUpdate` when a user picks a view (CAppt:4766) | one row per user and clinic | none (own row) | none | none | with `computerpref.ApptViewNum`, `ClinicNum` (M-K) |
| `apptfield`: `Upsert` (delete all of that name on the appointment, insert), `DeleteFieldForAppt` when blank | one value | Edit Appointment's | none | none | written at once from Edit Appointment, before its OK; "This Appointment Field Def no longer exists." |

### 3.9 Labs

| Table: writer | What | Permission, log, signal | Rules |
|---|---|---|---|
| `labcase`: `Insert` (Chart:7896, ControlTreat:1603, FormLabCaseSelect:97, Chart dictated lists:284) | a new row before its window opens: patient, `ProvNum` = the patient's provider, `DateTimeCreated` = server time | none, none, none | Cancel deletes it, unless a lab slip was made or it was sent |
| `labcase`: `Update` (FormLabCaseEdit:404) with `LabCaseProducts.Sync` | the row and, when the vendor group is shown, its products (delete missing, update by key, insert) | none, none, none | "Please select a lab first.", "Please select a provider first.", "Date Time Created is invalid." (Sent, Received, Checked, Due), "Lab fee amount is invalid."; Detach sets `AptNum` or `PlannedAptNum` 0 in the same save |
| `labcase`: `AttachToAppt`, `AttachToPlannedAppt` (Edit:706, 709; FormLabCaseSelect:119, 122) | one column for several cases | the window's | offered: cases with `AptNum` 0 (planned: both 0) |
| `labcase`: `Delete` (LabCases.cs:245) | products, then the row | none | "Cannot delete LabCase because lab slip is still attached." (a LabSlip `sheet`, not deleted, of the patient with parameter field `LabCaseNum`); "Cannot delete LabCase because it was sent to Glidewell." (`glidewellmsg`) |
| `laboratory` + `labturnaround` (FormLaboratoryEdit:131 to 156) | the row, then `SetForLab`: all turnarounds deleted and inserted | `Setup`, "Laboratories" at the menu, none | "Description cannot be blank."; delete: "Cannot delete Laboratory because cases exist for" + up to 30 **patient names** |
| `glidewellacct`: `SaveAccount`, `SetProvidersForAcct`, `Delete` | the row (key encrypted), `provider.GlidewellAcctNum` for exactly the ticked providers | `Setup`; a new key needs `ManageHighSecurityProgProperties`; logs `Setup` "Glidewell account N added." / "deleted.", `ManageHighSecurityProgProperties` "The API key of Glidewell account N was altered."; signal Providers | "Enter the account number.", "Another Glidewell account has this account number.", the two key messages; delete: "Lab cases were sent to Glidewell with this account, so it cannot be deleted." |

### 3.10 Appointments written by another program

`HL7/MessageParser.cs`: `ProcessSCH` inserts (with the given `AptNum`) or updates from an inbound SIU: patient, status (S15: Broken, note "Appointment set broken via HL7."), time, pattern,
provider; then per visit procedures. AIG, AIP, AIL, PV1, NTE and SRM (S04 breaks) update it. `HL7old/EcwSIU.cs` the same for the old bridge. No permission, no log; signals and history as
the methods. They run in the HL7 service, which has a user only when it sets one: history is skipped without one.

### 3.11 Writers inside other areas' classes

`Employees.Delete` (Employees.cs:205 to 219): `appointment.Assistant`=0, the employee's `scheduleop` then `schedule` rows. `Providers.RemoveProvsFromFutureSchedule` (Providers.cs:869): the
providers' blocks after now (hiding a provider, FormProvEdit:453; maintenance). `InsPlans.ChangeReferences` (InsPlans.cs:1365), `ResetAppointmentInsplanNum` (1532). `ApptFieldDefs.Update`
(ApptFieldDefs.cs:87). `Providers.Merge`. None signals.

### 3.12 Database Maintenance checks that write these tables (all `Setup`, all with `dbmlog` rows where the check writes them)

`AppointmentsEndingOnDifferentDay` (DBM:964), `AppointmentsNoPattern` (997), `AppointmentsNoDateOrProcs` (1111), `AppointmentPlannedDuplicateItemOrderPlanned` (1197),
`UnscheduledApptsWithInvalidOpNum` (10943), `LabCaseWithInvalidLaboratory` (6167), `LaboratoryWithInvalidSlip` (6208), `OperatoryInvalidReference` (6359), `ProviderHiddenOnAppointmentView`
(9548), `ScheduleOpsInvalidScheduleNum` (10020), `SchedulesBlockoutStopBeforeStart` (10046), `SchedulesDeleteHiddenProviders` (10072), `SchedulesDeleteShort` (10103),
`SchedulesDeleteProvClosed` (10137), `SchedulesDeleteDuplicateBlockouts` (DatabaseMaintenances.Schedules.cs:15). `InsPlanInvalidNum` (5126) sets `InsPlan1/2`: already the claims area's
(`runClaimsMaintenanceCheck`). `ProcedurelogAttachedToWrongApptDate` (8435) writes `procedurelog`: M-B. Tools > "Appt Procs" (FormDatabaseMaintenance:429) redoes the
descriptions of all appointments from six months ago on.

## 4. Saves

"Q" marks a question staff answer. In the API each is a 409 `question` before any write, answered in `Answers` by its code (the claims area's pattern, claims-move-program.md section 3).

### 4.1 Edit Appointment, OK (`butSave_Click` Edit:2754, `UpdateListAndDB` 2334, `FormApptEdit_FormClosing` 2816): **saveAppointmentEdit**

**Checks, in the program's order** (each refusal keeps the window open):
1. Moved elsewhere (3.6). 2. Status newly UnschedList: `AppointmentMove`. 3. "Please select a provider." 4. Two days. 5. The release's own values (SREL, API client).
6. The type's required procedures (`CheckRequiredProcsAttached`, AppointmentTypes.cs:210): "Appointment Type "<name>" must contain at least one of the following procedures:\r\n..." or
   "... requires the following procedures:\r\n...\r\n\r\nThe following procedures are missing from this appointment:\r\n...".
7. `ApptsRequireProc`, none selected, the appointment was not a patient note, and it is new, or had procedures when it opened, or stays Scheduled or Planned (`ApptEditRules.IsProcMissing`):
   "At least one procedure must be attached to the appointment."
8. Becoming or staying Complete with a procedure not complete: `ProcComplCreate` dated `AptDateTime`, per code and fee (lock dates).
9. Procedures taken from other appointments (`ProcsAttachedToOtherAptsHelper` Appts:5436). With `ApptsRequireProc`, an appointment left with none is deleted: Q `PROMPT_ListAptsToDelete` ("One
   or more procedures are attached to another appointment.\r\nAll selected procedures will be detached from the other appointment which will result in its deletion.\r\nContinue?") and
   `AppointmentDelete`. Otherwise Q "... attached to another planned appointment.\r\nAll selected procedures will be detached from the other planned appointment.\r\nContinue?" or "...
   from the other appointment.\r\nContinue?". From a Complete appointment, refused: "Cannot attach procedures to this appointment that were set complete by another user. Please try again."
10. Specialty (3.6). 11. Newly UnschedList: restricted patient, "Not allowed to send this appointment to the unscheduled list due to patient restriction <text>."; `UnscheduledListNoRecalls` and a
    recall appointment (`IsRecallAppointment` Appts:5368): Q "Recall appointments cannot be sent to the Unscheduled List.\r\nDelete appointment instead?" (Yes deletes: 4.6; either way no save).
12. Leaving Complete or Broken with plans different from the patient's now: Q "The current insurance plans for this patient are different than the plans associated to this appointment.  They
    will be updated to the patient's current insurance plans.  Continue?"
13. Times: "Time Asked To Arrive invalid.", "Time Arrived invalid.", "Time Seated invalid.", "Time Dismissed invalid." (each stored on the appointment's date; empty: the date at midnight, asked
    to arrive empty: none).
14. Becoming Complete: in the future without `ApptAllowFutureComplete`, "Not allowed to set future appointments complete."; codes in hidden categories, "Cannot complete appointment because the
    following procedures are in a hidden category:\r\n ..."; no procedures without `ApptAllowEmptyComplete`, "Appointments without procedures attached can not be set complete."
15. Leaving Complete with complete procedures and `ApptPreventChangesToCompleted` (ApptL:544): "Not allowed to change the appointment status when there are completed procedures attached to this
    appointment.\r\n\r\nChange the status of the completed procedures to Treatment Planned if they were not completed, or delete the procedures before trying again."
16. `ProcComplCreate` dated, again, for the appointment. 17. Length changed without `AppointmentResize` (not new): "Not authorized for Appointment Resize\r\nThe appointment length needs to be h:mm".
18. Term dates, unless UnschedList or Planned. 19. Complete in the future without `FutureTransDatesAllowed`: "Not allowed to set procedures complete with future dates."
20. When opened from the Chart or Patient Appointments: the pattern shortened to fit (3.6), with its message. 21. Provider or hygienist changed and not Complete: the fee Q (3.1, S).
22. Completed procedures whose provider would differ (`ProcedureL.DoRemoveCompletedProcs`, S): three messages or Q "... Change the provider on the completed procedure(s) to match the provider
    on the appointment?"
23. Broken chosen with a broken procedure set up, or UnschedList with `BrokenApptRequiredOnMove`: missed or cancelled, and where it goes next (4.5). The API needs these answers in the request.
24. Scheduled, `InsChecksFrequency`: insurance or discount frequency Q ("This appointment will cause frequency conflicts for the following procedures..."). Asked after check 19, before
    anything is saved; No keeps the window open and changes nothing.

**Writes, in order**:
1. `appointment` inserted, or updated (all fields of the window; `ProcDescript`, `ProcsColored` from the selection). History, signals, alert (3.2).
2. `NextAptNum` (Appts:3530 to 3606): a planned appointment: each other appointment of the window's list gets the newest (by `AptDateTime`, then `SecDateTEntry`) planned appointment that shares a
   procedure with it, else 0; another appointment: its own, the same way (kept in memory, written at step 11).
3. **S** Procedures attached and detached (`ProcsAptNumHelper` Procs:4664): `AptNum` or `PlannedAptNum`. A move from another appointment logs `AppointmentEdit` twice (on both): "Procedure <abbr>
   moved from appointment on <date> to appointment on <date>" ("from planned appointment created on ... to planned appointment created on ..."), and redoes the other's description.
4. **S** `UpdateProcsInApptHelper` (Procs:2079): not Complete: provider, clinic, date (3.1), fees when answered yes, banding dates. Complete with a procedure not complete: `SetCompleteInAppt`
   (4.10 step 3) and log `AppointmentEdit` (was Complete: `AppointmentCompleteEdit`) "<date>, <ProcDescript>, Procedures automatically set complete due to appt being set complete".
5. **S** Per visit procedures. 6. Confirmation changed (not new): `ApptConfirmStatusEdit` "Appointment confirmation status changed from A to B from the appointment edit window."
7. New: `AppointmentCreate` "<AptDateTime>, <ProcDescript>" + create summary; **none** when it goes straight to the pinboard (UnschedList, no date). Else `AppointmentEdit` (was Complete:
   `AppointmentCompleteEdit`) "<short date>, <ProcDescript>" + ", Set Complete" when it is Complete now (another program reads these exact words) + for a Complete one "\r\nAdded|Removed|Changed
   <carrier> for InsPlan1" (and 2) + change summary with codes. OK logs; Pin, Finish & Send and the buttons that need a key do not.
8. SIU S12 (new) or S14; HIE (OK only). 9. Group note on arrival (3.5). 10. `SalesTaxDoAutomate`: tax adjustments (M-J); automations ProcedureComplete, ApptComplete (they open windows: the
   program's, after the answer); Broken: 4.5; the appointments left empty deleted (`DeleteEmptyAppts` Appts:5519: `AppointmentEdit` "All procedures (<ProcDescript>) were moved off of a planned
   appointment|the appointment on <date>, resulting in its deletion.", then 3.4).
11. Newly UnschedList: `AppointmentMove` (was Complete: `AppointmentCompleteEdit`) "<ProcDescript>, <AptDateTime>, Sent to Unscheduled List" + unschedule summary.
12. New, and the patient is Deleted now: `PatStatus` Archived, "Patient has been set to archived because they were deleted by another user while making this appointment." (M-C).
13. The release (SREL). 14. Closing: signal BillingList (always, also on Cancel); `Appointments.Sync` of the window's list against the list it opened with (steps 1 to 3 again, idempotent, and
   `NextAptNum`); `Recalls.Synch`. Automation ProcSchedule for newly attached codes.

**One operation:** `saveAppointmentEdit`, `POST /appointments/SaveEdit`, `If-Match` for an existing one, everything above in one call. It replaces the second write at closing.

**Cancel of a new appointment**: log `AppointmentEdit` "Create cancel for date/time: <AptDateTime>", then the pre-inserted row deleted (3.4), other appointments restored: **cancelNewAppointment**.
Cancel of an existing one: no write but signal BillingList and `Recalls.Synch`; refused while a type's required codes are missing, or while a Complete appointment has treatment
planned procedures attached ("Detach treatment planned procedures or click OK in the appointment edit window to set them complete.").

**Remove procedures** (`butDeleteProc_Click` 787): M-B's delete, with this area's part: after the procedures are deleted, the planned appointments that really have none left are deleted
(`ApptsRequireProc`, `AppointmentDelete`), not one that kept a procedure because it was not selected or could not be deleted, nor the one being edited; log `AppointmentEdit` "All procedures
(<ProcDescript>) were moved off of a planned appointment, resulting in its deletion." with the description it had before. One call (section 5, `deleteProceduresFromAppointment`, S).

### 4.2 New appointments

| Save | Order of writes | Operation |
|---|---|---|
| Double click, new patient (CAppt:182 to 300) | `CreateNewAppointment` (Appts:3077: Scheduled, `IsNewPatient`, provider from the block there (`GetAssignedProvNumForSpot`), else the operatory's, else the patient's, else the practice's; hygienist of the spot; `IsHygiene`, clinic of the operatory, `TimeLocked`, `IsMirrored` = `ApptMirrorSecondary`); operatory `SetProspective`: Q "Patient's status will be set to Prospective.", `PatStatus`, recalls, `PatientEdit` "Patient's status changed from A to Prospective by creating an appointment in a prospective operatory."; Edit Appointment; then the three checks after a save | **createAppointment** + `saveAppointmentEdit` |
| Other Appointments, New (Other:447) | Edit Appointment (inserts at OK); an unscheduled one reused: `AppointmentMove` "<ProcDescript>, from A, to B" + move summary, `Update` (Scheduled, spot's provider), per visit; prospective or not ("... by making an appointment from the Other Appointments window.") | `saveAppointmentEdit` with `PlaceAt` |
| Patient note (Other:363) | `Insert` PtNote; Edit | `createAppointment` + `saveAppointmentEdit` |
| Recall, Recall Family (Other:202, 284; ApptL:19) | per patient: appointment UnschedList with the recall's pattern, plans, hygienist = the patient's second provider; its procedures (TP, fee, diagnosis, site, CPOE) and estimates; description. On a double click: Scheduled at the spot, per visit, `AppointmentCreate` "<AptDateTime>" + create summary, S12, HIE, `Recalls.Synch` | **createRecallAppointment** (S). "No special type recall is due."; "Recall has already been scheduled for <date>" |
| Planned appointment (ApptL:419) | restricted, merged, Archived or Deceased checks; `Insert` Planned (`AptDateTime` today, `ItemOrderPlanned` = place); Edit; then, no hygienist and all codes hygiene and the patient has a second provider: `ProvHyg` = it, on the appointment as the window saved it (`SetPlannedHygienist`); `patient.PlannedIsDone`=0 | **createPlannedAppointment** + `saveAppointmentEdit` |
| Checks after a save (3.6) | blockout for its type: UnschedList and pinned; start covered: the same; too long: shorter | part of the save: answered as `Placement` (`Kept`, `Unscheduled`, `Shortened`) with the message |

### 4.3 Drag on the schedule (Panel:1270 to 1340, `MoveAppointment` CAppt:4057, `TryMoveAppointment` Appts:4348): **moveAppointment**

**Checks**: gone, "Selected appointment no longer exists."; `AppointmentMove`, Complete also `AppointmentCompleteEdit`; restriction; Q "Move Appointment?" (not for notes; the program's, before the
call); Complete to another day, "Not allowed to move completed appointments to a different day."; two days; other day with `BrokenApptRequiredOnMove` and Scheduled: missed or
cancelled (asked here, broken after the last refusal); term dates; double booking; blockout and overlap; frequency Q; specialty. A refusal or a No up to here changes nothing, not the procedures either.
Then Prospective Q in and out ("Patient's status will change from Prospective to Patient."), and Q "Reset Confirmation Status?" when the time changed, the status is not the first, and the new
day is not today: these two choose, they do not stop the move.
Questions before: arrive early, a message ("Ask patient to arrive n minutes early at t.") when the patient has `AskToArriveEarly`, else Q with the old difference; new provider Q by
`ApptModuleProviderPrompt` (0 to 3: ask, default yes or no; or never ask, change or not) when the spot's provider or hygienist differs, then Q "Change length for new provider?" when
the pattern would differ, with `AppointmentResize` and not time locked.

**Writes**: (broken first when required, 4.5, with its **old** date and time in every text); `patient.PatStatus` + recalls + `PatientEdit` "Patient's status changed from A to B by moving the patient appointment to|from a prospective operatory.";
`appointment` (time, operatory, provider, hygienist, `IsHygiene`, pattern, asked to arrive, Broken becomes Scheduled when time or operatory changed, clinic = the operatory's else the
patient's, `Confirmed`); per visit (S); `ApptConfirmStatusEdit` "Appointment confirmation status changed from A to Bfrom the appointment module." (the missing space is the program's:
write it with the space); procedures follow (S, unless Complete) with the fee Q asked once; `AppointmentMove` "<ProcDescript> from A, to B" + move summary, for a Complete one
`AppointmentCompleteEdit` "moved <ProcDescript> from A, to B"; SIU S13; HIE; `Recalls.SynchScheduledApptFull`.
`IsHygiene`: the operatory is hygiene, yes; else no dentist at the spot and a hygienist, yes; a dentist and no hygienist, no; both and the operatory has a dentist, no; else as it was;
then, operatory changed and still no: the operatory's.

### 4.4 Drop from the pinboard (CAppt:1439): **moveAppointment** (`Source` `Pinboard`), planned: **schedulePlannedAppointment**

As 4.3 with these differences: planned needs `AppointmentCreate`; no "Move Appointment?", no confirmation Q (`Confirmed` is always reset to the first status, except planned, which
copies); asked to arrive: the patient's minutes, else none; `IsHygiene` false takes the operatory's; UnschedList or Broken becomes Scheduled; new patient and another date:
`patient.DateFirstVisit` = the date it is dropped on unless a procedure is complete (`SetDateFirstVisit` situation 4), written after the appointment; specialty is checked before the Prospective Q.
Log: a new appointment (it was UnschedList with no date): `AppointmentCreate` "<AptDateTime>, <ProcDescript>" + create summary; else `AppointmentMove` "<ProcDescript>, from A, to B" + move summary;
confirmation changed: "Appointment confirmation status automatically changed from A to B from the appointment module."; SIU S12 (new, or from the unscheduled list) or S13; HIE.
**Planned** (`SchedulePlannedApt` Appts:4602): a copy of the row, `NextAptNum` = the planned one, Scheduled, time, operatory, the choices above; its fields as shown on the pinboard; S12; HIE;
its procedures **not on another appointment** get `AptNum` (S); per visit; its lab cases get `AptNum`. One procedure already attached elsewhere: "One or more procedures could not be scheduled
because they were already attached to another appointment. Someone probably forgot to update the planned appointment in the Chart Module." and Edit Appointment opens as new (Cancel deletes the
copy; no `AppointmentCreate` entry then until its OK). Otherwise `AppointmentCreate` + create summary.

### 4.5 Break (`butBreak_Click` CAppt:938, `BreakApptHelper` ApptL:61): **breakAppointment**

Checks: "Broken appointment adjustment type is not setup yet.  Please go to Setup | Preferences | Appointment - General to fix this." (`BrokenApptAdjustment` with no type); `AppointmentEdit`,
Complete: `AppointmentCompleteEdit`; "Patient Notes cannot be broken."; `BrokenApptProcedure` set: missed or cancelled ("Please select a broken procedure type.") and where it goes
(unscheduled, pinboard, appointment book, or delete instead); else Q "Break appointment?"; `ApptPreventChangesToCompleted` ("... break the appointment ...").
Writes: 1. `AptStatus` Broken (history Changed, or none for D9986 and D9987). 2. `AppointmentEdit` "<ProcDescript>, <AptDateTime>, Broken from the Appts module." + change summary. 3. SIU S15, HIE.
4. History Missed (D9986) or Cancelled (D9987). 5. **S** the broken procedure: complete today, note "Appt BROKEN for <ProcDescript> ddd <AptDateTime>", the fee of the patient's schedule (PPO: the
larger of that and the provider's; D9986 with `TpPrePayIsNonRefundable`: what is left of the prepayments on the visit's procedures, when there is any), estimates; a window (FormProcBroken) lets staff change date, fee, notes,
provider, clinic, or cancel it. 6. `BrokenApptAdjustment`: an adjustment (window; M-J). 7. `BrokenApptCommLog`: a commlog "Appt BROKEN for ..." (window; M-I). 8. Prepayment transfers (M-J; `BrokenApptPrepayments`), up to the fee staff saved, one prepayment after the other (by `ProcNum`, then `SplitNum`): a payment of 0 with
two splits moves what is used to the broken procedure; what is left of **that** prepayment goes to `PrepaymentUnearnedType` in a payment of its own; its split leaves the procedure. Prepayments the
fee did not need stay on their procedures. Not prepayments: splits on completed procedures, splits of a payment plan, and money given back (a negative split is taken off the procedure's first ones).
9. Automation ApptBreak; `Recalls.SynchScheduledApptFull`. 10. Unscheduled or pinboard: 4.6's checks, then its writes.
**In one call:** steps 1 to 5 and 8 to 10 with what the windows gathered: `BrokenProcedure` (date, fee, provider, clinic, notes) or none. The program shows the windows **before** the call and
sends their values; 6 and 7 follow as their areas' own saves until those have moved.

### 4.6 Unschedule, delete

**unscheduleAppointment** (`butUnsched_Click` CAppt:1200, `SetApptUnschedHelper` ApptL:315): `AppointmentMove`, and first `AppointmentCompleteEdit` when Complete; restriction; not a note ("Patient Notes
cannot be sent to the Unscheduled List."); recall Q (4.1, 11); Q "Send Appointment to Unscheduled List?"; `BrokenApptRequiredOnMove`: broken first. Writes: status and `Op`=0; `AppointmentMove`
"<ProcDescript>, <AptDateTime>, Sent to Unscheduled List" + unschedule summary; SIU S15; HIE; recalls. **The procedures stay attached.**

**Delete**, the five callers and their texts: **deleteAppointment** (`Source`) and **deleteAppointments** (several):

| Caller | Permission | Before | Log, then 3.4 |
|---|---|---|---|
| Module (CAppt:1085) | `AppointmentDelete`; Complete: `AppointmentCompleteDelete`; `ApptPreventChangesToCompleted` | Q "Delete Appointment?"; note Q "Save appointment note in CommLog?..." then commlog "Deleted Appointment & saved note: <ProcDescript>: <note>"; S17, HIE. `BrokenApptRequiredOnMove` is asked, and broken, right after the first Q, before the note, the log and S17 | same permission "<ProcDescript>, <AptDateTime>, Deleted"; a note: `AppointmentEdit` "..., NOTE Deleted", commlog "Deleted Patient NOTE from schedule, saved copy: " |
| Edit Appointment (Edit:2190) | the same (buttons disabled) | the same, commlog "Deleted Appt. & saved note: "; S17 only when a message was sent for it | "Delete for date/time: <AptDateTime>" |
| Unscheduled List (FormUnsched:181) | `AppointmentEdit` | Q several; note Q "One or more appointments have notes.  Save appointment notes in CommLogs?" | `AppointmentEdit` "Appointment deleted from the Unscheduled list." |
| The Chart's planned appointments (4.7) | `AppointmentDelete` | its question | `AppointmentDelete` "<ProcDescript>, Planned appointment, Deleted" (without a description: "Planned appointment, Deleted") |
| Pinboard clear, program closing | none | only a row still UnschedList with no date | closing: 3.3 |

Recalls: `SynchScheduledApptFull` (module), `Synch` (Edit); the Unscheduled List and the pinboard run none. In the API every delete ends with the scheduled dates' sync (harmless there).

### 4.7 Planned appointments in the Chart

Both deletes need `AppointmentDelete`, asked before the question, and log each appointment (4.6; `Appointments.DeletePlanned`; since 2026-12-22, [inventory-answers.md](inventory-answers.md), A2). Delete selected
(Q "Delete planned appointment(s)?"): **deletePlannedAppointments** (`AptNums`). Done ticked (Q "ALL planned appointment(s) will be deleted. Continue?"): all of them, then
`patient.PlannedIsDone`; unticked: only the flag: **setPlannedAppointmentsDone**. Up and Down: every `ItemOrderPlanned` of the patient: **reorderPlannedAppointments** (the whole list of keys).

### 4.8 Confirmation: **confirmAppointment**, **confirmAppointments**

`ApptConfirmStatusEdit`; status unhidden in ApptConfirmed. Writes 3.2 `SetConfirmed`, then, when it changed, `ApptConfirmStatusEdit` "Appointment confirmation status [automatically ]changed from A to
B <where>." with where: "from the appointment module" (list, text), "from the confirmation list" (status; "automatically" for texts). E-mails from the list set the status with **no**
entry (section 9, 9). The list's own status change goes through `SetConfirmed` too, with its stamp and group note (since 2026-12-22, [inventory-answers.md](inventory-answers.md), A5). The status the appointment has already, set
again, writes nothing when the time is filled in for the appointment's day: no new stamp, no history row, no signal; the group note is once per visit. In the API all go through one rule; `Source` picks the words. A message marks only the
appointments it names, and none when it was not sent.

### 4.9 Small saves

| Save | Operation |
|---|---|
| Resize (Panel:1158 to 1254): `AppointmentResize`; 5 to 390 minutes, one increment at least; shortened to the next appointment (overlaps not allowed) and to the next `NS` or wrong type blockout that starts after it; padded with `/` | **resizeAppointment** (`Pattern`; answers the pattern saved) |
| Pinboard, change provider: `ProvHyg` when `IsHygiene`, else `ProvNum`; term dates unless UnschedList; Q "Change length for new provider?" (`AppointmentResize`), locked: Q "Appointment length is locked.  Change length for new provider anyway?"; procedures follow (S). No permission, no entry today | **changeAppointmentProvider**: require `AppointmentMove` (needed to be on the pinboard; planned: `AppointmentCreate`), log `AppointmentEdit` with the change summary |
| ASAP (module: `AppointmentEdit`, "Already ASAP", "Done"), ASAP List's Remove, automation | **setAppointmentsPriority** (`AptNums`, `Priority`, `Source`). The module and the automation write no entry: keep, but the history row stays |
| Automation SetApptType: type, colour, pattern, the type's procedures added and attached (S) | **setAppointmentType** |
| Lock all times | **lockAllAppointmentTimes** (`Setup`) |
| One custom field | **setAppointmentField** (`FieldName`, `FieldValue`; blank deletes) |
| Lab cases attached (Edit Appointment, the picker) | **attachLabCases** (`LabCaseNums`, `AptNum`, planned or not) |

### 4.10 Set Complete (S): **completeAppointment**

Three ways in: the module (`butComplete_Click` CAppt:1007), the Chart (Chart:1273, checks 5316), Edit Appointment (4.1). This track owns the operation and the appointment's part; M-B owns the
procedures' part, called inside it (its rule is the same as for completing procedures without an appointment).
**Checks** (module): `AppointmentEdit`; future without `ApptAllowFutureComplete`; hidden categories ("... in a hidden category: a, b"); no procedures ("Appointments without procedures attached cannot be set
complete."); `ProcComplCreate` dated `AptDateTime` (per code and fee when any code bypasses the lock date); "Not allowed to set procedures complete with future dates."; term dates (completing);
the completed procedures' provider Q (4.1, 22). The Chart also refuses "Already complete." and "Not allowed for that status." (notes, planned, unscheduled).
**Writes** (`CompleteClick` Appts:5292): a patient note: PtNoteCompleted and `AppointmentEdit` "<AptDateTime>, Patient NOTE Set Complete", recalls. Else:
1. `appointment` Complete, `InsPlan1`, `InsPlan2` = the patient's dental plans now; history, alert, signal. 2. Per visit (S).
3. **S** `SetCompleteInAppt` (Procs:4772 and `SetCompleteInApptInList`): each attached procedure (completed ones only when the answer says so): extraction marks the tooth missing; status C,
   `ProcDate` = the appointment's date (today when it has none), clinic, site, place of service, provider (3.1), default diagnosis, CPOE, orthodontic case, Canadian labs; `Procedures.Update`
   (payment plan charges, inventory's Materials used); estimates; then default notes into the visit's group note, default encounters, `Recalls.Synch`; `ProcComplCreate` entries.
4. `AppointmentEdit` (was Complete: `AppointmentCompleteEdit`) "<ProcDescript>, <AptDateTime>, Set Complete". 5. SIU S14, HIE. 6. `Recalls.SynchScheduledApptFull`.
7. After it: sales tax (M-J), aging of the family (served), signal BillingList; automations ApptComplete, ProcedureComplete and the Materials used window: the program's, from the answer, which must
   name the procedures **now** complete. No group note on arrival here (only `SetConfirmed` and Edit's save make it).

### 4.11 Hours: the Edit Day window (FormScheduleDayEdit): **saveScheduleDay**

The window keeps the day's blocks of the clinic's providers and employees and its notes in memory, and `Schedules.SetForDay` saves the difference at Save, Back, Forward, a clinic change and after
each block edited. Rules of one block are FormScheduleEdit's: "Please select ops first.", "Invalid selection of ops.", "Incorrect time format", stop after start, Q "Overlapping provider
schedules detected, would you like to continue anyway?\r\nProviders affected:..." (`GetOverlappingSchedProvNums` Scheds:42), "Please enter a note first.", "There is already a Holiday for the practice
or clinic on this date." Writes: inserts, updates, deletes; one Schedules signal for the day. Permission `Schedules`.
One call: the day, the clinic, the blocks as they should be, and `If-Match` over the day's blocks the window showed; refused when they changed elsewhere (today: last one wins).
The API writes the log at the save: "Schedule Added for ... on <date>" and "Schedule Removed for ...", from what was really added and removed.

### 4.12 Hours and blockouts over ranges

**Clear Week** (FormSchedule:496): **clearSchedules**. Q "Delete schedules for n provider(s) for the selected week?"; since PARITY-WEB the program asks with the number of entries ([parity-web.md](parity-web.md), section 2). Deletes the dates' blocks of the providers and employees chosen, the
practice notes (`ClinicNum` 0) and the clinic notes (the clinic's; clinic 0: every clinic's) when ticked, never a Holiday, never a blockout. In the weekend view Sunday and Saturday only.
No entry of its own today (only the empty one at closing): the API logs `Schedules` "Schedule cleared for <range>". Request: the dates, `ProvNums`, `EmployeeNums`,
`IncludePracticeNotes`, `IncludeClinicNotes`, `ClinicNum`, `View`.

**Paste** (644) and **Repeat** (779): **copySchedules**.
- Paste not onto the same day or week: "Not allowed to paste back onto the same date as is on the clipboard." Repeat has no such check.
- Repeat 1 to 1250 days ("Please enter a number of days less than 1250.") or 250 weeks ("... of weeks less than 250."); "Please enter a repeat number greater than 0." Days follow the view:
  work week, from Friday 3 days on; weekend, from Sunday 6 days on.
- Before it the program says how many entries come and go ([parity-web.md](parity-web.md), section 2), and then answers these two itself. Replace: Q "Replace schedules for n provider(s)?"; when some chosen providers have none on the clipboard, Q "One or more selected providers do not have schedules for the date range copied to
  the Clipboard Contents. These providers will have their schedules removed wherever pasted.  Continue?"
- Overlap warning ticked: the Q of 4.11, over all target dates (providers being replaced are ignored).
- Holidays: a source day with a holiday is not copied; a target day with one is neither emptied nor filled: "n holidays exist in the destination date range. Holidays will not be replaced and must
  be done manually."
- Writes: deletes all, then inserts all; the log of 3.7. Request: `DateStart`, `DateEnd`, `DateTo`, `Repeat`, `View` (`FullWeek`, `WorkWeek`, `Weekend`), people, notes, `ClinicNum`,
  `ReplaceExisting`, `WarnOverlap`.

**Blockout, Add and Edit** (FormScheduleBlockEdit:103): **createBlockout**, **updateBlockout**. "Please select at least one operatory first.", "Incorrect time format". Overlap: refused with "Blockouts
not allowed to overlap." unless `ReplaceExistingBlockout` is on **and** the type is `NS`; then Q "Creating this blockout will cause blockouts to overlap. Continuing will delete the
existing blockout(s). Continue?" and the delete permissions (3.7). The times are checked before the overlap (`Validate`, 3.7). Writes (`SaveBlockout`): the replaced ones deleted, the block, its links,
the log. An edit keeps the operatories its window does not list (another clinic's, hidden ones): the program sends them along.

**Paste one, Copy, Cut, Delete** (CAppt:2464, 2383, 2397, 2432): `createBlockout` with `Source` `Paste` ("This Blockout would go past midnight."; the overlap rule above), **logBlockoutCopied** (Copy only
logs), **deleteBlockout** with `Source` `Cut` or `Delete`. A `DC` type can be neither cut nor copied. "Blockout not found." The program asks first when the blockout is also in operatories that its view does not show (owner, 2026-12-27; it
alone knows the view): "This blockout is also in operatories that this view does not show: <names>." with "Delete takes it out of those too. Continue?" or "Cut takes it out of those too, and Paste puts it in one operatory only.
Continue?". The question before a blockout is replaced by a drag names them first: "A blockout in the way is also in operatories that this view does not show: <names>. It is deleted there too." A paste of one does not replace such a blockout: "A blockout in the
way is also in operatories that this view does not show: <names>. Nothing was pasted."

**Drag and resize** (BlockoutMove.cs, ControlAppt.Blockouts.cs): **moveBlockout** with `If-Match`. In order: unchanged, nothing; `Blockouts` or `BlockoutsFlagged`; "The blockout already covers that
operatory.", "That operatory belongs to another clinic.", past midnight; changed since it was drawn (stamp, type, place), "This blockout was changed on another computer."; the overlap rule with "Moving
this blockout will cause blockouts to overlap. ..."; Q "This blockout blocks scheduling and would cover n appointment(s): <times>." and "n appointment(s) of a type that belongs in this blockout would
be left outside it: <times>." + "\r\nMove the blockout anyway?". Writes: replaced ones deleted and each logged; the block; signals for the new and the old place; the log of 3.7.

**Clear** the day, an operatory, a clinic (CAppt:2340 to 2381; FormBlockoutCutCopyPaste:52): **clearBlockouts**. Each has its question. Only the kinds the user may; an operatory's link is taken away and the
block deleted when that was its last. Answers `Count` and `CountSkipped`: "n blockout(s) were not cleared because you do not have permission for their blockout type." One entry per kind.

**Copy a day or week of a view** (`CopyBlockouts` Scheds:166; the window's Paste and Repeat): **copyBlockouts**. The operatories of the appointment view; never a `DC` type; only kinds the user may; a week
starts Monday and ends 4 or 6 days on. "You must check 'Include Weekends' if you would like to paste into weekends."; the same date once is refused as for hours. Replace clears the target range first, in the
view's operatories, and needs `BlockoutDelete` (or `BlockoutsFlagged`). Replacing, a blockout in the way in an operatory outside the view stops it before anything is deleted (owner, 2026-12-27), with the text for one outside the view (next) and
". Replace only deletes blockouts in the operatories of this view.". Not replacing, the first overlap in any operatory of a copied blockout, also one outside the view, stops with "A blockout overlaps with an existing blockout. Could not paste the blockout on <date> <time>. Nothing was
pasted." and none is inserted; outside the view with " It is in an operatory that this view does not show: <names>". A copied blockout keeps all of its operatories. Log, one entry per kind pasted: "Blockouts for operatories A, B copied from <date> [through <date>] and pasted to
<date>" (repeated: "and pasted from <date> until <date>"); replacing also `BlockoutDelete` with the same text + " (existing blockouts replaced)".

### 4.13 Setup lists

`replaceAppointmentTypes` (the list, the two preferences, `RecolorTypeNums`: the types whose Q "Would you like to update all future appointments of this type to the new color?" was
yes), `createAppointmentRule`, `updateAppointmentRule`, `deleteAppointmentRule`, `saveApptView` (view and items; `ApptViewNum` absent for a new one, so nothing is inserted before OK),
`copyApptView`, `reorderApptViews`, `deleteApptView`, `setUserApptView`.

### 4.14 Operatories

**replaceOperatorys** (whole list; a key left out is refused, not deleted). **mergeOperatories** (FormOperatories:158, Ops:326, 346): `Setup`; two or more; the list saved first; the
appointments of all of them, for all time, with status Scheduled, Complete, Broken, PtNote or PtNoteCompleted; `ApptsAllowOverlap` off and one from a merged operatory overlapping any other: "Cannot merge
operatories due to appointment conflicts...." (the list opens); Q "Would you like to move n appointments from their current operatories to X?\r\n\r\nYou cannot undo this!"; `Op` changed (no history,
one signal each); the merged ones hidden; `Setup` "The following operatories and all of their appointments were merged into the X operatory; A, B". Schedules, blockouts and views are not moved.
**updateOperatoryAppointmentProviders** (FormOperatoryEdit:88, CAppt:4026): `Setup` and `AppointmentEdit`; the operatory unchanged since saved; clinic allowed; Q the long warning; `Setup`
"Update Provs on Future Appts tool run on operatory X."; term dates of every provider scheduled or default there; then every appointment there from today on, not UnschedList: provider and
hygienist of its spot (a missing hygienist clears it), `IsHygiene`, procedures follow; no length change, no overlap check, no question and no specialty check; one whose provider or hygienist has an earlier term date is skipped and counted: "Done, except n appointment(s) that could not be updated. ..."
(the API answers the keys skipped); `AppointmentEdit` "Appointment on <AptDateTime> provider
changed and hygienist changed" + move summary, only when one changed. Runs on the server as one job with progress.

### 4.15 Labs

`createLabCase`, `saveLabCase` (row, products, detach; `LabCaseNum` absent for a new one: no row before OK, except when a lab slip needs its key: `createLabCase` first), `deleteLabCase`,
`attachLabCases`, `saveLaboratory` (with its turnarounds), `deleteLaboratory`. Vendor accounts: `listGlidewellAccounts` (never the key, only `HasApiKey`), `saveGlidewellAccount`,
`deleteGlidewellAccount`. `glidewellmsg` waits for the vendor link; when it opens, the call and the row are the API's.

## 5. Operations needed

### 5.1 In the specification

| Operation | Served | Enough? What to change |
|---|---|---|
| `listAppointments`, `getAppointment`, `listHistAppointments`, `getHistAppointment` | yes | yes, for writes |
| `updateAppointment` | yes | not for the program: no window saves one row this way. Keep for other clients; correct as 5.4 |
| `confirmAppointment` | yes | permission `ApptConfirmStatusEdit` **only** (the specification also accepts `AppointmentEdit`); always stamp; the group note; `Source`; texts of 4.8 |
| `arriveAppointment` | yes | the same permission; the group note |
| `appendAppointmentNote` | yes | not used by the program |
| `createAppointment` | no | add `Placement` (spot's provider as 4.2), patient note, `Prospective` answer; no `AppointmentCreate` entry when it is followed by Edit Appointment (`IsDraft`) |
| `createPlannedAppointment` | no | add `IsDraft`; clears `PlannedIsDone` at the save; hygienist rule |
| `schedulePlannedAppointment` | no | add the drop's choices (provider, pattern, asked to arrive, first visit), `DetachedProcedures` in the answer |
| `moveAppointment` | no | add `Source`, `Pattern`, `ResetConfirmation`, `DateTimeAskedToArrive`, `BrokenCode`, `PatStatus` answers; no `AllowOverlap`: the preference decides; no `KeepUnscheduled` |
| `breakAppointment` | no | any status but notes (the specification says only scheduled); also `AppointmentCompleteEdit`; the broken procedure's values; `Then` `Unscheduled`, `Pinboard` or `Stay`. "Leaves the whole action to the client" no longer holds |
| `unscheduleAppointment` | no | Complete needs both permissions; `BrokenCode` |
| `completeAppointment` | no | both permissions are needed, not one (the list means any one); dated `ProcComplCreate`; does **not** stamp `DateTimeDismissed` (the program does not); answer names the procedures now complete |
| `deleteAppointment` | no | `Source`, `SaveNoteInCommlog`, `BrokenCode`; permission by status |
| `seatAppointment`, `dismissAppointment`, `listAsapAppointments` | no | not used by the program |
| `/appointmenttypes`, `/operatories`, `/apptviews`, `/laboratories`, `/labturnarounds` writes | reads of the first two | row writes exist; the program needs the whole-record or whole-list ones (5.2). `AppointmentTypeEdit` as the write permission is wrong: `Setup`, as the menu; that permission only marks the log entry |
| `/appointmentrules` | no | yes. Its description is wrong: it is the **provider** who cannot have two (provider time only), not the patient |
| `/apptfields` | no | use `setAppointmentField` instead |
| `/schedules` `createBlockout`, `clearBlockouts`, `clearSchedules`, `copySchedules` | no | permissions by kind (3.7): the specification's lists are "any one" and leave out `BlockoutsFlagged`; overlap is allowed by the preference, not by the type; `Repeat` to 1250 days or 250 weeks (52 now); `CountSkipped`; holidays; views |
| `createSchedule`, `updateSchedule`, `deleteSchedule`, `setScheduleOperatories`, `/scheduleops` | no | not needed: hours are saved by the day, blockouts whole |
| `/labcases`, `/labcaseproducts` | no | `saveLabCase` instead; the program asks no permission for lab cases: `AppointmentsModule` or `ChartModule` (any) keeps everyone in who can reach the window; Treatment Plan needs `TPModule` too |
| `/plannedappts`, `/asapcomms` | no | dead: do not build |

Counts for these tables: 97 specified, 15 served.

### 5.2 Missing from the specification

| Operation | Path | Request, in short | Answers beyond the record |
|---|---|---|---|
| `saveAppointmentEdit` | `POST /appointments/SaveEdit` | the appointment's fields, `ProcNumsAttached`, `AptNum` or none, `Placement`, `RemoveCompletedProcedures`, `BrokenCode`, `Then`, `Log` (false for Pin and buttons), `Answers` | `DeletedAptNums`, `ProcNumsNowComplete`, `ProcCodesScheduled`, `Placement`, `MessageCodes` |
| `cancelNewAppointment` | `POST /appointments/{AptNum}/CancelNew` | | 204 |
| `createRecallAppointment` | `POST /appointments/Recall` | `PatNum`, `RecallNum` or none, spot or none | the appointment, `ProcNums`, `DateDue` |
| `deleteAppointments`, `deletePlannedAppointments`, `setPlannedAppointmentsDone`, `reorderPlannedAppointments` | `POST /appointments/DeleteMany`, `/patients/{PatNum}/PlannedAppointments/...` | keys | count |
| `confirmAppointments` | `POST /appointments/ConfirmMany` | `AptNums` (1000), `Confirmed`, `Source` | per appointment |
| `resizeAppointment`, `changeAppointmentProvider`, `setAppointmentType`, `setAppointmentField` | `/appointments/{AptNum}/...` | 4.9 | |
| `setAppointmentsPriority`, `lockAllAppointmentTimes` | `/appointments/...` | 4.9 | count |
| `syncAppointmentInsPlans` | `POST /appointments/SyncInsPlans` | `PatNums` | count. The rule is in the service (`core::insurance`); needed until M-F moves |
| `refreshAppointmentDescriptions` (S) | `POST /appointments/RefreshDescriptions` | `AptNums`, or `DateStart` for the tool | count. Needed until M-B moves |
| `updateOperatoryAppointmentProviders`, `mergeOperatories`, `replaceOperatorys` | `/operatories/...` | 4.14 | conflicts, counts |
| `replaceAppointmentTypes`, `saveApptView`, `copyApptView`, `reorderApptViews`, `setUserApptView` | | 4.13 | |
| `saveScheduleDay`, `updateBlockout`, `moveBlockout`, `deleteBlockout`, `copyBlockouts`, `logBlockoutCopied` | `/schedules/...` | 4.11, 4.12 | counts |
| `saveLabCase`, `attachLabCases`, `saveLaboratory` | `/labcases/...`, `/laboratories/...` | 4.15 | |
| `listGlidewellAccounts`, `saveGlidewellAccount`, `deleteGlidewellAccount` | `/glidewellaccts` | the key only inwards | `HasApiKey` |
| `runAppointmentsMaintenanceCheck` | `POST /appointments/Maintenance` | `Check` (the 15 names of 3.12), `Mode` | the program's log text, IDs only |
| `deleteProceduresFromAppointment` (S) | `POST /appointments/{AptNum}/DeleteProcedures` | `ProcNums`, `Answers` | deleted, skipped with the reason, `DeletedAptNums` |
| `upsertAppointmentFromHl7` | `POST /appointments/FromHl7` | 3.10; service account only | the appointment |

39 missing in all (each name above is one). Of the specified ones 19 more are needed and not served, and `confirmAppointment` changed: `createAppointment`, `createPlannedAppointment`,
`schedulePlannedAppointment`, `moveAppointment`, `breakAppointment`, `unscheduleAppointment`, `completeAppointment`, `deleteAppointment`, the three of the rules, `deleteApptView`,
`deleteLaboratory`, `createLabCase`, `deleteLabCase`, `createBlockout`, `clearBlockouts`, `clearSchedules`, `copySchedules`. With the reads that
give an `If-Match` (`getAppointment`, `getApptView`, `getLabCase`, `getLaboratory`, `listScheduleBlocks`, `getSchedule`, the three setup lists), `ApiRouting`'s list is about 68.

### 5.3 Shared with M-B: who defines what

| Piece | Owner | The other track |
|---|---|---|
| `completeAppointment`, `saveAppointmentEdit`, `breakAppointment`, `createRecallAppointment`, `deleteProceduresFromAppointment` | M-D defines and lists them (the last one: M-B's delete with this area's checks) | M-B gives the inner rules: complete a list, change provider, date, clinic and fee, add a procedure of a code, delete one, estimates |
| Attach and detach (`AptNum`, `PlannedAptNum`) | M-D, only inside its own saves | the procedure window's own change of appointment is M-B's; both call one core function that also redoes both descriptions and `NextAptNum` |
| `ProcDescript`, `ProcsColored` | one core function, M-D | M-B calls it after every procedure write (Procs:1554, 2242, 2248) |
| Per visit procedures, group note on arrival, default notes | core functions, M-B's tables, written for M-D's operations | |
| Refusals of a procedure delete that name an appointment (`CheckRequiredProcForApptType` Appts:5548, "Appointment Type(s) "A" requires <all, at least one, or all or some> of the following procedures:\r\n...\r\n\nTo delete these procedures change the Appointment Type to None."; `GetApptsGoingToBeEmpty` Appts:5401) | M-D gives the rule | M-B's delete operations use it |

Because of these, M-B's procedure rules must be in the service before `saveAppointmentEdit`, `completeAppointment` and `breakAppointment` are built. The rest of this area does not wait.

### 5.4 What the service does today against the program (`routes/core/appointments.rs`, `core/src/appointments.rs`, `core/src/scheduling.rs`, `routes/scheduling/*.rs`)

1. `confirmAppointment` with the status it already has does nothing; the program stamps the time again and writes history. Keep the API's for other clients, the program's for `Source` program.
2. Any path that sets arrival (confirm, arrive, front desk check-in, `updateAppointment`) makes **no group note**.
3. Log texts are its own: "... through the API.", "Appointment edited from the API.", "Broken from the API.", "moved from the API.", "New appointment created from API by". For the program's
   client: the program's texts (3.1), `ApptSource` 0 (staff) and `LogSource` as decided for the claims area. The service writes `ApptSource` 6 always.
4. `updateAppointment` has no summary, no `DateTPrevious`, does not follow onto procedures, does not add per visit procedures, checks no term date, specialty, double booking or
   frequency, no `AppointmentMove` or `AppointmentResize`, and leaves `DateTimeAskedToArrive`, `IsHygiene`, clinic and confirmation as sent.
5. `moveSchedulingBooking` changes the procedures' date only: not their provider or clinic; no `IsHygiene`, no confirmation reset, no SIU. Fine for bookings, not for the program.
6. `createSchedulingBooking`: `IsNewPatient` = no complete **appointment**; the program = `DateFirstVisit` blank and no complete **procedure** (Appts:4692). `IsMirrored` 0, not
   `ApptMirrorSecondary`; `TimeLocked` 0, not the preference; no per visit procedures; no SIU; plans by ordinal, not the dental primary and secondary (`PatPlans.GetOrdinal`).
7. Booking a planned appointment takes also procedures attached to an appointment that is not live; the program only those with `AptNum` 0. Its hygienist stays the planned one's.
8. The service never writes `hl7msg` for any appointment change (no SIU).
9. `procedures::set_proc_descript` reads only `procedurelog.AptNum` (not a planned appointment's `PlannedAptNum`) and writes universal tooth numbers and surfaces as stored; the program uses
   the practice's numbering (`Tooth.Display`) and tidies surfaces and sextants (`GetProcDescriptOne` Appts:2285).
10. Overlap and blockout checks (`core/src/scheduling.rs`) match 3.6; the double booking rules are nowhere. 11. Restriction is checked on every move in `updateAppointment`, also inside
    a day, as the program does for a drag. 12. History comes first and signals last, the program the other way: no effect.
13. `cancelSchedulingBooking` writes history Changed, never Cancelled. 14. Locks: the bookings take an operatory lock (`OpLock`); every write of a place here must take the **same** lock,
    or a booking and a drag can both win.

## 6. Generic or by hand

| Table | Layer | Permission read / write | Required | In-use check on delete | Log | Signal |
|---|---|---|---|---|---|---|
| `appointmentrule` | generic rows | none / `Setup` | `RuleDesc`; both codes exist | none | none (the menu's) | Views |
| `appointmenttype` | generic replace-the-list, hook (log, recolour, preferences) | none / `Setup` | none | `appointment.AppointmentTypeNum`; `deflink` (AppointmentType, `FKey`) | 3.8 | AppointmentTypes, Prefs |
| `operatory` | generic replace-the-list without delete, hook (hide check, `deflink`) | none / `Setup` | `OpName` | hide: future `appointment.Op` not UnschedList | none (the menu's) | Operatories |
| `apptview` + items | generic parent with children, hook (order, computer, user) | none / `Setup` | `Description`, a provider, an operatory, a row element | none; also clear what names it | copy only | Views |
| `userodapptview` | generic upsert, own row only | none / none | `ClinicNum` | - | none | none |
| `apptfield` | generic upsert by (`AptNum`, `FieldName`) | `AppointmentsModule` / `AppointmentEdit` | the definition exists; pick list value | - | none | none |
| `laboratory` + `labturnaround` | generic parent with children | none / `Setup` | `Description` | `labcase.LaboratoryNum`; delete the turnarounds too | none | none |
| `labcase` + `labcaseproduct` | generic parent with children, hook (slip, sent) | any of `AppointmentsModule`, `ChartModule`, `TPModule` | `LaboratoryNum`, `ProvNum` | `sheet` + `sheetfield`; `glidewellmsg` | none | none |
| `glidewellacct` | by hand (key, providers) | `Setup` + the key's | number, unique | `glidewellmsg.GlidewellAcctNum` | 3.9 | Providers |
| `histappointment` | reads only | | | | | |
| `appointment`, `schedule` + `scheduleop` | **by hand** | 3 and 4 | | | | |

`If-Match` on every one; for a parent with children the ETag covers both.

## 7. Program side

**Where the routing goes.** New area `ApiArea.Appointments` (off until switched). In the business methods where the call is a whole save: `Appointments.SetConfirmed`, `SetPriority`, `SetPattern`,
`SetAptTimeLocked`, `Delete` (both), `CompleteClick`, `SchedulePlannedApt`, `UpdateInsPlansForPat`, `UpdateProcDescriptForAppts`; `Schedules.SetForDay`, `Clear`, `CopyBlockouts`, the clears;
`BlockoutMove.Apply`; `Operatories.Sync`, `MergeOperatoriesIntoMaster`; `AppointmentTypes.Sync`; `ApptViewCopy.CopyView`; `UserodApptViews.InsertOrUpdate`; `ApptFields.Upsert`; `LabCases.*`;
`Laboratories.*`. **Never** `Appointments.Insert`, `Update` or `Sync` themselves: with the area on they throw, so a missed caller shows in the tests.

**Windows that must change** (a save split today):
- `FormApptEdit`: its checks and writes move behind one call; the closing `Sync` goes; new appointments are not written before OK, except through `UpdateListAndDB(isClosing:false)` for Lab,
  Requirements, a custom field and a task (they need a key: `saveAppointmentEdit` with `Log` false, then `cancelNewAppointment` on Cancel). Four windows write procedures at once
  while it is open (Add, Remove, double click, the type's procedures): M-B's operations, unchanged in time.
- `ControlAppt.MoveAppointment`, `contrApptPanel_ApptMoved`, `pinBoard_ApptMovedFromPinboard`: gather nothing first; send, answer questions, refresh from the answer.
- `AppointmentL.BreakApptHelper`: its windows (broken procedure, adjustment, commlog) before the call. `SetApptUnschedHelper`, `CreateRecallApt`, `CreatePlannedAppt`.
- `FormApptsOther`, `FormUnsched`, `FormASAP`, `FormConfirmList` (one call for the selection, not one per row), `PinBoard` (its `Dispose` deletes rows while the program closes: call, short
  time limit, and the service also clears such rows: UnschedList, no date, older than a day).
- `FormScheduleDayEdit`, `FormSchedule`, `FormScheduleBlockEdit`, `FormApptViewEdit`, `FormApptViews` (no row before OK), `FormApptTypes`, `FormOperatories`, `FormLabCaseEdit`.

**Reads that write**: `ChartModules.cs:1477` and `1878` renumber `ItemOrderPlanned` while the chart is read. Remove the write; the API keeps the numbers 1, 2, 3 in its own writes and the
maintenance check repairs old ones. `FormApptViews.FillViewList` renumbered views while filling, until 2026-12-23: now a move does.

**On a timer or at start-up**: none. The Appointments module only reads each minute.

**Caches and signals.** The API writes the signals of 3.1, 3.7 and 3.8 as now, plus events: `appointment.created|updated|deleted`, `schedule.changed` (dates and operatories, one per call),
`operatory.*`, `appointmenttype.*`, `apptview.*`, `appointmentrule.*`, `labcase.*`, `laboratory.*`. The module follows `appointment.*` and `schedule.changed` for the days it shows, so
other days are refreshed too (today only today's hours are: 3.7). `TickRefresh` keeps working on signals until the reads move. `ODEvent AppointmentEdited` is fired by the program after
each answer. After a call the program reads the appointment back, as claims do.

**When the API is away**: no appointment, schedule or lab case can be changed; the schedule still shows (reads are direct). Dragging must say so at once, not after a time limit: the drag asks
the session's last known state first.

### 7.1 As built, switched off (MA-ROUTE-APPT, 2026-12-23)

`ApiArea.Appointments`, not in `AreasInThisBuild`; its feature is `AppointmentsArea` on `/appointments`, which the API lists once its second round is served. The code is in `OpenPmsDentalBusiness/Api/Appointments` (namespace
`OpenPmsDentalBusiness.Api.AppointmentsArea`, since `Appointments` is a class): `AppointmentEdits` (Edit Appointment), `AppointmentSaves`, `AppointmentProcedures`, `ScheduleSaves`, `AppointmentSetupSaves`, `LabSaves`; the windows' routed parts are the
`*.Routed.cs` files beside them. What is saved by which operation, and what is not routed: the [port note](../port-notes/MA-ROUTE-APPT.md).

Where it differs from the design above:

- **Edit Appointment** (4.1): `saveAppointmentEdit` takes no patient, time nor operatory of a stored appointment. What the window sends is `ProcNums`, `Broken` with `Then`, `FitPlace` and `IsDraft` (not `ProcNumsAttached`, `BrokenCode`, `Placement`, `Log`). Only
  the columns the user changed are sent, and only they, the status, the time and the operatory are compared with what is stored, so another's change of the confirmation is neither in the way nor overwritten.
- **New appointments** (4.2): a new patient's by double click, a patient note and a planned one are stored as a draft (`IsDraft`) when Edit Appointment opens, as the program inserts them, so that their time is taken; Save enters them, Cancel sends
  `cancelNewAppointment`. `createAppointment` and `createPlannedAppointment` are not used: they write the entry at once. One the API does not take yet (`AppointmentEdits.StoreDraft`) is stored by Save. For a patient who was there already the program inserts
  nothing before Save, and neither is a draft made; Lab, Requirements, a custom field and a task then store one, Lab with the cases picked before (`LabCaseNums`).
  The Cancel of one that was never stored is entered with `cancelUnsavedAppointment`.
- **The three checks after a save** are `FitPlace`, and `FitFrom` `Chart` for the Chart's shortening; the program words what happened from the answer's `PlacementReason`. One that was there and whose start is taken keeps its place and length (`Kept`, `StartTaken`). A recall's
  appointment and one of the Unscheduled List, put where the schedule was double clicked, are fitted in the same way.
- **Two people, one appointment** (4.3, 4.4): the row the schedule drew is compared with the stored one before any question; then the ETag goes with the save. Both ways the second person is told and the schedule is read again.
- **Moves, drops and breaks** (4.3 to 4.6): the module no longer asks about double booking, overlap, frequency, specialty, prospective status, the confirmation's reset and provider fees; the API does, in the same words. Term dates and the choices of provider and
  length are still the module's. The broken procedure's window comes before the save, and again with what was typed when that is refused; the adjustment, the commlog entry and the automation come after it.
- **Hours** (4.11, 4.12): one save per day with the day's ETag; a paste and a repeat are one `copySchedules`.
- **Lists saved when their window closes** (operatories, appointment types): a refusal asks whether to close and lose the changes.
- **Lab cases** (4.15): `createLabCase` is not used; the slip's Save is `saveLabCase`. The two electronic lab tables stay the program's.
- **The operatories' two tools and Database Maintenance's 15 fixes** (4.14, 3.12) are one request each; Check and Breakdown only read, and stay the program's.
- **The view a user opened** is sent behind the module; every other save is waited for, as before.
- **Provider and employee areas** (section 8): hiding a provider calls `removeProvidersFromSchedule` after the provider's save, and `Employees.Delete` is `deleteEmployee`.

## 8. Ties to other areas

| Save here | Writes there | Until that area has moved |
|---|---|---|
| All of 4.1 to 4.5, 4.10 | `procedurelog`, `procnote`, `procgroupitem`, `claimproc` (M-B, claims) | M-D is switched on **with or after** M-B. No half way: these saves cannot be split |
| 4.2, 4.3, 4.4 | `patient.PatStatus`, `DateFirstVisit`, `PlannedIsDone`, and recalls (M-C; recalls served) | the API writes these three columns itself, inside its save, from the first day (as Merge Patients does) |
| 4.5 | adjustment, prepayment transfer (M-J); commlog (M-I) | the program's own windows and writes after the API's call; it says what was not saved |
| 4.6 | commlog of a deleted note (M-I) | the API writes this one row in its save (`SaveNoteInCommlog`) |
| 4.10 | sales tax adjustment, payment plan charges, inventory (M-J, M-L) | payment plan charges and inventory belong to completing a procedure: M-B's rule decides; sales tax: the program after the call |
| All | `securitylog`, `signalod`, `hl7msg`, `hiequeue`, `alertitem` | the API writes them for what it does |
| Edit Patient to Deceased, automation ChangePatStatus (M-C) | `appointment` deletes | the program calls `deleteAppointments` (`Source` `PatientDeceased`) **after** the patient's save; later M-C's save does it inside |
| Insurance windows (M-F), plan merge, plan deleted | `InsPlan1/2` | `syncAppointmentInsPlans`; `ChangeReferences` and `ResetAppointmentInsplanNum`: an internal rule, called through it with `PlanNumFrom`, `PlanNumTo` |
| Provider hidden, merged; employee deleted (M-K, M-L) | `schedule`, `scheduleop`, `Assistant`, provider columns | `removeProvidersFromSchedule` for the hidden provider from tomorrow, `deleteEmployee`, `mergeProviders` |
| Appointment field definitions (M-A) | `apptfield.FieldName` on a rename | M-A's `updateApptFieldDef` does it (the specification says so). Its delete refusal lists patient names (ApptFieldDefs.cs:121): references instead |
| Definitions, clinics, sites deleted (M-A, M-K) | none, but their in-use checks read these tables | unchanged |
| Scheduling releases (served) | `appointment.Priority` of a planned appointment | already the API's; the ASAP List lowers the release after the priority: fold into `setAppointmentsPriority` |
| HL7 service | `appointment` | does not run once the area is on ([HL7-GUARD](../port-notes/HL7-GUARD.md)); the API takes the messages itself ([api-hl7.md](api-hl7.md)) |
| Merge Patients | `PatNum` | the API's already |

## 9. Bugs found

Each has one of three ends. "**Fixed**": in the program, tested there; the API does the same. "**Fixed in the API**, not in the program": minor and only in saving code the API's operation
replaces; the program keeps it until the area moves, and the entry says what the API does. "**Not a bug**": none here.

1. Edit Appointment asks the insurance frequency question **after** it saved (Edit:2890): "No" keeps the window open, and Cancel then leaves the save in the database, log entry included.
   The same for "At least one procedure must be attached to the appointment." on an appointment that had none (Edit:2796, after the save at 2780).
   **Fixed**: both come before anything is saved (4.1, 7 and 24), from OK, Pin and every save that closes the window. The question is no longer asked on Cancel, which saves nothing (No kept
   the window open there too).
2. A drag that is refused or cancelled still moves the procedures: `contrApptPanel_ApptMoved` (CAppt:451 to 466) goes on after `MoveAppointment` returned without saving, and
   `SetProvidersInAppointment` writes the refused date, provider and clinic to the treatment planned procedures. **Fixed**: a refused or cancelled drag writes nothing, and the schedule is read again.
3. `CreatePlannedAppt` (ApptL:470) sets `ProvNum` to the patient's second provider where its comment, and the test before it, mean the hygienist (`ProvHyg`); it also overwrites the provider
   chosen in the window. **Fixed**: `Appointments.SetPlannedHygienist` sets `ProvHyg` on the appointment as the window saved it, when it has no hygienist and all its procedures are hygiene.
4. Deleting from the module logs "Deleted", saves the note as a commlog and sends S17 **before** the question that can stop the delete (`DoApptBreakRequired`, CAppt:1177).
   **Fixed**: missed or cancelled is asked right after "Delete Appointment?"; S15 (broken) goes out before S17 (deleted).
5. The entries of a broken or unscheduled **complete** appointment go under `AppointmentEdit` and `AppointmentMove`: the test for Complete runs after the status was changed (ApptL:73, 321).
   **Fixed in the API**, not in the program: `breakAppointment` and `unscheduleAppointment` (and 4.1, 11) choose the permission of the entry by the status the appointment had **before** the write:
   Complete, `AppointmentCompleteEdit`; else `AppointmentEdit` for a break and `AppointmentMove` for an unschedule. The texts stay.
6. A procedure moved between appointments: the entry on the **old** appointment gives the old date twice, "from appointment on A to appointment on A" (Procs:4694 to 4697 and 4711 to 4713).
   **Fixed in the API**, not in the program: `saveAppointmentEdit` writes the same text on both appointments, "Procedure <abbr> moved from appointment on <old date> to appointment on <new date and time>"
   (planned: "moved from planned appointment created on <old date> to planned appointment created on <new date>"); each entry has its own appointment's `FKey` and stamp.
7. `Appointments.Delete(list)` clears `NextAptNum` for the wrong keys and only in a mixed list (Appts:3855): planned appointments deleted through it stay named by scheduled ones.
   **Fixed**: every appointment that named a deleted planned one has `NextAptNum`=0, as the single delete does.
8. `TryAdjustAppointment` tests the same operatory for every operatory it tries (Appts:4036, 4044), so it never finds a free one. **Fixed in the API**, not in the program: `moveAppointment` tests
   the operatory asked for and refuses with "Appointment overlaps existing appointment or blockout."; it never looks for another one and never changes `Op`. What staff see is the same.
9. A status set from the Confirmation List does not stamp arrival, seating or dismissal and makes no group note (FormConfirmList:335 uses `Update`); its e-mails change the status with no
   log entry (:879). **Fixed in the API**, not in the program: `confirmAppointments` with `Source` the list's e-mail writes, for each appointment whose status changed, `ApptConfirmStatusEdit`
   "Appointment confirmation status automatically changed from A to B from the confirmation list." on the **appointment's** patient (the entry for texts uses the message's patient, the guarantor when
   families are grouped: the API uses the appointment's there too). The stamps and the group note for a status set in the list: **Fixed** with question 3 of section 10 (4.8).
10. Double booking is tested against the provider **before** the move (Panel:1335, CAppt:1499 run before the new operatory's provider is taken), and only against appointments on screen.
    **Fixed** with question 2 of section 10 ([inventory-answers.md](inventory-answers.md), A4): the provider the appointment gets, against that provider's whole day (3.6); `moveAppointment` tests the same. Before, the
    procedures of an appointment dropped from another day were not counted either, so the rule's own code did not stop it.
11. Combining operatories leaves completed patient notes (status 8) in the hidden operatory, where nothing shows them (Ops:339). **Fixed**: they move with the other appointments, and count for the
    overlap check as patient notes do.
12. Copying blockouts stops at the first overlap with part of them inserted and no log entry (Scheds:223). **Fixed**: it inserts none, and the message ends with ". Nothing was pasted."
13. Editing a blockout deletes the overlapping ones before the new times are validated (FormScheduleBlockEdit:149, then `Validate`): a stop before the start removes them and saves nothing.
    **Fixed**: the times are checked first, before the overlap question; Edit Blockout and Paste save through `Schedules.SaveBlockout`, which checks again before it deletes.
14. Editing a blockout signals only its new operatories (Scheds:649): workstations showing only the old one keep it. `BlockoutMove` works around it. **Fixed in the API**, not in the program:
    `updateBlockout` writes, after the block and its links, the Schedules signals (3.7) of the block as it was and as it is: one per operatory of either, for each of the two dated today.
15. The Edit Day window logs "Schedule Added" and "Schedule Removed" when the row changes on screen (FormScheduleDayEdit:427, 595), also when the window is cancelled; edited hours, notes and
    holidays are not logged; closing Schedule logs an entry with no text. **Fixed in the API**, not in the program: `saveScheduleDay` writes `Schedules` entries from what it really saved: "Schedule Added
    for <names> on <date>", "Schedule Removed for <names> on <date>", "Schedule Changed for <names> on <date>" (hours, operatories or note), providers and employees apart, each name once; and
    "Practice Note" or "Holiday" "Added|Changed|Removed on <date>" (with " for clinic <name>" when it has one), never the note's text. `clearSchedules` writes its own (4.12). Nothing is written for a
    cancelled window or with empty text: the program's lines in Edit Day, Schedule and the module (CAppt:1899) are removed when the area moves.
16. Removing procedures in Edit Appointment deletes **every** planned appointment of the selected procedures when only one of them would be empty (Edit:893, 899). **Fixed**: 4.1, Remove procedures.
17. A resize shortened by a blockout is logged with the length before it was shortened (Panel:1229, 1235 to 1247). **Fixed in the API**, not in the program: `resizeAppointment` writes the change
    summary from the pattern it saved ("Length: 60 min → 40 min"), and answers that pattern.
18. A recall appointment by double click refused for the specialty (Other:231) stays in the unscheduled list with its procedures and the clicked date. **Fixed**: the specialty is checked before the
    appointment is made.
19. The drop from the pinboard sets the patient's `DateFirstVisit` before its checks (CAppt:1474), so a refused drop changes it; the patient's Prospective status too (before the specialty check).
    **Fixed**: both after the last refusal, on a drag too for the status; and the date is the day the appointment is dropped on (in the week view it was the day selected in the calendar).
20. Automation SetApptType always adds the type's procedures, also when the appointment has them (Automations.cs:266 passes an empty list). **Fixed**: it adds only those missing, and the
    appointment's description names them (it was not redone).
21. Deleting a laboratory leaves its `labturnaround` rows (Laboratories.cs:94). **Fixed in the API**, not in the program: `deleteLaboratory` refuses when a case uses it, else deletes its
    `labturnaround` rows and then the laboratory, in that order: nothing rolls back (MyISAM), and a delete that stops part-way leaves the laboratory to be deleted again.
22. Database Maintenance `ProviderHiddenOnAppointmentView` appends its DELETE to the SELECT without a separator (DBM:9611): it fails when a view would be left empty. **Fixed**: the view is deleted.
23. Breaking an appointment with several prepayments moves "the rest" of **all** of them for each one (ApptL:244 to 263): the unallocated transfer is too large with two or more.
    **Fixed**: what is left is worked out for each prepayment by itself (`BrokenApptPrepayments`, 4.5, 8). The patient's total never changed and does not; nothing is moved twice.
24. The Update Provs tool can stop at each appointment with a question: the specialty warning, and the discount plan frequency check, which lacks the "not in the tool" test the insurance one has
    (CAppt:4232 against 4210). A refusal there skips that appointment, and the tool still says "Done". **Fixed**: 4.14.

Found while fixing:

25. A drag to another day with `BrokenApptRequiredOnMove` breaks the appointment before the checks that can still refuse the move: refused, it stayed broken on its old day, with its S15 sent. And the
    entry, the broken procedure's note, the commlog and S15 gave the **new** date and time. **Fixed**: broken after the last refusal, with the date and time it is moved away from.
26. Edit Blockout lists only the operatories of the clinic, and only visible ones; saving removed the blockout from every other operatory it was in. **Fixed**: those are kept.
27. Confirmation List: when an e-mail or a text could not be sent, its appointments were marked with the next message that was sent; a text also marked again the appointments of every text before
    it (their arrival, seating or dismissal stamped again, when the status has one). **Fixed**: each message marks its own appointments, and none when it was not sent. An appointment deleted since
    the list was filled is passed over, where the window stopped with an error.
28. Breaking as missed counted as prepayments also the payments on completed procedures of the visit, the splits of a payment plan (which are not moved, but were taken off the fee) and prepayments
    already given back. **Fixed** with 23.
29. A blockout replaced by Edit Blockout or Paste is deleted with no log entry (a drag logs it). **Fixed in the API**, not in the program: `createBlockout` and `updateBlockout` write, for each blockout
    replaced, "Blockout of type <type> deleted from operatory|operatories <names> on <date> for <start> - <stop>" under its delete permission (3.7), before the block's own entry.
30. The entry for a confirmation status reset by a drag lacks a space: "to Bfrom the appointment module." (Appts:4517). **Fixed in the API**, not in the program: `moveAppointment` writes "to B from the
    appointment module."

Found by the API's builder and by the parity audit (2026-12-23):

31. Database Maintenance `AppointmentPlannedDuplicateItemOrderPlanned` numbers a patient's planned appointments as the database returns them (`GetRefreshedPlannedAppts` has no order), so the order staff gave
    them is lost. **Fixed**: numbered in that order.
32. Database Maintenance `AppointmentsNoDateOrProcs` and `AppointmentsNoPattern` delete the appointment's row alone: its lab cases, custom fields and the appointments made from a planned one go on naming it,
    and its callback alert stays. **Fixed**: deleted as any other delete does.
33. `HL7/FieldParser.cs:111` (`ProcessPattern`): a message with a length of 1 to 4 minutes makes an appointment without any length, which `AppointmentsNoPattern` then deletes; and one without a time, or with one
    that is not a time, stores the year 1 (`MessageParser.cs:2267`, `EcwSIU.cs:59`). **Fixed**: the shortest length, as `importHl7Appointment` gives it; a new appointment without a time, a time that is none, a stop before the
    start and a length over 21 hours refuse the message before anything of it is stored, with the reason in the HL7 message and the log. One that is there keeps its time when the message says none (a cancellation).
34. An appointment on the schedule that starts under another one (overlaps allowed when it was made, or two programs) lost its length when Edit Appointment was saved: `TryAdjustAppointment` cut it step by step to
    five minutes, which still overlapped, and that was stored, with "Automatically shortened to fit". **Fixed**: when no length fits it keeps the one it has, stays where it is, and the schedule says so.
    One just made still goes to the pinboard.
35. Hiding a provider takes the hours ahead off the schedule without telling the other computers (Providers.cs:905). Deleting an employee leaves certifications and whoever reports to the employee naming nobody, and
    does not tell them either (Employees.cs:183, FormEmployeeSelect.cs:171). **Fixed in the API**, not in the program: `removeProvidersFromSchedule`, `deleteEmployee`.
36. Edit Appointment opened from the Chart or the patient's appointments shortens an appointment that overlaps also when it is being sent to the Unscheduled List (FormApptEdit.cs:2599), where nothing is in its way.
    **Fixed**: it keeps its length.
37. A resize on the schedule that ends at the length there was (the lower edge clicked, or dragged back) is stored as a change: a row of the appointment's history and the line "Appointment resized from the appointment module."
    (`ControlApptPanel.cs:1250`). **Fixed in the API**, not in the program: nothing changed, so nothing is written.
38. Make Appointment, from a double click on the schedule, with one of the Unscheduled List: the time the patient was asked to arrive stayed that of the old day (`FormApptsOther.cs`, MakeAppointment), for a patient whose chart has no minutes to
    arrive early. **Fixed** (`Appointments.GetAskedToArrive`): it is worked out for the new time or taken away, as when an appointment is dropped from the pinboard.
39. A blockout that is also in operatories the view does not show, of the same clinic or another, could not be dragged or resized, and through the API not edited, cut or deleted either: "This blockout was changed on
    another computer." `GetPeriodSchedule` read only the view's operatories of it, and the save compared them with all that are stored. Without the API, Cut and Delete left the others out of the Audit Trail and did not
    tell the computers that show them. **Fixed**: the schedule holds a blockout with all of its operatories; hours, which nobody changes there, keep those of the view. Copying a day or a week (`CopyBlockouts`) kept
    all of its operatories, but looked for a blockout in the way only in those of the view, so two lay on each other in one that is not shown. **Fixed**: refused as any other overlap, and the message names the
    operatory. With Replace too (owner, 2026-12-27): only the view's operatories are cleared, so one in the way outside the view stops the paste, and nothing is deleted.

## 10. Questions for the owner

**Answered (owner, 2026-12-22): as recommended**, all of them that were still open ([decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)). Questions 1 to 3 are built in the
program ([RULES-A](../port-notes/RULES-A.md)), except the kiosk's check-in: the program's kiosk takes forms only, a check-in is the API's. The text below is the question as it was asked.

1. **Planned appointments can be deleted by anyone who can open the Chart, with no log entry** (Chart:2785, 2924). Recommended: require Appointment Delete and log each one, as other deletes.
2. **Double booking rules** (bug 10): recommended: test the provider the appointment gets, against the provider's whole day, not only what the view shows. Some drops allowed today would
   be refused.
3. **Arrival has one rule**: a status set from the Confirmation List and a patient's own check-in at the kiosk also stamp the time and make the visit's group note. Recommended: yes (the
   on-arrival design left the kiosk "when the owner wants it").
4. **Appointments received from another program over HL7** need the API as well once this area is on. Recommended: keep the HL7 service, calling the API as a service account; if no practice
   uses inbound scheduling, its move can come last.

Decided here, no question: refusals and questions come before every write; one history row per operation; the program's log words are kept, corrected for the missing space; patient
names in refusals become references; clearing hours and removing planned rows get an entry; the pinboard's provider change gets a permission and an entry; last-one-wins of the day's hours becomes `If-Match`; other days refresh by event.

## 11. Tests

Keep and run against both: the appointment and schedule unit tests (`UnitTests`), `BlockoutPerms`, `BlockoutMove`, `ApptPermissionRules`, `ApptEditCheck`, the audit detail tests, FB2's
arrival tests, the Appointments windows' galleries.
Add, on the service with the program's rows as the golden answer:
- every operation of 4: rows, history, log text, signals and their order of writes, against the program's own run on a scratch database;
- each check of 3.6 with its words; each question: asked, refused, answered; nothing written before the last answer;
- `saveAppointmentEdit`: attach, detach, take from another, empty one deleted, planned links (`NextAptNum`), complete, break, unschedule, moved elsewhere, retried after a failure;
- arrival: note once by every path; two workstations dragging into one gap; a drag against an online booking (the same lock);
- schedules: day saved twice, copy over holidays, 1,250 days, clear by kind of blockout, signals for today only, the event for other days;
- the program: with the area on, any direct write of the 17 live tables fails (F0-1's list); every field maps both ways; the API away while dragging.
