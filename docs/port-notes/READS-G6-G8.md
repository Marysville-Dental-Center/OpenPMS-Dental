# READS-G6, G7, G8: the switch, the guard and the two lists

Three pieces of the groundwork for [reading through the OpenPMS API](../specs/api-reads.md#151-groundwork-rd-0). None changes what the program does: no area is read through the API yet.

## G6: is an area read through the API?

`ApiRouting.IsReadRouted(ApiArea)`, beside `IsRouted`, which speaks of saves. `ApiRouting.AreasReadInThisBuild` is the switch and is empty. A release that moves an area's screens adds the area there, once and for every computer.

- **Off, it asks nothing:** no address, no capabilities, no preference. A test counts it.
- **On, there is no way back to the database.** It answers yes, or it throws the exception for an API that is away or too old, as `IsRouted` does for an area without a setting.
- **The operations come first.** `GetReadOperationIds` names what an area needs of the service. It is empty for each area, and an area without a name there counts as not served, so nobody can switch one on by the list alone.

The tests are in `tests/OpenPmsApiTests/ReadAreaTests.cs`. One holds the rule that a screen must not show a table that is still written directly: such a write raises no event, and other computers would show the old state. It reads the tables of each area from [api-reads.tsv](../specs/api-reads.tsv) and the direct writers from `tests/ProjectFileTests/DirectWriters.tsv`.

**Open, for the package that moves claims:** claims have a setting, so they are never in `AreasInThisBuild`. The rule therefore holds back every area whose screens show a claim table. That is right as long as a practice can save claims directly.

## G7: the guard

`DataConnectionBase/DatabaseGuard.cs`. A test writes `using(DatabaseGuard.Scope scope=DatabaseGuard.On(tables))`; without tables every command is refused. While it is on:

- **A command that goes through `DataConnection` throws** `DatabaseGuardException` before it is sent, and with no tables before a connection is opened. All its ways of sending go through one method, and a test reads the source to keep it so.
- **A command that another class sends through the driver itself** cannot be stopped. The driver tells of it when it is over, and it is put into the list. `ForkSettings`, `RecordLocks` and `DocumentPairs` are such classes.
- **`scope.Refusals` has every one**, because many callers catch every exception. A test looks there at its end. An entry names the tables and the method that asked, never the SQL text, which has the values.

In the program nothing calls `On`. Each command then costs one look at a field.

The tables are found by a small reader of SQL words: joins, lists with commas, nested questions, names in back quotes and with their database, comments (also those that the server executes), texts in quotes, and the statements that change a table. A temporary table is named as any other; its name is no table's of the program.

### A bug found on the way

`DataConnection.GetList` closed its reader without looking whether there was one. When the connection was lost before the answer came, the error said "Object reference not set to an instance of an object", and the program neither waited for the connection nor tried again, as `GetTable` does. Lists of patients, procedures and claim procedures are read this way. Fixed, with a test.

## G8: the lists that only get shorter

Both are in `tests/ProjectFileTests/`, held by `DirectReaderTests`, and read the source only. A new entry or a higher number fails. So does a lower one, until the list is made shorter. `OPMS_WRITE_DIRECT_READERS=1` writes both anew.

| List | A row | Now |
|---|---|---|
| `DirectReaders.tsv` | a table: calls of the generated readers, and SQL that reads it | 420 tables, 6,883 reads |
| `UiThreadReads.tsv` | a class of the windows: how many different reading methods it calls and waits for | 809 classes, 3,521 in all |

- **What counts as a read that waits:** the rules of `tools/read_inventory.py`, in C# (`SourceMethods.cs`), so that the test needs no Python. A list kept in memory does not count, nor what a save reads on its way, nor what stands inside `Task.Run` or a new thread.
- **A read through `ApiRows` counts too.** Moving a read to the API does not make a window stop waiting, so it does not make the second list shorter. Loading in the background does.
- **What it does not see:** calls through an object or a delegate. The program is not switched on by these lists; the guard proves that.
- The script stays as it is: it makes the inventory of the design, with files, lines and operations.
