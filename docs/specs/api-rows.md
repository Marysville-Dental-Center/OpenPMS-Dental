# Rows through the OpenPMS API: one adapter for every plain table (API-ROWS)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: **built** (2026-12-22), in version 1.0 ([port note API-ROWS](../port-notes/API-ROWS.md)), with zip codes routed as the first table. It is F0-3 of the [migration plan](api-migration.md): the program's side of plain saves (a row added, changed or deleted, a list saved whole). The
service's side is its `docs/core-writes.md`, whose section 4 is the contract.

## 1. Why one adapter

The specification's core schemas are generated from the program's table classes: the same field names, with `x-table`, `x-key` and `x-color`. About 250 resources have only create, update and delete. Typed
classes and hand-written mappings for each, as the recalls area has, would be some 40,000 lines that all say the same. Instead one class maps any row by a generated description of its columns.
Saves with rules of their own (Edit Patient, Set Complete) keep typed operations and are not part of this.

## 2. The description: `Generated/ApiRowTables.g.cs`

`tools/api-client/generate_api_client.py` gains a second list, `rows.txt` (one table class name a line, and below it `Class.Column reason` for a column that is not served), and writes for each: the table class, the collection's path, the key field, the operations it has (get, create,
update, delete, get all, replace all, and the list by filters with the size of its page), and its columns: JSON name, kind (key, whole number, number, money, yes/no, text, date, date and time, time, enum, flags, colour), whether it may be null, and which of create, update and an item of the list take it.
For a list saved whole it also says which column an item's place sets (`ItemOrder`), and what the list and an item take beside the columns.
A column kind the generator cannot tell stops it with the column's name. It stops too for a table whose create or update takes more than its columns (a payment's splits), unless `rows.txt` names each of
those fields (`Class+Field what it is`: a save of its own sends it, the adapter never does), and for one that has no plain save: those need typed operations.
A table that is only read is marked `Class!save why`: the claims' tables, a procedure's notes, the code systems. It has its reads, its list and its filters, and none of its saves is described, so the adapter refuses them. `--check` covers the file too; `test_generate_api_client.py` holds these rules on a made-up specification.

The program's class and the description must agree: a test walks every described table and fails for a column the class does not have, a public database column of the class the description lacks (unless
named in `rows.txt` as not served, with the reason), a type that does not fit its kind, or an enum whose names or numbers differ from the specification's.

For reading it writes a second file, `Generated/ApiRowFilters.g.cs`: for each table a class with the filters that its list declares ([api-reads.md](api-reads.md), section 3.2). An enum's C# type is read from the table class. A filter is made only when the specification says what it compares; one of a kind that the generator cannot tell stops it.

## 3. The adapter: `Api/Rows/ApiRows.cs`

Its reads (`Get`, `GetMany`, `List`) are in `ApiRowReads.cs` and described in [api-reads.md](api-reads.md), section 3.2.

| Call | What it does |
|---|---|
| `Insert(row)` | create, with every field the create takes; the new key is put into the row and returned, as `Crud.Insert` does |
| `Update(rowNew, rowOld)` | nothing when no column differs; else reads the row from the API, compares it with `rowOld`, and sends only the changed fields with the read's ETag |
| `Update(rowNew)` | for callers that hold no old row: compares with what the API has now and sends the differences. It cannot tell a change made elsewhere, so a caller is given an old row where its window has one |
| `Delete(row)` | reads for the ETag, then deletes |
| `Sync(listNew, listOld, extra, funcGetItemExtra)` | reads the whole list (`GET /<collection>/All`), compares it with `listOld`, sends the new list; the new keys and places are put into `listNew`'s rows. `extra` holds what the window saves with the list (two preferences with the appointment types), `funcGetItemExtra` what one row asks for beside its columns (its new colour on future appointments) |

- **Someone else's change.** While windows still read the database directly they have no ETag. The compare in `Update` and `Sync` closes that gap: when the API's row differs from the row the window loaded, in any column a save
  writes, nothing is sent and the caller gets `ApiPreconditionFailedException` ("changed on another computer"), as for a 412. A column only the API writes is left out: no save overwrites it. A row that already is as the window wants it is saved: the answer of the first try was lost.
- **A field that is left out.** An answer can be without some columns of a row. Such a column is *not known here*: it is never read as an empty value, never compared and never sent back. `Api/Rows/ApiLeftOut.cs` names the columns that may be left out, by class, and is their one home;
  any other missing column still makes the answer unusable (`invalid_answer`), and the log names the operation and the column. (The specification is to mark them; the names then come with the generated row tables.) The row remembers which columns it came without (`TableBase.IsColumnNotKnown`), and so does a copy of it. A save compares and
  sends only what is known: a column that the API's row is without goes with the save only when the person changed it against the row the window opened with (`rowOld`), and the API then decides. A caller without an old row cannot tell that, so a window whose table is named there passes the row it opened with
  (`Screens.Update`). A preference comes with its name and, to a user without the right to it, without its value (`Pref.ValueString`): that is not an empty value, and no list in memory may take it for one. A record saved whole (`ApiWhole.TypeLeftOut`: clearinghouses) and an item of a list are sent without the member. The windows that show or need such a value read it from the database, as before.
