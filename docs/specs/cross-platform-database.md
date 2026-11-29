# The database code on any operating system

Owner decision of 2026-11-28 ([owner-questions.md](../decisions/owner-questions.md), "on where the database code runs"): "For SQL, it
shouldn't be window or Linux. It's just talking to Maria. Should work anywhere." Asked how, the owner chose a cross-platform database
library: the schema, the database upgrade, the new-database generator and the database tests move into plain .NET 10 libraries
(`net10.0`: no Windows Desktop runtime, no Windows Forms, WPF or GDI+), which build and run on Linux, Windows or any system with MariaDB
10.11, and the Windows program keeps calling them.

Status: design, not built. Section 2 is measured on 2026-11-28 (how, in 2.1); sections 3 to 9 are the plan; section 10 holds the questions
for the owner. Packages XDB-1 to XDB-7 (section 8) implement it, each with its own port note.

## Contents

1. What moves and what does not
2. Facts, measured
3. The target layout
4. How each blocker is resolved
5. The program's behaviour stays the same
6. Packages, lock files and runtime identifiers
7. Running the database tests on Linux
8. The steps, with sizes
9. What can break, and how it is checked
10. Questions for the owner

## 1. What moves and what does not

Moves into `net10.0` libraries, called by the Windows program exactly as today:

- **The data access layer:** the connection and its security rule (`DataConnectionBase`), `Db`, `DataCore`, `DbHelper`,
  `LargeTableHelper`, `PIn`/`POut`, the Crud framework attributes and the types the upgrade reads and writes.
- **The schema and the upgrade:** Open Dental's frozen convert chain to 24.3.63 (`ConvertDatabases*.cs`), adoption, the fork migration
  runner and every step (`OpenPmsDentalBusiness/Misc/ForkMigrations`), the version markers and guard, `SchemaVerifier` and `SchemaSnapshot`.
- **The new-database generator:** `tools/DevDbTool`'s create, upgrade, verify and `--export-init-sql` (`DevDatabase`, `SchemaCheck`,
  `InitSqlExport`, `InitSqlScrub`, `InitSqlWriter`) and the default rows it writes; `tools/New-InitSql.ps1` gets a portable twin.
- **The database tests:** `ForkMigrationTests`, `InitSqlTests`, and the parts of other suites that only talk to MariaDB (their scratch
  database helpers); section 2.6 measures why the rest of those suites cannot move yet.

Does not move: everything with a window, a picture or a printer; the business logic of the program's modules (patients, appointments,
claims), which the upgrade does not need (section 2.4); the Middle Tier server; the release build and setup, which stay Windows-only.

## 2. Facts, measured

### 2.1 How this was measured

On a Linux development machine (Ubuntu 26.04, the distribution's .NET SDK 10.0.115, the version `global.json` pins, with no Windows
Desktop runtime; MariaDB 11.8 on its Unix socket), in a clean copy of `main` (`git archive` plus the `third-party/` submodules):

- **Restore and build:** `dotnet restore` and `dotnet build` with `-p:EnableWindowsTargeting=true` and `OPMS_NUGET_OFFLINE` set, in locked
  mode, from the offline folder only.
- **Compiled as plain `net10.0`:** a scratch Roslyn tool compiled each library from the compiler inputs the build records
  (`obj\...\*.compile-inputs.txt`, `Directory.Build.targets`), with the Windows Desktop reference assemblies left out, and counted the
  errors per file.
- **Reachability:** a second scratch tool built the same compilations and walked, from the roots (the convert chain and the fork
  migration steps; DevDbTool; the two database test assemblies), every method, property, field, constructor, static initializer,
  override and interface implementation the code can reach, and recorded every use of a Windows Desktop assembly (Windows Forms, WPF,
  `System.Drawing.Common`), of a Windows-only package and of an API marked `[SupportedOSPlatform("windows")]`. The Middle Tier's dispatch
  (`Meth`, `RemotingClient`) is counted as a boundary throughout: the upgrade only runs on a direct connection. Members reached only
  through reflection were added as roots (the `ToX_Y_Z` methods, the step classes). The tool over-approximates (every override of a
  reached virtual member counts), so its counts are an upper bound.
- **A run:** a scratch `net10.0` program loaded the Windows-built assemblies (`OpenPmsDentalBusiness.dll` and the rest, unchanged) and ran
  DevDbTool's generator sequence against MariaDB 11.8 on Linux, to find what fails at run time. It created and dropped its own scratch
  databases.

The scratch tools are not part of the repository; the compiler itself is the check once the code has moved (section 9).

### 2.2 The projects today

- Every SDK-style project targets `net10.0-windows` (`ODTargetFramework`, `Directory.Build.props`); `CodeBase` and `OpenPmsDentalBusiness`
  set `UseWindowsForms` and `UseWPF`, `DevDbTool`, `ForkMigrationTests` and `InitSqlTests` set `UseWindowsForms`.
  `DataConnectionBase` sets neither but gets Windows Desktop through its reference to `CodeBase`.
- Every exe and test project gets the runtime identifier `win-x64`; every exe is self-contained, every test project framework-dependent
  (`Directory.Build.Net.props`). Only a project whose framework is `ODTargetFramework` gets any of `Directory.Build.Net.props`.
- References: 139 projects reference `DataConnectionBase`, 147 `CodeBase`, 137 `OpenPmsDentalBusiness`. Test projects do not see
  transitive project references (`DisableTransitiveProjectReferences`, `tests/Directory.Build.props`).
- Sizes: `OpenPmsDentalBusiness` 2,077 files and 700,755 lines; `CodeBase` 127 files, 28,847 lines; `DataConnectionBase` 16 files,
  5,092 lines. The convert chain is 62,821 lines in 9 files; the fork migrations 6,301 lines in 34 files.

### 2.3 The toolchain on Linux

