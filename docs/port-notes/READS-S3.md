# READS-S3: the Family module compared with `getFamilyModule`

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Before piece S3 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure) is built: what the Family module shows today, field by field, against the operation of the specification that will answer it, what was decided about the differences, and what the program has to do.
Part E says what is built, part F what it cost and what it proved. It came with version 1.0, as all reading through the API.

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
- **Windows that get the module's patient or family** read for themselves: Edit Patient, the new clone, the choice of a subscriber, bringing clones in step. Otherwise they show or compare a mask. When Edit Patient's own reading is built, the family of a patient who was just added in Select Patient goes with it: until then that one reading stays with the database.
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
| D2 (fixed) | A discount plan that insurance replaced is dropped by the data from before the read: the message comes when staff leave or refresh the patient, and until then the screen shows both | `ControlFamily.RefreshModuleData` |
| D3 (fixed) | The guardians begin with a comma when the first row is no guardian | `ControlFamily.FillPatientData` |
| D4 | The menu items View SS# and View DOB, and their handlers, are added again at every refresh. **Fixed ahead of the move** with the Chart's ([READS-CHART](READS-CHART.md), D9) | `ControlFamily.FillPatientData` |
| D5 (fixed) | A patient field in the super family's list whose definition is gone would stop the screen: no check for null. The same for the row Super Head when the head's chart is gone | `ControlFamily.GetCellTextSuperFamPatField` |

## E. Built

Switched off (`ApiRouting.IsReadRouted`): until it is on, the module reads the database as before.

| Part | Where |
|---|---|
| Any screen that is one question: the session, when it asks, what an event and a save do, what comes with no answer | `OpenPmsDentalBusiness/Api/ApiScreen.cs`, `ApiScreenSession.cs`. The schedule uses the second too |
| What lies over the content while the answer is on the way | `OpenPmsDental/UI/ScreenNoticePanel.cs`, `ScreenLoadNotice` |
| The question, and the answer made into the module's rows | `OpenPmsDentalBusiness/Api/Patients/FamilyModuleReads.cs`; what the rows did not have, in `FamilyModules.LoadData` |
| A line for whoever else calls it | `FamilyModules.GetLoadData` |
| The module: asks, draws, saves for its screen | `ControlFamily.Reads.cs`, and branches in `ControlFamily.cs` |
| Viewing a masked number | `Patients.ViewSsn`, `ViewBirthdate` |
| The pop-ups of the patient come with the module that is on the screen | `FormOpenDental.FillPatientButton`, `ControlFamily.WhenPopupsHere` |

How it behaves:

- **A patient is one call,** with the parts that the practice's display fields and preferences show. The window goes on at once, and no command has the patient before any more. What was drawn stays for 0.15 seconds and takes no click ([below](#while-a-patient-is-on-the-way));
  then the toolbar is off and "Loading..." stands in place of the content. The module asks the database nothing.
- **Shown again without a change** costs no call. Coming back from another module is an opening, with its line in the audit trail; reading once more (Refresh, an event) is none.
- **Somebody chosen in one of its lists** is loaded first, and the main window is told then: a row of the super family or of the clones is no whole patient.
- **A save from the module brings it along:** everything that is saved while a command of the toolbar or a double click runs. No call follows.
- **What follows the drawing** comes once for each choice of patient, not for each drawing: the dashboard, the workflow history, the repair of a subscription without a plan, a discount plan that ends with insurance.
- **No answer:** the text says why, and the patient comes as soon as there is an answer. A patient that is shown stays. A deleted patient, and an archived one that this user may not open, leave nobody selected, as before.
- **The picture** is read from its folder in the background, and not again while it is the same one.
- **Windows opened from here** that show, change or compare the patient read the patient for themselves (part C). They still read the database: they move with their own areas.

### While a patient is on the way

The same for the Family, Account, Treatment Plan, Chart and Images modules. The module forgets the patient before the next one is asked for, and the main window's title and commands have the next one's number already; so nothing
may still end on what is drawn of the one before.

- **What lies over the module** (`ScreenNoticePanel`) takes each new click. When it appears for another patient, the module lets go of the mouse, the keyboard and an open menu (`HeldCommands.LetGo`), so the end of a click that began
  before falls on it; the keyboard goes back to the same box when the patient is there. When the same patient is asked for again (another day, another part), nothing is taken from the user.
