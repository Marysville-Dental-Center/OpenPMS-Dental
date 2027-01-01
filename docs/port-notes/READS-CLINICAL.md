# READS-CLINICAL: Medical, prescriptions and the small clinical windows, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What these windows read today, what one answer of the service has to bring in its place, and what is missing in the specification. For the package of [reading through the OpenPMS API](../specs/api-reads.md) that moves them.
The Chart itself, Edit Procedure, Group Note and Perio are in [READS-CHART](READS-CHART.md).

**Compared:** the program at `8515ef126` with OpenPMS-Dental-API's specification of 2026-12-29. By reading only: nothing was run or measured, and the service's code was not read.

**Verdicts:** *BUG* the program is wrong today; *CLOSE (API)* the service adds something; *CLOSE (program)* the program does; *NOTHING* what is published is enough.

**In short.** The saves of these windows are the API's already. Medical, which opens for nearly every patient, asks more than ten questions and has no answer of its own: that is the first need. After it come three small ones: a prescription with what its window
offers, the alerts for a prescription, and the rules for clinical decisions. The other windows can be built with what is published.

## 1. Medical (`FormMedical`)

| What it shows | Questions today |
|---|---|
| Medications of the patient, with the medication's name and notes | 1, and **the whole list of medications once more, at each filling** |
| Problems, allergies, vital signs | 3 |
| Notes, premedication, urgent note | none: from whoever opens it |
| "Current medications documented" today, and why not | 2 |
| With EHR: the family's health | 1 |
| With EHR, Tobacco Use: the assessments, the counselling and medications to stop | 3, and **one for each row** for the name of its code (SNOMED CT, LOINC, CPT, RxNorm) |
| With EHR: the eight smoking statuses | 8, one for each code |
| With EHR: the codes that the practice used lately | 3 |
| The lists of codes themselves (value sets) | once for each start |

The tab Tobacco Use is filled for every patient although few open it.

**CL1, CLOSE (API): one answer.** `getMedicalHistory`, `GET /chartmodules/{PatNum}/MedicalHistory`, the path that `saveMedicalHistory` has; permission `ChartModule`.

- `Patient`: `Premed`, `MedUrgNote`, `SmokingSnoMed`, and what the save compares. `PatientNote`: `Medical`, `MedicalComp`, `Service`, with the `ETag` of the save.
- `Medications`, `Problems`, `Allergies`: **all** of the patient, the stopped and inactive too, whole and each with its `ETag`; the check boxes then only hide. An allergy whose definition is gone has a mark, as in `getChartModule`. The medications' names and notes are in the lists in memory.
- `Vitalsigns`, whole.
- `DocumentedToday`: the number of today's event for "current medications documented", or of the reason why not; null for none.
- `Parts=FamilyHealth`; `Parts=Tobacco`: the assessments, the counselling and the medications to stop, each with the name of its code, and with the code itself when the name is not known; the names of the smoking statuses; the codes used in the last year with their names, in the order of the
  program's weight. Built with the opening instead (section 7).
- **It is an opening:** the line `MedicalInfoViewed` in the audit trail, once, as `getChartModule` has it for the Chart.
- Changed by `medicationpat.*`, `disease.*`, `allergy.*`, `vitalsign.*`, `familyhealth.*`, `ehrmeasureevent.*`, `intervention.*`, `ehrnotperformed.*`, `patientnote.*`, the patient, and the saves of this window, which name it.

What is typed in the notes stays when a later answer comes, as in the Chart.

**One row's window:** Edit Medication of the patient, Edit Allergy, Edit Problem and Edit Family Health get their row from the list, and the names from the lists in memory. Only the name of one RxNorm or SNOMED CT code is asked: `listRxNorms` and `listSnomeds` with the code. *NOTHING.*

## 2. Prescriptions

