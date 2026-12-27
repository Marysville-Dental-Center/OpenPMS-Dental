# BUGS-PATIENTS: the bugs of the patients and family inventory

The bugs of [api-patients.md](../specs/api-patients.md), section 9, sorted on 2026-12-22 so that none is fixed twice: those that lose or misdirect data, stop staff, or sit in code that
stays after the move are fixed in the program; minor faults of saves the OpenPMS API replaces are fixed there. Section 9 says for each what the program does now, or what the API must do.

## Fixed in the program

Files: `DI/` is `OpenPmsDentalBusiness/Data Interface/`. Tests are in `tests/BAUDITTests/PatientSavesDbTests.cs` (a scratch database), by name.

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1 | A patient's notes: only the changed columns are written, the family's financial note only when it changed; no row for patient 0 | `DI/PatientNotes.cs`, `DI/Procedures.cs`, `EForms/EFormImport.cs`, `FormMedical`, `FormPatientEdit`, `FormSheetImport`, `ControlAccount`, `ControlChart` | `Note_*` (4) |
| 2 | Deceased: the future appointments are deleted after the save, not before its checks | `DI/Patients.cs`, `DI/Patients.FamilySaves.cs`, `FormPatientEdit` | `Deceased_ARefusedSave_...` |
| 3, 4 | A new family member has no copied e-mail address, and is in the family from the start | `DI/Patients.FamilySaves.cs`, `ControlFamily` | `NewFamilyMember_...` |
| 5 | Clones never get the patient's e-mail address | `DI/Patients.cs`, `ControlFamily` | `Clone_*` (2) |
| 6 | Sheet and eForm import: the e-mail check comes first; auto import leaves a taken address out | `FormSheetImport`, `EForms/EFormImport.cs`, `Misc/PatientEmails/PatientEmailRule.cs` | `EFormAutoImport_...`, `SheetImport_...` |
| 7 | Patient Status tool: one patient at a time, those refused are listed | `DI/Patients.FamilySaves.cs`, `FormPatientStatusTool` | `StatusTool_...` |
| 8 | Add Family: no secondary provider is none | `DI/Providers.cs`, `FrmPatientAddAll` | `AddFamily_...` |
| 10, 15 | Popups of a disbanded super family, of a family leaving one, of a deleted guarantor; the deleted list | `DI/Popups.cs`, `ControlFamily` | `Popups_*` (3) |
| 11 | A referral's save writes the changed columns; its clinics can be cleared | `DI/Referrals.cs`, `DI/ReferralClinicLinks.cs`, `DI/Patients.cs`, `FrmReferralEdit` | `Referral_...`, `ReferralClinics_...` |
| 12 | Merge Referrals moves every reference; a claim's referring provider stops a delete | `DI/Referrals.cs`, `DI/Claims.cs` | `ReferralMerge_...` |
| 13 | Cancel in Edit Patient also undoes a changed or deleted relationship | `FormPatientEdit` | none: one flag in the window |
| 14 | A "from" or custom referral stores no provider as 0 | `DI/RefAttaches.cs`, `FrmRefAttachEdit` | `ReferralAttachment_...` |
| 16 | Two families combined: only the guarantor holds the joined urgent note; the question no longer promises combined address notes | `DI/Patients.cs`, `ControlFamily` | `CombineFamilies_...` |
| 17 | A deleted patient with an appointment: only the status is written | `DI/Patients.FamilySaves.cs`, `FormApptEdit`, `ControlAppt` | `DeletedPatientWithAnAppointment_...` |
| 18 | Reactivation letters and e-mails set the status of a patient who had none | `DI/Reactivations.cs`, `FormRecallList` | `Reactivation_...` |
| 18, later | Postcards, labels and e-mails of the Reactivation list are made in the order the list shows, a family where its first selected patient stands; they came by patient number, the sort order was passed and not used | `DI/Reactivations.cs` (`GetAddrTable`), `FormRecallList` | `Reactivation_Addresses_...` |
| 18, later | The same for the Recall list (postcards, labels, e-mails, eCards) and the Confirmation list (postcards, labels; its e-mails and texts already went through the rows): owner, 2026-12-26. The recalls were sorted again by the Sort box, so a click on a column header was lost; the appointments by time, or by the guarantor's number when grouped. The grouped Confirmation list now shows a family's appointments by time, which it left to the server, so that its postcards still name them so. The commlogs and statuses are of the same patients as before, made in the order of the rows, directly and through the OpenPMS API (which takes them one by one or as the list it is given: no change there) | `DI/Recalls.cs` (`GetAddrTable`, `GetRowsAsShown`), `DI/Appointments.cs` (`GetAddrTable`, `GetConfirmList`), `FormRecallList` | `Recall_Addresses_...`, `Confirmation_Addresses_...`, `Confirmation_List_...` |
| 21 | "OK to text" needs the permissions before it is changed | `FormOpenDental` | none: the order of two checks in the window |
| 23 | The `ehrpatient` row: only the changed columns | `DI/EhrPatients.cs`, `FormPatientEdit`, `FormEhrVaccines` | `EhrPatient_...` |
| 24 | Sheet import: the address check comes first; each Import starts afresh | `FormSheetImport` | `SheetImport_...` |
| 25 | The Deceased automation: the e-mail rule first, the appointments after the save | `DI/Automations.cs` | `Deceased_ByAutomation_...` |
| 26 | 834 import and the Paperless Technology watcher leave a taken address out | `X12/X834.cs`, `EtransL`, `FormEtrans834Preview`, `PaperlessTechnology`, `PatientEmailRule.cs` | `Import834_...` |
| 27 | Cancelling a new patient saves nothing that was typed | `FormPatientEdit` | none: in the window |
| 28 | A referral keeps its clinics the user cannot see | `DI/ReferralClinicLinks.cs`, `FrmReferralEdit` | `ReferralClinics_...` |
| 29 | Up and Down write only the order of a patient's referrals | `DI/RefAttaches.cs`, `FrmReferralsPatient` | none: the whole-row update is removed |
| 45 (2026-12-27) | A Social Security number or birth date shown as a mask is no answer: a form, an HL7 message, an 834 or Paperless Technology file leaves the stored one; Edit Patient and the import window refuse a typed mask | `DI/Patients.cs` (`IsSSNMasked`, `IsDOBMasked`, `GetSSNToStore`), `EForms/EFormImport.cs`, `FormSheetImport`, `FormPatientEdit`, `HL7/MessageParser.cs`, `HL7old/EcwSegmentPID.cs`, `X12/X834.cs`, `PaperlessTechnology` | `EFormLogicTests` (`AMask_...`, `AutoImport_AMasked...`), `BPROCTests` (`AMaskedNumber...`, 2), `PatientSsnWindowTests`, `Import834EmployerDbTests.AMaskedNumberOfAMember_IsNone`; none for the Paperless Technology file (one line) |
| 46, 47 (2026-12-27) | A Paperless Technology file: the birth date is read in both forms, a mask or no date leaves the stored one; F is female | `PaperlessTechnology` (`ReadBirthdate`, `ReadGender`) | `PaperlessImportFilesTests` |

