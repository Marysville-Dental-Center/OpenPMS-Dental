# Permissions for the OpenPMS API's features

Owner decision of 2026-11-29 ([owner-questions.md](../decisions/owner-questions.md), "on permissions for the OpenPMS API's features"): "Add
fork-only permissions for each (contacts, recordings, workflow setup, analytics drill-down)". The security model behind it (2026-11-28): "I
want to continue to use the OD permissions model. CRM access and detailed permissions are tracked in the OD db. They can be added via openpms
by openpms admin." So the four permissions are ordinary `EnumPermType` values: stored as grant rows in the office's database (since FORK-ROWS,
2026-12-12, in the program's own table `forkgrouppermission`, which has `grouppermission`'s columns; [fork-rows.md](fork-rows.md)),
granted per user group in Setup > Users and Security > Security like every other permission, and read by the OpenPMS API (the `x-permission` lists of its
specification, the OpenPMS-Dental-API repository) as well as by the program.

Status: design for the package API-PERMS ([port note](../port-notes/API-PERMS.md)), done. The upgrade grants of section 5 were a proposal;
for recordings the owner decided on 2026-12-05 that the Admin group gets them by default (step 2026120520).

## Contents

1. What changes
2. The values
3. Where they sit in the security tree
4. Date limits, the audit trail and Set All
5. The upgrade grants
6. The fork migration step and the adoption tools
7. What does not change
8. Tests

## 1. What changes

- Four new permissions in Setup > Users and Security > Security, in the places of section 3, which an administrator grants per user group.
- One fork migration step gives three of them, once, to the user groups that hold the permission the API uses for that feature today, so
  nobody loses access when the API starts to check the new permission (section 5).
- No table, column or key changes: a `grouppermission` row is data, and `grouppermission.PermType` is `smallint(6)`, which holds the values.
- Nothing in the program checks the new permissions yet: the features they guard (communication contacts, call recordings, scheduled work,
  analytics) are the API's. A package that shows one of those features in the program checks the same permission.

## 2. The values

The four are fork-only values ([FORK-ENUMS.md](../port-notes/FORK-ENUMS.md)), so a later Open Dental release, whose values count up from
277, never reuses them. They take a new range of their own, **10200-10249, "OpenPMS API"**, the next free range of the smallint enums, kept
for the permissions of the API's features (50 values; later API permissions take the next free numbers of it).

| Value | Name | Description (shown in the tree) | What it allows |
|-------|------|----------------------------------|----------------|
| 10200 | `CommContacts` | Communication Contacts, Notes and Inbox | See and change communication contacts, their notes, their calls, texts and faxes, and the follow-up inbox (the CRM) |
| 10201 | `CallRecordingListen` | Listen to Call Recordings | Play or download a call's recording (not voicemail, which needs no permission: owner, 2026-11-28, "Separate", then "Everybody should be able to listen to voicemail") |
| 10202 | `WorkflowSetup` | Workflow Setup | Set up the API's scheduled work: jobs, their triggers and templates, and see their runs |
| 10203 | `AnalyticsDrillDown` | Analytics Drill Down | See the patients behind an analytics figure (the list a figure was counted from) |
| 10204 | `SpeechDictate` | Dictate | Dictate into a patient's chart, and review the dictations the practice allows, through the API's speech part (`/speech`; [scribe-1-dictation.md](scribe-1-dictation.md), section 8; proposed 2026-11-30, in the program since SCRIBE-1, 2026-12-21). No upgrade grant: the administrator grants it to the user groups that dictate |
| 10206 | `PatientServicesSetup` | Patient Services Setup | Save the settings and rules of the patient services, what patients do on their own: online booking, the forms they owe, the patient app ([api-practice-settings.md](api-practice-settings.md), section 6; owner, 2026-12-07: Open PMS has no eServices). The API checks it in place of `EServicesSetup`. Granted by its own step 2026120701 to every group holding `Setup` |
| 10205 | `PredeterminationDecide` | Predetermination Decision | Decide in the Treatment Plan module whether a procedure gets a predetermination ([predetermination-decision.md](predetermination-decision.md), package PREDET; reserved 2026-12-06 as 10204, moved to 10205 the same day because `SpeechDictate` had 10204 since 2026-11-30; built with PREDET-2). No upgrade grant: the administrator grants it to the providers' user group |
| 10207 | `EmailMessageDelete` | Email Delete | Delete an e-mail that was sent or received, web mail included, in the Email Inbox or in the message's own window (section 2.1; owner, 2026-12-27: "Only for deleting (Recommended)") |
| 10208 | `ImageShare` | Share Images With Patients | Show an image, a mount or a before and after to the patient in the patient portal, change its words, draw it anew and end it ([share-images.md](share-images.md)). In the Security window the last of the Imaging module's. No upgrade grant: the administrator grants it to the providers' user group |

