# Updating the program: why the pull never copied, and Help > Update from the database

The owner, 2026-12-12: "In program update still doesn't work, why?", and how it should work: "It should check the db for the version.
Update if newer version exist" ([owner-questions.md](../decisions/owner-questions.md#update-check-2026-12-12)). The owner also asked
"Why starts it as an administrator?" and "Investigate the update server's first start after an install. Is this needed?". Package
**UPDATE-CHECK**. Status: **decided** (the owner's answers of 2026-12-12, section 11), **built** ([port note](../port-notes/UPDATE-CHECK.md)).
The updater service (section 6) is package **UPDATE-SVC**, after this one. Update Setup's unused Open Dental settings went in
**UPDATE-SETUP** ([update-setup.md](update-setup.md)).

## Contents

1. [What was measured](#1-what-was-measured)
2. [The diagnosis](#2-the-diagnosis)
3. [The fixes in this package](#3-the-fixes-in-this-package)
4. [Help > Update, redesigned](#4-help--update-redesigned)
5. [Noticing a newly published build](#5-noticing-a-newly-published-build)
6. [Updating without an administrator](#6-updating-without-an-administrator)
7. [Logs a standard user can write](#7-logs-a-standard-user-can-write)
8. [How it composes with FORK-ROWS](#8-how-it-composes-with-fork-rows)
9. [Tests](#9-tests)
10. [Documents and build plan](#10-documents-and-build-plan)
11. [Questions for the owner](#11-questions-for-the-owner)

## 1. What was measured

The two releases' own files: the Release build artifacts of the tags (`release-build.yml`, runs of `v0.3` and `v0.3.1`), whose
`SHA256SUMS.txt` is byte for byte the one attached to each GitHub release (setup SHA-256 `bacde6be…` for 0.3, `40a1669b…` for 0.3.1). Each
staging folder is what the setup installs (563 files). Both run on .NET 10.0.15; 0.3 is stamped `ForkBuildUtc` 2026-12-06 05:56:14Z,
0.3.1 2026-12-07 03:36:15Z.

The test: each install is a copy of a staging folder with a `FreeDentalConfig.xml` for a scratch database on the local MariaDB, started
on a desktop of its own (a test driver answers the program's message boxes with window messages and logs every window). Scratch
databases came from each tag's `db/init/new-database.sql`; all were dropped after. No Windows elevation was used anywhere: the account
runs with a standard user's token. A "protected" folder is a program folder whose ACL gives the user Read & Execute only, as
`C:\Program Files` gives Users (an agent cannot make a folder under `C:\Program Files` without elevation). The UAC consent itself was not
exercised (it needs a person); the copier was started with `__COMPAT_LAYER=RunAsInvoker` where it had to run, which runs it without
elevation.

| Run | What | Result |
|---|---|---|
| a1 | 0.3 on a blank `WebServiceServerName`, nothing published | Offers to publish; OK publishes 0.3 (program part 33 segment rows, runtime part 147) in 16 s; then the log-on. |
| a2 | 0.3.1 installed over that folder, started | "This build is newer than the published one"; publishes 0.3.1 (101 files); **no runtime row written** (same runtime key). |
| a3 | 0.3.1 started again | Same build: nothing; the log-on. |
| a4, a6, a8, a10 | A 0.3 workstation started against that database | "Files will now be copied … from 0.3 to 0.3.1"; OK starts the copier; the copier kills the program, shows "Verifying the release…", then **ends with exit code 0 about a second later, copying nothing**. The program does not come back. The next start does the same again. |
| a5, a7, a9 | The same copier started by hand on the same download, with the destination written without a trailing backslash (5 and 9 arguments, either working folder) | Verifies, backs up, copies, checks the runtime files, writes the manifest; with the 9 arguments it restarts the program, which is **0.3.1** and goes to the log-on. |
| a10 | The copier's command line, read while it ran | `… "…\ws1\" True True "127.0.0.1" "updpull_blank" "root" ""`: the destination ends in `\` right before its closing quote. |
| b1, b2 | The named update server (`WebServiceServerName` is this computer): 0.3, then 0.3.1 | "This build is not the published one"; publishes each. |
| b3 | A 0.3 workstation while another computer is named | Pulls ("Files will now be copied … to 0.3.1"); stopped at Cancel, so the copier, which ends every program process on the computer by name, would not end another session's program (section 2.3). The copier step is the same code as a4. |
| f1 | First start of a new build (0.3 on a database made by 0.2.1's `new-database.sql`, five fork steps pending) from the protected folder, standard user | The table backup, the backup before the steps, the five steps (2026120301 to 2026120520), the publish and the log-on all succeed. Security log: "Database updated from fork schema level 2026120201 to 2026120520", "Release 0.3 … published with 101 files". No `Logger` folder could be made in the program folder (section 7). |
| p1 | The copier without elevation into the protected folder | Refused: "Unauthorized Access Error when accessing BouncyCastle.Cryptography.dll: Access … is denied … make sure all instances … are closed, then click Retry". |

## 2. The diagnosis

### 2.1 The defect: the copier never gets its destination

`PrefL.OpenFileCopier` builds the copier's command line by hand: `"\""+destDir+"\""` with `destDir` = `Application.StartupPath`. On .NET
Framework that path had no trailing backslash. On .NET 10 `Application.StartupPath` ends with one (it is the application's base
directory), so the line holds `"C:\Program Files\Open PMS - Dental\"`. Windows reads `\"` as a literal quote, so the quote does not close:
the copier receives **3 arguments** instead of 9, the third being `C:\Program Files\Open PMS - Dental" True True <server> <database> <user>`
(checked with `CommandLineToArgvW` on the line of run a10). `UpdateFileCopier.Program` takes the 3-argument branch with that string as the
destination: it ends every `OpenPmsDental` process (the program that started it), verifies the download, then fails on the destination
path; its error handler shows the error and its exit handler then reports "Done" and closes (exit code 0) without copying anything or
starting the program. The person sees the program close and nothing else.

Every .NET 10 release has this line: 0.1, 0.1.1, 0.2, 0.2.1, 0.3 and 0.3.1 (0.0 was .NET Framework 4.8, where it worked). **No .NET 10
workstation has ever updated itself from the database.** A workstation on any of them that finds a newer published build loses its
program at every start until it is updated with the setup.

Why the tests did not catch it: `FileCopierStartTests` checks the start's source text (`UseShellExecute`, one `new Process()`), and the
round-trip tests call `ForkReleases.DownloadAndVerify` and the copier's checks directly; nothing starts the real copier with the real
command line. S3b-7's launch checks (section 10 of its port note), which would have, were for a person on a test PC and were not run.

### 2.2 What works

- **Publishing**, from a blank `WebServiceServerName` and from the named update server, on a first start and on a newer build (a1, a2,
  b1, b2, f1). Since 0.3 and 0.3.1 have the same runtime (10.0.15), the 0.3.1 publish wrote no runtime row and its pull read none.
- **The decision** (`ForkReleases.Decide`): 0.3.1 is newer than 0.3 by its release number, so the build times are not needed; the 0.3
  workstation pulls under every role (a4, b3). The rules of [release-process.md](../develop/release-process.md#what-the-other-workstations-do) hold.
- **The download and its checks**: the program part (33 segments) is downloaded and verified; the copier's own verification passes.
- **The first start of a new build needs no Windows administrator** (f1, the owner's question): the version guard only reads, the two
  backups are SQL on the server (`MiscData.MakeABackup`), the fork steps are SQL, and the publish reads the program folder into memory and
  writes to the database. They need the database account's rights (section 5 of [db-connection-security.md](../admin/db-connection-security.md)),
  not Windows'. "Start it as an administrator" goes from [release-process.md](../develop/release-process.md#publishing-a-release) step 2
  and from section 0 of db-connection-security.md.

Whether 0.3.1 was published to the office's database was not looked at (this package never connects to it). It does not matter for the
answer: had it been, every workstation would have lost its program at start, as in a4.

### 2.3 Other findings on the way

1. **Every pull needs Windows administrator rights** at the workstation (p1). The copier's manifest asks for them, so UAC asks at every
   update; a member of staff without an administrator's password cannot update, and Cancel at the UAC prompt ends the program (exit 305)
   with no update. This is section 6.
2. **The copier ends every program process on the computer by name** (`KillProcess("OpenPmsDental")`, and `CentralManager`,
   `DatabaseIntegrityCheck`, `ServiceManager`), not only those in its program folder: another installation's program, and, since it runs
   elevated, other users' sessions on the same computer. `KillProcessesInFolder` (S3b-7) already ends everything that runs from the
   program folder, which is what an update needs.
3. **The copier falls back to fixed folders** for an argument count it does not know: source `C:\OpenPmsImages\UpdateFiles`, destination
   `C:\Program Files\Open PMS - Dental`, ending every program process first. A malformed line should be refused, not redirected.
4. **Cancel at "Files will now be copied" ends the program** (by design: a workstation runs the published build), and a failed copier
   leaves it closed. With the defect fixed, a failure shows its reason in the copier's window, which stays open.
5. **The log folder is the program folder** (`Logger.GetDirectory`): under `C:\Program Files` a standard user's program writes no logs,
   silently (f1). Section 7.
6. The re-activation check (`FormOpenDental.IsDbConnectionSafe`) ends a workstation whose build is no longer the published one with "You
   will have to restart", rather than updating it. Section 5.

## 3. The fixes in this package

**F1. The program starts the copier with a correct command line.** `ForkReleases.GetFileCopierStartInfo` takes the arguments as a list
and fills `ProcessStartInfo.ArgumentList`, which .NET quotes and escapes for the Windows parser (trailing backslashes included); the folders
are passed without a trailing separator. `PrefL.OpenFileCopier` builds the list (`ForkReleases.GetFileCopierArguments`, testable) and
keeps everything else: ShellExecute, the copier in `%TEMP%\openpms-dental\ForkReleaseCopier` with its runtime.

**F2. The copier reads its arguments strictly, and repairs the line of the releases with the defect.** The parsing moves out of
`Program.Main` into `CopierArguments.Parse` (testable):

- The forms it accepts are the ones the program writes: 5 arguments, or 9 with the server, database, user and password hash. Each folder
  must be absolute and exist; the destination must hold `OpenPmsDental.exe`; the source must hold the release manifest.
- **The line of 0.1 to 0.3.1** (3 arguments, the third holding `" True|False True|False` after the folder): the copier takes the folder
  before the quote and the values after it, then checks them as above. A copier is always the published release's own (it is taken from
  the download), so the first release with F2 is pulled correctly by every 0.1 to 0.3.1 workstation; no setup visit is needed.
- Any other line is refused with a message that names it, and nothing is ended or copied. The fixed-folder fallback goes.

**F3. The copier ends only what runs from the program folder** (`KillProcessesInFolder`, as S3b-7 made it); the by-name kills go.

**F4. Documents:** "start it as an administrator" is removed from the update server's first start (release-process.md step 2,
db-connection-security.md section 0 step 2), with the reason: the database account carries the rights; installing the setup still needs an
administrator.

**F5. Logs:** section 7.

## 4. Help > Update, redesigned

Help > Update today shows the release version and a message that "Checking for updates with Open Dental is not available in this build"
(text naming Open Dental), and keeps Open Dental's download controls in the designer: **Check for Updates**, **Download**, the **Website
Path** and **Update Code** boxes, and the **Install** and **Download msi** buttons of the build, stable, beta and alpha groups. Every one
of them is hidden or says "not available in this build": none does anything, and none can (nothing phones home). The window's design
consolidates them away. "Nothing is cut" protects features; these are dead buttons of a feature that was removed with Open Dental's
servers, and the owner's answer defines the window as the database's version check (owner-questions entry).

### 4.1 What the window shows

```
Update
 Setup
           This computer:  0.3, build 953f4a96407e, built 12/6/2026 5:56 AM, installed 12/6/2026
             Published:    0.3.1, build 783970fd4ac0, built 12/7/2026 3:36 AM, published 12/7/2026 3:40 AM by <computer>
         Update server:    Not named: any computer with a newer build publishes it
 A new version is published. Update installs it on this computer and starts the program again.
 [Update]                                                        [Update History]   [Close]
```

As built, the facts are three label rows on the layout grid rather than two group boxes: the same lines, in less room. They come from
`ForkReleases.GetRunningIdentity()` and `ForkReleases.GetPublishedManifest()` (manifest: release, build, build time, publish time,
publishing computer); "installed" from the update history as before (`AboutBoxInfo.GetUpdateHistory`). Times a person reads are local and
in the current culture.

### 4.2 The states and the action button

The state is `ForkReleases.Decide` for this computer, the rule startup uses, so the window and startup never disagree:

| Decide's answer | The line under the groups | The action button |
|---|---|---|
| Same build | "This computer is up to date." | none |
| Same build, on the named update server that holds the release key, not signed with it ([update-service.md](update-service.md) 5.6) | "The published release is not signed with the office's release key. Sign and Publish signs it, so the other computers update without an administrator." | **Sign and Publish**, for a user with Update Install (Recopy's publish, which signs) |
| Pull (a newer build, or the update server's build when the order is unknown) | "A newer version is published. Update installs it on this computer and starts the program again." (order unknown: "The update server published another build of this release. Update installs it.") | **Update** |
| Publish (nothing published, a newer build here, or the named update server) | The publish rules of release-process.md in one line, as Decide's message says them | **Publish This Build**, for a user with Update Install (Recopy's rules: `PrefL.CopyFromHereToUpdateFiles`) |
| Refused: newer than published, another computer is the update server | "This computer runs a newer build than the published one. Run it on the update server (<name>) first." | none |
| Refused: unreadable manifest, another runtime | Decide's message | none (Recopy in Update Setup keeps its S3a-10f offer) |
| Debug build | "Debug builds do not publish or pull releases." | none |

**Update** calls the startup pull itself (`PrefL.PullPublishedRelease`, which decides as startup does and runs `PrefL.PullRelease`): the
same download, checks, copier and elevation, no second updater; since the owner's answer there is no question, only the progress window. **Publish This Build** calls Update Setup's Recopy (`PrefL.CopyFromHereToUpdateFiles`), which
already applies the role rules. **Setup** (the menu) opens Update Setup as today, with Update Install. **Update History** stays.

The logic is `UpdateCheck.Evaluate(published manifest, its error, running identity, role, isDebug, update server name)` in
`OpenPmsDentalBusiness/Misc/ForkRelease/UpdateCheck.cs`, returning the two groups' lines, the state line and the action; the form only
shows it. The window follows the layout grid (UI-12) and UiTheme; it has no fixed height for Open Dental's hidden area any more.
`ui-organization.md` row: Help > Update, Open Dental's place, changed by this design (U11, U12).

## 5. Noticing a newly published build

**What the program does today:** a workstation compares builds **at startup** (pull or publish), and **when it becomes active again**
after being idle (`IsDbConnectionSafe`): if another build was published it ends with "You will have to restart". Nothing checks while it
is in use.

**What this design adds**, following the owner's "Update if newer version exist" and the answer "Auto + alert" (2026-12-12; questions 1
and 2):

1. **At startup, no question** before an update (owner question 1): the progress window says "Updating this computer to 0.3.1..." and
   the copier runs. Today's OK/Cancel ("Files will now be copied") is the only step a person has to take apart from UAC; Cancel only
   ends the program.
2. **When the workstation becomes active again** after being idle and a newer build is published, it updates through the same pull
   (it was idle: nobody's work is open), instead of ending with "You will have to restart". It decides as startup does
   (`ForkReleases.Decide` gives Pull); otherwise, or when the copier did not start, it ends as before.
3. **While in use**, every *n* minutes (owner question 2) the program reads the one row `ForkProgramVersion` and, when a newer build is
   published that the startup rules would update to, puts an alert in **Alerts (n)** for this computer: "A new version is available
   (0.3.1). It is installed when the program starts or after this computer was idle; Help > Update installs it now." It never updates by
   itself while someone works. *n* is a setting (behaviour values are settings): `UpdateCheckMinutes` in the program's settings table
   ([fork-settings-table.md](fork-settings-table.md)), default 30, 0 for never, from 0 to 1440, edited in Update Setup (Help > Update >
   Setup). The alert is local to the computer and not stored (ui-organization U4: a one-off event goes to the Alerts menu; ALERTS-ONE's
   one list): a row of its own kind, From "This computer", whose **Open** opens Help > Update; it counts in Alerts (n) and goes when the
   computer runs the published build.

This is the client's own job, not periodic work of the business: the rule that periodic work runs in the OpenPMS API covers jobs over
the practice's data (syncs, batches, statements); a workstation checking its own database for its own program is the workstation's.

## 6. Updating without an administrator

Today the copier needs Windows administrator rights for every update (p1), so UAC asks on every workstation at every update. A member of
staff without an administrator's password cannot update; the owner's rule is "Automate as much as possible; minimize staff tasks".

| Option | How | For | Against |
|---|---|---|---|
| **(a) An updater service** | The setup installs a small Windows service, "Open PMS - Dental Updater", LocalSystem. The program asks it over a local named pipe to update; it ends the program's processes, copies, and starts the program again in the asking user's session with that user's own token | No prompt for anyone; the restarted program runs as the user (the S3a-10 question about the program restarted as the administrator goes away); status comes back over the pipe | A running service with a pipe to secure; one more thing the setup installs |
| (b) A scheduled task as SYSTEM | The setup registers a task Users may start; the program starts it | No listener | No way to start the program again as the user or to report back; the task's own ACL to secure |
| (c) Users get Modify on the program folder | The setup grants it; the copier runs without elevation | Simplest | Any user, or anything running as a user, can replace the program's files for every user of the computer (and the program reads `FreeDentalConfig.xml` from there): a privilege-escalation path. Weaker than today |
| (d) Keep UAC | As today, fixed by F1 to F3 | No new part | An administrator at every workstation at every update |

**Decided: (a)** (owner, 2026-12-12, "Updater service (Recommended)"), as its own package (UPDATE-SVC) after this one; this package
fixes (d) so the update works now. The service's
security, which rests only on things an attacker who knows the design still cannot change:

- **It takes no input but "update" and "status".** No path, file, manifest or credential crosses the pipe. Its program folder is its own
  executable's folder. It reads the published release from the database itself, with the connection settings in that folder's
  `FreeDentalConfig.xml` (which only administrators may change) and the computer's credential (the client certificate or the
  `MachineSecret` password, both readable by LocalSystem); it never takes a credential on a command line.
- **It applies only a build that the startup rules would pull** (`ForkReleases.Decide` gives Pull for this computer): never a downgrade,
  never another product or runtime, every file checked against the published manifest's SHA-256 (the program part and, when the key
  differs, the runtime part), only the manifest's files written, only inside its own folder (`ReleaseManifest.VerifyFolder`, the copier's
  checks moved into a shared class).
- **Its own code does the copy.** It never runs a program from the download as SYSTEM (today the elevated copier is the download's own).
  It replaces its own executable last (renamed while running, the service restarted by the service manager).
- **The pipe** accepts connections from interactive users of the computer only (its security descriptor), one request at a time; the
  service impersonates the caller only to take the token it starts the program with, in the caller's session.
- **What it does not change, and what it would make worse:** whoever can write the release rows in the database can publish a build
  that every workstation installs. Today each install still needs an administrator's consent at UAC; the service removes that click, and
  the HL7 service and the updater's own runtime, both run as LocalSystem from files a release replaces, would let any program user get
  SYSTEM. The service therefore needs a signature a database writer cannot make: found on 2026-12-13 and written up, with the options,
  in [update-service.md](update-service.md) section 2; decided the same day: the office's release key and GitHub attestations (its
  section 3).

**The first update to the release with the service** still goes through the copier and UAC once per workstation (owner question 4,
decided): the elevated copier registers the service at the end of that update, one administrator prompt per computer, ever. The same
elevated step opens the log folder of section 7 to every user on computers installed before.

## 7. Logs a standard user can write

`Logger.GetDirectory` writes into `<program folder>\Logger` unless the My Documents switch (`_canUseMyDocsDir`) or `LoggerDirOverride` is
set; the error file of `ParseLogs` ("Errors - <time>.txt") goes into the program folder. Under `C:\Program Files` both fail for a standard
user, silently.

**Decided (owner, 2026-12-12, "One shared folder"): `C:\ProgramData\OpenPMS-Dental\Logger`**, one folder per computer that every user
may write. The lead had recommended `%LOCALAPPDATA%\OpenPMS-Dental\Logger` per user, for privacy (one user cannot read or change another's
logs) and because it needs no access list; the owner chose one folder for support.

- **Who opens it:** the setup on a new install or upgrade (`OpenLoggerFolder`: the local Users group gets Modify, inherited; nothing is
  changed through a junction or link), and on computers installed before, the elevated step that registers the updater service (UPDATE-SVC).
- **Until then** a user who cannot write there (Windows lets the first user create the folder; others then only read it) gets
  `%LOCALAPPDATA%\OpenPMS-Dental\Logger`: `Logger.ChooseComputerLogDirectory` tries the shared folder once per process with a probe file.
- The My Documents switch and `LoggerDirOverride` still win, the web branch (`web.config`) is unchanged, and ParseLogs' error file goes into
  the log folder (`GetDirectory("")`), no longer into the program folder.

## 8. How it composes with FORK-ROWS

[FORK-ROWS](fork-rows.md) section 4 moves the release rows (documentmisc types 100 to 103) into `forkreleasepart`. This package reads and
writes the published release only through `ForkReleases` and `DocumentMiscs` (`GetPublishedManifest`, `DownloadAndVerify`, `Publish`) and
adds no SQL on `documentmisc`; `UpdateCheck` and the periodic check read `ForkProgramVersion` through `ForkVersions`, which stays in
`preference` (FORK-ROWS section 5). FORK-ROWS then swaps the storage underneath without touching this package's code. A 0.1 to 0.3.1
workstation pulls the release that has F1 and F2 from `documentmisc`, which FORK-ROWS-1 still writes.

## 9. Tests

ReleaseFlowTests:

- `CopierCommandLineTests`: the program's argument list for a folder with and without a trailing backslash, with spaces, joined by
  `ProcessStartInfo` and split by `CommandLineToArgvW`, gives back exactly the list; the copier's `CopierArguments.Parse` accepts the 5- and
  9-argument forms, repairs the 0.1 to 0.3.1 line (the line of run a10, with a synthetic folder), and refuses a missing folder, a
  relative one, a destination without `OpenPmsDental.exe`, a source without a manifest and every other count, with the fixed-folder
  fallback gone (source scan).
- `CopierEndToEndTests` (`[DoNotParallelize]`, temp folders only): builds a release from a fake install with `ForkReleases.BuildRelease`,
  starts the real `UpdateFileCopier.exe` from the Debug output with the arguments `PrefL` makes (no kill, no restart, `__COMPAT_LAYER`
  set to RunAsInvoker for the test process only), and checks that the destination then holds the release's files and manifest. This is
  the test that was missing.
- `UpdateCheckTests`: `UpdateCheck.Evaluate` for each row of section 4.2 and each role, with and without build times, an unreadable and a
  foreign-runtime manifest, a Debug build; its texts say "Open PMS", never "Open Dental".
- `KillScopeTests`: the copier's source ends processes only through `KillProcessesInFolder` (source scan).
- `UpdateCheckIntervalTests`: the setting's default (30), 0 off, bounds; the check reads only `ForkProgramVersion`.
- Logger: `GetDirectory` gives the local app data folder by default, the override and My Documents still win, the web branch unchanged.

WindowChecksTests and UiRefreshTests: the redesigned FormUpdate on the grid at 100% and 150% in each state (a seam gives the form an
`UpdateCheckResult`); the removed designer controls leave the UiRefresh data files (`colour-literals.tsv`, `fit-*.tsv`, `grid-hand/14.tsv`)
through their tools; `AttributionTests` and `ReleaseFilesTests` keep the release version from `AboutBoxInfo`. NoHqTests: nothing new
reaches out. The launch check that needs a person: a real UAC prompt on a test PC (S3a-10 section 6), now passing.

## 10. Documents and build plan

- `docs/how-to/update-the-program.md`: what Help > Update shows, Update, publishing a new version from the update server, with
  screenshots; linked from the how-to index.
- [release-process.md](../develop/release-process.md): "Startup checks" (re-activation updates), "Publishing a release" (step 2 without
  "as an administrator", the window), "What the other workstations do" (no question at start, if answered so), the copier's argument
  list and its ending only the folder's processes, Tests.
- [db-connection-security.md](../admin/db-connection-security.md) section 0: the first start without "as an administrator".
- `docs/port-notes/UPDATE-CHECK.md`; this design in [docs/README.md](../README.md); the ui-organization row; the release notes' Next.

| Step | What | Where |
|---|---|---|
| 1 | F1, F2, F3 and their tests (CopierCommandLineTests, CopierEndToEndTests, KillScopeTests) | `PrefL`, `ForkReleases`, `UpdateFileCopier` |
| 2 | `UpdateCheck` and Help > Update; the dead controls out; its tests and the UiRefresh data | `OpenPmsDentalBusiness/Misc/ForkRelease`, `FormUpdate` |
| 3 | Section 5 as the owner answered: startup without the question, re-activation pulls, the periodic check, its alert and its setting in Update Setup | `PrefL`, `FormOpenDental`, `FormAlerts`/`AlertList`, `FormUpdateSetup`, the settings table |
| 4 | Section 7, the logs, and the setup's access list for them | `CodeBase/Utilities/Logger.cs`, `installer/OpenPmsDental.iss` |
| 5 | Documents, how-to, gallery (Help > Update and Update Setup, before and after at 100% and 150%) | as above |
| next | UPDATE-SVC (section 6), decided | its own design |

## 11. Questions for the owner

**Answered 2026-12-12** ([owner-questions.md](../decisions/owner-questions.md#update-check-2026-12-12)): 1 and 2 "Auto + alert
(Recommended)", 3 and 4 "Updater service (Recommended)", 5 "One shared folder" (against the recommendation). The questions as asked:

1. **At startup, update without asking?** Recommended: yes, a progress window only ("Updating this computer to 0.3.1…"); the other
   choice keeps today's OK/Cancel, where Cancel ends the program anyway.
2. **While the program is in use:** recommended: an alert in Alerts (n) when a newer build is published, checked every 30 minutes (a
   setting), and the update itself when the computer becomes active again after being idle. Other choices: the alert only; or update
   automatically even while in use (open work would be lost).
3. **Updating without an administrator:** recommended (a), the updater service, as its own package after this one. Others: (b) a
   scheduled task, (c) Users may modify the program folder (weaker), (d) keep UAC at every update.
4. **(With (a)) how the service reaches each workstation:** recommended: the copier registers it during that one update (UAC once,
   which that update needs anyway); the other choice is running the new setup once on each workstation.
5. **Where the logs go:** recommended `%LOCALAPPDATA%\OpenPMS-Dental\Logger`, per user; the other choice is one folder per computer under
   `%ProgramData%` that the setup opens to every user.
