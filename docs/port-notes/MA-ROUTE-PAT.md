# Port note: MA-ROUTE-PAT, patients and families through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-patients.md](../specs/api-patients.md), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `b6429d1`; `682c7be` for the imports, the maintenance checks and the masked numbers, `720d4db` for the image folder, the family's note and the order of a procedure's referrals.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.Patients` was not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. It was switched on together with insurance plans, with [the chart's area](MA-ROUTE-CHART.md) or after it (`Patients_IsNotSwitchedOnWithoutTheChart`), and only when no `PatientCalls.KeepDirect` is left.

Routed, a save makes no direct write, signals nothing and writes no log line that the API writes. A refusal is shown and the window stays open; nothing unsaved is shown as saved. Someone else's change of the same field is refused with the
field's name; of another field it is kept, and the save goes through.

## Tables and saves

The code is in `OpenPmsDentalBusiness/Api/Patients`. The tests are in `tests/OpenPmsApiTests`: **P** `PatientsRouteTests`, **E** `PatientEditRouteTests`, **I** `PatientImportsTests`.

| Table or save | Method routed | Operation | Test |
|---|---|---|---|
| Edit Patient, Save: `patient`, `patientnote`, `ehrpatient`, `patientrace`, `guardian`, `patrestriction`, `deflink` of the specialty, `commoptout`, `employer`, the family's copies, the patient's `referral` | `Patients.SavePatientEditRouted` | `getPatientEdit`, `savePatientEdit` | E, Edit Patient |
| A new patient from Select Patient and the Family module; given up | `Patients.StartNewPatient`, `StartFamilyMember`, `CancelNewPatient` | `startPatient`, `cancelNewPatient` | P |
| A person added from an eForm's patient list | `EFormInsPick.AddFamilyMember` | `createPatient` | P |
| Add Family, the members | `Patients.AddFamily` | `addFamily` | E |
| `patient`, every other column a window or bridge changes (appointment note, urgent notes, planned done, billing cycle day, smoking, premedication, texting, contact preference, billing type of a new plan, Trophy folder) | `Patients.Update` | `updatePatient` with an empty `SameForFamily` | P |
| Status by an appointment or an automation; a deleted patient who gets an appointment | `Patients.SaveStatusOfAppointment`, `ArchiveDeletedPatient`, `Automations.Trigger` | `setPatientStatus` | P |
| `patientnote` | `PatientNotes.Update` | `updatePatientNote`, `setPatientNoteFamilyFinancial` | P |
| The orthodontic chart's lock | `PatientNotes.GetUserNumOrthoLocked`, `SetUserNumOrthoLocked` | `getOrthoChartLock`, `setOrthoChartLock` | P |
| `ehrpatient`, `patientrace`, `patrestriction` | `EhrPatients.Update`, `PatientRaces.Reconcile`, `PatRestrictions.Upsert`, `RemovePatRestriction`, `InsertForFam` | `updateEhrPatient`, `replacePatientRaces`, `createPatRestriction`, `deletePatRestriction`, `restrictFamilySchedules` | P |
| `patientlink` of PaySimple | `PatientLinks.Insert`, `DeletePatNumTos` | `setPaySimpleCustomer`, `deletePaySimpleCustomer` | P |
| Family module: delete, guarantor, move | `Patients.DeleteFromFamily`, `MakeGuarantor`, `MoveToNewFamily`, `MoveToFamily`, `MoveGuarantorToFamily` | `deletePatient`, `setPatientGuarantor`, `movePatient` | E |
| Super families | `Patients.StartSuperFamily`, `AddToSuperFamily`, `JoinSuperFamilies`, `RemoveFromSuperFamily`, `DisbandSuperFamilyOf` | `addToSuperFamily`, `removeFromSuperFamily`, `disbandSuperFamily` | E |
| Clones | `Patients.AddClone`, `SynchronizeClones`, `BreakClones` | `createPatientClone`, `syncPatientClones`, `breakPatientClones` | E |
| Patient Status tool | `Patients.ChangeStatuses` | `setPatientStatuses` | P |
| Provider Setup: move primary, move secondary, reassign | `Patients.ChangePrimaryProviders`, `ChangeSecondaryProviders`, `ReassignPrimaryProviders` | `movePatientsToProvider`, `reassignPrimaryProviders` | E |
| Clinics, Move Patients | `Patients.ChangeClinicsForAll` | `movePatientsToClinic` | E |
| A/R Manager, Mark Excluded and Mark Unsent | `Patients.SetFamilyExcluded` | `setFamilyBillingType` | E |
| Telephone, Reformat; the phone table filled again | `Patients.ReformatAllPhoneNumbers`, `PhoneNumbers.SyncAllPats` | `reformatPhoneNumbers`, `rebuildPatientPhoneIndex` | E |
| `patient.TrophyFolder`, given by the Trophy bridge to a patient without one | `Patients.SetTrophyFolder` | `setPatientTrophyFolder` | E |
| `patient.ImageFolder`, named at the first use of a chart without one | `ImageStore.GetNewImageFolderName`: `GetPatientFolder`, the Guru bridge | `ensurePatientImageFolder` | P |
| `patfield` | `PatFields.Insert`, `Update`, `Delete`, `Upsert` | `createPatField`, `updatePatField`, `deletePatField`, with `Context` where the program itself writes the field (`EFormPatFields.Import`, `CareCreditWebResponses`) | E |
| `popup` | `Popups.Insert`, `Update`, `SaveChanges` | `createPopup`, `updatePopup` | E |
| `referral` with `referralcliniclink` and its commlogs | `Referrals.Save`, `DeleteWithCommlogs`, `Delete`, `MergeReferrals` | `createReferral`, `updateReferral`, `deleteReferral`, `mergeReferrals` | E |
| `refattach` | `RefAttaches.Insert`, `Update`, `UpdateAsUser`, `Delete`, `SwapOrder` | `createRefAttach`, `updateRefAttach`, `deleteRefAttach`, `moveRefAttach` | E |
| `employer` | `Employers.Insert`, `GetEmployerNum`, `Update`, `Delete`, `Combine` | `createEmployer`, `findOrCreateEmployer`, `updateEmployer`, `deleteEmployer`, `combineEmployers` | E |
| `payortype`, `question`, `formpat`, `reactivation` | `Insert`, `Update`, `Delete` of each class; `Reactivations.SetStatus`, `SetStatuses` | create, update and delete of each; `setReactivationStatus` | E |

