# READS-CHART: the Chart and the windows opened from it, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What the Chart module, Edit Procedure, Group Note and Perio show today, and what one answer of the service must carry for each of them, for the package of the clinical screens (RD-5) of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure).
It came with version 1.0, as all reading through the API.

## The build

**The steps, in order**

| | What | State |
|---|---|---|
| 1 | The Chart module: progress notes, tooth chart, planned appointments, the treatment plan part, patient information, and what is only asked for when shown (ortho chart, pictures) | built: `ControlChart.Reads.cs`, `ChartModuleReads.cs`, `ChartModuleRows.cs` |
| 2 | Edit Procedure and Group Note (sections 2 and 3) | built: `FormProcEdit.Reads.cs`, `ProcedureEditReads.cs`; `FormProcGroup.Reads.cs`, `GroupNoteReads.cs` |
| 3 | Perio (section 4) | built: `FormPerio.Reads.cs`, `PerioReads.cs` |

**How step 1 works.** One call for a change of patient. The answer becomes the lists that the module had from the database, so the grids, the tooth chart and the menus are drawn by the code that drew them before.
- A box or a tab that hides something asks nothing. One that shows what is not here yet, and the box "Audit" both ways, is one more call, and no second opening of the record.
- Another patient draws the whole module. An event or the answer of a save draws what is shown again and keeps the selected rows, the scroll place, the day of the ortho slider and a note being typed. While a window or a note row is open the answer waits.
- Older notes come by further calls when the view or the search needs them. The title of the list says so until all are here, and printing asks first.
- Whatever the menu's commands do is as before; what they save goes the way of [MA-ROUTE-CHART](MA-ROUTE-CHART.md).
- Several marked procedures are deleted with the `ETag` that each row of the answer has, so none is read once more. Rows without one are read first. When one was changed or deleted since, the service deletes nothing, and the program does it as before: it reads each, leaves out those that are gone and deletes the rest.

**How the windows of steps 2 and 3 work.** A window opens at once, covered by "Loading...", asks one question and is then filled by the code that filled it before. Without an answer it says so and keeps trying; a record that is gone is said, and the window closes.
- **Edit Procedure:** later answers bring payments, adjustments, referrals and coverage. What is typed, the fee and the note stay. A new procedure asks nothing. The fees, the histories and the whole patient are read only when a command needs them.
- **Group Note:** one answer, and no other: the save finds a newer note by itself (Procedure Note Merge). The signatures are checked in the program, over the date, the date of entry, the signer, the note and the numbers of the links (`ProcGroupItemNums`). Without these numbers the answer is refused, so that a good signature never shows as invalid. A day is in the short date of the computer: one signed on a computer with another short date shows as invalid, as before, and the service, which is told the short date when a session opens (`LogFormat`), finds the same.
- **Perio:** the window keeps its exams itself. Another exam, a copy or a save asks nothing more. What somebody else charted shows by itself, but not while readings or a note are typed that are not saved: then the next save or click brings it. The worn microphone's Perio button starts once the exams of the window that it opened are there; after 20 seconds it says that it did not, since a microphone must not open long after the press. The button pressed again, or the window closed, ends that wait.

**The Chart just chosen, and what needs it at once.** The worn microphone's Perio, Observations and Treatment, and a dictated exam opened from My Dictations, go to the Chart of a patient and act there. They wait until it is shown
(`DictationHost.Chart.cs`), 20 seconds at most, and only for that patient: when somebody goes on to another patient or module, nothing starts, and that is said. A pop-up of the patient is closed first. The same button pressed again
ends the wait. Add to List says that the Chart is still loading, and the dictation stays in its window.

**A new treatment plan's type** depends on whether the patient has a discount plan. Edit Treatment Plan finds it itself, both ways: from `HasDiscountPlan` of `getTreatPlanEdit`, or from the database. New TP of the Chart and of the Treatment Plan module only opens the window.

**Edit Procedure from the other screens:** the Account (its list and the service date view), the Treatment Plan module and Edit Appointment give the window only the procedure's number, as the Chart does, and what was used of the benefits when an estimate's window asks for it. From the last two it gets the patient's whole row by one question to the database, since their answers have not every column that the fees need.

**Missing in the specification:** what the electronic prescribing service counts (1.7), by design.

**From the common parts:** `ApiScreen` (loading, events, `ETag`), the row adapter, `ApiSaveScope`, the masks and pop-ups of Family. New there: `IApiScreenAsked.IsSameOpening`, for another part or view of the same patient, which is no second opening; `CoveredWindowReads`, a window that opens covered and is filled once.

**What differs when it is switched on**

| Difference | Why |
|---|---|
| With "Treatment Plans" checked, bringing the plans in step is one more call after the module is shown | reading writes nothing (E4) |
| The patient's older notes follow a moment later when there are more than the first page holds | the page of 1.2 |
| An archived patient is refused by the service, and the Chart is empty at once | B4 of Family |
| Edit Procedure, Group Note and Perio say "Loading..." until the answer is there | they no longer hold up the program |
| Perio: after somebody else's change the exam shown stays selected; before, the last one was selected | nobody loses their place |

**Compared:** the program at `179659993` (`ChartModules`, `PatientData`, `ControlChart` with its parts, `FormProcEdit`, `FormProcGroup`, `FormPerio` and the data methods they call) with the specification of OpenPMS-Dental-API as it stood on 2026-12-27.
By reading only: nothing was run, the service's code was not read, and the sizes are estimates.

**Verdicts:** *BUG* the program is wrong today; *OWNER* somebody has to choose; *CLOSE (API)* the service adds or changes something; *CLOSE (program)* the program does.

## Published since

The sections below say what was needed when both were compared. This is what the specification says since (main at `fc134d6`, 2026-12-27), compared with them; where the two differ, this section holds.

