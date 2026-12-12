# UI-EDGE: every shown control inside its layout container (built)

Design: [ui-edge-rule.md](../specs/ui-edge-rule.md), from the report of 2026-12-11 that Edit Claim's Attachments page (NEA / Manual) was
cut off in the 0.3 release (fixed on main by b998ed67c). The UI-12 layout rules: [UI-12.md](UI-12.md), section 1.

## Done

- **The rule** (`GridRulesTests.CheckWindow`, finding `edge`): a shown, named, undocked control of a layout container (the window, a panel,
  a group box, a tab page, the UserControl being checked) inside the container's client area; a composite control (a UserControl inside the
  window, `IsInsideComposite`) checked as its own window; scrolling containers, label and check box text (the `frame` rule) and hidden
  controls (the `hidden-frame` rule) left out. On in `GridWindows_FollowTheRules`; the failure message lists each finding's bounds and its
  container's client size.
- **The triage:** the draft rule's 118 findings on main became 18 once composite controls were checked as their own windows and label text
  was left to the `frame` rule. 5 findings in 3 windows were real cuts, fixed below; 13 are no cut a person sees, known rows in
  `Data\grid-known` with why.

### The real cuts, fixed

| Window | Control | What was cut | Fix |
|---|---|---|---|
| Payment (`FormPayment`) | `gridCharges`, `gridTreatPlan` (Outstanding and Treat Plan pages) | Load sized both grids from the tab control's client area, which takes the tabs too: 3 px past the page's right edge and 22 px past its bottom (32 at 150%), so the grid's bottom edge and its scroll bar's down arrow were never seen | Load sizes them from the page (`LayOutChargeGrids`: 1 px in from the page's sides and bottom, under the check boxes); the designer's sizes match (593 x 221) |
| Payment (`FormPayment`) | `gridSplits` (Splits page) | 249 px tall on a 244 px page: its bottom edge and the lower half of the down arrow cut (8 px at 150%) | 484 x 244, the page's size |
| Dashboard Edit Cell (`FormDashboardEditCell`) | `butPrintPreview` | a 28 px button in the 28 px button strip from y 3: its bottom 3 px cut (4 at 150%) | 23 x 23 at y 2, the OK and Cancel buttons' height and row |
| Chart (`ControlChart`) | `webViewEcw` (the eClinicalWorks panel) | the web view ran 13 px past the panel's bottom (designer 11 + 52 in a 50 px client area; anchored, so at every size the layout sheet gives the panel) | 39 px tall: its bottom on the panel's |

### Known: no cut a person sees

| Window | Finding | Why |
|---|---|---|
| `ControlAccount` | `panelAging panelTotalOwes` | kept above the aging strip (y -41), never seen; no code shows or moves it |
| `ControlChart` | `ControlChart gridPtInfo`, `ControlChart tabControlOrthoCategories` | placed at run time: the Chart layout sheet places the patient info grid, the code puts the ortho tabs on the progress notes' place |
| `FormClaimsSend` | `PanelClient panelHistory` | 1 px wider than the client area; its right 9 px are empty |
| `FormCentralReportSetup` | `tabReportPermissions userControlReportSetup` | 5 px past the page's bottom; its grid ends inside the page, the 5 px are the control's empty margin |
| `FormAdvertisingPostcardsSend` | `PanelClient menuMain` | the menu bar's empty right end, 8 px past the edge, in the window's background; its item is at its left |
| `UserControlTasks` | `tabUser groupBoxOD2` | an empty group box on a tab page 0 px tall, never seen |
| `ContrTable`, `TableTimeBar` | `panelScroll panelTable` | the table is taller than its panel by design; the control's own scroll bar moves it |
| `UserControlScreenTooth` | `UserControlTooth sheetComboBox2`, `sheetComboBox3` | a screening sheet's tooth (a drawn sheet surface): its border frames the boxes that reach its edge |
| `ODDateRangePicker` | `datePickerTo`, `panelWeek` | a date picker is as wide as its calendar and draws its box in its left part (the calendar opens on the form); the week panel starts 1 px above the picker, its buttons 1 px into it |

## Choices made

- **Composite controls are their own windows,** not parts of the window that holds them: the date range picker's parts gave 42 of the 118
  findings (once in every window that holds it, for its calendar-wide date pickers) and the screening chart's teeth 40. Their parts are
  checked once, where the control is a grid window itself. A composite control that is no grid window is checked only by its own bounds.
- **The program's tab control and split container are layout containers,** though they are UserControls: their pages hold the window's
  controls (Edit Claim's Attachments page among them).
- **Payment's grids are sized in Load as before,** from the page instead of the tab control; their anchors keep them in the page when the
  window is resized.

## Tests

- `UiRefreshTests` `GridRulesTests.EdgeRule_ShownControlPastItsContainer` (new): a group box past its panel and past a page of the program's
  tab control are findings; a label's text, a scrolling panel's list and a composite control's part are not; the composite checked as its
  own window has its finding. `GridWindows_FollowTheRules` with the rule on; `GridWindows_NeverShrink`; the layout snapshot
  (`Data\layout-snapshot\pilot.tsv`, `12.tsv`) rewritten for the four designer changes.
- Gallery G-UI-EDGE (`UiEdgeGallery`, `OPMS_UI_EDGE_GALLERY`): Payment's charge and split grids, Dashboard Edit Cell's button row and the
  Chart's eCW panel, before (main) and after at 100% and 150%, with `bounds.tsv` (each control's bounds and its container's client size).
  The harness does not draw a WebView2 window, so the eCW pictures are alike; their bounds show the change.
