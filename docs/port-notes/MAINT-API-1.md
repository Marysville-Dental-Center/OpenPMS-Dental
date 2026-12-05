# MAINT-API-1: routine maintenance on the OpenPMS API (in progress)

Design: [maintenance-api.md](../specs/maintenance-api.md). The specification's additions it waits for are requested in
[OpenPMS-Dental-API issue 1](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/issues/1).

## Done

- **One save for the item window** (design, section 4): `MaintSetup.GetPlan` (new, `OpenPmsDentalBusiness/Misc/Maintenance/MaintSetup.cs`)
  works out one Save without a window or database: the item, its checklist and fields, which lists changed, and the audit entries, with the
  texts the window wrote before. `MaintItems.SaveSetup` saves the plan: the item, the changed lists, then the entries. The item window
  (`FormMaintItemEdit`) now saves only through it; this is the call the API's `saveMaintItemSetup` replaces once the area is routed.
  Step pictures are copied before an edited item is saved, so a picture that could not be copied is left off before the steps are saved
  and logged; a new item gets its folder only once saved, so its steps are saved again without such a picture.
- The field comparison now formats the limits invariantly (the window's copy used the current culture; harmless there, as both sides
  were formatted alike).

- **The Maintenance area** (design, section 5): `ApiArea.Maintenance`, this build's first area, with its operations (the specification's
  21 and the 4 it is asked to add; until the server lists all of them, maintenance is not served). `ApiAreaSwitches` (new,
  `OpenPmsDentalBusiness/Api/ApiAreas.cs`) reads the office's switches, `ApiAreaRoutedMaintenance` in the program's settings table, once
  at start-up (`ApiConnection.ReadAreaSwitches`, from `PrefL.CheckApiAreaSwitches`), kept until the program restarts; a switch for an area
  this build does not have stops the program at start-up (exit code 144). `ApiRouting.IsRouted` is false for an area that is off and
  never asks the server; for one that is on it opens the session and is true only when the server serves every operation, else throws
  `ApiAreaUnavailableException` (not served, or not answering), never falling back to the database. `ApiFailFast` makes the calls fail at
  once for 30 seconds after the API did not answer. No routing line calls it yet, and nothing turns the switch on: both come with the
  adapters and Setup > OpenPMS API areas.
- Help > About's OpenPMS API box now says "Areas of this version that use the API: none served." when the server serves none.

- **The specification pinned** at OpenPMS-Dental-API 69f9d67 (`tools/api-client/spec-pin.txt`), with the 26 maintenance operations in
  `operations.txt` and their types generated (`ApiModels.g.cs`: `MaintItemSetupRequest`, `MaintItemSetup`, `MaintWorkDays`,
  `MaintWorkDaySettings` and the tables' own).

## Tests

`tests/MaintenanceTests/MaintSetupTests.cs`: the plan for a new, unchanged, edited and picture-only save; every field setting counted as a
change, the same text in another culture; and on a scratch database, a new item then an edit, saved with one audit entry each and the
unchanged fields not rewritten.
`tests/OpenPmsApiTests/ApiAreaTests.cs`: the switches (only `1` is on, keys without case, unknown areas and the start-up message); an area
that is off never asks; on and served, else unavailable (not served, capabilities unreadable, another major version, its part turned off);
the API down, then failing fast for 30 seconds and trying again; a refusal or a missing address does not fail fast. API-0's routing and About
tests updated for the first area.

## Still to do

Paused on 2026-12-04 at the owner's choice ("Pause MAINT-API") until the API serves maintenance; the owner then asked to build the program's half
now ("now you've written the API spec. you can build OpenPMS now?"), tested against the fake API. The API's implementation builds its
side from its own design.

Setup > OpenPMS API areas with its gallery (it warns to turn an area on only once every workstation runs this release), the coverage test
and the write guard (design, section 5), `ApiMaintenance` and its mapping, the routing lines, the fake API's maintenance operations, the
board's unavailable line with Retry, and the docs; the routing lines and the specification pin wait for the API's additions.
