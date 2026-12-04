# Rx Setup: import prescription templates from a file

**Status:** design approved (owner, 2026-12-03: "Approved"). Package **RX-IMPORT**. Built: [port note RX-IMPORT](../port-notes/RX-IMPORT.md),
[how-to](../how-to/import-prescription-templates.md).

An office that starts from a published dental drug reference, or moves its templates from another computer, has to type each
prescription template into **Setup > Prescriptions** one at a time: Add New, then Drug, Sig, Disp, Refills, Notes and Controlled, for
each of what can be a hundred templates. This package adds **Import...** to the Rx Setup window: it reads a CSV file, shows what it will
add, and adds it in one step.

## 1. What it does

1. In **Setup > Prescriptions** (the Rx Setup window), the user clicks **Import...** and picks a `.csv` file.
2. The program reads and checks the whole file first (section 3). A file with any bad row is refused as a whole, with the row, the column
   and the reason for each problem; nothing is added.
3. A preview window lists every row with its fields, marks the rows that are the same as a template already in the list ("already
   there", skipped), and says how many will be added.
4. **Import** adds the new rows as templates; **Cancel** adds nothing. The Rx Setup list then shows them.

Importing the same file again adds nothing: its rows are all "already there". An edited file adds only the rows that changed, as new
templates; the old ones stay until the user deletes or combines them (Rx Setup's **Combine** merges duplicates as it does today).

Not in this package: exporting templates to a file, updating or deleting templates from a file, and Rx alerts (`rxalert`), which stay
edited per template in Rx Def Edit.

## 2. The file

A CSV file (RFC 4180: comma-separated, fields with commas, quotes or line breaks in double quotes, a quote inside a field doubled),
UTF-8 with or without a byte-order mark. The first row names the columns; the order is free, names are matched ignoring case and
spaces, and an unknown column name refuses the file (a misspelled column must not drop its data silently).

| Column | Required | Holds | Limit |
|---|---|---|---|
| `Drug` | yes | The drug as it prints on the prescription | 255 characters, not blank |
| `Sig` | no | Directions for the pharmacist | 255 characters |
| `Disp` | no | Amount to dispense | 255 characters |
| `Refills` | no | Number of refills | 30 characters |
| `Notes` | no | Notes for the prescriber; not copied onto the prescription | 255 characters |
| `IsControlled` | no | A controlled substance (changes how it prints) | `1`/`0`, `true`/`false`, `yes`/`no`; blank is no |
| `IsProcRequired` | no | A procedure must be attached when printed | as `IsControlled` |
| `PatientInstruction` | no | Directions for the patient | 4,000 characters |
| `RxCui` | no | The RxNorm code | a whole number, 0 or more; blank is none |

The limits are the columns' own (`rxdef`; Open Dental's schema, unchanged). `PatientInstruction` is a `text` column; 4,000 characters is
this package's bound for an imported value, ample for directions. Line breaks are allowed in `Notes` and `PatientInstruction` only; no
other control characters anywhere. A cell is trimmed of leading and trailing spaces.

The file is untrusted input (CLAUDE.md): at most 1 MB and 2,000 data rows; a file over either is refused before it is parsed. A row with
more or fewer cells than the header is a bad row. Parsing is invariant (no culture), and the file is read once into memory and closed.

## 3. Checks and refusals

All checks run before anything is written, in a class with no window or database (`RxDefImport`, in OpenPmsDentalBusiness), so they are
tested without either:

- the size and row bounds; the header (unknown, missing `Drug`, repeated column);
- each cell against its column (length, characters, booleans, `RxCui`);
- a row the same as an earlier row of the file is a bad row ("row 12 repeats row 7"): the file has a mistake the user should see.

The refusal lists up to 50 problems ("Row 12, Sig: 302 characters; at most 255") and says how many more there are. The log gets the file
name and the problem count, never cell contents.

"The same as a template already there" compares every imported column, after trimming, ordinally (the same drug with a different Sig is a
different template, as drug references that give one drug for several uses need).

## 4. Writing

Each new row becomes an `RxDef` added with `RxDefs.Insert`, exactly as Rx Setup's **Add New** adds one (owner, 2026-12-03: "Same as Add,
direct"). Rx templates are not yet an area the program routes to the OpenPMS API (API mode, section 3.1), so the table keeps one writer;
when the Rx area is routed, Import moves with Add to the area's adapters. This is a recorded exception to "new features take the API path"
([owner-questions.md](../decisions/owner-questions.md), 2026-12-03).

`rxdef` is a MyISAM table (Open Dental's), so the rows cannot be one transaction. Import adds them in file order; if one fails, it stops,
says how many were added and which row failed, and logs the error with the row number. Because rows already there are skipped, running the
import again after fixing the cause adds the rest.

After the import: one security log entry, `Setup`, "Rx Setup: imported N prescription templates from <file name>"; the Rx Setup list is
refilled.

## 5. Permissions

Rx Setup opens only with **Setup**, as today. Import checks **Setup** again when clicked (`Security.IsAuthorized`), so a window left open
after a sign-out cannot import. No new permission.

## 6. Where it lives (ui-organization.md 6.1)

- [x] **Daily part:** none; this is setup (U2).
- [x] **Setup home:** Open Dental's own Rx Setup window (**Setup > Prescriptions**), the feature's existing setup home (U1, U2).
- [x] **Attention count:** none (U4).
- [x] **In-context shortcut / actions on a value:** none (U5).
- [x] **New module:** none (U6).
- [x] **Name and place:** **Import...** in the window's bottom button row, after **Add New** (U7: the end of its group, the add actions).
  The row has room between Add New and Combine; nothing of Open Dental's moves (U11).
- [x] **Hidden:** never; without Setup the click says which permission is needed (U8).
- [x] **Windows:** the preview is an ordinary window opened by the click (U10, CLAUDE.md "Native UI").
- [x] **Open Dental's elements:** unchanged (U11).

## 7. Tests

- `RxDefImportTests` (no database, class-level parallel): the header rules, quoting (commas, quotes, line breaks), a BOM, each column's
  limits and characters, booleans, `RxCui`, the size and row bounds, repeated rows, "already there", and that a refused file yields no
  rows to write.
- A database test (scratch database): a file of three rows imports three templates with every field; importing it again adds none; a
  changed Sig adds one.
- The window: the before/after gallery at 100% and 150% for Rx Setup (the new button) and the preview window, and the layout grid
  checks (CLAUDE.md, UI).

## 8. Docs

A how-to, `docs/how-to/import-prescription-templates.md`, with a screenshot of the preview and an example file (synthetic, three rows);
the port note `docs/port-notes/RX-IMPORT.md`; this design linked from `docs/README.md`.
