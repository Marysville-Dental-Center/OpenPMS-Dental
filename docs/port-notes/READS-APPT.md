# READS-APPT: Edit Appointment and the lists beside the schedule, read by read

Two screens of [reading through the OpenPMS API](../specs/api-reads.md) (RD-3), before any code. Compared: everything the program reads for them today with the
[API's specification](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) of 2026-12-27. By reading only, nothing was run.

**Edit Appointment has no operation yet.** `getAppointmentPeriod` with `PinnedAptNums` answers a part of it (the appointment, its lab cases, fields, codes, amounts and the patient's facts for the schedule), but not the procedures,
the communications, the balances or the requirements. The service has to add **one GET for the window** (A). With it the window opens with 1 call, and its OK needs none before and none after the save.

FAE is `Forms/FormApptEdit.cs`, AE `Db Multi Table/ApptEdit.cs`, AP `Data Interface/Appointments.cs`.

# Part 1. Edit Appointment

| | Today | Goal ([1.1](../specs/api-reads.md)) |
|---|---|---|
| Opens | 26 trips the first time, then 21; 144 ms by cable, 188 to 207 by Wi-Fi | 1 call, 140 / 160 ms |
| Closed without saving | 1 trip | 0 calls |
| OK, until the schedule is right | 19 trips after the save; 224 / 559 ms | 0 calls after the save, 100 / 100 ms after its answer |

The service's own part: at most 60 ms in 95 of 100.

## A. For the API

### A1. The operation

**`getAppointmentEdit`, `GET /appointments/{AptNum}/Edit`** (names proposed), with the `ETag` of `getAppointment` for the appointment itself, so that `saveAppointmentEdit` can send it as `If-Match` without another read.

- **A new appointment** has no key while its window is open (AptNum 0). The same answer is needed by patient: `GET /appointments/NewEdit?PatNum=…&AptStatus=…&AptDateTime=…`. It has everything below except what hangs on a key:
  no lab cases, no fields' values, no e-mails, no requirements, and no `Appointment`. `AptStatus` and `AptDateTime` decide which procedures are listed (A2, 2). The new appointment's own values stay the program's work, as now.
- **`Parts`**, as in `getFamilyModule`, so that nothing hidden is read: `Comms`, `LabCases`, `Requirements` (dental schools only), `Balances`, `EstPatientPortion`. Left out: all but `Requirements`.
- **404** when it is gone: the program says "Appointment no longer exists." as today.

**Rights.** Any of `AppointmentsModule`, `ChartModule`, `TPModule`: the window is opened from the schedule, the lists, the Chart and an active treatment plan. Today opening it asks for no permission at all; only its buttons are grey without `AppointmentEdit` or
`AppointmentCompleteEdit`, and that stays the program's. Whoever may open the window sees all of it: **the parts need no permission of their own** (`listAdjustments` asks for AccountModule and `listClaimProcs` for ClaimView, AccountModule or TPModule;
a scheduler without them sees the patient's portion today).

**Clinics.** The program sets no limit when it opens an appointment by its number, and an appointment of another clinic can be reached from the patient's appointments. Proposed: no refusal for the clinic, as `getAppointment` and `getFamilyModule` do.

### A2. What the answer must carry, and in which order

1. **`Appointment`**: the whole row (schema `Appointment`), and `CarrierName` of `InsPlan1` and `InsPlan2`. Beside it `PatInsPlan1` and `PatInsPlan2`: plan number and carrier's name of the patient's **first and second dental coverage** by `Ordinal`, medical
   plans passed over (`PatPlans.GetOrdinal`). Which pair is shown is the program's: the appointment's own for a complete or broken one or a completed patient note, otherwise the patient's (FAE 355 to 369).
2. **`Procedures`** (`Procedures.GetProcsForApptEdit`), whole rows of schema `Procedure`, never deleted ones. A procedure of the patient is listed when one of these holds:
   - it is treatment planned, on whatever appointment;
   - it is attached to this appointment, whatever its status: `PlannedAptNum` for a planned one, `AptNum` for every other; for a new one none;
   - the appointment is Scheduled, Complete or Broken, and the procedure is complete, on the appointment's **date** and on no appointment (`AptNum` 0).

   With each: its **newest note** (of several in the same second, the one with the highest number), with `UserNum` and whether it is signed. The text is shown in the list's tooltip and passed on to Edit Procedure.
   **Order:** by `ProcedureLogic.SortProcedures`, the rule of the Chart's and the plan's lists. The program can sort itself; then by `ProcNum`.
3. **`OtherAppointments`** (`AP.GetAppointmentsForProcs`): every other appointment that one of these procedures is on (`AptNum` or `PlannedAptNum`), by `AptDateTime`, then `AptNum`. Needed only: `AptNum`, `AptStatus`, `AptDateTime`, `NextAptNum`, `ProcDescript`, and
   how many procedures each has. Used for the column that says where a procedure is, for "this planned appointment is attached to a completed one", and for the question before a procedure is taken from another.
4. **`Patient`**: `PatNum`, `LName`, `FName`, `MiddleI`, `Preferred`, `Birthdate`, `HmPhone`, `WkPhone`, `WirelessPhone`, `TxtMsgOk`, `Email`, `CreditType`, `BillingType`, `AddrNote`, `SiteNum`, `PriProv`, `SecProv`, `ClinicNum`, `Guarantor`, `PatStatus`,
   `AskToArriveEarly`, `Position` and `Gender` (for the salutation in texts). **Masks as in `getFamilyModule`:** `Birthdate` left out without `PatientDOBView` or with `PatientDOBMasked`, with the age beside it.
   Of the family nothing else is needed: the program loads all its rows and uses the patient, and the guarantor for an HL7 message that the service now sends.
5. **`Balances`**: `EstBalance` of the patient ("Total Balance") and the guarantor's `BalTotal` less `InsEst` ("Family Balance"). As stored; reading works out no aging.
6. **`PatientPortion`** for the appointment as stored, **by the rule of `AppointmentInPeriod.PatientPortion`** (AP `GetEstPatientPortion`: the schedule's own code). And for each of `Procedures` its own part, `PatientPortion`, by the same rule, **not cut off at 0**:
   the window adds up those that are ticked and cuts off the sum. See B1.
7. **`ApptFields`**: one line for each custom field that this window shows, also those without a value: every definition except those hidden in Edit Appointment (`fielddeflink`, field type Appointment, place Edit Appointment), by `ItemOrder`, with
   `FieldName`, `ApptFieldNum` (null without a value) and `FieldValue`. Of two values of one name the lowest `ApptFieldNum` (B2). The definitions are in memory, so the stored values alone would do.
8. **`Comms`**: the patient's communications and the e-mails that belong to this appointment, oldest first; the window opens at the end of the list.
   - A log entry: `CommlogNum`, `CommDateTime`, `CommType`, `CommSource`, `Note`. Of an automated one (`Commlogs.IsAutomated`: by the type's value and the source) only the first line is shown.
   - An e-mail with this `AptNum` and this patient: `EmailMessageNum`, `MsgDateTime`, `Subject`; not one hidden here (`HideIn` has the flag ApptEdit).
   - **Order:** by date **and time**, then log entries before e-mails, then by number (B3).
   - **Size:** this is by far the largest part, because the program brings every entry of the patient with its whole text. Proposed: the newest 100, whole, and `HasMoreComms`. The program then asks for the others by itself in the background with
     `listCommlogs` (it is there, and AppointmentsModule suffices). Nothing that staff see today is lost, and most answers stay below 30 KB.
9. **`LabCases`** (`LabCases.GetForApt`): by `PlannedAptNum` for a planned appointment, otherwise by `AptNum`; as in `AppointmentInPeriod` with `Instructions` and `ProvNum` beside, by number. Not the rule "planned ones that no other appointment has yet": the window shows them all.
10. **`Requirements`** (`ReqStudents.GetForAppt`): for each `ReqStudentNum`, `ProvNum`, `Descript`, `DateCompleted`; by `ProvNum`, then `Descript`.
11. **`HasInvalidPatPlans`** and which, as in `getFamilyModule`. Today opening the window **repairs** a coverage whose plan is gone (`PatPlans.Refresh`). Reading must not write: the program calls `repairInsSubPlan` when the answer says so.
12. **`Covers`**: the patient and the guarantor (their balance is on the screen).

**Not in the answer, because the lists in memory have it:** names of providers, employees, operatories, clinics, definitions, appointment types with their codes, procedure codes with their time patterns, laboratories, sites, display fields, quick-add codes, and
`ProcMultiVisits` ("in process"). `ShowAutomatedCommlog` is a preference of the user (`UserOdPrefs`).

**Not in the answer, because only Edit Procedure needs it:** subscribers, plans, benefits and the history of claim lines (steps 4 to 8 of AE's list, 6 to 9 trips). They are loaded at every opening and used only when somebody adds a procedure or opens one.
Adding goes through `createProcedures`, which works out fees and estimates itself; opening one uses `getProcedureEditData` and `getProcedure`. The windows for choosing a plan ask for `getFamilyModuleInsurance`.

### A3. `x-changed-by`

- By `PatNum`: `appointment.*`, `apptfield.*`, `procedure.*`, `procnote.*`, `claimproc.*`, `adjustment.*`, `claim.*`, `patplan.*`, `inssub.*`, `discountplansub.*`, `patient.*` (with `patient.balances_updated` of the guarantor), `commlog.*`, `emailmessage.*`, `labcase.*`,
  `reqstudent.*`, `system.screens_changed`. The same point as A1 of [READS-S2](READS-S2.md): claimproc, adjustment, patplan, inssub and commlog events need permissions that a scheduler may lack.
- By All: `insplan.*`, `carrier.*`, `apptfielddef.*` (a rename rewrites the values' names), `fielddeflink.*`. Also: Rights; Preferences `PatientDOBMasked`, `LanguageAndRegion` (lab fees in Canada).
- **An open window never fills again by itself while somebody has typed in it** ([4.1](../specs/api-reads.md), rule 4). The program shows only that the appointment was changed elsewhere, as its own rule says today: time, operatory or status.

### A4. The window as the screen of a save

`getAppointmentEdit` in `x-screens` of the saves that are made while the window stays open: `createProcedures`, `deleteProcedures`, `deleteProcedure`, `saveProcedure`, `completeProcedure`; `createCommlog` and the other saves of log entries; the saves of a custom field; the saves
of a lab case; `updateReqStudent`; `saveAppointmentEdit` with `IsDraft`, whose answer `AppointmentPlaced` has only the appointment. Each brings the list and the amounts back in the same call; today each is followed by 1 to 4 reads.

**What is ticked and typed stays the program's:** it takes the new rows and keeps its own selection.

OK itself names `getAppointmentPeriod`, as is specified. A window opened from the Chart, a plan or a list needs its own screen after it: `saveAppointmentEdit` should offer those too as they come (the Chart's, the lists' of part 2).

### A5. Before OK

Today the program reads the appointment again, its procedures, all procedures of the patient, the specialty, restrictions, recalls, coverages, frequencies and, with another provider, fees: 10 to 25 trips. **`saveAppointmentEdit` makes every one of these checks and asks every
one of these questions itself** (its description). So the program sends at once and shows what comes back; none of them needs an operation.

Two are answered by the window's answer at no cost and may stay on the spot, before the call: "at least one procedure" and the type's required codes. On 412 the program reads once, compares time, operatory and status as today
(`Logic/ApptEditCheck.cs`), and sends again when only something else changed (B2 of READS-S2).

### A6. Later, one call each, only when asked for

| In the window | Read today | Operation |
|---|---|---|
| Double click on a procedure | the procedure, its estimates, plans | `getProcedure`, `getProcedureEditData`; both in one answer would save a trip |
| Double click on a log entry, an e-mail | the row | the row's own GET; then the window as the save's screen |
| Custom field | the value again, then all | nothing: the answer has it |
| Lab: choose another case | the patient's cases without an appointment | `listLabCases` by `PatNum` |
| Insurance: choose a plan | the family's subscribers and plans | `getFamilyModuleInsurance` |
| Tasks | tasks of this appointment | `listTasks` with `KeyNum` and `ObjectType` (it has both) |
| Audit trail | security log of five types by `AptNum` | the audit trail's own operation, `ViewAppointmentAuditTrail` |
| Remove: which appointments would be left empty | 2 to 3 trips | `OtherAppointments` has the numbers; `deleteProcedures` asks |
| Text message | the patient's contact rows | item 4 has them |

Predetermination states, payer history, scheduling releases, the visit summary and Record Visit stay calls of their own, in the background, as they are.

## B. Verdicts for the differences

1. **Two rules for one amount.** "Est. Patient Portion" is filled at opening by the schedule's rule (discount plan and discounts of treatment planned procedures off, never below 0, Canadian lab fees with it). As soon as a procedure is ticked, added or removed the window works it out by
   another (`ClaimProcs.GetPatPortion`): no discount, no discount plan, no lab fees, and it may go below 0. The amount jumps although nothing changed that matters. **A fault: the schedule's rule holds, at opening and afterwards.** With the part of each procedure in the answer the
   program only adds up.
2. **Two values of one custom field.** The program takes whichever row the database gives first. The specification's Family screen says "the first"; the same here, by number.
3. **The order of communications of one day.** The program sorts by the date alone, although it reads them by time: two entries of one day can stand in any order, and e-mails anywhere among them. **By time.**
4. **An appointment without a clinic, of another clinic, or of a deleted patient** is answered, as today.
5. **Reading does not write:** the repair of a coverage at opening becomes a call of its own (A2, 11).
6. **"Complete, on that day and on no appointment"** goes by the date of the appointment **as stored**. When staff open a window for a new one, by the date asked for. A planned one and a patient note have no such rows.

## C. The program does it

- Every word, colour and column; the title; which pair of plans is shown; the tooltip of a note; the time bar; the sum of fees of what is ticked; the length by codes and provider (`CalculatePattern`, from the lists in memory); the appointment type's colour and codes.
- Closing without a change asks nothing. Today's one trip there is the signal and the recalls; both are the service's.
- The window opens at once with its frame and Save grey, and fills when the answer is there ([5.3](../specs/api-reads.md)). The schedule already has the appointment, the patient's name, codes and lab cases: they can be drawn before the answer, never saved from.

## D. Our faults, which go with the move

1. B1, B2 and B3 above.
2. The history of claim lines is asked for before the plans are loaded, so each plan is read singly (AE 27 and 28 in the wrong order); after the move it is not read at all.
3. The coverage is checked without the plans that are already there, one trip for each (FAE 226).