| What | Result |
|---|---|
| Offline folder as found | 46 package ids, filled by an interrupted `dotnet restore --packages`: 5 of them (`microsoft.netcore.app.runtime.win-x64`, `.host.win-x64`, `microsoft.aspnetcore.app.runtime.win-x64`, `microsoft.windowsdesktop.app.runtime.win-x64`, `mimekit`) held only a temporary file and no `.nupkg`, so NuGet reported "No packages exist with this id" (NU1101) |
| Offline folder refilled | A locked restore of `OpenDental.Local.slnf` with a temporary `nuget.config` naming nuget.org, `--packages` the offline folder: 78 ids, 1.3 GB, in global-packages layout, which NuGet reads as a local feed. Then a locked restore from the offline folder alone, with an empty `NUGET_PACKAGES`, passes. The repository's `nuget.config` is unchanged |
| Locked restore of the solution filter | 14 of 169 projects restore. 108 fail: `System.CodeDom`, `System.Diagnostics.EventLog`, `System.Configuration.ConfigurationManager`, `System.DirectoryServices` and `System.Security.Cryptography.Pkcs` are not pruned (NU1101 and a NuGet `KeyNotFoundException`), and 100 more fail NU1004 because a project they reference fails |
| Why | On Windows the SDK prunes those packages because the Windows Desktop framework provides them, reading `data/PackageOverrides.txt` of `Microsoft.WindowsDesktop.App.Ref` in its `packs` folder. On Linux that pack is not in the SDK's `packs` folder (it is downloaded into the package cache instead), and the SDK says "Failed to load prune package data for WindowsDesktop from targeting packs"; its fallback list prunes them only up to 9.0 |
| With the pack's data found | Setting `PrunePackageTargetingPackRoots` to a folder holding the SDK's packs plus `Microsoft.WindowsDesktop.App.Ref/10.0.15` (from the offline folder, under its properly cased name; a lower-case folder is not found on a case-sensitive file system): 166 of 169 projects restore in locked mode, with every lock file unchanged |
| The other 3 | `tests/TopazStandIn` (`net48`): on Linux the SDK adds `Microsoft.NETFramework.ReferenceAssemblies`, which its lock file does not list (NU1004); `BINBTests` and `Helper32Tests` reference it |
| Build, as `net10.0-windows` | `CodeBase` builds in 8 s, 0 errors. `ForkMigrationTests` with everything it references (including `OpenPmsDentalBusiness`, PDFsharp and the XML serializer generator) builds in 78 s, 0 errors, once 4 resource references whose case differs from the file's name are corrected (MSB3103: `OpenPmsDentalBusiness/Properties/Resources.resx` names `resources\claimforms\claimformada 2019.xml` for `Resources/ClaimForms/ClaimFormADA 2019.xml`; the others are in `OpenPmsDental` and `UnitTests`). `DevDbTool` and `InitSqlTests` build, 0 errors; `DevDbTool`'s output is a self-contained `win-x64` folder (`DevDbTool.exe`, `coreclr.dll`) |
| Run | `dotnet test` of `ForkMigrationTests`: "Test Run Aborted": the test host's `runtimeconfig.json` requires `Microsoft.WindowsDesktop.App`, which does not exist for Linux |
| A new `net10.0` project | A scratch library and test project under the repository's settings: `PlatformTarget` is `x86` (from `Directory.Build.props`; `Directory.Build.Net.props` sets x64 only for `net10.0-windows`), so the test host asks for an x86 .NET and the run aborts. With `PlatformTarget` `AnyCPU` the test passes on Linux; both lock files have one target, `net10.0`, and no runtime section |
| The whole solution filter | Not built on Linux: `Direct2dWrapper.vcxproj` cannot be built by `dotnet` (as on Windows), and the self-contained outputs need more space than the scratch disk had |

### 2.4 What the upgrade, the generator and the database tests reach

The reachability tool (2.1), with the Middle Tier's dispatch as a boundary:

| Roots | Business types reached (of 4,269) | Files and lines reached |
|---|---|---|
| The upgrade: convert chain, adoption, fork migration runner and steps | 809 | 498 business files (200,210 lines), 52 `CodeBase` files, 11 `DataConnectionBase` files |
| The generator: all of `DevDbTool` | 913 | 528 business files (221,850 lines) |
| `ForkMigrationTests` | 992 | 572 business files |
| `InitSqlTests` | 851 | 512 business files |

The upgrade reaches that much through a few entry points into the rest of the business layer. Counted as the number of reached members
first reached through each:

| Entry point | Members | Called from |
|---|---|---|
| `Lans.g` (the translation cache, and through it the cache framework) | 3,018 | `InvokeConvertMethods`, for the text of a failure |
| `MsgBoxCopyPaste` (a window) | 757 | `To6_0_1` |
| `SecurityLogs.MakeLogEntry` | 485 | `Adoption.Run` |
| `Appointments.Update`, `Procedures.GetProcsMultApts`, `ProcedureCodes.GetProcCodeFromDb` | 184, 83, 42 | `To7_4_7` |
| `PrefC.GetRaw` and the preference cache | 75 (3,522 once the others are cut) | `To5_0_0` and 14 more reads in steps for 4.x and 5.x databases |
| `DataCore`, `Db`, `LargeTableHelper` | 144, 125, 98 | everywhere |

With 11 types treated as services the upgrade calls (`Meth`, `RemotingClient`, `Lans`, `SecurityLogs`, `MsgBoxCopyPaste`, `Appointments`,
`Procedures`, `ProcedureCodes`, `PrefC`, `Prefs`, `Cache`; it uses 62 of their members), the upgrade's own code is **220 business types in
115 files** (106,997 lines, most of it the convert chain), **25 `CodeBase` files** (6,927 lines) and **8 `DataConnectionBase` files**.
Everything else it touches directly is 401 symbols of 91 types, nearly all enumerations (`PrefName`, `EnumPermType`, `CodeGroup`, ...) and
fields of table types (`Appointment`, `ClaimProc`, `Procedure`, `SecurityLog`).

