# READS-RD9: signing in, the update, backup, plug-ins and the settings without the database

What these parts ask the database today, what the service answers in its place, and what ends in the program. For the package RD-9 of [reading through the OpenPMS API](../specs/api-reads.md#11-order-and-packages); the decisions are in its sections
[6](../specs/api-reads.md#6-when-the-api-is-away), [8](../specs/api-reads.md#8-signing-in) and [9](../specs/api-reads.md#9-what-else-needs-the-database). Nothing is switched on yet; section 7 says what is built.

**Compared:** the program at `d2a3a9fd5` with OpenPMS-Dental-API's specification at `155edd6a` (2026-12-29). By reading only: nothing was run or measured, and the service's code was not read. No release of the service has the operations of sections 2, 3 and 5 yet.

**In short.** Before anybody is signed in, a computer has only its certificate. With it the service says which release the practice runs, what the log-on window shows, who is linked to a Windows account, and gives the files of the update.
Everything else that the start asks comes after the sign-in with the user's lists, or ends in the program because it is the server's work.

## 1. The start

| What the start asks today | Place | Then |
|---|---|---|
| The connection | `ChooseDatabaseInfo`, `CentralConnections.TryToConnect` | the API's address and the certificate |
| Enabled plug-ins | `PluginLoader.LoadAllPlugins` | `getSignInScreen` names them: section 4 |
| All preferences | `PrefsStartup` | after the sign-in, with the user's lists (`ApiLists`); what the log-on window needs is in `getSignInScreen` |
| The version of the program and the database, the update server, an update that is running or failed | `ForkVersions.ReadState`, `PrefL.CheckForkVersionGuard`, `CheckProgramVersion`, `DataConnection` | `getProgramStatus`; built, used where reads are on (`ProgramGate`) |
| The database's time | `MiscData.GetNowDateTime` | `ServerDateTime` of `getProgramStatus`, then of every answer |
| The computer's sign of life | `Computers` | `recordComputerHeartbeat`; built |

## 2. Signing in

| | Today | Then |
|---|---|---|
| Is there a domain, and which | three preferences | `getAuthDirectory` |
| Names in the window, whether they are typed, whether a badge is enough | `Userods.GetUserNamesNoCache`, `UserNameManualEntry`, `SecurityBadgesRequirePassword` | `getSignInScreen`, kept in memory only and asked for again (`If-None-Match`) when the window opens |
| Users linked to a Windows account that was typed | `Userods.GetUsersByDomainUserNameNoCache` | `findAuthDirectoryUsers` with `Account` |
| The account of a user who was picked, or whose badge was read | `userod.DomainUser`, `Userods.GetUsersByBadgeId` | `findAuthDirectoryUsers` with `UserNum` or `BadgeNumber`; for a badge `Outcome` says `Found`, `NotFound`, `Several` or `EndOnly` |
| An attempt | `Userods.RecordLogOnAttempt` | `recordAuthDirectoryAttempt` |
| The session, and the line in the audit trail | `SecurityLogs.MakeLogEntry` | `createAuthSession`; the service writes the line |
| The copy of the schedule | a file on the computer | the same |

**For the window:**

- While names are typed, the box is for the Windows account, never the Open PMS name, also after a pause, and its label says so. A question by `UserNum` is refused then.
- The list has no users of a Central Manager. So the Windows account can always be typed beside it, and that is how they get in.
- A badge is asked about at each swipe, never from memory. The account's name is shown and logged nowhere. When the service says to wait (429), the window says how long, and that signing in with the Windows account works.
- eClinicalWorks: a name that it hands over signs in only when the Windows account that runs the program is linked to that user; else the window comes.

`FormLogOn` and `DomainLogin` get one source for these questions, today's queries or the service, so that both ways run in the same window and the same tests.

## 3. The update

| | Today | Then |
|---|---|---|
| Help > Update, and the updater: the published release with its signature | `ForkReleases.GetPublishedManifest`, `UpdaterSupport.cs:145` | `getPublishedRelease` |
| The files | `ForkReleaseParts.GetSegments`, `UpdaterSupport.cs:155` | `downloadReleaseFiles`; the updater checks the signature itself, as now |
| Publishing | `PrefL.PublishRelease`, `ForkReleases.Publish` | `publishReleasePart`, `finishReleasePublish`, `replaceReleaseKey`, by somebody who is signed in |
| A release that was refused | the log of the computer | `logReleaseRefusal`, so that it is in the audit trail |
| When this release was installed, the history | `UpdateHistories` | with the lists (`getReferenceData`) |

The updater is a Windows service of its own; how it gets the address and the certificate, and what each computer does during the changeover: [the update without the database](../specs/update-through-api.md).

## 4. Plug-ins

They are loaded before the log-on window, as today: `getSignInScreen` names those that are enabled (`PlugIns`). The file is in the program's folder. Only a name with `[VersionMajMin]` fetches a newer copy from `Plugins` in the image folder first; where
that folder is, is known after the sign-in, so that copy is fetched then and works from the next start on. One that cannot be loaded says so and does not stop the start.

## 5. Backup

`getBackupStatus` says when the records were last backed up well, and whether that is as it should be; `startBackup` starts one where the server can. The window keeps the status, Back up now and Remove Old Data. Before a step that asks for a backup first
(Fee Schedules, Database Maintenance): a new one where it can be started, else a good one within the hours that count, else a question with the date of the last one; whoever goes on is in the audit trail (`logStepWithoutBackup`).

## 6. What ends in the program

It is the server's work, or there is nothing left to ask. None of it has an operation.

| What | Place | Instead |
|---|---|---|
| Server, database, user and password in the settings, Choose Database | `FormChooseDatabase.cs`, `CentralConnections.cs:216` | the API's address and the certificate |
| Open Dental's conversion and the schema steps | `ClassConvertDatabase.cs:29`, `PrefL.cs:104`, `PrefL.cs:138` | the service applies them at deploy |
| The database's version, its SQL mode | `PrefL.cs:639`, `MiscData.cs:669` | the service checks its database when it starts |
| Indexes that a backup left switched off | `ClassesShared.cs:153`, `MiscData.cs:733` | the same |
| Repair and optimize | `ClassesShared.cs:74` | a tool on the server |
| The copy of the database, restoring it | `MiscData.cs:145`, `FormBackup.cs:379`, `FormBackup.cs:495` | the server's backup |
| Replication | `FormReplicationSetup.cs` | the service's settings |
| Is there an administrator, and one without a password | `Userods.cs:30`, `Userods.cs:158` | end with the passwords ([8.6](../specs/api-reads.md#86-what-goes)) |
| A sign-in that the database refuses later | `FormLoginFailed.cs` | the session's own end |

## 7. The order in the program

1. One source for the log-on window, the domain login, program start and a badge (`ISignInSource`): **built**. The database answers (`SignInFromDatabase`), with the behaviour as before. The service answers (`SignInFromApi`) once this build reads through it and people sign in with Windows accounts only; both are off. An attempt that the service can't count signs nobody in. Still to come: the window that picks a name and asks for the Windows password, the session's row in place of the user's, and the plug-ins from `getSignInScreen`.
2. The start without a database up to the session, with the test that [the design](../specs/api-reads.md#10-proof) asks for: no database settings at all, and the program signs in.
3. The updater: [begun](UPDATE-API.md), switched off.
4. Backup, and what ends, with the one release.