- **A double click on another family member** in the Family module's list chooses them and opens Edit Patient, as when the window waited. The second click falls on what lies over the module: when it makes a double click with the first
  (`SecondClick`, by the mouse's own settings), the module remembers it and opens the window once they are shown. It is forgotten when somebody else is chosen, the module is left, no answer comes, or another window is open over the program by then. No other list had both: a click in the
  Account's family list, the super family or the clones only chooses, Select Patient closes with the choice, and the schedule waits for its patient, so the double click on an appointment is one.
- **Grids and toolbars raise nothing** while their module says that it holds its commands (`IHoldsCommands`, one property for each module). That is the one place for all their handlers.
- **The keyboard** stays with what lies over the module: Tab and the arrows reach no button of the patient before, and a typed letter presses none. What is typed meanwhile is lost, as nobody is there to take it. The Treatment Plan's
  buttons outside the toolbar (Save TP, New TP, Delete, Plan Appt, the priorities) ask `IsHoldingCommands` themselves, since they are not covered while the plans are brought in step.
- **A code that is being typed in the Chart** stays when the same patient is drawn again (`ControlChart.ClearButtons`). Another patient begins with an empty box.
- **The Appointments module** reads its patient while the window waits, and forgets the one before first: without an answer nobody is left in it.
- **The main window** has the number of the patient who was chosen before the title is theirs. When what shows them fails between the two (no answer, a refusal, a fault), nobody is chosen: the number, the title, the toolbar and the module
  are empty, and the message says so (`PatientChoice.Show`; who hears of the new number is inside it too). A log-on goes on without a patient then. With an empty title the number is 0 always (`FillPatientButton`).
- **What a command does later** (a print dialog, a statement or a payment that waits for the family's aging) is done only while the patient is shown for whom it was asked for.
- **A photo of the Video window** is filed at once to the patient whom the title shows at that moment, and comes with their images. **A file of the automatic import** waits for that patient; when another one is chosen first, it stays
  in the folder, and the program says so.

**Program links** use `getPatientForProgramLink` (B2) as soon as patients are read through the API ([READS-LINKS](READS-LINKS.md)).

**One difference on purpose:** a hidden birth date is xx/xx/xxxx for everybody; made from the date itself, it tells by its length that day and month have one digit.

Tests: `OpenPmsApiTests/FamilyModuleTests` (the module itself: the same lists, colors, toolbar and picture both ways, to the pixel; every row column by column; no question to the database; what works while a patient is on the way; D2, D3,
D5), `FamilyScreenTests` (calls, openings, events, saves, no answer, another user, masks, a part that is missing), and "Family, change of patient" of `ReadBudgets.tsv` in `FamilyScreens`.

### The module's commands

What the buttons asked of the database besides the module's answer (`ControlFamily.Reads.cs`, `FamilyRows`):

| Button | Read through the API |
|---|---|
| Delete Patient | nothing is asked before it. `deletePatient` refuses with every kind of record that stands in the way (409 `in_use`, `Kinds`), and the window lists them in the same words and order |
| Move Patient | who was merged comes with the module. That the family is with a collection agency is `movePatient`'s refusal (409 `sent_to_collections`): then the question is asked, and with Yes the move is sent again |
| Add Clone, Break Clone, Synchronize Clones | the group and its original come with the module (`Clones`, the original first), so Add Clone starts from the original and Break Clone knows what to ask |
| Add to Super Family | the members of the other super family are `listPatients` |

**Two deviations,** both only read through the API:

- "Delete Patient?" is asked first, and then the list of what has to be deleted before. The database is asked first, so there the list comes without the question.
- The question about the collection agency comes after the family to move to was chosen, not before.

## F. The measure

What [api-reads.md, 15.4](../specs/api-reads.md#154-the-measure) asks for, as [for the day of the schedule](READS-S2.md#g-the-measure) and with the same limits: the stand-in answers at once, and drawing is not in the times.

**Times,** taken as for the schedule (`ReadBudgetTests.MeasureScreens`), one patient after another in a family with insurance:

| Screen | Budget, cable / Wi-Fi | Through the API, 0.3 / 3 / 10 ms delay | From the database, 0.3 / 3 / 10 ms delay |
|---|---|---|---|
| Family, change of patient | 50 / 100 ms, 1 call | 3 / 5 / 12 ms, 1 call | 28 / 134 / 406 ms |

**Methods and values.** 33 reading methods answer the module today: 23 in `FamilyModules.GetLoadData` and 10 that `ControlFamily` calls for itself (discharge date, pending insurance, history of procedures and claim procedures with its dates, the super family's head, clones, employer, carrier, pop-ups). One operation replaces them.
`EveryRow_IsTheSame_ColumnByColumn` compares more than 800 values of three patients in every column that is served, and the module itself is compared both ways to the pixel.

**Differences found so far,** by reading the code and by comparing with the stand-in:

| Kind | How many |
|---|---|
| The API's: a fact that was missing or not described (A) | 9, all in its specification since |
| Decisions (B) | 4 |
| The program's own faults (D) | 5; three are fixed here |

**What building it changed in the first screen:** the two share the session, the way an answer is asked for, and the text in place of the content. That text was 1.5 times too large on a monitor at 150%, in both.

**Time spent on the program's side,** by the AI assistant that built it, from the first reading to the last picture: 0.5 hours of work and 2.2 hours of waiting for 5 builds and 11 runs of tests, most of it for the one place where tests run one at a time.
The comparison (A to D), the specification and the service came before, or elsewhere, and are not in it.

**Not known yet,** because it needs the trial with the service: the differences on the same data in both, and how many rounds it takes until there is none.

## Slow today, or read twice

28 to 32 trips for a patient ([SPEED](SPEED.md)). Of these:

- **For each row:** two questions a coverage to check its plan, though subscriptions and plans are read right after; one for the name of each subscriber or guardian outside the family.
- **Twice:** the super family (members, then guarantors), the merge links (family, then super family), the question about clones for the toolbar, the recalls after they were brought up to date.
- **For nothing:** the super family and the clones when these features are off. The history dates read all completed and existing-other procedures and all their claim procedures, whole rows, even when the insurance grid is hidden.
- **While the window waits:** the picture's folder and small picture on the share.

## Not read

The service's code; what the windows for recalls, referrals and family plans read once they are open; what plug-ins do. The windows opened from the module were looked at only for what they take and save, the bridges only by search.