Names are the ones the API's specification already uses (its `docs/decisions.md`, 2026-11-29). `CallRecordingListen` is separate from
`CommContacts` on purpose: a recording holds more than a note does, so an office may let staff work the inbox without hearing recordings.
`AnalyticsDrillDown` is separate from the analytics figures themselves: a figure is a count, the drill-down is a list of patients.

### 2.1 What Email Delete asks for

The program checks it itself (`EmailMessages.IsDeletePermissionNeeded`), and the API by the same rule, from step 2026122701 on:

- Asked: **Delete** in the Email Inbox, of a message that is not attached to a patient, web mail included, and Delete in the message's own window,
  of a message that was sent or received or whose sending failed. When one of several selected messages needs it, nothing is done without it.
- Not asked: opening, reading, answering, forwarding and hiding a message (Delete in the inbox only hides one that is attached to a patient);
  deleting a message that was never sent (`SentOrReceived` Neither), since Edit Email saves a new message when it opens and deletes it when it is
  closed unsent; deleting old e-mails in the Backup window, which asks for Backup.

## 3. Where they sit in the security tree

`UserControlSecurityTree.FillTreePermissionsInitial` places each fork-only permission beside the permissions of its area, as
`ImageAdjustPresets` sits in the Imaging Module after Image Export and `InventoryAdjust` and `MaintenanceSetup` in the Manage Module:

