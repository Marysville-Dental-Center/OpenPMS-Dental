# RULES-A: the inventories' answers for patients and appointments

Section 1 of [inventory-answers.md](../specs/inventory-answers.md), from the owner's answers of 2026-12-22 ([decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)). The area
documents say what the program does now: [api-patients.md](../specs/api-patients.md) (3.8, 4.3 to 4.7, 5.1, bugs 9, 14, 16, 31, 32) and [api-appointments.md](../specs/api-appointments.md) (3.5, 3.6, 4.3, 4.6
to 4.8, bugs 9 and 10). No schema change, no layout change.

## What was built

`DI/` is `OpenPmsDentalBusiness/Data Interface/`.

| Rule | What changed | Files | Tests |
|---|---|---|---|
| A1 | Set as Guarantor, Move, the super family and clone commands need Patient Edit, asked before any question, and leave their Audit Trail lines, by patient numbers. What each command writes is in one method, which refuses again by itself | `DI/Patients.FamilyCommands.cs` (new), `DI/Patients.cs`, `ControlFamily`, `FormCloneAdd` | `FamilyCommands_WithoutPatientEdit_WriteNothing`, `MakeGuarantor_...`, `Move_...`, `MoveTheGuarantor_CombinesTheFamilies_...`, `SuperFamily_*` (3), `Clones_...`, `EveryFamilyCommand_AsksForItsPermissionFirst` |
| A2 | Delete and Done on the Chart's planned appointments need Appointment Delete; one line each: "Prophy, Planned appointment, Deleted" | `DI/Appointments.cs` (`DeletePlanned`), `ControlChart` | `PlannedAppointments_DeletedInTheChart_...`, `DeletePlannedInTheChart_...` |
| A3 | Save in Edit Referral Attachment, and Up and Down in the list, need Referral, Add to Patient; a change is logged | `DI/RefAttaches.cs` (`UpdateAsUser`, `SwapOrder`), `FrmRefAttachEdit`, `FrmReferralsPatient` | `PatientReferral_*` (2) |
| A4 | Double booking against the database's whole day of the provider the appointment gets, once, at the drop | `DI/Appointments.cs` (`IsDoubleBookingBlocked`), `ControlAppt`, `ControlApptPanel` | `DoubleBooking_*` (2), and the order in `Drag_RefusedOrCancelled_...` and `DropFromThePinboard_...` |
| A5 | The Confirmation List's status goes through `SetConfirmed`, as the schedule's; a status set again writes nothing | `DI/Appointments.cs`, `FormConfirmList` | `SetConfirmed_StampsEachTriggersTimeOnce_AndNoOtherStatus`, `ConfirmationList_AStatusSetInTheList_...`; the group note: `ArrivalGroupNotesDbTests` (as before) |
| A6 | Images and eForms stop a delete, with their counts; pending insurance is deleted with the patient | `DI/Patients.FamilyCommands.cs` (`GetDeleteBlockers`, `DeleteFromFamily`), `ControlFamily` | `Delete_*` (2) |
| A7 | An HL7 message with another patient's e-mail address is taken without it, with a note; the same for the guarantor it names | `HL7/MessageParser.cs` | `Hl7_*` (2) |

The tests are in `tests/BAUDITTests` (`PatientSavesDbTests.Rules.cs`, `FamilyModuleWiringTests.cs`) and `tests/M2APPTTests` (`M2ApptDbTests.Rules.cs`, `BugsWiringTests.cs`), on scratch databases.

## Where the program differs from the design as it was approved

The design is corrected in the same commit.

- **A3, deleting:** Detach has needed its own permission, Referral, Delete from Patient, all along. It keeps it: a user with Referral Add alone does not get to delete.
- **A5, the kiosk:** the program's kiosk (`FormTerminal`) only takes forms. It has no check-in and sets no status, so there was nothing to change. A patient's own check-in is recorded by the OpenPMS API,
  which follows the same rule.
- **A5, set again:** the schedule used to stamp the time anew at every click on the status the appointment had already. It now keeps the first time. When the time is missing, or is of another day (an appointment
  moved), it is stamped.
- **A4, provider and hygienist:** as before, one of the two is tested: the hygienist of a hygiene appointment, else the provider, whose time the pattern's X is. A hygiene appointment without a hygienist
  double books nobody; before, all such appointments on screen counted as one person's.
