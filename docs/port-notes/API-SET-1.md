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

**The program's side of the catalog** (part 2; specification pin `b72c4c7`, from SREL-1):

- **Client** (`ApiSettingsCatalog.cs`): `getSettingsCatalog`, `getSettingValues` (its `ETag` kept per part, resource
  `/settings/values?Part=<part>`) and `updateSettingValues` (`If-Match`, only the keys changed; never sent without the `ETag` of a read);
  `412` as "changed on another computer", `422` by each key's label (`GetSaveProblem`); `listSpeechReviewAssistants` and
  `setSpeechReviewAssistants` with their own `ETag`. A part is served when the capabilities list the three operations; a part turned off
  (`Enabled=false`) or with only constants says so in staff words. `operations.txt` adds the five operations and drops the eight deprecated
  settings operations (`getCommSettings`, `updateCommSettings`, `getFrontdeskSettings`, `updateFrontdeskSettings`, `getWorkflowSettings`,
  `updateWorkflowSettings`, `getMaintWorkDaySettings`, `updateMaintWorkDaySettings`); the generated client regenerated.
- **Rows** (`ApiSettingsEditor`, `ApiSettingReferences`): drawn from the catalog when a window opens, groups in order; types Integer (unit,
  limits), Boolean, Duration (`h:mm:ss`), Text, TextList, Choice, Weekdays, Reference and ReferenceList; pickers for User, Provider,
  Clinic, Operatory, AppointmentType, TaskList, Definition (by category), Carrier, EFormDef and DiseaseDef from the program's caches, a hidden
  record marked; Derived entries shown with their value and where they are set; Constant entries not shown; an unknown type, record kind or
  entry kind, or a value not of its type, read only and never sent. Each entry's permission is checked before a save.
- **Windows** (`ApiSettingsView.cs`: `ApiSettingsWindowData`, `ApiSettingsGridView`, `ApiSettingsTab`; `FrmApiSettingEdit` rewritten for
  every type, with a combo box or a checked list for records and choices): **Setup > CRM** (part Comm; `CommPracticeSettings` for the CRM's
  own use of the values), **Front Desk Devices**' Settings tab (part Frontdesk), the **Workflow** window's Settings, its Alert task section
  (part Workflow, `WorkflowSettingsCatalog` turning the rows into the window's schema form), maintenance's **work days** (part Maintenance,
  weekday names, `ApiMaintenance.ToWeekdays`/`ToWeekdayNames`), and Open Dental's **Setup > eForms** with **Settings** (part Forms) and
  **Patient App** (part PatientMe) tabs, shown only with an API address; without one the window is Open Dental's list of forms.
- **Removed:** `FrmApiPracticeSettings`, `ApiPracticeSettings`, `ApiField` and its schema tables, the Setup > OpenPMS API submenu and its
  Practice settings entry ([ui-organization.md](../specs/ui-organization.md) #3 and #41; `entry-points.tsv`).
- **Tests** (OpenPmsApiTests): `ApiSettingsCatalogTests` (read, save with `If-Match`, `412`, `422`, `403`, not served and turned off, each
  type and reference kind, Derived and Constant, unknown kinds, review assistants, work days), the CRM's, front desk's, workflow's and
  maintenance's settings tests moved to the catalog, `EFormsWindowGallery` (the tabs, the layout audit, the gallery and the how-to
  pictures); the fake API's `FakeSettingsApi` serves a catalog for every part.
- **How-to:** [set up patient forms and the Patient App](../how-to/set-up-patient-forms-and-the-patient-app.md).

## The owner's answers (2026-12-07)

- **The acting user** (`Workflow.ActsAsUserNum`) needs **Security Admin**, as before: the catalog entry carries that permission of its own
  (OpenPMS-Dental-API-Service's catalog design f9e1d49, for its own session to build). The program follows the catalog's permission
  (`FakeSettingsApi` serves it; `ApiSettingsCatalogTests` checks that Workflow Setup alone does not save it).
- **Setup > eForms without an API address** shows no tabs, as built.

## The pictures (2026-12-07)

Gallery G-API-SET-1, approved by the owner on 2026-12-07 (its 112 pictures in `tests/WindowChecksTests/UiApproved/approved.tsv`),
made on a connected desktop: before at 63d0886bd (the commit before part 2), after at 5ffd5b798; the
OpenPmsApiTests galleries (`OPMS_APISET1_GALLERY`, `OPMS_CRM1_GALLERY`, `OPMS_API1_GALLERY`, `OPMS_API2_GALLERY`). The how-to's three
screenshots are in. The audit before the owner's review found and fixed three faults:

- **The galleries drew ui:Grid's dynamic-width column at its 20 DIP minimum** (a value two letters wide, wrapped letter by letter): the grid
  fits that column 150 ms after its size changes, and `WpfGalleryKit.Render` drew before the timer ran. It now runs the dispatcher for
  400 ms first, as the open window does; the program was right.
- **ui:Grid cut the descenders of a wrapped row's last line** (g, p, y under the row's lower gridline), at 100% and 150%, in every WPF grid
  with wrapped rows (the CRM's history and texts, these tabs, the Workflow window's templates): a wrapped row took its text's height
  truncated, without the gridline's pixel a single line has. It now takes it rounded up plus 1, as a single line does.
- **The fake catalog's placeholder carrier** named how the value is made in `DerivedFrom` ("made by the OpenPMS API on first need"), shown
  as "set in made by ..."; the specification has `DerivedFrom` say where staff change it, so it now names Lists > Insurance Carriers. The
  service's catalog design says the same entry is "made by the service on first need": its `DerivedFrom` must name a place too.

## Left

- API-SET-2 (forms' due rules, minors in the form) and API-SET-3 (online scheduling) as the design says.
