# PLAIN-READS: the plain readers of the data layer through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

A window that needs one patient, one procedure or a family's subscriptions asks a method of the data layer (`Patients.GetPat`, `Procedures.GetOneProc`, `InsSubs.RefreshForFam`). This note is the design of those methods through the OpenPMS API, and says which are done.
A reader asks the API where its area is read through it (`ApiRouting.IsReadRouted`), as every area is since 1.0. What it rests on: [api-reads.md](../specs/api-reads.md) and [api-rows.md](../specs/api-rows.md).

## The rules

- **In the data layer, not in the windows.** The method keeps its name, its parameters and what it returns, so each window that uses it is moved with it.
- **No operation of its own.** Each reader uses the table's own get and list, with the filters they have (`ApiRows`, by the generated description of the table). A question that the list cannot answer yet asks for a filter or a field there, never for a new operation.
- **Many records are one question,** in pieces of as many keys as the operation takes; never one question for each record.
- **The same few columns.** A method that gives eleven columns of a patient from the database gives the same eleven, and the others stay empty.
- **Not inside a save that still writes the tables itself** (`KeepDirect` of the area): it works on the database's rows.
- **What the user may not see is not known.** It is never empty, 0 or 1/1/0001: see the next section.
- **Nobody is nobody:** null, a new row or an empty list, as the method gave it before.

## What the user may not see

The API leaves a patient's birth date out for a user without `PatientDOBView`, and masks the Social Security number for one without `PatientSSNView`. The row says so:

| | Told | Not told |
|---|---|---|
| `Patient.Birthdate` | the date | `ColumnNotKnownException`, with the column's name |
| `Patient.Age` | counted from it | the age that the answer tells beside the row (`AgeYears`), else the same error; an answer that says there is no age means that there is no birth date |
| `Patient.SSN` | the number | the same error |
| `Patient.IsBirthdateTold`, `IsSsnMasked` | true, false | false, true |
| `Patient.SsnShown` | the number | the API's mask; for a screen only |
| `Patients.GetBirthdateShown`, `PatientFieldShown.Birthdate(patient, ...)` | as before | the mask |

- **What shows it shows the mask:** the Chart and Family modules, Edit Patient, the import of a form, Insurance Verification List, Edit Med Lab, Add Clone and the Infobutton. The title bar has nothing in its place.
- **What compares, stores or sends it** never gets a mask or a wrong date: it stops with the error, unless it is one of the purposes below.
- A mask that stands in the database, from an import of long ago, is a text like any other. Only an answer of the API marks its number.
- **The class.** The two columns are properties over a private field, as the columns of other tables that an answer can be without ([api-rows.md](../specs/api-rows.md)). Whoever reads the class by reflection goes through `TableColumns` and finds them in their old places;
  the older remoting layer's XML and a copy of the row have them. A row of the database has all its columns, so nothing changes for it.

### Needed all the same

The program does more with the two values than show them, for every user: what is printed is printed in full, and a claim or a message has them whole. Paper has its answer: `getPatient` with `ForPrint=true`, which the service enters in the Audit Trail. An age needs neither: see below the table. For the purposes that are left the program would read that patient from the database, which no computer of a practice has. Both only when the user lacks one of the two rights:

| `HiddenValuesFor` | Where | Ends with |
|---|---|---|
| `Paper` | the headings of Medical, the chart's notes, treatment plans, images and perio charts, the banner over an image capture, the fields of a sheet that the program fills itself, Canada's printed forms | done: `getPatient` with `ForPrint`; an answer that has them masked all the same is refused |
| `Claim` | the paper form, a batch and its check, where the program writes them itself; Canada's claims, questions about coverage; the attachments and checks of ClaimConnect and EDS | the server's files and forms |
| `Message` | the practice's own HL7 messages (a practice that uses them stays on the version before) | the server's messages |
| `SummaryOfCare`, `Immunizations`, `Visits`, `LabOrder` | the health records and messages that the program makes: both values, for `LabOrder` the birth date, also in a lab case sent to Glidewell | done: `getPatientForProgramLink` with `HealthRecord` in place of the link |
| `Prescription` | the patient's data for electronic prescriptions that this computer sends | `getPatientForProgramLink` with the link of the prescriptions |
| `AgeOnADay` | child recalls and the age limit of a planned procedure, where the program itself works them out | done: with the areas read through the API the server does |
| `Collections` | the placement of an account that the program sends itself | |
| `Masking` | to find the value in a message's text and hide it there | |

