# BUGS-CHART: the bugs of the chart and clinical area, and perio readings saved every minute (built)

The bugs found while the area was read for the move to the OpenPMS API: section 9 of [api-chart-clinical.md](../specs/api-chart-clinical.md#9-bugs-found), which says for each exactly
what the program does now, or what the API must do. The owner, 2026-12-22: "fix all bugs as you find them". Built with them, by the owner's answer of the same day
([decision](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)): perio readings are also saved every 60 seconds while charting.

## Fixed in the program

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1 | An allergy's own hidden definition stays in the list; none is chosen for one that no longer exists | `FormAllergyEdit`, `AllergyDefs` | `ClinicalBugsDbTests` |
| 2, 23, 33 | Reconcile Medications keeps by the row, else by code and medication; a stopped medication ends yesterday; medications that are not in the list are shown by their own description; decision support takes the row's own medication | `FormReconcileMedication`, `MedicationPats`, `FormSheetImport` | `ClinicalBugsDbTests` (decision support: none, it opens a window) |
| 3, 4, 6 | Problem definitions: Delete needs the permission, picked codes wait for Save, OK looks at the problem picked | `FormDiseaseDefEdit`, `FormDiseaseDefs` | `ClinicalBugsDbTests` |
| 8, 32 | The exam's note and its skipped teeth need PerioEdit by the exam's date | `FormPerio` | `PerioSaveTests` |
| 9 | The older voice commands take the skipped teeth of the exam shown | `FormPerio` | `PerioSaveTests` ("skip"; the way to the next empty place: none, the same lookup) |
| 10, 30 | An exam's hidden provider stays, and a save writes only what changed in the exam's row | `FormPerioEdit`, `ContrPerio` | `PerioSaveTests` |
| 11 | An exam changed or deleted by someone else: the new exam has everything shown | `ContrPerio`, `FormPerio.AutoSave.cs` (new), `PerioExams` (exams of one day in the order they were made) | `PerioSaveTests` |
| 12, 35 | A new screening is a copy without a number, with the patient's own birth date, age and grade | `FormScreenEdit`, `FormScreenGroupEdit`, `Screens` | `ClinicalBugsDbTests` |
| 14, 16 | A typed grade number is saved; a new evaluation is stored with Save only. A grade the database rounded (83.33333) does not count as typed | `FormEvaluationEdit`, `FormEvaluationDefs`, `Evaluations` | `ClinicalBugsDbTests` |
| 18 | A problem name that is not in the list goes into the commlog only | `PaperlessTechnology` | `ClinicalBugsDbTests` |
| 19, 38 | A lab result is refused only when it is older; the order numbers of a message are values in the SQL | `FormEhrLabOrderImport`, `EhrLabs` | `ClinicalBugsDbTests` |
| 21, 37 | An amendment's dates filled in by themselves are kept; after Scan a new one is still new | `FormEhrAmendmentEdit`, `EhrAmendments` | `ClinicalBugsDbTests` (Scan: none, it opens the Images window) |
| 22 | No patient name in the log line | `FormEhrMeasureEventEdit` | none: words |
| 24 | A missing allergy or problem definition is added with the import, not by opening the window | `FormSheetImport` | `ClinicalBugsDbTests` |
| 25 | A prescription's later saves and log lines start from the last save | `FormRxEdit` | `ClinicalBugsDbTests` |
| 28, the lock | The orthodontic chart is written before its lock is given back. An S bug, fixed here too because it loses clinical data today: who took the chart in between loaded it without what was being saved, and their save deleted it | `FormOrthoChart` | `ClinicalBugsDbTests` (a trigger notes who holds the lock as the cell is written) |
| 29 | A medication in an import file is a duplicate only of one medication that matches in everything | `MedicationL` | `ClinicalBugsDbTests` |
| 31 | A signal for the patient's exams does not drop readings that are not saved | `FormPerio` | `PerioSaveTests` |
| 34 | Adding a problem back to the reconciled list | `FormReconcileProblem` | `ClinicalBugsDbTests` |
| 36 | The age of a screening sheet | `Screens` | `ClinicalBugsDbTests` |
| 91 | A new lab result no longer takes the notes of other orders; [below](#notes-of-other-orders-on-a-lab-result-91) | `EhrLabResult`, `EhrLabNotes` | `LabOrderBugsDbTests`, `ClinicalLabTests` |
| 92 | After the last perio exam is deleted no note is saved | `FormPerio.AutoSave.cs` | `PerioSaveTests` |
| 93 | A medical lab or result without a status is shown without one, not as Corrected, and another provider does not store one; the report that is printed has no status | `MedLabs`, `MedLabResults`, `FormMedLabs`, `FormMedLabResultHist`, `FormMedLabEdit` | `LabOrderBugsDbTests` |
| 94 | An allergy of a received summary keeps its own medication, name and reaction, whatever the summary leaves out; [below](#allergies-of-a-received-summary-94) | `EhrCCD`, `Medications`, `FormEhrSummaryCcdEdit` | `ClinicalBugsDbTests`, `ClinicalHealthTests` |
| 95 | Nothing of a received summary is left out without a word: an unknown status is active, what has no code goes by its name, and a message counts the entries that have neither | `EhrCCD`, `FormEhrSummaryCcdEdit` | `ClinicalBugsDbTests`, `CdaGeneratedCcdTests` |
| 96 | An empty code of a value set is no code | `EhrCodes` | `ValueSetDbTests` |
| 97 to 104 | The summary of care has everything the chart has, by its name, and says of nothing what the chart does not; [below](#the-summary-of-care-97-to-105-and-116-to-121) | `EhrCCD`, `AllergyDefs` | `HieExportGoldenTests`, `CdaGeneratedCcdTests` |
| 105 | A received medication that is taken again is not hidden by the row of when it was stopped | `EhrCCD` | `HieExportGoldenTests` |
| 106 to 113 | A form's import stops the very entry the patient left out or answered No, and nothing that the form cannot tell; [below](#what-the-import-of-a-form-stopped-106-to-115) | `HealthImportMatch` (new), `FormSheetImport`, `EFormImport`, `HealthImports`, `EFormFiller`, `SheetFiller` | `FormImportStopsDbTests`, `ClinicalHealthTests` |
| 114 | One of the patient's own entries on the list to reconcile keeps only itself | `FormReconcileAllergy`, `FormReconcileProblem`, `FormReconcileMedication`, `MedicationPats` | `FormImportStopsDbTests` |
| 115 | What the patient has under a hidden definition is matched by its name: not added again beside a visible one, and stopped by a No | `HealthImportMatch`, `FormSheetImport`, `EFormImport`, `HealthImports`, `AllergyDefs`, `MessageParser` | `FormImportStopsDbTests`, `ClinicalHealthTests` |
| 116 | A received medication marked as completed without an end date says so at its row | `EhrCCD`, `FormReconcileMedication` | `ClinicalBugsDbTests` |
| 117 | A received allergy brings its UNII and is found by it; another name in the list is shown | `EhrCCD`, `AllergyDefs`, `FormReconcileAllergy` | `ClinicalBugsDbTests` |
| 118 | Height and weight with their decimals | `EhrCCD` | `HieExportGoldenTests` |
| 119 | An encounter has no code that the chart does not say | `EhrCCD` | `HieExportGoldenTests` |
| 120 | No empty id: without an OID for patients, or an NPI, it says that it is not known, with a warning | `EhrCCD`, `FormEhrPatientExport` | `HieExportGoldenTests` |
| 121 | The functional status shows a problem's ICD code when it has no SNOMED CT code, as the table of the problems does | `EhrCCD` | `HieExportGoldenTests` |

30 to 38 were found on the way, 91 to 93 by the trial of the API, 94 to 96 by looking for the mistake of 91 elsewhere, 97 to 105 by looking at
the documents the program sends after those it receives, 106 to 115 by reading how a form's import stops something, 116 to 120 with the last
of the summary of care's rule, 121 by comparing the API's documents with the program's.

## Perio readings saved while charting

Once a reading has waited the setting's seconds, the window saves by itself what was changed, with the same code as its other saves; what it does and does not do is in
[api-chart-clinical.md](../specs/api-chart-clinical.md#36-perio-g3), 3.6. `PerioAutoSave` counts, from a `TimeProvider`, and holds the setting (`PerioAutoSaveSeconds` in `forksetting`: 60,
10 to 3600, 0 is off); `FormPerio.AutoSave.cs` asks it once a second. `ContrPerio` now knows after each save which rows are in the database, so a second save updates them. Perio Setup has
one box more, **Save readings every**, and is one row taller (554 x 294). Pictures at 100% and 150%: `PerioSetupGallery` (opt-in, `OPMS_PERIO_SETUP_GALLERY`), gallery G-PERIO-AUTOSAVE,
approved by the owner (2026-12-22); its two after pictures are rows of `approved.tsv`.

When another user changed or deleted the exam meanwhile, the owner's answer (2026-12-22): "Save as a new exam". The save while charting then makes the new exam that the window's own saves
make, with everything shown, flags and skipped teeth, and no message. Nothing on the chart is loaded again: in the chart's list the new exam takes the place of the old one and the other
user's comes after it, so the rows, the cell, the direction, a "10+" waiting for its number and voice charting stay as they were; when the chart is next loaded the list has its own order
again. Only the exam list is filled again, where it was scrolled to. A label in the gap beside the Show previous boxes, not there otherwise, says "Another user changed this exam. Your
readings were saved as a new exam." until an exam is selected or the window closes. The new exam waits while a mouse button is down or a message or window is open over the chart, and is
tried every second. One that the database refused halfway is deleted before the next try.

## Notes of other orders on a lab result (91)

`ehrlabnote.EhrLabResultNum` is 0 for a note that belongs to an order and not to one of its results. `EhrLabResult.ListEhrLabResultNotes` asked the database for the notes of the result's number also when the result had
none yet, and so got the notes of all orders. Every way a new result comes in went through it: an imported message, a result typed in its window (which also showed them), a new save of either. Now the list of such a
result is empty, and `EhrLabNotes.GetForLabResult` finds nothing for 0 or less.

**The same mistake elsewhere.** Read by hand: every list a row fills by itself (`TableTypes`: `EhrLab`, `EhrLabSpecimen`, `MedLab`, `RequiredField`, `Statement`, `FHIRSubscription`, `LetterMerge`), and every method of
the `Data Interface` folder that finds rows by one number other than their own key and the patient's and does not check for 0 itself (185 lists and 116 single rows, found by a script), with the places that call it. The
others are asked for a stored row only, or the caller leaves 0 out (`EhrLab`, `EhrLabSpecimen`, `MedLab`, `EmailAttaches.GetForEmails`, the window of an e-mail template, `Popups` in `FrmPopupEdit`, an HL7 message's and
Reconcile Medications' medication without an RxNorm code), or 0 is on no row. One more had it, the allergies of a received summary ([94](#allergies-of-a-received-summary-94)).

**Notes that were stored that way** stay as they are. How many there may be, for a database where lab orders are used: this query only reads and gives counts, no names and no texts.

```sql
SELECT COUNT(*) AS NotesOfResults,
  COALESCE(SUM(c.OtherOrder),0) AS SameTextInAnotherOrder,
  COALESCE(SUM(c.OtherPatient),0) AS SameTextInAnotherPatientsOrder,
  COUNT(DISTINCT IF(c.OtherOrder,c.EhrLabResultNum,NULL)) AS ResultsWithSuchANote,
  COUNT(DISTINCT IF(c.OtherOrder,c.EhrLabNum,NULL)) AS OrdersWithSuchANote,
  COALESCE(SUM(c.OwnOrder),0) AS SameTextInItsOwnOrder
FROM (
  SELECT n.EhrLabResultNum,n.EhrLabNum,
    EXISTS(SELECT 1 FROM ehrlabnote o WHERE o.EhrLabResultNum=0 AND o.EhrLabNum<>n.EhrLabNum AND o.Comments=n.Comments) AS OtherOrder,
    EXISTS(SELECT 1 FROM ehrlabnote o INNER JOIN ehrlab lo ON lo.EhrLabNum=o.EhrLabNum INNER JOIN ehrlab ln ON ln.EhrLabNum=n.EhrLabNum
      WHERE o.EhrLabResultNum=0 AND lo.PatNum<>ln.PatNum AND o.Comments=n.Comments) AS OtherPatient,
    EXISTS(SELECT 1 FROM ehrlabnote o WHERE o.EhrLabResultNum=0 AND o.EhrLabNum=n.EhrLabNum AND o.Comments=n.Comments) AS OwnOrder
  FROM ehrlabnote n
  WHERE n.EhrLabResultNum>0
) c;
```

They cannot be corrected exactly. A note is its text and nothing else: no date, no author, no mark of where it came from. A copy looks like a note the laboratory really sent with that result ("Fasting" on two orders), and
its original may have been changed, or stored again under a higher number, since. A count above 0 therefore shows where to look, not what is wrong: a person compares the result with the laboratory's report. No repair is
built.

## Allergies of a received summary (94)

Reconcile Allergies of a received summary of care asked for the medication with the code 0 when the summary has the medication's name without its code, and got the first medication of the practice's list that has no code. The
allergy's definition was made with the name of the summary and the number of that other medication, and an existing definition of that medication was used in its place. `Medications.GetMedicationFromDbByRxCui` now finds
nothing for 0 or less. Its other callers want none then: Reconcile Medications looks by name before, an HL7 message logs that the medication is not in the list, and the windows of an intervention (`FormInterventionEdit`,
`FormEhrPatientSmoking`, `FormMedical`) take the code from a list of codes, where it is never 0.

**Definitions that were made that way**, for a database where summaries were received: this query only reads and gives counts, no names.

```sql
SELECT COUNT(*) AS DefinitionsWithAMedicationWithoutACode,
  COALESCE(SUM(TRIM(d.Description)<>TRIM(COALESCE(m.MedName,''))),0) AS WithAnotherNameThanTheMedication,
  COALESCE(SUM(TRIM(d.Description)<>TRIM(COALESCE(m.MedName,'')) AND EXISTS(SELECT 1 FROM allergy a WHERE a.AllergyDefNum=d.AllergyDefNum)),0) AS OfThoseUsedByAPatient,
  COALESCE(SUM(m.MedicationNum=(SELECT MIN(f.MedicationNum) FROM medication f WHERE f.RxCui=0)),0) AS WithTheFirstMedicationWithoutACode
FROM allergydef d
INNER JOIN medication m ON m.MedicationNum=d.MedicationNum
WHERE m.RxCui=0;
```

Another name is no proof: a practice may name a definition "Penicillins" and give it one penicillin. A person looks at them in the list of allergies. A patient's allergy
that went on a definition the practice already had for that medication is not among them: it looks like one that was entered by hand.

## The summary of care (97 to 105 and 116 to 121)

The rule is [What the summary of care says](../specs/od-service-jobs-api.md#what-the-summary-of-care-says); the OpenPMS API builds its documents by the same text and compares them with the recorded ones.

**How it is checked.** `HieExportGoldenTests.Rule.cs`: the documents of five made-up patients, byte for byte; what the program's own import reads back from them; the warnings; and the SHALL rules of C-CDA R1.1 for the sections
and entries the program writes, by their numbers:

- sections: CONF:7111, 7112, 7275, 7276, 7530, 7531, 7571, 7572, 7894, 8708, 8709, 9018, 9019, 9182, 9183, 15446, 15468, 15495, 15500, 15506, 15516, 15964;
- allergies: 7321, 7322, 7328, 7329, 7335, 7382, 7387, 7390, 7472, 7477, 7485, 7498, 7509, 7907, 9139, 14925, 15947, 16851, 19084, 19086;
- problems and functional status: 7364, 7365, 9026, 9027, 9029, 9030, 9032, 9034, 9043, 9045, 9049, 9058, 13907, 13908, 13929, 13930, 13932, 14284, 14286, 14291, 14314, 14321, 14323, 14349, 14804, 15980, 26448;
- medications and vaccines: 7411, 7500, 7507, 7508, 7511, 7512, 7520, 8829, 8833, 8834, 8847, 8985, 9006, 9007, 15546, 16085;
- encounters, procedures, smoking: 7655, 7656, 7661, 8713, 8715, 14809, 14810, 14814, 14818, 14892, 14898;
- results and vital signs: 7123, 7124, 7127, 7128, 7133, 7134, 7137, 7140, 7143, 7282, 7284, 7285, 7288, 7300, 7301, 7303, 7304, 7305, 14848, 14849, 14850, 15946, 19176.

HL7 publishes a Schematron for R2.1 only, so there is none to run for R1.1. The recorded documents were checked against HL7's own schema (`CDA_SDTC.xsd` of the repository CDA-core-2.0) on this computer, which finds nothing.
No document goes to a validator on the Internet.

**The patient's id** is read by nobody in the program: a received document's patient is found by last name, first name and birth date (`EhrCCD.GetCCDpat`), the import reads the lists only, and the HIE export writes the file. The
stylesheet shows the id as text.

**Not read back:** the functional status section. A problem with a functional status that another program sends there has to be entered by hand.

**Documents that were sent before** are not changed, and the program keeps no list of what was missing in them. A practice that sent summaries of care can send them again.

## What the import of a form stopped (106 to 115)

The first is the worst: a patient with two medications that came as text, from electronic prescriptions or an earlier eForm, left one out on the form, and the import stopped the other. Released versions up to 0.5.3 have it.
`HealthImportMatch` now decides which of the patient's entries an answer is about, for the window and for an eForm that is imported by itself; the window's rows each hold one entry of the chart
(`FormSheetImport.Health.cs`), and what goes to the API is made from them.

A medication that is spelled in another way on the form is another medication to the program: the window lists the old one as "(removed)", to be marked inactive, and the new one as "(add)", each with its own tick, and staff can
now take a tick away.

**Charts to look at**, for a database where eForms were imported. These queries only read and give counts, no names. A medication counts when it came as text, its stop date is the day before an import, as that import set it, and
the imported form itself names it; a problem, when it was stopped by an import and the form's box could not hold it. The third counts allergies that stand twice, once under a hidden definition (115), however they came:

```sql
SELECT COUNT(*) AS MedicationsStoppedThoughTheFormNamedThem,COUNT(DISTINCT m.PatNum) AS Patients
FROM medicationpat m
WHERE m.MedicationNum=0 AND EXISTS(SELECT 1 FROM securitylog l
  INNER JOIN eformfield f ON f.EFormNum=l.FKey AND f.FieldType=7
  WHERE l.PatNum=m.PatNum AND l.PermType=271 AND l.FKey>0 AND m.DateStop=DATE(l.LogDateTime)-INTERVAL 1 DAY
    AND JSON_VALID(f.ValueString) AND JSON_SEARCH(f.ValueString,'one',m.MedDescript,NULL,'$[*].MedName') IS NOT NULL);

SELECT COUNT(*) AS ProblemsStoppedThoughTheFormCouldNotShowThem,COUNT(DISTINCT p.PatNum) AS Patients
FROM disease p
INNER JOIN diseasedef d ON d.DiseaseDefNum=p.DiseaseDefNum
WHERE p.ProbStatus=2 AND (d.DiseaseName LIKE '%,%' OR (d.DiseaseName='Other' AND (COALESCE(p.PatNote,'')='' OR p.PatNote LIKE '%,%')))
  AND EXISTS(SELECT 1 FROM securitylog l
    INNER JOIN eformfield f ON f.EFormNum=l.FKey AND f.DbLink='problemsOther'
    WHERE l.PatNum=p.PatNum AND l.PermType=271 AND l.FKey>0 AND p.DateStop=DATE(l.LogDateTime)-INTERVAL 1 DAY);

SELECT COUNT(*) AS AllergiesTwiceUnderAHiddenAndAVisibleDefinition,COUNT(DISTINCT a.PatNum) AS Patients
FROM allergy a
INNER JOIN allergydef d ON d.AllergyDefNum=a.AllergyDefNum AND d.IsHidden=1
WHERE a.StatusIsActive=1 AND EXISTS(SELECT 1 FROM allergy b
  INNER JOIN allergydef v ON v.AllergyDefNum=b.AllergyDefNum AND v.IsHidden=0
  WHERE b.PatNum=a.PatNum AND b.StatusIsActive=1 AND TRIM(v.Description)=TRIM(d.Description) AND (d.Description<>'Other' OR TRIM(a.Reaction)=TRIM(b.Reaction)));
```

They cannot tell a stop by the import from one by hand with the same date, nor a problem that None stopped, and one that was set active again since is not among them. What was left out and went on is not counted: nothing in the
data tells it from a medication that was added after the form. A person compares the form with the chart.

## What the import of a form points out

The owner's choices of 2026-12-27; the rules: [4.18 of the design](../specs/api-chart-clinical.md#4-saves). `NameLikeness` says whether two names look almost alike; the import window shows it in the row's Import Value
(`GetNameHint`), never in what is sent or stored. An eForm that is imported by itself adds a line for each such name to what it could not import (`EFormImport.GetNamesToCheck`), directly and through the API alike: it is worked out in the
program, before the import, from the same request. Tests: `NameLikenessTests` (the rule, with real medicines that are mixed up), `FormImportHintsDbTests` (the window and the import by itself).

`HealthNames` keeps what a name is compared with, once for a window or an import, from the lists that the window has read: what the patient has, what was stopped, and the practice's list. The Reconcile windows ask it for each incoming entry that the patient does not have
(`GetNameNew`, `FormReconcileAllergy.GetDescription`). Test: `Reconcile_NamesAlmostLikeThePatients_HaveAHint`. Pictures: `FormImportGallery.HintsOnPartsAndStoppedEntries` (opt-in).

**Stops without a tick** (`HealthImportMatch.WasShown`): `eform.Status` None says that the form was filled in the program, so that `EFormFiller` put the patient's own entries in it; the layout stored with the medication list says whether
it was filled too; and an entry that came or changed after `DateTimeShown` was not on it. What is not known to have been shown is offered without a tick. An eForm that is imported by itself names to staff those medications, and the
ones that the patient took off a list that was filled (`EFormImport.GetMedsLeftTexts`).

**An allergy or problem that was erased** from the typed box is offered without a tick (`HealthImportMatch.IsNotTyped` with `WasShown`); an eForm that is imported by itself names erased allergies and problems (`EFormImport.GetRemovedTexts`).

**Text of Other:** Reconcile Problems shows it in the list of the patient's problems (`FormReconcileProblem.GetProblemName`), as the import window does. Pictures: `FormImportGallery` (opt-in).

**Two bugs found on the way** (122 and 123 of the design): a medication picked for a typed one was added twice, and the Audit Trail's line of an eForm that staff import did not name what was added. Tests: `FormImportHintsDbTests`.

**A medication list stored as text** (124): every reader of the list goes through `EFormMedList` (the import window, the import by itself, the required fields, the fill window with its print), and the fill window keeps a list that
nobody changed as it is stored. Tests: `FormImportTextListDbTests`, and `EFormSignatureSaveTests` for the window, its save and the signature.

**None together with an entry** (125, 126): `HealthImportMatch.SaysBoth` decides it for the window, the import by itself and its request to the API; `EForms.ValidateRequired` takes None as the answer to the required fields of its kind.
Tests: `FormImportBothDbTests`, `ClinicalHealthTests`, `EFormLogicTests`. Pictures: `FormImportGallery` (opt-in).

## Fixed in the API, not in the program

5, 7, 13, 15, 17, 20, 26, 27, and the log lines of 28: nothing clinical is lost or changed by them today.

## Not a bug

None.

## Left

- The Audit Trail lines of clinical deletes come with the API (owner, 2026-12-22).
- Two saves of one exam at the very same moment are not excluded: the program reads the exam right before it writes. The API's ETag closes that.
- Skipped teeth another user changed meanwhile are not noticed: they have no time of their own.

## Tests

New: `tests/BPROCTests/ClinicalBugsDbTests.cs` (27) and `tests/FB2Tests/PerioSaveTests.cs` (15; the Perio Chart's window open but never seen). Run once with the fixes taken out:
24 of the 26 clinical tests there were then, and 13 of the 15 perio tests, failed. The four that passed test a rule or a part that is new with the fix (the kept medications' rule, storing a
new evaluation, the setting's bounds) or behaviour that was right (the note with the permission). Bug 2 was then proved by itself, with only its window taken back: the medication without a
code was stopped.

The gate (full build with analyzers, 30 assemblies, 2026-12-22): 5,827 tests, 5,621 passed, 206 skipped, 0 failed. In its first run five failed: four of the new perio tests, because
other tests of FB2Tests leave a switch on that makes message boxes throw (the tests now set it themselves), and `Cancel_RunParallelPool_StartsNoFurtherAction_...` of M2MISCTests, which
this package does not touch; FB2Tests, M2MISCTests, BPROCTests, ProjectFileTests and NoHqTests were run again on a new full build, and all passed.

The new exam made while charting came after that: `PerioSaveTests` has 23 tests now, 9 of them for it. The gate again (full build, 10 assemblies, 2026-12-22): 2,807 tests, 2,636 passed,
171 skipped, 0 failed.

## Release notes (proposed)

- Allergies: editing an allergy whose definition was hidden no longer changes it to another allergy.
- Reconcile Medications no longer stops medications that stay in the list, opens for patients with medications from eRx, and a medication it stops is no longer active the same day.
- Perio Chart: readings are also saved every minute while charting (Perio Setup, Save readings every; 0 is off). If another user changed the exam meanwhile, they are saved as a new exam,
  and a line beside the exam list says so.
- Perio Chart: when another user changed the exam meanwhile, the new exam has all readings, flags and skipped teeth, not only the last ones.
- Perio Chart: the note and the skipped teeth of an exam you may not edit are read only, and an exam keeps a provider who was hidden.
- Perio Chart: "skip" by voice on an older exam keeps that exam's skipped teeth.
- Lab import: a newer result replaces the older one, and an older one is refused; it was the other way round.
- Problem list: deleting a problem needs the permission, and a code picked and then cancelled is not saved.
- Screenings: Delete in a new screening no longer deletes the one before, and the next child no longer gets the birth date, age or grade of the one before.
- Evaluations: a typed overall grade number is saved, and a cancelled new evaluation is not left in the list.
- Prescriptions: saving after printing the patient instructions no longer logs a change from an empty prescription.
- Amendments: the request and answer dates filled in by themselves are saved.
- Orthodontic chart: a user who takes the chart while it is being saved gets the saved chart.
- Importing a form: looking at it no longer adds allergies and problems to the lists, and a medication answered with No is no longer active the same day.
- Importing an eForm no longer stops another medication than the one the patient left out, nor problems with a comma in their name.
- Importing medications no longer skips one whose name, generic and code belong to different medications in the list.
