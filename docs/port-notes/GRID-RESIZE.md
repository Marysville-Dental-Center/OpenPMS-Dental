# GRID-RESIZE: resizable columns in the CRM's lists (built)

Design: [grid-column-resize.md](../specs/grid-column-resize.md), from the owner's request of 2026-12-20 ("in crm, the columns are not
resizable. double click should auto-resize the column. Follow standard UI for tables").

## Done

- **The WPF grid** (`WpfControls.UI.Grid`, new partial `Grid.ColumnResize.cs`): `ColumnsResizable` (off by default). With it on, the
  header shows the resize arrow within 4 DIPs of a column's right edge; a drag sets the column's width (`GridColState.WidthUser`, at
  least 20) and the columns to its right move; a double-click fits the column to its heading and its rows' full texts
  (`FuncCellTextFull`, `GetWidthToFit`); a press on an edge neither sorts nor raises the heading's click. A sized width is kept by heading
  while the list is open, so a list that builds its columns again (the contact tabs with and without Reached and Booked) keeps it.
  `Grid.ComputeWidths` gives the widths: without a sized column exactly as before (every CRM picture is unchanged, byte for byte); with
  one, the fill column takes the room left, never less than its heading, and a horizontal scroll bar shows when the columns are wider
  than the list (it hides, scrolled back to the left, when they fit again). Open Dental's `Grid.xaml.cs` gets the hooks only.
- **The CRM** (`CrmGridFit`; every `ui:Grid` of `WpfControlsOD\Frms\Crm`): every list of the module and of the CRM's windows is resizable;
  `CrmGridFit` cuts its texts to the widths staff gave and gives the double-click the full texts.
- **Tests:** `GridColumnResizeTests` (UiRefreshTests, 7 tests); the CRM gallery's states `inbox-closed-resized` and `tab-all-resized`
  in its layout audit.
- **Docs:** [crm.md](../specs/crm.md) (12.3), [use-the-crm.md](../how-to/use-the-crm.md).

## Not done

- The program's other lists (WPF and WinForms `GridOD`) are unchanged; each can turn the WPF grid's setting on.
- Widths are not stored: the lists start at their usual widths when the program starts again.

## Gallery

G-GRID-RESIZE: Recently closed with Contact dragged wider and Note fitted, and the All tab with every column fitted and Contact dragged
wider than the list (the horizontal scroll bar), each before (the list as it opens) and after, at 100% and 150%: 4 pictures. Approved
by the owner on 2026-12-20; its 4 after pictures are rows of approved.tsv. Next, every list (the owner, 2026-12-20: "Every list"):
GRID-RESIZE-2.
