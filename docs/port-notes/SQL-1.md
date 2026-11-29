# Port note: SQL-1 (the new database file and SQL steps without .NET)

Why: the owner's decisions of 2026-11-28, "For SQL, it shouldn't be window or Linux. It's just talking to Maria" and "DO NOT try to run
dotnet on linux" ([owner-questions.md](../decisions/owner-questions.md), "The database code on any system"). Design:
[specs/cross-platform-database.md](../specs/cross-platform-database.md), package SQL-1. No program change.

## What it does

- **`tools/sql_steps.py`** applies the fork's SQL migration steps, `db/migrations/<level>_<name>.sql`, to a database with the MariaDB
  client, in level order, and records each as `ForkMigrationRunner` does: `ForkMigrationInProgress` while it runs, then the level added
  to `ForkMigrationsApplied` and `ForkSchemaLevel` set to the highest. A step left in progress stops the next run. A badly named file,
  or a level used twice (by two SQL steps, or by a SQL and a C# step), is refused. The program runs C# and SQL steps in one level
  order and this tool only the SQL ones, so it refuses while a C# step below a pending SQL step has not run (it reads the C# levels
  from their `[ForkMigration(...)]` attributes): the program upgrades such a database first. `--list` shows what is pending. No step exists yet: the program runs SQL steps from package SQL-2.
- **Statements are split as the program's runner splits them (SQL-2)**, character for character: a `;` outside quotes ends a
  statement and must end its line; whole-line comments (`-- `, `--`, `#`) are dropped; each statement runs as
  `SET STATEMENT sql_mode='', time_zone='+00:00' FOR <statement>`. Refused, by both: a `;` with anything after it on its line, a
  line ending `;` inside a quoted string, text after the last `;`, and `DELIMITER`.
  A `-- log: <text>` line gives the next statement the log line the program writes when it changes rows (`{rows}` the
  count); two for one statement, an empty one, or one with no statement after it is refused by both. Applying prints
  them.
- **`tools/initsql.py`**: `check` loads `db/init/new-database.sql` into a scratch database and writes it back in
  `tools/DevDbTool/InitSqlWriter.cs`'s format, which must give the same bytes; `build` does the same with the pending SQL steps applied
  and writes the file; `write` writes any database in the format. Values are read as hex, so the client's escaping cannot change them,
  and every session runs with `time_zone` `+00:00` and an empty `sql_mode`, so the file loads and reads back as the same text on any
  server.
- **`tools/test_sql_tools.py`**: the step runner (order, recording, a failed step left in progress, refused names, a database without
  preferences left alone), the writer's values and escapes, the byte-for-byte check and a build with an example step.
- **`.github/workflows/database.yml`**: both on Linux against a MariaDB 10.11 service, on every push that touches `db/` or the tools.

Connection: the client's own settings (option files, the local socket), or `OPMS_DB_HOST`, `OPMS_DB_PORT`, `OPMS_DB_SOCKET`,
`OPMS_DB_USER` and `MYSQL_PWD`.

## Checked

`check` gives the committed file byte for byte on MariaDB 11.8 (Linux) and on 10.11 (the Database workflow); all eleven tests pass.
Today the committed file lacks C# step 2026112801 (API-PERMS, regenerated after its Windows build), so `build` refuses a new SQL step
until the file is regenerated, as it should. The Windows regeneration test
(`tests/ForkMigrationTests/InitSqlRegenerationTests.cs`) still compares a full rebuild from the seed dump with the committed file.

## Not in this package

The program running `.sql` steps (SQL-2) and the first SQL step (SQL-3). The header still names `tools/New-InitSql.ps1`, as the C#
writer writes it; both writers change it together when SQL-2 lands.