| Window | Today | With the API |
|---|---|---|
| New prescription, the list to choose from (`FormRxSelect`) | the practice's templates, 1 | `listRxDefs`. *NOTHING* |
| One prescription (`FormRxEdit`) | the printed sheet, 1; with "procedure required": all procedures of the patient, and **one question for each** whether its treatment is in process | **CL2** |
| All of a patient (`FormRxManage`) | 1 | `listRxPats` with the patient; it sorts by day and number itself. *NOTHING* |
| Alerts when a template is chosen (`RxAlertL`) | the template's alerts, the patient's problems, allergies and medications: 4, and the list of medications again for each match | **CL3** |

**CL2, CLOSE (API):** `getRxPatEdit`, `GET /rxpats/{RxNum}/EditData`, and `getNewRxPatEdit` with the patient: the prescription with its `ETag`; `SheetNum` of the printed one, null for none; `Procedures` that can be named: those planned, those done within a year before the prescription's day, and the one it
names, each with its code, status, days, tooth, surface and whether its treatment is in process.

**CL3, CLOSE (API):** `listRxAlertMatches`, `GET /rxdefs/{RxDefNum}/AlertMatches?PatNum=`: the alerts of the template that concern the patient, each with its kind (`Problem`, `Allergy`, `Medication`), the number of what matched, its own message and whether it is of high significance. Which are shown, and
their words, stay the program's.

## 3. Rules for clinical decisions

Saving a medication, a problem, an allergy or vital signs compares them with the practice's rules (`EhrTriggers.TriggerMatch`): the rules with that code, then the patient's allergies, problems, medications and all lab orders with their results, and one question for the name of each code that matched.

- **CL4, CLOSE (API):** `matchEhrTriggers`, `POST /ehrtriggers/Match`, which writes nothing: what was entered (`Kind`, and the number or the code), whether it is being added (`IsNew`), and `PatNum`. The answer: the rules that hold, each whole, with the texts of what matched and the references to look up. The windows of lab orders and vital signs ask the same.
- **The list of rules** (`FormCdsTriggers`): `listEhrTriggers`. *NOTHING.*
- **One rule** (`FormCdsTriggerEdit`): the name of each code in it, one question for each. `listSnomeds` takes many codes; the lists of ICD-10, RxNorm, LOINC and CVX one. **CL5, CLOSE (API), small:** the same parameter there.

## 4. The other windows

| Window | Today | With the API |
|---|---|---|
| Interventions, Encounters | the list, 1, and one for each row for the name of its code | **CL6, CLOSE (API), small:** `CodeDescription` in the rows of `listInterventions` and `listEncounters`; null when the code is not in its table |
| One intervention, one encounter | the name of the code | from the list's row; for a new one the lists of codes that the window has. *NOTHING* |
| Popups of the family (`FormPopupsForFam`) | the family, the popups, and **one for each row** for the patient's name | `listFamilyPopups` has all, in the window's order. *NOTHING* |
| One popup | its former texts, 1 | `listPopups` with `PopupNumArchive`. *NOTHING* |
| Radiology Orders | 3 | `listRadiologyOrders`. *NOTHING* |
| Reconcile allergies, medications, problems | the patient's list, 1 or 2, and definitions | `listAllergies`, `listMedicationPats`, `listDiseases` with the patient; the definitions are in memory. *NOTHING* |
| Edit several procedures (`FormProcEditAll`) | whether one of them is on a claim | the Chart's answer says it (`IsOnClaim`); the save is the API's. *CLOSE (program)* |
| Append to a note | for a group note its links, for the signature | whoever opens it has them. *CLOSE (program)* |
| SNOMED CT codes, Infobutton | a search, 1 | `listSnomeds` with `Search`. *NOTHING* |
| Paths | none | |

## 5. The program's own bugs

