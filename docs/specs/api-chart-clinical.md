# Chart and clinical onto the OpenPMS API (API-MIGRATE, track M-G)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Problems, allergies, medications, prescriptions, vital signs, perio, tooth chart marks, the orthodontic chart, the EHR tables, medical labs, public health screening and the
dental school. Read from the program's source at `617fed054`, the specification at `8e375d1` and the service of the same day. Plan and rules:
[api-migration.md](api-migration.md).

Short names: `DI/` = `OpenPmsDentalBusiness/Data Interface/`, `B/` = `OpenPmsDentalBusiness/`, `F/` = `OpenPmsDental/Forms/`, `W/` = `WpfControlsOD/Frms/`, `MM/` =
`OpenPmsDental/Main Modules/`, `UC/` = `OpenPmsDental/User Controls/`. "Signal X" = `InvalidType.X`. "Log" = a security log line. S served, N specified but not served, X missing.

## 1. Summary

1. 88 tables: 76 kept, 10 with no writer left in the program (nine code lists and `ehrmeasure`), 2 of other areas (`hiequeue`, `clinicerx`). The EHR is **not** dead: Show
   Features, EHR opens it (`F/FormShowFeatures.cs:170`).
2. Nine parts, each complete in itself (2.2). **First on: perio (G3)**: two tables, one window, no other area writes them. Then the dental school (G7a) and the orthodontic chart
   (G4b). The tooth marks (G4a) wait for procedures (M-B): completing an extraction writes them.
3. Perio readings are **not** saved per keystroke: the window keeps them and saves a batch at named moments and every minute (3.6). `savePerioExam`, one call per batch, keeps that.
4. Hard: the history lists have six kinds of writers besides their windows (sheets, eForms, HL7, reconcile, eRx, a file bridge) with different log lines; eRx results are matched
   by five kinds of `ErxGuid`; the orthodontic chart is saved whole under a lock.
5. 28 operations of the area are served, 12 of them writes. `updateAllergy`, `updateDisease`, `createDiseaseDef` and `createMedicationPat` do not yet do what the program does
   (5.2).
6. Permissions of the specification that would lock staff out: `PatFamilyHealthEdit` (only a log type, not in the security tree) and `AppointmentEdit` for the school's
   requirements (5.1).
7. 120 bugs (section 9, from 39 on found while routing); those of the windows are fixed in the program. The worst were: editing an allergy whose definition was hidden turned it into another allergy; reconciling
   stopped every medication without an RxNorm code; importing an eForm stopped another medication than the one the patient left out (106).

## 2. Tables

### 2.1 Verdicts

| Table | Verdict | Note |
|---|---|---|
| `allergy`, `allergydef`, `disease`, `diseasedef`, `medication`, `medicationpat`, `familyhealth`, `vitalsign` | kept, G1 | `diseasedef` and `medication` are cached; `allergydef` is not |
| `rxpat`, `erxlog`, `oidexternal` | kept, G2 | `oidexternal` is also written by the HL7 service: patients, appointments, procedures, problems |
| `perioexam`, `periomeasure` | kept, G3 | |
| `toothinitial` | kept, G4a | also written by M-B's saves |
| `orthochart`, `orthochartrow`, `orthocharttab`, `orthocharttablink`, `orthohardware`, `orthohardwarespec`, `orthorx` | kept, G4b | |
| `orthochartlog` | kept, internal, G4b | the program's debugging trace, only while `OrthoChartLoggingOn` is on (3.8) |
| `ehramendment`, `ehraptobs`, `ehrcareplan`, `ehrnotperformed`, `ehrmeasureevent`, `ehrsummaryccd`, `encounter`, `intervention`, `vaccinepat`, `vaccineobs` | kept, G5 | `ehrsummaryccd` rows from e-mail are the API's already (e-mail area); the import from a file is the program's |
| `ehrtrigger`, `cdspermission`, `reminderrule`, `eduresource`, `ehrprovkey`, `oidinternal`, `vaccinedef`, `drugmanufacturer`, `drugunit`, `hieclinic` | kept, G5 (setup) | |
| `cpt`, `codesystem`, `ehrcode` | kept, G5 (imports) | CPT from the office's own file; the measures' value sets |
| `icd9` | kept, G5, one writer | only the maintenance check `Icd9InvalidCodes` deletes rows (`DI/DatabaseMaintenances.cs:4889`); `ICD9s.Insert`, `Update`, `Delete` have no caller |
| `ehrlab`, `ehrlabnote`, `ehrlabresult`, `ehrlabresultscopyto`, `ehrlabclinicalinfo`, `ehrlabspecimen`, `ehrlabspecimencondition`, `ehrlabspecimenrejectreason`, `ehrlabimage` | kept, G6 | one object: written only by `EhrLabs.SaveToDB`, `EhrLabs.Delete` and the images window |
| `labpanel`, `labresult`, `medicalorder` | kept, G6 | the older lab windows (EHR window, 2011 Labs); orders can only be changed and deleted (2.3) |
| `medlab`, `medlabresult`, `medlabspecimen`, `medlabfacility`, `medlabfacattach` | kept, G6 | filled by the HL7 service (`B/HL7/MessageParserMedLab.cs`) |
| `schoolclass`, `schoolcourse`, `reqneeded`, `reqstudent`, `gradingscale`, `gradingscaleitem`, `evaluationdef`, `evaluationcriteriondef`, `evaluation`, `evaluationcriterion` | kept, G7a | shown unless `EasyHideDentalSchools` |
| `screen`, `screengroup`, `screenpat` | kept, G7b | shown unless `EasyHidePublicHealth` |
| `cdcrec`, `cvx`, `hcpcs`, `icd10`, `loinc`, `rxnorm`, `snomed`, `sop`, `ucum` | **no writer** | lists loaded into the database from outside. Their `Insert`, `Update`, `Delete`, `DeleteAll` have no caller; the importer takes only CPT, else `Unsupported Code System` (`F/FormCodeSystemsImport.cs:560-567`) |
| `ehrmeasure` | **no writer** | `EhrMeasures.Update` (`DI/EhrMeasures.cs:667`) has no caller and no window edits the thresholds; the measure report only makes temporary tables |
| `hiequeue` | other areas | one insert inside appointment, patient and chart saves (M-B, M-C, M-D); the API's job `HieExport` empties it. `HieQueues.ProcessQueues`, `Update`, `Delete`: no reachable caller |
| `clinicerx` | program links (M-A) | only `BlankPlainTextClinicErxKeys` (`F/FormErxSetup.cs:513`) writes; in [setup lists, part 2](api-setup-lists-2.md). `Insert`, `Delete`: no caller |

What the rough count hides: `CodeSystems.cs` writes `cpt` (`DI/CodeSystems.cs:98,107`), and `ehrcode` is replaced by renaming a table (`DI/EhrCodes.cs:2637-2657`).

### 2.2 The parts, in the order to build and switch on

Each part is one `ApiArea` and one area feature, switched on when it is served and reviewed. No part waits for a later one.

| Order | Part | Tables | Waits for |
|---|---|---|---|
| 1 | G3 Perio | 2 | nothing |
| 2 | G7a Dental school | 10 | nothing: the appointment window's Requirements saves by itself |
| 3 | G4b Orthodontic chart and hardware | 8 | the lock (`getOrthoChartLock`, `setOrthoChartLock`, M-C); the columns' setup also writes `displayfield` (M-A) |
| 4 | G1 History lists and vital signs | 8 | nothing; the sheet and eForm import (M-H) calls the new import operation |
| 5 | G2 Prescriptions | 3 | G1 (`medicationpat`); `pharmclinic` (M-A) |
| 6 | G4a Tooth chart marks | 1 | the release of M-B, M-D and M-E |
| 7 | G5 EHR records and setup | 24 | G1: two saves create a medication |
| 8 | G6 Labs | 17 | G5 (`ehrmeasureevent`); documents (M-H) for the medical labs' files |
| 9 | G7b Screening | 3 | sheets (M-H) and procedures (M-B): a screening sheet makes procedures |

**One writer:** when a part is on, the bridges write its tables through the same business methods, so they are routed with it. The HL7 service does not run then
([HL7-GUARD](../port-notes/HL7-GUARD.md)); the API takes the messages itself ([api-hl7.md](api-hl7.md)).

### 2.3 Dead writers of kept tables (no caller: remove, do not move)

