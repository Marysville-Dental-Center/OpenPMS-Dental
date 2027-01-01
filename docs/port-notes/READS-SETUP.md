# READS-SETUP: the setup windows and lists, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Which windows under Setup, Lists and the maintenance menus read more than the lists in memory, and what one answer can serve, for the packages RD-7 and RD-1 of [reading through the OpenPMS API](../specs/api-reads.md).
Nothing is switched on by this note.

**Compared:** the program (about 230 windows that these menus reach directly or by one more step, by the inventory [api-reads.tsv](../specs/api-reads.tsv), and the data methods read one by one) with the
[API's specification](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) of 2026-12-27. By reading only: nothing was run, and the service's code was not read.

**Verdicts:** *BUG* the program is wrong today; *CLOSE (API)* the service adds something; *CLOSE (program)* the program does.

## Building it: the plan

Switched off (`ApiRouting.AreasReadInThisBuild` stays empty). The menus reach 273 windows directly or by one more step; 150 read nothing of their own but lists in memory. The rest, in this order:

| Step | Windows | How |
|---|---|---|
| 1. From the lists in memory | 14 whole windows (alert categories, automation, claim forms, e-mail address, ICD-9, insurance verification, pay periods, procedure button, student, time card rule, both translation windows, CareCredit), and a part of 9 others | `CacheAbs.GetRowsNow`: the list's rows when the lists come through the API, else the table read now, as today. The methods keep only their filter and order, and their own SQL goes |
| 2. One call at opening | about 45, in groups of 4 to 6 | a small list of its own: `ApiRows.List` behind the area's switch; a window with parts: its `get…Whole` |
| 3. Counts, uses, before deleting | about 25 | one class for `countPatientsBy`, one for `listRecordUses`; a delete that the service refuses asks nothing before |
| 4. Tools that go through many patients | about 10 | section 8 |

**Common parts taken:** `ApiLists`, `ApiRows` with its filters, `SetupListCalls`, `ScreenLoader`, the tests' `AreaKit`, `ListsStandIn` and `FakeSetupListsApi`. **New ones:** `CacheAbs.GetRowsNow`, and `DatabaseText`, which compares texts as the database's columns do (capitals, accents and blanks at the end do not count).

**Asked for, and how each was answered** (the specification has all of them since 2026-12-28; the generated client follows, and until then these windows are built against a stand-in):

| | What | Answer | What the program does |
|---|---|---|---|
| 1 | Who has the program open (Shutdown) | `listAuthSessions` with `Kind=Staff` | nothing to build: the window reads it already. A program that stopped without signing out stays in the list until its session ends, so the last use is shown, as today |
| 2 | The update history | `UpdateHistories`, a list of `getReferenceData` | the update writes the row itself, so the list is asked for again after it |
| 3 | A provider's claims that are not received, for services after the term date (Edit Provider) | `listProviderOpenClaims`, which takes the date that is stored | asks after the save, as today. A user who is limited to clinics gets the claims of those clinics and those without one, and the number of the others (`CountElsewhere`, 0 for everybody else), which the window says in words, also when its list is empty |
| 4 | A student's requirements with the patient's name and the appointment (Student Requirements) | `listStudentRequirements` | one call |
| 5 | How many patients a referral source has in all, each once (Combine Referrals) | `listRecordUses`, `Kind=Referral`, the way of use `Patients` | the number alone |
| 6 | RxNorm by every word of a text or by the exact text, and only rows without a `MmslCode` | `listRxNorms` with `SearchBy` (`Text`, `Words`, `Exact`), `HasMmslCode` and `HasDigits` | the search as today |
| 7 | In the specification but not in the client: the lists of `RxDef`, `InsBlueBookRule`, `SshHostKey`, `SupplyProcCode`, `ReferralClinicLink`, `ProviderClinic`, `DefLink`, `HL7Msg`, `CodeSystem`, `Snomed`, `Loinc`, `RxNorm`, `Icd10`, `Cpt`, `Hcpcs` | they are in the client, read only, since 2026-12-28 | `ApiRows` with the area's switch; the six code lists have one way (`CodeSystemReads`) |

**Where it stands.** Built, switched off: step 1; the small lists of step 2; the opening reads of Edit Provider, Edit Clinic, Edit Referral, Edit Procedure Code, Student Requirements, the requirements of a course, Carriers, Insurance Plans, Insurance Plan Overrides, Code System Importer; the counts, the uses and the deletes of step 3; of step 4 the change of the primary provider (Providers), the fees of the Fee Tools and of Procedure Codes, and the clock events of the pay periods; the maintenance board; Database Maintenance with its checks, its tools and the window for one patient (`MaintenanceChecks`); and the windows of row 7: Prescriptions, Blue Book rules, SSH host keys, the materials of a procedure, the clinics of a referral source, a provider's numbers by clinic, the definitions linked to clinics, HL7 messages, the Code System Importer's versions, and the searches of SNOMED CT, LOINC, RxNorm, ICD-10, CPT and HCPCS; the update history; whether a provider's CareCredit number can be used; the repeating charges that Edit many repeating charges changes; the appointments that stop Combine Operatories, and those that Update Provs left out; the two patients of Merge Patients; the task lists of Predeterminations. Each question is asked of the database and through the stand-in for the service, and the answers compared (`ListReadsTests`, `SetupReadsTests`).

**Left out for now:**

| Window | Waits for |
|---|---|
| Clearinghouses, the parts that send claims | their own piece ([legacy-claims-sending.md](../specs/legacy-claims-sending.md)): a program that sends needs the password. The list and Edit Clearinghouse are built |
| Edit Maintenance Item, a completion | open with one answer (`getMaintItemWhole`): the item as it is stored now, its steps, its fields, and what the due date comes out of. The day and the work days come from the board that opened the window. An item that somebody deleted meanwhile is said, and the board is read again |
| The history of maintenance | nothing: its completions and their results are two lists, one after the other |

**What staff would see differently once it is on** (nothing before):

| Window | Difference | Why |
|---|---|---|
| ICD-9 codes; Counties; the names in Providers; the six code lists | `%` and `_` in a search are the characters themselves | the list in memory, or the service, is searched, not the table |
| SNOMED CT, a search with more than 10,000 results | another 10,000 of them | the first ones in the order of the service's list, then sorted by code; today the first ones by code |
| Payment plan templates, payment terminals | need the right to the Account module | the service checks it |
| Edit Referral | the names in "to" and "from" are in the order of the name | the service's order |
| Discount Plans, the patients of one | each patient once, and at most 10,000 | one answer |
| Edit Operatory, Hidden, for a user who is limited to clinics | the message says how many future appointments there are, and how many of them are in clinics that the user cannot open | the service counts them in every clinic (`listRecordUses`, `Kind=Operatory`), without names |
| Edit Discount Plan, Merge Providers, Edit Provider, Edit Procedure Code and More, when somebody else has deleted the record meanwhile | "This discount plan was deleted on another computer." (or provider, procedure code), and the window does not open | today the window shows an empty list or 0; the trial read does not ask for a number that is not there |
| Time Card Setup, a clock event of a clinic -1 | no clinic; the window shows none of it | there is no clinic -1 |
| About, Computers | no line with the name of the database's service | the program no longer knows the server |
| Code groups, problems, appointment types, the items of a pick list | "in use" is said at Save or Delete, not before | the service decides, once |
| Definitions, a definition that records use | the question about it comes at Hide, or at Save of a definition that is now hidden; what a preference uses is said before, as today | the service looks for the records, once (`definition_in_use`, `billing_type_in_use`) |
| Edit Account, another description for the account of the retained earnings | the question about the Splits column also comes when only a year's end stands in its journal | the first row of the journal is asked for (`getAccountRegister`) |
| Windows Accounts, a user whom somebody else has changed meanwhile | said in the words of every other window, and only when the same part was changed | the save compares (`saveUserod`) |
| Procedure Code Tools, Appt Procs Quick Add | the entries that are there become the default ones, one after the other, and what is left over is hidden, not deleted | the service deletes no definition of this category |
| About, Diagnostics | no lines about the storage engine and the replication; the server's time is the practice's; the marks of the schema come from the settings in memory | the program no longer knows the server |
| Security, the users, and Windows Accounts | the users are asked for (`listUserods`) when the window opens and after a change: the list in memory says neither whether a password is strong nor whose Windows account it is. Without an answer the column "Strong Pwd" is left out | the list in memory is for everybody who signs in |
| Display Fields, Ortho Chart | of names that differ only in capitals one is listed | the service's list of the names (`listRecordUses`, `Kind=OrthoChartField`), as the database groups them |
| Graphic Reports, Reset AR Graph Data | the months come from the server again, and the server keeps them again in the nights that follow | `resetAccountsReceivableMonths` |
| Edit User, the badge | the number is not shown: "(set)" stands in the box of a user who has one, a blank box keeps it, and Security Badges takes it away. The user is asked for when the window opens (`getUserodWhole`) | the service tells nobody the number of a badge |
| Edit Grading Scale | a scale in use opens for changes, and its Save is refused | the same |
| Combine Operatories | the service asks and refuses; the window's other changes are saved before the question | the same |
| Providers of a school | the numbers of patients are counted only when their box is ticked | no count that nobody sees |
| Edit Procedure Code, More | no fees of clinics that the user may not use | the service's rule |
| Edit Provider | the numbers of clinics that the user may not use are not shown, and of a provider's open claims only those of the user's clinics and those without one, with the number of the others | the same |
| Combine Operatories, the appointments in the way | the question whether to see them comes after the save of the window's other changes; at most the first 200 are listed, and the title says how many there are | the service finds them while it combines |
| CareCredit | no provider's number is read: the window knows only whether there is one, and whether it is closed or not valid | the service finds the number itself when it opens the page |
| Clinical decision support permissions, OID registry | nothing to see. Looking stores no rows: a user or a kind of OID without a row is shown empty, as today, and the first save makes the row | today the first look stores them |
| Edit Clearinghouse, ISA02, ISA04 and the location ID (API key) | what is stored is not always shown: "(set)" stands in the box then, blank keeps it, and the Delete key in the empty box takes it away. When another connection is chosen, the save can ask for them again, and for the passwords, by their names; for a clinic that the user can't open, somebody who works in all clinics has to do it | the service tells only that they are there (`HasISA02`, `HasISA04`, `HasLocationID`) |
| Edit Clearinghouse | a password that is stored is not shown, not even as dots: the box is empty, beside it stands "Saved. Blank keeps it.", for a clinic without its own "The practice's is used.", and a Clear button takes it away | the service never tells a password |
| Merge Patients | also needs the right to the Family module, which answers the insurance, the family and the patient fields when Merge is clicked. Who was chosen comes from `getPatientsToMerge`, with the whole birth date, as today; for a user without the right to see birth dates the service writes a line in the security log. A deleted patient, and one of a clinic that the user may not use, can't be chosen. The number of files that stayed behind is `FilesNotMoved` of `mergePatients`; when it is not told, the window says that it is not known whether all files were copied, and the database is not asked. The Audit Trail has a line for each of the two patients (Family Module), which the program did not write | the service checks both, and counts the files itself; it writes a line whenever a patient's insurance and family are read |
| Database Maintenance, the checks | run on the server, one after the other, and say what the service found, in the program's words. A check over every table (`DatesNoZeros`, `TablesWithClinicNumNegative`, `SpecialCharactersInNotes`) says the sum and then what each area found; the break down of the dates is one list of columns, as before. After a break down come the names of the records it names by number. The question about "check table", the one about more than 50 workstations and the one about replication are not asked. A check that the service refuses says why, and the next one runs. Four say that the OpenPMS API doesn't have them: `MySQLServerOptionsValidate`, `PreferenceDateDepositsStarted`, and for Canada `ClaimProcsWithPartialDuplicates` and `ProcedurelogNotComplAttachedToComplLabCanada` | the service writes, and looks after its database itself |
| Database Maintenance, `TreatPlanOrphanedProcTps` | does not count rows whose plan has the number 0 | the program gave them a new empty plan with every Fix, and they stayed as they were ([api-treatment-plans.md](../specs/api-treatment-plans.md), number 26) |
| Database Maintenance, break downs | name at most 2,000 rows of a check. `ProcedurelogFixInvalidToothranges` names only the procedures that a person has to look at, not those that Fix can put right; `PaySplitAttachedToItself` says what Check says | the service's break downs |
| Database Maintenance, what was run | a new tab, Runs, lists what was run in the last 30 days, by whom, and how it ended. A run that failed says why in words; the service's code is in the program's log. The program writes no text file into the image folder any more; Save, beside Print, writes the results into a file that the user names | the service keeps the runs, not their text |
| Database Maintenance, the tools | Optimize, InnoDB, Redundant Indexes and Wiki Search are not listed. Active TP's, Base64 Documents, Etrans and Recalc Estimates first ask the service how much there is and say so in their question; Remove Nulls names the columns that the server may not write. | what is done to the tables themselves is done on the server; the wiki [left the program](../specs/wiki-removal.md) |
| Database Maintenance for a patient | needs the right to Setup | every operation of the service's checks asks for it |
| Setup, Advanced Setup, Replication | is not offered | the servers of the database are set up at the host |
| Preferences: Server Connections, and Enterprise, Reports (only the line to the reporting server) | are not offered | the same |
| Report Setup, Report Server | the tab is not there | the same |

**The wiki isn't moved to the API** (owner: a site of its own takes its place), so nothing is built for its windows, its lists among them; what sections 1 to 10 say of them no longer counts. Since 2026-12-30
nothing opens them ([wiki-removal.md](../specs/wiki-removal.md)).

**Setup windows that need the practice's own rows (`ClinicNum` 0) in the list of program properties:** PaySimple, CareCredit, PayConnect, Transworld, EdgeExpress and Podium Setup, and the PDMP rows of Edit Program Link copy the practice's value into a clinic's new row. The service leaves out one such row alone,
XDR's "Location ID", for a user who is limited to clinics, and XDR Setup copes without it. If it ever leaves out another, that window has to be changed first: it would save empty values.

**Not in this piece:** the credentials of program links, users and sign-in, the update, the insurance plan's own window, Select Insurance Plan (`FormInsPlanSelectFam`: one read of its own is coming), eRx Setup, alerts and tasks.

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
| What a clinic has of its own for a clearinghouse (`GetForClinic`) | `listClearinghouses` by clearinghouse and clinic, for every signed-in user | lays it over the practice's row. The sign-in, the sender's tax number and what else only a send needs are "not known" in the result (`Clearinghouse.IsKnown`), and come with the operation of the send. So the reports' folder can be looked at, and what is in it imported, without a sign-in |
| Preferences that were read around the memory (`PrefC.GetStringNoCache`, `Prefs.GetBoolNoCache`) | nothing: the lists in memory, which the events keep as new; also what only a job writes, such as when the reports were fetched last | |
| Before a delete (6) | `deleteEmployer` refuses with 409 `in_use` and names the first 100 | |

Edit Maintenance Item needs nothing more.

## The lines of the Audit Trail

What is saved through the API has its line from the save, and what is printed from `logPrinting` ([PRINT-LOG](PRINT-LOG.md)). What is left, a window or a module that was opened, data that leave the program, a tool, a setting of this
computer, goes to `logAuditLines` once the Audit Trail is read through the API, as what is printed does (`AuditTrailLines`). The API writes the sentence; no text is sent.

- **Windows and modules by one table:** `SecurityLogs.MakeLogEntry` looks up the permission and the text, so the places that open a window stay as they are. A module is told when it shows another patient, not at a refresh. A line that the
  table does not know is written as before, and the watch over the database names it.
- **Everything else says its kind** (`AuditTrailLines.Enter`), beside what was done: in the background, and again while the API can't store it.
- **Before data leave** (a copied or exported image, exported auto notes and medications, a CCD) the line must be there: `EnterBefore`, and without it nothing is copied or written. When the copy then fails, the line stays.
- **A line that the save has, or the answer,** is the program's only while the program writes these lines itself (`AuditTrailLines.EnterOwn`): the close of an insurance payment that was changed, a claim's attachment taken away, a
  failed delivery set to Waiting to Send, a payment plan signed, a program link's secret, the opening of an ERA. A payment that is canceled has none. A printed prescription has it from `printRxPats`, a capture session
  that did not start from `logCaptureEvent`.
- **What a save has to be told** goes with the save, and its line is the API's: that required fields of an insurance payment were left empty, that an eForm asked for a pending insurance, that the provider ticked the procedures of a
  predetermination, that a missing tooth was dictated. The program writes the line itself only when it saves directly, or when the server's version doesn't take the member (`AuditTrailMembers.AreTaken`).
- **No line of what nobody did:** with nothing changed nothing is sent, and there is no line, also in the setup window of a program link (Microsoft 365 always wrote one) ([MA-ROUTE-TP](MA-ROUTE-TP.md) 21, [MA-ROUTE-LEDGER](MA-ROUTE-LEDGER.md) 67, [MA-ROUTE-CHART](MA-ROUTE-CHART.md) 59).
- **An eForm that imports by itself** has one line that sums it up, beside those that the API writes with each thing that it saves. The program tells it last and once (`EFormImported`): the form, how many changes all its saves made
  (new pending insurance too), and how many of each reason were left out or stay in the chart. Numbers only: the names are shown to the user, and no line has them. Before, the program's own line named them.
  Insurance that could not be imported is no reason, as before. With no change and nothing left out there is no line. A line that the API refuses ends nothing and is in the program's log (`FormImportToldDbTests`).
- What staff see: these lines have the source "Told by a workstation" (`LogSources.ToldByClient`, 100), in the Audit Trail's list of sources too. No file name and no folder is in a line, a change of the camera's settings says what was
  changed and not to what, and a program link that failed has a reason out of a short list, not the error's own words.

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
| Edit Referral (built with [Edit Patient](READS-EDITPAT.md): `ReferralReads`) | `getReferralWhole` | the referral, its clinics, its commlog entries, and the patients (section 5) |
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
- **The names of a list's rows are asked for once, not for each row** (both ways; tests `SetupNamesAtOnceTests`): `AllergyDefs.GetMultAllergyDefs`, `Laboratories.GetMany`, `GradingScales.GetMany` and `GradingScaleItems.GetForScales` before the loop,
  and the user's decision support permissions (`CDSPermissions.GetForUser`) once for each filling. So in the medical window, the reconcile windows, the reminders, the prescription templates and their alerts, the forms that are filled in and imported, the lab cases to
  choose from, an evaluation, the rules of decision support and the summary of care. Still one by one: the allergies in the Chart's patient information (`ControlChart`, `ChartModules`), which move with the Chart.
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
- **Replication** is not in the Setup menu, and its window does not open, when the program reads through the API: reporting, read-only, archive and replication servers are set up at the host. The same goes for Server Connections in Preferences and Report Server in Report Setup: neither is shown, and Save changes nothing of them. Without the API nothing changes.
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

## 11. Backup, and what was left of these windows

[READS-RD9](READS-RD9.md), section 5, and section 9 of the [design](../specs/api-reads.md). Built, switched off (`ServerBackups`, `BackupBefore`, `FormBackup.Reading.cs`). The server's host makes the backups; the program copies no database any more.

| Place | Once it is on |
|---|---|
| Manage, Backup | the page Backup says in a sentence how the backups stand and lists what is known of them (`getBackupStatus`). **Back Up Now** is there only where the server can start one (`CanStart`; no server can yet), and waits for its end (`startBackup`). The folders and the restore are gone: a backup is restored on the server |
| Manage, Backup, Remove Old Data | the Audit Trail, e-mails and the history of tasks; not the wiki's, which stays as it is, and no optimize and no copy to another database server. It asks before it begins |
| Before a step that can't be taken back: Remove Old Data, Database Maintenance's tools, Family Balancer when it deletes transfers, Hide Unused in Fee Schedules (`BackupBefore`, one for each window) | where the server can start a backup, a new one; one that ended since the window opened counts as the new one. Where it can't, or the new one failed, the question names the last good backup, once for the window: "The last good backup is of today, 2:15 AM. What was entered since then is not in it ... Go on?" Is that one older than the hours that the server says (`RecentEnoughHours`, 24 unless set otherwise), or did the user not wait for the new one, the user decides, and going on is in the Audit Trail each time (`logStepWithoutBackup`). **Today the program makes a copy itself each time**, or, in Family Balancer, asks the user to make one |
| Computers, the settings of another computer | `listComputerPrefs` by the computer's name; this computer's own are asked for once after the sign-in ([READS-RD9](READS-RD9.md)). Eight columns are left out on purpose, because no code uses them: `SensorType`, `SensorBinned`, `SensorPort` and `SensorExposure` of the removed Suni sensor, `GraphicsDoubleBuffering` and `PreferredPixelFormatNum` of the old chart, `RecentApptView` and `HelpButtonXAdjustment`. They stay in the table; the program holds them as not known and never saves them |
| Edit User, the alert categories, also when a user is copied, and who is told that a signature was cleared (`AlertSubs.GetAllForUser`) | `listAlertSubs`, by the user |
| eRx Setup, the old keys in plain text (`ClinicErxs`) | nothing is asked: the server blanks them at the save of the link, and gives nobody the list, because of these keys |
| The setups of the program links, one setting (`ProgramProperties.GetOneFromDb`) | the list in memory (`getReferenceData`), read once more after `ensureProgramLinks` added rows. A value that the user is not told counts as there |

Without the API nothing changes.

**Not built:** Glidewell's accounts (`FormGlidewellSetup`, `FormGlidewellAcctEdit`): the service has no operation for them ([api-appointments.md](../specs/api-appointments.md) plans `listGlidewellAccounts`, `saveGlidewellAccount`, `deleteGlidewellAccount`). The published
release key in Update Setup goes with the updater ([READS-RD9](READS-RD9.md)).

## 12. Values that the lists come without

A list in memory from the API is without passwords, keys and some numbers ([READS-L1](READS-L1.md#who-reads-a-left-out-column-today)). A window that shows one gets it by a read of its own when it opens, or does without it:

| Window | What | How |
|---|---|---|
| Lists, Employees with Edit Employee; Setup Wizard, Employees | payroll number, wireless phone, own e-mail address | `listEmployees`, once at the opening and after each change (`Employees.GetWhole`), under the progress window. Without an answer the reason is shown, and what the window shows stays |
| Setup Wizard, its list and Providers | tax number | `listProviders` (`Providers.GetWhole`), once for each, under the progress window. Without an answer the list takes their status from the list in memory. One that the user may not see is "(not shown)" and doesn't count as missing |
| Practice; the Swiss payment slip | the practice's bank number | `listPreferences` (`PreferenceReads`). When it doesn't answer, the box is blank, which keeps the number. A changed one is saved with the number that was shown (`ValueOld`), as every setting that is no credential |
| Preferences, Main Window: Miscellaneous; Server Connections; Report Setup; Edit HL7 Definition; Edit Clearinghouse, DentalXChange; eRx Setup with its clinics | sync code, passwords, keys | not told at all: the box is empty and says "(not shown)" (`NotShownBox`). Blank keeps what is stored, the Delete key in the empty box (for the sync code the button Clear) takes it away, and a value leaves the window only when somebody typed it |
| Preferences, Enterprise | whether the update password is set | the line, which nobody could change there, is not shown |

- **"(not shown)", not "(set)":** the API doesn't say whether there is one.
- **The test of DoseSpot** takes the server's keys for those that are not shown, and asks for them when another environment is chosen. The test of NewCrop needs the password typed.
- **The two values of DentalXChange:** `savePreferences` compares each setting with the value that was read. These two were not told, so `ValueOld` is left out for them (null says that there was none). Only what somebody typed is sent. When another value was stored (`StoredValueReplaced`), Edit Clearinghouse
  says after the save that it was replaced.
- **A report server or read-only server that is turned off,** or reached another way, loses its password with the save, as before.
- A record that is only being added has the number 0, and is not asked for (the links of a new recall type).

## 13. Program links, and the last readers

| Place | Before | Now |
|---|---|---|
| Setup, Program Links | one `ensureProgramLinks` for each link and more for its settings, each with the lists read again: 64 requests, 3.2 seconds | one `ensureProgramLinks` for every link (`ProgramLinkSetupRegistry.EnsureAllPrograms`), and the lists once |
| Edit Email Address; the setups of Clerri, Gmail, Global Payments, Glidewell, Microsoft 365, PostcardMania and USPS | the same for their own link, 6 requests | one for the link with its settings (`ProgramLinkSave.IsLinkEnsuredWhole`) |
| Hide for Clinics on a link that is only being added | an error: it has no number yet | the choice is kept and saved right after the link |
| A link without a description | "The request is not valid", "required" | the window asks for one. Any refusal that has one word for a field names the field |
| Sheets, Defaults: Save | read the lists again for each box, 9 times | one `savePreferences` for the practice's, one `setClinicPrefs` for the clinic's, only where something changed; then both lists in one question |
| Time Cards, Generate: Save | the lists before the save and 3 times after it | one `createPayPeriods` with the settings; then the periods and the settings in one question |
| Certifications | asked the database (`Certs.GetAll`) | `listCerts` |
| Medical Labs with clinics | stopped: the list of clinics has no account numbers | `listMedLabOrders` names each order's clinic already |
| Import of an 834 file; Trojan's report | stopped at an employer's telephone | `listEmployers` for the employers that are meant |
| A batch of claims through the practice's own clearinghouse | stopped at the Sender TIN, before the API was asked | the API made the file and checked its sender |
| A chart view that is changed | stopped at the flags of Orion, which nobody uses | compared only when they are known |
| Electronic prescriptions (NewCrop); a lab case for Glidewell | stopped at the provider's DEA number and license | the clinic's or the default number of `listProviderClinics` |
| Test Latency | a very small query, and the settings from the database | `getHealth`, and the settings from the service; the three explanations in the window say so. Asked away from the window's thread |
| X-Charge Token Tool, after a patient's cards were open | the patient's cards from the database | `listCreditCards`; not answered, the list stays and the reason is shown |
| Transworld Systems | stopped when it opened, at the SFTP password | the password is not edited there: a typed one goes to the service by itself, a stored one stays |
| Global Payments V2, Test and Test Terminal | stopped at the App Key | the server tests; one that can't: the window asks for the key to be typed again |
| USPS address validation, Test; the check of a patient's address | stopped at the Consumer Secret | `testPostalAddressCheck` and `checkPostalAddress`: this computer asks the postal service nothing (`PostalAddressCalls`) |
| The setups of X-Charge, Global Payments V1, PayConnect and PaySimple | stopped when they opened, at the password or key | "(not shown)", as in section 12: blank keeps what is stored, and it counts as filled in |
| Data Paths with images on an SFTP server | stopped at the password | "(not shown)"; Clear, then type another one. Nothing is checked when the folder is as it was; for another one the password is typed again |
| DentalTek: a click on a telephone number | stopped at the token, whose row has no mark: the service hides it by its name | the server dials (`callPhoneNumber`); this computer only without a token or with "premise". The click doesn't wait for the answer |
| DemandForce | stopped at the license key, whose row has no mark: the service hides it by its name | the service is asked for it for each file; one that is too old for it: staff read that it has to be updated first |
| Pearl | stopped at the client secret, for the same reason | the server signs in and answers a token (`getProgramLinkToken`), which serves every image until an hour before its end |
| CallFire, Divvy | stopped at the key | the message that nothing was sent, as before: both connections are still to be rebuilt |
| XVWeb | stopped at the password | the server signs in (`getProgramLinkToken`); without a token the viewer opens and asks for its own sign-in |

**What differs in the four card setups** while a password or key is not told:

- **Clinics that follow Headquarters:** when Headquarters' login changes, so does that of each clinic with the same one. Two keys that are not told can't be compared, so the same user name (X-Charge, PaySimple) or the same XWeb ID and terminal ID (X-Web, Global Payments V1)
  counts as the same login.
- **PaySimple, a clinic without settings of its own** gets Headquarters' with the save, but no key: it uses Headquarters'. It gets one of its own when somebody types it.
- **Test connection** of PaySimple tests what is stored, unless a key was typed; with another user name the key has to be typed. PayConnect's takes what is typed and the stored rest.

**Whether there is one:** the service says it with each credential (`IsSet`). None is an empty value here, as before; a server that doesn't say it yet leaves it open, and then it counts as stored.

**So that it can't come back:** `UntoldPropertyReadersTests` finds each source file that names such a password or key, and `untold-property-readers.tsv` says how it does without the value. `LeftOutReadersTests` does the same for columns.

Closed with the direct database, and not reached by any button: the backup and restore of Backup, the optimize of Archive, the switching-on of indexes at the start, the lists of databases in Report Setup and Server Connections.

Every class that reads a left-out column has been looked at (`tests/OpenPmsApiTests/left-out-readers.tsv`). Open are Glidewell's accounts.

## 14. Files of e-mails and of maintenance

Read through the service, a computer needs no folder of the practice for these files either.

| File | Before | Now |
|---|---|---|
| A file that is attached to an e-mail or a template | a name from the service, then the file into the folder | the file itself goes to the service (`uploadEmailAttach`), which names it |
| A receipt, a statement, a sheet, a treatment plan, a summary or a deposit slip for an e-mail | written into the folder by its window, and moved when the message is stored or sent | written into the program's temporary folder, and given to the service when the message is stored or sent |
| Opening an attachment; the signature of a message | from the folder | `getEmailAttachFile`; once read, the copy serves until the program closes |
| Maintenance: a step's picture, a file that is a result | into the item's folder and from there | `uploadMaintFile`, `getMaintStepPicture`, `getMaintRecordValueFile` |

- **The copies on this computer** are in the program's temporary folder, which is emptied when the program closes, as with every other file that is opened.
- **Received e-mail** is the service's since the e-mail area moved. When it can't store an attachment, the message comes in and the file follows from its raw text. The program's own way to receive (only without the area, as in tests) stores a message with its attachments or not at all:
  before the first new message it looks whether the image folder is reached, and receives nothing when it isn't. When the folder is lost meanwhile, it stops there. What isn't stored isn't remembered as downloaded and stays in the mailbox, so it comes with a later check, there or on another
  computer. The Email Inbox says so once for each address while it is open, with one line in the log. One file that can't be written keeps no other message back (`AttachStoreException`).
- **Not sent after all:** the service removes a file that no message and no template names after 7 days.
- **After a refusal** the same file is sent by the same key again, so that there is one, not two.
- **A file that can't be read** is said when somebody opens it. The signature that a message shows by itself is then missing, and the log says why.
- **Images on an SFTP server or in Dropbox:** the service puts an e-mail's file there too, as every other. A file in this computer's temporary folder is never looked for in the store (`FileAtoZ.IsInCloud`). Attaching a file opens this computer's folders, since it doesn't reach the store; Attach
  Image has the patient's images.
- **With images in the database** an e-mail with a file can't be sent, as before: the service takes the file and gives it back, but its sending finds attachments in a folder or store only. Pictures and files of maintenance need a folder at the server, too.

## A. What the trial of the reads takes as decided

The rows of `tests/ApiTrialTests/Allowed/Reads/Service/READS-SETUP.tsv`:

| Read | Column | Difference |
|---|---|---|
| Database Maintenance, `TreatPlanOrphanedProcTps` | `(value)`, the check's text | the service does not count the rows whose plan has the number 0 (the table above) |