| A filled sheet or eForm: the import window's patient, patient fields, referral source, family address and emergency contact; an eForm's auto import | `FormSheetImport.Routed.cs`, `EFormImport.ImportPatientRouted` | `importPatientForm` | I |
| Database Maintenance: the fixes of 13 checks, Patient Missing, and the breakdown of `ClaimPaymentCheckAmt`, which makes a missing patient | `DatabaseMaintenances`, each check | `runPatientsMaintenanceCheck` | I |
| The Audit Trail's line of a masked Social Security number or birth date shown | `Patients.LogSsnView`, `LogBirthdateView` | `logPatientFieldView` | I |

- **Reads that wrote** write nothing when routed: `PatientNotes.Refresh`, `EhrPatients.Refresh`, `AccountModules.GetPatientTable` (`EstBalance`).
- **Writers without a routed save** throw when they are called while the area is on (`PatientCalls.CheckDirect`): `Patients.Insert`, `Delete`, `CreateNewPatient` and the copies to the family among them. `Patients.Update` refuses `Guarantor`,
  `SuperFamily`, `HasIns`, `ImageFolder` and the aging columns.
- **Nobody waits for a save nobody asked for** (`BackgroundSaves`): the notes of the Account and Chart modules when the program loses the focus or the mouse leaves the box, the orthodontic lock's question every 4 seconds, and the lock given back.
  A note that is refused is unsaved again, and saved when its box is left; when the box goes to another patient, the text is shown to copy.
- The area's 14 tables are described by the generator since MA-ROUTE-ROWS (`tools/api-client/rows.txt`). The hand-written descriptions they replace were the same, column by column. `PatientOperations.Tables` names those the area saves as rows.

## Not routed, and why

Each of these keeps writing the tables itself, inside `PatientCalls.KeepDirect`, and has to be gone before the area is switched on:

| What | Waits for |
|---|---|
| HL7 messages (`MessageParser.Process`, `EcwADT`, `EcwSIU`) | the readers stop before the first row, and so does the HL7 service ([HL7-GUARD](HL7-GUARD.md)); the API takes the messages itself ([design](../specs/api-hl7.md)) |

Also direct, and theirs to route: `HasIns` (`Patients.SetHasIns`, insurance); `DateFirstVisit` and the `refattach` rows of a deleted procedure (procedures); an 834 import, routed with insurance setup; a renamed county, merged billing types and renamed pick items (setup lists, whose operations
do both). The checks and tools of Database Maintenance over every table: this area's part goes to the API ([MA-ROUTE-TASKS](MA-ROUTE-TASKS.md#checks-and-tools-over-every-table)).

## Mixed saves

What is written directly beside the API's part, always after it. None is live: the other area is switched on together with this one, or before it.