**An age on a day** (`PatientAges.GetOnDay`) comes from `AgeYears`, which the API tells everybody. It is exact for today; for another day a birthday may lie between, so it is the youngest and the oldest that the patient can have been, and where that decides something, nothing is decided:

| Window | For a user who may not see the birth date |
|---|---|
| Fill eForm, "Patient is a minor" | as for everybody on the form's own day; for an older form whose patient may have been a minor or not, the field shows and keeps its answer |
| Edit Vital Sign | child or adult as for everybody. The BMI percentile, which goes by the month, is shown as it is stored; the API works it out at the save |
| Growth Chart | does not open, and says why: each point stands at the age on its day |
| Infobutton | the age and its group, in the first year of life the age alone |
| a new screening | the age; the birth date stays empty |

`PatientRows.WithHiddenValues(patient, purpose)` completes one patient that is handed over. `PatientRows.KeepWhole(purpose)` is for work that reads its patients itself: inside it `Patients.GetPat` asks for paper, and for the other purposes the plain readers of patients keep the database. Neither is for a window. A program link asks `getPatientForProgramLink`, and so does the analysis of a picture by Pearl.

**A text that somebody writes** is no such purpose: whoever may write an e-mail or a mount's text would only have to name `[SSN]` in it to read one. For a user without the right `[Birthdate]`, `[Birthdate_yyyyMMdd]` and `[SSN]` stay as they are written, never as a mask, and the program says before the text is saved or sent that it names what this user may not see (`Patients.GetHiddenFieldProblem`). The prefix of claims' identifiers can name them too: for such a user the prepared identifier is neither shown nor stored, and the claim keeps the one it has.

## Patients

| Reader | Asks | |
|---|---|---|
| `Patients.GetPat` | `getPatient` | also of a deleted patient |
| `Patients.GetLim`, `Family.GetLim` | `getPatient` | eleven columns, and nine |
| `Patients.GetFamily`, `GetFamilies` for one patient | `getPatientFamily` | the guarantor first, then by age, in the API's order, which knows the ages that the user may not see |
| `Patients.GetFamilies` for several | `listPatients` twice: the patients, then everybody with their guarantors | the same order as far as the birth dates are told |
| `Patients.GetLimForPats`, `GetMultPats` | `listPatients` by numbers | by number, each once |

The API's list has no deleted patients unless they are asked for. Whoever is missing in the answer is asked for once more among the deleted (`PatientRows.GetMany`), because an old row can still name one. The names beside lists (`NamesOfPatients`, Card Transactions) and the eligibility request go the same way now.

## Subscriptions, plans and coverage

| Reader | Asks | |
|---|---|---|
| `InsSubs.GetOne`, `InsPlans.RefreshOne`, `PatPlans.GetByPatPlanNum` | the table's get | `InsSubs.GetSub` and `InsPlans.GetPlan` ask only for what is not in the list that the caller has |
| `InsSubs.GetMany`, `InsPlans.GetPlans`, `RefreshForSubList`, `PatPlans.GetPatPlans` | the table's list by numbers | by number, each once |
| `PatPlans.Refresh`, `GetPatPlan`, `GetPatPlansForPat`, `GetPatPlansForPats` | `listPatPlans` by patients | in the order that each had: by `Ordinal`, or by number |
| `InsSubs.GetListForSubscriber` | `listInsSubs` by subscriber | |
| `InsSubs.RefreshForFam` | `listInsSubs` once for each member, `listPatPlans` for all, then the subscriptions of others that cover somebody | the list takes one subscriber; with a filter by several the members are one question |
| `InsSubs.GetNumbersOfPlans` | coverage, subscriptions and plans, one question each | |
| `Benefits.Refresh` | `listBenefits` by plans, and by the patients' coverage | in the program's order, each with what was decided about it and the yearly maximum. A subscription whose plan is gone adds nothing: before, it brought the benefits of every patient who has some of their own |
| `SubstitutionLinks.GetAllForPlans` | `listSubstitutionLinks` by plans | |

