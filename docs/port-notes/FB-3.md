# FB-3: group notes, the tooth chart resizable, Family, deleting from Tx Plan, visits on procedure buttons, submenu marks (built)

Design: [fb3-revisions.md](../specs/fb3-revisions.md), the staff's second round after FB-2, approved by the owner from the
[mocks](../specs/fb3-mocks/README.md) on 2026-12-11 ("looks good, build it"). Built in six steps, one commit each, then the gallery and
these notes.

## Done

- **FB-3f, the ">" on items with a submenu** (`CodeBase/UI/UiTheme.Renderer.cs`): the theme's menu renderer draws ">" ("<" right to left)
  in the item's own font and text colour at the right edge of every drop-down item that opens a submenu, in every menu of the program, and
  no longer draws Windows Forms' arrow for those items. The room was already reserved (MenuOD's `WIDTH_DROPDOWN_RIGHT_ARROW`).
- **FB-3d, Delete in Tx Plan** (`ControlTreat`, new `TreatPlanProcDelete`): a Delete button between Save TP and Refresh and the Delete key
  in the Procedures grid ask "Delete n procedures from the treatment plan?" (one: its code and description), Yes the default; the
  procedures that pass Chart's checks are deleted with Chart's security log entries, the others are skipped and a message says why. Only
  the active plan's procedures; on a saved plan, or with nothing selected, Delete says why. Chart's Delete asks the same Yes/No question.
- **FB-3a, notes typed only in group notes** (`ControlChart.NoteInRow.cs`, `FormProcEdit`): a click on a group note's note line opens it
  with the cursor at the character clicked and the list unmoved; the box is the note's own lines, with no strip under it; Auto Note... and
  Edit Auto Note are on the row's right-click menu, "Ctrl+Enter saves, Esc reverts" is its tooltip and the Signed column says Unsaved
  while a change is unsaved. A procedure's click only selects it; its double-click opens Procedure Info, whose note is read-only (Auto
  Note, Edit Auto Note, Append, the signature and Change User hidden, the Auto Note prompt not asked). Group Note is the second item of the
  right-click menu, under Edit Procedure.... The setting "Double-click a procedure to edit its note" is removed (a stored value is ignored).
- **FB-3b, the tooth chart resizable** (new `ToothChartResize`, pure rules; new `ControlChart.ToothChartSize.cs`): a grip at the tooth
  chart's lower right corner; dragging it grows the chart in its proportions, the parts right of it move right and the parts under it move
  down and take its width, until the right side reaches the module's edge or Patient Info keeps 100 px (at 100%); a double-click on the grip
  goes back to today's size. The size is a ratio of the layout's own size, kept per user in `ToothChartSize.txt` in the program's local
  application data folder. While a module is shown beside Chart the chart is today's size and the grip is hidden
  (`FormOpenDentalModuleRight`). Treatment entry is as wide as Progress Notes under it, the Or Single Click panel taking the added width.
- **FB-3c, the Family module** (new `FamilyLayout`; `ControlFamily`): Recall under Family Members, its Notes column taking the rest of the
  width; Insurance Plans as wide as its plans (scrolling sideways when the module is narrower); Family's natural width beside another
  module is 600 (`ModuleWindowRules`).
- **FB-3e, visits on procedure buttons** (fork migration step `2026121101`, `db/migrations/2026121101_proc_button_visits.sql`: the
  fork-only table `procbuttonitemvisit`, declared in `ProcButtonVisitTables`; `new-database.sql` regenerated, 468 tables; the adoption
  allow-list and runbook name it): Edit Procedure Button's codes are a grid of Code, Abbreviation and Visit, with Visit of selected under it,
  the window 85 px wider. In the Chart, with the entry status Treatment Plan, a button's codes take the Tx Plan priority at the patient's
  last planned visit plus their visit (`ProcButtonVisits`; the missing priorities are added at the end of the list and logged); deleting a
  button or its items deletes their visits.

## Found while building

- **FB-3f's cause** (design section 7): the missing arrow was not reproduced off screen, where the renderer's chevron drew in the
  rectangle Windows Forms computed. The program now draws its own mark at the item's edge, so it no longer depends on that rectangle. The
  gallery showed the mark a few pixels under the text at 150%: it is drawn on the line of the item's text rectangle.
- **The gate** found two checks the FB-3b commit broke: the size file's number written without `ToStringNetFx` (`FormatParityTests`), and
  `TextBelowStripTests`' source check, which now finds the strip's placement in `LayoutAfterSheet`, after the tooth chart's size.
- **FB-3b in the gallery:** the first pictures showed no grip and no growth, which the program would have shown too:
  - the layout's controls were read through `Control.Visible`, false for all of them while Chart itself is hidden (laid out before it is
    shown). The sheet layout now says which controls it showed (`SheetLayoutController.IsShownByLayout`);
  - the image tabs, docked along the module's foot, counted as a part to move down;
  - Patient Info, sized to the foot by the sheet but anchored to the top only, would have been pushed out of the module, so the chart
    could not grow at all. A part the layout fills to the foot now keeps its bottom, as one fixed to the bottom;
  - the date slider kept its length inside its widened panel; it now follows the panel.
  A drag also lays the module out again first, so a resize since the last layout is taken into account.
- **Not changed:** the treatment entry date box shows "12/11/202" at the gallery's font, before FB-3 as after (Open Dental's width).

## Tests

- `FB2Tests`: `TreatPlanProcDeleteTests` (the checks, on a scratch database); `ToothChartResizeTests` (places, part bounds, today's size,
  the maximum, the strip along the foot, the clamp, the corner, the per-user file); `FamilyLayoutTests`; `ProcButtonVisitsTests` (the
  visit rules, and on a scratch database the rows, their deletion and the added priorities).
- `ForkMigrationTests` `ProcButtonVisitStepTests`: the step, its level, its statement held to the declaration, README, design, adoption list
  and `new-database.sql` naming it; on a scratch database the table as declared and a second run keeping the rows.
- `UiRefreshTests` `RendererTests` (the ">" drawn and Windows Forms' arrow not); `BSHELLTests` `ModuleWindowsTests` (Family's 600); the
  layout snapshots of the changed windows.

## Gallery

G-FB3 (`tests/UiRefreshTests/FB3Gallery.cs`, `OPMS_FB3_GALLERY`), at 100% and 150% on the screenshots' fictional practice, before (the
commit of the design, ed634e094) and after: a group note opened by a click; the Chart's right-click menus on a procedure and on a group
note; Procedure Info for a planned and a completed procedure; the tooth chart at today's size, larger, at its largest and with a module
beside Chart; Family with one and two plans and beside Account; Tx Plan with two procedures selected; Edit Procedure Button with visits;
the plan an implant and a crown make. The Setup menu's marks are in the menu bar gallery (`MenuBarGallery`, `Gallery_MenuDropDowns`). Approved by the owner (2026-12-12, "All approved"); the
after pictures are rows of [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).