The generator needs, beyond the upgrade: `AutoCodes.SetToDefault`, `ProcButtons.SetToDefault` (which draws the default buttons'
pictures with GDI+: `UiIcons.GetProcButtonPicture`), `ProcedureCodes.ResetApptProcsQuickAdd`, `UpdateHistories.Insert`,
`Userods.GetUserByNameNoCache`, `Cache.Refresh`; `--with-sample-data` (`SampleData`) uses `Patients`, `Providers`, `Operatories`,
`Schedules` and `Appointments`. The schema check (`SchemaCheck`) and two database tests (`ReferenceSnapshotTests`, `CrudRoundTripTests`)
read every table type by reflection (`typeof(TableBase).Assembly.GetTypes()`); the table types with the Crud classes reach 1,739
business types (1,187 files), because about 30 table types have logic that calls the business layer (`Benefit.CompareTo`,
`RequiredField.RefreshConditions`, `BugSubmission.GetDbInfoJSON`, ...) and every Crud class calls `ReplicationServers` and `Prefs`.

### 2.5 Compiled as plain net10.0

With the Windows Desktop reference assemblies left out:

| Project | Files with errors | Errors | What fails |
|---|---|---|---|
| `ODCrypt`, `PasswordVaultWrapper` | 0 | 0 | |
| `DataConnectionBase` | 2 of 18 | 6 | `SIn.Bitmap` and `SOut.Bitmap` (`System.Drawing.Bitmap`) |
| `DataConnectionBase` without `CodeBase` | 9 of 18 | 119 | it needs 18 `CodeBase` files, found by compiling it with more of them until nothing else is missing (stopping at `UI/`, `Controls/`, `Progress/` and the dialogs): `ODException`, `ODThread`, `ODEvent`, `ODNumberText` (two files), `ProgramNames`, `ODBuild`, `ODCancellation`, `ODPrimitiveExtensions`, `DateTime_`, `Logger`, `LoggerOld`, `ODFileUtils`, `MiscUtils`, `Secrets`, `SecretBox`, `HmacSha256`, `MachineSecret` |
| `OpenPmsDentalStorage` | 1 of 16 | 4 | `ProtectedData` (Sftp) |
| `CodeBase` | 60 of 130 | 1,776 | `UI/` (29 files), `Progress/` (9), `Controls/` (5), 16 utilities. Of the 18 files `DataConnectionBase` needs, 5 fail, each on a few lines: `MachineSecret` (DPAPI), `MiscUtils` (a `MessageBox`), `ODThread` (one method that takes a `Control`), `LoggerOld` (`MsgBoxCopyPaste`, `MessageBox`), `ODFileUtils` (image encoders, `Application`). The upgrade also needs `ODEnvironment` (`SystemInformation`, B4) |
| `OpenPmsDentalBusiness` | 144 of 2,080 | 3,264 | `UI/` grids and signature boxes, sheet drawing, imaging, e-claim documents, 32 files of `Data Interface` (a picture or a dialog each) |

### 2.6 The other database suites

78 test projects open a database. 44 of them neither name a Windows Forms, WPF or GDI+ type nor reference the program or a UI library.
For 33 of those (the ones that reference no other project than `CodeBase`, `DataConnectionBase`, `ODCrypt`, `OpenPmsDentalStorage` and the
business library) the reachability tool measured, from each suite's own code, the business types it reaches and how many of them lie
beyond the upgrade's own 220 (table below). Every one of them calls the business layer itself (`Patients.Insert`, `Cache.Refresh`, the
caches, the Crud classes): from 36 to 889 types beyond the library, 616 for the median suite; every one reaches at least one member that
uses Windows Desktop through the business code it calls, and 14 of them about 286 (the `MsgBoxCopyPaste` and UI-theme path of 2.4). So what can move with this
design is their scratch-database helpers, not the suites (question Q5). `RegistryTests` (102 types, 36 beyond) is the one close to
the library. Of the other 11, `ForkMigrationTests` is measured in 2.4, and 10 reference more projects (`UnitTestsCore`, `RdlEngine`,
`OpenPmsDentalDbSettings`, the Middle Tier server) and were not measured.

#### 2.6.1 Per suite

| Suite | Business types reached | Beyond the upgrade's own 220 | Reached members that use Windows Desktop | Note |
|---|---|---|---|---|
| `AccountingTests` | 648 | 585 | 5 |  |
| `BACCTTests` | 1,113 | 889 | 286 |  |
| `BAUDITTests` | 1,015 | 800 | 290 |  |
| `BEFTests` | 885 | 670 | 286 |  |
| `BTIMETests` | 651 | 583 | 5 | 2 compile errors in the measured copy (a reference it was not given), so its counts are a lower bound |
| `BWIKITests` | 677 | 616 | 287 |  |
| `ChartLetterTests` | 928 | 717 | 287 |  |
| `EFormTests` | 1,074 | 860 | 286 |  |
| `FeeTests` | 1,040 | 818 | 286 |  |
| `GroupNoteTests` | 889 | 670 | 292 |  |
| `M201Tests` | 880 | 636 | 6 |  |
| `M202Tests` | 825 | 614 | 6 |  |
| `M2ADJTests` | 680 | 605 | 6 |  |
| `M2APPTTests` | 850 | 636 | 288 |  |
| `M2AUDITTests` | 964 | 752 | 288 |  |
| `M2CARRIERTests` | 953 | 734 | 286 | 3 compile errors in the measured copy (a reference it was not given), so its counts are a lower bound |
| `M2DUNTests` | 898 | 688 | 291 |  |
| `M2MEDTests` | 693 | 624 | 6 |  |
| `M2SHELLTests` | 677 | 605 | 6 |  |
| `M2UDSTests` | 780 | 576 | 5 |  |
| `P262BillingTests` | 909 | 697 | 291 | 5 compile errors in the measured copy (a reference it was not given), so its counts are a lower bound |
| `P262GlidewellTests` | 740 | 657 | 6 | 5 compile errors in the measured copy (a reference it was not given), so its counts are a lower bound |
| `P262LinksTests` | 712 | 611 | 5 | 5 compile errors in the measured copy (a reference it was not given), so its counts are a lower bound |
| `P262ReportsTests` | 786 | 593 | 5 |  |
| `P262SchemaTests` | 843 | 607 | 6 |  |
| `QueryMonitorTests` | 632 | 578 | 5 |  |
| `RegistryTests` | 102 | 36 | 1 |  |
| `SignatureTests` | 647 | 584 | 10 |  |
| `SshHostKeyTests` | 701 | 592 | 8 | 166 compile errors in the measured copy (a reference it was not given), so its counts are a lower bound |
| `StatementTests` | 898 | 686 | 286 |  |
| `SWMAPTests` | 829 | 593 | 7 |  |
| `TaskCategoryTests` | 677 | 604 | 6 |  |
| `VBRIDGE2Tests` | 682 | 612 | 5 | 6 compile errors in the measured copy (a reference it was not given), so its counts are a lower bound |

