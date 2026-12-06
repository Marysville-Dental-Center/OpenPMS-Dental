# Port note: API-PERMS (permissions for the OpenPMS API's features)

Why: the owner's decision of 2026-11-29, "Add fork-only permissions for each (contacts, recordings, workflow setup, analytics drill-down)",
on the security model of 2026-11-28 (the Open Dental permissions model, tracked in the office's database, granted by an administrator)
([owner-questions.md](../decisions/owner-questions.md)). Design: [specs/openpms-api-permissions.md](../specs/openpms-api-permissions.md).

## What it does

- **Four `EnumPermType` values** in a new fork range, 10200-10249 "OpenPMS API" (`ForkEnums.FEATURE_OPENPMS_API`,
  [FORK-ENUMS.md](FORK-ENUMS.md)):

  | Value | Name | Description | Security tree |
  |-------|------|-------------|---------------|
  | 10200 | `CommContacts` | Communication Contacts, Notes and Inbox | Main Toolbar, after Commlog Edit |
  | 10201 | `CallRecordingListen` | Listen to Call Recordings | Main Toolbar, under Communication Contacts |
  | 10202 | `WorkflowSetup` | Workflow Setup | Main Menu > eServices, after eServices Setup |
  | 10203 | `AnalyticsDrillDown` | Analytics Drill Down | Main Menu > Reports, after User Query Admin |

  No date limits; not audit-trail-only (`HasAuditTrail` keeps its default, true); not reserved, so Set All grants them. Nothing in the
  program checks them yet: the features are the API's.
- **Fork migration step 2026112801** (`ApiPermissionGrantStep`, `OpenPmsDentalBusiness/Misc/ForkMigrations/ApiPermissionSteps.cs`;
  since [SQL-3](SQL-3.md) the SQL step `db/migrations/2026112801_api_permission_grants.sql`, the rule staying in `ApiPermissionSteps.cs`;
  2026112802 to 2026112809 kept): the upgrade grants of the spec's section 5, a proposal for the owner to confirm:
  - `CommContacts` to every user group with `CommlogCreate` (193) or `CommlogEdit` (43);
  - `CallRecordingListen` to no group;
  - `WorkflowSetup` to every user group with `EServicesSetup` (91);
  - `AnalyticsDrillDown` to every user group with `UserQuery` (19).

  Only missing rows, FKey 0, no date limit; once per database (a forced rerun of a database that has the level skips it). The rule is
  `ApiPermissionGrants.Plan`. No schema change.
- **Adoption tools:** `tools/AdoptionValidation/ApiPermissionGrantPlan.cs`, used by `migration-preview` (`MigrationPreview`) and adopt's row
  check (`AdoptionRowCheck`, `grouppermission`), as for the Image Adjust Presets grant. The adoption runbook (steps 0.2, 4 and the log of the
  adoption, now 39 steps to level 2026112801) and the tools README describe it.
- **Docs:** the spec (listed in [docs/README.md](../README.md)), the fork migrations README, FORK-ENUMS.md, the roadmap's OpenPMS API
  section, and the owner decision's status.

## Follow-up: recordings for the Admin group (2026-12-05)

The owner, 2026-12-05: the Admin group gets Listen to Call Recordings by default ([owner-questions.md](../decisions/owner-questions.md)).
Step 2026112801 stays as released; a new SQL step, `db/migrations/2026120520_call_recording_listen_admin.sql`, gives `CallRecordingListen`
to every user group with `SecurityAdmin` that has no row of it (FKey 0, no date limit, once per database). Its rule is
`CallRecordingListenGrant` in `ApiPermissionSteps.cs`; `ApiPermissionGrantPlan` previews it and adopt's row check expects its rows; the
fork migrations README, the adoption runbook, the spec's sections 5, 6 and 8 and `db/init/new-database.sql` (regenerated with
`tools/initsql.py build`) follow. Tests: `ApiPermissionTests.ListenGrant_GoesToEachSecurityAdminGroup_Once` and
`ListenGrantStep_HasItsDatedLevel_AndIsDocumented`; `ApiPermissionGrantStepTests.ListenStep_GrantsTheSecurityAdminGroups_Once_AndLeavesEverythingElse`
and `ListenGrant_OnTheNewDatabaseGroups_TheAdminGroupHoldsIt`.

## Not done here

- No how-to guide: no window of the program uses the permissions yet; the guide comes with the first package that shows an API feature.
- The OpenPMS API's specification switches from its stand-ins to these permissions in its own repository (its generated enum list too).

## Tests

- `tests/RegistryTests/ApiPermissionTests.cs` (no database): the numbers and range, the wording, not reserved, in the audit trail filter, no
  dates; each permission once in the tree, in its place; the grant rules and `Plan` on synthetic rows; the step's level and its README row.
- `tests/RegistryTests/ForkEnumRangeTests.cs`: the four values pinned, their feature, 20 fork-only values in all;
  `tests/P262SchemaTests/Reference26_2Tests.cs`: no 26.2 value collides with them.
- `tests/ForkMigrationTests/ApiPermissionGrantStepTests.cs` (scratch databases `apiperms_*`, dropped afterwards): the step on synthetic user
  groups (exactly the planned rows, existing rows untouched, a second run inserts nothing, skipped when its level is applied) and on the
  user groups of `db/init/new-database.sql`.

## Build and test status

Written on a machine without the .NET SDK, then built and tested on a Windows build PC on 2026-11-29:

1. `tools\New-InitSql.ps1` regenerated `db/init/new-database.sql` (fork level 2026112801; `grouppermission` rows 342 to 345:
   `CommContacts` to groups 1 and 2, `WorkflowSetup` and `AnalyticsDrillDown` to group 1); `python -I tools/initsql.py check` writes it
   back byte for byte on MariaDB 10.11, so the Python writer agrees;
2. the full build of `OpenDental.Local.slnf` (Debug | x64, [building.md](../develop/building.md)): 0 errors;
3. `tools\run-tests.ps1 -Mode Targeted -Include RegistryTests,ForkMigrationTests,P262SchemaTests,InitSqlTests,AdoptionValidation.Tests,M201Tests,MaintenanceTests,ImagingTests -Platform x64`:
   every named suite passed; the one failure, in NoHqTests, was the links to the OpenPMS API's specification repository, which the
   practice-neutrality test now allows by its exact address (`PracticeNeutralityTests._arrayAllowedUrlHashes`); then the gate's
   `-Mode Core -Platform x64 -RequireBuildOutput -Include ForkMigrationTests,AdoptionValidation.Tests` (together with SQL-2): 55 of 56
   assemblies passed at once; the legacy `UnitTests.Billing_StatementOrder_ClinicsYES` failed once and passed alone and in a rerun of the
   whole UnitTests assembly (1,728 passed, 0 failed), so it is not this change ([testing.md](../develop/testing.md));
4. `python -I tools/check_doc_links.py`: no broken link.
