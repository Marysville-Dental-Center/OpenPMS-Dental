# MAINT-API-1: routine maintenance on the OpenPMS API (built)

Design: [maintenance-api.md](../specs/maintenance-api.md). The specification's additions it waits for are requested in
[OpenPMS-Dental-API issue 1](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/issues/1).

**Changed by [MAINT-API-2](MAINT-API-2.md)** (owner, 2026-12-05), before any release carried it: the office-wide switch
(`ApiAreaSwitches`, `ApiAreaRoutedMaintenance`), Setup > OpenPMS API > Areas (`FrmApiAreas`, `ApiAreaSetup`) and the start-up check (exit
code 144) described below were removed; maintenance routes with its release on every computer. The rest stands.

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
  once for 30 seconds after the API did not answer (since [PERF-FIX](PERF-FIX.md): until the API answers again, rechecked in the
  background). No routing line calls it yet, and nothing turns the switch on: both come with the
  adapters and Setup > OpenPMS API > Areas.
- Help > About's OpenPMS API box now says "Areas of this version that use the API: none served." when the server serves none.

- **The specification pinned** at OpenPMS-Dental-API c12aa9a (`tools/api-client/spec-pin.txt`; 69f9d67 added the operations, a0f921b
  made the setup's steps and fields their own types, c12aa9a corrected the Pass/Fail values to "1" and "0" and says a setup save's `Item`
  is the whole item), with the 26 maintenance operations in `operations.txt` and their types generated (`ApiModels.g.cs`).
- **The adapter** `OpenPmsDentalBusiness/Api/ApiMaintenance.cs`: one method per business method, the mapping both ways (the API's null to
  the schema's sentinels, dates without time, enum names checked: an unknown one is refused, never guessed), lists read page by page, the
  item's and the work-day setting's ETags kept in the session's `ApiETags` for `If-Match`, a 409 on delete as the program's message, the
  corrective-actions rule checked before a completion is sent, and a correction worked out with the direct mode's plan and sent whole.
- **The routing lines** in every business method of the five tables and the work days (`MaintItems`, `MaintSteps`, `MaintFields`,
  `MaintRecords`, `MaintRecordValues`, `MaintWorkDays`), after the Middle Tier check. In routed mode the API writes every audit entry;
  so each mode writes it once, recording's and deleting's entries moved from the windows into `MaintRecords.Insert` and
  `MaintItems.Delete`.
- **The windows** (board, history, item, completion, work days) show an `ApiException`'s message when the API cannot be used, refuses a
  change (422) or the item changed on another computer (412); the board offers Retry. The alert thread already logs and keeps going.

- **Setup > OpenPMS API > Areas** (`WpfControlsOD/Frms/FrmApiAreas.xaml`, its rules in `OpenPmsDentalBusiness/Api/ApiAreaSetup.cs`): one
  row per area of this build with whether the API serves it (read from its capabilities on a background thread; "Unknown" when it does
  not answer) and whether it is on ("here after a restart" while this workstation still runs with the old switch). **Turn on** only while
  the API serves the area, after a question that says every workstation must run this release or later; **Turn off** at any time. Saved
  through `ForkSettings.Save` under Security Admin (the permission checked there, the log entry, the signal). Setup > OpenPMS API is now
  shown with an API address (Practice settings stays hidden until API-SET; ui-organization.md #3). Gallery at 100% and 150% in four states
  (`ApiAreasWindowTests`, `OPMS_MAINT_API_GALLERY`), audited; how-to section in
  [set-up-the-openpms-api.md](../how-to/set-up-the-openpms-api.md#parts-of-the-program-that-use-the-api).

## Tests

`tests/MaintenanceTests/MaintSetupTests.cs`: the plan for a new, unchanged, edited and picture-only save; every field setting counted as a
change, the same text in another culture; and on a scratch database, a new item then an edit, saved with one audit entry each and the
unchanged fields not rewritten.
`tests/OpenPmsApiTests/ApiAreaTests.cs`: the switches (only `1` is on, keys without case, unknown areas and the start-up message); an area
that is off never asks; on and served, else unavailable (not served, capabilities unreadable, another major version, its part turned off);
the API down, then failing fast for 30 seconds and trying again; a refusal or a missing address does not fail fast. API-0's routing and About
tests updated for the first area.

`tests/OpenPmsApiTests/MaintenanceApiTests.cs` with `FakeMaintenanceApi.cs`: the business methods routed, with no database (the write
guard): setup create and save in one request each with the numbers set back and the API's audit entries; 412 on a stale item; an update
sending only the changes and null to clear; recording refused before sending without corrective actions, then recorded and read back;
a correction by the recorder, refused for another user, nothing sent when nothing changed; delete refused with the program's message
after a completion; 130 items read in two pages; the work-day setting with its ETag and 412, and the calendar's range; the mapping's
sentinels and an unknown enum name. `tests/MaintenanceTests/ApiRoutingCoverageTests.cs`: every method of the program that reads or
writes the five tables routes first. `tests/OpenPmsApiTests/ApiAreasWindowTests.cs`: the Areas window's rows and texts, turning on
only while served, the questions, and its layout audit in every state. `MaintSetupDbTests.Insert_And_Delete_WriteTheirOwnAuditEntries`: the moved entries.

## Still to do

Paused on 2026-12-04 at the owner's choice ("Pause MAINT-API") until the API serves maintenance; the owner then asked to build the program's half
now ("now you've written the API spec. you can build OpenPMS now?"), and every step of it ("Go build everything on OpenPMS for all
steps"), tested against the fake API. The API's implementation builds its side from its own design.

The owner approved the Areas window's gallery on 2026-12-05 (`approved.tsv`, G-MAINT-API-1). The API's implementation serves all 26 operations
(2026-12-04, at the specification's c12aa9a); a 409 `item_busy` (another save held the item) shows its own message, only
`has_completions` becomes the program's delete message. Since MAINT-API-2 there is nothing to turn on: an office updates its API to that
release, with the database permissions its release notes list, before its computers get the release that routes maintenance.