| | Bug | Place |
|---|---|---|
| C1 | *BUG, fixed* The note of a medication to stop smoking stood in the column Declined, as if the patient had declined it, and the row stood below the others | `FormMedical` and `FormEhrPatientSmoking`, `FillGridInterventions`; `ClinicalBugsDbTests` |
| C3 | *BUG, fixed* With nothing selected in the box of the smoking statuses, Save wrote "2" as the patient's status: without the EHR features, when the box is never filled, and for a SNOMED CT code outside the box's eight, which the box did not show either. One whose list of codes was not imported was shown as None, and Save cleared it. Now such a status is shown, by its name or its code, and stays until somebody chooses another. A stored "2" is no status: the next Save empties it, with and without the EHR features | `SmokingStatusBox`, for `FormMedical` and `FormEhrPatientSmoking`; `ClinicalBugsDbTests` |
| C4 | *BUG, fixed* The rules for clinical decisions, below | `EhrTriggers.TriggerMatch`, now `EhrTriggerMatcher`; `DecisionRuleCasesTests` |
| C2 | *DONE* The list of all medications was read again at each filling of Medical, also when the window was resized, and for each match of a prescription alert. Now once, when Medical opens. *BUG, fixed:* a medication made for an intervention, or while a list was reconciled, was told to no other computer, which this hid | `FormMedical.FillMeds`; `RxAlertL`; `ClinicalL.GetOrMakeMedication`, for three windows; `FormReconcileMedication`; `ClinicalBugsDbTests` |

### The rules for clinical decisions (C4)

Which rules hold, and the text that says why, is worked out in `EhrTriggerMatcher`, without a window or a database. The cases are in one file, `tests/EhrTests/DecisionRuleCases.json`, which other programs can read as well. What was wrong:

| | Before | Now |
|---|---|---|
| 1 | "at least 18" and "at most 18" held at exactly 18 only; the same for height, weight and BMI | as they say |
| 2 | "All" could never hold with two conditions on the age or on one vital sign (from 3 to under 6): the conditions were counted, and what met them once | every condition is asked |
| 3 | "All" did not ask for the problems that the rule names by the practice's own list | it does |
| 4 | An unmet "height, less than" was passed over when another condition on the height was met | it counts as unmet |
| 5 | A lab result without a second code met every rule with two or more lab codes | an empty code is none |
| 6 | "All" did not count a lab result known by its second code | it does |
| 7 | A lab code that is not in the list of LOINC ended in an error | the laboratory's own text is shown, or the code |
| 8 | The text was missing for an allergy, a lab result, a vital sign, a problem without a code and a medication without an RxNorm entry when one condition is enough; without that entry two medications ran into one line | each has its line, and only conditions that count are named |
| 9 | A medication is asked about before it is added, a problem likewise when it is saved through the API: a rule that needs both this and something else missed the new one | what is being added counts as the patient's. What is only changed is not new: whether the patient still has it, the stored rows say |
| 10 | A height that was not taken met "less than 60", and gave a BMI of 0; a birth date that is missing met "under 18" | what is not known meets nothing |
| 11 | A weight of 150.3 did not meet "150.3 or more", since its stored form is a little less | compared as typed |

A lab result, an allergy and a reconciled list are stored before their rules are asked for, so nothing changes there. A vital sign counts only while it is entered, as before. All conditions on the age together are one condition, and so are those on one vital sign.

"One of each category" takes the age and the gender as one category, as it always has; the comment in the code, which listed them as two, is corrected.

## 6. For the service

| | What | Verdict |
|---|---|---|
| CL1 | `getMedicalHistory` by section 1 | CLOSE (API), first |
| CL2 | `getRxPatEdit`, `getNewRxPatEdit` | CLOSE (API) |
| CL3 | `listRxAlertMatches` | CLOSE (API) |
| CL4 | `matchEhrTriggers` | CLOSE (API) |
| CL5 | many codes at once in the lists of ICD-10, RxNorm, LOINC and CVX | CLOSE (API), small |
| CL6 | `CodeDescription` in `listInterventions` and `listEncounters` | CLOSE (API), small |

## 7. The build