## Fixed in the API, not in the program

9 (the super family's log line), 11 (the refresh signal; the clinic links of a deleted referral), 12 (`claim.OrderingReferralNum` when the claims area is routed), 14 (the permission and the log
line), 16 (the stored aging), 17 (the log line), 19 (a new employer's edit log), 20 (the log lines of two provider moves), 30 (the required fields' log line).

## Not a bug

None. Bug 22 belongs to the setup lists' track.

## Left

- An HL7 message with an e-mail address of another patient is still refused as a whole ([unique-patient-email.md](../specs/unique-patient-email.md), section 4).
- Popups already moved to patient 0 and attachments stored with provider -1 are not repaired.

## Tests

`PatientSavesDbTests`: 25 tests, all passing. With the fixes taken out once, 21 of them failed: every test above but `AddFamily_...`, `ReferralAttachment_...`, `DeletedPatientWithAnAppointment_...`
(pure or new methods) and `SheetImport_...` (an order in the source), which were not proved this way.

The gate (full build with analyzers, 37 suites): 7,836 tests, 7,626 passed, 208 skipped, 2 failed.

- `ProjectFileTests`, `DirectWrites_AreExactlyThoseOfTheList_...`: expected, `tests/ProjectFileTests/DirectWriters.tsv` is written anew when the tracks are joined. `claim`, `commlog`, `popup` and
  `procedurelog` each have one SQL write more (Merge Referrals, the family leaving a super family), `patientnote` two writes fewer.
- `M2MISCTests`, `Cancel_RunParallelPool_StartsNoFurtherAction_...`: a cancelled progress window, not touched here; the suite passed when run again (98 of 98).

## Proposed lines for the release notes

- Notes: saving a financial, treatment or medical note no longer puts back an older copy of the patient's other notes, or frees or locks an orthodontic chart.
- Edit Patient: setting a patient to Deceased deletes the future appointments only when the save goes through.
- Family, Add: the new member no longer gets the patient's e-mail address, and Edit Patient knows the family from the start.
- Clones can be made and synchronized for a patient who has an e-mail address; each chart keeps its own.
- Sheet, eForm and 834 imports, and the Patient Status tool, no longer stop halfway at an e-mail address another patient has.
- Sheet and eForm import: Cancel in the address check no longer leaves the insurance imported.
- Add Family: a member with no secondary provider no longer gets the previous member's.
- Merge Referrals also moves claims, procedures and commlogs; a referral that is a claim's referring provider can no longer be deleted.
- Popups: a family that leaves a super family sees each popup once, and a disbanded super family keeps them.
- Combining two families puts the joined urgent note on the guarantor only.
- Reactivation letters and e-mails set the status of patients who had none.
- Cancel in Edit Patient also undoes a changed or deleted relationship.
- Marking a patient "OK to text" from the text button needs the Patient Edit permission.
