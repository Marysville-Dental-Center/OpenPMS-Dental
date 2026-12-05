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

## Tests

`tests/MaintenanceTests/MaintSetupTests.cs`: the plan for a new, unchanged, edited and picture-only save; every field setting counted as a
change, the same text in another culture; and on a scratch database, a new item then an edit, saved with one audit entry each and the
unchanged fields not rewritten.

## Still to do

The first-area machinery (design, section 5), `ApiMaintenance` and its mapping, the routing lines, the fake API's maintenance operations,
Setup > OpenPMS API areas with its gallery, and the docs; the routing lines and the specification pin wait for the API's additions.
