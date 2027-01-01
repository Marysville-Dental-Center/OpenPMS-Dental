# Setting up a development computer

From an empty Windows 11 to a build and a test run, for every account of the computer. What each tool is for and which versions the build needs is in [building.md](building.md); this page is the order, and what went wrong when a computer was set up this way (2026-12-29).

Run the installers in a PowerShell window that was started **as administrator**: one confirmation for all of them, and each tool lands in `Program Files` and in the computer's `PATH`. Open a new window afterwards; an open one keeps its old `PATH`.

## 1. Tools

```powershell
winget install --id Git.Git --exact --source winget --scope machine --silent
winget install --id GitHub.cli --exact --source winget --scope machine --silent
winget install --id Microsoft.DotNet.SDK.10 --version 10.0.115 --exact --source winget --silent
winget install --id Python.Python.3.12 --exact --source winget --silent --scope machine
& "$env:ProgramFiles\Python312\python.exe" -m pip install --no-user pyyaml
```

PyYAML is for `tools/api-client/generate_api_client.py`; the other Python tools need nothing.

Then the Build Tools, with [the command of building.md](building.md#prerequisites). With `--quiet` in place of `--passive` it shows no window.

- **Look whether a tool is there, not at what its installer says.** winget updates itself now and then. While it does, it ends at once with a success and has installed nothing: run it again. `git --version`, `gh --version`, `dotnet --list-sdks`, `python --version`, and `MSBuild.exe` in the folder that building.md names.
- **Two .NET SDKs are right.** The Build Tools bring a newer one. `dotnet --version` says 11.0 anywhere else and 10.0.115 inside the repository, where `global.json` pins it.
- Restart Windows once at the end.

## 2. MariaDB 10.11, for this computer only

The tests need it on `127.0.0.1:3306` with the user `root` and a blank password, so nobody else on the network may reach it. Take the MSI from [mariadb.org](https://mariadb.org/download/), compare its SHA-256 with the one of the download page, and install it with its network off:

```powershell
msiexec /i mariadb-10.11.20-winx64.msi /qn /norestart SERVICENAME=MariaDB PORT=3306 SKIPNETWORKING=1
```

Then, in `my.ini` of its data folder, take the lines `skip-networking`, `named-pipe` and `socket` out of `[mysqld]` and `[client]`, put these into `[mysqld]`, and start the service again:

```ini
bind-address=127.0.0.1
port=3306
sql_mode=
default-storage-engine=MyISAM
max_allowed_packet=40M
table_open_cache=12000
table_definition_cache=20000
max_connections=600
```

The last three are for the tests. MariaDB allows 151 connections; a complete run and the comparisons with a trial service want more ("Too many connections"). The two caches: each test has databases of its own with some 400 tables, and with MariaDB's default of 2,000 open tables two or three runs at once open the same tables again and again, five to twenty times slower. `SHOW GLOBAL STATUS LIKE 'Opened_tables'` tells: it should hardly rise during a run. Not higher than half of `SELECT @@open_files_limit` less some thousands: the tables are MyISAM, each open one is two files, and at the limit tests fail with "Too many open files".

The installer also makes a rule in the Windows firewall that lets others in. It isn't needed; switch it off, so that it does no harm if `bind-address` is ever lost:

```powershell
Get-NetFirewallRule -DisplayName 'MariaDB 10.11 (x64)' | Disable-NetFirewallRule
```

Made-up data only, always. From Git Bash, `mariadb.exe` needs `--protocol=tcp`.

## 3. The source and its packages

```powershell
git clone --recurse-submodules <repository address>
```

A build downloads nothing: it takes its packages from [the offline package folder](building.md#prerequisites). On a new computer that folder is empty. Fill it once, and again after a change of packages, with exactly the packages that the lock files pin, as the release workflow does. In PowerShell at the repository root:

```powershell
. .\tools\Initialize-BuildEnvironment.ps1
$offline = "$PWD\.git\od-tools\nuget-packages"
New-Item -ItemType Directory -Force $offline
$env:OPMS_NUGET_OFFLINE = $offline
Initialize-BuildEnvironment -RepoRoot $PWD.Path
$msbuild = Get-BuildToolPath -Tool MSBuild
& $msbuild OpenDental.Local.slnf /t:Restore /p:RestoreLockedMode=true "/p:RestoreSources=https://api.nuget.org/v3/index.json" "/p:RestorePackagesPath=$offline" /p:NuGetAudit=false /p:Configuration=Debug /p:Platform=x64 /m:4 /nodeReuse:false
```

It gets about 80 packages, 1.2 GB. In that place inside the git folder, `Initialize-BuildEnvironment` finds them by itself, whoever builds, and for every worktree of the clone. Then [build](building.md#build), and run a first suite ([testing.md](testing.md)):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-tests.ps1 -Mode Targeted -Include ProjectFileTests -Platform x64
```

**A second worktree** has no submodules of its own yet, and stops with "The upstream source is missing" until it gets them:

```powershell
git worktree add ..\OpenPMS-Dental-2 -b <a local branch>
git -C ..\OpenPMS-Dental-2 submodule update --init
```

## 4. What else to know

- **A screen at 125% or 150%** is a good thing to have: some faults show only there. The tests themselves run as at 100% ([testing.md](testing.md#how-they-run)); one that is started another way can fail where it measures a text.
- **16 GB of memory** are enough for the program. With the API's service in WSL beside it they are tight: WSL takes up to half of them. Build one thing at a time, and don't build while a large test run is going.
- **Tests that watch the time** (the schedule's in `OpenPmsApiTests`) can fail while the computer is busy. Repeat such a test alone before it counts ([red-tests.md](red-tests.md)).
- **One test is red on a new computer:** `SourceArchive_CarriesTheSourceOfTheSetupsTwainDsm` (`ReleaseFlowTests`) wants the source of the setup's TWAIN DSM, `twain-dsm-2.5.1.zip`, which only a release needs. Its message says where it belongs.
- **Line ends:** most C# files are CRLF with a byte order mark, a few have both kinds. `sed -i` of Git Bash takes the CR away, without a word. Change such files with an editor or a script that works on bytes, and look at `git diff --stat` before a commit.
- **Windows and MariaDB's names:** a database server on Linux tells upper and lower case of table names apart, the one on Windows doesn't. A query that works here can fail there; `SqlTableCaseTests` finds it.
