# Port note: MA-ROUTE-CHART, the chart's clinical records through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-chart-clinical.md](../specs/api-chart-clinical.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the
fork's own. Specification: OpenPMS-Dental-API `f5ad32b`, compared with the service at `cbf697d`; rounds 3 and 4 (specification `a71cb52`, `fe8ef7e`) with the service's code at `842ec40dd`; the medical labs' messages with `527b3abb`.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.Clinical` was not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. It was switched on together with procedures, which also write the tooth marks. Fixed
with the area off too: a signature of a Topaz pad on the orthodontic chart is read as one (bug 39), a row another person signed there cannot be changed through another row of its day (bug 54), and bugs 42, 43, 44, 46,
47, 48, 56, 58, 59, 60, 62 and 68 to 80 and 83 to 87 ([section 9](../specs/api-chart-clinical.md#9-bugs-found)).

Routed, a save makes no direct write of these tables, signals nothing and writes no log line but where the table of differences says so. A refusal is shown in the API's words, nothing is saved, and the window stays open.

## Tables and saves

DI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`. The code is in `OpenPmsDentalBusiness/Api/Clinical`. The tests are in `tests/OpenPmsApiTests`: **H** `ClinicalHealthTests`, **R** `ClinicalRxTests`,
**P** `ClinicalPerioTests`, **O** `ClinicalOrthoTests`, **L** `ClinicalLabTests`, **E** `ClinicalEhrTests`, **S** `ClinicalSchoolTests`. W/ is `WpfControlsOD/Frms/`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| `allergy`, `disease`, `medicationpat`, `familyhealth`, `allergydef`: a row | DI/ each class's `Insert`, `Update`, `Delete`; their windows, `HealthSaves.SaveRow` | create, get, update, delete of each | H |
| `medication`: a row, with the patients' code; a new one is added with Save | F/FormMedications, FormMedicationEdit | the same | H |
| `diseasedef`: the list; one added from a selection | DI/`DiseaseDefs.Sync`, `Insert` | `getAllDiseaseDefs`, `replaceDiseaseDefs`, `createDiseaseDef` | H |
| merges, Map to ICD9, the medication import | DI/`AllergyDefs.Combine`, `DiseaseDefs.Merge`, `Medications.Merge`; F/FormSnomeds; `MedicationL` | `mergeAllergyDefs`, `mergeDiseaseDefs`, `mergeMedications`, `fillDiseaseDefSnomedCodes`, `importMedications` | H |
| a code that is a medication | F/FormMedical, FormInterventionEdit; `EhrCCD` | `findOrCreateMedication` | H |
| the three reconcile windows, with definitions, medications and the count | F/FormReconcileMedication, -Allergy, -Problem | `reconcilePatientMedications`, `...Allergies`, `...Problems` | H |
| an entry made as Other | DI/`OtherEntryConverts` | `convertPatientAllergy`, `convertPatientProblem` | H |
| Medical, Save: `patient`, `patientnote`, `ehrmeasureevent` | F/FormMedical | `saveMedicalHistory` | H |
| vital signs, with the pregnancy and what was not performed; Delete | F/FormVitalsignEdit2014 | `saveVitalsign`, `deleteVitalsign` | H |
| `ehrnotperformed`: Delete | DI/`EhrNotPerformeds.Delete`; F/FormEhrNotPerformedEdit | `deleteEhrNotPerformed` | H |
| the history in a sheet, an eForm (window and by itself), HL7, Paperless Technology; an eForm's vital signs | F/FormSheetImport; `EFormImport`, `EFormVitalSigns`, `MessageParser`, `PaperlessTechnology` | `importHealthHistory`; from the import window `importPatientForm` with the rest of the form, once the patients area is on too ([MA-ROUTE-PAT](MA-ROUTE-PAT.md)) | H |
| `rxpat`: new (with `medicationpat`, `ehrmeasureevent`, `pharmclinic`), changed, printed, deleted | F/FormRxSelect, FormRxEdit, FormRxManage; the Chart's Delete | `createRxPat`, `updateRxPat`, `printRxPats`, `deleteRxPat` | R |
| a monitoring report; `erxlog`; `oidexternal` for DoseSpot | DI/`RxPats.CreatePdmpAccessLog`; the Chart's eRx button; `DoseSpot` | `recordPdmpAccess`, `recordErxOpened`, `setOidExternal` | R |
| what DoseSpot or NewCrop answered; the numbers DoseSpot gave | `DoseSpot`, `NewCrop` | `syncErxPrescriptions`, `setErxGuids` | R |
| perio: Add, Default, Copy Previous, "Save as a new exam" | F/FormPerio, `ContrPerio` | `createPerioExam` | P |
| perio: the readings, at the window's moments and every minute | `ContrPerio.SaveCurExam`, `AutoSaveCurExam` | `getPerioExam`, `savePerioExam` | P |
| perio: skipped teeth (also by voice), note, date and provider, Delete | DI/`PerioMeasures.ChangeSkipped` (what was marked and unmarked here, beside what is stored by now), `PerioExams` | `setPerioExamSkippedTeeth`, `updatePerioExam`, `deletePerioExam` | P |
| `toothinitial`: every button of Missing Teeth, Movements and Primary; a dictated or HL7 missing tooth | DI/`ToothInitials`; the Chart | `setToothMarks` | O |
| drawings and texts on the tooth chart | the same | create, update, delete of `toothinitials` | O |
| the orthodontic chart: today's row, Save, taken over by another user, Cancel | F/FormOrthoChart | `startOrthoChartDay`, `saveOrthoChart` | O |
| `orthocharttab`; the columns with `displayfield` and `orthocharttablink` | F/FormOrthoChartSetup, FormDisplayFieldsOrthoChart | `replaceOrthoChartTabs`, `saveOrthoChartColumns` | O |
| `orthohardware`: added, copied, hidden, deleted, edited | the Chart's Ortho tab, F/FormOrthoHardwareEdit | `addOrthoHardwares`, `setOrthoHardwaresHidden`, `deleteOrthoHardwares`, `updateOrthoHardware` | O |
| `orthohardwarespec`, `orthorx`: a row, the order | F/FormOrthoHardwareSpecs, FormOrthoRxSetup and their edit windows | create, update, delete, `reorderOrthoHardwareSpecs`, `reorderOrthoRxs` | O |
| `ehrlab` and its eight tables: a new order, an edited one (read again whole when its window opens), Delete, the two imports of a lab message | F/FormEhrLabOrderEdit2014, FormEhrLabOrders, FormEhrLabOrderImport | `getEhrLabWhole`, `saveEhrLab`, `deleteEhrLab` | L |
| `medicalorder`, `labpanel`, `labresult`: a row; Attach and Remove of a panel | DI/ each class's `Insert`, `Update`, `Delete`; F/FormEhrMedicalOrderLabEdit, FormEhrMedicalOrderRadEdit, FormEhrLabPanelEdit, FormEhrLabResultEdit | create, get, update, delete of each | H, L |
| `ehrlabimage` | DI/`EhrLabImages.InsertAllForLabNum` | `setEhrLabImages` | L |
| `medlab`: the provider, the patient with the files, Delete | F/FormMedLabEdit | `setMedLabProvider`, `moveMedLabsToPatient`, `deleteMedLabReport` | L |
| `cpt` with `codesystem`: a year's codes | DI/`CodeSystems.ImportCpt` | `importCpts` | L |
| `ehrcode` with the setting `EhrValueSetRelease` | DI/`EhrValueSetImport.Import` | `importEhrValueSets` | L |
| `ehrmeasureevent`: every counted event of the EHR's windows, Medical and Referrals; the lists' Delete; its own window; the referral of a sent summary | DI/`EhrMeasureEvents.Insert`, `Update`, `Delete`; F/FormEhrMeasureEventEdit, FormEhrSummaryOfCare | create, get, update, delete | E |
| `ehrnotperformed`, `ehrcareplan`, `encounter`, `intervention`, `ehraptobs`: a row | DI/ each class's `Insert`, `Update`, `Delete`; F/FormEhrNotPerformedEdit, FormEhrCarePlanEdit, FormEncounterEdit, FormInterventionEdit, FormEhrAptObsEdit, FormMedical, FormEhrPatientSmoking | the same | E |
| `ehramendment`, with its scan | DI/`EhrAmendments`; F/FormEhrAmendments, FormEhrAmendmentEdit; `EobAmendmentFiles` | the same; `saveEhrAmendmentFile`, `deleteEhrAmendmentFile` | E |
| `vaccinepat` with `vaccineobs` | F/FormEhrVaccinePatEdit: `EhrSaves.GetVaccine`, `SaveVaccine` | `getVaccinePatWhole`, `saveVaccinePat`, `deleteVaccinePat` | E |
| `ehrsummaryccd` from a file; the encounter tool | F/FormEhrSummaryOfCare; F/FormEncounterTool | `createEhrSummaryCcd`; `createEncountersFromProcedures` | E |
| `ehrtrigger`, `reminderrule`, `eduresource`, `vaccinedef`, `drugmanufacturer`, `drugunit`: a row | DI/ each class's `Insert`, `Update`, `Delete`; F/FormCdsTriggerEdit, FormReminderRuleEdit, FormEduResourceEdit, FormVaccineDefEdit; W/FrmDrugManufacturerEdit, FrmDrugUnitEdit | create, get, update, delete of each | E |
| `ehrprovkey`: a row, with the preference of its first and last one | DI/`EhrProvKeys.SaveChecked`, `DeleteChecked`; F/FormEhrProviderKeyEdit | the same | E |
| `cdspermission`, `oidinternal`, `hieclinic` | F/FormCDSSetup, FormOIDRegistryInternal (`EhrSetupSaves`), FormHieSetup | `saveCdsPermissions`; `saveOidInternals`; `getAllHieClinics`, `replaceHieClinics` | E |
| `schoolclass`, `schoolcourse`, `reqstudent`: a row | DI/ each class; F/FormSchoolClassEdit, FormSchoolCourseEdit, FormReqStudentEdit | create, get, update, delete of each | S |
| `reqneeded`: the list; the requirements of an appointment | DI/`ReqNeededs.Sync`, `ReqStudents.SynchApt` | `getAllReqNeededs`, `replaceReqNeededs`; `saveAppointmentRequirements` | S |
| `gradingscale` with `gradingscaleitem`; `evaluationdef` with `evaluationcriteriondef`; `evaluation` with `evaluationcriterion` | F/FormGradingScaleEdit, W/FrmGradingScaleItemEdit; F/FormEvaluationDefs, FormEvaluationDefEdit, FormEvaluationCriterionDefEdit; F/FormEvaluationEdit (`SchoolSaves`) | the `Whole` read, `save...` and `delete...` of each; `copyEvaluationDef` | S |
| Database Maintenance: 16 checks, with `Icd9InvalidCodes`, which alone writes `icd9` beside [the dates](MA-ROUTE-TASKS.md#checks-and-tools-over-every-table) | DI/`DatabaseMaintenances` (Fix; Check only reads) | `runClinicalMaintenanceCheck` | O |

51 tables are the API's then: the 21 of the EHR's records and setup and the 10 of the dental school in the rows above, and `allergy`, `allergydef`, `disease`, `diseasedef`, `medication`, `medicationpat`, `familyhealth`, `vitalsign`, `rxpat`, `erxlog`, `perioexam`, `periomeasure`, `toothinitial`, `orthochart`,
`orthochartrow`, `orthocharttab`, `orthocharttablink`, `orthohardware`, `orthohardwarespec`, `orthorx`. Every other writer of them starts with `ClinicalCalls.CheckDirect` and stops when the area is on
(H, `Writers_ThatWouldWriteBesideTheApi_Stop`; E and S, `WhatNoRoutedSaveMayCall_StopsAndNamesItself`). The orthodontic lock (`patientnote.UserNumOrthoLocked`) is the [patients area's](MA-ROUTE-PAT.md) and was routed there.

- **What someone else changed** is refused, not written over: each window keeps the row as it was loaded.
- **Perio** keeps its readings on the screen until they are stored. A change of another user, found before the save or by the API as it saves, makes a new exam with everything shown, as before; a refusal or no answer does not.
  A save whose answer never came is sent again first, as it was, so that it is not taken for another user's. Closing asks whether to lose what could not be saved. The save every minute waits 10 seconds at most.
- **The orthodontic chart** sends the cells that differ from the ones it loaded. A row added stays in the window until Save.
- **A counted event** that is refused is shown, and the window goes on: what it counts was done. `NoWindow_WritesTheseTables_WithoutShowingARefusal` (E) looks through every window for one that would not show it.
- **A vaccine, a grading scale, an evaluation form and an evaluation** are read again whole when their window opens. When the API does not answer then, the window opens to look at only; an evaluation form's closes.
- **Users without a row of decision support permissions, and kinds of identifiers without one,** are shown as before, without a row being written while they are read; the API makes the row with its first save.
- **A click on the tooth chart** is gathered from the program's own loops (`ToothSaves.Run`), so the direct code is the same.

**The prescribing service** (added 2026-12-28, [api-chart-clinical.md 4.18](../specs/api-chart-clinical.md#418-the-prescribing-service-the-keys-and-the-servers-own-way)), off with the area: the credentials of DoseSpot and
NewCrop come from `showErxCredentials`, in memory only; with the eRx link's setting `DoseSpot Through Service` the server asks DoseSpot (`refreshErx`, `openErxPage`, `shareErxMedicationHistory`); eRx Setup tests and registers a
clinic through it either way (`testErxClinic`, `registerErxClinic`). In `Api/Clinical/ErxService.cs`; tests in `ClinicalErxTests`, against the stand-in.

## Not routed

| Part | Tables | Why |
|---|---|---|
| Summaries of care of an e-mail | `ehrsummaryccd` (DI/`EmailMessages`, two writers) | e-mail is the API's: with it routed, neither is called |
| HL7 | `oidexternal` for patients, appointments, procedures and medical labs | an operation of those areas. The HL7 service stops when one of them is switched on ([HL7-GUARD](HL7-GUARD.md)) |

`eduresource`, `reminderrule`, `rxalert` and `ehrtrigger` are also changed by the API's merges, and `ehrnotperformed`, `ehrmeasureevent` and `encounter` by its saves; none of these changes a row the program is editing without a refusal
or a reload there, as today between two computers.

## Mixed saves

| Save | Written directly | If the other part fails |
|---|---|---|
| Edit Intervention with a medication's code | before it: the medication, by its own window | the intervention is not made then, as before: the medication stands for it |
| Medical, Save | before it: the reason why medications were not documented, in its own window | Save again; the reason is not asked twice |
| vital signs | before it, in their own windows: what was not performed, interventions | a new exam that is cancelled leaves them, as today |
| New prescription | after it, only when an old one is saved unchanged: the pharmacy's link to the clinic (setup lists) | shown; the prescription is saved |
| the orthodontic chart | after it: the lock (patients area) | the chart is saved; the lock is freed by the next click of Take Control |
| a dictated missing tooth | after it: the line "marked missing, entered from dictation." | the tooth is marked |

## Every difference from the program

Each is a **bug** the move fixes (its number in section 9 of the [design](../specs/api-chart-clinical.md#9-bugs-found)), a **decision** of the owner, or **to close**, by the API (its number in the list below). The service was read again at `b716e25c` on 2026-12-25 (read, not run); what was to close by the API is closed, read again on 2026-12-29.

| # | What | The program | Routed | Verdict |
|---|---|---|---|---|
| 1 | Someone else changed the same row or list since the window opened | the last save wins | refused, with a message | decision ("Refuse with a message", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| 2 | The API does not answer | (the database is there) | the save is refused; what was entered stays, but for an orthodontic chart another user takes at that moment: its user is told that the changes could not be saved | decision ("Unavailable until back", the same day) |
| 3 | Deleting vital signs or orthodontic hardware | no log line | one line each | decision ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)) |
| 4 | A reconciled list | no log line | the usual added and edited lines | decision (the same) |
| 5 | Merging allergies or medications | reminder rules and the "none" setting stay on the deleted one | moved | bug 5 |
| 6 | Copy Previous | the skipped teeth twice | once | bug 7 |
| 7 | Reconcile, the time stamp | every medication | the active ones | bug 27 |
| 8 | Orthodontic chart: a new value, a deleted row | no log line | logged | bug 28 |
| 9 | Add in the problem list while a problem is picked | no log line | `<name> added.` | bug 40 |
| 10 | The RxNorm column of the medication list | takes a code another medication has | refused, as in the medication's window | bug 41 |
| 11 | Vital signs, Pregnant ticked and then cancelled | the default definition stays in the problem list | nothing is added before Save | bug 45 |
| 12 | A second DoseSpot number for a patient | two rows | the new one replaces the old one | bug 49 |
| 13 | A date added to the orthodontic chart, then Cancel | an empty row stays | nothing is stored | bug 50 |
| 14 | A problem or hardware list with gaps in its order | with its next save | the same | closed: bug 51, fixed in the program too |
| 15 | A problem definition made on the way (reconcile, import, Other) | gets place 0 of the list | the last place | bug 52 |
| 16 | The default pregnancy definition, when the code is of a system the list has no column for | made, without a code | not made; the window then asks for a pregnancy problem, and the vital signs are saved once it has one | bug 53 |
| 17 | An orthodontic column taken off one tab and deleted while another tab shows it | gone from both | stays on the other | bug 55 |
| 18 | Database Maintenance, educational resources without a problem | the first definition there is, also a hidden one | the first that is not hidden | bug 57 |
| 19 | The import window's line in the Audit Trail | for an eForm, that `''` changed to the name with `(add)` behind it; the import's own time as the time of the last change | names what was added, in a line of its own; a sheet's text is the program's; neither has a time of a last change | bug 61 |
| 20 | Deleting a lab order or a medical lab's report | no log line | one line | decision ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)) |
| 21 | Deleting a lab order that has images | which images it had stays in the database | goes with it; the images stay with the patient | bug 20 |
| 22 | A CPT file with a line that is no code after the first code | stored as a code without a number | skipped | bug 63 |
| 23 | A code that is twice in a CPT file | stored twice; every later import fails | once, with the last text | bug 64 |
| 24 | A CPT import that is stopped | part of the codes, and their year counts as imported | nothing is imported; once the codes are on their way to the API it is finished | bug 65 |
| 25 | CPT codes updated, the number shown | also texts that were left alone | what changed | bug 66 |
| 26 | A CPT code without a year | gets `2026` | the same | closed: bug 67, fixed in the program too |
| 27 | A medical lab with files moved to another patient or deleted, where the images are in Dropbox or on an SFTP server (F/FormMedLabEdit.cs:470) | the files are moved and deleted there | refused, before anything is written (409 `store_not_folder`) | CLOSED (API) (6) |
| 28 | `OrthoChartLoggingOn`: the window's own trace (load, lock, timer) | in `orthochartlog` | not written; the API traces what it saves | the owner's: "Yes, let it go" ([2026-12-23](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23)) |
| 29 | Audit Trail, every line | the words in the computer's language | English; dates and money have the computer's format | decision ([2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)) |
| 30 | Deleting a vaccine or an amendment | no log line | one line, under `EhrMeasureEventEdit` | decision ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)) |
| 31 | Deleting a counted event from a list of an EHR window | one line | the same | closed: bug 83, fixed in the program too |
| 32 | The seven kinds of event that belong to no patient: counted when Decision Support is closed or a patient list is opened, and the explanations of five measures | stored without a patient | refused: `PatNum` is required | CLOSED (API) (7) |
| 33 | Giving a sent summary of care its referral | goes with the Chart, on purpose | asks for Edit EHR Event | CLOSED (API) (8) |
| 34 | The observations of an appointment | asks no permission | asks for the Chart Module, also from the Appointments module | CLOSED (API) (9) |
| 35 | Scan in a new amendment without words | the amendment is stored | the service refuses one without words | CLOSED (API) (10) |
| 36 | A vaccine's amount, such as 0.125 | as typed | rounded to two decimal places: served as money | CLOSED (API) (12) |
| 37 | Database Maintenance, `SummaryOfCaresWithoutReferralsAttached` | run by the program | through `runClinicalMaintenanceCheck`, which does not know it yet | CLOSED (API) (13) |
| 38 | The text of a provider's EHR key | stored as typed | the service does not know it yet | CLOSED (API) (13) |
| 39 | Deleting a grading scale that forms and evaluations use | the message names each kind | names the first | CLOSED (API) (14) |
| 40 | Deleting an evaluation | its rows stay, and its grading scale can never be deleted | with its rows | bug 15 |
| 44 | Import of an eForm: an allergy or problem typed in other capitals than the patient's entry under Other | the patient has it already | added a second time | CLOSED (API) (15) |
| 45 | Import of an eForm: a problem typed in more than 255 characters | stored | the import is refused | CLOSED (API) (16) |
| 46 | A perio exam set to a day before the user's limit | saved | refused | CLOSED (API) (17) |
| 47 | NewCrop: whom eRx was opened for | found by the time | mostly not found, so the first provider with that NPI | CLOSED (API) (18) |
| 48 | Orthodontic chart: a signed row that another person edits | also "Signature modified." | that line only when the signature changed | bug 89 |
| 49 | Orthodontic chart: today's only value emptied, then Cancel | the row is deleted | nothing changes | bug 90 |
| 41 | A student's requirement the course no longer has | cannot be deleted; one it has can | both can | bug 17 |
| 42 | The requirements of an appointment, when another user attached one meanwhile | detached | stays | bug 81 |
| 43 | Cancel in a grading scale or an evaluation form after its grades or rows were changed | those changes stay | nothing is stored | bug 82 |
| 50 | Database Maintenance corrects allergies, problems, medications or the chart's rows | the other computers are told when the window closes, and only of the lists they keep, so not of rows of a patient (`FormDatabaseMaintenance_FormClosing`) | they are told with the correction | bug, found by the [trial](API-TRIAL.md) |
| 51 | A medication that comes into the practice's list on the way (typed, found by its code, reconciled) | the other computers are not told; a new one that is given up again, they are | they are told of the first and not of the second | bug, found by the [trial](API-TRIAL.md); the program's own way tells them of the first now too |
| 52 | A given vaccine is saved: its observations | deleted and written again under new numbers with every save | those that did not change stay | bug, found by the [trial](API-TRIAL.md); the same is seen |
| 53 | A medical lab without files gets another patient | both patients' image folders are named, also where there is nothing to put in | only when a file is moved | bug, found by the [trial](API-TRIAL.md); the folder is named with the first image |
| 54 | A medical lab without an action code is saved | stays empty | the same | closed: bug 93, found by the [trial](API-TRIAL.md), fixed in the program too |
| 55 | The medical labs without a patient read again from their messages, once | no log line | one line with the numbers | decision ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)): the old orders are deleted, as in 20 |
| 56 | A medical lab without a status gets another provider | stays empty | the same | closed: bug 93, found by the [trial](API-TRIAL.md), fixed in the program too |
| 57 | A vaccine, a manufacturer or a unit of the practice's lists is added, changed or deleted | the other computers are told | the same | closed: bug 127, found by the [trial](API-TRIAL.md), fixed in the program too |
| 58 | A new prescription, in the chart or in Manage Prescriptions | two lines in the Audit Trail: "CREATED(...)", with the drug and the provider, and "Created prescription." | the first alone | BUG |
| 59 | Save with nothing changed: an allergy, a problem, a medication, the family's health, a provider's EHR key | a line in the Audit Trail that says that it was edited | no line: nothing was done | BUG |

Bugs 43, 44, 46, 47, 48, 56 and 68 to 73 put a wrong record into a patient's chart, left one out or lost one; they are fixed in the program's direct code too, so they are no difference any more.

Everything else was compared and is the same: rows and their order, defaults, dates (yesterday for what is stopped), questions, permissions and date limits, the refusals' words, the log lines, what an import skips, how eRx results are
matched, which lab message is older, the counts and texts of the value-set import. Some things are done another way for that:

- **A save that changes nothing** sends nothing, and the Audit Trail has no line of it (row 59).
- **A lab order** is read again whole when its window opens, and its save and its delete say which state they mean. When the API does not answer then, the window opens to look at only.
- **The value sets** are replaced in place, where the program fills a second table and exchanges the two: for a moment the old codes are there beside the new ones, never fewer. What the API says the same call finishes
  is sent once more before anything is shown.
- **A new medication that is hidden** gets its `hidden.` line from the program; the API writes one only for a change.

## To close by the API

**All of these are closed** (2026-12-29, the service's code read once more). The list stays for what each one asked and for the numbers in the table.

3 and 4 are closed (service `842ec40dd`), below.

1. The capabilities do not name the area's feature yet (nor at `527b3abb`): the program expects `ClinicalArea` on `/chartmodules`.
2. Served since `527b3abb`: `reconcileMedLabs` (`med_lab_import.rs:821`, `:861`), by the rules of the design ([4.11](../specs/api-chart-clinical.md#4-saves)) and of [HL7 messages](../specs/api-hl7.md#8-bugs-found), 30, 32 and 38: every message is read before
   the first row is written; one that can't be read is counted and its labs stay; without the image folder (503) or a lab interface (409 `no_lab_interface`) nothing is done and `MedLabReconcileDone` stays off. Medical Labs asks its question, calls it
   (`LabSaves.ReconcileMedLabs`) and shows the sum of what failed and how many charts have another name, as before; the API sets the preference and tells the other computers. Refused, the reason is shown and it is asked again the next time.
   The alert for a lab with another name or birth date than its chart ([numbers 45 and 46](../specs/api-hl7.md#8-bugs-found)) is served since `9cc367a98` (`med_lab_alert.rs`, `med_lab_import.rs:349`, `:834`; read on 2026-12-25): the same labs, compared
   the same way, once for each message, none in the one-time reading, and one that stopped is told when it is finished. Its words are the API's own, and it opens the lab.
5. `importMedLabMessage` is served (`527b3abb`) and belongs to HL7. Screenings are routed with [the forms](MA-ROUTE-FORMS.md).
6. `moveMedLabsToPatient` and `deleteMedLabReport`: the files of a practice whose images are in Dropbox or on an SFTP server (with the images area): still refused at `527b3abb` (`documents.rs:77`).
7. `createEhrMeasureEvent`: no patient for `ClinicalInterventionRules`, `PatientList`, `DrugDrugInteractChecking`, `DrugFormularyChecking`, `ProtectElectHealthInfo`, `ImmunizationRegistries` and `SyndromicSurveillance`; for the last five
   the API writes the line of a changed explanation, and the window none (`FormEhrMeasureEventEdit`).
8. `updateEhrMeasureEvent` without `EhrMeasureEventEdit`: `FKey` alone of a `SummaryOfCareProvidedToDr`, with `ChartModule`. An assessment of tobacco use asks for `EhrMeasureEventEdit` in the program too ([ANS-ACCESS](ANS-ACCESS.md#six-permissions)).
9. `ehraptobses`: for whoever may read the appointment; they are edited from there.
10. `createEhrAmendment`: blank `SourceName` and `Description`, for an amendment that is stored for its scan; an update does not make them blank.
11. ~~`saveEhrAmendmentFile`, `getEhrAmendmentFile` and `deleteEhrAmendmentFile`: serve them.~~ Served since `b716e25c` (`stored_files.rs`), as the program does it: a new name, the time it was added, no line in the Audit Trail.
12. `VaccinePat.AdministeredAmt` as a number, not money: the size of a dose, a `float` in the table.
13. `EhrProvKey.ProvKey` and `SummaryOfCaresWithoutReferralsAttached`: serve them. The rule of the check for a referral without a date is bug 75's.
14. `deleteGradingScale`: every kind that uses the scale, as the program: `Grading scale is in use by: EvaluationDef, Evaluation`.

15. `importHealthHistory`, source `EForm`: an allergy or a problem under Other is looked for without regard to capitals, as the Import window does.
16. `importHealthHistory`: a problem's typed text is `disease.PatNote`, a text column: no limit of 255 characters.
17. `updatePerioExam`: Perio Edit is asked by the exam's old date alone, as the window opens.
18. NewCrop's prescriptions (`prescriptions.rs`, `prescriber`): `erxlog.DateTStamp` is a TIMESTAMP, to be compared on the practice's clock.
19. `reconcilePatientAllergies`: an optional `UniiCode` in the New item (bug 117; the rule is in [What the summary of care says](../specs/od-service-jobs-api.md#what-the-summary-of-care-says)). The program sends it,
   in capitals, when it has the form of a UNII, so the definition is found, and made, by the same rule both ways; the window names the practice's definition when the UNII alone finds it.

7 to 14 are specified at `c5d167a`, and the program is built for them. 6 to 10 and 12 to 18 are written in the service since `b716e25c`, to be read again.

Closed by the program on 2026-12-25:

- **The orthodontic chart shows a row for today** when it opens: the row that the API makes is marked as the new one, as the program's own.
- **A reconcile stops nothing the window did not show:** what another computer added since, and a medication that stops today, are kept (`HealthSaves.SendReconciled`), and the request says which rows it knows (`Known`, specification `07fadf5`). Added between that look and the save, they are read again and the save goes once more, without a question.
- **One entry of an eRx answer that cannot be used** (without a number, or twice) is left out, with a line in the log, and the others come in.
- **Texts of requests of their own** are put in the form in which the program stores them (line ends, no emoji), as those of rows are (`ApiTexts`), in every area.
- **Hardware from a prescription with a tooth that is none** says which tooth that is.

Closed by the API at `842ec40dd`:

- 3: `saveEhrLab`, an order that a message takes from another patient (bug 71): the two lines of the security log in the program's words, and `MovedFromPatNum` and `ImagesLeftCount` in the answer. The windows ask the database no longer (`TheWindows_AskNothingBeforeTheSave`).
- 4: a new order from the window with a number another order has, whoever numbers it, is refused under a lock of the orders: 409 `order_number_taken`, with the `EhrLabNum` of the other (bug 70). Edit Lab Order no longer asks before it sends; it names the other order after the refusal.
- The dates and money of the security log's lines, in the computer's format.

**Specified at `a71cb52`, served at `842ec40dd`**, read in the service's code. The program is built for these and tested against the stand-in; against a service without them it would be refused, or lose what is in brackets:

| What | Operation | The program | Test |
|---|---|---|---|
| Several people sign one orthodontic chart, each row with its own | `saveOrthoChart`: `Openpms-Signer` with several sessions, `SignerUserNum` (a row's person) | `ApiSigners.GetAll`, `OrthoSaves.SaveChart`; Cancel undoes everything again | `AfterChangeUser_OneSaveNamesEveryone_AndWhoseRowsAreWhose` |
| The line of a change of user after a domain sign-in | `logSignerChange`, `Place` `OrthoChart` | `ApiSigners.Change`; the program writes none | `ChangeUser_AfterADomainSignIn_IsLoggedAtOnce_WithoutAProcedure` |
| An "Other" entry converted together with the window's other changes | `convertPatientAllergy`, `convertPatientProblem`: the row's other fields (the changes) | `HealthSaves.Convert`: one save, one line | `ConvertAllergy_WithTheWindowsOtherChanges_InOneSave`, `ConvertProblem_SendsWhatChanged_TheTextWhenItIsKept` |
| An allergy the received record has as inactive | `reconcilePatientAllergies`: `StatusIsActive` (it would be active) | `HealthSaves.Reconcile` | `ReconcileAllergies_EachWithItsDefinition_AndAnInactiveOneAsItIs` |
| A received record's medication by its own name | `findOrCreateMedication`: `Name` (a code the RxNorm table lacks) | `HealthSaves.FindOrCreateMedication` | `FindOrCreateMedication_ByTheRecordsName_OrTheTables` |
| A Yes on a sheet, by its name | `importHealthHistory`: hidden definitions too; with `Sheet` an inactive row is set active (a second row would be added) | `HealthImports.MakeSheetAllergy`, `MakeSheetProblem` | `AYesOnASheet_GoesByItsName` |
| A definition of the name before one is made (bug 42) | `reconcilePatientAllergies`, `reconcilePatientProblems`, `importHealthHistory` | nothing to change | the service's |
| Lists up to 5,000 items, a medication file up to 100,000 rows | the same, `importMedications` | nothing to change; the program has no limit of its own | the service's |
| A template's prescription changed again while its window is open | `updateRxPat` carries it into the medication | nothing to change | the service's |
| The order of the lines when several prescriptions are printed | `printRxPats` | nothing to change | the service's |
| The answer of a new perio exam | `createPerioExam`: `PerioExamWhole` | `PerioSaves.Create` | `ClinicalPerioTests` |

**Specified at `fe8ef7e`, served at `842ec40dd`**, the same way:

| What | Operation | The program | Test |
|---|---|---|---|
| A lab order with all its rows; a new one numbered and counted by the API; one changed elsewhere refused | `getEhrLabWhole`, `saveEhrLab`, `deleteEhrLab` | `LabSaves.GetWhole`, `SaveWindow`, `Delete` | `AnOrder_EveryColumnOfEveryRow_GoesThere_AndComesBack`, `ANewOrder_IsCountedAndNumberedByTheApi_ACodeNotChosenIsNull`, `AnOrderChangedElsewhere_IsNotReplaced_NorDeleted` |
| A lab message: older results refused in the import window, taken in Lab Orders, as before | `saveEhrLab`, `Source` `Message`, `EvenIfOlder` | `LabSaves.SaveMessage` | `AMessage_DoesNotReplaceNewerResults_UnlessItIsToldTo` |
| Medical orders, their panels and results; an order with panels is not deleted, in the program's words; the API counts a new order | the plain rows | `HealthSaves.SaveRow`, `DeleteRow` | `PlainTables_Routed_EveryWriterThroughTheApi_WithNoDatabase`, `AMedicalOrderWithPanels_IsNotDeleted` |
| Delete of what was not performed: the exam loses the link, nothing else | `getEhrNotPerformed`, `deleteEhrNotPerformed` | `HealthSaves.DeleteNotPerformed` | `SaveVitalsign_ChangedElsewhere_IsRefused_AndDeleteTakesOnlyWhatWasNotPerformed` |
| The images of an order | `setEhrLabImages` | `LabSaves.SetImages` | `ImagesOfAnOrder_AreSetTogether` |
| A medical lab's provider, patient and Delete, for all orders of the specimen | `setMedLabProvider`, `moveMedLabsToPatient`, `deleteMedLabReport` | `LabSaves` | `AMedicalLab_ItsProvider_ItsPatient_ItsDelete_AreOneCallEach` |
| A year's CPT codes, with the lines that are none, in one call | `importCpts` | `CodeImports.ImportCpts` | `CptCodes_EveryLineInOneCall_AndTheVersionIsTheApis`, `CptCodes_Stopped_OrRefused_NothingIsStored` |
| The value sets with their release | `importEhrValueSets` | `CodeImports.ImportValueSets` | `ValueSets_EveryCodeToKeep_WithTheRelease_AndNoSettingOfItsOwn`, `ValueSets_WhatTheSameCallFinishes_IsSentOnceMore` |

Closed by specification `7c43fd0` and service `db3b082`:

- **Change User on the orthodontic chart** (was 1): `saveOrthoChart`, `startOrthoChartDay` and `setOrthoChartLock` take `Openpms-Signer`. `core-writes.md`, Orthodontic chart: "the chart, the rows entered since (`IsSigners`) and the
  signatures are that person's; the permissions, the log's user and the rows entered before stay the signed-in user's". The program: `FormOrthoChart.CanSignerChange`, `OrthoSaves.SaveChart`, `PatientSaves.SetOrthoLock`.
- **The import's line in the Audit Trail** (was 5): "A sheet's line is the program's"; an eForm's names what was added (bug 61).
- **A template without an RxNorm code, edited from Select Prescription** (was 10): `setup_trees.rs`, "From Select Rx, FormRxSelect.RxSelected asks RxEdit alone, for a template without its code".
- **The computer in the Audit Trail**: "The security log names the computer and the program's source wherever a line is written"; the program sends its name with the session.

## Before the area is switched on

- With procedures, or after them: completing an extraction writes the tooth marks from there, and completing any procedure the default encounter (`Encounters.InsertDefaultEncounter`). With the chart alone that encounter would go
  through `createEncounter`, after the procedure is stored and with the Chart Module permission, which somebody who completes a visit from the schedule need not have; with procedures it is part of their save.
- With patients, or after them: the orthodontic lock.
- After e-mail, which is so in every build: `ApiArea.Email` is in `ApiRouting.AreasInThisBuild` already. The program's own reading of a Direct message stores its summary of care also without a patient (`PatNum` 0, on purpose: a match is
  not certain, and the patient is chosen in the inbox later), which `createEhrSummaryCcd` refuses, and its change of the patient calls `EhrSummaryCcds.Update`, which stops; with e-mail routed the API does both and neither runs.
- The list above; `DirectWriters.tsv`: these tables become `routed`.
- **Every routed window tried once on a test system**, window by window, with the area on: open, save, a refusal, Delete and Cancel. The tests run the saves; no test has driven a routed window of the EHR's records and setup or of the
  dental school, and few of the others.
- **To try against the real service**; the tests' stand-in is not the service:
  1. An orthodontic row signed in the program and saved through the API, opened again by both: with cells of a hidden tab, with a time, with a pad.
  2. Two computers on one perio exam: a reading saved on each within the same minute.
  3. A chart taken over while its user types, and once with the API stopped.
  4. The same eRx answer sent twice, with DoseSpot's and NewCrop's test accounts.
  5. A sheet and an eForm imported by the program and by the API, the rows compared.
  6. Change User on the orthodontic chart twice, with an unsaved new row each time, and a chart taken over after a change.
  7. Each button of the tooth chart, by the program and by the API, the rows compared.
  8. The same lab message imported by the program and by the API, the rows of the nine tables compared; then changed in its window.
  9. A medical lab with a file moved to another patient and deleted, where the files are.
  10. A whole CPT file and a whole release of the value sets: the time they take, and the same call again after it was cut off.
  11. DoseSpot both ways with its test account, each with an employee too: the eRx button, Refresh, the consent in Edit Patient, eRx Setup's test and registration; then the setting changed on one computer while another one has
      the Chart open.

## Tests

New in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types: `ClinicalHealthTests` (22), `ClinicalRxTests` (7), `ClinicalPerioTests` (9), `ClinicalOrthoTests` (13). They
test the saves, not the windows: the windows were built and their source rules checked, and **none was driven against the stand-in**. New in `BPROCTests`, on the orthodontic chart's own window and a scratch database:
three for bug 54; the two of what must not change failed before the fix. Four tests that pin the source of a changed line (`BINBTests`, `BMEDTests` two, `ToothChartImageTests`) name the new line; the one of the
lost pad signature now also holds the routed save.

Gate of 2026-12-23, a full build with analyzers and 41 suites: 9,665 tests, 9,458 passed, 203 skipped (galleries, devices), 4 failed: those four source tests. After them a full build and the suites the correction
touches, 7 suites, none failed: `OpenPmsApiTests` 2,120 passed, 24 skipped of 2,144; `ToothChartImageTests` 251, 25 skipped of 276; `NoHqTests` 147; `BPROCTests` 123; `BINBTests` 100, 7 skipped of 107;
`BSHELLTests` 91; `BMEDTests` 31. From the first run, among others: `UnitTests` 1,722, 3 skipped of 1,725; `SpeechReaderTests` 1,209, 2 skipped of 1,211; `VendorDirectTests` 876; `UiRefreshTests` 476, 119 skipped of
595; `FB2Tests` 421, 2 skipped of 423; `EhrTests` 328, 2 skipped of 330; `ODOPTSTests` 180; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `MiddleTierMockTests` 152; `BAUDITTests` 87;
`EFormTests` 75; `BPERIOTests` 57; `SignatureTests` 55; `P262PerioTests` 36; `FormatParityTests` 21. Not run: `WindowChecksTests`, and `-Mode Full`.

**The fixes in the direct code** (bugs 43, 44, 46, 47, 48, 56 and 58, the last found on the way: the three reconcile windows): eight tests in `BPROCTests`, each of which failed before. Gate of 2026-12-23, a full build with
analyzers and 20 suites: 6,816 tests, 6,667 passed, 149 skipped, none failed; `BPROCTests` 131, `BMEDTests` 31, `VendorDirectTests` 876, `UnitTests` 1,722, 3 skipped of 1,725, `OpenPmsApiTests` 2,120, 24 skipped of 2,144,
`ProjectFileTests` 171, 1 skipped of 172. DoseSpot and NewCrop were tried from their answer on, not over their services.

**Change User on the orthodontic chart, and bugs 42, 59 and 60**: three tests in `ClinicalOrthoTests` (who signs, whose rows, the lock), seven in `BPROCTests`, of which the five of bugs 42, 59 and 60 were run on the code before and
failed; the ones of the "Other" conversion and of the message for a wrong tooth need what was added. Gate of 2026-12-23, a full build with analyzers and 18 suites: 4,284 tests, 4,133 passed, 151 skipped, none failed;
`BPROCTests` 149, `BMEDTests` 31, `EFormTests` 75, `SignatureTests` 55, `MiddleTierMockTests` 152, `OpenPmsApiTests` 2,166, 24 skipped of 2,190, `ProjectFileTests` 171, 1 skipped of 172. Change User was not tried in the
window, neither against the stand-in nor the real service.

**Round 3**, the client at specification `a71cb52`: the tests named in the table above, on the saves, not the windows. Gate of 2026-12-23, a full build with analyzers and 11 suites: 3,429 tests, 3,397 passed, 32 skipped, none failed;
`OpenPmsApiTests` 2,197, 24 skipped of 2,221, `ProjectFileTests` 171, 1 skipped of 172, `BPROCTests` 159, `MiddleTierMockTests` 152, `EFormTests` 75, `SignatureTests` 55, `BMEDTests` 31.

**Round 4**, the client at specification `fe8ef7e`: lab orders, medical labs, medical orders with their panels and results, what was not performed, the CPT codes and the value sets: the tests named in the table above, on the
saves, not the windows. **Bugs 68 to 73 in the direct code**: nine tests in `LabOrderBugsDbTests` (`BPROCTests`); eight were run on the code before and failed, the ninth needs the window's new message. Gate of 2026-12-24, a full
build with analyzers and 11 suites: 5,686 tests, 5,562 passed, 123 skipped, 1 failed: `OperationsThatTakeNoSigner_AreNeverSentOne` (procedures), whose list did not have the new client's `saveSheet` yet; it is corrected on
`main` by `d6b0cd926`, which this branch did not have. `OpenPmsApiTests` 2,281, 24 skipped of 2,306, `UnitTests` 1,722, 3 skipped of 1,725, `UiRefreshTests` 506, 93 skipped of 599, `EhrTests` 328, 2 skipped of 330,
`ProjectFileTests` 171, 1 skipped of 172, `BPROCTests` 169, `MiddleTierMockTests` 152, `NoHqTests` 147, `BMEDTests` 31, `M2MEDTests` 28, `FORKSETTests` 27.

**Lab orders without questions before the save** (2026-12-24): `TheWindows_AskNothingBeforeTheSave` runs the import window's save and Lab Orders' import against the stand-in, without a database, and reads Edit Lab Order's from the source; with the look into the database put back it
failed. Its gate is in [MA-ROUTE-PROC](MA-ROUTE-PROC.md#tests-run).

**The EHR's records and setup, the dental school, bugs 75 to 80, 83 and 84** (2026-12-24), the client at specification `c5d167a`: `ClinicalEhrTests` and `ClinicalSchoolTests` test the saves against the stand-in and look through the source of every
window for a write whose refusal would not be shown; **no window was driven against the stand-in**, and nothing was tried against the real service. The bugs' tests (seven in `ClinicalBugsDbTests`, one in `SummaryOfCareDbTests`) were run with the
code before and failed. Gallery G-CDS-HEADINGS (bug 76): Decision Support Setup before and after, with the same stored rights, at 100% and 150% (`CdsHeadingsGallery` in `ODOPTSTests`). Gate, a full build with analyzers and 21 suites: 7,465 tests, 7,338 passed, 127 skipped, none failed; `OpenPmsApiTests` 2,629, 24 skipped of 2,653, `UnitTests` 1,722, 3 skipped of 1,725, `UiRefreshTests` 506, 93 skipped
of 599, `FB2Tests` 442, 2 skipped of 444, `EhrTests` 328, 2 skipped of 330, `ImagingTests` 280, `BPROCTests` 251, `ProjectFileTests` 171, 1 skipped of 172, `BCLAIMTests` 159, 1 skipped of 160, `MiddleTierMockTests` 152, `NoHqTests` 147,
`M2APPTTests` 102, `BAUDITTests` 87, `M2ESTTests` 76, `SignatureTests` 55, `BTPTests` 51, 1 skipped of 52, `M2CANTests` 51, `BDBMTests` 42, `BINSHTests` 35, `BMEDTests` 31, `FormatParityTests` 21.

**What the readings before the trial found, of every area (2026-12-25):** 18 tests in `OpenPmsApiTests` (15), `BDBMTests` (1) and `FB2Tests` (2) fail when the fixes are taken out again; what Edit Task says before an attachment was read and built, and no test drives it. Gate, a full build
with analyzers and 17 suites: 5,803 tests, 5,669 passed, 134 skipped (galleries, devices), none failed: `OpenPmsApiTests` 2,944, 24 skipped of 2,968; `UiRefreshTests` 506, 100 skipped of 606; `FB2Tests` 448, 2 skipped of 450; `ODOPTSTests` 358, 6 skipped of
364; `BPROCTests` 320; `ProjectFileTests` 173, 1 skipped of 174; `MiddleTierMockTests` 152; `NoHqTests` 147; `MaintenanceTests` 127; `M2APPTTests` 103; `InventoryTests` 89; `BTIMETests` 61; `BTASKTests` 58; `BTPTests` 51, 1 skipped of 52; `BACCTTests` 50; `BDBMTests` 45;
`FormatParityTests` 37. Nothing was tried against the real service. Not run: `WindowChecksTests`, and `-Mode Full`.

The release-note lines are in [next.md](../release-notes/next.md).
