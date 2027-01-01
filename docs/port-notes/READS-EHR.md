# READS-EHR: medical labs, lab orders and vaccines, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What these windows read today, what one answer of the service has to bring in its place, and what is missing in the specification. For the package of [reading through the OpenPMS API](../specs/api-reads.md) that moves them.
Nothing is switched on by this note, and no code came with it.

**Compared:** the program at `62e8fd1cf` with OpenPMS-Dental-API's specification at `0549752` (2026-12-28). By reading only: nothing was run or measured, and the service's code was not read.

FML is `Forms/FormMedLabs.cs`, FME `Forms/FormMedLabEdit.cs`, ML `Data Interface/MedLabs.cs`, MF `Data Interface/MedLabFacilities.cs`, MR `Data Interface/MedLabResults.cs`, FLO `Forms/FormEhrLabOrders.cs`, FLE `Forms/FormEhrLabOrderEdit2014.cs`,
FV `Forms/FormEhrVaccines.cs`, FVE `Forms/FormEhrVaccinePatEdit.cs`.

**Verdicts:** *BUG* the program is wrong today; *CLOSE (API)* the service adds something; *CLOSE (program)* the program adapts.

**In short.** The saves of these windows are the API's already, and three of the four lists have their answer. **One answer is missing: the window of a medical lab** (Medical Lab Edit), which is several reports of one specimen with their results and laboratories.
Two small things are missing beside it: the number of results in the list of lab orders, and one question for the lab orders of a patient with what a rule of the program needs. Five faults were found (MD1 to MD5).

# Part 1. Medical labs (Chart, Medical Labs)

## 1. The list: `listMedLabOrders`

| | Today | With the answer |
|---|---|---|
| Rows | `MedLabs.GetOrdersForPatient`: one for each patient, provider and specimen, by the latest report | the same; `Unmatched` is `Also` or `Only` for the two check boxes; the days are `DateFrom` and `DateTo`, three months at first |
| Names | one more question, for all patients of the list | in the row |
| "Preliminary" | **for each row the results are read again** (`MedLab.IsPreliminaryResult`, `MedLabResults.GetForLab`) | `IsPreliminary` |
| Clinic | by the account number at the laboratory, from the clinics in memory | `ClinicNum` |
| Status missing | blank | `ResultStatus` null |
| Order | latest report, specimen, number | the same |
| Kept current | not at all | `medlab.*`, `clinic.*`, and the patient's name |

So about one question for each lab becomes one for the list. It is a list that staff work down: `ApiListWindow`, as the Recall List. **Nothing is missing.**

Before the list, once for each practice, the reconciliation asks how many labs have no patient: `listMedLabOrders` with `Unmatched=Only` and `Limit=0` counts rows, not reports; `listMedLabs` with `Unmatched` counts reports, as the program does.

## 2. One lab: Medical Lab Edit

What FML hands over and FME reads:

| What | Questions today |
|---|---|
| The reports of the specimen: patient, specimen, the laboratory's specimen (`MedLabs.GetForPatAndSpecimen`) | 1 |
| Their results (`MedLab.ListMedLabResults`) | 1 for each report |
| Which laboratory made each result (`MedLabFacAttaches.GetAllForResults`), then each laboratory (`MedLabFacilities.GetOne`) | 1, and 1 for each laboratory |
| **For each result its report once more** (`MedLabs.GetOne`, FME `FillGridResults`) | 1 for each result |
| The patient | 1 |

A report with 40 results takes about 50 questions. In the specification the parts are there (`listMedLabs`, `listMedLabResults`, `listMedLabFacAttaches`, `listMedLabFacilities`), but by their own numbers and one list each.

**L1, CLOSE (API): one answer for the window.** `getMedLabReport`, `GET /medlabs/{MedLabNum}/Report`, permission `ChartModule`, with any report of the specimen:

- `Reports`: all reports of the same `PatNum`, `SpecimenID` and `SpecimenIDFiller`, the latest first, each with its fields as `getMedLab` has them, `ETag` and `FileName`;
- `Results` of all of them, each with `MedLabNum`, `FacilityNums` in the order of their attachment;
- `Facilities`: the laboratories named, each once, in the order in which the results name them: their place is the number that the window and the printed report show ("01", "02");
- `Patient`: number, names, birth date and gender where the caller may see them, for the comparison with the name in the message; null for none;
- `Covers`, and an entry in `x-changed-by` for `medlab.*` and the patient.