| | What | State |
|---|---|---|
| 1 | What needs nothing more: a patient's allergies, problems, medications, prescriptions, interventions, encounters and family health, each by one call from the method that every window asks (so the reconcile windows, All Prescriptions and the lists); Popups of the family; Radiology Orders; whether a procedure is on a claim in Edit several procedures; the links in Append to a note | built, switched off: `ApiRows` in the data methods, `FamilyPopupList.cs`, `RadiologyOrderList.cs`; `ClinicalReadsTests` |
| 2 | Medical | built, switched off: `FormMedical.Reads.cs`, `MedicalHistoryReads.cs`; `MedicalWindowTests` |
| 3 | A prescription and its alerts; the rules; the names of codes in Interventions, Encounters and one rule | built, switched off: `FormRxEdit.Reads.cs`, `RxPatEditReads.cs`, `RxAlertsOfPatient.cs`, `RuleMatches.cs`, `CodedRows.cs`; `MedicalWindowTests`, `ClinicalReadsTests` |


**Medical.** Everything comes with the opening, also the tab Tobacco Use, for a practice that shows the EHR features: the specification has it so, and the names come by the row, so the tab costs no more questions. The check boxes and another
size only draw again. What the user is shown of rules and references (`cdspermission`) is a second small read beside the opening; the program asked for it twice for each row of three lists. An edit in one of the lists brings the window with the answer of its save. A later answer never goes over what is typed, chosen or ticked and not saved yet. The window works with the patient as the Chart has it; the
whole patient is read when the reference window (Infobutton) opens, which shows the birth date. What a row's window saves is still compared with the row as it is stored then, by one read before the save.

**A prescription.** A new one asks only when the practice names procedures on prescriptions; else there is nothing to read. The printed one is read when the user views it.

**The rules.** What is entered together, as a reconciled list, is one question.

**What differs when it is switched on:** the popups of a patient who is gone are not listed. Nothing else
is known.

Popups and Radiology Orders ask the database less already: the names come by one question, not one for each row. The window of one pop-up asks for its patient and for the day of its last change.

## 8. The note of a visit

Which group note a dictated text goes into was worked out by asking for each procedure of the day by itself: the procedure, its newest note, what its group note is attached to, and its appointment. `VisitChart` reads the day once: the
patient's links to group notes, the day's procedures, these with their group notes and notes, and their appointments. The dictation, a recorded visit and the making of a new group note ask it.

**Through the API** these are five questions too: the patient's group notes with what they cover (`listProcedureGroupNotes`), the day's procedures, the others that belong to them, the notes and the appointments.
A deleted procedure counts for nothing, whatever group note it is still attached to.

**The note of a day, and how one opens again** (`DictationRecords.GetVisitNoteOf`, `GetOpenAs`) need less: which group notes take text from this user. `listProcedureGroupNotes` says it of each, by the service's own rules: the text can be
changed, or added to where the note is locked. That is one question in place of five and of three (`GroupNoteRights`). It waits for the client that has these members; until then the rules are worked out from the day's procedures.
Only where staff read why a note takes no text, the program works out the reason itself.

*BUG, fixed:* `Procedures.GetManyProc` left out the user and the signature of a note without a text.

## 9. Vital signs, and records by themselves

One exam, one problem, one reason why something was not done, one prescription, the exams of a pregnancy, the assessments and the day of a pop-up's last change are read through the API in the data methods, one call each.
Reconcile Allergies finds the practice's definition of each received allergy in the list that the window has; it asked for each row.

**Procedures by their numbers**, with their newest notes, what claims and payments have of them, and the procedures that an auto note in a group note is filled for, are read through the API in the data methods: one call, two with the notes.
**Open:** the lists of claims' and payments' rows are not for a user who has the Chart or the Appointments module alone, where the program asks no right before a completed appointment's provider is compared. For such a user that
question ends in a refusal until the service or the program is changed.
Edit several procedures asks nothing before its save: the save checks the appointments' days and the claims, and asks what is to be asked. From the database it asks for all their appointments at once.

