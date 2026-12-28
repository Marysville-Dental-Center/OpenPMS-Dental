# READS-S3: the Family module compared with `getFamilyModule`

Before piece S3 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure) is built: what the Family module shows today, field by field, against the operation of the specification that will answer it, what was decided about the differences, and what the program has to do.
Nothing is switched on by this note, and no code came with it.

**Compared:** the program's `FamilyModules.GetLoadData`, `ControlFamily.cs`, `ControlFamily.Routed.cs` and the data methods they call, at `7f9ef45dc`; `getFamilyModule` of OpenPMS-Dental-API at `733de8a`, with its schemas, the list of events, and the 52 saves that name this screen (`x-screens`). The service's side is what the specification says; its code was not read and nothing was run.

**Columns.** All 18 kinds of rows were compared with the program's table types. Every column that the screen uses is in the answer. Only worked-out or internal ones are not (`Patient.Age`, `Specialty`, `SecurityHash`, `Document.RawBase64` and the like).
The Family module does not show the verification dates of insurance, nor the public health fields (site, grade, urgency); the site is needed for the title bar only.

## Published since

What the specification says since of the points below (main at `ddba988`, 2026-12-27); where the two differ, this section holds.

| Point | In the specification |
|---|---|
| A1 | `InvalidPatPlans` names each coverage with its `InsSubNum`. `IsSubscriptionGone` says that the subscription itself is gone: then there is nothing to repair, and the coverage goes with `deletePatPlan` |
| A2 | `patient.family_changed` is sent for a new member too |
| A3 | `system.screens_changed` tells a user that something they may not see has changed what a screen shows |
| A4 | `saveProcedureInsuranceHistory`, `deleteInsPlan`, `deleteInsSub`, `saveInsPlanEdit`, `movePatient`, `setPatientGuarantor` and `mergePatients` name the screen |
| A6 | the orders are stated |
| A7 | the promise is gone: the program sorts the benefits as it shows them |
| A8 | `patfielddef.*` counts for all |
| B1 | the part `PopUps` |
| B2 | `getPatientForProgramLink`, `POST /patients/{PatNum}/ForProgramLink` |
| B4 | 403 `patient_archived` |

**Showing a masked value** (`showPatientField`, and `logPatientFieldView` where the program has the value already) takes the name of the place, and has those of the other windows too. In Edit Referral and in a screening it takes the record's number (`ReferralNum`, `ScreenNum`), answers what stands in that record, and 404 when the record is not the patient's.

**A chart that was merged:** `getPatientMergedInto`, `GET /patients/{PatNum}/MergedInto`, says into which patients, for the offer to take the chart that was kept before an appointment is made. It is no opening of the record.

**Choosing a patient:** each row of `searchPatients` says with `MayOpen` whether the user may open that chart.

## A. For the service

Handed to its session, the most important first.

| | What | In the program |
|---|---|---|
| A1 | `HasInvalidPatPlans` says only yes or no, and the bad coverage is left out: `repairInsSubPlan` needs its `InsSubNum`. The answer has to name them, and say what holds when the subscription itself is gone | `PatPlans.IsPatPlanListValid`, `InsSubs.ValidatePlanNum`, `CoverageCalls.Repair` |
| A2 | Patient events count by the patients in `Covers`. Somebody who is not among them yet is missed: a new member of the family (`savePatientEdit` of a new patient, `addFamily`) and a new clone bring `patient.created` with a number the screen does not know. `patient.family_changed` has to be sent for a new member too, with the guarantor; clones need an event with the original's number; `breakPatientClones` names no event; which event says that somebody was merged has to be stated | |
| A3 | Three kinds of events never reach a user who has only the Family module's permission: `document.*` (a new picture) needs `ImagingModule`; `procedure.*` and `claimproc.*` (the dates of the insurance history) need the permission of another module | |
| A4 | Saves that change this screen and do not name it: `saveProcedureInsuranceHistory`, `deleteInsPlan`, `deleteInsSub`. Less important, a second read will do: `synchRecalls`, `importPatientForm`, `mergePatients`, `updateDiscountPlan` | `FormInsHistSetup.butSave_Click`, `FormInsPlan.butDelete_Click` |
| A5 | Opening a chart without an image folder calls `ensurePatientImageFolder`, which writes to the patient's row and sends no event. The `ETag` that the answer has just given must not become old by it | `ImageStore.GetPatientFolder` |
| A6 | Orders the text does not state: members after the guarantor by birth date (a client that gets masked dates cannot sort); guardians by relationship; referrals by `ItemOrder`, without those whose source is gone; recalls (the last Prophy or Perio row wins); patient fields (the first of a name wins); which one of several discount subscriptions or payor types; the picture (a hidden image category does not count, then the order of the categories) | `Patients.GetFamilies`, `RefAttaches.RefreshFiltered`, `Documents.GetPatPictFromDb` |
| A7 | "In the program's order" for benefits depends on the coverage categories, the code groups and the procedure codes. Either `covcat.*` and `procedurecode.*` make the screen old, or the promise goes: the program sorts for itself | `Benefit.CompareTo`, `Benefits.GetDisplayMatrix` |
| A8 | `savePatFieldDef` and `mergePatFieldPickItems` change patients' values: an event for each patient, or `patfielddef.*` for all | |
| A9 | Two texts: ages are null also for a birth date before 1880 or in the future, and are counted to the date of death; the subscriber of a pending insurance is among `OtherPatients` | `PatientLogic.DateToAgeString` |

