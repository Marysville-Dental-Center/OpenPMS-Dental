# Port note: DEVSET (a sensor's driver settings saved per device in the database)

Why: the owner's decision of 2026-11-24 (roadmap, "A sensor's driver settings saved per device in the database") and the decisions of
2026-11-26 (a "Shared" tick per `Source.*` row, on by default, hardware identifiers unticked; `Bits`, `ByteOrder16` and `Polarity` shared).
Design: [specs/sensor-settings-per-device.md](../specs/sensor-settings-per-device.md). It builds on [IMG-SRCSET](IMG-SRCSET.md).

## What changes

1. **Storage** (`OpenPmsDentalBusiness`):
   - the fork-only table `imagingdevicesetting`, declared in `ImagingDeviceSettingTables` (a `ForkTableSet`), created by the **SQL step**
     `db/migrations/2026112901_imaging_device_settings.sql` (level 2026112901; 2026112902 to 2026112909 kept). The design reserved
     2026112601, which step 2026112801 has since passed; a new step must be above every level. The step's one statement is
     `CREATE TABLE IF NOT EXISTS` followed by the declaration, character for character, which a test holds it to;
   - table class `ImagingDeviceSetting`, generated CRUD `ImagingDeviceSettingCrud` (xCrudGenerator);
   - `ImagingDeviceSettings`: `GetForDevice`, `Save` and `DeleteForDevice`, Middle Tier aware, every statement with parameters on a
     connection of its own (`DbConnectionSecurity.NewMySqlConnection` of the program's connection string). `Save` checks Setup on the server,
     takes the named lock `opms_imagingdevicesetting_N` (`GET_LOCK`, 10 s), compares the signature of the rows the computer loaded (their
     numbers, keys, values and edit times) with the rows under the lock, deletes, updates and inserts value rows, writes `Stored` last with a
     new time, writes the Setup security-log entry, and releases the lock. `ImagingDevices.Delete` deletes the device's rows;
   - `db/init/new-database.sql` regenerated (`tools/New-InitSql.ps1`; `python -I tools/initsql.py check`: byte for byte), the adoption rule
     `TableAdded imagingdevicesetting`, the migrations README and the adoption runbook's fork-table list.
2. **The rows as untrusted text** (`ImagingCapture/Settings/DeviceSettingsState.cs`): only `Bits`, `ByteOrder16`, `Polarity` (their allowed
   values), `Source.Section.Key` keys (SourceSettingsSchema's characters), `PerComputerKeys` and `Stored=1`; no control characters, no `;` or
   `=` in a driver value, the driver text within `TwainSourceSettings.TextBytesMax`; a key both shared and per computer, a row of another
   device, or more than 200 rows refuse the device's values as a whole, with the reason. `DeviceSettingsKeys.IsSharedByDefault` is the
   spec's rule for the first tick.
3. **The device hash and entry** (`DeviceSettingsHash`, `DeviceSettingsLogEntry`): `capture-device-settings/1` over the image keys
   (GatedSettingsHash's normalisation and defaults), the shared `Source.*` values and `PerComputerKeys`; the entry has its own prefix
   ("Capture device settings saved (capture-device-settings/1): "), the hash, the previous hash, the computer, the changed keys and the
   saved values. Every computer checks the database against the latest entry of any computer.
4. **The effective settings** (`DeviceSettingsView`): a pathless copy of capture.ini (`LocalCaptureConfig.CreatePathlessCopy`; `Save` on it
   fails) with the stored device's shared keys from the database and the file's values of those keys removed, even where the database has
   none. A `Source.*` key is per computer when it is in `PerComputerKeys`, or when the database has neither a value nor a tick for it and it
   looks like a hardware identifier. Without `SettingsCap` in this computer's file, the shared driver values are left out (the image keys
   still apply). Status: NotStored, Verified, ChangedOutside, Invalid, Unknown; only the first two let a source open.
5. **The readers**: the capture session (`CaptureSessionLauncher` refuses with "The driver settings of this device were changed outside
   Open PMS - Dental; review them in Setup." and logs the leftover line; the options and `CaptureSessionSetup.Config` are the effective
   settings), Test capture (`TestCaptureModel` with the view: the sensor software does not open while the values are not usable; the settings
   text shows the database's part), the recovery filer (a capture of a device whose values are not usable is filed as its 8-bit copy), the
   bit-depth decision (through the options and the record's pair). `CaptureSettingsValidator` checks the texts the screen shows, which are
   the effective values. The 32-bit helper gets the options the 64-bit program built and needs no change; the EZTwain facade sends no
   `Source.*` keys and is unchanged.
6. **Test capture's record**: `deviceSettingsHash=<hash>` when the device is stored (`CaptureVerificationRecord.DeviceSettingsHash`); a record
   with it matches only while the device's shared settings have that hash (`CaptureRecordMismatch.DeviceSettings`); a record without it
   reads as before. A changed `Bits`, `ByteOrder16` or `Polarity` also changes the image settings hash, as before.
7. **Capture settings** (`CaptureSettingsModel`, `FrmCaptureSettings`):
   - a **Shared** column ("all computers" for the image keys, an X for a ticked driver setting), a tick under the list (**Shared: every
     computer uses this value**, also a click in the column), the reason in the help of a row that starts unticked;
   - the notice under the file line (52 px, three lines): the move ("These settings are kept on this computer only. Saving moves the ones
     marked Shared to the database, for every computer."), leftovers ("capture.ini on this computer still has driver settings for this device,
     which are no longer used; Save removes them."), keys without a saved tick, a computer without `SettingsCap`, or values changed outside
     naming the settings ("The shared setting Source.Sensor.XRaySource of this device was changed outside Open PMS - Dental; review it in
     Setup. Saving repairs it.", the plural for several); the window grows from 720 to 776 px and the controls below the notice move down 56 px;
   - **Save**: the database first (only when the device is not stored yet, a value or tick changed, or the values are not the ones of the
     latest entry: the repair), then capture.ini (shared keys removed with `LocalCaptureConfig.Remove`, per-computer values set), then the
     file's entry with the file's new hash; a refusal of the database (rows changed since, the lock) saves nothing and asks to reopen. The
     confirmation lists the moves.
8. Docs: the spec (level, SQL step, status), `imaging-capture-design.md` 9.3, the admin runbook (sections 6 and 15), the new how-to
   [share-sensor-settings.md](../how-to/share-sensor-settings.md), [take-x-rays.md](../how-to/take-x-rays.md), the how-to index, the
   screenshots README, the migrations README, the adoption runbook, the roadmap and the release notes.

## Decisions taken here (conservative; the first three confirmed by the owner on 2026-11-29)

- **A refusal is a refusal, not safe values.** Values changed outside (or rows that are not valid, or a database that cannot be read) stop
  the capture session (Refused), keep Test capture from opening the sensor software, and file a recovered capture as its 8-bit copy. The
  spec says the source does not open; the per-computer check's "safe values and the legacy loop" path is not used for the device's values.
- **Every Capture settings save stores the device** when the program has the database store, as the spec says for a device without keys
  ("the first save stores the device"), also a save that only edits `[Keys]` or `[Sounds]`. The confirmation lists what moves.
- **A key without a saved tick on a stored device** (a setting the driver describes later, or one only another computer's file has): its
  first state is the rule's; Capture settings shows this computer's value and says that a save moves it ("Some driver settings on this
  computer have no Shared tick saved yet"); until then the session ignores a shared-by-rule file value, as the spec's effective view says.
- **Unticking a key** makes it per computer everywhere. A leftover value of that key in another computer's capture.ini (one its last save did
  not remove) then applies there again; the leftover notice on that computer asks for a save first.
- **A shared row with an empty value** is stored as no row (the spec: one row per shared key with a value); a hardware-looking key ticked
  shared with an empty value comes back unticked by the rule.
- **The tick needs the database store**: without it (tests, a build without the database) the screen edits capture.ini as before.

## Tests

- `tests/ForkMigrationTests/ImagingDeviceSettingStepTests.cs` (+5): the SQL step's level, file and name, above every earlier level; its
  statement is the declaration character for character; the fork table and its class; the adoption rule, README, spec and
  `new-database.sql`; on an empty scratch database the table as declared, a second run changing nothing, the unique key without case.
- `tests/ImagingCaptureTests/DeviceSettingsTests.cs` (+11): the first tick by name and value; valid and refused rows; the canonical text and
  what changes the hash; the entry's round trip and the latest of any computer; the effective view (stored, not stored, no SettingsCap, the
  pathless copy, the file hash unchanged); the check (no entry, changed, unknown); the record's pair and a stale record in the decision.
- `tests/ImagingCaptureTests/DeviceSettingsModelTests.cs` (+10): the Shared column and the move notice; the first save (rows, Stored last,
  the file, both entries); a device without keys; ticking and unticking; another computer's leftovers and their removal; a computer without
  SettingsCap; values changed outside shown and repaired; the concurrent-save and lock refusals; the launcher refusing and then running with
  the database's values; Test capture not opening.
- `tests/ImagingCaptureTests/Db/DeviceSettingsDbTests.cs` (+7, database): parameters with awkward values, Stored last, the entry; the
  signature refusal; the named lock (held elsewhere: refused after 10 s; released after a save); unique key, length and row limits, the Setup
  permission; deletion with the device; the fork table and the verifier; Capture settings moving a device through the real stores.
- `tests/ImagingDeviceManagerTests/LocalCaptureConfigCopyTests.cs` (+3): the pathless copy; `Remove` in every block of a section; a remove
  applied to the file as it is when saved.
- `tests/ImagingCaptureTests/CaptureSettingsGallery.cs`: the gallery (opt-in) and the layout audit (+1, always): the window in three states,
  laid out without drawing: every control inside the window, no overlap, no label's text cut. It found the notice cut at two lines.

## Gallery (G-DEVSET)

Drawn on a connected desktop (WPF draws nothing on a disconnected one; the test is then inconclusive): the before pictures by the lead from
the commit that drew the window before DEVSET, the after pictures and the how-to picture by `CaptureSettingsGallery` with
`OPMS_DEVSET_GALLERY` and `OPMS_UI_DOC_SCREENSHOTS`, in the lead's gallery folder G-DEVSET (`before`, `after-fix`, `howto-fix`):
`capture-settings-device-`, `capture-settings-device-stored-other-computer-` and `capture-settings-device-changed-outside-` at `100` and
`150`. The how-to picture is [docs/screenshots/howto-capture-settings-shared.png](../screenshots/howto-capture-settings-shared.png).

The lead's audit of the first after pictures found two things, fixed on branch `devset-gallery-fix`:

- **The Note column squeezed to 20 px**, its header cut, the columns ending well short of the grid. The harness raised the window's Load
  before laying it out, so the grid filled its columns while its ActualWidth was 0 and the dynamic Note column got its minimum; the
  grid recomputes only on a size change after a timer the off-screen drawing never runs. The before harness had attached the window to its
  hidden HwndSource first. The program raises Load after the Frm is laid out (FrmODBase, Loaded then Load), so the window itself was right.
  The harness now lays the window out before Load, and the layout audit checks that the columns fill the grid and are as wide as their
  headers (it failed on the old harness).
- **The changed-outside sentence** named the keys in brackets after the sentence. It now names them in it: "The shared setting
  Source.Sensor.XRaySource of this device was changed outside Open PMS - Dental; review it in Setup. Saving repairs it." (the plural for
  several; "its Shared ticks" for PerComputerKeys; the general sentence when the rows have no entry).

The harness also shows the program's capture.ini path in the file line instead of the run's temporary folder, which named the Windows user.

## Checked

Full build of `OpenDental.Local.slnf` (Debug | x64): 0 errors. `tools/New-InitSql.ps1` regenerated `new-database.sql` (463 tables);
`python -I tools/initsql.py check`: byte for byte; `tools/test_sql_tools.py`: 11/11; `python -I tools/check_doc_links.py`: no broken link.
Targeted x64: ImagingCaptureTests 938/941 (3 skipped), ImagingTests 176/176, ImagingDeviceManagerTests 597/597, RegistryTests 45/45,
InitSqlTests 26/26. The gate (`-Mode Core -Platform x64 -RequireBuildOutput -Include ForkMigrationTests,AdoptionValidation.Tests`): 127
assemblies, 11478 passed of 11655, 0 failed, 177 skipped (ForkMigrationTests 70/72, AdoptionValidation.Tests 70/70, ImagingCaptureTests
938/942, Helper32Tests 122/122).