`Diseases.DeleteAllForPt` (159); `PerioExams.CreateNewExam` (79) with `GetSkippedTeethForExam`; `PerioMeasures.Sync` (79); `MedicationPats.UpdateMedicationNumForMany` (314);
`RxPats.ClearFkey` (146, 156); `EhrMeasureEvents.InsertMany` (13); `EvaluationCriterions.Delete` (46; see bug 15); `ReqNeededs.Update`, `Insert`, `Delete` (30-48: only `Sync` is
used); `EhrLabResults.Insert` (22); `EhrLabSpecimenConditions` and `EhrLabSpecimenRejectReasons.DeleteForLabSpecimen` (30); `VaccineObses.Delete` (38);
`LabPanels.ResetTimeStamps` (109); `MedLabResults.DeleteAll` (165); `CodeSystems.Update` (46). Windows no code opens: `F/FormEhrPatientSmoking.cs` (its work is the Medical
window's Tobacco Use tab) and `F/FormEhrLabPanelImport.cs`. `MedicalOrders.Insert` cannot be reached: `F/FormEhrMedicalOrders.cs` has no Add and nothing sets `IsNew` in the two
order windows.

## 3. Writers

### 3.1 A patient's allergies, problems and medications (G1)

Opened from the Chart module (`MM/ControlChart.cs:625`) and the EHR window. Opening the Medical window logs MedicalInfoViewed `Patient medical information viewed`
(`F/FormMedical.cs:83`); `getChartHealthHistory` writes the same line, so the program calls it only once it stops writing its own. No signal. No date limit.

| Table | Permission, also the log's type | Log | Window |
|---|---|---|---|
| `allergy` | PatAllergyListEdit | `<definition> added`, `<definition> edited`, `<definition> deleted` | `F/FormAllergyEdit.cs:117,148,152` |
| `disease` | PatProblemListEdit | `<problem> added`, `edited`, `deleted` | `W/FrmDiseaseEdit.xaml.cs:163,182,193` |
| `medicationpat` | PatMedicationListEdit | `<name> added`, `edited`, `deleted` | `F/FormMedPat.cs:181,217,226` |

The line has the patient and no key. A medication's name is `medication.MedName`, or `MedDescript` when `MedicationNum` is 0. "Edited" is written on every Save, also with nothing
changed. A problem's delete is logged before the delete, the other two after.

- **Allergy.** The date is optional: `Please input a valid date.` The definition may be **changed** on an existing row; the log then names the new one. `Delete?`
- **Problem.** The definition is fixed. New ones come from Medical, Add (`F/FormMedical.cs:534-551`): several definitions, one row each, status Active and no dates, inserted
  before a decision support warning and deleted again (without a line) when staff cancel it. `Please fix date.` Also `SnomedProblemType` (seven codes, `DI/Diseases.cs:294`).
  - Update refused (`VerifyCanUpdate`, `DI/Diseases.cs:260`) when a vital sign linked by `vitalsign.PregDiseaseNum` would fall outside the dates:
    `This problem is attached to 1 or more vital sign exams as a pregnancy diagnosis with dates:`, for each CRLF and its short date, then CRLF
    `Not allowed to change the active dates of the diagnosis to be outside the dates of the exam(s).  You must first remove the diagnosis from the vital sign exam(s).`
  - Delete refused (`VerifyCanDelete`, 241): `Not allowed to delete this problem. It is attached to <n> vital sign exams with dates including: `, CRLF and short date for at most
    6, `.`
- **Medication.** `MedicationNum` or only a description (eRx, imports). `RxCui` is copied from the list when added. Active while `DateStop` is empty, today or later
  (`IsMedActive`, `DI/MedicationPats.cs:272`). `Please fix data entry errors first.` `Remove this medication from this patient?  Patient notes will be lost.`
- **"Other" entries** (`DI/OtherEntryConverts.cs:94,174`; asked in `WpfControlsOD/Logic/OtherEntryConvertL.cs`): a saved row whose definition is named Other (any case) gets a
  listed definition; the typed text stays as reaction (note) or is cleared; with "merge" the row is set inactive and the patient's active row of that definition stays. Checks:
  `Only a saved allergy can be converted.`, `Pick an allergy from the list.`, `Pick an allergy other than Other.` (and for "problem"); a problem also `VerifyCanUpdate`. Log:
  `Allergy 'Other: <typed text>' converted to '<definition>'`, with merge `, merged with the patient's active allergy of that name (the converted entry was set inactive)`, then
  `.` A problem: the same with `Problem` and `problem`.

**Writers other than the windows** skip the window's checks and lines:

| Writer | What it does | Log |
|---|---|---|
| Sheet import, medical history (`F/FormSheetImport.cs:3218-3341`) | Y: reactivates the row there is, or adds one for the definition of that name. N: allergy inactive; problem Inactive **without** a stop date; medication `DateStop` **today**. Nothing is added for N | the import's one SheetEdit line, all rows changed |
| eForm import window (3343-3498) | adds by name (any case), else as Other with the text in `Reaction` or `PatNote` unless it is there; removed: allergy inactive, problem Inactive with `DateStop` yesterday, medication `DateStop` yesterday; a medication's strength into `PatNote`; a medication not in the list: `MedDescript` | the same line |
| eForm auto import (`B/EForms/EFormImport.cs:315-561`) | the same for allergies and problems; `allergiesNone` and `problemsNone` set all inactive, unless the form names one too (4.18) | one line per list, `Auto import from <source>:` CRLF and the changes: `Allergy added: <name>`, `Allergy added: Other (<text>)`, `Allergy set inactive: <name>`, `Problem ...` |
| HL7 (`B/HL7/MessageParser.cs`) | AL1: an active allergy unless there is one (785). OBX: an active medication unless there is one, provider = the patient's (1381). PRB: problems not in the message set Inactive, the message's one inserted or updated; a new one gets an `oidexternal` row (2030-2065) | none; Windows event log when verbose |
| Reconcile (4.3) | whole lists | none |
| Paperless Technology (`WpfControlsOD/Bridges/PaperlessTechnology.cs:335-361`) | adds a problem, or adds to its note | none |
| Vital signs (3.4), eRx (3.5) | a pregnancy problem; medications | none; 3.5 |

`ResetTimeStamps` (three classes) only refreshes `DateTStamp` after a reconcile. Maintenance: `AllergyWithInvalidAllergyDef` and `DiseaseWithInvalidDiseaseDef` attach rows
without a definition to `UNKNOWN ALLERGY` and `UNKNOWN PROBLEM`, made when missing (`DI/AllergyDefs.cs:362`, `DI/DatabaseMaintenances.cs:4194`); `MedicationPatWithInvalidMedNum`
makes the missing medications again **with their old numbers** (6205); `MedicationWithInvalidGenericNum` makes such a one its own generic (6249).

### 3.2 The practice's lists of allergies, problems and medications (G1)

**`allergydef`** (`F/FormAllergyDefEdit.cs`; permission AllergyDefEdit; no log, no signal). Checks in order: `Description cannot be blank.`; a UNII code and a medication together
`Only one code is allowed per allergy def.`; `UNII code has invalid characters: <them>` (allowed A-Z, 0-9); `UNII code must be 10 characters in length.` Names may repeat. Delete
(`DefIsInUse`, `DI/AllergyDefs.cs:115`) refused, `Cannot delete allergies in use.`, while `allergy`, `rxalert` or the preference `AllergiesIndicateNone` has it.
**Merge** (274; permission AllergyMerge; the first selected is kept) moves `allergy`, `reminderrule.CriterionFK` (criterion Allergy), `rxalert`, and the number inside
`ehrtrigger.AllergyDefNumList` (each number between spaces), then deletes. Log AllergyMerge, patient 0: `Allergy with name <merged> was merged with <kept>`.

**`diseasedef`** (`F/FormDiseaseDefs.cs`, `F/FormDiseaseDefEdit.cs`; permission ProblemDefEdit; signal Diseases). The Problems window saves the **whole list** (`Crud.Sync`) when
it closes, also by its X, if anything changed; in selection mode its Add inserts at once. Then one ProblemDefEdit line per edit, patient 0: `<name> added.`, `<name> deleted.`, or
only `<name>` for a change; none for a new order. `ItemOrder` is renumbered from 0 after a save (`FixItemOrders`; until 2026-12-23 also when the window opened, `DI/DiseaseDefs.cs:102`). Checks:
`Not allowed to create a Disease Definition without a description.`; a code another problem has, when picked: `Snomed code already exists in the problems list.`,
`ICD-9 code already exists in the problems list.`, `ICD-10 code already exists in the problems list.` Names may repeat. Delete refused,
`This problem def is currently in use and cannot be deleted.`, while the preference `ProblemsIndicateNone`, `disease`, `eduresource` or `familyhealth` has it (209).
**Merge** (517): `Choose two different problems to merge.`; `One of the problems no longer exists. Open the Problems window again and retry.` Moves `disease`, `rxalert`,
`eduresource`, `familyhealth`, `reminderrule` (criterion Problem), `ehrtrigger.ProblemDefNumList` (a number once), the preference `ProblemsIndicateNone` (signal Prefs), deletes,
and renumbers. Answers the counts of `DiseaseDefMergeResult`. Log ProblemDefEdit: `Problem "<discarded>" (#<n>) merged into "<kept>" (#<n>). Patient problems moved: <n>.` Other
writers: `F/FormSnomeds.cs:176` fills SNOMED CT codes from ICD-9 (one ProblemDefEdit line, also for 0:
`Map to ICD9 (SNOMED CT window): SNOMED CT codes added to <n> problem definitions from their ICD-9 codes.`); `F/FormSheetFieldCheckBox.cs:352` (`<name> added.`); the default
pregnancy problem (`DI/DiseaseDefs.cs:444`, `Pregnant added.`); the imports, which add by name with `ItemOrder` 0 and no line.

**`medication`** (`F/FormMedications.cs`, `F/FormMedicationEdit.cs`; permission MedicationDefEdit for Add, Import and Export; signal Medications). Add inserts a blank row before
the window opens; Cancel deletes it. A generic is its own `GenericNum`; a brand names a generic and keeps no notes. Checks:
`Not allowed to save a medication without a Drug Name.`; in a US culture an RxNorm another medication has:
`A medication in the medication list is already using the selected RxNorm.` CRLF `Please select a different RxNorm or use the other medication instead.` No RxNorm, and hiding a
generic with visible brands, are the window's questions. Save writes the row, then `medicationpat.RxCui` of every patient's row of it (`DI/MedicationPats.cs:263`), and logs only
a change of Hidden, MedicationDefEdit: `Medication '<name>' hidden.` or `unhidden.` Clicking the list's RxNorm cell saves the code the same way without the duplicate check
(`F/FormMedications.cs:290`). Delete (`IsInUse`, `DI/Medications.cs:291`), the first that holds: `You can not delete a medication that has brand names attached.`;
`Not allowed to delete medication because it is in use by a patient`; `... by an allergy`; `... by an education resource`; `... by an Rx alert`; the preference
`MedicationsIndicateNone`: `... by a medication`. No log.
**Merge** (573; `F/FormMedicationMerge.cs`; permission MedicationMerge): not from a generic that has brands
(`The medication you are merging from is a generic medication associated with other brands. Select a different medication to merge from instead..`). Moves `allergydef`,
`eduresource`, `medication.GenericNum`, `medicationpat`, `rxalert`; sets `medicationpat.RxCui` to the kept one's; `ehrtrigger.MedicationNumList`; deletes. Log MedicationMerge:
`Medications merged: <from> merged into <into>.` CRLF `Rows changed: <n>` (the rows of those five tables). Import from a file (`OpenPmsDental/Logic/MedicationL.cs:41`): generics
first, duplicates skipped; log Setup `Imported <n> medications.` It is inherited: kept, not extended. Rows made by themselves from an RxNorm code: an intervention
(`F/FormMedical.cs:1305`, `F/FormInterventionEdit.cs:206`), a reconcile (4.3), a received summary's allergies (`B/Misc/EhrCCD.cs:3388`): name from RxNorm, own generic, no log and
**no signal**.

### 3.3 Family health history (G1)

`F/FormFamilyHealthEdit.cs` (Medical, with EHR on). **No permission is checked**: `PatFamilyHealthEdit` is only the log's type ("There is no user interface in the security window
for this permission", `B/TableTypes/GroupPermission.cs:262`). Checks: `Relationship required.`, `Name required.`, `Problem required.` Log: `<PersonName> <Relationship> added`,
`edited`, `deleted`; the relationship by its code name.

### 3.4 Vital signs (G1)

`F/FormVitalsignEdit2014.cs:731`, `DI/Vitalsigns.cs`. No permission, log or signal. Checks in order: `Please enter a date.`; `Please fix date first.`;
`Exam date cannot be before the patient's birthdate.`; `Please fix height first.`; `Please fix weight first.`; `Please fix BP first.`; `Please fix Pulse first.` (each also when
negative); `Please select Height code first.`; `Please select Weight code first.` The save is 4.2. Codes are stored only when the code list has them: `WeightCode` 238131007
(above normal) or 248342006 (below); `BMIExamCode` 59576-9 with a percentile, which is -1 when none applies (`DI/Vitalsigns.cs:760-795`). Delete (`Delete?`): the exam's
`ehrnotperformed` row, then the exam; the pregnancy problem stays. An eForm adds an exam unless one with the same date and values is there (`B/EForms/EFormVitalSigns.cs:354`);
log EFormImport: `Vital signs added from <source>, taken <date>: <field> <value>, ...`

### 3.5 Prescriptions (G2)

`rxpat.RxType` is Rx, or a row that only says who opened a prescription monitoring report (LogicoyAccess, BambooAccess).

- **New:** RxCreate, checked by the Chart and Manage Rx, not by the window. From a template or blank (`F/FormRxSelect.cs:92-198`; no blank ones with EHR on).
- **Save** (`F/FormRxEdit.cs:233`): `Please fix data entry errors first.`; `Please select a provider.`; past the term date:
  `The provider selected has a Term Date prior to today. Please select another provider.`; a plug-in may refuse. Then the row, its log, and a `pharmclinic` row when the pharmacy
  and the clinic have none. Without RxEdit an existing one is read only. With `RxHasProc` off, `IsProcRequired`, `ProcNum` and `DaysOfSupply` are not touched.
- **Log**, key `RxNum`. RxCreate `CREATED(<date>,<drug>,<provider>,Disp:<disp>,Refills:<refills>)`. RxEdit, previous date `DateTStamp`, only when the row differs:
  `FROM(<date>,<drug>,<provider>,<disp>,<refills>)` CRLF `TO(<the same>)`; for a changed status also `Send Status of Rx <drug> changed from <old> to <new>`. `<provider>` is
  `RecordReferenceText.Of(Provider)`. New from Manage Rx also logs RxCreate `Created prescription.` (`F/FormRxManage.cs:165`).
- **From a template only**, not a blank one: a `medicationpat` row, and an `ehrmeasureevent` CPOE_MedOrdered whose `FKey` is it (4.4).
- **Print:** `SendStatus` Printed (unless queued or sent electronically), saved, printed, then RxEdit `Printed as: <date>,<drug>,<provider>,Disp:<disp>,Refills:<refills>`
  (`F/FormRxEdit.cs:326`; several at once in `F/FormRxManage.cs:94-147`).
- **Delete:** RxEdit; `Delete Prescription?`; log `FROM(...)` CRLF `TO('deleted')`, before the delete; also from the progress notes (`MM/ControlChart.cs:8703`). The
  `medicationpat` stays.
- **Monitoring report** (`DI/RxPats.cs:165`, from `WpfControlsOD/Logic/VendorDirect/PdmpLaunch.cs:73`): patient, user, the user's provider, clinic, today, type; no log.
- The automation trigger RxCreate runs afterwards, in the program.

**What stays the program's:** the calls to the eRx service (NewCrop, and DoseSpot unless the practice lets the server ask it: 4.18), its windows, consent, notification counts, and the timing (`ErxPollThrottle`):
when a patient is selected in the Chart, when the eRx window closes, and the menu's Refresh; DoseSpot on a thread. **What moves** is what the program writes from the service's
answer:

| Writer | Writes |
|---|---|
| Opening eRx (`MM/ControlChart.cs:7697, 7825`) | `erxlog`: patient, provider, user, the request without its credentials (`Erx.RedactForLog`); log RxCreate `eRx DoseSpot entry made for provider <abbr>` or `eRx entry made for provider <abbr>` |
| A prescription received (`B/WebBridges/Erx/Erx.cs:46`, from `NewCrop.cs:317`, `DoseSpot.cs:280`) | found by `ErxGuid` and patient: inserted (RxCreate `eRx automatically created: <drug>`) or updated (a changed status logs type None `ERX changed Send Status of Rx <drug> from <a> to <b>`); then its `medicationpat`, below. Directions over 255 characters: cut in `Sig`, whole in `PatientInstruction` and `medicationpat.PatNote`; notes cut, nowhere else; what staff entered here stays (`ErxTexts`, [text-lengths.md](text-lengths.md), section 5) |
| DoseSpot deleted one (`DoseSpot.cs:144-173`) | deletes `rxpat` and its `medicationpat`; two lines, user 0, source eRx: RxEdit `FROM(<date>,<drug>,<ProvNum>,<disp>,<refills>)` CRLF `TO 'deleted' change made by DoseSpot eRx.`; PatMedicationListEdit `<name> deleted by DoseSpot` CRLF `Pat note: <note>` |
| No longer active at the service | `medicationpat.DateStop`. DoseSpot: its date, else yesterday, PatMedicationListEdit `<name> DoseSpot set inactive`, source eRx (`DoseSpot.cs:292-327`). NewCrop: yesterday, no log (`NewCrop.cs:323`) |
| Medications sent to DoseSpot (336) | the `ErxGuid` of the `medicationpat`, and of the `rxpat` that had `Unsent<n>`, becomes `OD_SelfReported<id>` |
| DoseSpot's patient number (`DoseSpot.cs:29-61`) | `oidexternal`: the root once, one row per patient |
| An unknown NewCrop prescriber (`NewCrop.cs:298-309`) | a hidden provider `UNK`, "ERX UNKNOWN" (M-K's table) |

`InsertOrUpdateMedOrderForRx` (`DI/MedicationPats.cs:89`) finds the patient's row by `ErxGuid`. It sets `DateStart` to the prescription's date and `DateStop` to that plus
`MedDefaultStopDays` when not 0 (neither for a self-reported one), `MedDescript` = drug, `PatNote` = sig, `RxCui`, `MedicationNum` = the first medication with that RxCui, and the
provider and `IsCpoe` when a provider ordered. For a prescription made by hand a new row gets `ErxGuid` `Unsent<MedicationPatNum>`, written to both rows. `ErxGuid` tells the
origin: a whole number DoseSpot, a GUID NewCrop, `OD_SelfReported` sent by the program, `DS_PatientReported` reported there, `Unsent` made here, empty by hand.

### 3.6 Perio (G3)

`F/FormPerio.cs` with `UC/ContrPerio.cs`; the exam's own window `F/FormPerioEdit.cs`. Permission **PerioEdit with the exam's date** (its date limits apply; for a new exam: now).
`PerioEditCopy` only shows the Copy Previous button (`F/FormPerio.cs:632`).

**When rows are written.** Typing, clicking, the older voice commands and voice charting change only the chart in memory (`ListPerioMeasureItemsChanged`).
`ContrPerio.SaveCurExam` (703) writes, only when something changed, at: closing the window; selecting another exam; double-clicking an exam; Add; Copy Previous; Default;
Graphical; Save Image; the Show Previous boxes; a tooth skipped by a voice command; voice charting adding or finding today's exam (`F/FormPerio.VoiceCharting.cs:204`). At once
are written only: a new exam; skipped teeth (`ToggleSkip`, 924, and by voice); the exam's note, when its box is left; a delete. A computer that stops loses the readings since the
last save.

**Every 60 seconds** while charting (owner, 2026-12-22), once a reading has waited that long, the same save runs by itself (`ContrPerio.AutoSaveCurExam`,
`PerioAutoSave`; `F/FormPerio.AutoSave.cs`). The setting is in Perio Setup, `Save readings every`: 60 by default, 10 to 3600, 0 is off; `forksetting` key `PerioAutoSaveSeconds`,
permission Setup, one log line when it changes. The cell, the direction and voice charting stay as they are; no log line. A save that fails is tried again after as long, and the
readings stay on the screen. It ends with the window.

When another user changed or deleted the exam meanwhile, this save makes the new exam of `SaveCurExam` below, with its line `Perio exam created`, but without the message (owner,
2026-12-22: "Save as a new exam"). The chart and what the user is doing stay as they are, the list shows both exams with the new one selected, and a label under the list says
`Another user changed this exam. Your readings were saved as a new exam.` until an exam is selected or the window closes. While a mouse button is down, or a message or window is open
over the chart, the new exam waits, and is tried every second.

**`SaveCurExam`** (at the window's own moments) reads the exam. If it is gone, or its `DateTMeasureEdit` is not the one loaded:
`This perio exam has been altered by another user.  A new exam has been created and saved.`, and a new exam gets everything shown (bug 11). Else `DateTMeasureEdit` = now and
the exam is updated. Then for each changed (kind, tooth), and `BleedSupPlaqCalc` of each changed probing tooth: insert, update, or for a mobility of -1 delete. The update also
deletes other rows of the same exam, kind and tooth (`DI/PerioMeasures.cs:26`). Kinds CAL and AttGing are computed and never stored. Not measured is -1; a gingival margin below
zero is stored as 100 plus the amount (104 is -4).

**What a call per keystroke would cost.** A full probing exam is 192 numbers; with margins and bleeding 200 to 400 entries: as many calls, each with its permission check, ETag,
lock and two statements, and a wait after each number at the speed of speech. Today: nothing while charting, then one read, one update and about 64 row writes. **Proposed:**
`savePerioExam` with the changed rows, at the same moments and every so many seconds (4.5): one call instead of about 66 statements.

| Action | Writes | Log PerioEdit, the patient, no key |
|---|---|---|
| Add (`F/FormPerio.cs:75, 935`) | `perioexam`: today; provider = the user's, else the patient's secondary, else primary. Then SkipTooth rows | `Perio exam created` |
| Copy Previous (1052) | as Add, then every measure of the **last** exam listed, not the selected one; the note is not copied. Asks `A copy will be made of the previous exam.  Continue?` | `Perio exam copied.` |
| Default (1087) | as Add, then `PerioDefaultProbeDepths` (192 characters) as probing rows of the teeth not skipped | `Default perio exam created` |
| Edit (`F/FormPerioEdit.cs:44`) | date, note, provider | none |
| Delete (1108) | the exam, then its measures. `Delete Exam?` | `Perio exam deleted` |

*Skipped teeth of a new exam* (`F/FormPerio.cs:277`): those of the last exam; and, for a first exam or with `PerioSkipMissingTeeth`, the missing and hidden permanent teeth, but
not implants with `PerioTreatImplantsAsNotMissing`. `SetSkipped` (`DI/PerioMeasures.cs:90`) brings the SkipTooth rows (`ToothValue` 1, sites -1) in step with a list.

No signal: other computers see an exam when they open the window. Closing it also writes three user preferences (`userodpref`, M-K); Save Image makes a document (M-H).
Maintenance: `PerioMeasureDuplicateMissingTeeth` (7828), `PerioMeasureWithInvalidIntTooth` (7865).

### 3.7 Tooth chart marks (G4a)

`toothinitial.InitialType`: Missing, Hidden, Primary, ShiftM, ShiftO, ShiftB, Rotate, TipM, TipB (one row per tooth and type), Drawing and Text (any number). Chart module; **no
permission beyond the module's, no log, no signal**. Each button writes many rows, one or two statements each:

| Button (`MM/ControlChart.cs`) | Effect |
|---|---|
| Edentulous (2481) | all Missing rows deleted; 1 to 32 set Missing |
| Missing, Hidden, Not Missing, Unhide (2490-2533) | that type set or cleared for the selected teeth. `Please select teeth first.` |
| All Primary, All Permanent, Mixed (2746-2770) | Primary rows deleted; then 1 to 32; none; or 1 2 4 5 6 11 12 13 15 16 17 18 20 21 22 27 28 29 31 32 |
| Primary, Permanent (2772-2800) | Primary set; or cleared, a primary letter first turned into its permanent number |
| Apply movements (2538) | each filled box, each selected tooth: that movement set; 0 clears it. `Please fix errors first.` |
| Plus and minus (2600-2742) | added to the present movement (`AddMovement`, `DI/ToothInitials.cs:84`); a sum of 0 deletes the row |
| Clear all, Clear selected (2573-2598) | the six movement types of the patient, or of the selected teeth |
| Pen, eraser, colour changer (3489) | a Drawing inserted; the row with that segment deleted, or recoloured |
| Text: add, edit, move, recolour, delete (3271-3323, 3547-3573) | one Text row |

Other writers: an extraction completed or entered as existing sets the tooth Missing (`DI/Procedures.cs:2348, 4469`, `B/Db Multi Table/ChartModules.cs:2296`: inside M-B's
operations); HL7 (`B/HL7/MessageParser.cs:1902`); a dictated exam (section 7). Maintenance: `ToothChartInvalidDrawingSegments` (10732, also for one patient),
`ToothChartInvalidInitialTypes` (10775).

### 3.8 Orthodontic chart (G4b)

**The chart** (`F/FormOrthoChart.cs`; opened beside the program from Chart and Appointments). Permission OrthoChartEditFull or OrthoChartEditUser, both with the row's date. With
only the second and a signature column, a row another user entered is read only (`CanEditRow`, 842). One user holds a patient's chart: `patientnote.UserNumOrthoLocked` (M-C). A
4-second timer notices that someone took it, and saves at once.

- Opening with the lock inserts today's row when none has a value in the shown columns (101-112); leaving without values deletes today's empty rows (`DeleteRowsIfEmpty`, 1327).
- **Save** (`SaveToDb`, 1306): `OrthoCharts.Sync` (`DI/OrthoCharts.cs:126`), then `OrthoChartRows.Sync` (`DI/OrthoChartRows.cs:79`), both against the database as it is now. Only
  cells of columns that are display fields now. A new blank value is not stored; a value made blank deletes its cell; rows without any value are deleted. A new row's `UserNum` 0
  becomes the user.
- **Log**, OrthoChartEditFull, for a changed or blanked cell: `Ortho chart field edited. Field name: <field>` CRLF
  `Old value: "<old>"  New value: "<new>" OrthoChartRowNum: "<n>" <yyyyMMdd>`. For a signature: `Signature modified. <yyyyMMdd>` or `Signature deleted. <yyyyMMdd>`.
  **The last 8 characters must be the row's date**: the audit window reads them (`GetOrthoDateFromLog`, 239). A new value and a deleted row write no line today (bug 28).
- **Signature:** `<0 or 1>:<text>`, over the date (with the time when there is one), then each cell's name and value ordered by name (`GetKeyDataForSignatureHash`, 306). The API
  seals it when signatures move (owner, 2026-12-22).
- `orthochartlog` traces lost values. When the API saves the chart it writes that trace itself; the window's own lines (load, lock, timer) go to the program's log file. No
  operation.
- Maintenance: `OrthoChartFieldsWithoutValues` (6366), `OrthoChartDeleteDuplicates` (11274).

**Tabs and columns** (Setup, by the menu). `orthocharttab`: `F/FormOrthoChartSetup.cs:95`, whole list, `At least one tab must not be hidden.`, signal OrthoChartTabs.
`orthocharttablink`: the orthodontic chart's Display Fields (`F/FormDisplayFieldsOrthoChart.cs:436`; 4.6).

**Hardware** (`orthohardware`; Chart, Ortho tab; no permission, log or signal). Add (`MM/ControlChart.cs:9854`), for each kind picked: a bracket makes one row per selected tooth;
a wire one row for the upper and one for the lower teeth, `<first>-<last>`, each only with two or more teeth; an elastic one row, the teeth joined by **commas**. From a
prescription (10056): the same from its `ToothRange`. Copy to today (9944): the selected, or all shown, rows inserted again with today's date. Hide, Unhide and Delete: the
selected rows. Edit (`F/FormOrthoHardwareEdit.cs:54`): `Please enter a tooth.`, `Please enter teeth.`, `Invalid tooth number.`

**Kinds and prescriptions** (Preferences, Ortho; signal OrthoChartTabs when the window closes changed). `orthohardwarespec`: `Please enter a description.`; delete refused
`Already in use by patients. Hide instead of Deleting.` (`orthohardware`) or
`Already in use by Ortho Prescription. Hide instead of Deleting or unlink this Hardware Spec from Ortho Prescriptions.` (`orthorx`). `orthorx`:
`Please enter a description first.`, `Please select a hardware spec first.`; delete free. Up and Down number the list (kinds: within a type); until 2026-12-23 filling it did (bug 51).

### 3.9 EHR records and their setup (G5)

Shown only with EHR on (`ShowFeatureEhr`), except the vital signs and Setup, Chart, EHR. The EHR window (`F/FormEHR.cs`) opens from the Chart. **None of the patient's EHR windows
checks a permission or writes a log line**, except where the table says so; changing and deleting a measure event asks for EhrMeasureEventEdit in all of them, but for the referral of a sent summary
([ANS-ACCESS](../port-notes/ANS-ACCESS.md#six-permissions)). No signal, unless named.

| Table | Written from | Checks, exact messages | Delete |
|---|---|---|---|
| `ehrmeasureevent` | about 30 places, always a plain insert of a counted thing (below) | none | plain, by the lists of the EHR windows, no question, no log; in Measure Events (`F/FormEhrMeasureEventEdit.cs`; permission EhrMeasureEventEdit, as the lists): `Delete?` and a log line |
| `ehrnotperformed` | `F/FormEhrNotPerformedEdit.cs:261` | `Please enter a date.`; `Please fix date first.`; no reason is a question | `Delete?`; linked to a vital sign: `Deleting this will remove it from the vitalsign exam it refers to.` CRLF `Delete anyway?`, then that exam's link is set to 0 |
| `ehrcareplan` | `F/FormEhrCarePlanEdit.cs:50` | `Date invalid`; `Missing SNOMED CT goal` | free, no question |
| `encounter` | `F/FormEncounterEdit.cs:157`; the tool (below); `InsertDefaultEncounter` inside M-B's saves (`DI/Encounters.cs:28`) | `You must enter a valid date`; `You must select a code`; `You must select a provider` | `Delete?` |
| `intervention` | `F/FormInterventionEdit.cs:180`, `F/FormMedical.cs:1341` | `Please enter a date.`; `Please fix date first.`; `You must select a code for this intervention.` An RxNorm code not declined makes a medication instead (4.9) | `Delete?` |
| `ehramendment` | `F/FormEhrAmendmentEdit.cs:97`; inserted before the window opens (`F/FormEhrAmendments.cs:75`), deleted on Cancel; `FileName` by the scan (`B/Imaging/ImageStore.cs`, M-H) | `The date entered does not match the required format.`; `Please select an amendment source.`; `Please input a source name.`; `Please input an amendment description.` | `Delete Amendment?`; its file first |
| `ehraptobs` | `F/FormEhrAptObses.cs:91,103`, from the appointment | `Value type Address must be used with question TreatFacilityLocation.`; `Missing value code.`; `Missing value.` | free |
| `vaccinepat`, `vaccineobs` | `F/FormEhrVaccinePatEdit.cs:319` (4.8) | `Please fix data entry errors first.`; `Please select a vaccine.`; when not administered `Please enter documentation in the note.` | `Delete?`; the vaccine, then its observations |
| `ehrsummaryccd` | a file (`F/FormEhrSummaryOfCare.cs:451`); e-mail: the API | none | none |
| `ehrtrigger` | `F/FormCdsTriggerEdit.cs:508-535`; needs `cdspermission.SetupCDS` or SecurityAdmin (`F/FormCdsTriggers.cs:31`) | `Description cannot be blank.` | free, **no question** |
| `cdspermission` | `F/FormCDSSetup.cs:160`, opened with the same permission, one row a user; the missing rows are **inserted while the list is read** (`DI/CDSPermissions.cs:35`) | none | never |
| `reminderrule` | `F/FormReminderRuleEdit.cs:167` | `Please select a valid <criterion>.`; `Please input male or female for gender value.`; `Please input a valid lab result.`; four for an age (lines 199-215); `Reminder message must be shorter than 255 characters.` | free, no question |
| `eduresource` | `F/FormEduResourceEdit.cs:139` | `Please Select a valid problem, medication, or lab result.`; four for a lab result (149-164); `Please input a valid recource URL.` | `Delete this educational resource?` |
| `ehrprovkey` | `DI/EhrProvKeys.cs:138` `SaveChecked`, 175 `DeleteChecked`; permission **Setup, checked in the method** | `Please enter the provider's last name and first name.`; `Invalid year, must be two digits.`; `No provider has the last name '<l>' and the first name '<f>'. Enter the names exactly as they are in the provider's record, or add the provider first.` | `Delete?`; the last row turns `IsAlertRadiologyProcsEnabled` off, as the first one turns it on (signal Prefs) |
| `oidinternal` | `F/FormOIDRegistryInternal.cs:145`, all rows; the missing kinds are **inserted while reading** (`DI/OIDInternals.cs:159`) | `Not a valid OID.  Use numbers separated by periods, such as 1.3.6.1.4.1.99999.1, with no leading zeros.` | never |
| `vaccinedef` | `F/FormVaccineDefEdit.cs:63` | `Blank fields are not allowed.`; `Please select a manufacturer.`; new only: `CVX Code already exists for the chosen manufacturer.` | `Cannot delete: VaccineDef is in use by VaccinePat.` |
| `drugmanufacturer` | `W/FrmDrugManufacturerEdit.xaml.cs:54` | `Bank fields are not allowed.`; new only: `Manufacturer with this code already exists.` | `Cannot delete: DrugManufacturer is in use by VaccineDef.` |
| `drugunit` | `W/FrmDrugUnitEdit.xaml.cs:54` | the same; `Unit with this identifier already exists.` | `Cannot delete: DrugUnit is in use by VaccinePat.` |
| `hieclinic` | `F/FormHieSetup.cs:186`, whole list against the database (`DI/HieClinics.cs:66`); permission Setup, by the menu | `<label of the folder box> cannot be blank.`; a folder the API cannot reach is a question | with the list |

- Setup, Chart, EHR opens without a permission and hides its buttons without Setup (`F/FormEhrSetup.cs:31-48`); the menu logs Setup `EHR`, or `HIE`, whether or not anything
  changed.
- **`ehrmeasureevent` inserts:** CurrentMedsDocumented and TobaccoUseAssessed (`F/FormMedical.cs:1146, 1290, 1386`), CPOE_MedOrdered (`F/FormRxSelect.cs:180`), CPOE_LabOrdered
  and CPOE_RadOrdered (`F/FormEhrLabOrders.cs:150`), MedicationReconcile (`F/FormMedicationReconcile.cs:205`, `F/FormReconcileMedication.cs:404`), EducationProvided,
  ElectronicCopyRequested and ElectronicCopyProvidedToPt, ClinicalSummaryProvidedToPt, SummaryOfCareProvidedToDr and ...DrElectronic, ReminderSent, PatientList (on opening the
  list), ClinicalInterventionRules (on **closing** Decision Support). Recall reminders and the HIE export are the API's already. `FKey` names the record (a `refattach`, a lab, a
  medication).
- **Measure event, edit.** Checks `Please enter a valid date time.`, `Please fix data entry errors first.` Log EhrMeasureEventEdit, only when the text or date changed:
  `EHR Measure Event was edited.  More Info was changed.  Date was changed from: <a> to: <b>.` Delete: `Ehr Measure Event was deleted.  Date: <d>  Type: <type>`
  (bug 22, fixed).
- **Decision support permissions.** Only changed rows. Log SecurityAdmin, patient 0: `CDSPermChanged,U:<UserNum>,` and T or F for SetupCDS, ShowCDS, ShowInfobutton,
  EditBibliography, ProblemCDS, MedicationCDS, AllergyCDS, DemographicCDS, LabTestCDS, VitalCDS.
- **Provider rows.** Log Setup: `EHR reporting row added: <names, year>.`, `... deleted: ...`, `... changed from <a> to <b>.`, or `... saved, names and year unchanged: ...`; the
  preference's change is named in the same line (`GetLogText`, `DI/EhrProvKeys.cs:205`).
- **Encounter tool** (`F/FormEncounterTool.cs:143`; permission SecurityAdmin, by EHR Settings): one INSERT ... SELECT, an encounter for each patient, provider and day with a
  completed procedure in the range, unless that code is there; note `Encounter auto-generated by Open PMS - Dental based on completed procedure information.`
  (`DI/Encounters.cs:57`).
- **CPT import** (`DI/CodeSystems.cs:69`; Setup; on a thread): a new code inserted, an existing one's text and versions updated; then `codesystem.VersionCur`; signal EhrCodes.
- **Value sets** (`DI/EhrCodes.cs:2602`; Setup): the release's three files, checked as a whole; the codes go into a new table that is **renamed** over `ehrcode`, so readers see
  the old set or the new one; then `forksetting` with the release and a long Setup line (`GetLogText`, 2788). Signals EhrCodes and Prefs. It needs CREATE, DROP and RENAME rights.

### 3.10 Labs (G6)

- **`ehrlab` and its eight tables.** `EhrLabs.SaveToDB` (`DI/EhrLabs.cs:661`): finds the lab by placer number and universal ID, else by filler number and ID, and takes its key;
  inserts, or updates and deletes all its notes, results, copies, clinical information and specimens (with their conditions and reject reasons); inserts them again. Called by Lab
  Orders: Add, Edit and Import (`F/FormEhrLabOrderEdit2014.cs:618`, `F/FormEhrLabOrders.cs:119,151`) and the e-mail preview's import (`F/FormEhrLabOrderImport.cs:182`). Refusals
  of the edit window begin `Unable to save current Lab Order for the following reasons:` (lines 425-470). Delete:
  `This will delete the entire lab order and all attached lab results.  This cannot be undone.  Would you like to continue?` An import marks the lab `IsCpoe` when the user is a
  provider with an `ehrprovkey` row.
- **`ehrlabimage`** (`F/FormEhrLabImageEdit.cs:174`): all rows of the lab deleted, then one with `DocNum` -1 when waiting, or one per document.
  `'Waiting for Images' is only allowed if there are no images currently attached.` and more.
- **`labpanel`, `labresult`** (`F/FormEhrLabPanelEdit.cs`, `F/FormEhrLabResultEdit.cs`): `If specimen code is entered, then specimen location must be entered.` and the reverse;
  results only on a saved panel; `Please input a valid date.` Deleting a panel deletes its results. **`medicalorder`**: `Please enter a description.`; delete refused
  `Not allowed to delete a lab order that has attached lab panels.`; Attach and Remove write `labpanel.MedicalOrderNum`.
- **`medlab`** and its four tables: the HL7 service (`B/HL7/MessageParserMedLab.cs:35`), one message at a time: finds the patient (and keeps their lab number in `oidexternal`),
  facilities added when new (`DI/MedLabFacilities.cs:11`), order, results, specimens, attachments, and a document for each file inside the message (M-H); then the archived
  message's path (`OpenPmsDentalHL7/ServiceHL7.cs:451`). In the window (`F/FormMedLabEdit.cs`): the patient of all orders of the specimen, moving their files and documents
  (431-527; no log line); the ordering provider of all (294); Delete (`DI/MedLabs.cs:213`): attachments, specimens, results, orders, then the documents and files. Once in a
  database's life, Medical Labs reads old messages again (`F/FormMedLabs.cs:44`, `MedLabReconcileDone`).

### 3.11 Dental school (G7a)

| Table | Writers | Permission | Checks and delete |
|---|---|---|---|
| `schoolclass` | `F/FormSchoolClassEdit.cs:53` | Setup, menu; logs `Dental School Classes` | `Please fix data entry errors first.`; `Please enter a graduation year.`; delete refused `Class already in use by providers.`, `Class already in use by 'requirements needed' table.` Signal DentalSchools |
| `schoolcourse` | `F/FormSchoolCourseEdit.cs:52` | Setup, menu; `Dental School Courses` | none; `Course already in use by 'requirements needed' table.`, `Course already in use by 'student requirements' table.` Signal DentalSchools |
| `reqneeded` | `F/FormReqNeededs.cs:211`, whole list (`Crud.Sync`) | Setup, menu; `Requirements Needed` | `Please enter a description first.`; the same description, class and course: `Requirement already exist.` A delete is allowed while students completed it: `Requirement is already in use by student(s) with grade point(s) attached.` is a question |
| `reqstudent` | `F/FormReqAppt.cs:228` (4.12); `F/FormReqStudentEdit.cs:120` | none | an instructor changes only unassigned ones or their own; a student only their own, and not date or instructor (`Students may only edit their own requirements.`); `Date is invalid.`; delete: bug 17 |
| `gradingscale`, `gradingscaleitem` | `F/FormGradingScaleEdit.cs:140`; inserted before the window opens | Setup, by the window that opens it | `Please input a description.`; `The selected grading scale description is already used by another grading scale.  Please input a unique description.`; items deleted unless it is a pick list; read only while an evaluation uses it. Delete: `Grading scale is in use by: <EvaluationDef, EvaluationCriterionDef, Evaluation, EvaluationCriterion>`. An item: `Grade Number is a required field and cannot be empty.`, `Grade Number is not in a valid format. Please type in a number.` |
| `evaluationdef`, `evaluationcriteriondef` | `F/FormEvaluationDefEdit.cs:229` (4.13) | the same | `A school course must be selected for this evaluation def before it can be saved.`; `A grading scale must be selected ...`; a criterion: `Description cannot be blank.`, a number for points |
| `evaluation`, `evaluationcriterion` | `F/FormEvaluationDefs.cs:108`, `F/FormEvaluationEdit.cs:347` (4.13) | an instructor, or AdminDentalEvaluations (`MM/FormOpenDental.cs:6149`) | `Please fix data entry errors first.`; `Please enter a date.`; `Please attach a student to this evaluation.`; the override must be a number |

Only the menu's log lines exist; no line for a row.

### 3.12 Public health screening (G7b)

`F/FormScreenGroups.cs`, `F/FormScreenGroupEdit.cs`, `F/FormScreenEdit.cs`. No permission, log or signal (opening a patient from the group needs PatientEdit).

- **`screengroup`**: inserted when the window opens; Cancel deletes it with its screenings. `Description field cannot be blank.`, `Date invalid`. The list deletes only an empty
  one: `Not allowed to delete a screening group with items in it.`; the group's own Delete takes the screenings and their sheets (`DI/ScreenGroups.cs:52`).
- **`screenpat`**: Add inserts at once (`Cannot add patient already in screen group.`); the rest of the list, also removed patients, on Save (`Crud.Sync`).
- **`screen`**: one at a time, by the plain window or, with `ScreeningsUseSheets`, from a sheet (`DI/Screens.cs:35`, which fields are read and how). **Filling the grid deletes**
  screenings whose sheet is gone (`F/FormScreenGroupEdit.cs:189`). Deleting a screening sheet deletes its row (`F/FormSheetFillEdit.cs:2696`). Editing a patient rewrites the
  birth date, age, gender and grade of their screenings (629-637).
- A sheet's chart makes and completes procedures (`Screens.ProcessScreenChart`), with their own lines (`... set complete during screening.`): M-B's.

## 4. Saves

Order of each operation: checks of everything, then linked rows, then the parent, then log, signal, event. Nothing rolls back; "stop" says what a failure part-way leaves. Every
update and replace takes If-Match, every create and batch an Idempotency-Key.

**4.1 Medical, Save** (`F/FormMedical.cs:1352`) → **`saveMedicalHistory`** `{SmokingSnoMed, Premed, MedUrgNote, Note{Medical, Service, MedicalComp}, MedsDocumented}`: 1 `patient`
(three columns); 2 `patientnote`; 3 Yes: an `ehrmeasureevent` CurrentMedsDocumented unless today has one (its code from the value sets; without them
`Current medications documented was not recorded: ...`); No: the "not performed" row was saved in its own window, and today's event is deleted. The three lists are saved row by
row before. Until M-C is on, 1 and 2 go through M-C's `updatePatient` and `updatePatientNote` when served, else directly.

**4.2 Vital signs, Save** (`F/FormVitalsignEdit2014.cs:825`) → **`saveVitalsign`** `{Exam, IsPregnant, DiseaseDefNum, NotPerformed}`: 1 pregnant and no link: a problem of that
definition, active from the exam's date; with a link: the date must lie in it, else `This exam is not within the active dates of the attached pregnancy problem.`; no definition:
`This exam must point to a valid pregnancy diagnosis.`; 2 "not performed" unticked: that row deleted; 3 the exam. Stop: a problem without an exam. The "not performed" row and
interventions are still saved in their own windows; a new exam that is cancelled leaves them, as today.

**4.3 Reconcile** (`F/FormReconcileMedication.cs:347`, `F/FormReconcileAllergy.cs:462`, `F/FormReconcileProblem.cs:446`; from a received summary) →
**`reconcilePatientMedications`**, **`reconcilePatientAllergies`**, **`reconcilePatientProblems`** `{Keep[], New[]}`: 1 every active row not in the list is stopped (medication
`DateStop` yesterday; allergy inactive; problem Inactive); 2 `DateTStamp` of the active rows; 3 a missing definition or medication (by RxNorm, SNOMED CT) is made; 4 the new rows, a
medication's provider 0; 5 medications: an `ehrmeasureevent` MedicationReconcile; problems: signal Diseases. An empty list is allowed only with `StopAll: true`. No log today; the
API writes the lists' usual lines (question 1). Kept means by row number (bug 2).
An allergy's New item also takes an optional **`UniiCode`** (bug 117): ten capitals or digits, left out or null when there is none, never an empty text. The API finds the definition by the medication, else the UNII, else the
name, by the rules of [What the summary of care says](od-service-jobs-api.md#what-the-summary-of-care-says), and stores the UNII only in a definition that it makes without a medication. The program sends it.

**4.4 New prescription** (`F/FormRxSelect.cs:148-181`, `F/FormRxEdit.cs:281-304`) → **`createRxPat`**, extended: 1 `rxpat`; 2 `pharmclinic` when missing; 3 log; with `RxDefNum`:
4 `medicationpat` (`IsCpoe` and provider when the user is a provider), its `ErxGuid` into both rows; 5 the event CPOE_MedOrdered. Stop: a prescription without its medication; the
retry finishes it. **`updateRxPat`**: row, `pharmclinic`, lines. **`printRxPats`** `{RxNums}`: status and lines, after the printer took them.

**4.5 Perio** → **`savePerioExam`** `PUT /perioexams/{n}/Measures` `{Measures: [{SequenceType, IntTooth, values}], Note}` with If-Match on the exam (its ETag covers
`DateTMeasureEdit`): 1 checks (kinds not CAL or AttGing, teeth 1 to 32, no kind and tooth twice, PerioEdit by the exam's date); 2 rows: replaced, inserted, a mobility of -1
deleted; 3 `DateTMeasureEdit`, `Note`. Answers the exam and ETag. 412: the program saves a new exam with **all** its readings (bug 11). Stop: some teeth saved; the same call
finishes it, as rows are set, not added.
**`createPerioExam`** `{PatNum, SkippedTeeth, Measures | CopyFrom}` serves Add, Default and Copy Previous, with their three lines by `Kind`. **`setPerioExamSkippedTeeth`**.

**4.6 Orthodontic chart, Save** → **`saveOrthoChart`** `PUT /patients/{n}/OrthoChart` `{Rows: [{key, date, provider, user, signature, Cells}], FieldNames, ReleaseLock}`: refused
(409 `not_locked_by_you`) unless the user holds the lock; permission by each changed row's date; then cells, rows, log lines (3.8), empty rows, and last the lock (bug 28).
`FieldNames` are the shown columns: cells of others are never deleted. Stop: some cells; the call can be sent again.
**`replaceOrthoChartTabs`**. **`saveOrthoChartColumns`** `{DisplayFields, Tabs: [{key, Fields}], DeletedFields}` (`F/FormDisplayFieldsOrthoChart.cs:436`): `displayfield` rows
inserted or updated, those in no tab deleted, then the links; one signature field at most (`Only one display field can be a signature field. ...`); links of hidden tabs stay;
signals OrthoChartTabs, DisplayFields.

**4.7 Tooth marks** → **`setToothMarks`** `POST /patients/{n}/ToothMarks` `{ClearTypes[], Changes: [{ToothNum, InitialType, Set | Add | Clear, Movement}]}`: one call a button.
`Set` replaces that tooth's row of the type (0 movement clears it), `Add` adds on the server. Drawings and texts: the plain operations. The eraser and recolour name the row.

**4.8 Vaccine, Save** → **`saveVaccinePat`** `{Vaccine, Observations: [{..., Group}]}`: the vaccine; its observations deleted and inserted; then `VaccineObsNumGroup` = the key of
the first of its group. Also the patient's `VacShareOk` from the vaccines window (M-C).

**4.9 A code that is a medication** (`F/FormMedical.cs:1302`, `F/FormInterventionEdit.cs:204`) → **`findOrCreateMedication`** `{RxCui}`: finds it, or makes one named by RxNorm;
signal Medications. Then the medication window's own create.

**4.10 Results of the eRx service** → **`syncErxPrescriptions`** `{PatNum, Service, Prescriptions[], Deleted[], Stopped[], SelfReported[]}`: the program asks the service and maps
users to providers; the API does the matching, rows and lines of 3.5 in one call and answers the new prescriptions (for the automation) and whether anything changed.
**`setErxGuids`** after sending. **`recordErxOpened`**, **`recordPdmpAccess`**: one row and line each. **`setOidExternal`** `{IDType, IDInternal, IDExternal, rootExternal}`:
insert or update, one per root and number.

**4.11 Lab order, Save** → **`saveEhrLab`**: the whole object (3.10), with `Event` Lab or Rad for a new one (`F/FormEhrLabOrders.cs:140`, by the LOINC class). 409 `newer_result`
when the stored one is newer (bug 19). **`setEhrLabImages`**. Medical labs: **`importMedLabMessage`** (the service that receives the files
hands over the message, [HL7](api-hl7.md#51-operations-needed)), **`moveMedLabsToPatient`**, **`setMedLabProvider`**, **`deleteMedLabReport`**.

**`reconcileMedLabs`** (specified at `b00f88fcf1e0`; `MedLabs.Reconcile`, `F/FormMedLabs.cs:44`): the medical labs without a patient, read again from their messages, once in a database's life, for the files inside them. No body.
Permission `ChartModule`.

1. *When:* the preference `MedLabReconcileDone` is off and images are not kept in the database (`AtoZfolderUsed`); else nothing is done (answer: zeros). The window asks first, with the number of labs without a patient.
2. *Read:* every `medlab` with `PatNum` 0, and once for each different `FileName` the message's text, that path under the image folder. **All** messages are read and checked before the first is written
   ([HL7](api-hl7.md#8-bugs-found), bug 32). A name that leaves the folder is a message that cannot be read (bug 74).
3. *Each message* is handled as one that arrives now (`MessageParserMedLab.Process`, `importMedLabMessage`): the patient of its PID segment when there is one now, else none; new `medlab`, `medlabresult`,
   `medlabspecimen`, `medlabfacattach` (and `medlabfacility`) rows; for each file inside it a `document` and the file, in the patient's folder or, without a patient, in `MedLabEmbeddedFiles`. The new orders keep the
   message's `FileName`.
4. *Then* the old orders of the messages that were read are deleted, with the orders without a patient of the same specimen that are not new: attachments, specimens, results, orders, then their documents and files.
   A file that another document names stays. An order whose message cannot be read, or is refused because it is built wrong, **stays as it is** (bug 72) and counts as failed. When no HL7 definition is on, or
   the image folder cannot be reached, it stops before anything is written, and the preference stays off (HL7, bug 38).
5. *Last:* `MedLabReconcileDone` is set, also when some messages failed, and signal Prefs. Stopped in the middle, it can be run again: orders of the first run that have no patient are read and replaced like the old ones;
   those it gave to a patient must not be made a second time (the program makes them twice).
6. *Answer:* the orders read, the orders made, the messages that failed, the files that could not be stored or deleted. The window shows the sum of the failures after `Number failed:`, and
   how many messages gave another name or birth date than the chart they went into by its number (`MessagesDiffering`; no alerts, HL7 bug 45).
7. *Log:* the program writes the MedLabNum of the labs whose message could not be read, in one line of its log file. The API writes one, for no patient, with the four numbers, as for its other deletes
   ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)); never a path or a name.

**4.12 Requirements of an appointment, Save** (`DI/ReqStudents.cs:170`) → **`saveAppointmentRequirements`** `{AptNum, Items[]}`, with AppointmentEdit, or AppointmentCompleteEdit for a completed one ([2026-12-26](../decisions/owner-questions.md#six-permissions-add-user-and-the-unearned-list-2026-12-26)): removed rows deleted; all of the appointment
detached; the listed ones inserted or updated.

**4.13 Evaluations** → **`saveEvaluationDef`** (form and rows, order 0..n; the rows are saved one by one today, in their own window), **`copyEvaluationDef`** (title + `-copy`),
**`startEvaluation`** `{EvaluationDefNum}` (copies the form: today, the user as instructor), **`saveEvaluation`** (rows, then the evaluation with the grades the window computed
and the overrides), **`deleteEvaluation`** with its rows. **`saveGradingScale`** (scale and items). A new form, scale or evaluation is no longer inserted before its window:
Cancel writes nothing.

**4.14 Screening** → **`saveScreenGroup`** `{Group, Patients[]}`; **`saveScreenFromSheet`** `{SheetNum}`; **`deleteScreenGroup`** with patients, screenings and sheets. The
clean-up while filling the grid becomes part of deleting the sheet, in the API.

**4.15 Lists saved whole:** `replaceDiseaseDefs`, `replaceReqNeededs`, `replaceHieClinics`, `replaceCdsPermissions` (changed rows only), `replaceOidInternals`,
`replaceOrthoChartTabs`.

**4.16 An import's history part** → **`importHealthHistory`** `{PatNum, Source, Allergies[], Problems[], Medications[], Vitals}`, each item
`{Do: Add | Stop | Reactivate | SetNote, Key, DefNum, Name, Text}`: used by sheets, eForms (both ways), HL7 and the file bridge. The API finds or makes the definition by name
(any case) or "Other", skips what is there, does what is stopped before what is added, and writes the lines of 3.1 for its `Source`. It does not check the pregnancy dates, as today. M-H's import calls it once.

**4.17 Merges, tools:** `mergeAllergyDefs`, `mergeDiseaseDefs`, `mergeMedications`, `fillDiseaseDefSnomedCodes`, `importMedications` `{Rows}`, `importCpts` `{Version, Rows}` and
`importEhrValueSets` (files, a job with progress), `createEncountersFromProcedures` `{DateFrom, DateTo, Code}`. Order in a merge: preference, linked rows, definition last;
stopped, it can be run again.

**4.18 What the import of a form points out, and what it leaves to staff** (owner, 2026-12-27: "Point out similar names", "Don't pre-tick stops", "Show text of Other"). The rules are the program's
(`B/EForms/NameLikeness.cs`, `B/EForms/HealthImportMatch.cs`); an import that the API carries out itself follows the same ones.

*Similar names, decided.* An entry that a form adds to the allergies, medications or problems is compared with what the patient has now (an "Other" entry by its text) and, when the practice's list does not have the name
itself, with the names shown in that list. When it looks almost like one of them, the import window says so in the row's Import Value, below what the row does: `Looks almost like "Ibuprofen", which the patient has.` It is a hint only: it
sets no tick, takes none away and is never sent or stored as an answer. "Almost" means:

1. Upper and lower case, accents, spaces and punctuation don't count. Neither does a strength: a number with its unit (200 mg, 10-325 mg, 0.5 %), and for a medication also a bare number.
2. The words are compared one by one. A word of fewer than five letters, or one with a digit in it (B12), must be the same. A longer one may have one difference (a letter more, less or other, or two neighbours swapped) for
   each three letters of the shorter word, at most three; only one when the first letter is another.
3. Names with a different number of words are compared as if they were written without spaces.
4. A name that is the same (any case, spaces around it) is not "almost": it is the entry the patient has (bugs 106 to 115). A name that differs by its strength alone is pointed out.
5. A name that contains the other one is pointed out too (owner, 2026-12-27): all words of the shorter name stand side by side in the longer one, each written the same (Penicillin and Penicillin V Potassium; Lisinopril and
   Lisinopril 10 MG Oral Tablet). The shorter name has three letters or more, and is not "Other".

*Stopped entries, decided* (owner, 2026-12-27). What the patient has as inactive (an allergy or problem that is not active, a discontinued medication) is compared as well, and the hint says so:
`Looks almost like "Codeine", which the patient has as inactive.` For the same name: `The patient has it as inactive.` A name that the patient has both active and inactive counts as active.

*The Reconcile windows, decided* (owner, 2026-12-27). Reconcile Medications, Allergies and Problems show the same hint below the name of an incoming entry, in the list of what came in and in the list that is saved. An entry that the
patient has already, by its code or its name, gets none: it is not added. One that the practice's list has under another name, found by its code, is not compared with that list.

So Ibuprofen and Ibuprofin, Xanax and Zanax get a hint, and so do different medicines that look alike: hydroxyzine and hydralazine, prednisone and prednisolone, quinine and quinidine. A hint therefore never says that two
names mean the same. Clonidine and Klonopin get none, nor do bupropion and buspirone: too much of the word differs. Among 176 much used medicines three pairs look almost alike, so that hint stays rare.

*An eForm that is imported by itself* (4.16, `EFormAuto`) does what it did without the hint. It makes no alert and no task; what it tells staff is the message to the user who saved the form and the form's line in the Audit Trail
(permission `EFormImport`), with what was not imported. The hint is a line in both: `Check the name of allergy "Penicilin". Looks almost like "Penicillin" in the list.` An import by staff leaves it out of its line: they saw it in the window.

*Stops without a tick, decided.* A medication that the form lacks is ticked to be marked inactive only when the form is known to have shown it to the patient:

- The form was filled in the program (`eform.Status` None). Then `EFormFiller` filled it from the chart, and the layout that is stored with the filled form (`PrefillCol1`, in the field's `ValueLabel`) says whether the medication list was
  filled too. The definition is not asked: it may have been changed since.
- The medication was not entered or changed after the form (`medicationpat.DateTStamp`, `eform.DateTimeShown`).

Everything else counts as an empty list, also a form filled on another device or by another program (`Status` Filled): the stored form does not say what it showed. The row is listed as `(not on the form)`, `(tick to mark inactive)`. The program stores an
empty list the same way whether the patient ticked None or left it alone, so None on such a list is offered without a tick too.

*An eForm that is imported by itself* never touches medications, so it stops none. When its list lacks medications that the patient has, the message and the Audit Trail name them, in a line of their own: those that the form had
shown, `Medications left in the chart (the patient removed them from the form): Lisinopril` (owner, 2026-12-27: "Yes, tell staff"), and those that it is not known to have shown.

*Allergies and problems:* the same can happen, but only with a form filled elsewhere, or with an entry that came into the chart or was changed after the form. In the program their boxes are always filled from the chart, with no setting
against it, and an eForm that is imported by itself is always one of these, imported at once. In the other cases an empty check box and a problem that is not in the typed box are listed without a tick; None and a No that the patient chose are answers and are ticked as before (None beside an entry: below). A sheet stops by a No only, which is an answer.

*None beside an entry, decided.* The fill window lets nobody save None together with an allergy (a ticked box, a Yes, or typed text), but a form that was filled elsewhere can say both. It contradicts itself, so a person asks the
patient. The entry counts and is imported as if None were not ticked; None stops nothing. The import window has a row in red, `None, and an allergy`, `(the form says both: ask the patient)`, which cannot be ticked; what the patient has and the
form does not name is listed with `None`, `(tick to mark inactive)`, without a tick. An import by itself, direct or through the API, names it in the message and the Audit Trail:
`Allergies: the form says both None and an allergy. Left in the chart: Pollen`. There, a field that was hidden from the patient is no entry. Problems the same.

*An allergy or problem that the patient erased* from the typed box (owner, 2026-12-27: "Point it out", and for problems "Yes, same as allergies"). An allergy stayed active and nobody was told; a problem was ticked to be stopped. The import window lists it as `(removed)`, `(tick to mark inactive)`, without a tick, only when the form had
shown it (as above) and the box can hold it. A problem that the form is not known to have shown is listed as `(not on the form)`, without a tick too. In an eForm that is imported by itself nothing is stopped, and the message and the
Audit Trail name them, `Allergies left in the chart (the patient removed them from the form): Penicillin`, also when the emptied box is all that the form has to import.

*Text of Other, decided.* Reconcile Problems shows a problem of the patient that was entered as Other with its text, "Other - Vertigo", as the import window does. The list below it has the text in its Notes.

### 4.18 The prescribing service: the keys, and the server's own way

*Built, and off with the area.* The program no longer reads the credentials of DoseSpot and NewCrop from the database once the area is the API's. There are two ways to DoseSpot, and the practice chooses with a setting of the
eRx link, `DoseSpot Through Service` (eRx Setup, the DoseSpot tab, "The server contacts DoseSpot (keys stay on the server)"; off at first). NewCrop has the first way only.
Once the area is read through the API too, DoseSpot has the second way only, whatever the setting says ([READS-CLINICAL](../port-notes/READS-CLINICAL.md), section 11).

**This computer asks** (the setting is off). `showErxCredentials` gives the credentials of one service and one clinic to a user with RxCreate, and records it. The program (`Api/Clinical/ErxService.cs`, `ErxKeys`):

- keeps them in memory only, for that user, service and clinic. They are in no log, exception, file or cached list, and the call is not kept to be sent again;
- forgets them, and the tokens it got with them, at log off, when another user signs in and when the program links are read again. An answer that arrives after that is used once and not kept;
- remembers the refusals `erx_off` and `not_configured` until then too, so it does not ask again for each patient.

A user without RxCreate is given none. For them the Chart asks neither service quietly: no counts on the eRx button and no new prescriptions, and no message. These come in with the next user who may prescribe, or with the
server's way. In Edit Patient the box DoseSpot Consent is then disabled and says which permission it needs.

**The server asks** (the setting is on; `ErxServer`):

| Where | Operation | What the program does |
|---|---|---|
| The Chart, quietly (patient selected, eRx window closed, Refresh) | `refreshErx` | shows the counts, runs the automations of new prescriptions, shows the chart anew when something changed. The server decides what is due. The button is red for `Incomplete`, `Rejected`, `Unreachable` and `Failed` only |
| The eRx button | `openErxPage` | an employee first picks whom they act for. Opens the address at once, only when it is a page of DoseSpot over HTTPS, and writes it nowhere. The server records the opening |
| Edit Patient, DoseSpot Consent | `shareErxMedicationHistory` | after the patient is saved, because the server sends the patient as stored. The consent is stored when that succeeded; otherwise staff read that the patient was saved and the consent was not |

**eRx Setup** asks the server whatever the setting says. Test Connection (`testErxClinic`) sends only what is on the screen and differs from what is stored; with another environment both keys go along, since no stored key is sent
there. Register (`registerErxClinic`) is sent once: when DoseSpot did not answer, staff read so and look there first. The server stores the ID and the key. NewCrop's test uses what is on the screen, as before.

*The setting was changed on another computer.* The API refuses with `not_by_server` or `by_server` before it did anything, and the program takes the other way once.

*Words for staff* are the API's `detail`, also at 502 and 503, for these six operations and their own codes only (`ErxServer.IsDetailForUser`).

*Fixed on the way:* a clinic that was registered lost its new ID and key when its window was closed with Cancel and eRx Setup was saved.

## 5. Operations

### 5.1 Permissions that do not fit

| Operations | Specification | The program | Use |
|---|---|---|---|
| `familyhealths` writes | PatFamilyHealthEdit | checks nothing; the type cannot be given in the Security window | ChartModule |
| `reqstudents` writes | AppointmentEdit; the sign-off AdminDentalInstructors | checks nothing but student and instructor (3.11) | `[]`, with the rules of 3.11 |
| `evaluations`, `evaluationcriterions` | AdminDentalEvaluations | instructors too | instructor (provider `IsInstructor`), who alone may add one, or AdminDentalEvaluations |
| `ehrtriggers` | Setup | `SetupCDS` or SecurityAdmin | the same |
| `screenpats` | PatientEdit | none | `[]`, as the other two |
| `rxpats` update | RxEdit | RxCreate is enough while the new prescription's window is open (it saves, prints, saves again) | RxEdit, or RxCreate for a row the same user made today |
| `orthocharts`, `orthochartrows`; `perioexams`; `periomeasures` | the names only | the date limit of the row's, or exam's, date | say so; `deleteOrthoChartRow`: Full with the row's date |
| `ehrmeasureevents` delete | EhrMeasureEventEdit | the same, also in the EHR windows' lists ([2026-12-26](../decisions/owner-questions.md#six-permissions-add-user-and-the-unearned-list-2026-12-26)) | as it is; the log line only from Measure Events |
| `medicationpats`, `allergies`, `diseases` through 4.16, 4.10 | the list permissions | imports and eRx check none of them | the import's own permission; RxCreate for eRx |
| `cdspermissions` | SecurityAdmin | Decision Support, Settings: `SetupCDS` is enough (`F/FormCdsTriggers.cs:31,90`) | `SetupCDS` or SecurityAdmin |

### 5.2 What is served and differs

| Operation | The service (`routes/core/health.rs`) | The program | Change |
|---|---|---|---|
| `updateAllergy` | `AllergyDefNum` is read only; the log names the old definition | may be changed; the log names the new one | make it writable |
| `updateDisease` | the refusal has no dates | 3.1 | add the exams' count and dates to the 409 `pregnancy_exams`; the program words it |
| `deleteDisease` | the same | the same | the same |
| `updateAllergy`, `updateDisease`, `updateMedicationPat` | no line when nothing changed | always a line | keep the service's: a recorded deviation |
| `createMedicationPat` | either number or text, never both | rows from eRx have both | allow both when `ErxGuid` is set (only 4.10 sets it) |
| `createDiseaseDef` | a name used already is refused (409); no log | names may repeat; `<name> added.` | `AllowSameName`; write the line; `ItemOrder` last is right |
| `createAllergyDef` | only the name is checked | also UNII and medication | the checks of 3.2, but the caller's input must not get stricter: only when a UNII code is sent |
| `createEhrMeasureEvent` | right | | none |
| `createRxPat` (N) | adds a medication always | only from a template | as 4.4 |

The specification's words to correct too: `deleteDisease` also through maintenance; `orthohardwares`: an elastic is teeth joined by commas, not a dash; `reqneededs` delete is not
refused; `ehrlabs` delete "with images": bug 20.

### 5.3 The list

| Group | Operations | State |
|---|---|---|
| Lists and gets | of `allergies`, `allergydefs`, `diseases`, `diseasedefs`, `medications`, `medicationpats`, `toothinitials`, `ehrmeasureevents` | S (16) |
| History writes | create, update, delete of `allergies`, `diseases`, `medicationpats`; `createAllergyDef`, `createDiseaseDef`, `createEhrMeasureEvent` | S (12), see 5.2 |
| Plain writes of section 6 | create, update, delete of every other resource of this area | N |
| `createRxPat`, `updateRxPat`, `deleteRxPat`, `createPerioExam`, `copyPerioExam`, `updatePerioExam`, `deletePerioExam`, `clearToothMovements`, `moveMedLabsToPatient` | 4.4, 4.5, 4.7, 4.11 | N, not enough |
| `periomeasures` create, update, delete; `vaccineobses`; the eight parts of `ehrlabs`; `orthocharts`, `orthochartrows`; `evaluationcriterion(def)s`; `gradingscaleitems` writes | one row at a time: the program does not use them once the saves of section 4 exist | N, not needed first |
| History | `saveMedicalHistory`, `saveVitalsign`, `importHealthHistory`, three `reconcilePatient...`, `convertPatientAllergy`, `convertPatientProblem`, `findOrCreateMedication` | X (9) |
| Practice's lists | `replaceDiseaseDefs`, `mergeAllergyDefs`, `mergeDiseaseDefs`, `mergeMedications`, `fillDiseaseDefSnomedCodes`, `importMedications` | X (6) |
| Prescriptions | `printRxPats`, `syncErxPrescriptions`, `setErxGuids`, `recordErxOpened`, `recordPdmpAccess`, `setOidExternal` | X (6) |
| Perio, teeth | `savePerioExam`, `setPerioExamSkippedTeeth`, `setToothMarks` | X (3) |
| Orthodontics | `saveOrthoChart`, `startOrthoChartDay` (today's row; empty rows removed), `replaceOrthoChartTabs`, `saveOrthoChartColumns`, `addOrthoHardwares`, `setOrthoHardwaresHidden`, `deleteOrthoHardwares`, `reorderOrthoHardwareSpecs`, `reorderOrthoRxs` | X (9) |
| EHR | `saveVaccinePat`, `replaceCdsPermissions`, `replaceOidInternals`, `replaceHieClinics`, `importCpts`, `importEhrValueSets`, `createEncountersFromProcedures` | X (7) |
| Labs | `saveEhrLab`, `setEhrLabImages`, `importMedLabMessage`, `setMedLabProvider`, `deleteMedLabReport`, `reconcileMedLabs` | X (6) |
| School, screening | `replaceReqNeededs`, `saveAppointmentRequirements`, `saveEvaluationDef`, `copyEvaluationDef`, `startEvaluation`, `saveEvaluation`, `saveGradingScale`, `saveScreenGroup`, `saveScreenFromSheet` | X (9) |
| Maintenance | `runClinicalMaintenanceCheck` `{Check, Fix, PatNum}` for the 13 checks named in sections 2, 3 and 7 | X (1) |

Specified for this area: 360 operations, 28 served, 332 not. Missing: 56. `erxlog`, `oidexternal`, `orthochartlog` stay out of the catalog as resources, as today: only the
operations above write them.

## 6. Generic or by hand

Plain rows for the generic layer. "Log" none and signal none unless named; the program's own menu lines stay the program's (setup lists, part 2, 3.1).

| Table | Permission | Required | In use (delete) | Signal, log |
|---|---|---|---|---|
| `allergydef` | AllergyDefEdit | `Description` | `allergy`, `rxalert`, `AllergiesIndicateNone` | |
| `medication` | MedicationDefEdit | `MedName`; RxNorm unique (US, not 0) | 3.2 | Medications; Hidden line; `after`: `medicationpat.RxCui` |
| `familyhealth` | ChartModule | `Relationship`, `PersonName`, `DiseaseDefNum` | | log 3.3 |
| `perioexam` update | PerioEdit by date | `ExamDate` | | |
| `toothinitial` (Drawing, Text) | ChartModule | | | |
| `orthohardware` | ChartModule | `ToothRange` by kind | | |
| `orthohardwarespec` | Setup | `Description` | `orthohardware`, `orthorx` | OrthoChartTabs |
| `orthorx` | Setup | `Description`, `OrthoHardwareSpecNum` | | OrthoChartTabs |
| `ehrcareplan`, `encounter`, `intervention`, `ehraptobs`, `ehramendment`, `ehrsummaryccd` (create) | ChartModule | 3.9 | | |
| `ehrnotperformed` | ChartModule | `DateEntry`, `CodeValue`, `CodeSystem` | linked: `vitalsign.EhrNotPerformedNum` set to 0 first | |
| `ehrmeasureevent` | 5.1 | `DateTEvent` | | log 3.9 |
| `ehrtrigger` | 5.1 | `Description` | | |
| `reminderrule`, `eduresource` | Setup | 3.9 | | |
| `ehrprovkey` | Setup | 3.9 | | log; `after`: the preference and signal Prefs |
| `vaccinedef`, `drugmanufacturer`, `drugunit` | Setup | 3.9, unique on create | `vaccinepat`; `vaccinedef`; `vaccinepat` | |
| `labpanel` (delete with `labresult`), `labresult`, `medicalorder` (`labpanel`) | ChartModule | 3.10 | see left | |
| `schoolclass`, `schoolcourse` | Setup | `GradYear`; none | 3.11 | DentalSchools |
| `reqstudent` | 3.11 | | | |
| `screen` | `[]` | | | |

Replace the list: `diseasedef` (with its per-edit lines), `reqneeded`, `hieclinic`, `orthocharttab`, `oidinternal`, `cdspermission`. Code by hand: the rest of section 4, and
`medicationpat`, `rxpat`, `disease`.

## 7. Program side

**Where the routing goes.** In the business classes, first thing in each writer, as in [api-rows.md](api-rows.md). These saves must first become one business method, because
today the window calls several: `FormMedical.butSave`, `FormVitalsignEdit2014.butSave`, the three reconcile windows, `FormRxSelect.RxSelected` with `FormRxEdit.SaveRx`,
`ContrPerio.SaveCurExam` and `FormPerio.CreateNewPerioChart`, the Chart's Missing, Primary, Movements and Ortho tabs, `FormOrthoChart.SaveToDb`, `FormEhrVaccinePatEdit.butSave`,
`FormEvaluation...`, `FormGradingScaleEdit`, `FormScreenGroupEdit`, `NewCrop.RefreshPrescriptions` and the two `DoseSpot.Sync...`.

**Windows that must change:**
- *Perio*: keeps the exam's ETag; on closing, when the save fails or the API is away, the window **stays open with its readings** and says so. Voice charting treats a failed save
  as its present `ExamNotAdded`.
- *Orthodontic chart*: the lock's reads every 4 seconds and `SetUserNumOrthoLocked` (M-C's operations); the save the timer sets off must not block the window while it waits.
- *Tooth chart*: one call per button; the marks shown come from the answer. While the API is away the buttons say so.
- *Problems, HIE, Requirements, Tabs*: one replace with If-Match; a 412 reloads.
- *Medication, Amendment, Screening group, Evaluation, Grading scale*: no insert before the window opens; `IsNew` until Save.
- *eRx*: DoseSpot's sync runs on a thread: the call goes there; the module is refreshed as today.

**Voice charting** writes these tables only through the modules' own methods, so it moves with them:

| Place | Method | Table, part |
|---|---|---|
| Observations tab, a missing tooth (`B/Speech/Charting/ObservationSaver.cs:145`) and "mark missing too" (188, with its own ProcEdit line `<place>, marked missing, entered from dictation.`) | `ToothInitials.SetValue` | `toothinitial`, G4a |
| Observations tab, conditions, plans and completed work (149-153, 133) | `ProcedureEntry.Add`, Set Complete | M-B; an extraction then sets the tooth missing |
| Perio tab and window (`UC/ContrPerio.Voice.cs:197`, `F/FormPerio.VoiceCharting.cs:188-223`) | `PerioMeasures.SetSkipped`, `FormPerio.AddExam`, `ContrPerio.SaveCurExam` | G3 |
| Older voice commands (`F/FormPerioVoice.cs`) | the window's buttons, `SkipTooth` | G3 |
| Medical history, dictated (`F/FormMedical.Dictated.cs`) | none: shows the words beside the lists, staff enter them | |
| Orders, dictated (`MM/ControlChart.DictatedLists.cs:314`) | opens the Medical window | |

**Caches and signals.** Cached: `diseasedef`, `medication`, `orthocharttab`, `orthocharttablink`, `orthohardwarespec`, `orthorx`, `schoolclass`, `schoolcourse`, `ehrcode`,
`clinicerx`, and, without any signal, `vaccinedef`, `drugmanufacturer`, `drugunit`, `evaluationdef`: other computers keep the old list until a restart, so follow the API's events
there. Patients' rows have none: windows read again when opened.

**Writes at start, on a timer or while reading:** the orthodontic lock timer; today's orthodontic row on opening; missing `cdspermission` and `oidinternal` rows while reading
(the API makes them, the reads stop writing); screenings without a sheet
deleted while filling; `ehrmeasureevent` on opening a patient list and closing Decision Support; the eRx polls. The HL7 service writes from its own process.

**Raw SQL outside a table's class:** `reminderrule`, `rxalert`, `ehrtrigger`, `eduresource`, `familyhealth` in the three merges; `medicationpat` in `Medications.Merge`;
`disease`, `eduresource`, `icd9`, `orthochart`, `periomeasure`, `toothinitial` in `DI/DatabaseMaintenances.cs` (4227, 4424, 4903, 6380, 11297, 7853, 7880, 10755, 10792).
`SummaryOfCaresWithoutReferralsAttached` (10458) sets `ehrmeasureevent.FKey`; `EduResourceInvalidDiseaseDefNum` (4407) gives education resources without a problem the first one
there is.

### 7.1 As built, switched off (MA-ROUTE-CHART, 2026-12-23)

G1 to G4 and the maintenance checks are routed; the code is in `OpenPmsDentalBusiness/Api/Clinical`, and every table, save, method, operation and test is in the [port note](../port-notes/MA-ROUTE-CHART.md). So are G5,
the labs of G6 and G7a, as specified at `c5d167a`; the service serves them at `527b3abb`, but for what the port note lists; what a lab message brings in belongs to HL7, and screenings went with the forms. The area is one switch (`ApiArea.Clinical`), not one for each part as section 10 planned: it is switched on with procedures. Different from the design above:

- **The windows keep their direct code**, with the routed save as one call beside it, instead of one business method for both. A click on the tooth chart is the exception: `ToothSaves.Run` gathers what the program's own loops
  write into one `setToothMarks`.
- **Perio** keeps no ETag: the window compares the exam's `DateTMeasureEdit`, as it always did, then saves with the ETag of the exam it just read. A changed note or provider alone makes no new exam.
- **The orthodontic lock** was built with the patients area; the chart's save says `TakenOver` when another user took the chart, which is how the readings of the one who lost it are kept.
- **The tooth chart** reads its marks again after a click, as before, instead of taking them from the answer.
- **Problems and Tabs**: a list changed elsewhere is refused with a message and the window stays open; it is not loaded again over what was entered.
- **A row that did not change** is not sent; the window writes its `... edited` line itself, so the Audit Trail is as before (5.2 had taken that for a difference).
- **Lab orders** (4.11): `saveEhrLab` takes `Source` and `IsNewOrder` instead of `Event`: the API tells a laboratory order from a radiology order itself. The window reads the order again when it opens.
- **The two imports** (4.17): this computer reads the files, and the API gets the codes in one request, not as a job with progress.
- **`ehrmeasureevent`**: the events that belong to a routed save are written with it; every other one is a request of its own, and one that is refused is shown without stopping what was counted.
- **Vaccines, grading scales, evaluation forms and evaluations** are read whole when their window opens and saved whole; their windows keep added, changed and deleted rows until Save.
- **An amendment** is stored with Save, or when its scan needs it, not when Add is clicked; its scan has an operation of its own.

**Every difference from the program**, each with its verdict, what the API still has to close, and what is to be tried against the real service before the area is switched on are in the port note:
[differences](../port-notes/MA-ROUTE-CHART.md#every-difference-from-the-program), [to close](../port-notes/MA-ROUTE-CHART.md#to-close-by-the-api),
[to try](../port-notes/MA-ROUTE-CHART.md#before-the-area-is-switched-on).

## 8. Ties to other areas

| Save | Also writes | Until that area has moved |
|---|---|---|
| Medical, Save | `patient`, `patientnote` (M-C) | the clinical call first, then the program's own two updates; what failed is said |
| Prescription | `pharmclinic` (M-A) | the API writes it: one insert that nothing else depends on |
| Completing an extraction, a visit | `toothinitial`, `encounter` from M-B's saves | G4a is switched on with M-B. `encounter`'s default row is written by M-B's operations; the encounters of the EHR's windows are the program's calls of the same operations |
| Merges of definitions | `rxalert`, preferences (M-A), `eduresource`, `reminderrule`, `ehrtrigger` (G5) | the merge operation writes them all from the first day: rows named by number only |
| Orthodontic columns | `displayfield` (M-A) | G4b's operation writes both |
| Orthodontic lock | `patientnote.UserNumOrthoLocked` (M-C) | build the two lock operations with G4b if M-C is not on yet |
| Sheet and eForm import | M-C, M-F, M-H | `importHealthHistory` is one of its calls (M-C, 4.9) |
| Medical labs, amendments, perio image | `document` and files (M-H) | G6 waits; the amendment's scan stays M-H's |
| Screening sheets | `sheet` (M-H), procedures (M-B) | G7b waits |
| eRx | a new provider (M-K); credentials, `providererx` (M-A) | the unknown provider is made by `syncErxPrescriptions` |
| Value sets | `forksetting` (M-A) | the job writes both |
| Appointment window | `reqstudent`, `ehraptobs` in their own windows | nothing: they save by themselves, for a saved appointment |

`hiequeue` and recall reminders' `ehrmeasureevent` are written inside other areas' operations; nothing here changes them.

## 9. Bugs found

W: in a window or calculation, fixed in the program. S: only in saving code the API replaces, fixed in the API.
What the program does now, and the files and tests: [port note BUGS-CHART](../port-notes/BUGS-CHART.md). The line numbers are those of before.

1. **W** `F/FormAllergyEdit.cs:26-49,140`: the list has no hidden definitions, so an allergy whose definition was hidden shows the **first** one, and Save changes the patient's
   allergy to it. Rule: the row's own definition is always listed, marked hidden. **Fixed.** Its own definition is last in the list, marked `(hidden)`. A definition that no
   longer exists: nothing is selected, and Save says `Please select an allergy.`
2. **W** `F/FormReconcileMedication.cs:360`: a current medication is kept only when it has an RxNorm code; one without is stopped although it is in the reconciled list. Rule:
   kept by its row; else by RxNorm and medication. **Fixed.** Kept: the same row; else one that comes in with the same RxNorm code (not 0) and the same medication (114). Only the stop date is written for one
   that is stopped.
3. **W** `F/FormDiseaseDefEdit.cs:49-53`: Delete is switched off without ProblemDefEdit, then on again by the next line, so anyone who can open the list deletes definitions.
   Rule: both conditions. **Fixed.**
4. **W** `F/FormDiseaseDefEdit.cs:67,86,105`: a picked code goes straight into the list's row; Cancel keeps it, and the list's next save stores it. Rule: the window works on a
   copy. **Fixed**: picked codes go into the row with Save.
5. **S** `DI/Medications.cs:573`: the merge leaves `reminderrule` (criterion Medication) and the preference `MedicationsIndicateNone` on the deleted number;
   `DI/AllergyDefs.cs:274` leaves `AllergiesIndicateNone`; two maintenance checks (`DI/DatabaseMaintenances.cs:7929, 8021`) then find the preferences wrong. The problem merge
   moves all. Rule: the same here. **Fixed in the API**, not in the program: a merge moves, besides what it moves today, the `reminderrule` rows with criterion Medication whose
   number is the deleted medication, and sets the preference `MedicationsIndicateNone` (medications) or `AllergiesIndicateNone` (allergies) to the kept number when it held the
   deleted one.
6. **W** `F/FormDiseaseDefs.cs:417`: OK tests the SNOMED CT code of the wrong problem when the list is filtered (index into the whole list). Rule: the row's own tag. **Fixed.**
7. **S** `F/FormPerio.cs:1069-1075`: Copy Previous writes the skipped teeth of the last exam twice (once by the new exam, once by the copy); a maintenance check removes such
   duplicates. Rule: one row per exam, kind and tooth. **Fixed in the API**, not in the program: `createPerioExam` with `CopyFrom` writes one row for each kind and tooth. The
   skipped teeth are those of the new exam (3.6), not a second copy.
8. **W** `F/FormPerio.cs:564-567, 1573-1577`: an exam's note is saved without PerioEdit or its date limit; only the chart is read only. Rule: read only too, and the API refuses.
   **Fixed.** The note's box is read only with the chart, and is not saved then. See also 32.
9. **W** `F/FormPerio.cs:1859-1866`: the voice command "skip" on an older exam gives it the skipped teeth of the **last** exam. Rule: those of the exam shown. **Fixed**, and the
   same in the older voice command that goes on to the first empty place: it passed over the skipped teeth of the last exam.
10. **W** `F/FormPerioEdit.cs:32-41,51`: an exam of a hidden provider shows the first provider, and Save changes it. Rule: keep the exam's provider in the list. **Fixed.** The
   exam's hidden provider is last in the list, marked `(hidden)`. An exam without a provider shows none, and Save keeps it so. Only changed columns are written.
11. **W** `UC/ContrPerio.cs:708-717, 739`: when another user changed the exam, the new exam gets only the rows changed since the last save, no skipped teeth, and no log line.
   Rule: all readings shown, the skipped teeth, `Perio exam created`. **Fixed.** The new exam has the date, provider and note of the one shown, every reading and flag shown, its
   skipped teeth, and the line `Perio exam created`. The list then shows it, and it is the exam selected; when the user had just clicked another exam, that one opens. The save while
   charting (3.6) makes the same new exam, without the message.
12. **W** `F/FormScreenEdit.cs:205`: Delete in a **new** screening deletes the previous one: the new object is, or is a copy of, the last saved row with its number
   (`F/FormScreenGroupEdit.cs:234, 336`). Rule: nothing to delete. **Fixed**: Delete in a new screening only closes it, and a new screening is a copy with no number, so the last
   row is not changed in the list either.
13. **S** `DI/ScreenGroups.cs:52`: deleting a group leaves its `screenpat` rows. Rule: delete them. **Fixed in the API**, not in the program: deleting a group deletes its
   `screenpat` rows.
14. **W** `F/FormEvaluationEdit.cs:369,378`: the typed override of the grade number is overwritten by the computed one, so it is never saved. Rule: the override wins, as for the
   shown grade. **Fixed.**
15. **S** `DI/Evaluations.cs:115`: deleting an evaluation leaves its criteria; its grading scale can then never be deleted (`... in use by: EvaluationCriterion`). Rule: delete
   them; the API's scale check ignores rows without an evaluation. **Fixed in the API**, not in the program: deleting an evaluation deletes its `evaluationcriterion` rows; a
   grading scale's `in use` check counts only rows whose evaluation exists.
16. **W** `F/FormEvaluationDefs.cs:116-131`: cancelling a new evaluation leaves it in the list, without a student. Rule: nothing is stored before Save (4.13). **Fixed**: the
   evaluation and its rows are inserted with Save.
17. **S** `DI/ReqStudents.cs:56-59`: the test is the wrong way round: a student's requirement can be deleted while the requirement exists, and never when it is gone (`Cannot
   delete requirement.  Delete the requirement needed instead.`). Rule: both can be deleted. **Fixed in the API**, not in the program: a student's requirement can be deleted
   whether or not the needed requirement exists; the message goes.
18. **W** `WpfControlsOD/Bridges/PaperlessTechnology.cs:342-351`: an unknown problem name is put in the note, and a problem with definition 0 is added as well. Rule: only the
   note. **Fixed.**
19. **W** `F/FormEhrLabOrderImport.cs:168`: the comparison is reversed: a **newer** result is refused as older, an older one overwrites. Rule: refuse the older. **Fixed.** A
   result with the same time is taken again. The times are compared as times, in their time zones when both name one; a result without a time is older than one with a time.
20. **S** `DI/EhrLabs.cs:922`: deleting a lab order leaves its `ehrlabimage` rows. Rule: delete them; the documents stay. **Fixed in the API**, not in the program: deleting a lab
   order deletes its `ehrlabimage` rows; the documents stay.
21. **W** `F/FormEhrAmendmentEdit.cs:135-156`: the request and accept dates filled in by themselves are overwritten with none. Rule: keep them. **Fixed.** A typed date goes
   first; a box the user cleared stays empty when the status did not change.
22. **W** `F/FormEhrMeasureEventEdit.cs:103`: the log line holds the patient's name. Rule: the line's patient number is enough. **Fixed.**
23. **W** `F/FormSheetImport.cs:3284`, `F/FormReconcileMedication.cs:366`: a stopped medication gets today as its stop date and so stays active today (`IsMedActive`). Rule:
   yesterday, as the eForm import and eRx do. **Fixed** (`MedicationPats.Discontinue`, also used by the eForm import window).
24. **W** `F/FormSheetImport.cs:1722-1733, 2079-2089`: only opening the import window adds missing allergy and problem definitions, also when it is then cancelled. Rule: with the
   import (4.16). **Fixed.** A missing definition is added when its row is imported, so only for a box that is ticked.
25. **W** `F/FormRxEdit.cs:290-299`: after printing the patient instructions of a new prescription, Save compares with the empty row and logs `FROM(1/1/0001,,...`. Rule: the old
   row is the one last saved. **Fixed**, for every save after the first: also Delete's line, and `Printed as` has the row's own time.
26. **S** `DI/VaccineDefs.cs:105` (`VaccinePat`) and `DI/CDSPermissions.cs:37` (`cdsPermission`): table names with capitals fail on a database server that tells case apart. Rule:
   lower case. **Fixed in the API**, not in the program: `vaccinepat` and `cdspermission` in lower case.
27. **S** `DI/MedicationPats.cs:241`: "only active" is `DateStop > 1880 OR DateStop <= CURDATE()`, which every row passes. Rule: active rows. **Fixed in the API**, not in the
   program: only active rows (`DateStop` before 1880, today or later) get the new `DateTStamp`.
28. **S** `F/FormOrthoChart.cs:1290`: Save frees the lock before it writes, so another user can load the old chart; and deleting a row, or a new value, writes no log line. Rule:
   free it last; lines `Ortho chart row deleted. OrthoChartRowNum: "<n>" <yyyyMMdd>`. **Fixed** in the program for the lock, because it loses clinical data today: a user who took
   the chart in that moment loaded it without the cells being saved, and their own save then deleted them. Save, and Cancel, write first and give the lock back last. **Fixed in
   the API**, not in the program: the log lines, `Ortho chart row deleted. OrthoChartRowNum: "<n>" <yyyyMMdd>` for a deleted row, and for a new value the line of a changed cell
   (3.8), its old value empty.
29. **W** `OpenPmsDental/Logic/MedicationL.cs:62-84`: an imported medication counts as a duplicate when its name, generic and RxNorm are each found, on **different** rows, and is
   skipped. Rule: one row must match. **Fixed.** Name, generic, RxNorm code, and the notes when the file has some, must match on one medication. A medication without a generic in
   the file counts as its own generic, as it is then imported.
30. **W** `UC/ContrPerio.cs:721`, `F/FormPerioEdit.cs:52`: saving readings, or Edit, writes the whole exam row, so a note, date or provider another user changed meanwhile is written
   over without a word. Rule: only the changed columns. **Fixed**; the readings' save writes `DateTMeasureEdit` only, always later than the last one.
31. **W** `F/FormPerio.cs:541`: a signal for the patient's perio exams loads them again and drops readings not saved yet. Rule: not while there are some. **Fixed.**
32. **W** `F/FormPerio.cs:1387, 1839`: Skip Tooth, and the older voice command "skip", change the skipped teeth of an exam the user may not edit. Rule: PerioEdit with the exam's date.
   **Fixed.**
33. **W** `F/FormReconcileMedication.cs:215, 407`: Reconcile Medications fails when the patient has a current medication that is not in the medication list (from eRx or an eForm); after
   Save, clinical decision support looks a medication without RxNorm code up as code 0 and warns about another one, or fails. Rule: its own description; the row's medication, else its
   code when it has one, else no check. **Fixed.**
34. **W** `F/FormReconcileProblem.cs:404`: adding back one of the patient's problems fails, or compares with the wrong row, when the reconciled list is longer than the patient's. Rule:
   the reconciled row's own SNOMED CT code. **Fixed.**
35. **W** `F/FormScreenGroupEdit.cs:340-347`: a new screening of a patient without a birth date gets the birth date and age of the child before, and one whose grade is known the grade of
   the child before. Rule: what the patient's chart says, also when that is nothing. **Fixed.**
36. **W** `DI/Screens.cs:68`: from a sheet, an age already there is kept: a changed age is not saved, and an anonymous screening gets the age of the one before. Rule: the sheet's age, or
   the one its birth date gives. **Fixed.**
37. **W** `F/FormEhrAmendmentEdit.cs:68`: after Scan, a new amendment counts as saved: Cancel leaves it, empty. Rule: new until Save. **Fixed.**
38. **W** `DI/EhrLabs.cs:753`: the order number of an incoming lab message goes into the SQL as it came. Rule: a value. **Fixed.**

Found while routing (MA-ROUTE-CHART); the ones marked S are right in the API and stay in the program's direct code until the area is switched on. One that puts a wrong record into a patient's chart, or leaves one out, is fixed
in the direct code too (`BPROCTests`, `ClinicalBugsDbTests`; each test failed before):

39. **W** `F/FormOrthoChart.cs`, `OrthoSignature`: a stored signature's first character is compared with the number 1, not with the digit, so a signature made on a Topaz pad is never read as one
   and shows as invalid. Rule: `1:` is a Topaz signature. **Fixed** (`ClinicalOrthoTests.ATopazSignature_IsReadAsOne`).
40. **S** `F/FormDiseaseDefs.cs`: Add while a problem is being picked writes no `<name> added.` line. Rule: as in the list's own window.
41. **S** `F/FormMedications.cs`: the RxNorm column takes a code another medication has. Rule: refused, as in the medication's window.
42. **W** `F/FormReconcileAllergy.cs`: an allergy gets a new definition also when one of the same name is there, and the prescription alerts and decision support rules on the first one do not fire for the patient. The same
   in `F/FormReconcileProblem.cs` for a problem whose code the list lacks, in `F/FormSheetImport.cs` and `B/EForms/EFormImport.cs` for a checked allergy that is hidden in the list (two problems of one name: the hidden
   one could be taken), and with Add while an "Other" entry is converted. Rule: the definition of that name, one that is not hidden first; a hidden one is used and stays hidden (`AllergyDefs.GetForName`,
   `DiseaseDefs.GetForName`). The same for a name that a patient types into an eForm (with 62). **Fixed** (`Reconcile_AnAllergyThePracticeHasByName_KeepsItsAlert`,
   `Reconcile_AProblemThePracticeHasByName_KeepsItsAlert`, `EForm_ACheckedAllergyOrProblemThatIsHidden_KeepsItsAlert`, `OtherConversion_AddOfANameTheListHas_TakesThatOne`).
43. **W** `F/FormReconcileMedication.cs`: a medication without a code is matched with the first medication that has none either, so a wrong medication is charted. Rule: by its name, else a new one. **Fixed**
   (`Reconcile_AMedicationWithoutACode_IsFoundByItsName_ElseAdded`).
44. **W** `F/FormSheetImport.cs`: an allergy, problem or medication of an eForm the patient already has is added again when it is typed in another case, or twice in the form; a problem or medication typed in another
   case is also stopped first, and loses its start and note. Rule: left as it is. **Fixed** (`EFormImport_WhatThePatientHas_IsNotAddedAgain`, `EFormImport_AMedicationThePatientTakes_StaysAsItIs`).
45. **S** `F/FormVitalsignEdit2014.cs`: ticking Pregnant adds the default definition to the problem list, also when the exam is then cancelled. Rule: with Save only.
46. **W** `F/FormRxEdit.cs`: a template's prescription stored by Print or Print Patient Instructions and then cancelled has no medication entry and is not counted. Rule: both are written with the prescription; a
   later save in the window brings the entry up to date. **Fixed** (`Prescription_OfATemplate_SavedByPrinting_HasItsMedication_AndOneOnly`).
47. **W** `B/WebBridges/Erx/DoseSpot.cs`: a prescription deleted at DoseSpot is deleted, then its medication entry is made again. Rule: both are gone. **Fixed**
   (`DoseSpot_APrescriptionDeletedThere_LeavesTheMedicationListToo`).
48. **W** `B/WebBridges/Erx/NewCrop/NewCrop.cs`: a prescription without a prescriber's number goes to the first provider without an NPI, who did not write it. Rule: the unknown provider (ERX UNKNOWN). **Fixed**
   (`NewCrop_APrescriptionWithoutAPrescriber_IsNobodysRealPrescription`).
49. **S** `DI/OIDExternals.cs`: a second DoseSpot number of a patient is stored beside the first. Rule: it replaces it.
50. **S** `F/FormOrthoChart.cs`: a date added, then Cancel, leaves an empty row. Rule: rows are stored by Save.
51. **S** `DI/DiseaseDefs.cs`, `F/FormOrthoHardwareSpecs.cs`, `F/FormOrthoRxSetup.cs`: opening a list with gaps in its order writes the order. Rule: opening writes nothing.
   **Fixed** (`ListOrder`; `BPROCTests`, `SetupListOrderDbTests`): a move, or a change of the problems, numbers the list; a new row goes last.
52. **S** `DI/DiseaseDefs.cs`: a definition made on the way (reconcile, import, Other) gets place 0. Rule: the last place.
53. **S** `DI/DiseaseDefs.cs`: the default pregnancy definition is made without a code when the code's system has no column. Rule: not made.
54. **W** `F/FormOrthoChart.cs`, `CanEditRow`: whether a row may be changed is asked once for a date and time, of the first row the grid shows for it, and the answer is kept until the window closes. A user with
   Ortho Chart Edit (same user, signed) alone could so change a row that **another person signed** when the first row of that time was their own or unsigned; after Change User, the rows the first user had signed.
   Rule: the row itself is asked each time, for the user who signs now. **Fixed** (`BPROCTests`, `ClinicalBugsDbTests.OrthoChart_ARowAnotherPersonSigned_IsNotChanged_WhateverTheFirstRowOfTheDayIs`,
   `..._AfterChangeUser_ARowTheFirstUserSigned_IsNotChanged`).
55. **S** `F/FormDisplayFieldsOrthoChart.cs`: a column deleted from one tab is deleted though another tab shows it. Rule: it stays there.
56. **W** `MM/ControlChart.cs`, Ortho, Rx: a wire or elastic prescription without teeth charts hardware on no tooth. Rule: nothing. **Fixed** (`OrthoRx_WithoutTeeth_ChartsNothing`).
57. **S** `DI/DatabaseMaintenances.cs`, `EduResourceInvalidDiseaseDefNum`: takes the first definition, also a hidden one. Rule: the first that is not hidden.
58. **W** `F/FormReconcileMedication.cs`, `F/FormReconcileAllergy.cs`, `F/FormReconcileProblem.cs`: a medication without an RxNorm code, an allergy without a medication or a problem without a SNOMED CT code that comes in
   is taken for any other one without, and is left out of the list the window proposes; Add under the existing ones refuses to put such a one back. Rule: without a code, by the name. **Fixed**
   (`Reconcile_WhatComesWithoutACode_IsProposed_UnlessThePatientHasItByName`).
59. **W** `F/FormReconcileProblem.cs`: a problem that comes without a SNOMED CT code becomes the first problem of the list that has none, so a wrong problem is charted. Rule: by its name, else a new one. **Fixed**
   (`Reconcile_AProblemWithoutACode_IsNotAnotherOneWithoutACode`).
60. **W** `F/FormSheetImport.cs`: the import window of an eForm with allergies fails for a patient who has an allergy whose definition is hidden. Rule: it is shown with its name. **Fixed**
   (`EFormImport_OpensForAPatientWithAHiddenAllergy`).
61. **S** `F/FormSheetImport.cs`: the line of an eForm's import in the Audit Trail says only that `''` changed to `(add)` for an allergy, medication or problem. Rule: it names what was added.
62. **S** `F/FormSheetImport.cs`: a Yes on a medical history sheet to an allergy or problem that is hidden in the list, written in another case, or no longer in it, was imported as nothing, while the window and the Audit
   Trail said it was. Rule: the definition of that name in any case, one that is not hidden first; one the list does not have is added, as an eForm's check box does; an inactive one of the patient is set active when no row of it
   is active, and nothing is added twice. A name typed into an eForm (`allergiesOther`) finds a hidden definition too, instead of becoming "Other" without its alerts (bug 42), and what the list does not have uses a hidden "Other" too. An eForm does not bring an inactive row of the patient back, on
   purpose: it stays as history beside the new one. **Fixed** (`SheetImportHealth`, `EFormImport`;
   `ClinicalBugsDbTests.MedicalHistorySheet_AYes_IsNeverLeftOut`, `..._LeavesOneActiveRow`, `EForm_ATypedAllergyThatIsHidden_KeepsItsAlert`, `EForm_AnUnknownAllergy_TakesTheHiddenOther`).
63. **S** `DI/CodeSystems.cs:88-107`, the import of CPT codes: after the first code, a line that is no code (a blank or a closing one) is stored as a row with an empty code. Rule: it is skipped; a row
    with an empty code that is there already stays. **Fixed in the API** (`importCpts`), not in the program, as 64 to 67.
64. **S** `DI/CodeSystems.cs:75, 107`: a code that is twice in the file is inserted twice, and every later import then stops at the two equal keys. Rule: once, with the last text.
65. **S** `DI/CodeSystems.cs:82`, `F/FormCodeSystemsImport.cs:550, 602`: an import that was stopped counts as finished, so its year becomes the current version with part of the codes, and the other
    computers are not told. Rule: all or nothing.
66. **S** `DI/CodeSystems.cs:98-100`: "codes updated" also counts texts that were left alone because the table has them from a later year. Rule: only what changed.
67. **S** `DI/Cpts.cs:107`: a row without a version gets ",2026". Rule: "2026".
68. **W** `F/FormEhrLabOrders.cs`, Import: when the user is a provider with a reporting key, an order of the window's list is marked as ordered by a provider (`IsCpoe`), not the imported one, and with fewer
    orders in the list the import stops with an error. Rule: the imported order. **Fixed** (68 to 73: `BPROCTests`, `LabOrderBugsDbTests`).
69. **W** `F/FormEhrLabOrderEdit2014.cs`, `FormEhrLabOrders.butAdd_Click`: Delete in the window of a new order closes it as Save does, so an empty order is stored and counted as ordered. Rule: nothing is stored
    or counted. **Fixed.**
70. **W** `DI/EhrLabs.cs`, `GetNextOrderNum`, `SaveToDB`: the window's save takes an order with the number of a stored one for that one and replaces it: when two computers save a new order at the same moment, when the next
    number is one that was typed in before, and when a number is typed that another order has. Rule: the next number no order has; a number another order has is refused, and the window says which order has it.
    **Fixed** (`EhrLabs.SaveWindow`: the number is taken and the order stored under a `GET_LOCK`). A message with an order's number still replaces that order. Rule for the API: also with `IsNewOrder`, 409
    `order_number_taken`, with the `EhrLabNum` of the stored order: so since the service `842ec40dd`; the program asks nothing before it sends.
71. **W** `F/FormEhrLabOrderImport.cs`, `DI/EhrLabs.cs`: an imported message with the number of another patient's order moves that order to the chosen patient, on purpose, but without a word. Rule: a line in the
    security log of both, `Lab order <number> moved to patient #<n> by an imported lab message.` and `... moved from patient #<n> ...`, and the window names the patient it was taken from (the name in the message
    box alone). The order's images stay the old patient's documents, attached to the order; the window says how many, so that a person looks at them and moves them in Images or detaches them. **Fixed.** Rule for the API:
    the same two lines, and the answer has the patient and the number of images (`MovedFromPatNum`, `ImagesLeftCount`): so since the service `842ec40dd`.
72. **W** `DI/MedLabs.cs`, `Reconcile`: medical labs without a patient are deleted also when their message could not be read again, so the results are gone. Rule: those stay. **Fixed.**
73. **W** `DI/MedLabFacAttaches.cs`, `DeleteAllForLabsOrResults`: a medical lab without results cannot be deleted (an SQL error), and stops the reading of 72. Rule: it is deleted. **Fixed.**
74. **W** `DI/MedLabs.cs`, `Reconcile`, and `F/FormMedLabEdit.cs`, `butShowHL7_Click`: the stored name of a lab's message (`medlab.FileName`) is joined to the image folder without a look at it, so a name with
    `..`, a drive or a share could have another file read. Rule: a name that leaves the image folder is a message that cannot be read: the reading of 72 keeps its labs and counts it as failed, and the window says
    that the file could not be read. **Fixed** (`MedLabs.GetMessagePath`, on the check of the archives and the updates, `ODZip.GetSafeExtractPath`); `reconcileMedLabs` keeps the same rule.
75. **W** `DI/DatabaseMaintenances.cs`, `SummaryOfCaresWithoutReferralsAttached`: a referral without a date (`RefDate` 0001-01-01) whose patient has a summary of care without a referral stops the whole check with an
    error (`RefDate.AddDays(-3)`), so nobody's is repaired. Rule: such a referral gets no event; the others go on. **Fixed**; `runClinicalMaintenanceCheck` has the same rule.

76. **W** `F/FormCDSSetup.cs`: the headings `Show i` and `Edit CDS` were exchanged: a click under `Show i` gave the right to set up decision support, and one under `Edit CDS` the info button. Rule: the heading
    names what a click changes. **Fixed**: `Edit CDS` is the third column and `Show i` the fourth; what is stored did not change. A user without a group no longer moves the marks one column to the left.
77. **W** `F/FormEduResourceEdit.cs`: a new educational resource was saved without a problem, medication or lab result, and a lab result without its name or comparison, because the window looked for "" where a new
    one has nothing yet. Rule: it is asked, as when one is changed. **Fixed.**
78. **W** `F/FormReqNeededs.cs`: requirements added since the window opened have no number yet, so changing or deleting the second of them took the first. Rule: the one that was clicked. **Fixed.**
79. **W** `F/FormReqStudentEdit.cs`: Detach of the patient left the appointment on the requirement. Rule: it goes too ("if an apt is attached, then the same pat must be attached", the window's own rule). **Fixed**;
    `updateReqStudent` does the same.
80. **W** `DI/GradingScales.cs`, `IsInUseByEvaluation`: a scale was found in use only when there was an evaluation and also a row of any evaluation, so the scale of an evaluation without rows could be changed, and with
    it the grade. Rule: either is enough. **Fixed**; `saveGradingScale` has the same rule.
81. **S** `DI/ReqStudents.cs`, `SynchApt`: the save of an appointment's requirements detaches all of them and attaches again those the window knew, so one that another user attached meanwhile is lost. Rule: it stays.
    **Fixed in the API** (`saveAppointmentRequirements`).
82. **S** `F/FormGradingScaleEdit.cs`, `F/FormEvaluationDefEdit.cs`: grades and rows are stored by their own windows at once, so Cancel does not undo them, and a new scale or form is in the lists before it is saved. Rule:
    nothing is stored before Save (4.13). **Fixed with the routing**: `saveGradingScale`, `saveEvaluationDef`.
83. **W** the lists of counted events in the EHR's windows (F/FormEhrClinicalSummary, -EduResourcesPat, -ElectronicCopy, -Reminders, -SummaryOfCare, FormMedicationReconcile) and Medical: a delete there leaves no line,
    although the same event's own window writes one. Rule: every delete writes it, `Ehr Measure Event was deleted.  Date: <d>  Type: <type>`. **Fixed** (`EhrMeasureEvents.Delete`); `deleteEhrMeasureEvent` does the same.
84. **W** `F/FormEhrMeasureEventEdit.cs`: an explanation saved without a change (F/FormEHR.cs, five kinds) is logged as `Date was changed from: <d> to: <d>.`, because the new event's time has fractions of a second that the
    box does not show. Rule: the date is compared to the second. **Fixed.**
85. **W** `F/FormEhrSetup.cs`: without the Setup permission every button of Setup, Chart, EHR that changes something is hidden, but Internal OID Registry, which changes the practice's identifiers, stayed. Rule: it is
    hidden too; the lists of codes, which are only looked at, and Emergency Now stay for everybody. **Fixed**; `saveOidInternals` needs Setup.
86. **W** `DI/SchoolCourses.cs`, `Delete`: a course is deleted while evaluation forms or evaluations have it, and the lists and the report join the course, so they are in no list any more. Rule: refused, `Course is in use by
    evaluation forms.`, `Course is in use by evaluations.`; those that were lost show again with `(deleted course)`. **Fixed.** `deleteSchoolCourse` names the kinds (`UsedBy`; specification `36d454b`), and
    the program says its own sentence for the first of them, the same as without the API.
87. **W** a date that a window asks for is stored as the year 1 when its box is empty (`IsValid()` is true for an empty box, `PIn.DateT` answers the year 1): an encounter (`F/FormEncounterEdit.cs`), an assessment and an
    intervention of tobacco use (`F/FormMedical.cs`, `F/FormEhrPatientSmoking.cs`), a laboratory and a radiology order of 2011 (`F/FormEhrMedicalOrderLabEdit.cs`, `-RadEdit.cs`: a message, and stored all the same), a prescription
    (`F/FormRxEdit.cs`). Rule: the date is asked for. One stored without a date earlier shows an empty box, which may stay empty when something else is corrected (a counted event too, `F/FormEhrMeasureEventEdit.cs`); a
    prescription that comes from an electronic service is stored without one, as before. **Fixed.** Empty on purpose: a vaccine's times and expiry, an observation's date, a medication's start and stop, an allergy's reaction,
    an amendment's dates, a requirement's completion.
88. **S** `Api/WideMaintenance.cs`: of the chart only the tables routed first are left to the API by `DatesNoZeros`, and none of the images' and the ledger's, so its Fix would write the rest directly, beside the API. Rule: every
    table an area writes through the API. **Fixed**; `WideMaintenanceTablesTests` compares the list with the program's writers.
89. **W** `DI/OrthoChartRows.cs`, Sync: "Signature modified." is entered when a signed row changed in anything, its user for example, not only when the signature did. **Fixed by the move**: the API enters it for a changed signature.
90. **S** `F/FormOrthoChart.cs`, DeleteRowsIfEmpty: goes by the screen, so today's only value emptied and then Cancel deletes the row, although nothing was saved. **Fixed by the move**: the API goes by what is stored.
91. **W** `TableTypes/EhrLabResult.cs`, `ListEhrLabResultNotes`: a result that is not stored yet read the notes with result 0 from the database, and 0 is on every note that belongs to an order itself, whoever's. So a new
    result, of a message or typed by hand, showed the notes of other orders, also of other patients, and stored them as its own; through the API the save was refused. Rule: a result without a number has only its own
    notes. **Fixed.**
92. **W** `F/FormPerio.cs`: after the last exam is deleted the window still holds it, and saves the emptied note for it as it closes: directly nothing is found, through the API `Not found` is shown. Rule: without an exam
    in the list no note is saved. **Fixed.**
93. **W** `DI/MedLabs.cs`, `F/FormMedLabs.cs`, `F/FormMedLabResultHist.cs`: a medical lab or result whose status is empty is read as the first of the list, `C`, and shown as Corrected, which no laboratory said; another
    provider then stored it (`FormMedLabEdit`, with the action code `None` in the same way). Rule: an empty or unknown status is shown empty, and another provider writes only the provider. Stored rows are not changed.
    **Fixed.** Where the program still works directly this ends rows 54 and 56 of the differences ([MA-ROUTE-CHART](../port-notes/MA-ROUTE-CHART.md)) for that window.
94. **W** `Misc/EhrCCD.cs`, `GetListAllergies`; `DI/Medications.cs`, `GetMedicationFromDbByRxCui`: an allergy of a received summary of care whose RxNorm code is empty was looked up by the code 0, which every medication
    without a code has, and became an allergy to the first of them. A food, or an allergy without any code, and a code that is no number, stopped the whole list with an error; an allergy without a reaction gave its place to the next
    one, which got its name, and one with two reactions was one too many. Rule: without a code the medication is found by its name, else made by it, as when medications are reconciled (bug 43); without a name too, the
    allergy has no medication, and is named by its type ("Drug allergy") or "Allergy without a name", so that staff see it; each allergy keeps its own reaction, one for each; what the summary says the patient does *not*
    have is left out. 0 or less finds no medication. The medications of a summary: two without a code are two when their names differ, and a code that is no number is none. **Fixed.** Through the API the medication without a
    code is added with `createMedication`, since `findOrCreateMedication` needs a code; who may not change the list of medications gets the allergy by its name, without a medication.
95. **W** `Misc/EhrCCD.cs`, `GetListAllergies`, `GetListMedicationPats`, `GetListDiseases`: what a received summary of care gives without a code the program knows was left out of the lists to reconcile without a word: an
    allergy whose status is unknown or in another code system than SNOMED CT, a medication without an RxNorm code of its own, a problem without a code. A problem without a name or a status without a code stopped the list; of
    an act with two problems only the first was read; a template that stands twice in one element, as in newer documents, gave the entry twice. Rule: only a status that is known to be another one than Active makes an allergy
    or a problem inactive (a problem without a known status is inactive too when its end date has passed); the code is taken from a translation when the entry itself has another one; without a code the entry goes by its
    name: the display name, the sender's words (`originalText`, also where they stand in the readable part) or the name beside the code; a code without any name shows the description of the practice's code table, else the
    code. What the summary says the patient does *not* have or take is left out. An entry with neither a code nor a name cannot be listed: before the list opens a message says how many there are, unless the readable part of
    the section says "None", as the program writes for a section without anything. An allergy is never among them: it is "Allergy without a name". **Fixed.**
96. **S** `DI/EhrCodes.cs`, `GetCodesExistingInAllSets`, `GetCodeAndCodeSystem`: a value-set row with an empty code stopped the lookup of the pregnancy problems. Rule: an empty code is no code, and a problem without codes is in no
    value set. The import takes no row without a code, so such a row could only come in another way. **Fixed.**
97. **W** `Misc/EhrCCD.cs`, `FilterAllergy`: the summary of care (also the clinical summary, the electronic copy, the patient export and the HIE export) had an allergy only when its type was one of the three for drugs, its
    medication had an RxNorm code, or it had a UNII; every other one was missing without a word, and a patient with nothing else had "None". A definition or medication that is gone stopped the document. Rule for 97 to 104:
    [What the summary of care says](od-service-jobs-api.md#what-the-summary-of-care-says). `GetSnomedAllergyDesc` and the type codes mixed up five types (allergy and propensity to a substance the wrong way round, a food
    allergy as a food intolerance, a food intolerance as the general type); a received document's types are read by the right codes too. The words staff chose are unchanged. The date of the reaction was not sent, the day of
    the row's last change stood in its place, and the import took it for the date of the reaction. **Fixed.**
98. **W** The same, `FilterProblem`, `FilterFunctionalStatus`: a problem whose type is not empty or "Problem" (a diagnosis, a finding, what an imported document called a condition) was missing. **Fixed.**
99. **W** The same, `GenerateCcdSectionProblems`: the coded part gave every problem the status of the last one in the list; every active problem, allergy and smoking status had an end, which says that it is over. **Fixed.**
100. **W** The same, `GenerateCcdSectionMedications`: every medication went out as active in the coded part, also one that was stopped, and one whose row is gone had no name. **Fixed.**
101. **W** The same: "None" for a list where nothing was recorded, with an entry of empty codes, and for a section that the user had left out. **Fixed.**
102. **W** The same, `GenerateCcdSectionResults`: a laboratory result that is no number had no value, and every result was "normal" in the coded part, also with an abnormal flag. A result without a code was missing, and a
     laboratory's own code went out as LOINC. **Fixed.**
103. **W** The same: encounters and smoking assessments of another code system were missing; a procedure of the practice's own codes and a vaccine without a CVX code had no name in the coded part; a vaccine code that is not
     in the list, or a procedure code, provider or date that is gone, stopped the document. **Fixed.**
104. **S** The same, `GenerateCcdVitalSign`: every vital sign was called "Height" in the coded part, with units that are not UCUM; the readable body mass index had the unit "lbs/in". **Fixed.**
105. **W** The same, `GetListMedicationPats`: of a medication that a received document has twice, the import kept the first row, also when that one was stopped and a later one is what the patient takes now, so Reconcile
     Medications showed a stopped medication only. The one that is taken stays. **Fixed.**
106. **W** `F/FormSheetImport.cs`, `B/EForms/EFormImport.cs`: the import of an eForm stopped the wrong medication. It looked for the row to stop by the number of the medication in the list, and medications that came as
    text (an electronic prescription, an earlier eForm) all have number 0: a patient with two of them who left one out had the first one stopped, though the form named it, and the other went on. With all of them left
    out, and with a medication, allergy or problem that is in the chart twice, only the first row was stopped, also by a No on an eForm or a sheet; on a sheet two medications of one name were both the last of them.
    Rule: the row that is stopped is the one that was looked at, by itself, and a No to a name stops every row of that name. **Fixed** (`B/EForms/HealthImportMatch.cs`).
107. **W** `F/FormSheetImport.cs`: one name twice in the chart, with different strengths. An eForm's strengths went to the first row, the last one over the first, and of a new medication that was typed with two strengths
    the second was lost, though the window said that it would be added. Rule: an entry goes with the row that has its strength, else with the first of its name that has no entry yet; a second strength for one row is
    kept beside the first. When the form names it fewer times than the chart has it, or a sheet, which shows no strengths, says No to one of two, nobody can tell which row is meant: both stay, and the window lists the one
    in question without a tick. **Fixed.**
108. **W** `F/FormSheetImport.cs`: medications were stopped by a form that says nothing about them: one whose medication list is set not to import column 1 (what was typed was then not added either), and one whose list was
    never filled in (empty, where None is a list without a medication). Rule: those stop nothing; with column 1 not imported the window offers it without a tick. **Fixed.**
109. **W** `F/FormSheetImport.cs`: in the rows of an eForm's allergies, medications and problems a click on Do Import was refused ("Please enter a value for this row first"), so staff could not take away what was
    ticked nor tick what was only offered; a double-click with the answer Yes on a row marked to be stopped showed Y and stopped it, and No on a row marked to be added added it. Rule: the tick can be set and taken away,
    Yes keeps, No stops or does not add. **Fixed.**
110. **W** the same two files: No to a box named "Other" stopped the first of the patient's "Other" entries, whichever it was. Rule: with one, that one; with several different ones none, the window lists each without a tick,
    and an eForm that imports by itself says so when it is saved and in the Audit Trail. **Fixed.**
111. **W** `F/FormSheetImport.cs`: every import of an eForm with the box for other problems stopped the patient's problems whose name, or whose text under "Other", has a comma, or that have no text. The box separates by
    commas, so the form leaves them out when it is filled, and their absence was read as an answer. A problem whose text ends with a space was stopped although it was typed. Rule: what the box cannot hold is not stopped
    by it; None still stops all. **Fixed.**
112. **W** `F/FormSheetImport.cs`, `B/SheetFramework/SheetFiller.cs`: a medical history sheet. An old inactive entry before the active one of the same allergy or problem was taken for it: No was printed on the sheet, and a No
    of the patient changed nothing. The Yes and No boxes of a medication were read from the boxes of the whole sheet by their place, so on a sheet where they do not stand as Yes, No, Yes, No a Yes stopped the medication or a No
    did not. A No to a name in another case than the list's was left out. Rule: the active entry counts, a box is read as itself, names in any case. A No where an inactive entry stands first is listed without a tick, since the
    sheet may have been filled before. **Fixed.**
113. **W** the same files and `B/EForms/EFormFiller.cs`: a name typed in another spelling than its box ("latex" beside an empty box Latex). An eForm that imports by itself added it and, coming to the box, set it inactive
    again; one that the patient had was stopped. A definition written in another case than the box left the box empty when the form was filled, so an untouched form stopped it. Rule: what is stopped comes first, and what the
    patient typed is not stopped by its empty box; the box is filled in any case. **Fixed.** Every import, direct or through the API, now stops first and adds after.
114. **W** `F/FormReconcileAllergy.cs`, `F/FormReconcileProblem.cs`, `DI/MedicationPats.cs`, `IsInReconciledList`: an "Other" allergy or problem taken off the list to reconcile stayed active when another "Other" was still on it,
    and so did one of two rows of a medication; one that was taken off could not be put back beside the other. Through the API the list was right (kept by row number, 4.3). Rule: one of the patient's own entries keeps only
    itself. **Fixed.**
115. **W** the same files, `DI/AllergyDefs.cs`, `B/HL7/MessageParser.cs`: a definition that staff have hidden and made anew under the same name. The form showed the patient's entry, which has the hidden one; when the patient left
    it as it was, the import added a second one under the visible definition, and a No to its box stopped nothing. The same with a hidden "Other", and with a drug allergy of an HL7 message (AL1) by its medication. None by itself
    wrote `#<number>` for a hidden allergy in the Audit Trail. Rule: an entry of the chart is matched by the name of its definition, whichever has it; hidden only means that it is not offered for new ones. **Fixed.**
    The forms were always filled with hidden ones too, and Reconcile matches by code or name.
116. **W** `Misc/EhrCCD.cs`, `GetListMedicationPats`: a medication that the sender marks as completed, without an end date, came in as being taken without a word. It still does, because some programs mean the prescription by that and not the patient, but Reconcile
     Medications says so at its row, and a row without the mark goes before it. **Fixed.**
117. **W** The same, `GetAllergyDef`, and `F/FormReconcileAllergy.cs`: the UNII of a received allergy was dropped, so an allergy that the list has under another name came in a second time. It is found by the medication, the UNII and
     the name, in this order; when the UNII alone finds it under another name, the row shows both names. **Fixed.** Through the API it goes with
     `reconcilePatientAllergies` as `UniiCode` (4.3).
118. **W** The same, `GenerateCcdSectionVitalSigns`: height and weight went out as whole numbers, 65.5 inches as 66, beside a body mass index that was calculated from the exact ones. Two decimals. **Fixed.**
119. **W** The same, `GenerateCcdSectionEncounters`: every encounter went out as "Outpatient Visit" with the code 99212, which the chart does not say. No code says it now. **Fixed.**
120. **W** The same, `GenerateCCD`: without an OID for patients the patient's id was the patient number with an empty root, and a provider without an NPI had an empty id, both against the schema. They say that the id is not known,
     and a warning says that no OID is set up and where to set one up. Nothing sets one by itself: HL7 messages use the same one. **Fixed.**
121. **W** The same, `GenerateCcdSectionFunctionalStatus`: the readable table showed a functional or cognitive problem that has only an ICD code by its name alone; its coded part had the code, and the table of the problems shows it.
     Both tables now take the text from one method. **Fixed.**
122. **W** `F/FormSheetImport.cs`: a medication typed on a medical history sheet, which staff then pick from the list, was added a second time when the patient had it already. The import of an eForm leaves it alone, and so does the
     API (4.16). **Fixed.**
123. **W** The same, `SecurityLogHelper`: after staff imported an eForm, the Audit Trail said " changed from '' to '(add)'" for an allergy, medication or problem, without its name or its kind. **Fixed**
     (`GetImportLogLine`). Through the API the line is the API's.
124. **W** `WPF/UI/Controls/UserControls/CtrlEFormFill.xaml.cs`, `F/FormSheetImport.cs`, `DI/EForms.cs`: a form whose medication list is stored as plain text instead of JSON, as old copies of forms that were filled outside the
     program are, closed the program when it was opened or imported. Rule (`EFormMedList`): such text is one typed entry; it is offered to add, and nothing is stopped or marked by it, because it does not say what the patient
     left out. Text longer than a medication's name (255 characters) stands whole in the medication's note. **Fixed.** Opening a form wrote the medication list anew in the program's own form, also when nobody changed it, so a
     signature made elsewhere, which is over the stored text, showed as invalid. A list that nobody changed now stays as it is stored. **Fixed.**
125. **W** `F/FormSheetImport.cs`, `B/EForms/EFormImport.cs` (`ImportAllergies`, `ImportProblems`), `B/Api/Clinical/HealthImports.cs`: a form can say both None and an allergy or problem, because only the program's own window refuses
     that. The import then ticked every allergy or problem of the patient to be stopped, and an import by itself stopped them. Rule (4.18, "None beside an entry"): the entry counts, None stops nothing, and staff are told. **Fixed.**
126. **W** `DI/EForms.cs`, `ValidateRequired`: a required box for other allergies or problems, or a required Yes/No, was asked for although the patient had ticked None of the same kind, and with both filled the form was refused
     too, so it could not be saved. None now answers them. A required None is answered by an entry, as before (`Validate`). **Fixed.**
127. **W** `F/FormVaccineDefEdit.cs`, `W/FrmDrugManufacturerEdit.xaml.cs`, `W/FrmDrugUnitEdit.xaml.cs`: no window sent the signal Vaccines, on which every computer reads the lists of vaccines, manufacturers and units
     again, so the others offered the old lists until they were started again. Rule: Save and Delete send it; through the API it is the API that does. **Fixed.**

The value sets (3.9) are replaced through the API without a new table: its database account changes data only. The new codes go in with one statement, those no longer in the release go out with the next, and
the release in `forksetting` and the signal come last. The program can live with the moment between them: it reads the codes into a list of its own, and reads it again at the signal.

## 10. Questions for the owner

**Answered (owner, 2026-12-22)** ([decision](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)): both as recommended.

1. **Traces of clinical changes.** Vital signs, vaccines, lab orders, medical labs, amendments, tooth marks, orthodontic hardware and reconciled lists are changed and deleted
   without any security log line. Recommended: from the move on the API writes one line for each **delete**, and the usual added and edited lines for reconciled lists; tooth
   marks stay without.
2. **Perio readings while charting.** They are kept only on the screen until the exam is left. Recommended: `savePerioExam` also every 60 seconds while something changed (a
   setting, 0 = off), so a computer that stops loses a minute, not an exam.

Decided here: the parts are switched on one by one; family history and the school's requirements need no new permission; same names of problem definitions stay allowed;
`orthochartlog` gets no operation (owner, 2026-12-23: "Yes, let it go").

## 11. Tests to keep or add

- Per part: with the area on, any direct write of its tables fails (the write guard); every column maps both ways.
- Perio: the moments of 3.6 each make one call; nothing changed makes none; a 412 and an API that is away keep the readings; a margin of -4; a mobility cleared; Copy Previous
  without duplicates; date limits.
- History: each refusal of 3.1 and 3.2 word for word; log lines per source of 4.16; merges with all references, run twice; "Other" conversion with and without merge; bugs 1 and 2
  with a hidden definition and no RxNorm.
- Prescriptions: template against blank; `ErxGuid` of each origin; a sync repeated changes nothing; status lines; nothing secret in `erxlog`.
- Tooth marks: each button's rows against today's; an extraction completed (with M-B); a dictated missing tooth.
- Orthodontic chart: the lock taken by another; cells of hidden columns kept; the log's last 8 characters; the signature's text.
- EHR: `saveEhrLab` by placer and by filler number; the value sets' swap seen as old or new, never half; vaccine groups.
- School and screening: bugs 12 to 17; a student and an instructor; a group with sheets.
- Maintenance: each check in check mode and in fix mode.
