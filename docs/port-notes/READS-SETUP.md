# READS-SETUP: the setup windows and lists, read through the API

Which windows under Setup, Lists and the maintenance menus read more than the lists in memory, and what one answer can serve, for the packages RD-7 and RD-1 of [reading through the OpenPMS API](../specs/api-reads.md).
Nothing is switched on by this note, and no code came with it.

**Compared:** the program (about 230 windows that these menus reach directly or by one more step, by the inventory [api-reads.tsv](../specs/api-reads.tsv), and the data methods read one by one) with the
[API's specification](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) of 2026-12-27. By reading only: nothing was run, and the service's code was not read.

**Verdicts:** *BUG* the program is wrong today; *CLOSE (API)* the service adds something; *CLOSE (program)* the program does.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `c786065`, 2026-12-27); where the two differ, this section holds.

| | In the specification | What the program takes from it, or does |
|---|---|---|
| Maintenance | `getMaintBoard`: the items with their last completion, the latest day done and covered, the equipment they name, the days for the due dates | works out due dates, status and order as today |
| Edit Maintenance Item | `getMaintItemWhole`: the item with its `ETag`, steps, fields, and when it was done as on the board. `Records` is always empty | the equipment to choose from is every piece that is not sold: `listEquipments`, kept while the board is open, because a new item has no answer of its own. The history is `listMaintRecords` by days, in pages |
| Edit Procedure Code | `getProcedureCodeWhole`: the code, the notes, the fees in effect today, those of the user's clinics and of providers too | one call for the window and its More |
| Edit Referral | `getReferralWhole`: the referral, its clinics, its commlog entries; the patients by `listRecordUses` | shows "to" and "from" as today, and leaves out the third way of use, `Custom` |
| How many patients (4) | `countPatientsBy`, `By=PriProv,SecProv,Clinic`, a line for each `PatStatus`; needs one of the rights that open Providers or Clinics. A discount plan has `PatCount` in `listDiscountPlans` | adds up the statuses that its window means |
| Who uses it (5) | `listRecordUses`, `GET /patients/RecordUses`, for the kinds of section 5 but the discount plan, which has `listDiscountPlanPatients`. Each patient once with `Times`; every status, for a fee schedule all but deleted ones | a plan without a subscriber is in no count, so a delete can be refused where every count is 0: the program shows the refusal |
| Medications, "InUse" | `listMedicationsInUse`: the numbers alone | sets the mark in the list it has |
| Code groups, code systems | `getCodeGroupsReset`; `countCodeSystemCodes`, without the headings of ICD-10 | asks when the window opens and after an import |
| The server's facts (9) | `getServerInfo` for every signed-in user; `DatabaseBytes` is 0 without `Setup`, and counts the tables that the service uses | About, Computers, Database Maintenance; the line with the name of the database's service goes |
| Before a delete (6) | `deleteEmployer` refuses with 409 `in_use` and names the first 100 | |

**Still missing:** the wiki's lists (one list with its rows and column widths in one answer). Edit Maintenance Item and the rest of these windows need nothing more.

## 1. In short

- **About half of these windows read only lists in memory.** They need nothing.
- **About 30 methods read a table that is in memory anyway** (section 2). They need no operation: the program takes them from its list. With that, two planned operations are not needed: `listUsersOfClinic` and `listHL7Defs`.
- **An edit window with rows of its own opens with its `get…Whole`**, 35 of which exist. Where there is none, section 3 says what is missing.
- **What is left is two questions:** *how many patients has each* (section 4, one operation) and *who uses this one* (section 5, one operation in place of four).
- **No setup window reads before it deletes.** The delete refuses with 409 `in_use`, with `count` and `references`; the program shows that (section 6).

Speed matters little here, except for the counts of section 4 and the tools of section 7. The goal is one call at opening and none after a save, whose answer brings the row.

## 2. From memory, no call (CLOSE, program)

These methods ask the database although the program holds the list (`getReferenceData`):

| Window | Methods | Lists |
|---|---|---|
| Providers, Edit Provider, students | `Providers.GetAll`, `GetDuplicateAbbrs`, `GetNextAvailableProvNum`, `IsAttachedToUser`, `GetAttachedUsers`, `GetMultProviders`; `Userods.IsUserNameUnique` | providers, users |
| Clinics, Edit Clinic | `Clinics.GetClinicsNoCache`, `Userods.GetUsersOnlyThisClinic` | clinics, users, `userclinic` (its route is planned) |
| Security, Edit User | `Userods.GetUsersByBadgeId`, `IsUserNameUnique`, `HasUsersForCEMTNoCache` | users |
| HL7 definitions, messages, segments | the four `GetFromDb`/`GetShallowFromDb` families: one trip for each message and segment today | the four HL7 lists, or `getHL7DefWhole` |
| Medications | `GetBrands`, `GetVisibleBrands` | medications |
| Claim Forms, Clearinghouses, Alert Categories, Automation, Procedure Buttons | `GetProviderAbbrsUsing`, `GetAllNonHq`, `GetForCategory`, `GetListByAutomationNum`, `GetCodeVisitsForButton` | theirs |
| Translation, e-mail addresses, filing codes, pay periods, time card rules | `Lans.*`, `LanguageForeigns.*`, `EmailAddresses.*`, `InsFilingCodes.GetAll`, `PayPeriods.GetMostRecent`, `Employees.GetForTimeCard` | theirs |

