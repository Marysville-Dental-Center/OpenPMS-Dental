# Select Patient sorted by a column header (PATSELECT-SORT)

Status (2026-12-22): **built** ([port note PATSELECT-SORT](../port-notes/PATSELECT-SORT.md)), from the owner's request and answers of 2026-12-22
([owner-questions.md](../decisions/owner-questions.md#patselect-sort-select-patient-sorted-by-a-column-header-2026-12-22)); its gallery
G-PATSELECT-SORT approved on 2026-12-23.

## Why

The owner: "In openPMS, when clicking Select Patient, allow to sort partient by clicking at the top columns. Sort by patnum, last anme, first
name, age, status, phone number". Select Patient always lists by last name, then first name (exact matches first). Its grid draws a sort arrow
but never had sorting turned on.

## 1. What staff do

- Click the header of **PatNum**, **Last Name**, **First Name**, **Age**, **Status**, **Hm Phone**, **Wk Phone** or **Wireless Ph**: the list is sorted
  by that column, ascending, and the header shows an arrow pointing up. A second click on the same header sorts descending (arrow down); a click on
  another of these headers sorts by it, ascending.
- Other headers do nothing when clicked (the owner: "Only the six named"; the three phone columns are the sixth, "phone number").
- The columns are the practice's Select Patient display fields (Setup > Display Fields); a column the practice hid cannot be clicked. A renamed
  column still sorts: the column is known by its display field, not its heading.

## 2. The whole matching list, not the page

Select Patient shows 40 patients a page ("Out of Many", Next and Previous). The owner chose "All matching": a header click asks the database
again, in the clicked order, for page 1 of the same search. So page 1 sorted by PatNum shows the lowest numbers of everyone the search matches,
and Next and Previous move through that order. After **Get All**, the click keeps showing all.

The order stays for the rest of the window's life: a new search, Search, Get All, Show Archived or another search box lists in it. A new Select
Patient window starts with the usual order (by name, exact matches first). The search that opened the window with a patient already chosen still
selects that patient when it is on the first page; with a column chosen, the patient is no longer pulled to the top.

## 3. Each column's order

The order is made from a fixed list in code (`PatientSelectSorts.GetOrderBy`); nothing typed reaches it. Ties are broken by last name, first name and
PatNum, ascending, so pages never repeat or skip a patient.

| Column | Ascending | Notes |
|---|---|---|
| PatNum | lowest number first | as a number, not as text |
| Last Name | A to Z | then first name |
| First Name | A to Z | then last name |
| Age | youngest first (latest birth date first) | ordered by the birth date itself, so a 3-month-old and a 10-month-old are in order; patients with no birth date are last both ways |
| Status | the status as shown, A to Z (Archived, Deceased, Inactive, NonPatient, Patient, Prospective) | the window shows the status's name |
| Hm Phone, Wk Phone, Wireless Ph | the number as stored, character by character | patients with no number are last both ways |

## 4. Where it is made

- `PatientSelectSortColumn` and `PatientSelectSorts` (Business, new file): the columns, the display field each comes from (`GetColumn`), and the
  ORDER BY for a column and direction (`GetOrderBy`).
- `PtTableSearchParams.SortColumn` and `SortDescending`: carried to `Patients.GetPtDataTable`, which uses the order instead of "exact matches, then
  name" when a column is chosen, for the plain search and for the phone number table's search alike (that search otherwise sorts its page
  in memory after the query; with a column chosen the query orders it). `Equals` compares them, so a changed order is never mistaken for the
  same search.
- `FrmPatientSelect`: the eight columns get a header click; the window keeps the column and direction, puts them in each search, and after each
  fill shows the arrow on the column. It no longer puts the page back in name order when a column is chosen.
- `WpfControls.UI.Grid.SetSortArrow(column, ascending)`: shows the grid's existing arrow on a column without sorting the rows itself (its own
  sort compares text, and the rows already come in the database's order). The grid's own header sorting stays off in this window.

No schema change. The search is a read still served from the practice database; when Select Patient's search moves to the OpenPMS API
(`searchPatientsSimple`, [api-patients.md](api-patients.md), section 5.3), its operation takes the column and direction.

## 5. Checks

- `M2SHELLTests` `PatientSelectSortTests`: the display fields that sort and those that do not; on the scratch database, synthetic patients
  searched and sorted by each column both ways (numbers as numbers, birth dates, no birth date and no phone last, the status names A to Z),
  page 2 following page 1 with no repeat, the phone number table's search sorted too, and the usual order when no column is chosen.
- Gallery G-PATSELECT-SORT at 100% and 150%: Select Patient with synthetic patients, before (no arrow) and after, sorted by Age ascending and by
  PatNum descending.
