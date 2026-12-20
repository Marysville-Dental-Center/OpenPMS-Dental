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
- **A `ReferenceList` in Workflow Setup** (the carriers listed, `Workflow.SeatDate.Carriers`; Workflow Setup needed this, section 6):
  `WorkflowSettingsCatalog` makes a `ReferenceList` entry of a kind this build knows an array field marked `x-opms-setting-type`
  `ReferenceList`, its kind in `x-opms-reference`; `WorkflowForm` makes it a field of its own kind (`WorkflowFieldKind.ReferenceList`,
  the numbers in `ListNums`), sent only when changed; `WorkflowFormPanel` draws the records' names (as many as fit, "A, B and 3
  more", all of them in the tool tip) and **Edit...**, which opens **Edit Setting** (`FrmApiSettingEdit`, as the other Setup settings
  windows edit such a row) through `WorkflowSettingsCatalog.EditReferenceList`. The window's records are the program's
  (`WorkflowWindowContext.References`, `ApiSettingReferences.ForThisDatabase`; before, `None`). A `Derived` one of a known kind
  (`RecognisedCarriers`) is drawn by its names, read only; a kind this build does not know, or a value that is not a list of numbers,
  stays read only, shown as it came, never sent.
- **Edit Setting's list of records has a filter box** (`Filter`, above the list, only for a `ReferenceList`): the records whose name
  holds what is typed (case ignored); what is checked stays checked while the filter hides it (`ApiSettingOptionFilter`, in
  OpenPmsDentalBusiness). This is for every Setup window that opens Edit Setting on a list of records (Setup > eForms' Patient App,
  for one); the window is 29 px taller there.

## Differences from the design

- **The API's field errors** are shown under their group in the save's message, not in the window: the Workflow window sends the
  settings when Save is pressed, after the code groups window has closed, and reads the settings again after a refused save, as for
  every setting. The window can show problems when it opens (its `listProblems`), for a caller that keeps a refused value.

## Gaps in the specification and the design (for the lead)

- **How a field error names a group: settled** in the specification, OpenPMS-Dental-API `24eb89d`: a `422` `invalid_setting_value`
  inside the value names `<key>[i].Name`, `<key>[i].PrepCodes` or `<key>[i].SeatCodes`, `i` counted from 0; a preparation code in two
  groups names the later group; the key alone is an error about the whole value. The program's reading already fits (a field with or
  without `Values.`); the pin is not moved here (SEAT-DATE-1's track moves it).
- **`Workflow.SeatDate.Carriers` in Workflow Setup:** found here (section 6 said it needed nothing new, but Workflow Setup drew a
  `ReferenceList` read only) and built in this package's follow-up (above); section 6 now says so.

## Tests

- **OpenPmsApiTests** `ProcedureCodeGroupsTests` (12): the round trip unchanged and edited (codes parsed, a repeat dropped, a member this
  build does not know kept, a new group); every check, each under its group, and the problem text by group; the limits and ranges of
  another length; the picker's codes; the summary; the value's shape; the settings row (kind, value and default text, `SetValue` refused
  and taken, the changes and their permission); a value of another shape read only; the field errors by group and the key alone; a save
  refused by the fake API (`422`, a preparation code in two groups, named by the group's index) in the save's message under the group;
  Workflow Setup's field (its kind, nothing sent unless changed, the new groups sent, read only without the permission or with a value of
  another shape). The fake API (`FakeSettingsApi`) checks the type's shape and a preparation code written in two groups, named by the
  later group (`24eb89d`; the test checks the field `Values.<key>[2].PrepCodes` and the message under the later group).
- **OpenPmsApiTests** `WorkflowReferenceListTests` (6): Edit Setting's filter (what holds the text, case ignored; a check kept while
  hidden; the value in the list's order); the row's summary; a known kind's field (its numbers and names, a carrier this computer does
  not have by its number, nothing sent unless changed, cancelled changes nothing, the carriers checked through the filter sent and saved
  by the fake API, a second edit starting from the first); without the permission, by name and not opened; a `Derived` one by name, read
  only; a kind this build does not know (`Payer`, a `Definition` without its category) or a value of another shape, read only, shown as
  it came, never sent.
- **OpenPmsApiTests** `WorkflowWindowGallery.LayoutAudit_SeatDateCodeGroups_...`: Workflow Setup's Settings with the five entries of
  the claims dated on the seat, the window with groups, with problems and shown only, and Edit Setting on the carriers listed, with and
  without "dental" in its filter: every control inside its container, none overlapping, no text cut (in device-independent units, as
  the Workflow window's other audits); the summary and Edit..., the carriers by name, the grid's rows and cells, the problems' lines by
  group, the filter box and the carriers it leaves.
- Synthetic data only: the program's own no-fee codes.

## Gallery

`WorkflowWindowGallery.Gallery_SeatDateCodeGroups_At100And150` (OpenPmsApiTests; `OPMS_SEATDATE3_GALLERY` names the folder) draws
`seat-date-settings-seat-date`, `seat-date-code-groups`, `seat-date-code-groups-problems`, `seat-date-code-groups-view`,
`seat-date-carriers-edit` and `seat-date-carriers-filtered` at 100% and 150%. Edit Setting's filter box also changes eForms' approved
`setting-referencelist` picture (`EFormsWindowGallery`), to be drawn again before and after. The file reaches the window by reflection, so it also builds on a tree without it: there it draws the Settings only (the before
picture, the code groups shown as their JSON, read only). WPF draws nothing on a disconnected desktop, where the test is inconclusive:
**the pictures were not made in the build session** (its desktop was disconnected); they are to be drawn on a connected desktop, the
before pictures from the tree before this package with this file added, and made into the gallery with `tools\New-UiGallery.ps1`
before the owner sees it. Not approved yet; no rows of approved.tsv.

Drawn on a connected desktop on 2026-12-20 (before: a clean tree at e3f811f3b with the gallery file added). The audit before the owner's
review fixed the code groups grid: its Seat codes column, dynamic, came out a few pixels wide with one character a line; it now has a
fixed 240 (the rest of the grid's 801 inside its scroll bar). The settings rows with Edit... (a list of records, the code groups, and the
older list of rows, as the sequence's Steps and the Quiet hours) were held in the program's Panel, whose 1-pixel border inside its size cut
the button's right and bottom edges; they are held in a plain grid now. The gallery's record lists name the task priorities too: a category
the lists do not name is shown read only, so "With the priority" was grey in the drawing only.

## Not done here

- The how-to guide "A crown claim waiting for the seat" (section 8) covers the whole feature; it is written with SEAT-DATE-2's
  windows.