| Save | Directly after | If that fails |
|---|---|---|
| Edit Patient | the future appointments of a patient set to Deceased; the HL7 message | the patient is saved; the error is shown and the appointments stay |
| Add Family | plans, subscribers, coverage, `HasIns`; the image folders; HL7 messages | the family is there without its insurance |
| Move, and adding to a super family, with `SuperFamNewPatAddIns` | the super family guarantor's plan for the family | the move stands |
| An automation's Deceased | the future appointments | the status stands |
| Medical, Save | the patient, then the note, then the EHR event: three saves | Save again sends what is missing |
| An appointment that changes the status; a repeating charge with the billing cycle day | the appointment, the charge | the status or day stands |

## Parity

Read through save by save on 2026-12-23: the program's own path, the routed one, and the service's code (`db3b082`, specification `7c43fd0`). Each difference has the verdict the
[plan](../specs/api-migration.md) asks for. Service files are under `crates/api/src/routes/core/` of the API's service; BI/ is
`OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. The service was read again at `b716e25c` on 2026-12-25 (read, not run). With the area off nothing differs.

| # | Save | Difference, routed | Verdict |
|---|---|---|---|
| 1 | Every save | API away: windows stay open; a masked number stays masked, since its line cannot be written; a chart without an image folder cannot be opened; the notes of the modules and the orthodontic lock wait in the background | OWNER: ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 2 | Every save | Someone else's change of the same field stops it, with the field's name; of another field it is kept | OWNER: ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 3 | A referral changed, deleted or merged | The other computers are told, also of its clinic links | BUG 11 |
| 4 | Two families combined | The aging of both is stored | BUG 16 |
| 5 | An appointment that changes a patient's status | The change is in the Audit Trail | BUG 17 |
| 6 | A new employer | Its line in the insurance log has its number | BUG 19 |
| 7 | Secondary providers moved, primary providers reassigned | Logged | BUG 20 |
| 8 | "Saved patient with required fields missing." | Only for a save that went through | BUG 30 |
| 9 | The head of a super family leaves it alone | No second copy of their popups | BUG 34 |
| 10 | An invalid head of a super family, repaired | Counted and logged rightly | BUG 38 |
| 11 | Edit Patient, a relationship without a family member picked | Refused; the program stores a relative without a name | BUG 39 |
| 12 | The Trophy folder, when two computers open the same patient at once | Both use the folder the first one stored; in the program the last one wins, and the images are in two folders | BUG 44 |
| 17 | Provider Setup, Reassign | A patient whose provider was changed since the count keeps it | OWNER: as "Refuse with a message" (row 2) |
| 18 | HL7 messages | Not taken: the HL7 service and its readers stop. `importHl7Patient` is served. Bugs 35 and 36 go with it | OWNER: [a practice with HL7 stays on the version before](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23) until the API exchanges them ([design](../specs/api-hl7.md#5-steps), step 4; 5 for the older eClinicalWorks formats). Everywhere else there are none ([HL7-GUARD](HL7-GUARD.md)) |
| 19 | A new patient, a new family member, a clone | `BillingCycleDay` is 0; the program stores 1, as the class and the column say ([list](../specs/api-class-defaults.tsv)). With the billing cycle day in use, repeating charges have no such day | CLOSED (API), for every create that leaves a column at the type's empty value |
| 20 | A new patient's empty `custreference` row | Not made; the program writes a row nobody needs. Its one reader is called by no code (BI/CustReferences.cs, `GetReferenceTable`); merging patients takes the rows there are | BUG, found by the [trial](API-TRIAL.md) |
| 21 | The empty `ehrpatient` row that opening a patient makes | Made with the first value; the program writes it on reading. `EhrPatients.Refresh` gives an empty one without a row; the hospital dates of a claim, the Chart's Discharge Date and Select Patient take a missing one (F/FormClaimPrint.cs, M/ControlChart.cs, BI/Patients.cs); no report joins it | BUG, as 20 |
| 22 | Edit Patient saved with nothing in Exclude from: `commoptout` | No row; the program writes one with nothing chosen. Both readers take none as nothing excluded (BI/CommOptOuts.cs, `Refresh`; BI/Patients.cs, `AppendCommOptOuts`). A row there is stays, and is changed in place | BUG, as 20 |
| 23 | The empty `patientnote` row | Made with the patient or by the save that needs it; the program makes it on reading (`PatientNotes.Refresh`). The Account's family note takes none as empty (`AccountModules.GetMisc`); Auto Ortho Claims took none as 0 months, and Set as Guarantor lost the family's note: both fixed in the program (BI/PatPlans.cs, `GetOutstandingOrtho`; BI/Patients.cs, `ChangeGuarantorToCur`). | BUG, as 20 |
| 24 | A new patient's two lines in the Audit Trail | "Created from ..." comes before the birth date's; in the program after it | CLOSED (API) |
| 25 | `cancelNewPatient` sent again with its Idempotency-Key | Refused (409), since an answer without a body is not kept; nothing is written twice | CLOSED (API) |
| 26 | Auto Ortho Claims, a patient without a `patientnote` row | 0 months of treatment; the program reads the practice's (23) | CLOSED (API) |
| 27 | A change to a deleted patient's chart | Refused (409, [api-patients.md](../specs/api-patients.md) 4.1 step 1); the program saves over it. Staff meet it only when another computer deletes the chart while its window is open: every module leaves a deleted patient | BUG |
| 28 | Two employers combined, or one deleted | The lines of the insurance log have the address and phone it had; the program logs them as empty, since the window of employers passes the one of its list, and the list has only names (BI/Employers.cs, `GetCacheFromDb`; F/FormEmployers.cs) | BUG, found by the [trial](API-TRIAL.md) |
| 29 | A patient's first referral, `refattach.ItemOrder` | Always the highest there is and 1; the program's list of referrals gives the first one 0, Edit Patient gives it 1 (`WpfControlsOD/Frms/FrmReferralsPatient.xaml.cs`, F/FormPatientEdit.cs). Only the order counts, and it is the same: every read sorts by it or takes the lowest, none asks for a value | BUG, found by the trial |
| 30 | The index of phone numbers, made anew | Has the phones of every patient. The program goes over the clinics that exist, and over no clinic, and then deletes all old rows (BI/PhoneNumbers.cs, `SyncAllPats`): a patient of a clinic that is gone, or with a number below 0, is left out, and a search by phone does not find them | BUG, found by the trial |
| 31 | Edit Patient, Text OK from Yes to No, with the setting on | One text confirms it to the patient; staff are told when it did not go | OWNER: ["Settings made to work"](../specs/settings-made-to-work.md) |
| 32 | Every save | **Refused** until the service lists `PatientsArea` on `/patients` | CLOSED (API): the area is listed where it is switched on |
| 33 | Database Maintenance's Fix of `PatientBadGuarantor` and `PatientBadGuarantorWithAnotherGuarantor`, in the service's versions after build `519cb458` | The balances of the accounts whose guarantor it changed are worked out at once; the program left them until the next aging | BUG: [bug 49](../specs/api-patients.md) |

Closed with specification `7c43fd0`, each with its test in `OpenPmsApiTests`:

| What | How | Test |
|---|---|---|
| The billing type of a new primary plan asks for Edit Billing Type alone | `updatePatient` with `BillingType` and nothing else, as F/FormInsPlan.cs (`SaveBillingTypeOfPlan`) sends it | the service's |
| The Trophy bridge asks for no permission | `setPatientTrophyFolder` in place of `updatePatient` (`Patients.SetTrophyFolder`) | `TrophyFolder_IsItsOwnSave_...` |
| The archived copy of a changed popup has the new end date | `updatePopup` takes it from the same save | `Popup_New_Changed_AndDeleted` |
| Import writes one line in the Audit Trail | `importPatientForm` with `OtherChanges` (the insurance rows, saved before it) and `Health` (the medical history and the vital signs). With the chart's area off the program would write a second line for these, so patients is not switched on without it | `Form_WithItsHistory_...`, `Window_BothAreasOn_...` |
| Reassign can be cancelled part way, and changes the patients staff were shown | `Patients` of `reassignPrimaryProviders`, one call for each | `Reassign_GoesOneByOne_...` |
| The orthodontic chart taken after Change User is the user's changed to | `Openpms-Signer` on `setOrthoChartLock` ([MA-ROUTE-CHART](MA-ROUTE-CHART.md)) | `ClinicalOrthoTests` |
| The Audit Trail has the computer's name and source None | the session's `SessionName` or `LogComputerName`, and `LogSource`; the service writes every line of this area with them (`log_patient`) | `ApiTransportTests` |
| Database Maintenance's checks and tools over every table do this area's tables through the API | `runPatientsMaintenanceCheck`, `cleanNotesWhiteSpace`, `cleanInvalidCharacters` (specification `fe8ef7e`; [MA-ROUTE-TASKS](MA-ROUTE-TASKS.md#checks-and-tools-over-every-table)) | `TheChecksOverEveryTable_GoToEachRoutedArea`, `WideMaintenanceDbTests` |

The dates and money of the log's lines have the computer's format since the service `842ec40dd` (all areas; the words stay English, [owner, 2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)). Nothing is left to close by the API (2026-12-29).

Closed by the program on 2026-12-25: the two tables of customer references (`custreference`, `custrefentry`) are the program's, so Database Maintenance fixes their dates itself, also with the area on (`WideMaintenanceTablesTests`).

In an import whose rows the API does not take for its line (more than 200, a value over 4,000 characters), the program writes the line of those rows, as before. The rows of the line are in the API's order: the patient's first.

The bugs of the design's [section 9](../specs/api-patients.md#9-bugs-found) that are fixed in the program too are no difference, nor are the owner's answers it has already (the family commands' permission and lines, the refused delete:
[RULES-A](RULES-A.md)). Not differences either: relationships are saved with the patient, and Cancel leaves them as they were, as before; a popup keeps its entry date, as the program's own update never writes that column; the A/R Manager restricts a family without asking who is restricted already, with the same rows;
Clinics is opened with Edit Clinic, which Move Patients asks too.

## For the release notes

Of the release that switches the area on:

- After the index of phone numbers is made anew, a search by phone finds the patients of a clinic that is gone, too (30).

## Tests

New: `PatientsRouteTests` (19) and `PatientEditRouteTests` (19) in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types; `PatientSavesDbTests.Direct` (6, `BAUDITTests`): the saves that left
their windows, with the area off, on a scratch database. The windows themselves were built and their source rules checked; none was driven against the stand-in. `Refresh`'s and the orthodontic timer's routed branches have no test of their own.

Gate of 2026-12-23, a full build with analyzers and 44 suites: 6,922 tests, 6,737 passed, 183 skipped (galleries, devices), 2 failed. Both were M2APPTTests that look for `Patients.Update(` in the Appointments module's source, for the order of its
writes; they now look for `PatientL.SaveStatusOfAppointment(`, in the same places, and the suite passes (94 of 94). Among them: `OpenPmsApiTests` 1,842 passed, 24 skipped of 1,866; `ProjectFileTests` 171, 1 skipped of 172
(`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `FormatParityTests` 21; `UiRefreshTests` 476, 119 skipped of 595; `BAUDITTests` 85; `MiddleTierMockTests` 152. Not run: `WindowChecksTests`, and `-Mode Full`.

MA-ROUTE-ROWS (2026-12-23): `PatientImportsTests` (10). The generic tests of the adapter (`ApiRowTableTests`, `ApiRowsTests`) walk the area's tables too. Gate: a full build with analyzers and 17 suites, 4,640 tests, 4,611 passed, 29 skipped
(galleries, devices), none failed at the end; the first run had one failure, in the walk over every table, which did not know a table with an update and no create. Among them: `OpenPmsApiTests` 1,888 passed, 24 skipped of 1,912; `ProjectFileTests` 171,
1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `BAUDITTests` 86; `BPROCTests` 114; `FormatParityTests` 21; `UnitTests` 1,722, 3 skipped. The import window's routed branch is built and read through; no test drives the window.

MA-ROUTE-ROWS-2 (2026-12-23), with the tables of appointments and of insurance setup: one new test for the image folder; the family's note, the order of referrals and the patient's update have more in theirs. Gate: a full build with analyzers and 10
suites, 3,017 tests, 2,992 passed, 25 skipped, none failed: `OpenPmsApiTests` 1,998, 24 skipped of 2,022; `ProjectFileTests` 171, 1 skipped of 172; `NoHqTests` 147; `M2APPTTests` 94; `M2INSPLANTests` 82; `FeeTests` 53; `BPROCTests` 119;
`BAUDITTests` 87; `ImagingTests` 220; `FormatParityTests` 21. The windows that open a chart's images were not driven against the stand-in.

Specification `7c43fd0` (2026-12-23): `PatientImportsTests` has 15 tests and `PatientEditRouteTests` 21. Two of them fill the import window's rows and run its save against the stand-in; its Import button, the Trophy bridge and Reassign
were not driven. Gate of 2026-12-23, a full build with analyzers and 23 suites: 4,726 tests, 4,572 passed, 154 skipped (galleries, devices), none failed. Among them: `OpenPmsApiTests` 2,158 passed, 24 skipped of
2,182; `UiRefreshTests` 476, 119 skipped of 595; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `MiddleTierMockTests` 152; `NoHqTests` 147; `BPROCTests` 127; `BAUDITTests` 87; `EFormTests` 75; `SheetTests` 31;
`VBRIDGE2Tests` 64.

What the readings before the trial found (2026-12-25): the tests and the gate are in [MA-ROUTE-CHART](MA-ROUTE-CHART.md#tests).
