# Patients and family onto the OpenPMS API (M-C): inventory and design

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0; the program's side was built on 2026-12-22 ([port note MA-ROUTE-PAT](../port-notes/MA-ROUTE-PAT.md): what is routed, what is not and why, the gaps), against specification `b6429d1`, which serves section 5 but for the three imports and the maintenance check. The bugs of section 9 are fixed in the program (owner, 2026-12-22: "fix all bugs as you find them"), and the API builds the fixed behaviour. The questions of section 10 are answered (owner, 2026-12-22): as recommended.

Read against the program at `bb3c95a45`, the specification's `tools/catalog` and the service's `crates/api/src/routes/core/patients.rs`, `setup.rs`, `commoptouts.rs`. Paths:
`DI/` is `OpenPmsDentalBusiness/Data Interface/`, `F/` is `OpenPmsDental/Forms/`, `MM/` is `OpenPmsDental/Main Modules/`, `Frm/` is `WpfControlsOD/Frms/`, `B/` is
`OpenPmsDentalBusiness/`.

## 1. Summary

1. 22 tables: 18 to move, 1 already moved (`commoptout`), 3 dead (`address`, `custrefentry`, `custreference`).
2. The `patient` row has nine owners; about 110 calls write it from outside its own class, three of them Edit Patient's. Each may send only its own columns (3.1), so the update
   must never take a whole row.
3. Hard: Edit Patient's Save (15 tables with the log and the phone index, up to a whole super family, 6 other areas), family and super family moves
   (popups, notes, insurance), clones (demographics, coverage and estimates).
4. `createPatient` and `updatePatient` did not do what the program does (section 5.2); the service has corrected both. `updatePatient` still copies what a family shares unless `SameForFamily`
   is sent, so the program always sends it, empty.
5. Three permissions the specification asks for (`PatientCreate`, `PatientFieldEdit`, `EmployerCreate`) are not in the program's security tree. They would refuse most users
   (5.1).
6. `PatientNotes.Update` writes only the columns a window changed, since 2026-12-22 (bug 1): the API's per-field update is the same.
7. Build in this order: (a) correct `updatePatient`, notes, orthodontic lock; (b) plain tables and referrals; (c) `savePatientEdit` and the new-patient operations; (d) family,
   super family, delete; (e) clones and Add Family, which wait for insurance (M-F); (f) bulk moves, tools, database maintenance.

## 2. Tables

