# Port note: RX-IMPORT, Rx Setup imports prescription templates from a CSV file

Package RX-IMPORT, built on `main`. Design: [rx-setup-import.md](../specs/rx-setup-import.md), approved by the owner on 2026-12-03. A new
feature of this program (not an Open Dental port). No schema change, no new permission, no setting: Import writes Open Dental's `rxdef`
rows exactly as Rx Setup's Add New does. Synthetic data only.

## What was built

- `OpenPmsDentalBusiness/Misc/RxDefImport.cs` (new), with no window or database: `ReadFile` (at most 1 MB, checked before reading; read
  once and closed), `Parse` (strict UTF-8, a byte-order mark allowed; RFC 4180 records; at most 2,000 data rows; the header matched to the
  nine columns ignoring case and spaces; every cell trimmed and checked against its column; repeated rows), `MarkAlreadyThere` (every
  imported column compared, trimmed, ordinally) and `Write` (the rows not already there, in file order, through a given insert; stops at the
  first database error and names its row). A file with any problem is refused as a whole: the result has the problems and no rows. Rows
  are numbered as a spreadsheet shows them (the header is row 1). The refusal lists the first 50 problems and how many more there are; the
  log gets the file name and the problem count, and a failed insert's row number and error type and number, never a cell or the error's
  message.
- `OpenPmsDental/Forms/FormRxSetup`: **Import...** in the bottom row after **Add New** (U7). It checks **Setup** at the click, refuses a bad
  file in a copyable message window (`MsgBoxCopyPaste`), and otherwise opens the preview, then refills the list.
- `OpenPmsDental/Forms/FormRxImportPreview` (new window, on the layout grid): every row with its fields, "Add" or "Already there" (greyed),
  the count to add; **Import** (disabled when nothing is new) checks **Setup** again, writes through `RxDefs.Insert` and makes one security
  log entry, `Setup`, "Rx Setup: imported N prescription templates from <file name>". A failed row stops the import with a message naming
  the row and how many were added; importing again adds the rest.
- **API path:** a recorded exception (owner, 2026-12-03, design section 4): Rx templates are not yet routed to the OpenPMS API, so Import
  writes beside Add New; it moves with Add when the area is routed.

## Tests

- `tests/RXIMPORTTests` (new assembly, class-level parallel): `RxDefImportTests` (no database: the header, quoting, a byte-order mark, not
  UTF-8, each column's limits and characters, booleans, `RxCui`, the size and row bounds, blank lines, repeated rows, the 50-problem
  refusal text, "already there", the write order and its stop at a failure, the log texts) and `RxDefImportDbTests` (`[DoNotParallelize]`,
  scratch database `rximp_*`: three rows add three templates with every field; again adds none; a changed Sig adds one). 27 tests pass.
- UiRefreshTests: the preview on the grid list (`grid-windows/10.tsv`), the layout snapshot (`layout-snapshot/10.tsv`), the element
  inventory (`UI-13-inventory.tsv`). UiRefreshTests and WindowChecksTests pass.

## Gallery

Drawn by FitGallery at 100% and 150% (`OPMS_UI_FIT_GALLERY_WINDOWS=OpenPmsDental.FormRxSetup,OpenPmsDental.FormRxImportPreview`,
`OPMS_UI_FIT_GALLERY_FONT=program`): Rx Setup before (from the previous designer file) and after, and the preview with the rows of a
synthetic file (`OPMS_UI_RXIMPORT_GALLERY=1`, `RxImportGallery`, one row already there). At 150% the preview's rows are filled after the
gallery's font pass, so their text is drawn at the 100% size in rows laid out for 150%: a gallery limit, not the window's. **Approved by
the owner on 2026-12-03** (gallery G-RX-IMPORT in `tests/WindowChecksTests/UiApproved/approved.tsv`).

## Docs

The how-to [Import prescription templates from a file](../how-to/import-prescription-templates.md), with the preview's screenshot
(`docs/screenshots/howto-rx-import-preview.png`); the release notes.