The history of a result is `getMedLabResultHistory`, the message `getMedLabMessage` (asked once for each `FileName`); both fit. The printed report (`SheetDataTableUtil`) needs the same answer.

`moveMedLabsToPatient`, `setMedLabProvider` and `deleteMedLabReport` should name it.

# Part 2. Lab orders (EHR)

## 3. The list and one order

**Built:** the list (`EhrLabReads`, `EhrLabWindowTests`; read when the window opens and after each change, since `listEhrLabs` is a list of one table's rows, of which the service doesn't say how new it is), the order that another is a part of (`EhrLabs.GetParent`, whole), the images of an order, and the search for an imported order by its numbers.

FLO lists a patient's orders and counts the results of each: `EhrLab.ListEhrLabResults` is read for every row, only for `Count`.

- **L2, CLOSE (API):** `ResultCount` in the rows of `listEhrLabs`. Everything else the list shows is in the row.
- **One order:** `getEhrLabWhole` has it with everything it is saved with, and the window takes it already where the area is saved through the API (`LabSaves.GetWhole`). Opened from the list the program first uses the row, then the whole. **Nothing is missing.**
- **Pictures of an order:** `listEhrLabImages` with the lab, and the documents of the patient, which the Images module has.
- **A message pasted in** (FLO, `FormEhrLabOrderImport`): each order in it is looked for by its two numbers. `listEhrLabs` has `OrderNumber` and `OrderUniversalID` for that. Reading the message stays the program's; saving it is `saveEhrLab`.
- **The patient of a pasted message** is found by the program's own number (`oidinternal`). A number that another system gave (`oidexternal`) has no question in the API, and gets none for this: `Patients.GetByGUID` then finds nobody, and the import window opens, as for any
  message of an unknown patient, where the user attaches the patient. The only difference: a message whose foreign number belongs to the patient of the window is no longer stored without that step.
- **The rules for clinical decisions** (`EhrTriggers.TriggerMatch`) read the patient's problems, medications, allergies, vital signs and labs. They belong with the Chart's answer, not here.

The older windows of lab panels (`FormEhrLabPanels`, `FormEhrLabPanelEdit`, `FormEhrLabPanelImport`) are opened from a medical order only; `listLabPanels` with the patient, and `listLabResults` with the panel, are their two questions, and stay two.

# Part 3. Vaccines (EHR)

## 4. The list and one vaccine

- **The list** (FV): `listVaccinePats` with the patient. It comes by number; the program sorts by the day and then the number ([api-reads.md](../specs/api-reads.md)). The names are those of the vaccine definitions in memory. **Nothing is missing.**
- **One vaccine** (FVE): `getVaccinePatWhole`, with its observations by group. The definitions, manufacturers, units, providers and users are in memory. **Nothing is missing.**
- **"Share with the registry"** on top of the list is a field of the patient's EHR record, which comes with the Chart.
- **Export and submission** make their file in the program, of the vaccines selected with their observations: with `getVaccinePatWhole` one question for each. `Parts=Observations` for `listVaccinePats` would make it one (**L3, CLOSE (API)**, small).

# Part 4. The program's own bugs

| | Bug | Place |
|---|---|---|
| MD1 | *BUG* **A result that a later report replaced stays in the window and on the printed report.** The code means to keep "the most final/most recent result" of each observation, but compares each with its neighbour only, in a list that stands report by report. Two reports of one specimen, a preliminary and a final one, show both values, without a word which one holds. Within one report it works | MF `GetFacilityList`, the first loop |
| MD2 | The results are sorted by report and number, and the sorted list is thrown away: they stand by the code of the observation, not in the laboratory's order. The comment says the opposite | MF `GetFacilityList`, `OrderBy` without its result |
| MD3 | With clinics, the account numbers of the laboratory stand in the query without quotes: one with a letter ("ABC1") gives an error in place of the list, and one that begins with 0 also finds the same number without it | ML `GetOrdersForPatient`, `PatAccountNum IN` and `NOT IN` |
| MD4 | A row of the list stands for all reports with one specimen number, but opens only those with the laboratory's own number of one of them, which one is chance. A laboratory uses its own numbers again each year. A specimen number with a comma opens nothing | FML `FillGrid`, `row.Tag`; ML `GetOrdersForPatient`, `GROUP BY` |
| MD5 | *BUG, corrected* **The EHR window's summary stops with an error** for a patient with a problem that is no longer in the list of problems, and in Stage 2 and Modified Stage 2 for one with a lab order whose provider no longer exists. Such a problem counts as one without a code, and an order of a provider who is gone as nobody's | `EhrMeasures.GetMu`, `GetMu2`, `GetMu2Mod`; `MeasureWindowTests` |

