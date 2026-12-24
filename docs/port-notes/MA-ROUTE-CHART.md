# Port note: MA-ROUTE-CHART, the chart's clinical records through the OpenPMS API, switched off

Design: [api-chart-clinical.md](../specs/api-chart-clinical.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the
fork's own. Specification: OpenPMS-Dental-API `f5ad32b`, compared with the service at `cbf697d`.
**The program is unchanged:** `ApiArea.Clinical` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. It is switched on together with procedures, which also write the tooth marks. Fixed
with the area off too: a signature of a Topaz pad on the orthodontic chart is read as one (bug 39), a row another person signed there cannot be changed through another row of its day (bug 54), and bugs 42, 43, 44, 46,
47, 48, 56, 58, 59, 60 and 62 ([section 9](../specs/api-chart-clinical.md#9-bugs-found)).

Routed, a save makes no direct write of these tables, signals nothing and writes no log line but where the table of differences says so. A refusal is shown in the API's words, nothing is saved, and the window stays open.

## Tables and saves

DI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`. The code is in `OpenPmsDentalBusiness/Api/Clinical`. The tests are in `tests/OpenPmsApiTests`: **H** `ClinicalHealthTests`, **R** `ClinicalRxTests`,
**P** `ClinicalPerioTests`, **O** `ClinicalOrthoTests`.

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
| vital signs, with the pregnancy and what was not performed; Delete | F/FormVitalsignEdit2014, FormEhrNotPerformedEdit | `saveVitalsign`, `deleteVitalsign` | H |
| the history in a sheet, an eForm (window and by itself), HL7, Paperless Technology; an eForm's vital signs | F/FormSheetImport; `EFormImport`, `EFormVitalSigns`, `MessageParser`, `PaperlessTechnology` | `importHealthHistory`; from the import window `importPatientForm` with the rest of the form, once the patients area is on too ([MA-ROUTE-PAT](MA-ROUTE-PAT.md)) | H |
| `rxpat`: new (with `medicationpat`, `ehrmeasureevent`, `pharmclinic`), changed, printed, deleted | F/FormRxSelect, FormRxEdit, FormRxManage; the Chart's Delete | `createRxPat`, `updateRxPat`, `printRxPats`, `deleteRxPat` | R |
| a monitoring report; `erxlog`; `oidexternal` for DoseSpot | DI/`RxPats.CreatePdmpAccessLog`; the Chart's eRx button; `DoseSpot` | `recordPdmpAccess`, `recordErxOpened`, `setOidExternal` | R |
| what DoseSpot or NewCrop answered; the numbers DoseSpot gave | `DoseSpot`, `NewCrop` | `syncErxPrescriptions`, `setErxGuids` | R |
| perio: Add, Default, Copy Previous, "Save as a new exam" | F/FormPerio, `ContrPerio` | `createPerioExam` | P |
| perio: the readings, at the window's moments and every minute | `ContrPerio.SaveCurExam`, `AutoSaveCurExam` | `getPerioExam`, `savePerioExam` | P |
| perio: skipped teeth (also by voice), note, date and provider, Delete | DI/`PerioMeasures.SetSkipped`, `PerioExams` | `setPerioExamSkippedTeeth`, `updatePerioExam`, `deletePerioExam` | P |
| `toothinitial`: every button of Missing Teeth, Movements and Primary; a dictated or HL7 missing tooth | DI/`ToothInitials`; the Chart | `setToothMarks` | O |
| drawings and texts on the tooth chart | the same | create, update, delete of `toothinitials` | O |
| the orthodontic chart: today's row, Save, taken over by another user, Cancel | F/FormOrthoChart | `startOrthoChartDay`, `saveOrthoChart` | O |
| `orthocharttab`; the columns with `displayfield` and `orthocharttablink` | F/FormOrthoChartSetup, FormDisplayFieldsOrthoChart | `replaceOrthoChartTabs`, `saveOrthoChartColumns` | O |
| `orthohardware`: added, copied, hidden, deleted, edited | the Chart's Ortho tab, F/FormOrthoHardwareEdit | `addOrthoHardwares`, `setOrthoHardwaresHidden`, `deleteOrthoHardwares`, `updateOrthoHardware` | O |
| `orthohardwarespec`, `orthorx`: a row, the order | F/FormOrthoHardwareSpecs, FormOrthoRxSetup and their edit windows | create, update, delete, `reorderOrthoHardwareSpecs`, `reorderOrthoRxs` | O |
| Database Maintenance: 14 checks | DI/`DatabaseMaintenances` (Fix; Check only reads) | `runClinicalMaintenanceCheck` | O |

20 tables are the API's then: `allergy`, `allergydef`, `disease`, `diseasedef`, `medication`, `medicationpat`, `familyhealth`, `vitalsign`, `rxpat`, `erxlog`, `perioexam`, `periomeasure`, `toothinitial`, `orthochart`,
`orthochartrow`, `orthocharttab`, `orthocharttablink`, `orthohardware`, `orthohardwarespec`, `orthorx`. Every other writer of them starts with `ClinicalCalls.CheckDirect` and stops when the area is on
(H, `Writers_ThatWouldWriteBesideTheApi_Stop`). The orthodontic lock (`patientnote.UserNumOrthoLocked`) is the [patients area's](MA-ROUTE-PAT.md) and was routed there.

- **What someone else changed** is refused, not written over: each window keeps the row as it was loaded.
- **Perio** keeps its readings on the screen until they are stored. A change of another user, found before the save or by the API as it saves, makes a new exam with everything shown, as before; a refusal or no answer does not.
  A save whose answer never came is sent again first, as it was, so that it is not taken for another user's. Closing asks whether to lose what could not be saved. The save every minute waits 10 seconds at most.
- **The orthodontic chart** sends the cells that differ from the ones it loaded. A row added stays in the window until Save.
- **A click on the tooth chart** is gathered from the program's own loops (`ToothSaves.Run`), so the direct code is the same.

## Not routed

The service does not serve these yet; they are written directly whatever the area, and belong to no operation above:

| Part | Tables | What is missing |
|---|---|---|
| EHR records and setup | `ehrmeasureevent` (update, delete; its plain inserts are left with them), `ehrnotperformed`, `ehrcareplan`, `encounter`, `intervention`, `ehramendment`, `ehraptobs`, `vaccinepat`, `vaccineobs`, `ehrsummaryccd`, `ehrtrigger`, `cdspermission`, `reminderrule`, `eduresource`, `ehrprovkey`, `oidinternal`, `vaccinedef`, `drugmanufacturer`, `drugunit`, `hieclinic`, `cpt`, `codesystem`, `ehrcode`, `icd9` | every write but `createEhrMeasureEvent` |
| Labs | `ehrlab` and its eight tables, `labpanel`, `labresult`, `medicalorder`, `medlab` and its four tables | every write |
| Dental school | `schoolclass`, `schoolcourse`, `reqneeded`, `reqstudent`, `gradingscale`, `gradingscaleitem`, `evaluationdef`, `evaluationcriteriondef`, `evaluation`, `evaluationcriterion` | every write |
| Public health screening | `screen`, `screengroup`, `screenpat` | every write; `saveScreenFromSheet` waits for the sheets area |
| HL7 | `oidexternal` for patients, appointments, procedures and medical labs | an operation of those areas. The HL7 service stops when one of them is switched on ([HL7-GUARD](HL7-GUARD.md)) |

`eduresource`, `reminderrule`, `rxalert` and `ehrtrigger` are also changed by the API's merges, and `ehrnotperformed`, `ehrmeasureevent` and `encounter` by its saves; none of these changes a row the program is editing without a refusal
or a reload there, as today between two computers.

## Mixed saves

| Save | Written directly | If the other part fails |
|---|---|---|
| Medical, Save | before it: the reason why medications were not documented, in its own window | Save again; the reason is not asked twice |
| vital signs | before it, in their own windows: what was not performed, interventions | a new exam that is cancelled leaves them, as today |
| New prescription | after it, only when an old one is saved unchanged: the pharmacy's link to the clinic (setup lists) | shown; the prescription is saved |
| the orthodontic chart | after it: the lock (patients area) | the chart is saved; the lock is freed by the next click of Take Control |
| Change User on the orthodontic chart with a domain sign-in | before it: the line of the change in the Audit Trail | the line is there |
| a dictated missing tooth | after it: the line "marked missing, entered from dictation." | the tooth is marked |

## Every difference from the program

Each is a **bug** the move fixes (its number in section 9 of the [design](../specs/api-chart-clinical.md#9-bugs-found)), a **decision** of the owner, or **to close**, by the API (its number in the list below).

| What | The program | Routed | Verdict |
|---|---|---|---|
| Someone else changed the same row or list since the window opened | the last save wins | refused, with a message | decision ("Refuse with a message", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| The API does not answer | (the database is there) | the save is refused; what was entered stays, but for an orthodontic chart another user takes at that moment: its user is told that the changes could not be saved | decision ("Unavailable until back", the same day) |
| Deleting vital signs or orthodontic hardware | no log line | one line each | decision ([2026-12-22](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)) |
| A reconciled list | no log line | the usual added and edited lines | decision (the same) |
| Merging allergies or medications | reminder rules and the "none" setting stay on the deleted one | moved | bug 5 |
| Copy Previous | the skipped teeth twice | once | bug 7 |
| Reconcile, the time stamp | every medication | the active ones | bug 27 |
| Orthodontic chart: a new value, a deleted row | no log line | logged | bug 28 |
| Add in the problem list while a problem is picked | no log line | `<name> added.` | bug 40 |
| The RxNorm column of the medication list | takes a code another medication has | refused, as in the medication's window | bug 41 |
| Vital signs, Pregnant ticked and then cancelled | the default definition stays in the problem list | nothing is added before Save | bug 45 |
| A second DoseSpot number for a patient | two rows | the new one replaces the old one | bug 49 |
| A date added to the orthodontic chart, then Cancel | an empty row stays | nothing is stored | bug 50 |
| A problem or hardware list with gaps in its order | numbered when the window opens | with its next save; the order shown is the same | bug 51 |
| A problem definition made on the way (reconcile, import, Other) | gets place 0 of the list | the last place | bug 52 |
| The default pregnancy definition, when the code is of a system the list has no column for | made, without a code | not made | bug 53 |
| An orthodontic column taken off one tab and deleted while another tab shows it | gone from both | stays on the other | bug 55 |
| Database Maintenance, educational resources without a problem | the first definition there is, also a hidden one | the first that is not hidden | bug 57 |
| A second Change User on the orthodontic chart | all is saved with Save | what was entered until then is saved first: one save names one such person | to close, 1 |
| Other changed to a listed definition, with other changes in the window | one line in the Audit Trail | two saves, with `... edited` before the conversion's line | to close, 2 |
| Reconcile, an allergy the received record has as inactive | added as inactive | added, then set inactive, with one more line | to close, 3 |
| A received record's medication | named as in the record | named as in the RxNorm table; a code that table lacks needs MedicationDefEdit | to close, 4 |
| The import window's line in the Audit Trail for an eForm | only that `''` changed to `(add)` | names what was added, in a line of its own; a sheet's is the program's | bug 61 |
| More than 200 allergies, problems or medications in one import; 5,000 medications in one file | imported | refused | to close, 6 |
| A template's prescription changed again before its window closes (after printing the instructions) | the medication has the last values | the first ones | to close, 7 |
| `OrthoChartLoggingOn`: the window's own trace (load, lock, timer) | in `orthochartlog` | not written; the API traces what it saves | the owner's: "Yes, let it go" ([2026-12-23](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23)) |
| Taking a "not performed" reason off an exam | the link alone changes | the exam's percentile and codes are worked out again too | to close, 8 |
| Several prescriptions printed at once | `Printed as`, then the changed status | the other way round, in the same second | to close, 9 |
| Audit Trail, every line | words, dates and money in the computer's language | English ([owner, 2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)), month/day/year | dates and money to close, as in [treatment plans](MA-ROUTE-TP.md#to-close-by-the-api), 3 |

Bugs 43, 44, 46, 47, 48 and 56 put a wrong record into a patient's chart, or left one out; they are fixed in the program's direct code too, so they are no difference any more.

Everything else was compared and is the same: rows and their order, defaults, dates (yesterday for what is stopped), questions, permissions and date limits, the refusals' words, the log lines, what an import skips, how eRx results are
matched. Three things are done another way for that:

- **A save that changes nothing** sends nothing, and the window writes the `... edited` line it always wrote.
- **A new medication that is hidden** gets its `hidden.` line from the program; the API writes one only for a change.
- **An inactive allergy** of a received record is set inactive by the program after the reconciliation.

## To close by the API

1. `saveOrthoChart`: more than one person who signed since Change User, each row naming theirs, so that the window need not save before a second change.
2. `convertPatientAllergy`, `convertPatientProblem`: take the row's other fields (`DateAdverseReaction`, `SnomedReaction`, `StatusIsActive`, `Reaction`; `PatNote`, `DateStart`, `DateStop`, `ProbStatus`, `SnomedProblemType`,
   `FunctionStatus`) with the conversion.
3. `reconcilePatientAllergies`: `New[].StatusIsActive`.
4. `findOrCreateMedication`: an optional `Name` for a code the RxNorm table lacks, and as the name of the new one.
5. Bug 42, a definition made on the way: `reconcilePatientAllergies` (also with a `MedicationNum` no definition has) and `importHealthHistory` (`Unlisted` `Definition`) make a second definition when the one of the name is
   hidden, or not linked to the medication; `reconcilePatientProblems` when the code is not in the list but the name is. Take the one of the name, not hidden first, before making one: alerts are kept by definition.
6. `importHealthHistory`: the limit of 200 a list. `importMedications`: the limit of 5,000 rows.
7. `updateRxPat`: carry a changed drug, sig, date and provider into the medication made with the prescription while its `ErxGuid` is `Unsent<n>` and it is of today.
8. `deleteEhrNotPerformed`, which takes the link off the exam and changes nothing else of it.
9. `printRxPats`: for several, `Printed as` before the status.
10. `logSignerChange`: a `Place` for the orthodontic chart. The program writes its own line after a change with a domain sign-in.
11. The capabilities do not name the area's feature yet: the program expects `ClinicalArea` on `/chartmodules`.
12. `createPerioExam`: the specification names its answer `PerioExam`; the service answers `PerioExamWhole`, which the program reads. The schema should say so.
13. The parts under "Not routed".

Closed by specification `7c43fd0` and service `db3b082`:

- **Change User on the orthodontic chart** (was 1): `saveOrthoChart`, `startOrthoChartDay` and `setOrthoChartLock` take `Openpms-Signer`. `core-writes.md`, Orthodontic chart: "the chart, the rows entered since (`IsSigners`) and the
  signatures are that person's; the permissions, the log's user and the rows entered before stay the signed-in user's". The program: `FormOrthoChart.CanSignerChange`, `OrthoSaves.SaveChart`, `PatientSaves.SetOrthoLock`.
- **The import's line in the Audit Trail** (was 5): "A sheet's line is the program's"; an eForm's names what was added (bug 61).
- **A template without an RxNorm code, edited from Select Prescription** (was 10): `setup_trees.rs`, "From Select Rx, FormRxSelect.RxSelected asks RxEdit alone, for a template without its code".
- **The computer in the Audit Trail**: "The security log names the computer and the program's source wherever a line is written"; the program sends its name with the session.

## Before the area is switched on

- With procedures, or after them: completing an extraction writes the tooth marks from there. With patients, or after them: the orthodontic lock.
- The list above; `DirectWriters.tsv`: these tables become `routed`.
- **To try against the real service**; the tests' stand-in is not the service:
  1. An orthodontic row signed in the program and saved through the API, opened again by both: with cells of a hidden tab, with a time, with a pad.
  2. Two computers on one perio exam: a reading saved on each within the same minute.
  3. A chart taken over while its user types, and once with the API stopped.
  4. The same eRx answer sent twice, with DoseSpot's and NewCrop's test accounts.
  5. A sheet and an eForm imported by the program and by the API, the rows compared.
  6. Change User on the orthodontic chart twice, with an unsaved new row each time, and a chart taken over after a change.
  7. Each button of the tooth chart, by the program and by the API, the rows compared.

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

The release-note lines are in [next.md](../release-notes/next.md).
