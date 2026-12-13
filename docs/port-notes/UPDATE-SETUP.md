# UPDATE-SETUP: Update Setup without Open Dental's unused update settings (built)

Design: [update-setup.md](../specs/update-setup.md). The owner chose on 2026-12-13, "Consolidate (Recommended)"
([owner-questions.md](../decisions/owner-questions.md#update-svc-signature-update-setup-and-galleries-g-update-check-and-g-perf-fix-2026-12-13)),
after [UPDATE-CHECK](UPDATE-CHECK.md)'s gallery showed the empty band Load left at the top of the window. No schema change: the
preference rows stay as they are.

## Done

- **Removed from Update Setup** (`OpenPmsDental/Forms/FormUpdateSetup.*`): Server Address for Updates (`UpdateServerAddress`), Website
  Path for Updates (`UpdateWebsitePath`), the Web Proxy group (`UpdateWebProxyAddress`, `UpdateWebProxyUserName`,
  `UpdateWebProxyPassword`), Show buttons for msi and its note (`UpdateShowMsiButtons`), Simultaneously update other databases and its
  note (`UpdateMultipleDatabases`); Load's reads, Save's writes and its "No spaces allowed in the database list" check;
  `HideUnusedSettings`. These are dead settings the owner chose to consolidate away, not features: "Nothing is cut" is kept.
- **Kept:** Update Notification Time and Change (`UpdateDateTime`, read by `PatientL.MainTitleUpdateCountdown`), Recopy, and the check
  interval (`UpdateCheckMinutes`). The update server's name (`WebServiceServerName`) was never edited here: it stays **Update Server** in
  Preferences > Main Window - General > Miscellaneous (it also names the computer of the automatic ITRANS update). The documents that said
  Update Setup names it are corrected: the how-to, [installing.md](../admin/installing.md), [release-process.md](../develop/release-process.md),
  [db-connection-security.md](../admin/db-connection-security.md) and the [adoption runbook](../admin/adoption-runbook.md).
- **Layout** (design section 4): the three rows from the top padding, the Recopy line 34 pixels (its two lines) instead of 66, Save at
  the 12-pixel section gap; the window is 739 x 142 instead of 739 x 419. The layout script `tools/UiFit/hand/FormUpdateSetup.py`
  describes it.

## Nothing else reads the removed preferences

`git grep -w` for each of the seven names over every tracked file outside `docs/` and `DocumentationBuilder/` (Open Dental's generated
preference pages), on the commit before this one:

| Where | What | Reads? |
|---|---|---|
| `OpenPmsDental/Forms/FormUpdateSetup.cs` | Load and Save | yes: removed here |
| `OpenPmsDentalBusiness/TableTypes/Pref.cs` | the `PrefName` members | no (the enum) |
| `OpenPmsDentalBusiness/Misc/ConvertDatabases1/2/3/6.cs`, `OpenPmsDental/bin/Debug/ConversionFiles/convert_3_4_0.txt` | Open Dental's old conversion steps: insert or rewrite the rows | no (writes) |
| `OpenPmsDentalBusiness/Misc/ForkMigrations/Adoption.cs` | blanks `UpdateServerAddress` and `UpdateWebsitePath` at adoption | no (writes) |
| `db/init/new-database.sql`, `UnitTests/Resources/dump.txt` | the rows | no (data) |
| `tests/ReleaseFlowTests/AdoptionDbTests.cs`, `tools/AdoptionValidation/*`, `tests/VendorDirectTests/Erx/ErxSourceTests.cs` | scratch-database fixtures and an allow-list | no (tests) |
| `tools/Test-NoHqHosts.ps1` | an allow-list entry for an old `ControlChart.cs` comparison that is no longer there | no |

No Middle Tier method, OpenPMS API mapping, generated client (`tools/api-client`, `ApiModels.g.cs`), setup script (`installer/`) or other
window names them. `DataConnection.cs` mentions "Simultaneously update other databases" in a comment only.

## Tests

- New `ReleaseFlowTests/UpdateSetupTests`: the window names none of the seven preferences, none of the removed controls and no
  `HideUnusedSettings`, and keeps the notification time, Recopy, the interval and its controls; and no program source (`.cs`, `.xaml`,
  `.iss` outside the tests, fixtures and third-party source) reads them: no `PrefName.` access anywhere, the names as text only in the
  enum, the conversion steps and the adoption step.
- UiRefreshTests data: `layout-snapshot/11.tsv` rewritten by `LayoutSnapshotTests` (OPMS_UI_LAYOUT_SNAPSHOT_WRITE=1; only Update
  Setup's rows changed), the removed controls' 14 rows out of `grid-hand/11.tsv`, and the `grid-main-sizes.tsv` row marked `height` with
  the reason (the window is shorter than Open Dental's 392 because the owner removed those rows; Help > Update's row does the same).
  `UpdateCheckGallery` hides the old controls only where the window still has them.
- `docs/port-notes/UI-13-inventory.tsv` regenerated (one GroupBox, one CheckBox, eight Labels and six TextBoxes fewer).

## Gallery

G-UPDATE-SETUP: Update Setup before (main, as Load leaves it) and after, at 100% and 150% (`FitGallery`, state `upd-run`). Audited:
nothing cut (the Recopy line's two lines fit at 150%), the rows on the label and field columns, theme tokens only (no colour or font
changed; the notification box keeps Open Dental's Courier New, as before), the 12-pixel gap over Save. The notification box is empty in
both pictures, as in G-UPDATE-CHECK's (the gallery draws without a database); at run time it shows the saved time, which fits its
192-pixel box. Approved by the owner (2026-12-13, "Approve"; the after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
