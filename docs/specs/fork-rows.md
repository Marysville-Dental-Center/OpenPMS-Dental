# The program's own rows out of Open Dental's tables: permission grants and the release channel

The owner, 2026-12-12: "Do the program's own permission numbers and release rows still in Open Dental's tables"
([owner-questions.md](../decisions/owner-questions.md#fork-rows-2026-12-12)), the roadmap item the decision of 2026-11-29 put there
("All as recommended", [crm.md](crm.md) 12.15, answer 9; [fork-settings-table.md](fork-settings-table.md), "Other rows of the program's
own in Open Dental's tables"). Package **FORK-ROWS**. Status: **design, under review** (2026-12-12); its questions are in section 10.

## Why

The schema rule (CLAUDE.md, "Fork schema changes compose with Open Dental's"): new data goes in fork-only tables (`ForkTableSet`); never
add, change or drop columns, keys or rows of Open Dental's tables. FORKSET and FORKSET-2 took the program's own settings out of
`preference`. Two kinds of rows of the program's own are still in Open Dental's tables:

- **Grants of the program's own permissions** in `grouppermission`: every row whose `PermType` is one of the program's `EnumPermType`
  values (10000 and up, `ForkEnums.FIRST_VALUE`). The roadmap named 10150 and 10200 to 10203; the code has more (section 1.1).
- **The release channel** in `documentmisc`: the published release's program part and runtime part, `DocMiscType` 100 to 103
  (`ForkReleaseManifest`, `ForkReleaseSegment`, `ForkRuntimeManifest`, `ForkRuntimeSegment`).

Open Dental never writes or reads either kind, so, as with FORKSET's rows, moving them takes the program's own additions back out and
leaves those tables with only the rows Open Dental knows. This package gives each kind a fork-only table and moves the rows with SQL steps.
Nothing changes on screen: no window, default, permission or behaviour changes, so there is no gallery and no how-to guide.

## Contents

1. [What moves and what stays](#1-what-moves-and-what-stays)
2. [The permission grants](#2-the-permission-grants)
3. [The OpenPMS API: its part](#3-the-openpms-api-its-part)
4. [The release rows](#4-the-release-rows)
5. [The migration bookkeeping rows stay](#5-the-migration-bookkeeping-rows-stay)
6. [The schema verifier, new-database.sql and no rows left behind](#6-the-schema-verifier-new-databasesql-and-no-rows-left-behind)
7. [Tests](#7-tests)
8. [Documents and the port note](#8-documents-and-the-port-note)
9. [Build plan](#9-build-plan)
10. [Questions for the owner](#10-questions-for-the-owner)

## 1. What moves and what stays

### 1.1 The program's permission numbers

Every fork-only `EnumPermType` value (`OpenPmsDentalBusiness/TableTypes/GroupPermission.cs`, after `AdvancedTextingAccountEdit=277`;
[FORK-ENUMS](../port-notes/FORK-ENUMS.md)) and how its `grouppermission` rows are written today:

| Value | Name | Feature | Rows written by |
|---|---|---|---|
| 10000 | `MaintenanceSetup` | Routine maintenance | step 2026110206 (`MaintPermissionGrantStep`, C#) to every group with Security Admin; Security window |
| 10001 | `MaintenanceRecord` | Routine maintenance | as 10000 |
| 10050 | `InventoryAdjust` | Inventory tracking | `InventoryTracking.GrantAdjustToSupplierGroups` (`Db Multi Table/InventoryTracking.cs:124-138`) when tracking is first turned on, to every group with Supplier Edit, raw SQL and `Crud.GroupPermissionCrud.Insert`; Security window |
| 10100 | `SshHostKeys` | SSH host keys | none: audit trail only, never granted (not in the security tree) |
| 10150 | `ImageAdjustPresets` | Imaging | step 2026112303 (`ImageAdjustPresetGrantStep`, C#) to every group with Setup; Security window |
| 10200 | `CommContacts` | OpenPMS API | step 2026112801 (SQL) to every group with Commlog Create (193) or Commlog Edit (43); Security window |
| 10201 | `CallRecordingListen` | OpenPMS API | step 2026120520 (SQL) to every group with Security Admin; Security window |
| 10202 | `WorkflowSetup` | OpenPMS API | step 2026112801 to every group with eServices Setup (91); Security window |
| 10203 | `AnalyticsDrillDown` | OpenPMS API | step 2026112801 to every group with User Query (19); Security window |
| 10205 | `PredeterminationDecide` | OpenPMS API | no step: the administrator grants it (Security window) |
| 10206 | `PatientServicesSetup` | OpenPMS API | step 2026120701 (SQL) to every group with Setup (8); Security window |

10204 is taken by the API's specification (`SpeechDictate`, not yet in the program). Besides these, every grant or removal made in the
Security window (`UserControlSecurityTree`: a ticked box, Set All, Set None; `FormGroupPermEdit`) and by the Central Manager's sync goes
through `GroupPermissions`; the adoption tools' previews (`MaintenanceGrantPlan`, `ImageAdjustGrantPlan`, `ApiPermissionGrantPlan`) list
what the grant steps will write, with the steps' own rules. `db/init/new-database.sql` holds nine such rows today (GroupPermNum 339 to
347: 10000, 10001, 10150, 10200 twice, 10201, 10202, 10203 and 10206).

**What moves:** every `grouppermission` row with `PermType` 10000 or higher. The range is the program's by rule (FORK-ENUMS: Open Dental
numbers upward from 277 and never reaches it), so a number the program does not define yet (10204, for one) moves too.

### 1.2 The release rows

`documentmisc` rows of `DocMiscType` 100 to 103, written by `DocumentMiscs.ReplaceForkRelease` and `ReplaceForkRuntime`
(`Data Interface/DocumentMiscs.cs:84-150`), called only by `ForkReleases.Publish` (`Misc/ForkRelease/ForkReleases.cs:756`), and read by
`GetForkReleaseManifest`, `GetForkReleaseSegments`, `GetForkRuntimeManifest` and `GetForkRuntimeSegments` through
`ForkReleases.GetPublishedManifest` (`:848`), `GetPublishedRuntimePart` (`:871`), `DownloadAndVerify` (`:938`) and
`DownloadRuntimePart` (`:987`). Section 4 has who calls those.

### 1.3 What stays

- **The migration bookkeeping rows in `preference`** (section 5): decided, not moved.
- **Other fork-only numbers in Open Dental's columns**, outside the owner's words: `securitylog.PermType` (audit entries written under
  the program's permissions, by the program and by the OpenPMS API), `alertitem.Type` and `FormToOpen`, `alertcategorylink.AlertType`
  and `alertsub.Type` (the fork alert types 127, 126, 119, 118, 111 and form types 127, 119), `userodpref.FkeyType` 114 (the Patient
  Forms view), `clearinghouse.CommBridge` and `electid.CommBridge` 111 (the OpenPMS API as a clearinghouse). They are the office's own
  records of kinds those columns hold, kept apart by FORK-ENUMS' ranges. This design leaves them; question 2 asks the owner.
- **`databasemaintenance`**: Open Dental's table gets a row per Database Maintenance method name when the window opens
  (`DatabaseMaintenances.InsertMissingDBMs`), so a method the program added would add a row of its own there. This design adds none, which is
  why its check of rows left behind is a test and not a Database Maintenance method (section 6).

## 2. The permission grants

### 2.1 The table

A fork-only table, declared in a `ForkTableSet` (`ForkPermissionTables`, `OpenPmsDentalBusiness/Misc/ForkMigrations/ForkPermissionTables.cs`),
with exactly `grouppermission`'s columns and keys (Open Dental 26.2.0 reference, `OdSchema-26.2.0.sql`) under its own key name:

```sql
CREATE TABLE `forkgrouppermission` (
  `ForkGroupPermNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `NewerDate` date NOT NULL DEFAULT '0001-01-01',
  `NewerDays` int(11) NOT NULL,
  `UserGroupNum` bigint(20) NOT NULL,
  `PermType` smallint(6) NOT NULL,
  `FKey` bigint(20) NOT NULL,
  PRIMARY KEY (`ForkGroupPermNum`),
  KEY `FKey` (`FKey`),
  KEY `UserGroupNum` (`UserGroupNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci
```

- **The same shape, so the same model.** A row means what a `grouppermission` row means: a group's grant, limited by `NewerDate` or
  `NewerDays` where the permission takes dates (`GroupPermissions.PermTakesDates`, which lists none of the program's values today) and to
  one item by `FKey`. Every rule of the model (the union across groups, the most lenient date, the zero FKey) applies unchanged.
- **No unique key**, as Open Dental's table has none: two rows for one group and permission are allowed and mean what they mean there. A
  unique key would turn a duplicate that Open Dental's code tolerates (two workstations ticking the same box) into an error.
- **Only the program's values**: every row has `PermType` 10000 or higher. The one writer (`GroupPermissions`, below) keeps it so; a test
  checks it.
- `ForkTables` refuses a name the reference has; `forkgrouppermission` is not one of Open Dental's tables.

**Table type.** `ForkGroupPermission` (`TableTypes/ForkGroupPermission.cs`, `[CrudTable(IsSynchable=true)]`, the fields of
`GroupPermission` with `ForkGroupPermNum` as the key, `PermType` an `EnumPermType`) and `ForkGroupPermissionCrud`, generated by
xCrudGenerator. It is used only inside `GroupPermissions`; everything else keeps working with `GroupPermission` objects.

### 2.2 Step A: the grants move

A SQL step, `db/migrations/<level>_fork_group_permissions.sql`, "Permissions: add the forkgrouppermission table and move the program's
own permission grants (PermType 10000 and up) into it, out of Open Dental's grouppermission table". Its level is given when it is built:
that day's date and the next free sequence, above every level then in use (2026121240 is the highest today), with the next eight kept for
the package. Its statements, each safe to run again (MyISAM rolls nothing back):

```sql
CREATE TABLE IF NOT EXISTS `forkgrouppermission` ( ...the declaration above, character for character... );

-- log: Moved {rows} grant(s) of the program's own permissions from grouppermission to forkgrouppermission
INSERT INTO forkgrouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey)
  SELECT gp.NewerDate,gp.NewerDays,gp.UserGroupNum,gp.PermType,gp.FKey FROM grouppermission gp
  WHERE gp.PermType>=10000 AND NOT EXISTS (SELECT 1 FROM forkgrouppermission f WHERE f.UserGroupNum=gp.UserGroupNum
    AND f.PermType=gp.PermType AND f.FKey=gp.FKey AND f.NewerDate=gp.NewerDate AND f.NewerDays=gp.NewerDays)
  ORDER BY gp.GroupPermNum;

-- log: Deleted {rows} grant(s) of the program's own permissions from grouppermission, now in forkgrouppermission
DELETE FROM grouppermission WHERE PermType>=10000 AND EXISTS (SELECT 1 FROM forkgrouppermission f
  WHERE f.UserGroupNum=grouppermission.UserGroupNum AND f.PermType=grouppermission.PermType AND f.FKey=grouppermission.FKey
  AND f.NewerDate=grouppermission.NewerDate AND f.NewerDays=grouppermission.NewerDays);
```

- The copy reads the target table in its subquery, so MariaDB evaluates it against the table as it was before the statement: two equal
  rows in `grouppermission` become two rows, as they were. A run cut off after the copy copies nothing the second time, and the delete
  removes a row only once an equal row is in the new table, so nothing is lost.
- On an Open Dental database adopted later (section 2.5) the earlier grant steps have just written their rows into `grouppermission`
  (they run first, in level order), and this step moves them like any others.
- **Why deleting is allowed:** FORKSET's reason. The rows are the program's own (its numbers, its grants); Open Dental never reads or writes
  them. Step 2026110731 and FORKSET's two steps did the same with `preference` rows.

The steps already released are not changed (a released step is never edited, removed or renumbered): 2026110206, 2026112303, 2026112801,
2026120520 and 2026120701 still insert into `grouppermission`, and their plans (`MaintPermissionGrants`, `ImageAdjustPresetGrants`,
`ApiPermissionGrants`, `CallRecordingListenGrant`, `PatientServicesSetupGrant`) still read `grouppermission`: they run before step A on every
database, in level order. A **later** step that grants one of the program's permissions inserts into `forkgrouppermission` (the migrations
README says so).

### 2.3 The program

**One class, one cache, the table chosen by the permission.** `GroupPermissions` stays the one way in. A `GroupPermission` whose `PermType`
is one of the program's values (`ForkEnums.IsForkOnly`) lives in `forkgrouppermission`, every other one in `grouppermission`; its
`GroupPermNum` is that table's key. Because the cache only ever holds each row under the table its `PermType` names, an object's number
always belongs to the table its `PermType` routes to, and no code outside `GroupPermissions` compares the numbers of two kinds (checked:
besides `GroupPermissions`, `GroupPermNum` is used only by code that reads `grouppermission` itself for Open Dental's numbers: `Seed26_1`,
Database Maintenance's NewerDays check, test helpers and the adoption tools).

| Member (`Data Interface/GroupPermissions.cs`) | Change |
|---|---|
| `GroupPermissionCache.GetCacheFromDb` | `SELECT * FROM grouppermission WHERE PermType<10000` through `GroupPermissionCrud`, then every `forkgrouppermission` row through `ForkGroupPermissionCrud`, converted (`GroupPermNum` = `ForkGroupPermNum`); one list. The filter keeps a stray row (2.6) from entering the cache with a number of the wrong table. |
| `Insert`, `InsertNoCache` | to the table of the `PermType`; the reserved and date checks first, as today |
| `Update`, `UpdateNoCache`, `Delete` | by the object's key in the table of its `PermType` |
| `DeleteNoCache` (Central Manager: all fields), `DeleteForPermTypeAndUserGroup`, `RemovePermission`, `GiveUserGroupPermissionAll` | the table of the `PermType` |
| `Sync(new, old)` | splits both lists by kind and calls each table's generated `Sync`, so a key is compared only with keys of its own table; returns whether either changed |
| `GetPermsNoCache` | both tables (the first filtered as the cache is) |
| `GetPerm`, `GetPerms`, `GetWhere`, `HasPermission`, `GetForUserGroups`, `GetDateRestrictedForPermission` and the other readers | unchanged: they read the cache, which holds both |

**Other writers** that use raw SQL:

- `InventoryTracking.GrantAdjustToSupplierGroups`: its "some group has Inventory Adjust already" count and its inserts go to
  `forkgrouppermission` (through `GroupPermissions.InsertNoCache`). Reading `grouppermission` after the move would find none and grant again at
  every save of the setup.
- `UserGroups.Delete` and `DeleteNoCache` (`Data Interface/UserGroups.cs:175, 188`): delete the group's rows from both tables.
- `DatabaseMaintenances.GroupPermissionInvalidNewerDays` (`:4763`, an Open Dental check): checks and fixes both tables under its existing
  name (no new method, so no new `databasemaintenance` row).
- The Central Manager (`CentralManager/Db/CentralGroupPermissions.cs`, `CentralSyncHelper.cs:67, 193`) copies a central group's permissions to
  each remote database through `GetPerms`, `GetPermsNoCache`, `DeleteNoCache` and `InsertNoCache`, so it follows the routing. Its connection
  check compares `ProgramVersion` (`FormCentralManager.cs:596-608`), which is the same sentinel on every adopted database, so it cannot tell
  two releases apart: it gains a comparison of `ForkSchemaLevel` and refuses to sync a database at another level ("update this database
  first"). Without it, a new Central Manager would fail on a remote database without the table. An older Central Manager can still
  write the program's grants into a newer database's `grouppermission`: the program and the API ignore such a row (2.6), and the check of
  section 6 finds it.

**What keeps working, and why:**

- **The security tree** (`User Controls/UserControlSecurityTree.cs`) builds its nodes from `EnumPermType` and ticks them from the cache;
  a tick inserts through `GroupPermissions.Insert`, an untick removes through `RemovePermission`. The program's nodes (Patient Services
  Setup, Analytics Drill Down, Workflow Setup, Communication Contacts with Listen to Call Recordings, Predetermination Decision, Image
  Adjust Presets, Inventory Adjust, Maintenance Setup and Record) keep their places.
- **Set All and Set None** (`:724`, `:764`) loop over `Enum.GetValues` and call `GetPerm`, `Insert`, `GiveUserGroupPermissionAll` and
  `DeleteForPermTypeAndUserGroup`, all routed.
- **Copying a group's permissions.** The program has no Copy Group command; Copy User copies a user's group memberships
  (`usergroupattach`), not grants. The one copy of grants is the Central Manager's sync, above.
- **The security log.** Grant changes are logged as today (`SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin, ...)` in the Security
  window and `FormGroupPermEdit`); entries written under the program's permissions stay in `securitylog` (question 2), and the audit
  trail's permission filter (`GroupPermissions.HasAuditTrail`, `Enum.GetValues`) is unchanged.
- **Date limits.** `PermTakesDates` decides, as before, whether a grant may carry a date; `Insert` and `Update` refuse a date on a
  permission that takes none, whatever its table. `GetDateRestrictedForPermission` and `Security.IsAuthorized` read the cache. A test pins
  that no value from 10000 up is in `PermTakesDates` today, so a later one that takes dates is a deliberate change.
- **Reserved permissions** (HQPERMS) are Open Dental's values; nothing changes for them.
- **The Middle Tier.** The cache travels as `GroupPermission` rows (`GroupPermissionCrud.ListToTable`), so a client gets both kinds; the
  writes run on the server, as every method above already does. Signals are unchanged (`InvalidType.Security`).

### 2.4 Where the permissions area stands

Permissions stay on the database path: the common rule keeps them "only in the practice database and granted in the program by its
administrator", and the API reads them. So the program writes `forkgrouppermission` directly, an addition to an area that stays on its path
(CLAUDE.md, "additions follow their area"); nothing here is routed through the API, and no area switch is involved.

### 2.5 An Open Dental database adopted later

Adoption runs every step in level order on the restored copy: the grant steps write their rows into `grouppermission`, then step A moves
them, so the adopted database ends with `grouppermission` holding only Open Dental's numbers (the 26.1 split and the report grants the
plans list, as today) and the program's grants in `forkgrouppermission`.

- `tools/AdoptionValidation/AdoptionRowCheck.cs`: the `grouppermission` check no longer expects the program's grants there (simpler: only
  Open Dental's numbers change), and `forkgrouppermission` becomes the second fork table that adoption fills, after the stock ledger: it is
  left out of "Fork tables:" and held, under a heading of its own ("Program permissions:"), to exactly the rows the five plans list (FKey
  0, no date limit), no other row.
- `tools/SyntheticData/allowed-differences.adoption.json` gains the `TableAdded` rule for `forkgrouppermission` (and for `forkreleasepart`,
  section 4), which a test requires per fork table.
- `migration-preview` lists the same grants under the new table; the [adoption runbook](../admin/adoption-runbook.md)'s expected lines for
  steps 2026110206, 2026112801, 2026120520 and 2026120701 say the rows end in `forkgrouppermission`, and step A's two lines are added.

### 2.6 What Open Dental's own code would see

- **Open Dental's program** never uses an adopted database: adoption sets `DataBaseVersion` and `ProgramVersion` to the sentinel 99.0.0.0,
  so an Open Dental client refuses it ([release-process.md](../develop/release-process.md)). That stays so.
- **Open Dental's schema and conversions** see a `grouppermission` with only Open Dental's numbers. A later Open Dental conversion that
  copies, renumbers or deletes grants (as 25.4's Blockouts split and PhoneExtension move did, re-implemented in `Seed26_1`) meets no row of
  ours, and `forkgrouppermission` is invisible to it. The schema verifier compares structure only (section 6).
- **Open Dental's code inside this program** (the security tree, the audit trail, Database Maintenance, the Central Manager) goes through
  `GroupPermissions`, covered above.
- **A stray row.** After step A, a row of the program's numbers in `grouppermission` can come only from a hand edit or an older Central
  Manager (fixed above). The program ignores it (the cache's filter) and the API ignores it the same way (section 3.3); the row check of
  section 6 finds it.

## 3. The OpenPMS API: its part

The program's rules: the API checks permissions on every request, and a feature's API part is written from here: its operations go into
the specification repository (OpenPMS-Dental-API, by its own rules) and a design for the service's builder session. This section is that
part. Nothing in it is edited from here; the lead hands it on.

### 3.1 How the API describes and checks permissions today

Read from the specification at `c12aa9a` (the program's pin is `bb690c5`) and the service's source:

- **By name.** Every operation's `x-permission` lists `EnumPermType` names, any one sufficing ([style.md](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/style.md),
  "Every operation has"); `GET /auth/me` returns the permissions the server will enforce; `getAuthDirectory` reports
  `ForkPermissionsApplied`. No operation names a table or a number, so **no `x-permission` changes**.
- **The core resource `/grouppermissions`** (`listGroupPermissions`, `createGroupPermission`, `getGroupPermission`,
  `updateGroupPermission`, `deleteGroupPermission`, all `SecurityAdmin`; events `grouppermission.created`, `.updated`, `.deleted`) is
  generated from the program's `GroupPermission` table class (catalog `tools/catalog/staff.yaml`, schema `GroupPermission` with
  `x-table: grouppermission` in `openapi/core.gen.yaml`), keyed by `GroupPermNum`, and its `PermType` is the whole `EnumPermType`,
  the program's names included.
- **Coverage** (`docs/coverage.md`, by `tools/coverage.py` from the program's table classes): `documentmisc` is excluded ("internal:
  update files and release manifests ..."); the program's newer fork tables wait under "Not decided" until the catalog decides.
- **The service** (OpenPMS-Dental-API-Service): `crates/core/src/perms.rs`, `PermSet::for_user`, reads `ForkMigrationsApplied` first, then
  `SELECT PermType, NewerDate, NewerDays FROM grouppermission WHERE UserGroupNum IN (...)` for the user's groups; its `FORK` list maps the
  program's names to numbers and stand-ins until step 2026112801. `crates/core/src/grants.rs` declares `("grouppermission", "SELECT")`.
  Its test fixtures insert the program's grants into `grouppermission` (`tests/fixtures/core_seed.sql`: 10200;
  `crates/api/tests/common/mod.rs`: groups made with named permissions). No route serves `/grouppermissions` yet, and the service never
  reads or writes `documentmisc`.

### 3.2 The specification: what changes (to hand on)

1. **A core resource for the program's grants**, generated from the new table class like every core resource: catalog entry in
   `tools/catalog/staff.yaml` beside `grouppermissions`, path `forkgrouppermissions`, table `ForkGroupPermission`, label "program
   permissions" / "program permission", the same operations, filters (`UserGroupNum`, `PermType`, `FKey`, `UserGroupNums`) and permissions
   (`SecurityAdmin` for every operation), and events `forkgrouppermission.created`, `.updated`, `.deleted` (`SecurityAdmin`). Its
   description: the grants of the program's own permissions (`PermType` 10000 and up), with the same meaning as a group permission;
   a `PermType` below 10000 is refused (422).
2. **`/grouppermissions` keeps Open Dental's numbers only.** Its description (catalog and the generated schema) says the program's own
   permissions are granted in `/forkgrouppermissions`; `createGroupPermission` and `updateGroupPermission` refuse a `PermType` of 10000
   or more (422, naming the other resource). A separate resource rather than one over both tables, because the two tables number their
   rows independently: one `/grouppermissions/{GroupPermNum}` could not tell two rows with the same number apart (question 3).
3. **Coverage:** `forkgrouppermission` covered by `/forkgrouppermissions`; `forkreleasepart` excluded, "internal: the program's release
   channel, stored in the database for distributing the program" (the reason `documentmisc` has today); `documentmisc`'s reason becomes
   "internal: Open Dental's update files (adoption deletes them) and, until FORK-ROWS-2, a copy of the program's published release for
   workstations on releases before FORK-ROWS".
4. **The permission model's text** (the `Auth` tag in `openapi/auth.yaml`, [guide.md](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/guide.md)
   where it describes user groups and their permissions): a group's permissions are its rows in both resources. `/auth/me`,
   `getAuthDirectory` and every `x-permission` are unchanged.
5. A decision row in the specification's `docs/decisions.md` with the owner's words of 2026-12-12 and this design's commit.

### 3.3 The service: design note for the builder session

- **`PermSet::for_user` reads both tables.** Keep reading `ForkMigrationsApplied` first. Until step A is in it, read
  `grouppermission` and, when it exists, `forkgrouppermission`, every row of both; once step A is in it, read `grouppermission` rows with
  `PermType < 10000` and `forkgrouppermission` rows with `PermType >= 10000`, as the program does. Read both in one statement
  (`... FROM grouppermission ... UNION ALL ... FROM forkgrouppermission ...`): MyISAM locks both tables for the statement, so a move in progress
  is seen whole. Unfiltered before the step is recorded, because step A copies before it deletes and records the step last: a grant is
  then always in one table or both, never in neither. A missing table (MariaDB error 1146, a database before step A) means
  `grouppermission` alone. The step's level comes from the program's build (as `FORK_STEP` does); the stand-ins logic is unchanged.
- **Grants:** `("forkgrouppermission", "SELECT")` in `grants.rs`, and the generated `deploy/db-setup/api-grants.sql` again (the owner
  applies it); INSERT, UPDATE and DELETE only when the service serves the new resource's writes. Wherever it deletes a group's permissions
  (`deleteUserGroup`, when served) it deletes from both tables.
- **The new resource** (3.2, item 1), when the core resources are served: reads and writes `forkgrouppermission` only, and refuses a
  `PermType` below 10000; `/grouppermissions` refuses 10000 and up.
- **Fixtures:** once the test database comes from a `new-database.sql` with step A, the fixtures insert the program's numbers (10000 and
  up) into `forkgrouppermission`: `tests/fixtures/core_seed.sql`'s 10200 row and the helpers in `crates/api/tests/common/mod.rs` (by the
  number of the named permission). A test: a user whose group has `CommContacts` only in `forkgrouppermission` holds it; a stray 10200 row
  left in `grouppermission` after the step does not grant it.
- **`db apply`** runs step A and step B (section 4) like any SQL step of the pinned commit. Step B copies the published release's rows
  inside the server (`INSERT ... SELECT` of `longtext` rows, a few hundred megabytes at most): no client packet limit applies, but the
  deploy should allow it a minute.
- The service never reads the release rows; `documentmisc` and `forkreleasepart` stay out of `grants.rs`.

### 3.4 The release

The program's release with step A and the service release that reads `forkgrouppermission` are deployed together: the API's deploy
applies the steps of the pinned commit, then starts the service that reads both tables; the program's update server then publishes the
program. An older service still running while the steps apply loses the program's grants between step A's
delete and its restart (seconds); a newer service against a database before step A reads `grouppermission` alone. Neither needs a switch
or setting.

## 4. The release rows

### 4.1 Who reads them

- **The update server publishes** (`ForkReleases.Publish`, called from `PrefL` at startup when this build is not the published one, and from
  Update Setup's Recopy, `ReplaceUnreadableRelease`). The runtime part is written only when its key changed; then the program part, its
  manifest last ([release-process.md](../develop/release-process.md), "Publishing a release").
- **Every workstation compares** its build with the published one at startup (`PrefL.cs:241`, `ForkReleases.Decide`), when it becomes active
  again (`FormOpenDental.cs:3465`, `MayRunUnpublishedBuild`), and pulls a newer one (`PrefL.cs:404`, `DownloadAndVerify`).
- **The version guard's pull.** A workstation whose build does not have a level the database has is refused (`ForkVersionGuard`,
  `NeedsNewerBuild`), and `PrefL.CheckForkVersionGuard` (`PrefL.cs:48-60`) then reads the published manifest **from `documentmisc`** and pulls
  it. This is how every workstation on an older release gets the new one after the update server ran the new steps.
- **The setup** writes no row: it installs files and carries `db/init/new-database.sql`. **The database backup** (`MiscData`, `:248`) copies
  `documentmisc` one row at a time because its rows are large. **Adoption** deletes Open Dental's update file rows (types 0 and 1) and
  never touches 100 to 103; an Open Dental database has none of them.

### 4.2 Why a compatibility window is needed

Every release so far (v0.0 to v0.3.1, and every build since) finds its update only in `documentmisc` types 100 and 101 (and 102 and
103 for the runtime part of a .NET 10 release). The release with this package brings new levels, so each of those workstations is
refused by its guard and looks there for the new release. If the rows had moved, it would find none: `GetRefusal(null, "")` is empty
and it shows "This workstation needs the newer release." and exits, and someone runs the setup on it. That is a staff task on every computer, against the common rule
("minimize staff tasks"). So the release that moves the rows **also keeps writing them where older releases look**, for a window; the
program itself reads only the new table.

### 4.3 The table

`ForkReleaseTables` (`Misc/ForkMigrations/ForkReleaseTables.cs`, a `ForkTableSet`):

```sql
CREATE TABLE `forkreleasepart` (
  `ForkReleasePartNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `PartType` tinyint(4) NOT NULL,
  `FileName` varchar(255) NOT NULL,
  `DateCreated` date NOT NULL DEFAULT '0001-01-01',
  `RawBase64` longtext NOT NULL,
  PRIMARY KEY (`ForkReleasePartNum`),
  UNIQUE KEY `PartTypeFileName` (`PartType`,`FileName`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci
```

- `PartType` is a new enum `ForkReleasePartType` (`ProgramManifest` 0, `ProgramSegment` 1, `RuntimeManifest` 2, `RuntimeSegment` 3),
  stored only in this table, so it needs no fork range (not in `ForkEnums`). `FileName` is what it is today: `ForkRelease.manifest`,
  `ForkRuntime.manifest`, or the four-digit segment number from `0001`. `RawBase64` and `DateCreated` as in `documentmisc`.
- **The unique key** makes "one manifest per part, one row per segment" a rule of the table rather than of the writer, and the copy in step
  B safe to run again. The writer deletes a part's rows before writing it, as today, so it never meets the key. (The key fits MyISAM's
  1,000-byte limit.)

**`ForkReleaseParts`** (`Data Interface/ForkReleaseParts.cs`, `#nullable enable`, Middle Tier aware as `DocumentMiscs` is, every value a
parameter): `GetManifest(part)`, `GetSegments(part)` (ordered by `FileName`) and `Replace(part, manifestBase64, listSegmentsBase64)`
(delete the part's rows, write the segments, then the manifest last), replacing the six fork methods of `DocumentMiscs`. `ForkReleases`
reads and writes only through it.

### 4.4 Step B: the release rows copied

A SQL step, `db/migrations/<level>_fork_release_parts.sql` (the level after step A), "Release channel: add the forkreleasepart table and
copy the published release into it": `CREATE TABLE IF NOT EXISTS` with the declaration, then four statements in the order `Publish` writes
(runtime segments, runtime manifest, program segments, program manifest), each with a `-- log:` line, for example:

```sql
-- log: Copied {rows} segment(s) of the published runtime part from documentmisc to forkreleasepart
INSERT IGNORE INTO forkreleasepart (PartType,FileName,DateCreated,RawBase64)
  SELECT 3,FileName,DateCreated,RawBase64 FROM documentmisc WHERE DocMiscType=103 ORDER BY DocMiscNum DESC;
```

(`DocMiscType` 102 to `PartType` 2, 101 to 1, 100 to 0.) `IGNORE` with the unique key makes a second run copy nothing and keeps the newest
row of a name, as today's readers' `ORDER BY DocMiscNum DESC LIMIT 1` does for a manifest. The copy keeps the published release published
without a gap: without it, the new table would be empty until the update server publishes, and a workstation on the new build with a blank
`WebServiceServerName` would be offered to publish itself. The step deletes nothing: the window keeps the old rows (4.5). An Open Dental
database has no such row; there only the table is created.

### 4.5 The window: published twice, then the old rows go

- **During the window** (this package's release, FORK-ROWS-1), `ForkReleases.Publish` writes each part to `forkreleasepart` and, after it,
  the same rows to `documentmisc` under types 100 to 103 through the old `DocumentMiscs` methods, kept for this only. The `documentmisc`
  runtime part is written when its own published key differs, so a publish adds the program part again (and the runtime part when the
  runtime changes, about 145 to 170 MB of base64; [net10-plan.md](net10-plan.md), S3b-7) to the database and its backups. Readers read only
  `forkreleasepart`. A failure writing the old rows does not undo the publish (the new table is the release), but the person publishing is
  told, with the reason, that computers on older releases cannot update until Recopy in Update Setup writes them again.
- **A workstation on an older release** is refused by its guard, finds the new release in `documentmisc`, pulls it and from then on reads
  `forkreleasepart`. Nothing changes for it otherwise.
- **The end, FORK-ROWS-2** (the next release, question 1): `Publish` stops writing `documentmisc`; a SQL step deletes its rows of types
  100 to 103 (`DELETE FROM documentmisc WHERE DocMiscType IN (100,101,102,103);`, with its log line); `DocumentMiscs` loses the six
  methods. The four `DocumentMiscType` values stay in the enum and in FORK-ENUMS as earlier values, never reused, because older releases
  read them. A workstation that was off for the whole of FORK-ROWS-1 then sees "This workstation needs the newer release." and is updated
  with the setup.

### 4.6 The rest of the channel

- **The version guard** is unchanged: it reads the bookkeeping rows in `preference` (section 5) and decides as before; only its pull reads
  the new table (in this build and later; older builds read `documentmisc`, above).
- **The update server's rules** (`Decide`, the named server, a blank `WebServiceServerName`, `RefuseUnreadable`, Recopy over an unreadable
  manifest, the .NET switch) are unchanged; they read the manifest through `ForkReleaseParts`. Recopy's replace writes both tables during the
  window.
- **The backup** (`MiscData.cs:248`) copies `forkreleasepart` one row at a time as well, for the same reason as `documentmisc`
  ([db-connection-security.md](db-connection-security.md), which describes the backup, says so).
- `ForkProgramVersion` (the marker `Publish` sets) is a bookkeeping row and stays in `preference`.

## 5. The migration bookkeeping rows stay

`ForkSchemaLevel`, `ForkMigrationsApplied`, `ForkMigrationInProgress`, `ForkProgramVersion`, `ForkAdoptedFrom` and `OdSchemaCompat` stay in
`preference` for good, as decided in FORKSET's review of 2026-11-29 and written in the migrations README ("The one exception"). They are
read before any step runs, by the guard and the runner of every release, older ones included, by the adoption tools on an Open Dental
database, and by the OpenPMS API (`ForkMigrationsApplied`, section 3.3). **This package does not move them, and no later package should.**
The release rows are not bookkeeping: they are the release itself, which is why they move, with the window older releases need.

## 6. The schema verifier, new-database.sql and no rows left behind

- **`SchemaVerifier`** compares structure only. The two new tables are `ForkTableSet` tables, so it allows them as documented
  `ExtraTable`s; no Open Dental table's columns or keys change, so a migrated database still matches the 26.2.0 reference exactly and
  gets `OdSchemaCompat`. `ForkTables.VerifyDatabase` holds each new table to its declaration.
- **`db/init/new-database.sql`** is regenerated (`tools/New-InitSql.ps1`, or `python3 -I tools/initsql.py build`): it gains the two tables
  and the levels; its nine grants (1.1) move from `grouppermission` to `forkgrouppermission`; `forkreleasepart` is empty (a new database has
  no published release).
- **No rows left behind**, checked by a helper the tests and the adoption row check share (`ForkRowsCheck`, in `ForkMigrations`, reading
  plain SQL): no `grouppermission` row with `PermType` 10000 or higher; every `forkgrouppermission` row has one; and, from FORK-ROWS-2, no
  `documentmisc` row of type 100 to 103. It runs on the migrated Open Dental 25.3 and 26.1 databases of the migration tests, on a database
  built from `new-database.sql`, on the synthetic office database after adoption, and in `AdoptionRowCheck`. It is not a Database
  Maintenance method (1.3).

## 7. Tests

- **New assembly `tests/FORKROWSTests`** (`[assembly: DoNotParallelize]`: database; scratch databases `forkrows_<run>_<purpose>`, dropped
  afterwards; in `OpenDental.Local.slnf`):
  - without a database: the routing (each `EnumPermType` to its table by `ForkEnums.IsForkOnly`), `Sync` splitting by kind, no fork
    value in `PermTakesDates`, `ForkReleasePartType` and the step's `DocMiscType` mapping;
  - on a scratch database: grants of both kinds through `Insert`, `Update`, `Delete`, `Sync`, `RemovePermission`,
    `GiveUserGroupPermissionAll`, `DeleteForPermTypeAndUserGroup` land in their table and nowhere else; the cache holds both and
    `Security.IsAuthorized` grants a permission held only in `forkgrouppermission`; a stray row of 10200 in `grouppermission` is ignored;
    Set All and Set None on one group; deleting a user group removes its rows from both tables; `InventoryTracking`'s first save grants
    once and a second save grants nothing; `ForkReleaseParts.Replace` and the readers; a publish during the window writes both tables and an
    older reader (`DocumentMiscs.GetForkReleaseManifest`) finds the same release.
- **`tests/ForkMigrationTests`**: steps A and B as FORKSET's step tests: the SQL file and its level, the first statement equal to the
  declaration, the table classes mapping the declarations, the README rows; on scratch databases: the grants move with their dates and
  FKeys, equal rows stay two, other `grouppermission` rows untouched, a run cut off after the copy and run again ends the same, a second run
  changes nothing; step B copies a published release (both parts) so that `DownloadAndVerify` succeeds from the new table, keeps
  `documentmisc`, and a second run copies nothing; on an Open Dental database each finds nothing to change but its table; `ForkRowsCheck` on
  the 25.3 and 26.1 runs; `InitSqlRegenerationTests`.
- **Existing suites that change or must stay green:** `ApiPermissionGrantStepTests`, `MaintenanceTests` (`GrantStepTests`), `ImagingTests`
  (`ImageAdjustDbTests`) apply their steps alone and keep reading `grouppermission`; where they run every step they read the new table.
  `InventoryTests` (the grant), `RegistryTests` (`ForkEnumRangeTests`, `ApiPermissionTests`), `ReleaseFlowTests` (`RuntimePartDbTests`,
  `ForkVersionGuardTests`, the publish and pull tests through `ForkReleaseParts`), `MiddleTierMockTests` (`MiddleTierFixRoundTripTests`:
  the release rows over the Middle Tier), `UnitTests` (`CentralManagerTests`, with the level check), `InitSqlTests`, `M201Tests`,
  `M202Tests`, `P262SchemaTests`, `DbGrantsTests` (it takes the fork tables from `ForkTables`), `AdoptionValidation.Tests` (the row check),
  `tools/test_sql_tools.py` (both SQL files parse and apply with `sql_steps.py`), and `WindowChecksTests` unchanged (no window changes).
- **Targeted while iterating:** `tools\run-tests.ps1 -Mode Targeted -Include FORKROWSTests,ForkMigrationTests,RegistryTests,ReleaseFlowTests,MiddleTierMockTests,InventoryTests,MaintenanceTests,ImagingTests,InitSqlTests,M201Tests,M202Tests,P262SchemaTests,DbGrantsTests,AdoptionValidation.Tests -Platform x64`.
  It is a schema change, so the lead's one Full run after the batch covers it (CLAUDE.md).

## 8. Documents and the port note

The port note `docs/port-notes/FORK-ROWS.md` (and `FORK-ROWS-2.md` for the window's end) links this design. The documents that describe
the rows change in the same commit as the code:

- the migrations README (steps A and B, and later C, in "Steps and order"; "Fork-only tables" names `forkgrouppermission` as the second
  table adoption fills; a later grant step writes the new table; the bookkeeping exception paragraph unchanged);
- [FORK-ENUMS](../port-notes/FORK-ENUMS.md) (the release channel's four `DocumentMiscType` values: no longer written after FORK-ROWS-2,
  still never reused); [API-PERMS](../port-notes/API-PERMS.md) and [openpms-api-permissions.md](openpms-api-permissions.md) (the grants'
  table); [release-process.md](../develop/release-process.md), [S3b-7](../port-notes/S3b-7.md), [S3a-10](../port-notes/S3a-10.md) and
  [net10-plan.md](net10-plan.md) where they name the `documentmisc` rows; [db-connection-security.md](db-connection-security.md) (the
  backup); the [adoption runbook](../admin/adoption-runbook.md) and `tools/AdoptionValidation/README.md`;
  [fork-settings-table.md](fork-settings-table.md) ("Other rows of the program's own") and the [roadmap](../roadmap.md) item;
- no how-to guide and no gallery: nothing visible changes. The project site needs no change.

## 9. Build plan

One package, two tracks that do not meet; the permissions track carries the API hand-off.

1. This design is reviewed and the questions answered.
2. **FORK-ROWS-1, permissions:** `ForkPermissionTables`, step A, `ForkGroupPermission` and its generated CRUD, `GroupPermissions`'
   routing, the other writers, the Central Manager's level check, `ForkRowsCheck`; the adoption plans and row check; tests. The API part
   (section 3) goes to the specification repository and the service's session at the same time; the program's pin moves to the
   specification commit with `/forkgrouppermissions` (the generated client gains the new types, one track at a time).
3. **FORK-ROWS-1, release channel:** `ForkReleaseTables`, step B, `ForkReleaseParts`, `ForkReleases` through it, the dual write, the
   backup; tests.
4. `db/init/new-database.sql` regenerated with MariaDB; the documents of section 8; the build of the touched projects and the targeted
   suites; commit and push. The release ships program and service together (3.4).
5. **FORK-ROWS-2**, in the release after it: step C, `Publish` without the old rows, `DocumentMiscs`' six methods removed, `ForkRowsCheck`
   adding `documentmisc`, the documents.

## 10. Questions for the owner

1. **How long do the release rows stay where older releases look?** Recommended: **one release.** The release with this package publishes
   to both tables; the next release (FORK-ROWS-2) stops and deletes the old rows. A computer that does not start during that whole release
   is updated with the setup. Alternatives: (a) keep writing both for good, so no computer ever needs the setup, but the rows never leave
   `documentmisc` and each publish stores the release twice; (b) no window: the release that moves them deletes them, and every computer
   is updated with the setup once; (c) a time instead of a release (a setting, say 90 days after the first publish to the new table).
2. **The other fork-only numbers in Open Dental's columns** (1.3: audit entries under the program's permissions, the program's alert types
   in alerts, their categories and subscriptions, the Patient Forms view preference, the OpenPMS API as a clearinghouse). Recommended:
   **leave them**, stated in the migrations README beside the bookkeeping exception: they are the office's own records of kinds those
   columns hold, apart from Open Dental's numbers by FORK-ENUMS' ranges, and moving them would split one list (the audit trail, the Alerts
   menu, the clearinghouses) across two tables. Alternative: move each kind to a fork table in a package of its own, starting with the
   configuration rows (`alertcategorylink`, `alertsub`), which are most like grants.
3. **The API's shape for the program's grants.** Recommended: **a resource of their own, `/forkgrouppermissions`** (3.2), generated from the
   new table like every core resource, with `/grouppermissions` keeping Open Dental's numbers. Alternative: one `/grouppermissions` over both
   tables with a new key that says which table (for example a text key), which changes the generated resource and every client of it.