## 10. The patient dashboard

The panel beside the modules shows a layout of the practice's: texts, pictures, the appointments, the tooth chart, what is left of the insurance. Each box read for itself, partly the same things, and a box that was made later read on
the window's thread. `DashboardFacts` reads it once for all of them on the refresh thread, and only what the layout has a field for; the boxes ask nothing (`IDashWidgetField.RefreshData`). Choosing a layout reads once too.

**Through the API** the whole dashboard is one answer (`getPatientDashboard`, `DashboardReads`). It is asked for when a patient or a layout is chosen, and again when an event concerns it, whatever module stands beside it: what a module
reads is not handed over any more. The server takes the parts from the layout and names them in the answer (`Parts`), and events are judged by them (`ApiScreenScope.WithParts`): a payment does not ask for a tooth chart again. That
holds for every operation whose answer names its parts. A part that is named and missing is refused, never shown as "nothing". An archived patient whom the user may not see is an empty dashboard; without the right to the layout it closes.
The user's right to the layout is the only one that is asked, also for the files of its pictures; a birth date and a Social Security number are shown as on every screen.

A DICOM picture is shown without noise reduction and sharpening, which the answer
does not have.

*BUGS, fixed:*

- A refresh that failed was told nowhere, so an empty insurance box looked like no insurance, and after choosing another patient the boxes kept the one before. Now a line says so, and nothing of another patient stays. A database that does
  not answer no longer closes the dashboard.
- Double-click on an appointment looked for another row's appointment when a planned appointment that is completed was left out above it: "Selected appointment no longer exists", or a deleted one opened.
- After a module was opened, a text with the family's next appointments had the patient's alone.
- An appointment that was changed was new in the grid only, not in the texts and the tooth chart.
- A saved patient refreshed the dashboard twice.
- When the alerts of a prescription could not be read, choosing it ended in an error; now the program says why, and makes no prescription without them.

## 11. What the open windows ask while one works in them

Opening Edit Procedure, a group note and the Chart is one answer each. What their commands asked besides, of the database, now comes from where it is already, or from the window's own answer once more:

| Where | What | From |
|---|---|---|
| Edit Procedure | the estimates after another code was chosen, the laboratory procedures at the save, what the patient paid before the collections warning | `getProcedureEditData` again (`ProcedureEditData.ReadNow`): the lists of claims' and payments' rows need rights that a clinical user need not have |
| Group note | the links to its procedures, in the order of the signature's text, before a signature is made or shown; the statuses for the audit trail | `getProcedureGroupNote` again (`ProcGroupItems.GetForGroup`, `GroupNoteData.ReadNow`) |
| Both, and the note in the Chart's row | the newest note, before a changed note is saved over somebody else's | `listProcNotes` (`ProcNotes.GetNewestForProc`) |
| Attaching procedures to a group note | the chosen procedures, at once instead of one by one | `Procedures.GetManyProc` |
| Chart | whether a procedure is on a claim, the procedures of an appointment, today's appointments, which teeth will be missing, the clinic on the printed day sheet, the question about a planned appointment on leaving | the rows that it shows (`ControlChart.Reads.cs`) |
| Chart, Edit Procedure Button | the visits of a button's codes, when it is clicked with the status Treatment Plan | `getProcButtonWhole` |
| Chart | a questionnaire that is opened | `getFormPat`, `listQuestions` |
| Everywhere | which procedures are a lingual Class V | `IsLingualClassV` of `listProcedures` |

**Set Complete on an appointment** asks whether insurance or the patient already paid for a completed procedure with another provider; then its provider stays. `listProcedures` is to say both of each procedure (`ProcedureReads.GetWhatKeepsProvider`).
**It is not to be switched on before the service answers them:** until then the answer counts as incomplete and is refused, never taken for "no".

