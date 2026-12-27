# READS-CHART: the Chart and the windows opened from it, read through the API

What the Chart module, Edit Procedure, Group Note and Perio show today, and what one answer of the service must carry for each of them, for the package of the clinical screens (RD-5) of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure).
Nothing is switched on by this note, and no code came with it.

**Compared:** the program at `179659993` (`ChartModules`, `PatientData`, `ControlChart` with its parts, `FormProcEdit`, `FormProcGroup`, `FormPerio` and the data methods they call) with the specification of OpenPMS-Dental-API as it stood on 2026-12-27.
By reading only: nothing was run, the service's code was not read, and the sizes are estimates.

**Verdicts:** *BUG* the program is wrong today; *OWNER* somebody has to choose; *CLOSE (API)* the service adds or changes something; *CLOSE (program)* the program does.

## 1. The Chart module

### 1.1 In short

**The specification has no operation for this screen.** It has four pieces, none enough: `getChartProgressNotes` (rows without what the grid, the tooth chart and the menus need), `getChartPlannedAppts`, `getChartPatientInfo` (words instead of facts) and `getChartHealthHistory`.
What is needed is one operation like `getFamilyModule`: **`getChartModule`** (`/chartmodules/{PatNum}`), permission `ChartModule`, with `Parts`, `x-changed-by`, `Covers`, `ETags`, `ServerDateTime`, an `ETag`, and the line in the audit trail written by the service. One call; the budget is 115 ms on the cable and 160 ms on Wi-Fi, 60 ms of it the service's.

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
| Medications | those without an end, or whose end is today or later: number, name, generic name, note; an order from electronic prescribing without a number by its own text |
| Primary, secondary insurance | carrier's name, whether pending, by the plan's own ordinal |
| Broken appointments | a number: the procedures D9986 that are not deleted, or the adjustments of the type set, when the practice has no such code |
| Payor type | the last by its start, also one that begins later: code and description |
| Tobacco use | the newest assessment: code and description |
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

**Saves that bring the screen** (`Openpms-Screen`): those of procedures (4.2 of the design), and of notes, group notes, tooth marks, planned appointments, commlogs, lab cases, prescriptions, sheets, eForms, plans, allergies, problems, medications, patient notes. **None names this screen yet**; 80 saves name Family or the schedule.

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