**MD1 and MD2: seen, asked** (2026-12-29). They change what a clinician reads: hide what was replaced, or show it struck out below the one that holds. Until the owner answers, both stay as they are. "History" of a result shows all of them already.

# Part 5. For the service

| | What | Verdict |
|---|---|---|
| L1 | `getMedLabReport` by section 2 | CLOSE (API), agreed 2026-12-29 |
| L2 | `ResultCount` in `listEhrLabs` and `getEhrLab` | CLOSE (API), agreed |
| L3 | `Parts=Observations` for `listVaccinePats` | CLOSE (API), agreed |

**What the windows have to keep to with these answers:**

- `Results` has every row, also one that only holds a file; the window leaves those out, as today.
- Without the right to see them, the birth date and the social security number are left out of the patient, and are empty in the message's patient segment (`OriginalPIDSegment`), whose separators stay; the age is empty too. **An empty field is no difference**
  when the window compares the message's patient with the chart's. A segment that cannot be taken apart for certain is left out.
- `getMedLabMessage` leaves a message out in the same case (`IsLeftOut`): the window says "The message isn't shown: it holds details that you have no permission to see."
- `saveEhrLab` gets the segment back as it was read; that changes nothing.

# Part 6. Medical labs: the design

Compared again at `1f9aeda8b`, whose client has `listMedLabOrders`, `getMedLabReport` and `getMedLabMessage`. Switched off (`ApiArea.Clinical`), as every read; the direct way stays as it is but for MD3 and MD5.

**Built:** the list (`FormMedLabs`, `MedLabReads`, `MedLabWindowTests`), and Medical Lab Edit with its history, its messages and the choice of the patient (`MedLabReportData`, `FormMedLabEdit.Reads.cs`, `MedLabReportTests`), also from an alert; the grid of the printed report too (`MedLabReportData.ReadToPrint`).

| Window | Calls | |
|---|---|---|
| Medical Labs (`FormMedLabs`) | `listMedLabOrders`: 1 for each filter, more for more than 1000 rows | `ApiListWindow`; the key of a row is `MedLabNum` |
| Before the list, once for each practice | `listMedLabOrders` with `Unmatched=Only` and `Limit=0`: the count alone | specimens, not reports, and the question says so |
| Medical Lab Edit (`FormMedLabEdit`) | `getMedLabReport`: 1 | also from an alert (`FormOpenDental`), which has the number of a report |
| Result history (`FormMedLabResultHist`) | none | the report has all results of the specimen |
| HL7 message (`FormMedLabHL7MsgText`) | `getMedLabMessage`: 1 for each message, when the window opens, as its list shows when each was written | the image folder is not read then |
| Choose the patient (`FormMedLabPatSelect`) | `getPatient`: 1, when another is chosen | the rest it is handed |

**The list.**

- "All" leaves `ClinicNums` out, "Unassigned" is 0, a clinic is its number. One difference to today: with "All", the direct way leaves out the labs of a clinic that is hidden, as it names the account numbers of those it offers; the API shows them.
  Nobody could find these labs in the list, so the answer of the API is the better one, and the direct way goes.
- The row will be opened by its `MedLabNum`, so MD4 is gone with the switch. A row without a status is blank, a preliminary one says so by `IsPreliminary`: one question in place of one for each row.
- The list is asked again after Medical Lab Edit, through `Saves`, whatever was done there.

**The report.** `MedLabReportData` makes of the answer what the window works with today: the `MedLab` rows of the specimen, the latest first, each with its results set, so that nothing is read when `ListMedLabResults` is used, and the laboratories.

- `MedLabFacilities.GetFacilityList` is taken in two: which results are shown and which number a laboratory gets, from what it is handed, for both ways; and the reading, for the direct way. **MD1 and MD2 stay as they are in both** until the owner answers.
- The report of each result comes from the rows at hand, also in the direct way: 1 question less for each result, and the same text.
- The patient of the answer has names, birth date, gender and what is shown of the social security number, not the whole row. Saving a PDF and moving the lab need the whole patient, and read it (`getPatient`) when their button is pressed. No save is ever made from the patient of the answer.
- A field that the user may not see is empty and is no difference to the message (part 5).

