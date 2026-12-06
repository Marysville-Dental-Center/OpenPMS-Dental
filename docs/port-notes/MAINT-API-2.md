# MAINT-API-2: maintenance routed with its release, no switch (built)

2026-12-05. Design: [maintenance-api.md](../specs/maintenance-api.md), sections 1, 5 and 10 (answer 5); the rule for every area:
[openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.1. Follows [MAINT-API-1](MAINT-API-1.md), before any release carried it.

The owner, told that maintenance waited for an office to turn it on: "Don't need a flag to turn it on. Can you make it switch at the next
release?"; "Every computer, API required"; the Areas window, "Remove it (Recommended)"; and for every later area, "When something is moved
from db to API. it's auto switched at next release. No need for extra configuration." ([decision](../decisions/owner-questions.md)).

## Done

- **Routing** (`OpenPmsDentalBusiness/Api/ApiRouting.cs`): `IsRouted` is true for every area of this build when the server serves it; it
  no longer reads a setting. A computer without an API address gets `ApiAreaUnavailableException` (`api_no_address`): "Maintenance works
  through the OpenPMS API, and no OpenPMS API address is set on this computer. Ask the administrator to set it in the connection settings
  tool (OpenPMS API)." The board and the other maintenance windows show it as they show the API down, with Retry. Nothing falls back to the
  database. `FuncIsRoutedOverride` stays for the tests, the only place the direct methods still run.
- **Earlier releases kept out:** `ApiRouting.GetStepLevel` names the fork step that comes with routing an area; maintenance's is
  `db/migrations/2026120510_api_area_switches_removed.sql`, which removes the switch rows (`ApiAreaRouted%` in `forksetting`). A computer on
  an earlier release finds the level unknown and stops at the version guard. `db/init/new-database.sql` regenerated.
- **Removed:** `ApiAreaSwitches` and its reading at start-up (`ApiConnection.ReadAreaSwitches`, `GetAreaSwitches`), the start-up check
  (`PrefL.CheckApiAreaSwitches`, exit code 144), Setup > OpenPMS API > Areas (`WpfControlsOD/Frms/FrmApiAreas.xaml`,
  `OpenPmsDentalBusiness/Api/ApiAreaSetup.cs`, its entry point, its how-to screenshot). Setup > OpenPMS API is again shown only with
  Practice settings, hidden until API-SET adds a section (UI-ORG-1). The G-MAINT-API-1 rows stay in `approved.tsv` as the record of that
  approval.

## Tests

`tests/OpenPmsApiTests/ApiAreaTests.cs`: every area of the build routed with no setting; no address, unavailable without asking the server;
each area's step is in `db/migrations`; served, not served, the API down and fail-fast as before. `ApiAreasWindowTests` removed with the
window. `tests/MaintenanceTests` (`TestDb.AssemblyInitialize`) and the how-to screenshots (`HowToScreenshots`) choose the direct path through
`FuncIsRoutedOverride`, against their scratch databases.

## For an office

Update the OpenPMS API to the release that serves maintenance first, give every computer the API's address and certificate, then update the
computers; a computer without an address cannot use maintenance. [How-to](../how-to/set-up-the-openpms-api.md#parts-of-the-program-that-use-the-api).
