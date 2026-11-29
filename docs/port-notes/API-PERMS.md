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
  | 10201 | `CallRecordingListen` | Listen to Call Recordings and Voicemail | Main Toolbar, under Communication Contacts |
  | 10202 | `WorkflowSetup` | Workflow Setup | Main Menu > eServices, after eServices Setup |
  | 10203 | `AnalyticsDrillDown` | Analytics Drill Down | Main Menu > Reports, after User Query Admin |

  No date limits; not audit-trail-only (`HasAuditTrail` keeps its default, true); not reserved, so Set All grants them. Nothing in the
  program checks them yet: the features are the API's.
- **Fork migration step 2026112801** (`ApiPermissionGrantStep`, `OpenPmsDentalBusiness/Misc/ForkMigrations/ApiPermissionSteps.cs`;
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

## Not done here

- **`db/init/new-database.sql` is not regenerated.** Its generator (`tools/New-InitSql.ps1`, DevDbTool `--export-init-sql`) builds a
  migrated scratch database on Windows; the file is never edited by hand. Until it is regenerated, `InitSqlTests`
  (`VersionGuard_ProceedsWithNoPendingAndNoUnknownLevel`, `File_HeaderNamesThisBuildsForkLevelAndSchema`, `AdoptionRecord_SaysNewDatabase`)
  and `ForkMigrationTests.InitSqlRegenerationTests` fail: regenerate it before the gate. On the file's user groups the step adds
  `CommContacts` to groups 1 and 2, `WorkflowSetup` and `AnalyticsDrillDown` to group 1.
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

Written on a machine without the .NET SDK: not built and not run. Committed locally, not pushed; before the push a Windows build PC runs:

1. `tools\New-InitSql.ps1`, and commits the regenerated `db/init/new-database.sql`;
2. the full build of `OpenDental.Local.slnf` (Debug | x64, [building.md](../develop/building.md));
3. `tools\run-tests.ps1 -Mode Targeted -Include RegistryTests,ForkMigrationTests,P262SchemaTests,InitSqlTests,AdoptionValidation.Tests,M201Tests,MaintenanceTests,ImagingTests -Platform x64`,
   then the gate's `-Mode Core -Platform x64 -RequireBuildOutput -Include ForkMigrationTests,AdoptionValidation.Tests` (Core leaves the
   migration and adoption suites out unless they are named; [testing.md](../develop/testing.md));
4. `python -I tools/check_doc_links.py`.
