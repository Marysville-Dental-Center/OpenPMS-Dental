# Port note: SQL-3 (the first SQL fork migration step)

Why: the owner's decisions of 2026-11-28 on database work in plain SQL ([owner-questions.md](../decisions/owner-questions.md), "The
database code on any system"). Design: [specs/cross-platform-database.md](../specs/cross-platform-database.md), package SQL-3. It follows
[SQL-2](SQL-2.md), which lets the program run SQL steps.

## What it does

- **Step 2026112801 is SQL:** `db/migrations/2026112801_api_permission_grants.sql` replaces the C# class `ApiPermissionGrantStep`
  ([API-PERMS](API-PERMS.md)). Three `INSERT ... SELECT` statements, one per rule, in the rules' order: `CommContacts` to every user group
  with `CommlogCreate` or `CommlogEdit`, `WorkflowSetup` to every group with `EServicesSetup`, `AnalyticsDrillDown` to every group with
  `UserQuery`, each only where the group lacks it, in `UserGroupNum` order, FKey 0 and no date limit. The rows and their order are the ones
  `ApiPermissionGrants.Plan` plans, which stays in `ApiPermissionSteps.cs` for the adoption tools (`migration-preview`, adopt's row check);
  a test holds the two together. `ApiPermissionGrants.LEVEL` replaces the step class where the tools needed its level; `ApiPermissionGrants.Run`,
  which only the C# step used, is gone. The step's name in the progress window is unchanged.
- **Once per database, as before:** the C# step skipped itself on a `RunAll` rerun of a database that had its level; the runner now never
  runs an applied SQL step again (SQL-2).
- **The adoption log keeps its lines:** a SQL step may put a comment line `-- log: <text>` before a statement; the program logs the text, with
  `{rows}` replaced by the rows the statement changed, only when it changed at least one (`SqlForkMigrationStep.Apply`); a statement without
  one is logged as itself with its row count. The step's three statements log "Granted CommContacts to N user group(s) with CommlogCreate or
  CommlogEdit" and the same for the other two, exactly the C# step's lines, so the adoption runbook (steps 0.2 and 4) and
  `migration-preview` stay true, and a database where nothing is granted "found nothing to change". For `tools/sql_steps.py` the line is an
  ordinary comment. The splitter refuses two `-- log:` lines for one statement, an empty one, and one with no statement after it.
- **`new-database.sql`** already holds the step's rows (API-PERMS); regenerated with `tools/New-InitSql.ps1`, it is unchanged, so the SQL
  step gives the C# step's rows on the seed database too. `python -I tools/initsql.py build` has nothing pending.
- Docs: the migrations [README](../../OpenPmsDentalBusiness/Misc/ForkMigrations/README.md) (the level table, "A step in SQL"), the API
  permissions spec ([openpms-api-permissions.md](../specs/openpms-api-permissions.md), section 6) and section 2 of the design.

## Tests

- `tests/ForkMigrationTests/ApiPermissionGrantStepTests.cs`: the embedded step is the SQL file, with its level, name and three log lines;
  on synthetic user groups it inserts exactly `Plan`'s rows in `Plan`'s order and logs the three lines, a second run inserts and logs nothing,
  and the runner skips it (`RunAll` too) on a database whose `ForkMigrationsApplied` has its level; on the user groups of
  `db/init/new-database.sql` every group with a stand-in ends with its permission and the step adds no `CallRecordingListen` (since
  2026-12-05 step 2026120520 gives that to the Security Admin groups).
- `tests/ForkMigrationTests/SqlForkMigrationStepTests.cs`: `-- log:` lines belong to the next statement and are refused in the three cases;
  on a scratch database a log line is shown only when its statement changed rows, and a step whose statements change nothing changed nothing.
- `tests/RegistryTests/ApiPermissionTests.cs`: the level is the SQL file's, no C# step keeps it, and the README row names the file.

## Checked

Full build of `OpenDental.Local.slnf` (Debug | x64, 0 errors). `tools\New-InitSql.ps1`, whose C# chain now runs the SQL step, writes
`new-database.sql` unchanged (the same SHA-256). On MariaDB 10.11: `python -I tools/initsql.py check` byte for byte, `build` nothing pending,
`tools/test_sql_tools.py` 11/11 (its C# levels test now expects 2026112801 among the SQL steps, not the C# ones). The gate's
`-Mode Core -Platform x64 -RequireBuildOutput -Include ForkMigrationTests,AdoptionValidation.Tests` passed except three tests that sorted
steps by their C# namespace or expected `RunAll` to rerun every step (`DxcCreditScoreRemovedTests`, `HandOffIntegrationTests`,
`Fresh243MigrationTests.SecondRun_ChangesNothing`), and `M201Tests.Od253_SecondRunChangesNothing` the same way: each now leaves the SQL
steps out or expects them skipped, and BSHELLTests 73/73, ForkMigrationTests 65/67 (2 skipped) and M201Tests 24/26 (2 skipped) pass.
`python -I tools/check_doc_links.py`: no broken link.
