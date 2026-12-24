# Port note: PATSELECT-SORT, Select Patient sorted by a column header

Design: [patient-select-sort.md](../specs/patient-select-sort.md). The owner's request and answers, 2026-12-22:
[owner-questions.md](../decisions/owner-questions.md#patselect-sort-select-patient-sorted-by-a-column-header-2026-12-22) ("All matching";
"Only the six named").

## What changed

- **Business:** `PatientSelectSorts` (new, `Data Interface/PatientSelectSorts.cs`): `PatientSelectSortColumn`, the display field each column
  comes from (`GetColumn`), the status names' order (`GetStatusesByName`) and the ORDER BY of a column and direction (`GetOrderBy`), fixed
  text only. `PtTableSearchParams.SortColumn` and `SortDescending`, compared in `Equals`. `Patients.GetPtDataTable` orders by the column when
  one is chosen, for the plain search and the phone number table's search; the latter no longer reorders its page in memory then.
- **Bug fixes found on the way** (CLAUDE.md, "Fix bugs as you find them"), in `GetPtDataTable`, both Open Dental's:
  - The phone number table's search (`PatientPhoneUsePhonenumberTable`, a phone number typed) had no ORDER BY, and page n began at row
    41×(n−1)+1 while a page shows 40: one patient between pages was never shown, and the pages came in no fixed order. Now it is ordered as the
    plain search (exact matches, last name, first name, PatNum) and page n begins at row 40×(n−1)+1.
  - The plain search's order ended at first name, so two patients with the same name at a page's edge could be shown twice or skipped.
    PatNum now breaks the tie.
- **Window:** `FrmPatientSelect` gives the eight columns of the owner's list (PatNum, LastName, First Name, Age, Status, Hm Phone, Wk Phone,
  Wireless Ph) a header click (`GridColumn.HeaderClick`): the same column reverses the order, another starts ascending, and the search is asked
  again from page 1, one page or all as the last search was. The column and direction go into every search for the window's life; the arrow is
  shown after each fill. With a column chosen, the first page is no longer put back in name order.
- **Grid:** `WpfControls.UI.Grid.SetSortArrow(column, ascending)` shows the arrow without sorting the rows (EndUpdate clears it, so it is called
  after). The sorted column's heading is moved clear of the arrow (`PlaceHeadingBesideArrow`): centred when that already clears it, otherwise
  in the space right of it; the arrow is 5 DIPs wide (was 8), at the column's left edge, so "Age" fits beside it in its default 30 DIPs. This also
  applies to the grids that sort themselves (`SortingAllowByColumn`), where the arrow could cover a short heading.
- **API:** none now; the search is a read still served from the database. The patients inventory notes that `searchPatientsSimple` takes the
  column and direction when Select Patient's search moves ([api-patients.md](../specs/api-patients.md), section 5.3).

## Tests

`FB2Tests` `PatientSelectSortTests` (6): the columns that sort and those that do not; the ORDER BY rules; a changed order is another search;
on the scratch database five synthetic patients searched by each column both ways (and after Get All), 45 patients paged by first name and by
last name, and the phone number table's search sorted and paged, with the usual order's page 2 holding the other five (it failed with the old
offset: 4 rows).

## Gallery

G-PATSELECT-SORT (`tests/UiRefreshTests/PatientSelectSortGallery.cs`, `OPMS_PATSELECT_SORT_GALLERY`), 100% and 150%: Select Patient with
synthetic patients in the usual order, by Age ascending and by PatNum descending. The arrow is shown through `SetSortArrow` when the build has
it, so the same file drew the before pictures (no arrow) on the build without the grid and window changes; the usual order is the same picture
before and after. Approved by the owner on 2026-12-23; its six after pictures are in approved.tsv.
