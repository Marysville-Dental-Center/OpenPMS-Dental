# UPDATE-SETUP: Update Setup without Open Dental's unused update settings

Status: **decided** (owner, 2026-12-13, "Consolidate (Recommended)";
[owner-questions.md](../decisions/owner-questions.md#update-svc-signature-update-setup-and-galleries-g-update-check-and-g-perf-fix-2026-12-13)),
**built** ([port note](../port-notes/UPDATE-SETUP.md)). It follows [UPDATE-CHECK](update-check.md), whose gallery showed Update Setup with
an empty band of about 160 pixels at the top, where Load hid Open Dental's update-server settings.

## 1. What goes

Update Setup (Setup > Update Setup, or Help > Update > Setup) loses the settings that only its own Load and Save read. Their preference
rows stay in the database unchanged: the window no longer reads or writes them, and nothing else does (section 3).

| Control | Preference | Shown before |
|---|---|---|
| Server Address for Updates | `UpdateServerAddress` | no (hidden by Load) |
| Website Path for Updates | `UpdateWebsitePath` | no (hidden by Load) |
| Web Proxy group: Address, UserName, Password | `UpdateWebProxyAddress`, `UpdateWebProxyUserName`, `UpdateWebProxyPassword` | no (hidden by Load) |
| Show buttons for msi, and its note | `UpdateShowMsiButtons` | no (hidden by Load) |
| Simultaneously update other databases, and its note | `UpdateMultipleDatabases` | yes, though nothing used the list |

`HideUnusedSettings` goes with the controls, and so does Save's "No spaces allowed in the database list" check.

## 2. What stays

- **Update Notification Time** and **Change**: `UpdateDateTime`, read by the main window's title countdown
  (`PatientL.MainTitleUpdateCountdown`); Change still saves it at once.
- **Recopy** and its line: publishes this build into the database.
- **Check for a new version every** _n_ **minutes** (UPDATE-CHECK, the program's setting `UpdateCheckMinutes`).
- Since UPDATE-SVC, two rows under it: **Update server** (the name, read-only, with where it is set) and **Release key** (its fingerprint,
  with Create or Replace Release Key); the window is 739 x 275 ([update-service.md](update-service.md) section 4.1).
- **The update server name** (`WebServiceServerName`) is not edited in this window: it is **Update Server** in Setup > Preferences >
  Main Window - General > Miscellaneous, where Open Dental keeps it. It stays there. The same preference also names the computer that runs
  the automatic ITRANS carrier update (`ItransNCpl`), so it is not an update setting only (ui-organization U12: two jobs stay two places),
  and moving an Open Dental element between windows needs its own design and the owner's approval (U11). The documents that said Update
  Setup names the update server are corrected.

## 3. Nothing else reads the removed preferences

A search of every tracked file (outside `docs/` and Open Dental's generated preference pages) for the seven names finds only:

- `FormUpdateSetup` (the reads and writes this package removes);
- the `PrefName` enum, Open Dental's old conversion steps (`ConvertDatabases*.cs`, which insert or rewrite the rows) and the adoption step
  that blanks `UpdateServerAddress` and `UpdateWebsitePath` (`ForkMigrations/Adoption.cs`): writes, kept;
- `db/init/new-database.sql` and the unit tests' dump (the rows, kept);
- test and validation fixtures that set or read the rows in scratch databases (`AdoptionDbTests`, `tools/AdoptionValidation`,
  `ErxSourceTests`' allow-list).

No Middle Tier method, OpenPMS API mapping or generated client, setup script or other window reads them. A source test keeps it so
(section 5).

## 4. The layout

On the layout grid ([UI-12](../port-notes/UI-12.md); the window's layout script `tools/UiFit/hand/FormUpdateSetup.py`): the label column
right-aligned to x 243, the field column at x 249, 20-pixel boxes at the 24-pixel row pitch of this window, the padding 8. The rows keep
their order and their controls' sizes (but the Recopy line, below); the band closes by moving them up to the top padding.

| Row | Controls | y (100%) |
|---|---|---|
| 1 | Update Notification Time, its box (192 wide) and Change | 8 |
| 2 | Recopy (24 high) at the field column; its line right-aligned in the label column, 3 pixels lower, as tall as its two lines | 32 |
| 3 | Check for a new version every, the minutes box (48 wide) and its note, 6 under the Recopy line as before | 75 |
| bar | Save, bottom right, the section gap (12) under the last row, as the slice's layout scripts place the bar | 110 |

The Recopy line is 34 pixels high (its two lines at 100% and at 150%) instead of 66, which held the longer text Load once gave it (the A
to Z folder's path, gone since UPDATE-CHECK). The window keeps its width (739) and becomes 142 pixels high instead of 419. Its height is below Open Dental's 392 before UI-12
(`grid-main-sizes.tsv`), which "a window never shrinks" would refuse; the owner's consolidation removes those rows, so the row says why,
as Help > Update's does since UPDATE-CHECK. Nothing else moves, and no element changes window, so ui-organization gets a row for the
change and no new home.

## 5. Tests

- **ReleaseFlowTests `UpdateSetupTests`** (source checks): the window names none of the seven preferences, none of the removed controls
  and no `HideUnusedSettings`; it still reads `UpdateDateTime` and saves the interval; and no program source outside the preference enum,
  Open Dental's conversion steps and the adoption step names the seven preferences.
- **UiRefreshTests**: the layout snapshot (`layout-snapshot/11.tsv`, rewritten by `LayoutSnapshotTests`), the grid rules
  (`GridRulesTests`, with the `grid-main-sizes.tsv` row and the removed controls' `grid-hand/11.tsv` rows), the brand tests; the layout
  script without the removed rows.
- **WindowChecksTests**: Update Setup opened from Help > Update (K10) as before; `tools/UiFit/element_inventory.py --check` and
  `colour_literals.py --check`.

## 6. Gallery

G-UPDATE-SETUP: Update Setup before (main, as Load leaves it) and after, at 100% and 150%, drawn by `FitGallery` in the state `upd-run`
(`UpdateCheckGallery`).