## Procedures, claim procedures, appointments and referrals

| Reader | Asks | |
|---|---|---|
| `Procedures.GetOneProc` | `getProcedure`, with the note `listProcNotes` | an empty procedure when there is none. The newest note, and of several in one second the last one; its second signature is not brought along, as before |
| `Procedures.GetManyProc`, `GetProcsFromClaimProcs` | `listProcedures` by numbers, with the notes `listProcNotes` for all of them | by number, each once; the second signature, too |
| `Procedures.Refresh`, `GetPatientData` | `listProcedures` by patient | by date, without deleted ones |
| `Procedures.GetCompletedForDateRange` | `listProcedures` by patient and days, with the notes `listProcNotes` | the status is looked at here; by number |
| `ProcNotes.GetNewestForProc`, `GetProcNotesForProc` | `listProcNotes` by procedure | whole, with both signatures |
| `Procedures.GetProcsForSingle` | `listProcedures` by appointment, or by planned appointment | in the order in which they were entered |
| `Procedures.GetProcsMultApts`, and with it `Appointments.GetApptsGoingToBeEmpty` and `CheckRequiredProcForApptType` | `listProcedures` by appointments (`AptNums`: attached or planned) | in the order in which they were entered |
| `ClaimProcs.GetHistList` | `listClaimProcs` by subscription and statuses, for the patient or, with a benefit of the family, for everybody; then `listProcedures` by numbers for codes and teeth | the renewal day and the claim that is left out are looked at here. The list has the claim procedures of every clinic, so the sums of a family are the same for a user who is limited to clinics |
| `Patients.GetGuarantorsForPatNums` | `listPatients` by numbers | each guarantor once, for aging after an insurance payment |
| `ClaimProcs.GetClaimWriteOffTotal` | `listClaimProcs` of the claim | received and supplemental rows of the procedure; for a payment that is typed the claim's rows are read once (`ClaimPayEntry.GetRowsError`) |
| `ClaimProcs.Refresh`, `GetPatientData`, `GetForProcs`, `RefreshForProcs`, `RefreshForClaims` | `listClaimProcs` by patients, by procedures and statuses, by claims | a patient's by the claim's lines, the others by number |
| `OrthoProcLinks`: every reader but `GetAll`; `OrthoCases.GetManyForPats`, `GetActiveForPat`, `GetActiveForPats` | `listOrthoProcLinks` by cases or by one procedure, `listOrthoCases` by patients | several procedures are found by their patients' cases: three questions at most |
| `Appointments.GetOneApt`, `GetMultApts`, `GetForPat`, `GetPatientData` | `getAppointment`, `listAppointments` | a patient's by time, without one on the unscheduled list that never had a time |
| `Appointments.GetAppointmentsForPat`, `GetFutureSchedApts`, `GetTodaysApptsForPat`, `GetUnschedApptsForPat`, `GetAppointmentsForProcs`, `HasOutstandingAppts` | `listAppointments` by patients, status and days, or by numbers | by time; now and today are the server's |
| `Procedures.AreAnyComplete` | `listProcedures` by patient | a broken or canceled visit does not count |
| `ProcGroupItems.Refresh` | `listProcedureGroupNotes` by patient | the links have no number of their own in the answer, and nobody asks for it |
| `PaySplits.GetUnearnedForPats`, `Payments.HasSameCardPaymentOnDate` | `listPaySplits` and `listPayments` by patients | unearned types that are hidden don't count |
| `Statements.GetStatements` | `getBillingList` with `StatementNums` and `Parts=Options` | what the Billing List has of them: not whole, never to be saved |
| `Patients.GetGuarForPat` | `getPatient`, twice when somebody else is the guarantor | |
| `Statements.GetStatement` | `getStatement` | without one that is gone |
| `Fees.GetFeeFromDb`, `InsPlanPreferences.GetOne` | `listFees` by schedule and code, `listInsPlanPreferences` by plan and code | the rules for overrides and dates are the program's |
| `Carriers.GetForClaim`, `ProcedureCodes.GetForClaim`, `ClaimProcs.GetPatPortionForClaim` | the claim's `listClaimProcs`, then its plans or its procedures | carriers and codes from the lists in memory |
| `Appointments.AssignFieldsForOperatory` | `getScheduleDay` with every provider | the providers of the place at that time |
| `Recalls.GetRecall`, `GetMultRecalls`, `GetList` of several patients | `getRecall`, `listRecalls` by numbers or by patients | by number |
| `Diseases.GetDiseasesForPatient` | `listDiseases` by patient and problem | by number |
| `Claims.GetClaimsFromClaimNums`, `Claims.Refresh`, `Etranss.GetMany`, `GetEtrans` | `listClaims`, `listEtrans` | a patient's claims by the date of service; without attachments, as before |
| `RefAttaches.Refresh`, `RefreshFiltered` | `listRefAttachs` by patient | in the window's order, without one whose referral source is gone |
| `Allergies`, `Diseases`, `MedicationPats`, `ToothInitials`, `OrthoCharts`, `OrthoChartRows`, `OrthoHardwares`, `PatFields`, `RefAttaches`: `GetPatientData`; `OrthoCases.Refresh` | the table's list by patient | in the order that each had |

