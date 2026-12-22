# Port note: API-ROWS, one adapter for every plain table

Design: [api-rows.md](../specs/api-rows.md), F0-3 of the [migration plan](../specs/api-migration.md). A feature of the fork's own (no Open Dental code). Specification: OpenPMS-Dental-API `ccb6131`.
**The program is unchanged:** the setup lists are known to the routing and switched off.

## What was built

| Part | Where |
|---|---|
| The tables' list, and each one's description | `tools/api-client/rows.txt` (19 tables), `Generated/ApiRowTables.g.cs`, `Api/Rows/ApiRowTable.cs` |
| The generator's rules for it | `generate_api_client.py` (`RowTables`), `test_generate_api_client.py` |
| A row as JSON and back | `Api/Rows/ApiRowValues.cs` |
| Insert, Update, Delete, Sync | `Api/Rows/ApiRows.cs` |
| A save sent again after a lost answer | `Api/Rows/ApiKeptSaves.cs`, kept by the session (`ApiSession.KeptSaves`) |
| 409 `in_use` | `ApiInUseException`, `ApiInUseReference` (`ApiException.cs`), read by `ApiTransport` |
| The area, switched off | `ApiArea.SetupLists`, `Api/Rows/ApiSetupLists.cs` |
| Zip codes, the first table routed | `Data Interface/ZipCodes.cs`; `FrmZipCodeEdit` keeps the row it loaded; it and the two lists show a refusal and stay open |

The pin moves from `8a4a1db` to `ccb6131`: lists saved whole for appointment types and appointment field definitions, an `Idempotency-Key` on six single updates, `Problem.count`. In the client's older part only
the permissions named in "Not authorized for" change (claims, recalls, a patient made from a contact).

## Columns

The class's public instance fields are the columns, but those marked `IsNotDbColumn`. Reflection finds them once for each table.

| Column | Treated as |
|---|---|
| `[XmlIgnore]` colours and `TimeSpan`s | The field is the column. The property beside it is only its XML form and is never read. A colour goes as its ARGB number, so `Color.Empty` and black without opacity are the same, as in the database |
| `TimeSpan` | `[-]HH:MM:SS` for all, whole seconds, up to 999 hours |
| Enum | By name, from the specification's own numbers (`x-enum-values`), however the database stores it. A number without a name is refused when sent; the API answers `null` for one |
| Flags | The names of the bits set. A bit without a name is refused when sent, and does not count in a comparison |
| `TimeStamp`, `DateEntry`, `DateTEntry` | Never sent, never a change, never a conflict |
| `DateEntryEditable`, `DateTEntryEditable` | Not sent by a create (the program's insert writes now, whatever the row holds); an update sends them |
| `ExcludeFromUpdate` | Sent by a create; not by an update, and not compared, as in the program's update |
| `CleanText` | Cleaned as the program's writers do; other text only as they do any text (symbols the database cannot keep) |
| `Double` with decimal places | Rounded to them; every other number that is not money to two, as the program's writers do. Money goes as it is: the API rounds it |

## Choices where the design was silent

- **A column that would be lost stops the save.** The program's update writes every column; the API's does not. A changed column it does not take is a mistake in the routing, so it is thrown as one, before anything is sent. A create does the same for a column in `rows.txt` that is
  not served and is not empty; one the API writes itself (a total, the user who entered it) is left to it.
- **A row that already is as wanted is saved.** Otherwise an update whose answer was lost would be refused, at the second try, as someone else's change.
- **A key is kept with the object the window saves,** in the session, and forgotten with it. The key stays when the row was changed after a lost answer: a new one could add the row twice.
- **A row of a list whose key the old list does not have is new,** as in `Crud.Sync`. Unlike it, `Sync` leaves the list's own order alone.
- **Rows go in the order of their `ItemOrder`,** not of the list object: that is what the program stores.
- **An answer is input:** a missing or wrong column refuses it (`invalid_answer`) by the column's name. An answer of a list save that does not match what was sent says that the list was saved and must be opened again.
- **A date and time is read as the practice's wall clock** (the answer's own offset left aside), as the e-mail area does, and written with this computer's offset.
- **`ApiTransport` sends an `Idempotency-Key` with any operation that takes one,** and sends such a call a second time when the connection failed. Until now that was for `POST` alone, and no other operation of the client took one.

## What a table needs before it is routed

- **Supplier:** `UserName` and `Password` are edited in the Suppliers window and are not served.
- **SupplyOrder, TimeAdjust, Equipment:** `AmountTotal`, `IsAuto`, `SecuUserNumEntry` and `DateEntry` are the API's to write; a writer of the program that changes one of them in an update is refused.
- **Date columns the specification has as a date and time** (found by a look at all 323 tables the generator can describe, not in `rows.txt`): `ProcTP.DateTP`, `TreatPlan.DateTP` and `TaskList.DateTL` are dates in the class and the
  database. `SupplyCount.DateTimeClosed` is a date and time in the database, and the class lacks `SpecialType=DateT`. `HieClinic.TimeOfDayExportCCDEnd` is computed by the class and is no column.

## Tests

- `ApiRowTableTests` (4): the class and the specification agree for every table, every column kind is among them, and a full and an empty row come back equal.
- `ApiRowsTests` (24), against `FakeRowsApi`, which serves any described table by the contract: every table added, changed column by column, and deleted; values; money; an answer that is wrong; a change made elsewhere before and between; a row gone; a column that
  would be lost; in use; lists; lost answers and a save stopped part-way; zip codes with no database; the area switched off.
- `test_generate_api_client.py` (6): every kind, what stops the generator, a list saved whole.
- Run for the package: the full build of `OpenDental.Local.slnf` with analyzers, then `OpenPmsApiTests`, `ProjectFileTests`, `NoHqTests` and `FormatParityTests` (x64), and `check_doc_links.py`.

## Not done

Reads for windows, and the routing of the other tables: each goes with its area's own package. No window looks different; `DirectWriters.tsv` is unchanged, as the direct code stays.
