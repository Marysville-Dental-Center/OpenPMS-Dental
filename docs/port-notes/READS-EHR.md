# READS-EHR: medical labs, lab orders and vaccines, read through the API

What these windows read today, what one answer of the service has to bring in its place, and what is missing in the specification. For the package of [reading through the OpenPMS API](../specs/api-reads.md) that moves them.
Nothing is switched on by this note, and no code came with it.

**Compared:** the program at `62e8fd1cf` with OpenPMS-Dental-API's specification at `0549752` (2026-12-28). By reading only: nothing was run or measured, and the service's code was not read.

FML is `Forms/FormMedLabs.cs`, FME `Forms/FormMedLabEdit.cs`, ML `Data Interface/MedLabs.cs`, MF `Data Interface/MedLabFacilities.cs`, MR `Data Interface/MedLabResults.cs`, FLO `Forms/FormEhrLabOrders.cs`, FLE `Forms/FormEhrLabOrderEdit2014.cs`,
FV `Forms/FormEhrVaccines.cs`, FVE `Forms/FormEhrVaccinePatEdit.cs`.

**Verdicts:** *BUG* the program is wrong today; *CLOSE (API)* the service adds something; *CLOSE (program)* the program adapts.

**In short.** The saves of these windows are the API's already, and three of the four lists have their answer. **One answer is missing: the window of a medical lab** (Medical Lab Edit), which is several reports of one specimen with their results and laboratories.
Two small things are missing beside it: the number of results in the list of lab orders, and one question for the lab orders of a patient with what a rule of the program needs. Four faults were found (MD1 to MD4).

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

FLO lists a patient's orders and counts the results of each: `EhrLab.ListEhrLabResults` is read for every row, only for `Count`.

- **L2, CLOSE (API):** `ResultCount` in the rows of `listEhrLabs`. Everything else the list shows is in the row.
- **One order:** `getEhrLabWhole` has it with everything it is saved with, and the window takes it already where the area is saved through the API (`LabSaves.GetWhole`). Opened from the list the program first uses the row, then the whole. **Nothing is missing.**
- **Pictures of an order:** `listEhrLabImages` with the lab, and the documents of the patient, which the Images module has.
- **A message pasted in** (FLO, `FormEhrLabOrderImport`): each order in it is looked for by its two numbers. `listEhrLabs` has `OrderNumber` and `OrderUniversalID` for that. Reading the message stays the program's; saving it is `saveEhrLab`.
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