The API's list has no deleted procedures. One that is missing in the answer is asked for by its number, because an old claim or note can still name it.

### What is not asked for any more

Some places read rows for a yes or no that the program or the save has already. They ask for nothing once the area's saves go through the API, so they need no right either:

| Place | Before | Now |
|---|---|---|
| Edit Procedure, Save, with another provider | the patient's claim procedures | those that the window shows. The save checks the provider once more and is told which claims the window knew of |
| Edit Procedure, Save, when somebody else may have saved the note | the notes, which are the Chart's | without the Chart module's right the window's own answer, `getProcedureEditData`, asked once more: the text, the user, and whether it is signed |
| A card that is saved for the first time (PayConnect, PaySimple, Credit Card Manage) | the patient's saved cards, for its place in their order | nothing: the API puts it after the others |
| Edit Procedures, for several at once | the patient's claim procedures | those of the chosen procedures, and on Save only when the provider changes |
| Edit Appointment, quick add; the insurance history of an eligibility answer | the claim procedures | nothing: the API works out the estimates and moves the history rows |

## The ledger, a patient's note and one image

| Reader | Asks | |
|---|---|---|
| `Payments.GetPayments`, `PayPlans.GetOne`, `GetMany`, `Adjustments.GetMany` | the table's list or get by numbers | by number, each once |
| `PaySplits.GetForAdjustments`, `GetForProcs`, `GetForPayPlans` | `listPaySplits` by adjustments, by procedures, by plans | a plan's by date |
| `PayPlans.GetForPats` | `listPayPlans` by patients, and by guarantor | a plan that is both, once |
| `Adjustments.GetForProcs`, `Refresh`, `GetPatientData` | `listAdjustments` by procedures, by patient | by date |
| `Payments.Refresh`, `GetTransfers`, `PaySplits.GetForPats`, `Adjustments.GetAdjustForPats` | `listPayments`, `listPaySplits`, `listAdjustments` by patients | by number. Transfers of all patients, which no window asks for, are still read from the database |
| `PaySplits.GetForPayment`, `GetForPayments`, `GetForPayPlanCharges`, `Adjustments.GetOne` | the table's list by payment, by payments, by plan charges; its get | |
| `Payments.AllocationRequired`, `Allocate` | the patient, for `Allocate` the family too, and what insurance is expected to pay on claims that were sent | the patient first, then the family by number |
| `Adjustments.GetAmtAllocated`, `PayPlanCharges.GetPatientPayPlanCreditsForProcs` | the splits by adjustment, the charges by procedure | |
| `PayPlanPeriodsSkipped.GetDates` | `getPayPlanEdit` | the skipped periods have no list of their own |
| `Benefits.GetForPlanOrPatPlan` | the benefits by plan and by the patient's coverage | as `Benefits.Refresh` |
| `PayPlanCharges.GetOne`, `GetMany`, `GetForPayPlan`, `GetForPayPlans` | the table's get, its list by numbers or by plans | a plan's by date. For the plans of some patients or guarantors the plans are asked for first |
| `PayPlanLinks.GetListForPayplan`, `GetForPayPlans`, `GetForFKeysAndLinkType`, `GetListForLinkTypeAndFKeys` | `listPayPlanLinks` by plans, or by what they are for | the list does not tell the number of a procedure from that of an adjustment, so the kind is looked at here |
| `PayPlans.GetAmtPaid`, `GetBalance`, `GetDueNow` | the splits of the plan; of an insurance's plan its claim procedures; the charges | |
| `InstallmentPlans.GetOne`, `GetForFams` | the table's get, its list by patients | of several the first by number |
| `RepeatCharges.ActiveRepeatChargeExists` | `listRepeatCharges` by patient | today is the server's |
| `RepeatCharges.GetForErx` | `listRepeatCharges`, all of them | the codes have a form (Z and at least three digits), which no filter knows; asked only for a new charge with the code Z100 |
| `SalesTaxProcs.GetProcNumsWithSalesTaxAdjustment` | `listAdjustments` by procedures | |
| `Patients.IsGuarCollections` | `getNewAdjustmentEdit` of the guarantor, which knows what the collection agency was told; without that `getPatient` | asked only where accounts are sent to the agency |
| `PatientNotes.Refresh` | `getPatientNote` for the patient and for the guarantor | |
| `Documents.GetByNum` | `getDocumentView`, which every module may ask | what somebody wrote about an image is not known to who opens it only to choose it, and the image itself is never in the row: it is asked for as a file |