Two conditions:

1. **They read afresh on purpose**, because another computer may have changed the list. Events answer that. Whatever must be unique (a user's name, a badge, an abbreviation) is checked again by the save, which refuses; the program's own check only saves staff a round.
2. **The next provider's number is not guessed.** The window shows the highest number plus one before the save, and two people who add a provider at once see the same. The answer of `saveProvider` has the number: the window leaves the box empty until then.

`Providers.GetAttachedUsers` and `GetUsersOnlyThisClinic` read whole rows of users. Only number and name are used, and the list in memory has no more.

## 3. One call at opening

**There already, the program only has to use it once:** small lists read whole (`listCounties`, `listLaboratories`, `listAllergyDefs`, `listDiscountPlans`, `listFeeSchedGroups`, `listGradingScales`, `listQuestionDefs`, `listReminderRules`, `listHieClinics`, `listPayPlanTemplates`, `listInsBlueBookRules`,
`listSshHostKeys`, `listOIDInternals`, `listSuppliers`, `listSupplyProcCodes`), and every `get…Whole`.

**To be added (CLOSE, API),** each because the window otherwise needs 3 to 5 calls:

| Window | One answer | Has |
|---|---|---|
| Maintenance, Edit Maintenance Item | `getMaintBoard`, `getMaintItemWhole` | the items with their last completion, the equipment they belong to, the practice's working days for the due dates; one item with steps, fields and completions |
| Edit Procedure Code, its More | `getProcedureCodeWhole` | the code, its fees **in effect today** (`EffectiveOn`) with those of clinics and providers, its notes |
| Edit Referral | `getReferralWhole` | the referral, its clinics, its commlog entries, and the patients (section 5) |
| Wiki lists | `listWikiLists` (planned) and one list with its rows and column widths in **one** answer | today two trips after every change, three at opening |
| EHR code systems | `countCodeSystemCodes`, how many codes of each are in the database | today 11 counts, some over hundreds of thousands of rows; a count of a whole table without a condition cannot be fast, so the program asks when the window is opened and after an import, nowhere else |
| Edit Patient Field, Edit Recall Type | nothing: their `Whole` or the lists; the uses by section 5 | |

Edit Procedure Code's fees and `listFees` must follow the same rule as the program's `GetRowsInEffect`: of several rows for one schedule, clinic and provider only the newest one that is in effect on the day.

## 4. How many patients has each: `countPatientsBy` (CLOSE, API)

One operation for four windows, planned already for clinics and counties. `GET /patients/Counts?By=PriProv|SecProv|Clinic` (the patients of a discount plan are `PatCount` of `listDiscountPlans`), and the answer has a line for each number **and each `PatStatus`**: `{Num, PatStatus, Count}`.

Why by status: the same words mean three things today, and the program adds up what its window means:

| Window | Counts |
|---|---|
| Providers, "Pri" and "Sec" patients | all but Deleted and Deceased (Archived and Non-patient **do** count) |
| Clinics, "Pat Count", and the check before hiding a clinic | all but Deleted, Archived, Deceased and Non-patient |
| Clinics, before moving patients | every status, also Deleted, because the move takes them all |
| Discount Plans | all but Deleted and Deceased |

- With it `listProvidersShown` has nothing left to answer: names and users are in memory. The school's filters (class, name, instructor) work on the list in memory too. `By` may name two values, so that Providers is one call.
- Asked only when the counts are shown: Providers has the box for it, the school's view shows them always, Clinics not when it is opened to choose one.
- **Who may:** whoever may open the window. They are numbers, never patients.
- Carriers and Insurance Plans count **plans and subscribers**, not patients: that stays with `listCarriersShown` and `listInsPlansShown`. "Unused plans" is a number of its own in the second.
- `countProviderUses` (merging two providers) stays: only patients of status Patient, and a claim that names the provider twice counts once.

## 5. Who uses this one: `listRecordUses` (CLOSE, API)

`listInsPlansUsing`, `listDiscountPlanPatients`, `listReferralPatients` and the names of `listMedicationsShown` are nearly one question: `GET /patients/RecordUses?Kind=…&Num=…` has for each way of use a `Count` and the first 200 names, with `Offset` for the rest; the patients of a discount plan keep `listDiscountPlanPatients`. A window shows a number and a box to look
through, and one common medication can have thousands of patients.

| `Kind` | Ways of use | Today |
|---|---|---|
| `Medication` | patients who have it; patients with the allergy that is linked to it | Edit Medication, two trips |
| `Carrier` | subscribers of its plans | Edit Carrier |
| `Employer` | patients; subscribers with their carrier | Employers, before deleting |
| `Referral` | patients referred to; patients referred from, each with how many times | Edit Referral |
| `RecallType` | recalls, a number only | Edit Recall Type |
| `FeeSched` | insurance plans by the place they name it in (7.1), a number; patients who are not Deleted | hiding a fee schedule |
| `OrthoChartField` (by `Name`) | rows, a number only | removing a field from the ortho chart's tabs |

- **Order:** last name, first name, `PatNum`. Today only the carrier's box is sorted; the others come as the database gives them.
- **Each patient once**, with a count where one has several (7.3).
- **Rights:** those of the window that asks, by `Kind`. The names are patients' names: never logged, and `Name` is in the query only for a field of the ortho chart, which is a setting.
- **Medications, the column "InUse"** needs the numbers of all that are in use: patients, allergy definitions and education resources that name them. That is what remains of `listMedicationsShown`: a list of numbers.
- The number of patients with a pick list item or a patient field needs no question: `savePatFieldDef` refuses with `in_use`.

## 6. Before deleting: no read (CLOSE, program)

The program asks first and then deletes; between the two another computer can add a use. The service's delete checks in the same transaction. So these calls go when the area is routed: `AllergyDefs.DefIsInUse`, `DiseaseDefs.IsDiseaseDefInUse`, `AppointmentTypes.CheckInUse`, `Defs.IsDefinitionInUse`,
`GradingScales.IsInUseByEvaluation`, `ReqStudents.InUseBy`, `Counties.UsedBy`, `Employers.Dependent…`, `CodeGroups.GetCountPlansUsing`, `EFormDefs.GetInUseText` (it has no row in the service's list; `deleteEFormDef` refuses), `Operatories.HasFutureApts` and `MergeApptCheck` (`updateOperatory` and `mergeOperatories` refuse).
`MergeApptCheck` reads every appointment of the operatories of all time.

`deleteEmployer` says so too: 409 `in_use` while a patient or a plan names the employer, with the first 100 names.

## 7. Faults found while reading

1. **BUG: hiding a fee schedule does not see every plan.** The question "This fee schedule is tied to N insurance plans" counts the plans that have it as `FeeSched` or `CopayFeeSched` (`InsPlans.GetForFeeSchedNum`), not those that have it as `AllowedFeeSched` (out of network) or `ManualFeeSchedNum` (manual blue book).
   An out-of-network schedule in use is hidden without a word. All four places count, each plan once. The service's `listInsPlans` filter `FeeSched` needs the same four.
2. **BUG: Combine Referrals says "patients" and counts attachments** (`Referrals.CountReferralAttach`): a patient referred twice counts as two. Each patient once.
3. **BUG: Edit Medication lists a patient once for each entry** of the medication, so somebody who had it three times is there three times, while Combine Medications counts each patient once. Each patient once here too; the same for the patients with the linked allergy.

## 8. Tools that go through many patients

| Tool | Today | Through the API |
|---|---|---|
| Providers, Move primary or secondary patients | reads the number of every patient of the provider to say how many | the count of section 4, then `movePatientsToProvider` |
| Providers, Reassign | reads every patient, then all their completed procedures: the program warns that other computers may stop meanwhile | `reassignPrimaryProviders` without `Run` answers who would change; with `Run` it does it |
| Clinics, Move | counts of all statuses | section 4, then `movePatientsToClinic` |
| Edit Operatory, Update Provs on Future Appts | the operatory's appointments from now on | `listAppointments` with `Op` and `DateStart` |
| Edit Provider, a term date in the past | the provider's claims for services after that date that are not received, with the patients' names | stands in the service's list as `listCanadianOutstanding`, but this check is for **every** country; by provider and date, `ClaimView` not asked, as today |

## 9. The server's own facts, and what ends

- **Computers** shows the database server's name, version and comment; Database Maintenance its size and the running computers. About shows name, version, comment and database to every user. One `getServerInfo` serves them; the service's own version is in `getCapabilities`. Its four texts are for everybody, as today; the size is for whoever may open Database Maintenance. The name of the service of the database ("socket") can go: nobody can act on it from here.
- **Who has the program open** (Shutdown) and the **update history** (three windows): `listActiveInstances` and `listUpdateHistories`, as planned. The history also decides whether a signature or a report is of an older version, so it belongs to `getReferenceData`: few rows, seldom changed.
- **Replication, report server, making a backup before Fee Schedules' clean-up, the maintenance checks and the update itself** follow section 9 of the design. No setup read is needed for them.

## 10. What the service's list changes

| Entry | Change |
|---|---|
| `listUsersOfClinic`, `listHL7Defs` (its definitions; the messages have `listHL7Msgs`) | not needed |
| `listProvidersShown` | becomes `countPatientsBy` |
| `listInsPlansUsing` (without the plan's logs), `listReferralPatients`, `countRecalls` (without the undo's) | one `listRecordUses` |
| `listMedicationsShown` | the numbers in use; the names go to `listRecordUses` |
| `listCanadianOutstanding` | also the term date check, without the country |
| new | `getMaintBoard`, `getMaintItemWhole`, `getProcedureCodeWhole`, `getReferralWhole`, `getServerInfo`, `countCodeSystemCodes` |
| `EFormDefs.GetInUseText` | add to "the delete refuses" |
