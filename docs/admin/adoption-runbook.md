# Adoption runbook: moving an office from Open Dental 25.3.48 to Open PMS - Dental

Status: 2026-10-25, third revision after review (M1-Z r3), plus steps 0.11 and 7.1 (combined review, 2026-11-01), which since 2026-11-07
list only the settings Open Dental has no name for (three; the others carry over under Open Dental's names, SWMAP); milestone M1 switch
gate (M1-Z in [specs/port-backlog.md](../specs/port-backlog.md)). Brought up to date with the code on 2026-11-25 (RUNBOOK-R4): the fork steps
up to 2026112451, the .NET 10 tools and setup, and the programs that share the database (steps 0.0.1, 0.4, 1.2 and 9). Since the program works through the OpenPMS API, steps 0.4.1, 0.12 and 6.2 are new and 6.3, 7, 8 and 9 changed;
these were not rehearsed yet.
Rehearsed on synthetic data with [tools/AdoptionValidation](../../tools/AdoptionValidation/README.md); results in
[m1-validation-report.md](../reports/m1-validation-report.md). The tool commands of steps 0.2, 1.1, 3.2 to 6.1 (everything before the program's first
start), 10.1 and 10.2 are the commands the dry run ran, in its order, through a forwarded port as on the admin PC (step 0.0). The commands
on the database server itself (bash: steps 0.0, 3.1, 11.2 and Rollback 2 and 3) and on the workstations were not rehearsed; they first run in
step 0.6 (with the owner's agreement) or in the optional check of step 0.7, otherwise on the day.
Background: [release-process.md](../develop/release-process.md) (version guard and adoption tool), [decoupling-plan.md](../specs/decoupling-plan.md) (ground rules),
risks R1 and R2 in the backlog.

> **Not for use yet.** Open PMS uses Open Dental's database, so a practice's own fits. The tool that moves an existing database to the new server isn't finished yet: please wait for it, and don't try it with your practice's data. This page is the procedure as it stands today, for reading.

This is the procedure for the day an office switches. It is written for the office administrator, with a second person checking each
step. Every step says what to run, where, what to expect, and what to do when the result is different. Names in angle brackets, such as
`<db-server>` (the office database server's host name) and `<admin>`, stand for the office's own values: fill them in before the day
("Names used below").

## What adoption does, and what it cannot undo

Adoption converts a copy of the Open Dental 25.3.48 database into a database of this program, with the schema of Open Dental 26.2.0 (the
version this program follows; Open Dental 24.3.63 and 26.2 databases are adopted the same way, and this runbook is written for 25.3.48). It is done once, by an administrator, on a
**copy**; normal startup never adopts. `Adoption.Run` (run here by `AdoptionValidation adopt`; the program itself has no
connection to the database any more, so it can't adopt one):

1. records the start in the `ForkAdoptedFrom` preference
2. keeps the patient portal column `patient._portal_active_email` and its unique index `portal_active_email_uniq` exactly as they are (owner
   decision of 2026-11-25, which replaces the earlier decision to drop them). The fork step 2026120501 that runs after adoption then makes
   the column the e-mail address of every chart but Non-patient, Archived and Deleted ones, so no two other charts share one (owner, 2026-12-05;
   [unique-patient-email.md](../specs/unique-patient-email.md)). That step waits while patients share an address, so `adopt` refuses to begin
   while any do: correct them in Open Dental before the day (step 0.2.1). Saving a patient with
   an address another patient has then stops with the program's message naming that patient. Any other key on that column is dropped, and
   the schema check allows the column and key only with the expected definitions (the earlier, active patients only, definition only
   before the step)
3. deletes Open Dental's update files (`documentmisc` rows of types `UpdateFiles` and `UpdateFilesSegment`) without reading them
4. blanks the preferences that point at Open Dental's servers, and turns off Open Dental's supplemental backups (`SupplementalBackupEnabled`), with which
   its eConnector service uploads a copy of the database to Open Dental
5. sets `DataBaseVersion` and `ProgramVersion` to `99.0.0.0`, so Open Dental programs can no longer use the database
6. writes the fork's version markers and runs the fork migration steps. For a 25.3.48 database the 24.4 to 25.3 schema and seed steps find
   nothing to change. One step may rename report rows: Open Dental 24.4 and 25.2 added three reports (Production by Procedure, Procedures
   (individual), Insurance Pending Supplementals) whose `displayreport` rows Open Dental's own update wrote under internal names that are not
   published. A row of one of them under a name this program does not know, with a matching description, gets this program's name (its
   `InternalName` only), so this program opens that report and the report permissions carry over. Then the Open Dental 25.4, 26.1 and 26.2 steps
   bring the schema to 26.2.0: eight new tables (empty) and 35 new columns (each holding its default in every existing row; `insbluebook.DateTStamp`
   holds the time of the update), claim payment
   notes as long text (a note that is NULL becomes empty; the payment's last-changed time is kept) and the insurance verification
   `DateLastAssigned` as a date and time (midnight of the same date). They add the 25.4 and 26.1 preferences with their defaults, and split
   the blockout permission as Open Dental 25.4 did: grants of PhoneExtension under its 25.3 number (272) move to 274, because 25.4 gave 272 to
   BlockoutAdd, and every user group that may edit blockouts (Blockouts) also gets BlockoutAdd and BlockoutDelete with the same date limits,
   so nobody loses an ability. Then the DXC Patient Credit Score step disables that program link, which Open Dental 25.2 removed because
   DentalXChange discontinued the service (its `program` row's `Enabled` only; the row and its text stay), and deletes its toolbar buttons, if
   the database still has it enabled or on a toolbar (what Open Dental's own 25.2 update did to the row is not published; most likely
   nothing is left to change). The Trojan Express Collect step (2026110781) does the same for that link, which Open Dental 26.2 deprecated
   because the service is no longer offered. Open Dental's 2019 update (19.2.29) gave every database that link's row with one Account module
   button ("TrojanCollect"), whether or not the office used it, so on nearly every office database this step deletes that one button (the
   row, disabled unless the office used the link, stays with its settings). The button showed nowhere while the link was off. Then the UDS+ report step adds the Standard Reports row of the Open Dental 25.4 UDS+ report ("FQHC UDS+
   Dental Services", Public Health) right after the FQHC Dental Sealant Measure, moves the later Public Health rows down one place, and lets the
   user groups that may run the sealant measure run it too (hidden when the sealant measure is hidden). Then the Insurance History step moves
   the ten Insurance History code preferences of Open Dental 25.3 (Preferences, Treatment Plan) into code groups, as Open Dental 26.1 shows
   Insurance History from code groups: each category whose preference has codes gets a new code group used only for Insurance History
   ("Bitewing History", "Exam History", ...; Show In History, the preference's codes, its first code as History Proc Code, four quadrant
   rows for perio scaling; in no frequency or age limit), after every other group. The existing code groups, the frequency and age limit
   groups among them, are not changed (owner decision of 2026-11-07); the preferences themselves are kept. Then the routine
   maintenance steps create this program's own maintenance tables (empty) and give every user group that has Security Admin the two new
   routine maintenance permissions (Maintenance Setup and Maintenance Record Completion), and the SSH host keys step creates the empty table
   in which the program remembers each SSH server's host key. The Imaging adjust tools steps create two more empty tables of this program (each
   image's saved display filters and the office's own adjust presets) and give every user group that has Setup the new Image Adjust Presets
   permission. The Image camera session steps create two more empty tables of this program (the guide of each photo mount template slot and the
   guide of each slot of a patient's mount). The OpenPMS API permission step gives the new Communication Contacts, Notes and Inbox permission
   to every user group that has Commlog Create or Commlog Edit, Workflow Setup to every user group that has eServices Setup, and Analytics
   Drill Down to every user group that has User Query; its step 2026120520 gives Listen to Call Recordings to every user group that has
   Security Admin, step 2026120701 gives Patient Services Setup to every user group that has Setup, and step 2026122701 gives Email Delete,
   which deleting a sent or received e-mail now asks for, to every user group. Step 2026121401 adds the
   clearinghouse **OpenPMS API** (an Open Dental database has none) and makes it the default for dental claims and eligibility (owner,
   2026-12-14); the medical default and the office's other clearinghouses stay. Audit trail entries, their old hashes, and the notes and
   receipts of payments and saved cards stay as they were written (steps 2026122220, 2026122310 and 2026122420 have no statement). Step 2026122510 deletes three
   settings of a clinic that were stored without the new clinic's number, and names each in the audit trail (owner, 2026-12-25). Step 2026123001 leaves the claims' data to the OpenPMS API; it does not run while a computer has Open PMS open. The settings step (2026110731) moves only rows that release 0.0 wrote under
   names of its own, which an Open Dental database never has, so it changes nothing here. Step 0.2 lists all these changes in advance
   (`migration-preview`); step 4 checks that adoption made exactly them.
7. records the finish and adds a security log entry

All tables are MyISAM: there are no transactions. If anything goes wrong, the way back is the original. That is why the procedure never
writes to the original database: it adopts a copy, and keeps an exact folder copy of the original as the rollback point.

**After the switch, Open Dental programs cannot open the adopted database** (they see a database "newer" than themselves, find no update
files and exit; see the validation report, check V10). **But the original `opendental` stays an ordinary Open Dental database**: an Open Dental
client still pointed at it opens it normally, and whatever is entered there is missing from the adopted database. So every Open Dental client
is removed before the switch (step 2.1), every workstation switches together (step 8), and steps 10 and 11 check that nothing has used the
original since the backup. The same holds the other way after a rollback, which removes this program from every workstation and drops the
adopted database (Rollback, steps 1 and 2). Going back to Open Dental means going back to the original, and anything entered in this program
after the switch must then be re-entered by hand. Decide the rollback deadline before the day (step 0.9).

**The settings Open Dental added in 24.4 to 25.3 carry over** under Open Dental's own names, which the setting names of an Open Dental 25.3.48 database
gave (owner question Adoption 1, answered 2026-11-07; [port-notes/SWMAP.md](../port-notes/SWMAP.md)): this program reads the database's rows as
they are, and adoption does not change them. `migration-preview` lists them with the value this program will show (step 0.2); step 7.1
compares them. Three settings of this program have no Open Dental setting in a 25.3.48 database; they start at their defaults.

**Adoption does not carry over three things**, and `adopt` does not list them: how people sign in (everybody signs in with a Windows account, steps 0.12 and 6.2), the stored passwords (step 7), and those three settings of this
program (step 0.11), which Open Dental 25.3.48 has no preference for. The second person looks for them in Open Dental before the day (step
0.11), most likely finds none, and anything found is set again in step 7.1.

### Why steps 3 to 6.1 run without the program

Starting this program and logging in writes to the database: this computer's row and its heartbeat, the Database Maintenance list, signals,
login records, security log entries. Step 6.1 compares the adopted copy with its report from before adoption and accepts only the kinds of
change adoption makes; nine tables, `preference`, `documentmisc`, `securitylog`, `clinicpref`, `displayreport`,
`grouppermission`, `codegroup`, `toolbutitem` and `clearinghouse`, and the column `program.Enabled`, it can only accept as a whole, and step 4 has checked
those row by row. So the copy, the adoption
and that comparison are done with the
command-line tools, exactly as rehearsed, and **nobody starts this program on `opendental_pms` until step 6.1 has passed**. From step 6.2 on,
the program's own writes are normal use. The same holds for the OpenPMS API server: it writes too, so **it is not connected to `opendental_pms` before step 6.1 has passed**.

## Where each command runs

The office database server is `<db-server>`. This runbook is written for MariaDB 10.11 on Linux, installed from a Debian or Ubuntu
package, as on the server the project's schema dump was taken from. Step 0.0 confirms this before anything else; the commands below are
written for it. The tools (`AdoptionValidation.exe`, `SyntheticData.exe`) are Windows programs, so they run on a Windows PC and
reach the server through an SSH forward. They refuse every server but the PC itself (127.0.0.1), whatever the command line says; the
forward is the one, visible, way from there to `<db-server>`.

| Mark | Where | How |
|---|---|---|
| **[server]** | `<db-server>` | `bash` in an SSH session, `ssh <admin>@<db-server>`, as an administrator who can use `sudo`. MariaDB commands there run as `sudo mariadb ...`: the Debian and Ubuntu MariaDB packages let the system administrator in through the local socket without a MariaDB password. |
| **[admin PC]** | One Windows 10 or 11 PC of the office, the same one throughout | PowerShell. Every window starts with the lines of step 0.0.4; the tools then reach `<db-server>` through the forward of step 0.0.3, as the MariaDB account of step 0.0.2. |
| **[workstation]** | Each computer of the step 0.5 list | Its own settings and programs. |

**No copy of the office database is made off `<db-server>` in this procedure.** The copy that is adopted is made by the server itself (step
3.2), and the rollback point is a folder copy on the server (step 3.1). The tools on the admin PC read through the forward (encrypted by
SSH) only what they work on, and keep none of it: `adopt` reads the preferences it changes and the rows of the tables its row check
compares; `credentials` reads the rows that hold stored passwords to tell their format, and prints only where they are.
What they write to the admin PC's disk is reports and logs: row counts, checksums, business totals, and names of tables, columns,
preferences, program links and computers. Keeping a second copy of the rollback point off the server, on the office's backup disk, is the
owner's decision (validation report, "For the owner", item 5).

## Names used below

| Name | Meaning |
|---|---|
| `<db-server>`, `<admin>` | The database server's host name, and an administrator account on it that can use `sudo` and log in by SSH. |
| `<db-server-ip>` | The database server's network address, where the workstations' `FreeDentalConfig.xml` gives the server by address. |
| `opendental` | The Open Dental database to adopt (25.3.48 in this runbook). Use the real name from `FreeDentalConfig.xml` on any workstation. |
| `opendental_pms` | The adopted copy. Any name works; it must not exist yet. |
| `od_prep_pms` | The adopted copy of the preparation dry run (step 0.6, only with the owner's agreement). A name that must not exist yet. |
| `<api-server>` | The computer of the practice that runs the OpenPMS API, with the port, as the workstations type it (step 0.12). It can be `<db-server>` itself. |
| `<first-admin>` | The Open Dental user, with the Security Admin permission, who signs in first, and `<first-admin-account>`, that person's Windows account (step 0.12). |
| `adoption_admin` | The MariaDB account the tools use (step 0.0.2). |
| `<datadir>` | MariaDB's data folder on `<db-server>` (`@@datadir`, step 0.0.1; normally `/var/lib/mysql/`). The database `opendental` is the folder `<datadir>opendental`. The bash commands below write it as `/var/lib/mysql/`: if step 0.0.1 shows another folder, use that one instead, and the database's real name instead of `opendental`. |
| `<backup>` | `/var/backups/opendental-adoption` on `<db-server>`: the folder copies and dumps of this procedure. Never inside `<datadir>`. |
| `C:\Adoption` | A folder on the admin PC for the reports and logs. |
| `<tools>` | A folder on the admin PC holding a copy of the built `tools\AdoptionValidation\bin\Release` (or `bin\Debug`) folder: `AdoptionValidation.exe`, `SyntheticData.exe`, their DLLs, `allowed-differences.adoption.json`, `sql\business-totals.sql` and `Invoke-RunbookDryRun.ps1`. Build them as `Release|x64` with the .NET SDK that `global.json` pins (README.md, "Building") and copy the whole folder:
they are self-contained 64-bit .NET 10 programs that carry their own runtime, so the PC needs no .NET and no MariaDB program. |
| `<date>` | The switch date, `yyyy-MM-dd`, for every `--as-of`. All reports of one switch use the same date, so their totals can be compared. |

## Timing

Measured by the dry run of these steps with these commands (`Invoke-RunbookDryRun.ps1`) on a development PC (MariaDB 10.11, SSD), synthetic
data, through a forwarded port as on the admin PC (validation report, "Runbook dry run"). That server was shared with other test runs at the
time, so these are upper bounds: the same medium copy took 28 s in one rehearsal run, 24 s in another and 17 s in the dry run. Step 3.1 runs on the server and was
not measured: it copies the database folder once and reads it twice (`cp` and `diff`), so allow two to three times what copying a file of the
database's size takes on `<db-server>`, plus a minute to stop and start MariaDB.

| Step | Medium: 101,886 rows, 1,355 patients, 36 MB of tables | Large: 777,827 rows, 9,158 patients, 286 MB of tables |
|---|---:|---:|
| 0.2 and 1.1 FLOAT check, fork migration preview, no connection to the original | 1.4 s | 2.5 s |
| 3.2 Copy on the server (`AdoptionValidation copy`) | 17.1 s | 70.7 s |
| 3.3 Two reports and their comparison | 5.6 s | 29.9 s |
| 4 Adoption, fork migration again, verifier, row check (`AdoptionValidation adopt`) | 6.6 s | 12.0 s |
| 6.1 Post-adoption report, comparison, startup check | 3.6 s | 16.6 s |
| 10.1 and 10.2 Go-live checks of the original | 3.8 s | 16.1 s |
| **Total** | **38.1 s** | **147.8 s** |

The copy and the reports grow with the data; adoption is dominated by one `ALTER TABLE patient`.
The office database also holds documents, logs and history the synthetic data does not, and the server is not this PC, and the forward adds
the network between the admin PC and `<db-server>` (the reports and the rows the row check reads cross it; the copy does not). Plan the outage window from the office's own dry run (step
0.6) when the owner allows it, or else from these figures (step 0.7): the steps above + step 3.1 + password and setting re-entry (step 7) +
workstations + smoke test, plus a margin of 50% (dry run) or 200% (no dry run).

## 0. Preparation (the week before)

0.0. **Platform, access and the tools' account.** Do this first; every later step depends on it.

0.0.1. **[server] Record the platform** (read-only). `ssh <admin>@<db-server>`, then:

```bash
lsb_release -ds; uname -m; systemctl is-active mariadb
sudo mariadb -e "SELECT @@version, @@version_compile_os, @@datadir, @@port, @@bind_address, @@skip_name_resolve"
sudo mariadb -e "SELECT ENGINE, COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA='opendental' GROUP BY ENGINE"
sudo mariadb -e "SELECT ROUTINE_TYPE, ROUTINE_NAME FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA='opendental'; SELECT TRIGGER_NAME FROM information_schema.TRIGGERS WHERE EVENT_OBJECT_SCHEMA='opendental'; SELECT EVENT_NAME FROM information_schema.EVENTS WHERE EVENT_SCHEMA='opendental'; SELECT TABLE_NAME FROM information_schema.VIEWS WHERE TABLE_SCHEMA='opendental'"
sudo mariadb -e "SHOW DATABASES"
sudo mariadb -e "SELECT @@GLOBAL.sql_mode, @@GLOBAL.time_zone, @@system_time_zone"
grep -rhs '^ *sql[_-]mode' /etc/mysql/ || echo 'no sql_mode in the option files'
```

Expect: a Debian or Ubuntu release, `x86_64`, `active`; a version `10.11.x-MariaDB-` with the package's suffix (for example
`10.11.x-MariaDB-0+deb12u1`), a compile OS containing `linux`, the data folder
(normally `/var/lib/mysql/`) and port `3306`; one line `MyISAM 422`; no routine, trigger, event or view. Write every value on the
checklist; `<datadir>` below is the data folder shown here. `SHOW DATABASES` lists, besides `opendental`, the system databases
(`information_schema`, `mysql`, `performance_schema`, `sys`): note any other one, because step 3.1 stops the MariaDB server for a few minutes
and so stops it too.

- **Not Linux** (for example `Win64`): the database runs on a Windows server. Stop: this runbook is written for a Linux server,
  and the developers must revise it before the day.
- **`@@bind_address`** must let a program on `<db-server>` itself reach MariaDB at `127.0.0.1`, where the forward of step 0.0.3 arrives: `0.0.0.0`,
  `::`, `*`, blank or `NULL` (every address), or a list that includes `127.0.0.1`. If it names only another address (for example only the
  server's network address), stop and ask the developers before the day. Do not change the server's settings yourself: the workstations
  depend on them.
- **A port other than `3306`**: write it down and use it in place of the second `3306` in the forward of step 0.0.3.
- **No SSH login** to `<db-server>` (no SSH server, or no account that can use `sudo`): stop and ask the developers. Do not open MariaDB on
  `<db-server>` to the network for the tools instead; they refuse any address but the PC's own anyway.
- **A table that is not MyISAM**, or a routine, trigger, event or view: stop and tell the developers. The folder copy of step 3.1 is a
  complete backup only of MyISAM tables, and the copy of step 3.2 refuses what it would not carry.
- **`sql_mode`**: write down the global value and whether an option file sets it. Open Dental and this program set the global `sql_mode`
  to blank at every start, but MariaDB forgets that when it restarts (step 3.1 restarts it) and goes back to the option files, whose default
  on MariaDB 10.11 includes `STRICT_TRANS_TABLES`. Under a strict mode, a program of step 0.4 that inserts rows naming its columns fails on
  the tables to which Open Dental 25.4 to 26.2 add a NOT NULL column without a default (step 0.4 lists them). If no option file sets
  `sql_mode`, give this to the developers before the day: the usual answer is `sql_mode=""` in the server's option file
  ([db-connection-security.md](db-connection-security.md), section 4), set by the office's server administrator, not during the switch.
- **Time zone**: write it down. Open Dental stores office wall-clock times; the switch does not change the server, so other programs that
  read those times as local time keep working.

0.0.2. **[server] The tools' MariaDB account.** With the Debian and Ubuntu packages, MariaDB's `root` logs in only through the server's local socket, which a program on
another computer cannot use, so the tools get an account of their own with a password. Choose a password of at least 20 letters and digits
(no other characters: the tools pass it in a connection string) and keep it in the office password manager. Then `sudo mariadb` and, at the
MariaDB prompt:

```sql
CREATE USER 'adoption_admin'@'localhost' IDENTIFIED BY '<password>';
CREATE USER 'adoption_admin'@'127.0.0.1' IDENTIFIED BY '<password>';
GRANT ALL PRIVILEGES ON *.* TO 'adoption_admin'@'localhost';
GRANT ALL PRIVILEGES ON *.* TO 'adoption_admin'@'127.0.0.1';
exit
```

then `sudo rm -f /root/.mariadb_history /root/.mysql_history` (the client's history file would keep the password). The account can only log
in from `<db-server>` itself (the forward of step 0.0.3 arrives there as `localhost` or `127.0.0.1`, depending on `@@skip_name_resolve`, hence both
lines). It needs every privilege: it creates `opendental_pms`, and its checks that nobody is connected need `PROCESS` to see other accounts'
connections (the tools refuse an account without it). It is dropped in step 11.2, or at the end of a rollback.

0.0.3. **[admin PC] The forward.** Windows 10 and 11 include the OpenSSH client. In a PowerShell window of its own, which stays open for as
long as the tools are used:

```powershell
ssh -N -L 127.0.0.1:13306:127.0.0.1:3306 <admin>@<db-server>
```

(The second `3306` is the port of step 0.0.1.) The first time, `ssh` shows the server's key fingerprint: compare it with `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub` run [server],
and answer `yes` only if they match. Type the password of `<admin>`; nothing more is printed while the forward runs. From then on, port 13306 of
the admin PC is MariaDB on `<db-server>`. (13306, not 3306, so that it can never be mistaken for a MariaDB the admin PC might run itself.) If the
window is closed or the connection drops, start it again; the tools then fail to connect, and change nothing.

0.0.4. **[admin PC] Every PowerShell window that runs the tools starts with:**

```powershell
$env:SYNTH_DB_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR((Read-Host 'adoption_admin password' -AsSecureString)))
$av = '<tools>\AdoptionValidation.exe'; $sd = '<tools>\SyntheticData.exe'
$db = @('--port','13306','--user','adoption_admin')
New-Item -ItemType Directory -Force C:\Adoption | Out-Null
```

The password is asked for and kept only in this window (not in its history). Every tool command below ends with `@db`, which points it at
the forward and the account. **Check**: `& $av connections --database opendental @db` lists the connections of the workstations that have
Open Dental open, each "from" its computer name, and ends "N connection(s) use opendental" (exit code 6) during office hours, or "No connection
uses opendental." (exit code 0) when everyone is out. Either shows that the tools reach `<db-server>` and see every connection. "Refused: ... lacks
the PROCESS privilege" means the grants of step 0.0.2 are missing; a connection error means the forward is not running or the password is
wrong.

0.1. **Owner sign-off.** The owner has signed [m1-validation-report.md](../reports/m1-validation-report.md). The release build of this program is ready,
and the same build is installed on one test workstation (pointed at a synthetic or empty database, never at `opendental`).

0.2. **Versions and FLOAT values.** [server] `sudo mariadb opendental -e "SELECT PrefName,ValueString FROM preference WHERE PrefName IN ('DataBaseVersion','ProgramVersion','CorruptedDatabase','UpdateInProgressOnComputerName')"`.
Expect `25.3.48.0` twice, or `25.3.47.0` (`DataBaseVersion`) with `25.3.54.0` (`ProgramVersion`), then `0` and blank: a database updated
by Open Dental 25.3.54 has that pair, because Open Dental changes `DataBaseVersion` only when a convert step runs (25.3.47 had the last one). The schema is the 25.3.48 one, and adoption accepts this
pair only when the schema equals the 25.3.48 reference exactly, the patient portal column `patient._portal_active_email` aside; `migration-preview` below
says so in its first line ("Versions: adoptable. ... Its schema equals the Open Dental 25.3.48 reference").
Any other version or pair, or a "NOT adoptable" line naming schema differences: stop; do not update Open Dental before adoption.
`migration-preview` also prints "patient._portal_active_email and its unique key portal_active_email_uniq: adoption keeps them as they are
... They have the expected definitions", or, where the practice has no patient portal, "not present; fork step 2026120501 adds it"; if it says they differ: stop and ask.

Then, outside office hours (it reads every table that has FLOAT or DOUBLE columns, and MyISAM makes writers wait while a table is read),
[admin PC] `& $av float-check --database opendental @db > C:\Adoption\float-check.txt`. Exit code 0 ("no value that a logical backup
(mariadb-dump) would round") or 6 (a list of columns and counts) are both normal. MariaDB writes a FLOAT as text with 6 significant digits,
and Open Dental computes some FLOAT values with more (an image's font size, for example), so a logical backup (`mariadb-dump`) and restore
rounds those: every program shows them with the same 6 digits before and after, but the stored values differ. This procedure does not use a
logical backup to copy the database (steps 3.1 and 3.2 copy the stored values exactly), so nothing is to be done on the day; keep the file
for the owner, because it says what the office's own nightly backups would round if they are `mariadb-dump` files (validation report, F12).

Then, at any time (it reads only the `displayreport`, `grouppermission`, `program`, `toolbutitem`, `codegroup`, `clearinghouse` and `procedurecode` tables, the
preferences, and which claim payment notes are NULL),
the **fork migration preview**: [admin PC]
`& $av migration-preview --database opendental @db | Tee-Object C:\Adoption\migration-preview.txt` (exit code 0). It lists what adoption's
fork migration (step 4) will change in the rows of `opendental`: the report rows of item 6 of "What adoption does". It prints one line for
each of the three reports:

- `... is renamed; the adoption log says "Renamed displayreport <old name> to <new name> (same description)".`: a rename;
- `... already has this name; nothing is renamed.`: nothing to do for that report;
- `... rows under names this program does not know have a matching description ...; nothing is renamed.` (two candidates, so neither is
  taken) or `... no row has this name or a matching description under an unknown name; nothing is renamed.`: nothing changes in the
  database, but this program will not find that report's row (Report Setup will not list it). Give the line to the developers before the
  day; it does not stop the switch.

The line `Adoption's fork migration will rename N displayreport row(s), changing only their InternalName: ...` (or `... will rename no
displayreport row.`) sums them up. **Write each rename (old name, new name, DisplayReportNum) on the checklist**, or "none": step 4 must show
exactly these. No rename at all is just as normal.

The last lines are the Open Dental 25.4, 26.1 and 26.2 steps of item 6 and the feature steps after them:

- `Steps 2026102401 to 2026102403 and 2026110701 (Open Dental 25.4, 26.1 and 26.2 schema) bring the schema to Open Dental 26.2.0: 8 new
  table(s), empty (...); 35 new column(s) in 24 table(s) ...; ... claimpayment.Note (text NOT NULL: N NULL note(s) become empty) ...`;
- `Step 2026102501 (Open Dental 25.4 and 26.1 seed rows) inserts N preference(s) with their defaults: ...` (10 on an Open Dental database:
  the names are this program's own);
- `Step 2026102501 splits the blockout permission (...): it moves N Open Dental 25.3 PhoneExtension grant(s) from 272 to 274, then grants
  BlockoutAdd (272) to N user group(s) and grants BlockoutDelete (273) to N user group(s), with the FKey and date limits of their Blockouts
  grant.` (or `... BlockoutDelete is already configured, so it is not granted`);
- `Step 2026110101 (DXC Patient Credit Score program link) changes nothing: the discontinued DXC Patient Credit Score program link (ProgramNum
  N) is already disabled and has no toolbar button.` (what Open Dental's own 25.2 update most likely left; `... no program row is the DXC
  Patient Credit Score link ...` is just as normal), or `Step 2026110101 (DXC Patient Credit Score program link): the discontinued DXC Patient
  Credit Score program link (ProgramNum N) stays, with its text; the step disables 1 program row(s) of it (ProgramNum N), Enabled only and
  deletes its N toolbar button(s) (ToolButItemNum N on <toolbar>, ...) ...`. It quotes the lines the adoption log will show ("Deleted N toolbar
  button(s) of the discontinued DXC Patient Credit Score program link (...)", "Disabled the discontinued DXC Patient Credit Score program link
  (ProgramNum N)"). Its buttons pointed at a service that no longer exists, so the office loses nothing;
- `Step 2026110781 (Trojan Express Collect program link): the discontinued Trojan Express Collect program link (ProgramNum N) stays, with
  its text and properties; the step deletes its 1 toolbar button(s) (ToolButItemNum N on AccountModule) ...`, quoting the adoption log line
  "Deleted 1 toolbar button(s) of the discontinued Trojan Express Collect program link (ToolButItemNum N)". This is the normal line: Open
  Dental's 19.2.29 update gave every database the row, disabled unless the office used the link, with that one Account module button
  ("TrojanCollect"). If the office used Trojan Express Collect, the line also says `the step disables 1 program row(s) of it (ProgramNum N),
  Enabled only` and quotes "Disabled the discontinued Trojan Express Collect program link (ProgramNum N)". `... changes nothing: ...` (in the
  DXC step's words) appears only where the row is disabled and someone removed its button, or there is no row. Open Dental 26.2 deprecated
  the link because the service is no longer offered (package P262-LINKS);
- `Step 2026110103 (UDS+ report row) adds the displayreport row ODUdsPlus ("FQHC UDS+ Dental Services", Public Health, ItemOrder N) right
  after the FQHC Dental Sealant Measure (DisplayReportNum N), moving N later Public Health row(s) down one place, ItemOrder only (...); it
  gives the N user group(s) that may run the sealant measure (user group ...) the Reports permission for it ...` (on an Open Dental 25.3.48
  database; `... at the end of Public Health` when there is no sealant measure row, and `... copies no report permission` when no group has a
  grant for it alone). It quotes the lines the adoption log will show ("Added displayreport ODUdsPlus", "Copied N report permission(s) ...").
- `Step 2026110104 (Insurance History rows from code groups) adds N code group(s) used only for Insurance History and changes no existing
  code group (...): Added code group 'Bitewing History' (ItemOrder N), used only for Insurance History (not in frequency or age limits),
  History Proc Code ..., codes ...; ...` with one part per added group ("with four quadrant rows" for perio scaling), then "Insurance
  History: the existing code groups, ... were not changed; ...". These parts are the lines the adoption log will show. On a database whose
  ten Insurance History preferences are all empty it says `changes nothing: none of the ten InsHist*Codes preferences has a value`.
- `Step 2026110206 (routine maintenance permissions) adds N forkgrouppermission row(s) (FKey 0, no date limit; written into grouppermission, step 2026121241 moves them) for the N user group(s) with
  Security Admin: MaintenanceSetup to N (user group ...); MaintenanceRecord to N (user group ...).` It quotes the lines the adoption log will
  show ("Granted MaintenanceSetup to N Security Admin user group(s)", the same for MaintenanceRecord). Every Open Dental database has a
  Security Admin group, so this is normal: the people who run the program's security get the new routine maintenance permissions and can
  give them to others. `... changes nothing: each of the N user group(s) with Security Admin has both permissions already.` is just as
  normal.
- `Step 2026112801 (OpenPMS API permissions) adds N forkgrouppermission row(s) (FKey 0, no date limit; written into grouppermission, step 2026121241 moves them): CommContacts to N of the N user group(s)
  with CommlogCreate or CommlogEdit (user group ...); WorkflowSetup to N of the N user group(s) with EServicesSetup (user group ...);
  AnalyticsDrillDown to N of the N user group(s) with UserQuery (user group ...).` It quotes the lines the
  adoption log will show ("Granted CommContacts to N user group(s) with CommlogCreate or CommlogEdit", and the same for the other two). The
  groups that could use the OpenPMS API's contacts, scheduled work and analytics drill-down through those Open Dental permissions keep them
  under the new ones. `... changes nothing: ...` is just as normal.
- `Step 2026120520 (Listen to Call Recordings) adds N forkgrouppermission row(s) (FKey 0, no date limit; written into grouppermission, step 2026121241 moves them): CallRecordingListen to N of the N user
  group(s) with SecurityAdmin (user group ...).` The adoption log says "Granted CallRecordingListen to N user group(s) with SecurityAdmin":
  the office's administrators may play call recordings; an administrator gives them to other groups in Security. `... changes nothing: ...`
  is just as normal.
- `Step 2026121401 (the OpenPMS API clearinghouse): adds the clearinghouse "OpenPMS API" (CommBridge 111, the practice's own row) and makes
  it the default for dental claims and eligibility (now dental N, eligibility N); ...` The adoption log says "Added the OpenPMS API
  clearinghouse" and "Made the OpenPMS API clearinghouse the default for dental claims and eligibility (2 preferences)": claims and
  eligibility go through the practice's OpenPMS API once it is set up ([how-to](../how-to/send-claims-through-the-openpms-api.md)).
- `Step 2026122510 (settings of clinics stored without a clinic) deletes N clinicpref row(s) with ClinicNum 0 (...), which were meant for a new clinic, and writes N audit trail entry(ies) with their names and values. ...`
  (or `... changes nothing: ...`). Where it deletes some, look at the practice's own settings: claims and new patients without a clinic follow them from then on.
- `Step 2026120701 (Patient Services Setup) adds N forkgrouppermission row(s) (FKey 0, no date limit; written into grouppermission, step 2026121241 moves them): PatientServicesSetup to N of the N user
  group(s) with Setup (user group ...).` The adoption log says "Granted PatientServicesSetup to N user group(s) with Setup": whoever sets up
  the practice may also set up online booking, patient forms and the patient app. `... changes nothing: ...` is just as normal.
- `Step 2026122701 (Email Delete) adds N forkgrouppermission row(s) (FKey 0, no date limit): EmailMessageDelete to N of the N user group(s) (user
  group ...).` The adoption log says "Granted EmailMessageDelete to N user group(s), all that did not have it": everybody could delete e-mails before,
  so everybody still can. Take Email Delete from the groups that should not, in Setup, Users and Security, Security.
- `Steps 2026110211 to 2026110213 (inventory tracking) create the tables of this program supplyledger, supplylot, supplyproccode,
  supplysetting, supplyprocpending, supplycount, supplycountline and change no Open Dental table; the stock ledger gets N opening balance
  row(s), one per supply with stock (SupplyNum ...), LevelOnHand rounded to 2 decimals at the supply's price; supply itself is not changed.
  Tracking stays off ...` (or `... no supply has stock (supply.LevelOnHand), so the stock ledger starts empty. ...`). The stock ledger is the
  one table of this program that adoption writes rows into; step 4 holds it to exactly these rows, and the others, the stock counts too, to
  empty.
- `Settings read under Open Dental's names (adoption keeps these rows as they are; ...): Sales Tax procedure code (B-ACCT): <code or blank>
  [SalesTaxProcCode=...]; Prompt for Medical EOB on primary claims (B-CLAIM): ticked [ClaimCheckForMedicalEOB='1']; ...` with one part per
  setting of "Settings that carry over by Open Dental's name" (step 0.11): what this program will show (ticked, not ticked, a code or a
  number of milliseconds) and the database's stored rows (`no row` for a setting never changed). Adoption changes none of these
  rows. **Write the shown values on the checklist** (step 0.2): step 7.1 compares them with this program's windows.
- `Step 2026110731 (settings under Open Dental's names) changes no preference row: the database has no setting row of release v0.0.` This
  step only moves rows that a database release 0.0 used wrote under this program's own names; an Open Dental database has none.
- `grouppermission: N grant(s) of reserved Open Dental HQ permissions, kept as they are and ignored by the program ...: ChanSpy (251) x 2,
  ...` (or `grouppermission: no grant of a reserved Open Dental HQ permission.`). For information: these permissions were used only at
  Open Dental's headquarters; adoption keeps the rows and the program never grants or honours them
  ([specs/reserved-hq-permissions.md](../specs/reserved-hq-permissions.md)).
- `Plug-ins: N program row(s) name a plug-in DLL (PluginDllName); a plug-in built for Open Dental does not load in this program ...: <ProgName>
  (ProgramNum N, enabled, <dll>); ...` (or `Plug-ins: no program row names a plug-in DLL ...`). Adoption changes none of these rows, but a
  plug-in built against Open Dental's assemblies stops loading after the switch, without a message. Give the list to the developers before
  the day: each such plug-in must be rebuilt against this program's assemblies or done without.

**Write the numbers on the checklist**: NULL notes, preferences, PhoneExtension grants moved, user groups for BlockoutAdd and for
BlockoutDelete, the DXC Patient Credit Score row disabled (ProgramNum, or "none") and its buttons deleted (ToolButItemNum, or "none"), the
same two for the Trojan Express Collect row, the
UDS+ row's DisplayReportNum of the sealant measure, the Public Health rows moved, the user groups granted the UDS+
report, the user groups granted the two routine maintenance permissions, the code groups added for Insurance History (name and History Proc
Code), and the opening balance rows of the stock ledger. Step 4 must show exactly these. Zero PhoneExtension grants is
normal (Open Dental's Set All grants it, so it is there only where
someone used Set All).

0.2.1. **Patients who share an e-mail address.** In this program no two patients have the same e-mail address ([why](../specs/unique-patient-email.md)); Non-patient, Archived and Deleted charts may. Families often share one, so most offices have some, and **adoption does
not begin while there are any**. `migration-preview` counts them and lists their PatNums:

- `E-mail addresses: no two patients share one.`: nothing to do.
- `E-mail addresses: N patient(s) have an address that another patient has too (PatNum ...)`: correct them in Open Dental, as below. It can take some days, so begin early. Then run `migration-preview` again.

**To correct them in Open Dental:** in each group of patients with one address, one keeps it: usually the guarantor.

1. Choose the patient: type the number from the list into **PatNum** in Select Patient.
2. In the Family module, open Edit Patient (double-click the patient's information).
3. **Take the tick off "Same for entire family" beside the e-mail and the phones.** With the tick, saving copies the address to every member, and all of them share it again.
4. Empty the e-mail box, or type the patient's own address. Save.

**Not counted, so nothing to do:** charts whose status is Non-patient, Archived or Deleted. They may have an address that somebody else has. Two charts of the same person can be merged (Merge Patients): the one merged from is archived.

A patient without an address gets no e-mail of their own any more. Recall e-mails that are grouped by family go to the guarantor, so the guarantor is the best one to keep a family's address.

New ones can come until the day. Run `migration-preview` once more after everybody is out (step 1.1), before the folder copy.

0.3. **Inventory of Open Dental services and jobs** (for step 2): on every Windows computer of the office that runs Open Dental, its services
or its scheduled tasks (the workstations, and any Windows server; `<db-server>` runs none of them, being Linux):

```powershell
Get-Service OpenDent* | Format-Table Name,DisplayName,Status,StartType
Get-CimInstance Win32_Service | Where-Object { $_.PathName -match 'OpenDent' } | Format-Table Name,PathName
Get-ScheduledTask | Where-Object { ($_.Actions | ForEach-Object { $_.Execute }) -match 'OpenDent' } | Format-Table TaskPath,TaskName,State
```

Expect some of: `OpenDentalService` (Open Dental Service), `OpenDentalEConnector` (eConnector), the API service (`OpenDentalAPIService.exe`),
`OpenDentalHL7`, `OpenDentalReplicationService`, the legacy `OpenDentalCustListener`, and scheduled tasks that start Open Dental programs. The
second command also finds services installed under another name. Also note the middle tier web service (`OpenDentalServer` in IIS), if the
office uses it. Write the list down, per computer.

0.4. **Other programs that use the database directly** (reporting tools, imaging or phone bridges, backup scripts): list the MariaDB accounts
[server] `sudo mariadb -e "SELECT user,host FROM mysql.user"`, the jobs on `<db-server>` (`sudo crontab -l; ls /etc/cron.d /etc/cron.daily;
systemctl list-timers --all --no-pager`), and ask each vendor. They are paused in step 1.2 and pointed at `opendental_pms` in step 9.

The program works through the OpenPMS API, which is the one that writes the database. So ask each vendor whether their program can read through the API in place of the database, and whether it writes anything: what it writes may go against the API's
rules.

For each such program, also write down, from its configuration and its owner (vendor, or whoever wrote it):

- **Where it is pointed at `opendental`**: the file, setting or environment variable that names the database, and the computer.
- **Its account's rights** [server]: `sudo mariadb -e "SHOW GRANTS FOR '<user>'@'<host>'"`. Rights on `` `opendental`.* `` or on single
  tables and columns of `opendental` do not exist on `opendental_pms`: prepare, before the day, the same `GRANT` statements with the database
  name changed (step 9). A `GRANT` that names a column the 26.2.0 schema does not have is refused as a whole; no column of Open Dental
  25.3.48 is removed or renamed by adoption, so the statements apply as they are.
- **What it writes**: the tables it inserts rows into. Open Dental 25.4 to 26.2 add NOT NULL columns without a default to existing tables
  (the 26.2.0 schema reference, `OpenPmsDentalBusiness/Misc/ForkMigrations/Reference/OdSchema-26.2.0.sql`): `apisubscription`
  (`FailureReason`, `SubsequentFailures`), `carrier` (`PaySuiteTransSup`, `PreAuthCodes`), `chatuserod` (`PlayNotificationSound`),
  `claimproc` (`Etrans835AttachNum`), `codegroup` (`ShowInHistory`, `HistProcCode`, `IsPerioFourQuads`), `definition` (`Supp`), `dunning`
  (`EmailType`), `employee` (`Title`), `evaluationdef` (`SchoolCourseDefNum`), `inseditlog` and `inseditpatlog` (`OldValueBig`, `NewValueBig`),
  `payterminal` (`CCIntegration`), `procedurelog` (`NoBillIns`), `procnote` (`UserNum2`, `SigIsTopaz2`), `provider` (`ClaimFormNum`,
  `GlidewellAcctNum`), `schoolcoursedef` (`GradingScaleNum`), `smstomobile` (`SecUserNumEntry`) and `statement` (`IsServiceDateView`). A program
  that inserts into one of these naming its columns fails after the switch if `sql_mode` is strict (step 0.0.1), and must then be changed,
  or the server's `sql_mode` set blank, before the day. A program that must run on both databases (for a rollback) can check at its start
  whether the columns exist.
- **What it added to the database**: columns, indexes, tables, triggers or views of its own. Adoption keeps only Open Dental's schema and
  this program's tables, with one exception: it keeps the patient portal column `patient._portal_active_email` and its index `portal_active_email_uniq`
  (see "What adoption does"), so a program that relies on them keeps working. Anything else is not kept, and step 0.0.1 stops at a trigger or
  view. A program that relies on such an addition must be changed, or the addition re-created on
  `opendental_pms` in step 9 with the developers' agreement.
- **Whether it loads files from the Open Dental program folder** (for example Open Dental's `MySqlConnector.dll` from
  `C:\Program Files (x86)\Open Dental`): step 2.1 uninstalls Open Dental, so such a program stops working. Give it its own copy before the
  day.

0.4.1. **What the practice gives up, or has to wait for.** Go through this with the owner before the day is set, and write the answers on the checklist:

- **HL7 messages** (the services `OpenDentalHL7` of step 0.3, or a definition that is on under Setup > HL7) **or eClinicalWorks:** stop here. This version does not install where they are on ([design](../specs/api-hl7.md)).
- **A practice in Canada:** stop here. Adoption refuses its copy, and the program does not start there yet.
- **User queries and report files of the practice's own (RDL) are not in this program.** List those that staff use, and which built-in report has the same figures. The saved queries stay in the database, but no window opens them.
- **Everybody signs in with a Windows account.** The practice needs a Windows domain (Active Directory) of its own. Without one, stop: nobody could sign in.

0.5. **Workstations.** For every computer that runs Open Dental, write down: its name, the Open Dental folder (usually
`C:\Program Files (x86)\Open Dental`), and the server, database and user in that folder's `FreeDentalConfig.xml`. This list is used in steps
2.1, 8 and 10, and in Rollback step 1. If the user is not `root`, also record that account's rights: [server] `sudo mariadb -e "SHOW GRANTS FOR '<user>'@'<host>'"`
(step 2.1 may revoke them on `opendental`).

0.6. **Preparation dry run: only if the owner agrees.** This makes a copy of the office database on `<db-server>` (it never leaves the server), to
list the passwords to re-enter, to time the steps, and to run every tool command of the day once on real data before the day. It is office
data on the office server; but the owner's decisions so far rule out office data for the rehearsal, and this one is **still open**
(validation report, "For the owner", item 3). Record the owner's answer on the checklist. If the answer is no, skip to 0.7.

Do all of 0.6 **outside office hours**, with nobody working: the copy and the reports read every table, and `connections`, `copy` and
`adopt` refuse to run while anyone is connected to `opendental`, **the Open Dental services included** (they stay connected day and night).

0.6.0. **Nobody connected, for the night.** First check the disk space (step 0.8). Every Open Dental program closed on every workstation. On
each computer of the step 0.3 list, in
PowerShell as administrator, stop (do not remove) every Open Dental service that is running: `Get-Service OpenDent* | Stop-Service -Force`,
and `Stop-Service -Name <name> -Force` for each service of the list under another name. Pause the programs and jobs of step 0.4. Then
[admin PC] (window as in 0.0.4) `& $av connections --database opendental @db`: expect "No connection uses opendental." (exit code 0); a line
names the computer that is still connected. Until 0.6.5, the services' work (eServices such as the patient portal and text messages,
statements, scheduled processes) waits.

0.6.1. **[server] Folder copy first**, as in step 3.1 but into `<backup>/prep`. It is the safety net for the night, and it times step 3.1
(the two `date` lines):

```bash
sudo mkdir -p /var/backups/opendental-adoption/prep && sudo chmod 700 /var/backups/opendental-adoption /var/backups/opendental-adoption/prep
date
sudo test ! -e /var/backups/opendental-adoption/prep/opendental-files && sudo systemctl stop mariadb && sudo cp -a /var/lib/mysql/opendental /var/backups/opendental-adoption/prep/opendental-files && sudo diff -rq /var/lib/mysql/opendental /var/backups/opendental-adoption/prep/opendental-files && echo IDENTICAL
sudo systemctl start mariadb; systemctl is-active mariadb; date
```

Expect `IDENTICAL` and `active`, and write down the time between the two dates (`<datadir>`: see "Names used below"). Without
`IDENTICAL`: stop the preparation, start the services again (0.6.5), and give the output to the developers.

0.6.2. **[admin PC] Dry run of the tool commands** (one command, from a window started as in 0.0.4):

```powershell
& '<tools>\Invoke-RunbookDryRun.ps1' -Original opendental -Copy od_prep_pms -Folder C:\Adoption\dry-run -AsOf <date> -Port 13306 -User adoption_admin
```

It runs steps 0.2 (FLOAT check and fork migration preview), 1.1, 3.2, 3.3, 4, 5 and 6.1 and the go-live checks 10.1 and 10.2 with the
commands below, with `od_prep_pms` standing in for `opendental_pms`, and checks that `adopt`'s log names exactly the report row renames the
preview listed. It never writes to `opendental` and stops at the first unexpected result. Expect `Dry run: PASS`.
`C:\Adoption\dry-run\dry-run-timings.txt` holds the time of every step: plan the outage window from it and 0.6.1, plus 50% (see Timing). Any
other result: stop, keep the folder (its reports hold row counts, checksums and business totals, no patient data) and give `compare.txt`,
`adoption-log.txt` and `dry-run-timings.txt` to the developers, with the owner's agreement for the totals. The switch waits until a dry run
passes. To run it again, first drop `od_prep_pms` (0.6.4) and use a new folder.

0.6.3. **[admin PC] Passwords to re-enter.** Make the exact list for this office (step 7 explains why):
`& $av credentials --database od_prep_pms @db > C:\Adoption\credentials-prep.txt`. It prints where each password is (program link,
clearinghouse, preference, ...) and never the value. Collect the passwords from the vendors or the office password manager.

0.6.4. **[server] Clean up the same night:** `sudo mariadb -e "DROP DATABASE od_prep_pms"` (check the name twice; never `opendental`) and
`sudo rm -r /var/backups/opendental-adoption/prep` (a copy of office data; the nightly backups remain). Keep `C:\Adoption\dry-run` and
`credentials-prep.txt`.

0.6.5. **Services back on, the same night.** On each computer of the step 0.3 list, start again the services that 0.6.0 stopped
(`Start-Service -Name <name>`), and resume the programs and jobs of step 0.4. Check [admin PC]: `& $av connections --database opendental @db`
lists the services' connections again (exit code 6).

0.7. **If the owner says no to 0.6:**

- **Passwords:** the exact list is made on the day, in step 7, by running `credentials` on `opendental_pms`. So before the day, collect the
  passwords of every integration in the table of step 7 that the office uses, from the office password manager and the vendors, so that step 7
  is only typing.
- **Window:** from the rehearsal's figures. Read the database size (table metadata only, no rows): [server]
  `sudo mariadb -e "SELECT ROUND(SUM(DATA_LENGTH+INDEX_LENGTH)/1048576) AS MB FROM information_schema.TABLES WHERE TABLE_SCHEMA='opendental'"`.
  Scale the large dry run's total (Timing: 148 s for 286 MB of tables) by size, for example for 3 GB: 148 s × 3000 / 286, about 26 minutes.
  Add step 3.1 (Timing) and 200% for the unknown server, then password re-entry, the workstations and the smoke test.
- **Tools and server check (optional, recommended):** outside office hours, with synthetic data only, through the forward:
  `& $av rehearse --size large --runs 1 --keep --skip-roundtrip --tag office --schema-from opendental --out C:\Adoption\rehearsal @db`
  (it reads only the table definitions of `opendental`, never its rows, and writes only `synth_m1z_office_*` databases), then
  `& '<tools>\Invoke-RunbookDryRun.ps1' -Original synth_m1z_office_r1_src -Copy synth_m1z_office_pms -Folder C:\Adoption\dry-run-synthetic -AsOf 2026-09-30 -Port 13306 -User adoption_admin`,
  and [server] step 3.1's folder copy of the synthetic database. It stops MariaDB for a moment, so first stop the Open Dental services as
  in 0.6.0, and start them again afterwards as in 0.6.5:

  ```bash
  sudo mkdir -p /var/backups/opendental-adoption/synthetic && sudo chmod 700 /var/backups/opendental-adoption /var/backups/opendental-adoption/synthetic
  sudo test ! -e /var/backups/opendental-adoption/synthetic/files && sudo systemctl stop mariadb && sudo cp -a /var/lib/mysql/synth_m1z_office_r1_src /var/backups/opendental-adoption/synthetic/files && sudo diff -rq /var/lib/mysql/synth_m1z_office_r1_src /var/backups/opendental-adoption/synthetic/files && echo IDENTICAL
  sudo systemctl start mariadb; systemctl is-active mariadb
  ```

  Expect `Rehearsal: PASS`, `Dry run: PASS`, `IDENTICAL` and `active`. Then [server] drop `synth_m1z_office_r1_src`, `synth_m1z_office_r1_adopted`,
  `synth_m1z_office_r1_snap` and `synth_m1z_office_pms` (`sudo mariadb -e "DROP DATABASE <name>"`, each name checked twice), and
  `sudo rm -r /var/backups/opendental-adoption/synthetic`.

0.8. **Disk space.** [server] `sudo du -sh <datadir>opendental` and `df -h <datadir> /var/backups`. The disk of `<datadir>` needs free space of
at least 1.5 times the size of the `opendental` folder (for `opendental_pms`), and the disk of `/var/backups` at least 1.2 times (the folder
copy); 2.7 times if they are the same disk. The same for the night of step 0.6.

0.9. **Rollback deadline.** Agree with the owner how long Open Dental remains the fallback (for example: until the end of the first working day
after the switch). After the deadline the original database is archived (step 11) and rollback means re-entering the work done since.

0.10. **Open Dental installers.** Keep the Open Dental 25.3.48 installer and the office's registration details at hand; rollback needs them.

0.11. **Settings that do not carry over** (see "What adoption does"). These three settings of this program have no preference in an
Open Dental 25.3.48 database (its setting names show none; [port-notes/SWMAP.md](../port-notes/SWMAP.md)), so this program keeps each in its
own settings table `forksetting`, under the key in the third column, and after adoption each shows its default. Open Dental may still
offer a matching box somewhere (the
inserter barcode, for example, may belong to its statement layout). In the week before the day, in Open Dental 25.3.48, the second person
looks for each box below and writes in the fourth column what it holds: ticked or not ticked, the number, or the folder; most likely the
box is not there, and is written "not found". Change nothing in Open Dental. The switch does not wait for this table. These are settings,
no patient data; keep the filled table with the checklist. Step 7.1 sets each value found again in this program.

| # | Window and box (as this program names them) | Read from (package) | In Open Dental 25.3.48 (0.11) | Set in this program (7.1) | Initials |
|---|---|---|---|---|---|
| 1 | "Write delay for signals (ms)" of a replication set-up. The program has no window for it any more: such servers are set up on the API server | `ReplicationSignalLookbackMs` (B-SERVER) | nothing to look for | nothing to set | |
| 2 | Report Setup, Misc Settings: "Include all procedures with no notes in the Incomplete Procedures Report" | `ReportsIncompleteProcsAllNoNotes` (B-SERVER) | | | |
| 3 | Billing Defaults: "Print inserter barcode on statements" | `BillingStatementInserterBarcode` (B-PRINT) | | | |

The defaults after adoption: rows 2 and 3 not ticked, row 1 `0`.

**Settings that carry over by Open Dental's name.** This program reads these from the database's own rows, under the names in the second
column, so nothing is recorded here: `migration-preview` (step 0.2) lists what each will show, and step 7.1 compares them.

| Window and box (as this program names them) | Package: Open Dental's row | Note |
|---|---|---|
| Preferences, Account - General, Adjustments, Sales Tax: "Sales Tax procedure code" | B-ACCT: `SalesTaxProcCode` | A procedure code, or the CodeNum of one |
| Preferences, Account - General, Claim - Receive, Claims Medical: "Prompt for Medical EOB on primary claims" | B-CLAIM: `ClaimCheckForMedicalEOB` | |
| Preferences, Appointment - General, Appearance: "Show provider time on the operatory background in the provider's color" | B-APPT: `ApptProvbarShowOnOps` | |
| Preferences, Appointment - General, Appearance: "No provider time set: show the secondary provider color in the time bar" | B-APPT: `ApptUseSecProvTimeIfEmpty` | |
| Preferences, Main Window - General, Miscellaneous: "Blur when switching between modules to prevent accidental clicking" | B-SHELL: `BlurModuleOnLoad` | |
| Preferences, Manage - General, ERA: "Auto split ERAs with CARC denial codes listed above" | B-ERA: `EraAutoProcessSplitByCarcCodes` | |
| No window any more (replication): "Read delay after write (ms)" | B-SERVER: `ReplicationWriteReadDelayEnabled` and `ReplicationWriteReadDelayMS` | Nothing to compare |
| Lock Date (the global lock date): "Payment plans are not affected by the global lock" | B-PAY: `PayPlansIncludeInGlobalLock` | **Inverted**: Open Dental's 1 (payment plans included in the global lock) shows as not ticked, 0 as ticked |
| Perio Setup (from the Perio Chart): "Use the term "Recession" (reverts to Gingival Margin when hyperplasia is charted)" | B-PERIO: `PerioRecessionInsteadOfGM` | |
| Perio Chart, Numbers in red: "Att Ging (<=)" | ODOPTS: `PerioRedAttGing` | Blank or no row: no threshold |
| No box any more: "Offer domain login in signature boxes' Change User" | ODOPTS: `DomainLoginForSigBoxes` | Nothing to compare: **Change User** always asks for the Windows account |
| Preferences, Account - General, Claim - Receive, Secondary Claims: "Update the fee on unsent secondary claims when a procedure fee changes" | ODOPTS: `ClaimUpdateFeeForSecondary` | No row: not ticked. Ticked: the procedure window, Edit All and an appointment's provider change all update the unsent secondary claims of a re-priced procedure (owner question ODOPTS 3) |
| eForm Setup: "Import a typed allergy that matches no allergy in the list as Other" | ODOPTS: `EFormImportAllergiesAsOther` | No row: ticked. 0: a typed allergy or problem that matches no list entry is not auto-imported (it is listed in the form's Audit Trail entry and shown to whoever saves the form); kept as built (owner, 2026-11-07, ODOPTS 4) |
| eForm Setup: "Import a typed problem that matches no problem in the list as Other" | ODOPTS: `EFormImportProblemsAsOther` | No row: ticked. 0: a typed allergy or problem that matches no list entry is not auto-imported (it is listed in the form's Audit Trail entry and shown to whoever saves the form); kept as built (owner, 2026-11-07, ODOPTS 4) |
| Preferences, Treat Plan - General, Frequency Limitations, Insurance History: "Perio scaling procedure code" | ODOPTS: `InsHistPerioScalingCode` | Blank: each perio scaling code group's own History Proc Code |
| Billing Defaults, Send Setup: "By e-mail" | ODOPTS: `StatementAutoSendEmail` | **The meaning differs from Open Dental's**: Open Dental's Statement Send Setup sends Message-to-Pay links when statements are created (the 25.1 release notes); this program e-mails the statement itself (INFERRED). Kept as built (owner, 2026-11-07, ODOPTS 6): this program's meaning, e-mailing the statement itself, stays, read as 0 Never, 1 Ask, 2 Always. A stored Always asks before e-mailing until Statement Send Setup is saved in this program; saving it there with Always makes e-mail statements go out as soon as billing creates them |
| Billing Defaults, Send Setup: "By text" | ODOPTS: `StatementAutoSendSMS` | In Open Dental most likely Message-to-Pay by text. Nothing is texted: this program has no texting provider |

0.12. **The OpenPMS API server and the Windows accounts.** The program does nothing without them, so both are ready and tried before the day:

1. **[server] The API server** is installed by its own guide on `<api-server>`, on the version that this program's release notes name. Try it with a database of made-up data, never with a copy of the office's: start this program on one PC against
   it, sign in and save something.
2. **Its certificate** is from the office's own CA and names `<api-server>` as the workstations type it. The workstations' client certificate is registered with it ([connection security](db-connection-security.md),
   [set up the OpenPMS API](../how-to/set-up-the-openpms-api.md)).
3. **The Windows domain.** Every computer of the step 0.5 list is in it, and each person has an account of their own. Two directory servers are better: when the only one is off, nobody can sign in.
4. **The list of people.** Write down each shown user of Open Dental with their Windows account. Mark who has Security Admin, and choose `<first-admin>` and a second administrator. Open Dental's passwords are not carried over.
5. **Clearinghouses that still use the format 4010:** note them. In this program they are set to 5010 (step 7).

Nobody starts the API server on the office's data before step 6.2.

## 1. Start of the outage

1.1. Tell everyone to close Open Dental. [admin PC] (window as in 0.0.4, forward running) `& $av connections --database opendental @db`. Each
line "connection ... from <computer>:<port> to opendental" names a computer that is still connected. The Open Dental services stay connected
until step 2 stops them, so lines from the computers that run them (step 0.3 list) are expected here (exit code 6). For any other computer:
close Open Dental there, and run the command again until only the services' lines remain, or "No connection uses opendental." (exit code 0).
Step 3.1 repeats this check after step 2, and there it must say "No connection uses opendental.".

1.2. Stop every program and job of step 0.4, also those that only read: `connections`, `copy` and `adopt` refuse while any of them is
connected, and a program that connects every minute or so makes them fail now and then. A program that keeps the keys of Open Dental
rows in a database of its own (a `PatNum`, for example) must not write to `opendental` after step 3.1: that row would be missing from
`opendental_pms`.

## 2. Stop and uninstall the Open Dental services and clients

They connect to the same database, talk to Open Dental's servers, and would keep writing (statements, eServices, scheduled processes). On each
computer of the step 0.3 list, in PowerShell as administrator:

```powershell
# Stop every Open Dental service, then remove it. Keep the list from step 0.3 for rollback.
Get-Service OpenDent* | Stop-Service -Force
Get-Service OpenDent* | ForEach-Object { sc.exe delete $_.Name }
# Services under another name that run an Open Dental program (step 0.3, second command): stop and remove each by its name.
Get-CimInstance Win32_Service | Where-Object { $_.PathName -match 'OpenDent' } | ForEach-Object { Stop-Service -Name $_.Name -Force; sc.exe delete $_.Name }
# Disable the scheduled tasks that start Open Dental programs.
Get-ScheduledTask | Where-Object { ($_.Actions | ForEach-Object { $_.Execute }) -match 'OpenDent' } | Disable-ScheduledTask
```

- **Open Dental Service** (`OpenDentalService`): stops statements, automated messages and the scheduled processes in the `scheduledprocess`
  table.
- **eConnector** (`OpenDentalEConnector`, and the old `OpenDentalCustListener`): stops eServices traffic with Open Dental's servers.
- **API service** (`OpenDentalAPIService`): stops the local REST API (dropped by owner decision).
- **HL7** (`OpenDentalHL7`): exchanges messages with another program (a medical record system or a lab). A practice that needs them does not come this far (step 0.4.1); the adoption refuses its copy too, before it changes anything. A service that is installed and used by nobody: stop and remove it, too.
- **Replication** (`OpenDentalReplicationService`): if present, stop it.
- **Scheduled tasks** that start Open Dental programs: disabled, not deleted, until the rollback deadline.
- **Middle tier** (`OpenDentalServer` web application in IIS), if used: stop the application pool.

Expect, run again on each computer: `Get-Service OpenDent*` and the `Win32_Service` query of step 0.3 (`PathName -match 'OpenDent'`) both
return nothing, and the scheduled-task query lists only tasks in state `Disabled`. If a service will not stop, end its process in Task Manager
and repeat. A service of the 0.3 list that runs no Open Dental file but still uses the database (a bridge, for example) belongs to step 1.2.

2.1. **Open Dental clients: remove them from every workstation of the step 0.5 list.** Removing shortcuts is not enough. The original
`opendental` stays an ordinary Open Dental database, and an Open Dental client that still points at it opens it normally (validation report,
check A2): whatever is entered there is missing from `opendental_pms` and would be lost when the original is dropped. On each workstation:

1. Uninstall Open Dental (Settings, Apps; or Control Panel, Programs and Features).
2. If the Open Dental folder is still there, rename `FreeDentalConfig.xml` in it to `FreeDentalConfig.xml.before-switch` (keep it for
   rollback), and delete any Open Dental shortcut left on the desktop, the Start menu or the taskbar.
3. Check: `Get-ChildItem 'C:\Program Files*\Open Dental*' -Recurse -Include OpenDental.exe,FreeDentalConfig.xml -ErrorAction SilentlyContinue`
   lists nothing. An `OpenDental.exe` is always Open Dental's own program (this program is `OpenPmsDental.exe`). This program keeps the
   file name `FreeDentalConfig.xml` in its own folder, so the check looks only in the `Open Dental*` folders.
4. Mark it in the table of step 8.

If the workstations connect with their own MariaDB account (step 0.5: the user is not `root`) and `SHOW GRANTS` shows its rights on
`opendental` only (``ON `opendental`.*``), also revoke them now, so that even a forgotten Open Dental client cannot open the original:
[server] `sudo mariadb -e "REVOKE ALL PRIVILEGES ON opendental.* FROM '<user>'@'<host>'"`. Keep the `GRANT` lines from step 0.5 for rollback;
step 8 grants the same rights on `opendental_pms`. With `root` or rights on `*.*` this is not possible; steps 8 and 10 then catch a forgotten
client.

2.2. **A to Z folder.** Move Open Dental's `Setup.exe` and any `UpdateFiles` folder out of the root of the A to Z folder into a folder
`atoz-od-files` beside it (do not touch the patient folders). An Open Dental client in "classic" update mode launches the `Setup.exe` it
finds there.

**From here on, Open Dental is no longer installed anywhere. If any later step says to stop, go to Rollback**: it reinstalls Open Dental on the
untouched original.

## 3. Back up and copy

3.1. **[server] The rollback point: a folder copy of the database, with MariaDB stopped.** First [admin PC] repeat 1.1: now that step 2 has
stopped the services, it must say "No connection uses opendental." (exit code 0). Write down the time the first `date` prints (steps 10, 11
and "Work entered in the original after the backup" refer to it). The commands use the data folder `/var/lib/mysql/`; if step 0.0.1 showed
another `<datadir>`, use that instead:

```bash
sudo mkdir -p /var/backups/opendental-adoption && sudo chmod 700 /var/backups/opendental-adoption
date
sudo test ! -e /var/backups/opendental-adoption/opendental-files && sudo systemctl stop mariadb && sudo cp -a /var/lib/mysql/opendental /var/backups/opendental-adoption/opendental-files && sudo diff -rq /var/lib/mysql/opendental /var/backups/opendental-adoption/opendental-files && echo IDENTICAL
sudo systemctl start mariadb; systemctl is-active mariadb
```

Expect `IDENTICAL`, then `active`. The long line stops at the first part that fails: the target folder already exists (`cp` would copy
into it), MariaDB did not stop, the copy failed, or `diff` found a difference. The last line always starts MariaDB again. Without
`IDENTICAL`: move the target folder aside if it exists (`sudo mv /var/backups/opendental-adoption/opendental-files /var/backups/opendental-adoption/opendental-files-failed`)
and run the step again; a second failure: Rollback. If MariaDB does not start: stop, read `sudo journalctl -u mariadb -n 50`, and go to
Rollback when it runs again.

Every table is MyISAM (step 0.0.1), so with the server stopped the folder holds the whole database, and `diff` shows the copy is byte for byte
the same, FLOAT values included. The forward of the admin PC survives the restart. If the owner agreed to a second copy off the server
(validation report, "For the owner", item 5), make it now, for example
`sudo tar -C /var/backups/opendental-adoption -czf /media/<backup disk>/opendental-files.tgz opendental-files`.

3.2. **[admin PC] The copy that is adopted, made by the server:**

```powershell
& $av copy --original opendental --database opendental_pms @db | Tee-Object C:\Adoption\copy.txt
```

Expect "Copy: PASS" (exit code 0). It refuses, and creates nothing (exit code 2), when `opendental_pms` exists, `opendental` does not, someone
is connected to either, or `opendental` has a view, trigger, routine or event it would not carry. Then it copies every table with its
definition, its `AUTO_INCREMENT` counter and every stored value, on the server, and checks every table's row count and counter. If it
fails (exit code 1, "Copy: FAIL"): [server] `sudo mariadb -e "DROP DATABASE opendental_pms"`, then run it once more; a second failure: Rollback.

3.3. **[admin PC] Reports of both databases** (read-only):

```powershell
& $sd validate --database opendental --as-of <date> --out C:\Adoption\baseline-original.json @db
& $sd validate --database opendental_pms --as-of <date> --out C:\Adoption\baseline-copy.json @db
& $sd compare C:\Adoption\baseline-original.json C:\Adoption\baseline-copy.json | Tee-Object C:\Adoption\compare-baselines.txt
```

Expect `Unexpected differences: 0` (exit code 0): the copy is exact (row counts, `CHECKSUM TABLE`, a checksum of every column with FLOAT
values read exactly, and every business total). The reports hold row counts, checksums and totals, no patient data; keep them.

Any difference: do not adopt. [server] `sudo mariadb -e "DROP DATABASE opendental_pms"`, repeat 3.2 and 3.3 once, and if a difference remains,
go to Rollback and give `compare-baselines.txt` to the developers. A line `ChecksumTableChanged <table>` with `[note: row count and every column
checksum are equal ...]` and no other line for that table means the stored rows of that table differ while every value reads the same (a
row or date format, or a value the column checksums cannot see). The server-side copy copies the stored values and the table definition, so
this is not expected; it is still a stop, and whether such a table may be accepted is decided by the owner with the developers, never during
the outage.

**Do not start this program, or any other program, on `opendental_pms` until step 6.1 has passed.**

## 4. Adopt the copy, without starting the program

```powershell
& $av adopt --database opendental_pms --original opendental --confirm opendental_pms --log C:\Adoption\adoption-log.txt @db
```

It checks first and changes nothing if a check fails ("Refused: ...", "Nothing was changed.", exit code 2): `--confirm` repeats the database
to adopt; `opendental` is a different, unadopted Open Dental database; nobody is connected to either (step 1.1); and `opendental_pms` has
`opendental`'s tables and exactly its row counts, and was created after it (so the two names are not the wrong way round). Then it adopts and
prints each step with its time; `adoption-log.txt` keeps everything. Expect, in this order:

- "Open Dental 25.3.54 database (DataBaseVersion 25.3.47.0, ProgramVersion 25.3.54.0). Its schema equals the Open Dental 25.3.48 reference
  (N tables). It can be adopted as Open Dental 25.3.48." and "Adoption from Open Dental 25.3.48.0 started. The database is labelled
  DataBaseVersion 25.3.47.0, ProgramVersion 25.3.54.0; its schema equals the 25.3.48 reference." (a database labelled 25.3.48.0 twice says
  "Open Dental 25.3.48 database. It can be adopted." and "Adoption from Open Dental 25.3.48.0 started.")
- "Kept column patient._portal_active_email and its unique key portal_active_email_uniq (each patient a different e-mail address once fork
  step 2026120501 has run)." (a "Dropped index" line only when the column has another key)
- "Deleted N Open Dental update file row(s)." and "Blanked N preference(s) that pointed at Open Dental's servers: ..." Check the names: they
  are preferences that held an address of Open Dental's servers (such as `UpdateServerAddress`, `WebServiceHQServerURL`, `UpdateWebsitePath`).
  The second person initials the list on the checklist.
- "Turned off Open Dental's supplemental backups (SupplementalBackupEnabled)." (only when they were on)
- "DataBaseVersion and ProgramVersion set to 99.0.0.0." and the fork markers
- every Open Dental 24.4 to 25.3 fork migration step (2026101901 to 2026101951) "found nothing to change", and step 2026101971 ("Report rows
  for Procedures, Production by Procedure and Insurance Pending Supplementals") too unless step 0.2 listed renames: then it "changed the
  database:", followed by one line "Renamed displayreport <old name> to <new name> (same description)" for each rename of the step 0.2 list
  and no other line
- steps 2026102401 ("Open Dental 25.4 schema") and 2026102402 ("Open Dental 26.1 schema") "changed the database:", each followed by its
  `ALTER TABLE` and `CREATE TABLE` statements; step 2026102403 ("Open Dental 26.1: claimpayment.Note as text") by
  ``UPDATE `claimpayment` SET `Note`='',`SecDateTEdit`=`SecDateTEdit` WHERE `Note` IS NULL -- N row(s)`` (N the NULL notes of step 0.2;
  without NULL notes the line still shows, with 0) and its `ALTER TABLE`
- step 2026102501 ("Open Dental 25.4 and 26.1 seed rows") "changed the database:", followed by one line "Inserted preference <name>" for each
  preference of the step 0.2 list, "Moved N Open Dental 25.3 PhoneExtension grant(s) from 272 to 274" if step 0.2 counted any, and "Granted
  BlockoutAdd to N user group(s)" and "Granted BlockoutDelete to N user group(s)" with the step 0.2 numbers
- step 2026110101 ("Disable the discontinued DXC Patient Credit Score program link") "found nothing to change" if step 0.2 said it changes
  nothing; otherwise "changed the database:", followed by the lines step 0.2 quoted: "Deleted N toolbar button(s) of the discontinued DXC
  Patient Credit Score program link (ToolButItemNum ...)" if it listed buttons, and "Disabled the discontinued DXC Patient Credit Score program
  link (ProgramNum N)" if it listed an enabled row
- step 2026110781 ("Disable the discontinued Trojan Express Collect program link"): the same, with the Trojan Express Collect lines of step 0.2;
  normally "changed the database:" followed by the one line "Deleted 1 toolbar button(s) of the discontinued Trojan Express Collect program
  link (ToolButItemNum N)" (the Account module button Open Dental's 19.2.29 update gave every database)
- step 2026110103 ("Report row for the UDS+ report") "changed the database:", followed by "Added displayreport ODUdsPlus" (with "(hidden, as
  the sealant measure is)" if it is hidden) and, if step 0.2 listed user groups, "Copied N report permission(s) from ODDentalSealantMeasure to
  ODUdsPlus" with the step 0.2 number
- step 2026110104 ("Insurance History rows from the InsHist preferences to code groups (26.1)") "changed the database:", followed by the
  lines of step 0.2's Insurance History list ("Added code group '<name>' (ItemOrder N), used only for Insurance History ..."), each once,
  and "Insurance History: ..." notes: that the existing code groups were not changed, and for perio quadrant preferences that held
  different codes
- step 2026110206 ("Routine maintenance: grant Maintenance Setup and Maintenance Record Completion to the Security Admin groups") "changed the
  database:", followed by "Granted MaintenanceSetup to N Security Admin user group(s)" and "Granted MaintenanceRecord to N Security Admin user
  group(s)" with the step 0.2 numbers (or "found nothing to change" if step 0.2 said it changes nothing)
- the steps of this program's own tables (2026110201 to 2026110213, 2026110221, 2026111401 "EHR value sets: add the ehrcode table",
  2026112301, 2026112302, 2026112311, 2026112312, 2026112901 and 2026112911 "Program settings: add the forksetting table and move the CRM's
  refresh settings into it, out of Open Dental's preference table") "changed the database:", each followed by its `CREATE TABLE` (step
  2026112911 nothing else: an Open Dental database has none of the program's CRM settings to move); step 2026112303 ("Image
  adjust tools: grant Image Adjust Presets to the Setup groups") with the grants step 0.2 listed; step 2026110801 ("Fill the blank
  OrthoComposite patient arguments with its public arguments") "found nothing to change" (an Open Dental database has no OrthoComposite row)
- step 2026113001 ("Program settings: move the program's other settings out of Open Dental's preference table into forksetting") "found
  nothing to change" (an Open Dental database has none of the program's own setting rows)
- step 2026112451 ("Rename the Dental Studio and Podium program property descriptions") "changed the database:", followed by one line for each
  `programproperty` row step 0.2 listed (Open Dental's conversions wrote both rows into every database, so normally two)
- step 2026112801 ("OpenPMS API permissions: grant Communication Contacts, Workflow Setup and Analytics Drill Down to the groups with their
  stand-ins") "changed the database:", followed by "Granted CommContacts to N user group(s) with CommlogCreate or CommlogEdit", "Granted
  WorkflowSetup to N user group(s) with EServicesSetup" and "Granted AnalyticsDrillDown to N user group(s) with UserQuery" with the step 0.2
  numbers (a line only for a permission step 0.2 lists; "found nothing to change" if step 0.2 said it changes nothing); then
  "Fork migrations: 39 step(s) run, 0 already done. Fork schema level 2026112801.", "The schema matches Open Dental 26.2.0 (OdSchemaCompat)."
  and "Adoption finished."
- "Fork migration, every step again: 39 steps run, 0 changes." and "The schema matches Open Dental 26.2.0 exactly (430 of 430 tables), plus 18 table(s) of this program that match their declarations, and the patient portal column patient._portal_active_email and its key portal_active_email_uniq as expected (kept)."
- "SecurityHash values (kept as they are; this program neither computes nor checks them):", one line per table, and no line saying adoption
  changed them
- "Row check against opendental ..." with one line for each table it checks and no line starting `FAIL`: `programproperty` (the Dental Studio
  and Podium rows step 0.2 listed, `PropertyDesc` only, to this program's text; no other row or column changed, none added or removed),
  `preference` (the markers added, "N of the N 25.4 and 26.1
  preference(s) migration-preview lists added with their defaults", `DataBaseVersion` and `ProgramVersion` set to 99.0.0.0, the preferences of
  the "Blanked" line and the name of Open Dental's update server blanked, on a database where Open Dental's one-time task routine never ran "the one-time task routine of Open Dental 5.5
  marked done" (step 2026122210), on one with Public Health on and patients with a site "Show Site in the title bar ticked, since sites are used"
  (step 2026122410), "no other row changed or removed"), `documentmisc` (the update-file rows deleted, "0 other row(s) deleted; 0
  added; 0 changed"), `clinicpref` ("identical row by row", or "the N setting(s) stored without a clinic deleted, as
  migration-preview counts; no other row changed, added or removed"), `securitylog` ("1 entry added (1 adoption); no existing row changed or removed", with an
  entry more for each such setting), `securityloghash`, `payment`, `creditcard`,
  `payconnectresponseweb` and `xwebresponse` ("identical row by row" each: what was stored stays as it was written),
  `displayreport` ("N of the N rename(s) migration-preview lists, InternalName only (...); the UDS+ report row added as migration-preview
  lists (ODUdsPlus, DisplayReportNum N, ItemOrder N), N of the N later Public Health row(s) moved down one place, ItemOrder only; no other row
  or column changed, no other row added, none removed"), `grouppermission` ("N of the N Open Dental 25.3 PhoneExtension grant(s) moved from
  272 to 274; BlockoutAdd granted to N of N user group(s), BlockoutDelete granted to N of N user group(s), as migration-preview lists, ...;
  Reports for the UDS+ report row granted to N of the N user group(s) that may run the FQHC Dental Sealant Measure, as migration-preview
  lists; no other row changed, added or removed"), "Program permissions:" ("forkgrouppermission added (step 2026121241),
  MaintenanceSetup and MaintenanceRecord for the user groups with Security Admin: N of the N planned row(s); ...; CommContacts,
  WorkflowSetup, AnalyticsDrillDown for the user groups with their stand-in permissions: N of the N planned row(s); ... (FKey 0, no date
  limit), as migration-preview lists; no other row, and no grant of the program's own permissions left in grouppermission.": the grant
  steps wrote these into `grouppermission` and step 2026121241 moved them to the program's own permission table),
  `codegroup` ("N of the N code group(s) migration-preview lists marked Show In History as
  planned, ProcCodes and the history columns only (...); N of the N planned code group(s) added with the planned values (CodeGroupNum ...); no
  other row or column changed, none removed"), `program` ("N of the N DXC Patient Credit Score row(s) migration-preview lists disabled,
  Enabled only (ProgramNum N); no other row or column changed, none added or removed", or "identical row by row (migration-preview lists no
  change)"; when step 0.2 listed a Trojan Express Collect row to disable (an office that used the link), "N of the N Trojan Express Collect
  row(s) ..." follows the DXC part, or replaces it if no DXC row was listed), `toolbutitem` ("N of the N DXC Patient Credit Score toolbar
  button(s) migration-preview lists deleted (ToolButItemNum ...); no other row changed, added or removed", or "identical row by row ...",
  with the Trojan Express Collect buttons the same way: normally "1 of the 1 Trojan Express Collect toolbar button(s) migration-preview
  lists deleted (ToolButItemNum N)", after the DXC part if there is one), "Changed columns:" ("claimpayment.Note: N of the N NULL note(s)
  migration-preview counts now empty, N without a card's token or number, every other note unchanged", and `insverify` and `insverifyhist.DateLastAssigned` "the original date at
  midnight in all N row(s)"), "New tables and columns:" ("8 new table(s), all empty (...); 35 new column(s) in 24 table(s) hold their default
  in every row (insbluebook.DateTStamp: one time in every row, that of the ALTER TABLE)."), "Fork tables:" ("19 new table(s) of this program, all empty (documentadjust, ehrcode, forksetting, imageadjustpreset, imagingdevicesetting, maintfield, maintitem, maintrecord, maintrecordvalue,
  maintstep, mountitemdefguide, mountitemguide, sshhostkey, supplycount, supplycountline, supplylot, supplyproccode, supplyprocpending, supplysetting).": the routine maintenance
  tables, the SSH host keys table (no server's key is stored yet: the first connection to each server stores it), the Imaging adjust tables
  (no image has saved filters and there is no preset yet), the imaging device settings table (no device's capture settings are saved
  in the database yet), the Image camera session tables (no photo mount slot has a guide yet), the EHR
  value sets table (empty until the office imports its own value sets) and the inventory tables
  but the stock ledger, so no stock count is open), "Stock ledger:" ("supplyledger added (inventory tracking), N of the N
  opening balance row(s) migration-preview lists and no other row.") and `updatehistory` ("identical row by row")
- "Adopt: PASS." with the report rows renamed (or "the fork migration renamed no report row"), the UDS+ report row added and, if step 0.2
  listed them, the DXC Patient Credit Score and Trojan Express Collect rows disabled and their buttons deleted, and exit code 0

The second person compares the renames, the inserted preferences, the moved and granted permissions, the NULL notes, the DXC Patient Credit
Score row and buttons, the Trojan Express Collect button (and row, if the office used it) and the Insurance History code groups in the log with the step 0.2 list on the checklist. `adopt`'s row check has already held them to `opendental` as it is now; if they differ from the step 0.2
list, someone changed Report Setup, the security settings, a claim payment, the program links, the code groups or the Insurance History
preferences in Open Dental since then: run `migration-preview` on
`opendental` again (it only reads), and if its list now equals the log, note that on the checklist and go on; otherwise stop and go to
Rollback.

**If it stops or fails, do not run it again on the same copy.** "Adopt: STOPPED" (exit code 1) or "Adopt: FAIL" (exit code 6): rename
`adoption-log.txt` to `adoption-log-1.txt` and keep it, [server] `sudo mariadb -e "DROP DATABASE opendental_pms"`, and repeat 3.2, 3.3 and 4 on
a new copy (`opendental` is unchanged). A second failure: Rollback. (An adoption cut off before it writes its markers is finished by running
`adopt` again, but one cut off later is not: the copy then counts as adopted with an unfinished record and `adopt` fails, closed. A new copy
is right in both cases and takes minutes; validation report, F13.) "Refused" (exit code 2) changed nothing: correct what it says and run it
again.

## 5. (No longer needed)

This step rehashed Open Dental's `SecurityHash` columns. Tamper detection is removed
([remove-tamper-detection.md](../specs/remove-tamper-detection.md)): the program keeps those values as they are and neither computes nor
checks them, so there is nothing to do. The step number is kept so that the steps after it keep theirs.

## 6. Validate the adopted copy, then start the program

6.1. **[admin PC] Before anyone starts the program:**

```powershell
& $sd validate --database opendental_pms --as-of <date> --out C:\Adoption\after-adoption.json @db
& $sd compare C:\Adoption\baseline-copy.json C:\Adoption\after-adoption.json --allowed '<tools>\allowed-differences.adoption.json' | Tee-Object C:\Adoption\compare.txt
& $av startup-check --database opendental_pms @db | Tee-Object C:\Adoption\startup-check.txt
```

Expect in `compare.txt`: `Unexpected differences: 0` (exit code 0), and in its "Allowed differences" only lines of these kinds (the second
person reads them all):

- lines for the tables `preference`, `documentmisc`, `securitylog`, `clinicpref` (only where step 0.2 counted settings stored without a clinic),
  `displayreport`, `grouppermission`, `codegroup`, `toolbutitem` and `clearinghouse`. A report can only allow these nine tables as a whole; step 4's row check compared them with `opendental` row by row and
  printed exactly what changed in them. For `displayreport` that is the renames of step 0.2 and the UDS+ report row with the moved Public Health rows (`RowsChanged
  displayreport` one row up, and `ColumnChanged displayreport.<column>` for its columns, because an added row changes every column's
  checksum). For `codegroup` it is the Insurance History groups step 0.2 listed as added: `RowsChanged codegroup` and
  `ColumnChanged codegroup.<column>` for its columns (an added row changes every column's checksum); step 4's row check printed that no
  existing row changed. For `toolbutitem` it is the DXC Patient Credit Score and Trojan Express Collect buttons of step 0.2, if it listed any
  (`RowsChanged toolbutitem` and `ColumnChanged toolbutitem.<column>`). For `clearinghouse` it is the OpenPMS API clearinghouse of step 0.2
  (`RowsChanged clearinghouse` and `ColumnChanged clearinghouse.<column>`); step 4's row check printed that it has the step's values and that
  no other row changed;
- `ColumnChanged program.Enabled`, only if step 0.2 listed the DXC Patient Credit Score or the Trojan Express Collect row as disabled: a
  report can only allow it as a whole column, and step 4's row check printed that only those rows changed, `Enabled` only;
- this program's own tables of inventory tracking (steps 2026110211 to 2026110213): `TableAdded` for `supplylot`, `supplyproccode`,
  `supplysetting`, `supplyprocpending`, `supplycount` and `supplycountline` (0 rows; step 4's row check printed them under "Fork tables:",
  all empty) and for `supplyledger`, the
  one table of this program adoption writes rows into (one opening balance row per supply with stock, as step 0.2 listed; step 4's row check
  printed "Stock ledger:" with exactly those rows). These steps change no Open Dental table; inventory tracking stays off until the office
  turns it on;
- the Open Dental 25.4 and 26.1 schema: `TableAdded` for `deletedobj`, `paysuitepayment`, `paysuitepaymentdetail`, `schoolcourseenrollee`
  and `schoolcourseinstructor` (0 rows), `ColumnAdded <table>.<column>` for the 28 new columns (`allowed-differences.adoption.json` names
  each), and `ColumnChanged` for `claimpayment.Note` (if step 0.2 counted NULL notes; with no NULL note, `ChecksumTableChanged claimpayment` alone instead, because the column's type changes) and `insverify` and `insverifyhist.DateLastAssigned`
  (if those tables hold rows). A report can only allow these as whole columns; step 4's row check printed that the new tables are empty, the
  new columns hold their defaults, only NULL notes changed and every `DateLastAssigned` is its old date at midnight;
- this program's own tables (routine maintenance, steps 2026110201 to 2026110205): `TableAdded` for `maintfield`, `maintitem`, `maintrecord`,
  `maintrecordvalue` and `maintstep` (0 rows); step 4's row check printed them under "Fork tables:", all empty;
- this program's own table of SSH host keys (step 2026110221): `TableAdded` for `sshhostkey` (0 rows); step 4's row check printed it under
  "Fork tables:", empty;
- this program's own tables of the Imaging adjust tools (steps 2026112301 and 2026112302): `TableAdded` for `documentadjust` and
  `imageadjustpreset` (0 rows); step 4's row check printed them under "Fork tables:", empty. Step 2026112303 adds one grant (Image
  Adjust Presets, FKey 0, no date limit) for each user group with Setup, as step 0.2 lists; step 4's row check requires exactly those rows
  in `forkgrouppermission`;
- the OpenPMS API permissions (step 2026112801): no table changes; it adds one grant (FKey 0, no date limit) per user group and new
  permission step 0.2 lists; step 4's row check requires exactly those rows in `forkgrouppermission`;
- this program's own permission table (step 2026121241, a SQL step, FORK-ROWS): `TableAdded` for `forkgrouppermission`, with the grants of
  the program's own permissions the grant steps above wrote into `grouppermission` and this step moved; step 4's row check prints it under
  "Program permissions:", exactly the grants step 0.2 lists. Its adoption log says "Moved N grant(s) of the program's own permissions from
  grouppermission to forkgrouppermission" and "Deleted N grant(s) ..." with the same N;
- this program's own release table (step 2026121242, a SQL step, FORK-ROWS): `TableAdded` for `forkreleasepart` (0 rows: an Open Dental
  database has no release of this program to copy; the first start publishes one); step 4's row check prints it under "Fork tables:",
  empty;
- this program's own tables of the Image camera session (steps 2026112311 and 2026112312): `TableAdded` for `mountitemdefguide` and
  `mountitemguide` (0 rows); step 4's row check printed them under "Fork tables:", empty;
- this program's own table of imaging device settings (step 2026112901, a SQL step): `TableAdded` for `imagingdevicesetting` (0 rows); step 4's
  row check printed it under "Fork tables:", empty;
- this program's own table of document pairs (step 2026120201, a SQL step, IMG-DISP-2): `TableAdded` for `documentpair` (0 rows: the link
  between an X-ray's 16-bit original and the sensor software's display image is written only when the capture saver stores such a pair);
  step 4's row check prints it under "Fork tables:", empty;
- this program's own table of record locks (step 2026120301, a SQL step, FB-2d-1 part C): `TableAdded` for `forkrecordlock` (0 rows: Edit
  Claim writes a claim's hold while the window is open); step 4's row check prints it under "Fork tables:", empty;
- this program's own table of declined treatment plans (step 2026121001, a SQL step, TP-DECLINE): `TableAdded` for `treatplandecline` (0
  rows: the OpenPMS API writes a row when a patient signs one of several saved options); step 4's row check prints it under "Fork tables:",
  empty;
- this program's own table of procedure button visits (step 2026121101, a SQL step, FB-3e): `TableAdded` for `procbuttonitemvisit` (0
  rows: Edit Procedure Button writes a row for each button code given a visit); step 4's row check prints it under "Fork tables:", empty;
- this program's own table of claim attachment kinds (step 2026121601, a SQL step, CLAIM-ENCLOSURES-2): `TableAdded` for `claimattachkind`
  (0 rows: Edit Claim writes a row for each image it attaches from the patient's images); step 4's row check prints it under "Fork tables:",
  empty;
- this program's own table of auto notes' procedure codes (step 2026122101, a SQL step, AUTONOTE-ARRIVE): `TableAdded` for
  `autonoteproccode` (0 rows: Auto Note Edit writes a row for each auto note given procedure codes); step 4's row check prints it under
  "Fork tables:", empty;
- this program's own table of lingual Class V procedures (step 2026122201, a SQL step, LINGUAL-V): `TableAdded` for `proclingualclassv`
  (0 rows: Enter Treatment and Edit Procedure write a row for each procedure charted with L5); step 4's row check prints it under
  "Fork tables:", empty;
- this program's own table of payment plans' skipped periods (step 2026122401, a SQL step, BUGS-LEDGER-75): `TableAdded` for
  `payplanperiodskipped` (0 rows: deleting a payment plan's charge, or moving it to another date, writes a row); step 4's row check prints
  it under "Fork tables:", empty;
- this program's own table of limits that are separate from the yearly maximum (step 2026122901, a SQL step, YEARLY-MAX): `TableAdded` for
  `benefityearlymax` (0 rows: Edit Benefit writes a row when staff decide it for a limit); step 4's row check prints it under
  "Fork tables:", empty;
- settings of clinics stored without a clinic (step 2026122510, a SQL step): the changes of `clinicpref` where step 0.2 counted such rows; step 4's row check holds the table to exactly those, and `securitylog` to an entry for each;
- the routine maintenance round-2 columns (step 2026120401, a SQL step, MAINT-2): nothing to change, since the maintenance steps above
  created the tables with `maintstep.ImageFileName`, `maintfield.FailingAnswer` and `maintrecord.CorrectiveActions` already;
- this program's own settings table (step 2026112911, a SQL step): `TableAdded` for `forksetting` (3 rows, written by the steps 2026121651, Legacy
  Open Dental claims off, 2026122520, quarterly repeating charges every three months, and 2026123001, the claims' data is the OpenPMS API's whoever sends the claims; an Open Dental database has no preference row of the
  program's own to move into it); step 4's row check holds the table to these three and printed it under "Fork tables:";
- this program's own table of EHR value sets (step 2026111401): `TableAdded` for `ehrcode` (0 rows); step 4's row check printed it under
  "Fork tables:", empty;
- the program property descriptions (step 2026112451): `ColumnChanged programproperty.PropertyDesc`. A report can only allow it as a
  whole column; step 4's row check printed that only the Dental Studio and Podium rows
  step 0.2 listed changed, `PropertyDesc` only;
- `ChecksumTableChanged` lines "explained by the differences listed for this table", for the tables above.

A line for any other table in the Allowed section: stop, go to Rollback, and give `compare.txt` to the developers. Every business total
(aging buckets, production, income, payment plans, insurance estimates, appointments) is equal. In `startup-check.txt`, every Open Dental
release client line says `Exits` with `database writes no`, and the last line is "Every Open Dental release client refuses this database."
(exit code 0). This comparison holds only now: once the API server or the program has started (6.2), their own writes are in the database.

6.2. **[server] Connect the API server, and link the first administrator.** With the API's own guide:

1. Point the API server at `opendental_pms` and start it. While the database lacks a step that the server's version needs, the server runs but refuses everything except its health and the program's status, writes nothing, and names the missing steps in
   its log. It looks again every 10 seconds. Missing steps after step 4: stop, and give the log to the developers.
2. Link `<first-admin>` to `<first-admin-account>`.
3. Its health check answers from a workstation: `OpenPmsDentalDbSettings.exe`, **Test API** ([how-to](../how-to/set-up-the-openpms-api.md)).

6.3. **[workstation] First start and smoke test.** On the workstation that is to be the update server (adoption takes out the name that Open Dental had; name this one in Setup > Preferences > Main Window - General > Miscellaneous, Update Server, `WebServiceServerName`),
install this program's release build with its setup, which installs into `C:\Program Files\Open PMS - Dental\` (64-bit; [installing.md](installing.md)), never over the Open Dental
folder. The setup asks for the API's address, `<api-server>`, and for the office CA and the workstations' client certificate ([how-to](../how-to/set-up-the-openpms-api.md)); it asks for no database. Start it (`OpenPmsDental.exe`) and sign in as `<first-admin>`, with the Windows account (if it offers to publish this build, see step 8.1). Which database it
works on is the API server's setting (step 6.2): when the patients are not the practice's, stop and look there.

Link the other users first: **Setup** > **Users and Security** > **Security** > **Windows Accounts**, by the list of step 0.12 ([how-to](../how-to/link-users-to-windows-accounts.md)). The second administrator then signs in once as well.

Then: open five patients you know in every module (Family, Account, Treatment Plan, Chart, Images, Appointments), plus the records that use
the 24.4 to 25.3 features if the office has them (dated fees, chart letters, mirrored appointments, eForms, pending insurance, group notes,
Check sheets). Print the aging report and compare its totals with the last Open Dental aging report.

Any unexpected difference or wrong screen: go to Rollback (the original is untouched).

## 7. Re-enter the stored passwords and the recorded settings

Open Dental encrypted stored passwords with its own proprietary key; this program cannot read them (decoupling plan, ground rule 3;
`CodeBase/Crypto/README.md`). They show as blank, and the integration fails until they are re-entered. The OpenPMS API keeps what is typed now in its own key store: a window shows only that a password is stored, never the password. Run [admin PC]
`& $av credentials --database opendental_pms @db` for the office's exact list (without step 0.6, this is the first time the list is made), and
re-enter each:

| Where | What |
|---|---|
| Setup, Program Links, each enabled bridge | Every property whose name contains "Password" and every masked (high-security) property, per clinic where clinic rows exist. For example: XVWeb, PreXion, Dental Studio, Divvy, Trojan Express Collect, AvaTax, Transworld (SFTP password), PDMP (Bamboo password, state PDMP password), and the keys and secrets of vendor-direct integrations the office enabled (PayConnect, EdgeExpress, PaySimple, DentalXChange, USPS, PostcardMania). |
| Setup, Advanced Setup, Data Paths (A to Z on SFTP) | The SFTP password, if the A to Z folder is on SFTP. |
| Setup, Family / Insurance, Clearinghouses | The password of each clearinghouse, and of each clinic override. A connection still set to the format 4010 (step 0.12): choose 5010. |
| Reporting server, read-only server, archive (`ReportingServerMySqlPassHash`, `ReadOnlyServerMySqlPassHash`, `ArchivePassHash`) | Nothing here: such servers are set up on the API server, by its guide. They stay in the list of `credentials`. |
| Electronic billing (eBill) | The eBill password(s). |
| The users' own passwords | Nothing: nobody has a password in this program. |
| Program links with per-user passwords (for example Oryx) | Each user re-enters their own password. |
| QuickBooks Online, Microsoft 365 | Connect again (re-authorize). |
| Each workstation | Nothing of a database: only the API's address and the certificates (step 8.2). |
| Check, re-enter only if it fails | E-mail account passwords (Setup, Manage, E-mail) and X-Charge or OpenEdge passwords use a different, open format that may still work: send a test e-mail and run a test card transaction. |

Run `credentials` again afterwards: entries re-entered in this program are stored in its own format and disappear from the list.

7.1. **[workstation] The settings of step 0.11.** In this program (the workstation of step 6.3), open each window of the table of step 0.11
and set each box to the value written in its fourth column: tick or untick it, type the number or the folder. A box that already shows that
value needs nothing (the value is the default). Save each window (OK or Save; Preferences saves all its pages at once). The second person
then opens each window again, compares every box with the fourth column, writes "set" in the fifth column and initials the row. A row written
"not found" in step 0.11 stays as it is. A value that this program refuses: write "refused" in the fifth column and give the row to the
developers; that setting stays at its default until they answer, and the switch goes on. Then the second person opens each window of the
table "Settings that carry over by Open Dental's name" and compares every box with the value the `migration-preview` line "Settings read
under Open Dental's names" showed (step 0.2), without changing anything; a box that differs, or a sales tax procedure code this program does
not find, is given to the developers, and the switch goes on.

## 8. Switch every workstation

8.1. On the update server (the workstation named in Setup > Preferences > Main Window - General > Miscellaneous, Update Server, `WebServiceServerName`), sign in with the permission Update Install and accept "publish this
build" (see [release-process.md](../develop/release-process.md)).

8.2. Every other workstation of the step 0.5 list installs this program once, in its own folder as in step 6.3, gives it
the address `<api-server>` and the certificates, and starts it; somebody signs in with their Windows account. Somebody who is refused is linked in **Edit User** (step 6.3). The workstations' MariaDB account gets no rights on `opendental_pms`: this program doesn't use it.

Fill this table; every line needs both marks before step 10. A workstation that cannot be switched now stays switched off until it can.

| Workstation (step 0.5) | Open Dental removed, no `OpenDental.exe` or `FreeDentalConfig.xml` left in its folder (2.1) | This program at `<api-server>`, signed in (8.2) | Initials |
|---|---|---|---|
| | | | |

## 9. Point the other programs at the adopted database

Repoint every program and job from step 0.4 at `opendental_pms` and resume them, one at a time, each with its own check. Set up the backup of
`opendental_pms` by whatever means the server's administrator uses, and its status file by the API server's guide; see in the program that the first one is good ([how-to](../how-to/see-that-backups-are-made.md)). End the office's old backup jobs only then. For each program, in this order:

1. [server] Its account's rights on `opendental_pms`: run the `GRANT` statements step 0.4 prepared (table and column grants included), then
   `sudo mariadb -e "SHOW GRANTS FOR '<user>'@'<host>'"` shows the same rights on `opendental_pms` as on `opendental`. An account with rights
   on `*.*` needs nothing.
2. [server] Only if step 0.4 found that it relies on an addition adoption drops, and the developers agreed: re-create that addition on
   `opendental_pms` now (after step 6.1's comparison, which expects it gone, and before the program starts).
3. Change only the database name in its configuration, from `opendental` to `opendental_pms`, and start it (with the build step 0.4 prepared,
   if it needed a change for the 26.2 schema).
4. Its own check (its health check or log, a read and, if it writes, a test record that is deleted afterwards in this program).

Note on the checklist which programs were repointed, and when, and what each vendor said about reading through the OpenPMS API (step 0.4): with a later release the other programs have to stop reading the database.

## 10. Go live

Before announcing it, check that nothing has used the original since the backup of step 3.1:

10.1. **[admin PC] No connection to the original:** `& $av connections --database opendental @db`. Expect "No connection uses opendental."
(exit code 0). A line names the computer that is connected: close the program there and finish step 2.1 on it.

10.2. **[admin PC] The original is unchanged:**

```powershell
& $sd validate --database opendental --as-of <date> --out C:\Adoption\golive-original.json @db
& $sd compare C:\Adoption\baseline-original.json C:\Adoption\golive-original.json | Tee-Object C:\Adoption\golive-compare.txt
```

Expect `Unexpected differences: 0` (exit code 0), with no `--allowed`: nothing may differ. Any difference means something wrote to
`opendental` after the backup: treat it as lost work and recover it before going on ("Work entered in the original after the backup", below).

10.3. Announce the end of the outage. Keep `C:\Adoption` and `<backup>` until the rollback deadline has passed and the owner has signed the
switch. Repeating 10.1 and 10.2 (with a new `--out` name each time) at the end of each working day until the deadline costs a few minutes and
finds a forgotten client early.

## 11. After the rollback deadline

11.1. Repeat 10.1 (exit code 0) and 10.2 with `--out C:\Adoption\predrop-original.json`, compared with `baseline-original.json` (or the newer
reference from "Work entered in the original after the backup"): `Unexpected differences: 0`. Any difference: recover that work first.

11.2. [server] Make sure the office's backup of `opendental_pms` has run (step 9). Archive `<backup>/opendental-files` where the owner decides
(it holds the office data), then, only after the owner agrees, drop the original and the tools' account:
`sudo mariadb -e "DROP DATABASE opendental; DROP USER 'adoption_admin'@'localhost', 'adoption_admin'@'127.0.0.1'"`. Close the forward on the
admin PC. Delete the disabled scheduled tasks of step 2 and the `FreeDentalConfig.xml.before-switch` files of step 2.1.

## Work entered in the original after the backup

If step 10.1 or 11.1 finds a connection to `opendental`, or 10.2 or 11.1 finds a difference, someone used Open Dental on the original after the
backup. That work is not in `opendental_pms`, and dropping the original (step 11) would lose it.

1. Stop it: find the computer (the "from" of `connections`, or `CompName` below), close Open Dental there and finish step 2.1 on it.
2. List what was done. The comparison names the tables that changed; the security log names the actions, users and patients:
   [server] `sudo mariadb opendental -e "SELECT LogDateTime,CompName,UserNum,PatNum,PermType,LogText FROM securitylog WHERE LogDateTime>='<start of step 3.1, yyyy-MM-dd HH:mm:ss>' ORDER BY LogDateTime" | sudo tee /var/backups/opendental-adoption/work-in-original.txt`
   (the times are the workstations' local times, as on the server's clock). This list shows patients: it stays on `<db-server>`; read it there.
3. Re-enter that work in this program by hand, with a second person checking each item against the list.
4. Record a new reference of the original: [admin PC] `& $sd validate --database opendental --as-of <date> --out C:\Adoption\baseline-original-2.json @db`,
   note on the checklist why, and use it instead of `baseline-original.json` in step 11.1 and in Rollback step 3.

Then continue where you were.

## Rollback

Use this when a step above says so, or a problem shows up before the rollback deadline. Anything entered in this program since the switch is
lost and must be re-entered in Open Dental by hand (step 2 lists it). The original `opendental` is untouched by this procedure, so rolling back
is mostly undoing step 2 and 2.1, in this order. Steps that concern something not done yet (for example `opendental_pms` before step 3.2)
are skipped.

1. **Remove this program from every workstation.** On each workstation of the step 0.5 list: close this program, uninstall it (or, if that is
   not possible now, rename `FreeDentalConfig.xml` in its folder to `FreeDentalConfig.xml.rolled-back`), and fill this table. Stop every
   program and job that step 9 pointed at `opendental_pms`.

   **Before anything is removed: what waits only on that computer.** X-rays and punches that were made while the API server was away are nowhere else. With the server still running, start the program once on each workstation and leave it open until they are filed; then
   they are in the list of step 2. What can't be filed: write the punch down, and save the X-ray as a file for Open Dental. Only then remove the program.

   Afterwards, on the same computer: delete the copy of the schedule (it holds patients' names and is of no use without the program), and take out the API server's address and the workstations' client certificate if no other program uses them.

   | Workstation (step 0.5) | Nothing waits there any more | This program removed, or its `FreeDentalConfig.xml` renamed | Open Dental reinstalled, on `opendental`, logged in (step 4 below) | Initials |
   |---|---|---|---|---|
   | | | | | |

2. **Take `opendental_pms` out of use.** [server] Stop the OpenPMS API server first: it writes by itself. Then [admin PC] `& $av connections --database opendental_pms @db` until it says "No connection uses
   opendental_pms." (exit code 0); a line names the computer that still has this program open. Then [server]:
   - if this program was used after step 6.2, list what was entered, for re-entry in Open Dental (it shows patients; it stays on `<db-server>`):
     `sudo mariadb opendental_pms -e "SELECT LogDateTime,CompName,UserNum,PatNum,PermType,LogText FROM securitylog WHERE LogDateTime>='<time of step 6.2>' ORDER BY LogDateTime" | sudo tee /var/backups/opendental-adoption/work-in-pms.txt`;
   - keep it for the analysis, then drop it, so that no program can open it any more:

   ```bash
   sudo mariadb-dump --lock-tables --routines --triggers --events --hex-blob --default-character-set=utf8mb4 \
     --result-file=/var/backups/opendental-adoption/opendental_pms-rollback-$(date +%Y%m%d-%H%M).sql opendental_pms \
     && sudo mariadb -e "DROP DATABASE opendental_pms" && echo DUMPED-AND-DROPPED
   ```

   Expect `DUMPED-AND-DROPPED`; the drop runs only after the dump succeeded. (This logical dump rounds FLOAT values as step 0.2 describes; for
   the analysis that does not matter.) If step 8.2 granted the workstations' account on `opendental_pms`, revoke it:
   `sudo mariadb -e "REVOKE ALL PRIVILEGES ON opendental_pms.* FROM '<user>'@'<host>'"`. A program still pointed at `opendental_pms` now fails
   to open it instead of taking work the office no longer reads.
3. **Check the original is untouched.** [admin PC] `& $sd validate --database opendental --as-of <date> --out C:\Adoption\rollback-check.json @db`
   and `& $sd compare C:\Adoption\baseline-original.json C:\Adoption\rollback-check.json` (or the newer reference). Expect `Unexpected differences: 0`.
   - If there are differences, something wrote to it after the backup: list what with step 2 of "Work entered in the original after the
     backup". If it is work the office keeps, keep the original as it is. Otherwise **restore the folder copy of step 3.1**, keeping the
     modified original, so whatever wrote to it can be analysed or recovered later:

     ```bash
     sudo systemctl stop mariadb && sudo mv /var/lib/mysql/opendental /var/backups/opendental-adoption/opendental-modified-$(date +%Y%m%d-%H%M) && sudo cp -a /var/backups/opendental-adoption/opendental-files /var/lib/mysql/opendental && sudo diff -rq /var/backups/opendental-adoption/opendental-files /var/lib/mysql/opendental && echo IDENTICAL
     sudo systemctl start mariadb; systemctl is-active mariadb
     ```

     Expect `IDENTICAL`, then `active`, then compare again with `baseline-original.json` (expect 0 unexpected differences). Without
     `IDENTICAL`, do nothing more and call the developers: both the folder copy and the modified original are kept. The modified folder is
     outside `<datadir>`, so it is no database and no program can use it; the developers can bring it back under another name to analyse it.
4. **Reinstall Open Dental.** The Open Dental 25.3.48 client on the workstations (the table of step 1) and the Open Dental services from the
   installer (step 0.10), using the lists from steps 0.3 and 0.5; rename `FreeDentalConfig.xml.before-switch` back where it exists. Re-grant the
   workstations' MariaDB account on `opendental` if step 2.1 revoked it. Re-enable the scheduled tasks of step 2. Move `Setup.exe` and
   `UpdateFiles` back into the A to Z folder.
5. **Point the other programs back at `opendental`** (step 0.4) and resume them, backup jobs included, with the build they ran before if
   step 9 started a new one. What they wrote to `opendental_pms` since step 9 is missing from `opendental`: list it from their own records
   or with the security log query of step 2 (a program that writes rows without a security log entry, list from its own dates, for
   example `patient.SecDateEntry`, `appointment.SecDateTEntry`).
6. When the analysis no longer needs it: [server] drop the tools' account
   (`sudo mariadb -e "DROP USER 'adoption_admin'@'localhost', 'adoption_admin'@'127.0.0.1'"`), close the forward, and delete `<backup>` once the
   owner agrees.

The adopted database itself cannot be "un-adopted": the dropped column, the deleted update files and the sentinel versions are not reversible
in place, by design.

## Checklist

Sign each line with time and initials.

| # | Step | Expected | Done |
|---|---|---|---|
| 0.0.1 | Platform recorded | Debian or Ubuntu, MariaDB 10.11 (version with its package suffix, compile OS linux), `<datadir>` and port written down; bind address lets `127.0.0.1` in; MyISAM 422; no routine, trigger, event or view; other databases noted; `sql_mode` (global, and the option file's or none) and time zone written down | |
| 0.0.2 | `adoption_admin` created, history file removed | Password in the password manager | |
| 0.0.3, 0.0.4 | Forward and tools checked from the admin PC | `connections` lists the workstations' connections, or none | |
| 0.1 | Validation report signed, release build ready | Owner signature | |
| 0.2 | Versions; FLOAT check filed; fork migration preview | 25.3.47.0 / 25.3.54.0 (or 25.3.48.0 / 25.3.48.0), `migration-preview` first line "Versions: adoptable", not corrupted, no update running; `float-check` exit 0 or 6, file kept; `migration-preview` exit 0, each report row rename written here (old name, new name, DisplayReportNum), or "none"; NULL notes ___, preferences ___, PhoneExtension grants moved ___, user groups BlockoutAdd ___ / BlockoutDelete ___; DXC Patient Credit Score row disabled ___ (ProgramNum or none), buttons deleted ___; Trojan Express Collect row disabled ___ (ProgramNum or none), buttons deleted ___; UDS+ row after DisplayReportNum ___, rows moved ___, user groups granted ___; Insurance History code groups added ___ (name and History Proc Code); settings read under Open Dental's names, each shown value written here (or the line kept with the file); step 2026110731 changes no preference row | |
| 0.2.1 | Patients who share an e-mail address corrected in Open Dental | `migration-preview`: "no two patients share one", in the week before and again on the day | |
| 0.3 | Services and tasks listed, per computer (both service queries) | List filed | |
| 0.4 | Direct database users and jobs listed | List filed: per program its configuration, account and grants (`GRANT` statements for `opendental_pms` prepared), the tables it writes, its additions to the database, files it loads from the Open Dental folder; each problem solved or given to the developers | |
| 0.4.1 | HL7 messages and Canada: none; user queries and own report files, Windows accounts: looked at with the owner | The owner's answers written down | |
| 0.5 | Workstations listed, with folder, database and MariaDB user | List filed | |
| 0.6 | Owner's answer on the preparation dry run | Yes / no, signed | |
| 0.6 | If yes, outside office hours: services stopped, nobody connected, folder copy, dry run, `credentials` | `connections` exit 0; `IDENTICAL`, `active`; `Dry run: PASS`; times filed | |
| 0.6.4, 0.6.5 | If yes: `od_prep_pms` dropped, prep folder copy deleted, services started again | Done the same night | |
| 0.7 | If no: passwords collected, window planned from the rehearsal (+200%); tools and server check if done | Plan filed | |
| 0.8 | Disk space | 1.5 × / 1.2 × the database folder free (2.7 × on one disk) | |
| 0.9 | Rollback deadline agreed | Date and time | |
| 0.11 | Settings that do not carry over, recorded in Open Dental 25.3.48 by the second person | Table of step 0.11, fourth column filled for all 3 rows (a value, or "not found") | |
| 0.12 | API server tried on made-up data, certificates, domain, list of users with their Windows accounts | List filed, first and second administrator chosen | |
| 1.1 | Everyone out | `connections`: only the services' connections left, or none | |
| 1.2 | Every program and job of 0.4 stopped, readers too | Checked | |
| 2 | Open Dental services stopped and removed, tasks disabled, A to Z Setup moved | Both service queries empty, tasks `Disabled`, on every computer of 0.3 | |
| 2.1 | Open Dental removed from every workstation (not just shortcuts), `FreeDentalConfig.xml` renamed; account revoked on `opendental` where possible | Table of step 8, first column complete | |
| 3.1 | Nobody connected; folder copy, start time noted | `connections` exit 0; `IDENTICAL`, `active`; off-server copy if the owner agreed | |
| 3.2 | `copy` into `opendental_pms` | `Copy: PASS` | |
| 3.3 | Reports compared | 0 unexpected differences | |
| 4 | `adopt` (adoption, migration check, verifier, row check) | `Adopt: PASS`, exit 0, log saved; "Blanked" list initialled; report row renames, the DXC Patient Credit Score and Trojan Express Collect rows and buttons, the UDS+ row and its grants, and the Insurance History code groups equal the 0.2 list | |
| 6.1 | Validation before the first start | 0 unexpected differences, Allowed section read (`displayreport`, `grouppermission`, `codegroup`, `toolbutitem` and `clearinghouse` as whole tables, `program.Enabled` as a whole column); startup check exit 0 | |
| 6.2 | API server on `opendental_pms`, first administrator linked | Test API answers; line in the Audit Trail | |
| 6.3 | First start, users linked, smoke test, aging report | OK; two administrators have signed in | |
| 7 | Passwords re-entered | `credentials` list empty or explained | |
| 7.1 | Recorded settings set again in this program | Table of step 0.11, fifth column "set" (or "refused", given to the developers) and initialled by the second person on every row not "not found"; the settings that carry over by Open Dental's name show the values `migration-preview` listed (or the differences given to the developers) | |
| 8 | Every workstation switched | Table of step 8 complete | |
| 9 | Other programs repointed, backups on `opendental_pms` | Per program: grants on `opendental_pms` shown, configuration changed, own check passed | |
| 10.1 | No connection to `opendental` | `connections` exit 0 | |
| 10.2 | `opendental` unchanged since the backup | 0 unexpected differences | |
| 10.3 | Live | Announced | |
| 11.1 | Before dropping: no connection, `opendental` unchanged | Exit 0; 0 unexpected differences | |
| 11.2 | After the deadline: original archived and dropped, `adoption_admin` dropped | Owner agreed | |