### 2.7 Running the Windows-built code on Linux

The scratch program of 2.1 loaded the unchanged Windows-built assemblies on Linux:

| Step | Result |
|---|---|
| `ODInitialize.Initialize()` (DevDbTool's first call) | `FileNotFoundException`: System.Windows.Forms (`DateTimeOD.NormalizeApplicationShortDateFormat`) |
| Connect over the Unix socket | Refused by the connection rule: "a TCP connection (Protocol=Socket; UnixSocket is allowed only on this computer)": `DbConnectionSecurity.IsLoopbackConnectorServer` does not count a socket path as this computer. The probe let its own strings pass to continue |
| Load the 21.1.9 seed (`UnitTests/Resources/dump.txt`) | Loaded |
| The convert chain from 21.1.9 | Fails at once: the daisy chain calls `To6_0_1`, whose code names `MsgBoxCopyPaste`, so the JIT cannot compile it (`FileNotFoundException`: System.Windows.Forms), although for this database that block never runs. A method that names a Windows Forms type cannot run on Linux at all, whichever branch is taken |
| Load `db/init/new-database.sql` (531 statements) | Loaded on MariaDB 11.8 |
| `ForkMigrationRunner.GetSteps()` | `ReflectionTypeLoadException`: it reads every type of `OpenPmsDentalBusiness.dll`, and 22 of its 7,517 types do not load without Windows Desktop. `ForkVersionGuard` and `SchemaCheck` fail the same way |
| The runner with the 39 steps found among the loadable types | 1 step run (2026112801, the OpenPMS API permission grants, which `main`'s `new-database.sql` does not have yet), 38 skipped |
| `InitSqlWriter` on that database | 462 tables, 5,589 rows. Compared with `db/init/new-database.sql`: identical but for exactly what step 2026112801 changes (the schema level in the header and the markers, the applied-steps list, 4 `grouppermission` rows). Line endings LF in both |

The run shows that the SQL, the step runner and the writer already behave the same on Linux and MariaDB 11.8; what stops them is code
that names a Windows type (JIT), reflection over the whole business assembly, the connection rule, and the program's start-up call.

### 2.8 MariaDB on the Linux machine

MariaDB 11.8 (the distribution's), not 10.11: `sql_mode` blank and `default-storage-engine=MyISAM` as the tests need,
`lower_case_table_names=0` (MariaDB on Windows has 1: table names in SQL must match the stored case exactly), server collation
`utf8mb4_unicode_ci`, the developer's account authenticated by `unix_socket` (no password, socket only). The tests' helpers hard-code
`127.0.0.1:3306`, `root`, blank password (124 test files).

### 2.9 The blockers

| # | Blocker | Where | Kind |
|---|---|---|---|
| B1 | `To6_0_1` shows `MsgBoxCopyPaste`, a window, and its JIT fails on Linux | convert chain | code: UI in the upgrade |
| B2 | `MiscUtils.Decrypt` can show a `MessageBox`; `To22_3_22` calls it (silently, but the method cannot be compiled without Windows Forms) | `CodeBase` | code: UI in a utility |
| B3 | Verbose logging of the convert chain: `Logger` → `ODFileUtils.GetProgramDirectory` → `Application.StartupPath` | `CodeBase` | code |
| B4 | `Adoption.Run` names the computer with `Security.GetComplexComputerName` → `ODEnvironment.MachineName` (`SystemInformation`, the registry) | business, `CodeBase` | code |
| B5 | `OfficeCaServerVerifier.NativeChain` builds the office-CA chain with Windows' `crypt32` (P/Invoke, a Windows-only X509 API) | `DataConnectionBase` | code: security check |
| B6 | `SIn.Bitmap`, `SOut.Bitmap` (`System.Drawing`) | `DataConnectionBase` | code: file-level compile |
| B7 | `DataConnectionBase` references `CodeBase` (Windows Desktop); it needs 18 `CodeBase` files, 5 of them with a Windows line | both | layering |
| B8 | The upgrade calls 11 business-layer types (2.4): the preference and translation caches, the security log, the Middle Tier switch, three module classes in `To7_4_7` | business | layering |
| B9 | `GetSteps`, `ForkTables`, `SchemaCheck` and two tests reflect over the whole business assembly (`ForkMigrationHandOff` does too, but already tolerates types that do not load) | upgrade, generator, tests | code |
| B10 | `ODInitialize.Initialize` calls Windows Forms | `CodeBase`, DevDbTool | code |
| B11 | The connection rule refuses a Unix socket | `DataConnectionBase` | security rule (Q1) |
| B12 | Default procedure-button pictures are drawn with GDI+ for the new-database file | generator | code: output depends on GDI+ |
| B13 | `SchemaCheck` and two tests need every table type and Crud class (1,187-file closure) | generator, tests | layering |
| B14 | `DevDbTool`'s sample data uses the module classes | generator | layering |
| P1 | Every project is `net10.0-windows`; the three tools and test projects set `UseWindowsForms` | build | settings |
| P2 | `win-x64` runtime identifier, self-contained `DevDbTool`, test host that needs Windows Desktop | build | settings |
| P3 | A `net10.0` project inherits `PlatformTarget` x86 | build | settings |
| P4 | Restore on Linux: the Windows Desktop prune data is not found (108 of 169 projects fail) | build | toolchain |
| P5 | `TopazStandIn` (`net48`) cannot restore in locked mode on Linux | build | toolchain |
| P6 | 4 resource references differ in case from the file | build | file names |
| T1 | 124 test files hard-code the server, user and password | tests | settings |
| T2 | MariaDB differences on Linux: `lower_case_table_names`, socket authentication, the server version | tests | environment (Q4) |
| T3 | ICU on Linux, NLS on Windows (`System.Globalization.UseNls` is ignored off Windows) | tests | environment |
| T4 | `InitSqlRegenerationTests` starts `tools\DevDbTool\bin\Debug\DevDbTool.exe` | tests | path |

24 blockers: 14 in code or layering (B1 to B14), 6 in the build (P1 to P6), 4 in the tests (T1 to T4). The biggest are B8 (the upgrade's
calls into the business layer), B13 (the table types for the schema check), B7 (the layering of `CodeBase` under `DataConnectionBase`)
and P4 (restore on Linux).

## 3. The target layout

```
DataConnectionBase      net10.0   the connection, the connection rule, SIn/SOut, and the portable CodeBase utilities it uses
OpenPmsDentalDatabase   net10.0   NEW: Db/DataCore/DbHelper/LargeTableHelper, PIn/POut, the Crud framework attributes, the enumerations
                                  and table types the upgrade uses, the convert chain, adoption, the fork migrations and markers, the
                                  schema verifier and snapshot, the schema check, the init-SQL scrub and writer, the default rows of a
                                  new database, and the service interfaces of section 4 with their portable defaults
CodeBase                net10.0-windows   references DataConnectionBase (today the reverse); keeps the UI and the Windows halves
OpenPmsDentalBusiness   net10.0-windows   references OpenPmsDentalDatabase; implements the Windows services; type forwarders
OpenPmsDental (program) net10.0-windows   unchanged entry points; passes the Windows services to the upgrade and adoption
DevDbTool               net10.0   create, upgrade, verify, --export-init-sql (framework-dependent, Q3)
DevDbSampleData         net10.0-windows   NEW, small: --with-sample-data, which needs the module classes (B14)
ForkMigrationTests      net10.0   the migration, adoption, snapshot and init-file tests
InitSqlTests            net10.0   the new-database file tests
ForkMigrationBusinessTests  net10.0-windows   NEW: the few database tests that need the business layer (PortalEmailKeptDbTests,
                                  CrudRoundTripTests, the Crud read of Fresh243MigrationTests and the business
                                  checks of InitSqlDatabaseTests)
```

- **Namespaces and type names stay.** A moved type keeps its namespace (`CodeBase`, `DataConnectionBase`, `OpenPmsDentalBusiness`,
  `OpenPmsDentalBusiness.ForkMigrations`) and name, so callers compile unchanged. A class with a Windows part is split: the portable half
  gets a new name in the library, the Windows half keeps the old name and signatures and calls the portable half (two classes of one full
  name in two referenced assemblies would not compile, CS0433).
- **Why `DataConnectionBase` stays an assembly:** 139 projects reference it; retargeting it in place changes none of them. The portable
  `CodeBase` utilities move into it (namespace `CodeBase`) because it is the lowest layer that needs them.
- **One new assembly, not several:** `OpenPmsDentalDatabase.dll` is one more file for the release (Build-Release, the release file list
  and manifest tests); the name says what it holds.
- **Compatibility version:** `OpenPmsDentalDatabase` carries the business library's `AssemblyVersion` (24.3.63.0) from
  `SharedAssemblyInfo.cs`, because the version checks read it from types that move (`DtoProcessor` reads `typeof(Db).Assembly`).
- **Type forwarders:** for every public type that leaves `OpenPmsDentalBusiness` or `CodeBase`, the old assembly declares
  `[assembly: TypeForwardedTo(typeof(T))]`. The Middle Tier finds types by "namespace equals assembly" (`DtoObject`,
  `DataTransferObject`, `DtoProcessor`: `Type.GetType("OpenPmsDentalBusiness.PrefName,OpenPmsDentalBusiness")`); a forwarder keeps that
  working for a moved enumeration or table type, and a test checks every one.

## 4. How each blocker is resolved

The rule for every blocker: move what is portable as it is; put a Windows-only call behind a small interface that the program implements
and passes in; never change what the program does.

| # | Resolution |
|---|---|
| B1 | `To6_0_1`'s window becomes `IUpgradeNotices.ShowNotice(text)`, an interface the convert chain takes in `InvokeConvertMethods(UpgradeServices)`. The program passes an implementation that shows `MsgBoxCopyPaste` with `TopMost` and `ShowDialog`, as today; the portable default writes the text to the log and to `ODEvent` (DevDbTool prints it). The notice's text does not change |
| B2 | The decryption moves into the library as a new portable class (`CodeBase.LegacyTextCrypt.TryDecrypt`), unchanged, with no dialog; `CodeBase.MiscUtils.Decrypt` keeps its signature and its `MessageBox` and calls it; `To22_3_22` calls the portable one. The fixed key stays as it is: the move adds no obscurity, and removing it is the security rule's own work |
| B3 | The portable `Logger` takes its folder from `AppContext.BaseDirectory` (without the trailing separator); a Windows test checks that this equals `Application.StartupPath` for the program's folder, so the log goes where it goes today. `LoggerOld`'s dialogs stay in `CodeBase` |
| B4 | `IComputerName` (the name a security-log row records). The program passes `Security.GetComplexComputerName`; the portable default is `Environment.MachineName` |
| B5 | The office-CA check of a server over the network (`OfficeCaServerVerifier`) builds its chain with Windows' own engine (`crypt32`, P/Invoke). It stays as it is on Windows; on any other system it refuses with a clear message ("verifying a database server against the office CA needs Windows") until a portable check (.NET's `X509Chain` with a custom root store) has its own design and security review. A connection to this computer needs no check, so the Linux tests are not affected. `CA1416` is an error in portable projects, so no unguarded Windows-only call can come back |
| B6 | `SIn.Bitmap` and `SOut.Bitmap` move to a `CodeBase` class (`SInImage`, `SOutImage`), with their 14 callers |
| B7 | The 18 `CodeBase` files `DataConnectionBase` needs move into it; the 5 with a Windows line are split as in section 3 (`ODThread.RegisterForUnhandledExceptions`, which takes a `Control`, stays in `CodeBase`; `MachineSecret` keeps DPAPI, which compiles on `net10.0` from the `System.Security.Cryptography.ProtectedData` package and throws a clear "Windows only" error elsewhere; the Linux tests use no stored password). `CodeBase` then references `DataConnectionBase` |
| B8 | `Meth`/`RemotingClient`: the library's `DataCore` forwards to the Middle Tier through an `IRemoteDataCore` that the business layer registers when it becomes a Middle Tier client, replacing the static role check it reads today; the upgrade, the fork migration runner and adoption refuse a Middle Tier connection, as now (`ClassConvertDatabase`, `ForkMigrationRunner.Run`, `Adoption.Preflight`). `Lans.g`: `ITranslator`, the program passes `Lans.g`, the default returns the English text. `PrefC`/`Prefs`: the library gets `PreferenceStore` (reads and writes the `preference` table, `UpdateStringNoCache` as today); the steps for 4.x and 5.x databases read through `IPreferenceReader`, which the program fills from `PrefC` (so its cached values, as today) and the portable default from one snapshot taken when the chain starts. `SecurityLogs.MakeLogEntry`: the insert of the row and of its `securityloghash` moves to the library (`SecurityLogWriter`), and the business method calls it, so both paths write the same rows; the owner's removal of the hash (2026-11-28) then happens in one place. `Cache.Refresh`: the program and the business tests keep calling it after the upgrade, as today. `Appointments`, `Procedures`, `ProcedureCodes` in `To7_4_7`: question Q2 |
| B9 | The step runner, the hand-off, the fork tables and the schema check reflect over the library assembly (the steps and fork tables live there); the tests that need the business assembly name it |
| B10 | DevDbTool calls the library's own start-up (code pages, invariant culture); `ODInitialize.Initialize` stays for the program |
| B11 | Question Q1 |
| B12 | The default buttons' pictures become data in the library: the 7 base64 strings `UiIcons.GetProcButtonPicture` gives today for the 8 default buttons that have a picture (taken from `db/init/new-database.sql`). `ProcButtons.SetToDefault` (the program's reset), the generator and `InitSqlScrub` write the stored strings; a Windows test draws each icon again and fails when a drawing no longer matches its string, so an icon change updates both |
| B13 | The schema check reads the table declarations from a committed manifest, `db/schema/table-declarations.tsv` (table, column, type, the attributes the check reads), which a `DevDbTool --export-table-declarations` command writes from the business assembly with Mono.Cecil (0.11.6, already in the offline folder for the tests that read assemblies; it reads metadata without loading or running anything, on any system). A test on the Windows gate compares the manifest with the business assembly and fails on drift. The table types themselves stay in the business library for now (moving them is the larger plan of Q5) |
| B14 | `--with-sample-data` moves to `DevDbSampleData`, which `tools/New-DevDatabase.ps1` runs after `DevDbTool`, so the script's options and result stay as they are |
| P1, P2, P3 | Section 6 |
| P4, P5 | Section 6: the Linux restore of the Windows projects is optional; the portable projects never need the Windows Desktop data |
| P6 | The 4 references are corrected to the file's case (the file is the same on Windows) |
| T1 | One helper, `tests/Shared/TestDbServer.cs`, gives every suite the server: `OPMS_TEST_DB_SERVER` (host, or a socket path), `OPMS_TEST_DB_PORT`, `OPMS_TEST_DB_USER`, `OPMS_TEST_DB_PASSWORD`; without them `127.0.0.1`, 3306, `root`, blank, as today |
| T2 | Section 7 and Q4 |
| T3 | The library's tests set `System.Globalization.UseNls` in their `runtimeconfig.json` as today (NLS on Windows, ignored elsewhere); code that formats text for SQL or files already formats invariantly (`FormatParityTests`); the init file comparison (section 9) shows any difference |
| T4 | The test runs `dotnet DevDbTool.dll` from the tool's output folder, found from the repository root on any system |

## 5. The program's behaviour stays the same

- **One code path.** The upgrade a Windows workstation runs is the library's code: `ClassConvertDatabase` and `FormAdoptDatabase` call
  the same `ConvertDatabases.InvokeConvertMethods` and `Adoption.Run`, now with the Windows services (notices, translation, preference
  reads, computer name), and DevDbTool and the tests call the same methods with the portable defaults. Nothing is copied or rewritten;
  files move with `git mv` and keep their line endings and byte-order marks, so `git log --follow` and blame keep their history.
- **What a service changes.** Only who shows a notice or names a computer. Each Windows implementation is the call the code makes today,
  moved one level up; the portable defaults are used only where no window exists.
- **What a step does to a database does not depend on the system.** The SQL, the order of the steps, the version markers and the
  `CorruptedDatabase` guard are the same code. Two steps read the file system (the A to Z folder of 4.x databases, `ConversionFiles` of
  3.9 to 4.4 databases): they read the same paths, and `ConversionFiles` is read from the working directory as today (an embedded copy is
  used when the folder is not there, so DevDbTool and the tests find it anywhere).
- **The new-database file is the proof.** After each package that moves upgrade or generator code, `db/init/new-database.sql` is generated
  again on Windows and must be byte for byte the committed file; from XDB-5 it is also generated on Linux and must be the same bytes.

## 6. Packages, lock files and runtime identifiers

- **A second framework name.** `Directory.Build.props` gets `ODPortableTargetFramework` (`net10.0`). A portable project names it
  (`<TargetFramework>$(ODPortableTargetFramework)</TargetFramework>`); every other project keeps `ODTargetFramework` and its settings.
- **Settings of a portable project** (a second group in `Directory.Build.Net.props`, condition `'$(TargetFramework)' ==
  '$(ODPortableTargetFramework)'`): `PlatformTarget` `AnyCPU` (it loads into the x64 program and into any test host); no runtime
  identifier, so its lock file has one target, `net10.0`, and no runtime section, the same on every system; a test project
  framework-dependent; `System.Globalization.UseNls` for test projects and exes as today; `CA1416` (a Windows-only call) as an error;
  `GenerateAssemblyInfo` stays off, so no Windows platform attribute is written. The existing group is untouched, so every Windows
  project evaluates exactly as before (`tools/Get-ProjectBaseline.ps1` compares every project with its recorded baseline).
- **Exes.** A portable exe (DevDbTool) is framework-dependent: it runs with `dotnet DevDbTool.dll`, or its apphost, on the system it was
  built on (Q3). The self-contained rule of decision 20 stays for every shipped exe.
- **Lock files.** A portable project's lock file is written once by its first restore and committed (`RestoreLockedMode` accepts a project
  without one). The lock files of the Windows projects change only where a project's dependencies change (XDB-2: `CodeBase` and
  `DataConnectionBase` swap places; XDB-3: the new library), in their `"type": "Project"` entries; each such package runs one unlocked
  restore on Windows, reviews that only project entries changed and commits them, then checks a locked restore on Linux passes with
  the same files.
