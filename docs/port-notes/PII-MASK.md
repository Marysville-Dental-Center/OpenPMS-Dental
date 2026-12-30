# Port note: PII-MASK, birth dates and Social Security numbers masked on every screen

Design: [private-fields-on-screens.md](../specs/private-fields-on-screens.md) (the rule, the places, how it is built). Open Dental masks them in Edit Patient, the Family module, the Chart and Select Patient only; the owner decided on every screen
(2026-12-27, [decisions](../decisions/owner-questions.md)).

## Condition of the release

**The OpenPMS API the release is pinned to must accept the 12 new places** in the `Place` of `logPatientFieldView` and `showPatientField`: `AppointmentEdit`, `InsVerificationList`, `FormImport`, `AdvertisingPatientList`, `MedLabEdit`,
`Infobutton`, `ScreeningEdit`, `CloneAdd`, `ReferralEdit`, `PatientEmailShared`, `PatientStatusTool`, `EhrPatientList`. With an API that does not, View on those screens is refused wherever patients are saved through the API, and the value stays masked. It is
deployed before the program, as always. A 13th, `OutstandingInsClaims`, isn't sent any more (below); the API may keep it.

## Differences from Open Dental

- The Social Security number in the family's list and in Select Patient follows the right as well as the preference.
- The Infobutton window read its birth date box back into the patient it was opened for; a masked box is not read.
- An Audit Trail entry is masked by the right alone. The preference masks a value that has a View beside it, and the Audit Trail has none.
- The subscriber's number and the box in Edit Screening of an anonymous child: the first is a patient's and masked, the second is nobody's and shown.
- An electronic EOB names a person with an identification; with the qualifier 34 it is a Social Security number, masked for everybody. The stored list (`etrans835.PatientName`) keeps it, and it is masked where it is shown.
- A message or a report as its text is masked by the right alone and never withheld: X12, HL7 and a collection agency's message by their fields, everything else by pattern, because whoever sends claims must be able to read why one was refused
  ([section 2a](../specs/private-fields-on-screens.md#2a-the-text-of-a-message-or-a-report)).
- The reports whose fields staff choose (Patients - Raw, Referrals - Raw, those of the Recall and Confirmation lists) offer no column and no condition on a field the user may not see, and refuse to run one that comes about otherwise.
- Outstanding Insurance Claims shows both birth dates whole on the screen as well, for whoever may run the report, as in Open Dental: no mask, no View and no line in the Audit Trail (owner, 2026-12-28: "Yes, on the screen too (Recommended)").
  A date that is missing is blank there, no longer 1/1/0001.
- The window of a clinical document and the texts on mounts and images are masked on the screen, by the right alone (owner, 2026-12-30; [sections 2b and 2c](../specs/private-fields-on-screens.md#2b-a-clinical-document)). A picture for paper,
  a file, the clipboard or an e-mail is drawn whole: `ControlImageDisplay` masks only what it paints (`DrawForScreen`), and `MountHelper` and `ImageHelper` only with `isForScreen`.
- Central Manager has no View: a look would be written to the Audit Trail of the wrong database.

## Tests

`tests/BPROCTests/PrivateFieldsDbTests.cs`, `tests/BPROCTests/PictureTextMaskDbTests.cs`, `tests/EhrTests/HealthRecordShownTests.cs`; the pictures `PrivateFieldsGallery.cs` (`OPMS_PRIVATE_FIELDS_GALLERY`).