- **A4, more is refused than the provider and the day explain:** an appointment dropped from another day now brings its own procedures to the rule; before they were left out, so a rule for its code did not
  stop it.
- **A1, Disband** needs Patient Edit beside its own permission.

## Bugs found and fixed

- **31** Moving a guarantor to their own family (a member of it picked in Select Patient) erased the family's urgent and financial notes. Nothing is written now. Test: `MoveTheGuarantor_ToTheirOwnFamily_KeepsItsNotes`.
- **32** A guarantor whose delete was refused for other family members was taken off the patient menu. One line in the window; no test.
- **9** (it was left to the API) The line of a new super family named patient 0 as its guarantor; it names the family's guarantor.
- The line "Referral attachment changed from ... to ..." was written when the other referral was picked, also when the window was then cancelled. It is written with the save.

## Left

- An HL7 message that sets a confirmation status (AIG, AIP and AIL segments) stamps no time and makes no group note, as before: the HL7 service stays as it is until its own design
  ([inventory-answers.md](../specs/inventory-answers.md), section 3).
- The Update Provs tool does not check double booking, as before.

## Tests run

With the fixes taken out once, 13 tests failed: 8 of `BAUDITTests` (the family commands, their order, the guarantor's own family, the referrals without the permission, both `Delete_*`, both `Hl7_*`) and 5 of
`M2APPTTests` (planned appointments, both `DoubleBooking_*`, `SetConfirmed_...`, `ConfirmationList_AStatusSetInTheList_...`). The others test new methods or log lines.

The gate, a full build with analyzers, then 24 suites:

| Suite | Passed | Skipped | Failed |
|---|---|---|---|
| BAUDITTests | 79 | 0 | 0 |
| M2AUDITTests | 28 | 0 | 0 |
| M2APPTTests | 94 | 0 | 0 |
| ApptTests | 76 | 0 | 0 |
| BAPPTTests | 61 | 0 | 0 |
| P262ApptTests | 16 | 0 | 0 |
| FB2Tests | 354 | 2 | 0 |
| GroupNoteTests | 54 | 0 | 0 |
| EFormTests | 73 | 0 | 0 |
| ForkMigrationTests | 145 | 2 | 0 |
| M2HISTTests | 53 | 0 | 0 |
| M2MISCTests | 98 | 0 | 0 |
| BPROCTests | 70 | 0 | 0 |
| BSHELLTests | 91 | 0 | 0 |
| DbGrantsTests | 2 | 1 | 0 |
| MiddleTierMockTests | 152 | 0 | 0 |
| MiddleTierHostTests | 22 | 0 | 0 |
| OpenPmsApiTests | 1701 | 24 | 0 |
| UiRefreshTests | 476 | 115 | 0 |
| WindowChecksTests | 31 | 48 | 0 |
| ProjectFileTests | 171 | 1 | 0, after the change below |
| NoHqTests | 147 | 0 | 0 |
| FormatParityTests | 21 | 0 | 0 |
| UnitTests | 1721 | 3 | 0 |

In that run one test of `ProjectFileTests` failed: `DirectWrites_AreExactlyThoseOfTheList_...` counted a comparison of two referral attachments as a new write. The comparison is gone (`RefAttaches.Update` says
whether anything changed), and these suites were run again after it, with a full build: BAUDITTests, M2APPTTests, MiddleTierMockTests, MiddleTierHostTests and ProjectFileTests, all passing.

## Proposed lines for the release notes

- Family: moving family members, Set as Guarantor, super families and clones need the Patient Edit permission, and each leaves a line in the Audit Trail.
- Chart: deleting planned appointments needs the Appointment Delete permission and is in the Audit Trail.
- Changing a patient's referral, or its place in the list, needs the Referral, Add to Patient permission. Without it staff can still look.
- Double booking is checked for the provider the appointment gets where you drop it, against that provider's whole day, also appointments your view does not show.
- Confirmation List: setting a patient to arrived, seated or dismissed there records the time and makes the visit's group note, as on the schedule. Clicking the same status again keeps the first time.
- A patient who has images or eForms can no longer be deleted; the message says how many there are. Pending insurance is deleted with the patient.
- HL7: a message with another patient's e-mail address is no longer refused; the address is left out and the message's note says so.
- Moving a guarantor to their own family no longer erases the family's notes.
