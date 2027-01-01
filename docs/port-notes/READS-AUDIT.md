# READS-AUDIT: the Audit Trail and the audit buttons, and who else reads the log

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

The first screen without events for [reading through the OpenPMS API](../specs/api-reads.md#35-the-audit-trail), which has the rules. Switched off, as every reading through the API.

## What is built

| | |
|---|---|
| `Logic/AuditTrails.cs` | the one reader for both ways: `getAuditTrail` for the window, `getRecordAuditTrail` for one record, or the database as today. The windows get lines of text, so a permission or a source that only the service knows is shown by its own name |
| `AuditRecordKind` | whose lines a button shows: it gives the permissions for the database's way, the name and the keys for the API's |
| `AuditTrailText` | masks birth dates and Social Security numbers for whoever may not see them, both ways, and leaves alone what the service has masked |
| Windows | Audit Trail, the audit of one record (`FrmAuditOneType`), the Ortho Chart's, and the buttons that open them |

The program writes no line "Audit Trail" when the API answers: the service writes it, before it answers.

## Who else reads the log

They look for a fact in the log and show no lines. Each is answered by an operation of its own screen, not by the two above. Until that screen is moved it reads the database.

| Reader | What it looks for | Answered by |
|---|---|---|
| `CaptureSettingsStore`, `CaptureSessionStore`, `CaptureRecoveryStore.GetSetupLogEntries`, `FrmTestCapture` | whether this computer's and the device's capture settings were saved and tested | `getImagingDeviceSettings` with `Checks` ([design](../specs/api-images-forms.md)) |
| `CaptureRecoveryStore.GetImageCreateLogEntries` | whether a kept image was filed already | `findCaptures` ([READS-IMAGES](READS-IMAGES.md)) |
| `CardApproval.GetForPatSince` | card approvals that no payment has | `listOpenCardApprovals` |
| `SecurityLogs.GetLastWindowsSignIns` | when each user signed in with Windows last ([Windows Accounts](../specs/windows-accounts-window.md)) | with Windows accounts only: `listAuthSessions`, the newest session of each linked user |
| `PatientFormsList.GetStatusTable` | whether a form was imported | `getPatientForms`, as a fact ([READS-IMAGES](READS-IMAGES.md)) |
| `RpAppointments` | which appointments were scheduled online, for days before version 21.1 | the report, which the service makes ([3.4](../specs/api-reads.md#34-reports)) |
| `Defs`, before a definition is deleted | whether a line names it | the service, which refuses the delete |
| `SecurityLogs` and `SecurityLogHashes`, deletes of the backup tool; `DatabaseMaintenances` | old lines, faults in the data | no operation of a screen: they go with the backups and the maintenance to the server |

## Tests

`AuditTrailTests` (the API's way: what is asked, pages, blanks, refusals, no line of the program's own), `AuditTrailGridTests` and `PrivateFieldsDbTests` (masking, the database's way), the gallery `AuditTrailGallery`.

## D. Differences that stay

Found by [ReadTrial](READS-G10.md), each allowed there by a line that names this section.

| What | Today | Through the API |
|---|---|---|
| The patient (`PatientText`) in the audit of one appointment or document | empty | the patient's number and name, as in the Audit Trail (decided 2026-12-28) |
