# API-SET-1: practice settings from the API's catalog

Package API-SET-1 of [api-practice-settings.md](../specs/api-practice-settings.md) (section 7). It is built in parts; this note says what
is done and what is left.

## Done

**The specification** (OpenPMS-Dental-API 6a46375, 2026-12-07): the settings catalog (`getSettingsCatalog`,
`getSettingValues`, `updateSettingValues`, the event `settings.updated`), the speech review assistants' own list, the seven settings objects
deprecated, and `PatientServicesSetup` in place of `EServicesSetup` on the forms and scheduling rules and the patient part's settings. The
API's implementation design, every entry with its kind and default: OpenPMS-Dental-API-Service `docs/settings-catalog.md` (bb7c2f5).

**The specification pin** (API-PIN3): `tools/api-client/spec-pin.txt` moved from `51454e3` to OpenPMS-Dental-API `aec6844` (the settings
catalog and the scheduling releases), the generated client regenerated; only its header changed, since no operation the program calls
changed. OpenPmsApiTests and NoHqTests pass as before.

**The permission Patient Services Setup** (design section 6):

- `EnumPermType.PatientServicesSetup` = 10206 in the OpenPMS API range ([FORK-ENUMS.md](FORK-ENUMS.md)), described "Patient Services
  Setup"; 10204 and 10205 are the specification's `SpeechDictate` and `PredeterminationDecide`.
- Security tree: Main Menu > Setup, between Dental School and Schedules.
- Fork migration step 2026120701 (`db/migrations/2026120701_patient_services_setup.sql`) gives it to every user group that holds Setup,
  once, FKey 0 and no date limit; its rule `PatientServicesSetupGrant` in `ApiPermissionSteps.cs`, which `migration-preview` and adopt's row
  check share ([openpms-api-permissions.md](../specs/openpms-api-permissions.md), sections 5 and 6). `db/init/new-database.sql` regenerated.
- Tests: `RegistryTests` (`ApiPermissionTests`: number, description, tree place, the rule on synthetic rows, the step's level and docs;
  `ForkEnumRangeTests`), `ForkMigrationTests` (`ApiPermissionGrantStepTests`: the SQL step on synthetic groups and on the new database's
  groups).

## Left

The program's side of the catalog: sections drawn from the catalog with the record pickers; Setup > CRM, Front Desk Devices, the Workflow
window's Settings and maintenance's work days moved to it; Open Dental's Setup > eForms with the Settings and Patient App tabs, and the
unused Setup > OpenPMS API > Practice settings window removed (design section 4, revised 2026-12-07); the save checks of Patient Services Setup; the gallery and the how-to. It starts once the API serves the catalog.
