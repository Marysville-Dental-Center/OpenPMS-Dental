# SEAT-DATE-3: the code groups editor (setting type ProcedureCodeGroups) (built)

The design: [seat-date-claims.md](../specs/seat-date-claims.md), section 6 (and section 8's row SEAT-DATE-3). The type and its value
are the specification's (OpenPMS-Dental-API `3a34a92`: `SystemSettingType` `ProcedureCodeGroups`, `SystemProcedureCodeGroup`,
the entry `Workflow.SeatDate.CodeGroups` of the part `Workflow`). The editor works on the JSON value as the catalog's other types do;
the generated client, its models and the pin are unchanged (SEAT-DATE-1 moves the pin). No schema change.

## Done

- **`ProcedureCodeGroupsEditor`** (OpenPmsDentalBusiness, no window, no database): the value (an array of groups, each `Name`,
  `PrepCodes`, `SeatCodes`) as rows of three texts, a code list written "A, B-C"; Add, Delete, and the picker's codes added after the
  codes listed (one already listed, or inside a listed range, not again). **The checks before a save:** a name given, at most 100
  characters, unique without regard to case; at least one preparation code (at most 200) and one seat code (at most 50); a preparation
  item a code or a range "first-last" whose ends are codes of one length, the first not after the last; a seat item one code, no range;
  a code at most 15 characters, without spaces; a preparation code in one group only (a code or range of one group inside a code or
  range of another, ends of one length). Each problem is under its group (by name, "Row n" for one without). **The round trip:** a
  group whose texts were not changed is written back exactly as it came; a changed one keeps the members this build does not know.
  **The row's summary:** "3 groups: Crowns, Bridges, Veneers", with as many names as fit ("3 groups: Crowns, ...").
- **`ApiSettingsEditor`:** the kind `ApiSettingKind.ProcedureCodeGroups` for the type (read only, as before, for a value of another shape:
  "Its value is not what the catalog describes"); the row's value and default as the summary; `SetValue` takes the groups as JSON and
  checks them again; `GetSaveProblem` puts the API's field errors of the setting on lines of their own under its label, each group's
  after the group's name (`ProcedureCodeGroupsEditor.GetFieldErrors`).
- **Workflow Setup's Settings** (the only part whose catalog sends the type): `WorkflowSettingsCatalog` marks the entry
  (`x-opms-setting-type`), `WorkflowForm` makes it a field of its own kind (`WorkflowFieldKind.ProcedureCodeGroups`), sent only when it
  was changed in the window, and `WorkflowFormPanel` draws it as the other list fields: the summary and **Edit...** (**View...** without
  the entry's permission). Nothing else of the section changes; a catalog that does not send the type shows nothing new.
- **The code groups window** (`FrmProcedureCodeGroups`, 900 x 496): a line on what the groups do, the grid of the groups (Name,
  Preparation codes, Seat codes) typed in place, **Add** and **Delete** beside it, **Add Preparation Codes...** and **Add Seat Codes...**
  under their columns (the program's Procedure Codes in selection mode, several codes at once, through
  `WorkflowWindowContext.FuncPickProcCodes`), then the problems, a line per group in the danger colour (as many as fit, the rest
  counted), the groups with problems drawn in it too, and OK and Cancel. OK takes the groups only when the checks pass. Fonts and
  colours from `UiTheme`; on the layout grid (8 px padding, 75 x 24 buttons, the dialog buttons bottom right). Where it goes
  ([ui-organization.md](../specs/ui-organization.md)): no entry of its own; it is the setting's editor in Workflow Setup's Settings
  (#6), where the other claims dated on the seat settings are (U12).
- A settings grid window (`ApiSettingsGridView.EditSelected`, Setup > CRM and the others) opens the same window for the type, without
  the picker; no catalog sends it there today.

## Differences from the design

- **The API's field errors** are shown under their group in the save's message, not in the window: the Workflow window sends the
  settings when Save is pressed, after the code groups window has closed, and reads the settings again after a refused save, as for
  every setting. The window can show problems when it opens (its `listProblems`), for a caller that keeps a refused value.

## Gaps in the specification and the design (for the lead)

- **How a field error names a group.** The specification says only that `422` `invalid_setting_value` names each key; the API's
  implementation today names the key alone (`routes/settings.rs`). The program reads a field `<key>[i]...` (with or without `Values.`,
  as the specification writes an item elsewhere: `Settings.Steps[1].TemplateNum`) as the group of index i and the key alone as the
  setting as a whole. Naming the group's index is a point for the API's session (SD-1, the settings entries).
- **`Workflow.SeatDate.Carriers` in Workflow Setup.** Section 6 says it needs nothing new, being a `ReferenceList`; but Workflow Setup's
  form draws a `ReferenceList` read only (`WorkflowSettingsCatalog.MakeField`, and the window's references are
  `ApiSettingReferences.None`), so the carriers cannot be picked there yet. Not changed here (outside this package).

## Tests

- **OpenPmsApiTests** `ProcedureCodeGroupsTests` (12): the round trip unchanged and edited (codes parsed, a repeat dropped, a member this
  build does not know kept, a new group); every check, each under its group, and the problem text by group; the limits and ranges of
  another length; the picker's codes; the summary; the value's shape; the settings row (kind, value and default text, `SetValue` refused
  and taken, the changes and their permission); a value of another shape read only; the field errors by group and the key alone; a save
  refused by the fake API (`422`, a preparation code in two groups, named by the group's index) in the save's message under the group;
  Workflow Setup's field (its kind, nothing sent unless changed, the new groups sent, read only without the permission or with a value of
  another shape). The fake API (`FakeSettingsApi`) checks the type's shape and a preparation code written in two groups.
- **OpenPmsApiTests** `WorkflowWindowGallery.LayoutAudit_SeatDateCodeGroups_...`: Workflow Setup's Settings with the five entries of
  the claims dated on the seat, the window with groups, with problems and shown only: every control inside its container, none
  overlapping, no text cut; the summary and Edit..., the grid's rows and cells, the problems' lines by group.
- Synthetic data only: the program's own no-fee codes.

## Gallery

`WorkflowWindowGallery.Gallery_SeatDateCodeGroups_At100And150` (OpenPmsApiTests; `OPMS_SEATDATE3_GALLERY` names the folder) draws
`seat-date-settings-seat-date`, `seat-date-code-groups`, `seat-date-code-groups-problems` and `seat-date-code-groups-view` at 100% and
150%. The file reaches the window by reflection, so it also builds on a tree without it: there it draws the Settings only (the before
picture, the code groups shown as their JSON, read only). WPF draws nothing on a disconnected desktop, where the test is inconclusive:
**the pictures were not made in the build session** (its desktop was disconnected); they are to be drawn on a connected desktop, the
before pictures from the tree before this package with this file added, and made into the gallery with `tools\New-UiGallery.ps1`
before the owner sees it. Not approved yet; no rows of approved.tsv.

## Not done here

- The how-to guide "A crown claim waiting for the seat" (section 8) covers the whole feature; it is written with SEAT-DATE-2's
  windows.
