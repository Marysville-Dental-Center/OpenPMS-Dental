# GRID-RESIZE-2: resizable columns in every list (built)

Design: [grid-column-resize.md](../specs/grid-column-resize.md), section 6, from the owner's answer of 2026-12-20 ("Every list"), after
[GRID-RESIZE](GRID-RESIZE.md) gave the CRM's lists resizable columns.

## Done

- **The WPF grid** (`WpfControls.UI.Grid`): `ColumnsResizable` is on by default, so every WPF list has it. Until staff size a column the
  grid computes its widths exactly as before (`IsAnyColumnSized`); the CRM's explicit settings stay.
- **The WinForms grid** (`OpenPmsDental.UI.GridOD`, new partial `GridOD.ColumnResize.cs`) and **the older one** (`GridOld`, the Chart
  module's progress notes, `GridOld.ColumnResize.cs`): `ColumnsResizable`, on by default, with GRID-RESIZE's rules: the resize arrow in
  the header within 4 DIPs of a column's right edge; a drag (at least 20); a double-click fitting the heading and every row's text in the
  grid's own fonts; a press on an edge neither sorts, clicks the heading nor selects a row. The shared part is `GridColumnResize.cs`:
  the widths with a sized column (`ComputeWidthsSized`: a sized column keeps its width, the fill column, or the last column these grids
  stretch, takes the room left and never less than its heading), the edge's hit test, and the widths kept by heading while the window is
  open, at 96 DPI (`GridColState.WidthUser96`), so a sized column keeps its size at another scale. The horizontal scroll bar shows when
  the columns are wider than the list, and hides, scrolled back to the left, when they fit again. Open Dental's `GridOD.cs` and
  `GridOld.cs` get the hooks only (`partial`, `ComputeColumns`, the mouse handlers, the scroll bar's test).
- **The fit at any scale:** GridOD's fonts are in points of the zoom only and its own Graphics measures at 96 DPI, so the fit measures
  the text in screen pixels at the grid's scale (`MeasureScreen`); a fitted column holds its text on one line at 150% too, as the rows'
  own wrap measure sees it.
- **A column without a heading** (Setup's Definitions lists have one) is kept by an empty heading; the full run found it throwing as such
  a list filled, in GridOD and in the WPF grid, before the fix (`GridOD_ColumnWithoutAHeading_Resizes`).
- **Unchanged:** printing and sheets (a grid for a sheet, a printout and a document draw at the program's widths), a list without a
  header, Setup's display fields (a drag does not change them), and every list drawn without a sized column. Windows' own lists
  (`ListView`, `DataGridView`) already resize this way.
- **Tests:** `GridODColumnResizeTests` (UiRefreshTests, 9 tests: the widths, GridOD's drag and edge, the double-click and a refill, 150%
  and its wrap, a sheet and a list turned off, the widths as always, a column without a heading, GridOld, the WPF default); `GridResizeWpfGallery.SelectPatient_ColumnsResize`
  (OpenPmsApiTests).
- **Docs:** [resize-list-columns.md](../how-to/resize-list-columns.md); [use-the-crm.md](../how-to/use-the-crm.md) points to it.

## Not done

- Widths are not stored: every list starts at its usual widths when its window opens again.

## Gallery

G-GRID-RESIZE-2: the Account module's grid (GridOD) with Description fitted and Patient dragged wider, and with every column fitted and
Description dragged wider than the list (the horizontal scroll bar); Select Patient (WPF) with Last Name fitted and Hm Phone dragged
wider, and with Wk Phone dragged wider than the list; each before (the list as it opens) and after, at 100% and 150%: 8 pictures
(`GridResizeGallery`, `GridResizeWpfGallery`; opt-in `OPMS_GRIDRESIZE2_GALLERY`). Audited: the first 150% draw showed every row two lines
tall after a fit (the fit measured at 96 DPI), fixed by `MeasureScreen`. Approved by the owner
(2026-12-21); its 8 after pictures are rows of `approved.tsv`.
