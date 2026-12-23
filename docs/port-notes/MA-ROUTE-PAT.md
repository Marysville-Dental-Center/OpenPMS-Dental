# Port note: MA-ROUTE-PAT, patients and families through the OpenPMS API, switched off

Design: [api-patients.md](../specs/api-patients.md), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `b6429d1`; `682c7be` for the imports, the maintenance checks and the masked numbers.
**The program is unchanged:** `ApiArea.Patients` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. It is switched on together with insurance plans, and only when no `PatientCalls.KeepDirect` is left.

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
| `patfield` | `PatFields.Insert`, `Update`, `Delete`, `Upsert` | `createPatField`, `updatePatField`, `deletePatField` | E |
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
| HL7 messages (`MessageParser.Process`, `EcwADT`, `EcwSIU`) | `importHl7Patient` is there, but not a call away: the HL7 service is a Windows service where nobody signs in, so it has no session with the API, and it saves the patient after each segment (a new one before it has a name), where the operation takes the message whole. It moves with the HL7 area, with the appointment, problem, allergy and procedure rows the same message writes |
| 834 import (`EtransL.ImportInsurancePlansUsingPatientLimited`) | `updatePatient` or `createPatient` with its source, then `importInsPlanMember` (insurance setup) |
| `patient.ImageFolder` (`ImageStore.GetPatientFolder`, the Guru bridge) | an operation that takes it |

Also direct, and theirs to route: `HasIns` (`Patients.SetHasIns`, insurance); `DateFirstVisit` and the `refattach` rows of a deleted procedure (procedures); a renamed county, merged billing types and renamed pick items (setup lists, whose operations
do both); the checks of Database Maintenance that write any table (`DatesNoZeros`, `TablesWithClinicNumNegative`) and its removal of special characters, which `runPatientsMaintenanceCheck` does not have.

## Mixed saves

What is written directly beside the API's part, always after it. None is live: the other area is switched on together with this one, or before it.

| Save | Directly after | If that fails |
|---|---|---|
| Edit Patient | the future appointments of a patient set to Deceased; the HL7 message | the patient is saved; the error is shown and the appointments stay |
| Add Clone, Synchronize | coverage, estimates, `HasIns`, chart by chart | the clone is made or changed, with its old coverage |
| Add Family | plans, subscribers, coverage, `HasIns`; the image folders; HL7 messages | the family is there without its insurance |
| Move, and adding to a super family, with `SuperFamNewPatAddIns` | the super family guarantor's plan for the family | the move stands |
| An automation's Deceased | the future appointments | the status stands |
| Medical, Save | the patient, then the note, then the EHR event: three saves | Save again sends what is missing |
| An appointment that changes the status; a repeating charge with the billing cycle day | the appointment, the charge | the status or day stands |

## What a person notices once it is on

- Edit Patient: relationships are saved with the patient, so Cancel has nothing to undo; a relationship needs a family member. The line "Saved patient with required fields missing." is written only for a save that went through.
- Another computer's change of the same field stops a save, with the field's name; the program overwrote it.
- Changing a popup from the popup itself keeps its entry date.
- A payment through PaySimple without a patient keeps no customer number.
- The A/R Manager restricts a family without asking who is restricted already; Reassign looks again who saw whom most, and cannot be cancelled part way.
- Taking an orthodontic chart gives it to the signed-in user, also after a local change of user.
- A status an appointment brings that is refused is shown, and the appointment goes on.
- A masked number stays masked when its line in the Audit Trail cannot be written, as while the API is away.
- An import's Audit Trail has two lines of what changed: the API's for the patient, the program's for the rest (insurance, allergies). When the patient's part is refused the window stays open, and Import can be pressed again: insurance imported by then is not imported twice.
- An eForm whose auto import is refused is saved, and the refusal is listed with what was not imported.

## Gaps in the specification or the service

1. No operation stores `patient.ImageFolder` for a chart that has none (the service does it only for its own uploads).
2. Nothing stores `patient.EstBalance` any more: `updateAccountAging` does not, and the program stops writing it on a read.
3. A birth date needs `PatientDOBView` also on a chart that has none (`startPatient`, `savePatientEdit` of a new patient, `addFamily`, `updatePatient`): staff without it cannot enter a new patient's birth date, which the program allows.
4. `savePatientEdit` checks every relationship sent, also one that is stored and unchanged: a family with an old row whose guardian does not exist can change none of its relationships.
5. `updatePopup` cannot give a popup changed from its own window a new entry date (`KeepEntryDate` of the design).
6. `logPatientFieldView` writes "Social Security Number" in Canada too, where the program's line says "Social Insurance Number".
7. `updatePatient` and the note's update ask `ArchivedPatientEdit` for any field of an archived chart; the program asks it in Edit Patient only.
8. `setPatientNoteFamilyFinancial` takes no `If-Match`: the program reads the note first.
9. `moveRefAttach` swaps with the neighbour in the whole list; the window can show the referrals of one procedure only.
10. `addFamily` that stops part way keeps the members made: the same request again would add them twice. The answer names them in `PatNums`, which the client type does not have.
11. The area's feature (`PatientsArea` on `/patients`) is this program's name for it; the specification has none yet.
12. `runPatientsMaintenanceCheck` has neither `DatesNoZeros` nor `TablesWithClinicNumNegative`, which write `patient` among other tables.

Closed by `682c7be`: `createPatient` names the eForm in its log line (`EFormNum`), and the client has the reads the saves need.

## Tests

New: `PatientsRouteTests` (19) and `PatientEditRouteTests` (19) in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types; `PatientSavesDbTests.Direct` (6, `BAUDITTests`): the saves that left
their windows, with the area off, on a scratch database. The windows themselves were built and their source rules checked; none was driven against the stand-in. `Refresh`'s and the orthodontic timer's routed branches have no test of their own.

Gate of 2026-12-23, a full build with analyzers and 44 suites: 6,922 tests, 6,737 passed, 183 skipped (galleries, devices), 2 failed. Both were M2APPTTests that look for `Patients.Update(` in the Appointments module's source, for the order of its
writes; they now look for `PatientL.SaveStatusOfAppointment(`, in the same places, and the suite passes (94 of 94). Among them: `OpenPmsApiTests` 1,842 passed, 24 skipped of 1,866; `ProjectFileTests` 171, 1 skipped of 172
(`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `FormatParityTests` 21; `UiRefreshTests` 476, 119 skipped of 595; `BAUDITTests` 85; `MiddleTierMockTests` 152. Not run: `WindowChecksTests`, and `-Mode Full`.

MA-ROUTE-ROWS (2026-12-23): `PatientImportsTests` (10). The generic tests of the adapter (`ApiRowTableTests`, `ApiRowsTests`) walk the area's tables too. Gate: a full build with analyzers and 17 suites, 4,640 tests, 4,611 passed, 29 skipped
(galleries, devices), none failed at the end; the first run had one failure, in the walk over every table, which did not know a table with an update and no create. Among them: `OpenPmsApiTests` 1,888 passed, 24 skipped of 1,912; `ProjectFileTests` 171,
1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `BAUDITTests` 86; `BPROCTests` 114; `FormatParityTests` 21; `UnitTests` 1,722, 3 skipped. The import window's routed branch is built and read through; no test drives the window.