| Table | Verdict | Notes |
|---|---|---|
| `patient` | kept | one row, nine owners (3.1) |
| `patientnote` | kept | key `PatNum`, not auto-increment; made on first read (3.2) |
| `ehrpatient` | kept | key `PatNum`; made on first read |
| `patfield` | kept | rename and pick list merges write many rows from the definitions' windows (M-A) |
| `patientrace` | kept | list replaced whole |
| `patrestriction` | kept | only type `ApptSchedule` (1) is used |
| `guardian` | kept | a row names two patients |
| `patientlink` | kept | Merge (1), Clone (2), PaySimple (3: `PatNumFrom` is the patient, `PatNumTo` the payment service's customer number) |
| `popup` | kept | archives are rows of the same table (`PopupNumArchive`) |
| `referral` | kept | cached (`InvalidType.Referral`) |
| `refattach` | kept | |
| `referralcliniclink` | kept | list replaced whole with the referral |
| `employer` | kept | cached (`InvalidType.Employers`) |
| `formpat`, `question` | kept: edit and delete only | the code that made them is in a comment (`F/FormFormPatEdit.cs:137-161`); old questionnaires still open from the Account and Chart modules |
| `payortype` | kept | |
| `reactivation` | kept | |
| `phonenumber` | kept, derived | an index of `patient`'s three phones, only while `PatientPhoneUsePhonenumberTable` is on. No operation of its own, except the rebuild |
| `commoptout` | **already moved** | `ApiArea.CommOptOut`. `CommOptOuts.Upsert` (`DI/CommOptOuts.cs`) throws when routed; `InsertMany` and `DeleteMany` have no other caller |
| `address` | **dead** | Open Dental headquarters' sales tax. The table is not in `db/init/new-database.sql`; the Family module's "Tax Address" row adds nothing (`MM/ControlFamily.cs:1237`), so `F/FormTaxAddress.cs` cannot open |
| `custrefentry` | **dead** | headquarters' customer references. No caller of `CustRefEntries`; its windows are removed (`NoHqTests/HqToolsRemovedTests.cs:85`) |
| `custreference` | **dead** | an empty row is still inserted for each new patient (`DI/Patients.cs:1424`, `MM/ControlFamily.cs:1406`, `Frm/FrmPatientAddAll.xaml.cs:2967`) and nothing reads it. The API makes none; `mergePatients` keeps handling rows there are |

The specification has a resource for `address` (`/addresses`): remove it, as the table does not exist.

What the rough count listed wrongly: `patient` in `DI/Payments.cs:766` is in a comment; `B/TableTypes/GroupPermission.cs`, `WpfControlsOD/Bridges/Sirona.cs`, `B/HL7old/EcwADT.cs`
and `B/X12/X834.cs` match only in text (the last two do write, through `Patients.Update` and `PatientRaces.Reconcile`). `db maintenance` writes seven of these tables (3.13).
Nothing outside a table's own class writes with `Crud`.

### 2.1 Dead writers of kept tables (no caller: remove, do not move)

`Patients.UpdateAddressForFamTerminal` (2730), `UpdateAllFamilyBillingTypes` (3705), `ClearFkey` (4511, 4521); `Guardians.Sync` (116); `Popups.DeleteObject` (256);
`PhoneNumbers.Insert` (29), `DeleteObject` (153); `Referrals.GetOther` (451); `PatientNotes.Update` with three arguments (70); `FormPats.Insert`, `Questions.Insert` (their
caller, `butOK_Click`, is hidden and returns with the inserts commented out); all of `CustRefEntries`, `CustReferences.Update`, `Delete`; `Addresses.*`. Windows no code opens:
`F/FormGuardianEdit.cs` (the WPF one is used), `F/FormEhrPatientSmoking.cs`, `OpenPmsDental/User Controls/ContrFamilyEcw.cs`. `Appointments.TryMoveApptWebHelper`
(`DI/Appointments.cs:4324`, the only way to the status write at 4475) has no caller either.

## 3. Writers

### 3.1 The `patient` row: who writes which columns

`Patients.Update(new, old)` (`DI/Patients.cs:1744`) writes only the columns that differ from `old`, then: the birth date's log line (below); the phone index when a phone changed
and the preference is on; a 1062 on `portal_active_email_uniq` becomes `ODException` with the e-mail rule's message. There is **no refresh signal for a patient anywhere**: other
computers see a change when they open the patient again. `Patients.Insert` (1722) sets `SecUserNumEntry`, and does the same three things.

| Owner | Columns | Writers (file:line) | Permission / log line |
|---|---|---|---|
| **Edit Patient** | name, status, gender, position, birth date, SSN, addresses, phones, e-mail, `TxtMsgOk`, `CreditType`, `HasSuperBilling`, `EmployerNum`, `Language`, `AddrNote`, `DateFirstVisit`, `AskToArriveEarly`, `PriProv`, `SecProv`, `FeeSched`, `BillingType`, `ClinicNum`, `County`, `GradeLevel`, `Urgency`, `ResponsParty`, `SiteNum`, `StudentStatus`, `SchoolName`, `ChartNumber`, `MedicaidID`, `TrophyFolder`, `Prefer*Method` (3), `AdmitDate`, `Ward`, `CanadianEligibilityCode`, `Title`, `Salutation`, `DateTimeDeceased`, `HasSignedTil` | `F/FormPatientEdit.cs:2860` | section 4.1 |
| **Family structure** | `Guarantor`, `SuperFamily`, `HasSuperBilling`, `FamFinUrgNote` (moves with the guarantor), and on delete `PatStatus`, `ChartNumber`, `ClinicNum`, `FeeSched` | `MM/ControlFamily.cs` 1429, 1568, 1592, 1664, 1692, 2220, 3162, 3172; `DI/Patients.cs` 2402, 2439, 4317, 4326, 4338 | 4.3 to 4.6 |
| **Insurance** | `HasIns` | `Patients.SetHasIns` (3227), called at `DI/InsPlans.cs:1279`, `DI/InsPendings.cs:432`, `DI/DatabaseMaintenances.cs:11951`, `DI/Patients.cs:1206`, `F/FormSheetImport.cs:3081`, `Frm/FrmPatientAddAll.xaml.cs` (5 places); `MM/ControlFamily.cs:1948` | none, none. "I" when the patient has any `patplan` row, else "". Moves with M-F; the service already derives it (`openpms_core::insurance`) |
| | `BillingType` from a new primary plan | `F/FormInsPlan.cs:3598` (on close, new `patplan` of ordinal 1, plan has a billing type, preference `PatInitBillingTypeFromPriInsPlan`) | `PatientBillingEdit`, silently skipped without it; log as 3.1.2; trigger `BillingTypeSet` |
| **Statements, aging** (moved) | `Bal_0_30`, `Bal_31_60`, `Bal_61_90`, `BalOver90`, `BalTotal`, `InsEst`, `PayPlanDue` | `B/Db Multi Table/Ledgers.cs:108,125` (not reached when `ApiArea.Statements` is routed) | the API's |
| | `EstBalance` | `B/Db Multi Table/AccountModules.cs:2957` (`GetPatientTable`): **written while the Account module is read**, when the balance shown differs | none, none. Not routed today: it is the statements area's column, so route it there or let the API store it with aging (section 8) |
| **Appointments, chart** | `ApptModNote` | `F/FormApptsOther.cs:584` (leaving the box, and before other buttons) | none, none |
| | `PlannedIsDone` | `MM/ControlChart.cs:2937,2942` (Planned Appointments, Done box; true deletes all planned appointments first, "ALL planned appointment(s) will be deleted. Continue?"), `OpenPmsDental/Logic/AppointmentL.cs:476` | none, none |
| | `PatStatus` by operatory | `F/FormApptsOther.cs:503,514`; `MM/ControlAppt.cs:230,1665,1677,4255,4267` | 3.1.3 |
| | `PatStatus` Deleted to Archived | `F/FormApptEdit.cs:2803`, `MM/ControlAppt.cs:620` | 3.1.3 |
| | `DateFirstVisit` | `Procedures.SetDateFirstVisit` (`DI/Procedures.cs:1797,1802`) | none, none. M-B; the service has it (`openpms_core::procedures`) |
| **Chart and clinical** | `SmokingSnoMed`, `Premed`, `MedUrgNote` | `F/FormMedical.cs:1364` | none, none |
| | `PreferContactConfidential` | `F/FormEhrPatientConfidentialPrefEdit.cs:31` | none, none |
| **Account** | `FamFinUrgNote` of the guarantor | `MM/ControlAccount.cs:2733` (leaving the box, leaving the module, the program losing the focus) | none, none |
| | `BillingCycleDay` | `MM/ControlAccount.cs:4732` (before a new repeating charge, when the patient has no active one: today's day), `F/FormRepeatChargeEdit.cs:395,402` | none, none; "Patient has been deleted by another user." when deleted |
| | `BillingType` of a family | `Patients.UpdateFamilyBillingType` (3695) from `F/FormArManager.cs:830` | 3.1.2 |
| **Texting** | `TxtMsgOk` to Yes | `OpenPmsDental/Logic/PatientL.cs:263`, `MM/FormOpenDental.cs:2812` | 3.1.4 |
| **Files and bridges** | `ImageFolder` (only when empty) | `B/Imaging/ImageStore.cs:67` (`GetPatientFolder`), `WpfControlsOD/Bridges/Guru.cs:118` | none, none. The service writes it too (`routes/core/documents.rs:125`) |
| | `TrophyFolder` | `WpfControlsOD/Bridges/TrophyEnhanced.cs:128,215` | none, none |
| | name, addresses, phones, e-mail, gender, status, position, birth date, SSN, `Premed`, student status, school, `ChartNumber`, `Preferred` | `WpfControlsOD/Bridges/PaperlessTechnology.cs:314` (a file watcher) | none, none |
| **Imports** | HL7 PID, PV1, GT1; eCW; 834; sheets; eForms | 3.12 | 3.12 |
| **Lists kept by other areas** | `County`, `BillingType`, `EmployerNum`, `PriProv`, `SecProv`, `ClinicNum` for every patient that has the old value | 3.11 | 3.11 |

Columns nothing writes: `EmploymentNote`, `PatNumCloneFrom`, `DiscountPlanNum`, `SecurityHash`, `SchedBeforeTime`, `SchedAfterTime`, `SchedDayOfWeek`. `ShortCodeOptIn` is only
copied to a new family member.

#### 3.1.1 The security log of a patient's demographics (`PatientEdit`)

`Patients.InsertAddressChangeSecurityLogEntry` (2639) writes one entry when any of these differs, each line `Patient <what> changed from '<old>' to '<new>'` and CRLF, in this
order: `status` (the status's description: "Non-patient" for `NonPatient`), `last name`, `first name`, `preferred name`, `clinic`, `work phone`, `wireless phone`, `home phone`,
`address`, `address 2`, `city`, `state`, `country`, `zip code`, `Text OK` (Unknown, Yes, No), `Email`. A clinic is its abbreviation, "None" for 0; two clinics with the same
abbreviation, or one not found, add the record reference (`DI/Patients.ClinicPreferredAudit.cs:29-55`). Birth date: its own entry, from every save path, before the others:
`Patient birthdate changed from '<short date>' to '<short date>'` (no CRLF), `''` for a date before 1880 (`DI/Patients.BirthdateAudit.cs`). Import paths write
`InsertPreferredAndClinicChangeSecurityLogEntry` instead: the preferred name and clinic lines, then `From <source>.`.

#### 3.1.2 Billing type and primary provider

- `PatientBillingEdit`: `Patient billing type changed from '<name>' to '<name>'` and CRLF (2663).
- `PatPriProvEdit`: `Patient Primary Provider changed from '<Provider.GetLongDesc>' to '<...>'` and CRLF; a provider of 0 is written `''blank''` (the text `'blank'` inside the
  quotes) (2674).
- A/R Manager, Mark Excluded (`F/FormArManager.cs:790-845`): the family's billing type set to the "Excluded" type, or back to preference `TransworldPaidInFullBillingType`. Per
  member whose type differed, `PatientBillingEdit`:
  `Patient billing type changed from '<a>' to '<b>' due to the account being marked as [not ]excluded from being sent to Transworld from the A/R Manager.` No trigger. All
  members, archived and deleted included.

#### 3.1.3 Status changes outside Edit Patient

Each saves the status, then calls `Patients.UpdateRecalls` (the API's `applyPatientStatusToRecalls`; a refusal is logged, never shown), then writes the log line.

| Writer | Question to staff | `From` for the recall log | `PatientEdit` line |
|---|---|---|---|
| `F/FormApptsOther.cs:503` | "Patient's status will be set to Prospective." | Appointment Module, Patient appointment created in prospective operatory | `Patient's status changed from <a> to <b> by making an appointment from the Other Appointments window.` |
| `F/FormApptsOther.cs:514` | "Patient's status will change from Prospective to Patient." | Appointment Module, Prospective Patient appointment created in non-prospective operatory | same |
| `MM/ControlAppt.cs:230` | "... set to Prospective." | Appointment Module, New Patient appointment created in prospective operatory | `... by creating an appointment in a prospective operatory.` |
| `MM/ControlAppt.cs:1665, 4255` | "... set to Prospective." | Appointment Module, Appointment moved to prospective operatory | `... by moving the patient appointment to a prospective operatory.` |
| `MM/ControlAppt.cs:1677, 4267` | "... from Prospective to Patient." | Appointment Module, Appointment moved from prospective operatory | `... by moving the patient appointment from a prospective operatory.` |
| Automation Change Patient Status (`DI/Automations.cs:356`) | for Deceased with future appointments, Edit Patient's question (4.1 step 0) | ChangePatStatus automation | `Patient status changed from <a> to <b> through ChangePatStatus automation.` (only when changed). A merged patient: "Not allowed to change the status of a merged patient." |
| Patient Status tool (`F/FormPatientStatusTool.cs:155`) | the count's question | Patient Status Tool | 3.11 |
| `F/FormApptEdit.cs:2803`, `MM/ControlAppt.cs:620` | none; "Patient has been set to archived because they were deleted by another user while making this appointment." | not called | **none** in the program; the API writes it (bug 17) |

Statuses in log lines are descriptions ("Non-patient"). None of them checks a permission.

#### 3.1.4 Texting

`PatientL.CheckPatientTextingAllowed` asks "This patient is marked to not receive text messages. Would you like to mark this patient as okay to receive text messages?" (or "might
not want to", when unknown counts as no), needs `PatientEdit`, and logs `Patient TxtMsgOK changed from No to Yes`. `MM/FormOpenDental.cs:2812` asks the same, checks no permission
and logs as 3.1.1.

### 3.2 `patientnote`

`PatientNotes.Refresh(patNum, guarantor)` (`DI/PatientNotes.cs:21`) reads the patient's row and the guarantor's, inserts either when missing (`PatNum`, `SecDateTEntry`;
`ON DUPLICATE KEY`, failures silent), and answers the patient's row with the guarantor's `FamFinancial`. **A read therefore writes**, from 19 places (modules, Edit Patient,
sheets, eForms, claims). Once the API owns the table a read must not insert: answer an empty note (the service does), and the API makes the row on the first write.

`PatientNotes.Update(note, old, guarantor)` writes the columns of the patient's row that differ from `old`, the row as the window read it, and `FamFinancial` on the guarantor's
row only when it differs (bug 1). No permission, log line or signal.

| Caller | Fields it changes |
|---|---|
| `F/FormPatientEdit.cs:2860` (through `SavePatientEdit`) | `ICEName`, `ICEPhone`, `Pronoun` (only with `ShowPreferredPronounsForPats`), `Consent` |
| `F/FormMedical.cs:1368` | `Medical`, `Service`, `MedicalComp` |
| `MM/ControlChart.cs:5194` (leaving the box or the program) | `Treatment` |
| `MM/ControlAccount.cs:2709` (leaving the box or the program) | `FamFinancial` |
| `MM/ControlAccount.cs:166,172,186,211` (Auto Ortho buttons) | `OrthoMonthsTreatOverride` ("Please enter a number between 0 and 255."), `DateOrthoPlacementOverride` ("Invalid date.") |
| `DI/Procedures.cs:4621,4637` (completing an orthodontic procedure) | `OrthoMonthsTreatOverride` (4621 only when it is -1). M-B |
| `F/FormSheetImport.cs:3590`, `B/EForms/EFormImport.cs:258` | emergency contact (and the eForm's mapped fields) |
| `DI/Patients.cs:2421-2427, 2469-2477` | `FamFinancial` moved or joined (4.4, 4.5) |
| `DI/Patients.cs:3401` | `ICEPhone` reformatted (3.11) |

**The orthodontic chart's lock.** `GetUserNumOrthoLocked` (141) is polled every 4 seconds by each open orthodontic chart (`F/FormOrthoChart.cs:181`) and inserts a missing row.
`SetUserNumOrthoLocked` (156) writes at opening (the user), Take Control (-1, a wait of 5.5 seconds, then the user), a local user switch to sign (-5) and closing (0). Values: 0
nobody, -1 the same user elsewhere took it, -5 held during a local switch, else the user. No log or signal.

### 3.3 `patfield`

| Writer | Called by | Log (`PatientFieldEdit`) |
|---|---|---|
| `Insert` (133) sets `SecUserNumEntry` | the five field windows (`F/FormPatField{,Pick,Date,Check,Currency}Edit.cs`) | none for a new value |
| `Update` (101) | the same | `Edited patient field <name>` CRLF `Old value: "<old>"  New value: "<new>"` |
| `Delete` (144): a value emptied | the same | `Deleted patient field <name>.  Value before deletion: "<old>"` (not when the old value was empty) |
| `Insert`, `Update`, `Delete` | `B/EForms/EFormPatFields.cs:369-390` (eForm import) | `Added patient field <name> from <source>. Value: "<new>"`; `Edited patient field <name> from <source>` CRLF `Old value: "<old>"  New value: "<new>"`; `Deleted patient field <name> from <source>. Value before deletion: "<old>"` |
| `Upsert` (13) | `DI/CareCreditWebResponses.cs:428-493`: the credit status, and copied to members under 18 | none. The service writes these fields itself (`carecredit/rows.rs`) |
| `UpdateFieldName` (110) | renaming a definition (`F/FormPatFieldDefEdit.cs:139`): every patient's rows; then `EFormPatFields.UpdateDbLinksForRename` | none |
| `UpdatePatFieldValues` (122) | a pick list item renamed (`Frm/FrmPatFieldPickItem.xaml.cs:85`) or two merged into "A/B" (`F/FormPatFieldDefEdit.cs:303-304`) | none |

Checks: "Invalid date"; "Invalid currency"; a hidden pick item left: "You will not be able to revert this change because the previous value is hidden.  Continue?". A checkbox is
stored as `1`, or no row. A pick list value is the item's name. Dates and amounts are stored **as typed** (the computer's short date), not in one format. No permission is
checked. No signal. Nothing stops a second row for the same field (the maintenance check removes them).

### 3.4 `patientrace`, `patrestriction`, `ehrpatient`

- `PatientRaces.Reconcile(patNum, list)` (151): empty list deletes all; else deletes rows whose code is not in the list, then duplicates, then inserts missing codes. Compared by
  `CdcrecCode`. From Edit Patient, 834, HL7. No log. With EHR shown, the window reduces the list first: "declined" alone clears the other races, as does "Other"
  (`F/FormPatientEdit.cs:2769-2779`); one ethnicity.
- `PatRestrictions.Upsert` (32; first existing row kept), `RemovePatRestriction` (111), `InsertForFam` (45; all members without one). Log `PatientApptRestrict`:
  `Patient restriction type changed from False to True` (or the reverse), only when it changed. From Edit Patient (box disabled without the permission), two automations
  (`DI/Automations.cs:274-290`; without the permission they log `Attempt to restrict patient scheduling was blocked due to lack of user permission.` or
  `Attempt to allow patient scheduling was blocked due to lack of user permission.`), and the A/R Manager after sending accounts ("Would you like to restrict appointment
  scheduling for the patients with outstanding claims?", `F/FormArManager.cs:1486`). The service's attendance policy writes the same row and line.
- `EhrPatients.Refresh` (12) inserts a missing row on read, as notes do. `Update` (25) writes the whole row: from Edit Patient, and from the vaccines window at each click on "OK
  to share" (`F/FormEhrVaccines.cs:143`, `VacShareOk`). No log.

### 3.5 `guardian`

| Writer | Called by |
|---|---|
| `Insert` (21), `Update` (30), `Delete` (39) | `Frm/FrmGuardianEdit.xaml.cs:137,140,119`, opened by Edit Patient, **at once**, before Edit Patient is saved. "Please select a relationship." |
| `DeleteForFamily` (48) + inserts | `Patients.SetDefaultRelationships` (5077), Edit Patient's Defaults button, at once |
| `RevertChanges` (104, `Crud.Sync` against the database) | Edit Patient closed without saving, when `_hasGuardiansChanged` |

`SetDefaultRelationships`: adults are members whose position is not Child (the patient being edited: the position on screen). The eldest male and eldest female adult by age each
get, for every child, two rows: `(PatNumChild = adult, PatNumGuardian = child, Child, IsGuardian false)` and
`(PatNumChild = child, PatNumGuardian = adult, Father or Mother, IsGuardian true)`. Refusals, nothing changed: "No adults found.\r\nFamily relationships will not be changed.",
"No children found.\r\n...", "No male or female adults found.\r\n...". Asked first when any exist: "Replace existing relationships with default relationships for entire family?".
No log lines. No permission beyond the window's `PatientEdit`.

### 3.6 `patientlink`

`Insert` (146): a clone (`DI/Patients.cs:687`), a PaySimple customer (`B/WebBridges/PaySimple.cs:661`), merges (the API's). `DeletePatNumTos` (172), `DeletePatNumFroms` (160):
Break Clone (4.7); a PaySimple customer the service says does not exist (`F/FormPaySimple.cs:314,369`, `F/FormPayment.cs:3405`, `F/FormCreditCardEdit.cs:673`). No log lines, no
permission. The PaySimple rows move with M-J: until then the API offers `setPaySimpleCustomer` and `deletePaySimpleCustomer` for them, so the table has one writer.

### 3.7 `popup`

| Writer | Rule |
|---|---|
| New (`Frm/FrmPopupEdit.xaml.cs:161`) | "Please enter text first"; "Date Time Disabled is invalid."; `UserNum` the user; anyone may add. The default end is preference `PopupsDisableTimeSpan` from now |
| Changed (168-174) | when the text changed: a copy of the old row first (`IsArchived` 1, `PopupNumArchive` the popup), then the row with the new text and user. Level and end date alone make no copy. `DateTimeEntry` is kept |
| Changed from the pop-up itself (`F/FormPopupDisplay.cs:64-68`) | "Save changes to note?"; the same copy. `DateTimeEntry` becomes now in the window only: no update writes the column, so the stored date stays |
| Deleted (126) | `IsArchived` 1, `PopupNumArchive` 0. Never removed. No question |
| Permission | to change or delete: the popup's own user, or `PopupEdit`; else read only |
| Family member leaves (`CopyForMovingFamilyMember`, 104) | each Family-level popup of the family with `PopupNumArchive` 0 is copied: the leaver's own to the guarantor, the others to the leaver; then each one's archives, the same way. `DateTimeEntry` kept on copies |
| Super family left (`CopyForMovingSuperFamily`, 146) | each SuperFamily-level popup with `PopupNumArchive` 0: the leaver's own is copied to the old head (and when going to no super family, the original becomes Family level); others copied to the leaver, at Family level when going to none. Archives copied with their `PatNum` unchanged |
| Patient deleted (`MoveForDeletePat`, 194) | a guarantor: their SuperFamily-level popups move to `SuperFamily`; another member: Family and SuperFamily levels move to the guarantor |
| Super family disbanded (224) | SuperFamily-level popups of its members become Family level (`PopupNumArchive` 0 only) |

No log lines, no signals.

### 3.8 `referral`, `referralcliniclink`, `refattach`

**Edit Referral** (`Frm/FrmReferralEdit.xaml.cs:360`). A new one needs `ReferralAdd` only where it is added from the list (`Frm/FrmReferralSelect.xaml.cs:169`); a changed one
`ReferralEdit`. In order:
1. phone stored as 10 digits when it is ten digits with the usual punctuation, else as typed, trimmed; "Phone must be 30 characters or less.";
2. "Please enter a last name."; "Please select a specialty." (not for a patient);
3. trust for Direct messages (`EmailMessages.TryAddTrustDirect`), refused with "You elected to trust this email address for Direct messaging. ..." (380-388); since 1.0.2
   only when the box or the address was changed, as it needs `EmailSend` through the API, and a Direct message looks for the certificate itself;
4. new, and one with the same last + first name exists: "Referral of same name exists. Add anyway?";
5. new: log `ReferralAdd`, patient `referral.PatNum`, `Referral '<LName>, <FName>' created`; insert; signal `Referral`; clinic links inserted; the commlogs made in the window get
   the number; changed: log `ReferralEdit`, `Referral '<LName>, <FName>' edited`; update; clinic links replaced; **no signal**.

For a patient's referral the specialty and doctor flags stay as they were. `Slip` 0 is the default slip. **Delete** (325): `ReferralEdit`, "Delete?"; refused, first that applies,
by `Referrals.Delete` (100): `refattach.ReferralNum` "Cannot delete Referral because it is attached to patients"; `claim.OrderingReferralNum` or `ReferringProv` (bug 12)
"Cannot delete Referral because it is attached to claims"; `procedurelog.OrderingReferralNum` "Cannot delete Referral because it is attached to procedures". Then the referral's
commlogs (`Commlogs.DeleteForReferral`), then log `ReferralEdit` `Referral '<LName>, <FName>' deleted`. Clinic links stay in the program; the API removes them (bug 11). **Clinic links**
(`DI/ReferralClinicLinks.cs:40`): an empty list removes all; clinic 0 is left out; clinics the user cannot see stay (bug 28). **Merge** (396; `F/FormReferralMerge.cs`, `ReferralMerge`): the same number
answers false ("Referrals failed to merge."); `claim.ReferringProv` (already the API's `reassignClaimReferences`, first), `refattach`, delete the merged one's clinic links and
row; since bug 12 also `claim.OrderingReferralNum` (not when the claims area is routed: `reassignClaimReferences` must do it), `procedurelog.OrderingReferralNum` and
`commlog.ReferralNum`, before the row is deleted. Log `ReferralMerge`, patient 0: `Referral Merge from <LF name> to <LF name>` CRLF `Patients attached to this referral: <n>`. **A referral that is a patient** follows Edit Patient (4.1 step 12) and merges.

**`refattach`** (order from 1; `ItemOrder` new = highest + 1):

| Writer | Permission | Log |
|---|---|---|
| Refer From, To, Custom (`Frm/FrmReferralsPatient.xaml.cs:184,289,394`) | `RefAttachAdd` | `RefAttachAdd`: `Referred From <name FL>`, `Referred To <...>`, `Referred (custom) <...>` |
| dictated Refer To (353-) | `RefAttachAdd` | `Referred To <...>` after its window |
| Edit Patient (`F/FormPatientEdit.cs:2378`), Add Family, sheet import (`F/FormSheetImport.cs:3288`, no permission), EHR (`F/FormEHR.cs:263,436`) | `RefAttachAdd`, except as said | `Referred From <...>` |
| eForm auto import (`B/EForms/EFormImport.cs:570`): only when the patient has none and exactly one visible referral has that name | none | in the import's line |
| Edit Referral Attachment, Save (`RefAttaches.UpdateAsUser`) | `RefAttachAdd` (inventory-answers A3) | `RefAttachAdd`: `Referral attachment edited for referral #<n>`, or, when the referral itself was changed, `Referral attachment changed from: '<name FL>' to: '<name FL>'`; none when nothing changed. "Please fix data entry errors first." |
| Detach (224) | `RefAttachDelete`, "Detach Referral?" | `RefAttachDelete`: `Referral attachment deleted for <...>`; later items move up one (`DI/RefAttaches.cs:182`) |
| Up, Down (`RefAttaches.SwapOrder`) | `RefAttachAdd` | none: swaps two `ItemOrder` |

New rows: `RefDate` today; `IsTransitionOfCare` the referral's `IsDoctor` (custom: false); Refer To: `ProcNum` of the window, `ProvNum` = the user's provider, else that of the
patient's last appointment, else the patient's. With `AutomaticSummaryOfCareWebmail`, Refer To then sends a summary of care (an e-mail message and an EHR event: M-G and the
e-mail area). Deleting a procedure by force deletes its `refattach` rows (`DI/Procedures.cs:2185`, M-B).

### 3.9 `employer`

| Writer | Rule |
|---|---|
| `Insert` (115) | `Frm/FrmEmployerEdit.xaml.cs:55`: "Please enter an employer name." No check for the same name. Log `EmployerCreate`, patient 0: `Creating 'EmployerNum #<n>:` CRLF `   Employer Name: <name>` CRLF (then phone and address lines when there are). `inseditlog` row, type Employer |
| `GetEmployerNum(name)` (221) | find by name, or insert, signal `Employers`, no `EmployerCreate` line. From Edit Patient, insurance plan, Add Family, sheet import, pending insurance, Trojan |
| 834 import (`OpenPmsDental/Logic/EtransL.cs:516`) | found by name + phone digits + address, else inserted with address; the log ends `from Import 834.`, source `EmployerImport834` |
| `Update` (105) | the window (name only). `inseditlog` per changed field. No security log |
| `Delete` (127) | in use, refused: patients, "Not allowed to delete this employer because it it attached to the following patients.  You should combine employers instead." and the names; `insplan`, "Not allowed to delete this employer because it is attached to the following insurance plans.  You should combine employers instead." and "patient: carrier" lines. "Delete Employer?". `inseditlog` |
| `Combine` (283) | "Please select multiple items first while holding down the control key."; "Combine all these employers into a single employer? This will affect all patients using these employers."; the first selected stays; `patient.EmployerNum`, `insplan.EmployerNum` (an `inseditlog` row per plan), then delete |

The list signals `Employers` when it is closed with OK (`F/FormEmployers.cs:153`). No permission anywhere (Lists, Employers).

### 3.10 `payortype`, `question`, `formpat`, `reactivation`: plain

- Payor type (`F/FormPayorTypeEdit.cs`): "Please fix data entry errors first."; "Please enter a date."; "Please select an Sop Code."; "There is already a payor type with the
  selected start date.  Either change the date of this payor type or edit the existing payor type with this date."; delete "Delete entry?". No permission, log or signal.
- Questionnaire (`F/FormFormPatEdit.cs:120,130`): an answer changed on double-click; "Delete this questionnaire?" deletes the answers too. No permission or log.
- Reactivation (`F/FormReactivationEdit.cs`): save; delete "Delete this Reactivation?"; a changed status makes the caller open a commlog. The list's Set Status
  (`F/FormRecallList.cs:1650`) inserts a missing row or sets the status, then opens a commlog. After letters, postcards or e-mail (1172) the status becomes preference
  `ReactivationStatusMailed` or `ReactivationStatusEmailed`. No permission or log.

### 3.11 Changes to many patients

| Tool | What | Permission | Log | Signal |
|---|---|---|---|---|
| Providers, Move Primary (`F/FormProviderSetup.cs:523`) | `PriProv` from each selected to one, all statuses | `PatPriProvEdit`, "Move all primary patients to ..." | `PatPriProvEdit`, patient 0: `Primary provider changed for <n> patients from <long> to <long>.` per provider | none |
| Move Secondary (562) | `SecProv` to one, or 0 | the window's | none | none |
| Reassign (652) | `PriProv` to the provider the patient saw most, per patient | `PatPriProvEdit` | **none** | none |
| Clinics, Move Patients (`F/FormClinics.cs:273`) | `ClinicNum` | the window's | per patient `PatientEdit`: the clinic line, then `From moving all patients of the clinic to another clinic.`; and patient 0: `Clinic changed for <n> patients from <a> to <b>.` | none |
| Patient Status tool (`F/FormPatientStatusTool.cs`) | `PatStatus` of the selected, but those whose e-mail address is taken (bug 7); recalls each | `SecurityAdmin` | per patient, right after its change, type `SecurityAdmin`: `Patient status changed from <a> to <b> by the Patient Status Setter tool.` | none |
| County renamed (`DI/Counties.cs:77`) | `County` text | M-A | none | |
| Billing types merged (`DI/Defs.cs:618`) | `BillingType` | `DefEdit` (M-A) | `DefEdit`, patient 0: `Billing Type Merge from <a> to <b>`; none per patient | `Defs`, `ClinicPrefs`, `Prefs`, `Programs` |
| Telephone, Reformat (`F/FormTelephone.cs:35`) | home, work, wireless phones, `carrier.Phone`, `ICEPhone`, with `TelephoneNumbers.ReFormat` | `Setup` | `Setup`: `Telephone` | `Carriers` |
| Preferences, separate phone table (`DI/PhoneNumbers.cs:46`) | the whole index rebuilt, 5000 a batch; type Other with a value stays | Preferences | none | none |

The phone index per patient (`SyncPats`, 125): delete the patient's rows of type 1 to 3, insert one per phone that has digits; `PhoneNumberDigits` = ASCII digits without leading
0s and 1s. Served (`openpms_core::phonenumbers`).

### 3.12 Imports that make or change patients

| Import | Writes | Log |
|---|---|---|
| HL7 (`B/HL7/MessageParser.cs`, in the HL7 service) | insert (253-258 find; 399, 403 with the sender's number for eCW), `Guarantor` = self when 0, demographics by the definition's fields (an e-mail address another patient has is left out and named in the message's note: `unique-patient-email.md`, section 4), the GT1 guarantor inserted or updated (1059, 1202-1216), races (1525, 1543), PV1: `PriProv`, clinic, site, grade, urgency (2125) | `PatientCreate` `Created from HL7.`, source HL7; the provider line `Primary provider changed from ... due to an indound HL7 message PV1 segment.`; clinic and preferred name with `From an inbound HL7 message (PV1 segment).` |
| eCW (`B/HL7old/EcwADT.cs:103-124`, `EcwSegmentPID.cs:125-132`, `EcwSIU.cs:90-100`) | the same | `Created from HL7 for eCW.` (ADT) |
| 834 (`OpenPmsDental/Logic/EtransL.cs:549-575`, `B/X12/X834.cs:1700-1795`) | a new patient: status Patient, billing type and provider defaults, clinic, own guarantor; an existing one: name, address, phones, e-mail, birth date, gender, position, language, school, race, each only when the file has it | `PatientCreate` `Created from Import Ins Plans 834.`; `PatientEdit` `Demographics edited from Import Ins Plans 834.`; source `InsPlanImport834` |
| Sheet and eForm import window (`F/FormSheetImport.cs:3276-3290, 3590`) | demographics, address to the family when marked the same, referral, patient fields, insurance, emergency contact, allergies, medications, problems | `From sheet import.` or `From eForm import.`; the import's `SheetEdit` lines |
| eForm auto import (`B/EForms/EFormImport.cs:254-258`) | mapped demographics and emergency contact | `PatientEdit`: `Auto import from eForm #<n> (<description>):` and the changes |
| eForm patient list, Add (`B/EForms/EFormInsPick.cs:233`) | a Non-patient in the family: the guarantor's address, home phone, provider, clinic. `PatientCreate` needed. "First and last name are required.", "A valid birthdate is required." | `PatientCreate`: `Created from eForm Patient List field, <a new eForm or eForm #n>` |
| Paperless Technology (file watcher) | 3.1 | none |

`Patients.CreateNewPatient` (1389): names' first letter raised; billing type = the **clinic's** `PracticeDefaultBillType` (clinic preference, else the practice's); phones
formatted; inserted, then `Guarantor` = self.

### 3.13 Database maintenance (`DI/DatabaseMaintenances.cs`)

| Check | Fix |
|---|---|
| `BillingTypesInvalid` (1658) | patients whose type is not a billing type get the default |
| `ClaimPaymentCheckAmt` (2385), `PatientMissing` (11237) | a dummy patient inserted with the missing number ("PATIENT, MISSING" Archived; "Missing-<n>, Patient" Inactive); log `PatientCreate` |
| `InsSubInvalidSubscriber` (5576) | a deleted subscriber archived; log `Patient status changed from 'Deleted' to 'Archived' from DBM fix for InsSubInvalidSubscriber.` |
| `PatFieldsDeleteDuplicates` (6423) | keeps one row per field |
| `PatientBadGuarantor` (6495), `PatientBadGuarantorWithAnotherGuarantor` (6533) | own guarantor; the guarantor's guarantor |
| `PatientDeletedWithClinicNumSet` (6571), `PatientInvalidGradeLevel` (6608), `PatientPriProvMissing` (6843) | clinic 0; grade Unknown; the practice's provider |
| `PatientInvalidSuperFamilyHead` (6650) | a new head for the members and their families |
| `PatientUnDeleteWithBalance` (6888) | Archived, last name + "DELETED" |
| `PhoneNumbersWithEmptyDigits` (7923) | digits of type Other |
| `RefAttachDeleteWithInvalidReferral` (9914), `RefAttachesWithDuplicateOrder` (9941) | deleted; numbered from 1 by order, date, number |

Each writes `dbmlog` rows. They become one operation, `runPatientsMaintenanceCheck`, as `runClaimsMaintenanceCheck` is for claims.

## 4. Saves

### 4.1 Edit Patient, Save (`F/FormPatientEdit.cs:2463`; `Patients.ValidatePatientEdit` `DI/Patients.cs:4883`; `SavePatientEdit` 4953) → `savePatientEdit`

`PatientEdit` is checked by each opener. The window: archived without `ArchivedPatientEdit`, or an HL7 definition that only shows demographics: Save disabled. Without
`PatientBillingEdit` the billing type and super billing are disabled; without `PatPriProvEdit` the primary provider, **only when the patient has one**; without
`PatientApptRestrict` the restriction box. Birth date and SSN shown masked are not sent.

**Stays in the window**, before the call: "Patient's Birthdate is not a valid or allowed date."; "Please fix data entry errors first."; "Date time deceased is invalid."; "Ask To
Arrive Early invalid."; "Grade Level is invalid."; "Primary provider must be set."; "SSN not valid. Continue anyway?"; required fields ("Required fields are missing or incorrect.
 Click OK to save anyway or Cancel to return and finish editing patient information."); USPS address check; the medication history consent sent to DoseSpot.

**Checks** by the API, all before its first write, in the program's order, each with the program's words:

| # | Check | Code | Message |
|---|---|---|---|
| 1 | the patient is deleted, and the save is not a new patient's | 409 `patient_deleted` | "This patient has been deleted." (new: the program saves over it) |
| 2 | archived now, without `ArchivedPatientEdit` | 403 `not_granted` | the permission's |
| 3 | changed meanwhile (If-Match) | 412 | the client reloads |
| 4 | the field permissions above, for fields that really change | 403 `not_granted` | the permission's. `PriProv`: only when the stored one is not 0 |
| 5 | new, `DuplicateOk` not sent: a patient not deleted with the same first and last name, and the same birth date, or either has none (before 1880) | 409 `duplicate_patient` | "This patient might already exist.  Continue anyway?" |
| 6 | last name empty | 422 | "Last Name must be entered." |
| 7 | chart number used by another patient, any status (not with preference `OmhNy`) | 409 `chart_number_taken` | "This chart number is already in use by: <FName LName>" |
| 8 | e-mail held by another covered chart; exempt statuses 1, 3, 4 (the **new** status decides) | 409 `email_taken` | "This e-mail address is already on another patient's chart: <LName, FName>, born <date>. Each patient must have a different e-mail address, or none (Non-patient, Archived and Deleted charts are exempt)." |
| 9 | county not in the list | 422 `unknown_county` | "County name invalid. The County entered is not present in the list of Counties. Please add the new County." |
| 10 | sexual orientation "additional" without text; gender identity the same | 422 | "Sexual orientation must be specified."; "Gender identity must be specified." |
| 11 | site not found | 422 `unknown_site` | "Invalid Site description." |
| 12 | Canada: eligibility code 1, no school, 18 or older | 422 | "School should be entered if full-time student and patient is 18 or older." |
| 13 | status changed from Archived on a merged patient (`PatientLinks.WasPatientMerged`: the last merge link away has no later merge into it) | 409 `patient_merged` | "Not allowed to change the status of a merged patient." |
| 14 | new, clinics on, no clinic, `ClinicAllowPatientsAtHeadquarters` off | 422 `clinic_required` | "Current settings for clinics do not allow patients to be added to the 'Unassigned' clinic. Please select a clinic." |
| 15 | becoming Deceased with scheduled appointments after now, `DeleteFutureAppointments` not true | 409 `future_appointments` with the dates | "This patient has scheduled appointments in the future: ... Would you like to delete them and set the patient to Deceased?" |

The program asks 15 and 5 before the others and deletes the appointments after the save (bug 2); asking them last changes nothing a person can see. An answer names every record by the record reference beside the
text.

**Writes, in the program's order:**

0. (Yes to 15) each future appointment deleted, with its signal: `Appointments.Delete` (`DI/Appointments.cs:3730`). M-D's, so until M-D has moved the program does it, after the
   API answered (section 8).
1. The opt-outs (`commoptout`), already the API's, written first today; now part of this save.
2. The employer by name: found, or made with signal `Employers`; empty text is 0.
3. `patient`: the changed columns; the birth date's log line; the phone index.
4. `patientnote`: the patient's emergency contact, pronoun, consent.
5. `ehrpatient`, the changed columns (bug 23). 6. `patientrace`, reconciled.
7. Log: primary provider line, when changed.
8. `patrestriction` set or removed; its log line when it changed.
9. "Same for family", each when its box is checked. Members are the rows with this patient's `Guarantor` (super family: `SuperFamily`), deleted included; archived only with
   `ArchivedPatientEdit`:

| Box | Columns copied, all of them, changed or not | Log per member |
|---|---|---|
| Arrive early | `AskToArriveEarly` | none |
| Address (family; super family wins when both) | `Address`, `Address2`, `City`, `State`, `Country`, `Zip`, `HmPhone` | 3.1.1 when changed; phone index |
| Billing and providers | `CreditType`, `SecProv`, `FeeSched`, `BillingType`; `PriProv` only when some member's differs and the user has `PatPriProvEdit` | billing type and provider lines (3.1.2) |
| Notes | `AddrNote` | none |
| Phones | `WirelessPhone`, `WkPhone`, `TxtMsgOk`. **Never the e-mail** | 3.1.1; phone index |

10. Log: billing type line, when changed.
11. (none)
12. The first `referral` whose `PatNum` is this patient: `LName`, `FName`, `MName`, `Address`, `Address2`, `City`, `ST`, `SSN`, `Zip`, `EMail`, and `Telephone` from the home
    phone (`ReferralPhones.FromPatientPhone`: ten digits stored as such; "" when over 30 characters). Every save, changed or not.
13. Recalls: `applyPatientStatusToRecalls`' rule with `From` "Edit Patient Window", when the new status disables recalls or it became Patient from another.
14. HL7, when a definition is enabled and has an outbound ADT: a `hl7msg` row, OutPending, A04 for a new patient, else A08
    (`MessageConstructor.GenerateADT(patient, guarantor, ...)`).
15. `hiequeue`, when an HIE clinic is enabled.
16. Specialty: the `deflink` row of type Patient deleted, changed or inserted.
17. Not new: the demographics entry (3.1.1).

After the answer the program runs the `BillingTypeSet` automation trigger when the type changed, forgets the cached specialty, and refreshes the module. **Plans and coverage are
not touched** by a status change: `patplan`, treatment plans and claims stay.

**While the window is open** the program also writes, at once: relationships (3.5), a referral (`refattach` with its log line), a new ZIP code (M-A), and the log lines
`Social Security Number unmasked in Patient Edit` (`PatientSSNView`; Canada: "Social Insurance Number") and `Date of birth unmasked in Patient Edit` (`PatientDOBView`). Referrals
stay as they are (each is a save of its own window). Relationships become part of this save (`Guardians`, the family's list): the window keeps them, so Cancel has nothing to undo
(bugs 3, 13).

**The request**

| Field | Meaning |
|---|---|
| `Patient` | the changed fields only (3.1's first row; `TrophyFolder` must be added to the schema) |
| `EmployerName` | text; resolved as step 2 |
| `Note` | `ICEName`, `ICEPhone`, `Pronoun`, `Consent` (to be added to the schema) |
| `EhrPatient` | mother's maiden names, `MedicaidState`, orientation and identity with notes, `DischargeDate` |
| `Races` | CDC codes, the whole list |
| `Guardians` | the family's list, whole: `(PatNumChild, PatNumGuardian, Relationship, IsGuardian)`; left out when unchanged |
| `IsApptScheduleRestricted`, `SpecialtyDefNum`, `CommOptOuts` | state after the save |
| `SameForFamily` | `ArriveEarly`, `Address`, `AddressSuperFamily`, `BillingAndProviders`, `Notes`, `Phones`: the boxes, as checked. Never inferred by the API |
| `IsNew`, `JoinPatNum`, `DuplicateOk`, `DeleteFutureAppointments`, `SavedWithRequiredFieldsMissing` | the last writes `RequiredFields` "Saved patient with required fields missing." with the save, not before it |

If-Match is the ETag of `getPatientEdit`, one read of all these parts (and the boxes' defaults: `PatientEditSameForFamily`, `DI/Patients.cs:5166`). Answer: the same object after
the save, with what changed on others (`MembersChanged`). Events: `patient.updated` for each patient changed, `patientnote.updated`, `guardian.*`, `referral.updated`, `recall.*`.
Signals: `Employers`, `Referral` when written.

### 4.2 A new patient

Three ways, each writes a patient first and opens Edit Patient on it:

| | Select Patient, Add (`Frm/FrmPatientSelect.xaml.cs:892-945`) | Family module, Add (`MM/ControlFamily.cs:1370`) | Add Family (`Frm/FrmPatientAddAll.xaml.cs:2548`), 4.8 |
|---|---|---|---|
| Permission | `PatientEdit`; "Not allowed to add a new patient until you have done a search to see if that patient already exists. ..." | `PatientEdit` | `PatientEdit` |
| Row made | status **Deleted**; names from the search with a capital; birth date; `PriProv` the clinic's or practice's default (0 with `PriProvDefaultToSelectProv`); clinic; clinic's billing type; own guarantor | status **Deleted**; last name, address, phones, `TxtMsgOk` (never the e-mail), `ShortCodeOptIn`, credit type, providers (`PriProv` 0 with the preference), fee schedule, billing type, note, clinic, guarantor and super family of the patient shown | |
| Log `PatientCreate` | `Created from Select Patient window.` | `Created from Family Module Add button.` | `Created from Add Family window.` |
| Then | Edit Patient; on Save the image folder is made | Edit Patient; nothing more on Save | |
| Cancelled (`F/FormPatientEdit.cs:2889`) | the `refattach` rows deleted, `SuperFamily` 0, `Patients.Delete` (1769: status Deleted, own guarantor, pending insurance deleted), log `PatientEdit` `Canceled creating new patient. Deleting patient record.` | the same | |

**Operations.** The pre-made row is kept: referrals, image folders and other windows opened from Edit Patient need the number, and a crash leaves only a Deleted row, as today.
- `startPatient` `{From: SelectPatient | FamilyModule, LName, FName, Birthdate, ClinicNum, PriProv, JoinPatNum}`: permission `PatientEdit`; makes the row, note and log line. For
  the Family module it copies the family's fields **without the e-mail address** and sets the guarantor and super family **at once**, while the status is still Deleted. That is
  the fix of bugs 3 and 4, in the program since 2026-12-22: Edit Patient then knows the family (its copies, default relationships and HL7 message name the right guarantor), and lists hide a Deleted row.
- `savePatientEdit` with `IsNew`.
- `cancelNewPatient`: refused 409 `not_new` unless the row is Deleted and `startPatient` made it and nothing saved it; does the Cancelled row.
- `createPatient` stays for callers with everything at hand (website, 834, HL7, eForms), changed as 5.2 says.

**From insurance.** The program does not make a patient for a subscriber: the subscriber is chosen from the family (`F/FormSubscriberSelect.cs`), except the eForm's Add (3.12)
and 834. The service's "Non-patient subscriber" (200 with the existing person) is its own, for the website. **From the CRM's contact.** Already the API's:
`createCommContactPatient` (`B/Api/Comm/CommClient.cs:217`). It writes `patient` through `openpms_core::od::create_patient`, a second insert beside `createPatient`: no birth date log
line, no phone index, no patient note, no HL7, the practice's billing type and not the clinic's (it does queue the HIE export). Both must use one function when this area moves.
**From web forms.** The intake (`createPatientMeIntakeNewPatient`) already calls `createPatient` inside the service, with duplicates allowed (`crates/api/src/internal.rs:49`).

### 4.3 Family module, Delete (`MM/ControlFamily.cs:1437`) → `deletePatient`

`PatientEdit`. Refused while the patient has any of these, all listed in one message, "You cannot delete this patient without first deleting the following data:" and a line for
each, in this order (`Patients.GetDeleteBlockers`): Procedures; Appointments; Claims; Adjustments; Payments (splits); Procedures attached to claims (claimprocs); Commlog entries; Payment plans; Insurance plans
(`patplan`, or subscriber of a family's `inssub`); Referrals; Medications; Attached Super Family (is its head); Sheets; `eForms: <n>` (any status); `Images: <n>` (documents that are in no mount, and mounts); Repeating Charges; Credit Cards; Registration Keys; Perio
Chart; Attached Clones; Discount Plan; Allergies; Problems (inactive too). A guarantor with other members: "You cannot delete the guarantor if there are other family members. You
would have to make a different family member the guarantor first." Then "Delete Patient?". Writes (`Patients.DeleteFromFamily`): popups moved (3.7, before the super family is cleared); `patient`: status
Deleted, `ChartNumber` "", `ClinicNum` 0, `FeeSched` 0, `Guarantor` self, `SuperFamily` 0; the patient's `inspending` rows deleted (not those where the patient is only the subscriber); recalls (`From` "Family Module"); log `PatientEdit` `Patient deleted`. Not checked, so
left as they are: tasks, recalls. The API answers 409 `in_use` with the kinds that stop it, as the program lists them.

### 4.4 Family module, Set as Guarantor (`MM/ControlFamily.cs:1600`; `Patients.ChangeGuarantorToCur` 2402) → `setPatientGuarantor`

`PatientEdit`, before any question (as every command of 4.4 to 4.7; `DI/Patients.FamilyCommands.cs`). "Patient is already the guarantor.  Please select a different family member."; "Make the selected patient the guarantor?". In order: when the old guarantor heads
the super family, every member's `SuperFamily` becomes the new one's number; `FamFinUrgNote` moved from the old guarantor to the new; `patientnote.FamFinancial` the same;
`Guarantor` of every member, all statuses. Log `PatientEdit`, on the patient: `Patient made the guarantor of the family. The previous guarantor was patient #<n>.` The stored aging stays on the old guarantor's row until aging runs (section 9, 16).

### 4.5 Family module, Move (`MM/ControlFamily.cs:1616`, `MovePats` 3137; `Patients.CombineGuarantors` 2439) → `movePatient`

`PatientEdit`. The questions, all the client's:

| Case | Rule and words |
|---|---|
| Guarantor who heads a super family of more than one | "You cannot move the head of a super family. If you wish to move the super family head, you must first remove all other super family members." |
| Guarantor with other members | allowed only when every other member was merged away (a merge link from them): "You cannot move the guarantor.  If you wish to move the guarantor, you must make another family member the guarantor first." |
| Guarantor alone, or with merged members only | "Moving the guarantor will cause two families to be combined.  The financial notes for both families will be combined and may need to be edited.  Do you wish to continue?" |
| Not the guarantor | "Preparing to move family member. Financial notes will not be transferred. Popups will be copied. Proceed to next step?", then "Create new family instead of moving to an existing family?" |
| Guarantor sent to collections (a `tsitranslog` of the family) | "The guarantor of this family has been sent to TSI for a past due balance. ... Continue with the move?" |

Writes:
- **Not the guarantor, new family**: `CopyForMovingFamilyMember`; `Guarantor` = self (super family kept); with `SuperFamNewPatAddIns`, the super family guarantor's primary plan
  offered to the family (M-F, 8); log `PatientEdit` `Patient moved from family of '<old guarantor number>' to new family.`
- **Not the guarantor, existing family** (nothing when it is the same family): `CopyForMovingFamilyMember`; when the super family differs and there was one,
  `CopyForMovingSuperFamily`; `Guarantor`, `SuperFamily` of the new family; log `Patient moved from family of '<old guarantor number>' to existing family of '<new>'`.
- **The guarantor** (nothing when it is the same family: joining it to itself would erase its notes, bug 32): merged members' `Guarantor` and `SuperFamily`; `CopyForMovingSuperFamily` when it differs; the patient's; then the notes joined: `FamFinUrgNote` = the new
  guarantor's + the mover's, no separator, written to the guarantor only (bug 16); the mover's cleared; the guarantor's `FamFinancial` = its own + the mover's, the mover's cleared. Log, on
  the guarantor and on each merged member: the line of the existing family.

Request `{Guarantor: number or null, ConfirmedCollections: true, AddSuperFamilyInsurance: bool}`. Refusals: `super_family_head`, `guarantor_has_family`, `same_family` (200,
nothing written), `sent_to_collections` without the confirmation.

### 4.6 Super families (`MM/ControlFamily.cs:2093-2230`)

| Button | Permission | Writes and log (`PatientEdit`, with the program's record reference as the number) |
|---|---|---|
| Add, no super family yet | `PatientEdit` | `SuperFamily` = the family's guarantor and `HasSuperBilling` 1 for the family (`AssignToSuperfamily` 4317). `Patient added to superfamily. Previous superfamily guarantor: none, and current superfamily guarantor: <patient reference>.` |
| Add another family | `PatientEdit`; "That patient is already part of this superfamily." | the selected patient's family assigned. `Patient added to superfamily. Previous superfamily guarantor: <ref>, and current superfamily guarantor: <ref>.` Then the insurance offer |
| ... whose guarantor heads another super family of several families | asks Yes, No or Cancel ("You are about to move the head of another super family.  Would you like to move all members of that super family to this super family?" and three explaining lines) | Yes: `MoveSuperFamily` (all its members; `HasSuperBilling` as it was), the line of Add another family on each member, insurance offered per family. No: a line `Patient removed from superfamily. Previous superfamily guarantor: <ref>. Superfamily Disbanded.` for each member but the selected, popups to Family level (bug 10), `DisbandSuperFamily`, then as above |
| Remove | `PatientEdit`, no question. "You cannot delete the head of a super family." | the family's popups copied once (bug 15); each member's `SuperFamily` 0; `Patient removed from superfamily. Previous superfamily guarantor: <ref>.` |
| Disband | `SuperFamilyDisband` and `PatientEdit`; "Would you like to disband and remove all members in the super family of <name>?" | popups to Family level; the "Superfamily Disbanded." line per member; `SuperFamily` 0; `SuperFamilyDisband`: `The super family for <ref> was disbanded.` |

→ `addToSuperFamily` `{PatNum, WhenHeadOfAnother: MoveAll | Disband, AddInsurance}` (409 `heads_super_family` without the choice), `removeFromSuperFamily`,
`disbandSuperFamily`. The program's texts stay; the record references are the API's record names.

### 4.7 Clones (`F/FormCloneAdd.cs:237`; `Patients.CreateCloneAndSynch` 657, `SynchClonesWithPatient` 723)

`PatientEdit`. **Add** → `createPatientClone` `{PriProv, ClinicNum, SpecialtyDefNum}`: a patient with the master's names in capitals and birth date, the chosen provider (0: the
practice's) and clinic; log `PatientCreate` `Created from Family Module Clones Add button.`, and at the end `PatientEdit` `Patient added as a clone of patient #<n>.`, both on the clone; the link; with `CloneCreateSuperFamily`: own guarantor, super billing, in the
master's super family (made first for the master's family when there is none), else the master's guarantor and super family; the synchronisation; then the specialty `deflink`.
**Synchronise** → `syncPatientClones`: the selected patient's demographics to every other clone of the group and the original: names (capitals for clones, first letter for the
original), title, preferred name, middle initial, birth date, responsible party, status, gender, language, SSN, position, address, county, address note, phones,
`TxtMsgOk`, never the e-mail address (bug 5), billing type, fee schedule, credit type, Medicaid ID, medical urgent note; log: billing type line, preferred name and clinic with
`From clone synch with patient #<n>.`, and, on each chart where anything changed, `PatientEdit` `Demographics and insurance plans synchronized from patient #<n> of the same clone group.`; then coverage: extra `patplan` rows dropped, missing added, others' ordinal, pending, relationship and ID copied, a plan with a claim dated
today left ("Insurance Plans do not match.  Due to a claim with today's date we cannot sync the plans, ..."), log `PatPlanCreate` patient 0
`One or more PatPlans created via Sync Clone tool.`, estimates, `HasIns`. The answer is the text the window shows ("No changes were made, data already in sync." when empty). No
recalls follow a status copied here. **Break** → `breakPatientClones`: a clone's own link, or all links of the original; log on the patient selected: `Patient is no longer a clone of patient #<n>.` or
`Patient no longer has clones. They were patient #<n>, patient #<n>.` Coverage and estimates are M-F's and M-B's, so clones
move **after** M-F.

### 4.8 Add Family (`Frm/FrmPatientAddAll.xaml.cs:2548`) → `addFamily`

Checks in order: "Please fix data entry errors first."; e-mail addresses among the members ("Patients 1 and 2 have the same e-mail address. Each patient must have a different
e-mail address, or none."), then each against every chart (4.1 check 8); "Guarantor name must be entered."; "Valid clinic must be selected."; "Subscriber must have name
entered."; "Subscriber, Subscriber ID, and Carrier are all required fields if adding insurance."; "Insurance information has been filled in, but has not been assigned to any
patients." (and for 2); "Insurance information 1 has been filled in, but has been assigned to a patient with no name." (and 2); the clinic rule (4.1 check 14); "Primary provider
must be set." (only with the preference); required fields; per member "Patient '<LName, FName>' may already exist. Continue anyway?". Writes, per member with both names (the
first is the guarantor): `patient` (shared address and note; own names, gender, position (Child for 3 to 5), birth date, providers, SSN without dashes, e-mail, wireless phone,
`TxtMsgOk`, status, billing type, clinic), `ehrpatient`, image folder, log `Created from Add Family window.`, the guarantor's `Guarantor`, the commlog of the window given its
patient, the referral (`refattach`, `Referred From ...`). Then for each plan: carrier found by name and phone or made, employer, `insplan` with default benefits when no plan was
picked, `inssub`; `patplan` per checked member with ordinal and relationship rules (3100-3260), `HasIns`; log `PatPlanCreate` guarantor
`Multiple PatPlans created when adding multiple patients.`; `RequiredFields` line; HL7 A04 and `hiequeue` per member. `addFamily`
`{Shared, Members[1..5], ReferralNum, CommlogNum, Insurance[0..2], DuplicateOk, SavedWithRequiredFieldsMissing}`. With insurance it needs M-F's rules, so it comes with M-F; until
then the members through the API and the insurance after it (section 8).

### 4.9 Other saves

| Window | Tables | Operation |
|---|---|---|
| Medical (`F/FormMedical.cs:1345`) | `patient` (3 columns), `patientnote` (3), `ehrmeasureevent` | M-G's save; until then `updatePatient` with these columns, `updatePatientNote`, then its own |
| Edit Referral | `referral`, `referralcliniclink`, `commlog` | `createReferral`, `updateReferral` with `ClinicNums` and `CommlogNums` |
| Merge Referrals | 3.8 | `mergeReferrals` |
| Combine Employers | 3.9 | `combineEmployers` `{EmployerNums}`, the first stays |
| Popup changed | two rows | `updatePopup` |
| Sheet and eForm import | many areas | M-H's operation. Until then: checks first (e-mail too), `importPatientForm` for this area's part (`patient`, family address, `patientnote`, `patfield`, `refattach`) with `Source`, then insurance and clinical rows |
| Reactivation status for several | `reactivation` | `setReactivationStatus` `{PatNums, ReactivationStatus}`: makes missing rows |

## 5. Operations

**The specification at `b6429d1` is what is served; where this section differs, it is right.** The differences that matter to the program: the tools for many patients (`movePatientsToProvider`,
`movePatientsToClinic`, `reassignPrimaryProviders`, `reformatPhoneNumbers`, `rebuildPatientPhoneIndex`) are calls that answer when they are done, not jobs with progress, so the program sends one for each
provider or clinic, and Reassign one for each 25 patients; `setPatientStatuses` changes one patient after the other and answers those refused, with a code; `addToSuperFamily` and `movePatient` add no insurance; `updatePopup` never
changes the entry date, as no update of the program does; `reassignPrimaryProviders` takes the patients shown (`Patients`, since `7c43fd0`), 25 in a call of the program; `setOrthoChartLock` knows `User`, `Free`, `SameUserTakeover` and `LocalSwitch`; `setPatientTextingOk` is `updatePatient` with `TxtMsgOk`;
`importPatientForm`, `importHl7Patient`, `runPatientsMaintenanceCheck` and `logPatientFieldView` came with `682c7be` (7.1), as did `updatePatient`'s `Source` `Ins834` and `WhenEmailTaken` for an 834 file.

S served, N specified but not served, X missing. "Change" says what the specification or the service must change; **the program is right** unless a bug of section 9 is named.

### 5.1 Permissions that do not fit

- `PatientCreate`, `PatientFieldEdit`, `EmployerCreate` have no line in the security tree (`UserControlSecurityTree.cs`); a user group holds them only when an administrator
  pressed Set All after they existed. The program checks the first only for an eForm's Add (`Frm/FrmEFormPatientAdd.xaml.cs:44`), the other two never: they are the types of log
  lines. `createPatient`: `PatientEdit` or `PatientCreate`. Patient fields: any signed-in user (`[]`). Employers: `[]`. `createCommContactPatient` has the same problem today
  (`CrmSession.CanCreatePatient`): question 1.
- `refattaches` update: `RefAttachAdd` in the specification, and in the program since 2026-12-22 (owner; [inventory-answers.md](inventory-answers.md), A3): staff without the permission can look at
  an attachment, not change it.
- `popups`: create `[]`; update: `PopupEdit` **or the popup's own user**.
- `payortypes`, `questions`, `formpats`: the program checks nothing in the window, but the modules that open them need their module's permission: use
  `[FamilyModule, ChartModule]` and `[ChartModule, AccountModule]`, not `PatientEdit`.
- `ehrpatients` update: `PatientEdit` is right for Edit Patient; `VacShareOk` from the vaccines window needs `ChartModule`.
- `patientnotes` update: `PatientEdit` in the specification. The program checks nothing for the notes of the Account and Chart modules. Use by field: `Treatment`, `Medical`,
  `Service`, `MedicalComp`: `ChartModule` or `PatientEdit`; `FamFinancial`, orthodontic overrides: `AccountModule` or `PatientEdit`; the rest `PatientEdit`.
- `patient` columns outside Edit Patient: `ApptModNote`, `PlannedIsDone`: `AppointmentsModule` or `ChartModule`; `FamFinUrgNote`, `BillingCycleDay`: `AccountModule`;
  `SmokingSnoMed`, `Premed`, `MedUrgNote`, `PreferContactConfidential`: `ChartModule`; a status set by an appointment: `AppointmentsModule`. `PatientEdit` covers all. A caller
  sending only its own columns must not need `PatientEdit`.
- `setPatientGuarantor`, `movePatient`, super families, clones: `PatientEdit`, which every other family change needs, in the program too since 2026-12-22 (question 2;
  [inventory-answers.md](inventory-answers.md), A1): staff who may use the module but not edit patients are refused.

### 5.2 `createPatient` and `updatePatient` as served

| # | The service (`routes/core/patients.rs`) | The program | Change |
|---|---|---|---|
| 1 | `FAMILY_GROUPS` (465-471): copies are inferred when all members had the same values | the boxes' state, as staff left them; the defaults come from the same comparison | `updatePatient` keeps copying, as served: its published description promises it, and the website changes a patient's address and phones through it. Edit Patient saves through `savePatientEdit`, never `updatePatient`: it copies only what `SameForFamily` names. The program's other saves (section 7) need an optional `SameForFamily` on `updatePatient` too: left out, as today; an empty list, nothing is copied |
| 2 | the phone group holds `Email` and lacks `TxtMsgOk` | never the e-mail; `TxtMsgOk` with the phones | **a fault today**: a family without addresses (all empty, so "the same") gets one on a member: the copy to the next covered member hits the unique key, that member's whole update fails (address and phones sent with it too), and only a warning is logged |
| 3 | only changed columns copied | every column of the group | as the program |
| 4 | the billing copy needs only `PatPriProvEdit` for `PriProv` | the same, and only when a member's differs (same result) | none |
| 5 | `PriProv` always needs `PatPriProvEdit` | only when the patient already has a provider | as the program |
| 6 | address log: no `clinic` line; status by its API name (`NonPatient`) | the clinic line after the preferred name; the description (`Non-patient`) | fix both |
| 7 | birth date as `M/d/yyyy` | the computer's short date | keep; the same in the US |
| 8 | not checked: chart number, county, site, Canada, merged patient, orientation | 4.1 checks 7, 9 to 13 | in `savePatientEdit`; `updatePatient` checks the ones whose field is sent |
| 9 | not written: the patient's referral, HL7 ADT | steps 12, 14 | in `savePatientEdit`, and in `updatePatient` when name, address, SSN, phone or e-mail changed |
| 10 | `Guarantor` and `SuperFamily` may be changed | only through moves, with popups, notes and logs | remove both from `PatientUpdate`; `Guarantor` stays in create |
| 11 | a patient's `SmokingSnoMed`, `TrophyFolder` cannot be written | 3.1 | add them |
| 12 | create: billing type from the practice only | the clinic's preference first (`ClinicPrefs.GetPrefValue`) | fix |
| 13 | create: `PriProv` defaulted always | stays 0 with `PriProvDefaultToSelectProv` | default only for callers that are not the program (`startPatient` has its own) |
| 14 | create: 409 `duplicate_patient` on the same name and birth date, not to be overridden but by the service itself | a question, and also when either birth date is missing | `DuplicateOk`; the wider rule in `savePatientEdit` and `addFamily` |
| 15 | create: log `Created from the API.` | names the place | `Source` (a list: SelectPatient, FamilyModule, Hl7, Ins834, EForm, Clone, Api) mapped to the program's texts |
| 16 | create: makes the note, not `custreference`; trims names | no trimming in Edit Patient; first letter raised in `CreateNewPatient` | none; `custreference` is dead |
| 17 | create: cannot use a given number | HL7 (eCW) and maintenance insert with one | not in the operation: `importHl7Patient` and the maintenance check do it inside the API |
| 18 | HIE queue, recalls, phone index, e-mail rule, archived permission, masked SSN and birth date | the same | none. With `PatientDOBView` missing the program still saves the other fields: the client must leave `Birthdate` out |
| 19 | `email_taken`: "Another chart already holds this email" | 4.1 check 8's text, naming the patient | the reference in the answer; the program words it |
| 20 | `updatePatientNote`: no log, `FamFinancial` not writable (right) | | add `Consent`; `setPatientNoteFamilyFinancial` to be served |

### 5.3 The list

| Operation | State | Notes |
|---|---|---|
| `listPatients`, `getPatient`, `getPatientFamily`, `listPatientNotes`, `getPatientNote` | S | |
| `updatePatientNote` | S | permissions by field; `Consent` |
| `mergePatients`, `getPatientCommOptOuts`, `updatePatientCommOptOuts` | S | routed |
| `createPatient`, `updatePatient` | S, wrong | 5.2 |
| `createCommContactPatient`, intake | S | one insert function with `createPatient` |
| `listReferrals`, `getReferral`, `listRefAttachs`, `getRefAttach` | S | |
| `createReferral` | S, short | log line `ReferralAdd`, signal `Referral`, `ClinicNums`, `CommlogNums`, phone rule, "same name" as 409 `duplicate_referral` with an override |
| `createRefAttach` | S, short | custom type logs `Referred (custom) <...>`, not `Referred To` |
| `searchPatients` (a read by POST, with what is typed in its body), `getFamilyModule` | N | reads; Select Patient's search takes its sort column and direction ([patient-select-sort.md](patient-select-sort.md)) |
| `deletePatient` | N | its checks: the 21 of 4.3, not six |
| `setPatientGuarantor`, `movePatient` | N, short | 4.4, 4.5: super family, popups, notes, merged members, confirmation |
| `setPatientNoteFamilyFinancial` | N | |
| `createPatField`, `updatePatField`, `deletePatField` | N | values as stored (3.3); 409 for a second row of a field; an empty value is a delete. `Context` in the query says that the program itself writes the field: `FormImport` (the import of a filled form) or `CareCredit` (CareCredit's own fields); a window sends none |
| `createPatRestriction`, `deletePatRestriction` | N | log line; "exists" answers 200 |
| `createPatientRace`, `deletePatientRace` | N | replaced by `replacePatientRaces` (PUT, whole list) |
| `createGuardian`, `updateGuardian`, `deleteGuardian` | N | for the website; the program sends the list in `savePatientEdit` |
| `updateEhrPatient` | N | |
| `createEmployer`, `updateEmployer`, `deleteEmployer` | N | `inseditlog` rows; the specification says names are unique (409): the program does not. Decided: not refused |
| `createPopup`, `updatePopup` | N | 3.7; the entry date never changes, from the pop-up itself either |
| `updateReferral`, `deleteReferral`, `mergeReferrals` | N | 3.8, with the bug fixes |
| `updateRefAttach`, `deleteRefAttach` | N | |
| `createReferralClinicLink`, `deleteReferralClinicLink` | N | not needed: `ClinicNums` on the referral |
| `updateQuestion`, `deleteFormPat`, `createPayorType`, `updatePayorType`, `deletePayorType` | N | 3.10 |
| `createReactivation`, `updateReactivation`, `deleteReactivation` | N | |
| `getPatientEdit`, `savePatientEdit` | X | 4.1 |
| `startPatient`, `cancelNewPatient` | X | 4.2 |
| `addFamily` | X | 4.8 |
| `addToSuperFamily`, `removeFromSuperFamily`, `disbandSuperFamily` | X | 4.6 |
| `createPatientClone`, `syncPatientClones`, `breakPatientClones` | X | 4.7 |
| `setPatientStatus` `{PatStatus, Reason, DeleteFutureAppointments}` | X | 3.1.3: `Reason` is one of the table's rows; the API has the words. Checks 13, 15, and the e-mail rule |
| `setPatientStatuses` `{PatNums, PatStatus, StatusBefore}` | X | the status tool: all checks first (e-mail rule per patient, merged), then all, or a list of those refused and nothing written |
| `setFamilyBillingType` `{Guarantor, BillingType, Reason}` | X | A/R Manager |
| `setPatientTextingOk` | X, optional | or `updatePatient` with `TxtMsgOk`; needs `PatientEdit` |
| `getOrthoChartLock`, `setOrthoChartLock` | X | 3.2. A read that writes nothing; set `{Holder: Me, Free, SameUserTakeover, LocalSwitch}`; must answer in a few milliseconds |
| `replacePatientRaces` | X | |
| `moveRefAttach` `{Direction, ProcNum}` | X | swaps two rows in one call |
| `combineEmployers`, `findOrCreateEmployer` `{EmpName}` | X | used by insurance (M-F) too |
| `setReactivationStatus` | X | 4.9 |
| `restrictFamilySchedules` `{Guarantors}` | X | A/R Manager; answers the patients restricted |
| `movePatientsToProvider` `{From[], To, Kind: Primary or Secondary}`, `reassignPrimaryProviders` `{Preview or Run, PatNums}`, `movePatientsToClinic` | X | jobs with progress; each group with its log lines finished before a cancel takes effect |
| `reformatPhoneNumbers`, `rebuildPatientPhoneIndex` | X | jobs with progress. The first also writes `carrier` (M-F) |
| `importPatientForm`, `importHl7Patient`, `import834Member` | X | 3.12; rules stay as they are, checks first |
| `setPaySimpleCustomer`, `deletePaySimpleCustomer` | X | 3.6 |
| `runPatientsMaintenanceCheck` | X | 3.13 |

Specified for this area: 81 operations (their list and get included; opt-outs and tax addresses not); served 15 of them (2 wrong, 2 short); 66 not served. Missing: 34. The list
and get of each table above come with its writes.

## 6. Generic or by hand

Generic layer (create, update, delete with If-Match, idempotent create):

| Table | Permission (create / update / delete) | Required | In-use check | Log | Signal |
|---|---|---|---|---|---|
| `payortype` | `FamilyModule` or `ChartModule` | `PatNum`, `DateStart`, `SopCode`; one per `DateStart` (hook, 409 `duplicate`) | none | none | none |
| `question` | - / `ChartModule` or `AccountModule` / - | | | none | none |
| `formpat` | - / - / the same | | none; deletes `question` rows (hook) | none | none |
| `reactivation` | `[]` | `PatNum` | none | none | none |
| `employer` | `[]` | `EmpName` not blank | `patient.EmployerNum`, `insplan.EmployerNum` | create: `EmployerCreate` text 3.9; `inseditlog` all three (hook) | `Employers` |
| `ehrpatient` | - / `PatientEdit` or `ChartModule` / - | | | none | none |
| `patfield` | `[]` | `PatNum`, `FieldName`, `FieldValue`; one per patient and field (hook) | none | update, delete: 3.3 | none |
| `patrestriction` | `PatientApptRestrict` | `PatNum`, type | none | 3.4 | none |
| `patientrace` | `PatientEdit`, replace the list by `CdcrecCode` | | | none | none |

By hand: `patient`, `patientnote`, `guardian` (within saves), `patientlink`, `popup`, `referral` with `referralcliniclink`, `refattach`, `phonenumber`. The generic layer must
send `patient.updated` (or the table's own event with the patient) for every one of these, as the module on another screen shows them.

## 7. Program side

Built as below, with these differences ([port note](../port-notes/MA-ROUTE-PAT.md)):

- **Edit Patient reads `getPatientEdit` when it saves, not when it opens.** The window reads the database itself for now, so its own old rows say what it loaded: each part it changed is compared with what the API has, a part changed
  elsewhere is refused with the field's name, and any other change elsewhere is kept. Opening the window never waits for the API.
- `Patients.Update` and `PatientNotes.Update` do the same: only the changed columns are compared and sent.
- The tables are described with the others, in `Generated/ApiRowTables.g.cs`; the namespace is `OpenPmsDentalBusiness.Api.PatientsArea`, since `Patients` is a class.
- An import without an operation runs inside `PatientCalls.KeepDirect`, which must be gone before the area is switched on.

- **Area**: `ApiArea.Patients`, outside `AreasInThisBuild` until every operation the program calls is served.
- **Routing in the business classes** (as `docs/specs/api-rows.md` section 4): `PatFields`, `PatRestrictions`, `EhrPatients`, `Employers`, `PayorTypes`, `Questions`, `FormPats`,
  `Reactivations`, `RefAttaches` (with `ApiRows`); `Referrals`, `Popups`, `PatientNotes`, `PatientLinks` (typed). `Patients.Update(new, old)` routes to `updatePatient` with the
  columns that differ, as it already compares, and an empty `SameForFamily` (5.2, row 1), as the program's update copies nothing: that alone moves some thirty callers (3.1). It must refuse, in the routed case, a change of `Guarantor`, `SuperFamily`, `HasIns` or
  an aging column, so a forgotten caller shows in a test. `Patients.Insert`, `Delete` throw when routed (as `CommOptOuts.Upsert` does): their callers get operations of their own.
- **`PatientNotes.Update(note, old, guarantor)` can be routed as it is**: it knows which fields changed (bug 1).
- **Reads that write** must stop doing so: `PatientNotes.Refresh`, `GetUserNumOrthoLocked`, `EhrPatients.Refresh`, `AccountModules.GetPatientTable` (`EstBalance`),
  `ImageStore.GetPatientFolder` (`ImageFolder`), the two bridges.
- **Windows that change:**

| Window | Change |
|---|---|
| `F/FormPatientEdit.cs` | loads `getPatientEdit` for its ETag; keeps relationships itself (`Frm/FrmGuardianEdit.xaml.cs` returns its row, no longer writes); the appointments' question after the API asks for it; no `Patients.*` write on Cancel but `cancelNewPatient`; the opt-outs inside the save (`CommOptOutEdit` is no longer called) |
| `MM/ControlFamily.cs` | Add: `startPatient`, no second update; Delete, Set as Guarantor, Move, the super family and clone buttons: one call each, the questions before it |
| `Frm/FrmPatientSelect.xaml.cs`, `Frm/FrmPatientAddAll.xaml.cs` | `startPatient`; `addFamily` |
| `F/FormPatientStatusTool.cs` | `setPatientStatuses`; shows those refused |
| `Frm/FrmReferralEdit.xaml.cs`, `Frm/FrmReferralsPatient.xaml.cs` | one save; `moveRefAttach` |
| `F/FormProviderSetup.cs`, `F/FormClinics.cs`, `F/FormTelephone.cs`, the two Preferences pages | start a job and follow it |
| `F/FormApptsOther.cs`, `MM/ControlAppt.cs`, `F/FormApptEdit.cs`, `DI/Automations.cs` | `setPatientStatus` |

- **Someone else's change.** Edit Patient now stays open beside the program (`OpenPmsDental/Logic/BesideProgramWindows.cs:134`), so the chart changes under it more often than
  before. On 412: read again; when no field the window changed was changed elsewhere, send again without asking; else show which fields and reload. The aging columns,
  `EstBalance`, `HasIns`, `DateTStamp` and `ImageFolder` must not be part of the ETag of `getPatientEdit`, or every aging run would refuse a save.
- **Caches and signals.** `Referrals` and `Employers` are cached: the API sends `Referral` and `Employers` on every write (today only some, bug 11). The patient has no signal;
  `patient.updated` and `patientnote.updated` should refresh the modules that show the patient, through `B/Api/ApiEventRefresh.cs` (it has nothing for patients today). After its
  own save the program refreshes the referral cache as now.
- **On a timer or without a click:** the orthodontic lock (4 s); `FamFinUrgNote`, `FamFinancial` and `Treatment` when the program loses the focus
  (`MM/FormOpenDental.cs:7333-7346`, `MM/FormOpenDentalModuleWindows.cs:421-429`): these must not wait on the API on the screen's thread, and a refusal must keep the text; the
  HL7 service; the Paperless Technology file watcher; the pending CareCredit answers.
- **The API away:** Edit Patient opens for reading and Save says so, with nothing lost; adding a patient is unavailable; the notes of the Account and Chart modules keep the typed
  text and say it is not saved; the orthodontic chart opens read only.
- **Raw SQL of these tables outside their classes:** `DI/Counties.cs:77`, `DI/Defs.cs:618`, `DI/Procedures.cs:1797,1802,2185`, `B/Db Multi Table/Ledgers.cs:108,125`,
  `DI/DatabaseMaintenances.cs` (3.13), `DI/Employers.cs:293` (`patient`), `DI/Patients.cs` (`patientnote`, `carrier`).
- **The plug-in example** (`PluginExample/FormPatientEditP.cs:27`) calls `Patients.Update`; it follows the routing.

### 7.1 Imports, maintenance and masked numbers (MA-ROUTE-ROWS, 2026-12-23)

Built against `682c7be`, in `Api/Patients/PatientImports.cs`, switched off with the area; the image folder, the family's note and the order of referrals against `720d4db`, in `PatientSaves.cs` and `ReferralSaves.cs`.

- **A filled form** (`importPatientForm`). The import window sends one save for the patient, the patient fields, the referral source, the address of the family and the emergency contact, after the insurance and the pending insurance. The
  vital signs and the medical history go with it (`Health`, since `7c43fd0`) once the chart area is on; else the program saves them after it. The patient is read just before: a field someone else changed since the window opened is refused with its name, one that is stored already is not sent. A medical history sheet sends its emergency contact alone,
  before anything else is written. The operation writes the line of these fields and of the window's other rows, sent as `OtherChanges`; the window writes a line only of what it saves after it. The mark that the form was imported stays the window's
  until images and forms have moved: then the window's last call, after all other saves, is `importPatientForm` with `IsImported` alone, for a sheet and for an eForm, also when nothing else was left to save. The API
  writes the Audit Trail's entry and answers the mark with the list of the patient's forms ([READS-IMAGES](../port-notes/READS-IMAGES.md), 7.1), so the mark never stands beside a half imported form.
- **Refused after the insurance was imported**, the window stays open and the next Import leaves the insurance out. A lost answer is sent again with its key, so a referral source is not attached twice.
- **An eForm's auto import** sends `EFormAuto` with the referral source it found; a taken e-mail address is left out by the API (`IsEmailLeftOut`) and listed as before. A refusal is listed with what was not imported, since the form is saved by then.
- **Database Maintenance** (`runPatientsMaintenanceCheck`): the fix of each check that writes patients. A check, and a breakdown that only reads, stay the program's. A check the API cannot run answers with a line that says so, as the claims' checks do.
- **Masked numbers** (`logPatientFieldView`): the line is written before the number is shown, on both paths, so nothing is seen without it. The API names the number as the practice's country does (`c4193ac`). The program has more places since every screen masks them ([PII-MASK](private-fields-on-screens.md#5-with-the-openpms-api)): the API must accept each before it is sent.
- **Clones** (`c4193ac`): `createPatientClone` and `syncPatientClones` copy the insurance coverage with the demographics; the program sends nothing after them, and shows the coverage's lines of the answer.
- **The image folder** (`ensurePatientImageFolder`, `720d4db`): the first use of a chart without one asks the API for its name, before a folder is made on the disk, since another computer may have named it. The name is one folder's, or it is refused.
  While the API is away such a chart's images cannot be used. A window that holds an older copy of the patient does not count the name as its own change.
- **The family's financial note** goes with the `ETag` of the note read; the program reads again when another part of the note was changed in between. **Up and Down** in the list of one procedure's referrals send its `ProcNum`.
- **HL7 messages are not taken by the program** once the area is on ([HL7-GUARD](../port-notes/HL7-GUARD.md)); the API takes them itself ([api-hl7.md](api-hl7.md)). And the 834 import goes with insurance setup (`importInsPlanMember`).

## 8. Ties to other areas

| Tie | Until the other area has moved |
|---|---|
| Edit Patient, Deceased: appointments deleted (M-D) | the API answers 409 `future_appointments`; after Yes the save goes with `DeleteFutureAppointments`; the program deletes the appointments it still owns **after** the 200, and says which were not deleted. With M-D served, the API does it first |
| Recalls (moved) | inside the operation; `Patients.UpdateRecalls` no longer called for routed saves |
| `deflink` specialty, `county`, `site`, ZIP codes (M-A) | the API writes `deflink` rows of type Patient from the first day; M-A must leave that type to this area |
| `patfielddef`, `patfieldpickitem` (M-A) | renames write `patfield` and eForm links: M-A's `updatePatFieldDef`, `updatePatFieldPickItem` and `mergePatFieldPickItems` must do both. Until they are served, the API needs `renamePatFieldValues`; better move M-A's two windows with this area |
| `hl7msg`, `hiequeue` | the API writes `hiequeue` today. HL7 ADT text comes from `MessageConstructor.GenerateADT`: the API needs that port, or the program inserts the message after the answer. Decided: the program does until M-A's HL7 tables move, because the definitions are per practice |
| `patplan`, `inssub`, `insplan`, `benefit`, estimates (M-F, M-B): clones, Add Family's plans, super family insurance, `HasIns` | clones stay the program's until M-F is served, which means `patient` keeps one direct writer: **so this area cannot be switched on before M-F's coverage operations exist**, or clone synchronisation waits as "unavailable". Recommended: switch the two on in one release |
| Statements area: `EstBalance` written on reading the account; aging after family changes | `updateAccountAging` stores `EstBalance` too, and `GetPatientTable` stops writing. `setPatientGuarantor`, `movePatient` and `mergePatients` recompute both families' aging |
| `BillingCycleDay` with a repeating charge (M-J) | `updatePatient` first, then the charge; one operation with M-J |
| `commlog` of a referral, of Add Family, of a reactivation (M-I) | the program writes its commlogs after the answer; `CommlogNums` once M-I is served |
| Medical's save (M-G); sheet and eForm import (M-H) | 4.9 |
| `securitylog` | the API writes the lines above; the unmasking lines are written when the client asks for the value: `logPatientFieldView` `{Field: SSN or Birthdate}`, or, once reads move, the read itself |
| `inseditlog` of employers (M-F) | the API writes it from the first day |
| Website, CRM, intake | one insert function in the service (4.2) |

## 9. Bugs found

Sorted on 2026-12-22 so that no bug is fixed twice: **Fixed** is in the program, and the API builds the same; **Fixed in the API** is a minor fault of a
save the API replaces, left as it is in the program, and the line says what the API does. File positions are those of the code before the fixes.

1. `DI/PatientNotes.cs:57-67`: `Update` writes the whole row from a copy read when the module or window opened. A finance note saved in the Account module puts back an old
   medical summary, emergency contact, treatment note, and `UserNumOrthoLocked`: it can free or re-lock another computer's orthodontic chart. The family's financial note is
   overwritten in the same way by any save of a member's note.
    **Fixed**. `PatientNotes.Update(note, old, guarantor)` is the only update left: it writes the columns that differ from the row as the window read it, and the family's financial note only when it was changed (a difference in line ends alone is no change). Every caller passes the old row. With no guarantor, `Refresh` and `Update` use the patient, so no row for patient 0 is made.
2. `F/FormPatientEdit.cs:2549-2566`: Deceased with Yes deletes the future appointments at once; the save can still stop after that (address check cancelled 2645, DoseSpot 2679,
   every check of `ValidatePatientEdit`, the opt-outs), and the appointments are gone.
    **Fixed**. Yes to the question only remembers the appointments. `Patients.SavePatientEdit` deletes them right after the patient row was saved, so a refused or stopped save keeps them; only those staff were shown, and only while they are still scheduled in the future. The question stays where it was, before the other checks.
3. `MM/ControlFamily.cs:1389`: Add copies the patient's e-mail address to the new member; Save then always refuses it with the unique e-mail message until staff clear the box.
   The owner's rule is phones only.
    **Fixed**. `Patients.GetNewFamilyMember` copies the phones and `TxtMsgOk`, not the e-mail address.
4. `MM/ControlFamily.cs:1379-1430`: the new member has guarantor 0 (then itself) until after Edit Patient closed. So its "same for family" boxes change nobody else; its Defaults
   button finds no existing relationships (family of guarantor 0) and adds the family's a second time (`DI/Patients.cs:5123`); the HL7 A04 names the new patient as guarantor; and
   `PatientNotes.Refresh(…, 0)` inserts a `patientnote` row for patient 0.
    **Fixed**. The new row has the family's guarantor (and super family, when the guarantor has one) from the start, with the status Deleted until Edit Patient saves it; there is no second update after the window.
5. `DI/Patients.cs:1028` (from 657 and 723): a clone gets the master's e-mail address and status, which the unique key refuses. Add Clone and Synchronise fail for a master that
   has an address, the clone already inserted and linked, its demographics and coverage not copied.
    **Fixed**. Clones and the original never get each other's e-mail address: each chart keeps its own. When the copied status brings a chart under the rule and it holds the same address as the patient copied from (an archived clone), its address is cleared and reported. An address that a third patient has still refuses the synchronisation, with the rule's message in a box. The status is still copied.
6. `F/FormSheetImport.cs:3215-3276`, `B/EForms/EFormImport.cs:257`: no e-mail check before saving (the design of 2026-12-05 says there is one). `Patients.Update` throws after
   insurance, patient fields and vital signs were saved, and the rest of the import is lost.
    **Fixed**. The import window checks the e-mail address before it writes anything and shows the rule's message. Auto import of an eForm leaves the address out, imports the rest, tells staff, and adds "E-mail address not imported (it is already on another patient's chart)" to the form's `EFormImport` line.
7. `F/FormPatientStatusTool.cs:149-168`: no e-mail check either. Changing exempt charts to a covered status throws in the loop: those before it are changed, without the log
   lines, which are written after the loop.
    **Fixed**. `Patients.ChangeStatuses`: each patient is checked, saved and logged before the next. Those whose address is taken stay as they are and are listed under "Not changed:" with the rule's message.
8. `Frm/FrmPatientAddAll.xaml.cs:2808, 2839, 2870, 2901, 2932`: one `Patient` object is used for all members and `SecProv` is set only when one is chosen, so a member with none
   gets the previous member's secondary provider.
    **Fixed**. None is 0 for each member (`Providers.GetProvNumAfterNone`).
9. `MM/ControlFamily.cs:2098-2106`: making a super family logs `_patient.SuperFamily` before it was read again, so the line names patient 0 as the super family's guarantor.
    **Fixed** with the commands' permission (inventory-answers A1): the line names the new super family's guarantor (the family's guarantor), never patient 0.
10. `MM/ControlFamily.cs:2145-2168`: a super family disbanded by choosing No keeps its popups at super family level (the Disband button lowers them, 2192), so they no longer show
    for the families. `Popups.MoveForDeletePat` (`DI/Popups.cs:201`) then moves such a popup of a deleted guarantor to patient 0.
    **Fixed**. No lowers the popups of the disbanded super family to Family level, as the Disband button does. Deleting a guarantor who is in no super family moves no popup.
11. `Frm/FrmReferralEdit.xaml.cs:443`, `DI/Referrals.cs:100, 396`, `DI/Patients.cs:5022`: a referral changed, deleted, merged or updated from its patient sends no signal, so
    other computers keep the old or deleted one in lists, and Edit Patient writes the **whole** row from its cache over newer changes. A deleted referral's clinic links stay;
    clearing all clinics of a referral does not remove its links (`DI/ReferralClinicLinks.cs:41`).
    **Fixed** in the program: `Referrals.Update(new, old)` writes the changed columns only (Edit Referral, Edit Patient); a changed referral saved with no clinic selected loses its clinics. **Fixed in the API**, not in the program: every change, delete and merge of a referral sends the signal `Referral` (Edit Patient's only when a column changed), and a delete removes the referral's `referralcliniclink` rows.
12. `DI/Referrals.cs:396-430`: merging leaves `claim.OrderingReferralNum`, `procedurelog.OrderingReferralNum` and the merged referral's commlogs pointing at a row that is gone.
    `Claims.IsReferralAttached` (`DI/Claims.cs:582`) looks only at `OrderingReferralNum`, so a referral that is a claim's `ReferringProv` can be deleted and the claim keeps its
    number.
    **Fixed**. The merge moves `claim.ReferringProv`, `claim.OrderingReferralNum`, `procedurelog.OrderingReferralNum` and `commlog.ReferralNum`; a claim's `ReferringProv` stops a delete ("Cannot delete Referral because it is attached to claims"). With the claims area routed, `claim.OrderingReferralNum` is **Fixed in the API**, not in the program: `reassignClaimReferences` of the kind `Referral` must move both `ReferringProv` and `OrderingReferralNum`, and `mergeReferrals` the other two.
13. `F/FormPatientEdit.cs:2190-2194`: a relationship changed or deleted by double-click does not set `_hasGuardiansChanged`, so Cancel does not undo it.
    **Fixed**. A relationship changed or deleted is put back by Cancel, as an added one is.
14. `Frm/FrmRefAttachEdit.xaml.cs:211`: the provider of a "from" or custom referral is stored as -1; every other path stores 0. The window also saves without a permission or a
    log line.
    **Fixed** in the program: 0 for "from" and custom (`RefAttaches.GetProvNumToStore`). The permission and the log line: **Fixed** with inventory-answers A3 (3.8); the line for a changed referral, written before when it was picked, is written when the window is saved. Rows already stored with -1 mean no provider.
15. `DI/Popups.cs:146-190` from `MM/ControlFamily.cs:2216`: removing a family from a super family copies each super family popup once per member at Family level, so a family of
    three sees it three times. Reading deleted popups (`GetDeletedForFamily`, 71): the `OR` is not in brackets, so for a patient in a super family every archived version of the
    own family's popups is listed too.
    **Fixed**. `Popups.CopyForFamilyLeavingSuperFamily`: each popup of the rest of the super family is copied once, to the family's guarantor at Family level; each of the family's own is copied to the old head and the original becomes Family level. One patient who moves alone is copied as before. The deleted list's `OR` is in brackets.
16. `DI/Patients.cs:2449`: after two families are combined every member holds the joined urgent note, not only the guarantor; it comes back when a member becomes a guarantor of
    their own. The question also says the address notes will be combined; nothing does it. Neither this move, Set as Guarantor nor moving a whole super family writes a log line,
    and the stored aging stays with the old guarantor.
    **Fixed** in the program: only the guarantor holds the joined urgent note, and the question no longer says that address notes are combined (they are not). **Fixed in the API**, not in the program: `setPatientGuarantor` and `movePatient` recompute both families' stored aging in the same call (section 8). The log lines: **Fixed** with question 2 (4.4 to 4.6).
17. `F/FormApptEdit.cs:2799-2806`, `MM/ControlAppt.cs:616-623`: a deleted patient becomes Archived without a log line or permission; the first writes every column that differs
    from the window's older copy.
    **Fixed** in the program: only the status is written, against the row in the database (`Patients.ArchiveDeletedPatient`). **Fixed in the API**, not in the program: the status set by an appointment writes the `PatientEdit` line `Patient status changed from Deleted to Archived because an appointment was made for the patient.` No permission is asked: nobody chooses it.
18. `F/FormRecallList.cs:1172`: after reactivation letters or e-mail, the status of a patient who has no `reactivation` row yet is set on row 0: nothing is saved. Set Status on
    the same list inserts the row.
    **Fixed**. `Reactivations.SetStatus` uses the patient's row, or makes it, for both the letters and Set Status.
19. `DI/Employers.cs:119-121`: the insurance edit log of a new employer is written before the insert, so it says number 0.
    **Fixed in the API**, not in the program: the `inseditlog` row of a new employer is written after the insert, with its number.
20. `F/FormProviderSetup.cs:562, 652`: secondary providers moved and primary providers reassigned write no log line, the primary move does.
    **Fixed in the API**, not in the program: secondary providers moved write `PatPriProvEdit`, patient 0, `Secondary provider changed for <n> patients from <long> to <long>.` for each provider (`to none.` when removed); reassigned primary providers write the line of 3.1.2 for each patient.
21. `MM/FormOpenDental.cs:2809-2816`: "OK to text" is changed without `PatientEdit`, before the permission to send is checked. The same question in `PatientL` checks it.
    **Fixed**. `TextMessageSend` is checked before the question, and `PatientEdit` before "OK to text" is changed; without either nothing is changed and no text is sent.
22. In M-A's table, seen here: `F/FormPatFieldDefEdit.cs:141-148` renames the super family grid's display field in memory only; nothing is saved.
    Belongs to the setup lists' track, which sorts and fixes it in its own document.

Found while fixing:

23. `DI/EhrPatients.cs:25`: the same whole-row write as bug 1. Edit Patient's Save put back an older answer to "OK to share" vaccines, and a click on it in the vaccines window an older Medicaid state, orientation or discharge date.
    **Fixed**. `EhrPatients.Update(new, old)` writes the changed columns only.
24. `F/FormSheetImport.cs`: Cancel in the address check returned after the insurance, patient fields and vital signs were imported, and pressing Import again imported them a second time. A row switched off after such a stop was still imported.
    **Fixed**. The address check comes before anything is written, after the e-mail check; each Import starts from the patient as read.
25. `DI/Automations.cs:346`: the automation Change Patient Status to Deceased deleted the future appointments before the save, which the e-mail rule can refuse with an error (a chart coming from Archived).
    **Fixed**. The e-mail rule is checked before the question, with its message; the appointments are deleted after the save.
26. `OpenPmsDental/Logic/EtransL.cs:549`, `B/X12/X834.cs:1791`, `WpfControlsOD/Bridges/PaperlessTechnology.cs:314`: an 834 file that gives one address to two members of a family stopped with an error in the middle of the import; the file watcher lost the whole patient, its file already deleted.
    **Fixed**. `PatientEmailRule.KeepEmailIfTaken`: the address is left out and the rest imported; the 834's summary counts them, the watcher's note has the address. An HL7 message with such an address is taken the same way since inventory-answers A7.
27. `F/FormPatientEdit.cs:2898`: cancelling a new patient in a super family saved everything typed before the cancel, and could be refused by the e-mail rule.
    **Fixed**. Only the super family is cleared.
28. `Frm/FrmReferralEdit.xaml.cs:444`: saving a referral removed its links to clinics the user cannot see (hidden, or not theirs).
    **Fixed**. Those links stay (`ReferralClinicLinks.GetClinicNumsToSave`).
29. `Frm/FrmReferralsPatient.xaml.cs:463, 486`: Up and Down wrote both whole attachments from the list, over a note or date saved elsewhere.
    **Fixed**. Only the order is written.
30. `F/FormPatientEdit.cs:2543`: the `RequiredFields` line "Saved patient with required fields missing." is written before the checks, so also for a save that is then refused.
    **Fixed in the API**, not in the program: `savePatientEdit` writes it with the save, from `SavedWithRequiredFieldsMissing`.
31. `F/FormProviderSetup.cs:620` (found by the API's builder): Reassign moved a patient who already had the provider they saw most to the one they saw second most: the row of the right provider was
    skipped without counting the patient as done.
    **Fixed** (`ProviderReassign.GetChanges`). The provider with the most completed procedures decides; among equals the one the patient has already, who is then left alone, else the lowest `ProvNum` (the query gave equals
    in no fixed order). The API: the same.
32. `MM/ControlFamily.cs:3117` (found with inventory-answers A1): Move, the guarantor selected, with a member of their own family picked as the new family: the family was combined with itself, and its urgent and
    financial notes were joined to themselves and then erased.
    **Fixed**. Nothing is written when the family is the same (`Patients.MoveGuarantorToFamily`).
33. `MM/ControlFamily.cs:1548`: a guarantor whose delete was refused because of other family members was taken off the patient menu, as if deleted.
    **Fixed**. Only a deleted patient is taken off it.
34. `DI/Popups.cs:147` (found by the API's builder): a super family's head who leaves it alone gets a second copy of each of their own popups: `CopyForMovingSuperFamily` copies a leaving patient's popup to the head, who is
    the same patient.
    **Fixed in the API**, not in the program: no copy when the patient is the head; the level changes as before.
35. `OpenPmsDentalBusiness/HL7/MessageParser.cs:1227` (35 to 38 found by the API's builder): the guarantor of a GT1 segment becomes the patient's guarantor as they are, also when they have a guarantor of their own, and
    also when the patient heads a family: a chain of guarantors, with members no family shows.
    **Fixed in the API** (`importHl7Patient`), not in the program: every guarantor stored heads their own family.
36. `HL7/MessageParser.cs:657` and `:2131`: the line of a changed primary provider is worded after the change, so it names the new provider twice.
    **Fixed in the API**, not in the program: from the provider before to the new one.
37. `F/FormSheetImport.cs:3590`: the import window's line in the Audit Trail quoted every changed field as its grid shows it, the old and the new Social Security number too.
    **Fixed**: `SSN changed`, as the automatic import and Edit Patient do (`PatientFormsList.GetImportLogLine`). The API: the same. ([AUDIT-SSN](../port-notes/AUDIT-SSN.md).)
38. `DI/DatabaseMaintenances.cs:6637`: `PatientInvalidSuperFamilyHead` takes from the number fixed every patient who joins, among them those who had the invalid head, so it can report 0 fixed and then writes no `dbmlog` rows.
    **Fixed in the API** (`runPatientsMaintenanceCheck`), not in the program: each patient is counted once, and the log rows are written whenever something was changed.

Found while routing (2026-12-22):

39. `Frm/FrmGuardianEdit.xaml.cs`: a relationship can be saved without a family member picked: a row with guardian 0, which shows a nameless relative.
    **Fixed in the API** (`savePatientEdit` refuses a relationship whose guardian does not exist), and in the window when it does not write itself. Rows stored so must not stop a save that leaves them as they are.
40. `B/WebBridges/PaySimple.cs:661`: a payment without a patient stores the customer's number for patient 0, and the next one without a patient is charged to the same customer.
    **Fixed**: without a patient a new customer each time, never kept (`PaySimple.GetCustomerIdForPat`). In the API `setPaySimpleCustomer` needs a patient.
41. `HL7/MessageParser.cs:93-107, 1137, 1436`: a PID or GT1 segment that ends before the phone field (HL7 lets a sender leave out trailing empty fields) stopped the whole message with an error; the same for the
    chart number, patient number and birth date of the search. **Fixed**: a field that is not there is empty for the search, and the stored phone numbers and e-mail stay. The API: the same.
42. `WPF/Bridges/PaperlessTechnology.cs` (found by the API's builder): the import deleted the file before it saved it, so a save that failed lost what the patient had filled in, an unexpected error ended the program,
    and a file written while the program was closed was deleted at the next start. **Fixed**: the files go after everything is saved, else they are kept under another name and staff are told
    (`PaperlessImportFiles`). Routed, a refusal of the API is handled the same way.
43. `DI/Providers.cs:962` (found by the API's builder; it had the same): Merge Providers changed `claim.ReferringProv` too, which is a **referral**, not a provider: a claim whose referral had, by chance, the number of the
    provider that goes got another referral, with its name and NPI. **Fixed**: the column is left alone (`ProviderMergeDbTests`). The same mix-up in `X12/X837_5010.cs:1260, 2813`: an institutional claim's referring
    provider was left out when its number was the treating provider's; now the two are compared by NPI (`ClaimReferring`).
44. `WPF/Bridges/TrophyEnhanced.cs:128, 215`: two computers that open a patient without a Trophy folder at the same time each store one, and the last one stays: images made with the first are not found.
    **Fixed in the API** (`setPatientTrophyFolder` gives a folder only to a patient without one, and answers the one they have), not in the program.
45. Merge Patients (found by the [trial](api-trial.md), as 46 to 48): the kept chart's own balance (`patient.EstBalance`) stayed what it was before the merge, until somebody opened the account. **Fixed in the API** (`mergePatients`): the sum of
    its rows, stored with the aging. The merge is the API's in every version that has it, so the program's own code is gone.
46. Merge Patients of a chart whose guarantor is 0 or a chart that is gone (old rows only): the window broke off with the merge half done. **Fixed in the API**: the charts are merged.
47. Merge Patients into a chart whose guarantor is 0 (old rows only): "family 0" was taken for all families, and the whole practice was aged. **Fixed in the API**: the two families only.
48. Merge Patients of a chart that is a referral source: the other computers were not told that the referral has another patient now. **Fixed in the API** (signal `Referral`; its test: `a_merge_moves_the_chart_into_the_kept_one_as_the_program_does`).
49. Database Maintenance, Fix of `PatientBadGuarantor` and `PatientBadGuarantorWithAnotherGuarantor`: the patient got the right guarantor, and the balances of the accounts concerned (`patient.BalTotal`, the four ages, `EstBalance`) stayed as
    they were until the next aging. **Fixed in the API** (`runPatientsMaintenanceCheck`), in the service's versions after build `519cb458`: the Fix works them out at once.
50. `EForms/EFormImport.cs:317`, `F/FormSheetImport.cs:447`: a form whose Social Security number or birth date is shown as a mask (`xxx-xx-1234`, `xx/xx/xxxx`) counted as an answer. An eForm imported by itself stored
    `xxxxx1234` as the patient's number; the import window offered it with a tick, and held up the import for the birth date. The number of an HL7 message (`HL7/MessageParser.cs`, `HL7old/EcwSegmentPID.cs`) and of a
    Paperless Technology file was stored the same way, of an 834 file its last four digits, and Edit Patient took a typed mask after "Continue anyway?". **Fixed**: a mask is no answer (`Patients.IsSSNMasked` and
    `IsDOBMasked`, beside the two methods that make one): nothing is ticked, stored or logged, and Edit Patient and the import window refuse a typed one. A mask is two or more of `x X * #` or a bullet, with or without
    dashes, and at most four characters after them; or what the program makes of the stored number. With the API, the program leaves a masked value out of `importPatientForm`. In the API, where it reads forms or HL7
    messages itself: the same.
51. `WPF/Bridges/PaperlessTechnology.cs`: a file's birth date in the form yyyyMMdd was not read, so the import erased the patient's; a mask or anything else that is no date did too. **Fixed** (`ReadBirthdate`): both forms are
    read; a mask leaves the stored date, and so does what is no date, which is named in the commlog.
52. The same: a file that says F made the patient male. **Fixed** (`ReadGender`).
53. `DI/Referrals.cs`, `GetSsnToStore`: a referral source's number is cut to the column's nine characters. Only dashes and spaces were taken out first, so nine digits with anything else between them (`000.12.3456`) lost their last ones.
    **Fixed**: when exactly nine digits remain once everything else is taken out, those nine; otherwise as typed, the first nine characters of a patient's. The same rule for a new source made of a patient, for one that follows its patient
    (Edit Patient, Merge Patients), and, in the API, for `SSNFromPatient`.

**A named difference** of the merge: the API refuses a deleted chart, on either side ("A deleted patient cannot be merged"), where the program merged it. Select Patient never offers a deleted chart, and nothing else opens the merge, so this
meets only somebody whose chart is deleted while the window is open.

In the service: 5.2 rows 2, 5, 6 and 12, and `createRefAttach`'s text for a custom referral.

## 10. Questions for the owner

**Answered (owner, 2026-12-22): as recommended**, all of them that were still open ([decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)). Questions 2 and 4 are
built in the program ([RULES-A](../port-notes/RULES-A.md)); the text below is the question as it was asked.

1. **Who may add a patient, a patient field value or an employer?** The program lets anyone who may edit patients (or, for the last two, anyone) do it. The specification asks for
   three permissions no administrator can see. Recommended: as the program, and the CRM's new chart the same (`PatientEdit`).
2. **Moving family members, making a guarantor, super families and clones need no permission today.** Recommended: `PatientEdit`, as Add and Delete need, and a log line for each.
3. **Names in the log.** Edit Patient's lines write old and new names, phones and addresses into the audit trail, and referrals and employers their names. The rule of 2026-12-20
   says the log never stores a patient's name, but a name change without the old name cannot be checked. Recommended: keep these lines as they are (they are the record of the
   change), and names nowhere else.
4. **Deleting a patient who has images, eForms or pending insurance** is allowed today. Recommended: refuse it for images and eForms, with their own lines in the message, and
   delete pending insurance as cancelling a new patient does.

Decided here, not asked: the pre-made Deleted row of a new patient stays; copies to the family are always what staff checked, never inferred; the bugs of section 9 are fixed as
each entry says; employer names may repeat, as today; `custreference` rows are no longer made.

## 11. Tests to keep or add

- Keep: `tests/BAUDITTests/PatientAuditDbTests.cs` (clinic and preferred name lines, family copies), `tests/M2AUDITTests` (birth date from every save path), the unique e-mail
  tests, `tests/EFormTests/InsPendingDbTests.cs`, `UnitTests/UnitTests/PatientsTests.cs` (the foreign key list).
- Edit Patient against both sides: every check in order and in words; every box alone and with archived members, with and without each permission; the order of the log lines;
  nothing written after a refusal; Deceased with and without Yes; a new patient cancelled.
- The e-mail rule in every path: add member, clone, status tool, sheet, eForm, HL7, 834, automation, appointment status.
- Two writers of one row: aging, `HasIns`, `ApptModNote` or the orthodontic lock changed while Edit Patient is open: the save goes through and keeps them; the same field changed:
  412.
- `patientnote`: each caller changes only its fields.
- Family: guarantor of a super family's head family; move of each kind in 4.5; popups with archives, before and after; notes joined once; aging of both families.
- Delete: each of the 23 reasons alone, and all in one message.
- Referrals: signal on each write; links cleared; merge with ordering referrals; the -1 provider gone.
- The guard: with the area on, `Patients.Update` with `Guarantor`, `SuperFamily`, `HasIns` or an aging column fails; no direct write of the 18 tables.
- Service: `updatePatient` never copies the e-mail address; a family of empty addresses, one gets an address and a phone.
