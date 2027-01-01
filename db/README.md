# New database

`init/new-database.sql` creates the database a new office starts from. Load it into an empty database, and the practice's OpenPMS API server and through it the program can work with it: every table of the current schema (the Open Dental 26.2.0 schema and the fork's own, at the latest fork migration level), and the rows the program needs to start.

What is in it:

- preferences, definitions, user groups and their permissions, report rows, claim form layouts and the other default setup rows;
- the user `Admin`, an administrator. Nobody signs in with a password of the program: the server links `Admin` to the Windows account of the first administrator (step 5 below);
- two placeholder providers (`DOC` "Dentist" and `HYG` "Hygienist", with no license or ID numbers) and six operatories, to rename or replace;
- every program link, all of them off and without button pictures (the vendors' logos are not included; a link can be given a picture in its setup);
- the main window title and the software name (`MainWindowTitle` and `SoftwareName`) set to the product name, "Open PMS - Dental";
- the procedure codes, named by their code only (`Procedure D0120`). They carry no ADA CDT descriptors: an office that has a CDT license enters its own descriptions;
- the version markers of a database at the current fork level: every applied fork migration level, `OdSchemaCompat` 26.2.0, the sentinel `DataBaseVersion` and `ProgramVersion` 99.0.0.0, and an adoption record that says the database was created from this file (`ForkAdoptedFrom` starting with `new=1`), not copied from an Open Dental database.

What is not in it: third-party copyrighted content (no CDT descriptors, no medical code system titles such as ICD-9-CM, ICD-10-CM, CPT, SNOMED CT, LOINC or RxNorm, whose tables are empty, and no vendor logos; [INITSQL-COPYRIGHT](../docs/port-notes/INITSQL-COPYRIGHT.md)), patients, appointments, schedules, the seed's fictional practice, anything of the PC that generated the file (no computer rows, no security log, no machine or user names), and no time of the run that generated it.

## Create an office database

**With the package of the OpenPMS API server you don't do this:** it makes the database and loads the new practice itself, and refuses one that it didn't make. Follow `docs/how-to/set-up-a-new-database.md` in the source repository. The steps here are for a server that is set up without it, and for tests.

1. Install MariaDB 10.11 or 11.8 on the database server, with MyISAM as the default storage engine (`default-storage-engine=MyISAM` in `my.ini`).
2. Create an empty database with the character set the tables use. In the `mariadb` (or `mysql`) client or in HeidiSQL's query tab:

   ```sql
   CREATE DATABASE opendental CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci;
   ```

3. Load the file into it, with either tool:
   - client: `mariadb -u root -p opendental < db\init\new-database.sql` (the `mysql` client takes the same arguments);
   - HeidiSQL: select the new database, then run the file with **File > Run SQL file**.

   It takes under a minute. The file never drops anything: loaded into a database that already has tables, it stops with "Table 'account' already exists" at its first `CREATE TABLE`.
4. Connect the OpenPMS API server to the database, by its own guide. The program has no connection to the database: it works through that server, and setup asks for its address (`docs/how-to/set-up-the-openpms-api.md` in the source repository).
5. On the server, link `Admin` to the first administrator's Windows account; then start the program and sign in with it (`docs/how-to/set-up-a-new-database.md`). Then enter the practice's settings: practice name, address and phone (blank in the file), providers, operatories, fee schedules, and the procedure code descriptions. The images lie in the folder that the OpenPMS API server is told.

## Regenerate the file

The file is generated, never edited by hand. Regenerate it after every new fork migration step, and commit it with the step:

```powershell
powershell -ExecutionPolicy Bypass -File tools\New-InitSql.ps1
```

`-BuildLane <path of odbuild.ps1>` builds through the shared build lane of the PC; `-SkipBuild` uses the DevDbTool already built. The script builds `tools/DevDbTool` and runs `DevDbTool --export-init-sql`, which:

1. builds a scratch database on the local MariaDB (`initsql_<run id>`) the way `tools/New-DevDatabase.ps1` does: the seed `UnitTests/Resources/dump.txt`, the frozen convert scripts to 24.3.63, adoption and the fork migrations, the default auto codes, procedure buttons and quick-add procedures; no sample data and no A to Z folder;
2. checks it like `New-DevDatabase.ps1 -VerifyOnly`;
3. removes what belongs to the PC or the run (`tools/DevDbTool/InitSqlScrub.cs` lists every table and preference, with the reason) and third-party content (medical code system titles, vendor logos, CDT descriptors; it stops if any is left), writes the new-database adoption record, sets the title and software name to "Open PMS - Dental" (the seed holds Open Dental's; a new database is not an adopted copy, so adoption's row check does not apply) and requires a new `Admin` password at the first logon;
4. writes every table's `SHOW CREATE TABLE` and its rows in primary key order, in C#, with the seed's `SET NAMES` and `sql_mode` lines. The same source gives the same bytes on any PC with MariaDB 10.11 (another server version may print `CREATE TABLE` differently);
5. refuses to write the file if it still holds this PC's machine or user name, the scratch database name, a date of the run or an Open Dental host, then drops the scratch database.

### Without .NET, on any system

`tools/initsql.py` (Python 3 and the `mariadb` client) loads the committed file into a scratch database, applies the SQL migration
steps in `db/migrations/` it does not have yet (`tools/sql_steps.py`), and writes the file back in the same format, byte for byte:

```sh
python3 -I tools/initsql.py check   # the committed file writes back unchanged
python3 -I tools/initsql.py build   # apply new SQL steps and rewrite the file
```

The Database workflow runs `check` and `tools/test_sql_tools.py` on Linux against MariaDB 10.11 ([SQL-1](../docs/port-notes/SQL-1.md)).

Tests: `tests/InitSqlTests` loads the committed file into a scratch database and checks the schema (it must match 26.2.0 apart from the documented exceptions), the version guard (it must open the database with no fork migration pending), the procedure code texts, that no code system title, vendor logo or third-party notice is in it, and that no patient, computer or machine name is in it. `tests/ForkMigrationTests/InitSqlRegenerationTests.cs` runs the generator and fails when its output differs from the committed file, so a new fork migration step without a regenerated file fails a test. It builds a database, so it runs with the slow assemblies (`run-tests -Mode Full`, or `-Include ForkMigrationTests`).