## B. Decided (by the lead session, 2026-12-27)

| | Question | Decision |
|---|---|---|
| B1 | The pop-ups are asked for by the main window at each change of patient (`FormOpenDental.FillPatientButton`, `Popups.GetForPatient`: three questions), not by the module | **A part `PopUps`** in the answer of each module's screen |
| B2 | A program link started from the toolbar gets this screen's patient. With masks it would send an empty birth date, or x's for a social security number | **An operation of its own for program links,** by link ([what each sends](../specs/api-program-links.tsv)). It is needed before S3 is switched on |
| B3 | The title bar shows the birth date when it is set to (`ShowIDinTitleBar` 3), and the dashboard gets this module's data; neither asks for `PatientDOBView` or the practice's masks | **Both follow the masks** |
| B4 | An archived patient, and a user without `ArchivedPatientSelect`: the program reads, writes the line of opening, and then clears the screen | **The service refuses** |

There is no question about clinics on this screen, in the program or in the service: it is asked where a patient is chosen.

## C. What the program does

- **View SS# and View DOB** ask `showPatientField`. Today they show the number that is in memory already.
- **An age without a birth date** means that the date is masked: the mask is drawn. The service's mask of a social security number gets its dashes from the program (`SSNFormatHelper` tests for digits and leaves x's alone).
- **Rows of the super family and of clones** are no whole patients any more. A click gives the row to `PatientSelected` first, whose title and pop-ups need the site, the birth date, the guarantor and the super family. So the screen is loaded first and the patient selected then.
- **Windows that get the module's patient or family** read for themselves: Edit Patient, the new clone, the choice of a subscriber, bringing clones in step. Otherwise they show or compare a mask.
- **It stays with the program:** which parts are asked for (from the display fields and preferences), words and colours, the order of the super family, hiding merged and deleted members, "No History" for a row without a date, the picture's file and small picture, and `Openpms-Background` when the same patient is read once more.
- **What opening writes today:** the line in the audit trail (last; the service writes it first), the repair of a subscription without a plan, the name of the image folder and the folder itself, the file of the small picture. A discount plan is dropped when there is insurance, at the next refresh.
- **One harmless difference:** of a clone's several specialties the service answers the first by name, the program the first row found.

## The Popups window

`listFamilyPopups`, `GET /popups/ByFamily`, compared with `Forms/FormPopupsForFam.cs` (the specification at `22ba9e5`). 1 call fills the window, for today's two questions and one for the name in each row. Edit Popup takes the row with its `ETag`, and `createPopup` and `updatePopup` bring the list back.

| | In the window | From where |
|---|---|---|
| Rows, order, disabled, deleted | as the window works them out today | the answer (`WithArchived` is the box for deleted ones) |
| Last viewed | the time the popup came up on this computer | memory, as today |
| Popups of an automation | put into the list by the window, after those that count and before the disabled ones | memory. **The name of their patient and whether they belong to the family are not in the answer** when that patient has no popup of their own: the program keeps the name and the guarantor when the automation comes up. Today it asks for both, for each of them |
| The date of the last change, the former texts | one question each, when a popup is opened or its history is asked for | `listPopups` with `PopupNumArchive` |

## D. The program's own bugs

They are fixed with the move, each a deviation with its test, since one release has everything.

| | Bug | Place |
|---|---|---|
| D1 | The social security number is masked by the practice's setting only: a user without `PatientSSNView` sees it. The birth date asks both. **A changed right** | `ControlFamily.FillPatientData`, `FrmPatientSelect` |
| D2 | A discount plan that insurance replaced is dropped by the data from before the read: the message comes when staff leave or refresh the patient, and until then the screen shows both | `ControlFamily.RefreshModuleData` |
| D3 | The guardians begin with a comma when the first row is no guardian | `ControlFamily.FillPatientData` |
| D4 | The menu items View SS# and View DOB, and their handlers, are added again at every refresh. **Fixed ahead of the move** with the Chart's ([READS-CHART](READS-CHART.md), D9) | `ControlFamily.FillPatientData` |
| D5 | A patient field in the super family's list whose definition is gone would stop the screen: no check for null. Read in the code, not tried | `ControlFamily.GetCellTextSuperFamPatField` |

## Slow today, or read twice

28 to 32 trips for a patient ([SPEED](SPEED.md)). Of these:

- **For each row:** two questions a coverage to check its plan, though subscriptions and plans are read right after; one for the name of each subscriber or guardian outside the family.
- **Twice:** the super family (members, then guarantors), the merge links (family, then super family), the question about clones for the toolbar, the recalls after they were brought up to date.
- **For nothing:** the super family and the clones when these features are off. The history dates read all completed and existing-other procedures and all their claim procedures, whole rows, even when the insurance grid is hidden.
- **While the window waits:** the picture's folder and small picture on the share.

## Not read

The service's code; what the windows for recalls, referrals and family plans read once they are open; what plug-ins do. The windows opened from the module were looked at only for what they take and save, the bridges only by search.
