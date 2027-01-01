# READS-APPT: Edit Appointment and the lists beside the schedule, read by read

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Two screens of [reading through the OpenPMS API](../specs/api-reads.md) (RD-3), before any code. Compared: everything the program reads for them today with the
[API's specification](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) of 2026-12-27. By reading only, nothing was run.

**In short, as compared** ([what is published since](#published-since)). **Edit Appointment had no operation.** `getAppointmentPeriod` with `PinnedAptNums` answered a part of it (the appointment, its lab cases, fields, codes, amounts and the patient's facts for the schedule), but not the procedures,
the communications, the balances or the requirements. The service had to add **one GET for the window** (A). With it the window opens with 1 call, and its OK needs none before and none after the save.

Lab Cases and the calendar of Schedule were compared later: [part 3](#part-3-lab-cases-and-the-calendar-of-schedule). How the lists are built is [part 4](#part-4-how-the-lists-are-built), how Edit Appointment is built [part 5](#part-5-how-edit-appointment-is-built), how Schedule is built
[part 6](#part-6-how-schedule-is-built). [Part 7](#part-7-the-windows-that-are-left) has the windows that are left.

FAE is `Forms/FormApptEdit.cs`, AE `Db Multi Table/ApptEdit.cs`, AP `Data Interface/Appointments.cs`.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `fc134d6`, 2026-12-27), compared with them; where the two differ, this section holds.

**Edit Appointment**

| | In the specification | What the program takes from it, or does |
|---|---|---|
| A1 | `getAppointmentEdit`, `GET /appointments/{AptNum}/Edit`, with the `Parts` proposed; left out, all but `Requirements`. `Appointment` has the `ETag` of `getAppointment` | sends that one as `If-Match` with `saveAppointmentEdit`, not the answer's own |
| A1, a new one | `getNewAppointmentEdit`, `GET /appointments/NewEdit` with `PatNum`, `AptStatus`, `AptDate`; `Patient.IsNewPatient` only here | |
| Rights | any of the modules a window can be opened from: Appointments, Family, Account, Treatment Plan, Chart, Imaging, Manage. More than A1 names | |
| A2, 2 | `Procedures` stand by number | sorts them as the Chart does |
| A2, 4 | `Birthdate` is masked, the age is always there (decided by the owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round)) | |
| A2, 8 | the newest 100 log entries and `HasMoreComms` | the older ones with `listCommlogs` |
| A2, 11 | `InvalidPatPlans` with `IsSubscriptionGone` | `repairInsSubPlan` where only the plan is gone |
| Beside them | `IsHL7MessageSent` | no question of its own for it: not for **Finish & Send** or **Revise**. Delete asks only when the answer says no and a message may have gone out since |
| A4 | the saves of procedures, log entries, custom fields, lab cases and requirements, `repairInsSubPlan` and `saveAppointmentEdit` name it. A new appointment's window is named by those of procedures and log entries | |
| A6 | `getProcedureEditData` has the procedure itself with its `ETag` | one call for a double click on a procedure |

**The lists**

| | In the specification | What the program takes from it, or does |
|---|---|---|
| F1 | `listConfirmations`, `GET /appointments/Confirmations`: the filters of F1, `AptNums`, `Parts=Addresses`. Patients and guarantors stand once each in `Patients` | joins the rows with `Patients` |
| F2 | `listAppointmentWorklist`, `GET /appointments/Worklist`: the filters of F2; `HasOpenRelease` with the release in the row; `HasCompletedProcedures`, `IsScheduleRestricted`. `ScheduledAs` is left out, as it would always be null | |
| F3 | `listRecallList` with `Priority=ASAP`; `NumReminders`, `CodeFrom`, `CodeTo`. A row for each recall, also when grouped ([READS-RECALLS](READS-RECALLS.md#published-since)) | |
| No time yet | `AptDateTime` is null; such a row is there only without `DateFrom` | |
| Clinics | "all" is the user's clinics and appointments without one (decided, the same day) | |
| An open list | the three are not told of a row that newly belongs in them (`NewRows`) | opening and Refresh always ask |
| F5 | `confirmAppointments` and `saveAppointmentEdit` name the confirmations; `setAppointmentsPriority`, `deleteAppointments` and `saveAppointmentEdit` the worklist; `setRecallStatuses` sets many recalls | |

**"Was merged into another patient"** (F5) is a question of its own before the appointment is made: `getPatientMergedInto` ([READS-S3](READS-S3.md#published-since)). `createRecallAppointment` does not refuse for it.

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

- **A new appointment** has no key while its window is open (AptNum 0). The same answer is needed by patient: `GET /appointments/NewEdit?PatNum=…&AptStatus=…&AptDate=…`. It has everything below except what hangs on a key:
  no lab cases, no fields' values, no e-mails, no requirements, and no `Appointment`. `AptStatus` and `AptDate` decide which procedures are listed (A2, 2). The new appointment's own values stay the program's work, as now.
  **Answered:** the day alone is asked, as `AptDate`; the time changes nothing in the list.
- **`Parts`**, as in `getFamilyModule`, so that nothing hidden is read: `Comms`, `LabCases`, `Requirements` (dental schools only), `Balances`, `EstPatientPortion`. Left out: all but `Requirements`.
- **404** when it is gone: the program says "Appointment no longer exists." as today.

**Rights.** Any of `AppointmentsModule`, `ChartModule`, `TPModule`: the window is opened from the schedule, the lists, the Chart and an active treatment plan. Today opening it asks for no permission at all; only its buttons are grey without `AppointmentEdit` or
`AppointmentCompleteEdit`, and that stays the program's. Whoever may open the window sees all of it: **the parts need no permission of their own** (`listAdjustments` asks for AccountModule and `listClaimProcs` for ClaimView, AccountModule or TPModule;
a scheduler without them sees the patient's portion today).

**Clinics.** The program sets no limit when it opens an appointment by its number, and an appointment of another clinic can be reached from the patient's appointments. Proposed: no refusal for the clinic, as `getAppointment` and `getFamilyModule` do.

### A2. What the answer must carry, and in which order

1. **`Appointment`**: the whole row (schema `Appointment`), and `CarrierName` of `InsPlan1` and `InsPlan2`. Beside it `PatInsPlan1` and `PatInsPlan2`: plan number and carrier's name of the patient's **first and second dental coverage** by `Ordinal`, medical
   plans passed over (`PatPlans.GetOrdinal`). Which pair is shown is the program's: the appointment's own for a complete or broken one or a completed patient note, otherwise the patient's (FAE 355 to 369).
   **Answered:** `ApptInsPlan1`, `ApptInsPlan2`, `PatInsPlan1` and `PatInsPlan2`, each with `PlanNum` and `CarrierName`.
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
   **Answered:** as here; the own part of a Canadian lab procedure is 0, so that ticking adds no lab fee twice.
7. **`ApptFields`**: one line for each custom field that this window shows, also those without a value: every definition except those hidden in Edit Appointment (`fielddeflink`, field type Appointment, place Edit Appointment), by `ItemOrder`, with
   `FieldName`, `ApptFieldNum` (null without a value) and `FieldValue`. Of two values of one name the lowest `ApptFieldNum` (B2). The definitions are in memory, so the stored values alone would do.
8. **`Comms`**: the patient's communications and the e-mails that belong to this appointment, oldest first; the window opens at the end of the list.
   - A log entry: `CommlogNum`, `CommDateTime`, `CommType`, `CommSource`, `Note`. Of an automated one (`Commlogs.IsAutomated`: by the type's value and the source) only the first line is shown.
   - An e-mail with this `AptNum` and this patient: `EmailMessageNum`, `MsgDateTime`, `Subject`; not one hidden here (`HideIn` has the flag ApptEdit).
   - **Order:** by date **and time**, then log entries before e-mails, then by number (B3).
   - **Size:** this is by far the largest part, because the program brings every entry of the patient with its whole text. Proposed: the newest 100, whole, and `HasMoreComms`. The program then asks for the others by itself in the background with
     `listCommlogs` (it is there, and AppointmentsModule suffices). Nothing that staff see today is lost, and most answers stay below 30 KB.
   - **Answered:** the newest 100 log entries, and **all** e-mails of the appointment: the limit counts log entries only.
9. **`LabCases`** (`LabCases.GetForApt`): by `PlannedAptNum` for a planned appointment, otherwise by `AptNum`; as in `AppointmentInPeriod` with `Instructions` and `ProvNum` beside, by number. Not the rule "planned ones that no other appointment has yet": the window shows them all.
10. **`Requirements`** (`ReqStudents.GetForAppt`): for each `ReqStudentNum`, `ProvNum`, `Descript`, `DateCompleted`; by `ProvNum`, then `Descript`.
11. **`HasInvalidPatPlans`** and which, as in `getFamilyModule`. Today opening the window **repairs** a coverage whose plan is gone (`PatPlans.Refresh`). Reading must not write: the program calls `repairInsSubPlan` when the answer says so.
12. **`Covers`**: the patient and the guarantor (their balance is on the screen).

**Not in the answer, because the lists in memory have it:** names of providers, employees, operatories, clinics, definitions, appointment types with their codes, procedure codes with their time patterns, laboratories, sites, display fields, quick-add codes, and
`ProcMultiVisits` ("in process"). `ShowAutomatedCommlog` is a preference of the user (`UserOdPrefs`).

**Not in the answer, because only Edit Procedure needs it:** subscribers, plans, benefits and the history of claim lines (steps 4 to 8 of AE's list, 6 to 9 trips). They are loaded at every opening and used only when somebody adds a procedure or opens one.
Adding goes through `createProcedures`, which works out fees and estimates itself; opening one uses `getProcedureEditData` and `getProcedure`. Select Insurance Plan asks for `getInsPlansToChoose` ([READS-INS](READS-INS.md)).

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
| Insurance: choose a plan | the family's subscribers and plans | `getInsPlansToChoose`, built ([READS-INS](READS-INS.md)) |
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

All are fixed now, in both ways to read ([V](#v-faults-of-edit-appointment-fixed-in-both-ways-to-read)).

1. B1, B2 and B3 above.
2. The history of claim lines is asked for before the plans are loaded, so each plan is read singly (AE 27 and 28 in the wrong order); after the move it is not read at all.
3. The coverage is checked without the plans that are already there, one trip for each (FAE 226).

# Part 2. The lists beside the schedule

The confirmation list, the unscheduled list, the planned tracker and the ASAP list (with its Recalls tab), opened from Lists in the Appointments module. Each stays open beside the schedule while staff work through it, reads once when it opens, again on Refresh and
after each of its own actions, and never by itself. Their budget was not measured; proposed as for a small screen: **1 call to fill, 0 after a save that brings the list back**, and the figures measured both ways before the switch.

CL is `Forms/FormConfirmList.cs`, UN `Forms/FormUnsched.cs`, PL `Forms/FormTrackNext.cs`, AS `Forms/FormASAP.cs`.

## E. What there is, and what is missing

| List | Today | In the specification | Verdict |
|---|---|---|---|
| Confirmation | 1 query over five tables (AP `GetConfirmList`) | nothing: `listAppointments` has no patient, no contact, no day of booking and no recall filter | an operation of its own |
| Unscheduled | 2: the appointments, then the names (AP `RefreshUnsched`) | `listAppointments` with `AptStatuses` and dates: no filter by site, code or either provider; no names; not only active patients | an operation for this and the next two |
| Planned | 2, the same (AP `RefreshPlannedTracker`) | the same, and nothing says "not scheduled yet" | with it |
| ASAP, appointments | 1 to 3, and the names (AP `RefreshASAP`) | `listAsapAppointments`: bare rows; `ProvNum` without the hygienist; no site, no codes | replaced by it |
| ASAP, recalls | 3 (`Recalls.GetRecallList` with isAsap, then the rows again) | `listRecallList`: no ASAP, no number of reminders, no codes, no billing type, no interval | the missing filters and fields |

**Two operations** (names proposed): `listConfirmations`, `GET /appointments/Confirmations`, and `listAppointmentWorklist`, `GET /appointments/Worklist?List=Unscheduled|Planned|Asap`. The three share their rows, filters and columns and differ in few rules (F2).

**For all of them:**

- **Rights:** `AppointmentsModule`. The windows ask for nothing beyond the module they are opened from; their actions have rights of their own, which the service checks.
- **Clinics:** `ClinicNum` left out means all, 0 the appointments without a clinic. For a user limited to clinics "all" is **all of theirs**: the service answers no others, whatever is asked. With the preference `EnterpriseApptList` the windows do not offer "All"; that stays the program's.
- **Long lists:** the unscheduled and planned lists can hold thousands of rows when no dates are set. Pages as elsewhere, 1,000 rows, in one fixed order (F4); the program draws the first and fetches the others in the background, and Select all waits for them.
- **`Covers`:** each patient of the rows, and with families grouped, or for the guarantor's contact, their guarantors.
- **An open list does not fill again by itself.** Staff work down it, call and tick; a row that leaves or moves under the pointer is worse than an old one. On an event (`appointment.*`, `patient.*` of `Covers`; for ASAP `recall.*`) the window only shows that something changed, beside Refresh.
  Rows that its own save changed come with the save's answer. This is today's behaviour, with the notice added.

## F. What the answers must carry

### F1. Confirmation list

**Filters:** `DateFrom`, `DateTo` (days, both included); `ProvNum`; `ClinicNum`; `Confirmed`; `Kind`; `IsGroupedByFamily`.

- **Which appointments:** Scheduled (and the old status ASAP, 4, while rows have it).
- **`ProvNum`:** the provider of an appointment that is not hygiene, the hygienist of one that is. Not either of the two, unlike the other lists.
- **`Kind`:** `All`; `Recall`: at least one procedure on it has a hygiene code **and** the patient has a completed procedure of any day; `NotRecall`: the contrary of that; `HygienePrescheduled`: the appointment is hygiene or has a hygiene code, **and** it was made more than
  two months before its day, or nobody knows when.
- **Order:** by time, then number. Grouped: by the time of the family's **last** appointment in the range (whatever the other filters leave out), then guarantor, then time. The program marks a family's rows itself.

**A row:** `AptNum`, `ETag`, `AptDateTime`, `DateTimeAskedToArrive`, `Confirmed`, `ProcDescript`, `Note`, `ProvNum`, `ProvHyg`, `IsHygiene`, `ClinicNum`;
**`DateTimeScheduled`**: when it was made, from the log's entry `AppointmentCreate` for it, null when there is none ("Unknown"); of several entries the first (G1);
the patient's `PatNum`, `LName`, `FName`, `Preferred`, `AgeYears`, `ClinicNum`, `PriProv`, `HmPhone`, `WkPhone`, `WirelessPhone`, `TxtMsgOk`, `Email`, `PreferConfirmMethod`, `AddrNote`, `Premed`, `MedUrgNote`;
the guarantor's `PatNum`, `FName`, `ClinicNum`, `WirelessPhone`, `TxtMsgOk`, `Email`, `PreferConfirmMethod`. The birth date is not needed, only the age.

**With `Parts=Addresses`**, for postcards and labels: address, city, state and zip of patient and guarantor, the guarantor's last name, `MiddleI`. Asked for with `AptNums` of what is selected, when staff print.

**The program:** which contact is shown (by the preferred method, or the guarantor's cell, text or e-mail when families are grouped), "Premedicate" before the medical note, colours, and the messages (`PatComm`): what they need is in the row, so the second read of the appointments before e-mails and texts
goes (CL 556, 812, 1017).

### F2. Unscheduled, planned, ASAP

**Filters for all three:** `ProvNum` (**provider or hygienist**), `SiteNum` (of the patient), `ClinicNum` (of the appointment), `CodeFrom` and `CodeTo` (procedure codes as text, both included), `DateFrom` and `DateTo`, `Order`.

| | Unscheduled | Planned | ASAP |
|---|---|---|---|
| Status | UnschedList; with `IncludeBroken` also Broken | Planned | priority ASAP; Scheduled, UnschedList, Broken, Planned, or those of `AptStatuses` |
| Left out | | one that another appointment has as `NextAptNum` | a planned one that another appointment has as `NextAptNum` |
| Patients | status Patient or Prospective | status Patient | any |
| Dates | of the appointment; without `DateTo` no end | the same | none |
| Codes | a treatment planned procedure on it (`AptNum`) with such a code, and its own date in the range too (G5) | the same by `PlannedAptNum` | any procedure on it with such a code, whatever its status |
| Order | status, name or date | status, name or date | date |

- **Without a date:** an unscheduled appointment that never had one has 0001-01-01. It is listed when `DateFrom` is empty and not otherwise, as today.
- **A row:** `AptNum`, `ETag`, `AptDateTime`, `AptStatus`, `UnschedStatus`, `ProvNum`, `ProvHyg`, `IsHygiene`, `ClinicNum`, `ProcDescript`, `Note`, `Pattern` (the ASAP list shows the length), `Priority`; the patient's `PatNum`, `LName`, `FName`, `MiddleI`, `Preferred`, `PatStatus`.
- **Before the pinboard** the program reads more today, one appointment after the other (AS 309 to 323): the patient's status, whether a planned one has a completed procedure, and whether it is on the schedule already. Proposed in the row: `PatStatus` (above), `HasCompletedProcedures`,
  `ScheduledAs` (number and status of the appointment that has it as `NextAptNum`; always null where such rows are left out), `IsScheduleRestricted` (UN 164 asks it for each).
- **The planned list with "Released" ticked** joins the releases (`listSchedulingReleases`, one call for each open state) with the list, and then reads the time of appointments that releases name, one after the other (`SchedulingReleases_GetText`). Proposed: `HasOpenRelease` as a filter, and with it in the row the
  release with the appointment's time. Then this is 1 call as well.

### F3. ASAP recalls

`listRecallList` with these filters added: `Priority`, `NumReminders` (0 to 5, or `6` for six and more), `CodeFrom` and `CodeTo` (recall types whose triggers have such a code). In the row added: `RecallInterval`, `BillingType`, `GuarantorEmail`, `ETag`. With `Priority=ASAP`:

- not scheduled; the patient's status Patient; due in the range;
- **whatever the preferences say of days since the last reminder and of the highest number of reminders;** but "disabled until" a date or a balance still counts, the balance being the family's, less the insurance estimate unless `BalancesDontSubtractIns`;
- a reminder is a log entry of the type Recall after the recall's previous date; the number is that of the different days;
- `ProvNum`: primary **or** secondary provider;
- by due date. Grouped: by the family's latest due date in the range, then guarantor.

### F4. Orders

Fixed and complete, so that a page never repeats or loses a row: by status as **the name of the definition**, then `AptDateTime`; by name: last name, first name; by date; each then by `AptNum`.

### F5. The saves

- `confirmAppointments`, `setAppointmentsPriority`, `updateRecall`, `deleteAppointments` and `saveAppointmentEdit` should offer these lists in `x-screens`, with the list's own filters. Of a list with several pages only the first comes, so there the program names none: it changes the rows it knows from the save's
  answer and asks again only on Refresh.
- **Confirming many** needs no read before it. Setting a recall to normal is one `updateRecall` for each; a list of numbers, as for appointments, would make it one.
- **"Make appointment" from an ASAP recall** (AS 504) reads the patient, their links, the family, subscribers and plans, 5 trips. `createRecallAppointment` works all that out itself; only the question "was merged into another patient" needs an answer of its own.
- **Delete with notes** (UN 183): the notes are in the rows.

**Not part of this:** e-mails, texts, labels and postcards themselves; the Confirmation List report, whose columns staff choose, goes with the reports.

## G. Verdicts for the differences

1. **An appointment with two entries "created" in the log** would stand twice in the confirmation list (the join, AP `GetConfirmList`). One row, the first entry.
2. **The order by status of the unscheduled list** goes by the number of the definition, which says nothing to staff, and with random keys is chance; the planned list goes by the name. **By the name in both** (F4).
3. **Prov in the unscheduled list** is always the dentist, also for a hygiene appointment; the planned and ASAP lists show the hygienist there. A fault: as in the other two. The program does it, the row has both.
4. **Disabled recalls are on the ASAP list.** The recall list leaves them out, the ASAP one does not, although a comment in the code says it does. Proposed: left out.
5. **The code filter's dates.** In the unscheduled and planned lists the procedure's own date must be in the range as well. The date of a planned procedure normally follows its appointment, so the rows are nearly always the same; where they differ, a row disappears only because a code was chosen. Proposed: the appointment's
   date alone decides.
6. **ASAP, statuses:** `listAsapAppointments` answers Scheduled and UnschedList by default, the program all four. The program's holds.
7. **A patient who is gone** is "UNKNOWN" in the ASAP list. The unscheduled and planned lists leave such rows out, and the code for the missing name in the unscheduled one shows a blank.

## H. What staff will see differently after the switch

For the release notes of the release that switches these screens.

**Edit Appointment**

1. "Est. Patient Portion" follows the schedule's rule all the time: ticking, adding or removing a procedure no longer changes the rule (B1).
2. Communications of one day are in the order of their time (B3). The newest 100 log entries are there first; the older ones follow by themselves a moment later (A2, 8).
3. Opening the window no longer repairs a coverage whose plan is gone. The program asks for the repair as a step of its own (B5).
   The birth date is hidden from a user without the right to see it, and where the practice hides it from everybody; the age stays (A2, 4).

**The lists**

4. The Unscheduled List by status is in the order of the status's name, no longer of its number (G2).
5. The Unscheduled List shows the hygienist as the provider of a hygiene appointment, as the other two lists do (G3).
6. With procedure codes chosen, the dates of the Unscheduled List and the Planned Appointment Tracker count for the appointment only. A row whose procedure has a date outside the range is no longer missing (G5).
7. An appointment with two entries "created" in the log stands once in the Confirmation List (G1).
8. An appointment at exactly 0:00 on the first day chosen is in the Confirmation List; until now it was left out.
9. The ASAP List leaves out recalls that are disabled, as the Recall List does (G4).

**Schedule**

10. More than 1,100 days are refused with a message; the calendar shown stays (J).
11. While the calendar or a day is on its way it says "Loading...", and without an answer why it cannot be shown; both come by themselves (X). Until then Edit Day saves nothing.

# Part 3. Lab Cases and the calendar of Schedule

Compared with the specification at `22ba9e5` (2026-12-27). FLC is `Forms/FormLabCases.cs`, FS `Forms/FormSchedule.cs`, LC and SCH `LabCases` and `Schedules` in the Data Interface. **Neither window lacks a field.** Each fills with 1 call.

## I. Lab Cases: `listLabCasesShown`

`GET /labcases/ByAppointment`. The boxes and dates of the window are its parameters; an empty first or last day is left out. `ClinicNums` is left out for "All", otherwise it is the clinics chosen.

| | Today | With the answer |
|---|---|---|
| Status | words, worked out in the query (LC `Refresh`) | the program takes the last of `DateTimeChecked`, `DateTimeRecd`, `DateTimeSent` that is set, else "Not Sent" |
| Double click | reads the lab case | `getLabCase`, as today; the four saves of a lab case name the list and bring it back |
| Go To | reads the appointment for its status | `AptStatus` is in the row |
| A planned appointment on the day after the last day chosen | is in the list: its time is midnight, and the query's end is midnight of that day (LC 46) | is not |
| More than 1,000 cases | all | pages; Print waits for the last one |

**The window's own faults, fixed with the move, each with its test:**

1. A last day that is no date is not refused, since the check looks at the first day twice (FLC, `FillGrid` and `butRefresh_Click`). The list is then empty, without a word.
2. After Edit Lab Case, the wrong row can be selected: the place in the query's table is used as the place in the grid, which has fewer rows when a clinic is chosen, and another order when staff sorted it (FLC `gridMain_CellDoubleClick`).

## J. Schedule: `getScheduleMonth`

`GET /schedules/Period` has the hours and notes; the program writes the lines and puts them into the weeks, as SCH `GetPeriod` does. Names, abbreviations and the clinic's name are in the lists in memory. The rows stand in the order in which the lines are written.

| | Today | With the answer |
|---|---|---|
| Nobody and no notes chosen | an empty calendar without a question to the database | the same, without a call |
| More than 1,100 days | asked for whatever its length | the program refuses the range before it asks, with a message |
| Clear Week, Paste, Repeat | the calendar is read again | comes with the answer of the save: `clearSchedules` and `copySchedules` name the calendar |
| "Only in the clinic's operatories" | also for a block without operatories, by its provider's operatories | the same (`InClinicOnly`) |

Copy, Paste and Clear send days and people, never rows: that the answer has no numbers of the blocks and no `ETag` is enough. A day that is opened has its own read.

# Part 4. How the lists are built

Built: the Confirmation List, the Unscheduled List, the Planned Appointment Tracker, the ASAP List (both tabs) and Lab Cases; Schedule is [part 6](#part-6-how-schedule-is-built). All of it is off until its release, as every
screen of [reading through the OpenPMS API](../specs/api-reads.md): `ApiRouting.AreasReadInThisBuild` is empty.

## K. The parts

| Part | Where | What it does |
|---|---|---|
| The question | `Api/ApiListQuestion.cs` | an operation with its filters. The same question again costs no call |
| The answers | `Api/Appointments/AppointmentLists.cs` | makes the questions, and of each answer what the window drew before: appointments, or the same table |
| The window | `UI/ApiListWindow.cs` | one for each grid: asks in the background, covers the grid with "Loading..." or the reason why there is no list, keeps the rows chosen and the place |
| The screen | `Api/ApiScreen.cs`, `Api/ApiScreenRefresh.cs` | as for the schedule and the Family page, with two additions (L, M) |

Each window draws its grid with one method, whether the rows come from the database or from the API; the words of a column (status of a lab case, whom to contact) are made in one place for both.

## L. An open list only says that something changed

An event of the list's `x-changed-by` with a number above the list's changes the title of the grid, once: "Unscheduled List - something changed at 10:42 AM; Refresh shows it". The same where nobody can say what changed: events were lost, or the API has another series. No row moves, and nothing is asked.
The title is as before when the list is drawn anew.

- **Refresh** reads in any case, as an opening: "Loading..." when it takes long, the reason when there is no answer.
- **While a list is on its way nothing of it goes out:** Print, and the reports, labels, postcards, e-mails and texts of the Confirmation List, say that the list is still loading (`SayIfLoading`). The
  Recall List, the Billing List and the Schedule window do the same, and the history in Insurance Claims says that it is not shown yet.
- **A save made in the window** brings the list with its answer (F5), and it is drawn when the window has done with the rows it works on. Several saves in a loop bring it once.
- **Another filter** is another question: nothing stays chosen, and the list starts at its top.
- A list that could not be loaded is asked for again until it is there: nobody works with it yet.

## M. Lists in pages

All pages are asked for before the list is drawn, so that Select all, Print and the messages have every row. The number of the list is that of its first page: what changed while the others came is told like any other change. A save's answer that has only the first page is not used; the list is asked for.

## N. What is asked when it is needed

- **Confirmation List, e-mails, texts, postcards and labels:** the chosen appointments are read again, all in one call (`AptNums`), also when the list is seconds old. A message with a time that somebody changed since is worse than the call.
- **A recall of the ASAP List** is read whole before it is opened or set to normal; one that is gone is said to be.
- **Before the pinboard** the windows ask as they did (F2): the list on the screen can be old, so its `PatStatus` and `HasCompletedProcedures` do not decide what is allowed.

## O. Faults of the program, fixed in both ways to read

What was a fault of the windows or of their queries is fixed now, not at the switch, each with a test that fails without it: 4 to 9 of [H](#h-what-staff-will-see-differently-after-the-switch), the three of [Lab Cases](#part-3-lab-cases-and-the-calendar-of-schedule) (the planned appointment of the day after is the third), and
one more: after Edit Appointment from the Unscheduled or the ASAP List the row at the same place was selected, not the same appointment. The next click then worked on another patient.

## P. Tests

`AppointmentListsTests` opens each window twice over the same rows, from a scratch database and from the stand-in of the API, and compares every cell; it holds what each window asks, the notice, Refresh, a save's list, pages, and the faults of O. `ApiScreenRefreshTests` has the rules of L.

# Part 5. How Edit Appointment is built

Built, and off until its release like the lists. The window is the same one in both ways to read: what is drawn, and how, is one piece of code; only where the rows come from differs.

## Q. The parts

| Part | Where | What it does |
|---|---|---|
| The question and the answer | `Api/Appointments/AppointmentEditReads.cs` | `getAppointmentEdit`, or `getNewAppointmentEdit` for one that nothing has stored; the answer becomes the rows and tables that `ApptEdit.GetLoadData` makes from the database |
| The window | `Forms/FormApptEdit.Reads.cs` | asks when it opens, fills when the answer is there, takes a save's answer, and reads what only some buttons need |
| The coverage | `ApptEdit.GetCoverage` | the family, the plans, the benefits and the history of claim lines: not in the answer, read once before a procedure is added or opened |
| Beside the program | `BesideProgramWindows.ShowApptEdit` | with the patient known by the caller, nothing is asked before the window's own question |

## R. Opening

1. The window is there at once, empty: a cover over all of it, "Loading..." after a moment. Save, the grids and the keyboard cannot reach what is under it. The draft of the schedule's own facts (C) is not drawn: it would be there for a tenth of a second.
2. With the answer it is filled as from the database, then uncovered. An appointment type can be asked for then, as before.
3. **No answer:** "The appointment cannot be shown now.", the reason, and that Open PMS keeps trying. It fills by itself. An appointment that is gone is said to be, and the window closes.
4. **Closed before the answer:** nothing was changed, nothing is asked; a new appointment is taken back.
5. Log entries older than the newest 100 follow in the background. A coverage whose plan is gone is repaired by its own call, once.

## S. While it is open

- **A change elsewhere** moves nothing: somebody is typing. It is remembered, and before Save the window then reads the appointment to see whether it still stands where it stood. Without such news that read is left out: Save sends the version of the appointment that the window shows, and is refused when it is no
  longer the stored one.
- **A save made from the window** (a procedure, a log entry, a custom field, a lab case, a requirement) brings the window with its answer. Procedures, amounts, communications, fields, lab cases and the patient's rows are taken; what is typed, chosen or ticked stays. It is taken when the button's work is done, never in
  the middle of it. Procedures that were added or removed are in the grid at once. Removing sends the versions that the answer brought (`AppointmentEditData.DictProcedureETags`) and reads nothing before, as the Chart does;
  when one is no longer the stored one, the procedures are read and compared, and a change that does not matter to removing them does not stop it (`ProcedureSaves.WithETagsShown`).
- The version for Save moves on only when nothing but the procedures' description changed. Any other change of the appointment is somebody else's, and Save is told.

## T. Save

Nothing is read before it and nothing after it. What only the database knows is left to `saveAppointmentEdit`, which asks or refuses: a procedure that is on another appointment, the patient's specialty and restrictions, a changed insurance plan, frequencies, a provider without fees, completed procedures. What is typed is
checked in the window as before: the times, the providers, the status, the required procedures.

## U. What reads more

A new procedure (its button, or the quick list), a double click on a procedure and an appointment type that adds procedures need the coverage: one step, once for a window. Breaking an appointment, and messages to another program (HL7), need the whole row of the patient.

## V. Faults of Edit Appointment, fixed in both ways to read

Each has a test that fails without it: 1 to 3 of [B](#b-verdicts-for-the-differences), 2 and 3 of [D](#d-our-faults-which-go-with-the-move), and an error after "Appointment no longer exists.": the window that then closes had
no timer to take away.

## W. Tests

`AppointmentEditTests` opens the window from a scratch database and from the stand-in of the API and compares every control, row and selection, for a stored appointment and a new one; it holds that opening is one call and closing none, the window before and without an answer, a save's answer beside what is typed, a change
elsewhere, the older communications, a birth date that is left out, and the faults of V.

# Part 6. How Schedule is built

Built, and off until its release like the lists: the calendar of Schedule, Edit Day and Edit Schedule, which open from it. The buttons that save (Clear, Paste, Repeat, Edit Day's Save, Edit Schedule's OK) went through the API before.

## X. The parts

| Part | Where | What it does |
|---|---|---|
| The calendar's question | `ScheduleCalendarQuestion` in `Api/Appointments/ScheduleReads.cs` | the days and whose hours and notes: `getScheduleMonth`. Nobody and no notes chosen: an empty calendar without a question. More than 1,100 days: refused before a question |
| The lines | `Schedules.MakePeriodTable` | writes the calendar's lines, whether the rows come from the database or from the API (`SchedulePeriodRow`) |
| Schedule | `Forms/FormSchedule.Reads.cs` | asks as the lists do ([L](#l-an-open-list-only-says-that-something-changed)). Clear, Paste, Repeat and Edit Schedule bring the calendar with their answer |
| Edit Day | `Forms/FormScheduleDayEdit.Reads.cs` | reads a day with `getScheduleDay` and saves it with the version that it shows: Save asks nothing first, and a day that somebody else changed is not saved. The answer of the save is the day itself |

**Without an answer** Edit Day covers what it would show, says why, and asks again until the day is there; nothing can be saved until then.

## Y. Faults of Schedule, fixed in both ways to read

Each has a test that fails without it.

1. Two employees with the same first name, two providers with the same abbreviation or the same place in the list shared a line in the calendar, or their lines were torn apart. The lines go by the person now. Edit Day's list mixed the hours of two providers at the same place in the same way.
2. The day that was chosen is lost when today is not among the days shown, or when the weekend is shown or hidden.
3. Opening Schedule chose the first day by itself, and read the calendar twice.
4. Resizing the window forgot the day or week that was copied.
5. Days saved with **Back** or **Forward** in Edit Day were not in the calendar when the window was then closed without Save.
6. Edit Schedule showed the clinic of the main window for a note or holiday of another clinic, and stored it so.

## Z. What the windows ask, and the trial

`ApiRouting.GetReadOperationIds(ApiArea.Appointments)` names every operation that the windows of parts 1 to 6 and the schedule itself read. `ReadAreaTests.ReadOperations_OfAppointments_AreThoseOfTheCode` finds them in the code of each window that has a way through the API, and in the parts that make the calls: a new
question fails it until it is in the list.

The trial has a read for each of them (`tests/ApiTrialTests/Reads/AppointmentWindowReads.cs`): Edit Appointment by each status, with lab cases and for a new appointment; each list by two filters and more; the recalls of the ASAP List; Lab Cases; the calendar and a day. For the four users of the trial, in the way of the
window: what it shows, not the rows as they are stored.

`ScheduleWindowTests` opens the three windows twice over the same rows, from a scratch database and from the stand-in of the API, and compares them; it holds what is asked and when, both notices, the saves, and the faults of Y.

# Part 7. The windows that are left

Compared on 2026-12-29 with the specification of the eighth client. What each window reads today, and what it needs so that it opens with **one call**, as the others do.

**Not by rows.** Each of these windows could be put together from `getAppointment`, `listAppointments`, `getPatient` and others. That would be 4 to 9 trips one after the other, and refusals: `listAppointments` needs AppointmentsModule, and Edit Task and the letters open Other Appointments
for people who do not have it.

## a. Edit Lab Case

Opened from Lab Cases, Edit Appointment, the Chart, the active treatment plan and a dictated order.

| Read today | In `getLabCaseWhole` | Missing |
|---|---|---|
| the lab case, by whoever opens the window | yes, with its `ETag` | |
| its products (Glidewell) | yes | the product's name of the vendor's list, which the API leaves as it is |
| the patient's name | | `Patient`: `PatNum`, `LName`, `FName`, `MiddleI`, `Preferred`; null when the patient is gone: then the window only shows and deletes |
| its appointment and its planned one | | `Appointment` and `PlannedAppointment`: `AptNum`, `AptStatus`, `AptDateTime`, `ProcDescript`; null when it is gone |
| whether there is a lab slip (`Sheets.GetLabSlip`) | | `LabSlipSheetNum`: the sheet of type LabSlip of this patient, not deleted, whose parameter `LabCaseNum` is this one; of several the lowest number |
| what was sent to Glidewell (`GlidewellMsgs.GetForLabCase`), the accounts | | a part of `getLabCaseEdit`, only when the program link is on: the lab case's row, and the accounts without their keys. Until it is there, these two are read from the database; with the link off nothing of Glidewell is read |
| laboratories, turnaround times | | no: `listLaboratories`, `listLabTurnarounds`, read already ([READS-SETUP](READS-SETUP.md)) |

**Built on `getLabCaseEdit`, `GET /labcases/{LabCaseNum}/Edit`**, with the lab case as `getLabCaseWhole` has it and the four parts above. `saveLabCase` and `deleteLabCase` take its `ETag`: the read before each goes. Rights as `getLabCaseWhole`. A new lab case is a draft of the program:
its patient is the one shown, so nothing is asked. The window reads by the number (`LabCaseNumToRead`), the laboratories in the same wait, and a laboratory's turnaround times when it is chosen. The version that was shown goes with the save; only when it is no longer the stored one is the lab case read and compared, as before.
A lab slip that was deleted meanwhile is said, and no longer opened. `saveLabCase`'s answer needs no more than today; `deleteLabCase` refuses one with a slip or one that was sent to Glidewell, as now. Delete and the
Cancel of a new lab case both use it, and neither reads `glidewellmsg` before: a new one that was sent stays after Cancel, without a message, as in the database's way.

## b. Lab Cases, after the list

| What | Today | With the API |
|---|---|---|
| Double click | reads the lab case (`LabCases.GetOne`), then the window reads the rest | the window asks by number (a) |
| After the edit | the list | the save brings it, built ([part 4](#part-4-how-the-lists-are-built)) |
| "Go to Appointment" | the appointment, once here and once more by the main window, then the patient | the row has the number, the status and the time; `PatNum` is in the answer too. The main window needs `PatNum` and the day, both from the row: no question |

**Built.** The table of Lab Cases has the patient (`PatNum`) in both ways to read.

A fault, fixed in both ways to read: **going to an appointment that was deleted meanwhile stopped with an error.** It is said, and the list is read again (`LabCases_GoToAnAppointmentThatIsGone_SaysSo`).

## c. Lab Cases of an appointment, and the choice of one (FormLabCaseSelect)

**Built.** `listLabCases` has all three questions: by `AptNum`, by `PlannedAptNum`, and by `PatNum`, of which the program shows those without an appointment, and for a planned appointment those without a planned one either. The generated filter has `AptNum` alone, since no index serves the others; a patient has few lab
cases, so `LabCaseReads` has a filter of its own. The laboratories' names come with the same wait. Without an answer the window says why and closes: empty, it would say that there is no lab case. Edit Appointment gives the window the patient it has read, whose provider a new lab case gets. The rights of the list are
the Appointments, Chart and Treatment Plan modules'; Edit Appointment opens with any module.

## d. Other Appointments (FormApptsOther), and the patient's appointments on the dashboard (DashApptGrid)

| Read today | How often |
|---|---|
| the family, its recalls, which of them were merged into another patient | at opening, and after each change |
| every appointment of the patient (`GetApptOthersForPat`), the planned ones again (`GetRefreshedPlannedAppts`), the procedures of the planned ones | at opening, for each box, after each change |
| the tasks that are open for these appointments (only from Edit Task) | at opening |
| before each button: whether the appointment is still there; restrictions; whether the patient was merged; any completed procedure; unscheduled appointments | 1 to 4 for each click |

**Asked for: `getPatientAppointments`, `GET /patients/{PatNum}/AppointmentsShown`:**

- `Items`, every appointment of the patient but an unscheduled one without a date that was never given one (the program's rule: `AptDateTime` before 1880 and status UnschedList), by `AptDateTime`, then `AptNum`: `AptNum`, `ETag`, `AptStatus`, `AptDateTime`, `Pattern`, `ProvNum`, `ProvHyg`, `ClinicNum`, `Op`,
  `NextAptNum`, `ItemOrderPlanned`, `ProcDescript`, `Note`, `IsHygiene`, `HasOpenTask`; of a planned one `ProcNums` with the status of each, for the word that says it is done.
- `Patient`: names, `PatStatus`, `ApptModNote`, `PlannedIsDone`, `AskToArriveEarly`, `PriProv`, `ClinicNum`, `DateFirstVisit`, `HasCompletedProcedures`, `IsScheduleRestricted`, `MergedIntoPatNums` with the name and status of each.
- `Family`, without those merged into another: `PatNum`, names, `Position`, age, `Gender`, and of the recall for prophylaxis or perio `DateDue`, `DateScheduled`, `IsDisabled`; `FamFinUrgNote` of the guarantor.
- Right: any module, as `getAppointmentEdit`: the window shows less than that one.
- Changed by: `appointment.*`, `procedure.*`, `recall.*`, `patient.*`, `patrestriction.*` by patient, `task.*` when `HasOpenTask` was asked for.

**Built for the window** and for what asks before it: Make Appt, Make Recall, Family Recall and a double click on the schedule (`ControlAppt.Reads.cs`) take the restriction, the merged patients, the unscheduled appointments and whether any is outstanding from the one answer and hand it to the window (`FormApptsOther.Reads.cs`). It needs three members
more, asked for: `SecProv` of the patient, `UnschedStatus` of an appointment, and `Undated`, the unscheduled ones that never had a date, which the program does not list but asks about. A family's recalls go by `createFamilyRecallAppointments` in one save. Two faults, fixed in both ways to read: the box in which one of several unscheduled
appointments is picked showed the number of the status, and the appointment chosen in the list was not chosen any more after it was drawn again. Left: the whole patient is read when the main window changes to the patient into whom this one was merged. The dashboard's grid is built with the dashboard; `AppointmentsOfPatient` has the question and
the answer for it.

Every save from this window names it as its screen. With it no button asks first: the refusals are the saves' own, and the unscheduled ones are in the list. The same answer fills the dashboard's grid.

## e. The search for an opening (FormApptSearchAdvanced, and the search beside the schedule)

`ApptSearch` brings the hours, blockouts and appointments of the whole range at once, two years by default, and goes through them day by day until it has enough. That is the server's work. **Asked for: `searchAppointmentOpenings`**, a read by POST: `AptNum` (its length and pattern), `DateFrom`, `DateTo`, `ProvNums`, `BlockoutTypes`, `ClinicNums` or `ApptViewNum`, `StartsBefore`, `StartsAfter`, `MaxResults`.
Answer: `DateTimeAvail`, `ProvNum`, `OperatoryNum`, `BlockoutType`. It follows the program's own rules ([the note on it](P262-APPT.md) has those for several blockout types), the preference `AppointmentSearchBehavior` among them. They are not to be guessed: `tests/P262ApptTests/OpeningCases.json` has 233 made-up cases with their openings in order, most questions by both values of the preference, and
`OpeningCasesTests` runs them against the program. The service can run the same file. How holidays, a provider who is busy elsewhere, the appointment's own time and the types of blockouts count was decided on 2026-12-29 ([BUGS-APPTS](BUGS-APPTS.md) 46 to 50). Beside the schedule the types are those of the appointment's own type (`ByAppointmentType`); there is one
row for a day, the first in any of these types.

## f. What needs nothing new

- **Edit Blockout. Built.** The operatories are those of the schedule, which holds each blockout with all of them since [BUGS-APPTS](BUGS-APPTS.md) 39; the save is refused when they were changed elsewhere. The day's blockouts are no longer read before the save: it refuses an overlap, or asks `BlockoutReplace`, and the
  window asks it in its own words. Paste and a blockout that is dragged: [part 8](#part-8-the-schedule-and-edit-appointment-what-a-click-still-read).
- **FormApptProcs** is opened from nowhere, and its own comment says so. It is kept as it is; nothing is routed for it.
- **AppointmentL:** breaking, unscheduling, the pinboard and planned appointments go through the API's saves, which ask what the program asks. **Built:** what was prepaid for an appointment, for the broken procedure's window: `getAppointmentEdit` with `Parts=Prepaid`, asked only where it is not given back; without an answer nothing is broken. "Prevent changes to completed appointments" is not looked up before a save: the save refuses it (`completed_procedures`). The specialty is asked for by the save (`specialty`, or `specialty_conflict`); the question before it is left where the program saves by itself. Whether the patient is restricted or was
  merged, when a planned appointment is made from the Chart or a treatment plan, is in the answer of d, asked once. Left: the restriction alone (`PatRestrictions.IsRestricted`), which the lists and the schedule look up before something is moved.

## The order

1. The filter of c, and with it FormLabCaseSelect; Edit Blockout (f). No new operation. Built.
2. `getLabCaseEdit`: a and b. Built.
3. `getPatientAppointments`: d, and the merged patients of AppointmentL. Built.
4. `searchAppointmentOpenings`: e. Built in both windows (`AppointmentOpeningFinder`, `ApptSearchL`): a long search goes on by itself from the day after the last one that was looked at, under a window that says so; Cancel keeps what was found.

# Part 8. The schedule and Edit Appointment: what a click still read

| What | With the API |
|---|---|
| Paste Blockout, a blockout dragged or resized | looked for among the blockouts that are drawn, with the messages as before; one that the schedule does not show, and the appointments in the way, the save asks about. A blockout that was changed meanwhile is refused by its save |
| a double click, and the end of a resize, in a blockout on which nothing may be scheduled | by the blockouts that are drawn; the save checks again |
| the patient's picture in the bubble | `PictureDocNum` of the day's answer, then `getDocumentThumbnail` in the background: the bubble is drawn again with it, and the mouse never waits for a picture |
| CareCredit's amount | `PatientPortion` of the day's answer |
| whether it is a recall appointment (only with "Do not allow recall appointments on the Unscheduled List") | `IsRecallAppointment` of the day and of the window |
| the reminders beside the schedule | whose inbox, whether it is unread and the notes come with the tasks |
| L5 and B5 in Edit Appointment | `IsLingualClassV` of the window's procedures |
| the Task button of Edit Appointment | the tasks of the appointment, as Tasks for Appointment reads them; without an answer no second task is started |
| Quick Add, and the procedures of an appointment type | the code, the tooth, and the provider and clinic that the window shows are sent; the fee and the rest are the API's to fill in ([one way for every window](READS-TP.md#the-buttons), which says when it may be switched on). No coverage and no fee is read |
| Add | `lookupFee` says the fee that Edit Procedure shows before anything is stored; the coverage is read by that window, and what was used of the benefits only when the window of an estimate is opened |
| the turnaround times of Edit Lab Case | the holidays of all days up to the due date in one question (the schedule's rows that are nobody's), not one for each day |
| Copy Appointment Structure | a new unscheduled appointment through the save of Edit Appointment |
| Make Appointment for a recall of the ASAP List | the patient and into whom they were merged with one question (`getPatientAppointments`), which needs no Family module; it was three, and the recall and the coverage again |
| what stands beside the schedule before its first answer | the lab cases and the production goal are empty: the database was asked for them |
