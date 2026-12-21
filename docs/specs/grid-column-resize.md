# Resizable columns in the CRM's lists (GRID-RESIZE)

Status (2026-12-20): **built** ([port note GRID-RESIZE](../port-notes/GRID-RESIZE.md)). The owner: "in crm, the columns are not
resizable. double click should auto-resize the column. Follow standard UI for tables" (2026-12-20).

## 1. What staff do

As in a table in Windows (File Explorer's details view, a list view):

- **Drag a column's right edge** in the header to make the column wider or narrower. Over the edge the pointer is the left-right
  resize arrow; the columns to its right move with it. A column is at least 20 wide.
- **Double-click a column's right edge** to fit the column to its content: the widest of its heading and its rows' full texts (a text
  cut with "..." counts whole).
- A click on the edge neither sorts the list nor does what a click on the heading does.

## 2. What the list does with the widths

- **A column staff sized keeps its width** while the module or window stays open: a refresh, a new page of rows, a tab change or a
  larger window keeps it. The CRM's lists start at their usual widths each time the program starts (as Open PMS's other lists; no
  setting is stored).
- **The fill column** (the one that takes the room left, such as How in Recently closed) keeps taking the room the others leave while
  staff have not sized it, but never less than its heading needs. Once staff size it, it keeps that width too, and the room after the
  last column stays empty, as in File Explorer.
- **When the columns are wider than the list**, a horizontal scroll bar appears under it, and the headings scroll with the rows.
- The CRM's cut texts follow: a text that no longer fits a narrower column is cut with "..." (its full text in the tool tip, as now),
  and one that fits a wider column is shown whole.

## 3. Where

Every list of the CRM: the module's Inbox (On a call now, Needs attention, Recently closed), the contact tabs' list, Calls, Voicemail
and Sync, and the lists of the CRM's windows (a contact's history, Pick a contact, Note versions, the patient's communications,
Add to Open PMS's two lists, CRM Setup). The program's other lists are unchanged: the grid's new setting `ColumnsResizable` is off
unless a list turns it on.

## 4. How

- `WpfControls.UI.Grid` gets `ColumnsResizable` (off by default). With it on, the header shows the resize arrow within 4 DIPs of a
  column's right edge, a drag sets the column's width (`GridColState.WidthUser`), and a double-click sets it to the measured fit
  (heading in the header's bold font plus room for the sort arrow; each row's text in its own weight, plus the cell's inset). The grid
  lays itself out again as after a size change, keeping the selection and the scroll position, and raises `ColumnResized`.
- `Grid.ComputeWidths` is one pure function for the widths (fixed, sized by staff, fill), used by the grid and by `CrmGridFit`, which
  cuts the texts to the widths the grid shows. `Grid.FuncCellTextFull` gives the double-click the full text where a list cuts its
  texts (`CrmGridFit`).
- The horizontal scroll bar shows on its own when staff-sized columns are wider than the list (`HScrollVisible` stays as each list
  sets it).

## 5. Tests

`GridColumnResizeTests` (UiRefreshTests): the edge hit test and the arrow; a drag's width and the 20 minimum; a click on the edge
does not sort; the double-click's fit from the full texts; `ComputeWidths` for fixed, sized and fill columns, the fill column's
minimum and the scroll bar; a refill keeps a sized width. `CrmGridFit`: the texts are cut to the shown widths after a resize.