The number 0 is what a row has that belongs to none. It is never asked for.

## Guardians, super families and merged patients

| Reader | Asks | |
|---|---|---|
| `Guardians.Refresh` | `listGuardians` by the dependant | by relationship |
| `Popups.GetArchivesForPopup` (Edit Popup, Audit) | `listPopups` by `PopupNumArchive` | the oldest first |
| `Patients.GetBySuperFamily`, `GetSuperFamilyGuarantors` | `listPatients` by super family | without deleted ones |
| `PatientLinks.GetLinks` for merges, and with it `WasPatientMerged`, `GetPatNumMergedInto` | `getPatientMergedInto` | one question for a patient. Of several patients only the archived ones are asked for, since a merge archives the chart it is made from; a chart that was merged and has another status since then is found only when it is asked for alone. An X-ray or a photo that is filed asks nothing: the refusal of `fileCapture` names whose chart was kept ([MA-ROUTE-IMAGES](MA-ROUTE-IMAGES.md)) |
| `Patients.GetPatientSpecialtyDef` | `listDefLinks` by the patient | |
| `Procedures.GetProcsByStatusForPat` | `listProcedures` by patient | those of the statuses, by date |
| `Counties.DoesExist` | the list in memory | |
| `Cdcrecs.GetAll`, for Edit Race and Ethnicity | `listCdcrecs` | sorted by the window |
| `PayorTypes.GetPatientData`, `GetCurrentType` | `listPayorTypes` by patient | by their first day |
| `PatRestrictions.GetAllForPat`, `GetPatientData`, `IsRestricted` | `listPatRestrictions` by patient | |
| `PatFields.GetPatField` | `getPatField` | |
| `InsPendings.GetForPat`, `GetForPats` | `listInsPendings` by patients | by patient and ordinal |
| `Patients.GetAllPatsFor834Imports` | `searchPatients` with the members of the file | see [below](#the-members-of-an-enrollment-file) |

Links of clones have no list of their own: the Family module's answer has them. Which other patient has an e-mail address that a save refused (`email_taken`) is what the API names, or the message stays general.

## The members of an enrollment file

Import Ins Plans 834 finds each member of the file among the patients by last name, first name and birth date. For that it read every patient of the practice. `MemberMatches` asks `searchPatients` for the whole file at once (`Members`, up
to 1,000 in one question, names and birth dates in the body); the answer has the numbers of the patients for each member, in the same order. Whom a member is stays as it was: capitals and blanks at the ends ignored, nobody
without all three, an archived or deceased patient only when nobody else matches, never a deleted one. It is asked for the preview, and at Import once more for those who had no match. A patient that the import itself adds is put into the
list here. Since the answer has numbers alone, a user who may not see birth dates finds the same patients. A patient whom the user chose by hand is read alone.

## PatientData

`PatientData` is one patient's data for the Chart and what opens from it. A list is null until somebody asks for it (`FillIfNeeded`, `ClearAndFill`). With the Chart read through the API the module's answer fills most of it at once
([READS-CHART.md](READS-CHART.md)); what is asked for later comes by `Api/Clinical/PatientDataReads.cs`, table by table, when it is first asked for:

- **A table's rows** by its plain reader above.
- **What is only asked about a procedure** (is there a payment, an adjustment, a claim, an ortho case, a treatment of several visits, a group note) by `getChartModule`, which says it of all the patient's procedures. The six lists come
  with one question and need the Chart module's right alone; the rows themselves would need the Account module's, and somebody who only has the Chart could no longer change a status. They are no whole rows: never shown, never saved.
- **Pictures and planned appointments** by the same operation. None of it is a second opening of the record.
- **The history of the benefits** is worked out from the coverage that is there. Before, a fill of the history alone was worked out from an empty object and stopped with an error; from the database it was always filled together with the coverage.
- **Set Complete, Set EO, Set EC for several procedures** read once what they are checked with, not once for each procedure. The API checks every one again when it saves.

## What the automations ask

An automation (Setup, Automation) looks at its patient before it does something: up to 16 kinds of conditions. **One question** takes the place of all these reads (`AutomationsAsked`): the patient, the
trigger, the procedure codes, and the numbers of the prescriptions or of the claim. The answer says which automations are met, and who referred the patient, for the one that prints a letter. It does not say
what a condition looked at. So nobody needs a right for that, and no automation is left out for a user without it.

- **Nothing is asked** when no automation has the trigger (and one of the codes), or none of those has a condition. The lists of automations and conditions are in memory.
- **What an automation does** stays with the program and its saves. After it showed a sheet, it asks again for one that comes later and needs a sheet of today.
- **A medication that the patient reported** to an electronic prescribing service triggers "Rx created" too. It is no prescription here and has no number, so only "controlled" is sent.
- **The status** (Change Patient Status): the save itself refuses a merged patient, an e-mail address that is taken, and a patient who died with appointments in the future. It names those, and the program asks
  about them and saves again, as Edit Patient does. Nothing is read before.
- **Restrict Scheduling:** the program read before and after whether it was restricted, for its line in the Audit Trail. The API writes that line itself.
- **An answer that does not come** does not stop what the user was at: the reason is shown.

The rules are in 169 made-up cases, which the API can run too: [AutomationCases.json](../../tests/ODOPTSTests/AutomationCases.json). They found six faults, corrected in the program ([BUGS-SETUP](BUGS-SETUP.md)).

These readers serve other windows too, and stay:

| Reader | Asks | |
|---|---|---|
| `PatRestrictions.IsRestricted` | `listPatRestrictions` by patient | |
| `LabResults.GetAllForPatient` | `listLabPanels` by patient, and `listLabResults` for each panel | |

## What the predeterminations ask

The run that makes and sends predeterminations (`PredetPreAuths.Run`, also at sign-in) and their column in the windows.

- **Procedures that only declined treatment options hold:** the API's states say it (`DeclinedOption`), so the plans and their declines are not read. The Treatment Plan module has the day of the decline from its own answer.
- **The alerts that an older version left** (`AlertItems.RefreshForType`): `getMyAlertItems`, those that this user has in the menu.
- The patient, the coverage, the procedures and the claim procedures come from the readers above, the claim from [READS-RD6](READS-RD6.md).

## Requests to Canadian networks

Insurance Claims offers three: outstanding transactions, payment reconciliation and summary reconciliation (`FormCanadaOutstandingTransactions`, `FormCanadaPaymentReconciliation`, `FormCanadaSummaryReconciliation`).
Each sends a message and stores the transactions with their answers, and the API has no operation for them. While the claims are read through the API the menu says that they aren't available yet (`CanadaL`), before a window opens. The same is said for the attachments of a claim (Edit Claim) and for a question about eligibility (Edit Insurance Plan) to a Canadian network, in their own words.

## The words and pictures of a sheet that the program fills

A treatment plan's and a payment plan's sheet are filled here, not by `fillSheet`, and their layouts can have any of the words in square brackets and a picture of the patient. `StaticTextData` asks the plain readers for
what a layout names, and for nothing else:

| Reader | Asks | |
|---|---|---|
| `TreatPlans.Refresh` | `listTreatPlans` by patient | the saved ones by date |
| `Procedures.RefreshForProcCodeNums` | `listProcedures` by patient | those of the codes, without deleted ones |
| `Appointments.GetOneOrderedByItemOrder` | `listAppointments` by patient | the first planned one whose appointment isn't complete |
| `Popups.GetForFamily` | `listFamilyPopups` | |
| `SheetFiller.FillPatientImages` | `getImagesModule` | the newest document or mount of the category; no picture without the right to the images |

## Sheets that show an image

`SheetRows` asks `listSheets` once for each, and leaves out deleted ones:

| Reader | Asks | Who |
|---|---|---|
| `Sheets.GetForDocument` | by `ImageDocNum`: in an image field, or as the document of a referral letter | an image that is deleted or moved, a laboratory report's documents |
| `Sheets.GetForMount` | by `ImageMountNum` | a mount that is deleted or moved |
| `Sheets.GetForPatientForToday` | by patient; those of the server's today | automations, while the API doesn't look at their conditions yet |

When the API refuses to delete an image, a mount or a statement's document because a sheet shows it, the program says the dates of the sheets, as always. For an X-ray that is kept twice it looks at the other image too
(`listDocumentPairs`). When the dates cannot be read, for example without the right for sheets, the API's own words are shown.

## Rights

The operations ask these rights, any one of which is enough. A user without them is refused, where the database gave every user every row:

| Operation | Rights |
|---|---|
| `getPatient`, `listPatients` | Family, Appointments, Chart, Account or Treatment Plan module |
| `getPatientFamily` | Family module |
| `getInsSub`, `listInsSubs` | Family module or Claims View |
| `getInsPlan`, `listInsPlans`, `getPatPlan`, `listPatPlans` | Family module, Claims View or Treatment Plan module |
| `getProcedure`, `listProcedures` | Chart, Treatment Plan, Appointments or Account module |
| `listProcNotes` | Chart module |
| `listClaimProcs` | Claims View, Account or Treatment Plan module |
| `getAppointment` | Appointments or Chart module |
| `listAppointments` | Appointments module |
| `listRefAttachs` | Family or Chart module |
| `listSheets` | Family or Chart module |
| `listBenefits` | Family module, Treatment Plan module or Claims View |
| `listSubstitutionLinks` | Family or Treatment Plan module |
| `listClaims`, `listEtrans` | Claims View |
| `listPayments`, `listPaySplits`, `getPayPlan`, `listPayPlans`, `listAdjustments` | Account module |
| `getPatientNote` | Family, Chart, Appointments or Account module |
| `listGuardians` | Family module |
| `getPatientMergedInto` | Family, Appointments, Chart, Account or Treatment Plan module |
| `listPayorTypes` | Family or Chart module |
| `listPatRestrictions` | Family or Appointments module |
| `getPatField` | Family, Appointments or Chart module |
| `listInsPendings` | Family module |
| `listAllergies`, `listDiseases`, `listMedicationPats` | Chart or Family module |
| `listToothInitials`, `listOrthoCharts`, `listOrthoChartRows`, `listOrthoHardwares`, `getChartModule` | Chart module |
| `listOrthoCases`, `listOrthoProcLinks` | Account or Chart module |
| `listCdcrecs` | none |
| `listPatFields` | Family, Appointments or Chart module |

## Tests

| What | Where |
|---|---|
| Each reader both ways, every column, for every user of the trial: patients of each status, large families, without a birth date, deleted, nobody, 2,500 at once; the insurance tables' first and last rows, and more than one question takes | `tests/ApiTrialTests/Reads/PlainReads.cs` |
| The questions counted; what is hidden, typed, stored as a mask; the class by reflection, in XML and as a copy; deleted and missing patients; `KeepDirect` and `KeepWhole` | `tests/OpenPmsApiTests/PatientRowsTests.cs` |
| The questions counted; a family's own subscriptions and those that cover it; what is in the caller's list is not asked for | `tests/OpenPmsApiTests/InsuranceRowsTests.cs` |
| Windows that ask for rows while a test of theirs runs on a scratch database: the fake server answers a table that the test gave no rows from that database | `tests/OpenPmsApiTests/FakeDatabaseRows.cs`; the trial's stand-in answers with it, too |
| Payments, their splits, payment plans and adjustments: the order of each list, the questions counted, 0 never asked for | `tests/OpenPmsApiTests/LedgerRowsTests.cs` |
| Benefits of a subscription whose plan is gone, from the database | `tests/InsuranceTests/YearlyMaximumDbTests.cs` |
| Which automations are met: each condition, also what fails without a word | `tests/ODOPTSTests/AutomationCasesTests.cs`, `AutomationCases.json` |
| When that is asked, what is sent; the status and its refusals | `tests/OpenPmsApiTests/AutomationsAskedTests.cs` |
| The readers beside it: their rows, and the questions counted | `tests/OpenPmsApiTests/AutomationReadsTests.cs` |
| The words and pictures of a sheet; the pairs of X-rays | `LastQuestionsTests` in `tests/OpenPmsApiTests` |
| The dates of the sheets after a refusal; a patient's sheets of today | `DocumentsRouteTests.TheDatesOfTheSheets_...`, `SheetRowsTests` in `tests/OpenPmsApiTests` |
| The newest note, many notes in one question, deleted procedures, the order of each list | `tests/OpenPmsApiTests/ProcedureRowsTests.cs` |
| An enrollment file's members: one question for a file, in parts for a long one, once more at Import, an answer without matches is refused | `tests/OpenPmsApiTests/MemberMatchesTests.cs` |
| Who has the same name, for Add Family's question whether a patient may be there already (`searchPatients`): both ways, the questions counted. Without the right to see birth dates it asks for every patient of that name | `ClinicalReadsTests.WhoHasTheSameName_IsTheSame_BothWays` in `tests/OpenPmsApiTests` |
| Add Family from its opening to the end of its Save, two people with insurance: no question to the database | `FamilyModuleTests.AddFamily_IsSavedWithItsInsurance_AndAsksTheDatabaseNothing` in `tests/OpenPmsApiTests` |
| Ortho cases and their procedures: the questions counted, several procedures of several patients | `tests/OpenPmsApiTests/OrthoRowsTests.cs` |
| `PatientData`: the questions counted, what stands on procedures in one, the history of the benefits, appointments that would be empty | `tests/OpenPmsApiTests/PatientDataTests.cs` |
| Guardians, a super family, who was merged into whom, what stops a delete, a taken e-mail address | `tests/OpenPmsApiTests/FamilyRowsTests.cs`; the Family module's buttons `tests/OpenPmsApiTests/FamilyModuleTests.cs` |