**Open:** the printed report asks for the same reports again, up to three times (`SheetFiller`, `SheetDataTableUtil`). These are the forms' files: told to their owner, not changed here.

**MD3, corrected in the direct way:** the account numbers stand in quotes. Before, one with a letter gave an error in place of the list, and one that begins with 0 found the same number without it (`ClinicsOfAllTests`).

**MD5, corrected in the direct way:** the row held patient, specimen and the laboratory's specimen in one text with commas, and was taken apart again when it was opened: a specimen number with a comma opened nothing. The row holds the three now.

**Whose the message is.** Medical Lab Edit warns when the laboratory's message names another patient than the chart (`MedLabPatientCheck.GetDifference`). Charts merged into the patient's count too, and the answer does not have them; and while `PatientDOBMasked` is on the
answer leaves the chart's birth date out for everybody, though the message still has its own. From this answer the client would warn wrongly, or not where it must. So the service says it, by the rule of its own alert at the import: `PatientDifference` of each report, null for the same patient, or `Name`, `Birthdate`, `NameAndBirthdate`. A chart that was merged into the patient's counts as theirs, and
it is worked out with the values as they are stored: the answer says only that something differs. A word that the program does not know, or a missing one, makes the answer unusable: a warning is never left out in silence.
A patient chosen in the window before it is saved is compared by what is known of them: a chart merged into theirs is another one then, and a hidden birth date is not compared, which the window says.

# Part 7. What the API doesn't have

The calculation of the measures has no operation yet; it comes later. Nothing is taken out.

| Window | With reading through the API | The words |
|---|---|---|
| Measure Calc (`FormEhrMeasureCalc`): the calculation of about 56 measures with the work tables of `EhrMeasures` | opens, with its words where the progress stands; the providers, the stage, the days, Refresh and Print are off; nothing is asked and no work table is made | "The calculation of the measures isn't available through the OpenPMS API yet." |
| A measure's detail (`FormEhrMeasureCalcDetail`) | can't be opened: Measure Calc has no rows | none |

**The patient list** (`FormPatListResultsEHR2014`, `EhrPatListElements.GetListOrderBy2014`) looks through all patients by any criteria, which no list of one table can answer. It is a report of `runReport`, `EhrPatientList`, with the criteria as its conditions
(`EhrPatientList` in `Api/ReportsArea`); the window goes that way with the other reports (`ReportRuns.IsByApi`). On the way a fault was found and corrected: the days asked for of a lab result were compared as texts of two forms (`20260621…` with `2026-06-21`), so that only the years counted and the last year's results were left out
(`ReportBugsDbTests`). Both days belong to every range now, and a row without a day to none; a patient without a birth date has no age. A medication without an entry in the list (`MedicationNum` 0, or an entry that is gone) goes by its `MedDescript`; it was looked for with
an entry of the number 0, and never found.

- **Every condition of the window arrives:** age, gender (which leaves nobody out and adds its column), communication preference, problem, medication, allergy and a lab result of each of its ten kinds, with their days, up to 20 together. The same kind may stand there twice.
- **What the service can't be asked is said before anything is asked,** and no list is made: more than 20 conditions, and a lab value that is no date, no time of day or no number where its kind is one. The database took such a value for 0, or compared the date as a text.
  A date may be written as staff write it (12/31/2026), too. A period that ends before it begins has nobody in it, as before, and is not asked for.
- **As before, not looked at:** the unit of a lab value; its value and comparison where the result is a text or a structured number, and the comparison where it is a code.
- **Order:** by name. The program's query has no order.
- **Rights:** the Chart module's permission. The button in the Reports window opens the conditions for everybody who opens that window; a user without the Chart module is told so at Results.
- **A birth date that the user may not see** is not in the answer: it is a mask on the screen (View asks for it), on paper and in a file (`GridCell.TextFile`). From the database paper and the file have it whole.
- Compared by "Report, EHR Patient List" in `tests/ApiTrialTests`; the window by `ReportsByApiEhrListDbTests`.

# Part 8. The plain rows

