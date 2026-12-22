# Rows through the OpenPMS API: one adapter for every plain table (API-ROWS)

Status (2026-12-22): design, being built. It is F0-3 of the [migration plan](api-migration.md): the program's side of plain saves (a row added, changed or deleted, a list saved whole). The
service's side is its `docs/core-writes.md`, whose section 4 is the contract; the points this program asked to change there on 2026-12-22 are marked "asked".

## 1. Why one adapter

The specification's core schemas are generated from the program's table classes: the same field names, with `x-table`, `x-key` and `x-color`. About 250 resources have only create, update and delete. Typed
classes and hand-written mappings for each, as the recalls area has, would be some 40,000 lines that all say the same. Instead one class maps any row by a generated description of its columns.
Saves with rules of their own (Edit Patient, Set Complete) keep typed operations and are not part of this.

## 2. The description: `Generated/ApiRowTables.g.cs`

`tools/api-client/generate_api_client.py` gains a second list, `rows.txt` (one table class name a line), and writes for each: the table class, the collection's path, the key field, the operations it has (get, create,
update, delete, get all, replace all), and its columns: JSON name, kind (key, whole number, number, yes/no, text, date, date and time, time of day, enum, flags, colour), whether it may be null, whether create and update take it.
A column kind the generator cannot tell stops it with the column's name. `--check` covers the file too.

The program's class and the description must agree: a test walks every described table and fails for a column the class does not have, a public database column of the class the description lacks (unless
named in `rows.txt` as not served, with the reason), a type that does not fit its kind, or an enum whose names differ from the specification's.

## 3. The adapter: `Api/Rows/ApiRows.cs`

| Call | What it does |
|---|---|
| `Insert(row)` | create, with every field the create takes; the new key is put into the row and returned, as `Crud.Insert` does |
| `Update(rowNew, rowOld)` | nothing when no column differs; else reads the row from the API, compares it with `rowOld`, and sends only the changed fields with the read's ETag |
| `Update(rowNew)` | for callers that hold no old row: compares with what the API has now and sends the differences. It cannot tell a change made elsewhere, so a caller is given an old row where its window has one |
| `Delete(row)` | reads for the ETag, then deletes |
| `Sync(listNew, listOld, extra)` | reads the whole list, compares it with `listOld`, sends the new list; the new keys are put into `listNew`'s rows by place; `extra` holds what the window saves with it |

- **Someone else's change.** While windows still read the database directly they have no ETag. The compare in `Update` and `Sync` closes that gap: when the API's row differs from the row the window loaded, in any column the program shows
  or writes, nothing is sent and the caller gets `ApiPreconditionFailedException` ("changed by someone else"), as for a 412.
- **Values** go by the contract: 0 as `null` for a key, an empty date as `null`, `null` text as `""`, an enum by name, a date and time with this computer's offset in whole seconds, numbers invariantly. Money is compared after rounding to cents as the API does,
  so a stored fraction of a cent is neither a change nor a conflict. A negative number in a key column is an error unless the description says the column has such a meaning.
- **Answers.** 409 `in_use` becomes `ApiInUseException` with the code, the references and the count, from which the business class builds the program's own message. 422 with field errors keeps the API's words. 403, 404 and an API that is away are as in the other areas.
- **Retries.** Every create and replace carries an Idempotency-Key, kept for the retry of the same save (asked for replace).
- **No signal, no log line.** The API sends the refresh signal and writes the security log line of a routed save, so the business class returns before its own. Caches of this computer are refreshed by the same signal as today.

## 4. Routing a table

In the business class, first thing in each writer:

```csharp
if(ApiRouting.IsRouted(ApiArea.SetupLists)) {
	return ApiRows.Insert(zipCode);
}
```

The checks the class makes itself stay before it when they need no database; those the API makes too are its answer. The direct code stays below for the tests' direct mode, and `DirectWriters.tsv` marks the table `routed` when
its area is switched on. `ApiArea.SetupLists` lands outside `AreasInThisBuild`: the program is unchanged until the area is served.

## 5. Tests

- Every described table: the class and the description agree (section 2), and a row with a distinct value in every column comes back equal through the JSON, with the empty values too.
- Against a stand-in that keeps rows and computes ETags for any described table: insert, change one field (only that field is sent), change nothing (nothing is sent), a change made elsewhere before and between, delete, in use, a list with a new, a changed and a removed row,
  the new keys by place, an answer lost and sent again with the same key.
- With an area on and no database connection, a routed writer that touches the database fails the test (the write guard).

## 6. Not here

Reads for windows (section 7 of the plan), typed operations for saves with rules, files.