| | In the specification | What the program takes from it, or does |
|---|---|---|
| A1 to A4 | `getChartModule`, `GET /chartmodules/{PatNum}`. Without `Parts` it has `ProgressNotes`, `ToothChart`, `PlannedAppts`, `Appointments` and `Ortho`; the others by name | asks for the parts that its display fields, boxes and dashboard need |
| 1.2, the pages | all procedures always; of the other rows and the notes' texts the newest 1,000, counted back by whole days. The older come with `NotesBefore`, which takes `NotesNext` of the answer before. A text still to come has `IsNoteLeftOut`, one cut at 30,000 characters `IsNoteCut` | puts two answers together only when `Openpms-As-Of` is the same or no event in between concerns the screen, otherwise asks from the start |
| 1.2, the boxes | `Audit` and `SuperFamilyCommlogs` are questions; the family's commlogs are always there. Commlogs of the texting link are left out unless its property shows them in the Chart | hides the rest by itself |
| 1.6, broken appointments | deleted ones are not counted, whatever the notes show | |
| Rights | `ChartModule` for everything in it; an archived patient is refused with 403 `patient_archived`; masks as in Family | |
| Reading writes nothing | planned appointments have places without a gap, as answered and not as stored; the plans are not brought in step | |
| A6, A12 | the saves of what the Chart shows name it, `synchronizeTreatPlans` too | brings the plans in step first, with the screen in its answer |
| A7 | `system.screens_changed` for what a user's rights hide | |
| A8 | `getProcedureEditData`, `GET /procedurelogs/{ProcNum}/EditData`: the procedure with its `ETag`, the newest note, `MultiVisit`, `SubstitutionLinks`, `LabProcedures`, `PrimaryTeeth`, `BodySite`, `Materials`, `InvalidPatPlans`; also with `AppointmentsModule` | one call. The fee is always in the answer; the program hides it by `ProcEditShowFee`, in this window only |
| A9 | `previewClaimEstimates` answers `ScheduledFee`, for one procedure | no fees of its own |
| A10 | `getProcedureGroupNote`, `GET /procedurelogs/{ProcNum}/GroupNote`: both signatures, each with whether it still holds. The save that makes a note can answer with it (`$Saved`) | |
| A11 | `getPerioChart`, `GET /patients/{PatNum}/PerioChart`: all exams with their readings, without those of -1; `MissingTeeth`, `ImplantTeeth`, `CrownTeeth`. The five saves of exams name it | |
| A13 | the release stands in the row of its planned appointment | |

**Still missing:** what the electronic prescribing service counts (1.7) is no part of the answer, by design; the specification has nothing for it yet. Until then the program asks as today.

## 1. The Chart module

### 1.1 In short

**When compared, the specification had no operation for this screen.** It had four pieces, none enough: `getChartProgressNotes` (rows without what the grid, the tooth chart and the menus need), `getChartPlannedAppts`, `getChartPatientInfo` (words instead of facts) and `getChartHealthHistory`.
What was needed is one operation like `getFamilyModule`: **`getChartModule`** (`/chartmodules/{PatNum}`), permission `ChartModule`, with `Parts`, `x-changed-by`, `Covers`, `ETags`, `ServerDateTime`, an `ETag`, and the line in the audit trail written by the service. One call; the budget is 115 ms on the cable and 160 ms on Wi-Fi, 60 ms of it the service's.

| Part | What | Asked for when |
|---|---|---|
| always | the patient and the family (as `getFamilyModule` answers them, with its masks), `Covers`, `ETags` | |
| `ProgressNotes` | the rows of the notes, 1.2 | always |
| `ToothChart` | tooth marks and drawings, 1.3 | always |
| `PlannedAppts` | 1.4 | always |
| `Appointments` | the patient's appointments, as rows. The menus, Record Visit and the dashboard use them | always |
| `PatientNote`, `Insurance`, `Benefits`, `PatFields`, `PatRestrictions`, `Referrals`, `PayorType`, `SuperFamilyHead`, `Discharge`, `Specialty`, `Tobacco` | 1.6; the first eight as in `getFamilyModule` | by the display fields of the patient information, and for the dashboard |
| `Allergies`, `Problems`, `Medications` | 1.6 | by the display fields |
| `TreatPlans` | 1.5 | "Treatment Plans" is checked |
| `Ortho` | hardware, ortho cases' links; with `OrthoChart` its rows and cells | hardware always, `OrthoChart` when "Show Ortho" is checked |
| `Images` | documents and mounts, without the pictures | the pictures' tab is visible |
| `Buttons` | the user's quick buttons (`procbuttonquick`), or a list of `getReferenceData` | once a session |
| `PopUps` | as in `getFamilyModule` | another patient |

**What is not in it:** adjustments, payment splits, claim procedures, claim history and substitution links. The program loads them with every patient, only to decide what a menu item may do and to estimate a procedure that is charted; the service does both itself since the saves go through it. In their place each procedure carries six small facts (1.2, "for the menus").

### 1.2 The progress notes

**One list of rows, each with its kind and its key.** `ObjectType` has nine kinds today; `Questionnaire` (`formpat`), `ChartLetter` (a document) and, for the prescription monitoring log, the `RxType` are missing.

**For every row:** kind, key, `PatNum` (whose row it is: commlogs, tasks, sheets and forms of other members and clones are shown with their names), date and time, provider, clinic, user, note, signature state.