What belongs to one order (notes, specimens, copies, clinical information) comes with the order (`getEhrLabWhole`), also for an order that was read as a row of a list. Who else has the number of an order (`EhrLabs.GetOther`) is asked of `listEhrLabs` by the number, and the
patient's record for vaccines (`EhrPatients`) of `getEhrPatient`.

Many of these windows, and the makers of the CCD documents, ask for the rows of one table by the patient, the appointment or the order, or for one row by its number. The API has these lists (`ApiRows`), with all columns that are used; so each such method asks there where
the area is read through the API (`ApiRouting.IsReadRouted`, `ApiArea.Clinical`), and every caller is served by it. Nothing new is asked of the service.

| Methods | |
|---|---|
| `EhrNotPerformeds.Refresh` | |
| `VaccinePats.Refresh`, `VaccineObses.GetForVaccine` | |
| `EhrMeasureEvents.Refresh`, `GetAllByTypeFromDB`, `GetLatestInfoByType` | the last two of all patients, by kind and days |
| `RxPats.GetPermissableForDateRange`, `Procedures.GetProcsRadiologyCpoeForPat`, `ProcNotes.GetProcNotesForPat` | what the EHR window's summary asks beside them: the patient's rows, chosen here |
| `EhrMeasures.GetInOrder` | asks nothing: the table `ehrmeasure` has one row of each kind of measure and nothing that staff enter, so its rows are made here |
| `EhrLabs.GetOne`, `GetByGUID`, `GetAllForPat`, `GetAllForPatInDateRange`; `EhrLabResults.GetForLab`, `GetAllForPatient`; `EhrLabImages.Refresh`, `IsWaitingForImages` | the days of a range are compared here, as the database compares the text |
| `EhrCodes.GetAllFromDb`; `Ucums.GetAll`, `GetAllCodes`, `GetByCode`, `GetBySearchText` | read whole; the EHR codes are then kept in memory, as before |
| `ReminderRules.GetRemindersForPatient` | `listReminderRulesForPatient`: the service applies the rules, in place of five lists |
| `EhrAmendments.Refresh`, `EhrCarePlans.Refresh`, `EhrSummaryCcds.Refresh`, `EhrAptObses.Refresh` | `EhrAmendments.GetOne` not: it is asked for the scan of a practice that keeps images in the database, which the row does not have |
| `MedicalOrders.GetOne`, `GetOrderTable`, `GetLabsByDate`, `LabPanels.Refresh`, `GetOne`, `GetPanelsForOrder`, `LabResults.GetForPanel`, `GetAllForPatient`; `Procedures.GetProcsForFormProcBandingSelect` | |
| `PerioExams.Refresh`, `GetOnePerioExam`; `PerioMeasures.GetForPatient`, `GetAllForExam`, `GetSkipped` | the readings from the answer of the Perio Chart (`getPerioChart`), which leaves out a row that has nothing |
| `MedicationPats.GetOne`, `DrugUnits.GetOne`; `Medications.GetMedicationsByPat`, `AllergyDefs.GetByDescription` | the medications of the patient's rows are taken from the program's cache; the allergies are a small list, read whole |

**Reminder rules: four corrections in the service** (`listReminderRulesForPatient`). They are made there alone, as its answer takes the place of this code:

- An age rule isn't met by a patient without a birth date, or with one in the future; here such a patient counts as 0 years old and meets every `<` rule.
- An age rule whose value is empty or no number isn't met, and the other rules still show; here the window shows no reminder at all.
- A laboratory rule without a text isn't met; here every result meets it.
- A rule that names no problem, medication or allergy isn't met; here it meets an entry that names none either.

Resolved, inactive and stopped entries count, as here.

The vital signs, the measure events by their kind and one row of `EhrNotPerformeds` and `Diseases` come with the Chart.

The order is that of the program's question, and the row's number where that leaves it open: the database gives rows of the same day in any order. Compared by `EhrReads` in `tests/ApiTrialTests` (READS-G10).

**Still open before the access to the database ends:** the patient's documents in the window of an order's images
(`Documents.GetAllWithPat`), which belong with the Images module; and the measures of Measure Calc, whose calculation moves as a whole, later, and of which nothing is given up.

**A difference staff see:** the summary of the EHR window stays the program's calculation over the rows above. In its Modified Stage 2 one line, Secure Messaging, says through the API "Web mail can't be checked here yet." and has nothing in the column Met (N/A for a patient without a visit, as before): no operation finds web mail by the patient it is about. It comes with the report of the measures.
