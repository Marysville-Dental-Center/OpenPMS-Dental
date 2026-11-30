# Port note: API-1 (Front Desk Devices)

Why: package API-1 of [the program's API mode](../specs/openpms-api-mode.md) (section 8): the practice's shared devices, their settings and
the staff PINs for them in the program, on the owner's decisions of 2026-11-29 (section 3.8: the shared devices are the practice's, a PIN
is the person's, PINs are assigned by the API and shown once, "Get a new PIN for the shared devices" for oneself, an administrator for
another user). Design: section 3.8, "API-1: how it is built"; reviewed once by a read-only reviewer (13 findings, applied before the code;
the list is at the end of section 9). How-to: [manage the front desk devices and PINs](../how-to/manage-front-desk-devices.md).

## What it does

- **The pin moved.** API-0's pin (`48f76936`) predates the PIN operations: `tools/api-client/spec-pin.txt` now pins the specification's
  main at `2ef99f91d30a560b5554b8a77d706e0b0d824ec5` (`1.0.0-draft`, bundle SHA-256
  `147e2f9c1d8f1a35afbb8359f8ecb6cec6a8f917dff855de72d119defdbb1a1c`); `operations.txt` adds the fourteen front desk operations and
  `ApiModels.g.cs` is regenerated (API-0's types are unchanged by the move). **For the merge:** CRM-1 adds its communication operations at
  the old pin; the lead regenerates once at merge with both lists (`python tools/api-client/generate_api_client.py`, then `--check`).
- **The generator** also writes `ApiNullableFields` (per request type, the fields whose schema allows `null`) and `ApiSchemaFields` (for the
  request schema of every listed `PUT` named `...Settings`, its fields in the schema's order with type, format, `null`, minimum, maximum and
  default; no descriptions). `ApiField` is the hand-written type of a row.
- **The transport** (`ApiTransport`, `ApiCall`): `NullFields` writes named members as `null` (a `PUT` sends only its changes; `null` clears
  one), refused before sending for a field whose schema does not allow `null` or that is also set; `IsAnswerSecret` clears the answer's
  bytes and the read buffers once read (the two PIN assigns and the enroll code).
- **The adapter** `ApiFrontDesk` (`OpenPmsDentalBusiness/Api/ApiFrontDesk.cs`): devices (paged by `Offset`/`Limit=1000`, at most 10 pages,
  duplicates removed, a cut list said), one device read alone for its `ETag`, a partial update with `If-Match`, revoke and unlock (the
  `ETag` forgotten), enroll codes (lifetime from the answer's `Date`), settings with their `ETag` (the `PUT` answer's kept), PINs (never a
  PIN), disable, sessions, `getFrontdeskPinMe`, and the two assigns, sent once (`IsRetryAllowed=false`) and returned in a `FrontDeskNewPin`
  that nothing keeps. `FrontDeskMessages` (`412`, `404`, `429 too_many_new_pins` with `Retry-After` in minutes, `403 staff_required`, the API
  down, a lost assign answer), `FrontDeskText` (the grids' cells and lines), `FrontDeskDeviceChange` (only what changed; a role not offered
  kept), `ApiPracticeTime` (the practice's IANA zone through Windows' ICU, `icu.dll`, because the program runs in NLS mode),
  `ApiSettingsEditor` (`ApiSettingsEditor.cs`: rows from a field table, values checked against it, the changes only; a field the table does
  not have is shown read-only and never sent) and the `FrontdeskSettings` partial with `[JsonExtensionData]`.
- **The windows** (WPF, `WpfControlsOD/Frms`): `FrmFrontDeskDevices` (Devices, PINs, Open sessions, Settings; a message in place of the tabs
  when the server does not offer them or cannot be reached), `FrmFrontDeskEnroll` (New device: the code once, in the new display font
  `UiTheme.FONT_SIZE_WPF_DISPLAY`), `FrmFrontDeskDeviceEdit`, `FrmApiSettingEdit` (one setting by its kind), `FrmFrontDeskPin` (a new PIN for
  oneself or another user, shown once; nothing closes or repeats while the call is in flight; no copy command; cleared when closed). The PIN
  and enroll code windows are excluded from screen capture (`SetWindowDisplayAffinity`, `WDA_EXCLUDEFROMCAPTURE`).
- **The menus** (`FormOpenDentalMenus.cs`, `FormOpenDental.cs`): Setup > **Front Desk Devices** (Security Admin) and File > **Get a new PIN
  for the shared devices**, shown only on a computer with an API address, set both ways at start-up and every sign-in
  (`RefreshMenuFrontDesk`, no network), checked again on click.
- **No new static state**; the windows take a `FrontDeskWindowData` (the program's from `ForThisComputer`, the gallery's fictional).

## Tests

`tests/OpenPmsApiTests` (the fake API's front desk part in `FakeFrontDesk.cs`, hooked into API-0's `FakeApiServer`):

- `FrontDeskTests`: served or not, and the practice's zone found; paging over three pages, duplicates removed, cut at ten; a partial device
  update with `If-Match`, the clinic cleared by an explicit `null`, `412` to its message, an empty change refused; `NullFields` refused for
  `Name` and for a field both set and cleared, unsent; revoke and unlock forget the `ETag`; the enroll code (no `ClinicNum` with clinics off,
  the lifetime, no log line); settings (the unknown field shown and never sent, only changes sent, the `PUT` answer's `ETag` used for a second
  save, an explicit `null`, `412`, `422 alert_above_cap`); `403` without Security Admin; a new PIN for oneself and for another user, the PIN
  in no log line, no `ApiETags` entry, no request and no field of the adapter, session, transport or ETag store; a lost assign answer sent
  once, with its message; `429` with `Retry-After` in minutes; the messages; the practice's time zone and bad zone names; the field table
  against the settings type; no address in the test host, and the menu code's conditions.
- `FrontDeskTextTests`: labels from names, rows in the schema's order then the unknown ones, values checked against the schema, the user
  list with a hidden user, the grids' cells, the PIN state, a device change, the setting's hint.
- `FrontDeskWindowGallery`: the layout audit of every window in 21 states (clinics on and off) runs everywhere; the PIN window drops the PIN
  when closed; the gallery and the how-to pictures are opt-in.

Gate (2026-11-29): a full build of `OpenDental.Local.slnf` (x64, no errors) and `tools/run-tests.ps1 -Mode Core -Platform x64
-RequireBuildOutput`: 126 assemblies, 11,595 tests, 11,474 passed, 0 failed, 121 skipped (the opt-in pictures and checks).

## The gallery

Opt-in, on a connected desktop, one test at a time:

```powershell
$env:OPMS_API1_GALLERY = "$env:TEMP\api1-gallery"          # <window>-<state>-100.png and -150.png
$env:OPMS_UI_DOC_SCREENSHOTS = "$PWD\docs\screenshots"     # howto-front-desk-devices.png, howto-front-desk-pin.png (a full path)
vstest.console.exe tests\OpenPmsApiTests\bin\Debug\OpenPmsApiTests.dll /Platform:x64 /TestCaseFilter:"FullyQualifiedName~FrontDeskWindowGallery"
```

Drawn on 2026-11-29 on a connected desktop, 21 states at 100% and 150% (42 pictures, `<window>-<state>-<100|150>.png`, kept outside the
repository for the owner's review). The windows are new, so there is no "before". The audit of the first drawing found: the grids' one
dynamic column drawn a few pixels wide (Roles, Who, Value wrapped letter by letter), so every column now has a fixed width and the window is
1100 wide; Edit Setting's label column cut "End employee session after punch" (now 220 wide); an empty band over the PIN window's Close
(the window 16 px shorter); the enroll code high in its window (centred) and, with clinics off, under Close (moved up; a state of its own).
The second drawing has none of them; the layout audit found the same label cut and the tab headers' designed overlap (tab headers are no
longer audited as controls). The PIN in the pictures is `123 456` (a straight run the API never issues) and the code
`EXMP-LCDE-2345`, both fictional. No approval was added to `tests/WindowChecksTests/UiApproved/approved.tsv`: the owner reviews the gallery
first.

## Not done here

- Refreshing on the API's `frontdesk.device.*` events (the event stream is API-2's); the devices' own operations; the time clock.
- Setup > OpenPMS API's line "nothing but Test is sent to the API" is API-0's window, which API-0b removes.
- Questions for the API's session (section 9): a repeated `Idempotency-Key` for the assigns; revoked devices in a list without `State`;
  practice-wide lists for a session opened in a clinic; the time clock's settings marked deprecated.