| Kind | Which rows | Facts beyond those of every row | Today in the specification |
|---|---|---|---|
| Procedure | all of the patient; a deleted one only in audit mode, or when it is locked (shown as "invalid") | `CodeNum`, `ProcStatus` with TPi, `ProcDate`, `ProcTime`, `ProcTimeEnd`, `DateTP`, `DateEntryC`, `ToothNum`, `ToothRange`, `Surf`, `IsLingualClassV`, `Dx`, `Priority` and `Prognosis` (definitions), `ProcFee`, `UnitQty`, `BaseUnits`, `ProcNumLab`, `IsLocked`, `HideGraphics`, `IsHL7Sent`, `AptNum`, and the time of that appointment when it is scheduled, broken or complete; `PlannedAptNum` | `Description`, `Dx` and `ProcCode` as text, `Amount`; the rest is missing |
| — its note | the newest by `EntryDateTime`, then `ProcNoteNum`; in audit mode all of them, newest first | of each: number, time, user, text, whether signed, second user, whether signed by them | `Note`, `IsSigned`, `UserNum`; no second signature, no versions as rows |
| — group note | the procedures attached to it (`procgroupitem`) | their numbers | missing |
| — several visits | `procmultivisit` of the patient | group, status; a procedure in process shows "In Process" | missing |
| Appointment | all of the patient, with planned ones and notes to the patient | `AptStatus`, `ProcDescript`, `Pattern` (the length), `NextAptNum`, note | `Description`, `Length`; no status |
| Commlog | the patient's; of the family, and of the super family, when these boxes are checked. Without the entries of the texting link when its property hides them in the Chart | `CommType` (its colour), `CommSource`, end time, first name (last name without one) | no type, no person |
| Task | on a patient of the family, or on an appointment of one of them | finished or not, list with its path, description, all notes with user and time in order, number of attachments, first name | `Description` and `Note` as text |
| E-mail | the patient's, without acknowledgements | subject, sent or received, `HideIn`, `HtmlType`, text (1.9) | no subject, `HideIn` or type |
| Lab case | those with a laboratory | laboratory (name and phone), created, sent, received, checked, due, instructions | text |
| Prescription | the patient's, with the log entries of the monitoring programs | drug, quantity, pharmacy, `RxType`, `Notes`, time for a log entry | text |
| Sheet | not lab slips and prescriptions; deleted ones in audit mode only; with patient clones on, those of the clones too | description, type, `DocNum`, whether deleted, signed: none, part or all of the signature boxes | `IsSigned` yes or no |
| eForm | as sheets | description, `Status`, the same three states | as sheets |
| Questionnaire | all | | missing |
| Chart letter | the current ones; in audit mode old versions and deleted ones | status, description, signed | missing |

**For the menus** (delete, change status, group, lab fee; `CanDeleteRow`, `ProcStatusChange`), of each procedure: `HasAdjustments`, `HasPaySplits`, `PreauthClaimNums`, `IsOnClaim`, `IsOnOrthoCase`. They only hide or grey an item; the save checks for itself.

**The order** is part of the answer, since the pages depend on it: by day; within a day appointments, procedures, then commlogs and tasks together by time, e-mails, lab cases, prescriptions, sheets, chart letters.
Procedures of a day by `ProcedureLogic.CompareProcedures` (status, priority by the order of the definitions, tooth, code). A Canadian lab fee follows its procedure; a group note follows the last procedure attached to it. The program sorts with an unstable sort: equal rows change places from one refresh to the next. **The key decides last**, in both.
The program puts the rows in order itself, so that an entry that comes with an event has its place without a second call. The order of the answer matters for what is on a page.

**The pages:** *all* procedures, always, without paging: the tooth chart is drawn from them, and so are the order of group notes, "In Process" and the number of broken appointments. Of the other kinds and of the texts the newest 1,000 rows, then the rest behind the open screen (`Next`). A procedure whose text is not there yet says so (`IsNoteLeftOut`).

**The boxes of the chart view** (treatment planned, completed, notes, e-mails...) no longer ask: **the answer has every kind, and the program hides.** Today each box, each view and each pause while searching reads all of it again. Three things stay a question of their own: `Audit`, the super family's commlogs, and Show Ortho.

### 1.3 The tooth chart

- **The rows** are the procedures of 1.2: code, tooth, range, surfaces, status, `HideGraphics`, lingual Class V, and `DateTP`, `DateEntryC` and `ProcDate` for the date slider (`ToothChartPainter.GetChartModuleRows`). Colours come from the procedure code and the definitions, in the program.
- **Tooth marks** (`toothinitial`): all of the patient, whole rows: number, tooth, kind, movement, the drawing's points, its colour and text. By number; the program names no order.
- **Ortho hardware:** all exams, by date, kind and tooth; the wire's or elastic's specification by number.
- **Worked out in the program:** what the slider's date hides, the missing teeth that an extraction not reached yet brings back, the text below the teeth.

### 1.4 The planned appointments

Of each: `AptNum`, place, `Pattern`, note, `ProcDescript`, the procedures on it (number and status), and the appointment made from it: number, status, date and time. When several are linked, the one with the lowest `AptStatus`. By `ItemOrderPlanned`, then `AptNum`.

- The service has almost all of it (`getChartPlannedAppts`); missing are the statuses of the procedures, from which the program makes "(Completed)", "(Today's)" and "(Some Procs Complete)". Its `ProcDescript` must be the plain text without these words.
- **Reading does not write:** the program numbers the places anew while it reads. The service answers them without a gap and leaves the rows alone.
- **The Scheduling column** asks the service for the releases of the patient and then the database once a line. Its facts belong into the row: release number, status, and what the program shows of it.
- The table is also part of the notes' rows today, since `GetPlannedApt` looks into what `GetProgNotes` left behind in a static field. That ends.

### 1.5 The treatment plan part

Only with "Treatment Plans" checked: the plans that are active or inactive (number, status, heading, note), with the numbers of their procedures and each one's priority on that plan. The procedures are those of 1.2, so nothing else is read; today they are read again three times, and once for each surface procedure (1.10).

**Bringing the plans in step** (`TreatPlans.AuditPlans`) writes, and runs today after the notes were read, so a status it changes shows only at the next refresh. As with the Treatment Plan module: the save that does it, naming this screen; one call, right the first time. Colours, names and the order by priority stay in the program.

### 1.6 The patient information

The program words it (`FillPtInfo`), so the answer has facts. `getChartPatientInfo` answers finished words of thirteen fields and is not used.