- **A program link's setting that is not told.** The value of a credential, or of a high security setting for a user who may not see it, is absent from the answer (`null` is taken the same way), and the row says `IsMasked` or `IsHighSecurity`. Any other setting without its value makes the answer
  unusable. Both are stored columns too: a value that is there is that value, whatever they say. `ProgramProperty.IsValueTold` asks without an error; reading the value is an error with the setting's name. The link's other settings stay usable. Whoever asks only whether a credential is entered
  (is the button shown, what is missing in the setup) asks `SecretReadResult.IsEnteredOrNotTold`: one that was not told counts as entered, and the call that needs it says what is wrong. A save sends nothing of a value that was not told, never an empty one; one that is typed, or emptied on purpose
  (`SetValueTyped`), is sent. Its security level alone cannot be changed: that needs the value again.
- **A user's own password for a program link** (`UserOdPref` of the kind `ProgramPassword`) is stored and never answered: its row comes without `ValueString`. `UserOdPref.IsValueTold` says so. A user's setting of any other kind
  without its value makes the answer unusable.
- **A procedure without a status.** An old row can hold 0, which is no status. The API answers it as `null`, in the windows' answers as `None` (`ProcStatOfRow`), and leaves it out of a multiple-visit link. The program's row has 0 then, as it is read from the database, never "treatment planned". No save sends it: a status that a person did not change is left out.
- **Nothing is dropped in silence.** The program's own update writes every column. When a changed column is one the operation does not take, or the API does not serve, the save is refused before it is sent
  (`InvalidOperationException` with the column's name): the table needs an operation for it before it is routed.
- **A text longer than its column** is refused before it is sent, as the API refuses it (400 with the field and the limit); the database cut it without a word ([text-lengths.md](text-lengths.md)).
- **Values** go by the contract: 0 as `null` for a key, an empty date as `null`, `null` text as `""`, an enum by name, a date and time with this computer's offset in whole seconds, a time as `[-]HH:MM:SS`, numbers invariantly. Before that a value is made what the program's own writers would have
  stored: a note cleaned, a number that is not money rounded to its decimal places. What an insert stamps (`DateEntry`, `DateTStamp`) is left to the API and is neither a change nor a conflict. Money is compared after rounding to cents as the API does,
  so a stored fraction of a cent is neither a change nor a conflict. A negative number in a key column is an error when it is sent; the API answers a record's `ClinicNum` below 0, which an old row may hold, as `null`, which counts as unchanged and is not sent. In any other column a number below 0 is compared as it is (a clinic's billing provider of -1 is the treating provider). A column where one has a meaning is described as a whole number. A date before 1880 is served as `null`, so an update with an empty date does not clear one.
- **A list's order.** An item's place is its order: `ItemOrder` is never sent in an item. The rows go in the order of their `ItemOrder`, which is what the program stores, whatever order the list object is in; a changed order is a change, here or elsewhere.
  An unchanged column of a row goes back exactly as the API served it: it neither checks nor writes that.
- **Answers.** 409 `in_use` becomes `ApiInUseException` with the first records that use the row and the count of all, from which the business class builds the program's own message. 400 and 422 with field errors keep the API's words. A list has no greatest length since specification `f5ad32b`. 403, 404 and an API that is away are as in the other areas.
- **Retries.** Every create and replace, and each update that takes one, carries an Idempotency-Key. It is kept with the row or list the window holds until an answer came, so Save pressed again cannot add a row twice: a create whose row was changed since is refused
  (`idempotency_mismatch`, with a sentence that says to open the window again), and a list goes again word for word, without being read first. A list save that stopped part-way is refused at the retry (412).
- **Rows that cannot trade places.** Appointment field definitions: two rows cannot swap their names in one save, nor one take another's: 422 "Field name already in use.".
- **No signal, no log line.** The API sends the refresh signal and writes the security log line of a routed save, so the business class returns before its own. Caches of this computer are refreshed by the same signal as today.

## 4. Routing a table

In the business class, first thing in each writer:

```csharp
if(ApiRouting.IsRouted(ApiArea.SetupLists)) {
	return ApiRows.Insert(zipCode);//Api.Rows.ApiRows
}
```

The checks the class makes itself stay before it when they need no database; those the API makes too are its answer. The direct code stays below for the tests' direct mode, and `DirectWriters.tsv` marks the table `routed` when
its area is switched on. `Api/Rows/ApiSetupLists.cs` lists the tables routed. The window keeps a copy of the row it loaded and shows an `ApiException`'s message. `ApiArea.SetupLists` lands outside `AreasInThisBuild`: the program is unchanged until the area is served.

## 5. Tests

- Every described table: the class and the description agree (section 2), and a row with a distinct value in every column comes back equal through the JSON, with the empty values too.
- Against a stand-in that keeps rows and computes ETags for any described table: insert, change one field (only that field is sent), change nothing (nothing is sent), a change made elsewhere before and between, delete, in use, a list with a new, a changed and a removed row,
  the new keys by place, an answer lost and sent again with the same key.
- With an area on and no database connection, a routed writer that touches the database fails the test (the write guard).

## 6. Not here

Reads for windows (section 7 of the plan), typed operations for saves with rules, files.