**A click that enters procedures** sends what was typed or chosen, with the diagnosis and the prognosis, and reads neither coverage nor fees for it ([READS-TP](READS-TP.md#the-buttons): only with a service that says that it fills in the rest). One that opens in Edit Procedure first asks for its fee alone
(`lookupFee`), with the provider and the clinic that it gets; without an answer it is not opened with a fee of 0, and staff are told.

**Delete** of marked rows in the Chart sends the procedures in one call (`deleteProcedures`) and asks nothing before: the rows say what may not go, and the service checks each again, with what an appointment needs. The procedures go before the marked
prescriptions and letters: when the service refuses them, nothing else is deleted either.

Dictated findings and treatment are saved the same way: the chart is read again before, without the coverage and what the insurance paid.

The reminder about preauthorizations takes the coverage that the Chart has, and asks for the procedures and for what the claims have of them only when a carrier's or the practice's list is in use.

**The prescribing services.** With the area read through the API the server asks DoseSpot, whatever the setting `DoseSpot Through Service` says (`ErxServer.IsAlwaysByServer`), and eRx Setup does not show the setting any more: the numbers and matches that a computer needed to ask DoseSpot itself are not read here.
**Not to be switched on before the service counts the setting as on too:** until then it refuses with `not_by_server`, and staff are told. NewCrop stays with the computer: its page and its prescriptions need nothing but rows that are read through the API, and the matching is the service's.

Not moved yet: the histories for the window of an estimate, which that window works out amounts with.

**A fee in Edit Procedure** (another code, or the status Treatment Planned) is asked for alone (`lookupFee`), and the estimates are the API's: the window reads no fee schedule, discount plan or benefit for them. Without an answer the procedure keeps its code and
its fee, and staff are told. Whether another provider means changing payments is judged by the payments that the window shows.

## 12. The setup and lists beside them

Edit Prescription Template takes its alerts from the template's own answer (`getRxDefWhole`); one that names none is refused, since the template would be saved without them. The list of automatic ortho claims asks for the chosen patients once instead of
one by one, and no longer for their notes where the service moves the date of the next claim. Encounters, interventions, the triggers of clinical decision support, reminder rules, pharmacies, vaccine definitions, referrals and the reconciliations read
nothing but lists and answers that are routed already.

## 13. The summary of care

`EhrCCD` makes the document of a patient's whole record (summary of care, clinical summary, electronic copy, patient export) and reads a received one. It reads each list of the patient once, through the readers that the windows use; what was asked row by row is asked at once:

- **Codes.** SNOMED CT, LOINC and ICD-10 codes of a section are asked for in one call before they are looked up, and a code that several places name is asked for once in a document (`CodeSystemReads.Remember`, `Prepare`). CPT and HCPCS have no question for several codes.
- **Laboratory results** take their orders from one list, and the list of units is read once instead of for each number.
- **Vaccine codes** come from `listCvxs`, which has no question for several codes: for a document the list is read whole, once, however many vaccines there are. The window CVX Codes searches in the same list (`Cvxs.GetBySearchText`): every word in the code or the description, whatever the capitals.
- **Rows without an order** (allergies, problems, laboratory results) stand in the document by their numbers. The database gave them as they were stored, which is the same unless rows were deleted before.
- **The patient of a received document** is found by `searchPatients`, with the program's own rule afterwards: the whole last and first name and the birthday; capitals, accents and the kind of apostrophe do not count, and an archived patient is not taken. The names stand in the body of
  the question, never in an address.

**`listPatientRaces` names each race** (`Description`, `HeirarchicalCode`, `IsEthnicity`; `PatientRaceReads`). An answer without the names is refused as incomplete, so that no document says that a patient has no race on record. For the program's own three codes (race declined, ethnicity declined, multiracial) both texts are empty: their words are the program's.
Rights and the lines of the audit trail are as before; Social Security number and birthday come unmasked only by the way that writes who saw them (`PatientRows.WithHiddenValues`).

`SummaryOfCareTests` makes the whole document of six made-up charts from the database and through the API, with no question to the tables of the patient or of the codes, and none asked twice.