| Field | Facts |
|---|---|
| Age, birth date, gender, city, billing type, providers, first visit, admit date, ask to arrive early, credit type, pronoun | the patient's row and `MemberFacts`; the birth date masked, 1.8 |
| Medical urgent note, summary, service notes, treatment, premedication | `PatientNote`, the patient |
| Allergies, problems | the active ones: number of the definition, reaction or note; the definition's name comes with it (their lists are not among those of `getReferenceData`) |
| Medications | those without an end, or whose end is today or later: number, name, generic name, the patient's note and after it the generic's own notes (`medication.Notes`); an order from electronic prescribing without a number by its own text |
| Primary, secondary insurance | carrier's name, whether pending, by the plan's own ordinal |
| Broken appointments | a number: the procedures D9986 whose status is not deleted (a locked one that was made invalid does not count; today it does, D6), or the adjustments of the type set, when the practice has no such code |
| Payor type | the last by its start, also one that begins later: code and description |
| Tobacco use | the last three assessments at most, newest first: description of the code, date, remark; only while the EHR features are shown |
| Referred from, restrictions, patient fields, discharge date, specialty, super family's head | as `getFamilyModule` has them |

### 1.7 What else loads with the module

| | Today | Then |
|---|---|---|
| Chart views, display fields | lists in memory | `getReferenceData`, as they are |
| The user's setting for automated commlogs | a question for each patient | with the user's settings at sign-in |
| Quick buttons | a question for each patient | once; see `Buttons` |
| Images' tab | documents and mounts, whole rows; the small pictures behind the screen | number, category, description, date, kind, file name, orientation, and which are part of a mount. Small pictures stay a read of their own |
| Perio | nothing: the module shows nothing of it, the window reads for itself | the same |
| The dashboard | gets the module's data (`PatientDashboardDataEventArgs`) | the same, from the parts; what only the dashboard shows is asked for only while one is open |
| Electronic prescriptions | counts of refill requests, consents and new prescriptions, asked by the workstation from the prescribing service, at most every two minutes | not part of the answer: no screen waits for another company's server. Proposed: the service asks, and an event brings the new number, so its keys never come to a workstation (Q4) |
| Record Visit, consent forms, bridges | today's appointments; lists in memory | from `Appointments`; as they are |
| The folder of the patient's images | may write its name into the patient's row | as decided for Family: no new version of the answer by it |

### 1.8 Rights

- **The Chart asks for `ChartModule` and nothing else**, for all rows: e-mails, tasks, commlogs and prescriptions show to everybody who may open it. The service keeps that; no part is refused. `MedicalInfoViewed` is no right that anybody can be given, only a kind of line in the audit trail, and must not be asked for.
- **The birth date** is masked for a user without `PatientDOBView` and for everybody by `PatientDOBMasked`; the program asks both here. Showing it is `showPatientField`. No social security number is on this screen, but the patient's row of today carries it: masked as in Family.
- **An archived patient** without `ArchivedPatientSelect` is refused by the service (403 `patient_archived`), and the opening is entered. A deleted one: the program says so and shows nobody; the service answers, with the status.
- **Clinics:** all rows of the patient, whatever their clinic.
- **Menus** ask for their own rights (`ProcComplCreate`, `ProcDelete`, `RxCreate`, `RxEdit`, `AppointmentMove` and so on) and hide; the saves check.
- **The audit trail:** one line `ChartModule` when another patient is opened, none for a refresh.

### 1.9 Only when asked for

| | |
|---|---|
| Old versions of a note, deleted procedures, old chart letters | with `Audit=true` (a chart view can be in audit mode from the start), and in Edit Procedure |
| Signatures themselves, and the text they are checked against | never in the answer; the window of the note reads them. The ortho chart checks each row's signature while it draws: with `OrthoChart` the signatures come along |
| The text of an e-mail | up to 30,000 characters, the grid's own limit, with a mark that it goes on; of an HTML e-mail only the text, of a raw one none, as the grid shows it |
| The fields of sheets and eForms, attachments of tasks, pictures | when opened |
| Searching | stays in the program over the rows it has. While older pages are still coming, the search says so and goes on when they are there |

### 1.10 What makes it old

`By: PatNum` counts by `Covers`: the patient; with the family's commlogs and tasks its members; with the super family's box its members; with clones on, those.

| Changed by | |
|---|---|
| the patient's records | `patient.*`, `patientnote.*`, `procedure.*`, `procnote.*`, `procgroupitem.*`, `procmultivisit.*`, `toothinitial.*`, `appointment.*`, `commlog.*`, `task.*`, `tasknote.*`, `taskattachment.*`, `emailmessage.*`, `labcase.*`, `rxpat.*`, `sheet.*`, `eform.*`, `formpat.*`, `document.*`, `mount.*`, `treatplan.*`, `treatplanattach.*`, `ortho*`, `allergy.*`, `disease.*`, `medicationpat.*`, `patfield.*`, `patrestriction.*`, `payortype.*`, `refattache.*`, `patplan.*`, `inssub.*`, `ehrpatient.*`, `ehrmeasureevent.*`, `popup.*`, `patientlink.*`; `adjustment.*` only where broken appointments are counted by them |
| lists, for all | `definition.*`, `procedurecode.*`, `chartview.*`, `displayfield.*`, `provider.*`, `patfielddef.*`, `referral.*`, `laboratory.*`, `tasklist.*`, `allergydef.*`, `diseasedef.*`, `medication.*`, `insplan.*`, `carrier.*`, `benefit.*`, `deflink.*` |
| also | the date (ages, medications that end, the colours of today), rights, and the preferences `PatientDOBMasked`, `BrokenAppointmentAdjustmentType`, `ShowFeaturePatientClone`, `ShowFeatureSuperfamilies` |

Four kinds do not reach a user who has only the Chart: `appointment.*` (needs `AppointmentsModule`), `document.*` and `mount.*` (`ImagingModule`), `treatplanattach.*` (`TPModule`). For them `system.screens_changed`, as in Family. An event says *that* something changed; the program asks once more with its `ETag`, half a second after the last of several.