- **Main Toolbar**, right after Commlog Edit: Communication Contacts, Notes and Inbox, with **Listen to Call Recordings** as its
  child (as Sheet Delete is Sheet Edit's child): the communication permissions stay together, and the recording permission reads as a part
  of the contacts. A child in the tree is only where it is shown; each permission is granted on its own.
- **Main Toolbar**, right after Email Send: **Email Delete**, beside it, since neither needs the other.
- **Main Menu > Workflow** (it was eServices, after eServices Setup, which is not shown any more): **Workflow Setup**, the API's scheduled work that takes over from eServices' automated
  messaging.
- **Main Menu > Reports**, right after User Query Admin: **Analytics Drill Down**, beside the query permissions, which also show lists of
  patients.
- **Chart Module**, after the Completed Procedure permissions: **Dictate**, a child of the module.
- **Main Menu > Setup**, between Dental School and Schedules: **Patient Services Setup**, a child of Setup, since opening the patient
  services' windows needs Setup.

## 4. Date limits, the audit trail and Set All

- **No date limits.** None of the four is in `GroupPermissions.PermTakesDates`: what they guard is not dated by when it was entered.
- **Not audit-trail-only.** All four are granted and shown in the tree (unlike `SshHostKeys`). They keep `GroupPermissions.HasAuditTrail`'s
  default, true, so the Audit Trail window can filter entries written under them. The program writes none today; an implementation of the
  API that writes `securitylog` entries for these features writes them under these values.
- **Not reserved.** None is `[IsODHQ]`; Set All (`UserControlSecurityTree.SetAll`, which loops over `Enum.GetValues`) grants all four, as it
  grants every other permission that is not reserved, and Set None removes them.

## 5. The upgrade grants

Until now the API's specification used Open Dental permissions as stand-ins for these features (its `docs/decisions.md`, 2026-11-28): the
commlog permissions for contacts, notes and the inbox; `ChanSpy` (251) for call recordings; `EServicesSetup` for workflow setup; `UserQuery`
for analytics drill-down. So that nobody loses access when the API switches to the new permissions, one fork migration step grants them, once:

| Permission | Granted to every user group that holds | Why |
|------------|-----------------------------------------|-----|
| `CommContacts` (10200) | `CommlogCreate` (193) or `CommlogEdit` (43) | The stand-ins of contacts, notes and the inbox |
| `CallRecordingListen` (10201) | `SecurityAdmin` (24), by its own step 2026120520 | The owner, 2026-12-05: the Admin group gets it by default. Listening to recordings is the most sensitive of the four, so the other groups get it only when an administrator ticks it in Security |
| `WorkflowSetup` (10202) | `EServicesSetup` (91) | The stand-in of workflow setup |
| `AnalyticsDrillDown` (10203) | `UserQuery` (19) | The stand-in of the drill-down |
| `PatientServicesSetup` (10206) | `Setup` (8), by its own step 2026120701 | The owner, 2026-12-07: "Groups that hold Setup", so whoever sets up the practice can set up the patient services |
| `EmailMessageDelete` (10207) | Every user group, by its own step 2026122701 | Before it everybody could delete an e-mail, so nobody loses it with the update; an administrator takes it from those who should not |

Rules, the same as the existing grant steps (`MaintPermissionGrants`, `ImageAdjustPresetGrants`):

- A group holds a permission when it has any `grouppermission` row of it, whatever its FKey or date limits.
- A group that already has a row of the new permission keeps it and gets no second row.
- Each new row: FKey 0, NewerDate `0001-01-01`, NewerDays 0. A group whose `CommlogEdit` has a date limit gets `CommContacts` without one,
  since `CommContacts` takes no dates.
- Once per database: a forced rerun (`RunAll`) of a database whose `ForkMigrationsApplied` holds the step's level skips it, so a grant an
  administrator removed since is not given back. On the same rows a second run inserts nothing.
- `CallRecordingListen` replaces `ChanSpy`, which the security tree does not show (only Set All granted it). Step 2026112801 gave it to no
  group, so nobody could play a recording until an administrator ticked it in Security. The owner decided on 2026-12-05 that the Admin group
  gets it by default: step 2026120520 gives it to every user group that holds `SecurityAdmin`, as the routine maintenance grants are given
  (`MaintPermissionGrants`), on every database, new or upgraded, that has not run the step. A group that holds `ChanSpy` but not Security
  Admin still gets recordings only when an administrator ticks them. Since HQPERMS, `ChanSpy` is reserved: nothing grants it, every
  check of it is refused and its rows stay unused ([reserved-hq-permissions.md](reserved-hq-permissions.md)), so the API must check
  `CallRecordingListen`, never `ChanSpy`.

## 6. The fork migration step and the adoption tools

- Step **2026112801** (since SQL-3 the SQL step `db/migrations/2026112801_api_permission_grants.sql`, one statement per rule; before it a
  C# step; 2026112802 to 2026112809 kept for this feature) inserts the rows of section 5. The rule is `ApiPermissionGrants.Plan` in
  `OpenPmsDentalBusiness/Misc/ForkMigrations/ApiPermissionSteps.cs`, which the adoption tools share; a test holds the SQL to the same rows
  in the same order. Log lines (the statements' `-- log:` lines, each shown only when it inserted a row): "Granted CommContacts to <n> user group(s) with CommlogCreate or CommlogEdit", "Granted WorkflowSetup to <n> user group(s) with
  EServicesSetup", "Granted AnalyticsDrillDown to <n> user group(s) with UserQuery".
- Step **2026120520** (the SQL step `db/migrations/2026120520_call_recording_listen_admin.sql`, one statement; owner, 2026-12-05) inserts
  `CallRecordingListen` for every user group with `SecurityAdmin` that has no row of it, by the same rules (FKey 0, no date limit, once per
  database). Its level is above the steps already released, so a database that ran 2026112801 gets it at its next upgrade. The rule is
  `CallRecordingListenGrant.Plan` in `ApiPermissionSteps.cs`; log line "Granted CallRecordingListen to <n> user group(s) with SecurityAdmin".
- Step **2026120701** (the SQL step `db/migrations/2026120701_patient_services_setup.sql`, one statement; owner, 2026-12-07) inserts
  `PatientServicesSetup` for every user group with `Setup` that has no row of it, by the same rules. The rule is
  `PatientServicesSetupGrant.Plan` in `ApiPermissionSteps.cs`; log line "Granted PatientServicesSetup to <n> user group(s) with Setup".
- Step **2026122701** (the SQL step `db/migrations/2026122701_email_message_delete.sql`, one statement; owner, 2026-12-27) inserts
  `EmailMessageDelete` for every row of `usergroup` that has none, by the same rules, but into `forkgrouppermission`, where the program's own grants
  are since step 2026121241 ([fork-rows.md](fork-rows.md)). The rule is `EmailMessageDeleteGrant.Plan` in `ApiPermissionSteps.cs`; log line
  "Granted EmailMessageDelete to <n> user group(s), all that did not have it".
- On adoption of an Open Dental 25.3.48 database it runs like the other grant steps: `migration-preview` lists the grants
  (`tools/AdoptionValidation/ApiPermissionGrantPlan.cs`, all four steps), and adopt's row check (`AdoptionRowCheck`) allows exactly those
  rows. No earlier step adds or removes a row of the source permissions (step 2026110206 adds Maintenance rows for the Security
  Admin groups, not Security Admin rows; the Image Adjust Presets step reads Setup and adds no Setup row), and no step grants what another
  reads, so the plans made from the original database are the steps'.
- `db/init/new-database.sql` is regenerated with `tools/New-InitSql.ps1` (Windows, a migrated scratch database): its levels and the grant
  rows of its user groups.

## 7. What does not change

- No Open Dental table, column, key or row changes beyond the added `grouppermission` rows; the schema verifier's match is untouched.
- The stand-in permissions keep their rows and meaning in the program: Commlog Create and Commlog Edit still guard commlogs, User Query
  the query window. `EServicesSetup` guards nothing any more, as its window is gone, and the Security window does not show it.
- The API's specification moves from the stand-ins to the new permissions in its own repository.

## 8. Tests

- `tests/RegistryTests` (`ApiPermissionTests`, no database): the four numbers, their range and feature, their descriptions, not reserved,
  in the audit trail filter, no date limits; each appears once in the tree, in its place; the grant rules on synthetic rows (who gets what,
  no second row, no recordings grant from a stand-in); recordings to each Security Admin group once (`ListenGrant_GoesToEachSecurityAdminGroup_Once`);
  Patient Services Setup to each Setup group once, none from eServices Setup (`PatientServicesGrant_GoesToEachSetupGroup_Once`);
  Email Delete to every group once (`EmailDeleteGrant_GoesToEveryGroup_Once`);
  the steps' levels and their rows in the fork migrations README. `ForkEnumRangeTests` and FORK-ENUMS.md list
  the four values and the range.
- `tests/ForkMigrationTests` (`ApiPermissionGrantStepTests`, a scratch database): the SQL step on synthetic user groups inserts exactly the
  planned rows in the plan's order (FKey 0, no date limit), logs the three lines, leaves existing rows alone, inserts and logs nothing on a
  second run, and the runner skips it, `RunAll` too, on a database whose `ForkMigrationsApplied` holds its level; on the user groups of `db/init/new-database.sql` every group with a source permission ends with
  its grant, and the step adds no `CallRecordingListen`. Step 2026120520 the same way on synthetic groups (two Security Admin groups granted,
  one that has it kept as it is, ChanSpy and Setup groups left alone), and in `db/init/new-database.sql` the Admin group holds it. Step
  2026120701 likewise (two Setup groups granted, one that has it kept, eServices Setup and Security Admin groups left alone), and in
  `db/init/new-database.sql` every Setup group holds it. Step 2026122701 likewise (a group without any permission granted, one that has it kept,
  `grouppermission` untouched), and in `db/init/new-database.sql` every user group holds it.
- `tests/BPROCTests` (`EmailDeletePermissionDbTests`): the Email Inbox and Edit Email with and without Email Delete: what is refused, what is only
  hidden, and what asks nothing.
