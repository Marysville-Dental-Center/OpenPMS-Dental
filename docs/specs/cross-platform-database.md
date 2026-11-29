# The database code on any operating system

Owner decisions of 2026-11-28 ([owner-questions.md](../decisions/owner-questions.md), "The database code on any system"): "For SQL, it
shouldn't be window or Linux. It's just talking to Maria. Should work anywhere." A first design moved the program's C# upgrade code into
portable .NET libraries; the owner chose instead to keep database work out of .NET: "yes, go with your recommendation. DO NOT try to run
dotnet on linux". This design replaces the first one.

Status: SQL-1 built ([port note](../port-notes/SQL-1.md)); SQL-2 built ([port note](../port-notes/SQL-2.md)); SQL-3 built ([port
note](../port-notes/SQL-3.md)). Packages in section 5.

## 1. The idea

New database changes are **plain SQL files**, applied by the program on Windows and by any MariaDB client anywhere. The new database file
and the database checks are made with **MariaDB and small scripts** (Python standard library and the `mariadb` command-line client), so
they run on Linux, Windows or macOS with nothing from .NET.

What stays as it is: Open Dental's frozen convert chain, the 39 C# fork migration steps written before this, adoption of an Open Dental
database, and the program's own C# generator (`tools/New-InitSql.ps1`), all on Windows. They are history; nothing new is added to them
unless a step needs logic SQL cannot express.

## 2. SQL fork steps

- **Where:** `db/migrations/<level>_<name>.sql`, one file per step. The level is the fork's usual `yyyyMMddNN` number, in the same sequence
  as the C# steps; a level is used once, by one kind of step.
- **What a file holds:** statements separated by `;` at the end of a line; no `DELIMITER`, no procedures, no client commands. Each statement
  is safe to run again where it can be (`INSERT ... SELECT ... WHERE NOT EXISTS`, `CREATE TABLE IF NOT EXISTS`), because MyISAM rolls
  nothing back and a step cut short is run again. A file starts with a comment saying what it does and why. The fork's schema rule holds:
  new tables only (`ForkTableSet`), never a change to Open Dental's tables' structure; data changes to their rows only where a C# step
  would also be allowed to make them.
- **What the program logs** (SQL-3): a comment line `-- log: <text>` before a statement gives its line in the migration log, with `{rows}`
  replaced by the rows it changed, shown only when it changed at least one, so a step converted from C# keeps the log lines the adoption
  runbook quotes. A statement without one is logged as itself with its row count. For `tools/sql_steps.py` it is a comment.
- **Recorded the same way:** applying a step adds its level to the `ForkMigrationsApplied` preference and sets `ForkSchemaLevel`, exactly as
  `ForkMigrationRunner` does, so a database upgraded by either path looks the same.
- **The program:** `ForkMigrationRunner` gets a second kind of step, read from the `.sql` files built into the business library as
  embedded resources, and runs both kinds in level order. A small change on Windows (package SQL-2), built and tested there.
- **Anywhere else:** `tools/sql_steps.py` applies the pending SQL steps to a database with the `mariadb` client and records them, for
  development databases and tests.

## 3. The new database file without .NET

`tools/initsql.py` makes `db/init/new-database.sql`:

1. creates a scratch database and loads the committed `new-database.sql` into it;
2. applies the SQL steps it does not have yet (as section 2) and updates the version markers the C# generator writes;
3. writes the database back in the C# writer's format (`tools/DevDbTool/InitSqlWriter.cs`: a header, the session settings, every table in
   name order with its `SHOW CREATE TABLE` without the `AUTO_INCREMENT` counter, rows in primary key order as multi-row `INSERT`s, values
   as the server prints them, LF line ends), byte for byte;
4. drops the scratch database.

**Checked by itself:** with no new step, load and write must give back the committed file exactly; a test does this on every run, so the
Python writer cannot drift from the format. **Checked against the program:** on Windows, `tests\ForkMigrationTests\InitSqlRegenerationTests`
keeps rebuilding the file from the seed dump with the C# chain and comparing it with the committed one, so the two paths must agree.

## 4. Database checks anywhere

Checks that only need MariaDB move to SQL and scripts as they are touched: a SQL step's effect (rows it adds, idempotence), the schema
against Open Dental's reference schema (`Reference/` in ForkMigrations, compared from `information_schema`), and the new database file. A
GitHub Actions job (the repository is public, so Actions may run its checks) runs them on Linux against a MariaDB 10.11 service on every
push. Development may use a newer MariaDB (owner: "It's okay. Just keep as is"); the gate stays 10.11.

## 5. Packages

| Package | What | Size |
|---|---|---|
| SQL-1 | `tools/initsql.py` (load, write in the C# format) and its self-check; `tools/sql_steps.py`; the Actions job | small, no program change |
| SQL-2 | `ForkMigrationRunner` runs embedded `.sql` steps with the C# ones; tests; the migrations README | small, Windows build |
| SQL-3 | The API-PERMS grant step (2026112801) becomes the first SQL step; `new-database.sql` regenerated with `tools/initsql.py` | small, Windows build for the C# step's removal |

SQL-1 and the SQL file of SQL-3 are built and checked on any system; SQL-2 and the removal of the C# step wait for a Windows build.

## 6. What can break

- **The two writers disagree:** the self-check catches a format change in the Python writer; the Windows test catches a difference between
  the incremental file and a full C# rebuild.
- **A step run twice:** files are written to be idempotent; `ForkMigrationsApplied` keeps them from running twice in the first place.
- **MariaDB versions:** the file is written as the server prints values; development on 11.8 and the gate on 10.11 print the same values
  for this schema, which the Actions job on 10.11 confirms.