**Saves that bring the screen** (`Openpms-Screen`): those of procedures (4.2 of the design), and of notes, group notes, tooth marks, planned appointments, commlogs, lab cases, prescriptions, sheets, eForms, plans, allergies, problems, medications, patient notes. None named this screen when compared; [now they do](#published-since).

### 1.11 Sizes

A patient of 20 years, estimated: 400 procedures with 300 notes, 90 appointments, 200 commlogs, 120 e-mails, 40 sheets and forms, 20 prescriptions, 15 lab cases, 10 tasks: about 900 rows.

| | Rows | Before compression | Compressed, about an eighth |
|---|---|---|---|
| procedures, facts only | 400 | 160 KB | 20 KB |
| their newest notes, 400 characters each | 300 | 120 KB | 35 KB (text packs less well) |
| the other kinds with their texts | 500 | 200 KB, and e-mails up to 250 KB | 90 KB |
| tooth marks, 10 drawings of 300 points | 40 | 30 KB | 8 KB |
| all other parts | 150 | 80 KB | 12 KB |
| **together** | | **0.6 to 0.85 MB** | **about 170 KB: 14 ms at 100 Mbit/s, 34 ms at 40** |

So it fits into the budget only with compression, without empty fields, and with the e-mails' limit. Old note versions, signatures and whole e-mails would double it. A patient of an orthodontist or with thousands of rows is served by the pages. To be measured with made-up patients of this size before the operation is written to the end.

### 1.12 Slow today, or read twice

48 trips for another patient ([SPEED](SPEED.md)).

- **All again, for nothing new:** each box of the chart view, each change of view and each pause while searching reads the notes, the planned appointments and the group items once more.
- **Twice or more:** the family (three times), the merge links and clones, the planned appointments (three questions), the procedures (notes, module, plans, and once for each plan chosen).
- **For each row:** lingual Class V in the plan's list, two questions for a surface procedure (`ProcLingualClassVs.SurfToDisplay`), though the whole patient's set is read already; a line of the Scheduling column.
- **More than is shown:** every version of every note outside audit mode; whole e-mails; the money rows for the menus.
- **While the window waits:** all of it.

## 2. Edit Procedure

Opened from the Chart, the Treatment Plan, the Account and Edit Appointment. Today about 25 questions, counted in the code. `getProcedureEditData` and `getProcedure` answer most of it, in two calls; the rest would take several more.
**One call:** `getProcedureEditData` also carries the procedure itself and what is marked "missing" below. Design 1.1 has no budget for this window; proposed: that of Edit Appointment, 140 ms on the cable and 160 ms on Wi-Fi.

| What the window shows or works out | Read today | The answer | |
|---|---|---|---|
| The procedure, 60 fields | the caller (`Procedures.GetOneProc`), some with a row that is minutes old | the row, with its `ETag` for the save | in `getProcedure`; put it in |
| Its note: read only here since notes are typed in group notes; who wrote it; whether it is signed; the newest note's number for the merge question | with the procedure, and once more (`NoteMerge_Load`) | newest note: number, time, text, users, signed or not | missing |
| The note's signature | read and filled into a box that is never visible (`MakeNoteReadOnly`) | nothing | the program stops asking |
| Whether it is one of several visits, and in process | `ProcMultiVisits.IsProcInProcess`, from the database | group and state | missing |
| Coverage: plans, subscriptions, benefits, estimates | `ProcEdit.GetLoadData` | as today | there |
| Codes replaced by a plan (`substitutionlink`) | `SubstitutionLinks.GetAllForPlans` | for the plans in the answer | missing |
| Fees for a changed code, provider or clinic | all fees of the code for **every** provider of the clinic (`FillFees`) | nothing: the changed code asks `previewClaimEstimates`, which knows fee and estimates | the program stops asking, once the fee comes from there too |
| Used and pending benefits | the caller's lists (`ClaimProcHists`), and of the treatment planned procedures before this one (`GetTpForPats`, `RefreshForTP`: three to four questions before the window opens) | nothing: the preview's `History` and `Cumulative` | the program stops asking |
| Claims and pre-authorizations it is on | all claims of the patient | only its own | there |
| Payments, adjustments | its splits and payments; **all** adjustments of the patient, of which it shows its own | its own | there |
| The referral, the ortho case's link | as answered | | there |
| The case's fee schedule when it is linked | asked at Save | asked at Save | |
| Canadian lab fees of it | `Procedures.GetCanadianLabFees` | the lab procedures: number, code, fee, status | missing |
| Teeth shown as primary | tooth marks, unless the caller had them | the marks of the kind "primary" | missing |
| Body site, ordering provider or referral, site | one question for a SNOMED code; lists in memory | the code's description | missing |
| Materials used, with an implant's lot | three questions, also where inventory was never used | number of rows, the lot's text; nothing while the feature is off | missing |

- **Order:** plans by `Ordinal`; estimates by `LineNumber`, then number (the program names none for one procedure); claims by date of service; adjustments by date; payments by date; the first referral by `ItemOrder` is the one shown. The key last, everywhere.
- **Worked out in the program:** pri/sec/med, the words of the states, the discount of a completed procedure (the sum of the adjustments of the discount's type), what is grey. **By the service:** every estimate.
- **Rights.** The window opens for `ChartModule`, `TPModule` or `AccountModule`; `AppointmentsModule` is missing, though Edit Appointment opens it. `ProcEditShowFee` hides the fee and the tax (Q2). `ProcTPEditFee`, `ProcComplCreate`, `ProcDelete`, `AdjustmentEdit`, `InsWriteOffEdit` and the ortho link make things grey; the saves check them. The patient's other money is not in the answer.
- **Reading does not write.** Today the window repairs a coverage whose plan is gone (`PatPlans.IsPatPlanListValid`, two questions for each coverage). As in Family: the answer names it, `repairInsSubPlan` repairs.
- **What makes it old:** `procedure.*`, `procnote.*`, `procmultivisit.*`, `claimproc.*`, `claim.*`, `paysplit.*`, `payment.*`, `adjustment.*`, `refattache.*`, `orthoproclink.*`, `patplan.*`, `inssub.*`, `benefit.*`, `insplan.*`, `substitutionlink.*`. An open window is not filled anew while somebody types in it: it says that something changed, and the save's `If-Match` decides.
- **Covers:** the patient; the members of the family by their subscriptions.
- **Size:** 15 to 30 KB before compression, whatever the patient's history, once claims and adjustments are its own.
- **Only when asked for:** older versions of the note (`listProcNotes`), the history of a claim, the materials' list, the windows behind the buttons.
- **During and after:** the window asks for the time of the server at "Now" and for the estimates again after each window it opened (`FillIns`). The save answers them, or this operation is asked once more.

## 3. Group Note

The caller reads the group note, its links, and **each attached procedure by itself** (`ControlChart.OpenProgNotesRow`); the window then reads the patient, the family, the newest note, the links once more, the display fields from the database, and "In Process" for each procedure. With 6 procedures about 20 questions.
**One operation was missing:** `getProcedureGroupNote` (`/procedurelogs/{ProcNum}/GroupNote`; `ChartModule`), with an `ETag` for `updateProcedureGroupNote`. `listProcedureGroupNotes` answers all of the patient's, without what is marked:

| | Fields | |
|---|---|---|
| The group note | number, `PatNum`, date, date of entry, provider, clinic, appointment, status, `IsLocked` | status, date of entry and appointment missing |
| Its newest note | number, time, text, both users, both signed or not | there |
| The attached procedures, by number | number, date, tooth, surfaces with `IsLingualClassV`, code, status, in process, provider, fee, and whether they are locked | numbers only |
| **The signatures** | both, with whether they came from a pad of the encrypting kind, and **whether each still holds** | missing |

- **Signatures.** The window checks each signature against a text made of the note, its date, its user and its procedures, and shows it only when it fits. That text is the service's as well (it makes it for `getProcedureNoteSignatureKey`), so it can say `IsValid`. The picture of the signature is needed here, unlike in the Chart.
- **Order:** the attached procedures by number; the signature's text depends on it.
- **Rights:** `ChartModule` to see it. Who may change the text (`ProcCompleteNote`, or `ProcDelete` when only planned work is attached), the date, the provider and the procedures, and a note that another person signed (`GroupNoteEditSigned`), is worked out in the program from the statuses and dates above, and checked by the save. No part is hidden.
- **What makes it old:** `procedure.*`, `procnote.*`, `procgroupitem.*`, `procmultivisit.*` by patient. An open window with typed text is never filled anew; the merge question at Save is the answer to somebody else's note.
- **Size:** 5 to 20 KB with two signatures.
- **Only when asked for:** older versions; the patient's procedures for "Add" (`FormSheetProcSelect` reads all of them: the Chart's rows serve it).
- **Making one:** `createProcedureGroupNote` should answer the same as this read, so the window opens from the save's answer without another call.

## 4. Perio

Read by `FormPerio` when it opens: the tooth marks (missing teeth), all exams, **all readings of all exams**, two or three settings of the user, all procedures of the patient (implants), the skipped teeth of the last exam: about 9 questions. After Add, Copy, Delete and a change of exam that saved something, exams and readings are read again.
The service has `listPerioExams` (exams only) and `getPerioExamWhole` (one exam with its readings, 1 call an exam). **Missing then: one call for the window:** `getPerioChart` (`/patients/{PatNum}/PerioChart`; `ChartModule`).

| | |
|---|---|
| Exams | all: number, date, provider, note, `DateTMeasureEdit`, `ETag` (for `savePerioExam` and the note's save). By date, then number; the last one is selected |
| Readings | of **all** exams, in the short form `PerioReading` has: probing and bleeding are drawn for six exams, but in the other rows (mobility, furcation, margin, MGJ) the value of any earlier exam shows in grey where the later ones have none. With "Show previous exams" off the program needs only the selected one; it still gets all, since staff click from exam to exam |
| Skipped teeth | for each exam |
| Missing teeth | the numbers, or the marks "missing" and "hidden" |
| Implants and crowns | the teeth with an implant that is not hidden, and those with a crown, from completed and existing procedures (`PerioMeasures.IsImplantTooth`, `FormPerioGraphical`) |
| The user's settings, the limits for red, the colours | with the sign-in and the lists in memory |

- **Worked out in the program:** CAL, attached gingiva, indexes, counts, what is red.
- **Rights:** `ChartModule` to see it. `PerioEdit` with its date, and `PerioEditCopy`, for changes; the saves check. The birth date on the printed page follows the masks (D13).
- **What makes it old:** `perioexam.*`, `periomeasure.*`, `toothinitial.*`, `procedure.*`, by patient. While somebody charts, nothing is filled anew: `savePerioExam` answers 412 when the exam was changed elsewhere, and the program saves the readings as a new exam (`createPerioExam`).
- **Size:** two exams a year for 20 years, 32 teeth with four rows each: 5,000 readings, 550 KB before compression. Almost all of it is the same field names, so about 40 KB compressed; without values of -1. It must not be paged: the grey values need the old exams.
- **Budget:** proposed 60 ms on the cable and 90 ms on Wi-Fi.
- **A save answers the exam with its new `ETag`,** and after Add, Copy and Delete the list of exams; the readings of the others stay as they are.
- **The Chart** shows nothing of Perio. The perio picture of Edit Claim and the graphical chart use the same answer.

## 5. What the service has to add

Most important first.

| | What | For |
|---|---|---|
| A1 | **`getChartModule`** with the parts of 1.1 | the Chart |
| A2 | Rows as facts instead of words, and all kinds: questionnaires, chart letters, `RxType`, statuses, both signers, three states of a signed form | 1.2 |
| A3 | All procedures without a page, the rest newest first; the order of 1.2 with the key last | 1.2, 1.3 |
| A4 | The five facts for the menus, so that no money rows are sent | 1.2 |
| A5 | The compression of answers (planned in RD-0): the Chart does not fit into its budget without it | 1.11 |
| A6 | Saves that name the Chart (`x-screens`) and bring it; none does yet | 1.10 |
| A7 | Events: `system.screens_changed` for the Chart's four kinds that need another module's right; `sheet.*`, `eform.*`, `commlog.*`, `task.*` count for the patient whose row it is, so `Covers` has the family, super family and clones by the boxes | 1.10 |
| A8 | `getProcedureEditData`: the procedure with its `ETag`, newest note, several visits, substitution codes, lab fees, primary teeth, materials, body site; right `AppointmentsModule` too | 2 |
| A9 | `previewClaimEstimates` answers the fee of a changed code, provider or clinic, or `Procedures.GetProcFee` stays with all its questions | 2 |
| A10 | `getProcedureGroupNote` with both signatures, `IsValid` and an `ETag`; the same as the answer of `createProcedureGroupNote` | 3 |
| A11 | `getPerioChart` | 4 |
| A12 | Bringing the plans in step as a save that names the Chart | 1.5 |
| A13 | The releases of planned appointments in their rows | 1.4 |
| A14 | `getChartProgressNotes`, `getChartPlannedAppts` and `getChartPatientInfo` stay as they are for other clients. Their text says "the program's", which holds no longer: `ProcDescript` without the added words, and that the notes' page starts with the oldest, or not | |

## 6. Differences and verdicts

The questions with their answers first; then what is wrong today. "Read" means found by reading the code; none was tried in the running program.

### 6.1 Questions, decided 2026-12-27

| | Question | Decided |
|---|---|---|
| Q1 | eForms and questionnaires stood above everything else of their day, sheets at its end (D3). Where do they belong? | with the sheets, by time: D3 is a *BUG*. The code's own list of kinds stopped at sheets, so it was forgotten when eForms came |
| Q2 | `ProcEditShowFee` hides the fee in Edit Procedure only. The same person sees it in the Chart's column "Amount", in the Group Note, the Treatment Plan and the Account. The design says that a field which needs a right is not sent to everybody | it stays as it is, a matter of that window: the answer carries the fee, the program hides it |
| Q3 | The text of e-mails: 30,000 characters as the grid shows, or whole? | 30,000. Only the search could notice it: a word after that is not found in the Chart, but in the e-mail |
| Q4 | Who asks the prescribing service (6.2)? | the service of the practice, later; until then the workstation, with keys it gets for the one use |

### 6.2 Q4: the prescribing service's counts

**Today** the workstation asks, in the background, each time a patient's Chart is opened; nothing happens while the eRx link is off or not set up.

| | Where | How often |
|---|---|---|
| DoseSpot: number of pending prescriptions, refill requests and errors, shown on the eRx button and its menu | `ControlChart.RefreshDoseSpotNotifications` (7133), `DoseSpot.GetPrescriberNotificationCounts` | every 2 minutes for a user and clinic |
| DoseSpot: renewing the patient's consent to share the medication history | the same, `DoseSpot.SetMedicationHistConsent` | once a day for a patient |
| DoseSpot: fetching the patient's prescriptions, storing them, starting the automation "Rx created", loading the module again | the same, `DoseSpot.SyncPrescriptionsFromDoseSpot` | every 10 minutes for a patient |
| NewCrop: the same fetch, **while the window waits** | `ControlChart.NewCropRefreshPrescriptions` (6990), called by `ModuleSelected` | every 10 minutes for a patient |
| Opening the vendor's page | `Tool_eRx_Click`, `LaunchDoseSpot` (7685), `LaunchNewCrop` | when staff press eRx |

The limits (`ErxPollThrottle`) count on each workstation by itself: ten workstations with one patient or one user ask ten times.

**What a workstation needs for it:** for DoseSpot the practice's subscription key, the clinic's ID and key (`DoseSpotConfig`, program properties, the secret ones encrypted) and the user's own DoseSpot ID (a user setting); for NewCrop the partner's name, the account's name, password and ID (`NewCropConfig`). It also needs `EhrPatients`, `OIDExternals` and `ProviderErx` for the patient's and prescribers' numbers.
By the design's section 7 such keys are never in an answer, or for one use by an operation for that use.

**Decided:**

| | |
|---|---|
| **For the release that moves the Chart** (planned) | The workstation goes on asking, and gets the keys by an operation for that one use, `POST /rxpats/ErxCredentials`, with a line in the audit trail each time. It needs `RxCreate`. So for a user without that right the program no longer asks for counts, prescriptions or the consent. Today that right is not asked: DoseSpot is asked for every user who has an ID there, NewCrop's prescriptions are fetched for everybody |
| **Later: the service of the practice asks DoseSpot** | The program tells it nothing more than it does today: opening the Chart makes the patient due. The service fetches at most every 10 minutes for a patient and every 2 for a user, for the whole practice; stores new prescriptions (`rxpat.*` makes the Chart old) and sends the counts as an event for that user. An operation gives the vendor's page its address for one use, so the program can open it. Needed: the program's vendor code once more in the service, and the service's server must reach the vendor; the link stays off until the practice turns it on. The automation "Rx created" shows windows, so the program starts it when the event says which prescriptions are new |
| **NewCrop** | its page is opened with the account's data in the workstation's own request, so opening it needs them there; only the fetch could move |

The Chart's own answer is the same in both.

### 6.3 The program's own bugs

| | *BUG*, read | Place |
|---|---|---|
| D1 | **Implants of another patient in a perio chart.** The control reads the procedures of the patient whom the main window shows, not of its own. The perio picture attached to a claim marks the wrong teeth with "i" when the claim was opened from a report (Outstanding Insurance, Unfinalized Payments, Pending Supplementals) with somebody else in the main window. The list is static besides, shared by all perio charts that are open. The graphical chart asks in the same way | `ContrPerio.IsImplant` (515, 91), `FormClaimEdit.cs:2816`, `FormPerioGraphical.cs:205` |
| D2 | Planned appointments are never coloured by the state of the appointment made from them: `aptStatus` is set to `None` and stays so, and three branches below it can never run. A broken or unscheduled one looks past or future by its date | `ChartModules.GetPlannedApt`, 1494 to 1525 |
| D3 | eForms and questionnaires sort as appointments: `CompareChartRows` has no case for them | `ChartModules.CompareChartRows`, 1940 |
| D4 | Searching for a clinic finds nothing: the clinic's *number* is put into lower case, its name is not, and the words searched for are | `ControlChart.CheckForSearchMatch`, 9882 and 9889 |
| D5 | "(pending)" behind the primary and secondary insurance is taken from the first and second row, not from the plan shown: wrong when a medical plan comes first | `ControlChart.FillPtInfo`, 4331 and 4439 |
| D6 | "Broken Appts" counts the rows the chart view has loaded: 0 when it shows no procedures, and more in audit mode, which has deleted ones; a locked one that was made invalid counts always. Decided: those that are not deleted | `ControlChart.FillPtInfo`, 4095 |
| D7 | "Super Head" can stop the Chart: it asks whether the *patient* has a super family, but the head is loaded by the *guarantor's*, and is null when the two differ or the head is gone | `ControlChart.cs:4468`, `PatientDataGenerated.cs:309` |
| D8 | The first Chart after the start is loaded before the first chart view sets its boxes: a view in audit mode shows no deleted procedures and old notes until something is refreshed | `RefreshModuleData` (7258) before `FillProgNotesInternal` (3755) |
| D9 | The menu item "View DOB" and its handler are added again at each refresh, as in Family | `ControlChart.RefreshModuleScreen`, 5134 to 5147 |
| D10 | A priority whose colour is white: the text of the plan's rows stays white on white. The check compares with the *named* colour, which never equals one read from the database | `ControlChart.FillGridTpProcs`, 6636; `TreatmentPlanModules`, 176 and 195 |
| D11 | A change that bringing the plans in step makes to a procedure shows only at the next refresh: the notes were read before | `ControlChart.ModuleSelected` |
| D12 | A lab case whose laboratory is gone, and a Canadian lab fee whose procedure is not in the list, are missing from the notes without a word | `ChartModules.GetProgNotes`, 646 and 1333 |
| D13 | The printed perio chart says "DOB: 1/1/0001" for a patient without a birth date (the graphical one leaves it out), and prints the date also for a user without `PatientDOBView`. The date without a value is fixed; the mask waits for an answer of the owner | `FormPerio.DrawPrintPage` |
| D14 | The Group Note shows a lingual Class V as `L`, the Chart as `L5`; and its "Amount" is the fee of one unit, the Chart's the fee times the units | `FormProcGroup.FillProcedures` |

**Fixed ahead of the move:** D1 to D5, D7, D9, D10, D12, D14 and the date of D13 (`ChartBugsDbTests`, `ContrPerioTests`, `PerioRulesTests`, `ChartLetterRulesTests`). D6 and D8 came with step 1 (`ChartModuleTests`). D11 ends with the move: the answer of bringing the plans in step has the screen.

- **D1:** `ContrPerio` has a `PatNum`, set by whoever makes the chart, and a list of its own.
- **D2:** `GetPlannedApptColorIdx`. Broken, unscheduled and completed appointments have their colours whatever the date; for a scheduled one the date decides, as in the progress notes. The branch that gave a scheduled one of the past the colour of a coming one is gone: it could never run.
- **D7:** a super family's head that the guarantor's chart does not give is read by the patient's own; "Not found" with the number when there is none.
- **D9:** `GridMenuL.AddItemOnce`; Family's View SS# and View DOB use it too.
- **D10:** `Defs.GetColorForText`, also for the Treatment Plan module and the printed plan.
- **D12:** such a lab case says "(laboratory not found)", such a lab fee is a row of its own at its date and says "(procedure not found)".

### 6.4 The rest

| | Difference | Verdict |
|---|---|---|
| E1 | `getChartPatientInfo` answers words, thirteen fields | *CLOSE (program)*: not used |
| E2 | The order among equal rows changes from one refresh to the next | *CLOSE (API)* and *(program)*: the key last. The program does it: `CompareChartRows` ends with the kind and its key |
| E3 | eForms and questionnaires are not hidden by the box "Sheets" once everything is loaded | *CLOSE (program)*: `DoesGridProgRowPassFilter` has the two kinds |
| E4 | Reading writes: the places of planned appointments, a coverage's repair, the image folder's name | *CLOSE (API)*: no reading writes |
| E5 | The static table shared by the notes and the planned appointments | *CLOSE (program)*: ended. The next patient's planned appointments could show the notes of the patient before |
| E6 | `FormPerio` gets a list of procedures from the Chart and never uses it | *CLOSE (program)*: goes |
| E7 | `FormProcGroup.butRx_Click` belongs to no button, and would name the pharmacy by a prescription's number | *CLOSE (program)*: goes |
| E8 | All events of a patient while a window is open | *CLOSE (program)*: windows with typed text are never filled anew |
| E9 | Budgets for Edit Procedure, Group Note and Perio are missing in the design | *CLOSE (program)*: 140 / 160, 60 / 90 and 60 / 90 ms proposed, measured first |

## 7. Not read

The service's code. Plug-ins' hooks. The ortho chart's own window, `FormProcEditAll`, the appointment's and plan's use of Edit Procedure beyond what they pass to it, voice charting. The windows behind the buttons only for what they take. The sizes were not measured.
