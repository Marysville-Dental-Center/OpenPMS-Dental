# Port note: SQL-2 (the program runs SQL fork migration steps)

Why: the owner's decisions of 2026-11-28 on database work in plain SQL ([owner-questions.md](../decisions/owner-questions.md), "The
database code on any system"). Design: [specs/cross-platform-database.md](../specs/cross-platform-database.md), section 2, package SQL-2.
It follows [SQL-1](SQL-1.md), which applies the same files with the MariaDB client on any system.

## What it does

- **`SqlForkMigrationStep`** (`OpenPmsDentalBusiness/Misc/ForkMigrations/SqlForkMigrationStep.cs`): a fork migration step read from
  `db/migrations/<level>_<name>.sql`. The business library embeds every such file as `OpenPmsDentalBusiness.ForkMigrations.Sql.<file
  name>` (`OpenPmsDentalBusiness.csproj`). The level comes from the file name (yyyyMMddNN, validated like a C# step's); the name shown in
  the progress window from the file's first line when it is a `-- ` comment, else from the file name. A file larger than 4 MB or not
  UTF-8 is refused.
- **Splitting**, the same as `tools/sql_steps.py` `statements()`, character for character: a statement ends at a `;` outside quotes
  (`'`, `"`, `` ` ``; a backslash escapes inside `'` and `"` only; quotes span lines), which must be the last thing on its line. Whole lines
  starting with `-- `, `--` alone or `#`, outside a quote, are comments and are dropped. Refused: anything after a `;` on its line, a line
  ending in `;` inside an open quote, a `DELIMITER` line, text or an open quote after the last `;`. An empty statement (a lone `;`) is
  skipped. Both test suites hold the same cases (`SqlForkMigrationStepTests.Split_TheSameCasesAs_SqlStepsPy` and
  `tools/test_sql_tools.py`).
- **Session settings:** the program sets no session `sql_mode` or `time_zone` (start-up only makes the server's global `sql_mode` blank,
  `MiscData.SetSqlMode`, and the adoption tool does not go through it), and pooled connections are reset between commands. So each
  statement runs as `SET STATEMENT sql_mode='', time_zone='+00:00' FOR <statement>`, as `sql_steps.py` sends its statements, whatever the
  server's defaults.
- **`ForkMigrationRunner`**: `GetSteps` returns the C# step classes and the embedded SQL steps in one level order; a level used by a C# and
  a SQL step is refused, naming the class and the file. A SQL step is recorded exactly as a C# step (`ForkMigrationInProgress`, then
  `ForkMigrationsApplied` and `ForkSchemaLevel`). An applied SQL step never runs again, not even with `RunAll`, because SQL cannot tell
  whether an administrator changed its rows since; the grant steps in C# behave the same. After a SQL step the migration context forgets
  the tables it had read, since the statements may have changed any of them.
- **`ForkMigrationStep.Level` and `Name`** are virtual: a C# step still takes them from its attribute; `ValidateStep` reads them instead of
  the attribute.
- **The migrations README** ([README](../../OpenPmsDentalBusiness/Misc/ForkMigrations/README.md), "A step in SQL") says how to write one.

SQL-2 added no SQL step; [SQL-3](SQL-3.md) turned step 2026112801 (API-PERMS) into the first, and added the `-- log:` lines. No schema change, so `new-database.sql` is unchanged by this
package.

## Tests

`tests/ForkMigrationTests/SqlForkMigrationStepTests.cs`:

- splitting: statements, comments, quotes, escapes and doubled quotes, quotes across lines, the cases shared with `sql_steps.py`, and every
  refusal;
- the file name and name rules, a level used by a C# and a SQL step, and the embedded steps in `GetSteps`' level order;
- on a scratch database (`forkmig_<run>_sqlstep_*`, dropped): SQL, C# and SQL steps run in level order, each SQL statement with
  `time_zone` `+00:00` and an empty `sql_mode` while the C# step sees the session's own time zone; the three preference rows as for C#
  steps; a second run runs nothing; `RunAll` reruns the C# step and skips the applied SQL steps; a failing statement stops the run with the
  server's error, leaves the step in progress, and the next run refuses.

## Checked

Full build of `OpenDental.Local.slnf` (Debug | x64, 0 errors); `SqlForkMigrationStepTests` and `ForkMigrationStepTests` 14/14; the gate's
`-Mode Core -Platform x64 -RequireBuildOutput -Include ForkMigrationTests,AdoptionValidation.Tests`: 55 of 56 assemblies passed at once,
and the one failure, the legacy `UnitTests.Billing_StatementOrder_ClinicsYES`, passed alone and in a rerun of the whole UnitTests assembly
(1,728 passed, 0 failed); `python -I tools/check_doc_links.py`.
