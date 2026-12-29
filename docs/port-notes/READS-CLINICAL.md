# READS-CLINICAL: Medical, prescriptions and the small clinical windows, read through the API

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
  program's weight. The program asks for the second only when the tab is opened.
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

- **CL4, CLOSE (API):** `matchEhrTriggers`, `POST /ehrtriggers/Match`, which writes nothing: what was entered (`Kind`, and the number or the code), and `PatNum`. The answer: the rules that hold, each whole, with the texts of what matched and the references to look up. The windows of lab orders, vaccines
  and vital signs ask the same.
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
| C2 | *CLOSE (program)* The list of all medications is read again at each filling of Medical. The same for each match of a prescription alert: gone | `FillMeds`; `RxAlertL` |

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
| 2 | Medical | waits for CL1 |
| 3 | A prescription and its alerts; the rules; the names of codes in Interventions and Encounters | waits for CL2 to CL6 |

**What differs when it is switched on:** the popups of a patient who is gone are not listed. Nothing else is known.

Popups and Radiology Orders ask the database less already: the names come by one question, not one for each row.