- **Restoring the Windows projects on Linux (optional, for compiling them there).** `Directory.Build.props` sets
  `PrunePackageTargetingPackRoots` to `$(OPMS_DOTNET_PACKS)` when the system is not Windows and the variable is set; a new
  `tools/Initialize-BuildEnvironment.sh` sets `OPMS_NUGET_OFFLINE` (the common git folder's `od-tools/nuget-packages`, as the PowerShell
  script does) and makes `OPMS_DOTNET_PACKS`: a folder of links to the SDK's own packs plus `Microsoft.WindowsDesktop.App.Ref/<version>`
  from the offline folder. Measured: 166 of 169 projects restore in locked mode with unchanged lock files (2.3). On Windows the condition
  is false, so nothing changes there. `TopazStandIn` and the two tests that use it are left out of a Linux restore.
- **The offline folder.** It keeps its layout (global-packages, which NuGet reads as a feed) and gains nothing for the portable projects:
  they use packages it already holds (`MySqlConnector`, `Microsoft.Extensions.*`, the MSTest packages). Filling it stays the owner's
  approved download from nuget.org; `nuget.config` names only the offline folder, on every system.

## 7. Running the database tests on Linux

- **The server.** MariaDB 10.11, as on Windows, with `sql_mode=` blank and `default-storage-engine=MyISAM` (the convert chain's needs);
  on Linux also `lower_case_table_names=1`, so table names behave as on a Windows server (Q4). Over TCP on `127.0.0.1:3306` with a user
  and password, or over the Unix socket (for example `/run/mysqld/mysqld.sock`, `unix_socket` authentication, no password) once Q1 allows
  it. The variables of T1 name it.
- **The runner.** `tools/run_portable_tests.py` (Python, as `check_doc_links.py`: present on both systems) restores in locked mode,
  builds the portable projects and runs `dotnet test` for each portable suite, with the same modes as `tools/run-tests.ps1` (Targeted, Core,
  Full) and the same scratch-database prefixes; `run-tests.ps1` runs the portable suites too, so the Windows gate covers them.
- **Versions.** A newer MariaDB (a distribution's 11.8, as on the measuring machine) is allowed for development runs and recorded in
  the run's output; the gate runs on 10.11 (Q4). The probe of 2.7 already loads the init file, runs a fork step and writes the file
  identically on 11.8.
- **Culture.** Linux runs use ICU (T3); a test that depends on culture-specific text runs on the Windows gate.

## 8. The steps, with sizes

Each step is one package: a design check against this document, a port note, its tests, the full Windows build and the main suites, and
from XDB-1 on the portable suites on Linux. Sizes are files touched, lines moved or changed, and agent-days.

| Step | What | Size |
|---|---|---|
| XDB-1 | Build settings and Linux restore: `ODPortableTargetFramework` and the portable group (section 6), `tools/Initialize-BuildEnvironment.sh` and the optional prune data, the 4 resource names (P6), `tools/run_portable_tests.py`, "Building on Linux" in `docs/develop/building.md`. Tests: `ProjectFileTests` (a portable project gets AnyCPU, no runtime identifier, `CA1416` as an error; every Windows project matches its baseline) and a first portable test project | about 12 files, 400 lines; 1 day |
| XDB-2 | `DataConnectionBase` on `net10.0`: the 18 `CodeBase` files move into it (5 split), `SIn`/`SOut` pictures out (14 callers), B5, the reference swap, lock-file project entries. Tests: a portable `DataConnectionBaseTests` (the connection rule, `SIn`/`SOut`), `DbConnectionSecurityTests` unchanged | about 45 files plus the lock files' project entries; 2 to 3 days |
| XDB-3 | `OpenPmsDentalDatabase` with the data layer: `Db/`, `PIn`/`POut`, the Crud attributes, `PreferenceStore`, `SecurityLogWriter`, `IRemoteDataCore`, the enumerations and table types of 2.4, type forwarders, the release file list; `tests/Directory.Build.targets` adds the new reference to every test project that references the business library (they do not see transitive references). Tests: forwarders resolve (`Type.GetType` with the old assembly name), the Middle Tier suites (`MiddleTierMockTests`, `MiddleTierHostTests`), `ReleaseFlowTests` | about 70 files moved, 20 changed; 3 to 4 days |
| XDB-4 | The upgrade into the library: the convert chain (9 files, 62,821 lines, moved as they are but for B1, B2, B3, B8 and Q2), the fork migrations folder and markers, adoption, the verifier and snapshot, the service interfaces, the program's Windows implementations. Tests: `ForkMigrationTests` still on Windows, the new-database file regenerated on Windows byte for byte, a Full run | about 60 files moved (about 70,000 lines), 20 changed; 3 to 5 days |
| XDB-5 | The generator: `DevDbTool` on `net10.0` with the schema check, scrub, writer and default rows (B12), the table-declaration manifest (B13), `DevDbSampleData` (B14), `tools/New-InitSql` for Linux. Tests: the file generated on Linux equals the committed one byte for byte; the manifest test on Windows | about 25 files; 2 to 3 days |
| XDB-6 | The database tests: `ForkMigrationTests` and `InitSqlTests` on `net10.0`, `ForkMigrationBusinessTests` for the tests that need the business layer (section 3), `TestDbServer` (T1) in those suites, T4. Tests: both suites pass on Linux and on Windows | about 25 files; 2 days |
| XDB-7 | The scratch-database helpers of the other suites use `TestDbServer` (124 files, mechanical), and, if the owner wants it, a Linux check on GitHub Actions with a MariaDB 10.11 service (Q6) | about 130 files; 1 to 2 days |

Total: about 15 to 20 agent-days. XDB-1 can start at once; XDB-2 to XDB-6 follow in order; XDB-7 after XDB-6.

## 9. What can break, and how it is checked

| Risk | Check |
|---|---|
| A Windows project's build changes through the new settings | `tools/Get-ProjectBaseline.ps1` against the recorded baseline; the full build; lock files unchanged where no project dependency changed |
| The program runs different upgrade code | The new-database file regenerated on Windows after XDB-4 and XDB-5 is byte for byte the committed one; `ForkMigrationTests`, adoption tests, a Full run |
| A moved type is no longer found by name (Middle Tier, plugins, settings) | A forwarder for every moved public type, tested by `Type.GetType("<type>,<old assembly>")`; the Middle Tier suites |
| Reflection over one assembly misses what moved (steps, fork tables, table types, Crud classes) | The step count and the levels are pinned by `ForkMigrationStepTests`; `CrudRoundTripTests` and `ReferenceSnapshotTests` name the assembly of what they read |
| A version check reads the new assembly | `OpenPmsDentalDatabase` has the compatibility version 24.3.63.0; `ReleaseFlowTests` and the version guard tests |
| A moved internal member is used by another project | `InternalsVisibleTo` in the new library for the projects that use internals today (10 declarations), checked by the build |
| A Windows-only call comes back into the library | `CA1416` is an error in portable projects; the library cannot reference Windows Desktop at all |
| The release misses the new file | `tools/Build-Release.ps1`'s list, `ReleaseFilesTests`, `ReleaseManifestTests`, `LibraryBindingTests` (the program's `deps.json` against the lock files) |
| Formatting changes in moved code | `FormatParityTests` and `tools/FormatSweep` read the new project (`shipped-projects.txt`) |
| Linux differs from Windows (case of table names, culture, line endings) | `lower_case_table_names=1` on Linux test servers; the init file generated on both systems is compared byte for byte; culture-dependent tests stay on the Windows gate |
| No call to Open Dental's servers | `NoHqTests`, which covers `HqHosts` in its new place |

## 10. Questions for the owner

Answered on 2026-11-28 ([owner-questions.md](../decisions/owner-questions.md), "The database code on any system"): Q1 yes; Q2
yes, Windows only; Q3 yes; Q4 keep as is (11.8 for development, the gate on 10.11, the default name case); Q5 the business library
becomes portable ("Don't use Windows only logic"), designed next after XDB-7; Q6 yes.

- **Q1. A Unix socket as "this computer".** The connection rule (owner decisions of 2026-11-02) lets a connection to this computer go
  without TLS and a certificate; it does not yet count a Unix socket as this computer, although a socket cannot leave the machine. Allow a
  socket (`Protocol=Unix`, a path) as this computer, so Linux tests can use the server's socket and its `unix_socket` login? Without it,
  Linux tests use TCP to `127.0.0.1` with a password. Recommended: allow it.
- **Q2. Databases older than Open Dental 7.4.7 (2010).** One step of the frozen chain, `To7_4_7`, uses the program's appointment and
  procedure classes. (a) Keep those calls behind an interface the program implements, so such a database is upgraded only by the
  Windows program and a portable upgrade refuses it with a clear message; or (b) write that step's work as SQL in the library, checked on
  Windows against the old code on a 7.4 database. Recommended: (a); no database that old is expected, and the chain stays as it was.
- **Q3. DevDbTool framework-dependent.** Decision 20 makes every exe self-contained. DevDbTool is a developer tool, not shipped; as a
  portable tool it would run with the installed .NET 10 (`dotnet DevDbTool.dll`) on any system. Agree that DevDbTool and
  `DevDbSampleData` are framework-dependent?
- **Q4. MariaDB on Linux.** (a) Is a newer server, such as a distribution's MariaDB 11.8, acceptable for development runs, with the gate
  on 10.11? (b) Should Linux test servers be required to set `lower_case_table_names=1`, as on Windows (recommended), rather than finding
  and fixing every SQL text whose table-name case differs?
- **Q5. The other database suites.** Measured (2.6), they use the full business layer, so only their database helpers move now. Moving the
  suites themselves needs the business library on `net10.0`: its 144 files that use Windows Forms or GDI+ (grids, signature boxes, sheet
  drawing, imaging) and 60 `CodeBase` files would move into Windows libraries, with the table types and Crud classes moving down.
  Plan that as a next design after XDB-7?
- **Q6. A Linux check on GitHub Actions.** The repository is public, so Actions may run its checks. Add a job that runs the portable
  suites on Linux against a MariaDB 10.11 service on every push?
